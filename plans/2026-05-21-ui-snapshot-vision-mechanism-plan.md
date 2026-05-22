# 2026-05-21 UI Snapshot Vision Mechanism Plan

## Status

- Phase: first-pass implementation complete in assigned implementation worktree, uncommitted per user constraint
- Last updated: 2026-05-21
- Current confidence: high for the conservative runner; popup/flyout pixels were generated and visually inspected locally for the initial proof targets
- Next action: coordinator review, optional broader validation, and commit/handoff if authorized by the owning workflow

## Goal

Bring a PnL-Drive-style Agent Vision mechanism into OpenCodeAvalonia so UI-impacting work can produce actual rendered images for human or vision-capable agent review before styling is called complete.

The mechanism should generate transient headless Avalonia captures for selected control/sample states, write a manifest and gallery, and make visual review part of UI validation without turning screenshots into product API, committed golden baselines, or default CI gates.

## Scope

- Add an opt-in repo-owned UI capture workflow for OpenCodeAvalonia visual QA using Avalonia.Headless with Skia-backed pixel rendering.
- Capture deterministic, synthetic UI states for `OpenCodeControl` and a small number of sample-shell states.
- Write artifacts under `.ui-snapshots/<run-id>/`:
  - `manifest.json`
  - `index.html`
  - `*.png` files grouped by target/size
- Document how agents should run, inspect, classify, and report snapshot evidence.
- Keep the first pass review-oriented: generated images are evidence for visual inspection, not pixel-diff approval tests.

## Out Of Scope

- Product/runtime/contract changes under `src/OpenCodeAvalonia.Core` or `src/OpenCodeAvalonia.Runtime`.
- Public `OpenCodeControl` screenshot, bitmap, or vision APIs.
- A `samples/OpenCodeAvalonia.SampleOrchestration` project or shared sample orchestration layer.
- Real sidecar startup, provider credentials, live sessions, real prompts, real workspace paths, or external account data.
- Agent-launched Windows GUI/app smoke routes unless explicitly authorized for that exact launch.
- Committed PNG baselines, CI failure gates, image-diff packages, or external AI image-analysis services in the first pass.

## Authority Inputs

- `AGENTS.md`
- `worktree-flow` skill
- `max-confidence` skill
- `avalonia` skill
- PnL-Drive Agent Vision research from `Simoyd/PnL-Drive`:
  - `AGENTS.md` UI Snapshot Workflow
  - `Docs/Agent/RUNBOOK.md` UI snapshot workflow
  - `Docs/Agent/TESTING.md` UI validation complement
  - `src/PnLDrive.UiSnapshots/Program.cs`
- OpenCodeAvalonia docs and source inspected during review:
  - `.gitignore`
  - `docs/architecture/repo-map.md`
  - `docs/playbooks/test-selection.md`
  - `docs/playbooks/debug-host-live-diagnostics.md`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
  - `tests/OpenCodeAvalonia.Controls.Tests/*`
  - `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/*`

## XHigh Review Lanes

Five read-only `investigate` lanes were dispatched. None were authorized to write, build, test, restore, branch, commit, or mutate files.

| Lane | Session | Lens | Key synthesis |
| --- | --- | --- | --- |
| 1 | `session-id-0852` | Architecture/product boundary | Put the mechanism in non-product tooling or test infrastructure; no public contracts; avoid product use of the word `snapshot` for PNGs where it can confuse session snapshots. |
| 2 | `session-id-0851` | Avalonia headless feasibility | Use existing Avalonia.Headless test infrastructure first; capture whole top-level after opening popups/flyouts; smoke whether popup roots are included. |
| 3 | `session-id-0850` | Target catalog and review ergonomics | Start with a narrow catalog covering composer/dropdown pain points, mixed transcript, startup overlay, approval/menu states, and one Zellij sample shell state. |
| 4 | `session-id-0849` | Workflow docs and artifact hygiene | Add a UI snapshot vision playbook, route it from docs, keep `.ui-snapshots/` ignored, and update validation guidance without making snapshots a global non-negotiable by default. |
| 5 | `session-id-0848` | Risk/security/CI limitations | Treat images as sensitive, use deterministic fake data, disable sidecar/provisioning, and report blocked capture honestly. |

## Technology Fit Follow-Up

