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
- The latest bad WAL timeline for Pane 13 is session `session-id-0358`:
  - Tool call timestamp: `2026-06-12T01:53:53.339Z`.
  - Tool error timestamp: `2026-06-12T01:53:53.341Z`.
  - Error: available skills were exactly `customize-opencode, max-confidence, worktree-flow`.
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
- Matching latest SampleHost sidecar data-log evidence is absent for the Pane 13 timeline because SampleHost native serve launches with `--print-logs`; upstream print mode writes logs to stderr instead of `sidecar-state/data/log`, and OpenCodeAvalonia drains startup stdout/stderr into a non-durable startup buffer after successful native launch.
- v0.1 skill files:
  - `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/config/skills`

## Current Technical Finding

The bad tool error is caused by the raw `Skill.Service` registry containing only three skills at the time `SkillTool.execute(...)` calls `Skill.require(...)`. This is not a permission/filtering-only problem: `Skill.require(...)` reports `Object.keys(s.skills)` directly.

The source-level failure crosses the parser dependency cache and the old skill loader's invalid-frontmatter path:

- `ConfigMarkdownCore.parse(...)` retries sanitized YAML only when the YAML parser throws.
- `gray-matter@4.0.3` caches the original invalid content before parsing, so a first thrown parse can poison later same-process parses with invalid/empty data that no longer throws.
- `skill/index.ts` previously skipped parsed frontmatter that did not satisfy `{ name: string, description?: string }` without a sanitized retry and without diagnostics.
- The two missing skills are exactly the two config skills whose `description:` frontmatter contains an unquoted `:` scalar value.
- Persisted logs show `service=skill count=3 init` without corresponding `failed to load skill` messages, which matches silent shape rejection rather than thrown parse failure.

This narrows the root cause to `gray-matter` cache poisoning causing same-process unquoted-colon skill frontmatter reparses to return a nonconforming shape instead of throwing. Duplicate/nested `Skill.defaultLayer` construction and instance lifecycle reloads are exposure surfaces because they cause same-process reparsing, but they are not a separate OpenCode skill-loader path.

## Corrected Root-Cause Boundary

Important correction after user challenge and follow-up source verification: upstream commit `a8db3d107` fixed a real silent-drop mechanism, and the actual SampleHost trigger is now identified at source level. The issue is not a different OpenCode skill-loader code path. It is same-process parser dependency state caused by `gray-matter@4.0.3`'s global content cache after the first thrown parse of invalid frontmatter.

## Verified Actual Root Cause

The verified mechanism is `gray-matter@4.0.3` cache poisoning after an initial thrown parse of invalid/unquoted-colon YAML frontmatter:

- `gray-matter@4.0.3` caches by original content before parsing (`matter.cache[file.content] = file` before `parseMatter`), initializes `file.data = {}` before parse, and returns cache hits without reparsing.
- On the first parse of an unquoted-colon skill `SKILL.md`, `ConfigMarkdownCore.parse(...)` sees the thrown parser error, OpenCode catches it, and the sanitized retry succeeds, so all five skills can load.
- That first thrown parse has already cached the original bad content with invalid/empty `data`.
- A later same-process parse of the same original content returns the cached invalid `data: {}` without throwing, so the pre-`a8db3d107` loader's `if (!isSkillFrontmatter(md.data)) return` silently skips the skill instead of invoking sanitized retry or logging a parse failure.
- Same-process instance dispose/recreate, or a separate `Skill.Service` layer construction in a long-lived `serve` worker, triggers the second parse. This matches the observed `count=5 -> dispose/recreate -> count=3` lifecycle.
- The skipped skills are exactly `avalonia` and `ui-precedent`, the two skills whose descriptions contain unquoted colon scalars.

