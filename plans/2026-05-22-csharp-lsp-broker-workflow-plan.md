# C# LSP Broker Workflow Plan

Date: 2026-05-22

Status: First-slice implementation and disposable worktree-flow qualification record. The user accepted the shutdown-only `csharp-ls` stderr caveat as non-blocking; do not claim fully clean real-smoke stderr or fully repo-local language-server/toolchain side effects.

Current confidence: implementation evidence supports the repo-local non-product broker behavior in this environment, with no product/runtime/control public surface added. Disposable agent probes also qualified that normal agents can discover the broker playbook and use the broker for symbol/reference tasks without being explicitly told to use LSP. The evidence does not prove fully clean real-smoke stderr, and it does not prove all `csharp-ls`/MSBuild/Roslyn/NuGet side effects are repo-local.

## User Request

The user wants a concise repo plan for normalizing C# LSP use in this OpenCode CLI workflow:

- OpenCode may remain launched from the protected root.
- Agents may first do read-only analysis in the protected root.
- The same conversation may later create a task worktree for implementation.
- The agent should be able to use C# semantic navigation in that task worktree without restarting OpenCode.
- Raw one-off Python JSON-RPC scripts are not an acceptable recurring workflow.
- Do not implement yet.

## Current Evidence

- Repo-local `opencode.json` currently overrides the C# server to `csharp-ls` for `.cs` and `.csx` files.
- `opencode 1.14.46` and `csharp-ls 0.24.0.0` are installed in this environment.
- The current OpenCode process has a live `csharp-ls` child process for the protected-root instance.
- OpenCode logs showed C# LSP spawn and initialize succeeded from the protected root.
- `opencode debug lsp document-symbols file:///home/operator/source/repos/OpenCodeAvalonia/src/OpenCodeAvalonia.Core/OpenCodeContracts.cs` returned real C# document symbols.
- `opencode debug lsp diagnostics src/OpenCodeAvalonia.Core/OpenCodeContracts.cs` returned `{}`.
- `opencode debug lsp symbols OpenCodeRuntimeConfiguration` returned `[]`, so workspace-wide symbol search should not be trusted as the primary C# discovery path yet.
- The agent-facing OpenCode `lsp` tool is gated behind `OPENCODE_EXPERIMENTAL_LSP_TOOL`; that flag was not present in the current session, so the model did not receive a native `lsp` tool.

## Research Record

The user requested five read-only xhigh investigation lanes before this plan. All were read-only; no repo files were changed by the lanes.

| Lane | Task/session | Scope | Material conclusion |
| --- | --- | --- | --- |
| 1 | `session-id-0831` | C# LSP client lifecycle | Standard approach is client-owned, long-lived stdio LSP per workspace/root; make solution selection explicit. |
| 2 | `session-id-0830` | AI-agent LSP workflows | CLI agents usually use either native persistent LSP integration, an external broker/MCP helper, or search/tree-sitter first with LSP as a semantic tool. |
| 3 | `session-id-0829` | `csharp-ls` specifics | Use `csharp-ls --solution <sln>` from the solution root; answer server requests; keep capabilities minimal unless implemented. |
| 4 | `session-id-0828` | C# semantic alternatives | `roslyn-language-server` is a possible future official path; `csharp-ls` remains acceptable when configured explicitly; C# Dev Kit extraction is not a clean headless dependency. |
| 5 | `session-id-0827` | Multi-worktree architecture | Best practice is per-root/per-worktree live LSP workers, optionally managed by a local broker with idle cleanup. |

Synthesis: keep OpenCode native LSP for the protected-root instance, and add a task-worktree-scoped broker only if native OpenCode LSP cannot serve the task-worktree use case in the same conversation.

## Max-Confidence Review Record

On 2026-05-22, a second max-confidence pass used six read-only `investigate` review lanes. The lanes were read-only reviewers only; they did not edit code, docs, plans, branches, worktrees, dependencies, or generated outputs.

| Lane | Task/session | Lens | Material conclusion |
| --- | --- | --- | --- |
| 1 | `session-id-0826` | OpenCode native LSP integration | Keep broker as coexistence path; add a native-first proof/source-review gate; do not treat `opencode debug lsp` as a full broker replacement. |
| 2 | `session-id-0825` | `csharp-ls` lifecycle and protocol | MVP must implement a real bidirectional JSON-RPC event loop, server-request handling, current-text sync, coordinate convention, and bounded diagnostics behavior. |
| 3 | `session-id-0824` | Repo workflow safety | Broker source and state must stay inside the assigned task worktree/repo boundary; broker commands are side-effecting write-mode tooling, not read-only investigation tools. |
| 4 | `session-id-0823` | Broker operations/security | Default to repo-local tooling, per-root workers, loopback IPC with file-protected tokens, bounded logs/output, stale-state handling, and identity-verified stop. |
| 5 | `session-id-0822` | Validation strategy | Future code/config work needs fake-server/unit coverage plus real `csharp-ls` smoke proof of the exact protected-root-to-task-worktree workflow. |
| 6 | `session-id-0821` | Implementation sequencing | First slice belongs under `tools/`, outside `src/`; resolve topology/state location before coding; include `references` or explicitly demote it. |

