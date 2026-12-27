<p align="center"><img src="assets/icon-256.png" width="120" alt="EZmcp-Server icon"></p>

<h1 align="center">EZmcp-Server</h1>

<p align="center">
簡易安裝、設定現有 MCP 伺服器的工具，聚焦本地 LLM（ollama / mtplx / oMLX）。中文 / English。<br>
An easy installer for existing MCP servers, focused on local LLM tooling. Ships as a desktop GUI and a terminal UI.
</p>

## 畫面 Screenshots

### 桌面版 GUI（Avalonia）

| 快速建置 Quick Build | 詳細建置 > 文字生成 Text Generation |
|---|---|
| ![快速建置](docs/screenshots/gui-quick.png) | ![文字生成](docs/screenshots/gui-text.png) |
| **模型 Models** | **優化 Optimize** |
| ![模型](docs/screenshots/gui-models.png) | ![優化](docs/screenshots/gui-optimize.png) |
| **模型庫 Model hub** | **參數設定 Parameters** |
| ![模型庫](docs/screenshots/gui-hub.png) | ![參數設定](docs/screenshots/gui-params.png) |
| **設定 > 安裝元件 Components** | |
| ![安裝元件](docs/screenshots/gui-install.png) | |
| **代理工具 Agents** | **資源監看 Monitor** |
| ![代理工具](docs/screenshots/gui-agents.png) | ![資源監看](docs/screenshots/gui-monitor.png) |
| **部署整合包 Deploy** | |
| ![部署整合包](docs/screenshots/gui-deploy.png) | |
| **設定 > 主題 Theme** | **設定 > 語言 Language** |
| ![主題](docs/screenshots/gui-theme.png) | ![語言](docs/screenshots/gui-language.png) |

### 終端機版 TUI

![終端機介面](docs/screenshots/cli-tui.png)

## 功能 Features

- **自動建置**：第一次開啟時若環境不齊，會顯示初始設定畫面，列出將執行的每個動作。按一次「開始」，軟體就會自己安裝缺少的工具（Node.js、uv、ollama）、下載適合顯卡的模型、在背景啟動伺服器、加入並實際測試 MCP 伺服器，再設定代理工具。不會把使用者帶到外部網頁：有套件管理工具就在背景安裝，沒有就下載官方安裝檔、核對簽章後開啟，使用者只要在跳出的視窗按同意。可以停止和重試，已完成的部分不會重做。
- **模型伺服器**：可在自動建置或參數設定頁一鍵啟動 / 停止，之後開啟本程式時自動啟動（可關閉）。關閉本程式後伺服器會繼續執行。
- **快速建置**：偵測環境，把推薦且已驗證的 MCP 伺服器寫入用戶端設定。
- **詳細建置**：文生圖、文字生成、自訂 / 全部，可選安裝方式與僅預覽（dry run）。
- **模型**：依顯卡記憶體自動挑選適合大小的 ollama 模型，也可手動指定或下載。
- **模型框架**：ollama、llama.cpp、vLLM、SGLang、LM Studio、KoboldCpp、Strata、mlx-lm、mtplx、oMLX。
- **模型庫**：以 Hugging Face 公開 API 查詢，分類（任務、函式庫、語言、授權、參數量、其他）、搜尋、排序，並顯示各版本實際大小與是否放得下。搜尋字詞會送到 huggingface.co。
- **多顯卡**：自動偵測所有顯卡供選擇（預設為顯存最大的獨立顯卡）。Strata 例外：可複選多張卡，或交由 Strata 自動分配。
- **安裝元件**（設定頁）：勾選缺少的工具與框架，看過將執行的指令後確認，直接在本程式內安裝。Windows 用 winget；Docker 與 LM Studio 會下載官方安裝檔並開啟。需要在終端機回答問題的項目（vLLM / SGLang 裝在 WSL，以及 KoboldCpp、Strata、Goose、Hermes、Tailscale）會另開終端機視窗。
- **下載模型**：模型庫的每個版本可直接下載（ollama pull 或 `hf download`），下載前顯示大小與指令。
- **代理工具**：自動偵測已安裝的開源代理工具，依各自的官方格式一鍵加入本機模型與 MCP 伺服器。支援 OpenCode、Codex CLI、Qwen Code、Mistral Vibe、Goose、Cline CLI、Kilo Code CLI、Pi、Hermes Agent、Aider。只改本工具的欄位並先備份原檔；無法安全合併的檔案（例如含註解的 JSON）會略過並說明原因。Hermes 與 Aider 只能設定一個模型，已有自己的模型時一鍵設定會略過，單獨設定才會取代。附啟動腳本，也可從安裝元件頁安裝這些工具。
- **自動語言**：預設跟隨本機語言，中文系統顯示中文，其他一律英文（含使用者端整合包的執行訊息）；可在語言設定或用 `lang auto|zh|en` 切換。
- **部署整合包**：一鍵產生 `client.zip`（使用者端解壓縮後執行 `deploy.cmd` / `deploy.sh`，為偵測到的代理工具寫入模型與 MCP 伺服器設定；`--dry-run` 只預覽、`--all` 全部寫入）和伺服器啟動腳本。模型伺服器留在本機，使用者經由需要金鑰的閘道連線。連線範圍可選僅本機（預設）、區域網路、公開外網（需另外確認；使用 Tailscale Funnel 或你自己的 https 反向代理）。整合包內含金鑰，請當密碼保管。
- **資源監看**：CPU、記憶體、各張 NVIDIA 顯卡使用率 / 顯存 / 溫度 / 功耗，以及執行中的模型程序。
- **參數設定**：依框架列出可調參數，即時產生啟動指令，可直接啟動伺服器或複製指令。
- **優化**：依硬體建議 `OLLAMA_*` 環境變數。
- **設定**：四種主題色（海洋、紫霞、翡翠、夕陽）與中英雙語，GUI 與 CLI 共用。
- 每個區塊旁的 (?) 有說明（GUI 為滑鼠停留泡泡，TUI 為灰字提示）。

