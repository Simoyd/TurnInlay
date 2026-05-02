# Cold-Start Discovery Feature Considerations

Last updated: 2026-04-23

## Why This Note Exists
Six cold-start xhigh research lanes were run to study how an unknowing AI assistant searches for projects in this category.

The goal was not just to improve README language. It was also to identify recurring evaluator expectations that are important enough to track, but not yet part of current product truth and therefore should not be overstated in public-facing copy.

This note captures those considerations as future-looking inputs, not as current product promises.

## What Cold-Start Evaluators Consistently Looked For
- embeddable AI UI or operator surface
- in-app AI integration rather than a required vendor shell
- human-in-the-loop approvals and policy control
- resumable sessions and durable runtime behavior
- stable host-facing contracts and replaceable samples
- enterprise-friendly evidence such as auditability, observability, policy seams, and upgrade discipline

## Feature Considerations Worth Tracking

### 1. Host Tool Mediation Beyond V1
Why it surfaced:
Cold-start evaluators repeatedly looked for host-controlled action boundaries, tool interception, and policy enforcement beyond simple approval prompts.

Current truth:
Built-in tool execution remains part of the supported v1 path, while host-side tool override/control mediation is deferred.

Consider later:
- normalized host tool-request/decision contracts
- allow/deny/modify tool policy hooks
- richer operator/audit surfaces around tool execution

### 2. Observability And Trace Export
Why it surfaced:
Serious evaluators looked for traces, logs, diagnostics export, and operational visibility rather than only transcript UI.

Current truth:
Minimal diagnostics exist, but there is no durable public observability/export story called out as a supported framework capability.

Consider later:
- session event export
- structured diagnostics/tracing hooks
- host-consumable telemetry surfaces

### 3. Audit And Policy Event Surfaces
Why it surfaced:
Enterprise/platform-oriented discovery paths prioritized auditability, approval traceability, and policy evidence.

Current truth:
Host-owned approvals are part of the boundary, but audit/event emission is not yet a public framework feature.

Consider later:
- approval/question decision event stream
- operator attribution hooks
- retention/compliance-oriented history signals

### 4. Auth And Identity Integration Guidance
Why it surfaced:
Cold-start evaluators often searched for SSO, tenancy, RBAC, and host identity boundaries.

Current truth:
Auth and identity remain host-owned concerns, which is correct for the product boundary.

Consider later:
- explicit docs showing how host identity should flow into session/runtime boundaries
- host integration guidance for tenancy and operator identity

### 5. Advanced Mode Hardening
Why it surfaced:
Cold-start evaluators looked for headless/host-owned integration and runtime replaceability.

Current truth:
The public `Session` escape hatch still exists, but advanced mode remains preview/deferred.

Consider later:
- hardening criteria for the advanced host-provided path
- explicit compatibility expectations for host-supplied sessions

### 6. Versioning And Compatibility Guidance
Why it surfaced:
Serious evaluators often looked for signals that a foundation can survive upgrades, runtime changes, and long-lived adoption.

Current truth:
Snapshot versioning and pre-release compatibility guidance now exist in `docs/reference/compatibility-versioning.md`, but stable-package compatibility and sidecar upgrade discipline are not yet claimed.

Consider later:
- host-facing contract versioning guidance
- sidecar/runtime compatibility notes
- migration expectations for snapshot/schema evolution

### 7. Accessibility As A Durable Acceptance Area
Why it surfaced:
Cold-start enterprise evaluators often treat keyboarding, assistive tech, and readable long-session UX as markers of maturity.

Current truth:
Accessibility acceptance criteria are now called out in `docs/reference/accessibility-acceptance.md`, but full manual assistive-technology validation remains incomplete.

Consider later:
- manual keyboard and screen-reader validation evidence
- additional automated coverage where Avalonia UI automation can prove accessible names, focus order, and approval/question behavior

### 8. Starter Path Acceptance Criteria
Why it surfaced:
Evaluators expect a sample/reference path, but they also want proof that the sample is illustrative rather than the real product.

Current truth:
The barebones `SampleHost` debug-container starter is landed; a separate `SampleOrchestration` helper is not a default layer and is deferred unless repeated sample-shell/demo glue justifies it after product-worthy integration code has moved under `src/`.

Consider later:
- explicit acceptance criteria for `samples/`
- documentation showing what downstream teams are expected to keep, replace, or delete

## Expectations That Should Stay Out Of Boundary
The same cold-start research also surfaced some expectations that may be attractive in the market, but should not silently become the product boundary:

- embedded editor, browser, or general file-viewer shell
- one canonical ADE shell or workflow doctrine
- sample code becoming the real architecture authority
- marketing claims that imply enterprise SSO/audit/compliance are already built into the product

Those remain important to mention because they are common evaluator expectations, but they should stay future-facing, host-owned, or rejected unless a later decision record changes the boundary.
