using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

public record HfModel(string Id, long Downloads, long Likes, string? Task, DateTime? Updated, string? License);

/// <summary>A downloadable build of a repo: one GGUF quant, or the whole MLX weight set.</summary>
public record HfVariant(string Name, string? Quant, double SizeGb, int Files, string Path = "")
{
    /// <summary>Strata is the exception: a pack need not fit in VRAM, any 6 GB card can start it.</summary>
    public bool Fits(EnvInfo e, string framework) => framework == "strata"
        ? e.IsAppleSilicon ? e.RamGb >= 16 : e.Gpus.Any(g => !g.Integrated && g.VramGb >= 5.9)
        : SizeGb * 1.2 <= ModelAdvisor.Budget(e).Gb;
}

public record HfTag(string Id, string Label, string Type, string? Group);

public class HfQuery
{
    public string? Search { get; set; }
    public string? Task { get; set; }       // pipeline_tag
    public string? Library { get; set; }    // e.g. transformers, diffusers
    public string? License { get; set; }    // "license:apache-2.0"
    public string? Language { get; set; }   // "zh"
    public string? Other { get; set; }      // e.g. moe
    public string? Size { get; set; }       // num_parameters, e.g. "min:0,max:3B"
    public string Sort { get; set; } = "trendingScore";
    public string? Format { get; set; }     // framework format: gguf / mlx
    public int Limit { get; set; } = 20;
}

/// <summary>Read-only client for the public Hugging Face Hub API (no token, no scraping).</summary>
public static class HuggingFace
{
    const string Api = "https://huggingface.co/api/";
    static readonly HttpClient Http = Create();
    static List<HfTag>? _tags;

    public static readonly string[] Sorts = { "trendingScore", "downloads", "likes", "createdAt", "lastModified" };
    public static readonly (string Value, string Label)[] Sizes =
    {
        ("min:0,max:1B", "< 1B"), ("min:1B,max:6B", "1B - 6B"), ("min:6B,max:12B", "6B - 12B"),
        ("min:12B,max:32B", "12B - 32B"), ("min:32B,max:128B", "32B - 128B"), ("min:128B", "> 128B"),
    };

