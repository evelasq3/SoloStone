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
        int Alpha(int x, int y) => ((CasualArt.DialBase + y) * CasualArt.DialWidth + CasualArt.DialWidth / 2 + x) * 4 + 3;
        check(dial.Length == CasualArt.DialWidth * CasualArt.DialHeight * 4
            && dial[Alpha(125, -1)] == 0 && dial[Alpha(-125, -1)] == 0, "only the upper semicircle is painted");
        for (int i = 0; i < levels.Length; i++)
        {
            int setting = CasualPickerLayout.Spoke(levels[i]);
            check(CasualPickerLayout.Difficulty(setting) == levels[i] && CasualPickerLayout.Degrees(setting) == 150 - 60 * i,
                "needle centers on the selected level");
            foreach (int offset in new[] { -28, 0, 28 })
            {
                double angle = (150 - 60 * i + offset) * Math.PI / 180;
                int px = (int)Math.Round(125 * Math.Cos(angle)), py = (int)Math.Round(125 * Math.Sin(angle));
                check(CasualPickerLayout.OnDial(px, py) && CasualPickerLayout.Setting(px, py) == setting
                    && dial[Alpha(px, py)] == 255, "the whole slice is visible and selects " + levels[i]);
            }
        }
        check(CasualPickerLayout.Setting(124, -4) == CasualPickerLayout.Hard
            && CasualPickerLayout.Setting(-124, -4) == CasualPickerLayout.Easy, "endpoint jitter snaps to Easy or Hard");

        var watch = CasualArt.WatchButton();
        check(watch.Length == 224 * 224 * 4 && !watch.SequenceEqual(CasualArt.WatchButton(disabled: true)),
            "available and disabled spectator buttons have distinct faces");

        var empty = CasualArt.Slot(false);
        var glowing = CasualArt.Slot(true);
        check(empty.Length == CasualPickerLayout.SlotHeight * CasualPickerLayout.SlotWidth * 4
            && !empty.SequenceEqual(glowing), "the drop target lights up while dragging over the slot");
    }
}