A sixth read-only `investigate` lane, `session-id-0841`, compared the planned mechanism against realistic alternatives. The recommendation is to keep the first pass as an Avalonia.Headless capture/gallery workflow, but make the renderer requirement explicit: use Avalonia.Headless with Skia-enabled real pixel rendering, then review the generated PNG gallery manually or with an explicitly approved vision-capable agent.

Ranked technology fit from that review:

1. Avalonia.Headless + Skia screenshot gallery + manual/approved vision review: best first-pass mechanism for local/offline Avalonia control visual QA.
2. Targeted xUnit geometry/style assertions: best deterministic supplement for widths, resources, popup-open state, and selector invariants.
3. Shared design-token/template normalization: important mitigation, but not visual proof by itself.
4. Golden image approvals such as Verify/ImageSharp/SkiaSharp approval tests: useful later after capture stability is proven and committed binary baselines are accepted.
5. Appium/WinAppDriver/FlaUI/full GUI screenshots: only for explicitly authorized Windows compositor parity or release smoke; not a default agent route.
6. Browser/Playwright visual regression tooling: not a fit for native Avalonia desktop/control rendering.
7. Static XAML/style analysis: cheap supplement only; insufficient for runtime popup/dropdown styling.

Plan updates from that review are incorporated below: add Skia as a required capture dependency, make popup/dropdown pixel inclusion the first acceptance gate, record environment metadata, and keep external AI vision services out of scope unless explicitly approved.

## Max-Confidence Review Round

After the prereq compact handoff, four additional read-only `investigate` lanes reviewed the full plan. None were authorized to write, build, test, restore, branch, commit, or mutate files.

| Lane | Session | Lens | Key synthesis |
| --- | --- | --- | --- |
| 1 | `session-id-0839` | Architecture/product boundary | Keep the runner under `tools/`, avoid public screenshot APIs, do not reference test projects from the tool, disable Debug sidecar ensure when building sample references, and prefer tool-local synthetic fixtures. |
| 2 | `session-id-0838` | Avalonia capture feasibility | Make Fluent theme required, run captures serially on the UI thread, record render scaling and actual PNG size, wait for popup state/bounds before capture, and treat popup pixel inclusion as a hard first gate. |
| 3 | `session-id-0837` | Target/privacy/artifact hygiene | Use snapshot-specific redacted fixture data, keep manifest/gallery paths run-relative, avoid absolute/temp/workspace paths, and keep the gallery self-contained with relative links only. |
| 4 | `session-id-0836` | Validation/workflow/docs | Add the tool to the existing `tools` solution folder, keep capture commands as write-mode validation only, route docs through playbooks and test-selection, and classify `.ui-snapshots/` before committing. |

Synthesized outcome: no human-needed decision or plan-level blocker was found for the conservative first pass. The implementation should remain control-first and sidecar-free until the three popup/flyout proof targets pass or are explicitly reported blocked.

## Defaults And Decisions Made

- Name the feature `UI snapshot vision` or `UI capture vision` in docs; avoid implying product session snapshot semantics.
- Prefer a non-packable `tools/OpenCodeAvalonia.UiSnapshots` console project for the PnL-Drive-like command surface, with optional reuse of test fixtures where safe.
- Add the tool project to `OpenCodeAvalonia.sln` under the existing `tools` solution folder.
- Keep product assemblies free of `Avalonia.Headless` and snapshot-runner dependencies.
- Use Avalonia.Headless with Skia-backed rendering, not headless layout alone, so `CaptureRenderedFrame()` or the Avalonia 12 equivalent produces real PNG pixels.
- Use snapshot-specific deterministic fixture data. Existing headless tests can be shape references, but the tool should not reference `OpenCodeAvalonia.Controls.Tests` or copy raw fixtures that contain real-looking provider labels, absolute paths, temp paths, timestamps, or GUID workspace paths.
- Make `Avalonia.Themes.Fluent` a required runner dependency so controls have templates in the snapshot app.
- Use whole-top-level capture for dropdown/flyout proof instead of rendering only the control subtree.
- Use deterministic synthetic content and redacted labels only.
- Keep generated artifacts ignored and transient under `.ui-snapshots/`.
- Do not update `AGENTS.md` in the first implementation unless the user explicitly wants UI snapshots to become a repo-wide completion rule. A playbook plus test-selection docs is the safer default.

## Current Plan

### Phase 1: Tooling Skeleton

