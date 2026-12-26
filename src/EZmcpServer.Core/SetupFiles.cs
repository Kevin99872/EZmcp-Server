using System.Diagnostics;
using System.Security.Cryptography;

namespace EZmcpServer.Core;

/// <summary>Installs from inside this program: quietly through a package manager when there is one, otherwise by downloading
/// the vendor's own installer and opening it, so the user only has to approve it. Nobody is sent to a web page.</summary>
public static class SetupFiles
{
    /// <summary>Signer is the publisher the file must be signed by on Windows ("" = any valid signature).</summary>
    record Source(string Url, string Name, string Signer = "", string? Sha256 = null);

    const string NodeDist = "https://nodejs.org/dist/latest-v26.x/";
    static bool Arm => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64;

    static Source? Find(string id)
    {
        if (OperatingSystem.IsWindows()) return id switch
        {
            "node" => new(NodeDist, Arm ? "-arm64.msi" : "-x64.msi", "OpenJS Foundation"),      // exact name and hash: see Resolve
            "ollama" => new("https://ollama.com/download/OllamaSetup.exe", "OllamaSetup.exe", "Ollama Inc."),
            "docker" => new($"https://desktop.docker.com/win/main/{(Arm ? "arm64" : "amd64")}/Docker%20Desktop%20Installer.exe", "DockerDesktopInstaller.exe", "Docker Inc"),
            "lmstudio" => new($"https://lmstudio.ai/download/latest/win32/{(Arm ? "arm64" : "x64")}", "LM-Studio-Setup.exe"),
            _ => null,
        };
        if (OperatingSystem.IsMacOS()) return id switch
        {
            "node" => new(NodeDist, ".pkg"),
            "ollama" => new("https://ollama.com/download/Ollama.dmg", "Ollama.dmg"),
            "docker" => new($"https://desktop.docker.com/mac/main/{(Arm ? "arm64" : "amd64")}/Docker.dmg", "Docker.dmg"),
            "lmstudio" when Arm => new("https://lmstudio.ai/download/latest/darwin/arm64", "LM-Studio.dmg"),
            _ => null,
        };
        return null;
    }

    /// <summary>Can be installed without leaving this program or opening a terminal.</summary>
    public static bool Can(Component c) => !c.Unsupported && (Installers.Silent(c) != null || Find(c.Id) != null);

    /// <summary>What InstallAsync is going to do, for the user to read first.</summary>
    public static string Describe(Component c)
    {
        if (Installers.Silent(c) is { } run) return $"{Path.GetFileNameWithoutExtension(run.File)} {string.Join(' ', run.Args)}";
        return Find(c.Id) is { } s ? L.T("fetch.plan", s.Url) : "";
    }

    /// <summary>True when the component is there afterwards. Progress gets a percentage while downloading, else null.</summary>
    public static async Task<bool> InstallAsync(Component c, Action<string> log, Action<string, double?> progress, CancellationToken ct = default)
    {
        if (c.Installed) return true;
        if (Installers.Silent(c) is { } run)
        {
            progress(L.T("setup.installing", c.Name), null);
            log($"> {Describe(c)}");
            // an installer is never killed halfway: stopping takes effect after it
            var code = await ProcessRunner.StreamAsync(run.File, run.Args, log);
            Detector.RefreshPath();
            // package managers report "already installed" and "reboot later" as errors, so look for the program itself
            if (c.Installed) { log(L.T("inst.done", c.Name)); return true; }
            log(L.T("inst.failed", c.Name, code));
            ct.ThrowIfCancellationRequested();
        }
        if (Find(c.Id) is not { } source) return false;

        var file = await DownloadAsync(await Resolve(source, ct), c.Name, log, progress, ct);
        progress(L.T("fetch.approve", c.Name), null);
        log(L.T("fetch.approve", c.Name));
        if (OperatingSystem.IsWindows())
        {
            using var p = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            if (p != null) await p.WaitForExitAsync(ct);
            // some installers hand over to a second process and return early
            await WaitFor(c, TimeSpan.FromSeconds(20), ct);
        }
        else
        {
            using var p = Process.Start(new ProcessStartInfo("/usr/bin/open") { ArgumentList = { file }, UseShellExecute = false });
            await WaitFor(c, TimeSpan.FromMinutes(30), ct);
        }
        log(c.Installed ? L.T("inst.done", c.Name) : L.T("fetch.notdone", c.Name));
        return c.Installed;
    }

