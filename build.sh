#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
DOTNET_BIN="${DOTNET_BIN:-$SCRIPT_DIR/.dotnet/dotnet}"
export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$SCRIPT_DIR/.dotnet-home}"
export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1

if [[ ! -x "$DOTNET_BIN" ]]; then
  DOTNET_BIN="$(command -v dotnet || true)"
fi
if [[ -z "$DOTNET_BIN" ]]; then
  echo "Install .NET 8 or set DOTNET_BIN." >&2
  exit 1
fi

"$DOTNET_BIN" run --project "$SCRIPT_DIR/tests/EasyDictate.Core.Tests/EasyDictate.Core.Tests.csproj" -c Release
"$DOTNET_BIN" publish "$SCRIPT_DIR/src/EasyDictate.App/EasyDictate.App.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "$SCRIPT_DIR/artifacts/win-x64"
