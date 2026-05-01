# Temporary GitHub CI Disablement Plan

## Status
- Implemented; local task-branch commit is the durable handoff.

## Scope
- Stop GitHub Actions CI from running automatically on pushes and pull requests while CI is not needed.
- Preserve the workflow as a manual smoke path instead of deleting the build/test/pack commands.
- Keep release-readiness and current-state docs aligned with the temporary manual-only posture.

## Assumptions And Unknowns
- The user's failing GitHub build is the repository CI workflow in `.github/workflows/ci.yml`.
- Manual dispatch remains useful for future one-off checks, so this change disables automatic triggers rather than removing the workflow file.
- No product code, runtime behavior, or host-facing contract changes are in scope.

## Done Ledger
| Item | Status | Evidence | Blocker |
| --- | --- | --- | --- |
| Disable automatic GitHub CI triggers | Complete | `.github/workflows/ci.yml` uses only `workflow_dispatch` | None |
| Preserve optional manual CI command path | Complete | Existing restore/build/test/pack job remains unchanged under manual dispatch | None |
| Update durable docs | Complete | `docs/architecture/current-state.md`, `docs/reference/release-readiness.md`, and `plans/README.md` updated | None |
| Validate docs/workflow edit | Complete | `git diff --check` passed with line-ending warnings only; final diff inspected | None |
| Commit task branch locally | Complete | Final response reports the task-branch commit hash | None |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation
- Passed: `git diff --check` with line-ending warnings only.
- Passed: final diff review.
- Product build/tests are not required because this change only changes GitHub workflow triggers and documentation; running the disabled CI workload locally would not prove the trigger behavior.
