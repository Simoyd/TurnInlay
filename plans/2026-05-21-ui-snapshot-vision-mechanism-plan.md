# 2026-05-21 UI Snapshot Vision Mechanism Plan

## Status

- Phase: planning-only, ready for a separate implementation prompt
- Last updated: 2026-05-21
- Current confidence: high for a first narrow implementation pass using Avalonia.Headless plus Skia-rendered capture; exact popup capture behavior still needs an implementation smoke
- Next action: implement the tooling and docs in a separate task branch if authorized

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

## Defaults And Decisions Made

- Name the feature `UI snapshot vision` or `UI capture vision` in docs; avoid implying product session snapshot semantics.
- Prefer a non-packable `tools/OpenCodeAvalonia.UiSnapshots` console project for the PnL-Drive-like command surface, with optional reuse of test fixtures where safe.
- Keep product assemblies free of `Avalonia.Headless` and snapshot-runner dependencies.
- Use Avalonia.Headless with Skia-backed rendering, not headless layout alone, so `CaptureRenderedFrame()` or the Avalonia 12 equivalent produces real PNG pixels.
- Use existing headless test fixtures and fake sessions as the seed source; extract only minimal shared test-support helpers if implementation needs them.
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
  - `Avalonia.Themes.Fluent` if required by test host setup
  - `OpenCodeAvalonia.Controls`
  - selected sample host project only if the first pass includes Zellij shell captures
  - test-support project/helpers only if a narrow fixture extraction is safer than duplication
- Add command options equivalent to PnL-Drive's workflow:
  - `--list`
  - `--out .ui-snapshots`
  - `--only <TargetIds>`
  - `--sizes 900x700,360x700,1600x980`
- Write `manifest.json` with target id, size, status, output path, message, and reviewer notes.
- Include environment metadata in `manifest.json`: OS/RID, .NET version, Avalonia version when available, target size, render scaling/DPI, theme, and capture route.
- Write `index.html` contact sheet sorted by target id and size.

### Phase 2: Capture Runtime

- Initialize Avalonia headless without visible GUI windows, with Skia enabled for real pixel output.
- Use an initialization shape equivalent to `.UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })`, adjusted only as required by the Avalonia 12 APIs available during implementation.
- Create fixed-size `Window` or `TopLevel` hosts.
- Apply templates, show the window in headless mode, pump UI/layout, open the target overlay, then capture the rendered frame.
- Prefer `TopLevel.CaptureRenderedFrame()` or the Avalonia 12 equivalent proven by an implementation smoke.
- First prove that open `ComboBox` dropdowns and attached `Flyout` surfaces are included in captured pixels before broadening the target catalog.
- If the normal rendered-frame path misses popup roots, redesign the capture route to capture popup/top-level surfaces separately or report dropdown visual capture as blocked; do not claim this mechanism prevents dropdown misses until popup pixels are proven.
- Do not launch DebugHost, Zellij SampleHost, `run-windows.cmd`, `debug-windows.cmd`, or `dotnet run` GUI app routes.

### Phase 3: Initial Target Catalog

Start with a compact first pass that directly addresses the current failure mode: source-level style changes did not prove actual dropdown pixels.

| Target ID | Size | Seeded state | Reviewer focus |
| --- | --- | --- | --- |
| `control-ready-rich` | `900x700` | Rich fake session with default composer visible | Baseline density, text color, transcript/composer balance |
| `control-agent-picker-open` | `900x700` | Rich/power fake session, `AgentPicker` dropdown open | Normal compact dropdown reference |
| `control-run-target-flyout` | `900x700` | Power fake session, `RunTargetButton` flyout open | Provider/model/variant panel density, border, radius, typography |
| `control-run-target-model-dropdown-open` | `900x700` | Run-target flyout open plus model picker dropdown open | Direct comparison against normal dropdown list chrome |
| `control-compact-composer` | `360x700` | Power fake session in narrow width | Send/Stop rail, Attach/Agent/RunTarget folded layout, clipping/overlap |
| `control-startup-overlay` | `900x700` | No session/needs startup | Startup affordance and backdrop/scrim |
| `control-session-menu` | `900x700` | Fake session with session menu open | Menu panel density and surface styling |
| `control-composer-suggestions` | `900x700` | Composer text that opens suggestions | Suggestion card density and selected row visibility |
| `control-mixed-transcript` | `900x700` | Mixed fake transcript with tool/detail content expanded | Markdown/code/tool/detail visual balance |
| `sample-zellij-shell` | `1600x980` | Zellij sample shell with stubbed/fake pane lifecycle | Workspace bar, pane seams, embedded controls, layout selector if feasible |

Defer DebugHost-specific captures unless a later task needs debug-panel proof. Defer committed baselines and exhaustive sample states.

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
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --list`
  - `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-agent-picker-open,control-run-target-flyout,control-run-target-model-dropdown-open`
  - inspect `manifest.json`, `index.html`, and generated PNGs
- First implementation must explicitly inspect the three dropdown/flyout PNGs above and record whether open popup pixels were captured.
- Normal validation remains:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - matching risk tests if implementation touches tagged slow-risk areas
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
- Current fake sessions are primarily test-local. Implementation must either keep the runner in/near test infrastructure or extract a narrow shared fixture without widening product surface.
- Snapshot artifacts can expose sensitive UI text. Synthetic fixture data and ignored artifact paths are mandatory.
- Headless captures are not Windows compositor proof. Manual Windows UI validation remains operator-owned unless explicitly authorized.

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
- `index.html` provides a simple review gallery for the generated PNGs.
- Initial targets include the normal dropdown reference and run-target/model selector open states needed to prevent another source-only styling miss.
- Initial implementation proves the normal dropdown and model/run-target dropdown/flyout pixels are actually present in generated images, or reports that route as blocked.
- Artifacts are ignored and not committed by default.
- Product contracts and runtime behavior are unchanged.
- Docs tell agents how to report visual validation honestly when captures are blocked or not run.

## Validation Strategy

Planning-only validation for this plan:

- Read-only xhigh review lanes completed.
- No product build/test/snapshot commands were run because the user requested planning only and no implementation.

Future implementation validation:

- Build the solution.
- Run the snapshot list command.
- Generate selected first-pass captures.
- Inspect manifest/gallery/images.
- Run fast tests and any matching risk tests.
- Run docs-maintenance checks for docs changes.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not part of this planning task.
- Snapshot generation: not run because the requested scope is plan-only and the mechanism does not exist yet.
- External vision services: not authorized and out of scope for the first pass.
- Real user/provider/session data: not authorized and out of scope.

## Implementation Handoff

When implementation is authorized, start from this plan and keep the first pass boring:

1. Add the non-packable snapshot runner/tool.
2. Use Avalonia.Headless with Skia-backed pixel rendering plus existing fake session data.
3. Prove one closed baseline and two dropdown/open overlay targets first.
4. Confirm the captured PNGs contain popup/flyout pixels before broadening the target catalog.
5. Add the gallery/manifest output, including environment metadata.
6. Update docs and route the playbook.
7. Run focused commands, inspect images, then run normal tests.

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