    static async Task WaitFor(Component c, TimeSpan limit, CancellationToken ct)
    {
        var end = DateTime.UtcNow + limit;
        Detector.RefreshPath();
        while (!c.Installed && DateTime.UtcNow < end) { await Task.Delay(1000, ct); Detector.RefreshPath(); }
    }

    /// <summary>Node.js puts the version in its file names; the checksum list next to them says which one is current.</summary>
    static async Task<Source> Resolve(Source s, CancellationToken ct)
    {
        if (s.Url != NodeDist) return s;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var line = (await http.GetStringAsync(NodeDist + "SHASUMS256.txt", ct)).Split('\n').Select(l => l.Trim().Split("  "))
            .First(l => l.Length == 2 && l[1].EndsWith(s.Name) && !l[1].Contains('/'));
        return s with { Url = NodeDist + line[1], Name = line[1], Sha256 = line[0] };
    }

    static async Task<string> DownloadAsync(Source s, string name, Action<string> log, Action<string, double?> progress, CancellationToken ct)
    {
        var dir = Path.Combine(Settings.Dir, "downloads");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, s.Name);
        var part = path + ".part";
        log(L.T("fetch.from", s.Url));
        using (var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
        using (var res = await http.GetAsync(s.Url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            res.EnsureSuccessStatusCode();
            var total = res.Content.Headers.ContentLength;
            await using var from = await res.Content.ReadAsStreamAsync(ct);
            await using var to = File.Create(part);
            var buffer = new byte[1 << 17];
            long got = 0; var shown = DateTime.MinValue;
            while (await from.ReadAsync(buffer, ct) is > 0 and var n)
            {
                await to.WriteAsync(buffer.AsMemory(0, n), ct);
                got += n;
                if (DateTime.UtcNow - shown < TimeSpan.FromMilliseconds(250)) continue;
                shown = DateTime.UtcNow;
                progress(L.T("fetch.loading", name, Math.Round(got / 1e6), total is { } t ? Math.Round(t / 1e6) : "?"), total is > 0 ? 100.0 * got / total : null);
            }
            if (total is { } all && got != all) throw new IOException(L.T("fetch.broken", name));
        }
        if (s.Sha256 != null)
        {
            await using var f = File.OpenRead(part);
            if (!Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).Equals(s.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException(L.T("fetch.broken", name));
        }
        File.Move(part, path, true);
        if (OperatingSystem.IsWindows()) await CheckSignature(path, s.Signer, name, ct);
        // mark it as downloaded, so macOS checks the signature when the user opens it
        else await ProcessRunner.RunAsync("/usr/bin/xattr", new[] { "-w", "com.apple.quarantine", "0081;00000000;EZmcp-Server;", path }, ct);
        return path;
    }

    static async Task CheckSignature(string path, string signer, string name, CancellationToken ct)
    {
        var (_, output) = await ProcessRunner.RunAsync("powershell.exe", new[] { "-NoProfile", "-Command",
            $"$s = Get-AuthenticodeSignature -LiteralPath '{path.Replace("'", "''")}'; \"$($s.Status)|$($s.SignerCertificate.Subject)\"" }, ct);
        if (output.Trim().StartsWith("Valid|CN=") && output.Replace("\"", "").Contains("|CN=" + signer)) return;
        File.Delete(path);
        throw new IOException(L.T("fetch.unsigned", name));
    }
}
