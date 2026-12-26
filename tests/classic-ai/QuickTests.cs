using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

internal static class QuickTests
{
    private const int Lines = 300;
    private static int failures;

    internal static int Run()
    {
        Check("the network loads", () => ClassicPlayer.Create(Lines) != null);
        SamePositionSameMove();
        TwoSeatsPlayOut(1);
        TwoSeatsPlayOut(2);
        OpeningHands();
        ObviousHands();
        OpeningList();
        UnknownCardHands();
        CardWithoutRulesIsRefused();
        ArenaGuesses();
        SureWinIsTaken();
        Check("Classic Choose One options agree with the engine", Scenes.ChooseOneParity);
        Check("rare rule cases agree with the engine", Scenes.Run);
        Check("the actual model sees the same position through the worker", FairPlayTests.WorkerTwins);
        Check("the AI plays only on what its seat can see", FairPlayTests.Run);
        Console.WriteLine(failures == 0 ? "PASS" : "FAIL: " + failures);
        return failures == 0 ? 0 : 1;
    }

    private static void Check(string what, Func<bool> test)
    {
        bool ok;
        try { ok = test(); }
        catch (Exception e) { Console.WriteLine(e); ok = false; }
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Finish(ClassicDecision decision)
    {
        while (!decision.IsDone) decision.Step();
    }

    private static void SamePositionSameMove() => Check("the same position gives the same move twice", () =>
    {
        var random = new Random(3);
        var game = Matches.Start(CardClass.MAGE, CardClass.WARRIOR, Matches.RandomDeck(CardClass.MAGE, random),
            Matches.RandomDeck(CardClass.WARRIOR, random), 1, 11, false);
        for (int i = 0; i < 8; i++) game.Process(EndTurnTask.Any(game.CurrentPlayer));
        var seen = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            var decision = ClassicPlayer.Create(Lines).Begin(Matches.View(game, Matches.Options()), out _);
            Finish(decision);
            seen.Add(decision.Best + " " + decision.Lines + " " + decision.Win.ToString("R"));
        }
        Console.WriteLine("      " + seen[0]);
        return seen[0] == seen[1];
    });

    private static void TwoSeatsPlayOut(int seed) => Check("two seats play out a game, every best move legal (seed "
        + seed + ")", () =>
    {
        var random = new Random(seed);
        var classes = new[] { Matches.Classes[random.Next(9)], Matches.Classes[random.Next(9)] };
        var decks = classes.Select(c => Matches.RandomDeck(c, random)).ToArray();
        var game = Matches.Start(classes[0], classes[1], decks[0], decks[1], 1, seed, true);
        var players = new[] { ClassicPlayer.Create(Lines), ClassicPlayer.Create(Lines) };
        var seats = new[] { game.Player1, game.Player2 };
        for (int i = 0; i < 2; i++)
        {
            var keep = players[i].Mulligan(Offer.Of(game, seats[i], decks[i]), classes[i]);
            if (!game.Process(ChooseTask.Mulligan(seats[i], keep.ToList()))) return false;
        }
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
        var options = Matches.Options();
        int moves = 0;
        for (; game.State != State.COMPLETE && moves < 600; moves++)
        {
            int i = game.CurrentPlayer == seats[0] ? 0 : 1;
            var view = Matches.View(game, options);
            var decision = players[i].Begin(view, out string reason);
            if (decision == null) { Console.WriteLine("      refused: " + reason); return false; }
            if (!view.OrderedActions.Contains(decision.Best)) return false;
            Finish(decision);
            var best = decision.Best;
            if (!view.OrderedActions.Contains(best)) return false;
            if (decision.Win < 0 || decision.Win > 1) return false;
            var task = game.CurrentPlayer.Options().FirstOrDefault(t => best.Equals(BotAction.From(t)));
            if (task == null || !game.Process(task)) { Console.WriteLine("      illegal: " + decision.Text); return false; }
        }
        Console.WriteLine("      " + moves + " moves, turn " + game.Turn);
        return game.State == State.COMPLETE;
    });

    // A public list, card by card, and its hero class.
    private static List<string> PublicList(string id, out CardClass heroClass)
    {
        var root = (Dictionary<string, object>)NpcWorldJson.Parser(ClassicPlayer.ReadDecks());
        var deck = ((List<object>)root["decks"]).Cast<Dictionary<string, object>>().First(d => (string)d["id"] == id);
        heroClass = (CardClass)Enum.Parse(typeof(CardClass), (string)deck["class"], true);
        return ((List<object>)deck["cards"]).Cast<Dictionary<string, object>>()
            .SelectMany(row => Enumerable.Repeat((string)row["id"], Convert.ToInt32(row["count"]))).ToList();
    }