安裝方式：`npx`、`uvx`、`pip`、`docker`（自動挑 PATH 上有的）。
寫入目標：Claude Desktop、Cursor、目前資料夾的 `.mcp.json`、自訂路徑。寫入前自動備份 `.bak-*`，保留其他設定。

## 開始使用 Getting started

到 [Releases](https://github.com/Kevin99872/EZmcp-Server/releases/latest) 下載安裝包：

| 系統 | 檔案 | 安裝方式 |
|---|---|---|
| Windows 10 / 11（x64） | `EZmcp-Server-1.0.0-windows-x64-setup.exe` | 執行安裝程式，不需要系統管理員權限 |
| macOS 14 以上（Apple 晶片） | `EZmcp-Server-1.0.0-macos-arm64.zip` | 解壓縮後把 App 拖到「應用程式」 |
| macOS 14 以上（Intel） | `EZmcp-Server-1.0.0-macos-x64.zip` | 同上 |
| Ubuntu 22.04、Debian 12 以上（x64） | `EZmcp-Server-1.0.0-linux-x64.deb` | `sudo apt install ./EZmcp-Server-1.0.0-linux-x64.deb` |

安裝包已內含 .NET，不必另外安裝。它們沒有經過程式碼簽章，請只從這個專案的 Releases 頁面下載，並可用 `SHA256SUMS.txt` 核對：

- **Windows**：出現 SmartScreen 警告時，按「其他資訊」再按「仍要執行」。
- **macOS**：系統會擋下未經 Apple 公證的 App。確認檔案來源後，執行一次 `xattr -dr com.apple.quarantine /Applications/EZmcp-Server.app` 再開啟。

安裝後從開始功能表或應用程式清單開啟桌面版，或在終端機輸入 `ezmcp`。macOS 要先建立連結才有這個指令：`sudo ln -s /Applications/EZmcp-Server.app/Contents/MacOS/EZmcpServer.Cli /usr/local/bin/ezmcp`

依安裝方式，MCP 伺服器另需 Node.js、uv、Python 或 Docker。

### 從原始碼執行

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
dotnet run --project src/EZmcpServer.App
```

```powershell
dotnet run --project src/EZmcpServer.Cli
```

### 一鍵設定代理工具

先在模型頁或用 `models set` 選好模型。用安裝包的話執行 `ezmcp agent auto`；從原始碼執行的話用以下腳本。它會偵測已安裝的工具、列出要改的檔案，確認後才寫入；加 `--dry-run` 只預覽，加工具名稱（如 `codex`）只設定一個。

```powershell
powershell -ExecutionPolicy RemoteSigned -File .\setup-agents.ps1
```

```sh
sh setup-agents.sh
```

| 工具 | 用本機模型啟動 | 注意 |
|---|---|---|
| Codex CLI | `codex --profile ezmcp` | 寫在獨立的設定檔，不動原本設定。模型伺服器要支援 `/v1/responses`；搭配 llama.cpp 時 MCP 工具會被忽略。剛啟動的第一輪可能還看不到 MCP 工具，等伺服器啟動完就會出現 |
| Mistral Vibe | `vibe --model ezmcp` | 寫在獨立的設定檔；還沒有 `config.toml` 時會設為預設模型，否則 Vibe 會要求 Mistral 金鑰 |
| Goose | 執行產生的 `start-goose` 腳本 | |
| Cline CLI | `cline -P ezmcp -m <模型>` | Cline 會把這次的選擇記成新的預設值 |
| OpenCode、Qwen Code、Kilo、Pi | 執行產生的啟動腳本 | 已選過預設模型時會保留；OpenCode 需在工具內切換到 EZmcp |
| Hermes Agent | `hermes` | 模型與伺服器的上下文都要至少 64000，否則會拒絕啟動（例如 `qwen2.5:7b` 上限 32768，不能用）。改設定後請重新啟動 Hermes 的背景閘道 |
| Aider | `aider` | 不支援 MCP |

未支援：Gemini CLI（不能連自訂的 OpenAI 相容端點）、Crush（授權為 FSL，並非開源）、Continue CLI 與 OpenHands CLI（已停止維護）。

### CLI 指令

| 指令 | 說明 |
|---|---|
| (無參數) | 互動式 TUI |
| `setup` | 自動建置：安裝環境、準備模型、啟動伺服器並完成設定（先確認；`--dry-run` 只預覽、`--yes` 不詢問、`--no-agents` 不設定代理工具） |
| `server start\|stop\|status` | 在背景啟動 / 停止 / 查看模型伺服器 |
| `quick` | 快速建置；加 `--dry-run` 只預覽 |
| `build --type text\|image\|all` | 詳細建置；`--ids a,b` 指定項目 |
| `list` / `detect` / `dashboard` | 目錄 / 環境偵測 / 儀表板 |
| `models`, `models set <tag\|auto>`, `models pull [tag]` | 模型設定與下載 |
| `optimize [--apply]` | 顯示 / 套用優化 |
| `installed`, `remove <id>` | 查看 / 移除已安裝的伺服器 |
| `theme [name]`, `lang zh\|en` | 主題與語言 |
| `framework [id]` | 顯示 / 切換模型框架 |
| `gpu [n\|auto]` | 列出 / 選擇顯卡（Strata 可用 `0,1`） |
| `search [text]`, `files <repo>` | 搜尋 Hugging Face / 列出版本與大小 |
| `params [name value]`, `params reset` | 列出 / 設定框架參數（值給 `-` 清除） |
| `command` | 印出目前的啟動指令 |
| `monitor [--once]` | 即時資源監看 |
| `deploy [--expose local\|lan\|public] [--url] [--port]` | 產生部署整合包 |
| `gateway` | 需要金鑰的轉發閘道（由啟動腳本呼叫） |
| `agent` | 列出支援的代理工具與偵測結果 |
| `agent auto` | 一鍵設定所有偵測到的工具（`--dry-run` 只預覽、`--yes` 不詢問、`--replace` 允許取代 Hermes / Aider 的模型） |
| `agent <名稱>` | 設定單一工具：`opencode` `codex` `qwen` `vibe` `goose` `cline` `kilo` `pi` `hermes` `aider` |
| `install [id\|all]` | 列出 / 以腳本安裝缺少的元件（先確認；`--dry-run` 只顯示腳本） |
| `download <repo> [quant]` | 下載目前框架要用的模型（先確認） |

共用選項：`--client desktop|cursor|project`、`--path <file>`、`--method npx|uvx|pip|docker`、`--yes`、`--lang zh|en`。

## 專案結構 Layout

| 路徑 | 內容 |
|---|---|
| `src/EZmcpServer.Core` | 語系、主題與設定、伺服器目錄、偵測（含多顯卡）、框架與參數、Hugging Face 查詢、模型建議、優化、建置 |
| `src/EZmcpServer.Cli` | 指令與 TUI（Spectre.Console） |
| `src/EZmcpServer.App` | Avalonia 桌面版 |
| `setup-agents.ps1`、`setup-agents.sh` | 一鍵設定代理工具 |
| `packaging` | 製作安裝包（`python packaging/build.py 1.0.0`，輸出到 `dist/`；Windows 版需 Inno Setup 6）。`packaging/test` 由 GitHub Actions 在 Windows、macOS、Linux 上執行 |
| `assets` | Icon 與產生腳本（`python assets/make_icon.py`，需 Pillow） |

## 限制 Limitations

- 每次改版都會在 Windows、macOS 15 / 26、Ubuntu 22.04 至 26.04、Debian 12 / 13 上自動測試安裝、啟動與主要指令。搭配模型與顯卡的實際使用只在 Windows 上測過。
- mtplx / oMLX / mlx-lm 僅支援 Apple Silicon；mtplx 等 Apple 專用框架的啟動尚未實測。安裝腳本（Windows 版）只通過語法與模擬執行測試、下載指令只做過預覽，皆尚未實際安裝驗證；macOS / Linux 版未測試。代理工具設定已在 Windows 上用 ollama 與 `qwen2.5:7b` 實際啟動驗證（2026-12-25：OpenCode 2.6.7、Codex 0.180.0、Qwen Code 0.31.1、Mistral Vibe 3.2.9、Goose 1.64.0、Cline 3.0.77、Kilo 7.11.3、Pi 1.11.0、Aider 0.86.2、Hermes 商店版）：模型都有回應，支援 MCP 的工具都接上伺服器。除 Hermes 外也測過經部署閘道連線。Hermes 測試時以模擬方式回報 64K 上下文，尚未搭配真正支援 64K 的模型；其他模型框架與各工具的互動畫面未測。部署閘道只在本機測過，區域網路與外網（Tailscale Funnel）連線尚未實測。
- 參數名稱取自各框架 2026-12 的官方文件或原始碼，產生的指令尚未在各框架上實際執行驗證。
- 顯卡偵測已在 NVIDIA + Intel 內顯上測過；AMD 與 Linux、macOS 路徑未測試。
- 框架、模型與顯卡的選擇存在本工具設定中，不會寫入 MCP 用戶端設定。
- 目錄中的 `ollama-mcp`、`comfyui-mcp` 套件名稱尚未驗證（介面標示 `[!]`），使用前請確認來源；快速建置不會自動選取。
- 模型大小為估計值。

- 自動建置已在 Windows 上測過：啟動與停止 ollama、沿用已下載的模型、加入並測試 MCP 伺服器、初始設定畫面。模型下載進度與安裝檔的簽章核對以模擬伺服器測試。從零安裝 Node.js / uv / ollama 的流程，以及 macOS / Linux 版的自動安裝，都還沒有在乾淨的電腦上實際跑過。
- 自動建置只會自行安裝 ollama；其他框架要先選好模型才會出現在選項中。Strata 需要在終端機回答問題，無法自動啟動。

環境變數 `EZMCP_HOME` 可把本工具自己的設定改放到其他資料夾，方便試用而不動到原本設定。

自訂目錄：`~/.ezmcp/catalog.json`（JSON 陣列，欄位同 `Catalog.cs`）。

## License

[Apache License 2.0](LICENSE)
