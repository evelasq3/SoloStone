using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static ReplyTests;

public static class BossPassTrapTests
{
    private static readonly string[] BigBoard = { "CS2_182", "CS2_182", "CS2_179", "CS2_200" };
    private static readonly DeckPlan Midrange = new DeckPlan("boss-test", "boss-test", null, null, null, null, null,
        new[] { new AggressionPoint(1, int.MaxValue, int.MaxValue, 1.2), new AggressionPoint(1, 10, int.MaxValue, .5) },
        null, null, null, new EvaluatorWeights(.9, 1.0, 2.4, 1.2, 1.6, 2, 0, 0, 0, 1.5, 0, 0));

    private static Game Encounter(string hero, string power, int health, string[] hand, int turn = 24)
    {
        var game = new Game(new GameConfig {
            Player1HeroCard = Cards.FromId("ULDA_Reno"), Player1HeroPower = Cards.FromId("ULDA_Reno_HP1"),
            Player2HeroCard = Cards.FromId(hero), Player2HeroPower = Cards.FromId(power),
            Player1StartingHealth = 38, Player2StartingHealth = health,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Range(0, 20).Select(i => Cards.FromId(hand[i % hand.Length])).ToList(),
            StartPlayer = 2, ForceFirstPlayer = true, SkipMulligan = true, Shuffle = false, History = true, RandomSeed = 7
        });
        game.StartGame();
        game.Turn = turn;
        foreach (var player in new[] { game.Player1, game.Player2 }) {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
        }
        foreach (var id in hand) Entity.FromCard(game.Player2, Cards.FromId(id), zone: game.Player2.HandZone);
        return game;
    }

    private static FairBotState BossView(Game game) => FairBotState.Create(game, 2, 71, DeckStyle.Tempo,
        new FairOptions { TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });

    private static TurnPlannerJob Plan(FairBotState view, NpcProfile profile = null)
    {
        var job = TurnPlanner.Job(view, profile ?? NpcCatalog.All[0], Midrange, 71);
        Run(job);
        Check(job.Result.Stop == SearchStop.Exhausted && !job.Result.Interrupted,
            "fixture must complete its allotted search: " + PlannerTests.Describe(job.Result));
        return job;
    }

    private static void CheckGoldenPlay(FairBotState view)
    {
        var profile = NpcCatalog.All[0];
        var decision = new GoldenPilot(profile, Midrange).Decide(view, new GoldenContext(view.Facts.Turn, 0, 71, profile));
        Check(decision.Stop == nameof(SearchStop.Exhausted) && decision.Action.Type == PlayerTaskType.PLAY_CARD,
            "GoldenPilot must finish its search and develop: " + decision.Stop + " " + decision.Action);
    }

    public static void TestVeshDevelopsMurlocs()
    {
        foreach (int turn in new[] { 22, 24, 26 }) foreach (int health in new[] { 223, 40 }) {
            var hand = new[] { "CORE_EX1_103", "ULD_723", "ULD_289", "EX1_062" }.Take(turn == 22 ? 2 : turn == 24 ? 3 : 4).ToArray();
            var game = Encounter("ULDA_BOSS_39h", "ULDA_BOSS_39p1", health, hand, turn);
            var ids = new[] { "UNG_011", "OG_083", "TLC_240t", "TLC_240t2", "TLC_240t3", "UNG_073", "GIL_678" };
            int[] attacks = { 3, 6, 3, 3, 3, 3, 3 }, healths = { 1, 4, 2, 2, 2, 3, 2 };
            for (int i = 0; i < ids.Length; i++) {
                var minion = Board(game, true, ids[i]);
                minion.AttackDamage = attacks[i];
                minion.Health = healths[i];
                minion.HasDivineShield = i == 3;
            }
            if (turn == 22) {
                foreach (var ownId in new[] { "LOE_076", "TLC_225", "DAL_433" }) Board(game, false, ownId);
            }
            new WeaponTask("CS2_082").Process(game, game.Player1, game.Player1.Hero, null);
            var view = BossView(game);
            Check(view.Facts.Own.Hero.Immune && DeckPlanEvaluator.PublicThreatBound(view.Facts) == 0,
                "Made of Murlocs prevents face attacks at both health totals");
            Check(view.Facts.Own.Hero.Health == health && view.Facts.Opponent.Hero.Health == 38
                && view.Facts.Opponent.Weapon.Attack == 1 && view.Facts.Opponent.Weapon.Durability == 2,
                "Vesh fixture health and weapon must match the capture");
            CheckGoldenPlay(view);
        }
    }

