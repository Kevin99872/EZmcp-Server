using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EZmcpServer.Core;

/// <summary>Always: this tool's own entry. IfMissing: a default the user may already have chosen. NewFile: only when the file is created.</summary>
public enum When { Always, IfMissing, NewFile }

/// <summary>One value to set in a config file. The edit is skipped when any path in Unless already has a value.
/// A null Value removes the entry (yaml only). With Match, Path is a list and the item having those fields is replaced (or added).
/// UnlessFile names a file of the user's own that already settles this value; an entry written before is still renewed.</summary>
public record Edit(string[] Path, JsonNode? Value, When When = When.Always, string[][]? Unless = null, JsonObject? Match = null, string? UnlessFile = null);

/// <summary>Format is json, yaml, env (KEY=value lines) or toml. A toml file belongs to this tool alone and is written whole.
/// Blocker names a sibling file that must be merged by hand.</summary>
public record ConfigFile(string Name, string Format, List<Edit> Edits, string? Blocker = null);

/// <summary>Applies edits to config text and leaves everything else as it was. The deployment package's Python does the same.</summary>
public static class ConfigEdits
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static string Str(string s) => JsonSerializer.Serialize(s, Compact);

    /// <summary>Changes is the same edit applied to an empty file, so the user's own settings are never shown.</summary>
    public static (string Content, string Changes) Apply(string? original, ConfigFile file, string path)
    {
        if (original != null && string.IsNullOrWhiteSpace(original)) original = null;
        if (file.Format == "toml")
        {
            var toml = Toml(file.Edits);
            return (toml, toml);
        }

        var root = file.Format == "json" ? ParseJson(original, path) : null;
        bool Has(string[] at) => file.Format switch
        {
            "json" => Find(root!, at) != null,
            "yaml" => original != null && Yaml.Get(original, at) != null,
            _ => false,
        };
        var edits = file.Edits.Where(e =>
            !(e.When == When.NewFile && original != null)
            && !(e.When == When.IfMissing && Has(e.Path))
            && !(e.Unless?.Any(Has) ?? false)).ToList();

        string Render(string? text, JsonObject? json) => file.Format switch
        {
            "json" => Json(json!, edits, path),
            "yaml" => YamlText(text, edits),
            _ => Env(text, edits),
        };
        return (Render(original, root), Render(null, new JsonObject()));
    }

    // ---- JSON ----

    static JsonObject ParseJson(string? text, string path)
    {
        if (text == null) return new JsonObject();
        // strict on purpose: a file with comments would lose them when written back
        try
        {
            var root = JsonNode.Parse(text)!.AsObject();
            _ = root.Count;     // duplicate keys only throw once the object is read
            return root;
        }
        catch { throw new InvalidOperationException(L.T("agent.unreadable", path)); }
    }

    static JsonNode? Find(JsonNode root, string[] path)
    {
        JsonNode? node = root;
        foreach (var key in path) node = (node as JsonObject)?[key];
        return node;
    }

    static string Json(JsonObject root, List<Edit> edits, string path)
    {
        foreach (var e in edits)
        {
            var parent = root;
            foreach (var key in e.Path[..^1])
            {
                if (parent[key] is null) parent[key] = new JsonObject();
                parent = parent[key] as JsonObject ?? throw new InvalidOperationException(L.T("agent.shape", key, path));
            }
            var last = e.Path[^1];
            if (e.Match == null) { parent[last] = e.Value!.DeepClone(); continue; }

            if (parent[last] is null) parent[last] = new JsonArray();
            var list = parent[last] as JsonArray ?? throw new InvalidOperationException(L.T("agent.shape", last, path));
            for (var i = list.Count - 1; i >= 0; i--)
                if (list[i] is JsonObject item && e.Match.All(m => JsonNode.DeepEquals(item[m.Key], m.Value))) list.RemoveAt(i);
            list.Add(e.Value!.DeepClone());
        }
        return root.ToJsonString(Pretty) + Environment.NewLine;
    }

    // ---- YAML ----

    static string YamlText(string? original, List<Edit> edits)
    {
        var text = original ?? "";
        foreach (var e in edits.Where(e => e.Path.Length == 1)) text = Yaml.SetScalar(text, e.Path[0], e.Value!.ToJsonString(Compact));
        foreach (var group in edits.Where(e => e.Path.Length == 2).GroupBy(e => e.Path[0]))
            text = Yaml.Upsert(text, group.Key, group.Select(e => (e.Path[1], e.Value == null ? Array.Empty<string>() : YamlLines(e.Path[1], e.Value).ToArray())).ToList());
        return text;
    }

    static IEnumerable<string> YamlLines(string key, JsonNode? value)
    {
        var name = Regex.IsMatch(key, @"^[A-Za-z_][\w-]*$") ? key : Str(key);
        if (value is not JsonObject { Count: > 0 } map)
        {
            // JSON scalars and lists are valid YAML
            yield return $"{name}: " + (value is JsonArray list ? "[" + string.Join(", ", list.Select(x => x!.ToJsonString(Compact))) + "]" : value!.ToJsonString(Compact));
            yield break;
        }
        yield return name + ":";
        foreach (var (k, v) in map)
            foreach (var line in YamlLines(k, v)) yield return "  " + line;
    }

    // ---- KEY=value ----

    static string Env(string? original, List<Edit> edits)
    {
        var lines = Yaml.Lines(original ?? "");
        foreach (var e in edits)
        {
            lines.RemoveAll(l => Regex.IsMatch(l, @"^\s*(export\s+)?" + Regex.Escape(e.Path[0]) + @"\s*="));
            lines.Add($"{e.Path[0]}={e.Value!.GetValue<string>()}");
        }
        return string.Join("\n", lines) + "\n";
    }

    // ---- TOML ----

    static string Toml(List<Edit> edits)
    {
        var root = new JsonObject();
        foreach (var e in edits) root[e.Path[0]] = e.Value!.DeepClone();
        var lines = new List<string> { "# Written by EZmcp and replaced on the next setup." };
        TomlTable(root, "", lines);
        return string.Join("\n", lines) + "\n";
    }

    static string TomlKey(string key) => Regex.IsMatch(key, "^[A-Za-z0-9_-]+$") ? key : Str(key);

    static void TomlTable(JsonObject table, string prefix, List<string> lines)
    {
        static bool Nested(JsonNode? v) => v is JsonObject || v is JsonArray { Count: > 0 } a && a[0] is JsonObject;
        // plain values must come before the first sub-table
        foreach (var (k, v) in table.Where(x => !Nested(x.Value)))
            lines.Add($"{TomlKey(k)} = " + (v is JsonArray list ? "[" + string.Join(", ", list.Select(x => x!.ToJsonString(Compact))) + "]" : v!.ToJsonString(Compact)));
        foreach (var (k, v) in table.Where(x => Nested(x.Value)))
        {
            var name = prefix + TomlKey(k);
            foreach (var item in v is JsonArray many ? many.Select(x => x!.AsObject()) : new[] { v!.AsObject() })
            {
                if (v is JsonArray || item.Any(x => !Nested(x.Value)))
                {
                    lines.Add("");
                    lines.Add(v is JsonArray ? $"[[{name}]]" : $"[{name}]");
                }
                TomlTable(item, name + ".", lines);
            }
        }
    }
}

