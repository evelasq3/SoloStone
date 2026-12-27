using System;
using System.Reflection;
using BepInEx.Logging;
using MiniJSON;
using UnityEngine;

// Casual's controls follow the native Play button, including the slide into the picker.
internal static class NativeCasualOpponentUI
{
    internal const string SettingsId = "picker.opponent-settings";
    private static readonly FieldInfo PlayField = (FieldInfo)NativeShop.UiBinding("AbsDeckPickerTrayDisplay", "m_playButton");
    private static ManualLogSource log;
    private static DeckPickerTrayDisplay tray;
    private static LocalProfile owner;
    private static Camera camera;
    private static GameObject root, movingDeck, shownDeck;
    private static UIBButton settings;
    private static Component slotLabel, strengthLabel;
    private static SpriteRenderer dial, wedge, needle, slot;
    private static Sprite dialSprite, needleSprite, emptySprite, glowSprite, wedgeSprite;

    private static int suggested = -1, cachedSuggestion = -1, suggestionMatches = -1, held = -1, lastFrame, lastInteractionFrame = -1;
    private static string suggestionPool;
    private static bool suggestionWasEnabled;
    private static long chosenId;
    private static CollectionDeckBoxVisual pressedBox;
    private static CollectionDeck movingSource;
    private static string chosenKey, chosenName;
    private static bool blocked, wasDown, pressedSlot, movingSlot, classic, wild, playVisible;
    private static float unit;
    private static Vector3 middle;
    private static Vector2 pressed;
    private static string pool, poolIdentity, cachedSetting, previousSlotLabel, previousStrengthLabel;

    internal static void Initialize(ManualLogSource logger) => log = logger;
    internal static UIBButton Settings => settings != null && settings.gameObject.activeInHierarchy ? settings : null;
    internal static bool ConsumesPlay => held >= 0 || movingDeck != null || lastInteractionFrame == Time.frameCount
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

    private static CollectionDeck SelectedDeck() => tray?.GetSelectedCollectionDeck()
        ?? (ClientChecks.LoanerBindingsAvailable ? NativeLoanerPicker.SelectedNative() : null);
    internal static bool HasSelectedDeck => SelectedDeck() != null;
    internal static string UseSelectedDeck()
    {
        try
        {
            var selected = SelectedDeck();
            Choose(selected);
            var box = root == null ? null : Array.Find(UnityEngine.Object.FindObjectsByType<CollectionDeckBoxVisual>(FindObjectsSortMode.None),
                candidate => NativeDeckOf(candidate)?.ID == selected.ID);
            if (box != null)
            {
                shownDeck = CopyDeck(box);
                shownDeck.SetActive(false);
            }
            return null;
        }
        catch (InvalidOperationException error)
        {
            log?.LogWarning("NATIVE_CASUAL_OPPONENT selected deck refused: " + error.Message);
            return DropRefusal;
        }
    }

    internal static int Suggested => owner == null ? -1 : RefreshSuggestion();
    internal static bool UsesCustomContext => poolIdentity != null;
    internal static bool SupportsNeural => !UsesCustomContext && NpcAiPolicy.SupportsNeural(pool);
    internal static string EffectiveMode => UsesCustomContext ? NpcAiPolicy.Heuristic : owner?.CasualAiMode;
    private static bool DialEnabled => SupportsNeural && EffectiveMode == NpcAiPolicy.Neural;
    internal static int FilterCount(OpponentDeckFilter filter) => LocalLadder.CasualFilterCount(classic, wild, filter.Matches);
    internal static bool HasDeck => chosenKey != null;
    internal static string ChosenName => chosenName;

    internal static CasualOpponentPreference Request(bool matchClassic, bool matchWild)
    {
        if (!ReferenceEquals(owner, LocalLadder.Profile) || classic != matchClassic || wild != matchWild
            || poolIdentity != LocalLadder.CustomOpponentContext?.Identity)
            return null;
        var filter = NativeOpponentFilterUI.Current;
        return !HasDeck && !filter.Active ? null
            : new CasualOpponentPreference(chosenKey, filter.Active ? new Func<NpcDeckEntry, bool>(filter.Matches) : null);
    }

