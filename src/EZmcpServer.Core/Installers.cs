using System.Diagnostics;
using System.Text;

namespace EZmcpServer.Core;

/// <summary>Something the tool can use. Nothing here is installed without the user choosing it and confirming.</summary>
public record Component(string Id, string Name, string Group, string[] Probes, string Url,
    string? Windows = null, string? Mac = null, string? Linux = null, bool AppleOnly = false,
    string GuideZh = "", string GuideEn = "")
{
    /// <summary>The install script lines for this computer; null = this platform is not covered.</summary>
    public string? Command => Unsupported ? null
        : OperatingSystem.IsWindows() ? Windows : OperatingSystem.IsMacOS() ? Mac : Linux;

    /// <summary>What happens and what the user has to do afterwards.</summary>
    public string Guide => L.Pick(GuideZh, GuideEn);

    public bool Installed => Probes.Any(p => Detector.Which(p) != null)
        || File.Exists(Installers.Marker(Id))
        || (Id == "koboldcpp" && File.Exists(Installers.KoboldExe));
    public bool Unsupported => AppleOnly && !Installers.IsAppleSilicon;

    public string Status => Installed ? L.T("inst.yes") : Unsupported ? L.T("inst.unsupported") : Command == null && !SetupFiles.Can(this) ? L.T("inst.manual") : L.T("inst.no");
}

public static class Installers
{
    public static bool IsAppleSilicon => OperatingSystem.IsMacOS() &&
        System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64;

    /// <summary>Written by the script for things that are not visible on PATH (e.g. installed inside WSL).</summary>
    public static string Marker(string id) => Path.Combine(Settings.Dir, "installed", id);

