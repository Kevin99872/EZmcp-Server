const REPO = 'https://github.com/Kevin99872/EZmcp-Server';
const CLONE = `git clone ${REPO}.git\ncd EZmcp-Server`;
const DOTNET = 'winget install --id Microsoft.DotNet.SDK.10 -e';
const CLI = 'dotnet run --project src/EZmcpServer.Cli';
const SERVE = 'powershell -ExecutionPolicy RemoteSigned -File "$HOME\\.ezmcp\\deploy\\server\\start-server.ps1"';

const zh = {
  meta: {
    title: 'EZmcp-Server - 簡易安裝與設定本地 MCP 伺服器、模型框架',
    description: '開源工具，用桌面版或終端機介面安裝本地模型框架、下載模型、寫入 MCP 用戶端設定，並產生給其他使用者的部署整合包。',
  },
  nav: {
    features: '功能',
    videos: '影片',
    guide: '操作指引',
    screenshots: '畫面',
    faq: '常見問題',
    contribute: '參與貢獻',
  },
  hero: {
    title: 'EZmcp-Server',
    tagline: '裝框架、下載模型、設定 MCP，不必自己手改設定檔。開源的桌面版與終端機工具，聚焦本地 LLM。',
    primary: '開始使用',
    secondary: '前往 GitHub',
  },
  features: {
    title: '功能',
    items: [
      { title: '開始使用清單', body: '檢查框架、模型與模型伺服器是否就緒，並告訴你下一步。桌面版在「快速建置」頁，指令列用 status。' },
      { title: '快速建置', body: '偵測環境，把推薦且已驗證的 MCP 伺服器寫入 Claude Desktop、Cursor 或 .mcp.json。原檔先備份，也可以只預覽。' },
      { title: '安裝元件', body: '勾選缺少的工具與框架，先看過腳本，確認後才執行。預設不勾選任何項目。' },
      { title: '依顯卡挑模型', body: '偵測顯示記憶體，推薦大小合適的 ollama 模型，也可以手動指定。' },
      { title: '模型庫', body: '查詢 Hugging Face 公開 API，顯示各版本大小與是否放得下。搜尋字詞與篩選條件會送到 huggingface.co。' },
      { title: '參數設定', body: '依框架列出可調參數，即時產生啟動指令供你複製執行。' },
      { title: '代理工具設定', body: '自動偵測 OpenCode、Codex、Qwen Code、Goose、Cline 等 10 種開源工具，一鍵連到本機模型。原檔先備份。' },
      { title: '部署整合包', body: '簡易模式只要選人數與連線範圍，就產生 client.zip 與伺服器啟動腳本；進階模式可自行調整。' },
      { title: '資源監看與雙語介面', body: '查看 CPU、記憶體與 NVIDIA 顯卡用量。介面支援繁體中文與英文，預設跟隨系統語言。' },
    ],
  },
  frameworks: {
    title: '支援的模型框架',
    note: '下列為框架本身的執行平台。本工具目前只在 Windows 上測試過；啟動指令尚未在各框架上實際執行驗證。',
    items: [
      { name: 'ollama', platform: 'Windows / macOS / Linux' },
      { name: 'llama.cpp', platform: 'Windows / macOS / Linux' },
      { name: 'vLLM', platform: 'Linux；Windows 透過 WSL；需要 NVIDIA 顯卡' },
      { name: 'SGLang', platform: 'Linux；Windows 透過 WSL；需要 NVIDIA 顯卡' },
      { name: 'LM Studio', platform: '桌面程式；本工具僅在 Windows 提供安裝腳本' },
      { name: 'KoboldCpp', platform: '本工具僅在 Windows 提供安裝腳本' },
      { name: 'Strata', platform: 'Windows / macOS / Linux' },
      { name: 'mlx-lm', platform: '僅 Apple Silicon' },
      { name: 'mtplx', platform: '僅 Apple Silicon' },
      { name: 'oMLX', platform: '僅 Apple Silicon' },
    ],
  },
  videos: {
    title: '操作影片',
    intro: '三段短片，分別介紹桌面版建置、簡易部署與指令列操作。',
    items: [
      { id: 'quick', title: '桌面版快速建置', description: '查看「開始使用」清單，在「快速建置」頁把推薦的 MCP 伺服器寫入用戶端設定。' },
      { id: 'deploy', title: '簡易部署', description: '在「部署整合包」頁選擇同時使用人數與連線範圍，按「產生整合包」取得 client.zip。' },
      { id: 'cli', title: '指令列：狀態與模型', description: '用 status 查看下一步，models 看哪些模型放得下，command 顯示啟動指令。' },
    ],
  },
  screenshots: {
    title: '畫面',
    items: [
      { file: 'quick.png', caption: '快速建置：開始使用清單與 MCP 伺服器設定' },
      { file: 'deploy.png', caption: '部署整合包：選擇人數與連線範圍' },
      { file: 'models.png', caption: '模型：依顯卡記憶體判斷是否適合' },
      { file: 'hub.png', caption: '模型庫：搜尋 Hugging Face 並查看版本大小' },
      { file: 'params.png', caption: '參數設定：產生啟動指令' },
      { file: 'agents.png', caption: '代理工具：預覽並套用設定變更' },
      { file: 'monitor.png', caption: '資源監看：CPU、記憶體與顯卡用量' },
    ],
  },
  guide: {
    title: '操作指引',
    tabs: [
      {
        id: 'gui',
        label: '桌面版',
        steps: [
          { title: '安裝 .NET 10 SDK', body: 'Windows 可用 winget，或到 dotnet.microsoft.com/download 下載。安裝後重新開啟終端機。', command: DOTNET },
          { title: '下載原始碼', body: '需要先安裝 Git。', command: CLONE },
          { title: '建置並啟動', body: '先建置整個方案（部署整合包會用到指令列程式），再開啟桌面版。', command: 'dotnet build\ndotnet run --project src/EZmcpServer.App' },
          { title: '照著清單做', body: '「快速建置」頁上方的「開始使用」會列出尚未完成的項目，按「前往」跳到對應頁面。' },
          { title: '安裝框架與基礎工具', body: '到「設定 > 安裝元件」勾選缺少的項目，按「下一步：安裝所選」看過腳本，再按「確認安裝」。MCP 伺服器另需 Node.js 與 uv（或 Python）。完成後重新開啟本程式。' },
          { title: '準備並啟動模型', body: '使用 ollama 時，在「模型」頁按「下載選取的模型」。其他框架在「模型庫」挑選，再到「參數設定」複製啟動指令到終端機執行。' },
          { title: '寫入 MCP 設定', body: '在「快速建置」頁選目標用戶端，第一次建議開啟「僅預覽（不寫入）」，確認後再按「開始建置」，完成後重新啟動 MCP 用戶端。' },
          { title: '選用：代理工具或部署', body: '「代理工具」頁可按「預覽變更」與「自動修改設定」。「部署整合包」頁選人數與連線範圍後按「產生整合包」。' },
        ],
      },
      {
        id: 'tui',
        label: '終端機介面',
        steps: [
          { title: '安裝 .NET 10 SDK', body: 'Windows 可用 winget，或到 dotnet.microsoft.com/download 下載。安裝後重新開啟終端機。', command: DOTNET },
          { title: '下載原始碼', body: '需要先安裝 Git。', command: CLONE },
          { title: '開啟選單', body: '不加任何參數就會進入互動式選單。用方向鍵移動、Enter 確認，多選時按空白鍵勾選。', command: CLI },
          { title: '安裝缺少的元件', body: '選「設定 > 安裝元件」，勾選項目，看過腳本後確認。完成後重新開啟本程式。' },
          { title: '準備並啟動模型', body: 'ollama 使用「模型」；其他框架使用「模型庫」挑選，再到「參數設定」取得啟動指令。' },
          { title: '快速建置', body: '選「快速建置」，依序選擇用戶端、框架與安裝方式，確認後寫入。完成後重新啟動 MCP 用戶端。' },
          { title: '選用：代理工具或部署', body: '「代理工具」會修改所選工具的設定；「部署整合包」可選簡易或進階模式。' },
        ],
      },
      {
        id: 'cli',
        label: '指令列',
        steps: [
          { title: '安裝 .NET 10 SDK', body: 'Windows 可用 winget，或到 dotnet.microsoft.com/download 下載。安裝後重新開啟終端機。', command: DOTNET },
          { title: '下載原始碼', body: '需要先安裝 Git。', command: CLONE },
          { title: '查看狀態與下一步', body: '程式訊息中的 ezmcp 指令，在原始碼執行時就是下列指令中「--」之前的部分。', command: `${CLI} -- status` },
          { title: '安裝元件', body: '先列出狀態，再安裝需要的項目。執行前會顯示腳本並詢問。', command: `${CLI} -- install\n${CLI} -- install ollama` },
          { title: '下載模型', body: '適用於 ollama，請確認 ollama 服務正在執行。其他框架請用 search、files 與 download。', command: `${CLI} -- models pull` },
          { title: '寫入 MCP 設定', body: '先預覽，再實際寫入。', command: `${CLI} -- quick --dry-run\n${CLI} -- quick` },
          { title: '一鍵設定代理工具', body: '自動偵測已安裝的工具。--dry-run 只預覽；拿掉後會先確認再修改檔案。把 auto 換成 codex 等名稱可只設定一個。', command: `${CLI} -- agent auto --dry-run` },
          { title: '產生部署整合包', body: '--users 依人數設定並行參數（1 到 64），--expose 可用 local、lan、public。整合包產生在 ~/.ezmcp/deploy。', command: `${CLI} -- deploy --users 4 --expose local` },
          { title: '啟動伺服器', body: 'Windows 範例。使用者端解壓縮 client.zip 後執行 deploy.cmd 或 sh deploy.sh（需要 Python 或 uv）。', command: SERVE },
        ],
      },
    ],
  },
  limits: {
    title: '目前的限制',
    items: [
      '目前只在 Windows 上測試過，macOS 與 Linux 路徑未測試。',
      '安裝腳本只通過語法與模擬執行測試，下載指令只做過預覽，皆尚未實際安裝驗證。',
      '代理工具設定已在 Windows 上用 ollama 實際啟動驗證；其他模型框架與 macOS、Linux 尚未測試。',
      '部署閘道只在本機測過，區域網路與外網（Tailscale Funnel）連線尚未實測。',
      '參數名稱取自各框架 2026-12 的官方文件或原始碼，產生的指令尚未在各框架上實際執行驗證。',
      'mlx-lm、mtplx、oMLX 僅支援 Apple Silicon。',
      '顯卡偵測只在 NVIDIA 與 Intel 內顯上測過；即時監看只讀取 NVIDIA。',
      '目錄中的 ollama-mcp 與 comfyui-mcp 套件名稱尚未驗證（介面標示 [!]），快速建置不會選取。',
      '模型大小為估計值。',
    ],
  },
  faq: {
    title: '常見問題',
    items: [
      { q: '需要付費嗎？', a: '本工具是 Apache-2.0 授權的開源軟體。各框架、模型與第三方工具另有自己的授權條款。' },
      { q: '需要先裝什麼？', a: '需要 .NET 10 SDK 與 Git。依安裝方式另需 Node.js、uv、Python 或 Docker，可在「安裝元件」處理。' },
      { q: '會覆蓋我原本的設定嗎？', a: '寫入前會備份原檔，並保留其他設定。例外是 Hermes 與 Aider 只能設定一個模型：單獨設定它們時，原本的模型會被取代。建議第一次先用預覽。' },
      { q: '使用人數會影響什麼？', a: '簡易模式會依人數設定框架的並行參數。LM Studio、KoboldCpp、mtplx 沒有對應參數，人數不會改變任何設定。' },
      { q: '可以讓別人透過網路使用嗎？', a: '可以選區域網路或公開外網，預設僅本機。區域網路流量是未加密的 HTTP；公開外網需另外確認，並使用 Tailscale Funnel 或你自己的 https 反向代理。這兩種連線尚未實測。' },
      { q: '如何撤銷已發出的整合包？', a: '整合包內含金鑰，請當密碼保管。刪除 ~/.ezmcp/gateway.key，重新產生整合包並重啟伺服器。' },
      { q: '可以加入自己的 MCP 伺服器嗎？', a: '可以，在 ~/.ezmcp/catalog.json 以 JSON 陣列新增，欄位與原始碼的 Catalog.cs 相同。' },
    ],
  },
  contribute: {
    title: '參與貢獻',
    body: '歡迎回報問題與送出修改，特別是 macOS、Linux、AMD 顯卡與實際安裝的測試結果。專案目前沒有自動化測試，請在說明中寫下你實際驗證過的內容。',
    steps: [
      { title: '在 GitHub 上 fork 專案後下載', command: 'git clone https://github.com/<your-account>/EZmcp-Server.git\ncd EZmcp-Server' },
      { title: '建立分支', command: 'git switch -c my-change' },
      { title: '修改後確認可以建置', command: 'dotnet build' },
      { title: '推送分支並開啟 Pull Request', command: 'git push -u origin my-change' },
    ],
  },
  footer: {
    license: 'Apache License 2.0',
    note: '本專案與文中提及的第三方產品無隸屬關係，各名稱屬其所有者。',
  },
};

