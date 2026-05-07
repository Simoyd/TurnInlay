# Sample Host Zellij Swap Layout Subset

Date: 2026-04-23

## Status
Accepted for sample/reference planning.

Supersession note, 2026-05-01: this decision was treated as historical optional sample-layout planning only during cleanup work. It was not current cleanup scope, not current `SampleHost` scope, and not permission to design a new host layout unless a later current plan explicitly promoted sample-layout work.

Promotion note, 2026-05-02: `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md` promoted Zellij-style layout parity as the richer sample-host direction while preserving a separate one-control debug host role. This record remains the initial subset definition; it does not mean the physical project split or Zellij host implementation has already landed.

RC prioritization note, 2026-05-03: `plans/2026-05-03-rc-prioritization-plan.md` promotes the richer Zellij-parity sample host into pre-RC sample/starter scope. This record still governs only the layout subset; it does not authorize sample orchestration, product-control shell ownership, startup command execution, embedded editors/browsers/viewers/terminals, or PTY behavior.

Sample tabs note, 2026-05-03: ordinary host-owned sample tabs are separate sample-shell UI and not Zellij `tab` semantics. Inner Zellij `tab` nodes remain only count-constrained layout variants for `swap_tiled_layout` selection.

## Context
The reference integration sample needs a way to rearrange host-owned panels as operators add and remove agents or other auxiliary surfaces. The goal is not to import Zellij startup layouts, launch commands, create tabs, or make the sample host into a canonical ADE shell. The useful part of Zellij for this sample is its dynamic tiled swap-layout concept: selectable layout modes that reshape the currently open panels as panel count changes.

## Decision
The sample host may implement a tolerant, tabless, startup-free subset of Zellij's tiled swap-layout language for arranging existing Avalonia panels.

The supported concept is:

```text
Current open sample-host panels + selected swap layout mode + current panel count -> panel geometry
```

The sample host should treat `swap_tiled_layout` blocks as selectable layout modes, similar to Zellij's `Alt+[` and `Alt+]` layout cycling. Inner `tab` nodes inside a `swap_tiled_layout` are count-constrained layout variants only; they do not create application tabs.

The sample host should not use root Zellij startup layout semantics for this feature. Root startup `pane` and `tab` declarations, commands, plugins, editors, CWDs, and embedded config are outside this decision and should be ignored or reported as unsupported diagnostics rather than executed.

## Supported Shape
The preferred transferable file shape is either a Zellij-style file containing `swap_tiled_layout` nodes directly:

```kdl
swap_tiled_layout name="vertical" {
  tab max_panes=5 {
    pane split_direction="vertical" {
      pane
      pane { children; }
    }
  }
}
```

Or the same blocks under a `layout` wrapper:

```kdl
layout {
  swap_tiled_layout name="vertical" {
    tab max_panes=5 {
      pane split_direction="vertical" {
        pane
        pane { children; }
      }
    }
  }
}
```

The initial sample-host subset should focus on:

- `swap_tiled_layout name="..."` as a selectable layout mode
- inner `tab max_panes=N`, `tab min_panes=N`, and `tab exact_panes=N` as variant constraints
- nested tiled `pane` nodes
- `split_direction="vertical"` and `split_direction="horizontal"` using Zellij's orientation meaning
- `size="N%"` for proportional space hints
- `children` as the dynamic insertion point for remaining panels
- `pane name="..."` as optional display-title metadata that behaves like Zellij's pane title override, not as internal panel identity
- `borderless`, `stacked`, and `expanded` as optional follow-up layout metadata if the sample host needs them

For orientation compatibility, preserve Zellij's meaning: `split_direction="vertical"` arranges child panes side-by-side in columns, while `split_direction="horizontal"` arranges child panes in stacked rows.

Percent-sizing clarification, 2026-05-07: in this sample-local subset, `size="N%"` is interpreted as a sibling-local percentage hint for the immediate split. Explicit percent siblings claim their stated share, unsized siblings divide the remaining share when the explicit total is below 100, all-unsized siblings stay equal, all-explicit siblings keep their explicit weights, and over-constrained mixed sizing keeps unsized panes visible with deterministic `1*` fallback sizing.

## Deliberate Non-Scope
The sample host should not implement these as part of this decision:

- Zellij startup pane creation
- application tabs or multi-tab session semantics
- commands, args, CWD, editor panes, plugin panes, plugin aliases, or embedded configuration
- `swap_floating_layout` or floating panes in the first pass
- template expansion unless a later implementation plan proves it is needed for the intended transferable files
- exact Zellij terminal-cell rendering, PTY behavior, or runtime lifecycle

## Runtime Selection Semantics
The sample host owns the ordered set of currently open panels. The layout file owns only selectable geometry modes.

When panels are opened, closed, or the user cycles layouts:

1. Start from the currently selected `swap_tiled_layout` mode.
2. Count the currently open host panels.
3. Select the best matching inner `tab` variant in that mode.
4. If the selected mode has no usable variant for the count, automatically move to the next available `swap_tiled_layout` that does support the count, matching the Zellij behavior where opening or closing panes can switch away from the current swap layout when its constraints no longer fit.
5. Assign existing host panels to produced pane slots deterministically.
6. Relayout without creating or destroying the host panels themselves.

For variant matching inside one mode, prefer `exact_panes`, then the smallest matching `max_panes`, then the largest matching `min_panes`. A variant should be considered usable only when it can place the current panel count through explicit leaf panes and/or a `children` placeholder; otherwise the host should continue searching for another matching swap layout instead of relying on Zellij's unspecified too-many-pane behavior.

## Panel Identity And Names
Panel identity is host-owned runtime state and must not be defined by the layout file. The host should maintain internal panel IDs and active-panel ordering outside the KDL.

`pane name="..."` remains supported because it is valid Zellij syntax and useful metadata. In the sample host it should be treated as a title/slot label override or host-assignment hint only. It must not become the authoritative internal panel ID.

## Tolerant Loading
The parser/interpreter should be tolerant enough that transferable files do not break because they contain unsupported Zellij features. Unsupported nodes or attributes should be ignored with diagnostics where practical. Malformed supported nodes should invalidate the smallest containing layout block possible rather than the entire file when recovery is safe.

The sample host should be able to report a concise load summary such as:

```text
Loaded 3 tiled swap layouts. Ignored root startup panes, plugin panes, commands, and floating layouts.
```

## Boundary
This is sample-host behavior only. It does not change the reusable `OpenCodeControl` contract and must not imply that the product control owns host shell layout, docking, tabs, or ADE workflow doctrine.
