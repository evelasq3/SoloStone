using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;
using SoloStone.StandardAi;

// The AI may only use what a player in its seat can see, as tests/classic-ai/FairPlayTests.cs checks for the Classic AI: whole games
// are played; at every decision everything hidden is exchanged in a copy of the game (Twin), and a second player, which has only
// ever seen such copies, must give the same answer: move, chance to win and number of search lines. The answer includes a refusal.
// The other half: leaks planted on purpose must be caught, each kind of them.
internal static class FairPlayTests
{
    private const int Lines = 24;

    internal static void UnsupportedBoard()
    {
        var deck = Matches.Decks["npc-hunter-face"];
        var game = Matches.New(deck, deck, 997, 1, true);
        var enemy = game.CurrentPlayer.Opponent;
        int created = 0;
        var pilot = new ClassicAiPilot((out string reason) => {
            reason = null;
            created++;
            return StandardPlayer.Create(Lines);
        }, 1, double.PositiveInfinity);
        GoldenDecision Decide() => NeuralTwinWorker.Run(Matches.View(game, game.CurrentPlayer, 10), pilot);
        if (Decide().Action == null || created != 1) throw new Exception("Expected the initial brain before Mayor");
        var mayor = (SabberStoneCore.Model.Entities.Minion)Entity.FromCard(enemy, Cards.FromId("CORE_CFM_670"), zone: enemy.BoardZone);
        try { Decide(); throw new Exception("Standard accepted an unsupported board"); }
        catch (NeuralDecisionFailure error) when (error.Message == "a card without rules: CORE_CFM_670") { }
        if (created != 1) throw new Exception("Unexpected reload before refusal");
        enemy.SetasideZone.Add(enemy.BoardZone.Remove(mayor));
        if (Decide().Action == null || created != 2) throw new Exception("Expected a fresh brain after Mayor");
        Console.WriteLine("PASS Standard worker refuses Mayor and resumes after removal");
    }

    private sealed class Seat
    {
        internal readonly StandardPlayer Player = StandardPlayer.Create(Lines);
        private int decisions;
        private static int idsSeen;

        // The same view that the live game hands over (BotDriver, SkilledPilot.Options). spoil: changes it on the way (a planted leak).
        internal string Answer(Game game, Controller me, out BotAction move, Action<FairBotState> spoil = null)
        {
            var view = Matches.View(game, me, unchecked(997 * game.Turn + ++decisions * 31));
            spoil?.Invoke(view);
            move = null;
            // Entity ids tell which place of the enemy's list a card had: none of a hidden card may reach the player.
            int seat = me == game.Player1 ? 0 : 1;
            var enemy = Bridge.See(view.FingerprintGame, seat, view.Memory, view.Facts.OpponentSecretCount).p[1 - seat];
            if (enemy.h.Take(enemy.nh).Concat(enemy.d.Take(enemy.nd)).Any(c => c.id < 50000)) return "a hidden card's id " + ++idsSeen;
            var decision = Player.Begin(view, out string reason);
            if (decision == null) return "refused: " + reason;
            while (!decision.IsDone) decision.Step();
            move = decision.Best;
            return move + " " + decision.Win.ToString("R") + " " + decision.Lines;
        }
    }

    // A planted leak: something hidden in the real game shows in the view as a few points of damage on the own hero. What the twin
    // does not change, or the comparison does not see, stays uncaught.
    private static readonly KeyValuePair<string, Func<Controller, Controller, IEnumerable<object>>>[] Leaks =
    {
        Leak("enemy hand", (me, foe) => foe.HandZone.Select(c => (object)c.Card.Id)),
        Leak("enemy Secrets", (me, foe) => foe.SecretZone.Where(c => c.IsSecret).Select(c => (object)c.Card.Id)),
        Leak("enemy deck", (me, foe) => foe.DeckZone.Select(c => c.Card.Id).OrderBy(c => c, StringComparer.Ordinal)),
        Leak("order of the enemy deck", (me, foe) => foe.DeckZone.Select(c => (object)c.Id)),
        Leak("order of the own deck", (me, foe) => me.DeckZone.Select(c => (object)c.Id)),
    };
    private static KeyValuePair<string, Func<Controller, Controller,
        IEnumerable<object>>> Leak(string name, Func<Controller, Controller, IEnumerable<object>> read) =>
        new KeyValuePair<string, Func<Controller, Controller, IEnumerable<object>>>(name, read);
    private static int Hash(IEnumerable<object> things)
    {
        uint h = 2166136261;
        foreach (var thing in things) foreach (char c in thing + ";") h = (h ^ c) * 16777619;
        return (int)(h % 1000003);
    }