This explains why direct fresh probes can show all five skills while the native Windows SampleHost shows three after a rebuild. SampleHost and the direct wrapper use the same executable/config when configured for `v0.1`, but SampleHost runs a long-lived runtime-owned authenticated `serve` process with neutral cwd, `OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING=1`, `OPENCODE_AVALONIA_ENVIRONMENT_ROOT`, per-request `x-opencode-directory`, and instance leasing. Fresh direct probes may only exercise the first parse in a new process, where the thrown parse is rescued by sanitized retry. SampleHost's long-lived same-process instance lifecycle exercises the later cached parse and exposes the silent skip.

## Latest Refined Investigation Conclusion

The accepted root cause is `gray-matter@4.0.3` parser cache poisoning after the first sanitized parse, with the visible failure triggered by same-process instance recycle/rebuild. The first raw YAML parse of the `avalonia` and `ui-precedent` skill descriptions throws because their frontmatter contains unquoted colon scalars. OpenCode's sanitized retry then loads the skills successfully, but `gray-matter` has already cached the original bad content with invalid/empty data. A later same-process parse after instance disposal/recreation returns that poisoned cache entry without throwing, so the old skill loader silently skips invalid frontmatter instead of retrying or logging.

This final conclusion rejects or qualifies the major alternative explanations:

- Config-root-loss is rejected as the primary root cause. `Global.Path.config` is process/static and cannot be changed by `InstanceStore` dispose/recreate; post-recycle logs still reference the v0.1 `sidecar-state` config directory and MCP configuration; and no smaller global/user skill set with exactly `max-confidence` plus `worktree-flow` was found.
- A Windows-only parser or packaging explanation is qualified, not accepted. Historical Windows and WSL evidence both show the same lifecycle pattern: `service=skill count=5` followed by dispose/recreate and then `service=skill count=3`.
- Current WSL success is explained by lack of recycle exposure, not Linux immunity. The current WSL runner shows `serve --print-logs`, `service=skill count=5`, and no observed dispose/recreate or `count=3` transition.
- The latest Windows bad WAL has a precise tool timeline but no matching durable sidecar log file because `--print-logs` routes native serve logs to stderr, and OpenCodeAvalonia currently keeps that stream only in a non-durable startup buffer after successful native launch.

Caveat: the latest live PID's `gray-matter` cache was not directly instrumented. The conclusion is still strong enough for handoff because source inspection, in-memory parser behavior, historical cross-platform `count=5 -> dispose/recreate -> count=3` logs, the exact missing skill pair, the latest WAL error, and falsified config-root-loss / Windows-only alternatives all point to the same mechanism.

Evidence supporting this root cause:

- Persisted log `/mnt/c/Users/operator/AppData/Local/OpenCodeAvalonia/v0.1/sidecar-state/data/log/2026-06-10T125807.log` shows `service=skill count=5 init` at line 40, `disposing instance` / `creating instance` at lines 57-58, and `service=skill count=3 init` at line 84, with no parse failure log.
- The same config root was used; no missing file or root switch evidence was found.
- Bad SampleHost sessions and the good manual session used the same Unity/Burn Window directory.
- Source-level verification found the `gray-matter@4.0.3` cache behavior described above and confirmed the package sidecar stamp points to prepatch upstream `1db1083e6...`.
- In-memory reproduction showed the first `ConfigMarkdownCore.parse` returns `name`/`description` data after sanitized retry, while a second same-content parse returns `data: {}` without throwing.
- Historical Windows and WSL logs both show `service=skill count=5` before instance disposal/recreation and `service=skill count=3` after the same-process rebuild.
- Current WSL no-recycle evidence shows `serve --print-logs` and `service=skill count=5`, with no observed dispose/recreate or `count=3` transition; this explains the current WSL pass as no cache-reuse trigger.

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

## Upstream/Desktop Ownership Findings

Additional ownership investigation narrows responsibility to an upstream/custom-fork OpenCode parser/skill lifecycle bug exposed by OpenCodeAvalonia's supported sidecar usage, not to OpenCodeAvalonia sidecar misuse:

