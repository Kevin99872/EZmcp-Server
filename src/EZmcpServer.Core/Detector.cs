using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace EZmcpServer.Core;

public record EnvInfo(
    string Os, bool IsAppleSilicon, double RamGb, string? GpuName, double VramGb,
    Dictionary<string, string?> Tools, bool OllamaRunning, List<string> OllamaModels);

public static class Detector
{
    public static readonly string[] ToolNames = { "ollama", "mtplx", "omlx", "node", "npx", "uvx", "python", "docker" };

    public static string? Which(string name)
    {
        var exts = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : new[] { "" };
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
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

        string? gpu = null; double vram = 0;
        if (Which("nvidia-smi") is { } smi)
        {
            var (code, outp) = await ProcessRunner.RunAsync(smi, new[] { "--query-gpu=name,memory.total", "--format=csv,noheader,nounits" });
            if (code == 0)
            {
                var first = outp.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Split(',');
                if (first is { Length: >= 2 })
                {
                    gpu = first[0].Trim();
                    if (double.TryParse(first[1].Trim(), out var mb)) vram = mb / 1024.0;
                }
            }
        }
        else if (apple) { gpu = "Apple Silicon (unified memory)"; vram = ram; }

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

        return new EnvInfo(RuntimeInformation.OSDescription, apple, Math.Round(ram, 1), gpu, Math.Round(vram, 1), tools, running, models);
    }

    public static string Describe(EnvInfo e)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"{L.T("env.os")}: {e.Os}");
        sb.AppendLine($"{L.T("env.ram")}: {e.RamGb} GB");
        sb.AppendLine($"{L.T("env.gpu")}: {(e.GpuName == null ? L.T("env.none") : $"{e.GpuName} ({e.VramGb} GB)")}");
        foreach (var (n, p) in e.Tools)
            sb.AppendLine($"  {n,-8} {(p == null ? "✗ " + L.T("env.missing") : "✓ " + p)}");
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
