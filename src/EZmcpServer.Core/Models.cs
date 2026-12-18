using System.Text.Json;

namespace EZmcpServer.Core;

/// <summary>An ollama model tag with its approximate Q4 download/VRAM size.</summary>
public record ModelInfo(string Tag, string Family, double SizeGb)
{
    public string Label => $"{Tag}  (~{SizeGb:0.#} GB)";
}

/// <summary>User's default-model choice. Null = automatic (picked from the GPU).</summary>
public static class ModelSettings
{
    static string FilePath => Path.Combine(Settings.Dir, "models.json");

    static string Key(string? framework) => framework is null or "ollama" ? "default" : framework;

    /// <summary>One default per framework, so switching never hands a GGUF tag to an MLX runtime.</summary>
    public static string? Load() => Read().GetValueOrDefault(Key(LoadFramework()));
    public static string? LoadFramework() => Read().GetValueOrDefault("framework");
    public static void Save(string? tag) => Write(Key(LoadFramework()), tag);
    public static void SaveFramework(string id) => Write("framework", id);
    /// <summary>Pick a model and the framework it belongs to in one step.</summary>
    public static void Save(string tag, string framework) { SaveFramework(framework); Write(Key(framework), tag); }

    public static string? LoadLocal(string modelRef) => Read().GetValueOrDefault("file:" + modelRef);
    public static void SaveLocal(string modelRef, string path) => Write("file:" + modelRef, path);
    public static string? LoadGpu() => Read().GetValueOrDefault("gpu");
    public static void SaveGpu(string? key) => Write("gpu", key);
    public static string? LoadStrataGpus() => Read().GetValueOrDefault("strataGpus");
    public static void SaveStrataGpus(IEnumerable<int> indices) => Write("strataGpus", string.Join(",", indices));

    static Dictionary<string, string?> Read()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    static void Write(string key, string? value)
    {
        var all = Read();
        all[key] = value;
        Directory.CreateDirectory(Settings.Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(all));
    }
}

public static class ModelAdvisor
{
    /// <summary>Approximate sizes of the default (Q4) ollama builds; real sizes vary slightly by release.</summary>
    public static readonly List<ModelInfo> Models = new()
    {
        new("qwen2.5:0.5b", "Qwen2.5", 0.4),
        new("qwen2.5:1.5b", "Qwen2.5", 1.0),
        new("qwen2.5:3b",   "Qwen2.5", 1.9),
        new("qwen2.5:7b",   "Qwen2.5", 4.7),
        new("qwen2.5:14b",  "Qwen2.5", 9.0),
        new("qwen2.5:32b",  "Qwen2.5", 20),
        new("llama3.2:1b",  "Llama 3.2", 1.3),
        new("llama3.2:3b",  "Llama 3.2", 2.0),
        new("llama3.1:8b",  "Llama 3.1", 4.9),
        new("gemma2:2b",    "Gemma 2", 1.6),
        new("gemma2:9b",    "Gemma 2", 5.4),
        new("gemma2:27b",   "Gemma 2", 16),
    };

    /// <summary>Memory (GB) we are willing to spend on weights, and where it comes from.</summary>
    public static (double Gb, string Basis) Budget(EnvInfo e)
    {
        if (e.IsAppleSilicon) return (Math.Round(e.RamGb * 0.6, 1), "unified");
        if (e.VramGb > 0) return (Math.Round(e.VramGb * 0.9, 1), "vram");
        return (Math.Round(Math.Min(e.RamGb * 0.4, 8), 1), "cpu");   // CPU-only: stay small, it is slow
    }

    /// <summary>Weights plus ~20% for KV cache / runtime must fit in the budget.</summary>
    public static bool Fits(ModelInfo m, EnvInfo e) => m.SizeGb * 1.2 <= Budget(e).Gb;

    /// <summary>Largest model that fits; falls back to the smallest one.</summary>
    public static ModelInfo Recommend(EnvInfo e) =>
        Models.Where(m => Fits(m, e)).OrderByDescending(m => m.SizeGb).FirstOrDefault()
        ?? Models.OrderBy(m => m.SizeGb).First();

    /// <summary>The model actually used: the user's choice, otherwise the GPU-based recommendation.</summary>
    public static (string Tag, bool IsAuto) Effective(EnvInfo e)
    {
        var chosen = ModelSettings.Load();
        return string.IsNullOrWhiteSpace(chosen) ? (Recommend(e).Tag, true) : (chosen, false);
    }

    public static bool IsInstalled(string tag, EnvInfo e) =>
        e.OllamaModels.Any(m => m.Equals(tag, StringComparison.OrdinalIgnoreCase)
                             || m.Equals(tag + ":latest", StringComparison.OrdinalIgnoreCase));

    public static async Task<(bool Ok, string Message)> PullAsync(string tag, EnvInfo e, CancellationToken ct = default)
    {
        var exe = e.Tools.GetValueOrDefault("ollama");
        if (exe == null) return (false, L.T("models.noollama"));
        var (code, output) = await ProcessRunner.RunAsync(exe, new[] { "pull", tag }, ct);
        return (code == 0, code == 0 ? L.T("models.pulldone", tag) : L.T("models.pullfail", tag, output.Trim().Split('\n').LastOrDefault()?.Trim() ?? code.ToString()));
    }
}
