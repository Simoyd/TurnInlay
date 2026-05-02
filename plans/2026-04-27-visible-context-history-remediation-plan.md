# Visible Context History Remediation Plan

Date: 2026-04-27

## Supersession Note
This plan is historical for runtime policy. Its official packaged-sidecar validation language is superseded by the custom-sidecar-only policy in `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` and the first-RC current-RID sidecar scope in `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.

Visible context remains the supported sample/debug direction, but current proof must use the validated custom sidecar path, not official `anomalyco/opencode` binaries, old official runtime caches, or ambient `PATH` executables. Treat official-sidecar and runtime-cache matrices later in this historical plan as obsolete evidence unless a current decision or gap ledger explicitly revalidates them. The later Wave 3 sidecar test cleanup also removed `OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT` setup/assertions from runtime smoke tests because the current resolver no longer reads that variable.

## Status
- Status: implemented, validated, and landed on `origin/dev`
- Owner: completed visible-context implementation thread; current investigation only updates the record after the later audit refresh
- Scope: replace the overcomplicated hidden/provider-only staged-context direction with visible normal conversation/history context injection for the sample/debug context button

## Latest Review Update
Review on 2026-04-27 after commit `5179e64` found:

- Landed: `OpenCodeVisibleContext`, `IOpenCodeVisibleContextSession`, `OpenCodeControl.AppendVisibleContextAsync(...)`, runtime `AppendVisibleContextAsync(...)`, sample-host button text/handler changes, fake-server runtime tests, sample-host tests, and docs describing visible context history.
- Landed upstream/source shape: parent gitlink points `upstream/opencode` at `5a259e60eb`, whose pushed fork branch records the generic visible-history route `POST /session/{sessionID}/context/history` backed by server-side `PromptInput.noReply`.
- Superseded by final implementation update below: the visible-context sample path no longer uses fork-only `/context/history`, so the lack of that route in official `anomalyco/opencode` `v1.14.24` is not a blocker.
- Superseded by final implementation update below and later sidecar policy: live provider-capture validation in that pass proved appended visible context reached the next model request through the then-current packaged sidecar path; current proof must use the custom sidecar path.
- Superseded by final implementation update below: current default packaged sidecar behavior is successful for the no-reply message append path and remains fail-closed only if that official route is missing or rejected.

Targeted validation rerun during this review:

- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "AppendVisibleContextCreatesSessionAndDoesNotSubmitAssistantPrompt|AppendVisibleContextFailsClosedWhenRuntimeRouteIsMissing"`: passed, 2 tests.
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostAppendsVisibleContextWithoutSubmittingPromptOrEditingComposer|SampleHostReportsUnsupportedVisibleContextWithoutSubmittingPrompt"`: first parallel attempt failed with a transient build file lock from concurrent test compilation; rerun passed, 2 tests.

The review gaps above are retained as historical audit evidence only. The final implementation update and validation results below close them through the official no-reply message route.

## Historical Final Implementation Update
At the time this plan landed, the remaining runtime availability gap was closed by switching the built-in visible-context adapter away from the fork-only `POST /session/{sessionID}/context/history` route and onto OpenCode `v1.14.24` `POST /session/{sessionID}/message` behavior with `PromptInput.noReply = true`. Current runtime proof must be reinterpreted through the custom-sidecar-only policy described in the supersession note above.

Historical note: this paragraph originally described the then-supported packaged runtime path. The current built-in resolver is custom-sidecar-only and rejects official `anomalyco/opencode` binaries, old official caches, and ambient `PATH` executables. Visible context still uses the normal no-reply message behavior through the selected custom sidecar path; optional provider-only staged context, fork-only `/context/history`, compaction recall, compaction replay metadata, and event filtering remain separate advanced/fork seams.

Live provider-capture validation now proves the acceptance path against the same packaged sidecar launch path used by the product runtime: appending visible context creates no provider request, creates a visible user/history transcript message, and the next manual prompt sends both the generated context sentinel and visible prompt to the provider as ordinary prior history/context.

## Corrected Requirement
The sample/debug context helper should add generated fake context as normal conversation/history context, not as hidden provider-only staged context.

