using System;
using System.Reflection;
using BepInEx.Logging;
using Hearthstone.UI;
using UnityEngine;

internal static class NativeCasualOpponentUI
{
    internal const string SettingsId = "picker.opponent-settings";
    private static readonly FieldInfo PlayField = (FieldInfo)NativeShop.UiBinding("AbsDeckPickerTrayDisplay", "m_playButton");
    private static ManualLogSource log;
    private static DeckPickerTrayDisplay tray;
    private static LocalProfile owner;
    private static Camera camera;
    private static GameObject root, ring, movingDeck, shownDeck;
    private static UIBButton settings;
    private static Component slotLabel, strengthLabel, playAnchor;
    private static Collider[] playColliders;
    private static SpriteRenderer watchFace, watchDial, watchNeedle;
    private static Sprite watchSprite, disabledWatchSprite;
    private static Component watchTitle, watchLevel;
    private static string previousTitle, previousLevel;
    private static int lowerHeld = -1;
    private static bool watchPressed;
    private static SpriteRenderer dial, wedge, needle, slot;
    private static Sprite dialSprite, mutedSprite, needleSprite, emptySprite, glowSprite, wedgeSprite;

    private static int suggested = -1, cachedSuggestion = -1, suggestionMatches = -1, held = -1, lastInteractionFrame = -1;
    private static string suggestionPool;
    private static bool suggestionWasEnabled;
    private static readonly OpponentDeckSlot choice = new OpponentDeckSlot();
    private static CollectionDeckBoxVisual sizeSource;
    private static CollectionDeck movingSource;
    private static string chosenKey => choice.Key;
    private static string chosenName => choice.Name;
    private static bool blocked, wasDown, pressedSlot, movingSlot, classic, wild, playVisible;
    private static float unit, dialScale;
    private static object validatedLedger;
    private static LocalProfile.PendingProfileWrite saving;
    private static Action afterSave;
    private static readonly System.Collections.Generic.List<CollectionDeckBoxVisual> boxes =
        new System.Collections.Generic.List<CollectionDeckBoxVisual>();

    internal static void RegisterBox(CollectionDeckBoxVisual box)
    {
        if (box == null || (root != null && box.transform.IsChildOf(root.transform))) return;
        boxes.RemoveAll(item => item == null);
        if (box != null && !boxes.Contains(box)) boxes.Add(box);
    }

    internal static bool Saving => saving != null;

    internal static void ChangeAi(string mode, int strength, string difficulty, Action refresh = null)
    {
        if (Saving) return;
        saving = owner.BeginCasualSettings(mode, strength, difficulty);
        if (Saving) afterSave = refresh;
        else refresh?.Invoke();
    }