    private sealed class Count
    {
        internal int Positions, Secret, Questions, Refused, Openings, Bad;
        internal readonly int[] Changed = new int[Twin.Kinds.Length], Planted = new int[Leaks.Length], Caught = new int[Leaks.Length];
        internal readonly List<string> Notes = new List<string>();
    }

    internal static bool WorkerTwins()
    {
        Twin.InFormat = OfflinePoolPolicy.Load().IsStandard;
        OpeningWorkerTwins();
        var game = Matches.New(Matches.Decks["npc-hunter-face"], Matches.Decks["npc-recipe-manastorm-mage"], 8806, 1, true);
        var changed = new int[Twin.Kinds.Length];
        var random = new Random(8806);
        int compared = 0;
        for (int i = 0; i < 5; i++)
        {
            var me = game.CurrentPlayer;
            if (me.Opponent.SecretZone.Count == 0 && me.Opponent.HeroClass == CardClass.MAGE)
            {
                var secret = Cards.All.First(c => c.IsSecret && c.Collectible && c.Class == CardClass.MAGE && Twin.InFormat(c));
                Entity.FromCard(me.Opponent, secret, zone: me.Opponent.SecretZone);
            }
            var twin = Twin.Of(game, me.PlayerId, random.Next(), Twin.Kinds, changed);
            GoldenDecision ThroughWorker(Game position, Controller player) => NeuralTwinWorker.Run(Matches.View(position, player, 17),
                StandardPlayer.Create(Lines), Lines);
            var first = ThroughWorker(game, me);
            var other = ThroughWorker(twin, Twin.Player(twin, me.PlayerId));
            if (!first.Action.Equals(other.Action) || first.Value != other.Value || first.Nodes != other.Nodes)
                throw new InvalidOperationException("Violet Hold worker twin mismatch: " + first.Action + " / " + other.Action);
            if (!me.Options().Any(t => first.Action.Equals(BotAction.From(t))))
                throw new InvalidOperationException("Violet Hold worker selected an illegal action.");
            compared++;
            if (!game.Process(EndTurnTask.Any(me))) throw new InvalidOperationException("End turn rejected.");
        }
        Console.WriteLine("PASS Violet Hold worker twins: " + compared + " decisions; changes " + string.Join(", ", changed));
        return changed.All(n => n > 0);
    }

