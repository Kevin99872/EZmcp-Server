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
| **設定 > 主題 Theme** | **設定 > 語言 Language** |
| ![主題](docs/screenshots/gui-theme.png) | ![語言](docs/screenshots/gui-language.png) |

### 終端機版 TUI

![終端機介面](docs/screenshots/cli-tui.png)

## 功能 Features

- **快速建置**：偵測環境，把推薦且已驗證的 MCP 伺服器寫入用戶端設定。
- **詳細建置**：文生圖、文字生成、自訂 / 全部，可選安裝方式與僅預覽（dry run）。
- **模型**：依顯卡記憶體自動挑選適合大小的 ollama 模型，也可手動指定或下載。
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

共用選項：`--client desktop|cursor|project`、`--path <file>`、`--method npx|uvx|pip|docker`、`--yes`、`--lang zh|en`。

## 專案結構 Layout

| 路徑 | 內容 |
|---|---|
| `src/EZmcpServer.Core` | 語系、主題與設定、伺服器目錄、偵測、模型建議、優化、建置 |
| `src/EZmcpServer.Cli` | 指令與 TUI（Spectre.Console） |
| `src/EZmcpServer.App` | Avalonia 桌面版 |
| `assets` | Icon 與產生腳本（`python assets/make_icon.py`，需 Pillow） |

## 限制 Limitations

- 目前只在 Windows 上測試過。
- mtplx / oMLX 屬 Apple Silicon (MLX) 工具，目前僅偵測是否存在，尚未做安裝或連接。
- 目錄中的 `ollama-mcp`、`comfyui-mcp` 套件名稱尚未驗證（介面標示 `[!]`），使用前請確認來源；快速建置不會自動選取。
- 預設模型只存在本工具設定中，尚未寫入 MCP 用戶端設定。
- 模型大小為估計值。

自訂目錄：`~/.ezmcp/catalog.json`（JSON 陣列，欄位同 `Catalog.cs`）。

## License

[Apache License 2.0](LICENSE)
