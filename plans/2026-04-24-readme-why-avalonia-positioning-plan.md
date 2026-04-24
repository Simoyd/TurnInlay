# 2026-04-24 README Why Avalonia Positioning Plan

## Status
Completed

## Why This Plan Exists
The README already reflects the prior public-positioning, cold-start discovery, and website/SEO handoff work. The user wants one focused addition that answers "why Avalonia" in a marketing-effective way without adding claims that conflict with that existing research or the control-first product boundary.

## Authority Inputs
- `AGENTS.md`
- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/architecture/cold-start-discovery-feature-considerations.md`
- `docs/reference/website-content-and-seo-handoff.md`
- `plans/2026-04-22-public-positioning-readme-and-license-plan.md`
- `plans/2026-04-23-cold-start-market-discovery-and-readme-optimization-plan.md`
- `plans/2026-04-23-website-content-and-seo-knowledge-transfer-plan.md`

## User Intent To Capture Durably
- Use six xhigh-style research lanes to investigate how to add a truthful, useful "why Avalonia" answer to the README.
- Preserve the existing public positioning: embeddable AI session framework, in-app AI integration, developer workflow infrastructure, host-owned workflow/policy, and not one finished ADE shell.
- Use the supplied Avalonia notes as input, but verify and synthesize rather than pasting them wholesale.
- Add only the amount of README copy needed to strengthen positioning.

## Assumptions And Unknowns
- The change should likely be README-first and small because it does not change product boundaries or control contracts.
- Avalonia positioning should be framed as a fit for this repo's target hosts, not as a universal claim that Avalonia is the best UI framework.
- Comparisons to Electron, WPF, WinUI, Flutter, React Native, Compose, SwiftUI, Qt, and JavaFX should stay objective and compact if used at all.
- Source-backed facts should avoid overclaiming performance, popularity, native fidelity, or production readiness.

## Six Research Lanes
- Agent 1: Avalonia factual/platform claims and claim guardrails.
- Agent 2: .NET/Avalonia fit for this repo's target audiences and product boundary.
- Agent 3: Objective alternatives comparison and wording risks.
- Agent 4: AI-assisted UI development/MCP relevance and README suitability.
- Agent 5: README placement, section shape, and copy synthesis.
- Agent 6: Consistency check against existing marketing docs and claim discipline.

## Work Board
- [x] status: completed | owner: Agent 1 | file scope: read-only repo docs plus external facts | deliverable: safe Avalonia factual claims and risky claims to avoid | verification: source/claim summary | blocker: none | done-when: claims are README-safe
- [x] status: completed | owner: Agent 2 | file scope: read-only repo docs plus synthesis | deliverable: audience-fit rationale for Avalonia in this repo | verification: boundary-aligned summary | blocker: none | done-when: .NET/Avalonia fit is mapped to the target users
- [x] status: completed | owner: Agent 3 | file scope: read-only repo docs plus alternatives comparison | deliverable: compact comparison guidance and risks | verification: objective comparison notes | blocker: none | done-when: comparison language is safe or intentionally omitted
- [x] status: completed | owner: Agent 4 | file scope: read-only repo docs plus Avalonia AI tooling facts | deliverable: whether MCP/AI-assisted UI tooling belongs in README and how to qualify it | verification: source/claim summary | blocker: none | done-when: AI-assisted UI angle is accepted, qualified, or rejected
- [x] status: completed | owner: Agent 5 | file scope: `README.md` read-only plus synthesis | deliverable: recommended placement and concise copy direction | verification: README-structure rationale | blocker: none | done-when: edit target and copy constraints are explicit
- [x] status: completed | owner: Agent 6 | file scope: marketing docs read-only plus synthesis | deliverable: consistency audit against existing positioning and claim guardrails | verification: boundary/SEO checklist | blocker: none | done-when: no conflicting copy risks remain
- [x] status: completed | owner: coordinating agent | file scope: `README.md`, docs/plans as needed | deliverable: implement final README update, docs sync, validation, and commit | verification: manual doc review; `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: README has a focused why-Avalonia section consistent with repo truth

## Done When
- six research lanes returned bounded findings
- the README includes a concise, marketing-effective answer to "why Avalonia"
- the copy is consistent with existing marketing docs and product-boundary docs
- validation completed with `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`
- the work is ready to hand off from the task branch
