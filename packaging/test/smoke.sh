#!/usr/bin/env bash
# Uses an installed ezmcp the way a person would: bash packaging/test/smoke.sh [command]
# It writes settings into the home folder, so it only runs on throwaway machines (CI=true).
set -euo pipefail
[ "${CI:-}" = true ] || { echo "set CI=true, and only on a machine whose settings do not matter"; exit 2; }
ez="${1:-ezmcp}"
work="$(mktemp -d)"
gateway=
trap '[ -z "$gateway" ] || kill "$gateway" 2>/dev/null || true; rm -rf "$work"' EXIT
fail() { echo "FAILED: $*"; exit 1; }
step() { echo "== $*"; }

# stand-ins, so the result does not depend on what the machine has installed
mkdir "$work/bin"
for tool in npx codex opencode; do printf '#!/bin/sh\n' > "$work/bin/$tool"; chmod +x "$work/bin/$tool"; done
export PATH="$work/bin:$PATH"

step "status"
"$ez" --lang en status

step "choose a framework and model"
"$ez" framework ollama
"$ez" models set qwen2.5:7b

step "MCP config: a preview writes nothing, a build keeps other settings"
echo '{"keep":"me"}' > "$work/mcp.json"
cp "$work/mcp.json" "$work/before.json"
config="$work/mcp.json"
if command -v cygpath > /dev/null; then config="$(cygpath -w "$config")"; fi
"$ez" build --ids filesystem,memory --method npx --dry-run --path "$config"
cmp "$work/mcp.json" "$work/before.json" || fail "the preview changed the file"
"$ez" build --ids filesystem,memory --method npx --yes --path "$config"
grep -q '"keep"' "$work/mcp.json" || fail "an existing setting was lost"
grep -q 'server-filesystem' "$work/mcp.json" || fail "no MCP server was written"

step "agent tools: found, set up, and unchanged by a second run"
codex="$HOME/.codex/ezmcp.config.toml"
"$ez" agent auto --dry-run --ids filesystem,memory
[ ! -e "$codex" ] || fail "the preview wrote $codex"
"$ez" agent auto --yes --ids filesystem,memory
grep -q 'qwen2.5:7b' "$codex" || fail "Codex was not pointed at the model"
grep -q 'ezmcp/qwen2.5:7b' "$HOME/.config/opencode/opencode.json" || fail "OpenCode was not pointed at the model"
cp "$codex" "$work/first.toml"
"$ez" agent auto --yes --ids filesystem,memory
cmp "$codex" "$work/first.toml" || fail "a second run changed the file"

step "deploy package and gateway"
"$ez" deploy --ids filesystem,memory
[ -s "$HOME/.ezmcp/deploy/client.zip" ] || fail "no client.zip"
"$ez" gateway --port 18787 --listen 127.0.0.1 --target http://127.0.0.1:9 > "$work/gateway.log" 2>&1 &
gateway=$!
code() { curl -s -o /dev/null -m 10 -w '%{http_code}' "$@" http://127.0.0.1:18787/v1/models || true; }
for _ in $(seq 30); do [ "$(code)" = 000 ] || break; sleep 1; done
without="$(code)"
with="$(code -H "Authorization: Bearer $(tr -d '\r\n' < "$HOME/.ezmcp/gateway.key")")"
echo "without key: $without, with key: $with (no model server is running)"
[ "$without" = 401 ] || { cat "$work/gateway.log"; fail "the gateway let a request without a key through"; }
[ "$with" = 502 ] || { cat "$work/gateway.log"; fail "the gateway did not accept its own key"; }

echo "smoke test passed"
