using System;

// Rows run bottom-up for the runtime texture upload.
internal static class CasualArt
{
    private static uint Brass(float edge, bool lit)
    {
        float shine = edge < 1 ? 0 : edge < 3 ? (lit ? 1 : .67f) : edge < 5 ? .48f : .12f;
        return Rgba(57 + 198 * shine, 30 + 185 * shine, 14 + 125 * shine, 255 * Math.Min(1, edge));
    }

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

    private static uint Rgba(float r, float g, float b, float a) =>
        (uint)r | (uint)g << 8 | (uint)b << 16 | (uint)a << 24;
}
