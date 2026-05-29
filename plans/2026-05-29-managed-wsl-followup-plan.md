# Managed WSL Sidecar Follow-Up Plan

Date: 2026-05-29

## Status

- Phase: max-confidence reviewed / ready for separate implementation prompt.
- Current branch context: follows the manual external WSL target slice on `ai/wsl-windows-sidecar-investigation`.
- Current recommendation: implement the managed WSL happy path next, while preserving the existing manual external WSL route as an operator-owned fallback/exploration path.
- Current confidence: high for implementation shape; live support claims remain blocked on Linux sidecar provenance and authorized Windows+WSL proof.

## Goal

Move from manual external WSL server support toward a VS Code-style managed WSL experience: the Windows SampleHost should let the user choose a WSL distro and workspace path, then the product/runtime should manage the WSL-side OpenCode server lifecycle enough for a reliable happy path.

The first managed slice should make the happy path work and show clear error messages for failure paths. Rich retry/edit/recovery flows can come later.

## Current Baseline

- Manual external WSL support is implemented: SampleHost can persist local/manual WSL targets, pass `ServerEndpoint` and `ServerWorkspacePath`, and fail closed on target/endpoint/server-path session mismatches.
- `run-windows.cmd` builds/ensures the current Windows RID sidecar only. It does not build a WSL/Linux sidecar.
- OpenCode Desktop's current documented WSL route is manual `opencode serve` inside WSL plus desktop connection. Mature ADEs usually trend toward managed target backends, but still make the execution target explicit.
- Managed WSL launch, external endpoint auth, WSL distro/path picker polish, target-aware recent paths, live Windows+WSL proof, and host-side open/reveal of WSL paths remain deferred.

## Scope For Next Slice

Prioritize a managed WSL happy path:

1. Select explicit WSL target/distro and Linux workspace path.
2. Resolve/build/prove a repo-selected Linux custom sidecar artifact for that distro or a documented equivalent current-RID-in-WSL artifact route.
3. Launch the WSL-side server from Windows in a controlled way.
4. Connect SampleHost/runtime using generated/local managed endpoint details and `ServerWorkspacePath`.
5. Preserve target-aware identity for sessions, catalog, terminal-row persistence, exact recovery, and menu/detail display.
6. Stop/cleanup enough to avoid obvious orphaned process leaks in normal close/cancel paths.
7. Show clear error messages when prerequisites fail.

## Out Of Scope For Next Slice

- Rich error flows, complex retry UX, wizard-style repair, or advanced recovery flows.
- External endpoint auth contract for manual servers unless explicitly promoted before implementation.
- Recent path/workspace history.
- Host-side open/reveal/edit routing for WSL paths.
- Broad multi-distro management beyond explicit distro identity and one selected distro happy path.
- Provider/account/config UX beyond documenting that WSL and Windows have separate OpenCode/provider/tool environments.
- Silent UNC-to-Linux conversion.
- Treating manual official/user-started OpenCode WSL as a first-class managed support claim.

## Prioritized Follow-Up Slices

### P0: Managed WSL sidecar happy path

This is the next major implementation target.

Required shape:

- Explicit target kind remains `WSL: <distro>`; no hidden global WSL mode.
- Connection/acquisition mode becomes managed WSL, not external HTTP.
- Execution target and acquisition mode stay separate: target identity is Windows/current-RID or WSL distro/authority; acquisition mode is built-in Windows, managed WSL, or operator-owned external HTTP.
- Managed WSL must not be represented by public `ServerEndpoint`; generated endpoint/auth/process details stay runtime-owned and ephemeral.
- Runtime process lease identity includes acquisition mode, target kind, distro/authority, selected Linux sidecar/provenance, and launch-environment facts. Per-workspace identity includes the Linux server path for request headers, catalog/session filtering, recovery, and persistence; generated endpoint/auth must not be persisted as workspace identity.
- Built-in Windows sidecar and managed WSL sidecar remain separate compatible lease buckets.
- WSL launch must not reuse or weaken the existing Windows current-RID-only built-in path by accident.
- Startup failure latching must be scoped by target/acquisition bucket so a WSL startup failure cannot poison unrelated Windows built-in panes.
- Catalog bootstrap, global event subscriptions, terminal-row persistence, autosave/snapshot identity, and exact recovery must all use target-aware identity, or any unsupported recovery path must fail closed for the first slice.
- Managed cleanup must stop only the exact runtime-owned WSL process/process group on normal close, cancellation, readiness timeout, and endpoint/auth validation failure. Do not use broad distro termination or broad `opencode` process cleanup.
- Managed WSL credentials must be generated/runtime-owned, redacted from diagnostics, never persisted, and not passed through command-line arguments.

Open implementation questions:

