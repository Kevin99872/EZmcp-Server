# v1.0.0 發布清單

## 檔案位置

| 用途 | 中文 | 英文 |
|---|---|---|
| GitHub Release 內文（中英合一） | [release-notes.md](release-notes.md) | 同左 |
| 社群貼文 | [posts-zh.md](posts-zh.md)：Facebook、Threads、X、PTT / 巴哈、YouTube | [posts-en.md](posts-en.md)：Reddit、Show HN、X、LinkedIn、YouTube |
| 示範影片（不在 Git 裡，只在本機） | `video/EZmcp-Server-demo-zh.mp4` | `video/EZmcp-Server-demo-en.mp4` |
| 影片字幕 | [demo-zh.srt](video/EZmcp-Server-demo-zh.srt) | [demo-en.srt](video/EZmcp-Server-demo-en.srt) |
| YouTube 縮圖（1280×720） | [cover-zh.png](images/cover-zh.png) | [cover-en.png](images/cover-en.png) |
| GitHub 社群預覽圖（1280×640） | [social-zh.png](images/social-zh.png) | [social-en.png](images/social-en.png) |
| 貼文配圖（1080×1080） | [square-zh.png](images/square-zh.png) | [square-en.png](images/square-en.png) |

影片每支約 20 MB，改以 Release 附件提供。

`tools/` 是產生影片與圖片的原始檔，發布時用不到。影片章節已寫在 YouTube 說明裡，`video/chapters-*.txt` 是同一份。

## 安裝包

從 GitHub Actions 的 [Packages](https://github.com/Kevin99872/EZmcp-Server/actions/workflows/packages.yml) 下載 `packages`，裡面就是在各系統上測試過的檔案。解壓縮後全部附到 Release：

- `EZmcp-Server-1.0.0-windows-x64-setup.exe`
- `EZmcp-Server-1.0.0-linux-x64.deb`
- `EZmcp-Server-1.0.0-macos-arm64.zip`（Apple 晶片）
- `EZmcp-Server-1.0.0-macos-x64.zip`（Intel）
- `SHA256SUMS.txt`

本機的 `dist/` 是用 `python packaging/build.py 1.0.0` 做的，只有 Windows 版實際安裝測試過。安裝包都沒有程式碼簽章。

自動測試會在 Windows Server 2022 / 2025、macOS 15 / 26、Ubuntu 22.04 / 24.04 / 26.04、Debian 12 / 13 上安裝、啟動桌面版並執行 `ezmcp`，Windows 與 Linux 也會測解除安裝。每次執行都會附上桌面版截圖。

## 發布步驟

1. 推送 `feature/cli-agents`，[開 PR](https://github.com/Kevin99872/EZmcp-Server/compare/main...feature/cli-agents) 合併到 `main`。貼文與 Release 的安裝步驟都是下載 `main`，要先合併才會有代理工具的一鍵設定。開 PR 後會自動測試安裝包，全部通過再合併；合併後會用 `main` 再測一次。
2. 到 [Actions](https://github.com/Kevin99872/EZmcp-Server/actions) 確認網站部署成功，再打開[專案網站](https://kevin99872.github.io/EZmcp-Server/)看一次。
3. [建立 Release](https://github.com/Kevin99872/EZmcp-Server/releases/new?tag=v1.0.0&target=main&title=EZmcp-Server%20v1.0.0)：標籤 `v1.0.0`、目標 `main`，內文貼上 `release-notes.md`（第一行大標題可省略），並附上 `packages` 裡的五個檔案與兩支 `.mp4`。網站與貼文都連到最新的 Release，合併後請盡快建立。
4. 到儲存庫首頁的 About 填入說明與網站，並在 Settings → General → Social preview 上傳社群預覽圖。說明可用：
   `Set up local LLMs and MCP without hand-editing JSON. Desktop app and terminal UI. 本地 LLM 與 MCP 設定工具`
5. 上傳 YouTube 影片、字幕與縮圖，標題、說明、標籤在貼文檔的 YouTube 段落。
6. 發布社群貼文。

## 發布前確認

- [ ] `main` 已包含代理工具功能
- [ ] `main` 上的 Packages 測試全部通過，截圖正常
- [ ] 測試通過後，已更新 README、Release 內文、網站與貼文中「macOS、Linux 未實機測試」的說明
- [ ] 附上的安裝包來自 `main` 的那次測試
- [ ] Release 頁面的連結都能開啟
- [ ] 沒有附上 `client.zip`、金鑰或個人設定檔
