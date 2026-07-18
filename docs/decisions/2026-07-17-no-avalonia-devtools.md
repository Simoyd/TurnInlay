# No Avalonia Developer Tools

Date: 2026-07-17

Status: Accepted; supersedes `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md`

## Decision

Avalonia Developer Tools are not part of OpenCodeAvalonia. Product, sample, test, and tooling projects must not integrate or invoke:

- `AvaloniaUI.DiagnosticsSupport`;
- the `AvaloniaUI.DeveloperTools` global or local tool;
- legacy `Avalonia.Diagnostics`;
- `.WithDeveloperTools()`;
- `AttachDeveloperTools()` or `AttachDevTools()`.

Generic Avalonia documentation or MCP diagnostics-migration guidance does not override this repository decision. Agents must not install or restore Developer Tools while working in this repository.

## Rationale

Developer Tools are optional licensed runtime-inspection tooling analogous to Snoop. This repository's established validation paths use deterministic tests, Avalonia.Headless, Skia snapshots, Live Smoke rendering, and operator-owned manual checks instead. The temporary DEBUG-only integration produced no recorded validation value and an attempted duplicate attachment caused Debug startup to terminate before the sample window opened.

Removing the integration reduces dependencies and prevents optional operator tooling from affecting sample startup. It does not remove or weaken headless rendering, screenshot generation, UI snapshot galleries, Live Smoke, runtime diagnostics exports, or ordinary application behavior.

## Enforcement

- Root `AGENTS.md` carries the operational prohibition.
- A deterministic repository policy test scans product, sample, and tool sources for prohibited package and attachment terms.
- OpenCode configuration separately denies the diagnostics-migration MCP tool; that configuration is outside this repository change.
- Historical plans and decisions may retain clearly labeled evidence about the former integration.