- Add a non-packable console project, likely `tools/OpenCodeAvalonia.UiSnapshots`.
- Reference only what is needed for headless UI construction and capture:
  - `Avalonia.Headless`
  - `Avalonia.Skia`
  - `Avalonia.Themes.Fluent`
  - `OpenCodeAvalonia.Controls`
  - selected sample host project only if the first pass includes Zellij shell captures, with sidecar ensure disabled on that reference/build path
  - no direct reference to `OpenCodeAvalonia.Controls.Tests`; prefer tool-local deterministic fixtures or a tiny non-product source-shared helper only if duplication becomes unsafe
- Add command options equivalent to PnL-Drive's workflow:
  - `--list`
  - `--out .ui-snapshots`
  - `--only <TargetIds>`
  - `--sizes 900x700,360x700,1600x980`
- Write `manifest.json` with target id, requested DIP size, actual PNG pixel size, status, run-relative output path, message, popup-proof status where relevant, and reviewer notes.
- Include environment metadata in `manifest.json`: OS/RID, .NET version, Avalonia version when available, requested size, actual pixel size, render scaling/DPI, theme, and capture route.
- Do not write absolute repo, home, temp, provider/account, or workspace paths into `manifest.json` or `index.html`.
- Write a self-contained `index.html` contact sheet sorted by target id and size, using relative image links and no external scripts, styles, or services.

### Phase 2: Capture Runtime

- Initialize Avalonia headless without visible GUI windows, with Skia enabled for real pixel output.
- Use an initialization shape equivalent to `.UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })`, adjusted only as required by the Avalonia 12 APIs available during implementation.
- Set render scaling explicitly, preferably `1`, and record it with the actual PNG size.
- Run captures serially on the Avalonia UI thread. Do not parallelize targets in the first pass.
- Create fixed-size `Window` or `TopLevel` hosts.
- Apply templates, show the window in headless mode, pump UI/layout, open the target overlay, wait until the overlay-open state and popup/flyout content bounds are observable, then capture the rendered frame.
- Prefer `TopLevel.CaptureRenderedFrame()` or the Avalonia 12 equivalent proven by an implementation smoke.
- First prove that open `ComboBox` dropdowns and attached `Flyout` surfaces are included in captured pixels before broadening the target catalog.
- Use high-contrast synthetic marker text or other unambiguous visual markers for popup proof targets so reviewers can confirm popup pixels, not just base-control pixels.
- If the rendered-frame API returns `null`, force or pump one additional render pass and retry once. If it still fails, mark the target failed or blocked in the manifest instead of writing a misleading success entry.
- If the normal rendered-frame path misses popup roots, redesign the capture route to capture popup/top-level surfaces separately or report dropdown visual capture as blocked; do not claim this mechanism prevents dropdown misses until popup pixels are proven.
- Do not launch DebugHost, Zellij SampleHost, `run-windows.cmd`, `debug-windows.cmd`, or `dotnet run` GUI app routes.

### Phase 3: Initial Target Catalog

Start with a compact first pass that directly addresses the current failure mode: source-level style changes did not prove actual dropdown pixels.

Implemented first-pass catalog:

| Target ID | Default size | Seeded state | Reviewer focus |
| --- | --- | --- | --- |
| `control-normal-dropdown` | `900x700` | Standalone Fluent `ComboBox` with synthetic marker dropdown items | Baseline popup/dropdown pixel inclusion |
| `control-agent-picker-open` | `900x700` | `OpenCodeControl` with sanitized session and `AgentPicker` dropdown open | Control-owned compact dropdown chrome and popup pixel inclusion |
| `control-run-target-flyout` | `900x700` | Sanitized session with `RunTargetButton` flyout open | Provider/model/variant panel density, border, radius, typography |
| `control-run-target-model-dropdown-open` | `900x700` | Run-target flyout open plus model picker dropdown open | Direct comparison against normal dropdown list chrome |
| `control-constrained-width` | `900x700`; use `360x700` for narrow proof | Sanitized session at requested width with composer selectors visible | Composer folding, clipping, and density under constrained width |
| `control-mixed-transcript` | `900x700` | Sanitized mixed transcript with markdown, reasoning, tool, and file rows | Markdown/code/tool/detail visual balance |

Skipped/deferred first-pass catalog entry:

| Target ID | Status | Reason |
| --- | --- | --- |
| `sample-zellij-shell` | skipped in manifest | Deferred because keeping it sidecar-free in this pass without public product APIs, sample orchestration, or broad sample-host seams was not feasible within the authorized conservative scope |

