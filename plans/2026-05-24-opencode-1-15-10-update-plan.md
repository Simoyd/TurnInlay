# 2026-05-24 OpenCode 1.15.10 Update Plan

## Status

Analysis-only plan. Implementation is explicitly not started.

## Request And Scope

- Analyze updating the repo-pinned custom OpenCode sidecar from the current `1.14.24-avalonia.*` lineage to the latest released upstream OpenCode.
- Record a concise implementation plan and impact summary for OpenCodeAvalonia.
- Do not update the submodule gitlink, resolver constants, tests, sidecar artifacts, runtime code, or docs that claim changed current behavior in this plan-only task.

## Current And Target Facts

| Item | Value |
| --- | --- |
| Current parent gitlink / resolver commit | `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` |
| Current accepted sidecar identities | `1.14.24-avalonia.20260427.1`, `1.14.24-avalonia.dev` |
| Current upstream fork remote | `https://github.com/Simoyd/opencode.git` |
| Official upstream release baseline | `v1.14.24` at `da6683fedcbb57a36c4ba54ba5ad00dd8bc2da65` |
| Latest official release found | `v1.15.10`, published `2026-05-23T01:04:24Z` |
| Latest official tag commit | `d74d166acf40e51146f8547216913a4e787a4bc1` |
| Latest release target commitish | `3bf054c1d9c30b6f294def81da735a6c15cb3d07` |
| Release asset shape | Existing resolver RID names are still present: `opencode-windows-x64-baseline.zip`, `opencode-windows-arm64.zip`, `opencode-linux-x64-baseline.tar.gz`, `opencode-linux-arm64.tar.gz`, `opencode-darwin-x64-baseline.zip`, `opencode-darwin-arm64.zip` |
| Delta scale from current fork to latest tag | `11` current-only commits and `1563` upstream-only commits; source diff sampled at `1018` files changed under sidecar/app/sdk areas |

## Executive Summary

This is a major sidecar port, not a safe version-string bump.

- Upstream moved the server/API implementation to Effect `HttpApi` groups and handlers. Most route URLs we consume still exist, but the files our custom patches touched are gone or moved.
- Our fork-only sidecar seams are absent in official `v1.15.10`: `/session/{id}/turns`, `/session/{id}/context/stage`, `/session/{id}/compacted_range`, and `/debug/stream-diagnostics` must be re-ported or explicitly capability-gated/fail-closed.
- `x-opencode-directory` handling changed materially. Our C# runtime sends an escaped path header; the current custom sidecar decodes it, while official `v1.15.10` reads it raw in the new workspace-routing middleware. This is a likely workspace/session isolation bug unless fixed.
- SSE/event handling changed and has upstream race/heartbeat fixes. We need live proof for `/global/event`, `/event`, route correlation, and transcript event application.
- LLM/message/provider internals changed materially. Transcript projection, final-output/turn-boundary logic, compaction, image/tool-result media, provider errors, approval/question flows, and model bootstrap need targeted re-audit.
- Official release assets still include the names our resolver understands, but built-in OpenCodeAvalonia must remain custom-sidecar-only unless a separate policy change is explicitly approved.

## Sidecar And OpenCodeAvalonia Impact

| Area | Impact For Us | Required Update Work |
| --- | --- | --- |
| Sidecar identity lock | Current resolver accepts only `1.14.24-avalonia.20260427.1` / `.dev` and expected commit `6f849bc2...`. | After a successful port, update `OpenCodeRuntimeSidecarResolver`, sidecar ensure default dev version, tests, and current sidecar docs to a new `1.15.10-avalonia.*` identity. |
| Custom route seams | Current custom patches are on old files such as `routes/global.ts`, `routes/instance/session.ts`, `routes/instance/event.ts`, `session/staged-context.ts`, `diagnostic/stream.ts`. Several no longer exist upstream. | Re-port into `packages/opencode/src/server/routes/instance/httpapi/groups/*`, `handlers/*`, and current session internals. Do not carry old patches mechanically. |
| Workspace isolation | Official `v1.15.10` `workspace-routing.ts` uses `request.headers["x-opencode-directory"]` raw; our runtime sends `Uri.EscapeDataString(_normalizedWorkspacePath)`. | Preserve decode behavior in the custom sidecar or change the C# header/query contract in a deliberate compatibility slice; reprove cross-workspace isolation. |
| HTTP routes | Core URLs are still recognizable: `/global/health`, `/global/event`, `/event`, `/session`, `/session/{id}/message`, `/session/{id}/prompt_async`, `/provider`, `/agent`, `/command`, `/permission`, `/question`. | Re-audit request/response schemas, typed errors, status codes, query params, and optional fields through the generated OpenAPI and live current-RID sidecar proof. |
| Event/SSE | New HttpApi event handlers subscribe eagerly and emit heartbeats; upstream includes event race fixes. | Reprove manager-owned `/global/event` fanout, instance `/event` fallback/probes, directory/session filtering, `server.connected`, heartbeat, message/part events, permission/question events, and fail-closed behavior. |
| Transcript/turn facts | Our route-backed work-boundary projection depends on fork-only `/turns` and compaction facts. | Rebuild `/turns` over the new message/session model, then prove compaction archives, final output visibility, and fallback-to-raw behavior. |
| Staged context | Provider-only `StageContextAsync` depends on `/session/{id}/context/stage`. | Port staging into the current `SessionPrompt` flow or explicitly hide/fail closed until available. |
| Diagnostics | Opt-in stream diagnostics depend on `/debug/stream-diagnostics` and correlation headers. | Re-port diagnostics into new route layout or remove the route claim; retain redaction/no-raw-payload guarantees. |
| Auth/security | Basic auth env vars remain, but authorization middleware moved. | Reprove loopback-only launch, generated Basic auth, 401/403 failure paths, redaction, and no public credential leakage. |
| Build/tooling | Latest root metadata moves to `bun@1.3.14`, newer Effect/OpenTUI versions, and a larger HttpApi/generated SDK surface. | Verify local and Windows sidecar ensure builds with frozen lockfile; no product claim until `--version` and provenance stamp match the new identity. |