Concrete behavior:

- The button generates the requested fake context payload.
- The button does not edit the composer draft.
- The button does not submit the operator's next prompt.
- The button does not start an assistant run by itself.
- The generated context appears in the scrollable transcript/history as real context, with compact/collapsed presentation allowed for huge payloads.
- The user then types and sends a normal prompt.
- The next normal LLM request includes the generated context as ordinary prior conversation/history context.
- After that, inclusion follows normal OpenCode history, truncation, and compaction behavior unless a later requirement says to make the fixture one-shot.

This is intentionally not the previous provider-only staged-context requirement. The generated bytes may go to the LLM provider on the next normal prompt because that is what real model context means.

## What Went Wrong
Three investigations on 2026-04-27 found the same drift:

- The 2026-04-26 fake-compaction path was rightly rejected because it fabricated runtime facts.
- The 2026-04-26 composer byte-staging path was rightly rejected because it typed huge payloads into the prompt editor.
- The 2026-04-27 staged-context route overcorrected by interpreting "not in the composer" as "provider-only hidden side channel that is not transcript/history".
- The sidecar artifact work then became necessary only because that overcorrection depended on a fork-only upstream `/context/stage` route.

Locked constraints that remain valid:

- Do not mutate the composer.
- Do not submit the operator's next prompt from the button.
- Do not fabricate diagnostics, compaction markers, `Working`, or `Compacted` facts.
- Keep transcript truthfulness: if generated context affects the next model request as history, it must be represented as real visible session history.
- Keep sample generation in `samples/` and reusable contracts/runtime behavior in `src/`.
- Apply the upstream runtime artifact intake gate only if this corrected implementation truly requires a new upstream route or changed sidecar artifact.

Superseded assumptions for this feature:

- It does not need provider-only hidden staging.
- It does not need footer-only pending staged status as the main UX.
- It does not need a route-containing staged-context sidecar if existing supported OpenCode APIs can append visible history without running the model.
- It should not be treated as one-shot unless explicitly re-required; normal history may continue to be included until normal runtime compaction/truncation changes it.

## Final Implementation Path
Use the official OpenCode prompt/message path to add a visible user/history message without requesting an assistant response.

The implementation now:

- Calls `POST /session/{sessionID}/message` with no-reply behavior through the supported runtime path for the era being validated.
- Sends normal text parts plus an upstream-compatible generated `messageID` and `noReply = true`.
- Preserves safe metadata identifying host visible context (`source = host_visible_context`, `label = ...`) so the control can render large generated context compactly without inventing diagnostics or compaction facts.
- Merges the returned user message into normalized transcript state so generated context appears in scrollback immediately.
- Does not call the fork-only `/session/{sessionID}/context/stage` or `/session/{sessionID}/context/history` routes for the sample/debug context helper.
- Marks visible-context support unavailable only if the official message route is missing or rejected, which would also indicate an unsupported runtime artifact for the pinned product path.

Historical note: no new sidecar artifact was required for this feature in that landed pass because the then-tested OpenCode message route accepted `PromptInput.noReply`. Current product proof must still use the custom sidecar path.

## Source Vs Artifact Matrix
| Item | Final value |
| --- | --- |
| Upstream source commit and base | Parent repo still records `upstream/opencode` at `5a259e60eb` on `avalonia/staged-context-v1.14.24`, based on official `v1.14.24`; visible-context sample completion no longer depends on that fork-only route |
| Official packaged source of truth | Official OpenCode `v1.14.24` commit `da6683fed` includes `PromptInput.noReply` and `POST /session/{sessionID}/message` accepting `PromptInput` without omitting `noReply` |
| Parent gitlink | Unchanged at `5a259e60eb`; no new upstream source commit required |
| Resolver release repository/tag | Historical value: `anomalyco/opencode` `v1.14.24` through the then-current resolver; current built-in resolver policy is custom-sidecar-only |
| Supported sidecar artifact contains required seam | Historical value: live validation used the then-current runtime-owned cached official packaged sidecar; current proof must use the selected custom sidecar path |
| Runtime cache/app-local behavior | Normal resolver order remains override, app-local `runtimes/<rid>/native`, then runtime-owned cache under `OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT` or local app data; validation forced a temporary runtime cache and disabled dev-source launch |
| Capability gate or unsupported behavior | `AppendVisibleContextAsync` fails closed with `NotSupportedException` if the official message route is missing; no fallback to hidden staging, composer mutation, or fake transcript facts |
| Live validation command | `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedPackagedRuntimeAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt"` |