    internal static bool CheckChosen(out string refusal)
    {
        refusal = null;
        if (!HasDeck) return true;
        try { LocalLadder.ResolveCasualOpponent(chosenKey, classic, wild); return true; }
        catch (InvalidOperationException error)
        {
            log?.LogWarning("NATIVE_CASUAL_OPPONENT chosen deck cleared: " + error.Message);
            refusal = Word("picker.opponent-stale", "The chosen deck is no longer playable. Choose a complete deck in this format.");
            ClearDeck();
            return false;
        }
    }

    internal static bool SaveSettings(LocalProfile profile, string mode, int strength)
    {
        try { profile.SetCasualAi(mode, strength); return true; }
        catch (Exception error)
        {
            log?.LogWarning("NATIVE_CASUAL_OPPONENT settings save failed: " + error);
            try { Notice(Word("picker.opponent-save-failed", "Could not save opponent settings. Try again.")); }
            catch (Exception popup) { log?.LogWarning("NATIVE_CASUAL_OPPONENT notice failed: " + popup); }
            return false;
        }
    }

    internal static void ClearDeck()
    {
        if (shownDeck != null) UnityEngine.Object.Destroy(shownDeck);
        shownDeck = null; chosenKey = null; chosenName = null; chosenId = 0;
    }

    internal static void Update(DeckPickerTrayDisplay picker)
    {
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

        var context = LocalLadder.CustomOpponentContext;
        bool nextClassic = false, nextWild = context?.IsWild == true;
        if (context == null)
        {
            nextClassic = classic; nextWild = wild;
            NativeUIProbe.CasualPickerFormat(picker, pool != null && poolIdentity == null, ref nextClassic, ref nextWild);
        }
        string identity = context?.Identity;
        if (pool == null || nextClassic != classic || nextWild != wild || identity != poolIdentity)
        {
            classic = nextClassic;
            wild = nextWild;
            poolIdentity = identity;
            pool = LocalLadder.CasualPool(classic, wild);
            CancelInput(); ClearDeck(); NativeOpponentFilterUI.Reset();
        }

        if (UniversalInputManager.UsePhoneUI || NativeOpponentFilterUI.IsOpen)
        {
            CancelInput(); Show(false);
            if (SceneMgr.Get().IsTransitioning()) NativeOpponentFilterUI.Reset();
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
        Place(picker.m_backButton);
        bool dialog = UniversalInputManager.Get()?.IsDialogActive() == true;
        Show(!dialog);
        if (dialog)
        {
            CancelInput();
            NativeOpponentFilterUI.Update();
            return;
        }

        if (!RevalidateChoice(notify: true)) return;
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
            Rect bounds = NativeRematchUI.ScreenRect(camera, play.gameObject);
            if (bounds.width <= 0 || bounds.height <= 0) return false;
            middle = new Vector3(bounds.center.x, bounds.center.y, playPoint.z);
        }
        else
        {
            // The native loaner page can hide Play but still shows deck boxes and Back.
            Vector3 backPoint = camera.WorldToScreenPoint(back.transform.position);
            middle = new Vector3(Mathf.Clamp(playPoint.x, .35f * Screen.width, .84f * Screen.width),
                Mathf.Clamp(playPoint.y, .085f * Screen.height, .22f * Screen.height), backPoint.z);
        }
        return true;
    }

