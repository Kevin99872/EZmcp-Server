# EZmcp-Server v1.0.1

[English below](#english)

## 繁體中文

架本地 LLM 時，常卡在三件事：手改 MCP 的 JSON 設定檔、不確定哪個模型放得進顯示記憶體、每個框架的啟動參數都不一樣。EZmcp-Server 把這些步驟放進同一個工具，提供桌面版（Avalonia）與終端機介面，支援繁體中文與英文。

以 Apache-2.0 授權開源，提供 Windows、macOS、Linux 安裝包。

### 1.0.1 的變更

- **自動建置**：第一次開啟時會列出要安裝與設定的項目，你同意後一次完成環境、模型、伺服器與工具設定。終端機可用 `ezmcp setup`，加上 `--dry-run` 只預覽。
- **背景模型伺服器**：不必再把啟動指令貼到終端機。也可以用 `ezmcp server start`、`stop`、`status` 控制。
- **安裝元件**：多數工具可以直接在程式內安裝，並顯示進度。
- **修正 Ubuntu 26.04**：系統沒有字型快取時，桌面版一開啟就當掉。
- **修正 Windows**：解除安裝後，使用者的 PATH 會少一個結尾分號。

### 主要功能

- **開始使用清單**：檢查框架、模型與模型伺服器是否就緒，並告訴你下一步。
- **快速建置**：把推薦的 MCP 伺服器寫入 Claude Desktop、Cursor 或 `.mcp.json`。寫入前備份原檔並保留其他設定，也可以只預覽。
- **依顯示記憶體挑模型**：推薦大小合適的 ollama 模型，也可以手動指定。
- **模型庫**：搜尋 Hugging Face，顯示各版本大小與是否放得下。搜尋字詞與篩選條件會送到 huggingface.co。
- **參數設定**：依框架列出可調參數，產生啟動指令供你複製執行。可選 ollama、llama.cpp、vLLM、SGLang、LM Studio、KoboldCpp、Strata、mlx-lm、mtplx、oMLX。
- **安裝元件**：勾選缺少的工具與框架，先看過腳本，確認後才執行。
- **代理工具設定**：自動偵測 OpenCode、Codex、Qwen Code、Mistral Vibe、Goose、Cline、Kilo Code、Pi、Hermes Agent、Aider，一鍵連到本機模型。可先預覽，原檔會備份。
- **部署整合包**：產生給使用者端的 `client.zip` 與伺服器啟動腳本，連線需經過檢查金鑰的閘道，預設僅限本機。整合包內含金鑰，請當密碼保管。
- **資源監看**：查看 CPU、記憶體與 NVIDIA 顯卡用量。

### 下載與安裝

| 系統 | 檔案 | 安裝方式 |
|---|---|---|
| Windows 10 / 11（x64） | `EZmcp-Server-1.0.1-windows-x64-setup.exe` | 執行安裝程式，不需要系統管理員權限 |
| macOS 14 以上（Apple 晶片） | `EZmcp-Server-1.0.1-macos-arm64.zip` | 解壓縮後把 App 拖到「應用程式」 |
| macOS 14 以上（Intel） | `EZmcp-Server-1.0.1-macos-x64.zip` | 同上 |
| Ubuntu 22.04、Debian 12 以上（x64） | `EZmcp-Server-1.0.1-linux-x64.deb` | `sudo apt install ./EZmcp-Server-1.0.1-linux-x64.deb` |

安裝包已內含 .NET，不必另外安裝。它們沒有經過程式碼簽章，請只從這個專案的 Releases 頁面下載，並可用 `SHA256SUMS.txt` 核對：

- **Windows**：出現 SmartScreen 警告時，按「其他資訊」再按「仍要執行」。
- **macOS**：系統會擋下未經 Apple 公證的 App。確認檔案來源後，執行一次 `xattr -dr com.apple.quarantine /Applications/EZmcp-Server.app` 再開啟。

安裝後從開始功能表或應用程式清單開啟桌面版，或在終端機輸入 `ezmcp`。macOS 要先建立連結才有這個指令：`sudo ln -s /Applications/EZmcp-Server.app/Contents/MacOS/EZmcpServer.Cli /usr/local/bin/ezmcp`

第一次使用建議先看狀態，再預覽 MCP 設定，這兩個指令都不會修改 MCP 用戶端設定檔：

```
ezmcp status
ezmcp quick --dry-run
```

也可以[從原始碼執行](https://github.com/Kevin99872/EZmcp-Server#開始使用-getting-started)，需要 .NET 10 SDK。

依安裝方式，MCP 伺服器另需 Node.js、uv、Python 或 Docker。完整步驟、截圖與操作短片請見[專案網站](https://kevin99872.github.io/EZmcp-Server/)。

### 已知限制

- 每次改版都會在 Windows、macOS 15 / 26、Ubuntu 22.04 至 26.04、Debian 12 / 13 上自動測試安裝、啟動與主要指令。搭配模型與顯卡的實際使用只在 Windows 上測過。
- 自動建置會實際安裝與下載的步驟，不在自動測試範圍內。建議先預覽。
- 安裝腳本只通過語法與模擬執行測試，下載指令只做過預覽，皆尚未實際安裝驗證。
- 啟動指令的參數取自各框架 2026-12 的官方文件或原始碼，尚未在各框架上實際執行驗證。
- 代理工具設定已在 Windows 上用 ollama 實際啟動 10 個工具驗證；其他模型框架與 macOS、Linux 尚未測試。Hermes 只用模擬的 64K 上下文測過。
- 部署閘道只在本機測過，區域網路與外網（Tailscale Funnel）連線尚未實測。區域網路流量是未加密的 HTTP。
- 顯卡偵測只在 NVIDIA 與 Intel 內顯上測過；即時監看只讀取 NVIDIA。
- mlx-lm、mtplx、oMLX 僅支援 Apple Silicon。
- 目錄中的 `ollama-mcp` 與 `comfyui-mcp` 套件名稱尚未驗證（介面標示 `[!]`），快速建置不會選取。
- 模型大小為估計值。
- 自動測試只涵蓋安裝、啟動與主要指令，不包含模型框架與顯卡。

### 協助測試

最需要的是 macOS、Linux、AMD 顯卡，以及實際安裝框架的結果，成功或失敗都有幫助。請到 [Issues](https://github.com/Kevin99872/EZmcp-Server/issues) 回報，並附上：

1. 作業系統、顯卡與選用的框架
2. 執行的指令或操作的頁面
3. 預期結果與實際結果，以及錯誤訊息

貼上紀錄或設定檔前，請先移除金鑰與個人路徑，也不要附上 `client.zip`。

---

<a id="english"></a>

## English

Setting up a local LLM tends to stall on the same three things: hand-editing MCP JSON config, working out which model fits in your GPU memory, and looking up launch flags that differ for every framework. EZmcp-Server puts those steps in one tool, with a desktop app (Avalonia) and a terminal interface, in Traditional Chinese and English.

It is open source under Apache-2.0, with installers for Windows, macOS and Linux.

### What's new in 1.0.1

- **Auto setup**: the first time you open the app, it lists what it would install and configure. Once you agree, it sets up the tools, model, server and clients in one go. In a terminal, use `ezmcp setup`, or add `--dry-run` to preview.
- **Background model server**: no more pasting the launch command into a terminal. You can also use `ezmcp server start`, `stop` and `status`.
- **Component installer**: most tools can now be installed inside the app, with progress shown.
- **Ubuntu 26.04 fix**: the desktop app crashed on opening when the system had no font cache.
- **Windows fix**: uninstalling removed a trailing semicolon from the user PATH.

### Highlights

- **Getting-started checklist**: checks the framework, model and model server, then tells you the next step.
- **Quick Build**: writes the recommended MCP servers to Claude Desktop, Cursor or `.mcp.json`. It backs up the original, keeps your other settings and has a dry run.
- **Models sized to your GPU**: recommends an ollama model that fits your video memory. You can also choose one yourself.
- **Model hub**: searches Hugging Face and shows each build with its size and whether it fits. Your search words and filters are sent to huggingface.co.
- **Parameters**: lists each framework's options and builds a launch command for you to copy and run. Choose from ollama, llama.cpp, vLLM, SGLang, LM Studio, KoboldCpp, Strata, mlx-lm, mtplx and oMLX.
- **Component installer**: tick missing tools and frameworks, read the script, and run it only after you confirm.
- **Agent tool setup**: finds OpenCode, Codex, Qwen Code, Mistral Vibe, Goose, Cline, Kilo Code, Pi, Hermes Agent and Aider and points them at your local model in one step, with a preview and a backup.
- **Deploy package**: builds a `client.zip` for users and a server start script. Connections go through a gateway that checks a key, and the default is this computer only. The package contains the key, so treat it like a password.
- **Monitor**: CPU, memory and NVIDIA GPU usage.

### Download and install

| System | File | How to install |
|---|---|---|
| Windows 10 / 11 (x64) | `EZmcp-Server-1.0.1-windows-x64-setup.exe` | Run it; no administrator rights needed |
| macOS 14 or later (Apple silicon) | `EZmcp-Server-1.0.1-macos-arm64.zip` | Unzip and drag the app to Applications |
| macOS 14 or later (Intel) | `EZmcp-Server-1.0.1-macos-x64.zip` | Same as above |
| Ubuntu 22.04, Debian 12 or later (x64) | `EZmcp-Server-1.0.1-linux-x64.deb` | `sudo apt install ./EZmcp-Server-1.0.1-linux-x64.deb` |

The packages include .NET, so there is nothing else to install first. They are not code-signed: download them only from this project's Releases page, and check them against `SHA256SUMS.txt` if you like.

- **Windows**: if SmartScreen warns you, choose More info, then Run anyway.
- **macOS**: the system blocks apps that Apple has not notarized. Once you trust the file, run `xattr -dr com.apple.quarantine /Applications/EZmcp-Server.app` once, then open the app.

Open the desktop app from the Start menu or your app list, or type `ezmcp` in a terminal. On macOS, create the link for that command first: `sudo ln -s /Applications/EZmcp-Server.app/Contents/MacOS/EZmcpServer.Cli /usr/local/bin/ezmcp`

For a first look, check the status and preview the MCP config. Neither command changes your MCP client config:

```
ezmcp status
ezmcp quick --dry-run
```

You can also [run it from source](https://github.com/Kevin99872/EZmcp-Server#開始使用-getting-started) with the .NET 10 SDK.

Depending on the install method, MCP servers also need Node.js, uv, Python or Docker. The [project website](https://kevin99872.github.io/EZmcp-Server/) has the full guide, screenshots and short clips.

### Known limitations

- Every change is automatically tested on Windows, macOS 15 and 26, Ubuntu 22.04 to 26.04 and Debian 12 and 13: installing, opening the app and running the main commands. Real use with a model and a GPU has only been tested on Windows.
- The steps where auto setup really installs and downloads things are not covered by the automated tests. Preview it first.
- Install scripts have only passed syntax checks and simulated runs, and download commands have only been previewed. No real install has been verified.
- Launch command options come from each framework's docs or source as of 2026-12. The generated commands have not been run against the frameworks.
- Agent tool setup was verified on Windows by launching all 10 tools against ollama. Other frameworks, macOS and Linux are untested. Hermes was only tested with a simulated 64K context.
- The deploy gateway has only been tested locally. LAN and public (Tailscale Funnel) connections are untested. LAN traffic is plain HTTP.
- GPU detection has only been tested on NVIDIA and Intel integrated graphics; live monitoring reads NVIDIA only.
- mlx-lm, mtplx and oMLX require Apple Silicon.
- The `ollama-mcp` and `comfyui-mcp` package names in the catalog are unverified (marked `[!]`); Quick Build does not select them.
- Model sizes are estimates.
- The automated tests cover installing, opening and the main commands, not model frameworks or GPUs.

### Help test it

Results from macOS, Linux, AMD cards and real framework installs are the most useful, whether they worked or not. Please open an [issue](https://github.com/Kevin99872/EZmcp-Server/issues) with:

1. Your OS, GPU and chosen framework
2. The command you ran or the page you used
3. What you expected, what happened, and any error message

Remove keys and personal paths from logs or config before posting, and do not attach `client.zip`.
