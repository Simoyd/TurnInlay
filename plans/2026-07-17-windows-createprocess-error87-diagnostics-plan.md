# Windows `CreateProcessW` Error 87 Diagnostics Plan

Date: 2026-07-17

Status: implementation and WSL validation complete; sanitized Windows operator evidence remains blocked

Owner workspace: retained task worktree `/home/operator/source/repos/worktrees/event-runtime-convergence-plan`

## Problem

Windows/current-RID built-in sidecar startup reaches the fail-closed Job Object launcher but fails before a child process exists:

- stage: `CreateProcessW`
- native error: `87` / `ERROR_INVALID_PARAMETER`
- selected sidecar: exact stamped `1.16.2-avalonia.dev`
- user-visible route: startup catalog failure is retained, then shown in the existing pane **Start** error dialog

The current exception displays the friendly app-local path, but not enough of the actual native call shape to distinguish the leading causes. This is a parent-process launch failure, not an `opencode.exe` crash.

## Goal

On `CreateProcessW` failure, enrich the existing bounded exception with a secret-safe diagnostic snapshot that is retained in the catalog failure and appears in the existing pane-start dialog. Do not add a new startup popup, automatic retry, ordinary-path fallback, containment bypass, raw dump requirement, or public API.

## Leading Hypotheses

1. The verified launch ticket supplies a `GetFinalPathNameByHandleW(..., VOLUME_NAME_GUID)` application path such as `\\?\Volume{...}\...\opencode.exe`, and Windows rejects that namespace in this `CreateProcessW` shape.
2. One of the three `PROC_THREAD_ATTRIBUTE_HANDLE_LIST` standard pipe handles is invalid or lacks `HANDLE_FLAG_INHERIT`; `UpdateProcThreadAttribute` accepts the list but `CreateProcessW` rejects it.
3. Less likely: unexpected `STARTUPINFOEX` size/flags, creation flags, working-directory shape, or malformed Unicode environment-block termination.

Missing file, bad image format, access denial, and sharing violation are lower-probability because their normal Win32 errors are 2/3, 193, 5, and 32 rather than 87.

## Implementation Outline

Primary surface: `src/OpenCodeAvalonia.Runtime/OpenCodeManagedSidecarProcessLauncher.cs`.

1. Build one immutable diagnostic snapshot after the launch ticket has produced the actual application name and after pipes, environment, handle list, and `STARTUPINFOEX` are prepared, immediately before `CreateProcessW`.
2. Capture `Marshal.GetLastPInvokeError()` immediately when `CreateProcessW` returns false, before any other native or diagnostic call, and pass the captured value into exception construction.
3. Classify rather than broadly disclose the actual application path:
   - source: verified ticket or ordinary path;
   - kind: volume-GUID, extended drive, drive-letter, UNC, or other;
   - total length and safe executable suffix only.
4. Record safe native-call facts:
   - command-line length and argument count, not contents;
   - working-directory kind, length, and existence, not an additional raw path;
   - `bInheritHandles` and creation flags in hex;
   - actual and expected `STARTUPINFOEX.cb`, `dwFlags`, attribute-list presence, handle count, and handle-list byte count;
   - process architecture and Windows version/build.
5. Before process creation, inspect stdin/stdout/stderr with `GetHandleInformation` and `GetFileType`. For each ordinal record only valid/invalid, inherit flag true/false/unknown, file type, and inspection error code. Do not persist raw handle values or pointers.
6. Record environment-block shape only: entry count, byte count, and verified terminal double NUL. Never record names or values.
7. Append one compact, bounded diagnostic block to the existing `CreateStartupException` message. Preserve the existing exception chain so `BuiltInSidecarStartupFailed` retains it and the pane-start dialog displays it.
8. Keep diagnostics observational and fail closed. Do not retry with `C:\...`, remove `EXTENDED_STARTUPINFO_PRESENT`, omit the handle allow-list, launch outside the Job Object, or run the candidate directly.

Illustrative shape:

```text
CreateProcess diagnostics: applicationSource=verified-ticket; applicationKind=volume-guid;
applicationLength=...; applicationSuffix=...\runtimes\win-x64\native\opencode.exe;
argumentCount=...; commandLineLength=...; currentDirectoryKind=drive-letter;
currentDirectoryExists=true; inheritHandles=true; creationFlags=0x08080404;
startupInfoSize=112; expectedStartupInfoSize=112; startupFlags=0x00000100;
attributeListPresent=true; handleListCount=3; handleListBytes=24;
stdin={valid=true,inherit=true,type=pipe}; stdout={...}; stderr={...};
environmentEntries=...; environmentBytes=...; environmentDoubleNull=true;
processArchitecture=x64; osBuild=...; nativeError=87.
```

