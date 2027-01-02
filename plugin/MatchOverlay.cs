using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// What the in-match IMGUI overlays share (NativeMatchTracker's deck tracker and attack counters, NativeTurnClock's turn
// countdown): their settings, the toggle key that hides them all, the deck tracker's stats key, when a match is on screen, and the
// drawing helpers.
internal static class MatchOverlay
{
    private static ManualLogSource log;
    private static bool toggleFailed;
    internal static MatchTrackerSettings Settings { get; private set; }
    // Flipped by the toggle key. It outlasts the match: hidden overlays stay hidden in the next one.
    internal static bool Hidden { get; private set; }
    // Flipped by the stats key: the deck tracker's card win rate columns. Outlasts the match like Hidden.
    internal static bool StatsShown { get; private set; }

    internal static void Initialize(ManualLogSource logger, ConfigFile file) { log = logger; Settings = new MatchTrackerSettings(file); }

    // Called from OfflineProbe.Update before the overlays tick. Reads the key only in a match with an overlay on.
    internal static void Tick()
    {
        if (toggleFailed || Settings == null) return;
        try
        {
            if (!Settings.AnyTracker && !Settings.TurnCountdown) return;
            if (ClientBridge.CurrentMatch?.Game == null || !InMatch()) return;
            if (InputCollection.GetKeyUp(Settings.Toggle)) Hidden = !Hidden;
            if (Settings.DeckTracker && Settings.DeckStats && InputCollection.GetKeyUp(Settings.StatsKey)) StatsShown = !StatsShown;
        }
        catch (Exception error) { toggleFailed = true; log?.LogWarning("MATCH_OVERLAY toggle key disabled for the session: " + error); }
    }

    internal static bool InMatch()
    {
        var scenes = SceneMgr.Get();
        return scenes != null && scenes.GetMode() == SceneMgr.Mode.GAMEPLAY && GameState.Get() != null && GameState.Get().IsGameOver() == false;
    }

