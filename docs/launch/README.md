# v1.0.1 發布清單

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

影片每支約 20 MB，改以 Release 附件提供。網站的影片區放的是壓縮版（`website/public/videos/demo-*.mp4`），重新產生影片後要一起更新。

`tools/` 是產生影片與圖片的原始檔，發布時用不到。影片章節已寫在 YouTube 說明裡，`video/chapters-*.txt` 是同一份。

## 安裝包

推送版本標籤後，[Packages](https://github.com/Kevin99872/EZmcp-Server/actions/workflows/packages.yml) 會重新打包並在各系統上測試，全部通過才建立 Release 草稿，並附上測試過的同一份檔案：

- `EZmcp-Server-1.0.1-windows-x64-setup.exe`
- `EZmcp-Server-1.0.1-linux-x64.deb`
- `EZmcp-Server-1.0.1-macos-arm64.zip`（Apple 晶片）
- `EZmcp-Server-1.0.1-macos-x64.zip`（Intel）
- `SHA256SUMS.txt`

不要改用本機 `dist/` 裡的檔案，它們沒有經過這些測試。安裝包都沒有程式碼簽章。

自動測試會在 Windows Server 2022 / 2025、macOS 15 / 26、Ubuntu 22.04 / 24.04 / 26.04、Debian 12 / 13 上安裝、啟動桌面版並執行 `ezmcp`，Windows 與 Linux 也會測解除安裝。每次執行都會附上桌面版截圖。

## 發布步驟

1. 改好版本號與 `release-notes.md`，推送到 `main`。
2. 在 `main` 上推送標籤：`git tag v1.0.1`，再 `git push origin v1.0.1`。約 8 分鐘後會出現附好安裝包的 Release 草稿。
3. 到 [Releases](https://github.com/Kevin99872/EZmcp-Server/releases) 檢查草稿，附上兩支 `.mp4`，再按 Publish release。
   公開後才更新網站的版本號（`website/src/App.jsx` 的 `VERSION` 與檔案大小、`content.js` 的標題），否則下載連結會失效。
4. 到儲存庫首頁的 About 填入說明與網站，並在 Settings → General → Social preview 上傳社群預覽圖。說明可用：
   `Set up local LLMs and MCP without hand-editing JSON. Desktop app and terminal UI. 本地 LLM 與 MCP 設定工具`
5. 上傳 YouTube 影片、字幕與縮圖，標題、說明、標籤在貼文檔的 YouTube 段落。
6. 發布社群貼文。

## 發布前確認

- [ ] 標籤那一次的 Packages 測試全部通過，截圖正常
- [ ] 草稿附有四個安裝包與 `SHA256SUMS.txt`，檔名版本正確
- [ ] Release 頁面的連結都能開啟
- [ ] 沒有附上 `client.zip`、金鑰或個人設定檔
