namespace EZmcpServer.Core;

/// <summary>Files shipped inside the client package. The script needs only Python's standard library.</summary>
static class DeployScripts
{
    public const string Cmd = """
        @echo off
        cd /d "%~dp0"
        where uv >nul 2>nul && (uv run --no-project deploy.py %* & goto end)
        where py >nul 2>nul && (py -3 deploy.py %* & goto end)
        python -c "" >nul 2>nul && (python deploy.py %* & goto end)
        echo Python or uv is required: winget install --id astral-sh.uv -e
        :end
        pause
        """;

    public const string Shell = """
        #!/bin/sh
        cd "$(dirname "$0")" || exit 1
        if command -v python3 >/dev/null 2>&1; then exec python3 deploy.py "$@"; fi
        if command -v uv >/dev/null 2>&1; then exec uv run --no-project deploy.py "$@"; fi
        case "${LC_ALL:-${LANG:-}}" in zh*) echo "需要 python3 或 uv" ;; *) echo "python3 or uv is required" ;; esac; exit 1
        """;

    public const string Readme = """
        EZmcp 使用者端整合包 / client package

        Windows: 解壓縮後雙擊 deploy.cmd        (unzip, then double-click deploy.cmd)
        macOS / Linux: sh deploy.sh
        只預覽 preview only: deploy.cmd --dry-run

        config.json 內含連線金鑰，請當作密碼保管，只交給要使用這台伺服器的人。
        config.json holds the access key. Treat it like a password.
        """;

