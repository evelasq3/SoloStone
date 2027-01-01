using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

internal sealed class NativeOpponentFilterUI : ButtonListMenu
{
    private static NativeOpponentFilterUI menu;
    private static Action pending;
    private static bool openedFromOptions;
    private readonly List<UIBButton> rows = new List<UIBButton>();
    private bool ownsDialog;
    private static readonly FieldInfo AllButtons = AccessTools.Field(typeof(ButtonListMenu), "m_allButtons");
    private static readonly FieldInfo MenuHeader = AccessTools.Field(typeof(ButtonListMenuDef), "m_headerText");
    private static readonly string[] classes =
    {
        "DEATHKNIGHT", "DEMONHUNTER", "DRUID", "HUNTER", "MAGE", "PALADIN",
        "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR"
    };

    internal static bool IsOpen => menu != null && menu.ownsDialog;
    internal static OpponentDeckFilter Current { get; private set; } = new OpponentDeckFilter();

    protected override void Awake()
    {
        m_showAnimation = false;
        base.Awake();
        gameObject.SetActive(false);
    }

    protected override List<UIBButton> GetButtons() => rows;
    protected override void OnBlockerRelease(UIEvent e) => Close();
    protected override void OnDestroy()
    {
        Hide();
        base.OnDestroy();
    }

    public override void Show(bool playSound = true)
    {
        int before = DeckExperience.GameDialogCount;
        try { base.Show(playSound); ownsDialog = true; }
        catch
        {
            ownsDialog = DeckExperience.GameDialogCount > before;
            Hide();
            throw;
        }
    }

    public override void Hide()
    {
        try
        {
            if (ownsDialog) base.Hide();
            else gameObject.SetActive(false);
        }
        finally { ownsDialog = false; }
    }

    internal static void Open(bool fromOptions = false)
    {
        if (IsOpen || !(fromOptions ? NativeCasualOpponentUI.PickerOptionsWanted() : NativeCasualOpponentUI.CanEdit)) return;
        openedFromOptions = fromOptions;
        if (menu == null) menu = new GameObject("SoloStoneCasualOpponentMenu").AddComponent<NativeOpponentFilterUI>();
        menu.Main();
    }

    internal static void Update()
    {
        var action = pending;
        pending = null;
        action?.Invoke();
    }

    internal static void Close()
    {
        pending = null;
        if (menu != null && menu.ownsDialog) menu.Hide();
        if (openedFromOptions)
        {
            openedFromOptions = false;
            NativeOptionsPanels.ReturnFromPace();
        }
    }

    internal static void Discard()
    {
        openedFromOptions = false;
        Close();
        if (menu != null) UnityEngine.Object.Destroy(menu.gameObject);
        menu = null;
    }

    private void Page(string header, Action build)
    {
        if (ownsDialog) Hide();
        (AllButtons.GetValue(this) as List<UIBButton>)?.Clear();
        foreach (var row in rows)
        {
            row.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(row.gameObject);
        }
        rows.Clear();
        ProfileFormKit.SetText(MenuHeader.GetValue(m_menu) as Component, header);
        build();
        Show(false);
    }

    private void Row(string id, string label, Action action, bool enabled = true)
    {
        var row = CreateMenuButton("picker.opponent-" + id, label, _ => { if (IsOpen && enabled && !NativeCasualOpponentUI.Saving) pending = action; });
        row.name = "picker.opponent-" + id;
        NativeButtonKit.FitOrThrow(row, label, 1.4f);
        row.SetText(label);
        row.SetEnabled(enabled);
        if (!enabled) NativeButtonTint.Apply(row, NativeButtonTint.Tint.Grey);
        rows.Add(row);
    }

