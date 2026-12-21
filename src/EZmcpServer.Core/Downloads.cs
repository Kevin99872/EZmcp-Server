using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

/// <summary>A ready-to-run model download. LocalFile is where a single-file runner will find the weights.</summary>
public record Download(string Script, string? LocalFile);

public static class Downloads
{
    // repo and file names come from the Hub: only plain characters may reach a script
    static bool Safe(string s) => Regex.IsMatch(s, @"^[\w.\-]+(/[\w.\-]+)*$") && !s.Contains("..");

    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ezmcp", "models");

    /// <summary>Null when the framework fetches the model by itself on first start.</summary>
    public static Download? For(Framework fw, string repo, HfVariant v)
    {
        if (!Safe(repo) || (v.Path.Length > 0 && !Safe(v.Path)) || (v.Quant != null && !Safe(v.Quant))) return null;
        if (fw.Id is "vllm" or "sglang" or "strata") return null;

        var lines = new List<string>();
        var win = OperatingSystem.IsWindows();
        if (win) lines.Add("$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')");

        if (fw.Id == "ollama")
        {
            lines.Add($"ollama pull {Framework.OllamaTag(repo, v.Quant)}");
            return new(string.Join(Environment.NewLine, lines), null);
        }

        if (Detector.Which("uvx") == null && Installers.Find("uv")?.Command is { } uv)
        {
            lines.Add(uv);
            if (win) lines.Add(lines[0]);
        }

        // MLX runtimes and mtplx read the standard Hugging Face cache; the rest get a plain folder
        string? dir = fw.Id switch
        {
            "llamacpp" or "koboldcpp" or "lmstudio" => Path.Combine(Root, repo.Replace('/', Path.DirectorySeparatorChar)),
            "omlx" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".omlx", "models", repo.Split('/').Last()),
            _ => null,
        };
        var include = fw.HfFilter != "gguf" ? "" : $" --include \"*{v.Quant ?? Path.GetFileNameWithoutExtension(v.Name)}*\"";
        var into = dir == null ? "" : $" --local-dir \"{dir}\"";
        lines.Add($"uvx --from huggingface_hub hf download {repo}{include}{into}");

        var file = dir != null && fw.HfFilter == "gguf" && v.Path.Length > 0
            ? Path.Combine(dir, v.Path.Replace('/', Path.DirectorySeparatorChar)) : null;
        return new(string.Join(Environment.NewLine, lines), file);
    }

    /// <summary>Make the model current and remember where the file will land.</summary>
    public static void Remember(Framework fw, string repo, HfVariant v, Download d)
    {
        ModelSettings.Save(fw.ModelRef(repo, v.Quant), fw.Id);
        if (d.LocalFile != null) ModelSettings.SaveLocal(fw.ModelRef(repo, v.Quant), d.LocalFile);
    }
}