- Pinned/custom OpenCode intentionally supports one long-lived `serve` process serving multiple directories or instances. Evidence from pinned source shows `serve` loads instances per request, workspace routing reads `x-opencode-directory`, `InstanceStore` caches by directory, and the spec says a single OpenCode instance can run sessions for multiple projects/worktrees. OpenCodeAvalonia's shared sidecar lease plus `x-opencode-directory` usage matches that model.
- The packaged/runtime constants still point at upstream commit `1db1083e6...`. The local submodule/head contains the `a8db3d107...` defensive loader change, but the installed package does not. Parent runtime constants/docs alignment remains a follow-up.
- Latest public upstream `anomalyco/opencode` `dev` at `a9c810cbbc8b3f27b37f9bf0b8963d29edd976e3` still uses `gray-matter@4.0.3`, still calls `matter(content)` / sanitized fallback without disabling the cache, and skill loaders still silently skip invalid or nonconforming frontmatter. Latest public upstream therefore does not appear to fix the cache-poisoning/lifecycle bug.
- OpenCode Desktop architecture appears Desktop-like to OpenCodeAvalonia's intended route: one local server/sidecar per Desktop app process, not per workspace; the SDK sets `x-opencode-directory`; and Desktop can manage multiple projects/workspaces through the same process. Desktop is therefore expected to be susceptible under comparable inputs. If not observed, likely causes are different skill files, config roots, version, or usage rather than Desktop isolating per workspace.
- Public issue/PR search found related reports and attempted fixes: `anomalyco/opencode#25315` for unquoted colon / `gray-matter`, `#25316` as a fix attempt closed unmerged, `#28085` for test-only colon behavior, `#30674` / `#30692` for multiline skill descriptions, `#30417` for built-in skill not loadable, `#17506` for Desktop skill not found, `#19050` for stale skill cache until restart, `#24082` for Windows serve/web skill discovery, and `#28647` for plugin skills discovery order. No exact public report was found for "second workspace in same sidecar drops exactly two skills"; rate limits limited exhaustive search.
- Ownership conclusion: this is an upstream/custom-fork parser/skill bug exposed by OpenCodeAvalonia's supported usage. OpenCodeAvalonia may make the bug more visible by injecting unquoted-colon skills and sharing one sidecar across panes, but that sharing model is upstream-supported and Desktop-like.

## Preferred Proper Fix Direction

Avoid a config-only workaround unless a temporary operator unblock is explicitly requested. The durable fix should make the same config work in all routes/environments.

The earlier `a8db3d107` change is related but should be treated as a defense-in-depth or partial fix, not the final root-layer fix. It retries sanitized parsing from the skill loader when frontmatter parses into a nonconforming shape, so it likely prevents the visible `avalonia` / `ui-precedent` disappearance. However, the accepted root cause is lower-level: the shared markdown parser lets `gray-matter` cache an invalid intermediate result after a thrown raw parse. A proper fix should prevent or neutralize that cache poisoning centrally so every frontmatter consumer behaves consistently, not only skill discovery.

Potential central fix strategies discussed so far:

1. Disable `gray-matter`'s internal cache for OpenCode config/markdown parsing by passing an options object, for example `matter(content, {})` and `matter(sanitize(content), {})`.
   - Pros: simplest and most deterministic; avoids relying on `gray-matter.cache` internals; fixes all consumers of the wrapper; OpenCode already has higher-level config/instance caches.
   - Cons: parses again for repeated same-content calls instead of reusing `gray-matter`'s content cache; probably acceptable because these markdown/config/skill files are small.
2. Delete the poisoned raw-content cache entry when the raw parse throws, before returning the sanitized parse.
   - Pros: preserves `gray-matter` cache behavior for successful raw parses; avoids returning the bad `{}` cache entry on later parses.
   - Cons: relies on `gray-matter.cache` implementation details; future raw parses of the same invalid content will throw and sanitize again unless OpenCode adds its own safe cache.
