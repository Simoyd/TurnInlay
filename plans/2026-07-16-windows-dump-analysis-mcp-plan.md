# Windows Dump Analysis MCP Plan

Date: 2026-07-16

Status: High-level resumable plan; intentionally not investigated or implementation-ready

## Purpose

Give WSL-hosted OpenCode agents a Windows-native, agent-only MCP for investigating managed state in Windows `.dmp` files without launching Windows commands from WSL or relaying debugger commands through the operator.

The MCP should run on Windows over Streamable HTTP, be registered once in OpenCode's global WSL configuration, and be available across repositories subject to agent permissions.

## Agreed Direction

- The Windows process owns `dotnet-dump` execution and dump access.
- The service exposes MCP tools rather than a separate public REST contract or instructions that teach agents to use `curl`.
- Connectivity is local-machine-only between WSL and Windows, with authentication and firewall restrictions even though no external access is intended.
- The MCP supports multiple named sessions so independent agents can investigate different dumps concurrently.
- Two sessions may open the same immutable dump through separate analyzer processes and retain independent debugger state.
- Each active session becomes cached after 15 minutes of inactivity: its analyzer exits, but its last successfully opened dump reference remains.
- Running commands or refreshing an active session resets its idle timer.
- Reopening a cached session restores the dump, not debugger selections or prior console state.
- Explicitly closing a session terminates it and forgets its cached dump reference.

## Proposed Tool Surface

- `open_dump(session_id, dump_id)`: create or replace a named session and wait until the analyzer is ready.
- `run_commands(session_id, commands[])`: require an active session, execute commands sequentially, and return output per command.
- `refresh_session(session_id)`: return `preserved` when still active or reopen the cached dump and return `reopened` when debugger state was lost.
- `list_sessions()`: enumerate active and cached sessions with enough state to distinguish live analyzers from reopenable entries.
- `close_session(session_id)`: terminate and forget one active or cached session.
- `close_all_sessions()`: terminate and forget every active and cached session.

Commands should stop on reliably structured failures such as process exit, broken I/O, or timeout. The implementation must not infer semantic SOS command failure through a brittle catalogue of stdout phrases. A later capability investigation must determine whether the selected debugger integration exposes a trustworthy command-level result.

## Required Boundaries

- No arbitrary Windows shell or PowerShell execution.
- No arbitrary filesystem access; dumps come from one configured private inbox and are selected by identifier.
- No external network exposure; authenticate and firewall the WSL-to-Windows endpoint.
- Serialize command batches within each session and bound session count, command duration, output size, and analyzer resource use.
- Preserve raw per-command output and distinguish console completion from proven semantic success.
- Reject refresh when the cached dump was deleted, moved, or changed.
- Treat dumps as sensitive because they may contain credentials, prompts, source, or other process memory.

## Deferred Investigation

Before implementation, verify and decide:

1. Windows `dotnet-dump` hosting, prompt framing, and whether command execution exposes structured status.
2. Exact replacement, concurrency, cancellation, timeout, restart, and resource-limit behavior.
3. Safe dump identity plus matching runtime/DAC, architecture, binaries, and PDB requirements.
4. Windows startup, WSL-only connectivity, authentication, and global OpenCode registration.
5. Repository/tool ownership and packaging; this must not enter product code under `src/` without separate justification.
6. Deterministic lifecycle/security tests, real-dump proof, and the managed-versus-native debugger boundary.

## Non-Goals

- Implementing or selecting dependencies in this planning pass.
- Deep source, protocol, debugger, networking, or packaging investigation now.
- Automatically collecting dumps from live applications in the first slice.
- Restoring debugger history after idle reopen, providing generic remote administration, or replacing traces/native debugging.

## Rough Sequence

1. Run a narrow Windows capability spike.
2. Convert the results into an exact MCP, lifecycle, and security contract.
3. Implement and deterministically test the server in the approved tooling boundary.
4. Register it globally, prove it with concurrent sessions and a real dump, and document operation.

## Preliminary Completion Framing

The work is complete when authorized OpenCode agents in WSL can discover the MCP globally, independently inspect Windows managed dumps through bounded named sessions, distinguish preserved from reopened debugger state, and close or forget every live or cached session without exposing a general Windows execution boundary.

## Flat Done Ledger

- [x] Record the agreed high-level MCP and session model.
- [ ] Complete the Windows analyzer-hosting capability investigation.
- [ ] Replace deferred areas with an evidence-backed implementation contract.
- [ ] Decide tooling ownership, packaging, startup, authentication, and global configuration routes.
- [ ] Implement and deterministically validate the MCP.
- [ ] Complete bounded real-dump and concurrent-agent proof.
- [ ] Update durable tooling and operational documentation.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it now | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows analyzer capability | Reliable process hosting and command results | Windows-side spike using the selected `dotnet-dump` and a representative dump | User explicitly deferred the full investigation | None | User requested a later separate investigation | Open | Run the capability spike before implementation design |
| Global OpenCode registration | Cross-repository MCP availability | Approved global WSL configuration change and OpenCode restart | This task is limited to a repository plan | None | Direction agreed; mutation not requested | Open | Define and apply registration during implementation |
| Sensitive real-dump proof | End-to-end evidence against the intended artifact | Operator-provided private dump and matching build/runtime assets | Dump capture and sensitive artifact handling are operator-owned | None | Manual capture was identified as acceptable | Open | Establish the private inbox and proof procedure during investigation |

Manual blocker/bypass ledger: 3 open implementation inputs; no bypass or fallback is accepted.

## Current Validation Status

- Plan wording and routing validation: passed (`git diff --cached --check`, conflict-marker scan, and staged diff review).
- Product validation: not applicable; this plan changes no product, build, runtime, or contract behavior.
- Windows/MCP capability validation: not run; explicitly deferred to the later investigation.
