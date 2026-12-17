using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

public enum PageKind { Quick, Image, Text, Custom, Models, Optimize, Detect }

public class MainWindow : Window
{
    readonly ContentControl _host = new();
    readonly DockPanel _root = new();
    PageKind _page = PageKind.Quick;
    EnvInfo? _env;

    public MainWindow()
    {
        Width = 1000; Height = 720; MinWidth = 760; MinHeight = 520;
        Content = _root;
        L.Changed += () => Dispatcher.UIThread.Post(Rebuild);
        Rebuild();
        _ = RefreshEnvAsync();
    }

    async Task RefreshEnvAsync()
    {
        _env = await Detector.DetectAsync();
        Dispatcher.UIThread.Post(() => Show(_page));
    }

    void Rebuild()
    {
        Title = L.T("app.title");
        _root.Children.Clear();
        var menu = BuildMenu();
        DockPanel.SetDock(menu, Dock.Top);
        _root.Children.Add(menu);
        _root.Children.Add(_host);
        Show(_page);
    }

    Menu BuildMenu()
    {
        MenuItem Item(string header, PageKind k) { var m = new MenuItem { Header = header }; m.Click += (_, _) => Show(k); return m; }

        var detail = new MenuItem { Header = L.T("menu.detail") };
        detail.Items.Add(Item(L.T("menu.t2i"), PageKind.Image));
        detail.Items.Add(Item(L.T("menu.text"), PageKind.Text));
        detail.Items.Add(Item(L.T("menu.custom"), PageKind.Custom));

        var lang = new MenuItem { Header = L.T("menu.lang") };
        var zh = new MenuItem { Header = "中文" }; zh.Click += (_, _) => L.Set(Lang.Zh);
        var en = new MenuItem { Header = "English" }; en.Click += (_, _) => L.Set(Lang.En);
        lang.Items.Add(zh); lang.Items.Add(en);

        var menu = new Menu();
        menu.Items.Add(Item(L.T("menu.quick"), PageKind.Quick));
        menu.Items.Add(detail);
        menu.Items.Add(Item(L.T("menu.models"), PageKind.Models));
        menu.Items.Add(Item(L.T("menu.optimize"), PageKind.Optimize));
        menu.Items.Add(Item(L.T("menu.detect"), PageKind.Detect));
        menu.Items.Add(lang);
        return menu;
    }

    void Show(PageKind k)
    {
        _page = k;
        _host.Content = k switch
        {
            PageKind.Quick => BuildPage(L.T("menu.quick"), L.T("quick.desc"), Catalog.QuickSet(), preselect: true, quick: true),
            PageKind.Image => BuildPage(L.T("menu.t2i"), L.T("t2i.desc"), Catalog.ByType("image"), false, false),
            PageKind.Text => BuildPage(L.T("menu.text"), L.T("text.desc"), Catalog.ByType("text"), false, false),
            PageKind.Custom => BuildPage(L.T("menu.custom"), L.T("custom.desc"), Catalog.All(), false, false, allowPath: true),
            PageKind.Models => BuildModels(),
            PageKind.Optimize => BuildOptimize(),
            _ => BuildDetect(),
        };
    }

