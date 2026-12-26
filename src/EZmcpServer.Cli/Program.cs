using System.Text;
using EZmcpServer.Cli;
using EZmcpServer.Core;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
Settings.Load();

// ---- parse args ----
var raw = args.ToList();
string? Opt(string name)
{
    var i = raw.IndexOf(name);
    if (i < 0) return null;
    var v = i + 1 < raw.Count ? raw[i + 1] : null;
    raw.RemoveRange(i, v == null ? 1 : 2);
    return v;
}
bool Flag(string name) => raw.Remove(name);

if (Opt("--lang") is { } lg && L.TryParse(lg, out var forced)) L.Set(forced, persist: false);
// "params <name> <value>" takes option names as arguments, so nothing else may eat them
var paramsCommand = raw.FirstOrDefault()?.ToLowerInvariant() == "params";
string? Common(string name) => paramsCommand ? null : Opt(name);
var clientStr = Common("--client");
var customPath = Common("--path");
var method = Common("--method");
var type = Common("--type") ?? "all";
var idsOpt = Common("--ids");
var hub = new HfQuery
{
    Task = Common("--task"), Library = Common("--library"), Language = Common("--language"),
    License = Common("--license") is { } lic ? "license:" + lic : null, Size = Common("--params"), Sort = Common("--sort") ?? "trendingScore",
};
// only for these two commands: "params --port 8081" must keep its arguments
var network = raw.FirstOrDefault() is "deploy" or "gateway";
string? NetOpt(string name) => network ? Opt(name) : null;
var expose = NetOpt("--expose") ?? "local";
var publicUrl = NetOpt("--url");
var portStr = NetOpt("--port");
var usersStr = NetOpt("--users");
var listen = NetOpt("--listen") ?? "127.0.0.1";
var target = NetOpt("--target") ?? "http://127.0.0.1:11434";
var dry = Flag("--dry-run");
var yes = Flag("--yes");
var apply = Flag("--apply");
var once = Flag("--once");
var replace = Flag("--replace");
var noAgents = Flag("--no-agents");
var cmd = raw.FirstOrDefault()?.ToLowerInvariant();

ClientTarget client;
if (customPath != null) client = ClientTarget.Custom;
else if (!ConfigPaths.TryParse(clientStr, out client)) { Console.Error.WriteLine(L.T("cli.badclient", clientStr)); return 2; }

