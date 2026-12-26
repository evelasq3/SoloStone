using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// Plays random games in the rules engine and checks that the simulator reaches the same position after every action
// and offers the same actions.
internal static class RulesCheck
{
    internal static bool Run(int games, int seed)
    {
        long steps = 0, bad = 0, optionBad = 0, unreadable = 0, crashed = 0;
        var faults = new HashSet<string>();
        var kinds = new SortedDictionary<string, int>();
        var optionKinds = new SortedDictionary<string, int>();
        var shown = new HashSet<string>();
        var plays = new int[ClassicCards.Count];       // how often each card was played
        var wrongPlays = new int[ClassicCards.Count];  // and how often the positions then differed
        var actions = new int[ClassicSim.MaxActions];
        var before = new ClassicSim();
        var after = new ClassicSim();
        var sim = new ClassicSim();
        for (int g = 0; g < games; g++)
        {
            var random = new Random(seed * 7919 + g);
            var first = Matches.Classes[random.Next(9)];
            var second = Matches.Classes[random.Next(9)];
            var game = Matches.Start(first, second, Matches.RandomDeck(first, random),
                Matches.RandomDeck(second, random), random.Next(2) + 1, random.Next(), false, false);
            bool chained = false;
            for (int step = 0; step < 400 && game.State != State.COMPLETE; step++)
            {
                // As the search does, carry the simulator's own position on from action to action while it agrees.
                if (!chained)
                {
                    string reason = ClassicBridge.Read(game, before, -1);
                    if (reason != null) { unreadable++; Console.WriteLine("g" + g + " " + reason); break; }
                }
                chained = false;
                var acting = game.Player1.Choice != null ? game.Player1
                    : game.Player2.Choice != null ? game.Player2 : game.CurrentPlayer;
                var tasks = acting.Options();
                var options = tasks.Select(BotAction.From).ToArray();
                int n = before.LegalActions(actions, false);

                // The two sets of actions, board positions aside.
                string wrong = null;
                var matched = new HashSet<string>();
                for (int i = 0; i < n; i++)
                {
                    var found = ClassicBridge.Find(game, before, actions[i], options);
                    if (found == null) wrong = "extra " + Words(before, actions[i]);
                    else matched.Add(Key(game, found));
                }
                var missing = options.Where(o => !matched.Contains(Key(game, o))).ToArray();
                if (missing.Length > 0) wrong = "missing " + Words(game, tasks, missing[0]);
                if (wrong != null)
                {
                    optionBad++;
                    optionKinds.TryGetValue(wrong, out int count);
                    optionKinds[wrong] = count + 1;
                }

                // Rather play than pass.
                int action = 0;
                BotAction pick = null;
                for (int tries = 0; tries < 20 && pick == null; tries++)
                {
                    bool act = n > 1 && random.Next(8) != 0 && before.PickCount == 0;
                    action = actions[act ? 1 + random.Next(n - 1) : random.Next(n)];
                    pick = ClassicBridge.Find(game, before, action, options);
                }
                if (pick == null) break;
                string text = ClassicBridge.Describe(before, action);
                string board = Table(before, before.Current) + "\n   foe: " + Table(before, 1 - before.Current);
                bool done;
                try { done = game.Process(pick.Resolve(tasks)); }
                catch (Exception e)
                {
                    // A fault of the engine ends the game here; it is reported, not counted against the simulator.
                    if (faults.Add(text)) Console.WriteLine("ENGINE FAULT g" + g + " " + text + ": " + e.Message
                        + "\n   own: " + board);
                    crashed++;
                    break;
                }
                if (!done) { Console.WriteLine("engine rejected " + text); break; }
                if (ClassicBridge.Read(game, after, -1) != null) { unreadable++; break; }
                steps++;
                int played = ClassicSim.TypeOf(action) == ClassicSim.PlayType
                    ? before.P[before.Current].Hand[ClassicSim.SourceOf(action)].Card : -1;
                if (played >= 0) plays[played]++;

                string difference = null;
                bool ok = false;
                for (int r = 0; r < 5000 && !ok; r++)
                {
                    sim.CopyFrom(before);
                    sim.Seed((ulong)(r + 1));
                    ulong was = sim.RandomState;
                    try { sim.Do(action); }
                    catch (Exception e) { difference = e.ToString(); break; }
                    string d = Difference(sim, after);
                    if (d == null) ok = true;
                    else if (difference == null) difference = d;
                    if (sim.RandomState == was) break;
                }
                if (ok)
                {
                    if (Adopt(sim, after)) { before.CopyFrom(sim); chained = true; }
                    continue;
                }
                bad++;
                if (played >= 0) wrongPlays[played]++;
                string kind = text.Split(new[] { " -> ", " @" }, StringSplitOptions.None)[0];
                kinds.TryGetValue(kind, out int found2);
                kinds[kind] = found2 + 1;
                if (shown.Add(kind) && shown.Count <= 40)
                    Console.WriteLine("MISMATCH g" + g + " " + text + " (simulator vs engine)\n   " + difference
                        + "\n   own: " + board);
            }
        }
        Console.WriteLine("actions " + steps + ", different positions " + bad + ", different action sets "
            + optionBad + ", unreadable " + unreadable + ", games the engine broke off " + crashed);
        Console.WriteLine(string.Join("; ", kinds.OrderByDescending(k => k.Value).Select(k => k.Key + " x" + k.Value)));
        foreach (var k in optionKinds.OrderByDescending(k => k.Value).Take(40))
            Console.WriteLine("  actions: " + k.Key + " x" + k.Value);
        var rare = new List<string>();
        for (int i = 0; i < ClassicCards.Count; i++)
            if (ClassicCards.Collectible[i] && plays[i] < 20) rare.Add(ClassicCards.Ids[i] + " " + plays[i]);
        Console.WriteLine("collectibles " + Enumerable.Range(0, ClassicCards.Count).Count(i => ClassicCards.Collectible[i])
            + ", played fewer than 20 times: " + rare.Count + " " + string.Join(", ", rare.Take(40)));
        string report = Environment.GetEnvironmentVariable("CLASSIC_AI_CARD_REPORT");
        if (!string.IsNullOrEmpty(report))
            File.WriteAllLines(report, new[] { "card\tname\tplayed\tdifferent" }.Concat(
                Enumerable.Range(0, ClassicCards.Count).Select(i => ClassicCards.Ids[i] + "\t" + ClassicCards.Name(i)
                    + "\t" + plays[i] + "\t" + wrongPlays[i])));
        // With far fewer actions than a game has, the check has not looked.
        return steps >= games * 30 && bad * 1000 <= steps && optionBad * 1000 <= steps && unreadable == 0;
    }