    protected override void LayoutMenu()
    {
        var container = m_menu.m_buttonContainer;
        container.ClearSlices();
        foreach (var row in rows)
        {
            row.gameObject.SetActive(true);
            container.AddSlice(row.gameObject, Vector3.zero, Vector3.zero, false, true, false, false);
        }
        container.UpdateSlices();
        LayoutMenuBackground();
        var camera = NativeUiTree.PhoneOrLayerCameraOf(m_menu.gameObject);
        if (camera == null || rows.Count == 0) return;
        var pass = NativeUiTree.PhoneRenderPassOf(m_menu.gameObject);
        var bounds = DeckLayout.ScreenRect(m_menu.gameObject, camera, pass);
        float rowHeight = DeckLayout.ScreenRect(rows[0].gameObject, camera, pass).height;
        if (bounds.width <= 0 || bounds.height <= 0 || rowHeight <= 0) return;
        var fit = ProfileMenuGeometry.Place(Screen.width, Screen.height, rowHeight, bounds.width, bounds.height);
        m_menu.transform.localScale *= fit.Scale;
        bounds = DeckLayout.ScreenRect(m_menu.gameObject, camera, pass);
        NativeUiTree.MoveOnScreen(m_menu.transform, camera, pass, bounds.center, new Vector2(fit.CenterX, fit.CenterY));
    }

    private void Main()
    {
        LocalProfile profile = LocalLadder.Profile;
        if (profile == null) { Close(); return; }
        Page(Word("settings", "Opponent Settings"), () =>
        {
            bool neural = NativeCasualOpponentUI.EffectiveMode == NpcAiPolicy.Neural;
            string mode = neural ? Word("neural", "Neural") : Word("heuristic", "Heuristic");
            Row("ai-mode", LocalUiText.Format("picker.opponent-ai-mode", "AI mode · {0}", mode), () =>
            {
                NativeCasualOpponentUI.ChangeAi(neural ? NpcAiPolicy.Heuristic : NpcAiPolicy.Neural,
                    profile.CasualAiStrength, profile.CasualDifficulty, Main);
            }, NativeCasualOpponentUI.SupportsNeural);
            if (!NativeCasualOpponentUI.SupportsNeural)
                Row("actual-mode", Word("heuristic-pool", "Uses Heuristic in this format"), null, false);
            if (!neural)
                Row("difficulty", SaveMenuText.Level(profile.CasualDifficulty), () =>
                {
                    int spoke = CasualPickerLayout.Spoke(profile.CasualDifficulty);
                    string next = CasualPickerLayout.Difficulty(spoke == CasualPickerLayout.Hard ? CasualPickerLayout.Easy : spoke + 1);
                    NativeCasualOpponentUI.ChangeAi(NpcAiPolicy.Heuristic, profile.CasualAiStrength, next, Main);
                });

            if (neural && NativeCasualOpponentUI.SupportsNeural)
                Row("strength", LocalUiText.Format("picker.opponent-strength-menu", "Strength · {0}", profile.CasualAiStrength), Strength);
            Row("filter", Word("catalog-filter", "Filter opponent decks"), Criteria);
            if (openedFromOptions && NativeCasualOpponentUI.HasSelectedDeck)
                Row("use-selected-deck", Word("use-selected", "Use selected deck as opponent"), () =>
                {
                    string refusal = NativeCasualOpponentUI.UseSelectedDeck();
                    if (refusal == null) Main();
                    else Page(refusal, () => Row("back", BackLabel(), Main));
                });
            if (NativeCasualOpponentUI.HasDeck)
                Row("clear-deck", LocalUiText.Format("picker.opponent-clear-deck", "Clear deck · {0}", NativeCasualOpponentUI.ChosenName), () =>
                {
                    NativeCasualOpponentUI.ClearDeck(); Main();
                });
            Row("close", NativeStrings.Get("GLOBAL_BUTTON_CLOSE", "Close"), Close);
        });
    }

