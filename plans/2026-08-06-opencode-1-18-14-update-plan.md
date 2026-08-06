# OpenCode 1.18.14 Sidecar Update Plan

**Status:** QA-complete local candidate after bounded proof-routing repair; final coordinator/scout acceptance external; publication deferred/not requested
**Date:** 2026-08-06
**Plan owner:** `@design`; execution/QA continuation owner: `@qa-general`
**Implementation target:** Update the repo-selected custom OpenCode sidecar from `1.18.13-avalonia.dev` to `1.18.14-avalonia.dev` while preserving the repository's exact source/version/RID/name/hash/provenance lock and current first-RC boundaries.

## Decisions for Review

- none

## Blockers

- none

## Execution And QA Ledger

### Candidate identity and lineage

- Parent stable baseline: `a7b4b5a19de79b3c304e2fcb757edaa887fa22fd`; inherited provisional parent commit: `b468f0e6d57271b6816f0cdb9c0fa8f2c84943ae`.
- Exact prior selected upstream source: `991fec4af71712df630d480b7d9cffa0b90fe85f`; exact official `v1.18.14`: `65cf14df16c191f3e9684f0d9a8bae69103ced6d` with parent `709c195905c260299facd5b566d9ab537c48c3bc`, package `1.18.14`, and root `packageManager` Bun `1.3.14`.
- Real two-parent target merge: `1d1eae1d1032687392133b833ae69972d2e8818f`, parents `991fec4af71712df630d480b7d9cffa0b90fe85f` and `65cf14df16c191f3e9684f0d9a8bae69103ced6d`, tree `f66e9e62987c267cfced433924d3f9d7f6377b3e`.
- Final selected upstream QA commit `Q`: `1fb6fc040a18c7557512e173f37e8ac97931db40`, parent `1d1eae1d1032687392133b833ae69972d2e8818f`, tree `98f5d9242bcee278d7e5dce5959bfd4837aa6fcc`, local branch `avalonia/opencode-1-18-14`.
- Ancestry proof passed for exact target, prior selected source, typed-continuity and permission-lifecycle parents, provider-catalog, atomic Tool, gated Task, and selected-SDK anchors. Configured upstream remote remained `https://github.com/Simoyd/opencode.git`; no configured remote was changed.
- Final stamped development identity is `1.18.14-avalonia.dev`. Parent gitlink, Runtime pin, SidecarEnsure pin/help, current fixtures, current docs, stamps, authority, and artifact must all agree on `Q`.

### Upstream repair and proof history

- The target/custom merge retained M1–M6 owners. QA added only evidence-backed repairs: current `MessageV2.parts({ sessionID, messageID })`; one CLI terminal-error emission owner; interrupt-only `InstanceState` disposal acceptance while preserving typed failures/defects; direct Bun CLI test subprocesses with scrubbed inherited environment and explicit isolated overrides; complete proxy 502 body/content-type and 2,000-character log-bound proof; current event-manifest count; deterministic file-mode expectation; MCP test-fiber settlement; and scoped core catalog tests so service-layer finalizers complete before test teardown.
- Earliest focused processor proof passed 32 tests / 162 assertions after the TS2345 repair. Workspace proxy proof passed 6 tests. Combined target regressions passed 190 tests / 8 files. Retained custom mechanism regressions passed 537 tests / 29 files.
- Frozen install passed with existing Bun `1.3.14` and no dependency changes. OpenCode package typecheck passed. The full OpenCode package suite converged from an initial 3,127 passed / 191 failed, then two and one residual failures, to 3,319 passed / 22 skipped / 1 todo / 0 failed; every repaired residual received an exact rerun. `bun run test:httpapi` passed 216/216.
- Client generated check/typecheck/tests passed with 16 tests and no drift. Canonical legacy SDK build passed with no drift. Root typecheck passed 30/30. SDK-local typecheck and test passed 1/1. Core migration check and typecheck passed.
- The first full core run reached 1,088 passed / 2 failed in `packages/core/test/catalog.test.ts` because transform finalizers outlived the test service layer. The scoped test repair then passed the exact file 13/13 and the full core suite 1,090/1,090.
- Exact source build `OPENCODE_VERSION=1.18.14-avalonia.dev bun run build --single --baseline --skip-install` passed under Bun `1.3.14`; current and baseline `linux-x64` smoke reported `1.18.14-avalonia.dev`, and no tracked generated drift appeared.
- An initial exact core invocation could not start because noninteractive `PATH` omitted the existing Bun installation. The repository-documented existing `$HOME/.bun/bin` route was used; no installation, fallback artifact, or environment-policy weakening occurred. An accidental earlier root `bun run test` reached the intentional root guard and is not counted as an accepted test route.
- Upstream commit preflight found no conflicts, secret signatures, generated tracked noise, or unrelated paths. The final upstream working tree is clean. No amend, reset, rebase, force, push, or publication occurred.

### Parent/artifact status at the pre-artifact commit boundary

- Parent identity owners and controlled current fixtures are aligned to `Q` / `1.18.14-avalonia.dev`; intentional historical and malformed/stale negative evidence is retained.
- Current docs route selected-source/artifact truth to this ledger. The v1.18.13 and compaction ledgers remain historical component evidence and retain their immutable artifact identities/hashes.
- SidecarEnsure requires a committed parent `HEAD:upstream/opencode`; aligned parent candidate `5f6b072c5a347b2fa8283e918e2378ec4607bdb9` (parent `b468f0e6d57271b6816f0cdb9c0fa8f2c84943ae`, tree `82c1f97da2615f28ce743ad5638f19d5f34c6e5e`) recorded Q before forced artifact production.
- Publication, push, parent integration, protected-root sync, and cleanup are not requested. Windows current-RID/package/UI/managed-WSL live proof and `Risk=RuntimeWslLifecycle` are operator-owned and remain `not run`; real-provider response quality is `not applicable`.

