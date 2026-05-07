# Provider Boundary And SampleHost Evidence Plan

Date: 2026-05-07

## Scope

- Record the user-accepted manual SampleHost screenshot evidence without turning it into broad provider/account parity or RC validation proof.
- Clarify the provider/account/credential boundary after the user identified that credential handling should stay hands-off and OpenCode/provider-owned.
- Keep the change documentation-only. Do not add provider auth UI, credential APIs, sidecar behavior, runtime code, or sample behavior in this work unit.

## Read-Only Investigation Evidence

| Lane | Task id | Type | Scope | Result used |
| --- | --- | --- | --- | --- |
| SampleHost proof classifier | `session-id-1120` | Read-only investigate | Classify what the user's two-workspace SampleHost screenshots close and do not close. | The screenshots close scoped SampleHost tab-level workspace/manual live-pane smoke only; they do not close provider/account parity, broad runtime isolation internals, or WU11. |
| Provider/auth boundary | `session-id-1118` | Read-only investigate | Compare current OpenCodeAvalonia behavior, upstream OpenCode CLI/server ownership, and Desktop shell additions. | OpenCodeAvalonia already delegates LLM execution to OpenCode sidecar/provider state; credential handling should remain OpenCode/provider-owned. WU9 should be audit/status/pass-through boundary work, not a requirement to build provider auth UI. |

## Manual Evidence Accepted

The user explicitly asked to lock in the real evidence from submitted screenshots and clarified that the screenshots are true. Scoped accepted evidence:

- On the user's Windows/current machine, `samples/OpenCodeAvalonia.ZellijSampleHost` ran two host-owned sample tabs with different top-level Workspace values.
- `Workspace A` used `C:\Users\operator\source\repos\chat`; its visible pane displayed that effective path, started through the real built-in `ServerEndpoint == null` control/runtime path, and produced assistant responses including the retained name `bob`.
- `Workspace B` used `C:\Users\operator\source\repos\chat2`; its visible pane displayed that effective path, started through the real built-in `ServerEndpoint == null` control/runtime path, and produced assistant responses including the retained name `ted`.
- This confirms scoped SampleHost tab-level workspace selection, effective workspace display, explicit pane Start, basic live response production, and distinct observed conversation state for that manual smoke.

Explicitly not covered by this evidence:

- provider login/logout, OAuth, account/org switching, provider configuration, credential handling, or provider/account parity;
- one-process shared sidecar proof, `/global/event` fanout internals, request/event/session/directory isolation internals, tool/shell/file leakage proof, snapshot/recovery, composer/fork parity, WU11 validation, release packaging, CI, or multi-RID claims.

## Provider Boundary Clarification

- Current OpenCodeAvalonia provider capability is provider/model status and run-target selection over OpenCode-owned runtime facts, primarily `GET /provider` bootstrap rows normalized into `AvailableModels`, `CurrentModel`, provider display names, variants, reasoning support, context-window metadata, `PreferredModel`, `SetModelAsync`, and `SetVariantAsync`.
- OpenCodeAvalonia does not need provider credentials in .NET to submit prompts when the selected sidecar is already configured through OpenCode/provider mechanisms.
- Credential handling, provider policy, auth policy, provider settings, account/org policy, token refresh, and secret storage remain OpenCode/provider/host-owned. OpenCodeAvalonia must not become a credential store or auth-policy layer.
- OpenCode Desktop may present shell UI over upstream-owned auth/config routes; that UI is a desktop shell convenience, not proof that `OpenCodeControl` must own provider auth UX.
- WU9 remains useful as a provider/account/config audit and non-secret status/pass-through boundary check. It should add only minimal normalized status/pass-through plumbing if current runtime facts are insufficient, and only where OpenCode runtime owns the behavior.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | Script created `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-provider-boundary-samplehost-evidence` on `ai/provider-boundary-samplehost-evidence` from `origin/dev`. |
| Investigate provider/auth boundary | Complete | Read-only lane `session-id-1118`. |
| Record manual SampleHost screenshot evidence | Complete | This plan records scoped accepted evidence and explicit exclusions. |
| Clarify provider/account boundary docs | Complete | Updated current-state, product-boundary, control-contract, desktop parity seams/decision, shared topology decision wording, RC plans/index, and AGENTS routing to treat WU9 as provider/account boundary audit/status-pass-through work with OpenCode/provider-owned credentials. |
| Validate docs-only change | Complete | `git diff --check` returned only normal LF-to-CRLF warnings; anchored conflict-marker search over Markdown returned no matches; `git status --short`/`git diff --stat` reviewed. |
| Commit task branch | Pending | Commit through `scripts/agent-commit-task.ps1`. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| SampleHost screenshot manual QA | Scoped SampleHost live two-workspace smoke evidence | User confirmation that the screenshots and observed behavior are true | Agent cannot independently inspect the user's manual UI state or provider session memory from screenshots alone | Record only the narrowed accepted claim and exclusions; do not use it for provider/account or WU11 proof | Accepted in chat on 2026-05-07 | Clear for scoped SampleHost evidence | Keep exclusions attached to the evidence. |
| Provider/account credential-boundary decision | Avoid overbuilding provider auth UI or credential APIs | Product decision on whether credential handling should be hands-off/OpenCode-owned | Agent can inspect code/docs but cannot decide product risk appetite without user direction | Clarify WU9 as audit/status/pass-through only; no credential storage/UI implementation in this work unit | User requested hands-off boundary clarification on 2026-05-07 | Clear for docs-only clarification | Defer any optional auth pass-through UI/API until separately promoted. |

## Validation Plan

- Run `git diff --check` for docs formatting issues.
- Run an anchored conflict-marker search over edited docs/plans.
- Review `git diff --stat` and `git status --short` before commit.

## Validation Evidence

- `git diff --check` completed with normal LF-to-CRLF warnings only.
- Anchored conflict-marker search `^(<<<<<<<|=======|>>>>>>>)` over Markdown returned no matches.
- `git status --short` and `git diff --stat` reviewed: docs/plans/AGENTS updates only, plus new `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`.
