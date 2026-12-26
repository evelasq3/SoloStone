using System;
using System.Collections;
using System.Collections.Generic;
#if !NATIVE_SHOP_POLICY_TEST
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.UI;
using UnityEngine;
#endif

// Pure viewport math for Shop lazy-loading, off-screen section culling, 3D hero skin suspension,
// and tab-scoped helper filtering. Compiled directly into tests/shop without Unity runtime types.
internal static class NativeShopViewportMath
{
    internal const int InitialEagerSections = 3;
    internal const float WakeMarginFactor = 0.9f;
    internal const float CullMarginFactor = 1.4f;
    internal const float SkinRenderMarginFactor = 0.2f;

    internal static bool ShouldDeferInitialLoad(int sectionIndex, int totalSections, float scroll = 0f)
    {
        if (totalSections <= InitialEagerSections) return false;
        float clamped = float.IsNaN(scroll) ? 0f : Math.Max(0f, Math.Min(1f, scroll));
        int center = (int)Math.Round(clamped * (totalSections - 1));
        int start = Math.Max(0, Math.Min(totalSections - InitialEagerSections, center - InitialEagerSections / 2));
        return sectionIndex < start || sectionIndex >= start + InitialEagerSections;
    }

    internal static bool OverlapsRange(float min, float max, float rangeMin, float rangeMax) =>
        max >= rangeMin && min <= rangeMax;

    internal static bool InWakeRange(float secMin, float secMax, float viewMin, float viewMax)
    {
        float margin = Math.Max(0f, viewMax - viewMin) * WakeMarginFactor;
        return OverlapsRange(secMin, secMax, viewMin - margin, viewMax + margin);
    }

    internal static bool OutsideCullRange(float secMin, float secMax, float viewMin, float viewMax)
    {
        float margin = Math.Max(0f, viewMax - viewMin) * CullMarginFactor;
        return !OverlapsRange(secMin, secMax, viewMin - margin, viewMax + margin);
    }

    internal static bool InSkinRenderRange(float skinMin, float skinMax, float viewMin, float viewMax)
    {
        float margin = Math.Max(0f, viewMax - viewMin) * SkinRenderMarginFactor;
        return OverlapsRange(skinMin, skinMax, viewMin - margin, viewMax + margin);
    }

    internal static int ClosestSectionIndex(IList<(float Min, float Max)> candidates, float viewCenter)
    {
        int bestIndex = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            float dist = viewCenter < c.Min ? c.Min - viewCenter : viewCenter > c.Max ? viewCenter - c.Max : 0f;
            if (dist < bestDistance)
            {
                bestDistance = dist;
                bestIndex = i;
            }
        }
        return bestIndex;
    }

    internal static bool TabNeedsTileArt(string mainTabId, string subTabId) =>
        subTabId == "board_list" || subTabId == "theme_list" || subTabId == "pet_list";

    internal static bool TabNeedsRecipePrices(string mainTabId, string subTabId) =>
        mainTabId != NativeShopTabs.Cosmetics && mainTabId != NativeShopTabs.HeroSkins
        && subTabId != "standard_packs" && subTabId != "wild_packs" && subTabId != "classic_packs";

    // Compute p50/p95/p99/max/avg and hitch counts from a ring buffer of frame durations (ms).
    internal static (float Avg, float P50, float P95, float P99, float Max, int Over20, int Over33) SummarizeFrameTimes(float[] samples, int count)
    {
        if (samples == null || count <= 0) return (0f, 0f, 0f, 0f, 0f, 0, 0);
        count = Math.Min(count, samples.Length);
        var copy = new float[count];
        float sum = 0f;
        int over20 = 0, over33 = 0;
        for (int i = 0; i < count; i++)
        {
            float ms = samples[i];
            copy[i] = ms;
            sum += ms;
            if (ms > 20f) over20++;
            if (ms > 33.333f) over33++;
        }
        Array.Sort(copy);
        float At(float q) => copy[Math.Min(count - 1, Math.Max(0, (int)Math.Ceiling(q * count) - 1))];
        return (sum / count, At(0.50f), At(0.95f), At(0.99f), copy[count - 1], over20, over33);
    }
}