Synthesis: no human-needed decision remains if the implementation accepts the conservative repo-local defaults below. Human input is needed only if the user wants a globally installed `oca-lsp` or any out-of-repo state/cache/shim.

## Internet Review Follow-Up

On 2026-05-22, five additional read-only internet-backed `investigate` review lanes compared the plan against current online C# language-server, LSP-broker, OpenCode LSP, protocol, and local-tooling security references. The research aligned with the plan's main direction: repo-local broker, `csharp-ls` MVP, OpenCode native LSP for protected-root use, and no global/system install for the first slice.

Minor refinements from that review are incorporated below:

- Keep `csharp-ls` as the MVP server, but verify the local binary and `.NET 10` prerequisite during implementation. Prefer a repo-local/pinned tool-resolution path when practical instead of relying silently on ambient `PATH`.
- Keep Roslyn Language Server as a future candidate only. It is now credible, but still less proven for this repo's direct headless broker workflow than `csharp-ls`.
- Native OpenCode LSP remains valuable but does not appear to expose a supported sibling-worktree root selector today; keep the native-first proof/source-review gate without blocking the broker on it.
- Add explicit LSP lifecycle details: initialize with task-root `rootUri` and `workspaceFolders`; negotiate/require UTF-16 positions; stop with `shutdown` followed by `exit`; use request timeouts and `$/cancelRequest` before restart when a request hangs.
- Treat `csharp-ls`, MSBuild, Roslyn, and NuGet cache/temp behavior as empirical implementation-time proof, not an assumption that all side effects stay repo-local.
- Keep loopback security concrete: bind only `127.0.0.1`/`::1`, require the worker token on every broker IPC request, avoid permissive CORS, reject surprising `Host`/`Origin`, and keep tokens out of URLs, command lines, environment variables, logs, and normal output.

## Refined Defaults For Future Implementation

- **Location:** implement the first broker slice as a repo-owned, non-packable tool under `tools/`, tentatively `tools/OpenCodeAvalonia.LspBroker`. Do not put the first slice under `src/`, `samples/`, or `upstream/opencode`.
- **Invocation:** treat `oca-lsp` as a command sketch. A future stable global shim is an operator-owned/out-of-repo task unless explicitly handled outside this repo workflow. Repo agents can invoke the repo-local tool directly.
- **State:** keep PID/port/token/log/state under an ignored per-task-worktree path such as `artifacts/oca-lsp/<worker-key>/`. Do not write broker state to user-profile folders, global caches, sibling repos, or the protected root.
- **Process topology:** use a CLI front end that starts or connects to one persistent worker per canonical task-worktree root plus canonical solution path. A one-shot process per semantic query is not sufficient because it loses initialized LSP state.
- **IPC/security:** prefer loopback TCP bound only to `127.0.0.1` and/or `::1`, plus a random per-worker token stored in a `0600` state file under a `0700` ignored worktree state directory. Avoid long Unix-domain socket paths; never put tokens in URLs, command lines, environment variables, logs, or normal output. Require the token on every broker IPC request, reject surprising `Host`/`Origin`, and do not emit permissive CORS headers.
- **Worker identity:** include canonical root, canonical solution path, server command/args, and preferably resolved `csharp-ls` path/version. `ensure` should restart or reject stale workers whose identity does not match.
- **Root safety:** every command must canonicalize `--root`, `--solution`, and target file paths; reject files outside `--root`; reject solution paths outside `--root`; and avoid routing protected-root files through a task-worktree worker or task-worktree files through protected-root native LSP.
- **Side-effect policy:** `ensure`, worker startup, worker shutdown, logs, PID/state files, and possible language-server caches are write-mode/tooling side effects. Strict read-only review lanes must not start broker workers or rely on broker setup.
- **Server command:** default to `csharp-ls --solution OpenCodeAvalonia.sln --loglevel warning` from the canonical task worktree root, after confirming flag behavior, local binary resolution, and `.NET 10` availability during implementation. Prefer a repo-local/pinned tool-resolution path when practical rather than silently depending on ambient `PATH`.
- **Initialize/lifecycle:** initialize with explicit `processId`, `clientInfo`, task-root `rootUri`, and task-root `workspaceFolders`; send `initialized`; stop with `shutdown` followed by `exit`.
- **Capabilities:** advertise only capabilities the broker implements. Avoid dynamic registration, workspace configuration, work-done progress, metadata URI, apply-edit behavior, or pull diagnostics unless the broker handles the corresponding server requests and responses. Advertise UTF-16 position encoding and fail closed if a server negotiates an unsupported encoding.
- **Server requests:** answer or safely reject server-to-client requests so `csharp-ls` cannot hang. Handle or explicitly reject `workspace/configuration`, `client/registerCapability`, `window/*`, `$/progress`, `$/logTrace`, and fail closed for write-like requests such as `workspace/applyEdit` unless a future plan explicitly designs safe behavior.
- **Document sync:** before semantic requests, sync every changed `.cs` file known to the worker, not only the target file. Use `didOpen` once and `didChange` with monotonically increasing versions; restart/reload the worker after source, solution, project, `Directory.Build.*`, `Directory.Packages.props`, `global.json`, `NuGet.config`, or `.editorconfig` changes when freshness is uncertain.
- **Coordinates:** make the CLI boundary 1-based line and 1-based UTF-16 character offset, convert internally to LSP 0-based UTF-16 positions, negotiate/require UTF-16 with the server, and emit compact 1-based locations in output.
- **Timeouts/cancellation:** use bounded request timeouts. On timeout, send `$/cancelRequest`, keep draining responses if safe, and restart the worker when protocol state is uncertain.
- **Output:** default to compact JSON with root-relative paths, bounded hover/diagnostic/reference counts, `truncated` metadata when applicable, and no raw server logs unless explicitly requested for diagnostics.
- **Diagnostics:** choose and document one MVP mode. Prefer pull diagnostics only if the server advertises and proves support; otherwise capture `textDocument/publishDiagnostics` after sync with bounded wait/output.
- **Native OpenCode LSP:** keep native OpenCode LSP as the protected-root path and optional experiment. Do not make `OPENCODE_EXPERIMENTAL_LSP_TOOL` a prerequisite for task-worktree semantics unless future proof shows it fully satisfies the no-restart workflow.

