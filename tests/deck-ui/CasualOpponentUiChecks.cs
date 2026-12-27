internal static class CasualOpponentUiChecks
{
    internal static void Run(Action<bool, string> check)
    {
        check(CasualPickerLayout.Strength(-125, 0) == 0 && CasualPickerLayout.Strength(0, 125) == 50
            && CasualPickerLayout.Strength(125, 0) == 100, "Casual dial spans 0–100 above Play");
        check(CasualPickerLayout.Strength(-125, -25) == 0 && CasualPickerLayout.Strength(125, -25) == 100,
            "dragging below the endpoints clamps to the ends of the dial");
        check(Enumerable.Range(0, 101).All(value =>
        {
            double radians = Math.PI * (1 - value / 100d);
            return CasualPickerLayout.Strength((float)(125 * Math.Cos(radians)), (float)(125 * Math.Sin(radians))) == value;
        }), "every Casual strength is reachable on the arc");
        check(!CasualPickerLayout.OnDial(0, 0) && !CasualPickerLayout.OnDial(0, 90)
            && CasualPickerLayout.OnDial(0, 125) && !CasualPickerLayout.OnDial(0, -125), "dial input clears the Play center");
        check(CasualPickerLayout.OnSlot(0, CasualPickerLayout.SlotY) && !CasualPickerLayout.OnSlot(0, 0)
            && !CasualPickerLayout.OnSlot(CasualPickerLayout.SlotWidth, CasualPickerLayout.SlotY),
            "only the visible deck slot accepts the drop");
        check(!CasualPickerLayout.StartsDrag(0, 0, 7, 7) && CasualPickerLayout.StartsDrag(0, 0, 10, 10),
            "press jitter is not a deck drag");
        check(new[] { (1280, 720), (1920, 1080), (2560, 1080) }.All(view =>
        {
            float y = view.Item2 * .12f;
            float unit = CasualPickerLayout.Unit(view.Item1 * .55f, y, view.Item1, view.Item2);
            return unit > 0 && y + (CasualPickerLayout.SlotY + CasualPickerLayout.SlotHeight / 2) * unit < view.Item2;
        }), "opponent slot fits common and ultrawide picker bounds");

        // Actual Mac client area in the reported 735 x 461 window, excluding the title bar.
        foreach (float scale in new[] { 1f, 2f, 4f })
        {
            float unit = CasualPickerLayout.Unit(552 * scale, 78 * scale, 735 * scale, 446 * scale);
            float slot = 383 * scale - CasualPickerLayout.SlotY * unit;
            float half = CasualPickerLayout.SlotHeight * unit / 2;
            float button = 383 * scale - CasualPickerLayout.SettingsY * unit;
            check(slot - half > 60 * scale && slot + half < button - 13 * scale
                && button + 13 * scale < 139 * scale, "slot and button clear the format selector and selected hero");
            check(!CasualPickerLayout.OnSlot(0, CasualPickerLayout.SettingsY), "button clicks cannot start deck drags");
        }
        check(CasualPickerLayout.LabelScale(0) == 1 && CasualPickerLayout.LabelScale(110) == 1
            && CasualPickerLayout.LabelScale(248) * 248 <= CasualPickerLayout.SlotWidth - 55
            && CasualPickerLayout.LabelScale(480) * 480 <= CasualPickerLayout.SlotWidth - 55,
            "long opponent names stay inside the slot without stretching short names");

        var dial = CasualArt.Dial();
        int pixel = ((CasualArt.DialBase + 125) * CasualArt.DialWidth + CasualArt.DialWidth / 2) * 4 + 3;
        check(dial.Length == CasualArt.DialWidth * CasualArt.DialHeight * 4 && dial[pixel] == 255,
            "the dial texture has a visible ring and exact upload size");
        check(CasualArt.Suggestion(50)[pixel] > 0 && CasualArt.Suggestion(0)[pixel] == 0,
            "the independent suggestion wedge highlights its own strength");
    }
}
