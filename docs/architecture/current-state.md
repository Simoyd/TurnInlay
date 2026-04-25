# Current State

Last updated: 2026-04-25

This note is the shortest durable answer to "what is true right now?"

## Live Repo Truth
- The repo started empty and is now bootstrapped with docs, planning, and Codex-facing agent setup.
- The repo is now a local git repository.
- `AGENTS.md` is the canonical base file and the core starting point for agents.
- Normal write work now requires one assigned exclusive task worktree per agent thread. A thread reuses its existing task worktree for follow-up work, does not create additional worktrees in that same thread, and does not share another thread's worktree; separate workspace ownership requires a separate user-created context with its own worktree.
- `.github/copilot-instructions.md` points Copilot/Codex back to `AGENTS.md` instead of duplicating policy.
- A custom agent catalog now exists under `.github/agents/` for the six product-planning lanes this repo cares about most.
- The main product boundary is now locked as a control-first ADE framework foundation: the reusable Avalonia control is the anchor artifact, the reusable runtime/contracts are part of the supported foundation, and the reference starter path remains secondary.
- The repo philosophy is now explicitly locked against shipping one final canonical ADE product or forcing one supported ADE shell shape.
- ADE composition is treated as host-owned and business-specific rather than as a product contract this repo should define.
- Common ADE fundamentals such as runtime startup, streaming session UX, approvals/questions, restore mechanics, and host hookup seams are now treated as framework concerns inside the supported foundation.
- CLI clients, individual agents, and orchestration loops are treated as black-box backends behind narrow control-facing adapters.
- Embedded editor, browser, and viewer surfaces are now explicitly outside the supported control boundary.
- The contract direction now favors host-hookup methods, callbacks, and event subscriptions so custom ADEs can wire behavior around the control later.
- The sample host direction is to delegate URL and file opens to the operating system instead of embedding those surfaces.
- The upstream strategy is now explicitly minimal-refactor and merge-friendly: prefer additive generic hooks over invasive OpenCode rewrites.
- Current adapter planning now allows a small early generic upstream seam set if it materially improves the runtime, restore, or packaging path for the supported integration.
- The currently preferred early seam areas are programmatic startup, snapshot import or export, richer session events, approval hooks, and model or metadata access; host tool override/control hooks remain deferred for v1.
- The active plan required an upstream investigation pass, and that pass is now complete.
- A forked upstream research repo is attached locally as `upstream/opencode`, pointing at `Simoyd/opencode` and tracking upstream `anomalyco/opencode`.
- The local `upstream/opencode` checkout is currently parked at detached release commit `da6683fed` for OpenCode `1.14.24`.
- The upstream investigation found that OpenCode already exposes strong reusable seams through its server, SSE event bus, and generated JS SDK, while the app and desktop packages are whole-shell surfaces rather than embeddable components.
- The investigation also found rich existing UI capabilities upstream for model selection, variants, markdown, thinking, compaction, theme tokens, and shell-level file or link opens.
- Transcript virtualization does not appear to be a first-class upstream message-list abstraction yet, so the Avalonia control should own its own performance strategy on top of upstream message and event data.
- Any new upstream CLI or runtime seams should stay platform-neutral so future non-Avalonia controls could reuse them.
- `OpenCodeAvalonia.sln` now exists at the repo root.
- The repo root now includes an MIT `LICENSE`.
- The repo root now also includes a `NOTICE` file for upstream OpenCode attribution.
- Remote `dev` (`origin/dev`) is now the integration authority: task worktrees branch from fetched `origin/dev` under `C:\Users\operator\source\repos\worktrees`, task branches are committed locally by default and not pushed by default, authorized merge-to-dev work fast-forward-pushes the finalized task branch to remote `dev`, reviews and fast-forwards the protected root checkout only when clean/local-`dev`/ancestral, then removes the completed task worktree and prunes stale worktree metadata. A bare `push it` request after a task-branch commit means run that normal merge-to-`origin/dev` procedure; pushing the task branch itself requires an explicit request to push that specific branch. Worktree cleanup is not automatic for non-`origin/dev` handoffs.
- Normal write tasks now end with a local task-branch commit after validation; agents must not leave completed write work only in a task worktree. The main git guardrails are to keep writes out of the protected root checkout and to avoid remote pushes or merges without explicit authorization.
- Upstream OpenCode update requests now have an explicit two-workspace policy: the OpenCodeAvalonia task worktree owns coordination, docs, plans, and the required parent task-branch commit, while the `upstream/opencode` submodule checkout initialized inside that task worktree owns any upstream source edit and upstream commit. Pointer-only upstream updates still require a parent repo gitlink commit; upstream source edits require the upstream commit first and then the parent repo gitlink/docs commit.
- Branch/worktree closeout responses must end with one single-sentence final state line that says the quality/state and where the work lives now, so truncated clients can show whether work is committed locally, pushed to `origin/dev`, blocked, incomplete, or waiting on the user.
- `README.md` is now aligned with current implementation truth and positions the project publicly as a control-first ADE framework foundation.
- `README.md` now also includes a top-level disclaimer clarifying that OpenCodeAvalonia is an independent fork/framework and is not affiliated with or endorsed by the OpenCode team.
- A six-lane cold-start market/discoverability review was completed to study how an unknowing AI researcher searches this category; the README now incorporates stronger embeddable AI UI, in-app AI integration, developer workflow infrastructure, host-managed policy, and resumable-session language.
- Durable feature-consideration notes from that cold-start review now live at `docs/architecture/cold-start-discovery-feature-considerations.md`.
- A separate six-lane website strategy/handoff review was completed to turn the repo's philosophy, SEO/discoverability research, and claim guardrails into a durable knowledge-transfer package for a future frontend implementer.
- That website handoff now lives at `docs/reference/website-content-and-seo-handoff.md`.
- A focused six-lane README positioning pass was completed for the "why Avalonia" question; `README.md` now includes a concise section that frames Avalonia as the boundary-aligned cross-platform .NET desktop control layer without claiming one canonical ADE shell or universal UI-framework superiority.
- First-wave product projects now exist under `src/`: `OpenCodeAvalonia.Core`, `OpenCodeAvalonia.Runtime`, and `OpenCodeAvalonia.Controls`.
- First-wave test projects now exist under `tests/`: `OpenCodeAvalonia.Core.Tests`, `OpenCodeAvalonia.Runtime.Tests`, and `OpenCodeAvalonia.Controls.Tests`.
- The first implementation pass is now targeting `.NET 8` with the current stable Avalonia line `12.0.1`.
- `OpenCodeAvalonia.Core` now contains the first locked normalized contracts for runtime configuration, session state, capabilities, transcript messages, approvals, questions, external open requests, and the minimum session interfaces.
- `OpenCodeAvalonia.Runtime` now implements a thin OpenCode-backed session around handwritten HTTP plus SSE that consumes the current upstream `{ type, properties }` event shape, filters session events correctly, retries SSE in the background, degrades to polling for active runs when the stream fails unexpectedly, and owns the supported runtime sidecar path.
- The supported built-in runtime path now starts a pinned upstream-release OpenCode sidecar binary for the current RID, currently `v1.14.24`, prefers app-local packaged assets under `runtimes/<rid>/native` when present, and otherwise installs the matching sidecar into a runtime-owned local cache.
- The first locked supported RID matrix is now `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64`, using the upstream baseline x64 assets where upstream already does the same.
- `OpenCodeControl` now exists as an embeddable `UserControl` with transcript, composer, status, cancellation, composer-contained approvals, question handling, tool activity, error or retry UI, model picker, variant picker, explicit markdown rendering, reasoning, compaction markers, structured diagnostics, and message actions.
- `OpenCodeControl` now uses a control-owned release-oriented dark UI instead of the original prototype card layout: layered charcoal surfaces, compact status/model toolbar, chat-aligned transcript bubbles/cards, styled interaction callouts, and a rounded command composer.
- Assistant reasoning now renders before assistant output inside transcript bubbles, preserving the visible chronology where thinking precedes the final response.
- Busy sessions now show a compact thinking/activity indicator inside the latest assistant or tool transcript item, directly above that message's action row, with an animated ellipsis while the assistant is starting, running, using tools, or cancelling.
- The control transcript now uses an explicit user-intent bottom-lock behavior: it stays pinned to the newest output across appended messages, streaming tail growth, realized markdown/code-block growth, tool/detail layout expansion, and resize/reflow while follow mode is locked and no operator scroll gesture is active. Wheel, keyboard, and scrollbar/thumb gestures suspend follow correction; user scrolling away from the bottom unlocks follow mode until the operator reaches the current actual bottom, so near-bottom scrollbar dragging does not snap back to the newest output after extent changes.
- When the operator is reading off-bottom, the control now preserves a visible-message viewport anchor through append, tail resize, detail expansion/collapse, and host resize/reflow so measured rich message bubbles do not visually jump the reader around.
- The top toolbar now includes compact active tool chips for pending/running tools on a dedicated wrapping toolbar line, using short tool/status labels; completed/error tool activity is removed from the toolbar and verbose details remain in transcript/run detail surfaces.
- Transcript tool usage now renders as collapsible tool-detail expanders rather than always-expanded string cards, preserving available tool title, status, call id, input, output, error text, and parsed detail metadata while keeping the toolbar chips compact and active-only.
- `apply_patch` tool details now derive a live patch-progress summary from the streamed tool input, showing the current patch phase, affected files, and addition/deletion counts while a patch is being prepared or applied instead of waiting for the final tool output.
- Transcript tool-detail expander state is now operator-owned after interaction: manual expansion/collapse is preserved across transcript refreshes, virtualization recycle, and control snapshot export/import for the same privacy-safe message/tool identity, and detail interaction pauses bottom-follow so the clicked detail is not immediately scrolled away.
- Operator expansion of transcript reasoning and tool detail surfaces now captures the clicked expander as a viewport anchor before layout changes and restores that anchor after virtualized layout settles, preventing detail inspection from jumping to older transcript messages or snapping to the expanded content bottom.
- Tool-only upstream assistant messages now present in the transcript with a `Tool` display role and tool styling, while pending/running tool detail expanders open by default so live tool output does not appear to be assistant text replacing itself.
- Transcript role labels now visually distinguish user and assistant messages with blue user labels and green assistant labels.
- The composer now supports pasted prompt attachments through lightweight attachment chips: local files and folders use upstream-compatible `file://` prompt parts, clipboard bitmaps use PNG `data:` prompt parts, and normal text paste remains text insertion when no file or bitmap data is present.
- The composer now also supports explicit file attachment through an `Attach` action and drag/drop file attachments when the host platform exposes those storage items.
- The composer keyboard contract is now plain Enter to submit, while Shift+Enter and Control+Enter insert a newline instead of submitting.
- The composer now keeps approval actions, provider, model, variant, send, and stop controls inside the rounded input surface, with compact context-size text below it derived from the latest token diagnostics and a percentage when selected-model context-window metadata is available. Pending approvals hide normal prompt entry and present allow/reject as the active operator input.
- The runtime/control contract now has an additive composer power-user seam with implemented UI coverage: normalized agent options, command options, structured prompt parts, file mention search, runtime command execution, and user shell command execution. Composer suggestions for `/`, `@`, and `!` render above the draft text box inside the darker composer input surface. The built-in runtime maps those contracts to upstream `/agent`, `/command`, `/find/file`, `/session/{id}/prompt_async`, `/session/{id}/command`, and `/session/{id}/shell` without exposing raw upstream runtime objects.
- Composer dispatch now treats prompt, runtime command, shell, and selected runtime-action operations as accepted-success transactions: draft text and attachment chips clear only after success, runtime slash commands receive selected file mentions plus composer attachment chips as file parts, `!` shell commands do not receive prompt attachments, and typed `/`/`!` text executes only when the matching capability, feature toggle, optional session interface, and known enabled command/action are exposed. Unknown, disabled, unavailable, or argument-bearing runtime-action slash text submits as a normal prompt, and known runtime commands with arguments show a passive non-clickable hint strip rather than a selectable suggestion row.
- Pending questions now replace normal prompt entry inside the rounded composer input surface like pending approvals do; normal prompt text entry, attachment controls, suggestions, and Send are unavailable while a question is pending, while Stop remains available when the session can cancel.
- Build versus plan is now treated as upstream primary-agent selection rather than a separate Avalonia mode; the composer places an agent selector immediately left of provider/model and reserves `@`, `/`, and `!` for subagent/file mentions, slash commands, and one-shot user shell commands respectively.
- The built-in runtime path now supports upstream-parity lazy new-conversation lifecycle: `StartAsync()` initializes the runtime/control without creating a blank upstream session by default, `ActiveSessionId` stays null in that runtime-ready state, and the first prompt, runtime slash command, or `!` shell command creates the upstream session before dispatching through the existing route-backed APIs. `ExistingSessionId`, autosave restore, and explicit `OpenCodeRuntimeConfiguration.CreateSessionOnStart` remain eager active-session paths.
- Session-only runtime actions are capability-scoped to active sessions and carry disabled reasons for upstream message/revert/share prerequisites, so `/compact`, `/summarize`, `/undo`, `/fork`, `/redo`, and `/unshare` no longer appear executable merely because the runtime was initialized.
- The completed first power-user control roadmap now lives in `plans/2026-04-25-power-user-control-roadmap-plan.md`. It scopes reusable control plus sample-host proof work, prioritizes composer hardening, keeps host slash commands design-only for the first phase, targets child-session navigation as host-owned requests with real sample-host navigation, and requires a generic upstream seam if compaction recall cannot be implemented through existing OpenCode server APIs.
- The power-user control roadmap implementation is now landed locally: composer suggestions have explicit selection, contextual keyboard handling, file-search loading/empty/error rows, metadata-rich command rows, and selected-row accessibility names; child-session references and navigation requests are normalized; the built-in runtime can attach to an existing session id; compaction recall has normalized contracts plus a runtime route seam and read-only control rendering; and runtime-backed compact/undo/redo/fork/share/unshare actions are capability-gated. Those runtime-backed session actions are now slash-first control built-ins (`/compact`, `/summarize`, `/undo`, `/redo`, `/fork`, `/share`, and `/unshare`) that execute through `IOpenCodeRuntimeActionSession` rather than upstream `/command`, so the composer matches upstream OpenCode interactive-client placement more closely without importing upstream shell code.
- The transcript message-group layout brainstorm is captured in `plans/2026-04-25-transcript-message-group-layout-plan.md`: it keeps one normalized `OpenCodeMessage` as one left-rail group while projecting ordered message parts into compact child bubbles, keeps diagnostics/retry at the message-group footer, starts copy actions at the child-block level, and preserves message-level scroll anchoring for the first pass.
- Host-provided slash commands remain design-only. The current public contract reserves source separation, collision behavior, payload shape, disabled/policy metadata, and future transcript/status result handling without shipping a host command executor API.
- A three-lane CLI parity and duplication review is now captured in `plans/2026-04-25-cli-parity-deduplication-plan.md`; the durable conclusion is that OpenCodeAvalonia should keep using OpenCode server/SDK-shaped seams as the source of truth, treat upstream CLI/TUI/app code as semantic reference rather than code to port, and require a parity-intake gate before future CLI-parity slices.
- A six-track CLI UI parity nuance review is now captured in `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md`; the durable conclusion is that the next CLI-parity backlog should prioritize lazy new-session lifecycle, session-action disabled metadata, command attachment forwarding, draft/error recovery, question composer precedence, and upstream-generic seams for prompt-part composition, command preview, filtered events/snapshots, tool display descriptors, and compacted range retrieval.
- The residual simple/medium CLI UI parity implementation plan now lives in `plans/2026-04-25-cli-ui-residual-parity-implementation-plan.md`; it intentionally excludes the already-landed lazy lifecycle work and scopes only slash fallback/command hints, command attachment forwarding, question composer replacement, draft preservation, upstream-style share confirm/copy, and sample-host navigation proof tests.
- The confirmed gap closure plan now lives in `plans/2026-04-25-confirmed-gap-closure-plan.md`; it scopes only review-verified remaining gaps around revert-aware runtime-action gating, capability/toggle-gated typed `/` and `!` dispatch, runtime-action draft preservation, and sample-host navigation proof tests.
- The sample host now demonstrates real host-owned child-session navigation by resetting the single embedded `OpenCodeControl` and restarting it against an existing session id; this remains sample/debug-container behavior and does not add control-owned tabs or shell routing doctrine.
- The selected power-user follow-up replan now lives in `plans/2026-04-25-selected-power-user-follow-up-plan.md`. It carries forward selected but not yet implemented work after the landed power-user roadmap: `Ctrl+P` command-palette parity as a control-scoped command surface distinct from `/`, `@`, and `!`; prompt-to-output work-span collapse with visible `Working`, `Compacted`, `Working` rows when compaction splits intermediate work; OpenCode-aligned prompt history; a compact decision/approval review surface; read-only runtime task progress; and richer external-open correlation metadata. The replan also clarifies that compaction recall is a secondary archived-range fallback rather than the primary compaction UX, and that existing-session attach means opening a known/live upstream session id for child/fork navigation, host session history, or live reconnect rather than restoring from disk.
- The unified power-user/parity completion plan now lives in `plans/2026-04-25-unified-power-user-parity-completion-plan.md`; it is the current integrated execution authority for completing the confirmed-gap closure, residual CLI UI parity, selected power-user follow-up, and transcript message-group layout work without duplicate implementation. It locks in runtime-backed deterministic work-span boundaries before transcript collapse, `Ctrl+P` opening the control-local command palette even with composer focus, separate passive command hint strips, prompt plus shell history, read-only task progress from upstream `session.todo`/`todo.updated`, flat optional external-open context fields, and control-owned share confirmation/copy behavior.
- The toolbar title now follows the normalized upstream OpenCode session title by default, including title-agent updates delivered through `session.updated`; hosts can pin the toolbar title with `OpenCodeControl.HeaderTitle`, which is also passed to built-in runtime session creation so upstream title generation does not replace a layout-owned name.
- The black-box control path is implemented end to end.
- Markdown is now an explicit normalized contract concern through `OpenCodeTextFormat`, `OpenCodeSessionCapabilities.SupportsMarkdown`, and the built-in `ShowMarkdown` feature toggle rather than only an implicit renderer choice over plain text.
- The built-in OpenCode runtime adapter now defaults upstream assistant `text` parts to Markdown when upstream omits explicit format metadata, because current OpenCode assistant responses are Markdown-shaped plain text; user/system text remains plain unless explicitly tagged Markdown.
- The control transcript sync no longer clears and rebuilds the full transcript on every session refresh; it now applies selective updates by `OpenCodeSessionChangeKind` and reuses transcript items by stable message id.
- The control transcript surface now uses a measured `ListBox`/`StackPanel` path instead of variable-height virtualization because slow scrolling through large mixed transcripts exposed disruptive scrollbar extent jumps. The stability lock is paired with bounded per-message render caches and markdown caches so repeated tail updates still avoid rebuilding older rich render state.
- The control now keeps bounded per-message transcript render caches plus bounded markdown parse/render caches so repeated tail updates do not rebuild older rich render state unnecessarily.
- Markdown rendering now stays text-adjacent and safe: markdown-formatted text is rendered into structured headings, paragraph, quote/list, horizontal-rule, and code blocks; fenced code blocks support copy plus syntax highlighting; raw HTML-like content remains text rather than live rendered content. Inline emphasis/code/strike markers are simplified to text for now rather than rendered as styled spans.
- Markdown transcript text and fenced code-block token text now use explicit line metrics to avoid Avalonia text under-measurement and vertical clipping in the reusable control.
- Host-facing approval/question event churn is now edge-triggered by pending request identity instead of re-raising on every refresh of the same pending request.
- Contract/lifecycle hardening for work piece 1 is now landed: `OpenCodeControl` exposes `ResetAsync()`, active-session replacement now requires explicit reset, control-owned sessions are disposed only through explicit ownership rules, and stale approval/question host-bridge completions are session-bound.
- The advanced host-provided session path remains present through `Session`, but is now explicitly contained as a preview/deferred path rather than silently replaceable.
- The repo-local `upstream/opencode` checkout remains the authority for runtime surface design and the development source-launch fallback only; it is no longer the supported downstream runtime path.
- The repo-local `upstream/opencode` plus Bun path is now explicitly gated behind `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1` for development/testing only.
- No upstream hooks or source changes were required for the first five steps, runtime streaming correctness hardening, or runtime product closure, and the `upstream/opencode` worktree remains source-clean.
- The supported runtime path no longer depends on the current Windows `openai` repair workaround because it no longer launches the Bun/source checkout in normal downstream use.
- The pre-reference integration closure pass is now landed: blocked-state prompt submission is closed in both UI and method paths, remaining async UI handlers route failures through `ErrorRaised`, and the original pre-reference gate was closed.
- A fresh six-lane host-integration readiness review on `2026-04-23` found that the repo is close to sample/reference work, but recommends one narrow hardening/design gate before host development starts.
- The pre-host hardening gate is now landed: session change notifications are flags-based, runtime refresh coalescing accumulates changed lanes, runtime command failures set `LastError` and recover through forced refresh, public `OpenCodeControl` events are raised on the Avalonia UI thread, built-in startup is guarded against concurrent start/reset races with cleanup-on-bind-failure, host-bridge approval/question awaits are reset-aware and cancellation-token-bound, programmatic submit now matches the UI gate, `HostBridge`/event precedence is documented and tested, and external-open URL classification only treats exact `http`/`https` schemes as URLs.
- The focused execution record for that gate now lives in `plans/2026-04-23-pre-host-integration-hardening-plan.md`.
- The short Reference Integration Slice design now lives in `plans/2026-04-23-reference-integration-slice-design-plan.md` and has been narrowed for the first pass to a barebones sample-host debug container.
- The sample/reference tool stance is now explicitly narrowed: samples should show host-mediated approval/question handling, external-open delegation, and tool activity visibility, but must not imply a v1 host tool override/control seam.
- The sample-host layout direction is now narrowed to a tolerant, tabless, startup-free Zellij `swap_tiled_layout` subset for arranging existing host-owned panels as users add/remove agents or cycle layout modes; this remains sample-host behavior and does not move shell layout into the reusable control contract.
- The durable decision for that sample-host panel layout subset lives in `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`.
- `samples/OpenCodeAvalonia.SampleHost` now exists as a runnable Avalonia debug-container sample host that embeds one `OpenCodeControl` and uses the black-box runtime/control initialization path; its Start action now means runtime/control readiness, not guaranteed blank upstream session creation.
- The sample host owns workspace path input, optional sample-owned storage root, opt-in autosave policy, and a sample startup model preference, then sets `RuntimeConfiguration`, `StorageRoot`, `PersistenceOptions`, and `HostBridge` before calling `StartAsync()`.
- The sample host now defaults its workspace path to `C:\Users\operator\source\repos\chat`, while still allowing command-line or text-box overrides, and defaults its startup model preference to `openai/gpt-5.5 (low)` through `OpenCodeRuntimeConfiguration.PreferredModel`.
- The sample host includes a crude host debug log for control events, bridge decisions, runtime errors, and external-open notifications without duplicating the transcript or becoming an ADE shell.
- The sample host keeps `HostBridge` for delegated external file/URL opens, but the reusable control no longer routes approvals or questions to host-bridge dialogs by default. Built-in approvals are composer-contained unless the sample's visible host-dialog toggle opts into `RoutePendingRequestsToHostBridge`; the sample bridge dialog implementation remains available for that opt-in path and does not introduce host tool override/control mediation.
- `samples/OpenCodeAvalonia.SampleOrchestration` remains intentionally deferred for this barebones first host pass because no repeated sample glue justified a separate helper yet.
- `tests/OpenCodeAvalonia.SampleHost.Tests` now covers sample-host composition, black-box-mode configuration mapping, autosave policy mapping, external-open delegation, and argument parsing without requiring provider credentials or a live runtime.
- The control model selector now follows the upstream OpenCode connected-provider shape more closely: `OpenCodeAvalonia.Runtime` reads `/provider.connected`, filters disconnected providers and deprecated models out of `AvailableModels`, preserves provider display names, chooses the upstream provider default or first connected model when no preferred model is set, and the control renders provider and model selectors instead of one flat model list.
- The focused execution record for the sample default workspace and model selector update lives in `plans/2026-04-23-sample-default-workspace-and-model-selector-plan.md`.
- The focused execution record for the OpenCode `1.14.24` runtime bump lives in `plans/2026-04-24-opencode-1-14-24-runtime-bump-plan.md`; exact `1.14.24` does not include `gpt-5.5` or `gpt-5-5` in the upstream source snapshot, and the Codex allow-list remains capped at `gpt-5.4-mini`.
- The focused execution record for composer attachments and Enter-submit behavior lives in `plans/2026-04-23-composer-attachments-and-enter-submit-plan.md`.
- The focused execution record for the control release UI refresh lives in `plans/2026-04-23-control-release-ui-refresh-plan.md`.
- The focused execution record for transcript auto-follow and toolbar cleanup lives in `plans/2026-04-23-transcript-autofollow-and-toolbar-cleanup-plan.md`.
- The focused execution record for compact active tool chips and role label colors lives in `plans/2026-04-23-compact-active-tool-chips-plan.md`.
- The focused execution record for incremental assistant text streaming lives in `plans/2026-04-23-incremental-assistant-streaming-plan.md`.
- The focused execution record for collapsible transcript tool usage details lives in `plans/2026-04-23-collapsible-tool-usage-details-plan.md`.
- The focused execution record for robust transcript bottom-lock behavior lives in `plans/2026-04-24-transcript-bottom-lock-plan.md`.
- The focused execution record for scrollbar/virtualization stability lives in `plans/2026-04-24-transcript-scroll-virtualization-stability-plan.md`.
- The focused execution record for stable virtualized transcript scroll and tool expansion presentation-state persistence lives in `plans/2026-04-24-stable-virtualized-transcript-scroll-plan.md`.
- The focused execution record for transcript tool-expander flicker lives in `plans/2026-04-24-tool-expander-flicker-fix-plan.md`.
- The focused execution record for transcript expander scroll stability lives in `plans/2026-04-24-transcript-expander-scroll-stability-plan.md`.
- The focused execution record for derived `apply_patch` progress rendering lives in `plans/2026-04-24-patch-progress-streaming-plan.md`.
- The focused execution record for the composer runtime command seam and OpenCode power-user composer parity roadmap lives in `plans/2026-04-24-composer-runtime-command-seam-plan.md`; the follow-up UI implementation record lives in `plans/2026-04-24-power-user-composer-ui-plan.md`.
- The focused execution record for composer-contained selectors/actions and context-size text lives in `plans/2026-04-23-composer-controls-and-context-size-plan.md`.
- The focused execution record for upstream session-title/header synchronization lives in `plans/2026-04-24-header-title-sync-plan.md`.
- The focused execution record for transcript code-block bottom clipping lives in `plans/2026-04-24-code-block-bottom-clipping-fix-plan.md`.
- The focused execution record for transcript markdown/code `TextBlock` clipping lives in `plans/2026-04-24-transcript-textblock-clipping-fix-plan.md`.
- The focused execution record for remote `dev` authority and root fast-forward policy lives in `plans/2026-04-23-remote-dev-and-root-fast-forward-policy-plan.md`.
- The focused execution record for merge-to-`origin/dev` task-worktree cleanup policy lives in `plans/2026-04-23-merge-dev-worktree-cleanup-policy-plan.md`.
- The focused execution record for the bare `push it` workflow clarification lives in `plans/2026-04-24-push-it-workflow-clarification-plan.md`.
- The focused execution record for the upstream OpenCode two-workspace update policy lives in `plans/2026-04-24-upstream-opencode-update-workspace-policy-plan.md`.
- The broader product roadmap still lives in `plans/2026-04-22-opencode-avalonia-control-first-plan.md`.
- The completed execution authority for the first five implementation steps lives in `plans/2026-04-22-first-five-implementation-lock-plan.md`.
- The active remaining-work execution authority now lives in `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`.
- The focused execution authority for public-facing positioning, README alignment, and MIT licensing now lives in `plans/2026-04-22-public-positioning-readme-and-license-plan.md`.
- The focused execution authority for cold-start market discovery and README optimization now lives in `plans/2026-04-23-cold-start-market-discovery-and-readme-optimization-plan.md`.
- The focused execution authority for website content/SEO knowledge transfer now lives in `plans/2026-04-23-website-content-and-seo-knowledge-transfer-plan.md`.
- The focused execution record for README Why Avalonia positioning lives in `plans/2026-04-24-readme-why-avalonia-positioning-plan.md`.
- The completed execution record for pre-reference integration closure now lives in `plans/2026-04-23-pre-reference-integration-closure-plan.md`.
- The completed six-lane host-integration readiness review now lives in `plans/2026-04-23-host-integration-readiness-review.md`.
- The completed pre-host integration hardening execution record now lives in `plans/2026-04-23-pre-host-integration-hardening-plan.md`.
- The barebones sample-host Reference Integration Slice execution record now lives in `plans/2026-04-23-reference-integration-slice-design-plan.md`.
- The final Reference Integration Slice closure pass is now landed and recorded in `plans/2026-04-24-reference-integration-epic-closure-plan.md`.
- The completed execution record for remaining-work piece 1 now lives in `plans/2026-04-22-contract-and-lifecycle-hardening-lock-plan.md`.
- The completed execution record for remaining-work piece 2 now lives in `plans/2026-04-22-runtime-streaming-correctness-lock-plan.md`.
- The completed execution record for remaining-work piece 3 now lives in `plans/2026-04-22-stable-resume-snapshot-and-persistence-lock-plan.md`.
- The completed execution record for Runtime Product Closure now lives in `plans/2026-04-22-runtime-product-closure-lock-plan.md`.
- The completed execution record for forward work piece 2 now lives in `plans/2026-04-22-control-transcript-performance-baseline-lock-plan.md`.
- The completed execution record for forward work piece `3` now lives in `plans/2026-04-23-explicit-markdown-and-rendering-polish-lock-plan.md`.
- Adapter-strategy deep-dive docs now exist at `docs/architecture/adapter-strategy-decision-surface.md` and `docs/architecture/adapter-strategy-log.md` to drive the first concrete session-adapter choice.
- Six xhigh review lanes were completed to pressure-test the adapter strategy before implementation starts.
- The adapter strategy is now concretized around two mutually exclusive integration modes: a primary black-box control path with built-in runtime startup, and a retained advanced escape hatch for host-provided runtime or session integration.
- `OpenCodeAvalonia.Runtime` is now expected as a first-wave product assembly for startup, transport, snapshot mechanics, and interim runtime packaging.
- `OpenCodeAvalonia.Controls` should stay free of bundled runtime assets even if the downstream UX is self-contained.
- Snapshot import or export may stay visible on the control as convenience, but snapshot semantics belong to the runtime or session seam.
- The shared persistence boundary is now: host chooses enablement, storage root, autosave, and retention policy, while product code owns snapshot or cache format and restore mechanics inside the approved root.
- The v1 restore guarantee is now stable resume from the last recoverable boundary rather than exact continuation of arbitrary in-flight runtime internals.
- The built-in black-box path now accepts `StorageRoot` and `PersistenceOptions`, while autosave remains opt-in even when a storage root exists.
- `OpenCodeRuntimeSession` now implements real runtime-owned stable-resume export/import with a versioned `OpenCodeSessionSnapshot` envelope instead of the previous skeleton.
- The stable-resume envelope now carries captured/restored state, transcript/messages, tool activity, model/variant/agent metadata, pending interaction payloads when safely representable, checkpoint references, and restore notices.
- Built-in runtime autosave now writes only at recoverable boundaries and only when persistence is enabled plus autosave is turned on.
- Built-in runtime startup now discovers the latest compatible autosave for the active workspace from `StorageRoot` when persistence is enabled and restores it automatically into a fresh runtime-owned session boundary.
- Stable restore on the built-in path now targets a fresh runtime-owned session boundary that restores normalized transcript/operator state rather than exact raw upstream in-flight continuation.
- Pending approvals/questions now restore as local pending state only when their payload is fully self-contained and directly representable; otherwise they deterministically downgrade to `Ready` with a visible restore notice.
- Workspace/file checkpoint references are now persisted best-effort; workspace mismatch or missing/unusable refs degrade restore fidelity gracefully without failing import.
- Autosave retention is now enforced across workspace session directories, not only within the current session folder.
- Snapshot imports now reject unsupported schema versions with a clear failure.
- The first visible control pass is now explicitly phased: baseline transcript, composer, status, approval, and tool UI first, then thin rich surfaces, then markdown and performance polish.
- The current packaging direction is self-contained UX through repo-owned runtime packaging first, while preserving a later pivot to an upstream dependency if one becomes available.
- The current upstream seam gate is to use the existing server plus SSE surface first and add only the smallest generic early hooks for proven gaps such as filtered session events, snapshot import or export, or reusable startup.
- The active first-five execution plan now defers advanced host-mode implementation and prefers the latest stable .NET LTS supported by the latest stable Avalonia line.
- The active first-five execution plan also uses the repo-local `upstream/opencode` checkout as the development backing runtime source for the dev/test source-launch path only.
- Bun is now a development-only prerequisite for that explicit source-launch fallback rather than a supported downstream dependency.

