# Mapped-Drive Session Recovery Plan

## Status

- Phase: validated-awaiting-local-handoff-commit
- Last updated: 2026-05-28
- Current confidence: high for the implementation shape; live Windows proof remains manual/operator-owned.
- Next action: stage intended task files and create the local handoff commit after final safety inspection.

## Goal

Recover existing OpenCode sessions when a host-selected Windows mapped-drive workspace path, for example `Z:\home\operator`, aliases the sidecar/session metadata path, for example `\\wsl.localhost\Ubuntu-24.04\home\operator`, without weakening workspace isolation or rewriting user-selected workspace paths.

## Scope

- Product runtime fix under `src/OpenCodeAvalonia.Runtime`.
- Internal alias-aware workspace identity for existing-session attach, route-backed session catalog/get/children filtering, and directory-based managed global-event/catalog matching where applicable.
- Preserve the host-selected path externally: runtime configuration, `x-opencode-directory`, UI/display, shell state, and autosave workspace hash remain based on the selected path.
- Tests for positive mapped-drive/UNC equivalence and negative true-foreign-workspace cases.
- Docs updates for the clarified runtime behavior and validation expectations.

## Out Of Scope

- Rewriting Zellij SampleHost shell state from mapped drive to UNC.
- Adding public alias maps, host-facing canonical path APIs, or Core contract changes.
- Accepting `ExistingSessionId` by session id alone when explicit workspace metadata conflicts.
- Broad UNC-everywhere canonicalization, symlink/junction/subst-drive canonicalization, or upstream DB/session schema changes.
- Agent-launched Windows GUI smoke. Windows Zellij/DebugHost smoke remains manual/operator-owned unless explicitly authorized.

## Authority Inputs

- `AGENTS.md` product/runtime/sample boundaries and validation rules.
- `docs/reference/control-contract.md` selected UNC/mapped/local workspace routing and shared sidecar event demux rules.
- `docs/architecture/current-state.md` current runtime/session topology and SampleHost recovery truth.
- `plans/2026-05-27-neutral-sidecar-startup-directory-plan.md` rejection of UNC-everywhere workspace canonicalization while preserving selected workspace paths.
- Runtime code evidence: `OpenCodeRuntimeSession.cs`, `OpenCodeRuntimeSession.ProtocolParsing.cs`, `OpenCodeRuntimeSession.Transport.cs`, `OpenCodeGlobalEventHub.cs`.
- Sample evidence: persisted Windows shell state and OpenCode DB metadata showed Pane 12 persisted `Z:\home\operator` while the target session was stored as UNC.

## Max-Confidence Review Lanes

- Lane 1 `session-id-0740`: runtime architecture/contracts/workspace isolation.
- Lane 2 `session-id-0739`: Windows mapped-drive/UNC/WSL alias strategy and safety.
- Lane 3 `session-id-0738`: Zellij SampleHost recovery UX and product-vs-sample boundary.
- Lane 4 `session-id-0737`: validation strategy, acceptance criteria, docs, and sequencing.

Synthesis: all lanes support a runtime-local alias-aware identity fix, preserve selected path semantics, reject session-id-only recovery, and avoid SampleHost shell-state migration as the primary fix.

## Current Plan

1. Introduce a narrow internal workspace identity helper in runtime.
   - Exact normalized path match remains first.
   - On Windows, allow a proven mapped-drive-to-UNC equivalence only for comparison gates.
   - Keep the helper internal/testable, with an injectable or pure resolver seam so CI can cover behavior without a real mapped drive.
2. Apply the helper at workspace metadata gates.
   - `ExistingSessionId` attach: explicit returned workspace metadata must match selected path or proven alias.
   - Session catalog/get/children filters: accept returned rows for selected path or proven alias; continue filtering true foreign rows.
   - Managed global-event directory matching/catalog invalidation: use alias-aware directory matching before existing event fallbacks.
