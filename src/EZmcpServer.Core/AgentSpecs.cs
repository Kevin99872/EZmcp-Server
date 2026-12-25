using System.Text.Json.Nodes;

namespace EZmcpServer.Core;

/// <summary>An environment variable that moves a tool's config folder.</summary>
public record RootVariable(string Name, string Suffix = "", bool UnixOnly = false);

/// <summary>Where a tool keeps its config: the first variable that is set, else the default for the system.
/// {HOME}, {APPDATA} and {LOCALAPPDATA} are filled in on the machine being set up.</summary>
public record ConfigRoot(string Windows, string Unix, params RootVariable[] Variables);

/// <summary>An MCP server as the tools need it: one command line plus its environment.</summary>
public record McpCommand(string Id, string[] Command, JsonObject? Env = null);

/// <summary>What a tool is pointed at. Url may be a placeholder in a deployment package. Key is null for the local, keyless server.</summary>
public record Target(string Url, string Model, int? Context, string? Key, IReadOnlyList<McpCommand> Servers, bool OpenCodeV1 = false)
{
    /// <summary>Tools that must be told a limit would otherwise assume 128K or more and overflow a local model.</summary>
    public const int AssumedContext = 32768;

    public int Limit => Context ?? AssumedContext;
    public int Output => Math.Min(Limit / 4, 32000);
    public string KeyOrDummy => Key ?? "local";
    public string Label => Key == null ? "EZmcp (local)" : "EZmcp";
}

/// <summary>One supported tool. The Id is also its command name.</summary>
public record Agent(string Id, string Name, bool SupportsMcp, ConfigRoot Root, Func<Target, List<ConfigFile>> Files)
{
    /// <summary>Arguments and variables that start the tool on our model without touching the user's default.</summary>
    public Func<string, string> Arguments { get; init; } = _ => "";
    public Func<string, (string Name, string Value)[]> Variables { get; init; } = _ => Array.Empty<(string, string)>();

    /// <summary>Set for tools with room for only one model: (path of the model, path of its address).</summary>
    public (string[] Model, string[] Url)? OnlyModel { get; init; }

    /// <summary>Things worth knowing before use: Localizer keys, given the context length and the framework.</summary>
    public Func<Target, string, IEnumerable<string>> Notes { get; init; } = (_, _) => Array.Empty<string>();
}

/// <summary>What each open-source agent CLI needs in its config. This is the only place that knows; the deployment package ships the same edits as data.
/// Formats were checked against each project's documentation and source in December 2026; see the link on each entry.</summary>
static class AgentSpecs
{
    const string Provider = "ezmcp";
    const string KeyName = "EZMCP_API_KEY";
    const string Home = "{HOME}/";

    static Edit Set(JsonNode value, params string[] path) => new(path, value);
    static Edit Default(JsonNode value, params string[] path) => new(path, value, When.IfMissing);

