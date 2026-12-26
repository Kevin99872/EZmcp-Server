using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EZmcpServer.Core;

namespace EZmcpServer.App;

/// <summary>Settings > Components: the user picks what to install, sees the exact commands, then confirms.</summary>
public partial class MainWindow
{
    Control BuildInstall()
    {
        var picked = new List<Component>();
        var preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, MaxHeight = 320, FontFamily = new FontFamily("Cascadia Mono,Consolas,Menlo,monospace") };
        var status = Muted("");
        var confirm = new Button { Content = L.T("inst.confirm") }; confirm.Classes.Add("primary");
        var review = new StackPanel { Spacing = 8, IsVisible = false, Children = { Muted(L.T("inst.review")), preview, confirm } };
        var install = new Button { Content = L.T("inst.selected"), IsEnabled = false }; install.Classes.Add("primary");

        var log = LogBox(); log.IsVisible = false;
        var progress = new ProgressBar { Height = 6, Maximum = 100, IsVisible = false };
        // what needs answers in a terminal (WSL, vendor scripts) comes after everything that runs right here
        (List<Component> Here, List<Component> Terminal) Split()
        {
            var all = Installers.Ordered(picked);
            return (all.Where(SetupFiles.Can).ToList(), all.Where(c => !SetupFiles.Can(c)).ToList());
        }

        var cards = new List<Control>();
        var boxes = new List<CheckBox>();
        foreach (var group in Installers.Ordered(Installers.All).GroupBy(c => c.Group))
        {
            var rows = new StackPanel { Spacing = 8 };
            foreach (var c in group)
            {
                var installed = c.Installed;
                var box = new CheckBox { Content = c.Name, Width = 220, IsEnabled = !installed && !c.Unsupported && (c.Command != null || SetupFiles.Can(c)) };
                box.IsCheckedChanged += (_, _) =>
                {
                    if (box.IsChecked == true) picked.Add(c); else picked.Remove(c);
                    install.IsEnabled = picked.Count > 0;
                    review.IsVisible = false;           // the selection changed: review again
                };
                var state = new TextBlock
                {
                    Text = c.Status, Width = 150, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = installed ? Brushes.MediumSeaGreen : c.Unsupported ? Brushes.Gray : Brushes.Orange,
                };
                var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { box, state } };
                boxes.Add(box);
                rows.Children.Add(line);
                if (!installed && !c.Unsupported && c.Guide.Length > 0)
                {
                    var guide = Muted(c.Guide);
                    guide.Margin = new Avalonia.Thickness(32, -4, 0, 4);
                    guide.TextWrapping = TextWrapping.Wrap;
                    rows.Children.Add(guide);
                }
            }
            cards.Add(Card(Installers.GroupName(group.Key), "help.install", rows));
        }

        install.Click += (_, _) =>
        {
            var (here, terminal) = Split();
            preview.Text = string.Join(Environment.NewLine, here.Select(c => $"{c.Name}: {SetupFiles.Describe(c)}"))
                + (terminal.Count == 0 ? "" : $"{Environment.NewLine}{Environment.NewLine}{L.T("inst.terminal")}{Environment.NewLine}{Installers.Script(terminal)}");
            review.IsVisible = true;
            status.Text = "";
        };
        confirm.Click += async (_, _) =>
        {
            var (here, terminal) = Split();
            (review.IsVisible, install.IsEnabled, log.IsVisible, progress.IsVisible) = (false, false, true, true);
            foreach (var b in boxes) b.IsEnabled = false;       // the list must not change while it is being worked through
            var failed = new List<string>();
            foreach (var c in here)
            {
                try
                {
                    if (await Task.Run(() => SetupFiles.InstallAsync(c, line => Append(log, line), (text, percent) => Dispatcher.UIThread.Post(() =>
                        (status.Text, progress.IsIndeterminate, progress.Value) = (text, percent == null, percent ?? 0))))) continue;
                }
                catch (Exception ex) { Append(log, $"{c.Name}: {ex.Message}"); }
                failed.Add(c.Name);
            }
            progress.IsVisible = false;
            var result = failed.Count == 0 ? "" : L.T("setup.notinstalled", string.Join(", ", failed));
            try
            {
                if (terminal.Count > 0)
                {
                    var script = Installers.Script(terminal);
                    if (Scripts.OpenWindow("install", script)) result += "\n" + L.T("inst.started");
                    else if (TopLevel.GetTopLevel(this)?.Clipboard is { } clip) { await clip.SetTextAsync(script); result += "\n" + L.T("hub.copied"); }
                }
            }
            catch (Exception ex) { result += "\n" + ex.Message; }
            // Progress posts are queued, so the final word is queued behind them
            Dispatcher.UIThread.Post(() => status.Text = result.Trim() is { Length: > 0 } text ? text : L.T("setup.installed", string.Join(", ", here.Select(c => c.Name))));
        };
        var recheck = new Button { Content = L.T("inst.recheck") }; recheck.Classes.Add("ghost");
        recheck.Click += (_, _) => Show(PageKind.Install, false);

        var all = new Button { Content = L.T("inst.all") }; all.Classes.Add("ghost");
        all.Click += (_, _) => { foreach (var b in boxes.Where(b => b.IsEnabled)) b.IsChecked = true; };

        cards.Add(Card(L.T("sec.actions"), "help.install",
            new WrapPanel { Children = { all, new Panel { Width = 10 }, install, new Panel { Width = 10 }, recheck } }, review, status, progress, log));
        return Page(L.T("menu.install"), L.T("inst.desc"), null, cards.ToArray());
    }
}
