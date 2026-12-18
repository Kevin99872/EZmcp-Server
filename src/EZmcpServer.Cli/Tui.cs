using EZmcpServer.Core;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace EZmcpServer.Cli;

/// <summary>Terminal "desktop" UI: themed panels, gradient title, arrow-key menus. Mirrors the GUI sidebar.</summary>
public static class Tui
{
    enum Act { Quick, Image, Text, Custom, Models, Optimize, Detect, Lang, Theme, Exit }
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
        var gpu = e.GpuName == null ? L.T("env.none") : $"{e.GpuName} ({e.VramGb} GB)";
        var env = new Rows(
            new Markup(Chips(e)),
            new Markup($"[grey]{L.T("env.gpu")}:[/] {Markup.Escape(gpu)}   [grey]{L.T("env.ram")}:[/] {e.RamGb} GB"));

        var (gb, basis) = ModelAdvisor.Budget(e);
        var (eff, isAuto) = ModelAdvisor.Effective(e);
        var model = new Rows(
            new Markup($"[bold {Ca.ToMarkup()}]{Markup.Escape(eff)}[/]  [grey]{Markup.Escape(isAuto ? L.T("models.auto") : L.T("models.manual"))}[/]"),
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
        while (true)
        {
            AnsiConsole.Clear();
            Banner();
            Dashboard(env);
            AnsiConsole.WriteLine();

            var prompt = new SelectionPrompt<Item>()
                .Title($"[bold]{Markup.Escape(L.T("menu.choose"))}[/]  [grey]{Markup.Escape(L.T("tui.hint.menu"))}[/]")
                .PageSize(16).WrapAround()
                .Mode(SelectionMode.Leaf)
                .HighlightStyle(new Style(Color.Black, Ca, Decoration.Bold))
                .UseConverter(i => Markup.Escape(i.Label))
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.build")), new[]
                {
                    new Item(Act.Quick, L.T("menu.quick")),
                    new Item(Act.Image, L.T("menu.detail") + " > " + L.T("menu.t2i")),
                    new Item(Act.Text, L.T("menu.detail") + " > " + L.T("menu.text")),
                    new Item(Act.Custom, L.T("menu.detail") + " > " + L.T("menu.custom")),
                })
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.tools")), new[]
                {
                    new Item(Act.Models, L.T("menu.models")),
                    new Item(Act.Optimize, L.T("menu.optimize")),
                    new Item(Act.Detect, L.T("menu.detect")),
                })
                .AddChoiceGroup(new Item(Act.Exit, L.T("nav.settings")), new[]
                {
                    new Item(Act.Theme, L.T("nav.settings") + " > " + L.T("menu.theme")),
                    new Item(Act.Lang, L.T("nav.settings") + " > " + L.T("menu.language")),
                })
                .AddChoices(new Item(Act.Exit, L.T("menu.exit")));

            switch (AnsiConsole.Prompt(prompt).Act)
            {
                case Act.Quick: await BuildFlow(L.T("menu.quick"), Catalog.QuickSet(), quick: true, env); break;
                case Act.Image: await BuildFlow(L.T("menu.t2i"), Catalog.ByType("image"), false, env); break;
                case Act.Text: await BuildFlow(L.T("menu.text"), Catalog.ByType("text"), false, env); break;
                case Act.Custom: await BuildFlow(L.T("menu.custom"), Catalog.All(), false, env, allowPath: true); break;
                case Act.Models: env = await ModelsFlow(env); break;
                case Act.Optimize: OptimizeFlow(env); break;
                case Act.Detect: env = await Scan(); AnsiConsole.Clear(); Banner(L.T("menu.detect")); Dashboard(env); Pause(); break;
                case Act.Lang: LangFlow(); break;
                case Act.Theme: ThemeFlow(); break;
                default: return 0;
            }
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

        // 2 method + dry run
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
        var pick = AnsiConsole.Prompt(Menu(L.T("sec.lang"), "help.lang", new[] { Lang.Zh, Lang.En }, l => (l == L.Current ? "* " : "  ") + (l == Lang.Zh ? "中文" : "English")));
        L.Set(pick);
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
                return $"[#{r:X2}{g:X2}{b:X2}]█[/]";
            }));
            AnsiConsole.MarkupLine($"{(t.Id == Settings.Theme ? "*" : " ")} {t.Id,-8} {sw}  {Markup.Escape(t.Name)}");
        }
    }
}