Deferred/future candidates from the original broader catalog: `control-ready-rich`, `control-compact-composer`, `control-startup-overlay`, `control-session-menu`, and `control-composer-suggestions`. They are not current implementation obligations and should be promoted only by a later task that needs those visual states. Defer DebugHost-specific captures unless a later task needs debug-panel proof. Defer committed baselines and exhaustive sample states.

### Phase 4: Docs And Workflow Integration

- Add `docs/playbooks/ui-snapshot-vision.md` covering:
  - when to run captures
  - command examples
  - target selection
  - artifact review order
  - visual findings to report
  - blocked/not-run wording
  - security/redaction expectations
- Update `docs/playbooks/test-selection.md` to state that UI snapshot vision supplements deterministic tests and manual validation; it does not replace `Speed!=Slow`, matching `Risk=<area>` tests, or explicitly authorized manual UI smoke.
- Update `docs/architecture/repo-map.md` if a new tool project is added.
- Update `docs/README.md` if the playbook should be discoverable from the docs index.
- Update `.gitignore` only if implementation chooses a path other than existing ignored `.ui-snapshots/`.

### Phase 5: Validation And Handoff Expectations

- Focused implementation validation:
  - `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`
  - `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --list`
  - `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-agent-picker-open,control-run-target-flyout,control-run-target-model-dropdown-open`
  - inspect `manifest.json`, `index.html`, and generated PNGs
- First implementation must explicitly inspect the three dropdown/flyout PNGs above and record whether open popup pixels were captured.
- Snapshot commands are write-mode validation because they generate ignored artifacts. They are forbidden during read-only investigation.
- Before committing implementation work, classify `.ui-snapshots/` as transient/ignored output and verify no generated images or galleries are staged.
- Normal validation remains:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
  - matching risk tests if implementation touches tagged slow-risk areas
- If implementation touches control XAML/styles/headless visual fixtures beyond the new tool, run `Risk=ControlRichSurface`; add transcript risk groups only if transcript rendering/scroll behavior is touched.
- Final implementation response must report snapshot generation as `passed`, `failed`, `blocked`, or `not run` and must not imply visual acceptance if images were not inspected.

## Human-Needed Decisions

None for the conservative first implementation pass.

Ask before expanding into any of these:

- committed PNG baselines
- CI-enforced pixel/image comparisons
- external AI/vision-model review services
- capture of real sessions, prompts, provider/account data, or live workspaces
- making UI snapshot vision a repo-wide non-negotiable completion rule in `AGENTS.md`

## Gaps, Concerns, And Blockers

- The exact Avalonia 12 capture API and whether it includes popup/flyout roots must be proven during implementation.
- Headless capture must use Skia-backed rendering. Headless layout without real pixel drawing is not sufficient for this plan.
- Pixel output can vary by OS, fonts, DPI, renderer, and CI image; first-pass proof should be visual review, not pixel equality.
- Current fake sessions are primarily test-local and may include real-looking labels or paths. Implementation should use tool-local sanitized fixtures or extract a narrow non-product fixture helper only if duplication becomes unsafe.
- Snapshot artifacts can expose sensitive UI text. Synthetic fixture data and ignored artifact paths are mandatory.
- Headless captures are not Windows compositor proof. Manual Windows UI validation remains operator-owned unless explicitly authorized.
- Building sample references can trigger Debug sidecar ensure targets unless disabled. Keep snapshot build/run validation sidecar-free with `OpenCodeAvaloniaEnsureDevSidecar=false` unless a later task explicitly asks for sidecar proof.

## Prerequisite Findings

A read-only xhigh prerequisite lane, `session-id-0840`, investigated whether implementation/running this mechanism requires work outside the repo. It found no required external install blocker on the current WSL machine.

Likely already satisfied in the current environment:

- WSL/Linux `.NET 10 SDK` is installed and matches the repo's `net10.0` target posture.
- Ubuntu WSL2 x64/glibc runtime is present.
- Existing repo test projects already use `Avalonia.Headless 12.0.1`.
- `Avalonia.Skia`, SkiaSharp native Linux assets, HarfBuzz native assets, and related packages are present in the local NuGet cache.
- Cached `libSkiaSharp.so` native dependencies resolved with no missing `ldd` entries in the prereq review.
- `fontconfig` and basic fonts are present; `sans-serif` resolves to a usable font.
- `.ui-snapshots/` is already gitignored.