### Immutable ignored artifact snapshot

All paths below are ignored by `.gitignore`'s `artifacts/` rule and are retained local QA evidence, not staged release payloads. Provenance is committed parent `5f6b072c5a347b2fa8283e918e2378ec4607bdb9`, exact gitlink/source Q, `1.18.14-avalonia.dev`, current portable artifact RID `linux-x64`, authoritative workspace `packages/opencode`, source-workspace-cold forced SidecarEnsure with retained dependency caches, and Bun `1.3.14`.

| Artifact | Size | Mode | SHA-256 / identity |
| --- | ---: | ---: | --- |
| `artifacts/opencode-sidecars/dev/1.18.14-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode` | 180,811,904 | `0755` | `8349B25079928313C6EF25A8B3FC27C2E4838DB2B37217E090F6DB54060CDF0C` |
| `artifacts/opencode-sidecars/dev/1.18.14-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` | 2,444 | `0600` | `2DA6DEAA7C5F61DA490EB650D9CDE82D95334F9B1DF1CC059191F5DDC005602F` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | 180,811,904 | `0755` | `8349B25079928313C6EF25A8B3FC27C2E4838DB2B37217E090F6DB54060CDF0C` |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,552 | `0600` | `168A1DCACE60B66E987EF6CE81F6B83E36E3256F389F0037206BBB164E4D6144` |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `2AE17232C30541F56BBFFA7DEC76C84DC21FFCD7A30AD321AA7C15A964D62194` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` | 180,811,904 | `0755` | `8349B25079928313C6EF25A8B3FC27C2E4838DB2B37217E090F6DB54060CDF0C` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | 2,565 | `0600` | `8B4A4D8A4610EB169D422F383450CA49B9BDF8D98B0ADE571D2D9F06B2E9BA5E` |
| `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/opencode-dev-sidecar.linux-x64.authority.json` | 231 | `0600` | `2AE17232C30541F56BBFFA7DEC76C84DC21FFCD7A30AD321AA7C15A964D62194` |

- Cache and cumulative app executable bytes are equal. Cache and app stamps share identity hash `F9CE4037AF740A0D88FDF216220EC98BFA871B594465DAD5411979FAF1FC9BB4` and agree on version, RID, Q, package `1.18.14`, dist `opencode-linux-x64-baseline`, executable `opencode`, and Bun `1.3.14`.
- The final live-test DebugHost executable is byte-equal to the forced cumulative executable, its stamp has the same identity hash, and its detached authority is byte-equal to the cumulative authority.
- Detached authority schema 1 agrees on `1.18.14-avalonia.dev`, `linux-x64`, Q, and executable SHA-256 `8349B250...CDF0C`.
- Normalization schema 2 has no mutable pins for this final lock, authoritative workspace `packages/opencode`, source lock SHA-256 `29E4AF81079A506C1BC0595EE9717D7662B25F4AB112AA0BCD9595B790449FE0`, plan fingerprint `CE96FAEDCBC818ADF075E49F2D9899A6BFA5406EFE313292B2281AB9C003F1DE`, and normalizer SHA-256 `E071322DCDDD6A6F4102207D879A115F67C884EF0D26CCAD0307CB81AE4D5C37`.
- Rehashing the selected checkout and parent inputs matched the stamp: root package `90619341668FADF9C36ADE81AAFF15B25309449842BFAC9AA453247FA1FB07CA`; OpenCode package `C82E6DA38F0B51CA6663AB44DE332DE5151403BF5BDB7131654F1A11E4FEEAF9`; lock `29E4AF81...49FE0`; build script `C98C068580FAAC0EBCADE9A1179827A24BD3F3102E6C08FEF637A0636FA9F19D`; SidecarEnsure source `53695D9A4CDB3182C53B2B919AFE25EB13494FF89C92614B7E9DC476D436774C`; project `FF04A717C75E771A70AD741E57C86F02FF35046EAECC3FDCFED836DEC9A18EE4`.
- Source-workspace-cold is proven because `--force` materialized a fresh disposable exact-gitlink workspace and reran frozen install/build. Dependency-cache-cold is not claimed.

### Parent validation results

| Command / proof | Result |
| --- | --- |
| Provisioning-disabled `dotnet build OpenCodeAvalonia.sln -m:1` | passed; 0 warnings, 0 errors |
| `dotnet test ...Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1` | passed; 350 passed, one expected Windows-only skip |
| Runtime deterministic `Speed!=Slow` project suite | passed; 1,463 passed, eight expected platform/fixture skips |
| Forced exact selected-source SidecarEnsure command | passed; exact artifact snapshot above |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | passed; 73/73 against the selected artifact |
| same helper with `Risk=RuntimeLifecycle` | passed; 12/12 |
| same helper with `Risk=RuntimeReconnect` | passed; 1/1 |
| same helper with `Risk=BuildIntegration` | passed; 1/1 |
| Final `dotnet build OpenCodeAvalonia.sln -m:1` | passed; 0 warnings, 0 errors |
| `bash scripts/run-fast-tests.sh` | passed; Core 36, Runtime 1,463 plus eight expected skips, Controls 608, DebugHost 89, Zellij 329, LSP Broker 13, deterministic LiveSmoke 30, shaping 5; 2,573 passed total |
| Final `bash scripts/run-slow-tests-with-sidecar.sh` | passed; Runtime 37 and Controls 21, 58/58 total |
| Windows current-RID/package/UI/managed-WSL live and `Risk=RuntimeWslLifecycle` | not run; operator-owned Windows-native boundary |
| Real-provider response quality/account/OAuth UX | not applicable; excluded from this deterministic selected-artifact update |

Every repository watchdog stage passed. No intermittent parent failure occurred. The only current-owner tooling interruptions were the documented noninteractive Bun `PATH` miss, a preflight shell-quoting typo before mutation, and two metadata-summary parser schema assumptions after artifact bytes/hashes were already established; corrected exact reads passed and did not alter the candidate or artifact.

### Mechanism closure inventory

- **M1 complete:** Q has exact official target and prior selected source ancestry, retains required custom anchors, and is the sole gitlink/pin/version source identity.
- **M2 complete:** ACP connection/idle drain/cancel, input plus both cache classes, and selected two-argument global-event SDK call are source-tested and retained without polling or duplicate drain ownership.
- **M3 complete:** remote host directory/workspace stripping, complete 5xx status/body/type, 2,000-character logged-body bound, Basic auth, custom HttpApi, workspace routing, and global-event ownership are source- and artifact-proven without a raw-body parent surface.
- **M4 complete:** structured compatible midstream errors feed the existing retry classifier and sole processor settlement owner; no second retry/lifecycle owner exists.
- **M5 complete:** Runner/follow-up, atomic Tool/Task, compaction/catalog/order, typed/plugin provenance, Permission/Question/rejection/Ready mechanisms and reached Runtime consumers passed retained source, deterministic, live, risk, fast, and all-slow proof.
- **M6 complete:** xAI remains device-only source behavior; custom provider runtime catalog/default/context passed source and selected-artifact proof; no parent provider/account UX or real-provider claim was added.
- **M7 complete:** clean Q -> committed gitlink/pins -> forced exact current-RID artifact/stamps/detached authority -> live Runtime -> docs/ledger -> additive local commits. Publication remains a separate unrequested closeout.
- Same-mechanism sibling search is complete for every reached owner in M1–M7. No unresolved closure item, alternate owner, fallback, compatibility shim, dynamic negotiation, or multi-RID promotion remains.

## User Outcome

Produce an implementation-ready route for integrating OpenCode `1.18.14` into the repository-owned custom sidecar lineage, selecting one final upstream commit and stamped development identity, updating the parent repository's pins/contracts/docs/tests, and proving the exact current-RID sidecar artifact and supported Runtime behavior.

## Explicit Constraints

- Preserve the custom-sidecar-only built-in runtime; do not accept official, ambient, release-version-only, arbitrary-suffix, or dynamically negotiated sidecars.
- Preserve the 1:1 source/version/current-RID/executable-name/hash/build-provenance lock and immutable launch authority.
- Keep first-RC support current-RID-only; do not promote multi-RID packaging or publication.
- Perform upstream work only in the assigned task worktree's `upstream/opencode` checkout, commit it locally on an `avalonia/...` branch, and record the exact gitlink in a local parent candidate before artifact validation.
- Complete the local upstream-plus-parent unit without treating deferred publication as an implementation blocker.
- Use WSL-native tools only. Windows launch/lifecycle proof remains operator-owned and must not be attempted through Windows interoperability.
- Port the new release before refactoring: include only changes required by the 1.18.14 source/protocol/build delta and current repository contracts.

## Initial Scope

- Compare upstream OpenCode `v1.18.14` with the current repo-selected `v1.18.13`-based custom lineage.
- Reconcile the release delta with every current Avalonia fork patch and selected-sidecar contract.
- Select and locally commit the final custom upstream merge/repair commit.
- Update the parent gitlink, Runtime and SidecarEnsure source/version pins, controlled fixtures, tests, samples, and current authority documentation that names the selected identity.
- Build and stage a fresh current portable artifact-RID sidecar from the exact committed gitlink.
- Validate deterministic source/build checks, parent solution/fast tests, all affected risk-targeted slow tests, and the exact selected-artifact Runtime route.
- Record generated artifact identity/provenance evidence without staging generated binaries, stamps, receipts, or caches.

## Exclusions

- Publishing the upstream branch or parent repository unless separately authorized.
- Official OpenCode binary support, dynamic sidecar negotiation, compatibility with arbitrary OpenCode versions, or release-version-only acceptance.
- Multi-RID artifact production or first-RC support expansion.
- Unrelated upstream feature backports, product refactors, UI work, provider/account UX, or host-shell changes.
- WSL-to-Windows interoperability and Windows-native validation execution.

## Applicable Repository Authority

- `AGENTS.md`
- `plans/README.md`
- `docs/architecture/current-state.md`
- `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`
- `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`
- `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`
- `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`
- `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`
- `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md`
- `docs/playbooks/agent-workflow-scripts.md`
- `docs/playbooks/test-selection.md`
- Completed predecessor ledger: `plans/2026-08-04-opencode-1-18-13-update-plan.md`

## Operating Assumptions And Final Selections

- The target stamped custom identity is `1.18.14-avalonia.dev`; final selected source `Q` is `1fb6fc040a18c7557512e173f37e8ac97931db40`.
- The selected 1.18.14 tree requires Bun `1.3.14`; all accepted upstream proof uses that existing native version.
- The repository-selected current portable artifact RID in this WSL context is `linux-x64`; no broader RID support is inferred or promoted.
- Existing current selected-source fixes after the 1.18.13 base remain required unless 1.18.14 independently supersedes them with equivalent verified behavior.

## Established Baseline Facts

- At the stable baseline, parent `origin/dev` and the assigned planning branch selected gitlink, Runtime resolver pin, and SidecarEnsure pin `991fec4af71712df630d480b7d9cffa0b90fe85f` with stamped identity `1.18.13-avalonia.dev`.
- The current selected source is a local two-parent freshness merge whose retained responsibilities include compaction lifecycle/order, typed continuity provenance, atomic tool/Task ownership, callback abort ownership, Permission/Question one-winner settlement, and blocked rejection terminalization.
- Exact official lightweight tag `v1.18.14` resolves to `65cf14df16c191f3e9684f0d9a8bae69103ced6d`; exact `v1.18.13` resolves to `a105350812f05f914c768e468559dbd6bd508d8e`.
- The target's parent is `709c195905c260299facd5b566d9ab537c48c3bc`; `packages/opencode/package.json` reports `1.18.14` and the root requests Bun `1.3.14`.
- GitHub's official tag comparison reports a diverged release topology with merge base `dc67b7a3bed6334a9639fe1362bb90c56288bc7c`, 20 commits ahead and one release commit behind. The behind commit is the v1.18.13 release tag commit; implementation must verify tree/ancestry semantics rather than assume a linear tag range.
- Current operational identity owners are the two constants in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`, the matching constants/help text in `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`, parent gitlink `upstream/opencode`, controlled test/sample fixtures, and current authority/reference docs. Historical plans and negative fixtures are evidence, not automatic replacement targets.

