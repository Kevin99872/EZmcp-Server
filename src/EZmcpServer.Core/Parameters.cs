using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

public enum ParamKind { Int, Number, Choice, Switch, Text }
/// <summary>Where a value goes: command-line flag, environment variable, or an ollama Modelfile PARAMETER.</summary>
public enum ParamScope { Flag, Env, Modelfile }

/// <summary>One tunable option. Unset values are never emitted, so the framework keeps its own default.</summary>
public record Param(string Key, ParamKind Kind, string Zh, string En, ParamScope Scope = ParamScope.Flag,
    string[]? Choices = null, double Min = 0, double Max = double.MaxValue)
{
    public string Help => L.Pick(Zh, En);

    public bool IsValid(string value)
    {
        switch (Kind)
        {
            case ParamKind.Int: return long.TryParse(value, out var i) && i >= Min && i <= Max;
            case ParamKind.Number: return double.TryParse(value, CultureInfo.InvariantCulture, out var d) && d >= Min && d <= Max;
            case ParamKind.Choice: return Choices!.Contains(value);
            case ParamKind.Switch: return value == "on";
            // no quotes, $, ;, &, | or backticks: the result is pasted into a shell
            default: return Regex.IsMatch(value, @"^[\w .,:/\\~%=+*\-\[\]]+$");
        }
    }

    public string Hint => Kind switch
    {
        ParamKind.Int or ParamKind.Number => Max == double.MaxValue ? $">= {Min}" : $"{Min} ~ {Max}",
        ParamKind.Choice => string.Join(" | ", Choices!),
        ParamKind.Switch => "on",
        _ => L.Pick("文字", "text"),
    };
}

/// <summary>Option tables. Names follow each project's documentation / source as of 2026-12.</summary>
public static class Parameters
{
    static Param I(string k, string zh, string en, double min = 0, double max = double.MaxValue, ParamScope s = ParamScope.Flag) => new(k, ParamKind.Int, zh, en, s, null, min, max);
    static Param N(string k, string zh, string en, double min = 0, double max = double.MaxValue, ParamScope s = ParamScope.Flag) => new(k, ParamKind.Number, zh, en, s, null, min, max);
    static Param C(string k, string zh, string en, string choices, ParamScope s = ParamScope.Flag) => new(k, ParamKind.Choice, zh, en, s, choices.Split(' '));
    static Param B(string k, string zh, string en) => new(k, ParamKind.Switch, zh, en);
    static Param T(string k, string zh, string en, ParamScope s = ParamScope.Flag) => new(k, ParamKind.Text, zh, en, s);

    static Param Port() => I("--port", "服務埠號", "Server port", 1, 65535);
    static Param Host() => T("--host", "監聽位址；0.0.0.0 會讓區網可連入", "Listen address; 0.0.0.0 exposes it to your network");
    static Param Temp(string k, ParamScope s = ParamScope.Flag) => N(k, "溫度，越高越發散", "Temperature; higher is more random", 0, 5, s);
    static Param TopP(string k, ParamScope s = ParamScope.Flag) => N(k, "top-p 取樣門檻", "Top-p sampling threshold", 0, 1, s);
    static Param TopK(string k, ParamScope s = ParamScope.Flag) => I(k, "top-k 取樣數", "Top-k sampling", 0, 100000, s);

