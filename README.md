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

- **快速建置**：偵測環境，把推薦且已驗證的 MCP 伺服器寫入用戶端設定。
- **詳細建置**：文生圖、文字生成、自訂 / 全部，可選安裝方式與僅預覽（dry run）。
- **模型**：依顯卡記憶體自動挑選適合大小的 ollama 模型，也可手動指定或下載。
- **模型框架**：ollama、llama.cpp、vLLM、SGLang、LM Studio、KoboldCpp、Strata、mlx-lm、mtplx、oMLX。
- **模型庫**：以 Hugging Face 公開 API 查詢，分類（任務、函式庫、語言、授權、參數量、其他）、搜尋、排序，並顯示各版本實際大小與是否放得下。搜尋字詞會送到 huggingface.co。
- **多顯卡**：自動偵測所有顯卡供選擇（預設為顯存最大的獨立顯卡）。Strata 例外：可複選多張卡，或交由 Strata 自動分配。
- **安裝元件**（設定頁）：勾選缺少的工具與框架，看過腳本後確認，在終端機視窗逐步安裝並提示下一步。Windows 用 winget 與官方下載點（KoboldCpp、Strata），vLLM / SGLang 裝在 WSL。
- **下載模型**：模型庫的每個版本可直接下載（ollama pull 或 `hf download`），下載前顯示大小與指令。
- **代理工具**：依官方文件自動修改 OpenCode（2.x 格式，偵測到 1.x 指令列版本時用舊格式）、Hermes Agent、Aider 的設定。只新增本工具的欄位，原有設定與預設模型保留、原檔先備份，畫面只顯示新增內容；附啟動腳本，也可從安裝元件頁安裝這三個工具。
- **自動語言**：預設跟隨本機語言，中文系統顯示中文，其他一律英文（含使用者端整合包的執行訊息）；可在語言設定或用 `lang auto|zh|en` 切換。
- **部署整合包**：一鍵產生 `client.zip`（使用者端解壓縮後執行 `deploy.cmd` / `deploy.sh`，寫入 OpenCode、Hermes、Aider 與 MCP 伺服器設定）和伺服器啟動腳本。模型伺服器留在本機，使用者經由需要金鑰的閘道連線。連線範圍可選僅本機（預設）、區域網路、公開外網（需另外確認；使用 Tailscale Funnel 或你自己的 https 反向代理）。整合包內含金鑰，請當密碼保管。
- **資源監看**：CPU、記憶體、各張 NVIDIA 顯卡使用率 / 顯存 / 溫度 / 功耗，以及執行中的模型程序。
- **參數設定**：依框架列出可調參數，即時產生啟動指令（只顯示與複製，不會自動執行）。
- **優化**：依硬體建議 `OLLAMA_*` 環境變數。
- **設定**：四種主題色（海洋、紫霞、翡翠、夕陽）與中英雙語，GUI 與 CLI 共用。
- 每個區塊旁的 (?) 有說明（GUI 為滑鼠停留泡泡，TUI 為灰字提示）。

安裝方式：`npx`、`uvx`、`pip`、`docker`（自動挑 PATH 上有的）。
寫入目標：Claude Desktop、Cursor、目前資料夾的 `.mcp.json`、自訂路徑。寫入前自動備份 `.bak-*`，保留其他設定。

## 開始使用 Getting started

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)；依安裝方式另需 Node.js、uv、Python 或 Docker。

```powershell
dotnet run --project src/EZmcpServer.App
```

```powershell
dotnet run --project src/EZmcpServer.Cli
```

### CLI 指令

| 指令 | 說明 |
|---|---|
| (無參數) | 互動式 TUI |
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
| `agent opencode\|hermes\|aider` | 自動修改代理工具設定（`--dry-run` 只預覽） |
| `install [id\|all]` | 列出 / 以腳本安裝缺少的元件（先確認；`--dry-run` 只顯示腳本） |
| `download <repo> [quant]` | 下載目前框架要用的模型（先確認） |

共用選項：`--client desktop|cursor|project`、`--path <file>`、`--method npx|uvx|pip|docker`、`--yes`、`--lang zh|en`。

## 專案結構 Layout

| 路徑 | 內容 |
|---|---|
| `src/EZmcpServer.Core` | 語系、主題與設定、伺服器目錄、偵測（含多顯卡）、框架與參數、Hugging Face 查詢、模型建議、優化、建置 |
| `src/EZmcpServer.Cli` | 指令與 TUI（Spectre.Console） |
| `src/EZmcpServer.App` | Avalonia 桌面版 |
| `assets` | Icon 與產生腳本（`python assets/make_icon.py`，需 Pillow） |

## 限制 Limitations

- 目前只在 Windows 上測試過。
- mtplx / oMLX / mlx-lm 僅支援 Apple Silicon；啟動指令只產生不執行。安裝腳本（Windows 版）只通過語法與模擬執行測試、下載指令只做過預覽，皆尚未實際安裝驗證；macOS / Linux 版未測試。代理工具設定依官方文件撰寫，尚未用實際的工具啟動驗證。部署閘道只在本機測過，區域網路與外網（Tailscale Funnel）連線尚未實測。
- 參數名稱取自各框架 2026-12 的官方文件或原始碼，產生的指令尚未在各框架上實際執行驗證。
- 顯卡偵測已在 NVIDIA + Intel 內顯上測過；AMD 與 Linux、macOS 路徑未測試。
- 框架、模型與顯卡的選擇存在本工具設定中，不會寫入 MCP 用戶端設定。
- 目錄中的 `ollama-mcp`、`comfyui-mcp` 套件名稱尚未驗證（介面標示 `[!]`），使用前請確認來源；快速建置不會自動選取。
- 模型大小為估計值。

自訂目錄：`~/.ezmcp/catalog.json`（JSON 陣列，欄位同 `Catalog.cs`）。

## License

[Apache License 2.0](LICENSE)
