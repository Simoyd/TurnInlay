# 2026-05-24 OpenCode 1.15.10 Max-Confidence Refactor Plan

## Status

- Phase: review-fix staging lane validated for source/typecheck/fast-runtime coverage and local dev current-RID artifact proof. Remaining blockers are upstream publication, release artifacts/provenance, and parent integration.
- Last updated: 2026-05-24.
- Current confidence: high for upstream source seam port after source tests and moderate-high for parent identity/environment/tooling updates after compile, fast-runtime validation, and local dev current-RID artifact proof; release artifact/provenance correctness is not claimed until release publication gates pass.
- Next action: push or otherwise publish the upstream fork commit before any parent integration push; release publication/provenance remains blocked separately before accepting the release identity.

## Goal

Update OpenCodeAvalonia from the current repo-pinned custom OpenCode sidecar lineage to latest released OpenCode `v1.15.10` while completing every refactor required by that update and preserving current OpenCodeAvalonia behavior, contracts, security posture, and validation integrity.

"Do not defer anything" means every refactor needed to keep currently supported OpenCodeAvalonia runtime/control behavior working on the selected `1.15.10-avalonia.*` custom sidecar is in scope. It does not promote unrelated upstream shell/provider/PTY/MCP/LSP/Desktop features into OpenCodeAvalonia product obligations unless they are required to preserve an existing normalized contract.

## Human Decisions

None for planning.

Default chosen: complete the full custom sidecar update path, including a new custom release identity and stamped dev identity. If implementation cannot publish/prove the custom release identity, it must stop blocked or ask for an explicit scope change; it must not silently downgrade to dev-only support.

## Scope

- Port the custom sidecar source from the current `1.14.24-avalonia.*` fork lineage onto official OpenCode `v1.15.10` tag commit `d74d166acf40e51146f8547216913a4e787a4bc1`.
- Preserve current built-in runtime policy: custom-sidecar-only, one repo-selected sidecar identity, no official sidecar fallback, no dynamic compatibility negotiation, no ambient `PATH` fallback, no arbitrary custom suffix support.
- Complete upstream sidecar, parent runtime, parser, test, artifact, provenance, and docs refactors required by the version update.
- Publish/prove any upstream fork commit and custom release artifacts required by the selected resolver identity before claiming completion.

## Out Of Scope

- Implementing unrelated upstream product features just because `v1.15.10` contains them.
- Turning OpenCodeAvalonia into a Desktop/TUI shell clone.
- Adding embedded PTY terminal UI, editor/browser/file-viewer panes, provider credential ownership, dynamic sidecar negotiation, package-managed multi-version sidecar acquisition, or multi-RID release claims unless a separate user request promotes that scope.
- Branch pushes, parent integration, release publication, and release-asset provenance proof in this narrowed parent implementation lane.

## Current And Target Facts

| Item | Value |
| --- | --- |
| Current parent gitlink / resolver commit | `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` |
| Current accepted sidecar identities | `1.14.24-avalonia.20260427.1`, `1.14.24-avalonia.dev` |
| Current upstream fork remote | `https://github.com/Simoyd/opencode.git` |
| Official baseline release | `v1.14.24` at `da6683fedcbb57a36c4ba54ba5ad00dd8bc2da65` |
| Target official release | `v1.15.10` at tag commit `d74d166acf40e51146f8547216913a4e787a4bc1` |
| Important target-ref caveat | GitHub release target commitish `3bf054c1d9c30b6f294def81da735a6c15cb3d07` still reports package version `1.15.9`; use the tag commit `d74d166...` unless later write-mode verification proves otherwise. |
| Local ref caveat | The submodule currently has `refs/remotes/anomalyco/tags/v1.15.10`; plain `v1.15.10` is not guaranteed locally until implementation normalizes/fetches refs in write mode. |
| Release asset shape | Existing resolver RID names are present in official release metadata: `opencode-windows-x64-baseline.zip`, `opencode-windows-arm64.zip`, `opencode-linux-x64-baseline.tar.gz`, `opencode-linux-arm64.tar.gz`, `opencode-darwin-x64-baseline.zip`, `opencode-darwin-arm64.zip`. Official assets remain unsupported for the built-in path. |
| Delta scale from current fork to latest tag | `11` current-only commits and `1563` upstream-only commits; source diff sampled at `1018` files changed under sidecar/app/sdk areas. |

## Max-Confidence Review Lanes

