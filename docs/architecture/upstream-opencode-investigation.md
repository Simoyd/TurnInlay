# Upstream OpenCode Investigation

Last updated: 2026-04-22

This note captures the concrete findings from step 1 upstream research.

## Scope
- canonical upstream inspected: `anomalyco/opencode`
- legacy or redirected owner also visible: `sst/opencode`
- local fork attached for inspection: `upstream/opencode` via `Simoyd/opencode`
- default upstream branch: `dev`

## Key Findings

### 1. Upstream already has a reusable runtime transport layer
The strongest existing seam is not the TUI or desktop shell. It is the server plus SDK surface.

Relevant paths:
- `upstream/opencode/packages/sdk/js/src/v2/client.ts`
- `upstream/opencode/packages/sdk/js/src/v2/server.ts`
- `upstream/opencode/packages/sdk/js/src/v2/gen/sdk.gen.ts`
- `upstream/opencode/packages/sdk/js/src/v2/gen/types.gen.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts`
- `upstream/opencode/packages/opencode/src/server/routes/global.ts`

Notable evidence:
- generated session APIs such as `promptAsync`, `status`, permissions, messages, and summary or compaction endpoints
- typed SSE event shapes such as `session.status`, `session.compacted`, `workspace.restore`, message updates, and more

Implication:
- the first Avalonia adapter should be built on top of server plus SDK style contracts, not by forking the upstream app shell

### 2. The current desktop or ADE-adjacent path is a whole shell, not an embeddable component
Relevant paths:
- `upstream/opencode/packages/app/src/app.tsx`
- `upstream/opencode/packages/app/src/index.ts`
- `upstream/opencode/packages/desktop/src/index.tsx`
- `upstream/opencode/packages/desktop-electron/src/renderer/index.tsx`

Concrete evidence:
- desktop shells mount `AppInterface`
- `packages/app` exports `AppBaseProviders` and `AppInterface`
- this is a shared shell surface, not a reusable single-session control boundary

Implication:
- do not try to fork `packages/app` into Avalonia parity
- consume runtime transport and session state, not the upstream app shell

### 3. Shell-owned open behavior is already separate from runtime state
Relevant paths:
- `upstream/opencode/packages/app/src/context/platform.tsx`
- `upstream/opencode/packages/desktop/src/index.tsx`
- `upstream/opencode/packages/desktop-electron/src/renderer/index.tsx`

Concrete evidence:
- `Platform` exposes `openLink` and optional `openPath`
- desktop shells implement those behaviors
- app pages invoke `platform.openLink(...)` or `platform.openPath(...)`

Implication:
- this matches the repo philosophy: external open behavior should stay host-owned or OS-delegated
- if upstream needs a new seam, it should be a generic external-open request, not an Avalonia-specific viewer hook

### 4. Rich control capabilities already exist conceptually upstream
Relevant paths:
- model selection: `upstream/opencode/packages/app/src/components/dialog-select-model.tsx`
- model visibility and variants: `upstream/opencode/packages/app/src/context/models.tsx`
- current model and variant behavior: `upstream/opencode/packages/app/src/context/local.tsx`
- model commands: `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx`
- markdown renderer: `upstream/opencode/packages/ui/src/components/markdown.tsx`
- compaction UI: `upstream/opencode/packages/ui/src/components/session-turn.tsx`, `message-part.tsx`
- thinking or reasoning UI: `upstream/opencode/packages/ui/src/components/session-turn.tsx`, `message-part.tsx`
- theme tokens: `upstream/opencode/packages/ui/src/theme/resolve.ts`

Concrete evidence:
- current upstream UI already supports model choosing and variant cycling
- upstream markdown rendering already includes caching, streaming-aware chunking, DOM sanitization, and code-copy affordances
- upstream message parts already include `reasoning` and `compaction`
- upstream theme tokens already include markdown-related tokens

Implication:
- the Avalonia control should support these capabilities too
- but they should be exposed as optional built-ins behind generic contracts and feature toggles

### 5. Upstream already models compaction as real session behavior
Relevant paths:
- `upstream/opencode/packages/sdk/js/src/v2/gen/types.gen.ts`
- `upstream/opencode/packages/opencode/test/session/compaction.test.ts`
- `upstream/opencode/packages/plugin/src/index.ts`

Concrete evidence:
- event type `session.compacted`
- message-part type `compaction`
- compaction config exists in generated types
- plugin hooks such as `experimental.session.compacting` exist

Implication:
- compaction should be rendered as a first-class transcript boundary in the control
- the control should not keep unbounded transcript UI state when upstream compaction already exists

### 6. Upstream has file virtualization, but transcript virtualization is not the obvious reusable seam
Relevant paths:
- `upstream/opencode/packages/ui/src/components/file.tsx`
- `upstream/opencode/packages/ui/src/pierre/virtualizer.ts`

Concrete evidence:
- file and diff viewers use a virtualizer for large content
- the current transcript or session-turn surface does not appear to expose a reusable virtualized message-list abstraction

Implication:
- transcript virtualization should be owned by the Avalonia control layer
- do not assume upstream already solved transcript virtualization for this use case

## Branch Findings

### Relevant branch comparisons
- `feature/session-handoff`
  - diverged from `dev`
  - touches `packages/opencode/src/session/handoff.ts`, `packages/opencode/src/server/routes/session.ts`, SDK generated files, and several performance or spec docs
  - likely relevant to session transfer or reuse concerns

- `feature/workspace-domain`
  - diverged from `dev`
  - touches server, session, workspace, storage, and SDK surfaces broadly
  - likely relevant to future workspace-aware or ADE-aware routing, but much wider than the desired first control seam

- `fix/beta-stack-aware-sync`
  - only touched beta workflow scripts in the observed compare
  - not a meaningful embeddable-control seam target by itself

## Recommended Integration Direction
1. Start from existing upstream server plus SDK plus SSE seams.
2. Build the first .NET adapter without changing upstream if possible.
3. Normalize only the subset of events and session state needed by the control.
4. Add upstream seams only when a real blocker is proven.
5. Keep any upstream seam generic and UI-platform-neutral.

## Minimal Upstream Seams Most Likely To Help Later
- session-scoped event streaming or easier server-side event filtering
- a generic external-open request event if host-owned open behavior needs runtime participation
- small client-generic session controller helpers over the existing route set

## Avoid
- forking `packages/app` into a second shell
- large-scale upstream code moves or renames
- Avalonia-specific logic in upstream runtime layers
- sample-driven upstream refactors
