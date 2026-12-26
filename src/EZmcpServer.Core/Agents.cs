using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

public record Endpoint(string BaseUrl, string Model, int? Context);

/// <summary>A config file as it will be written. Original is null for a new file.
/// Changes holds only what this tool sets, so the user's own settings are never shown.</summary>
public record FilePlan(string Path, string? Original, string Content, string Changes);

/// <summary>Everything one tool needs. Replaces is the user's current model when the tool has room for only one and it would be lost.</summary>
public record AgentPlan(Agent Agent, Endpoint Endpoint, IReadOnlyList<FilePlan> Files, IReadOnlyList<string> Notes, string? Replaces)
{
    public string Changes => string.Join("\n", Files.Select(f => Files.Count == 1 ? f.Changes : $"# {f.Path}\n{f.Changes}"));

    /// <summary>Which files are created or merged, and what is lost.</summary>
    public string Summary => string.Join("\n", Files.Select(f => L.T(f.Original == null ? "agent.new" : "agent.merge", f.Path))
        .Concat(Replaces == null ? Array.Empty<string>() : new[] { L.T("agent.replaces", Replaces) }));

    /// <summary>Things worth knowing before use, each said once however many tools are set up.</summary>
    public static string NotesOf(IEnumerable<AgentPlan> plans) => string.Join("\n", plans.SelectMany(p => p.Notes).Distinct());
}

/// <summary>Points open-source coding agents at the local model server.</summary>
public static class Agents
{
    public static readonly List<Agent> All = AgentSpecs.All;

    public static Agent? Find(string id) => All.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    static string Folder(Agent a)
    {
        foreach (var v in a.Root.Variables)
            if (!(v.UnixOnly && OperatingSystem.IsWindows()) && Environment.GetEnvironmentVariable(v.Name) is { Length: > 0 } set)
                return System.IO.Path.GetFullPath(System.IO.Path.Combine(set, v.Suffix));
        var path = (OperatingSystem.IsWindows() ? a.Root.Windows : a.Root.Unix)
            .Replace("{HOME}", Home)
            .Replace("{APPDATA}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
            .Replace("{LOCALAPPDATA}", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        return System.IO.Path.GetFullPath(path);
    }

    /// <summary>The tool's command is installed, or it has left its config behind (desktop apps, programs outside PATH).</summary>
    public static bool Detected(Agent a)
    {
        if (Detector.Which(a.Id) != null) return true;
        // a tool that keeps its file directly in the home folder has no folder of its own to look for
        return a.Root.Unix == "{HOME}" ? a.Files(Sample).Any(f => File.Exists(System.IO.Path.Combine(Folder(a), f.Name))) : Directory.Exists(Folder(a));
    }

    static readonly Target Sample = new("", "", null, null, Array.Empty<McpCommand>());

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

    /// <summary>Build the new file contents without writing anything. Throws when an existing file cannot be merged safely.</summary>
    public static AgentPlan Plan(Agent agent, Endpoint e, IReadOnlyList<McpServerDef> servers, EnvInfo env)
    {
        if (!Valid(e)) throw new ArgumentException(L.T("agent.badendpoint"));
        var commands = agent.SupportsMcp ? servers.Select(s => Command(s, env)).OfType<McpCommand>().ToList() : new();
        var target = new Target(e.BaseUrl, e.Model, e.Context, null, commands, agent.Id == "opencode" && IsOpenCodeV1());
        var folder = Folder(agent);
        string? replaces = null;
        var files = agent.Files(target).Select(f =>
        {
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, f.Name));
            if (f.Blocker != null && File.Exists(System.IO.Path.Combine(folder, f.Blocker))) throw new InvalidOperationException(L.T("agent.jsonc", f.Blocker));
            var original = File.Exists(path) ? File.ReadAllText(path) : null;
            if (agent.OnlyModel is { } only && original != null && Yaml.Get(original, only.Url) != e.BaseUrl) replaces = Yaml.Get(original, only.Model);
            var edits = f.Edits.Where(x => x.UnlessFile == null || !File.Exists(System.IO.Path.Combine(folder, x.UnlessFile))
                || (original?.Contains($"\n{x.Path[0]} = ") ?? false)).ToList();
            var (content, changes) = ConfigEdits.Apply(original, f with { Edits = edits }, path);
            return new FilePlan(path, original, content, changes);
        }).ToList();
        var notes = agent.Notes(target, Frameworks.Current.Id).Select(k => L.T(k, Target.AssumedContext)).ToList();
        return new AgentPlan(agent, e, files, notes, replaces);
    }

    /// <summary>How this computer starts an MCP server; null when it has none of the needed programs.</summary>
    public static McpCommand? Command(McpServerDef s, EnvInfo env)
    {
        if (BuildService.Choose(s, env, null) is not { } method) return null;
        var entry = BuildService.BuildEntry(s, method);
        var command = new[] { entry["command"]!.GetValue<string>() }.Concat(entry["args"]!.AsArray().Select(a => a!.GetValue<string>())).ToArray();
        return new McpCommand(s.Id, command, entry["env"] as JsonObject);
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

    /// <summary>Write the planned files, keeping a timestamped copy of what was there. If one fails, the earlier ones are put back.</summary>
    public static IReadOnlyList<string> Apply(AgentPlan plan)
    {
        var backups = new List<string>();
        var written = new List<FilePlan>();
        try
        {
            foreach (var file in plan.Files)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file.Path)!);
                if (File.Exists(file.Path))
                {
                    var backup = file.Path + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                    File.Copy(file.Path, backup, true);
                    backups.Add(backup);
                }
                Write(file.Path, file.Content);
                written.Add(file);
            }
        }
        catch
        {
            foreach (var file in written)
                if (file.Original == null) File.Delete(file.Path); else Write(file.Path, file.Original);
            throw;
        }
        return backups;
    }

    /// <summary>Swap the file in one step: some tools drop every setting when they catch a half-written file.</summary>
    static void Write(string path, string content)
    {
        if (File.Exists(path)) path = File.ResolveLinkTarget(path, true)?.FullName ?? path;     // dotfiles are often links
        var temp = path + ".ezmcp-tmp";
        File.WriteAllText(temp, content);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(temp, File.Exists(path) ? File.GetUnixFileMode(path) : UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(temp, path, true);
    }

    /// <summary>The command that starts the tool on this model, for the shell of this computer.</summary>
    public static string LaunchCommand(Agent agent, string model)
    {
        var win = OperatingSystem.IsWindows();
        var variables = agent.Variables(model).Select(v => win ? $"$env:{v.Name} = '{v.Value}'; " : $"{v.Name}='{v.Value}' ");
        return (string.Concat(variables) + agent.Id + " " + agent.Arguments(model)).Trim();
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
        // a framework installed a moment ago is not on the PATH this program was started with
        if (win) lines.Insert(0, "$env:Path += ';' + [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')");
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
        var run = LaunchCommand(agent, endpoint.Model);
        if (win) run = $"if (Get-Command {agent.Id} -ErrorAction SilentlyContinue) {{ {run} }} else {{ Write-Host '{agent.Name}: {L.Pick("找不到指令，請自行開啟應用程式", "no command found, open the app yourself")}' }}";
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