    private void Strength()
    {
        LocalProfile profile = LocalLadder.Profile;
        int strength = profile.CasualAiStrength;
        int suggested = NativeCasualOpponentUI.Suggested;
        Page(LocalUiText.Format("picker.opponent-strength-menu", "Strength · {0}", strength), () =>
        {
            foreach (int amount in new[] { -10, -1, 1, 10 })
            {
                int value = Math.Max(1, Math.Min(100, strength + amount));
                string label = amount.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture);
                Row("strength-" + label, label, () => { NativeCasualOpponentUI.ChangeAi(NpcAiPolicy.Neural, value, profile.CasualDifficulty, Strength); }, value != strength);
            }
            if (suggested >= 0)
                Row("suggested-strength", LocalUiText.Format("picker.opponent-use-suggestion", "Use suggested strength · {0}", suggested), () =>
                { NativeCasualOpponentUI.ChangeAi(NpcAiPolicy.Neural, suggested, profile.CasualDifficulty, Strength); });
            Row("back", BackLabel(), Main);
        });
    }

    private void Criteria()
    {
        int count = NativeCasualOpponentUI.FilterCount(Current);
        string header = count == 0 ? Word("filter-empty", "No matches · Random opponent")
            : LocalUiText.Format("picker.opponent-filter-count", "Opponent decks · {0}", count);
        if (NativeCasualOpponentUI.HasDeck) header = Word("filter-chosen", "Filter · Chosen deck takes priority");
        Page(header, () =>
        {
            Row("class", LocalUiText.Format("picker.opponent-class", "Class · {0}", ClassName(Current.HeroClass)), () => Classes(0));
            Row("archetype", LocalUiText.Format("picker.opponent-archetype", "Archetype · {0}", ArchetypeName(Current.Archetype)), Archetypes);
            Row("reset-filter", Word("clear-filter", "Clear filter"), () => { Current = new OpponentDeckFilter(); Criteria(); }, Current.Active);
            Row("back", BackLabel(), Main);
        });
    }

    private void Classes(int start) => Page(Word("filter-class", "Opponent Class"), () =>
    {
        Row("class-any", Word("any", "Any"), () => { Current = new OpponentDeckFilter(null, Current.Archetype); Criteria(); });
        for (int i = start; i < Math.Min(start + 6, classes.Length); i++)
        {
            string code = classes[i];
            Row("class-" + code, ClassName(code), () => { Current = new OpponentDeckFilter(code, Current.Archetype); Criteria(); });
        }
        Row("class-page", start == 0 ? Word("more-classes", "More classes") : Word("previous-classes", "Previous classes"),
            () => Classes(start == 0 ? 6 : 0));
        Row("back", BackLabel(), Criteria);
    });

    private void Archetypes() => Page(Word("filter-archetype", "Opponent Archetype"), () =>
    {
        Row("archetype-any", Word("any", "Any"), () => { Current = new OpponentDeckFilter(Current.HeroClass); Criteria(); });
        foreach (DeckArchetype value in Enum.GetValues(typeof(DeckArchetype)))
            Row("archetype-" + value, ArchetypeName(value), () => { Current = new OpponentDeckFilter(Current.HeroClass, value); Criteria(); });
        Row("back", BackLabel(), Criteria);
    });

    private static string ClassName(string code)
    {
        if (code == null) return Word("any", "Any");
        string name = code == "DEATHKNIGHT" ? "Death Knight" : code == "DEMONHUNTER" ? "Demon Hunter"
            : code.Substring(0, 1) + code.Substring(1).ToLowerInvariant();
        return NativeStrings.ClassName(name);
    }

    private static string ArchetypeName(DeckArchetype? archetype) => archetype.HasValue
        ? Word("archetype-" + archetype.Value.ToString().ToLowerInvariant(), archetype.Value.ToString())
        : Word("any", "Any");

    private static string BackLabel() => NativeStrings.Get("GLOBAL_BACK", "Back");

    private static string Word(string id, string display) => LocalUiText.Get("picker.opponent-" + id, display);

}
