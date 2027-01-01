using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BepInEx.Logging;
using UnityEngine;

// Retail's scripts are stripped before Awake can run: SetRotationClock.s_instance must stay untouched.
internal sealed class NativeYearWheel : IDisposable
{
    internal const string ClockPrefab = "TheBox_TheClock.prefab:d922114c10efb5e4d8ab76d57913eff3";
    private const string Stage2AudioRef = "SR_Intro_Stage_2.prefab:3bc0848b9ed38574f95e4f53dc37221b";
    private const float ClockZ = 4f;
    private const float DegToRad = (float)Math.PI / 180f, RadToDeg = 180f / (float)Math.PI;
    private const int ClockOrder = EraKit.Order + 10, ClockOrders = 5;
    internal const int FrontOrder = ClockOrder + ClockOrders;

    private sealed class LensPair
    {
        internal Texture2D Main;
        internal Texture2D Blur;
    }

    private static readonly Dictionary<string, (string Main, string Blur)> LensArt =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            { "scarab", ("SetRotation_TheClock_AnimalLens_Scarab.psd:6a5fdcbbedde90d479d91bf666eb1325", "SetRotation_TheClock_AnimalLens_Scarab_Blur.psd:c1c71484abdf1c64480fa83aee928bfd") },
        };

    // Where retail's disc has each emblem: its angle clockwise from 12.
    private static readonly Dictionary<string, float> EmblemAngles =
        new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            { "kraken", 283.21f },
            { "mammoth", 254.06f },
            { "raven", 224.98f },
            { "dragon", 194.23f },
            { "phoenix", 163.98f },
            { "gryphon", 134.24f },
            { "hydra", 106.42f },
            { "wolf", 75.28f },
            { "pegasus", 46.81f },
            { "raptor", 15.92f },
            { "scarab", 342.36f },
        };

    private readonly EraKit surface;
    private readonly ManualLogSource log;
    private readonly GameObject root;
    private readonly List<IDisposable> handles = new List<IDisposable>();
    private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
    private readonly Dictionary<string, LensPair> lensCache = new Dictionary<string, LensPair>(StringComparer.OrdinalIgnoreCase);

    private GameObject clockGo;
    private Material runeDiskMat, glassMat;
    private Color32[] runeRingPixels;
    private int runeRingWidth, runeRingHeight;
    private Texture2D earlyFace, lateFace;
    private Renderer disc;
    private Task<Color32[][]> drawing;
    private readonly int stops;
    private readonly IReadOnlyList<EraYearChapter> years;

    private float currentDeg, targetDeg, velDeg;
    private bool initialized, wheelSettled = true;
    private LensPair currentLens, targetLens;
    private float lensBlend = 1f;

    private Component fallbackGlyph;

    internal float Front { get; private set; } = ClockZ + 2f;
    internal bool UsingFallback { get; private set; }

    private NativeYearWheel(EraKit surface, GameObject root, IReadOnlyList<EraYearChapter> years, ManualLogSource log)
    {
        this.years = years;
        stops = years.Count;
        this.surface = surface;
        this.root = root;
        this.log = log;
    }

    internal static NativeYearWheel Create(EraKit surface, EraRect viewport, IReadOnlyList<EraYearChapter> years, Transform parent, ManualLogSource log)
    {
        var root = surface.Group("YearWheel", parent);
        root.transform.position = surface.Center(viewport, ClockZ);
        var wheel = new NativeYearWheel(surface, root, years, log);
        if (!wheel.TryBuildNativeClock(viewport))
            wheel.BuildFallback(viewport);
        return wheel;
    }

    private bool TryBuildNativeClock(EraRect viewport)
    {
        GameObject holder = null;
        try
        {
            if (!NativeEraLogos.Available(ClockPrefab))
            {
                log?.LogInfo("YEAR_WHEEL clock prefab unavailable; using procedural fallback");
                return false;
            }
            var prefab = NativeEraLogos.LoadPrefabAsset(ClockPrefab, handles);
            if (prefab == null)
            {
                log?.LogInfo("YEAR_WHEEL clock prefab asset returned null; using procedural fallback");
                return false;
            }

            holder = new GameObject("SoloStoneClockLoader");
            holder.SetActive(false);
            clockGo = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
            clockGo.name = "TheBox_TheClock";

            StripComponentByName(clockGo, "SetRotationClock", includeChildren: false);
            StripComponentByName(clockGo, "ClockHandSet", includeChildren: true);
            StripComponentByName(clockGo, "TokyoDrift", includeChildren: true);
            StripComponentByName(clockGo, "ClockOverlayText", includeChildren: true);

            if (clockGo.GetComponent("Animator") is Behaviour rootAnimator)
                rootAnimator.enabled = false;

            DisableChild(clockGo.transform, "TheClock_Bracket_mesh/TheClock_GlassWoodPanel_Rotater/TheClock_GlassWoodPanel_mesh/SetRotationButton");
            DisableChild(clockGo.transform, "ClockOverlayText");
            DisableChild(clockGo.transform, "ClickCatcher");
            DisableChild(clockGo.transform, "ButtonBanner_Short");
            DisableChild(clockGo.transform, "TheClock_ButtonInfoPanel");
            DisableChild(clockGo.transform, "TheClock_HourHand");
            DisableChild(clockGo.transform, "TheClock_MinuteHand");
            for (int i = 1; i <= 5; i++) DisableChild(clockGo.transform, "TheClock_StarMap/TheClock_Emitter_Root/Emitter" + i + "/FX_Motes" + i);

            foreach (var col in clockGo.GetComponentsInChildren<Collider>(true))
                if (col != null) col.enabled = false;
            foreach (var peg in clockGo.GetComponentsInChildren<PegUIElement>(true))
                if (peg != null) peg.enabled = false;

            clockGo.transform.SetParent(root.transform, false);
            UnityEngine.Object.Destroy(holder);
            holder = null;

            ProfileFormKit.SetLayer(clockGo, surface.Layer);
            clockGo.transform.localPosition = Vector3.zero;
            clockGo.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            clockGo.transform.localScale = Vector3.one;
            clockGo.SetActive(true);
            SetOrders(clockGo);

            var frameRenderer = FindRenderer(clockGo.transform, "TheClock_frame_mesh");
            if (frameRenderer == null || !frameRenderer.enabled || frameRenderer.bounds.size.sqrMagnitude <= 0f)
            {
                log?.LogWarning("YEAR_WHEEL frame renderer bounds invalid; using procedural fallback");
                CleanupFailedClock();
                return false;
            }

            Rect? drawn = ProfileFormKit.ScreenRect(frameRenderer.bounds, surface.Camera);
            if (!drawn.HasValue || drawn.Value.width <= 1f || drawn.Value.height <= 1f)
            {
                log?.LogWarning("YEAR_WHEEL projected frame bounds invalid; using procedural fallback");
                CleanupFailedClock();
                return false;
            }

            float z = ClockZ;
            for (int pass = 0; pass < 3; pass++)
            {
                drawn = ProfileFormKit.ScreenRect(frameRenderer.bounds, surface.Camera);
                float scale = drawn.HasValue ? Math.Min(viewport.Width / drawn.Value.width, viewport.Height / drawn.Value.height) : 0f;
                if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f)
                {
                    CleanupFailedClock();
                    return false;
                }
                clockGo.transform.localScale *= scale;
                drawn = ProfileFormKit.ScreenRect(frameRenderer.bounds, surface.Camera);
                if (drawn.HasValue)
                    clockGo.transform.position += surface.World(viewport.CenterX, viewport.CenterY, z)
                        - surface.World(drawn.Value.center.x, drawn.Value.center.y, z);
                var reach = surface.Reach(clockGo);
                Front = Math.Min(reach.Front + 1f, 80f);
                if (reach.Back >= -.5f) break;
                float nearer = z - reach.Back;
                clockGo.transform.position += surface.World(viewport.CenterX, viewport.CenterY, nearer) - surface.World(viewport.CenterX, viewport.CenterY, z);
                z = nearer;
            }
            log?.LogInfo("YEAR_WHEEL clock z=" + z.ToString("0.0") + " front=" + Front.ToString("0.0"));

            var runeDiskRenderer = FindRenderer(clockGo.transform, "TheClock_RuneDiskInner_mesh");
            if (runeDiskRenderer != null && runeDiskRenderer.sharedMaterial != null)
            {
                runeDiskMat = new Material(runeDiskRenderer.sharedMaterial);
                made.Add(runeDiskMat);
                runeDiskRenderer.sharedMaterial = runeDiskMat;
                if (ReadDisc(runeDiskMat.GetTexture("_MainTex")))
                {
                    disc = runeDiskRenderer;
                    disc.enabled = false;
                    bool second = EraYearWheel.LateFace(EraYearWheel.AngleOf(stops - 1));
                    drawing = Task.Run(() => second ? new[] { FacePixels(false), FacePixels(true) } : new[] { FacePixels(false) });
                }
            }

            var glassRenderer = FindRenderer(clockGo.transform,
                "TheClock_Bracket_mesh/TheClock_GlassWoodPanel_Rotater/TheClock_GlassWoodPanel_mesh");
            if (glassRenderer != null && glassRenderer.sharedMaterial != null)
            {
                glassMat = new Material(glassRenderer.sharedMaterial);
                made.Add(glassMat);
                glassRenderer.sharedMaterial = glassMat;
                SetFloatSafe(glassMat, "_BlendTransparency", 1f);
                SetFloatSafe(glassMat, "_BlendAmount", 0f);
                SetFloatSafe(glassMat, "_DistortionAmount", 0f);
                SetFloatSafe(glassMat, "_DistortionAmountX", 0f);
                SetFloatSafe(glassMat, "_DistortionAmountY", 0f);
                SetFloatSafe(glassMat, "_BlendImageSizeX", 6.5f);
                SetFloatSafe(glassMat, "_BlendImageSizeY", 6.5f);
            }

            UsingFallback = false;
            return true;
        }
        catch (Exception error)
        {
            log?.LogWarning("YEAR_WHEEL native clock failed; using procedural fallback: " + error.Message);
            if (holder != null) UnityEngine.Object.Destroy(holder);
            CleanupFailedClock();
            return false;
        }
    }

    private static void SetOrders(GameObject clock)
    {
        var parts = clock.GetComponentsInChildren<Renderer>(true);
        var ranks = new List<int>();
        foreach (var part in parts) if (!ranks.Contains(part.sortingOrder)) ranks.Add(part.sortingOrder);
        ranks.Sort();
        foreach (var part in parts) part.sortingOrder = ClockOrder + Math.Min(ClockOrders - 1, ranks.IndexOf(part.sortingOrder));
    }

    private void CleanupFailedClock()
    {
        if (clockGo != null) { UnityEngine.Object.Destroy(clockGo); clockGo = null; }
        runeDiskMat = glassMat = null;
        disc = null;
        drawing = null;
    }

    private void BuildFallback(EraRect viewport)
    {
        UsingFallback = true;
        float size = Math.Min(viewport.Width, viewport.Height) * 0.92f;
        var bezelRect = new EraRect(viewport.CenterX - size / 2f, viewport.CenterY - size / 2f, size, size);
        int px = Math.Max(16, (int)Math.Round(size));
        var rimTex = EraKit.Disc(px, new Color(.78f, .59f, .30f, 1f), new Color(.36f, .24f, .11f, 1f), new Color(.95f, .78f, .42f, 1f));
        surface.Sprite("FallbackBezel", rimTex, bezelRect, ClockZ, true, root.transform);

        float innerSize = size * 0.78f;
        var innerRect = new EraRect(viewport.CenterX - innerSize / 2f, viewport.CenterY - innerSize / 2f, innerSize, innerSize);
        var medalTex = EraKit.Disc(Math.Max(16, (int)Math.Round(innerSize)), new Color(.14f, .16f, .24f, 1f), new Color(.06f, .07f, .12f, 1f), new Color(.64f, .48f, .24f, 1f));
        surface.Sprite("FallbackMedal", medalTex, innerRect, ClockZ + 0.5f, true, root.transform);

        var glyphRect = new EraRect(viewport.CenterX - innerSize * 0.42f, viewport.CenterY - innerSize * 0.22f, innerSize * 0.84f, innerSize * 0.44f);
        fallbackGlyph = surface.Text("FallbackZodiac", "", glyphRect, ClockZ + 1f, EraKit.HeaderColor, false, innerSize * 0.20f, root.transform);
    }

    internal void SetTarget(EraYearChapter chapter, bool instant)
    {
        if (chapter == null) return;
        float nextDeg = EraYearWheel.AngleOf(chapter.Index);
        bool angleChanged = !initialized || Math.Abs(targetDeg - nextDeg) > 0.05f;
        targetDeg = nextDeg;

        var nextLens = ResolveLens(chapter.ZodiacKey);
        if (instant || !initialized)
        {
            currentDeg = targetDeg;
            velDeg = 0f;
            wheelSettled = true;
            initialized = true;
            ApplyDiskAngle(currentDeg);

            currentLens = targetLens = nextLens;
            lensBlend = 1f;
            ApplyGlassTextures(currentLens?.Main, currentLens?.Blur ?? currentLens?.Main, 0f);
        }
        else
        {
            if (angleChanged)
            {
                wheelSettled = false;
                PlayTurnSound();
            }
            if (nextLens != null && nextLens == currentLens && targetLens != currentLens)
            {
                targetLens = currentLens;
                lensBlend = 1f;
                ApplyGlassTextures(currentLens.Main, currentLens.Blur ?? currentLens.Main, 0f);
            }
            else if (nextLens != null && nextLens != targetLens)
            {
                targetLens = nextLens;
                lensBlend = 0f;
                ApplyGlassTextures(currentLens?.Main ?? nextLens.Main, nextLens.Main, 0f);
            }
        }

        if (UsingFallback && fallbackGlyph != null)
            EraKit.SetText(fallbackGlyph, chapter.Calendar);
    }

    internal void Tick(float dt)
    {
        if (!initialized) return;
        dt = Math.Min(Math.Max(dt, 0f), 0.05f);
        if (drawing?.IsCompleted == true)
        {
            var done = drawing;
            drawing = null;
            var faces = done.GetAwaiter().GetResult();
            earlyFace = Face(faces[0]);
            lateFace = faces.Length > 1 ? Face(faces[1]) : null;
            disc.enabled = true;
            ApplyDiskAngle(currentDeg);
        }

        if (!wheelSettled)
        {
            const float omega = 12f, zeta = 0.72f;
            float diff = targetDeg - currentDeg;
            float accel = diff * (omega * omega) - velDeg * (2f * zeta * omega);
            velDeg += accel * dt;
            currentDeg += velDeg * dt;
            if (Math.Abs(diff) < 0.15f && Math.Abs(velDeg) < 0.5f)
            {
                currentDeg = targetDeg;
                velDeg = 0f;
                wheelSettled = true;
            }
            ApplyDiskAngle(currentDeg);
        }

        if (lensBlend < 1f)
        {
            lensBlend = Math.Min(1f, lensBlend + dt / 0.26f);
            if (lensBlend >= 1f)
            {
                currentLens = targetLens;
                ApplyGlassTextures(currentLens?.Main, currentLens?.Blur ?? currentLens?.Main, 0f);
            }
            else if (glassMat != null)
            {
                SetFloatSafe(glassMat, "_BlendAmount", lensBlend);
            }
        }
    }

    private void ApplyDiskAngle(float angleDeg)
    {
        if (runeDiskMat == null) return;
        var face = EraYearWheel.LateFace(angleDeg) && lateFace != null ? lateFace : earlyFace;
        if (face != null && runeDiskMat.GetTexture("_MainTex") != face) runeDiskMat.SetTexture("_MainTex", face);
        SetFloatSafe(runeDiskMat, "_RotAngle", angleDeg * ((float)Math.PI / 180f));
    }

    private Color32[] FacePixels(bool late)
    {
        const float bandIn = 236f, bandOut = 424f, soft = 10f, half = EraYearWheel.DegreesPerStop / 2f, blend = 2f;
        int w = runeRingWidth, h = runeRingHeight;
        float unit = w / 1024f;
        var places = EraYearWheel.Face(late, stops);
        var pixels = (Color32[])runeRingPixels.Clone();
        for (int y = 0; y < h; y++)
        {
            float dy = (y + .5f - h * .5f) / unit;
            for (int x = 0; x < w; x++)
            {
                float dx = (x + .5f - w * .5f) / unit, radius = Mathf.Sqrt(dx * dx + dy * dy);
                if (radius <= bandIn || radius >= bandOut) continue;
                float angle = Mathf.Atan2(dx, dy) * RadToDeg;
                if (angle < 0f) angle += 360f;
                int place = Mathf.RoundToInt(angle / EraYearWheel.DegreesPerStop);
                float offset = angle - place * EraYearWheel.DegreesPerStop;
                Color color = Place(places[place % EraYearWheel.Slots], radius, angle, offset);
                float over = Math.Abs(offset) - (half - blend);
                if (over > 0f)
                {
                    int side = offset > 0f ? 1 : -1;
                    Color next = Place(places[(place + side + EraYearWheel.Slots) % EraYearWheel.Slots], radius, angle, offset - side * EraYearWheel.DegreesPerStop);
                    color = Color.Lerp(color, next, .5f * over / blend);
                }
                float edge = Mathf.Clamp01(Math.Min(radius - bandIn, bandOut - radius) / soft);
                pixels[y * w + x] = Color.Lerp(pixels[y * w + x], color, edge);
            }
        }
        return pixels;
    }

    private Texture2D Face(Color32[] pixels)
    {
        var face = new Texture2D(runeRingWidth, runeRingHeight, TextureFormat.RGBA32, true) { name = "SoloStone Year Disc", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        face.SetPixels32(pixels);
        face.Apply(true, true);
        face.hideFlags = HideFlags.DontUnloadUnusedAsset;
        made.Add(face);
        return face;
    }

    private Color Place(int stop, float radius, float angle, float offset)
    {
        string key = stop < 0 ? null : years[stop].ZodiacKey;
        if (key != null && EmblemAngles.TryGetValue(key, out float emblem)) return SampleDisc(radius, emblem + offset);
        return SampleDisc(radius * .5f, angle);
    }

    private Color SampleDisc(float radius, float angleDeg)
    {
        float rad = angleDeg * DegToRad, unit = runeRingWidth / 1024f;
        float x = runeRingWidth * .5f + radius * unit * Mathf.Sin(rad) - .5f, y = runeRingHeight * .5f + radius * unit * Mathf.Cos(rad) - .5f;
        int x0 = Mathf.Clamp((int)x, 0, runeRingWidth - 2), y0 = Mathf.Clamp((int)y, 0, runeRingHeight - 2);
        float fx = Mathf.Clamp01(x - x0), fy = Mathf.Clamp01(y - y0);
        int row = y0 * runeRingWidth + x0;
        return Color.Lerp(Color.Lerp(runeRingPixels[row], runeRingPixels[row + 1], fx),
            Color.Lerp(runeRingPixels[row + runeRingWidth], runeRingPixels[row + runeRingWidth + 1], fx), fy);
    }

    private void ApplyGlassTextures(Texture mainTex, Texture secondTex, float blendAmount)
    {
        if (glassMat == null) return;
        if (mainTex != null && glassMat.HasProperty("_BlendImage1")) glassMat.SetTexture("_BlendImage1", mainTex);
        if (secondTex != null && glassMat.HasProperty("_BlendImage2")) glassMat.SetTexture("_BlendImage2", secondTex);
        SetFloatSafe(glassMat, "_BlendAmount", blendAmount);
    }

    private LensPair ResolveLens(string zodiacKey)
    {
        if (string.IsNullOrEmpty(zodiacKey)) return null;
        if (lensCache.TryGetValue(zodiacKey, out var cached)) return cached;

        LensPair pair = null;
        if (LensArt.TryGetValue(zodiacKey, out var refs))
        {
            var main = NativeEraLogos.LoadAssetTexture(refs.Main, handles, made);
            var blur = NativeEraLogos.LoadAssetTexture(refs.Blur, handles, made);
            if (main != null) pair = new LensPair { Main = main, Blur = blur ?? main };
        }
        lensCache[zodiacKey] = pair;
        return pair;
    }

    private bool ReadDisc(Texture source)
    {
        if (source == null || source.width <= 0 || source.height <= 0) return false;
        int w = source.width, h = source.height;
        RenderTexture target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D copy = null;
        try
        {
            Graphics.Blit(source, target, Vector2.one, Vector2.zero);
            RenderTexture.active = target;
            copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            runeRingPixels = copy.GetPixels32();
            runeRingWidth = w;
            runeRingHeight = h;
            return runeRingPixels != null && runeRingPixels.Length == w * h;
        }
        catch (Exception error)
        {
            log?.LogInfo("YEAR_WHEEL RuneRing readback unavailable: " + error.Message);
            return false;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    private static void PlayTurnSound()
    {
        try
        {
            if (NativeEraLogos.Available(Stage2AudioRef)) EraKit.PlayOnly(Stage2AudioRef);
        }
        catch (Exception) { }
    }

    private static Renderer FindRenderer(Transform root, string path)
    {
        var child = root == null ? null : root.Find(path);
        return child != null ? child.GetComponent<Renderer>() : null;
    }

    private static void DisableChild(Transform root, string path)
    {
        var child = root == null ? null : root.Find(path);
        if (child != null) child.gameObject.SetActive(false);
    }

    private static void StripComponentByName(GameObject root, string typeName, bool includeChildren)
    {
        if (root == null) return;
        if (!includeChildren)
        {
            var comp = root.GetComponent(typeName);
            if (comp != null) UnityEngine.Object.DestroyImmediate(comp);
            return;
        }
        foreach (var comp in root.GetComponentsInChildren<Component>(true))
            if (comp != null && comp.GetType().Name == typeName)
                UnityEngine.Object.DestroyImmediate(comp);
    }

    private static void SetFloatSafe(Material mat, string property, float value)
    {
        if (mat != null && mat.HasProperty(property)) mat.SetFloat(property, value);
    }

    public void Dispose()
    {
        if (clockGo != null) { UnityEngine.Object.Destroy(clockGo); clockGo = null; }
        if (root != null) UnityEngine.Object.Destroy(root);
        foreach (var item in made) if (item != null) UnityEngine.Object.Destroy(item);
        made.Clear();
        foreach (var handle in handles) try { handle?.Dispose(); } catch (Exception) { }
        handles.Clear();
        lensCache.Clear();
        runeRingPixels = null;
        earlyFace = lateFace = null;
        runeDiskMat = glassMat = null;
        fallbackGlyph = null;
    }
}
