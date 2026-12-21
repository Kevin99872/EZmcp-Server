using System.Text.Json;
using System.Text.Json.Nodes;

namespace EZmcpServer.Core;

public enum ClientTarget { Desktop, Cursor, Project, Custom }

public static class ConfigPaths
{
    public static string Resolve(ClientTarget c, string? custom)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return c switch
        {
            ClientTarget.Cursor => Path.Combine(home, ".cursor", "mcp.json"),
            ClientTarget.Project => Path.Combine(Directory.GetCurrentDirectory(), ".mcp.json"),
            ClientTarget.Custom => custom ?? throw new ArgumentException("custom path required"),
            _ => OperatingSystem.IsWindows()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude", "claude_desktop_config.json")
                : OperatingSystem.IsMacOS()
                    ? Path.Combine(home, "Library", "Application Support", "Claude", "claude_desktop_config.json")
                    : Path.Combine(home, ".config", "Claude", "claude_desktop_config.json"),
        };
    }

    public static bool TryParse(string? s, out ClientTarget c)
    {
        c = ClientTarget.Desktop;
        switch (s?.ToLowerInvariant())
        {
            case null: case "": case "desktop": return true;
            case "cursor": c = ClientTarget.Cursor; return true;
            case "project": c = ClientTarget.Project; return true;
            default: return false;
        }
    }
}

public static class ConfigWriter
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static JsonObject Read(string path)
    {
        if (!File.Exists(path)) return new JsonObject();
        var text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text)) return new JsonObject();
        return JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
               ?? throw new InvalidDataException("config root is not an object");
    }

    /// <summary>Merge entries into mcpServers, keeping all other keys. Returns backup path (or null).</summary>
    public static string? Write(string path, Dictionary<string, JsonObject> entries, out List<string> updated)
    {
        var root = Read(path);
        var servers = root["mcpServers"] as JsonObject ?? new JsonObject();
        updated = new();
        foreach (var (id, e) in entries)
        {
            if (servers.ContainsKey(id)) updated.Add(id);
            servers[id] = e;
        }
        root["mcpServers"] = servers;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string? backup = null;
        if (File.Exists(path))
        {
            backup = path + ".bak-" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
            File.Copy(path, backup, overwrite: false);
        }
        File.WriteAllText(path, root.ToJsonString(Pretty));
        return backup;
    }

    public static List<string> ListIds(string path) =>
        (Read(path)["mcpServers"] as JsonObject)?.Select(kv => kv.Key).ToList() ?? new();

    public static bool Remove(string path, string id)
    {
        var root = Read(path);
        if (root["mcpServers"] is not JsonObject s || !s.Remove(id)) return false;
        File.Copy(path, path + ".bak-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
        File.WriteAllText(path, root.ToJsonString(Pretty));
        return true;
    }
}

public class BuildRequest
{
    public List<string> Ids { get; set; } = new();
    public ClientTarget Client { get; set; } = ClientTarget.Desktop;
    public string? CustomPath { get; set; }
    public string? Method { get; set; }   // null/"" = auto
    public bool DryRun { get; set; }
}

public record BuildResult(int Ok, int Failed, string ConfigPath);

public static class BuildService
{
    static string Runtime(string kind) => kind switch { "npx" => "npx", "uvx" => "uvx", "pip" => "python", "docker" => "docker", _ => kind };

    public static InstallMethod? Choose(McpServerDef d, EnvInfo env, string? preferred)
    {
        if (!string.IsNullOrEmpty(preferred))
            return d.Methods.FirstOrDefault(m => m.Kind == preferred && env.Tools.GetValueOrDefault(Runtime(m.Kind)) != null);
        return d.Methods.FirstOrDefault(m => env.Tools.GetValueOrDefault(Runtime(m.Kind)) != null);
    }

    public static JsonObject BuildEntry(McpServerDef d, InstallMethod m)
    {
        string cmd; var args = new List<string>();
        switch (m.Kind)
        {
            case "npx":
                // Windows GUI clients can't launch the npx.cmd shim directly; go through cmd /c.
                if (OperatingSystem.IsWindows()) { cmd = "cmd"; args.AddRange(new[] { "/c", "npx", "-y", m.Package }); }
                else { cmd = "npx"; args.AddRange(new[] { "-y", m.Package }); }
                break;
            case "uvx": cmd = "uvx"; args.Add(m.Package); break;
            case "pip": cmd = "python"; args.AddRange(new[] { "-m", m.Module ?? m.Package }); break;
            case "docker":
                cmd = "docker"; args.AddRange(new[] { "run", "-i", "--rm" });
                foreach (var k in d.Env.Keys) { args.Add("-e"); args.Add(k); }
                args.Add(m.Package); break;
            default: throw new NotSupportedException(m.Kind);
        }
        args.AddRange(m.Args);

        var o = new JsonObject { ["command"] = cmd, ["args"] = new JsonArray(args.Select(a => (JsonNode)a).ToArray()) };
        if (d.Env.Count > 0)
        {
            var env = new JsonObject();
            foreach (var (k, v) in d.Env) env[k] = v;
            o["env"] = env;
        }
        return o;
    }

    public static async Task<BuildResult> RunAsync(BuildRequest req, EnvInfo env, Action<string> log, CancellationToken ct = default)
    {
        var path = ConfigPaths.Resolve(req.Client, req.CustomPath);
        log(L.T("log.start", req.Ids.Count, path));
        if (req.Ids.Count == 0) { log(L.T("log.nothing")); return new(0, 0, path); }

        var entries = new Dictionary<string, JsonObject>();
        int fail = 0;
        foreach (var id in req.Ids)
        {
            var d = Catalog.Find(id);
            if (d == null) { log(L.T("log.unknown", id)); fail++; continue; }
            if (!d.Verified) log(L.T("log.unverified", d.Id));

            var m = Choose(d, env, req.Method);
            if (m == null)
            {
                var need = string.Join("/", d.Methods.Select(x => Runtime(x.Kind)).Distinct());
                log(L.T("log.noruntime", d.Id, need)); fail++; continue;
            }

            // Pre-install for methods that need it (npx/uvx fetch on first launch).
            if (!req.DryRun && m.Kind is "pip" or "docker")
            {
                var (file, args) = m.Kind == "pip"
                    ? (env.Tools["python"]!, new[] { "-m", "pip", "install", "--upgrade", m.Package })
                    : (env.Tools["docker"]!, new[] { "pull", m.Package });
                log(L.T("log.prefetch", d.Id, $"{Path.GetFileNameWithoutExtension(file)} {string.Join(' ', args)}"));
                var (code, outp) = await ProcessRunner.RunAsync(file, args, ct);
                if (code != 0) { log(L.T("log.prefetchfail", d.Id, outp.Trim().Split('\n').LastOrDefault() ?? code.ToString())); fail++; continue; }
            }

            var entry = BuildEntry(d, m);
            entries[d.Id] = entry;
            if (req.DryRun) log(L.T("log.dry", d.Id, entry.ToJsonString()));
        }

        if (!req.DryRun && entries.Count > 0)
        {
            var backup = ConfigWriter.Write(path, entries, out var updated);
            if (backup != null) log(L.T("log.backup", backup));
            foreach (var id in entries.Keys)
                log(L.T(updated.Contains(id) ? "log.updated" : "log.added", id, entries[id]["command"]));
            log(L.T("log.written", path));
        }
        log(L.T("log.done", entries.Count, fail));
        return new(entries.Count, fail, path);
    }
}