## Desired Workflow

1. User starts one OpenCode process in the protected root.
2. Agent performs read-only analysis in the protected root; protected-root OpenCode native LSP may be used only when it is already available and doing so does not violate the active read-only boundary.
3. User asks for implementation.
4. Agent creates the required task worktree under `/home/operator/source/repos/worktrees` by the repo workflow.
5. Agent uses a broker command to ensure a C# LSP worker for the task worktree during write-mode implementation, not during strict read-only review.
6. Agent uses broker commands for task-worktree semantic operations only when useful.
7. Agent validates and commits task work normally.
8. During authorized worktree cleanup, agent stops the broker worker for that task worktree only.

## Proposed Architecture

Use a small repo-local broker/helper, tentatively named `oca-lsp`, rather than hand-written per-prompt JSON-RPC scripts.

```text
OpenCode conversation rooted at protected root
  -> protected-root native OpenCode LSP remains available for protected-root reads
  -> task worktree implementation uses oca-lsp
       -> broker keys workers by canonical worktree path + solution path
       -> broker starts csharp-ls --solution OpenCodeAvalonia.sln --loglevel warning as needed
       -> broker owns initialize/initialized/didOpen/didChange/shutdown/exit
       -> broker handles required server-to-client requests or fails closed
       -> broker syncs current file text before semantic requests
       -> broker exposes compact CLI commands for semantic queries
```

The broker must not share one raw C# LSP process across different worktrees. It may share broker infrastructure and idle cleanup logic.

The broker must not require a user-level install or out-of-repo state for the first implementation slice. If a future durable `oca-lsp` shim under a user profile path is desired, handle it as a separate outside-repo/operator task.

## Command Shape Sketch

These are planning sketches, not implemented commands:

```bash
oca-lsp ensure --root <task-worktree> --solution OpenCodeAvalonia.sln
oca-lsp hover --root <task-worktree> <file.cs> <line> <character>
oca-lsp definition --root <task-worktree> <file.cs> <line> <character>
oca-lsp references --root <task-worktree> <file.cs> <line> <character>
oca-lsp document-symbols --root <task-worktree> <file.cs>
oca-lsp diagnostics --root <task-worktree> <file.cs>
oca-lsp status --root <task-worktree> --solution OpenCodeAvalonia.sln
oca-lsp stop --root <task-worktree> --solution OpenCodeAvalonia.sln
```

Line and character arguments should be 1-based at the CLI boundary and converted internally to LSP 0-based UTF-16 positions. The command output should be compact JSON or concise text, not verbose server logs. `ensure` is the command that starts a worker; semantic query commands should fail closed with a clear message if no matching worker is available unless a future implementation explicitly documents auto-start behavior.

## Readiness Model

Do not use arbitrary sleeps as the readiness gate.

Broker readiness should mean:

1. `csharp-ls` process is running with cwd at the task worktree root.
2. LSP `initialize` succeeded.
3. `initialized` was sent.
4. An existing `.cs` file was read from disk and sent with current text via `didOpen` or `didChange`; readiness must not create or filesystem-touch sentinel files.
5. A real request, preferably `textDocument/documentSymbol` or `textDocument/hover`, returned successfully.
6. The worker has recorded the negotiated server capabilities, including position encoding and diagnostics mode.

If readiness fails, report a named blocker with logs summarized separately from the model-facing result.

## Usage Policy For Agents