try
{
    switch (cmd)
    {
        case null: return await Tui.RunAsync();
        case "help" or "-h" or "--help" or "/?": Console.WriteLine(L.T("cli.help")); return 0;
        case "lang":
            if (raw.ElementAtOrDefault(1)?.ToLowerInvariant() == "auto") { L.SetAuto(); Console.WriteLine(L.T("cli.lang.set", "auto -> " + L.Current)); return 0; }
            if (raw.Count > 1 && L.TryParse(raw[1], out var nl)) { L.Set(nl); Console.WriteLine(L.T("cli.lang.set", nl)); return 0; }
            Console.Error.WriteLine("ezmcp lang auto|zh|en"); return 2;
        case "theme":
            if (raw.Count > 1)
            {
                if (Themes.Find(raw[1]) is { } th) { Settings.Theme = th.Id; Settings.Save(); Console.WriteLine(L.T("theme.set", th.Id)); return 0; }
                Console.Error.WriteLine(L.T("theme.unknown", raw[1], string.Join(", ", Themes.All.Select(x => x.Id)))); return 2;
            }
            Tui.PrintThemes(); return 0;
        case "dashboard":
            Tui.Banner();
            Tui.Dashboard(await Detector.DetectAsync()); return 0;
        case "status":
        {
            var found = await Readiness.CheckAsync(await Detector.DetectAsync());
            foreach (var s in found) Console.WriteLine($"  [{(s.Done ? "x" : " ")}] {s.Title}");
            Console.WriteLine(Readiness.Next(found));
            return 0;
        }
        case "list": PrintList(Catalog.ByType(type)); return 0;
        case "detect": Console.WriteLine(Detector.Describe(await Detector.DetectAsync())); return 0;
        case "models": return await Models(raw.ElementAtOrDefault(1)?.ToLowerInvariant(), raw.ElementAtOrDefault(2));
        case "params": return SetParam(raw.ElementAtOrDefault(1), raw.ElementAtOrDefault(2));
        case "setup": return await Setup();
        case "server": return await Server(raw.ElementAtOrDefault(1)?.ToLowerInvariant());
        case "command": Console.WriteLine(Launch.Build(Frameworks.Current, card: (await Detector.DetectAsync()).Gpu)); return 0;
        case "install": return await Install(raw.ElementAtOrDefault(1));
        case "download": return await DownloadModel(raw.ElementAtOrDefault(1), raw.ElementAtOrDefault(2));
        case "monitor": await Tui.MonitorFlow(once); return 0;
        case "agent": return await AgentConfig(raw.ElementAtOrDefault(1));
        case "deploy": return await BuildDeploy();
        case "gateway": return await Gateway.RunAsync(int.TryParse(portStr, out var gp) ? gp : Deploy.DefaultPort, listen, target);
        case "gpu": return await SelectGpu(raw.ElementAtOrDefault(1));
        case "framework": return SetFramework(raw.ElementAtOrDefault(1));
        case "search": return await Search(raw.ElementAtOrDefault(1));
        case "files": return await Files(raw.ElementAtOrDefault(1));
        case "optimize": return await Optimize(apply);
        case "installed": return Installed();
        case "remove": return Remove(raw.ElementAtOrDefault(1));
        case "quick": return await Build(Catalog.QuickSet().Select(s => s.Id).ToList(), confirm: !yes && !dry);
        case "build":
            var ids = idsOpt != null
                ? idsOpt.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : Catalog.ByType(type).Where(s => s.Verified).Select(s => s.Id).ToList();
            return await Build(ids, confirm: !yes && !dry);
        default: Console.Error.WriteLine(L.T("cli.unknowncmd", cmd)); Console.WriteLine(L.T("cli.help")); return 2;
    }
}
catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }

