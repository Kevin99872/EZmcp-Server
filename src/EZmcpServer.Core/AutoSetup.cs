using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EZmcpServer.Core;

/// <summary>What the user agreed to on the setup screen.</summary>
public record SetupOptions(Framework Framework, string? Model, IReadOnlyList<ClientTarget> Clients, bool ConfigureAgents, bool AutoStart);

/// <summary>What a run would do on this computer, for the user to read before agreeing.
/// Unavailable holds what this program cannot install on this system.</summary>
public record SetupPlan(IReadOnlyList<Component> Install, IReadOnlyList<Component> Unavailable, string? Download, double? DownloadGb,
    IReadOnlyList<(string Path, IReadOnlyList<string> NewIds)> Configs, IReadOnlyList<string> Agents);

public enum StageState { Waiting, Running, Done, Skipped, Failed }

public class SetupStage(string id)
{
    public string Id { get; } = id;
    public string Title => L.T("setup.stage." + Id);
    public StageState State { get; set; }
    public string Detail { get; set; } = "";
    /// <summary>0-100 while downloading a model, otherwise null.</summary>
    public double? Percent { get; set; }
}

/// <summary>From a fresh computer to a working setup in one go: tools, framework, server, model, MCP servers, agent tools.
/// Every step looks at what is already there first, so running it again only does what is missing.</summary>
public class AutoSetup
{
    readonly SetupOptions _o;
    readonly Action<string> _log;
    readonly Action _changed;

    public IReadOnlyList<SetupStage> Stages { get; }
    public SetupOptions Options => _o;
    public bool Ok => Stages.All(s => s.State is StageState.Done or StageState.Skipped);

    public AutoSetup(SetupOptions options, Action<string> log, Action changed)
    {
        (_o, _log, _changed) = (options, log, changed);
        // only ollama downloads through its running server; the others fetch their model while starting
        var ids = options.Framework.Id == "ollama"
            ? new[] { "tools", "framework", "server", "model", "mcp", "agents" }
            : new[] { "tools", "framework", "server", "mcp", "agents" };
        Stages = ids.Select(i => new SetupStage(i)).ToList();
    }

    // ------------------------------------------------------------ planning
    /// <summary>ollama always; another framework only when it is the current one and its model is already chosen.</summary>
    public static List<Framework> Choices()
    {
        var list = new List<Framework> { Frameworks.Find("ollama") };
        var fw = Frameworks.Current;
        if (fw.Id != "ollama" && ModelServer.CanStart(fw) && Installers.Find(fw.Id) is { } c && (c.Installed || SetupFiles.Can(c))) list.Insert(0, fw);
        return list;
    }

