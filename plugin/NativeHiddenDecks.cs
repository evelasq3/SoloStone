using System;
using System.Collections.Generic;
using UnityEngine;

internal static partial class NativeUIProbe
{
    private const int HiddenRows = 6;
    private static bool showHidden;
    private static int hiddenPage;
    private static (LocalProfile Save, int Decks) hiddenOf;
    private static IReadOnlyList<LocalCustomDeck> hiddenDecks;

    private static GUIStyle closedPacksStyle;
    internal static void DrawClosedPacks()
    {
        if (!active || !ready || replayRunning || SceneMgr.Get()?.GetMode() != SceneMgr.Mode.PACKOPENING) return;
        int count = Profile.ClosedPacks;
        if (count <= 0) return;
        if (closedPacksStyle == null) closedPacksStyle = new GUIStyle(GUI.skin.button);
        float scale = Screen.height / 720f;
        closedPacksStyle.fontSize = Mathf.RoundToInt(18 * scale);
        GUI.Label(new Rect((Screen.width - 640 * scale) / 2, Screen.height - 54 * scale, 640 * scale, 34 * scale),
            LocalUiText.Format("era.packs.closed", "Packs that can't be opened in this patch: {0}", count), closedPacksStyle);
    }

    internal static void DrawHiddenDecks()
    {
        var profile = Profile;
        if (!active || !ready || profile == null || !CurrentCollectionScene() || CollectionManager.Get()?.IsInEditMode() != false)
        {
            showHidden = false;
            return;
        }
        if (hiddenOf != (profile, profile.CustomDeckCount))
        {
            hiddenDecks = profile.HiddenDecks;
            hiddenOf = (profile, profile.CustomDeckCount);
        }
        if (hiddenDecks.Count == 0) { showHidden = false; return; }
        Matrix4x4 saved = GUI.matrix;
        try
        {
            float scale = Screen.height / 720f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            HiddenDeckPanel(profile);
        }
        finally { GUI.matrix = saved; }
    }

    private static void HiddenDeckPanel(LocalProfile profile)
    {
        const float x = 68, bottom = 688;
        string title = LocalUiText.Format("era.decks.hidden", "Hidden decks ({0})", hiddenDecks.Count);
        if (GUI.Button(new Rect(x, bottom, 245, 30), title, GUI.skin.button)) showHidden = !showHidden;
        if (!showHidden) return;
        int last = (hiddenDecks.Count - 1) / HiddenRows;
        hiddenPage = Math.Min(hiddenPage, last);
        int height = 32 + 46 * Math.Min(HiddenRows, hiddenDecks.Count - hiddenPage * HiddenRows) + (last > 0 ? 34 : 0);
        float y = bottom - height - 3;
        var panel = new Rect(x, y, 345, height);
        Color tint = GUI.color;
        GUI.color = new Color(.12f, .08f, .05f, .96f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = tint;
        GUI.Label(panel, "", GUI.skin.button);
        GUI.Label(new Rect(x + 8, y + 2, 329, 24), title, GUI.skin.label);
        for (int i = 0; i < HiddenRows && hiddenPage * HiddenRows + i < hiddenDecks.Count; i++)
        {
            var deck = hiddenDecks[hiddenPage * HiddenRows + i];
            string label = deck.Name + " · " + NativeStrings.ClassName(LocalCoreProgression.ClassName(deck.Hero));
            if (!GUI.Button(new Rect(x + 8, y + 27 + i * 46, 329, 44), label + "\n" + LocalUiText.Get("era.decks.hidden-cards", "Cards unavailable in this patch"), GUI.skin.button)) continue;
            showHidden = false;
            DialogManager.Get()?.ShowPopup(new AlertPopup.PopupInfo {
                m_headerText = title,
                m_text = LocalUiText.Format("era.decks.delete", "Delete {0}?", label),
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_keyboardEscIsCancel = true,
                m_responseCallback = (response, data) => {
                    if (response != AlertPopup.Response.CONFIRM || Profile != profile) return;
                    try { profile.DeleteDraft(deck.Id); }
                    catch (Exception error) { ReportDeckError("delete", deck.Id, error); }
                }
            });
        }
        if (last == 0) return;
        if (hiddenPage > 0 && GUI.Button(new Rect(x + 8, y + height - 34, 70, 28), "‹", GUI.skin.button)) hiddenPage--;
        GUI.Label(new Rect(x + 145, y + height - 34, 85, 28), (hiddenPage + 1) + " / " + (last + 1), GUI.skin.label);
        if (hiddenPage < last && GUI.Button(new Rect(x + 267, y + height - 34, 70, 28), "›", GUI.skin.button)) hiddenPage++;
    }
}
