using System.Text;
using LcarsHome.Core.Bluetooth;
using Xunit;

namespace LcarsHome.Core.Tests;

public class ObexTests
{
    /// <summary>A phone that answers every OBEX request, with a small maximum packet size.</summary>
    private sealed class FakePhone : Stream
    {
        private readonly MemoryStream incoming = new();
        private readonly Queue<byte> outgoing = new();
        public List<byte[]> Packets { get; } = [];
        public byte PutAnswer { get; set; } = 0x90;

        public override void Write(byte[] buffer, int offset, int count)
        {
            incoming.Write(buffer, offset, count);
            var all = incoming.ToArray();
            if (all.Length < 3 || all.Length < ((all[1] << 8) | all[2]))
                return;
            Packets.Add(all);
            incoming.SetLength(0);
            byte[] answer = all[0] switch
            {
                0x80 => [0xA0, 0x00, 0x07, 0x10, 0x00, 0x01, 0x00],   // success, max packet 256
                0x02 => [PutAnswer, 0x00, 0x03],
                _ => [0xA0, 0x00, 0x03],
            };
            foreach (var b in answer) outgoing.Enqueue(b);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = 0;
            while (n < count && outgoing.Count > 0)
                buffer[offset + n++] = outgoing.Dequeue();
            return n;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    [Fact]
    public async Task SendsAFileInPacketsThePhoneAccepts()
    {
        var phone = new FakePhone();
        var data = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray();

        await ObexPush.SendAsync(phone, "song.mp3", "audio/mpeg", data);

        Assert.Equal(0x80, phone.Packets[0][0]);
        Assert.Equal(0x81, phone.Packets[^1][0]);
        var puts = phone.Packets.Where(p => p[0] == 0x02 || p[0] == 0x82).ToList();
        Assert.True(puts.Count > 3);
        Assert.All(puts, p => Assert.True(p.Length <= 256));
        Assert.Equal(0x82, puts[^1][0]);
        Assert.All(puts.Take(puts.Count - 1), p => Assert.Equal(0x02, p[0]));

        // The name goes in the first packet as UTF-16BE
        var name = Encoding.BigEndianUnicode.GetBytes("song.mp3\0");
        Assert.Equal(0x01, puts[0][3]);
        Assert.Equal(name, puts[0].Skip(6).Take(name.Length).ToArray());

        // The body pieces add up to the file
        var body = new List<byte>();
        foreach (var p in puts)
        {
            int i = 3;
            while (i < p.Length)
            {
                byte id = p[i];
                int len = id == 0xC3 ? 5 : (p[i + 1] << 8) | p[i + 2];
                if (id == 0x48 || id == 0x49)
                    body.AddRange(p.Skip(i + 3).Take(len - 3));
                i += len;
            }
        }
        Assert.Equal(data, body.ToArray());
    }

    [Fact]
    public async Task ARefusalIsAnError()
    {
        var phone = new FakePhone { PutAnswer = 0xC3 };   // forbidden
        await Assert.ThrowsAsync<IOException>(() => ObexPush.SendAsync(phone, "a.txt", "text/plain", new byte[600]));
    }
}
