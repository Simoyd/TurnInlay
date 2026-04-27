# Upstream Runtime Artifact Intake Documentation Lock Plan

## Status
- Owner: current agent in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-upstream-artifact-doc-lock`
- Branch: `ai/upstream-artifact-doc-lock`
- Started: 2026-04-27

## Problem
The staged-context incident exposed a process gap: upstream OpenCode source changes, parent gitlinks, and fake/source tests were treated as enough even though the supported runtime launches a packaged sidecar artifact that did not contain the new route.

## Scope
- Documentation and policy only.
- No product-code fix or sidecar intake in this work unit.
- Lock future upstream-runtime seam work so source truth and runnable artifact truth cannot drift silently.

## Changes
- Add a durable decision for upstream runtime artifact intake.
- Update `AGENTS.md` upstream workflow with artifact-gate requirements.
- Update the upstream workspace policy to reference artifact intake for runtime-consuming source edits.
- Update the test-selection playbook so `Risk=RuntimeSidecar` covers new runtime route/event seams and source-vs-artifact validation.
- Update current-state docs with the new workflow truth.

## Validation
- Documentation diff review.
- `git diff --check` passed.
- No product code changed; build/test run not required for this docs-only lock.
