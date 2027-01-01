using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using SabberStoneCore.Loader;
using UnityEngine;

internal static class NativeEraPicker
{
    private enum Phase { Idle, Picker, Confirm, Choosing, Relaunching }

    private sealed class Tile
    {
        internal int Index;
        internal HistoryEntry Entry;
        internal bool Companion, Loaded;
        internal GameObject Node;
        internal SpriteRenderer Logo;
        internal Component Name;
        internal float GrowT, DimT;
    }

    private sealed class PatchTag
    {
        internal int Index;
        internal SpriteRenderer Frame;
        internal Component Label;
        internal bool Hovered;
    }

    private const string ConfirmPopupId = "LOCAL_SOLOSTONE_ERA_CONFIRM";
    private const float HoverTime = .15f, DimTo = .45f, WheelTurnCooldown = .16f, ConfirmGoneAfter = 4f;
    private static readonly Color InkColor = new Color(.21f, .13f, .06f, 1f);

    private static ManualLogSource log;
    private static bool disabled;
    private static Action onClose;
    private static Action<string> chosen;
    private static Phase phase;
    private static EraKit kit;
    private static readonly Dictionary<(int, bool), EraLogo> Logos = new Dictionary<(int, bool), EraLogo>();
    private static readonly EraArtShelf Art = new EraArtShelf(message => log?.LogWarning("ERA_PICKER " + message));

    private static List<EraYearChapter> chapters;
    private static int chapterIndex, patchIndex;
    private static HistoryEntry selected;
    private static EraYearWheelLayout layout;
    private static NativeYearWheel wheel;
    private static GameObject group, chapterGroup, detailGroup, prevArrow, nextArrow;
    private static SpriteRenderer selectGlow;
    private static Component yearBanner;
    private static UIBButton ctaButton;
    private static Tile hovered;
    private static (int Width, int Height) planned;
    private static float lastWheelTurnAt, confirmGoneSince;
    private static readonly List<Tile> Tiles = new List<Tile>();
    private static readonly List<PatchTag> Tags = new List<PatchTag>();

