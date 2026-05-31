# Managed WSL Sidecar Follow-Up Plan

Date: 2026-05-29

## Status

- Phase: first managed WSL source slice implemented; live WSL/provenance proof remains blocked/not run.
- Current branch context: follows the manual external WSL target slice on `ai/wsl-windows-sidecar-investigation`.
- Current recommendation: source implementation is locally committed on this task branch; superseding 2026-05-31 user direction rejects the manual WSL external-server path for the RC test-client and routes next work to packaged-runtime managed Ubuntu WSL self-provisioning in `plans/2026-05-31-managed-ubuntu-wsl-self-provisioning-plan.md`.
- Current confidence: high for source-tested implementation shape; live support claims remain blocked on Linux sidecar provenance and authorized Windows+WSL proof.

## Goal

Move from manual external WSL server support toward a VS Code-style managed WSL experience: the Windows SampleHost should let the user choose a WSL distro and workspace path, then the product/runtime should manage the WSL-side OpenCode server lifecycle enough for a reliable happy path.

The first managed slice should make the happy path work and show clear error messages for failure paths. Rich retry/edit/recovery flows can come later.

## Current Baseline

- Manual external WSL support is implemented in this branch, but it is no longer desired for the RC test-client route. Future implementation should remove that UI/docs/test path rather than harden it.
- `run-windows.cmd` builds/ensures the current Windows RID sidecar only. It does not build a WSL/Linux sidecar.
- Later user clarification says the final packaged Windows app/runtime, not `run-windows.cmd`, must install/verify/launch the Ubuntu WSL sidecar from packaged assets. Wrappers may remain development convenience only.
- OpenCode Desktop's current documented WSL route is manual `opencode serve` inside WSL plus desktop connection. Mature ADEs usually trend toward managed target backends, but still make the execution target explicit.
- Managed WSL source launch support is implemented, but external endpoint auth, WSL distro/path picker polish, target-aware recent paths, live Windows+WSL proof, and host-side open/reveal of WSL paths remain deferred.

## Implemented Source Slice

The first managed WSL source slice implemented the conservative happy path foundation:

1. Select explicit WSL target/distro and Linux workspace path.
2. Resolve a repo-selected Linux custom sidecar path for that distro through `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH`, fail closed unless WSL-side stamp/hash provenance is present and matching, and keep full live artifact proof blocked until an operator-authorized WSL run.
3. Construct the WSL-side server launch from Windows in a controlled way without passing generated credentials on the command line.
4. Connect SampleHost/runtime using runtime-owned generated endpoint/auth details and the WSL `ExecutionTarget.WorkspacePath`; managed WSL does not use public `ServerEndpoint`/`ServerWorkspacePath`.
5. Preserve target-aware identity for sessions, catalog, terminal-row persistence, exact recovery, and menu/detail display.
6. Avoid broad cleanup commands; live WSL process-group cleanup proof remains blocked/not run.
7. Show clear error messages when prerequisites fail.

## Out Of Scope / Remaining Deferred Work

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

Implemented as a source-tested foundation. Remaining P0 proof work is live validation, Linux artifact/provenance proof in an authorized WSL environment, and any follow-up fixes that proof exposes.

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

Remaining implementation/proof questions:

- How to build or locate the repo-selected Linux custom sidecar inside WSL without requiring manual `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` setup.
- Whether the Windows `SidecarEnsure` tool should grow a WSL/Linux target mode or a separate WSL ensure helper should own that route.
- How to harden generated credential/readiness handoff after live proof without exposing command-line secrets or public managed internals.
- How to prove WSL process cleanup from Windows reliably enough for first managed support without killing unrelated WSL work.
- Whether the selected WSL distro has the required build/runtime prerequisites; the first slice should fail clearly when it does not.

### P1: Remove manual WSL external-server route from the test client

Superseding user decision, 2026-05-31: manual external WSL servers are not valuable for the simple test client and should be removed from the SampleHost/DebugHost WSL route. Do not implement external endpoint auth as the WSL solution.

Constraints:

- Remove manual WSL external endpoint selection from SampleHost UI/docs/tests.
- Keep old persisted manual WSL state fail-closed or dropped rather than silently replaying it as managed WSL.
- Keep generic advanced `ServerEndpoint` contract removal out of scope unless a separate compatibility decision accepts that breaking change.

The next positive implementation path is wrapper/tooling self-provisioning for managed Ubuntu WSL, not external endpoint auth.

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

For the implemented source slice, clear error messages were enough.

Later rich flows may include:

- retry,
- edit endpoint/path,
- reset managed WSL server,
- copy diagnostics,
- distinguish path invalid vs auth vs server down vs sidecar build failure,
- and guided repair.

