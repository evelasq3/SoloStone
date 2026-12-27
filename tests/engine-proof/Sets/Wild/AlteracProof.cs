using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class AlteracProof
{
    private static readonly string[] AllCollectibleIds =
    {
        "AV_100", "AV_101", "AV_102", "AV_107", "AV_108", "AV_109", "AV_112", "AV_113", "AV_114", "AV_115",
        "AV_116", "AV_119", "AV_121", "AV_122", "AV_123", "AV_124", "AV_125", "AV_126", "AV_127", "AV_128",
        "AV_129", "AV_130", "AV_131", "AV_132", "AV_133", "AV_134", "AV_135", "AV_136", "AV_137", "AV_138",
        "AV_139", "AV_141t", "AV_142t", "AV_143", "AV_145", "AV_147", "AV_201", "AV_207", "AV_209", "AV_210",
        "AV_211", "AV_212", "AV_213", "AV_215", "AV_218", "AV_219", "AV_222", "AV_223", "AV_224", "AV_226",
        "AV_238", "AV_244", "AV_250", "AV_251", "AV_255", "AV_256", "AV_257", "AV_258", "AV_259", "AV_260",
        "AV_262", "AV_264", "AV_266", "AV_267", "AV_268", "AV_277", "AV_281", "AV_282", "AV_283", "AV_284",
        "AV_285", "AV_286", "AV_290", "AV_291", "AV_292", "AV_293", "AV_294", "AV_295", "AV_296", "AV_298",
        "AV_308", "AV_309", "AV_312", "AV_313", "AV_315", "AV_317", "AV_321", "AV_322", "AV_323", "AV_324",
        "AV_325", "AV_326", "AV_328", "AV_329", "AV_330", "AV_331", "AV_333", "AV_334", "AV_335", "AV_336",
        "AV_337", "AV_338", "AV_339", "AV_340", "AV_341", "AV_342", "AV_343", "AV_344", "AV_345", "AV_360",
        "AV_400", "AV_401", "AV_402", "AV_403", "AV_405", "AV_565", "AV_601", "AV_657", "AV_660", "AV_661",
        "AV_664", "AV_704", "AV_710", "AV_711", "ONY_001", "ONY_002", "ONY_003", "ONY_004", "ONY_005", "ONY_006",
        "ONY_007", "ONY_008", "ONY_009", "ONY_010", "ONY_011", "ONY_012", "ONY_013", "ONY_014", "ONY_016", "ONY_017",
        "ONY_018", "ONY_019", "ONY_020", "ONY_022", "ONY_023", "ONY_024", "ONY_025", "ONY_026", "ONY_027", "ONY_028",
        "ONY_029", "ONY_030", "ONY_031", "ONY_032", "ONY_033", "ONY_034", "ONY_035", "ONY_036"
    };

    private static readonly string[] ExpectedTreasures =
    {
        "ONY_005ta1", "ONY_005ta2", "ONY_005ta3", "ONY_005ta4", "ONY_005ta5",
        "ONY_005ta6", "ONY_005ta7", "ONY_005ta8", "ONY_005ta9", "ONY_005ta10",
        "ONY_005ta11", "ONY_005ta12", "ONY_005ta13",
        "ONY_005tb1", "ONY_005tb2", "ONY_005tb4", "ONY_005tb5", "ONY_005tb7",
        "ONY_005tb8", "ONY_005tb9", "ONY_005tb12", "ONY_005tb13", "ONY_005tb14",
        "ONY_005tc1", "ONY_005tc2", "ONY_005tc3", "ONY_005tc5", "ONY_005tc6"
    };

    [GroupProof("wild-alterac")]
    internal static void Run()
    {
        VerifyAllImplemented();
        VerifyKazakusanPoolAndQuelDelar();
        TestHonorableKillAndKorrak();
        TestMulverickAndWeaponsHonorableKill();
        TestKeenReflexAndAoeHonorableKill();
        TestObjectivesLifecycle();
        TestFrozenMammothAndFireUnlock();
        TestToTheFrontAndCostReductions();
        TestSaidanDoubling();
        TestWingsOfHateRanking();
        TestHeroCardsAndRotatingPowers();
        TestNeutralAndClassMechanics();
        TestCloneAndSnapshotRoundTrip();
        TestAstraRegressions();
        Console.WriteLine($"PASS wild-alterac ({AllCollectibleIds.Length} collectibles, {ExpectedTreasures.Length} Kazakusan treasures)");
    }

    private static Game NewGame(CardClass p1Class = CardClass.WARRIOR, CardClass p2Class = CardClass.MAGE,
        List<Card> p1Deck = null, List<Card> p2Deck = null)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1Name = "P1",
            Player1HeroClass = p1Class,
            Player1Deck = p1Deck ?? Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Name = "P2",
            Player2HeroClass = p2Class,
            Player2Deck = p2Deck ?? Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            SkipMulligan = true,
            RandomSeed = 1626,
            History = false
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.UsedMana = 0;
        return game;
    }

    private static IPlayable PlayCard(Game g, Controller c, string cardId, IPlayable target = null, int slot = -1)
    {
        c.BaseMana = 10;
        c.UsedMana = 0;
        var card = Entity.FromCard(c, Cards.FromId(cardId), null, c.HandZone);
        if (target != null)
            g.Process(PlayCardTask.Any(c, card, target, slot));
        else if (card is Minion && slot >= 0)
            g.Process(PlayCardTask.Minion(c, card, slot));
        else
            g.Process(PlayCardTask.Any(c, card));
        g.DeathProcessingAndAuraUpdate();
        return card;
    }

    private static void FinishChoice(Game g, Controller c, int pickIndex = 0)
    {
        int guard = 0;
        while ((g.CurrentPlayer.Choice != null || g.Resolution.HasSuspendedEffect) && guard++ < 12)
        {
            if (g.Resolution.HasSuspendedEffect)
            {
                var prompt = g.GetPendingDecisions().Single();
                var opts = g.CurrentPlayer.Choice.Choices;
                int idx = Math.Min(pickIndex, opts.Count - 1);
                Check(g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(prompt.Id, g.CurrentPlayer.Id, new[] { opts[idx] }), out var err), $"TryAnswer failed: {err}");
            }
            else
            {
                var opts = g.CurrentPlayer.Choice.Choices;
                int idx = Math.Min(pickIndex, opts.Count - 1);
                g.Process(ChooseTask.Pick(g.CurrentPlayer, opts[idx]));
            }
            g.DeathProcessingAndAuraUpdate();
        }
    }

    private static void Check(bool cond, string msg) => Core2026Proof.Check(cond, "Wild Alterac: " + msg);

    private static void VerifyAllImplemented()
    {
        Check(AllCollectibleIds.Length == 158, $"Expected 158 collectibles, got {AllCollectibleIds.Length}");
        foreach (var id in AllCollectibleIds)
        {
            var card = Cards.FromId(id);
            Check(card != null, $"Card {id} exists");
            Check(card.Implemented, $"Card {id} ({card.Name}) is Implemented");
        }
    }

    private static void VerifyKazakusanPoolAndQuelDelar()
    {
        var tagged = Cards.All.Where(c => c[(GameTag)2054] > 0).Select(c => c.Id).OrderBy(x => x).ToArray();
        Check(tagged.Length == 28, $"Tag 2054 count is {tagged.Length}, expected 28");
        Check(tagged.SequenceEqual(ExpectedTreasures.OrderBy(x => x)), "Tag 2054 pool matches exact 28 treasures");

        foreach (var id in ExpectedTreasures)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, $"Treasure {id} implemented");
        }
        foreach (var extra in new[] { "ONY_005tb3", "ONY_005tb6", "ONY_005tb610", "ONY_005tc4", "ONY_005tc7", "ONY_005tc7t" })
        {
            var card = Cards.FromId(extra);
            Check(card != null && card.Implemented, $"Extra treasure/token {extra} implemented");
        }

        // Test Kazakusan battlecry with 4 other Dragons played
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        for (int i = 0; i < 4; i++)
            PlayCard(g, g.Player1, "ONY_001"); // Onyxian Warder (Dragon)
        var kaza = PlayCard(g, g.Player1, "ONY_005");
        Check(g.Player1.Choice != null, "Kazakusan opens Discover choice after 4 Dragons");
        for (int r = 0; r < 5; r++)
        {
            Check(g.Player1.Choice != null, $"Kazakusan round {r + 1} choice open");
            Check(g.Player1.Choice.Choices.Count == 3, $"Kazakusan round {r + 1} offers 3 treasures");
            var prompt = g.GetPendingDecisions().Single();
            int pickId = g.Player1.Choice.Choices[0];
            Check(g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(prompt.Id, g.Player1.Id, new[] { pickId }), out var err), $"Kazakusan TryAnswer failed: {err}");
            g.DeathProcessingAndAuraUpdate();
        }
        Check(g.Player1.DeckZone.Count == 10, $"Kazakusan crafts 10-card deck (got {g.Player1.DeckZone.Count})");
        Check(g.Player1.DeckZone.All(p => ExpectedTreasures.Contains(p.Card.Id)), "Every card in Kazakusan deck is a valid treasure");

        // Test Forging Quel'Delar
        var g2 = NewGame();
        Entity.FromCard(g2.Player1, Cards.FromId("ONY_005tc5"), null, g2.Player1.HandZone);
        Entity.FromCard(g2.Player1, Cards.FromId("ONY_005tc6"), null, g2.Player1.DeckZone);
        int deckBefore = g2.Player1.DeckZone.Count;
        PlayCard(g2, g2.Player1, "ONY_005tc7t");
        Check(g2.Player1.DeckZone.Count(p => p.Card.Id == "ONY_005tc7") == 2, "Forging Quel'Delar shuffles 2 Quel'Delars into deck");
        Check(!g2.Player1.HandZone.Any(p => p.Card.Id == "ONY_005tc5"), "Blade removed from hand");
    }

    private static void TestHonorableKillAndKorrak()
    {
        var g = NewGame();
        // Gnome Private (1/3) kills 1/1 -> HK fires (+2 Attack -> 3/3)
        var gnome = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_121"), null, g.Player1.BoardZone);
        var target1 = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        target1.BaseHealth = 1; target1.Damage = 0;
        target1.TakeDamage(gnome, 1);
        Check(gnome.AttackDamage == 3, $"AV_121 Gnome Private HK +2 Attack (got {gnome.AttackDamage})");

        // Overkill does NOT fire HK
        var gnome2 = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_121"), null, g.Player1.BoardZone);
        gnome2.AttackDamage = 5;
        var target2 = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        target2.BaseHealth = 2; target2.Damage = 0;
        target2.TakeDamage(gnome2, 5);
        Check(gnome2.AttackDamage == 5, "AV_121 overkill does NOT trigger HK");

        // Corporal (2/3) HK gives other friendly minions Divine Shield
        var corp = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_122"), null, g.Player1.BoardZone);
        var ally = (Minion)Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), null, g.Player1.BoardZone);
        var prey = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        prey.BaseHealth = 2;
        prey.TakeDamage(corp, 2);
        Check(ally.HasDivineShield && !corp.HasDivineShield, "AV_122 Corporal HK shields other allies only");

        // Knight-Captain (3/3) BC deals 3 damage, HK gains +3/+3
        var kcTarget = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        kcTarget.BaseHealth = 3;
        var kc = (Minion)PlayCard(g, g.Player1, "AV_131", kcTarget);
        Check(kc.AttackDamage == 6 && kc.Health == 6, $"AV_131 Knight-Captain HK +3/+3 (got {kc.AttackDamage}/{kc.Health})");

        // Troll Centurion HK hits enemy hero for 8
        int p2Hp = g.Player2.Hero.Health;
        var troll = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_132"), null, g.Player1.BoardZone);
        var trollPrey = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        trollPrey.BaseHealth = 8;
        trollPrey.TakeDamage(troll, 8);
        Check(g.Player2.Hero.Health == p2Hp - 8, "AV_132 Troll Centurion HK deals 8 to enemy hero");

        // Korrak the Bloodrager (AV_143): overkill -> resummons; exact lethal -> stays dead
        var gk = NewGame();
        var korrak1 = (Minion)Entity.FromCard(gk.Player1, Cards.FromId("AV_143"), null, gk.Player1.BoardZone);
        var killer = (Minion)Entity.FromCard(gk.Player2, Cards.FromId("CS2_182"), null, gk.Player2.BoardZone);
        korrak1.TakeDamage(killer, 10); // overkill
        gk.DeathProcessingAndAuraUpdate();
        Check(gk.Player1.BoardZone.Any(m => m.Card.Id == "AV_143"), "AV_143 Korrak resummons on overkill");

        var korrak2 = gk.Player1.BoardZone.First(m => m.Card.Id == "AV_143");
        korrak2.TakeDamage(killer, korrak2.Health); // exact lethal
        gk.DeathProcessingAndAuraUpdate();
        Check(!gk.Player1.BoardZone.Any(m => m.Card.Id == "AV_143"), "AV_143 Korrak stays dead on exact lethal");
    }

    private static void TestMulverickAndWeaponsHonorableKill()
    {
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        // Mulverick (AV_293) aura grants HK: Summon 2/2 Wyvern
        var mulv = (Minion)PlayCard(g, g.Player1, "AV_293");
        var ally = (Minion)PlayCard(g, g.Player1, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        var target = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        target.BaseHealth = 1;
        target.TakeDamage(ally, 1);
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "AV_293t"), "AV_293 Mulverick aura HK summons 2/2 Wyvern");

        // Dreadprison Glaive (AV_209) HK deals hero Attack to enemy hero (real hero combat attack)
        PlayCard(g, g.Player1, "AV_209");
        int p2Hp = g.Player2.Hero.Health;
        var wTarget = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        wTarget.BaseHealth = 1;
        // Non-combat hero damage must NOT trigger weapon Honorable Kill
        wTarget.TakeDamage(g.Player1.Hero, 1);
        Check(g.Player2.Hero.Health == p2Hp, "AV_209 non-combat hero damage does NOT trigger weapon HK");
        var wTarget2 = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        wTarget2.BaseHealth = 1;
        g.Player1.Hero.IsExhausted = false;
        g.Player1.Hero.NumAttacksThisTurn = 0;
        Check(g.Process(HeroAttackTask.Any(g.Player1, wTarget2)), "AV_209 hero attack succeeds");
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.Hero.Health == p2Hp - 1, $"AV_209 Dreadprison Glaive HK damages enemy hero (got {g.Player2.Hero.Health}, expected {p2Hp - 1})");

        // Bloodseeker (AV_244) HK gains +1/+1 (real hero combat attack; durability drops by 1 then gains 1 => net 2)
        var gh = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gh, gh.Player1, "AV_244");
        var bTarget = (Minion)Entity.FromCard(gh.Player2, Cards.FromId("CS2_182"), null, gh.Player2.BoardZone);
        bTarget.BaseHealth = 2;
        gh.Player1.Hero.IsExhausted = false;
        gh.Player1.Hero.NumAttacksThisTurn = 0;
        Check(gh.Process(HeroAttackTask.Any(gh.Player1, bTarget)), "AV_244 hero attack succeeds");
        gh.DeathProcessingAndAuraUpdate();
        Check(gh.Player1.Hero.Weapon.AttackDamage == 3 && gh.Player1.Hero.Weapon.Durability == 2,
            $"AV_244 Bloodseeker HK +1/+1 after attack cost (got {gh.Player1.Hero.Weapon.AttackDamage}/{gh.Player1.Hero.Weapon.Durability})");

        // The Lobotomizer (AV_402) HK copies top card of opponent deck (real hero combat attack)
        var gr = NewGame(CardClass.ROGUE, CardClass.MAGE);
        PlayCard(gr, gr.Player1, "AV_402");
        int handBefore = gr.Player1.HandZone.Count;
        var rTarget = (Minion)Entity.FromCard(gr.Player2, Cards.FromId("CS2_182"), null, gr.Player2.BoardZone);
        rTarget.BaseHealth = 2;
        gr.Player1.Hero.IsExhausted = false;
        gr.Player1.Hero.NumAttacksThisTurn = 0;
        Check(gr.Process(HeroAttackTask.Any(gr.Player1, rTarget)), "AV_402 hero attack succeeds");
        gr.DeathProcessingAndAuraUpdate();
        Check(gr.Player1.HandZone.Count == handBefore + 1, "AV_402 Lobotomizer HK copies opponent top card");
    }

    private static void TestKeenReflexAndAoeHonorableKill()
    {
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        var e1 = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        var e2 = (Minion)Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), null, g.Player2.BoardZone);
        e1.BaseHealth = 1;
        e2.BaseHealth = 1;
        PlayCard(g, g.Player1, "ONY_014"); // Keen Reflex: Deal 1 to all minions. HK: +1 Attack this turn.
        Check(g.Player1.Hero.AttackDamage >= 2, $"ONY_014 Keen Reflex grants +1 Attack per HK (got {g.Player1.Hero.AttackDamage})");

        // Hollow Abomination (AV_313)
        var gw = NewGame(CardClass.WARLOCK, CardClass.MAGE);
        var ew = (Minion)Entity.FromCard(gw.Player2, Cards.FromId("CS2_182"), null, gw.Player2.BoardZone);
        ew.AttackDamage = 4; ew.BaseHealth = 1;
        var ha = (Minion)PlayCard(gw, gw.Player1, "AV_313");
        Check(ha.AttackDamage == 6, $"AV_313 Hollow Abomination gains killed minion attack (got {ha.AttackDamage})");
    }

    private static void TestObjectivesLifecycle()
    {
        // Passive: Field of Strife (AV_661) +1 Attack aura
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        var m = (Minion)Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), null, g.Player1.BoardZone);
        int baseAtk = m.AttackDamage;
        PlayCard(g, g.Player1, "AV_661");
        g.DeathProcessingAndAuraUpdate();
        Check(m.AttackDamage == baseAtk + 1, $"AV_661 Field of Strife gives +1 Attack (got {m.AttackDamage})");
        Check(g.Player1.SecretZone.AuraList.Any(s => s.Card.Id == "AV_661"), "AV_661 installed in SecretZone");

        // Turn-end: Frostwolf Kennels (AV_360) summons 2/2 Wolf at end of turn, expires after 3
        var gd = NewGame(CardClass.DRUID, CardClass.MAGE);
        PlayCard(gd, gd.Player1, "AV_360");
        gd.Process(EndTurnTask.Any(gd.Player1));
        Check(gd.Player1.BoardZone.Count(x => x.Card.Id == "AV_211t") == 1, "AV_360 summons Wolf on turn end 1");
        gd.Process(EndTurnTask.Any(gd.Player2));
        gd.Process(EndTurnTask.Any(gd.Player1));
        Check(gd.Player1.BoardZone.Count(x => x.Card.Id == "AV_211t") == 2, "AV_360 summons Wolf on turn end 2");
        gd.Process(EndTurnTask.Any(gd.Player2));
        gd.Process(EndTurnTask.Any(gd.Player1));
        Check(gd.Player1.BoardZone.Count(x => x.Card.Id == "AV_211t") == 3, "AV_360 summons Wolf on turn end 3");
        Check(!gd.Player1.SecretZone.AuraList.Any(s => s.Card.Id == "AV_360"), "AV_360 expires after 3 turn ends");

        // Passive: Snowfall Graveyard (AV_400) doubles Deathrattles
        var gr = NewGame(CardClass.ROGUE, CardClass.MAGE);
        PlayCard(gr, gr.Player1, "AV_400");
        gr.DeathProcessingAndAuraUpdate();
        Check(DeathrattleRules.Repeats(gr.Player1, gr.Player1.Hero) == 2, "AV_400 doubles Deathrattles");

        // Passive: Dun Baldar Bridge (AV_344) buffs newly summoned minions +2/+2
        var gp = NewGame(CardClass.PALADIN, CardClass.MAGE);
        PlayCard(gp, gp.Player1, "AV_344");
        var summoned = (Minion)PlayCard(gp, gp.Player1, "CS2_182");
        Check(summoned.AttackDamage == 6 && summoned.Health == 7, $"AV_344 Dun Baldar Bridge buffs +2/+2 (got {summoned.AttackDamage}/{summoned.Health})");
    }

    private static void TestFrozenMammothAndFireUnlock()
    {
        var g = NewGame(CardClass.MAGE, CardClass.MAGE);
        var mammoth = (Minion)PlayCard(g, g.Player1, "AV_128");
        Check(mammoth.IsFrozen, "AV_128 enters play Frozen");
        g.Process(EndTurnTask.Any(g.Player1));
        g.Process(EndTurnTask.Any(g.Player2));
        Check(mammoth.IsFrozen, "AV_128 stays Frozen across turn ends without Fire spell");
        PlayCard(g, g.Player1, "CS2_029", g.Player2.Hero); // Fireball (Fire spell)
        Check(!mammoth.IsFrozen, "AV_128 thaws when you cast a Fire spell");
    }

    private static void TestToTheFrontAndCostReductions()
    {
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        var m4 = Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), null, g.Player1.HandZone); // 4-cost
        var m1 = Entity.FromCard(g.Player1, Cards.FromId("CS2_168"), null, g.Player1.HandZone); // 1-cost
        var m0 = Entity.FromCard(g.Player1, Cards.FromId("CS2_231"), null, g.Player1.HandZone); // 0-cost Wisp
        PlayCard(g, g.Player1, "AV_119");
        g.DeathProcessingAndAuraUpdate();
        Check(m4.Cost == 2, $"AV_119 reduces 4-cost minion to 2 (got {m4.Cost})");
        Check(m1.Cost == 1, $"AV_119 floors 1-cost minion at 1 (got {m1.Cost})");
        Check(m0.Cost == 0, $"AV_119 does not raise 0-cost minion (got {m0.Cost})");
    }

    private static void TestSaidanDoubling()
    {
        var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
        var saidan = (Minion)PlayCard(g, g.Player1, "AV_345");
        int atkBefore = saidan.AttackDamage, hpBefore = saidan.Health;
        PlayCard(g, g.Player1, "CS2_092", saidan); // Blessing of Kings (+4/+4 -> doubled +8/+8)
        Check(saidan.AttackDamage == atkBefore + 8 && saidan.Health == hpBefore + 8,
            $"AV_345 Saidan doubles +4/+4 to +8/+8 (got {saidan.AttackDamage}/{saidan.Health})");
    }

    private static void TestWingsOfHateRanking()
    {
        var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
        g.Player1.BaseMana = 1;
        g.Player1.UsedMana = 0;
        var wings = Entity.FromCard(g.Player1, Cards.FromId("ONY_016"), null, g.Player1.HandZone);
        g.Player1.BaseMana = 5;
        RankedSpellRules.OnMaxManaChanged(g.Player1);
        Check(wings.Card.Id == "ONY_016t", $"ONY_016 ranks up to Rank 2 at 5 mana (got {wings.Card.Id})");
        g.Player1.BaseMana = 10;
        RankedSpellRules.OnMaxManaChanged(g.Player1);
        Check(wings.Card.Id == "ONY_016t2", $"ONY_016 ranks up to Rank 3 at 10 mana (got {wings.Card.Id})");
    }

    private static void TestHeroCardsAndRotatingPowers()
    {
        // Bru'kan (AV_258): initial power is one of 4 invocations, rotates on turn end
        var gs = NewGame(CardClass.SHAMAN, CardClass.MAGE);
        PlayCard(gs, gs.Player1, "AV_258");
        FinishChoice(gs, gs.Player1, 0);
        string[] invPowers = { "AV_258pt", "AV_258p2", "AV_258pt3", "AV_258pt4" };
        string hp1 = gs.Player1.Hero.HeroPower.Card.Id;
        Check(invPowers.Contains(hp1), $"AV_258 initial HP is an Invocation (got {hp1})");
        gs.Process(EndTurnTask.Any(gs.Player1));
        string hp2 = gs.Player1.Hero.HeroPower.Card.Id;
        Check(invPowers.Contains(hp2) && hp2 != hp1, $"AV_258 HP rotates to a different Invocation ({hp1} -> {hp2})");

        // Xyrella (AV_207): flips Holy Touch <-> Void Spike on turn end
        var gp = NewGame(CardClass.PRIEST, CardClass.MAGE,
            p1Deck: Enumerable.Repeat(Cards.FromId("CS2_182"), 29).Append(Cards.FromId("AV_207")).ToList());
        var dead = (Minion)Entity.FromCard(gp.Player1, Cards.FromId("AV_309"), null, gp.Player1.BoardZone);
        dead.Destroy();
        gp.DeathProcessingAndAuraUpdate();
        int impsBefore = gp.Player1.BoardZone.Count(m => m.Card.Id == "AV_309t");
        PlayCard(gp, gp.Player1, "AV_207");
        Check(gp.Player1.BoardZone.Count(m => m.Card.Id == "AV_309t") == impsBefore + 1, "AV_207 Xyrella replays friendly Deathrattles");
        Check(gp.Player1.Hero.HeroPower.Card.Id == "AV_207p", "AV_207 starts with Holy Touch");
        gp.Process(EndTurnTask.Any(gp.Player1));
        Check(gp.Player1.Hero.HeroPower.Card.Id == "AV_207p2", "AV_207 flips to Void Spike at turn end");

        // Beaststalker Tavish (AV_113): discovers up to 3 distinct Improved Secrets per round and casts 2
        var gh = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gh, gh.Player1, "AV_113");
        Check(gh.Player1.Choice != null && gh.Player1.Choice.Choices.Count == 3,
            $"AV_113 Tavish initial Discover offers exactly 3 Improved Secrets (got {gh.Player1.Choice?.Choices.Count})");
        FinishChoice(gh, gh.Player1, 0);
        Check(gh.Player1.SecretZone.Count == 2, $"AV_113 Tavish casts 2 Improved Secrets (got {gh.Player1.SecretZone.Count})");
        Check(gh.Player1.Hero.HeroPower.Card.Id == "AV_113p", "AV_113 sets Summon Pet hero power");
    }

    private static void TestNeutralAndClassMechanics()
    {
        // Drek'Thar (AV_100)
        var g = NewGame();
        foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
        Entity.FromCard(g.Player1, Cards.FromId("CS2_168"), null, g.Player1.DeckZone); // 1-cost
        PlayCard(g, g.Player1, "AV_100");
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "CS2_168") == 1, "AV_100 Drek'Thar summons lower-cost minion");

        // Vanndar (AV_223)
        var gv = NewGame();
        foreach (var x in gv.Player1.DeckZone.ToArray()) gv.Player1.DeckZone.Remove(x);
        var big = Entity.FromCard(gv.Player1, Cards.FromId("CS2_200"), null, gv.Player1.DeckZone); // 6-cost Boulderfist Ogre
        PlayCard(gv, gv.Player1, "AV_223");
        Check(big.Cost == 3, $"AV_223 Vanndar discounts deck minions by 3 (got {big.Cost})");

        // Irondeep Trogg (AV_137)
        var gt = NewGame();
        Entity.FromCard(gt.Player2, Cards.FromId("AV_137"), null, gt.Player2.BoardZone);
        PlayCard(gt, gt.Player1, "AV_119");
        Check(gt.Player2.BoardZone.Count(m => m.Card.Id == "AV_137") == 2, "AV_137 Trogg summons copy on enemy spell");

        // Onyxian Warder (ONY_001) holding a Dragon
        var go = NewGame();
        Entity.FromCard(go.Player1, Cards.FromId("ONY_004"), null, go.Player1.HandZone);
        PlayCard(go, go.Player1, "ONY_001");
        Check(go.Player1.BoardZone.Count(m => m.Card.Id == "ONY_001t") == 2, "ONY_001 summons 2 Whelps when holding Dragon");

        // Raid Boss Onyxia (ONY_004) Immune while controlling Whelp
        var boss = (Minion)PlayCard(go, go.Player1, "ONY_004");
        go.DeathProcessingAndAuraUpdate();
        Check(boss.IsImmune, "ONY_004 Raid Boss Onyxia is Immune with Whelps");

        // Bless (AV_329) +2 HP then ATK = HP
        var gp = NewGame(CardClass.PRIEST, CardClass.MAGE);
        var bm = (Minion)Entity.FromCard(gp.Player1, Cards.FromId("CS2_182"), null, gp.Player1.BoardZone); // 4/5
        PlayCard(gp, gp.Player1, "AV_329", bm);
        Check(bm.Health == 7 && bm.AttackDamage == 7, $"AV_329 Bless sets Attack to new Health (got {bm.AttackDamage}/{bm.Health})");

        // Shield Shatter (AV_108) costs 1 less per Armor
        var gw = NewGame(CardClass.WARRIOR, CardClass.MAGE);
        gw.Player1.Hero.Armor = 6;
        var sh = Entity.FromCard(gw.Player1, Cards.FromId("AV_108"), null, gw.Player1.HandZone);
        gw.DeathProcessingAndAuraUpdate();
        Check(sh.Cost == 4, $"AV_108 Shield Shatter costs 4 with 6 Armor (got {sh.Cost})");

        // Build a Snowman chain (AV_282)
        var gm = NewGame(CardClass.MAGE, CardClass.MAGE);
        PlayCard(gm, gm.Player1, "AV_282");
        Check(gm.Player1.BoardZone.Any(m => m.Card.Id == "AV_282t"), "AV_282 summons Snowman");
        Check(gm.Player1.HandZone.Any(c => c.Card.Id == "AV_282t2"), "AV_282 adds Build a Snowbrute");

        // Mass Polymorph (AV_218)
        PlayCard(gm, gm.Player1, "AV_218");
        Check(gm.Player1.BoardZone.All(m => m.Card.Id == "AV_218t"), "AV_218 transforms minions into Sheep");

        // Boomkin (ONY_018)
        var gd = NewGame(CardClass.DRUID, CardClass.MAGE);
        gd.Player1.Hero.Damage = 10;
        var boom = Entity.FromCard(gd.Player1, Cards.FromId("ONY_018"), null, gd.Player1.HandZone);
        gd.Process(PlayCardTask.Minion(gd.Player1, boom, chooseOne: 1));
        gd.DeathProcessingAndAuraUpdate();
        Check(gd.Player1.Hero.Health == 28, $"ONY_018 Boomkin heals 8 (got {gd.Player1.Hero.Health})");

        // Ice Trap (AV_226)
        var gh = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gh, gh.Player1, "AV_226");
        var spell = Entity.FromCard(gh.Player2, Cards.FromId("CS2_029"), null, gh.Player2.HandZone);
        gh.Process(EndTurnTask.Any(gh.Player1));
        int p1Hp = gh.Player1.Hero.Health;
        gh.Process(PlayCardTask.Any(gh.Player2, spell, gh.Player1.Hero));
        gh.DeathProcessingAndAuraUpdate();
        Check(gh.Player1.Hero.Health == p1Hp, "AV_226 Ice Trap counters enemy spell");
        Check(gh.Player2.HandZone.Any(c => c.Card.Id == "CS2_029" && c.Cost == 5), "AV_226 returns spell costing (1) more");
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        var g = NewGame(CardClass.DRUID, CardClass.MAGE);
        PlayCard(g, g.Player1, "AV_360"); // Objective
        var mammoth = (Minion)PlayCard(g, g.Player1, "AV_128"); // Frozen Mammoth
        var korrak = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_143"), null, g.Player1.BoardZone);
        g.DeathProcessingAndAuraUpdate();

        var clone = g.CloneExact();
        Check(clone.Player1.SecretZone.AuraList.Any(s => s.Card.Id == "AV_360"), "CloneExact preserves AV_360 Objective");
        Check(((Minion)clone.IdEntityDic[mammoth.Id]).IsFrozen, "CloneExact preserves Frozen Mammoth state");
        Check(clone.IdEntityDic[korrak.Id].Card.Id == "AV_143", "CloneExact preserves Korrak");

        byte[] snap = g.SaveSnapshot();
        var loaded = Game.LoadSnapshot(snap);
        Check(loaded.Player1.SecretZone.AuraList.Any(s => s.Card.Id == "AV_360"), "Snapshot preserves AV_360 Objective");
        Check(((Minion)loaded.IdEntityDic[mammoth.Id]).IsFrozen, "Snapshot preserves Frozen Mammoth state");
        Check(loaded.IdEntityDic[korrak.Id].Card.Id == "AV_143", "Snapshot preserves Korrak");
    }

    private static void TestAstraRegressions()
    {
        // 1. Mulverick (AV_293) aura cleanup in history-disabled games + silenced minion behavior (Findings 1 & 5)
        var gm = NewGame(CardClass.DRUID, CardClass.MAGE);
        var mulv = (Minion)PlayCard(gm, gm.Player1, "AV_293");
        var gnome = (Minion)PlayCard(gm, gm.Player1, "AV_121"); // Printed HK: +2 Attack
        gm.DeathProcessingAndAuraUpdate();
        Check(gnome.AppliedEnchantments?.Any(e => e.Card.Id == "AV_293e") == true, "AV_293e attached while Mulverick in play");

        // Silence gnome: printed AV_121 HK suppressed, active AV_293e aura HK still fires
        gnome.Silence();
        gm.DeathProcessingAndAuraUpdate();
        int atkBefore = gnome.AttackDamage;
        var sTarget = (Minion)Entity.FromCard(gm.Player2, Cards.FromId("CS2_182"), null, gm.Player2.BoardZone);
        sTarget.BaseHealth = 1;
        sTarget.TakeDamage(gnome, 1);
        gm.DeathProcessingAndAuraUpdate();
        Check(gnome.AttackDamage == atkBefore, "Silenced Gnome Private does NOT fire printed HK");
        Check(gm.Player1.BoardZone.Count(m => m.Card.Id == "AV_293t") == 1, "Silenced minion STILL fires active Mulverick AV_293e aura HK");

        // Destroy Mulverick: retained AV_293e actor MUST be removed even with History=false
        mulv.Destroy();
        gm.DeathProcessingAndAuraUpdate();
        Check(gnome.AppliedEnchantments?.Any(e => e.Card.Id == "AV_293e") != true, "AV_293e removed when Mulverick dies (History=false)");
        var afterTarget = (Minion)Entity.FromCard(gm.Player2, Cards.FromId("CS2_182"), null, gm.Player2.BoardZone);
        afterTarget.BaseHealth = 1;
        afterTarget.TakeDamage(gnome, 1);
        gm.DeathProcessingAndAuraUpdate();
        Check(gm.Player1.BoardZone.Count(m => m.Card.Id == "AV_293t") == 1, "Exact kill after Mulverick dies does NOT summon another Wyvern");

        // 2. Discover offers cap at 3 and use Cards.RandomPool (Findings 2 & 3)
        var gd = NewGame(CardClass.SHAMAN, CardClass.MAGE);
        PlayCard(gd, gd.Player1, "AV_107"); // Glaciate
        Check(gd.Player1.Choice != null && gd.Player1.Choice.Choices.Count <= 3 && gd.Player1.Choice.Choices.Count > 0,
            $"AV_107 Glaciate caps Discover at <=3 (got {gd.Player1.Choice?.Choices.Count})");
        FinishChoice(gd, gd.Player1, 0);

        var gr = NewGame(CardClass.ROGUE, CardClass.MAGE);
        PlayCard(gr, gr.Player1, "AV_710"); // Reconnaissance
        Check(gr.Player1.Choice != null && gr.Player1.Choice.Choices.Count <= 3 && gr.Player1.Choice.Choices.Count > 0,
            $"AV_710 Reconnaissance caps Discover at <=3 (got {gr.Player1.Choice?.Choices.Count})");
        FinishChoice(gr, gr.Player1, 0);

        var gp2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
        PlayCard(gp2, gp2.Player1, "ONY_022"); // Battle Vicar
        Check(gp2.Player1.Choice != null && gp2.Player1.Choice.Choices.Count <= 3 && gp2.Player1.Choice.Choices.Count > 0,
            $"ONY_022 Battle Vicar caps Discover at <=3 (got {gp2.Player1.Choice?.Choices.Count})");
        FinishChoice(gp2, gp2.Player1, 0);

        // Verify MatchRandomPool filtering: all returned cards from DiscoverPool are implemented and in RandomPool
        var standardPool = SabberStoneCore.CardSets.Client.Sets.Wild.Alterac.AlteracCards.DiscoverPool(
            gd, gd.Player1, gd.Player1.Hero, PoolDestination.Hand, x => x.Type == CardType.SPELL);
        var matchAll = new HashSet<string>(Cards.RandomPool(gd, PoolDestination.Hand, gd.Player1.Hero, gd.Player1).All.Select(x => x.Id), StringComparer.Ordinal);
        Check(standardPool.Length > 0 && standardPool.All(c => matchAll.Contains(c.Id) && c.Implemented),
            "DiscoverPool strictly respects MatchRandomPool eligibility and Implemented filter");

        // 3. Tooth of Nefarian (ONY_032): resumable 3-card Discover on HK, NO choice on non-HK (Finding 4)
        var gt = NewGame(CardClass.ROGUE, CardClass.MAGE);
        var tNoHk = (Minion)Entity.FromCard(gt.Player2, Cards.FromId("CS2_182"), null, gt.Player2.BoardZone);
        tNoHk.BaseHealth = 5;
        PlayCard(gt, gt.Player1, "ONY_032", tNoHk);
        Check(gt.Player1.Choice == null && !gt.Resolution.HasSuspendedEffect, "ONY_032 non-HK does NOT open a choice");

        var tHk = (Minion)Entity.FromCard(gt.Player2, Cards.FromId("CS2_182"), null, gt.Player2.BoardZone);
        tHk.BaseHealth = 3;
        int toothHandBefore = gt.Player1.HandZone.Count;
        PlayCard(gt, gt.Player1, "ONY_032", tHk);
        Check(gt.Player1.Choice != null && gt.Player1.Choice.Choices.Count == 3,
            $"ONY_032 HK opens a 3-card Discover choice (got {gt.Player1.Choice?.Choices.Count})");
        FinishChoice(gt, gt.Player1, 0);
        Check(gt.Player1.HandZone.Count == toothHandBefore + 1, "ONY_032 HK Discover adds picked spell to hand");

        // 4. Korrak (AV_143) Deathrattle copied via AV_317e summons AV_143, NOT the host minion (Finding 6)
        var gk = NewGame(CardClass.WARLOCK, CardClass.MAGE);
        var host = (Minion)Entity.FromCard(gk.Player1, Cards.FromId("CS2_182"), null, gk.Player1.BoardZone);
        Generic.AddEnchantmentBlock(gk, Cards.FromId("AV_317e"), host, host, capturedCard: Cards.FromId("AV_143"));
        host.Destroy();
        gk.DeathProcessingAndAuraUpdate();
        Check(gk.Player1.BoardZone.Any(m => m.Card.Id == "AV_143"), "Copied AV_143 Deathrattle summons Korrak (AV_143)");
        Check(!gk.Player1.BoardZone.Any(m => m.Card.Id == "CS2_182"), "Copied AV_143 Deathrattle does NOT summon host card");

        // 5. Xyrella (AV_207) replays effective Deathrattles: skips silenced, replays granted ONY_012e, replays printed (Finding 7)
        var xyDeck = Enumerable.Repeat(Cards.FromId("CS2_182"), 29).Append(Cards.FromId("AV_207")).ToList();
        var gx = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: xyDeck);
        // Silenced Deathrattle minion: must NOT replay
        var silencedDr = (Minion)Entity.FromCard(gx.Player1, Cards.FromId("AV_309"), null, gx.Player1.BoardZone);
        silencedDr.Silence();
        silencedDr.Destroy();
        gx.DeathProcessingAndAuraUpdate();
        // Granted Deathrattle (Spirit Mount ONY_012e -> summons ONY_012t)
        var mounted = (Minion)Entity.FromCard(gx.Player1, Cards.FromId("CS2_182"), null, gx.Player1.BoardZone);
        PlayCard(gx, gx.Player1, "ONY_012", mounted);
        mounted.Destroy();
        gx.DeathProcessingAndAuraUpdate();
        foreach (var m in gx.Player1.BoardZone.ToArray()) { m.Destroy(); }
        gx.DeathProcessingAndAuraUpdate();
        // Now play Xyrella
        PlayCard(gx, gx.Player1, "AV_207");
        gx.DeathProcessingAndAuraUpdate();
        Check(!gx.Player1.BoardZone.Any(m => m.Card.Id == "AV_309t"), "AV_207 Xyrella skips silenced Deathrattle minion");
        Check(gx.Player1.BoardZone.Count(m => m.Card.Id == "ONY_012t") == 1,
            $"AV_207 Xyrella replays granted Spirit Mount Deathrattle (got {gx.Player1.BoardZone.Count(m => m.Card.Id == "ONY_012t")})");

        // Pass 2 — 1. Copied Korrak (AV_143) exact-lethal suppression vs overkill (Mok'Nathal Lion BT_212 & Phylactery AV_317e)
        void AssertCopiedKorrak(string label, Action<Game, Minion> grant)
        {
            var gExact = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var hExact = (Minion)Entity.FromCard(gExact.Player1, Cards.FromId("CS2_182"), null, gExact.Player1.BoardZone);
            hExact.BaseHealth = 3;
            grant(gExact, hExact);
            var attacker = (Minion)Entity.FromCard(gExact.Player2, Cards.FromId("CS2_182"), null, gExact.Player2.BoardZone);
            attacker.AttackDamage = 3;
            gExact.Process(EndTurnTask.Any(gExact.Player1));
            hExact.TakeDamage(attacker, 3);
            gExact.DeathProcessingAndAuraUpdate();
            Check(!gExact.Player1.BoardZone.Any(m => m.Card.Id == "AV_143"), $"{label}: exact lethal suppresses Korrak resummon");

            var gOver = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var hOver = (Minion)Entity.FromCard(gOver.Player1, Cards.FromId("CS2_182"), null, gOver.Player1.BoardZone);
            hOver.BaseHealth = 3;
            grant(gOver, hOver);
            var attackerOver = (Minion)Entity.FromCard(gOver.Player2, Cards.FromId("CS2_182"), null, gOver.Player2.BoardZone);
            attackerOver.AttackDamage = 5;
            gOver.Process(EndTurnTask.Any(gOver.Player1));
            hOver.TakeDamage(attackerOver, 5);
            gOver.DeathProcessingAndAuraUpdate();
            Check(gOver.Player1.BoardZone.Any(m => m.Card.Id == "AV_143"), $"{label}: overkill resummons Korrak");
        }
        AssertCopiedKorrak("AV_317e Phylactery", (g, h) =>
            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_317e"), h, h, capturedCard: Cards.FromId("AV_143")));
        AssertCopiedKorrak("BT_212 Mok'Nathal Lion", (g, h) =>
        {
            var korrak = (Minion)Entity.FromCard(g.Player1, Cards.FromId("AV_143"), null, g.Player1.BoardZone);
            PayloadRules.GainDeathrattles(h, korrak, "BT_212e");
            Generic.RemoveFromZone(g.Player1, korrak);
        });

        // Pass 2 — 2. Xyrella (AV_207) minion proxy + enchantment execution context across CloneExact & SaveSnapshot/LoadSnapshot
        var xyDeck2 = Enumerable.Repeat(Cards.FromId("CS2_182"), 29).Append(Cards.FromId("AV_207")).ToList();
        var gxp = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: xyDeck2);
        var disciple = (Minion)Entity.FromCard(gxp.Player1, Cards.FromId("AV_325"), null, gxp.Player1.BoardZone); // 3/7 DR: deal Attack to enemy minions
        PlayCard(gxp, gxp.Player1, "ONY_012", disciple); // +1/+1 (now 4 Attack) + granted DR (summon ONY_012t)
        var elekk = (Minion)Entity.FromCard(gxp.Player1, Cards.FromId("SCH_714"), null, gxp.Player1.BoardZone);
        PlayCard(gxp, gxp.Player1, "CS2_029", gxp.Player2.Hero); // Fireball stored in Educated Elekk
        disciple.Destroy();
        elekk.Destroy();
        gxp.DeathProcessingAndAuraUpdate();
        foreach (var m in gxp.Player1.BoardZone.ToArray()) m.Destroy();
        gxp.DeathProcessingAndAuraUpdate();
        var enemyDummy = (Minion)Entity.FromCard(gxp.Player2, Cards.FromId("CS2_182"), null, gxp.Player2.BoardZone);
        enemyDummy.BaseHealth = 5;
        gxp.DeathProcessingAndAuraUpdate();

        void VerifyXyrellaProxy(string mode, Game gg)
        {
            var enemy = gg.Player2.BoardZone.Single(m => m.Card.Id == "CS2_182");
            int fireballsBefore = gg.Player1.DeckZone.Count(c => c.Card.Id == "CS2_029");
            PlayCard(gg, gg.Player1, "AV_207");
            gg.DeathProcessingAndAuraUpdate();
            Check(enemy.Health == 1, $"AV_207 ({mode}): Undying Disciple carrying ONY_012e deals 4 damage (health={enemy.Health})");
            Check(gg.Player1.BoardZone.Count(m => m.Card.Id == "ONY_012t") == 1, $"AV_207 ({mode}): granted ONY_012e also replays");
            Check(gg.Player1.DeckZone.Count(c => c.Card.Id == "CS2_029") == fireballsBefore + 1,
                $"AV_207 ({mode}): Educated Elekk shuffles stored Fireball into deck");
        }
        VerifyXyrellaProxy("CloneExact", gxp.CloneExact());
        VerifyXyrellaProxy("Snapshot", Game.LoadSnapshot(gxp.SaveSnapshot()));

        // Pass 2 — 3. Improved Snake Trap (AV_113t3): partial board consumes secret, full board keeps secret armed
        var gsPartial = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gsPartial, gsPartial.Player1, "AV_113t3");
        for (int i = 0; i < 6; i++)
            Entity.FromCard(gsPartial.Player1, Cards.FromId("CS2_182"), null, gsPartial.Player1.BoardZone);
        var sDef1 = gsPartial.Player1.BoardZone.First();
        var sAtk1 = (Minion)Entity.FromCard(gsPartial.Player2, Cards.FromId("CS2_182"), null, gsPartial.Player2.BoardZone);
        sAtk1.IsExhausted = false; sAtk1.NumAttacksThisTurn = 0;
        gsPartial.Process(EndTurnTask.Any(gsPartial.Player1));
        gsPartial.Process(MinionAttackTask.Any(gsPartial.Player2, sAtk1, sDef1));
        gsPartial.DeathProcessingAndAuraUpdate();
        Check(gsPartial.Player1.BoardZone.Count(m => m.Card.Id == "AV_113t3t2") == 1, "AV_113t3 partial board summons 1 Snake into free slot");
        Check(!gsPartial.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t3"), "AV_113t3 partial board consumes Secret");

        var gsFull = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gsFull, gsFull.Player1, "AV_113t3");
        for (int i = 0; i < 7; i++)
            Entity.FromCard(gsFull.Player1, Cards.FromId("CS2_182"), null, gsFull.Player1.BoardZone);
        var sDef2 = gsFull.Player1.BoardZone.First();
        var sAtk2 = (Minion)Entity.FromCard(gsFull.Player2, Cards.FromId("CS2_182"), null, gsFull.Player2.BoardZone);
        sAtk2.IsExhausted = false; sAtk2.NumAttacksThisTurn = 0;
        gsFull.Process(EndTurnTask.Any(gsFull.Player1));
        gsFull.Process(MinionAttackTask.Any(gsFull.Player2, sAtk2, sDef2));
        gsFull.DeathProcessingAndAuraUpdate();
        Check(gsFull.Player1.BoardZone.Count(m => m.Card.Id == "AV_113t3t2") == 0, "AV_113t3 full board summons no Snakes");
        Check(gsFull.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t3"), "AV_113t3 full board keeps Secret armed");

        // Pass 2 — 4. Improved Pack Tactics (AV_113t7): full board keeps secret armed, open board summons two 3/3 copies and consumes
        var gptFull = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gptFull, gptFull.Player1, "AV_113t7");
        for (int i = 0; i < 7; i++)
            Entity.FromCard(gptFull.Player1, Cards.FromId("CS2_182"), null, gptFull.Player1.BoardZone);
        var pDef1 = gptFull.Player1.BoardZone.First();
        var pAtk1 = (Minion)Entity.FromCard(gptFull.Player2, Cards.FromId("CS2_182"), null, gptFull.Player2.BoardZone);
        pAtk1.IsExhausted = false; pAtk1.NumAttacksThisTurn = 0;
        gptFull.Process(EndTurnTask.Any(gptFull.Player1));
        gptFull.Process(MinionAttackTask.Any(gptFull.Player2, pAtk1, pDef1));
        gptFull.DeathProcessingAndAuraUpdate();
        Check(gptFull.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t7"), "AV_113t7 full board keeps Secret armed");

        var gptOpen = NewGame(CardClass.HUNTER, CardClass.MAGE);
        PlayCard(gptOpen, gptOpen.Player1, "AV_113t7");
        var pDef2 = (Minion)Entity.FromCard(gptOpen.Player1, Cards.FromId("CS2_182"), null, gptOpen.Player1.BoardZone);
        var pAtk2 = (Minion)Entity.FromCard(gptOpen.Player2, Cards.FromId("CS2_182"), null, gptOpen.Player2.BoardZone);
        pAtk2.AttackDamage = 1; pAtk2.IsExhausted = false; pAtk2.NumAttacksThisTurn = 0;
        gptOpen.Process(EndTurnTask.Any(gptOpen.Player1));
        gptOpen.Process(MinionAttackTask.Any(gptOpen.Player2, pAtk2, pDef2));
        gptOpen.DeathProcessingAndAuraUpdate();
        Check(gptOpen.Player1.BoardZone.Count(m => m.Card.Id == "CS2_182" && m.AttackDamage == 3 && m.BaseHealth == 3) == 2,
            "AV_113t7 open board summons two 3/3 copies");
        Check(!gptOpen.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t7"), "AV_113t7 open board consumes Secret");

        // Pass 3 — 1. Improved Snake Trap (AV_113t3) ignores friendly attacker hitting an enemy minion during opponent's turn
        var gsEnemyDef = NewGame(CardClass.HUNTER, CardClass.MAGE);
        var snSecret = PlayCard(gsEnemyDef, gsEnemyDef.Player1, "AV_113t3");
        var friendlyAtk = (Minion)Entity.FromCard(gsEnemyDef.Player1, Cards.FromId("CS2_182"), null, gsEnemyDef.Player1.BoardZone);
        var enemyDef = (Minion)Entity.FromCard(gsEnemyDef.Player2, Cards.FromId("CS2_182"), null, gsEnemyDef.Player2.BoardZone);
        gsEnemyDef.Process(EndTurnTask.Any(gsEnemyDef.Player1));
        gsEnemyDef.CurrentEventData = new EventMetaData(friendlyAtk, enemyDef, 0);
        Check(snSecret.Card.Power.Trigger.TriggerSource == TriggerSource.ENEMY, "AV_113t3 requires enemy attacker");
        Check(!snSecret.Card.Power.Trigger.OwnerCondition.Eval(snSecret), "AV_113t3 OwnerCondition rejects enemy defender");
        gsEnemyDef.CurrentEventData = null;
        Check(gsEnemyDef.Player1.BoardZone.Count(m => m.Card.Id == "AV_113t3t2") == 0, "AV_113t3 ignores friendly-vs-enemy attack");
        Check(gsEnemyDef.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t3"), "AV_113t3 remains armed when defender is enemy");

        // Pass 3 — 2. Improved Pack Tactics (AV_113t7) resolution-time wrapper does NOT consume Secret if board filled before resolution
        var gptResFull = NewGame(CardClass.HUNTER, CardClass.MAGE);
        var ptSecret = PlayCard(gptResFull, gptResFull.Player1, "AV_113t7");
        for (int i = 0; i < 7; i++)
            Entity.FromCard(gptResFull.Player1, Cards.FromId("CS2_182"), null, gptResFull.Player1.BoardZone);
        var ptDef = gptResFull.Player1.BoardZone.First();
        var ptEnemy = (Minion)Entity.FromCard(gptResFull.Player2, Cards.FromId("CS2_182"), null, gptResFull.Player2.BoardZone);
        gptResFull.CurrentEventData = new EventMetaData(ptEnemy, ptDef, 0);
        ptSecret.Card.Power.Trigger.SingleTask.Process(gptResFull, gptResFull.Player1, ptSecret, ptDef);
        gptResFull.ProcessTasks();
        gptResFull.CurrentEventData = null;
        Check(gptResFull.Player1.SecretZone.Any(s => s.Card.Id == "AV_113t7"),
            "AV_113t7 resolution-time guard keeps Secret armed if board filled after queue");

        // Pass 3 — 3. Xyrella (AV_207) preserves modified Attack for Undying Disciple copied via Mok'Nathal Lion (BT_212e)
        var xyDeck3 = Enumerable.Repeat(Cards.FromId("CS2_182"), 29).Append(Cards.FromId("AV_207")).ToList();
        var gxl = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: xyDeck3);
        var lion = (Minion)Entity.FromCard(gxl.Player1, Cards.FromId("BT_212"), null, gxl.Player1.BoardZone);
        var srcDisciple = (Minion)Entity.FromCard(gxl.Player1, Cards.FromId("AV_325"), null, gxl.Player1.BoardZone);
        PayloadRules.GainDeathrattles(lion, srcDisciple, "BT_212e");
        Generic.RemoveFromZone(gxl.Player1, srcDisciple);
        lion.AttackDamage = 6; // Modified Attack on Lion carrying copied AV_325 DR
        lion.Destroy();
        gxl.DeathProcessingAndAuraUpdate();
        var target3 = (Minion)Entity.FromCard(gxl.Player2, Cards.FromId("CS2_182"), null, gxl.Player2.BoardZone);
        target3.BaseHealth = 8;
        gxl.DeathProcessingAndAuraUpdate();
        PlayCard(gxl, gxl.Player1, "AV_207");
        gxl.DeathProcessingAndAuraUpdate();
        Check(target3.Health == 2,
            $"AV_207 preserves modified Attack (6) on Lion carrying copied AV_325 DR (health={target3.Health})");
    }
}
