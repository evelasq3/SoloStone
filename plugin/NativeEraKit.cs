using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

internal sealed class EraKit : IDisposable
{
    internal const string ClickSound = "Hub_Click.prefab:cc2cf2b5507827149b13d12210c0f323";
    internal const string HoverSound = "Hub_Mouseover.prefab:40130da7b734190479c527d6bca1a4a8";
    internal const string ShowSound = "Expand_Up.prefab:775d97ea42498c044897f396362b9db3";
    internal const string HideSound = "Shrink_Down_Quicker.prefab:2fe963b171811ca4b8d544fa53e3330c";
    private const int SharpLayer = 19, UnusedLayer = 16;   // 16: "Unused16" in the client's own layer list

    internal static readonly Color TitleColor = new Color(1f, .93f, .74f), HeaderColor = new Color(.98f, .8f, .38f), BodyColor = new Color(.93f, .9f, .83f);

    private static readonly FieldInfo ButtonText = AccessTools.Field(typeof(UIBButton), "m_ButtonText");
    private static readonly Type TextType = ProfileFormKit.TextType;
    private static GameObject templates;
    private static UIBButton buttonTemplate;
    private static MethodInfo playSound;
    private static bool soundBroken;

    internal GameObject Root { get; private set; }
    internal Camera Camera { get; private set; }
    internal int Layer { get; private set; }
    private float depth, step;
    private bool barHidden;
    private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

    internal static EraKit OnDrawer(Camera camera, int layer, Vector3 anchor)
    {
        var kit = new EraKit { Camera = camera, Layer = layer, depth = anchor.z };
        kit.step = kit.WorldPerPixel;
        kit.depth -= 2 * kit.step;
        kit.Root = new GameObject("SoloStoneHomeEra") { layer = layer };
        kit.Root.transform.SetPositionAndRotation(kit.World(anchor.x, anchor.y, 0), camera.transform.rotation);
        return kit;
    }

    internal static EraKit Create(string name)
    {
        var kit = new EraKit();
        try
        {
            kit.Camera = CameraUtils.FindFirstByLayerMask(1 << SharpLayer) ?? throw new InvalidOperationException("no UI camera for the era screens");
            kit.Layer = SharpLayer;
            kit.MakeRoot(name);
            GameObject blocker = CameraUtils.CreateInputBlocker(kit.Camera, name + "InputBlocker", kit.Root.transform, kit.Root.transform, kit.step * 50);
            blocker.layer = kit.Layer;
            blocker.AddComponent<PegUIElement>();
            kit.Scrim();
            kit.HideBar();
            return kit;
        }
        catch
        {
            kit.Dispose();
            throw;
        }
    }

    internal static EraKit CreateOnTop(string name)
    {
        var kit = new EraKit();
        try
        {
            Camera like = CameraUtils.FindFirstByLayerMask(1 << SharpLayer) ?? throw new InvalidOperationException("no UI camera for the restart screen");
            var holder = new GameObject(name + "Camera") { layer = UnusedLayer };
            kit.made.Add(holder);
            var camera = holder.AddComponent<Camera>();
            camera.CopyFrom(like);
            camera.targetTexture = null;
            camera.rect = new Rect(0, 0, 1, 1);
            camera.cullingMask = 1 << UnusedLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.depth = 1000;
            camera.enabled = true;
            kit.Camera = camera;
            kit.Layer = UnusedLayer;
            kit.MakeRoot(name);
            return kit;
        }
        catch
        {
            kit.Dispose();
            throw;
        }
    }

    private void MakeRoot(string name)
    {
        float near = Camera.nearClipPlane, far = Camera.farClipPlane;
        depth = near + (far - near) * .2f;
        step = (far - near) * .002f;
        Root = new GameObject(name) { layer = Layer };
        Root.transform.SetPositionAndRotation(World(Screen.width / 2f, Screen.height / 2f, 0), Camera.transform.rotation);
        Root.AddComponent<EraLifter>();
    }

    public void Dispose()
    {
        if (barHidden) { try { BnetBar.Get()?.ToggleActive(true); } catch (Exception) { } barHidden = false; }
        foreach (var item in made) if (item != null) UnityEngine.Object.Destroy(item);
        made.Clear();
        if (Root != null) UnityEngine.Object.Destroy(Root);
        Root = null;
    }

    // Along the sight line: the camera has perspective, so a part moved straight forward drifts and changes size.
    internal Vector3 World(float x, float y, float z) => Camera.ScreenToWorldPoint(new Vector3(x, y, depth - z * step));