## Product/Contract Shape
Prefer a new clearly named normalized contract over reusing provider-only staged-context names:

- `OpenCodeVisibleContext` with text, optional label, agent, model, and variant.
- `IOpenCodeVisibleContextSession.AppendVisibleContextAsync(...)` as the optional session interface.
- `OpenCodeControl.AppendVisibleContextAsync(...)` as the host/control method.

Keep `StageContextAsync(OpenCodeStagedContext)` only if it remains useful as an experimental fork-only provider-staging seam. It must not be the sample/debug fake-context button path, and docs must stop presenting it as the intended implementation for the user's context button.

## Runtime Plan
1. Verify the default supported sidecar behavior for `noReply` using a focused live or fake-server test that inspects the request body and resulting message list.
2. Implement a runtime method that creates/attaches an active session, posts a no-reply prompt containing the generated context, and refreshes transcript state.
3. Do not call `TrackSubmittedPromptMessage` for the context-only append unless work-boundary behavior requires it; this should not become a prompt-to-assistant work span.
4. Ensure no provider request is made when the context button itself is clicked.
5. Ensure the next normal prompt includes the generated context in provider-capture validation.
6. Let later prompts follow normal OpenCode history behavior.

## Control Plan
1. Add a public control method for visible context-history append.
2. Require idle/ready state using the same submission gates where appropriate.
3. Do not touch `_composerTextBox`.
4. Do not raise `PromptSubmitted` for the context-only append.
5. Refresh/sync transcript through the normal session `Changed` path.
6. If large generated context messages create unacceptable rendering cost, add the smallest transcript presentation rule for generated large-context entries: compact row by default, expandable/copyable detail, no fake compaction or diagnostics.

## Sample Host Plan
1. Rename the button away from hidden/provider-only language, for example `Inject fake context` or `Add context fixture`.
2. Generate the payload in the sample host as it does today.
3. Call the new control method instead of `StageContextAsync`.
4. Keep composer focus after success.
5. Status/debug text should say the context was added to conversation history and no assistant run was started.
6. Remove unsupported-sidecar messaging from this sample path if no fork-only route is used.

## Transcript And UX Plan
The injected context should be visible in the scrollable view because it is normal history/context.

Minimum acceptable display:

- A user/history transcript item labeled as generated context, such as `Generated context fixture - 800 KB`.
- Payload visibility can be collapsed by default for density/performance.
- The UI must honestly indicate real generated context exists; it must not pretend this is diagnostics or compaction.
- The next user prompt remains a separate normal user transcript item.

If first-pass implementation uses a plain normal user text message without special collapse, document any performance limit and keep the sample default small enough to avoid freezing the control. Do not solve the sidecar problem to avoid a presentation problem.

## Validation Plan
Minimum tests before clean completion wording:

