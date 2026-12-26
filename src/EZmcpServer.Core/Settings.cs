using System.Text.Json;

namespace EZmcpServer.Core;

/// <summary>A colour theme shared by the GUI (gradients) and the CLI/TUI (truecolor text).</summary>
public record ThemeDef(string Id, string NameZh, string NameEn, string A, string B)
{
    public string Name => L.Pick(NameZh, NameEn);
}

public static class Themes
{
    public static readonly List<ThemeDef> All = new()
    {
        new("ocean",   "海洋", "Ocean",   "#38BDF8", "#6366F1"),
        new("violet",  "紫霞", "Violet",  "#A78BFA", "#EC4899"),
        new("emerald", "翡翠", "Emerald", "#34D399", "#0EA5E9"),
        new("sunset",  "夕陽", "Sunset",  "#FB923C", "#F43F5E"),
    };

    public static ThemeDef Current => All.FirstOrDefault(t => t.Id == Settings.Theme) ?? All[0];

    public static ThemeDef? Find(string? id) => All.FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Linear interpolation between the theme's two colours, t in [0,1].</summary>
    public static (byte R, byte G, byte B) Lerp(ThemeDef th, double t)
    {
        static (int R, int G, int B) P(string h) => (Convert.ToInt32(h[1..3], 16), Convert.ToInt32(h[3..5], 16), Convert.ToInt32(h[5..7], 16));
        var (a, b) = (P(th.A), P(th.B));
        t = Math.Clamp(t, 0, 1);
        return ((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }
}

public static class Settings
{
    /// <summary>EZMCP_HOME moves this program's own files, e.g. to try things out without touching the real settings.</summary>
    public static string Dir => Environment.GetEnvironmentVariable("EZMCP_HOME") is { Length: > 0 } set ? Path.GetFullPath(set)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ezmcp");
    static string File_ => Path.Combine(Dir, "settings.json");

    /// <summary>The language the user chose and saved; a one-off --lang never lands here.</summary>
    public static Lang? SavedLang { get; set; }
    public static string Theme { get; set; } = "ocean";
    /// <summary>GUI animations (flowing gradient, page transitions).</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>false = simple mode (people + public access), true = every option.</summary>
    public static bool Advanced { get; set; }
    public static int Users { get; set; } = 1;
    /// <summary>The setup screen was finished or put off, so it no longer opens by itself.</summary>
    public static bool SetupDone { get; set; }
    /// <summary>Start the model server when the desktop app opens. Off until the user agrees to it on the setup screen.</summary>
    public static bool AutoStart { get; set; }

    public static void Load()
    {
        try
        {
            if (!File.Exists(File_)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(File_));
            var r = doc.RootElement;
            if (r.TryGetProperty("lang", out var p) && L.TryParse(p.GetString(), out var l)) { SavedLang = l; L.Set(l, persist: false); }
            if (r.TryGetProperty("theme", out var t) && Themes.Find(t.GetString()) is { } th) Theme = th.Id;
            if (r.TryGetProperty("advanced", out var ad) && ad.ValueKind is JsonValueKind.True or JsonValueKind.False) Advanced = ad.GetBoolean();
            if (r.TryGetProperty("users", out var us) && us.TryGetInt32(out var nu) && nu is >= 1 and <= 64) Users = nu;
            if (r.TryGetProperty("setupDone", out var sd) && sd.ValueKind is JsonValueKind.True or JsonValueKind.False) SetupDone = sd.GetBoolean();
            if (r.TryGetProperty("autoStart", out var au) && au.ValueKind is JsonValueKind.True or JsonValueKind.False) AutoStart = au.GetBoolean();
            if (r.TryGetProperty("motion", out var m) && m.ValueKind is JsonValueKind.True or JsonValueKind.False) Motion = m.GetBoolean();
        }
        catch { /* ignore broken settings */ }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(File_, JsonSerializer.Serialize(new { lang = SavedLang is null ? null : SavedLang == Lang.Zh ? "zh" : "en", theme = Theme, motion = Motion, advanced = Advanced, users = Users, setupDone = SetupDone, autoStart = AutoStart }));
        }
        catch { }
    }
}
