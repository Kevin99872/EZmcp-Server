using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

public enum PageKind { Quick, Image, Text, Custom, Models, Optimize, Detect, Theme, Language, Browse, Params, Install, Agents, Monitor, Deploy, Setup }

public partial class MainWindow : Window
{
    readonly TransitioningContentControl _host = new();
    readonly Dictionary<PageKind, Button> _nav = new();
    readonly DispatcherTimer _flow = new() { Interval = TimeSpan.FromMilliseconds(40) };
    LinearGradientBrush _bg = new();
    double _angle;
    /// <summary>From --page; null = decide on opening.</summary>
    public static PageKind? InitialPage;
    PageKind _page = InitialPage ?? (Settings.SetupDone ? PageKind.Quick : PageKind.Setup);
    EnvInfo? _env;

    public MainWindow()
    {
        Width = 1140; Height = 780; MinWidth = 860; MinHeight = 560;
        _flow.Tick += (_, _) => Flow();
        L.Changed += () => Dispatcher.UIThread.Post(Rebuild);
        Rebuild();
        _ = FirstLookAsync(InitialPage != null);
    }

    // ------------------------------------------------------------ shell
    void Rebuild()
    {
        Title = L.T("app.title");
        Icon = new WindowIcon(AssetLoader.Open(new Uri($"avares://EZmcp-Server/Assets/icon-{Settings.Theme}.png")));   // icon follows the theme
        MakeBackground();
        _nav.Clear();

        var shell = new Grid { ColumnDefinitions = new ColumnDefinitions("250,*") };
        var side = BuildSidebar();
        Grid.SetColumn(side, 0);
        Grid.SetColumn(_host, 1);
        shell.Children.Add(side);
        (_host.Parent as Panel)?.Children.Remove(_host);   // reused on every rebuild; Avalonia allows one parent
        shell.Children.Add(_host);
        Content = shell;

        if (Settings.Motion) _flow.Start(); else _flow.Stop();
        Show(_page, animate: false);
    }

