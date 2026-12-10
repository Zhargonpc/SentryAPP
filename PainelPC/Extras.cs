using System.IO.MemoryMappedFiles;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

/// Dados além dos sensores: rede, volume, discos, RAM, FPS/jogo (RTSS) e HWiNFO.
static class Extras
{
    static double? netUp, netDown; static int? volume, fps, ramMhz;
    static string game, ramType; static List<Dictionary<string, object>> hwinfo;
    static readonly string[] Disks = { "C:\\", "D:\\" };

    public static void Start()
    {
        foreach (var a in new Action[] { NetLoop, VolLoop, RtssLoop, HwinfoLoop, RamInfo })
        {
            var act = a;
            new Thread(() => { try { act(); } catch { } }) { IsBackground = true }.Start();
        }
    }

    public static string Json()
    {
        var d = new Dictionary<string, object>
        {
            ["net_up"] = netUp, ["net_down"] = netDown, ["volume"] = volume, ["game"] = game, ["fps"] = fps,
            ["ram_mhz"] = ramMhz, ["ram_type"] = ramType, ["hwinfo"] = hwinfo, ["disks"] = DiskList()
        };
        return JsonSerializer.Serialize(d);
    }

    static List<object> DiskList()
    {
        var r = new List<object>();
        foreach (var d in Disks)
        {
            try
            {
                var di = new DriveInfo(d);
                r.Add(new Dictionary<string, object>
                {
                    ["mount"] = d.Substring(0, 2),
                    ["used_pct"] = 100.0 * (di.TotalSize - di.AvailableFreeSpace) / di.TotalSize,
                    ["free_gb"] = di.AvailableFreeSpace / 1e9
                });
            }
            catch { r.Add(new Dictionary<string, object> { ["mount"] = d.Substring(0, 2), ["used_pct"] = null, ["free_gb"] = null }); }
        }
        return r;
    }

    // ---- rede ----
    static (long, long) Totals()
    {
        long s = 0, r = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var st = n.GetIPv4Statistics(); s += st.BytesSent; r += st.BytesReceived;
        }
        return (s, r);
    }
    static void NetLoop()
    {
        var (ls, lr) = Totals(); var t = DateTime.UtcNow;
        while (true)
        {
            Thread.Sleep(1000);
            var (s, r) = Totals(); var now = DateTime.UtcNow;
            var dt = Math.Max((now - t).TotalSeconds, 0.001);
            netUp = Math.Max(0, (s - ls) / dt); netDown = Math.Max(0, (r - lr) / dt);
            ls = s; lr = r; t = now;
        }
    }

    // ---- volume (Core Audio) ----
    static void VolLoop()
    {
        while (true)
        {
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                en.GetDefaultAudioEndpoint(0, 1, out var dev);
                var iid = typeof(IAudioEndpointVolume).GUID;
                dev.Activate(ref iid, 23, IntPtr.Zero, out var o);
                ((IAudioEndpointVolume)o).GetMasterVolumeLevelScalar(out var v);
                volume = (int)Math.Round(v * 100);
            }
            catch { volume = null; }
            Thread.Sleep(1000);
        }
    }

    // ---- FPS e jogo pelo RTSS (MSI Afterburner) ----
    static void RtssLoop()
    {
        while (true)
        {
            string g = null; int? f = null;
            try
            {
                using var mm = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.Read);
                using var v = mm.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                uint sig = v.ReadUInt32(0), esize = v.ReadUInt32(8), aoff = v.ReadUInt32(12), acnt = v.ReadUInt32(16);
                if ((sig == 0x52545353 || sig == 0x53535452) && esize >= 284)
                {
                    uint now = unchecked((uint)Environment.TickCount);
                    for (int i = 0; i < Math.Min(acnt, 256u); i++)
                    {
                        long off = aoff + (long)i * esize;
                        if (v.ReadUInt32(off) == 0) continue;
                        uint t0 = v.ReadUInt32(off + 268), t1 = v.ReadUInt32(off + 272),
                             fr = v.ReadUInt32(off + 276), ft = v.ReadUInt32(off + 280);
                        if (unchecked(now - t1) > 3000) continue;
                        double fp = ft > 0 ? 1e6 / ft : (t1 > t0 ? 1000.0 * fr / (t1 - t0) : 0);
                        if (fp <= 0) continue;
                        var nb = new byte[260]; v.ReadArray(off + 4, nb, 0, 260);
                        g = Path.GetFileNameWithoutExtension(Encoding.Latin1.GetString(nb).Split('\0')[0]);
                        f = (int)Math.Round(fp); break;
                    }
                }
            }
            catch { }
            game = g; fps = f;
            Thread.Sleep(500);
        }
    }

    // ---- HWiNFO ("Report value in Gadget" grava no registro) ----
    static void HwinfoLoop()
    {
        while (true)
        {
            List<Dictionary<string, object>> res = null;
            foreach (var sub in new[] { @"Software\HWiNFO64\VSB", @"Software\HWiNFO32\VSB" })
            {
                using var k = Registry.CurrentUser.OpenSubKey(sub);
                if (k == null) continue;
                res = new();
                for (int n = 0; k.GetValue("Label" + n) != null; n++)
                    res.Add(new Dictionary<string, object>
                    {
                        ["label"] = k.GetValue("Label" + n).ToString(),
                        ["sensor"] = k.GetValue("Sensor" + n)?.ToString() ?? "",
                        ["value"] = (k.GetValue("ValueRaw" + n) ?? k.GetValue("Value" + n))?.ToString()
                    });
                break;
            }
            hwinfo = res;
            Thread.Sleep(1000);
        }
    }

    // ---- frequência e tipo da RAM ----
    static void RamInfo()
    {
        using var s = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory");
        foreach (ManagementObject m in s.Get())
        {
            ramMhz = Convert.ToInt32(m["ConfiguredClockSpeed"]);
            ramType = Convert.ToInt32(m["SMBIOSMemoryType"]) switch
            { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", _ => null };
            break;
        }
    }
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorComObject { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    int RegisterControlChangeNotify(IntPtr n);
    int UnregisterControlChangeNotify(IntPtr n);
    int GetChannelCount(out uint c);
    int SetMasterVolumeLevel(float l, ref Guid g);
    int SetMasterVolumeLevelScalar(float l, ref Guid g);
    int GetMasterVolumeLevel(out float l);
    int GetMasterVolumeLevelScalar(out float l);
}