    public static readonly Dictionary<string, List<Param>> All = new()
    {
        ["ollama"] = new()
        {
            I("OLLAMA_CONTEXT_LENGTH", "預設上下文長度", "Default context length", 256, 2_000_000, ParamScope.Env),
            I("OLLAMA_NUM_PARALLEL", "每個模型的並行請求數", "Parallel requests per model", 1, 256, ParamScope.Env),
            I("OLLAMA_MAX_LOADED_MODELS", "同時常駐的模型數", "Models kept loaded", 1, 64, ParamScope.Env),
            T("OLLAMA_KEEP_ALIVE", "模型閒置保留時間，例如 30m", "Idle keep-alive, e.g. 30m", ParamScope.Env),
            C("OLLAMA_FLASH_ATTENTION", "Flash Attention", "Flash Attention", "1 0", ParamScope.Env),
            C("OLLAMA_KV_CACHE_TYPE", "KV cache 型別", "KV cache data type", "f16 q8_0 q4_0", ParamScope.Env),
            I("OLLAMA_MAX_QUEUE", "排隊請求上限", "Request queue limit", 1, 100000, ParamScope.Env),
            T("OLLAMA_HOST", "監聽位址；0.0.0.0 會讓區網可連入", "Listen address; 0.0.0.0 exposes it to your network", ParamScope.Env),
            I("num_ctx", "此模型的上下文長度", "Context window for this model", 1, 2_000_000, ParamScope.Modelfile),
            Temp("temperature", ParamScope.Modelfile), TopK("top_k", ParamScope.Modelfile), TopP("top_p", ParamScope.Modelfile),
            N("min_p", "min-p 取樣門檻", "Min-p sampling threshold", 0, 1, ParamScope.Modelfile),
            N("repeat_penalty", "重複懲罰", "Repeat penalty", 0, 5, ParamScope.Modelfile),
            I("num_predict", "最多生成 token（-1 不限）", "Max tokens (-1 = no limit)", -1, 10_000_000, ParamScope.Modelfile),
            I("seed", "亂數種子", "Random seed", 0, int.MaxValue, ParamScope.Modelfile),
        },
        ["llamacpp"] = new()
        {
            I("--ctx-size", "上下文長度（0 = 依模型）", "Context size (0 = from model)", 0, 2_000_000),
            T("--n-gpu-layers", "放進顯存的層數：數字、auto 或 all", "Layers in VRAM: a number, auto or all"),
            I("--threads", "CPU 執行緒數", "CPU threads", 1, 1024),
            I("--batch-size", "邏輯批次大小", "Logical batch size", 1, 100000),
            I("--ubatch-size", "實體批次大小", "Physical batch size", 1, 100000),
            C("--flash-attn", "Flash Attention", "Flash Attention", "auto on off"),
            C("--cache-type-k", "KV cache（K）型別", "KV cache type (K)", "f16 q8_0 q4_0"),
            C("--cache-type-v", "KV cache（V）型別", "KV cache type (V)", "f16 q8_0 q4_0"),
            I("--parallel", "並行 slot 數", "Parallel slots", 1, 256),
            C("--split-mode", "多顯卡分割方式", "Multi-GPU split mode", "none layer row tensor"),
            T("--tensor-split", "各卡比例，例如 3,1", "Per-card ratio, e.g. 3,1"),
            I("--main-gpu", "主要顯卡編號", "Main GPU index", 0, 64),
            Temp("--temp"), TopK("--top-k"), TopP("--top-p"), Host(), Port(),
        },
        ["vllm"] = new()
        {
            I("--max-model-len", "最大上下文長度", "Maximum context length", 1, 2_000_000),
            N("--gpu-memory-utilization", "可使用的顯存比例", "Fraction of GPU memory to use", 0.05, 1),
            C("--dtype", "權重型別", "Weight dtype", "auto bfloat16 float16 float32"),
            T("--quantization", "量化方式，例如 awq、gptq、fp8", "Quantization, e.g. awq, gptq, fp8"),
            I("--max-num-seqs", "同批最多序列數", "Max sequences per step", 1, 100000),
            I("--max-num-batched-tokens", "同批最多 token", "Max tokens per step", 1, 10_000_000),
            I("--tensor-parallel-size", "張量並行的顯卡數", "Tensor-parallel GPUs", 1, 1024),
            B("--enforce-eager", "停用圖編譯（除錯用）", "Disable graph compilation (debugging)"),
            Host(), Port(),
        },
        ["sglang"] = new()
        {
            I("--context-length", "最大上下文長度", "Maximum context length", 1, 2_000_000),
            N("--mem-fraction-static", "靜態配置的顯存比例", "Static GPU memory fraction", 0.05, 1),
            I("--max-running-requests", "同時執行請求上限", "Max running requests", 1, 100000),
            I("--max-total-tokens", "記憶體池 token 上限", "Token pool limit", 1, 100_000_000),
            I("--chunked-prefill-size", "分段 prefill 大小", "Chunked prefill size", 1, 10_000_000),
            I("--tensor-parallel-size", "張量並行的顯卡數", "Tensor-parallel GPUs", 1, 1024),
            I("--data-parallel-size", "資料並行副本數", "Data-parallel replicas", 1, 1024),
            C("--dtype", "權重型別", "Weight dtype", "auto bfloat16 float16 float32"),
            T("--quantization", "量化方式，例如 fp8", "Quantization, e.g. fp8"),
            C("--schedule-policy", "排程策略", "Scheduling policy", "fcfs lpm lof random dfs-weight"),
            B("--disable-radix-cache", "停用前綴快取", "Disable prefix caching"),
            Host(), Port(),
        },
        ["lmstudio"] = new()
        {
            I("--context-length", "上下文長度", "Context length", 1, 2_000_000),
            T("--gpu", "顯卡卸載比例：off、max 或 0 到 1", "GPU offload: off, max or 0-1"),
            I("--ttl", "閒置幾秒後卸載", "Unload after idle seconds", 1, 10_000_000),
            T("--identifier", "API 使用的模型代號", "Model identifier for the API"),
        },
        ["koboldcpp"] = new()
        {
            I("--contextsize", "上下文長度", "Context size", 256, 2_000_000),
            I("--gpulayers", "放進顯存的層數（-1 自動）", "Layers on GPU (-1 = auto)", -1, 10000),
            I("--threads", "CPU 執行緒數", "CPU threads", 1, 1024),
            I("--batchsize", "批次大小", "Batch size", 1, 100000),
            C("--quantkv", "KV cache 型別", "KV cache type", "f16 q8_0 q5_1 q4_0"),
            B("--usemmap", "以 mmap 載入模型", "Load the model with mmap"),
            I("--maingpu", "主要顯卡編號", "Main GPU index", 0, 64),
            T("--host", "監聽位址", "Listen address"), Port(),
        },
        ["strata"] = new()
        {
            T("--context", "上下文：32k、64k、128k、256k 或數字", "Context: 32k, 64k, 128k, 256k or a number"),
            I("--parallel", "同時回答的請求數", "Requests answered at once", 1, 64),
            C("--vision", "看圖功能", "Picture reading", "off on gpu cpu"),
            C("--mtp", "草稿層（off 省約 1 GB 顯存但較慢）", "Draft layer (off saves ~1 GB, slower)", "on off"),
            T("--kv", "對話記憶格式，例如 int8、q4_0、fp16", "Conversation memory format, e.g. int8, q4_0, fp16"),
            C("--tune", "啟動調校", "Tuning at start", "quick thorough skip"),
            C("--access", "誰能連線；local 以外會對外開放", "Who can connect; anything but local exposes it", "local lan cloudflare tailscale"),
            Port(),
        },
        ["mlxlm"] = new()
        {
            Temp("--temp"), TopP("--top-p"), TopK("--top-k"), N("--min-p", "min-p 取樣門檻", "Min-p threshold", 0, 1),
            I("--max-tokens", "最多生成 token", "Max tokens", 1, 10_000_000),
            I("--decode-concurrency", "解碼並行數", "Decode concurrency", 1, 1024),
            I("--prompt-concurrency", "prompt 並行數", "Prompt concurrency", 1, 1024),
            I("--prefill-step-size", "prefill 步長", "Prefill step size", 1, 100000),
            I("--prompt-cache-size", "prompt 快取筆數", "Prompt cache entries", 0, 100000),
            Host(), Port(),
        },
        ["mtplx"] = new()
        {
            I("--max-tokens", "最多生成 token", "Max tokens", 1, 10_000_000),
            Temp("--default-temperature"), TopP("--default-top-p"), TopK("--default-top-k"), Port(),
        },
        ["omlx"] = new()
        {
            T("--model-dir", "MLX 模型資料夾", "Folder of MLX models"),
            T("--memory-guard", "記憶體保護等級，例如 safe", "Memory guard level, e.g. safe"),
            N("--memory-guard-gb", "記憶體上限 (GB)", "Memory ceiling (GB)", 1, 4096),
            T("--paged-ssd-cache-dir", "SSD 快取資料夾", "SSD cache folder"),
            T("--hot-cache-max-size", "記憶體快取上限，例如 20%", "Hot cache limit, e.g. 20%"),
            I("--max-concurrent-requests", "並行請求上限", "Max concurrent requests", 1, 1024),
            Host(), Port(),
        },
    };