## Investigation Findings

### Official 1.18.14 Delta

The exact official release contains 20 commits after the shared merge base:

1. `44614c79` — drain ACP updates before ending a turn.
2. `aefaf140` — synchronize release versions for v1.18.13.
3. `703d09f3` — do not forward the host directory to a remote workspace.
4. `f0afb675` — log upstream 5xx bodies from proxied workspace requests.
5. `98dd65cd` — collapse deletion-only edit parts in the app.
6. `66fdd51f` — add an RTL development skill.
7. `cb88db6c` — make xAI OAuth device-only.
8. `5b4fb1f7` — regenerate derived output.
9. `9f385622` — include cache writes in ACP usage.
10. `82a57961` — harden app e2e synchronization.
11. `b8ea3ea0` — regenerate derived output.
12. `2f17fc96` — document the LongCat free model.
13. `4a57013c` — show pending tool details in the app.
14. `f929f8f1` — simplify retry error matching.
15. `61aefc07` — expand retryable error patterns.
16. `057b5a9d` — regenerate derived output.
17. `670840f1` — remove deleted pricing fields from stats.
18. `837ac627` — regenerate derived output.
19. `709c1959` — preserve compatible stream errors.
20. `65cf14df` — release v1.18.14.

The 79-file official delta groups into release manifests/lock inputs, 11 runtime source/tests, provider/auth/config, app/session UI, stats, docs/skill content, and build/patch inputs. Runtime-relevant acceptance centers on ACP drain/usage, remote-workspace proxy scoping/error handling, retry classification, and compatible midstream-error preservation. App/TUI/stats/docs changes are imported upstream source-tree content, not new OpenCodeAvalonia product scope. The official delta changes no generated public schema or SDK source, but implementation must still run canonical generation/drift checks because the custom selected lineage owns generated API output.

