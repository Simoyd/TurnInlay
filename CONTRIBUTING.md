# Contributing to TurnInlay

TurnInlay is in **initial development**. The API, runtime behavior and storage formats are changing. A small reproduction, a correction to the docs or a focused test can be as useful as a new feature. Review and support are [best effort](SUPPORT.md).

**Suspect a vulnerability?** Follow [Security](SECURITY.md). Don't put details, reproductions or sensitive logs in a public issue or pull request.

## Start from a regular clone

Follow the [Quick start](README.md#quick-start) for a preview that needs no provider or submodule. For sample builds or tests, check the [prerequisites](README.md#build-and-test) and [third-party terms](README.md#license) before running this from the root of a clean checkout:

```bash
git submodule update --init -- upstream/opencode
git submodule status -- upstream/opencode
```

Use the revision recorded by the parent, not the latest branch of OpenCode. A leading space in the status line means the revisions match. If you have local changes in the submodule, preserve them before updating.

For a public contribution, work on a branch in your fork. **You don't need the maintainers' branch layout, a separate bare repository, special remotes or any `scripts/agent-*` helpers.** The agent instructions and workflow playbooks describe a maintainer environment, not setup steps for a public clone. The dated files in `plans/` record development history; they aren't a backlog or a promise that a feature works.

## Choose a focused change

- Start with [known limitations](docs/reference/alpha-status-and-known-limitations.md) and check the behavior on your revision. Describe what you expected and what actually happened.
- Keep reusable session behavior in `src/` and application-specific layout and policy in the relevant sample. See [product boundaries](docs/architecture/product-boundary.md) and [code style](docs/playbooks/code-style.md).
- If a public interface changes, explain what a host needs to do differently. Update affected samples, tests and [contract documentation](docs/reference/control-contract.md) together.
- A parent commit records only the OpenCode commit ID, **not its source changes**. Don't accidentally submit a moved submodule pointer. If a fix requires a change in the fork, explain the dependency and make sure reviewers can obtain that exact source. Never include a local executable as a workaround.

## Check your change

For code changes, [build and run the fast tests](README.md#build-and-test). For a change that affects the runtime or how the sidecar starts, also run the relevant slow tests. For example, from the repository root on Linux or WSL:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
```

Omit the filter for the full slow suite. The helper builds the sample and prepares the pinned sidecar without opening the GUI. The first run can download dependencies and take several minutes. See [test selection](docs/playbooks/test-selection.md) for other areas and platform limits.

For wording-only changes, check links and examples in the rendered Markdown and run `git diff --check` before staging. For UI changes, the [headless snapshot tool](docs/playbooks/ui-snapshot-vision.md) can show the control with synthetic data. A screenshot doesn't verify a live session.

## Share a change

Keep the diff small enough to review. In the pull request, include:

1. The problem, a minimal reproduction using disposable data, and the effect of the change.
2. Platform, relevant tool versions and the checks you ran, including any failures or skipped checks. Distinguish a simulated session from a real sidecar or provider.
3. Any breaking API, permission, persistence or upgrade implications.

Review the entire diff and commit history before sharing. Remove personal paths, prompts, credentials, private endpoints and identifiers from examples. Don't attach raw logs, session databases, dumps or build outputs. If a real secret escaped, revoke it before doing anything else. See [Security](SECURITY.md) for private reporting.
