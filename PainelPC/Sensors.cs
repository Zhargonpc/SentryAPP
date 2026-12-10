using System.Globalization;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

/// Lê os sensores com a LibreHardwareMonitorLib e os expõe no MESMO formato JSON
/// do servidor web do LibreHardwareMonitor (o painel .html não muda).
class Sensors
{
    readonly Computer pc;
    readonly object gate = new();
    string json = "{}";

    public Sensors()
    {
        pc = new Computer
        {
            IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true,
            IsMotherboardEnabled = true, IsStorageEnabled = true
        };
        pc.Open();
        Refresh();
        new Thread(() => { while (true) { Thread.Sleep(1000); try { Refresh(); } catch { } } }) { IsBackground = true }.Start();
    }

    public string Json { get { lock (gate) return json; } }

    static void Upd(IHardware h) { h.Update(); foreach (var s in h.SubHardware) Upd(s); }

    void Refresh()
    {
        foreach (var h in pc.Hardware) Upd(h);
        var hw = pc.Hardware.Select(Node).ToList();
        var machine = new Dictionary<string, object>
        { ["Text"] = Environment.MachineName, ["ImageURL"] = "images_icon/computer.png", ["Children"] = hw };
        var root = new Dictionary<string, object>
        { ["Text"] = "Sensor", ["ImageURL"] = "", ["Children"] = new object[] { machine } };
        var s = JsonSerializer.Serialize(root);
        lock (gate) json = s;
    }

    static Dictionary<string, object> Node(IHardware h)
    {
        var kids = new List<object>();
        foreach (var g in h.Sensors.Where(x => x.Value.HasValue).GroupBy(x => x.SensorType))
        {
            var (icon, unit) = Map(g.Key);
            var leaves = g.Select(s => (object)new Dictionary<string, object>
            {
                ["Text"] = s.Name,
                ["Value"] = s.Value.Value.ToString("F1", CultureInfo.InvariantCulture) + " " + unit,
                ["Children"] = new object[0]
            }).ToList();
            kids.Add(new Dictionary<string, object>
            { ["Text"] = g.Key.ToString(), ["ImageURL"] = "images_icon/" + icon + ".png", ["Children"] = leaves });
        }
        foreach (var sh in h.SubHardware) kids.Add(Node(sh));
        return new Dictionary<string, object>
        { ["Text"] = h.Name, ["ImageURL"] = "images_icon/" + HwIcon(h.HardwareType) + ".png", ["Children"] = kids };
    }

    static string HwIcon(HardwareType t) => t switch
    {
        HardwareType.Cpu => "cpu", HardwareType.Motherboard => "mainboard", HardwareType.Memory => "ram",
        HardwareType.GpuNvidia => "nvidia", HardwareType.GpuAmd => "ati", HardwareType.GpuIntel => "intel",
        HardwareType.Storage => "hdd", HardwareType.Network => "nic",
        _ => t.ToString().ToLowerInvariant()
    };

    static (string, string) Map(SensorType t) => t switch
    {
        SensorType.Voltage => ("voltage", "V"), SensorType.Clock => ("clock", "MHz"),
        SensorType.Temperature => ("temperature", "°C"), SensorType.Load => ("load", "%"),
        SensorType.Fan => ("fan", "RPM"), SensorType.Flow => ("flow", "L/h"),
        SensorType.Control => ("control", "%"), SensorType.Level => ("level", "%"),
        SensorType.Factor => ("factor", ""), SensorType.Power => ("power", "W"),
        SensorType.Data => ("data", "GB"), SensorType.SmallData => ("smalldata", "MB"),
        SensorType.Throughput => ("throughput", "B/s"),
        _ => ("transparent", "")
    };
}
