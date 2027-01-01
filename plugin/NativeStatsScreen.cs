using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using static MatchOverlay;

// The Stats screen: how each deck has done, from the profile's settled matches (LocalProfile.DeckStatsBook, DeckStats). It opens
// from the Stats button stacked above Help in the main screen's bottom-right corner (NativeHelpUI). The screen itself is IMGUI over
// the main screen, with an input blocker under it so clicks don't reach the box: the deck list on the left, the chosen deck on the
// right (its record overall, by mode and by opponent class, its cards' win rates over card art tiles, its recent games). Close, Escape
// or leaving the main screen closes it. Every path fails closed: a broken screen closes with one warning.
internal static class NativeStatsScreen
{
    internal const string ButtonObject = "SoloStoneStatsButton", ButtonLabel = "Stats", HomeId = "home.stats";
    private static ManualLogSource log;
    private static bool open;
    private static IReadOnlyList<DeckStatsEntry> book;
    private static int selected, cachedDetailIndex = -1;
    private static readonly GUIContent EmptyContent = new GUIContent();
    private static readonly string[] ColumnNames = { "Mulligan", "Kept", "Drawn", "Played", "Games played" };
    private static string[] cachedDeckSubtitles;
    private struct CachedClassChip
    {
        internal string Label, RateText;
        internal Color RateColor;
    }
    private struct CachedCardStatRow
    {
        internal string OpeningRate, KeptText, DrawnRate, PlayedRate, PlayedCountText;
        internal Color OpeningColor, DrawnColor, PlayedColor;
    }
    private struct CachedRecentGame
    {
        internal string ResultText, SummaryText, DayText;
        internal Color ResultColor;
    }
    private static CachedClassChip[] cachedClassChips;
    private static List<CardRow> cachedCardRows;
    private static string[] cachedCardCosts;
    private static CachedCardStatRow[] cachedCardStats;
    private static CachedRecentGame[] cachedRecentGames;
    private static string cachedModesLine, cachedTrackedLabel;
    private static float listScroll, detailScroll, listHeight, detailHeight;
    private static int dragPane;
    private static float dragStartY, dragLastY;
    private static bool dragged;
    private static GameObject blocker;

