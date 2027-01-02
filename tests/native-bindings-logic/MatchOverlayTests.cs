namespace MatchOverlayBoundary;

internal static partial class MatchOverlayTests
{
    internal static void Run()
    {
        DisabledPortraitRootWithActiveSkinnedChildAndCaching();
        ScopedColliderFallbacksWithoutLegacyMesh();
        Console.WriteLine("PASS MatchOverlay ActorGuiRect: disabled portrait root -> active skinned child, scoped colliders, zero per-frame scans (#978)");
    }

    private static void DisabledPortraitRootWithActiveSkinnedChildAndCaching()
    {
        Screen.height = 1080;
        Camera.main = new Camera();
        CameraUtils.ByMask.Clear();

        var actorGo = new GameObject("LegendaryHeroActor");
        var portraitRoot = new GameObject("PortraitRoot",
            new MeshRenderer { enabled = false, bounds = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(10f, 10f, 10f)) });
        var skinnedBounds = new Bounds(new Vector3(4f, 0f, 2f), new Vector3(2f, 2f, 3f));
        var skinnedRenderer = new SkinnedMeshRenderer { enabled = true, bounds = skinnedBounds };
        var skinnedChild = portraitRoot.Add(new GameObject("UrsocRigMesh", skinnedRenderer));
        _ = skinnedChild;

        var actor = new Actor(actorGo)
        {
            LegacyMesh = null,
            m_portraitMesh = portraitRoot
        };

        // Frame 1: disabled MeshRenderer on m_portraitMesh root must NOT mask the enabled child SkinnedMeshRenderer.
        Rect first = ActorGuiRect(actor);
        Require(first.width > 0f && Math.Abs(first.xMin - 40f) < 0.01f,
            "disabled portrait root MeshRenderer must not mask enabled child SkinnedMeshRenderer (#978)");
        Require(portraitRoot.ChildRendererScans == 1, "initial lookup scans m_portraitMesh once");

        // Frames 2..4: cached SkinnedMeshRenderer is reused directly with zero per-frame hierarchy scans.
        for (int frame = 0; frame < 3; frame++)
        {
            Rect cached = ActorGuiRect(actor);
            Require(cached.Equals(first), "cached ActorGuiRect matches projected skinned bounds");
        }
        Require(portraitRoot.ChildRendererScans == 1, "cached renderer performs zero per-frame GetComponentsInChildren scans");