    /// <summary>Models that can be offered: what is on disk, then everything that fits.</summary>
    public static List<string> Models(EnvInfo env) =>
        env.OllamaModels.Where(CanChat).Concat(ModelAdvisor.Models.Where(m => ModelAdvisor.Fits(m, env)).OrderByDescending(m => m.SizeGb).Select(m => m.Tag))
            .Append(DefaultModel(env)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    static bool CanChat(string tag) => !new[] { "embed", "bge-", "minilm" }.Any(x => tag.Contains(x, StringComparison.OrdinalIgnoreCase));

    /// <summary>The user's choice, else something already downloaded, else the largest that fits and can call tools (Gemma 2 cannot).</summary>
    public static string DefaultModel(EnvInfo env)
    {
        if (Frameworks.Current.Id == "ollama" && ModelSettings.Load() is { Length: > 0 } chosen) return chosen;
        var able = ModelAdvisor.Models.Where(m => m.Family != "Gemma 2").OrderByDescending(m => m.SizeGb).ToList();
        var fitting = able.Where(m => ModelAdvisor.Fits(m, env)).ToList();
        return fitting.FirstOrDefault(m => ModelAdvisor.IsInstalled(m.Tag, env))?.Tag
            ?? env.OllamaModels.FirstOrDefault(CanChat)
            ?? (fitting.FirstOrDefault() ?? able.Last()).Tag;
    }

    /// <summary>MCP clients that are on this computer.</summary>
    public static List<ClientTarget> FoundClients() =>
        new[] { ClientTarget.Desktop, ClientTarget.Cursor }.Where(c => Directory.Exists(Path.GetDirectoryName(ConfigPaths.Resolve(c, null)))).ToList();

    public static SetupOptions Defaults(EnvInfo env)
    {
        var fw = Choices()[0];
        return new(fw, fw.Id == "ollama" ? DefaultModel(env) : ModelSettings.Load(), FoundClients(), Agents.All.Any(Agents.Detected), true);
    }

    static List<Component> MissingTools() => Catalog.QuickSet()
        .Select(s => s.Methods.FirstOrDefault()?.Kind switch { "npx" => ("npx", "node"), "uvx" => ("uvx", "uv"), _ => ("", "") })
        .Where(t => t.Item1 != "" && Detector.Which(t.Item1) == null).Select(t => Installers.Find(t.Item2)!).Distinct().ToList();

    /// <summary>Servers not in the file yet. Entries that are there may have been edited by the user, so they are never replaced.</summary>
    static List<string> NewIds(string path)
    {
        var have = ConfigWriter.ListIds(path);
        return Catalog.QuickSet().Select(s => s.Id).Where(i => !have.Contains(i)).ToList();
    }

    public static SetupPlan Plan(SetupOptions o, EnvInfo env)
    {
        var missing = MissingTools();
        if (Installers.Find(o.Framework.Id) is { Installed: false } fw) missing.Add(fw);
        var download = o.Framework.Id == "ollama" && o.Model != null && !ModelAdvisor.IsInstalled(o.Model, env) ? o.Model : null;
        var configs = new List<(string, IReadOnlyList<string>)>();
        foreach (var path in o.Clients.Select(c => ConfigPaths.Resolve(c, null)))
        {
            List<string> ids;
            try { ids = NewIds(path); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException) { ids = Catalog.QuickSet().Select(s => s.Id).ToList(); }
            if (ids.Count > 0) configs.Add((path, ids));
        }
        return new(missing.Where(SetupFiles.Can).ToList(), missing.Where(c => !SetupFiles.Can(c)).ToList(),
            download, ModelAdvisor.Models.FirstOrDefault(m => m.Tag == download)?.SizeGb, configs,
            o.ConfigureAgents ? Agents.All.Where(Agents.Detected).Select(a => a.Name).ToList() : new());
    }

    /// <summary>The plan in words. Everything a run changes on this computer is in here.</summary>
    public static List<string> Describe(SetupOptions o, EnvInfo env)
    {
        var p = Plan(o, env);
        var lines = p.Install.Select(c => L.T("setup.will.install", c.Name, SetupFiles.Describe(c))).ToList();
        lines.AddRange(p.Unavailable.Select(c => L.T("setup.will.none", c.Name)));
        if (Frameworks.Current.Id != o.Framework.Id) lines.Add(L.T("setup.will.framework", Frameworks.Current.Name, o.Framework.Name));
        lines.Add(L.T("setup.will.server", o.Framework.Name));
        if (p.Download != null) lines.Add(L.T("setup.will.model", p.Download, p.DownloadGb is { } gb ? $" (~{gb:0.#} GB)" : ""));
        lines.AddRange(p.Configs.Select(c => L.T("setup.will.mcp", string.Join(", ", c.NewIds), c.Path)));
        if (p.Agents.Count > 0) lines.Add(L.T("setup.will.agents", string.Join(", ", p.Agents)));
        return lines;
    }

    /// <summary>True when something is missing for a working setup, so the setup screen is worth showing.</summary>
    public static async Task<bool> NeededAsync(EnvInfo env)
    {
        var o = Defaults(env);
        var p = Plan(o, env);
        return p.Install.Count + p.Unavailable.Count + p.Configs.Count > 0 || p.Download != null || !await ModelServer.RespondsAsync(o.Framework);
    }

    // ------------------------------------------------------------ running
    SetupStage Stage(string id) => Stages.First(s => s.Id == id);

    void Set(SetupStage s, StageState state, string? detail = null)
    {
        s.State = state;
        s.Percent = null;
        if (detail != null) { s.Detail = detail; if (detail.Length > 0) _log($"{s.Title}: {detail}"); }
        _changed();
    }

    /// <summary>Runs one stage; whatever goes wrong is shown on it and does not stop unrelated stages.</summary>
    async Task<bool> Do(string id, Func<SetupStage, Task> work)
    {
        var s = Stage(id);
        s.Detail = "";
        Set(s, StageState.Running);
        try
        {
            await work(s);
            if (s.State == StageState.Running) Set(s, StageState.Done);
        }
        catch (OperationCanceledException) { Set(s, StageState.Failed, L.T("setup.stopped")); throw; }
        catch (Exception ex) { Set(s, StageState.Failed, ex.Message); }
        return s.State != StageState.Failed;
    }

    void Skip(string id) => Set(Stage(id), StageState.Skipped, L.T("setup.blocked"));

    public async Task<bool> RunAsync(CancellationToken ct = default)
    {
        foreach (var s in Stages) (s.State, s.Detail, s.Percent) = (StageState.Waiting, "", null);
        var fw = _o.Framework;
        try
        {
            await Do("tools", s => InstallAll(s, MissingTools(), ct));
            var works = await Do("framework", s => InstallAll(s, new[] { Installers.Find(fw.Id)! }.Where(c => !c.Installed).ToList(), ct));
            var env = await Detector.DetectAsync();
            if (works)
            {
                if (fw.Id == "ollama" && _o.Model != null) ModelSettings.Save(_o.Model, fw.Id); else ModelSettings.SaveFramework(fw.Id);
                works = await Do("server", async s =>
                {
                    var (ok, message) = await ModelServer.StartAsync(fw, env.Gpu, _log, ct);
                    Set(s, ok ? StageState.Done : StageState.Failed, message);
                });
            }
            else Skip("server");
            if (fw.Id == "ollama")
            {
                if (works) works = await Do("model", s => PullAsync(s, _o.Model!, ct));
                else Skip("model");
            }

            await Do("mcp", s => ConfigureClients(s, env, ct));
            if (works) await Do("agents", async s => await ConfigureAgents(s));
            else Skip("agents");
        }
        catch (OperationCanceledException)
        {
            foreach (var s in Stages.Where(s => s.State == StageState.Waiting)) Set(s, StageState.Skipped, "");
            return false;
        }
        Settings.AutoStart = _o.AutoStart;
        if (Ok) Settings.SetupDone = true;
        Settings.Save();
        return Ok;
    }

    async Task InstallAll(SetupStage s, IReadOnlyList<Component> items, CancellationToken ct)
    {
        if (items.Count == 0) { Set(s, StageState.Done, L.T("setup.present")); return; }
        var failed = new List<Component>();
        foreach (var c in items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!await SetupFiles.InstallAsync(c, _log, (detail, percent) => { (s.Detail, s.Percent) = (detail, percent); _changed(); }, ct)) failed.Add(c);
            }
            // offline, a broken download, or the user said no in the permission window
            catch (Exception ex) when (ex is HttpRequestException or IOException or System.ComponentModel.Win32Exception) { _log($"{c.Name}: {ex.Message}"); failed.Add(c); }
        }
        if (failed.Count == 0) Set(s, StageState.Done, L.T("setup.installed", string.Join(", ", items.Select(c => c.Name))));
        else Set(s, StageState.Failed, L.T("setup.notinstalled", string.Join(", ", failed.Select(c => c.Name))));
    }

    async Task PullAsync(SetupStage s, string tag, CancellationToken ct)
    {
        var env = await Detector.DetectAsync();
        if (ModelAdvisor.IsInstalled(tag, env)) { Set(s, StageState.Done, L.T("setup.hasmodel", tag)); return; }

        if (ModelAdvisor.Models.FirstOrDefault(m => m.Tag == tag) is { } known)
        {
            var root = Path.GetPathRoot(Path.GetFullPath(Detector.OllamaModelsDir))!;
            double free;
            // on Linux and macOS the folder can be on another volume than its root, so ask for the folder there
            try { free = new DriveInfo(OperatingSystem.IsWindows() ? root : Settings.Dir).AvailableFreeSpace / 1024.0 / 1024 / 1024; }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { free = double.MaxValue; }
            if (free < known.SizeGb * 1.1) throw new IOException(L.T("setup.nospace", tag, known.SizeGb, Math.Round(free, 1)));
        }

        s.Detail = L.T("models.pulling", tag); s.Percent = 0; _changed(); _log(s.Detail);
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var req = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:11434/api/pull") { Content = JsonContent.Create(new { model = tag, stream = true }) };
        using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        using var reader = new StreamReader(await res.Content.ReadAsStreamAsync(ct));
        var done = false; var phase = ""; var shown = DateTime.MinValue;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line.Length == 0) continue;
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (r.TryGetProperty("error", out var e)) throw new InvalidOperationException(L.T("models.pullfail", tag, e.GetString()));
            var status = r.TryGetProperty("status", out var st) ? st.GetString() ?? "" : "";
            done = status == "success";
            if (r.TryGetProperty("total", out var t) && r.TryGetProperty("completed", out var c) && t.GetInt64() is > 0 and var total)
            {
                if (DateTime.UtcNow - shown < TimeSpan.FromMilliseconds(250)) continue;
                shown = DateTime.UtcNow;
                var got = c.GetInt64();
                s.Percent = 100.0 * got / total;
                s.Detail = $"{tag}  {got / 1e9:0.00} / {total / 1e9:0.00} GB";
                _changed();
            }
            else if (status != phase) _log("  " + (phase = status));
        }
        if (!done) throw new InvalidOperationException(L.T("models.pullfail", tag, $"HTTP {(int)res.StatusCode}"));
        Set(s, StageState.Done, L.T("models.pulldone", tag));
    }

    async Task ConfigureClients(SetupStage s, EnvInfo env, CancellationToken ct)
    {
        if (_o.Clients.Count == 0) { Set(s, StageState.Skipped, L.T("setup.noclient")); return; }
        var added = new HashSet<string>(); var problems = new List<string>();
        foreach (var client in _o.Clients)
        {
            var path = ConfigPaths.Resolve(client, null);
            List<string> ids;
            try { ids = NewIds(path); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException) { problems.Add(L.T("setup.badconfig", path)); continue; }
            if (ids.Count == 0) continue;
            var r = await BuildService.RunAsync(new BuildRequest { Ids = ids, Client = client }, env, _log, ct);
            if (r.Failed > 0) problems.Add(L.T("setup.mcpmissing", r.Failed, r.ConfigPath));
            added.UnionWith(ids);
        }
        if (added.Count == 0 && problems.Count == 0) { Set(s, StageState.Done, L.T("setup.present")); return; }

        // start each new server once: this downloads its package now and proves that it runs
        foreach (var d in added.Select(Catalog.Find).OfType<McpServerDef>())
        {
            if (BuildService.Choose(d, env, null) is not { } method) continue;
            s.Detail = L.T("setup.checking", d.Name); _changed();
            var error = await McpProbe.CheckAsync(BuildService.BuildEntry(d, method), ct);
            _log(error == null ? L.T("setup.mcpok", d.Id) : L.T("setup.mcpbad", d.Id, error));
            if (error != null) problems.Add(L.T("setup.mcpbad", d.Id, error));
        }
        if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
        Set(s, StageState.Done, L.T("setup.mcpdone", string.Join(", ", added)));
    }

    async Task ConfigureAgents(SetupStage s)
    {
        if (!_o.ConfigureAgents || !Agents.All.Any(Agents.Detected)) { Set(s, StageState.Skipped, L.T("setup.noagent")); return; }
        var env = await Detector.DetectAsync();
        var done = new List<string>(); var failed = new List<string>();
        foreach (var (agent, plan, reason) in Workflow.PlanDetected(Agents.DefaultEndpoint(_o.Framework, env), Workflow.DefaultServers(), env))
        {
            if (plan == null) { _log(L.T("agent.skipped", agent.Name, reason)); continue; }
            try
            {
                if (plan.Files.Any(f => f.Original != f.Content)) _log($"{agent.Name}\n{Workflow.ApplyAgent(plan, env)}");
                done.Add(agent.Name);
            }
            catch (Exception ex) { failed.Add(L.T("agent.failed", agent.Name, ex.Message)); }
        }
        if (failed.Count > 0) throw new InvalidOperationException(string.Join("\n", failed));
        Set(s, done.Count > 0 ? StageState.Done : StageState.Skipped, done.Count > 0 ? string.Join(", ", done) : L.T("setup.noagent"));
    }
}

