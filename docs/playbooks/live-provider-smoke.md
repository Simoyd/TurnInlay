# Live Provider Headless Smoke

`tools/OpenCodeAvalonia.LiveSmoke` is a manual, opt-in real-provider observation utility. It starts the repo-selected current-RID custom sidecar, attaches a real runtime session to a rendered Avalonia.Headless `OpenCodeControl`, submits one explicitly supplied parent prompt, and writes ignored local evidence under `artifacts/live-smoke/`. An explicitly requested `--stop-on-generic-task` observation can abort the active run as soon as the rendered control shows a completed generic `Tool — task:` row without an activity summary.

It is not a semantic pass/fail test, CI test, model-response evaluator, scorecard, replay fixture, golden-answer harness, or substitute for the canonical fast/slow suites. It records actual provider/runtime/control behavior without requiring response wording, tool use, child Tasks, secondary lines, or a prescribed event sequence.

Candidate B implementation/QA closure does not require a provider invocation. Its current completion evidence is deterministic focused/fast proof plus the helper-driven selected-current-RID all-slow suite, including managed and advanced source-cut topologies. The final Candidate B handoff ran no Live Smoke/provider command; use the modes below only for a separately authorized manual observation, not to reopen completed status-liveness or transcript-convergence proof.

## Safety And Preconditions

- Obtain explicit authorization for the exact live prompt before running it. Each invocation submits exactly once; run it again only under an authorized provider-submission budget.
- Expect real provider usage and normal agent/tool effects inside the selected workspace. Use only a workspace the operator authorizes.
- The default exact run target is primary agent `build`, model `openai/gpt-5.6-luna`, variant `low`. Catalog absence or mismatch fails closed; the utility never substitutes another agent/model/variant.
- The default workspace is `/home/operator/source/repos/chat`. There is no default prompt: omitting or blanking `--prompt` is a command-line error before sidecar/profile startup.
- The default source profile is `~/.local/state/opencodeavalonia/source-dev`. It must already contain propagated `sidecar-state/config/opencode.json` and `sidecar-state/data/auth.json`.
- Source config/auth are read-only inputs. Each run copies operational config content and auth into a unique metadata-owned environment under ignored `artifacts/live-smoke/`; auth contents are never printed and Unix auth mode is owner read/write.
- The run-local profile disables project config so the selected source profile remains the configuration authority for the proof.
- Do not stage or share generated evidence without reviewing it. Screenshots and `evidence.json` can contain prompt/assistant text. After the authorized cleanup destination contains the source (`dev_local` for primary closeout, retained task for same-prompt worker consolidation), guarded cleanup deletes that source worktree's entire ignored `artifacts/live-smoke/` tree only when exact-path, tracked-content, nested-Git and link/reparse guards pass. Preserve required sanitized proof in the retained task first; deliberately export raw evidence only when the operator explicitly needs it. Retained-task output is not a worker-cleanup target.

## Authorized Run

The explicit sidecar-ensure property keeps sidecar provisioning opt-in; ordinary solution builds do not run the smoke or provision its app-local sidecar:

```bash
dotnet run --project tools/OpenCodeAvalonia.LiveSmoke/OpenCodeAvalonia.LiveSmoke.csproj \
  -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=true -- \
  --workspace /home/operator/source/repos/chat \
  --prompt "<exact authorized prompt>" \
  --agent build \
  --model openai/gpt-5.6-luna \
  --variant low
```

Append `--stop-on-generic-task` only when the authorized observation must abort on the first completed generic Task row without an activity summary.

Append `--detach-control-during-task` only for an authorized inactive-workspace reproduction. The harness starts a second normal runtime session for the alternate workspace control, waits for the target session's first exact active foreground Task, and emulates the SampleHost render lifecycle under a persistent pane grid: it detaches the target control from its pane `Border`, prunes that pane host, creates and hydrates the alternate workspace host, keeps both sessions/controls alive while the target is detached, then creates a new target placeholder host and hydrates it with the same target control only after the entire parent turn returns to terminal ready state. This permits later Task rows and parent activity to occur while the target workspace remains inactive. It adds no product UI and submits no prompt to the alternate session.

Add `--task-remount-cycles <0..20>` with detach mode to emulate repeated workspace switching while the parent turn remains active. Each cycle prunes the current pane host, commits the other workspace's placeholder, and hydrates that newly created host with the existing workspace control; after the requested cycles, the target stays detached until parent-turn completion.

Add `--inactive-workspace-prompt "<exact authorized prompt>"` with detach mode only when the authorized observation requires concurrent provider activity in both SampleHost-style workspace sessions. The alternate prompt is submitted exactly once through the alternate session's independently verified exact run target; it is recorded in sensitive local evidence and increases the parent-submission count by one.

Add `--setup-prompt "<exact authorized prompt>" --compact-after-setup` only for an explicitly authorized compaction narrowing. Live Smoke submits the setup prompt once to the mounted target session, waits for that turn to return to terminal ready state, executes the target session's normal Compact runtime action, then requires the session to return to ready/not-busy and the descriptor-backed `Compacted` row to render before it captures the compacted state or submits the primary observation prompt. A compaction that remains busy or needs the next prompt to expose its archive fails the invocation. The setup submission and provider-backed compaction each consume authorization budget and are recorded in sensitive local evidence. Do not combine this mode with the first tab-only reproduction attempt.

