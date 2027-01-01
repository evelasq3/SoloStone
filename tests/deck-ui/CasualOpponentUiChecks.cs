internal static class CasualOpponentUiChecks
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var (width, height) in new[] { (1280, 720), (1920, 1080), (3440, 1440) })
        {
            float scale = height / 720f;
            float x = (CasualPickerLayout.SettingsX(width, height) - width / 2f) / scale;
            check(x - 116 > -40 && x + 116 < 202, "Settings fits between Collection and the opponent tray");
        }
        check(CasualPickerLayout.Setting(-125, 0, true) == CasualPickerLayout.Easy
            && CasualPickerLayout.Setting(0, 125, true) == 1 && CasualPickerLayout.Setting(125, 0, true) == 100,
            "left end is Easy, top is Neural 1, right end is Neural 100");
        check(Enumerable.Range(1, 100).All(value =>
        {
            double radians = CasualPickerLayout.Degrees(value) * Math.PI / 180;
            return radians >= 0 && radians <= Math.PI / 2 &&
                CasualPickerLayout.Setting((float)(125 * Math.Cos(radians)), (float)(125 * Math.Sin(radians)), true) == value;
        }), "every neural strength round-trips on the right quadrant");
        check(!CasualPickerLayout.OnDial(0, 0) && !CasualPickerLayout.OnDial(0, 90)
            && CasualPickerLayout.OnDial(0, 125) && !CasualPickerLayout.OnDial(0, -125),
            "the Play center and lower half are outside the control");
        check(CasualPickerLayout.OnSlot(115, CasualPickerLayout.SlotY)
            && !CasualPickerLayout.OnSlot(0, CasualPickerLayout.StrengthY),
            "the full-width portrait is draggable, the strength caption is not");
        check(CasualPickerLayout.SlotY - CasualPickerLayout.SlotHeight / 2 > CasualPickerLayout.StrengthY + 16
            && CasualPickerLayout.StrengthY - 16 > 600, "strength caption clears both the deck and the hero arch");
        check(CasualPickerLayout.OnSlot(0, CasualPickerLayout.SlotY) && !CasualPickerLayout.OnSlot(0, 0)
            && !CasualPickerLayout.OnSlot(CasualPickerLayout.SlotWidth, CasualPickerLayout.SlotY),
            "only the visible deck slot accepts the drop");
        check(CasualPickerLayout.CoversSlot(CasualPickerLayout.SlotWidth, CasualPickerLayout.SlotY)
            && !CasualPickerLayout.CoversSlot(0, 0), "a held deck covers the slot as soon as they touch");
        check(!CasualPickerLayout.StartsDrag(0, 0, 7, 7) && CasualPickerLayout.StartsDrag(0, 0, 10, 10),
            "press jitter is not a deck drag");
        check(new[] { (1280, 720), (1920, 1080), (2560, 1080) }.All(view =>
        {
            float y = view.Item2 * .12f;
            float unit = CasualPickerLayout.Unit(view.Item1 * .55f, y, view.Item1, view.Item2);
            return unit > 0 && y + (CasualPickerLayout.SlotY + CasualPickerLayout.SlotHeight / 2) * unit < view.Item2;
        }), "opponent slot fits common and ultrawide picker bounds");

        var levels = new[] { NpcDifficultyIds.Easy, NpcDifficultyIds.Medium, NpcDifficultyIds.Hard };
        var dial = CasualArt.Dial();
        var muted = CasualArt.Dial(false);
        int Alpha(int x, int y) => ((CasualArt.DialBase + y) * CasualArt.DialWidth + CasualArt.DialWidth / 2 + x) * 4 + 3;
        check(dial.Length == CasualArt.DialWidth * CasualArt.DialHeight * 4 && dial[Alpha(0, 125)] == 255
            && dial[Alpha(125, -1)] == 0 && dial[Alpha(-125, -1)] == 0, "only the upper semicircle is painted");
        for (int i = 0; i < levels.Length; i++)
        {
            int setting = CasualPickerLayout.Spoke(levels[i]);
            check(CasualPickerLayout.Difficulty(setting) == levels[i] && CasualPickerLayout.Degrees(setting) == 165 - 30 * i,
                "needle centers on the selected level");
            foreach (int offset in new[] { -14, 0, 14 })
            {
                double angle = (165 - 30 * i + offset) * Math.PI / 180;
                int px = (int)Math.Round(125 * Math.Cos(angle)), py = (int)Math.Round(125 * Math.Sin(angle));
                check(CasualPickerLayout.OnDial(px, py) && CasualPickerLayout.Setting(px, py, true) == setting
                    && CasualPickerLayout.Setting(px, py, false) == setting && muted[Alpha(px, py)] == 255
                    && dial[Alpha(px, py)] == 255, "the whole slice is visible and selects " + levels[i]);
            }
        }
        check(CasualPickerLayout.Setting(0, 125, false) == -1 && CasualPickerLayout.Setting(125, 0, false) == -1,
            "only a supported pool enables the right quadrant");
        check(CasualPickerLayout.Setting(124, -4, true) == 100 && CasualPickerLayout.Setting(-124, -4, true) == CasualPickerLayout.Easy,
            "arc endpoints accept a few pixels of jitter");
        check(CasualPickerLayout.Setting(2, 78, true) == 1 && CasualPickerLayout.Setting(78, 2, true) == 100,
            "Neural endpoints are reachable around pixel-rounded boundaries at 720p");
        check(CasualArt.Suggestion(50)[Alpha(88, 88)] > 0 && CasualArt.Suggestion(1)[Alpha(-4, 124)] == 0,
            "the suggestion wedge stays in the Neural quadrant");

        var watch = CasualArt.WatchButton();
        check(watch.Length == 224 * 224 * 4 && !watch.SequenceEqual(CasualArt.WatchButton(disabled: true)),
            "available and disabled spectator buttons have distinct faces");

        var empty = CasualArt.Slot(false);
        var glowing = CasualArt.Slot(true);
        check(empty.Length == CasualPickerLayout.SlotHeight * CasualPickerLayout.SlotWidth * 4
            && !empty.SequenceEqual(glowing), "the drop target lights up while dragging over the slot");
    }
}