/// <summary>Starts an MCP server the way a client would and waits for its answer to "initialize".</summary>
public static class McpProbe
{
    const string Hello = """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"ezmcp","version":"1.0"}}}""";

    /// <summary>Null when it answered, otherwise what went wrong. The first start may have to download the package.</summary>
    public static async Task<string?> CheckAsync(JsonObject entry, CancellationToken ct = default)
    {
        var command = entry["command"]!.GetValue<string>();
        var psi = new ProcessStartInfo(Detector.Which(command) ?? command)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in entry["args"]!.AsArray()) psi.ArgumentList.Add(a!.GetValue<string>());
        if (entry["env"] is JsonObject env) foreach (var (k, v) in env) psi.Environment[k] = v!.GetValue<string>();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(3));
        Process? p = null;
        var errors = "";
        try
        {
            p = Process.Start(psi)!;
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) errors = e.Data.Trim(); };
            p.BeginErrorReadLine();
            await p.StandardInput.WriteLineAsync(Hello);
            await p.StandardInput.FlushAsync(limit.Token);
            while (await p.StandardOutput.ReadLineAsync(limit.Token) is { } line)
                if (line.Contains("\"serverInfo\"")) return null;
            return errors.Length > 0 ? errors : L.T("setup.noanswer");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return L.T("setup.noanswer"); }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception) { return errors.Length > 0 ? errors : ex.Message; }
        finally
        {
            try { p?.Kill(entireProcessTree: true); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
            p?.Dispose();
        }
    }
}
