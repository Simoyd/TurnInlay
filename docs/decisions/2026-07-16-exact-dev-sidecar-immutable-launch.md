# Exact Dev Sidecar Immutable Launch

Date: 2026-07-16

## Status

Accepted for the current pre-RC runtime. This decision narrows the custom-sidecar, artifact-intake, current-RID, version-lock, startup-security, and containment decisions.

## Decision

The built-in runtime accepts exactly one repo-selected stamped development sidecar identity for the current repository state. The selected source is local upstream merge commit `991fec4af71712df630d480b7d9cffa0b90fe85f` with version `1.18.13-avalonia.dev`; the compaction lifecycle ledger records its integrated typed-continuity, permission-lifecycle, fresh `linux-x64` forced-build/provenance, Compact/Stop, rejection/Ready, and same-session-successor Runtime acceptance. Component ledgers retain historical evidence for their preceding selected sources. Earlier artifacts are historical only. Release-version-only artifacts, source-launch fallback, ambient executables, arbitrary custom suffixes, and executable-path handoff after verification are unsupported.

Every app-local, override, and managed-WSL artifact must prove the exact source commit, parent gitlink, RID, development version, executable name, executable hash, and required build provenance through a bounded strict-UTF-8 duplicate-safe stamp before process creation. Candidate `--version` execution is not verification authority.

The candidate stamp is not its own trust root. Bun produces byte-distinct executables from identical selected source, so a compile-time executable digest is not a stable authority. Trusted SidecarEnsure staging instead writes a detached per-RID authority receipt at the host app-output root, outside `runtimes/<rid>/native`; Runtime requires its exact selected version, source commit, RID, and executable digest to match the candidate bytes. A candidate-native stamp or authority-shaped file is insufficient. Managed-WSL package staging writes the same detached authority for the packaged executable before Runtime provisions it.

Verification must bind the exact bytes that process creation consumes:

- Linux opens every path component without following links, copies and hashes the executable through pinned descriptors into a sealed executable `memfd`, verifies all required write/grow/shrink/future-write seals, and executes `/proc/self/fd/<fd>`.
- Windows derives a process-compatible local DOS application path from the pinned executable handle, separately opens and retains its complete non-reparse namespace and executable handle, and requires the verification and launch handles to have the same volume and file identity. After suspended `CreateProcessW`, Runtime asks Windows whether the created process image section maps that retained file handle and terminates on any mismatch before Job assignment or resume; interactive launches use the same suspended image check before resume. Unsupported namespace forms, paths at or above `MAX_PATH`, and unavailable image-mapping validation fail closed instead of retrying through another path.
- Managed WSL starts one preflighted `/usr/bin/python3 -I -S` verifier that performs strict stamp verification, component-safe opens, copy/hash/seal, and descriptor execution inside the selected distro while preserving runner liveness and cleanup ownership.
- Runtime package provisioning and SidecarEnsure tracked-source preparation open package/source archives without following links, require a nonempty regular file, copy and hash from that one descriptor into a private destination, and extract only the hash-matched private copy with owner/permission restoration disabled. Validation followed by reopening the original archive pathname is not accepted.

Launch authority is a one-shot `VerifiedSidecarLaunchTicket`. Resolver output is metadata for lease planning and diagnostics, not permission to later execute a mutable pathname. Manual provider-setup launchers use in-process `launch-current` or `launch-managed-wsl` commands and never print a runnable resolved path.

Managed built-in sessions are event-driven through the manager-owned `/global/event` hub. They do not own periodic polling, watchdog repair, per-session `/event` fallback, or automatic resubscription after a terminal boundary failure. Advanced host-owned `ServerEndpoint` topology uses its selected per-session SSE route with same-route reconnect and a fresh authoritative baseline; it does not start active-run polling or fall back to plain `/event`.

## Consequences

- The old selected release identity is historical only and is not accepted by the built-in resolver.
- `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH` is not a supported launch lane; callers may still clear it defensively when scrubbing inherited legacy environment.
- First-RC/current-RID wording refers to the exact stamped development identity, not a release-or-development pair.
- Windows immutable-launch and managed-WSL live proof remain operator-owned platform checkpoints; Linux deterministic proof does not substitute for them.
- Arbitrary sidecar stdout/stderr is not retained in startup exceptions. Bounded omission markers and structural startup/exit facts replace raw or merely redacted child output.
- Detached authority receipts are staging outputs, not public release signatures. Signing and public artifact attestation remain future release work.
- Upstream additive QA commit `86e3fc0b15102e91c9a9006aa0b52871311b15c1` remains local-only until authorized publication closeout. Local selected-artifact proof is valid only in the retained assigned worktree until that closeout and remains bound to the exact source/gitlink/pins rather than inferred from publication alone.
