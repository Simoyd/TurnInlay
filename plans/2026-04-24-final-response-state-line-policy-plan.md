# Final Response State Line Policy Plan

Date: 2026-04-24

## Goal
Lock a repo policy requiring branch/worktree handoff responses to end with one single-sentence state line that tells the user the quality/state and where the work lives.

## Assumptions
- This is workflow policy, not a product-boundary or control-contract change.
- `AGENTS.md` remains the canonical agent policy file.
- Existing worktree and branch authority policy is the right decision surface to extend.

## Checklist
| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | coordinating agent | `AGENTS.md` | canonical final-line closeout rule | doc review | none | agents have explicit final-line requirement and examples |
| completed | coordinating agent | `docs/decisions/2026-04-23-worktree-branch-authority.md` | durable decision update | doc review | none | decision includes final state line rule |
| completed | coordinating agent | `docs/playbooks/agent-dispatch-prompt-standard.md` | dispatch prompt standard update | doc review | none | routed agents are told to preserve the final-line rule |
| completed | coordinating agent | `docs/architecture/current-state.md` | current repo truth update | doc review | none | live truth names the final-line requirement |
| completed | coordinating agent | docs-only validation | whitespace/status validation | `git diff --check` passed with line-ending normalization warnings only; git status reviewed before commit | none | docs diff has no whitespace errors and is committed |

## Result
The repo now requires final branch/worktree closeout output to end with one sentence that states whether the work is clean, nuanced, blocked, committed locally, pushed to `origin/dev`, or otherwise waiting, plus where that state lives.
