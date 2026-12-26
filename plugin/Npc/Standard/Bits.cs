namespace SoloStone.StandardAi
{
    using System;

    // What the game's .NET version does not have.
    internal static class Bits
    {
        internal static int Clamp(int value, int low, int high) => Math.Max(low, Math.Min(high, value));
        internal static int Count(int value) { int n = 0; for (uint v = (uint)value; v != 0; v &= v - 1) n++; return n; }
        // The place of the lowest set bit.
        internal static int Lowest(ulong value) { int n = 0; while ((value >> n & 1) == 0) n++; return n; }
    }
}
