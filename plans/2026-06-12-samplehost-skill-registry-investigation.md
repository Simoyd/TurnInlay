# SampleHost Skill Registry Investigation Handoff - 2026-06-12

## Purpose

Preserve the current investigation state for the Windows packaged Zellij SampleHost skill-registry mismatch before context compaction. This is an investigation handoff only; no product or configuration fix has been implemented in this plan.

## Current Verified Facts

- The user has repeatedly restarted the packaged Zellij SampleHost and created fresh panes. Do not re-open the "maybe it was not restarted" hypothesis without new contradictory process evidence.
- The latest verified restart changed process identity:
  - Previous SampleHost PID: `33964`.
  - Current SampleHost PID: `5408`.
  - Previous child `opencode.exe` PID: `27296`.
  - Current child `opencode.exe` PID: `788`.
  - Current SampleHost command line: `"C:\Temp\OpenCodeAvalonia Testing\opencodeavalonia-v0.1.win-x64\OpenCodeAvalonia.ZellijSampleHost.exe"`.
  - Current sidecar command line: `"C:\Temp\OpenCodeAvalonia Testing\opencodeavalonia-v0.1.win-x64\runtimes\win-x64\native\opencode.exe" serve --hostname 127.0.0.1 --port 0 --print-logs`.
- The latest fresh pane evidence is Pane 13 in `shell-state.json`:
  - Pane ID: `tab-dynamic-4-dynamic-13`.
  - Session ID: `session-id-0358`.
  - Workspace: `C:\Users\operator\source\repos\Unity\Burn Window`.
  - Agent/model: `build`, `openai/gpt-5.5`, variant `high`.
- Pane 13 actually called the `skill` tool with `name = avalonia`; this is not only model self-reporting.
- The live WAL contained the authoritative failure:
  - `Skill "avalonia" not found. Available skills: customize-opencode, max-confidence, worktree-flow`.
- The same package binary can expose all five skills in isolated/manual probes, so the remaining issue is not simply "the Windows package cannot parse any v0.1 skill files".
- The two skills missing from SampleHost prompt/tool execution are exactly:
  - `avalonia`
  - `ui-precedent`
- Those two skill files have unquoted colons in frontmatter `description:` values:
  - `avalonia`: `MVVM: thin...`
  - `ui-precedent`: `implementation: visible...`
- The three visible skills do not have that same frontmatter shape problem:
  - built-in `customize-opencode`
  - `max-confidence`
  - `worktree-flow`

## Important Corrections From The Investigation

- Do not use the earlier manual PowerShell `count=5` sessions as proof that SampleHost itself works. Those were separate manual/package probe servers unless tied to the SampleHost child PID and session.
- Do not claim restart is unverified. It is verified by changed SampleHost and sidecar PIDs listed above.
- Do not reduce the issue to stale persisted panes. Pane 13 is a new pane/session after a verified SampleHost restart and still fails.
- Do not reduce the issue to model refusal. The `skill` tool call for `avalonia` reached the tool and failed with a registry `NotFound` error.
- Do not reduce the issue to `OPENCODE_DISABLE_AUTOUPDATE`. An isolated package probe loaded all five skills with autoupdate both enabled and disabled.

## Paths And Evidence Locations

- Packaged app root:
  - `C:\Temp\OpenCodeAvalonia Testing\opencodeavalonia-v0.1.win-x64`
- Packaged Windows sidecar:
  - `C:\Temp\OpenCodeAvalonia Testing\opencodeavalonia-v0.1.win-x64\runtimes\win-x64\native\opencode.exe`
- Windows v0.1 profile/state:
  - `C:\Users\operator\AppData\Local\OpenCodeAvalonia\v0.1`
