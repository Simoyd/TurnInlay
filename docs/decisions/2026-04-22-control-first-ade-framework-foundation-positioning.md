# 2026-04-22 Control-First ADE Framework Foundation Positioning

## Status
Accepted

## Context
The repo had already landed real product assemblies, tests, runtime packaging, and a working black-box control path, but the public-facing README and some durable wording still described the project too narrowly as only a reusable control.

The user clarified the intended public posture:

- this repo should be marketed as a control-first ADE framework foundation
- it should remain explicit that this repo is not trying to ship one final canonical ADE product
- the supported value includes the reusable control, reusable runtime/contracts, and a reference starter path
- the README should speak directly to ownership, vendor lock-in, recurring cost, roadmap dependence, and later exit cost in a professional way
- the sample/reference story should be sold strongly as the downstream starter path, while staying honest about what is and is not landed yet

## Decision
1. The supported public posture for this repo is now: a control-first ADE framework foundation anchored by the reusable Avalonia control.
2. The repo still does not ship one final canonical ADE product or one required ADE shell shape.
3. The supported framework foundation includes `OpenCodeAvalonia.Controls`, `OpenCodeAvalonia.Runtime`, `OpenCodeAvalonia.Core`, and a planned reference starter path under `samples/`.
4. The reusable control remains the anchor artifact and the primary reusable operator surface inside that foundation.
5. Common ADE fundamentals such as runtime startup/connect, streaming session state, approvals/questions, tool visibility, persistence/resume, and host hookup seams are framework concerns for this repo when they are broadly reusable.
6. Shell composition, workflow doctrine, identity, approvals policy, storage policy, branding, and surrounding editor/browser/viewer surfaces remain host-owned concerns.
7. The sample/reference path may be presented publicly as the intended downstream starter path for enterprise customization, including prompt/agent-assisted customization later, but it must remain replaceable and must not silently become the public product contract.
8. README-level messaging may argue professionally for owning the ADE surface instead of locking into a vendor-controlled ADE, including discussion of recurring cost, roadmap dependence, and migration/exit cost, as long as the wording stays buyer-oriented and non-defamatory.
9. Public-facing repo docs should keep maintainer responsiveness visible near the top, but should frame it as fast triage and transparent maintenance rather than a hard support SLA.

## Consequences
- The repo should consistently describe itself as a control-first ADE framework foundation rather than only as a reusable component.
- The docs must still reject pressure to turn the repo into one opinionated finished ADE shell.
- The README can sell the starter path and future enterprise customization story, but it must label unlanded sample/reference assets honestly.
- Decision records that locked the original control-first boundary remain historically useful, but the wording in active authority docs should reflect this newer positioning.