3. Store the sanitized parse result under the original raw-content cache key.
   - Pros: future parses of the original raw content could reuse the sanitized result.
   - Cons: more fragile. The cached object's `orig`, `matter`, `content`, and object identity may correspond to sanitized input rather than the actual raw file. This could be wrong if any consumer expects raw fields to match the original file, or if mutable cached parse objects are shared between callers.
4. Add an OpenCode-owned cache above `gray-matter` that caches only final successful raw-or-sanitized parse results keyed by original content.
   - Pros: semantically correct if parse-result caching is needed.
   - Cons: more code and complexity; requires decisions about cloning/mutability and cache lifetime.

Current recommendation before implementation: audit consumers of the markdown parse result (`data`, `content`, `orig`, `matter`, and object identity/mutability assumptions) before choosing between cache disable, poisoned-entry deletion, or an OpenCode-owned safe cache. Do not store sanitized parse objects under raw `gray-matter.cache` keys unless that audit proves no consumer relies on raw `orig` / `matter` fidelity or unique object identity.

Recommended next steps:

1. Audit all consumers of `ConfigMarkdownCore.parse(...)` / `ConfigMarkdown.parse(...)` return objects for use of `orig`, `matter`, `content`, object mutation, or object identity.
2. Replace or supersede the skill-loader-specific `a8db3d107` defense with a central parser/sanitizer fix once the consumer audit selects the safest cache strategy. If keeping the skill-loader guard, document it as defense in depth only.
3. Add a same-process double-parse regression for unquoted-colon frontmatter that proves first parse succeeds after sanitized retry and second same-content parse also returns valid frontmatter instead of cached `data: {}`.
4. Keep the parser/sanitizer behavior centralized in upstream OpenCode. Do not add SampleHost or OpenCodeAvalonia runtime/control workarounds.
5. Rebuild the Windows sidecar/package and run live SampleHost validation after the central parser-cache fix is available.

## Implementation Update - Central Parser Fix Lane

Current uncommitted upstream submodule changes implement the user-approved central parser strategy: `ConfigMarkdownCore.parse(...)` still tries raw `matter(content)` first; on throw it deletes the normalized original-content `gray-matter` cache key, parses sanitized content with an options object so the poisoned raw cache cannot be returned, and only after sanitized parse succeeds stores that successful result under the normalized original-content key for later same-process callers. The prior skill-loader workaround from `a8db3d107` was removed (`parseSanitized(...)` and the invalid-shape sanitized retry), so skill loading now depends on the central parser fix rather than a skill-specific rescue path.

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
- [done] Verified the actual source-level root cause: `gray-matter@4.0.3` caches the original invalid content before the thrown parse, then returns cached invalid/empty data without reparsing on later same-process registry rebuilds.
- [done] Connected direct fresh probe versus SampleHost behavior to process lifetime: fresh probes can observe only the rescued first parse, while long-lived SampleHost `serve` instance rebuilds exercise the poisoned cache on the later parse.
- [done] Recorded the latest Windows bad WAL timeline for `session-id-0358`: tool call at `2026-06-12T01:53:53.339Z`, error at `01:53:53.341Z`, available skills `customize-opencode, max-confidence, worktree-flow`.
- [done] Explained why the matching latest data-log file is absent: SampleHost native serve uses `--print-logs`, upstream print mode writes logs to stderr, and OpenCodeAvalonia's successful-launch startup buffer is non-durable.
- [done] Rejected config-root-loss as the primary root cause using process/static `Global.Path.config`, post-recycle sidecar-state config/MCP references, and absence of a smaller exactly matching skill set.
- [done] Qualified Windows-only explanations by recording historical cross-platform recycle failures and current WSL no-recycle success.
- [done] Verified pinned/custom OpenCode's one-long-lived-`serve` multi-directory model and recorded that OpenCodeAvalonia's shared sidecar lease plus `x-opencode-directory` matches upstream-supported usage.
- [done] Recorded that packaged/runtime constants still point at upstream `1db1083e6...` while the local submodule/head defense is `a8db3d107...`; package/runtime constants alignment remains separate follow-up.
- [done] Checked latest public upstream `anomalyco/opencode` `dev` at `a9c810cbbc8b3f27b37f9bf0b8963d29edd976e3` and found no apparent fix for `gray-matter@4.0.3` cache poisoning or silent invalid-skill skips.
- [done] Compared OpenCode Desktop architecture and recorded that its one-process-plus-`x-opencode-directory` model is expected to be susceptible under comparable inputs.
- [done] Searched public upstream issues/PRs for related skill/frontmatter/Desktop reports and found related but not exact reports, with rate limits preventing exhaustive search.
- [done] Recorded final ownership conclusion: upstream/custom-fork parser/skill bug exposed by OpenCodeAvalonia's supported and Desktop-like usage, not OpenCodeAvalonia sidecar misuse.
- [done] Recorded fix strategy tradeoffs: disable `gray-matter` cache, delete poisoned raw cache entries, avoid blindly storing sanitized parse output under raw keys until `orig`/`matter`/`content`/mutability consumers are audited, or introduce an OpenCode-owned safe cache if caching is required.
- [done] Implemented the central parser-layer cache repair in upstream `packages/core/src/config/markdown.ts` using the user-approved sanitized-result-under-original-key strategy.
- [done] Removed the prior skill-loader-layer workaround (`parseSanitized(...)` and invalid-shape sanitized retry) so the central parser fix is the primary fix.
- [done] Added a core same-process double-parse regression for unquoted-colon frontmatter and updated the skill-tool regression to warm the parser before skill registry load.

