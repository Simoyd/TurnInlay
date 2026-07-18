# Avalonia DevTools Debug Support

Date: 2026-07-10

Status: Superseded by `docs/decisions/2026-07-17-no-avalonia-devtools.md`

Supersession note: Avalonia Developer Tools are no longer included in this repository. The decision below remains historical evidence for the temporary DEBUG-only integration and its single-attachment safety rule.

## Decision

DebugHost and Zellij SampleHost may use the current Avalonia DevTools support path:

- reference `AvaloniaUI.DiagnosticsSupport` at the repo-selected version;
- use the `AvaloniaUI.DeveloperTools` global tool for operator debugging;
- call `.WithDeveloperTools()` exactly once from each sample app builder under `#if DEBUG`;
- do not call `AttachDeveloperTools()` separately from `Application.Initialize()` or any other startup path;
- do not restore legacy `Avalonia.Diagnostics` or `AttachDevTools()`.

Release builds must not execute a DevTools attachment call. DevTools remain sample/debug tooling, not a product contract, runtime capability, validation substitute, or reason to launch GUI apps from agents.

## Rationale

`AvaloniaUI.DiagnosticsSupport` 2.2.3 treats `.WithDeveloperTools()` as the attachment route. Combining it with a later `AttachDeveloperTools()` call attempts a second attachment and can throw during startup. One DEBUG-only builder route is the smallest safe official setup and keeps Release startup free of diagnostics attachment.

## Mandatory Checklist Conflict And Safety Exception

The initial mandatory DevTools migration checklist required both a `.WithDeveloperTools()` app-builder call and an `AttachDeveloperTools()` application-startup call. DiagnosticsSupport 2.2.3 runtime inspection and completion review found that retaining both performs dual attachment and throws during Debug startup; current official documentation presents the APIs as alternative attachment routes rather than cumulative wiring.

This decision records the explicit safety exception: the repository intentionally satisfies the supported package/tool migration direction with one DEBUG-only `.WithDeveloperTools()` route and intentionally does **not** retain the unsafe `AttachDeveloperTools()` second route. The repository therefore does not claim that every item in the original checklist is simultaneously wired. Debug startup safety takes precedence over mechanically preserving a contradictory checklist item, while Release remains free of attachment calls.

## Consequences

- Dual attachment is prohibited even when both calls are individually DEBUG-gated.
- Reviews must describe the original checklist conflict and this exception honestly; absence of `AttachDeveloperTools()` is intentional, not an omitted migration step.
- Headless tests, snapshot tooling, diagnostic exports, and explicitly authorized manual/operator review remain the repository's validation routes; DevTools do not replace them.
- The global tool is operator environment state and is not installed or updated by routine repository builds.
- The earlier blanket rejection remains historical context but is no longer current policy.