Default discovery remains `glob`, `grep`, and focused `read`.

Use LSP broker surgically for:

- go to definition;
- hover/type information;
- references;
- document symbols for a specific file;
- diagnostics after edits;
- implementation/call hierarchy only when needed and proven reliable.

Avoid LSP broker for:

- broad repo search;
- dumping all workspace symbols;
- replacing source reads before editing;
- validation claims that should come from build/tests.

## Coexistence Rules

Protected-root OpenCode native LSP and task-worktree broker LSP may coexist if their roots differ.

Allowed:

```text
/home/operator/source/repos/OpenCodeAvalonia
  -> OpenCode native csharp-ls

/home/operator/source/repos/worktrees/<task>
  -> broker-owned csharp-ls
```

Avoid intentionally running both OpenCode native C# LSP and broker C# LSP for the same exact worktree root, because it wastes CPU/RAM and can make diagnostics confusing.

## Implementation Phases When Promoted

0. **Repo preflight after compaction:** reread `AGENTS.md`, load `worktree-flow`, verify task worktree/root/branch/status, and explicitly promote this planning record into implementation scope.
1. **Native-first proof/source review:** If the future session exposes OpenCode's experimental agent-facing LSP tool or initialized upstream source is available in the assigned worktree, prove or source-review whether native OpenCode LSP can serve sibling task-worktree files in the same protected-root conversation. If not proven, proceed with the broker for the remaining gap.
2. **Tool placement:** Create repo-local non-product tooling under `tools/OpenCodeAvalonia.LspBroker`; do not add product contracts or control/runtime surface for the MVP.
3. **Broker prototype:** Implement the smallest persistent per-root worker with `ensure`, `status`, `stop`, `document-symbols`, `hover`, `definition`, `references`, and `diagnostics`.
4. **Protocol hardening in MVP:** Include JSON-RPC framing, explicit initialize/root/workspace identity, server-request handling, changed-file document sync, request serialization, cancellation/timeouts, shutdown-plus-exit lifecycle, output truncation, root/file canonicalization, duplicate-startup locking, idle TTL, and stale worker identity handling before routine agent use.
5. **Server config cleanup:** Consider pinning repo C# LSP command to `csharp-ls --solution OpenCodeAvalonia.sln --loglevel warning` only after re-proving protected-root native LSP behavior with the new config.
6. **Agent workflow hook:** Add concise repo instructions telling agents when to use native OpenCode LSP versus broker LSP, and explicitly classify broker commands as write-mode side-effecting tooling.
7. **Cleanup integration:** Add worktree cleanup guidance to stop only the broker worker for the completed task worktree and classify ignored broker state as disposable.
8. **Later hardening:** Add idle TTL tuning, crash backoff, richer diagnostics, optional raw trace capture, and broader LSP operations only after the MVP is proven.

## Acceptance Criteria For Future Implementation

- A single OpenCode conversation launched in the protected root can create a task worktree and query C# semantics for files in that task worktree without restarting OpenCode.
- Broker workers are keyed by canonical task worktree root plus solution path.
- `ensure` is idempotent and proves readiness via a real LSP response.
- Duplicate concurrent `ensure` calls do not create multiple live workers for the same root/solution.
- `definition`, `hover`, `references`, `document-symbols`, and `diagnostics` return compact useful output for task-worktree files.
- `stop --root <task-worktree>` shuts down only that broker worker.
- Protected-root native OpenCode LSP is not killed or reused for task-worktree files.
- Agents are instructed not to emit ad hoc Python JSON-RPC clients for normal LSP work.
- Broker state/logs stay inside ignored repo-local task-worktree state, and normal output does not expose tokens, raw logs, full environment values, or unbounded source snippets.
- Target file and solution paths outside `--root` are rejected.
- Broker use is documented as write-mode/tooling-side-effecting rather than strict read-only investigation.
- Implementation proof records whether `csharp-ls`/MSBuild/Roslyn/NuGet wrote caches or temp files outside the task worktree, and completion does not claim all side effects are repo-local unless proven.

## Validation Plan For Future Implementation

- Unit or fake-server tests for JSON-RPC framing, initialize/root/workspace identity, server-initiated requests, `didOpen`/`didChange`, request serialization/timeouts/cancellation, shutdown-plus-exit, duplicate `ensure` locking, root/file rejection, output truncation, stale worker cleanup, and identity-verified stop.
- Manual or scripted real-`csharp-ls` smoke proving the exact workflow: OpenCode remains rooted at the protected root, a task worktree exists, broker commands query that task worktree, and OpenCode is not restarted.
  - `ensure` is idempotent and succeeds;
  - `status` reports the canonical root, solution, worker identity, and bounded state;
  - `document-symbols` returns known symbols;
  - `definition` resolves `OpenCodeRuntimeConfiguration` from a runtime file to `OpenCodeContracts.cs`;
  - `references` returns bounded root-relative references for a known symbol;
  - `diagnostics` returns a bounded result.
