using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class GdbNonStarshipProof
{
    private static readonly string[] ExpectedCollectibleIds =
    {
        "GDB_113", "GDB_116", "GDB_117", "GDB_118", "GDB_119", "GDB_121", "GDB_122", "GDB_123", "GDB_125", "GDB_126",
        "GDB_127", "GDB_128", "GDB_129", "GDB_131", "GDB_132", "GDB_133", "GDB_134", "GDB_135", "GDB_136", "GDB_137",
        "GDB_138", "GDB_139", "GDB_140", "GDB_141", "GDB_142", "GDB_143", "GDB_144", "GDB_145", "GDB_226", "GDB_227",
        "GDB_228", "GDB_229", "GDB_230", "GDB_231", "GDB_232", "GDB_233", "GDB_234", "GDB_235", "GDB_237", "GDB_301",
        "GDB_302", "GDB_303", "GDB_304", "GDB_305", "GDB_310", "GDB_311", "GDB_320", "GDB_321", "GDB_322", "GDB_330",
        "GDB_331", "GDB_333", "GDB_341", "GDB_343", "GDB_434", "GDB_435", "GDB_439", "GDB_440", "GDB_441", "GDB_442",
        "GDB_443", "GDB_444", "GDB_445", "GDB_447", "GDB_448", "GDB_450", "GDB_451", "GDB_452", "GDB_454", "GDB_455",
        "GDB_456", "GDB_457", "GDB_460", "GDB_461", "GDB_462", "GDB_463", "GDB_464", "GDB_467", "GDB_468", "GDB_469",
        "GDB_470", "GDB_471", "GDB_472", "GDB_473", "GDB_475", "GDB_477", "GDB_478", "GDB_479", "GDB_720", "GDB_721",
        "GDB_722", "GDB_723", "GDB_726", "GDB_728", "GDB_840", "GDB_841", "GDB_842", "GDB_843", "GDB_844", "GDB_846",
        "GDB_851", "GDB_852", "GDB_854", "GDB_855", "GDB_857", "GDB_860", "GDB_861", "GDB_862", "GDB_863", "GDB_864",
        "GDB_870", "GDB_873", "GDB_874", "GDB_875", "GDB_877", "GDB_878", "GDB_881", "GDB_882", "GDB_883", "GDB_901",
        "GDB_902"
    };

    private static readonly string[] ExcludedStarshipIds =
    {
        "GDB_100", "GDB_101", "GDB_102", "GDB_103", "GDB_104", "GDB_105", "GDB_106", "GDB_107", "GDB_108", "GDB_109",
        "GDB_110", "GDB_111", "GDB_112", "GDB_120", "GDB_124", "GDB_130", "GDB_340", "GDB_465", "GDB_466", "GDB_474",
        "GDB_476", "GDB_845", "GDB_856", "GDB_876"
    };

    private static readonly HashSet<string> Verified = new HashSet<string>(StringComparer.Ordinal);

    [GroupProof("wild-gdb")]
    internal static void Run()
    {
        Verified.Clear();
        TestCatalogAndExclusions();
        TestDeathKnightCards();
        TestDemonHunterCards();
        TestDruidCards();
        TestHunterCards();
        TestMageCards();
        TestPaladinCards();
        TestPriestCards();
        TestRogueCards();
        TestShamanAndAsteroidsCards();
        TestWarlockCards();
        TestWarriorCards();
        TestNeutralAndNextDraeneiCards();
        TestCloneAndSnapshotRoundTrip();
        TestAstraReviewRegressions();
        TestAstraPass2Regressions();

        var missing = ExpectedCollectibleIds.Where(id => !Verified.Contains(id)).ToArray();
        Check(missing.Length == 0, "Every collectible GDB card must be verified: missing " + string.Join(",", missing));
        Console.WriteLine($"PASS wild-gdb: {Verified.Count}/121 collectible non-Starship GDB cards verified + CloneExact + Snapshot round-trip");
    }

    private static void Mark(params string[] ids)
    {
        foreach (var id in ids) Verified.Add(id);
    }

    private static int PlainHandCost(Game g, Controller c, IPlayable p)
    {
        var clone = g.Clone();
        var owner = clone.Player1.Id == c.Id ? clone.Player1 : clone.Player2;
        var existing = (IPlayable)clone.IdEntityDic[p.Id];
        Generic.RemoveFromZone(owner, existing);
        var plain = Generic.DrawCard(owner, p.Card);
        clone.DeathProcessingAndAuraUpdate();
        return plain.Cost;
    }

    private static void Check(bool cond, string message)
    {
        if (!cond) throw new Exception("GdbNonStarshipProof FAILED: " + message);
    }

    private static Game NewGame(CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.WARRIOR,
        IEnumerable<string> p1Deck = null, IEnumerable<string> p2Deck = null, bool enableCorpses = false, int seed = 1935)
    {
        var p1Custom = p1Deck?.ToArray();
        var p2Custom = p2Deck?.ToArray();
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            FillDecks = false,
            Shuffle = false,
            History = true,
            RandomSeed = seed,
            PoolFormat = GenerationFormat.Wild,
            EnableCorpses = enableCorpses,
            Player1Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.Step = Step.MAIN_ACTION;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.TemporaryMana = 0;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.TemporaryMana = 0;
        game.Player2.UsedMana = 0;
        if (p1Custom != null) SetDeck(game.Player1, p1Custom);
        if (p2Custom != null) SetDeck(game.Player2, p2Custom);
        if (enableCorpses)
            game.Player1[GameTag.CORPSES] = 10;
        return game;
    }

    private static void SetDeck(Controller c, IEnumerable<string> cardIds)
    {
        foreach (var p in c.DeckZone.ToArray()) c.DeckZone.Remove(p);
        foreach (var id in cardIds) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)));
    }

    private static void ClearHand(Controller c)
    {
        foreach (var p in c.HandZone.ToArray()) c.HandZone.Remove(p);
    }

    private static IPlayable PutHand(Controller c, string cardId)
    {
        var e = Entity.FromCard(c, Cards.FromId(cardId));
        Generic.AddHandPhase(c, e);
        c.Game.AuraUpdate();
        return e;
    }

    private static Minion PutBoard(Controller c, string cardId)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(cardId));
        Generic.SummonBlock(c.Game, m, -1, c.Hero);
        m.IsExhausted = false;
        c.Game.AuraUpdate();
        return m;
    }

    private static void Play(Game g, IPlayable card, IPlayable target = null, int chooseOne = 0)
    {
        var c = card.Controller;
        c.BaseMana = 10;
        c.UsedMana = 0;
        c.TemporaryMana = 10;
        g.AuraUpdate();
        bool ok = Generic.PlayCard(c, card, target, -1, chooseOne);
        Check(ok, $"PlayCard failed for {card.Card.Id}");
    }

    private static void PickFirstChoice(Game g, Controller c)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > 0, "Expected open Discover/Choice");
        int pick = c.Choice.Choices[0];
        var pending = g.GetPendingDecisions().ToArray();
        if (pending.Length > 0)
            Check(g.TryAnswer(new DecisionAnswer(pending[0].Id, pending[0].ControllerId, new[] { pick }), out var err),
                "DecisionAnswer failed: " + err);
        else
            Check(g.Process(ChooseTask.Pick(c, pick)), "Legacy ChooseTask.Pick failed");
    }

    private static void TestCatalogAndExclusions()
    {
        Check(ExpectedCollectibleIds.Length == 121, "Expected 121 collectible GDB non-Starship cards");
        foreach (var id in ExpectedCollectibleIds)
        {
            var c = Cards.FromId(id);
            Check(c != null && c.Implemented && c.ExcludeFromLegacyRandomPools, $"{id} must be implemented & excluded from legacy pools");
        }
        foreach (var id in ExcludedStarshipIds)
        {
            var c = Cards.FromId(id);
            Check(c != null && !ExpectedCollectibleIds.Contains(id), $"Starship card {id} must NOT overlap G01 non-Starship list");
        }
        Check(ExpectedCollectibleIds.All(id => !id.StartsWith("SC_", StringComparison.Ordinal)), "SC_* cards must NOT overlap G01 non-Starship list");
    }

    private static void TestDeathKnightCards()
    {
        // GDB_113 Airlock Breach (with 5 Corpses -> 2x 5/5 Taunt + +10 Hero Health)
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, enableCorpses: true);
        int hpBefore = g.Player1.Hero.BaseHealth;
        Play(g, PutHand(g.Player1, "GDB_113"));
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_113t") == 2, "GDB_113 summons two 5/5s with 5 Corpses");
        Check(g.Player1.Hero.BaseHealth == hpBefore + 10, "GDB_113 gives hero +10 Health total");
        Check(CorpseRules.Available(g.Player1) == 5, "GDB_113 spends 5 Corpses");

        // GDB_468 Wakener of Souls (resurrects different friendly Deathrattle minion)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, enableCorpses: true);
        var loot = PutBoard(g.Player1, "EX1_096"); // Loot Hoarder (Deathrattle)
        loot.Destroy(); g.DeathProcessingAndAuraUpdate();
        var wakener = PutBoard(g.Player1, "GDB_468");
        wakener.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "EX1_096"), "GDB_468 resurrects friendly Deathrattle minion");
        Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "GDB_468" && m[GameTag.HAS_BEEN_REBORN] == 1), "GDB_468 Reborn triggers");

        // GDB_469 Auchenai Death-Speaker (copies Reborn friendly minion)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, enableCorpses: true);
        PutBoard(g.Player1, "GDB_469");
        var rebornMinion = PutBoard(g.Player1, "GDB_468");
        rebornMinion.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_468") == 2, "GDB_469 summons a copy of Reborn friendly minion");

        // GDB_470 Exarch Maladaar (next card this turn costs Corpses instead of Mana)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, enableCorpses: true);
        Play(g, PutHand(g.Player1, "GDB_470"));
        g.Player1.BaseMana = 1; g.Player1.TemporaryMana = 0; g.Player1.UsedMana = 1; // 0 mana!
        var yeti = PutHand(g.Player1, "CS2_182"); // 4-cost
        g.AuraUpdate();
        Check(Generic.PlayCard(g.Player1, yeti), "GDB_470 lets 4-cost minion be played with 0 Mana and 10 Corpses");
        Check(CorpseRules.Available(g.Player1) == 6, "GDB_470 spent 4 Corpses");

        // GDB_475 Orbital Moon (Taunt + Lifesteal, + Reborn if adjacent card played this turn)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var coin = PutHand(g.Player1, "GAME_005");
        var moon = PutHand(g.Player1, "GDB_475");
        var target = PutBoard(g.Player1, "CS2_182");
        Check(!PoweredUp.IsMet(moon), "GDB_475 not powered before adjacent play");
        Play(g, coin);
        Check(PoweredUp.IsMet(moon), "GDB_475 powered after adjacent play");
        Play(g, moon, target);
        Check(target[GameTag.TAUNT] == 1 && target[GameTag.LIFESTEAL] == 1 && target[GameTag.REBORN] == 1, "GDB_475 grants Taunt, Lifesteal, Reborn");

        // GDB_477 The 8 Hands From Beyond (destroys both decks except 8 highest cost)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE,
            p1Deck: Enumerable.Repeat("CS2_189", 10).Concat(Enumerable.Repeat("CS2_182", 8)),
            p2Deck: Enumerable.Repeat("CS2_189", 10).Concat(Enumerable.Repeat("CS2_182", 8)));
        Play(g, PutHand(g.Player1, "GDB_477"));
        Check(g.Player1.DeckZone.Count == 8 && g.Player1.DeckZone.All(p => p.Card.Id == "CS2_182"), "GDB_477 keeps 8 highest cost in P1 deck");
        Check(g.Player2.DeckZone.Count == 8 && g.Player2.DeckZone.All(p => p.Card.Id == "CS2_182"), "GDB_477 keeps 8 highest cost in P2 deck");

        // GDB_478 Assimilating Blight (Discover 3-cost Deathrattle minion, summon with Reborn)
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
        Play(g, PutHand(g.Player1, "GDB_478"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.BoardZone.AnyInteractable(m => m[GameTag.REBORN] == 1), "GDB_478 summons discovered 3-cost Deathrattle minion with Reborn");

        Mark("GDB_113", "GDB_468", "GDB_469", "GDB_470", "GDB_475", "GDB_477", "GDB_478");
    }

    private static void TestDemonHunterCards()
    {
        // GDB_116 Eldritch Being (Outcast & Spellburst shuffle hand)
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutHand(g.Player1, "CS2_182");
        PutHand(g.Player1, "CS2_189");
        var being = PutHand(g.Player1, "GDB_116");
        Play(g, being); // right edge -> Outcast
        Play(g, PutHand(g.Player1, "GAME_005")); // triggers Spellburst
        Check(g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_116")[GameTag.SPELLBURST] == 0, "GDB_116 Spellburst spent");

        // GDB_117 Dirdra, Rebel Captain (shuffles 8 Crewmates; DR draws 2 Crewmates)
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 5));
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var dirdraCard = PutHand(g.Player1, "GDB_117");
        Play(g, dirdraCard);
        Check(g.Player1.DeckZone.Count(p => p.Card[(GameTag)3631] > 0) == 8, "GDB_117 shuffles all 8 Crewmates into deck");
        var dirdra = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_117");
        dirdra.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.HandZone.Count(p => p.Card[(GameTag)3631] > 0) == 2, "GDB_117 Deathrattle draws 2 Crewmates");

        // GDB_118 Xor'toth, Breaker of Stars (Stars on both ends; collide -> 5 dmg to all enemies)
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var filler = PutHand(g.Player1, "GAME_005");
        var xortoth = PutHand(g.Player1, "GDB_118");
        var enemyMinion = PutBoard(g.Player2, "CS2_182"); // 4/5
        Play(g, xortoth);
        Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone[0].Card.Id == "GDB_118t" && g.Player1.HandZone[2].Card.Id == "GDB_118t2",
            "GDB_118 adds Stars to both ends of hand");
        Check(g.Player2.Hero.Health == 30, "Stars do not collide while separated");
        Play(g, filler); // removes middle card -> Stars collide!
        Check(g.Player1.HandZone.Count == 0 && g.Player2.Hero.Health == 25 && enemyMinion.IsDead,
            "Stars collide when adjacent, destroying both and dealing 5 to all enemies");

        // GDB_119 Emergency Meeting + Crewmate adjoining summon + GDB_471 Voronei Recruiter + GDB_473 Headhunt
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_119"));
        Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone[0].Card[(GameTag)3631] > 0
            && g.Player1.HandZone[1].Card.IsRace(Race.DEMON) && g.Player1.HandZone[1].Card.Cost <= 3
            && g.Player1.HandZone[2].Card[(GameTag)3631] > 0, "GDB_119 adds Crewmate, <=3 Demon, Crewmate");
        // Adjoining Crewmate summon: put 3 Crewmates next to each other and play the middle one
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutHand(g.Player1, "GDB_471t");
        var midCrew = PutHand(g.Player1, "GDB_471t2");
        PutHand(g.Player1, "GDB_471t3");
        Play(g, midCrew);
        Check(g.Player1.BoardZone.CountInteractable() == 3 && g.Player1.HandZone.Count == 0,
            "Playing Crewmate summons all adjoining Crewmates");

        // GDB_471 Voronei Recruiter (end of turn adds Crewmate)
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutBoard(g.Player1, "GDB_471");
        g.Process(EndTurnTask.Any(g.Player1));
        Check(g.Player1.HandZone.Any(p => p.Card[(GameTag)3631] > 0), "GDB_471 gives Crewmate at end of turn");

        // GDB_473 Headhunt (2 dmg + random Crewmate)
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_473"), g.Player2.Hero);
        Check(g.Player2.Hero.Health == 28 && g.Player1.HandZone.Any(p => p.Card[(GameTag)3631] > 0), "GDB_473 deals 2 and adds Crewmate");

        // GDB_902 Infiltrate (choose minion, deal 3 to all other minions)
        g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        var spared = PutBoard(g.Player1, "CS2_182"); // 4/5
        var allyHit = PutBoard(g.Player1, "CS2_182");
        var enemyHit = PutBoard(g.Player2, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_902"), spared);
        Check(spared.Health == 5 && allyHit.Health == 2 && enemyHit.Health == 2, "GDB_902 spares target and deals 3 to all others");

        Mark("GDB_116", "GDB_117", "GDB_118", "GDB_119", "GDB_471", "GDB_473", "GDB_902");
    }

    private static void TestDruidCards()
    {
        // GDB_851 Astral Phaser (Choose One: 2 dmg to 2 enemy minions OR Dormant 2 turns)
        var g = NewGame(CardClass.DRUID, CardClass.MAGE);
        var e1 = PutBoard(g.Player2, "CS2_182");
        var e2 = PutBoard(g.Player2, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_851"), chooseOne: 1);
        Check(e1.Health == 3 && e2.Health == 3, "GDB_851 option 1 deals 2 to two enemy minions");
        Play(g, PutHand(g.Player1, "GDB_851"), target: e1, chooseOne: 2);
        Check(e1[GameTag.DORMANT] == 1 && DormantRules.TurnsRemaining(e1) == 2, "GDB_851 option 2 makes enemy minion Dormant for 2 turns");

        // GDB_852 Arkonite Revelation (draw card; if spell, costs 1 less)
        g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "CS2_029" }); // Fireball (4 mana)
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_852"));
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Cost == 3, "GDB_852 draws spell and reduces its Cost by 1");

        // GDB_854 Uluu, the Everdrifter (turn start in hand gains two Choose One choices)
        g = NewGame(CardClass.DRUID, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var uluu = PutHand(g.Player1, "GDB_854");
        Check(!uluu.ChooseOne, "GDB_854 starts without Choose One");
        g.Process(EndTurnTask.Any(g.Player1));
        g.Process(EndTurnTask.Any(g.Player2));
        Check(uluu.ChooseOne && uluu.ChooseOnePlayables?.Length == 2, "GDB_854 gains two Choose One choices at start of turn in hand");

        // GDB_855 Star Grazer (Spellburst: +8 Hero Attack this turn and +8 Armor)
        g = NewGame(CardClass.DRUID, CardClass.MAGE);
        PutBoard(g.Player1, "GDB_855");
        Play(g, PutHand(g.Player1, "GAME_005"));
        Check(g.Player1.Hero.AttackDamage == 8 && g.Player1.Hero.Armor == 8, "GDB_855 Spellburst gives +8 Attack and +8 Armor");

        // GDB_857 Final Frontier (Discover 10-cost minion from Past, set Cost to 1)
        g = NewGame(CardClass.DRUID, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_857"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Cost == 10 && g.Player1.HandZone[0].Cost == 1,
            "GDB_857 discovers 10-cost Past minion and sets Cost to 1");

        // GDB_882 Cosmic Phenomenon (summon three 2/3 Taunts; if board full, give minions +1/+1)
        g = NewGame(CardClass.DRUID, CardClass.MAGE);
        for (int i = 0; i < 4; i++) PutBoard(g.Player1, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_882"));
        Check(g.Player1.BoardZone.IsFull && g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_882t").AttackDamage == 3,
            "GDB_882 fills board with 2/3s and buffs all +1/+1 to 3/4");

        // GDB_883 Distress Signal (summon two 2-cost minions, refresh 2 Mana)
        g = NewGame(CardClass.DRUID, CardClass.MAGE);
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 4; g.Player1.TemporaryMana = 0;
        var ds = PutHand(g.Player1, "GDB_883");
        Check(Generic.PlayCard(g.Player1, ds), "Play GDB_883");
        Check(g.Player1.BoardZone.CountInteractable() == 2 && g.Player1.RemainingMana == 4, "GDB_883 summons 2 minions and refreshes 2 Mana");

        Mark("GDB_851", "GDB_852", "GDB_854", "GDB_855", "GDB_857", "GDB_882", "GDB_883");
    }

    private static void TestHunterCards()
    {
        // GDB_841 Rangari Scout + GDB_843 Parallax Cannon + GDB_237 Alien Encounters + GDB_844 Detailed Notes + GDB_846 Exarch Naielle
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_189", "CS2_029" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutBoard(g.Player1, "GDB_841"); // Rangari Scout
        var cannon = PutHand(g.Player1, "GDB_843");
        Play(g, cannon);
        Check(g.Player1.Hero.Weapon.AttackDamage == 2, "GDB_843 starts at 2 Attack");
        var aliens = PutHand(g.Player1, "GDB_237");
        Check(aliens.Cost == 5, "GDB_237 starts at 5 Cost");

        // Play GDB_844 Detailed Notes -> triggers Discover + Parallax Cannon Spellburst (Immune) + Rangari Scout copy + Alien Encounters discount
        Play(g, PutHand(g.Player1, "GDB_844"));
        PickFirstChoice(g, g.Player1);
        g.AuraUpdate();
        Check(g.Player1.Hero.IsImmune, "GDB_843 Spellburst makes hero Immune this turn");
        Check(g.Player1.Hero.Weapon.AttackDamage == 4, "GDB_843 gains +2 Attack after Discover this turn");
        Check(aliens.Cost == 4, "GDB_237 costs 1 less after Discover");
        Check(g.Player1.HandZone.Count(p => p.Card.IsRace(Race.BEAST) && p.Card.Cost >= 5) == 2,
            "GDB_844 + GDB_841 give discovered >=5 Beast (-2 cost) and a copy");
        Check(g.Player1.HandZone.Any(p => p.Card.IsRace(Race.BEAST) && p.Cost == p.Card.Cost - 2),
            "GDB_844 reduces discovered Beast Cost by 2");

        // Play GDB_237 Alien Encounters
        Play(g, aliens);
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_237t") == 2, "GDB_237 summons two 2/5 Taunt Beasts");

        // GDB_846 Exarch Naielle (replaces Hero Power with 1-mana Tracking)
        Play(g, PutHand(g.Player1, "GDB_846"));
        Check(g.Player1.Hero.HeroPower.Card.Id == "GDB_846hp" && g.Player1.Hero.HeroPower.Cost == 1, "GDB_846 replaces HP with 1-mana Tracking");
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
        g.Process(HeroPowerTask.Any(g.Player1));
        PickFirstChoice(g, g.Player1);

        // GDB_840 Extraterrestrial Egg (DR: summon 3/5 Beast that attacks lowest Health enemy)
        g = NewGame(CardClass.HUNTER, CardClass.MAGE);
        var egg = PutBoard(g.Player1, "GDB_840");
        var smallEnemy = PutBoard(g.Player2, "CS2_189"); // 1/1 Elven Archer
        PutBoard(g.Player2, "CS2_182"); // 4/5 Yeti
        egg.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(smallEnemy.IsDead && g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "GDB_840t" && m.Health == 4),
            "GDB_840 summons 3/5 Beast that attacks lowest Health enemy");

        // GDB_842 Gorm the Worldeater (Dormant 5; end of turn destroys right minion to awaken 2 turns sooner)
        g = NewGame(CardClass.HUNTER, CardClass.MAGE);
        Play(g, PutHand(g.Player1, "GDB_842"));
        var gorm = g.Player1.BoardZone.Slots.OfType<Minion>().First(m => m.Card.Id == "GDB_842");
        Check(gorm[GameTag.DORMANT] == 1 && DormantRules.TurnsRemaining(gorm) == 5, "GDB_842 enters Dormant for 5 turns");
        var snack = PutBoard(g.Player1, "CS2_182");
        g.Process(EndTurnTask.Any(g.Player1));
        Check(snack.IsDead && DormantRules.TurnsRemaining(gorm) == 3, "GDB_842 destroys right minion and accelerates 2 turns (5 -> 3)");

        Mark("GDB_237", "GDB_840", "GDB_841", "GDB_842", "GDB_843", "GDB_844", "GDB_846");
    }

    private static void TestMageCards()
    {
        // GDB_133 Pocket Dimension (Discover spell; repeat until seeing one a second time)
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 42);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_133"));
        int picks = 0;
        while (g.Player1.Choice != null && picks < 12)
        {
            PickFirstChoice(g, g.Player1);
            picks++;
        }
        Check(picks >= 1 && g.Player1.HandZone.Count == picks && g.Player1.Choice == null,
            $"GDB_133 loops discovers until duplicate or full hand (got {picks})");

        // GDB_134 Arkwing Pilot (end of turn 3 dmg + Spellburst summons copy)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        PutBoard(g.Player1, "GDB_134");
        Play(g, PutHand(g.Player1, "GAME_005"));
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_134") == 2, "GDB_134 Spellburst summons Arkwing Pilot");
        g.Process(EndTurnTask.Any(g.Player1));
        Check(g.Player2.Hero.Health == 24, "Two GDB_134s deal 6 total at end of turn");

        // GDB_135 Ingenious Artificer (Next Draenei refreshes Mana equal to Attack)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_135"));
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 7; g.Player1.TemporaryMana = 0;
        var draenei = PutHand(g.Player1, "GDB_720"); // 1 mana 2/1 Draenei
        Check(Generic.PlayCard(g.Player1, draenei), "Play Draenei after GDB_135");
        // Paid 1 (UsedMana 8), refreshed 2 (UsedMana 6 -> RemainingMana 4)
        Check(g.Player1.RemainingMana == 4, $"GDB_135 refreshed 2 Mana (remaining={g.Player1.RemainingMana})");

        // GDB_136 Exarch Hataaru (Discover spell -1 cost; play it this turn -> repeat Discover!)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_136"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 1, "GDB_136 discovered a spell");
        var discSpell = g.Player1.HandZone[0];
        Check(discSpell.Cost == Math.Max(0, discSpell.Card.Cost - 1), "GDB_136 reduced spell Cost by 1");
        // Make sure there's a target on board in case the discovered spell needs one
        var dummyEnemy = PutBoard(g.Player2, "CS2_182");
        var dummyAlly = PutBoard(g.Player1, "CS2_182");
        ICharacter spellTarget = discSpell.ValidPlayTargets.FirstOrDefault(discSpell.IsValidPlayTarget);
        if (Generic.PlayCard(g.Player1, discSpell, spellTarget))
        {
            Check(g.Player1.Choice != null, "Playing Hataaru's discovered spell this turn repeats the Discover");
            PickFirstChoice(g, g.Player1);
        }

        // GDB_301 Supernova (fill hand with random Fire spells that cost 1)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_301"));
        Check(g.Player1.HandZone.IsFull && g.Player1.HandZone.All(p => p.Card[GameTag.SPELL_SCHOOL] == 2 && p.Cost == 1),
            "GDB_301 fills hand with 1-cost Fire spells");

        // GDB_302 Blazing Accretion (destroy top 3; Fire spells & Elementals drawn instead)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_029", "GDB_303" }); // Yeti (destroy), Fireball (draw), Blasteroid Elemental (draw)
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_302"));
        Check(g.Player1.DeckZone.IsEmpty && g.Player1.HandZone.Count == 2
            && g.Player1.HandZone.Any(p => p.Card.Id == "CS2_029")
            && g.Player1.HandZone.Any(p => p.Card.Id == "GDB_303"), "GDB_302 draws Fire spell & Elemental, destroys Yeti");

        // GDB_303 Blasteroid (shuffles 5 Fire spells costing 2 less)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: Array.Empty<string>());
        Play(g, PutHand(g.Player1, "GDB_303"));
        Check(g.Player1.DeckZone.Count == 5 && g.Player1.DeckZone.All(p => p.Card[GameTag.SPELL_SCHOOL] == 2 && p.Cost == Math.Max(0, p.Card.Cost - 2)),
            "GDB_303 shuffles 5 Fire spells costing 2 less");

        // GDB_304 Saruun (Elementals in deck gain Fire Spell Damage +1) + GDB_305 Solar Flare (cost -1 per Elemental, 2 AoE Fire)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "GDB_303" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_304"));
        var elem = Generic.Draw(g.Player1);
        Play(g, elem); // Now 2 Elementals on board (Saruun + Blasteroid with Fire Spell Damage +1)
        var flare = PutHand(g.Player1, "GDB_305");
        Check(flare.Cost == 3, $"GDB_305 costs 5 - 2 Elementals = 3 (got {flare.Cost})");
        Play(g, flare);
        Check(g.Player2.Hero.Health == 27, $"GDB_305 Fire spell dealt 2 + 1 Fire Spell Damage = 3 (hp={g.Player2.Hero.Health})");

        // GDB_456 Spontaneous Combustion (PoweredAim: untargeted random enemy unless Elemental played last turn)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        var sc1 = PutHand(g.Player1, "GDB_456");
        Check(!PoweredUp.IsMet(sc1) && PoweredAim.Dropped(sc1), "GDB_456 untargeted without Elemental last turn");
        Play(g, sc1);
        Check(g.Player2.Hero.Health == 26, "GDB_456 deals 4 to random enemy");
        g.Player1.NumElementalsPlayedLastTurn = 1;
        var sc2 = PutHand(g.Player1, "GDB_456");
        var eTarget = PutBoard(g.Player2, "CS2_182"); // 4/5
        Check(PoweredUp.IsMet(sc2) && !PoweredAim.Dropped(sc2), "GDB_456 targeted when Elemental played last turn");
        Play(g, sc2, eTarget);
        Check(eTarget.Health == 1, "GDB_456 hits chosen target when powered");

        Mark("GDB_133", "GDB_134", "GDB_135", "GDB_136", "GDB_301", "GDB_302", "GDB_303", "GDB_304", "GDB_305", "GDB_456");
    }

    private static void TestPaladinCards()
    {
        // GDB_721 Interstellar Wayfarer + GDB_726 Interstellar Starslicer + GDB_728 Interstellar Researcher
        // + GDB_137 Libram of Clarity + GDB_138 Libram of Divinity + GDB_139 Libram of Faith + GDB_141 Yrel
        var g = NewGame(CardClass.PALADIN, CardClass.WARRIOR, p1Deck: new[] { "GDB_137", "CS2_182", "CS2_182" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var wayfarer = PutHand(g.Player1, "GDB_721");
        Play(g, wayfarer); // -1
        g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_721").Destroy(); g.DeathProcessingAndAuraUpdate(); // -2
        Play(g, PutHand(g.Player1, "GDB_726")); // -3
        g.Player1.Hero.Weapon.Destroy(); g.DeathProcessingAndAuraUpdate(); // -4
        // Play two more wayfarers to hit -6 so 6-cost Libram of Faith is 0!
        Play(g, PutHand(g.Player1, "GDB_721")); // -5
        Play(g, PutHand(g.Player1, "GDB_721")); // -6

        // GDB_728 draws GDB_137 (Libram)
        Play(g, PutHand(g.Player1, "GDB_728"));
        var clarity = g.Player1.HandZone.First(p => p.Card.Id == "GDB_137");
        Check(clarity.Cost == 0 && PoweredUp.IsMet(clarity), "GDB_137 discounted to 0 and glows");
        Play(g, clarity);
        Check(g.Player1.HandZone.OfType<Minion>().Count(m => m.AttackDamage == 6 && m.BaseHealth == 6) == 2,
            "GDB_137 at (0) draws 2 minions and gives them +2/+1");

        // GDB_138 Libram of Divinity at (0) gives +3/+3 and returns at end of turn
        var div = PutHand(g.Player1, "GDB_138");
        Check(div.Cost == 0, "GDB_138 discounted to 0");
        var buffTarget = PutBoard(g.Player1, "CS2_182");
        Play(g, div, buffTarget);
        Check(buffTarget.AttackDamage == 7 && buffTarget.Health == 8, "GDB_138 gives +3/+3");
        g.Process(EndTurnTask.Any(g.Player1));
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "GDB_138"), "GDB_138 at (0) returns to hand at end of turn");
        g.Process(EndTurnTask.Any(g.Player2));

        // GDB_139 Libram of Faith at (0) summons 3/3 Divine Shield Rush Draenei
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        g.Player1[(GameTag)34801] = 6;
        var faith = PutHand(g.Player1, "GDB_139");
        Check(faith.Cost == 0, "GDB_139 discounted to 0");
        Play(g, faith);
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_139t" && m.IsRush && m.HasDivineShield) == 3,
            "GDB_139 at (0) summons three 3/3 Divine Shield Rush Draenei");

        // GDB_141 Yrel Deathrattle gives BT_025, BT_011, BT_024 (which ALSO inherit Libram discount!)
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var yrel = PutBoard(g.Player1, "GDB_141");
        yrel.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "BT_025")
            && g.Player1.HandZone.Any(p => p.Card.Id == "BT_011")
            && g.Player1.HandZone.Any(p => p.Card.Id == "BT_024"), "GDB_141 gives 3 older Librams");
        Check(g.Player1.HandZone.First(p => p.Card.Id == "BT_011").Cost == 0, "GDB Libram discounts apply to BT Librams too");

        // GDB_140 Celestial Aura (sole minion becomes 10/10 keeping damage; reverts when 2nd minion arrives)
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        var solo = PutBoard(g.Player1, "CS2_182"); // 4/5
        solo.TakeDamage(g.Player2.Hero, 2); // 4/3 (2 damage)
        Play(g, PutHand(g.Player1, "GDB_140"));
        Check(solo.AttackDamage == 10 && solo.BaseHealth == 10 && solo.Health == 8,
            $"GDB_140 sets sole minion to 10/10 keeping 2 dmg -> 10/8 (got {solo.AttackDamage}/{solo.Health})");
        PutBoard(g.Player1, "CS2_189");
        g.AuraUpdate();
        Check(solo.AttackDamage == 4 && solo.BaseHealth == 5, "GDB_140 removes 10/10 when 2nd minion enters");

        // A minion that dies in a trade is still in play until the death check removes it, so the aura cannot save it.
        // Counting only living minions switched the aura on for the dying one, then off again, and the cleanup never ended.
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        var survivor = PutBoard(g.Player1, "CS2_231"); // 1/1
        var trader = PutBoard(g.Player1, "CS2_200"); // 6/7
        var defender = PutBoard(g.Player2, "CS2_186"); // 7/7
        Play(g, PutHand(g.Player1, "GDB_140"));
        Check(trader.AttackDamage == 6 && trader.Health == 7 && survivor.Health == 1, "GDB_140 does nothing with two minions");
        trader.IsExhausted = false;
        Check(g.Process(MinionAttackTask.Any(g.Player1, trader, defender)), "GDB_140 trade accepted");
        Check(trader.Zone.Type == Zone.GRAVEYARD && defender.Zone.Type == Zone.PLAY && defender.Health == 1,
            "GDB_140 does not save a minion that died next to another one");
        Check(survivor.AttackDamage == 10 && survivor.Health == 10 && g.State == State.RUNNING && !g.CycleBudgetExhausted,
            "GDB_140 makes the last minion 10/10 once the other has died");

        // GDB_144 Lumia (after hero takes damage, becomes Immune for rest of turn)
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        PutBoard(g.Player1, "GDB_144");
        g.Player2.Hero.TakeDamage(g.Player1.Hero, 1);
        Check(g.Player2.Hero.Health == 29 && g.Player2.Hero.IsImmune, "GDB_144 makes damaged hero Immune for rest of turn");
        g.Player2.Hero.TakeDamage(g.Player1.Hero, 5);
        Check(g.Player2.Hero.Health == 29, "Immune hero takes 0 further damage");

        // GDB_462 Orbital Satellite (Discover Draenei; if adjacent played this turn, Discover another)
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var coin = PutHand(g.Player1, "GAME_005");
        var sat = PutHand(g.Player1, "GDB_462");
        Play(g, coin);
        Check(PoweredUp.IsMet(sat), "GDB_462 glows after adjacent play");
        Play(g, sat);
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.Choice != null, "GDB_462 opens second Discover when powered");
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 2, "GDB_462 adds two discovered Draenei");

        Mark("GDB_137", "GDB_138", "GDB_139", "GDB_140", "GDB_141", "GDB_144", "GDB_462", "GDB_721", "GDB_726", "GDB_728");
    }

    private static void TestPriestCards()
    {
        // GDB_439 Orbital Halo (+1/+1 & Divine Shield; costs 0 if adjacent played this turn)
        var g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var coin = PutHand(g.Player1, "GAME_005");
        var halo = PutHand(g.Player1, "GDB_439");
        Check(halo.Cost == 2, "GDB_439 costs 2 initially");
        Play(g, coin);
        g.AuraUpdate();
        Check(halo.Cost == 0 && PoweredUp.IsMet(halo), "GDB_439 costs 0 after adjacent play");
        var ally = PutBoard(g.Player1, "CS2_182");
        Play(g, halo, ally);
        Check(ally.AttackDamage == 5 && ally.Health == 6 && ally.HasDivineShield, "GDB_439 gives +1/+1 & Divine Shield");

        // GDB_440 Mystified To'cha (combined hero health == 42 -> set hero health to 42)
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 18); // 12 + 30 = 42!
        var tocha = PutHand(g.Player1, "GDB_440");
        Check(PoweredUp.IsMet(tocha), "GDB_440 glows at combined 42 Health");
        Play(g, tocha);
        Check(g.Player1.Hero.Health == 42, $"GDB_440 sets hero Health to 42 (got {g.Player1.Hero.Health})");

        // GDB_441 Anchorite (whenever another minion is Overhealed, give it that much extra Health)
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        PutBoard(g.Player1, "GDB_441");
        var patient = PutBoard(g.Player1, "CS2_182"); // 4/5 full health
        patient.TakeHeal(g.Player1.Hero, 3); // 3 overheal -> +3 Health = 4/8
        Check(patient.Health == 8 && patient.BaseHealth == 8, $"GDB_441 gives overhealed minion +3 Health (got {patient.Health})");

        // GDB_442 K'ure, the Light Beyond (Spellburst: summon random 3-cost; Holy spells don't remove!)
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        var kure = PutBoard(g.Player1, "GDB_442");
        Play(g, PutHand(g.Player1, "GDB_457"), kure); // Lightspeed (Holy spell!)
        Check(kure[GameTag.SPELLBURST] == 1 && g.Player1.BoardZone.CountInteractable() == 2,
            "GDB_442 fires on Holy spell and KEEPS Spellburst");
        Play(g, PutHand(g.Player1, "GAME_005")); // Non-Holy spell -> fires and SPENDS Spellburst
        Check(kure[GameTag.SPELLBURST] == 0 && g.Player1.BoardZone.CountInteractable() == 3,
            "GDB_442 fires on non-Holy spell and spends Spellburst");

        // GDB_452 Shield of Askara (keywords) + GDB_454 Overzealous Healer (Spellburst silences self)
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        var shield = PutBoard(g.Player1, "GDB_452");
        Check(shield[GameTag.TAUNT] == 1 && shield.HasDivineShield && shield[GameTag.LIFESTEAL] == 1, "GDB_452 keywords");
        var healer = PutBoard(g.Player1, "GDB_454");
        Play(g, PutHand(g.Player1, "GAME_005"));
        Check(healer.IsSilenced, "GDB_454 Spellburst silences itself");

        // GDB_455 Askara (next 2 Draenei summon a copy of themselves — consume BEFORE copy!)
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_455"));
        Play(g, PutHand(g.Player1, "GDB_463")); // Draenei #1 -> copied!
        Play(g, PutHand(g.Player1, "GDB_463")); // Draenei #2 -> copied!
        Play(g, PutHand(g.Player1, "GDB_463")); // Draenei #3 -> NOT copied!
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_463") == 5,
            "GDB_455 copies first 2 Draenei (2+2+1=5)");

        // GDB_457 Lightspeed (Echo + +1/+2 Rush) + GDB_460 Divine Star (3 dmg + random hand minion +3 HP) + GDB_464 Gravity Lapse
        g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var handYeti = PutHand(g.Player1, "CS2_182"); // 4/5 in hand
        var boardYeti = PutBoard(g.Player1, "CS2_182"); // 4/5
        Play(g, PutHand(g.Player1, "GDB_457"), boardYeti);
        Check(boardYeti.AttackDamage == 5 && boardYeti.Health == 7 && boardYeti.IsRush, "GDB_457 gives +1/+2 & Rush");
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "GDB_457" && p[GameTag.GHOSTLY] == 1), "GDB_457 Echo adds ghostly copy");
        Play(g, PutHand(g.Player1, "GDB_460"), boardYeti); // 3 dmg -> 5/4; handYeti -> 4/8
        Check(boardYeti.Health == 4 && ((Minion)handYeti).Health == 8, "GDB_460 deals 3 and gives hand minion +3 Health");
        Play(g, PutHand(g.Player1, "GDB_464")); // Gravity Lapse: 5/4 -> 4/4
        Check(boardYeti.AttackDamage == 4 && boardYeti.Health == 4, "GDB_464 sets Attack/Health to lower (4/4)");

        Mark("GDB_439", "GDB_440", "GDB_441", "GDB_442", "GDB_452", "GDB_454", "GDB_455", "GDB_457", "GDB_460", "GDB_464");
    }

    private static void TestRogueCards()
    {
        // GDB_467 Quasar (shuffle hand into deck, reduce deck costs by 3)
        var g = NewGame(CardClass.ROGUE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutHand(g.Player1, "CS2_182"); // 4 mana
        Play(g, PutHand(g.Player1, "GDB_467"));
        Check(g.Player1.HandZone.Count == 0 && g.Player1.DeckZone.Count == 2 && g.Player1.DeckZone.All(p => p.Cost == 1),
            "GDB_467 shuffles hand into deck and reduces all deck costs by 3");

        // GDB_472 Talgath (undamaged enemy minions take double dmg; Combo: get Backstab)
        g = NewGame(CardClass.ROGUE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GAME_005")); // activates Combo
        Play(g, PutHand(g.Player1, "GDB_472"));
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CORE_CS2_072"), "GDB_472 Combo gives Backstab");
        var enemy = PutBoard(g.Player2, "CS2_182"); // 4/5 undamaged
        enemy.TakeDamage(g.Player1.Hero, 2); // doubled to 4! -> 4/1
        Check(enemy.Health == 1, $"GDB_472 doubles damage to undamaged enemy minion (hp={enemy.Health})");
        enemy.TakeDamage(g.Player1.Hero, 1); // already damaged -> normal 1 -> dead
        Check(enemy.IsDead, "Damaged enemy minion takes normal damage");

        // GDB_873 Lucky Comet (Discover Combo minion; next Combo minion triggers Combo twice!) + GDB_870 Eredar Skulker
        g = NewGame(CardClass.ROGUE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_873"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card[GameTag.COMBO] > 0, "GDB_873 discovers Combo minion");
        Play(g, PutHand(g.Player1, "GDB_870")); // Combo already active -> triggers Combo TWICE -> +4 Attack (1+4=5) & Stealth!
        var skulker = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_870");
        Check(skulker.AttackDamage == 5 && skulker.HasStealth, $"GDB_873 doubled GDB_870 Combo (+4 Atk -> 5, got {skulker.AttackDamage})");
        Play(g, PutHand(g.Player1, "GAME_005")); // triggers GDB_870 Spellburst -> +2 more Attack = 7
        Check(skulker.AttackDamage == 7, "GDB_870 Spellburst gives +2 Attack");

        // GDB_875 Spacerock Collector (next Combo card costs 1 less) + GDB_881 Pressure Points (3 dmg + hand Combo cards cost 1 less)
        g = NewGame(CardClass.ROGUE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var comboCard = PutHand(g.Player1, "GDB_472"); // 3 mana Combo
        Play(g, PutHand(g.Player1, "GDB_875"));
        g.AuraUpdate();
        Check(comboCard.Cost == 2, "GDB_875 reduces next Combo card by 1");
        var enemyM = PutBoard(g.Player2, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_881"), enemyM);
        g.AuraUpdate();
        Check(enemyM.Health == 2 && comboCard.Cost == 1, "GDB_881 deals 3 and reduces hand Combo cards by 1");

        Mark("GDB_467", "GDB_472", "GDB_870", "GDB_873", "GDB_875", "GDB_881");
    }

    private static void TestShamanAndAsteroidsCards()
    {
        // BATTLECRY-DOUBLED ASTEROIDS: Brann (LOE_077) + GDB_434 Bolide Behemoth + GDB_435 Moonstone Mauler + GDB_901 Ultraviolet Breaker + GDB_445 Meteor Storm
        var g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, p1Deck: new[] { "CS2_182" });
        PutBoard(g.Player1, "LOE_077"); // Brann Bronzebeard (double Battlecries!)
        Play(g, PutHand(g.Player1, "GDB_434")); // Battlecry x2 -> +2 Asteroid damage!
        Check(g.Player1[(GameTag)35116] == 2, "Brann + GDB_434 gives +2 Asteroid bonus (total 4 base damage)");

        Play(g, PutHand(g.Player1, "GDB_435")); // Moonstone Mauler Battlecry x2 -> shuffles 6 Asteroids!
        Check(g.Player1.DeckZone.Count(p => p.Card.Id == "GDB_430") == 6, "Brann + GDB_435 shuffles 6 Asteroids");

        var dummy = PutBoard(g.Player2, "CS2_182"); // 4/5
        Play(g, PutHand(g.Player1, "GDB_901"), dummy); // Ultraviolet Breaker Battlecry x2 -> 3+3=6 dmg (kills Yeti) + 6 Asteroids!
        Check(dummy.IsDead && g.Player1.DeckZone.Count(p => p.Card.Id == "GDB_430") == 12,
            "Brann + GDB_901 deals 3 twice and shuffles 6 more Asteroids (12 total)");

        // Trigger Bolide Behemoth Spellburst via Meteor Storm (GDB_445): 5 AoE + 5 Asteroids + 3 Spellburst Asteroids = 20 Asteroids!
        var enemy2 = PutBoard(g.Player2, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_445"));
        Check(enemy2.IsDead && g.Player1.DeckZone.Count(p => p.Card.Id == "GDB_430") == 20,
            $"GDB_445 + GDB_434 Spellburst shuffles 5+3 more Asteroids (got {g.Player1.DeckZone.Count(p => p.Card.Id == "GDB_430")})");

        // Draw an Asteroid (GDB_430) with Spell Damage +1 (Kobold Geomancer) -> deals 4 + 1 = 5 damage and draws replacement!
        PutBoard(g.Player1, "CS2_142"); // Kobold Geomancer (Spell Damage +1)
        var asteroid = g.Player1.DeckZone.First(p => p.Card.Id == "GDB_430");
        int hpBefore = g.Player2.Hero.Health;
        Generic.Draw(g.Player1, asteroid);
        Check(g.Player2.Hero.Health <= hpBefore - 5, $"GDB_430 dealt 4 + 1 Spell Damage = 5 (hpBefore={hpBefore}, after={g.Player2.Hero.Health})");

        // GDB_443 Cosmonaut (Discover spell from deck, reduce Cost by 5)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, p1Deck: new[] { "GDB_445" }); // 6 mana
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_443"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Cost == 1, "GDB_443 discovers spell from deck and reduces Cost by 5");

        // GDB_444 Planetary Navigator (next Draenei costs 2 less, Overload 2)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_444"));
        var draenei = PutHand(g.Player1, "GDB_447"); // 5 mana Draenei
        g.AuraUpdate();
        Check(draenei.Cost == 3, "GDB_444 reduces next Draenei cost by 2");
        Play(g, draenei);
        Check(g.Player1.OverloadOwed == 2, "GDB_444 applies Overload (2) when next Draenei is played");

        // GDB_447 Farseer Nobundo + GDB_136t The Galaxy's Lens (Location Spellburst absorbs spell, Activate casts it!)
        var nobundo = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_447");
        nobundo.Destroy(); g.DeathProcessingAndAuraUpdate();
        var lens = g.Player1.BoardZone.GetLocations().First(l => l.Card.Id == "GDB_136t");
        Check(lens.Location.ConditionLocked && !LocationRules.CanActivate(g.Player1, lens, null),
            "GDB_136t starts locked until it absorbs a spell");
        Play(g, PutHand(g.Player1, "CS2_029"), g.Player2.Hero); // Fireball (6 dmg -> 24 hp)
        Check(!lens.Location.ConditionLocked && LocationRules.CanActivate(g.Player1, lens, null),
            "GDB_136t unlocks after Spellburst absorbs Fireball");
        Check(LocationRules.Activate(g.Player1, lens), "Activate GDB_136t casts absorbed Fireball");
        Check(g.Player2.Hero.Health == 18, $"GDB_136t dealt 6 Fireball damage (hp={g.Player2.Hero.Health})");

        // GDB_448 Murmur (Battlecry minions cost 1, die immediately after play)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR);
        PutBoard(g.Player1, "GDB_448");
        var bcMinion = PutHand(g.Player1, "GDB_444"); // 2 mana Battlecry
        g.AuraUpdate();
        Check(bcMinion.Cost == 1, "GDB_448 sets Battlecry minion cost to 1");
        Play(g, bcMinion);
        Check(!g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "GDB_444"), "GDB_448 destroys Battlecry minion after play");

        // GDB_451 Triangulate (Discover different spell from deck, shuffle 3 copies)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, p1Deck: new[] { "GDB_451", "CS2_029" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_451"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_029") && g.Player1.DeckZone.Count(p => p.Card.Id == "CS2_029") == 3,
            "GDB_451 draws different spell and shuffles 3 copies");

        // GDB_479 Nebula (Discover two 8-cost minions, summon with Taunt & Elusive)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_479"));
        PickFirstChoice(g, g.Player1);
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.BoardZone.CountInteractable(m => m[GameTag.TAUNT] == 1 && m.CantBeTargetedBySpells) == 2,
            "GDB_479 summons two 8-cost minions with Taunt & Elusive");

        // GDB_864 First Contact (summon two 1-cost minions, Overload 1)
        g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_864"));
        Check(g.Player1.BoardZone.CountInteractable() == 2 && g.Player1.OverloadOwed == 1, "GDB_864 summons two 1-cost minions + Overload 1");

        Mark("GDB_434", "GDB_435", "GDB_443", "GDB_444", "GDB_445", "GDB_447", "GDB_448", "GDB_451", "GDB_479", "GDB_864", "GDB_901");
    }

    private static void TestWarlockCards()
    {
        // GDB_121 Foreboding Flame + GDB_123 Abduction Ray + GDB_128 Archimonde
        var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_121")); // Demons that didn't start in deck cost 1 less
        Play(g, PutHand(g.Player1, "GDB_123")); // Get random Demon costing 2 less + Repeatable ghostly copy!
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "GDB_123" && p[GameTag.GHOSTLY] == 1), "GDB_123 repeatable copy added");
        var genDemon = g.Player1.HandZone.First(p => p.Card.IsRace(Race.DEMON));
        Check(genDemon.Cost == Math.Max(0, genDemon.Card.Cost - 3), "GDB_121 + GDB_123 reduce generated Demon by 3 total");
        ICharacter demonTarget = genDemon.ValidPlayTargets.FirstOrDefault(genDemon.IsValidPlayTarget);
        Play(g, genDemon, demonTarget);
        // Play Archimonde -> re-summons generated Demon
        Play(g, PutHand(g.Player1, "GDB_128"));
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == genDemon.Card.Id) >= 2,
            "GDB_128 summons Demon played that didn't start in deck");

        // GDB_122 Infernal Stratagem (+3/+3; if Demon, next Demon costs 2 less)
        g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
        var demon = PutBoard(g.Player1, "CS2_065"); // Voidwalker 1/3 Demon
        var nextDemon = PutHand(g.Player1, "GDB_128"); // 6 mana Demon
        Play(g, PutHand(g.Player1, "GDB_122"), demon);
        g.AuraUpdate();
        Check(demon.AttackDamage == 4 && demon.Health == 6 && nextDemon.Cost == 4, "GDB_122 buffs +3/+3 and reduces next Demon by 2");

        // GDB_125 Healthstone (restore all damage hero took this turn)
        g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 7);
        Play(g, PutHand(g.Player1, "GDB_125"));
        Check(g.Player1.Hero.Health == 30, "GDB_125 restores all damage taken this turn");

        // GDB_126 Black Hole (destroy all minions except Demons)
        g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
        var d1 = PutBoard(g.Player1, "CS2_065");
        var y1 = PutBoard(g.Player1, "CS2_182");
        var y2 = PutBoard(g.Player2, "CS2_182");
        Play(g, PutHand(g.Player1, "GDB_126"));
        Check(!d1.IsDead && y1.IsDead && y2.IsDead, "GDB_126 destroys all non-Demon minions");

        // GDB_127 K'ara, the Dark Star (Spellburst: steal 2 Health from random enemy; Shadow spells keep it!)
        g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
        var kara = PutBoard(g.Player1, "GDB_127"); // 3/3
        Play(g, PutHand(g.Player1, "GDB_123")); // Abduction Ray (Shadow spell!)
        Check(kara[GameTag.SPELLBURST] == 1 && kara.Health == 5 && g.Player2.Hero.BaseHealth == 28,
            "GDB_127 steals 2 Health on Shadow spell and keeps Spellburst");
        Play(g, PutHand(g.Player1, "GAME_005")); // Non-Shadow -> steals 2 more and spends Spellburst
        Check(kara[GameTag.SPELLBURST] == 0 && kara.Health == 7 && g.Player2.Hero.BaseHealth == 26,
            "GDB_127 steals 2 more on non-Shadow spell and spends Spellburst");

        Mark("GDB_121", "GDB_122", "GDB_123", "GDB_125", "GDB_126", "GDB_127", "GDB_128");
    }

    private static void TestWarriorCards()
    {
        // GDB_226 Hostile Invader (BC, SB, DR: 2 dmg to all other minions)
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        var enemy = PutBoard(g.Player2, "CS2_182"); // 4/5
        Play(g, PutHand(g.Player1, "GDB_226")); // BC -> 4/3
        Check(enemy.Health == 3, "GDB_226 Battlecry deals 2 to other minions");
        Play(g, PutHand(g.Player1, "GAME_005")); // SB -> 4/1
        Check(enemy.Health == 1, "GDB_226 Spellburst deals 2 to other minions");
        g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_226").Destroy(); g.DeathProcessingAndAuraUpdate(); // DR -> dead
        Check(enemy.IsDead, "GDB_226 Deathrattle deals 2 to other minions");

        // GDB_227 Jettison (Discover spell; spend 2 Armor to Discover another)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        g.Player1.Hero.Armor = 4;
        Play(g, PutHand(g.Player1, "GDB_227"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.Choice != null && g.Player1.Hero.Armor == 2, "GDB_227 spends 2 Armor for second Discover");
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 2, "GDB_227 gives 2 spells");

        // GDB_228 Captain's Log (Draw 2; costs 1 less per Draenei controlled)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        PutBoard(g.Player1, "GDB_720");
        PutBoard(g.Player1, "GDB_861");
        var log = PutHand(g.Player1, "GDB_228");
        Check(log.Cost == 2, "GDB_228 costs 4 - 2 Draenei = 2");
        int handBefore = g.Player1.HandZone.Count;
        Play(g, log);
        Check(g.Player1.HandZone.Count == handBefore - 1 + 2, "GDB_228 draws 2 cards");

        // GDB_229 Expedition Sergeant (Next Draenei attacks random enemy) + GDB_232 Unyielding Vindicator (5/4 Draenei: Next Draenei gives hero its Attack this turn)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        Play(g, PutHand(g.Player1, "GDB_229"));
        Play(g, PutHand(g.Player1, "GDB_232")); // 5/4 Draenei consumes GDB_229 and immediately attacks enemy hero for 5!
        Check(g.Player2.Hero.Health == 25, $"GDB_229 made 5/4 Draenei GDB_232 attack enemy hero (hp={g.Player2.Hero.Health})");
        Play(g, PutHand(g.Player1, "GDB_452")); // 4/8 Draenei consumes GDB_232 -> gives hero +4 Attack (and does NOT re-trigger GDB_229)
        Check(g.Player2.Hero.Health == 25 && g.Player1.Hero.AttackDamage == 4,
            "GDB_232 gives hero next Draenei's Attack and GDB_229 did not double-trigger");

        // GDB_230 Stalwart Avenger (Immune while attacking + swap Atk/HP at end of EACH turn)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        var avenger = PutBoard(g.Player1, "GDB_230"); // 7/2
        var blocker = PutBoard(g.Player2, "CS2_182"); // 4/5
        Generic.AttackBlock(g.Player1, avenger, blocker, true, false);
        Check(blocker.IsDead && avenger.Health == 2, "GDB_230 is Immune while attacking");
        g.Process(EndTurnTask.Any(g.Player1));
        Check(avenger.AttackDamage == 2 && avenger.Health == 7, "GDB_230 swaps 7/2 -> 2/7 at end of turn");
        g.Process(EndTurnTask.Any(g.Player2));
        Check(avenger.AttackDamage == 7 && avenger.Health == 2, "GDB_230 swaps back 2/7 -> 7/2 at end of opponent turn");

        // GDB_231 Crystalline Greatmace (after hero attacks, give Draenei in hand +2 Attack)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var handDraenei = (Minion)PutHand(g.Player1, "GDB_720"); // 2/1
        Play(g, PutHand(g.Player1, "GDB_231"));
        Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
        Check(handDraenei.AttackDamage == 4, "GDB_231 gives Draenei in hand +2 Attack after hero attacks");

        // GDB_233 Dwarf Planet (fill board with random 2-cost minions that attack random enemies)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        Play(g, PutHand(g.Player1, "GDB_233"));
        Check(g.Player1.BoardZone.CountInteractable() == 7 && g.Player2.Hero.Health < 30, "GDB_233 fills board and attacks enemy hero");

        // GDB_234 Spore Empress Moldara (Start of Game: 7 Spores in deck; BC: cast one; future Spores cumulative!)
        var moldaraGame = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = CardClass.WARRIOR,
            Player2HeroClass = CardClass.MAGE,
            FillDecks = false,
            Shuffle = false,
            History = true,
            RandomSeed = 99,
            PoolFormat = GenerationFormat.Wild,
            Player1Deck = new[] { "GDB_234" }.Concat(Enumerable.Repeat("CS2_182", 14)).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
        });
        moldaraGame.StartGame();
        moldaraGame.Process(ChooseTask.Mulligan(moldaraGame.Player1, new List<int>()));
        moldaraGame.Process(ChooseTask.Mulligan(moldaraGame.Player2, new List<int>()));
        Check(moldaraGame.Player1.DeckZone.Count(p => p.Card.Id == "GDB_234t") == 7, "GDB_234 Start of Game shuffles 7 Replicating Spores");
        Play(moldaraGame, PutHand(moldaraGame.Player1, "GDB_234"));
        Check(moldaraGame.Player1.BoardZone.Count == 2, "GDB_234 BC casts 1st Replicating Spore (Moldara + 1 five-drop)");
        string firstSporeMinion = moldaraGame.Player1.BoardZone.Single(m => m.Card.Id != "GDB_234").Card.Id;
        Play(moldaraGame, PutHand(moldaraGame.Player1, "GDB_234t"));
        // A summoned 5-drop may start Dormant (e.g. EDR_979), so check total BoardZone count and stored-minion repetition.
        Check(moldaraGame.Player1.BoardZone.Count == 4 && moldaraGame.Player1.BoardZone.Count(m => m.Card.Id == firstSporeMinion) >= 2,
            "2nd Replicating Spore summons stored + new 5-drop (+2)");

        // GDB_235 Exarch Akama (after this attacks, all other friendly minions can attack again except Akama)
        g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        var ally = PutBoard(g.Player1, "CS2_182");
        var akama = PutBoard(g.Player1, "GDB_235");
        var akama2 = PutBoard(g.Player1, "GDB_235");
        Generic.AttackBlock(g.Player1, akama2, g.Player2.Hero, false, false);
        Generic.AttackBlock(g.Player1, ally, g.Player2.Hero, false, false);
        Check(!ally.CanAttack && !akama2.CanAttack, "Ally & 2nd Akama exhausted after attacking");
        Generic.AttackBlock(g.Player1, akama, g.Player2.Hero, false, false);
        Check(ally.CanAttack && !akama2.CanAttack, "GDB_235 refreshes other allies' attacks but not another Exarch Akama");

        Mark("GDB_226", "GDB_227", "GDB_228", "GDB_229", "GDB_230", "GDB_231", "GDB_232", "GDB_233", "GDB_234", "GDB_235");
    }

    private static void TestNeutralAndNextDraeneiCards()
    {
        // NEXT DRAENEI REENTRANCY TEST: GDB_720 Starlight Wanderer + GDB_861 Stranded Spaceman + GDB_450 Ace Wayfinder
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_720")); // Next Draenei +2/+1
        Play(g, PutHand(g.Player1, "GDB_861")); // Consumes GDB_720 (+2/+1 -> 4/4), then adds GDB_861e (+2 HP & Rush)!
        var spaceman = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_861");
        Check(spaceman.AttackDamage == 4 && spaceman.Health == 4 && !spaceman.IsRush,
            "GDB_861 consumed GDB_720e (+2/+1 -> 4/4) and did NOT self-consume its own GDB_861e");

        Play(g, PutHand(g.Player1, "GDB_450")); // Consumes GDB_861e (+2 HP & Rush -> 4/6 Rush), gains 2 Bonus Effects, adds GDB_450e!
        var wayfinder = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_450");
        Check(wayfinder.Health == 6 && wayfinder.IsRush, "GDB_450 consumed GDB_861e (+2 HP & Rush)");

        // Play another Draenei -> gets Ace Wayfinder's 2 Bonus Effects AND consumes GDB_450e once (not double-triggered!)
        Play(g, PutHand(g.Player1, "GDB_463")); // Troubled Mechanic
        Check(g.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_450e") != true, "GDB_450e consumed cleanly on play");
        Check(g.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_720e" || e.Card.Id == "GDB_861e") != true,
            "No stale Next-Draenei enchantments remain");

        // GDB_461 Astral Vigilant (get copy of last Draenei played)
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_461"));
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Id == "GDB_463", "GDB_461 copies last Draenei played");

        // GDB_131 Velen, Leader of the Exiled (DR: triggers Battlecries & Deathrattles of all other Draenei played)
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_722")); // Crimson Commander (Draenei: BC & DR give hand Draenei +2/+1)
        var handDraenei = (Minion)PutHand(g.Player1, "GDB_720"); // 2/1
        var velen = PutBoard(g.Player1, "GDB_131");
        velen.Destroy(); g.DeathProcessingAndAuraUpdate();
        // Crimson Commander BC (+2/+1) + DR (+2/+1) -> +4/+2 -> 6/3!
        Check(handDraenei.AttackDamage >= 6 && handDraenei.Health >= 3,
            $"GDB_131 Velen triggered Crimson Commander's BC and DR (hand Draenei={handDraenei.AttackDamage}/{handDraenei.Health})");

        // GDB_129 Doommaiden (draw from opponent's deck; if unplayed at end of turn, put back)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p2Deck: new[] { "CS2_029" });
        ClearHand(g.Player1);
        ClearHand(g.Player2);
        Play(g, PutHand(g.Player1, "GDB_129"));
        Check(g.Player1.HandZone.Count == 1 && g.Player2.DeckZone.Count == 0, "GDB_129 drew opponent's card");
        g.Process(EndTurnTask.Any(g.Player1)); // End of P1 turn returns CS2_029 to P2 deck, then P2 turn-start draws it!
        Check(g.Player1.HandZone.Count == 0 && (g.Player2.DeckZone.Any(p => p.Card.Id == "CS2_029") || g.Player2.HandZone.Any(p => p.Card.Id == "CS2_029")),
            "GDB_129 returned unplayed card to opponent's deck at end of turn");

        // GDB_132 Relentless Wrathguard (2 dmg to enemy minion; if dies, Discover a Demon)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var archer = PutBoard(g.Player2, "CS2_189"); // 1/1
        Play(g, PutHand(g.Player1, "GDB_132"), archer);
        Check(archer.IsDead && g.Player1.Choice != null, "GDB_132 killing enemy minion opens Demon Discover");
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.IsRace(Race.DEMON), "GDB_132 added discovered Demon");

        // GDB_142 The Ceaseless Expanse (cost reduction + destroy all other minions)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        var cease = PutHand(g.Player1, "GDB_142");
        Check(cease.Cost < 100, $"GDB_142 cost reduced by draws (cost={cease.Cost})");
        var m1 = PutBoard(g.Player1, "CS2_182");
        var m2 = PutBoard(g.Player2, "CS2_182");
        g.Player1.BaseMana = 100; g.Player1.TemporaryMana = 100;
        CostRules.AddModifier((Playable)cease, EffectOperator.SET, 0);
        Play(g, cease);
        Check(m1.IsDead && m2.IsDead && g.Player1.BoardZone.CountInteractable() == 1, "GDB_142 destroys all other minions");

        // GDB_143 Nexus-Prince Shaffar (Spellburst: give hand minion +3/+3 & Spellburst unless already has it)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var rec = (Minion)PutHand(g.Player1, "CS2_182"); // 4/5
        PutBoard(g.Player1, "GDB_143");
        Play(g, PutHand(g.Player1, "GAME_005"));
        Check(rec.AttackDamage == 7 && rec.Health == 8 && rec[GameTag.SPELLBURST] == 1, "GDB_143 buffed hand minion +3/+3 & Spellburst");
        var rec2 = (Minion)PutHand(g.Player1, "CS2_189"); // 1/1
        Play(g, rec);
        Play(g, PutHand(g.Player1, "GAME_005")); // triggers inherited Spellburst on rec!
        Check(rec2.AttackDamage == 4 && rec2.Health == 4 && rec2[GameTag.SPELLBURST] == 1, "GDB_143e Spellburst chains to next hand minion");

        // GDB_145 Kil'jaeden (replaces deck with 30-Demon portal; +2/+2 each turn end; refills on draw)
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_189" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_145"));
        Check(g.Player1.DeckZone.Count == 30 && g.Player1.DeckZone.All(p => p.Card.IsRace(Race.DEMON) && p.Card.Id != "GDB_145"),
            "GDB_145 replaces deck with 30 Demons");
        Check(g.Process(EndTurnTask.Any(g.Player1)), "GDB_145 P1 end turn"); // growth -> +2/+2
        Check(g.Process(EndTurnTask.Any(g.Player2)), "GDB_145 P2 end turn"); // P1 draws a Demon at start of turn!
        Check(g.Player1.DeckZone.Count == 30, "GDB_145 portal refills back to 30 after draw");
        var portalDemon = g.Player1.HandZone.OfType<Minion>().First();
        Check(portalDemon.AttackDamage == portalDemon.Card.ATK + 2 && portalDemon.Health == portalDemon.Card.Health + 2,
            $"GDB_145 portal buffs drawn Demon by +2/+2 (got {portalDemon.Card.Id} {portalDemon.AttackDamage}/{portalDemon.Health} vs base {portalDemon.Card.ATK}/{portalDemon.Card.Health})");

        // GDB_310 Ethereal Oracle + GDB_311 Deep Space Curator + GDB_322 Lightfused Manasaber + GDB_330 Ur'zul Rager + GDB_463 Troubled Mechanic + GDB_860 Starscale Constellar
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_029", "CS2_029", "GDB_720" });
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var oracle = PutBoard(g.Player1, "GDB_310");
        PutBoard(g.Player1, "GDB_311");
        var saber = PutBoard(g.Player1, "GDB_322");
        var rager = PutBoard(g.Player1, "GDB_330");
        PutBoard(g.Player1, "GDB_463");
        var constellar = PutBoard(g.Player1, "GDB_860"); // 4/7
        var enemyYeti = PutBoard(g.Player2, "CS2_182"); // 4/5
        Play(g, PutHand(g.Player1, "CS2_029"), g.Player2.Hero); // 4-cost Fireball -> triggers all 6 Spellbursts!
        Check(g.Player2.Hero.Health == 23, "GDB_310 Spell Damage +1 boosted Fireball to 7");
        Check(saber.HasDivineShield, "GDB_322 Spellburst gained Divine Shield");
        Check(enemyYeti.IsDead, "GDB_330 Spellburst attacked enemy Yeti for 5");
        Check(constellar.AttackDamage == 8, "GDB_860 Spellburst doubled Attack 4 -> 8");
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "GDB_720"), "GDB_463 Spellburst drew Draenei");
        Check(g.Player1.HandZone.Any(p => p is Minion && p.Card.Cost == 4 && p.Cost == 0), "GDB_311 gave 0-cost 4-drop");

        // GDB_320 Eredar Brute + GDB_321 Mutating Lifeform + GDB_331 Splitting Spacerock + GDB_333 Space Pirate + GDB_341 Red Giant + GDB_343 Perplexing Anomaly
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        PutBoard(g.Player2, "CS2_182");
        PutBoard(g.Player2, "CS2_182");
        var brute = PutHand(g.Player1, "GDB_320");
        Check(brute.Cost == 5, "GDB_320 costs 7 - 2 enemy minions = 5");

        var lifeform = PutBoard(g.Player1, "GDB_321"); // 3/8
        lifeform.TakeDamage(g.Player2.Hero, 1);
        Check(BonusEffects.Pool.Any(k => BonusEffects.Active(lifeform, k)), "GDB_321 gained random Bonus Effect on surviving damage");

        var rock = PutBoard(g.Player1, "GDB_331");
        rock.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_331t1") == 2, "GDB_331 spawns two 4/4 Boulders");
        g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_331t1").Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GDB_331t2") == 2, "GDB_331t1 spawns two 2/2 Stones");

        var pirate = PutBoard(g.Player1, "GDB_333");
        var wpn = PutHand(g.Player1, "GDB_231"); // 2 mana weapon
        pirate.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(wpn.Cost == 1, "GDB_333 DR reduces next weapon by 1");

        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var c1 = PutHand(g.Player1, "GAME_005");
        var giant = PutHand(g.Player1, "GDB_341"); // 8 mana
        var c2 = PutHand(g.Player1, "GAME_005");
        Play(g, c1);
        Play(g, c2);
        g.AuraUpdate();
        Check(giant.Cost == 6, "GDB_341 reduced by 2 for 2 adjacent plays");

        var anom = PutBoard(g.Player1, "GDB_343");
        Check(anom.IsRush && anom[GameTag.TAUNT] == 1 && anom.HasStealth, "GDB_343 Rush/Taunt/Stealth");

        // GDB_723 Hologram Operator + GDB_862 Galactic Crusader + GDB_863 Lunar Trailblazer + GDB_874 Astrobiologist + GDB_877 Escape Pod + GDB_878 Braingill
        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        Play(g, PutHand(g.Player1, "GDB_723"));
        Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone.All(p => p.Card.IsRace(Race.DRAENEI) && TemporaryRules.IsTemporary(p)),
            "GDB_723 adds 3 Temporary Draenei");

        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var crusader = PutBoard(g.Player1, "GDB_862");
        crusader.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(p => p.Card[GameTag.SPELL_SCHOOL] == 5 && p.Cost == Math.Max(0, p.Card.Cost - 3)),
            "GDB_862 DR gives 2 Holy spells costing 3 less");

        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var spell = PutHand(g.Player1, "GDB_301"); // 8 mana
        Play(g, PutHand(g.Player1, "GDB_863")); // 5 mana -> sets spell to 5!
        Check(spell.Cost == 5, "GDB_863 sets random hand spell to its Cost (5)");

        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        Play(g, PutHand(g.Player1, "GDB_874")); // Astrobiologist -> Discover spell at start of next turn
        g.Process(EndTurnTask.Any(g.Player1));
        g.Process(EndTurnTask.Any(g.Player2));
        Check(g.Player1.Choice != null, "GDB_874 opens spell Discover at start of next turn");
        PickFirstChoice(g, g.Player1);

        // GDB_874 with another start-of-turn choice, in both play orders: the other one first, then the Discover before the draw.
        foreach (var order in new[] { new[] { "SCH_259", "GDB_874" }, new[] { "GDB_874", "SCH_259" }, new[] { "WW_824t", "GDB_874" } })
        {
            string label = string.Join(" then ", order);
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            ClearHand(g.Player1);
            foreach (var id in order)
                if (id == "WW_824t") PutBoard(g.Player1, id); else Play(g, PutHand(g.Player1, id));
            var other = order.First(id => id != "GDB_874");
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Player1.Choice != null && g.IdEntityDic[g.Player1.Choice.SourceId].Card.Id == other && g.Player1.Choice.NextChoice == null
                && g.Step == Step.MAIN_START_TRIGGERS,
                $"{label}: {other} asks first, alone, before the draw");
            foreach (var fork in new[] { g, g.CloneExact(history: true), Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools) })
            {
                PickFirstChoice(fork, fork.Player1);
                Check(fork.Step == Step.MAIN_START_TRIGGERS
                    && fork.Player1.Choice != null && fork.IdEntityDic[fork.Player1.Choice.SourceId].Card.Id == "GDB_874"
                    && fork.Player1.Choice.HistoryDiscoverId > 0
                    && fork.Player1.Choice.Choices.All(id => fork.IdEntityDic[id].Card.Type == CardType.SPELL
                        && fork.IdEntityDic[id][Generic.PrivateDecisionOfferTag] == fork.Player1.PlayerId),
                    $"{label}: then GDB_874 suspends in MAIN_START_TRIGGERS with a marked spell Discover");
                int held = fork.Player1.HandZone.Count;
                int deckBefore = fork.Player1.DeckZone.Count;
                PickFirstChoice(fork, fork.Player1);
                Check(fork.Player1.Choice == null && fork.Player1.HandZone.Count == held + 2
                    && fork.Player1.DeckZone.Count == deckBefore - 1 && fork.Step == Step.MAIN_ACTION,
                    $"{label}: the spell is taken, then the natural draw lands and the turn goes on");
            }
        }

        // GDB_874 at 9 cards in hand: Discovered spell enters as 10th card, natural turn draw burns after Discover.
        {
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_182" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_874"));
            for (int i = 0; i < 9; i++) PutHand(g.Player1, "CS2_182");
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.HandZone.Count == 9 && g.Player1.Choice != null,
                "GDB_874 9-card hand: Discover opens before turn draw");
            var pickedCard = g.IdEntityDic[g.Player1.Choice.Choices[0]].Card;
            PickFirstChoice(g, g.Player1);
            Check(g.Step == Step.MAIN_ACTION && g.Player1.HandZone.Count == 10
                && g.Player1.HandZone.Any(c => c.Card.Id == pickedCard.Id),
                "GDB_874 9-card hand: Discovered spell entered hand as 10th card and natural draw burned");
        }

        // GDB_874 stolen by opponent (Mind Control) before turn start: original owner still Discovers without NRE.
        {
            g = NewGame(CardClass.MAGE, CardClass.PRIEST);
            ClearHand(g.Player1);
            var astro = (Minion)PutHand(g.Player1, "GDB_874");
            Play(g, astro);
            g.Process(EndTurnTask.Any(g.Player1));
            Play(g, PutHand(g.Player2, "CS1_113"), astro); // Mind Control
            Check(astro.Controller == g.Player2, "GDB_874 stolen by opponent");
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null
                && g.Player1.Choice.SourceId == astro.Id && g.Player1.Choice.HistoryDiscoverId > 0
                && g.Player1.Choice.Choices.All(id => g.IdEntityDic[id][Generic.PrivateDecisionOfferTag] == g.Player1.PlayerId),
                "GDB_874 stolen: original owner opens marked Discover cleanly without NRE");
            foreach (var fork in new[] { g, Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools) })
            {
                int held = fork.Player1.HandZone.Count;
                PickFirstChoice(fork, fork.Player1);
                Check(fork.Step == Step.MAIN_ACTION && fork.Player1.Choice == null && fork.Player1.HandZone.Count == held + 2,
                    "GDB_874 stolen: Discover + natural draw complete cleanly");
            }
        }

        // 2x GDB_874: both Discovers resolve sequentially, both marked as Discover, both tag offers, then 1 natural draw.
        {
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_874"));
            Play(g, PutHand(g.Player1, "GDB_874"));
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null && g.Player1.Choice.NextChoice == null
                && g.Player1.Choice.HistoryDiscoverId > 0
                && g.Player1.Choice.Choices.All(id => g.IdEntityDic[id][Generic.PrivateDecisionOfferTag] == g.Player1.PlayerId),
                "2x GDB_874: first Discover opens alone in MAIN_START_TRIGGERS");
            long firstDiscoverId = g.Player1.Choice.HistoryDiscoverId;
            PickFirstChoice(g, g.Player1);
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null && g.Player1.Choice.NextChoice == null
                && g.Player1.Choice.HistoryDiscoverId > 0 && g.Player1.Choice.HistoryDiscoverId != firstDiscoverId
                && g.Player1.Choice.Choices.All(id => g.IdEntityDic[id][Generic.PrivateDecisionOfferTag] == g.Player1.PlayerId),
                "2x GDB_874: second Discover opens right after first with its own HistoryDiscoverId and offer tags");
            Check(g.Player1.HandZone.Count == 1, "2x GDB_874: only first Discovered spell is in hand before second finishes");
            PickFirstChoice(g, g.Player1);
            Check(g.Step == Step.MAIN_ACTION && g.Player1.Choice == null && g.Player1.HandZone.Count == 3,
                "2x GDB_874: both Discovered spells + 1 natural draw entered hand");
        }

        // GDB_874 + suspendable draw-replacement (Commander Geddon CATA_591e and Discs of Norgannon BE_250e): no crash.
        foreach (var replacementCard in new[] { "CATA_591", "BE_250" })
        {
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_172", "EX1_012", "CS2_029" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, replacementCard));
            Play(g, PutHand(g.Player1, "GDB_874"));
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null
                && g.IdEntityDic[g.Player1.Choice.SourceId].Card.Id == "GDB_874",
                $"GDB_874 + {replacementCard}: Astrobiologist Discover opens first in MAIN_START_TRIGGERS");
            PickFirstChoice(g, g.Player1);
            Check(g.Player1.Choice != null && g.IdEntityDic[g.Player1.Choice.SourceId].Card.Id == replacementCard + "e",
                $"GDB_874 + {replacementCard}: draw-replacement choice opens cleanly after Astrobiologist");
            PickFirstChoice(g, g.Player1);
            Check(g.Player1.Choice == null && g.Step == Step.MAIN_ACTION && g.Player1.HandZone.Count == 2,
                $"GDB_874 + {replacementCard}: both choices complete cleanly into MAIN_ACTION");
        }

        // GDB_874 + legacy TURN_START choice (Duels Infinite Arcane PVPDR_SCH_Maget5): defers without throwing, then opens GDB_874.
        {
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_172", "EX1_012", "CS2_029" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "PVPDR_SCH_Maget5")); // Infinite Arcane
            Play(g, PutHand(g.Player1, "GDB_874"));
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null
                && g.IdEntityDic[g.Player1.Choice.SourceId].Card.Id == "PVPDR_SCH_Maget5e"
                && g.Player1.AppliedEnchantments.Any(e => e.Card.Id == "GDB_874e"),
                "GDB_874 + Infinite Arcane: legacy choice opens first while GDB_874e stays armed");
            PickFirstChoice(g, g.Player1);
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null
                && g.IdEntityDic[g.Player1.Choice.SourceId].Card.Id == "GDB_874",
                "GDB_874 + Infinite Arcane: GDB_874 opens right after legacy choice resolves");
            PickFirstChoice(g, g.Player1);
            Check(g.Player1.Choice == null && g.Step == Step.MAIN_ACTION && g.Player1.HandZone.Count == 2,
                "GDB_874 + Infinite Arcane: both choices complete cleanly into MAIN_ACTION");
        }

        // GDB_874 at 9 cards with TLC_460 (7/8) and Rangari Scout (GDB_841): Discovered spell enters slot 10 before listeners/quest reward.
        {
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_182" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "TLC_460"));
            var quest = g.Player1.SecretZone.ModernQuests.Single(q => q.Card.Id == "TLC_460");
            for (int i = 0; i < 7; i++) QuestRules.Advance(quest);
            PutBoard(g.Player1, "GDB_841"); // Rangari Scout
            Play(g, PutHand(g.Player1, "GDB_874"));
            for (int i = 0; i < 9; i++) PutHand(g.Player1, "CS2_182");
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(g.Step == Step.MAIN_START_TRIGGERS && g.Player1.Choice != null && g.Player1.HandZone.Count == 9,
                "GDB_874 9-card + TLC_460/Rangari: Discover opens at 9 cards");
            int pickedId = g.Player1.Choice.Choices[0];
            PickFirstChoice(g, g.Player1);
            Check(g.Step == Step.MAIN_ACTION && g.Player1.HandZone.Count == 10
                && g.Player1.HandZone.Any(c => c.Id == pickedId),
                "GDB_874 9-card + TLC_460/Rangari: Discovered spell took slot 10 instead of being burned by quest reward or Rangari copy");
        }

        // GDB_874 at 10 cards (full hand) with History=true: publishes selected-only REVEALED=1 ShowEntity before burn for both seats.
        foreach (bool p2Seat in new[] { false, true })
        {
            g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182" }, p2Deck: new[] { "CS2_182", "CS2_182" });
            ClearHand(g.Player1); ClearHand(g.Player2);
            if (p2Seat) g.Process(EndTurnTask.Any(g.Player1));
            var seat = p2Seat ? g.Player2 : g.Player1;
            var otherSeat = p2Seat ? g.Player1 : g.Player2;
            Play(g, PutHand(seat, "GDB_874"));
            for (int i = 0; i < 10; i++) PutHand(seat, "CS2_182");
            g.Process(EndTurnTask.Any(seat));
            g.Process(EndTurnTask.Any(otherSeat));
            Check(g.Step == Step.MAIN_START_TRIGGERS && seat.Choice != null && seat.HandZone.Count == 10,
                $"GDB_874 full-hand seat {(p2Seat ? 2 : 1)}: Discover opens at 10 cards");
            int pickedId = seat.Choice.Choices[0];
            var unchosenIds = seat.Choice.Choices.Skip(1).ToArray();
            int cursor = g.PowerHistory.Full.Count;
            PickFirstChoice(g, seat);
            var shown = g.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryShowEntity>().ToArray();
            Check(shown.Any(s => s.Entity.Id == pickedId && s.Entity.Tags.TryGetValue(GameTag.REVEALED, out int rev) && rev == 1),
                $"GDB_874 full-hand seat {(p2Seat ? 2 : 1)}: selected burned spell emitted REVEALED=1 ShowEntity");
            Check(!shown.Any(s => unchosenIds.Contains(s.Entity.Id)),
                $"GDB_874 full-hand seat {(p2Seat ? 2 : 1)}: unchosen offers were not revealed");
            Check(g.IdEntityDic[pickedId].Zone == seat.GraveyardZone && g.Step == Step.MAIN_ACTION,
                $"GDB_874 full-hand seat {(p2Seat ? 2 : 1)}: burned spell is in graveyard and turn enters MAIN_ACTION");
        }

        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        var leftM = PutBoard(g.Player1, "CS2_182");
        var pod = PutBoard(g.Player1, "GDB_877");
        var rightM = PutBoard(g.Player1, "CS2_182");
        pod.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(leftM.AttackDamage == 5 && leftM.IsRush && rightM.AttackDamage == 5 && rightM.IsRush,
            "GDB_877 DR gives adjacent minions +1/+1 & Rush");

        g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        g.Player1.HandZone.ToArray();
        ClearHand(g.Player1);
        var murloc = PutBoard(g.Player1, "CS2_168"); // Murloc Raider
        Play(g, PutHand(g.Player1, "GDB_878"));
        Check(murloc.HasDeathrattle, "GDB_878 gives other Murlocs Deathrattle: Draw a card");
        murloc.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.HandZone.Count == 1, "GDB_878 granted Deathrattle drew a card");

        Mark("GDB_129", "GDB_131", "GDB_132", "GDB_142", "GDB_143", "GDB_145", "GDB_310", "GDB_311",
            "GDB_320", "GDB_321", "GDB_322", "GDB_330", "GDB_331", "GDB_333", "GDB_341", "GDB_343",
            "GDB_450", "GDB_461", "GDB_463", "GDB_720", "GDB_722", "GDB_723", "GDB_860", "GDB_861",
            "GDB_862", "GDB_863", "GDB_874", "GDB_877", "GDB_878");
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_029" });
        Play(g, PutHand(g.Player1, "GDB_434")); // Asteroid bonus +1
        Play(g, PutHand(g.Player1, "GDB_447")); // Farseer Nobundo (Draenei)
        g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_447").Destroy();
        g.DeathProcessingAndAuraUpdate();
        Play(g, PutHand(g.Player1, "CS2_029"), g.Player2.Hero); // Lens absorbs Fireball!
        Play(g, PutHand(g.Player1, "GDB_720")); // Next Draenei +2/+1 (left pending across snapshot!)
        var uluu = PutHand(g.Player1, "GDB_854");
        g.Process(EndTurnTask.Any(g.Player1));
        g.Process(EndTurnTask.Any(g.Player2)); // Uluu rolls 2 Choose One choices!

        // 1. CloneExact verification
        var cloned = g.CloneExact();
        Check(cloned.Player1[(GameTag)35116] == 1, "CloneExact preserves Asteroid bonus");
        var clonedUluu = cloned.Player1.HandZone.First(p => p.Card.Id == "GDB_854");
        Check(clonedUluu.ChooseOne && clonedUluu.ChooseOnePlayables?.Length == 2, "CloneExact preserves Uluu Choose One");
        var clonedLens = cloned.Player1.BoardZone.GetLocations().First(l => l.Card.Id == "GDB_136t");
        Check(LocationRules.Activate(cloned.Player1, clonedLens), "CloneExact preserves Galaxy's Lens absorbed spell");
        Check(cloned.Player2.Hero.Health == g.Player2.Hero.Health - 6, "Cloned Lens casts absorbed Fireball");

        // 2. GameSnapshot round-trip verification
        byte[] bytes = g.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        Check(restored.Player1[(GameTag)35116] == 1, "Snapshot preserves Asteroid bonus");
        var restoredUluu = restored.Player1.HandZone.First(p => p.Card.Id == "GDB_854");
        Check(restoredUluu.ChooseOne && restoredUluu.ChooseOnePlayables?.Length == 2, "Snapshot preserves Uluu Choose One");
        var restoredLens = restored.Player1.BoardZone.GetLocations().First(l => l.Card.Id == "GDB_136t");
        Check(LocationRules.Activate(restored.Player1, restoredLens), "Snapshot preserves Galaxy's Lens absorbed spell");
        Check(restored.Player2.Hero.Health == g.Player2.Hero.Health - 6, "Restored Lens casts absorbed Fireball");

        // Verify Next Draenei survived snapshot
        Play(restored, PutHand(restored.Player1, "GDB_463")); // 2/1 Draenei -> 4/2!
        var boosted = restored.Player1.BoardZone.Interactable.First(m => m.Card.Id == "GDB_463");
        Check(boosted.AttackDamage == 4 && boosted.Health == 2, "Snapshot preserves Next Draenei buff");
    }

    private static void TestAstraReviewRegressions()
    {
        // 1. Uluu (GDB_854) rolls Choose One choices from Cards.RandomPool (respecting match format & generation bans)
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.DRUID,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                Shuffle = false,
                History = true,
                RandomSeed = 1935,
                PoolFormat = GenerationFormat.Standard,
                Player1Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
                Player2Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
            });
            g.StartGame();
            g.Player1.Choice = null;
            g.Player2.Choice = null;
            g.State = State.RUNNING;
            g.Step = Step.MAIN_ACTION;
            g.CurrentPlayer = g.Player1;
            ClearHand(g.Player1);
            var uluu = PutHand(g.Player1, "GDB_854");
            var allowedOptionIds = Cards.RandomPool(g, source: uluu, controller: g.Player1).All
                .Where(x => x.Implemented && x.Collectible && x.ChooseOne && x.Id != uluu.Card.Id)
                .SelectMany(x => SabberStoneCore.Loader.ChooseOneOptions.Resolve(x) ?? Array.Empty<Card>())
                .Where(o => o != null && o.Implemented)
                .Select(o => o.Id)
                .ToHashSet(StringComparer.Ordinal);
            g.Process(EndTurnTask.Any(g.Player1));
            g.Process(EndTurnTask.Any(g.Player2));
            Check(uluu.ChooseOne && uluu.ChooseOnePlayables?.Length == 2, "R1: Uluu rolled 2 Standard Choose One options");
            Check(uluu.ChooseOnePlayables.All(p => allowedOptionIds.Contains(p.Card.Id)),
                "R1: Uluu choices stay inside match RandomPool (no Wild-only leaks in Standard)");
        }

        // 2. Velen (GDB_131) replays DecisionBattlecryTask Draenei (GDB_443 Cosmonaut & GDB_136 Exarch Hataaru)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_029", "CS2_029" }); // 2 Fireballs (4 mana)
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_443")); // Cosmonaut -> Discover spell from deck, -5 cost
            PickFirstChoice(g, g.Player1);
            Play(g, PutHand(g.Player1, "GDB_136")); // Exarch Hataaru -> Discover spell, -1 cost
            PickFirstChoice(g, g.Player1);
            ClearHand(g.Player1);
            Check(g.Player1.DeckZone.Count == 1, "R2: 1 Fireball remains in deck for Velen Cosmonaut replay");
            var velen = PutBoard(g.Player1, "GDB_131");
            velen.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count == 0, "R2: Velen replayed Cosmonaut DecisionBattlecryTask and drew deck spell");
            Check(g.Player1.HandZone.Count == 2, $"R2: Velen replayed both Cosmonaut & Hataaru (hand={g.Player1.HandZone.Count})");
            Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_029" && p.Cost == 0), "R2: Cosmonaut replay discounted drawn Fireball to 0");
            Check(g.Player1.HandZone.Any(p => p is Spell && p.Cost == Math.Max(0, p.Card.Cost - 1)), "R2: Hataaru replay added discounted discovered spell");
        }

        // 3 & 5. Kil'jaeden (GDB_145): refills empty deck before Fatigue (Azari) AND only buffs portal-generated Demons
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_189" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_145"));
            g.Process(EndTurnTask.Any(g.Player1)); // growth -> +2/+2
            g.Process(EndTurnTask.Any(g.Player2)); // draws 1 portal Demon (+2/+2)
            ClearHand(g.Player1);
            // Simulate Azari destroying the entire deck
            foreach (var p in g.Player1.DeckZone.ToArray())
                DrawReplacementRules.DestroyOffboardCard(p);
            Check(g.Player1.DeckZone.IsEmpty, "R3: deck wiped empty");
            var drawnFromRefill = Generic.Draw(g.Player1) as Minion;
            Check(g.Player1.Hero.Fatigue == 0, "R3: Kil'jaeden refilled empty deck before Fatigue");
            Check(g.Player1.DeckZone.Count == 30, "R3: Kil'jaeden portal restored 30 Demons after draw");
            Check(drawnFromRefill != null && drawnFromRefill.IsRace(Race.DEMON)
                && drawnFromRefill.AttackDamage == drawnFromRefill.Card.ATK + 2
                && drawnFromRefill.Health == drawnFromRefill.Card.Health + 2,
                "R3: Refilled portal Demon received +2/+2 growth");

            // #5: Shuffling an unrelated non-Demon (or non-portal minion) on top of deck must NOT receive Kil'jaeden growth
            var yeti = (Minion)Entity.FromCard(g.Player1, Cards.FromId("CS2_182"));
            g.Player1.DeckZone.Add(yeti, 0);
            var drawnYeti = Generic.Draw(g.Player1, yeti) as Minion;
            Check(drawnYeti != null && drawnYeti.AttackDamage == 4 && drawnYeti.Health == 5,
                $"R5: Non-portal Yeti stays 4/5 (got {drawnYeti?.AttackDamage}/{drawnYeti?.Health})");
        }

        // 4. Ceaseless Expanse (GDB_142) counts off-board deck destructions from Blazing Accretion (GDB_302) & The 8 Hands From Beyond (GDB_477)
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.WARRIOR,
                p1Deck: Enumerable.Repeat("CS2_182", 14).ToArray(),
                p2Deck: Enumerable.Repeat("CS2_182", 10).ToArray());
            ClearHand(g.Player1);
            var ceaseless = PutHand(g.Player1, "GDB_142");
            int costBefore = ceaseless.Cost;
            Play(g, PutHand(g.Player1, "GDB_302")); // destroys top 3 Yetis (+1 play, +3 off-board destroys = 4 discount)
            g.AuraUpdate();
            int offboardAfter302 = g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy);
            Check(offboardAfter302 == 3, $"R4: GDB_302 recorded 3 OffboardDestroy facts (got {offboardAfter302})");
            Check(ceaseless.Cost == costBefore - 4, $"R4: Ceaseless discounted by 1 play + 3 deck destroys (expected {costBefore - 4}, got {ceaseless.Cost})");

            int costBefore477 = ceaseless.Cost;
            Play(g, PutHand(g.Player1, "GDB_477")); // P1 has 11 -> destroys 3; P2 has 10 -> destroys 2; +1 play = 6 discount
            g.AuraUpdate();
            int offboardAfter477 = g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy);
            Check(offboardAfter477 == 8, $"R4: GDB_477 recorded 5 more OffboardDestroy facts (total {offboardAfter477})");
            Check(ceaseless.Cost == costBefore477 - 6, $"R4: Ceaseless discounted by 1 play + 5 deck destroys (expected {costBefore477 - 6}, got {ceaseless.Cost})");
        }

        // 6. Shaffar (GDB_143e) granted Spellburst fires independently even when holder's native Spellburst spends GameTag.SPELLBURST
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            ClearHand(g.Player1);
            var saber = (Minion)PutHand(g.Player1, "GDB_322"); // 3/2 native Spellburst: Gain Divine Shield
            PutBoard(g.Player1, "GDB_143");
            Play(g, PutHand(g.Player1, "GAME_005")); // Shaffar buffs saber in hand with GDB_143e
            Check(saber.AttackDamage == saber.Card.ATK + 3 && saber.Health == saber.Card.Health + 3,
                $"R6: Shaffar buffed Lightfused Manasaber in hand (got {saber.AttackDamage}/{saber.Health})");
            var nextTarget = (Minion)PutHand(g.Player1, "CS2_182"); // 4/5
            Play(g, saber);
            Play(g, PutHand(g.Player1, "GAME_005")); // triggers BOTH native Spellburst & Shaffar granted Spellburst!
            Check(saber.HasDivineShield, "R6: Native Spellburst still fired on Lightfused Manasaber");
            Check(nextTarget.AttackDamage == 7 && nextTarget.Health == 8,
                $"R6: Shaffar granted Spellburst propagated despite native Spellburst (got {nextTarget.AttackDamage}/{nextTarget.Health})");
            var extraTarget = (Minion)PutHand(g.Player1, "CS2_189"); // 1/1
            Play(g, PutHand(g.Player1, "GAME_005")); // second spell must NOT re-trigger GDB_143e!
            Check(extraTarget.AttackDamage == 1 && extraTarget.Health == 1, "R6: Spent Shaffar Spellburst does not fire twice");
        }

        // 7. Eldritch Being (GDB_116) hand shuffle preserves Red Giant (GDB_341) discounts & same-turn adjacency (GDB_439)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.WARRIOR);
            ClearHand(g.Player1);
            var giant = PutHand(g.Player1, "GDB_341"); // 8 mana
            var coin = PutHand(g.Player1, "GAME_005");
            var halo = PutHand(g.Player1, "GDB_439"); // 2 mana, 0 if adjacent played this turn
            var being = PutHand(g.Player1, "GDB_116"); // rightmost edge (Outcast!)
            Play(g, coin); // adjacent to both giant and halo!
            g.AuraUpdate();
            Check(giant.Cost == 7 && halo.Cost == 0, "R7: Pre-shuffle adjacent play discounted Red Giant & Orbital Halo");
            Play(g, being); // Outcast shuffles hand in place!
            g.AuraUpdate();
            Check(giant.Cost == 7, $"R7: Eldritch Being shuffle preserved Red Giant discount (got {giant.Cost})");
            Check(halo.Cost == 0, $"R7: Eldritch Being shuffle preserved Orbital Halo same-turn adjacency (got {halo.Cost})");
        }

        // 8. Libram discount tag 34801 is filtered as an internal tag
        Check(Generic.IsDecisionInternalTag((GameTag)34801), "R8: Tag 34801 (LibramDiscount) is registered as internal tag");

        // 9. Wildcard Race.ALL matching (GDB_321 Mutating Lifeform matches Draenei for GDB_461/GDB_131 and Demon for GDB_128)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR);
            ClearHand(g.Player1);
            var amalgam = PutHand(g.Player1, "GDB_321"); // Race.ALL, did not start in deck
            Play(g, amalgam);
            var vigilant = PutHand(g.Player1, "GDB_461");
            Check(PoweredUp.IsMet(vigilant), "R9: Astral Vigilant PoweredUp recognizes Race.ALL Amalgam as Draenei");
            Play(g, vigilant);
            Check(g.Player1.HandZone.Any(p => p.Card.Id == "GDB_321"), "R9: Astral Vigilant copied played Race.ALL Amalgam");
            ClearHand(g.Player1);
            foreach (var m in g.Player1.BoardZone.ToArray()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g, PutHand(g.Player1, "GDB_128")); // Archimonde summons played non-starting-deck Demons
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "GDB_321"), "R9: Archimonde summoned Race.ALL Amalgam as Demon");
        }

        // 10. Lucky Comet (GDB_873) doubles Opu the Unseen (TLC_522) Combo and consumes its charge
        {
            var g = NewGame(CardClass.ROGUE, CardClass.WARRIOR);
            ClearHand(g.Player1);
            var yeti = PutBoard(g.Player2, "CS2_182"); // 4/5
            Play(g, PutHand(g.Player1, "GDB_873"));
            PickFirstChoice(g, g.Player1);
            Check(g.Player1[(GameTag)35115] == 1, "R10: Lucky Comet armed NextComboTwice charge");
            Play(g, PutHand(g.Player1, "TLC_522")); // Combo active (GDB_873 already played) -> 1 Battlecry + 2 Combo = 3 Fan of Knives!
            Check(yeti.Damage == 3, $"R10: Lucky Comet doubled Opu Combo (expected 3 dmg on Yeti, got {yeti.Damage})");
            Check(g.Player1[(GameTag)35115] == 0 && g.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_873e") != true,
                "R10: Opu consumed Lucky Comet charge and removed GDB_873e");
        }

        // 11. Ultraviolet Breaker (GDB_901) still shuffles 3 Asteroids when enemy board is empty
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.WARRIOR, p1Deck: new[] { "CS2_182" });
            ClearHand(g.Player1);
            Check(g.Player2.BoardZone.Count == 0, "R11: Enemy board is empty");
            Play(g, PutHand(g.Player1, "GDB_901"));
            Check(g.Player1.DeckZone.Count(p => p.Card.Id == "GDB_430") == 3,
                "R11: Ultraviolet Breaker shuffled 3 Asteroids with no enemy minion");
        }

        // 12. Anchorite (GDB_441) Overheal still fires on full-health minion when a HealIntentEvent subscriber is active
        {
            var g = NewGame(CardClass.PRIEST, CardClass.WARRIOR);
            TriggerManager.TriggerHandler noopListener = _ => { };
            g.TriggerManager.Events.Subscribe<SabberStoneCore.Model.Events.HealIntentEvent>(noopListener);
            try
            {
                PutBoard(g.Player1, "GDB_441");
                var yeti = PutBoard(g.Player1, "CS2_182"); // 4/5 full health
                yeti.TakeHeal(g.Player1.Hero, 3);
                Check(yeti.Health == 8, $"R12: Anchorite Overheal granted +3 Health despite active HealIntentEvent listener (got {yeti.Health})");
            }
            finally
            {
                g.TriggerManager.Events.Unsubscribe<SabberStoneCore.Model.Events.HealIntentEvent>(noopListener);
            }
        }
    }

    private static void TestAstraPass2Regressions()
    {
        // P2-1: Hataaru (GDB_136) repeat Discover uses registered definition continuation (snapshot round-trip + Velen replay)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 2026);
            ClearHand(g.Player1);
            var hataaru = PutHand(g.Player1, "GDB_136");
            Play(g, hataaru);
            PickFirstChoice(g, g.Player1);
            var firstSpell = g.Player1.HandZone.OfType<Spell>().First();
            IPlayable spellTarget = firstSpell.Card.PlayRequirements != null && firstSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
                ? (IPlayable)PutBoard(g.Player2, "CS2_182")
                : firstSpell.Card.PlayRequirements != null && (firstSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY) || firstSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE))
                    ? (IPlayable)g.Player2.Hero
                    : null;
            Play(g, firstSpell, spellTarget);
            while (g.Player1.Choice != null && g.Player1.Choice.SourceId != hataaru.Id)
                PickFirstChoice(g, g.Player1);
            Check(g.Player1.Choice != null && g.Player1.Choice.SourceId == hataaru.Id && g.Player1.Choice.Choices.Count > 0,
                "P2-1: Hataaru repeat Discover opened");
            byte[] snap = g.SaveSnapshot();
            var restored = Game.LoadSnapshot(snap);
            Check(restored.Player1.Choice != null && restored.Player1.Choice.SourceId == hataaru.Id && restored.Player1.Choice.Choices.Count > 0,
                "P2-1: Restored snapshot kept Hataaru repeat Discover open");
            PickFirstChoice(restored, restored.Player1);
            Check(restored.Player1.HandZone.OfType<Spell>().Any(p => p.Cost == Math.Max(0, PlainHandCost(restored, restored.Player1, p) - 1)),
                "P2-1: Restored repeat Discover delivered discounted spell");
            Check(restored.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_136e") == true,
                "P2-1: Restored repeat Discover re-armed GDB_136e");

            // Also verify Velen replay of Hataaru -> play spell -> snapshot during repeat Discover -> restore & pick
            g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 2026);
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_136"));
            PickFirstChoice(g, g.Player1);
            ClearHand(g.Player1);
            var velen = PutBoard(g.Player1, "GDB_131");
            velen.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var velenSpell = g.Player1.HandZone.OfType<Spell>().First();
            IPlayable vTarget = velenSpell.Card.PlayRequirements != null && velenSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
                ? (IPlayable)PutBoard(g.Player2, "CS2_182")
                : velenSpell.Card.PlayRequirements != null && (velenSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY) || velenSpell.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE))
                    ? (IPlayable)g.Player2.Hero
                    : null;
            Play(g, velenSpell, vTarget);
            while (g.Player1.Choice != null && g.Player1.Choice.SourceId != velen.Id)
                PickFirstChoice(g, g.Player1);
            Check(g.Player1.Choice != null && g.Player1.Choice.SourceId == velen.Id,
                "P2-1: Velen-replayed Hataaru repeat Discover opened");
            var restoredVelen = Game.LoadSnapshot(g.SaveSnapshot());
            PickFirstChoice(restoredVelen, restoredVelen.Player1);
            Check(restoredVelen.Player1.HandZone.OfType<Spell>().Any(p => p.Cost == Math.Max(0, p.Card.Cost - 1)),
                "P2-1: Velen-replayed Hataaru repeat Discover survived snapshot & delivered discounted spell");
            Check(restoredVelen.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_136e") == true,
                "P2-1: Velen-replayed Hataaru repeat Discover re-armed GDB_136e");
        }

        // P2-2: Existing off-board destruction paths (Warmaster Blackhorn / MoveToGraveYard destroy) record OffboardDestroy and discount Ceaseless Expanse
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE,
                p1Deck: new[] { "CS2_172", "CS2_172", "CS2_182" }, // two 2-cost Bloodfen Raptors + one 4-cost Yeti
                p2Deck: new[] { "CS2_172", "CS2_182" });
            ClearHand(g.Player1);
            var ceaseless = PutHand(g.Player1, "GDB_142");
            int costBefore = ceaseless.Cost;
            Play(g, PutHand(g.Player1, Cards.FromAssetId(122635).Id)); // Warmaster Blackhorn destroys all <=2-cost deck cards (3 cards)
            g.AuraUpdate();
            int offboard = g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy);
            Check(offboard == 3, $"P2-2: Warmaster Blackhorn recorded 3 OffboardDestroy facts (got {offboard})");
            Check(ceaseless.Cost == costBefore - 4, $"P2-2: Ceaseless discounted by 1 play + 3 deck destroys (expected {costBefore - 4}, got {ceaseless.Cost})");

            // Also verify MoveToGraveYard(destroy: true) on deck (e.g. Gnomeferatu / Azari path)
            int costBeforeMtg = ceaseless.Cost;
            var mtg = new SabberStoneCore.Tasks.SimpleTasks.MoveToGraveYard(SabberStoneCore.Tasks.SimpleTasks.EntityType.OP_DECK, destroy: true);
            mtg.Process(g, g.Player1, g.Player1.Hero, null);
            g.AuraUpdate();
            Check(g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy) == 4,
                "P2-2: MoveToGraveYard(destroy: true) recorded OffboardDestroy");
            Check(ceaseless.Cost == costBeforeMtg - 1, "P2-2: Ceaseless discounted by MoveToGraveYard off-board deck destroy");
        }

        // P2-3: HandZone.Reorder runs RefreshHandAuras and DrainCardState so adjacent Shatter halves combine after Eldritch Being reorder
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            ClearHand(g.Player1);
            var leftHalf = PutHand(g.Player1, "CATA_489t");
            var filler = PutHand(g.Player1, "CS2_182");
            var rightHalf = PutHand(g.Player1, "CATA_489t2");
            Check(g.Player1.HandZone.Count == 3 && !g.Player1.HandZone.Any(p => p.Card.Id == "CATA_489"),
                "P2-3: Non-adjacent Shatter halves stay uncombined");
            g.Player1.HandZone.Reorder(new[] { leftHalf, rightHalf, filler });
            Check(g.Player1.HandZone.Any(p => p.Card.Id == "CATA_489"),
                "P2-3: HandZone.Reorder stabilized hand and combined adjacent Shatter halves");
        }

        // P2-4: Doommaiden (GDB_129) does NOT return a stolen minion that was played and bounced back to hand the same turn
        {
            var g = NewGame(CardClass.ROGUE, CardClass.WARRIOR, p2Deck: new[] { "CS2_182" });
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_129"));
            var stolen = g.Player1.HandZone.OfType<Minion>().First(m => m.Card.Id == "CS2_182");
            Play(g, stolen);
            Check(g.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_129e") != true,
                "P2-4: Playing stolen card consumed GDB_129e marker");
            Play(g, PutHand(g.Player1, "EX1_144"), stolen); // Shadowstep bounces stolen Yeti back into P1's hand!
            Check(stolen.Zone == g.Player1.HandZone, "P2-4: Stolen Yeti bounced back to P1 hand");
            g.Process(EndTurnTask.Any(g.Player1));
            Check(stolen.Zone == g.Player1.HandZone && g.Player2.DeckZone.IsEmpty,
                "P2-4: Played-and-bounced stolen minion stays in P1 hand at end of turn");
        }

        // P2-5: Doommaiden (GDB_129) & Generic.DrawFrom refill opponent's empty Kil'jaeden portal before checking emptiness
        {
            var g = NewGame(CardClass.PRIEST, CardClass.WARLOCK, p2Deck: new[] { "CS2_182" });
            g.Process(EndTurnTask.Any(g.Player1)); // P2's turn
            ClearHand(g.Player2);
            Play(g, PutHand(g.Player2, "GDB_145")); // P2 opens Kil'jaeden portal
            foreach (var p in g.Player2.DeckZone.ToArray())
                DrawReplacementRules.DestroyOffboardCard(p); // Wipe P2's deck empty
            Check(g.Player2.DeckZone.IsEmpty, "P2-5: P2 deck wiped empty");
            g.Process(EndTurnTask.Any(g.Player2)); // P1's turn
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_129")); // Doommaiden draws from P2's refilled Kil'jaeden portal!
            Check(g.Player1.HandZone.Any(p => p.Card.IsRace(Race.DEMON)),
                "P2-5: Doommaiden refilled opponent's empty Kil'jaeden portal and drew a Demon");
            Check(g.Player1.Hero.Fatigue == 0, "P2-5: Doommaiden took 0 Fatigue");

            // Also verify direct Generic.DrawFrom refills empty opposing Kil'jaeden portal
            foreach (var p in g.Player2.DeckZone.ToArray())
                DrawReplacementRules.DestroyOffboardCard(p);
            Check(g.Player2.DeckZone.IsEmpty, "P2-5: P2 deck wiped empty again");
            var direct = Generic.DrawFrom(g.Player1, g.Player2);
            Check(direct != null && direct.Card.IsRace(Race.DEMON) && g.Player1.Hero.Fatigue == 0,
                "P2-5: Generic.DrawFrom refilled opposing Kil'jaeden portal before emptiness check");
        }

        // P2-6: MatchEventLog logs OffboardDestroy deck destructions as MILL, NOT full-hand BURN
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            var lines = new List<string>();
            var log = new MatchEventLog("gdb-p2", lines.Add);
            log.Observe(g, g.PowerHistory.Full);
            ClearHand(g.Player1);
            Play(g, PutHand(g.Player1, "GDB_302")); // destroys 3 Yetis from deck (OffboardDestroy)
            log.Observe(g, g.PowerHistory.Full);
            Check(lines.Any(l => l.Contains(" MILL ")), "P2-6: MatchEventLog logged OffboardDestroy deck cards as MILL");
            Check(!lines.Any(l => l.Contains(" BURN ") && l.Contains("hand-full")),
                "P2-6: MatchEventLog did not misreport OffboardDestroy as full-hand BURN");
        }

        // P3: Flik Skyshiv (DRG_037), Soul Fragment destroy (SCH_343), and Steamcleaner (CORE_REV_946) all record OffboardDestroy and discount Ceaseless Expanse
        {
            var g = NewGame(CardClass.ROGUE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182" }, p2Deck: new[] { "CS2_189" });
            ClearHand(g.Player1);
            ClearHand(g.Player2);
            var ceaseless = PutHand(g.Player1, "GDB_142");
            var boardArcher = PutBoard(g.Player2, "CS2_189");
            PutHand(g.Player2, "CS2_189"); // hand copy + deck copy -> 2 offboard destroys + 1 board death + 1 play = 4 discount
            int costBeforeFlik = ceaseless.Cost;
            Play(g, PutHand(g.Player1, "DRG_037"), boardArcher);
            g.AuraUpdate();
            Check(g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy) == 2,
                "P3-1: Flik Skyshiv recorded 2 OffboardDestroy facts (hand + deck copy)");
            Check(ceaseless.Cost == costBeforeFlik - 4, $"P3-1: Ceaseless discounted by Flik hand/deck destroys (expected {costBeforeFlik - 4}, got {ceaseless.Cost})");

            // Soul Fragment destroy (SCH_700 shuffles 2 Soul Fragments; SCH_343 destroys 1)
            Play(g, PutHand(g.Player1, "SCH_700"));
            int costBeforeFrag = ceaseless.Cost;
            Play(g, PutHand(g.Player1, "SCH_343")); // +1 play + 1 offboard destroy = 2 discount
            g.AuraUpdate();
            Check(g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy) == 3,
                "P3-2: DestroySoulFragment recorded OffboardDestroy");
            Check(ceaseless.Cost == costBeforeFrag - 2, $"P3-2: Ceaseless discounted by Soul Fragment destroy (expected {costBeforeFrag - 2}, got {ceaseless.Cost})");

            // Steamcleaner (CORE_REV_946) destroys the remaining generated Soul Fragment (plus p1's non-initial CS2_182 from SetDeck)
            int beforeSteamCount = g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy);
            int expectedSteamDestroyed = g.Player1.DeckZone.Count(e => g.HistoryFacts.Origin(e.Id, g.Player1.Id) == false)
                + g.Player2.DeckZone.Count(e => g.HistoryFacts.Origin(e.Id, g.Player2.Id) == false);
            Check(expectedSteamDestroyed >= 1, "P3-3: At least 1 generated deck card ready for Steamcleaner");
            int costBeforeSteam = ceaseless.Cost;
            Play(g, PutHand(g.Player1, "CORE_REV_946"));
            g.AuraUpdate();
            Check(g.HistoryFacts.Query.Events<CardBurnedFact>().Count(f => f.Reason == HistoryBurnReason.OffboardDestroy) == beforeSteamCount + expectedSteamDestroyed,
                "P3-3: Steamcleaner recorded OffboardDestroy for all generated deck cards");
            Check(ceaseless.Cost == costBeforeSteam - (1 + expectedSteamDestroyed),
                $"P3-3: Ceaseless discounted by Steamcleaner destroy (expected {costBeforeSteam - (1 + expectedSteamDestroyed)}, got {ceaseless.Cost})");
        }
    }
}