3. Preserve existing event session-id fallback policy.
   - “No session-id-only fallback” applies to attach/catalog/recovery checks.
   - Do not remove the current authoritative uppercase `properties.sessionID` fallback for same-session events unless a later explicit plan chooses to reopen that behavior.
4. Keep selected-path preservation explicit.
   - `OpenCodeRuntimeConfiguration.WorkspacePath`, `x-opencode-directory`, display paths, shell state, and autosave workspace hash must still use the host-selected path.
5. Update tests/docs in the same implementation pass.

## Defaults And Decisions Made

- Product/runtime fix, not SampleHost workaround.
- No public API or host configuration for aliases.
- No shell-state migration or rewrite.
- No broad canonicalization service in this slice.
- Fail closed when alias proof is unavailable or when returned metadata identifies a true different workspace.
- Preserve current same-session global-event mismatch tolerance; add alias matching ahead of it where directory checks are used.
- Manual Windows smoke is not required for automated completion, but is required before claiming live Windows mapped-drive recovery proof.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- No implementation blocker found.
- The alias detector scope must stay narrow. Mapped network drive to UNC is the accepted default; broader symlink/junction/subst support should not enter this slice without new evidence.
- Upstream/source truth for exact sidecar canonicalization may require current-RID live proof during implementation. If runtime sidecar artifact prerequisites are unavailable, record that proof as blocked rather than claiming it.
- Windows mapped-drive UI smoke is manual/operator-owned and not agent-run by default.

## Acceptance Criteria

- Existing-session attach succeeds when configured workspace is `Z:\home\operator` and returned session metadata is the proven UNC alias.
- Existing-session attach still fails closed when returned session metadata is a true different workspace.
- Catalog/list/get/children retain alias-equivalent sessions and filter true foreign sessions.
- Directory-based managed global-event/catalog matching handles alias-equivalent directories without broad cross-workspace leakage.
- `x-opencode-directory` still carries the host-selected workspace path.
- Zellij shell-state behavior remains exact persisted pane/session rebinding; no migration or rewrite is introduced.
- Docs describe internal alias-aware matching without promising broad canonicalization.

## Validation Strategy

- Focused runtime unit tests for alias helper, attach success, foreign attach failure, catalog/get/children filtering, global-event/catalog directory matching, and selected-header preservation.
- Existing focused negative tests for foreign workspace behavior must remain green.
- Run implementation validation in this order when safe:
  1. Targeted runtime tests covering the touched behavior.
  2. `dotnet build OpenCodeAvalonia.sln`.
  3. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
  4. Matching `Risk=RuntimeSidecar` tests when current-RID custom sidecar artifact prerequisites are available.
- Manual/operator Windows Zellij smoke: restart with the persisted Pane 12 `Z:\home\operator` binding and verify recovery; do not agent-launch UI unless explicitly authorized.

## Implementation Handoff

- Start with `OpenCodeRuntimeSession.PathsEqual` call sites and avoid a global behavior change that unintentionally affects snapshot import/checkpoint comparisons unless deliberately reviewed.
- Prefer a small runtime-owned identity helper used only at workspace metadata gates.
- Consider reusing the idea of `WNetGetConnection` from `tools/OpenCodeAvalonia.SidecarEnsure`, but do not expose tooling APIs or add platform dependencies unless wrapped behind a narrow internal seam.
- Keep diagnostics useful: when alias matching succeeds, record enough internal diagnostic metadata to distinguish exact match from alias match without exposing secrets.
- Update `docs/architecture/current-state.md` and `docs/reference/control-contract.md` if implementation changes runtime truth.

## Lifecycle Ledger

