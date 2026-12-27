# Installs, uses and removes the Windows version. Usage: windows.ps1 <setup.exe> <folder for screenshots>
param([Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$Shots)
$ErrorActionPreference = 'Stop'
if ($env:CI -ne 'true') { throw 'only for throwaway machines' }
$app = "$env:LOCALAPPDATA\Programs\EZmcp-Server"
$shortcut = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\EZmcp-Server.lnk"
function Get-UserPath { (Get-Item HKCU:\Environment).GetValue('Path', '', 'DoNotExpandEnvironmentNames') }
function Assert-That($Condition, $Message) { if (-not $Condition) { throw "FAILED: $Message" }; "ok: $Message" }
function Invoke-Quietly($File) {
    $p = Start-Process $File -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru
    if (-not $p.WaitForExit(180000)) { throw "$File did not finish" }
    if ($p.ExitCode -ne 0) { throw "$File ended with $($p.ExitCode)" }
}

$before = Get-UserPath
Invoke-Quietly $Setup
Assert-That (Test-Path $shortcut) 'Start menu shortcut'
Assert-That ((Get-UserPath).Split(';') -contains $app) 'ezmcp is on PATH'

# hide the .NET that is already on the test machine
$env:DOTNET_ROOT = 'C:\none'
$bash = "$env:ProgramFiles\Git\bin\bash.exe"
& $bash "$PSScriptRoot/smoke.sh" ("$app\ezmcp.exe" -replace '\\', '/')
if ($LASTEXITCODE -ne 0) { throw 'smoke test failed' }

$gui = Start-Process "$app\EZmcp-Server.exe" -PassThru
foreach ($i in 1..40) { Start-Sleep 1; $gui.Refresh(); if ($gui.HasExited -or $gui.MainWindowTitle) { break } }
Assert-That (-not $gui.HasExited -and $gui.MainWindowTitle -like 'EZmcp-Server*') 'the desktop app opened its window'
Start-Sleep 5
Assert-That (-not $gui.HasExited) 'the desktop app keeps running'
try {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    [Drawing.Graphics]::FromImage($image).CopyFromScreen(0, 0, 0, 0, $image.Size)
    $image.Save((Join-Path (Resolve-Path $Shots) "windows-$([Environment]::OSVersion.Version.Build).png"))
} catch { "(no screenshot: $_)" }
Stop-Process -Id $gui.Id
$gui.WaitForExit()

Invoke-Quietly "$app\unins000.exe"
foreach ($i in 1..20) { if (-not (Test-Path $app)) { break }; Start-Sleep 1 }  # the uninstaller finishes from a copy of itself
Assert-That (-not (Test-Path $app)) 'the program folder is gone'
Assert-That (-not (Test-Path $shortcut)) 'the shortcut is gone'
"PATH before: [$before]"
"PATH now:    [$(Get-UserPath)]"
Assert-That ((Get-UserPath) -ceq $before) 'PATH is exactly as before'
Assert-That (Test-Path "$HOME\.ezmcp") 'settings are kept'
'package test passed'
