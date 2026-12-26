using Avalonia;
using EZmcpServer.Core;

namespace EZmcpServer.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Finder starts apps with a bare PATH, which would hide tools from Homebrew and the like
        if (OperatingSystem.IsMacOS())
            Environment.SetEnvironmentVariable("PATH", string.Join(':', new[] { Environment.GetEnvironmentVariable("PATH"), "/opt/homebrew/bin", "/usr/local/bin",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local/bin") }.Where(p => !string.IsNullOrEmpty(p))));
        Settings.Load();
        var i = Array.IndexOf(args, "--page");
        if (i >= 0 && i + 1 < args.Length && Enum.TryParse<PageKind>(args[i + 1], true, out var pk)) MainWindow.InitialPage = pk;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
