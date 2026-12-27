using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class WondersProof
{
    private static readonly string[] ExpectedReprints =
    {
        "WON_003","WON_009","WON_010","WON_011","WON_012","WON_018","WON_021","WON_022","WON_023","WON_024","WON_025",
        "WON_029","WON_031","WON_033","WON_035","WON_036","WON_037","WON_038","WON_045","WON_046","WON_048","WON_049",
        "WON_056","WON_057","WON_058","WON_061","WON_062","WON_063","WON_067","WON_070","WON_071","WON_073","WON_075",
        "WON_076","WON_081","WON_082","WON_083","WON_084","WON_085","WON_086","WON_093","WON_095","WON_096","WON_097",
        "WON_098","WON_099","WON_100","WON_105","WON_108","WON_110","WON_111","WON_114","WON_117","WON_118","WON_124",
        "WON_125","WON_127","WON_128","WON_130","WON_131","WON_133","WON_134","WON_135","WON_136","WON_137","WON_141",
        "WON_162","WON_300","WON_302","WON_303","WON_304","WON_305","WON_306","WON_307","WON_308","WON_309","WON_310",
        "WON_311","WON_312","WON_313","WON_314","WON_315","WON_316","WON_317","WON_318","WON_320","WON_321","WON_322",
        "WON_323","WON_324","WON_325","WON_326","WON_328","WON_329","WON_330","WON_331","WON_332","WON_333","WON_334",
        "WON_335","WON_336","WON_337","WON_338","WON_339","WON_340","WON_341","WON_342","WON_344","WON_347","WON_350",
        "WON_351","WON_357","WON_365","WON_366"
    };

    private static readonly string[] ExpectedUniques =
    {
        "WON_013","WON_014","WON_015","WON_026","WON_027","WON_028","WON_039","WON_040","WON_041","WON_051","WON_052",
        "WON_053","WON_064","WON_065","WON_066","WON_077","WON_078","WON_079","WON_090","WON_092h","WON_103","WON_104",
        "WON_115","WON_116","WON_138","WON_139","WON_140","WON_142","WON_143","WON_144","WON_146","WON_345"
    };

    private static void Ok(bool cond, string msg) => Core2026Proof.Check(cond, msg);

    [GroupProof("wild-wonders")]
    internal static void Run()
    {
        VerifyCatalogAndQuarantine();
        TestKeyReprints();
        TestDruidHunterUniques();
        TestMageUniques();
        TestPaladinUniques();
        TestPriestRogueUniques();
        TestShamanWarlockWarriorUniques();
        TestNeutralUniques();
        TestInfiniteAmalgamRegression();
        TestCloneAndSnapshot();
        TestAstraReviewRegressions();
        int total = ExpectedReprints.Length + ExpectedUniques.Length;
        Console.WriteLine($"PASS wild-wonders: {total} collectible cards (114 reprints + 32 uniques; WON_091 via WondersTotemCards) + WON_143 5-keyword regression + clone/snapshot");
    }

    private static Game Fixture(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, List<Card> deck1 = null, List<Card> deck2 = null)
    {
        var g = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = p1, Player2HeroClass = p2, History = true, Logging = true,
            Player1Deck = deck1 ?? Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = deck2 ?? Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild
        });
        g.StartGame();
        foreach (var p in new[] { g.Player1, g.Player2 })
        {
            foreach (var h in p.HandZone.ToArray()) { p.HandZone.Remove(h); p.SetasideZone.Add(h); }
            p.BaseMana = 10;
        }
        return g;
    }

    private static IPlayable PlayCard(Game g, Controller p, IPlayable card, ICharacter target = null, int boardPos = -1, int chooseOne = 0)
    {
        p.UsedMana = 0;
        g.AuraUpdate();
        Ok(g.Process(PlayCardTask.Any(p, card, target, boardPos, chooseOne)), $"play {card.Card.Id} accepted");
        return card;
    }

    private static Minion PutMinion(Controller p, string id)
    {
        var m = (Minion)Entity.FromCard(p, Cards.FromId(id));
        Generic.SummonEntry(p.Game, m, -1, p.Hero);
        p.Game.AuraUpdate();
        return m;
    }

    private static void ClearDeck(Controller p, params string[] ids)
    {
        foreach (var c in p.DeckZone.ToArray()) { p.DeckZone.Remove(c); p.SetasideZone.Add(c); }
        foreach (var id in ids) Entity.FromCard(p, Cards.FromId(id), null, p.DeckZone);
    }

    private static void VerifyCatalogAndQuarantine()
    {
        Ok(ExpectedReprints.Length == 114, "114 verified reprints");
        Ok(ExpectedUniques.Length == 32, "32 verified uniques");
        foreach (string id in ExpectedReprints.Concat(ExpectedUniques))
        {
            var card = Cards.FromId(id);
            Ok(card != null && card.Implemented, $"{id} is registered and Implemented");
        }
        Ok(Cards.FromId("WON_091").Implemented, "WON_091 is implemented via WondersTotemCards");
        Ok(Cards.FromId("WON_365").SpellPower == 2, "WON_365 Street Trickster has Spell Damage +2");
        Ok(Cards.FromId("WON_057").ConsumesHistory, "WON_057 Onyx Bishop ConsumesHistory");
        Ok(Cards.FromId("WON_011").ConsumesHistory, "WON_011 Malorne ConsumesHistory");
        Ok(ChooseOneOptions.Resolve(Cards.FromId("WON_302")).Length == 2, "WON_302 Mire Keeper Choose One resolves 2 options");
        Ok(ChooseOneOptions.Resolve(Cards.FromId("WON_014")).Select(c => c.Id).SequenceEqual(new[] { "WON_014s", "WON_014s2" }),
            "WON_014 Invigorate resolves Rejuvenate/Enliven");
    }

    private static void TestKeyReprints()
    {
        // WON_318 Poisoned Blade: Hero Power buffs attack instead of replacing weapon
        var g = Fixture(2, CardClass.ROGUE);
        var p = g.Player1;
        var blade = (Weapon)PlayCard(g, p, Add(p, "WON_318"));
        Ok(p.Hero.Weapon == blade && blade.AttackDamage == 1, "WON_318 equipped 1/3");
        Ok(g.Process(HeroPowerTask.Any(p)), "Rogue hero power accepted with WON_318");
        Ok(p.Hero.Weapon == blade && blade.AttackDamage == 2, "WON_318 kept weapon and gained +1 Attack");

        // WON_336 Hallazeal the Ascended: spells gain Lifesteal
        var g2 = Fixture(3, CardClass.SHAMAN);
        var p2 = g2.Player1;
        p2.Hero.Damage = 10;
        PutMinion(p2, "WON_336");
        var bolt = Add(p2, "CS2_029"); // Fireball 6 dmg
        PlayCard(g2, p2, bolt, g2.Player2.Hero);
        Ok(p2.Hero.Damage < 10, "WON_336 healed hero via spell Lifesteal");

        // WON_135 C'Thun + WON_010 / WON_111 / WON_134 PoweredUp + WON_144 Eyestalk of C'Thun
        var g3 = Fixture(4, CardClass.DRUID);
        var p3 = g3.Player1;
        ClearDeck(p3, "WON_144");
        var cthun = (Minion)Add(p3, "WON_135");
        var klaxxi = (Minion)Add(p3, "WON_010");
        PlayCard(g3, p3, Add(p3, "WON_304")); // Dark Arakkoa +4/+4 -> C'Thun 10/10
        g3.AuraUpdate();
        Ok(cthun.AttackDamage == 10 && cthun.BaseHealth == 10, "WON_135 C'Thun buffed to 10/10 by WON_304");
        Ok(PoweredUp.IsMet(klaxxi), "WON_010 Klaxxi Amber-Weaver powered up at 10 Attack");
        PlayCard(g3, p3, klaxxi);
        Ok(klaxxi.BaseHealth == 10, "WON_010 gained +5 Health");
        // Taunt ritual should NOT buff Eyestalk
        PlayCard(g3, p3, Add(p3, "WON_124")); // +1/+1 and Taunt -> C'Thun 11/11
        var eye = (Minion)Generic.Draw(p3);
        Ok(eye.Card.Id == "WON_144" && eye.AttackDamage == 6 && eye.BaseHealth == 6,
            $"WON_144 inherited +5/+5 from deck (got {eye.AttackDamage}/{eye.BaseHealth})");
        PlayCard(g3, p3, Add(p3, "WON_125")); // +3/+3 -> C'Thun 14/14, Eyestalk 9/9
        Ok(cthun.AttackDamage == 14 && eye.AttackDamage == 9 && eye.BaseHealth == 9,
            "WON_144 in hand mirrored RitualTask +3/+3");

        // WON_011 Malorne: dies, goes Dormant as WON_011, revives after 2 friendly Beasts die
        var g4 = Fixture(5, CardClass.DRUID);
        var p4 = g4.Player1;
        var malorne = PutMinion(p4, "WON_011");
        Kill(g4, malorne);
        var dormantMalorne = p4.BoardZone.FirstOrDefault(m => m.Card.Id == "WON_011");
        Ok(dormantMalorne != null && dormantMalorne.IsDormant, "WON_011 went Dormant as WON_011");
        for (int i = 0; i < 2; i++)
        {
            var b = PutMinion(p4, "CS2_172"); // Bloodfen Raptor (Beast)
            Kill(g4, b);
        }
        Ok(!dormantMalorne.IsDormant && dormantMalorne.Zone == p4.BoardZone, "WON_011 revived after 2 Beasts died");

        // WON_098 Silverware Golem: discarded summons WON_098
        var g5 = Fixture(6, CardClass.WARLOCK);
        var p5 = g5.Player1;
        var golem = Add(p5, "WON_098");
        Generic.DiscardBlock(p5, golem);
        Ok(p5.BoardZone.Any(m => m.Card.Id == "WON_098"), "WON_098 summoned itself on discard");

        // WON_033 Soot Spewer + WON_117 Hobart PoweredUp
        var g6 = Fixture(7, CardClass.MAGE);
        var p6 = g6.Player1;
        var soot = Add(p6, "WON_033");
        Ok(!PoweredUp.IsMet(soot), "WON_033 not powered up without Mech");
        PutMinion(p6, "GVG_013"); // Cogmaster? No, use Clockwork Gnome GVG_082
        foreach (var existing in p6.BoardZone.ToArray()) p6.BoardZone.Remove(existing);
        PutMinion(p6, "GVG_082");
        g6.AuraUpdate();
        Ok(PoweredUp.IsMet(soot), "WON_033 powered up with friendly Mech");

        var g7 = Fixture(8, CardClass.WARRIOR);
        var p7 = g7.Player1;
        var hobart = Add(p7, "WON_117");
        Ok(!PoweredUp.IsMet(hobart), "WON_117 not powered up without weapon");
        PlayCard(g7, p7, Add(p7, "CS2_106")); // Fiery War Axe
        g7.AuraUpdate();
        Ok(PoweredUp.IsMet(hobart), "WON_117 powered up with weapon");

        // WON_141 Menagerie Mug
        var g8 = Fixture(9, CardClass.MAGE);
        var p8 = g8.Player1;
        var b1 = PutMinion(p8, "GVG_082"); // Mech
        var b2 = PutMinion(p8, "CS2_172"); // Beast
        var b3 = PutMinion(p8, "CS2_168"); // Murloc
        PlayCard(g8, p8, Add(p8, "WON_141"));
        Ok(b1.AttackDamage == b1.Card.ATK + 1 && b2.AttackDamage == b2.Card.ATK + 1 && b3.AttackDamage == b3.Card.ATK + 1,
            "WON_141 buffed 3 different minion types +1/+1");
    }

    private static void TestDruidHunterUniques()
    {
        // WON_013 Rat Sensei
        var g = Fixture(10, CardClass.DRUID);
        var p = g.Player1;
        var rat = (Minion)PlayCard(g, p, Add(p, "WON_013"));
        Ok(p.HandZone.Count(c => c.Card.Id.StartsWith("WON_013t")) == 2, "WON_013 BC added 2 Turtles");
        Kill(g, rat);
        Ok(p.HandZone.Count(c => c.Card.Id.StartsWith("WON_013t")) == 4, "WON_013 DR added 2 more Turtles");

        // WON_014 Invigorate + WON_015 Cenarion Hold
        var g2 = Fixture(11, CardClass.DRUID);
        var p2 = g2.Player1;
        p2.BaseMana = 5;
        var hold = PlayCard(g2, p2, Add(p2, "WON_015"));
        g2.Process(new ActivateLocationTask(p2, hold));
        Ok(p2.ChooseBoth, "WON_015 enabled ChooseBoth");
        int handBefore = p2.HandZone.Count;
        PlayCard(g2, p2, Add(p2, "WON_014"));
        Ok(p2.BaseMana == 6 && p2.HandZone.Count == handBefore + 1, "WON_014 with WON_015 gained mana AND drew card");
        Ok(!p2.ChooseBoth, "WON_015e consumed after one Choose One card");

        // WON_026 Durnholde Imposter
        var g3 = Fixture(12, CardClass.HUNTER);
        var p3 = g3.Player1;
        var imp = Add(p3, "WON_026");
        g3.Process(EndTurnTask.Any(p3));
        g3.Process(EndTurnTask.Any(g3.Player2));
        var transformed = p3.HandZone.FirstOrDefault();
        Ok(transformed != null && transformed.Cost == 3 && transformed.Card.Id != "WON_026" && transformed[GameTag.POISONOUS] == 1,
            "WON_026 transformed into 3-Cost Poisonous minion");

        // WON_027 Time-Lost Raptor
        var g4 = Fixture(13, CardClass.HUNTER);
        var p4 = g4.Player1;
        var r1 = PlayCard(g4, p4, Add(p4, "WON_027"));
        Ok(p4.Choice != null, "WON_027 offered Adapt");
        g4.Process(ChooseTask.Pick(p4, p4.Choice.Choices[0]));
        Ok(p4.HandZone.Any(c => c.Card.Id == "WON_027"), "WON_027 Echo copy returned to hand");
        _ = r1;

        // WON_028 Trial of the Jormungars
        var g5 = Fixture(14, CardClass.HUNTER);
        var p5 = g5.Player1;
        ClearDeck(p5, "CS2_172", "CS2_169", "EX1_534"); // 2-cost Beast, 1-cost Beast, 6-cost Beast
        PlayCard(g5, p5, Add(p5, "WON_028"));
        Ok(p5.BoardZone.Count == 2 && p5.DeckZone.Count == 3, "WON_028 summoned copies of 2 low-cost Beasts without removing from deck");
    }

    private static void TestMageUniques()
    {
        // WON_039 Black Morass Imposter
        var g = Fixture(15, CardClass.MAGE);
        var p = g.Player1;
        Add(p, "WON_039");
        g.Process(EndTurnTask.Any(p));
        g.Process(EndTurnTask.Any(g.Player2));
        var t = p.HandZone.FirstOrDefault();
        Ok(t != null && t.Cost == 2 && t.Card.Id != "WON_039" && t[GameTag.SPELLPOWER] >= 1,
            "WON_039 transformed into 2-Cost Spell Damage +1 minion");

        // WON_040 Disco at the End of Time
        var g2 = Fixture(16, CardClass.MAGE);
        var p2 = g2.Player1;
        int expectedPastSecrets = Math.Min(5, OfflineCardPools.Candidates(g2, p2.HeroClass,
            new OfflinePoolFilter(PoolScope.Past, PoolClassMode.Any, type: CardType.SPELL, keyword: GameTag.SECRET),
            Cards.FromId("WON_040").AssetId, PoolDestination.Other, controller: p2)
            .GroupBy(x => x.Identity).Count());
        PlayCard(g2, p2, Add(p2, "WON_040"));
        Ok(expectedPastSecrets > 0 && p2.SecretZone.Count == expectedPastSecrets,
            $"WON_040 cast {expectedPastSecrets} past Secrets (got {p2.SecretZone.Count})");
        g2.Process(EndTurnTask.Any(p2));
        g2.Process(EndTurnTask.Any(g2.Player2));
        Ok(p2.SecretZone.Count == 0, "WON_040 destroyed Secrets at start of next turn");

        // WON_041 Chromie, Timehopper
        var g3 = Fixture(17, CardClass.MAGE);
        var p3 = g3.Player1;
        ClearDeck(p3);
        PlayCard(g3, p3, Add(p3, "WON_041"));
        Ok(p3.Choice != null && p3.Choice.Choices.Count == 4, "WON_041 offered 4 Historical Epochs");
        int pickId = p3.Choice.Choices[1]; // Battle for Mount Hyjal
        g3.Process(ChooseTask.Pick(p3, pickId));
        Ok(p3.DeckZone.Count == 3, "WON_041 shuffled 3 remaining Epochs into deck");
    }

    private static void TestPaladinUniques()
    {
        // WON_051 Timeless Blessing
        var g = Fixture(18, CardClass.PALADIN);
        var p = g.Player1;
        var handMinions = Enumerable.Range(0, 4).Select(_ => (Minion)Add(p, "CS2_182")).ToArray();
        PlayCard(g, p, Add(p, "WON_051"));
        var deltas = handMinions.Select(m => m.AttackDamage - m.Card.ATK).OrderBy(x => x).ToArray();
        Ok(deltas.SequenceEqual(new[] { 1, 2, 3, 4 }), $"WON_051 gave +1/+2/+3/+4 (got {string.Join(",", deltas)})");

        // WON_052 Bronze Dragonknight
        var g2 = Fixture(19, CardClass.PALADIN);
        var p2 = g2.Player1;
        var dk1 = Add(p2, "WON_052");
        Ok(!PoweredUp.IsMet(dk1), "WON_052 not powered up at 3 Attack");
        PlayCard(g2, p2, dk1);
        Ok(p2.BoardZone.Count(m => m.Card.Id == "WON_052") == 1, "WON_052 did not copy at 3 Attack");
        var dk2 = (Minion)Add(p2, "WON_052");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("WON_051e"), p2.Hero, dk2, 2, 2, 0);
        g2.AuraUpdate();
        Ok(PoweredUp.IsMet(dk2), "WON_052 powered up at 5 Attack");
        PlayCard(g2, p2, dk2);
        Ok(p2.BoardZone.Count(m => m.Card.Id == "WON_052") == 3, "WON_052 copied itself at 5 Attack");

        // WON_053 Runi + Future Locations
        var g3 = Fixture(20, CardClass.PALADIN);
        var p3 = g3.Player1;
        PlayCard(g3, p3, Add(p3, "WON_053"));
        Ok(p3.Choice != null && p3.Choice.Choices.Count == 3, "WON_053 offered 3 Future Locations");
        g3.Process(ChooseTask.Pick(p3, p3.Choice.Choices[0]));
        Ok(p3.HandZone.Count == 1 && p3.HandZone[0].Card.Id.StartsWith("WON_053t"), "WON_053 added chosen Location to hand");

        // Spot-check all 7 Future Locations activate cleanly
        foreach (string locId in new[] { "WON_053t", "WON_053t2", "WON_053t3", "WON_053t4", "WON_053t5", "WON_053t6", "WON_053t7" })
        {
            var gl = Fixture(21, CardClass.PALADIN);
            var pl = gl.Player1;
            var target = PutMinion(pl, "CS2_182");
            var loc = PlayCard(gl, pl, Add(pl, locId));
            var actTarget = locId is "WON_053t" or "WON_053t7" ? target : null;
            Ok(gl.Process(new ActivateLocationTask(pl, loc, actTarget)), $"{locId} activated cleanly");
        }
    }

    private static void TestPriestRogueUniques()
    {
        // WON_064 Shadow Word: Forbid + Corrupt -> WON_064ts
        var g = Fixture(22, CardClass.PRIEST);
        var p = g.Player1;
        var forbid = Add(p, "WON_064");
        var threeAtk = PutMinion(g.Player2, "CS2_172"); // 3/2
        var fourAtk = PutMinion(g.Player2, "CS2_182"); // 4/5
        Ok(!g.Process(PlayCardTask.Any(p, forbid, threeAtk)), "WON_064 rejected 3-Attack target");
        PlayCard(g, p, Add(p, "CS2_182")); // 4-cost > 2-cost corrupts
        Ok(forbid.Card.Id == "WON_064ts", "WON_064 corrupted into WON_064ts");
        var friendlyFour = PutMinion(p, "CS2_182");
        PlayCard(g, p, forbid);
        Ok(fourAtk.Zone != g.Player2.BoardZone && friendlyFour.Zone != p.BoardZone, "WON_064ts destroyed ALL 4-Attack minions");

        // WON_065 Ship's Chirurgeon
        var g2 = Fixture(23, CardClass.PRIEST);
        var p2 = g2.Player1;
        PutMinion(p2, "WON_065");
        var m = (Minion)PlayCard(g2, p2, Add(p2, "CS2_182"));
        Ok(m.BaseHealth == m.Card.Health + 1, "WON_065 gave summoned minion +1 Health");

        // WON_066 Murozond, Thief of Time
        var g3 = Fixture(24, CardClass.PRIEST);
        var p3 = g3.Player1;
        ClearDeck(p3, "CS2_182", "CS2_172"); // no duplicates
        var enemy = PutMinion(g3.Player2, "CS2_182");
        var muro = Add(p3, "WON_066");
        g3.AuraUpdate();
        Ok(PoweredUp.IsMet(muro), "WON_066 powered up on highlander deck");
        PlayCard(g3, p3, muro);
        Ok(p3.Choice != null && p3.Choice.Choices.Count == 3, "WON_066 offered Dragon Discover");
        int pickCost = g3.IdEntityDic[p3.Choice.Choices[0]].Card.Cost;
        g3.Process(ChooseTask.Pick(p3, p3.Choice.Choices[0]));
        Ok(enemy.Damage == pickCost || enemy.Zone != g3.Player2.BoardZone, "WON_066 dealt Dragon Cost damage to other minions");

        // WON_077 Mount Hyjal Imposter
        var g4 = Fixture(25, CardClass.ROGUE);
        var p4 = g4.Player1;
        Add(p4, "WON_077");
        g4.Process(EndTurnTask.Any(p4));
        g4.Process(EndTurnTask.Any(g4.Player2));
        var imp = p4.HandZone.FirstOrDefault() as Minion;
        Ok(imp != null && imp.Card.Cost == 4 && imp.Card.Id != "WON_077" && imp.HasStealth,
            $"WON_077 transformed into 4-Cost Stealth minion (got id={imp?.Card.Id} cost={imp?.Cost} cardCost={imp?.Card.Cost} hasStealth={imp?.HasStealth} enchs={string.Join(",", imp?.AppliedEnchantments?.Select(e => e.Card.Id) ?? Array.Empty<string>())})");

        // WON_078 Jade Telegram
        var g5 = Fixture(26, CardClass.ROGUE);
        var p5 = g5.Player1;
        Add(g5.Player2, "CS2_182"); Add(g5.Player2, "CS2_172");
        int oppDeckBefore = g5.Player2.DeckZone.Count;
        PlayCard(g5, p5, Add(p5, "WON_078"));
        Ok(p5.Choice != null && p5.Choice.Choices.Count == 2, "WON_078 showed opponent hand cards");
        g5.Process(ChooseTask.Pick(p5, p5.Choice.Choices[0]));
        Ok(g5.Player2.DeckZone.Count == oppDeckBefore + 1 && p5.BoardZone.Count == 1,
            "WON_078 shuffled enemy card and summoned Jade Golem");

        // WON_079 The Scarab Lord + Scarab Gong
        var g6 = Fixture(27, CardClass.ROGUE);
        var p6 = g6.Player1;
        PlayCard(g6, p6, Add(p6, "GAME_005")); // activate Combo
        var lord = (Minion)PlayCard(g6, p6, Add(p6, "WON_079"));
        var gong = g6.Player2.BoardZone.FirstOrDefault(x => x.Card.Id == "WON_079t");
        Ok(gong != null && lord.IsRush, "WON_079 summoned Gong and gained Rush on Combo");
        gong.TakeDamage(lord, 1);
        g6.DeathProcessingAndAuraUpdate();
        Ok(p6.BoardZone.Count == 7 && p6.BoardZone.Count(x => x.Card.Id == "WON_079t2") == 6,
            "WON_079t Scarab Gong filled enemy board with Scarabs");
    }

    private static void TestShamanWarlockWarriorUniques()
    {
        // WON_090 Pebbly Page
        var g = Fixture(28, CardClass.SHAMAN);
        var p = g.Player1;
        ClearDeck(p, "EX1_238"); // Lightning Bolt (Overload 1)
        PlayCard(g, p, Add(p, "WON_090"));
        var drawn = p.HandZone.FirstOrDefault();
        Ok(drawn != null && drawn.Card.Id == "EX1_238", "WON_090 drew Overload card");
        PlayCard(g, p, drawn, g.Player2.Hero);
        Ok(p.OverloadOwed == 0, "WON_090 prevented Overload this turn");
        g.Process(EndTurnTask.Any(p));
        g.Process(EndTurnTask.Any(g.Player2));
        Ok(p.OverloadLocked == 0 && (p.AppliedEnchantments?.Any(e => e.Card.Id == "WON_090e") != true),
            "WON_090e expired at end of turn");

        // WON_092h Al'Akir, the Winds of Time + WON_092p
        var g2 = Fixture(29, CardClass.SHAMAN);
        var p2 = g2.Player1;
        ClearDeck(p2, "CS2_173", "EX1_008", "CS2_179", "CFM_666"); // Charge, DS, Taunt, Windfury
        PlayCard(g2, p2, Add(p2, "WON_092h"));
        Ok(p2.Hero.Card.Id == "WON_092h" && p2.Hero.HeroPower.Card.Id == "WON_092p", "WON_092h swapped hero and hero power");
        Ok(p2.HandZone.Count == 4, $"WON_092h drew 4 keyword minions (got {p2.HandZone.Count})");
        Ok(g2.Process(HeroPowerTask.Any(p2)), "WON_092p used");
        Ok(p2.Hero[GameTag.DIVINE_SHIELD] == 1 && p2.Hero.AttackDamage == 2 && p2.Hero[GameTag.WINDFURY] > 0,
            "WON_092p granted Divine Shield, +2 Attack, Windfury");

        // WON_103 Chamber of Viscidus
        var g3 = Fixture(30, CardClass.WARLOCK);
        var p3 = g3.Player1;
        Add(p3, "CS2_182"); Add(p3, "CS2_172");
        var loc = PlayCard(g3, p3, Add(p3, "WON_103"));
        Ok(g3.Process(new ActivateLocationTask(p3, loc)), "WON_103 activated");
        Ok(p3.Choice != null && p3.Choice.Choices.Count == 2, "WON_103 offered hand cards to discard");
        g3.Process(ChooseTask.Pick(p3, p3.Choice.Choices[0]));
        Ok(p3.HandZone.Count == 3, "WON_103 discarded 1 and drew 2");

        // WON_104 Witch of the Arch-Thief
        var g4 = Fixture(31, CardClass.WARLOCK);
        var p4 = g4.Player1;
        for (int i = 0; i < 4; i++) PutMinion(g4.Player2, "CS2_182");
        PlayCard(g4, p4, Add(p4, "WON_104"));
        Ok(p4.BoardZone.Count == 4 && p4.BoardZone.Count(m => m.Card.Id == "CS2_065") == 3,
            $"WON_104 summoned 3 Voidwalkers to match opponent 4 minions (got {p4.BoardZone.Count})");

        // WON_115 Blast from the Past
        var g5 = Fixture(32, CardClass.WARRIOR);
        var p5 = g5.Player1;
        int oppDeckBefore = g5.Player2.DeckZone.Count;
        PlayCard(g5, p5, Add(p5, "WON_115"));
        Ok(p5.HandZone.Count(c => c.Card.Id.StartsWith("PART_")) == 2, "WON_115 added 2 Spare Parts");
        Ok(p5.BoardZone.Count(m => m.Card.Id == "GVG_110t") == 2, "WON_115 summoned 2 Boom Bots");
        Ok(g5.Player2.DeckZone.Count == oppDeckBefore + 1 && g5.Player2.DeckZone.Any(c => c.Card.Id == "BOT_511t"),
            "WON_115 shuffled Bomb into opponent deck");

        // WON_116 Ivory Rook
        var g6 = Fixture(33, CardClass.WARRIOR);
        var p6 = g6.Player1;
        PlayCard(g6, p6, Add(p6, "WON_116"));
        Ok(p6.Choice != null && p6.Choice.Choices.Count == 3, "WON_116 offered 3 Taunt minions");
        int tauntCost = g6.IdEntityDic[p6.Choice.Choices[0]].Card.Cost;
        g6.Process(ChooseTask.Pick(p6, p6.Choice.Choices[0]));
        Ok(p6.Hero.Armor == tauntCost, $"WON_116 gained Armor equal to Taunt cost ({tauntCost})");
    }

    private static void TestNeutralUniques()
    {
        // WON_138 Shark Puncher
        var g = Fixture(34, CardClass.ROGUE);
        var p = g.Player1;
        var pirate = PutMinion(p, "CS2_146"); // Southsea Deckhand (Pirate)
        var puncher = PutMinion(p, "WON_138");
        Kill(g, puncher);
        Ok(pirate.AttackDamage == pirate.Card.ATK + 2 && pirate.BaseHealth == pirate.Card.Health + 2,
            "WON_138 gave friendly Pirate +2/+2");

        // WON_139 Timeline Accelerator
        var g2 = Fixture(35, CardClass.MAGE);
        var p2 = g2.Player1;
        ClearDeck(p2, "GVG_082"); // Clockwork Gnome (1-cost Mech)
        PlayCard(g2, p2, Add(p2, "WON_139"));
        var mech = p2.HandZone.FirstOrDefault();
        Ok(mech != null && mech.Card.Id == "GVG_082" && mech.Cost == 0, "WON_139 drew Mech and discounted by 2 (floor 0)");

        // WON_140 Future Emissary
        var g3 = Fixture(36, CardClass.MAGE);
        var p3 = g3.Player1;
        var dragon = (Minion)Add(p3, "NEW1_023"); // Faerie Dragon (Dragon)
        int origCost = dragon.Cost;
        PlayCard(g3, p3, Add(p3, "WON_140"));
        Ok(dragon.Cost == origCost - 1 && dragon.AttackDamage == dragon.Card.ATK + 1 && dragon.BaseHealth == dragon.Card.Health + 1,
            "WON_140 discounted Dragon by 1 and buffed +1/+1");

        // WON_142 Menagerie Jug
        var g4 = Fixture(37, CardClass.MAGE);
        var p4 = g4.Player1;
        var m1 = PutMinion(p4, "GVG_082");
        var m2 = PutMinion(p4, "CS2_172");
        var m3 = PutMinion(p4, "CS2_168");
        PlayCard(g4, p4, Add(p4, "WON_142"));
        Ok(m1.AttackDamage == m1.Card.ATK + 2 && m2.AttackDamage == m2.Card.ATK + 2 && m3.AttackDamage == m3.Card.ATK + 2,
            "WON_142 buffed 3 different minion types +2/+2");

        // WON_146 Soridormi
        var g5 = Fixture(38, CardClass.MAGE);
        var p5 = g5.Player1;
        var drg = Add(p5, "CS2_186"); // Wait, use Ysera EX1_572 (9-cost Dragon)
        p5.HandZone.Remove(drg);
        drg = Add(p5, "EX1_572");
        var sori = (Minion)PlayCard(g5, p5, Add(p5, "WON_146"));
        Ok(sori.IsDormant, "WON_146 entered play Dormant");
        g5.Process(EndTurnTask.Any(p5)); g5.Process(EndTurnTask.Any(g5.Player2));
        Ok(sori.IsDormant, "WON_146 still Dormant after 1 turn");
        g5.Process(EndTurnTask.Any(p5)); g5.Process(EndTurnTask.Any(g5.Player2));
        Ok(!sori.IsDormant && drg.Cost == drg.Card.Cost - 4, $"WON_146 awakened and discounted Dragon by 4 (cost={drg.Cost})");

        // WON_345 Valstann Staghelm
        var g6 = Fixture(39, CardClass.MAGE);
        var p6 = g6.Player1;
        ClearDeck(p6, "CS2_179"); // Sen'jin Shieldmasta (Taunt)
        var val = PutMinion(p6, "WON_345");
        Kill(g6, val);
        Ok(p6.BoardZone.Any(m => m.Card.Id == "CS2_179") && p6.DeckZone.Count == 0,
            "WON_345 Deathrattle summoned Taunt minion from deck");
    }

    /// <summary>Mandatory regression: WON_143 Infinite Amalgam triggers all 5 keywords cleanly.</summary>
    private static void TestInfiniteAmalgamRegression()
    {
        var g = Fixture(40, CardClass.MAGE);
        var p = g.Player1;
        var amalgam = PutMinion(p, "WON_143");
        Ok(amalgam.Card.IsRace(Race.BEAST) && amalgam.Card.IsRace(Race.DRAGON), "WON_143 is ALL tribe");
        int count = p.BoardZone.Count;

        // 1. Inspire
        Ok(g.Process(HeroPowerTask.Any(p, g.Player2.Hero)), "WON_143 Inspire hero power");
        Ok(p.BoardZone.Count == count + 1, "WON_143 Inspire summoned 1-Cost minion");
        count = p.BoardZone.Count;

        // 2. Spellburst (fires once only)
        PlayCard(g, p, Add(p, "GAME_005"));
        Ok(p.BoardZone.Count == count + 1, "WON_143 Spellburst summoned 1-Cost minion");
        count = p.BoardZone.Count;
        PlayCard(g, p, Add(p, "GAME_005"));
        Ok(p.BoardZone.Count == count, "WON_143 Spellburst did NOT fire a second time");

        // 3. Frenzy (fires once only when surviving positive damage)
        amalgam.TakeDamage(g.Player2.Hero, 1);
        g.DeathProcessingAndAuraUpdate();
        Ok(p.BoardZone.Count == count + 1, "WON_143 Frenzy summoned 1-Cost minion");
        count = p.BoardZone.Count;
        amalgam.TakeDamage(g.Player2.Hero, 1);
        g.DeathProcessingAndAuraUpdate();
        Ok(p.BoardZone.Count == count, "WON_143 Frenzy did NOT fire a second time");

        // 4. Honorable Kill (exact lethal on own turn: 2 dmg to 2 HP target)
        var exactVictim = PutMinion(g.Player2, "CS2_172"); // 3/2
        exactVictim.TakeDamage(amalgam, 2);
        g.DeathProcessingAndAuraUpdate();
        Ok(p.BoardZone.Count == count + 1, "WON_143 Honorable Kill summoned 1-Cost minion");
        count = p.BoardZone.Count;

        // 5. Overkill (excess lethal on own turn: 2 dmg to 1 HP target)
        var overkillVictim = PutMinion(g.Player2, "CS2_168"); // 2/1
        overkillVictim.TakeDamage(amalgam, 2);
        g.DeathProcessingAndAuraUpdate();
        Ok(p.BoardZone.Count == count + 1, "WON_143 Overkill summoned 1-Cost minion");
        Ok(p.BoardZone.Where(m => m != amalgam).All(m => m.Card.Cost == 1), "WON_143 summoned only 1-Cost minions");
    }

    private static void TestCloneAndSnapshot()
    {
        var g = Fixture(41, CardClass.MAGE);
        var p = g.Player1;
        PutMinion(p, "WON_143");
        PlayCard(g, p, Add(p, "WON_146")); // Dormant Soridormi
        PlayCard(g, p, Add(p, "WON_040")); // Past secrets + WON_040e controllers
        var clone = g.CloneExact();
        Ok(clone.Player1.BoardZone.Count == g.Player1.BoardZone.Count, "CloneExact preserved board count");
        Ok(clone.Player1.SecretZone.Count == g.Player1.SecretZone.Count, "CloneExact preserved secrets");
        Ok(clone.Player1.BoardZone.Any(m => m.Card.Id == "WON_146" && m.IsDormant), "CloneExact preserved Dormant WON_146");
        byte[] bytes = g.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        Ok(restored.Player1.BoardZone.Count == g.Player1.BoardZone.Count, "Snapshot round-trip preserved board count");
        Ok(restored.Player1.SecretZone.Count == g.Player1.SecretZone.Count, "Snapshot round-trip preserved secrets");
        Ok(restored.Player1.BoardZone.Any(m => m.Card.Id == "WON_146" && m.IsDormant), "Snapshot round-trip preserved Dormant WON_146");
    }

    private static void TestAstraReviewRegressions()
    {
        // #1: WON_040 & WON_053t4 Secrets actually activate triggers before expiry.
        var g1 = Fixture(101, CardClass.MAGE, CardClass.MAGE);
        var p1 = g1.Player1;
        PlayCard(g1, p1, Add(p1, "WON_040"));
        Ok(p1.SecretZone.Count == 3, "fix1: WON_040 placed 3 past secrets");
        Ok(p1.SecretZone.All(sec => sec.Power?.Trigger != null && !p1.SetasideZone.Contains(sec)),
            "fix1: WON_040 secrets have triggers and are not duplicated in SetasideZone");
        int secretsBeforeOpp = p1.SecretZone.Count;
        // Pass to opponent and trigger Mirror Entity (EX1_294) with a minion, Duplicate (FP1_018) with a kill, and Mana Bind (UNG_024) with a spell.
        End(g1);
        var oppMinion = (Minion)PlayCard(g1, g1.Player2, Add(g1.Player2, "CS2_182"));
        PlayCard(g1, g1.Player2, Add(g1.Player2, "CS2_029"), p1.Hero); // Fireball -> Mana Bind
        var ownDummy = PutMinion(p1, "CS2_172");
        Kill(g1, ownDummy); // Friendly death -> Duplicate
        _ = oppMinion;
        Ok(p1.SecretZone.Count < secretsBeforeOpp,
            $"fix1: at least one WON_040 Secret actually fired on opponent's turn (before={secretsBeforeOpp}, after={p1.SecretZone.Count})");
        End(g1);
        Ok(p1.SecretZone.Count == 0, "fix1: remaining WON_040 secrets destroyed at start of next turn");

        var g1b = Fixture(102, CardClass.PALADIN, CardClass.MAGE);
        var p1b = g1b.Player1;
        var nighthold = PlayCard(g1b, p1b, Add(p1b, "WON_053t4"));
        Ok(g1b.Process(new ActivateLocationTask(p1b, nighthold)), "fix1: WON_053t4 activated");
        Ok(p1b.SecretZone.Count > 0 && p1b.SecretZone.All(sec => sec.Power?.Trigger != null && !p1b.SetasideZone.Contains(sec)),
            "fix1: WON_053t4 placed active Paladin secrets not duplicated in SetasideZone");
        int palBefore = p1b.SecretZone.Count;
        var p1bDummy = PutMinion(p1b, "CS2_182");
        End(g1b);
        var oppPlayed = PlayCard(g1b, g1b.Player2, Add(g1b.Player2, "CS2_182"));
        var attacker = PutMinion(g1b.Player2, "CS2_182");
        attacker.IsExhausted = false;
        Attack(g1b, attacker, p1b.Hero);
        Kill(g1b, p1bDummy);
        PlayCard(g1b, g1b.Player2, Add(g1b.Player2, "CS2_029"), p1b.Hero);
        _ = oppPlayed;
        Ok(p1b.SecretZone.Count < palBefore,
            $"fix1: at least one WON_053t4 Paladin Secret actually fired and was consumed (before={palBefore}, after={p1b.SecretZone.Count})");

        // #2: WON_014s Invigorate grants an EMPTY Mana Crystal (uses ChangeManaCrystal).
        var g2 = Fixture(103, CardClass.DRUID);
        var p2 = g2.Player1;
        p2.BaseMana = 5;
        p2.UsedMana = 0;
        g2.AuraUpdate();
        Ok(g2.Process(PlayCardTask.Any(p2, Add(p2, "WON_014"), chooseOne: 1)), "fix2: play WON_014 Rejuvenate");
        Ok(p2.BaseMana == 6 && p2.RemainingMana == 3,
            $"fix2: WON_014s granted empty Mana Crystal (base={p2.BaseMana}, remaining={p2.RemainingMana})");

        // #3: WON_144 Eyestalk drawn then played does NOT double-apply C'Thun bonuses, and mirrors Blade of C'Thun.
        var g3 = Fixture(104, CardClass.DRUID);
        var p3 = g3.Player1;
        ClearDeck(p3, "WON_144");
        PlayCard(g3, p3, Add(p3, "WON_304")); // +4/+4
        var eye = (Minion)Generic.Draw(p3);
        Ok(eye.AttackDamage == 5 && eye.BaseHealth == 5,
            $"fix3: Eyestalk drawn with +4/+4 (got {eye.AttackDamage}/{eye.BaseHealth})");
        PlayCard(g3, p3, eye);
        Ok(eye.Zone == p3.BoardZone && eye.AttackDamage == 5 && eye.BaseHealth == 5,
            $"fix3: Eyestalk played without double-applying (got {eye.AttackDamage}/{eye.BaseHealth})");
        PlayCard(g3, p3, Add(p3, "WON_125")); // +3/+3
        Ok(eye.AttackDamage == 8 && eye.BaseHealth == 8,
            $"fix3: Eyestalk mirrored +3/+3 on board (got {eye.AttackDamage}/{eye.BaseHealth})");
        var bladeVictim = PutMinion(g3.Player2, "CS2_182"); // 4/5
        PlayCard(g3, p3, Add(p3, "WON_075"), bladeVictim); // Blade of C'Thun +4/+5
        Ok(eye.AttackDamage == 12 && eye.BaseHealth == 13,
            $"fix3: Eyestalk mirrored asymmetric Blade of C'Thun +4/+5 (got {eye.AttackDamage}/{eye.BaseHealth})");

        // #4: Pebbly Page, Al'Akir, Timeline Accelerator use Generic.Draw (triggers draw counters & burn).
        var g4 = Fixture(105, CardClass.SHAMAN);
        var p4 = g4.Player1;
        ClearDeck(p4, "EX1_238");
        int drawsBefore = p4.NumCardsDrawnThisTurn;
        PlayCard(g4, p4, Add(p4, "WON_090"));
        Ok(p4.NumCardsDrawnThisTurn == drawsBefore + 1, "fix4: WON_090 incremented draw counter");

        var g4b = Fixture(106, CardClass.SHAMAN);
        var p4b = g4b.Player1;
        ClearDeck(p4b, "CS2_173", "EX1_008", "CS2_179", "CFM_666");
        int drawsBeforeAl = p4b.NumCardsDrawnThisTurn;
        PlayCard(g4b, p4b, Add(p4b, "WON_092h"));
        Ok(p4b.NumCardsDrawnThisTurn == drawsBeforeAl + 4, "fix4: WON_092h incremented draw counter by 4");

        var g4c = Fixture(107, CardClass.MAGE);
        var p4c = g4c.Player1;
        ClearDeck(p4c, "GVG_082");
        int drawsBeforeAcc = p4c.NumCardsDrawnThisTurn;
        var accHand = Add(p4c, "WON_139");
        PlayCard(g4c, p4c, accHand);
        Ok(p4c.NumCardsDrawnThisTurn == drawsBeforeAcc + 1, "fix4: WON_139 incremented draw counter");

        var g4d = Fixture(116, CardClass.MAGE);
        var p4d = g4d.Player1;
        ClearDeck(p4d, "GVG_082");
        var accBoard = PutMinion(p4d, "WON_139");
        for (int i = 0; i < 10; i++) Add(p4d, "CS2_182");
        accBoard.Card.Power.PowerTask.Process(g4d, p4d, accBoard, null, null);
        var burnedMech = p4d.GraveyardZone.FirstOrDefault(x => x.Card.Id == "GVG_082");
        Ok(burnedMech != null && burnedMech.Cost == burnedMech.Card.Cost,
            "fix4: WON_139 burned Mech on full hand without applying stray discount");

        // #5: Chromie, Jade Telegram, Blast from the Past fire shuffle listeners (Augmented Elekk BOT_559).
        var g5 = Fixture(108, CardClass.MAGE);
        var p5 = g5.Player1;
        ClearDeck(p5);
        PutMinion(p5, "BOT_559"); // Augmented Elekk
        PlayCard(g5, p5, Add(p5, "WON_041"));
        g5.Process(ChooseTask.Pick(p5, p5.Choice.Choices[0]));
        Ok(p5.DeckZone.Count == 6, $"fix5: Chromie + Elekk shuffled 6 Epochs (got {p5.DeckZone.Count})");

        var g5b = Fixture(109, CardClass.ROGUE);
        var p5b = g5b.Player1;
        ClearDeck(p5b);
        ClearDeck(g5b.Player2);
        PutMinion(p5b, "BOT_559");
        Add(g5b.Player2, "CS2_182");
        PlayCard(g5b, p5b, Add(p5b, "WON_078"));
        g5b.Process(ChooseTask.Pick(p5b, p5b.Choice.Choices[0]));
        Ok(g5b.Player2.DeckZone.Count == 1 && p5b.DeckZone.Count == 1 && g5b.HistoryFacts.Query.Shuffles().Any(),
            $"fix5: Jade Telegram fired ShuffleIntoDeck + Elekk (oppDeck={g5b.Player2.DeckZone.Count}, ownDeck={p5b.DeckZone.Count})");

        var g5c = Fixture(110, CardClass.WARRIOR);
        var p5c = g5c.Player1;
        ClearDeck(p5c);
        ClearDeck(g5c.Player2);
        PutMinion(p5c, "BOT_559");
        PlayCard(g5c, p5c, Add(p5c, "WON_115"));
        Ok(g5c.Player2.DeckZone.Count(c => c.Card.Id == "BOT_511t") == 1
            && p5c.DeckZone.Count(c => c.Card.Id == "BOT_511t") == 1
            && g5c.HistoryFacts.Query.Shuffles().Any(),
            $"fix5: Blast from the Past fired ShuffleIntoDeck + Elekk (oppBombs={g5c.Player2.DeckZone.Count(c => c.Card.Id == "BOT_511t")}, ownBombs={p5c.DeckZone.Count(c => c.Card.Id == "BOT_511t")})");

        // #6: Copied Malorne Deathrattle preserves originating printing (GVG_035 vs WON_011) with Dormant definition.
        var g6 = Fixture(111, CardClass.ROGUE);
        var p6 = g6.Player1;
        var gvgMal = PutMinion(p6, "GVG_035");
        var copier1 = (Minion)PlayCard(g6, p6, Add(p6, "LOE_019"), gvgMal); // Unearthed Raptor copies Malorne DR
        Kill(g6, copier1);
        Ok(p6.BoardZone.Count(m => m.Card.Id == "GVG_035" && m.IsDormant) == 1,
            "fix6: Unearthed Raptor copying GVG_035 Deathrattle summoned Dormant GVG_035");

        var g6b = Fixture(112, CardClass.ROGUE);
        var p6b = g6b.Player1;
        var wonMal = PutMinion(p6b, "WON_011");
        var copier2 = (Minion)PlayCard(g6b, p6b, Add(p6b, "LOE_019"), wonMal);
        Kill(g6b, copier2);
        Ok(p6b.BoardZone.Count(m => m.Card.Id == "WON_011" && m.IsDormant) == 1,
            "fix6: Unearthed Raptor copying WON_011 Deathrattle summoned Dormant WON_011");

        // #7: Doomcaller (OG_255) ignores discarded C'Thun and restores the genuinely dead printing (WON_135).
        var g7neg = Fixture(117, CardClass.DRUID);
        var p7neg = g7neg.Player1;
        ClearDeck(p7neg);
        Generic.DiscardBlock(p7neg, Add(p7neg, "WON_135"));
        PlayCard(g7neg, p7neg, Add(p7neg, "OG_255"));
        Ok(!p7neg.DeckZone.Any(c => c.Card.Id == "WON_135" || c.Card.Id == "OG_280"),
            "fix7: Doomcaller ignored discarded WON_135");

        var g7 = Fixture(113, CardClass.DRUID);
        var p7 = g7.Player1;
        ClearDeck(p7);
        var deadCthun = PutMinion(p7, "WON_135");
        Kill(g7, deadCthun);
        Generic.DiscardBlock(p7, Add(p7, "OG_280")); // decoy discarded after genuine death
        PlayCard(g7, p7, Add(p7, "OG_255")); // Doomcaller
        Ok(p7.DeckZone.Any(c => c.Card.Id == "WON_135") && !p7.DeckZone.Any(c => c.Card.Id == "OG_280"),
            "fix7: Doomcaller resurrected genuinely dead WON_135 printing (ignoring discarded OG_280)");

        // #8: Trial of the Jormungars (WON_028) preserves deck enchantments via Generic.Copy.
        var g8 = Fixture(114, CardClass.HUNTER);
        var p8 = g8.Player1;
        ClearDeck(p8);
        var buffedBeast = (Minion)Entity.FromCard(p8, Cards.FromId("CS2_172"), null, p8.DeckZone); // 3/2 Beast
        Generic.AddEnchantmentBlock(g8, Cards.FromId("WON_051e"), p8.Hero, buffedBeast, 3, 3, 0);
        PlayCard(g8, p8, Add(p8, "WON_028"));
        var summonedCopy = p8.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_172");
        Ok(summonedCopy != null && summonedCopy.AttackDamage == 6 && summonedCopy.BaseHealth == 5,
            $"fix8: WON_028 preserved deck +3/+3 buff (got {summonedCopy?.AttackDamage}/{summonedCopy?.BaseHealth})");

        // #9: WON_076 -> WON_076t -> WON_076 printing chain.
        var g9 = Fixture(115, CardClass.ROGUE);
        var p9 = g9.Player1;
        var anub = PutMinion(p9, "WON_076");
        Kill(g9, anub);
        var nerubian = p9.BoardZone.FirstOrDefault(m => m.Card.Id == "WON_076t");
        Ok(nerubian != null, "fix9: WON_076 Deathrattle summoned WON_076t");
        Kill(g9, nerubian);
        Ok(p9.BoardZone.Any(m => m.Card.Id == "WON_076"), "fix9: WON_076t Deathrattle summoned WON_076");
    }
}