#if !NATIVE_SHOP_POLICY_TEST
// Viewport manager for the local Shop:
// 1. Suspends off-screen 3D LegendarySkin portraits in ShopBrowser via LegendarySkinDynamicResController.GetSize.
// 2. Defers slot loading for sections past InitialEagerSections until scrolled near (exact heights kept from RefreshData).
// 3. Culls far-off-screen loaded sections by toggling their slot WidgetInstances (ShopSection stays active so scroll height never shifts).
// 4. Exposes zero-scan CollectVisibleSlots and GetTabController helpers for NativeShopTabIcons/TileArt/TilePrices.
internal static class NativeShopViewport
{
    private static ManualLogSource log;
    private static bool initialized, inert, lazyLoadEnabled;

    private static readonly FieldInfo ShopBrowserField = AccessTools.Field(typeof(Shop), "m_browser");
    private static readonly FieldInfo ShopScrollerField = AccessTools.Field(typeof(Shop), "m_browserScroller");
    private static readonly FieldInfo ShopTabControllerField = AccessTools.Field(typeof(Shop), "m_shopTabController");
    private static readonly FieldInfo ShopMoveToProductField = AccessTools.Field(typeof(Shop), "m_moveToProductCoroutine");
    private static readonly FieldInfo BrowserSectionsField = AccessTools.Field(typeof(ShopBrowser), "m_sections");
    private static readonly FieldInfo BrowserLoadingField = AccessTools.Field(typeof(ShopBrowser), "m_loadingCoroutine");
    private static readonly FieldInfo BrowserPopupRootField = AccessTools.Field(typeof(ShopBrowser), "m_popupRoot");
    private static readonly FieldInfo SectionInstancesField = AccessTools.Field(typeof(ShopSection), "m_instances");
    private static readonly FieldInfo SectionSlotsField = AccessTools.Field(typeof(ShopSection), "m_slots");
    private static readonly FieldInfo SectionScrollableField = AccessTools.Field(typeof(ShopSection), "m_scrollableItem");
    private static readonly FieldInfo ScrollerBoundsField = AccessTools.Field(typeof(UIBScrollable), "m_ScrollBounds");
    private static readonly FieldInfo ScrollerPlaneField = AccessTools.Field(typeof(UIBScrollable), "m_ScrollPlane");
    private static readonly MethodInfo SectionEnablePopupMethod = ResolveEnablePopupMethod();

    private static MethodInfo ResolveEnablePopupMethod()
    {
        foreach (var iface in typeof(ShopSection).GetInterfaces())
        {
            if (iface.Name != "IPopupRendering") continue;
            foreach (var method in iface.GetMethods())
                if (method.Name == "EnablePopupRendering" && method.GetParameters().Length == 1) return method;
        }
        return null;
    }

    private static Shop cachedShop;
    private static ShopBrowser cachedBrowser;
    private static Transform cachedBrowserTransform;
    private static UIBScrollable cachedScroller;
    private static BoxCollider cachedScrollBounds;
    private static ShopTabController cachedTabController;

    private static bool hasViewport;
    private static int scrollAxis;
    private static float viewMin, viewMax;