const en = {
  meta: {
    title: 'EZmcp-Server - Easy setup for local MCP servers and model frameworks',
    description: 'An open-source desktop and terminal tool that installs local model frameworks, downloads models, writes MCP client config and builds deploy packages for other users.',
  },
  nav: {
    features: 'Features',
    videos: 'Videos',
    guide: 'Guide',
    screenshots: 'Screenshots',
    faq: 'FAQ',
    contribute: 'Contribute',
  },
  hero: {
    title: 'EZmcp-Server',
    tagline: 'Install frameworks, download models and set up MCP without hand-editing config files. An open-source desktop and terminal tool for local LLMs.',
    primary: 'Get started',
    secondary: 'View on GitHub',
  },
  features: {
    title: 'Features',
    items: [
      { title: 'Getting-started checklist', body: 'Checks the framework, model and model server, then tells you the next step. On the Quick Build page, or the status command.' },
      { title: 'Quick Build', body: 'Detects your environment and writes the recommended, verified MCP servers to Claude Desktop, Cursor or .mcp.json. Backs up first; dry run available.' },
      { title: 'Component installer', body: 'Tick missing tools and frameworks, read the script, and run it only after you confirm. Nothing is pre-selected.' },
      { title: 'Models sized to your GPU', body: 'Reads your video memory and recommends an ollama model that fits. You can also choose one yourself.' },
      { title: 'Model hub', body: 'Queries the public Hugging Face API and shows each build with its size and whether it fits. Your search words and filters are sent to huggingface.co.' },
      { title: 'Parameters', body: 'Lists the options of each framework and builds the launch command for you to copy and run.' },
      { title: 'Agent tool setup', body: 'Finds OpenCode, Codex, Qwen Code, Goose, Cline and five more open-source tools and points them at your local model in one step. Old files are backed up.' },
      { title: 'Deploy package', body: 'Simple mode asks how many people and who can connect, then builds client.zip and a server start script. Advanced mode exposes the options.' },
      { title: 'Monitor and two languages', body: 'CPU, memory and NVIDIA GPU usage. The interface is in Traditional Chinese or English and follows your system by default.' },
    ],
  },
  frameworks: {
    title: 'Supported model frameworks',
    note: 'Platforms listed are those of each framework. This tool has only been tested on Windows, and the generated launch commands have not been run against the frameworks yet.',
    items: [
      { name: 'ollama', platform: 'Windows / macOS / Linux' },
      { name: 'llama.cpp', platform: 'Windows / macOS / Linux' },
      { name: 'vLLM', platform: 'Linux; Windows via WSL; needs an NVIDIA card' },
      { name: 'SGLang', platform: 'Linux; Windows via WSL; needs an NVIDIA card' },
      { name: 'LM Studio', platform: 'Desktop app; install script on Windows only' },
      { name: 'KoboldCpp', platform: 'Install script on Windows only' },
      { name: 'Strata', platform: 'Windows / macOS / Linux' },
      { name: 'mlx-lm', platform: 'Apple Silicon only' },
      { name: 'mtplx', platform: 'Apple Silicon only' },
      { name: 'oMLX', platform: 'Apple Silicon only' },
    ],
  },
  videos: {
    title: 'Videos',
    intro: 'Three short clips: building in the desktop app, simple deployment and the command line.',
    items: [
      { id: 'quick', title: 'Quick Build in the desktop app', description: 'Check the Getting started list, then write the recommended MCP servers to your client on the Quick Build page.' },
      { id: 'deploy', title: 'Simple deployment', description: 'On the Deploy bundle page, choose how many people and who can connect, then press Build package to get client.zip.' },
      { id: 'cli', title: 'Command line: status and models', description: 'See the next step with status, which models fit with models, and the launch command with command.' },
    ],
  },
  screenshots: {
    title: 'Screenshots',
    items: [
      { file: 'quick.png', caption: 'Quick Build: getting-started list and MCP server setup' },
      { file: 'deploy.png', caption: 'Deploy bundle: choose users and exposure' },
      { file: 'models.png', caption: 'Models: fit checked against GPU memory' },
      { file: 'hub.png', caption: 'Model hub: search Hugging Face and compare build sizes' },
      { file: 'params.png', caption: 'Parameters: generate the launch command' },
      { file: 'agents.png', caption: 'Agent tools: preview and apply config changes' },
      { file: 'monitor.png', caption: 'Monitor: CPU, memory and GPU usage' },
    ],
  },
  guide: {
    title: 'Guide',
    tabs: [
      {
        id: 'gui',
        label: 'Desktop app',
        steps: [
          { title: 'Install the .NET 10 SDK', body: 'On Windows use winget, or download from dotnet.microsoft.com/download. Reopen the terminal afterwards.', command: DOTNET },
          { title: 'Get the source', body: 'Git must be installed.', command: CLONE },
          { title: 'Build and start', body: 'Build the whole solution first (the deploy package needs the command line program), then open the desktop app.', command: 'dotnet build\ndotnet run --project src/EZmcpServer.App' },
          { title: 'Follow the checklist', body: 'Getting started, at the top of the Quick Build page, lists what is left. Press Go to jump to the right page.' },
          { title: 'Install frameworks and base tools', body: 'In Settings > Components, tick what is missing, press Next: install selected to read the script, then Confirm install. MCP servers also need Node.js and uv (or Python). Reopen the app afterwards.' },
          { title: 'Get and start a model', body: 'With ollama, press Pull selected on the Models page. With other frameworks, pick one in the Model hub, then copy the launch command from Parameters and run it in a terminal.' },
          { title: 'Write the MCP config', body: 'On Quick Build choose the target client. Turn on Dry run (write nothing) the first time, then press Build and restart your MCP client.' },
          { title: 'Optional: agents or deployment', body: 'On Agent tools use Preview changes and Apply to config. On Deploy bundle choose users and exposure, then Build package.' },
        ],
      },
      {
        id: 'tui',
        label: 'Terminal menu',
        steps: [
          { title: 'Install the .NET 10 SDK', body: 'On Windows use winget, or download from dotnet.microsoft.com/download. Reopen the terminal afterwards.', command: DOTNET },
          { title: 'Get the source', body: 'Git must be installed.', command: CLONE },
          { title: 'Open the menu', body: 'With no arguments you get the interactive menu. Arrows move, Enter selects, Space ticks items in lists.', command: CLI },
          { title: 'Install missing components', body: 'Choose Settings > Components, tick items, read the script and confirm. Restart the program afterwards.' },
          { title: 'Get and start a model', body: 'Use Models for ollama. For other frameworks pick one in the Model hub, then get the launch command from Parameters.' },
          { title: 'Quick Build', body: 'Choose Quick Build, pick the client, framework and install method, then confirm. Restart your MCP client.' },
          { title: 'Optional: agents or deployment', body: 'Agent tools edits the chosen tool config. Deploy bundle offers simple and advanced modes.' },
        ],
      },
      {
        id: 'cli',
        label: 'Command line',
        steps: [
          { title: 'Install the .NET 10 SDK', body: 'On Windows use winget, or download from dotnet.microsoft.com/download. Reopen the terminal afterwards.', command: DOTNET },
          { title: 'Get the source', body: 'Git must be installed.', command: CLONE },
          { title: 'See status and the next step', body: 'Where program messages say ezmcp, running from source means the part before "--" in these commands.', command: `${CLI} -- status` },
          { title: 'Install components', body: 'List them, then install what you need. The script is shown and you are asked before it runs.', command: `${CLI} -- install\n${CLI} -- install ollama` },
          { title: 'Download a model', body: 'For ollama; make sure its service is running. For other frameworks use search, files and download.', command: `${CLI} -- models pull` },
          { title: 'Write the MCP config', body: 'Preview first, then write.', command: `${CLI} -- quick --dry-run\n${CLI} -- quick` },
          { title: 'Set up your agent tools', body: 'Finds the tools you have. --dry-run only previews; drop it to confirm and edit the files. Replace auto with a name such as codex to set up just one.', command: `${CLI} -- agent auto --dry-run` },
          { title: 'Build a deploy package', body: '--users sets concurrency for that many people (1 to 64); --expose takes local, lan or public. Output goes to ~/.ezmcp/deploy.', command: `${CLI} -- deploy --users 4 --expose local` },
          { title: 'Start the server', body: 'Windows example. Users unzip client.zip and run deploy.cmd or sh deploy.sh (Python or uv required).', command: SERVE },
        ],
      },
    ],
  },
  limits: {
    title: 'Current limitations',
    items: [
      'Only tested on Windows; macOS and Linux paths are untested.',
      'Install scripts have only passed syntax and simulated runs, and download commands have only been previewed. No real install has been verified.',
      'Agent tool setup was verified on Windows by launching the actual tools against ollama. Other frameworks, macOS and Linux are untested.',
      'The deploy gateway has only been tested locally. LAN and public (Tailscale Funnel) connections are untested.',
      'Parameter names come from each framework\'s docs or source as of 2026-12; the generated commands have not been run against them.',
      'mlx-lm, mtplx and oMLX require Apple Silicon.',
      'GPU detection has only been tested on NVIDIA and Intel integrated graphics; live monitoring reads NVIDIA only.',
      'The ollama-mcp and comfyui-mcp package names are unverified (marked [!]); Quick Build does not select them.',
      'Model sizes are estimates.',
    ],
  },
  faq: {
    title: 'FAQ',
    items: [
      { q: 'Does it cost anything?', a: 'The tool is open source under Apache-2.0. Frameworks, models and third-party tools have their own licences.' },
      { q: 'What do I need first?', a: 'The .NET 10 SDK and Git. Depending on the install method also Node.js, uv, Python or Docker, which Components can handle.' },
      { q: 'Will it overwrite my settings?', a: 'Files are backed up before writing and other settings are kept. The exception is Hermes and Aider, which hold a single model: setting one of them up by itself replaces the model it had. Preview first if unsure.' },
      { q: 'What does the number of users change?', a: 'Simple mode sets the framework\'s concurrency option. LM Studio, KoboldCpp and mtplx have none, so the number changes nothing.' },
      { q: 'Can other people connect over the network?', a: 'You can choose local network or public internet; the default is this computer only. LAN traffic is plain HTTP. Public access needs an extra confirmation and uses Tailscale Funnel or your own https reverse proxy. Neither has been tested yet.' },
      { q: 'How do I revoke a package I handed out?', a: 'The package holds the key, so treat it like a password. Delete ~/.ezmcp/gateway.key, rebuild the package and restart the server.' },
      { q: 'Can I add my own MCP servers?', a: 'Yes, as a JSON array in ~/.ezmcp/catalog.json with the same fields as Catalog.cs in the source.' },
    ],
  },
  contribute: {
    title: 'Contribute',
    body: 'Issues and pull requests are welcome, especially test results from macOS, Linux, AMD cards and real installs. There are no automated tests yet, so say what you actually verified.',
    steps: [
      { title: 'Fork on GitHub, then clone', command: 'git clone https://github.com/<your-account>/EZmcp-Server.git\ncd EZmcp-Server' },
      { title: 'Create a branch', command: 'git switch -c my-change' },
      { title: 'Make changes and check the build', command: 'dotnet build' },
      { title: 'Push the branch and open a pull request', command: 'git push -u origin my-change' },
    ],
  },
  footer: {
    license: 'Apache License 2.0',
    note: 'Not affiliated with the third-party products mentioned; names belong to their owners.',
  },
};

export default { zh, en };