    // Offers no player would think long about. A table that lost its meaning (or its sign) does not get them right.
    private static void ObviousHands() => Check("the mulligan network keeps what is obviously good and throws the rest", () =>
    {
        bool Keeps(string list, bool coin, CardClass opponent, string offered, string kept)
        {
            var deck = PublicList(list, out var heroClass);
            var offer = offered.Split(' ');
            var got = ClassicPlayer.Create(Lines).Mulligan(Offer.Fixed(offer, coin, deck, opponent), heroClass)
                .Select(id => offer[id - 1]).ToList();
            if (string.Join(" ", got) == kept) return true;
            Console.WriteLine("      " + list + ": offered " + offered + ", kept " + string.Join(" ", got) + ", not " + kept);
            return false;
        }
        // Ragnaros (8) goes, Wild Growth (2) stays.
        return Keeps("npc-classic-ancient-ramp", false, CardClass.WARRIOR, "EX1_298 CS2_013 EX1_298", "CS2_013")
            // Freeze Mage second against a Hunter: the Doomsayer alone, not Frost Nova and two Ice Lances.
            & Keeps("npc-classic-alexstrasza-freeze", true, CardClass.HUNTER, "CS2_026 CS2_031 CS2_031 NEW1_021", "NEW1_021");
    });

    // The network was taught with the whole list as the own deck. The game's view names the whole list, offer included.
    private static void OpeningList() => Check("the mulligan network gets each card of the list once", () =>
    {
        var deck = PublicList("npc-classic-alexstrasza-freeze", out var heroClass);
        var want = deck.Select(id => { ClassicCards.TryIndex(id, out short entry); return entry; }).OrderBy(x => x).ToList();
        foreach (bool coin in new[] { false, true })
        {
            var offered = deck.Take(coin ? 4 : 3).ToList();
            var without = deck.Skip(offered.Count).ToList();
            foreach (var view in new[] { deck, without })
            {
                var player = ClassicPlayer.Create(Lines);
                player.Mulligan(Offer.Fixed(offered.Select(id => id.Substring(4)), coin, view, CardClass.HUNTER), heroClass);
                var got = player.OpeningList(coin ? 1 : 0).OrderBy(x => x).ToList();
                if (!got.SequenceEqual(want))
                {
                    Console.WriteLine("      " + got.Count + " cards for a list of " + view.Count);
                    return false;
                }
            }
        }
        return true;
    });

    // The hand of which the network keeps the Doomsayer alone (ObviousHands), in a list with a card it cannot know.
    private static void UnknownCardHands() => Check("a list with an unknown card keeps what costs 3 or less", () =>
    {
        var deck = PublicList("npc-classic-alexstrasza-freeze", out var heroClass);
        deck[deck.FindLastIndex(id => id != "VAN_CS2_026" && id != "VAN_CS2_032")] = "VAN_UNKNOWN";
        var offer = Offer.Fixed(new[] { "CS2_026", "CS2_032", "CS2_031", "NEW1_021" }, true, deck, CardClass.HUNTER);
        return ClassicPlayer.Create(Lines).Mulligan(offer, heroClass).SequenceEqual(new[] { 1, 3, 4 });
    });

