using Microsoft.Win32;

namespace EZmcpServer.Core;

/// <summary>One graphics card. CudaIndex / Uuid are set for NVIDIA cards only (nvidia-smi numbering).</summary>
public record GpuInfo(string Key, string Name, double VramGb, bool Integrated, int? CudaIndex = null)
{
    public bool Nvidia => CudaIndex != null;
    public string Label => Integrated ? $"{Name} ({L.T("gpu.integrated")})" : VramGb > 0 ? $"{Name} ({VramGb:0.#} GB)" : Name;
}

public static class Gpus
{
    public static async Task<List<GpuInfo>> DetectAsync()
    {
        var list = new List<GpuInfo>();
        if (Detector.Which("nvidia-smi") is { } smi)
        {
            var (code, outp) = await ProcessRunner.RunAsync(smi, new[] { "--query-gpu=index,uuid,name,memory.total", "--format=csv,noheader,nounits" });
            if (code == 0) list.AddRange(ParseNvidia(outp));
        }
        try
        {
            if (OperatingSystem.IsWindows()) AddWindows(list);
            else if (OperatingSystem.IsLinux()) AddLinux(list);
        }
        catch { /* extra adapters are optional; NVIDIA detection above still stands */ }
        return list;
    }

    public static List<GpuInfo> ParseNvidia(string csv)
    {
        var list = new List<GpuInfo>();
        foreach (var line in csv.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = line.Split(',', StringSplitOptions.TrimEntries);
            if (p.Length < 4 || !int.TryParse(p[0], out var index)) continue;
            double.TryParse(p[3], System.Globalization.CultureInfo.InvariantCulture, out var mb);
            list.Add(new GpuInfo(p[1], p[2], Math.Round(mb / 1024.0, 1), false, index));
        }
        return list;
    }

    static bool LooksIntegrated(string name) =>
        new[] { "Iris", "UHD Graphics", "HD Graphics", "Radeon(TM) Graphics", "Radeon Graphics" }.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));

    /// <summary>AMD / Intel adapters from the display class key (WMI caps memory at 4 GB, the registry does not).</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static void AddWindows(List<GpuInfo> list)
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        if (root == null) return;
        foreach (var sub in root.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
        {
            using var k = root.OpenSubKey(sub);
            var name = k?.GetValue("DriverDesc") as string;
            var id = k?.GetValue("MatchingDeviceId") as string;
            if (name == null || id == null || !id.StartsWith("pci\\", StringComparison.OrdinalIgnoreCase)) continue;   // skip virtual displays
            if (id.Contains("ven_10de", StringComparison.OrdinalIgnoreCase) && list.Any(g => g.Nvidia)) continue;       // already from nvidia-smi
            if (list.Any(g => g.Name == name)) continue;                                                               // stale duplicate entry
            var bytes = k!.GetValue("HardwareInformation.qwMemorySize") is long q ? q : 0;
            list.Add(new GpuInfo(name, name, Math.Round(bytes / 1024.0 / 1024 / 1024, 1), LooksIntegrated(name)));
        }
    }

    static void AddLinux(List<GpuInfo> list)
    {
        if (!Directory.Exists("/sys/class/drm")) return;
        foreach (var card in Directory.GetDirectories("/sys/class/drm", "card?"))
        {
            var file = Path.Combine(card, "device", "mem_info_vram_total");   // amdgpu
            if (!File.Exists(file) || !long.TryParse(File.ReadAllText(file).Trim(), out var bytes)) continue;
            var name = "AMD GPU " + Path.GetFileName(card);
            list.Add(new GpuInfo(name, name, Math.Round(bytes / 1024.0 / 1024 / 1024, 1), false));
        }
    }

    /// <summary>The saved card, else the discrete card with the most memory.</summary>
    public static GpuInfo? Pick(IReadOnlyList<GpuInfo> all, string? saved) =>
        all.FirstOrDefault(g => g.Key == saved)
        ?? all.OrderBy(g => g.Integrated).ThenByDescending(g => g.VramGb).FirstOrDefault();

    /// <summary>Cards chosen for Strata (NVIDIA indices). Empty = let Strata assign the cards itself.</summary>
    public static List<int> StrataSelection(IReadOnlyList<GpuInfo> all) =>
        (ModelSettings.LoadStrataGpus() ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(s => int.TryParse(s, out var i) ? i : -1)
        .Where(i => all.Any(g => g.CudaIndex == i)).Distinct().OrderBy(i => i).ToList();
}