    public static string KoboldExe => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "KoboldCpp", "koboldcpp.exe");

    static string Winget(string id) => $"winget install --id {id} -e";

    // ---- script bodies (constants only: nothing typed by the user or fetched from a server is spliced in) ----

    static readonly string Kobold = string.Join("\n",
        "$dir = Join-Path $env:LOCALAPPDATA 'Programs\\KoboldCpp'",
        "New-Item -ItemType Directory -Force $dir | Out-Null",
        "$asset = if (Get-Command nvidia-smi -ErrorAction SilentlyContinue) { 'koboldcpp.exe' } else { 'koboldcpp-nocuda.exe' }",
        "curl.exe -fL --retry 3 -o \"$dir\\koboldcpp.part\" \"https://github.com/LostRuins/koboldcpp/releases/latest/download/$asset\"",
        "if ($LASTEXITCODE -eq 0) { Move-Item -Force \"$dir\\koboldcpp.part\" \"$dir\\koboldcpp.exe\" }");

    // the vendor's documented installer, saved to disk first so it can be read, then run
    static readonly string StrataWin = string.Join("\n",
        "$file = Join-Path $env:TEMP 'strata-install.ps1'",
        "curl.exe -fL --retry 3 -o $file 'https://github.com/Niko1221/Strata/releases/latest/download/install.ps1'",
        "if ($LASTEXITCODE -eq 0) { Invoke-Expression (Get-Content -Raw $file) }");

    static readonly string HermesWin = string.Join("\n",
        "$file = Join-Path $env:TEMP 'hermes-install.ps1'",
        "curl.exe -fL --retry 3 -o $file 'https://raw.githubusercontent.com/NousResearch/hermes-agent/main/scripts/install.ps1'",
        "if ($LASTEXITCODE -eq 0) { Invoke-Expression (Get-Content -Raw $file) }");

    const string HermesSh = "curl -fsSL https://raw.githubusercontent.com/NousResearch/hermes-agent/main/scripts/install.sh -o /tmp/hermes-install.sh && bash /tmp/hermes-install.sh";

    const string StrataSh = "curl -fsSL --connect-timeout 15 --max-time 120 https://github.com/Niko1221/Strata/releases/latest/download/install.sh -o /tmp/strata-install.sh && sh /tmp/strata-install.sh";

    static readonly string GooseWin = string.Join("\n",
        "$file = Join-Path $env:TEMP 'goose-install.ps1'",
        "curl.exe -fL --retry 3 -o $file 'https://raw.githubusercontent.com/aaif-goose/goose/main/download_cli.ps1'",
        "$env:CONFIGURE = 'false'",
        "if ($LASTEXITCODE -eq 0) { Invoke-Expression (Get-Content -Raw $file) }");

    const string GooseSh = "curl -fsSL https://github.com/aaif-goose/goose/releases/download/stable/download_cli.sh -o /tmp/goose-install.sh && CONFIGURE=false bash /tmp/goose-install.sh";

    const string UvSh = "curl -LsSf https://astral.sh/uv/install.sh | sh";
    const string UvWin = "$f = Join-Path $env:TEMP 'uv-install.ps1'; curl.exe -fL --retry 3 -o $f 'https://astral.sh/uv/install.ps1'; if ($LASTEXITCODE -eq 0) { Invoke-Expression (Get-Content -Raw $f) }";

    /// <summary>Into the home folder, so no password is needed. The checksum list names the current version.</summary>
    const string NodeLinux = "a=$(uname -m); case $a in x86_64) a=x64;; aarch64) a=arm64;; esac; b=https://nodejs.org/dist/latest-v26.x; " +
        "s=$(curl -fsSL $b/SHASUMS256.txt | grep \"  node-[^/]*-linux-$a.tar.gz$\") && f=${s##* } && d=$(mktemp -d) && cd \"$d\" && curl -fsSLO $b/$f && echo \"$s\" | sha256sum -c - && " +
        "mkdir -p \"$HOME/.local/share/ezmcp-node\" \"$HOME/.local/bin\" && tar xzf $f -C \"$HOME/.local/share/ezmcp-node\" --strip-components=1 && " +
        "ln -sf \"$HOME/.local/share/ezmcp-node/bin/node\" \"$HOME/.local/share/ezmcp-node/bin/npm\" \"$HOME/.local/share/ezmcp-node/bin/npx\" \"$HOME/.local/bin/\"";

    /// <summary>An official script that needs root: asks through the desktop's permission window, or in the terminal without a desktop.</summary>
    static string AsRoot(string url) =>
        $"f=$(mktemp) && curl -fsSL {url} -o $f && if [ $(id -u) = 0 ]; then sh $f; elif command -v pkexec >/dev/null && [ -n \"$DISPLAY$WAYLAND_DISPLAY\" ]; then pkexec sh $f; else sudo sh $f; fi";

    static string KoboldUnix(string asset) =>
        $"mkdir -p \"$HOME/.local/bin\" && curl -fsSL --retry 3 -o \"$HOME/.local/bin/koboldcpp.part\" https://github.com/LostRuins/koboldcpp/releases/latest/download/{asset} && " +
        "chmod +x \"$HOME/.local/bin/koboldcpp.part\" && mv \"$HOME/.local/bin/koboldcpp.part\" \"$HOME/.local/bin/koboldcpp\"";

    const string Codex = "npm install -g @openai/codex", Qwen = "npm install -g @qwen-code/qwen-code@latest", Cline = "npm install -g cline",
        Kilo = "npm install -g @kilocode/cli", Pi = "npm install -g --ignore-scripts @earendil-works/pi-coding-agent",
        Vibe = "uv tool install --python 3.14 mistral-vibe", Aider = "uv tool install --force --python python3.12 --with pip aider-chat@latest";

    const string NeedsNodeZh = "需要 Node.js 22 以上（沒有的話請一併勾選）。", NeedsNodeEn = "Needs Node.js 22 or newer (tick it too if missing).",
        NeedsUvZh = "需要 uv（沒有的話請一併勾選）。", NeedsUvEn = "Needs uv (tick it too if missing).";

    /// <summary>uv environment under ~/ezmcp/&lt;name&gt;, used natively on Linux and inside WSL on Windows.</summary>
    static string PyEnv(string name, string package) =>
        "command -v uv >/dev/null || [ -x $HOME/.local/bin/uv ] || curl -LsSf https://astral.sh/uv/install.sh | sh; " +
        "export PATH=$HOME/.local/bin:$PATH; " +
        $"uv venv --allow-existing --python 3.12 $HOME/ezmcp/{name} && uv pip install --python $HOME/ezmcp/{name}/bin/python {package}";

    static string InWsl(string bash) => string.Join("\n",
        "$distro = (wsl.exe -l -q) 2>$null",
        "if ($LASTEXITCODE -ne 0 -or -not $distro) {",
        "    wsl.exe --install",
        "    Write-Host __WSL__",
        "    $global:LASTEXITCODE = 1",
        "} else {",
        $"    wsl.exe -e bash -lc '{bash}'",
        "}");

    static string Quote(string s) => "'" + s.Replace("'", "''") + "'";

    public static readonly List<Component> All = new()
    {
        new("opencode", "OpenCode", "agent", new[] { "opencode" }, "https://opencode.ai", "npm install -g @opencode/cli", "npm install -g @opencode/cli", "npm install -g @opencode/cli",
            GuideZh: "需要 Node.js（沒有的話請一併勾選）。", GuideEn: "Needs Node.js (tick it too if missing)."),
        new("hermes", "Hermes Agent", "agent", new[] { "hermes" }, "https://github.com/NousResearch/hermes-agent", Windows: HermesWin, Mac: HermesSh, Linux: HermesSh,
            GuideZh: "下載並執行 Hermes 官方安裝腳本。", GuideEn: "Downloads and runs the official Hermes install script."),
        new("aider", "Aider", "agent", new[] { "aider" }, "https://aider.chat", Aider, Aider, Aider, GuideZh: NeedsUvZh, GuideEn: NeedsUvEn),
        // the npm names below are the official packages; plain "codex", "qwen" and "pi" belong to other projects
        new("codex", "Codex CLI", "agent", new[] { "codex" }, "https://github.com/openai/codex", Codex, Codex, Codex, GuideZh: NeedsNodeZh, GuideEn: NeedsNodeEn),
        new("qwen", "Qwen Code", "agent", new[] { "qwen" }, "https://github.com/QwenLM/qwen-code", Qwen, Qwen, Qwen, GuideZh: NeedsNodeZh, GuideEn: NeedsNodeEn),
        new("vibe", "Mistral Vibe", "agent", new[] { "vibe" }, "https://github.com/mistralai/mistral-vibe", Vibe, Vibe, Vibe, GuideZh: NeedsUvZh, GuideEn: NeedsUvEn),
        new("goose", "Goose", "agent", new[] { "goose" }, "https://github.com/aaif-goose/goose", Windows: GooseWin, Mac: GooseSh, Linux: GooseSh,
            GuideZh: "下載並執行 Goose 官方安裝腳本，略過它的互動設定。", GuideEn: "Downloads and runs the official Goose install script, skipping its interactive setup."),
        new("cline", "Cline CLI", "agent", new[] { "cline" }, "https://github.com/cline/cline", Cline, Cline, Cline, GuideZh: NeedsNodeZh, GuideEn: NeedsNodeEn),
        new("kilo", "Kilo Code CLI", "agent", new[] { "kilo" }, "https://github.com/Kilo-Org/kilocode", Kilo, Kilo, Kilo, GuideZh: NeedsNodeZh, GuideEn: NeedsNodeEn),
        new("pi", "Pi", "agent", new[] { "pi" }, "https://github.com/earendil-works/pi", Pi, Pi, Pi,
            GuideZh: "需要 Node.js 22.19 以上；Windows 另需 Git Bash。", GuideEn: "Needs Node.js 22.19 or newer; on Windows also Git Bash."),

        new("tailscale", "Tailscale", "base", new[] { "tailscale" }, "https://tailscale.com/download",
            "winget install --id Tailscale.Tailscale -e", "brew install --cask tailscale-app", "curl -fsSL https://tailscale.com/install.sh | sh",
            GuideZh: "只有「公開到外網」需要。安裝後請登入，並依提示啟用 Funnel。", GuideEn: "Only needed for public exposure. Sign in afterwards and enable Funnel when asked."),

        new("node", "Node.js (npx)", "base", new[] { "node" }, "https://nodejs.org", Winget("OpenJS.NodeJS.LTS"), "brew install node", NodeLinux),
        new("uv", "uv (uvx)", "base", new[] { "uvx", "uv" }, "https://docs.astral.sh/uv/", Winget("astral-sh.uv"), "brew install uv",
            UvSh),
        new("python", "Python", "base", new[] { "python", "python3" }, "https://www.python.org/downloads/", Winget("Python.Python.3.13"), "brew install python"),
        new("docker", "Docker", "base", new[] { "docker" }, "https://www.docker.com/products/docker-desktop/", Winget("Docker.DockerDesktop"), Linux: AsRoot("https://get.docker.com"),
            GuideZh: "安裝後可能要重新開機；第一次請開啟 Docker Desktop 並接受其條款。", GuideEn: "May need a reboot; open Docker Desktop once and accept its terms."),

        new("ollama", "ollama", "framework", new[] { "ollama" }, "https://ollama.com/download", Winget("Ollama.Ollama"), "brew install ollama", AsRoot("https://ollama.com/install.sh"),
            GuideZh: "安裝後 ollama 會在背景執行，可直接到模型頁下載模型。", GuideEn: "Runs in the background afterwards; download models from the Models page."),
        new("llamacpp", "llama.cpp", "framework", new[] { "llama-server" }, "https://github.com/ggml-org/llama.cpp", Winget("ggml.llamacpp"), "brew install llama.cpp",
            GuideZh: "到模型庫下載 GGUF，再到參數設定按「啟動伺服器」。", GuideEn: "Download a GGUF in the Model hub, then press Start server on the Parameters page."),
        new("lmstudio", "LM Studio", "framework", new[] { "lms" }, "https://lmstudio.ai/download", Winget("ElementLabs.LMStudio"),
            GuideZh: "請先開啟 LM Studio 一次，lms 指令才會啟用。", GuideEn: "Open LM Studio once so the lms command is set up."),
        new("vllm", "vLLM", "framework", new[] { "vllm" }, "https://docs.vllm.ai",
            Windows: InWsl(PyEnv("vllm", "vllm --torch-backend=auto")), Linux: PyEnv("vllm", "vllm --torch-backend=auto"),
            GuideZh: "Windows 會裝在 WSL 內（沒有 WSL 會先安裝，需系統管理員同意與重新開機）。下載量數 GB，需要 NVIDIA 顯卡。",
            GuideEn: "On Windows it goes into WSL (installed first if missing: admin prompt and reboot). Several GB; needs an NVIDIA card."),
        new("sglang", "SGLang", "framework", new[] { "sglang" }, "https://docs.sglang.ai",
            Windows: InWsl(PyEnv("sglang", "sglang --prerelease=allow")), Linux: PyEnv("sglang", "sglang --prerelease=allow"),
            GuideZh: "同 vLLM：Windows 裝在 WSL 內，需要 NVIDIA 顯卡。", GuideEn: "Like vLLM: inside WSL on Windows; needs an NVIDIA card."),
        new("koboldcpp", "KoboldCpp", "framework", new[] { "koboldcpp" }, "https://github.com/LostRuins/koboldcpp/releases",
            Windows: Kobold, Linux: KoboldUnix("koboldcpp-linux-x64"),
            GuideZh: "從官方 GitHub Release 下載單一執行檔到使用者資料夾，不需系統管理員。到模型庫下載 GGUF 後即可啟動。",
            GuideEn: "Downloads the single executable from the official GitHub release into your user folder. Then download a GGUF in the Model hub."),
        new("strata", "Strata", "framework", new[] { "strata" }, "https://github.com/Niko1221/Strata/releases/latest",
            Windows: StrataWin, Mac: StrataSh, Linux: StrataSh,
            GuideZh: "下載並執行 Strata 官方安裝腳本（不需系統管理員，會加入使用者 PATH）。完成後執行 strata launch，依提示選模型。",
            GuideEn: "Downloads and runs Strata's official install script (no admin; adds to your user PATH). Then run strata launch and follow the prompts."),
        new("mlxlm", "mlx-lm", "framework", new[] { "mlx_lm.server" }, "https://github.com/ml-explore/mlx-lm", Mac: "uv tool install mlx-lm", AppleOnly: true),
        new("mtplx", "mtplx", "framework", new[] { "mtplx" }, "https://github.com/youssofal/MTPLX", Mac: "brew install youssofal/mtplx/mtplx", AppleOnly: true),
        new("omlx", "oMLX", "framework", new[] { "omlx" }, "https://github.com/jundot/omlx", Mac: "brew install jundot/omlx/omlx", AppleOnly: true),
    };

    public static Component? Find(string id) => All.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static string GroupName(string g) => g switch { "base" => L.T("inst.base"), "agent" => L.T("menu.agents"), _ => L.T("inst.frameworks") };

    public static List<Component> Missing => Ordered(All.Where(c => !c.Installed && c.Command != null));

    /// <summary>Base tools first, because the others may need them.</summary>
    public static List<Component> Ordered(IEnumerable<Component> items) => items.OrderBy(c => c.Group == "base" ? 0 : c.Group == "framework" ? 1 : 2).ToList();

    /// <summary>How to install without a terminal window or questions; null when that is not possible here.
    /// Accepts the package's terms, so the user must have agreed to that first.</summary>
    public static (string File, string[] Args)? Silent(Component c)
    {
        // Docker and LM Studio need a person at their own installer, Tailscale a sign-in, and WSL installs a marker file and maybe a reboot
        if (c.Command is not { } command || c.Id is "tailscale" or "vllm" or "sglang") return null;
        var words = command.Split(' ');
        var win = OperatingSystem.IsWindows();
        if (command.Contains('\n')) return null;
        if (words[0] == "npm") return Detector.Which("npm") is { } npm ? win ? ("cmd.exe", new[] { "/c" }.Concat(words).ToArray()) : (npm, words[1..]) : null;
        if (words[0] == "uv") return Detector.Which("uv") is { } uv ? (uv, words[1..]) : null;
        if (win)
        {
            if (c.Id is "docker" or "lmstudio") return null;
            if (words[0] == "winget" && Detector.Which("winget") is { } winget)
                return (winget, words[1..].Concat(new[] { "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity" }).ToArray());
            return c.Id == "uv" ? ("powershell.exe", new[] { "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-Command", UvWin }) : null;
        }
        if (words[0] == "brew")
            return Detector.Which("brew") is { } brew ? (brew, words[1..]) : c.Id == "uv" ? ("/bin/sh", new[] { "-c", UvSh }) : null;
        return c.Id is "uv" or "node" or "ollama" or "docker" or "koboldcpp" ? ("/bin/sh", new[] { "-c", command }) : null;
    }

    /// <summary>One script for the chosen items, with a numbered heading, a result line and the next step for each.</summary>
    public static string Script(IReadOnlyList<Component> items)
    {
        var win = OperatingSystem.IsWindows();
        var sb = new StringBuilder();
        for (var i = 0; i < items.Count; i++)
        {
            var c = items[i];
            var title = $"[{i + 1}/{items.Count}] {c.Name}";
            if (win)
            {
                sb.AppendLine("Write-Host ''").AppendLine($"Write-Host {Quote(title)} -ForegroundColor Cyan");
                if (c.Guide.Length > 0) sb.AppendLine($"Write-Host {Quote(c.Guide)}");
                // pick up anything an earlier step added to PATH
                sb.AppendLine("$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')");
                sb.AppendLine("$global:LASTEXITCODE = 0");
                sb.AppendLine(c.Command!.Replace("\n", Environment.NewLine).Replace("__WSL__", Quote(L.Pick(
                    "WSL 已開始安裝。請重新開機並完成 Ubuntu 帳號設定，然後回來再執行一次本項目。",
                    "WSL setup started: reboot, create the Ubuntu user, then run this item again."))));
                sb.AppendLine("if ($LASTEXITCODE -eq 0) {");
                sb.AppendLine($"    New-Item -ItemType Directory -Force {Quote(Path.GetDirectoryName(Marker(c.Id))!)} | Out-Null");
                // PATH-visible tools are re-probed instead, so only WSL installs need a marker
                if (c.Id is "vllm" or "sglang") sb.AppendLine($"    Set-Content {Quote(Marker(c.Id))} 'ok'");
                sb.AppendLine($"    Write-Host {Quote(L.T("inst.done", c.Name))} -ForegroundColor Green");
                sb.AppendLine($"}} else {{ Write-Host {Quote(L.T("inst.retry", c.Name))} -ForegroundColor Yellow }}");
            }
            else
            {
                sb.AppendLine($"echo; echo '{title}'");
                // the venv is not on PATH, so leave the same marker the Windows script does
                var mark = c.Id is "vllm" or "sglang"
                    ? $" && mkdir -p '{Path.GetDirectoryName(Marker(c.Id))}' && echo ok > '{Marker(c.Id)}'" : "";
                sb.AppendLine(c.Command! + mark);
            }
        }
        if (win) sb.AppendLine($"Write-Host ''").AppendLine($"Write-Host {Quote(L.T("inst.path"))}");
        return sb.ToString();
    }
}

