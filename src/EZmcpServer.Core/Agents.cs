using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

public record Endpoint(string BaseUrl, string Model, int? Context);
/// <summary>A config file as it will be written. Original is null for a new file.
/// Changes holds only what this tool sets, so the user's own settings are never shown.</summary>
public record AgentPlan(string Path, string? Original, string Content, string Changes);
public record Agent(string Id, string Name, bool SupportsMcp);

/// <summary>Points open-source coding agents at the local model server.</summary>
public static class Agents
{
    public static readonly List<Agent> All = new()
    {
        new("opencode", "OpenCode", true),
        new("hermes", "Hermes Agent", true),
        new("aider", "Aider", false),
    };

    public static Agent? Find(string id) => All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string ConfigPath(Agent a) => a.Id switch
    {
        "opencode" => System.IO.Path.Combine(Home, ".config", "opencode", "opencode.json"),
        "hermes" => System.IO.Path.Combine(HermesHome, "config.yaml"),
        _ => System.IO.Path.Combine(Home, ".aider.conf.yml"),
    };

    static string HermesHome => Environment.GetEnvironmentVariable("HERMES_HOME") is { Length: > 0 } h ? h
        : OperatingSystem.IsWindows() ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hermes")
        : System.IO.Path.Combine(Home, ".hermes");

    /// <summary>Where the chosen framework serves its OpenAI-compatible API, from its defaults and the saved options.</summary>
    public static Endpoint DefaultEndpoint(Framework fw, EnvInfo? env = null)
    {
        var p = Parameters.Load(fw);
        var port = p.GetValueOrDefault("--port") ?? fw.Id switch
        {
            "ollama" => "11434", "llamacpp" => "9931", "vllm" => "8000", "sglang" => "30000", "lmstudio" => "1234",
            "koboldcpp" => "5001", "strata" or "mlxlm" => "8080", _ => "8000",
        };
        var saved = ModelSettings.Load();
        var colon = saved?.LastIndexOf(':') ?? -1;
        if (fw.Id == "ollama" && saved == null && env != null)
        {
            var best = ModelAdvisor.Recommend(env).Tag;     // prefer something already downloaded
            saved = ModelAdvisor.IsInstalled(best, env) ? best : env.OllamaModels.FirstOrDefault() ?? best;
        }
        var model = fw.Id switch
        {
            "ollama" => Parameters.For(fw).Any(x => x.Scope == ParamScope.Modelfile && p.ContainsKey(x.Key))
                && env != null && ModelAdvisor.IsInstalled("ezmcp-model", env) ? "ezmcp-model" : saved,
            "lmstudio" => p.GetValueOrDefault("--identifier") ?? (colon > 0 ? saved![..colon] : saved),
            _ => colon > 0 ? saved![..colon] : saved,
        };
        var ctxKey = fw.Id switch
        {
            "ollama" => "OLLAMA_CONTEXT_LENGTH", "llamacpp" => "--ctx-size", "vllm" => "--max-model-len",
            "sglang" or "lmstudio" => "--context-length", "koboldcpp" => "--contextsize", _ => "--context",
        };
        int? context = int.TryParse(p.GetValueOrDefault(ctxKey), out var c) && c > 0 ? c : null;
        return new Endpoint($"http://127.0.0.1:{port}/v1", model ?? "", context);
    }

    // values end up inside config files, so only plain URL / model characters are accepted
    public static bool Valid(Endpoint e) =>
        Regex.IsMatch(e.BaseUrl, @"^https?://[\w.\-\[\]:]+(/[\w.\-/]*)?$") && Regex.IsMatch(e.Model, @"^[\w.\-/:]+$");

    static string Str(string s) => JsonSerializer.Serialize(s);

