using EZmcpServer.Core;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace EZmcpServer.Cli;

/// <summary>Terminal "desktop" UI: themed panels, gradient title, arrow-key menus. Mirrors the GUI sidebar.</summary>
public static class Tui
{
    enum Act { Setup, Quick, Image, Text, Custom, Models, Optimize, Detect, Lang, Theme, Hub, Gpu, Params, Install, Agents, Monitor, Deploy, Exit }
    record Item(Act Act, string Label);

    static ThemeDef Th => Themes.Current;
    static Color Ca => Rgb(0);
    static Color Cb => Rgb(1);
    static Color Rgb(double t) { var (r, g, b) = Themes.Lerp(Th, t); return new Color(r, g, b); }
    static Style Accent => new(foreground: Ca);

    /// <summary>Per-character linear gradient between the two theme colours.</summary>
    public static string Grad(string text)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            var (r, g, b) = Themes.Lerp(Th, text.Length == 1 ? 0 : i / (double)(text.Length - 1));
            sb.Append($"[#{r:X2}{g:X2}{b:X2}]{Markup.Escape(text[i].ToString())}[/]");
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------ pieces
    /// <summary>Localized text without the leading check / cross mark (double-width in CJK consoles).</summary>
    static string Plain(string key) => L.T(key).TrimStart('\u2713', '\u2717', ' ');

