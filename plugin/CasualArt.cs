using System;

// Procedural pixels for the Casual dial and drop slot. Rows run bottom-up for the runtime texture upload.
internal static class CasualArt
{
    internal const int DialWidth = 320, DialHeight = 165;
    internal const int DialBase = 12;
    internal const int NeedleWidth = 20, NeedleHeight = 63;

    internal static byte[] Dial() => Draw(DialWidth, DialHeight, (x, row) =>
    {
        float y = row - DialBase;
        float radius = (float)Math.Sqrt(x * x + y * y);
        float arc = CasualPickerLayout.DialFraction(x, y);
        float edge = Math.Min(y + 3, 5 + Math.Min(radius - CasualPickerLayout.DialInner, CasualPickerLayout.DialOuter - radius));
        if (edge <= 0) return 0;
        if (edge <= 5) return Gold(edge);
        float heat = Math.Max(0, 1 - 2 * Math.Abs(arc - .5f));
        float depth = (radius - CasualPickerLayout.DialInner) / (CasualPickerLayout.DialOuter - CasualPickerLayout.DialInner);
        float light = .75f + .25f * Math.Min(1, 4 * Math.Min(depth, 1 - depth));
        float step = arc * 20;
        if (depth > .78 && Math.Abs(step - Math.Round(step)) < .07) light *= .6f;
        return Rgba((28 + arc * 175 + heat * 50) * light, (95 + heat * 70 - arc * 55) * light,
            (196 * (1 - arc) + 18) * light, 255);
    });

    internal static byte[] Suggestion(int strength) => Draw(DialWidth, DialHeight, (x, row) =>
    {
        float y = row - DialBase;
        float radius = (float)Math.Sqrt(x * x + y * y);
        float distance = Math.Abs(CasualPickerLayout.DialFraction(x, y) - strength / 100f);
        if (radius <= CasualPickerLayout.DialInner || radius >= CasualPickerLayout.DialOuter || y < 0 || distance > .045f) return 0;
        return Rgba(255, 244, 182, 175 * (1 - distance / .045f));
    });

    internal static byte[] Needle() => Draw(NeedleWidth, NeedleHeight, (x, y) =>
    {
        float halfWidth = y < 50 ? 5 + Math.Abs(y - 25) / 9 : (NeedleHeight - y) * .6f;
        float edge = Math.Min(halfWidth - Math.Abs(x), y);
        return edge > 0 ? Gold(edge + (x < 0 ? 5 : 1)) : 0;
    });

    internal static byte[] Slot(bool glow) => Draw((int)CasualPickerLayout.SlotWidth, (int)CasualPickerLayout.SlotHeight, (x, row) =>
    {
        float y = row - CasualPickerLayout.SlotHeight / 2;
        float dx = Math.Abs(x) - CasualPickerLayout.SlotWidth / 2 + 8;
        float dy = Math.Abs(y) - CasualPickerLayout.SlotHeight / 2 + 8;
        float edge = 8 - (float)Math.Sqrt(Math.Max(dx, 0) * Math.Max(dx, 0) + Math.Max(dy, 0) * Math.Max(dy, 0)) - Math.Min(0, Math.Max(dx, dy));
        if (edge <= 0) return 0;
        if (edge < 10)
            return glow ? Rgba(90 + edge * 13, 160 + edge * 8, 255, 255) : Gold(edge);
        return Rgba(56 + row / 9, 22 + row / 15, 19 + row / 20, 240);
    });

    private static byte[] Draw(int width, int height, Func<float, float, uint> paint)
    {
        var rgba = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
            {
                uint pixel = paint(col + .5f - width / 2f, row + .5f);
                int offset = (row * width + col) * 4;
                rgba[offset] = (byte)pixel;
                rgba[offset + 1] = (byte)(pixel >> 8);
                rgba[offset + 2] = (byte)(pixel >> 16);
                rgba[offset + 3] = (byte)(pixel >> 24);
            }
        return rgba;
    }

    private static uint Gold(float edge)
    {
        float shine = Math.Min(1, edge / 4);
        return Rgba(109 + 105 * shine, 65 + 89 * shine, 22 + 49 * shine, 255 * Math.Min(1, edge));
    }

    private static uint Rgba(float r, float g, float b, float a) =>
        (uint)r | (uint)g << 8 | (uint)b << 16 | (uint)a << 24;
}
