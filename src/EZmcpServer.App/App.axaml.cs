using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using EZmcpServer.Core;

namespace EZmcpServer.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ApplyTheme(Themes.Current);
    }

    /// <summary>Swaps the two accent colours; every DynamicResource gradient follows.</summary>
    public static void ApplyTheme(ThemeDef t)
    {
        if (Current is not { } app) return;
        app.Resources["AccentA"] = Color.Parse(t.A);
        app.Resources["AccentB"] = Color.Parse(t.B);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            d.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