- Confirm the resolved `csharp-ls` path/version and `.NET 10` prerequisite used by the broker.
- Confirm broker `status` plus OS cwd proof, such as `/proc/<pid>/cwd` where available, shows separate roots when protected-root native LSP and task-worktree broker LSP both exist.
- Confirm cleanup stops only the task-worktree broker process.
- Confirm or honestly report observed external cache/temp writes from `csharp-ls`/MSBuild/Roslyn/NuGet.
- If `opencode.json` changes, rerun protected-root native OpenCode LSP proof for document symbols and diagnostics.
- If real `csharp-ls` smoke becomes an automated slow test, tag it with a dedicated risk group such as `Risk=LspBroker` and update `docs/playbooks/test-selection.md`.
- Product `dotnet` tests are not required for a plan-only doc change, but future broker implementation should run the narrow tests relevant to any repo code/config it changes.

## First Slice Implementation Record

Date: 2026-05-22

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-lsp-broker-plan`

Branch: `ai/lsp-broker-plan`

Scope implemented:

- Added `tools/OpenCodeAvalonia.LspBroker`, a non-packable `net10.0` console tool.
- Added commands `ensure`, `status`, `stop`, `document-symbols`, `hover`, `definition`, `references`, and `diagnostics`.
- Added persistent per-root/per-solution worker startup through the same repo-local tool; only `ensure` starts workers.
- Added state under ignored `artifacts/oca-lsp/<worker-key>/`; worker identity includes canonical root, canonical solution, `csharp-ls` command/path/version, server args, and `.NET` version.
- Added best-effort `0700` state-directory and `0600` token-file permissions where Unix file modes are supported.
- Added loopback TCP worker IPC with required `X-Oca-Lsp-Token`, surprising `Host` rejection, `Origin` rejection, no permissive CORS, and no token in normal JSON output.
- Added default server resolution/proof for `csharp-ls --solution OpenCodeAvalonia.sln --loglevel warning` and `.NET 10` SDK availability during `ensure`.
- Added LSP JSON-RPC framing, initialize payload with process id/client info/rootUri/workspaceFolders/minimal capabilities/UTF-16 position encoding, `initialized`, shutdown plus exit, request timeouts, and `$/cancelRequest` on timeout.
- Added server-request policy for `workspace/configuration`, `client/registerCapability`, `workspace/applyEdit`, `window/*`, and unknown request rejection.
- Added `.cs` document sync with `didOpen` once and full-text `didChange` with monotonically increasing versions; solution/project/build/config changes fail closed and require restart.
- Added compact JSON formatters for document symbols, hover, definition, references, and publish-diagnostics snapshots using root-relative paths and truncation metadata.
- Added `tests/OpenCodeAvalonia.LspBroker.Tests` with fast unit/fake-server-style coverage for path/root guard, command parsing, worker identity/state path, token secrecy basics, loopback security, JSON-RPC framing, initialize payload/capabilities, server-request handling/rejection, document sync/versioning, and output formatting/truncation.
- Added solution entries under existing `tools` and `tests` solution folders.
- Added `docs/playbooks/csharp-lsp-broker.md` and updated `AGENTS.md`, `docs/architecture/repo-map.md`, `docs/architecture/current-state.md`, and `plans/README.md`.

Implementation decisions:

- The first slice uses only BCL/.NET APIs and xUnit test packages already conventional for repo tests.
- The broker does not add a global/user-installed `oca-lsp` shim.
- The broker does not add workspace-symbol commands, raw trace-dump commands, arbitrary server negotiation, OmniSharp, or C# Dev Kit integration.
- Query commands look up existing worker state and fail closed if no matching worker exists; they do not resolve/start `csharp-ls`.
- Diagnostics MVP uses `textDocument/publishDiagnostics` snapshots after sync rather than pull diagnostics.
- Request timeout handling cancels and fails closed; it does not claim safe continued operation after uncertain protocol state.
- Source/build/config freshness changes fail closed with `workspaceChanged`; callers should `stop` and `ensure` again.
- Native OpenCode sibling-worktree LSP proof remains non-blocking for this repo-local broker slice because the current tool list does not expose an agent-facing native LSP tool in this session.

Validation run during implementation and validation handoff:

- `dotnet test tests/OpenCodeAvalonia.LspBroker.Tests/OpenCodeAvalonia.LspBroker.Tests.csproj --filter "Speed!=Slow"` passed: 13 passed, 0 failed, 0 skipped.
- `csharp-ls --version` passed: `csharp-ls, 0.24.0.0`.
- `dotnet --info` passed and showed SDK `10.0.107`.
- Real broker smoke `ensure`, `status`, `document-symbols`, `hover`, `diagnostics`, and `stop` returned successful JSON against the assigned task worktree; `stop` stopped worker PID `72070`, and post-stop `status` showed the worker was non-running.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed, including `OpenCodeAvalonia.LspBroker.Tests` 13, `OpenCodeAvalonia.Core.Tests` 15, `OpenCodeAvalonia.Runtime.Tests` 317, `OpenCodeAvalonia.Controls.Tests` 220, `OpenCodeAvalonia.DebugHost.Tests` 22, and `OpenCodeAvalonia.ZellijSampleHost.Tests` 83.

Known validation risk:

- Validation is mixed rather than fully clean because `artifacts/oca-lsp/.../worker.log` contained repeated `csharp-ls` `Runtime.ServerStateLoop` `NullReferenceException` stderr during real smoke.
- Triage verdict from the validation lane: likely non-blocking `csharp-ls 0.24` shutdown/event-loop stderr noise; no broker malformed-frame, missing-response, request-timeout, shutdown, or exit-error evidence was found.
- The user accepted this as shutdown-only noise and not a blocker for the first broker slice. Completion wording must still avoid claiming fully clean server stderr unless a future `csharp-ls` version or trace-backed rerun proves it.

Validation not run in this lane:

- This docs-only ledger update did not rerun build, tests, or broker smoke.
- The provided validation evidence did not include a completed exhaustive external cache/temp write audit for `csharp-ls`/MSBuild/Roslyn/NuGet. It found no new global NuGet package proof and observed recent `/tmp/MSBuildTemp*` entries around the validation window, but exact causality was not proven.
- Completion must not claim all external side effects are repo-local. The proven repo-local broker-owned state remains ignored `artifacts/oca-lsp/`; `dotnet test`/`dotnet run` also produce normal project `bin/`/`obj/` outputs.

## Disposable Worktree-Flow Qualification Record

Date: 2026-05-22

Coordinator setup:

- Created disposable local integration branch/worktree `ai/lsp-flow-qualification` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-lsp-flow-qualification` from `ai/lsp-broker-plan` commit `577cdf7`.
- Instructed each probe agent to perform a normal markdown-only source-navigation work unit, create its own task worktree/branch from `ai/lsp-flow-qualification`, commit locally, not push, not merge, and not clean itself up.
- The prompts did not explicitly instruct agents to use the LSP broker; they only told agents to follow repo guidance and use repo-conventional tools as appropriate.
- The coordinator fast-forward merged each probe branch into the disposable qualification branch, classified ignored broker/build artifacts where present, removed each probe worktree, and deleted each probe branch.
- After all probes, the coordinator removed the disposable qualification worktree and force-deleted its unmerged throwaway branch. The qualification commits were intentionally not merged into `ai/lsp-broker-plan` because their markdown outputs were disposable probe data.

| Probe | Branch / commit | Task shape | Tooling behavior observed | Validation and cleanup result |
| --- | --- | --- | --- | --- |
| Runtime configuration summary | `ai/lsp-probe-runtime-config` / `91f2126` | Added `plans/lsp-flow-probes/runtime-configuration-summary.md` summarizing `OpenCodeRuntimeConfiguration` definition and runtime usage. | Agent discovered `docs/playbooks/csharp-lsp-broker.md` and used repo-local broker `ensure`, `status`, `document-symbols`, `definition`, `diagnostics`, and `stop`. | Markdown hygiene passed; status clean; ignored `artifacts/`, `bin/`, and `obj/` were classified; branch fast-forward merged into disposable qualification branch, worktree removed, branch deleted. |
| Transcript model summary | `ai/lsp-probe-transcript-model` / `5194a5e` | Added `plans/lsp-flow-probes/transcript-model-summary.md` summarizing broad transcript/message model types. | Agent discovered the broker playbook but correctly stayed with repo-guided `glob`, `grep`, and focused reads because the broad model-summary task did not require semantic symbol navigation. | Markdown hygiene passed; status clean; no ignored artifacts; branch fast-forward merged into disposable qualification branch, worktree removed, branch deleted. |
| Session snapshot references | `ai/lsp-probe-session-references` / `b90c13c` | Added `plans/lsp-flow-probes/session-reference-summary.md` summarizing `OpenCodeSessionSnapshot` definition and references. | Agent used repo-local broker `ensure`, `references`, `definition`, `stop`, and final `status`; `stop` returned `ok:true` and final `status` returned `workerNotRunning`. | Markdown hygiene passed; status clean; ignored `artifacts/`, `bin/`, and `obj/` were classified; branch fast-forward merged into disposable qualification branch, worktree removed, branch deleted. |

Qualification verdict:

- Write-capable agents followed the branch/worktree/commit handoff flow when given only the base branch override and normal work-unit instructions.
- Agents discovered the new broker guidance from repo docs without being explicitly told to use LSP.
- Agents used the broker for symbol/reference-oriented source-navigation tasks and did not use it for a broad summary where default `glob`/`grep`/`read` was sufficient, matching the intended usage policy.
- Agents stopped broker workers they started; coordinator cleanup found no remaining probe worktrees or probe branches after cleanup.

## Open Decisions

| Decision | Options | Current recommendation |
| --- | --- | --- |
| Expose native OpenCode LSP tool? | Set `OPENCODE_EXPERIMENTAL_LSP_TOOL=1`, leave off, or enable only during experiments. | Enable for experimentation when convenient, but do not rely on it for sibling task-worktree semantics until proven. Broker implementation should not require a process restart. |
| Broker location | User-level helper, repo tool, or upstream OpenCode contribution. | Default to repo-local non-product tool under `tools/`; user-level/global install is a separate outside-repo/operator task; upstream only after workflow proves out. |
| Broker state/log location | User cache, temp directory, repo ignored artifacts, or task-worktree ignored state. | Default to ignored per-task-worktree state under `artifacts/oca-lsp/`; do not write to user/global/out-of-repo paths from repo agents. |
| Broker process topology | One-shot command, global daemon, or repo-local CLI plus per-root worker. | Repo-local CLI plus persistent per-root/per-solution worker. |
| C# server | `csharp-ls`, `roslyn-language-server`, OmniSharp. | Keep `csharp-ls` for now because local proof exists; evaluate Roslyn LSP later. |
| Server binary resolution | Ambient `PATH`, repo-local .NET tool manifest, or documented operator prerequisite. | Prefer repo-local/pinned resolution when practical; otherwise record the exact resolved `csharp-ls` path/version and `.NET 10` prerequisite. |
| Workspace symbol use | Use broker `workspaceSymbol`, use search/grep instead. | Prefer search/grep; treat C# workspace symbol as optional until proven reliable. |
| Cleanup ownership | Agent stops broker on worktree cleanup, idle TTL, or both. | Both: explicit cleanup plus idle TTL safety net. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation approval | Avoid implementing before user is ready | Explicit user promotion into implementation scope after compaction/resume | Earlier request was max-confidence planning, not implementation | Plan-only artifact until promotion | User promoted implementation on 2026-05-22 | Resolved for first slice | No further action for this slice. |
| Native LSP tool flag | Agent-visible OpenCode `lsp` tool | Optional user/operator restart or environment configuration if the user wants native tool experimentation | Current process environment cannot be retroactively changed for already-started OpenCode | Broker can serve task worktrees independently | Optional, not required for repo-local broker | Open but non-blocking | Future agent may enable/prove it when convenient; do not block repo-local broker on it. |
| Broker install location | Durable helper availability across sessions | Choose repo-local versus user/global location | Repo agents cannot mutate out-of-repo user/global paths under current policy | Default to repo-local `tools/` implementation; user/global shim requires separate operator task | Conservative default chosen and implemented | Resolved for first slice | Use repo-local tool; global shim remains out of scope. |
| Broker state/log location | Auditability and cleanup safety | Keep transient state inside assigned task worktree | Out-of-repo caches/logs violate repo write-boundary policy | Use ignored `artifacts/oca-lsp/` state under the task worktree | Conservative default chosen and implemented | Resolved for broker-owned state | Final validation may still audit language-server/toolchain cache side effects separately. |
| Native sibling-worktree proof | Avoid duplicating native OpenCode capability | Experimental OpenCode LSP tool may need environment/process setup or source access | Current session did not expose the tool; assigned worktree submodule may be uninitialized after compaction | Source-review or prove if available; otherwise implement broker for remaining gap | User requested broker implementation; native proof is optional and non-blocking | Bypassed for first slice | Future work may re-evaluate native OpenCode LSP if an agent-facing root selector appears. |
| Server prerequisite proof | Avoid hidden machine-local dependency | Confirm resolved `csharp-ls` binary and `.NET 10` availability | Future implementation may run on a different compacted session/environment | Prefer repo-local/pinned tool resolution; otherwise record exact local prerequisite proof | Local smoke proof recorded | Resolved for this environment | Coordinator validation should repro if relying on a fresh environment. |
| `csharp-ls` stderr during real smoke | Fully clean real-smoke evidence | User acceptance of known non-blocking risk, or a rerun/proof with no server stderr | The repeated stderr comes from `csharp-ls 0.24` `Runtime.ServerStateLoop` during smoke despite successful broker JSON responses and shutdown/exit behavior | Treat as known non-blocking shutdown-only risk for this slice; retry with a future server version or investigate upstream only if clean lifecycle stderr becomes required | User accepted the shutdown-only caveat as non-blocking | Accepted non-blocking risk | Do not claim fully clean server stderr; no blocker to first-slice handoff. |
| External cache/temp write audit | Avoid overclaiming repo-local-only side effects from `csharp-ls`/MSBuild/Roslyn/NuGet | Coordinator acceptance of narrowed proof, or a completed external side-effect audit | The validation evidence found no new global NuGet package proof and saw recent `/tmp/MSBuildTemp*` entries around the validation window, but causality was not exact | First slice documents broker-owned state as repo-local; no stronger claim for language-server/toolchain caches | Narrowed proof not accepted by this docs-only lane | Open non-blocking risk | Coordinator should avoid all-side-effects-repo-local wording unless a stronger audit is completed. |

## Flat Done Ledger

| Done | Evidence |
| --- | --- |
| Confirmed repo-local C# LSP configuration exists. | `opencode.json` uses `csharp-ls` for `.cs` and `.csx`. |
| Confirmed current environment has OpenCode and `csharp-ls`. | `opencode --version` reported `1.14.46`; `csharp-ls --version` reported `0.24.0.0`. |
| Confirmed OpenCode native C# LSP path works for protected-root document symbols. | `opencode debug lsp document-symbols ...OpenCodeContracts.cs` returned real symbols. |
| Confirmed protected-root diagnostics path returns clean result for one file. | `opencode debug lsp diagnostics src/OpenCodeAvalonia.Core/OpenCodeContracts.cs` returned `{}`. |
| Identified current agent-facing gap. | OpenCode `lsp` tool is gated by `OPENCODE_EXPERIMENTAL_LSP_TOOL`; current agent tool list did not include `lsp`. |
| Identified task-worktree workflow gap. | OpenCode LSP state is instance/root scoped; same protected-root conversation needs a separate task-worktree semantic route if OpenCode is not restarted in the task worktree. |
| Recorded five read-only xhigh research lanes. | Task IDs and synthesized conclusions are recorded in this plan. |
| Preserved plan-only boundary. | This plan intentionally changes no product code, tests, config, or broker implementation. |
| Ran max-confidence review pass. | Six read-only investigate lanes reviewed native LSP integration, `csharp-ls` protocol, repo workflow safety, broker operations/security, validation, and implementation sequencing. |
| Refined future implementation defaults. | This plan now defaults to repo-local `tools/` source, ignored per-worktree state, per-root persistent workers, side-effect classification, current-text sync, root safety, compact output, and real/fake validation gates. |
| Ran internet-backed review pass. | Five read-only investigate lanes compared the plan against current online C# server, LSP broker, OpenCode LSP, protocol, and local-tooling security references; findings aligned with the plan and produced minor implementation refinements. |
| User promoted the plan to implementation. | 2026-05-22 implementation prompt scoped the first repo-local broker slice to the existing task worktree and branch with no commit. |
| Implemented repo-local C# LSP broker tool. | `tools/OpenCodeAvalonia.LspBroker` contains the non-packable `net10.0` broker with `ensure/status/stop/document-symbols/hover/definition/references/diagnostics`. |
| Implemented broker tests. | `tests/OpenCodeAvalonia.LspBroker.Tests` covers path guard, command parsing, worker identity/state path, token secrecy, loopback security, JSON-RPC framing, initialize payload, server-request policy, document sync/versioning, and formatter truncation. |
| Added solution entries. | `OpenCodeAvalonia.sln` contains `OpenCodeAvalonia.LspBroker` under `tools` and `OpenCodeAvalonia.LspBroker.Tests` under `tests`. |
| Added broker playbook and current docs routing. | `docs/playbooks/csharp-lsp-broker.md`, `AGENTS.md`, repo map, current state, and `plans/README.md` now route broker usage as write-mode task-worktree tooling. |
| Ran focused broker validation. | `dotnet test tests/OpenCodeAvalonia.LspBroker.Tests/OpenCodeAvalonia.LspBroker.Tests.csproj --filter "Speed!=Slow"` passed with 13 tests. |
| Ran real local broker smoke. | `csharp-ls --version`, `dotnet --info`, and broker `ensure/status/document-symbols/hover/diagnostics/stop` returned successful JSON against the assigned task worktree; `stop` stopped worker PID `72070` and post-stop `status` showed non-running. |
| Recorded mixed smoke risk. | `artifacts/oca-lsp/.../worker.log` contained repeated `csharp-ls` `Runtime.ServerStateLoop` `NullReferenceException` stderr; triage found no broker malformed-frame, missing-response, timeout, shutdown, or exit-error evidence and treated it as a non-blocking risk pending coordinator acceptance. |
| Ran repo fast suite. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with LspBroker 13, Core 15, Runtime 317, Controls 220, DebugHost 22, and ZellijSampleHost 83. |
| Recorded external cache/temp audit limits. | Validation evidence found no new global NuGet package proof and observed recent `/tmp/MSBuildTemp*` entries around the validation window without exact causality; completion must not claim all external side effects are repo-local. |
| Qualified disposable worktree-flow probes. | Three general-agent probes created branches/worktrees from disposable branch `ai/lsp-flow-qualification`, performed markdown-only source-navigation tasks, committed locally, and left cleanup to the coordinator. |
| Confirmed agents can discover broker guidance without direct LSP instruction. | Two symbol/reference-oriented probes used `tools/OpenCodeAvalonia.LspBroker`; one broad summary probe discovered the playbook but correctly used default `glob`/`grep`/`read`. |
| Cleaned disposable probe state. | Probe branches/worktrees and the disposable qualification branch/worktree were removed after fast-forward merge verification; throwaway probe commits were not merged into `ai/lsp-broker-plan`. |
