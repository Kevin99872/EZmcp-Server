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

    /// <summary>Forget the saved choice and follow this computer's language again.</summary>
    public static void SetAuto()
    {
        Current = Detect();
        Settings.SavedLang = null;
        Settings.Save();
        Changed?.Invoke();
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
        ["tag.verified"] = ("[OK] 已驗證", "[OK] verified"),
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
        ["models.auto"] = ("自動 - 依顯卡", "auto - from your GPU"),
        ["models.manual"] = ("手動指定", "set manually"),
        ["models.budget"] = ("可用於模型的記憶體約 {0} GB（來源：{1}）", "Memory usable for a model: ~{0} GB (source: {1})"),
        ["models.basis.vram"] = ("顯示卡 VRAM", "GPU VRAM"),
        ["models.basis.unified"] = ("統一記憶體", "unified memory"),
        ["models.basis.cpu"] = ("系統記憶體 (CPU，速度較慢)", "system RAM (CPU, slower)"),
        ["models.fit"] = ("[OK] 適合", "[OK] fits"),
        ["models.nofit"] = ("[--] 太大", "[--] too big"),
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
        ["sec.method"] = ("③ 安裝方式", "③ Install method"),
        ["sec.servers"] = ("④ 伺服器", "④ Servers"),
        ["sec.run"] = ("⑤ 執行", "⑤ Run"),
        ["nav.settings"] = ("設定", "Settings"),
        ["menu.theme"] = ("主題", "Theme"),
        ["menu.language"] = ("語言", "Language"),
        ["sec.theme"] = ("主題色", "Accent theme"),
        ["sec.motion"] = ("動態效果", "Animations"),
        ["sec.lang"] = ("介面語言", "Interface language"),
        ["theme.desc"] = ("選擇介面的主題色，GUI 與 CLI 共用同一個設定。", "Pick the accent colours; the GUI and the CLI share this setting."),
        ["lang.desc"] = ("預設跟隨本機語言（中文系統用中文，其他一律英文）；手動選擇會被記住。", "Follows this computer's language by default (Chinese systems get Chinese, all others English); a manual choice is remembered."),
        ["lang.auto"] = ("自動", "Automatic"),
        ["lang.follow"] = ("跟隨本機語言", "Follow this computer"),
        ["help.lang"] = ("套用到整個介面與命令列的文字（中文 / English），並存入 ~/.ezmcp/settings.json。",
                         "Applies to every label in the GUI and CLI (中文 / English) and is saved to ~/.ezmcp/settings.json."),
        ["help.motion2"] = ("關閉後背景漸層不再流動、頁面切換不再有淡入淡出，較省電也較不分心。",
                            "When off, the background gradient stops flowing and pages switch without fading; lighter on power and distraction."),
        ["sec.framework"] = ("② 模型框架與模型", "② Model framework and model"),
        ["lbl.framework"] = ("框架", "Framework"),
        ["lbl.model"] = ("模型", "Model"),
        ["help.framework"] = ("選擇用哪個本地框架跑模型。ollama 與 llama.cpp 使用 GGUF；mtplx 與 oMLX 使用 MLX（僅 Apple Silicon）。這個選擇決定模型庫列出哪種格式，目前不會寫進 MCP 用戶端設定。",
                              "Which local runtime runs the model. ollama and llama.cpp use GGUF; mtplx and oMLX use MLX (Apple Silicon only). It decides which format the model hub lists; it is not written into the MCP client config."),
        ["fw.apple"] = ("此框架僅支援 Apple Silicon，這台電腦無法執行。", "This framework needs Apple Silicon and cannot run on this computer."),
        ["btn.browse"] = ("瀏覽 Hugging Face 模型", "Browse Hugging Face models"),
        ["menu.hub"] = ("模型庫", "Model hub"),
        ["hub.desc"] = ("直接查詢 Hugging Face 的公開 API。搜尋字詞與篩選條件會送到 huggingface.co。",
                        "Queries the public Hugging Face API. Your search words and filters are sent to huggingface.co."),
        ["hub.filters"] = ("分類篩選", "Filters"),
        ["hub.results"] = ("模型", "Models"),
        ["hub.search"] = ("搜尋模型名稱…", "Search models by name…"),
        ["hub.filterfind"] = ("篩選此分類…", "Filter this list…"),
        ["hub.go"] = ("搜尋", "Search"),
        ["hub.sort"] = ("排序", "Sort"),
        ["hub.tab.task"] = ("任務", "Tasks"),
        ["hub.tab.library"] = ("函式庫", "Libraries"),
        ["hub.tab.language"] = ("語言", "Languages"),
        ["hub.tab.license"] = ("授權", "Licenses"),
        ["hub.tab.size"] = ("參數量", "Parameters"),
        ["hub.tab.other"] = ("其他", "Other"),
        ["hub.active"] = ("已套用：", "Active:"),
        ["hub.clear"] = ("清除全部", "Clear all"),
        ["hub.more"] = ("載入更多", "Load more"),
        ["hub.loading"] = ("查詢中…", "Loading…"),
        ["hub.none"] = ("沒有符合的模型。", "No matching models."),
        ["hub.error"] = ("無法連到 Hugging Face：{0}", "Could not reach Hugging Face: {0}"),
        ["hub.nofiles"] = ("這個模型庫沒有 {0} 格式的檔案。", "This repo has no {0} files."),
        ["hub.pick"] = ("點選模型即可在下方看到各版本與大小。", "Click a model to see its builds and sizes below it."),
        ["hub.use"] = ("設為目前模型", "Use this model"),
        ["hub.copy"] = ("複製指令", "Copy command"),
        ["hub.copied"] = ("已複製指令。", "Command copied."),
        ["hub.split"] = ("分割檔（ollama 可能無法直接拉取）", "split files (ollama may not pull these)"),
        ["help.hubfilter"] = ("分類與 huggingface.co/models 相同。每一類選一項，再點一次取消。格式（GGUF / MLX）由上面的框架決定。",
                              "Same categories as huggingface.co/models. One choice per category; click again to clear. The format (GGUF / MLX) follows the framework above."),
        ["help.hubsize"] = ("Hugging Face 的參數量篩選對 GGUF 模型庫不一定準確；是否放得下請看右側各版本的實際檔案大小。",
                            "The Hub's parameter filter is not reliable for GGUF repos; judge fit by the actual file sizes of each build."),
        ["help.hubfiles"] = ("「適合」表示檔案大小加約 20% 放得進你的顯卡可用記憶體。",
                             "“Fits” means file size plus ~20% is within your usable GPU memory."),

        ["hub.show"] = ("顯示結果", "Show results"),
        ["hub.any"] = ("（不限）", "(any)"),
        ["hub.type"] = ("可直接打字篩選", "type to filter"),
        ["fw.set"] = ("框架已設為 {0}。", "Framework set to {0}."),
        ["fw.nopull"] = ("目前框架是 {0}，請自行執行：{1}", "The framework is {0}; run this yourself: {1}"),

        ["gpu.integrated"] = ("內建", "integrated"),
        ["gpu.pick"] = ("顯卡", "Graphics card"),
        ["gpu.strata"] = ("Strata 顯卡", "Strata cards"),
        ["gpu.strata.auto"] = ("不勾選 = 由 Strata 自動分配", "none ticked = Strata assigns them"),
        ["gpu.strata.small"] = ("依 Strata 文件，8 GB 以下的顯卡與其他卡併用不受支援。", "Per Strata's docs, a card under 8 GB is not supported alongside others."),
        ["gpu.set"] = ("顯卡已設定：{0}", "Graphics card set: {0}"),
        ["gpu.auto"] = ("自動", "automatic"),
        ["help.gpu"] = ("自動偵測所有顯卡。模型是否放得下以選取的卡計算；預設是顯示記憶體最大的獨立顯卡。Strata 例外：它可多卡分工，模型也不必整個放進顯示記憶體。",
                        "All cards are detected. Model fit is judged against the selected one (default: the discrete card with most VRAM). Strata is the exception: it can split across cards and models need not fit in VRAM."),
        ["help.stratafit"] = ("Strata 不要求模型整個放進顯示記憶體。依其文件，6 GB 顯卡即可啟動 Qwen4 模型包；其他模型需求不同，請看模型頁。",
                              "Strata does not need the model to fit in VRAM. Per its docs a 6 GB card starts the Qwen4 packs; other models differ, so check the model page."),

        ["menu.params"] = ("參數設定", "Parameters"),
        ["params.desc"] = ("依所選框架列出可調參數。留空代表沿用框架預設；可直接在這裡啟動伺服器，或複製指令自行執行。",
                           "Options for the chosen framework. Blank keeps the framework's default; start the server right here, or copy the command and run it yourself."),
        ["params.options"] = ("可調參數", "Options"),
        ["params.command"] = ("啟動指令", "Launch command"),
        ["params.default"] = ("（預設）", "(default)"),
        ["params.bad"] = ("{0} 的值無效，可用：{1}", "Invalid value for {0}; expected {1}"),
        ["params.reset"] = ("全部回到預設", "Reset to defaults"),
        ["params.apply"] = ("將 ollama 環境變數寫入使用者設定", "Write ollama variables to user environment"),
        ["params.saved"] = ("已儲存。", "Saved."),
        ["params.pick"] = ("選一個參數來修改", "Pick an option to change"),
        ["help.params"] = ("參數名稱依各框架官方文件或原始碼（2026-12）。版本不同時可能有差異，請以你安裝版本的 --help 為準。",
                           "Names follow each project's docs or source (2026-12). Versions differ, so check --help of your installed build."),

        ["menu.install"] = ("安裝元件", "Components"),
        ["inst.desc"] = ("檢查哪些工具與框架尚未安裝，由你決定要裝哪些。預設不勾選任何項目。",
                         "See which tools and frameworks are missing and choose what to install. Nothing is pre-selected."),
        ["inst.base"] = ("基礎工具", "Base tools"),
        ["inst.frameworks"] = ("模型框架", "Model frameworks"),
        ["inst.yes"] = ("已安裝", "installed"),
        ["inst.no"] = ("未安裝", "not installed"),
        ["inst.manual"] = ("此系統尚不支援自動安裝", "no automatic install on this system"),
        ["inst.unsupported"] = ("此電腦不支援", "not supported here"),
        ["inst.selected"] = ("下一步：安裝所選", "Next: install selected"),
        ["inst.review"] = ("確認後會依序執行以下安裝（即表示接受這些軟體的授權條款）：", "After you confirm, these installs run in order (which accepts the license terms of the software):"),
        ["inst.confirm"] = ("確認安裝", "Confirm install"),
        ["inst.recheck"] = ("重新檢查", "Check again"),
        ["inst.started"] = ("已開啟終端機視窗執行安裝；授權條款與權限提示請在該視窗回覆。完成後請重新開啟本程式。",
                            "A terminal window is running the install; answer any terms or permission prompts there. Reopen this app afterwards."),
        ["inst.terminal"] = ("以下項目會在終端機視窗執行：", "These run in a terminal window:"),
        ["inst.done"] = ("{0} 安裝完成。", "{0} installed."),
        ["inst.failed"] = ("{0} 安裝未完成（代碼 {1}）。", "{0} was not installed (exit code {1})."),
        ["inst.path"] = ("新安裝的指令需重新開啟終端機或本程式後才偵測得到。", "Reopen the terminal or app so new commands are detected."),
        ["inst.hint"] = ("此框架尚未安裝，可到「設定 > 安裝元件」選擇是否安裝。", "This framework is not installed; see Settings > Components."),
        ["help.install"] = ("勾選要裝的項目，看過腳本後確認。Windows 用 winget 與官方下載點；vLLM / SGLang 裝在 WSL。只有你勾選並確認的項目才會執行。",
                            "Tick items, review the script, confirm. Windows uses winget and official downloads; vLLM / SGLang go into WSL. Only what you confirm runs."),

        ["inst.retry"] = ("{0} 尚未完成。可依上方訊息處理後重試。", "{0} did not finish. Fix what is reported above and retry."),
        ["inst.all"] = ("勾選全部缺少的項目", "Tick everything missing"),
        ["inst.script"] = ("查看將執行的腳本", "Review the script"),
        ["dl.button"] = ("下載模型", "Download"),
        ["dl.confirm"] = ("確認下載", "Confirm download"),
        ["dl.review"] = ("約 {0} GB。將執行：", "About {0} GB. This will run:"),
        ["dl.auto"] = ("此框架會在第一次啟動時自動下載模型。", "This framework downloads the model itself on first start."),
        ["dl.started"] = ("已開啟終端機視窗下載；中斷後再按一次可續傳。", "A terminal window is downloading; press again to resume if interrupted."),

        ["menu.agents"] = ("代理工具", "Agent tools"),
        ["menu.monitor"] = ("資源監看", "Monitor"),
        ["agent.desc"] = ("自動偵測已安裝的開源代理工具，依各自的官方格式加入本機模型與 MCP 伺服器。只改本工具的欄位並先備份原檔；Hermes 與 Aider 只能設定一個模型，原本的會被取代。",
                          "Finds the open-source agent tools you have and adds the local model and MCP servers in each one's own format. Only this tool's entries change and the old file is backed up; Hermes and Aider hold a single model, so theirs is replaced."),
        ["agent.target"] = ("目標工具與端點", "Tool and endpoint"),
        ["agent.tool"] = ("工具", "Tool"),
        ["agent.url"] = ("API 位址", "API base URL"),
        ["agent.context"] = ("上下文長度", "Context length"),
        ["agent.file"] = ("設定檔", "Config file"),
        ["agent.preview"] = ("預覽變更", "Preview changes"),
        ["agent.write"] = ("自動修改設定", "Apply to config"),
        ["agent.install"] = ("安裝這些工具", "Install these tools"),
        ["agent.new"] = ("將建立：{0}", "Will create: {0}"),
        ["agent.merge"] = ("將合併到現有檔案（先備份）：{0}", "Will merge into the existing file (backed up first): {0}"),
        ["agent.done"] = ("已寫入 {0}\n啟動腳本：{1}", "Wrote {0}\nStart script: {1}"),
        ["agent.run"] = ("啟動指令：{0}", "Run: {0}"),
        ["agent.auto"] = ("一鍵設定偵測到的工具", "Set up every detected tool"),
        ["agent.found"] = ("已偵測到", "found"),
        ["agent.missing"] = ("未偵測到", "not found"),
        ["agent.none"] = ("沒有偵測到支援的代理工具。可用 ezmcp install <名稱> 安裝，例如 ezmcp install opencode。", "No supported agent tool found. Install one with ezmcp install <name>, e.g. ezmcp install opencode."),
        ["agent.skipped"] = ("{0}：略過。{1}", "{0}: skipped. {1}"),
        ["agent.failed"] = ("{0}：未變更。{1}", "{0}: not changed. {1}"),
        ["agent.replaces"] = ("會取代目前的預設模型：{0}", "Replaces the current default model: {0}"),
        ["agent.keepsmodel"] = ("它只能設定一個模型，目前是 {0}。要改用本機模型，請單獨設定這個工具，或加上 --replace。", "It holds a single model, now {0}. To switch it to the local model, set this tool up by itself or add --replace."),
        ["agent.shape"] = ("現有設定的 {0} 不是預期的格式，未做任何變更：{1}", "The existing {0} is not in the expected form; nothing changed: {1}"),
        ["agent.note.context"] = ("提醒：尚未設定上下文長度，先以 {0} 計算；請到參數設定填入伺服器實際使用的值。", "Note: no context length is set, so {0} is assumed; enter the server's real value in Parameters."),
        ["agent.note.hermes"] = ("提醒：Hermes 要求上下文至少 64000，較小時會拒絕啟動。請選用支援這個長度的模型，並到參數設定調高（例如 65536）。", "Note: Hermes needs a context of at least 64000 and will not start below that. Pick a model that supports it and raise the value in Parameters (e.g. 65536)."),
        ["agent.note.responses"] = ("提醒：Codex 只用 /v1/responses 介面，模型伺服器必須支援（例如新版 ollama、vLLM、LM Studio）。", "Note: Codex only uses the /v1/responses API, so the model server must offer it (recent ollama, vLLM and LM Studio do)."),
        ["agent.note.codexmcp"] = ("提醒：llama.cpp 會忽略 Codex 的 MCP 工具，模型看不到這些伺服器。", "Note: llama.cpp ignores Codex's MCP tools, so the model will not see these servers."),
        ["agent.note.cline"] = ("提醒：Cline 會把啟動時指定的模型記成新的預設值。", "Note: Cline remembers the model given at start as its new default."),
        ["agent.backup"] = ("備份：{0}", "Backup: {0}"),
        ["agent.badendpoint"] = ("API 位址或模型名稱無效；請先選擇模型。", "Invalid API URL or model name; pick a model first."),
        ["agent.jsonc"] = ("偵測到 {0}（可能含註解），為避免覆寫請手動合併。", "Found {0} (may hold comments); merge by hand to avoid losing them."),
        ["agent.unreadable"] = ("無法解析現有設定檔（可能含註解），未做任何變更：{0}", "Could not parse the existing file (it may hold comments); nothing changed: {0}"),
        ["agent.yaml"] = ("現有設定的 {0} 寫法無法安全合併，未做任何變更。", "The existing {0} entry cannot be merged safely; nothing changed."),
        ["mon.desc"] = ("每 2 秒更新一次，只讀取不變更任何東西。", "Refreshes every 2 seconds; read-only."),
        ["mon.system"] = ("系統", "System"),
        ["mon.running"] = ("執行中的模型與程序", "Running models and processes"),
        ["mon.none"] = ("目前沒有偵測到模型相關程序。", "No model processes detected."),
        ["mon.nogpu"] = ("沒有可讀取的 NVIDIA 顯卡資訊。", "No NVIDIA readings available."),
        ["mon.quit"] = ("按任意鍵返回", "Press any key to return"),
        ["help.agents"] = ("端點依目前框架的預設埠號與你的參數推得，可自行修改。", "The endpoint follows the framework's default port and your options; edit as needed."),
        ["help.context"] = ("代理工具需要較大的上下文；Hermes 文件要求至少 64000。", "Agents need a large context; Hermes documents a 64000 minimum."),
        ["help.monitor"] = ("使用 nvidia-smi 讀取；AMD / Intel 顯卡暫不顯示即時用量。", "Read through nvidia-smi; live AMD / Intel usage is not shown."),

        ["menu.deploy"] = ("部署整合包", "Deploy bundle"),
        ["deploy.desc"] = ("產生使用者端一鍵設定包與伺服器啟動腳本。模型伺服器只留在本機，使用者經由需要金鑰的閘道連線。",
                           "Creates a one-click client package and the server start script. The model server stays local; clients go through a key-checking gateway."),
        ["deploy.options"] = ("可選設定", "Options"),
        ["deploy.expose"] = ("連線範圍", "Reachable from"),
        ["deploy.local"] = ("僅本機（預設）", "This computer only (default)"),
        ["deploy.lan"] = ("區域網路", "Local network"),
        ["deploy.public"] = ("公開到外網", "Public internet"),
        ["deploy.url"] = ("公開網址 (https)", "Public URL (https)"),
        ["deploy.urlhint"] = ("留空則使用 Tailscale Funnel", "empty = use Tailscale Funnel"),
        ["fetch.plan"] = ("下載 {0} 並開啟安裝程式", "download {0} and open the installer"),
        ["fetch.from"] = ("下載：{0}", "Downloading: {0}"),
        ["fetch.loading"] = ("正在下載 {0}：{1} / {2} MB", "Downloading {0}: {1} / {2} MB"),
        ["fetch.approve"] = ("已開啟 {0} 的安裝程式，請在跳出的視窗按同意完成安裝。", "The {0} installer is open: approve it in the window that appeared."),
        ["fetch.notdone"] = ("{0} 的安裝程式已結束，但沒有完成安裝。", "The {0} installer closed without installing it."),
        ["fetch.broken"] = ("{0} 下載不完整，請重試。", "The {0} download is damaged; try again."),
        ["fetch.unsigned"] = ("{0} 安裝檔的數位簽章不符，已刪除且沒有執行。", "The {0} installer does not carry the expected signature; it was deleted and not run."),

        ["menu.setup"] = ("自動建置", "Auto setup"),
        ["setup.desc"] = ("軟體會自己下載並安裝缺少的環境、準備模型、啟動伺服器並完成設定。需要權限時，請在跳出的視窗按同意。",
                          "Downloads and installs what is missing, gets a model, starts the server and writes the settings. Approve the permission windows that appear."),
        ["setup.welcome"] = ("初始設定", "First-time setup"),
        ["setup.checkingpc"] = ("正在檢查這台電腦的環境…", "Checking this computer…"),
        ["setup.options"] = ("選項", "Options"),
        ["setup.clients"] = ("加入 MCP 伺服器到", "Add MCP servers to"),
        ["setup.agentsbox"] = ("設定偵測到的代理工具", "Set up the agent tools found here"),
        ["setup.autostart"] = ("開啟本程式時自動啟動模型伺服器", "Start the model server when this app opens"),
        ["setup.will"] = ("將會執行", "What will happen"),
        ["setup.will.install"] = ("安裝 {0}：{1}", "Install {0}: {1}"),
        ["setup.will.none"] = ("{0}：此系統尚不支援自動安裝", "{0}: cannot be installed automatically on this system"),
        ["setup.will.model"] = ("下載模型 {0}{1}", "Download the model {0}{1}"),
        ["setup.will.server"] = ("在背景啟動 {0} 伺服器（關閉本程式後仍會繼續執行）", "Start the {0} server in the background (it keeps running after this app is closed)"),
        ["setup.will.framework"] = ("把模型框架從 {0} 改為 {1}", "Switch the model framework from {0} to {1}"),
        ["setup.will.mcp"] = ("加入 MCP 伺服器 {0} 到 {1}（先備份，不更動既有項目）", "Add the MCP servers {0} to {1} (backed up first, existing entries untouched)"),
        ["setup.will.agents"] = ("設定代理工具：{0}（先備份）", "Set up agent tools: {0} (backed up first)"),
        ["setup.consent"] = ("按下開始即表示你同意安裝上列軟體，並接受它們的授權條款。", "By pressing start you agree to install the software listed above and accept its license terms."),
        ["setup.start"] = ("開始自動建置", "Start"),
        ["setup.later"] = ("稍後再說", "Not now"),
        ["setup.stop"] = ("停止", "Stop"),
        ["setup.retry"] = ("重試未完成的項目", "Retry what is missing"),
        ["setup.again"] = ("回到選項", "Back to options"),
        ["setup.progress"] = ("進度", "Progress"),
        ["setup.ok"] = ("全部完成，可以開始使用了。MCP 用戶端與代理工具請重新啟動一次。", "All done and ready to use. Restart your MCP client and agent tools once."),
        ["setup.partly"] = ("有項目未完成，請看上方說明後重試。已完成的部分不會重做。", "Some steps did not finish; see above and retry. Finished steps are not repeated."),
        ["setup.stage.tools"] = ("基礎工具", "Base tools"),
        ["setup.stage.framework"] = ("模型框架", "Model framework"),
        ["setup.stage.server"] = ("模型伺服器", "Model server"),
        ["setup.stage.model"] = ("模型", "Model"),
        ["setup.stage.mcp"] = ("MCP 伺服器", "MCP servers"),
        ["setup.stage.agents"] = ("代理工具", "Agent tools"),
        ["setup.present"] = ("已具備，不需處理", "already in place"),
        ["setup.installing"] = ("正在安裝 {0}…如跳出權限視窗請按同意", "Installing {0}… approve the permission window if one appears"),
        ["setup.installed"] = ("已安裝：{0}", "installed: {0}"),
        ["setup.notinstalled"] = ("沒有完成安裝：{0}。原因請看紀錄，按重試會再次下載並開啟安裝。", "not installed: {0}. The log says why; retry downloads and opens the installer again."),
        ["setup.hasmodel"] = ("{0} 已下載", "{0} is already downloaded"),
        ["setup.nospace"] = ("磁碟空間不足：{0} 約需 {1} GB，目前剩 {2} GB。請改選較小的模型。", "Not enough disk space: {0} needs about {1} GB, {2} GB is free. Pick a smaller model."),
        ["setup.noclient"] = ("沒有選擇 MCP 用戶端", "no MCP client selected"),
        ["setup.noagent"] = ("沒有要設定的代理工具", "no agent tool to set up"),
        ["setup.blocked"] = ("前面的步驟未完成，已略過", "skipped because an earlier step did not finish"),
        ["setup.stopped"] = ("已停止", "stopped"),
        ["setup.checking"] = ("正在測試 {0}（第一次會下載套件）", "Testing {0} (the first time downloads its package)"),
        ["setup.mcpok"] = ("{0}：可以正常啟動", "{0}: starts correctly"),
        ["setup.mcpbad"] = ("{0}：無法啟動（{1}）", "{0}: does not start ({1})"),
        ["setup.mcpdone"] = ("已加入並測試：{0}", "added and tested: {0}"),
        ["setup.mcpmissing"] = ("{0} 個伺服器沒有寫入 {1}", "{0} server(s) not written to {1}"),
        ["setup.badconfig"] = ("設定檔格式有誤，為免遺失內容沒有更動：{0}", "The config file is not valid JSON, so it was left alone: {0}"),
        ["setup.noanswer"] = ("沒有回應", "no answer"),
        ["setup.none"] = ("不需要任何動作，環境已就緒。", "Nothing to do: everything is in place."),

        ["server.title"] = ("模型伺服器", "Model server"),
        ["server.start"] = ("啟動伺服器", "Start server"),
        ["server.stop"] = ("停止伺服器", "Stop server"),
        ["server.already"] = ("{0} 已在執行：{1}", "{0} is already running: {1}"),
        ["server.ready"] = ("{0} 已啟動：{1}", "{0} is running: {1}"),
        ["server.starting"] = ("正在啟動 {0}…（紀錄：{1}）", "Starting {0}… (log: {1})"),
        ["server.failed"] = ("{0} 沒有啟動成功：{1}（紀錄：{2}）", "{0} did not start: {1} (log: {2})"),
        ["server.cannot"] = ("{0} 還不能自動啟動：請先選擇模型。Strata 需要在終端機回答問題，無法自動啟動。", "{0} cannot be started automatically yet: pick a model first. Strata asks questions in the terminal, so it cannot be automated."),
        ["server.off"] = ("{0} 沒有在執行", "{0} is not running"),
        ["server.stopped"] = ("已停止伺服器", "Server stopped"),
        ["server.notours"] = ("沒有由本程式啟動的伺服器", "No server was started from here"),

        ["step.title"] = ("開始使用", "Getting started"),
        ["step.framework"] = ("安裝 {0}", "Install {0}"),
        ["step.framework.hint"] = ("到「設定 > 安裝元件」（指令列：ezmcp install）", "Settings > Components (command line: ezmcp install)"),
        ["step.model"] = ("準備模型", "Get a model"),
        ["step.model.ollama"] = ("到「模型」頁下載（指令列：ezmcp models pull）", "Models page (command line: ezmcp models pull)"),
        ["step.model.hint"] = ("到「模型庫」挑選（指令列：ezmcp search）", "Model hub (command line: ezmcp search)"),
        ["step.server"] = ("啟動模型伺服器", "Start the model server"),
        ["step.server.hint"] = ("到「參數設定」按「啟動伺服器」（指令列：{0}）", "Press Start server on the Parameters page (command line: {0})"),
        ["step.next"] = ("下一步：{0} - {1}", "Next: {0} - {1}"),
        ["step.done"] = ("已就緒，可以設定代理工具或產生部署整合包。", "Ready: set up an agent tool or build a deployment package."),
        ["step.go"] = ("前往", "Go"),
        ["mode.simple"] = ("簡易", "Simple"),
        ["mode.advanced"] = ("進階", "Advanced"),
        ["mode.title"] = ("設定模式", "Setup mode"),
        ["mode.simple.desc"] = ("只要選使用人數與是否開放外網，其餘由程式依框架自動設定。", "Pick how many people will use it and whether it is public; the rest is set for you."),
        ["mode.advanced.desc"] = ("自行調整埠號、網址、工具與每個框架的參數。", "Set the port, address, tools and every framework option yourself."),
        ["mode.users"] = ("同時使用人數", "People using it at once"),
        ["mode.people"] = ("{0} 人", "{0}"),
        ["mode.applied"] = ("已依 {0} 人設定：{1}", "Set for {0} people: {1}"),
        ["mode.nouser"] = ("此框架沒有並行設定，人數不會改變任何參數。", "This framework has no concurrency option, so the number changes nothing."),
        ["mode.toparams"] = ("調整參數", "Edit options"),
        ["deploy.port"] = ("閘道埠號", "Gateway port"),
        ["deploy.warnlan"] = ("同一網路的裝置可連線。流量是未加密的 HTTP，請只在信任的網路使用。", "Devices on this network can connect. Traffic is plain HTTP; use trusted networks only."),
        ["deploy.warnpublic"] = ("網路上任何人都能連到閘道，僅靠金鑰保護；持有整合包的人都能使用你的顯卡。", "Anyone on the internet can reach the gateway; only the key protects it. Whoever holds the package can use your GPU."),
        ["deploy.accept"] = ("我了解風險，要公開到外網", "I understand the risk; make it public"),
        ["deploy.build"] = ("產生整合包", "Build package"),
        ["deploy.open"] = ("開啟資料夾", "Open folder"),
        ["deploy.done"] = ("使用者端整合包：{0}\n伺服器啟動腳本：{1}\n使用者端連線位址：{2}", "Client package: {0}\nServer start script: {1}\nClient address: {2}"),
        ["deploy.keynote"] = ("整合包內含金鑰，請當作密碼保管。要撤銷時刪除 {0} 後重新產生，再重啟伺服器。", "The package holds the key; treat it like a password. To revoke, delete {0}, rebuild and restart the server."),
        ["deploy.badport"] = ("埠號需介於 1024 到 65535。", "Port must be between 1024 and 65535."),
        ["deploy.sameport"] = ("閘道埠號不可與模型伺服器相同。", "The gateway port must differ from the model server's."),
        ["deploy.nocli"] = ("找不到命令列程式（閘道由它執行），請先建置整個方案。", "Command line program not found (it runs the gateway); build the whole solution first."),
        ["deploy.nolan"] = ("偵測不到區域網路位址。", "No local network address found."),
        ["deploy.nourl"] = ("請填公開網址，或安裝並登入 Tailscale。", "Enter a public URL, or install and sign in to Tailscale."),
        ["deploy.https"] = ("公開網址必須是不含路徑的 https 網址。", "The public URL must be https without a path."),
        ["help.deploy"] = ("閘道只轉發 /v1 的對話與模型清單等路徑，不轉發下載或刪除模型的管理功能。", "The gateway forwards only /v1 chat and model routes, never model download or delete."),

        ["hub.dropped"] = ("此分類內沒有結果，已改為搜尋全部分類。", "Nothing in that category, so all categories were searched."),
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
        ["help.models"] = ("每個模型的估計大小與你的顯卡是否放得下。* 為目前使用中的模型。",
                           "Estimated size of each model and whether your GPU can hold it. * marks the model in use."),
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
  status              顯示目前進度與下一步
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
  framework [id]      顯示 / 設定模型框架 (ollama llamacpp vllm sglang lmstudio koboldcpp strata mlxlm mtplx omlx)
  gpu [n|auto]        列出 / 選擇顯卡（Strata 可用 0,1）
  params [名稱 值]    列出 / 設定目前框架的參數（值給 - 清除，params reset 全清）
  setup               自動建置：安裝環境、準備模型、啟動伺服器並完成設定（--dry-run 只預覽，--yes 不詢問，--no-agents 不設定代理工具）
  server start|stop|status  在背景啟動 / 停止 / 查看模型伺服器
  command             顯示目前的啟動指令
  monitor [--once]    即時資源監看
  deploy [--expose local|lan|public] [--url https://..] [--port 8787]  產生部署整合包
  gateway             需要金鑰的轉發閘道
  agent               列出支援的代理工具與偵測結果
  agent auto          一鍵設定所有偵測到的工具（--dry-run 只預覽，--yes 不詢問，--replace 允許取代 Hermes / Aider 的模型）
  agent <名稱>        設定單一工具：opencode codex qwen vibe goose cline kilo pi hermes aider
  install [id|all]    列出缺少的元件 / 以腳本安裝（會先確認，--dry-run 只顯示腳本）
  download <repo> [量化]  下載目前框架要用的模型（會先確認）
  search [文字]       搜尋 Hugging Face  --task --library --language --license --params --sort
  files <repo>        列出模型版本、大小與執行指令
  lang auto|zh|en     設定語言（auto 跟隨本機）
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
  status              show progress and the next step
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
  framework [id]      show / set the model framework (ollama llamacpp vllm sglang lmstudio koboldcpp strata mlxlm mtplx omlx)
  gpu [n|auto]        list / choose graphics cards (Strata accepts 0,1)
  params [name value] list / set framework options (- clears, params reset clears all)
  setup               auto setup: install the environment, get a model, start the server, write the settings (--dry-run previews, --yes skips the question, --no-agents leaves agent tools alone)
  server start|stop|status  run the model server in the background / stop it / show it
  command             print the launch command
  monitor [--once]    live resource monitor
  deploy [--expose local|lan|public] [--url https://..] [--port 8787]  build the deploy bundle
  gateway             key-checking forwarder
  agent               list the supported agent tools and which were found
  agent auto          set up every detected tool (--dry-run previews, --yes skips the question, --replace allows replacing Hermes / Aider's model)
  agent <name>        set up one tool: opencode codex qwen vibe goose cline kilo pi hermes aider
  install [id|all]    list components / install by script (asks first; --dry-run only shows it)
  download <repo> [quant] download a model for the current framework (asks first)
  search [text]       search Hugging Face  --task --library --language --license --params --sort
  files <repo>        list builds, sizes and run commands
  lang auto|zh|en     set language (auto follows the system)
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
