# Windows `CreateProcessW` Error 87 Diagnostics Plan

Date: 2026-07-17

Status: root-cause repair hardened and automated validation complete; corrected Windows operator proof remains blocked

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

## Root-Cause Repair

The sanitized Windows evidence showed a verified-ticket volume-GUID application path while every captured handle, `STARTUPINFOEX`, attribute-list, environment-block, current-directory, and creation-flag fact was internally valid. Independent specialist reviews converged on the volume-GUID process-module namespace as the leading cause of error 87, while retaining Windows execution as the required confirmation.

The repair does not retry or return to an unbound resolver pathname. The Windows ticket now:

1. derives the local DOS path from the already verified executable handle;
2. accepts only a normal local drive path shorter than `MAX_PATH`;
3. separately opens and retains every non-reparse component of that launch namespace;
4. reopens the launch executable and requires its volume/file identity to match the verified handle; and
5. creates the process suspended and asks Windows whether its actual image section maps the retained verified launch handle;
6. terminates on mismatch before Job assignment or resume, while interactive launch uses the same suspended check; and
7. retains the launch namespace/file handles through the complete validation boundary.

Volume-GUID, UNC, device, relative, and overlong application names fail closed before invocation. The runtime performs one launch attempt only.

Independent review identified that pre-call same-file identity alone does not defeat Windows POSIX target replacement: an existing pathname can be replaced while old handles continue to identify the prior file. The final repair therefore uses `NtQueryInformationProcess(ProcessImageFileMapping)` on the suspended child to require that Windows created the process from the retained verified file handle. Any replacement or DOS-alias redirection to different bytes produces a mismatch and termination before user code can run.

Final repair validation passed: combined launcher/diagnostics/ticket coverage 76/76, solution build with 0 warnings/errors, fast suite 2,371 with 4 Windows-only skips, and `Risk=RuntimeSidecar` 64/64. An earlier pre-hardening risk-group run passed 63/64 but the active-run follow-up smoke observed `Ready` before submitting its follow-up; the exact test rerun passed 1/1 and the complete group passed 64/64 before the final candidate, whose own risk-group run then passed 64/64 directly.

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
- [x] Obtain sanitized Windows pane-start-dialog evidence and classify the leading root-cause family.
- [x] Replace the volume-GUID process-module path with one handle-derived, identity-bound local DOS path without adding a fallback.
- [x] Validate the suspended process image against the retained verified file before any thread resumes.
- [ ] Prove corrected Windows catalog and pane startup through the normal operator route.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Why unavailable in this WSL session | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- |
| Corrected Windows `CreateProcessW` launch | Actual process-compatible path acceptance, containment, catalog load, and pane startup | Windows launch is operator-owned; WSL-to-Windows interop is prohibited | None; source tests are supplemental only | Blocked on operator validation | Run the corrected build through the normal Windows SampleHost route and report whether catalog/pane startup succeeds; return sanitized diagnostics only if it fails |
| Raw process dump | Potential post-hoc native state | Dumps may contain credentials, prompts, workspace data, and environment values; a post-error dump is also low-value | Do not collect/share by default | Not required | Use the bounded dialog output first; consider a private full dump only if diagnostics remain inconclusive |
| Diagnostic fallback launch | Temptation to retry an ordinary path or disable containment | It would violate immutable-launch and fail-closed containment authority | Rejected | Closed | Diagnose only; plan a separate secure fix after the parameter family is known |

Implementation completion must not claim Windows root cause or launch success until sanitized operator evidence is returned.