## Features Added Or Changed Upstream Worth Knowing

### Likely relevant to OpenCodeAvalonia

- Effect `HttpApi` backend, generated OpenAPI, and typed public errors. This can improve route-contract auditing and reduce guesswork, but does not replace our normalized C# contracts.
- `v2.model.list` and broader model/provider refactors. Useful for future model picker/bootstrap hardening after current route parity is proven.
- Native LLM/provider runtime changes: Anthropic API-key routing through native runtime, route-first provider API, native OpenAI OAuth fetch, richer provider stream errors, GPT-5 reasoning variant fixes, OpenAI reasoning stream fixes, and GPT-5.5 compaction sizing fix.
- Better image/tool-result media handling for OpenAI Responses and Anthropic Messages. Consider for attachment/transcript rendering after parser re-audit.
- HTTP response compression and CORS middleware for instance routes. Useful operationally; ensure it does not affect SSE or diagnostics.
- PTY WebSocket auth tickets and shell route improvements. Still host-owned/outside `OpenCodeControl`, but relevant for future host terminal integrations.
- MCP control/OAuth/status routes and desktop MCP registration status. Future provider/tooling status UI candidate; not core first-RC scope.
- LSP status/API and Roslyn support for Razor/C# scripts. Mostly upstream feature awareness; keep separate from the repo-local C# LSP broker unless explicitly promoted.

### Mostly future consideration or host/sample inspiration

- Experimental background subagents, scout agent, configured mention autocomplete, reference repo materialization, session warping, worktree path copy, pinned/quick-switch sessions, and shell selection.
- TUI diff viewer redesign, minimal thinking mode, improved file tree behavior, `/connect` onboarding tip, and paste-summary toggle.
- Desktop v2 home/session/titlebar, log export, pinch zoom, Linux/Windows menu behavior, notification permission, clipboard permission, utility-process server hosting, and restored desktop production open/start flows.
- New/changed provider integrations such as xAI Grok OAuth/SuperGrok, DigitalOcean OAuth/Inference Routers, NVIDIA endpoint headers, Mistral Medium 3.5, websearch provider rollout, and many provider/auth fixes.

## Proposed Implementation Plan

1. **Freeze target and branch**
   - Confirm `v1.15.10` remains latest when implementation starts.
   - Create/update an upstream fork branch from official `v1.15.10`; do not move the parent gitlink yet.
   - Keep official binaries unsupported for the built-in path.

2. **Port custom sidecar seams in upstream fork**
   - Re-apply custom behavior on the new HttpApi/server/session architecture:
     - `/session/{id}/turns`
     - `/session/{id}/context/stage`
     - `/session/{id}/compacted_range`
     - `/debug/stream-diagnostics`
     - global event envelope/diagnostic correlation behavior
     - `x-opencode-directory` decode/normalization compatibility
   - Prefer additive, merge-friendly code; avoid changing public official route behavior unless needed for our custom seam.

3. **Prove upstream source before parent changes**
   - Run focused upstream tests/typecheck for touched sidecar areas.
   - Confirm generated OpenAPI still contains routes we consume and any custom route schemas we add.
   - Build a current-RID custom dev sidecar with `OPENCODE_VERSION=1.15.10-avalonia.dev`.

