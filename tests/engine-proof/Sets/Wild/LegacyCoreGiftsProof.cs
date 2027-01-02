using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class LegacyCoreGiftsProof
{
    internal static readonly string[] All95Ids =
    {
        // 2021 Core originals (24)
        "CS3_002", "CS3_003", "CS3_005", "CS3_008", "CS3_009", "CS3_012", "CS3_014",
        "CS3_016", "CS3_019", "CS3_021", "CS3_027", "CS3_029", "CS3_030",
        "CS3_001", "CS3_013", "CS3_015", "CS3_017", "CS3_028", "CS3_031", "CS3_032",
        "CS3_033", "CS3_034", "CS3_036", "CS3_037",
        // LEG_CS3 mirrors (11)
        "LEG_CS3_001", "LEG_CS3_013", "LEG_CS3_015", "LEG_CS3_017", "LEG_CS3_028",
        "LEG_CS3_031", "LEG_CS3_032", "LEG_CS3_033", "LEG_CS3_034", "LEG_CS3_036", "LEG_CS3_037",
        // Core DK (12) + LEG_RLK mirrors (19)
        "RLK_079", "RLK_082", "RLK_085", "RLK_101", "RLK_115", "RLK_125",
        "RLK_224", "RLK_226", "RLK_710", "RLK_715", "RLK_744", "RLK_753",
        "LEG_RLK_034", "LEG_RLK_039", "LEG_RLK_067", "LEG_RLK_071", "LEG_RLK_077",
        "LEG_RLK_079", "LEG_RLK_082", "LEG_RLK_085", "LEG_RLK_101", "LEG_RLK_115",
        "LEG_RLK_125", "LEG_RLK_224", "LEG_RLK_226", "LEG_RLK_705", "LEG_RLK_710",
        "LEG_RLK_715", "LEG_RLK_744", "LEG_RLK_752", "LEG_RLK_753",
        // 10th Anniversary Gifts (12)
        "GIFT_01", "GIFT_02", "GIFT_03", "GIFT_04", "GIFT_05", "GIFT_06",
        "GIFT_07", "GIFT_08", "GIFT_09", "GIFT_10", "GIFT_11", "GIFT_12",
        // 2020 Priest rework (4)
        "EX1_195", "EX1_196", "EX1_197", "EX1_198",
        // Promo/Event Legacy (7)
        "TOY_100", "TOY_101", "TOY_102", "TOY_103", "WON_113", "WON_145", "BG31_BOB",
        // Misc Core/Legacy reprints (6)
        "CORE_EDR_004", "CORE_CS2_231", "CORE_FP1_011", "CORE_VAN_EX1_572", "TTN_908", "LEG_TTN_908",
    };

    private static readonly (string A, string B)[] ReprintPairs =
    {
        ("CS3_001", "LEG_CS3_001"), ("CS3_013", "LEG_CS3_013"), ("CS3_015", "LEG_CS3_015"),
        ("CS3_017", "LEG_CS3_017"), ("CS3_028", "LEG_CS3_028"), ("CS3_031", "LEG_CS3_031"),
        ("CS3_032", "LEG_CS3_032"), ("CS3_033", "LEG_CS3_033"), ("CS3_034", "LEG_CS3_034"),
        ("CS3_036", "LEG_CS3_036"), ("CS3_037", "LEG_CS3_037"),
        ("RLK_034", "LEG_RLK_034"), ("RLK_039", "LEG_RLK_039"), ("RLK_067", "LEG_RLK_067"),
        ("RLK_071", "LEG_RLK_071"), ("RLK_077", "LEG_RLK_077"), ("RLK_079", "LEG_RLK_079"),
        ("RLK_082", "LEG_RLK_082"), ("RLK_085", "LEG_RLK_085"), ("RLK_101", "LEG_RLK_101"),
        ("RLK_115", "LEG_RLK_115"), ("RLK_125", "LEG_RLK_125"), ("RLK_224", "LEG_RLK_224"),
        ("RLK_226", "LEG_RLK_226"), ("RLK_705", "LEG_RLK_705"), ("RLK_710", "LEG_RLK_710"),
        ("RLK_715", "LEG_RLK_715"), ("RLK_744", "LEG_RLK_744"), ("RLK_752", "LEG_RLK_752"),
        ("RLK_753", "LEG_RLK_753"),
        ("TTN_908", "LEG_TTN_908"),
        ("CORE_EX1_197", "EX1_197"), ("CORE_EX1_198", "EX1_198"), ("CORE_WON_145", "WON_145"),
        ("CS2_231", "CORE_CS2_231"), ("FP1_011", "CORE_FP1_011"), ("EX1_572", "CORE_VAN_EX1_572"),
        ("CORE_EDR_004_2026", "CORE_EDR_004"),
    };

    [GroupProof("wild-legacy-core-gifts")]
    internal static void Run()
    {
        MetadataAndCopyLimits();
        AuditHarthHands();
        ProofCore2021();
        ProofCoreDeathKnight();
        ProofGifts();
        ProofPriestRework();
        ProofPromoAndReprints();
        ProofBobAllFourActionsAndSnapshots();
        ProofAiSoak();
        Console.WriteLine("PASS wild-legacy-core-gifts: 95 cards, copy limits, clone/snapshot round-trips, AI soak");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "LegacyCoreGifts: " + message);

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR,
        int seed = 42, bool corpses = false, List<Card> p1Deck = null, List<Card> p2Deck = null)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            EnableCorpses = corpses || p1 == CardClass.DEATHKNIGHT || p2 == CardClass.DEATHKNIGHT,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = p1Deck ?? Deck("CS2_182"),
            Player2Deck = p2Deck ?? Deck("CS2_182"),
        });
        game.StartGame();
        foreach (var c in new[] { game.Player1, game.Player2 })
        {
            EmptyHand(c);
            c.BaseMana = 10;
            c.UsedMana = 0;
        }
        return game;
    }

    private static List<Card> Deck(string filler, params string[] top) =>
        Enumerable.Repeat(filler, Math.Max(0, 30 - top.Length)).Concat(top).Select(Cards.FromId).ToList();

    private static void EmptyHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
        {
            c.HandZone.Remove(card);
            c.SetasideZone.Add(card);
        }
    }

    private static IPlayable Give(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), zone: c.HandZone);
    private static Minion Board(Controller c, string id) => (Minion)Entity.FromCard(c, Cards.FromId(id), zone: c.BoardZone);

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play of " + card.Card.Id);
    }

    private static void Choose(Game game, Controller c, int index = 0)
    {
        Check(c.Choice != null, "choice exists for " + c.Name);
        int picked = c.Choice.Choices[index];
        var pending = game.GetPendingDecisions();
        if (pending.Count > 0)
        {
            var view = pending.Single();
            Check(game.TryAnswer(new DecisionAnswer(view.Id, view.ControllerId, new[] { picked }), out var err),
                "answer decision: " + err);
            return;
        }
        Check(game.Process(ChooseTask.Pick(c, picked)), "choose " + index);
    }

    private static void ChooseById(Game game, Controller c, string cardId)
    {
        Check(c.Choice != null, "choice exists for " + cardId);
        int idx = c.Choice.Choices.FindIndex(id => game.IdEntityDic[id].Card.Id == cardId);
        Check(idx >= 0, "offer includes " + cardId + " (saw: " +
            string.Join(",", c.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id)) + ")");
        Choose(game, c, idx);
    }

    private static void EndTurn(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn");

    private static void MetadataAndCopyLimits()
    {
        Check(All95Ids.Length == 95 && All95Ids.Distinct(StringComparer.Ordinal).Count() == 95, "95 unique IDs");
        foreach (string id in All95Ids)
        {
            Card c = Cards.FromId(id);
            Check(c != null && c.Implemented && c.Collectible, id + " implemented & collectible");
            Check((int)c.Set is 1635 or 1810, id + " set is 1635 or 1810 (got " + (int)c.Set + ")");
            Check(c.Rarity != Rarity.FREE, id + " is non-FREE");
        }
        foreach (var (a, b) in ReprintPairs)
        {
            Card ca = Cards.FromId(a), cb = Cards.FromId(b);
            Check(ca != null && cb != null, a + "/" + b + " exist");
            Check(ca.IsSameCardAs(cb), a + " and " + b + " share CardIdentity");
            if (ca.Rarity == Rarity.LEGENDARY)
                Check(!LocalCardCatalog.WithinCopyLimits(new[] { a, b }), "Legendary copy limit blocks " + a + "+" + b);
            else
            {
                Check(LocalCardCatalog.WithinCopyLimits(new[] { a, b }), "Non-legendary allows 1+1 " + a + "+" + b);
                Check(!LocalCardCatalog.WithinCopyLimits(new[] { a, a, b }), "Non-legendary blocks 2+1 " + a + "+" + b);
            }
        }
        // Finding 6: mirrors inherit PoweredUp conditions alongside Power.
        foreach (var (baseId, mirrorId) in new[] { ("RLK_085", "LEG_RLK_085"), ("RLK_101", "LEG_RLK_101"), ("RLK_715", "LEG_RLK_715"), ("RLK_753", "LEG_RLK_753"), ("CS3_017", "LEG_CS3_017") })
            Check(PoweredUp.HasCondition(Cards.FromId(baseId)) && PoweredUp.HasCondition(Cards.FromId(mirrorId)),
                mirrorId + " inherits PoweredUp condition from " + baseId);
        var pg = NewGame(CardClass.DEATHKNIGHT);
        var legSpender = Give(pg.Player1, "LEG_RLK_753");
        Check(!PoweredUp.IsMet(legSpender), "LEG_RLK_753 not powered up at 0 Corpses");
        CorpseRules.Gain(pg.Player1, 1);
        Check(PoweredUp.IsMet(legSpender), "LEG_RLK_753 powered up at 1 Corpse");
    }

    private static void AuditHarthHands()
    {
        Check(LegacyGiftsCards.HarthHands.Length == 13, "GIFT_01 has 13 iconic hands");
        foreach (var hand in LegacyGiftsCards.HarthHands)
        {
            Check(hand.CardIds.Length == 8, $"GIFT_01 {hand.Key} hand has 8 cards");
            foreach (string id in hand.CardIds)
            {
                Card c = Cards.FromId(id);
                Check(c != null && c.Implemented, $"GIFT_01 {hand.Key}:{id} must be implemented");
            }
        }
        // Verify dependencies are implemented and admitted via their expansion waves.
        foreach (string dep in new[] { "SW_040", "TSC_052", "TSC_069", "YOP_011" })
            Check(Cards.FromId(dep)?.Implemented == true && WildCatalog.IsAdmitted(dep),
                dep + " is implemented and admitted via its expansion wave");

        // Positive behavior proofs for TSC_052, TSC_069, YOP_011.
        var g = NewGame(CardClass.MAGE, p1Deck: Deck("CS2_182"));
        Play(g, Give(g.Player1, "TSC_052"));
        Choose(g, g.Player1, 0);
        var nagaling = g.Player1.HandZone.Single(p => p.Card.Id == "TSC_052t");
        Check(PayloadRules.Entries(nagaling, 1).Length == 1, "TSC_052 teaches a spell to Nagaling");

        g = NewGame(CardClass.MAGE);
        var murloc = Board(g.Player1, "CS2_168"); // Murloc Raider
        Play(g, Give(g.Player1, "TSC_069"), murloc);
        Choose(g, g.Player1, 0);
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.IsRace(Race.MURLOC),
            "TSC_069 discovers a minion matching target race");

        g = NewGame(CardClass.PALADIN);
        var libram = Give(g.Player1, "YOP_011"); // 7-cost
        var discountedBig = Give(g.Player1, "EX1_561"); // 9-cost Alexstrasza discounted to 6
        CostRules.SetCostThisTurn((Playable)discountedBig, 6);
        Play(g, discountedBig, g.Player2.Hero);
        Check(libram.Card.Id == "YOP_011", "YOP_011 does not corrupt on 9-cost card played for 6 mana");
        g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "BT_020")); // Aldor Attendant (-1 Libram cost)
        Check(libram.Cost == 6, "YOP_011 receives Aldor Attendant discount");
        g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "BT_026")); // Aldor Truthseeker (-2 Libram cost)
        Check(libram.Cost == 4, "YOP_011 receives Aldor Truthseeker discount");
        g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "EX1_561"), g.Player2.Hero); // 9-cost Alexstrasza paid at 9
        Check(libram.Card.Id == "YOP_011t" && libram.HasLifeSteal && libram.Cost == 4,
            "YOP_011 corrupts to Lifesteal on higher paid cost and YOP_011t keeps Aldor discounts");
    }

    private static void ProofCore2021()
    {
        // CS3_002 Ritual of Doom (<5 vs >=5 minions)
        var g = NewGame(CardClass.WARLOCK);
        var m1 = Board(g.Player1, "CS2_182");
        Play(g, Give(g.Player1, "CS3_002"), m1);
        Check(g.Player1.BoardZone.Count == 0, "CS3_002 <5 summons nothing");

        g = NewGame(CardClass.WARLOCK);
        var target = Board(g.Player1, "CS2_182");
        for (int i = 0; i < 4; i++) Board(g.Player1, "CS2_231");
        Play(g, Give(g.Player1, "CS3_002"), target);
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "CS3_002t"), "CS3_002 >=5 summons 5/5 Demon");

        // CS3_003 Felsoul Jailer (including generated Zombeast/custom-definition preservation via PayloadRules)
        g = NewGame(CardClass.WARLOCK);
        var customCard = Cards.FromId("CS2_182").WithBaseStats(9, 11);
        Entity.FromCard(g.Player2, customCard, zone: g.Player2.HandZone);
        var jailer = Give(g.Player1, "CS3_003");
        Play(g, jailer);
        Check(g.Player2.HandZone.Count == 0, "CS3_003 discards enemy minion");
        g.Player1.BoardZone.Single(m => m.Card.Id == "CS3_003").Destroy();
        g.DeathProcessingAndAuraUpdate();
        var returnedMinion = g.Player2.HandZone.SingleOrDefault(p => p.Card.Id == "CS2_182");
        Check(returnedMinion != null && returnedMinion.Card.ATK == 9 && returnedMinion.Card.Health == 11,
            "CS3_003 DR returns discarded minion with preserved generated definition");

        // CS3_003 doubled Battlecry (Brann) returns BOTH discarded minions on Deathrattle
        g = NewGame(CardClass.WARLOCK);
        Board(g.Player1, "LOE_077"); // Brann Bronzebeard
        Give(g.Player2, "CS2_182");
        Give(g.Player2, "CS2_200");
        Play(g, Give(g.Player1, "CS3_003"));
        Check(g.Player2.HandZone.Count == 0, "Doubled CS3_003 discards both enemy minions");
        g.Player1.BoardZone.Single(m => m.Card.Id == "CS3_003").Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.HandZone.Any(p => p.Card.Id == "CS2_182") && g.Player2.HandZone.Any(p => p.Card.Id == "CS2_200"),
            "Doubled CS3_003 DR returns both discarded minions");

        // CS3_005 Vanessa VanCleef (Combo)
        g = NewGame(CardClass.ROGUE, CardClass.MAGE);
        EndTurn(g);
        g.Player2.BaseMana = 10;
        Play(g, Give(g.Player2, "CS2_029"), g.Player1.Hero);
        EndTurn(g);
        g.Player1.BaseMana = 10;
        Play(g, Give(g.Player1, "GAME_005"));
        Play(g, Give(g.Player1, "CS3_005"));
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_029"), "CS3_005 Combo copies opponent's last card");

        // CS3_008 Bloodsail Deckhand
        g = NewGame(CardClass.WARRIOR);
        Play(g, Give(g.Player1, "CS3_008"));
        var w = Give(g.Player1, "CS2_106");
        Check(CostRules.Quote(g.Player1, w).Amount == Cards.FromId("CS2_106").Cost - 1, "CS3_008 discounts next weapon");

        // CS3_009 War Cache
        g = NewGame(CardClass.WARRIOR);
        Play(g, Give(g.Player1, "CS3_009"));
        Check(g.Player1.HandZone.Count == 3 &&
              g.Player1.HandZone.Any(p => p is Minion) &&
              g.Player1.HandZone.Any(p => p is Spell) &&
              g.Player1.HandZone.Any(p => p is Weapon), "CS3_009 grants minion, spell, weapon");

        // CS3_012 Nordrassil Druid
        g = NewGame(CardClass.DRUID);
        Play(g, Give(g.Player1, "CS3_012"));
        var sp = Give(g.Player1, "CS2_012");
        Check(CostRules.Quote(g.Player1, sp).Amount == Math.Max(0, Cards.FromId("CS2_012").Cost - 3), "CS3_012 discounts next spell by 3");

        // CS3_014 Crimson Clergy (Overheal)
        g = NewGame(CardClass.PRIEST, p1Deck: Deck("CS2_182", "CS2_182"));
        var clergy = Board(g.Player1, "CS3_014");
        int handBefore = g.Player1.HandZone.Count;
        clergy.TakeHeal(g.Player1.Hero, 2);
        Check(g.Player1.HandZone.Count == handBefore + 1, "CS3_014 Overheal draws a card");

        // CS3_016 Reckoning
        g = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
        Play(g, Give(g.Player1, "CS3_016"));
        EndTurn(g);
        var yeti = Board(g.Player2, "CS2_182");
        yeti.IsExhausted = false;
        var atk = g.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source.Id == yeti.Id && t.Target.Id == g.Player1.Hero.Id);
        Check(g.Process(atk), "enemy yeti attacks");
        Check(yeti.IsDead || yeti.Zone != g.Player2.BoardZone, "CS3_016 destroys 4-dmg enemy attacker");

        // CS3_019 Kor'vas Bloodthorn (returns to hand normally; destroyed if Outcast card refills hand to full)
        g = NewGame(CardClass.DEMONHUNTER);
        Play(g, Give(g.Player1, "CS3_019"));
        Play(g, Give(g.Player1, "CS3_017"));
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS3_019"), "CS3_019 returns after playing Outcast card");

        g = NewGame(CardClass.DEMONHUNTER, p1Deck: Deck("CS2_182", "CS2_182", "CS2_182"));
        Play(g, Give(g.Player1, "CS3_019"));
        for (int i = 0; i < 9; i++) Give(g.Player1, "CS2_231");
        var sight = Give(g.Player1, "BT_491"); // Spectral Sight: Outcast draws 2 (9 -> 10, hand full!)
        Play(g, sight);
        Check(!g.Player1.BoardZone.Any(m => m.Card.Id == "CS3_019") && !g.Player1.HandZone.Any(p => p.Card.Id == "CS3_019"),
            "CS3_019 is destroyed when Outcast card fills hand to 10");

        // CS3_021 Enslaved Fel Lord (Cleave)
        Check(Cards.FromId("CS3_021")[CombatRules.Cleave] != 0, "CS3_021 has Cleave tag");

        // CS3_027 Focused Will
        g = NewGame(CardClass.PRIEST);
        var ally = Board(g.Player1, "CS2_182");
        int hp = ally.Health;
        Play(g, Give(g.Player1, "CS3_027"), ally);
        Check(ally.IsSilenced && ally.Health == hp + 3, "CS3_027 silences and gives +3 Health");

        // CS3_029 Pursuit of Justice
        g = NewGame(CardClass.PALADIN);
        Play(g, Give(g.Player1, "CS3_029"));
        var recruit = Board(g.Player1, "CS2_101t");
        g.DeathProcessingAndAuraUpdate();
        Check(recruit.AttackDamage == 2, "CS3_029 buffs Silver Hand Recruits +1 Attack");

        // CS3_001 Aegwynn
        g = NewGame(CardClass.MAGE, p1Deck: Deck("CS2_182"));
        var aeg = Board(g.Player1, "CS3_001");
        aeg.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Generic.Draw(g.Player1);
        var drawn = g.Player1.HandZone.Last();
        Check(drawn.AppliedEnchantments.Any(e => e.Card.Id == "CS3_001e"), "CS3_001 passes legacy to next drawn minion");

        // CS3_013 Shadowed Spirit
        g = NewGame(CardClass.PRIEST);
        int opHp = g.Player2.Hero.Health;
        Board(g.Player1, "CS3_013").Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.Hero.Health == opHp - 3, "CS3_013 DR deals 3 to enemy hero");

        // CS3_015 Selective Breeder
        g = NewGame(CardClass.HUNTER, p1Deck: Deck("CS2_182", "CS2_172"));
        Play(g, Give(g.Player1, "CS3_015"));
        Choose(g, g.Player1, 0);
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_172"), "CS3_015 discovers copy of deck Beast");

        // CS3_017 Gan'arg Glaivesmith
        g = NewGame(CardClass.DEMONHUNTER);
        Play(g, Give(g.Player1, "CS3_017"));
        Check(g.Player1.Hero.AttackDamage == 3, "CS3_017 Outcast gives +3 Hero Attack");

        // CS3_028 Thrive in the Shadows
        g = NewGame(CardClass.PRIEST, p1Deck: Deck("CS2_182", "CS2_004"));
        Play(g, Give(g.Player1, "CS3_028"));
        Choose(g, g.Player1, 0);
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_004"), "CS3_028 draws discovered spell");

        // CS3_031 Alexstrasza the Life-Binder
        g = NewGame(CardClass.MAGE);
        g.Player1.Hero.Damage = 10;
        Play(g, Give(g.Player1, "CS3_031"), g.Player1.Hero);
        Check(g.Player1.Hero.Damage == 2, "CS3_031 heals friendly hero 8");
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "CS3_031"), g.Player2.Hero);
        Check(g.Player2.Hero.Damage == 8, "CS3_031 deals 8 to enemy hero");

        // CS3_032 Onyxia the Broodmother
        g = NewGame(CardClass.MAGE);
        Board(g.Player1, "CS3_032");
        EndTurn(g);
        Check(g.Player1.BoardZone.Count == Game.MAX_MINIONS_ON_BOARD, "CS3_032 fills board with Whelps");

        // CS3_033 Ysera the Dreamer
        g = NewGame(CardClass.MAGE);
        Play(g, Give(g.Player1, "CS3_033"));
        Check(g.Player1.HandZone.Count == 5, "CS3_033 adds 5 Dream cards");

        // CS3_034 Malygos the Spellweaver
        g = NewGame(CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_029", 15).Select(Cards.FromId).ToList());
        Play(g, Give(g.Player1, "CS3_034"));
        Check(g.Player1.HandZone.IsFull, "CS3_034 draws spells until hand is full");

        // CS3_036 Deathwing the Destroyer
        g = NewGame(CardClass.MAGE);
        Board(g.Player1, "CS2_182");
        Board(g.Player2, "CS2_182");
        Give(g.Player1, "CS2_231");
        Give(g.Player1, "CS2_231");
        Give(g.Player1, "CS2_231");
        Play(g, Give(g.Player1, "CS3_036"));
        Check(g.Player1.BoardZone.Count == 1 && g.Player2.BoardZone.Count == 0 && g.Player1.HandZone.Count == 1,
            "CS3_036 destroys other minions and discards 1 per destroyed");
    }

    private static void ProofCoreDeathKnight()
    {
        // RLK_079 Noxious Cadaver
        var g = NewGame(CardClass.DEATHKNIGHT);
        Play(g, Give(g.Player1, "RLK_079"), g.Player2.Hero);
        Check(g.Player1.Hero.Damage == 2 && g.Player2.Hero.Damage == 2, "RLK_079 deals 2 to enemy and self");

        // RLK_082 Deathbringer Saurfang (DR returns costing Health)
        g = NewGame(CardClass.DEATHKNIGHT);
        Board(g.Player1, "RLK_082").Destroy();
        g.DeathProcessingAndAuraUpdate();
        var back = g.Player1.HandZone.Single(p => p.Card.Id == "RLK_082");
        Check(CostRules.Quote(g.Player1, back).Kind == SabberStoneCore.Model.Costs.CostPaymentKind.Health,
            "RLK_082 returned copy costs Health");

        // RLK_085 Lord Marrowgar
        g = NewGame(CardClass.DEATHKNIGHT);
        CorpseRules.Gain(g.Player1, 8);
        Play(g, Give(g.Player1, "RLK_085"));
        Check(g.Player1.BoardZone.Count == 7 && g.Player1.BoardZone.Any(m => m.Card.Id == "RLK_085t" && m.AttackDamage >= 3),
            "RLK_085 fills board with Rush Golems and buffs overflow +2/+2");

        // RLK_101 Defrost
        g = NewGame(CardClass.DEATHKNIGHT);
        CorpseRules.Gain(g.Player1, 2);
        Play(g, Give(g.Player1, "RLK_101"));
        Check(g.Player1.HandZone.Count == 2 && CorpseRules.Available(g.Player1) == 0, "RLK_101 spends 2 Corpses to draw 2");

        // RLK_115 Repulsive Gargantuan blocks enemy healing
        g = NewGame(CardClass.DEATHKNIGHT, CardClass.PRIEST);
        Board(g.Player1, "RLK_115");
        g.Player2.Hero.Damage = 5;
        g.Player2.Hero.TakeHeal(g.Player2.Hero, 3);
        Check(g.Player2.Hero.Damage == 5, "RLK_115 blocks enemy healing");
        var enemyClergy = Board(g.Player2, "CS3_014");
        int handBefore = g.Player2.HandZone.Count;
        enemyClergy.TakeHeal(g.Player2.Hero, 2);
        Check(g.Player2.HandZone.Count == handBefore, "RLK_115 blocks enemy Overheal");

        // RLK_125 Obliterate
        g = NewGame(CardClass.DEATHKNIGHT);
        var enemy = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "RLK_125"), enemy);
        Check(g.Player2.BoardZone.Count == 0 && g.Player1.Hero.Damage == 3, "RLK_125 destroys minion and deals 3 to self");

        // RLK_224 Overseer Frigidara (2 Frost spells -> 2 AoE)
        g = NewGame(CardClass.DEATHKNIGHT, p1Deck: Deck("CS2_182", "RLK_025", "RLK_015"));
        var opM = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "RLK_224"));
        Check(opM.Damage == 2 && g.Player2.Hero.Damage == 2, "RLK_224 deals 2 AoE when drawing 2 Frost spells");

        // RLK_226 Ymirjar Deathbringer
        g = NewGame(CardClass.DEATHKNIGHT);
        CorpseRules.Gain(g.Player1, 3);
        Board(g.Player1, "RLK_226").Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "RLK_226t"), "RLK_226 DR spends 3 Corpses for Risen Ymirjar");

        // RLK_710 Rimefang Sword
        g = NewGame(CardClass.DEATHKNIGHT);
        var spellInHand = Give(g.Player1, "RLK_015");
        int costBefore = spellInHand.Cost;
        Play(g, Give(g.Player1, "RLK_710"));
        g.Player1.Hero.IsExhausted = false;
        var heroAtk = g.Player1.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target.Id == g.Player2.Hero.Id);
        Check(g.Process(heroAtk), "hero attacks with Rimefang Sword");
        Check(spellInHand.Cost == costBefore - 1, "RLK_710 reduces hand spell cost by 1");

        // RLK_715 Runeforging
        g = NewGame(CardClass.DEATHKNIGHT, p1Deck: Deck("CS2_182", "RLK_710"));
        CorpseRules.Gain(g.Player1, 1);
        Play(g, Give(g.Player1, "RLK_715"));
        var w = g.Player1.HandZone.Single(p => p.Card.Id == "RLK_710");
        Check(w.Cost == Cards.FromId("RLK_710").Cost - 1, "RLK_715 draws weapon and discounts by 1");

        // RLK_744 Stitched Giant
        g = NewGame(CardClass.DEATHKNIGHT);
        CorpseRules.Gain(g.Player1, 5);
        CorpseRules.TrySpend(g.Player1, 5);
        var giant = Give(g.Player1, "RLK_744");
        Check(giant.Cost == Cards.FromId("RLK_744").Cost - 5, "RLK_744 costs 1 less per Corpse spent");

        // RLK_753 Bonedigger Geist
        g = NewGame(CardClass.DEATHKNIGHT);
        CorpseRules.Gain(g.Player1, 1);
        Play(g, Give(g.Player1, "RLK_753"));
        var geist = g.Player1.BoardZone.Single(m => m.Card.Id == "RLK_753");
        Check(geist.AttackDamage == 3 && geist.Health == 4, "RLK_753 spends 1 Corpse for +1/+2");
    }

    private static void ProofGifts()
    {
        // GIFT_01 Harth Stonebrew once per game + snapshot/clone safety
        var g = NewGame(CardClass.MAGE);
        Give(g.Player1, "CS2_231");
        Play(g, Give(g.Player1, "GIFT_01"));
        Check(g.Player1.HandZone.Count > 0 && g.Player1[LegacyGiftsCards.HarthUsedTag] == 1,
            "GIFT_01 replaces hand and sets once-per-game flag");
        var snap = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        Check(snap.Player1[LegacyGiftsCards.HarthUsedTag] == 1, "GIFT_01 once-per-game persists across snapshot");
        int countAfter = snap.Player1.HandZone.Count;
        snap.Player1.UsedMana = 0;
        Play(snap, Give(snap.Player1, "GIFT_01"));
        Check(snap.Player1.HandZone.Count == countAfter, "GIFT_01 second play does not replace hand");

        // GIFT_02..GIFT_12 all offer 3 spells and grant Temporary copy
        for (int i = 2; i <= 12; i++)
        {
            string id = $"GIFT_{i:00}";
            var game = NewGame(CardClass.MAGE);
            Play(game, Give(game.Player1, id));
            Check(game.Player1.Choice != null && game.Player1.Choice.Choices.Count == 3, id + " offers 3 spells");
            Choose(game, game.Player1, 0);
            Check(game.Player1.HandZone.Count == 1 && TemporaryRules.IsTemporary(game.Player1.HandZone[0]),
                id + " grants Temporary copy");
        }
    }

    private static void ProofPriestRework()
    {
        var g = NewGame(CardClass.PRIEST);
        var ally = Board(g.Player1, "CS2_182");
        Play(g, Give(g.Player1, "EX1_195"), ally);
        Check(ally.Health == 7, "EX1_195 gives +2 Health");

        var enemy = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "EX1_196"), enemy);
        Check(enemy.AttackDamage == 2, "EX1_196 gives -2 Attack");
        EndTurn(g); EndTurn(g);
        Check(enemy.AttackDamage == 4, "EX1_196 expires at start of your next turn");

        var big = Board(g.Player2, "CS2_200"); // 6/7
        var small = Board(g.Player2, "CS2_182"); // 4/5
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "EX1_197"));
        Check((big.IsDead || big.Zone != g.Player2.BoardZone) && small.Zone == g.Player2.BoardZone,
            "EX1_197 destroys 5+ Attack only");

        var giant = Board(g.Player2, "CS2_200"); // 6/7
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
        Play(g, Give(g.Player1, "EX1_198"), giant);
        var nat = g.Player1.BoardZone.Single(m => m.Card.Id == "EX1_198");
        Check(nat.Health == 8 && giant.Zone != g.Player2.BoardZone, "EX1_198 destroys minion and gains its Health");
    }

    private static void ProofPromoAndReprints()
    {
        // TOY_100 Gnomelia
        var g = NewGame();
        Check(Cards.FromId("TOY_100")[CombatRules.Cleave] != 0, "TOY_100 has Cleave tag");
        var opM = Board(g.Player2, "CS2_182");
        Board(g.Player1, "TOY_100").Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(opM.Damage == 2 && g.Player2.Hero.Damage == 2, "TOY_100 DR deals 2 to all enemies");

        // TOY_101 Night Elf Huntress (3 distinct enemies, skips Immune/Stealth, mid-choice snapshot!)
        g = NewGame();
        var e1 = Board(g.Player2, "CS2_182");
        var e2 = Board(g.Player2, "CS2_182");
        var stealth = Board(g.Player2, "CS2_182");
        stealth.HasStealth = true;
        var immune = Board(g.Player2, "CS2_182");
        immune.IsImmune = true;
        Play(g, Give(g.Player1, "TOY_101"));
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET, "TOY_101 pick 1 uses TARGET choice");
        Check(g.Player1.Choice.Choices.Count == 3 &&
              g.Player1.Choice.Choices.Contains(e1.Id) &&
              g.Player1.Choice.Choices.Contains(e2.Id) &&
              g.Player1.Choice.Choices.Contains(g.Player2.Hero.Id),
            "TOY_101 skips Stealthed and Immune enemy minions");
        int pick1 = g.Player1.Choice.Choices[0];
        Choose(g, g.Player1, 0);
        Check(((ICharacter)g.IdEntityDic[pick1]).Damage == 3, "TOY_101 pick 1 deals 3 to chosen target");
        g = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET &&
              g.Player1.Choice.Choices.Count == 2 &&
              !g.Player1.Choice.Choices.Contains(pick1),
            "TOY_101 pick 2 uses TARGET choice and excludes pick 1 (post-snapshot)");
        int pick2 = g.Player1.Choice.Choices[0];
        Choose(g, g.Player1, 0);
        Check(((ICharacter)g.IdEntityDic[pick2]).Damage == 3, "TOY_101 pick 2 deals 3 to chosen target");
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET &&
              g.Player1.Choice.Choices.Count == 1 &&
              !g.Player1.Choice.Choices.Contains(pick1) &&
              !g.Player1.Choice.Choices.Contains(pick2),
            "TOY_101 pick 3 uses TARGET choice and excludes earlier picks");
        int pick3 = g.Player1.Choice.Choices[0];
        Choose(g, g.Player1, 0);
        Check(((ICharacter)g.IdEntityDic[pick1]).Damage == 3 &&
              ((ICharacter)g.IdEntityDic[pick2]).Damage == 3 &&
              ((ICharacter)g.IdEntityDic[pick3]).Damage == 3 &&
              g.Player2.BoardZone.Sum(m => m.Damage) + g.Player2.Hero.Damage == 9,
            "TOY_101 deals 3 damage individually to 3 distinct enemies");

        // TOY_101 automatic replay randomizes targets across seeds (not stuck on Choices[0])
        var huntressAutoTargets = new HashSet<int>();
        for (int seed = 1; seed <= 20; seed++)
        {
            var autoGame = NewGame(seed: seed * 73 + 11);
            var mA = Board(autoGame.Player2, "CS2_182");
            var mB = Board(autoGame.Player2, "CS2_182");
            var mC = Board(autoGame.Player2, "CS2_182");
            autoGame.Player1[Generic.AutomaticDecisionTag] = 1;
            var autoHuntress = Give(autoGame.Player1, "TOY_101");
            Play(autoGame, autoHuntress);
            int hitsThisSeed = 0;
            if (autoGame.Player2.Hero.Damage == 3) { huntressAutoTargets.Add(autoGame.Player2.Hero.Id); hitsThisSeed++; }
            if (mA.Damage == 3) { huntressAutoTargets.Add(mA.Id); hitsThisSeed++; }
            if (mB.Damage == 3) { huntressAutoTargets.Add(mB.Id); hitsThisSeed++; }
            if (mC.Damage == 3) { huntressAutoTargets.Add(mC.Id); hitsThisSeed++; }
            Check(hitsThisSeed == 3 && autoGame.Player2.BoardZone.Sum(m => m.Damage) + autoGame.Player2.Hero.Damage == 9,
                "TOY_101 automatic replay hits 3 distinct targets for 3 each");
        }
        Check(huntressAutoTargets.Count == 4,
            "TOY_101 automatic replay randomizes across all 4 valid targets (got " + huntressAutoTargets.Count + ")");

        // TOY_101 also skips Immune/Stealthed enemy hero
        g = NewGame();
        g.Player2.Hero.IsImmune = true;
        var validOnly = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "TOY_101"));
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET && g.Player1.Choice.Choices.Count == 1,
            "TOY_101 skips Immune enemy hero with TARGET choice");
        Choose(g, g.Player1, 0);
        Check(validOnly.Damage == 3 && g.Player2.Hero.Damage == 0 && g.Player1.Choice == null,
            "TOY_101 hits only valid target once without double-hit or softlock");

        // TOY_101 stops cleanly if lethal happens mid-battlecry
        g = NewGame();
        g.Player2.Hero.Damage = g.Player2.Hero.Health - 3;
        Board(g.Player2, "CS2_182");
        Board(g.Player2, "CS2_120");
        Play(g, Give(g.Player1, "TOY_101"));
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET, "TOY_101 lethal case opens TARGET choice");
        int oppHeroId = g.Player2.Hero.Id;
        Check(g.Player1.Choice.Choices.Contains(oppHeroId), "TOY_101 offers enemy hero directly");
        Choose(g, g.Player1, g.Player1.Choice.Choices.IndexOf(oppHeroId));
        Check(g.Player2.Hero.IsDead && g.Player1.Choice == null,
            "TOY_101 kills enemy hero mid-battlecry without crash or softlock");

        // TOY_102 Footman
        g = NewGame();
        var left = Board(g.Player1, "CS2_182");
        Board(g.Player1, "TOY_102");
        g.DeathProcessingAndAuraUpdate();
        Check(left[GameTag.IMMUNE_WHILE_ATTACKING] > 0, "TOY_102 grants Immune While Attacking to adjacent minion");

        // TOY_103 Warsong Grunt
        g = NewGame();
        var grunt = Board(g.Player1, "TOY_103");
        grunt.IsExhausted = false;
        var wisp = Board(g.Player2, "CS2_231");
        var atk = g.Player1.Options().First(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source.Id == grunt.Id && t.Target.Id == wisp.Id);
        Check(g.Process(atk), "TOY_103 attacks wisp");
        Check(!grunt.IsExhausted, "TOY_103 may attack again after killing minion");

        // WON_113 Champions of Azeroth (Alliance & Horde)
        foreach (string branch in new[] { "WON_113a", "WON_113b" })
        {
            g = NewGame();
            Play(g, Give(g.Player1, "WON_113"));
            ChooseById(g, g.Player1, branch);
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(p => p.Card.Rarity == Rarity.LEGENDARY),
                "WON_113 " + branch + " gives 2 Legendary Champions");
        }

        // WON_145 Avatar of Hearthstone
        g = NewGame();
        Play(g, Give(g.Player1, "WON_145"));
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "WON_145"), "WON_145 plays Standard Pack without error");

        // CORE_VAN_EX1_572 Ysera (2 Dream cards)
        g = NewGame();
        Board(g.Player1, "CORE_VAN_EX1_572");
        EndTurn(g);
        Check(g.Player1.HandZone.Count == 2, "CORE_VAN_EX1_572 adds 2 Dream cards at end of turn");

        // LEG_TTN_908 Crusader Aura mirrors TTN_908
        Check(Cards.FromId("LEG_TTN_908").Power == Cards.FromId("TTN_908").Power, "LEG_TTN_908 shares Power with TTN_908");
        foreach (string id in new[] { "TTN_908", "LEG_TTN_908" })
        {
            g = NewGame(CardClass.PALADIN);
            var crusader = (Spell)Give(g.Player1, id);
            Play(g, crusader);
            Check(AuraSpellRules.IsActive(crusader) && AuraSpellRules.Remaining(crusader) == 3, id + " is active for three turns");
            var attacker = Board(g.Player1, "CS2_182");
            attacker.IsExhausted = false;
            attacker.BoardEntryTurn = 0;
            Check(g.Process(MinionAttackTask.Any(g.Player1, attacker, g.Player2.Hero)), id + ": attack");
            Check(attacker.AttackDamage == 6 && attacker.BaseHealth == 6 && g.Player2.Hero.Damage == 6, id + " gives an attacking minion +2/+1");
            for (int turn = 2; turn >= 0; turn--)
            {
                EndTurn(g);
                Check(AuraSpellRules.Remaining(crusader) == turn && AuraSpellRules.IsActive(crusader) == turn > 0, $"{id} has {turn} turns left");
                EndTurn(g);
            }
        }
        // Every printing of a timed Aura needs its duration, not only the card it copies.
        var auras = Cards.All.Where(c => c.Implemented && c.Type == CardType.SPELL && c[(GameTag)3429] == 1).ToArray();
        Check(auras.Length >= 16, "timed Auras found: " + auras.Length);
        foreach (var aura in auras)
        {
            g = NewGame(CardClass.PALADIN);
            var installed = AuraSpellRules.Install((Spell)Entity.FromCard(g.Player1, aura, zone: g.Player1.SetasideZone));
            Check(AuraSpellRules.IsActive(installed) && AuraSpellRules.Remaining(installed) > 0, aura.Id + " can be put into play");
        }
    }

    private static void ProofBobAllFourActionsAndSnapshots()
    {
        // Action 1: Freeze the Shop
        var g = NewGame();
        var em = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "BG31_BOB"));
        var cloned = g.CloneExact(history: true);
        var snap = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        ChooseById(snap, snap.Player1, "BG31_BOBt");
        Check(snap.Player2.BoardZone.Single().IsFrozen, "BG31_BOBt freezes enemy minions (post-snapshot)");
        ChooseById(cloned, cloned.Player1, "BG31_BOBt");
        Check(cloned.Player2.BoardZone.Single().IsFrozen, "BG31_BOBt freezes enemy minions (post-clone)");

        // Action 2: Recruit a Minion (+3 Coins to opponent; skips Stealth/Immune; TARGET choice + mid-choice snapshot)
        g = NewGame();
        Board(g.Player2, "CS2_182");
        var hiddenOp = Board(g.Player2, "CS2_200");
        hiddenOp.HasStealth = true;
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt2");
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET &&
              g.Player1.Choice.Choices.Count == 1 &&
              g.IdEntityDic[g.Player1.Choice.Choices[0]].Card.Id == "CS2_182",
            "BG31_BOBt2 skips Stealthed enemy minions and uses TARGET choice");
        g = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET, "BG31_BOBt2 retains TARGET choice post-snapshot");
        Choose(g, g.Player1, 0);
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_182") &&
              g.Player2.HandZone.Count(p => p.Card.Id == "GAME_005") == 3,
            "BG31_BOBt2 copies enemy minion to hand and gives opponent 3 Coins");

        // Action 2: Recruit offers duplicate enemy minions by distinct entity IDs (before and after snapshot)
        g = NewGame();
        var dup1 = Board(g.Player2, "CS2_182");
        var dup2 = Board(g.Player2, "CS2_182");
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt2");
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET &&
              g.Player1.Choice.Choices.Count == 2 &&
              g.Player1.Choice.Choices.Contains(dup1.Id) &&
              g.Player1.Choice.Choices.Contains(dup2.Id),
            "BG31_BOBt2 offers both identical enemy minions by distinct entity IDs");
        g = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET &&
              g.Player1.Choice.Choices.Count == 2 &&
              g.Player1.Choice.Choices.Contains(dup1.Id) &&
              g.Player1.Choice.Choices.Contains(dup2.Id),
            "BG31_BOBt2 retains both distinct duplicate entity IDs post-snapshot");
        Choose(g, g.Player1, 1);
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "CS2_182") &&
              g.Player2.HandZone.Count(p => p.Card.Id == "GAME_005") == 3,
            "BG31_BOBt2 picking second duplicate copies minion and gives opponent 3 Coins");

        // Action 2: Recruit automatic replay randomizes target across seeds (real BG31_BOB recipe)
        var bobRecruitPicks = new HashSet<string>();
        for (int seed = 1; seed <= 80 && bobRecruitPicks.Count < 3; seed++)
        {
            var autoBob = NewGame(seed: seed * 97 + 5);
            Board(autoBob.Player2, "CS2_182");
            Board(autoBob.Player2, "CS2_120");
            Board(autoBob.Player2, "CS2_200");
            autoBob.Player1[Generic.AutomaticDecisionTag] = 1;
            Play(autoBob, Give(autoBob.Player1, "BG31_BOB"));
            if (autoBob.Player2.HandZone.Count(p => p.Card.Id == "GAME_005") == 3)
            {
                foreach (var h in autoBob.Player1.HandZone)
                    if (h.Card.Id == "CS2_182" || h.Card.Id == "CS2_120" || h.Card.Id == "CS2_200")
                        bobRecruitPicks.Add(h.Card.Id);
            }
        }
        Check(bobRecruitPicks.Count == 3,
            "BG31_BOBt2 automatic replay randomizes across all 3 enemy minions (got " + bobRecruitPicks.Count + ")");

        // Action 2: Recruit with empty enemy board (0 Coins, no softlock)
        g = NewGame();
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt2");
        Check(g.Player1.Choice == null && g.Player2.HandZone.Count == 0,
            "BG31_BOBt2 on empty enemy board gives 0 Coins and does not softlock");

        // Action 2: Recruit an enemy Bob the Bartender (no BG31_BOB prefix rejection)
        g = NewGame();
        Board(g.Player2, "BG31_BOB");
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt2");
        Check(g.Player1.Choice.ChoiceType == ChoiceType.TARGET, "BG31_BOBt2 enemy Bob uses TARGET choice");
        ChooseById(g, g.Player1, "BG31_BOB");
        Check(g.Player1.HandZone.Any(p => p.Card.Id == "BG31_BOB") &&
              g.Player2.HandZone.Count(p => p.Card.Id == "GAME_005") == 3,
            "BG31_BOBt2 recruits enemy Bob the Bartender and gives opponent 3 Coins");

        // Action 3: Refresh the Tavern (Discover 3-cost Class/Neutral minion + refresh 3 mana)
        g = NewGame(CardClass.MAGE);
        int discoversBefore = g.HistoryFacts.Query.Discoveries().Count();
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt3");
        foreach (int offerId in g.Player1.Choice.Choices)
        {
            Card offer = g.IdEntityDic[offerId].Card;
            Check(offer.Class == CardClass.NEUTRAL || CardClassRules.IsAllowedInDeck(offer, CardClass.MAGE),
                "BG31_BOBt3 offer is Mage or Neutral: " + offer.Id);
        }
        Choose(g, g.Player1, 0);
        Check(g.HistoryFacts.Query.Discoveries().Count() == discoversBefore + 1,
            "BG31_BOBt3 records a Discover fact");
        Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Cost == 3 && g.Player1.RemainingMana >= 7,
            "BG31_BOBt3 discovers 3-Cost minion and refreshes 3 mana");

        // Action 4: Find a Triple (draw minion + 2 copies)
        g = NewGame(p1Deck: Deck("CS2_182"));
        Play(g, Give(g.Player1, "BG31_BOB"));
        ChooseById(g, g.Player1, "BG31_BOBt4");
        Check(g.Player1.HandZone.Count(p => p.Card.Id == "CS2_182") == 3,
            "BG31_BOBt4 draws a minion and adds 2 copies");
    }

    private static void ProofAiSoak()
    {
        var showcase = new[]
        {
            "BG31_BOB", "BG31_BOB", "GIFT_01", "GIFT_02", "GIFT_03", "GIFT_04", "GIFT_05", "GIFT_06",
            "GIFT_07", "GIFT_08", "GIFT_09", "GIFT_10", "GIFT_11", "GIFT_12",
            "WON_113", "WON_145", "RLK_085", "CS3_014", "CS3_005", "CS3_031", "CS3_032", "CS3_033",
            "CS3_034", "CS3_036", "TOY_100", "TOY_101", "TOY_102", "TOY_103", "CS3_003", "EX1_198"
        };
        for (int seed = 1; seed <= 4; seed++)
        {
            var g = new Game(new GameConfig
            {
                RandomSeed = 100 + seed,
                StartPlayer = 1,
                Shuffle = true,
                SkipMulligan = true,
                Logging = false,
                History = true,
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                EnableCorpses = true,
                Player1HeroClass = CardClass.DEATHKNIGHT,
                Player2HeroClass = CardClass.PALADIN,
                Player1Deck = showcase.Select(Cards.FromId).ToList(),
                Player2Deck = showcase.Select(Cards.FromId).ToList(),
            });
            g.StartGame();
            var rng = new Random(200 + seed);
            for (int step = 0; step < 300 && g.State != State.COMPLETE; step++)
            {
                var actor = g.Player1.Choice != null ? g.Player1 : g.Player2.Choice != null ? g.Player2 : g.CurrentPlayer;
                if (actor.Choice != null)
                {
                    int pick = actor.Choice.Choices[rng.Next(actor.Choice.Choices.Count)];
                    var pending = g.GetPendingDecisions();
                    if (pending.Count > 0)
                    {
                        var v = pending.Single();
                        Check(g.TryAnswer(new DecisionAnswer(v.Id, v.ControllerId, new[] { pick }), out var err),
                            "soak answer: " + err);
                    }
                    else
                        Check(g.Process(ChooseTask.Pick(actor, pick)), "soak choose");
                    continue;
                }
                var opts = actor.Options().Where(o => o.PlayerTaskType != PlayerTaskType.CONCEDE).ToList();
                var nonEnd = opts.Where(o => o.PlayerTaskType != PlayerTaskType.END_TURN).ToList();
                var chosen = nonEnd.Count > 0 ? nonEnd[rng.Next(nonEnd.Count)] : opts.First(o => o.PlayerTaskType == PlayerTaskType.END_TURN);
                Check(g.Process(chosen), "soak step " + chosen.PlayerTaskType);
            }
        }
    }
}
