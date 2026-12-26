using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// The AI may only use what a player in its seat can see. Whole games are played. At every move the real game is copied,
// everything hidden in the copy is exchanged (Twin), and a second player, which has only ever seen such copies, must give
// the same answer as the first one: move, chance to win and number of search lines. Opening hands are checked the same way.
// The other half: what the player can see is changed, and the answer must change with it (PublicChanges).
internal static class FairPlayTests
{
    private const int Lines = 24, Games = 8, ArenaGames = 3;
    private const int MinPositions = 300, MinSecretPositions = 100;

    private sealed class Seat
    {
        internal readonly ClassicPlayer Player = ClassicPlayer.Create(Lines, arena);
        internal readonly FairOptions Options = Matches.Options();

        // spoil: changes the view before the player gets it (the planted leak).
        internal string Answer(Game game, out BotAction move, Action<FairBotState> spoil = null)
        {
            var view = Matches.View(game, Options);
            spoil?.Invoke(view);
            move = null;
            var decision = Player.Begin(view, out string reason);
            if (decision == null) return "refused: " + reason;
            while (!decision.IsDone) decision.Step();
            move = decision.Best;
            return move + " " + decision.Win.ToString("R") + " " + decision.Lines;
        }
    }

    private static int positions, secretPositions, mulligans, leaks, arenaPositions, arenaMulligans;
    private static bool arena;       // the game being played is an Arena match
    private static readonly int[] changed = new int[Twin.Kinds.Length];

    internal static bool WorkerTwins()
    {
        var random = new Random(8806);
        var classes = new[] { CardClass.PRIEST, CardClass.MAGE };
        var decks = classes.Select(c => WithSecrets(Matches.RandomDeck(c, random), c)).ToArray();
        var game = Matches.Start(classes[0], classes[1], decks[0], decks[1], 1, 8806, false);
        var changed = new int[Twin.Kinds.Length];
        int compared = 0;
        for (int i = 0; i < 5; i++)
        {
            var me = game.CurrentPlayer;
            if (i == 0) Entity.FromCard(me, Cards.FromId("VAN_CS2_231"), zone: me.HandZone);
            if (me.Opponent.SecretZone.Count == 0 && me.Opponent.HeroClass == CardClass.MAGE)
                Entity.FromCard(me.Opponent, Cards.FromId("VAN_EX1_289"), zone: me.Opponent.SecretZone);
            var twin = Twin.Of(game, me.PlayerId, random.Next(), Twin.Kinds, changed);
            GoldenDecision ThroughWorker(Game position, int stepLimit) => NeuralTwinWorker.Run(Matches.View(position, Matches.Options()),
                ClassicAiMatch.ForPlayer(ClassicPlayer.Create(Lines)), stepLimit);
            if (i == 0)
            {
                string CutAtOneStep(Game position)
                {
                    try { return ThroughWorker(position, 1).Action.ToString(); }
                    catch (NeuralDecisionFailure error) { return error.Message; }
                }
                const string insufficient = "no completed evaluation within the search budget";
                if (CutAtOneStep(game) != insufficient || CutAtOneStep(twin) != insufficient)
                    throw new InvalidOperationException("The deliberately tiny budget must refuse both unevaluated Classic twins.");
            }
            var first = ThroughWorker(game, ClassicAiMatch.Lines);
            var other = ThroughWorker(twin, ClassicAiMatch.Lines);
            if (!first.Action.Equals(other.Action) || first.Value != other.Value || first.Nodes != other.Nodes)
                throw new InvalidOperationException("Classic worker twin mismatch: " + first.Action + " / " + other.Action);
            if (!me.Options().Any(t => first.Action.Equals(BotAction.From(t))))
                throw new InvalidOperationException("Classic worker selected an illegal action.");
            compared++;
            if (!game.Process(EndTurnTask.Any(me))) throw new InvalidOperationException("End turn rejected.");
        }
        Console.WriteLine("PASS Classic worker twins: " + compared + " decisions; changes " + string.Join(", ", changed));
        return changed.All(n => n > 0);
    }

    internal static bool Run()
    {
        for (int g = 0; g < Games + ArenaGames; g++) { arena = g >= Games; Play(g); }
        arena = false;
        Console.WriteLine("      " + positions + " positions, " + secretPositions + " with a face-down enemy Secret, " + mulligans
            + " opening hands (Arena: " + arenaPositions + " and " + arenaMulligans + "); changed " + string.Join(", ", Twin.Kinds.Select((k, i) => k + " x" + changed[i])));
        CopyingCards();
        Console.WriteLine("      noticed: " + string.Join(", ",
            PublicChanges.Select((c, i) => c.Key + " " + noticed[i] + " of " + tried[i])));
        bool enough = positions >= MinPositions && secretPositions >= MinSecretPositions && changed.All(n => n > 0)
            && arenaPositions > 0 && arenaMulligans > 0;
        if (!enough) Console.WriteLine("      too little was tested");
        bool sees = true;
        for (int i = 0; i < tried.Length; i++) sees &= tried[i] > 0 && noticed[i] * 10 >= tried[i] * 9;
        return enough && sees && leaks == 0;
    }

