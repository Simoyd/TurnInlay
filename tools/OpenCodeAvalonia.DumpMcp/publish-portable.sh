#!/usr/bin/env bash
set -euo pipefail
# Managed-only build; never invokes Windows tooling or a Windows-RID packaging route.
root="$(git -C "$(dirname "${BASH_SOURCE[0]}")" rev-parse --show-toplevel)"
project="$root/tools/OpenCodeAvalonia.DumpMcp/OpenCodeAvalonia.DumpMcp.csproj"
output="$root/artifacts/dump-mcp/delivery"
export NUGET_PACKAGES="$root/artifacts/dump-mcp/nuget"
export NUGET_HTTP_CACHE_PATH="$root/artifacts/dump-mcp/nuget-http"
dotnet publish "$project" -c Release -p:UseAppHost=false --self-contained false \
    -p:RestorePackagesPath="$NUGET_PACKAGES" --output "$output" --nologo
for required in OpenCodeAvalonia.DumpMcp.dll OpenCodeAvalonia.DumpMcp.deps.json OpenCodeAvalonia.DumpMcp.runtimeconfig.json Microsoft.Extensions.AI.Abstractions.dll ModelContextProtocol.dll ModelContextProtocol.Core.dll ModelContextProtocol.AspNetCore.dll Start-DumpMcp.cmd Start-DumpMcp.ps1 Test-Unicode.cmd README.md; do
    test -s "$output/$required" || { printf 'Missing delivery file: %s\n' "$required" >&2; exit 1; }
done
printf 'Portable managed delivery: %s\nWindows execution: not run. Launch Start-DumpMcp.cmd only from a Windows-native operator context.\n' "$output"