    public const string Python = """"
        """Point the local agent tools at the EZmcp server. Only the entries below are touched; old files are backed up."""
        import json, os, re, shutil, subprocess, sys, time, urllib.request

        HERE = os.path.dirname(os.path.abspath(__file__))
        HOME = os.path.expanduser("~")
        WIN = os.name == "nt"
        DRY = "--dry-run" in sys.argv
        CFG = json.load(open(os.path.join(HERE, "config.json"), encoding="utf-8"))
        if "--url" in sys.argv:
            CFG["baseUrl"] = sys.argv[sys.argv.index("--url") + 1]


        def chinese():
            """Chinese systems get Chinese, every other language gets English."""
            if "--lang" in sys.argv:
                return sys.argv[sys.argv.index("--lang") + 1].lower().startswith("zh")
            try:
                if WIN:
                    import ctypes
                    return (ctypes.windll.kernel32.GetUserDefaultUILanguage() & 0x3FF) == 0x04
                for name in ("LC_ALL", "LC_MESSAGES", "LANG"):
                    value = os.environ.get(name)
                    if value and value.split(".")[0] not in ("C", "POSIX"):
                        return value.lower().startswith("zh")
                if sys.platform == "darwin":
                    out = subprocess.run(["defaults", "read", "-g", "AppleLanguages"], capture_output=True, text=True, timeout=5).stdout
                    first = re.search(r"[A-Za-z]{2,}", out)
                    return bool(first) and first.group(0).lower() == "zh"
            except Exception:
                pass
            return False


        ZH = chinese()
        if hasattr(sys.stdout, "reconfigure"):
            sys.stdout.reconfigure(errors="replace")


        def say(zh, en):
            return zh if ZH else en


        def read(path):
            return open(path, encoding="utf-8-sig").read() if os.path.exists(path) else None


        def write(path, text):
            if DRY:
                print(say("預計寫入", "would write"), path)
                return
            os.makedirs(os.path.dirname(path), exist_ok=True)
            if os.path.exists(path):
                shutil.copy2(path, path + ".bak-" + time.strftime("%Y%m%d-%H%M%S") + "-%03d" % (int(time.time() * 1000) % 1000))
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(text)
            if not WIN:
                os.chmod(path, 0o600)
            print(say("已寫入", "wrote"), path)


        def command(args):
            args = [a.replace("{DOCS}", os.path.join(HOME, "Documents").replace("\\", "/")) for a in args]
            return ["cmd", "/c"] + args if WIN and args[0] == "npx" else args


        def opencode_is_v1():
            exe = shutil.which("opencode")
            if not exe:
                return False
            try:
                out = subprocess.run([exe, "--version"], capture_output=True, text=True, timeout=20).stdout
            except Exception:
                return False
            return out.strip().startswith("1.")


        def child(node, key):
            if not isinstance(node.get(key), dict):
                node[key] = {}
            return node[key]


        def opencode():
            folder = os.path.join(HOME, ".config", "opencode")
            path = os.path.join(folder, "opencode.json")
            if os.path.exists(path + "c"):
                raise RuntimeError(say("偵測到 opencode.jsonc（可能含註解），請手動合併", "opencode.jsonc found (may hold comments): merge by hand"))
            root = json.loads(read(path) or "{}")
            v1 = opencode_is_v1()
            root.setdefault("$schema", "https://opencode.ai/config.json")
            model = {"name": CFG["model"]}
            if CFG["context"]:
                model["limit"] = {"context": CFG["context"], "output": min(CFG["context"] // 4, 32000)}
            access = {"baseURL": CFG["baseUrl"], "apiKey": CFG["apiKey"]}
            provider = {"name": "EZmcp", "models": {CFG["model"]: model}}
            if v1:
                provider.update(npm="@ai-sdk/openai-compatible", options=access)
            else:
                provider.update(package="@opencode/ai/providers/openai-compatible", settings=access)
            child(root, "provider" if v1 else "providers")["ezmcp"] = provider
            root.setdefault("model", "ezmcp/" + CFG["model"])
            for name, args in CFG["mcp"].items():
                servers = child(root, "mcp") if v1 else child(child(root, "mcp"), "servers")
                servers[name] = {"type": "local", "command": command(args), **({"enabled": True} if v1 else {})}
            write(path, json.dumps(root, indent=2, ensure_ascii=False) + "\n")


        def upsert(text, parent, children):
            """Set entries under one top-level YAML key, leaving the rest of the file alone."""
            lines = text.replace("\r\n", "\n").rstrip("\n").split("\n") if text else []
            at = next((i for i, l in enumerate(lines) if re.match(re.escape(parent) + r"\s*:", l)), None)
            if at is None:
                lines.append(parent + ":")
                at = len(lines) - 1
            else:
                inline = lines[at].split(":", 1)[1].strip()
                if inline and inline not in ("{}", "null", "~") and not inline.startswith("#"):
                    raise RuntimeError(say("現有的 %s 寫法無法安全合併", "cannot merge the existing '%s' entry safely") % parent)
                lines[at] = parent + ":"
            end = at + 1
            while end < len(lines) and (not lines[end] or lines[end][0] in " \t#"):
                end += 1
            while end > at + 1 and (not lines[end - 1].strip() or lines[end - 1].startswith("#")):
                end -= 1
            block = lines[at + 1:end]
            depth = lambda l: len(l) - len(l.lstrip())
            indent = next((depth(l) for l in block if l.strip() and not l.lstrip().startswith("#")), 2)
            for name, content in children:
                fresh = [" " * indent + c for c in content]
                start = next((i for i, l in enumerate(block) if re.match(" {%d}%s\\s*:" % (indent, re.escape(name)), l)), None)
                if start is None:
                    block += fresh
                    continue
                stop = start + 1
                while stop < len(block) and depth(block[stop]) > indent:
                    stop += 1
                block[start:stop] = fresh
            lines[at + 1:end] = block
            return "\n".join(lines) + "\n"


        def hermes():
            home = os.environ.get("HERMES_HOME") or (os.path.join(os.environ["LOCALAPPDATA"], "hermes") if WIN else os.path.join(HOME, ".hermes"))
            path = os.path.join(home, "config.yaml")
            entries = [("default", CFG["model"]), ("provider", "custom"), ("base_url", CFG["baseUrl"]), ("api_key", CFG["apiKey"])]
            if CFG["context"]:
                entries.append(("context_length", CFG["context"]))
            text = upsert(read(path), "model", [(k, ["%s: %s" % (k, json.dumps(v))]) for k, v in entries])
            if CFG["mcp"]:
                servers = []
                for name, args in CFG["mcp"].items():
                    cmd = command(args)
                    servers.append((name, [name + ":", "  command: " + json.dumps(cmd[0]), "  args: " + json.dumps(cmd[1:])]))
                text = upsert(text, "mcp_servers", servers)
            write(path, text)


        def aider():
            path = os.path.join(HOME, ".aider.conf.yml")
            lines = (read(path) or "").replace("\r\n", "\n").rstrip("\n").split("\n")
            lines = [l for l in lines if l]
            # the key belongs to this server, so it replaces the one that went with the old address
            for key, value in (("openai-api-base", CFG["baseUrl"]), ("openai-api-key", CFG["apiKey"]), ("model", "openai/" + CFG["model"])):
                lines = [l for l in lines if not re.match(key + r"\s*:", l)] + ["%s: %s" % (key, json.dumps(value))]
            write(path, "\n".join(lines) + "\n")


        failed = False
        for agent in CFG["agents"]:
            try:
                {"opencode": opencode, "hermes": hermes, "aider": aider}[agent]()
            except Exception as ex:
                failed = True
                print(say("%s：未變更（%s）", "%s: not changed (%s)") % (agent, ex))
        try:
            request = urllib.request.Request(CFG["baseUrl"] + "/models", headers={"Authorization": "Bearer " + CFG["apiKey"]})
            urllib.request.urlopen(request, timeout=5).read()
            print(say("伺服器連線正常：", "server reachable:"), CFG["baseUrl"])
        except Exception as ex:
            print(say("目前連不到伺服器：", "server not reachable yet:"), CFG["baseUrl"], "(%s)" % ex)
        sys.exit(1 if failed else 0)
        """";
}
