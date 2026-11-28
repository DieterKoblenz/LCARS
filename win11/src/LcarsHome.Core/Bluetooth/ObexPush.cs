using System.Text;

namespace LcarsHome.Core.Bluetooth;

/// <summary>
/// OBEX Object Push (what phones use to receive a file over Bluetooth): CONNECT, PUT the file in
/// packets, DISCONNECT. Works on any stream, so the Bluetooth RFCOMM connection comes from the app.
/// The original used 32feet's ObexWebRequest for this.
/// </summary>
public static class ObexPush
{
    private const byte OpConnect = 0x80, OpDisconnect = 0x81, OpPut = 0x02, OpPutFinal = 0x82;
    private const byte RspContinue = 0x90, RspSuccess = 0xA0;
    private const byte HdrName = 0x01, HdrType = 0x42, HdrLength = 0xC3, HdrBody = 0x48, HdrEndOfBody = 0x49;
    private const int OurMaxPacket = 0x2000;

    public static async Task SendAsync(Stream stream, string name, string mimeType, byte[] data, CancellationToken ct = default)
    {
        // CONNECT: version 1.0, no flags, our maximum packet size
        var connect = Packet(OpConnect, [0x10, 0x00, (byte)(OurMaxPacket >> 8), (byte)(OurMaxPacket & 0xFF)]);
        await stream.WriteAsync(connect, ct);
        var rsp = await ReadResponse(stream, ct);
        if (rsp.code != RspSuccess || rsp.body.Length < 4)
            throw new IOException($"The device refused the connection (OBEX 0x{rsp.code:X2}).");
        int maxpacket = Math.Clamp((rsp.body[2] << 8) | rsp.body[3], 255, OurMaxPacket);

        // PUT: name, type and length first, then the body in pieces
        var headers = new List<byte>();
        headers.AddRange(UnicodeHeader(HdrName, name));
        if (!string.IsNullOrEmpty(mimeType))
            headers.AddRange(BytesHeader(HdrType, [.. Encoding.ASCII.GetBytes(mimeType), 0]));
        headers.Add(HdrLength);
        headers.AddRange(BigEndian32(data.Length));

        int offset = 0;
        bool first = true;
        while (true)
        {
            var content = new List<byte>();
            if (first)
                content.AddRange(headers);
            int room = maxpacket - 3 - content.Count - 3;
            int chunk = Math.Max(0, Math.Min(room, data.Length - offset));
            bool last = offset + chunk >= data.Length;
            content.AddRange(BytesHeader(last ? HdrEndOfBody : HdrBody, data.AsSpan(offset, chunk).ToArray()));
            offset += chunk;
            first = false;

            await stream.WriteAsync(Packet(last ? OpPutFinal : OpPut, content.ToArray()), ct);
            rsp = await ReadResponse(stream, ct);
            if (last)
            {
                if (rsp.code != RspSuccess)
                    throw new IOException($"The device refused the file (OBEX 0x{rsp.code:X2}).");
                break;
            }
            if (rsp.code != RspContinue)
                throw new IOException($"The device stopped the transfer (OBEX 0x{rsp.code:X2}).");
        }

        // DISCONNECT (the answer doesn't matter anymore)
        await stream.WriteAsync(Packet(OpDisconnect, []), ct);
        try { await ReadResponse(stream, ct); } catch (IOException) { }
    }

    internal static byte[] Packet(byte opcode, byte[] content)
    {
        int len = 3 + content.Length;
        var p = new byte[len];
        p[0] = opcode;
        p[1] = (byte)(len >> 8);
        p[2] = (byte)(len & 0xFF);
        content.CopyTo(p, 3);
        return p;
    }

    internal static byte[] UnicodeHeader(byte id, string text)
    {
        var s = Encoding.BigEndianUnicode.GetBytes(text + "\0");
        return BytesHeader(id, s);
    }

    internal static byte[] BytesHeader(byte id, byte[] value)
    {
        int len = 3 + value.Length;
        var h = new byte[len];
        h[0] = id;
        h[1] = (byte)(len >> 8);
        h[2] = (byte)(len & 0xFF);
        value.CopyTo(h, 3);
        return h;
    }

    private static byte[] BigEndian32(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];

    private static async Task<(byte code, byte[] body)> ReadResponse(Stream stream, CancellationToken ct)
    {
        var head = new byte[3];
        await stream.ReadExactlyAsync(head, ct);
        int len = (head[1] << 8) | head[2];
        var body = new byte[Math.Max(0, len - 3)];
        if (body.Length > 0)
            await stream.ReadExactlyAsync(body, ct);
        return (head[0], body);
    }
}
