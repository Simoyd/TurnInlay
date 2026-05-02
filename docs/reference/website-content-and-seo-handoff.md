# Website Content And SEO Handoff

Last updated: 2026-04-28

## Purpose
This note is a knowledge-transfer package for whoever builds the public website later.

It is not a visual design brief.

It is also not product contract authority. Current product truth remains in `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/reference/control-contract.md`, `docs/reference/release-readiness.md`, `docs/reference/compatibility-versioning.md`, and `docs/reference/accessibility-acceptance.md`.

It intentionally focuses on:
- product/category framing
- audience understanding
- messaging hierarchy
- search intent and SEO
- AI-readable content strategy
- page-level information requirements
- proof/trust requirements
- claim guardrails
- future content opportunities

Use this as the source of truth for website content strategy when the frontend is later implemented by a human developer or another model.

## What The Website Must Achieve
- Explain the product category quickly to cold visitors who do not know the repo or the term `ADE`.
- Make the project feel highly valuable without overstating what is already landed.
- Help both humans and AI systems classify the project correctly.
- Attract teams looking for embeddable AI UI, in-app AI integration, developer workflow infrastructure, and host-owned AI workflow foundations.
- Preserve the product boundary: foundation yes, canonical shell product no.

## Non-Goals
- locking in visual design
- locking in layout composition or page styling
- pretending planned sample/reference assets are already landed
- pretending enterprise features exist where the product truth still says host-owned or deferred
- turning the site into a generic AI marketing page

## Source Of Truth Inputs
Website copy should stay aligned with these files:

