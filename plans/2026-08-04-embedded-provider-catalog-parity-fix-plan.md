# Embedded Provider Catalog Parity Fix Plan

Date: 2026-08-04

Status: local implementation, QA, exact selected-artifact proof, documentation, and handoff ledger complete; publication and Windows operator checks were not requested/run.

Current-source note: this file remains final mechanism evidence for provider-catalog parity. Its `e0191943` executable proof is historical; repository selected-source authority later advanced through atomic/SDK source `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f` and permission-lifecycle source `b3b75ad85bd72f47922da996184b27e46a02e531` to rejection-terminalization QA source `5d723a91685af30b276268a955576a9a37f39f99`, whose integrated artifact proof belongs to the current permission-lifecycle Plan v3 ledger.

Implementation confidence: high for the reached producer/consumer/profile mechanisms; Windows direct-versus-embedded confirmation remains operator-owned and not run.

Scope saturation: current scope remains saturated. The earliest producer proof passed before dependent Runtime/SampleHost completion; no additional mechanism was introduced.

Implementation checkpoint, 2026-08-05:

- Upstream source/schema/test/generated-SDK repair is committed cleanly as `e01919439dd1dc9098363ca7e1740c2150fc6f94` on `avalonia/opencode-1-18-13`.
- Parent candidate `6e26cde6840f15bc307b17cdb26b88c3fb535b7d` records that gitlink, both exact source pins, implementation, tests, and current docs. Runtime and Zellij focused proof, including sole-waiter unknown/fault/cancel cache eviction, passed before final validation.
- Exact selected-artifact force provisioning, live `Risk=RuntimeSidecar`, canonical fast, final zero-warning build, hygiene, owner gap review, and the additive QA handoff commit are complete as recorded below. Publication is not requested and is not a local blocker.

## Decisions for Review

- none. The defaults below preserve current privacy/fail-closed contracts while restoring normal OpenCode model selectability and default semantics.

## Blockers

- none for implementation or WSL-owned automated proof.
- Windows-current-RID and Windows-hosted managed-WSL product/UI comparison remains an operator checkpoint, not an implementation blocker.

## Goal

Make the Windows-current-RID and managed-Ubuntu-WSL embedded catalogs expose the same usable connected provider/model choices and effective startup default that normal OpenCode can use for the corresponding physically separate profile, without exposing credentials/config internals, accepting official/ambient sidecars, weakening exact selected-sidecar provenance, or moving provider policy into OpenCodeAvalonia.

## Authority And Scope

- The selected built-in path remains custom-sidecar-only, exact-version/source/RID/provenance locked, and fail-closed. Advanced external endpoints keep their established `/provider` route.
- Provider auth, OAuth, accounts, raw provider config/options/headers/base URLs, credential storage, and provider-settings UI remain OpenCode/provider/host owned.
- The built-in boundary remains compact connected-provider facts through `GET /provider/runtime`; replacing it with full `/provider` or `/config/providers` is rejected.
- Windows and WSL config/auth/cache roots remain physically separate. Parity means each embedded target agrees with ordinary OpenCode for that target's own profile, not that Windows and WSL must have identical private data.
- Zellij remains a sample host. It owns target-scoped catalog/default/start policy but must not compensate for malformed protocol data or implement provider discovery itself.
- Repo-owned preview APIs may change cleanly; update controlled callers/tests/docs rather than adding a compatibility shim.
- Avalonia Developer Tools remain prohibited.

## Incident Baseline And Root Cause

### A. Managed WSL: compact-route semantic drift

