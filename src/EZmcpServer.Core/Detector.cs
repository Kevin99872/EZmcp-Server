using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace EZmcpServer.Core;

public record EnvInfo(
    string Os, bool IsAppleSilicon, double RamGb, List<GpuInfo> Gpus,
    Dictionary<string, string?> Tools, bool OllamaRunning, List<string> OllamaModels)
{
    /// <summary>The card sizes are judged against (the user's choice, or the biggest discrete one).</summary>
    public GpuInfo? Gpu => Core.Gpus.Pick(Gpus, ModelSettings.LoadGpu());
    public string? GpuName => Gpu?.Name;
    /// <summary>Integrated graphics share system memory, so they count as no dedicated VRAM.</summary>
    public double VramGb => Gpu is { Integrated: false } g ? g.VramGb : 0;
}

public static class Detector
{
    public static readonly string[] ToolNames = { "ollama", "mtplx", "omlx", "node", "npx", "uvx", "python", "docker" };

    public static string? Which(string name)
    {
        var exts = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : new[] { "" };
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        // include what installers added after this program started
        if (OperatingSystem.IsWindows())
            path += ";" + Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine) + ";" + Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        var dirs = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Distinct();
        foreach (var d in dirs)
            foreach (var e in exts.Prepend(""))
            {
                try
                {
                    var p = Path.Combine(d.Trim('"'), name + e);
                    if (File.Exists(p)) return p;
                }
                catch { }
            }
        return null;
    }

    public static async Task<EnvInfo> DetectAsync()
    {
        var tools = ToolNames.ToDictionary(n => n, n => Which(n));
        var apple = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024 / 1024;

        var gpus = await Core.Gpus.DetectAsync();
        if (apple && gpus.Count == 0) gpus.Add(new GpuInfo("apple", "Apple Silicon (unified memory)", Math.Round(ram, 1), false));

        var running = false; var models = new List<string>();
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var json = await http.GetStringAsync("http://127.0.0.1:11434/api/tags");
            running = true;
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("models", out var arr))
                foreach (var m in arr.EnumerateArray())
                    if (m.TryGetProperty("name", out var n)) models.Add(n.GetString() ?? "");
        }
        catch { }

        return new EnvInfo(RuntimeInformation.OSDescription, apple, Math.Round(ram, 1), gpus, tools, running, models);
    }

    public static string Describe(EnvInfo e)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"{L.T("env.os")}: {e.Os}");
        sb.AppendLine($"{L.T("env.ram")}: {e.RamGb} GB");
        if (e.Gpus.Count == 0) sb.AppendLine($"{L.T("env.gpu")}: {L.T("env.none")}");
        foreach (var g in e.Gpus) sb.AppendLine($"{L.T("env.gpu")} {(g.CudaIndex?.ToString() ?? "-")}: {g.Label}{(g.Key == e.Gpu?.Key ? "  *" : "")}");
        foreach (var (n, p) in e.Tools)
            sb.AppendLine($"  {n,-8} {(p == null ? "[--] " + L.T("env.missing") : "[OK] " + p)}");
        sb.AppendLine($"{L.T("env.ollama.run")}: {(e.OllamaRunning ? L.T("env.running") : L.T("env.stopped"))}");
        if (e.OllamaModels.Count > 0) sb.AppendLine($"{L.T("env.models")}: {string.Join(", ", e.OllamaModels)}");
        if (!e.IsAppleSilicon) sb.AppendLine(L.T("env.mlx.na"));
        return sb.ToString();
    }
}

public static class ProcessRunner
{
    public static async Task<(int Code, string Output)> RunAsync(string file, IEnumerable<string> args, CancellationToken ct = default)
    {
        try
        {
            var psi = new ProcessStartInfo(file)
            {
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEndAsync(ct);
            var e = p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            return (p.ExitCode, (await o) + (await e));
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }
}
