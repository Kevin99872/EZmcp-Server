; Windows installer, compiled by packaging/build.py. Installs for the current user, so no administrator rights are needed.
#define Name "EZmcp-Server"

[Setup]
AppId={{6B0E2C5B-6C0B-4E0B-9E55-2B7E3C1C9A41}
AppName={#Name}
AppVersion={#Version}
AppPublisher=Kevin99872
AppPublisherURL=https://github.com/Kevin99872/EZmcp-Server
AppSupportURL=https://github.com/Kevin99872/EZmcp-Server/issues
VersionInfoVersion={#Version}
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#Name}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\assets\mcp.ico
UninstallDisplayIcon={app}\{#Name}.exe
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
ChangesEnvironment=yes
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "compiler:Default.isl"

[LangOptions]
zh.LanguageName=繁體中文
zh.LanguageID=$0404
zh.DialogFontName=Microsoft JhengHei UI

[Tasks]
Name: "desktop"; Description: "{cm:Desktop}"; Flags: unchecked
Name: "path"; Description: "{cm:AddPath}"

[Files]
Source: "{#App}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Name}.exe"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\{#Name}.exe"; Tasks: desktop

[Run]
Filename: "{app}\{#Name}.exe"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[CustomMessages]
en.Desktop=Create a desktop shortcut
en.AddPath=Add the ezmcp command to PATH
en.Launch=Open EZmcp-Server
zh.Desktop=建立桌面捷徑
zh.AddPath=將 ezmcp 指令加入 PATH
zh.Launch=開啟 EZmcp-Server

[Messages]
zh.SetupAppTitle=安裝
zh.SetupWindowTitle=安裝 %1
zh.UninstallAppTitle=解除安裝
zh.UninstallAppFullTitle=解除安裝 %1
zh.NameAndVersion=%1 %2
zh.InformationTitle=資訊
zh.ConfirmTitle=確認
zh.ErrorTitle=錯誤
zh.ExitSetupTitle=結束安裝
zh.ExitSetupMessage=安裝尚未完成。現在結束的話，程式不會安裝。%n%n要結束安裝嗎？
zh.SelectLanguageTitle=選擇安裝語言
zh.SelectLanguageLabel=選擇安裝時使用的語言。
zh.ButtonBack=上一步(&B)
zh.ButtonNext=下一步(&N)
zh.ButtonInstall=安裝(&I)
zh.ButtonOK=確定
zh.ButtonCancel=取消
zh.ButtonYes=是(&Y)
zh.ButtonNo=否(&N)
zh.ButtonFinish=完成(&F)
zh.ButtonBrowse=瀏覽(&B)...
zh.ButtonWizardBrowse=瀏覽(&R)...
zh.ButtonNewFolder=新增資料夾(&M)
zh.ClickNext=按「下一步」繼續，或按「取消」結束安裝。
zh.BrowseDialogTitle=瀏覽資料夾
zh.BrowseDialogLabel=選擇資料夾，然後按「確定」。
zh.NewFolderName=新增資料夾
zh.WizardSelectDir=選擇安裝位置
zh.SelectDirDesc=要將 [name] 安裝在哪裡？
zh.SelectDirLabel3=[name] 會安裝到以下資料夾。
zh.SelectDirBrowseLabel=按「下一步」繼續。要換資料夾請按「瀏覽」。
zh.DiskSpaceGBLabel=至少需要 [gb] GB 的可用空間。
zh.DiskSpaceMBLabel=至少需要 [mb] MB 的可用空間。
zh.DirExistsTitle=資料夾已存在
zh.DirExists=資料夾：%n%n%1%n%n已經存在。仍要安裝到這個資料夾嗎？
zh.WizardSelectTasks=選擇附加工作
zh.SelectTasksDesc=要執行哪些附加工作？
zh.SelectTasksLabel2=選擇安裝 [name] 時要一併執行的工作，然後按「下一步」。
zh.WizardReady=準備安裝
zh.ReadyLabel1=已準備好在你的電腦上安裝 [name]。
zh.ReadyLabel2a=按「安裝」開始，或按「上一步」檢查或變更設定。
zh.ReadyLabel2b=按「安裝」開始。
zh.ReadyMemoDir=安裝位置：
zh.ReadyMemoTasks=附加工作：
zh.WizardPreparing=正在準備安裝
zh.PreparingDesc=正在準備在你的電腦上安裝 [name]。
zh.ApplicationsFound=以下程式正在使用需要更新的檔案，建議讓安裝程式自動關閉。
zh.ApplicationsFound2=以下程式正在使用需要更新的檔案，建議讓安裝程式自動關閉。安裝完成後會嘗試重新開啟。
zh.CloseApplications=自動關閉這些程式(&A)
zh.DontCloseApplications=不要關閉這些程式(&D)
zh.WizardInstalling=正在安裝
zh.InstallingLabel=正在安裝 [name]，請稍候。
zh.FinishedHeadingLabel=[name] 安裝完成
zh.FinishedLabelNoIcons=[name] 已安裝到你的電腦。
zh.FinishedLabel=[name] 已安裝到你的電腦，可從開始功能表開啟。
zh.ClickFinish=按「完成」結束安裝。
zh.StatusClosingApplications=正在關閉程式...
zh.StatusCreateDirs=正在建立資料夾...
zh.StatusExtractFiles=正在解壓縮檔案...
zh.StatusCreateIcons=正在建立捷徑...
zh.StatusSavingUninstall=正在儲存解除安裝資訊...
zh.StatusRollback=正在復原變更...
zh.ConfirmUninstall=確定要移除 %1 嗎？你的設定（.ezmcp 資料夾）會保留。
zh.UninstallStatusLabel=正在從你的電腦移除 %1，請稍候。
zh.UninstalledAll=已移除 %1。
zh.UninstalledMost=已移除 %1，但有些檔案無法刪除，可以自行刪除。
zh.WizardUninstalling=解除安裝狀態
zh.StatusUninstalling=正在解除安裝 %1...
en.ConfirmUninstall=Remove %1? Your settings (the .ezmcp folder) are kept.

[Code]
const Env = 'Environment';

{ Path without the entry for Dir; every other entry stays exactly as it was }
function Without(Path, Dir: String): String;
var
  P: Integer;
begin
  Result := ';' + Path + ';';
  P := Pos(';' + Lowercase(Dir) + ';', Lowercase(Result));
  if P = 0 then
    Result := Path
  else
  begin
    Delete(Result, P, Length(Dir) + 1);
    Result := Copy(Result, 2, Length(Result) - 2);
  end;
end;

procedure CurStepChanged(Step: TSetupStep);
var
  Path: String;
begin
  if (Step <> ssPostInstall) or not WizardIsTaskSelected('path') then exit;
  if not RegQueryStringValue(HKCU, Env, 'Path', Path) then Path := '';
  if Pos(';' + Lowercase(ExpandConstant('{app}')) + ';', ';' + Lowercase(Path) + ';') > 0 then exit;
  { a closing ; is kept, so that removing the entry gives back the very same value }
  if (Path <> '') and (Path[Length(Path)] = ';') then
    Path := Path + ExpandConstant('{app}') + ';'
  else if Path <> '' then
    Path := Path + ';' + ExpandConstant('{app}')
  else
    Path := ExpandConstant('{app}');
  RegWriteExpandStringValue(HKCU, Env, 'Path', Path);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Path, Left: String;
begin
  if (Step <> usUninstall) or not RegQueryStringValue(HKCU, Env, 'Path', Path) then exit;
  Left := Without(Path, ExpandConstant('{app}'));
  if Left <> Path then RegWriteExpandStringValue(HKCU, Env, 'Path', Left);
end;
