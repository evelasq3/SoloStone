// Unity-free tests for shop lazy-loading, viewport culling hysteresis, 3D skin bounds filtering,
// tab-scoped helper gates, and frame-time summarization (plugin/NativeShopViewport.cs).
static class NativeShopViewportTests
{
    internal static void Run(Action<bool, string> check)
    {
        // Initial lazy-load deferral
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(0, 1), "single section loads eagerly");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(2, 3), "up to InitialEagerSections load eagerly");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(0, 22), "first hero skin section loads eagerly");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(2, 22), "third hero skin section loads eagerly");
        check(NativeShopViewportMath.ShouldDeferInitialLoad(3, 22), "fourth hero skin section is deferred");
        check(NativeShopViewportMath.ShouldDeferInitialLoad(21, 22), "last hero skin section is deferred");

        // Scroll-aware initial load (preserves visible sections on post-purchase ForceRefresh while scrolled down)
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, 0f) && !NativeShopViewportMath.ShouldDeferInitialLoad(2, 11, 0f), "scroll 0 keeps top 3");
        check(NativeShopViewportMath.ShouldDeferInitialLoad(3, 11, 0f), "scroll 0 defers section 3");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(4, 11, 0.5f) && !NativeShopViewportMath.ShouldDeferInitialLoad(5, 11, 0.5f) && !NativeShopViewportMath.ShouldDeferInitialLoad(6, 11, 0.5f), "scroll 0.5 keeps middle 3");
        check(NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, 0.5f) && NativeShopViewportMath.ShouldDeferInitialLoad(10, 11, 0.5f), "scroll 0.5 defers top and bottom");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(8, 11, 1f) && !NativeShopViewportMath.ShouldDeferInitialLoad(10, 11, 1f), "scroll 1 keeps bottom 3");
        check(NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, 1f), "scroll 1 defers top");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, -2f) && NativeShopViewportMath.ShouldDeferInitialLoad(10, 11, -2f), "negative scroll clamps to 0");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(10, 11, 2f) && NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, 2f), "scroll > 1 clamps to 1");
        check(!NativeShopViewportMath.ShouldDeferInitialLoad(0, 11, float.NaN) && NativeShopViewportMath.ShouldDeferInitialLoad(3, 11, float.NaN), "NaN scroll falls back to 0");

        // Wake/cull ranges and hysteresis gap (a section right on the wake edge must never be culled immediately)
        float viewMin = 0f, viewMax = 10f;
        check(NativeShopViewportMath.InWakeRange(1f, 5f, viewMin, viewMax), "on-screen section is in wake range");
        check(NativeShopViewportMath.InWakeRange(18f, 20f, viewMin, viewMax), "section within 0.9x viewport below is woken");
        check(!NativeShopViewportMath.InWakeRange(19.1f, 22f, viewMin, viewMax), "section past 0.9x viewport stays deferred");
        check(!NativeShopViewportMath.OutsideCullRange(18f, 20f, viewMin, viewMax), "woken section is not culled (hysteresis)");
        check(!NativeShopViewportMath.OutsideCullRange(23.5f, 26f, viewMin, viewMax), "section inside 1.4x cull margin stays loaded");
        check(NativeShopViewportMath.OutsideCullRange(24.1f, 28f, viewMin, viewMax), "section past 1.4x cull margin is culled");
        check(NativeShopViewportMath.OutsideCullRange(-20f, -14.1f, viewMin, viewMax), "section far above viewport is culled");
        check(NativeShopViewportMath.CullMarginFactor > NativeShopViewportMath.WakeMarginFactor + 0.3f, "wake/cull hysteresis gap prevents thrashing");

        // 3D hero skin render range (tighter than section cull range)
        check(NativeShopViewportMath.InSkinRenderRange(2f, 4f, viewMin, viewMax), "visible 3D skin renders");
        check(NativeShopViewportMath.InSkinRenderRange(11.9f, 14f, viewMin, viewMax), "3D skin slightly off-screen still renders");
        check(!NativeShopViewportMath.InSkinRenderRange(12.1f, 15f, viewMin, viewMax), "off-screen 3D skin suspends");
        check(!NativeShopViewportMath.InSkinRenderRange(-5f, -2.1f, viewMin, viewMax), "3D skin above viewport suspends");

        // Closest deferred section picker (scrollbar jumps wake what the user is looking at first)
        var ranges = new List<(float Min, float Max)> { (30f, 35f), (4f, 9f), (15f, 20f), (0f, 3f) };
        check(NativeShopViewportMath.ClosestSectionIndex(ranges, 5f) == 1, "overlapping section wins");
        check(NativeShopViewportMath.ClosestSectionIndex(ranges, 12f) == 2 || NativeShopViewportMath.ClosestSectionIndex(ranges, 12f) == 1, "equidistant picks nearest");
        check(NativeShopViewportMath.ClosestSectionIndex(ranges, 40f) == 0, "jump to bottom picks nearest section");
        check(NativeShopViewportMath.ClosestSectionIndex(new List<(float, float)>(), 5f) == -1, "empty candidates return -1");

        // Tab-scoped helper gates
        check(!NativeShopViewportMath.TabNeedsTileArt("hero_skins", "skins_mage_priest"), "tile art skips hero_skins");
        check(!NativeShopViewportMath.TabNeedsTileArt("cosmetics", "card_backs"), "tile art skips card_backs");
        check(!NativeShopViewportMath.TabNeedsTileArt("standard", "standard_midrange"), "tile art skips deck tabs");
        check(NativeShopViewportMath.TabNeedsTileArt("cosmetics", "board_list"), "tile art runs on board_list");
        check(NativeShopViewportMath.TabNeedsTileArt("cosmetics", "theme_list"), "tile art runs on theme_list");
        check(NativeShopViewportMath.TabNeedsTileArt("cosmetics", "pet_list"), "tile art runs on pet_list");

        check(!NativeShopViewportMath.TabNeedsRecipePrices("hero_skins", "skins_mage_priest"), "recipe prices skip hero_skins");
        check(!NativeShopViewportMath.TabNeedsRecipePrices("cosmetics", "board_list"), "recipe prices skip boards");
        check(!NativeShopViewportMath.TabNeedsRecipePrices("standard", "standard_packs"), "recipe prices skip standard packs");
        check(!NativeShopViewportMath.TabNeedsRecipePrices("wild", "wild_packs"), "recipe prices skip wild packs");
        check(!NativeShopViewportMath.TabNeedsRecipePrices("classic", "classic_packs"), "recipe prices skip classic packs");
        check(NativeShopViewportMath.TabNeedsRecipePrices("standard", "standard_midrange"), "recipe prices run on standard decks");
        check(NativeShopViewportMath.TabNeedsRecipePrices("wild", "wild_control"), "recipe prices run on wild decks");
        check(NativeShopViewportMath.TabNeedsRecipePrices("classic", "classic_decks"), "recipe prices run on classic decks");
        foreach (string subTab in NativeShopTabs.SubTabs)
        {
            string mainTab = subTab.StartsWith("standard_", StringComparison.Ordinal) ? NativeShopTabs.Standard
                : subTab.StartsWith("wild_", StringComparison.Ordinal) ? NativeShopTabs.Wild
                : subTab.StartsWith("classic_", StringComparison.Ordinal) ? NativeShopTabs.Classic
                : subTab.StartsWith("skins_", StringComparison.Ordinal) ? NativeShopTabs.HeroSkins
                : NativeShopTabs.Cosmetics;
            bool expectArt = subTab == "board_list" || subTab == "theme_list" || subTab == "pet_list";
            bool expectPrices = mainTab != NativeShopTabs.Cosmetics && mainTab != NativeShopTabs.HeroSkins
                && subTab != "standard_packs" && subTab != "wild_packs" && subTab != "classic_packs";
            check(NativeShopViewportMath.TabNeedsTileArt(mainTab, subTab) == expectArt, "tile art gate for " + subTab);
            check(NativeShopViewportMath.TabNeedsRecipePrices(mainTab, subTab) == expectPrices, "recipe price gate for " + subTab);
        }

        // Frame-time summarization
        var emptyStats = NativeShopViewportMath.SummarizeFrameTimes(new float[4], 0);
        check(emptyStats.Avg == 0f && emptyStats.Over20 == 0 && emptyStats.Over33 == 0, "empty frame stats are zero");
        var samples = new float[] { 16f, 16f, 16f, 25f, 40f, 100f }; // only first 5 counted
        var stats = NativeShopViewportMath.SummarizeFrameTimes(samples, 5);
        check(Math.Abs(stats.Avg - 22.6f) < 0.01f, "avg ignores unused tail");
        check(stats.P50 == 16f && stats.P95 == 40f && stats.P99 == 40f && stats.Max == 40f, "percentiles and max match sorted active prefix");
        check(stats.Over20 == 2 && stats.Over33 == 1, "hitch counters match thresholds");
        var clamped = NativeShopViewportMath.SummarizeFrameTimes(samples, 99);
        check(clamped.Max == 100f && clamped.P99 == 100f && clamped.Over33 == 2, "count clamps to samples.Length");
    }
}