    public static void TestTekahnDefendsUnderSoulPyre()
    {
        var game = Encounter("ULDA_BOSS_67h", "ULDA_BOSS_67p3", 25, new[] { "CS2_182", "CS2_200", "EX1_062", "CS2_179" });
        foreach (var id in BigBoard) Board(game, true, id);
        var view = BossView(game);
        var taunt = view.Facts.Own.Hand.Single(c => c.CardId == "CS2_179");
        var defended = view.Apply(view.Actions.Single(a => a.Source == taunt.EntityId));
        Check(defended.Facts.Own.Hero.Health == 21 && DeckPlanEvaluator.PublicFaceDamage(
            defended.Facts.Own, defended.Facts.Opponent, defended.Facts.CurrentPlayerId) == 11,
            "Soul Pyre costs 4 health and Sen'jin diverts the Ogre's 6 attack");
        var limited = NpcCatalog.All[0].WithBudget(new Budget(28000, 7000, 500, 8, 2, 160, 16));
        foreach (var profile in new[] { NpcCatalog.All[0], limited }) {
            var job = Plan(view, profile);
            Check(job.DiagnosticReplies.Any(n => n.Actions.Count == 0)
                && job.DiagnosticReplies.Any(n => n.Actions.Count == 1 && n.Actions[0].Source == taunt.EntityId),
                "reply shortlist must compare the cheap Taunt with passing");
            Check(job.Result.Line[0].Source == taunt.EntityId,
                "Tekahn must use Sen'jin to defend without burning extra health: " + PlannerTests.Describe(job.Result));
        }
        // Tight node cap (2,100) starts at 0 planned replies and refits to 2; defensive margins must still be enabled.
        var refitJob = TurnPlanner.Job(view, NpcCatalog.All[0], Midrange, 71, 2100);
        Run(refitJob);
        Check(refitJob.DiagnosticReplies.Any(n => n.Actions.Count == 0)
            && refitJob.DiagnosticReplies.Any(n => n.Actions.Count == 1 && n.Actions[0].Source == taunt.EntityId)
            && refitJob.Result.Line[0].Source == taunt.EntityId,
            "capped Soul Pyre refit (0->2 replies) must still reserve and pick Sen'jin Taunt: " + PlannerTests.Describe(refitJob.Result));
    }

    public static void TestCarouselDevelopsThroughRotation()
    {
        foreach (bool enemyBoard in new[] { false, true }) {
            var game = Encounter("DALA_BOSS_34h", "DALA_BOSS_34p", 40, new[] { "EX1_103", "CS2_182", "CS2_179", "CS2_200" });
            if (enemyBoard) foreach (var id in BigBoard) Board(game, true, id);
            var view = BossView(game);
            var job = Plan(view);
            var hand = view.Facts.Own.Hand.Select(c => c.EntityId).ToArray();
            Check(job.Result.Line.Count(a => a.Type == PlayerTaskType.PLAY_CARD) >= 2,
                "Carousel must develop through the first rotated minion");
            foreach (var action in job.Result.Line.Where(a => a.Type != PlayerTaskType.END_TURN)) view = view.Apply(action);
            Check(view.ForReplyEndTurn().Facts.Own.Board.Any(c => hand.Contains(c.EntityId)),
                "Carousel must keep a played body after rotation");
        }
    }

    public static void TestABossKeepsTheSpellThatDevelops()
    {
        foreach (var id in new[] { "CFM_713", "EX1_345" }) {
            var game = Encounter("ULDA_BOSS_39h", "ULDA_BOSS_39p1", 40, new[] { id });
            foreach (var minion in BigBoard) Board(game, true, minion);
            Check(Plan(BossView(game)).Result.Line[0].Type == PlayerTaskType.PLAY_CARD,
                "the spell adds a body, so leaving it out would be passing again: " + id);
        }
    }

    public static void TestCarouselHoldsLoneGiveaway()
    {
        var view = BossView(Encounter("DALA_BOSS_34h", "DALA_BOSS_34p", 40, new[] { "CS2_182" }));
        Check(Plan(view).Result.Line[0].Type == PlayerTaskType.END_TURN,
            "playing the sole minion gives it away for nothing");
    }

    public static void TestActiveFlyingAndSpectralSwordsmanDevelop()
    {
        var hand = new[] { "CS2_182" };
        var flying = Encounter("DALA_BOSS_07h", "DALA_BOSS_07p2", 16, hand);
        var hero = flying.Player2.Hero;
        hero.HeroPower[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
        Generic.AddEnchantmentBlock(flying, Cards.FromId("DALA_BOSS_07e"), hero.HeroPower, hero);
        var spectral = Encounter("ULDA_BOSS_20h", "ULDA_BOSS_20p", 16, hand);
        new WeaponTask("CS2_082").Process(spectral, spectral.Player2, spectral.Player2.Hero, null);
        spectral.Player2.Hero.IsExhausted = true;
        foreach (var game in new[] { flying, spectral }) {
            foreach (var id in BigBoard) Board(game, true, id);
            var view = BossView(game);
            var end = view.ForReplyEndTurn();
            Check(end.Facts.Own.Hero.Immune || end.Facts.Own.Hero.Stealth, "protection must persist into the reply");
            Check(DeckPlanEvaluator.PublicThreatBound(end.Facts) == 0, "protected heroes cannot be attacked");
            CheckGoldenPlay(view);
        }
    }

    public static void TestOrdinaryHeroPassesRatherThanCastLethalHellfire()
    {
        var game = Fixture(CardClass.WARLOCK);
        game.Player1.Hero.Damage = 27;
        game.Player1.Hero.HeroPower.Cost = 20;
        game.Player2.Hero.HeroPower.Cost = 20;
        foreach (var card in game.Player2.DeckZone.ToArray())
            game.Player2.SetasideZone.Add(game.Player2.DeckZone.Remove(card));
        Entity.FromCard(game.Player1, Cards.FromId("CS2_062"), zone: game.Player1.HandZone);
        var view = View(game);
        var cast = view.Actions.Single(a => a.Type == PlayerTaskType.PLAY_CARD);
        Check(view.Apply(cast).Facts.Own.PlayState == PlayState.LOST, "Hellfire must be lethal to the caster");
        Check(Plan(view).Result.Line[0].Type == PlayerTaskType.END_TURN, "keep Hellfire while it would kill its caster");
    }
}
