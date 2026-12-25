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
        只設定偵測到的工具；全部寫入請加 --all   (only tools found here are set up; --all writes every config)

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
            real = os.path.realpath(path)
            # swapped in one step: some tools drop every setting when they catch a half-written file
            with open(real + ".ezmcp-tmp", "w", encoding="utf-8", newline="\n") as f:
                f.write(text)
            if not WIN:
                os.chmod(real + ".ezmcp-tmp", 0o600)
            os.replace(real + ".ezmcp-tmp", real)
            print(say("已寫入", "wrote"), path)


        def fill(value):
            """Put this computer's folders and the server's address into the prepared entries."""
            if isinstance(value, dict):
                return {k: fill(v) for k, v in value.items()}
            if isinstance(value, list):
                return [fill(v) for v in value]
            if isinstance(value, str):
                documents = os.path.join(HOME, "Documents").replace("\\", "/")
                return value.replace("{URL}", CFG["baseUrl"]).replace("{KEY}", CFG["apiKey"]).replace("{DOCS}", documents)
            return value


        def folder(agent):
            for v in agent["variables"]:
                if os.environ.get(v["name"]) and not (WIN and v["unixOnly"]):
                    return os.path.normpath(os.path.join(os.environ[v["name"]], v["suffix"]))
            path = agent["root"]["windows" if WIN else "unix"].replace("{HOME}", HOME)
            for name in ("APPDATA", "LOCALAPPDATA"):
                path = path.replace("{%s}" % name, os.environ.get(name, ""))
            return os.path.normpath(path)


        def installed(agent, files):
            if shutil.which(agent["id"]):
                return True
            # Aider keeps its file directly in the home folder, so the folder itself says nothing
            if agent["root"]["unix"] == "{HOME}":
                return any(os.path.exists(os.path.join(folder(agent), f["name"])) for f in files)
            return os.path.isdir(folder(agent))


        def opencode_is_v1():
            exe = shutil.which("opencode")
            if not exe:
                return False
            try:
                out = subprocess.run([exe, "--version"], capture_output=True, text=True, timeout=20).stdout
            except Exception:
                return False
            return out.strip().startswith("1.")


        def unsafe(key):
            return RuntimeError(say("現有的 %s 寫法無法安全合併", "cannot merge the existing '%s' entry safely") % key)


        # ---- JSON ----

        def find(node, path):
            for key in path:
                node = node.get(key) if isinstance(node, dict) else None
            return node


        def set_json(root, edit):
            *parents, last = edit["path"]
            for key in parents:
                if root.get(key) is None:
                    root[key] = {}
                root = root[key]
                if not isinstance(root, dict):
                    raise unsafe(key)
            match = edit.get("match")
            if not match:
                root[last] = edit["value"]
                return
            if root.get(last) is None:
                root[last] = []
            if not isinstance(root[last], list):
                raise unsafe(last)
            root[last] = [i for i in root[last] if not (isinstance(i, dict) and all(i.get(k) == v for k, v in match.items()))] + [edit["value"]]


        # ---- YAML: set entries under one top-level key, leaving the rest of the file alone ----

        def split(text):
            text = (text or "").replace("\r\n", "\n").rstrip("\n")
            return text.split("\n") if text else []


        def dump(value):
            return json.dumps(value, ensure_ascii=False)


        def yaml_key(name):
            return "[\"']?" + re.escape(name) + "[\"']?\\s*:"


        def depth(line):
            return len(line) - len(line.lstrip())


        def blank(line):
            return not line.strip() or line.lstrip().startswith("#")


        def top(lines, key):
            return next((i for i, l in enumerate(lines) if re.match(yaml_key(key), l)), None)


        def section(lines, at):
            end = at + 1
            while end < len(lines) and (not lines[end] or lines[end][0] in " \t#"):
                end += 1
            while end > at + 1 and (not lines[end - 1].strip() or lines[end - 1].startswith("#")):
                end -= 1
            return end


        def get_yaml(text, path):
            lines = split(text)
            at = top(lines, path[0])
            if at is None:
                return None
            line = lines[at]
            if len(path) == 2:
                block = [l for l in lines[at + 1:section(lines, at)] if not blank(l)]
                line = next((l for l in block if re.match(" {%d}%s" % (depth(block[0]), yaml_key(path[1])), l)), None)
                if line is None:
                    return None
            value = re.sub(r"(^|\s+)#.*$", "", line.split(":", 1)[1].strip())
            return None if value in ("", "null", "~", '""', "''") else value.strip("\"'")


        def yaml_lines(key, value):
            name = key if re.match(r"[A-Za-z_][\w-]*$", key) else dump(key)
            if not isinstance(value, dict) or not value:
                return ["%s: %s" % (name, dump(value))]
            return [name + ":"] + ["  " + line for k, v in value.items() for line in yaml_lines(k, v)]


        def set_yaml(text, path, value):
            lines = split(text)
            at = top(lines, path[0])
            if len(path) == 1:
                if at is None:
                    lines.append("")
                    at = len(lines) - 1
                lines[at] = "%s: %s" % (path[0], dump(value))
                return "\n".join(lines) + "\n"
            if at is None:
                if value is None:
                    return text
                lines.append(path[0] + ":")
                at = len(lines) - 1
            else:
                inline = lines[at].split(":", 1)[1].strip()
                following = next((l for l in lines[at + 1:] if not blank(l)), "")
                if (inline and inline not in ("{}", "null", "~") and not inline.startswith("#")) or following.startswith("- "):
                    raise unsafe(path[0])
                lines[at] = path[0] + ":"
            end = section(lines, at)
            block = lines[at + 1:end]
            indent = next((depth(l) for l in block if not blank(l)), 2)
            fresh = [] if value is None else [" " * indent + l for l in yaml_lines(path[1], value)]
            start = next((i for i, l in enumerate(block) if re.match(" {%d}%s" % (indent, yaml_key(path[1])), l)), None)
            if start is None:
                block += fresh
            else:
                stop = start + 1
                while stop < len(block) and depth(block[stop]) > indent:
                    stop += 1
                block[start:stop] = fresh
            lines[at + 1:end] = block
            return "\n".join(lines) + "\n"


        # ---- TOML: these files belong to EZmcp alone and are written whole ----

        def nested(value):
            return isinstance(value, dict) or (isinstance(value, list) and bool(value) and isinstance(value[0], dict))


        def toml(table, prefix=""):
            name = lambda k: k if re.match(r"[A-Za-z0-9_-]+$", k) else dump(k)
            lines = ["%s = %s" % (name(k), dump(v)) for k, v in table.items() if not nested(v)]
            for k, v in table.items():
                if nested(v):
                    for item in v if isinstance(v, list) else [v]:
                        if isinstance(v, list) or any(not nested(x) for x in item.values()):
                            lines += ["", ("[[%s]]" if isinstance(v, list) else "[%s]") % (prefix + name(k))]
                        lines += toml(item, prefix + name(k) + ".")
            return lines


        def merge(old, spec):
            """The new text of one config file; raises when the old one cannot be merged safely."""
            old = old if old and old.strip() else None
            kind, edits = spec["format"], fill(spec["edits"])
            if kind == "toml":
                table = {e["path"][0]: e["value"] for e in edits}
                return "\n".join(["# Written by EZmcp and replaced on the next setup."] + toml(table)) + "\n"
            if kind == "env":
                lines = split(old)
                for e in edits:
                    lines = [l for l in lines if not re.match(r"\s*(export\s+)?%s\s*=" % re.escape(e["path"][0]), l)] + [e["path"][0] + "=" + e["value"]]
                return "\n".join(lines) + "\n"
            root = json.loads(old or "{}") if kind == "json" else None
            if kind == "json" and not isinstance(root, dict):
                raise unsafe(spec["name"])
            has = lambda path: (find(root, path) if kind == "json" else get_yaml(old, path)) is not None
            edits = [e for e in edits if not (e["when"] == "NewFile" and old) and not (e["when"] == "IfMissing" and has(e["path"]))
                     and not any(has(p) for p in e.get("unless") or [])]
            if kind == "json":
                for e in edits:
                    set_json(root, e)
                return json.dumps(root, indent=2, ensure_ascii=False) + "\n"
            for e in sorted(edits, key=lambda e: len(e["path"])):
                old = set_yaml(old or "", e["path"], e["value"])
            return old


        def setup(agent, files):
            base = folder(agent)
            ready = []
            for spec in files:
                path = os.path.normpath(os.path.join(base, spec["name"]))
                if spec.get("blocker") and os.path.exists(os.path.join(base, spec["blocker"])):
                    raise RuntimeError(say("偵測到 %s（可能含註解），請手動合併", "%s found (may hold comments): merge by hand") % spec["blocker"])
                old = read(path)
                only = agent.get("onlyModel")
                if only and old and get_yaml(old, only["url"]) != CFG["baseUrl"] and get_yaml(old, only["model"]):
                    print(say("  取代原本的預設模型：", "  replaces the default model:"), get_yaml(old, only["model"]))
                edits = [e for e in spec["edits"] if not e.get("unlessFile") or not os.path.exists(os.path.join(base, e["unlessFile"]))
                     or "\n%s = " % e["path"][0] in (old or "")]
                ready.append((path, merge(old, dict(spec, edits=edits))))
            # nothing is written until every file of the tool could be merged
            for path, text in ready:
                write(path, text)


        failed = False
        found = 0
        for agent in CFG["agents"]:
            system = "windows" if WIN else "unix"
            files = agent["files"][system]
            if "--all" not in sys.argv and not installed(agent, files):
                print(say("%s：未偵測到，略過", "%s: not found, skipped") % agent["name"])
                continue
            found += 1
            print(agent["name"])
            try:
                if agent["id"] == "opencode" and opencode_is_v1():
                    files = agent["files"][system + "V1"]
                setup(agent, files)
            except Exception as ex:
                failed = True
                print(say("%s：未變更（%s）", "%s: not changed (%s)") % (agent["name"], ex))
        if not found:
            failed = True
            print(say("沒有偵測到支援的工具。安裝後再執行一次，或加上 --all 全部寫入。", "No supported tool found. Install one and run this again, or add --all to write every config."))
        try:
            request = urllib.request.Request(CFG["baseUrl"] + "/models", headers={"Authorization": "Bearer " + CFG["apiKey"]})
            urllib.request.urlopen(request, timeout=5).read()
            print(say("伺服器連線正常：", "server reachable:"), CFG["baseUrl"])
        except Exception as ex:
            print(say("目前連不到伺服器：", "server not reachable yet:"), CFG["baseUrl"], "(%s)" % ex)
        sys.exit(1 if failed else 0)
        """";
}