| Lane | Session | Lens | Material plan changes from lane |
| --- | --- | --- | --- |
| 1 | `session-id-0814` | Upstream HttpApi/custom seam port | Added `/context/history` disposition, compaction replay metadata, cross-cutting diagnostics, `/event` proof, visible-context and action routes, and upstream `test:httpapi` proof. |
| 2 | `session-id-0813` | Runtime contracts/parsers/state | Added `MessageV2` patch/media parser audit, advanced `/event` compatibility proof, legacy script update, snapshot import route-state proof, operator-state race proof, and stronger `/turns` cases. |
| 3 | `session-id-0812` | Validation/proof quality | Replaced vague risk groups with actual risk groups, added route-inventory gate, full-suite/slow-group expectations, hard blocker rules, and expanded live proof. |
| 4 | `session-id-0811` | Security/isolation/auth/concurrency | Added workspace-routing flags/proxy review, launch-environment fingerprint hardening, full auth matrix, PTY ticket/public UI bypass proof, global-event envelope proof, dev-source guard refresh, and secret sentinel redaction proof. |
| 5 | `session-id-0810` | Product boundary/docs/no-deferral | Clarified no-deferral interpretation, made existing custom seams mandatory gates, chose conservative feature scope, and made release identity proof mandatory. |
| 6 | `session-id-0809` | Artifact/workflow/provenance | Chose tag commit `d74d166...`, added upstream branch publish/reachability, final sidecar rebuild after parent gitlink, generated artifact handling, release-credential blocker, and operational closeout checklist. |

## Defaults And Decisions Made

- **Target ref:** use official tag commit `d74d166acf40e51146f8547216913a4e787a4bc1`, not release target commitish `3bf054c...`, unless implementation-time write-mode verification proves a different authoritative release source.
- **Identity path:** implement both `1.15.10-avalonia.<date>.1` release identity and `1.15.10-avalonia.dev` stamped dev identity. Release artifact publication/provenance is mandatory before accepting the release identity.
- **Workspace header contract:** preserve the current C# encoded `x-opencode-directory` header contract. Decode once in the custom sidecar/instance context and prove paths with spaces and percent-like characters.
- **Existing custom seams:** port or explicitly retire with proof every current custom seam. Completion cannot leave a seam unexamined.
- **`/session/{id}/context/history`:** default to retiring it as product behavior because current OpenCodeAvalonia visible context uses `POST /session/{id}/message` with `noReply = true`; implementation must still prove no current runtime dependency remains and update stale docs if any claim it.
- **Unrelated upstream features:** classify as awareness/future unless required by current behavior. Do not add new public product promises for PTY, MCP, LSP, Desktop shell, session warps, scout/background agents, provider credential UX, or v2 route wrappers without explicit promotion.
- **Validation posture:** source-only, fake-server-only, or gitlink-only proof is not enough for route/event claims. Live current-RID proof against the selected custom sidecar artifact is mandatory.

## No-Deferral Implementation Work Packages

### 0. Preflight And Exact Target Lock

- Use the upstream/submodule task route in the assigned parent task worktree.
- Verify the target official release in write mode without relying on stale local refs:
  - latest release tag still `v1.15.10` or consciously rebaseline to the then-latest release before implementation;
  - tag commit reports `packages/opencode/package.json` version `1.15.10`;
  - release assets still include the current RID names or update resolver asset metadata deliberately.
- Create an upstream fork branch under `avalonia/` from the target tag commit.
- Do not advance the parent gitlink until the fork commit is pushed/fetchable and source proof passes.

### 1. Upstream Custom Sidecar Port

Port current custom behavior onto the `v1.15.10` Effect `HttpApi` architecture instead of mechanically applying old Hono patches.

Required source areas:

- `packages/opencode/src/server/routes/instance/httpapi/groups/*`
- `packages/opencode/src/server/routes/instance/httpapi/handlers/*`
- `packages/opencode/src/server/routes/instance/httpapi/middleware/*`
- `packages/opencode/src/session/*`
- `packages/opencode/src/session/message-v2.ts`
- bus/global event source files
- diagnostic/stream instrumentation files or their `v1.15.10` equivalents
- generated OpenAPI/SDK files if custom HttpApi route generation requires them

Mandatory custom seam dispositions:

- Port `/session/{id}/turns` and its supporting work-boundary facts.
- Port compaction replay metadata, including `compaction_replay` semantics needed by `/turns`.
- Port `/session/{id}/context/stage` and staged-context prompt injection.
- Port `/session/{id}/context/stage/{contextId}` clearing semantics.
- Port `/session/{id}/compacted_range` if compaction recall remains claimed.
- Port `/debug/stream-diagnostics` if diagnostics remain claimed.
- Port the whole stream-diagnostics chain, not just the HTTP route:
  - env flag/schema marker;
  - prompt correlation header;
  - provider stream and processor instrumentation;
  - session update and bus instrumentation;
  - `/event` and `/global/event` correlation;
  - sanitized aggregate snapshots and retention boundaries.
- Disposition `/session/{id}/context/history`:
  - prove no current parent runtime dependency;
  - either retire it and update stale docs/tests, or port it as a compatibility alias if a current contract still depends on it.
- Preserve current visible context behavior through `POST /session/{id}/message` with `noReply = true`.

HttpApi/security/customization requirements:

- Decode/normalize the current escaped `x-opencode-directory` input once before instance loading and event directory emission.
- Preserve canonical directory values in global event envelopes for all consumed session/operator events.
- Keep Basic auth behavior and prove wrong/missing auth fails closed.
- Do not make OpenCodeAvalonia use query `auth_token`; if upstream keeps it, treat it as an upstream surface and prove OpenCodeAvalonia does not log, expose, or depend on it.
- Treat `workspace` query, `OPENCODE_WORKSPACE_ID`, `OPENCODE_EXPERIMENTAL_WORKSPACES`, remote workspace proxying, and control-plane workspace behavior as unsupported for built-in OpenCodeAvalonia unless explicitly promoted. Scrub, disable, or fail closed for the built-in path rather than silently changing shared-sidecar isolation semantics.
- Review new target-sidecar `OPENCODE_*` flags and expand the shared lease environment fingerprint or launch scrubbing for behavior-changing values such as workspace, DB/config directory, auth/config content, provider, permission, and experimental flags.
- Ensure PTY ticket/public UI auth bypasses cannot be used through any OpenCodeAvalonia public surface and fail closed when unauthenticated.

