using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.UI;
using UnityEngine;

// Dust borrows the gold shader. Restore its texture whenever a node is recycled.
internal static class DustGlow
{
    private const string GoldGlow = "RewardItem_BlueGlowGoldSack";
    private static Texture2D dust;
    private static Task<byte[]> dustPixels;
    private static readonly ConditionalWeakTable<Material, Texture> originalTexture = new ConditionalWeakTable<Material, Texture>();

    internal static void Initialize(Harmony harmony)
    {
        dustPixels = Task.Run(RewardGlowMask.Draw);
        var item = AccessTools.Method(typeof(Spawnable), "CreateItemByName", new[] { typeof(string) })
            ?? throw new MissingMethodException("Spawnable", "CreateItemByName");
        var changed = AccessTools.Method(typeof(ClaimableRewardTrackWidgetController), "OnCurrentMeshRendererChanged")
            ?? throw new MissingMethodException("ClaimableRewardTrackWidgetController", "OnCurrentMeshRendererChanged");
        var setup = AccessTools.Method(typeof(Spawnable), "SetupRenderer")
            ?? throw new MissingMethodException("Spawnable", "SetupRenderer");
        var ready = AccessTools.Method(typeof(WidgetTemplate), "HandleAllAsyncBehaviorsReady", Type.EmptyTypes)
            ?? throw new MissingMethodException("WidgetTemplate", "HandleAllAsyncBehaviorsReady");
        harmony.Patch(ready, postfix: new HarmonyMethod(typeof(DustGlow), nameof(ClaimedShadow)));
        harmony.Patch(item, prefix: new HarmonyMethod(typeof(DustGlow), nameof(TakeGold)));
        harmony.Patch(changed, postfix: new HarmonyMethod(typeof(DustGlow), nameof(Shape)));
        harmony.Patch(setup, postfix: new HarmonyMethod(typeof(DustGlow), nameof(RendererReady)));
    }

    private static void ClaimedShadow(WidgetTemplate __instance)
    {
        if (!NativeAchievements.Active || __instance.name != "Shadow_Card") return;
        var shadow = __instance.GetComponentInChildren<MeshRenderer>(true);
        if (shadow != null && RewardGlowMask.IsCardShadow(shadow.sharedMaterial?.name))
            shadow.forceRenderingOff = true;
    }

    // Renderer setup is asynchronous, and a nested widget can inherit the surrounding node's model.
    private static RewardItemType Kind(Spawnable glow)
    {
        if (!NativeRewardTrack.Ready || glow == null) return RewardItemType.UNDEFINED;
        var owner = glow.OwningWidget;
        for (var parent = owner?.transform; parent != null; parent = parent.parent)
        {
            var widget = parent == owner.transform ? owner : parent.GetComponent<Widget>();
            var model = widget?.GetDataModel<RewardTrackNodeRewardsDataModel>();
            if (model == null) continue;
            var items = model.Items?.Items;
            return items != null && items.Count == 1 ? items[0].ItemType : RewardItemType.UNDEFINED;
        }
        return RewardItemType.UNDEFINED;
    }

    private static void TakeGold(Spawnable __instance, ref string name)
    {
        if (name != "Card_Quad" || __instance.GetComponent<ClaimableRewardTrackWidgetController>() == null) return;
        if (Kind(__instance) == RewardItemType.DUST) name = "GoldSack";
    }

    private static void RendererReady(Spawnable __instance)
    {
        var controller = __instance.GetComponent<ClaimableRewardTrackWidgetController>();
        if (controller != null) Shape(controller);
    }

    private static void Shape(ClaimableRewardTrackWidgetController __instance)
    {
        var renderer = __instance.GetComponentInChildren<MeshRenderer>();
        if (renderer == null || renderer.sharedMaterial == null ||
            !renderer.sharedMaterial.name.StartsWith(GoldGlow, StringComparison.Ordinal)) return;
        var kind = Kind(__instance.GetComponent<Spawnable>());
        var materials = new List<Material>();
        renderer.GetMaterials(materials);
        if (materials.Count == 0 || materials[0] == null) return;
        Material material = materials[0];
        Texture now = material.mainTexture;
        if (now != null && now != dust && !originalTexture.TryGetValue(material, out _))
            originalTexture.Add(material, now);
        Texture next = kind == RewardItemType.DUST ? Upload()
            : originalTexture.TryGetValue(material, out var native) ? native : null;
        if (next != null && next != now) material.mainTexture = next;
    }

    private static Texture2D Upload()
    {
        if (dust != null) return dust;
        if (dustPixels.Status != TaskStatus.RanToCompletion) return null;
        const int size = RewardGlowMask.Size;
        dust = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            name = "SoloStone dust glow", wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontUnloadUnusedAsset };
        dust.LoadRawTextureData(dustPixels.GetAwaiter().GetResult());
        dust.Apply(false, true);
        return dust;
    }
}
