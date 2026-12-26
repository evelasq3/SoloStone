using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;
using SoloStone.StandardAi;

// Does a network file play like another one? The first run plays whole games against itself and writes its moves; a run with the other
// file (STANDARD_AI_NET names it) goes through the same games and compares its own move at every position.
internal static class SameMoves
{
    internal static void Run(string file, int games, int lines)
    {
        bool compare = File.Exists(file);
        var saved = compare ? File.ReadLines(file).Select(l => l.Split('\t')).ToDictionary(f => int.Parse(f[0]), f => f.Skip(1).ToArray())
            : null;
        var lists = Matches.Decks.Values.Where(d => d.Admission == "admitted").OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        var output = new SortedDictionary<int, string>();
        int all = 0, same = 0;
        double gap = 0;
        StandardPlayer.Create(1);
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
        {
            var random = new Random(31000 + g);
            var game = Matches.New(lists[random.Next(lists.Length)], lists[random.Next(lists.Length)], 700 + g, 1 + random.Next(2), true);
            var seats = new[] { game.Player1, game.Player2 };
            var players = new[] { StandardPlayer.Create(lines), StandardPlayer.Create(lines) };
            var moves = new List<string>();
            int n = 0, equal = 0;
            double off = 0;
            for (int k = 0; game.State != State.COMPLETE && k < 200 && (!compare || k < saved[g].Length); k++)
            {
                var me = seats[0].Choice != null ? seats[0] : seats[1].Choice != null ? seats[1] : game.CurrentPlayer;
                int i = me == seats[0] ? 0 : 1;
                var decision = players[i].Begin(Matches.View(game, me, 997 * game.Turn + 31 * k), out _);
                if (decision == null && !compare) break;
                string move = null;
                var options = me.Options();
                if (decision != null) { while (!decision.IsDone) decision.Step(); move = decision.Best.ToString(); }
                if (!compare) moves.Add(move + "|" + decision.Win.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                else
                {
                    var was = saved[g][k].Split('|');
                    if (decision != null && options.Count > 1)
                    {
                        n++;
                        if (move == was[0])
                        {
                            equal++;
                            off += Math.Abs(decision.Win - double.Parse(was[1], System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                    move = was[0];
                }
                if (!Matches.Submit(game, options.First(o => BotAction.From(o).ToString() == move)))
                    throw new InvalidOperationException("illegal " + move);
            }
            lock (output) { output[g] = g + "\t" + string.Join("\t", moves); all += n; same += equal; gap += off; }
        });
        if (!compare)
        {
            File.WriteAllLines(file, output.Values);
            Console.WriteLine("written: " + output.Values.Sum(l => l.Count(c => c == '\t')) + " moves");
        }
        else
            Console.WriteLine(FormattableString.Invariant($"{all} positions with a choice, the same move in {same} ({100.0 * same / all:F2}%); win chance {gap / same:F5} apart on average there"));
    }
}
