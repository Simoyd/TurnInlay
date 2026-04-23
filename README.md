# OpenCodeAvalonia

> OpenCodeAvalonia is an independent fork/framework built on OpenCode. It is not built by, affiliated with, or endorsed by the OpenCode team.

> Active project. I plan to triage issues quickly, fix regressions fast, and keep the repo state transparent.

OpenCodeAvalonia is a control-first, cross-platform, MIT-licensed embeddable AI session framework for OpenCode-backed developer workflow infrastructure and in-app AI integration in Avalonia/.NET hosts.

It provides the reusable layers most teams should not have to rebuild from scratch: an embeddable Avalonia control, a reusable OpenCode-backed runtime adapter, stable host-facing contracts, persistence and resume mechanics, and a planned reference starter path under `samples/`.

The supported product boundary is the foundation itself, not a finished shell product or one required application shape.

The goal is straightforward: become the best cross-platform open-source foundation for teams that want OpenCode-backed workflow infrastructure in their own toolchain instead of inside a vendor-defined shell.

## Status

Pre-release.

Core assemblies, tests, runtime-owned sidecar startup, explicit markdown/rendering support, and the baseline black-box control path are already landed.
The next unlanded work is the reference starter assets under `samples/` and the final release-readiness validation pass.

## Why This Exists

AI-assisted development capability increasingly becomes part of a company's internal toolchain and workflow stack, not just another app on a desktop.

For some teams, a finished vendor product is the right tradeoff. For others, it creates constraints:

- recurring platform spend
- roadmap dependence
- a shell and workflow shaped around someone else's priorities
- friction around enterprise-specific approvals, persistence, identity, and surrounding tools
- real exit cost later when the team wants to migrate or take control back

If OpenCode-backed capability needs to live inside your own engineering stack, the framework layer matters.

OpenCodeAvalonia exists for teams that want reusable infrastructure, stable seams, and host-owned control over workflow, policy, UX, and future tooling choices.

## What This Repository Provides

Think of it as a reusable AI operator surface plus runtime/session infrastructure for host software.

- `src/OpenCodeAvalonia.Controls`
  The embeddable `OpenCodeControl` UI component for one active OpenCode session, with transcript UI, status, cancellation, approvals, and message actions inside host software.

- `src/OpenCodeAvalonia.Runtime`
  Built-in OpenCode-backed runtime adapter with startup, app-local sidecar support plus runtime-owned cache/download fallback, HTTP plus SSE transport, snapshots, autosave, and stable-resume mechanics.

- `src/OpenCodeAvalonia.Core`
  Durable host-facing contracts, normalized session models, approvals, questions, capabilities, and external-open requests.

- `tests/`
  Automated coverage around contracts, runtime behavior, lifecycle rules, transcript performance, and control behavior.

- `samples/`
  A planned reference starter path for the smallest readable orchestration loop and runnable sample host. It is part of the downstream starter story, but it is not landed yet.

## Where It Fits

OpenCodeAvalonia is meant to sit inside a broader internal developer toolchain, workflow stack, or platform foundation.

Use it when OpenCode-backed session UX needs to live inside your own host software rather than in a vendor-defined external app, or when you need embeddable AI UI and in-app AI integration without adopting a full shell.

The framework owns the common reusable infrastructure:

- embeddable operator surface
- runtime startup and transport
- streaming session state
- approvals and questions
- tool visibility
- persistence and restore mechanics
- host integration seams

The host (you) still owns shell composition, workflow doctrine, identity, approval policy, storage policy, branding, and surrounding tools.

## Who This Is For

- teams building custom AI-enabled developer workflows inside an existing product or internal tool
- teams that want an embeddable AI operator surface instead of a vendor-owned workspace
- platform teams that need host-managed policy, approvals, persistence, and surrounding UX
- teams that want reusable transcript/session infrastructure instead of rebuilding the same runtime and UI seams from scratch

## Supported Product Boundary

- control-first framework foundation anchored by `OpenCodeControl`
- reusable runtime and contract layers under `src/`
- planned starter/reference path under `samples/`
- not a finished end-user shell product
- not one canonical shell or workflow doctrine
- not an embedded editor, browser, or general file-viewer shell

## Reference Starter Path

The planned `samples/` projects are intended as a small starter path, not as the public product contract.

Once landed, they are meant to show one readable integration pattern that teams can evolve with normal engineering work and agent-assisted customization.

That path is there to help teams get moving faster, but it is not meant to define the architecture for everyone.

## Current Implementation State

- working black-box control path
- runtime-owned sidecar startup with app-local sidecar support and cache/download fallback
- locked cross-platform RID matrix for Windows, Linux, and macOS
- transcript rendering, composer input, status, cancellation, approvals, and question handling
- tool activity visibility, retry and error handling, diagnostics, and message actions
- explicit markdown rendering with safe text/code-block handling, copy affordances, and lightweight syntax highlighting
- model selection, variant selection, reasoning display, and compaction markers
- snapshot export/import and opt-in autosave-based stable resume
- incremental transcript syncing, virtualization, and bounded render caches
- automated build and test validation in the current repo state

This is active pre-release work, but it is already well past the idea stage.

## Why Not Build This From Scratch

Teams evaluating this category usually do not just need a chat box.

They need a reusable foundation for:

- embeddable AI transcript and operator UI
- streaming session state and cancellation
- human-in-the-loop approvals and questions
- stable runtime startup, transport, and resume behavior
- host-facing events and policy seams
- bounded long-session rendering and transcript performance

OpenCodeAvalonia is aimed at that reusable layer.

## Customization And Toolchain Strategy

For many teams, the question is not whether to use AI in development, but where that capability should live in the stack.

A host-owned framework layer gives teams control over workflow, policy, and surrounding tool integration while keeping future runtime and product choices open.

That matters because teams evaluating this space usually want more than a demo. They want embeddability, resumable sessions, human-in-the-loop control, stable contracts, and a path to bring AI into existing software on their own terms.

Illustrative downstream work can include:

- integrating company SSO and role-aware approvals
- routing file and URL opens into approved enterprise tools
- moving model selection and diagnostics into host-owned surfaces
- adding workspace policies, audit logging, and persistence rules
- adapting the host shell to your review, release, or incident workflow

Illustrative prompts a team could hand to an agent once the starter path lands:

```text
Starting from the sample host, add Entra or Okta sign-in, role-based approvals, and audit logging. Keep enterprise behavior in host code and preserve the product boundary.

Route external file opens into our editor integration and URLs into our approved browser policy without embedding those surfaces in the control.

Move model selection out of the control and into a host-owned policy panel while keeping OpenCodeControl as the active session surface.

Add workspace-scoped persistence settings, retention rules, and restore notices to the host app.
```

The goal is not to ship one final IDE-style app for everyone. The goal is to give teams a serious reusable foundation for OpenCode-backed workflow infrastructure inside their own stack.

## Build And Test

```bash
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Documentation

- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/repo-map.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-23-host-integration-readiness-review.md`

## License

MIT

This repository includes work derived from OpenCode. See `NOTICE` for upstream attribution.