    // ---------- shared bits ----------
    static TextBlock Title_(string s) => new() { Text = s, FontSize = 22, FontWeight = FontWeight.SemiBold };
    static TextBlock Desc(string s) => new() { Text = s, TextWrapping = TextWrapping.Wrap, Opacity = .75 };
    static TextBox LogBox() => new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 160, FontFamily = new FontFamily("Consolas,Menlo,monospace") };

    static void Append(TextBox box, string line) =>
        Dispatcher.UIThread.Post(() => { box.Text += line + Environment.NewLine; box.CaretIndex = box.Text.Length; });

    // ---------- build pages ----------
    Control BuildPage(string title, string desc, List<McpServerDef> servers, bool preselect, bool quick, bool allowPath = false)
    {
        var checks = new List<(CheckBox Box, McpServerDef Def)>();
        var list = new StackPanel { Spacing = 6 };
        foreach (var s in servers)
        {
            var cb = new CheckBox
            {
                IsChecked = preselect || (s.Recommended && s.Verified),
                IsEnabled = !quick,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = $"{s.Name}  ·  {s.Id}  ·  {string.Join("/", s.Methods.Select(m => m.Kind))}", FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = s.Desc, Opacity = .75, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = s.Verified ? L.T("tag.verified") : L.T("tag.unverified"), FontSize = 11, Foreground = s.Verified ? Brushes.SeaGreen : Brushes.DarkOrange },
                    },
                },
            };
            if (!quick && !s.Verified) cb.IsChecked = false;
            checks.Add((cb, s));
            list.Children.Add(cb);
        }
        if (servers.Count == 0) list.Children.Add(Desc(L.T("log.nothing")));

        var client = new ComboBox
        {
            ItemsSource = new[] { L.T("client.desktop"), L.T("client.cursor"), L.T("client.project") }.Concat(allowPath ? new[] { L.T("client.custom") } : Array.Empty<string>()).ToList(),
            SelectedIndex = 0, MinWidth = 220,
        };
        var methods = new List<string> { L.T("method.auto"), "npx", "uvx", "pip", "docker" };
        var method = new ComboBox { ItemsSource = methods, SelectedIndex = 0, MinWidth = 120 };
        var path = new TextBox { PlaceholderText = L.T("lbl.path"), IsVisible = allowPath, MinWidth = 320 };
        var dry = new CheckBox { Content = L.T("lbl.dryrun"), IsChecked = false };
        var log = LogBox();
        var btn = new Button { Content = L.T("btn.build"), HorizontalAlignment = HorizontalAlignment.Left };

        btn.Click += async (_, _) =>
        {
            var ids = checks.Where(c => c.Box.IsChecked == true).Select(c => c.Def.Id).ToList();
            var target = client.SelectedIndex switch { 1 => ClientTarget.Cursor, 2 => ClientTarget.Project, 3 => ClientTarget.Custom, _ => ClientTarget.Desktop };
            if (target == ClientTarget.Custom && string.IsNullOrWhiteSpace(path.Text)) { Append(log, L.T("lbl.path") + "?"); return; }
            var req = new BuildRequest
            {
                Ids = ids, Client = target, CustomPath = path.Text?.Trim(),
                Method = method.SelectedIndex <= 0 ? null : methods[method.SelectedIndex],
                DryRun = dry.IsChecked == true,
            };
            btn.IsEnabled = false; log.Text = L.T("log.running") + Environment.NewLine;
            try
            {
                var env = _env ?? await Detector.DetectAsync();
                await Task.Run(() => BuildService.RunAsync(req, env, line => Append(log, line)));
            }
            catch (Exception ex) { Append(log, ex.Message); }
            finally { btn.IsEnabled = true; }
        };

        var options = new WrapPanel
        {
            Children =
            {
                Labeled(L.T("lbl.client"), client), Labeled(L.T("lbl.method"), method), dry,
            },
        };
        foreach (var c in options.Children) c.Margin = new Thickness(0, 0, 16, 6);

        var body = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        body.Children.Add(Title_(title));
        body.Children.Add(Desc(desc));
        body.Children.Add(EnvSummary());
        body.Children.Add(new TextBlock { Text = L.T("lbl.servers"), FontWeight = FontWeight.SemiBold });
        body.Children.Add(new Border { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10), Child = list });
        body.Children.Add(options);
        body.Children.Add(path);
        body.Children.Add(btn);
        body.Children.Add(new TextBlock { Text = L.T("lbl.log"), FontWeight = FontWeight.SemiBold });
        body.Children.Add(log);
        return new ScrollViewer { Content = body };
    }

    static Control Labeled(string label, Control c) =>
        new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }, c } };

    Control EnvSummary()
    {
        if (_env == null) return Desc(L.T("log.running"));
        string Mark(string t) => _env.Tools.GetValueOrDefault(t) != null ? "✓" : "✗";
        var s = $"ollama {Mark("ollama")}{(_env.OllamaRunning ? " (" + L.T("env.running") + ")" : "")}   mtplx {Mark("mtplx")}   oMLX {Mark("omlx")}   |   node {Mark("node")}  uvx {Mark("uvx")}  python {Mark("python")}  docker {Mark("docker")}";
        return new Border
        {
            Background = new SolidColorBrush(Colors.Gray, .12), CornerRadius = new CornerRadius(6), Padding = new Thickness(10),
            Child = new TextBlock { Text = s, FontFamily = new FontFamily("Consolas,Menlo,monospace"), TextWrapping = TextWrapping.Wrap },
        };
    }

    Control BuildModels()
    {
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        body.Children.Add(Title_(L.T("menu.models")));
        body.Children.Add(Desc(L.T("models.desc")));
        body.Children.Add(EnvSummary());
        var log = LogBox();

        if (_env == null) { body.Children.Add(Desc(L.T("log.running"))); return new ScrollViewer { Content = body }; }
        var env = _env;

        var (gb, basis) = ModelAdvisor.Budget(env);
        var (eff, isAuto) = ModelAdvisor.Effective(env);
        var rec = ModelAdvisor.Recommend(env).Tag;
        body.Children.Add(Desc($"{L.T("env.gpu")}: {(env.GpuName == null ? L.T("env.none") : $"{env.GpuName} ({env.VramGb} GB)")}  ·  {L.T("models.budget", gb, L.T("models.basis." + basis))}"));
        body.Children.Add(new TextBlock
        {
            Text = L.T("models.effective", eff, isAuto ? L.T("models.auto") : L.T("models.manual")),
            FontWeight = FontWeight.SemiBold,
        });

        var listBox = new ListBox { MaxHeight = 330 };
        foreach (var m in ModelAdvisor.Models)
        {
            var fits = ModelAdvisor.Fits(m, env);
            var flags = new List<string>();
            if (ModelAdvisor.IsInstalled(m.Tag, env)) flags.Add(L.T("models.installed"));
            if (m.Tag == rec) flags.Add(L.T("models.recommended"));
            if (m.Tag == eff) flags.Add("★");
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
                        new TextBlock { Text = fits ? L.T("models.fit") : L.T("models.nofit"), Width = 80, Foreground = fits ? Brushes.SeaGreen : Brushes.IndianRed },
                        new TextBlock { Text = string.Join(" · ", flags), Opacity = .75 },
                    },
                },
            });
        }
        body.Children.Add(listBox);
        body.Children.Add(Desc(L.T("models.note")));

        ModelInfo? Selected() => (listBox.SelectedItem as ListBoxItem)?.Tag as ModelInfo;

        var set = new Button { Content = L.T("btn.setdefault") };
        set.Click += (_, _) =>
        {
            if (Selected() is not { } m) { Append(log, L.T("models.pick")); return; }
            ModelSettings.Save(m.Tag);
            Append(log, L.T("models.set", m.Tag));
            if (!ModelAdvisor.Fits(m, env)) Append(log, L.T("models.toobig", m.Tag));
            Show(PageKind.Models);
        };
        var auto = new Button { Content = L.T("btn.autopick") };
        auto.Click += (_, _) => { ModelSettings.Save(null); Show(PageKind.Models); };
        var pull = new Button { Content = L.T("btn.pull"), IsEnabled = env.Tools["ollama"] != null };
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

        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { set, auto, pull } });
        body.Children.Add(log);
        return new ScrollViewer { Content = body };
    }

    Control BuildOptimize()
    {
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        body.Children.Add(Title_(L.T("menu.optimize")));
        body.Children.Add(EnvSummary());
        var log = LogBox();
        var recs = _env == null ? new List<Tuning>() : Optimizer.Recommend(_env);
        body.Children.Add(new TextBlock { Text = L.T("opt.title"), FontWeight = FontWeight.SemiBold });
        if (recs.Count == 0) body.Children.Add(Desc(L.T("opt.none")));
        foreach (var t in recs)
            body.Children.Add(new StackPanel { Children = { new TextBlock { Text = $"{t.Key} = {t.Value}", FontWeight = FontWeight.SemiBold }, Desc(t.Reason) } });
        if (_env is { IsAppleSilicon: false }) body.Children.Add(Desc(L.T("env.mlx.na")));

        var btn = new Button { Content = L.T("btn.apply"), IsEnabled = recs.Count > 0, HorizontalAlignment = HorizontalAlignment.Left };
        btn.Click += (_, _) => { log.Text = ""; foreach (var m in Optimizer.Apply(recs)) Append(log, m); };
        body.Children.Add(btn);
        body.Children.Add(log);
        return new ScrollViewer { Content = body };
    }

    Control BuildDetect()
    {
        var box = LogBox(); box.MinHeight = 320;
        box.Text = _env == null ? L.T("log.running") : Detector.Describe(_env);
        var btn = new Button { Content = L.T("btn.refresh"), HorizontalAlignment = HorizontalAlignment.Left };
        btn.Click += async (_, _) => await RefreshEnvAsync();
        return new ScrollViewer
        {
            Content = new StackPanel { Spacing = 10, Margin = new Thickness(20), Children = { Title_(L.T("menu.detect")), btn, box } },
        };
    }
}
