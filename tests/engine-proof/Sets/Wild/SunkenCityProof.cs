using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

internal static class SunkenCityProof
{
    private static readonly string[] AllImplementedCollectible =
    {
        // Throne of the Tides (29 new + 2 pre-existing TID_703, TID_714 = 31 total)
        "TID_000", "TID_001", "TID_002", "TID_003", "TID_004", "TID_005",
        "TID_074", "TID_075", "TID_077", "TID_078", "TID_080", "TID_085",
        "TID_098", "TID_099", "TID_700", "TID_703", "TID_704", "TID_706",
        "TID_707", "TID_708", "TID_709", "TID_710", "TID_713", "TID_714",
        "TID_715", "TID_716", "TID_717", "TID_718", "TID_719", "TID_744",
        "TID_920", "TID_931", "TID_949",
        // Voyage to the Sunken City (124 collectible)
        "TSC_001", "TSC_002", "TSC_006", "TSC_007", "TSC_013", "TSC_017",
        "TSC_020", "TSC_023", "TSC_032", "TSC_034", "TSC_039", "TSC_052",
        "TSC_053", "TSC_054", "TSC_055", "TSC_056", "TSC_057", "TSC_058",
        "TSC_060", "TSC_061", "TSC_064", "TSC_065", "TSC_067", "TSC_069",
        "TSC_070", "TSC_071", "TSC_072", "TSC_073", "TSC_074", "TSC_076",
        "TSC_079", "TSC_083", "TSC_085", "TSC_086", "TSC_087", "TSC_209",
        "TSC_210", "TSC_211", "TSC_212", "TSC_213", "TSC_215", "TSC_217",
        "TSC_218", "TSC_608", "TSC_609", "TSC_610", "TSC_614", "TSC_620",
        "TSC_630", "TSC_631", "TSC_632", "TSC_633", "TSC_635", "TSC_637",
        "TSC_638", "TSC_640", "TSC_641", "TSC_642", "TSC_643", "TSC_644",
        "TSC_645", "TSC_646", "TSC_647", "TSC_648", "TSC_649", "TSC_650",
        "TSC_651", "TSC_652", "TSC_653", "TSC_654", "TSC_657", "TSC_658",
        "TSC_659", "TSC_702", "TSC_753", "TSC_772", "TSC_775", "TSC_776",
        "TSC_823", "TSC_826", "TSC_827", "TSC_828", "TSC_829", "TSC_909",
        "TSC_911", "TSC_912", "TSC_913", "TSC_915", "TSC_916", "TSC_917",
        "TSC_919", "TSC_922", "TSC_923", "TSC_924", "TSC_925", "TSC_926",
        "TSC_927", "TSC_928", "TSC_929", "TSC_932", "TSC_933", "TSC_934",
        "TSC_935", "TSC_936", "TSC_938", "TSC_939", "TSC_940", "TSC_941",
        "TSC_942", "TSC_943", "TSC_944", "TSC_945", "TSC_946", "TSC_947",
        "TSC_948", "TSC_952", "TSC_955", "TSC_956", "TSC_957", "TSC_959",
        "TSC_960", "TSC_963",
    };