| Target change | Production/build inputs | Required predicate and focused proof |
| --- | --- | --- |
| ACP drain before `end_turn` (`44614c79`) | `packages/opencode/src/acp/{event,service}.ts` | Prompt/command/summarize wait for event connection and queued session `idle`; disconnect rejects waiters. Retain custom `sdk.global.event(undefined, { signal })`. Run `test/acp/{service-session,event}.test.ts`. |
| ACP cache usage (`9f385622`) | `packages/opencode/src/acp/{service,usage}.ts` | Usage is input + cache read + cache write in both producers. Run `test/acp/usage.test.ts`. |
| Remote workspace routing (`703d09f3`) | `packages/opencode/src/server/shared/workspace-routing.ts` | Strip host `directory` and `workspace` before remote resolution while preserving unrelated query values. Run `test/server/workspace-routing.test.ts`. |
| Proxy 5xx preservation/logging (`f0afb675`) | `packages/opencode/src/server/routes/instance/httpapi/middleware/proxy.ts` | Preserve status/body/content type while bounded logging uses the upstream owner; add/adapt focused `test/server/workspace-proxy.test.ts` coverage because the official commit added no test. Do not expose raw bodies through a new OpenCodeAvalonia diagnostic surface. |
| xAI device-only OAuth (`cb88db6c`) | `packages/opencode/src/plugin/xai.ts` | One device-code method named `SuperGrok Subscription`, `referrer=opencode`, retained API-key path and polling/failure behavior. Run `test/plugin/xai.test.ts`; do not add provider/account UX to the parent. |
| Retry text/body expansion (`f929f8f1`, `61aefc07`) | `packages/opencode/src/session/retry.ts` | Case-insensitive matching covers serialized rate limits, transient provider/server/transport/timeout/resource errors and response bodies without a second retry owner. Run `test/session/retry.test.ts`. |
| Compatible midstream structured errors (`709c1959`) | root `package.json`, `bun.lock`, `patches/@ai-sdk%2Fopenai-compatible@2.0.41.patch` | Frozen install applies the patch and preserves structured `type/code/message`, allowing midstream `server_error` retry. Retain adjacent custom Tool/Task/Permission tests in `test/session/processor-effect.test.ts`. |