Required only on fresh or minimal machines:

- `.NET 10 SDK`.
- NuGet connectivity or a pre-populated NuGet cache for Avalonia/Skia packages.
- Linux runtime/font packages that provide `fontconfig`, `freetype`, PNG/zlib/brotli/expat/glibc-related libraries, and basic fonts.

Optional only:

- Browser or image viewer for inspecting `.ui-snapshots/<run-id>/index.html` and PNGs.
- Windows-side setup only if explicitly doing Windows compositor/manual parity proof.
- External AI vision services are not required and remain out of first-pass scope unless explicitly approved.

Prerequisite checks that can be run read-only before implementation, if needed:

- `dotnet --info`
- `cmd.exe /c dotnet --info` for optional Windows SDK inspection
- `uname -a`
- `ldd --version`
- `fc-match -V` and `fc-match sans-serif`
- `ldd ~/.nuget/packages/skiasharp.nativeassets.linux/<version>/runtimes/linux-x64/native/libSkiaSharp.so`

Work that should stay inside the repo/package graph rather than becoming user-installed prerequisites:

- Add the snapshot runner/tool project.
- Add `Avalonia.Headless`, `Avalonia.Skia`, and theme/font package references as needed.
- Let NuGet provide SkiaSharp and native asset packages.
- Keep product assemblies free of the runner/headless dependencies.

## Acceptance Criteria

- A developer/agent can list available visual targets without launching an interactive app.
- A developer/agent can capture selected targets into `.ui-snapshots/<run-id>/`.
- `manifest.json` clearly distinguishes captured, skipped, and failed targets.
- `manifest.json` records enough environment/capture-route metadata to explain rendering differences across machines.
- `manifest.json` and `index.html` use run-relative artifact paths and do not expose absolute repo, home, temp, provider/account, or workspace paths.
- `index.html` provides a simple review gallery for the generated PNGs.
- Initial targets include the normal dropdown reference and run-target/model selector open states needed to prevent another source-only styling miss.
- Initial implementation proves the normal dropdown and model/run-target dropdown/flyout pixels are actually present in generated images, or reports that route as blocked.
- Artifacts are ignored and not committed by default.
- Product contracts and runtime behavior are unchanged.
- Docs tell agents how to report visual validation honestly when captures are blocked or not run.

## Validation Strategy

Planning-only validation for this plan:

- Read-only xhigh review lanes completed.
- Max-confidence read-only review round completed.
- No product build/test/snapshot commands were run because the user requested planning only and no implementation.

Future implementation validation:

- Build the solution.
- Run the snapshot list command.
- Generate selected first-pass captures.
- Inspect manifest/gallery/images.
- Run fast tests and any matching risk tests.
- Run docs-maintenance checks for docs changes.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not run; the current implementation used headless PNG generation and local image inspection only, not Windows/manual app smoke.
- Snapshot generation: passed locally for `.ui-snapshots/run-local/` first-pass captures; artifacts remain ignored/transient and are not intended for commit.
- `sample-zellij-shell`: skipped/deferred because keeping it sidecar-free in this pass without public product APIs, sample orchestration, or broad sample-host seams was not feasible within the authorized conservative scope.
- External vision services: not authorized and out of scope for the first pass.
- Real user/provider/session data: not authorized and out of scope.

## Implementation Handoff

When implementation is authorized, start from this plan and keep the first pass boring:

1. Add the non-packable snapshot runner/tool.
2. Use Avalonia.Headless with Skia-backed pixel rendering plus sanitized, snapshot-specific deterministic data.
3. Use existing fake sessions only as shape references; do not reuse raw test data that contains real-looking labels, absolute paths, timestamps, or temp workspace paths.
4. Prove one closed baseline and the three dropdown/open overlay targets first.
5. Confirm the captured PNGs contain popup/flyout pixels before broadening the target catalog.
6. Add the gallery/manifest output, including environment metadata and run-relative paths.
7. Update docs and route the playbook.
8. Run focused sidecar-free commands, inspect images, classify `.ui-snapshots/`, then run normal tests.

Do not fix the model selector styling as part of implementing the mechanism unless the user explicitly asks for styling changes in the implementation prompt. The mechanism should first make the visual mismatch observable.

## Lifecycle Ledger

