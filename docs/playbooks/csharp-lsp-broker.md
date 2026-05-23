# C# LSP Broker

This playbook covers the repo-local C# LSP broker under `tools/OpenCodeAvalonia.LspBroker`. The broker is non-product tooling for write-mode task worktrees; it is not a public runtime/control contract and it is not a global `oca-lsp` install.

## Scope

- Use the broker only from an assigned task worktree during implementation or validation work.
- Do not use broker commands in strict read-only investigation lanes because `ensure`, worker startup, worker shutdown, logs, PID/state files, and language-server activity are tooling side effects.
- Keep normal discovery on `glob`, `grep`, and focused file reads. Use the broker surgically for C# `document-symbols`, `hover`, `definition`, `references`, and `diagnostics`.
- Do not add OmniSharp, C# Dev Kit, arbitrary server negotiation, workspace-symbol commands, raw trace dumps, or out-of-repo/global broker state without a new promoted plan.

## Commands

Run from the task worktree root:

```bash
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- ensure --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- status --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- document-symbols --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln src/Some/File.cs
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- hover --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln src/Some/File.cs 12 9
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- definition --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln src/Some/File.cs 12 9
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- references --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln src/Some/File.cs 12 9
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- diagnostics --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln src/Some/File.cs
dotnet run --project tools/OpenCodeAvalonia.LspBroker -- stop --root /home/operator/source/repos/worktrees/<task> --solution OpenCodeAvalonia.sln
```

`ensure` is the only command that starts a worker. Query commands fail closed when no matching worker state exists.

CLI line and character arguments are 1-based UTF-16 offsets. Output is compact JSON with root-relative file paths and truncation metadata.

## State And Security

- Worker state lives under ignored `artifacts/oca-lsp/<worker-key>/` inside the task worktree.
- The worker key includes canonical root, canonical solution, `csharp-ls` command/path/version, server args, and `.NET` version.
- The state directory is made `0700` where supported; the worker token file is made `0600` where supported.
- IPC binds to loopback TCP, requires `X-Oca-Lsp-Token` on every request, rejects unexpected `Host` and any `Origin`, and does not emit permissive CORS headers.
- Tokens must not be copied into URLs, command lines, environment variables, logs, normal output, plans, or final responses.

## Server Lifecycle

- The default server is `csharp-ls --solution OpenCodeAvalonia.sln --loglevel warning` from the canonical task root.
- `ensure` verifies `csharp-ls --version` and a local `.NET 10` SDK before worker startup.
- The worker initializes LSP with task-root `rootUri` and `workspaceFolders`, explicit `processId`, `clientInfo`, minimal capabilities, and UTF-16-only position encoding.
- The worker sends `initialized` after successful initialize and stops with LSP `shutdown` followed by `exit`.
- LSP requests are bounded by timeouts; timeout handling sends `$/cancelRequest` and fails closed with instructions to stop and ensure again.
- Server-to-client requests are answered or rejected so the server cannot hang on `workspace/configuration`, `client/registerCapability`, `workspace/applyEdit`, `window/*`, `$/progress`, and `$/logTrace` behavior.

## Freshness

Before semantic requests, the worker syncs changed `.cs` files with `didOpen` once and `didChange` with monotonically increasing versions. If solution/project/build/config files change after startup, the worker fails closed and requires `stop` plus `ensure` before trusting semantic results.

## Validation

Focused broker validation:

```bash
dotnet test tests/OpenCodeAvalonia.LspBroker.Tests/OpenCodeAvalonia.LspBroker.Tests.csproj --filter "Speed!=Slow"
```

Normal write validation still follows `docs/playbooks/test-selection.md`. The first broker slice has only fast unit/fake-server-style coverage and no `Risk=LspBroker` slow group.

Real smoke, when prerequisites are available and write-mode side effects are acceptable, should prove `ensure/status/document-symbols/hover/definition/references/diagnostics/stop` against the assigned task worktree and record the resolved `csharp-ls` path/version plus `.NET` SDK version.

Record worker stderr separately from broker JSON success. With `csharp-ls 0.24`, repeated `Runtime.ServerStateLoop` `NullReferenceException` stderr has been observed during real smoke even when broker requests returned successful JSON and stop completed; treat that as mixed validation and a known non-blocking risk only if the coordinator accepts the triage. Do not describe such a smoke as fully clean without a clean rerun or deeper server-side explanation.

Do not claim all language-server/toolchain side effects are repo-local unless an external audit proves it. Broker-owned state belongs under ignored `artifacts/oca-lsp/`, but `csharp-ls`, MSBuild, Roslyn, NuGet, and `dotnet` may touch global caches or temp paths such as `/tmp/MSBuildTemp*`.