- Runtime/fake-server test: context append posts the intended no-reply visible-history body and does not call `/context/stage`.
- Runtime or live sidecar test: clicking/adding context creates a visible session message without provider request.
- Control test: context append does not mutate composer and does not raise `PromptSubmitted`.
- Sample-host test: button adds visible context/history and keeps composer unchanged/focused.
- Provider-capture test: after a later normal prompt, provider request contains both the generated context sentinel and the visible user prompt.
- Negative assertion: provider-capture server receives no request at button-click/context-append time.
- Negative assertion: no fake diagnostics, compaction markers, `Working`, or `Compacted` facts are created by the button.
- Standard validation: `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- If a new upstream route or changed sidecar is required, also run the relevant `Risk=RuntimeSidecar` default-path validation under `docs/playbooks/test-selection.md`.

Historical additional validation that was required after the initial `5179e64` implementation and is now recorded as passed in final validation results below:

- Live packaged runtime validation for official `POST /session/{sessionID}/message` with `PromptInput.noReply = true` through the same launch path the sample host/control will use.
- Provider-capture validation showing no provider request occurs on append, then the generated context sentinel and the later visible prompt both appear in the next provider request.
- A default-path or explicitly documented supported-artifact proof; `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` alone is not enough unless the final supported claim is explicitly an override-artifact claim.

## Docs To Update During Implementation
- `docs/reference/control-contract.md`: introduce the visible context-history contract and mark provider-only `StageContextAsync` as not the sample context button path.
- `docs/architecture/current-state.md`: replace hidden/provider-only sample-host truth with visible history-context truth after implementation.
- `docs/architecture/repo-map.md`: update plan references and sample/runtime descriptions.
- `AGENTS.md`: update current repo truth so future agents do not route this feature back to staged provider-only sidecar work.
- Historical plans may keep their records, but add supersession notes to the main misleading ones if touched: `2026-04-26-context-byte-staging-plan.md`, `2026-04-27-staged-context-runtime-seam-plan.md`, `2026-04-27-context-byte-injection-real-implementation-plan.md`, and `2026-04-27-staged-context-sidecar-completion-plan.md`.

## Done Ledger
| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | implementation agent | upstream/default runtime behavior | Historical finding: identified the smallest required route from the then-current sidecar behavior | upstream source tests and fake-server proof | packaged artifact not updated in this pass | route decision is evidence-backed and fail-closed |
| completed | implementation agent | `src/OpenCodeAvalonia.Core` | Added visible context-history contract names | targeted .NET compile/tests | none | no provider-only naming in new path |
| completed | implementation agent | `src/OpenCodeAvalonia.Runtime` | Append generated context as visible history without assistant run | targeted runtime tests | route-containing artifact needed for live packaged proof | transcript message appears in fake-server proof, no prompt route call |
| completed | implementation agent | `src/OpenCodeAvalonia.Controls` | Public control method and transcript sync behavior | targeted sample/control path tests | none | composer unchanged, no prompt event |
| completed | implementation agent | `samples/OpenCodeAvalonia.SampleHost` | Renamed/reworked button to append visible context/history | targeted sample-host tests | unsupported official sidecar fails closed | visible context method called, focus preserved |
| completed | implementation agent | runtime/live validation | Historical proof: no provider request on append and next normal prompt sent injected context as history through the then-current packaged runtime | live packaged-sidecar provider-capture test passed | none | current proof must be revalidated through the custom sidecar path before release claims |
| completed | implementation agent | default runtime availability | Historical proof: visible context history worked in the then-current normal sample host/control path | no-reply message route proof and `Risk=RuntimeSidecar` passed at the time | none | current launch path is custom-sidecar-only |
| completed | implementation agent | `src/OpenCodeAvalonia.Controls` | Compact large generated visible-context transcript presentation | targeted control rendering test passed | none | large generated context renders as compact inspectable disclosure, not fake diagnostics/compaction/working rows |
| completed | implementation agent | docs/plans | Replace provider-only sidecar direction for this feature | doc diff review | none | future agents see corrected requirement |
| completed | implementation agent | parent repo | Validate and commit implementation to `origin/dev` | `5179e64`, targeted runtime/sample tests, packaged-sidecar provider-capture proof, build, fast suite, and `Risk=RuntimeSidecar` validation | none | task branch implementation landed on `origin/dev` with provider proof complete for the visible-context sample path |

## Final Validation Results
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "AppendVisibleContextCreatesSessionAndDoesNotSubmitAssistantPrompt|AppendVisibleContextFailsClosedWhenRuntimeRouteIsMissing"`: passed, 2 tests.
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostAppendsVisibleContextWithoutSubmittingPromptOrEditingComposer|SampleHostReportsUnsupportedVisibleContextWithoutSubmittingPrompt"`: passed, 2 tests after serial rerun; the first parallel attempt hit the known build file-lock condition.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~LargeGeneratedVisibleContextRendersAsCompactInspectableBlock"`: passed, 1 test after serial rerun; the first parallel attempt hit the same build file-lock condition.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedPackagedRuntimeAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt"`: passed, 1 live packaged-sidecar provider-capture test.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"`: initial run failed only because two older staged-context override tests required `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; those optional override tests now return early when no override artifact is configured, and rerun passed, 5 tests.
- `dotnet build OpenCodeAvalonia.sln`: passed with 0 warnings/errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 221 tests.

