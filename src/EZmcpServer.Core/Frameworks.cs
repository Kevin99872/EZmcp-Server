namespace EZmcpServer.Core;

/// <summary>A local model runtime the user can pick. HfFilter is the Hugging Face format it loads.</summary>
public record Framework(string Id, string Name, string HfFilter, bool AppleOnly, string NoteZh, string NoteEn)
{
    public string Note => L.Pick(NoteZh, NoteEn);

    /// <summary>Command that fetches / runs a Hugging Face repo with this framework.</summary>
    public string Command(string repo, string? quant) =>
        Id == "ollama" ? $"ollama pull {OllamaTag(repo, quant)}" : Launch.Build(this, ModelRef(repo, quant));

    public static string OllamaTag(string repo, string? quant) => $"hf.co/{repo}{(quant == null ? "" : ":" + quant)}";

    /// <summary>The value stored as the default model.</summary>
    public string ModelRef(string repo, string? quant) => Id == "ollama" ? OllamaTag(repo, quant) : quant == null ? repo : $"{repo}:{quant}";
}

public static class Frameworks
{
    public static readonly List<Framework> All = new()
    {
        new("ollama", "ollama", "gguf", false, "使用 GGUF；可直接 pull Hugging Face 上的模型。", "Uses GGUF; can pull straight from Hugging Face."),
        new("llamacpp", "llama.cpp", "gguf", false, "使用 GGUF；以 llama-server 載入。", "Uses GGUF; loaded with llama-server."),
        new("vllm", "vLLM", "safetensors", false, "高吞吐推論伺服器；主要支援 Linux（Windows 需 WSL）。", "High-throughput server; mainly Linux (WSL on Windows)."),
        new("sglang", "SGLang", "safetensors", false, "高效能推論與結構化生成；主要支援 Linux。", "Fast serving and structured generation; mainly Linux."),
        new("lmstudio", "LM Studio", "gguf", false, "桌面程式附 lms 指令；使用 GGUF。", "Desktop app with the lms CLI; uses GGUF."),
        new("koboldcpp", "KoboldCpp", "gguf", false, "單一執行檔的 GGUF 推論程式。", "Single-binary GGUF runner."),
        new("strata", "Strata", "strata", false, "大型模型分層放在顯示記憶體、記憶體與硬碟；可多張顯卡分工。使用 .strata 模型包。", "Spreads large models across VRAM, RAM and disk, and can use several cards. Uses .strata packs."),
        new("mlxlm", "mlx-lm", "mlx", true, "Apple 官方 MLX 推論套件，僅 Apple Silicon。", "Apple's MLX package; Apple Silicon only."),
        new("mtplx", "mtplx", "mlx", true, "使用 MLX 格式，僅 Apple Silicon。", "Uses MLX format; Apple Silicon only."),
        new("omlx", "oMLX", "mlx", true, "使用 MLX 格式，僅 Apple Silicon。", "Uses MLX format; Apple Silicon only."),
    };

    public static Framework Find(string? id) => All.FirstOrDefault(f => f.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
    public static Framework Current => Find(ModelSettings.LoadFramework());
}
