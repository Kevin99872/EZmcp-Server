# EZmcp-Server v1.0.0 宣傳文案（繁體中文）

## Facebook / 社團

```text
想在自己的電腦跑 LLM，麻煩的常常不是模型本身，而是前後的設定：

・MCP 伺服器要手改 JSON，少一個逗號就讀不到
・看到一堆模型版本，不確定哪個放得進自己的顯示記憶體
・ollama、llama.cpp、vLLM 的啟動參數都不一樣，換一個框架就要重查一次

我做了一個開源工具 EZmcp-Server，把這些步驟放在一起。有桌面版，也有終端機介面，支援繁體中文與英文。這次公開的是第一個版本 v1.0.0。

它可以做這些事：

・檢查框架、模型、模型伺服器是否就緒，告訴你下一步
・把推薦的 MCP 伺服器寫入 Claude Desktop、Cursor 或 .mcp.json，寫入前先備份，也可以只預覽
・依顯示記憶體推薦大小合適的 ollama 模型
・搜尋 Hugging Face，看各版本多大、放不放得下
・依框架列出參數，產生啟動指令讓你複製執行
・安裝缺少的框架與工具，先讓你看過腳本，確認後才執行

先把目前的狀況講清楚：

・只在 Windows 上測試過，macOS 和 Linux 還沒測
・沒有現成的執行檔，要裝 .NET 10 SDK 從原始碼建置
・安裝腳本只做過語法檢查與模擬執行，還沒有實際安裝驗證；產生的啟動指令也還沒在各框架上實際跑過
・可以產生給其他人連線用的部署整合包，但區域網路與外網連線都還沒實測

如果你願意試試看，建議先用「僅預覽」看它打算寫入什麼。手邊有 macOS、Linux 或 AMD 顯卡的朋友，特別需要你的測試結果，成功或失敗都歡迎到 GitHub 開 issue 告訴我。

原始碼（Apache-2.0）：
https://github.com/Kevin99872/EZmcp-Server

操作指引、截圖與短片：
https://kevin99872.github.io/EZmcp-Server/
```

## Threads

```text
架本地 LLM 最煩的三件事：手改 MCP 的 JSON 設定檔、不知道哪個模型放得進顯卡、每個框架的啟動參數都不一樣。

我做了開源工具 EZmcp-Server，有桌面版和終端機介面，中英雙語：

・把 MCP 伺服器寫入設定檔，先備份，也能只預覽
・依顯示記憶體推薦 ollama 模型
・依框架產生啟動指令，複製就能貼上

第一個公開版本 v1.0.0。目前只在 Windows 測試過，要用 .NET 10 SDK 從原始碼建置；安裝腳本和啟動指令都還沒有實機驗證。

有 macOS、Linux 或 AMD 顯卡的朋友，歡迎試用後到 GitHub 回報結果，失敗的也很有幫助。

https://github.com/Kevin99872/EZmcp-Server
```

## X

```text
架本地 LLM，不想再手改 MCP 的 JSON、猜模型放不放得進顯卡、重查每個框架的啟動參數？

開源工具 EZmcp-Server v1.0.0 公開了，有桌面版與終端機介面。

目前只在 Windows 測過，需從原始碼建置。歡迎試用，回報 macOS、Linux、AMD 的結果。
https://github.com/Kevin99872/EZmcp-Server
```

## PTT / 巴哈姆特