## Reference Repo Baseline
This bootstrap was synthesized from tracked repo-owned markdown in three sibling repositories:

- `DayTrading`: `316` tracked Markdown files, used as the primary authority for root `AGENTS.md`, current-state docs, plan discipline, and dispatch-prompt standards
- `Burn Window`: `20` tracked Markdown files, used for fresh-start reading order and explicit current-state/architecture/test wayfinding patterns
- `PnL-Drive`: `24` tracked Markdown files, used for Avalonia-oriented agent docs and `.github/agents/*.agent.md` setup patterns

The transfer target was repo-operating discipline and documentation structure, not domain logic from those repos.

## Locked Product Direction
- Build a control-first ADE framework foundation around one reusable Avalonia control first.
- Keep host-facing inputs and outputs explicit and small, even if the control grows richer built-in capabilities.
- Treat the control as the anchor artifact and main reusable black-box operator surface inside that foundation.
- Do not treat this repo as the place to ship one final canonical ADE product or one required ADE shell shape.
- Leave workflow composition, shell shape, and business-specific process to host apps.
- Include rich control capabilities such as model selection, markdown, thinking, compaction rendering, and performance-conscious transcript handling, but keep them optional and host-overridable.
- Keep the sample/reference starter path intentionally minimal, replaceable, and non-authoritative even though it is part of the downstream starter story.
- Keep product assemblies under `src/` and sample assemblies under `samples/`.

