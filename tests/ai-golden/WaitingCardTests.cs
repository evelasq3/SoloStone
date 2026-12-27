using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// Harrison Jones went out as a plain body against a Paladin who equipped a weapon three turns later.
// The Coin paid for a hero power with three 3-mana minions in hand.
public static class WaitingCardTests
{
    private static readonly string[] PriestHand = { "EX1_558", "EX1_622", "CS1_112", "EX1_624", "CS2_235", "CS2_117" };
    private static readonly string[] ShamanHand = { "EX1_556", "EX1_012", "EX1_575", "EX1_258", "GAME_005", "EX1_093" };
    // The Classic costs and stats.
    private static readonly (string Id, int Cost, int Attack, int Health)[] Classic = {
        ("CS2_235", 1, 1, 3), ("EX1_558", 5, 5, 4), ("EX1_622", 3, 0, 0), ("CS1_112", 5, 0, 0), ("EX1_624", 6, 0, 0), ("CS2_117", 3, 3, 3),
        ("EX1_556", 3, 2, 3), ("EX1_012", 2, 1, 1), ("EX1_575", 3, 0, 3), ("EX1_258", 3, 2, 4), ("EX1_093", 4, 2, 3), ("EX1_066", 2, 3, 2) };
    private static Game Position(CardClass own, CardClass enemy, int turn, int mana, int enemyMana, int enemyHand, params string[] hand)
    {
        var g = Fixture(own, enemy); g.Turn = turn; g.Player1.BaseMana = mana; g.Player2.BaseMana = enemyMana;
        foreach (var id in hand) {
            var card = Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
            var fixedStats = Classic.FirstOrDefault(c => c.Id == id); if (fixedStats.Id == null) continue;
            card[GameTag.COST] = fixedStats.Cost;
            if (fixedStats.Health > 0) { card[GameTag.ATK] = fixedStats.Attack; card[GameTag.HEALTH] = fixedStats.Health; }
        }
        for (int i = 0; i < enemyHand; i++) Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), zone: g.Player2.HandZone);
        return g;
    }
    private static void WithDeck(CardClass heroClass, string[] cards, Action test)
    {
        var decks = new[] { new PopulationDeck("test", heroClass, cards) };
        NpcWorldHooks.ClassicPopulation = () => decks;
        try { test(); } finally { NpcWorldHooks.ClassicPopulation = null; }
    }
    private static string[] Deck(params string[] weapons) => weapons.Concat(new[] { "CS2_182", "CS2_120", "CS2_119", "CS2_231", "CS2_121", "CS2_200", "CS2_172", "CS2_124",
        "CS2_125", "CS2_127", "CS2_131", "CS2_141", "CS2_147", "CS2_150", "CS2_155" }.SelectMany(c => new[] { c, c })).Take(30).ToArray();
    // The derived plans of the Control and Midrange archetypes (AutoDeckPlan).
    private static readonly DeckPlan Control = Plan(new EvaluatorWeights(1.1, .7, 2.2, 1.3, 1.4, 2.5, 0, 0, 0, 1, 0, 0),
        new AggressionPoint(1, int.MaxValue, int.MaxValue, .5), new AggressionPoint(8, int.MaxValue, int.MaxValue, 1));
    private static readonly DeckPlan Midrange = Plan(new EvaluatorWeights(.9, 1, 2.4, 1.2, 1.6, 2, 0, 0, 0, 1.5, 0, 0),
        new AggressionPoint(1, int.MaxValue, int.MaxValue, .8), new AggressionPoint(7, int.MaxValue, int.MaxValue, 1.2));
    private static DeckPlan Plan(EvaluatorWeights weights, params AggressionPoint[] aggression) => new DeckPlan("waiting-test", "waiting-test",
        DeckPlans.DragonWarrior.MatchupClasses, new MulliganRule[0], new CardRoleEntry[0], new HoldRule[0], new RemovalThreshold[0], aggression,
        new PlanHint[0], new DiscoverPreference[0], new RewindPreference[0], weights);
    private static bool Plays(Game g, string id, DeckPlan plan)
    {
        var profile = InfiniteStatsTests.Elite();
        var job = new TurnPlannerJob(View(g), profile, plan, 71, profile.Budget.PlanNodes, null); Run(job);
        return job.Result.Line.Any(a => a.Type == PlayerTaskType.PLAY_CARD && g.IdEntityDic[a.Source].Card.Id == id);
    }
    private static Game PriestTurn(CardClass enemy, params string[] hand)
    {
        var g = Position(CardClass.PRIEST, enemy, 13, 7, 6, 8, hand); Board(g, false, "CS2_101t");
        foreach (var c in g.Player2.DeckZone.Skip(18).ToArray()) { g.Player2.DeckZone.Remove(c); g.Player2.SetasideZone.Add(c); }
        return g;
    }

    public static void TestWeaponDestructionWaitsForAWeapon() => WithDeck(CardClass.PALADIN, Deck("CS2_097", "CS2_097"), () =>
        Check(!Plays(PriestTurn(CardClass.PALADIN, PriestHand), "EX1_558", Control), "other plays use the same mana, so Harrison Jones waits for Truesilver Champion"));
    public static void TestWeaponDestructionIsABodyWithoutWeaponsToExpect() => WithDeck(CardClass.PRIEST, Deck(), () =>
        Check(Plays(PriestTurn(CardClass.PRIEST, "EX1_558", "EX1_622"), "EX1_558", Control), "no weapon will come"));
    public static void TestWeaponDestructionIsPlayedWithNothingElseToDo() => WithDeck(CardClass.PALADIN, Deck("CS2_097", "CS2_097"), () => {
        Check(Plays(PriestTurn(CardClass.PALADIN, "EX1_558"), "EX1_558", Control), "Harrison Jones as the only play");
        Check(Plays(Position(CardClass.PRIEST, CardClass.PALADIN, 5, 3, 2, 5, "EX1_066"), "EX1_066", Midrange), "Acidic Swamp Ooze as the only play");
    });
    public static void TestWeaponDestructionTakesAnEquippedWeapon() => WithDeck(CardClass.PALADIN, Deck("CS2_097", "CS2_097"), () => {
        var g = PriestTurn(CardClass.PALADIN, "EX1_558", "CS2_182", "CS2_117"); g.Player2.Hero.AddWeapon((Weapon)Entity.FromCard(g.Player2, Cards.FromId("CS2_097")));
        Check(Plays(g, "EX1_558", Control), "a full Truesilver Champion is what the card waited for");
    });

    // Extra mana stops at the maximum of 10: it pays for a second card, never for one that costs 11 or more.
    public static void TestExtraManaDoesNotPayForACardAboveTheMaximum()
    {
        double Gain(params int[] costs)
        {
            var g = Fixture(CardClass.DRUID, CardClass.PALADIN);
            foreach (int cost in costs) Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), zone: g.Player1.HandZone)[GameTag.COST] = cost;
            var own = View(g).Facts.Own;
            return (double)typeof(DeckPlanEvaluator).GetMethod("TemporaryMana", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(new DeckPlanEvaluator(Midrange), new object[] { own, own.Hand, 2, false });
        }
        Check(Gain(6, 5) > 0, "11 mana plays both cards: " + Gain(6, 5));
        Check(Gain(11) == 0 && Gain(12) == 0, "one card for 11 or 12: " + Gain(11) + " " + Gain(12));
    }
    public static void TestTheCoinWaitsForABetterPlay() =>
        Check(!Plays(Position(CardClass.SHAMAN, CardClass.PALADIN, 2, 1, 1, 4, ShamanHand), "GAME_005", Midrange), "The Coin for a hero power, with 3-mana minions next turn");
    public static void TestTheCoinBringsOutAThreeManaMinion()
    {
        var g = Position(CardClass.SHAMAN, CardClass.PALADIN, 4, 2, 2, 4, "GAME_005", "EX1_556", "EX1_093");
        Check(Plays(g, "GAME_005", Midrange) && Plays(g, "EX1_556", Midrange), "Harvest Golem a turn early");
    }
    public static void TestTheCoinIsNotHoardedWithoutEarlyPlays() =>
        Check(Plays(Position(CardClass.SHAMAN, CardClass.PALADIN, 2, 1, 1, 4, "GAME_005", "CS2_200", "CS2_200", "EX1_562"), "GAME_005", Midrange),
            "nothing to wait for: the hero power is a fine use");
}
