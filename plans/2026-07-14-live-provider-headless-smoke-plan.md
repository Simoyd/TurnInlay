# Live Provider Headless Smoke Plan

Date: 2026-07-14

Status: Complete

## Goal

Add a manual, opt-in, non-product headless utility that exercises the repo-selected custom sidecar, exact propagated OpenCode configuration/authentication, exact primary `build` agent, exact `openai/gpt-5.6-luna` model with `low` variant, and a real rendered `OpenCodeControl` against `/home/operator/source/repos/chat`.

The first authorized scenario submits `Output pong` up to five parent attempts and succeeds only when the real provider response, selected run target, rendered control, and local artifacts all pass fail-closed checks.

## Scope And Boundaries

- Add `tools/OpenCodeAvalonia.LiveSmoke` and include it in `OpenCodeAvalonia.sln`.
- Keep execution manual and opt-in. Normal solution builds/tests must not submit prompts or require provider credentials.
- Reuse the selected current-RID custom sidecar path. Do not accept official, ambient `PATH`, fake-server, or source-only substitutes.
- Read propagated source-dev config/auth from the operator-selected profile, but never print auth content or mutate the external source profile.
- Copy config/auth into a unique ignored run-local metadata environment beneath `artifacts/live-smoke/`; set auth mode to owner read/write on Unix.
- Verify `build` is primary-selectable and `openai/gpt-5.6-luna` exposes `low` in the live catalog before any prompt submission.
- Send the exact agent/model/variant in each parent submission. Do not fall back to catalog defaults.
- Allow natural child-task behavior without special detection, blocking, or separate counting. The current prompt itself remains parent-only in intent.
- Write screenshot and bounded JSON evidence only under ignored local artifacts. Do not add goldens, scorecards, response-ranking logic, CI gates, or model-judged tests.
- Keep the rejected Task secondary-line repair paused and unchanged.

## Acceptance

- The utility parses bounded CLI options and rejects attempt counts outside `1..5`.
- Missing workspace, profile config, auth, exact agent, exact model, exact `low` variant, selected sidecar, or terminal assistant response fails clearly with no fallback.
- Runtime initialization and submission use a metadata-owned run-local `sidecar-state` copied from the supplied source-dev config/auth.
- A real `OpenCodeControl` is attached to a headless `Window`, receives the live session, reaches positive layout bounds, and produces a PNG rendered frame.
- Success evidence identifies exact `build`, `openai/gpt-5.6-luna`, `low`, parent submission count, terminal state, response text, screenshot path, and positive control bounds without exposing auth/config contents.
- Deterministic parsing/profile/evidence tests do not contact an LLM or provider.
- Focused build/tests, canonical fast suite, and matching selected-sidecar/runtime validation are reported honestly.
- The authorized real-provider Pong run uses no more than five parent submissions.

## Flat Done Ledger

- [x] Read repository/worktree/runtime/UI validation authority.
- [x] Verify assigned worktree, branch, and clean starting state.
- [x] Verify source-dev config and auth already match their propagated WSL sources without reading auth content.
- [x] Implement the opt-in Live Smoke tool and deterministic seams.
- [x] Add deterministic tests and solution registration.
- [x] Update repo map, current-state truth, playbook, and plan routing.
- [x] Run focused build/tests and canonical fast validation.
- [x] Provision/verify the repo-selected current-RID custom sidecar through the supported helper route.
- [x] Run the authorized real-provider Pong smoke with no more than five parent submissions.
- [x] Inspect generated screenshot and evidence for expected rendered content/bounds and sensitive-data containment.
- [x] Complete diff/secret/conflict/status review and create the task-branch commit.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Real provider authorization | Real GPT 5.6 Luna/low response | Existing propagated provider auth and permission to submit up to five parent prompts, followed by explicit authorization for up to five additional final-confirmation prompts | Provider access is operator-owned external state | None; fail closed if unavailable | Explicitly authorized in the current task and final-confirmation follow-up | Resolved | The original five were consumed during implementation proof; the committed final runner passed on the first additional submission, so the remaining four were not used |
| External source-dev profile | Exact config/auth inputs | Read-only access to propagated config/auth | Repo workflow forbids mutating files outside the assigned task worktree | Copy content into ignored run-local profile; do not mutate source | Explicit copy permission granted | Resolved | Source/target equality was verified without printing auth; each run used a private ignored copy |

## Validation Record