## Immediate Next Steps
1. execute `plans/2026-04-25-unified-power-user-parity-completion-plan.md` as the integrated authority for the remaining confirmed-gap, residual CLI UI parity, selected power-user follow-up, and transcript presentation work
2. treat the four older source plans named by that unified plan as evidence/input records, not competing task trackers
3. keep future parity slices behind the parity-intake gate and route-first/source-of-truth checks, especially for command semantics, share policy, undo/redo state, prompt/task metadata, external-open context, and transcript turn boundaries
4. preserve the sample-host approval/question routing story: composer-contained handling is default and host-bridge dialogs are explicit opt-in
5. keep deferred save/restore UX smoke, sample orchestration extraction, and release packaging work out of the closed Reference Integration Slice unless separately prioritized

## Explicit Deferred Items
- secured-remote `ServerEndpoint` auth/header hardening remains deferred unless that remote-connect scenario is promoted into the supported near-term path
- sidecar integrity/signature verification remains deferred unless later release posture requires it
- the advanced host-provided `Session` path remains a preview/deferred escape hatch and is not part of the currently hardened supported lane
- host tool override/control mediation remains deferred; built-in OpenCode tool execution stays in the supported v1 black-box path
- broader host-facing autosave-discovery convenience APIs remain deferred; the current supported behavior is runtime-owned autosave discovery/restore from `StorageRoot`
- deeper interactive save/restore UX smoke remains deferred until the later layout/Zellij sample evolution pass; current runtime-owned persistence remains covered by automated runtime tests and the sample only maps opt-in autosave configuration
- release posture work remains deferred until after host integration, including CI, package metadata, `dotnet pack`, native sidecar bundling rules, sidecar integrity verification, cross-platform CI execution, and the full release-regression matrix

