# 2026-04-23 Cold-Start Market Discovery And README Optimization Plan

## Status
Completed

## Why This Plan Exists
The user wants the repo's front-door positioning optimized based on how an unknowing AI would search for solutions in this category.

The requested method is not only normal repo-aware positioning work. It is a cold-start discovery exercise:

- dispatch six xhigh research lanes
- prompt them as if they do not already know this repo
- observe what they search for, how they search, and what criteria they use
- synthesize those heuristics into stronger README language and discoverability
- if the research highlights important themes that are not yet part of the product, capture them as feature considerations in durable docs rather than overclaiming them in the README

## Authority Inputs
- `AGENTS.md`
- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md`
- `plans/2026-04-22-public-positioning-readme-and-license-plan.md`

## User Intent To Capture Durably
- Learn how a cold-start AI researcher searches for products/frameworks that help teams build custom AI-enabled developer tooling, workflow infrastructure, ADE foundations, or in-app AI integration.
- Use that understanding to improve README positioning and language so the product feels highly attractive and valuable.
- Preserve truth: if the research points to important but unlanded capabilities, record them as feature considerations rather than marketing them as already implemented.

## Assumptions And Unknowns
- README optimization should remain truthful even if the user wants the product to appear extremely lucrative.
- The cold-start agents should not be primed with the repo's existing positioning; they should investigate the market/problem space from first principles and only later compare fit.
- The resulting README should improve discoverability and alignment with likely search intent from both humans and AI assistants.
- New feature-consideration docs may be warranted if recurring unmet expectations appear in the research.

## Six Research Lanes
- Agent 1: cold-start search behavior for building a custom ADE/framework
- Agent 2: cold-start search behavior for embedding AI into an existing app/product
- Agent 3: cold-start search behavior for developer-toolchain/platform framing
- Agent 4: evaluation criteria for enterprise/internal platform teams choosing a foundation
- Agent 5: README/discoverability language that matches those search intents
- Agent 6: synthesis lane focused on gaps between expected criteria and current product truth

## Work Board
- [x] status: completed | owner: Agent 1 | file scope: external landscape only | deliverable: report how a cold-start AI searches for ways to build a custom ADE/framework and what criteria it prioritizes | verification: bounded research report with search heuristics and source patterns | blocker: none | done-when: search behavior and decision criteria are explicit
- [x] status: completed | owner: Agent 2 | file scope: external landscape only | deliverable: report how a cold-start AI searches for ways to bring AI into an existing app/product and what integration patterns it looks for | verification: bounded research report with search heuristics and source patterns | blocker: none | done-when: app-integration discovery criteria are explicit
- [x] status: completed | owner: Agent 3 | file scope: external landscape only | deliverable: report how a cold-start AI frames framework vs workflow vs toolchain vs platform in this category | verification: bounded research report with terminology and ranking logic | blocker: none | done-when: the best lead/supporting terminology is explicit
- [x] status: completed | owner: Agent 4 | file scope: external landscape only | deliverable: report what enterprise/platform evaluators care about most when choosing a foundation in this space | verification: bounded research report with prioritization | blocker: none | done-when: buyer criteria are explicit
- [x] status: completed | owner: Agent 5 | file scope: `README.md` plus external landscape | deliverable: map cold-start search intent to README wording, headings, and discoverability phrases | verification: bounded research report with concrete copy ideas | blocker: none | done-when: README optimization signals are explicit
- [x] status: completed | owner: Agent 6 | file scope: repo docs plus synthesized research | deliverable: identify recurring expected capabilities that are not yet in product truth and should be captured as feature considerations instead of README claims | verification: bounded synthesis report | blocker: must avoid inflating current product claims | done-when: feature-consideration candidates are explicit
- [x] status: completed | owner: root | file scope: `README.md`, relevant docs under `docs/` | deliverable: synthesize findings into a stronger README and add durable feature-consideration documentation if warranted | verification: manual cross-read against repo truth and research synthesis | blocker: must preserve the actual product boundary | done-when: README is improved and important non-product expectations are captured honestly

## Done When
- six cold-start research lanes are completed
- the resulting synthesis explains how an unknowing AI searched and what it optimized for
- `README.md` better matches likely discovery language and evaluation criteria
- important unlanded expectations are captured under `docs/` as feature considerations instead of overstated marketing claims