    public static void Banner(string? page = null)
    {
        AnsiConsole.Write(new Rule($"[bold]{Grad("EZmcp-Server")}[/]  [grey]MCP / ollama / mtplx / oMLX[/]").LeftJustified().RuleStyle(Accent));
        if (page != null) AnsiConsole.MarkupLine($"  [bold]{Grad(Markup.Remove(page))}[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>Terminals have no hover, so each block's "(?)" help is a dim line under its title.</summary>
    static string Hint(string key) => $"[grey]? {Markup.Escape(L.T(key))}[/]";
    static void PrintHint(string key) => AnsiConsole.MarkupLine(Hint(key));

    static Panel Block(string title, IRenderable body, string? helpKey = null)
    {
        IRenderable content = helpKey == null ? body : new Rows(body, new Markup(Hint(helpKey)));
        return new Panel(content)
            .Header($"[bold]{Grad(title)}[/]")
            .Border(BoxBorder.Rounded)
            .BorderColor(Ca)
            .Padding(1, 0)
            .Expand();
    }

    static string Chips(EnvInfo e)
    {
        string C(string label, bool ok, string? extra = null) =>
            ok ? $"[green]+[/] {label}{(extra != null ? $" [grey]({extra})[/]" : "")}" : $"[grey]- {label}[/]";
        // two fixed rows (LLM tools / runtimes) so a marker is never wrapped away from its name
        var llm = string.Join("   ", C("ollama", e.Tools["ollama"] != null, e.OllamaRunning ? L.T("env.running") : null),
            C("mtplx", e.Tools["mtplx"] != null), C("oMLX", e.Tools["omlx"] != null));
        var run = string.Join("   ", new[] { "node", "uvx", "python", "docker" }.Select(n => C(n, e.Tools[n] != null)));
        return llm + "\n" + run;
    }

    public static void Dashboard(EnvInfo e)
    {
        var strata = Frameworks.Current.Id == "strata" ? Gpus.StrataSelection(e.Gpus) : new();
        var gpu = e.Gpus.Count == 0 ? L.T("env.none") : string.Join("\n", e.Gpus.Select(g =>
            ((Frameworks.Current.Id == "strata" ? strata.Contains(g.CudaIndex ?? -1) : g.Key == e.Gpu?.Key) ? "* " : "  ") + g.Label));
        var env = new Rows(
            new Markup(Chips(e)),
            new Markup($"[grey]{L.T("env.gpu")}:[/]\n{Markup.Escape(gpu)}\n[grey]{L.T("env.ram")}:[/] {e.RamGb} GB"));

        var (gb, basis) = ModelAdvisor.Budget(e);
        var (eff, isAuto) = ModelAdvisor.Effective(e);
        // the recommended tag is an ollama name; other frameworks only show what was picked for them
        if (isAuto && Frameworks.Current.Id != "ollama") (eff, isAuto) = (L.T("models.pick"), false);
        var model = new Rows(
            new Markup($"[bold {Ca.ToMarkup()}]{Markup.Escape(eff)}[/]  [grey]{Markup.Escape(isAuto ? L.T("models.auto") : ModelSettings.Load() == null ? Frameworks.Current.Name : L.T("models.manual"))}[/]"),
            new Markup($"[grey]{Markup.Escape(L.T("models.budget", gb, L.T("models.basis." + basis)))}[/]"));

        var grid = new Grid().AddColumn().AddColumn();
        grid.AddRow(Block(L.T("sec.env"), env, "help.env"), Block(L.T("sec.current"), model, "help.default"));
        AnsiConsole.Write(grid);
    }

    // ------------------------------------------------------------ main loop
    public static async Task<int> RunAsync()
    {
        if (!AnsiConsole.Profile.Capabilities.Interactive || Console.IsInputRedirected)
        {
            AnsiConsole.WriteLine(L.T("tui.notty"));
            return 2;
        }

        var env = await Scan();
        if (!Settings.SetupDone)
        {
            // offered once: whatever the answer, it stays in the menu afterwards
            if (await AutoSetup.NeededAsync(env)) { await SetupFlow(env); env = await Scan(); }
            Settings.SetupDone = true;
            Settings.Save();
        }
        while (true)
        {
            AnsiConsole.Clear();
            Banner();
            Dashboard(env);
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(Readiness.Next(await Readiness.CheckAsync(env)))}[/]");
            AnsiConsole.WriteLine();

            var prompt = new SelectionPrompt<Item>()
                .Title($"[bold]{Markup.Escape(L.T("menu.choose"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.menu"))}[/]")
                .PageSize(26).WrapAround()
                .Mode(SelectionMode.Leaf)
                .HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
                .UseConverter(i => Markup.Escape(i.Label))
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.build")), new[]
                {
                    new Item(Act.Setup, L.T("menu.setup")),
                    new Item(Act.Quick, L.T("menu.quick")),
                    new Item(Act.Image, L.T("menu.detail") + " > " + L.T("menu.t2i")),
                    new Item(Act.Text, L.T("menu.detail") + " > " + L.T("menu.text")),
                    new Item(Act.Custom, L.T("menu.detail") + " > " + L.T("menu.custom")),
                })
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.tools")), new[]
                {
                    new Item(Act.Models, L.T("menu.models")),
                    new Item(Act.Hub, L.T("menu.hub")),
                    new Item(Act.Gpu, L.T("gpu.pick")),
                    new Item(Act.Params, L.T("menu.params")),
                    new Item(Act.Agents, L.T("menu.agents")),
                    new Item(Act.Deploy, L.T("menu.deploy")),
                    new Item(Act.Monitor, L.T("menu.monitor")),
                    new Item(Act.Optimize, L.T("menu.optimize")),
                    new Item(Act.Detect, L.T("menu.detect")),
                })
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.settings")), new[]
                {
                    new Item(Act.Theme, L.T("nav.settings") + " > " + L.T("menu.theme")),
                    new Item(Act.Lang, L.T("nav.settings") + " > " + L.T("menu.language")),
                    new Item(Act.Install, L.T("nav.settings") + " > " + L.T("menu.install")),
                })
                .AddChoices(new Item(Act.Exit, L.T("menu.exit")));

            var act = AnsiConsole.Prompt(prompt).Act;
            try
            {
                switch (act)
                {
                    case Act.Setup: await SetupFlow(env); env = await Scan(); break;
                    case Act.Quick: await BuildFlow(L.T("menu.quick"), Catalog.QuickSet(), quick: true, env); break;
                    case Act.Image: await BuildFlow(L.T("menu.t2i"), Catalog.ByType("image"), false, env); break;
                    case Act.Text: await BuildFlow(L.T("menu.text"), Catalog.ByType("text"), false, env); break;
                    case Act.Custom: await BuildFlow(L.T("menu.custom"), Catalog.All(), false, env, allowPath: true); break;
                    case Act.Models: env = await ModelsFlow(env); break;
                    case Act.Hub: await HubFlow(env); break;
                    case Act.Gpu: AnsiConsole.Clear(); Banner(L.T("gpu.pick")); GpuFlow(env); break;
                    case Act.Optimize: OptimizeFlow(env); break;
                    case Act.Detect: env = await Scan(); AnsiConsole.Clear(); Banner(L.T("menu.detect")); Dashboard(env); Pause(); break;
                    case Act.Lang: LangFlow(); break;
                    case Act.Theme: ThemeFlow(); break;
                    case Act.Params: ParamsFlow(env); break;
                    case Act.Install: await InstallFlow(); env = await Scan(); break;
                    case Act.Agents: AgentFlow(env); break;
                    case Act.Deploy: await DeployFlow(env); break;
                    case Act.Monitor: await MonitorFlow(); break;
                    default: return 0;
                }
            }
            catch (Exception ex) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(ex.Message)}[/]"); Pause(); }
        }
    }

    static Task<EnvInfo> Scan() =>
        AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Accent).StartAsync(L.T("log.running"), _ => Detector.DetectAsync());

    static void Pause()
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("tui.pause"))}[/]");
        Console.ReadKey(true);
    }

    static SelectionPrompt<T> Menu<T>(string title, string hintKey, IEnumerable<T> items, Func<T, string> label) where T : notnull =>
        new SelectionPrompt<T>()
            .Title($"[bold]{Markup.Escape(title)}[/]  [grey]{Markup.Escape(L.T("tui.hint.menu"))}[/]")
            .PageSize(12).WrapAround()
            .HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
            .UseConverter(x => Markup.Escape(label(x)))
            .AddChoices(items);

    // ------------------------------------------------------------ auto setup
    static async Task SetupFlow(EnvInfo env)
    {
        AnsiConsole.Clear();
        Banner(L.T(Settings.SetupDone ? "menu.setup" : "setup.welcome"));
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("setup.desc"))}[/]");
        var o = AutoSetup.Defaults(env);
        if (o.Framework.Id == "ollama")
        {
            var best = o.Model!;
            var models = AutoSetup.Models(env);
            if (models.Remove(best)) models.Insert(0, best);
            o = o with { Model = AnsiConsole.Prompt(Menu(L.T("lbl.model"), "", models, t => t + (ModelAdvisor.IsInstalled(t, env) ? $"  ({L.T("models.installed")})"
                : ModelAdvisor.Models.FirstOrDefault(m => m.Tag == t) is { } m ? $"  (~{m.SizeGb:0.#} GB)" : ""))) };
        }
        AnsiConsole.Write(Block(L.T("setup.will"), new Text(string.Join("\n", AutoSetup.Describe(o, env).Select(l => "- " + l)))));
        if (AutoSetup.Plan(o, env).Install.Count > 0) AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("setup.consent"))}[/]");
        if (!AnsiConsole.Confirm(Markup.Escape(L.T("setup.start") + "?"), false)) return;
        await RunSetup(o);
        Pause();
    }

    /// <summary>Runs the setup with plain log lines, so it also reads well in a file. Ctrl+C stops it between steps.</summary>
    public static async Task<bool> RunSetup(SetupOptions options)
    {
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += onCancel;
        var shown = "";
        var gate = new object();
        AutoSetup? run = null;
        void Clear() { if (shown.Length > 0) { Console.Write("\r" + new string(' ', Math.Min(shown.Length * 2, Console.WindowWidth - 1)) + "\r"); shown = ""; } }
        try
        {
            run = new AutoSetup(options, line => { lock (gate) { Clear(); Console.WriteLine(line); } }, () =>
            {
                // the download percentage stays on one line, and out of redirected output
                if (Console.IsOutputRedirected || run?.Stages.FirstOrDefault(s => s.State == StageState.Running && s.Percent != null) is not { } s) return;
                lock (gate) { Clear(); Console.Write(shown = $"  {s.Percent:0}%  {s.Detail}"); }
            });
            var ok = await run.RunAsync(stop.Token);
            lock (gate) Clear();
            Console.WriteLine();
            foreach (var s in run.Stages) Console.WriteLine($"  [{s.State switch { StageState.Done => "x", StageState.Failed => "!", _ => "-" }}] {s.Title}  {s.Detail}");
            Console.WriteLine(L.T(ok ? "setup.ok" : "setup.partly"));
            return ok;
        }
        finally { Console.CancelKeyPress -= onCancel; }
    }

    // ------------------------------------------------------------ flows
    static async Task BuildFlow(string title, List<McpServerDef> servers, bool quick, EnvInfo env, bool allowPath = false)
    {
        AnsiConsole.Clear();
        Banner(title);

        // 1 target
        PrintHint("help.target");
        var clients = new List<(string Name, ClientTarget T)>
        {
            (L.T("client.desktop"), ClientTarget.Desktop), (L.T("client.cursor"), ClientTarget.Cursor), (L.T("client.project"), ClientTarget.Project),
        };
        if (allowPath) clients.Add((L.T("client.custom"), ClientTarget.Custom));
        var client = AnsiConsole.Prompt(Menu(L.T("sec.target") + " / " + L.T("lbl.client"), "help.client", clients, c => c.Name));
        string? custom = null;
        if (client.T == ClientTarget.Custom) custom = AnsiConsole.Ask<string>(Markup.Escape(L.T("lbl.path")) + ":");

        // 2 framework and model
        AnsiConsole.WriteLine(); PrintHint("help.framework");
        var fw = AnsiConsole.Prompt(Menu(L.T("lbl.framework"), "help.framework", CurrentFirst(), f => f.AppleOnly ? f.Name + "  (Apple Silicon)" : f.Name).PageSize(14));
        ModelSettings.SaveFramework(fw.Id);
        if (Installers.Find(fw.Id) is { Installed: false, Unsupported: false }) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("inst.hint"))}[/]");
        AnsiConsole.WriteLine(); GpuFlow(env);
        if (fw.AppleOnly && !env.IsAppleSilicon) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("fw.apple"))}[/]");
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("lbl.model"))}:[/] {Markup.Escape(ModelSettings.Load() ?? L.T("models.auto"))}");
        if (AnsiConsole.Confirm(Markup.Escape(L.T("btn.browse") + "?"), false))
        {
            await HubFlow(env, title == L.T("menu.t2i") ? "text-to-image" : title == L.T("menu.text") ? "text-generation" : null);
            AnsiConsole.Clear(); Banner(title);
        }

        // 3 method + dry run
        string? method = null;
        if (!quick)
        {
            AnsiConsole.WriteLine(); PrintHint("help.method");
            var opts = new[] { L.T("method.auto"), "npx", "uvx", "pip", "docker" };
            var m = AnsiConsole.Prompt(Menu(L.T("sec.method"), "help.method", opts, x => x));
            method = m == opts[0] ? null : m;
        }
        AnsiConsole.WriteLine(); PrintHint("help.dry");
        var dry = AnsiConsole.Confirm(Markup.Escape(L.T("tui.dry")), false);

        // 3 servers
        List<McpServerDef> chosen;
        if (quick) chosen = servers;
        else
        {
            AnsiConsole.WriteLine(); PrintHint("help.servers");
            var catalog = Catalog.All();              // one list: Select() matches by instance
            var multi = new MultiSelectionPrompt<McpServerDef>()
                .Title($"[bold]{Markup.Escape(L.T("sec.servers"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.multi"))}[/]")
                .NotRequired().PageSize(12)
                .HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
                .UseConverter(s => $"{Markup.Escape(s.Name)}  [grey]{Markup.Escape(s.Id)} / {string.Join("/", s.Methods.Select(x => x.Kind))}[/]  " +
                                   (s.Verified ? $"[green]{Markup.Escape(Plain("tag.verified"))}[/]" : $"[yellow]{Markup.Escape(L.T("tag.unverified"))}[/]"))
                .AddChoices(servers);
            foreach (var s in servers.Where(s => s.Verified && s.Recommended)) multi.Select(s);
            chosen = AnsiConsole.Prompt(multi);
        }
        if (chosen.Count == 0) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("log.nothing"))}[/]"); Pause(); return; }

        // plan
        AnsiConsole.WriteLine();
        var table = new Table().Border(TableBorder.Rounded).BorderColor(Ca)
            .AddColumn(L.T("lbl.servers")).AddColumn(L.T("lbl.method")).AddColumn("");
        foreach (var s in chosen)
        {
            var mth = BuildService.Choose(s, env, method)?.Kind;
            table.AddRow(new Text(s.Id), mth == null ? new Markup("[red]-[/]") : new Markup(mth),
                s.Verified ? new Markup($"[green]{Markup.Escape(Plain("tag.verified"))}[/]") : new Markup($"[yellow]{Markup.Escape(L.T("tag.unverified"))}[/]"));
        }
        AnsiConsole.Write(Block(L.T("tui.plan"), table));
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("lbl.path"))}: {Markup.Escape(ConfigPaths.Resolve(client.T, custom))}[/]");
        PrintHint("help.run");
        if (!AnsiConsole.Confirm(Markup.Escape(L.T("tui.confirm")), true)) return;

        // run
        var logs = new List<string>();
        var req = new BuildRequest { Ids = chosen.Select(s => s.Id).ToList(), Client = client.T, CustomPath = custom, Method = method, DryRun = dry };
        await AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Accent)
            .StartAsync(L.T("log.running"), async _ => await BuildService.RunAsync(req, env, logs.Add));

        AnsiConsole.WriteLine();
        AnsiConsole.Write(Block(L.T("lbl.log"), new Rows(logs.Select(l => (IRenderable)new Text(l)))));
        Pause();
    }

    static async Task InstallFlow()
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.install"));
        PrintHint("help.install");

        var table = new Table().Border(TableBorder.Rounded).BorderColor(Ca).AddColumn("id").AddColumn("").AddColumn("");
        foreach (var c in Installers.All)
            table.AddRow(new Text(c.Id), new Markup(c.Installed ? $"[green]{Markup.Escape(c.Status)}[/]" : $"[yellow]{Markup.Escape(c.Status)}[/]"),
                new Markup($"[grey]{Markup.Escape(c.Installed || c.Unsupported ? "" : c.Guide)}[/]"));
        AnsiConsole.Write(table);

        var missing = Installers.Missing;
        if (missing.Count == 0) { AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("log.nothing"))}[/]"); Pause(); return; }

        // nothing is ticked in advance
        var picked = AnsiConsole.Prompt(new MultiSelectionPrompt<Component>()
            .Title($"[bold]{Markup.Escape(L.T("inst.selected"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.multi"))}[/]")
            .NotRequired().PageSize(14)
            .HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
            .UseConverter(c => Markup.Escape(c.Name))
            .AddChoices(missing));
        if (picked.Count == 0) return;

        var script = Installers.Script(Installers.Ordered(picked));
        AnsiConsole.Write(Block(L.T("inst.script"), new Text(script)));
        if (!AnsiConsole.Confirm(Markup.Escape(L.T("inst.confirm") + "?"), false)) return;
        await Scripts.RunHereAsync("install", script);
        Pause();
    }

    record AgentRow(Agent? Agent);

    static void AgentFlow(EnvInfo env)
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.agents"));
        PrintHint("help.agents");
        var found = Agents.All.Where(Agents.Detected).ToList();
        // the first row stands for every detected tool
        var rows = Agents.All.Select(a => (Agent?)a).ToList();
        if (found.Count > 0) rows.Insert(0, null);
        var agent = AnsiConsole.Prompt(Menu(L.T("agent.tool"), "", rows.Select(a => new AgentRow(a)).ToList(), r => r.Agent == null
            ? $"{L.T("agent.auto")}: {string.Join(", ", found.Select(a => a.Name))}"
            : $"{r.Agent.Name}  ({L.T(found.Contains(r.Agent) ? "agent.found" : "agent.missing")})")).Agent;
        var ep = Agents.DefaultEndpoint(Frameworks.Current, env);
        string Ask(string label, string value)
        {
            var prompt = new TextPrompt<string>(Markup.Escape(label) + ":").AllowEmpty();
            if (value.Length > 0) prompt.DefaultValue(value);
            return AnsiConsole.Prompt(prompt).Trim();
        }
        var url = Ask(L.T("agent.url"), ep.BaseUrl);
        var model = Ask(L.T("lbl.model"), ep.Model);
        PrintHint("help.context");
        var context = Ask(L.T("agent.context"), ep.Context?.ToString() ?? "");

        var servers = new List<McpServerDef>();
        if (agent?.SupportsMcp ?? true)
        {
            var catalog = Catalog.All();              // one list: Select() matches by instance
            var multi = new MultiSelectionPrompt<McpServerDef>()
                .Title($"[bold]{Markup.Escape(L.T("sec.servers"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.multi"))}[/]")
                .NotRequired().PageSize(12).HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
                .UseConverter(s => Markup.Escape($"{s.Name}  ({s.Id})")).AddChoices(catalog);
            foreach (var s in catalog.Where(s => s.Verified && s.Recommended)) multi.Select(s);
            servers = AnsiConsole.Prompt(multi);
        }

        try
        {
            var endpoint = new Endpoint(url, model, int.TryParse(context, out var n) && n > 0 ? n : null);
            if (!Agents.Valid(endpoint)) throw new ArgumentException(L.T("agent.badendpoint"));
            var plans = agent == null ? Workflow.PlanDetected(endpoint, servers, env) : new() { (agent, Agents.Plan(agent, endpoint, servers, env), null) };
            foreach (var (a, plan, reason) in plans)
            {
                if (plan == null) { AnsiConsole.WriteLine(L.T("agent.skipped", a.Name, reason!)); continue; }
                AnsiConsole.Write(Block(a.Name, new Text(plan.Changes)));
                AnsiConsole.WriteLine(plan.Summary);
            }
            AnsiConsole.WriteLine(AgentPlan.NotesOf(plans.Select(p => p.Plan).OfType<AgentPlan>()));
            if (plans.Any(p => p.Plan != null) && AnsiConsole.Confirm(Markup.Escape(L.T("agent.write") + "?"), true))
                foreach (var (a, plan, _) in plans.Where(p => p.Plan != null))
                {
                    try { AnsiConsole.WriteLine($"\n== {a.Name}\n{Workflow.ApplyAgent(plan!, env)}"); }
                    catch (Exception ex) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(L.T("agent.failed", a.Name, ex.Message))}[/]"); }
                }
        }
        catch (Exception ex) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(ex.Message)}[/]"); }
        Pause();
    }

    /// <summary>Refreshes in place until a key is pressed (once, when the console cannot take keys).</summary>
    public static async Task MonitorFlow(bool once = false)
    {
        var monitor = new ResourceMonitor();
        await monitor.SampleAsync();                    // first CPU reading needs something to compare with
        await Task.Delay(700);
        once |= Console.IsInputRedirected;
        if (once) { AnsiConsole.Write(MonitorView(await monitor.SampleAsync())); return; }
        AnsiConsole.Clear();
        Banner(L.T("menu.monitor"));
        await AnsiConsole.Live(new Text("...")).StartAsync(async live =>
        {
            while (!Console.KeyAvailable)
            {
                live.UpdateTarget(new Rows(MonitorView(await monitor.SampleAsync()), new Markup($"[grey]{Markup.Escape(L.T("mon.quit"))}[/]")));
                for (var i = 0; i < 20 && !Console.KeyAvailable; i++) await Task.Delay(100);
            }
        });
        Console.ReadKey(true);
    }

    static IRenderable MonitorView(Sample s)
    {
        static string Meter(double value, double max)
        {
            var filled = max <= 0 ? 0 : (int)Math.Round(Math.Clamp(value / max, 0, 1) * 20);
            return new string('#', filled) + new string('.', 20 - filled);
        }
        var table = new Table().Border(TableBorder.Rounded).BorderColor(Ca).AddColumn("").AddColumn(new TableColumn("").NoWrap()).AddColumn("");
        void Row(string name, double value, double max, string text) => table.AddRow(new Text(name), new Text(Meter(value, max), Accent), new Text(text));
        Row("CPU", s.CpuPct ?? 0, 100, $"{s.CpuPct ?? 0}%");
        Row("RAM", s.RamUsedGb, s.RamTotalGb, $"{s.RamUsedGb} / {s.RamTotalGb} GB");
        foreach (var g in s.Gpus)
        {
            Row($"GPU {g.Index} {g.Name.Replace("NVIDIA GeForce ", "")}", g.UsePct, 100, $"{g.UsePct}%" + (g.TempC is { } t ? $"  {t} C" : "") + (g.PowerW is { } w ? $"  {w:0} W" : ""));
            Row("    VRAM", g.MemUsedGb, g.MemTotalGb, $"{g.MemUsedGb} / {g.MemTotalGb} GB");
        }
        var lines = s.Loaded.Select(m => "ollama: " + m).Concat(s.Processes.Select(p => $"{p.Name} (PID {p.Pid})  {p.MemGb} GB")).ToList();
        return new Rows(table, new Text(lines.Count == 0 ? L.T("mon.none") : string.Join("\n", lines)));
    }

    static async Task DeployFlow(EnvInfo env)
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.deploy"));
        PrintHint("help.deploy");
        var advanced = AnsiConsole.Prompt(Menu(L.T("mode.title"), "", new[] { false, true }, x => L.T(x ? "mode.advanced" : "mode.simple") + "  -  " + L.T(x ? "mode.advanced.desc" : "mode.simple.desc"))) ;
        Settings.Advanced = advanced; Settings.Save();
        int? count = advanced ? null : AnsiConsole.Prompt(Menu(L.T("mode.users"), "",
            Simple.UserChoices.OrderByDescending(n => n == Settings.Users), n => L.T("mode.people", n)));
        var exposure = AnsiConsole.Prompt(Menu(L.T("deploy.expose"), "", new List<Exposure> { Exposure.Local, Exposure.Lan, Exposure.Public },
            x => L.T("deploy." + x.ToString().ToLowerInvariant())));
        string? url = null;
        if (exposure == Exposure.Lan) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("deploy.warnlan"))}[/]");
        if (exposure == Exposure.Public)
        {
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("deploy.warnpublic"))}[/]");
            if (!AnsiConsole.Confirm(Markup.Escape(L.T("deploy.accept")), false)) return;
            if (advanced) url = AnsiConsole.Prompt(new TextPrompt<string>(Markup.Escape($"{L.T("deploy.url")} ({L.T("deploy.urlhint")}):")).AllowEmpty());
        }
        var port = advanced ? AnsiConsole.Prompt(new TextPrompt<int>(Markup.Escape(L.T("deploy.port")) + ":").DefaultValue(Deploy.DefaultPort)) : Deploy.DefaultPort;
        try
        {
            var (result, note) = await Workflow.DeployAsync(new DeployRequest(exposure, count, port, url), env);
            if (note != null) AnsiConsole.MarkupLine($"[grey]{Markup.Escape(note)}[/]");
            AnsiConsole.WriteLine(L.T("deploy.done", result.ClientZip, result.ServerScript, result.ClientUrl));
            AnsiConsole.WriteLine(L.T("deploy.keynote", Deploy.KeyFile));
        }
        catch (Exception ex) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(ex.Message)}[/]"); }
        if (advanced) AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("mode.toparams") + ": " + L.T("menu.params"))}[/]");
        Pause();
    }

    static void ParamsFlow(EnvInfo env)
    {
        while (true)
        {
            var fw = Frameworks.Current;
            var values = Parameters.Load(fw);
            AnsiConsole.Clear();
            Banner(L.T("menu.params"));
            AnsiConsole.Write(Block($"{L.T("params.command")} - {fw.Name}", new Text(Launch.Build(fw, card: env.Gpu)), "help.params"));

            // Id: null = option row, otherwise an action
            var rows = Parameters.For(fw).Select(p => (Id: (string?)null, P: (Param?)p)).ToList();
            rows.Add(("framework", null));
            rows.Add(("reset", null));
            if (fw.Id == "ollama") rows.Add(("apply", null));
            rows.Add(("back", null));
            var row = AnsiConsole.Prompt(Menu(L.T("params.pick"), "", rows, r => r.Id switch
            {
                "framework" => $"{L.T("lbl.framework")}: {fw.Name}",
                "reset" => L.T("params.reset"),
                "apply" => L.T("params.apply"),
                "back" => L.T("menu.back"),
                _ => $"{r.P!.Key,-28} {values.GetValueOrDefault(r.P.Key) ?? L.T("params.default")}",
            }).PageSize(14).EnableSearch());

            switch (row.Id)
            {
                case "back": return;
                case "framework": ModelSettings.SaveFramework(AnsiConsole.Prompt(Menu(L.T("lbl.framework"), "", CurrentFirst(), f => f.Name).PageSize(14)).Id); continue;
                case "reset": Parameters.Reset(fw); continue;
                case "apply":
                    var list = Launch.OllamaEnv();
                    if (list.Count > 0 && AnsiConsole.Confirm(Markup.Escape(L.T("params.apply") + "?"), false))
                        foreach (var m in Optimizer.Apply(list)) AnsiConsole.WriteLine(m);
                    Pause();
                    continue;
            }

            var p = row.P!;
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(p.Key)}[/]  [grey]{Markup.Escape(p.Help)}[/]");
            if (p.Kind is ParamKind.Choice or ParamKind.Switch)
            {
                var items = (p.Choices ?? new[] { "on" }).Prepend(L.T("params.default"));
                var v = AnsiConsole.Prompt(Menu(p.Key, "", items, x => x));
                Parameters.Set(fw, p, v == L.T("params.default") ? null : v);
            }
            else
            {
                var v = AnsiConsole.Prompt(new TextPrompt<string>($"{Markup.Escape(p.Hint)}  [grey]Enter = {Markup.Escape(L.T("params.default"))}[/]:").AllowEmpty());
                if (!Parameters.Set(fw, p, v)) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(L.T("params.bad", p.Key, p.Hint))}[/]"); Pause(); }
            }
        }
    }

    /// <summary>Single card everywhere; Strata takes any number of them (none = Strata decides).</summary>
    static void GpuFlow(EnvInfo env)
    {
        if (env.Gpus.Count == 0) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("env.none"))}[/]"); Pause(); return; }
        PrintHint("help.gpu");
        var nvidia = env.Gpus.Where(g => g.Nvidia).ToList();
        if (Frameworks.Current.Id == "strata" && nvidia.Count > 0)
        {
            var prompt = new MultiSelectionPrompt<GpuInfo>()
                .Title($"[bold]{Markup.Escape(L.T("gpu.strata"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.multi"))} / {Markup.Escape(L.T("gpu.strata.auto"))}[/]")
                .NotRequired().HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
                .UseConverter(g => Markup.Escape($"{g.CudaIndex}: {g.Label}"))
                .AddChoices(nvidia);
            var saved = Gpus.StrataSelection(env.Gpus);
            foreach (var g in nvidia.Where(g => saved.Contains(g.CudaIndex!.Value))) prompt.Select(g);
            var chosen = AnsiConsole.Prompt(prompt);
            ModelSettings.SaveStrataGpus(chosen.Select(g => g.CudaIndex!.Value).OrderBy(i => i));
            if (chosen.Count > 1 && chosen.Any(g => g.VramGb < 8)) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("gpu.strata.small"))}[/]"); Pause(); }
            return;
        }
        var ordered = env.Gpus.OrderByDescending(g => g.Key == env.Gpu?.Key);
        ModelSettings.SaveGpu(AnsiConsole.Prompt(Menu(L.T("gpu.pick"), "", ordered, g => g.Label)).Key);
    }

    /// <summary>Spectre highlights the first entry, so put the saved framework there.</summary>
    static IEnumerable<Framework> CurrentFirst() => Frameworks.All.OrderByDescending(f => f.Id == Frameworks.Current.Id);

    // ------------------------------------------------------------ model hub (huggingface.co/models)
    static async Task HubFlow(EnvInfo env, string? task = null)
    {
        var q = new HfQuery { Task = task, Limit = 15 };
        while (true)
        {
            var fw = Frameworks.Current;
            q.Format = fw.HfFilter;
            AnsiConsole.Clear();
            Banner(L.T("menu.hub"));
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("hub.desc"))}[/]");

            var rows = new (string Id, string Label, string? Value)[]
            {
                ("show", L.T("hub.show"), null),
                ("search", L.T("hub.go"), q.Search),
                ("framework", L.T("lbl.framework"), fw.Name),
                ("task", L.T("hub.tab.task"), q.Task),
                ("library", L.T("hub.tab.library"), q.Library),
                ("language", L.T("hub.tab.language"), q.Language),
                ("license", L.T("hub.tab.license"), q.License),
                ("size", L.T("hub.tab.size"), HuggingFace.Sizes.FirstOrDefault(x => x.Value == q.Size).Label),
                ("other", L.T("hub.tab.other"), q.Other),
                ("sort", L.T("hub.sort"), HuggingFace.SortName(q.Sort)),
                ("back", L.T("menu.back"), null),
            };
            var row = AnsiConsole.Prompt(Menu(L.T("hub.filters"), "help.hubfilter", rows,
                r => r.Id is "show" or "back" ? r.Label : $"{r.Label}: {r.Value ?? L.T("hub.any")}").PageSize(14));

            switch (row.Id)
            {
                case "back": return;
                case "show": await HubResults(env, q); break;
                case "search":
                    q.Search = AnsiConsole.Prompt(new TextPrompt<string>(Markup.Escape(L.T("hub.search"))).AllowEmpty());
                    if (string.IsNullOrWhiteSpace(q.Search)) q.Search = null;
                    break;
                case "framework": ModelSettings.SaveFramework(AnsiConsole.Prompt(Menu(row.Label, "", CurrentFirst(), f => f.Name)).Id); break;
                case "sort": q.Sort = AnsiConsole.Prompt(Menu(row.Label, "", HuggingFace.Sorts, HuggingFace.SortName)); break;
                case "size":
                    PrintHint("help.hubsize");
                    var size = AnsiConsole.Prompt(Menu(row.Label, "", HuggingFace.Sizes.Prepend(("", L.T("hub.any"))), x => x.Item2));
                    q.Size = size.Item1 == "" ? null : size.Item1;
                    break;
                default: await PickTag(q, row.Id, row.Label); break;
            }
        }
    }

    static async Task PickTag(HfQuery q, string kind, string label)
    {
        try
        {
            var all = await HuggingFace.TagsAsync();
            var type = kind == "task" ? "pipeline_tag" : kind;
            var items = all.Where(t => t.Type == type).Prepend(new HfTag("", L.T("hub.any"), type, null)).ToList();
            var prompt = Menu($"{label}  ({L.T("hub.type")})", "", items,
                t => t.Group == null ? t.Label : $"{HuggingFace.GroupName(t.Group)} > {t.Label}").PageSize(18).EnableSearch();
            var id = AnsiConsole.Prompt(prompt).Id;
            var v = id == "" ? null : id;
            switch (kind) { case "task": q.Task = v; break; case "library": q.Library = v; break; case "language": q.Language = v; break; case "license": q.License = v; break; default: q.Other = v; break; }
        }
        catch (HttpRequestException ex) { AnsiConsole.MarkupLine($"[red]{Markup.Escape(L.T("hub.error", ex.Message))}[/]"); Pause(); }
    }

    static async Task HubResults(EnvInfo env, HfQuery q)
    {
        string? url = null;
        var found = new List<HfModel>();
        try
        {
            while (true)
            {
                var (page, next, dropped) = await AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Accent).StartAsync(L.T("hub.loading"), async _ =>
                {
                    if (url == null) return await HuggingFace.FindAsync(q);
                    var (more, after) = await HuggingFace.SearchAsync(url);
                    return (Models: more, Next: after, DroppedTask: false);
                });
                if (dropped) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("hub.dropped"))}[/]");
                found.AddRange(page);
                if (found.Count == 0) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("hub.none"))}[/]"); Pause(); return; }

                var items = found.Select(m => (Kind: 0, Model: (HfModel?)m)).ToList();
                if (next != null) items.Add((1, null));
                items.Add((2, null));
                var pick = AnsiConsole.Prompt(Menu(L.T("hub.results"), "", items, i => i.Kind switch
                {
                    1 => L.T("hub.more"),
                    2 => L.T("menu.back"),
                    _ => $"{i.Model!.Id}   ({L.Pick("下載", "downloads")} {i.Model.Downloads:N0})",
                }).PageSize(16));
                if (pick.Kind == 2) return;
                if (pick.Kind == 1) { url = next!; continue; }
                await HubFiles(env, pick.Model!);
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(L.T("hub.error", ex.Message))}[/]"); Pause();
        }
    }

    static async Task HubFiles(EnvInfo env, HfModel m)
    {
        var fw = Frameworks.Current;
        var list = await AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Accent).StartAsync(L.T("hub.loading"), _ => HuggingFace.VariantsAsync(m.Id, fw.HfFilter));
        if (list.Count == 0) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("hub.nofiles", fw.HfFilter.ToUpperInvariant()))}[/]"); Pause(); return; }
        PrintHint("help.hubfiles");
        var items = list.Select(v => (Back: false, V: v)).Append((Back: true, V: list[0]));
        var chosen = AnsiConsole.Prompt(Menu(m.Id, "", items, i => i.Back ? L.T("menu.back")
            : $"{i.V.Quant ?? i.V.Name,-12} {i.V.SizeGb,7:0.0} GB   {Plain(i.V.Fits(env, fw.Id) ? "models.fit" : "models.nofit")}{(i.V.Files > 1 && fw.HfFilter == "gguf" ? "   " + L.T("hub.split") : "")}").PageSize(16));
        if (chosen.Back) return;
        var pick = chosen.V;
        ModelSettings.Save(fw.ModelRef(m.Id, pick.Quant), fw.Id);
        AnsiConsole.MarkupLine($"[green]{Markup.Escape(L.T("models.set", fw.ModelRef(m.Id, pick.Quant)))}[/]");
        if (Downloads.For(fw, m.Id, pick) is { } dl)
        {
            AnsiConsole.MarkupLine(Markup.Escape(L.T("dl.review", pick.SizeGb)));
            AnsiConsole.WriteLine(dl.Script);
            if (AnsiConsole.Confirm(Markup.Escape(L.T("dl.confirm") + "?"), false))
            {
                Downloads.Remember(fw, m.Id, pick, dl);
                await Scripts.RunHereAsync("download", dl.Script);
            }
        }
        else AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("dl.auto"))}[/]");
        AnsiConsole.MarkupLine($"  {Markup.Escape(fw.Command(m.Id, pick.Quant))}");
        Pause();
    }

    static async Task<EnvInfo> ModelsFlow(EnvInfo env)
    {
        while (true)
        {
            AnsiConsole.Clear();
            Banner(L.T("menu.models"));
            Dashboard(env);
            AnsiConsole.WriteLine();

            var (eff, _) = ModelAdvisor.Effective(env);
            var rec = ModelAdvisor.Recommend(env).Tag;
            var t = new Table().Border(TableBorder.Rounded).BorderColor(Ca)
                .AddColumn("").AddColumn("model").AddColumn("GB").AddColumn("").AddColumn("");
            foreach (var m in ModelAdvisor.Models)
            {
                var flags = new List<string>();
                if (ModelAdvisor.IsInstalled(m.Tag, env)) flags.Add(L.T("models.installed"));
                if (m.Tag == rec) flags.Add(L.T("models.recommended"));
                t.AddRow(new Markup(m.Tag == eff ? "[bold]*[/]" : " "), new Text(m.Tag), new Text($"~{m.SizeGb:0.#}"),
                    ModelAdvisor.Fits(m, env) ? new Markup($"[green]{Markup.Escape(Plain("models.fit"))}[/]") : new Markup($"[red]{Markup.Escape(Plain("models.nofit"))}[/]"),
                    new Markup($"[grey]{Markup.Escape(string.Join(" / ", flags))}[/]"));
            }
            AnsiConsole.Write(Block(L.T("sec.models"), t, "help.models"));
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(L.T("models.note"))}[/]");
            AnsiConsole.WriteLine();

            var act = AnsiConsole.Prompt(Menu(L.T("sec.actions"), "", new[] { "set", "auto", "pull", "back" }, a => a switch
            {
                "set" => L.T("btn.setdefault"), "auto" => L.T("btn.autopick"), "pull" => L.T("btn.pull"), _ => L.T("menu.back"),
            }));
            if (act == "back") return env;
            if (act == "auto") { ModelSettings.Save(null); continue; }

            var pick = AnsiConsole.Prompt(Menu(L.T("sec.models"), "", ModelAdvisor.Models, m => m.Label + (ModelAdvisor.Fits(m, env) ? "" : "  [" + Plain("models.nofit") + "]")));
            if (act == "set")
            {
                ModelSettings.Save(pick.Tag);
                if (!ModelAdvisor.Fits(pick, env)) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("models.toobig", pick.Tag))}[/]"); Pause(); }
            }
            else
            {
                if (Frameworks.Current.Id != "ollama") { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("fw.nopull", Frameworks.Current.Name, "hf download <repo>"))}[/]"); Pause(); continue; }
                PrintHint("help.pull");
                if (!AnsiConsole.Confirm(Markup.Escape(L.T("tui.confirm")), false)) continue;
                var (_, msg) = await AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Accent)
                    .StartAsync(L.T("models.pulling", pick.Tag), _ => ModelAdvisor.PullAsync(pick.Tag, env));
                AnsiConsole.WriteLine(msg);
                env = await Scan();
                Pause();
            }
        }
    }

    static void OptimizeFlow(EnvInfo env)
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.optimize"));
        Dashboard(env);
        AnsiConsole.WriteLine();
        var recs = Optimizer.Recommend(env);
        if (recs.Count == 0) { AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(L.T("opt.none"))}[/]"); Pause(); return; }

        var t = new Table().Border(TableBorder.Rounded).BorderColor(Ca).AddColumn("key").AddColumn("value").AddColumn("");
        foreach (var r in recs) t.AddRow(new Text(r.Key), new Markup($"[bold]{Markup.Escape(r.Value)}[/]"), new Markup($"[grey]{Markup.Escape(r.Reason)}[/]"));
        AnsiConsole.Write(Block(L.T("sec.tuning"), t, "help.opt"));
        if (AnsiConsole.Confirm(Markup.Escape(L.T("btn.apply") + "?"), false))
            foreach (var m in Optimizer.Apply(recs)) AnsiConsole.WriteLine(m);
        Pause();
    }

    static void LangFlow()
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.language"));
        PrintHint("help.lang");
        var saved = Settings.SavedLang is { } l ? l.ToString().ToLowerInvariant() : "auto";
        var pick = AnsiConsole.Prompt(Menu(L.T("sec.lang"), "help.lang", new[] { "auto", "zh", "en" },
            x => (x == saved ? "* " : "  ") + (x == "auto" ? $"{L.T("lang.auto")} ({L.T("lang.follow")})" : x == "zh" ? "中文" : "English")));
        if (pick == "auto") L.SetAuto(); else if (L.TryParse(pick, out var lang)) L.Set(lang);
    }

    static void ThemeFlow()
    {
        AnsiConsole.Clear();
        Banner(L.T("menu.theme"));
        PrintHint("help.theme");
        PrintThemes();
        AnsiConsole.WriteLine();
        var pick = AnsiConsole.Prompt(Menu(L.T("tui.theme"), "help.theme", Themes.All, t => (t.Id == Settings.Theme ? "* " : "  ") + t.Name));
        Settings.Theme = pick.Id;
        Settings.Save();
    }

    /// <summary>Non-interactive: print a swatch of every theme (used by `ezmcp theme`).</summary>
    public static void PrintThemes()
    {
        foreach (var t in Themes.All)
        {
            var sw = string.Concat(Enumerable.Range(0, 24).Select(i =>
            {
                var (r, g, b) = Themes.Lerp(t, i / 23.0);
                return $"[#{r:X2}{g:X2}{b:X2}]#[/]";
            }));
            AnsiConsole.MarkupLine($"{(t.Id == Settings.Theme ? "*" : " ")} {t.Id,-8} {sw}  {Markup.Escape(t.Name)}");
        }
    }
}