Message/session behavior to re-audit in source:

- `MessageV2` part shapes, especially `patch` parts, richer tool/media fields, image/file result parts, nested provider error fields, and unknown part handling.
- Final-output detection for `finish: tool-calls`, summaries, continues, no-reply visible context, patch/tool messages, tail-turn compaction, and replay prompts.
- Approval/question events and route reads under the new HttpApi handlers.
- `session.status`, `session.idle`, `session.created/updated/deleted`, `session.compacted`, `session.diff`, `session.error`, `message.*`, `permission.*`, `question.*`, and `todo.updated` event payloads.

Upstream source proof before parent gitlink advance:

- Focused upstream tests for touched session, compaction, diagnostics, event, auth, HttpApi, and staged-context behavior.
- Upstream typecheck for touched package(s).
- Dedicated upstream HttpApi route exercise (`test:httpapi` or current equivalent) when available.
- Generated OpenAPI route inventory includes current consumed routes and custom route schemas.
- Upstream branch pushed to `Simoyd/opencode` and exact commit fetchable before parent gitlink update.

### 2. Parent Repo Runtime Refactors

After upstream source proof and reachable fork commit:

- Advance parent `upstream/opencode` gitlink to the pushed/fetchable custom fork commit.
- Update `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`:
  - version family prefix;
  - release/dev versions;
  - expected fork commit;
  - release tag/repository/provenance messages;
  - no official sidecar acceptance;
  - no arbitrary custom suffix acceptance.
- Update every sidecar-producing path:
  - `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs` default dev version and stamp identity inputs;
  - `scripts/ensure-opencode-dev-sidecar.ps1` or make it explicitly obsolete/fail closed if no longer supported;
  - app-local/runtime native asset metadata if any path-sensitive constants exist.
- Refresh dev-source launch guardrails in `OpenCodeServerProcess` so official `v1.15.10` source cannot pass as a custom dev fork; include new custom seam/version/provenance markers.
- Update runtime tests that assert exact versions, release URIs, expected fork commit, accepted/rejected sidecar identity, provenance stamps, and stale official-cache rejection.

Runtime route inventory to audit against OpenAPI and live sidecar behavior:

- `/global/health`
- `/global/event`
- `/event?sessionID=...`
- `/event`
- `/debug/stream-diagnostics`
- `/session`
- `/session/status`
- `/session/{id}`
- `/session/{id}/message`
- `/session/{id}/message/{messageId}`
- `/session/{id}/prompt_async`
- `/session/{id}/context/stage`
- `/session/{id}/context/stage/{contextId}`
- `/session/{id}/turns`
- `/session/{id}/compacted_range`
- `/session/{id}/todo`
- `/session/{id}/children`
- `/session/{id}/abort`
- `/session/{id}/command`
- `/session/{id}/shell`
- `/session/{id}/summarize`
- `/session/{id}/revert`
- `/session/{id}/unrevert`
- `/session/{id}/fork`
- `/session/{id}/share` POST/DELETE
- `/permission`
- `/permission/{id}/reply`
- `/question`
- `/question/{id}/reply`
- `/question/{id}/reject`
- `/provider`
- `/agent`
- `/command`
- `/find/file`

Runtime parser/state refactors:

- Update message/part parsers for latest `MessageV2`, including `patch` parts and richer tool/media/image/file/provider-error content.
- Preserve unknown-part fail-safe behavior, but do not silently hide user-visible tool/progress data if latest sidecar emits stable fields needed by current transcript visibility.
- Re-audit provider/model/agent/command bootstrap parsing and stale imported capability scrubbing.
- Re-audit runtime action availability and route execution for compact/summarize, undo/redo, fork, share/unshare, command, and shell.
- Re-audit approval/question lifecycle so resolved pending requests cannot be resurrected by stale repair refreshes.
- Re-audit advanced external `ServerEndpoint` mode and direct per-session `/event` compatibility; filtered query failure must fall back safely to unfiltered local filtering or fail closed with clear route state.
- Re-audit snapshots:
  - old-identity imported provider/model/agent/command/action/todo/child rows are historical only;
  - route states are recomputed from current bootstrap;
  - valid local work-boundary facts remain projection-only unless current `/turns` support is proven.
- Re-audit streaming diagnostics redaction and raw-payload suppression.

### 3. Artifact, Release, And Provenance

- Build current-RID custom dev sidecar only after the parent gitlink records the new upstream commit, because repo-recorded ensure paths require submodule `HEAD` to match the parent gitlink.
- The final dev artifact proof must record:
  - sidecar `--version` = `1.15.10-avalonia.dev`;
  - parent gitlink;
  - upstream commit;
  - runtime identifier;
  - executable SHA-256;
  - stamp identity hash;
  - toolchain versions;
  - app-local or override path used for live tests.