Append `--verify-transcript-regions` to that compact-setup mode only when the authorized setup prompt is expected to create real intermediate reasoning/tool rows and the observation must mechanically prove the transcript disclosures. The harness requires and expands the completed setup turn's `Working` region before compaction, proves the descriptor-backed `Compacted` row exists after manual compaction settles and before the follow-up, then selects that region after the follow-up and requires its nested `Working` disclosure plus an expandable tool detail. It captures explicit `working-expanded`, `after-compaction`, `regions-collapsed`, and `compaction-expanded` frames plus top-level and selected-region visible/expanded counts. Missing regions, flattened historical rows, missing nested tool detail, or incomplete selected-region projection fail the invocation rather than being reported as successful. This verifies projection mechanics and rendered structure, not model-response meaning.

Use `--setup-prompt "<first authorized prompt>" --prompt "<second authorized prompt>" --verify-repeated-compaction-regions` only for explicit repeated-compaction authorization. This dedicated mode cannot combine with compact-setup, transcript-region, generic-task-stop, detach, or inactive-workspace modes. It submits the supplied two prompts, compacts once, requires and expands one descriptor containing both prompt texts, submits fixed `output pong` and `output pong again` prompts, compacts again, requires two descriptors, and independently re-expands the first and second descriptors with their exact assigned prompt texts. The second descriptor must begin with the first descriptor's exact source summary before its own prompt rows. The harness requires that summary to retain reasoning plus Markdown heading/list blocks through the canonical renderer, requires the existing message-copy button, invokes it, and verifies the copied whole-message text. The mode consumes four prompt submissions plus two provider-backed compactions, records every frame under ignored sensitive evidence, and evaluates no response meaning or quality.

Append `--enable-background-subagents` only for an explicitly authorized experimental background-Task observation. Live Smoke still resolves the repo-selected current-RID custom artifact and preserves the private run-local profile, generated Basic authentication, loopback endpoint, credential redaction, process-liveness checks, and process disposal, but starts one dedicated non-shared sidecar so the experimental environment flag can be applied after the normal inherited-environment scrub. The dedicated process is supplied to Runtime through its normal lease contract; product Runtime launch policy is unchanged.

The ensure step uses the same selected-source/current-RID artifact route as DebugHost. It does not accept official sidecars or ambient `PATH` executables.

Use `--sidecar-root <path>` only for an exact repo-selected custom artifact. Other options are listed by:

```bash
dotnet run --no-build --project tools/OpenCodeAvalonia.LiveSmoke/OpenCodeAvalonia.LiveSmoke.csproj -- --help
```

## Evidence And Acceptance

Each run writes a unique directory containing:

- `evidence.json`: requested/observed target, terminal response when present, exact metadata observation, bounded frame timeline, cumulatively retained redacted event/task provenance, bounded authoritative child-message part shapes when child bindings exist, and operational failure reason when applicable;
- `frame-<n>-<phase>.png`: periodic rendered 900x700 control frames before, during, and after the observed run;
- `environment/`: private run-local copied config/auth and runtime state.

The command returns operational success when all of these are true:

1. the live catalog contains exact primary-selectable `build` and exact `openai/gpt-5.6-luna` with `low`;
2. the runtime retains that exact current run target;
3. the single prompt submission is accepted and either the runtime returns to a terminal ready state after observed run activity or the explicitly requested generic-Task stop condition is rendered and the active run is aborted;
4. rendered frames can be captured from the real control.

Each frame also records the latest `OpenCodeControl.SessionStateChanged` state/status and publication count beside the authoritative Runtime state. This is mechanical lifecycle evidence for host caches such as Zellij's pane state; it does not replace the attached session as the close-decision authority.

Response metadata, visible text, child lifecycle/activity state, and event provenance are observations, not semantic acceptance criteria. Without `--stop-on-generic-task`, `--verify-transcript-regions`, or `--verify-repeated-compaction-regions`, a run can complete even if the response is empty, the requested behavior does not occur, or a child Task is not created. The generic-Task flag checks only its exact rendered mechanical symptom. The transcript-region flag checks manual-compaction settlement, pre-follow-up compact-region presence, nested region structure, expansion, and Runtime-owned selected-region projection. The repeated-compaction flag checks exact descriptor count and assigned prompt presence in each independently recalled partition, then verifies the second region's exact preceding source summary has canonical reasoning and Markdown heading/list structure plus a working whole-message Copy action. None of these modes evaluates model-response meaning.

The JSON uses run-scoped opaque tokens for diagnostic identifiers and excludes prompt/output text from runtime event projections, tool inputs/outputs, paths, raw SSE payloads, auth, and the token map. Compact incident files additionally exclude raw/stable product identities and copy only allowlisted sidecar scalar facts. Child-message diagnostics retain only part/tool/status/title-presence and identifier-presence shapes plus bounded provenance classifications; optional Task IDs are represented only as absent/blank/nonblank/non-string/duplicate shape. The top-level requested prompt, terminal response text, bounded visible text, screenshots, and copied environment remain sensitive local evidence.

Report operational completion, observed behavior, screenshot inspection, deterministic mechanical tests, fast suite, and selected-sidecar validation separately and honestly as `passed`, `failed`, `timed out`, `blocked`, `inconclusive`, or `not run`.