    private static bool RevalidateChoice(bool notify)
    {
        if (!HasDeck || Time.frameCount - lastFrame < 60) return true;
        lastFrame = Time.frameCount;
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
        dial = AddSprite("Dial", dialSprite, -20, Vector3.zero);
        wedge = AddSprite("Suggestion", null, -19, new Vector3(0, 0, -1));
        needle = AddSprite("Needle", needleSprite, -18, Vector3.zero);
        slot = AddSprite("DeckSlot", emptySprite, -20, new Vector3(0, CasualPickerLayout.SlotY, 0));
        settings = UnityEngine.Object.Instantiate(tray.m_backButton, tray.m_backButton.transform.parent);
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

    private static void Place(UIBButton back)
    {
        Vector3 world = camera.ScreenToWorldPoint(middle);
        float size = (camera.ScreenToWorldPoint(middle + new Vector3(100, 0, 0)) - world).magnitude / 100 * unit;
        root.transform.position = world; root.transform.rotation = camera.transform.rotation;
        root.transform.localScale = Vector3.one * (size / root.transform.parent.lossyScale.x);
        Vector3 backPoint = camera.WorldToScreenPoint(back.transform.position);
        settings.transform.position = camera.ScreenToWorldPoint(new Vector3(middle.x, middle.y + CasualPickerLayout.SettingsY * unit, backPoint.z));
        settings.transform.localScale = back.transform.localScale;
        settings.transform.localRotation = back.transform.localRotation;
    }

    private static void Show(bool show)
    {
        if (root != null && root.activeSelf != show) root.SetActive(show);
        if (settings != null && settings.gameObject.activeSelf != show) settings.gameObject.SetActive(show);
    }

    private static void Display()
    {
        int strength = held >= 0 ? held : owner.CasualAiStrength;
        bool neural = EffectiveMode == NpcAiPolicy.Neural;
        int tip = RefreshSuggestion();
        dial.enabled = needle.enabled = playVisible && DialEnabled;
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
        float degrees = 180 * (1 - strength / 100f);
        float angle = degrees * (float)(Math.PI / 180);
        needle.transform.localPosition = new Vector3((float)Math.Cos(angle) * 125, (float)Math.Sin(angle) * 125, -3);
        needle.transform.localRotation = Quaternion.AngleAxis(degrees - 90, Vector3.forward);
        string setting = Word("picker.opponent-settings", "Opponent Settings");
        if (cachedSetting != setting)
        {
            NativeButtonKit.FitOrThrow(settings, setting, 1.85f, "AI");
            cachedSetting = setting;
        }

        var name = NativeDeckRecord.NameOf(tray);
        if (name != null)
        {
            string deckText = chosenName ?? Word("picker.opponent-slot-help", "Drag a deck here");
            string mode = neural && SupportsNeural ? Word("picker.opponent-neural", "Neural") : Word("picker.opponent-heuristic", "Heuristic");
            string strengthText = DialEnabled
                ? LocalUiText.Format("picker.opponent-strength-value", "{0} strength {1}", mode, strength)
                : neural ? Word("picker.opponent-fallback", "Heuristic · Neural unavailable in this format") : mode;
            if (tip >= 0) strengthText += LocalUiText.Format("picker.opponent-suggestion", " · Suggested {0}", tip);
            if (playVisible) Label(ref strengthLabel, ref previousStrengthLabel, name, strengthText, 181, .72f);
            if (strengthLabel != null && strengthLabel.gameObject.activeSelf != playVisible) strengthLabel.gameObject.SetActive(playVisible);
            Label(ref slotLabel, ref previousSlotLabel, name, deckText, CasualPickerLayout.SlotY, chosenName == null ? .73f : .65f);
        }
    }

    private static int RefreshSuggestion()
    {
        if (suggestionPool == pool && suggestionWasEnabled == DialEnabled && suggestionMatches == owner.MatchCount)
            return cachedSuggestion;
        suggestionPool = pool; suggestionWasEnabled = DialEnabled; suggestionMatches = owner.MatchCount;
        return cachedSuggestion = DialEnabled ? owner.SuggestedCasualStrength(pool) ?? -1 : -1;
    }

    private static float slotTextWidth;
    private static int slotMeasurements;

    private static void Label(ref Component label, ref string previous, Component source, string text, float y, float scale)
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
        if (previous != text)
        {
            ProfileFormKit.SetColor(label, new Color(.97f, .88f, .65f));
            ProfileFormKit.SetText(label, text); ProfileFormKit.UpdateNow(label); previous = text;
            if (label == slotLabel) { slotTextWidth = 0; slotMeasurements = 3; }
        }
        if (label != slotLabel) return;
        // UberText can still show the previous mesh when SetText returns. Sample the
        // next frames too, in the same screen units as the frame, then reuse the fit.
        if (slotMeasurements > 0)
        {
            slotMeasurements--;
            var rect = NativeDeckRecord.TextRect(label);
            if (rect.HasValue && label.transform.localScale.x > 0)
                slotTextWidth = rect.Value.Width / unit / label.transform.localScale.x;
        }
        label.transform.localScale *= CasualPickerLayout.LabelScale(slotTextWidth * label.transform.localScale.x);
    }