- [x] status: done | owner: @build | scope: workflow | deliverable: planning task worktree created from `origin/dev` | verification: `git rev-parse --show-toplevel && git branch --show-current && git status --short --ignore-submodules=none` | blocker: none
- [x] status: done | owner: investigate lane 1 | scope: architecture/product boundary | deliverable: non-product tooling recommendation | verification: `session-id-0852` report | blocker: none
- [x] status: done | owner: investigate lane 2 | scope: Avalonia headless feasibility | deliverable: capture mechanics and popup/flyout risk findings | verification: `session-id-0851` report | blocker: none
- [x] status: done | owner: investigate lane 3 | scope: target catalog | deliverable: initial target list and visual review criteria | verification: `session-id-0850` report | blocker: none
- [x] status: done | owner: investigate lane 4 | scope: workflow/docs/artifact hygiene | deliverable: playbook/docs integration recommendations | verification: `session-id-0849` report | blocker: none
- [x] status: done | owner: investigate lane 5 | scope: risk/security/CI | deliverable: privacy and environment risk mitigations | verification: `session-id-0848` report | blocker: none
- [x] status: done | owner: @build | scope: synthesis | deliverable: plan-only Markdown artifact | verification: this file | blocker: none
- [x] status: done | owner: investigate technology-fit lane | scope: mechanism comparison | deliverable: confirmed Avalonia.Headless + Skia capture/gallery as best first-pass mechanism and ranked alternatives | verification: `session-id-0841` report | blocker: none
- [x] status: done | owner: @build | scope: plan update | deliverable: Skia recommendation incorporated without implementation | verification: this file | blocker: none
- [x] status: done | owner: investigate prerequisite lane | scope: outside-repo prerequisites | deliverable: confirmed no required current-machine install blocker and recorded fresh-machine prerequisites | verification: `session-id-0840` report | blocker: none
- [x] status: done | owner: @build | scope: compact handoff | deliverable: prerequisite and resumption context incorporated before compaction | verification: this file | blocker: none
- [x] status: done | owner: investigate max-confidence lane 1 | scope: architecture/product boundary | deliverable: sidecar-free non-product tool placement and dependency recommendations | verification: `session-id-0839` report | blocker: none
- [x] status: done | owner: investigate max-confidence lane 2 | scope: Avalonia capture feasibility | deliverable: serial Skia/Fluent capture and popup proof recommendations | verification: `session-id-0838` report | blocker: none
- [x] status: done | owner: investigate max-confidence lane 3 | scope: target/privacy/artifact hygiene | deliverable: sanitized fixture and run-relative artifact recommendations | verification: `session-id-0837` report | blocker: none
- [x] status: done | owner: investigate max-confidence lane 4 | scope: validation/workflow/docs | deliverable: sidecar-free validation and docs routing recommendations | verification: `session-id-0836` report | blocker: none
- [x] status: done | owner: @build | scope: max-confidence synthesis | deliverable: plan refinements incorporated without implementation | verification: this file | blocker: none
- [x] status: done | owner: @implementation | scope: tool project | deliverable: non-packable `tools/OpenCodeAvalonia.UiSnapshots` runner with `--list`, `--out`, `--only`, `--sizes`, sanitized fixtures, manifest, gallery, and Skia-backed Avalonia.Headless capture | verification: `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --list`; snapshot generation command below | blocker: none
- [x] status: done | owner: @implementation | scope: popup/flyout proof | deliverable: generated PNGs for `control-agent-picker-open`, `control-run-target-flyout`, and `control-run-target-model-dropdown-open` with visible dropdown/flyout pixels | verification: `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-agent-picker-open,control-run-target-flyout,control-run-target-model-dropdown-open`; local image inspection of generated PNGs | blocker: none
- [x] status: done | owner: @implementation | scope: docs integration | deliverable: UI snapshot playbook plus test-selection, repo-map, docs index, and current-state routing updates | verification: reviewed docs diff | blocker: none
- [x] status: done | owner: @implementation | scope: deferred target classification | deliverable: `sample-zellij-shell` listed and manifest-skipped without adding public APIs, sample orchestration, or broad sample seams | verification: full catalog run includes skipped manifest entries | blocker: none
- [x] status: done | owner: @implementation | scope: review-finding fix | deliverable: popup-proof failure now marks proof-required targets failed and the active plan catalog matches the implemented first-pass target catalog | verification: targeted post-review validation run | blocker: none