    /// <summary>Dark base with a theme-tinted band; the gradient axis slowly rotates (see Flow).</summary>
    void MakeBackground()
    {
        var th = Themes.Current;
        var a = Color.Parse(th.A);
        var tint = Color.FromArgb(255, (byte)(11 + (a.R - 11) * .16), (byte)(16 + (a.G - 16) * .16), (byte)(32 + (a.B - 32) * .22));
        _bg = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#0A0F1E"), 0),
                new GradientStop(tint, 0.55),
                new GradientStop(Color.Parse("#0A0F1E"), 1),
            },
        };
        Background = _bg;
    }

    void Flow()
    {
        _angle += 0.012;
        var (c, s) = (Math.Cos(_angle) * .5, Math.Sin(_angle) * .5);
        _bg.StartPoint = new RelativePoint(.5 + c, .5 + s, RelativeUnit.Relative);
        _bg.EndPoint = new RelativePoint(.5 - c, .5 - s, RelativeUnit.Relative);
    }

    async Task RefreshEnvAsync()
    {
        _env = await Detector.DetectAsync();
        Dispatcher.UIThread.Post(() => Show(_page, animate: false));
    }

    void Show(PageKind k, bool animate = true)
    {
        _page = k;
        foreach (var (kind, b) in _nav) b.Classes.Set("active", kind == k);
        // never null: a cross-fade leaves the old presenter transparent, and without a transition the next page would appear in it unseen
        _host.PageTransition = new CrossFade(TimeSpan.FromMilliseconds(animate && Settings.Motion ? 240 : 1));
        _host.Content = k switch
        {
            PageKind.Quick => BuildBuild(L.T("menu.quick"), L.T("quick.desc"), "help.quick", Catalog.QuickSet(), quick: true),
            PageKind.Image => BuildBuild(L.T("menu.t2i"), L.T("t2i.desc"), null, Catalog.ByType("image")),
            PageKind.Text => BuildBuild(L.T("menu.text"), L.T("text.desc"), null, Catalog.ByType("text")),
            PageKind.Custom => BuildBuild(L.T("menu.custom"), L.T("custom.desc"), null, Catalog.All(), allowPath: true),
            PageKind.Models => BuildModels(),
            PageKind.Browse => BuildBrowse(),
            PageKind.Params => BuildParams(),
            PageKind.Install => BuildInstall(),
            PageKind.Agents => BuildAgents(),
            PageKind.Monitor => BuildMonitor(),
            PageKind.Deploy => BuildDeploy(),
            PageKind.Setup => BuildSetup(),
            PageKind.Optimize => BuildOptimize(),
            PageKind.Theme => BuildTheme(),
            PageKind.Language => BuildLanguage(),
            _ => BuildDetect(),
        };
    }

    // ------------------------------------------------------------ sidebar
    Control BuildSidebar()
    {
        Button Nav(string text, PageKind k, bool sub = false)
        {
            var b = new Button { Content = text };
            b.Classes.Add("nav"); if (sub) b.Classes.Add("sub");
            b.Click += (_, _) => Show(k);
            _nav[k] = b;
            return b;
        }
        TextBlock Group(string t) { var g = new TextBlock { Text = t.ToUpperInvariant() }; g.Classes.Add("group"); return g; }

        var logo = new StackPanel { Margin = new Thickness(22, 24, 16, 8), Spacing = 2 };
        var name = new TextBlock { Text = "EZmcp-Server", FontSize = 21, FontWeight = FontWeight.Bold };
        name.Classes.Add("accent");
        logo.Children.Add(name);
        logo.Children.Add(new TextBlock { Text = "MCP · ollama · mtplx · oMLX", FontSize = 11, Opacity = .55 });

        var nav = new StackPanel();
        nav.Children.Add(Group(L.T("nav.build")));
        nav.Children.Add(Nav(L.T("menu.setup"), PageKind.Setup));
        nav.Children.Add(Nav(L.T("menu.quick"), PageKind.Quick));
        nav.Children.Add(new TextBlock { Text = L.T("menu.detail"), Margin = new Thickness(22, 10, 0, 2), Opacity = .8, FontWeight = FontWeight.SemiBold });
        nav.Children.Add(Nav(L.T("menu.t2i"), PageKind.Image, sub: true));
        nav.Children.Add(Nav(L.T("menu.text"), PageKind.Text, sub: true));
        nav.Children.Add(Nav(L.T("menu.custom"), PageKind.Custom, sub: true));
        nav.Children.Add(Group(L.T("nav.tools")));
        nav.Children.Add(Nav(L.T("menu.models"), PageKind.Models));
        nav.Children.Add(Nav(L.T("menu.hub"), PageKind.Browse));
        nav.Children.Add(Nav(L.T("menu.params"), PageKind.Params));
        nav.Children.Add(Nav(L.T("menu.agents"), PageKind.Agents));
        nav.Children.Add(Nav(L.T("menu.deploy"), PageKind.Deploy));
        nav.Children.Add(Nav(L.T("menu.monitor"), PageKind.Monitor));
        nav.Children.Add(Nav(L.T("menu.optimize"), PageKind.Optimize));
        nav.Children.Add(Nav(L.T("menu.detect"), PageKind.Detect));
        nav.Children.Add(Group(L.T("nav.settings")));
        nav.Children.Add(Nav(L.T("menu.theme"), PageKind.Theme, sub: true));
        nav.Children.Add(Nav(L.T("menu.language"), PageKind.Language, sub: true));
        nav.Children.Add(Nav(L.T("menu.install"), PageKind.Install, sub: true));
        foreach (var (kind, b) in _nav) b.Classes.Set("active", kind == _page);

        var dock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(logo, Dock.Top);
        dock.Children.Add(logo);
        dock.Children.Add(new ScrollViewer { Content = nav });

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#40000000")),
            BorderBrush = new SolidColorBrush(Color.Parse("#22FFFFFF")),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = dock,
        };
    }

    // ------------------------------------------------------------ settings pages
    Control BuildTheme()
    {
        var tiles = new WrapPanel();
        foreach (var th in Themes.All)
        {
            var selected = th.Id == Settings.Theme;
            var label = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Children =
                {
                    new TextBlock { Text = (selected ? "\u2713 " : "") + th.Name, FontWeight = FontWeight.Bold, FontSize = 16, Foreground = Brushes.White },
                    new TextBlock { Text = $"{th.A}  {th.B}", FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#CCFFFFFF")) },
                },
            };
            var face = new Border
            {
                Width = 200, Height = 96, CornerRadius = new CornerRadius(14), Padding = new Thickness(14),
                BorderThickness = new Thickness(2), BorderBrush = selected ? Brushes.White : Brushes.Transparent,
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.Parse(th.A), 0), new GradientStop(Color.Parse(th.B), 1) },
                },
                Child = label,
            };
            var tile = new Button { Content = face, Padding = new Thickness(0), Margin = new Thickness(0, 0, 14, 14), Background = Brushes.Transparent };
            var id = th.Id;
            tile.Click += (_, _) => { Settings.Theme = id; Settings.Save(); App.ApplyTheme(Themes.Current); Rebuild(); };
            tiles.Children.Add(tile);
        }

        var motion = new ToggleSwitch { IsChecked = Settings.Motion, OnContent = null, OffContent = null };
        motion.IsCheckedChanged += (_, _) =>
        {
            Settings.Motion = motion.IsChecked == true; Settings.Save();
            if (Settings.Motion) _flow.Start(); else _flow.Stop();
        };

        return Page(L.T("menu.theme"), L.T("theme.desc"), null,
            Card(L.T("sec.theme"), "help.theme", tiles),
            Card(L.T("sec.motion"), "help.motion", Row(L.T("sec.motion"), null, motion), Muted(L.T("help.motion2"))));
    }

    Control BuildLanguage()
    {
        var tiles = new WrapPanel();
        void Tile(string name, string sub, Lang? lang)
        {
            var on = Settings.SavedLang == lang;
            var b = new Button
            {
                Width = 200, Height = 76, Margin = new Thickness(0, 0, 14, 14),
                HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(16, 10),
                Content = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = (on ? "\u2713 " : "") + name, FontSize = 17, FontWeight = FontWeight.Bold },
                        new TextBlock { Text = sub, FontSize = 11, Opacity = .7 },
                    },
                },
            };
            if (on) b.Classes.Add("primary"); else b.Classes.Add("ghost");
            b.Click += (_, _) => { if (lang is { } chosen) L.Set(chosen); else L.SetAuto(); };
            tiles.Children.Add(b);
        }
        Tile(L.T("lang.auto"), L.T("lang.follow"), null);
        Tile("中文", "繁體中文", Lang.Zh);
        Tile("English", "English (US)", Lang.En);

        return Page(L.T("menu.language"), L.T("lang.desc"), null, Card(L.T("sec.lang"), "help.lang", tiles));
    }

    // ------------------------------------------------------------ building blocks
    /// <summary>The "(?)" bubble: hover shows a wrapped explanation.</summary>
    static Control Help(string key)
    {
        var tip = new TextBlock { Text = L.T(key), TextWrapping = TextWrapping.Wrap, MaxWidth = 340, LineHeight = 20 };
        var b = new Border { Child = new TextBlock() };
        b.Classes.Add("help");
        ToolTip.SetTip(b, tip);
        ToolTip.SetShowDelay(b, 80);
        ToolTip.SetPlacement(b, PlacementMode.Right);
        return b;
    }

    static Control Row(string label, string? helpKey, Control field)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        p.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 });
        p.Children.Add(field);
        if (helpKey != null) p.Children.Add(Help(helpKey));
        return p;
    }

    /// <summary>A themed block: accent bar, title, (?) help, then content.</summary>
    static Control Card(string title, string? helpKey, params Control[] content)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var t = new TextBlock { Text = title }; t.Classes.Add("h2");
        head.Children.Add(t);
        if (helpKey != null) head.Children.Add(Help(helpKey));

        var bar = new Border { Width = 36, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        bar.Classes.Add("bar");

        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(head);
        body.Children.Add(bar);
        foreach (var c in content) body.Children.Add(c);

        var card = new Border { Child = body };
        card.Classes.Add("card");
        return card;
    }

    static Control Page(string title, string? desc, string? helpKey, params Control[] cards)
    {
        var stack = new StackPanel { Spacing = 16, Margin = new Thickness(32, 28, 32, 32), MaxWidth = 920, HorizontalAlignment = HorizontalAlignment.Stretch };
        var h = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var t = new TextBlock { Text = title }; t.Classes.Add("h1"); t.Classes.Add("accent");
        h.Children.Add(t);
        if (helpKey != null) h.Children.Add(Help(helpKey));
        stack.Children.Add(h);
        if (desc != null) { var d = new TextBlock { Text = desc }; d.Classes.Add("muted"); stack.Children.Add(d); }
        foreach (var c in cards) stack.Children.Add(c);
        stack.Children.Add(new TextBlock { Text = L.T("help.hover"), FontSize = 11, Opacity = .45 });
        var sv = new ScrollViewer { Content = stack };
        Dispatcher.UIThread.Post(() => sv.ScrollToHome(), DispatcherPriority.Loaded);
        return sv;
    }

    static TextBlock Muted(string s) { var t = new TextBlock { Text = s }; t.Classes.Add("muted"); return t; }

    static TextBox LogBox() => new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 150, MaxHeight = 300,
        FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace"),
    };

    static void Append(TextBox box, string line) =>
        Dispatcher.UIThread.Post(() => { box.Text += line + Environment.NewLine; box.CaretIndex = box.Text.Length; });

    Control EnvChips()
    {
        var wrap = new WrapPanel();
        if (_env == null) { wrap.Children.Add(Muted(L.T("log.running"))); return wrap; }
        void Chip(string name, bool ok, string? extra = null)
        {
            var t = new TextBlock
            {
                Text = $"{(ok ? "[OK]" : "[--]")} {name}{(extra != null ? " · " + extra : "")}",
                Foreground = ok ? Brushes.MediumSeaGreen : new SolidColorBrush(Color.Parse("#99FFFFFF")),
            };
            var c = new Border { Child = t }; c.Classes.Add("chip");
            wrap.Children.Add(c);
        }
        Chip("ollama", _env.Tools["ollama"] != null, _env.OllamaRunning ? L.T("env.running") : null);
        Chip("mtplx", _env.Tools["mtplx"] != null);
        Chip("oMLX", _env.Tools["omlx"] != null);
        foreach (var n in new[] { "node", "uvx", "python", "docker" }) Chip(n, _env.Tools[n] != null);
        return wrap;
    }

    Control EnvCard()
    {
        var all = _env == null ? L.T("log.running") : _env.Gpus.Count == 0 ? L.T("env.none") : string.Join("\n", _env.Gpus.Select(g => g.Label));
        var items = new List<Control> { EnvChips(), Muted($"{L.T("env.gpu")}:\n{all}\n{L.T("env.ram")}: {_env?.RamGb} GB") };
        // build pages and the hub have their own picker next to the framework
        if (_page is PageKind.Models or PageKind.Optimize or PageKind.Detect)
            items.Add(GpuPicker(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => Show(_page, false))));
        return Card(L.T("sec.env"), "help.env", items.ToArray());
    }

    // ------------------------------------------------------------ build pages
    Control BuildBuild(string title, string desc, string? helpKey, List<McpServerDef> servers, bool quick = false, bool allowPath = false)
    {
        // ① target
        var clientNames = new List<string> { L.T("client.desktop"), L.T("client.cursor"), L.T("client.project") };
        if (allowPath) clientNames.Add(L.T("client.custom"));
        var client = new ComboBox { ItemsSource = clientNames, SelectedIndex = 0, MinWidth = 240 };
        var path = new TextBox { PlaceholderText = L.T("lbl.path"), MinWidth = 360, IsVisible = false };
        client.SelectionChanged += (_, _) => path.IsVisible = allowPath && client.SelectedIndex == 3;
        var targetRows = new List<Control> { Row(L.T("lbl.client"), "help.client", client) };
        if (allowPath) targetRows.Add(Row(L.T("lbl.path"), "help.path", path));
        var target = Card(L.T("sec.target"), "help.target", targetRows.ToArray());

        // ② method
        var methods = new List<string> { L.T("method.auto"), "npx", "uvx", "pip", "docker" };
        var method = new ComboBox { ItemsSource = methods, SelectedIndex = 0, MinWidth = 160 };
        var dry = new ToggleSwitch { OnContent = null, OffContent = null };
        var methodCard = Card(L.T("sec.method"), null, Row(L.T("lbl.method"), "help.method", method), Row(L.T("lbl.dryrun"), "help.dry", dry));

        // ③ servers
        var checks = new List<(CheckBox Box, McpServerDef Def)>();
        var list = new StackPanel { Spacing = 8 };
        foreach (var s in servers)
        {
            var chip = new TextBlock { Text = s.Verified ? L.T("tag.verified") : L.T("tag.unverified"), FontSize = 11, Foreground = s.Verified ? Brushes.MediumSeaGreen : Brushes.Orange };
            var cb = new CheckBox
            {
                IsChecked = s.Verified && (quick || s.Recommended), IsEnabled = !quick,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = $"{s.Name}  ·  {s.Id}  ·  {string.Join("/", s.Methods.Select(m => m.Kind))}", FontWeight = FontWeight.SemiBold },
                        Muted(s.Desc), chip,
                    },
                },
            };
            checks.Add((cb, s)); list.Children.Add(cb);
        }
        if (servers.Count == 0) list.Children.Add(Muted(L.T("log.nothing")));
        var serversCard = Card(L.T("sec.servers"), "help.servers", list);

        // ④ run
        var log = LogBox();
        var progress = new ProgressBar { IsIndeterminate = true, IsVisible = false, Height = 4 };
        var btn = new Button { Content = L.T("btn.build"), HorizontalAlignment = HorizontalAlignment.Left };
        btn.Classes.Add("primary");
        btn.Click += async (_, _) =>
        {
            var ids = checks.Where(c => c.Box.IsChecked == true).Select(c => c.Def.Id).ToList();
            var tgt = client.SelectedIndex switch { 1 => ClientTarget.Cursor, 2 => ClientTarget.Project, 3 => ClientTarget.Custom, _ => ClientTarget.Desktop };
            if (tgt == ClientTarget.Custom && string.IsNullOrWhiteSpace(path.Text)) { Append(log, L.T("lbl.path") + "?"); return; }
            var req = new BuildRequest
            {
                Ids = ids, Client = tgt, CustomPath = path.Text?.Trim(),
                Method = method.SelectedIndex <= 0 ? null : methods[method.SelectedIndex],
                DryRun = dry.IsChecked == true,
            };
            btn.IsEnabled = false; progress.IsVisible = true; log.Text = L.T("log.running") + Environment.NewLine;
            try
            {
                var env = _env ?? await Detector.DetectAsync();
                await Task.Run(() => BuildService.RunAsync(req, env, line => Append(log, line)));
            }
            catch (Exception ex) { Append(log, ex.Message); }
            finally { btn.IsEnabled = true; progress.IsVisible = false; }
        };
        var runCard = Card(L.T("sec.run"), "help.run", btn, progress, log);

        var frameworkCard = FrameworkCard(_page switch { PageKind.Image => "text-to-image", PageKind.Text => "text-generation", _ => null });
        var cards = new List<Control> { EnvCard(), target, frameworkCard, methodCard, serversCard, runCard };
        if (quick) cards.Insert(0, StepsCard());
        return Page(title, desc, helpKey, cards.ToArray());
    }

    /// <summary>Checklist from nothing to a working setup; the button jumps to where the next step is done.</summary>
    Control StepsCard()
    {
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Muted(L.T("log.running")));
        async void Load()
        {
            if (_env == null) return;
            var steps = await Readiness.CheckAsync(_env);
            body.Children.Clear();
            foreach (var (s, i) in steps.Select((s, i) => (s, i + 1)))
                body.Children.Add(new TextBlock { Text = $"{(s.Done ? "\u2713" : i + ".")}  {s.Title}", Foreground = s.Done ? Brushes.MediumSeaGreen : Brushes.White });
            body.Children.Add(new TextBlock { Text = Readiness.Next(steps), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold });
            var target = steps.FirstOrDefault(s => !s.Done)?.Target ?? StepTarget.Agents;
            var go = new Button { Content = L.T("step.go"), HorizontalAlignment = HorizontalAlignment.Left };
            go.Classes.Add("primary");
            go.Click += (_, _) => Show(target switch
            {
                StepTarget.Install => PageKind.Install, StepTarget.Models => PageKind.Models, StepTarget.Hub => PageKind.Browse,
                StepTarget.Params => PageKind.Params, _ => PageKind.Agents,
            });
            body.Children.Add(go);
        }
        Load();
        return Card(L.T("step.title"), null, body);
    }

    // ------------------------------------------------------------ models page
    Control BuildModels()
    {
        if (_env == null) return Page(L.T("menu.models"), L.T("models.desc"), null, Card(L.T("sec.env"), "help.env", Muted(L.T("log.running"))));
        var env = _env;
        var log = LogBox(); log.MinHeight = 90;

        var (gb, basis) = ModelAdvisor.Budget(env);
        var (eff, isAuto) = ModelAdvisor.Effective(env);
        var rec = ModelAdvisor.Recommend(env).Tag;

        var effText = new TextBlock { Text = L.T("models.effective", eff, isAuto ? L.T("models.auto") : L.T("models.manual")), FontWeight = FontWeight.SemiBold, FontSize = 16 };
        effText.Classes.Add("accent");
        var current = Card(L.T("sec.current"), "help.default",
            effText,
            Row(L.T("env.gpu"), "help.budget", Muted($"{(env.GpuName == null ? L.T("env.none") : $"{env.GpuName} ({env.VramGb} GB)")}  ·  {L.T("models.budget", gb, L.T("models.basis." + basis))}")));

        var listBox = new ListBox { MaxHeight = 340, Background = Brushes.Transparent };
        foreach (var m in ModelAdvisor.Models)
        {
            var fits = ModelAdvisor.Fits(m, env);
            var flags = new List<string>();
            if (ModelAdvisor.IsInstalled(m.Tag, env)) flags.Add(L.T("models.installed"));
            if (m.Tag == rec) flags.Add(L.T("models.recommended"));
            if (m.Tag == eff) flags.Add("*");
            listBox.Items.Add(new ListBoxItem
            {
                Tag = m,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 14,
                    Children =
                    {
                        new TextBlock { Text = m.Tag, Width = 150, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = $"~{m.SizeGb:0.#} GB", Width = 80 },
                        new TextBlock { Text = fits ? L.T("models.fit") : L.T("models.nofit"), Width = 80, Foreground = fits ? Brushes.MediumSeaGreen : Brushes.IndianRed },
                        new TextBlock { Text = string.Join(" · ", flags), Opacity = .75 },
                    },
                },
            });
        }
        var listCard = Card(L.T("sec.models"), "help.models", listBox, Muted(L.T("models.note")));

        ModelInfo? Selected() => (listBox.SelectedItem as ListBoxItem)?.Tag as ModelInfo;

        var set = new Button { Content = L.T("btn.setdefault") }; set.Classes.Add("primary");
        set.Click += (_, _) =>
        {
            if (Selected() is not { } m) { Append(log, L.T("models.pick")); return; }
            ModelSettings.Save(m.Tag);
            Show(PageKind.Models, animate: false);
        };
        var auto = new Button { Content = L.T("btn.autopick") }; auto.Classes.Add("ghost");
        auto.Click += (_, _) => { ModelSettings.Save(null); Show(PageKind.Models, animate: false); };
        var pull = new Button { Content = L.T("btn.pull"), IsEnabled = env.Tools["ollama"] != null && Frameworks.Current.Id == "ollama" }; pull.Classes.Add("ghost");
        pull.Click += async (_, _) =>
        {
            var tag = Selected()?.Tag ?? eff;
            pull.IsEnabled = false;
            Append(log, L.T("models.pulling", tag));
            try
            {
                var (_, msg) = await Task.Run(() => ModelAdvisor.PullAsync(tag, env));
                Append(log, msg);
                await RefreshEnvAsync();
            }
            finally { pull.IsEnabled = true; }
        };
        var pullHelp = Help("help.pull");
        var actions = Card(L.T("sec.actions"), null,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { set, auto, pull, pullHelp } }, log);

        return Page(L.T("menu.models"), L.T("models.desc"), null, EnvCard(), current, listCard, actions);
    }

    // ------------------------------------------------------------ optimize / detect
    Control BuildOptimize()
    {
        var recs = _env == null ? new List<Tuning>() : Optimizer.Recommend(_env);
        var log = LogBox(); log.MinHeight = 80;

        var rows = new StackPanel { Spacing = 8 };
        if (recs.Count == 0) rows.Children.Add(Muted(L.T("opt.none")));
        foreach (var t in recs)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            line.Children.Add(new TextBlock { Text = $"{t.Key} = {t.Value}", FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace") });
            var h = new Border { Child = new TextBlock() }; h.Classes.Add("help");   // hover = the reason for this value
            ToolTip.SetTip(h, new TextBlock { Text = t.Reason, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
            ToolTip.SetShowDelay(h, 80);
            line.Children.Add(h);
            rows.Children.Add(line);
        }
        if (_env is { IsAppleSilicon: false }) rows.Children.Add(Muted(L.T("env.mlx.na")));

        var btn = new Button { Content = L.T("btn.apply"), IsEnabled = recs.Count > 0, HorizontalAlignment = HorizontalAlignment.Left };
        btn.Classes.Add("primary");
        btn.Click += (_, _) => { log.Text = ""; foreach (var m in Optimizer.Apply(recs)) Append(log, m); };

        return Page(L.T("menu.optimize"), null, null,
            EnvCard(), Card(L.T("sec.tuning"), "help.opt", rows, btn), Card(L.T("lbl.log"), "help.log", log));
    }

    Control BuildDetect()
    {
        var box = LogBox(); box.MaxHeight = 420; box.MinHeight = 260;
        box.Text = _env == null ? L.T("log.running") : Detector.Describe(_env);
        var btn = new Button { Content = L.T("btn.refresh"), HorizontalAlignment = HorizontalAlignment.Left };
        btn.Classes.Add("primary");
        btn.Click += async (_, _) => { btn.IsEnabled = false; box.Text = L.T("log.running"); await RefreshEnvAsync(); };
        return Page(L.T("menu.detect"), null, null, EnvCard(), Card(L.T("sec.report"), "help.detect", box, btn));
    }
}
