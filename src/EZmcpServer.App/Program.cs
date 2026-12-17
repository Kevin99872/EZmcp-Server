using Avalonia;
using EZmcpServer.Core;

namespace EZmcpServer.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Settings.Load();
        var i = Array.IndexOf(args, "--page");
        if (i >= 0 && i + 1 < args.Length && Enum.TryParse<PageKind>(args[i + 1], true, out var pk)) MainWindow.InitialPage = pk;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