    private static void OpeningHands() => Check("the mulligan network keeps the same offered cards twice, never the Coin", () =>
    {
        var table = ClassicMulligan.Shared(ClassicPlayer.OpenMulligan);
        var deck = new short[30];
        var newer = new[] { short.MaxValue, (short)0, (short)1 };
        if (table.Keep(deck, newer, (byte)CardClass.MAGE, 0) != -1) return false;    // a card it lacks
        int kept = 0, offered = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var classes = new[] { Matches.Classes[random.Next(9)], Matches.Classes[random.Next(9)] };
            var decks = classes.Select(c => Matches.RandomDeck(c, random)).ToArray();
            var game = Matches.Start(classes[0], classes[1], decks[0], decks[1], 1, seed, true);
            var seats = new[] { game.Player1, game.Player2 };
            for (int i = 0; i < 2; i++)
            {
                var offer = Offer.Of(game, seats[i], decks[i]);
                var keep = ClassicPlayer.Create(Lines).Mulligan(offer, classes[i]).ToList();
                if (!keep.SequenceEqual(ClassicPlayer.Create(Lines).Mulligan(offer, classes[i]))) return false;
                var choices = offer.Offered.Where(c => c.CardId != "VAN_GAME_005" && c.CardId != "GAME_005")
                    .Select(c => c.EntityId).ToList();
                if (keep.Any(id => !choices.Contains(id)) || keep.Distinct().Count() != keep.Count) return false;
                kept += keep.Count;
                offered += choices.Count;
                if (!game.Process(ChooseTask.Mulligan(seats[i], keep))) return false;
            }
        }
        Console.WriteLine("      " + kept + " of " + offered + " offered cards kept");
        return kept > 0 && kept < offered;
    });

    // Five actions that must all be right: break the Taunt with the Yeti and Fireblast, then hit with the Grizzly and
    // a freshly played Wolfrider. Each first move looks about as good as any other to the network.
    private static void SureWinIsTaken() => Check("a sure win of five actions is taken", () =>
    {
        var random = new Random(6);
        var game = Matches.Start(CardClass.MAGE, CardClass.WARRIOR, Matches.RandomDeck(CardClass.MAGE, random),
            Matches.RandomDeck(CardClass.WARRIOR, random), 1, 9, false);
        var me = game.CurrentPlayer;
        var foe = me.Opponent;
        foreach (var held in me.HandZone.GetAll()) me.HandZone.Remove(held);
        Entity.FromCard(me, Cards.FromId("VAN_CS2_124"), zone: me.HandZone);              // Wolfrider
        foreach (string id in new[] { "VAN_CS2_182", "VAN_CS2_125" })                      // Yeti, Grizzly
        {
            var minion = (SabberStoneCore.Model.Entities.Minion)Entity.FromCard(me, Cards.FromId(id), zone: me.BoardZone);
            minion.IsExhausted = false;
            minion[GameTag.NUM_TURNS_IN_PLAY] = 1;                  // here since an earlier turn
        }
        Entity.FromCard(foe, Cards.FromId("VAN_CS2_179"), zone: foe.BoardZone);           // Sen'jin Shieldmasta
        foe.Hero.Damage = 24;
        me.BaseMana = 5;
        me.UsedMana = 0;
        int turn = game.Turn, actions = 0;
        var player = ClassicPlayer.Create(Lines);
        while (game.State != State.COMPLETE && game.Turn == turn && actions < 10)
        {
            var decision = player.Begin(Matches.View(game, Matches.Options()), out string reason);
            if (decision == null) { Console.WriteLine("      refused: " + reason); return false; }
            Finish(decision);
            var best = decision.Best;
            Console.WriteLine("      " + decision.Text);
            var task = game.CurrentPlayer.Options().FirstOrDefault(t => best.Equals(BotAction.From(t)));
            if (task == null || !game.Process(task)) return false;
            actions++;
        }
        return game.State == State.COMPLETE && me.PlayState == PlayState.WON;
    });

    private static void ArenaGuesses() => Check("Arena guesses: legal cards, far beyond one list, Secrets differ", () =>
    {
        var belief = new ClassicBelief(ClassicPlayer.ReadArenaDecks, true);
        var position = new ClassicSim();
        var world = new ClassicSim();
        position.Clear();
        var enemy = position.P[1];
        position.P[0].Class = (byte)CardClass.WARRIOR;
        enemy.Class = (byte)CardClass.MAGE;
        enemy.HandCount = 5;
        for (int i = 0; i < enemy.HandCount; i++) enemy.Hand[i] = new HeldCard { Card = ClassicBridge.Hidden };
        enemy.DeckCount = 20;
        enemy.SecretCount = 3;
        belief.Update(position, 0);
        var drawn = new HashSet<int>();
        var secrets = new HashSet<int>();
        for (int seed = 0; seed < 300; seed++)
        {
            world.CopyFrom(position);
            belief.Deal(world, 0, seed);
            var x = world.P[1];
            for (int i = 0; i < x.HandCount; i++) drawn.Add(x.Hand[i].Card);
            for (int i = 0; i < x.DeckCount; i++) drawn.Add(x.Deck[i]);
            for (int i = 0; i < x.SecretCount; i++) secrets.Add(x.Secrets[i]);
            if (x.Secrets.Take(3).Distinct().Count() != 3) return false;
        }
        Console.WriteLine("      " + drawn.Count + " different cards, " + secrets.Count + " different Secrets");
        return drawn.Count > 100 && drawn.Concat(secrets).All(c => ClassicCards.Collectible[c]
            && (ClassicCards.Class[c] == (byte)CardClass.MAGE || ClassicCards.Class[c] == (byte)CardClass.NEUTRAL))
            && secrets.All(c => ClassicCards.Secret[c]);
    });

    private static void CardWithoutRulesIsRefused() => Check("a card without rules is refused", () =>
    {
        var other = Cards.All.Where(c => c.Id.StartsWith("VAN_") && c.Type == CardType.MINION
                && !ClassicCards.TryIndex(c.Id, out _)).OrderBy(c => c.Id, StringComparer.Ordinal).First();
        var random = new Random(4);
        var game = Matches.Start(CardClass.MAGE, CardClass.MAGE, Matches.RandomDeck(CardClass.MAGE, random),
            Matches.RandomDeck(CardClass.MAGE, random), 1, 5, false);
        Entity.FromCard(game.CurrentPlayer, other, zone: game.CurrentPlayer.HandZone);
        var decision = ClassicPlayer.Create(Lines).Begin(Matches.View(game, Matches.Options()), out string reason);
        Console.WriteLine("      " + reason);
        return decision == null && reason == "unknown card " + other.Id;
    });
}
