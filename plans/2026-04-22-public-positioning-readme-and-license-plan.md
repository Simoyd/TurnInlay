# 2026-04-22 Public Positioning, README, And License Plan

## Status
Completed

## Why This Plan Exists
The repo's public-facing README is materially stale and no longer reflects current implementation truth.

The user also clarified a positioning change for open-source presentation:

- the repo should be presented as a control-first ADE framework foundation
- it should remain clear that this repo is not trying to ship one final canonical ADE product
- the project should strongly sell ownership, customization, and escape from vendor-controlled ADE lock-in
- the README should surface fast maintainer triage expectations near the top
- the repo should add a root MIT license

Because this changes public framing and durable boundary language, the README and authority docs need to move together in one pass.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/decisions/2026-04-22-repo-bootstrap-and-control-first-boundary.md`
- `docs/decisions/2026-04-22-component-first-host-owned-ade-philosophy.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `README.md`
- user clarification in chat on 2026-04-22

## User Clarification To Capture Durably
- Position the repo as both control-first and framework-first: a control-first ADE framework foundation.
- Do not position it as a finished ADE product.
- Emphasize that it provides the common obvious fundamentals teams should not have to rebuild.
- Sell the long-term sample-to-enterprise customization story, while staying honest about what is not landed yet.
- Keep the lock-in and cost messaging professional and firm.
- Refine the public wording so it feels more like framework, workflow, toolchain, and platform infrastructure language, and less like a pitch for building one custom IDE-style app.

## Assumptions And Unknowns
- The durable product boundary should still reject shipping one final supported ADE shell from this repo.
- The new framing should expand from "component-first" toward "control-first ADE framework foundation" without making false claims about finished sample assets.
- The README can describe prompt/agent-assisted enterprise customization as an intended path, but must label the sample/reference path accurately because `samples/` is not yet landed.
- No code or runtime contracts need to change for this work.
- This refinement can likely stay README-only if it remains within the already accepted framework-foundation decision and does not change product-boundary truth.

## Work Board
- [x] status: completed | owner: root | file scope: `README.md` | deliverable: replace stale README with an open-source front-door that matches current implementation truth and new public positioning | verification: manual read-through against current docs and repo state | blocker: none | done-when: README accurately sells the repo as a control-first ADE framework foundation without claiming a finished ADE product
- [x] status: completed | owner: root | file scope: `LICENSE` | deliverable: add repo-root MIT license | verification: file present at repo root with standard MIT text | blocker: none | done-when: repo can honestly present itself as MIT licensed
- [x] status: completed | owner: root | file scope: `AGENTS.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/architecture/repo-map.md`, relevant decision docs | deliverable: reconcile durable repo philosophy and product-boundary language with the new control-first ADE framework foundation positioning | verification: manual cross-read for consistency | blocker: must preserve the non-goal of shipping one final canonical ADE shell | done-when: README and authority docs no longer disagree on what the repo is
- [x] status: completed | owner: Agent 1 | file scope: `README.md`, public posture | deliverable: analyze a toolchain/platform framing that deemphasizes IDE-like ADE wording while preserving truth | verification: bounded research report | blocker: none | done-when: wording guidance is concrete enough to rewrite the opening sections
- [x] status: completed | owner: Agent 2 | file scope: `README.md`, market language | deliverable: analyze workflow/build-tool/framework language and anti-lock-in messaging for this repo | verification: bounded research report | blocker: none | done-when: safer higher-signal terminology is explicit
- [x] status: completed | owner: Agent 3 | file scope: `README.md`, structure/copy | deliverable: propose a README section/order and opening copy that reads as platform/toolchain infrastructure rather than a single-app pitch | verification: bounded research report | blocker: none | done-when: a revised README shape is explicit
- [x] status: completed | owner: root | file scope: `README.md` | deliverable: refine README with the toolchain/workflow/platform angle while staying aligned with current repo truth | verification: manual read-through against current docs and plan | blocker: must not overclaim the unlanded sample path | done-when: README reads as framework/toolchain infrastructure rather than mainly a custom ADE app pitch
- [x] status: completed | owner: root | file scope: final response | deliverable: summarize the refinement, changed README language, and any residual wording caveats | verification: final response references actual edits and limits honestly | blocker: none | done-when: user can review the sharper front-door framing

## Done When
- the repo has a current front-facing README suitable for open-source evaluation
- the repo can honestly be described as MIT licensed
- durable docs describe the project as a control-first ADE framework foundation rather than only as a reusable component
- the docs still make clear that this repo does not ship one final canonical ADE product or supported ADE shell
- the sample/reference vision is sold strongly but honestly as planned where not yet landed