    // A renderer's on-screen bounds in GUI coordinates (top-left origin), through the camera that draws its layer.
    // Empty when it is hidden or no camera draws it.
    internal static Rect GuiRect(Renderer renderer, int layer)
    {
        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) return Rect.zero;
        return GuiBoundsRect(renderer.bounds, renderer.gameObject.layer, layer);
    }

    // Hero and card actors with custom/3D/legendary/Diamond frames (e.g. Ursoc, animated 3D Paladin skins, #978) disable or
    // omit the legacy "Mesh" renderer returned by GetMeshRenderer() (which also causes Actor.GetCollider() to return null) and
    // render through m_portraitMeshRTT, m_portraitMesh (where a disabled root MeshRenderer may sit above an active child
    // SkinnedMeshRenderer), m_cardMesh, or a portrait/root hitbox Collider instead. Resolved components are cached per Actor
    // (invalidated only if part roots swap or the component disables) so OnGUI performs zero per-frame hierarchy scans, and
    // whole-actor descendant walks are avoided so friendly heroes never absorb mid-board tray/VFX geometry.
    private sealed class CachedActorVisual
    {
        internal bool RendererResolved, ColliderResolved;
        internal GameObject RttRoot, PortraitRoot, CardRoot, ActorRoot;
        internal Renderer Renderer;
        internal Collider Collider;
    }

    private static readonly ConditionalWeakTable<Actor, CachedActorVisual> actorVisuals =
        new ConditionalWeakTable<Actor, CachedActorVisual>();
    private static readonly List<Renderer> rendererBuffer = new List<Renderer>(8);
    private static readonly List<Collider> colliderBuffer = new List<Collider>(4);

    internal static Rect ActorGuiRect(Actor actor, int? fallbackLayer = null)
    {
        if (actor == null || !actor.gameObject.activeInHierarchy) return Rect.zero;
        int layer = fallbackLayer ?? actor.gameObject.layer;
        Rect rect = GuiRect(actor.GetMeshRenderer(false), layer);
        if (rect.width > 0f) return rect;
        rect = GuiRect(actor.GetMeshRenderer(true), layer);
        if (rect.width > 0f) return rect;

        GameObject rtt = actor.m_portraitMeshRTT;
        GameObject portrait = actor.m_portraitMesh;
        GameObject cardMesh = actor.m_cardMesh;
        GameObject actorRoot = actor.GetRootObject();
        CachedActorVisual cache = actorVisuals.GetOrCreateValue(actor);
        if (!ReferenceEquals(cache.RttRoot, rtt)
            || !ReferenceEquals(cache.PortraitRoot, portrait)
            || !ReferenceEquals(cache.CardRoot, cardMesh)
            || !ReferenceEquals(cache.ActorRoot, actorRoot))
        {
            cache.RttRoot = rtt;
            cache.PortraitRoot = portrait;
            cache.CardRoot = cardMesh;
            cache.ActorRoot = actorRoot;
            cache.RendererResolved = false;
            cache.ColliderResolved = false;
            cache.Renderer = null;
            cache.Collider = null;
        }

        if (cache.Renderer != null && !IsUsableRenderer(cache.Renderer))
        {
            cache.Renderer = null;
            cache.RendererResolved = false;
        }
        if (!cache.RendererResolved)
        {
            cache.Renderer = FindEnabledPartRenderer(rtt)
                ?? FindEnabledPartRenderer(portrait)
                ?? FindEnabledPartRenderer(cardMesh);
            if (cache.Renderer != null)
                cache.RendererResolved = true;
        }
        if (cache.Renderer != null)
        {
            rect = GuiRect(cache.Renderer, layer);
            if (rect.width > 0f) return rect;
        }

        if (cache.Collider != null && !IsUsableCollider(cache.Collider))
        {
            cache.Collider = null;
            cache.ColliderResolved = false;
        }
        if (!cache.ColliderResolved)
        {
            Collider legacy = actor.GetCollider();
            cache.Collider = IsUsableCollider(legacy) ? legacy
                : FindEnabledPartCollider(rtt)
                    ?? FindEnabledPartCollider(portrait)
                    ?? FindEnabledPartCollider(cardMesh)
                    ?? DirectUsableCollider(actor.gameObject)
                    ?? DirectUsableCollider(actorRoot);
            if (cache.Collider != null)
            {
                cache.ColliderResolved = true;
                // Lock renderer cache once a fallback collider is active so collider-only actors do zero per-frame scans
                // unless m_portraitMesh / m_portraitMeshRTT / m_cardMesh swaps (e.g. ApplyCustomFrame).
                cache.RendererResolved = true;
            }
        }
        if (cache.Collider != null)
            return GuiBoundsRect(cache.Collider.bounds, cache.Collider.gameObject.layer, layer);
        return Rect.zero;
    }

    private static bool IsUsableRenderer(Renderer renderer) =>
        renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.bounds.size.sqrMagnitude > 0f;

    private static bool IsUsableCollider(Collider collider) =>
        collider != null && collider.enabled && collider.gameObject.activeInHierarchy && collider.bounds.size.sqrMagnitude > 0f;

    private static Renderer FindEnabledPartRenderer(GameObject part)
    {
        if (part == null || !part.activeInHierarchy) return null;
        rendererBuffer.Clear();
        part.GetComponentsInChildren<Renderer>(false, rendererBuffer);
        Renderer found = null;
        for (int i = 0; i < rendererBuffer.Count; i++)
        {
            if (IsUsableRenderer(rendererBuffer[i]))
            {
                found = rendererBuffer[i];
                break;
            }
        }
        rendererBuffer.Clear();
        return found;
    }

    private static Collider FindEnabledPartCollider(GameObject part)
    {
        if (part == null || !part.activeInHierarchy) return null;
        colliderBuffer.Clear();
        part.GetComponentsInChildren<Collider>(false, colliderBuffer);
        Collider found = null;
        for (int i = 0; i < colliderBuffer.Count; i++)
        {
            if (IsUsableCollider(colliderBuffer[i]))
            {
                found = colliderBuffer[i];
                break;
            }
        }
        colliderBuffer.Clear();
        return found;
    }

    private static Collider DirectUsableCollider(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return null;
        Collider collider = target.GetComponent<Collider>();
        return IsUsableCollider(collider) ? collider : null;
    }

    private static Rect GuiBoundsRect(Bounds bounds, int primaryLayer, int fallbackLayer)
    {
        if (bounds.size.sqrMagnitude <= 0f) return Rect.zero;
        Camera view = CameraUtils.FindFirstByLayerMask(1 << primaryLayer);
        if (view == null && fallbackLayer != primaryLayer)
            view = CameraUtils.FindFirstByLayerMask(1 << fallbackLayer);
        if (view == null) view = Camera.main;
        if (view == null) return Rect.zero;
        Rect screen = DeckLayout.Project(bounds, view);
        return screen.width <= 0f ? Rect.zero : new Rect(screen.xMin, Screen.height - screen.yMax, screen.width, screen.height);
    }

    internal enum Align { Left, Center, Right }
    private static readonly GUIContent content = new GUIContent();

    internal static Vector2 Measure(string text, GUIStyle style)
    {
        content.text = text;
        if (fontState.InScope || !TrackerText.NeedsClientFont(LocalNativeText.ClientLocale())) return style.CalcSize(content);
        return MeasureLocalized(style);
    }

    private static Vector2 MeasureLocalized(GUIStyle style)
    {
        Vector2 size = Vector2.zero;
        WithLocalizedFont(() => size = style.CalcSize(content));
        return size;
    }

    // Measured and placed here, vertically centred: GUIStyle.alignment would need another Unity module.
    internal static void Text(Rect area, string text, GUIStyle style, Align align)
    {
        if (!fontState.InScope && TrackerText.NeedsClientFont(LocalNativeText.ClientLocale()))
        {
            TextLocalized(area, text, style, align);
            return;
        }
        DrawText(area, text, style, align);
    }

    private static void TextLocalized(Rect area, string text, GUIStyle style, Align align) =>
        WithLocalizedFont(() => DrawText(area, text, style, align));

    private static void DrawText(Rect area, string text, GUIStyle style, Align align)
    {
        Vector2 size = Measure(text, style);
        float width = Mathf.Min(size.x, area.width);
        float x = align == Align.Left ? area.x : align == Align.Right ? area.xMax - width : area.x + (area.width - width) / 2f;
        GUI.Label(new Rect(x, area.y + (area.height - size.y) / 2f, width, size.y), content, style);
    }

    // Text with a dark copy one step down and right under it, for text over card art. The client's IMGUI has no textColor getter,
    // so the caller passes the style's colour.
    internal static void Shadowed(Rect area, string text, GUIStyle style, Align align, Color color)
    {
        float step = Mathf.Max(1f, style.fontSize / 14f);
        style.normal.textColor = new Color(0f, 0f, 0f, color.a * .9f);
        Text(new Rect(area.x + step, area.y + step, area.width, area.height), text, style, align);
        style.normal.textColor = color;
        Text(area, text, style, align);
    }

    // Part of a texture (uv: its share of the texture, from the bottom left) stretched over an area. The client's IMGUI keeps no
    // DrawTextureWithTexCoords, so the whole texture is drawn, scaled and shifted, inside a group that clips it to the area.
    private static readonly GUIContent noContent = new GUIContent();
    private static GUIStyle clip;
    internal static void DrawPart(Rect area, Texture texture, Rect uv)
    {
        if (texture == null || uv.width <= 0 || uv.height <= 0 || area.width <= 0 || area.height <= 0) return;
        float width = area.width / uv.width, height = area.height / uv.height;
        GUI.BeginGroup(area, noContent, clip = clip ?? new GUIStyle());
        try { GUI.DrawTexture(new Rect(-uv.x * width, -(1f - uv.y - uv.height) * height, width, height), texture, ScaleMode.StretchToFill); }
        finally { GUI.EndGroup(); }
    }

    private static readonly FieldInfo BarClock = AccessTools.Field(typeof(BnetBar), "m_currentTime");
    private static readonly MethodInfo SkinFontGet = AccessTools.Method(typeof(GUISkin), "get_font", Type.EmptyTypes);
    private static readonly MethodInfo SkinFontSet = AccessTools.Method(typeof(GUISkin), "set_font");
    private static readonly object[] SkinFontSetArgs = new object[1];
    private static GUISkin activeFontSkin;
    private static readonly Func<object> SkinFontGetter = () => SkinFontGet.Invoke(activeFontSkin, null);
    private static readonly Action<object> SkinFontSetter = font => { SkinFontSetArgs[0] = font; SkinFontSet.Invoke(activeFontSkin, SkinFontSetArgs); SkinFontSetArgs[0] = null; };
    private static PropertyInfo fontDynamic;
    private static readonly OverlayFontState fontState = new OverlayFontState();
    private static bool CanSwapSkinFont => SkinFontGet != null && SkinFontSet != null && BarClock != null;

    private static object FetchClientFont()
    {
        var bar = BnetBar.Get();
        var clock = bar == null ? null : BarClock.GetValue(bar) as Component;
        return ProfileFormKit.Font(clock);
    }

    private static bool IsLiveUnityObject(object candidate) => candidate is UnityEngine.Object live && live != null;

    private static bool IsDynamicFont(object candidate)
    {
        if (fontDynamic == null) fontDynamic = AccessTools.Property(candidate.GetType(), "dynamic");
        return fontDynamic != null && Equals(fontDynamic.GetValue(candidate, null), true);
    }

    internal static int FontVersion() =>
        fontState.Version(LocalNativeText.ClientLocale(), FetchClientFont, IsLiveUnityObject, IsDynamicFont, CanSwapSkinFont);

    internal static void WithLocalizedFont(Action action)
    {
        if (!TrackerText.NeedsClientFont(LocalNativeText.ClientLocale()) || !CanSwapSkinFont) { action(); return; }
        var skin = GUI.skin;
        if (skin == null) { action(); return; }
        GUISkin previousSkin = activeFontSkin;
        activeFontSkin = skin;
        try
        {
            fontState.WithFont(
                LocalNativeText.ClientLocale(),
                FetchClientFont,
                IsLiveUnityObject,
                IsDynamicFont,
                SkinFontGetter,
                SkinFontSetter,
                action);
        }
        finally { activeFontSkin = previousSkin; }
    }

    // A one-line label style from the skin's label: no wrap, no padding, clipped to its area.
    internal static GUIStyle Label(int fontSize, Color color)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(8, fontSize), wordWrap = false, clipping = TextClipping.Clip };
        style.padding = new RectOffset(0, 0, 0, 0);
        style.normal.textColor = color;
        return style;
    }

    internal static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color); texture.Apply();
        return texture;
    }
}