/// <summary>The little YAML editing needed here: set entries under one top-level key and leave the rest of the file alone.</summary>
public static class Yaml
{
    static string Key(string name) => "[\"']?" + Regex.Escape(name) + "[\"']?" + @"\s*:";

    static int TopKey(List<string> lines, string key) => lines.FindIndex(l => Regex.IsMatch(l, "^" + Key(key)));

    static bool Indented(string line) => line.Length == 0 || char.IsWhiteSpace(line[0]) || line[0] == '#';

    static int Depth(string line) => line.Length - line.TrimStart().Length;

    static bool Blank(string line) => line.Trim().Length == 0 || line.TrimStart().StartsWith('#');

    internal static List<string> Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').Where((l, i) => i > 0 || l.Length > 0).ToList();

    /// <summary>The value of a top-level key or of a key right under it; null when absent or empty.</summary>
    public static string? Get(string text, params string[] path)
    {
        var lines = Lines(text);
        var at = TopKey(lines, path[0]);
        if (at < 0) return null;
        if (path.Length == 1) return Value(lines[at]);
        var block = lines.Skip(at + 1).TakeWhile(Indented).Where(l => !Blank(l)).ToList();
        if (block.Count == 0) return null;
        var line = block.FirstOrDefault(l => Regex.IsMatch(l, "^ {" + Depth(block[0]) + "}" + Key(path[1])));
        return line == null ? null : Value(line);

        static string? Value(string line)
        {
            var value = line[(line.IndexOf(':') + 1)..].Trim();
            if (value.StartsWith('#')) return null;
            value = value.Length > 1 && value[0] is '"' or '\'' && value.IndexOf(value[0], 1) is var end and > 0
                ? value[1..end] : Regex.Replace(value, @"\s+#.*$", "");
            return value is "" or "null" or "~" ? null : value;
        }
    }

    public static string SetScalar(string text, string key, string value)
    {
        var lines = Lines(text);
        var at = TopKey(lines, key);
        if (at < 0) lines.Add($"{key}: {value}"); else lines[at] = $"{key}: {value}";
        return string.Join("\n", lines) + "\n";
    }

    /// <summary>Each child is given as its own lines, unindented.</summary>
    public static string Upsert(string text, string parent, List<(string Name, string[] Lines)> children)
    {
        var lines = Lines(text);
        var at = TopKey(lines, parent);
        if (at < 0) { lines.Add(parent + ":"); at = lines.Count - 1; }
        else
        {
            var inline = lines[at][(lines[at].IndexOf(':') + 1)..].Trim();
            var next = lines.Skip(at + 1).FirstOrDefault(l => !Blank(l)) ?? "";
            // a value on the same line, or a list, cannot take keyed entries
            if (inline.Length > 0 && inline is not ("{}" or "null" or "~") && !inline.StartsWith('#') || next.StartsWith("- "))
                throw new InvalidOperationException(L.T("agent.yaml", parent));
            lines[at] = parent + ":";
        }
        var end = at + 1;
        while (end < lines.Count && Indented(lines[end])) end++;
        while (end > at + 1 && (lines[end - 1].Trim().Length == 0 || lines[end - 1].StartsWith('#'))) end--;

        var block = lines.GetRange(at + 1, end - at - 1);
        var indent = block.Where(l => !Blank(l)).Select(Depth).DefaultIfEmpty(2).First();
        foreach (var (name, content) in children)
        {
            var from = block.FindIndex(l => Regex.IsMatch(l, "^ {" + indent + "}" + Key(name)));
            var fresh = content.Select(c => new string(' ', indent) + c).ToList();
            if (from < 0) { block.AddRange(fresh); continue; }
            var to = from + 1;
            while (to < block.Count && Depth(block[to]) > indent) to++;
            block.RemoveRange(from, to - from);
            block.InsertRange(from, fresh);
        }
        lines.RemoveRange(at + 1, end - at - 1);
        lines.InsertRange(at + 1, block);
        return string.Join("\n", lines) + "\n";
    }
}