    private static EraYearChapter Chapter => chapters[chapterIndex];
    private static CampaignFormat Patch => selected.Patches[patchIndex];
    private static bool CompanionSelected => selected.IncludesCompanion(patchIndex);
    private static bool IsCurrent => chosen == null && Patch.Id == EraHistory.Active;
    private static string SelectLabel => chosen != null ? EraPickerText.BeginLabel : IsCurrent ? EraPickerText.CurrentLabel : EraPickerText.SwitchLabel;
    private static string StartPatch => chosen != null ? EraHistory.Today : EraHistory.Active;

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        NativeEraLogos.Initialize(logger);
    }

    internal static bool Visible => phase != Phase.Idle || EraSwitch.Moving;

    internal static bool OwnsInput(PegUIElement element) => phase != Phase.Idle && kit?.Root != null && element.transform.IsChildOf(kit.Root.transform);

    internal static bool SwallowEscape()
    {
        if (!Visible || phase == Phase.Confirm || DialogManager.Get()?.ShowingDialog() == true) return false;
        if (phase == Phase.Picker) CloseAll();
        return true;
    }

    internal static bool Open(Action closed)
    {
        if (!EraSwitch.Enabled || NativeQuestNotice.Active) return false;
        return Show(closed);
    }

    internal static bool Failed => disabled;

    internal static bool Choose(Action<string> picked, Action closed)
    {
        if (disabled || Visible) return false;
        chosen = picked;
        return Show(closed);
    }

    private static bool Show(Action closed)
    {
        if (disabled || Visible) return false;
        try
        {
            chapters = EraYearWheel.BuildChapters(EraHistory.Entries);
            selected = EraHistory.Entry(StartPatch);
            chapterIndex = chapters.FindIndex(chapter => chapter.Entries.Contains(selected));
            patchIndex = PatchIndex(StartPatch);
            kit = EraKit.Create("SoloStoneEraPicker");
            EraKit.Play(EraKit.ShowSound);
            BuildShell();
            phase = Phase.Picker;
            onClose = closed;
            log?.LogInfo("ERA_PICKER open clock=" + !wheel.UsingFallback);
            return true;
        }
        catch (Exception error) { Fail(error); return false; }
    }

    internal static void Update()
    {
        if (phase == Phase.Idle || phase == Phase.Relaunching) return;
        try
        {
            if (kit?.Root == null || NativeProfileSelector.InMatch) { CloseAll(); return; }
            Tick();
            bool dialog = DialogManager.Get()?.ShowingDialog() == true;
            if (phase == Phase.Choosing && !dialog) Move();
            else if (phase == Phase.Confirm)
            {
                // The client can drop a dialog without an answer.
                if (dialog) confirmGoneSince = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - confirmGoneSince > ConfirmGoneAfter) phase = Phase.Picker;
            }
        }
        catch (Exception error) { Fail(error); }
    }

    internal static bool ShowRestarting(string formatId)
    {
        if (phase == Phase.Relaunching) return true;
        try
        {
            onClose = null;
            CloseAll();
            kit = EraKit.CreateOnTop("SoloStoneRestart");
            phase = Phase.Relaunching;
            DrawRestart(EraHistory.Entry(formatId));
            return true;
        }
        catch (Exception error)
        {
            log?.LogWarning("ERA_PICKER restart screen unavailable: " + error);
            CloseAll();
            return false;
        }
    }

    internal static void CloseRestarting()
    {
        if (phase == Phase.Relaunching) CloseAll();
    }

    private static void DrawRestart(HistoryEntry entry)
    {
        var plan = EraRelaunchLayout.Plan(Screen.width, Screen.height);
        foreach (var part in plan.Art)
        {
            var sprite = Art.Sprite(kit, part.Name, part.Art, part.Rect, part.Order == 0 ? -2f : 1f, kit.Root.transform);
            if (sprite != null) sprite.sortingOrder = EraKit.Order + 2 + part.Order;
        }
        var sign = kit.Group("Sign");
        sign.transform.position = kit.Center(plan.Logo, 2);
        var logo = Logo(entry, false);
        if (logo != null) kit.Sprite("Logo", logo.Main, plan.Logo, 2, true, sign.transform, logo.Content);
        else kit.Text("Name", entry.Name, plan.Logo, 2, EraKit.TitleColor, false, plan.Logo.Height * .3f, sign.transform);
        kit.Text("Note", EraPickerText.RelaunchBody, plan.Note, 2, EraKit.TitleColor, false, plan.NotePixels, sign.transform);
        sign.transform.rotation = Quaternion.AngleAxis(EraRelaunchLayout.Tilt, kit.Camera.transform.forward) * sign.transform.rotation;
    }

    private static EraLogo Logo(HistoryEntry entry, bool companion)
    {
        var key = (entry.BoosterId, companion);
        if (!Logos.TryGetValue(key, out var logo)) Logos[key] = logo = NativeEraLogos.Load(entry.BoosterId, companion);
        return logo;
    }

    private static void CloseAll()
    {
        var closed = onClose;
        bool sound = phase != Phase.Idle && phase != Phase.Relaunching;
        onClose = null;
        chosen = null;
        phase = Phase.Idle;
        if (sound) EraKit.Play(EraKit.HideSound);
        wheel?.Dispose();
        kit?.Dispose();
        Art.Clear();
        foreach (var logo in Logos.Values) logo?.Dispose();
        Logos.Clear();
        Tiles.Clear();
        Tags.Clear();
        wheel = null;
        kit = null;
        group = chapterGroup = detailGroup = prevArrow = nextArrow = null;
        selectGlow = null;
        yearBanner = null;
        ctaButton = null;
        hovered = null;
        layout = null;
        closed?.Invoke();
    }

    private static void Fail(Exception error)
    {
        log?.LogWarning("ERA_PICKER unavailable for this session: " + error);
        disabled = true;
        try { CloseAll(); } catch (Exception) { }
    }

    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception error) { Fail(error); }
    }

    private static int PatchIndex(string format) => selected.Patches.ToList().FindIndex(patch => patch.Id == format);

    private static void BuildShell()
    {
        wheel?.Dispose();
        if (group != null) UnityEngine.Object.Destroy(group);
        chapterGroup = detailGroup = null;
        PlanLayout();
        planned = (Screen.width, Screen.height);

        group = kit.Group("Picker");
        wheel = NativeYearWheel.Create(kit, layout.ClockViewport, chapters, group.transform, log);

        float front = wheel.Front;
        for (int i = 0; i < layout.Art.Count; i++)
        {
            var part = layout.Art[i];
            var sprite = Art.Sprite(kit, part.Name, part.Art, part.Rect, part.Order == 0 ? -3f + i * .05f : front, group.transform);
            if (sprite == null) continue;
            sprite.sortingOrder = part.Order == 0 ? EraKit.Order + 2 + i : NativeYearWheel.FrontOrder + part.Order;
            sprite.color = new Color(part.Shade, part.Shade, part.Shade, 1f);
        }

        Color ink = Art.Lacks ? EraKit.TitleColor : InkColor;
        kit.Text("Title", chosen != null ? EraPickerText.StartTitle : EraPickerText.Title, layout.Title, 2, ink, false, layout.TitlePixels, group.transform, plain: true);
        yearBanner = kit.Text("YearBanner", Chapter.BannerText, layout.YearBanner, front + .5f, ink, false, layout.YearBannerPixels, group.transform, plain: true);

        prevArrow = BuildArrow("PrevButton", layout.PrevButton, front, -1);
        nextArrow = BuildArrow("NextButton", layout.NextButton, front, +1);
        var clock = layout.ClockViewport;
        BuildClockSide("EarlierYear", new EraRect(clock.X, clock.Y + clock.Height * .2f, clock.Width * .34f, clock.Height * .8f), front, -1);
        BuildClockSide("LaterYear", new EraRect(clock.X + clock.Width * .66f, clock.Y + clock.Height * .2f, clock.Width * .34f, clock.Height * .8f), front, +1);

        ctaButton = kit.Button("CtaButton", SelectLabel, layout.CtaButton, 2, () => Guard(Confirm), group.transform);
        kit.Button("BackButton", NativeStrings.Get("GLOBAL_BACK", "BACK").ToUpperInvariant(), layout.BackButton, 2, () => Guard(CloseAll), group.transform);
        BuildChapter(instant: true);
    }

    private static void PlanLayout() =>
        layout = EraWheelLayout.Plan(Chapter.Entries.Count, selected.Patches.Select(patch => EraHistory.Tag(patch.Id)).ToList(), Screen.width, Screen.height,
            Chapter.Entries.Select(entry => entry.HasCompanion).ToList(), selected.ReleaseIndex);

    private static GameObject BuildArrow(string name, EraRect rect, float z, int delta)
    {
        var node = kit.Group(name, group.transform);
        node.transform.position = kit.Center(rect, z);
        var arrow = Art.Sprite(kit, "Arrow", EraArt.Arrow, EraArt.AroundArrow(rect, delta > 0), z, node.transform);
        if (arrow != null)
        {
            arrow.sortingOrder = NativeYearWheel.FrontOrder + 3;
            arrow.flipX = delta > 0;
        }
        else kit.Text("Arrow", delta < 0 ? "<" : ">", rect, z, EraKit.HeaderColor, false, rect.Height * .7f, node.transform);
        var hit = kit.Hit(node, rect);
        hit.AddEventListener(UIEventType.ROLLOVER, _ => {
            if (phase != Phase.Picker) return;
            EraKit.Play(EraKit.HoverSound);
            EraKit.ScaleTo(node, Vector3.one * 1.1f, .10f);
        });
        hit.AddEventListener(UIEventType.ROLLOUT, _ => EraKit.ScaleTo(node, Vector3.one, .10f));
        hit.AddEventListener(UIEventType.RELEASE, _ => Guard(() => Turn(delta, true)));
        return node;
    }

    // An arrow hidden under the pointer never hears it leave: it comes back at its resting size.
    private static void ShowArrow(GameObject arrow, bool shown)
    {
        if (!shown) arrow.transform.localScale = Vector3.one;
        arrow.SetActive(shown);
    }

    private static void BuildClockSide(string name, EraRect rect, float z, int delta)
    {
        var node = kit.Group(name, group.transform);
        node.transform.position = kit.Center(rect, z - .5f);
        kit.Hit(node, rect).AddEventListener(UIEventType.RELEASE, _ => Guard(() => Turn(delta, true)));
    }

    private static void Turn(int delta, bool click)
    {
        int next = chapterIndex + delta;
        if (phase != Phase.Picker || next < 0 || next >= chapters.Count) return;
        if (click) EraKit.Play(EraKit.ClickSound);
        chapterIndex = next;
        var active = EraHistory.Entry(StartPatch);
        Select(Chapter.Entries.Contains(active) ? active : Chapter.Entries[0]);
        PlanLayout();
        BuildChapter(instant: false);
    }

    private static void Select(HistoryEntry entry)
    {
        selected = entry;
        patchIndex = PatchIndex(EraHistory.PatchOf(chosen != null ? null : LocalLadder.Profile, entry));
    }

    private static void BuildChapter(bool instant)
    {
        ShowArrow(prevArrow, chapterIndex > 0);
        ShowArrow(nextArrow, chapterIndex < chapters.Count - 1);
        EraKit.SetText(yearBanner, Chapter.BannerText);
        wheel.SetTarget(Chapter, instant);

        if (chapterGroup != null) UnityEngine.Object.Destroy(chapterGroup);
        chapterGroup = kit.Group("Year", group.transform);
        detailGroup = null;
        selectGlow = null;
        hovered = null;
        Tiles.Clear();
        for (int i = 0; i < Chapter.Entries.Count; i++)
        {
            Tiles.Add(BuildTile(i, false));
            if (!layout.Companions.TryGetValue(i, out var child)) continue;
            float unit = layout.Scale;
            var line = new EraRect(child.CenterX - 1.5f * unit, child.Top, 3 * unit, layout.LogoCells[i].Y - child.Top);
            kit.Sprite("Link", Texture2D.whiteTexture, line, 1.7f, false, chapterGroup.transform).color = new Color(.96f, .72f, .35f, .86f);
            var gem = EraKit.Disc(24, EraKit.TitleColor, EraKit.HeaderColor, new Color(.44f, .22f, .08f));
            kit.Sprite("Stud", gem, new EraRect(line.CenterX - 5 * unit, line.CenterY - 5 * unit, 10 * unit, 10 * unit), 1.8f, true, chapterGroup.transform).sortingOrder++;
            Tiles.Add(BuildTile(i, true));
        }
        foreach (var tile in Tiles)
            if (Logos.ContainsKey((tile.Entry.BoosterId, tile.Companion))) Load(tile);
        BuildGlow();
        BuildDetails();
        ApplyTiles(true);
    }

    private static Tile BuildTile(int index, bool companion)
    {
        var cell = layout.Cell(index, companion);
        var tile = new Tile { Index = index, Entry = Chapter.Entries[index], Companion = companion };
        tile.Node = kit.Group((companion ? "Companion-" : "Set-") + tile.Entry.Id, chapterGroup.transform);
        tile.Node.transform.position = kit.Center(cell, 2);
        var hit = kit.Hit(tile.Node, cell);
        hit.AddEventListener(UIEventType.ROLLOVER, _ => {
            if (phase != Phase.Picker) return;
            hovered = tile;
            EraKit.Play(EraKit.HoverSound);
        });
        hit.AddEventListener(UIEventType.ROLLOUT, _ => { if (hovered == tile) hovered = null; });
        hit.AddEventListener(UIEventType.RELEASE, _ => Guard(() => {
            if (phase != Phase.Picker || IsChosen(tile)) return;
            EraKit.Play(EraKit.ClickSound);
            Select(tile.Entry);
            patchIndex = tile.Entry.LogoPatch(patchIndex, companion);
            PlanLayout();
            BuildGlow();
            BuildDetails();
        }));
        return tile;
    }

    private static bool IsChosen(Tile tile) => tile.Entry == selected && tile.Companion == CompanionSelected;

    private static void BuildGlow()
    {
        if (selectGlow != null) UnityEngine.Object.Destroy(selectGlow.gameObject);
        var cell = layout.Cell(Chapter.Entries.ToList().IndexOf(selected), CompanionSelected);
        float by = Math.Min(cell.Width, cell.Height) * .08f;
        selectGlow = kit.Sprite("SelectGlow", EraKit.Glow(128, 128, new Color(1f, .78f, .30f, .52f)),
            new EraRect(cell.X - by, cell.Y - by, cell.Width + by * 2, cell.Height + by * 2), 1.8f, false, chapterGroup.transform);
        selectGlow.sortingOrder = EraKit.Content + 1;
    }

    private static void BuildDetails()
    {
        if (detailGroup != null) UnityEngine.Object.Destroy(detailGroup);
        detailGroup = kit.Group("Details", chapterGroup.transform);
        void Line(string name, string value, EraRect rect, float pixels, bool top = false) =>
            kit.Text(name, value, rect, 2, EraKit.TitleColor, rect.Height > pixels * 1.6f, pixels, detailGroup.transform, top: top);

        bool companion = CompanionSelected;
        Line("Name", companion ? selected.CompanionName : selected.Name, layout.DetailTitle, layout.DetailTitlePixels);
        if (companion)
            Line("Parent", selected.ClassSet ? LocalUiText.Format("era.classsetfor", "Class set for {0}", selected.Name)
                : LocalUiText.Format("era.minisetfor", "Mini-set for {0}", selected.Name), layout.Subtitle, 21 * layout.Scale);
        Line("Date", Patch.Date, layout.DetailText, layout.DetailTextPixels, true);
        var logo = Logo(selected, companion);
        if (logo != null)
            kit.Sprite("Logo", logo.Main, EraWheelLayout.LogoArea(layout.DetailLogo, logo.Content.width / logo.Content.height), 2, false, detailGroup.transform, logo.Content);

        Line("PatchHeading", selected.HasCompanion ? LocalUiText.Get("era.expansiononly", "Expansion only") : EraPickerText.PatchHeading, layout.PatchHeading, layout.PatchHeadingPixels);
        if (selected.HasCompanion) Line("WithHeading", LocalUiText.Format("era.withset", "With {0}", selected.CompanionName), layout.WithHeading, layout.PatchHeadingPixels);
        Tags.Clear();
        for (int i = 0; i < selected.Patches.Count; i++) Tags.Add(BuildTag(i, layout.PatchCells[i]));
        foreach (var tag in Tags) ApplyTag(tag);

        ctaButton.SetText(SelectLabel);
        NativeButtonKit.FitLabelToWindow(ctaButton);
        ctaButton.SetEnabled(!IsCurrent);
        EraKit.Dim(ctaButton, IsCurrent);
    }

    private static PatchTag BuildTag(int index, EraRect rect)
    {
        var node = kit.Group("Patch-" + selected.Patches[index].Id, detailGroup.transform);
        node.transform.position = kit.Center(rect, 2);
        var tag = new PatchTag { Index = index, Frame = Art.Sprite(kit, "Frame", EraArt.Tag, rect, 2, node.transform) };
        if (tag.Frame != null) tag.Frame.sortingOrder = EraKit.Content + 2;
        tag.Label = kit.Text("Label", EraHistory.Tag(selected.Patches[index].Id), new EraRect(rect.X, rect.CenterY - layout.PatchPixels / 2, rect.Width, layout.PatchPixels),
            2.2f, EraKit.TitleColor, false, layout.PatchPixels, node.transform);
        var hit = kit.Hit(node, rect);
        hit.AddEventListener(UIEventType.ROLLOVER, _ => {
            if (phase != Phase.Picker) return;
            tag.Hovered = true;
            if (patchIndex != index) EraKit.Play(EraKit.HoverSound);
            ApplyTag(tag);
        });
        hit.AddEventListener(UIEventType.ROLLOUT, _ => { tag.Hovered = false; ApplyTag(tag); });
        hit.AddEventListener(UIEventType.RELEASE, _ => Guard(() => {
            if (phase != Phase.Picker || patchIndex == index) return;
            EraKit.Play(EraKit.ClickSound);
            patchIndex = index;
            BuildGlow();
            BuildDetails();
        }));
        return tag;
    }

    private static void ApplyTag(PatchTag tag)
    {
        bool chosen = tag.Index == patchIndex;
        float light = chosen ? 1f : tag.Hovered ? .85f : .6f;
        if (tag.Frame != null) tag.Frame.color = new Color(light, light, light, 1f);
        EraKit.SetTextColor(tag.Label, chosen ? EraKit.HeaderColor : EraKit.BodyColor);
        EraKit.SetTextAlpha(tag.Label, chosen ? 1f : tag.Hovered ? .95f : .7f);
    }

    private static void Tick()
    {
        if (phase == Phase.Picker)
        {
            if (planned != (Screen.width, Screen.height)) { BuildShell(); return; }
            float scroll = Input.mouseScrollDelta.y;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Turn(-1, false);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Turn(+1, false);
            else if (Math.Abs(scroll) > .01f && Time.realtimeSinceStartup - lastWheelTurnAt >= WheelTurnCooldown)
            {
                lastWheelTurnAt = Time.realtimeSinceStartup;
                Turn(scroll > 0f ? -1 : +1, false);
            }
        }
        wheel.Tick(Time.unscaledDeltaTime);
        ApplyTiles(false);
        var next = Tiles.FirstOrDefault(tile => !tile.Loaded);
        if (next != null) Load(next);
    }

    private static void ApplyTiles(bool instant)
    {
        foreach (var tile in Tiles)
        {
            float lit = IsChosen(tile) || hovered == tile ? 1f : 0f, step = instant ? 1f : Time.unscaledDeltaTime / HoverTime;
            bool settled = tile.DimT == 1f - lit;
            tile.GrowT = Mathf.MoveTowards(tile.GrowT, tile.Loaded ? lit : 0f, step);
            tile.DimT = Mathf.MoveTowards(tile.DimT, 1f - lit, step);
            tile.Node.transform.localScale = Vector3.one * Mathf.Lerp(1f, EraWheelLayout.HoverScale, 1f - (1f - tile.GrowT) * (1f - tile.GrowT) * (1f - tile.GrowT));
            float light = Mathf.Lerp(1f, DimTo, tile.DimT);
            if (tile.Logo != null)
            {
                tile.Logo.color = new Color(light, light, light, 1f);
                tile.Logo.sortingOrder = EraKit.Content + (hovered == tile ? 10 : 2);
            }
            if (tile.Name != null && (instant || !settled)) EraKit.SetTextAlpha(tile.Name, light);
        }
    }

    private static void Load(Tile tile)
    {
        tile.Loaded = true;
        var cell = layout.Cell(tile.Index, tile.Companion);
        if (tile.Companion && tile.Entry.ClassSet)
        {
            float h = cell.Height * .24f;
            kit.Text("ClassSet", LocalUiText.Get("era.classset", "Class set"), new EraRect(cell.X, cell.Y, cell.Width, h), 2, EraKit.HeaderColor, false, h * .9f, tile.Node.transform);
            cell = new EraRect(cell.X, cell.Y + h, cell.Width, cell.Height - h);
        }
        var logo = Logo(tile.Entry, tile.Companion);
        if (logo != null)
            tile.Logo = kit.Sprite("Logo", logo.Main, EraWheelLayout.LogoArea(cell, logo.Content.width / logo.Content.height), 2, false, tile.Node.transform, logo.Content);
        else
        {
            var line = tile.Companion ? cell : new EraRect(cell.X, cell.CenterY - cell.Height * .15f, cell.Width, cell.Height * .3f);
            tile.Name = kit.Text("Name", tile.Companion ? tile.Entry.CompanionName : tile.Entry.Name, line, 2, EraKit.TitleColor, tile.Companion,
                tile.Companion ? 24 * layout.Scale : line.Height * .7f, tile.Node.transform);
        }
    }

    private static string Header => selected == EraHistory.Entry(EraHistory.Active) ? EraPickerText.SwitchPatchHeader : EraPickerText.SwitchEraHeader;

    private static void Confirm()
    {
        if (phase != Phase.Picker || IsCurrent) return;
        if (chosen != null)
        {
            var pick = chosen;
            string format = Patch.Id == EraHistory.Today ? null : Patch.Id;
            onClose = null;
            CloseAll();
            pick(format);
            return;
        }
        bool shown = DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = ConfirmPopupId, m_headerText = Header, m_text = EraPickerText.Confirm(EraHistory.Label(Patch.Id)),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_confirmText = EraPickerText.SwitchLabel,
            m_cancelText = NativeStrings.Get("GLOBAL_CANCEL", "CANCEL").ToUpperInvariant(), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, _) => { if (phase == Phase.Confirm) phase = response == AlertPopup.Response.CONFIRM ? Phase.Choosing : Phase.Picker; }
        }) == true;
        if (!shown) return;
        hovered = null;
        confirmGoneSince = Time.realtimeSinceStartup;
        phase = Phase.Confirm;
    }

    private static void Move()
    {
        // Before the request: while this screen counts as visible, SwitchBlocker refuses the move.
        phase = Phase.Idle;
        string refused = EraSwitch.Request(Patch.Id);
        if (refused == null) return;
        phase = Phase.Picker;
        DialogManager.Get()?.ShowPopup(new AlertPopup.PopupInfo { m_headerText = Header, m_text = SaveMenuText.Error(refused), m_showAlertIcon = false, m_responseDisplay = AlertPopup.ResponseDisplay.OK });
    }
}