    static HttpClient Create()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("model-browser", "1.0"));
        return c;
    }

    public static string BuildUrl(HfQuery q)
    {
        var p = new List<string>();
        void Add(string k, string? v) { if (!string.IsNullOrWhiteSpace(v)) p.Add(k + "=" + Uri.EscapeDataString(v.Trim())); }
        Add("search", q.Search);
        Add("pipeline_tag", q.Task);
        foreach (var f in new[] { q.Format, q.Library, q.License, q.Language, q.Other }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()) Add("filter", f);
        Add("num_parameters", q.Size);
        Add("sort", q.Sort);
        Add("limit", q.Limit.ToString());
        return Api + "models?" + string.Join("&", p);
    }

    /// <summary>One page of results plus the URL of the next page (null at the end).</summary>
    public static async Task<(List<HfModel> Models, string? Next)> SearchAsync(string url, CancellationToken ct = default)
    {
        if (!url.StartsWith(Api, StringComparison.Ordinal)) throw new ArgumentException("not a Hugging Face API url");
        using var res = await Http.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var list = new List<HfModel>();
        foreach (var m in doc.RootElement.EnumerateArray())
        {
            string? Str(string n) => m.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            long Num(string n) => m.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
            string? license = null;
            if (m.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
                license = tags.EnumerateArray().Select(t => t.GetString()).FirstOrDefault(t => t?.StartsWith("license:") == true)?[8..];
            var when = DateTime.TryParse(Str("lastModified") ?? Str("createdAt"), out var d) ? d : (DateTime?)null;
            list.Add(new HfModel(Str("id") ?? "", Num("downloads"), Num("likes"), Str("pipeline_tag"), when, license));
        }
        return (list, NextPage(res));
    }

    static string? NextPage(HttpResponseMessage res)
    {
        if (!res.Headers.TryGetValues("Link", out var links)) return null;
        var match = Regex.Match(string.Join(",", links), "<([^>]+)>;\\s*rel=\"next\"");
        return match.Success && match.Groups[1].Value.StartsWith(Api, StringComparison.Ordinal) ? match.Groups[1].Value : null;
    }

    /// <summary>First page of a search. A keyword that finds nothing inside the task category is retried
    /// without it (many repos carry no or another task); q.Task is then cleared so the UI shows that.</summary>
    public static async Task<(List<HfModel> Models, string? Next, bool DroppedTask)> FindAsync(HfQuery q, CancellationToken ct = default)
    {
        var (models, next) = await SearchAsync(BuildUrl(q), ct);
        if (models.Count > 0 || q.Task == null || string.IsNullOrWhiteSpace(q.Search)) return (models, next, false);
        q.Task = null;
        (models, next) = await SearchAsync(BuildUrl(q), ct);
        return (models, next, true);
    }

    /// <summary>The website's filter taxonomy (tasks by domain, libraries, languages, licenses, other).</summary>
    public static async Task<List<HfTag>> TagsAsync(CancellationToken ct = default)
    {
        if (_tags != null) return _tags;
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(Api + "models-tags-by-type", ct));
        var list = new List<HfTag>();
        foreach (var type in new[] { "pipeline_tag", "library", "language", "license", "other" })
        {
            if (!doc.RootElement.TryGetProperty(type, out var arr)) continue;
            foreach (var t in arr.EnumerateArray())
            {
                var id = t.GetProperty("id").GetString() ?? "";
                var label = t.TryGetProperty("label", out var l) ? l.GetString() ?? id : id;
                label = new string(label.Where(c => !char.IsSurrogate(c)).ToArray()).Trim();   // no emoji in the UI
                var group = t.TryGetProperty("subType", out var s) ? s.GetString() : null;
                list.Add(new HfTag(id, label, type, group));
            }
        }
        return _tags = list;
    }

    public static string GroupName(string? g) => g switch
    {
        "multimodal" => L.Pick("多模態", "Multimodal"),
        "cv" => L.Pick("電腦視覺", "Computer Vision"),
        "nlp" => L.Pick("自然語言處理", "Natural Language Processing"),
        "audio" => L.Pick("音訊", "Audio"),
        "tabular" => L.Pick("表格資料", "Tabular"),
        "rl" => L.Pick("強化學習", "Reinforcement Learning"),
        _ => L.Pick("其他", "Other"),
    };

    public static string SortName(string s) => s switch
    {
        "downloads" => L.Pick("最多下載", "Most downloads"),
        "likes" => L.Pick("最多喜歡", "Most likes"),
        "createdAt" => L.Pick("最新建立", "Recently created"),
        "lastModified" => L.Pick("最近更新", "Recently updated"),
        _ => L.Pick("熱門趨勢", "Trending"),
    };

    static readonly Regex Shard = new(@"-\d{5}-of-\d{5}(?=\.)", RegexOptions.Compiled);
    static readonly Regex QuantName = new(@"(IQ\d(_[A-Z0-9]+)*|Q\d(_[A-Z0-9]+)*|BF16|F16|F32)(?=$|[-.])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static async Task<List<HfVariant>> VariantsAsync(string repo, string format, CancellationToken ct = default)
    {
        if (!Regex.IsMatch(repo, @"^[\w.\-]+(/[\w.\-]+)?$")) throw new ArgumentException("bad repo id");
        // the file list is paged: read every page, or large repos lose builds
        var files = new List<(string Path, long Size)>();
        string? url = $"{Api}models/{repo}/tree/main?recursive=true";
        for (var page = 0; url != null && page < 100; page++)
        {
            using var res = await Http.GetAsync(url, ct);
            res.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            files.AddRange(doc.RootElement.EnumerateArray()
                .Where(f => f.GetProperty("type").GetString() == "file")
                .Select(f => (f.GetProperty("path").GetString()!, f.GetProperty("size").GetInt64())));
            url = NextPage(res);
        }
        return Group(files, format);
    }

    public static List<HfVariant> Group(List<(string Path, long Size)> files, string format)
    {
        if (format == "strata")
            return files.Where(f => f.Path.EndsWith(".strata") && !Regex.IsMatch(f.Path, @"-(MTP|Vision)\b", RegexOptions.IgnoreCase))
                .Select(f => { var n = System.IO.Path.GetFileNameWithoutExtension(f.Path); return new HfVariant(n, n, Math.Round(f.Size / 1e9, 1), 1); })
                .OrderBy(v => v.SizeGb).ToList();
        if (format is "mlx" or "safetensors")
        {
            var w = files.Where(f => f.Path.EndsWith(".safetensors")).ToList();
            return w.Count == 0 ? new() : new() { new HfVariant(format == "mlx" ? "MLX weights" : "safetensors", null, Math.Round(w.Sum(f => f.Size) / 1e9, 1), w.Count) };
        }
        return files
            // projector / draft / calibration files are not runnable models on their own
            .Where(f => f.Path.EndsWith(".gguf") && !Regex.IsMatch(f.Path, @"(^|/)(mmproj|imatrix|mtp|dflash)", RegexOptions.IgnoreCase))
            .GroupBy(f => Shard.Replace(System.IO.Path.GetFileName(f.Path), ""))
            .Select(g =>
            {
                var q = QuantName.Match(System.IO.Path.GetFileNameWithoutExtension(g.Key));
                return new HfVariant(g.Key, q.Success ? q.Value.ToUpperInvariant() : null, Math.Round(g.Sum(f => f.Size) / 1e9, 1), g.Count(), g.Select(f => f.Path).OrderBy(x => x, StringComparer.Ordinal).First());
            })
            .OrderBy(v => v.SizeGb).ToList();
    }
}
