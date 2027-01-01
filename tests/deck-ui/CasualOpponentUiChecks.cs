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

        var empty = CasualArt.Slot(false);
        var glowing = CasualArt.Slot(true);
        check(empty.Length == CasualPickerLayout.SlotHeight * CasualPickerLayout.SlotWidth * 4
            && !empty.SequenceEqual(glowing), "the drop target lights up while dragging over the slot");
    }
}
