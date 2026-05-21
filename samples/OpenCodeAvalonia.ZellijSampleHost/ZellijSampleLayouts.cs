namespace OpenCodeAvalonia.ZellijSampleHost;

internal static class ZellijSampleLayouts
{
    public const string UnsupportedFloatingReason = "Floating layouts are not supported by this sample host yet.";

    public const string LayoutText = """
layout {
  swap_tiled_layout name="test1" {
    tab max_panes=8 {
      pane split_direction="vertical" {
        pane name="Focus" size="50%";
        pane name="Pair" size="25%";
        pane name="Notes" size="25%";
      }
    }
  }

  swap_tiled_layout name="test2" {
    tab min_panes=1 {
      pane split_direction="horizontal" {
        pane name="Lead" size="60%";
        pane { children; }
      }
    }
  }
}

tab_template name="ui" {
   pane size=1 borderless=true {
       plugin location="tab-bar"
   }
   children
   pane size=1 borderless=true {
       plugin location="status-bar"
   }
}

swap_tiled_layout name="vertical3" {
    ui max_panes=5 {
        pane split_direction="vertical" {
            children;
        }
    }
    ui exact_panes=6 {
        pane split_direction="vertical" {
            pane;
            pane;
            pane { pane; pane; }
        }
    }
    ui exact_panes=7 {
        pane split_direction="vertical" {
            pane;
            pane { pane; pane; }
            pane { pane; pane; }
        }
    }
    ui exact_panes=8 {
        pane split_direction="vertical" {
            pane { pane; pane; }
            pane { pane; pane; }
            pane { pane; pane; }
        }
    }
    ui exact_panes=9 {
        pane split_direction="vertical" {
            pane { pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui exact_panes=10 {
        pane split_direction="vertical" {
            pane { pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui exact_panes=11 {
        pane split_direction="vertical" {
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui min_panes=12 {
        pane split_direction="vertical" {
            pane stacked=true { children; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
}

swap_tiled_layout name="vertical4" {
    ui max_panes=6 {
        pane split_direction="vertical" {
            pane;
            pane;
            pane;
            pane;
        }
    }
    ui exact_panes=7 {
        pane split_direction="vertical" {
            pane;
            pane;
            pane;
            pane split_direction="horizontal" { pane; pane; }
        }
    }
    ui exact_panes=8 {
        pane split_direction="vertical" {
            pane;
            pane;
            pane { pane; pane; }
            pane { pane; pane; }
        }
    }
    ui exact_panes=9 {
        pane split_direction="vertical" {
            pane;
            pane { pane; pane; }
            pane { pane; pane; }
            pane { pane; pane; }
        }
    }
    ui exact_panes=10 {
        pane split_direction="vertical" {
            pane { pane; pane; }
            pane { pane; pane; }
            pane { pane; pane; }
            pane { pane; pane; }
        }
    }
    ui exact_panes=11 {
        pane split_direction="vertical" {
            pane { pane; }
            pane { pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui exact_panes=12 {
        pane split_direction="vertical" {
            pane { pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui exact_panes=13 {
        pane split_direction="vertical" {
            pane { pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui exact_panes=14 {
        pane split_direction="vertical" {
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
    ui min_panes=15 {
        pane split_direction="vertical" {
            pane stacked=true { children; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
            pane { pane; pane; pane; }
        }
    }
}

swap_tiled_layout name="vertical" {
    ui max_panes=5 {
        pane split_direction="vertical" {
            pane
            pane { children; }
        }
    }
    ui max_panes=8 {
        pane split_direction="vertical" {
            pane { children; }
            pane { pane; pane; pane; pane; }
        }
    }
    ui max_panes=12 {
        pane split_direction="vertical" {
            pane { children; }
            pane { pane; pane; pane; pane; }
            pane { pane; pane; pane; pane; }
        }
    }
}

swap_tiled_layout name="horizontal" {
    ui max_panes=4 {
        pane
        pane
    }
    ui max_panes=8 {
        pane {
            pane split_direction="vertical" { children; }
            pane split_direction="vertical" { pane; pane; pane; pane; }
        }
    }
    ui max_panes=12 {
        pane {
            pane split_direction="vertical" { children; }
            pane split_direction="vertical" { pane; pane; pane; pane; }
            pane split_direction="vertical" { pane; pane; pane; pane; }
        }
    }
}

swap_tiled_layout name="stacked" {
    ui min_panes=5 {
        pane split_direction="vertical" {
            pane
            pane stacked=true { children; }
        }
    }
}

swap_floating_layout name="staggered" {
    floating_panes
}

swap_floating_layout name="enlarged" {
    floating_panes max_panes=10 {
        pane { x "5%"; y 1; width "90%"; height "90%"; }
        pane { x "5%"; y 2; width "90%"; height "90%"; }
        pane { x "5%"; y 3; width "90%"; height "90%"; }
        pane { x "5%"; y 4; width "90%"; height "90%"; }
        pane { x "5%"; y 5; width "90%"; height "90%"; }
        pane { x "5%"; y 6; width "90%"; height "90%"; }
        pane { x "5%"; y 7; width "90%"; height "90%"; }
        pane { x "5%"; y 8; width "90%"; height "90%"; }
        pane { x "5%"; y 9; width "90%"; height "90%"; }
        pane { x 10; y 10; width "90%"; height "90%"; }
    }
}

swap_floating_layout name="spread" {
    floating_panes max_panes=1 {
        pane {y "50%"; x "50%"; }
    }
    floating_panes max_panes=2 {
        pane { x "1%"; y "25%"; width "45%"; }
        pane { x "50%"; y "25%"; width "45%"; }
    }
    floating_panes max_panes=3 {
        pane { y "55%"; width "45%"; height "45%"; }
        pane { x "1%"; y "1%"; width "45%"; }
        pane { x "50%"; y "1%"; width "45%"; }
    }
    floating_panes max_panes=4 {
        pane { x "1%"; y "55%"; width "45%"; height "45%"; }
        pane { x "50%"; y "55%"; width "45%"; height "45%"; }
        pane { x "1%"; y "1%"; width "45%"; height "45%"; }
        pane { x "50%"; y "1%"; width "45%"; height "45%"; }
    }
}
""";

    public static IReadOnlyList<ZellijLayoutCatalogEntry> CreateCatalog(ZellijLayoutDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return document.SwapLayouts
            .Select(layout => new ZellijLayoutCatalogEntry(layout.Name, true, null))
            .Concat(document.FloatingLayouts.Select(name => new ZellijLayoutCatalogEntry(name, false, UnsupportedFloatingReason)))
            .ToArray();
    }
}

internal sealed record ZellijLayoutCatalogEntry(string Name, bool IsTiled, string? DisabledReason);

internal sealed record ZellijLayoutOption(string Name, bool IsSelectable, string? DisabledReason)
{
    public override string ToString() => Name;
}
