// Video scripts. view = [x, y, width] of the zoomed area and click = [x, y], all as fractions of the screenshot.
// Terminal output is copied from a real run; re-capture it when the CLI changes.
// English videos use the English screenshots; where a control sits elsewhere there, clickEn gives its position.
const shot = (image, seconds, zh, en, extra = {}) => ({ image, seconds, text: { zh, en }, ...extra })
const localized = (lang) => (s) => lang === 'en' && s.image
  ? { ...s, image: `en/${s.image}`, click: s.clickEn ?? s.click }
  : s

const output = {
  zh: {
    status: `  [ ] 安裝 Strata
  [ ] 準備模型
  [ ] 啟動模型伺服器
下一步：安裝 Strata - 到「設定 > 安裝元件」（指令列：ezmcp install）`,
    models: `GPU: NVIDIA GeForce RTX 3070 (8 GB)
可用於模型的記憶體約 7.2 GB（來源：顯示卡 VRAM）
目前使用：gemma2:9b（自動 - 依顯卡）

  qwen2.5:7b     ~  4.7 GB  [OK] 適合
  qwen2.5:14b    ~  9.0 GB  [--] 太大
  llama3.1:8b    ~  4.9 GB  [OK] 適合
* gemma2:9b      ~  5.4 GB  [OK] 適合 · 推薦
  gemma2:27b     ~ 16.0 GB  [--] 太大`,
  },
  en: {
    status: `  [ ] Install Strata
  [ ] Get a model
  [ ] Start the model server
Next: Install Strata - Settings > Components (command line: ezmcp install)`,
    models: `GPU: NVIDIA GeForce RTX 3070 (8 GB)
Memory usable for a model: ~7.2 GB (source: GPU VRAM)
In use: gemma2:9b (auto - from your GPU)

  qwen2.5:7b     ~  4.7 GB  [OK] fits
  qwen2.5:14b    ~  9.0 GB  [--] too big
  llama3.1:8b    ~  4.9 GB  [OK] fits
* gemma2:9b      ~  5.4 GB  [OK] fits · recommended
  gemma2:27b     ~ 16.0 GB  [--] too big`,
  },
}

export default (lang) => ({
  quick: [
    shot('quick.png', 4, '開啟桌面版，首頁就是「快速建置」', 'Open the desktop app: it starts on Quick Build'),
    shot('quick.png', 6, '「開始使用」清單會告訴你下一步，按「前往」', 'Getting started shows the next step; press the Go button',
      { view: [.2, .12, .65], click: [.299, .431], clickEn: [.295, .430] }),
    shot('quick.png', 5, '「環境」列出偵測到的工具與顯示卡', 'The environment card lists detected tools and GPUs',
      { view: [.22, .42, .6] }),
    shot('quick.png', 5, '選擇要寫入的 MCP 用戶端', 'Choose the MCP client to configure',
      { view: [.2, .48, .52], click: [.437, .915], clickEn: [.442, .913] }),
  ].map(localized(lang)),
  deploy: [
    shot('deploy.png', 4, '進入「部署整合包」，使用簡易模式', 'Open the deploy page and keep Simple mode',
      { click: [.285, .289], clickEn: [.292, .288] }),
    shot('deploy.png', 5, '選擇同時使用人數', 'Choose how many people use it at once',
      { view: [.22, .36, .55], click: [.398, .506], clickEn: [.447, .503] }),
    shot('deploy.png', 5, '選擇連線範圍，預設僅本機', 'Choose who can connect; this computer only by default',
      { view: [.22, .36, .55], click: [.447, .560], clickEn: [.470, .557] }),
    shot('deploy.png', 6, '按「產生整合包」取得 client.zip', 'Press the build button to get client.zip',
      { view: [.22, .4, .6], click: [.317, .739], clickEn: [.325, .735] }),
  ].map(localized(lang)),
  cli: [
    { seconds: 6, command: 'ezmcp status', output: output[lang].status, text: { zh: 'status：查看目前進度與下一步', en: 'status: see progress and the next step' } },
    { seconds: 7, command: 'ezmcp models', output: output[lang].models, text: { zh: 'models：依顯示卡判斷哪些模型放得下', en: 'models: see which models fit your GPU' } },
    { seconds: 4, command: 'ezmcp command', output: 'strata launch', text: { zh: 'command：顯示目前的啟動指令', en: 'command: print the launch command' } },
  ],
})