    internal float WorldPerPixel => Vector3.Distance(Camera.ScreenToWorldPoint(new Vector3(0, 0, depth)), Camera.ScreenToWorldPoint(new Vector3(100, 0, depth))) / 100f;

    internal Vector3 Center(EraRect rect, float z) => World(rect.CenterX, rect.CenterY, z);

    internal GameObject Group(string name, Transform parent = null)
    {
        var group = new GameObject(name) { layer = Layer };
        group.transform.SetParent(parent ?? Root.transform, false);
        group.transform.position = Root.transform.position;
        group.transform.rotation = Root.transform.rotation;
        return group;
    }

    // The Battle.net bar draws above every camera.
    private void HideBar()
    {
        try
        {
            var bar = BnetBar.Get();
            if (bar == null || !bar.gameObject.activeSelf) return;
            bar.ToggleActive(false);
            barHidden = true;
        }
        catch (Exception) { barHidden = false; }
    }

    // The Hub's own transparent parts sort up to 71.
    internal const int Order = 1000, Content = Order + 10;

    private void Scrim()
    {
        var full = new EraRect(-Screen.width * .25f, -Screen.height * .25f, Screen.width * 1.5f, Screen.height * 1.5f);
        var scrim = Sprite("Scrim", Texture2D.whiteTexture, full, -4, false, Root.transform);
        scrim.color = new Color(.035f, .025f, .016f, 1f);
        scrim.sortingOrder = Order;
        var glow = Sprite("Vignette", Glow(256, 256, new Color(.28f, .19f, .11f, .5f)), new EraRect(Screen.width * .15f, Screen.height * .1f, Screen.width * .7f, Screen.height * .8f), -3.5f, false, Root.transform);
        glow.sortingOrder = Order + 1;
    }

    private static readonly Dictionary<string, Texture2D> Drawn = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

