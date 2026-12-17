# EZmcp-Server

Easy MCP installer focused on local LLM tooling (ollama / mtplx / oMLX). 中文 / English.
簡易 MCP 安裝整合工具，聚焦本地 LLM（ollama / mtplx / oMLX）。

| Project | 說明 |
|---|---|
| `src/EZmcpServer.Core` | 共用：語系 (zh/en)、目錄、環境偵測、優化、建置、設定檔寫入 |
| `src/EZmcpServer.Cli`  | 命令列工具（無參數 = 互動式選單） |
| `src/EZmcpServer.App`  | Avalonia GUI：快速建置 / 詳細建置（文生圖、文字生成、自訂）/ 優化 / 環境偵測 / 語言 |

```powershell
dotnet run --project src/EZmcpServer.App
dotnet run --project src/EZmcpServer.Cli -- quick --dry-run
dotnet run --project src/EZmcpServer.Cli -- build --type text --lang en
```

- 安裝方式 / Install methods: `npx`, `uvx`, `pip`, `docker` (auto-picks what's on PATH, or `--method`).
- 目標 / Targets: Claude Desktop, Cursor, project `.mcp.json`, or `--path`. 寫入前自動備份 `.bak-*`。
- 擴充目錄 / Extend the catalog: `~/.ezmcp/catalog.json` (JSON array of server defs, same shape as `Catalog.cs`).
- 標示 ⚠ 的條目套件名稱尚未驗證，不會被「快速建置」自動選取。
- mtplx / oMLX 為 Apple Silicon (MLX) 工具：目前僅偵測，Windows 上不適用。