- How to build or locate the repo-selected Linux custom sidecar inside WSL.
- Whether the Windows `SidecarEnsure` tool should grow a WSL/Linux target mode or a separate WSL ensure helper should own that route.
- How to pass generated credentials and capture readiness/endpoint/auth from the WSL-launched process without command-line secret exposure or public managed internals.
- How to prove process cleanup from Windows reliably enough for first managed support without killing unrelated WSL work.
- Whether the selected WSL distro has the required build/runtime prerequisites; the first slice should fail clearly when it does not.

### P1: External endpoint auth

Needed if manual external WSL servers are supported beyond loopback-only experimentation.

Constraints:

- Prefer a narrow Basic-auth model aligned with OpenCode's `OPENCODE_SERVER_PASSWORD` route.
- Do not persist secrets in SampleHost shell state.
- Avoid arbitrary headers, URL userinfo, query-token persistence, or broad credential extension points unless explicitly decided.

This is important, but it can be separate from the first managed WSL happy path if managed WSL uses generated runtime-owned credentials.

### P2: WSL target/path picker UX

Needed for usable happy path after or alongside managed launch.

Preferred shape:

- Distro dropdown/selector.
- Linux path textbox.
- `Home` helper.
- WSL-side directory validation.
- Clear warning/label when the WSL path is under `/mnt/<drive>/...`.

Do not use the normal Windows folder picker as if it selected a Linux server path.

### P3: Target-aware recent paths/workspaces

Deferred from the first slice, but likely needed for real workflow comfort.

Rules:

- Recent entries include target kind and authority/distro.
- `Windows · C:\repo`, `Windows · \\wsl.localhost\Ubuntu\...`, and `WSL: Ubuntu · /home/...` are distinct entries unless an explicit future mapping policy says otherwise.
- Do not silently convert UNC to WSL server paths.

### P4: Multi-distro polish

The model already requires explicit authority/distro. Later polish can add:

- distro enumeration,
- default distro preselection,
- unavailable distro messages,
- and validation that persisted distro still exists.

Initial managed happy path may support one selected distro with clear errors.

### P5: Optional host-side open/reveal for WSL paths

This is lower priority and not needed for agent/tool execution.

Clarification:

- OpenCode running in WSL should handle WSL-side file/tool/shell operations.
- Windows host policy is only needed when the Avalonia UI itself wants to open/reveal a WSL path from a transcript/menu/click action.

Possible future routes:

- Convert to `\\wsl.localhost\<distro>\...` for Windows shell/editor use.
- Use `wslpath -w`.
- Use editor-specific URI/callback.
- Or simply show/copy the WSL path.

This should not block managed WSL happy path.

### P6: Rich failure flows

For the next slice, clear error messages are enough.

Later rich flows may include:

- retry,
- edit endpoint/path,
- reset managed WSL server,
- copy diagnostics,
- distinguish path invalid vs auth vs server down vs sidecar build failure,
- and guided repair.

Do not spend the next slice building these unless required to make the happy path safe.

## Acceptance Criteria For Next Managed Slice

- Windows SampleHost can start a managed WSL OpenCode server for one selected distro/workspace happy path.
- Windows and WSL panes can coexist without sharing the wrong sidecar/server.
- WSL requests send the Linux server path in `x-opencode-directory`.
- Built-in Windows, managed WSL, and manual external WSL remain distinct acquisition modes and failure scopes.
- Startup failure latches, catalog bootstrap, global event subscriptions, terminal rows, autosave/snapshot identity, and exact recovery are target-aware or fail closed where intentionally unsupported.
- Existing target-aware session recovery remains fail-closed across target/endpoint/server-path mismatches.
- WSL managed launch does not add public sidecar internals, arbitrary sidecar negotiation, official/ambient fallback, or secret persistence.
- Generated managed credentials are not stored in SampleHost shell state, not exposed through public contracts, not written to diagnostics, and not passed in command-line arguments.
- Normal close/cancel/startup-failure paths clean up only the runtime-owned WSL process/process group; no broad distro termination or broad process kill is used.
- Failures show clear user-facing error messages and record enough diagnostics for developers/operators.
- Manual external WSL route remains available and accurately documented as operator-owned unless explicitly changed.

## Validation Strategy

Source/test validation:

- Focused runtime tests for managed WSL target identity, lease separation, endpoint/auth handoff, server-path headers, and fail-closed recovery.
- Focused runtime tests for scoped startup failure latches, global event isolation, target-aware autosave/snapshot identity, terminal-row persistence, and fake-launcher cleanup paths.
- Focused SampleHost tests for target selection, persisted target identity without managed secrets, pane overrides, target-aware catalog bootstrap, menu/detail text, and basic error messages.
- Tests that manual external endpoint behavior remains an explicit bypass/fallback and that `ServerWorkspacePath` remains invalid without `ServerEndpoint` unless a separate managed target model is introduced.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Relevant risk groups, especially runtime sidecar and SampleHost persistence groups.

