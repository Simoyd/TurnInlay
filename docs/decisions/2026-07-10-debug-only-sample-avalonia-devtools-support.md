# Debug-Only Sample Avalonia DevTools Support

Date: 2026-07-10

Status: Accepted; supersedes `docs/decisions/2026-05-21-no-avalonia-devtools-support.md` for the two executable samples only.

## Decision

`samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost` may use Avalonia DevTools only through:

- a Debug-only `AvaloniaUI.DiagnosticsSupport` package reference with `PrivateAssets="all"` so it remains private to the executable sample;
- exactly one DEBUG-only `this.AttachDeveloperTools()` call after `AvaloniaXamlLoader.Load(this)`; and
- the operator-installed `AvaloniaUI.DeveloperTools` global tool.

Do not call `.WithDeveloperTools()`. In `AvaloniaUI.DiagnosticsSupport` 2.2.3 it is an alternative wrapper that attaches during `AfterSetup`; combining it with `AttachDeveloperTools()` deterministically attempts a second unsupported attachment, and leaving it unguarded also attaches in Release.

## Scope

This exception applies only to direct Debug builds of the DebugHost and ZellijSampleHost executable sample projects. `PrivateAssets="all"` keeps their package private, but test isolation must not depend on alternate global properties for those same project identities: NuGet restore deduplicates by project path, and shared `obj`/`bin` roots allow one variant to overwrite another. Each host test project therefore references a distinct project under `tests/OpenCodeAvalonia.<Host>.TestReference/`. Those projects import narrow shared sample metadata, explicitly link the sample directory's top-level C# and AXAML without copying it, preserve the original assembly/root namespace and resource identity, and permanently omit DevTools and sidecar staging. Their separate project directories provide natural restore/intermediate/output isolation. Direct executable projects keep configuration-specific restore extensions under `obj/<effective-configuration>/`; the early effective configuration is `Debug` when `Configuration` is still empty. Keeping only the executable csproj in each sample directory preserves canonical directory-form `dotnet run --project samples/OpenCodeAvalonia.<Host>` selection. Do not add DevTools support to `src/`, tests, tools, `OpenCodeAvalonia.SampleHostCommon`, test-reference projects, or other projects. Release builds must not reference the diagnostics-support package or execute an attachment hook. Legacy `Avalonia.Diagnostics`, `AttachDevTools()`, shims, reflection guards, swallowed duplicate-attachment exceptions, and dead second calls remain rejected.

## Consequences

- The migration recipe's literal requirement to combine `.WithDeveloperTools()` and `AttachDeveloperTools()` is incompatible with the actual 2.2.3 API; the single DEBUG `AttachDeveloperTools()` path is canonical here.
- The two test-reference projects are non-product build plumbing under `tests/`, not executable sample variants or new supported surfaces; they link source/resources rather than copying or forking them.
- The global tool remains operator-installed and is not installed or managed by repository automation.
- Headless tests, snapshot tooling, existing diagnostics exports, and explicitly authorized manual validation remain the normal automated/manual proof routes.
