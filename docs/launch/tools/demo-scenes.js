// Script of the launch video. Times are in seconds. App scenes use renders of the real pages (shots/);
// `on` names the control in shots/marks.json that the camera centres on, `w` is the zoom width (fraction of the page),
// YouTube needs every chapter to last at least 10 s.
// `click` / `box` name the control to click or outline. Text is [zh, en].
export const scenes = [
  { kind: 'hook', sec: 6.5, chapter: ['為什麼做這個工具', 'Why this exists'],
    title: ['想在自己的電腦跑 LLM？', 'Want to run LLMs on your own PC?'],
    lines: [['設定檔要自己手改 JSON', 'Config files edited by hand'], ['不知道哪個模型放得下', 'No idea which model fits'], ['每個框架的啟動參數都不同', 'Different launch flags for every framework']] },
  { kind: 'title', sec: 3.5, text: ['一個工具，把這些步驟串起來', 'One tool that walks you through it'] },

  { img: 'quick', on: 'steps', w: .765, box: 'steps', sec: 5.5, chapter: ['開始使用清單', 'Getting-started checklist'],
    text: ['清單告訴你做到哪裡、下一步是什麼', 'A checklist shows where you are and what comes next'] },
  { img: 'quick', on: 'env', w: .765, box: 'env', sec: 4.5, text: ['自動偵測已安裝的工具與顯示卡', 'It detects your installed tools and graphics cards'] },

  { img: 'models', on: 'current', w: .765, box: 'current', sec: 4.5, chapter: ['依顯卡挑模型', 'Models that fit your GPU'],
    text: ['依顯示記憶體推薦大小合適的模型', 'It recommends a model sized to your video memory'] },
  { img: 'modellist', on: 'list', w: .765, sec: 5.5, text: ['放得下、放不下，一眼看出來（估計值）', 'See what fits and what is too big (estimates)'] },

  { img: 'hub', on: 'search', w: .765, click: 'search', sec: 4, chapter: ['模型庫', 'Model hub'],
    text: ['直接搜尋 Hugging Face 上的模型', 'Search Hugging Face from inside the app'] },
  { img: 'hubfiles', view: [.43, .078, .55], click: 'use', sec: 5.5, text: ['比較每個版本的實際大小，選一個來用', 'Compare the size of each build and pick one'] },
  { img: 'params', on: 'copy', w: .765, click: 'copy', sec: 5, text: ['啟動指令自動產生，複製到終端機執行', 'The launch command is written for you to copy and run'] },

  { img: 'target', on: 'client', w: .765, click: 'client', sec: 4, chapter: ['MCP 與代理工具設定', 'MCP and agent config'],
    text: ['選擇要設定的 MCP 用戶端', 'Choose the MCP client to set up'] },
  { img: 'dryrun', on: 'log', w: .765, box: 'log', sec: 5, text: ['先預覽會寫入什麼，不動任何檔案', 'Preview the changes first; nothing is written'] },
  { img: 'built', on: 'log', w: .765, click: 'build', sec: 4.5, text: ['確認後寫入，既有的設定檔會先備份', 'Then write it; an existing config is backed up first'] },

  { img: 'agentpreview', view: [.235, .29, .765], click: 'preview', sec: 5,
    text: ['也能設定 OpenCode、Hermes Agent 與 Aider', 'It also sets up OpenCode, Hermes Agent and Aider'] },

  { img: 'deploy', on: 'expose', w: .765, click: 'build', sec: 5, chapter: ['分享給其他人', 'Share with others'],
    text: ['要分給別人用？選人數與連線範圍', 'Sharing it? Choose how many people and who can connect'] },
  { img: 'deployed', view: [.235, .44, .765], sec: 5.5, text: ['產生設定包與啟動腳本，連線需要金鑰', 'You get a client package and a key-protected gateway'] },

  { kind: 'terminal', sec: 7, chapter: ['終端機版與取得方式', 'Terminal version and how to get it'], command: 'dotnet run --project src/EZmcpServer.Cli -- models',
    text: ['習慣用終端機？主要功能也有指令列', 'Prefer the terminal? The main features work there too'],
    output: [`GPU: NVIDIA GeForce RTX 3070 (8 GB)
可用於模型的記憶體約 7.2 GB（來源：顯示卡 VRAM）
目前使用：gemma2:9b（自動 - 依顯卡）

  qwen2.5:7b     ~  4.7 GB  [OK] 適合
  qwen2.5:14b    ~  9.0 GB  [--] 太大
  llama3.1:8b    ~  4.9 GB  [OK] 適合
* gemma2:9b      ~  5.4 GB  [OK] 適合 · 推薦
  gemma2:27b     ~ 16.0 GB  [--] 太大
  ...`, `GPU: NVIDIA GeForce RTX 3070 (8 GB)
Memory usable for a model: ~7.2 GB (source: GPU VRAM)
In use: gemma2:9b (auto - from your GPU)

  qwen2.5:7b     ~  4.7 GB  [OK] fits
  qwen2.5:14b    ~  9.0 GB  [--] too big
  llama3.1:8b    ~  4.9 GB  [OK] fits
* gemma2:9b      ~  5.4 GB  [OK] fits · recommended
  gemma2:27b     ~ 16.0 GB  [--] too big
  ...`] },
  { kind: 'outro', sec: 7,
    title: ['開源・Apache-2.0', 'Open source · Apache-2.0'], url: 'github.com/Kevin99872/EZmcp-Server',
    lines: [['目前只在 Windows 測試過，需從原始碼建置（.NET 10）', 'Tested on Windows only so far. Build from source with .NET 10.'],
      ['歡迎回報 macOS、Linux、AMD 顯卡的測試結果', 'Test reports from macOS, Linux and AMD cards are welcome.']] },
]
export const total = scenes.reduce((n, s) => n + s.sec, 0)
