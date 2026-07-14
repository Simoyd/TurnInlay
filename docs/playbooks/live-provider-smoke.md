# Live Provider Headless Smoke

`tools/OpenCodeAvalonia.LiveSmoke` is a manual, opt-in real-provider validation utility. It starts the repo-selected current-RID custom sidecar, attaches a real runtime session to a rendered Avalonia.Headless `OpenCodeControl`, submits a bounded parent prompt, and writes ignored local evidence under `artifacts/live-smoke/`.

It is not a CI test, model-response evaluator, scorecard, replay fixture, golden-answer harness, or substitute for the canonical fast/slow suites.

## Safety And Preconditions

- Obtain explicit authorization for the exact live prompt and maximum parent submission count before running it. The utility enforces `1..5` parent attempts.
- Expect real provider usage and normal agent/tool effects inside the selected workspace. Use only a workspace the operator authorizes.
- The default exact run target is primary agent `build`, model `openai/gpt-5.6-luna`, variant `low`. Catalog absence or mismatch fails closed; the utility never substitutes another agent/model/variant.
- The default workspace is `/home/operator/source/repos/chat`, prompt is `Output pong`, and maximum is five parent submissions.
- The default source profile is `~/.local/state/opencodeavalonia/source-dev`. It must already contain propagated `sidecar-state/config/opencode.json` and `sidecar-state/data/auth.json`.
- Source config/auth are read-only inputs. Each run copies operational config content and auth into a unique metadata-owned environment under ignored `artifacts/live-smoke/`; auth contents are never printed and Unix auth mode is owner read/write.
- The run-local profile disables project config so the selected source profile remains the configuration authority for the proof.
- Do not stage or share generated evidence without reviewing it. Screenshots and `evidence.json` can contain prompt/assistant text.

## Authorized Run

The explicit sidecar-ensure property keeps sidecar provisioning opt-in; ordinary solution builds do not run the smoke or provision its app-local sidecar:

```bash
dotnet run --project tools/OpenCodeAvalonia.LiveSmoke/OpenCodeAvalonia.LiveSmoke.csproj \
  -p:OpenCodeAvaloniaLiveSmokeEnsureSidecar=true -- \
  --workspace /home/operator/source/repos/chat \
  --prompt "Output pong" \
  --agent build \
  --model openai/gpt-5.6-luna \
  --variant low \
  --attempts 5
```

The ensure step uses the same selected-source/current-RID artifact route as DebugHost. It does not accept official sidecars or ambient `PATH` executables.

Use `--sidecar-root <path>` only for an exact repo-selected custom artifact. Other options are listed by:

```bash
dotnet run --no-build --project tools/OpenCodeAvalonia.LiveSmoke/OpenCodeAvalonia.LiveSmoke.csproj -- --help
```

## Evidence And Acceptance

Each run writes a unique directory containing:

- `evidence.json`: requested/observed target, parent submission count, terminal response, exact metadata checks, rendered bounds, and failure reason when applicable;
- `attempt-<n>.png`: rendered 900x700 control frame for each attempt that reached response capture;
- `environment/`: private run-local copied config/auth and runtime state.

The command returns success only when all of these are true:

1. the live catalog contains exact primary-selectable `build` and exact `openai/gpt-5.6-luna` with `low`;
2. the runtime retains that exact current run target;
3. a new terminal assistant message reports exact matching agent/model/variant metadata;
4. response text contains the deterministic word `pong`;
5. the rendered control has positive bounds and pixels, visible text contains the response/Pong proof, the startup overlay is gone, and no `Responding` status remains. The composer keeps its normal `Stop` button in the visual tree when idle, so that label alone is not active-run evidence.

Natural child Tasks are neither blocked nor separately counted. The attempt budget counts only parent prompt submissions made by this utility.

Report provider proof, screenshot generation/inspection, deterministic tests, fast suite, and selected-sidecar validation separately and honestly as `passed`, `failed`, `timed out`, `blocked`, or `not run`.