    private static bool inInitialLoad, wakingLazy;
    private static int initialLoadCount, initialSectionIndex;
    private static float initialLoadScroll;
    private static long pendingMoveToPmtId;
    private static ShopSection loadingLazySection;
    private static readonly HashSet<ShopSection> deferredSections = new HashSet<ShopSection>();
    private static readonly HashSet<ShopSection> culledSections = new HashSet<ShopSection>();
    private static readonly HashSet<ShopSection> pendingPopupSections = new HashSet<ShopSection>();
    private static readonly List<ShopSection> readyPopupBuffer = new List<ShopSection>();
    private static readonly Dictionary<int, bool> skinInBrowser = new Dictionary<int, bool>();
    private static readonly List<ShopSection> candidateSections = new List<ShopSection>();
    private static readonly List<(float Min, float Max)> candidateRanges = new List<(float, float)>();
    private static readonly object[] popupArgs = new object[1];

#if !SOLOSTONE_RELEASE
    private const int FrameRingSize = 120;
    private static readonly float[] frameRing = new float[FrameRingSize];
    private static int frameRingHead, frameRingCount;
    private static string lastTabKey;
#endif

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        if (initialized || !NativeUIProbe.IsolatedLaunch) return;
        initialized = true;
        try
        {
            var getSize = AccessTools.Method(typeof(LegendarySkinDynamicResController), "GetSize",
                new[] { typeof(IEnumerable<Camera>), typeof(float).MakeByRefType() });
            if (getSize != null)
                harmony.Patch(getSize, postfix: new HarmonyMethod(typeof(NativeShopViewport), nameof(CullOffscreenLegendarySkin)));
            else
                log?.LogWarning("[NativeShop] viewport: LegendarySkinDynamicResController.GetSize not found");

            var refreshContent = AccessTools.Method(typeof(ShopSection), "RefreshContent", Type.EmptyTypes);
            bool lazyBindingsReady = ShopBrowserField != null && ShopScrollerField != null
                && BrowserSectionsField != null && BrowserLoadingField != null && BrowserPopupRootField != null
                && SectionInstancesField != null && SectionSlotsField != null && SectionScrollableField != null
                && ScrollerBoundsField != null && SectionEnablePopupMethod != null;
            if (refreshContent != null && lazyBindingsReady)
            {
                harmony.Patch(refreshContent, prefix: new HarmonyMethod(typeof(NativeShopViewport), nameof(DeferOffscreenSectionLoad)));
                lazyLoadEnabled = true;
            }
            else if (refreshContent == null)
                log?.LogWarning("[NativeShop] viewport: ShopSection.RefreshContent not found");
            else
                log?.LogWarning("[NativeShop] viewport: lazy section load disabled (missing binding)");

            var moveToProduct = AccessTools.Method(typeof(Shop), "MoveToProduct", new[] { typeof(ProductDataModel) });
            if (moveToProduct != null)
                harmony.Patch(moveToProduct, prefix: new HarmonyMethod(typeof(NativeShopViewport), nameof(WakeSectionForProduct)));
        }
        catch (Exception error)
        {
            inert = true;
            log?.LogWarning("[NativeShop] viewport disabled: " + (error.InnerException ?? error).Message);
        }
    }

    private static bool SectionContainsProduct(ShopSection section, long pmtId)
    {
        if (section == null || pmtId == 0) return false;
        var buttons = section.ProductSectionData?.BrowserButtons;
        if (buttons == null) return false;
        for (int j = 0; j < buttons.Count; j++)
            if (buttons[j]?.DisplayProduct?.PmtId == pmtId) return true;
        return false;
    }

    internal static void OnBrowserSetup(ShopBrowser browser, int targetCount)
    {
        if (inert || browser == null) return;
        deferredSections.Clear();
        culledSections.Clear();
        pendingPopupSections.Clear();
        skinInBrowser.Clear();
        loadingLazySection = null;
        if (cachedScroller == null) EnsureShopRefs(Shop.Get());
        initialLoadScroll = cachedScroller != null ? cachedScroller.GetScroll() : 0f;
        initialLoadCount = targetCount;
        initialSectionIndex = 0;
        inInitialLoad = lazyLoadEnabled && targetCount > NativeShopViewportMath.InitialEagerSections;
    }

    private static bool DeferOffscreenSectionLoad(ShopSection __instance)
    {
        if (inert || !NativeShop.Active || !inInitialLoad || wakingLazy || __instance == null || !__instance.IsElementEnabled)
            return true;
        try
        {
            var shop = Shop.Get();
            if (shop == null || !shop.IsOpen()) return true;
            int idx = initialSectionIndex++;
            if (pendingMoveToPmtId != 0 && SectionContainsProduct(__instance, pendingMoveToPmtId)) return true;
            if (!NativeShopViewportMath.ShouldDeferInitialLoad(idx, initialLoadCount, initialLoadScroll)) return true;

            HideSectionSlots(__instance, true);
            deferredSections.Add(__instance);
            return false;
        }
        catch (Exception error)
        {
            log?.LogWarning("[NativeShop] viewport defer error: " + (error.InnerException ?? error).Message);
            return true;
        }
    }

    private static void WakeSectionForProduct(ProductDataModel __0)
    {
        if (inert || !NativeShop.Active || __0 == null) return;
        try
        {
            pendingMoveToPmtId = __0.PmtId;
            if (cachedBrowser == null) EnsureShopRefs(Shop.Get());
            if (cachedBrowser == null) return;
            var sections = BrowserSectionsField?.GetValue(cachedBrowser) as List<ShopSection>;
            if (sections == null) return;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                if (section == null || !section.IsElementEnabled) continue;
                if (!SectionContainsProduct(section, __0.PmtId)) continue;
                if (culledSections.Remove(section)) SetSectionInstancesActive(section, true);
                if (deferredSections.Remove(section)) WakeSection(section);
                return;
            }
        }
        catch (Exception error)
        {
            log?.LogWarning("[NativeShop] viewport move-to-product wake error: " + (error.InnerException ?? error).Message);
        }
    }

    internal static ShopTabController GetTabController(Shop shop)
    {
        if (inert || shop == null) return null;
        EnsureShopRefs(shop);
        return cachedTabController;
    }

    internal static void CollectVisibleSlots(Shop shop, List<ShopSlot> output)
    {
        if (output == null || shop == null) return;
        if (inert || SectionSlotsField == null)
        {
            shop.GetComponentsInChildren(false, output);
            return;
        }
        EnsureShopRefs(shop);
        var sections = cachedBrowser == null ? null : BrowserSectionsField?.GetValue(cachedBrowser) as List<ShopSection>;
        if (sections == null)
        {
            shop.GetComponentsInChildren(false, output);
            return;
        }
        for (int i = 0; i < sections.Count; i++)
        {
            var section = sections[i];
            if (section == null || !section.IsElementEnabled || deferredSections.Contains(section) || culledSections.Contains(section))
                continue;
            var slots = SectionSlotsField?.GetValue(section) as List<ShopSlot>;
            if (slots == null) continue;
            for (int j = 0; j < slots.Count; j++)
            {
                var slot = slots[j];
                if (slot != null && slot.isActiveAndEnabled) output.Add(slot);
            }
        }
    }

    private static void EnsureShopRefs(Shop shop)
    {
        if (shop == null) return;
        if (ReferenceEquals(shop, cachedShop) && cachedBrowser != null && cachedScroller != null
            && cachedScrollBounds != null && cachedTabController != null) return;
        if (!ReferenceEquals(shop, cachedShop)) skinInBrowser.Clear();
        cachedShop = shop;
        cachedBrowser = ShopBrowserField?.GetValue(shop) as ShopBrowser;
        cachedBrowserTransform = cachedBrowser == null ? null : cachedBrowser.transform;
        cachedScroller = ShopScrollerField?.GetValue(shop) as UIBScrollable;
        cachedScrollBounds = cachedScroller == null ? null : ScrollerBoundsField?.GetValue(cachedScroller) as BoxCollider;
        cachedTabController = ShopTabControllerField?.GetValue(shop) as ShopTabController;
    }

    internal static void Tick(Shop shop)
    {
        if (inert) return;
        if (shop == null || !shop.IsOpen())
        {
            if (hasViewport || cachedShop != null || deferredSections.Count != 0 || culledSections.Count != 0 || skinInBrowser.Count != 0 || pendingMoveToPmtId != 0)
            {
                hasViewport = false;
                cachedShop = null;
                cachedBrowser = null;
                cachedBrowserTransform = null;
                cachedScroller = null;
                cachedScrollBounds = null;
                cachedTabController = null;
                loadingLazySection = null;
                inInitialLoad = false;
                initialLoadScroll = 0f;
                pendingMoveToPmtId = 0;
                deferredSections.Clear();
                culledSections.Clear();
                pendingPopupSections.Clear();
                skinInBrowser.Clear();
                NativeShopTabIcons.ResetCache();
#if !SOLOSTONE_RELEASE
                lastTabKey = null;
                ResetFrameTimes();
#endif
            }
            return;
        }
        try
        {
            EnsureShopRefs(shop);
            if (cachedBrowser == null || cachedScroller == null || cachedScrollBounds == null)
            {
                hasViewport = false;
                return;
            }
            if (ScrollerPlaneField != null)
            {
                int axis = Convert.ToInt32(ScrollerPlaneField.GetValue(cachedScroller));
                scrollAxis = axis >= 0 && axis <= 2 ? axis : 2;
            }
            else
                scrollAxis = 2; // UIBScrollable.ScrollDirection.Z default
            var bounds = cachedScrollBounds.bounds;
            viewMin = bounds.min[scrollAxis];
            viewMax = bounds.max[scrollAxis];
            hasViewport = viewMax > viewMin;

#if !SOLOSTONE_RELEASE
            string mainTab = "", subTab = "";
            shop.TryGetCurrentTabIds(out mainTab, out subTab);
            string tabKey = mainTab + "/" + subTab;
            if (tabKey != lastTabKey)
            {
                lastTabKey = tabKey;
                ResetFrameTimes();
            }
            SampleFrameTime();
#endif

            if (!hasViewport) return;
            // Wait until ShopBrowser.LoadSectionsCoroutine completes positioning all sections.
            if (BrowserLoadingField != null && BrowserLoadingField.GetValue(cachedBrowser) != null) return;
            inInitialLoad = false;
            if (pendingMoveToPmtId != 0 && (ShopMoveToProductField == null || ShopMoveToProductField.GetValue(shop) == null))
                pendingMoveToPmtId = 0;

            if (loadingLazySection != null && (!loadingLazySection.IsElementEnabled || loadingLazySection.IsReady()))
                loadingLazySection = null;
            if (pendingPopupSections.Count != 0)
            {
                readyPopupBuffer.Clear();
                foreach (var pending in pendingPopupSections)
                {
                    if (pending == null || !pending.IsElementEnabled) { readyPopupBuffer.Add(pending); continue; }
                    if (pending.IsReady()) { ReapplyPopupRendering(cachedBrowser, pending); readyPopupBuffer.Add(pending); }
                }
                for (int i = 0; i < readyPopupBuffer.Count; i++) pendingPopupSections.Remove(readyPopupBuffer[i]);
                readyPopupBuffer.Clear();
            }

            var sections = BrowserSectionsField?.GetValue(cachedBrowser) as List<ShopSection>;
            if (sections == null) return;

            candidateSections.Clear();
            candidateRanges.Clear();
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                if (section == null || !section.IsElementEnabled)
                {
                    deferredSections.Remove(section);
                    culledSections.Remove(section);
                    continue;
                }
                if (pendingMoveToPmtId != 0 && SectionContainsProduct(section, pendingMoveToPmtId))
                {
                    if (culledSections.Remove(section)) SetSectionInstancesActive(section, true);
                    if (deferredSections.Remove(section)) WakeSection(section);
                    continue;
                }
                if (deferredSections.Contains(section))
                {
                    var deferredItem = SectionScrollableField?.GetValue(section) as UIBScrollableItem;
                    if (deferredItem == null || !deferredItem.IsActive()) continue;
                    deferredItem.GetWorldBounds(out var dMin, out var dMax);
                    float dSecMin = Math.Min(dMin[scrollAxis], dMax[scrollAxis]);
                    float dSecMax = Math.Max(dMin[scrollAxis], dMax[scrollAxis]);
                    if (NativeShopViewportMath.InWakeRange(dSecMin, dSecMax, viewMin, viewMax))
                    {
                        candidateSections.Add(section);
                        candidateRanges.Add((dSecMin, dSecMax));
                    }
                    continue;
                }
                if (!section.IsReady() || ReferenceEquals(section, loadingLazySection) || pendingPopupSections.Contains(section))
                    continue;

                var item = SectionScrollableField?.GetValue(section) as UIBScrollableItem;
                if (item == null || !item.IsActive()) continue;
                item.GetWorldBounds(out var min, out var max);
                float secMin = Math.Min(min[scrollAxis], max[scrollAxis]);
                float secMax = Math.Max(min[scrollAxis], max[scrollAxis]);

                if (NativeShopViewportMath.OutsideCullRange(secMin, secMax, viewMin, viewMax))
                {
                    if (culledSections.Add(section))
                        SetSectionInstancesActive(section, false);
                }
                else if (culledSections.Contains(section) && NativeShopViewportMath.InWakeRange(secMin, secMax, viewMin, viewMax))
                {
                    culledSections.Remove(section);
                    SetSectionInstancesActive(section, true);
                }
            }

            if (loadingLazySection == null && candidateSections.Count > 0)
            {
                float viewCenter = (viewMin + viewMax) * 0.5f;
                int pick = NativeShopViewportMath.ClosestSectionIndex(candidateRanges, viewCenter);
                if (pick >= 0)
                {
                    var target = candidateSections[pick];
                    deferredSections.Remove(target);
                    WakeSection(target);
                }
            }
            candidateSections.Clear();
            candidateRanges.Clear();
        }
        catch (Exception error)
        {
            DisableViewport(error);
        }
    }

    private static void DisableViewport(Exception error)
    {
        inert = true;
        hasViewport = false;
        inInitialLoad = false;
        initialLoadScroll = 0f;
        pendingMoveToPmtId = 0;
        loadingLazySection = null;
        log?.LogWarning("[NativeShop] viewport tick disabled: " + (error.InnerException ?? error).Message);
        var browser = cachedBrowser;
        RestoreAllCulled();
        if (deferredSections.Count > 0)
        {
            var toWake = new List<ShopSection>(deferredSections);
            deferredSections.Clear();
            wakingLazy = true;
            try
            {
                for (int i = 0; i < toWake.Count; i++)
                {
                    var section = toWake[i];
                    if (section == null || !section.IsElementEnabled) continue;
                    SetSectionInstancesActive(section, true);
                    try
                    {
                        section.RefreshContent();
                        if (section.IsReady()) ReapplyPopupRendering(browser, section);
                    }
                    catch { }
                }
            }
            finally { wakingLazy = false; }
        }
        pendingPopupSections.Clear();
        skinInBrowser.Clear();
        cachedShop = null;
        cachedBrowser = null;
        cachedBrowserTransform = null;
        cachedScroller = null;
        cachedScrollBounds = null;
        cachedTabController = null;
        NativeShopTabIcons.ResetCache();
    }

    private static void WakeSection(ShopSection section)
    {
        if (section == null || !section.IsElementEnabled) return;
        loadingLazySection = section;
        pendingPopupSections.Add(section);
        wakingLazy = true;
        try { section.RefreshContent(); }
        finally { wakingLazy = false; }
    }

    private static void ReapplyPopupRendering(ShopBrowser browser, ShopSection section)
    {
        if (browser == null || section == null || SectionEnablePopupMethod == null || BrowserPopupRootField == null) return;
        var root = BrowserPopupRootField.GetValue(browser);
        if (root == null) return;
        popupArgs[0] = root;
        try { SectionEnablePopupMethod.Invoke(section, popupArgs); }
        catch (Exception error) { log?.LogWarning("[NativeShop] viewport popup reapply: " + (error.InnerException ?? error).Message); }
        finally { popupArgs[0] = null; }
    }

    private static void HideSectionSlots(ShopSection section, bool clearData)
    {
        if (clearData)
        {
            var slots = SectionSlotsField?.GetValue(section) as List<ShopSlot>;
            if (slots != null)
                for (int i = 0; i < slots.Count; i++)
                    if (slots[i] != null)
                    {
                        slots[i].ClearData();
                        slots[i].SetEnabled(false);
                    }
        }
        SetSectionInstancesActive(section, false);
    }

    private static void SetSectionInstancesActive(ShopSection section, bool active)
    {
        var instances = SectionInstancesField?.GetValue(section) as List<WidgetInstance>;
        if (instances == null) return;
        for (int i = 0; i < instances.Count; i++)
        {
            var inst = instances[i];
            if (inst != null && inst.gameObject.activeSelf != active)
                inst.gameObject.SetActive(active);
        }
    }

    private static void RestoreAllCulled()
    {
        foreach (var section in culledSections)
            if (section != null) SetSectionInstancesActive(section, true);
        culledSections.Clear();
    }

    private static bool IsInShopBrowser(LegendarySkinDynamicResController controller)
    {
        if (cachedBrowserTransform == null || controller == null) return false;
        int id = controller.GetInstanceID();
        if (skinInBrowser.TryGetValue(id, out bool known)) return known;
        bool inside = controller.transform.IsChildOf(cachedBrowserTransform);
        if (!inside && controller.transform.parent == null) return false;
        skinInBrowser[id] = inside;
        return inside;
    }

    private static void CullOffscreenLegendarySkin(LegendarySkinDynamicResController __instance, ref float size, ref LegendarySkinDynamicResController.SizeResult __result)
    {
        if (inert || !hasViewport || (uint)scrollAxis > 2 || __instance == null || __instance.Renderer == null
            || __result == LegendarySkinDynamicResController.SizeResult.Invalid)
            return;
        try
        {
            if (!IsInShopBrowser(__instance)) return;
            var b = __instance.Renderer.bounds;
            float skinMin = Math.Min(b.min[scrollAxis], b.max[scrollAxis]);
            float skinMax = Math.Max(b.min[scrollAxis], b.max[scrollAxis]);
            if (!NativeShopViewportMath.InSkinRenderRange(skinMin, skinMax, viewMin, viewMax))
            {
                size = 0f;
                __result = LegendarySkinDynamicResController.SizeResult.Bounded;
            }
        }
        catch { }
    }