    private static string Key(Game game, BotAction a)
    {
        if (a.Type != PlayerTaskType.CHOOSE) return a.WithoutPosition;
        // Two equal cards on offer are one choice.
        string text = a.ToString();
        int id = int.Parse(text.Substring(text.LastIndexOf(':') + 1));
        return "choose " + game.IdEntityDic[id].Card.Id;
    }

    private static string Words(ClassicSim s, int action) => ClassicBridge.Describe(s, action);

    private static string Words(Game game, List<PlayerTask> tasks, BotAction action)
    {
        var o = action.Resolve(tasks);
        return o.PlayerTaskType + " " + (o.HasSource ? o.Source.Card.Name : "") + " -> " + o.Target?.Card.Name
            + " #" + o.ChooseOne;
    }

    private static string Table(ClassicSim s, int side)
    {
        var x = s.P[side];
        var minions = new List<string>();
        for (int i = 0; i < x.BoardCount; i++)
            minions.Add(ClassicCards.Name(x.Board[i].Card) + " " + s.AttackOf(side, i) + "/" + x.Board[i].Health + "/"
                + x.Board[i].MaxHealth + " f" + x.Board[i].Flags);
        return string.Join(", ", minions) + " | secrets "
            + string.Join(",", x.Secrets.Take(x.SecretCount).Select(c => ClassicCards.Name(c)))
            + " | hand " + x.HandCount + " | weapon " + ClassicCards.Name(x.WeaponCard) + " | hp " + x.Hp;
    }

