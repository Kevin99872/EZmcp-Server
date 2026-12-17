using System.Text;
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
var clientStr = Opt("--client");
var customPath = Opt("--path");
var method = Opt("--method");
var type = Opt("--type") ?? "all";
var idsOpt = Opt("--ids");
var dry = Flag("--dry-run");
var yes = Flag("--yes");
var apply = Flag("--apply");
var cmd = raw.FirstOrDefault()?.ToLowerInvariant();

ClientTarget client;
if (customPath != null) client = ClientTarget.Custom;
else if (!ConfigPaths.TryParse(clientStr, out client)) { Console.Error.WriteLine(L.T("cli.badclient", clientStr)); return 2; }

try
{
    switch (cmd)
    {
        case null: return await Interactive();
        case "help" or "-h" or "--help" or "/?": Console.WriteLine(L.T("cli.help")); return 0;
        case "lang":
            if (raw.Count > 1 && L.TryParse(raw[1], out var nl)) { L.Set(nl); Console.WriteLine(L.T("cli.lang.set", nl)); return 0; }
            Console.Error.WriteLine("ezmcp lang zh|en"); return 2;
        case "list": PrintList(Catalog.ByType(type)); return 0;
        case "detect": Console.WriteLine(Detector.Describe(await Detector.DetectAsync())); return 0;
        case "models": return await Models(raw.ElementAtOrDefault(1)?.ToLowerInvariant(), raw.ElementAtOrDefault(2));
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
            var tag = arg ?? ModelAdvisor.Effective(env).Tag;
            Console.WriteLine(L.T("models.pulling", tag));
            var (ok, msg) = await ModelAdvisor.PullAsync(tag, env);
            Console.WriteLine(msg);
            return ok ? 0 : 1;

        default:
            var (gb, basis) = ModelAdvisor.Budget(env);
            var (eff, isAuto) = ModelAdvisor.Effective(env);
            var rec = ModelAdvisor.Recommend(env).Tag;
            Console.WriteLine($"{L.T("env.gpu")}: {(env.GpuName == null ? L.T("env.none") : $"{env.GpuName} ({env.VramGb} GB)")}");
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

// ---- interactive menu (mirrors the GUI menu) ----
async Task<int> Interactive()
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine("== " + L.T("app.title") + " ==");
        Console.WriteLine($" 1) {L.T("menu.quick")}");
        Console.WriteLine($" 2) {L.T("menu.detail")} › {L.T("menu.t2i")}");
        Console.WriteLine($" 3) {L.T("menu.detail")} › {L.T("menu.text")}");
        Console.WriteLine($" 4) {L.T("menu.detail")} › {L.T("menu.custom")}");
        Console.WriteLine($" 5) {L.T("menu.optimize")}");
        Console.WriteLine($" 6) {L.T("menu.detect")}");
        Console.WriteLine($" 7) {L.T("menu.lang")}");
        Console.WriteLine($" 8) {L.T("menu.models")}");
        Console.WriteLine($" 0) {L.T("menu.exit")}");
        Console.Write(L.T("menu.choose") + ": ");
        switch (Console.ReadLine()?.Trim())
        {
            case "1": PickClient(); await Build(Catalog.QuickSet().Select(s => s.Id).ToList(), confirm: true); break;
            case "2": await Detailed("image"); break;
            case "3": await Detailed("text"); break;
            case "4": await Detailed("all"); break;
            case "5": await Optimize(false);
                Console.Write(L.T("cli.confirm"));
                if (Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes") await Optimize(true);
                break;
            case "6": Console.WriteLine(Detector.Describe(await Detector.DetectAsync())); break;
            case "7": L.Set(L.Current == Lang.Zh ? Lang.En : Lang.Zh); Console.WriteLine(L.T("cli.lang.set", L.Current)); break;
            case "8":
                await Models(null, null);
                Console.Write("set <tag|auto> / pull / Enter: ");
                var sel = Console.ReadLine()?.Trim();
                if (sel == "pull") await Models("pull", null);
                else if (!string.IsNullOrEmpty(sel)) await Models("set", sel);
                break;
            case "0" or null: return 0;
        }
    }
}

void PickClient()
{
    Console.Write(L.T("cli.pick.client"));
    client = Console.ReadLine()?.Trim() switch { "2" => ClientTarget.Cursor, "3" => ClientTarget.Project, _ => ClientTarget.Desktop };
}

async Task Detailed(string t)
{
    var list = Catalog.ByType(t);
    if (list.Count == 0) { Console.WriteLine(L.T("log.nothing")); return; }
    PrintList(list);
    Console.Write(L.T("cli.pick.ids"));
    var line = Console.ReadLine()?.Trim();
    var ids = string.IsNullOrEmpty(line)
        ? list.Where(s => s.Verified).Select(s => s.Id).ToList()
        : line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              .Select(x => int.TryParse(x, out var n) && n >= 1 && n <= list.Count ? list[n - 1].Id : x).ToList();
    PickClient();
    await Build(ids, confirm: true);
}