    public static List<Param> For(Framework fw) => All.GetValueOrDefault(fw.Id) ?? new();

    static string FilePath => Path.Combine(Settings.Dir, "params.json");

    static Dictionary<string, Dictionary<string, string>> ReadAll()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    /// <summary>Saved values of one framework, dropping anything that no longer validates.</summary>
    public static Dictionary<string, string> Load(Framework fw)
    {
        var saved = ReadAll().GetValueOrDefault(fw.Id) ?? new();
        return For(fw).Where(p => saved.TryGetValue(p.Key, out var v) && p.IsValid(v)).ToDictionary(p => p.Key, p => saved[p.Key]);
    }

    /// <summary>Set (or, with an empty value, clear) one option. False when the value is not acceptable.</summary>
    public static bool Set(Framework fw, Param p, string? value)
    {
        value = value?.Trim();
        if (!string.IsNullOrEmpty(value) && !p.IsValid(value)) return false;
        var all = ReadAll();
        var mine = all.GetValueOrDefault(fw.Id) ?? new();
        if (string.IsNullOrEmpty(value)) mine.Remove(p.Key); else mine[p.Key] = value;
        all[fw.Id] = mine;
        Write(all);
        return true;
    }

    public static void Reset(Framework fw) { var all = ReadAll(); all.Remove(fw.Id); Write(all); }

    static void Write(Dictionary<string, Dictionary<string, string>> all)
    {
        Directory.CreateDirectory(Settings.Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
    }
}

/// <summary>Turns the saved options into what the user would type. Nothing is executed here.</summary>
public static class Launch
{
    static string Quote(string s) => s.Contains(' ') ? $"\"{s}\"" : s;
    static string EnvLine(string k, string v) => OperatingSystem.IsWindows() ? $"$env:{k}=\"{v}\"" : $"export {k}=\"{v}\"";