    static JsonArray List(IEnumerable<string> items) => new(items.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

    /// <summary>The common shape: command, args and env, plus whatever the tool adds.</summary>
    static JsonObject Mcp(McpCommand s, params (string, JsonNode)[] more)
    {
        var o = new JsonObject { ["command"] = s.Command[0], ["args"] = List(s.Command.Skip(1)) };
        if (s.Env != null) o["env"] = s.Env.DeepClone();
        foreach (var (k, v) in more) o[k] = v;
        return o;
    }

    public static readonly List<Agent> All = new()
    {
        // https://opencode.ai/docs/config/ ; V1 and V2 keys may share a file: /docs/migrate-v1/
        new("opencode", "OpenCode", true, new(Home + ".config/opencode", Home + ".config/opencode", new RootVariable("XDG_CONFIG_HOME", "opencode")), OpenCode)
        {
            Notes = (t, _) => AssumedContext(t),
        },
        // https://learn.chatgpt.com/docs/config-file/config-advanced : a profile file leaves the user's own config alone
        new("codex", "Codex CLI", true, new(Home + ".codex", Home + ".codex", new RootVariable("CODEX_HOME")), Codex)
        {
            Arguments = _ => $"--profile {Provider}",
            Notes = (t, fw) => AssumedContext(t).Append("agent.note.responses")
                .Concat(fw == "llamacpp" ? new[] { "agent.note.codexmcp" } : Array.Empty<string>()),
        },
        // https://github.com/QwenLM/qwen-code/blob/main/docs/users/configuration/model-providers.md
        new("qwen", "Qwen Code", true, new(Home + ".qwen", Home + ".qwen", new RootVariable("QWEN_HOME")), Qwen)
        {
            Arguments = m => $"--auth-type openai --model \"{m}\"", Notes = (t, _) => AssumedContext(t),
        },
        // https://docs.mistral.ai/vibe/code/cli/configuration : config.d fragments are never written by Vibe itself
        new("vibe", "Mistral Vibe", true, new(Home + ".vibe", Home + ".vibe", new RootVariable("VIBE_HOME")), Vibe)
        {
            Arguments = _ => $"--model {Provider}", Notes = (t, _) => AssumedContext(t),
        },
        // https://github.com/aaif-goose/goose/blob/main/documentation/docs/guides/config-files.md
        new("goose", "Goose", true, new("{APPDATA}/Block/goose/config", Home + ".config/goose",
            new RootVariable("GOOSE_PATH_ROOT", "config"), new RootVariable("XDG_CONFIG_HOME", "goose", UnixOnly: true)), Goose)
        {
            Arguments = _ => "session", Variables = m => new[] { ("GOOSE_PROVIDER", "custom_" + Provider), ("GOOSE_MODEL", m) },
            Notes = (t, _) => AssumedContext(t),
        },
        // https://docs.cline.bot/getting-started/config
        new("cline", "Cline CLI", true, new(Home + ".cline/data/settings", Home + ".cline/data/settings",
            new RootVariable("CLINE_DATA_DIR", "settings"), new RootVariable("CLINE_DIR", "data/settings")), Cline)
        {
            Arguments = m => $"-P {Provider} -m \"{m}\"", Notes = (t, _) => AssumedContext(t).Append("agent.note.cline"),
        },
        // https://kilo.ai/docs/code-with-ai/platforms/cli ; kilo.json and kilo.jsonc are merged, so a commented .jsonc stays untouched
        new("kilo", "Kilo Code CLI", true, new(Home + ".config/kilo", Home + ".config/kilo", new RootVariable("XDG_CONFIG_HOME", "kilo")), Kilo)
        {
            Arguments = m => $"--model \"{Provider}/{m}\"", Notes = (t, _) => AssumedContext(t),
        },
        // https://github.com/earendil-works/pi/blob/main/packages/coding-agent/docs/models.md
        new("pi", "Pi", true, new(Home + ".pi/agent", Home + ".pi/agent", new RootVariable("PI_CODING_AGENT_DIR")), Pi)
        {
            Arguments = m => $"--model \"{Provider}/{m}\"", Notes = (t, _) => AssumedContext(t),
        },
        // https://hermesagent.com/docs/integrations/providers
        new("hermes", "Hermes Agent", true, new("{LOCALAPPDATA}/hermes", Home + ".hermes", new RootVariable("HERMES_HOME")), Hermes)
        {
            OnlyModel = (new[] { "model", "default" }, new[] { "model", "base_url" }),
            Notes = (t, _) => t.Context is >= HermesMinimum ? Array.Empty<string>() : new[] { "agent.note.hermes" },
        },
        // https://aider.chat/docs/config/aider_conf.html
        new("aider", "Aider", false, new("{HOME}", "{HOME}"), Aider)
        {
            OnlyModel = (new[] { "model" }, new[] { "openai-api-base" }),
        },
    };

    static IEnumerable<string> AssumedContext(Target t) => t.Context == null ? new[] { "agent.note.context" } : Array.Empty<string>();

    static List<ConfigFile> OpenCode(Target t)
    {
        var access = new JsonObject { ["baseURL"] = t.Url };
        if (t.Key != null) access["apiKey"] = t.Key;
        var provider = new JsonObject { ["name"] = t.Label };
        provider[t.OpenCodeV1 ? "npm" : "package"] = t.OpenCodeV1 ? "@ai-sdk/openai-compatible" : "@opencode/ai/providers/openai-compatible";
        provider[t.OpenCodeV1 ? "options" : "settings"] = access;
        provider["models"] = Models(t);

        var edits = new List<Edit>
        {
            Default("https://opencode.ai/config.json", "$schema"),
            Set(provider, t.OpenCodeV1 ? "provider" : "providers", Provider),
            Default($"{Provider}/{t.Model}", "model"),
        };
        foreach (var s in t.Servers)
        {
            var item = new JsonObject { ["type"] = "local", ["command"] = List(s.Command) };
            if (t.OpenCodeV1) item["enabled"] = true;
            if (s.Env != null) item["environment"] = s.Env.DeepClone();
            edits.Add(t.OpenCodeV1 ? Set(item, "mcp", s.Id) : Set(item, "mcp", "servers", s.Id));
        }
        // a .jsonc file may hold comments that rewriting would destroy
        return new() { new("opencode.json", "json", edits, Blocker: "opencode.jsonc") };
    }

    static JsonObject Models(Target t) => new()
    {
        [t.Model] = new JsonObject { ["name"] = t.Model, ["limit"] = new JsonObject { ["context"] = t.Limit, ["output"] = t.Output } },
    };

    static List<ConfigFile> Codex(Target t)
    {
        var provider = new JsonObject { ["name"] = t.Label, ["base_url"] = t.Url, ["wire_api"] = "responses" };
        if (t.Key != null) provider["experimental_bearer_token"] = t.Key;
        var edits = new List<Edit>
        {
            Set(t.Model, "model"), Set(Provider, "model_provider"), Set(t.Limit, "model_context_window"),
            Set("disabled", "web_search"),      // otherwise Codex offers OpenAI's hosted search to the local server
            Set(new JsonObject { [Provider] = provider }, "model_providers"),
        };
        var servers = new JsonObject();
        foreach (var s in t.Servers) servers[s.Id] = Mcp(s, ("startup_timeout_sec", 60), ("tool_timeout_sec", 300));
        if (servers.Count > 0) edits.Add(Set(servers, "mcp_servers"));
        return new() { new($"{Provider}.config.toml", "toml", edits) };
    }

    static List<ConfigFile> Qwen(Target t)
    {
        var model = new JsonObject
        {
            ["id"] = t.Model, ["name"] = $"{t.Model} - {t.Label}", ["envKey"] = KeyName, ["baseUrl"] = t.Url,
            ["generationConfig"] = new JsonObject
            {
                ["contextWindowSize"] = t.Limit, ["samplingParams"] = new JsonObject { ["max_tokens"] = t.Output },
            },
        };
        var chosen = new[] { new[] { "security", "auth", "selectedType" }, new[] { "model", "name" } };
        var edits = new List<Edit>
        {
            new(new[] { "$version" }, 4, When.NewFile),         // an older file is migrated by Qwen Code itself
            Set(t.KeyOrDummy, "env", KeyName),                  // a value is required even when the server needs none
            new(new[] { "modelProviders", "openai" }, model, Match: new JsonObject { ["envKey"] = KeyName }),
            new(chosen[0], "openai", Unless: chosen), new(chosen[1], t.Model, Unless: chosen),
        };
        edits.AddRange(t.Servers.Select(s => Set(Mcp(s, ("discoveryTimeoutMs", 60000)), "mcpServers", s.Id)));
        return new() { new("settings.json", "json", edits) };
    }

    static List<ConfigFile> Vibe(Target t)
    {
        var provider = new JsonObject { ["name"] = Provider, ["api_base"] = t.Url, ["api_style"] = "openai", ["backend"] = "generic" };
        if (t.Key != null) provider["api_key_env_var"] = KeyName;
        var edits = new List<Edit>
        {
            // --model alone is not enough: Vibe first asks for the key of its default provider. Someone with a config.toml has made that choice
            new(new[] { "active_model" }, Provider, UnlessFile: "config.toml"),
            Set(new JsonArray(provider), "providers"),
            Set(new JsonArray(new JsonObject { ["name"] = t.Model, ["provider"] = Provider, ["alias"] = Provider, ["max_context_length"] = t.Limit }), "models"),
        };
        var servers = t.Servers.Select(s =>
        {
            var item = Mcp(s, ("name", s.Id), ("transport", "stdio"), ("startup_timeout_sec", 60));
            return (JsonNode)item;
        }).ToArray();
        if (servers.Length > 0) edits.Add(Set(new JsonArray(servers), "mcp_servers"));
        var files = new List<ConfigFile> { new($"config.d/{Provider}.toml", "toml", edits) };
        if (t.Key != null) files.Add(new(".env", "env", new() { Set(t.Key, KeyName) }));
        return files;
    }

    static List<ConfigFile> Goose(Target t)
    {
        const string id = "custom_" + Provider;
        var definition = new List<Edit>
        {
            Set(id, "name"), Set("openai", "engine"), Set(t.Label, "display_name"), Set("", "api_key_env"), Set(false, "requires_auth"),
            Set(t.Url, "base_url"), Set(new JsonArray(new JsonObject { ["name"] = t.Model, ["context_limit"] = t.Limit }), "models"),
            Set(true, "supports_streaming"),
        };
        // Goose reads keys only from variables or the system keyring; a header keeps the setup in one file
        if (t.Key != null) definition.Add(Set(new JsonObject { ["Authorization"] = "Bearer " + t.Key }, "headers"));

        var edits = new List<Edit>
        {
            // GOOSE_PROVIDER is the older way to store the user's default
            new(new[] { "active_provider" }, id, When.IfMissing, Unless: new[] { new[] { "GOOSE_PROVIDER" } }),
            Set(new JsonObject { ["enabled"] = true, ["model"] = t.Model, ["configured"] = true }, "providers", id),
        };
        foreach (var s in t.Servers)
        {
            var item = new JsonObject
            {
                ["type"] = "stdio", ["name"] = s.Id, ["enabled"] = true, ["cmd"] = s.Command[0], ["args"] = List(s.Command.Skip(1)), ["timeout"] = 300,
            };
            if (s.Env != null) item["envs"] = s.Env.DeepClone();
            edits.Add(Set(item, "extensions", s.Id));
        }
        // the definition comes first: config.yaml refers to it
        return new() { new($"custom_providers/{id}.json", "json", definition), new("config.yaml", "yaml", edits) };
    }

    static List<ConfigFile> Cline(Target t)
    {
        var settings = new JsonObject
        {
            ["provider"] = Provider, ["model"] = t.Model, ["baseUrl"] = t.Url, ["contextWindow"] = t.Limit, ["maxTokens"] = t.Output,
        };
        if (t.Key != null) settings["apiKey"] = t.Key;
        var entry = new JsonObject
        {
            ["settings"] = settings, ["updatedAt"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), ["tokenSource"] = "manual",
        };
        var files = new List<ConfigFile>
        {
            new("providers.json", "json", new()
            {
                Default(1, "version"), Default(new JsonObject(), "modes"),
                Set(entry, "providers", Provider), Default(Provider, "lastUsedProvider"),
            }),
        };
        if (t.Servers.Count > 0)
            files.Add(new("cline_mcp_settings.json", "json", t.Servers.Select(s => Set(Mcp(s, ("disabled", false), ("timeout", 300)), "mcpServers", s.Id)).ToList()));
        return files;
    }

    static List<ConfigFile> Kilo(Target t)
    {
        var provider = new JsonObject
        {
            ["npm"] = "@ai-sdk/openai-compatible", ["name"] = t.Label,
            ["options"] = new JsonObject { ["baseURL"] = t.Url, ["apiKey"] = t.KeyOrDummy }, ["models"] = Models(t),
        };
        var edits = new List<Edit>
        {
            Default("https://app.kilo.ai/config.json", "$schema"), Set(provider, "provider", Provider), Default($"{Provider}/{t.Model}", "model"),
        };
        foreach (var s in t.Servers)
        {
            var item = new JsonObject { ["type"] = "local", ["command"] = List(s.Command), ["enabled"] = true, ["timeout"] = 60000 };
            if (s.Env != null) item["environment"] = s.Env.DeepClone();
            edits.Add(Set(item, "mcp", s.Id));
        }
        return new() { new("kilo.json", "json", edits) };
    }

    static List<ConfigFile> Pi(Target t)
    {
        var provider = new JsonObject
        {
            ["name"] = t.Label, ["baseUrl"] = t.Url, ["api"] = "openai-completions", ["apiKey"] = t.KeyOrDummy,
            ["models"] = new JsonArray(new JsonObject { ["id"] = t.Model, ["contextWindow"] = t.Limit, ["maxTokens"] = t.Output }),
        };
        var chosen = new[] { new[] { "defaultProvider" }, new[] { "defaultModel" } };
        var files = new List<ConfigFile>
        {
            new("models.json", "json", new() { Set(provider, "providers", Provider) }),
            new("settings.json", "json", new() { new(chosen[0], Provider, Unless: chosen), new(chosen[1], t.Model, Unless: chosen) }),
        };
        if (t.Servers.Count > 0) files.Add(new("mcp.json", "json", t.Servers.Select(s => Set(Mcp(s), "mcpServers", s.Id)).ToList()));
        return files;
    }

    const int HermesMinimum = 64000;

    static List<ConfigFile> Hermes(Target t)
    {
        var edits = new List<Edit> { Set(t.Model, "model", "default"), Set("custom", "model", "provider"), Set(t.Url, "model", "base_url") };
        if (t.Key != null) edits.Add(Set(t.Key, "model", "api_key"));
        // Hermes refuses to start when told less than its minimum; without the line (null removes it) it asks the server
        edits.Add(new(new[] { "model", "context_length" }, t.Context is >= HermesMinimum ? t.Context : null));
        // Hermes finds npx.cmd by itself. The Store version puts its own npx first, and Windows denies running that one through cmd;
        // the first start downloads the server, which can take longer than Hermes' usual limit
        edits.AddRange(t.Servers.Select(s => Set(Mcp(s with { Command = s.Command is ["cmd", "/c", .. var direct] ? direct : s.Command },
            ("connect_timeout", 120)), "mcp_servers", s.Id)));
        return new() { new("config.yaml", "yaml", edits) };
    }

    static List<ConfigFile> Aider(Target t) => new()
    {
        new(".aider.conf.yml", "yaml", new()
        {
            Set(t.Url, "openai-api-base"),
            // locally any key works, so theirs stays; a deployed server's key goes with its address
            new(new[] { "openai-api-key" }, t.KeyOrDummy, t.Key == null ? When.IfMissing : When.Always),
            Set("openai/" + t.Model, "model"),
        }),
    };
}
