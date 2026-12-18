using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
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

        var cards = new List<Control>();
        var boxes = new List<CheckBox>();
        foreach (var group in Installers.Ordered(Installers.All).GroupBy(c => c.Group))
        {
            var rows = new StackPanel { Spacing = 8 };
            foreach (var c in group)
            {
                var installed = c.Installed;
                var box = new CheckBox { Content = c.Name, Width = 220, IsEnabled = !installed && c.Command != null };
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
                var page = new Button { Content = L.T("inst.page") }; page.Classes.Add("chip");
                page.Click += (_, _) => Scripts.OpenPage(c.Url);
                line.Children.Add(page);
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
            preview.Text = Installers.Script(Installers.Ordered(picked));
            review.IsVisible = true;
            status.Text = "";
        };
        confirm.Click += async (_, _) =>
        {
            review.IsVisible = false;
            try
            {
                if (Scripts.OpenWindow("install", preview.Text ?? "")) { status.Text = L.T("inst.started"); return; }
                if (TopLevel.GetTopLevel(this)?.Clipboard is { } clip) await clip.SetTextAsync(preview.Text ?? "");
                status.Text = L.T("hub.copied");
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };
        var recheck = new Button { Content = L.T("inst.recheck") }; recheck.Classes.Add("ghost");
        recheck.Click += (_, _) => Show(PageKind.Install, false);

        var all = new Button { Content = L.T("inst.all") }; all.Classes.Add("ghost");
        all.Click += (_, _) => { foreach (var b in boxes.Where(b => b.IsEnabled)) b.IsChecked = true; };

        cards.Add(Card(L.T("sec.actions"), "help.install",
            new WrapPanel { Children = { all, new Panel { Width = 10 }, install, new Panel { Width = 10 }, recheck } }, review, status));
        return Page(L.T("menu.install"), L.T("inst.desc"), null, cards.ToArray());
    }
}
