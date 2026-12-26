using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

/// <summary>Auto setup: opens by itself the first time something is missing. One click agrees to the listed steps, the rest runs here.</summary>
public partial class MainWindow
{
    // the run belongs to the window, not the page: it goes on while the user looks at other pages
    AutoSetup? _setup;
    CancellationTokenSource? _setupStop;
    readonly StringBuilder _setupLog = new();
    Action? _setupChanged;
    bool SetupRunning => _setupStop != null;

    /// <summary>First detection after opening: show the setup screen if it is needed, or bring the model server up.</summary>
    async Task FirstLookAsync(bool pageGiven)
    {
        _env = await Detector.DetectAsync();
        if (!Settings.SetupDone && !pageGiven)
        {
            if (!await AutoSetup.NeededAsync(_env)) { Settings.SetupDone = true; Settings.Save(); }
            if (_page == PageKind.Setup) Show(Settings.SetupDone ? PageKind.Quick : PageKind.Setup, animate: false);
            else Show(_page, animate: false);
            return;
        }
        Show(_page, animate: false);
        if (!Settings.AutoStart || !ModelServer.CanStart(Frameworks.Current) || await ModelServer.RespondsAsync(Frameworks.Current)) return;
        var card = _env.Gpu;
        await Task.Run(() => ModelServer.StartAsync(Frameworks.Current, card));
        _env = await Detector.DetectAsync();
        // pages with input fields are left alone, so nothing the user is typing gets lost
        if (_page is PageKind.Quick or PageKind.Setup) Show(_page, animate: false);
    }

    Control BuildSetup()
    {
        var title = L.T(Settings.SetupDone ? "menu.setup" : "setup.welcome");
        _setupChanged = null;
        if (_setup != null) return Page(title, L.T("setup.desc"), null, SetupProgress(_setup));
        if (_env == null) return Page(title, L.T("setup.desc"), null, Card(L.T("sec.env"), null, Muted(L.T("setup.checkingpc")), new ProgressBar { IsIndeterminate = true, Height = 4 }));

        var env = _env;
        var defaults = AutoSetup.Defaults(env);
        var frameworks = AutoSetup.Choices();
        var framework = new ComboBox { ItemsSource = frameworks.Select(f => f.Name).ToList(), SelectedIndex = 0, MinWidth = 240 };
        var models = AutoSetup.Models(env);
        var best = AutoSetup.DefaultModel(env);
        string Size(string tag) => ModelAdvisor.IsInstalled(tag, env) ? L.T("models.installed")
            : ModelAdvisor.Models.FirstOrDefault(m => m.Tag == tag) is { } m ? $"~{m.SizeGb:0.#} GB" : "";
        var model = new ComboBox { ItemsSource = models.Select(t => $"{t}   {Size(t)}").ToList(), SelectedIndex = Math.Max(models.IndexOf(best), 0), MinWidth = 240 };
        var modelRow = Row(L.T("lbl.model"), null, model);
        var clients = new[] { (ClientTarget.Desktop, "client.desktop"), (ClientTarget.Cursor, "client.cursor") }
            .Select(c => new CheckBox { Content = L.T(c.Item2), IsChecked = defaults.Clients.Contains(c.Item1), Tag = c.Item1 }).ToList();
        var agents = new CheckBox { Content = L.T("setup.agentsbox"), IsChecked = defaults.ConfigureAgents, IsVisible = defaults.ConfigureAgents };
        var auto = new CheckBox { Content = L.T("setup.autostart"), IsChecked = defaults.AutoStart };
        var steps = new StackPanel { Spacing = 6 };
        var consent = Muted(L.T("setup.consent"));
        var start = new Button { Content = L.T("setup.start") }; start.Classes.Add("primary");

        SetupOptions Chosen()
        {
            var fw = frameworks[Math.Max(framework.SelectedIndex, 0)];
            return new(fw, fw.Id == "ollama" ? models[Math.Max(model.SelectedIndex, 0)] : ModelSettings.Load(),
                clients.Where(c => c.IsChecked == true).Select(c => (ClientTarget)c.Tag!).ToList(), agents.IsChecked == true, auto.IsChecked == true);
        }
        void Refresh()
        {
            var o = Chosen();
            modelRow.IsVisible = o.Framework.Id == "ollama";
            consent.IsVisible = AutoSetup.Plan(o, env).Install.Count > 0;
            steps.Children.Clear();
            foreach (var line in AutoSetup.Describe(o, env))
                steps.Children.Add(new TextBlock { Text = "·  " + line, TextWrapping = TextWrapping.Wrap });
        }
        framework.SelectionChanged += (_, _) => Refresh();
        model.SelectionChanged += (_, _) => Refresh();
        foreach (var c in clients.Append(agents)) c.IsCheckedChanged += (_, _) => Refresh();
        Refresh();

        start.Click += (_, _) => StartSetup(Chosen());
        var buttons = new WrapPanel { Children = { start } };
        if (!Settings.SetupDone)
        {
            var later = new Button { Content = L.T("setup.later"), Margin = new Thickness(10, 0, 0, 0) }; later.Classes.Add("ghost");
            later.Click += (_, _) => { Settings.SetupDone = true; Settings.Save(); Show(PageKind.Quick); };
            buttons.Children.Add(later);
        }

        var clientRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        foreach (var c in clients) clientRow.Children.Add(c);
        return Page(title, L.T("setup.desc"), null,
            Card(L.T("setup.will"), null, steps, consent, buttons),
            Card(L.T("setup.options"), null, Row(L.T("lbl.framework"), "help.framework", framework), modelRow, Row(L.T("setup.clients"), "help.client", clientRow), agents, auto),
            ServerCard(), EnvCard());
    }

