using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "PainelPC_instancia_unica", out bool first);
        if (!first) return;
        Application.EnableVisualStyles();
        Firewall();

        Extras.Start();
        var sensors = new Sensors();
        var srv = new Server(sensors);
        bool lan = srv.Start();
        srv.StartDiscovery();

        var url = $"http://{LanIp()}:{Server.Port}/hud3.html";
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir painel neste PC", null, (s, e) => Open($"http://localhost:{Server.Port}/hud3.html"));
        menu.Items.Add("Celular: " + url).Enabled = false;
        menu.Items.Add("Copiar endereço", null, (s, e) => Clipboard.SetText(url));
        var auto = new ToolStripMenuItem("Iniciar com o Windows") { CheckOnClick = true, Checked = AutoStart.Enabled() };
        auto.Click += (s, e) => AutoStart.Set(auto.Checked);
        menu.Items.Add(auto);
        menu.Items.Add("Sair", null, (s, e) => Application.Exit());

        using var tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "Painel do PC", Visible = true, ContextMenuStrip = menu };
        tray.ShowBalloonTip(5000, "Painel do PC", lan ? "No celular, abra: " + url : "Só acessível neste PC (a porta 8080 está em uso?)", ToolTipIcon.Info);
        Application.Run();
        tray.Visible = false;
    }

    internal static int Run(string file, string args)
    {
        var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
        p.StandardOutput.ReadToEnd(); p.WaitForExit();
        return p.ExitCode;
    }

    static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    static void Firewall()
    {
        try
        {
            if (Run("netsh", "advfirewall firewall show rule name=\"Painel PC\"") == 0) return;
            Run("netsh", $"advfirewall firewall add rule name=\"Painel PC\" dir=in action=allow protocol=TCP localport={Server.Port} profile=any");
            Run("netsh", "advfirewall firewall add rule name=\"Painel PC\" dir=in action=allow protocol=UDP localport=45454 profile=any");
        }
        catch { }
    }

    static string LanIp()
    {
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
            s.Connect("8.8.8.8", 65530);
            return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
        }
        catch { return "IP-DO-PC"; }
    }
}

/// "Iniciar com o Windows" via Agendador de Tarefas (permite iniciar já como administrador).
static class AutoStart
{
    const string T = "PainelPC";
    public static bool Enabled() { try { return Program.Run("schtasks", $"/query /tn {T}") == 0; } catch { return false; } }
    public static void Set(bool on)
    {
        try
        {
            if (on) Program.Run("schtasks", $"/create /tn {T} /tr \"\\\"{Environment.ProcessPath}\\\"\" /sc onlogon /rl highest /f");
            else Program.Run("schtasks", $"/delete /tn {T} /f");
        }
        catch { }
    }
}
