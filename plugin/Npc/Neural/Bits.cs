namespace SoloStone.NeuralAi
{
    using System;

    internal static class Bits
    {
        internal static int Clamp(int value, int low, int high) => Math.Max(low, Math.Min(high, value));
        internal static int Lowest(ulong value) { int n = 0; while ((value >> n & 1) == 0) n++; return n; }
    }
}