## Remaining Limitations
- Provider-only `StageContextAsync`, fork-only `/context/history`, and compaction recall remain separate advanced/source-artifact seams and still require a route-containing dev-source or override artifact when used.
- The official visible-context path relies on upstream `PromptInput.noReply` on `POST /session/{sessionID}/message`; if a future sidecar removes or rejects that field, OpenCodeAvalonia must fail closed rather than falling back to composer mutation or hidden staging.
- Large generated context is compacted only at presentation level as an honest generated-context disclosure row. It is not a runtime compaction marker, does not create `Working`/`Compacted` facts, and does not alter provider history behavior.

## Superseded Dispatch Prompt
This prompt is retained as historical handoff text from before the final implementation update. Do not use it as current dispatch authority unless a future review reopens visible-context implementation work.

```text
Read AGENTS.md first and follow the worktree-first workflow. Create or use this thread's exclusive OpenCodeAvalonia task worktree under C:\Users\operator\source\repos\worktrees from latest origin/dev; do not edit the protected root checkout, another worktree, main, or dev.

The previous staged/provider-only sidecar direction for the sample context button is superseded. Continue from origin/dev after commit 5179e64, where the visible-context contract/runtime/control/sample seams are already landed. Your job is to close the remaining acceptance gap recorded in plans/2026-04-27-visible-context-history-remediation-plan.md.

Read these authorities before changing code:
- AGENTS.md
- docs/architecture/current-state.md
- docs/reference/control-contract.md
- docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md
- docs/playbooks/test-selection.md
- plans/2026-04-27-visible-context-history-remediation-plan.md
- plans/2026-04-27-context-byte-injection-real-implementation-plan.md
- plans/2026-04-27-staged-context-sidecar-completion-plan.md

Implement the remaining work end-to-end:
- Confirm the current landed visible-context implementation still uses OpenCodeVisibleContext, IOpenCodeVisibleContextSession, OpenCodeControl.AppendVisibleContextAsync, and the sample button path; do not route the button back to provider-only /context/stage.
- Close the runtime availability gap. Either make POST /session/{sessionID}/context/history available through the supported normal runtime path, or prove and switch to an existing official sidecar route that appends visible no-reply history without starting an assistant run.
- If you use a fork-only route, satisfy the upstream runtime artifact intake gate: record upstream commit, parent gitlink, sidecar artifact provenance, runtime cache/app-local behavior, and live validation through the same launch path the sample host/control uses.
- Add live provider-capture validation for visible context history: appending context must create no provider request, and the next manual prompt must send both the generated context sentinel and visible prompt to the provider as ordinary history/context.
- Keep or strengthen tests proving no composer mutation, no PromptSubmitted event for append, visible transcript/history item creation, route-missing fail-closed behavior, and no fake diagnostics/compaction/Working/Compacted facts.
- Review large visible context rendering. If large appended text hurts transcript performance, add a compact generated-context transcript presentation that remains honest and inspectable without using fake compaction semantics.
- Update docs and this plan with the final status, validation results, and any remaining limitations.
- Validate with targeted runtime/control/sample tests, provider-capture proof, dotnet build OpenCodeAvalonia.sln, and dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow". Run relevant Risk=RuntimeSidecar validation when artifact/runtime launch behavior changes.
- Commit the completed parent repo work locally to the task branch. Do not push unless explicitly asked.

Completion gate: do not say complete, done, no problems, or equivalent unless the button creates visible normal context/history without touching the composer or starting a run, the chosen supported runtime path actually accepts that append, and the next manual prompt sends that context to the provider as ordinary history. If this cannot be proven, report Incomplete or Blocked with exact remaining work.
```