    [GroupProof("wild-sunken")]
    internal static void Run()
    {
        TestAllRegistered();
        TestThroneBasics();
        TestClownfishTwoMurlocs();
        TestNagaHistoryAndPoweredAim();
        TestLadyNazjarShifts();
        TestDredgeCards();
        TestColossalAndFaelin();
        TestOkaniCounter();
        TestSchoolTeacher();
        TestRadianceOfAzsharaAndUrchinSpines();
        TestAbyssalCursesAndZaqul();
        TestImmolateAndUlthokAndConstrictor();
        TestDormantDiversAndKelpkeeper();
        TestAzsharanSunkenCards();
        TestClassPayoffsAndAdaptiveCosts();
        TestQueenAzsharaAndHooktusk();
        TestEmergencyManeuversAndHolyMakiRoll();
        TestMiscPlayAndSnapshotRoundTrip();
        TestAstraReviewRegressions();
        Console.WriteLine($"PASS wild-sunken ({AllImplementedCollectible.Length} collectible cards verified)");
    }

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR,
        IEnumerable<string> d1 = null, IEnumerable<string> d2 = null)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            Player1Deck = (d1 ?? Enumerable.Repeat("CS2_182", 15)).Select(Cards.FromId).ToList(),
            Player2Deck = (d2 ?? Enumerable.Repeat("CS2_182", 15)).Select(Cards.FromId).ToList(),
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.TemporaryMana = 0;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.TemporaryMana = 0;
        game.Player2.UsedMana = 0;
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        while (game.Player2.HandZone.Count > 0) game.Player2.HandZone.Remove(0);
        return game;
    }

    private static IPlayable Hand(Controller c, string id) =>
        Entity.FromCard(c, Cards.FromId(id), null, c.HandZone);

    private static Minion Board(Controller c, string id) =>
        (Minion)Entity.FromCard(c, Cards.FromId(id), null, c.BoardZone);

    private static bool Play(Controller c, IPlayable card, ICharacter target = null, int boardPos = 0, int chooseOne = 0)
    {
        c.BaseMana = 10;
        c.UsedMana = 0;
        bool ok = Generic.PlayCard(c, card, target, boardPos, chooseOne, skipPrePhase: true);
        c.Game.DeathProcessingAndAuraUpdate();
        return ok;
    }

    private static bool PickChoiceId(Controller c, int choiceId)
    {
        var decisions = c.Game.GetPendingDecisions();
        if (decisions.Count > 0)
        {
            var d = decisions[0];
            bool ok = c.Game.TryAnswer(new DecisionAnswer(d.Id, d.ControllerId, new[] { choiceId }), out _);
            c.Game.DeathProcessingAndAuraUpdate();
            return ok;
        }
        bool ok2 = Generic.ChoicePick(c, c.Game, choiceId);
        c.Game.DeathProcessingAndAuraUpdate();
        return ok2;
    }

    private static bool PickFirstChoice(Controller c)
    {
        if (c.Choice == null || c.Choice.Choices.Count == 0) return false;
        return PickChoiceId(c, c.Choice.Choices[0]);
    }

    private static bool PickChoiceByCardId(Controller c, string cardId)
    {
        if (c.Choice == null) return false;
        int id = c.Choice.Choices.FirstOrDefault(cid => c.Game.IdEntityDic[cid].Card.Id == cardId);
        if (id == 0) return false;
        return PickChoiceId(c, id);
    }

    private static void TestAllRegistered()
    {
        Check(AllImplementedCollectible.Length == 155, $"expected 155 collectible IDs, got {AllImplementedCollectible.Length}");
        foreach (string id in AllImplementedCollectible)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, $"card {id} must exist and be Implemented=true");
        }
    }

    private static void TestThroneBasics()
    {
        // TID_000 Spirit of the Tides
        var g = NewGame();
        var spirit = Board(g.Player1, "TID_000");
        g.Player1.BaseMana = 5; g.Player1.UsedMana = 4; // 1 unspent
        EndTurn(g);
        Check(spirit.AttackDamage == 3 && spirit.BaseHealth == 4, "TID_000 gains +1/+2 with unspent mana");

        // TID_001 Moonbeam
        g = NewGame();
        var enemy = Board(g.Player2, "CS2_182");
        Check(Play(g.Player1, Hand(g.Player1, "TID_001"), enemy), "TID_001 plays");
        Check(enemy.Damage == 2, "TID_001 deals 1 damage twice");

        // TID_005 Command of Neptulon
        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TID_005")), "TID_005 plays");
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "TID_005t") == 2, "TID_005 summons two 5/4 Elementals");

        // TID_075 Shellshot
        g = NewGame();
        var e2 = Board(g.Player2, "CS2_200"); // 6/7
        Check(Play(g.Player1, Hand(g.Player1, "TID_075")), "TID_075 plays");
        Check(e2.Damage == 6, "TID_075 deals 3+2+1=6 damage");

        // TID_078 Shattershambler
        g = NewGame();
        var loot = Hand(g.Player1, "TSC_001"); // Naval Mine (2 mana DR)
        Check(Play(g.Player1, Hand(g.Player1, "TID_078")), "TID_078 plays");
        g.DeathProcessingAndAuraUpdate();
        Check(loot.Cost == 1, $"TID_078 discounts Deathrattle minion to 1 (got {loot.Cost})");
        int p2Hp = g.Player2.Hero.Health;
        Check(Play(g.Player1, loot), "discounted DR minion plays");
        Check(loot.Zone == g.Player1.GraveyardZone && g.Player2.Hero.Health == p2Hp - 4,
            "TID_078 immediately destroys DR minion and triggers DR");

        // TID_080 Inkveil Ambusher (attack boost + IMMUNE_WHILE_ATTACKING reversed post-combat; external Immune preserved)
        g = NewGame();
        var amb = Board(g.Player1, "TID_080");
        var big = Board(g.Player2, "CS2_182");
        Generic.ForcedAttack(g.Player1, amb, big);
        g.DeathProcessingAndAuraUpdate();
        Check(amb.Damage == 0 && big.Damage == 4, "TID_080 has +3 Atk and Immune while attacking");
        Check(amb.AttackDamage == 1 && !amb.IsImmune && amb[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            $"TID_080 reverses +3 Atk after combat while retaining native IMMUNE_WHILE_ATTACKING (atk={amb.AttackDamage}, immune={amb.IsImmune})");
        // External Immune granted independently must survive Inkveil's attack.
        amb.IsImmune = true;
        var big2 = Board(g.Player2, "CS2_200");
        Generic.ForcedAttack(g.Player1, amb, big2);
        g.DeathProcessingAndAuraUpdate();
        Check(amb.AttackDamage == 1 && amb.IsImmune && amb[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            $"TID_080 preserves independently granted Immune after attacking (atk={amb.AttackDamage}, immune={amb.IsImmune})");

        // TID_098 Myrmidon
        g = NewGame();
        var myrm = Board(g.Player1, "TID_098");
        int h0 = g.Player1.HandZone.Count;
        Check(Play(g.Player1, Hand(g.Player1, "TSC_215"), myrm), "cast buff spell on Myrmidon");
        Check(g.Player1.HandZone.Count == h0 + 1, "TID_098 draws on spell cast on it");

        // TID_704 Fossil Fanatic
        g = NewGame(p1: CardClass.DEMONHUNTER, d1: Enumerable.Repeat("CS2_182", 10).Append("TSC_058"));
        Entity.FromCard(g.Player1, Cards.FromId("TSC_058"), null, g.Player1.DeckZone);
        Board(g.Player1, "TID_704");
        g.Player1.Hero.AttackDamage = 2;
        Generic.ForcedAttack(g.Player1, g.Player1.Hero, g.Player2.Hero);
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "TSC_058"), "TID_704 draws Fel spell after hero attack");

        // TID_707 Submerged Spacerock
        g = NewGame();
        var rock = Board(g.Player1, "TID_707");
        rock.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.HandZone.Count >= 2 && g.Player1.HandZone.All(TemporaryRules.IsTemporary),
            $"TID_707 adds 2 Temporary Arcane Mage spells (got {g.Player1.HandZone.Count}: {string.Join(",", g.Player1.HandZone.Select(c => $"{c.Card.Id}:{TemporaryRules.IsTemporary(c)}"))})");

        // TID_708 Polymorph: Jellyfish
        g = NewGame();
        var polyT = Board(g.Player2, "CS2_182");
        Check(Play(g.Player1, Hand(g.Player1, "TID_708"), polyT), "TID_708 plays");
        Check(g.Player2.BoardZone.Any(m => m.Card.Id == "TID_708t"), "TID_708 transforms into Jellyfish");

        // TID_710 Snapdragon
        g = NewGame();
        var snapTarget = (Minion)Entity.FromCard(g.Player1, Cards.FromId("TID_710"), null, g.Player1.DeckZone);
        Check(Play(g.Player1, Hand(g.Player1, "TID_710")), "TID_710 plays");
        Check(snapTarget.AttackDamage == 4 && snapTarget.BaseHealth == 4, "TID_710 buffs Battlecry minions in deck +1/+1");

        // TID_713 Bubbler
        g = NewGame();
        var bub1 = Board(g.Player1, "TID_713");
        bub1.TakeDamage(g.Player2.Hero, 2); g.DeathProcessingAndAuraUpdate();
        Check(!bub1.IsDead && bub1.Zone == g.Player1.BoardZone, "TID_713 survives 2 damage");
        var bub2 = Board(g.Player1, "TID_713");
        bub2.TakeDamage(g.Player2.Hero, 1); g.DeathProcessingAndAuraUpdate();
        Check(bub2.IsDead || bub2.Zone != g.Player1.BoardZone, "TID_713 pops on exactly 1 damage");

        // TID_716 Tidal Revenant
        g = NewGame();
        int opp = g.Player2.Hero.Health;
        Check(Play(g.Player1, Hand(g.Player1, "TID_716"), g.Player2.Hero), "TID_716 plays");
        Check(g.Player2.Hero.Health == opp - 5 && g.Player1.Hero.Armor == 8, "TID_716 deals 5 and gains 8 armor");

        // TID_920 Drown
        g = NewGame();
        var drownTarget = Board(g.Player2, "CS2_200");
        int d1Count = g.Player1.DeckZone.Count;
        Check(Play(g.Player1, Hand(g.Player1, "TID_920"), drownTarget), "TID_920 plays");
        Check(g.Player1.DeckZone.Count == d1Count + 1 && g.Player1.DeckZone[0].Card.Id == "CS2_200",
            "TID_920 puts enemy minion on bottom of own deck");

        // TID_931 Jackpot!
        g = NewGame(p1: CardClass.ROGUE);
        Check(Play(g.Player1, Hand(g.Player1, "TID_931")), "TID_931 plays");
        Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 5),
            "TID_931 adds 2 random 5+ spells from other classes");

        // TID_949 Front Lines
        g = NewGame(d1: Enumerable.Repeat("CS2_182", 15), d2: Enumerable.Repeat("CS2_172", 15));
        Check(Play(g.Player1, Hand(g.Player1, "TID_949")), "TID_949 plays");
        Check(g.Player1.BoardZone.IsFull && g.Player2.BoardZone.IsFull, "TID_949 fills both boards");
    }

    private static void TestClownfishTwoMurlocs()
    {
        var g = NewGame();
        var m1 = Hand(g.Player1, "CS2_168"); // 1-mana Murloc Raider -> 0
        var m2 = Hand(g.Player1, "TSC_034"); // 5-mana Gorloc Ravager -> 3
        var m3 = Hand(g.Player1, "TSC_039"); // 2-mana Azsharan Scavenger -> 0 while buff active
        Check(Play(g.Player1, Hand(g.Player1, "TID_004")), "TID_004 plays");
        g.DeathProcessingAndAuraUpdate();
        Check(m1.Cost == 0 && m2.Cost == 3 && m3.Cost == 0, "Clownfish reduces Murlocs by 2 (not 4)");
        Check(Play(g.Player1, m1), "1st Murloc plays");
        Check(m2.Cost == 3 && m3.Cost == 0, "2nd Murloc still reduced by 2");
        Check(Play(g.Player1, m2), "2nd Murloc plays");
        Check(m3.Cost == 2, "3rd Murloc returns to full cost 2");
    }

    private static void TestNagaHistoryAndPoweredAim()
    {
        // Spell cast BEFORE drawing Baba Naga must NOT power it up!
        var g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero), "pre-draw Fireball");
        var baba = Hand(g.Player1, "TSC_017");
        Check(!PoweredUp.IsMet(baba) && PoweredAim.Dropped(baba), "TSC_017 not powered by pre-draw spell and drops aim");

        // Spell cast AFTER drawing Baba Naga DOES power it up!
        Check(Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero), "while-held Fireball");
        Check(PoweredUp.IsMet(baba) && !PoweredAim.Dropped(baba), "TSC_017 powered by while-held spell and aims");
        int hp = g.Player2.Hero.Health;
        Check(Play(g.Player1, baba, g.Player2.Hero), "TSC_017 plays targeted");
        Check(g.Player2.Hero.Health == hp - 3, "TSC_017 deals 3 damage");

        // Herald of Nature (TID_002) with Nature spell (TID_005 or TSC_651)
        g = NewGame();
        Board(g.Player1, "CS2_182");
        var herald = Hand(g.Player1, "TID_002");
        Check(!PoweredUp.IsMet(herald), "TID_002 unpowered initially");
        Play(g.Player1, Hand(g.Player1, "TID_005")); // Nature spell
        Check(PoweredUp.IsMet(herald), "TID_002 powered after Nature spell");
        Play(g.Player1, herald);
        Check(g.Player1.BoardZone.First(m => m.Card.Id == "CS2_182").AttackDamage == 5, "TID_002 buffs other minions +1/+1");

        // Herald of Light (TID_085), Herald of Chaos (TID_706), Herald of Shadows (TID_717)
        g = NewGame();
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 10);
        var hLight = Hand(g.Player1, "TID_085");
        var hChaos = Hand(g.Player1, "TID_706");
        var hShadow = Hand(g.Player1, "TID_717");
        Play(g.Player1, Hand(g.Player1, "TSC_952"), g.Player1.Hero); // Holy
        Play(g.Player1, Hand(g.Player1, "TSC_058"), g.Player2.Hero); // Fel
        Play(g.Player1, Hand(g.Player1, "TSC_956"), Board(g.Player2, "CS2_182")); // Shadow
        Check(PoweredUp.IsMet(hLight) && PoweredUp.IsMet(hChaos) && PoweredUp.IsMet(hShadow), "Heralds light up for matching schools");
        int healedBefore = g.Player1.Hero.Health;
        Play(g.Player1, hLight);
        Check(g.Player1.Hero.Health == healedBefore + 6, "TID_085 heals 6");
        Play(g.Player1, hChaos);
        Check(g.Player1.BoardZone.First(m => m.Card.Id == "TID_706")[GameTag.RUSH] == 1, "TID_706 gains Rush");
        var victim = Board(g.Player2, "CS2_200");
        Play(g.Player1, hShadow, victim);
        Check(victim.BaseHealth == 5 && g.Player1.BoardZone.First(m => m.Card.Id == "TID_717").BaseHealth == 4, "TID_717 steals 2 Health");

        // Played Naga while holding: Predation (TSC_058), Serpent Wig (TSC_215), Seaweed Strike (TSC_651), Naga's Pride (TSC_947), Gifts of Azshara (TSC_948), Barbed Nets (TSC_023)
        g = NewGame();
        var pred = Hand(g.Player1, "TSC_058");
        var wig = Hand(g.Player1, "TSC_215");
        var seaweed = Hand(g.Player1, "TSC_651");
        var pride = Hand(g.Player1, "TSC_947");
        var gifts = Hand(g.Player1, "TSC_948");
        var nets = Hand(g.Player1, "TSC_023");
        Play(g.Player1, Hand(g.Player1, "TSC_053")); // Rainbow Glowscale (Naga)
        g.DeathProcessingAndAuraUpdate();
        Check(pred.Cost == 0, $"TSC_058 costs 0 after playing Naga (got {pred.Cost})");
        Check(PoweredUp.IsMet(wig) && PoweredUp.IsMet(seaweed) && PoweredUp.IsMet(pride) && PoweredUp.IsMet(gifts) && PoweredUp.IsMet(nets),
            "All Naga-played-while-holding spells power up");
        Play(g.Player1, wig, g.Player1.BoardZone.First());
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "TSC_215"), "TSC_215 adds copy when Naga played while holding");
        Play(g.Player1, pride);
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "TSC_947t" && m.AttackDamage == 3 && m.BaseHealth == 3) == 2,
            "TSC_947 summons two 3/3 Lionfish");
        int drawBefore = g.Player1.HandZone.Count;
        Play(g.Player1, gifts);
        Check(g.Player1.HandZone.Count == drawBefore - 1 + 2, "TSC_948 draws 2 cards");
        Play(g.Player1, seaweed, Board(g.Player2, "CS2_182"));
        Check(g.Player1.Hero.AttackDamage == 4, "TSC_651 grants +4 hero Attack");

        // Barbed Nets second target
        var t1 = Board(g.Player2, "CS2_182");
        var t2 = Board(g.Player2, "CS2_200");
        Play(g.Player1, nets, t1);
        if (g.Player1.Choice != null) PickChoiceByCardId(g.Player1, "CS2_200");
        Check(t1.Damage >= 2, "TSC_023 hits first target");

        // 3-spell-while-holding: Ancient Krakenbane (TID_074), Slithering Deathscale (TSC_064), Handmaiden (TSC_212), Coilskar Commander (TSC_609), Commander Sivara (TSC_087)
        g = NewGame();
        var kraken = Hand(g.Player1, "TID_074");
        var scale = Hand(g.Player1, "TSC_064");
        var maid = Hand(g.Player1, "TSC_212");
        var coil = Hand(g.Player1, "TSC_609");
        var sivara = Hand(g.Player1, "TSC_087");
        var hedra = Hand(g.Player1, "TSC_658");
        var coiler = Hand(g.Player1, "TSC_643");
        var terror = Hand(g.Player1, "TSC_071");
        var crush = Hand(g.Player1, "TSC_826");
        for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
        Check(PoweredUp.IsMet(kraken) && PoweredUp.IsMet(scale) && PoweredUp.IsMet(maid) && PoweredUp.IsMet(coil)
            && PoweredUp.IsMet(sivara) && PoweredUp.IsMet(hedra) && PoweredUp.IsMet(coiler) && PoweredUp.IsMet(terror) && PoweredUp.IsMet(crush),
            "All spell-while-holding cards light up after 3 spells");
        Play(g.Player1, sivara);
        Check(g.Player1.HandZone.Count(c => c.Card.Id == "CS2_029") == 2, "TSC_087 fills remaining hand (2 of 3 when 8 cards held)");
        Play(g.Player1, coil);
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "TSC_609") == 3, "TSC_609 summons two copies");

        // Fresh hand with room for all 3 spells returned by Sivara
        g = NewGame();
        var sivara2 = Hand(g.Player1, "TSC_087");
        for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
        Play(g.Player1, sivara2);
        Check(g.Player1.HandZone.Count(c => c.Card.Id == "CS2_029") == 3, "TSC_087 returns all 3 cast spells when hand has room");
    }

    private static void TestLadyNazjarShifts()
    {
        var g = NewGame();
        var naz = Hand(g.Player1, "TID_709");
        Play(g.Player1, Hand(g.Player1, "CS2_023"), g.Player2.Hero); // Arcane Intellect? Use CS2_027 Mirror Image / TID_001 (Arcane)
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        var cur = g.Player1.HandZone.First(c => c.Card.Id.StartsWith("TID_709", StringComparison.Ordinal));
        Check(cur.Card.Id == "TID_709t", $"TID_709 shifts to Arcane form TID_709t (got {cur.Card.Id})");
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // Fire
        cur = g.Player1.HandZone.First(c => c.Card.Id.StartsWith("TID_709", StringComparison.Ordinal));
        Check(cur.Card.Id == "TID_709t2", $"TID_709 shifts to Fire form TID_709t2 (got {cur.Card.Id})");
        Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero); // Frostbolt
        cur = g.Player1.HandZone.First(c => c.Card.Id.StartsWith("TID_709", StringComparison.Ordinal));
        Check(cur.Card.Id == "TID_709t3", $"TID_709 shifts to Frost form TID_709t3 (got {cur.Card.Id})");
        Play(g.Player1, cur);
        Check(g.Player1.Hero.Armor == 8, "TID_709t3 grants 8 Armor");
    }

    private static void TestDredgeCards()
    {
        // Aquatic Form (TSC_654)
        var g = NewGame(d1: Enumerable.Repeat("CS2_182", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TSC_654")), "TSC_654 plays");
        Check(PickFirstChoice(g.Player1), "TSC_654 picks dredge offer");
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "CS2_182"), "TSC_654 draws affordable dredged card");

        // Illuminate (TSC_210)
        g = NewGame(d1: Enumerable.Repeat("CS2_029", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TSC_210")), "TSC_210 plays");
        Check(PickFirstChoice(g.Player1), "TSC_210 picks dredge offer");
        Check(g.Player1.DeckZone.Last().Cost == 1, "TSC_210 reduces dredged spell Cost by 3");

        // From the Depths (TSC_940)
        g = NewGame(d1: Enumerable.Repeat("CS2_182", 12));
        Check(Play(g.Player1, Hand(g.Player1, "TSC_940")), "TSC_940 plays");
        Check(PickFirstChoice(g.Player1), "TSC_940 picks dredge offer");
        Check(g.Player1.DeckZone.Last().Cost == 1, "TSC_940 reduces bottom 5 by 3 and dredges");

        // Disarming Elemental (TID_700)
        g = NewGame(d2: Enumerable.Repeat("CS2_182", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TID_700")), "TID_700 plays");
        Check(PickFirstChoice(g.Player1), "TID_700 picks opponent dredge offer");
        Check(g.Player2.DeckZone.Last().Cost == 6, "TID_700 sets opponent dredged card Cost to 6");

        // K9-0tron (TID_099)
        g = NewGame(d1: Enumerable.Repeat("CS2_168", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TID_099")), "TID_099 plays");
        Check(PickFirstChoice(g.Player1), "TID_099 picks 1-cost minion");
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "CS2_168"), "TID_099 summons 1-cost dredged minion");

        // Rock Bottom (TSC_925)
        g = NewGame(d1: Enumerable.Repeat("CS2_168", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TSC_925")), "TSC_925 plays");
        Check(PickFirstChoice(g.Player1), "TSC_925 picks Murloc");
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "TSC_925t") == 2, "TSC_925 summons 2 Murlocs when dredged is Murloc");

        // Scalding Geyser (TSC_637)
        g = NewGame(d1: Enumerable.Repeat("CS2_182", 10));
        int hp = g.Player2.Hero.Health;
        Check(Play(g.Player1, Hand(g.Player1, "TSC_637"), g.Player2.Hero), "TSC_637 plays");
        Check(PickFirstChoice(g.Player1), "TSC_637 picks dredge offer");
        Check(g.Player2.Hero.Health == hp - 2, "TSC_637 deals 2 damage and dredges");
    }

    private static void TestColossalAndFaelin()
    {
        var g = NewGame(d1: Enumerable.Repeat("CS2_182", 10));
        Check(Play(g.Player1, Hand(g.Player1, "TSC_067")), "TSC_067 Faelin plays");
        Check(g.Player1.DeckZone.Count == g.Player1.DeckZone.Count(c => c.Card.Id != "CS2_182") + g.Player1.DeckZone.Count(c => c.Card.Id == "CS2_182")
            && g.Player1.DeckZone.Count(c => c.Card.Id != "CS2_182") == 3, "TSC_067 puts 3 Colossal minions on bottom of deck");

        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TID_715")), "TID_715 Clash of the Colossals plays");
        Check(g.Player1.HandZone.Count == 1 && g.Player2.HandZone.Count == 1, "TID_715 adds a Colossal to each hand");
    }

    private static void TestOkaniCounter()
    {
        // Spell counter
        var g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_032")), "TSC_032 plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_032t2"), "TSC_032 picks spell counter");
        g.CurrentPlayer = g.Player2;
        int hp = g.Player1.Hero.Health;
        Play(g.Player2, Hand(g.Player2, "CS2_029"), g.Player1.Hero);
        Check(g.Player1.Hero.Health == hp, "TSC_032 counters opponent spell");

        // Minion counter
        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_032")), "TSC_032 plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_032t"), "TSC_032 picks minion counter");
        g.CurrentPlayer = g.Player2;
        Play(g.Player2, Hand(g.Player2, "CS2_182"));
        Check(!g.Player2.BoardZone.Any(m => m.Card.Id == "CS2_182"), "TSC_032 counters opponent minion");
    }

    private static void TestSchoolTeacher()
    {
        var g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_052")), "TSC_052 plays");
        Check(PickFirstChoice(g.Player1), "TSC_052 picks taught spell");
        var nag = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "TSC_052t");
        Check(nag != null && PayloadRules.Entries(nag, 1).Length == 1, "TSC_052 adds Nagaling carrying taught spell");
    }

    private static void TestRadianceOfAzsharaAndUrchinSpines()
    {
        var g = NewGame();
        Board(g.Player1, "TSC_635");
        var nat = Hand(g.Player1, "TSC_923"); // Nature 4 -> 3
        g.DeathProcessingAndAuraUpdate();
        Check(nat.Cost == 3, $"TSC_635 discounts Nature spells by 1 (got {nat.Cost})");
        int hp = g.Player2.Hero.Health;
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // Fireball 6 + 2 = 8
        Check(g.Player2.Hero.Health == hp - 8, $"TSC_635 gives Fire Spell Damage +2 (dealt {hp - g.Player2.Hero.Health})");
        Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero); // Frostbolt
        Check(g.Player1.Hero.Armor == 3, "TSC_635 grants 3 Armor after Frost spell");

        // Urchin Spines (TSC_946)
        g = NewGame();
        var big = Board(g.Player2, "CS2_200"); // 6/7
        Play(g.Player1, Hand(g.Player1, "TSC_946"));
        Play(g.Player1, Hand(g.Player1, "TID_001"), big); // 1 dmg twice -> Poisonous destroys 6/7
        Check(big.IsDead || big.Zone != g.Player2.BoardZone, "TSC_946 makes spells Poisonous this turn");
    }

    private static void TestAbyssalCursesAndZaqul()
    {
        var g = NewGame(p1: CardClass.WARLOCK);
        Board(g.Player1, "TSC_959"); // Za'qul
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 10);
        int p1Hp = g.Player1.Hero.Health;
        int p2Hp = g.Player2.Hero.Health;
        Play(g.Player1, Hand(g.Player1, "TSC_955")); // curse #1 (1 dmg)
        Play(g.Player1, Hand(g.Player1, "TSC_956"), Board(g.Player2, "CS2_182")); // curse #2 (2 dmg)
        Check(g.Player2.HandZone.Count(c => c.Card.Id == "TSC_955t") == 2, "2 Abyssal Curses added to opponent hand");
        EndTurn(g); // triggers opponent TURN_START
        Check(g.Player2.Hero.Health == p2Hp - 3, $"Curses deal 1+2=3 damage (dealt {p2Hp - g.Player2.Hero.Health})");
        Check(g.Player1.Hero.Health == p1Hp + 3, "Za'qul heals controller for curse damage");
    }

    private static void TestImmolateAndUlthokAndConstrictor()
    {
        // Immolate (TID_718)
        var g = NewGame();
        var burned = Hand(g.Player2, "CS2_182");
        Check(Play(g.Player1, Hand(g.Player1, "TID_718")), "TID_718 plays");
        for (int i = 0; i < 3; i++)
        {
            EndTurn(g);
            EndTurn(g);
        }
        Check(burned.Zone != g.Player2.HandZone, "TID_718 discards burned card after 3 opponent turns");

        // Commander Ulthok (TID_719)
        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TID_719")), "TID_719 plays");
        EndTurn(g);
        var oppCard = Hand(g.Player2, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(oppCard[GameTag.CARD_COSTS_HEALTH] == 1, "TID_719 makes opponent cards cost Health next turn");

        // Coilfang Constrictor (TID_744)
        g = NewGame();
        var oppLock = Hand(g.Player2, "CS2_182");
        Check(Play(g.Player1, Hand(g.Player1, "TID_744")), "TID_744 plays");
        Check(PickFirstChoice(g.Player1), "TID_744 picks opponent card");
        Check(oppLock.AppliedEnchantments?.Any(e => e.Card.Id == "TID_744e") == true, "TID_744 locks picked opponent card");
    }

    private static void TestDormantDiversAndKelpkeeper()
    {
        var g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_657")), "TSC_657 Dozing Kelpkeeper plays");
        var kelp = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_657");
        Check(kelp.IsDormant, "TSC_657 starts Dormant");
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // 4 mana
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero); // 1 mana -> total 5!
        Check(!kelp.IsDormant, "TSC_657 awakens after 5 Mana worth of spells");

        g = NewGame();
        Play(g.Player1, Hand(g.Player1, "TSC_647")); // Pelican Diver
        Check(g.Player1.BoardZone.First(m => m.Card.Id == "TSC_647").IsDormant, "TSC_647 starts Dormant");
    }

    private static void TestAzsharanSunkenCards()
    {
        var cases = new (string card, string sunken, bool deathrattle)[]
        {
            ("TSC_039", "TSC_039t", false),
            ("TSC_057", "TSC_057t", true),
            ("TSC_644", "TSC_644t", false),
            ("TSC_772", "TSC_772t", false),
            ("TSC_775", "TSC_775t", false),
            ("TSC_776", "TSC_776t", false),
            ("TSC_912", "TSC_912t", false),
            ("TSC_913", "TSC_913t", true),
            ("TSC_919", "TSC_919t", true),
            ("TSC_927", "TSC_927t", false),
            ("TSC_945", "TSC_945t", true),
        };
        foreach (var (cardId, sunkenId, dr) in cases)
        {
            var g = NewGame(d1: Enumerable.Repeat("CS2_182", 5));
            if (dr)
            {
                var c = Entity.FromCard(g.Player1, Cards.FromId(cardId));
                if (c is Minion m) { g.Player1.BoardZone.Add(m); m.Destroy(); g.DeathProcessingAndAuraUpdate(); }
                else if (c is Weapon w) { g.Player1.Hero.Weapon = w; w.Destroy(); g.DeathProcessingAndAuraUpdate(); }
            }
            else
            {
                var target = cardId == "TSC_775" ? Board(g.Player1, "CS2_182") : null;
                Play(g.Player1, Hand(g.Player1, cardId), target);
                if (g.Player1.Choice != null) PickFirstChoice(g.Player1);
            }
            Check(g.Player1.DeckZone[0].Card.Id == sunkenId, $"{cardId} puts {sunkenId} on bottom of deck");
        }
    }

    private static void TestClassPayoffsAndAdaptiveCosts()
    {
        var g = NewGame();
        var giant = Hand(g.Player1, "TSC_829");
        var grace = Hand(g.Player1, "TSC_061");
        var ray = Hand(g.Player1, "TID_077");
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // 4-mana Mage Fire spell
        Play(g.Player1, Hand(g.Player1, "TSC_952"), g.Player1.Hero); // 1-mana Paladin Holy spell
        g.DeathProcessingAndAuraUpdate();
        Check(giant.Cost == 15, $"TSC_829 drops to 15 after 5 mana of spells (got {giant.Cost})");
        Check(grace.Cost == 9, $"TSC_061 drops to 9 after 1 mana Holy spell (got {grace.Cost})");
        Check(ray.Cost == 8, $"TID_077 drops to 8 after 1 Paladin card (got {ray.Cost})");

        // Priestess Valishj (TSC_828)
        Play(g.Player1, Hand(g.Player1, "TSC_828"));
        Check(g.Player1.RemainingMana > 9, "TSC_828 refreshes empty Mana Crystals");

        // Coral Keeper (TSC_648) — Fire + Holy cast above = 2 schools
        Play(g.Player1, Hand(g.Player1, "TSC_648"));
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "TSC_648t") == 2, "TSC_648 summons 1 Elemental per spell school");

        // Spitelash Siren (TSC_620)
        g = NewGame();
        Play(g.Player1, Hand(g.Player1, "TSC_620"));
        var siren = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_620");
        Play(g.Player1, Hand(g.Player1, "TSC_053")); // 2-mana Naga -> refreshes 2 (RemainingMana goes 8->10)
        Check(g.Player1.RemainingMana == 10, $"TSC_620 refreshes 2 Mana after Naga (got {g.Player1.RemainingMana})");
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // 4-mana Spell -> refreshes 2 (RemainingMana goes 6->8)
        Check(g.Player1.RemainingMana == 8, $"TSC_620 refreshes 2 Mana after Spell (got {g.Player1.RemainingMana})");

        // Lady S'theno (TSC_218)
        g = NewGame();
        Play(g.Player1, Hand(g.Player1, "TSC_218"));
        var stheno = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_218");
        var low = Board(g.Player2, "CS2_168"); // 2/1
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(stheno.Damage == 0 && (low.IsDead || low.Zone != g.Player2.BoardZone), "TSC_218 attacks lowest-HP enemy while Immune");

        // Green-Thumb Gardener (TSC_652)
        g = NewGame();
        Hand(g.Player1, "CS2_029"); // 4-mana spell in hand
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 10;
        Play(g.Player1, Hand(g.Player1, "TSC_652"));
        Check(g.Player1.RemainingMana >= 4, "TSC_652 refreshes empty Mana equal to highest spell in hand");
    }

    private static void TestQueenAzsharaAndHooktusk()
    {
        var g = NewGame();
        var az = Hand(g.Player1, "TSC_641");
        for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        Check(PoweredUp.IsMet(az), "TSC_641 lights up after 3 spells while holding");
        Check(Play(g.Player1, az), "TSC_641 plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_641td"), "TSC_641 picks Tidestone");
        var stone = g.Player1.HandZone.First(c => c.Card.Id == "TSC_641td");
        int dBefore = g.Player1.DeckZone.Count;
        Check(Play(g.Player1, stone), "TSC_641td plays");
        Check(g.Player1.DeckZone.Count == dBefore + 3 && g.Player1.HandZone.Count == 2, "TSC_641td shuffles 5 spells and draws 2");

        // Hooktusk (TSC_934)
        g = NewGame(p1: CardClass.ROGUE);
        for (int i = 0; i < 7; i++) Board(g.Player1, "TSC_002"); // Pirate
        g.Player1.BoardZone[0].Destroy(); g.DeathProcessingAndAuraUpdate(); // open 1 board slot
        var hook = Hand(g.Player1, "TSC_934");
        Check(PoweredUp.IsMet(hook), "TSC_934 lights up after 7 Pirates summoned");
        Hand(g.Player2, "CS2_182");
        Check(Play(g.Player1, hook), "TSC_934 plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_934t2"), "TSC_934 picks Take their Gold!");
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "CS2_182"), "TSC_934 steals opponent hand card");
    }

    private static void TestEmergencyManeuversAndHolyMakiRoll()
    {
        var g = NewGame(p1: CardClass.HUNTER);
        Check(Play(g.Player1, Hand(g.Player1, "TSC_929")), "TSC_929 secret plays");
        var minion = Board(g.Player1, "CS2_182");
        EndTurn(g); // Secrets trigger on opponent's turn
        minion.Destroy(); g.DeathProcessingAndAuraUpdate();
        var copy = g.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null && copy.IsDormant,
            $"TSC_929 summons Dormant copy of dead friendly minion (secrets={g.Player1.SecretZone.Count}, active={g.Player1.SecretZone.FirstOrDefault()?.ActivatedTrigger != null}, copyNull={copy == null}, dormant={copy?.IsDormant}, board={g.Player1.BoardZone.Count})");

        g = NewGame(p1: CardClass.PALADIN);
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 10);
        int hp = g.Player1.Hero.Health;
        Check(Play(g.Player1, Hand(g.Player1, "TSC_952"), g.Player1.Hero), "TSC_952 plays");
        Check(g.Player1.Hero.Health == hp + 2, "TSC_952 heals 2");
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "TSC_952"), "TSC_952 repeats this turn");
    }

    private static void TestMiscPlayAndSnapshotRoundTrip()
    {
        // Flipper Friends (TSC_650) choose one
        var g = NewGame(p1: CardClass.DRUID);
        Check(Play(g.Player1, Hand(g.Player1, "TSC_650"), chooseOne: 1), "TSC_650 Orca mode plays");
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "TSC_650t"), "TSC_650 summons 6/6 Orca");

        // Bottomfeeder (TSC_653)
        g = NewGame(p1: CardClass.DRUID);
        var bf = Board(g.Player1, "TSC_653");
        bf.Destroy(); g.DeathProcessingAndAuraUpdate();
        var bfNext = (Minion)g.Player1.DeckZone[0];
        Check(bfNext.Card.Id == "TSC_653" && bfNext.AttackDamage == 3 && bfNext.BaseHealth == 5,
            "TSC_653 adds 3/5 Bottomfeeder to bottom");

        // CloneExact + Snapshot round-trip with Sunken City state
        g = NewGame();
        Board(g.Player1, "TSC_635");
        Play(g.Player1, Hand(g.Player1, "TSC_032"));
        PickChoiceByCardId(g.Player1, "TSC_032t2");
        Hand(g.Player1, "TSC_017");
        g.DeathProcessingAndAuraUpdate();
        var clone = g.CloneExact();
        Check(clone.Player1.BoardZone.Count + clone.Player2.BoardZone.Count == g.Player1.BoardZone.Count + g.Player2.BoardZone.Count, "CloneExact preserves Sunken City board");
        byte[] snap = g.SaveSnapshot();
        var loaded = Game.LoadSnapshot(snap);
        Check(loaded.Player1.BoardZone.Count + loaded.Player2.BoardZone.Count == g.Player1.BoardZone.Count + g.Player2.BoardZone.Count, "Snapshot round-trip preserves Sunken City state");
    }

    private static void TestAstraReviewRegressions()
    {
        // 1. Okani counters Colossal (Nellie TSC_660 / Ozumat TID_711) before board entry & appendages.
        var g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_032")), "Astra#1 Okani plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_032t"), "Astra#1 Okani picks minion counter");
        g.CurrentPlayer = g.Player2;
        Play(g.Player2, Hand(g.Player2, "TID_711")); // Ozumat (Colossal +6)
        Check(g.Player2.BoardZone.Count == 0,
            $"Astra#1 countered Colossal leaves zero body or appendages (got {g.Player2.BoardZone.Count})");

        // 2. Okani counters Magnetic attachment without ZoneException.
        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_032")), "Astra#2 Okani plays");
        Check(PickChoiceByCardId(g.Player1, "TSC_032t"), "Astra#2 Okani picks minion counter");
        g.CurrentPlayer = g.Player2;
        var host = Board(g.Player2, "TSC_646t"); // 2/1 Mechafish (Mech)
        int baseAtk = host.AttackDamage;
        int baseHp = host.BaseHealth;
        var magCard = Cards.All.First(c => c.Type == CardType.MINION && c.Modular && c.Cost <= 6);
        var mag = Hand(g.Player2, magCard.Id);
        g.Player2.BaseMana = 10; g.Player2.UsedMana = 0;
        Generic.PlayCard(g.Player2, mag, host, host.ZonePosition, 0, skipPrePhase: true);
        g.DeathProcessingAndAuraUpdate();
        Check(host.AttackDamage == baseAtk && host.BaseHealth == baseHp && mag.Zone == g.Player2.GraveyardZone,
            $"Astra#2 countered Magnetic ({magCard.Id}) does not attach, leaves host untouched, goes to graveyard without ZoneException");

        // 3. Spell drawing Sivara (TSC_087) / Azshara (TSC_641) does NOT count toward the newly drawn Naga.
        g = NewGame(d1: Enumerable.Repeat("CS2_182", 10));
        Entity.FromCard(g.Player1, Cards.FromId("TSC_087"), null, g.Player1.DeckZone); // top card
        Play(g.Player1, Hand(g.Player1, "CS2_023")); // Arcane Intellect draws Sivara!
        var drawnSivara = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "TSC_087");
        Check(drawnSivara != null, "Astra#3 Arcane Intellect drew Sivara");
        // Cast 2 spells after drawing Sivara (total 2 while held, 3 if CS2_023 wrongly counted).
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero);
        Check(!PoweredUp.IsMet(drawnSivara),
            "Astra#3 spell that drew Sivara must NOT count (2 post-draw spells != 3)");
        // A 3rd post-draw spell DOES ready Sivara and Sivara returns only the 3 post-draw spells.
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
        Check(PoweredUp.IsMet(drawnSivara), "Astra#3 3 post-draw spells ready Sivara");
        Check(Play(g.Player1, drawnSivara), "Astra#3 Sivara plays");
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "TID_001")
            && g.Player1.HandZone.Any(c => c.Card.Id == "CS2_024")
            && g.Player1.HandZone.Any(c => c.Card.Id == "CS2_029")
            && !g.Player1.HandZone.Any(c => c.Card.Id == "CS2_023"),
            "Astra#3 Sivara returns only the 3 spells cast while held (not the drawing CS2_023)");

        // 4. Harpoon Gun (TSC_070) opens player Dredge choice and discounts ONLY selected Beast.
        g = NewGame(p1: CardClass.HUNTER, d1: Enumerable.Repeat("CS2_182", 10));
        while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
        var beast1 = Entity.FromCard(g.Player1, Cards.FromId("CS2_120"), null, g.Player1.DeckZone); // River Crocolisk (Beast, 2)
        var nonBeast = Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), null, g.Player1.DeckZone); // Yeti (4)
        var beast2 = Entity.FromCard(g.Player1, Cards.FromId("CS2_119"), null, g.Player1.DeckZone); // Oasis Snapjaw (Beast, 4)
        for (int i = 0; i < 4; i++) Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), null, g.Player1.DeckZone);
        Play(g.Player1, Hand(g.Player1, "TSC_070")); // equip Harpoon Gun (3/2)
        g.Player1.Hero.AttackDamage = 3;
        Generic.ForcedAttack(g.Player1, g.Player1.Hero, g.Player2.Hero);
        Check(g.GetPendingDecisions().Count == 1, "Astra#4 Harpoon Gun opens player Dredge decision");
        Check(PickChoiceByCardId(g.Player1, "CS2_119"), "Astra#4 player picks Oasis Snapjaw (CS2_119)");
        Check(beast2.Zone == g.Player1.DeckZone && g.Player1.DeckZone.Last() == beast2 && beast2.Cost == 2,
            $"Astra#4 selected Beast put on top and discounted by 2 (cost={beast2.Cost})");
        Check(beast1.Cost == 2, $"Astra#4 unselected Beast NOT discounted (cost={beast1.Cost})");

        // 5. Ring of Tides (TSC_641ta) preserves shifting via TSC_641tae across 2+ spells until played.
        g = NewGame();
        var ring = Hand(g.Player1, "TSC_641ta");
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero); // spell #1
        Check(ring.Card.Id == "TID_001" && ring.Cost == 1,
            $"Astra#5 Ring transforms on spell #1 (id={ring.Card.Id}, cost={ring.Cost})");
        Check(ring.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_641tae") == true,
            "Astra#5 Ring retains TSC_641tae after spell #1");
        Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // spell #2
        Check(ring.Card.Id == "CS2_029" && ring.Cost == 1,
            $"Astra#5 Ring transforms AGAIN on spell #2 (id={ring.Card.Id}, cost={ring.Cost})");
        Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero); // spell #3
        Check(ring.Card.Id == "CS2_024" && ring.Cost == 1,
            $"Astra#5 Ring transforms on spell #3 (id={ring.Card.Id}, cost={ring.Cost})");
        int oppHp = g.Player2.Hero.Health;
        Check(Play(g.Player1, ring, g.Player2.Hero), "Astra#5 final Ring copy plays");
        Check(g.Player2.Hero.Health == oppHp - 3, "Astra#5 played Ring casts final copied spell (Frostbolt)");

        // 6. Hedra the Heretic (TSC_658) does NOT clamp >10 Cost or substitute arbitrary minions.
        g = NewGame();
        var hedra = Hand(g.Player1, "TSC_658");
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero); // 1-mana spell (valid pool)
        var handPool = Cards.RandomPool(g, PoolDestination.Hand, hedra, g.Player1).All;
        var minionCosts = new HashSet<int>(handPool.Where(c => c.Type == CardType.MINION).Select(c => c.Cost));
        var emptyPoolSpell = Cards.All.FirstOrDefault(c => c.Type == CardType.SPELL && c.Implemented && !minionCosts.Contains(c.Cost) && c.Cost > 10)
            ?? Cards.All.FirstOrDefault(c => c.Type == CardType.SPELL && !minionCosts.Contains(c.Cost) && c.Cost > 10);
        Check(emptyPoolSpell != null, "Astra#6 fixture has a real >10-cost spell whose exact Cost has zero minions in Hedra's pool");
        var ov = Entity.FromCard(g.Player1, emptyPoolSpell, null, g.Player1.HandZone);
        SabberStoneCore.Enchants.Effects.SetCost(0).ApplyTo(ov);
        if (ov.Card.TargetingType != TargetingType.None)
            Check(Play(g.Player1, ov, ov.ValidPlayTargets.FirstOrDefault()), $"Astra#6 empty-pool spell ({emptyPoolSpell.Id}, cost={emptyPoolSpell.Cost}) casts cleanly");
        else
            Check(Play(g.Player1, ov), $"Astra#6 empty-pool spell ({emptyPoolSpell.Id}, cost={emptyPoolSpell.Cost}) casts cleanly");
        Check(Play(g.Player1, hedra), "Astra#6 Hedra plays with 1-mana + empty-pool spells");
        int nonHedra = g.Player1.BoardZone.Count(m => m.Card.Id != "TSC_658");
        Check(nonHedra == 1, $"Astra#6 Hedra skips spell with empty exact-cost pool (summoned={nonHedra}, spell={emptyPoolSpell.Id}:{emptyPoolSpell.Cost})");

        // 7. Whispers of the Deep (TSC_211) scales Spell Damage ONCE, not per 1-damage hit.
        g = NewGame();
        var caster = Board(g.Player1, "TSC_053"); // Spell Damage +1
        var friendly = Board(g.Player1, "CS2_182"); // 4/5 Yeti
        var enemyBig = Board(g.Player2, "CS2_200"); // 6/7 Ogre
        g.DeathProcessingAndAuraUpdate();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_211"), friendly), "Astra#7 Whispers plays with SD+1");
        Check(enemyBig.Damage == 5,
            $"Astra#7 Whispers with SD+1 deals 4+1=5 total damage, not per-hit (got {enemyBig.Damage})");

        g = NewGame();
        Board(g.Player1, "TSC_053"); // SD +1
        Board(g.Player1, "TSC_053"); // SD +1 (total SD +2)
        friendly = Board(g.Player1, "CS2_182"); // 4/5 Yeti
        enemyBig = Board(g.Player2, "CS2_200"); // 6/7 Ogre
        g.DeathProcessingAndAuraUpdate();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_211"), friendly), "Astra#7 Whispers plays with SD+2");
        Check(enemyBig.Damage == 6,
            $"Astra#7 Whispers with SD+2 deals 4+2=6 total damage, not per-hit (got {enemyBig.Damage})");

        // 8. Pass 2/3 — Okani emits predicted PLAY transit followed by nested TRIGGER(okani.Id) -> GRAVEYARD before matching BlockEnd.
        g = NewGame();
        Check(Play(g.Player1, Hand(g.Player1, "TSC_032")), "Pass2#1 Okani plays");
        var okani = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_032");
        Check(PickChoiceByCardId(g.Player1, "TSC_032t"), "Pass2#1 Okani picks minion counter");
        g.CurrentPlayer = g.Player2;
        int histStart = g.PowerHistory.Full.Count;
        var countered = Hand(g.Player2, "CS2_182");
        var otherMinion = Hand(g.Player2, "CS2_172");
        long rule = CostRules.AddNextCardRule(g.Player2, cardType: CardType.MINION, reduction: 1);
        g.DeathProcessingAndAuraUpdate();
        Check(otherMinion.Cost == 1, "Pass2#2 one-use minion discount active before countered play");
        Check(Play(g.Player2, countered), "Pass2#1 countered minion play commits");
        Check(otherMinion.Cost == 2, "Pass2#2 one-use minion discount consumed on countered play");
        Check(countered.Zone == g.Player2.GraveyardZone, "Pass2#1 countered minion lands in graveyard");
        var rows = g.PowerHistory.Full.Skip(histStart).ToArray();
        var stack = new Stack<SabberStoneCore.Kettle.PowerHistoryBlockStart>();
        bool sawPlayTransit = false, sawNestedOkaniGy = false;
        foreach (var entry in rows)
        {
            if (entry is SabberStoneCore.Kettle.PowerHistoryBlockStart bs)
            {
                stack.Push(bs);
            }
            else if (entry is SabberStoneCore.Kettle.PowerHistoryBlockEnd)
            {
                if (stack.Count > 0) stack.Pop();
            }
            else if (entry is SabberStoneCore.Kettle.PowerHistoryTagChange tc && tc.EntityId == countered.Id && tc.Tag == GameTag.ZONE)
            {
                if (tc.Value == (int)Zone.PLAY && stack.Any(b => b.BlockType == BlockType.PLAY && b.Source == countered.Id))
                    sawPlayTransit = true;
                if (tc.Value == (int)Zone.GRAVEYARD
                    && stack.Count >= 2
                    && stack.Peek().BlockType == BlockType.TRIGGER
                    && stack.Peek().Source == okani.Id
                    && stack.Any(b => b.BlockType == BlockType.PLAY && b.Source == countered.Id))
                    sawNestedOkaniGy = true;
            }
        }
        Check(sawPlayTransit && sawNestedOkaniGy,
            $"Pass3#3 history has enclosing PLAY({countered.Id}) transit and nested TRIGGER({okani.Id}) -> GRAVEYARD before BlockEnd (play={sawPlayTransit}, gy={sawNestedOkaniGy})");

        // 9. Pass 2 — Coilfang Constrictor uses PlayLockRules (locks playability, then unlocks after opponent's next turn end).
        g = NewGame();
        var locked = Hand(g.Player2, "CS2_182");
        Check(Play(g.Player1, Hand(g.Player1, "TID_744")), "Pass2#4 Constrictor plays");
        Check(PickFirstChoice(g.Player1), "Pass2#4 Constrictor picks card");
        EndTurn(g); // Player 2's turn begins
        Check(locked[GameTag.CANT_PLAY] == 1 && !Play(g.Player2, locked),
            "Pass2#4 Constrictor blocks play via PlayLockRules during opponent's next turn");
        EndTurn(g); // Player 2's turn ends -> lock expires
        Check(locked[GameTag.CANT_PLAY] == 0, "Pass2#4 Constrictor lock clears cleanly after opponent's turn end");

        // 10. Pass 2/3 — Vicious Slitherspear (TSC_827) reverses Attack buffs at owner's next turn start, without subtracting past ULD_728 Subdue SET.
        g = NewGame();
        Play(g.Player1, Hand(g.Player1, "TSC_827"));
        var spear = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_827");
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(spear.AttackDamage == 3, $"Pass2#5 Slitherspear gains +2 Atk (got {spear.AttackDamage})");
        EndTurn(g); EndTurn(g); // own next turn starts
        Check(spear.AttackDamage == 1, $"Pass2#5 Slitherspear reverts to 1 Atk (got {spear.AttackDamage})");

        // Stat-setter (ULD_728 Subdue) overriding pre-SET Slitherspear buffs must NOT drop it to 0/1 on expiry.
        g = NewGame();
        Play(g.Player1, Hand(g.Player1, "TSC_827"));
        spear = g.Player1.BoardZone.First(m => m.Card.Id == "TSC_827");
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero);
        Check(spear.AttackDamage == 3, $"Pass3#2 Slitherspear buffed to 3 Atk before Subdue (got {spear.AttackDamage})");
        Check(Play(g.Player1, Hand(g.Player1, "ULD_728"), spear), "Pass3#2 Subdue casts on Slitherspear");
        Check(spear.AttackDamage == 2 && spear.BaseHealth == 1, $"Pass3#2 Subdue sets Slitherspear to 1/1 then its own AFTER_CAST adds +1 -> 2/1 (got {spear.AttackDamage}/{spear.BaseHealth})");
        Play(g.Player1, Hand(g.Player1, "TID_001"), g.Player2.Hero); // post-Subdue +1 -> 3/1
        Check(spear.AttackDamage == 3, $"Pass3#2 post-Subdue spell raises Slitherspear to 3/1 (got {spear.AttackDamage})");
        EndTurn(g); EndTurn(g); // expiry removes only the 2 post-Subdue +1s, NOT the 2 pre-Subdue +1s
        Check(spear.AttackDamage == 1 && spear.BaseHealth == 1,
            $"Pass3#2 Slitherspear expires to 1/1 after Subdue (got {spear.AttackDamage}/{spear.BaseHealth})");

        // 11. Pass 2 — Immolate (TID_718) works with History=false and scopes each countdown to its own cast.
        var gNoHist = new Game(new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.MAGE,
            FillDecks = false, Shuffle = false, History = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
        });
        gNoHist.StartGame(); gNoHist.Player1.Choice = null; gNoHist.Player2.Choice = null;
        gNoHist.State = State.RUNNING; gNoHist.CurrentPlayer = gNoHist.Player1;
        while (gNoHist.Player1.HandZone.Count > 0) gNoHist.Player1.HandZone.Remove(0);
        while (gNoHist.Player2.HandZone.Count > 0) gNoHist.Player2.HandZone.Remove(0);
        var cardCast1 = Hand(gNoHist.Player2, "CS2_182");
        Check(Play(gNoHist.Player1, Hand(gNoHist.Player1, "TID_718")), "Pass2#6 Immolate cast #1 (History=false)");
        EndTurn(gNoHist); EndTurn(gNoHist); // 1 opp turn elapsed
        var cardCast2 = Hand(gNoHist.Player2, "CS2_172");
        Check(Play(gNoHist.Player1, Hand(gNoHist.Player1, "TID_718")), "Pass2#6 Immolate cast #2 (History=false)");
        EndTurn(gNoHist); EndTurn(gNoHist); // 2 opp turns for cast #1, 1 for cast #2
        EndTurn(gNoHist); EndTurn(gNoHist); // 3 opp turns for cast #1 -> expires!
        Check(cardCast1.Zone != gNoHist.Player2.HandZone, "Pass2#6 Immolate cast #1 discards card from cast #1 even with History=false");
        Check(cardCast2.Zone == gNoHist.Player2.HandZone, "Pass2#6 Immolate cast #1 does NOT discard card marked by cast #2");

        // 12. Pass 2 — Za'qul (TSC_959) heals actual damage dealt (0 when enemy hero is Immune).
        g = NewGame(p1: CardClass.WARLOCK);
        Play(g.Player1, Hand(g.Player1, "TSC_959"));
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 10);
        int p1Before = g.Player1.Hero.Health;
        g.Player2.Hero.IsImmune = true;
        EndTurn(g); // triggers Abyssal Curse on Immune opponent hero
        Check(g.Player1.Hero.Health == p1Before,
            $"Pass2#7 Za'qul heals 0 when curse hits Immune hero (before={p1Before}, after={g.Player1.Hero.Health})");
    }

    private static void EndTurn(Game g)
    {
        g.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(g.CurrentPlayer));
        g.DeathProcessingAndAuraUpdate();
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Sunken City: " + message);
}
