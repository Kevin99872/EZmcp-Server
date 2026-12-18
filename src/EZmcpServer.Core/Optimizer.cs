namespace EZmcpServer.Core;

public record Tuning(string Key, string Value, string ReasonZh, string ReasonEn)
{
    public string Reason => L.Pick(ReasonZh, ReasonEn);
}

/// <summary>Hardware-aware recommendations for ollama (documented OLLAMA_* env vars).</summary>
public static class Optimizer
{
    public static List<Tuning> Recommend(EnvInfo e)
    {
        var r = new List<Tuning>();
        if (e.Tools["ollama"] == null && !e.OllamaRunning) return r;

        var mem = e.VramGb > 0 ? e.VramGb : e.RamGb;
        var accel = e.VramGb > 0 || e.IsAppleSilicon;

        if (accel)
        {
            r.Add(new("OLLAMA_FLASH_ATTENTION", "1", "啟用 Flash Attention，降低長上下文的記憶體與延遲。", "Enable Flash Attention to cut memory and latency on long contexts."));
            r.Add(new("OLLAMA_KV_CACHE_TYPE", "q8_0", "KV cache 量化為 q8_0，約省一半快取記憶體（需 Flash Attention）。", "Quantize the KV cache to q8_0 — roughly half the cache memory (needs Flash Attention)."));
        }
        // only when the user picked a card: this variable also affects other CUDA programs
        if (e.Gpus.Count(g => g.Nvidia) > 1 && ModelSettings.LoadGpu() != null && e.Gpu is { Nvidia: true } card)
            r.Add(new("CUDA_VISIBLE_DEVICES", card.Key, $"讓 ollama 只用 {card.Name}。注意：此變數也會影響其他 CUDA 程式。", $"Pin ollama to {card.Name}. Note: this variable also affects other CUDA programs."));
        r.Add(new("OLLAMA_KEEP_ALIVE", "30m", "模型常駐 30 分鐘，避免反覆載入。", "Keep models loaded for 30 minutes to avoid reloading."));
        r.Add(new("OLLAMA_MAX_LOADED_MODELS", mem >= 24 ? "2" : "1", mem >= 24 ? "記憶體充足，允許同時載入 2 個模型。" : "記憶體有限，一次只載入 1 個模型。", mem >= 24 ? "Plenty of memory: allow 2 resident models." : "Limited memory: keep 1 resident model."));
        r.Add(new("OLLAMA_NUM_PARALLEL", mem >= 16 ? "2" : "1", mem >= 16 ? "允許 2 個並行請求（MCP 多工具呼叫較順）。" : "記憶體有限，單一請求避免溢出。", mem >= 16 ? "Allow 2 parallel requests (smoother multi-tool MCP calls)." : "Limited memory: one request at a time to avoid spilling."));
        return r;
    }

    /// <summary>Windows: persist as user environment variables. Others: return export lines (profiles are never edited).</summary>
    public static List<string> Apply(IEnumerable<Tuning> items)
    {
        var msgs = new List<string>();
        foreach (var t in items)
        {
            if (OperatingSystem.IsWindows())
            {
                Environment.SetEnvironmentVariable(t.Key, t.Value, EnvironmentVariableTarget.User);
                msgs.Add(L.T("opt.applied", t.Key, t.Value));
            }
            else msgs.Add(L.T("opt.export", t.Key, t.Value));
        }
        msgs.Add(L.T("opt.restart"));
        return msgs;
    }
}