- If resolver accepts a new release identity, publish custom release assets for the advertised resolver asset names or stop blocked before claiming completion.
- Release artifact proof must record:
  - GitHub release/tag/ref in `Simoyd/opencode`;
  - asset names;
  - checksums/provenance;
  - exact upstream fork commit;
  - fetchability from configured/approved remote;
  - parent resolver constants matching the release identity.
- Do not merge/push the parent repo integration branch with a submodule gitlink that is not fetchable from the approved upstream remote/ref.

### 4. Parent Tests And Validation

Minimum automated validation before support claim:

- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Full suite or every matching slow risk group required by touched areas. At minimum plan for:
  - `Risk=RuntimeSidecar`
  - `Risk=RuntimePolling`
  - `Risk=TranscriptRendering` if transcript/message/parser/projection changes materially
  - `Risk=TranscriptScroll` if transcript behavior affects scrolling/bottom-follow
  - `Risk=ControlRichSurface` if control surface behavior changes
- Rerun exact failed tests after root-cause fixes.

Live current-RID custom sidecar proof must cover:

- Selected version/provenance and official-sidecar rejection.
- Missing/invalid `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` failure behavior.
- Loopback-only managed startup and generated Basic auth.
- Wrong/missing auth for root, instance, raw, v2, `/doc`, public UI assets, PTY ticket paths, `/global/event`, and normal route calls.
- No `auth_token` use by OpenCodeAvalonia and no credential/token leakage.
- Shared sidecar leasing under concurrent cold start.
- Auth/startup failure cleanup after lease acquisition.
- Global-event auth failure after startup fails closed.
- Cancellation during startup does not strand leases/processes.
- Managed built-in path does not silently fall back from `/global/event` to per-session `/event`.
- Same-workspace and cross-workspace sessions share one compatible process without directory/session leakage.
- Workspace paths with spaces and percent-like characters.
- Directory-bearing and directoryless `server.connected` behavior.
- `/global/event`, `/event?sessionID=...`, and `/event` probes.
- Full route inventory listed above.
- Visible context no-reply append.
- Staged context inject/clear behavior.
- Runtime actions: compact/summarize, undo/redo, fork, share/unshare.
- Approval/question reply/reject scoping and stale-refresh race prevention.
- Cancellation/abort and final refresh.
- Fake-provider plain text, provider stream errors, cancellation, final refresh, title/model/agent propagation, tool/media/image/file parts, and typed error handling.
- `/turns` route-backed projection, compaction replay, final-output visibility, tail compaction, malformed/stale fallback-to-raw behavior.
- `/session/{id}/compacted_range` if compaction recall remains claimed.
- `/debug/stream-diagnostics` if diagnostics remain claimed, including correlation and aggregate snapshot retention.
- Redaction with synthetic secret sentinels across startup errors, transport errors, diagnostics, snapshots, stream diagnostics, provenance, logs, and exported debug surfaces.

Failure triage rules:

- Any failed build/test/live proof blocks completion until fixed or explicitly recorded as out of scope by user decision.
- Intermittent failures are real until investigated and rerun exactly.
- Missing custom artifact, dev-source-only proof, official sidecar acceptance, auth fail-open, workspace/session leakage, raw credential/diagnostic leakage, unsupported custom route claims, or release identity without artifact provenance are hard blockers.
- Do not report source-only or fake-server proof as live sidecar proof.

### 5. Docs And Contract Updates

Update docs in the same implementation task after behavior/proof is true:

- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md` if route state, optional session interfaces, diagnostics, compaction recall, work-boundary semantics, provider/model bootstrap, snapshots, or lifecycle behavior changes.
- `docs/reference/transcript-projection.md` if `/turns`, compaction, replay, final-output, or fallback projection changes.
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- `docs/reference/desktop-parity-seams.md` only if route/event parity posture changes; do not widen shell scope.
- `docs/playbooks/docs-maintenance.md` first-RC sidecar wording if the selected identity changes.
- Sidecar policy/version-lock/current-RID decision docs that name `1.14.24-avalonia.*`, with supersession notes rather than deleting history.
- `README.md` and `NOTICE` only if public package/version/sidecar truth changes.
- `plans/README.md` route/index entries if this plan becomes implementation authority or is superseded.

## Acceptance Criteria

- Upstream fork branch is based on official tag commit `d74d166...`, includes the custom sidecar port, and is pushed/fetchable from `Simoyd/opencode`.
- Parent `upstream/opencode` gitlink records that fetchable custom fork commit.
- Resolver, ensure tooling, legacy script/fail-closed path, tests, docs, and sidecar identity constants all agree on the new `1.15.10-avalonia.*` identity.
- Current OpenCodeAvalonia public/advanced contracts continue to work or fail closed exactly as documented.
- All existing custom sidecar seams are ported or explicitly retired with proof and docs updates.
- All consumed routes are audited against generated OpenAPI and live artifact behavior.
- Current-RID custom sidecar artifact proof passes with dev-source launch disabled.
- Release identity is not accepted until published/proven custom assets exist; otherwise implementation stops blocked.
- Required automated tests and risk/live proof pass after final parent gitlink and final artifact identity.
- Docs reflect current truth and historical docs are not misleading.

## Known Blockers For Later Implementation

| Blocker | Why It Blocks Completion | Default Handling |
| --- | --- | --- |
| Missing upstream fork publish authorization | Parent gitlink must point to fetchable commit before merge/push. | Stop blocked; do not record local-only gitlink. |
| Missing custom release asset publication authority | Resolver release identity validates release artifacts without dev stamp, so accepting an unpublished release identity is unsafe. | Stop blocked or get explicit user scope change; do not silently dev-only downgrade. |
| Missing current-RID sidecar build prerequisites | Runtime route/event claims require live selected-artifact proof. | Stop blocked; source/fake tests are supplemental only. |
| Plain `v1.15.10` ref unavailable locally | Wrong ref can select package version `1.15.9` target commitish. | Use exact tag commit or normalize refs in write mode. |
| Official source/binary accidentally accepted | Violates repo sidecar policy. | Add guard tests and fail closed. |

## Upstream Features Awareness, Not Current Update Obligations

These are useful to know but should not be implemented as part of the sidecar update unless needed by existing behavior or separately promoted:

- `v2.model.list` wrappers and broad v2 route adoption.
- MCP control/OAuth/status UI.
- PTY terminal/WebSocket UI.
- LSP/Roslyn user-facing integration.
- Desktop v2 shell surfaces, titlebar/home/log export/menu/clipboard/notification behavior.
- Background subagents, scout/reference repos, session warping, pinned sessions, TUI diff viewer, minimal thinking UI, and shell selection UX.
- Provider/account UX or credential ownership for xAI Grok OAuth, DigitalOcean, NVIDIA headers, Mistral, websearch rollout, or other provider changes.

## Implementation Handoff Checklist

- Upstream branch/ref:
- Upstream base commit:
- Upstream custom commit:
- Parent gitlink commit:
- Parent task branch/commit:
- New release identity:
- New dev identity:
- Current-RID artifact path:
- Artifact SHA-256:
- Release asset URLs/checksums:
- Validation commands/results:
- Live sidecar proof path/results:
- Docs updated:
- Manual blocker ledger status:
- Protected root/submodule alignment status if merged:

Partial implementation evidence from this narrowed upstream-source pass:

- Upstream branch/ref: local `ai/oca-v1.15.10-sidecar` in `upstream/opencode`.
- Upstream base commit: `d74d166acf40e51146f8547216913a4e787a4bc1` (`v1.15.10`).
- Upstream custom commit: local `b141ad24d` (`Harden Avalonia sidecar auth edge cases`), not pushed/fetchable yet; it is based on local `0aa10a4fe` (`Port Avalonia sidecar seams to v1.15.10`).
- Current review/validation fix upstream custom commit: local `6b9b5b22d` (`Avoid duplicate global stream diagnostics`), not pushed/fetchable yet; it is based on local `346382510` (`Restore Avalonia stream diagnostics chain`).
- Parent gitlink commit at the end of the narrowed upstream-source pass: not advanced/committed in parent; parent worktree only recorded a dirty submodule gitlink.
- Parent task branch/commit: not committed by instruction.
- Validation commands/results: `bun install --frozen-lockfile` passed; `bun run typecheck` passed; `bun run test:httpapi` passed with `mode=coverage selected=156 scenarioTimeout=30s effectRoutes=138 missing=0 extra=0`; targeted `bun test test/server/httpapi-session.test.ts test/server/httpapi-instance-context.test.ts test/server/httpapi-workspace-routing.test.ts test/server/httpapi-promptasync-context.test.ts test/session/prompt.test.ts` passed with `89 pass`, `0 fail`, `356 expect() calls`; `git diff --check` passed.
- Live sidecar proof path/results: not run; no current-RID artifact/runtime support claim made.
- Docs updated at the end of the narrowed upstream-source pass: only this execution ledger; parent product docs were not updated in that earlier pass because parent runtime/artifact truth had not changed yet.
- Manual blocker ledger status at that earlier pass: upstream publication, parent gitlink/runtime/docs work, local current-RID artifact proof, and release publication were still outside that narrowed upstream-source scope; the follow-up parent lane later cleared parent work and local dev current-RID proof only.

Parent implementation evidence from the follow-up parent integration lane:

- Parent gitlink commit: local parent handoff commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0` records `upstream/opencode` at `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` with matching resolver/docs/parser/test updates.
- Parent runtime identity: `OpenCodeRuntimeSidecarResolver` now selects release `1.15.10-avalonia.20260524.1`, dev `1.15.10-avalonia.dev`, repository `Simoyd/opencode`, and expected fork commit `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`.
- Parent launch environment: built-in launches now set `OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING=1`, scrub inherited unsupported workspace/storage/permission/pure/broad-experimental OpenCode env flags, and fingerprint allowed inherited config/auth/model/runtime sidecar inputs for shared-lease isolation; dev-source launch now checks the `1.15.10` package version plus custom route/diagnostic/workspace-routing markers instead of accepting compaction markers alone.
- Parent tooling: `.NET` sidecar ensure and legacy PowerShell ensure default to `1.15.10-avalonia.dev`.
- Parent tooling race fix: `.NET` sidecar ensure now takes a repo-local file lock under `artifacts/opencode-sidecars/dev/.ensure.lock` so parallel sample project builds serialize submodule update/build/copy work instead of racing on the submodule index.
- Parent parser/API audit: no public contract shape was added in this lane; existing MessageV2 parsing remains fail-safe for unknown part kinds, visible context still uses `POST /session/{id}/message` with `noReply = true`, staged context uses provider-only `context/stage`, and route/event paths match the ported upstream custom routes. Local dev live artifact proof is recorded below; release artifact/provenance claims remain blocked.
- Release artifact proof: not run/not available; selected release identity is recorded but release assets/publication/provenance remain blockers.
- Live sidecar proof path/results: passed for the local current-RID dev artifact after parent commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0`; `dotnet build OpenCodeAvalonia.sln` rebuilt and smoke-tested `1.15.10-avalonia.dev`, wrote cache stamp `artifacts/opencode-sidecars/dev/1.15.10-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json`, and refreshed DebugHost/Zellij app-local `runtimes/linux-x64/native/opencode` binaries. Stamp evidence: `devVersion=1.15.10-avalonia.dev`, `runtimeIdentifier=linux-x64`, `parentGitlink=6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, `upstreamCommit=6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, `version=1.15.10-avalonia.dev`, executable SHA-256 `3C268285713F9C452CA60E09FDCA37B00F4D69DBA9EF634AAA32164277CB9A58`; cache and DebugHost app-local `opencode --version` both returned `1.15.10-avalonia.dev`.
- Parent validation commands/results: `dotnet build OpenCodeAvalonia.sln` failed before the ensure lock fix because parallel sample project sidecar ensure invocations raced on `upstream/opencode/index.lock` while parent `HEAD:upstream/opencode` still named the old gitlink; after the review-fix lane, `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow&FullyQualifiedName!~SidecarGitlinkMatchesResolverExpectedCommit"` passed with `318` tests; `git diff --check` passed in parent and upstream; unresolved-conflict check passed. After parent handoff commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0`, `git diff --check` passed, conflict-marker scan passed, `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed, `dotnet build OpenCodeAvalonia.sln` passed and rebuilt the current-RID dev sidecar, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed with Runtime `17` tests, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with LspBroker `13`, Core `15`, Runtime `320`, Controls `227`, DebugHost `22`, and ZellijSampleHost `88` tests.
- Upstream review-fix validation commands/results: `bun install --frozen-lockfile` passed; `bun run typecheck` passed; `bun run test:httpapi` passed with `157` scenarios in coverage/auth/effect modes; `bun test test/server/httpapi-authorization.test.ts test/server/httpapi-ui.test.ts test/server/httpapi-listen.test.ts` passed with `30` tests; upstream `git diff --check` passed.

