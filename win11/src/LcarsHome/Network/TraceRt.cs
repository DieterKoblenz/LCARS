using System.Net;
using System.Net.NetworkInformation;

namespace LcarsHome.Network;

// Ported from Source/Network/TraceRt.cs, TracertNode.cs and TraceJob.cs.

public sealed class TraceRtNode(PingReply ping, IPHostEntry? host)
{
    public string HostName { get; } = host?.HostName ?? "";
    public IPAddress? HostAddress { get; } = ping.Address is { } a && !a.Equals(IPAddress.Any) ? a : null;
    public int RoundTripTime { get; } = (int)ping.RoundtripTime;
    public IPStatus Status { get; } = ping.Status;
}

public sealed class TraceJob(string targetaddress)
{
    public string targetaddress = targetaddress;
    public List<TraceRtNode> nodes = new();
    public bool jobcomplete;
    public bool targetreachable;
}

/// <summary>Traceroute with ICMP pings of increasing TTL, on a background thread like the original.</summary>
public sealed class TraceRt
{
    private static readonly byte[] PingData = [0x65, 0x65, 0x65, 0x65, 0x65, 0x65, 0x65, 0x65];

    private List<TraceRtNode> nodes = new();
    private CancellationTokenSource? cancel;
    private Task? task;

    public event EventHandler? TraceComplete;

    public int PingTimeout { get; set; } = 1000;
    public int FloodDelay { get; set; } = 500;
    public int MaxHops { get; set; } = 30;
    public bool IsTracing => task is { IsCompleted: false };
    public bool DestReached { get; private set; }
    public bool DestResponse { get; private set; }

    public IReadOnlyList<TraceRtNode> Nodes
    {
        get { lock (this) return nodes.ToArray(); }
    }

    public void Trace(string destaddr)
    {
        if (IsTracing)
            throw new InvalidOperationException("Trace already in progress.");
        nodes = new List<TraceRtNode>();
        DestReached = false;
        cancel = new CancellationTokenSource();
        var token = cancel.Token;
        task = Task.Run(() => TraceThread(destaddr, token), token);
    }

    public void Abort()
    {
        cancel?.Cancel();
        DestReached = false;
    }

    private void TraceThread(string destaddr, CancellationToken token)
    {
        var rnd = new Random();
        bool routecomplete = false;
        using var ping = new Ping();
        IPAddress? destip = null;
        try
        {
            var destentry = Dns.GetHostEntry(destaddr);
            destip = destentry.AddressList[rnd.Next(destentry.AddressList.Length)];
            var reply = ping.Send(destip, PingTimeout, PingData, new PingOptions(MaxHops, true));
            DestResponse = reply.Status == IPStatus.Success;
        }
        catch (Exception)
        {
            DestResponse = false;
        }

        if (destip != null)
        {
            int routedepth = 1;
            do
            {
                var starttime = DateTime.Now;
                PingReply reply;
                IPHostEntry? hostentry = null;
                try
                {
                    reply = ping.Send(destip, PingTimeout, PingData, new PingOptions(routedepth, true));
                    if (reply.Address != null && !reply.Address.Equals(IPAddress.Any))
                    {
                        if (reply.Status == IPStatus.Success)
                            routecomplete = true;
                        else
                            reply = ping.Send(reply.Address, PingTimeout, PingData, new PingOptions(MaxHops, true));
                        try
                        {
                            hostentry = Dns.GetHostEntry(reply.Address);
                        }
                        catch (Exception)
                        {
                            hostentry = null;
                        }
                    }
                }
                catch (Exception)
                {
                    break;
                }

                lock (this)
                    nodes.Add(new TraceRtNode(reply, hostentry));

                var delta = (int)(DateTime.Now - starttime).TotalMilliseconds;
                if (delta < FloodDelay && token.WaitHandle.WaitOne(FloodDelay - delta))
                    return;
                routedepth++;
            }
            while (!routecomplete && routedepth <= MaxHops && !token.IsCancellationRequested);
        }

        if (token.IsCancellationRequested)
            return;
        DestReached = routecomplete;
        TraceComplete?.Invoke(this, EventArgs.Empty);
    }
}
