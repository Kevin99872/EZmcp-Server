using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EZmcpServer.Core;

/// <summary>Who can reach the model server. Local is the default; Public has to be chosen on purpose.</summary>
public enum Exposure { Local, Lan, Public }

public record DeployOptions(Exposure Exposure, int Port, string? PublicUrl, Endpoint Endpoint, IReadOnlyList<Agent> Agents, IReadOnlyList<McpServerDef> Servers);
public record DeployResult(string Folder, string ClientZip, string ServerScript, string ClientUrl);

/// <summary>Builds the deployment bundle: a one-click client package and the script that serves it.
/// The model server stays on 127.0.0.1; clients only reach the key-checking gateway.</summary>
public static class Deploy
{
    public const int DefaultPort = 8787;
    public static string Folder => Path.Combine(Settings.Dir, "deploy");
    public static string KeyFile => Path.Combine(Settings.Dir, "gateway.key");

    public static string Key()
    {
        if (File.Exists(KeyFile) && File.ReadAllText(KeyFile).Trim() is { Length: >= 32 } existing) return existing;
        Directory.CreateDirectory(Settings.Dir);
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        File.WriteAllText(KeyFile, key);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(KeyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return key;
    }

    public static string? LanAddress() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .Select(n => n.GetIPProperties())
        .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))   // skips virtual adapters
        .SelectMany(p => p.UnicastAddresses)
        .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();

    /// <summary>This machine's Tailscale Funnel address, when Tailscale is signed in.</summary>
    public static async Task<string?> TailscaleUrlAsync()
    {
        if (Detector.Which("tailscale") is not { } exe) return null;
        var (code, output) = await ProcessRunner.RunAsync(exe, new[] { "status", "--json" });
        if (code != 0) return null;
        try
        {
            using var doc = JsonDocument.Parse(output[output.IndexOf('{')..]);
            var name = doc.RootElement.GetProperty("Self").GetProperty("DNSName").GetString()?.TrimEnd('.');
            return string.IsNullOrEmpty(name) ? null : "https://" + name;
        }
        catch { return null; }
    }

    /// <summary>The CLI program, which hosts the gateway; the GUI finds it beside itself in the build tree.</summary>
    public static string? CliPath()
    {
        var name = "EZmcpServer.Cli" + (OperatingSystem.IsWindows() ? ".exe" : "");
        var here = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(here, name),
            Path.GetFullPath(Path.Combine(here, "..", "..", "..", "..", "EZmcpServer.Cli", "bin",
                new DirectoryInfo(here.TrimEnd(Path.DirectorySeparatorChar)).Parent!.Name, "net10.0", name)),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public static async Task<DeployResult> BuildAsync(DeployOptions o, Framework fw, EnvInfo env)
    {
        if (o.Port is < 1024 or > 65535) throw new ArgumentException(L.T("deploy.badport"));
        if (!Agents.Valid(o.Endpoint)) throw new ArgumentException(L.T("agent.badendpoint"));
        if (new Uri(o.Endpoint.BaseUrl).Port == o.Port) throw new ArgumentException(L.T("deploy.sameport"));
        var cli = CliPath() ?? throw new InvalidOperationException(L.T("deploy.nocli"));

        var url = o.Exposure switch
        {
            Exposure.Local => $"http://127.0.0.1:{o.Port}",
            Exposure.Lan => $"http://{LanAddress() ?? throw new InvalidOperationException(L.T("deploy.nolan"))}:{o.Port}",
            _ => (string.IsNullOrWhiteSpace(o.PublicUrl) ? await TailscaleUrlAsync() : o.PublicUrl.Trim())?.TrimEnd('/')
                 ?? throw new InvalidOperationException(L.T("deploy.nourl")),
        };
        if (o.Exposure == Exposure.Public && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && u.PathAndQuery == "/"))
            throw new ArgumentException(L.T("deploy.https"));

        var key = Key();
        var client = Path.Combine(Folder, "client");
        var server = Path.Combine(Folder, "server");
        foreach (var d in new[] { client, server }) { if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); }

        WriteClient(client, o, url, key, env);
        var zip = Path.Combine(Folder, "client.zip");
        File.Delete(zip);
        ZipFile.CreateFromDirectory(client, zip);
        var script = WriteServer(server, o, fw, env, url, cli);
        return new DeployResult(Folder, zip, script, url + "/v1");
    }

    static void WriteClient(string dir, DeployOptions o, string url, string key, EnvInfo env)
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var neutral = new List<string[]>();
        var ids = new List<string>();
        foreach (var s in o.Servers)
        {
            // clients may run another OS: keep the command neutral and leave this machine's paths and secrets out
            if (Agents.Command(s, env)?.Command.ToList() is not { } cmd) continue;
            if (cmd is ["cmd", "/c", ..]) cmd.RemoveRange(0, 2);
            ids.Add(s.Id);
            neutral.Add(cmd.Select(a => documents.Length > 0 && a.StartsWith(documents) ? "{DOCS}" + a[documents.Length..].Replace('\\', '/') : a).ToArray());
        }
        // the same edits this computer would make, with the address, key and folders left for the client to fill in
        object Files(Agent agent, bool windows, bool v1)
        {
            var servers = neutral.Select((cmd, i) => new McpCommand(ids[i], windows && cmd[0] == "npx" ? new[] { "cmd", "/c" }.Concat(cmd).ToArray() : cmd));
            var target = new Target("{URL}", o.Endpoint.Model, o.Endpoint.Context, "{KEY}", agent.SupportsMcp ? servers.ToList() : new List<McpCommand>(), v1);
            return agent.Files(target).Select(f => new
            {
                name = f.Name, format = f.Format, blocker = f.Blocker,
                edits = f.Edits.Select(e => new { path = e.Path, value = e.Value, when = e.When.ToString(), unless = e.Unless, match = e.Match, unlessFile = e.UnlessFile }),
            });
        }
        var config = new
        {
            baseUrl = url + "/v1", apiKey = key,
            agents = o.Agents.Select(a => new
            {
                id = a.Id, name = a.Name, root = new { windows = a.Root.Windows, unix = a.Root.Unix },
                variables = a.Root.Variables.Select(v => new { name = v.Name, suffix = v.Suffix, unixOnly = v.UnixOnly }),
                onlyModel = a.OnlyModel is { } only ? new { model = only.Model, url = only.Url } : null,
                files = a.Id == "opencode"
                    ? new Dictionary<string, object> { ["windows"] = Files(a, true, false), ["unix"] = Files(a, false, false), ["windowsV1"] = Files(a, true, true), ["unixV1"] = Files(a, false, true) }
                    : new Dictionary<string, object> { ["windows"] = Files(a, true, false), ["unix"] = Files(a, false, false) },
            }),
        };
        File.WriteAllText(Path.Combine(dir, "config.json"), JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(dir, "deploy.py"), DeployScripts.Python.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(dir, "deploy.cmd"), DeployScripts.Cmd.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        File.WriteAllText(Path.Combine(dir, "deploy.sh"), DeployScripts.Shell.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(dir, "README.txt"), DeployScripts.Readme, new UTF8Encoding(true));
    }

    static string WriteServer(string dir, DeployOptions o, Framework fw, EnvInfo env, string url, string cli)
    {
        var win = OperatingSystem.IsWindows();
        var serve = Agents.WriteServeScript(fw, env.Gpu);
        var backend = o.Endpoint.BaseUrl.TrimEnd('/');
        var target = backend.EndsWith("/v1") ? backend[..^3] : backend;
        var listen = o.Exposure == Exposure.Lan ? "0.0.0.0" : "127.0.0.1";
        var funnel = o.Exposure == Exposure.Public && new Uri(url).Host.EndsWith(".ts.net");
        string Ps(string s) => "'" + s.Replace("'", "''") + "'";
        string Sh(string s) => "'" + s.Replace("'", "'\\''") + "'";
        var gateway = $"gateway --port {o.Port} --listen {listen} --target " + (win ? Ps(target) : Sh(target));

        var lines = new List<string>();
        var ready = L.Pick("模型伺服器就緒後按 Enter", "Press Enter when the model server is ready");
        var address = L.Pick("使用者端連線位址：", "Client URL: ") + url + "/v1";
        if (win)
        {
            lines.Add($"try {{ Invoke-WebRequest {Ps(backend + "/models")} -UseBasicParsing -TimeoutSec 2 | Out-Null }} catch {{");
            lines.Add($"    Start-Process powershell -ArgumentList '-NoExit','-NoProfile','-ExecutionPolicy','RemoteSigned','-File',{Ps("\"" + serve + "\"")}");
            lines.Add($"    Read-Host {Ps(ready)}");
            lines.Add("}");
            lines.Add($"Write-Host {Ps(address)}");
            if (funnel)
            {
                lines.Add($"Start-Process {Ps(cli)} -ArgumentList {Ps(gateway.Replace("'", ""))}");
                lines.Add($"Write-Host {Ps(L.Pick("公開中：此視窗開啟期間，外網可以連線。按 Ctrl+C 停止。", "PUBLIC: reachable from the internet while this window is open. Ctrl+C stops it."))} -ForegroundColor Yellow");
                lines.Add($"tailscale funnel {o.Port}");
            }
            else lines.Add($"& {Ps(cli)} {gateway}");
        }
        else
        {
            lines.Add($"curl -fsS -m 2 {Sh(backend + "/models")} >/dev/null 2>&1 || {{ sh {Sh(serve)} & echo {Sh(ready)}; read _; }}");
            lines.Add($"echo {Sh(address)}");
            if (funnel)
            {
                lines.Add($"{Sh(cli)} {gateway} &");
                lines.Add("trap 'kill $!' EXIT INT TERM");
                lines.Add($"echo {Sh(L.Pick("公開中：執行期間外網可以連線。按 Ctrl+C 停止。", "PUBLIC: reachable from the internet while this runs. Ctrl+C stops it."))}");
                lines.Add($"tailscale funnel {o.Port}");
            }
            else lines.Add($"{Sh(cli)} {gateway}");
        }
        var path = Path.Combine(dir, win ? "start-server.ps1" : "start-server.sh");
        File.WriteAllText(path, string.Join(win ? "\r\n" : "\n", lines) + (win ? "\r\n" : "\n"), new UTF8Encoding(win));
        return path;
    }
}