### Current Custom Lineage

- The current selected source is merge `991fec4...`, tree `8cf99eb4...`, with compaction/typed-provenance parent `86e3fc0...` and permission-lifecycle parent `5d723a9...`.
- The selected lineage contains exact v1.18.13 merge `bbda729...` and later provider catalog (`e019194...`), atomic Tool registration (`353b5b2...`), gated Task admission (`ef0d4a3...`), and selected-event SDK alignment (`5d9dad8...`).
- Its compaction line carries compact catalog/history, event convergence, lifecycle ordering, plugin provenance isolation, typed replay/continuity, and current model projection through `905ea97...`, `c1ca784...`, `bb33ea6...`, `7572027...`, and `86e3fc0...`.
- Its permission line carries exact callback abort ownership, Permission/Question settlement, blocked-rejection terminalization, and rejection precedence through `b3b75ad...`, `0fc8098...`, `49b1a8c...`, and `5d723a9...`.
- v1.18.14 does not independently provide equivalent provider-runtime catalog, Tool/Task, compaction/provenance, Permission/Question, rejection, custom HttpApi, or selected-SDK behavior.
- Direct target/custom overlap is expected at least in `packages/opencode/package.json`, `packages/opencode/src/acp/event.ts`, and `packages/opencode/test/session/processor-effect.test.ts`; the exact merge-conflict set remains implementation evidence.

### Selected Strategy And Reduction Check

- **Selected default:** create `avalonia/opencode-1-18-14` from current selected `991fec4...` and perform a real two-parent merge of exact official target `65cf14df...`, retaining target source semantics and every current custom semantic owner.
- **Patch current lineage:** smallest route; preserves already-published custom ancestry and leaves one final task-scoped branch capable of proving every outgoing gitlink is an ancestor.
- **Subtract optional machinery:** no optional custom mechanism can be dropped from current acceptance merely because the release advanced; remove only a custom patch that the exact target demonstrably replaces with equivalent owner/order/failure behavior.
- **Reimplement from target:** target-first replay would recreate the broad custom HttpApi/session/compaction/provenance/Tool/Task/Permission stack, expand semantic and publication risk, and offers no current benefit.
- **Earliest falsifier:** the real merge of `65cf14df...` into `991fec4...`, followed immediately by exact ancestry/tree checks and focused ACP plus session processor tests. Unexpected semantic conflict or failed owner/order predicates invalidates the bounded merge assumption before broad generation/artifact work.

## Semantic Mechanism Map

### M1 — Exact source lineage and selected identity

**Flow:** official tag/ref and package identity → current custom tip → real target merge → retained target/custom semantics → clean local upstream commit `Q` → parent gitlink plus Runtime/SidecarEnsure pins → stamps/receipts/artifact.

**Failure behavior:** wrong tag/tree/package version, missing required ancestor, configured-remote mutation, ancestry-only/`ours` stitch, generated drift, pin mismatch, or stale artifact fails the gate. Final SHA/hashes are implementation evidence and must not be predeclared.

### M2 — ACP completion and usage ordering

**Flow:** ACP session event subscription → connection readiness → prompt/command/summarize execution → queued `idle` drain → `end_turn`; usage projection sums input plus both cache classes.

**Current contract:** target drain behavior must use the selected custom SDK call shape `sdk.global.event(undefined, { signal })`. Disconnect/cancellation rejects waiters; no polling or duplicate drain owner is added. ACP remains upstream behavior and does not create a new parent control API.

### M3 — Authenticated workspace HTTP/proxy behavior

**Flow:** built-in loopback Basic-auth HTTP → workspace-scoped routes → local or remote workspace routing → upstream proxy → Runtime's strict HTTP/SSE consumers.

**Reached target behavior:** remote proxy input strips host `directory`/`workspace`, upstream 5xx preserves response status/body/type, and bounded upstream logging must not become a new OpenCodeAvalonia raw-body diagnostic surface. Existing custom Basic auth, workspace scoping, strict HttpApi coverage, `/global/event`, route-first failure, and fail-closed unauthorized behavior remain owned by the current lineage.

### M4 — Retry and compatible stream-error preservation

**Flow:** provider/OpenAI-compatible stream → patched structured midstream error → `SessionRetry.retryable(...)` text/body classification → existing processor loop → one terminal or retry outcome → Runtime event/session convergence.

**Failure/lifecycle siblings:** retain custom per-call Tool registration, Task admission, callback abort, Permission/Question one-winner settlement, blocked-rejection `finish:"stop"`, ordinary tool-failure/nonterminal behavior, and `continue_loop_on_deny=true`. The target widens recognized evidence; it must not add a second retry/settlement owner or erase custom processor tests.

### M5 — Session, compaction, Tool/Task, and typed provenance

**Flow:** prompt/follow-up admission → one Runner/coalesced successor → persisted messages/tools/tasks/permissions → compact catalog/typed provenance/events → Runtime's sole reducer → normalized session/transcript/capability state → `OpenCodeControl`.

**Locked outcomes:** exact follow-up cohort/parent ownership, atomic Tool/Task admission, compact source-cut/order, typed continuity authority, plugin provenance stripping, Permission/Question freshness, rejection/Ready/successor behavior, and no metadata/synthetic authority. v1.18.14 does not replace these mechanisms.

