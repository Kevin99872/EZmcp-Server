namespace EZmcpServer.Core;

/// <summary>Simple mode: the user says how many people will use it, and the matching options are filled in.
/// Everything else stays at each framework's own default; advanced mode edits the options one by one.</summary>
public static class Simple
{
    public static readonly int[] UserChoices = { 1, 2, 4, 8, 16 };

    /// <summary>The option that decides how many requests run at once (null = the framework has none).</summary>
    public static string? ParallelKey(Framework fw) => fw.Id switch
    {
        "ollama" => "OLLAMA_NUM_PARALLEL",
        "llamacpp" => "--parallel",
        "vllm" => "--max-num-seqs",
        "sglang" => "--max-running-requests",
        "strata" => "--parallel",
        "mlxlm" => "--decode-concurrency",
        "omlx" => "--max-concurrent-requests",
        _ => null,
    };

    /// <summary>Options for this many users. llama.cpp shares one context between its slots, so that grows too.</summary>
    public static Dictionary<string, string> Plan(Framework fw, int users)
    {
        var plan = new Dictionary<string, string>();
        users = Math.Clamp(users, 1, 64);
        if (ParallelKey(fw) is not { } key) return plan;
        // never above what the option accepts (strata allows 64, most allow more)
        var p = Parameters.For(fw).First(x => x.Key == key);
        plan[key] = Math.Min(users, (long)Math.Min(p.Max, 64)).ToString();
        if (fw.Id == "llamacpp") plan["--ctx-size"] = Math.Min(8192L * users, 262144).ToString();
        return plan;
    }

    /// <summary>Saves the plan. Returns what was written, as "key=value" lines.</summary>
    public static List<string> Apply(Framework fw, int users)
    {
        var done = new List<string>();
        foreach (var (key, value) in Plan(fw, users))
        {
            var p = Parameters.For(fw).First(x => x.Key == key);
            if (Parameters.Set(fw, p, value)) done.Add($"{key}={value}");
        }
        return done;
    }
}