#if !SOLOSTONE_RELEASE
    private static void SampleFrameTime()
    {
        float ms = Time.unscaledDeltaTime * 1000f;
        if (ms <= 0f || ms > 10000f) return;
        frameRing[frameRingHead] = ms;
        frameRingHead = (frameRingHead + 1) % FrameRingSize;
        if (frameRingCount < FrameRingSize) frameRingCount++;
    }

    internal static void ResetFrameTimes()
    {
        frameRingHead = 0;
        frameRingCount = 0;
    }

    internal static MiniJSON.JsonNode PerfDiagnostics(bool reset = false)
    {
        try
        {
            var shop = Shop.Get();
            if (!NativeUIProbe.IsolatedLaunch || shop == null || !shop.IsOpen())
                return new MiniJSON.JsonNode { { "shopOpen", false } };
            EnsureShopRefs(shop);
            string mainTab = "", subTab = "";
            shop.TryGetCurrentTabIds(out mainTab, out subTab);
            var stats = NativeShopViewportMath.SummarizeFrameTimes(frameRing, frameRingCount);
            float fps = stats.Avg > 0.001f ? 1000f / stats.Avg : 0f;
            int totalSections = 0, loadedSections = 0;
            var sections = cachedBrowser == null ? null : BrowserSectionsField?.GetValue(cachedBrowser) as List<ShopSection>;
            if (sections != null)
            {
                for (int i = 0; i < sections.Count; i++)
                {
                    var s = sections[i];
                    if (s == null || !s.IsElementEnabled) continue;
                    totalSections++;
                    if (!deferredSections.Contains(s)) loadedSections++;
                }
            }
            int activeSkins = 0, renderingSkins = 0;
            foreach (var skin in UnityEngine.Object.FindObjectsByType<LegendarySkin>(FindObjectsSortMode.None))
            {
                if (skin == null || !skin.isActiveAndEnabled) continue;
                activeSkins++;
                if (skin.CanUpdateRender && skin.HasObservers) renderingSkins++;
            }
            float scroll = cachedScroller == null ? 0f : cachedScroller.GetScroll();
            var node = new MiniJSON.JsonNode
            {
                { "shopOpen", true },
                { "tab", mainTab },
                { "subTab", subTab },
                { "scroll", scroll },
                { "viewportInert", inert },
                { "hasViewport", hasViewport },
                { "viewMin", viewMin },
                { "viewMax", viewMax },
                { "samples", frameRingCount },
                { "fps", Math.Round(fps, 1) },
                { "avgMs", Math.Round(stats.Avg, 2) },
                { "p50Ms", Math.Round(stats.P50, 2) },
                { "p95Ms", Math.Round(stats.P95, 2) },
                { "p99Ms", Math.Round(stats.P99, 2) },
                { "maxMs", Math.Round(stats.Max, 2) },
                { "over20ms", stats.Over20 },
                { "over33ms", stats.Over33 },
                { "sectionsTotal", totalSections },
                { "sectionsLoaded", loadedSections },
                { "sectionsDeferred", deferredSections.Count },
                { "sectionsCulled", culledSections.Count },
                { "activeLegendarySkins", activeSkins },
                { "renderingLegendarySkins", renderingSkins },
                { "loadingLazy", loadingLazySection != null },
                { "initialLoading", cachedBrowser != null && BrowserLoadingField?.GetValue(cachedBrowser) != null },
            };
            if (reset) ResetFrameTimes();
            return node;
        }
        catch (Exception error)
        {
            return new MiniJSON.JsonNode { { "error", (error.InnerException ?? error).Message } };
        }
    }

    internal static MiniJSON.JsonNode ScrollShopForTest(float percent, bool snap = true)
    {
        var shop = Shop.Get();
        if (!NativeUIProbe.IsolatedLaunch || shop == null || !shop.IsOpen())
            throw new InvalidOperationException("Open the shop first.");
        string overlay = NativeShop.RevealOverlay(shop);
        if (overlay != null)
            throw new InvalidOperationException("Shop browser covered: " + overlay);
        EnsureShopRefs(shop);
        if (cachedScroller == null) throw new InvalidOperationException("Shop scroller unavailable.");
        float target = Mathf.Clamp01(percent);
        if (snap) cachedScroller.SetScrollSnap(target, true);
        else AccessTools.Method(typeof(UIBScrollable), "SetScroll", new[] { typeof(float), typeof(bool), typeof(bool) })
            ?.Invoke(cachedScroller, new object[] { target, false, true });
        return new MiniJSON.JsonNode { { "requested", target }, { "scroll", cachedScroller.GetScroll() } };
    }

    internal static NativeShopReveal.Outcome RevealDeferredOrCulledProductForTest(string id, bool layoutWaitOver)
    {
        try
        {
            var shop = Shop.Get();
            if (!NativeUIProbe.IsolatedLaunch || !NativeShop.Active || shop == null || !shop.IsOpen()
                || id == null || !id.StartsWith("shop.product.", StringComparison.Ordinal)
                || !long.TryParse(id.Substring(13), out long pmtId) || !NativeShopPurchase.IsLocalPmtId(pmtId)
                || id != "shop.product." + pmtId || NativeShop.RevealOverlay(shop) != null)
                return NativeShopReveal.Outcome.Refused;
            EnsureShopRefs(shop);
            if (cachedBrowser == null || cachedScroller == null || cachedScroller.ScrollObject == null)
                return NativeShopReveal.Outcome.Refused;
            var sections = BrowserSectionsField?.GetValue(cachedBrowser) as List<ShopSection>;
            if (sections == null) return NativeShopReveal.Outcome.Refused;
            ShopSection target = null;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                if (section != null && section.IsElementEnabled && SectionContainsProduct(section, pmtId))
                { target = section; break; }
            }
            if (target == null) return NativeShopReveal.Outcome.Refused;
            if (!layoutWaitOver && !NativeShopReveal.LaidOut(shop.IsBrowserReady, shop.IsBrowserDirty))
                return NativeShopReveal.Outcome.Pending;
            if (culledSections.Remove(target)) SetSectionInstancesActive(target, true);
            bool woke = false;
            if (deferredSections.Remove(target)) { WakeSection(target); woke = true; }
            bool moved = NativeShop.CenterBrowserObjectForTest(cachedScroller, target.gameObject);
            if (woke || !target.IsReady()) return NativeShopReveal.Outcome.Pending;
            return moved ? NativeShopReveal.Outcome.Started : NativeShopReveal.Outcome.Pending;
        }
        catch (Exception error)
        {
            log?.LogWarning("[NativeShop] viewport reveal product error: " + (error.InnerException ?? error).Message);
            return NativeShopReveal.Outcome.Refused;
        }
    }
#endif
}
#endif