## Flat Done Ledger

- [x] Created isolated task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-upstream-opencode-update-plan` on branch `ai/upstream-opencode-update-plan` from fetched `origin/dev`.
- [x] Initialized `upstream/opencode` at current parent gitlink `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` without changing the parent gitlink.
- [x] Confirmed latest official upstream release `v1.15.10` through GitHub release metadata during the initial analysis pass.
- [x] Fetched official release refs into the submodule for analysis only during the initial analysis pass: `v1.14.24` and `v1.15.10`.
- [x] Compared current fork patches, official baseline, and latest release source layout.
- [x] Ran the initial two read-only investigation lanes:
  - `session-id-0816`: sidecar/runtime/API/event impact.
  - `session-id-0815`: feature/user-facing delta review.
- [x] Ran six max-confidence read-only review lanes:
  - `session-id-0814`: upstream HttpApi/custom seam port.
  - `session-id-0813`: runtime contracts/parsers/state.
  - `session-id-0812`: validation/proof quality.
  - `session-id-0811`: security/isolation/auth/concurrency.
  - `session-id-0810`: product boundary/docs/no-deferral.
  - `session-id-0809`: artifact/workflow/provenance.
- [x] Synthesized findings into this no-deferral implementation/refactor plan.
- [x] Checked out local submodule implementation branch `ai/oca-v1.15.10-sidecar` from exact target commit `d74d166acf40e51146f8547216913a4e787a4bc1`.
- [x] Ported upstream custom source seams for `/session/{id}/turns`, staged provider-only context, compacted range recall, stream diagnostics, `/event` filtering/instrumentation, `/global/event` instrumentation, auth hardening, and workspace-routing isolation controls.
- [x] Retired `/session/{id}/context/history` for this source pass after confirming no active source dependency emerged.
- [x] Added upstream source exercise coverage for the custom routes and workspace-routing fail-closed behavior.
- [x] Removed generated untracked `packages/opencode/config.json` after validation classified it as a local test artifact.
- [x] Created local upstream submodule commit `0aa10a4fe` on `ai/oca-v1.15.10-sidecar`; it is not pushed/fetchable yet.
- [x] Created follow-up local upstream submodule commit `b141ad24d` on `ai/oca-v1.15.10-sidecar` for review fixes to Basic-only auth tests/comments, PTY Basic-auth connection proof, public UI auth proof, and typed staged-context 400 behavior; it is not pushed/fetchable yet.
- [x] Created follow-up local upstream submodule commit `346382510` on `ai/oca-v1.15.10-sidecar` for the restored live stream-diagnostics producer chain; it is not pushed/fetchable yet.
- [x] Created follow-up local upstream submodule commit `6b9b5b22d` on `ai/oca-v1.15.10-sidecar` to keep `global.bus` owned by `bus/global.ts` without a duplicate `bus/index.ts` producer; it is not pushed/fetchable yet.
- [x] Updated parent resolver selected identity to release `1.15.10-avalonia.20260524.1`, dev `1.15.10-avalonia.dev`, and expected fork commit `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`.
- [x] Updated sidecar-producing defaults in `tools/OpenCodeAvalonia.SidecarEnsure` and `scripts/ensure-opencode-dev-sidecar.ps1` to `1.15.10-avalonia.dev`.
- [x] Updated built-in launch environment to enable upstream workspace-routing fail-closed behavior, scrub inherited unsupported OpenCode workspace/storage/permission/pure/broad-experimental env flags, and fingerprint allowed inherited sidecar behavior inputs that may legitimately affect a shared process.
- [x] Strengthened dev-source launch validation to require the `1.15.10` package version plus custom route, staged-context, diagnostics, and workspace-routing markers.
- [x] Updated parent runtime tests and sidecar identity docs/decision supersession notes for the new selected identity.
- [x] Added a repo-local interprocess lock to `.NET` sidecar ensure after the default solution build exposed parallel sample-project ensure races against the submodule index.
- [x] Ran parent compile validation with sidecar ensure disabled and fast runtime validation excluding the commit-state gitlink gate.
- [x] Ran review-fix upstream validation: frozen-lockfile install, typecheck, HttpApi route exercise coverage/auth/effect, focused auth/UI/listen tests, and diff whitespace checks.
- [x] Created parent handoff commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0` recording the `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` submodule gitlink with matching resolver/docs/parser/test updates.
- [x] Rebuilt and smoke-tested the local current-RID `linux-x64` dev sidecar from committed parent state; cache stamp records `devVersion=1.15.10-avalonia.dev`, `parentGitlink=6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, and executable SHA-256 `3C268285713F9C452CA60E09FDCA37B00F4D69DBA9EF634AAA32164277CB9A58`.
- [x] Ran post-commit parent validation from committed state: diff whitespace check, conflict-marker scan, no-sidecar solution build, default sidecar-ensure solution build, `Risk=RuntimeSidecar` against the app-local artifact with dev-source launch disabled, and `Speed!=Slow` fast suite.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed For | Current State | Bypass/Decision | Status |
| --- | --- | --- | --- | --- | --- |
| Separate implementation authorization | Product/workflow decision | Any code/submodule/artifact changes | User authorized this parent implementation lane | Local parent staging/commit is in scope for this lane; upstream publication and parent integration remain separate closeout steps | Clear for this lane |
| Upstream fork branch push | External mutation | Fetchable parent gitlink | Local upstream commit `6b9b5b22d` exists but is not pushed | Required before parent integration/merge | Blocked |
| Parent task-branch staging/commit | Workflow/handoff | Durable parent gitlink/resolver/docs handoff and gitlink-state tests | Parent handoff commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0` records the gitlink/resolver/docs/parser/test changes; this ledger update is a follow-up local commit | Required before parent integration; integration still requires upstream publish first | Clear for local handoff |
| Custom release publication credentials/authorization | External mutation/resource | Release identity acceptance and release-artifact availability claims | Not available/proven in this lane | Full release path is default; stop blocked if unavailable | Blocked |
| Current-RID custom sidecar build prerequisites | Runtime artifact proof | Local dev current-RID runtime proof | Passed for the local `linux-x64` dev artifact after parent commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0`; release assets remain unpublished/unproven | Use local dev artifact proof only for this handoff; release publication remains blocked separately | Clear for local dev current-RID proof |
| Real provider credentials/accounts | External resource | Only real-provider-quality claims | Not needed for route fake-provider proof | Use fake provider unless real-provider scope is promoted | Future/out of current update unless promoted |
| Manual UI smoke | Manual validation | DebugHost/Zellij visual claims | Not run by agent | Operator-owned unless explicitly delegated | Future/out of update unless promoted |

## Validation For This Parent Implementation Lane

- Failed earlier: `dotnet build OpenCodeAvalonia.sln` failed in sample-project sidecar ensure because two ensure invocations raced on the submodule index while parent `HEAD:upstream/opencode` still recorded the old gitlink; a repo-local ensure lock was added afterward, and later post-parent-commit validation rebuilt and smoke-tested the local dev current-RID artifact.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Failed earlier as expected for commit-state gate: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow"` failed only at `OpenCodeRuntimeSmokeTests.SidecarGitlinkMatchesResolverExpectedCommit` because the parent gitlink had not been committed yet and the guard reads `HEAD:upstream/opencode`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow&FullyQualifiedName!~SidecarGitlinkMatchesResolverExpectedCommit"` (`317` passed, `0` failed).
- Passed: `git diff --check`.
- Passed: unresolved-conflict check (`git diff --name-only --diff-filter=U`) produced no files.
- Passed later after parent handoff commit: local dev current-RID selected sidecar artifact proof; release assets/provenance remain unpublished/unproven.
- Passed: `bun install --frozen-lockfile` in `upstream/opencode` after validation exposed duplicate Effect package installs in `node_modules`.
- Passed: `bun run typecheck` in `upstream/opencode`.
- Passed: `bun run test:httpapi` in `upstream/opencode/packages/opencode` (`157` route scenarios in coverage/auth/effect modes, `0` failed).
- Passed: `bun test test/server/httpapi-authorization.test.ts test/server/httpapi-ui.test.ts test/server/httpapi-listen.test.ts` in `upstream/opencode/packages/opencode` (`30` passed, `0` failed).
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Speed!=Slow&FullyQualifiedName!~SidecarGitlinkMatchesResolverExpectedCommit"` (`318` passed, `0` failed).

