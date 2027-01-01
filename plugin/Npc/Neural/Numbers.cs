using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SoloStone.NeuralAi
{
    // Lines starting with # name the tables. A minus sign also ends the number before it.
    internal sealed class Numbers
    {
        private readonly TextReader reader;
        private float unit;
        private string line;
        private int at;
        private readonly Queue<int> sizes = new Queue<int>();

        internal Numbers(TextReader reader)
        {
            this.reader = reader;
            var header = Next();
            if (header == null) throw new InvalidDataException("Empty network.");
            var parts = header.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            unit = float.Parse(parts[1], CultureInfo.InvariantCulture);
            for (int i = 2; i < parts.Length; i++)
                sizes.Enqueue(int.Parse(parts[i], CultureInfo.InvariantCulture));
            line = "";
        }

        internal int Size() => sizes.Dequeue();

        internal void Unit()
        {
            if (!Value(out int own) || own <= 0) throw new InvalidDataException("The network is cut short.");
            unit = own;
        }

        private string Next()
        {
            string next;
            do next = reader.ReadLine();
            while (next != null && (next.Length == 0 || next[0] == '#'));
            return next;
        }

        private bool Value(out int value)
        {
            value = 0;
            while (true)
            {
                while (at < line.Length && (line[at] == ' ' || line[at] == '\r')) at++;
                if (at < line.Length) break;
                line = Next();
                at = 0;
                if (line == null) { line = ""; return false; }
            }
            bool negative = line[at] == '-';
            if (negative) at++;
            int start = at;
            while (at < line.Length && line[at] >= '0' && line[at] <= '9') value = value * 10 + line[at++] - '0';
            if (at == start) throw new InvalidDataException("Bad number in the network.");
            if (negative) value = -value;
            return true;
        }

        internal float[] Table(int n)
        {
            var table = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (!Value(out int value)) throw new InvalidDataException("The network is cut short.");
                table[i] = value / unit;
            }
            return table;
        }

        internal void End()
        {
            if (Value(out int _)) throw new InvalidDataException("The network does not fit this program.");
        }
    }
}