- WSL access to same profile/state:
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1`
- Shell state containing Pane 13 binding:
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/shell-state.json`
- DB/WAL containing the Pane 13 tool failure:
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/data/opencode.db`
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/data/opencode.db-wal`
- v0.1 skill files:
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/config/skills`

## Current Technical Finding

The bad tool error is caused by the raw `Skill.Service` registry containing only three skills at the time `SkillTool.execute(...)` calls `Skill.require(...)`. This is not a permission/filtering-only problem: `Skill.require(...)` reports `Object.keys(s.skills)` directly.

The strongest source-level cause is the skill loader's invalid-frontmatter path:

- `ConfigMarkdownCore.parse(...)` retries sanitized YAML only when the YAML parser throws.
- `skill/index.ts` previously skipped parsed frontmatter that did not satisfy `{ name: string, description?: string }` without a sanitized retry and without diagnostics.
- The two missing skills are exactly the two config skills whose `description:` frontmatter contains an unquoted `:` scalar value.
- Persisted logs show `service=skill count=3 init` without corresponding `failed to load skill` messages, which matches silent shape rejection rather than thrown parse failure.

This narrows the root cause to inconsistent handling of unquoted-colon skill frontmatter when the parser returns a nonconforming frontmatter shape instead of throwing. Duplicate/nested `Skill.defaultLayer` construction and instance lifecycle reloads are still relevant as exposure/race surfaces, but they are no longer the primary root-cause statement by themselves.

## Corrected Root-Cause Boundary

Important correction after user challenge: the upstream loader patch explains where the skills disappear, but does not yet fully explain why only the native Windows SampleHost sidecar consistently reaches that bad state while direct Windows package/TUI, direct Windows `serve` probes, WSL TUI, and WSL sidecar paths can expose all five skills.

Do not overstate the fix as a complete Windows-SampleHost-specific root cause. The current evidence supports this narrower statement:

- The observed SampleHost failure is a real raw skill-registry failure, not model self-reporting, permissions, or a restored-session-only artifact.
- The shared skill loader had a real silent failure mode: parsed-but-invalid frontmatter was skipped without sanitized retry and without diagnostics.
- The two missing skills are exactly the two unquoted-colon description skills, so this failure mode matches the observed missing set.
- The patch in upstream commit `a8db3d107` should prevent this disappearance once the bad frontmatter shape occurs.
- The deeper path-specific trigger is still unproven: something about native Windows packaged `serve` under SampleHost causes or exposes that parsed-invalid shape while the other launch paths usually do not.

Treat these as still-open candidate triggers, not proven facts:

- long-lived native Windows `serve` worker versus foreground CLI/TUI process;
- server worker reload/dispose/recreate lifecycle;
- native Windows packaged Bun/runtime parsing or bundling behavior;
- isolated `OPENCODE_AVALONIA_ENVIRONMENT_ROOT`, neutral startup directory, or launch environment differences;
- timing/race around instance reload, config loading, skill directory scanning, or config-state mutation.

The next investigation should prove or falsify the path-specific trigger directly. A good proof would compare the same executable and same isolated skill tree across direct Windows `serve` and SampleHost-style launch, while exercising `/skill`, `SkillTool.execute(...)`, and instance dispose/recreate, and recording parser output/skill names before and after reload.

Observed source-level risk areas:

- `upstream/opencode/packages/opencode/src/skill/index.ts`
  - Silently ignores entries that fail `isSkillFrontmatter(...)` after parsing.
  - `Skill.require(...)` reports only the keys present in that in-memory registry.
- `upstream/opencode/packages/core/src/config/markdown.ts`
  - Contains sanitizer support for unquoted colon scalar frontmatter.
  - Need verify whether the exact runtime path used by packaged SampleHost prompt/tool execution is using this sanitizer consistently.
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/server.ts`
  - Provides `Skill.defaultLayer` globally.
- `upstream/opencode/packages/opencode/src/session/prompt.ts`
  - `SessionPrompt.defaultLayer` also wires nested defaults including `ToolRegistry.defaultLayer`, `Agent.defaultLayer`, and `SystemPrompt.defaultLayer`.
- `upstream/opencode/packages/opencode/src/tool/registry.ts`
  - `ToolRegistry.defaultLayer` provides `Skill.defaultLayer` internally.
- `upstream/opencode/packages/opencode/src/agent/agent.ts`
  - `Agent.defaultLayer` provides `Skill.defaultLayer` internally.
- `upstream/opencode/packages/opencode/src/session/system.ts`
  - `SystemPrompt.defaultLayer` provides `Skill.defaultLayer` internally.

Additional evidence gathered after the first handoff:

- Immutable DB read showed a prior bad SampleHost session and a good manual session both used directory `C:/Users/operator/source/repos/Unity/Burn Window`, agent `build`, and no session permission override:
  - Bad: `session-id-0359`, model `openai/gpt-5.5`, variant `high`.
  - Good: `session-id-0360`, model `openai/gpt-5.5`, variant `default`.
  - This falsifies simple directory, agent, or permission mismatch as the direct cause.
- Persisted log `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/data/log/2026-06-10T125807.log` shows one worker/profile lifecycle where the same directory `C:\Users\operator` initialized with five skills, disposed the instance, recreated it, then initialized with three skills:
  - line 40: `service=skill count=5 init`.
  - line 57: `disposing instance`.
  - line 58: `creating instance`.
  - line 84: `service=skill count=3 init`.
  - No adjacent `failed to load skill` log appears for the count-three load, matching silent frontmatter-shape skip at `skill/index.ts:124` in the original source.
