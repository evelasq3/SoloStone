using System;
using System.Threading.Tasks;
using Hearthstone.UI;
using UnityEngine;

internal static class NativeHomeEra
{
    private static EraKit surface;
    private static Task<HistoryEntry> era;
    private static EraLogo logo;
    private static bool failed;
    private static (Transform, int, int) built;
    private static BoxCollider hitbox;
    internal static bool ReserveSlot => !failed && EraSwitch.Enabled && !UniversalInputManager.UsePhoneUI;

    internal static void Update(bool home, Func<bool> interactive, Func<bool> ready)
    {
        try
        {
            if (!home)
            {
                // Play can release Box.Get() before the old drawer finishes closing.
                // Its hierarchy owns visibility through the last frame of the slide.
                if (surface != null && surface.Root == null) Clear();
                if (hitbox != null && hitbox.enabled) hitbox.enabled = false;
                return;
            }
            var box = Box.Get();
            NativeHomeUI.EraSlot = ReserveSlot;
            var anchor = NativeHomeUI.EraAnchor(box);
            if (anchor == null || box.m_CollectionButton == null)
            {
                Clear();
                return;
            }
            var key = (anchor, Screen.width, Screen.height);
            if (surface?.Root == null || !built.Equals(key))
            {
                if (era == null)
                {
                    string active = EraHistory.Active;
                    era = Task.Run(() => EraHistory.Entry(active));
                }
                if (!era.IsCompleted) return;
                Clear();
                var scale = anchor.lossyScale;
                if (scale.x == 0 || scale.y == 0 || scale.z == 0) return;
                var packs = box.m_OpenPacksButton;
                var view = NativeUiTree.CameraOf(packs.gameObject);
                if (view == null) return;
                var right = view.WorldToScreenPoint(box.m_CollectionButton.transform.position);
                var previous = view.WorldToScreenPoint(packs.transform.position);
                float spacing = right.x - previous.x;
                if (previous.z <= view.nearClipPlane || spacing < 1f) return;
                var center = new Vector3(previous.x - spacing, previous.y, previous.z);
                Build(view, packs.gameObject.layer, center, spacing, () => interactive() && ready(), era.GetAwaiter().GetResult());
                surface.Root.transform.SetParent(anchor, true);
                built = key;
            }
            bool show = !NativeEraPicker.Visible;
            if (surface.Root.activeSelf != show) surface.Root.SetActive(show);
            bool input = show && interactive();
            if (hitbox.enabled != input) hitbox.enabled = input;
        }
        catch (Exception error)
        {
            Clear();
            failed = true;
            NativeHomeUI.EraSlot = false;
            NativeProfileSelector.Log("ERA_HOME " + error.Message);
        }
    }

    private static void Clear()
    {
        if (surface?.Root != null) surface.Root.SetActive(false);
        surface?.Dispose();
        hitbox = null;
        surface = null;
        built = default;
    }

    private static void Build(Camera view, int layer, Vector3 center, float step, Func<bool> ready, HistoryEntry entry)
    {
        if (logo?.Main == null)
        {
            logo?.Dispose();
            logo = NativeEraLogos.Load(entry.BoosterId);
        }
        float x = center.x, y = center.y;
        surface = EraKit.OnDrawer(view, layer, center);
        float d = .69f * step;
        var rect = new EraRect(x - d / 2, y - d / 2, d, d);
        var node = surface.Group("ChooseEra");
        node.transform.position = surface.Center(rect, 0);
        float width = .92f * step;
        var art = new EraRect(x - width / 2, y - d / 2, width, d);
        var glow = surface.Sprite("Hover", EraKit.Glow(96, 96, new Color(.1f, .76f, 1, .95f)),
            new EraRect(x - .68f*width, y - .68f*d, 1.36f*width, 1.36f*d), 0, false, node.transform);
        glow.sortingOrder--;
        glow.enabled = false;
        if (logo?.Main != null)
            surface.Sprite("Logo", logo.Main, art, 1, true, node.transform, logo.Content);
        else
            surface.Text("Name", entry.Name, art, 1, EraKit.TitleColor, true, .17f*step, node.transform);
        surface.Text("Action", EraPickerText.ChooseEraLabel,
            new EraRect(x - .48f*step, y - .58f*step, .96f*step, .17f*step), 2,
            Color.white, false, .125f*step, plain: true);
        var hit = surface.Hit(node, rect);
        hitbox = node.GetComponent<BoxCollider>();
        var size = hitbox.size;
        float extra = (.58f * step - d / 2) * surface.WorldPerPixel;
        hitbox.center = new Vector3(0, -extra / 2, 0);
        hitbox.size = new Vector3(.96f * step * surface.WorldPerPixel, size.y + extra, size.z);
        hit.AddEventListener(UIEventType.ROLLOVER, _ => {
            glow.enabled = true;
            EraKit.ScaleTo(node, Vector3.one * 1.07f, .10f);
            EraKit.PlayOnly(EraKit.HoverSound);
        });
        hit.AddEventListener(UIEventType.ROLLOUT, _ => {
            glow.enabled = false;
            EraKit.ScaleTo(node, Vector3.one, .10f);
        });
        hit.AddEventListener(UIEventType.PRESS, _ => EraKit.ScaleTo(node, Vector3.one * .95f, .06f));
        hit.AddEventListener(UIEventType.RELEASE, _ => {
            glow.enabled = false;
            node.transform.localScale = Vector3.one;
            if (ReserveSlot && ready())
            {
                EraKit.PlayOnly(EraKit.ClickSound);
                // Input may arrive after our Update. Cover the same frame as the picker.
                var root = surface.Root;
                root.SetActive(false);
                void Restore() { if (root != null) root.SetActive(true); }
                if (!NativeEraPicker.Open(Restore)) Restore();
            }
        });
    }
}
