# OpenCode Agent And Skill Standards Precedent Research Plan

## Status

- Phase: plan-only handoff for a future outside-repo agent/config update.
- Last updated: 2026-06-06.
- Current confidence: high that the missing gate is process/prompt coverage for visible UI affordance precedent; medium on exact target files because global opencode config and skills live outside this repo and must be inspected by the implementing agent.
- Next action: outside-repo agent implements prompt/skill/config updates in the appropriate opencode configuration workspace, then reports exact changed paths and validation.
- Plan owner/worktree: `ai/panel-fork-subagents-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-panel-fork-subagents-plan`.

## Goal

Make proactive UX standards and precedent research a required pre-implementation gate before agents implement visible UI chrome, iconography, drag/drop, reorder, resize, tab, pane, move, or layout-affecting controls.

This plan is a routing and handoff artifact only. It does not edit global opencode config, agent prompts, skills, source code, tests, or the current drag/grip UI.

## Problem Statement

- Agents guessed visible UI/chrome/iconography during the panel drag affordance work.
- Functional tests and code validation did not catch poor visual UX or misleading affordance metaphors.
- Standards research happened reactively after the miss instead of proactively before visible UI implementation.
- The root issue is inferred as a missing UX precedent, design-system, and iconography gate, not inability to choose the better option once research and constraints were surfaced.

## Non-Goals

- Do not cargo-cult standard apps when the local app has tighter constraints or a different control contract.
- Do not override explicit app constraints such as exceptionally tight margins, tight padding, or existing pane-header chrome.
- Do not implement the current gripper/drag UI.
- Do not edit global opencode config, agent files, or skills from this repo worktree.
- Do not expand into new gripper research for this specific UI; use the drag-affordance miss only as the motivating example.

## Scope

- Update the global `build`, `workflow`, `general`, and `investigate` agent prompts/config as appropriate.
- Update the `avalonia`, `max-confidence`, and `worktree-flow` skills, or add a focused `ui-precedent` skill if that is cleaner than spreading duplicated rules.
- Update repo dispatch/review docs where they route future agents, if those docs are the right authority for OpenCodeAvalonia-specific dispatch prompts.
- Keep implementation targets outside this repo unless a later user explicitly promotes repo-local doc edits.

## Evidence And Limitations

- No prior transcript or internal reasoning proof is available in this repo plan.
- Root cause is inferred from visible config/process evidence and the current implementation miss.
- Existing global config reportedly has build/workflow custom prompt files, while general/investigate are mainly descriptions/model/reasoning settings.
- Build guidance reportedly pushes existing-pattern/code rigor but not external UI precedent or icon standards.
- Workflow can dispatch online research but reportedly does not require UX/design precedent lanes for visible UI affordances.
- General/investigate reportedly lack explicit prompt bodies requiring standards research or pushback.
- The Avalonia skill says layout is app-specific but reportedly does not require design-precedent or icon checks.
- Max-confidence can include UX/accessibility when relevant, but only when invoked.
- Repo dispatch prompt standard and `AGENTS.md` accessibility guidance reportedly lack an explicit precedent/iconography gate.
- Code tests and manual validation can pass, or be skipped, while visual UX choices still lack design-precedent review.

## Proposed Process Gate

Require a `UI Affordance Precedent Brief` before visible implementation for any visible chrome, icon, drag/drop, reorder, resizer, tab, pane, move, or layout-affecting control.

The brief must include:

- Comparable app precedents relevant to the affordance and density constraints.
- Design-system icon check with candidate icon names and source design system.
- Local repo patterns and control-slot contract, including whether existing header/title surfaces should be used before adding new chrome.
- App constraints such as tight margins/padding, focus rules, existing rows, theming, and host-owned shell boundaries.
- Recommended pattern and why it fits both precedent and local constraints.
- Rejected alternatives with reasons.
- Accessibility and keyboard fallback, including focus, automation name, tooltip, and non-pointer path.
- Validation plan covering theme, focus, narrow width, density, and manual visual status.
- Explicit pushback/blocker if the brief is absent, weak, or conflicts with local constraints.

## Agent-Specific Changes

### Build Agent

- Require the `UI Affordance Precedent Brief` before visible UI implementation.
- Stop, ask, or dispatch a read-only research lane when the brief is missing.
- Cite both external standard precedent and project-specific constraints in implementation notes.
- Do not let implementation convenience create new chrome, new rows, or guessed icon metaphors without the gate.

### Workflow Agent

- Require a read-only investigate/design-precedent lane for visible UI affordances.
- Include the gate in dispatch prompt standard guidance and gap analysis.
- Treat missing precedent as a planning gap, not as optional polish.
- Prevent implementation lanes from inventing visible chrome/rows before the brief exists.

### Investigate Agent

- Produce the standard `UI Affordance Precedent Brief` when assigned visible UI affordance research.
- Include comparable app examples, design-system icon names, negative icon list, and local constraints.
- Separate standard precedent from local app constraints so the coordinator can make an informed tradeoff.

### General Implementation Agent

- Do not guess Unicode icons, emoji, menu glyphs, sort arrows, four-way arrows, or extra chrome.
- Use the provided precedent brief, or block and request one before implementation.
- Preserve existing app density and control-slot contracts unless the brief and user decision justify changing them.

### Review And Validation Agents

- Inspect visible chrome and icon semantics, not only functional behavior.
- Check row count, padding/margin impact, control-slot choice, theme/focus states, narrow-width behavior, and keyboard path.
- Report manual visual validation status honestly as `passed`, `failed`, `not run`, `blocked`, or `not applicable`.

