# Power User Control Feature Ideas

Last updated: 2026-04-25

## Purpose
This note tracks useful power-user control ideas that are not in the active selected follow-up plan. These are not current product promises and should not be presented as implemented behavior.

The active selected follow-up plan is `plans/2026-04-25-selected-power-user-follow-up-plan.md`. The completed first power-user roadmap is `plans/2026-04-25-power-user-control-roadmap-plan.md`.

## Possible Future Features

### Transcript Search And Filter
Useful for long sessions where an operator needs to find prior errors, file names, commands, approvals, code blocks, or assistant claims. This is likely high value, but it is deferred so the selected follow-up plan can focus on command palette, history, decision review, task progress, and external-open context first.

### Run Map Or Session Timeline
Useful for jumping between prompts, tool bursts, approvals, errors, compactions, retries, and future undo/fork markers. This should stay control-local and optional if promoted later.

### Handoff Summary Export
Useful for operators helping other teams who need a concise summary of what happened, what changed, key files, failed attempts, and remaining blockers. A first version should be a curated handoff summary, not a full raw trace export.

### Context Budget Inspector
Useful when context pressure becomes hard to reason about from a single context-size number. A later version could show model window, approximate usage, recent growth, and large contributors when normalized diagnostics can support it.

### Recovery And Reconnect Surface
Useful for faulted, restored, or degraded runtime states. A future surface could offer retry, refresh/reconnect, copy diagnostics, reset, or snapshot export actions over existing lifecycle contracts.

### Share Policy And Audit Guidance
Share and unshare actions are already implemented as policy-sensitive runtime-backed control built-ins. Future work may still add stronger host policy display, audit guidance, or organization-level recommendations without turning the control into the owner of publication policy.

### Approval Mode Or Auto-Accept Toggle
Useful for trusted work, but policy-sensitive. If added later, it must be runtime/host-policy owned and clearly scoped; the control should not silently bypass approvals.

### Observability And Trace Export
Useful for serious host evaluation and debugging, but broader than daily operator UX. A later version could add structured diagnostics or event export without making the normal control UI a full debug console.

### Host Tool Mediation
Potentially important beyond v1, but still outside the current supported black-box tool execution path. This should require a separate contract and product-boundary decision before implementation.

### Auth, Identity, And Operator Attribution Guidance
Host-owned today. Future docs may describe how host identity and operator attribution should flow into session metadata or audit surfaces without making this repo own SSO/RBAC.

### Advanced Host-Provided Session Hardening
The host-provided `Session` path remains an escape hatch. Future work may define compatibility, lifecycle, and test expectations for advanced hosts that implement their own session adapter.

### Accessibility Acceptance Criteria
Keyboarding, screen-reader names, readable long-session UX, and approval-flow accessibility should become explicit acceptance areas before broader public release posture.

### Versioning And Compatibility Guidance
Future public docs should explain host-facing contract versioning, runtime compatibility, snapshot/schema migration expectations, and sidecar upgrade discipline.

## Still Out Of Scope
- Embedded editor, browser, or general file viewer.
- Embedded interactive terminal beyond one-shot runtime-owned `!` shell commands.
- One canonical ADE shell or workflow doctrine.
- Sample host becoming the real architecture authority.
- Provider/auth/MCP/custom-tool configuration UI inside the reusable control.
