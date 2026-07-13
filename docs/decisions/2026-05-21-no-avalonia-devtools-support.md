# No Avalonia DevTools Support

Date: 2026-05-21

Status: Superseded by `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md`

This record remains historical evidence of the earlier repository posture. The current authority permits the supported DiagnosticsSupport/global-tool direction for sample hosts with exactly one DEBUG-only attachment route; use the superseding decision rather than the rejection below.

## Decision

OpenCodeAvalonia will not add Avalonia DevTools support to product, sample, test, or tool projects.

Do not add any of the following as routine setup, diagnostics migration, sample convenience, or Avalonia MCP follow-up work:

- `AvaloniaUI.DiagnosticsSupport`
- `AvaloniaUI.DeveloperTools` global or local tool setup
- `.WithDeveloperTools()` app-builder calls
- `AttachDeveloperTools()` startup calls
- legacy `Avalonia.Diagnostics` package or `AttachDevTools()` calls

If legacy/deprecated Avalonia diagnostics references appear later, remove them rather than replacing them with DevTools support.

## Rationale

The repository owner explicitly rejected adding Avalonia DevTools support and wants the repo to remain free of that tooling path. The Avalonia MCP recommendation to migrate diagnostics support is therefore not an active obligation for this repo.

The repo already has headless control/sample tests, UI snapshot tooling, targeted diagnostics DTOs, and manual/operator UI validation routes. Those routes remain the supported inspection and validation model unless a future explicit decision changes this policy.

## Consequences

- Avalonia MCP DevTools guidance is considered intentionally superseded for this repository.
- Agents must not treat missing DevTools support as a gap.
- Agents must not install global/local DevTools tools, add DevTools packages, or wire DevTools startup hooks during normal work.
- Debugging and validation should use source inspection, headless tests, existing diagnostic exports, snapshot tools, and explicitly authorized manual/operator UI validation.
- Reversing this decision requires an explicit future user request and a new or updated durable decision record.