    private static void OpeningWorkerTwins()
    {
        var baseline = Matches.Decks["npc-hunter-face"];
        var deck = Matches.Decks["npc-pure-paladin"];
        var game = Matches.New(baseline, deck, 8806, 1);
        var visible = Matches.Offer(game, game.Player2, deck);
        var twin = Twin.Of(game, game.Player2.PlayerId, 9811, Twin.Kinds, null);
        var alternate = Matches.Offer(twin, twin.Player2, deck);
        if (!visible.Matches(alternate) || visible.RemainingDeckIds == null
            || visible.OwnDeckIds.Count != 40 || visible.RemainingDeckIds.Count != 36)
            throw new InvalidOperationException("the worker needs the same complete 40-card Beatrix opening in both games");

        var first = Start(visible, CardClass.PALADIN);
        var second = Start(alternate, CardClass.PALADIN);
        var keeps = Complete(first, alternate);
        var same = Complete(second, visible);
        if (keeps == null || same == null || !keeps.SequenceEqual(same))
            throw new InvalidOperationException("Beatrix mulligan worker depends on hidden state");

        var hunter = Matches.Decks["npc-companion-hunter"];
        var underbelly = Matches.New(baseline, hunter, 8806, 2);
        var hunterOffer = Matches.Offer(underbelly, underbelly.Player2, hunter);
        if (hunter.Sideboards.Count == 0 || hunterOffer.OwnDeckIds.Count != 30
            || hunterOffer.RemainingDeckIds?.Count != 27)
            throw new InvalidOperationException("King of the Underbelly's sideboard stays outside the opening deck");

        var priest = Matches.Decks["npc-priest-thief"];
        var stolen = Matches.New(baseline, priest, 8806, 1);
        var hidden = stolen.CloneExact(true);
        var azalina = hidden.Player2.DeckZone.Concat(hidden.Player2.HandZone).Single(c => c.Card.Id == "JAIL_430").Id;
        var copied = hidden.Player2.DeckZone.Where(c => c[GameTag.CREATOR] == azalina).ToArray();
        foreach (var card in copied) card.Card = Cards.FromId(card.Card.Id == "CS2_231" ? "CS2_182" : "CS2_231");
        var theft = Matches.Offer(stolen, stolen.Player2, priest);
        var hiddenTheft = Matches.Offer(hidden, hidden.Player2, priest);
        if (copied.Length == 0 || !theft.Matches(hiddenTheft) || theft.UnresolvedOpeningCards != 20
            || theft.OwnHealth != 40 || theft.RemainingDeckIds != null)
            throw new InvalidOperationException("Azalina opening may expose only the known list, offer, health and counts");

        int started = 0;
        var fallback = new NeuralOpeningJob(theft, CardClass.PRIEST, (out string reason) =>
        {
            Interlocked.Increment(ref started);
            reason = null;
            return StandardPlayer.Create(Lines);
        }, clock: () => 0);
        if (Complete(fallback, hiddenTheft) != null || started != 0)
            throw new InvalidOperationException("Azalina's unknown deck must take the same heuristic fallback for both twins");
        Console.WriteLine("PASS Violet Hold mulligan worker twins: complete Beatrix deck and unresolved Azalina deck");

        NeuralOpeningJob Start(NeuralOpeningOffer offer, CardClass hero) =>
            new NeuralOpeningJob(offer, hero, (out string reason) =>
            {
                reason = null;
                return StandardPlayer.Create(Lines);
            }, clock: () => 0);

        IReadOnlyList<int> Complete(NeuralOpeningJob job, NeuralOpeningOffer offer)
        {
            if (!SpinWait.SpinUntil(() => job.Finished, TimeSpan.FromSeconds(15)))
                throw new InvalidOperationException("mulligan worker did not complete");
            return job.Take(offer);
        }
    }

    internal static bool Run(int games = 24, int first = 0)
    {
        Twin.InFormat = OfflinePoolPolicy.Load().IsStandard;
        var count = new Count();
        Parallel.For(first, first + games, new ParallelOptions { MaxDegreeOfParallelism = 1 }, g =>
        {
            var one = Play(g);
            lock (count) Add(count, one);
        });
        Console.WriteLine("      " + count.Positions + " positions, " + count.Secret + " with a face-down enemy Secret, " + count.Questions
            + " questions, " + count.Refused + " refused, " + count.Openings
            + " opening hands; changed " + string.Join(", ", Twin.Kinds.Select((k, i) => k + " x" + count.Changed[i])));
        Console.WriteLine("      planted leaks caught: "
            + string.Join(", ", Leaks.Select(l => l.Key).Select((k, i) => k + " " + count.Caught[i] + " of " + count.Planted[i])));
        foreach (string note in count.Notes.Take(12)) Console.WriteLine("      LEAK " + note);
        bool sees = true;
        for (int i = 0; i < count.Planted.Length; i++) sees &= count.Planted[i] > 0 && count.Caught[i] * 10 >= count.Planted[i] * 8;
        bool enough = count.Positions >= 40 * games && count.Secret > games && count.Questions > games && count.Changed.All(n => n > 0);
        if (!enough) Console.WriteLine("      too little was tested");
        if (!sees) Console.WriteLine("      a planted leak goes unnoticed");
        return count.Bad == 0 && sees && enough;
    }