- A contained Windows package `serve` probe using a WSL UNC temp isolated root was blocked before serving by SQLite `database is locked`; do not treat that probe as product evidence.

## Preferred Proper Fix Direction

Avoid a config-only workaround unless a temporary operator unblock is explicitly requested. The durable fix should make the same config work in all routes/environments.

Recommended next steps:

1. Patch upstream OpenCode skill loading so a parsed-but-invalid skill frontmatter shape gets one sanitized parse retry before the skill is skipped.
2. Add loud diagnostics for skipped invalid skill frontmatter, reporting shape only rather than dumping file content.
3. Add a focused regression test that exercises the prompt/tool `SkillTool.execute(...)` path with a skill whose frontmatter description contains an unquoted colon.
4. Keep the parser/sanitizer behavior centralized in upstream OpenCode. Do not add SampleHost or OpenCodeAvalonia runtime/control workarounds.
5. Leave duplicate `Skill.defaultLayer` cleanup as a follow-up only if the sanitized-shape retry does not fix the packaged SampleHost symptom.

## Flat Done Ledger

- [done] Verified current packaged SampleHost process restart by changed PID (`5408`) and child sidecar PID (`788`).
- [done] Verified new Pane 13 persisted session binding to `session-id-0358`.
- [done] Verified Pane 13 `skill("avalonia")` actually failed through the tool path, with only three available skills.
- [done] Separated manual PowerShell/package probe evidence from SampleHost-created evidence.
- [done] Falsified `OPENCODE_DISABLE_AUTOUPDATE` as the direct cause using an isolated package probe.
- [done] Identified unquoted-colon frontmatter correlation for the two missing skills.
- [done] Identified nested `Skill.defaultLayer` provisioning as a high-value next investigation target.
- [done] Falsified simple directory/agent/session-permission mismatch using immutable DB metadata from one bad SampleHost session and one good manual session.
- [done] Found persisted count flip evidence: one worker/profile initialized `count=5`, disposed the same directory instance, then initialized `count=3` without parse-failure logs.
- [done] Refined the root-cause statement to parsed-invalid skill frontmatter being silently skipped because sanitized retry only happened on thrown parse errors.
- [done] Patched upstream `ConfigMarkdown.parseSanitized(...)` and `skill/index.ts` sanitized-shape retry in submodule branch `ai/samplehost-skill-registry-fix`, commit `a8db3d107`.
- [done] Added focused `SkillTool.execute(...)` regression for unquoted-colon descriptions in commit `a8db3d107`.
- [done] Ran available non-Bun validation: upstream `git diff --check`, parent `git diff --check`, and conflict-marker scans for touched upstream source/tests and `plans/`.
- [done] Corrected the handoff to state that commit `a8db3d107` fixes the observed silent-drop mechanism but does not yet prove why only native Windows SampleHost sidecar reaches that mechanism.

## Manual Blocker And Bypass Ledger

- Manual/UI validation remains operator-owned. Agents should not launch SampleHost UI unless explicitly authorized for that exact launch.
- Live SampleHost sidecar auth credentials were not extracted; direct HTTP queries against the exact live sidecar remain blocked unless credentials are provided through an approved route.
- Some newest DB state may exist only in the WAL during a live SampleHost run; use WAL-aware inspection or immutable DB reads carefully and do not assume checkpointed DB rows are complete.
- A Windows package lifecycle probe under `/tmp/opencode` using a WSL UNC isolated root failed before readiness with SQLite `database is locked`; an equivalent Windows-local temp root would require an explicit out-of-repo write exception.
- Upstream Bun tests are currently blocked in WSL because `bun` is not installed in this agent environment.
- The code fix is committed locally in `upstream/opencode` on branch `ai/samplehost-skill-registry-fix` at `a8db3d107`; it is not validated against a rebuilt Windows sidecar artifact yet.
- Full root-cause proof remains blocked/incomplete until the native Windows SampleHost-sidecar-specific trigger is identified. Do not present the sanitized-shape retry patch as the whole platform-specific cause.

## Validation Status For This Handoff

- Source/product validation: partially passed for source-level static checks; Bun test execution is blocked because `bun` is not installed in WSL; rebuilt Windows sidecar/SampleHost validation is not run.
- Investigation evidence: passed for the process/session/WAL facts listed above.
- Previous docs-only handoff validation passed with `git diff --check` and a conflict-marker scan under `plans/`.
