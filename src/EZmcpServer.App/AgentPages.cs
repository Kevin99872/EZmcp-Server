using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

/// <summary>Agent configuration and the live resource monitor.</summary>
public partial class MainWindow
{
    Control BuildAgents()
    {
        var fw = Frameworks.Current;
        var ep = Agents.DefaultEndpoint(fw, _env);
        var found = Agents.All.Where(Agents.Detected).ToList();
        var agent = new ComboBox { ItemsSource = Agents.All.Select(a => $"{a.Name}  ({L.T(found.Contains(a) ? "agent.found" : "agent.missing")})").ToList(), SelectedIndex = 0, MinWidth = 220 };
        var url = new TextBox { Text = ep.BaseUrl, Width = 320 };
        var model = new TextBox { Text = ep.Model, Width = 420, PlaceholderText = L.T("models.pick") };
        var context = new TextBox { Text = ep.Context?.ToString(), Width = 160, PlaceholderText = L.T("params.default") };
        var servers = new StackPanel { Spacing = 4 };
        var checks = Catalog.All().Select(s => new CheckBox { Content = $"{s.Name}  ({s.Id}){(s.Verified ? "" : "  " + L.T("tag.unverified"))}", IsChecked = s.Verified && s.Recommended, Tag = s }).ToList();
        foreach (var c in checks) servers.Children.Add(c);

        var preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, MaxHeight = 360, FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace") };
        var status = Muted("");
        status.TextWrapping = TextWrapping.Wrap;
        var write = new Button { Content = L.T("agent.write") }; write.Classes.Add("primary");
        AgentPlan? plan = null;
        Agent Chosen() => Agents.All[Math.Max(agent.SelectedIndex, 0)];
        Endpoint Target() => new(url.Text?.Trim() ?? "", model.Text?.Trim() ?? "", int.TryParse(context.Text, out var n) && n > 0 ? n : null);
        List<McpServerDef> Servers() => checks.Where(c => c.IsChecked == true).Select(c => (McpServerDef)c.Tag!).ToList();
        void Invalidate() { plan = null; preview.Text = ""; status.Text = ""; }

        agent.SelectionChanged += (_, _) => { servers.IsEnabled = Chosen().SupportsMcp; Invalidate(); };
        foreach (var box in new[] { url, model, context }) box.TextChanged += (_, _) => Invalidate();
        foreach (var c in checks) c.IsCheckedChanged += (_, _) => Invalidate();

        var show = new Button { Content = L.T("agent.preview") }; show.Classes.Add("ghost");
        void Preview()
        {
            Invalidate();
            if (_env == null) { status.Text = L.T("log.running"); return; }
            try
            {
                plan = Agents.Plan(Chosen(), Target(), Servers(), _env);
                preview.Text = plan.Changes;
                status.Text = plan.Summary + "\n" + AgentPlan.NotesOf(new[] { plan });
            }
            catch (Exception ex) { status.Text = ex.Message; }
        }
        show.Click += (_, _) => Preview();
        write.Click += (_, _) =>
        {
            Preview();      // plan from what is on screen now
            if (plan == null) return;
            try
            {
                status.Text = Workflow.ApplyAgent(plan, _env) + "\n" + AgentPlan.NotesOf(new[] { plan });
                plan = null;
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };

        // every detected tool at once, with the address, model and servers chosen on this page
        var auto = new Button { Content = L.T("agent.auto"), IsEnabled = found.Count > 0 }; auto.Classes.Add("primary");
        auto.Click += (_, _) =>
        {
            Invalidate();
            if (_env == null) { status.Text = L.T("log.running"); return; }
            if (!Agents.Valid(Target())) { status.Text = L.T("agent.badendpoint"); return; }
            var changes = new List<string>();
            var results = new List<string>();
            var plans = Workflow.PlanDetected(Target(), Servers(), _env);
            foreach (var (a, p, reason) in plans)
            {
                if (p == null) { results.Add(L.T("agent.skipped", a.Name, reason!)); continue; }
                try
                {
                    results.Add($"{a.Name}\n{Workflow.ApplyAgent(p, _env)}");
                    changes.Add($"== {a.Name}\n{p.Changes}");
                }
                catch (Exception ex) { results.Add(L.T("agent.failed", a.Name, ex.Message)); }
            }
            results.Add(AgentPlan.NotesOf(plans.Select(x => x.Plan).OfType<AgentPlan>()));
            preview.Text = string.Join("\n", changes);
            status.Text = string.Join("\n\n", results);
        };
        var detected = Muted(found.Count == 0 ? L.T("agent.none") : L.T("agent.found") + ": " + string.Join(", ", found.Select(a => a.Name)));
        detected.TextWrapping = TextWrapping.Wrap;

        var install = new Button { Content = L.T("agent.install") }; install.Classes.Add("ghost");
        install.Click += (_, _) => Show(PageKind.Install);

        var top = Card(L.T("agent.target"), "help.agents",
            Row(L.T("agent.tool"), null, agent),
            Row(L.T("lbl.framework"), "help.framework", FrameworkBox(() => Dispatcher.UIThread.Post(() => Show(PageKind.Agents, false)))),
            Row(L.T("agent.url"), null, url), Row(L.T("lbl.model"), null, model), Row(L.T("agent.context"), "help.context", context),
            install);
        return Page(L.T("menu.agents"), L.T("agent.desc"), null, top,
            Card(L.T("sec.servers"), "help.servers", servers),
            Card(L.T("agent.file"), null, new WrapPanel { Children = { auto, new Panel { Width = 10 }, show, new Panel { Width = 10 }, write } }, detected, preview, status));
    }

    Control BuildMonitor()
    {
        var body = new StackPanel { Spacing = 16 };
        var monitor = new ResourceMonitor();
        var busy = false;

        static Control Bar(string label, double value, double max, string text) => new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = $"{label}    {text}" },
                new ProgressBar { Minimum = 0, Maximum = max <= 0 ? 1 : max, Value = value, Height = 8, MinWidth = 200 },
            },
        };

        async void Tick()
        {
            if (busy) return;
            busy = true;
            try
            {
                var s = await monitor.SampleAsync();
                body.Children.Clear();
                var system = new List<Control>
                {
                    Bar("CPU", s.CpuPct ?? 0, 100, s.CpuPct == null ? "..." : $"{s.CpuPct}%"),
                    Bar(L.T("env.ram"), s.RamUsedGb, s.RamTotalGb, $"{s.RamUsedGb} / {s.RamTotalGb} GB"),
                };
                body.Children.Add(Card(L.T("mon.system"), null, system.ToArray()));
                var gpus = s.Gpus.SelectMany(g => new[]
                {
                    Bar($"{g.Index}: {g.Name}", g.UsePct, 100, $"{g.UsePct}%" + (g.TempC is { } t ? $"   {t} °C" : "") + (g.PowerW is { } w ? $"   {w:0} W" : "")),
                    Bar("VRAM", g.MemUsedGb, g.MemTotalGb, $"{g.MemUsedGb} / {g.MemTotalGb} GB"),
                }).ToList();
                if (gpus.Count == 0) gpus.Add(Muted(L.T("mon.nogpu")));
                body.Children.Add(Card(L.T("env.gpu"), "help.monitor", gpus.ToArray()));
                var rows = s.Loaded.Select(m => (Control)new TextBlock { Text = "ollama: " + m })
                    .Concat(s.Processes.Select(p => (Control)new TextBlock { Text = $"{p.Name}  (PID {p.Pid})   {p.MemGb} GB" })).ToArray();
                body.Children.Add(Card(L.T("mon.running"), null, rows.Length > 0 ? rows : new Control[] { Muted(L.T("mon.none")) }));
            }
            catch (Exception ex) { body.Children.Clear(); body.Children.Add(Muted(ex.Message)); }
            finally { busy = false; }
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => Tick();
        body.AttachedToVisualTree += (_, _) => { timer.Start(); Tick(); };
        body.DetachedFromVisualTree += (_, _) => timer.Stop();
        body.Children.Add(Muted(L.T("log.running")));
        return Page(L.T("menu.monitor"), L.T("mon.desc"), null, body);
    }
}