    internal static bool IsOpen => open;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        harmony.Patch(AccessTools.Method(typeof(BnetBar), "HandleEscapeKey") ?? throw new MissingMethodException("BnetBar", "HandleEscapeKey"),
            prefix: new HarmonyMethod(typeof(NativeStatsScreen), nameof(BeforeEscape)));
    }

    // HarmonyX runs every prefix: a key an earlier one took (NativeReportUI) is not handled again.
    private static bool BeforeEscape(ref bool __result, bool __runOriginal)
    {
        if (!__runOriginal) return false;
        if (!open) return true;
        Close("escape");
        __result = true;
        return false;
    }

    internal static void Open()
    {
        try
        {
            var profile = LocalLadder.Profile ?? throw new InvalidOperationException("no profile");
            book = profile.DeckStatsBook();
            selected = 0; cachedDetailIndex = -1; listScroll = detailScroll = 0; dragPane = 0; dragged = false;
            cachedDeckSubtitles = book.Select(entry => DeckStatsText.ClassName(entry.Class) + "   " + DeckStatsText.Record(entry.Stats.Wins, entry.Stats.Losses)).ToArray();
            var box = Box.Get();
            Camera view = box == null ? null : NativeUiTree.PhoneOrLayerCameraOf(box.gameObject);
            if (view != null && blocker == null)
            {
                blocker = CameraUtils.CreateInputBlocker(view, "SoloStoneStatsInputBlocker", box, box, 10f);
                if (blocker != null) blocker.layer = box.gameObject.layer;
            }
            if (blocker == null) throw new InvalidOperationException("no input blocker");
            open = true;
            log?.LogInfo("STATS_SCREEN open decks=" + book.Count + " blocker=" + (blocker != null));
        }
        catch (Exception error) { log?.LogWarning("STATS_SCREEN can't open: " + error.Message); Close("error"); }
    }

    internal static void Close(string why)
    {
        open = false; book = null; cachedDetailIndex = -1; cachedDeckSubtitles = null; cachedClassChips = null; cachedCardRows = null; cachedCardCosts = null; cachedCardStats = null; cachedRecentGames = null; dragPane = 0; dragged = false;
        if (blocker != null) UnityEngine.Object.Destroy(blocker);
        blocker = null;
        try { CardArt.Clear(); } catch (Exception) { }
        log?.LogInfo("STATS_SCREEN closed (" + why + ")");
    }

    // Called from OfflineProbe.Update: the screen belongs to the main screen.
    internal static void Tick()
    {
        if (!open) return;
        var scenes = SceneMgr.Get();
        if (scenes == null || scenes.GetMode() != SceneMgr.Mode.HUB) Close("left the main screen");
    }

    // Drawing. Sizes are shares of the screen height, like the deck tracker's.
    private static GUIStyle title, heading, body, small, rate, button, hidden;
    private static int styleLine;
    private static int styleFontVersion;
    private static Texture2D backdrop, panel, border, rowFill, rowSelected, chip;
    private static readonly Color Gold = new Color(.86f, .7f, .36f);

    private static void Styles(int line)
    {
        int fontVersion = MatchOverlay.FontVersion();
        if (title != null && styleLine == line && styleFontVersion == fontVersion) return;
        backdrop = backdrop ?? Solid(new Color(0f, 0f, 0f, .62f));
        panel = panel ?? Solid(new Color(.06f, .07f, .1f, .97f));
        border = border ?? Solid(Gold);
        rowFill = rowFill ?? Solid(new Color(.1f, .11f, .15f, 1f));
        rowSelected = rowSelected ?? Solid(new Color(.2f, .25f, .38f, 1f));
        chip = chip ?? Solid(new Color(.1f, .11f, .15f, 1f));
        title = Label(Mathf.RoundToInt(line * 1.15f), new Color(1f, .9f, .65f));
        heading = Label(Mathf.RoundToInt(line * .8f), Gold);
        body = Label(Mathf.RoundToInt(line * .66f), new Color(.93f, .93f, .95f));
        small = Label(Mathf.RoundToInt(line * .55f), new Color(.75f, .78f, .84f));
        rate = Label(Mathf.RoundToInt(line * .64f), Color.white);
        button = Label(Mathf.RoundToInt(line * .7f), Color.white);
        hidden = new GUIStyle();
        styleLine = line;
        styleFontVersion = fontVersion;
    }

    // Called from OfflineProbe.OnGUI.
    internal static void Draw()
    {
        if (!open) return;
        try
        {
            var current = Event.current;
            bool repaint = current.type == EventType.Repaint;
            MatchOverlay.WithLocalizedFont(() =>
            {
                float h = Screen.height, w = Screen.width, line = h * NativeMatchTracker.TextShare;
                Styles(Mathf.Max(8, Mathf.RoundToInt(line)));
                if (repaint) GUI.DrawTexture(new Rect(0, 0, w, h), backdrop);
                float pw = Mathf.Min(w * .94f, h * 1.8f), ph = h * .86f, px = (w - pw) / 2, py = (h - ph) / 2, pad = line * .8f;
                var frame = new Rect(px, py, pw, ph);
                if (repaint)
                {
                    GUI.DrawTexture(frame, panel);
                    Outline(frame, Mathf.Max(2f, line * .08f));
                    Text(new Rect(px + pad, py + pad * .6f, pw, line * 1.6f), "Deck Stats", title, Align.Left);
                }
                var close = new Rect(px + pw - pad - line * 4.2f, py + pad * .7f, line * 4.2f, line * 1.4f);
                if (Button(close, NativeStrings.Get("GLOBAL_BUTTON_CLOSE", "Close"), repaint)) { Close("close button"); return; }

                float top = py + pad * .6f + line * 2.1f, bottom = py + ph - pad;
                if (book == null || book.Count == 0)
                {
                    if (repaint) Text(new Rect(px + pad, top, pw - pad * 2, line * 1.4f), "No finished games yet. Play a match and your decks show up here.", body, Align.Left);
                    return;
                }
                selected = Mathf.Clamp(selected, 0, book.Count - 1);
                var list = new Rect(px + pad, top, pw * .27f, bottom - top);
                var detail = new Rect(list.xMax + pad, top, px + pw - pad - list.xMax - pad, bottom - top);
                EnsureDetailCache(selected, book[selected]);
                listHeight = book.Count * (line * 2.3f);
                detailHeight = MeasureDetailHeight(line);
                bool listTap = HandleScroll(current, list, detail, line);
                DeckList(list, line, listTap, repaint);
                if (repaint)
                {
                    Detail(detail, book[selected], line);
                    DrawScrollbar(list, listScroll, listHeight, line);
                    DrawScrollbar(detail, detailScroll, detailHeight, line);
                }
            });
        }
        catch (Exception error)
        {
            log?.LogWarning("STATS_SCREEN closed after an error: " + error);
            Close("error");
        }
    }

    // Both mouse wheel and pointer/touch drag scroll either pane; returns true only on a non-drag release that started in the deck list.
    private static bool HandleScroll(Event current, Rect list, Rect detail, float line)
    {
        float listMax = Mathf.Max(0, listHeight - list.height), detailMax = Mathf.Max(0, detailHeight - detail.height);
        listScroll = Mathf.Clamp(listScroll, 0, listMax);
        detailScroll = Mathf.Clamp(detailScroll, 0, detailMax);
        if (current.type == EventType.ScrollWheel)
        {
            float step = current.delta.y * line * .9f;
            if (list.Contains(current.mousePosition)) { listScroll = Mathf.Clamp(listScroll + step, 0, listMax); current.Use(); }
            else if (detail.Contains(current.mousePosition)) { detailScroll = Mathf.Clamp(detailScroll + step, 0, detailMax); current.Use(); }
            return false;
        }
        if (current.type == EventType.MouseDown && current.button == 0)
        {
            dragPane = list.Contains(current.mousePosition) ? 1 : detail.Contains(current.mousePosition) ? 2 : 0;
            dragStartY = dragLastY = current.mousePosition.y;
            dragged = false;
            return false;
        }
        if (current.type == EventType.MouseDrag && dragPane != 0)
        {
            float y = current.mousePosition.y;
            if (!dragged && Mathf.Abs(y - dragStartY) > line * .35f) dragged = true;
            if (dragged)
            {
                float dy = dragLastY - y;
                if (dragPane == 1) listScroll = Mathf.Clamp(listScroll + dy, 0, listMax);
                else detailScroll = Mathf.Clamp(detailScroll + dy, 0, detailMax);
                current.Use();
            }
            dragLastY = y;
            return false;
        }
        if (current.type == EventType.MouseUp && dragPane != 0)
        {
            bool tap = current.button == 0 && dragPane == 1 && !dragged;
            bool consume = dragged;
            dragPane = 0; dragged = false;
            if (consume) current.Use();
            return tap;
        }
        return false;
    }

    private static void DrawScrollbar(Rect area, float scroll, float contentHeight, float line)
    {
        if (contentHeight <= area.height + 1f) return;
        float barW = Mathf.Max(3f, line * .18f);
        float thumbH = Mathf.Max(line * 1.2f, area.height * (area.height / contentHeight));
        float ratio = scroll / Mathf.Max(1f, contentHeight - area.height);
        float thumbY = area.y + ratio * (area.height - thumbH);
        GUI.DrawTexture(new Rect(area.xMax - barW, thumbY, barW, thumbH), border);
    }

    private static void DeckList(Rect area, float line, bool allowTap, bool repaint)
    {
        if (!repaint && !allowTap) return;
        GUI.BeginGroup(area, EmptyContent, hidden);
        try
        {
            Event current = Event.current;
            float y = -listScroll, rowHeight = line * 2.3f;
            for (int i = 0; i < book.Count; i++)
            {
                var entry = book[i];
                var row = new Rect(0, y, area.width, rowHeight - line * .2f);
                if (repaint && y + rowHeight > 0 && y < area.height)
                {
                    GUI.DrawTexture(row, i == selected ? rowSelected : rowFill);
                    Text(new Rect(row.x + line * .5f, row.y + line * .15f, row.width - line, line * 1.05f), entry.Name, body, Align.Left);
                    Text(new Rect(row.x + line * .5f, row.y + line * 1.1f, row.width - line, line * .9f),
                        cachedDeckSubtitles[i], small, Align.Left);
                }
                if (allowTap && row.Contains(current.mousePosition))
                {
                    if (i != selected) { selected = i; cachedDetailIndex = -1; detailScroll = 0; CardArt.Clear(); }
                    current.Use();
                }
                y += rowHeight;
            }
            listHeight = y + listScroll;
        }
        finally { GUI.EndGroup(); }
    }

    private static Color ShadeColor(int wins, int games)
    {
        DeckStatsText.Shade(wins, games, out float r, out float g, out float b);
        return new Color(r, g, b);
    }

    private static float MeasureDetailHeight(float line)
    {
        float y = line * 1.3f + line * 1.6f + line * 1.2f;
        int classCount = cachedClassChips?.Length ?? 0;
        if (classCount == 0) y += line * 1.2f;
        else y += ((classCount + 3) / 4) * (line * 1.3f + line * .2f) + line * .4f;
        y += line * 1.2f + line * 1.05f + (cachedCardRows?.Count ?? 0) * (line * 1.35f) + line * .8f;
        y += line * 1.2f + (cachedRecentGames?.Length ?? 0) * (line * 1.15f);
        return y;
    }

    private static void EnsureDetailCache(int index, DeckStatsEntry entry)
    {
        if (cachedDetailIndex == index && cachedClassChips != null && cachedCardRows != null && cachedCardStats != null && cachedRecentGames != null) return;
        var stats = entry.Stats;
        cachedModesLine = DeckStatsText.ClassName(entry.Class) + "     " + DeckStatsText.Record(stats.Wins, stats.Losses)
            + "     Ranked " + stats.RankedWins + "–" + stats.RankedLosses + "     Casual " + stats.CasualWins + "–" + stats.CasualLosses;
        cachedTrackedLabel = stats.TrackedGames == 0 ? "card win rates start with your next game"
            : "over " + stats.TrackedGames + (stats.TrackedGames == 1 ? " game" : " games") + " with card stats";
        var classes = stats.ByClass.OrderByDescending(pair => pair.Value[0] + pair.Value[1]).ThenBy(pair => pair.Key, StringComparer.Ordinal).ToList();
        cachedClassChips = new CachedClassChip[classes.Count];
        for (int i = 0; i < classes.Count; i++)
        {
            var record = classes[i].Value;
            cachedClassChips[i] = new CachedClassChip
            {
                Label = DeckStatsText.ClassName(classes[i].Key) + "  " + record[0] + "–" + record[1],
                RateText = DeckStatsText.Rate(record[0], record[0] + record[1]),
                RateColor = ShadeColor(record[0], record[0] + record[1])
            };
        }
        cachedCardRows = Cards(entry).ToList();
        cachedCardCosts = new string[cachedCardRows.Count];
        cachedCardStats = new CachedCardStatRow[cachedCardRows.Count];
        for (int i = 0; i < cachedCardRows.Count; i++)
        {
            var card = cachedCardRows[i];
            var stat = stats.For(card.Id);
            cachedCardCosts[i] = card.Cost.ToString();
            int openingWins = stat?.OpeningWins ?? 0, openingGames = stat?.OpeningGames ?? 0;
            int drawnWins = stat?.DrawnWins ?? 0, drawnGames = stat?.DrawnGames ?? 0;
            int playedWins = stat?.PlayedWins ?? 0, playedGames = stat?.PlayedGames ?? 0;
            cachedCardStats[i] = new CachedCardStatRow
            {
                OpeningRate = DeckStatsText.Rate(openingWins, openingGames),
                OpeningColor = ShadeColor(openingWins, openingGames),
                KeptText = stat == null || stat.OfferedGames == 0 ? "–" : stat.KeptGames + " of " + stat.OfferedGames,
                DrawnRate = DeckStatsText.Rate(drawnWins, drawnGames),
                DrawnColor = ShadeColor(drawnWins, drawnGames),
                PlayedRate = DeckStatsText.Rate(playedWins, playedGames),
                PlayedColor = ShadeColor(playedWins, playedGames),
                PlayedCountText = playedGames.ToString()
            };
        }
        cachedRecentGames = new CachedRecentGame[stats.Recent.Count];
        for (int i = 0; i < stats.Recent.Count; i++)
        {
            var game = stats.Recent[i];
            bool won = game.Result == "Won";
            string against = game.EffectiveOpponentClass;
            // The installed client exposes a read-only rich-text style. Keep deck names literal in this label.
            string opponent = game.Opponent?.Replace('<', '＜').Replace('>', '＞');
            cachedRecentGames[i] = new CachedRecentGame
            {
                ResultText = DeckStatsText.Result(game.Result),
                ResultColor = won ? new Color(.55f, .9f, .55f) : new Color(1f, .5f, .45f),
                SummaryText = (string.IsNullOrEmpty(against) ? "" : "vs " + DeckStatsText.ClassName(against))
                    + (string.IsNullOrEmpty(opponent) ? "" : " (" + opponent + ")") + "   " + game.Turns + " turns   " + (game.Casual ? "Casual" : "Ranked"),
                DayText = DeckStatsText.Day(game.Settled)
            };
        }
        cachedDetailIndex = index;
    }

    private static void Detail(Rect area, DeckStatsEntry entry, float line)
    {
        EnsureDetailCache(selected, entry);
        GUI.BeginGroup(area, EmptyContent, hidden);
        try
        {
            float y = -detailScroll, width = area.width;
            Text(new Rect(0, y, width, line * 1.3f), entry.Name, heading, Align.Left);
            y += line * 1.3f;
            Text(new Rect(0, y, width, line), cachedModesLine, body, Align.Left);
            y += line * 1.6f;

            // Against each class: chips, four to a row.
            Text(new Rect(0, y, width, line), "Against each class", heading, Align.Left);
            y += line * 1.2f;
            var classes = cachedClassChips;
            if (classes.Length == 0) { Text(new Rect(0, y, width, line), "No opponents recorded yet.", small, Align.Left); y += line * 1.2f; }
            float chipWidth = (width - line * .6f) / 4, chipHeight = line * 1.3f;
            for (int i = 0; i < classes.Length; i++)
            {
                float chipY = y + (i / 4) * (chipHeight + line * .2f);
                if (chipY + chipHeight <= 0 || chipY >= area.height) continue;
                var box = new Rect((i % 4) * (chipWidth + line * .2f), chipY, chipWidth, chipHeight);
                GUI.DrawTexture(box, chip);
                Text(new Rect(box.x + line * .4f, box.y, box.width - line * .8f, box.height), classes[i].Label, body, Align.Left);
                Shaded(new Rect(box.x + line * .4f, box.y, box.width - line * .8f, box.height), classes[i].RateText, classes[i].RateColor, Align.Right);
            }
            if (classes.Length > 0) y += ((classes.Length + 3) / 4) * (chipHeight + line * .2f) + line * .4f;

            // The cards: an art tile and four rates each.
            Text(new Rect(0, y, width, line), NativeStrings.Get("GLUE_STORE_MODE_CARDS", "Cards"), heading, Align.Left);
            Text(new Rect(0, y, width, line), cachedTrackedLabel, small, Align.Right);
            y += line * 1.2f;
            float tileWidth = Mathf.Min(width * .42f, line * 13f), columns = (width - tileWidth - line * .5f) / 5f, tileHeight = line * 1.35f;
            for (int c = 0; c < ColumnNames.Length; c++)
                Text(new Rect(tileWidth + line * .5f + columns * c, y, columns, line), ColumnNames[c], small, Align.Center);
            y += line * 1.05f;
            for (int i = 0; i < cachedCardRows.Count; i++)
            {
                if (y + tileHeight > 0 && y < area.height)
                {
                    var card = cachedCardRows[i];
                    var stat = cachedCardStats[i];
                    NativeMatchTracker.Tile(0, y, tileWidth, tileHeight, card.Id, cachedCardCosts[i], card.Name, card.Copies, card.Legendary);
                    float x = tileWidth + line * .5f;
                    Shaded(new Rect(x, y, columns, tileHeight), stat.OpeningRate, stat.OpeningColor, Align.Center);
                    Plain(new Rect(x + columns, y, columns, tileHeight), stat.KeptText);
                    Shaded(new Rect(x + columns * 2, y, columns, tileHeight), stat.DrawnRate, stat.DrawnColor, Align.Center);
                    Shaded(new Rect(x + columns * 3, y, columns, tileHeight), stat.PlayedRate, stat.PlayedColor, Align.Center);
                    Plain(new Rect(x + columns * 4, y, columns, tileHeight), stat.PlayedCountText);
                }
                y += tileHeight;
            }
            y += line * .8f;

            // Recent games, newest first.
            Text(new Rect(0, y, width, line), "Recent games", heading, Align.Left);
            y += line * 1.2f;
            float recentHeight = line * 1.15f;
            for (int i = 0; i < cachedRecentGames.Length; i++)
            {
                if (y + recentHeight > 0 && y < area.height)
                {
                    var game = cachedRecentGames[i];
                    rate.normal.textColor = game.ResultColor;
                    Text(new Rect(0, y, line * 3f, line), game.ResultText, rate, Align.Left);
                    rate.normal.textColor = Color.white;
                    Text(new Rect(line * 3f, y, width - line * 7f, line), game.SummaryText, body, Align.Left);
                    Text(new Rect(0, y, width, line), game.DayText, small, Align.Right);
                }
                y += recentHeight;
            }
            detailHeight = y + detailScroll;
        }
        finally { GUI.EndGroup(); }
    }

    private struct CardRow { internal string Id, Name; internal int Cost, Copies; internal bool Legendary; }

    // The deck's cards, one row per card with its copies, cheapest first.
    private static IEnumerable<CardRow> Cards(DeckStatsEntry entry) =>
        (entry.Cards ?? new List<string>()).GroupBy(id => id, StringComparer.Ordinal).Select(group => {
            var card = SabberStoneCore.Model.Cards.FromId(group.Key);
            return new CardRow { Id = group.Key, Name = card?.Name ?? group.Key, Cost = card?.Cost ?? 0, Copies = group.Count(),
                Legendary = card?.Rarity == SabberStoneCore.Enums.Rarity.LEGENDARY };
        }).OrderBy(row => row.Cost).ThenBy(row => row.Name, StringComparer.Ordinal);

    private static void Shaded(Rect area, string text, Color color, Align align)
    {
        rate.normal.textColor = color;
        Text(area, text, rate, align);
        rate.normal.textColor = Color.white;
    }

    private static void Plain(Rect area, string text) => Text(area, text, body, Align.Center);

    private static bool Button(Rect area, string text, bool repaint)
    {
        if (repaint)
        {
            GUI.DrawTexture(area, border);
            GUI.DrawTexture(new Rect(area.x + 2, area.y + 2, area.width - 4, area.height - 4), rowSelected);
            Text(area, text, button, Align.Center);
        }
        return GUI.Button(area, "", hidden);
    }

    private static void Outline(Rect area, float thick)
    {
        GUI.DrawTexture(new Rect(area.x, area.y, area.width, thick), border);
        GUI.DrawTexture(new Rect(area.x, area.yMax - thick, area.width, thick), border);
        GUI.DrawTexture(new Rect(area.x, area.y, thick, area.height), border);
        GUI.DrawTexture(new Rect(area.xMax - thick, area.y, thick, area.height), border);
    }
}
