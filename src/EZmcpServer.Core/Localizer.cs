using System.Globalization;
using System.Text.Json;

namespace EZmcpServer.Core;

public enum Lang { Zh, En }

/// <summary>Shared zh/en localizer used by both the CLI and the GUI.</summary>
public static class L
{
    public static Lang Current { get; private set; } = Detect();
    public static event Action? Changed;

    static Lang Detect() =>
        CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? Lang.Zh : Lang.En;

    public static bool TryParse(string? s, out Lang lang)
    {
        lang = Lang.En;
        s = s?.Trim().ToLowerInvariant();
        if (s is "zh" or "zh-tw" or "zh-cn" or "cn" or "tw" or "中文") { lang = Lang.Zh; return true; }
        if (s is "en" or "en-us" or "english") { lang = Lang.En; return true; }
        return false;
    }

    public static void Set(Lang l, bool persist = true)
    {
        Current = l;
        if (persist) { Settings.SavedLang = l; Settings.Save(); }
        Changed?.Invoke();
    }

    public static string Pick(string zh, string en) => Current == Lang.Zh ? zh : en;

    public static string T(string key, params object?[] args)
    {
        if (!S.TryGetValue(key, out var v)) return key;
        var f = Current == Lang.Zh ? v.Zh : v.En;
        return args.Length == 0 ? f : string.Format(f, args);
    }