    /// <summary>Build the new file content without writing anything. Throws when an existing file cannot be merged safely.</summary>
    public static AgentPlan Plan(Agent agent, Endpoint e, IReadOnlyList<McpServerDef> servers, EnvInfo env)
    {
        if (!Valid(e)) throw new ArgumentException(L.T("agent.badendpoint"));
        var path = ConfigPath(agent);
        var original = File.Exists(path) ? File.ReadAllText(path) : null;
        var entries = agent.SupportsMcp
            ? servers.Select(s => (s.Id, M: BuildService.Choose(s, env, null))).Where(x => x.M != null)
                .Select(x => (x.Id, Entry: BuildService.BuildEntry(servers.First(s => s.Id == x.Id), x.M!))).ToList()
            : new();
        string content, changes;
        if (agent.Id == "opencode") (content, changes) = OpenCode(path, original, e, entries, IsOpenCodeV1());
        else if (agent.Id == "hermes") (content, changes) = (Hermes(original, e, entries), Hermes(null, e, entries));
        else
        {
            content = Aider(original, e);
            changes = Aider(null, e);
            if (original != null && Regex.IsMatch(original, @"(?m)^openai-api-key\s*:"))
                changes = Regex.Replace(changes, @"(?m)^openai-api-key.*\n", "");     // theirs is kept
        }
        return new AgentPlan(path, original, content, changes);
    }

    /// <summary>OpenCode 1 rejects the V2 keys. Without a command line program (desktop app) assume V2.</summary>
    static bool IsOpenCodeV1()
    {
        if (Detector.Which("opencode") is not { } exe) return false;
        var (file, args) = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
            ? ("cmd.exe", new[] { "/c", exe, "--version" }) : (exe, new[] { "--version" });
        var (code, output) = Task.Run(() => ProcessRunner.RunAsync(file, args)).GetAwaiter().GetResult();
        return code == 0 && output.TrimStart().StartsWith("1.");
    }

    static List<string> CommandOf(JsonObject entry) =>
        new[] { entry["command"]!.GetValue<string>() }.Concat(entry["args"]!.AsArray().Select(a => a!.GetValue<string>())).ToList();