    private static void UpdateInput()
    {
        bool down = InputCollection.GetMouseButton(0);
        Vector3 mouse = InputCollection.GetMousePosition();
        var at = new Vector2((mouse.x - middle.x) / unit, (mouse.y - middle.y) / unit);
        bool onSlot = CasualPickerLayout.OnSlot(at.x, at.y);
        if (down && !wasDown)
        {
            pressed = at;
            if (playVisible && DialEnabled && CasualPickerLayout.OnDial(at.x, at.y)) held = CasualPickerLayout.Strength(at.x, at.y);
            else if (onSlot && HasDeck) pressedSlot = true;
            else pressedBox = DeckBoxAt(mouse);
        }
        else if (held >= 0)
        {
            int value = CasualPickerLayout.Strength(at.x, at.y);
            if (down) held = value;
            else
            {
                held = -1;
                lastInteractionFrame = Time.frameCount;
                SaveSettings(owner, owner.CasualAiMode, value);
            }
        }
        else if (movingDeck != null)
        {
            if (down) MoveDeck(movingDeck, at, 1.05f);
            else EndDrag(onSlot);
        }
        else if (down && CasualPickerLayout.StartsDrag(pressed.x, pressed.y, at.x, at.y))
        {
            if (pressedSlot && shownDeck != null)
            {
                // Only show the copied meshes during a drag. The class badge would cover the docked name.
                movingSlot = true; movingDeck = shownDeck; shownDeck = null;
                MoveDeck(movingDeck, at, 1.05f);
                movingDeck.SetActive(true);
            }
            else if (pressedBox != null)
            {
                var box = pressedBox;
                pressedBox = null;
                movingSource = NativeDeckOf(box);
                if (movingSource != null)
                {
                    PegUI.Get()?.RemoveAsMouseDownElement(box);
                    movingDeck = CopyDeck(box);
                    MoveDeck(movingDeck, at, 1.05f);
                }
            }
        }
        if (!down) { pressedBox = null; pressedSlot = false; }
        slot.sprite = movingDeck != null && onSlot ? glowSprite : emptySprite;
        wasDown = down;
    }

    private static CollectionDeckBoxVisual DeckBoxAt(Vector3 mouse)
    {
        foreach (var box in UnityEngine.Object.FindObjectsByType<CollectionDeckBoxVisual>(FindObjectsSortMode.None))
            if (box.IsEnabled() && NativeRematchUI.ScreenRect(camera, box.gameObject).Contains((Vector2)mouse)
                && NativeUIProbe.DeckKeyOf(NativeDeckOf(box)) != null) return box;
        return null;
    }

    private static CollectionDeck NativeDeckOf(CollectionDeckBoxVisual box) =>
        box.GetCollectionDeck() ?? (ClientChecks.LoanerBindingsAvailable ? NativeLoanerPicker.NativeForTemplate(box.GetDeckTemplateId()) : null);

