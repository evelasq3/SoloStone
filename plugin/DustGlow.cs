using System;
using System.Collections.Generic;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.UI;
using UnityEngine;

// The client has no claim glow for dust and lights a whole card behind the jar. Dust takes the glow of gold here, with a mask drawn to
// the outline of the jar; the client's own shader colours and moves it.
internal static class DustGlow
{
    private const string GoldGlow = "RewardItem_BlueGlowGoldSack";
    private const int Size = 256;
    private const float Outside = .062f, Inside = .035f, Strength = .6f;
    // The jar on the glow's square, x and y from its top left.
    private static readonly float[] outline = {
        .250f, .211f, .350f, .165f, .527f, .143f, .532f, .200f, .594f, .198f, .617f, .229f, .609f, .266f, .684f, .284f, .722f, .345f, .789f, .817f,
        .780f, .865f, .594f, .927f, .365f, .947f, .343f, .913f, .183f, .482f, .176f, .421f, .215f, .370f, .206f, .311f, .241f, .277f, .260f, .269f
    };
    private static Texture2D mask;
    private static Texture gold;

    internal static void Initialize(Harmony harmony)
    {
        var item = AccessTools.Method(typeof(Spawnable), "CreateItemByName", new[] { typeof(string) }) ?? throw new MissingMethodException("Spawnable", "CreateItemByName");
        var changed = AccessTools.Method(typeof(ClaimableRewardTrackWidgetController), "OnCurrentMeshRendererChanged")
            ?? throw new MissingMethodException("ClaimableRewardTrackWidgetController", "OnCurrentMeshRendererChanged");
        harmony.Patch(item, prefix: new HarmonyMethod(typeof(DustGlow), nameof(TakeGold)));
        harmony.Patch(changed, postfix: new HarmonyMethod(typeof(DustGlow), nameof(Shape)));
    }

    private static bool IsDust(Spawnable glow)
    {
        var items = NativeRewardTrack.Ready ? glow?.OwningWidget?.GetDataModel<RewardTrackNodeRewardsDataModel>()?.Items?.Items : null;
        return items != null && items.Count == 1 && items[0].ItemType == RewardItemType.DUST;
    }

    private static void TakeGold(Spawnable __instance, ref string name)
    {
        if (name == "Card_Quad" && __instance.GetComponent<ClaimableRewardTrackWidgetController>() != null && IsDust(__instance)) name = "GoldSack";
    }

    // A glow is used again when the page turns, so gold gets its own shape back.
    private static void Shape(ClaimableRewardTrackWidgetController __instance)
    {
        var renderer = __instance.GetComponentInChildren<MeshRenderer>();
        if (renderer == null) return;
        var materials = new List<Material>();
        renderer.GetMaterials(materials);
        if (materials.Count == 0 || materials[0] == null || !materials[0].name.StartsWith(GoldGlow, StringComparison.Ordinal)) return;
        var now = materials[0].mainTexture;
        if (IsDust(__instance.GetComponent<Spawnable>()))
        {
            if (mask == null) mask = Draw();
            if (now == mask) return;
            gold = now;
            materials[0].mainTexture = mask;
        }
        else if (mask != null && now == mask) materials[0].mainTexture = gold;
    }

    private static Texture2D Draw()
    {
        var pixels = new Color32[Size * Size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float distance = Distance((i % Size + .5f) / Size, 1 - (i / Size + .5f) / Size);
            float near = Mathf.Clamp01(1 - (distance > 0 ? distance / Outside : -distance / Inside));
            byte light = (byte)(255 * Strength * near * near * (3 - 2 * near));
            pixels[i] = new Color32(light, light, light, 255);
        }
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "SoloStone dust glow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // To the nearest edge of the outline, below zero inside it.
    private static float Distance(float x, float y)
    {
        float nearest = float.MaxValue;
        bool inside = false;
        for (int i = 0, last = outline.Length - 2; i < outline.Length; last = i, i += 2)
        {
            float ax = outline[i], ay = outline[i + 1], ex = outline[last] - ax, ey = outline[last + 1] - ay;
            float along = Mathf.Clamp01(((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey)), dx = x - ax - ex * along, dy = y - ay - ey * along;
            nearest = Math.Min(nearest, dx * dx + dy * dy);
            if (ay > y != ay + ey > y && x < ex * (y - ay) / ey + ax) inside = !inside;
        }
        float distance = (float)Math.Sqrt(nearest);
        return inside ? -distance : distance;
    }
}