    async void StartSetup(SetupOptions options)
    {
        if (SetupRunning) return;
        _setupLog.Clear();
        var stop = _setupStop = new CancellationTokenSource();
        void Changed() => Dispatcher.UIThread.Post(() => _setupChanged?.Invoke());
        var run = _setup = new AutoSetup(options, line => { lock (_setupLog) _setupLog.AppendLine(line); Changed(); }, Changed);
        Show(PageKind.Setup);
        try { await Task.Run(() => run.RunAsync(stop.Token)); }
        catch (Exception ex) { lock (_setupLog) _setupLog.AppendLine(ex.Message); }
        _setupStop = null;
        stop.Dispose();
        _env = await Detector.DetectAsync();
        if (_page is PageKind.Setup or PageKind.Quick) Show(_page, animate: false);
    }

    Control SetupProgress(AutoSetup run)
    {
        var rows = new StackPanel { Spacing = 10 };
        var update = new List<Action>();
        foreach (var s in run.Stages)
        {
            var mark = new TextBlock { Width = 24, FontWeight = FontWeight.Bold };
            var detail = Muted("");
            var bar = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch };
            var body = new StackPanel { Spacing = 3, Children = { new TextBlock { Text = s.Title, FontWeight = FontWeight.SemiBold }, detail, bar } };
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(body, 1);
            line.Children.Add(mark); line.Children.Add(body);
            rows.Children.Add(line);
            update.Add(() =>
            {
                (mark.Text, mark.Foreground) = s.State switch
                {
                    StageState.Done => ("\u2713", (IBrush)Brushes.MediumSeaGreen),
                    StageState.Failed => ("!", Brushes.Orange),
                    StageState.Skipped => ("-", Brushes.Gray),
                    StageState.Running => ("\u203A", Brushes.White),
                    _ => ("\u00B7", Brushes.Gray),
                };
                detail.Text = s.Detail;
                detail.IsVisible = s.Detail.Length > 0;
                bar.IsVisible = s.State == StageState.Running;
                bar.IsIndeterminate = s.Percent == null;
                bar.Value = s.Percent ?? 0;
            });
        }

        var log = LogBox();
        update.Add(() =>
        {
            string text;
            lock (_setupLog) text = _setupLog.ToString();
            if (log.Text == text) return;
            log.Text = text;
            log.CaretIndex = text.Length;
        });
        _setupChanged = () => { foreach (var u in update) u(); };
        _setupChanged();

        var buttons = new WrapPanel();
        void Add(string key, string style, Action click)
        {
            var b = new Button { Content = L.T(key), Margin = new Thickness(0, 0, 10, 0) }; b.Classes.Add(style);
            b.Click += (_, _) => click();
            buttons.Children.Add(b);
        }
        var items = new List<Control> { rows };
        if (SetupRunning) Add("setup.stop", "ghost", () => { _setupStop?.Cancel(); buttons.IsEnabled = false; });
        else
        {
            items.Add(new TextBlock { Text = L.T(run.Ok ? "setup.ok" : "setup.partly"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            if (!run.Ok) Add("setup.retry", "primary", () => StartSetup(run.Options));
            Add("setup.again", "ghost", () => { _setup = null; Show(PageKind.Setup); });
        }
        items.Add(buttons);
        return new StackPanel { Spacing = 16, Children = { Card(L.T("setup.progress"), null, items.ToArray()), Card(L.T("lbl.log"), "help.log", log) } };
    }

    /// <summary>Start / stop the model server without a terminal.</summary>
    Control ServerCard()
    {
        var fw = Frameworks.Current;
        var status = Muted("…");
        var start = new Button { Content = L.T("server.start"), IsEnabled = false }; start.Classes.Add("primary");
        var stop = new Button { Content = L.T("server.stop"), IsEnabled = false, Margin = new Thickness(10, 0, 0, 0) }; stop.Classes.Add("ghost");
        async Task Look(string? message = null)
        {
            var on = await ModelServer.RespondsAsync(fw);
            status.Text = message ?? (on ? L.T("server.already", fw.Name, Agents.DefaultEndpoint(fw).BaseUrl)
                : ModelServer.CanStart(fw) ? L.T("server.off", fw.Name) : L.T("server.cannot", fw.Name));
            start.IsEnabled = !on && ModelServer.CanStart(fw) && !SetupRunning;
            stop.IsEnabled = ModelServer.Started != null;
        }
        start.Click += async (_, _) =>
        {
            start.IsEnabled = false;
            var card = _env?.Gpu;
            string message;
            try { (_, message) = await Task.Run(() => ModelServer.StartAsync(fw, card, line => Dispatcher.UIThread.Post(() => status.Text = line))); }
            catch (Exception ex) { message = ex.Message; }
            await Look(message);
        };
        stop.Click += async (_, _) => { stop.IsEnabled = false; await Task.Run(ModelServer.Stop); await Look(L.T("server.stopped")); };
        var auto = new CheckBox { Content = L.T("setup.autostart"), IsChecked = Settings.AutoStart };
        auto.IsCheckedChanged += (_, _) => { Settings.AutoStart = auto.IsChecked == true; Settings.Save(); };
        _ = Look();
        var items = new List<Control> { status, new WrapPanel { Children = { start, stop } } };
        if (_page != PageKind.Setup) items.Add(auto);       // the setup page has this choice among its own options
        return Card(L.T("server.title"), null, items.ToArray());
    }
}