## Validation State
- Docs and planning bootstrap complete
- Upstream research complete across six xhigh subagent lanes plus direct local verification against `upstream/opencode`
- Adapter-strategy review complete across six additional xhigh subagent lanes covering contract, upstream seams, restore, UI scope, packaging, and integrated sequencing
- Host-integration readiness review complete across six xhigh-style lanes covering contracts, control embedding, runtime, sample design, validation/packaging, and docs/sequencing
- `dotnet build OpenCodeAvalonia.sln` passes
- `dotnet test OpenCodeAvalonia.sln` passes; the latest full run passed Core `7`, Runtime `44`, Controls `90`, and SampleHost `6`.
- Runtime smoke coverage now proves the supported packaged-sidecar path can start, create, stream, and cancel without relying on Bun, global `opencode`, or the repo-local upstream layout, and also proves the locked RID matrix assets are reachable.
- Focused runtime tests now cover upstream `{ type, properties }` payload parsing, session filtering through `properties.sessionID`, `session.status` extraction from `properties.status`, unexpected SSE failure degrading to polling instead of faulting, and active-run settlement after degraded polling takeover
- Focused runtime tests now also cover live assistant text streaming from `message.part.delta` SSE events before the full message endpoint exposes finalized text; the built-in runtime applies supported message/part/delta events to a live transcript cache and keeps full refresh as reconciliation fallback.
- Live assistant text/reasoning streaming now preserves accumulated text when an in-flight `message.part.updated` event carries a shorter fragment for the same part id, preventing the visible assistant bubble from regressing to individual chunks before final full-refresh reconciliation.
- Focused runtime tests now also cover connected-provider filtering, deprecated-model filtering, provider display-name preservation, and provider-default current model selection from `/provider`.
- Focused runtime tests now also cover preserving upstream tool input and detail metadata on normalized tool message parts.
- Focused runtime tests now also cover optional selected-model context-window metadata parsing for composer context-size percentage display.
- Focused runtime tests now also cover quiescent snapshot round-trip, interrupted-run downgrade, autosave on recoverable boundaries only, autosave discovery/restore from `StorageRoot`, corrupted-autosave fallback, workspace-mismatch warning, workspace-wide autosave retention across session directories, safe pending-approval restore, unsafe pending-approval downgrade, safe pending-question restore, unsafe pending-question downgrade, missing checkpoint-ref degradation, and unsupported schema-version failure
- Contract tests now cover the minimum core invariants in `OpenCodeAvalonia.Core.Tests`
- Contract tests now also prove the stable-resume envelope round-trips through JSON with typed message parts intact, including explicit markdown-formatted text parts
- Control behavior tests now cover the baseline UI, thin rich surfaces, explicit reset/mode-transition rules, owned-vs-host session disposal rules, stale approval/question completion safety, and built-in tool activity visibility in `OpenCodeAvalonia.Controls.Tests`
- Control behavior tests now also cover long transcript streaming updates without collection-reset churn, compaction-heavy incremental transcript updates, edge-triggered approval/question event behavior, blocked-state submit gating in UI and method paths, exception-safe UI-triggered error routing, stable measured transcript layout for long sessions, explicit markdown-capable rendering, runtime-defaulted assistant Markdown rendering, raw markdown fallback when the markdown toggle is off, fenced code block copy/highlighting, structured diagnostics/message-action behavior, reasoning-before-output visual order, inline busy thinking-indicator placement/animation, and bounded markdown/render cache behavior
- Control behavior tests now also cover robust transcript bottom-lock behavior across appended messages, streaming tail growth, bursty tail resize updates, explicit upward user scrolling, relocking when the operator returns to the bottom, non-user scroll offset drift being forced back to bottom, bottom-locked host resize, and off-bottom anchor preservation during append/tail-resize/host-resize, including 2050-item mixed transcript slow-scroll, append, streaming resize, bottom-lock, and host-resize stress coverage.
- Control behavior tests now also cover collapsible transcript tool-detail expanders backed by structured tool detail view items.
- Control behavior tests now also cover snapshot round-trip of control-owned transcript presentation state for tool-detail expansion overrides, including that persisted fallback keys do not store raw tool input.
- Control behavior tests now also cover tool-only assistant messages presenting as `Tool` transcript entries with pending/running details expanded by default.
- Control behavior tests now also cover composer context-size text formatting from `tokens.total` diagnostics with a selected-model context-window percentage.
- Control behavior tests now also cover the power-user composer UI: primary agent selector placement/selection, slash command execution, one-shot `!` shell execution, and structured prompt parts for `@` agent and selected file mentions.
- Runtime/control/sample-host tests now cover the lazy new-conversation lifecycle: built-in runtime startup can be runtime-ready without an active upstream session, first prompt/command/shell creates the session on demand, `ActiveSessionId` stays null before session creation, and sample-host configuration leaves eager blank-session creation disabled by default.
- Runtime tests now also cover active-session-gated runtime action options, including disabled compact/undo/fork before prior user messages and disabled redo/unshare before upstream revert/share metadata exists.
- Control behavior tests now also cover transcript auto-follow after a tail markdown code block expands during layout, preventing bottom code lines from being left below the viewport while the operator is already at the bottom.
- Control behavior tests now also cover reasoning-trace expansion as operator inspection that pauses transcript bottom-follow before later output arrives, preventing detail inspection from snapping away from the clicked trace.
- Control behavior tests now also cover explicit non-clipping line metrics on rendered fenced code-block token text.
- Focused runtime tests now also cover shorter live text part updates not replacing accumulated assistant streaming text with fragments, while still allowing final endpoint reconciliation.
- Focused runtime tests now also cover stale full-refresh snapshots not replacing longer accumulated live SSE assistant text during active streaming, while still allowing equal-or-longer endpoint reconciliation.
- Focused pre-host hardening tests now cover multi-lane session change flags, runtime command failure recovery, UI-thread-safe prompt events from background callers, reset-cancelled host-bridge awaits, opt-in pending-request routing to `HostBridge`, `AllowUserInput`/state-aligned programmatic submit gating, combined change-set control sync, bridge-present/bridge-absent external-open precedence, and exact `http`/`https` external-open classification
- Sample-host tests now cover deterministic debug-container composition, configuration mapping, approval/question route mapping for default composer-contained handling plus opt-in host-dialog handling, default workspace behavior, and external-open delegation without starting a real runtime.
- Sample-host tests now also cover that default startup configuration passes `openai/gpt-5.5 (low)` into the control's runtime configuration before built-in startup.
- The focused execution record for prompt-fill flicker and bottom-scroll hardening lives in `plans/2026-04-24-prompt-fill-flicker-and-bottom-scroll-plan.md`.
- The focused execution record for sticky transcript bottom-follow after delayed virtualized layout corrections lives in `plans/2026-04-24-transcript-autoscroll-sticky-bottom-fix-plan.md`.
- The focused execution record for user-input-gated transcript scroll opt-out lives in `plans/2026-04-24-user-intent-transcript-scroll-lock-plan.md`.

## Reading Order For A Fresh Agent
1. `AGENTS.md`
2. this file
3. `docs/architecture/product-boundary.md`
4. `docs/architecture/repo-map.md`
5. `docs/reference/control-contract.md`
6. `docs/architecture/upstream-opencode-investigation.md`
7. the active dated plan under `plans/`
