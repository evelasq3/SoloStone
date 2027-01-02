namespace SoloStone.NeuralAi
{
    using System;
    using System.Linq;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Enums;

    internal static class MoreCounters
    {
        private static readonly (string Name, Func<Controller, int> Read)[] Direct =
        {
            ("jade golems", c => c.JadeGolem),
            ("chaotic tendrils", c => c[(GameTag)33903]),
            ("mana next turn", c => c[(GameTag)32810]),
            ("leylines cheaper", c => c[(GameTag)31120]),
            ("leylines again", c => c[(GameTag)31121]),
            ("leylines stronger", c => c[(GameTag)31122]),
            ("companion cost", c => c[(GameTag)31070]),
            ("companion 1", c => Set(c[(GameTag)31071])),
            ("companion 2", c => Set(c[(GameTag)31072])),
            ("companion 3", c => Set(c[(GameTag)31073])),
            ("coin replacement", c => c[(GameTag)32318] > 0 ? 1 : 0),
            ("void souls", c => c.PlayHistory.Count(p => p.SourceCard?.Id == "JAIL_732")),
            ("extra companions", c => c[(GameTag)31074]),
        };

        private static readonly int[] Own = Enumerable.Range(0, Direct.Length)
            .Where(i => Direct[i].Name.StartsWith("companion ", StringComparison.Ordinal) && Direct[i].Name != "companion cost").ToArray();
        private static int Set(int card) => card > 0 ? 99 : 0;
        internal static readonly string[] Names = Direct.Select(d => d.Name).ToArray();

        internal sealed class Pad
        {
            internal readonly int[][] k = { new int[Names.Length], new int[Names.Length] };
            internal readonly int[] Kept = new int[2];

            internal void Read(Game g, Controller me, Controller op)
            {
                for (int i = 0; i < Direct.Length; i++)
                {
                    k[0][i] = Direct[i].Read(me);
                    k[1][i] = Direct[i].Read(op);
                }
                foreach (int i in Own) k[1][i] = 0;
                Kept[0] = Kept[1] = 0;
                foreach (var f in g.HistoryFacts.Query.Reborns()) Kept[f.ControllerId == me.Id ? 0 : 1]++;
            }
        }
    }
}