// ---- commands ----
async Task<int> Setup()
{
    var env = await Detector.DetectAsync();
    var o = AutoSetup.Defaults(env);
    if (customPath != null) { Console.Error.WriteLine("ezmcp setup [--client desktop|cursor|project] [--no-agents] [--dry-run] [--yes]"); return 2; }
    if (clientStr != null) o = o with { Clients = new[] { client } };
    if (noAgents) o = o with { ConfigureAgents = false };
    Console.WriteLine(L.T("setup.will") + ":");
    foreach (var line in AutoSetup.Describe(o, env)) Console.WriteLine("  - " + line);
    if (dry) return 0;
    if (AutoSetup.Plan(o, env).Install.Count > 0) Console.WriteLine(L.T("setup.consent"));
    if (!yes)
    {
        Console.Write(L.T("cli.confirm"));
        if (!(Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes")) return 1;
    }
    return await Tui.RunSetup(o) ? 0 : 1;
}

async Task<int> Server(string? action)
{
    var fw = Frameworks.Current;
    switch (action)
    {
        case "start":
            var (ok, message) = await ModelServer.StartAsync(fw, (await Detector.DetectAsync()).Gpu, Console.WriteLine);
            Console.WriteLine(message);
            return ok ? 0 : 1;
        case "stop":
            var stopped = ModelServer.Stop();
            Console.WriteLine(L.T(stopped ? "server.stopped" : "server.notours"));
            return stopped ? 0 : 1;
        case null or "status":
            var on = await ModelServer.RespondsAsync(fw);
            Console.WriteLine(on ? L.T("server.already", fw.Name, Agents.DefaultEndpoint(fw).BaseUrl) : L.T("server.off", fw.Name));
            return on ? 0 : 1;
        default: Console.Error.WriteLine("ezmcp server start|stop|status"); return 2;
    }
}

void PrintList(List<McpServerDef> list)
{
    int i = 1;
    foreach (var s in list)
    {
        var m = string.Join("/", s.Methods.Select(x => x.Kind));
        Console.WriteLine($"{i++,2}. {s.Id,-20} [{s.Category}] {(s.Verified ? L.T("tag.verified") : L.T("tag.unverified"))}  ({m})");
        Console.WriteLine($"      {s.Name} — {s.Desc}");
    }
}

async Task<int> Build(List<string> ids, bool confirm)
{
    var env = await Detector.DetectAsync();
    var req = new BuildRequest { Ids = ids, Client = client, CustomPath = customPath, Method = method, DryRun = dry };
    Console.WriteLine($"{L.T("lbl.path")}: {ConfigPaths.Resolve(client, customPath)}");
    Console.WriteLine($"{L.T("lbl.servers")}: {string.Join(", ", ids)}");
    if (confirm)
    {
        Console.Write(L.T("cli.confirm"));
        if (!(Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes")) return 1;
    }
    var r = await BuildService.RunAsync(req, env, Console.WriteLine);
    if (ids.Count > 0 && !dry)
    {
        var recs = Optimizer.Recommend(env);
        if (recs.Count > 0) Console.WriteLine("\n" + L.T("opt.title") + ": `ezmcp optimize`");
    }
    return r.Failed == 0 ? 0 : 1;
}

async Task<int> Models(string? sub, string? arg)
{
    var env = await Detector.DetectAsync();
    switch (sub)
    {
        case "set":
            if (string.IsNullOrWhiteSpace(arg)) { Console.WriteLine(L.T("cli.help")); return 2; }
            if (arg.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                ModelSettings.Save(null);
                Console.WriteLine(L.T("models.reset", ModelAdvisor.Recommend(env).Tag));
                return 0;
            }
            ModelSettings.Save(arg);
            Console.WriteLine(L.T("models.set", arg));
            var known = ModelAdvisor.Models.FirstOrDefault(m => m.Tag.Equals(arg, StringComparison.OrdinalIgnoreCase));
            if (known != null && !ModelAdvisor.Fits(known, env)) Console.WriteLine(L.T("models.toobig", arg));
            return 0;

        case "pull":
            if (Frameworks.Current.Id != "ollama") { Console.WriteLine(L.T("fw.nopull", Frameworks.Current.Name, "hf download <repo>")); return 2; }
            var tag = arg ?? ModelAdvisor.Effective(env).Tag;
            Console.WriteLine(L.T("models.pulling", tag));
            var (ok, msg) = await ModelAdvisor.PullAsync(tag, env);
            Console.WriteLine(msg);
            return ok ? 0 : 1;

        default:
            var (gb, basis) = ModelAdvisor.Budget(env);
            var (eff, isAuto) = ModelAdvisor.Effective(env);
            var rec = ModelAdvisor.Recommend(env).Tag;
            Console.WriteLine($"{L.T("env.gpu")}: {env.Gpu?.Label ?? L.T("env.none")}");
            Console.WriteLine(L.T("models.budget", gb, L.T("models.basis." + basis)));
            Console.WriteLine(L.T("models.effective", eff, isAuto ? L.T("models.auto") : L.T("models.manual")));
            Console.WriteLine();
            foreach (var m in ModelAdvisor.Models)
            {
                var flags = new List<string> { ModelAdvisor.Fits(m, env) ? L.T("models.fit") : L.T("models.nofit") };
                if (ModelAdvisor.IsInstalled(m.Tag, env)) flags.Add(L.T("models.installed"));
                if (m.Tag == rec) flags.Add(L.T("models.recommended"));
                Console.WriteLine($"{(m.Tag == eff ? "*" : " ")} {m.Tag,-14} ~{m.SizeGb,5:0.0} GB  {string.Join(" · ", flags)}");
            }
            Console.WriteLine("\n" + L.T("models.note"));
            return 0;
    }
}

async Task<int> Install(string? id)
{
    if (id == null)
    {
        foreach (var c in Installers.All) Console.WriteLine($"  {c.Id,-10} {c.Status,-18} {(c.Installed || c.Unsupported ? "" : c.Guide)}");
        return 0;
    }
    List<Component> items;
    if (id.Equals("all", StringComparison.OrdinalIgnoreCase)) items = Installers.Missing;
    else
    {
        var item = Installers.Find(id);
        if (item == null) { Console.Error.WriteLine("ezmcp install <all|" + string.Join("|", Installers.All.Select(c => c.Id)) + ">"); return 2; }
        if (item.Installed) { Console.WriteLine($"{item.Name}: {item.Status}"); return 0; }
        if (item.Command == null) { Console.WriteLine($"{item.Name}: {item.Status}"); return 1; }
        items = new() { item };
    }
    if (items.Count == 0) { Console.WriteLine(L.T("log.nothing")); return 0; }
    return await Confirmed("install", Installers.Script(items));
}

async Task<int> Confirmed(string name, string script, Action? agreed = null)
{
    Console.WriteLine(script);
    if (dry) return 0;
    if (!yes)
    {
        Console.Write(L.T("cli.confirm"));
        if (!(Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes")) return 1;
    }
    agreed?.Invoke();
    return await Scripts.RunHereAsync(name, script);
}

async Task<int> DownloadModel(string? repo, string? quant)
{
    if (repo == null) { Console.WriteLine(L.T("cli.help")); return 2; }
    var fw = Frameworks.Current;
    var env = await Detector.DetectAsync();
    var list = await HuggingFace.VariantsAsync(repo, fw.HfFilter);
    if (list.Count == 0) { Console.WriteLine(L.T("hub.nofiles", fw.HfFilter.ToUpperInvariant())); return 1; }
    // no quant given: the largest build that fits, else the smallest
    var v = quant == null ? list.LastOrDefault(x => x.Fits(env, fw.Id)) ?? list[0]
        : list.FirstOrDefault(x => string.Equals(x.Quant, quant, StringComparison.OrdinalIgnoreCase));
    if (v == null) { Console.Error.WriteLine(string.Join(" ", list.Select(x => x.Quant ?? x.Name))); return 2; }
    if (Downloads.For(fw, repo, v) is not { } dl) { Console.WriteLine(L.T("dl.auto")); return 0; }
    Console.WriteLine(L.T("dl.review", v.SizeGb));
    // the choice is saved only once the user has agreed to the download
    return await Confirmed("download", dl.Script, () => Downloads.Remember(fw, repo, v, dl));
}

async Task<int> AgentConfig(string? id)
{
    if (id == null)
    {
        foreach (var a in Agents.All) Console.WriteLine($"  {a.Id,-10} {a.Name,-16} {(Agents.Detected(a) ? L.T("agent.found") : L.T("agent.missing"))}");
        Console.WriteLine("\nezmcp agent auto | ezmcp agent <id>  [--dry-run]");
        return 0;
    }
    var auto = id.Equals("auto", StringComparison.OrdinalIgnoreCase);
    var agent = Agents.Find(id);
    if (agent == null && !auto) { Console.Error.WriteLine("ezmcp agent auto|" + string.Join("|", Agents.All.Select(a => a.Id))); return 2; }
    var env = await Detector.DetectAsync();
    var servers = idsOpt != null
        ? Catalog.All().Where(x => idsOpt.Split(',', StringSplitOptions.TrimEntries).Contains(x.Id)).ToList()
        : Workflow.DefaultServers();
    var endpoint = Agents.DefaultEndpoint(Frameworks.Current, env);
    if (!Agents.Valid(endpoint)) { Console.Error.WriteLine(L.T("agent.badendpoint")); return 1; }

    if (agent != null)
    {
        var plan = Agents.Plan(agent, endpoint, servers, env);
        Console.WriteLine(plan.Changes);
        Console.WriteLine(plan.Summary);
        if (plan.Notes.Count > 0) Console.WriteLine(AgentPlan.NotesOf(new[] { plan }));
        if (!dry) Console.WriteLine(Workflow.ApplyAgent(plan, env));
        return 0;
    }

    var found = Workflow.PlanDetected(endpoint, servers, env, replace);
    if (found.Count == 0) { Console.WriteLine(L.T("agent.none")); return 1; }
    Console.WriteLine($"{L.T("agent.url")}: {endpoint.BaseUrl}\n{L.T("lbl.model")}: {endpoint.Model}");
    foreach (var (a, plan, reason) in found)
    {
        Console.WriteLine($"\n== {a.Name}");
        Console.WriteLine(plan == null ? L.T("agent.skipped", a.Name, reason!) : (dry ? plan.Changes + "\n" : "") + plan.Summary);
    }
    var ready = found.Where(f => f.Plan != null).ToList();
    Console.WriteLine("\n" + AgentPlan.NotesOf(ready.Select(f => f.Plan!)));
    if (dry || ready.Count == 0) return ready.Count > 0 ? 0 : 1;
    if (!yes)
    {
        Console.Write("\n" + L.T("cli.confirm"));
        if (!(Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes")) return 1;
    }
    var failed = 0;
    foreach (var (a, plan, _) in ready)
    {
        Console.WriteLine($"\n== {a.Name}");
        // one tool's locked file must not stop the others
        try { Console.WriteLine(Workflow.ApplyAgent(plan!, env)); }
        catch (Exception ex) { failed++; Console.WriteLine(L.T("agent.failed", a.Name, ex.Message)); }
    }
    return failed == 0 ? 0 : 1;
}

async Task<int> BuildDeploy()
{
    if (!Enum.TryParse<Exposure>(expose, true, out var exposure) || !Enum.IsDefined(exposure)) { Console.Error.WriteLine("--expose local|lan|public"); return 2; }
    if (exposure == Exposure.Public)
    {
        Console.WriteLine(L.T("deploy.warnpublic"));
        if (!yes)
        {
            Console.Write(L.T("cli.confirm"));
            if (!(Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes")) return 1;
        }
    }
    int? count = null;
    if (usersStr != null)
    {
        // simple mode from the command line: --users N fills in the concurrency options
        if (!int.TryParse(usersStr, out var u) || u is < 1 or > 64) { Console.Error.WriteLine("--users 1..64"); return 2; }
        count = u;
    }
    var servers = idsOpt != null
        ? Catalog.All().Where(x => idsOpt.Split(',', StringSplitOptions.TrimEntries).Contains(x.Id)).ToList()
        : null;
    var port = portStr == null ? Deploy.DefaultPort : int.TryParse(portStr, out var n) ? n : 0;
    var env = await Detector.DetectAsync();
    var (result, note) = await Workflow.DeployAsync(new DeployRequest(exposure, count, port, publicUrl, Servers: servers), env);
    if (note != null) Console.WriteLine(note);
    Console.WriteLine(L.T("deploy.done", result.ClientZip, result.ServerScript, result.ClientUrl));
    Console.WriteLine(L.T("deploy.keynote", Deploy.KeyFile));
    return 0;
}

int SetParam(string? name, string? value)
{
    var fw = Frameworks.Current;
    if (name == "reset") { Parameters.Reset(fw); Console.WriteLine(L.T("params.saved")); return 0; }
    if (name == null)
    {
        var values = Parameters.Load(fw);
        Console.WriteLine(fw.Name);
        foreach (var p in Parameters.For(fw)) Console.WriteLine($"  {p.Key,-28} {values.GetValueOrDefault(p.Key) ?? L.T("params.default"),-12} {p.Help}  [{p.Hint}]");
        return 0;
    }
    var found = Parameters.For(fw).FirstOrDefault(p => p.Key.TrimStart('-').Equals(name.TrimStart('-'), StringComparison.OrdinalIgnoreCase));
    if (found == null || value == null) { Console.Error.WriteLine("ezmcp params <name> <value|->"); return 2; }
    if (!Parameters.Set(fw, found, value == "-" ? null : value)) { Console.Error.WriteLine(L.T("params.bad", found.Key, found.Hint)); return 2; }
    Console.WriteLine(L.T("params.saved"));
    return 0;
}

async Task<int> SelectGpu(string? arg)
{
    var env = await Detector.DetectAsync();
    var strata = Frameworks.Current.Id == "strata";
    if (arg != null)
    {
        var auto = arg.Equals("auto", StringComparison.OrdinalIgnoreCase);
        var picked = new List<int>();
        if (!auto)
            foreach (var part in arg.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(part, out var n) || n < 0 || n >= env.Gpus.Count || (strata && !env.Gpus[n].Nvidia)) { Console.Error.WriteLine("ezmcp gpu <n|auto>"); return 2; }
                picked.Add(n);
            }
        if (!auto && (picked.Count == 0 || (!strata && picked.Count > 1))) { Console.Error.WriteLine("ezmcp gpu <n|auto>"); return 2; }
        if (strata) ModelSettings.SaveStrataGpus(picked.Select(n => env.Gpus[n].CudaIndex!.Value).OrderBy(i => i));
        else ModelSettings.SaveGpu(auto ? null : env.Gpus[picked[0]].Key);
        Console.WriteLine(L.T("gpu.set", auto ? L.T("gpu.auto") : string.Join(", ", picked.Select(n => env.Gpus[n].Label))));
        return 0;
    }
    var chosen = Gpus.StrataSelection(env.Gpus);
    for (var i = 0; i < env.Gpus.Count; i++)
    {
        var g = env.Gpus[i];
        var on = strata ? chosen.Contains(g.CudaIndex ?? -1) : g.Key == env.Gpu?.Key;
        Console.WriteLine($"{(on ? "*" : " ")} {i}  {g.Label}");
    }
    if (env.Gpus.Count == 0) Console.WriteLine(L.T("env.none"));
    return 0;
}

int SetFramework(string? id)
{
    if (id != null)
    {
        if (!Frameworks.All.Any(f => f.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) { Console.Error.WriteLine("ezmcp framework " + string.Join("|", Frameworks.All.Select(f => f.Id))); return 2; }
        ModelSettings.SaveFramework(Frameworks.Find(id).Id);
        Console.WriteLine(L.T("fw.set", Frameworks.Find(id).Name));
        return 0;
    }
    foreach (var f in Frameworks.All) Console.WriteLine($"{(f.Id == Frameworks.Current.Id ? "*" : " ")} {f.Id,-10} {f.Note}");
    return 0;
}

async Task<int> Search(string? text)
{
    hub.Search = text;
    hub.Format = Frameworks.Current.HfFilter;
    var (models, _, dropped) = await HuggingFace.FindAsync(hub);
    if (dropped) Console.WriteLine(L.T("hub.dropped"));
    if (models.Count == 0) { Console.WriteLine(L.T("hub.none")); return 1; }
    foreach (var m in models) Console.WriteLine($"{m.Downloads,12:N0}  {m.Id}");
    return 0;
}

async Task<int> Files(string? repo)
{
    if (repo == null) { Console.WriteLine(L.T("cli.help")); return 2; }
    var fw = Frameworks.Current;
    var env = await Detector.DetectAsync();
    var list = await HuggingFace.VariantsAsync(repo, fw.HfFilter);
    if (list.Count == 0) { Console.WriteLine(L.T("hub.nofiles", fw.HfFilter.ToUpperInvariant())); return 1; }
    foreach (var v in list) Console.WriteLine($"{v.SizeGb,8:0.0} GB  {(v.Fits(env, fw.Id) ? L.T("models.fit") : L.T("models.nofit")),-6}  {fw.Command(repo, v.Quant)}");
    return 0;
}

async Task<int> Optimize(bool doApply)
{
    var env = await Detector.DetectAsync();
    var recs = Optimizer.Recommend(env);
    if (recs.Count == 0) { Console.WriteLine(L.T("opt.none")); return 0; }
    Console.WriteLine(L.T("opt.title") + ":");
    foreach (var t in recs) Console.WriteLine($"  {t.Key}={t.Value}\n      {t.Reason}");
    if (!doApply) { Console.WriteLine("\n" + L.T("opt.preview")); return 0; }
    foreach (var m in Optimizer.Apply(recs)) Console.WriteLine(m);
    return 0;
}

int Installed()
{
    var p = ConfigPaths.Resolve(client, customPath);
    if (!File.Exists(p)) { Console.WriteLine(L.T("cli.noconfig", p)); return 1; }
    Console.WriteLine(p);
    foreach (var id in ConfigWriter.ListIds(p)) Console.WriteLine("  - " + id);
    return 0;
}

int Remove(string? id)
{
    if (id == null) { Console.WriteLine(L.T("cli.help")); return 2; }
    var p = ConfigPaths.Resolve(client, customPath);
    if (!File.Exists(p)) { Console.WriteLine(L.T("cli.noconfig", p)); return 1; }
    if (ConfigWriter.Remove(p, id)) { Console.WriteLine(L.T("cli.removed", id, p)); return 0; }
    Console.WriteLine(L.T("cli.notfound", id)); return 1;
}