```text
標題：[分享] EZmcp-Server 本地 LLM 與 MCP 設定工具

架本地 LLM 時，常遇到這幾個問題：

1. MCP 伺服器要手改 JSON 設定檔
2. 不確定哪個模型放得進自己的顯示記憶體
3. 每個框架的啟動參數都不同，換一個就要重查

所以我寫了 EZmcp-Server，把這些步驟放在同一個工具裡。
有桌面版和終端機介面，支援繁體中文與英文，
以 Apache-2.0 授權開源，這次是第一個公開版本 v1.0.0。


【功能】

- 檢查框架、模型、模型伺服器是否就緒，提示下一步
- 把 MCP 伺服器寫入 Claude Desktop、Cursor 或 .mcp.json
  寫入前備份原檔，保留其他設定，也可以只預覽
- 依顯示記憶體推薦 ollama 模型
- 搜尋 Hugging Face，顯示各版本大小與是否放得下
  （搜尋字詞與篩選條件會送到 huggingface.co）
- 依框架列出參數，產生啟動指令供複製
  可選 ollama、llama.cpp、vLLM、SGLang、LM Studio、
  KoboldCpp、Strata、mlx-lm、mtplx、oMLX
- 安裝缺少的元件，先顯示腳本，確認後才執行


【怎麼跑】

需要 Git 與 .NET 10 SDK，目前沒有現成的執行檔。

git clone https://github.com/Kevin99872/EZmcp-Server.git
cd EZmcp-Server
dotnet build
dotnet run --project src/EZmcpServer.App

終端機介面把最後一行換成：
dotnet run --project src/EZmcpServer.Cli

想先看它會寫入什麼，可以只預覽：
dotnet run --project src/EZmcpServer.Cli -- quick --dry-run


【目前的限制】

- 只在 Windows 上測試過，macOS、Linux 未測
- 顯卡偵測只測過 NVIDIA 與 Intel 內顯，AMD 未測
- 安裝腳本只做過語法檢查與模擬執行，未實際安裝驗證
- 啟動指令依官方文件或原始碼產生，未在各框架上實際執行
- 部署整合包只在本機測過，區域網路與外網連線未實測


【連結】

原始碼：
https://github.com/Kevin99872/EZmcp-Server

操作指引與截圖：
https://kevin99872.github.io/EZmcp-Server/


歡迎試用。如果你用的是 macOS、Linux 或 AMD 顯卡，
麻煩把結果回報到 GitHub 的 Issues，跑不起來的也很有參考價值。
```

## YouTube

標題

```text
架本地 LLM 不必手改 JSON：EZmcp-Server v1.0.0 操作示範
```

說明

```text
手改 MCP 的 JSON 設定檔、猜模型放不放得進顯卡、每換一個框架就重查啟動參數。EZmcp-Server 是把這些步驟放在一起的開源工具，有桌面版與終端機介面，支援繁體中文與英文。這支影片示範第一個公開版本 v1.0.0。

章節
0:00 為什麼做這個工具
0:10 開始使用清單
0:20 依顯卡挑模型
0:30 模型庫
0:44 MCP 與代理工具設定
1:03 分享給其他人
1:13 終端機版與取得方式

主要功能
・檢查框架、模型與模型伺服器是否就緒，提示下一步
・把 MCP 伺服器寫入 Claude Desktop、Cursor 或 .mcp.json，先備份，也可以只預覽
・依顯示記憶體推薦 ollama 模型
・搜尋 Hugging Face，查看各版本大小與是否放得下
・依框架產生啟動指令，供你複製執行

開始使用（需要 Git 與 .NET 10 SDK）
git clone https://github.com/Kevin99872/EZmcp-Server.git
cd EZmcp-Server
dotnet build
dotnet run --project src/EZmcpServer.App

目前的限制
・只在 Windows 上測試過
・沒有預先編譯的執行檔，需從原始碼建置
・安裝腳本尚未實際安裝驗證，啟動指令尚未在各框架上實際執行
・部署功能的區域網路與外網連線尚未實測

原始碼（Apache-2.0）：https://github.com/Kevin99872/EZmcp-Server
操作指引：https://kevin99872.github.io/EZmcp-Server/

歡迎試用。有 macOS、Linux 或 AMD 顯卡的朋友，請到 GitHub Issues 回報測試結果，成功或失敗都有幫助。
```

標籤

```text
EZmcp-Server,本地 LLM,本地模型,MCP,MCP 伺服器,Model Context Protocol,ollama,llama.cpp,vLLM,LM Studio,Hugging Face,GGUF,顯示記憶體,開源軟體,Avalonia,.NET,Windows,繁體中文
```
