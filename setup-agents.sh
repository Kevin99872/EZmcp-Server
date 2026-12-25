#!/bin/sh
# Finds the open-source agent CLIs on this computer and points them at the local model.
# sh setup-agents.sh --dry-run   preview only          sh setup-agents.sh --yes   do not ask
# sh setup-agents.sh codex       one tool only
if ! dotnet --list-sdks 2>/dev/null | grep -Eq '^[1-9][0-9]+\.'; then
    echo ".NET 10 SDK is required: https://dotnet.microsoft.com/download/dotnet/10.0"
    exit 1
fi
case "${1:-}" in ''|-*) tool=auto ;; *) tool=$1; shift ;; esac
exec dotnet run --project "$(dirname "$0")/src/EZmcpServer.Cli" -- agent "$tool" "$@"
