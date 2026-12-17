using System.Text.Json;
using System.Text.Json.Serialization;

namespace EZmcpServer.Core;

public enum Category { General, Text, Image }

/// <summary>How a server can be run. Kind: npx | uvx | pip | docker.</summary>
public class InstallMethod
{
    public string Kind { get; set; } = "npx";
    public string Package { get; set; } = "";       // npm pkg / pypi pkg / docker image
    public string? Module { get; set; }              // pip: python -m <Module>
    public List<string> Args { get; set; } = new();  // extra args appended after the package
}

public class McpServerDef
{
    public string Id { get; set; } = "";
    public string NameZh { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string DescZh { get; set; } = "";
    public string DescEn { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public Category Category { get; set; } = Category.General;
    public List<string> Backends { get; set; } = new();   // e.g. ollama, mtplx, omlx
    public List<InstallMethod> Methods { get; set; } = new();
    public Dictionary<string, string> Env { get; set; } = new();
    /// <summary>True only when the package name has been checked against the official registry/docs.</summary>
    public bool Verified { get; set; }
    public bool Recommended { get; set; }

    [JsonIgnore] public string Name => L.Pick(NameZh, NameEn);
    [JsonIgnore] public string Desc => L.Pick(DescZh, DescEn);
}

public static class Catalog
{
    public static string UserCatalogPath => Path.Combine(Settings.Dir, "catalog.json");

    static string Docs => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static List<McpServerDef> BuiltIn() => new()
    {
        new()
        {
            Id = "filesystem", NameZh = "檔案系統", NameEn = "Filesystem",
            DescZh = "讓模型讀寫指定資料夾（預設：文件）。", DescEn = "Lets the model read/write a folder (default: Documents).",
            Category = Category.General, Verified = true, Recommended = true,
            Methods = { new() { Kind = "npx", Package = "@modelcontextprotocol/server-filesystem", Args = { Docs } } },
        },
        new()
        {
            Id = "memory", NameZh = "長期記憶", NameEn = "Memory",
            DescZh = "以知識圖譜保存跨對話記憶。", DescEn = "Knowledge-graph memory across conversations.",
            Category = Category.Text, Verified = true, Recommended = true,
            Methods = { new() { Kind = "npx", Package = "@modelcontextprotocol/server-memory" } },
        },
        new()
        {
            Id = "sequential-thinking", NameZh = "循序思考", NameEn = "Sequential Thinking",
            DescZh = "讓本地小模型做結構化多步推理。", DescEn = "Structured multi-step reasoning, helpful for small local models.",
            Category = Category.Text, Verified = true, Recommended = true,
            Methods = { new() { Kind = "npx", Package = "@modelcontextprotocol/server-sequential-thinking" } },
        },
        new()
        {
            Id = "fetch", NameZh = "網頁擷取", NameEn = "Fetch",
            DescZh = "抓取網頁並轉成 Markdown 供模型閱讀。", DescEn = "Fetch web pages as Markdown for the model.",
            Category = Category.Text, Verified = true, Recommended = true,
            Methods =
            {
                new() { Kind = "uvx", Package = "mcp-server-fetch" },
                new() { Kind = "pip", Package = "mcp-server-fetch", Module = "mcp_server_fetch" },
            },
        },
        new()
        {
            Id = "ollama", NameZh = "Ollama 連接器", NameEn = "Ollama connector",
            DescZh = "透過 MCP 呼叫本機 ollama 模型（需先安裝並啟動 ollama）。",
            DescEn = "Call local ollama models over MCP (ollama must be installed and running).",
            Category = Category.Text, Backends = { "ollama" }, Verified = false,
            Methods = { new() { Kind = "npx", Package = "ollama-mcp" } },
            Env = { ["OLLAMA_HOST"] = "http://127.0.0.1:11434" },
        },
        new()
        {
            Id = "comfyui", NameZh = "ComfyUI 文生圖", NameEn = "ComfyUI text-to-image",
            DescZh = "透過 ComfyUI 產生圖片（需自行執行 ComfyUI）。", DescEn = "Generate images through ComfyUI (you run ComfyUI yourself).",
            Category = Category.Image, Backends = { "comfyui" }, Verified = false,
            Methods = { new() { Kind = "npx", Package = "comfyui-mcp" } },
        },
    };

    /// <summary>Built-in entries, overridden/extended by ~/.ezmcp/catalog.json (a JSON array of server defs).</summary>
    public static List<McpServerDef> All()
    {
        var list = BuiltIn();
        try
        {
            if (File.Exists(UserCatalogPath))
            {
                var user = JsonSerializer.Deserialize<List<McpServerDef>>(File.ReadAllText(UserCatalogPath),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (user != null)
                    foreach (var u in user)
                    {
                        list.RemoveAll(x => x.Id == u.Id);
                        list.Add(u);
                    }
            }
        }
        catch { /* ignore a broken user catalog */ }
        return list;
    }

    public static McpServerDef? Find(string id) =>
        All().FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static List<McpServerDef> ByType(string type) => type.ToLowerInvariant() switch
    {
        "text" => All().Where(s => s.Category is Category.Text or Category.General).ToList(),
        "image" or "t2i" => All().Where(s => s.Category == Category.Image).ToList(),
        _ => All(),
    };

    public static List<McpServerDef> QuickSet() => All().Where(s => s.Recommended && s.Verified).ToList();
}