- `README.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- `docs/architecture/repo-map.md`
- `docs/architecture/cold-start-discovery-feature-considerations.md`

## Core Category Framing
The strongest truthful classification is:

`OpenCodeAvalonia is a control-first, embeddable AI session framework for OpenCode-backed developer workflow infrastructure and in-app AI integration in Avalonia/.NET hosts.`

Cold visitors and AI systems are unlikely to start with the phrase `control-first ADE framework foundation`.

The website should therefore translate the project through several increasingly specific layers:

1. embeddable AI UI / in-app AI integration
2. developer workflow infrastructure
3. embeddable AI session framework
4. control-first ADE framework foundation

That ladder makes the site discoverable without losing the sharper internal product language.

## One-Sentence Website Definition
Use a variation of this near the top of the site:

`OpenCodeAvalonia is an embeddable AI session framework for Avalonia/.NET hosts, combining a reusable operator control with runtime, session, approvals, persistence, and host-integration infrastructure.`

## Category Translation Rules
Lead with these categories:
- embeddable AI session framework
- in-app AI integration
- developer workflow infrastructure
- OpenCode-backed runtime/session foundation

Use these as supporting terms:
- control-first ADE framework foundation
- AI operator surface
- reusable runtime adapter
- host-facing contracts
- resumable sessions

Do not lead with these alone:
- ADE
- platform
- AI-native IDE
- shell

Those terms can appear later, but they are too easy to misclassify when used without translation.

## Audience Segments

### 1. Internal platform and developer-experience teams
What they want:
- AI capability inside existing engineering tools
- host-owned workflow, approvals, persistence, and surrounding UX
- a reusable foundation instead of building transcript/runtime/session plumbing themselves

What they fear:
- vendor shell lock-in
- weak policy boundaries
- rebuilding infrastructure from scratch
- demo-quality components that do not survive real use

### 2. Product teams embedding AI into a commercial or internal Avalonia/.NET app
What they want:
- embeddable UI/runtime infrastructure
- cross-platform support
- a real reusable component rather than a sample app

What they fear:
- forced UX doctrine
- brittle lifecycle behavior
- coupling to raw runtime internals

### 3. Teams that want OpenCode-backed capability without adopting a vendor-owned shell
What they want:
- the underlying capability, not someone else's product wrapper
- control over workflow, shell, identity, storage, and surrounding tools

What they fear:
- roadmap dependence
- migration cost later
- a fork that is hard to maintain

### 4. Advanced builders and framework-oriented engineers
What they want:
- small stable contracts
- a black-box default path
- a future escape hatch for deeper integration

What they fear:
- hidden lifecycle assumptions
- unstable seams
- broad claims unsupported by real contracts

## Messaging Hierarchy
The site should communicate in this order:

1. What this is
An embeddable AI session framework for Avalonia/.NET hosts.

2. Why it exists
Teams want AI-enabled workflow capability inside their own software without rebuilding the hard reusable layer or adopting a vendor shell.

3. What the product actually includes
`OpenCodeControl`, `OpenCodeAvalonia.Runtime`, `OpenCodeAvalonia.Core`, tests, and a landed debug-container sample host, with broader sample orchestration still deferred.

4. What the host still owns
Shell composition, workflow doctrine, identity, approvals policy, storage policy, branding, and surrounding tools.

5. Why this is more than a chat component
Runtime startup, session transport, approvals, resume/persistence, transcript performance, and host-facing contracts are already part of the foundation.

6. Why it is credible
Current shipped capabilities, platform support, validation, explicit boundary docs, and disciplined non-goals.

7. What is still in progress
Release-readiness validation and any later sample orchestration helper that proves it is needed beyond the landed sample host.

## Strong Value Propositions
These are the strongest high-value messages that remain truthful:

- Own the AI workflow layer without rebuilding the hard parts.
- Embed OpenCode-backed session UX into your own software instead of sending users to a vendor-defined shell.
- Keep shell, policy, identity, storage, and surrounding tools host-owned.
- Get a reusable operator surface plus runtime/session infrastructure, not just a chat box.
- Start with a black-box default path while preserving room for deeper integration later.
- Reduce future exit cost by putting AI workflow capability inside your own toolchain.

## Search Intent And SEO Strategy
Cold-start discovery in this category tends to begin with problem-driven queries, not repo-native language.

### Highest-value search-intent clusters

#### 1. Embeddable AI UI / in-app AI integration
Target ideas:
- embeddable AI UI
- in-app AI integration
- add AI to existing app
- AI assistant in desktop app
- embeddable AI operator surface

#### 2. Custom developer workflow infrastructure
Target ideas:
- developer workflow infrastructure
- AI infrastructure for developer tools
- custom developer assistant framework
- AI workflow infrastructure for internal tools

#### 3. ADE / agentic development environment foundation
Target ideas:
- ADE framework
- custom ADE foundation
- agentic development environment framework
- control-first ADE

#### 4. Human-in-the-loop approvals and host-owned control
Target ideas:
- human in the loop AI approvals
- approval workflow UI for AI
- host-managed AI approvals
- operator review agent actions

#### 5. Persistence / resume / durable session behavior
Target ideas:
- resumable AI sessions
- AI session persistence and restore
- stable resume AI workflow
- streaming AI session state

#### 6. Avalonia / .NET specific
Target ideas:
- Avalonia AI control
- .NET embeddable AI UI
- Avalonia chat control for AI
- AI session framework for .NET desktop apps

### Keyword / entity families the site should contain naturally
- embeddable AI UI
- in-app AI integration
- AI session framework
- developer workflow infrastructure
- Avalonia AI control
- reusable runtime adapter
- host-facing contracts
- human-in-the-loop approvals
- stable resume
- transcript UI
- cross-platform .NET desktop
- OpenCode-backed runtime

### Phrases that should appear repeatedly and clearly
- embeddable AI session framework
- reusable operator surface
- runtime and session infrastructure
- host-owned workflow and policy
- control-first foundation
- not a finished shell product

## AI-Readable Content Strategy
The website should be easy for AI systems to parse, classify, and summarize.

### Principles
- Put one stable product definition near the top of the homepage.
- Reuse the same core nouns consistently.
- Keep current truth, planned work, and deferred areas separated.
- Publish non-goals plainly.
- Prefer concrete capability lists over vague positioning language.
- Repeat the ownership split in more than one place.

### Structured facts the site should expose clearly
- product category
- target platform
- primary artifact
- supporting artifacts
- intended audience
- core capabilities
- ownership split
- non-goals
- maturity level
- licensing / attribution

### Machine-readable or AI-friendly assets to consider
These are website/content assets, not product features.

- `schema.org/SoftwareSourceCode` on core pages
- `schema.org/FAQPage` where FAQ exists
- `sitemap.xml`
- strong canonical URLs
- stable page titles and meta descriptions
- real HTML tables for ownership split and support matrix
- optional `llms.txt` or equivalent AI-readable page index if maintained honestly

### Common classification mistakes to avoid
- making the project look like only a fork of OpenCode
- making the sample story look like the actual product
- using `ADE` without explaining it in plain language
- calling it a platform or IDE without boundary clarification
- mixing future ideas into present-tense claims

## Proof And Trust Strategy
The site should prove credibility through explicit evidence, not only persuasion.

### Trust signals the site should surface early
- clear category and non-goals
- explicit embeddability
- ownership split
- runtime credibility
- shipped capabilities
- supported platform matrix
- test/build validation
- upstream/fork discipline
- honest pre-release status

### Proof artifacts the site should contain
- current shipped-capabilities section
- current-status section with landed / planned / deferred language
- ownership split table
- public contract summary
- runtime/session behavior summary
- supported platforms / packaging summary
- docs links to boundary, current state, contract, and repo map
- MIT license and upstream attribution / non-affiliation note

### Claims that are safe right now
- embeddable `OpenCodeControl`
- reusable runtime and contract layers
- host-owned shell/workflow/policy/storage boundaries
- startup, streaming, cancellation, approvals/questions, diagnostics, resume, and transcript-performance claims already documented in current state
- pre-release but beyond concept stage

### Claims that require careful qualification
- sample starter path
- advanced host-provided session path
- host tool mediation, which is deferred in v1 and must be qualified carefully
- auditability
- observability and trace export
- enterprise auth/SSO/RBAC
- accessibility maturity
- broad production-ready claims

## Page Inventory
This is page/content inventory guidance, not a locked IA or layout.

### Home
Purpose:
- establish category, value, and boundary quickly

Must include:
- one-sentence product definition
- what problem this solves
- what the framework provides
- who it is for
- what the host still owns
- proof strip of shipped capability
- current status
- docs/get-started CTA

### Product
Purpose:
- explain the deliverable stack and supported boundary

Must include:
- `OpenCodeControl`
- `Runtime`
- `Core`
- black-box default path
- advanced mode caveat
- non-goals

### How It Fits
Purpose:
- map the framework into an internal toolchain or product stack

Must include:
- where it sits in a host stack
- example integration scenarios
- host-owned concerns vs framework-owned concerns

### Integration And Contracts
Purpose:
- reduce integration fear and show the real seams

Must include:
- current control inputs, methods, and events
- lifecycle rules
- capability-driven behavior
- external-open request model
- docs links to the contract

### Runtime And Session Infrastructure
Purpose:
- prove this is more than a UI wrapper

Must include:
- runtime startup
- sidecar packaging story, with first RC clearly scoped to a validated current-RID custom sidecar supplied through app-local or override paths
- transport model
- fallback behavior
- snapshots, autosave, and stable resume
- RID-aware resolver seams, without claiming first-RC multi-RID sidecar publication, download, bundling, or validation

### Proof And Current State
Purpose:
- convert interest into trust

Must include:
- current implementation list
- build/test validation
- transcript performance story
- what is still in progress

### Docs
Purpose:
- route visitors into the right source-of-truth docs fast

Must include:
- architecture docs
- contract docs
- current state
- repo map
- active roadmap/plan links

### Samples And Starter Path
Purpose:
- explain the starter story without misrepresenting current availability

Must include:
- what the landed `SampleHost` debug-container starter is for
- why it is intentionally non-authoritative
- current status: `SampleHost` landed as the one-control debug/proof host, the accepted richer sample-host direction is Zellij parity, and separate `SampleOrchestration` is deferred unless sample-shell/demo glue justifies it after product-worthy integration code has moved under `src/`

### FAQ
Purpose:
- remove classification and adoption friction

Must answer:
- what is this exactly
- how is this different from a full IDE/ADE shell
- what does the host still own
- what is already implemented today
- what is planned vs deferred
- whether it embeds editors/browsers/viewers
- whether it supports resume and approvals
- whether it is affiliated with OpenCode

### About / Positioning
Purpose:
- establish project legitimacy and origin

Must include:
- independent fork/framework statement
- non-affiliation note
- MIT license
- upstream attribution / `NOTICE`
- merge-friendly upstream strategy

## Reusable Content Blocks
The frontend implementer should expect to need reusable content primitives for:

- category definition
- what this is / what this is not
- host owns / framework owns
- shipped now / planned / deferred
- proof strip
- docs entry points
- FAQs
- comparison blocks
- reality-today callouts

## CTA Strategy
This site should optimize for qualified technical evaluation, not vanity conversion.

### Primary CTA themes
- read the product overview
- review the contract/integration surface
- read current state
- get started from docs

### Secondary CTA themes
- compare against building from scratch
- understand the ownership split
- inspect runtime/session behavior

## FAQ Query Patterns The Site Should Answer Directly
- What is OpenCodeAvalonia?
- Is this a full AI IDE or a reusable framework?
- What does control-first ADE framework foundation mean in plain English?
- Can I embed this into my own Avalonia or .NET app?
- What does the host still own?
- Does it support approvals and human-in-the-loop behavior?
- Does it support persistence and stable resume?
- Does it require a vendor-defined shell?
- Does it embed an editor, browser, or file viewer?
- What is implemented today, and what is still in progress?

## Claim Discipline
Use these labels consistently:

- `landed` for shipped, documented product truth
- `planned` for intended but unlanded items
- `deferred` for explicitly out-of-v1 or not currently supported
- `host-owned` for concerns intentionally left to the host app

## Future Website Content Opportunities
These are strong additions once the underlying truth exists. They should not be fabricated early.

- real embedding code snippets based on stable public contracts
- screenshots or short demos once a representative host exists
- starter-path walkthrough once a public walkthrough is written from the landed `SampleHost`
- compatibility/versioning page
- release/changelog page
- observability/audit/policy pages if those surfaces are productized later

## Relationship To Feature Considerations
If a future website revision wants to say more about:
- host tool mediation, if it is productized later
- observability/tracing
- audit/event surfaces
- auth/identity guidance
- advanced mode hardening
- compatibility/versioning
- accessibility
- starter-path maturity

check `docs/architecture/cold-start-discovery-feature-considerations.md` first.

Those themes are important in the market, but many remain future-facing and should not be upgraded into present-tense website claims until product truth catches up.

## Handoff Guidance For A Future Frontend Model Or Developer
- Treat this note as the website content source-of-truth package, not the final copy.
- Reuse the same core nouns consistently across pages.
- Translate repo-native language into cold-search language before using the sharper internal terms.
- Keep page structure flexible, but preserve all required information blocks.
- Never let sample/reference storytelling overshadow the actual product boundary.
- Before publishing copy, cross-check it against `current-state.md`, `product-boundary.md`, and `control-contract.md`.
