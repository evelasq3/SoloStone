using System;

// Rows run bottom-up for the runtime texture upload.
internal static class CasualArt
{
    internal const int DialWidth = 320, DialHeight = 164, DialBase = 4;
    internal const int NeedleWidth = 24, NeedleHeight = 40;
    internal const float NeedleRadius = 124;
    private static readonly int[,] Heat = { {28,95,196}, {58,165,216}, {143,180,140},
        {217,181,69}, {221,106,29}, {168,26,16} };

    internal static byte[] Dial(bool neural = true) => Draw(DialWidth, DialHeight, (x, row) =>
    {
        float y = row - DialBase;
        float radius = (float)Math.Sqrt(x * x + y * y);
        float edge = 6 + Math.Min(radius - CasualPickerLayout.DialInner, CasualPickerLayout.DialOuter - radius);
        if (edge <= 0 || y < 0) return 0;
        if (edge < 6) return Brass(edge, radius > NeedleRadius);
        if (y < 4) return Brass(y + 1, false);
        if (Math.Abs(x) < 2) return Brass(3 + x, true);
        float light = Math.Min(1, .58f + (edge - 6) * .06f);
        if (x < 0)
        {
            int spoke = CasualPickerLayout.Setting(x, y, false) - CasualPickerLayout.Easy;
            float offset = (float)(Math.Atan2(y, -x) - Math.PI * (1 + 2 * spoke) / 12);
            float along = offset * radius;
            float seam = (.2617994f - Math.Abs(offset)) * radius;
            if (seam < 3) return Brass(1 + seam, offset < 0);
            for (int i = 0; i <= spoke; ++i)
            {
                float dx = along - (2 * i - spoke) * 8, dy = radius - NeedleRadius;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy);
                if (distance < 6) return Brass(6 - distance, dy > 0);
            }
            if (Math.Abs(along) < 2) return Gold(3);
            light *= .83f + .16f * (float)Math.Cos(offset * 5);
            return Rgba((40 + 34 * spoke) * light, (86 - 17 * spoke) * light, (92 - 32 * spoke) * light, 255);
        }
        float arc = CasualPickerLayout.DialFraction(x, y);
        if (radius > 130 && Math.Abs(arc * 10 - Math.Round(arc * 10)) < .065) light *= .32f;
        if (!neural) return Rgba(67 * light, 56 * light, 52 * light, 255);
        int k = Math.Min(4, (int)(arc * 5));
        float mix = arc * 5 - k;
        float Channel(int c) => (Heat[k,c] * (1 - mix) + Heat[k + 1,c] * mix) * light;
        return Rgba(Channel(0), Channel(1), Channel(2), 255);
    });

    private static uint Brass(float edge, bool lit)
    {
        float shine = edge < 1 ? 0 : edge < 3 ? (lit ? 1 : .67f) : edge < 5 ? .48f : .12f;
        return Rgba(57 + 198 * shine, 30 + 185 * shine, 14 + 125 * shine, 255 * Math.Min(1, edge));
    }

    internal static byte[] Suggestion(int strength) => Draw(DialWidth, DialHeight, (x, row) =>
    {
        float y = row - DialBase;
        float radius = (float)Math.Sqrt(x * x + y * y);
        float distance = Math.Abs(CasualPickerLayout.DialFraction(x, y) - (strength - 1) / 99f);
        if (radius <= CasualPickerLayout.DialInner || radius >= CasualPickerLayout.DialOuter || x < 0 || y < 0 || distance > .045f) return 0;
        return Rgba(255, 244, 182, 175 * (1 - distance / .045f));
    });

    internal static byte[] Needle() => Draw(NeedleWidth, NeedleHeight, (x, y) =>
    {
        float edge = Math.Min(Math.Min(y, NeedleHeight - y), Math.Min(11, 1 + (NeedleHeight - y) * .44f) - Math.Abs(x));
        if (edge <= 0) return 0;
        float gem = Math.Abs(x) + Math.Abs(y - 12) * .81f;
        if (gem < 7) return gem > 5 ? Rgba(72, 32, 12, 255) : x < 0 ? Rgba(255, 254, 210, 255) : Rgba(255, 172, 36, 255);
        return Brass(Math.Min(4, edge), x < 0);
    });

    internal static byte[] WatchButton(bool disabled = false) => Draw(224, 224, (x, row) =>
    {
        float y = row - 112;
        float r = (float)Math.Sqrt(x * x + y * y);
        if (r > 109) return 0;
        if (disabled)
        {
            float stone = r > 105 || r > 88 && r < 94 ? 34 : r > 94 ? 102 + y / 5 : 88 - r / 3;
            return Rgba(stone, stone, stone, 255);
        }
        if (r > 105 || r > 88 && r < 94) return Rgba(51, 29, 18, 255);
        if (r > 94) return Brass(Math.Min(105 - r, r - 94) + 1, y > x);
        if (r > 81) return Rgba(75, 212, 255, 255);
        float glow = Math.Max(0, 1 - r / 81);
        float shine = (float)Math.Exp(-((x + 29) * (x + 29) + (y - 44) * (y - 44)) / 690);
        return Rgba(13 + 26 * glow + 124 * shine, 43 + 82 * glow + 95 * shine,
            Math.Min(255, 109 + 125 * glow + 100 * shine), 255);
    });

    internal static byte[] Slot(bool glow) => Draw((int)CasualPickerLayout.SlotWidth, (int)CasualPickerLayout.SlotHeight, (x, row) =>
    {
        float y = row - CasualPickerLayout.SlotHeight / 2;
        float dx = CasualPickerLayout.SlotWidth / 2 - Math.Abs(x);
        float dy = CasualPickerLayout.SlotHeight / 2 - Math.Abs(y);
        float edge = Math.Min(dx, dy);
        if (edge < 4) return Brass(edge + 1, y < 0);
        if (glow && edge < 10) return Rgba(65, 173, 255, 255);
        float rule = Math.Min(edge - 14, dx + dy - 39);
        if (Math.Abs(rule) < 2) return Rgba(195, 133, 54, 255);
        return Rgba(91 + row * .25f, 21, 19, 248);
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
