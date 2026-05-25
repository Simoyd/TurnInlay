# Zellij SampleHost Default Persistence Plan

## Status

- Phase: ready-for-implementation
- Last updated: 2026-05-25
- Current confidence: high after max-confidence review
- Branch/worktree: `ai/operator-parity-prevalidation` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-operator-parity-prevalidation`
- Next action: wait for a separate implementation instruction.

## Goal

Make `OpenCodeAvalonia.ZellijSampleHost` behave like the default SampleHost manual/smoke path by enabling shell persistence by default for normal no-argument runs.

Expected user outcome: run the SampleHost, add panes/use LLM sessions, close the app cleanly, reopen the app, and see the prior shell tabs/panes/workspaces/session bindings restored by default.

## Scope

- Default no-argument SampleHost persistence is on.
- Default state root is a SampleHost-specific local app-data directory.
- The current process working directory remains the initial workspace seed when no valid persisted shell state exists.
- Later launches restore persisted tabs, panes, workspace metadata, layout state, and exact pane/session bindings from app data.
- Invalid/corrupt/incompatible state is quarantined inside the SampleHost state root before a new clean state is created.
- Startup corruption/quarantine/fatal recovery messages use modal dialog behavior, not persistent status-bar chrome.
- Add or keep explicit switches for disable/reset/custom-state workflows.
- Update tests and docs to reflect SampleHost persistence as the default manual/smoke-host behavior.

## Out Of Scope

- WU11/manual validation execution.
- RC packaging/release identity/provenance.
- Provider settings UI, credentials, OAuth/account/config mutation, account/org policy, token refresh.
- Archive/reopen, destructive delete/kill/retention lifecycle semantics.
- Route-backed orphan auto-placement beyond exact persisted pane/session bindings.
- Final Zellij parity or making SampleHost behavior product shell doctrine.
- Any push/merge/cleanup; this plan is advisory until implementation is explicitly requested.

## Authority Inputs

- `AGENTS.md` product/workflow boundaries.
- `plans/2026-05-21-pre-manual-validation-rc-sequence-plan.md` for existing WU8 shell-state and recovery truth.
- Current SampleHost settings/parser in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleHostSettings.cs`.
- Current SampleHost shell-state persistence in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` and `ZellijSampleShellState.cs`.
- User decisions in this thread:
  - persistence should be default for no-argument EXE runs;
  - current directory seeds first-run workspace;
  - persisted workspaces/tabs win on later launches;
  - corrupt state should be moved aside before creating clean state;
  - quarantine stays inside the Zellij SampleHost state directory under a `corruption`-style subdirectory;
  - if move fails, do not overwrite; show modal fatal error and terminate;
  - modal dialogs are preferred over status-bar messages for startup recovery/fatal notices;
  - optional override switches are desired if they fit cleanly.

## Current Plan

### 1. Default State Location

Introduce a SampleHost-owned state root resolved from local app-data by default, for example:

- Windows: `%LOCALAPPDATA%/OpenCodeAvalonia/ZellijSampleHost/`
- Linux/macOS: the platform local-app-data equivalent available from .NET/Avalonia runtime APIs.

The default shell-state file lives inside that root:

```text
ZellijSampleHost/
  shell-state.json
  corruption/
    <timestamp>/