    static readonly Dictionary<string, (string Zh, string En)> S = new()
    {
        ["app.title"] = ("EZmcp-Server — MCP 簡易安裝整合", "EZmcp-Server — Easy MCP installer"),
        ["menu.quick"] = ("快速建置", "Quick Build"),
        ["menu.detail"] = ("詳細建置", "Detailed Build"),
        ["menu.t2i"] = ("文生圖", "Text-to-Image"),
        ["menu.text"] = ("文字生成", "Text Generation"),
        ["menu.custom"] = ("自訂 / 全部", "Custom / All"),
        ["menu.optimize"] = ("優化", "Optimize"),
        ["menu.detect"] = ("環境偵測", "Detect"),
        ["menu.lang"] = ("語言 / Language", "Language / 語言"),
        ["menu.back"] = ("返回", "Back"),
        ["menu.exit"] = ("離開", "Exit"),
        ["menu.choose"] = ("請選擇", "Select"),

        ["quick.desc"] = ("一鍵偵測環境，並把推薦且已驗證的 MCP 伺服器寫入 MCP 用戶端設定。",
                          "Detect your environment and register the recommended, verified MCP servers into your MCP client config in one go."),
        ["text.desc"] = ("文字生成：與 ollama / mtplx / oMLX 等 LLM 後端搭配的 MCP 伺服器。",
                         "Text generation: MCP servers that pair with LLM backends such as ollama / mtplx / oMLX."),
        ["t2i.desc"] = ("文生圖：影像生成相關 MCP 伺服器。",
                        "Text-to-image: MCP servers for image generation."),
        ["custom.desc"] = ("自訂：列出所有伺服器，可指定任意設定檔路徑。",
                           "Custom: every server in the catalog, with an arbitrary config path."),

        ["lbl.client"] = ("目標用戶端", "Target client"),
        ["lbl.method"] = ("安裝方式", "Install method"),
        ["lbl.dryrun"] = ("僅預覽（不寫入）", "Dry run (write nothing)"),
        ["lbl.path"] = ("設定檔路徑", "Config path"),
        ["lbl.servers"] = ("伺服器", "Servers"),
        ["lbl.log"] = ("記錄", "Log"),
        ["method.auto"] = ("自動", "Auto"),
        ["btn.build"] = ("開始建置", "Build"),
        ["btn.apply"] = ("套用優化", "Apply"),
        ["btn.refresh"] = ("重新偵測", "Refresh"),
        ["tag.unverified"] = ("[!] 套件名稱未驗證", "[!] package name unverified"),
        ["tag.verified"] = ("✓ 已驗證", "✓ verified"),
        ["client.desktop"] = ("Claude Desktop", "Claude Desktop"),
        ["client.cursor"] = ("Cursor", "Cursor"),
        ["client.project"] = ("目前資料夾 (.mcp.json)", "Current folder (.mcp.json)"),
        ["client.custom"] = ("自訂路徑", "Custom path"),

        ["env.title"] = ("環境", "Environment"),
        ["env.os"] = ("作業系統", "OS"),
        ["env.ram"] = ("記憶體", "RAM"),
        ["env.gpu"] = ("GPU", "GPU"),
        ["env.none"] = ("無", "none"),
        ["env.found"] = ("已找到", "found"),
        ["env.missing"] = ("未找到", "not found"),
        ["env.ollama.run"] = ("ollama 服務", "ollama service"),
        ["env.running"] = ("執行中", "running"),
        ["env.stopped"] = ("未執行", "not running"),
        ["env.models"] = ("已安裝模型", "Installed models"),
        ["env.mlx.na"] = ("mtplx / oMLX 以 Apple Silicon (MLX) 為主，此平台不適用。",
                          "mtplx / oMLX target Apple Silicon (MLX); not applicable on this platform."),

        ["opt.title"] = ("建議的優化設定", "Recommended tuning"),
        ["opt.none"] = ("目前沒有可套用的優化。", "Nothing to tune right now."),
        ["opt.applied"] = ("已寫入使用者環境變數 {0}={1}", "Set user environment variable {0}={1}"),
        ["opt.export"] = ("請自行加入 shell 設定： export {0}={1}", "Add to your shell profile: export {0}={1}"),
        ["opt.restart"] = ("請重新啟動 ollama 使設定生效。", "Restart ollama for the changes to take effect."),
        ["opt.preview"] = ("(預覽) 加上 --apply 才會實際套用。", "(preview) pass --apply to actually apply."),

        ["log.start"] = ("開始建置 {0} 個伺服器 → {1}", "Building {0} server(s) → {1}"),
        ["log.unknown"] = ("找不到伺服器：{0}", "Unknown server: {0}"),
        ["log.noruntime"] = ("{0}：缺少執行環境（需要 {1}），已略過。", "{0}: missing runtime ({1}), skipped."),
        ["log.prefetch"] = ("{0}：預先安裝 → {1}", "{0}: pre-installing → {1}"),
        ["log.prefetchfail"] = ("{0}：預先安裝失敗（{1}）", "{0}: pre-install failed ({1})"),
        ["log.added"] = ("{0}：已加入（{1}）", "{0}: added ({1})"),
        ["log.updated"] = ("{0}：已更新（{1}）", "{0}: updated ({1})"),
        ["log.dry"] = ("[預覽] {0}：{1}", "[dry-run] {0}: {1}"),
        ["log.backup"] = ("已備份原設定：{0}", "Backed up previous config: {0}"),
        ["log.written"] = ("已寫入：{0}", "Wrote: {0}"),
        ["log.done"] = ("完成：成功 {0}，略過/失敗 {1}。請重新啟動 MCP 用戶端。",
                        "Done: {0} ok, {1} skipped/failed. Restart your MCP client."),
        ["log.nothing"] = ("沒有可建置的項目。", "Nothing to build."),
        ["log.running"] = ("建置中…", "Building…"),
        ["log.unverified"] = ("{0}：套件名稱未經驗證，請先確認來源再使用。", "{0}: package name is unverified — check the source before use."),

        ["menu.models"] = ("模型", "Models"),
        ["models.desc"] = ("模型設定：未手動指定時，依顯卡可用記憶體自動挑選適合大小的模型。",
                           "Model settings: when nothing is set, a model sized for your GPU is picked automatically."),
        ["models.effective"] = ("目前使用：{0}（{1}）", "In use: {0} ({1})"),
        ["models.auto"] = ("自動 — 依顯卡", "auto — from your GPU"),
        ["models.manual"] = ("手動指定", "set manually"),
        ["models.budget"] = ("可用於模型的記憶體約 {0} GB（來源：{1}）", "Memory usable for a model: ~{0} GB (source: {1})"),
        ["models.basis.vram"] = ("顯示卡 VRAM", "GPU VRAM"),
        ["models.basis.unified"] = ("統一記憶體", "unified memory"),
        ["models.basis.cpu"] = ("系統記憶體 (CPU，速度較慢)", "system RAM (CPU, slower)"),
        ["models.fit"] = ("✓ 適合", "✓ fits"),
        ["models.nofit"] = ("✗ 太大", "✗ too big"),
        ["models.installed"] = ("已安裝", "installed"),
        ["models.recommended"] = ("推薦", "recommended"),
        ["models.selected"] = ("選取", "selected"),
        ["models.note"] = ("大小為預設量化版本的估計值。", "Sizes are estimates for the default quantized builds."),
        ["models.noollama"] = ("找不到 ollama，無法下載模型。", "ollama not found; cannot pull models."),
        ["models.pulling"] = ("下載 {0} 中…（可能需要數分鐘）", "Pulling {0}… (this can take several minutes)"),
        ["models.pulldone"] = ("已下載 {0}", "Pulled {0}"),
        ["models.pullfail"] = ("下載 {0} 失敗：{1}", "Pull of {0} failed: {1}"),
        ["models.set"] = ("預設模型已設為 {0}", "Default model set to {0}"),
        ["models.reset"] = ("已改回自動（依顯卡）：{0}", "Back to automatic (from GPU): {0}"),
        ["models.toobig"] = ("警告：{0} 可能超出你的顯卡記憶體。", "Warning: {0} may not fit in your GPU memory."),
        ["models.pick"] = ("選取一個模型。", "Select a model first."),
        ["btn.setdefault"] = ("設為預設", "Set as default"),
        ["btn.autopick"] = ("改回自動", "Use auto"),
        ["btn.pull"] = ("下載選取的模型", "Pull selected"),

        ["nav.build"] = ("建置", "Build"),
        ["nav.tools"] = ("工具", "Tools"),
        ["nav.look"] = ("外觀", "Appearance"),
        ["nav.theme"] = ("主題色", "Theme"),
        ["nav.motion"] = ("動態效果", "Animations"),
        ["sec.target"] = ("① 目標", "① Target"),
        ["sec.method"] = ("② 安裝方式", "② Install method"),
        ["sec.servers"] = ("③ 伺服器", "③ Servers"),
        ["sec.run"] = ("④ 執行", "④ Run"),
        ["nav.settings"] = ("設定", "Settings"),
        ["menu.theme"] = ("主題", "Theme"),
        ["menu.language"] = ("語言", "Language"),
        ["sec.theme"] = ("主題色", "Accent theme"),
        ["sec.motion"] = ("動態效果", "Animations"),
        ["sec.lang"] = ("介面語言", "Interface language"),
        ["theme.desc"] = ("選擇介面的主題色，GUI 與 CLI 共用同一個設定。", "Pick the accent colours; the GUI and the CLI share this setting."),
        ["lang.desc"] = ("切換 GUI 與 CLI 的顯示語言，選擇會被記住。", "Switch the display language of the GUI and the CLI; your choice is remembered."),
        ["help.lang"] = ("套用到整個介面與命令列的文字（中文 / English），並存入 ~/.ezmcp/settings.json。",
                         "Applies to every label in the GUI and CLI (中文 / English) and is saved to ~/.ezmcp/settings.json."),
        ["help.motion2"] = ("關閉後背景漸層不再流動、頁面切換不再有淡入淡出，較省電也較不分心。",
                            "When off, the background gradient stops flowing and pages switch without fading; lighter on power and distraction."),
        ["sec.actions"] = ("操作", "Actions"),
        ["sec.env"] = ("環境", "Environment"),
        ["sec.models"] = ("模型清單", "Model list"),
        ["sec.current"] = ("目前設定", "Current setting"),
        ["sec.tuning"] = ("建議參數", "Recommended parameters"),
        ["sec.report"] = ("偵測結果", "Report"),

        ["help.quick"] = ("一鍵流程：偵測環境 → 挑選推薦且已驗證的伺服器 → 備份並寫入設定檔。想自己挑選請用「詳細建置」。",
                          "One-click flow: detect → pick the recommended, verified servers → back up and write the config. Use Detailed Build to choose yourself."),
        ["help.target"] = ("決定把 MCP 設定寫到哪個用戶端。寫入前會自動備份原檔（.bak-時間），並保留其他設定。",
                           "Which MCP client gets the config. The old file is backed up first (.bak-timestamp) and other settings are kept."),
        ["help.client"] = ("Claude Desktop、Cursor、目前資料夾的 .mcp.json，或自訂路徑。",
                           "Claude Desktop, Cursor, a .mcp.json in the current folder, or a custom path."),
        ["help.path"] = ("只有選「自訂路徑」時需要，請填完整的 JSON 檔案路徑。", "Only for “Custom path”: the full path of the JSON file."),
        ["help.method"] = ("伺服器的執行方式。自動＝選你電腦上找得到的第一種：npx(Node)、uvx(uv/Python)、pip、docker。pip 與 docker 會先預先安裝。",
                           "How the server runs. Auto = the first one found on your PATH: npx (Node), uvx (uv/Python), pip, docker. pip and docker are pre-installed first."),
        ["help.dry"] = ("只顯示將寫入的內容，不修改任何檔案、也不安裝任何東西。第一次使用建議先勾選。",
                        "Shows what would be written; changes no file and installs nothing. Recommended for the first run."),
        ["help.servers"] = ("勾選要寫入的伺服器。[!] 表示套件名稱尚未驗證，npx 會下載並執行該套件，請先確認來源。",
                            "Tick the servers to write. [!] means the package name is unverified; npx downloads and runs it, so check the source first."),
        ["help.run"] = ("依序：檢查執行環境 → 預先安裝（pip/docker）→ 備份並寫入設定檔。完成後需重新啟動 MCP 用戶端。",
                        "In order: check runtimes → pre-install (pip/docker) → back up and write the config. Restart your MCP client afterwards."),
        ["help.log"] = ("建置過程與結果會顯示在這裡。", "Progress and results appear here."),
        ["help.env"] = ("偵測到的本機工具。mtplx / oMLX 屬 Apple Silicon (MLX) 工具，在 Windows 上不可用。",
                        "Tools found on this machine. mtplx / oMLX are Apple Silicon (MLX) tools and unavailable on Windows."),
        ["help.models"] = ("每個模型的估計大小與你的顯卡是否放得下。★ 為目前使用中的模型。",
                           "Estimated size of each model and whether your GPU can hold it. ★ marks the model in use."),
        ["help.budget"] = ("模型權重加約 20% 快取必須放得進此記憶體。NVIDIA 取 VRAM×0.9；Apple 取統一記憶體×0.6；僅 CPU 取 RAM×0.4（上限 8 GB）。",
                           "Weights plus ~20% cache must fit this memory. NVIDIA: VRAM×0.9; Apple: unified×0.6; CPU-only: RAM×0.4 (max 8 GB)."),
        ["help.default"] = ("手動指定的預設模型存於 ~/.ezmcp/models.json；未指定時依顯卡自動挑選。",
                            "A manual default is stored in ~/.ezmcp/models.json; otherwise the model is picked from your GPU."),
        ["help.pull"] = ("才會真的用 ollama 下載選取的模型（可能數 GB）。其他按鈕都不會下載。",
                         "This is the only button that really downloads (via ollama, possibly several GB). Nothing else downloads."),
        ["help.opt"] = ("這些是 ollama 的環境變數。Windows 會寫入使用者環境變數；其他系統只顯示 export 指令。套用後需重啟 ollama。",
                        "These are ollama environment variables. On Windows they are saved as user variables; elsewhere only export lines are shown. Restart ollama afterwards."),
        ["help.theme"] = ("主題色，GUI 與 CLI 共用。", "Accent theme, shared by the GUI and the CLI."),
        ["help.motion"] = ("開關動態效果：漸層流動與頁面轉場。", "Toggles animations: flowing gradient and page transitions."),
        ["help.detect"] = ("重新掃描本機工具、顯卡與 ollama 服務狀態（不會執行任何模型）。",
                           "Rescans tools, GPU and the ollama service (never runs a model)."),
        ["help.hover"] = ("滑鼠移到 (?) 可看說明", "Hover over (?) for help"),

        ["tui.hint.menu"] = ("↑↓ 移動　Enter 確認", "↑↓ move   Enter select"),
        ["tui.hint.multi"] = ("↑↓ 移動　空白鍵 勾選　Enter 確認", "↑↓ move   Space toggle   Enter confirm"),
        ["tui.servers"] = ("選擇伺服器", "Choose servers"),
        ["tui.method"] = ("安裝方式", "Install method"),
        ["tui.dry"] = ("僅預覽，不寫入？", "Dry run (write nothing)?"),
        ["tui.confirm"] = ("確定執行？", "Proceed?"),
        ["tui.plan"] = ("建置計畫", "Build plan"),
        ["tui.pause"] = ("按任意鍵返回選單…", "Press any key to go back…"),
        ["tui.notty"] = ("目前不是互動式終端機，請改用子指令（ezmcp help）。", "Not an interactive terminal; use a sub-command (ezmcp help)."),
        ["tui.theme"] = ("選擇主題色", "Choose a theme"),
        ["theme.set"] = ("主題已設為 {0}", "Theme set to {0}"),
        ["theme.unknown"] = ("未知主題：{0}（可用：{1}）", "Unknown theme: {0} (available: {1})"),

        ["cli.unknowncmd"] = ("未知指令：{0}", "Unknown command: {0}"),
        ["cli.badclient"] = ("未知的用戶端：{0}（可用：desktop, cursor, project, 或 --path）", "Unknown client: {0} (use desktop, cursor, project, or --path)"),
        ["cli.lang.set"] = ("語言已設為 {0}", "Language set to {0}"),
        ["cli.removed"] = ("已移除 {0}（{1}）", "Removed {0} ({1})"),
        ["cli.notfound"] = ("設定檔中沒有 {0}", "{0} not found in config"),
        ["cli.noconfig"] = ("設定檔不存在：{0}", "Config not found: {0}"),
        ["cli.pick.client"] = ("用戶端 [1=Claude Desktop 2=Cursor 3=目前資料夾] (預設 1)：", "Client [1=Claude Desktop 2=Cursor 3=current folder] (default 1): "),
        ["cli.pick.ids"] = ("輸入編號（逗號分隔，Enter=全選已驗證項目）：", "Enter numbers (comma separated, Enter = all verified): "),
        ["cli.confirm"] = ("確定執行？[y/N] ", "Proceed? [y/N] "),
        ["cli.help"] = (
@"EZmcp-Server (CLI)

用法: ezmcp [指令] [選項]
  (無參數)            進入互動式選單
  quick               快速建置推薦組合
  build               詳細建置  --type text|image|all  --ids a,b
  list                列出目錄  --type text|image|all
  detect              偵測環境 (ollama / mtplx / oMLX / node / uvx / docker …)
  models              模型清單（依顯卡判斷是否適合）
  models set <tag>    設定預設模型；models set auto 改回自動
  models pull [tag]   下載模型（預設為目前使用的模型）
  optimize            顯示 ollama 優化建議，--apply 套用
  installed           顯示設定檔內已安裝的伺服器
  remove <id>         從設定檔移除伺服器
  lang zh|en          設定語言
  theme [name]        顯示 / 設定主題色 (ocean violet emerald sunset)
  dashboard           顯示終端機儀表板（不互動）

選項:
  --client desktop|cursor|project   目標用戶端 (預設 desktop)
  --path <file>                     自訂設定檔路徑
  --method npx|uvx|pip|docker       指定安裝方式 (預設自動)
  --dry-run                         僅預覽，不寫入
  --yes                             略過確認
  --lang zh|en                      本次執行語言",
@"EZmcp-Server (CLI)

Usage: ezmcp [command] [options]
  (no args)           interactive menu
  quick               build the recommended set
  build               detailed build  --type text|image|all  --ids a,b
  list                list catalog    --type text|image|all
  detect              detect environment (ollama / mtplx / oMLX / node / uvx / docker …)
  models              model list (with GPU fit check)
  models set <tag>    set the default model; models set auto = back to automatic
  models pull [tag]   pull a model (default: the one in use)
  optimize            show ollama tuning, --apply to apply
  installed           show servers already in the config
  remove <id>         remove a server from the config
  lang zh|en          set language
  theme [name]        show / set the theme (ocean violet emerald sunset)
  dashboard           print the terminal dashboard (non-interactive)

Options:
  --client desktop|cursor|project   target client (default desktop)
  --path <file>                     custom config path
  --method npx|uvx|pip|docker       force install method (default auto)
  --dry-run                         preview only, write nothing
  --yes                             skip confirmation
  --lang zh|en                      language for this run"),
    };
}