    // V2 format: https://opencode.ai/docs/config/ ; V1 and V2 keys may share a file: /docs/migrate-v1/
    static (string Content, string Changes) OpenCode(string path, string? original, Endpoint e, List<(string Id, JsonObject Entry)> servers, bool v1)
    {
        // a .jsonc file may hold comments that rewriting would destroy
        if (File.Exists(System.IO.Path.ChangeExtension(path, ".jsonc"))) throw new InvalidOperationException(L.T("agent.jsonc"));
        JsonObject root;
        try { root = original == null ? new JsonObject() : JsonNode.Parse(original)!.AsObject(); }
        catch { throw new InvalidOperationException(L.T("agent.unreadable", path)); }

        var changes = new JsonObject();
        static JsonObject Child(JsonObject parent, string key) => parent[key] as JsonObject ?? (JsonObject)(parent[key] = new JsonObject());
        void Set(string[] keys, JsonNode value)
        {
            foreach (var target in new[] { root, changes })
                keys[..^1].Aggregate(target, Child)[keys[^1]] = value.DeepClone();
        }

        root["$schema"] ??= "https://opencode.ai/config.json";
        var model = new JsonObject { ["name"] = e.Model };
        if (e.Context is { } ctx) model["limit"] = new JsonObject { ["context"] = ctx, ["output"] = Math.Min(ctx / 4, 32000) };
        var provider = new JsonObject { ["name"] = "EZmcp (local)" };
        if (v1)
        {
            provider["npm"] = "@ai-sdk/openai-compatible";
            provider["options"] = new JsonObject { ["baseURL"] = e.BaseUrl };
        }
        else
        {
            provider["package"] = "@opencode/ai/providers/openai-compatible";
            provider["settings"] = new JsonObject { ["baseURL"] = e.BaseUrl };
        }
        provider["models"] = new JsonObject { [e.Model] = model };
        Set(new[] { v1 ? "provider" : "providers", "ezmcp" }, provider);
        if (root["model"] == null) Set(new[] { "model" }, "ezmcp/" + e.Model);      // never replace a default the user chose

        foreach (var (id, entry) in servers)
        {
            var item = new JsonObject
            {
                ["type"] = "local",
                ["command"] = new JsonArray(CommandOf(entry).Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            };
            if (v1) item["enabled"] = true;
            if (entry["env"] is { } vars) item["environment"] = vars.DeepClone();
            Set(v1 ? new[] { "mcp", id } : new[] { "mcp", "servers", id }, item);
        }
        var json = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        return (root.ToJsonString(json) + Environment.NewLine, changes.ToJsonString(json) + Environment.NewLine);
    }

    static string Hermes(string? original, Endpoint e, List<(string Id, JsonObject Entry)> servers)
    {
        var model = new List<(string, string[])>
        {
            ("default", new[] { "default: " + Str(e.Model) }),
            ("provider", new[] { "provider: custom" }),
            ("base_url", new[] { "base_url: " + Str(e.BaseUrl) }),
        };
        if (e.Context is { } ctx) model.Add(("context_length", new[] { "context_length: " + ctx }));
        var text = Yaml.Upsert(original ?? "", "model", model);
        if (servers.Count == 0) return text;

        var mcp = servers.Select(s =>
        {
            var cmd = CommandOf(s.Entry);
            var lines = new List<string> { s.Id + ":", "  command: " + Str(cmd[0]), "  args: [" + string.Join(", ", cmd.Skip(1).Select(Str)) + "]" };
            if (s.Entry["env"] is JsonObject vars)
            {
                lines.Add("  env:");
                lines.AddRange(vars.Select(kv => $"    {kv.Key}: {Str(kv.Value!.GetValue<string>())}"));
            }
            return (s.Id, lines.ToArray());
        }).ToList();
        return Yaml.Upsert(text, "mcp_servers", mcp);
    }

    static string Aider(string? original, Endpoint e)
    {
        var text = original ?? "";
        text = Yaml.SetScalar(text, "openai-api-base", Str(e.BaseUrl));
        if (!Regex.IsMatch(text, @"(?m)^openai-api-key\s*:")) text = Yaml.SetScalar(text, "openai-api-key", "local");
        return Yaml.SetScalar(text, "model", Str("openai/" + e.Model));
    }

    /// <summary>Write the planned file, keeping a timestamped copy of what was there.</summary>
    public static string? Apply(AgentPlan plan)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(plan.Path)!);
        string? backup = null;
        if (File.Exists(plan.Path))
        {
            backup = plan.Path + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(plan.Path, backup, true);
        }
        File.WriteAllText(plan.Path, plan.Content);
        return backup;
    }

    /// <summary>The model server's launch command as a script.</summary>
    public static string WriteServeScript(Framework fw, GpuInfo? card)
    {
        var win = OperatingSystem.IsWindows();
        var dir = System.IO.Path.Combine(Settings.Dir, "scripts");
        Directory.CreateDirectory(dir);
        var serve = Launch.Build(fw, card: card);
        var lines = serve.Split(Environment.NewLine).ToList();
        // "ollama serve" blocks, so only the environment lines and the server itself belong in the script
        if (fw.Id == "ollama")
            lines = lines.Where(l => l.StartsWith("$env:") || l.StartsWith("export ") || l == "ollama serve").ToList();
        if (lines.Any(l => l.Contains("<model>") || l.Contains("<repo>") || l.Contains("<path-to.gguf>")))
        {
            var message = L.Pick("尚未選擇或下載模型，請先到模型庫完成後重新產生此腳本。", "No model picked or downloaded yet: use the Model hub, then create this script again.");
            lines = new() { (win ? "Write-Host " : "echo ") + "'" + message + "'" };
        }
        serve = string.Join(Environment.NewLine, lines);
        var path = System.IO.Path.Combine(dir, $"serve-{fw.Id}" + (win ? ".ps1" : ".sh"));
        File.WriteAllText(path, serve + Environment.NewLine, new System.Text.UTF8Encoding(win));
        return path;
    }

    /// <summary>A script that starts the model server in its own window, then the agent.</summary>
    public static string WriteStartScript(Agent agent, Framework fw, GpuInfo? card, Endpoint endpoint)
    {
        var win = OperatingSystem.IsWindows();
        var dir = System.IO.Path.Combine(Settings.Dir, "scripts");
        Directory.CreateDirectory(dir);
        var server = WriteServeScript(fw, card);
        var start = System.IO.Path.Combine(dir, $"start-{agent.Id}" + (win ? ".ps1" : ".sh"));
        var encoding = new System.Text.UTF8Encoding(win);
        var run = agent.Id;
        if (win) run = $"if (Get-Command {agent.Id} -ErrorAction SilentlyContinue) {{ {agent.Id} }} else {{ Write-Host '{agent.Name}: {L.Pick("找不到指令，請自行開啟應用程式", "no command found, open the app yourself")}' }}";
        var ready = L.Pick("模型伺服器就緒後按 Enter", "Press Enter when the model server is ready");
        // the address was validated by Plan(); start a server only when nothing answers there
        var url = endpoint.BaseUrl.TrimEnd('/') + "/models";
        File.WriteAllText(start, win
            ? string.Join(Environment.NewLine,
                $"try {{ Invoke-WebRequest '{url}' -UseBasicParsing -TimeoutSec 2 | Out-Null }} catch {{",
                $"    Start-Process powershell -ArgumentList '-NoExit','-NoProfile','-ExecutionPolicy','RemoteSigned','-File','\"{server.Replace("'", "''")}\"'",
                $"    Read-Host '{ready}'",
                "}", run, "")
            : $"curl -fsS -m 2 '{url}' >/dev/null 2>&1 || {{ sh \"{server}\" & echo '{ready}'; read _; }}\n{run}\n", encoding);
        return start;
    }
}