Do not spend the next follow-up building these unless required to make the happy path safe.

## Acceptance Criteria And Current Status

Source implementation status:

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

## Validation Strategy And Evidence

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

- No new human decision was needed for implementation because the source slice landed as managed WSL happy-path work without making a first-RC support claim.
- A human/product decision is required before claiming first-RC managed WSL support, allowing non-loopback/WSL-IP fallback, persisting any secret, or treating official/user-started WSL OpenCode as managed support.
- Implement managed WSL as a new runtime-owned acquisition mode, not by reusing public `ServerEndpoint` or weakening current Windows current-RID behavior.
- Keep generated endpoint/auth/process details private and ephemeral; persist target/acquisition mode, distro/authority, server path, session ids, and non-secret provenance only when needed.
- Default networking to Windows-reachable loopback with generated auth; fail clearly if unavailable and leave manual external WSL as the operator-owned fallback.
- Use a WSL-specific Linux sidecar ensure/provenance route or a sharply isolated `SidecarEnsure` target mode; do not make `run-windows.cmd` silently build Linux artifacts.
- Avoid command-line secret handoff. Use a WSL-specific wrapper/supervisor or equivalent internal mechanism that can return readiness/auth details with redaction.
- Do not propagate Windows provider/OpenCode credential environment into WSL by default; WSL and Windows remain separate provider/tool/config environments.
- Treat `/mnt/<drive>/...` as an explicit WSL path with warning/labeling, and keep UNC paths as Windows-target paths.

Material gaps found by the review and addressed or carried forward:

- Runtime config now has a managed target/acquisition model; `ServerEndpoint` remains the external bypass path and `ServerWorkspacePath` remains external-endpoint-only.
- Shared sidecar lease identity and startup-failure latching are now target/distro/acquisition scoped for source-tested separation.
- Snapshot/autosave, terminal-row, global event, request-header, attach/catalog, and exact-recovery paths now carry target/server-path-aware identity where source-testable.
- SampleHost catalog/default model copying no longer silently crosses incompatible Windows/current-RID and WSL target environments.
- Windows Job Object containment still does not prove Linux child cleanup; live WSL cleanup proof remains carried forward.
- Live Windows+WSL networking, Linux artifact provenance, concurrent Windows+WSL isolation, and process cleanup remain unproven until explicitly authorized live validation.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Managed WSL launch product decision | Implemented for source slice | User promoted implementation; source-tested managed WSL acquisition exists, but live proof/support claim remains blocked. |
| External endpoint auth | Open | Needed for safer manual non-loopback servers; not required for first managed happy path if managed credentials are generated/runtime-owned. |
| Linux custom sidecar artifact/provenance | Source route implemented; live proof blocked | Managed WSL now requires WSL-side stamp and executable-hash provenance through WSL before launch, and missing WSL-side stamps fail closed. Live proof against an actual Linux artifact was not run and remains required before first-class support can be claimed. |
| Windows+WSL live proof environment | Blocked/not run | Requires explicit operator authorization and available Windows+WSL environment. |
| Host-side WSL open/reveal policy | Deferred | Optional UI polish only; not needed for WSL-side OpenCode file/tool execution. |
| Rich failure flows | Deferred | Next slice should use clear error messages, not full repair workflows. |

Implementation source slice note:

- Managed WSL launch is implemented as a runtime-owned acquisition mode for source validation. It requires explicit distro/authority and `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` at live runtime; no endpoint/auth/process internals are public or persisted.
- Live WSL startup, live Linux sidecar provenance/hash proof, concurrent Windows+WSL panes, and WSL process cleanup proof were not run because the implementation prompt explicitly blocked WSL/server/UI launches.

Final validation evidence:

| Check | Result | Evidence |
| --- | --- | --- |
| `dotnet build OpenCodeAvalonia.sln -m:1` | passed | 0 warnings, 0 errors. |
| First full fast run: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | failed | `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.TranscriptKeepsCompactionSyntheticIdsStableAcrossPendingToCompleteRefresh` failed once with a thread-access error. |
| Exact failing Controls test rerun | passed | 1/1 passed. |
| Controls project fast rerun | passed | 249/249 passed. |
| Full fast suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | passed | Core 16, Runtime 420, Controls 249, DebugHost 25, ZellijSampleHost 153, LspBroker 13. |
| Targeted runtime/focused implementation-lane tests | passed | Passed per implementation lanes. |
| Targeted SampleHost managed WSL/recovery/display tests | passed | Passed per implementation lanes. |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` | blocked | Missing `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; command result failed with: `requires OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT. Build the DebugHost first so the current-RID app-local sidecar is present, then set OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT to that native directory or exact executable path.` Runtime project totals: Failed 11, Passed 10, Total 21. |
| `git diff --check` | passed | Whitespace check passed. |
| Conflict-marker scan of changed files | passed | No conflict markers found in changed files. |
| Live Windows+WSL, GUI, WSL process cleanup, concurrent Windows+WSL panes, and Linux sidecar provenance/live proof | blocked/not run | Pending explicit operator authorization and available sidecar artifact/env. |