        // Custom-frame swap (ApplyCustomFrame replaces m_portraitMesh): invalidates cache and resolves new frame once.
        var swappedBounds = new Bounds(new Vector3(9f, 0f, 5f), new Vector3(3f, 2f, 3f));
        var swappedRoot = new GameObject("CustomFrameMesh", new MeshRenderer { enabled = true, bounds = swappedBounds });
        actor.m_portraitMesh = swappedRoot;
        Rect swapped = ActorGuiRect(actor);
        Require(Math.Abs(swapped.xMin - 90f) < 0.01f && swappedRoot.ChildRendererScans == 1,
            "m_portraitMesh replacement invalidates cache and resolves new custom frame mesh");
        _ = ActorGuiRect(actor);
        Require(swappedRoot.ChildRendererScans == 1, "swapped custom frame mesh stays cached on subsequent frames");
    }

    private static void ScopedColliderFallbacksWithoutLegacyMesh()
    {
        Screen.height = 1080;
        Camera.main = new Camera();
        CameraUtils.ByMask.Clear();

        // Legacy GetMeshRenderer() is null, so Actor.GetCollider() returns null (mirroring native Actor.GetCollider()).
        // An unrelated mid-board VFX child collider under actor.gameObject must NOT be picked up, while an enabled
        // Collider inside m_portraitMesh (and then actorRoot) IS resolved and cached without per-frame scans.
        var actorGo = new GameObject("AnimatedPaladinActor");
        actorGo.Add(new GameObject("MidBoardTrayVfx",
            new Collider { enabled = true, bounds = new Bounds(new Vector3(50f, 0f, 50f), new Vector3(20f, 20f, 20f)) }));

        var portraitCollider = new Collider { enabled = true, bounds = new Bounds(new Vector3(6f, 0f, 3f), new Vector3(2f, 2f, 2f)) };
        var portraitRoot = new GameObject("PortraitHitboxRoot",
            new MeshRenderer { enabled = false, bounds = new Bounds(Vector3.zero, Vector3.one) });
        portraitRoot.Add(new GameObject("PortraitHitboxChild", portraitCollider));

        var rootCollider = new Collider { enabled = true, bounds = new Bounds(new Vector3(12f, 0f, 3f), new Vector3(2f, 2f, 2f)) };
        var actorRootGo = new GameObject("ActorRootObject", rootCollider);

        var actor = new Actor(actorGo)
        {
            LegacyMesh = null,
            RootObject = actorRootGo,
            m_portraitMesh = portraitRoot
        };
        Require(actor.GetCollider() == null, "native Actor.GetCollider() is null when GetMeshRenderer() is null");

        Rect fromPortraitCollider = ActorGuiRect(actor);
        Require(Math.Abs(fromPortraitCollider.xMin - 60f) < 0.01f,
            "scoped portrait descendant Collider resolves when legacy GetMeshRenderer()/GetCollider() are null (#978)");
        int scansAfterFirst = portraitRoot.ChildRendererScans + portraitRoot.ChildColliderScans;
        _ = ActorGuiRect(actor);
        _ = ActorGuiRect(actor);
        Require(portraitRoot.ChildRendererScans + portraitRoot.ChildColliderScans == scansAfterFirst,
            "collider-only portrait locks cache so subsequent frames perform zero scans");

        // Disable portrait collider -> falls back to direct Collider on actor.GetRootObject(), still ignoring MidBoardTrayVfx child!
        portraitCollider.enabled = false;
        Rect fromRootCollider = ActorGuiRect(actor);
        Require(Math.Abs(fromRootCollider.xMin - 120f) < 0.01f,
            "disabled portrait collider falls back to direct RootObject collider without absorbing mid-board child VFX colliders");

        rootCollider.enabled = false;
        Require(ActorGuiRect(actor).width == 0f,
            "when all portrait/root renderers and scoped colliders are disabled, mid-board VFX child collider is still ignored");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static class Screen
    {
        internal static int height = 1080;
    }

    private sealed class Camera
    {
        internal static Camera main;
    }

    private static class CameraUtils
    {
        internal static readonly Dictionary<int, Camera> ByMask = new();
        internal static Camera FindFirstByLayerMask(int mask) => ByMask.TryGetValue(mask, out var cam) ? cam : null;
    }

    private static class DeckLayout
    {
        internal static Rect Project(Bounds bounds, Camera view) =>
            view == null ? Rect.zero : new Rect(bounds.center.x * 10f, bounds.center.z * 10f, bounds.size.x * 10f, bounds.size.z * 10f);
    }

    internal readonly struct Vector3(float x, float y, float z)
    {
        internal static readonly Vector3 zero = new(0f, 0f, 0f);
        internal static readonly Vector3 one = new(1f, 1f, 1f);
        internal readonly float x = x, y = y, z = z;
        internal float sqrMagnitude => x * x + y * y + z * z;
    }

    internal readonly struct Bounds(Vector3 center, Vector3 size)
    {
        internal readonly Vector3 center = center;
        internal readonly Vector3 size = size;
    }

    internal readonly struct Rect(float x, float y, float width, float height) : IEquatable<Rect>
    {
        internal static readonly Rect zero = new(0f, 0f, 0f, 0f);
        internal readonly float x = x, y = y, width = width, height = height;
        internal float xMin => x;
        internal float yMax => y + height;
        public bool Equals(Rect other) => x == other.x && y == other.y && width == other.width && height == other.height;
    }

    internal abstract class Component
    {
        internal GameObject gameObject;
    }

    internal class Renderer : Component
    {
        internal bool enabled = true;
        internal Bounds bounds;
    }

    internal sealed class MeshRenderer : Renderer;
    internal sealed class SkinnedMeshRenderer : Renderer;

    internal sealed class Collider : Component
    {
        internal bool enabled = true;
        internal Bounds bounds;
    }

    internal sealed class GameObject
    {
        internal readonly string Name;
        internal bool activeInHierarchy = true;
        internal int layer = 0;
        internal int ChildRendererScans, ChildColliderScans;
        private readonly List<Component> components = new();
        private readonly List<GameObject> children = new();

        internal GameObject(string name, params Component[] initial)
        {
            Name = name;
            foreach (var c in initial)
            {
                c.gameObject = this;
                components.Add(c);
            }
        }

        internal GameObject Add(GameObject child)
        {
            children.Add(child);
            return child;
        }

        internal T GetComponent<T>() where T : Component => components.OfType<T>().FirstOrDefault();

        internal void GetComponentsInChildren<T>(bool includeInactive, List<T> results) where T : Component
        {
            if (typeof(T) == typeof(Renderer)) ChildRendererScans++;
            else if (typeof(T) == typeof(Collider)) ChildColliderScans++;
            results.Clear();
            Collect(this, includeInactive, results);
        }

        private static void Collect<T>(GameObject current, bool includeInactive, List<T> results) where T : Component
        {
            if (current == null || (!includeInactive && !current.activeInHierarchy)) return;
            foreach (var c in current.components)
                if (c is T match) results.Add(match);
            foreach (var child in current.children)
                Collect(child, includeInactive, results);
        }
    }

    internal sealed class Actor
    {
        internal readonly GameObject gameObject;
        internal GameObject RootObject;
        internal MeshRenderer LegacyMesh, PortraitDiamondMesh = null;
        internal GameObject m_portraitMeshRTT = null, m_portraitMesh, m_cardMesh = null;

        internal Actor(GameObject go) { gameObject = go; }

        internal MeshRenderer GetMeshRenderer(bool getPortrait = false) => getPortrait ? PortraitDiamondMesh : LegacyMesh;
        internal GameObject GetRootObject() => RootObject;
        // Mirrors native Actor.GetCollider(): returns null whenever GetMeshRenderer() is null.
        internal Collider GetCollider() => GetMeshRenderer()?.gameObject.GetComponent<Collider>();
    }
}
