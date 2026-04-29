# Transcript Rail Debug Hover Plan

## Scope
- Remove visible transcript role/timestamp header rows from rendered message groups.
- Remove the visible `Debug N` footer button.
- Preserve real diagnostic payloads and add the message timestamp as debug metadata for timestamped messages.
- Open the diagnostics popup from instant hover/focus on the existing colored side rail.

## Assumptions And Unknowns
- The existing role-colored rails remain the visual role indicator; no replacement role label is needed.
- Timestamp metadata belongs in the same diagnostics popup and respects the existing diagnostics feature toggle.
- Synthetic transcript grouping rows without a timestamp do not need an invented timestamp diagnostic.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Header row removed | Complete | `OpenCodeControl.axaml`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` |
| Debug footer button removed | Complete | `OpenCodeControl.axaml`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` |
| Rail opens diagnostics popup | Complete | `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`; focused rail-hover tests |
| Timestamp included in debug data | Complete | `OpenCodeControlViewModel.cs`; focused diagnostics projection tests |
| Durable docs updated | Complete | `docs/reference/control-contract.md` |
| Validation run | Complete | Focused controls tests and fast suite passed; one runtime test failed once during fast-suite run and passed on exact rerun before a clean fast-suite rerun |
| Task branch committed | Complete | `db2b9611143b`; follow-up ledger-only correction committed separately |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