## Done Ledger

- [x] Captured deferred managed WSL follow-up priorities after manual external WSL slice.
- [x] Clarified that host-side WSL open/reveal is optional UI polish, not required for WSL agent execution.
- [x] Recorded user preference: happy path first, clear error messages for error paths, rich failure flows later.
- [x] Recorded that implementation should wait until after compaction / next prompt.
- [x] Ran six-lane read-only max-confidence review and folded synthesis into this plan.
- [x] Added public Core/runtime intent model for built-in current-RID, managed WSL, and external endpoint acquisition with WSL distro/authority plus Linux workspace path carried as non-secret target metadata.
- [x] Kept `ServerWorkspacePath` external-endpoint-only and routed managed WSL through `ExecutionTarget.WorkspacePath` instead of public endpoint reuse.
- [x] Added managed WSL launch construction and fail-closed resolver path using explicit `wsl.exe --distribution <distro> --exec <sidecar>` and environment/`WSLENV` credential handoff rather than command-line secrets.
- [x] Scoped shared sidecar lease identity and startup-failure latches by acquisition target so managed WSL, built-in current-RID, and different authorities do not poison/share the wrong bucket.
- [x] Made request headers, attach/catalog matching, global-event directory matching, autosave identity, runtime terminal-row identity, SampleHost shell state, and exact session binding aware of managed WSL target/acquisition metadata where source-testable.
- [x] Preserved manual external WSL behavior as operator-owned `ServerEndpoint` plus `ServerWorkspacePath` and persisted no managed endpoint/auth/secret/process data.
- [x] Added focused runtime/SampleHost source tests for lease separation, failure scoping, managed WSL Linux path headers, command-line secret avoidance, no-secret persistence, and manual external preservation.
- [x] Initial implementation validation: `dotnet build OpenCodeAvalonia.sln -m:1` passed; focused Runtime WSL/shared-sidecar tests passed; focused SampleHost WSL persistence/recovery tests passed; the initial fast-suite result was superseded by the final failed-once-then-passed fast-suite evidence recorded above.
- [x] Follow-up fix pass closed review defects: invalid acquisition/target combinations now fail closed before lease acquisition; managed WSL dev sidecars require WSL-side provenance/hash validation; managed WSL launch uses an allowlisted environment and does not inherit host `WSLENV`; Linux event directories and managed WSL workspace lease state use exact case-sensitive identity; SampleHost no longer seeds primary Windows/local catalog defaults into incompatible WSL targets.
- [x] Follow-up validation: targeted runtime tests for `OpenCodeRuntimeSessionSharedSidecarTests`, `OpenCodeServerProcessLaunchTests`, `OpenCodeSharedSidecarLeaseManagerTests`, and `OpenCodeSidecarConnectionSecurityTests` passed; targeted SampleHost tests for managed WSL persistence and target-aware model defaults passed; `dotnet build OpenCodeAvalonia.sln -m:1` passed after the final resolver environment fix; earlier Controls fast-suite instability was superseded by the final exact-test, Controls-project, and full fast-suite reruns recorded above.
- [x] Risk validation status: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` was attempted and blocked by missing `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; the command failed with Runtime project totals Failed 11, Passed 10, Total 21 and the required asset-root message recorded above. Source tests are supplemental only and do not create a managed WSL support claim.
- [x] Second-review source fix: managed WSL release sidecars no longer pass on version string alone when WSL-side provenance output reports a missing stamp; the source-testable parser now fails closed unless stamp/hash data is present and matching.
- [x] Second-review source tests added for managed WSL invalid runtime config combinations, missing/mismatched WSL-side provenance output, Linux case-sensitive managed WSL workspace lease state, managed WSL exact-recovery identity mismatches, and managed WSL menu/detail labels.
- [x] Second-review validation: focused runtime regression test command passed after correcting the lease-state assertion to avoid launch-resolution-count coupling; focused SampleHost managed WSL recovery/display tests passed; `dotnet build OpenCodeAvalonia.sln -m:1` passed; `git diff --check` passed. Live WSL/server/UI validation remains blocked/not run by instruction.
