# Product Boundary

This document defines the stable product-vs-sample split for OpenCodeAvalonia.

## Core Rule
The reusable Avalonia control is the product.

The orchestration engine exists to demonstrate host integration patterns. It is sample code and must not silently become the real product boundary.

This repo does not ship a supported ADE shell. OpenCode upstream is already building its own ADE, while this repo focuses on the reusable component that other teams can integrate into their own shells.

## Philosophy
- ADE workflow is highly subjective and usually tied to one company's or team's internal process.
- This repo should not try to freeze one canonical ADE architecture, window model, or workflow doctrine.
- The supported boundary is one reusable session or operator component plus narrow contracts.
- CLI clients, individual agents, and orchestration loops should be treated as black-box backends from the control's point of view.
- The fork strategy should preserve upstream mergeability by favoring additive seams over broad rewrites.
- Any new hook added near the OpenCode CLI or runtime should be generic enough that a future non-Avalonia UI could reuse it.
- Before inventing new seams, the implementation path should check whether OpenCode's beta ADE client or a related upstream branch already exposes suitable hooks.
- The supported boundary should expose small hookup APIs such as methods, callbacks, commands, and event subscriptions rather than opinionated shell infrastructure.
- The control can be rich and full-featured, but built-in surfaces should be optional and host-overridable instead of becoming shell doctrine.
- Editors, browsers, and viewers belong to the host app or the operating system, not to the supported control boundary.
- The sample orchestration layer should be thought of as reference glue, closer to a batch file or build script than a reusable IDE framework.

## Deliverable Stack

| Deliverable | Planned path | Role |
| --- | --- | --- |
| `OpenCodeAvalonia.Core` | `src/OpenCodeAvalonia.Core` | Durable contracts, message models, status enums, session abstractions |
| `OpenCodeAvalonia.Controls` | `src/OpenCodeAvalonia.Controls` | Reusable Avalonia control and related UI-facing types |
| `OpenCodeAvalonia.SampleOrchestration` | `samples/OpenCodeAvalonia.SampleOrchestration` | Small baseline run loop showing one way to wire prompts, streaming, tools, and approvals |
| `OpenCodeAvalonia.SampleHost` | `samples/OpenCodeAvalonia.SampleHost` | Runnable reference app that embeds the control |

## Ownership Split

| Concern | Host app owns | Control owns | Runtime or sample engine owns |
| --- | --- | --- | --- |
| ADE workflow composition | yes | no | sample can illustrate only |
| Editor, browser, and viewer surfaces | yes | no | sample may delegate to OS only |
| Shell UI | windowing, docking, navigation, branding, workspace chrome | no | no |
| Session identity | yes | no | can consume host-provided identity |
| Persistence policy | yes | no | can implement through host-approved abstractions |
| Transcript rendering | no | yes | provides normalized data |
| Markdown, thinking, and compaction rendering | host may replace | yes by default | provides normalized data and events |
| Model and variant controls | host may replace | yes when capability exists | provides model and variant data |
| Transcript virtualization and bounded render caches | no | yes | provides compacted or normalized transcript data |
| Draft input and focus state | no | yes | no |
| Run loop and tool mediation | host policy and callbacks | no | yes |
| Link or file opening behavior | yes | raises requests only | sample may use OS shell |
| Approval policy | yes | renders approval requests | consumes host decisions |
| Theming | host supplies theme tokens and resources | applies them | no |

## Control Boundary
- The control should present one active session at a time.
- The control should render transcript, status, progress, approvals, errors, and prompt input.
- The control should not assume a top-level `Window`, navigation shell, or DI container.
- The control should consume a narrow host-facing session adapter instead of raw OpenCode runtime types.
- The control should prefer upstream-generic runtime hooks over fork-local invasive rewrites when integrating with OpenCode internals.
- The control should expose narrow methods and evented signals so a custom ADE can wire inputs, subscriptions, and external actions around it later.
- The control should support rich secondary capabilities such as model or variant selection, markdown rendering, thinking display, compaction display, and diagnostics when the session exposes them.
- Those built-ins should be disableable, styleable, and replaceable by host-owned UX when needed.
- The control should use virtualization or other bounded rendering strategies so long transcripts and compacted history remain high performance.
- The control should request external opens instead of embedding browsers, editors, or general viewers.
- The control should be able to survive session replacement, unload, and rebind without host-side surgery.

See `docs/reference/control-contract.md` for the contract direction.

## Sample Orchestration Boundary
- Sample orchestration should demonstrate one readable state machine.
- It should support one conversation, one active run, and explicit cancellation.
- It should show host-mediated approval and tool handling.
- It should stay script-like and easy to replace rather than hardening into a framework.
- The sample host should launch the system browser or default file editor for open requests instead of embedding those surfaces.
- It should be easy to replace or delete without changing the public control contract.

## Non-Goals
- shipping a supported ADE from this repo
- shipping a full desktop IDE shell as the primary artifact
- competing with OpenCode's own ADE direction
- making the sample orchestration engine the authoritative framework
- freezing one company-specific workflow into the public API
- embedding a code editor, browser, or general file viewer into the supported component
- exposing every internal OpenCode concept through the first public control surface
- forcing a storage model, auth model, or workspace model on host apps
- coupling the control to one provider, one runtime transport, or one host shell

## First Implementation Slice
1. inspect upstream OpenCode mainline, beta ADE client, and any known related branch for existing reusable hooks before adding new seams
2. define the minimum contracts in `OpenCodeAvalonia.Core`
3. build one embeddable `OpenCodeControl` with transcript, composer, busy state, and cancel
4. support streamed assistant updates through normalized events
5. add optional markdown, reasoning, compaction markers, and model metadata surfaces behind clean toggles
6. add a tiny sample orchestration loop and sample host only after the control boundary is working
