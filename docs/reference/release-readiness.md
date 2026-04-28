# Release Readiness

This note records the current pre-release packaging and validation stance.

## Current Package Scope
- Product assemblies under `src/` are packable with shared pre-release metadata from `Directory.Build.props`.
- The sample host is intentionally not packable; it remains a debug-container starter and manual smoke path.
- Packages include the root `README.md` and `NOTICE` for context and upstream attribution.

## CI
- `.github/workflows/ci.yml` runs restore, Release build, fast tests, and product pack smoke on Windows.
- Slow risk groups, live custom-sidecar proof, and multi-platform/manual sample smoke are not part of this first CI workflow.

## Runtime Sidecar Stance
- NuGet packages do not bundle a runtime sidecar yet.
- Built-in startup requires a custom `1.14.24-avalonia.*` sidecar supplied through the supported app-local or override path.
- Official OpenCode sidecars, old official runtime caches, and ambient `PATH` executables are rejected as fallbacks.
- Published multi-RID custom sidecar release, checksum/signature policy, and release cache/download identity remain incomplete.

## Required Before Stronger Release Claims
- Successful local `dotnet build OpenCodeAvalonia.sln`.
- Successful local `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Successful local `dotnet pack OpenCodeAvalonia.sln -c Release` without sample packages.
- Targeted slow/risk tests for touched runtime/control areas.
- Live current-RID custom sidecar proof for any runtime route/event claim.
- Published multi-RID custom sidecar artifacts and integrity policy before downstream release-sidecar claims.