## Tests And Validation

Automated, platform-neutral where practical:

1. Application-name classifier covers volume-GUID, extended drive, drive-letter, UNC, and malformed/other paths.
2. Formatter is deterministic, bounded, omission-based, and excludes raw command-line/environment contents, pointer/handle values, credentials, and full sensitive paths.
3. Failure exception uses the already captured native error and includes all available safe fields plus explicit `unknown`/inspection-error states.
4. Existing launch behavior, Job Object stages, and exception propagation remain unchanged.
5. Run focused Runtime launcher tests, `dotnet build OpenCodeAvalonia.sln -m:1`, the fast suite, and the matching `Risk=RuntimeSidecar` route.

Windows operator checkpoint:

1. Start the SampleHost through the normal Windows route.
2. Reproduce built-in Windows/local catalog startup failure.
3. Click pane **Start** and confirm the existing dialog contains the bounded diagnostic block.
4. Return only sanitized text; do not share a raw process dump or environment block.

## Implementation Result

- `WindowsJobContainedProcessHandle` now builds the bounded snapshot immediately before `CreateProcessW`, inspects each inherited standard handle with `GetHandleInformation` and `GetFileType`, and captures `Marshal.GetLastPInvokeError()` immediately when process creation fails.
- The snapshot stores path classifications, lengths, a restricted executable filename, structural launch facts, environment-block shape, process/OS shape, and handle inspection results. It never stores raw command arguments, environment names/values, handles, pointers, or full paths.
- The existing containment exception appends the formatted snapshot only for `CreateProcessW`; the existing retained catalog failure and pane-start dialog propagation remain unchanged. No retry or containment bypass was added.
- Focused diagnostics tests passed 11/11; focused launcher coverage passed 53/53; the solution build passed with 0 warnings/errors; the fast suite passed 2,358 with 4 Windows-only skips; the final `Risk=RuntimeSidecar` rerun passed 64/64.
- The first `Risk=RuntimeSidecar` run passed 63/64 but timed out waiting for the fake provider's expected request in `CustomSidecarArtifactSessionRunnerStartsSubmitsStreamsAndDisposesWithFakeProvider`. The exact test rerun passed 1/1, then the complete risk group passed 64/64 without product changes.

## Interpretation Gate

- Volume-GUID application kind plus three valid inheritable pipe handles makes application namespace the leading root cause.
- Any invalid/non-inheritable standard handle makes the inherited-handle allow-list the leading root cause.
- A size/flag/environment mismatch identifies that specific parameter family.
- If every captured field is valid and error 87 remains, stop. A separate Windows-only minimal A/B harness may then be planned; do not add a production fallback in this work unit.

## Flat Done Ledger

- [x] Capture the observed failure and ranked hypotheses without inspecting a raw dump.
- [x] Freeze the secret-safe diagnostic fields and no-fallback boundary.
- [x] Record the existing pane-start-dialog propagation route.
- [x] Add this durable implementation handoff and route it from `plans/README.md`.
- [x] Implement the bounded diagnostic snapshot and immediate native-error capture.
- [x] Add deterministic formatter/classifier/exception tests.
- [x] Run focused, fast, build, and `Risk=RuntimeSidecar` validation.
- [ ] Obtain sanitized Windows pane-start-dialog evidence and classify the root-cause family.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Why unavailable in this WSL session | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- |
| Windows `CreateProcessW` reproduction | Actual native parameter rejection and dialog propagation | Windows launch is operator-owned; WSL-to-Windows interop is prohibited | None; source tests are supplemental only | Blocked on operator validation | Reproduce through the normal Windows SampleHost route and return only the sanitized pane-start diagnostic text |
| Raw process dump | Potential post-hoc native state | Dumps may contain credentials, prompts, workspace data, and environment values; a post-error dump is also low-value | Do not collect/share by default | Not required | Use the bounded dialog output first; consider a private full dump only if diagnostics remain inconclusive |
| Diagnostic fallback launch | Temptation to retry an ordinary path or disable containment | It would violate immutable-launch and fail-closed containment authority | Rejected | Closed | Diagnose only; plan a separate secure fix after the parameter family is known |

Implementation completion must not claim Windows root cause or launch success until sanitized operator evidence is returned.