    private static void Add(Count to, Count one)
    {
        to.Positions += one.Positions;
        to.Secret += one.Secret;
        to.Questions += one.Questions;
        to.Refused += one.Refused;
        to.Openings += one.Openings;
        to.Bad += one.Bad;
        to.Notes.AddRange(one.Notes);
        for (int i = 0; i < to.Changed.Length; i++) to.Changed[i] += one.Changed[i];
        for (int i = 0; i < to.Planted.Length; i++) { to.Planted[i] += one.Planted[i]; to.Caught[i] += one.Caught[i]; }
    }

    private static readonly Lazy<NpcDeckEntry[]> lists = new Lazy<NpcDeckEntry[]>(() =>
        Matches.Decks.Values.Where(d => d.Admission == "admitted").OrderBy(d => d.Id, StringComparer.Ordinal).ToArray());
    // A list whose class has Secrets, with those of today's Standard in the place of its first cards.
    private static NpcDeckEntry Hiding(Random random)
    {
        var secrets = Cards.All.Where(c => c.IsSecret && c.Collectible && Twin.InFormat(c) && c.Class != CardClass.NEUTRAL)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        var from = lists.Value.Where(d => d.Sideboards.Count == 0 && secrets.Any(c => c.Class.ToString() == d.Class)).ToArray();
        var deck = from[random.Next(from.Length)];
        var own = secrets.Where(c => c.Class.ToString() == deck.Class).SelectMany(c => new[] { c.Id, c.Id }).Take(10).ToList();
        var cards = own.Concat(deck.ExpandedCardIds().Where(id => !own.Contains(id)).Skip(own.Count)).Take(30);
        return new NpcDeckEntry(deck.Id, 1, deck.Name, deck.Class, deck.Hero, deck.Origin, deck.Admission, deck.PlanId, deck.Tags,
            deck.Source, cards.GroupBy(c => c).Select(g => new NpcDeckCard(g.Key, g.Count())), deck.Sideboards);
    }