### M6 — Provider/plugin behavior and catalog boundary

**Flow:** upstream provider/plugin loaders (including xAI device-only OAuth) coexist with custom `/provider/runtime` catalog/default/context projection → strict Runtime catalog parser → control/sample model selection.

**Boundary:** source-test the target xAI change, but do not add provider credentials, account setup, OAuth UX, or parent auth storage. Live selected-artifact proof covers the existing provider runtime catalog/default contract, not real-provider response quality.

### M7 — Trusted build, immutable artifact, and local handoff

**Flow:** clean upstream `Q` → committed parent gitlink/pins → SidecarEnsure disposable exact-gitlink normalized source → Bun 1.3.14 frozen install/build → current portable artifact RID executable → stamp plus detached authority → app-local staging → immutable launch ticket → live Runtime proof → clean local parent handoff.

**Failure behavior:** old cache, mismatched source/version/RID/name/hash/provenance, mutable candidate substitution, unsupported RID, missing executable permission, or absent detached authority fails closed. Source/fake-server proof does not substitute for artifact proof.

## Parent Update Inventory

### Operational identity owners — update to `1.18.14-avalonia.dev` and final `Q`

- Parent gitlink `upstream/opencode`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs` (`CustomDevVersion`, `ExpectedForkCommit`).
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs` (`DefaultDevVersion`, `ExpectedForkSourceCommit`, CLI help default).
- Controlled literal fixtures in `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureIdentityTests.cs`, `SidecarEnsureNativeBunWorkspaceTests.cs`, and `SidecarEnsureManagedWslPackageTests.cs`.
- Zellij selected-version fixtures in `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs`.
- Existing tests that consume resolver constants should remain constant-driven; change literals only where the literal itself is the version contract or negative fixture intent requires adjustment.

### Current truth and routing — update after artifact proof

- `README.md`.
- `plans/README.md`: route the selected custom-sidecar upgrade/proof to this plan and keep v1.18.13 as historical evidence.
- `docs/architecture/current-state.md` and the current-selected-source statement in `docs/architecture/upstream-opencode-investigation.md`.
- `docs/reference/control-contract.md`, `docs/reference/compatibility-versioning.md`, and `docs/reference/release-readiness.md`.
- `docs/playbooks/docs-maintenance.md` where it states the exact first-RC identity.
- Current-status/supersession wording in `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `2026-04-28-first-rc-current-rid-sidecar-scope.md`, `2026-05-03-repo-sidecar-version-lock-policy.md`, `2026-05-03-shared-app-process-sidecar-topology.md`, and `2026-07-16-exact-dev-sidecar-immutable-launch.md`.
- Add only the minimal supersession note needed in `plans/2026-07-28-compaction-admission-timing-synchronization-plan.md` so its `991fec4...` artifact remains historical component evidence rather than current selected-artifact authority.

### Do not bulk-rewrite

- Completed v1.18.13 and older upgrade plans, historical artifact manifests/hashes, and component evidence remain immutable history except for an explicit minimal supersession note when current routing would otherwise be false.
- Negative/stale-artifact fixtures retain their intentional old or malformed identity when the test asserts rejection.
- Ignored local `.opencode` tooling/package state is not a selected-sidecar identity owner.

## Implementation Sequence And Gates

1. **Re-establish ownership.** Re-read authority, verify the assigned parent worktree `/home/operator/source/repos/worktrees/opencode-1-18-14-plan`, branch `ai/opencode-1-18-14-plan`, clean tracked state except this plan, and current `origin/dev` ancestry. Transfer this worktree sequentially to one implementation owner; do not allocate another workspace.
2. **Initialize only the assigned submodule.** Initialize/update `upstream/opencode` inside this worktree, prove its recorded start is `991fec4...`, verify clean status and the configured fork remote, and create local branch `avalonia/opencode-1-18-14` from that exact selected tip.
3. **Acquire and verify the target.** Fetch exact `refs/tags/v1.18.14` from `https://github.com/anomalyco/opencode.git` by explicit URL/ref without changing configured remotes. Verify target `65cf14df...`, parent `709c195...`, package `1.18.14`, Bun `1.3.14`, and the documented diverged topology.
4. **Run the earliest strategy falsifier.** Merge exact target `65cf14df...` into current selected `991fec4...` as a real two-parent merge. Prove both tips are ancestors. Resolve by semantic owner, specifically retaining the custom two-argument ACP SDK call and both official midstream-error proof plus custom processor lifecycle proof. Stop broad work if a conflict exposes an unresolved current product contract; do not use an ancestry-only stitch, wholesale side selection, or compatibility fallback.
5. **Run focused target/custom proof first.** From `packages/opencode`, run the ACP service/event/usage, workspace routing/proxy, xAI plugin, retry, and processor-effect test files. Add only the missing focused workspace-proxy regression needed to prove status/body/content-type preservation. Run the existing custom same-mechanism tests for Runner/follow-up cohort, Tool/Task, compaction/provenance, Permission/Question, abort, rejection, provider catalog, auth, events, and HttpApi.
6. **Close upstream source contracts.** Run frozen install, package typecheck/full tests, strict HttpApi coverage/auth/effect, client generated drift, legacy SDK regeneration/drift, core migration check/typecheck/tests, and exact stamped source build. Regenerate only through canonical scripts; do not hand-edit generated output. Repair target API drift directly and repeat the earliest affected proof before broad reruns.
7. **Commit clean upstream source.** Commit final merge/repairs on `avalonia/opencode-1-18-14`; record final `Q`, parents/tree, exact target/current-tip/custom-anchor ancestry, source validation, and clean status. Recompute the final current custom responsibility matrix; remove a patch only if target equivalence is proven.
8. **Integrate current parent authority before pinning.** Fetch/classify parent `origin/dev` in both ancestry directions. If new parent work must be integrated, do so on the task branch, resolve by mechanism, recompute every outgoing parent gitlink, and require each to be an ancestor of `Q`.
9. **Align the parent candidate.** Update gitlink, Runtime and SidecarEnsure pins/help, controlled literals, tests/samples, and provisional current docs to `Q` / `1.18.14-avalonia.dev`. Create a local committed parent candidate before artifact production because SidecarEnsure reads `HEAD:upstream/opencode`.
10. **Run committed-parent deterministic proof.** Build with sidecar provisioning disabled as appropriate; run focused SidecarEnsure identity/native/managed-WSL-package/Windows-workspace source tests and the reached Runtime resolver/provenance/security/lease/session/provider/prompt/Tool/Task/compaction/permission/retry/event mechanism matrix. Repair and exactly rerun every failure.
11. **Run the artifact falsifier.** Force a source-workspace-cold SidecarEnsure build from the committed parent candidate using the repo command. Verify cache/app-local executable byte agreement, mode, RID/name, source/version, normalization/build provenance, stamp identity hash, and detached authority. Record executable/stamp/authority paths, sizes, modes, and SHA-256 values as ignored evidence; do not stage them or claim dependency-cache-cold status unless separately proven.
12. **Run live and cumulative validation.** Prove auth/create/stream/event/cancel, repeated follow-up, provider catalog/default, Tool/Task, compaction source cuts, Permission/Question/rejection, compatible retry/stream outcomes, immutable artifact intake, and lifecycle/teardown through the selected artifact. Then run all reached slow risk groups, canonical fast, and final all-slow.
13. **Reconcile docs and handoff.** Update current truth/decisions/references/routing to the final proven identity and this ledger; scan for stale current identity while excluding historical/negative evidence. Record all source/artifact/test results, final local upstream and parent commits, and clean statuses. Retain the worktree while any gitlink is local-only; publication remains not requested.