    // Mind Vision, Mindgames and Thoughtsteal copy from the hidden enemy hand or deck: fixed positions with them in hand.
    private static void CopyingCards()
    {
        const int Twins = 4;
        var held = new[] { new[] { "CS2_003" }, new[] { "EX1_345" }, new[] { "EX1_339" },
            new[] { "CS2_003", "EX1_345", "EX1_339" } };
        int caught = 0, planted = 0, tried = 0;
        for (int p = 0; p < held.Length; p++)
        {
            var random = new Random(7000 + p);
            var classes = new[] { CardClass.PRIEST, p % 2 == 0 ? CardClass.MAGE : CardClass.HUNTER };
            var decks = classes.Select(c => WithSecrets(Matches.RandomDeck(c, random), c)).ToArray();
            var game = Matches.Start(classes[0], classes[1], decks[0], decks[1], 1, 900 + p, false);
            for (int i = 0; i < 8; i++)
                if (!game.Process(EndTurnTask.Any(game.CurrentPlayer))) throw new InvalidOperationException("no turn end");
            var me = game.CurrentPlayer;
            me.BaseMana = 10;
            me.UsedMana = 0;
            while (me.HandZone.Count > 0) me.HandZone.Remove(me.HandZone[0]);
            foreach (string id in held[p]) me.HandZone.Add(Entity.FromCard(me, Cards.FromId("VAN_" + id)));
            string answer = new Seat().Answer(game, out _);
            for (int t = 0; t < Twins; t++)
            {
                var twin = Twin.Of(game, me.PlayerId, random.Next(), Twin.Kinds, null);
                tried++;
                string other = new Seat().Answer(twin, out _);
                if (answer != other) Leak("fixed position " + p + ": " + answer + " / " + other);
                if (Peeking(game) != Peeking(twin)) caught++;
                planted++;
            }
        }
        Console.WriteLine("      " + tried + " twins of positions with Mind Vision, Mindgames and Thoughtsteal; a planted "
            + "leak was caught in " + caught + " of " + planted);
        if (caught * 10 < planted * 9) Leak("the planted leak goes unnoticed");
    }

    // The answer to a view that was not masked: the enemy's real hand is in it. A check that compares twins must see
    // the difference, else it would pass whatever the AI reads.
    private static string Peeking(Game game)
    {
        var foe = game.CurrentPlayer.Opponent;
        return new Seat().Answer(game, out _, view =>
        {
            var shown = Twin.Player(view.FingerprintGame, foe.PlayerId);
            while (shown.HandZone.Count > 0) shown.HandZone.Remove(shown.HandZone[0]);
            foreach (var card in foe.HandZone) Entity.FromCard(shown, card.Card, zone: shown.HandZone);
        });
    }

    private static void Play(int number)
    {
        var random = new Random(4000 + number);
        // The classes with Secrets take turns; the other seat may hold any class.
        var hiders = new[] { CardClass.MAGE, CardClass.HUNTER, CardClass.PALADIN };
        var classes = new[] { hiders[number % 3], number % 2 == 0 ? hiders[random.Next(3)] : Matches.Classes[random.Next(9)] };
        if (random.Next(2) == 0) Array.Reverse(classes);
        var decks = arena ? classes.Select(c => Draft(c, random)).ToArray()
            : classes.Select(c => WithSecrets(Matches.RandomDeck(c, random), c)).ToArray();
        var game = Matches.Start(classes[0], classes[1], decks[0], decks[1], 1 + random.Next(2), 100 + number, true,
            drafted: arena);
        var seats = new[] { game.Player1, game.Player2 };
        var real = new[] { new Seat(), new Seat() };
        var blind = new[] { new Seat(), new Seat() };

        for (int i = 0; i < 2; i++)
        {
            var twin = Twin.Of(game, seats[i].PlayerId, random.Next(), Twin.Kinds, null);
            var list = decks[i].OrderBy(_ => random.Next()).ToList();
            var keep = real[i].Player.Mulligan(Offer.Of(game, seats[i], decks[i]), classes[i]).ToList();
            var same = blind[i].Player.Mulligan(Offer.Of(twin, Twin.Player(twin, seats[i].PlayerId), list), classes[i]);
            mulligans++;
            if (arena) arenaMulligans++;
            if (!keep.SequenceEqual(same)) Leak("the opening hand of game " + number + " depends on hidden cards");
            if (!game.Process(ChooseTask.Mulligan(seats[i], keep))) throw new InvalidOperationException("mulligan rejected");
        }
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();

        for (int moves = 0; game.State != State.COMPLETE && moves < 300; moves++)
        {
            var acting = game.CurrentPlayer;
            int i = acting == seats[0] ? 0 : 1;
            int secrets = seats[1 - i].SecretZone.Count(c => c.IsSecret);
            int seed = random.Next();
            var twin = Twin.Of(game, acting.PlayerId, seed, Twin.Kinds, changed);
            string answer = real[i].Answer(game, out BotAction move), other = blind[i].Answer(twin, out _);
            if (move == null) throw new InvalidOperationException(answer);
            positions++;
            if (arena) arenaPositions++;
            if (secrets > 0) secretPositions++;
            if (answer != other)
                Leak("game " + number + " turn " + game.Turn + ": " + answer + " / " + other + "; because of "
                    + Cause(game, acting.PlayerId, seed));
            if (moves % 4 == 0 || secrets > 0 && moves % 2 == 0) Look(game, acting.PlayerId);
            var task = acting.Options().First(t => move.Equals(BotAction.From(t)));
            if (!game.Process(task)) throw new InvalidOperationException("illegal: " + move);
        }
    }

