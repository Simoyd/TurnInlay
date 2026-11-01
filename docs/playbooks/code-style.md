# Code Style Playbook

This playbook captures current C#/.NET/Avalonia style expectations for agents. It documents conventions; it does not add formatter, analyzer, or `.editorconfig` enforcement by itself.

## Scope
- Applies to product, sample, and test code in this repo.
- `AGENTS.md`, product-boundary docs, and public contract docs still decide whether a change belongs in product code, samples, tests, docs, or plans.
- Prefer matching existing local style when a file already has a clear pattern.

## C# File Shape
- Use nullable-aware code consistently with the surrounding project.
- Prefer file-scoped namespaces when adding new C# files unless an adjacent file pattern clearly differs.
- Keep one primary public/internal type per file. Small private helpers may stay near the code they support when that improves readability.
- Keep `using` directives minimal and ordered consistently with nearby files; remove unused imports when touching a file.
- Prefer narrow visibility. Public types and members belong only in supported host-facing contracts or intentional sample APIs.

## Types And Data Models
- Use records for immutable facts, DTOs, value-style options, and snapshot/contract data.
- Use classes for services, stateful runtime/control behavior, Avalonia controls/view models, and mutable UI state.
- Keep raw upstream/OpenCode payloads behind runtime parsing/adapters. Public contracts should expose normalized OpenCodeAvalonia types.
- Do not add public placeholders, fake capability rows, temporary product seams, or broad wrapper surfaces for upstream APIs without concrete current task authority and supported-path justification; a plan alone is not that authority.

## Async, Cancellation, And Disposal
- Pass `CancellationToken` through runtime/session operations when the caller supplies one.
- Avoid fire-and-forget tasks unless the owner observes errors and owns cancellation/lifetime cleanup.
- Dispose streams, subscriptions, timers, controls, sessions, runners, and sidecar/lease resources deterministically.
- Keep startup/reset/shutdown paths serialized and explicit; do not rely on visual-tree detach as implicit session disposal.

## Exceptions And Fail-Closed Behavior
- Unsupported sidecar, route, security, auth, or capability states must fail closed or hide the affordance rather than fabricate behavior.
- Never include generated sidecar credentials in public contracts, diagnostics, logs, exception text, snapshots, or resolver/provenance metadata.
- Prefer actionable exceptions for host misuse and named blockers; avoid swallowing errors that affect runtime/control state.

## Comments And XML Docs
- Add comments for non-obvious invariants, race/timing behavior, sidecar/security assumptions, or projection rules that are easy to break.
- Avoid comments that merely restate assignments or method names.
- Public APIs may have XML docs when they clarify host-facing behavior, but this repo currently suppresses missing-doc warnings; do not add low-value boilerplate solely to satisfy CS1591.

## Tests
- Name tests by observable behavior and expected contract.
- Use existing test fixtures and helpers before adding a new framework.
- Apply `Speed` and `Risk` traits according to `docs/playbooks/test-selection.md`; do not retag to avoid required validation.
- Fake servers and fixtures can prove parser/control behavior, but live runtime route/sidecar claims still need supported sidecar proof or explicit fail-closed behavior.

## Avalonia And XAML
- Prefer `UserControl` for the reusable control unless templating/styling needs justify a custom control.
- Keep Avalonia-specific code at the control layer; upstream/runtime seams should stay UI-platform-neutral where possible.
- Prefer resource keys, style classes, and reusable tokens for repeated colors, spacing, typography, and brushes.
- Keep selectors and style class names consistent with existing `OpenCodeControl` resource dictionaries.
- Do not force host-side template forks for routine theming; expose styleable properties/resources when adjacent work needs them.
- Preserve transcript density: compact rows, minimal padding, bounded caches, and virtualization-friendly projection are guardrails.
- Include obvious accessibility affordances when touching UI, such as automation names, keyboard reachability, visible focus, and non-hover alternatives for required actions. Formal accessibility validation remains post-RC unless an active plan opts in.

## Formatting And Tooling
- This playbook does not require `dotnet format` or introduce `.editorconfig`/analyzer enforcement.
- For docs-only style changes, use `docs/playbooks/docs-maintenance.md` validation.
- If a future task adds formatter or analyzer enforcement, it must establish explicit current scope, record that scope in owning documentation, inspect current code style first, and run applicable validation. Follow `AGENTS.md` rather than creating a formal plan solely to record that authorization.