/// <summary>Writes a reviewed script to ~/.ezmcp/scripts and runs it where the user can answer its prompts.</summary>
public static class Scripts
{
    static string Save(string name, string body)
    {
        var dir = Path.Combine(Settings.Dir, "scripts");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + (OperatingSystem.IsWindows() ? ".ps1" : ".sh"));
        // BOM so Windows PowerShell reads the Chinese text correctly
        File.WriteAllText(path, body, new UTF8Encoding(OperatingSystem.IsWindows()));
        return path;
    }

    static ProcessStartInfo Shell(string path, bool keepOpen)
    {
        if (!OperatingSystem.IsWindows()) return new ProcessStartInfo("/bin/sh") { ArgumentList = { path } };
        var psi = new ProcessStartInfo("powershell.exe");
        if (keepOpen) psi.ArgumentList.Add("-NoExit");
        // RemoteSigned for this process only: scripts written locally run, the machine policy is untouched
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", path }) psi.ArgumentList.Add(a);
        return psi;
    }

    /// <summary>Run in the current console (CLI).</summary>
    public static async Task<int> RunHereAsync(string name, string body)
    {
        var psi = Shell(Save(name, body), keepOpen: false);
        psi.UseShellExecute = false;
        using var p = Process.Start(psi)!;
        await p.WaitForExitAsync();
        return p.ExitCode;
    }

    /// <summary>For the GUI: a new terminal window that runs the script. False when this desktop has none we know (copy the script then).</summary>
    public static bool OpenWindow(string name, string body)
    {
        var path = Save(name, body);
        if (OperatingSystem.IsWindows())
        {
            var psi = Shell(path, keepOpen: true);
            psi.UseShellExecute = true;
            Process.Start(psi);
            return true;
        }
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("/usr/bin/open") { ArgumentList = { "-a", "Terminal", path } });
            return true;
        }
        if (Detector.Which("x-terminal-emulator") is not { } terminal) return false;
        Process.Start(new ProcessStartInfo(terminal) { ArgumentList = { "-e", "sh", "-c", "sh \"$0\"; echo; echo Enter; read _", path } });
        return true;
    }
}