If implementation nominally pivots while retaining the same source owner, lifecycle/order, handoff, or proof burden, repeat the lightweight Reduction Check before adding machinery. A real pivot must remove, replace, or reassign an implicated causal element and make a different testable prediction.

## Validation Matrix

| Layer | Required command/proof | Acceptance predicate |
| --- | --- | --- |
| Target identity | Explicit official-tag fetch plus `git show`/ancestry/package inspection | Exact `65cf14df...`, parent `709c195...`, package `1.18.14`, Bun `1.3.14`; configured fork remotes unchanged. |
| Focused target delta | From `packages/opencode`: `bun test test/acp/service-session.test.ts test/acp/event.test.ts test/acp/usage.test.ts test/server/workspace-routing.test.ts test/server/workspace-proxy.test.ts test/plugin/xai.test.ts test/session/retry.test.ts test/session/processor-effect.test.ts` | Official ACP/proxy/xAI/retry/structured-error predicates coexist with custom SDK/processor ownership. |
| Upstream install/build inputs | `bun install --frozen-lockfile --ignore-scripts` at upstream root | Lock and OpenAI-compatible patch apply exactly; no mutable install fallback. |
| Upstream package | From `packages/opencode`: `bun run typecheck`, `bun run test`, `bun run test:httpapi` | Full selected package and strict coverage/auth/effect routes pass. |
| Generated contracts | From `packages/client`: `bun run check:generated`; run `./packages/sdk/js/script/build.ts` and require no unintended drift | Public HttpApi/client/legacy SDK output is canonical; no hand edits. |
| Core contracts | From `packages/core`: `bun run migration --check`, `bun run typecheck`, `bun run test` | Migration and core/session owners remain coherent. |
| Exact source build | From `packages/opencode`: `OPENCODE_VERSION=1.18.14-avalonia.dev bun run build --single --baseline --skip-install` | Clean final source emits the target stamped development identity. |
| Parent deterministic | `dotnet build OpenCodeAvalonia.sln -m:1` with provisioning disabled where required; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`; focused reached Runtime tests | Gitlink, both pins, identity/provenance/security/lifecycle/consumer contracts agree before live artifact proof. |
| Forced artifact | Repository forced SidecarEnsure command from `docs/playbooks/test-selection.md` | Source-workspace-cold current-RID executable/stamp/detached authority derive from committed `Q` and agree byte-for-byte on identity/provenance. |
| Live selected artifact | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | Production Runtime proves every reached route/event/session/artifact contract against the exact selected executable. |
| Reached lifecycle siblings | Same helper with `Risk=RuntimeLifecycle`, `Risk=RuntimeReconnect`, and `Risk=BuildIntegration` when their touched/reached paths remain in the final diff | Lifecycle, reconnect, and nested build integration stay coherent; exact tests may replace a whole group only when the risk is demonstrably narrower. |
| Canonical cumulative | `bash scripts/run-fast-tests.sh`, then `bash scripts/run-slow-tests-with-sidecar.sh` | Final task-branch state passes fast and all-slow routes; every prior failure has an exact post-fix pass recorded. |
| Hygiene and handoff | Conflict-marker, diff-check, secret/private-data, stale-current-identity, gitlink/pin, ancestry, clean-status, ignored-artifact classification scans | One final identity and clean local upstream/parent commits; generated evidence is untracked/ignored and classified. |
| Operator-only | Windows current-RID/package/UI and `Risk=RuntimeWslLifecycle` | `not run` from WSL unless a separate Windows-native operator records it; never infer success. |

Tool/API timeouts must exceed the repository watchdogs so repository stage diagnostics win. Do not widen a timed-out repository gate and rerun without diagnosing the named stage.

## Acceptance Criteria

- Exact target `65cf14df...`, starting selected source `991fec4...`, every required custom anchor, and every outgoing parent gitlink are ancestors of final `Q`.
- Final tree retains all target runtime predicates and all current custom semantic owners; ACP uses the selected SDK signature and processor-effect proof retains both official structured-error and custom Tool/Task/Permission/rejection assertions.
- Parent gitlink, Runtime pin, SidecarEnsure pin/help, controlled current fixtures, samples, current docs, stamps, authority, and artifact all agree on `Q` / `1.18.14-avalonia.dev`.
- Frozen install applies the target lock/patch; generated client/SDK and migration checks are canonical; upstream focused/full/HttpApi/core/source-build gates pass.
- Forced current-RID artifact proof records exact provenance and live Runtime proves the reached supported routes/events/lifecycle without official/ambient/source fallback or dynamic negotiation.
- Required parent deterministic, risk-targeted, canonical fast, and all-slow validation is `passed`; any platform-only claim is honestly `not run` or `blocked` with its exact boundary.
- Current docs route selected-source/artifact truth to this plan while v1.18.13 and component artifacts remain explicit historical evidence.
- Clean local upstream and parent handoff commits exist. Deferred publication is reported separately and does not make local implementation incomplete.

## Flat Done Ledger

- [x] Allocate an exclusive repository-approved planning worktree.
- [x] Create the designated bootstrap plan artifact before broad discovery.
- [x] Establish the exact current selected source, pins, custom lineage, and current identity owners.
- [x] Resolve exact official v1.18.14 identity/topology and classify the complete 20-commit/79-file delta.
- [x] Map target runtime predicates, direct custom overlaps, current semantic owners, and same-mechanism siblings.
- [x] Select the current-lineage exact-target merge and complete the lightweight Reduction Check.
- [x] Define the earliest merge/source/artifact falsifiers, parent update inventory, validation matrix, and local handoff route.
- [x] Reconcile scope, exclusions, blockers, and proof limitations into an implementation-ready ordinary plan.
- [x] Implementation: merge exact target into the assigned submodule, repair reached overlaps, and commit final upstream `Q`.
- [x] Implementation/QA: align and commit the parent candidate, force/prove the artifact, validate, reconcile docs/ledger, and create the local parent handoff.

## Manual Blocker And Bypass Ledger

| Item | Status | Required handling |
| --- | --- | --- |
| Exact v1.18.14 source object in assigned submodule | Resolved | Exact target `65cf14df...` is the second parent of real merge `1d1eae1...` and an ancestor of final `Q`; no asset/label/default-branch substitute was used. |
| Final upstream SHA and artifact hashes | Resolved | Final source is Q; the forced committed-gitlink artifact/stamp/authority identities are recorded in the immutable ignored artifact snapshot above and reuse no v1.18.13 hash. |
| Upstream and parent publication | Not requested | Complete/local-commit the full unit and retain the assigned worktree. No publication bypass is needed for local validation. |
| Windows current-RID/package/UI and managed-WSL lifecycle | Operator-owned | Report `not run` from WSL; never use Windows interoperability. This limits only corresponding Windows claims. |
| Provider credentials/accounts | Not required | Source-test xAI/plugin behavior and live-test existing catalog facts without a real-provider quality/account claim. |
| Fallback to official/ambient/older sidecar | Prohibited | Fail closed; no bypass. |

## Expansion Options

- Multi-RID publication, release signing/attestation, download/update infrastructure, and official/multiple-sidecar compatibility require separate explicit promotion.
- Parent provider/account/OAuth UX or credential storage is not implied by the target xAI source change.
- App/TUI/stats/docs features imported by the official release remain upstream source content and do not expand the reusable Avalonia product boundary.

## Planning Reconciliation And Handoff

- Original request: implemented and QA-completed as the exact local v1.18.14 selected-sidecar update recorded by this durable execution ledger.
- Required mechanisms and reached siblings: complete through M1–M7, focused/full source proof, exact artifact intake, parent deterministic and risk groups, cumulative validation, docs, and additive local commit handoff.
- Speculative machinery: none added; compatibility, fallback, multi-RID, real-provider, and UI expansion remain excluded.
- Proof limitations: Windows current-RID/package/UI/managed-WSL live and `Risk=RuntimeWslLifecycle` were not run from WSL; real-provider quality is not applicable. These boundaries do not narrow the completed WSL current-RID local update claim.
- Review: the initial independent whole-candidate review found the bounded current proof-routing gap repaired by the additive documentation commit represented by this candidate. This ledger records owner QA evidence; final coordinator/scout acceptance remains external and is not claimed here.
- Exact next primary-agent action: retain the clean assigned worktree and local-only gitlink. Publication/integration may occur only after separate authorization and the repository closeout gate.

**Assigned worktree:** `/home/operator/source/repos/worktrees/opencode-1-18-14-plan`
**Assigned parent branch:** `ai/opencode-1-18-14-plan`
**Planned upstream branch:** `avalonia/opencode-1-18-14`