    private static Texture2D Cached(string key, int width, int height, Func<int, int, Color32> pixel)
    {
        if (Drawn.TryGetValue(key, out var known) && known != null) return known;
        width = Math.Max(2, width); height = Math.Max(2, height);
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "SoloStone " + key, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) pixels[y * width + x] = pixel(x, y);
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Drawn[key] = texture;
        return texture;
    }

    internal static Texture2D Disc(int size, Color light, Color dark, Color rim)
    {
        string key = "disc " + size + " " + light + dark + rim;
        return Cached(key, size, size, (x, y) =>
        {
            float cx = size * .42f, cy = size * .62f, r = size / 2f;
            float d = (float)Math.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
            if (d > r) return new Color32(0, 0, 0, 0);
            float shade = Mathf.Clamp01((float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r);
            Color color = d > r - Math.Max(1.5f, size * .06f) ? rim : Color.Lerp(light, dark, shade);
            color.a *= Mathf.Clamp01(r - d);
            return color;
        });
    }

    internal static Texture2D Glow(int width, int height, Color color)
    {
        string key = "glow " + width + "x" + height + " " + color;
        return Cached(key, width, height, (x, y) =>
        {
            float dx = (x + .5f) / width * 2 - 1, dy = (y + .5f) / height * 2 - 1;
            float d = Mathf.Clamp01((float)Math.Sqrt(dx * dx + dy * dy));
            var c = color;
            c.a *= (1 - d) * (1 - d);
            return c;
        });
    }

    internal SpriteRenderer Sprite(string name, Texture2D texture, EraRect rect, float z, bool fit, Transform parent, Rect? source = null)
    {
        var node = new GameObject(name) { layer = Layer };
        node.transform.SetParent(parent ?? Root.transform, false);
        node.transform.rotation = Camera.transform.rotation;
        var area = source ?? new Rect(0, 0, texture.width, texture.height);
        var sprite = UnityEngine.Sprite.Create(texture, area, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        made.Add(sprite);
        var renderer = node.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        float perPixel = Vector3.Distance(World(0, 0, z), World(100, 0, z)) / 100f;
        float w = rect.Width * perPixel, h = rect.Height * perPixel, nativeW = area.width / 100f, nativeH = area.height / 100f;
        if (fit) { float scale = Math.Min(w / nativeW, h / nativeH); node.transform.localScale = new Vector3(scale, scale, 1f); }
        else node.transform.localScale = new Vector3(w / nativeW, h / nativeH, 1f);
        node.transform.position = Center(rect, z);
        renderer.sortingOrder = Content;
        return renderer;
    }

    internal PegUIElement Hit(GameObject node, EraRect rect)
    {
        var box = node.AddComponent<BoxCollider>();
        Vector3 scale = node.transform.lossyScale;
        box.size = new Vector3(rect.Width * WorldPerPixel / Math.Max(1e-5f, Math.Abs(scale.x)), rect.Height * WorldPerPixel / Math.Max(1e-5f, Math.Abs(scale.y)), step);
        return node.AddComponent<PegUIElement>();
    }

    private static UIBButton Template()
    {
        if (buttonTemplate != null) return buttonTemplate;
        if (templates == null)
        {
            templates = new GameObject("SoloStoneEraTemplates");
            templates.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(templates);
        }
        GameObject def = null;
        // Loading a prefab this client lacks may never answer.
        if (!NativeEraLogos.Available(NativeHelpUI.MenuDefPrefab)) throw new InvalidOperationException("native menu prefab unavailable: " + NativeHelpUI.MenuDefPrefab);
        try
        {
            def = GameUtils.InstantiateGameObject(NativeHelpUI.MenuDefPrefab) as GameObject;
            UIBButton source = def != null ? def.GetComponent<ButtonListMenuDef>()?.m_templateButton : null;
            if (source == null) throw new InvalidOperationException("native menu button template unavailable");
            buttonTemplate = UnityEngine.Object.Instantiate(source, templates.transform);
            buttonTemplate.name = "SoloStoneEraButton";
            return buttonTemplate;
        }
        finally { if (def != null) UnityEngine.Object.Destroy(def); }
    }

    internal Component Text(string name, string value, EraRect rect, float z, Color color, bool wrap, float linePixels, Transform parent = null,
        bool top = false, bool plain = false)
    {
        var label = ButtonText?.GetValue(Template()) as Component ?? throw new InvalidOperationException("native button label unavailable");
        var node = UnityEngine.Object.Instantiate(label.gameObject, parent ?? Root.transform, false);
        node.name = name;
        node.SetActive(true);
        ProfileFormKit.SetLayer(node, Layer);
        node.transform.localScale = Vector3.one;
        node.transform.rotation = Camera.transform.rotation;
        node.transform.position = Center(rect, z);
        var text = node.GetComponent(TextType) ?? throw new InvalidOperationException("cloned label has no UberText");
        Set(text, "GameStringLookup", false);
        Set(text, "RichText", false);
        if (plain)
        {
            Set(text, "Outline", false);
            Set(text, "Shadow", false);
        }
        Set(text, "Alignment", Enum.ToObject(AccessTools.Property(TextType, "Alignment").PropertyType, 1));                  // Center
        Set(text, "Anchor", Enum.ToObject(AccessTools.Property(TextType, "Anchor").PropertyType, top ? 0 : 1));          // Upper | Middle
        ProfileFormKit.SetColor(text, color);
        if (plain) Set(text, "FontSize", Mathf.Clamp(Mathf.CeilToInt(linePixels * 1.5f), 35, 120));
        Size(text, linePixels);
        float wpp = Vector3.Distance(World(0, 0, z), World(100, 0, z)) / 100f;
        Vector3 scale = node.transform.lossyScale;
        Set(text, "Width", rect.Width * wpp / Math.Max(1e-5f, Math.Abs(scale.x)));
        Set(text, "Height", rect.Height * wpp / Math.Max(1e-5f, Math.Abs(scale.y)));
        Set(text, "WordWrap", wrap);
        Set(text, "ResizeToFit", true);
        ProfileFormKit.SetText(text, value);
        ProfileFormKit.UpdateNow(text);
        Lift(node);
        return text;
    }

    // UberText's CharacterSize is in local units times a font modifier the plugin cannot read, so one line is measured.
    private void Size(Component text, float linePixels)
    {
        var size = AccessTools.Property(TextType, "CharacterSize");
        if (size == null) return;
        Set(text, "WordWrap", false);
        Set(text, "ResizeToFit", false);
        Set(text, "Width", 1e4f);
        Set(text, "Height", 1e4f);
        ProfileFormKit.SetText(text, "Hg");
        float current = (float)size.GetValue(text, null);
        ProfileFormKit.UpdateNow(text);
        float measured = 0;
        // The drawn line: the text mesh's renderer bounds, not UberText.GetTextBounds, which reads
        // about 1 px for "Hg".
        var bounds = ProfileFormKit.RenderedBounds(text, true);
        if (bounds.HasValue)
        {
            var screen = ProfileFormKit.ScreenRect(bounds.Value, Camera);
            if (screen.HasValue) measured = screen.Value.height;
        }
        if (measured <= 1f) return;
        float target = current * linePixels / measured;
        if (float.IsNaN(target) || target <= 0) return;
        Set(text, "MinCharacterSize", .001f);
        size.SetValue(text, target, null);
        Set(text, "MinCharacterSize", target * .35f);
    }

    internal static void SetTextAlpha(Component text, float alpha) => Set(text, "TextAlpha", alpha);
    internal static void SetTextColor(Component text, Color color) => ProfileFormKit.SetColor(text, color);
    internal static void SetText(Component text, string value) => ProfileFormKit.SetText(text, value);

    private static void Set(Component text, string property, object value)
    {
        var member = text == null ? null : AccessTools.Property(text.GetType(), property);
        if (member != null && member.CanWrite) member.SetValue(text, value, null);
    }

    internal UIBButton Button(string name, string label, EraRect rect, float z, Action release, Transform parent = null)
    {
        var clone = UnityEngine.Object.Instantiate(Template(), parent ?? Root.transform, false);
        clone.name = name;
        clone.gameObject.SetActive(true);
        clone.ClearEventListeners();
        clone.SetText(label);
        Place(clone.gameObject, ButtonText?.GetValue(clone) as Component, rect, z);
        clone.SetEnabled(true);
        clone.AddEventListener(UIEventType.RELEASE, _ => { Play(ClickSound); release(); });
        return clone;
    }

    private void Place(GameObject root, Component face, EraRect rect, float z)
    {
        ProfileFormKit.SetLayer(root, Layer);
        Lift(root);
        Quaternion faceInRoot = face != null ? Quaternion.Inverse(root.transform.rotation) * face.transform.rotation : Quaternion.identity;
        root.transform.rotation = Camera.transform.rotation * Quaternion.Inverse(faceInRoot);
        root.transform.position = Center(rect, z);
        Rect? drawn = ScreenRect(root);
        if (drawn.HasValue && drawn.Value.height > 1f)
        {
            float scale = Math.Min(rect.Height / drawn.Value.height, rect.Width / Math.Max(1f, drawn.Value.width));
            root.transform.localScale *= scale;
            drawn = ScreenRect(root);
            if (drawn.HasValue) root.transform.position += World(rect.CenterX, rect.CenterY, z) - World(drawn.Value.center.x, drawn.Value.center.y, z);
        }
    }

    internal static void Dim(UIBButton button, bool dim)
    {
        if (button == null) return;
        if (ButtonText?.GetValue(button) is Component label) SetTextAlpha(label, dim ? .45f : 1f);
    }

    // UberText remakes its mesh renderer when it lays out, with its sorting back at 0.
    internal static void Lift(GameObject root)
    {
        foreach (var part in root.GetComponentsInChildren<Renderer>(true))
            // Equal orders sort by distance from the camera, which puts off-centre text behind.
            if (part.sortingOrder < Order) part.sortingOrder += part is SpriteRenderer ? Content : Content + 10;
    }

    internal (float Back, float Front) Reach(GameObject root)
    {
        float back = float.MaxValue, front = float.MinValue;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled || renderer.GetType().Name == "ParticleSystemRenderer" || renderer.bounds.size.sqrMagnitude <= 0) continue;
            Vector3 forward = Camera.transform.forward, extents = renderer.bounds.extents;
            float middle = Vector3.Dot(renderer.bounds.center - Camera.transform.position, forward);
            float half = Math.Abs(forward.x) * extents.x + Math.Abs(forward.y) * extents.y + Math.Abs(forward.z) * extents.z;
            back = Math.Min(back, (depth - middle - half) / step);
            front = Math.Max(front, (depth - middle + half) / step);
        }
        return front < back ? (0f, 0f) : (back, front);
    }

    private Rect? ScreenRect(GameObject root)
    {
        Bounds? all = null;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled || renderer.bounds.size.sqrMagnitude <= 0) continue;
            if (!all.HasValue) all = renderer.bounds;
            else { var b = all.Value; b.Encapsulate(renderer.bounds); all = b; }
        }
        return all.HasValue ? ProfileFormKit.ScreenRect(all.Value, Camera) : null;
    }

    internal static void Play(string sound)
    {
        if (soundBroken) return;
        try
        {
            var manager = SoundManager.Get();
            if (manager == null) return;
            if (playSound == null) playSound = SoundMethod("LoadAndPlay", 1);
            playSound.Invoke(manager, new[] { Activator.CreateInstance(playSound.GetParameters()[0].ParameterType, sound) });
        }
        catch (Exception) { soundBroken = true; }
    }

    private static MethodInfo SoundMethod(string name, int parameters) => typeof(SoundManager).GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .First(method => method.Name == name && method.GetParameters().Length == parameters
            && (name != "LoadAndPlay" || method.GetParameters()[0].ParameterType.Name == "AssetReference"));

    private static MethodInfo playTracked, stopSound;
    private static object onlySource;
    private static int onlyTurn;
    private static bool onlyBroken;

    internal static void PlayOnly(string sound)
    {
        if (soundBroken) return;
        if (onlyBroken) { Play(sound); return; }
        try
        {
            var manager = SoundManager.Get();
            if (manager == null) return;
            if (stopSound == null) stopSound = SoundMethod("Stop", 1);
            if (playTracked == null) playTracked = SoundMethod("LoadAndPlay", 4);
            StopOnly(manager);
            var parameters = playTracked.GetParameters();
            var started = Delegate.CreateDelegate(parameters[3].ParameterType, new OnlySound { Turn = ++onlyTurn },
                typeof(OnlySound).GetMethod(nameof(OnlySound.Started), BindingFlags.NonPublic | BindingFlags.Instance));
            playTracked.Invoke(manager, new[] { Activator.CreateInstance(parameters[0].ParameterType, sound), null, 1f, started });
        }
        catch (Exception) { onlyBroken = true; Play(sound); }
    }

    private static void StopOnly(SoundManager manager)
    {
        object source = onlySource;
        onlySource = null;
        // A finished sound's source is destroyed by the client; Stop ignores one that is no longer playing.
        if (source is UnityEngine.Object live && live != null) stopSound.Invoke(manager, new[] { source });
    }

    private sealed class OnlySound
    {
        internal int Turn;

        internal void Started(object source, object data)
        {
            try
            {
                var manager = SoundManager.Get();
                if (manager == null || source == null) return;
                if (Turn == onlyTurn) onlySource = source;
                else stopSound.Invoke(manager, new[] { source });
            }
            catch (Exception) { onlyBroken = true; }
        }
    }

    private static MethodInfo scaleTo;

    internal static void ScaleTo(GameObject target, Vector3 scale, float time)
    {
        try
        {
            scaleTo = scaleTo ?? GameTypes.ByName("iTween")?.GetMethod("ScaleTo", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(GameObject), typeof(Vector3), typeof(float) }, null);
            if (scaleTo != null) { scaleTo.Invoke(null, new object[] { target, scale, time }); return; }
        }
        catch (Exception) { }
        target.transform.localScale = scale;
    }
}