Live/manual validation needed before stronger support claims:

- Windows host + WSL distro managed sidecar happy path.
- Windows and WSL panes running concurrently.
- WSL process cleanup on normal close/cancel.
- Linux custom sidecar provenance/version/RID proof.

Manual/live GUI and WSL validation must be explicitly authorized for the exact run before an agent launches UI or WSL/server processes.

## Max-Confidence Review Synthesis

Review date: 2026-05-29.

Read-only lanes used:

| Lane | Session | Lens |
| --- | --- | --- |
| 1 | `session-id-0696` | Product/user outcome, scope boundary, managed-vs-manual UX semantics. |
| 2 | `session-id-0695` | Runtime architecture, public contracts, target-aware lease identity. |
| 3 | `session-id-0694` | WSL launch, sidecar ensure/provenance, endpoint discovery, process lifecycle. |
| 4 | `session-id-0693` | State persistence, exact recovery, pane/session/catalog/terminal identity, concurrency. |
| 5 | `session-id-0692` | Security, credentials/auth, network exposure, process/data safety. |
| 6 | `session-id-0691` | Validation strategy, proof quality, docs/workflow handoff readiness. |

Synthesized defaults:

- No new human decision is needed for implementation if the next slice lands as managed WSL happy-path work without making a first-RC support claim.
- A human/product decision is required before claiming first-RC managed WSL support, allowing non-loopback/WSL-IP fallback, persisting any secret, or treating official/user-started WSL OpenCode as managed support.
- Implement managed WSL as a new runtime-owned acquisition mode, not by reusing public `ServerEndpoint` or weakening current Windows current-RID behavior.
- Keep generated endpoint/auth/process details private and ephemeral; persist target/acquisition mode, distro/authority, server path, session ids, and non-secret provenance only when needed.
- Default networking to Windows-reachable loopback with generated auth; fail clearly if unavailable and leave manual external WSL as the operator-owned fallback.
- Use a WSL-specific Linux sidecar ensure/provenance route or a sharply isolated `SidecarEnsure` target mode; do not make `run-windows.cmd` silently build Linux artifacts.
- Avoid command-line secret handoff. Use a WSL-specific wrapper/supervisor or equivalent internal mechanism that can return readiness/auth details with redaction.
- Do not propagate Windows provider/OpenCode credential environment into WSL by default; WSL and Windows remain separate provider/tool/config environments.
- Treat `/mnt/<drive>/...` as an explicit WSL path with warning/labeling, and keep UNC paths as Windows-target paths.

Material gaps found and folded into this plan:

- Current runtime config has no managed target/acquisition model; `ServerEndpoint` bypasses the built-in lease path and `ServerWorkspacePath` is external-endpoint-only.
- Current shared sidecar lease and startup-failure latch are not target/distro-scoped enough for managed WSL.
- Current snapshot/autosave and global event paths still rely on normalized host workspace path in places; managed WSL needs target/server-path-aware identity or fail-closed behavior.
- Current SampleHost catalog bootstrap/default model path can use one workspace environment for all panes; Windows and WSL provider/tool environments must not be conflated.
- Windows Job Object containment does not prove Linux child cleanup; cleanup needs an owned WSL-side process/process-group strategy.
- Live Windows+WSL networking, Linux artifact provenance, concurrent Windows+WSL isolation, and process cleanup remain unproven until explicitly authorized live validation.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Managed WSL launch product decision | Promoted by user as needed, not yet implemented | User stated this is absolutely needed, but explicitly said not to implement yet. |
| External endpoint auth | Open | Needed for safer manual non-loopback servers; not required for first managed happy path if managed credentials are generated/runtime-owned. |
| Linux custom sidecar artifact/provenance | Open/blocking for support claim | Needed before first-class managed WSL support can be claimed. |
| Windows+WSL live proof environment | Blocked/not run | Requires explicit operator authorization and available Windows+WSL environment. |
| Host-side WSL open/reveal policy | Deferred | Optional UI polish only; not needed for WSL-side OpenCode file/tool execution. |
| Rich failure flows | Deferred | Next slice should use clear error messages, not full repair workflows. |

## Done Ledger

- [x] Captured deferred managed WSL follow-up priorities after manual external WSL slice.
- [x] Clarified that host-side WSL open/reveal is optional UI polish, not required for WSL agent execution.
- [x] Recorded user preference: happy path first, clear error messages for error paths, rich failure flows later.
- [x] Recorded that implementation should wait until after compaction / next prompt.
- [x] Ran six-lane read-only max-confidence review and folded synthesis into this plan.