    /// <summary>Use the environment the installer created (inside WSL on Windows) when there is one.</summary>
    static string Env(string id, string exe, string fallback) =>
        !File.Exists(Installers.Marker(id)) ? fallback
        : OperatingSystem.IsWindows() ? $"wsl.exe -- ~/ezmcp/{id}/bin/{exe}" : $"~/ezmcp/{id}/bin/{exe}";

    public static string Build(Framework fw, string? model = null, GpuInfo? card = null)
    {
        model ??= ModelSettings.Load();
        var values = Parameters.Load(fw);
        var list = Parameters.For(fw);
        var lines = new List<string>();

        // only an explicit card choice is written out
        if (card is { Nvidia: true } && ModelSettings.LoadGpu() == card.Key && fw.Id is "llamacpp" or "vllm" or "sglang" or "koboldcpp")
            lines.Add(EnvLine("CUDA_VISIBLE_DEVICES", card.Key));
        foreach (var p in list.Where(p => p.Scope == ParamScope.Env && values.ContainsKey(p.Key)))
            lines.Add(EnvLine(p.Key, values[p.Key]));

        // Windows variables do not cross into WSL unless listed in WSLENV
        if (OperatingSystem.IsWindows() && fw.Id is "vllm" or "sglang" && File.Exists(Installers.Marker(fw.Id)) && lines.Count > 0)
            lines.Add(EnvLine("WSLENV", string.Join(":", lines.Select(l => l["$env:".Length..l.IndexOf('=')]))));

        var flags = string.Concat(list.Where(p => p.Scope == ParamScope.Flag && values.ContainsKey(p.Key))
            .Select(p => p.Kind == ParamKind.Switch ? " " + p.Key : $" {p.Key} {Quote(values[p.Key])}"));
        var m = model == null ? "<model>" : Quote(model);
        var local = model != null && ModelSettings.LoadLocal(model) is { } f && File.Exists(f) ? f : null;
        var colon = model?.LastIndexOf(':') ?? -1;
        var repo = model == null ? "<repo>" : Quote(colon > 0 ? model[..colon] : model);

        switch (fw.Id)
        {
            case "ollama":
                lines.Add("ollama serve");
                var file = list.Where(p => p.Scope == ParamScope.Modelfile && values.ContainsKey(p.Key)).ToList();
                if (file.Count == 0) lines.Add($"ollama run {m}");
                else
                {
                    lines.Add("# Modelfile:");
                    lines.Add($"#   FROM {model ?? "<model>"}");
                    lines.AddRange(file.Select(p => $"#   PARAMETER {p.Key} {values[p.Key]}"));
                    lines.Add("ollama create ezmcp-model -f Modelfile");
                    lines.Add("ollama run ezmcp-model");
                }
                break;
            case "llamacpp": lines.Add(local == null ? $"llama-server -hf {m}{flags}" : $"llama-server -m \"{local}\"{flags}"); break;
            case "vllm": lines.Add($"{Env(fw.Id, "vllm", "vllm")} serve {repo}{flags}"); break;
            case "sglang": lines.Add($"{Env(fw.Id, "python", "python")} -m sglang.launch_server --model-path {repo}{flags}"); break;
            case "lmstudio": lines.Add($"lms load {repo}{flags}"); lines.Add("lms server start"); break;
            case "koboldcpp":
                var exe = Detector.Which("koboldcpp") == null && File.Exists(Installers.KoboldExe)
                    ? $"& \"{Installers.KoboldExe}\"" : "koboldcpp";
                lines.Add($"{exe} --model {(local == null ? "<path-to.gguf>" : $"\"{local}\"")}{flags}");
                break;
            case "strata":
                var gpus = ModelSettings.LoadStrataGpus();
                lines.Add("strata launch" + (string.IsNullOrEmpty(gpus) ? "" : " --gpu " + gpus) + flags);
                break;
            case "mlxlm": lines.Add($"mlx_lm.server --model {repo}{flags}"); break;
            case "mtplx": lines.Add($"mtplx serve --model {repo}{flags}"); break;
            case "omlx": lines.Add($"omlx serve{flags}"); break;
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>ollama's environment options as tuning entries, so they can be applied the same way as Optimize.</summary>
    public static List<Tuning> OllamaEnv()
    {
        var fw = Frameworks.Find("ollama");
        var values = Parameters.Load(fw);
        return Parameters.For(fw).Where(p => p.Scope == ParamScope.Env && values.ContainsKey(p.Key))
            .Select(p => new Tuning(p.Key, values[p.Key], p.Zh, p.En)).ToList();
    }
}