internal sealed class EraLifter : MonoBehaviour
{
    private void LateUpdate() => EraKit.Lift(gameObject);
}

internal sealed class EraArtShelf
{
    private readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
    private readonly List<IDisposable> handles = new List<IDisposable>();
    private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
    private readonly Action<string> warn;

    internal EraArtShelf(Action<string> warn) { this.warn = warn; }

    internal bool Lacks => loaded.Values.Any(art => art == null);

    private Texture2D Texture(string reference)
    {
        if (loaded.TryGetValue(reference, out var known)) return known;
        Texture2D texture = null;
        try { texture = NativeEraLogos.LoadAssetTexture(reference, handles, made); }
        catch (Exception error) { warn("art " + reference + ": " + error.Message); }
        if (texture == null) warn("art unavailable: " + reference);
        loaded[reference] = texture;
        return texture;
    }

    internal SpriteRenderer Sprite(EraKit surface, string name, EraArt art, EraRect rect, float z, Transform parent)
    {
        var texture = Texture(art.Texture);
        if (texture == null) return null;
        float x = art.X * texture.width, y = (1f - art.Y - art.Height) * texture.height;
        var source = new Rect(Mathf.Max(0f, x), Mathf.Max(0f, y), art.Width * texture.width, art.Height * texture.height);
        source.width = Mathf.Min(source.width, texture.width - source.x);
        source.height = Mathf.Min(source.height, texture.height - source.y);
        var sprite = surface.Sprite(name, texture, rect, z, false, parent, source);
        return sprite;
    }

    internal void Clear()
    {
        foreach (var handle in handles) try { handle?.Dispose(); } catch (Exception) { }
        foreach (var item in made) if (item != null) UnityEngine.Object.Destroy(item);
        handles.Clear(); made.Clear(); loaded.Clear();
    }
}
