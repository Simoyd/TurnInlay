# Managed WSL Distro Picker And UNC Browse Plan

Date: 2026-06-02

## Status

- Phase: planning record / ready for later max-confidence review.
- Branch context: this plan lives on child branch `ai/wsl-picker-plan`, created from parent branch `ai/wsl-windows-sidecar-investigation` at `79f17b425a12ca02b15320a574274995c7c9315b`.
- Parent branch authority: `ai/wsl-windows-sidecar-investigation` is no longer owned by this agent thread. Future implementation closeout from this child branch should target that WSL branch, not `origin/dev`, unless the user explicitly changes the target.
- User-scoped features: exactly two managed WSL UX improvements are in scope: a WSL distro picker/dropdown and an optional WSL UNC folder browse convenience. No broader workspace manager, custom Linux file browser, reusable file explorer, terminal, editor, or runtime public API expansion is implied.
- Current recommendation: implement a bounded host-owned picker convenience in DebugHost and/or Zellij SampleHost, keep the editable Linux path textbox as the stable fallback, store/use Linux paths for managed WSL runtime configuration, and treat Windows UNC browsing as optional convenience that needs manual Windows proof.

## Human Decisions

Resolved by conversation:

- Use the Windows/Avalonia folder picker over WSL UNC paths as the practical browse option instead of building a full custom Linux file picker.
- Keep the text field as fallback, like the normal Windows path field plus Browse button pattern.
- If the user browses into a different valid Ubuntu WSL distro, update the distro dropdown to that distro rather than rejecting only because it differs from the prior selection.
- Scope is the two UX items only: distro picker and WSL folder browse.

Default assumptions unless later changed:

- The first implementation should stay host/sample-owned. `OpenCodeControl` remains generic and does not gain WSL picker or sidecar internals.
- Runtime remains responsible for managed WSL sidecar/session mechanics after the host supplies `WorkspacePath` and `ExecutionTarget`.
- The folder picker is optional convenience. Manual Linux path typing/pasting remains first-class and should not be removed.
- Picker-selected WSL UNC paths are converted to Linux paths for managed WSL runtime use. Do not persist UNC as the managed WSL workspace identity unless a later product decision changes runtime identity semantics.
- WSL browsing may start the selected distro and may be slow. UI copy should make this unsurprising.
- No support claim until manual Windows proof verifies actual picker behavior on the target environment.

## Goal

Improve the managed Ubuntu WSL startup/workspace UX so users do not have to hand-type both fields in normal cases:

1. Distro picker/dropdown:
   - enumerate installed WSL distributions,
   - filter/validate managed Ubuntu candidates,
   - present selectable distro names,
   - preserve a manual/fallback path for unusual cases if needed.
2. WSL folder browse convenience:
   - open a normal Windows/Avalonia folder picker pointed best-effort at `\\wsl.localhost\<distro>\...`,
   - accept returned `\\wsl.localhost\<distro>\...` or `\\wsl$\<distro>\...` paths,
   - convert the selected UNC path into a Linux path such as `/home/user/repo`,
   - update the distro dropdown if the UNC share is a different valid Ubuntu distro,
   - validate the final distro/path with WSL before applying/starting.

## Non-Goals

- Do not build a full custom Linux file picker/tree browser.
- Do not add a general file explorer, terminal, editor, browser, project scanner, or recents database as part of this slice.
- Do not restore the manual WSL external-server route.
- Do not install WSL/Ubuntu, change distro defaults, use sudo, write system/profile/global locations, or run sidecar servers during browse.
- Do not expose sidecar endpoint/auth/pid/cache internals.
- Do not claim universal stable WSL picker support before manual Windows proof.

## Research Synthesis

Read-only `investigate`/xhigh lanes used before this plan was written:

| Topic | Sessions | Synthesized finding |
| --- | --- | --- |
| WSL distro enumeration/runtime mechanics | `session-id-0550` | Distro enumeration is feasible using `wsl.exe --list`, with runtime/tooling precedent for WSL command seams, Ubuntu validation, hardened `wsl.exe`, and `$HOME`/`wslpath` helpers. Keep discovery data non-secret and separate from sidecar internals. |
| Custom Linux picker alternatives | `session-id-0549`, `session-id-0548` | A full custom Linux path browser is possible but too much for the first UX slice. Simpler options include distro dropdown, text entry, validate button, quick paths, and optional UNC picker. |
| Simpler path UX options | `session-id-0547`, `session-id-0546`, `session-id-0545` | The lowest-complexity UX is distro dropdown plus editable path textbox plus optional Browse/Validate. A UNC-backed Windows picker avoids a custom browser but must remain optional/fallback-backed. |
| UNC picker stability and risks | `session-id-0544`, `session-id-0543`, `session-id-0542`, `session-id-0541` | WSL UNC picker is viable as a bounded convenience, not as the only path selection route or a universal support claim. Risks include WSL cold-start latency, modal picker hangs, ignored start location, `TryGetLocalPath()` null, `\\wsl.localhost`/`\\wsl$` differences, case/symlink semantics, and distro/path identity mismatches. |

