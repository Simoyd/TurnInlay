# Sidecar Startup And Connection Security

Date: 2026-05-04

## Status

Accepted.

The user-approved [opt-in native API attachment boundary](2026-11-02-opt-in-native-api-attachment.md) narrowly supersedes this document's blanket prohibition on intentionally sharing connection details with trusted local clients. Its protected connection grant is distinct from ordinary control APIs, snapshots, provenance and diagnostics, which remain secret-free. All other requirements below remain applicable.

## Context

Native protocol mapping follows [the clean-break decision](2026-11-01-native-v2-clean-break.md). Loopback-only startup, generated private credentials, header-only authentication and no unauthenticated fallback remain required.

The built-in runtime path starts the repo-selected custom OpenCode sidecar for normal black-box control use. After shared app/process sidecar leasing and cross-workspace manager-owned event fanout landed, first-RC startup needed an explicit local transport security posture before DebugHost/SampleHost smoke and Windows/current-RID validation could make release-readiness claims.

Native OpenCode accepts an owned `OPENCODE_PASSWORD` with fixed Basic username `opencode`. OpenCodeAvalonia uses this selected-sidecar seam without becoming a credential store or general auth framework. The earlier variable spellings are historical, not launch inputs to restore.

## Decision

Built-in launched sidecars are loopback-only for first RC. The only supported built-in hostnames are `127.0.0.1`, `localhost`, and `::1`; wildcard, DNS, empty, and non-loopback hostnames fail closed before launch.

Built-in launched sidecars get a per-launched-process generated password through owned `OPENCODE_PASSWORD`, with fixed username `opencode`. Runtime sends the matching `Authorization: Basic ...` header on native HTTP requests and manager-owned `/api/event`. Query tokens and cookies are not accepted authentication alternatives.

The generated-credential guardrail applies to OpenCodeAvalonia-owned public contracts/APIs, lease identity, resolver/provenance metadata, startup/transport exception text, explicit diagnostics/logs and snapshot metadata. Controlled subprocess/tool/LSP environments scrub sidecar-only variables while retaining ordinary user/provider environment. In-process upstream/plugin code can still observe its own process environment; this is not a sandbox or general process-environment secrecy guarantee.

Advanced `ServerEndpoint` remains a host-owned external-server trust boundary. OpenCodeAvalonia validates only URI shape for that path and does not add public auth settings, credential storage, endpoint credential handling, or a generalized auth framework.

## Required Shape

- Built-in hostname validation accepts only `127.0.0.1`, `localhost`, and `::1`.
- Built-in launch ports must be between `0` and `65535`; `0` remains the random-port/ephemeral-port request.
- Built-in reported endpoints must be absolute `http` root endpoints with no userinfo, query, or fragment, must report an allowed loopback host, must include an explicit nonzero port, and must match the configured fixed port when `Port > 0`.
- Generated credentials must not be exposed through OpenCodeAvalonia-owned public contracts/APIs, sidecar lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, or OpenCodeAvalonia-owned snapshot metadata.
- Error redaction must remove the generated password, full `Basic <base64>` authorization value, bare base64 authorization parameter/token, and URL-encoded forms of those generated values before exposing transport or startup failure text.
- Sidecar startup handling may parse raw output for the native listening marker, but retains structural facts/omission markers rather than arbitrary stdout/stderr in failure text, as narrowed by the immutable-launch decision.
- Inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution is upstream OpenCode/Desktop-equivalent runtime behavior and is not, by itself, an OpenCodeAvalonia first-RC blocker.
- `x-opencode-directory` remains workspace scoping only. It is not authentication.
- The manager-owned `/api/event` stream is process-level for built-in shared leases; it carries internal auth but does not narrow cross-workspace fanout with one workspace's directory header.
- `401` and `403` fail closed without unauthenticated retry or unsecured fallback. Built-in terminal stream failure does not automatically reconnect; advanced same-route recovery never relaxes authentication.

## Non-Goals

- No OpenCodeAvalonia-owned provider credential storage.
- No public sidecar auth settings.
- No `auth_token` query-param use.
- No dynamic sidecar-version negotiation or auth capability negotiation.
- No broader external-server trust/auth policy for `ServerEndpoint`.
- No public sidecar manager, event hub, process lease, or credential API.
- No stronger guarantee than OpenCode Desktop that upstream-owned sidecar child execution cannot observe inherited process environment.

## Validation Before Claiming Implemented

Before release notes claim this boundary, validation must prove:

- built-in launch rejects non-loopback hostnames and invalid ports;
- built-in leasing rejects unsafe or mismatched reported endpoints;
- generated credentials are absent from OpenCodeAvalonia-owned public contract/API surfaces, lease identity, resolver/provenance metadata, snapshot metadata, explicit runtime diagnostics/logs, and startup/transport exception text;
- sidecar startup failures omit arbitrary stdout/stderr and native event transport diagnostics remove generated secrets before exposure;
- built-in HTTP requests send both internal Basic auth and workspace-scoping headers;
- manager-owned `/api/event` sends internal Basic auth;
- unauthorized responses fail closed without unauthenticated retry, including advanced same-route recovery;
- live current-RID custom-sidecar validation passes through the same built-in launch path.

## Consequences

Normal built-in `ServerEndpoint == null` startup is a local loopback, generated-auth, selected-custom-sidecar path. Hosts that choose `ServerEndpoint` are explicitly crossing into their own external-server trust boundary and must own any network exposure, endpoint protection, and credentials outside OpenCodeAvalonia's public contract. Upstream-owned sidecar shell/tool/plugin inherited-environment visibility remains Desktop-equivalent runtime behavior, not a separate OpenCodeAvalonia RC-blocking guarantee.