    // Differences that matter to play; null when the two positions agree.
    internal static string Difference(ClassicSim a, ClassicSim b)
    {
        var text = new StringBuilder();
        void Is(string what, object x, object y)
        {
            if (!Equals(x, y)) text.Append(what).Append(' ').Append(x).Append(" vs ").Append(y).Append("; ");
        }
        Is("winner", a.Winner, b.Winner);
        if (a.Winner >= 0 || b.Winner >= 0) return text.Length == 0 ? null : text.ToString();
        Is("current", a.Current, b.Current);
        Is("turn", a.Turn, b.Turn);
        Is("choices", string.Join(",", a.Picks.Take(a.PickCount).OrderBy(x => x)),
            string.Join(",", b.Picks.Take(b.PickCount).OrderBy(x => x)));
        for (int s = 0; s < 2; s++)
        {
            var x = a.P[s];
            var y = b.P[s];
            string w = "p" + s + ".";
            bool mine = s == a.Current;
            Is(w + "hp", x.Hp, y.Hp); Is(w + "maxhp", x.MaxHp, y.MaxHp); Is(w + "armor", x.Armor, y.Armor);
            Is(w + "crystals", x.Crystals, y.Crystals); Is(w + "mana", mine ? x.Mana : 0, mine ? y.Mana : 0);
            Is(w + "owed", x.OverloadOwed, y.OverloadOwed);
            Is(w + "weapon", x.WeaponCard, y.WeaponCard); Is(w + "durability", x.WeaponDurability, y.WeaponDurability);
            Is(w + "weaponAttack", a.WeaponAttackOf(s), b.WeaponAttackOf(s));
            Is(w + "tempAttack", x.TempAttack, y.TempAttack); Is(w + "frozen", x.Frozen, y.Frozen);
            Is(w + "immune", x.Immune, y.Immune); Is(w + "attacks", x.Attacks, y.Attacks);
            Is(w + "power", x.Power, y.Power); Is(w + "powerUsed", mine && x.PowerUsed, mine && y.PowerUsed);
            Is(w + "fatigue", x.Fatigue, y.Fatigue); Is(w + "preparation", x.Preparation, y.Preparation);
            Is(w + "kirinTor", x.KirinTor, y.KirinTor); Is(w + "shout", x.CommandingShout, y.CommandingShout);
            Is(w + "played", mine && x.Played > 0, mine && y.Played > 0);
            Is(w + "secrets", string.Join(",", x.Secrets.Take(x.SecretCount)),
                string.Join(",", y.Secrets.Take(y.SecretCount)));
            Is(w + "deck", string.Join(",", x.Deck.Take(x.DeckCount)), string.Join(",", y.Deck.Take(y.DeckCount)));
            Is(w + "hand", HandText(a, s), HandText(b, s));
            Is(w + "board", BoardText(a, s), BoardText(b, s));
        }
        return text.Length == 0 ? null : text.ToString();
    }

    private static string HandText(ClassicSim q, int s)
    {
        var cards = new List<string>();
        for (int i = 0; i < q.P[s].HandCount; i++)
            cards.Add(ClassicCards.Name(q.P[s].Hand[i].Card) + "(" + q.CostOf(s, i) + ")");
        cards.Sort(StringComparer.Ordinal);
        return string.Join(",", cards);
    }

    private static string BoardText(ClassicSim q, int s)
    {
        var minions = new List<string>();
        for (int i = 0; i < q.P[s].BoardCount; i++)
        {
            var m = q.P[s].Board[i];
            minions.Add(ClassicCards.Name(m.Card) + " " + q.AttackOf(s, i) + "/" + m.Health + "/" + m.MaxHealth
                + " t" + m.TempAttack + " f" + (m.Flags & ~(Flag.Sick | Flag.Charge)) + (q.HasCharge(s, i) ? " charge" : "")
                + (s == q.Current && q.CanAttack(s, i) ? "!" : "") + " w" + m.Wisdom0 + "," + m.Wisdom1
                // Doomed (a Treant of Force of Nature has its death by name) is a flag above.
                + " n" + m.Nightmare + " c" + m.Corrupt + " s" + m.Treants + "," + m.Ancestral + "," + m.SpellBonus);
        }
        return string.Join(" | ", minions);
    }

    // Gives the simulator's position the engine's entity ids; false when the hands are in a different order.
    private static bool Adopt(ClassicSim sim, ClassicSim engine)
    {
        for (int s = 0; s < 2; s++)
        {
            var x = sim.P[s];
            var y = engine.P[s];
            for (int i = 0; i < x.HandCount; i++)
            {
                if (x.Hand[i].Card != y.Hand[i].Card) return false;
                x.Hand[i].Id = y.Hand[i].Id;
            }
            for (int i = 0; i < x.BoardCount; i++) x.Board[i].Id = y.Board[i].Id;
        }
        return true;
    }
}
