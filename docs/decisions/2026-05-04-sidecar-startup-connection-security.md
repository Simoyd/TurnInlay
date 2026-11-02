# Sidecar Startup And Connection Security

Date: 2026-05-04

## Status

Accepted.

## Context

Protocol supersession: [native V2](2026-11-01-native-v2-clean-break.md) replaces V1 endpoint and credential-variable spellings below where upstream changed them. Loopback-only startup, generated private credentials, header-only authentication and no unauthenticated fallback remain required.

The built-in runtime path starts the repo-selected custom OpenCode sidecar for normal black-box control use. After shared app/process sidecar leasing and cross-workspace manager-owned event fanout landed, first-RC startup needed an explicit local transport security posture before DebugHost/SampleHost smoke and Windows/current-RID validation could make release-readiness claims.

OpenCode already supports server Basic auth through `OPENCODE_SERVER_USERNAME` and `OPENCODE_SERVER_PASSWORD`, and OpenCode Desktop passes generated sidecar credentials through those environment variables. OpenCodeAvalonia should use that selected-sidecar seam for built-in launches without becoming a credential store, general auth framework, or stronger process-environment secrecy boundary than Desktop.

## Decision

Built-in launched sidecars are loopback-only for first RC. The only supported built-in hostnames are `127.0.0.1`, `localhost`, and `::1`; wildcard, DNS, empty, and non-loopback hostnames fail closed before launch.

Built-in launched sidecars get per-launched-process generated internal Basic auth credentials. The runtime sets `OPENCODE_SERVER_USERNAME` and `OPENCODE_SERVER_PASSWORD` on the child process and sends the matching `Authorization: Basic ...` header on built-in HTTP requests and the manager-owned `/global/event` stream.

That environment-variable handoff is an OpenCode/Desktop-equivalent server auth mechanism, not an OpenCodeAvalonia guarantee that upstream-owned sidecar shell, tool, or plugin child execution cannot observe inherited process environment. The generated-credential guardrail applies to OpenCodeAvalonia-owned surfaces: public contracts/APIs, lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs authored by OpenCodeAvalonia, and OpenCodeAvalonia-owned snapshot metadata.

Advanced `ServerEndpoint` remains a host-owned external-server trust boundary. OpenCodeAvalonia validates only URI shape for that path and does not add public auth settings, credential storage, endpoint credential handling, or a generalized auth framework.

## Required Shape

- Built-in hostname validation accepts only `127.0.0.1`, `localhost`, and `::1`.
- Built-in launch ports must be between `0` and `65535`; `0` remains the random-port/ephemeral-port request.
- Built-in reported endpoints must be absolute `http` root endpoints with no userinfo, query, or fragment, must report an allowed loopback host, must include an explicit nonzero port, and must match the configured fixed port when `Port > 0`.
- Generated credentials must not be exposed through OpenCodeAvalonia-owned public contracts/APIs, sidecar lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, or OpenCodeAvalonia-owned snapshot metadata.
- Error redaction must remove the generated password, full `Basic <base64>` authorization value, bare base64 authorization parameter/token, and URL-encoded forms of those generated values before exposing transport or startup failure text.
- Sidecar startup handling may parse raw child stdout/stderr for the listening marker, but any child output retained for exception text must be redacted before it is appended to the failure buffer.
- Inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution is upstream OpenCode/Desktop-equivalent runtime behavior and is not, by itself, an OpenCodeAvalonia first-RC blocker.
- `x-opencode-directory` remains workspace scoping only. It is not authentication.
- The manager-owned `/global/event` stream is process-level for built-in shared leases; it carries internal auth but does not narrow cross-workspace fanout with one workspace's directory header.
- `401` and `403` responses fail closed. The runtime must not retry unauthenticated, including after an established manager-owned `/global/event` stream reconnects, or fall back to an unsecured transport.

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
- sidecar stdout/stderr startup failures and `/global/event` non-success reason phrases retained by OpenCodeAvalonia are redacted before exposure;
- built-in HTTP requests send both internal Basic auth and workspace-scoping headers;
- manager-owned `/global/event` sends internal Basic auth;
- unauthorized responses fail closed without unauthenticated retry, including post-startup manager-owned `/global/event` reconnect attempts;
- live current-RID custom-sidecar validation passes through the same built-in launch path.

## Consequences

Normal built-in `ServerEndpoint == null` startup is a local loopback, generated-auth, selected-custom-sidecar path. Hosts that choose `ServerEndpoint` are explicitly crossing into their own external-server trust boundary and must own any network exposure, endpoint protection, and credentials outside OpenCodeAvalonia's public contract. Upstream-owned sidecar shell/tool/plugin inherited-environment visibility remains Desktop-equivalent runtime behavior, not a separate OpenCodeAvalonia RC-blocking guarantee.