```

The implementation should avoid creating sibling directories at the broader `OpenCodeAvalonia` app-data level for each corrupt state. Corruption backups belong under the SampleHost state root.

If a safe local app-data directory cannot be resolved or created, fail visibly with a modal fatal error rather than silently writing state to the current directory, temp, or another surprising fallback.

### 2. Default Startup Semantics

No arguments:

1. Resolve default state root and `shell-state.json`.
2. If valid persisted shell state exists, restore tabs/panes/workspaces/layout/session bindings.
3. If no state exists, seed the initial workspace from the current process directory.
4. Save shell state on clean close.

If a user launches from a different current directory after state exists, persisted shell state wins. Current directory only seeds fresh/no-state/reset starts.

### 3. Valid, Invalid, And Corrupt State

Use clearer UX wording such as `valid shell state`, `invalid shell state`, or `corrupt shell state` instead of `trusted` where user-facing.

Valid shell state means structurally safe and unambiguous enough to restore:

- supported schema version;
- non-empty tabs/panes;
- required IDs/titles/workspace paths present;
- unique tab and pane IDs;
- active tab exists;
- selected stacked pane references existing panes.

Missing pane session IDs should not invalidate the whole shell state. Restore those panes as unbound panes with latest-autosave attach disabled.

### 4. Quarantine Policy

When default state recovery finds invalid/corrupt/incompatible shell state:

1. Do not partially restore it.
2. Move current SampleHost-owned state entries into:

   ```text
   ZellijSampleHost/corruption/<timestamp>/
   ```

3. Preserve the existing `corruption/` directory and avoid moving it into itself.
4. Create a new clean state root as needed.
5. Start fresh from `--workspace` or current directory.
6. Show a modal dialog explaining that previous state was corrupt/invalid, was moved to the backup path, and a clean state was started.

If the move fails:

1. Do not overwrite or delete the original state.
2. Show a modal fatal error explaining that state is corrupt and could not be moved safely.
3. Terminate/close the SampleHost.

No copy fallback is planned. A failed move is treated as a larger operator/agent-recovery problem.

Partial move edge case: if a prior failed move left partial state behind, a later launch may quarantine remaining entries into another timestamped directory. That is acceptable.

Default-state quarantine is state-root scoped for SampleHost-owned entries, not a move of the root directory into itself. Custom arbitrary `--shell-state <path>` quarantine is file-scoped by default: move the explicitly named state file into a timestamped `corruption/` directory near that file, and do not move arbitrary parent-directory contents.

### 5. Switch Semantics

Keep existing switches and add opt-outs/reset if they fit cleanly:

- `--workspace <path>`: seed workspace for fresh/no-state/reset starts; persisted state wins unless reset/no-recover changes behavior.
- first positional path: same as `--workspace <path>` when no explicit workspace is supplied.
- `--shell-state <path>`: custom shell-state file path. For custom arbitrary files, quarantine behavior may be file-scoped or parent-dir scoped; max-confidence review should recommend the safest narrow default.
- `--recover-shell-state`: may become redundant if recovery defaults on; preserve as harmless compatibility if practical.
- `--no-recover-shell-state`: ignore existing state for this run. To avoid accidental overwrite of a state file the operator chose not to recover, do not save over an existing ignored target unless paired with `--reset-shell-state`; saving may still occur when no existing target was skipped.
- `--no-shell-state`: disable both load and save.
- `--reset-shell-state`: move existing state into a `reset/<timestamp>/` backup using the same no-copy/no-overwrite move policy, then start fresh. If reset backup move fails, fail visibly and do not overwrite.

Treat missing values for `--workspace`/`--shell-state` and unknown `--...` options as visible startup errors rather than silently falling back to default app-data persistence.

Recommended default: persistence and recovery both on unless disabled.

### 6. Modal UX

Use modal dialogs for startup corruption/quarantine and fatal move failure messages. Do not consume permanent status-bar space for these notifications.

Modal content should include:

- what happened;
- backup path if quarantine succeeded;
- that a clean state was started, or that the app must terminate because state could not be moved safely.

Show startup quarantine/fatal dialogs after an owner window exists but before seeded pane startup begins. Fatal startup paths must suppress close-time shell-state saving so a corrupt state file is not overwritten during shutdown.

### 7. Save Failure And Atomicity

Default persistence makes shell-state writes user-visible data. Save through a same-directory temporary file followed by replace/move instead of direct overwrite.

If close-time save fails, do not silently close and do not overwrite previous state. Conservative behavior:

1. show a modal error;
2. keep the app open by default;
3. allow an explicit operator choice to exit without saving only if it does not overwrite the prior state.

### 8. Runtime Session Binding Policy

Recovered bound panes use exact persisted `ExistingSessionId` only.

Do not guess unrelated latest autosaves for unbound panes. If exact binding fails, fail closed through existing conservative runtime/control behavior and keep the pane usable rather than attaching another session.

When exporting shell state after a recovered pane has not yet produced a new `ActiveSessionId`, preserve the recovered exact binding unless the operator intentionally resets, clears, changes workspace, starts a replacement session, or the implementation can confidently classify the old binding as invalid. A quick close or failed attach should not erase a valid persisted binding.

## Defaults And Decisions Made

- Persistence default: on.
- Recovery default: on.
- First-run workspace seed: current directory or `--workspace`.
- Later-run workspace source: persisted shell state.
- Quarantine location: inside SampleHost state root under `corruption/<timestamp>/`.
- Quarantine operation: move, not copy; no fallback copy; default state moves SampleHost-owned entries and preserves reserved backup directories.
- Custom `--shell-state` quarantine: file-scoped, not parent-directory scoped.
- Move failure: modal fatal error and terminate without overwrite.
- Corrupt-state notification: modal dialog, not status bar.
- Missing session IDs: restore unbound panes, not invalid whole state.
- Unbound panes: latest-autosave attach disabled by default.
- Close-time save failure: modal and preserve prior state; do not silently close after failed save.
- `--no-recover-shell-state`: do not overwrite an ignored existing target unless reset semantics explicitly moved it aside first.

## Synthesized Review Findings

Five read-only max-confidence lanes reviewed the plan through product/UX, data safety, implementation architecture, validation, and docs/workflow lenses.

Material findings incorporated into the plan:

- Default persistence should be owned by executable/default settings resolution and remain injectable for tests so headless tests do not touch real app data.
- Quarantine should preserve data but avoid moving arbitrary custom parent directories; default state is SampleHost state-root scoped, custom `--shell-state` is file-scoped.
- Fatal startup/quarantine paths must bypass normal close-save behavior to avoid overwriting corrupt state.
- Shell-state saves should be atomic-ish via same-directory temp plus replace/move.
- Close-time save failures need modal handling and must not silently lose state.
- Existing restored `ExistingSessionId` values must not be erased on quick close or failed attach before a new `ActiveSessionId` appears.
- `run-windows.cmd` currently changes current directory to the repo root before launching; implementation should preserve/pass the caller's original working directory as the first-run workspace seed if wrapper no-arg behavior is expected to match direct EXE no-arg behavior.
- Plan/docs wording should say `SampleHost default manual smoke path`, not product/canonical shell.
- A `Manual Blocker And Bypass Ledger` is required for active plan compliance.

## Human Decisions

None. Reviewers found no non-defaultable human decisions before implementation.

## Gaps, Concerns, And Blockers

- Need confirm the best .NET/Avalonia API for cross-platform local app-data path.
- Need ensure modal display can happen safely during startup after window creation without stealing persistent UI space.
- Need ensure quarantine does not recursively move the reserved `corruption/` directory.
- Need ensure default persistence does not break tests or agent/headless runs; tests may need explicit `--no-shell-state` or temp state paths.
- Need ensure `run-windows.cmd` no-arg first-run workspace behavior matches direct EXE no-arg behavior by preserving or passing the caller working directory.
- Need ensure close-time save failure and fatal-startup close paths cannot overwrite existing state.

## Acceptance Criteria

- Running `OpenCodeAvalonia.ZellijSampleHost` with no arguments creates/uses the default app-data shell state.
- First no-state run seeds the workspace from the current directory.
- A later no-argument run restores persisted tabs/panes/workspaces/layout/session bindings.
- Added panes persist after clean close/reopen.
- Exact pane/session bindings persist when valid.
- Missing session IDs restore as unbound panes without attaching unrelated latest autosaves.
- Corrupt/invalid state is moved into `corruption/<timestamp>/` and a modal informs the user of the backup path.
- If quarantine move fails, the app shows a modal fatal error and exits without overwriting state.
- Shell state writes use same-directory temp/replace behavior and do not directly truncate/overwrite the prior valid state.
- Close-time save failure shows a modal and preserves the prior state instead of silently closing after a failed save.
- Quick close or failed exact attach does not erase a recovered pane/session binding.
- `--no-shell-state`, `--no-recover-shell-state`, `--reset-shell-state`, `--shell-state`, and `--workspace` behavior is tested and documented if implemented.
- Docs state SampleHost persistence is default while still keeping behavior sample-owned and non-authoritative product shell doctrine.

## Validation Strategy

- Focused unit/headless tests for settings parsing and default path behavior.
- Focused Zellij SampleHost tests for:
  - no-arg default save/recover;
  - first-run current-directory seed;
  - persisted state winning over later current directory;
  - corrupt-state quarantine path;
  - move-failure fatal path if injectable/testable without filesystem races;
  - close-time save failure handling;
  - reset/no-shell-state/no-recover-shell-state semantics;
  - exact session binding persistence and unbound-pane behavior.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` if modal/control-adjacent behavior is touched.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` or `Risk=TranscriptScroll` only if control rendering/import behavior changes.
- `git diff --check` and conflict-marker scan.
- GUI/manual smoke remains not run unless explicitly authorized.

## Implementation Handoff

Implementation should start from this plan after a separate implementation prompt. Keep changes sample-local unless a real reusable runtime/control gap is discovered. Do not introduce a shared sample orchestration layer. Preserve host-owned/sample-owned boundary language in docs.

Likely first implementation areas:

- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleHostSettings.cs` for default path and switch semantics.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` for startup recovery sequencing, modal reporting, quarantine/reset/save handling, and binding export preservation.
- `run-windows.cmd` if needed to preserve/pass caller CWD as first-run workspace seed.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` for headless coverage.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/architecture/repo-map.md`, `docs/README.md`, and `plans/README.md` for docs/routing updates if touched truth changes.

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass/Resolution |
| --- | --- | --- |
| GUI/manual smoke | Not run during planning | Out of scope until implementation/manual validation is explicitly authorized. |
| Local app-data path proof | Pending implementation | Use .NET local-app-data resolution and headless tests with injected/temp paths; no real user app-data writes in tests. |
| Quarantine move failure proof | Pending implementation | Add injectable filesystem or test hook so fatal no-overwrite behavior is automated without destructive real-state setup. |
| Modal UX visual acceptance | Pending implementation/manual validation | Headless tests should prove sequencing/notification hooks; manual visual acceptance remains operator-owned unless explicitly delegated. |

## Lifecycle Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Initial user decisions captured | Complete | This plan records default persistence, quarantine, modal, and fail-closed decisions from the conversation. |
| Max-confidence review | Complete | Five read-only investigate lanes reviewed product/UX, data safety, architecture, validation, and docs/workflow. Findings are synthesized above. |
| Implementation | Not started | User explicitly requested planning/max-confidence only. |
| Validation | Not started | No implementation yet. |