4. **Update parent repo only after source proof**
   - Advance `upstream/opencode` gitlink to the pushed/fetchable fork commit.
   - Update `OpenCodeRuntimeSidecarResolver` constants and tests to the new custom release/dev identity.
   - Update `tools/OpenCodeAvalonia.SidecarEnsure` default dev version and any version-sensitive docs/tests.
   - Keep the resolver fail-closed against official sidecars, old caches, ambient `PATH`, and arbitrary custom suffixes.

5. **Runtime/API re-audit in OpenCodeAvalonia**
   - Re-audit parsing for providers/models/agents/commands/actions/todos/children/messages/parts/status.
   - Re-audit prompt submission, cancel, shell, runtime actions, approval/question reply/reject, and session catalog/navigation behavior.
   - Re-audit snapshot import/export so historical rows do not become executable stale route facts.

6. **Validation gate before claiming support**
   - Parent repo: `dotnet build OpenCodeAvalonia.sln`.
   - Parent repo: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
   - Risk-targeted tests: at minimum `Risk=RuntimeSidecar`; add transcript/compaction/provider/catalog risk groups when touched.
   - Live current-RID custom sidecar proof against the newly built app-local/override artifact:
     - version/provenance stamp matches new gitlink and executable hash;
     - Basic auth and unauthorized fail-closed behavior;
     - decoded workspace path and cross-workspace isolation;
     - shared sidecar leasing and one manager-owned `/global/event` hub;
     - `/session`, `/message`, `/prompt_async`, `/status`, `/provider`, `/agent`, `/command`, `/permission`, `/question`, `/todo`, `/children`, `/turns`, staged context, and diagnostics routes as applicable;
     - no cross-session/directory leakage;
     - transcript streaming, final refresh, compaction, and cancellation behavior.

7. **Release/artifact follow-up, if needed**
   - Publish a custom release only after the fork commit is pushed/fetchable and artifact provenance is recorded.
   - Update release-readiness docs with exact sidecar version, commit, assets, checksums/provenance if promoted.

## Primary Risks

- **High:** old custom patches touch files removed by the HttpApi migration.
- **High:** encoded workspace header may silently break workspace identity and event filtering.
- **High:** message/session/LLM internals changed enough to risk transcript, compaction, and final-output regressions.
- **Medium:** provider/model bootstrap may change optional fields, typed errors, and model status semantics.
- **Medium:** sidecar build tooling may need exact Bun/Node compatibility reproof despite prior local Node/Bun fixes.
- **Low/medium:** official release asset names still match resolver expectations, but artifact publication/provenance remains custom-release work.

## Flat Done Ledger

- [x] Created isolated task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-upstream-opencode-update-plan` on branch `ai/upstream-opencode-update-plan` from fetched `origin/dev`.
- [x] Initialized `upstream/opencode` at the current parent gitlink `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` without changing the gitlink.
- [x] Confirmed latest official upstream release `v1.15.10` through GitHub release metadata.
- [x] Fetched official release refs into the submodule for analysis only: `v1.14.24` and `v1.15.10`.
- [x] Compared current fork patches, official baseline, and latest release source layout.
- [x] Ran two read-only investigation lanes:
  - `session-id-0816`: sidecar/runtime/API/event impact.
  - `session-id-0815`: feature/user-facing delta review.
- [x] Recorded this plan and concise impact summary.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed For | Current State | Bypass/Decision | Status |
| --- | --- | --- | --- | --- | --- |
| User decision to implement the update | Product decision | Any code/submodule/artifact change | Not requested in this task | Analysis-only plan; no implementation | Clear for this task; required later |
| Upstream fork branch/push | External mutation | Parent gitlink update and merge-to-dev closeout | Not performed | Do not update parent gitlink until fork commit is fetchable | Blocked later |
| Current-RID custom sidecar build/proof | Runtime artifact proof | Any support claim for `1.15.10-avalonia.*` | Not run in this task | Source analysis only; live proof required later | Blocked later |
| Release artifact publication/checksums | Release evidence | Stronger release claims or packaged custom sidecar | Not in current scope | Keep first-RC custom app-local/override stance until promoted | Future |
| Manual UI smoke | Manual validation | DebugHost/Zellij live visual claims | Not run by agent | Operator-owned unless explicitly delegated | Future |
| Real provider credentials/accounts | External resource | Provider-quality live proof | Not needed for route fake-provider proof | Use fake provider for sidecar route smoke unless real-provider scope is promoted | Future |

## Validation For This Plan-Only Task

- Passed: `git diff --check`.
- Passed: conflict-marker scan in edited Markdown found no matches.
- Passed: targeted sidecar/version stale-wording review found only intentional current/target analysis references in this plan.
- Product build/tests are not applicable for this analysis-only docs plan because product code, tests, resolver constants, submodule gitlink, and runtime behavior are unchanged.
