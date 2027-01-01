namespace SoloStone.ClassicAi
{
    internal static class ClassicMath
    {
        // Four rows at a time: much faster on Mono than one.
        internal static void AddScaledRows(float[] to, int toAt, int n, float[] table, int[] rows, float[] scale,
            int count)
        {
            int k = 0;
            for (; k + 4 <= count; k += 4)
            {
                float a = scale[k], b = scale[k + 1], c = scale[k + 2], d = scale[k + 3];
                int p = rows[k], q = rows[k + 1], r = rows[k + 2], s = rows[k + 3];
                for (int j = 0; j < n; j++)
                    to[toAt + j] += a * table[p + j] + b * table[q + j] + c * table[r + j] + d * table[s + j];
            }
            for (; k < count; k++)
            {
                float a = scale[k];
                int p = rows[k];
                for (int j = 0; j < n; j++) to[toAt + j] += a * table[p + j];
            }
        }

        internal static void AddRows(float[] to, int toAt, int n, float[] table, int[] rows, int count)
        {
            int k = 0;
            for (; k + 4 <= count; k += 4)
            {
                int p = rows[k], q = rows[k + 1], r = rows[k + 2], s = rows[k + 3];
                for (int j = 0; j < n; j++) to[toAt + j] += table[p + j] + table[q + j] + table[r + j] + table[s + j];
            }
            for (; k < count; k++)
            {
                int p = rows[k];
                for (int j = 0; j < n; j++) to[toAt + j] += table[p + j];
            }
        }

        internal static void Add(float[] to, int toAt, float[] from, int fromAt, int n)
        {
            for (int j = 0; j < n; j++) to[toAt + j] += from[fromAt + j];
        }

        internal static void Relu(float[] x, int at, int n)
        {
            for (int j = at; j < at + n; j++) if (x[j] < 0) x[j] = 0;
        }

        internal static float Dot(float[] a, float[] b, int n)
        {
            float sum = 0;
            for (int j = 0; j < n; j++) sum += a[j] * b[j];
            return sum;
        }
    }
}
