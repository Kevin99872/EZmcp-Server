using System.Runtime.InteropServices;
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
        if (OperatingSystem.IsLinux()) LoadOwnHarfBuzz();
        Settings.Load();
        var i = Array.IndexOf(args, "--page");
        if (i >= 0 && i + 1 < args.Length && Enum.TryParse<PageKind>(args[i + 1], true, out var pk)) MainWindow.InitialPage = pk;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // FreeType 2.14 (Ubuntu 26.04) loads the system's HarfBuzz while fonts are scanned, and its functions then replace
    // the ones in our own copy, which crashes. Binding our copy completely before that keeps the two apart.
    private static void LoadOwnHarfBuzz()
    {
        const int now = 2; // RTLD_NOW
        try
        {
            foreach (var dir in new[] { "", $"runtimes/{RuntimeInformation.RuntimeIdentifier}/native" })
            {
                var file = Path.Combine(AppContext.BaseDirectory, dir, "libHarfBuzzSharp.so");
                if (File.Exists(file) && DlOpen(file, now) != 0) return;
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } // not glibc: start as before
    }

    [DllImport("libc.so.6", EntryPoint = "dlopen")]
    private static extern nint DlOpen([MarshalAs(UnmanagedType.LPUTF8Str)] string file, int flags);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
