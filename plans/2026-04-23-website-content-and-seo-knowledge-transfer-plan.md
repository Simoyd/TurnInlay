# 2026-04-23 Website Content And SEO Knowledge Transfer Plan

## Status
Completed

## Why This Plan Exists
The user wants a durable, repo-recorded website content and marketing handoff that captures the public positioning work completed so far and turns it into a structured website brief.

This is not a visual design task.

The deliverable should help a future frontend-focused model or developer build a strong public website without losing the philosophy, marketing language, SEO/search-intent understanding, or AI-readable content strategy already developed in this conversation.

## Authority Inputs
- `AGENTS.md`
- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/decisions/2026-04-22-control-first-ade-framework-foundation-positioning.md`
- `docs/architecture/cold-start-discovery-feature-considerations.md`
- `plans/2026-04-22-public-positioning-readme-and-license-plan.md`
- `plans/2026-04-23-cold-start-market-discovery-and-readme-optimization-plan.md`

## User Intent To Capture Durably
- Use six xhigh subagents to build a structured website content/SEO/marketing plan.
- Treat this as knowledge transfer for a future frontend implementation, not as actual site design.
- Do not lock in visuals, style, or exact layout structure.
- Make the website good for both human users and AI systems/searchers to discover, parse, and understand.
- Preserve the strongest README/research insights so they are not lost when context ends.
- If research highlights important but unlanded capabilities, record them in durable docs as feature considerations rather than as false website claims.

## Assumptions And Unknowns
- The website should stay aligned with the current product boundary: control-first framework foundation, not one finished canonical ADE shell.
- The website may use stronger, broader discovery language than the README, but must stay truthful.
- The final output should likely live in durable docs under `docs/` rather than only in a dated plan.
- The future frontend implementer may be another model and may not have this conversation context, so the handoff needs to be self-contained.

## Six Research Lanes
- Agent 1: audience/ICP and messaging hierarchy
- Agent 2: search intent, SEO query clusters, and discoverability language
- Agent 3: AI-readable website content strategy and semantic content requirements
- Agent 4: trust/proof/enterprise evaluation signals for the website
- Agent 5: page-level content architecture and required information blocks
- Agent 6: synthesis lane for website brief gaps vs current product truth and feature-consideration capture

## Work Board
- [x] status: completed | owner: Agent 1 | file scope: repo docs plus external reasoning | deliverable: identify target audiences, pains, motivations, objections, and messaging hierarchy for the site | verification: bounded research report | blocker: none | done-when: ICP/messaging guidance is explicit
- [x] status: completed | owner: Agent 2 | file scope: repo docs plus external reasoning | deliverable: identify search intent clusters, SEO phrasing, high-signal keywords, and discoverability strategy | verification: bounded research report | blocker: none | done-when: search/SEO guidance is explicit
- [x] status: completed | owner: Agent 3 | file scope: repo docs plus external reasoning | deliverable: identify how the website should be written so AI systems can parse and reason about it well | verification: bounded research report | blocker: none | done-when: AI-readable content guidance is explicit
- [x] status: completed | owner: Agent 4 | file scope: repo docs plus external reasoning | deliverable: identify proof, trust, and enterprise-evaluation signals the site should communicate | verification: bounded research report | blocker: none | done-when: trust/proof requirements are explicit
- [x] status: completed | owner: Agent 5 | file scope: repo docs plus external reasoning | deliverable: define page-level content requirements, section goals, metadata needs, FAQ needs, and conversion/CTA strategy without locking design | verification: bounded research report | blocker: none | done-when: page/content architecture is explicit
- [x] status: completed | owner: Agent 6 | file scope: repo docs plus synthesized research | deliverable: identify important expected capabilities or claims that should remain future-facing and be captured as feature considerations instead of website promises | verification: bounded synthesis report | blocker: must avoid inflating product truth | done-when: website-claim guardrails and feature-consideration candidates are explicit
- [x] status: completed | owner: root | file scope: `docs/`, `plans/` | deliverable: synthesize all six lanes into a durable website content and SEO handoff doc, plus any supporting feature-consideration updates | verification: manual cross-read against repo truth and research | blocker: must preserve product-boundary honesty | done-when: future frontend implementer has a self-contained website knowledge-transfer package in the repo

## Done When
- six bounded research lanes are complete
- a durable website content/SEO handoff exists in `docs/`
- the handoff is useful to a future frontend implementer without this chat context
- the site strategy is optimized for both humans and AI/search discovery
- any important but unlanded capabilities are captured as feature considerations instead of overstated website claims
