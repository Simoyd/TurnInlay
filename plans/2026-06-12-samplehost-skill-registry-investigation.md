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

## Current Technical Hypothesis

The bug is likely in the prompt/tool execution skill-registry path, not in the `/skill` list route alone. The prompt/tool path is seeing a `Skill.Service` registry with only three skills, while standalone/manual routes can see five.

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

This nested layer shape may allow `/skill` and prompt/tool execution to observe different `Skill.Service` instances or initialization contexts. Continue by proving or falsifying that layer-divergence hypothesis instead of patching config first.

## Preferred Proper Fix Direction

Avoid a config-only workaround unless a temporary operator unblock is explicitly requested. The durable fix should make the same config work in all routes/environments.

Recommended next steps:

1. Add a focused regression test that exercises the prompt/tool `skill` path, not only `/skill`, with a skill whose frontmatter description contains an unquoted colon.
2. Prove whether duplicate `Skill.defaultLayer` provisioning creates inconsistent skill registries between `/skill`, system prompt skill list, and `SkillTool.execute(...)`.
3. Fix the layer/service composition so all runtime routes use one consistent skill registry per instance context, or otherwise prove a different cause.
4. Add loud diagnostics for skipped skill files when parsed frontmatter is not `{ name: string, description?: string }`; silent dropping made this investigation unnecessarily hard.
5. Keep the parser/sanitizer behavior centralized. Do not add random reparsing hacks in SampleHost or OpenCodeAvalonia runtime/control code.

## Flat Done Ledger

- [done] Verified current packaged SampleHost process restart by changed PID (`5408`) and child sidecar PID (`788`).
- [done] Verified new Pane 13 persisted session binding to `session-id-0358`.
- [done] Verified Pane 13 `skill("avalonia")` actually failed through the tool path, with only three available skills.
- [done] Separated manual PowerShell/package probe evidence from SampleHost-created evidence.
- [done] Falsified `OPENCODE_DISABLE_AUTOUPDATE` as the direct cause using an isolated package probe.
- [done] Identified unquoted-colon frontmatter correlation for the two missing skills.
- [done] Identified nested `Skill.defaultLayer` provisioning as a high-value next investigation target.

## Manual Blocker And Bypass Ledger

- Manual/UI validation remains operator-owned. Agents should not launch SampleHost UI unless explicitly authorized for that exact launch.
- Live SampleHost sidecar auth credentials were not extracted; direct HTTP queries against the exact live sidecar remain blocked unless credentials are provided through an approved route.
- Some newest DB state may exist only in the WAL during a live SampleHost run; use WAL-aware inspection or immutable DB reads carefully and do not assume checkpointed DB rows are complete.
- No code fix has been implemented or validated yet.

## Validation Status For This Handoff

- Source/product validation: not applicable; no product code changed.
- Investigation evidence: passed for the process/session/WAL facts listed above.
- Docs validation: passed with `git diff --check` and a conflict-marker scan under `plans/`.
