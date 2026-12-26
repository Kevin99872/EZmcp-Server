using System.Diagnostics;
using System.Text.Json;

namespace EZmcpServer.Core;

/// <summary>Runs the chosen framework's server in the background, so nobody has to paste the launch command into a terminal.
/// The server outlives this program: agent tools keep working after the window is closed.</summary>
public static class ModelServer
{
    record Running(int Pid, long Started, string Framework);

    static readonly SemaphoreSlim Gate = new(1, 1);
    static string StatePath => Path.Combine(Settings.Dir, "server.json");
    public static string LogPath => Path.Combine(Settings.Dir, "server.log");

    /// <summary>False when the launch command still has a gap to fill in (no model picked), or asks questions in the terminal.</summary>
    public static bool CanStart(Framework fw) => fw.Id != "strata" && (fw.Id == "ollama" || !Launch.Build(fw).Contains('<'));

    public static Task<bool> RespondsAsync(Framework fw, CancellationToken ct = default) =>
        Readiness.RespondsAsync(Agents.DefaultEndpoint(fw).BaseUrl, ct);

    /// <summary>The server started from here, if it is still running. A process id can be reused, so the start time must match too.</summary>
    static (Process Process, string Framework)? Ours()
    {
        try
        {
            if (!File.Exists(StatePath) || JsonSerializer.Deserialize<Running>(File.ReadAllText(StatePath)) is not { } s) return null;
            var p = Process.GetProcessById(s.Pid);
            return !p.HasExited && p.StartTime.ToUniversalTime().Ticks == s.Started ? (p, s.Framework) : null;
        }
        catch { return null; }      // no such process any more, or an unreadable file
    }

    /// <summary>Which framework's server was started from here and is still running.</summary>
    public static string? Started => Ours()?.Framework;

    public static async Task<(bool Ok, string Message)> StartAsync(Framework fw, GpuInfo? card, Action<string>? log = null, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var url = Agents.DefaultEndpoint(fw).BaseUrl;
            if (await RespondsAsync(fw, ct)) return (true, L.T("server.already", fw.Name, url));
            if (!CanStart(fw)) return (false, L.T("server.cannot", fw.Name));

            Stop();         // ours, but not answering: a different framework, or one that hangs
            var script = Agents.WriteServeScript(fw, card);
            Directory.CreateDirectory(Settings.Dir);
            File.WriteAllText(LogPath, "");
            using var p = Spawn(script);
            File.WriteAllText(StatePath, JsonSerializer.Serialize(new Running(p.Id, p.StartTime.ToUniversalTime().Ticks, fw.Id)));
            log?.Invoke(L.T("server.starting", fw.Name, LogPath));

            // ollama answers once it has looked at the graphics cards (20 s and more on some laptops); the others load (and maybe download) theirs before they answer
            var limit = DateTime.UtcNow + (fw.Id == "ollama" ? TimeSpan.FromMinutes(3) : TimeSpan.FromMinutes(60));
            DateTime? exited = null;
            var last = "";
            try
            {
                while (DateTime.UtcNow < limit)
                {
                    await Task.Delay(1000, ct);
                    if (await RespondsAsync(fw, ct)) return (true, L.T("server.ready", fw.Name, url));
                    var line = LastLine();
                    if (line.Length > 0 && line != last) log?.Invoke(last = line);
                    // "lms server start" returns at once and the app itself serves, so an exit is not a failure right away
                    if (p.HasExited) exited ??= DateTime.UtcNow;
                    if (DateTime.UtcNow - exited > TimeSpan.FromSeconds(10)) break;
                }
            }
            catch (OperationCanceledException) { Stop(); throw; }
            Stop();
            return (false, L.T("server.failed", fw.Name, LastLine(), LogPath));
        }
        finally { Gate.Release(); }
    }

    /// <summary>Stops only what StartAsync started; a server the user runs is left alone. False when there is none.</summary>
    public static bool Stop()
    {
        if (Ours() is not { } s) return false;
        try { s.Process.Kill(entireProcessTree: true); s.Process.WaitForExit(5000); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
        try { File.Delete(StatePath); } catch (IOException) { }
        return true;
    }

    static Process Spawn(string script)
    {
        if (!OperatingSystem.IsWindows())
            return Process.Start(new ProcessStartInfo("/bin/sh")
            {
                ArgumentList = { "-c", "exec nohup sh \"$1\" > \"$2\" 2>&1 < /dev/null", "sh", script, LogPath },
                UseShellExecute = false,
            })!;
        // through the Windows shell: the server must not inherit this program's handles, or a pipe on "ezmcp server start" never closes
        return Process.Start(new ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/d /s /c \"powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File \"{script}\" > \"{LogPath}\" 2>&1\"",
            UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden,
        })!;
    }

    static string LastLine()
    {
        try
        {
            // the server still has the file open for writing
            using var f = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            f.Seek(-Math.Min(f.Length, 4096), SeekOrigin.End);
            using var r = new StreamReader(f);
            return r.ReadToEnd().Split('\n', '\r').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "";
        }
        catch (IOException) { return ""; }
    }
}