    // The visual has no client deck scripts or colliders and lives only as long as the picker materials.
    private static GameObject CopyDeck(CollectionDeckBoxVisual box)
    {
        var copy = new GameObject("SoloStoneCasualDeck") { layer = root.layer };
        copy.transform.SetParent(root.transform, false);
        Rect bounds = NativeRematchUI.ScreenRect(camera, box.gameObject);
        float factor = Mathf.Min(CasualPickerLayout.SlotWidth * .88f / bounds.width,
            CasualPickerLayout.SlotHeight * .84f / bounds.height) * unit;
        float depth = camera.WorldToScreenPoint(box.transform.position).z;
        Vector3 center = camera.ScreenToWorldPoint(new Vector3(bounds.center.x, bounds.center.y, depth));
        foreach (var renderer in box.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || (box.m_highlight != null && renderer.transform.IsChildOf(box.m_highlight.transform))) continue;
            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            var part = new GameObject(renderer.gameObject.name) { layer = root.layer };
            part.transform.SetParent(copy.transform, false);
            part.transform.localPosition = Quaternion.Inverse(camera.transform.rotation) * (renderer.transform.position - center)
                * (factor / root.transform.lossyScale.x);
            part.transform.localRotation = Quaternion.Inverse(camera.transform.rotation) * renderer.transform.rotation;
            part.transform.localScale = renderer.transform.lossyScale * (factor / root.transform.lossyScale.x);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = part.AddComponent<MeshRenderer>();
            drawn.sharedMaterials = renderer.sharedMaterials;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            drawn.SetPropertyBlock(properties);
            drawn.sortingOrder = 1;
        }
        return copy;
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
            if (dropped) { shownDeck = moving; shownDeck.SetActive(false); }
            else { UnityEngine.Object.Destroy(moving); ClearDeck(); }
            return;
        }
        if (!dropped) { UnityEngine.Object.Destroy(moving); return; }
        try
        {
            Choose(source);
            shownDeck = moving;
            shownDeck.SetActive(false);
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
        ClearDeck();
        chosenId = deck.ID; chosenName = deck.Name; chosenKey = key;
        lastFrame = Time.frameCount;
    }

    private static void CancelInput()
    {
        if (movingDeck != null && movingSlot)
        {
            shownDeck = movingDeck; shownDeck.SetActive(false);
        }
        else if (movingDeck != null) UnityEngine.Object.Destroy(movingDeck);
        movingDeck = null; movingSource = null; movingSlot = false; pressedBox = null; pressedSlot = false; held = -1;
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
        CancelInput(); ClearDeck(); NativeOpponentFilterUI.Reset(); DestroyWedge();
        if (root != null) UnityEngine.Object.Destroy(root);
        if (settings != null) UnityEngine.Object.Destroy(settings.gameObject);
        tray = null; root = null; settings = null; owner = null; pool = null; poolIdentity = null;
        slotLabel = null; strengthLabel = null; suggested = -1; suggestionMatches = -1; suggestionPool = null;
    }

    private static string DropRefusal => Word("picker.opponent-invalid-deck", "Choose a complete saved deck or loaner that is playable in this format.");

    internal static string Word(string id, string display) => LocalUiText.Get(id, display);
    internal static void Notice(string reason) => DialogManager.Get()?.ShowPopup(new AlertPopup.PopupInfo
    {
        m_headerText = Word("picker.opponent-deck", "Opponent’s Deck"),
        m_text = reason,
        m_responseDisplay = AlertPopup.ResponseDisplay.OK
    });

#if !SOLOSTONE_RELEASE
    internal static JsonNode State() => new JsonNode
    {
        { "visible", Settings != null }, { "pool", pool }, { "neuralAvailable", SupportsNeural },
        { "mode", EffectiveMode }, { "strength", held >= 0 ? held : owner?.CasualAiStrength ?? 0 },
        { "suggested", suggested }, { "chosenId", chosenId }, { "chosenKey", chosenKey },
        { "dragging", movingDeck != null }, { "filterClass", NativeOpponentFilterUI.Current.HeroClass },
        { "filterArchetype", NativeOpponentFilterUI.Current.Archetype?.ToString() },
        { "playX", middle.x }, { "playY", middle.y }, { "unit", unit },
        { "slotX", middle.x }, { "slotY", middle.y + unit * CasualPickerLayout.SlotY }
    };
#endif
}