    private static Count Play(int number)
    {
        var count = new Count();
        var random = new Random(4000 + number);
        // In two games of three one seat holds many Secrets.
        var decks = new[] { lists.Value[random.Next(lists.Value.Length)], lists.Value[random.Next(lists.Value.Length)] };
        if (number % 3 != 2) decks[0] = Hiding(random);
        if (random.Next(2) == 0) Array.Reverse(decks);
        var game = Matches.New(decks[0], decks[1], 100 + number, 1 + random.Next(2));
        var seats = new[] { game.Player1, game.Player2 };
        var real = new[] { new Seat(), new Seat() };
        var blind = new[] { new Seat(), new Seat() };
        void Bad(string what)
        {
            count.Bad++;
            count.Notes.Add("game " + number + " (" + decks[0].Id + ", " + decks[1].Id + ") turn " + game.Turn + ": " + what);
        }
        for (int i = 0; i < 2; i++)
        {
            var twin = Twin.Of(game, seats[i].PlayerId, random.Next(), Twin.Kinds, null);
            var offer = Matches.Offer(game, seats[i], decks[i]);
            var keep = real[i].Player.Mulligan(offer, seats[i].Hero.Card.Class);
            var same = blind[i].Player.Mulligan(Matches.Offer(twin, Twin.Player(twin, seats[i].PlayerId), decks[i]),
                seats[i].Hero.Card.Class);
            count.Openings++;
            if (keep == null ? same != null : same == null || !keep.SequenceEqual(same))
                Bad("the opening hand depends on hidden cards");
            if (keep == null)
                keep = BotDriver.Mulligan(new MulliganView(offer.Offered.Select(c => new MulliganCard(c.EntityId, c.CardId, c.Cost)),
                    offer.HasCoin, decks[i].ExpandedCardIds(), offer.OpponentClass), new DeckPlanMulligan(AutoDeckPlan.Derive(decks[i])));
            if (!game.Process(ChooseTask.Mulligan(seats[i], keep.ToList()))) throw new InvalidOperationException("mulligan rejected");
        }
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
        for (int moves = 0; game.State != State.COMPLETE && moves < 250; moves++)
        {
            var acting = seats[0].Choice != null ? seats[0] : seats[1].Choice != null ? seats[1] : game.CurrentPlayer;
            int i = acting == seats[0] ? 0 : 1;
            var foe = seats[1 - i];
            bool secrets = foe.SecretZone.Any(c => c.IsSecret);
            int seed = random.Next();
            var twin = Twin.Of(game, acting.PlayerId, seed, Twin.Kinds, count.Changed);
            var shadow = Twin.Player(twin, acting.PlayerId);
            if (moves % 6 == 0 || secrets && moves % 2 == 0) Plant(count, game, acting, twin, shadow);
            string answer = real[i].Answer(game, acting, out BotAction move), other = blind[i].Answer(twin, shadow, out _);
            count.Positions++;
            if (secrets) count.Secret++;
            if (acting.Choice != null) count.Questions++;
            if (answer != other)
                Bad(answer + " / " + other + "; because of " + Cause(game, acting.PlayerId, seed) + "; seen " + Seen(game, acting, twin));
            var options = acting.Options();
            // Where the AI would leave, the game goes on with any legal move, to see more positions.
            if (move == null) { count.Refused++; move = BotAction.From(options[random.Next(options.Count)]); }
            if (!Matches.Submit(game, options.First(t => move.Equals(BotAction.From(t)))))
                throw new InvalidOperationException("illegal: " + move);
        }
        return count;
    }

    private static void Plant(Count count, Game game, Controller me, Game twin, Controller shadow)
    {
        for (int k = 0; k < Leaks.Length; k++)
        {
            // Only where the hidden thing really differs between the two games.
            if (Shown(k, me) == Shown(k, shadow)) continue;
            string a = Spoiled(game, me, k), b = Spoiled(twin, shadow, k);
            if (a.StartsWith("refused") && b.StartsWith("refused")) continue;
            count.Planted[k]++;
            if (a != b) count.Caught[k]++;
        }
    }

    private static string Spoiled(Game game, Controller me, int kind) => new Seat().Answer(game, me, out _, view =>
    {
        var hero = Twin.Player(view.FingerprintGame, me.PlayerId).Hero;
        hero.Damage = Math.Min(hero.Damage + Shown(kind, me), hero.BaseHealth - 1);
    });
    private static int Shown(int kind, Controller me) => Hash(Leaks[kind].Value(me, me.Opponent)) % 7;

    // What of the position the player got differs.
    private static string Seen(Game game, Controller me, Game twin)
    {
        int seat = me == game.Player1 ? 0 : 1;
        Sim Of(Game g)
        {
            var view = Matches.View(g, me, 1);
            return Bridge.See(view.FingerprintGame, seat, view.Memory, view.Facts.OpponentSecretCount);
        }
        return Bridge.Diff(Of(game), Of(twin)) ?? "nothing";
    }

    // Which kind of hidden thing makes the difference, one at a time.
    private static string Cause(Game game, int viewer, int seed)
    {
        string Of(string[] kinds)
        {
            var twin = Twin.Of(game, viewer, seed, kinds, null);
            return new Seat().Answer(twin, Twin.Player(twin, viewer), out _);
        }
        string plain = Of(new string[0]);
        var found = Twin.Kinds.Where(k => Of(new[] { k }) != plain).ToArray();
        return found.Length > 0 ? string.Join(", ", found) : "what the player remembers";
    }
}
