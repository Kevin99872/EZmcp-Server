using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace EZmcpServer.Core;

public record GpuLoad(int Index, string Name, double UsePct, double MemUsedGb, double MemTotalGb, double? TempC, double? PowerW);
public record ProcLoad(string Name, int Pid, double MemGb);
public record Sample(double? CpuPct, double RamUsedGb, double RamTotalGb, List<GpuLoad> Gpus, List<ProcLoad> Processes, List<string> Loaded);

/// <summary>Read-only live resource sampling. Keep one instance: CPU load is the difference between two calls.</summary>
public class ResourceMonitor
{
    static readonly string[] Runtimes = { "ollama", "ollama app", "ollama_llama_server", "llama-server", "koboldcpp", "LM Studio", "lms", "strata", "python", "vllm", "mtplx", "omlx", "vmmem", "vmmemWSL", "opencode", "hermes" };
    long _idle, _total;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(1) };

    public async Task<Sample> SampleAsync()
    {
        var (used, total) = Memory();
        return new Sample(Cpu(), used, total, await GpuAsync(), Processes(), await LoadedAsync());
    }

    static double Gb(double bytes) => Math.Round(bytes / 1024 / 1024 / 1024, 1);

    static async Task<List<GpuLoad>> GpuAsync()
    {
        var list = new List<GpuLoad>();
        if (Detector.Which("nvidia-smi") is not { } smi) return list;
        var (code, outp) = await ProcessRunner.RunAsync(smi, new[] { "--query-gpu=index,name,utilization.gpu,memory.used,memory.total,temperature.gpu,power.draw", "--format=csv,noheader,nounits" });
        return code == 0 ? ParseGpu(outp) : list;
    }

    public static List<GpuLoad> ParseGpu(string csv)
    {
        var list = new List<GpuLoad>();
        foreach (var line in csv.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = line.Split(',', StringSplitOptions.TrimEntries);
            if (p.Length < 7 || !int.TryParse(p[0], out var index)) continue;
            double? N(string s) => double.TryParse(s, CultureInfo.InvariantCulture, out var d) ? d : null;   // "[N/A]" on some cards
            list.Add(new GpuLoad(index, p[1], N(p[2]) ?? 0, Math.Round((N(p[3]) ?? 0) / 1024, 1), Math.Round((N(p[4]) ?? 0) / 1024, 1), N(p[5]), N(p[6])));
        }
        return list;
    }

    static List<ProcLoad> Processes()
    {
        var list = new List<ProcLoad>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (Runtimes.Any(n => p.ProcessName.Equals(n, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new ProcLoad(p.ProcessName, p.Id, Gb(p.WorkingSet64)));
                }
                catch { /* the process ended or is protected */ }
            }
        }
        return list.OrderByDescending(x => x.MemGb).Take(8).ToList();
    }

    static async Task<List<string>> LoadedAsync()
    {
        var list = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(await Http.GetStringAsync("http://127.0.0.1:11434/api/ps"));
            foreach (var m in doc.RootElement.GetProperty("models").EnumerateArray())
            {
                var size = m.TryGetProperty("size", out var s) ? Gb(s.GetInt64()) : 0;
                var vram = m.TryGetProperty("size_vram", out var v) ? Gb(v.GetInt64()) : 0;
                list.Add($"{m.GetProperty("name").GetString()}  {size} GB (VRAM {vram} GB)");
            }
        }
        catch { /* ollama not running */ }
        return list;
    }

    // ---- CPU and RAM ----
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus s);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    static (double Used, double Total) Memory()
    {
        if (OperatingSystem.IsWindows())
        {
            var s = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref s)) return (Gb(s.TotalPhys - s.AvailPhys), Gb(s.TotalPhys));
        }
        else if (File.Exists("/proc/meminfo"))
        {
            var kv = File.ReadAllLines("/proc/meminfo").Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .ToDictionary(a => a[0].TrimEnd(':'), a => double.Parse(a[1], CultureInfo.InvariantCulture) * 1024);
            return (Gb(kv["MemTotal"] - kv["MemAvailable"]), Gb(kv["MemTotal"]));
        }
        var info = GC.GetGCMemoryInfo();
        return (Gb(info.MemoryLoadBytes), Gb(info.TotalAvailableMemoryBytes));
    }

    /// <summary>Null on the first call (nothing to compare with) and where the counters are unavailable.</summary>
    double? Cpu()
    {
        long idle, total;
        if (OperatingSystem.IsWindows())
        {
            if (!GetSystemTimes(out idle, out var kernel, out var user)) return null;
            total = kernel + user;      // kernel time includes idle
        }
        else if (File.Exists("/proc/stat"))
        {
            var v = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(long.Parse).ToArray();
            idle = v[3] + v[4]; total = v.Take(8).Sum();
        }
        else return null;
        var (di, dt) = (idle - _idle, total - _total);
        var first = _total == 0;
        (_idle, _total) = (idle, total);
        return first || dt <= 0 ? null : Math.Round(100.0 * (dt - di) / dt, 0);
    }
}