    private static void Leak(string text)
    {
        if (++leaks <= 5) Console.WriteLine("      LEAK " + text);
    }

    // Which kind of hidden thing makes the difference, one at a time.
    private static string Cause(Game game, int viewer, int seed)
    {
        string plain = new Seat().Answer(Twin.Of(game, viewer, seed, new string[0], null), out _);
        var found = Twin.Kinds.Where(k => new Seat().Answer(Twin.Of(game, viewer, seed, new[] { k }, null), out _) != plain).ToArray();
        return found.Length > 0 ? string.Join(", ", found) : "what the player remembers";
    }

    // One of the public Arena lists of the class.
    private static List<Card> Draft(CardClass heroClass, Random random)
    {
        var drafts = Matches.ArenaDecks().Where(d => d.Class == heroClass.ToString()).ToArray();
        var deck = drafts[random.Next(drafts.Length)];
        return NpcDeckLibrary.ToLocalDeck(deck, deck.Name).Build();
    }

    private static List<Card> WithSecrets(List<Card> deck, CardClass heroClass)
    {
        var secrets = Enumerable.Range(0, ClassicCards.Count).Where(i => ClassicCards.Secret[i]
            && ClassicCards.Collectible[i] && ClassicCards.Class[i] == (byte)heroClass).Select(Matches.CardOf).ToList();
        if (secrets.Count == 0) return deck;
        var rest = deck.Where(c => !c.IsSecret).Take(30 - 2 * secrets.Count);
        return secrets.Concat(secrets).Concat(rest).ToList();
    }

    // ---- what a player does see ----------------------------------------------------------------------------------------

    // Each returns false when it cannot be done in this position.
    private static readonly KeyValuePair<string, Func<Controller, Controller, bool>>[] PublicChanges =
    {
        Change("enemy life", (me, foe) => { foe.Hero.Damage += 3; return foe.Hero.Health > 0; }),
        Change("own life", (me, foe) => { me.Hero.Damage += 3; return me.Hero.Health > 0; }),
        Change("enemy hand size", (me, foe) => foe.HandZone.Count > 0
            && foe.HandZone.Remove(foe.HandZone[foe.HandZone.Count - 1]) != null),
        Change("enemy minion", (me, foe) =>
        {
            var minion = foe.BoardZone.FirstOrDefault(m => m.Health > 1);
            if (minion != null) minion.Damage++;
            return minion != null;
        }),
        Change("enemy Secret gone", (me, foe) =>
        {
            var secret = foe.SecretZone.FirstOrDefault(c => c.IsSecret);
            if (secret == null) return false;
            secret.ActivatedTrigger?.Remove();
            foe.SecretZone.Remove(secret);
            return true;
        }),
    };
    private static readonly int[] tried = new int[PublicChanges.Length], noticed = new int[PublicChanges.Length];

    private static KeyValuePair<string, Func<Controller, Controller, bool>> Change(string name,
        Func<Controller, Controller, bool> make) => new KeyValuePair<string, Func<Controller, Controller, bool>>(name, make);

    private static void Look(Game game, int viewer)
    {
        string plain = null;
        for (int i = 0; i < PublicChanges.Length; i++)
        {
            var copy = game.CloneExact(true);
            var me = Twin.Player(copy, viewer);
            if (!PublicChanges[i].Value(me, me == copy.Player1 ? copy.Player2 : copy.Player1)) continue;
            if (plain == null)
            {
                plain = new Seat().Answer(Twin.Of(game, viewer, 0, new string[0], null), out _);
                // Two untouched copies must agree, or noticing a change would mean nothing.
                if (new Seat().Answer(game.CloneExact(true), out _) != plain) Leak("two equal copies got different answers");
            }
            tried[i]++;
            if (new Seat().Answer(copy, out _) != plain) noticed[i]++;
        }
    }
}
