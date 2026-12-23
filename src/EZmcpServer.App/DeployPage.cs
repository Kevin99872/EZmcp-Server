using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using EZmcpServer.Core;

namespace EZmcpServer.App;

/// <summary>Builds the client package and server script.</summary>
public partial class MainWindow
{
    Control BuildDeploy()
    {
        var advanced = Settings.Advanced;
        var users = new ComboBox { ItemsSource = Simple.UserChoices.Select(n => L.T("mode.people", n)).ToList(), MinWidth = 120 };
        users.SelectedIndex = Math.Max(Array.IndexOf(Simple.UserChoices, Settings.Users), 0);
        var expose = new ComboBox { ItemsSource = new[] { L.T("deploy.local"), L.T("deploy.lan"), L.T("deploy.public") }, SelectedIndex = 0, MinWidth = 260 };
        var url = new TextBox { Width = 420, PlaceholderText = L.T("deploy.urlhint") };
        var port = new TextBox { Text = Deploy.DefaultPort.ToString(), Width = 120 };
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Orange, IsVisible = false };
        var accept = new CheckBox { Content = L.T("deploy.accept"), IsVisible = false };
        var agents = Agents.All.Select(a => new CheckBox { Content = a.Name, IsChecked = true, Tag = a }).ToList();
        var servers = Catalog.All().Select(s => new CheckBox { Content = $"{s.Name}  ({s.Id})", IsChecked = s.Verified && s.Recommended, Tag = s }).ToList();
        var status = Muted("");
        status.TextWrapping = TextWrapping.Wrap;
        var build = new Button { Content = L.T("deploy.build") }; build.Classes.Add("primary");
        var open = new Button { Content = L.T("deploy.open") }; open.Classes.Add("ghost");

        var urlRow = Row(L.T("deploy.url"), null, url);
        urlRow.IsVisible = false;
        void Update()
        {
            var x = (Exposure)Math.Max(expose.SelectedIndex, 0);
            warning.IsVisible = x != Exposure.Local;
            warning.Text = x == Exposure.Local ? "" : L.T(x == Exposure.Lan ? "deploy.warnlan" : "deploy.warnpublic");
            urlRow.IsVisible = advanced && x == Exposure.Public;
            accept.IsVisible = x == Exposure.Public;
            build.IsEnabled = x != Exposure.Public || accept.IsChecked == true;
        }
        expose.SelectionChanged += (_, _) => { accept.IsChecked = false; status.Text = ""; Update(); };
        accept.IsCheckedChanged += (_, _) => Update();

        build.Click += async (_, _) =>
        {
            if (_env == null) { status.Text = L.T("log.running"); return; }
            build.IsEnabled = false;
            try
            {
                int? count = advanced ? null : Simple.UserChoices[Math.Max(users.SelectedIndex, 0)];
                var request = advanced
                    ? new DeployRequest((Exposure)Math.Max(expose.SelectedIndex, 0), null, int.TryParse(port.Text, out var n) ? n : 0, url.Text,
                        agents.Where(c => c.IsChecked == true).Select(c => (Agent)c.Tag!).ToList(),
                        servers.Where(c => c.IsChecked == true).Select(c => (McpServerDef)c.Tag!).ToList())
                    : new DeployRequest((Exposure)Math.Max(expose.SelectedIndex, 0), count);
                var (result, note) = await Workflow.DeployAsync(request, _env);
                status.Text = (note == null ? "" : note + "\n\n") + L.T("deploy.done", result.ClientZip, result.ServerScript, result.ClientUrl) + "\n\n" + L.T("deploy.keynote", Deploy.KeyFile);
            }
            catch (Exception ex) { status.Text = ex.Message; }
            Update();
        };
        open.Click += (_, _) =>
        {
            Directory.CreateDirectory(Deploy.Folder);
            Process.Start(new ProcessStartInfo(Deploy.Folder) { UseShellExecute = true });
        };

        var toolList = new StackPanel { Spacing = 4 };
        foreach (var c in agents) toolList.Children.Add(c);
        var serverList = new StackPanel { Spacing = 4 };
        foreach (var c in servers) serverList.Children.Add(c);

        // simple / advanced switch
        var mode = new WrapPanel();
        foreach (var (label, isAdvanced) in new[] { (L.T("mode.simple"), false), (L.T("mode.advanced"), true) })
            mode.Children.Add(Chip(label, advanced == isAdvanced, () => { Settings.Advanced = isAdvanced; Settings.Save(); Show(PageKind.Deploy, false); }));
        var modeCard = Card(L.T("mode.title"), null, mode, Muted(L.T(advanced ? "mode.advanced.desc" : "mode.simple.desc")));
        var buttons = new WrapPanel { Children = { build, new Panel { Width = 10 }, open } };
        if (advanced)
        {
            var edit = new Button { Content = L.T("mode.toparams") }; edit.Classes.Add("ghost");
            edit.Click += (_, _) => Show(PageKind.Params);
            buttons.Children.Add(new Panel { Width = 10 }); buttons.Children.Add(edit);
        }

        if (!advanced)
            return Page(L.T("menu.deploy"), L.T("deploy.desc"), null, modeCard,
                Card(L.T("deploy.options"), "help.deploy",
                    Row(L.T("mode.users"), null, users), Row(L.T("deploy.expose"), null, expose), warning, accept),
                Card(L.T("menu.deploy"), null, buttons, status));

        return Page(L.T("menu.deploy"), L.T("deploy.desc"), null, modeCard,
            Card(L.T("deploy.options"), "help.deploy",
                Row(L.T("deploy.expose"), null, expose), urlRow, Row(L.T("deploy.port"), null, port),
                Row(L.T("lbl.framework"), "help.framework", FrameworkBox(() => status.Text = "")),
                warning, accept),
            Card(L.T("agent.tool"), null, toolList),
            Card(L.T("sec.servers"), "help.servers", serverList),
            Card(L.T("menu.deploy"), null, buttons, status));
    }
}
