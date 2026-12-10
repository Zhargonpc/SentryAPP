using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

/// Servidor HTTP: entrega o painel (embutido no .exe) e os dados em JSON.
class Server
{
    public const int Port = 8080;
    HttpListener l = new();
    readonly Sensors sensors;
    public Server(Sensors s) { sensors = s; }

    public bool Start()
    {
        bool lan = true;
        try { l.Prefixes.Add($"http://+:{Port}/"); l.Start(); }
        catch
        {
            lan = false;
            try { l = new HttpListener(); l.Prefixes.Add($"http://localhost:{Port}/"); l.Start(); } catch { return false; }
        }
        Task.Run(async () =>
        {
            while (l.IsListening)
            {
                try { var c = await l.GetContextAsync(); _ = Task.Run(() => Handle(c)); } catch { }
            }
        });
        return lan;
    }

    // Responde "PAINELPC:8080" quando o app do celular procura o PC na rede.
    public void StartDiscovery()
    {
        Task.Run(() =>
        {
            try
            {
                var u = new UdpClient(45454);
                while (true)
                {
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    var msg = Encoding.ASCII.GetString(u.Receive(ref ep));
                    if (!msg.StartsWith("PAINELPC")) continue;
                    var r = Encoding.ASCII.GetBytes("PAINELPC:" + Port);
                    u.Send(r, r.Length, ep);
                }
            }
            catch { }
        });
    }

    void Handle(HttpListenerContext c)
    {
        try
        {
            var p = c.Request.Url.AbsolutePath;
            if (p == "/data") Send(c, "application/json", Encoding.UTF8.GetBytes(sensors.Json));
            else if (p == "/extra") Send(c, "application/json", Encoding.UTF8.GetBytes(Extras.Json()));
            else if (p == "/info") Send(c, "application/json", Encoding.UTF8.GetBytes("{\"os\":\"" + OsName() + "\"}"));
            else
            {
                var name = p == "/" ? "hud3.html" : p.TrimStart('/');
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + name);
                if (s == null) { c.Response.StatusCode = 404; }
                else { var ms = new MemoryStream(); s.CopyTo(ms); Send(c, Mime(name), ms.ToArray()); }
            }
        }
        catch { }
        finally { try { c.Response.Close(); } catch { } }
    }

    static void Send(HttpListenerContext c, string type, byte[] body)
    {
        c.Response.ContentType = type;
        c.Response.Headers["Cache-Control"] = type == "application/json" ? "no-store" : "public, max-age=600";
        c.Response.ContentLength64 = body.Length;
        c.Response.OutputStream.Write(body, 0, body.Length);
    }

    static string Mime(string n) => Path.GetExtension(n).ToLowerInvariant() switch
    { ".html" => "text/html; charset=utf-8", ".png" => "image/png", ".js" => "text/javascript", _ => "application/octet-stream" };

    static string OsName()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var n = k?.GetValue("ProductName")?.ToString() ?? "Windows";
        int.TryParse(k?.GetValue("CurrentBuild")?.ToString(), out var b);
        if (b >= 22000) n = n.Replace("Windows 10", "Windows 11");
        return n;
    }
}