    private static void FinishSave()
    {
        var write = saving;
        var refresh = afterSave;
        saving = null; afterSave = null;
        try { write.Owner.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult()); }
        catch (Exception error)
        {
            write.Owner.AbortProfileWrite(write);
            pool = null;
            NativeOpponentFilterUI.Close();
            NativeProfileSelector.ShowError(error.Message);
            return;
        }
        if (write.Owner != LocalLadder.Profile) return;
#if ENGINE_SOURCE
        NpcWorldBoot.WarmNeuralModels();
#endif
        if (NativeOpponentFilterUI.IsOpen) refresh?.Invoke();
    }

    private static Vector3 middle;
    private static Vector2 pressed, dragPoint;
    private static string pool, cachedSetting, previousSlotLabel, previousStrengthLabel;

    internal static void Initialize(ManualLogSource logger) => log = logger;
    internal static UIBButton Settings => settings != null && settings.gameObject.activeInHierarchy ? settings : null;
    internal static bool ConsumesPlay => Saving || watchPressed || lowerHeld >= 0 || held >= 0 || movingSlot || movingDeck != null || lastInteractionFrame == Time.frameCount
        || NativeOpponentFilterUI.IsOpen;
    internal static bool CanEdit => Settings != null && owner == LocalLadder.Profile && NativeUIProjection.CasualPlayMode
        && NativeUIProbe.PickerCanStart && !ConsumesPlay && !NativeMatchmaking.Visible && !tray.IsModeSwitchShowing;
    internal static bool PickerOptionsWanted() => tray != null
        && owner != null && NativeUIProjection.CasualPlayMode && NativeUIProbe.PickerCanStart && !tray.IsModeSwitchShowing;
    internal static void AttachPickerOptions(UIBButton button)
    {
        string label = Word("picker.opponent-settings", "Opponent Settings");
        NativeButtonKit.Fit(button, 1f);
        button.SetText(label);
        button.AddEventListener(UIEventType.RELEASE, _ =>
        {
            if (!PickerOptionsWanted()) return;
            OpenSettings(fromOptions: true);
        });
    }

    private static void OpenSettings(bool fromOptions = false)
    {
        try
        {
            if (fromOptions) NativeOptionsPanels.LeaveForPace();
            NativeOpponentFilterUI.Open(fromOptions);
        }
        catch (Exception error)
        {
            NativeOpponentFilterUI.Close();
            log?.LogWarning("NATIVE_CASUAL_OPPONENT settings unavailable: " + error);
        }
    }

    private static CollectionDeck SelectedDeck() => tray?.GetSelectedCollectionDeck();
    internal static bool HasSelectedDeck => NativeUIProjection.IsPlayerDeck(SelectedDeck()?.ID ?? 0);
    internal static string UseSelectedDeck()
    {
        try
        {
            var selected = SelectedDeck();
            Choose(selected);
            return null;
        }
        catch (InvalidOperationException error)
        {
            log?.LogWarning("NATIVE_CASUAL_OPPONENT selected deck refused: " + error.Message);
            return DropRefusal;
        }
    }

    internal static int Suggested => owner == null ? -1 : RefreshSuggestion();
    internal static bool SupportsNeural => NpcAiPolicy.SupportsNeural(pool);
    internal static string EffectiveMode => !SupportsNeural ? NpcAiPolicy.Heuristic : owner?.CasualAiMode;
    private static bool DialEnabled => EffectiveMode == NpcAiPolicy.Neural;
    internal static int FilterCount(OpponentDeckFilter filter) => LocalLadder.CasualFilterCount(classic, wild, filter.Matches);
    internal static bool HasDeck => chosenKey != null;
    internal static string ChosenName => chosenName;

    internal static CasualOpponentPreference Request(bool matchClassic, bool matchWild)
    {
        if (!ReferenceEquals(owner, LocalLadder.Profile) || classic != matchClassic || wild != matchWild)
            return null;
        var filter = NativeOpponentFilterUI.Current;
        return !HasDeck && !filter.Active ? null
            : new CasualOpponentPreference(chosenKey, filter.Active ? new Func<NpcDeckEntry, bool>(filter.Matches) : null);
    }

    // The picker stops ticking Casual as soon as Ranked takes over, so waiting
    // for its next tick would validate against Standard on the way back.
    internal static bool IncompatibleWith(LocalProfile profile, bool targetClassic, bool targetWild) =>
        !string.IsNullOrEmpty(profile?.CasualOpponentDeckKey)
            && !new OpponentDeckSlot().Restore(profile.CasualOpponentDeckKey,
                key => LocalLadder.ResolveCasualOpponent(key, targetClassic, targetWild));

    internal static void NotifyCleared()
    {
        ClearDeck(false);
        Notice(StaleNotice);
    }

    private static string StaleNotice => Word("picker.opponent-stale", "The chosen deck is no longer playable. Choose a complete deck in this format.");

    internal static bool CheckChosen(out string refusal)
    {
        refusal = null;
        if (!HasDeck) return true;
        try { LocalLadder.ResolveCasualOpponent(chosenKey, classic, wild); return true; }
        catch (InvalidOperationException error)
        {
            log?.LogWarning("NATIVE_CASUAL_OPPONENT chosen deck cleared: " + error.Message);
            refusal = StaleNotice;
            ClearDeck();
            return false;
        }
    }

    internal static void ClearDeck(bool forget = true)
    {
        if (forget && owner != null) saving = owner.BeginCasualOpponentDeck(null);
        if (shownDeck != null) UnityEngine.Object.Destroy(shownDeck);
        shownDeck = null; choice.Clear();
    }

    internal static void Update(DeckPickerTrayDisplay picker)
    {
        if (Saving)
        {
            if (!saving.Task.IsCompleted) return;
            FinishSave();
        }
        if (picker == null || !NativeUIProjection.CasualPlayMode || owner != null && !ReferenceEquals(owner, LocalLadder.Profile))
        {
            Leave();
            blocked = false;
            return;
        }
        if (blocked) return;
        try { Tick(picker); }
        catch (Exception error)
        {
            blocked = true;
            Leave();
            log?.LogWarning("NATIVE_CASUAL_OPPONENT retired after failure: " + error);
        }
    }

    private static void Tick(DeckPickerTrayDisplay picker)
    {
        if (tray != picker) { Leave(); tray = picker; }
        owner = LocalLadder.Profile;
        if (owner == null) return;

        bool nextClassic = classic, nextWild = wild;
        NativeUIProbe.CasualPickerFormat(picker, pool != null, ref nextClassic, ref nextWild);
        if (pool == null || nextClassic != classic || nextWild != wild)
        {
            classic = nextClassic;
            wild = nextWild;
            pool = LocalLadder.CasualPool(classic, wild);
            CancelInput(); ClearDeck(false); NativeOpponentFilterUI.Discard();
            if (!choice.Restore(owner.CasualOpponentDeckKey,
                key => LocalLadder.ResolveCasualOpponent(key, classic, wild)))
            {
                ClearDeck();
                Notice(StaleNotice);
                return;
            }
            validatedLedger = owner.LedgerIdentity;
        }

        if (UniversalInputManager.UsePhoneUI || NativeOpponentFilterUI.IsOpen)
        {
            CancelInput(); Show(false);
            if (SceneMgr.Get().IsTransitioning()) NativeOpponentFilterUI.Discard();
            else if (!picker.IsModeSwitchShowing)
            {
                RevalidateChoice(notify: false);
                NativeOpponentFilterUI.Update();
            }
            return;
        }

        bool visible = !SceneMgr.Get().IsTransitioning() && !picker.IsModeSwitchShowing
            && !NativeMatchmaking.Visible && picker.m_backButton != null && picker.m_backButton.gameObject.activeInHierarchy
            && NativeUIProbe.PickerCanStart;
        if (!visible)
        {
            CancelInput();
            Show(false);
            return;
        }

        var play = PlayField.GetValue(picker) as Component;
        if (play == null || !PlaceAnchor(picker.m_backButton, play)) { CancelInput(); Show(false); return; }
        unit = CasualPickerLayout.Unit(middle.x, middle.y, Screen.width, Screen.height);
        if (unit < .2f || middle.z <= 0) { CancelInput(); Show(false); return; }

        if (root == null) Build(picker.m_backButton);
        Place();
        bool dialog = UniversalInputManager.Get()?.IsDialogActive() == true
            || UIContext.GetRoot()?.GetLatestPopup() != null;
        Show(!dialog);
        if (dialog)
        {
            CancelInput();
            NativeOpponentFilterUI.Update();
            return;
        }

        if (!RevalidateChoice(notify: true)) return;
        if (HasDeck && shownDeck == null && !movingSlot)
        {
            var deck = CollectionManager.Get()?.GetDeck(NativeUIProjection.PlayedDeckId(chosenKey));
            var template = TemplateBox();
            if (template != null && deck != null)
            {
                shownDeck = CopyDeck(template, deck);
                Dock(shownDeck);
            }
        }
        UpdateInput();
        Display();
    }

    private static bool PlaceAnchor(UIBButton back, Component play)
    {
        playVisible = play.gameObject.activeInHierarchy;
        camera = NativeUiTree.CameraOf(playVisible ? play.gameObject : back.gameObject);
        if (camera == null) return false;
        var playPoint = camera.WorldToScreenPoint(play.transform.position);
        if (playVisible)
        {
            if (playAnchor != play)
            {
                playAnchor = play;
                playColliders = play.GetComponentsInChildren<Collider>(true);
            }
            Rect bounds = NativeRematchUI.ScreenRect(camera, play.gameObject, playColliders);
            if (bounds.width <= 0 || bounds.height <= 0) return false;
            middle = new Vector3(bounds.center.x, bounds.center.y, playPoint.z);
        }
        else
        {
            Vector3 backPoint = camera.WorldToScreenPoint(back.transform.position);
            middle = new Vector3(Mathf.Clamp(playPoint.x, .35f * Screen.width, .84f * Screen.width),
                Mathf.Clamp(playPoint.y, .085f * Screen.height, .22f * Screen.height), backPoint.z);
        }
        return true;
    }

    private static bool RevalidateChoice(bool notify)
    {
        if (!HasDeck || ReferenceEquals(validatedLedger, owner.LedgerIdentity)) return true;
        validatedLedger = owner.LedgerIdentity;
        if (CheckChosen(out string reason) || !notify) return true;
        CancelInput(); Show(false);
        Notice(reason);
        return false;
    }

    private static void Build(Component back)
    {
        EnsureSprites();
        root = new GameObject("SoloStoneCasualOpponent") { layer = back.gameObject.layer };
        root.transform.SetParent(back.transform.parent, false);
        ring = new GameObject("Difficulty") { layer = root.layer };
        ring.transform.SetParent(root.transform, false);
        dial = AddSprite("Dial", dialSprite, 1000, Vector3.zero);
        wedge = AddSprite("Suggestion", null, 1001, Vector3.zero);
        needle = AddSprite("Needle", needleSprite, 1002, Vector3.zero);
        foreach (var part in new[] { dial, wedge, needle }) part.transform.SetParent(ring.transform, false);
        if (watchSprite == null) watchSprite = Bake("Spectate", 224, 224, CasualArt.WatchButton(), new Vector2(.5f, .5f));
        if (disabledWatchSprite == null) disabledWatchSprite = Bake("Spectate disabled", 224, 224,
            CasualArt.WatchButton(disabled: true), new Vector2(.5f, .5f));
        watchFace = AddSprite("Spectate", watchSprite, -20, Vector3.zero);
        watchDial = AddSprite("Player 1 dial", dialSprite, 1001, Vector3.zero);
        watchNeedle = AddSprite("Player 1 pointer", needleSprite, 1002, Vector3.zero);
        foreach (var part in new[] { watchFace, watchDial, watchNeedle }) part.transform.SetParent(ring.transform, false);
        slot = AddSprite("DeckSlot", emptySprite, -20, new Vector3(0, CasualPickerLayout.SlotY, 0));
        settings = UnityEngine.Object.Instantiate(tray.m_collectionButton, tray.m_collectionButton.transform.parent);
        settings.name = "SoloStoneCasualOpponentSettings";
        settings.ClearEventListeners(); settings.BubbleUpEvent = "";
        settings.SetEnabled(true);
        settings.AddEventListener(UIEventType.RELEASE, _ => { if (CanEdit) OpenSettings(); });
        cachedSetting = null;
    }

    private static void EnsureSprites()
    {
        if (dialSprite != null) return;
        Vector2 pivot = new Vector2(.5f, (float)CasualArt.DialBase / CasualArt.DialHeight);
        dialSprite = Bake("Strength Dial", CasualArt.DialWidth, CasualArt.DialHeight, CasualArt.Dial(), pivot);
        mutedSprite = Bake("Inactive Strength Dial", CasualArt.DialWidth, CasualArt.DialHeight, CasualArt.Dial(false), pivot);
        needleSprite = Bake("Strength Needle", CasualArt.NeedleWidth, CasualArt.NeedleHeight, CasualArt.Needle(), new Vector2(.5f, .5f));
        emptySprite = Bake("Deck Slot", (int)CasualPickerLayout.SlotWidth, (int)CasualPickerLayout.SlotHeight, CasualArt.Slot(false), new Vector2(.5f, .5f));
        glowSprite = Bake("Deck Slot Highlight", (int)CasualPickerLayout.SlotWidth, (int)CasualPickerLayout.SlotHeight, CasualArt.Slot(true), new Vector2(.5f, .5f));
    }

    private static Sprite Bake(string name, int width, int height, byte[] pixels, Vector2 pivot)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), pivot, 1);
    }

    private static SpriteRenderer AddSprite(string name, Sprite sprite, int order, Vector3 position)
    {
        var node = new GameObject(name) { layer = root.layer };
        node.transform.SetParent(root.transform, false); node.transform.localPosition = position;
        var renderer = node.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite; renderer.sortingOrder = order;
        return renderer;
    }

    private static void Place()
    {
        Vector3 world = camera.ScreenToWorldPoint(middle);
        float size = (camera.ScreenToWorldPoint(middle + new Vector3(100, 0, 0)) - world).magnitude / 100 * unit;
        root.transform.position = world; root.transform.rotation = camera.transform.rotation;
        root.transform.localScale = Vector3.one * (size / root.transform.parent.lossyScale.x);
        // Play sits behind the lower wooden rail. Project the dial in front of both
        // on the same sight line and measure its scale at that depth.
        var front = middle;
        front.z = Mathf.Lerp(camera.nearClipPlane, middle.z, .6f);
        Vector3 center = camera.ScreenToWorldPoint(front);
        dialScale = Mathf.Clamp((middle.y / unit - 2) / (CasualArt.NeedleRadius + CasualArt.NeedleHeight / 2),
            .75f, CasualPickerLayout.RingScale);
        float pixel = (camera.ScreenToWorldPoint(front + new Vector3(100, 0, 0)) - center).magnitude / 100;
        ring.transform.position = center;
        ring.transform.localScale = Vector3.one * (pixel * unit * dialScale / root.transform.lossyScale.x);
        var rail = tray.m_collectionButton.transform;
        Vector3 point = camera.WorldToScreenPoint(rail.position);
        point.x = CasualPickerLayout.SettingsX(Screen.width, Screen.height);
        settings.transform.position = camera.ScreenToWorldPoint(point);
        settings.transform.localScale = rail.localScale;
        settings.transform.localRotation = rail.localRotation;
    }

    private static void Show(bool show)
    {
        if (root != null && root.activeSelf != show) root.SetActive(show);
        if (settings != null && settings.gameObject.activeSelf != show) settings.gameObject.SetActive(show);
    }

    private static void Display()
    {
        int strength = held >= 0 ? held : DialEnabled ? owner.CasualAiStrength
            : CasualPickerLayout.Spoke(owner.CasualDifficulty);
        bool neural = strength < CasualPickerLayout.Easy;
        int tip = neural ? RefreshSuggestion() : -1;
        dial.sprite = SupportsNeural ? dialSprite : mutedSprite;
        dial.enabled = needle.enabled = playVisible;
        if (tip != suggested)
        {
            DestroyWedge();
            suggested = tip;
            if (tip >= 0)
                wedgeSprite = Bake("Suggested Strength", CasualArt.DialWidth, CasualArt.DialHeight, CasualArt.Suggestion(tip),
                    new Vector2(.5f, (float)CasualArt.DialBase / CasualArt.DialHeight));
            wedge.sprite = wedgeSprite;
        }
        wedge.enabled = playVisible && tip >= 0;
        float degrees = CasualPickerLayout.Degrees(strength);
        float angle = degrees * (float)(Math.PI / 180);
        float radius = CasualArt.NeedleRadius;
        needle.transform.localPosition = new Vector3((float)Math.Cos(angle) * radius, (float)Math.Sin(angle) * radius, 0);
        needle.transform.localRotation = Quaternion.AngleAxis(degrees - 90, Vector3.forward);
        string setting = Word("picker.opponent-settings", "Opponent Settings");
        if (cachedSetting != setting)
        {
            NativeButtonKit.FitOrThrow(settings, setting);
            settings.SetText(setting); cachedSetting = setting;
        }

        // A restored choice can be bound before the native tray has finished scaling in.
        if (shownDeck != null || movingDeck != null)
        {
            if (!VisibleBox(sizeSource)) sizeSource = TemplateBox();
            if (sizeSource != null)
            {
                var scale = sizeSource.transform.lossyScale / root.transform.lossyScale.x;
                if (shownDeck != null) shownDeck.transform.GetChild(0).localScale = scale;
                if (movingDeck != null) movingDeck.transform.GetChild(0).localScale = scale;
            }
        }
        bool empty = shownDeck == null && movingDeck == null;
        bool covered = movingDeck != null && CasualPickerLayout.CoversSlot(dragPoint.x, dragPoint.y);
        slot.enabled = shownDeck == null || covered;
        if (shownDeck != null && shownDeck.activeSelf == covered) shownDeck.SetActive(!covered);
        if (slotLabel != null && slotLabel.gameObject.activeSelf != empty) slotLabel.gameObject.SetActive(empty);
        var name = NativeDeckRecord.NameOf(tray);
        if (name != null)
        {
            DisplayWatch(name);
            string strengthText = neural ? LocalUiText.Format("picker.opponent-strength-value", "{0} strength {1}", Word("picker.opponent-neural", "Neural"), strength)
                : SaveMenuText.Level(CasualPickerLayout.Difficulty(strength));
            if (tip >= 0) strengthText += LocalUiText.Format("picker.opponent-suggestion", " · Suggested {0}", tip);
            if (playVisible) Label(ref strengthLabel, ref previousStrengthLabel, name, strengthText,
                CasualPickerLayout.StrengthY, tip < 0 ? .82f : .70f, black: neural);
            if (strengthLabel != null && strengthLabel.gameObject.activeSelf != playVisible) strengthLabel.gameObject.SetActive(playVisible);
            if (empty) Label(ref slotLabel, ref previousSlotLabel, name,
                chosenName ?? Word("picker.opponent-slot-help", "Drag a deck here"), CasualPickerLayout.SlotY, .73f);
            if (movingSlot && movingDeck == null)
                slotLabel.transform.localPosition = new Vector3(dragPoint.x, dragPoint.y, -22);
        }
    }

    private static int RefreshSuggestion()
    {
        if (suggestionPool == pool && suggestionWasEnabled == DialEnabled && suggestionMatches == owner.MatchCount)
            return cachedSuggestion;
        suggestionPool = pool; suggestionWasEnabled = DialEnabled; suggestionMatches = owner.MatchCount;
        int? hint = DialEnabled ? owner.SuggestedCasualStrength(pool) : null;
        return cachedSuggestion = hint.HasValue ? Math.Max(1, hint.Value) : -1;
    }

    private static void Label(ref Component label, ref string previous, Component source, string text, float y, float scale, bool black = false)
    {
        if (label == null)
        {
            var holder = new GameObject("SoloStoneCasualLabelHolder"); holder.SetActive(false);
            var copy = UnityEngine.Object.Instantiate(source.gameObject, holder.transform);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            foreach (var node in copy.GetComponentsInChildren<Transform>(true))
                if (node != null && node.gameObject != copy && node.name.StartsWith("UberText_RenderObject", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(node.gameObject);
            label = copy.GetComponent(ProfileFormKit.TextType);
            copy.transform.SetParent(root.transform, false);
            ProfileFormKit.SingleLine(label);
            copy.SetActive(true);
            UnityEngine.Object.Destroy(holder);
            previous = null;
        }
        label.transform.localPosition = new Vector3(0, y, -22);
        label.transform.localRotation = Quaternion.identity;
        label.transform.localScale = Vector3.one * (source.transform.lossyScale.x * scale / root.transform.lossyScale.x);
        if (previous == text) return;
        ProfileFormKit.SetColor(label, black ? Color.black : new Color(.97f, .88f, .65f));
        ProfileFormKit.SetText(label, text); ProfileFormKit.UpdateNow(label); previous = text;
    }

    private static void DisplayWatch(Component name)
    {
        bool visible = playVisible;
        watchFace.enabled = watchDial.enabled = watchNeedle.enabled = visible;
        if (watchTitle != null) watchTitle.gameObject.SetActive(visible);
        if (watchLevel != null) watchLevel.gameObject.SetActive(visible);
        if (!visible) return;
        int level = lowerHeld >= 0 ? lowerHeld : owner.SpectatorStrength;
        if (level < CasualPickerLayout.Easy && !SupportsNeural) level = CasualPickerLayout.Medium;
        var center = new Vector3(CasualPickerLayout.WatchX, CasualPickerLayout.WatchY, 0) / dialScale;
        float scale = CasualPickerLayout.WatchScale / dialScale;
        watchDial.sprite = SupportsNeural ? dialSprite : mutedSprite;
        watchDial.transform.localPosition = watchFace.transform.localPosition = center;
        watchFace.sprite = HasSelectedDeck ? watchSprite : disabledWatchSprite;
        watchFace.color = watchPressed ? new Color(.7f, .8f, .9f) : Color.white;
        watchFace.transform.localScale = Vector3.one * scale * (watchPressed ? .94f : 1);
        watchDial.transform.localScale = watchNeedle.transform.localScale = Vector3.one * scale;
        float degrees = CasualPickerLayout.Degrees(level), radians = degrees * (float)Math.PI / 180;
        watchNeedle.transform.localPosition = center + new Vector3((float)Math.Cos(radians), (float)Math.Sin(radians), 0)
            * (CasualArt.NeedleRadius * scale);
        watchNeedle.transform.localRotation = Quaternion.AngleAxis(degrees - 90, Vector3.forward);
        string caption = Word("picker.spectate", "Spectate");
        Label(ref watchTitle, ref previousTitle, name, caption, CasualPickerLayout.WatchY + 4, Math.Min(.82f, 7.5f / caption.Length));
        string text = level < CasualPickerLayout.Easy ? level.ToString() : SaveMenuText.Level(CasualPickerLayout.Difficulty(level));
        Label(ref watchLevel, ref previousLevel, name, text, CasualPickerLayout.WatchY - 20, .62f);
        PlaceCaption(watchTitle);
        PlaceCaption(watchLevel);
    }

    private static void PlaceCaption(Component label)
    {
        var t = label.transform;
        if (t.parent != ring.transform) t.SetParent(ring.transform, false);
        t.localPosition = new Vector3(CasualPickerLayout.WatchX, t.localPosition.y, -4) / dialScale;
        t.localScale /= dialScale;
    }

    private static void UpdateInput()
    {
        bool down = InputCollection.GetMouseButton(0);
        Vector3 mouse = InputCollection.GetMousePosition();
        var at = new Vector2((mouse.x - middle.x) / unit, (mouse.y - middle.y) / unit);
        bool onSlot = CasualPickerLayout.OnSlot(at.x, at.y);
        var watch = (at - new Vector2(CasualPickerLayout.WatchX, CasualPickerLayout.WatchY)) / CasualPickerLayout.WatchScale;
        bool hit = watch.sqrMagnitude < CasualPickerLayout.WatchRadius * CasualPickerLayout.WatchRadius;
        if (watchPressed || lowerHeld >= 0)
        {
            if (lowerHeld >= 0)
            {
                int value = CasualPickerLayout.Setting(watch.x, watch.y, SupportsNeural);
                if (value >= 0) lowerHeld = value;
                if (!down)
                {
                    saving = owner.BeginSpectatorStrength(lowerHeld);
                    lowerHeld = -1;
                }
            }
            else if (!down)
            {
                watchPressed = false;
                if (hit && HasSelectedDeck && CanEdit) NativeUIProbe.StartPicked(false, true);
            }
            lastInteractionFrame = Time.frameCount;
            wasDown = down;
            return;
        }
        if (down && !wasDown)
        {
            pressed = at;
            if (playVisible && (hit || CasualPickerLayout.OnDial(watch.x, watch.y)))
            {
                if (hit) watchPressed = HasSelectedDeck;
                else lowerHeld = CasualPickerLayout.Setting(watch.x, watch.y, SupportsNeural);
                wasDown = true;
                return;
            }
            if (playVisible && CasualPickerLayout.OnDial(at.x / dialScale, at.y / dialScale))
                held = CasualPickerLayout.Setting(at.x, at.y, SupportsNeural);
            else pressedSlot = onSlot && HasDeck;
        }
        else if (held >= 0)
        {
            int value = CasualPickerLayout.Setting(at.x, at.y, SupportsNeural);
            if (value >= 0) held = value;
            if (!down)
            {
                value = held;
                held = -1;
                lastInteractionFrame = Time.frameCount;
                if (value < CasualPickerLayout.Easy) ChangeAi(NpcAiPolicy.Neural, value, owner.CasualDifficulty);
                else ChangeAi(NpcAiPolicy.Heuristic, owner.CasualAiStrength, CasualPickerLayout.Difficulty(value));
            }
        }
        else if (movingSlot && movingDeck == null)
        {
            dragPoint = at;
            if (!down)
            {
                movingSlot = false;
                lastInteractionFrame = Time.frameCount;
                if (!onSlot) ClearDeck();
            }
        }
        else if (movingDeck != null)
        {
            if (down) HoldDeck(at);
            else EndDrag(onSlot);
        }
        else if (down && CasualPickerLayout.StartsDrag(pressed.x, pressed.y, at.x, at.y))
        {
            if (pressedSlot && HasDeck)
            {
                movingSlot = true; dragPoint = at; movingDeck = shownDeck; shownDeck = null;
            }
            else if (PressedBox() is CollectionDeckBoxVisual box)
            {
                movingSource = NativeDeckOf(box);
                if (movingSource != null)
                {
                    PegUI.Get()?.RemoveAsMouseDownElement(box);
                    movingDeck = CopyDeck(box, movingSource);
                    HoldDeck(at);
                }
            }
        }
        if (!down) pressedSlot = false;
        slot.sprite = (movingDeck != null || movingSlot) && onSlot ? glowSprite : emptySprite;
        wasDown = down;
    }

    private static CollectionDeckBoxVisual PressedBox()
    {
        var pressedElement = PegUI.Get()?.GetMouseDownElement();
        return pressedElement == null ? null
            : boxes.Find(box => VisibleBox(box) && pressedElement.transform.IsChildOf(box.transform));
    }

    private static bool VisibleBox(CollectionDeckBoxVisual box) => box != null && box.gameObject.activeInHierarchy
        && NativeUIProjection.IsPlayerDeck(NativeDeckOf(box)?.ID ?? 0);

    private static CollectionDeckBoxVisual TemplateBox() => boxes.Find(VisibleBox)
        ?? boxes.Find(box => box != null && box.gameObject.activeSelf && NativeUIProjection.IsPlayerDeck(NativeDeckOf(box)?.ID ?? 0));

    private static CollectionDeck NativeDeckOf(CollectionDeckBoxVisual box) => box.GetCollectionDeck();

    private static GameObject CopyDeck(CollectionDeckBoxVisual template, CollectionDeck deck)
    {
        var tile = new GameObject("SoloStoneCasualDeck") { layer = root.layer };
        tile.transform.SetParent(root.transform, false);
        tile.SetActive(false);
        try
        {
            // A hover leaves the player's Missing Cards popup and its pooled text renderers on the portrait.
            template.m_tooltipZone?.HideTooltip();
            var box = UnityEngine.Object.Instantiate(template, tile.transform);
            foreach (var popup in box.GetComponentsInChildren<TooltipPanel>(true))
                popup.gameObject.SetActive(false);
            box.name = "OpponentDeckBox";
            foreach (var collider in box.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            tile.SetActive(true);
            box.SetIsSelected(false);
            box.SetShowGlow(false);
            box.AssignFromCollectionDeck(deck, false);
            box.SetDeckNameAsSingleLine(true);
            box.SetDeckName(deck.Name);
            box.Show();
            box.HideBanner();
            box.PlayPopDownAnimationImmediately();
            box.ShowDeleteButton(false);
            if (box.m_highlight != null) box.m_highlight.SetActive(false);
            if (box.m_invalidCardCountIndicator != null) box.m_invalidCardCountIndicator.SetActive(false);
            if (box.m_invalidDeckIndicator != null) box.m_invalidDeckIndicator.SetActive(false);
            box.transform.localRotation = Quaternion.Inverse(camera.transform.rotation) * template.transform.rotation;
            sizeSource = template;
            box.transform.localPosition = Vector3.zero;
            return tile;
        }
        catch
        {
            UnityEngine.Object.Destroy(tile);
            throw;
        }
    }

    private static void Dock(GameObject deck) =>
        MoveDeck(deck, new Vector2(0, CasualPickerLayout.SlotY), 1);

    private static void HoldDeck(Vector2 at)
    {
        const float nearer = .5f;
        dragPoint = at;
        MoveDeck(movingDeck, at, CasualPickerLayout.HeldScale * nearer);
        var held = movingDeck.transform;
        held.localPosition = Vector3.Lerp(root.transform.InverseTransformPoint(camera.transform.position), held.localPosition, nearer);
    }

    private static void MoveDeck(GameObject deck, Vector2 at, float size)
    {
        deck.transform.localPosition = new Vector3(at.x, at.y, -20);
        deck.transform.localScale = Vector3.one * size;
    }

    private static void EndDrag(bool dropped)
    {
        var moving = movingDeck;
        movingDeck = null;
        lastInteractionFrame = Time.frameCount;
        var source = movingSource;
        movingSource = null;
        if (movingSlot)
        {
            movingSlot = false;
            if (dropped) { shownDeck = moving; Dock(shownDeck); }
            else { UnityEngine.Object.Destroy(moving); ClearDeck(); }
            return;
        }
        if (!dropped) { UnityEngine.Object.Destroy(moving); return; }
        try
        {
            Choose(source);
            shownDeck = moving;
            Dock(shownDeck);
        }
        catch (InvalidOperationException error)
        {
            UnityEngine.Object.Destroy(moving);
            log?.LogWarning("NATIVE_CASUAL_OPPONENT dropped deck refused: " + error.Message);
            Notice(DropRefusal);
        }
    }

    private static void Choose(CollectionDeck deck)
    {
        string key = NativeUIProbe.DeckKeyOf(deck);
        if (key == null || LocalLadder.ResolveCasualOpponent(key, classic, wild) == null)
            throw new InvalidOperationException(Word("picker.opponent-unavailable", "This deck is unavailable."));
        saving = owner.BeginCasualOpponentDeck(key);
        ClearDeck(false);
        choice.Set(key, deck.Name);
        validatedLedger = owner.LedgerIdentity;
    }

    private static void CancelInput()
    {
        if (movingDeck != null && movingSlot)
        {
            shownDeck = movingDeck; Dock(shownDeck);
        }
        else if (movingDeck != null) UnityEngine.Object.Destroy(movingDeck);
        watchPressed = false; lowerHeld = -1;
        movingDeck = null; movingSource = null; movingSlot = false; pressedSlot = false; held = -1;
        wasDown = InputCollection.GetMouseButton(0);
    }

    private static void DestroyWedge()
    {
        if (wedgeSprite == null) return;
        UnityEngine.Object.Destroy(wedgeSprite.texture);
        UnityEngine.Object.Destroy(wedgeSprite);
        wedgeSprite = null;
    }

    private static void Leave()
    {
        if (ReferenceEquals(tray, null) && ReferenceEquals(root, null)) return;
        CancelInput(); ClearDeck(false); NativeOpponentFilterUI.Discard(); DestroyWedge();
        if (root != null) UnityEngine.Object.Destroy(root);
        if (settings != null) UnityEngine.Object.Destroy(settings.gameObject);
        validatedLedger = null; sizeSource = null; tray = null; root = null; ring = null; settings = null; owner = null; pool = null;
        playAnchor = null; playColliders = null; watchTitle = null; watchLevel = null;
        slotLabel = null; strengthLabel = null; suggested = -1; suggestionMatches = -1; suggestionPool = null;
    }

    private static string DropRefusal => Word("picker.opponent-invalid-deck", "Choose a saved deck with a full card list for this format.");

    internal static string Word(string id, string display) => LocalUiText.Get(id, display);
    internal static void Notice(string reason) => DialogManager.Get()?.ShowPopup(new AlertPopup.PopupInfo
    {
        m_headerText = Word("picker.opponent-deck", "Opponent’s Deck"),
        m_text = reason,
        m_responseDisplay = AlertPopup.ResponseDisplay.OK
    });
}