- [x] Confirmed the concrete persisted-state/DB mismatch: SampleHost restored `Z:\home\operator`; OpenCode stored the target session as UNC.
- [x] Compared solution options and selected runtime-local alias-aware workspace identity as the recommended path.
- [x] Ran four read-only investigate/xhigh review lanes.
- [x] Synthesized review findings into this plan.
- [x] Implemented runtime-local alias-aware workspace identity comparer with deterministic mapped-drive resolver test seam.
- [x] Applied alias-aware matching to `ExistingSessionId` attach, route-backed catalog/get/children filtering, and managed global-event directory dispatch/catalog invalidation.
- [x] Preserved selected workspace path semantics for runtime configuration and `x-opencode-directory`; no shell-state migration, public alias API, autosave hash change, or snapshot identity broadening was added.
- [x] Added focused runtime tests for mapped-drive/UNC positive matching, true-foreign negative matching, selected header preservation, catalog/get/children filtering, and directory-based global catalog invalidation.
- [x] Validation run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests"` passed on 2026-05-28 with 51 tests passed.
- [x] Validation run: `dotnet build OpenCodeAvalonia.sln` initially failed on a transient Avalonia PDB file lock; rerun as `dotnet build OpenCodeAvalonia.sln --no-restore -m:1` passed with one pre-existing extra-certs warning.
- [x] Validation run: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` initially timed out at 180 seconds after partial project success; rerun with a 360-second timeout passed across the fast suite.
- [x] Validation run: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` initially failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset; rerun with the app-local DebugHost `linux-x64` sidecar executable set passed with 17 runtime sidecar tests.
- [x] Final post-tweak validation reruns: focused shared-sidecar runtime tests passed again, and `dotnet build OpenCodeAvalonia.sln --no-restore -m:1` passed with zero warnings/errors.
- [x] Follow-up review nits addressed: restored Windows `Path.GetFullPath` normalization before mapped-drive alias syntax matching, added dot/duplicate-separator alias coverage, and added active-session global-event alias-directory delivery coverage.
- [x] Follow-up validation run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests"` passed with 52 tests after the new focused coverage.
- [x] Validation-discovered lowercase selected mapped-drive caveat addressed: selected normalized drive-letter casing is preserved for `_normalizedWorkspacePath`, `x-opencode-directory`, snapshots, and autosave workspace hashes while mapped-drive alias comparison still uses case-insensitive matching and an uppercase resolver drive key internally.
- [x] Follow-up validation run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.ExistingSessionIdAcceptsMappedDriveAliasAndPreservesSelectedWorkspaceHeader"` passed with 1 test.
- [x] Follow-up validation run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests"` passed with 52 tests.
- [x] Review lanes completed: first implementation review approved with nits, nit re-review approved with nits and no blockers, and final lowercase selected-path fix review approved with no blockers.
- [x] Final validation lane verdict: validated. Evidence recorded from the validation lane: focused shared-sidecar runtime tests passed with 52 tests; `dotnet build OpenCodeAvalonia.sln --no-restore -m:1` passed with zero warnings/errors; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with 796 total tests; initial `Risk=RuntimeSidecar` failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset; rerun with the DebugHost app-local `linux-x64` sidecar asset root passed with 17 runtime sidecar tests.
- [x] Final hygiene evidence recorded: `git diff --check` passed; conflict-marker scan over changed and untracked task files passed; manual Windows UI smoke was not run because it is manual/operator-owned and not authorized for this lane.
- [x] Selected-path inspection evidence recorded: lowercase `z:\home\operator` selected workspace preserves the lowercase request header, avoids the uppercase header, keys autosave by the lowercase selected normalized path, and writes the lowercase selected path into autosave JSON.

## Manual Blocker And Bypass Ledger

| Item | Status | Handling |
| --- | --- | --- |
| Windows UI smoke for mapped-drive recovery | Manual/operator-owned | Required before live Windows recovery claim; not agent-run by default. |
| Current-RID sidecar artifact proof | Passed for linux-x64 app-local sidecar | `Risk=RuntimeSidecar` passed with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the built DebugHost app-local sidecar executable; Windows mapped-drive UI smoke remains separate/manual. |
| Broader alias support beyond mapped-drive-to-UNC | Out of scope | Do not implement without new evidence and explicit scope expansion. |