Core conclusion:

- **Go** for an optional host-owned WSL UNC browse convenience with typed fallback.
- **No-go** for making UNC browse the only supported path selection path.
- **No-go** for a custom Linux directory browser in the first slice.
- **No-go** for runtime/public-control API expansion unless later hosts prove the helper surface is needed.

## Design Defaults

### Distro Picker

- Add or replace the free-text distro field with a `ComboBox` populated by WSL distro discovery.
- Enumeration default command shape:
  - `wsl.exe --list --quiet` for distro names,
  - optionally `wsl.exe --list --verbose` for default/state/version hints.
- Resolve `wsl.exe` from `%SystemRoot%\System32\wsl.exe` or `%SystemRoot%\Sysnative\wsl.exe`; do not use ambient `PATH`.
- Treat distro names as opaque strings. Preserve spaces/casing and pass them through `ProcessStartInfo.ArgumentList`.
- Validate candidate managed Ubuntu distros with WSL-side checks before treating them as supported:
  - WSL2,
  - non-root default user,
  - `/etc/os-release` with Ubuntu identity.
- Default selection order:
  1. existing/saved distro if still valid,
  2. default valid Ubuntu distro,
  3. sole valid Ubuntu distro,
  4. otherwise require user selection.
- Distro enumeration/listing should not run sidecar startup.
- Preflight commands may start the distro; run them on explicit refresh/open/selection or clearly surface status.

### WSL UNC Browse

- Keep an editable `Linux workspace path` textbox.
- Add a `Browse WSL...` button near the textbox.
- Use Avalonia `StorageProvider.OpenFolderPickerAsync` where `CanPickFolder` is true.
- Suggested start path is best effort only:
  - if selected distro and current Linux path exist, suggest `\\wsl.localhost\<distro>\<path-with-backslashes-without-leading-slash>`,
  - otherwise suggest `\\wsl.localhost\<distro>\home` when possible.
- Treat `SuggestedStartLocation` as advisory. The OS/provider may ignore it.
- If picker returns no folder, no local path, throws, or user cancels, keep the existing text unchanged and show a recoverable status message.
- Accepted picker result patterns:
  - `\\wsl.localhost\<distro>\...`,
  - `\\wsl$\<distro>\...`,
  - optionally `\\?\UNC\wsl.localhost\<distro>\...` if the picker returns extended UNC paths.
- Reject non-WSL UNC paths, drive paths, URI strings, empty distro shares, NUL/control characters, and ambiguous malformed paths.
- Convert UNC to Linux path by parsing as a Windows path string, not as a URI:
  - `\\wsl.localhost\Ubuntu` -> `/`,
  - `\\wsl.localhost\Ubuntu\home\me\Repo` -> `/home/me/Repo`,
  - preserve casing, spaces, and literal `%` characters,
  - do not URL-decode `%20`,
  - trim trailing separators except root.
- After conversion, validate the selected distro/path through WSL before applying:
  - `test -d`,
  - `cd -P`,
  - `pwd -P` to get canonical Linux path when safe.
- If selected UNC distro differs from the current dropdown:
  - validate that distro as managed Ubuntu,
  - add/select it in the dropdown if valid,
  - clear or warn about any state that is target/session-specific if implementation reaches existing-session reuse paths.
- Warn for `/mnt/<drive>/...` paths because that is Linux execution against a mounted Windows filesystem.

### Validation / Check Path

- Add a lightweight `Check path` or equivalent validation affordance if it can be implemented without broad UI churn.
- Validation should be explicit/user-triggered, asynchronous, cancelable, bounded by timeout, and status-driven.
- Use WSL commands with `ArgumentList`, environment scrubbing, output caps, and no shell interpolation of user input.
- Do not use `Directory.Exists` on the final Linux path.

## Implementation Options

### Option A: DebugHost First

Pros:

- Smaller UI surface.
- The screenshot/user prompt was DebugHost-like: startup fields for distro/path.
- Easier to prove manually.

Cons:

- Zellij SampleHost remains more manual even though it is the richer smoke host.

Recommended if implementation time is limited.

### Option B: DebugHost + Zellij SampleHost

Pros:

- Consistent smoke UX across both Windows test clients.
- Zellij SampleHost already has workspace dialogs and picker seams.

Cons:

- More dialog flows to update and test: add workspace, edit workspace, pane override/start flows.
- More manual proof needed before claiming stable support.

Recommended if the next work unit explicitly targets both surfaces.

### Option C: Runtime/Public Helper API

Pros:

- Reusable by downstream hosts.
- Avoids sample-local duplication.

Cons:

- New public/product surface and support burden.
- Risks promoting host workspace UX into runtime.
- Not necessary for the first bounded slice.

Recommendation: defer until multiple real hosts need it.

## Risks And Mitigations