## Manual Blocker And Bypass Ledger

- Manual/UI validation remains operator-owned. Agents should not launch SampleHost UI unless explicitly authorized for that exact launch.
- Live SampleHost sidecar auth credentials were not extracted; direct HTTP queries against the exact live sidecar remain blocked unless credentials are provided through an approved route.
- Some newest DB state may exist only in the WAL during a live SampleHost run; use WAL-aware inspection or immutable DB reads carefully and do not assume checkpointed DB rows are complete.
- A Windows package lifecycle probe under `/tmp/opencode` using a WSL UNC isolated root failed before readiness with SQLite `database is locked`; an equivalent Windows-local temp root would require an explicit out-of-repo write exception.
- Upstream Bun tests are currently blocked in WSL because `bun` is not installed in this agent environment.
- The previous skill-loader workaround is committed locally in `upstream/opencode` on branch `ai/samplehost-skill-registry-fix` at `a8db3d107`; current central parser fix changes are intentionally uncommitted for review/validation lanes.
- Live rebuilt Windows sidecar/SampleHost validation is still not run; source-level root cause is verified, but artifact/runtime proof remains a manual/operator or later-lane blocker.
- The current product fix addresses parser cache poisoning centrally and adds same-process regressions; do not present the older `a8db3d107` loader guard alone as the complete fix.
- Future caveat: current audited callers use parsed `data`/`content`; if future consumers require raw `orig`/`matter` provenance or unique parse-object identity, revisit the sanitized-result-under-original-key strategy.
- No direct instrumentation was captured from the latest live PID's `gray-matter` cache; the accepted root-cause conclusion rests on source behavior, historical cross-platform logs, exact missing-skill correlation, latest WAL evidence, and falsified alternatives.
- Parent runtime constants/docs still need alignment from packaged upstream `1db1083e6...` to the eventual fixed custom OpenCode commit/package; this handoff only records ownership findings.
- Public issue search was rate-limited, so absence of an exact public report is not exhaustive proof.

## Validation Status For This Handoff

- Source/product validation: partially passed for source-level static checks; current upstream and parent `git diff --check` passed, conflict-marker scan found no matches, Bun test execution is blocked because `bun` is not installed in WSL, and rebuilt Windows sidecar/SampleHost validation is not run.
- Investigation evidence: passed for the process/session/WAL facts and source-level `gray-matter@4.0.3` cache-poisoning mechanism listed above.
- Previous docs-only handoff validation passed with `git diff --check` and a conflict-marker scan under `plans/`.
