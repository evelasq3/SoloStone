using System;

internal static class RewardGlowMask
{
    internal static bool IsCardShadow(string material) =>
        material == "RewardItem_ShadowCard" || material == "RewardItem_ShadowCard (Instance)";

    internal const int Size = 192;
    private const float Outside = .062f, Inside = .035f, Strength = .6f;
    private static readonly float[] jar = {
        .250f, .211f, .350f, .165f, .527f, .143f, .532f, .200f, .594f, .198f, .617f, .229f, .609f, .266f, .684f, .284f, .722f, .345f, .789f, .817f,
        .780f, .865f, .594f, .927f, .365f, .947f, .343f, .913f, .183f, .482f, .176f, .421f, .215f, .370f, .206f, .311f, .241f, .277f, .260f, .269f
    };
    private static float Clamp(float n) => Math.Max(0f, Math.Min(1f, n));

    internal static byte[] Draw()
    {
        var pixels = new byte[Size * Size * 4];
        for (int i = 0; i < Size * Size; i++)
        {
            float distance = Distance(jar, (i % Size + .5f) / Size, 1 - (i / Size + .5f) / Size);
            float near = Clamp(1 - (distance > 0 ? distance / Outside : -distance / Inside));
            pixels[i*4] = pixels[i*4+1] = pixels[i*4+2] = (byte)(255 * Strength * near * near * (3 - 2 * near));
            pixels[i*4+3] = 255;
        }
        return pixels;
    }

    private static float Distance(float[] outline, float x, float y)
    {
        float nearest = float.MaxValue;
        bool inside = false;
        for (int i = 0, last = outline.Length - 2; i < outline.Length; last = i, i += 2)
        {
            float ax = outline[i], ay = outline[i + 1], ex = outline[last] - ax, ey = outline[last + 1] - ay;
            float along = Clamp(((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey)), dx = x - ax - ex * along, dy = y - ay - ey * along;
            nearest = Math.Min(nearest, dx * dx + dy * dy);
            if (ay > y != ay + ey > y && x < ex * (y - ay) / ey + ax) inside = !inside;
        }
        float distance = (float)Math.Sqrt(nearest);
        return inside ? -distance : distance;
    }
}