| Risk | Mitigation |
| --- | --- |
| Picker starts WSL or hangs during cold start | Keep Browse optional; preserve textbox fallback; show status copy that browsing may start WSL. |
| OS ignores suggested UNC start folder | Treat start location as best effort; allow users to paste/type UNC or Linux path. |
| `TryGetLocalPath()` returns null | Keep existing path unchanged and report that no filesystem path was returned. |
| `\\wsl.localhost` and `\\wsl$` behavior differs by Windows version | Prefer `\\wsl.localhost` in examples; parse both when returned or pasted. |
| Selected path belongs to a different distro | Validate the new distro and update dropdown if valid; otherwise reject clearly. |
| Windows picker path semantics obscure Linux case/symlink behavior | Validate through WSL and use canonical `pwd -P` Linux path where accepted. |
| `/mnt/<drive>` workspaces are slower/weirder for Linux tooling | Allow only with explicit warning, preserving current managed WSL warning direction. |
| Non-WSL UNC accidentally accepted | Reject non-WSL UNC for managed WSL browse. |
| Product boundary creep | Keep changes in DebugHost/SampleHost and private helpers; do not add `OpenCodeControl` API. |
| Live picker behavior not proven in Linux/headless CI | Use fake picker tests and require manual Windows proof before stable claim. |

## Acceptance Criteria

- Distro dropdown can show discovered managed Ubuntu WSL distros from a fake discovery service in tests.
- Manual distro/path entry remains possible.
- `Browse WSL...` can accept a fake picker result under `\\wsl.localhost\Ubuntu\home\user\repo` and set distro `Ubuntu` plus Linux path `/home/user/repo`.
- A fake picker result under `\\wsl$\Ubuntu-24.04\home\user\repo` is accepted and normalized to distro `Ubuntu-24.04` plus `/home/user/repo`.
- A fake picker result under a different valid Ubuntu distro updates the dropdown selection.
- Non-WSL UNC, drive paths, malformed paths, and invalid distros are rejected without changing current fields.
- Picker cancel/failure/null-local-path preserves the existing field values.
- WSL path validation uses fake WSL command seams in tests and does not require live WSL.
- Docs/status text do not claim universal stable native picker support before manual proof.

## Validation Strategy

Source validation:

- Pure parser tests for UNC-to-distro/Linux-path conversion.
- Fake distro discovery tests for default/sole/multiple/no valid Ubuntu cases.
- Fake picker tests for cancel, null path, exception, valid WSL UNC, wrong-provider UNC, and different valid distro.
- Fake WSL validation tests for success, missing directory, timeout, non-Ubuntu, WSL1, root default user if validation layer owns those checks.
- Focused DebugHost and/or SampleHost tests for UI state changes.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` when code is touched.

Manual Windows proof before stable claim:

- Open DebugHost and/or SampleHost on Windows.
- Browse to an actual `\\wsl.localhost\<UbuntuDistro>\home\...` folder.
- Verify the picker result updates distro dropdown and Linux path textbox.
- Verify manual text fallback still works.
- Verify picker cancel/failure does not destroy current fields.
- Verify selecting a different valid Ubuntu distro updates the dropdown.
- Verify selecting or entering `/mnt/<drive>` preserves the warning.
- Start managed WSL session from the selected path only after the picker UX itself is proven.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Native Windows picker behavior over WSL UNC | Stable picker support claim | Manual Windows proof on the target environment | Agents must not launch GUI/Windows picker by default and Linux CI cannot prove Shell provider behavior | Source/fake tests plus typed fallback until manual proof | Not accepted | Open manual proof | Run manual picker smoke before claiming stable Browse WSL support. |
| Distro enumeration/preflight | Distro dropdown accuracy | Installed WSL 2 Ubuntu distro with non-root user for live proof | App must not install WSL/Ubuntu | Fake tests for source proof; live validation later | Default requirement accepted from managed WSL plan | External prerequisite | Validate with fake service first, manual WSL proof later. |
| Different distro selected through picker | Workspace/session identity correctness | User accepted dropdown update behavior | Agent cannot infer future UX preference beyond current conversation | Update dropdown if valid; reject if invalid | Accepted in conversation on 2026-06-02 | Clear for planning | Implement as default in later code. |
| Full custom Linux file picker | Scope creep | None | User rejected excessive custom browser direction | Do not implement; use UNC picker convenience and textbox fallback | Rejected in conversation on 2026-06-02 | Closed | Keep out of implementation scope unless explicitly reopened. |

## Done Ledger

- [x] Recorded that the active branch ownership changed: this child branch owns the picker plan, and `ai/wsl-windows-sidecar-investigation` is now the parent/integration target for this thread.
- [x] Recorded the two scoped features: WSL distro picker and WSL UNC folder browse.
- [x] Recorded user preference for the UNC picker option over a full custom Linux picker.
- [x] Recorded user acceptance that selecting a different valid distro through the picker should update the distro dropdown.
- [x] Synthesized prior read-only xhigh research into go/no-go guidance, risks, mitigations, acceptance criteria, and validation strategy.