### Skills

- Avalonia skill: add a visible-affordance/iconography guard requiring standards research, local control-slot checks, and no guessed icons/chrome.
- Max-confidence skill: make UX, accessibility, iconography, and comparable-app precedent mandatory lanes for visible UI plans.
- Worktree-flow skill: add a dispatch reminder for visible UI affordance research when workflow agents plan implementation lanes.
- Optional focused skill: create `ui-precedent` if a single reusable checklist is cleaner than duplicating the gate across agents and skills.

## Acceptance Checklist For Future UI Changes

- Standard pattern researched before implementation.
- Comparable app precedent recorded.
- Existing header/title/control surface considered before adding new chrome.
- Correct control slot chosen and documented.
- No extra row unless explicitly justified.
- Margins and padding remain within app density constraints.
- Standard grip/icon names recorded when an icon or grip is used.
- Negative icon list recorded for misleading alternatives.
- Keyboard/context-menu fallback exists for pointer gestures.
- Automation name, tooltip, and focus behavior are specified.
- Theme, hover, focus, and narrow-width checks are planned or run.
- Manual visual validation status is reported honestly.

For the motivating drag-affordance miss, the accepted future decision is: make the existing pane header/title area draggable, exclude actual buttons/menus/interactive controls, show a subtle standard dotted grip on hover/focus inside existing header chrome, keep tight margins/padding, add no extra row, do not use `HeaderContent`, and do not use up/down, sort, four-way, menu, or ellipsis icons.

## Rollout Phases

### Phase 1 - Locate Authorities

- Inspect global opencode config, agent prompt files, and skill files from the appropriate outside-repo configuration workspace.
- Identify exact current locations for `build`, `workflow`, `general`, `investigate`, `avalonia`, `max-confidence`, and `worktree-flow` behavior.
- Confirm whether repo-local dispatch docs also need routing text.

### Phase 2 - Add The Gate

- Add the `UI Affordance Precedent Brief` requirement to implementation and workflow agents.
- Add investigate output requirements for comparable apps, design-system icon names, negative icon list, local constraints, and recommended/rejected patterns.
- Add review/validation checks for chrome semantics, icon metaphor, density, focus/theme/narrow-width, and keyboard path.

### Phase 3 - Skill Integration

- Update existing skills or create a focused `ui-precedent` skill.
- Avoid duplicated contradictory wording across skills.
- Make invocation rules clear enough that visible UI affordance work triggers the gate before code edits.

### Phase 4 - Repo Dispatch Alignment

- If repo dispatch docs are part of agent routing authority, add concise pointers to the new gate without turning prompts into product authority.
- Keep detailed checklists in the agent/skill authority or focused skill, not pasted into every prompt.

### Phase 5 - Validation And Handoff

- Run config/skill syntax or lint checks available in the outside-repo config workspace.
- Run docs-only validation for any repo-local doc changes.
- Provide a before/after example prompt for a visible UI affordance task and show where it blocks without a brief.
- Record exact changed files, validation results, and any manual blocker/bypass rows.

## Implementation Targets For Outside-Repo Agent

- Global opencode agent definitions or prompt files for `build`, `workflow`, `general`, and `investigate`.
- Global opencode skills for `avalonia`, `max-confidence`, and `worktree-flow`, or a new `ui-precedent` skill.
- Repo-local dispatch/review docs only if the implementing agent is explicitly scoped to update this repo after the global config/skill changes are known.

## Validation Strategy

### Current Plan-Only Validation

- `git diff --check`.
- Conflict-marker scan over edited Markdown.
- Targeted stale-wording scan for wording that claims implementation, edits global config, or promotes current UI code changes.
- Product build/tests: not applicable for docs-only plan/index changes.

### Future Implementation Validation

- Config/skill syntax validation for edited opencode configuration files.
- Review a sample visible UI implementation prompt and verify it requires or dispatches a `UI Affordance Precedent Brief` before code edits.
- Review an investigate prompt and verify it requests comparable precedents, design-system icon names, negative icon list, local constraints, accessibility fallback, and validation plan.
- Review an implementation prompt and verify it blocks guessed icons/chrome when the brief is missing.
- Review a validation/review prompt and verify it checks chrome semantics, row/padding impact, control slot, theme/focus/narrow width, keyboard fallback, and manual visual status.

## Done Ledger

| Date | Actor | Item | Status | Evidence |
| --- | --- | --- | --- | --- |
| 2026-06-06 | User + `gpt-5.5 docs lane` | Promoted proactive UI precedent research into a future agent/skill/workflow improvement plan. | Done | This plan records problem, non-goals, scope, gate, agent-specific changes, acceptance checklist, rollout phases, validation, and limitations. |
| 2026-06-06 | User + `gpt-5.5 docs lane` | Kept current work docs-only and repo-local. | Done | No source code, tests, global opencode config, agent files, or skills are modified by this plan update. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Global opencode config and skill edits | Actually enforcing the new proactive precedent gate in future agents | Outside-repo agent/operator with authority to edit global opencode config, agent files, and skills | This repo task is explicitly scoped to docs-only plan/index updates and must not mutate global opencode configuration | No enforcement bypass claimed; this plan is a handoff artifact only | User explicitly scoped global edits to another outside-repo agent | Blocked for implementation, not blocked for this plan | Dispatch an outside-repo agent to implement the listed config/skill changes |
