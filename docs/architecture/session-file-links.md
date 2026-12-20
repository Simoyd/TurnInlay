# Session-relative file links

## Repair — 2026-11-15

The reported Markdown target was relative (with spaces and a `:line` suffix). Runtime already reduced native moves into its current execution directory, but Controls resolved default opens only against the original configured workspace. DebugHost's bridge used the same root-only fallback. No upstream change was needed.

The repair exposes Runtime's existing directory through `ITurnInlaySession.ExecutionDirectory` and captures it in `TurnInlayExternalOpenRequest.ExecutionDirectory` before invoking callbacks. The shared default opener prefers this captured base. Host callbacks retain raw targets and line information. No polling, click-time HTTP fetch, location cache, session restart, layout change or workspace reassignment is added. The root-only resolution assumption is replaced; obsolete subsystems to delete: none.

## Decisions for review

- **F1 — used:** Resolve relative links at activation against the current session, not the pane root or a guessed per-message historical directory. Existing canonical move/reattach/new-conversation state owns the value. Unknown directory falls back to the configured workspace as before. Reset/replacement cannot retain a cached old base.
- **F2 — used:** Add the directory to the preview session interface and external-open request. Controlled implementations are updated; no compatibility adapter is added. Hosts still own custom opening and remote/managed-WSL path mapping. Absolute targets, retained copies, URL/scheme guards and default-open suppression are unchanged.

## Validation

- **passed:** The new headless Ctrl-click regression after the fix, covering root → worktree → root → another worktree using one already-rendered link with spaces and a line suffix. It **failed** on the original resolver with the root path instead of the worktree path.
- **passed:** Focused Runtime, Controls and DebugHost checks (48 cases), including canonical/buffered moves, moved reattach/import, `/new`, reset/replacement, captured host context despite a callback-triggered move, raw host targets and managed-WSL suppression.
- The first focused run **failed** an existing link test that clicked before background Markdown publication; its unchanged exact rerun **passed**. A parse-only drain still **failed**, because publication is dispatched separately. The affected four link-dispatch tests now await both parse completion and dispatcher/layout publication; final focused checks **passed**. No product timing workaround was added.
- A new lifecycle test initially **failed** because `guide.md:2` is interpreted as an absolute URI by the unchanged scheme guard. Its fixture now uses the explicit relative form `./guide.md:2`; URI normalization expansion is not part of this directory fix.
- **passed:** Solution build (zero warnings/errors) and exact reruns of all three link/lifecycle tests that failed during development (3/3).
- The first canonical fast suite **failed** `WorkspaceIconMenuTargetsClickedWorkspaceWithoutSelectingAndPersists`: the persisted icon was `default` rather than `frontend`. Its unchanged exact rerun and final full rerun **passed**. The failure is in sample shell-state persistence, not external-open dispatch; this change only adds a null directory getter to that suite's fake session. No icon/persistence code or test expectation was changed, and the intermittent cause is not established.
- **passed:** Final `bash scripts/run-fast-tests.sh`: 2,474 passed, four existing Windows-only skips, no failures. `bash scripts/run-slow-tests-with-sidecar.sh`: 98/98 (Runtime 77, Controls 21), including `NativeArtifactAgentMovesReturnReopenAndNewKeepPaneRoot`; all projects completed within the unchanged watchdogs. Whitespace/conflict-marker and final scope checks **passed**.
- Selected DebugHost app-local artifact: `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, `2.2.5-avalonia.dev`, unchanged gitlink/source `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`, SHA-256 `69d27626b6362a090bbe241227fc267776c306e056b9ffea70d684aedea7c058`. Stamp/hash agreement **passed**. Live scripted-provider proof uses synthetic workspaces/profile state, not a real model or user account. Logs remain ignored under `artifacts/session-file-links/` in the retained task worktree.
- Windows default-app launch and interactive packaged-app reproduction: **not run** from WSL. Linux/headless tests intercept the OS opener; they do not prove a Windows file association or deployment.

## Handoff boundary

Blockers: none for the validated local implementation. Human decisions: none. Publication/deployment are not requested. The operator's Windows-native checkpoint is to open a relative Markdown file link after moving an attached session to a worktree, then after returning it to root; the target must follow the session while pane workspace identity stays unchanged. No Windows interop or real user files/profiles were accessed. The retained handoff is `ai/session-file-links`, based on parent `497eaedf3604c85d4f6180b8f746f1f525fdf735`; no protected-root integration or cleanup was requested.

Expansion options: per-message historical path attribution or automatic remote/WSL mapping would need explicit scope and authoritative mapping data; neither is inferred from transcript text.