/// <summary>The little YAML editing needed here: set entries under one top-level key and leave the rest of the file alone.</summary>
public static class Yaml
{
    static int TopKey(List<string> lines, string key) => lines.FindIndex(l => Regex.IsMatch(l, "^" + Regex.Escape(key) + @"\s*:"));

    static bool Indented(string line) => line.Length == 0 || char.IsWhiteSpace(line[0]) || line[0] == '#';

    static List<string> Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').Where((l, i) => i > 0 || l.Length > 0).ToList();

    public static string SetScalar(string text, string key, string value)
    {
        var lines = Lines(text);
        var at = TopKey(lines, key);
        if (at < 0) lines.Add($"{key}: {value}"); else lines[at] = $"{key}: {value}";
        return string.Join("\n", lines) + "\n";
    }

    /// <summary>Each child is given as its own lines, unindented.</summary>
    public static string Upsert(string text, string parent, List<(string Name, string[] Lines)> children)
    {
        var lines = Lines(text);
        var at = TopKey(lines, parent);
        if (at < 0) { lines.Add(parent + ":"); at = lines.Count - 1; }
        else
        {
            var inline = lines[at][(lines[at].IndexOf(':') + 1)..].Trim();
            if (inline.Length > 0 && inline is not ("{}" or "null" or "~") && !inline.StartsWith('#'))
                throw new InvalidOperationException(L.T("agent.yaml", parent));
            lines[at] = parent + ":";
        }
        var end = at + 1;
        while (end < lines.Count && Indented(lines[end])) end++;
        while (end > at + 1 && (lines[end - 1].Trim().Length == 0 || lines[end - 1].StartsWith('#'))) end--;

        var block = lines.GetRange(at + 1, end - at - 1);
        var indent = block.Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(2).First();
        foreach (var (name, content) in children)
        {
            var from = block.FindIndex(l => Regex.IsMatch(l, "^ {" + indent + "}" + Regex.Escape(name) + @"\s*:"));
            var fresh = content.Select(c => new string(' ', indent) + c).ToList();
            if (from < 0) { block.AddRange(fresh); continue; }
            var to = from + 1;
            while (to < block.Count && block[to].Length - block[to].TrimStart().Length > indent) to++;
            block.RemoveRange(from, to - from);
            block.InsertRange(from, fresh);
        }
        lines.RemoveRange(at + 1, end - at - 1);
        lines.InsertRange(at + 1, block);
        return string.Join("\n", lines) + "\n";
    }
}