- Sanitized live evidence showed a usable OpenAI profile with 12 configured model rows, no explicit positive context limits, four rows resolved from the current model cache, and eight cache-unresolved configured rows.
- Normal OpenCode keeps configured models selectable even when context metadata is unavailable; internal provider construction defaults unresolved `limit.context` to `0` (`upstream/opencode/packages/opencode/src/provider/provider.ts:1424-1518`).
- `/provider/runtime` currently emits that `0` as required context metadata (`upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/provider.ts:61-103`; schema at `groups/provider.ts:14-37`).
- Runtime requires every compact model to carry a positive context value and rejects the complete envelope on one nonpositive value (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:16043-16153`). The exception is converted to provider route state `Unknown` plus zero models (`OpenCodeRuntimeSession.cs:15780-15820`).
- Zellij sees only `AvailableModels.Count == 0` and reports `Empty`, losing the invalid/unavailable distinction (`samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleModelCatalog.cs:28-51`).

### B. Windows current RID: wrong profile root

- The direct Windows source-dev launcher uses `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/sidecar-state` (`scripts/open-opencode-dev.ps1:86-110,120-133`).
- Metadata-owned Zellij settings already resolve `%LOCALAPPDATA%/OpenCodeAvalonia/<source-dev-or-install-id>` (`ZellijSampleHostSettings.cs:40-49,142-170`).
- Zellij catalog and pane configurations omit `OpenCodeRuntimeConfiguration.PrivateSidecarStateRoot` (`ZellijSampleModelCatalog.cs:167-181`; `MainWindow.cs:5274-5296`). Runtime therefore falls back to `%LOCALAPPDATA%/OpenCodeAvalonia/sidecar-state` (`OpenCodeSidecarConnectionSecurity.cs:107-121`).
- The embedded Windows catalog is consequently not reading the same profile that `opencode-dev-windows.cmd` configures. This directly explains why direct OpenCode can use a configured model while SampleHost presents a different provider set.

### C. Windows and WSL: wrong default semantics

- `/provider/runtime.default` is currently a per-provider map produced by `Provider.defaultModelIDs`, which picks one sorted model per provider (`provider.ts:1095-1097`; handler `provider.ts:98-102`).
- Normal OpenCode chooses one effective default in this order: explicit `config.model`, a still-connected recent model, then a sorted model from a configured/connected provider (`provider.ts:1947-1980`).
- C# currently scans the per-provider map in available-model order and then picks the first model (`OpenCodeRuntimeSession.cs:17227-17235`). That can select Zen/Big Pickle even when normal OpenCode's effective selection is Sol.

### D. Separate, excluded warning

- `@opencode-ai/plugin@1.18.13-avalonia.dev` background install can fail because that custom package version is not published. Internal auth plugins are directly imported and config loading continues, so current evidence does not connect this warning to the catalog incident. Keep it out of this repair unless the focused producer proof establishes causality.

### E. Database migration

- The two pending reset migrations completed and the sidecar now starts. Migration behavior is not part of this catalog repair.

## Required Observable Behavior

| ID | Acceptance |
| --- | --- |
| C1 | A model selectable by normal OpenCode remains present in `/provider/runtime` even when positive context-window metadata is unavailable; Runtime exposes it with `ContextWindowTokens = null`. |
| C2 | Positive finite context metadata remains available when OpenCode knows it; absent metadata is not converted to a fabricated value. |
| C3 | `/provider/runtime` reports one nullable effective default derived from normal `Provider.defaultModel` semantics, not one independently sorted default per provider. A non-null default must name an emitted connected model. |
| C4 | The compact route remains connected-only and omits credentials, auth, account/org, raw options/headers/base URLs, costs, and disconnected providers. |
| C5 | Runtime keeps strict envelope/identity/duplicate/case/variant/privacy validation. A malformed wire response becomes provider route state `Unknown`; it is not silently accepted by skipping arbitrary malformed rows. |
| C6 | Valid `200` with zero connected models is provider route state `Supported` plus zero models. Missing/unsupported route is `Unsupported`; malformed/transient failure is `Unknown`. |
| C7 | `OpenCodeSessionCapabilities` exposes provider catalog route state so hosts can distinguish loaded-empty from invalid/unavailable without receiving raw diagnostics or provider data. |
| C8 | Zellij maps `Supported + rows` to `Loaded`, `Supported + zero rows` to `Empty`, and `Unknown`/`Unsupported` to `Failed` with bounded non-secret guidance. Startup-process failures retain their existing separate fail-stop statuses. |
| C9 | Metadata-owned Zellij current-RID catalog bootstrap and pane startup use `<EnvironmentRoot>/sidecar-state`, matching source-dev/package launcher profile selection. Managed WSL continues deriving its native Linux state label from the versioned Windows environment storage root. |
| C10 | Target-scoped catalog sharing, stale-generation protection, selection revalidation, exact restored-session behavior, no-ghost-session bootstrap, and fresh-pane blocking remain unchanged outside the corrected facts/status/root. |
| C11 | Explicit preferred model, valid restored/live message model, and current active selection continue to outrank the producer default; producer default outranks first-row fallback. |
| C12 | Shared-lease bootstrap caches valid supported-empty/supported-nonempty facts, but does not retain `Unknown` provider results; a later catalog load can recover without adding polling/retry/fallback. |
| C13 | Advanced external-endpoint `/provider` behavior remains unchanged. |
| C14 | Exact selected-source, artifact, pin, provenance, and privacy proof closes the upstream-plus-parent unit before local handoff. |

## End-To-End Mechanism And Ownership

1. **Profile owner:** source-dev/package launchers and metadata-owned SampleHost settings select the platform profile root. Zellij must pass its already-resolved current-RID root into Runtime; managed WSL keeps its existing label-based native-Linux root derivation.
2. **OpenCode provider owner:** config, auth, environment, model cache, internal plugins, provider normalization, and `Provider.defaultModel` determine usable connected models and the effective default.
3. **Compact producer owner:** selected custom sidecar projects only the Runtime-owned fields from those normalized connected facts. Unknown context is omitted, not treated as model invalidity.
4. **Runtime contract owner:** C# validates the compact envelope, normalizes model/default/context metadata, publishes route support, and applies selection precedence. It does not infer provider policy or inspect config/auth.
5. **Host policy owner:** Zellij caches target-scoped normalized catalogs/defaults, maps route state to honest shell status, validates preferences, and gates fresh panes.
6. **Proof owner:** upstream tests prove producer parity/privacy; parent tests prove parser/state/default/profile behavior; exact selected-artifact proof proves the integrated route; Windows operator proof compares each embedded target with its corresponding direct launcher profile.

## Reduction Check

| Candidate | Disposition | Reason |
| --- | --- | --- |
| Filter every zero-context model in `/provider/runtime` | Reject | Hides configured models that normal OpenCode can use and reproduces the WSL symptom by design. |
| Make C# skip arbitrary malformed providers/models row by row | Reject | Weakens the compact privacy/consistency contract, masks producer regressions, and makes defaults/connected sets ambiguous. |
| Replace compact route with full `/provider` or `/config/providers` | Reject | Reintroduces the full catalog/config-adjacent surface and violates current first-RC privacy/size boundaries. |
| Increase transport/startup timeouts, retry, poll, or fall back to another route | Reject | Does not repair semantic drift or profile mismatch and adds a second correctness path. |
| Patch only Zellij wording/default | Reject | Leaves Runtime incapable of representing route failure and leaves all selected-sidecar consumers with wrong facts. |
| Normalize at the OpenCode owner, make context optional, publish one effective default, keep strict C# parsing, expose route state, and align Zellij's current-RID root | **Select** | Removes the three causal defects while preserving one compact source of truth and current ownership boundaries. |

This is a real pivot from patching the empty-catalog symptom: it changes compact semantic ownership to normal OpenCode provider/default logic, changes the wire contract for optional context and one default, and gives failure classification an explicit normalized owner.

## Earliest Falsifying Proof

Before dependent Runtime/SampleHost expansion, add and run one upstream focused provider-route proof using synthetic non-secret data:

1. Configure a connected custom model that normal `Provider.list`/`Provider.defaultModel` can select but whose model-cache row and explicit positive context limit are absent.
2. Assert `/provider/runtime` still includes that model, omits unknown context metadata, reports the same model as the single effective default, and emits no raw config/auth/provider option fields.
3. Include a valid context-bearing sibling to prove optional metadata does not erase known metadata.

Current code predicts this test will fail by emitting context `0` and per-provider sorted defaults. If the test does not reproduce that prediction, stop dependent implementation and re-open the producer assumption rather than layering a C# workaround.

Executable route from `upstream/opencode/packages/opencode` after the focused fixture is added:

```bash
bun run test:httpapi
```

## Implementation Sequence

### Phase 1 — Repair the compact OpenCode producer

Affected source:

- `upstream/opencode/packages/opencode/src/provider/provider.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/groups/provider.ts`
- `upstream/opencode/packages/opencode/src/server/routes/instance/httpapi/handlers/provider.ts`
- `upstream/opencode/packages/opencode/test/server/httpapi-exercise/index.ts` and the narrow existing exercise fixture/helper needed by the focused proof
- generated SDK artifacts under `upstream/opencode/packages/sdk/js/src/v2/gen/`

Required shape:

1. Reuse `Provider.list()` as connected-provider authority and project from `Provider.toPublicInfo(...)` so compact rows inherit normal provider validation/normalization without exposing full public provider objects.
2. Preserve every non-deprecated normalized model that normal OpenCode considers connected/selectable.
3. Emit context-window metadata only when it is finite and positive. Absence means unknown; do not fabricate a limit and do not drop the model.
4. Replace the per-provider default map with one nullable `{ providerID, modelID }` effective default derived from `Provider.defaultModel()`.
5. Emit that default only when it names an emitted connected model; otherwise emit `null` rather than an inconsistent identity.
6. Keep `connected` exactly equal to emitted provider identities and preserve compact provider/model/variant/reasoning/name fields only.
7. Update the route schema/OpenAPI and regenerate the SDK; do not hand-edit generated files.
8. Keep package version `1.18.13`; the selected source commit changes while exact dev version/source SHA/provenance remain separately locked.

Focused producer siblings:

- configured no-context model plus context-bearing sibling;
- configured/recent/fallback effective-default paths where existing fixtures can set them deterministically;
- default unavailable from emitted set -> `null`;
- zero connected providers -> empty arrays plus `null` default;
- deprecated model excluded;
- variant IDs and names retained;
- compact response privacy fields absent.

### Phase 2 — Update Runtime contract, parsing, and default selection

Affected source:

- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeBootstrapFacts.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ChangeProjection.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs` only where the external `/provider` parser/default helper remains shared or must be separated cleanly

Required shape:

1. Replace internal `ProviderDefaults` with one nullable normalized producer default.
2. Parse compact `default` as `null` or an exact provider/model object; require a non-null default to reference one emitted model.
3. Accept omitted compact context metadata and set `OpenCodeModelOption.ContextWindowTokens = null`; preserve positive values.
4. Reject malformed-present/non-numeric/nonpositive context, unexpected fields, duplicate/case-ambiguous identities/variants, connected/provider set mismatches, and inconsistent defaults as `Unknown` with existing bounded diagnostics.
5. Add `ProviderCatalogRouteState` to `OpenCodeSessionCapabilities` and the capability change projection. `200` valid parse is `Supported` even with zero rows; `404` is `Unsupported`; malformed/transient failures are `Unknown`.
6. Preserve bootstrap cache behavior: clear current task after any unknown provider/agent/command state; do not add refresh loops or alternate routes.
7. Resolve model selection in the established order: explicit preferred; valid restored/live message selection; valid current selection; producer effective default; first connected model.
8. Leave advanced external `/provider` parsing and its existing default map unchanged behind its separate branch.

Focused Runtime tests:

- compact no-context model remains available with null context;
- positive context remains exact;
- singular default selects the same model even when provider/model ordering would choose Zen/Big Pickle first;
- explicit preferred and restored/live model precedence remain unchanged;
- supported zero rows versus unknown malformed payload versus unsupported route are distinct;
- malformed model/default/set/variant/context payload remains fail-closed with a sanitized bootstrap diagnostic;
- valid supported facts are shared once per lease, while unknown facts are reloaded by a later session;
- privacy snapshot/diagnostic tests continue to exclude raw provider/auth/config-adjacent values;
- advanced endpoint provider behavior remains unchanged.

### Phase 3 — Make Zellij consume honest route state and the correct profile

Affected source:

- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleModelCatalog.cs`
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`
- the narrow settings/helper seam already owning `EnvironmentRoot` if needed; do not create sample orchestration

Required shape:

1. Derive the approved current-RID sidecar root as `Path.Combine(_settings.EnvironmentRoot, "sidecar-state")` for metadata-owned source-dev and package profiles.
2. Apply that root to both no-session catalog bootstrap and actual current-RID pane Runtime configurations through `PrivateSidecarStateRoot`.
3. Do not reinterpret `--shell-state` as a new sidecar profile. It continues to override shell/runtime-storage paths only; the metadata-owned source-dev/package environment root remains sidecar authority.
4. Leave managed WSL acquisition unchanged: catalog/pane storage root still supplies the versioned environment label, and mutable sidecar state remains under the distro user's native Linux source-dev/install-id profile.
5. Map `ProviderCatalogRouteState` before row count: valid supported rows -> `Loaded`; valid supported zero -> `Empty`; unknown/unsupported -> `Failed` with generic non-secret incompatible/unavailable wording.
6. Preserve separate `BuiltInSidecarStartupFailed` and `ExternalRuntimeStartupFailed` classification, target-scoped cache keys, single-flight generation checks, explicit-selection validation, missing-variant fallback, exact-session behavior, and fresh-pane blocking.
7. Do not add new visible controls or chrome. Existing status/dialog surfaces carry the corrected state and wording, so no UI-affordance redesign is in scope.

Focused Zellij tests:

- source-dev and package current-RID catalog configurations receive their exact metadata-owned sidecar root;
- current-RID pane configuration receives the same root as catalog bootstrap;
- managed WSL still receives versioned runtime storage and does not receive/reuse the Windows current-RID private root;
- `Supported + zero` maps to `Empty`; `Unknown` and `Unsupported` map to `Failed`; startup-process failures retain fail-stop status;
- partial/wrong current-RID profile regression is prevented by exact root assertions;
- existing mixed-target failure isolation, stale completion, target switch, selection reuse, default-model dialog, restored-session, and no-ghost-session tests remain green.

### Phase 4 — Record exact selected source, tests, docs, and provenance

Upstream/parent integration:

1. Commit the clean upstream repair on a local `avalonia/...` branch.
2. Record the exact gitlink in the parent candidate and update both exact source pins:
   - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
   - `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
3. Keep the assigned worktree while the gitlink is local-only. Publication is not requested and is not a local implementation/validation/commit blocker.
4. Force one exact selected-source sidecar build after the parent records the gitlink; prove app-local executable/stamp/detached authority identity and the selected route.

Docs/current routing to reconcile during implementation:

- `docs/architecture/current-state.md`: normal-default parity, optional context metadata, honest route state, and Zellij current-RID profile alignment.
- `docs/reference/control-contract.md`: compact default/context schema, `ProviderCatalogRouteState`, strict malformed versus valid-empty semantics, and selection precedence.
- `docs/reference/compatibility-versioning.md`: provider route state is now public normalized capability truth rather than internal-only.
- `docs/reference/release-readiness.md`: current-RID metadata-owned profile alignment and remaining Windows/manual proof.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` if its provider/default/profile startup description is affected.
- `plans/README.md`: route this active catalog parity ledger without displacing unrelated historical catalog plans.
- Product boundary and desktop-parity docs change only if implementation changes the privacy/ownership boundary; the selected plan does not.

## Same-Mechanism Closure Matrix

| Case | Producer result | Runtime result | Zellij result |
| --- | --- | --- | --- |
| Connected model, positive context | Row with positive context | Model with exact context | Loaded/selectable |
| Connected model, unknown context | Row retained; context omitted | Model with null context | Loaded/selectable |
| Valid rows plus malformed wire row | Producer test should prevent; synthetic malformed server remains possible | Complete provider route `Unknown`, zero executable rows | Failed, not Empty |
| Zero connected providers | Valid empty envelope, null default | `Supported`, zero models | Empty |
| Unsupported route | N/A | `Unsupported`, zero models | Failed/unsupported |
| Transient/invalid response | N/A | `Unknown`, zero models; cache not retained | Failed/retryable through existing explicit catalog refresh path |
| Default points outside emitted rows | Producer normalizes to null | Null default, first-row fallback only | Loaded with explicit fallback policy |
| Multiple providers where sorted first differs from OpenCode effective default | One effective default from `Provider.defaultModel` | Producer default wins after explicit/live/current precedence | Workspace seed/default matches normal OpenCode |
| Windows source-dev/package profile | Compact route reads metadata-owned `<EnvironmentRoot>/sidecar-state` | Correct connected facts | Catalog matches corresponding direct launcher profile |
| Managed WSL source-dev/package profile | Compact route reads native Linux profile for same label | Correct connected facts | Catalog matches corresponding WSL launcher profile |
| Advanced external endpoint | Existing `/provider` envelope | Existing permissive parser/default behavior | Existing external status path unchanged |

## Validation And Proof Matrix

| Proof | Route | Required result |
| --- | --- | --- |
| Earliest producer falsifier | `bun run test:httpapi` from `upstream/opencode/packages/opencode` | Configured no-context model retained; effective default matches normal provider owner; compact privacy passes |
| Upstream formatting/type safety | changed-file Prettier plus `bun run typecheck` in affected packages | passed, or exact unrelated pre-existing errors isolated without touched-file errors |
| SDK generation | `bun run build` from `upstream/opencode/packages/sdk/js`, then generated-file diff/typecheck | schema/default/context changes generated and checked; no hand edits |
| Focused Runtime | exact tests in `OpenCodeAvalonia.Runtime.Tests` for compact parser/default/route state/cache/privacy | passed |
| Focused Zellij | exact tests in `OpenCodeAvalonia.ZellijSampleHost.Tests` for profile root and status/default mapping | passed |
| Pin/source integration | focused SidecarEnsure suite after parent gitlink/pins align | passed with only documented platform skip |
| Parent build | serialized solution build with final candidate | passed, zero warnings/errors |
| Canonical fast | `bash scripts/run-fast-tests.sh` | passed |
| Exact selected artifact | force SidecarEnsure target at `artifacts/sidecar-ensure-cumulative/app` after committed gitlink | source-workspace-cold passed; exact executable/stamp/authority identity proven |
| Live selected route | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | passed, including configured no-context model and effective default through exact selected artifact |
| Broader slow selection | all-slow only if implementation/review reaches another slow-risk seam; otherwise matching RuntimeSidecar group is sufficient | passed or honestly not applicable |
| Windows current RID | operator runs direct source-dev Windows launcher and Windows-current-RID SampleHost against the same closed/exclusive profile, comparing non-secret provider/model/default identities | expected usable model present and selected default agrees; no generic-root Zen-only catalog |
| Windows-hosted managed WSL | operator runs direct WSL launcher and managed-WSL SampleHost against the same closed/exclusive WSL profile | expected usable model present; no `Catalog status: Empty` |
| Windows lifecycle | `Risk=RuntimeWslLifecycle` only if runner/lifecycle source is touched; this plan does not require that source | not applicable unless scope expands |
| Hygiene/handoff | status/diff/staged/conflict/secret scan, pin/gitlink equality, upstream and parent cleanliness | passed before local upstream and parent handoff commits |

No test may contact an LLM or judge model responses. Catalog comparison is deterministic non-secret provider/model/default identity proof only.

## Final QA Validation Record

| Proof | Status | Final evidence |
| --- | --- | --- |
| Upstream producer HTTP API | passed | `bun run test:httpapi`: 216/216 in 2m13.68s on the unchanged tree committed as `e0191943`; committed source/test diff and generated SDK were reinspected during QA. |
| Upstream type safety and SDK generation | passed | Relevant OpenCode/client/SDK typechecks and SDK generation/build passed before the clean upstream commit; generated `context?: number` and `default: RuntimeProviderDefault \| null` remain committed and unchanged. |
| C12 terminal eviction | passed | `dotnet test ... --filter "FullyQualifiedName~BootstrapCacheEvicts" -m:1`: 3/3. |
| Focused Runtime contract/parser/default/state/privacy/selection | passed | Final focused combined Runtime filter: 19/19, including the gap-check-added duplicate-envelope regression. |
| Duplicate compact envelope falsifier | passed | `ManagedBootstrapRejectsDuplicateCompactEnvelopeProperties`: 1/1; duplicate required properties make the provider route `Unknown` with zero executable rows. |
| Focused Zellij status/profile/default/generation | passed | Focused combined Zellij filter: 7/7. |
| SidecarEnsure committed-parent gate | failed | First focused run: 336 passed, 14 failed, 1 Windows-only skip because the implementation was still uncommitted and `HEAD:upstream/opencode` correctly retained the prior gitlink. No product or fixture defect was inferred. |
| Exact prior SidecarEnsure failures after provisional parent commit | passed | 14/14 after parent candidate `6e26cde6` recorded `e0191943`. |
| Focused SidecarEnsure | passed | 350 passed, 1 documented Windows-only skip, 0 failed. |
| Final serialized parent build | passed | `dotnet build OpenCodeAvalonia.sln -m:1`: 0 warnings, 0 errors in 1.21s on final code/test content. |
| Canonical fast | failed | First run reached three Zellij dialog tests whose direct controlled capability fixtures omitted the new provider route state; the production fail-closed result was correct. |
| Exact fast failures after fixture repair | passed | Three exact Zellij default-model tests: 3/3. |
| Canonical fast final | passed | Core 36/36; Runtime 1430 passed/8 existing skips; Controls 601/601; DebugHost 89/89; Zellij 329/329; LSP Broker 13/13; deterministic LiveSmoke 24/24; shaping 5/5; watchdog passed. |
| Forced exact selected source | passed | `SidecarEnsure --force` at `artifacts/sidecar-ensure-cumulative/app`: 28.697s, source-workspace-cold with existing dependency caches permitted, exact committed gitlink unchanged. |
| Artifact stamp/authority verifier | failed | The first local inspection command used unavailable `python`; no artifact or candidate mutation occurred. |
| Artifact stamp/authority verifier retry | passed | Native `python3` asserted version/source/RID/executable hash/stamp/authority equality, schema-2 normalization, and executable mode. |
| Live selected route | passed | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`: 70/70 in 1m53.640s. |
| Exact live compact facts | passed | `CustomSidecarArtifactExposesNoContextModelAndEffectiveDefault`: 1/1 in 12.939s through the exact selected app-local artifact; unknown context remained null, known context remained 64,000, and effective default selected the no-context row. |
| Broader all-slow | not applicable | No additional slow-risk seam was reached. |
| `Risk=RuntimeWslLifecycle` | not applicable | Runner/lifecycle source was not changed. |
| Windows current-RID direct-versus-embedded | not run | Operator-owned Windows-native checkpoint; no WSL interop attempted. |
| Windows-hosted managed WSL direct-versus-embedded | not run | Operator-owned Windows-native checkpoint; no WSL interop attempted. |

### Immutable Local Artifact Evidence

These ignored/generated files are proof artifacts, not commit inputs or release payloads. Snapshot location is this committed table; provenance is parent candidate `6e26cde6840f15bc307b17cdb26b88c3fb535b7d`, selected source/gitlink/pins `e01919439dd1dc9098363ca7e1740c2150fc6f94`, stamped dev `1.18.13-avalonia.dev`, portable RID `linux-x64`, forced exact-gitlink normalized-selected-source build, source-workspace-cold disposable source workspace, and retained dependency caches.

| Path | SHA-256 | Size | Mode | Intended status |
| --- | --- | ---: | ---: | --- |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode` | `7dbe1287f84c802e5ac1e390270c478d136808a61fd9853a4670631b464b8f84` | 180738176 | `0755` | ignored local executable proof |
| `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json` | `dd809104864a9379e9d9b1bedba27aafaca3c98f7b0e726becaa0fdcb7818e38` | 2546 | `0600` | ignored local provenance stamp |
| `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json` | `47d2452dc24615088f44351d629824291a17b56c285c0cfef7998ff4b79b4050` | 231 | `0600` | ignored detached authority proof |

The executable digest equals the stamp app-local digest and detached authority digest. Both identity documents name `e0191943`, `1.18.13-avalonia.dev`, and `linux-x64`; the executable is runnable. The forced route proves source-workspace-cold behavior only, not an empty dependency cache.

## Manual Blocker And Bypass Ledger

| Boundary | Required proof | Current state | Bypass policy |
| --- | --- | --- | --- |
| Windows current-RID direct-versus-embedded catalog | Same metadata-owned Windows profile, no concurrent OpenCode/SampleHost process, compare usable provider/model/default IDs | Operator-owned; not run from WSL | None; source/tests/artifact proof cannot claim Windows profile parity |
| Windows-hosted managed WSL direct-versus-embedded catalog | Same distro/profile label, no concurrent same-profile process, compare usable provider/model/default IDs | Operator-owned; not run from WSL | None; Linux exact-artifact proof supplements but does not replace this path |
| Provider credentials/private config | Existing profile inputs needed for manual proof | Available to operator; contents remain private | Use only identity/count/status observations; never record secrets/raw config/auth |
| Upstream publication | Remote reachability of the new gitlink | Not requested | No local-phase blocker; retain clean assigned worktree and local commits |
| Plugin custom-version install warning | Separate dependency-install behavior | Not causal on current evidence | No workaround in this task; promote only with direct provider-catalog causality |
| Managed-WSL stale process cleanup | Separate lifecycle defect | Excluded | No cleanup/polling/retry changes in this task |

## Flat Done Ledger

- [x] Preserve a first-pass incident/acceptance/mechanism draft in the assigned worktree before deeper discovery.
- [x] Read current plan routing, architecture/control/test authorities, directly relevant historical catalog/compact-route plans, current producer/consumer/sample source, and current focused tests.
- [x] Complete comprehensive read-only mechanism review `session-id-0003` across ordinary OpenCode selection, compact producer, Runtime parser/cache/state, Zellij target/profile behavior, same-mechanism siblings, and proof routes.
- [x] Admit the three causal findings: optional-context semantic drift, invalid-route-to-Empty collapse, and Windows metadata-owned profile mismatch; keep exact Windows symptom contribution honest pending operator proof.
- [x] Complete the Reduction Check and select producer normalization plus strict consumer/state/profile repair without full-route fallback or row-skipping.
- [x] Define the earliest falsifying producer proof and gate dependent expansion on it.
- [x] Specify affected production, test, generated, docs, pin/provenance, validation, manual-proof, and handoff surfaces.
- [x] Implement and pass the earliest upstream producer proof.
- [x] Complete Phase 1 upstream source/schema/tests/SDK generation and local upstream commit.
- [x] Complete Phase 2 Runtime contract/parser/default/state/cache changes and focused tests.
- [x] Complete Phase 3 Zellij profile/status integration and focused tests.
- [x] Record gitlink/pins, update current docs/routing, and create a coherent parent candidate.
- [x] Complete final build, fast, exact artifact, RuntimeSidecar, hygiene, and owner cumulative source/diff gap review; independent coordinator review remains outside this executor's self-certification.
- [x] Create clean local upstream and parent handoff commits; leave publication deferred unless explicitly authorized.
- [x] Classify operator Windows current-RID and managed-WSL comparison as not run from WSL; do not block local implementation completion on absent manual proof.

## Expansion Options

- Repair the custom-version `@opencode-ai/plugin` background install policy in a separate task if direct evidence shows external plugin setup is broken; do not bundle it into provider catalog parity.
- Investigate retained/stale managed-WSL runner processes in the existing lifecycle route; do not add cleanup behavior here.
- Add host/provider settings or credential synchronization only through a separately promoted privacy/product decision; this plan deliberately keeps those out of scope.
- Audit DebugHost current-RID profile policy separately if a concrete requirement says it must share the Zellij source-dev/package profile. Zellij's metadata-owned root is source-proven and in scope; DebugHost does not currently own the same environment-root contract.
