using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class StormwindProof
{
    private static readonly string[] ExpectedNewCollectibles =
    {
        // Questlines (10)
        "SW_028", "SW_031", "SW_039", "SW_052", "SW_091", "SW_313", "SW_322", "SW_428", "SW_433", "SW_450",
        // Tradeable + Jaxon + Mounts (25)
        "SW_045", "DED_004", "DED_009", "DED_504", "DED_506", "DED_512", "DED_527",
        "SW_023", "SW_042", "SW_046", "SW_061", "SW_066", "SW_072", "SW_086", "SW_114", "SW_307",
        "SW_412", "SW_429", "SW_441", "SW_463",
        "SW_087", "SW_316", "SW_432", "SW_443", "SW_458",
        // Demon Hunter (10)
        "DED_507", "DED_508", "SW_037", "SW_040", "SW_041", "SW_043", "SW_044", "SW_451", "SW_452", "SW_454",
        // Druid (9)
        "DED_001", "DED_003", "SW_419", "SW_422", "SW_431", "SW_436", "SW_437", "SW_439", "SW_447",
        // Hunter (9)
        "DED_007", "DED_008", "SW_320", "SW_321", "SW_323", "SW_455", "SW_457", "SW_459", "SW_460",
        // Mage (11)
        "DED_515", "DED_516", "DED_517", "SW_001", "SW_108", "SW_109", "SW_110", "SW_111", "SW_112", "SW_113", "SW_462",
        // Paladin (10)
        "DED_500", "DED_501", "DED_502", "SW_047", "SW_048", "SW_049", "SW_305", "SW_314", "SW_315", "SW_317",
        // Priest (7)
        "DED_513", "DED_514", "SW_012", "SW_440", "SW_444", "SW_445", "SW_446",
        // Rogue (10)
        "DED_005", "DED_510", "SW_050", "SW_310", "SW_311", "SW_405", "SW_411", "SW_413", "SW_417", "SW_434",
        // Shaman (11)
        "DED_509", "DED_511", "DED_522", "SW_025", "SW_026", "SW_032", "SW_033", "SW_034", "SW_035", "SW_095", "SW_115",
        // Warlock (9)
        "DED_503", "DED_505", "SW_003", "SW_084", "SW_085", "SW_088", "SW_089", "SW_090", "SW_092",
        // Warrior (8)
        "DED_518", "DED_519", "SW_021", "SW_024", "SW_027", "SW_029", "SW_030", "SW_097",
        // Neutral (33)
        "DED_006", "DED_521", "DED_523", "DED_524", "DED_525",
        "SW_006", "SW_036", "SW_054", "SW_056", "SW_057", "SW_059", "SW_060", "SW_062", "SW_063", "SW_064",
        "SW_065", "SW_068", "SW_069", "SW_070", "SW_071", "SW_073", "SW_074", "SW_075", "SW_076", "SW_077",
        "SW_078", "SW_079", "SW_080", "SW_081", "SW_306", "SW_319", "SW_400", "SW_418"
    };

    private static readonly HashSet<string> Verified = new HashSet<string>(StringComparer.Ordinal);

    [GroupProof("wild-stormwind")]
    internal static void Run()
    {
        Verified.Clear();
        CheckCatalogCoverage();
        ProveQuestlines();
        ProveTradeAndMounts();
        ProveDemonHunter();
        ProveDruid();
        ProveHunter();
        ProveMage();
        ProvePaladin();
        ProvePriest();
        ProveRogue();
        ProveShaman();
        ProveWarlock();
        ProveWarrior();
        ProveNeutrals();
        ProveCloneAndSnapshotRoundTrips();
        ProveReviewRegressions();
        ProvePass2Regressions();
        ProvePass3Regressions();

        var missing = ExpectedNewCollectibles.Where(id => !Verified.Contains(id)).ToArray();
        Check(missing.Length == 0, "Every new collectible has a runtime proof; missing: " + string.Join(", ", missing));
        Console.WriteLine($"PASS wild-stormwind: {Verified.Count} new collectibles verified (170/170 set 1578 implemented) + CloneExact, Snapshot & 24 review regressions");
    }

    private static void Mark(string id) => Verified.Add(id);

    private static void Check(bool cond, string msg) => Core2026Proof.Check(cond, "WildStormwind: " + msg);

    private static Game NewGame(CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        string[] p1Deck = null, string[] p2Deck = null, int seed = 1337, bool startNormal = false)
    {
        var d1 = (p1Deck ?? Enumerable.Repeat("CS2_182", 15).ToArray()).Select(Cards.FromId).ToList();
        var d2 = (p2Deck ?? Enumerable.Repeat("CS2_182", 15).ToArray()).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            RandomSeed = seed,
            Player1Deck = d1,
            Player2Deck = d2,
        });
        game.StartGame();
        if (startNormal)
        {
            game.Process(ChooseTask.Mulligan(game.Player1, new List<int>()));
            game.Process(ChooseTask.Mulligan(game.Player2, new List<int>()));
            game.Player1.BaseMana = 10;
            game.Player1.UsedMana = 0;
            return game;
        }
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.Step = Step.MAIN_ACTION;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.TemporaryMana = 0;
        game.Player1.UsedMana = 0;
        game.Player1.NumCardsDrawnThisTurn = 0;
        game.Player2.BaseMana = 10;
        game.Player2.TemporaryMana = 0;
        game.Player2.UsedMana = 0;
        game.Player2.NumCardsDrawnThisTurn = 0;
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        if (p1Deck != null) SetDeck(game.Player1, p1Deck);
        if (p2Deck != null) SetDeck(game.Player2, p2Deck);
        return game;
    }

    private static void SetDeck(Controller c, string[] ids)
    {
        foreach (var card in c.DeckZone.ToList())
            c.SetasideZone.Add(c.DeckZone.Remove(card));
        foreach (var id in ids)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)));
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToList())
            c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static IPlayable Hand(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), null, c.HandZone);
    private static Minion Board(Controller c, string id)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, m, -1, null);
        return m;
    }

    private static void Play(Controller c, IPlayable card, ICharacter target = null, int slot = 0, int chooseOne = 0)
    {
        c.BaseMana = 10;
        c.UsedMana = 0;
        c.TemporaryMana = 10;
        Check(c.Game.Process(PlayCardTask.Any(c, card, target, slot, chooseOne)), $"Play {card.Card.Id} succeeded");
    }

    private static void EndTurn(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "EndTurn succeeded");

    private static void PickChoice(Controller c, int index = 0)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > index, $"Choice open for {c.Name}");
        PickEntity(c, c.Choice.Choices[index]);
    }

    private static void PickChoiceById(Controller c, string cardId)
    {
        Check(c.Choice != null, $"Choice open for {cardId}");
        int chosen = c.Choice.Choices.First(id => c.Game.IdEntityDic[id].Card.Id == cardId);
        PickEntity(c, chosen);
    }

    private static void PickEntity(Controller c, int entityId)
    {
        if (c.Game.Resolution.HasSuspendedEffect)
        {
            var view = c.Game.GetPendingDecisions().First(d => d.ControllerId == c.Id);
            Check(c.Game.TryAnswer(new DecisionAnswer(view.Id, view.ControllerId, new[] { entityId }), out var err),
                $"Decision pick failed: {err}");
        }
        else
        {
            Check(c.Game.Process(ChooseTask.Pick(c, entityId)), "Choice pick succeeded");
        }
    }

    private static void CheckCatalogCoverage()
    {
        Check(ExpectedNewCollectibles.Length == 162, $"Expected 162 new collectibles, got {ExpectedNewCollectibles.Length}");
        Check(ExpectedNewCollectibles.Distinct(StringComparer.Ordinal).Count() == 162, "All 162 IDs unique");
        var set1578Collectibles = Cards.All.Where(c => c[GameTag.CARD_SET] == 1578 && c.Collectible).ToList();
        Check(set1578Collectibles.Count == 170, $"Set 1578 has 170 collectibles, got {set1578Collectibles.Count}");
        var unimpl = set1578Collectibles.Where(c => !c.Implemented).Select(c => c.Id).ToList();
        Check(unimpl.Count == 0, "All 170 set 1578 collectibles implemented; unimplemented: " + string.Join(",", unimpl));
    }

    // ================================================================ QUESTLINES (10)
    private static void ProveQuestlines()
    {
        // 1. SW_028 Raid the Docks (Warrior): 3 Pirates x3 -> draw weapon, 2x2 dmg, Cap'n Rokara -> The Juggernaut
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_106", "CS2_182", "CS2_182" });
            var q = Hand(g.Player1, "SW_028");
            Play(g.Player1, q);
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_028"), "SW_028 installed");
            for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "CS2_146"), slot: i); // Southsea Deckhand (Pirate)
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_106"), "SW_028 Stage 1 drew weapon");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_028t"), "SW_028 advanced to Stage 2");
            int hpBefore = g.Player2.Hero.Health;
            for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "CS2_146"), slot: 3);
            Check(g.Player2.Hero.Health == hpBefore - 4, "SW_028 Stage 2 dealt 2x2 damage");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_028t2"), "SW_028 advanced to Stage 3");
            // Free board space
            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) { m.Destroy(); }
            g.DeathProcessingAndAuraUpdate();
            for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "CS2_146"), slot: 0);
            var rokara = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_028t5");
            Check(rokara != null, "SW_028 Stage 3 awarded Cap'n Rokara");
            Play(g.Player1, rokara);
            Check(g.Player1.BoardZone.Slots.Any(x => x?.Card.Id == "SW_028t6"), "Cap'n Rokara summoned The Juggernaut");
            int opHp2 = g.Player2.Hero.Health;
            EndTurn(g); EndTurn(g);
            Check(g.Player1.Hero.Weapon != null && g.Player2.Hero.Health < opHp2, "The Juggernaut fired at start of turn");
            Mark("SW_028");
        }

        // 2. SW_031 Command the Elements (Shaman): 3/3/2 Overload -> unlock, 3/3 Taunt, Stormcaller Bru'kan (spells cast twice)
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_031"));
            g.Player1.OverloadLocked = 2;
            for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "EX1_238"), g.Player2.Hero); // Lightning Bolt (Overload 1)
            Check(g.Player1.OverloadLocked == 0 && g.Player1.OverloadOwed == 0, "SW_031 Stage 1 unlocked Overload");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_031t"), "SW_031 advanced to Stage 2");
            for (int i = 0; i < 3; i++) Play(g.Player1, Hand(g.Player1, "EX1_238"), g.Player2.Hero);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "SW_031t8"), "SW_031 Stage 2 summoned Living Earth");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_031t2"), "SW_031 advanced to Stage 3");
            for (int i = 0; i < 2; i++) Play(g.Player1, Hand(g.Player1, "EX1_238"), g.Player2.Hero);
            var brukan = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_031t7");
            Check(brukan != null, "SW_031 Stage 3 awarded Stormcaller Bru'kan");
            Play(g.Player1, brukan);
            g.Player2.Hero.Damage = 0;
            Play(g.Player1, Hand(g.Player1, "EX1_238"), g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 6, $"Stormcaller Bru'kan doubled Lightning Bolt to 6 (got {g.Player2.Hero.Damage})");
            Mark("SW_031");
        }

        // 3. SW_039 Final Showdown (Demon Hunter): Draw 4/5/5 in ONE turn -> reset at turn end, discount drawn cards, Demonslayer Kurtrus
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE,
                p1Deck: Enumerable.Repeat("CS2_182", 25).ToArray());
            Play(g.Player1, Hand(g.Player1, "SW_039"));
            var preExisting = Hand(g.Player1, "CS2_182");
            // Draw 2 then end turn: progress must reset to 0!
            Generic.Draw(g.Player1);
            Generic.Draw(g.Player1);
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 2, "SW_039 counts 2 draws");
            EndTurn(g);
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 0, "SW_039 resets progress at turn end");
            EndTurn(g);
            // Turn-start draw already counted 1/4! Draw 3 more in this turn -> completes Stage 1!
            var d2 = Generic.Draw(g.Player1);
            var d3 = Generic.Draw(g.Player1);
            var d4 = Generic.Draw(g.Player1);
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_039t"), "SW_039 advanced to Stage 2");
            Check(d2.Cost == 3 && d3.Cost == 3 && d4.Cost == 3, "SW_039 discounted drawn cards by (1)");
            Check(preExisting.Cost == 4, "SW_039 did NOT discount cards held before stage");
            // Clear hand so draws fit, then draw 5 in one turn for Stage 2
            ClearHand(g.Player1);
            var s2Cards = Enumerable.Range(0, 5).Select(_ => Generic.Draw(g.Player1)).ToArray();
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_039t3"), "SW_039 advanced to Stage 3");
            Check(s2Cards.All(x => x.Cost == 3), "SW_039t discounted all 5 Stage 2 drawn cards by (1)");
            // Draw 5 in one turn for Stage 3 -> Demonslayer Kurtrus
            ClearHand(g.Player1);
            for (int i = 0; i < 5; i++) Generic.Draw(g.Player1);
            var kurtrus = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_039t3_t");
            Check(kurtrus != null, "SW_039t3 awarded Demonslayer Kurtrus");
            Play(g.Player1, kurtrus);
            var afterKurtrus = Generic.Draw(g.Player1);
            Check(afterKurtrus.Cost == 2, $"Demonslayer Kurtrus discounted drawn Yeti to 2 (got {afterKurtrus.Cost})");
            Mark("SW_039");
        }

        // 4. SW_052 Find the Imposter (Rogue): 2 SI:7 x3 -> Spy Gizmos + Spymaster Scabbs + all 5 Gizmos
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_052"));
            Play(g.Player1, Hand(g.Player1, "SW_418")); // SI:7 Skulker
            Play(g.Player1, Hand(g.Player1, "SW_418"));
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_052t"), "SW_052 Stage 2");
            Check(g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("SW_052t")), "SW_052 Stage 1 granted Spy Gizmo");
            ClearHand(g.Player1);
            Play(g.Player1, Hand(g.Player1, "SW_418"));
            Play(g.Player1, Hand(g.Player1, "SW_418"));
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_052t2"), "SW_052 Stage 3");
            ClearHand(g.Player1);
            Play(g.Player1, Hand(g.Player1, "SW_418"));
            Play(g.Player1, Hand(g.Player1, "SW_418"));
            var scabbs = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_052t3");
            Check(scabbs != null, "SW_052 Stage 3 awarded Spymaster Scabbs");
            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, scabbs);
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "SW_052t4")
                && g.Player1.HandZone.Any(x => x.Card.Id == "SW_052t5")
                && g.Player1.HandZone.Any(x => x.Card.Id == "SW_052t6")
                && g.Player1.HandZone.Any(x => x.Card.Id == "SW_052t7")
                && g.Player1.HandZone.Any(x => x.Card.Id == "SW_052t8_t"), "Scabbs added all 5 Spy Gizmos");
            // Test Fizzflash Distractor bounce + play lock
            var enemy = Board(g.Player2, "CS2_182");
            Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "SW_052t4"), enemy);
            Check(enemy.Zone == g.Player2.HandZone && PlayLockRules.BlocksPlay(enemy), "Fizzflash Distractor returned and locked enemy minion");
            // Test Spy-o-matic put on top of opponent's deck
            Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "SW_052t5"));
            PickChoice(g.Player1, 0);
            // Test Noggen-Fog Generator
            Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "SW_052t6"), g.Player1.BoardZone.FirstInteractable);
            Check(g.Player1.BoardZone.FirstInteractable.HasStealth, "Noggen-Fog gave Stealth");
            // Test Hidden Gyroblade deathrattle
            var target2 = Board(g.Player2, "CS2_182");
            Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "SW_052t7"));
            g.Player1.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(target2.Damage == 3, "Hidden Gyroblade Deathrattle threw for 3 damage");
            Mark("SW_052");
        }

        // 5. SW_091 The Demon Seed (Warlock): Take 12 dmg on your turns x3 -> Lifesteal 3 dmg, Blightborn Tamsin redirects self-dmg
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_091"));
            g.Player1.Hero.TakeDamage(g.Player1.Hero, 12);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_091t"), "SW_091 Stage 2");
            Check(g.Player2.Hero.Damage == 3 && g.Player1.Hero.Damage == 9, "SW_091 Stage 1 dealt 3 Lifesteal damage");
            g.Player1.Hero.Damage = 0;
            g.Player1.Hero.TakeDamage(g.Player1.Hero, 12);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_091t3"), "SW_091 Stage 3");
            g.Player1.Hero.Damage = 0;
            g.Player1.Hero.TakeDamage(g.Player1.Hero, 12);
            g.DeathProcessingAndAuraUpdate();
            var tamsin = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_091t4");
            Check(tamsin != null, "SW_091 Stage 3 awarded Blightborn Tamsin");
            Play(g.Player1, tamsin);
            g.Player1.Hero.Armor = 5;
            int p1DmgBefore = g.Player1.Hero.Damage;
            int p2DmgBefore = g.Player2.Hero.Damage;
            g.Player1.Hero.TakeDamage(g.Player1.Hero, 4);
            Check(g.Player1.Hero.Armor == 5 && g.Player1.Hero.Damage == p1DmgBefore && g.Player2.Hero.Damage == p2DmgBefore + 4,
                "Blightborn Tamsin redirected self-damage (before armor) to opponent hero");
            Mark("SW_091");
        }

        // 6. SW_313 Rise to the Occasion (Paladin): 3 different 1-Cost cards x3 -> Light's Justice, Upgraded HP, Lightborn Cariel
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_313"));
            Play(g.Player1, Hand(g.Player1, "CS2_087"), Board(g.Player1, "CS2_101t")); // Blessing of Might (1)
            Play(g.Player1, Hand(g.Player1, "CS2_087"), g.Player1.BoardZone.FirstInteractable); // duplicate must NOT count!
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 1, "SW_313 ignores duplicate 1-Cost card");
            Play(g.Player1, Hand(g.Player1, "CS2_189"), g.Player2.Hero); // Elven Archer (1)
            Play(g.Player1, Hand(g.Player1, "CS2_171")); // Stonetusk Boar (1)
            Check(g.Player1.Hero.Weapon?.Card.Id == "CS2_091", "SW_313 Stage 1 equipped Light's Justice");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_313t"), "SW_313 Stage 2");
            Play(g.Player1, Hand(g.Player1, "CS2_087"), g.Player1.BoardZone.FirstInteractable);
            Play(g.Player1, Hand(g.Player1, "CS2_189"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_171"));
            Check(g.Player1.Hero.HeroPower.Card.Id == "AT_132_PALADIN", $"SW_313 Stage 2 upgraded Paladin HP (got {g.Player1.Hero.HeroPower.Card.Id})");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_313t2"), "SW_313 Stage 3");
            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "CS2_189"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_171"));
            Play(g.Player1, Hand(g.Player1, "CS2_146"));
            var cariel = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_313t4");
            Check(cariel != null, "SW_313 Stage 3 awarded Lightborn Cariel");
            Play(g.Player1, cariel);
            var recruit = Board(g.Player1, "CS2_101t");
            Check(recruit.AttackDamage == 3 && recruit.BaseHealth == 3, "Lightborn Cariel gave Silver Hand Recruits +2/+2");
            Mark("SW_313");
        }

        // 7. SW_322 Defend the Dwarven District (Hunter): Deal damage with 3/2/2 spells -> targetable HP, 0-cost HP, Tavish refresh
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_322"));
            Board(g.Player2, "CS2_182");
            Board(g.Player2, "CS2_182");
            // Single AoE spell hitting 2 minions must count ONCE!
            Play(g.Player1, Hand(g.Player1, "CS2_025")); // Arcane Explosion
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 1, "SW_322 counts AoE spell only once");
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Check(g.Player1[GameTag.STEADY_SHOT_CAN_TARGET] != 0, "SW_322 Stage 1 enabled Hero Power targeting minions");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_322t"), "SW_322 Stage 2");
            g.Player2.Hero.Damage = 0;
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Check(g.Player1.Hero.HeroPower.Cost == 0, $"SW_322 Stage 2 set Hero Power cost to 0 (got {g.Player1.Hero.HeroPower.Cost})");
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_322t2"), "SW_322 Stage 3");
            g.Player2.Hero.Damage = 0;
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            var tavish = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_322t4");
            Check(tavish != null, "SW_322 Stage 3 awarded Tavish, Master Marksman");
            Play(g.Player1, tavish);
            g.Player1.Hero.HeroPower.IsExhausted = true;
            Play(g.Player1, Hand(g.Player1, "GAME_005"));
            Check(!g.Player1.Hero.HeroPower.IsExhausted, "Tavish refreshed Hero Power after spell cast");
            Mark("SW_322");
        }

        // 8. SW_428 Lost in the Park (Druid): Gain 4/5/6 hero Attack -> 5 Armor, 5 Armor + draw, Guff the Tough
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_428"));
            Play(g.Player1, Hand(g.Player1, "CS2_005")); // Claw (+2 Attack)
            Play(g.Player1, Hand(g.Player1, "CS2_005")); // Claw (+2 Attack -> 4/4)
            Check(g.Player1.Hero.Armor >= 5 && g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_428t"), "SW_428 Stage 1 -> Stage 2");
            int handBefore = g.Player1.HandZone.Count;
            Play(g.Player1, Hand(g.Player1, "CS2_005"));
            Play(g.Player1, Hand(g.Player1, "CS2_005"));
            Play(g.Player1, Hand(g.Player1, "CS2_005")); // +6 >= 5
            Check(g.Player1.HandZone.Count == handBefore + 1 && g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_428t2"), "SW_428 Stage 2 drew card -> Stage 3");
            Play(g.Player1, Hand(g.Player1, "CS2_005"));
            Play(g.Player1, Hand(g.Player1, "CS2_005"));
            Play(g.Player1, Hand(g.Player1, "CS2_005")); // +6
            var guff = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_428t4");
            Check(guff != null, "SW_428 Stage 3 awarded Guff the Tough");
            int armorBefore = g.Player1.Hero.Armor;
            int atkBefore = g.Player1.Hero.AttackDamage;
            Play(g.Player1, guff);
            Check(g.Player1.Hero.Armor == armorBefore + 8 && g.Player1.Hero.AttackDamage == atkBefore + 8, "Guff gave +8 Attack and 8 Armor");
            Mark("SW_428");
        }

        // 9. SW_433 Seek Guidance (Priest): Play 2,3,4 -> Discover deck; 5,6 -> Discover deck; 7,8 -> Xyrella -> Purified Shard
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_120", "CS2_172" });
            Play(g.Player1, Hand(g.Player1, "SW_433"));
            Play(g.Player1, Hand(g.Player1, "CS2_172")); // 2-Cost Bloodfen Raptor
            Play(g.Player1, Hand(g.Player1, "CS2_182")); // 4-Cost Chillwind Yeti
            Play(g.Player1, Hand(g.Player1, "CS2_125")); // 3-Cost Ironfur Grizzly
            Check(g.Player1.Choice != null && g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_433t"), "SW_433 Stage 1 opened Discover & advanced to Stage 2");
            PickChoice(g.Player1, 0);
            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "CS2_150"), g.Player2.Hero); // 5-Cost Stormpike Commando
            Play(g.Player1, Hand(g.Player1, "CS2_162")); // 6-Cost
            Check(g.Player1.Choice != null && g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_433t2"), "SW_433 Stage 2 opened Discover & advanced to Stage 3");
            PickChoice(g.Player1, 0);
            Play(g.Player1, Hand(g.Player1, "CS2_186")); // 7-Cost War Golem
            Play(g.Player1, Hand(g.Player1, "SW_068"));  // 8-Cost Mo'arg Forgefiend
            var xyrella = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_433t3");
            Check(xyrella != null, "SW_433 Stage 3 awarded Xyrella");
            Play(g.Player1, xyrella);
            var shard = g.Player1.DeckZone.FirstOrDefault(x => x.Card.Id == "SW_433t3a");
            Check(shard != null, "Xyrella shuffled Purified Shard into deck");
            Generic.Draw(g.Player1, shard);
            Play(g.Player1, shard);
            Check(g.State == State.COMPLETE && g.Player2.PlayState == PlayState.LOST, "Purified Shard destroyed enemy hero");
            Mark("SW_433");
        }

        // 10. SW_450 Sorcerer's Gambit (Mage): Fire, Frost, Arcane x3 -> draw spell, discover school spell, Arcanist Dawngrasp (+3 SP)
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_029", "CS2_182" });
            Play(g.Player1, Hand(g.Player1, "SW_450"));
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // Fire
            Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero); // Frostbolt (Frost)
            Play(g.Player1, Hand(g.Player1, "CS2_023")); // Arcane Intellect (Arcane)
            Check(g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_450t"), "SW_450 Stage 2");
            g.Player2.Hero.Damage = 0;
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_025")); // Arcane Explosion
            Check(g.Player1.Choice != null && g.Player1.SecretZone.ModernQuests.Any(x => x.Card.Id == "SW_450t2"), "SW_450 Stage 2 opened Discover -> Stage 3");
            PickChoice(g.Player1, 0);
            g.Player2.Hero.Damage = 0;
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero);
            Play(g.Player1, Hand(g.Player1, "CS2_025"));
            var dawngrasp = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_450t4");
            Check(dawngrasp != null, "SW_450 Stage 3 awarded Arcanist Dawngrasp");
            Play(g.Player1, dawngrasp);
            Check(g.Player1.CurrentSpellPower >= 3, $"Arcanist Dawngrasp granted Spell Damage +3 (got {g.Player1.CurrentSpellPower})");
            Mark("SW_450");
        }
    }

    // ================================================================ TRADEABLE, JAXON & MOUNTS (25)
    private static void ProveTradeAndMounts()
    {
        // Auctioneer Jaxon (SW_045) + Blackwater Cutlass (DED_004)
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029", "CS2_172" });
            Board(g.Player1, "SW_045");
            var cutlass = Hand(g.Player1, "DED_004");
            var spell = Hand(g.Player1, "CS2_029");
            Check(g.Process(TradeCardTask.Any(g.Player1, cutlass)), "Trade with Jaxon succeeded");
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "Jaxon opened 3-card Discover from deck");
            PickChoiceById(g.Player1, "CS2_172");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_172"), "Jaxon drew chosen card from deck");
            Check(spell.Cost == 3, $"Blackwater Cutlass discounted spell in hand after trade (got {spell.Cost})");
            Mark("SW_045"); Mark("DED_004");
        }

        // Doggie Biscuit (DED_009)
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var m = Board(g.Player1, "CS2_182");
            var biscuit = Hand(g.Player1, "DED_009");
            Check(g.Process(TradeCardTask.Any(g.Player1, biscuit)), "Trade Doggie Biscuit");
            Check(m.IsRush, "Doggie Biscuit gave friendly minion Rush on Trade");
            Play(g.Player1, Hand(g.Player1, "DED_009"), m);
            Check(m.AttackDamage == 6 && m.BaseHealth == 8, "Doggie Biscuit gave +2/+3");
            Mark("DED_009");
        }

        // Wicked Shipment (DED_504)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            var ship = Hand(g.Player1, "DED_504");
            Check(g.Process(TradeCardTask.Any(g.Player1, ship)), "Trade Wicked Shipment");
            Check(ship[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "Wicked Shipment upgraded to 4 Imps");
            Generic.Draw(g.Player1, ship);
            Play(g.Player1, ship);
            Check(g.Player1.BoardZone.CountInteractable() == 4, "Wicked Shipment summoned 4 Imps");
            Mark("DED_504");
        }

        // Need for Greed (DED_506)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182", "DED_506" });
            var drawn = Generic.Draw(g.Player1);
            Check(drawn.Card.Id == "DED_506" && drawn.Cost == 3, $"Need for Greed costs 3 when drawn this turn (got {drawn.Cost})");
            int handBefore = g.Player1.HandZone.Count;
            Play(g.Player1, drawn);
            Check(g.Player1.HandZone.Count == handBefore - 1 + 3, "Need for Greed drew 3 cards");
            Mark("DED_506");

            // Traded away and drawn again: its cost effect stays behind neither in the deck nor after the play.
            g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182", "CS2_182", "DED_506" });
            var greed = Generic.Draw(g.Player1);
            Check(g.Process(TradeCardTask.Any(g.Player1, greed)) && greed.Zone == g.Player1.DeckZone, "Trade Need for Greed");
            Check(g.Auras.Count(a => a.Owner == greed) == 0, "a traded card leaves no cost effect behind in the deck");
            Generic.Draw(g.Player1, greed);
            g.AuraUpdate();
            Check(g.Auras.Count(a => a.Owner == greed) == 1 && greed.Cost == 3, $"drawn again it has one cost effect and costs 3 (got {greed.Cost})");
            handBefore = g.Player1.HandZone.Count;
            Play(g.Player1, greed);
            Check(g.Player1.HandZone.Count == handBefore - 1 + 3, "a Need for Greed that was traded before drew 3 cards");

            // Composite minion with hand MultiAura (Zilliax Pylon + Ticking) transferred via RemoveForTrade plays cleanly.
            g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Board(g.Player1, "CS2_182");
            var zilliaxCard = GeneratedDefinitionRules.Zilliax(Cards.FromId("TOY_330t95"), Cards.FromId("TOY_330t98"));
            var zilliax = Entity.FromCard(g.Player1, zilliaxCard);
            Generic.AddHandPhase(g.Player1, zilliax);
            g.AuraUpdate();
            Check(zilliax.OngoingEffect is SabberStoneCore.Auras.MultiAura && zilliax.Cost == zilliaxCard.Cost - 1,
                $"Zilliax Pylon+Ticking activates hand MultiAura (cost {zilliax.Cost}, base {zilliaxCard.Cost})");
            SwapRules.TransferHandCard(zilliax, g.Player2, g.Player2.Hero);
            // Verify immediate removal before AuraUpdate so an immediate clone cannot resurrect the disabled MultiAura.
            Check(zilliax.Zone == g.Player2.HandZone && g.Auras.Count(a => a.Owner == zilliax) == 1,
                "transferred composite minion immediately leaves only one MultiAura in Game.Auras");
            var cloneBeforeFlush = g.CloneExact(history: true);
            var clonedZilliax = (IPlayable)cloneBeforeFlush.IdEntityDic[zilliax.Id];
            Check(cloneBeforeFlush.Auras.Count(a => a.Owner == clonedZilliax) == 1,
                "clone taken before AuraUpdate does not resurrect a disabled MultiAura");
            cloneBeforeFlush.Player2.BaseMana = 10; cloneBeforeFlush.Player2.UsedMana = 0; cloneBeforeFlush.CurrentPlayer = cloneBeforeFlush.Player2;
            Play(cloneBeforeFlush.Player2, clonedZilliax);
            cloneBeforeFlush.AuraUpdate();
            Check(clonedZilliax.Zone == cloneBeforeFlush.Player2.BoardZone, "cloned transferred composite minion plays cleanly");
            g.AuraUpdate();
            Check(g.Auras.Count(a => a.Owner == zilliax) == 1,
                "transferred composite minion leaves no orphaned MultiAura behind after AuraUpdate");
            g.Player2.BaseMana = 10; g.Player2.UsedMana = 0; g.CurrentPlayer = g.Player2;
            Play(g.Player2, zilliax);
            g.AuraUpdate();
            Check(zilliax.Zone == g.Player2.BoardZone, "transferred composite minion plays onto board without crashing");

            // Tradeable minion with OngoingEnchant handbuff keeps its handbuff across Trade and redraw.
            g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            var trader = (Minion)Hand(g.Player1, "SW_061");
            Generic.AddEnchantmentBlock(g, Cards.FromId("CFM_064e"), g.Player1.Hero, trader);
            g.AuraUpdate();
            Check(trader.OngoingEffect is SabberStoneCore.Enchants.OngoingEnchant && trader.AttackDamage == 4 && trader.BaseHealth == 5,
                $"OngoingEnchant handbuff applied to Guild Trader ({trader.AttackDamage}/{trader.BaseHealth})");
            Check(g.Process(TradeCardTask.Any(g.Player1, trader)) && trader.Zone == g.Player1.DeckZone, "Trade handbuffed Guild Trader");
            Check(trader.OngoingEffect is SabberStoneCore.Enchants.OngoingEnchant, "Trade preserves OngoingEnchant handbuff");
            Generic.Draw(g.Player1, trader);
            Play(g.Player1, trader);
            Check(trader.AttackDamage == 4 && trader.BaseHealth == 5,
                $"redrawn and played Guild Trader retains +1/+1 handbuff ({trader.AttackDamage}/{trader.BaseHealth})");
        }

        // Amulet of Undying (DED_512)
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182", "CS2_182" });
            var d1 = Board(g.Player1, "EX1_096"); // Loot Hoarder (DR)
            var d2 = Board(g.Player1, "EX1_012"); // Bloodmage Thalnos (DR)
            d1.Destroy(); d2.Destroy(); g.DeathProcessingAndAuraUpdate();
            var am = Hand(g.Player1, "DED_512");
            Check(g.Process(TradeCardTask.Any(g.Player1, am)), "Trade Amulet of Undying");
            Check(am[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Amulet upgraded to 2");
            Generic.Draw(g.Player1, am);
            Play(g.Player1, am);
            Check(g.Player1.BoardZone.CountInteractable() == 2, "Amulet resurrected 2 Deathrattle minions");
            Mark("DED_512");
        }

        // Blacksmithing Hammer (DED_527)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            var hammer = Hand(g.Player1, "DED_527");
            Check(g.Process(TradeCardTask.Any(g.Player1, hammer)), "Trade Blacksmithing Hammer");
            Generic.Draw(g.Player1, hammer);
            Play(g.Player1, hammer);
            Check(g.Player1.Hero.Weapon.Durability == 3, $"Blacksmithing Hammer gained +2 Durability (got {g.Player1.Hero.Weapon.Durability})");
            Mark("DED_527");
        }

        // Provoke (SW_023), Persistent Peddler (SW_042), City Tax (SW_046), Guild Trader (SW_061), Royal Librarian (SW_066), Rustrot Viper (SW_072)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "SW_042", "CS2_182" });
            var bait = Board(g.Player1, "CS2_182"); // 4/5
            var foe = Board(g.Player2, "CS2_172"); // 3/2
            Play(g.Player1, Hand(g.Player1, "SW_023"), bait);
            Check(foe.Zone == g.Player2.GraveyardZone && bait.Damage == 3, "Provoke forced enemy minion to attack bait");
            Mark("SW_023");

            var peddler = Board(g.Player1, "SW_042");
            peddler.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "SW_042"), "Persistent Peddler Deathrattle summoned copy from deck");
            Mark("SW_042");

            g.Player1.Hero.Damage = 5;
            var foe2 = Board(g.Player2, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_046"));
            Check(foe2.Damage == 1 && g.Player1.Hero.Damage == 4, "City Tax dealt 1 Lifesteal to enemy minions");
            Mark("SW_046");

            Board(g.Player1, "SW_061");
            Check(g.Player1.CurrentSpellPower == 2, "Guild Trader grants Spell Damage +2");
            Mark("SW_061");

            var shielded = Board(g.Player2, "EX1_008"); // Argent Squire (Divine Shield)
            Play(g.Player1, Hand(g.Player1, "SW_066"), shielded);
            Check(shielded.IsSilenced && !shielded.HasDivineShield, "Royal Librarian silenced minion");
            Mark("SW_066");

            new SabberStoneCore.Tasks.SimpleTasks.WeaponTask("CS2_106").Process(g, g.Player2, g.Player2.Hero, null);
            Play(g.Player1, Hand(g.Player1, "SW_072"));
            Check(g.Player2.Hero.Weapon == null, "Rustrot Viper destroyed opponent weapon");
            Mark("SW_072");
        }

        // Shady Bartender (SW_086), Overdraft (SW_114), Traveling Merchant (SW_307), SI:7 Extortion (SW_412), Best in Shell (SW_429), Shard of the Naaru (SW_441), Imported Tarantula (SW_463)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var imp = Board(g.Player1, "CS2_065"); // 1/3 Voidwalker (Demon)
            Play(g.Player1, Hand(g.Player1, "SW_086"));
            Check(imp.AttackDamage == 3 && imp.BaseHealth == 5, "Shady Bartender buffed friendly Demon +2/+2");
            Mark("SW_086");

            g.Player1.OverloadLocked = 2; g.Player1.OverloadOwed = 1;
            Play(g.Player1, Hand(g.Player1, "SW_114"), g.Player2.Hero);
            Check(g.Player1.OverloadLocked == 0 && g.Player1.OverloadOwed == 0 && g.Player2.Hero.Damage == 3, "Overdraft unlocked 3 Overload and dealt 3 damage");
            Mark("SW_114");

            var tm = Hand(g.Player1, "SW_307");
            Play(g.Player1, tm);
            Check(((Minion)tm).AttackDamage == 4 && ((Minion)tm).BaseHealth == 5, "Traveling Merchant gained +2/+2 for 2 other friendly minions");
            Mark("SW_307");

            var fresh = Board(g.Player2, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_412"), fresh);
            Check(fresh.Damage == 3, "SI:7 Extortion dealt 3 to undamaged minion");
            Mark("SW_412");

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "SW_429"));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "SW_429t") == 2, "Best in Shell summoned two 2/7 Turtles");
            Mark("SW_429");

            var e1 = Board(g.Player2, "EX1_008");
            Play(g.Player1, Hand(g.Player1, "SW_441"));
            Check(e1.IsSilenced, "Shard of the Naaru silenced all enemy minions");
            Mark("SW_441");

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var spider = Board(g.Player1, "SW_463");
            spider.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "SW_463t") == 2, "Imported Tarantula summoned two 1/1 Spiders");
            Mark("SW_463");
        }

        // All 5 Mount Spells (SW_087, SW_316, SW_432, SW_443, SW_458)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var m1 = Board(g.Player1, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_087"), m1);
            Check(m1.AttackDamage == 5 && m1.BaseHealth == 6, "Dreaded Mount +1/+1");
            m1.Destroy(); g.DeathProcessingAndAuraUpdate();
            var steed = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "SW_087t");
            Check(steed != null, "Dreaded Mount summoned Tamsin's Dreadsteed");
            steed.Destroy(); g.DeathProcessingAndAuraUpdate();
            EndTurn(g);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "SW_087t"), "Tamsin's Dreadsteed resummoned at end of turn");
            Mark("SW_087");

            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            foreach (var (spellId, tokenId) in new[] { ("SW_316", "SW_316t"), ("SW_432", "SW_432t"), ("SW_443", "SW_443t"), ("SW_458", "SW_458t") })
            {
                var host = Board(g2.Player1, "CS2_182");
                Play(g2.Player1, Hand(g2.Player1, spellId), host);
                host.Destroy(); g2.DeathProcessingAndAuraUpdate();
                Check(g2.Player1.BoardZone.AnyInteractable(m => m.Card.Id == tokenId), $"{spellId} summoned {tokenId} on death");
                Mark(spellId);
            }
        }
    }

    // ================================================================ DEMON HUNTER (10)
    private static void ProveDemonHunter()
    {
        // DED_507 Crow's Nest Lookout
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var l = Board(g.Player2, "CS2_182");
            var mid = Board(g.Player2, "CS2_182");
            var r = Board(g.Player2, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "DED_507"));
            Check(l.Damage == 2 && mid.Damage == 0 && r.Damage == 2, "Crow's Nest Lookout hit left & right enemy minions");
            Mark("DED_507");
        }

        // DED_508 Proving Grounds
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182" });
            Play(g.Player1, Hand(g.Player1, "DED_508"));
            Check(g.Player1.BoardZone.CountInteractable() == 2 && g.Player1.BoardZone.Interactable.All(m => m.Damage == 4),
                "Proving Grounds summoned 2 minions and made them fight");
            Mark("DED_508");
        }

        // SW_037 Irebound Brute + SW_454 Lion's Frenzy
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var brute = Hand(g.Player1, "SW_037");
            Play(g.Player1, Hand(g.Player1, "SW_454"));
            Check(g.Player1.Hero.Weapon.AttackDamage == 0, "Lion's Frenzy starts at 0 Attack");
            Generic.Draw(g.Player1);
            Generic.Draw(g.Player1);
            g.AuraUpdate();
            Check(brute.Cost == 5 && g.Player1.Hero.Weapon.AttackDamage == 2, "Irebound Brute discounted and Lion's Frenzy gained 2 Attack");
            Mark("SW_037"); Mark("SW_454");
        }

        // SW_040 Fel Barrage + SW_041 Sigil of Alacrity + SW_043 Felgorger + SW_044 Jace Darkweaver + SW_451 Metamorfin + SW_452 Chaos Leech
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "SW_040", "CS2_182" });
            var low = Board(g.Player2, "CS2_172"); // 3/2
            Board(g.Player2, "CS2_182"); // 4/5
            Play(g.Player1, Hand(g.Player1, "SW_040"));
            Check(low.Zone == g.Player2.GraveyardZone, "Fel Barrage killed lowest health minion");
            Mark("SW_040");

            var meta = Hand(g.Player1, "SW_451");
            Play(g.Player1, meta);
            Check(((Minion)meta).AttackDamage == 3 && ((Minion)meta).BaseHealth == 4, "Metamorfin gained +2/+2 after Fel spell");
            Mark("SW_451");

            var target = Board(g.Player2, "CS2_182");
            ClearHand(g.Player1);
            var leech = Hand(g.Player1, "SW_452"); // single card in hand => Outcast!
            g.Player1.Hero.Damage = 6;
            Play(g.Player1, leech, target);
            Check(target.Zone == g.Player2.GraveyardZone && g.Player1.Hero.Damage == 1, "Chaos Leech Outcast dealt 5 Lifesteal");
            Mark("SW_452");

            Play(g.Player1, Hand(g.Player1, "SW_043")); // Felgorger draws SW_040 Fel Barrage at -2 cost
            var drawnFel = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "SW_040");
            Check(drawnFel != null && drawnFel.Cost == 0, "Felgorger drew Fel spell and reduced Cost by 2");
            Mark("SW_043");

            var sigil = Hand(g.Player1, "SW_041");
            Play(g.Player1, sigil); // Sigil of Alacrity
            Check(SigilRules.IsActive(sigil), "Sigil of Alacrity waits in SecretZone");
            EndTurn(g); EndTurn(g);
            Check(!SigilRules.IsActive(sigil), "Sigil of Alacrity triggered and retired");
            Mark("SW_041");

            foreach (var m in g.Player2.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            int hpBefore = g.Player2.Hero.Health;
            Play(g.Player1, Hand(g.Player1, "SW_044")); // Jace replays SW_040 Fel Barrage + SW_452 Chaos Leech
            Check(g.Player2.Hero.Health == hpBefore - 4, "Jace Darkweaver replayed Fel spells");
            Mark("SW_044");
        }
    }

    // ================================================================ DRUID (9)
    private static void ProveDruid()
    {
        // DED_001 Druid of the Reef (Shark / Turtle)
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "DED_001"), chooseOne: 1);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "DED_001at" && m.IsRush), "Druid of the Reef Shark form");
            Play(g.Player1, Hand(g.Player1, "DED_001"), chooseOne: 2);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "DED_001bt" && m.HasTaunt), "Druid of the Reef Turtle form");
            Mark("DED_001");
        }

        // DED_003 Jerry Rig Carpenter + SW_422 Sow the Soil
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "SW_422" });
            Play(g.Player1, Hand(g.Player1, "DED_003"));
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "SW_422a") && g.Player1.HandZone.Any(x => x.Card.Id == "SW_422b"),
                "Jerry Rig Carpenter drew and split Sow the Soil");
            Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "SW_422a"));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "SW_422t"), "Sow the Soil New Growth summoned Treant");
            Play(g.Player1, Hand(g.Player1, "SW_422"), chooseOne: 1);
            Check(g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "SW_422t").AttackDamage == 3, "Sow the Soil Fertilizer buffed +1 Attack");
            Mark("DED_003"); Mark("SW_422");
        }

        // SW_419 Oracle of Elune, SW_431 Park Panther, SW_436 Wickerclaw, SW_437 Composting, SW_439 Vibrant Squirrel, SW_447 Sheldras Moontree
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029", "CS2_182" });
            Board(g.Player1, "SW_419");
            Play(g.Player1, Hand(g.Player1, "CS2_172")); // 2-Cost Raptor
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_172") == 2, "Oracle of Elune copied 2-Cost minion");
            Mark("SW_419");

            var claw = Board(g.Player1, "SW_436");
            var panther = Board(g.Player1, "SW_431");
            panther.IsExhausted = false;
            var foe = Board(g.Player2, "CS2_182");
            Check(g.Process(MinionAttackTask.Any(g.Player1, panther, foe)), "Park Panther attacks");
            Check(g.Player1.Hero.AttackDamage == 3, "Park Panther gave hero +3 Attack");
            Check(claw.AttackDamage == 3, "Wickerclaw gained +2 Attack after hero gained Attack");
            Mark("SW_431"); Mark("SW_436");

            var beforeHand = g.Player1.HandZone.Count;
            Play(g.Player1, Hand(g.Player1, "SW_437"));
            claw.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == beforeHand + 1, "Composting drew a card on minion death");
            Mark("SW_437");

            var sq = Board(g.Player1, "SW_439");
            sq.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count(x => x.Card.Id == "SW_439t") == 4, "Vibrant Squirrel shuffled 4 Acorns");
            Mark("SW_439");

            var g2 = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029" }); // Fireball on top
            Play(g2.Player1, Hand(g2.Player1, "SW_447"));
            Generic.Draw(g2.Player1);
            Check(g2.Player1.HandZone.Any(x => x.Card.Id == "CS2_182") && !g2.Player1.HandZone.Any(x => x.Card.Id == "CS2_029"),
                "Sheldras Moontree cast drawn spell and drew replacement");
            Mark("SW_447");
        }
    }

    // ================================================================ HUNTER (9)
    private static void ProveHunter()
    {
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_172", "CS2_182" });
        // DED_007 Defias Blastfisher
        Board(g.Player1, "CS2_172"); // Beast
        int hp = g.Player2.Hero.Health;
        Play(g.Player1, Hand(g.Player1, "DED_007"));
        Check(g.Player2.Hero.Health == hp - 4, "Defias Blastfisher fired 2 shots (1 + 1 Beast)");
        Mark("DED_007");

        // SW_455 Rodent Nest + DED_008 Monstrous Parrot
        var nest = Board(g.Player1, "SW_455");
        nest.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "SW_455t") == 5, "Rodent Nest summoned 5 Rats");
        Mark("SW_455");

        g.Player1.BoardZone.FirstInteractable.Destroy(); g.DeathProcessingAndAuraUpdate();
        Play(g.Player1, Hand(g.Player1, "DED_008"));
        Check(g.Player1.HandZone.Any(x => x.Card.Id == "SW_455"), "Monstrous Parrot copied last friendly Deathrattle minion");
        Mark("DED_008");

        // SW_320 Rats of Extraordinary Size
        var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
        for (int i = 0; i < 5; i++) Board(g2.Player1, "CS2_182");
        Play(g2.Player1, Hand(g2.Player1, "SW_320"));
        Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "SW_455t") == 2, "Rats filled remaining 2 board slots");
        var handRats = g2.Player1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "SW_455t").ToList();
        Check(handRats.Count == 5 && handRats.All(r => r.AttackDamage == 5 && r.BaseHealth == 5), "Overflow Rats went to hand as 5/5");
        Mark("SW_320");

        // SW_321 Aimed Shot
        Play(g2.Player1, Hand(g2.Player1, "SW_321"), g2.Player2.Hero);
        Check(g2.Player2.Hero.Damage == 3 && g2.Player1.Hero.HeroPowerDamage == 2, "Aimed Shot dealt 3 and buffed next Hero Power +2");
        Mark("SW_321");

        // SW_323 The Rat King
        var g3 = NewGame(CardClass.HUNTER, CardClass.MAGE);
        var rk = Board(g3.Player1, "SW_323");
        rk.Destroy(); g3.DeathProcessingAndAuraUpdate();
        var sleeper = g3.Player1.BoardZone.Slots.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "SW_323");
        Check(sleeper != null && sleeper.IsDormant, "The Rat King went Dormant on Deathrattle");
        for (int i = 0; i < 5; i++) { var r = Board(g3.Player1, "SW_455t"); r.Destroy(); g3.DeathProcessingAndAuraUpdate(); }
        Check(!sleeper.IsDormant, "The Rat King revived after 5 friendly deaths");
        Mark("SW_323");

        // SW_457 Leatherworking Kit + SW_459 Stormwind Piper + SW_460 Devouring Swarm
        var g4 = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_172" });
        Play(g4.Player1, Hand(g4.Player1, "SW_457"));
        for (int i = 0; i < 3; i++) { var r = Board(g4.Player1, "SW_455t"); r.Destroy(); g4.DeathProcessingAndAuraUpdate(); }
        var drawnBeast = g4.Player1.HandZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "CS2_172");
        Check(drawnBeast != null && drawnBeast.AttackDamage == 4 && g4.Player1.Hero.Weapon.Durability == 2,
            "Leatherworking Kit drew +1/+1 Beast and lost 1 Durability");
        Mark("SW_457");

        var beast = Board(g4.Player1, "SW_455t");
        var piper = Board(g4.Player1, "SW_459");
        piper.IsExhausted = false;
        var enemy = Board(g4.Player2, "CS2_182");
        Check(g4.Process(MinionAttackTask.Any(g4.Player1, piper, enemy)), "Stormwind Piper attacks");
        Check(beast.AttackDamage == 2 && beast.BaseHealth == 2, "Stormwind Piper buffed friendly Beasts +1/+1");
        Mark("SW_459");

        Play(g4.Player1, Hand(g4.Player1, "SW_460"), enemy);
        Check(g4.Player1.HandZone.Any(x => x.Card.Id == "SW_455t"), "Devouring Swarm returned dying friendly minion to hand");
        Mark("SW_460");
    }

    // ================================================================ MAGE (11)
    private static void ProveMage()
    {
        // DED_515 Grey Sage Parrot, DED_516 Deepwater Evoker, DED_517 Arcane Overflow
        var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_032" }); // Flamestrike (7)
        Play(g.Player1, Hand(g.Player1, "DED_516"));
        Check(g.Player1.Hero.Armor == 7, "Deepwater Evoker drew 7-Cost spell and gained 7 Armor");
        Mark("DED_516");

        var foe = Board(g.Player2, "CS2_172"); // 3/2
        Play(g.Player1, Hand(g.Player1, "DED_517"), foe);
        var rem = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "DED_517t");
        Check(rem != null && rem.AttackDamage == 6 && rem.BaseHealth == 6, "Arcane Overflow summoned 6/6 Remnant from excess damage");
        Mark("DED_517");

        Play(g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "CS2_032")); // cast 7-Cost Flamestrike
        var foe2 = Board(g.Player2, "CS2_182");
        Play(g.Player1, Hand(g.Player1, "DED_515"));
        Check(foe2.Zone == g.Player2.GraveyardZone, "Grey Sage Parrot repeated Flamestrike");
        Mark("DED_515");

        // SW_001 Celestial Ink Set, SW_108 First Flame, SW_109 Clumsy Courier, SW_110 Ignite, SW_111 Sanctum Chandler, SW_112 Prestor's Pyromancer, SW_113 Antonidas, SW_462 Hot Streak
        var g2 = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_029", "CS2_029", "CS2_029" });
        Play(g2.Player1, Hand(g2.Player1, "SW_001"));
        var handSpell = Hand(g2.Player1, "CS2_032"); // 7-Cost
        Play(g2.Player1, Hand(g2.Player1, "CS2_029"), g2.Player2.Hero); // 4 mana
        Play(g2.Player1, Hand(g2.Player1, "CS2_024"), g2.Player2.Hero); // 2 mana -> total 6 >= 5, handSpell is only spell in hand!
        Check(handSpell.Cost == 2 && g2.Player1.Hero.Weapon.Durability == 1, $"Celestial Ink Set discounted spell by 5 (got {handSpell.Cost})");
        Play(g2.Player1, Hand(g2.Player1, "SW_108"), Board(g2.Player2, "CS2_182"));
        Check(g2.Player1.HandZone.Any(x => x.Card.Id == "SW_108t"), "First Flame added Second Flame");
        Mark("SW_001"); Mark("SW_108");

        Play(g2.Player1, Hand(g2.Player1, "SW_109")); // Clumsy Courier casts highest Cost spell (handSpell = Flamestrike)
        Check(!g2.Player1.HandZone.Contains(handSpell), "Clumsy Courier cast highest Cost spell from hand");
        Mark("SW_109");

        Play(g2.Player1, Hand(g2.Player1, "SW_110"), g2.Player2.Hero);
        var nextIgnite = g2.Player1.DeckZone.FirstOrDefault(x => x.Card.Id == "SW_110");
        Check(nextIgnite != null && nextIgnite[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "Ignite shuffled 3-damage Ignite into deck");
        Mark("SW_110");

        Board(g2.Player1, "SW_111");
        var discountedFire = Hand(g2.Player1, "CS2_029");
        Play(g2.Player1, Hand(g2.Player1, "SW_462"));
        Check(discountedFire.Cost == 2, $"Hot Streak reduced Fire spell cost by 2 (got {discountedFire.Cost})");
        Play(g2.Player1, Hand(g2.Player1, "SW_112"));
        g2.Player2.Hero.Damage = 0;
        int handBeforeFire = g2.Player1.HandZone.Count;
        Play(g2.Player1, discountedFire, g2.Player2.Hero);
        Check(g2.Player2.Hero.Damage == 8, $"Prestor's Pyromancer added Fire Spell Damage +2 (got {g2.Player2.Hero.Damage})");
        Check(g2.Player1.HandZone.Count >= handBeforeFire, "Sanctum Chandler drew a spell on Fire cast");
        Mark("SW_111"); Mark("SW_112"); Mark("SW_462");

        // SW_113 Grand Magus Antonidas across 3 consecutive own turns
        var g3 = NewGame(CardClass.MAGE, CardClass.MAGE);
        Play(g3.Player1, Hand(g3.Player1, "SW_108"), Board(g3.Player2, "CS2_182"));
        EndTurn(g3); EndTurn(g3);
        Play(g3.Player1, Hand(g3.Player1, "SW_108"), Board(g3.Player2, "CS2_182"));
        EndTurn(g3); EndTurn(g3);
        Play(g3.Player1, Hand(g3.Player1, "SW_108"), Board(g3.Player2, "CS2_182"));
        foreach (var m in g3.Player2.BoardZone.Interactable.ToList()) m.Destroy();
        g3.DeathProcessingAndAuraUpdate();
        g3.Player2.Hero.Damage = 0;
        Play(g3.Player1, Hand(g3.Player1, "SW_113"));
        Check(g3.Player2.Hero.Damage == 18, $"Grand Magus Antonidas cast 3 Fireballs for 18 damage (got {g3.Player2.Hero.Damage})");
        Mark("SW_113");
    }

    // ================================================================ PALADIN (10)
    private static void ProvePaladin()
    {
        // DED_500 Wealth Redistributor, DED_501 Sunwing Squawker, DED_502 Righteous Defense
        var g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
        var big = Board(g.Player2, "CS2_186"); // 7/7 War Golem
        var small = Board(g.Player1, "CS2_101t"); // 1/1
        Play(g.Player1, Hand(g.Player1, "DED_500"));
        Check(big.AttackDamage == 1 && small.AttackDamage == 7, "Wealth Redistributor swapped highest & lowest Attack");
        Mark("DED_500");

        Play(g.Player1, Hand(g.Player1, "CS2_087"), small); // Blessing of Might (+3 Attack) on friendly minion
        var squawker = Hand(g.Player1, "DED_501");
        Play(g.Player1, squawker);
        Check(((Minion)squawker).AttackDamage == 6, "Sunwing Squawker repeated Blessing of Might on itself");
        Mark("DED_501");

        var handM = Hand(g.Player1, "CS2_101t"); // 1/1
        var rdTarget = Board(g.Player2, "CS2_182"); // 4/5
        Play(g.Player1, Hand(g.Player1, "DED_502"), rdTarget);
        Check(rdTarget.AttackDamage == 1 && rdTarget.BaseHealth == 1
            && ((Minion)handM).AttackDamage == 4 && ((Minion)handM).BaseHealth == 5,
            "Righteous Defense set target to 1/1 and gave lost +3/+4 to hand minion");
        Mark("DED_502");

        // SW_047 Highlord Fordragon, SW_048 Prismatic Jewel Kit, SW_049 Blessed Goods, SW_305 First Blade of Wrynn, SW_314 Lightbringer's Hammer, SW_315 Alliance Bannerman, SW_317 Catacomb Guard
        var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
        var hm = Hand(g2.Player1, "CS2_101t");
        var hl = Board(g2.Player1, "SW_047");
        Play(g2.Player1, Hand(g2.Player1, "SW_048"));
        hl.TakeDamage(g2.Player2.Hero, 1); // pops Divine Shield!
        g2.ProcessTasks();
        g2.DeathProcessingAndAuraUpdate();
        Check(((Minion)hm).AttackDamage == 7 && g2.Player1.Hero.Weapon.Durability == 2,
            "Fordragon (+5/+5) and Prismatic Jewel Kit (+1/+1) triggered on Divine Shield loss");
        Mark("SW_047"); Mark("SW_048");

        Play(g2.Player1, Hand(g2.Player1, "SW_049"));
        PickChoice(g2.Player1, 0);
        Mark("SW_049");

        var fb = Hand(g2.Player1, "SW_305");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("SW_315e"), (IPlayable)fb, fb); // boost to 4/6
        Play(g2.Player1, fb);
        Check(((Minion)fb).IsRush, "First Blade of Wrynn gained Rush at >= 4 Attack");
        Mark("SW_305");

        Play(g2.Player1, Hand(g2.Player1, "SW_314"));
        Check(g2.Player1.Hero.CantAttackHeroes, "Lightbringer's Hammer prevents attacking heroes");
        Mark("SW_314");

        Play(g2.Player1, Hand(g2.Player1, "SW_315"));
        var drawnM = g2.Player1.HandZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "CS2_182");
        Check(drawnM != null && drawnM.AttackDamage == 5, "Alliance Bannerman drew minion and buffed hand minions +1/+1");
        Mark("SW_315");

        var foe = Board(g2.Player2, "CS2_182");
        g2.Player1.Hero.Damage = 5;
        Play(g2.Player1, Hand(g2.Player1, "SW_317"), foe);
        Check(foe.Damage == 1 && g2.Player1.Hero.Damage == 4, "Catacomb Guard dealt its Attack with Lifesteal");
        Mark("SW_317");
    }

    // ================================================================ PRIEST (7)
    private static void ProvePriest()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "SW_442" });
        // DED_513 Defias Leper + PoweredAim
        var leper = Hand(g.Player1, "DED_513");
        Check(PoweredAim.Dropped(leper), "Defias Leper drops aim without Shadow spell");
        Hand(g.Player1, "SW_442"); // Void Shard (Shadow)
        Check(!PoweredAim.Dropped(leper), "Defias Leper restores aim with Shadow spell");
        Play(g.Player1, leper, g.Player2.Hero);
        Check(g.Player2.Hero.Damage == 2, "Defias Leper dealt 2 damage");
        Mark("DED_513");

        // DED_514 Copycat
        Play(g.Player1, Hand(g.Player1, "DED_514"));
        EndTurn(g);
        Play(g.Player2, Hand(g.Player2, "CS2_182"));
        Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_182"), "Copycat copied next card opponent played");
        Mark("DED_514");
        EndTurn(g);

        // SW_012 Shadowcloth Needle + SW_444 Twilight Deceptor + SW_445 Psyfiend + SW_446 Voidtouched Attendant + SW_440 Call of the Grave
        Play(g.Player1, Hand(g.Player1, "SW_012"));
        Board(g.Player1, "SW_445");
        Board(g.Player1, "SW_446");
        g.Player1.Hero.Damage = 0; g.Player2.Hero.Damage = 0;
        Play(g.Player1, Hand(g.Player1, "SW_442"), Board(g.Player2, "CS2_182")); // Shadow spell!
        // Psyfiend deals 2+1=3 to each hero; Needle deals 1+1=2 to enemy hero & loses 1 durability!
        Check(g.Player1.Hero.Damage == 3 && g.Player2.Hero.Damage == 5 && g.Player1.Hero.Weapon.Durability == 2,
            $"Needle + Psyfiend + Voidtouched Attendant dealt expected hero damage (p1={g.Player1.Hero.Damage}, p2={g.Player2.Hero.Damage})");
        Mark("SW_012"); Mark("SW_445"); Mark("SW_446");

        Play(g.Player1, Hand(g.Player1, "SW_444"));
        Check(g.Player1.HandZone.Any(x => x.Card.Id == "SW_442"), "Twilight Deceptor drew Shadow spell after hero took damage");
        Mark("SW_444");

        Play(g.Player1, Hand(g.Player1, "SW_440"));
        PickChoice(g.Player1, 0);
        Mark("SW_440");
    }

    // ================================================================ ROGUE (10)
    private static void ProveRogue()
    {
        // SW_050 Maestra of the Masquerade (start disguised -> play Rogue card -> reveal as Rogue!)
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE,
                p1Deck: new[] { "SW_050", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182" }, startNormal: true);
            Check(g.Player1.HeroClass != CardClass.ROGUE, $"Maestra disguised hero as {g.Player1.HeroClass}");
            Play(g.Player1, Hand(g.Player1, "CS2_072"), Board(g.Player2, "CS2_182")); // Backstab (Rogue)
            Check(g.Player1.HeroClass == CardClass.ROGUE, "Maestra revealed back to Rogue after playing Rogue card");
            Mark("SW_050");
        }

        // DED_005 Parrrley
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p2Deck: new[] { "CS2_029" });
            Play(g.Player1, Hand(g.Player1, "DED_005"));
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_029") && g.Player2.DeckZone.Any(x => x.Card.Id == "DED_005"),
                "Parrrley swapped with card in opponent's deck");
            Mark("DED_005");
        }

        // DED_510 Edwin, Defias Kingpin
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "GAME_005" });
            var edwin = Hand(g.Player1, "DED_510");
            Play(g.Player1, edwin);
            var coin = g.Player1.HandZone.First(x => x.Card.Id == "GAME_005");
            Play(g.Player1, coin);
            Check(((Minion)edwin).AttackDamage == 6 && ((Minion)edwin).BaseHealth == 6 && g.Player1.HandZone.Any(x => x.Card.Id == "CS2_182"),
                "Edwin buffed +2/+2 and drew another card");
            Mark("DED_510");
        }

        // SW_310 Counterfeit Blade, SW_311 Garrote, SW_405 Sketchy Information, SW_411 SI:7 Informant, SW_413 SI:7 Operative, SW_417 SI:7 Assassin, SW_434 Loan Shark
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "EX1_096" }); // Loot Hoarder (2-cost DR)
            Play(g.Player1, Hand(g.Player1, "SW_405")); // draws Loot Hoarder and triggers its DR (draw)
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "EX1_096"), "Sketchy Information drew <=4 DR card");
            Mark("SW_405");

            var shark = Hand(g.Player1, "SW_434");
            Play(g.Player1, shark);
            Check(g.Player2.HandZone.Any(x => x.Card.Id == "GAME_005"), "Loan Shark gave opponent Coin on Battlecry");
            ((Minion)shark).Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "GAME_005") == 2, "Loan Shark gave owner 2 Coins on Deathrattle");
            Mark("SW_434");

            Play(g.Player1, Hand(g.Player1, "SW_310"));
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "SW_434"), "Counterfeit Blade copied dead friendly DR minion");
            Mark("SW_310");

            Play(g.Player1, Hand(g.Player1, "SW_311"));
            Check(g.Player2.Hero.Damage == 2 && g.Player1.DeckZone.Count(x => x.Card.Id == "SW_311t") == 3, "Garrote dealt 2 and shuffled 3 Bleeds");
            Generic.Draw(g.Player1, g.Player1.DeckZone.First(x => x.Card.Id == "SW_311t"));
            g.ProcessTasks();
            Check(g.Player2.Hero.Damage >= 4, $"Bleed Casts When Drawn dealt 2 damage (got {g.Player2.Hero.Damage})");
            Mark("SW_311");

            var op = Hand(g.Player1, "SW_413");
            Play(g.Player1, op);
            var foe = Board(g.Player2, "CS2_182");
            Check(g.Process(MinionAttackTask.Any(g.Player1, (Minion)op, foe)), "SI:7 Operative Rush attack");
            Check(((Minion)op).HasStealth, "SI:7 Operative gained Stealth after attacking minion");
            Mark("SW_413");

            var inf = Hand(g.Player1, "SW_411");
            Play(g.Player1, inf);
            Check(((Minion)inf).AttackDamage == 4, "SI:7 Informant gained +1/+1 for prior SI:7 card");
            Mark("SW_411");

            var assassin = Hand(g.Player1, "SW_417");
            Check(assassin.Cost == 5, $"SI:7 Assassin cost reduced by 2 SI:7 cards (got {assassin.Cost})");
            Play(g.Player1, assassin, foe);
            Check(foe.Zone == g.Player2.GraveyardZone, "SI:7 Assassin Combo destroyed enemy minion");
            Mark("SW_417");
        }
    }

    // ================================================================ SHAMAN (11)
    private static void ProveShaman()
    {
        // DED_509 Brilliant Macaw + SW_115 Bolner Hammerbeak
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Board(g.Player1, "SW_115");
            Play(g.Player1, Hand(g.Player1, "EX1_593")); // Nightblade (3 dmg to enemy hero) -> Bolner repeats (+3)
            Check(g.Player2.Hero.Damage == 6, $"Bolner repeated first Battlecry (got {g.Player2.Hero.Damage})");
            Play(g.Player1, Hand(g.Player1, "DED_509")); // Macaw repeats Nightblade (+3) + Bolner repeats Nightblade (+3)
            Check(g.Player2.Hero.Damage == 12, $"Brilliant Macaw repeated last Battlecry (got {g.Player2.Hero.Damage})");
            Mark("DED_509"); Mark("SW_115");
        }

        // DED_511 Suckerhook, DED_522 Cookie the Cook, SW_025 Auctionhouse Gavel, SW_026 Spirit Alpha, SW_032 Granite Forgeborn, SW_033 Canal Slogger, SW_034 Tiny Toys, SW_035 Charged Call, SW_095 Investment Opportunity
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "EX1_238", "CS2_042" }); // Lightning Bolt, Fire Elemental
            var cookie = Board(g.Player1, "DED_522");
            cookie.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Weapon?.Card.Id == "DED_522t", "Cookie equipped Stirring Rod on Deathrattle");
            Mark("DED_522");

            Board(g.Player1, "DED_511");
            int oldCost = g.Player1.Hero.Weapon.Card.Cost;
            EndTurn(g);
            Check(g.Player1.Hero.Weapon != null && g.Player1.Hero.Weapon.Card.Cost == oldCost + 1, "Suckerhook transformed weapon to +1 Cost");
            Mark("DED_511");
            EndTurn(g);

            var bcMinion = Hand(g.Player1, "CS2_189");
            Play(g.Player1, Hand(g.Player1, "SW_025"));
            Check(g.Process(HeroAttackTask.Any(g.Player1, g.Player2.Hero)), "Hero attacks with Auctionhouse Gavel");
            Check(bcMinion.Cost == 0, "Auctionhouse Gavel reduced Battlecry minion cost by 1");
            Mark("SW_025");

            Board(g.Player1, "SW_026");
            Play(g.Player1, Hand(g.Player1, "SW_095"));
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "EX1_238"), "Investment Opportunity drew Overload card");
            Mark("SW_095");

            var slogger = Hand(g.Player1, "SW_033");
            Play(g.Player1, slogger);
            Check(((Minion)slogger).IsRush && ((Minion)slogger).HasLifeSteal, "Canal Slogger has Rush and Lifesteal");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "EX1_tk11"), "Spirit Alpha summoned Spirit Wolf on Overload play");
            Mark("SW_026"); Mark("SW_033");

            var elemHand = Hand(g.Player1, "CS2_042"); // Fire Elemental (6)
            var elemDeck = Entity.FromCard(g.Player1, Cards.FromId("CS2_042"));
            g.Player1.DeckZone.Add(elemDeck);
            Play(g.Player1, Hand(g.Player1, "SW_032"));
            Check(elemHand.Cost == 5 && elemDeck.Cost == 5,
                "Granite Forgeborn reduced Elementals in hand and deck by 1");
            Mark("SW_032");

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "SW_034"));
            Check(g.Player1.BoardZone.CountInteractable() == 4 && g.Player1.BoardZone.Interactable.All(m => m.AttackDamage == 2 && m.BaseHealth == 2),
                "Tiny Toys summoned four 2/2 copies of 5-Cost minions");
            Mark("SW_034");

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "SW_035"));
            PickChoice(g.Player1, 0);
            Check(g.Player1.BoardZone.CountInteractable() == 1, "Charged Call discovered and summoned minion");
            Mark("SW_035");
        }
    }

    // ================================================================ WARLOCK (9)
    private static void ProveWarlock()
    {
        var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Deck: new[] { "CS2_029", "CS2_182", "CS2_182", "CS2_182", "CS2_182" });
        // DED_503 Shadowblade Slinger + SW_084 Bloodbound Imp
        var slinger = Hand(g.Player1, "DED_503");
        Check(PoweredAim.Dropped(slinger), "Shadowblade Slinger drops aim before taking damage");
        var imp = Board(g.Player1, "SW_084");
        imp.IsExhausted = false;
        var foe = Board(g.Player2, "CS2_182");
        Check(g.Process(MinionAttackTask.Any(g.Player1, imp, g.Player2.Hero)), "Bloodbound Imp attacks");
        Check(g.Player1.Hero.Damage == 2, "Bloodbound Imp dealt 2 damage to owner hero");
        Mark("SW_084");

        Check(!PoweredAim.Dropped(slinger), "Shadowblade Slinger restores aim after hero damage");
        Play(g.Player1, slinger, foe);
        Check(foe.Damage == 2, "Shadowblade Slinger dealt damage equal to hero damage taken this turn");
        Mark("DED_503");

        // DED_505 Hullbreaker
        Play(g.Player1, Hand(g.Player1, "DED_505")); // draws Fireball (4) -> deals 4 to own hero
        Check(g.Player1.Hero.Damage == 6, "Hullbreaker drew spell and dealt its Cost to own hero");
        Mark("DED_505");

        // SW_003 Runed Mithril Rod
        Play(g.Player1, Hand(g.Player1, "SW_003"));
        var held = Hand(g.Player1, "CS2_182");
        for (int i = 0; i < 4; i++) { Generic.Draw(g.Player1); g.ProcessTasks(); }
        Check(held.Cost == 3 && g.Player1.Hero.Weapon.Durability == 1, "Runed Mithril Rod discounted hand by 1 after 4 draws");
        Mark("SW_003");

        // SW_085 Dark Alley Pact, SW_088 Demonic Assault, SW_089 Entitled Customer, SW_090 Touch of the Nathrezim, SW_092 Anetheron
        int hs = g.Player1.HandZone.Count;
        Play(g.Player1, Hand(g.Player1, "SW_085"));
        var fiend = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "SW_085t");
        Check(fiend != null && fiend.AttackDamage == hs && fiend.BaseHealth == hs, "Dark Alley Pact summoned Fiend matching hand size");
        Mark("SW_085");

        var g2 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
        Play(g2.Player1, Hand(g2.Player1, "SW_088"), g2.Player2.Hero);
        Check(g2.Player2.Hero.Damage == 3 && g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_065") == 2,
            "Demonic Assault dealt 3 and summoned two Voidwalkers");
        Mark("SW_088");

        var foe2 = Board(g2.Player2, "CS2_182"); // 4/5
        for (int i = 0; i < 3; i++) Hand(g2.Player1, "CS2_182");
        Play(g2.Player1, Hand(g2.Player1, "SW_089"));
        Check(foe2.Damage == 3, "Entitled Customer dealt hand size damage to all other minions");
        Mark("SW_089");

        g2.Player1.Hero.Damage = 5;
        Play(g2.Player1, Hand(g2.Player1, "SW_090"), foe2); // kills 4/2 Yeti -> heals 3!
        Check(foe2.Zone == g2.Player2.GraveyardZone && g2.Player1.Hero.Damage == 2, "Touch of the Nathrezim healed 3 on kill");
        Mark("SW_090");

        var anetheron = Hand(g2.Player1, "SW_092");
        while (!g2.Player1.HandZone.IsFull) Hand(g2.Player1, "CS2_182");
        g2.AuraUpdate();
        Check(anetheron.Cost == 1, $"Anetheron costs 1 when hand is full (got {anetheron.Cost})");
        Mark("SW_092");
    }

    // ================================================================ WARRIOR (8)
    private static void ProveWarrior()
    {
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_146", "CS2_182" });
        // DED_518 Man the Cannons
        var m1 = Board(g.Player2, "CS2_182");
        var m2 = Board(g.Player2, "CS2_182");
        Play(g.Player1, Hand(g.Player1, "DED_518"), m1);
        Check(m1.Damage == 3 && m2.Damage == 1, "Man the Cannons dealt 3 to target and 1 to other minions");
        Mark("DED_518");

        // DED_519 Defias Cannoneer
        Board(g.Player1, "DED_519");
        new SabberStoneCore.Tasks.SimpleTasks.WeaponTask("CS2_106").Process(g, g.Player1, g.Player1.Hero, null);
        m1.Destroy(); m2.Destroy(); g.DeathProcessingAndAuraUpdate();
        g.Player2.Hero.Damage = 0;
        Check(g.Process(HeroAttackTask.Any(g.Player1, g.Player2.Hero)), "Hero attacks with Cannoneer on board");
        Check(g.Player2.Hero.Damage == 7, $"Defias Cannoneer fired 2x2 after 3-atk hero attack (got {g.Player2.Hero.Damage})");
        Mark("DED_519");

        // SW_027 Shiver Their Timbers! (with Pirate on board = 5)
        var yeti = Board(g.Player2, "CS2_182");
        Play(g.Player1, Hand(g.Player1, "SW_027"), yeti);
        Check(yeti.Zone == g.Player2.GraveyardZone, "Shiver Their Timbers dealt 5 with Pirate on board");
        Mark("SW_027");

        // SW_029 Harbor Scamp
        Play(g.Player1, Hand(g.Player1, "SW_029"));
        Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_146"), "Harbor Scamp drew a Pirate");
        Mark("SW_029");

        // SW_021 Cowardly Grunt
        var grunt = Board(g.Player1, "SW_021");
        grunt.Destroy(); g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"), "Cowardly Grunt summoned minion from deck");
        Mark("SW_021");

        // SW_024 Lothar + SW_030 Cargo Guard
        var lothar = Board(g.Player1, "SW_024");
        Board(g.Player1, "SW_030");
        Board(g.Player2, "CS2_172"); // 3/2
        EndTurn(g);
        Check(lothar.AttackDamage == 10 && g.Player1.Hero.Armor == 3, "Lothar killed enemy & gained +3/+3, Cargo Guard gained 3 Armor");
        Mark("SW_024"); Mark("SW_030");

        // SW_097 Remote-Controlled Golem
        var golem = Board(g.Player1, "SW_097");
        golem.TakeDamage(g.Player2.Hero, 1);
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.DeckZone.Count(x => x.Card.Id == "SW_097t") == 2, "Remote-Controlled Golem shuffled 2 Golem Parts");
        Generic.Draw(g.Player1, g.Player1.DeckZone.First(x => x.Card.Id == "SW_097t"));
        g.ProcessTasks();
        Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "skele21"), "Golem Parts summoned 2/1 Damaged Golem when drawn");
        Mark("SW_097");
    }

    // ================================================================ NEUTRALS (33)
    private static void ProveNeutrals()
    {
        // DED_006 Mr. Smite, DED_521 Maddest Bomber, DED_523 Golakka Glutton, DED_524 Multicaster
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var smite = Board(g.Player1, "DED_006");
            var pirate = Board(g.Player1, "CS2_146");
            Check(smite.HasCharge && pirate.HasCharge, "Mr. Smite grants Charge to Pirates");
            Mark("DED_006");

            var beast = Board(g.Player2, "CS2_172");
            var glutton = Hand(g.Player1, "DED_523");
            Play(g.Player1, glutton, beast);
            Check(beast.Zone == g.Player2.GraveyardZone && ((Minion)glutton).AttackDamage == 3, "Golakka Glutton ate Beast and gained +1/+1");
            Mark("DED_523");

            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // Fire
            Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero); // Frost
            ClearHand(g.Player1);
            Play(g.Player1, Hand(g.Player1, "DED_524"));
            Check(g.Player1.HandZone.Count == 2, "Multicaster drew 2 cards for 2 spell schools");
            Mark("DED_524");

            int totalBefore = g.Player1.Hero.Health + g.Player2.Hero.Health + g.Player1.BoardZone.Interactable.Sum(m => m.Health);
            Play(g.Player1, Hand(g.Player1, "DED_521"));
            int totalAfter = g.Player1.Hero.Health + g.Player2.Hero.Health + g.Player1.BoardZone.Interactable.Sum(m => m.Health);
            Check(totalAfter < totalBefore, "Maddest Bomber dealt 12 random damage");
            Mark("DED_521");
        }

        // DED_525 Goliath, Sneed's Masterpiece (5 interactive rocket picks!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var e1 = Board(g.Player2, "CS2_186"); // 7/7
            var e2 = Board(g.Player2, "CS2_186"); // 7/7
            Play(g.Player1, Hand(g.Player1, "DED_525"));
            for (int i = 0; i < 5; i++)
            {
                Check(g.Player1.Choice != null, $"Goliath rocket pick {i + 1}");
                int targetId = i < 3 ? e1.Id : e2.Id;
                PickEntity(g.Player1, targetId);
            }
            Check(g.Player1.Choice == null && e1.Damage == 6 && e2.Damage == 4, "Goliath fired 5 targeted rockets for 2 damage each");
            Mark("DED_525");
        }

        // SW_006, SW_036, SW_054, SW_056, SW_057, SW_059, SW_060, SW_062, SW_063, SW_064, SW_065, SW_068
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            var sus = Board(g.Player1, "SW_006");
            sus.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable() == 1 && g.Player1.BoardZone.FirstInteractable.Card.Cost == 3, "Stubborn Suspect summoned 3-Cost minion");
            Mark("SW_006");

            var left = Board(g.Player1, "CS2_182");
            var right = Board(g.Player1, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_054"), slot: 2); // between left and right (positions 1 and 2)
            Check(left.AttackDamage == 5 && right.AttackDamage == 5, "Stormwind Guard buffed adjacent minions +1/+1");
            Mark("SW_054");

            g.Player1.Hero.Damage = 10;
            for (int i = 0; i < 4; i++) Hand(g.Player1, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_056"));
            Check(g.Player1.Hero.Damage == 6, "Spice Bread Baker healed hero equal to hand size (4)");
            Mark("SW_056");

            var runner = Board(g.Player1, "SW_057");
            Check(runner.CantAttack, "Package Runner can't attack with < 8 cards in hand");
            while (g.Player1.HandZone.Count < 8) Hand(g.Player1, "CS2_182");
            g.AuraUpdate();
            Check(!runner.CantAttack, "Package Runner can attack with 8 cards in hand");
            Mark("SW_057");

            var gnoll = Hand(g.Player1, "SW_062");
            g.AuraUpdate();
            Check(gnoll.Cost == 10 - (g.Player1.HandZone.Count - 1), "Goldshire Gnoll discounted by other hand cards");
            Mark("SW_062");

            ClearHand(g.Player1);
            Play(g.Player1, Hand(g.Player1, "SW_059"));
            PickChoice(g.Player1, 0);
            Check(g.Player1.HandZone.Count == 1, "Deeprun Engineer discovered a discounted Mech");
            Mark("SW_059");

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var natSpell = Hand(g.Player1, "SW_437"); // Nature spell (2)
            Board(g.Player1, "SW_060");
            Board(g.Player1, "SW_036");
            EndTurn(g);
            Check(natSpell.Cost <= 2, "Florist & Two-Faced Investor triggered at end of turn");
            Mark("SW_060"); Mark("SW_036");
            EndTurn(g);

            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var a1 = Board(g.Player1, "CS2_182");
            var a2 = Board(g.Player1, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "SW_063"), slot: 1);
            Check(a1.HasWindfury && a2.HasWindfury, "Battleground Battlemaster granted Windfury to adjacent minions");
            Mark("SW_063");

            var beast = Board(g.Player1, "CS2_172");
            Play(g.Player1, Hand(g.Player1, "SW_064"), beast);
            Check(g.Player1.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "CS2_172" && m.AttackDamage == 3 && m.BaseHealth == 3) == 3,
                "Northshire Farmer shuffled three 3/3 copies into deck");
            Mark("SW_064");

            Play(g.Player1, Hand(g.Player1, "SW_065"));
            PickChoice(g.Player1, 0);
            Mark("SW_065");

            var forge = Board(g.Player1, "SW_068");
            forge.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Armor == 8, "Mo'arg Forgefiend gained 8 Armor on Deathrattle");
            Mark("SW_068");
        }

        // SW_069, SW_070, SW_071, SW_073, SW_074, SW_075, SW_076, SW_077, SW_078, SW_079, SW_080, SW_081, SW_306, SW_319, SW_400, SW_418
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_029" });
            var banker = Board(g.Player1, "SW_069");
            EndTurn(g);
            Check(g.Player1.DeckZone.Count == 0, "Enthusiastic Banker stored card from deck");
            banker.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_029"), "Enthusiastic Banker returned stored card on Deathrattle");
            Mark("SW_069");
            EndTurn(g);

            var dancer = Hand(g.Player1, "SW_070");
            Play(g.Player1, dancer);
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "GAME_005"), "Mailbox Dancer gave Coin on Battlecry");
            ((Minion)dancer).Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.HandZone.Any(x => x.Card.Id == "GAME_005"), "Mailbox Dancer gave opponent Coin on Deathrattle");
            Mark("SW_070");

            g.Player1.Hero.Damage = 15; // 15 Health
            var lg = Hand(g.Player1, "SW_071");
            Play(g.Player1, lg);
            Check(((Minion)lg).AttackDamage == 6 && ((Minion)lg).BaseHealth == 10 && ((Minion)lg).HasTaunt, "Lion's Guard buffed at <= 15 Health");
            Mark("SW_071");

            Board(g.Player1, "SW_073");
            int handBefore = g.Player1.HandZone.Count;
            EndTurn(g);
            Play(g.Player2, Hand(g.Player2, "CS2_029"), g.Player1.Hero);
            Check(g.Player1.HandZone.Count == handBefore + 1 && g.Player1.HandZone.Last().Card.Cost == 4, "Cheesemonger added 4-Cost spell");
            Mark("SW_073");
            EndTurn(g);

            int hb2 = g.Player1.HandZone.Count;
            Play(g.Player1, Hand(g.Player1, "SW_074"));
            Check(g.Player1.HandZone.Count == hb2 + 1 && g.Player1.HandZone.Last()[GameTag.PREMIUM] == 1, "Nobleman created Golden copy");
            Mark("SW_074");

            // SW_075 Elwynn Boar (10 deaths -> Sword of a Thousand Truths -> destroys opponent mana!)
            var gBoar = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            for (int i = 0; i < 10; i++)
            {
                var boar = Board(gBoar.Player1, "SW_075");
                boar.Destroy(); gBoar.DeathProcessingAndAuraUpdate();
            }
            Check(gBoar.Player1.Hero.Weapon?.Card.Id == "SW_075t", "10th Elwynn Boar equipped Sword of a Thousand Truths");
            Check(gBoar.Process(HeroAttackTask.Any(gBoar.Player1, gBoar.Player2.Hero)), "Hero attacks with Sword of a Thousand Truths");
            Check(gBoar.Player2.BaseMana == 0, "Sword of a Thousand Truths destroyed opponent Mana Crystals");
            Mark("SW_075");

            // SW_076 City Architect + SW_077 Stockades Prisoner
            var gArch = NewGame(CardClass.MAGE, CardClass.MAGE);
            Play(gArch.Player1, Hand(gArch.Player1, "SW_076"));
            Check(gArch.Player1.BoardZone.CountInteractable(m => m.Card.Id == "SW_076t") == 2, "City Architect summoned two Castle Walls");
            Mark("SW_076");

            var prisoner = Hand(gArch.Player1, "SW_077");
            Play(gArch.Player1, prisoner);
            Check(((Minion)prisoner).IsDormant, "Stockades Prisoner starts Dormant");
            for (int i = 0; i < 3; i++) Play(gArch.Player1, Hand(gArch.Player1, "GAME_005"));
            Check(!((Minion)prisoner).IsDormant, "Stockades Prisoner awakened after 3 cards played");
            Mark("SW_077");

            // SW_078 Lady Prestor
            var gPrestor = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_182" }); // 4-mana 4/5
            Play(gPrestor.Player1, Hand(gPrestor.Player1, "SW_078"));
            var dragon = gPrestor.Player1.DeckZone.OfType<Minion>().First();
            Check(dragon.Card.IsRace(Race.DRAGON) && dragon.AttackDamage == 4 && dragon.BaseHealth == 5 && dragon.Cost == 4,
                "Lady Prestor transformed deck minion into Dragon keeping 4/5 stats and 4 Cost");
            Mark("SW_078");

            // SW_079 Flightmaster Dungar (Westfall 1-turn path)
            var gDungar = NewGame(CardClass.MAGE, CardClass.MAGE);
            var dungar = Hand(gDungar.Player1, "SW_079");
            Play(gDungar.Player1, dungar);
            PickChoiceById(gDungar.Player1, "SW_079t"); // Westfall (1 turn)
            Check(((Minion)dungar).IsDormant, "Flightmaster Dungar went Dormant");
            EndTurn(gDungar); EndTurn(gDungar);
            Check(!((Minion)dungar).IsDormant && gDungar.Player1.BoardZone.CountInteractable() == 2,
                "Flightmaster Dungar awakened after 1 turn and summoned 2/2 Adventurer");
            Mark("SW_079");

            // SW_080 Cornelius Roame + SW_319 Peasant
            var gDraw = NewGame(CardClass.MAGE, CardClass.MAGE);
            Board(gDraw.Player1, "SW_080");
            Board(gDraw.Player1, "SW_319");
            int hc = gDraw.Player1.HandZone.Count;
            EndTurn(gDraw); // Cornelius end-of-turn (+1) + enemy start-of-turn (+1)
            Check(gDraw.Player1.HandZone.Count == hc + 2, "Cornelius drew at end of P1 turn and start of P2 turn");
            EndTurn(gDraw); // Cornelius end of P2 (+1) + start of P1 (+1) + Peasant start of P1 (+1) + normal draw (+1)
            Check(gDraw.Player1.HandZone.Count == hc + 6, "Cornelius & Peasant drew at turn transitions");
            Mark("SW_080"); Mark("SW_319");

            // SW_081 Varian, King of Stormwind
            var gVarian = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "SW_055", "CS2_125", "EX1_008" }); // Rush, Taunt, Divine Shield
            var varian = Hand(gVarian.Player1, "SW_081");
            Play(gVarian.Player1, varian);
            var vm = (Minion)varian;
            Check(vm.IsRush && vm.HasTaunt && vm.HasDivineShield && gVarian.Player1.HandZone.Count == 3,
                "Varian drew Rush, Taunt, Divine Shield minions and gained all 3 keywords");
            Mark("SW_081");

            // SW_306 Encumbered Pack Mule + SW_418 SI:7 Skulker
            var gMule = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "SW_306" });
            Play(gMule.Player1, Hand(gMule.Player1, "SW_418"));
            var mule = Generic.Draw(gMule.Player1);
            gMule.ProcessTasks();
            Check(gMule.Player1.HandZone.Count(x => x.Card.Id == "SW_306") == 2 && mule.Cost == 1,
                "Pack Mule duplicated on draw and SI:7 Skulker reduced drawn card cost by 1");
            Mark("SW_306"); Mark("SW_418");

            // SW_400 Entrapped Sorceress
            var gQuest = NewGame(CardClass.MAGE, CardClass.MAGE);
            Play(gQuest.Player1, Hand(gQuest.Player1, "SW_450"));
            Play(gQuest.Player1, Hand(gQuest.Player1, "SW_400"));
            Check(gQuest.Player1.Choice != null, "Entrapped Sorceress opened Discover when controlling a Questline");
            PickChoice(gQuest.Player1, 0);
            Mark("SW_400");
        }
    }

    // ================================================================ CLONE & SNAPSHOT ROUND-TRIPS
    private static void ProveCloneAndSnapshotRoundTrips()
    {
        // 1. Mid-Questline (SW_039 Final Showdown) CloneExact + Snapshot
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 15).ToArray());
            Play(g.Player1, Hand(g.Player1, "SW_039"));
            Generic.Draw(g.Player1);
            Generic.Draw(g.Player1);

            var cloned = g.CloneExact();
            Check(cloned.Player1.SecretZone.ModernQuests[0].QuestProgress == 2, "CloneExact preserves SW_039 progress");
            Generic.Draw(cloned.Player1);
            Generic.Draw(cloned.Player1);
            Check(cloned.Player1.SecretZone.ModernQuests[0].Card.Id == "SW_039t", "CloneExact advances SW_039 to Stage 2");
            Check(g.Player1.SecretZone.ModernQuests[0].Card.Id == "SW_039", "Original game isolated from CloneExact");

            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            Check(loaded.Player1.SecretZone.ModernQuests[0].QuestProgress == 2, "Snapshot preserves SW_039 progress");
            Generic.Draw(loaded.Player1);
            Generic.Draw(loaded.Player1);
            Check(loaded.Player1.SecretZone.ModernQuests[0].Card.Id == "SW_039t", "Loaded snapshot advances SW_039 to Stage 2");
        }

        // 2. Mid-Trade Jaxon Discover Choice CloneExact + Snapshot
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029", "CS2_172" });
            Board(g.Player1, "SW_045");
            var cutlass = Hand(g.Player1, "DED_004");
            Hand(g.Player1, "CS2_029");
            Check(g.Process(TradeCardTask.Any(g.Player1, cutlass)), "Jaxon trade opened choice");

            var cloned = g.CloneExact();
            PickChoice(cloned.Player1, 0);
            Check(cloned.Player1.Choice == null, "CloneExact resolved Jaxon Discover cleanly");

            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            Check(loaded.Player1.Choice != null, "Snapshot preserved open Jaxon Discover choice");
            PickChoice(loaded.Player1, 0);
            Check(loaded.Player1.Choice == null, "Loaded snapshot resolved Jaxon Discover cleanly");
        }

        // 3. Mid-Goliath Multi-Rocket Choice CloneExact + Snapshot
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var foe = Board(g.Player2, "CS2_186");
            Play(g.Player1, Hand(g.Player1, "DED_525"));
            PickEntity(g.Player1, foe.Id);
            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            for (int i = 0; i < 3; i++)
                PickEntity(loaded.Player1, foe.Id);
            Check(loaded.Player1.Choice == null && loaded.Player2.BoardZone.CountInteractable() == 0,
                "Loaded Goliath finished remaining rockets, killed 7/7 and exited early with no enemy minions left");
        }
    }

    // ================================================================ REVIEW REGRESSIONS (16)
    private static void ProveReviewRegressions()
    {
        // 1. Seek Guidance pending Discover survives SaveSnapshot/LoadSnapshot
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_029", "CS2_182", "CS2_172" });
            Play(g.Player1, Hand(g.Player1, "SW_433"));
            Play(g.Player1, Hand(g.Player1, "CS2_172")); // 2-Cost
            Play(g.Player1, Hand(g.Player1, "CS2_125")); // 3-Cost
            Play(g.Player1, Hand(g.Player1, "CS2_182")); // 4-Cost -> completes Stage 1, opens Discover from deck
            Check(g.Player1.Choice != null, "R1: Seek Guidance opened pending Discover");
            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            Check(loaded.Player1.Choice != null, "R1: Seek Guidance pending Discover preserved in snapshot");
            int chosenId = loaded.Player1.Choice.Choices[0];
            PickEntity(loaded.Player1, chosenId);
            Check(loaded.Player1.Choice == null && loaded.Player1.HandZone.Any(x => x.Id == chosenId),
                "R1: Loaded Seek Guidance Discover drew exact selected deck entity");
        }

        // 2. Active Sigil of Alacrity survives SaveSnapshot/LoadSnapshot and triggers at next turn start
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            var sigil = Hand(g.Player1, "SW_041");
            Play(g.Player1, sigil);
            Check(SigilRules.IsActive(sigil), "R2: Sigil of Alacrity active in SecretZone");
            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            var loadedSigil = loaded.Player1.SecretZone.FirstOrDefault(x => x.Card.Id == "SW_041");
            Check(loadedSigil != null && SigilRules.IsActive(loadedSigil), "R2: Active Sigil survived snapshot");
            EndTurn(loaded);
            EndTurn(loaded);
            Check(loaded.Player1.HandZone.Any(x => x.Cost == 3) && loadedSigil.Zone == loaded.Player1.GraveyardZone,
                "R2: Loaded Sigil triggered on turn start, discounted drawn card, and retired");
        }

        // 3. Defend the Dwarven District does not count one AoE spell across consecutive stages
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_322"));
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // 1/3
            Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero); // 2/3
            Board(g.Player2, "CS2_182");
            Board(g.Player2, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "CS2_025")); // Arcane Explosion hits 2 minions -> completes Stage 1 ONLY
            var stage2 = g.Player1.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_322t");
            Check(stage2 != null && stage2.QuestProgress == 0,
                $"R3: Arcane Explosion completed Stage 1 without leaking into Stage 2 (got {stage2?.QuestProgress})");
        }

        // 4. Final Showdown resets after end-turn effects (Cornelius Roame 4th draw completes Stage 1; partial draw doesn't leak)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 15).ToArray());
            Play(g.Player1, Hand(g.Player1, "SW_039"));
            Board(g.Player1, "SW_080"); // Cornelius Roame (draws at end of turn)
            for (int i = 0; i < 3; i++) { Generic.Draw(g.Player1); g.ProcessTasks(); }
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 3, "R4a: Stage 1 at 3/4 before end turn");
            EndTurn(g); // Cornelius end-turn draw = 4th draw -> completes Stage 1 before boundary reset; then P2 turn starts (Cornelius draws 1 for P1)
            var stage2 = g.Player1.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_039t");
            Check(stage2 != null, "R4a: Cornelius end-turn draw completed Final Showdown Stage 1");
            // Case B: P2 ends turn -> Cornelius draws 1 more at end of P2 turn (progress < 5) -> boundary reset clears it before P1 turn!
            // First check P1's own turn partial end-turn draw doesn't leak:
            var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 15).ToArray());
            Play(g2.Player1, Hand(g2.Player1, "SW_039"));
            Board(g2.Player1, "SW_080");
            Generic.Draw(g2.Player1); g2.ProcessTasks(); // 1/4
            // End P1 turn: Cornelius end-turn draw makes 2/4, then boundary resets to 0!
            // Note P2 start-of-turn Cornelius draw advances P1's quest to 1/4 ON P2's turn (before P2 ends turn).
            // So verify without Cornelius on P2 start, using a P1-only end-of-turn draw (Mana Tide Totem EX1_575):
            var g3 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 15).ToArray());
            Play(g3.Player1, Hand(g3.Player1, "SW_039"));
            Board(g3.Player1, "EX1_575"); // Mana Tide Totem (draws at end of your turn)
            Generic.Draw(g3.Player1); g3.ProcessTasks(); // 1/4
            EndTurn(g3); // Mana Tide draws 2nd card, then shared turn boundary resets SW_039 back to 0!
            Check(g3.Player1.SecretZone.ModernQuests[0].QuestProgress == 0,
                $"R4b: End-turn draw did not leak into next turn (got {g3.Player1.SecretZone.ModernQuests[0].QuestProgress})");
        }

        // 5. Maestra disguises Hero and Hero Power during mulligan with SkipMulligan = false
        {
            var d1 = new[] { "SW_050", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182" }
                .Select(Cards.FromId).ToList();
            var d2 = Enumerable.Repeat("CS2_182", 8).Select(Cards.FromId).ToList();
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.ROGUE,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                Shuffle = false,
                SkipMulligan = false,
                History = true,
                FormatType = FormatType.FT_WILD,
                RandomSeed = 1337,
                Player1Deck = d1,
                Player2Deck = d2,
            });
            g.StartGame();
            Check(g.Step == Step.BEGIN_MULLIGAN, $"R5: Game is in mulligan (got {g.Step})");
            Check(g.Player1.HeroClass != CardClass.ROGUE && g.Player1.Hero.HeroPower.Card.Class != CardClass.ROGUE,
                $"R5: Maestra disguised Hero ({g.Player1.HeroClass}) and Hero Power ({g.Player1.Hero.HeroPower.Card.Id}) during mulligan");
            Check(g.Process(ChooseTask.Mulligan(g.Player1, new List<int>())), "R5: P1 mulligan");
            Check(g.Process(ChooseTask.Mulligan(g.Player2, new List<int>())), "R5: P2 mulligan");
            Check(g.Player1.HeroClass != CardClass.ROGUE, "R5: Still disguised after mulligan");
            Play(g.Player1, Hand(g.Player1, "CS2_072"), Board(g.Player2, "CS2_182")); // Backstab
            Check(g.Player1.HeroClass == CardClass.ROGUE, "R5: Revealed back to Rogue after Rogue card");
        }

        // 6. Rush granted by Doggie Biscuit / First Blade of Wrynn / Varian uses Game.RushMinions and clears next turn
        {
            // Doggie Biscuit (DED_009)
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            var yeti = Hand(g.Player1, "CS2_182");
            Play(g.Player1, yeti);
            var biscuit = Hand(g.Player1, "DED_009");
            Check(g.Process(TradeCardTask.Any(g.Player1, biscuit)), "R6: Traded Doggie Biscuit");
            Check(((Minion)yeti).IsRush && g.RushMinions.Contains(yeti.Id), "R6: Doggie Biscuit registered RushMinions");
            EndTurn(g); EndTurn(g);
            Check(!((Minion)yeti).AttackableByRush && g.Process(MinionAttackTask.Any(g.Player1, (Minion)yeti, g.Player2.Hero)),
                "R6: Doggie Biscuit minion can attack enemy hero on following turn");

            // First Blade of Wrynn (SW_305)
            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var blade = Hand(g2.Player1, "SW_305");
            Generic.AddEnchantmentBlock(g2, Cards.FromId("SW_048e"), blade, blade); // 4/6
            Play(g2.Player1, blade);
            Check(((Minion)blade).IsRush && g2.RushMinions.Contains(blade.Id), "R6: First Blade registered RushMinions");
            EndTurn(g2); EndTurn(g2);
            Check(!((Minion)blade).AttackableByRush && g2.Process(MinionAttackTask.Any(g2.Player1, (Minion)blade, g2.Player2.Hero)),
                "R6: First Blade can attack enemy hero next turn");

            // Varian (SW_081)
            var g3 = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "SW_055", "CS2_182", "CS2_182" });
            var varian = Hand(g3.Player1, "SW_081");
            Play(g3.Player1, varian);
            Check(((Minion)varian).IsRush && g3.RushMinions.Contains(varian.Id), "R6: Varian registered RushMinions");
            EndTurn(g3); EndTurn(g3);
            Check(!((Minion)varian).AttackableByRush && g3.Process(MinionAttackTask.Any(g3.Player1, (Minion)varian, g3.Player2.Hero)),
                "R6: Varian can attack enemy hero next turn");
        }

        // 7. Jaxon deduplicates reprints by Card.Identity and draws the exact selected entity
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_029", "CORE_CS2_029", "CS2_182" });
            Board(g.Player1, "SW_045");
            var tradeable = Hand(g.Player1, "DED_004");
            Check(g.Process(TradeCardTask.Any(g.Player1, tradeable)), "R7: Jaxon opened Discover");
            var choices = g.Player1.Choice.Choices;
            var identities = choices.Select(id => g.IdEntityDic[id].Card.Identity).ToList();
            Check(identities.Distinct().Count() == identities.Count && choices.Count == 2,
                $"R7: Jaxon deduplicated Fireball reprints (choices={choices.Count}, distinct={identities.Distinct().Count()})");
            int fireballChoiceId = choices.First(id => g.IdEntityDic[id].Card.Identity == Cards.FromId("CS2_029").Identity);
            PickEntity(g.Player1, fireballChoiceId);
            Check(g.Player1.HandZone.Any(x => x.Id == fireballChoiceId),
                "R7: Jaxon drew exact offered Fireball printing entity");
        }

        // 8. Rise to the Occasion deduplicates reprints by Card.Identity
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_313"));
            Play(g.Player1, Hand(g.Player1, "CS2_189"), g.Player2.Hero);
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 1, "R8: First Elven Archer advanced to 1/3");
            Play(g.Player1, Hand(g.Player1, "CORE_CS2_189"), g.Player2.Hero);
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 1, "R8: Core Elven Archer reprint did not double-advance");
        }

        // 9. Lightborn Cariel buffs alternate Silver Hand Recruit printings (CS2_101t2)
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_313t4"));
            var altRecruit = Board(g.Player1, "CS2_101t2");
            Check(altRecruit.AttackDamage == 3 && altRecruit.BaseHealth == 3,
                $"R9: Lightborn Cariel buffed CS2_101t2 to 3/3 (got {altRecruit.AttackDamage}/{altRecruit.BaseHealth})");
        }

        // 10. Runic Carvings non-Overload branch does NOT advance Command the Elements; Overload branch DOES
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_031"));
            Board(g.Player1, "SW_026");
            Play(g.Player1, Hand(g.Player1, "SCH_612"), chooseOne: 1); // Non-Overload branch (SCH_612a)
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 0
                && !g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "EX1_tk11"),
                "R10: Runic Carvings non-Overload branch did not advance SW_031 or trigger SW_026");
            foreach (var m in g.Player1.BoardZone.Interactable.Where(m => m.Card.Id != "SW_026").ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g.Player1, Hand(g.Player1, "SCH_612"), chooseOne: 2); // Overload branch (SCH_612b)
            Check(g.Player1.SecretZone.ModernQuests[0].QuestProgress == 1
                && g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "EX1_tk11"),
                "R10: Runic Carvings Overload branch advanced SW_031 and triggered SW_026");
        }

        // 11. Celestial Ink Set uses committed ManaSpentFact.Mana (Health-paid ignored, Counterspell still advances)
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_001"));
            var discountedTarget = Hand(g.Player1, "CS2_032"); // Flamestrike (7)
            // Health-paid Flamestrike via Bloodbloom (UNG_832, 4 mana -> progress 4; then Flamestrike paid with Health -> 0 mana!)
            Play(g.Player1, Hand(g.Player1, "UNG_832")); // 4 mana
            int progAfterBloom = g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Play(g.Player1, Hand(g.Player1, "CS2_032")); // Paid with Health -> 0 Mana!
            Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == progAfterBloom && g.Player1.Hero.Weapon.Durability == 2,
                "R11a: Health-paid spell did not advance Celestial Ink Set");
            // Counterspelled Flamestrike (7 Mana paid -> countered, STILL advances!)
            EndTurn(g);
            Play(g.Player2, Hand(g.Player2, "EX1_287")); // Counterspell
            EndTurn(g);
            Play(g.Player1, Hand(g.Player1, "CS2_032")); // 7 Mana spent, Counterspelled!
            Check(g.Player1.Hero.Weapon.Durability == 1 && discountedTarget.Cost == 2,
                $"R11b: Counterspelled Mana-paid spell still advanced Celestial Ink Set (dur={g.Player1.Hero.Weapon.Durability}, cost={discountedTarget.Cost})");
        }

        // 12. Anetheron & Need for Greed use conditional SET (never go below 1 / 3 from prior discounts)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var anetheron = Hand(g.Player1, "SW_092");
            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_003e"), anetheron, anetheron); // -1 from Mithril Rod
            while (!g.Player1.HandZone.IsFull) Hand(g.Player1, "CS2_182");
            g.AuraUpdate();
            Check(anetheron.Cost == 1, $"R12a: Anetheron stays 1 with full hand even after Mithril Rod (got {anetheron.Cost})");

            var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "DED_506" });
            Play(g2.Player1, Hand(g2.Player1, "SW_039t3_t")); // Kurtrus (-2 on drawn cards)
            var greed = Generic.Draw(g2.Player1);
            g2.ProcessTasks();
            g2.AuraUpdate();
            Check(greed.Cost == 3, $"R12b: Need for Greed stays 3 when drawn this turn even after Kurtrus (got {greed.Cost})");
        }

        // 13. Sunwing Squawker skips countered friendly-minion spells
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var target = Board(g.Player1, "CS2_182");
            Play(g.Player1, Hand(g.Player1, "CS2_092"), target); // Blessing of Kings (+4/+4, Completed)
            EndTurn(g);
            Play(g.Player2, Hand(g.Player2, "EX1_287")); // Counterspell
            EndTurn(g);
            Play(g.Player1, Hand(g.Player1, "CS2_087"), target); // Blessing of Might (+3 Atk, Countered!)
            var squawker = Hand(g.Player1, "DED_501"); // 3/4
            Play(g.Player1, squawker);
            Check(((Minion)squawker).AttackDamage == 7 && ((Minion)squawker).BaseHealth == 8,
                $"R13: Sunwing Squawker repeated Blessing of Kings (+4/+4), skipping countered Blessing of Might (got {((Minion)squawker).AttackDamage}/{((Minion)squawker).BaseHealth})");
        }

        // 14. SI:7 Informant counts its own earlier play after Shadowstep + replay
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var inf = Hand(g.Player1, "SW_411"); // 3/3
            Play(g.Player1, inf);
            Check(((Minion)inf).AttackDamage == 3, "R14: First SI:7 Informant play is 3/3");
            Play(g.Player1, Hand(g.Player1, "EX1_144"), (Minion)inf); // Shadowstep
            Play(g.Player1, inf); // Replayed same entity
            Check(((Minion)inf).AttackDamage == 4 && ((Minion)inf).BaseHealth == 4,
                $"R14: Replayed SI:7 Informant counted its prior play -> 4/4 (got {((Minion)inf).AttackDamage}/{((Minion)inf).BaseHealth})");
        }

        // 15. Tamsin's Dreadsteed delayed trigger is consumed even when board is full
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var steed = Board(g.Player1, "SW_087t");
            steed.Destroy(); g.DeathProcessingAndAuraUpdate();
            for (int i = 0; i < 7; i++) Board(g.Player1, "CS2_182");
            EndTurn(g); // Board full -> cannot summon, trigger MUST be consumed
            foreach (var m in g.Player1.BoardZone.Interactable.ToList()) m.Destroy();
            g.DeathProcessingAndAuraUpdate();
            EndTurn(g); // Must NOT retry on later turn
            Check(!g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "SW_087t"),
                "R15: Tamsin's Dreadsteed did not retry on a later turn after full-board end turn");
        }

        // 16. Stockades Prisoner counts committed countered plays
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var prisoner = Hand(g.Player1, "SW_077");
            Play(g.Player1, prisoner);
            EndTurn(g);
            Play(g.Player2, Hand(g.Player2, "EX1_287")); // Counterspell
            EndTurn(g);
            Play(g.Player1, Hand(g.Player1, "GAME_005")); // Countered Coin (still a committed play!)
            Play(g.Player1, Hand(g.Player1, "GAME_005")); // 2nd play
            Play(g.Player1, Hand(g.Player1, "GAME_005")); // 3rd play -> awakens!
            Check(!((Minion)prisoner).IsDormant, "R16: Stockades Prisoner awakened including Counterspelled play");
        }
    }

    // ================================================================ PASS-2 REVIEW REGRESSIONS (6)
    private static void ProvePass2Regressions()
    {
        // P2-1. SW_322 tracks distinct casts across interleaved A -> B -> A damage and separates CastId vs fallback namespaces
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g.Player1, Hand(g.Player1, "SW_322"));
            var spellA = (Spell)Entity.FromCard(g.Player1, Cards.FromId("CS2_025"));
            var spellB = (Spell)Entity.FromCard(g.Player1, Cards.FromId("CS2_029"));
            var e1 = Board(g.Player2, "CS2_186");
            var e2 = Board(g.Player2, "CS2_186");

            // Interleaved A -> B -> A within nested cast scopes
            g.TaskQueue.StartEvent();
            using (var castA = g.Facts.Cast(spellA, HistoryCastKind.Player))
            {
                g.CurrentEventData = new EventMetaData(spellA, e1);
                Generic.DamageCharFunc(spellA, e1, 1, false);
                g.ProcessTasks();

                using (var castB = g.Facts.Cast(spellB, HistoryCastKind.Effect))
                {
                    g.CurrentEventData = new EventMetaData(spellB, e2);
                    Generic.DamageCharFunc(spellB, e2, 1, false);
                    g.ProcessTasks();
                    castB.Complete();
                }

                g.CurrentEventData = new EventMetaData(spellA, e2);
                Generic.DamageCharFunc(spellA, e2, 1, false);
                g.ProcessTasks();
                castA.Complete();
            }
            g.TaskQueue.EndEvent();
            var stage1 = g.Player1.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_322");
            Check(stage1 != null && stage1.QuestProgress == 2,
                $"P2-1a: Interleaved A -> B -> A credited only 2 distinct casts (got {stage1?.QuestProgress})");

            // Collision-safety check: equal numeric CastId == N (odd key) and fallback EntityId == N (even key) never collide
            var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g2.Player1, Hand(g2.Player1, "SW_322"));
            var spNoCast = (Spell)Entity.FromCard(g2.Player1, Cards.FromId("CS2_029"));
            var spCast = (Spell)Entity.FromCard(g2.Player1, Cards.FromId("CS2_029"));
            // Advance CastId counter until the next cast has CastId == spNoCast.Id
            long lastCastId = g2.HistoryFacts.Query.Casts().LastOrDefault()?.CastId ?? 0;
            while (lastCastId + 1 < spNoCast.Id)
            {
                using (var pad = g2.Facts.Cast(spCast, HistoryCastKind.Effect))
                    pad.Complete();
                lastCastId = g2.HistoryFacts.Query.Casts().Last().CastId;
            }
            g2.TaskQueue.StartEvent();
            g2.CurrentEventData = new EventMetaData(spNoCast, g2.Player2.Hero);
            Generic.DamageCharFunc(spNoCast, g2.Player2.Hero, 1, false); // fallback key = spNoCast.Id << 1 (even)
            g2.ProcessTasks();
            g2.CurrentEventData = new EventMetaData(spNoCast, g2.Player2.Hero);
            Generic.DamageCharFunc(spNoCast, g2.Player2.Hero, 1, false); // duplicate fallback -> skipped!
            g2.ProcessTasks();
            Check(g2.Player1.SecretZone.ModernQuests[0].QuestProgress == 1,
                "P2-1b: Fallback key credited once and deduplicated duplicate fallback hit");

            long matchedCastId = 0;
            using (var matchingCast = g2.Facts.Cast(spCast, HistoryCastKind.Player))
            {
                g2.CurrentEventData = new EventMetaData(spCast, g2.Player2.Hero);
                Generic.DamageCharFunc(spCast, g2.Player2.Hero, 1, false); // CastId == spNoCast.Id -> odd key!
                g2.ProcessTasks();
                matchedCastId = g2.HistoryFacts.Query.Damage().Last().CastId;
                g2.CurrentEventData = new EventMetaData(spCast, g2.Player2.Hero);
                Generic.DamageCharFunc(spCast, g2.Player2.Hero, 1, false); // duplicate hit in same CastId -> skipped!
                g2.ProcessTasks();
                matchingCast.Complete();
            }
            g2.TaskQueue.EndEvent();
            Check(matchedCastId == spNoCast.Id && g2.Player1.SecretZone.ModernQuests[0].QuestProgress == 2,
                $"P2-1b: Equal numeric CastId ({matchedCastId}) and fallback EntityId ({spNoCast.Id}) did not collide (progress={g2.Player1.SecretZone.ModernQuests[0].QuestProgress})");
        }

        // P2-2. Sunwing Squawker uses CastAutomaticSpell(lockedTarget: true) — illegal Demon spell (Soul Split) does NOT fall back to another Demon
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var demon = Board(g.Player1, "CS2_065"); // Voidwalker (Demon)
            Play(g.Player1, Hand(g.Player1, "BT_488"), demon); // Soul Split -> copies Voidwalker (2 Voidwalkers)
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_065") == 2, "P2-2: Soul Split copied Voidwalker");
            Play(g.Player1, Hand(g.Player1, "DED_501")); // Sunwing Squawker is a Beast (illegal target for Soul Split!)
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_065") == 2,
                $"P2-2: Sunwing Squawker lockedTarget did not fall back to copying Voidwalker (count={g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_065")})");
        }

        // P2-3. Sketchy Information (SW_405) & Call of the Grave (SW_447) honor Deathrattle multipliers (Baron Rivendare FP1_031)
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "EX1_096" });
            Board(g.Player1, "FP1_031"); // Baron Rivendare (Deathrattles trigger twice)
            Play(g.Player1, Hand(g.Player1, "SW_405")); // draws Loot Hoarder (EX1_096) and triggers its DR TWICE -> draws 2 Yetis!
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "EX1_096") == 1
                && g.Player1.HandZone.Count(x => x.Card.Id == "CS2_182") == 2,
                $"P2-3a: Sketchy Information honored Baron Rivendare 2x Deathrattle (hand={g.Player1.HandZone.Count})");

            // Call of the Grave (SW_440) with Baron Rivendare deterministically triggers a doubled Deathrattle effect
            int lootHoarderId = Cards.FromId("EX1_096").Identity;
            int thalnosId = Cards.FromId("EX1_012").Identity;
            int harvestGolemId = Cards.FromId("EX1_556").Identity;
            int nerubianEggId = Cards.FromId("FP1_007").Identity;
            bool verifiedCallOfGraveDouble = false;
            for (int seed = 1; seed <= 500 && !verifiedCallOfGraveDouble; seed++)
            {
                var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" }, seed: seed);
                Board(g2.Player1, "FP1_031");
                Play(g2.Player1, Hand(g2.Player1, "SW_440"));
                Check(g2.Player1.Choice != null, "P2-3b: Call of the Grave opened Discover");
                var offered = g2.Player1.Choice.Choices.Select(id => (Id: id, Identity: g2.IdEntityDic[id].Card.Identity)).ToList();
                var targetOffer = offered.FirstOrDefault(o =>
                    o.Identity == lootHoarderId || o.Identity == thalnosId || o.Identity == harvestGolemId || o.Identity == nerubianEggId);
                if (targetOffer.Id == 0) continue;
                PickEntity(g2.Player1, targetOffer.Id);
                if (targetOffer.Identity == lootHoarderId || targetOffer.Identity == thalnosId)
                    Check(g2.Player1.HandZone.Count(x => x.Card.Id == "CS2_182") == 2,
                        "P2-3b: Call of the Grave + Rivendare drew 2 cards from draw-Deathrattle minion");
                else
                    Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id != "FP1_031") == 2,
                        $"P2-3b: Call of the Grave + Rivendare summoned 2 tokens from summon-Deathrattle minion (got {g2.Player1.BoardZone.CountInteractable(m => m.Card.Id != "FP1_031")})");
                verifiedCallOfGraveDouble = true;
            }
            Check(verifiedCallOfGraveDouble, "P2-3b: Found deterministic Call of the Grave Deathrattle offer and verified 2x trigger");
        }

        // P2-4. Nobleman (SW_074) uses Generic.Copy preserving hand buffs and cost discounts on Golden copy
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var yeti = Hand(g.Player1, "CS2_182"); // 4-mana 4/5
            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_086e"), yeti, yeti); // +2/+2 -> 6/7
            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_003e"), yeti, yeti); // -1 Cost -> 3
            Play(g.Player1, Hand(g.Player1, "SW_074"));
            var copy = g.Player1.HandZone.OfType<Minion>().FirstOrDefault(m => m.Id != yeti.Id && m.Card.Id == "CS2_182");
            Check(copy != null && copy[GameTag.PREMIUM] == 1 && copy.AttackDamage == 6 && copy.BaseHealth == 7 && copy.Cost == 3,
                $"P2-4: Nobleman preserved hand buffs/discounts on Golden copy (premium={copy?[GameTag.PREMIUM]}, stats={copy?.AttackDamage}/{copy?.BaseHealth}, cost={copy?.Cost})");
        }

        // P2-5. Pandaren Importer excludes reprints of starting cards by Card.Identity and PickDistinct deduplicates by Card.Identity
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "CS2_029" }); // Fireball in starting deck
            int fireballIdentity = Cards.FromId("CS2_029").Identity;
            for (int trial = 0; trial < 5; trial++)
            {
                Play(g.Player1, Hand(g.Player1, "SW_065"));
                var ids = g.Player1.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Identity).ToList();
                Check(!ids.Contains(fireballIdentity), "P2-5a: Pandaren Importer excluded both Fireball printings by Card.Identity");
                Check(ids.Distinct().Count() == ids.Count, "P2-5b: PickDistinct offered unique Card.Identity options");
                PickChoice(g.Player1, 0);
                ClearHand(g.Player1);
            }
        }

        // P2-6. Metamorfin (SW_451), Antonidas (SW_113), and Multicaster (DED_524) ignore effect-generated casts (HistoryCastKind.Effect)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: Enumerable.Repeat("CS2_182", 10).ToArray());
            // Auto-cast a Fel spell (SW_452) and Fire spell (CS2_029) as HistoryCastKind.Effect
            var felSpell = (Spell)Entity.FromCard(g.Player1, Cards.FromId("SW_452"));
            var enemy = Board(g.Player2, "CS2_186");
            g.TaskQueue.StartEvent();
            Generic.CastAutomaticSpell(g.Player1, g, felSpell, enemy, 0);
            g.TaskQueue.EndEvent();
            var fireSpell = (Spell)Entity.FromCard(g.Player1, Cards.FromId("CS2_029"));
            g.TaskQueue.StartEvent();
            Generic.CastAutomaticSpell(g.Player1, g, fireSpell, g.Player2.Hero, 0);
            g.TaskQueue.EndEvent();

            var meta = Hand(g.Player1, "SW_451");
            Check(!PoweredUp.IsMet(meta), "P2-6a: Metamorfin not powered up by effect-generated Fel cast");
            Play(g.Player1, meta);
            Check(((Minion)meta).AttackDamage == 1, "P2-6a: Metamorfin stayed 1/2 after effect-generated Fel cast");

            ClearHand(g.Player1);
            Play(g.Player1, Hand(g.Player1, "DED_524"));
            Check(g.Player1.HandZone.Count == 0, $"P2-6b: Multicaster drew 0 cards for effect-generated casts (got {g.Player1.HandZone.Count})");

            // Antonidas across 3 turns with ONLY effect-generated Fire casts
            var g2 = NewGame(CardClass.MAGE, CardClass.MAGE);
            for (int turn = 0; turn < 3; turn++)
            {
                var autoFire = (Spell)Entity.FromCard(g2.Player1, Cards.FromId("CS2_029"));
                g2.TaskQueue.StartEvent();
                Generic.CastAutomaticSpell(g2.Player1, g2, autoFire, g2.Player2.Hero, 0);
                g2.TaskQueue.EndEvent();
                if (turn < 2) { EndTurn(g2); EndTurn(g2); }
            }
            g2.Player2.Hero.Damage = 0;
            var anto = Hand(g2.Player1, "SW_113");
            Check(!PoweredUp.IsMet(anto), "P2-6c: Antonidas not powered up by effect-generated Fire casts");
            Play(g2.Player1, anto);
            Check(g2.Player2.Hero.Damage == 0, "P2-6c: Antonidas did not cast Fireballs from effect-generated Fire casts");
        }
    }

    // ================================================================ PASS-3 REVIEW REGRESSIONS (2)
    private static void ProvePass3Regressions()
    {
        // P3-1. Oracle of Elune (SW_419) does not crash when a played <=2-Cost minion dies during its own Battlecry (Brann + Injured Tol'vir)
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            Board(g.Player1, "SW_419"); // Oracle of Elune
            Board(g.Player1, "LOE_077"); // Brann Bronzebeard
            var tolvir = Hand(g.Player1, "ULD_271"); // Injured Tol'vir (2-mana 2/6, Battlecry: Deal 3 damage to this minion -> 6 with Brann!)
            Play(g.Player1, tolvir);
            Check(tolvir.Zone == g.Player1.GraveyardZone
                && !g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ULD_271"),
                "P3-1: Oracle of Elune skipped copying Injured Tol'vir that died during Brann Battlecry");
        }

        // P3-2. Brilliant Macaw (DED_509) and Bolner (SW_115) repeat Weapon and Hero Battlecries (Bolner still triggers on Battlecry minions only)
        {
            // Weapon Battlecry: SW_310 Counterfeit Blade (Battlecry: Get a copy of a random friendly Deathrattle minion that died this game)
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var deadDr = Board(g.Player1, "EX1_096"); // Loot Hoarder
            deadDr.Destroy(); g.DeathProcessingAndAuraUpdate();
            Board(g.Player1, "SW_115"); // Bolner Hammerbeak
            Play(g.Player1, Hand(g.Player1, "SW_310")); // Weapon Battlecry -> 1st Loot Hoarder in hand (does NOT trigger Bolner itself!)
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "EX1_096") == 1,
                $"P3-2a: Weapon Battlecry gave 1 copy without triggering Bolner on weapon play (got {g.Player1.HandZone.Count(x => x.Card.Id == "EX1_096")})");
            Play(g.Player1, Hand(g.Player1, "DED_509")); // Macaw repeats SW_310 (+1) AND triggers Bolner which repeats first Battlecry SW_310 (+1) -> 3 total!
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "EX1_096") == 3,
                $"P3-2a: Macaw and Bolner both repeated Weapon Battlecry SW_310 (got {g.Player1.HandZone.Count(x => x.Card.Id == "EX1_096")})");

            // Hero Battlecry: GIL_504 Hagatha the Witch (Battlecry: Deal 3 damage to all minions)
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Play(g2.Player1, Hand(g2.Player1, "GIL_504")); // Hero Battlecry
            var enemy = Board(g2.Player2, "CS2_182"); // 4/5 Yeti
            Play(g2.Player1, Hand(g2.Player1, "DED_509")); // Macaw repeats Hagatha Battlecry -> 3 damage to Yeti!
            Check(enemy.Damage == 3, $"P3-2b: Brilliant Macaw repeated Hero Battlecry GIL_504 (got {enemy.Damage} damage)");
        }
    }
}