- **Passed:** source-dev config Git heads equal; source and target config repositories clean; source/target auth content equal by silent comparison; both auth files mode `600`.
- **Passed:** `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=false -m:1` with 0 warnings/errors.
- **Passed:** `dotnet test tests/OpenCodeAvalonia.LiveSmoke.Tests/OpenCodeAvalonia.LiveSmoke.Tests.csproj --no-restore -m:1` with 10/10.
- **Passed after exact rerun:** the first canonical fast-suite run had one unrelated three-second timeout in `SubmittedPromptPartialRefreshPreservesNonLexicalPartIdsForLaterSseUpdates`; its exact rerun passed 1/1. The final canonical `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` then passed 2,214 tests with four Windows-only skips and no failures.
- **Passed:** `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` provisioned/verified the selected `linux-x64` app-local sidecar and passed 54/54 matching tests.
- **Passed with bounded artifact reconciliation:** five parent prompts total were submitted across the original authorized live iterations. Every completed provider response was `pong` with exact `build`, `openai/gpt-5.6-luna`, and `low` metadata. The first command-level timeout occurred before submission (`message_count=0`) and did not consume budget. The final two original-budget attempts each reached Runtime `Ready`, exact metadata, Pong text, 900x700 positive control/pixel bounds, and terminal screenshots with visible prompt, `pong`, exact footer/pickers, no startup overlay, and no `Responding` status. The runner reported a false negative because the initial terminal predicate treated the control's always-present idle `Stop` label as active-run state; final source removes only that false condition, and deterministic coverage proves `Stop` is accepted while `Responding` is rejected. No sixth provider prompt was submitted under the original cap.
- **Passed final committed-source confirmation:** after the user explicitly authorized up to five additional parent submissions, `dotnet run --project tools/OpenCodeAvalonia.LiveSmoke/OpenCodeAvalonia.LiveSmoke.csproj -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=true -- --workspace /home/operator/source/repos/chat --prompt "Output pong" --agent build --model openai/gpt-5.6-luna --variant low --attempts 5 --timeout-seconds 180` passed on attempt 1. Evidence records Runtime `Ready`, exact response metadata, `pong`, visible terminal rendering, 900x700 positive bounds/pixels, 46 copied config files, and copied/verified auth. The inspected screenshot has no startup overlay or `Responding` status; the always-present idle `Stop` label is correctly accepted. Only one of the five additional submissions was used, and no Live Smoke sidecar process remained.
- **Passed:** subjective local screenshot inspection confirmed clean dark-theme control rendering, visible user prompt and `pong`, exact `build`/OpenAI GPT-5.6 Luna/low labels, no startup overlay, and no active `Responding` row.
- **Not applicable:** Windows GUI smoke; this utility is intentionally Avalonia.Headless and no Windows app was launched.

### Ignored Live Evidence Anchor

The artifacts are sensitive, ignored, local-only manual evidence and must not be staged or published. Their committed digest record below anchors the inspected bytes; retention of the ignored files remains operator-owned.

| Path | SHA-256 | Size | Mode | Provenance / intended status |
| --- | --- | ---: | ---: | --- |
| `artifacts/live-smoke/20260714-173625017-8f877a39/evidence.json` | `b242c1b78a5001ea1819fa5c740d72ea1592ac34f7ef3753eddc614320bd7ede` | 1,448 | 600 | Final two exact-target live attempts; ignored/local, do not publish |
| `artifacts/live-smoke/20260714-173625017-8f877a39/attempt-1.png` | `f63eccfc48be9769932e4fefe4fe1d626844c7a67c0a9ca97cd0a534eb883384` | 21,797 | 600 | First final terminal rendered frame; ignored/local, do not publish |
| `artifacts/live-smoke/20260714-173625017-8f877a39/attempt-2.png` | `160f9ba6b36a7d0097a2e2ce9e3a6cd031a5bb4a8dfbe0692ea02b43ff93ed0b` | 21,793 | 600 | Second final terminal rendered frame; ignored/local, do not publish |
| `artifacts/live-smoke/20260714-175236174-98dc03b9/evidence.json` | `37a7d0bc6389237160543909d8d88be53bb806157a5d5f5570c29cbde6c8c5ff` | 796 | 600 | Successful final committed-source confirmation; ignored/local, do not publish |
| `artifacts/live-smoke/20260714-175236174-98dc03b9/attempt-1.png` | `f63eccfc48be9769932e4fefe4fe1d626844c7a67c0a9ca97cd0a534eb883384` | 21,797 | 600 | Successful final committed-source terminal frame; ignored/local, do not publish |

## Completion Notes

- Product runtime/control code and the paused Task secondary-line candidate were not modified.
- Normal builds/tests do not provision the Live Smoke sidecar or contact a provider; the explicit MSBuild property remains required for the one-command manual ensure route.
- The original five-submission provider budget was exhausted during implementation. The user then authorized up to five additional final-confirmation submissions; the committed runner passed on the first, leaving four unused.
- Implementation, tests, docs, and the digest anchor were committed as `f951565` (`feat: add live provider headless smoke`).
- Final committed-source provider confirmation and its evidence anchor were committed as `356fedb` (`docs: record committed live smoke proof`).

## Final Committed-Run Confirmation

- 2026-07-14: The user explicitly authorized up to five additional parent submissions because the final acceptance-predicate source had not itself received a provider-backed rerun after the original five-submission ceiling was exhausted.
- [x] Run the committed final utility with an additional ceiling of five parent submissions.
- [x] Inspect the resulting evidence and screenshot against the final terminal-frame predicate.
- [x] Record exact validation and create the updated task-branch handoff commit.
