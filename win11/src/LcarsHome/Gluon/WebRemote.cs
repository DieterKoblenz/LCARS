using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;

namespace LcarsHome.Gluon;

/// <summary>
/// The web remote. The original ran a socket service (port 666) that a PHP site in Build/Web talked to;
/// this is a small built-in web server with the same Remote Terminal page, so a phone on the home
/// network can see what plays and pause, skip or stop it. Settings.cfg: remote.port (0 turns it off).
/// </summary>
public sealed class WebRemote : IDisposable
{
    private readonly TcpListener listener;
    private readonly CancellationTokenSource stop = new();

    public int Port { get; }

    private WebRemote(int port)
    {
        Port = port;
        listener = new TcpListener(IPAddress.Any, port);
    }

    public static WebRemote? Start()
    {
        if (!int.TryParse(GluonApp.Setting("remote.port", "8666"), out var port) || port <= 0 || port > 65535)
            return null;
        try
        {
            var r = new WebRemote(port);
            r.listener.Start();
            _ = r.AcceptLoop();
            GluonApp.WriteLogLine($"Web remote listening on port {port}.");
            return r;
        }
        catch (SocketException e)
        {
            GluonApp.WriteLogLine($"Web remote could not use port {port}: {e.Message}");
            return null;
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        listener.Stop();
    }

    private async Task AcceptLoop()
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(stop.Token);
            }
            catch (Exception)
            {
                return;
            }
            _ = Task.Run(() => Serve(client));
        }
    }

    private async Task Serve(TcpClient client)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                var stream = client.GetStream();
                var reader = new StreamReader(stream, Encoding.ASCII, false, 4096, leaveOpen: true);
                var requestline = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                if (string.IsNullOrEmpty(requestline))
                    return;
                // Skip the headers
                string? line;
                while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5))))
                {
                }

                var parts = requestline.Split(' ');
                var target = parts.Length > 1 ? parts[1] : "/";
                var (status, type, body) = Handle(parts[0], target);
                var header = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\n" +
                             "Cache-Control: no-store\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header));
                await stream.WriteAsync(body);
            }
            catch (Exception)
            {
                // A client that goes away is no problem
            }
        }
    }

    private (string status, string type, byte[] body) Handle(string method, string target)
    {
        var q = target.IndexOf('?');
        var path = q < 0 ? target : target.Substring(0, q);
        var query = q < 0 ? "" : target.Substring(q + 1);
        var args = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .ToDictionary(p => Uri.UnescapeDataString(p[0]).ToLowerInvariant(),
                          p => p.Length > 1 ? Uri.UnescapeDataString(p[1].Replace('+', ' ')) : "");

        switch (path)
        {
            case "/":
            case "/index.html":
                return ("200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page()));

            // The original sendgluon.php: ?s=service&c=command
            case "/sendgluon":
            case "/sendgluon.php":
            {
                args.TryGetValue("s", out var service);
                args.TryGetValue("c", out var command);
                // Only commands that change something need POST, so a link preview can't pause the music
                if (!string.Equals(command, "STATUS", StringComparison.OrdinalIgnoreCase) && method != "POST")
                    return ("405 Method Not Allowed", "text/plain", Encoding.ASCII.GetBytes("POST required"));
                var reply = Command(service ?? "", command ?? "");
                return ("200 OK", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(reply));
            }

            case "/214.wav":
            {
                var file = Path.Combine(AppContext.BaseDirectory, "Sounds", "214.wav");
                if (File.Exists(file))
                    return ("200 OK", "audio/wav", File.ReadAllBytes(file));
                break;
            }
        }
        return ("404 Not Found", "text/plain", Encoding.ASCII.GetBytes("Not found"));
    }

    private static string Command(string service, string command)
    {
        if (!string.Equals(service, "MEDIAPLAYER", StringComparison.OrdinalIgnoreCase))
            return "UNKNOWN";
        try
        {
            return Application.Current.Dispatcher.Invoke(() =>
                GluonApp.MainWindow?.MediaPlayerPanel.RemoteCommand(command) ?? "OFFLINE");
        }
        catch (Exception)
        {
            return "OFFLINE";
        }
    }

    private static string Css(ColorIndex c)
    {
        var col = GluonApp.Colors[c];
        return $"#{col.R:X2}{col.G:X2}{col.B:X2}";
    }

    /// <summary>The Remote Terminal page, in the colours of the LCARS screens.</summary>
    private static string Page()
    {
        string normal = Css(ColorIndex.ControlNormal), dark = Css(ColorIndex.ControlColor3),
               text = Css(ColorIndex.WindowText), title = Css(ColorIndex.ControlColor1),
               red = Css(ColorIndex.ControlColorNegative), button = Css(ColorIndex.ControlColor1);
        return """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, user-scalable=no">
<meta name="apple-mobile-web-app-capable" content="yes">
<title>Gluon Remote Terminal</title>
<style>
  body { background:#000; margin:0; font-family: Impact, 'Arial Narrow', sans-serif; color:TEXT; }
  .frame { display:grid; grid-template-columns: 110px 1fr; grid-template-rows: 40px 1fr 40px; gap:6px;
           max-width:720px; margin:12px auto; min-height:calc(100vh - 24px); }
  .elbow-top { background:NORMAL; border-radius:60px 0 0 0; grid-column:1; grid-row:1; }
  .elbow-bottom { background:NORMAL; border-radius:0 0 0 60px; grid-column:1; grid-row:3; }
  .bar { background:NORMAL; border-radius:0 20px 20px 0; display:flex; gap:6px; }
  .bar span { flex:1; background:NORMAL; } .bar span.dark { flex:0 0 90px; background:DARK; }
  .side { grid-column:1; grid-row:2; display:flex; flex-direction:column; gap:6px; }
  .side div { background:NORMAL; flex:1; } .side div.dark { background:DARK; flex:0 0 60px; }
  .content { grid-column:2; grid-row:2; padding:10px 18px; }
  h1 { color:TITLE; font-weight:normal; font-size:28px; margin:0 0 18px 0; letter-spacing:1px; }
  .status { font-size:20px; line-height:1.5; min-height:120px; }
  .offline { color:RED; font-size:26px; }
  .buttons { display:flex; flex-wrap:wrap; gap:10px; margin-top:20px; }
  button { font-family:inherit; font-size:22px; border:0; border-radius:28px; height:56px; min-width:140px;
           background:BUTTON; color:#000; text-align:right; padding:0 22px; cursor:pointer; }
  button:active { filter:brightness(1.4); }
  button.flash { animation: flash 0.5s 3; }
  @keyframes flash { 50% { background:#fff; } }
</style>
</head>
<body>
<div class="frame">
  <div class="elbow-top"></div><div class="bar"><span></span><span class="dark"></span><span></span></div>
  <div class="side"><div></div><div class="dark"></div><div></div></div>
  <div class="content">
    <h1>GLUON REMOTE TERMINAL</h1>
    <div class="status" id="status">&nbsp;</div>
    <div class="buttons">
      <button onclick="send('PAUSE', this)">Pause</button>
      <button onclick="send('NEXT', this)">Next</button>
      <button onclick="send('STOP', this)">Stop</button>
    </div>
  </div>
  <div class="elbow-bottom"></div><div class="bar"><span></span><span class="dark"></span><span></span></div>
</div>
<audio id="s214" src="214.wav" preload="auto"></audio>
<script>
function time(s) { s = parseInt(s) || 0; return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); }
function esc(s) { return s.replace(/[&<>]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;'}[c])); }
async function status() {
  const el = document.getElementById('status');
  try {
    const r = await fetch('sendgluon?s=MEDIAPLAYER&c=STATUS', { cache: 'no-store' });
    const info = (await r.text()).split('\r\n');
    if (info[0] === 'OFFLINE' || info[0] === 'UNKNOWN') throw 0;
    el.innerHTML = 'Status: ' + esc(info[0]) + (info[0] !== 'STOPPED'
      ? '<br>Track: ' + esc(info[1] || '') + '<br>Length: ' + time(info[2]) + '<br>Position: ' + time(info[3]) : '');
  } catch (e) {
    el.innerHTML = '<span class="offline">SYSTEM OFFLINE</span>';
  }
}
async function send(c, b) {
  try { document.getElementById('s214').play(); } catch (e) {}
  b.classList.remove('flash'); void b.offsetWidth; b.classList.add('flash');
  try { await fetch('sendgluon?s=MEDIAPLAYER&c=' + c, { method: 'POST' }); } catch (e) {}
  status();
}
status();
setInterval(status, 2000);
</script>
</body>
</html>
""".Replace("NORMAL", normal).Replace("DARK", dark).Replace("TEXT", text).Replace("TITLE", title)
   .Replace("RED", red).Replace("BUTTON", button);
    }
}
