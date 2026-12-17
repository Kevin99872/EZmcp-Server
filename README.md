# EZmcp-Server

Easy MCP installer focused on local LLM tooling (ollama / mtplx / oMLX). 中文 / English.
簡易 MCP 安裝整合工具，聚焦本地 LLM（ollama / mtplx / oMLX）。

| Project | 說明 |
|---|---|
| `src/EZmcpServer.Core` | 共用：語系 (zh/en)、目錄、環境偵測、優化、建置、設定檔寫入 |
| `src/EZmcpServer.Cli`  | 命令列工具；無參數 = 終端機桌面主題 TUI（Spectre.Console，方向鍵選單、面板、漸層標題） |
| `src/EZmcpServer.App`  | Avalonia GUI：左側邊欄 + 主題色卡片分區；每個區塊與參數旁有 (?)，滑鼠移上去顯示說明；漸層流動與轉場動畫可關閉 |

```powershell
dotnet run --project src/EZmcpServer.App
dotnet run --project src/EZmcpServer.Cli -- quick --dry-run
dotnet run --project src/EZmcpServer.Cli -- build --type text --lang en
```

- 安裝方式 / Install methods: `npx`, `uvx`, `pip`, `docker` (auto-picks what's on PATH, or `--method`).
- 目標 / Targets: Claude Desktop, Cursor, project `.mcp.json`, or `--path`. 寫入前自動備份 `.bak-*`。
- 擴充目錄 / Extend the catalog: `~/.ezmcp/catalog.json` (JSON array of server defs, same shape as `Catalog.cs`).
- 標示 [!] 的條目套件名稱尚未驗證，不會被「快速建置」自動選取。
- mtplx / oMLX 為 Apple Silicon (MLX) 工具：目前僅偵測，Windows 上不適用。

## 主題 / Themes
`ocean` `violet` `emerald` `sunset`，GUI 側邊欄與 `ezmcp theme <name>` 共用同一設定（`~/.ezmcp/settings.json`）。
介面不使用 emoji。 The UI uses no emoji.

## Icon
單一字形的 M 標誌（M + C + P 融合：C 形彎弧當左邊的一豎，右邊直線帶 P 字腹），深色底、線條用主題色漸層。
`assets/` 內有 `icon.svg`、`icon-1024.png`、`mcp.ico`（海洋主題，用於 exe）與四種主題各一份 `icon-256-<theme>.png` / `icon-<theme>.svg`；GUI 視窗圖示會隨主題切換。
由 `python assets/make_icon.py` 產生（需 Pillow）；`make_monograms.py` / `make_concepts.py` 是設計探索稿。
