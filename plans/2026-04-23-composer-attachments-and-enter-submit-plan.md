# 2026-04-23 Composer Attachments And Enter Submit Plan

## Status
Completed

## Goal
Let operators paste files and images into the `OpenCodeControl` prompt composer, submit the prompt with plain Enter, and insert a newline with Shift+Enter or Control+Enter.

## Current Findings
- The existing composer is a plain Avalonia `TextBox` with `AcceptsReturn="True"` and a tunnel `KeyDown` handler that submits only on Control+Enter.
- The current normalized session contract only submits a single text string.
- Upstream OpenCode `prompt_async` already accepts prompt `parts` containing a required text part plus optional file parts shaped as `{ type: "file", mime, filename, url }`.
- Upstream handles local `file://` prompt parts by invoking the read path, handles directories with `application/x-directory`, and handles clipboard images or non-local content through `data:` URLs.

## Decisions
- Keep `IOpenCodeSession.SubmitAsync(string)` intact for compatibility with host-provided advanced sessions.
- Add an optional prompt-submission extension interface for sessions that support attachments.
- The built-in runtime will implement the extension and translate normalized attachments to upstream file prompt parts.
- The control composer will own local attachment presentation state and clear it only after a successful submit.
- Pasted local files/folders will be sent as `file://` parts when Avalonia exposes a local file URI.
- Pasted clipboard bitmaps will be encoded as PNG `data:` parts.
- Plain text paste remains normal text insertion when no files or bitmap are present.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: composer/runtime/upstream research | deliverable: identify current key/paste path and upstream prompt schema | verification: code inspection | blocker: none | done-when: implementation shape is grounded in current repo and upstream release
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Core` | deliverable: normalized prompt attachment/submission extension contracts | verification: compile/tests | blocker: none | done-when: attachment-capable sessions can receive structured prompt submissions without breaking base sessions
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Runtime` | deliverable: runtime maps text plus file/image attachments to upstream `prompt_async.parts` | verification: runtime unit test inspects request JSON | blocker: none | done-when: `file` parts include `mime`, `filename`, and `url`
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: composer paste handling, attachment chips, submit/newline key behavior | verification: control tests and build | blocker: none | done-when: Enter submits and Shift/Ctrl+Enter insert newlines
- [x] status: done | owner: root implementation agent | file scope: docs/tests | deliverable: durable docs and regression tests | verification: `dotnet build` and `dotnet test` | blocker: none | done-when: contract docs match live behavior

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Residual Risks To Check
- Avalonia clipboard support for image/file formats is platform-specific; the control should degrade to normal text paste when the platform does not expose file or bitmap data.
- Attachment chips are intentionally lightweight; rich image preview remains outside this slice unless required later.