Review/validation fix lane evidence:

- Started from clean parent branch `ai/upstream-opencode-update-plan` at `e8f9cc28a34b843fa8049a2156960f3490ad68af` and clean submodule branch `ai/oca-v1.15.10-sidecar` at `b141ad24d280d2fb62497a84c2feb4c3ef6c1ce6`.
- Re-ported missing sanitized stream-diagnostics producers onto the v1.15.10 source shape in `session/llm.ts`, `session/processor.ts`, `session/session.ts`, and `bus/index.ts` so the expected provider, processor, session update, bus publish, global bus, route write, runtime receive, and projection-growth chain can be observed without recording raw text or payload bodies.
- Updated the parent C# parser to accept nested model shape `{ id, providerID, variant }` as well as the existing nested `{ providerID, modelID }` and top-level `{ providerID, modelID }` shape; added focused message metadata and catalog-reference coverage.
- Created local upstream submodule commit `3463825105560df49ad07d9a1ca5521b5c63d55a` on branch `ai/oca-v1.15.10-sidecar` for the restored producer chain, then local upstream commit `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` to remove a duplicate `global.bus` record after confirming `bus/global.ts` already owns that hop.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimePreservesAssistantNestedModelShapeInMessageMetadata|FullyQualifiedName~RuntimeListsAndGetsWorkspaceSessionCatalogThroughRoutes" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`2` passed, `0` failed).
- Failed, then exact rerun passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow&FullyQualifiedName!~SidecarGitlinkMatchesResolverExpectedCommit" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed Core `15`, LspBroker `13`, Runtime `319`, DebugHost `22`, and ZellijSampleHost `88`, but failed Controls `1`/`227` in `OpenCodeControlTests.EmptyAssistantLiveTailShowsProtocolNoticeAfterLaterMessageArrives` with an Avalonia headless cross-thread access error; exact rerun of that Controls test passed (`1` passed, `0` failed).
- Passed: `bun run typecheck` in `upstream/opencode`.
- Passed: `bun test test/server/httpapi-event-diagnostics.test.ts` in `upstream/opencode/packages/opencode` (`6` passed, `0` failed).
- Passed: `bun run test:httpapi` in `upstream/opencode/packages/opencode` (`157` route scenarios in coverage/auth/effect modes, `0` failed).
- Passed: upstream `git diff --check`.
- Passed: parent `git diff --check` and unresolved-conflict check.
- Passed after parent handoff commit `1759c13a52647a14ecca9e2012dc1db0b46ed6b0`: `git diff --check` and conflict-marker scan.
- Passed after parent handoff commit: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed after parent handoff commit: `dotnet build OpenCodeAvalonia.sln`; rebuilt the current-RID dev sidecar, wrote `artifacts/opencode-sidecars/dev/1.15.10-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json`, refreshed app-local DebugHost/Zellij binaries, and smoke-tested `opencode --version` as `1.15.10-avalonia.dev`.
- Artifact provenance after parent handoff commit: stamp `devVersion=1.15.10-avalonia.dev`, `runtimeIdentifier=linux-x64`, `parentGitlink=6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, `upstreamCommit=6b9b5b22d3cca9c119188f7fb1ce02bff22f523b`, cache executable SHA-256 `3C268285713F9C452CA60E09FDCA37B00F4D69DBA9EF634AAA32164277CB9A58`; cache and DebugHost app-local `opencode --version` returned `1.15.10-avalonia.dev`.
- Passed after parent handoff commit: `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/OpenCodeAvalonia-upstream-opencode-update-plan/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`17` Runtime tests passed; other assemblies had no matching tests).
- Passed after parent handoff commit: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` (LspBroker `13`, Core `15`, Runtime `320`, Controls `227`, DebugHost `22`, ZellijSampleHost `88`; `0` failed).
- Remaining blockers: upstream publish/fetchability, release assets/provenance/publication, parent remote push/merge, and manual UI smoke remain out of scope for this lane.
