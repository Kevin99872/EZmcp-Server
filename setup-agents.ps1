# Finds the open-source agent CLIs on this computer and points them at the local model.
# .\setup-agents.ps1 --dry-run   preview only          .\setup-agents.ps1 --yes   do not ask
# .\setup-agents.ps1 codex       one tool only
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })) {
    Write-Host '.NET 10 SDK is required: winget install --id Microsoft.DotNet.SDK.10 -e' -ForegroundColor Yellow
    exit 1
}
$tool, $rest = if ($args.Count -gt 0 -and $args[0] -notlike '-*') { $args[0]; $args | Select-Object -Skip 1 } else { 'auto'; $args }
dotnet run --project (Join-Path $PSScriptRoot 'src/EZmcpServer.Cli') -- agent $tool @rest
exit $LASTEXITCODE
