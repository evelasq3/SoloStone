using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BarrensProof
{
    private static readonly string[] AllCollectibleIds =
    {
        "BAR_020", "BAR_021", "BAR_022", "BAR_024", "BAR_025", "BAR_026", "BAR_027", "BAR_030",
        "BAR_031", "BAR_032", "BAR_033", "BAR_034", "BAR_035", "BAR_037", "BAR_038", "BAR_040",
        "BAR_041", "BAR_042", "BAR_043", "BAR_044", "BAR_045", "BAR_048", "BAR_060", "BAR_061",
        "BAR_062", "BAR_063", "BAR_064", "BAR_065", "BAR_069", "BAR_070", "BAR_071", "BAR_072",
        "BAR_073", "BAR_074", "BAR_075", "BAR_076", "BAR_077", "BAR_078", "BAR_079", "BAR_080",
        "BAR_081", "BAR_082", "BAR_305", "BAR_306", "BAR_307", "BAR_308", "BAR_309", "BAR_310",
        "BAR_311", "BAR_312", "BAR_313", "BAR_314", "BAR_315", "BAR_316", "BAR_317", "BAR_318",
        "BAR_319", "BAR_320", "BAR_321", "BAR_322", "BAR_323", "BAR_324", "BAR_334", "BAR_430",
        "BAR_533", "BAR_534", "BAR_535", "BAR_536", "BAR_537", "BAR_538", "BAR_539", "BAR_540",
        "BAR_541", "BAR_542", "BAR_544", "BAR_545", "BAR_546", "BAR_547", "BAR_549", "BAR_550",
        "BAR_551", "BAR_552", "BAR_705", "BAR_720", "BAR_721", "BAR_735", "BAR_743", "BAR_744",
        "BAR_745", "BAR_748", "BAR_750", "BAR_751", "BAR_801", "BAR_812", "BAR_840", "BAR_841",
        "BAR_842", "BAR_843", "BAR_844", "BAR_845", "BAR_846", "BAR_847", "BAR_848", "BAR_854",
        "BAR_860", "BAR_871", "BAR_873", "BAR_875", "BAR_876", "BAR_878", "BAR_879", "BAR_880",
        "BAR_881", "BAR_888", "BAR_890", "BAR_891", "BAR_896", "BAR_902", "BAR_910", "BAR_911",
        "BAR_912", "BAR_913", "BAR_914", "BAR_915", "BAR_916", "BAR_917", "BAR_918", "BAR_919",
        "WC_003", "WC_004", "WC_005", "WC_006", "WC_007", "WC_008", "WC_013", "WC_014",
        "WC_015", "WC_016", "WC_017", "WC_020", "WC_021", "WC_022", "WC_023", "WC_024",
        "WC_025", "WC_026", "WC_027", "WC_028", "WC_029", "WC_032", "WC_033", "WC_034",
        "WC_035", "WC_036", "WC_037", "WC_040", "WC_041", "WC_042", "WC_701", "WC_803",
        "WC_805", "WC_806"
    };

    [GroupProof("wild-barrens")]
    internal static void Run()
    {
        var tests = new (string Name, Action Test)[]
        {
            ("AllCollectibles", TestAllCollectiblesImplemented),
            ("Frenzy", TestFrenzySuite),
            ("Sigils", TestSigils),
            ("Brukan", TestBrukanNatureSpellDamage),
            ("Kazakus", TestKazakusCraftingAndCloneSnapshot),
            ("ExcessDamage", TestExcessDamageSpells),
            ("Mankrik", TestMankrikAndOlgra),
            ("WatchPosts", TestWatchPostsAndKargal),
            ("VoljinScoundrel", TestVoljinSwapAndSouthseaScoundrel),
            ("Celestial", TestCelestialAlignmentAndDruid),
            ("HunterMage", TestHunterAndMage),
            ("PaladinSmythe", TestPaladinSmytheAndSecrets),
            ("PriestSerena", TestPriestHealingAndSerena),
            ("Rogue", TestRogueYoinkAmbusherAndPoisons),
            ("Shaman", TestShamanCards),
            ("Warlock", TestWarlockCards),
            ("Warrior", TestWarriorCards),
            ("Naralex", TestArchdruidNaralex),
            ("CloneSnapshot", TestCloneAndSnapshotRoundTrip),
            ("AstraReviewFixes", TestAstraReviewFixes),
            ("AstraPass2Fixes", TestAstraPass2Fixes),
            ("PlayerOneTurnEffects", TestPlayerOneTurnEffects),
        };
        var failures = new List<string>();
        foreach (var (name, test) in tests)
        {
            try { test(); }
            catch (Exception ex) { failures.Add($"{name}: {ex.Message}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}"); }
        }
        if (failures.Count > 0)
        {
            foreach (var f in failures) Console.WriteLine("FAIL " + f);
            throw new Exception($"{failures.Count} Barrens proof section(s) failed.");
        }
        Console.WriteLine($"PASS wild-barrens ({AllCollectibleIds.Length}/{AllCollectibleIds.Length} collectibles verified)");
    }

    private static Game NewGame(CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        string deckCard = "CS2_182", int deckSize = 15, int mana = 10)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 42,
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(deckCard), deckSize).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(deckCard), deckSize).ToList(),
        });
        game.StartGame();
        game.Process(ChooseTask.Mulligan(game.Player1, new List<int>()));
        game.Process(ChooseTask.Mulligan(game.Player2, new List<int>()));
        game.Player1.BaseMana = mana;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = mana;
        game.Player2.UsedMana = 0;
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable PutInHand(Controller c, string id)
    {
        var e = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(e);
        return e;
    }

    private static Minion Summon(Controller c, string id)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(id), null, c.BoardZone);
        if (m.Card.Power?.Aura != null) m.Card.Power.Aura.Activate(m);
        if (m.Card.Power?.Trigger != null && m.ActivatedTrigger == null) m.Card.Power.Trigger.Activate(m);
        return m;
    }

    private static void Play(Game g, IPlayable card, IPlayable target = null, int position = 0)
    {
        g.Process(PlayCardTask.Any(card.Controller, card, target, position));
        g.DeathProcessingAndAuraUpdate();
    }

    private static void PickFirstChoice(Game g, Controller c)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > 0, "expected active choice");
        var decision = g.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == c.Id);
        if (decision != null && decision.Kind == SabberStoneCore.Model.Decisions.DecisionKind.SuspendedEffect)
        {
            Check(g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(
                decision.Id, decision.ControllerId, new[] { c.Choice.Choices[0] }), out var err),
                "decision answer failed: " + err);
        }
        else
        {
            Check(g.Process(ChooseTask.Pick(c, c.Choice.Choices[0])), "ChooseTask.Pick failed");
        }
        g.DeathProcessingAndAuraUpdate();
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Barrens: " + message);

    private static void TestAllCollectiblesImplemented()
    {
        Check(AllCollectibleIds.Length == 162, $"expected 162 collectibles, got {AllCollectibleIds.Length}");
        var missing = AllCollectibleIds.Where(id => !Cards.TryFromId(id, out var c) || !c.Implemented).ToArray();
        Check(missing.Length == 0, "unimplemented collectibles: " + string.Join(", ", missing));
    }

    private static void TestFrenzySuite()
    {
        // BAR_020 Razormane Raider
        {
            var g = NewGame();
            var raider = Summon(g.Player1, "BAR_020");
            var enemy = Summon(g.Player2, "CS2_182");
            int hpBefore = enemy.Health + g.Player2.Hero.Health;
            raider.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(enemy.Health + g.Player2.Hero.Health < hpBefore, "BAR_020 attacks random enemy on Frenzy");
            Check(!FrenzyRules.HasUnspent(raider), "BAR_020 Frenzy spent");
        }
        // BAR_021 Gold Road Grunt
        {
            var g = NewGame();
            var grunt = Summon(g.Player1, "BAR_021");
            grunt.TakeDamage(g.Player2.Hero, 3);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Armor == 3, "BAR_021 gains Armor equal to damage taken");
        }
        // BAR_022 Peon
        {
            var g = NewGame(p1: CardClass.MAGE);
            var peon = Summon(g.Player1, "BAR_022");
            var before = g.Player1.HandZone.ToHashSet();
            peon.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            // A Shatter spell (e.g. CATA_489 Arcane Flow) splits into two halves (tag 4240) at opposite hand edges.
            var added = g.Player1.HandZone.Where(c => !before.Contains(c)).ToArray();
            Check(g.Player1.HandZone.Count == before.Count + added.Length
                && (added.Length == 1 || (added.Length == 2 && added.All(c => c.Card[(GameTag)4240] == 1))),
                $"BAR_022 adds 1 class spell (or 2 Shatter halves) to hand (before={before.Count}, after={g.Player1.HandZone.Count})");
            Check(added.All(c => c.Card.Type == CardType.SPELL), "BAR_022 added card is spell");
        }
        // BAR_024 Oasis Thrasher
        {
            var g = NewGame();
            var t = Summon(g.Player1, "BAR_024");
            int hp = g.Player2.Hero.Health;
            t.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Health == hp - 3, "BAR_024 deals 3 to enemy hero");
        }
        // BAR_025 Sunwell Initiate
        {
            var g = NewGame();
            var m = Summon(g.Player1, "BAR_025");
            m.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(m.HasDivineShield, "BAR_025 gains Divine Shield");
        }
        // BAR_031 Sunscale Raptor
        {
            var g = NewGame();
            var r = Summon(g.Player1, "BAR_031");
            int deckBefore = g.Player1.DeckZone.Count;
            r.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count == deckBefore + 1, "BAR_031 shuffles raptor into deck");
            var shuffled = g.Player1.DeckZone.FirstOrDefault(p => p.Card.Id == "BAR_031");
            Check(shuffled != null && shuffled[GameTag.ATK] == 3 && shuffled[GameTag.HEALTH] == 4, "BAR_031 shuffled raptor is 3/4");
        }
        // BAR_070 Gruntled Patron
        {
            var g = NewGame();
            var p = Summon(g.Player1, "BAR_070");
            p.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Count == 2, "BAR_070 summons another Gruntled Patron");
        }
        // BAR_071 Taurajo Brave
        {
            var g = NewGame();
            var b = Summon(g.Player1, "BAR_071");
            Summon(g.Player2, "CS2_182");
            b.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.BoardZone.Count == 0, "BAR_071 destroys random enemy minion");
        }
        // BAR_073 Barrens Blacksmith
        {
            var g = NewGame();
            var b = Summon(g.Player1, "BAR_073");
            var ally = Summon(g.Player1, "CS2_182");
            int atk = ally.AttackDamage, hp = ally.Health;
            b.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(ally.AttackDamage == atk + 2 && ally.Health == hp + 2, "BAR_073 buffs other minions +2/+2");
        }
        // BAR_078 Blademaster Samuro
        {
            var g = NewGame();
            var s = Summon(g.Player1, "BAR_078");
            s.AttackDamage = 3;
            var e = Summon(g.Player2, "CS2_182"); // 4/5
            s.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(e.Health == 2, "BAR_078 deals Attack damage to enemy minions");
        }
        // BAR_320 Efficient Octo-bot
        {
            var g = NewGame();
            var h = PutInHand(g.Player1, "CS2_182");
            int cost = h.Cost;
            var o = Summon(g.Player1, "BAR_320");
            o.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(h.Cost == cost - 1, "BAR_320 reduces hand cost by 1");
        }
        // BAR_538 Druid of the Plains
        {
            var g = NewGame();
            var d = Summon(g.Player1, "BAR_538");
            d.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Any(m => m.Card.Id == "BAR_538t" && m.HasTaunt), "BAR_538 transforms into 6/7 Kodo with Taunt");
        }
        // BAR_840 Whirling Combatant
        {
            var g = NewGame();
            var e = Summon(g.Player2, "CS2_182");
            var w = PutInHand(g.Player1, "BAR_840");
            Play(g, w);
            Check(e.Health == 4, "BAR_840 Battlecry deals 1 to other minions");
            var wm = g.Player1.BoardZone.First(m => m.Card.Id == "BAR_840");
            wm.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(e.Health == 3, "BAR_840 Frenzy deals 1 to other minions");
        }
        // BAR_843 Warsong Envoy
        {
            var g = NewGame();
            var w = Summon(g.Player1, "BAR_843");
            g.Player2.Hero.TakeDamage(g.Player1.Hero, 2);
            w.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(w.AttackDamage == 3, $"BAR_843 gains +1 Atk per damaged char (got {w.AttackDamage})");
        }
        // BAR_896 Stonemaul Anchorman
        {
            var g = NewGame();
            var s = Summon(g.Player1, "BAR_896");
            int hand = g.Player1.HandZone.Count;
            s.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == hand + 1, "BAR_896 draws a card on Frenzy");
        }
        // WC_008 Sin'dorei Scentfinder
        {
            var g = NewGame();
            var s = Summon(g.Player1, "WC_008");
            s.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 4, "WC_008 summons four 1/1 Hyenas");
        }
        // WC_026 Kresh, Lord of Turtling
        {
            var g = NewGame();
            var k = Summon(g.Player1, "WC_026");
            k.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Armor == 8, "WC_026 gains 8 Armor on Frenzy");
            k.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Weapon?.Card.Id == "WC_026t", "WC_026 equips Turtle Spike on Deathrattle");
        }
        // Silenced/lethal guard
        {
            var g = NewGame();
            var o = Summon(g.Player1, "BAR_024");
            o.Silence();
            int hp = g.Player2.Hero.Health;
            o.TakeDamage(g.Player2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Health == hp, "Silenced Frenzy does not fire");
        }
    }

    private static void TestSigils()
    {
        var g = NewGame(p1: CardClass.DEMONHUNTER);
        var e = Summon(g.Player2, "CS2_182"); // 4/5
        var sFlame = PutInHand(g.Player1, "BAR_306");
        var sSilence = PutInHand(g.Player1, "BAR_705");
        var sSummon = PutInHand(g.Player1, "WC_003");
        Play(g, sFlame);
        Play(g, sSilence);
        Play(g, sSummon);
        Check(SigilRules.IsActive(sFlame) && SigilRules.IsActive(sSilence) && SigilRules.IsActive(sSummon),
            "All 3 Sigils wait in SecretZone");
        g.Process(EndTurnTask.Any(g.Player1));
        g.Process(EndTurnTask.Any(g.Player2));
        g.DeathProcessingAndAuraUpdate();
        Check(!SigilRules.IsActive(sFlame) && !SigilRules.IsActive(sSilence) && !SigilRules.IsActive(sSummon),
            "All 3 Sigils retired at start of next turn");
        Check(e.Health == 2, "BAR_306 dealt 3 damage to enemy minion");
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "WC_003t") == 2, "WC_003 summoned two 2/2 Demons");
    }

    private static void TestBrukanNatureSpellDamage()
    {
        var g = NewGame(p1: CardClass.SHAMAN);
        var brukan = Summon(g.Player1, "BAR_048");
        var e = Summon(g.Player2, "CS2_182"); // 4/5
        var chain = PutInHand(g.Player1, "BAR_044"); // Nature spell, 2 base damage
        Play(g, chain, e);
        Check(e.IsDead || e.Health <= 0, "BAR_048 adds +3 Nature Spell Damage to Chain Lightning");

        // Fire/non-Nature spell unaffected
        var g2 = NewGame(p1: CardClass.SHAMAN);
        Summon(g2.Player1, "BAR_048");
        var e2 = Summon(g2.Player2, "CS2_182"); // 4/5
        var pf = PutInHand(g2.Player1, "WC_020"); // Fire spell, 3 base damage
        Play(g2, pf);
        Check(e2.Health == 2, "BAR_048 does NOT boost Fire spells");

        // Silenced Bru'kan stops boosting (at 10 mana BAR_044 upgraded to Rank 3 = 4 dmg)
        var g3 = NewGame(p1: CardClass.SHAMAN);
        var b3 = Summon(g3.Player1, "BAR_048");
        b3.Silence();
        var e3 = Summon(g3.Player2, "CS2_182"); // 4/5
        Play(g3, PutInHand(g3.Player1, "BAR_044"), e3);
        Check(e3.Health == 1, $"Silenced BAR_048 grants no Nature Spell Damage (got {e3.Health})");
    }

    private static void TestKazakusCraftingAndCloneSnapshot()
    {
        var g = NewGame(deckCard: "CS2_120", deckSize: 10); // 2-cost minions, no 4-cost
        var k = PutInHand(g.Player1, "BAR_079");
        Check(PoweredUp.IsMet(k), "BAR_079 glowing when no 4-cost cards in deck");
        Play(g, k);
        // Step 1: pick golem size
        Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "BAR_079 offers 3 Golem sizes");
        PickFirstChoice(g, g.Player1);
        // Step 2: pick keyword herb (test clone mid-choice and resume to completion!)
        var clonedMid = g.CloneExact();
        Check(clonedMid.Player1.Choice != null && clonedMid.Player1.Choice.Choices.Count == 3, "BAR_079 mid-choice survives CloneExact");
        PickFirstChoice(clonedMid, clonedMid.Player1);
        PickFirstChoice(clonedMid, clonedMid.Player1);
        var clonedGolem = clonedMid.Player1.HandZone.LastOrDefault(p => p.Card.Id == "BAR_079_m1");
        Check(clonedGolem != null && clonedGolem.Card[GameTag.MODULAR_ENTITY_PART_1] != 0 && clonedGolem.Card[GameTag.MODULAR_ENTITY_PART_2] != 0,
            "BAR_079 cloned mid-choice finishes crafting Golem");
        int clonedKw = clonedGolem.Card[GameTag.RUSH] | clonedGolem.Card[GameTag.TAUNT] | clonedGolem.Card[GameTag.DIVINE_SHIELD]
            | clonedGolem.Card[GameTag.LIFESTEAL] | clonedGolem.Card[GameTag.STEALTH] | clonedGolem.Card[GameTag.POISONOUS];
        Check(clonedKw != 0, "BAR_079 cloned crafted Golem has keyword");
        clonedMid.Player1.BaseMana = 10;
        clonedMid.Player1.UsedMana = 0;
        Play(clonedMid, clonedGolem);
        Check(clonedMid.Player1.BoardZone.Any(m => m.Card.Id == "BAR_079_m1"),
            "BAR_079 cloned crafted Golem can be played onto board");

        PickFirstChoice(g, g.Player1);
        // Step 3: pick battlecry herb (test snapshot mid-choice and resume to completion!)
        var loadedMid = Game.LoadSnapshot(g.SaveSnapshot());
        Check(loadedMid.Player1.Choice != null && loadedMid.Player1.Choice.Choices.Count == 3, "BAR_079 mid-choice survives snapshot");
        PickFirstChoice(loadedMid, loadedMid.Player1);
        var loadedGolem = loadedMid.Player1.HandZone.LastOrDefault(p => p.Card.Id == "BAR_079_m1");
        Check(loadedGolem != null && loadedGolem.Card[GameTag.MODULAR_ENTITY_PART_1] != 0 && loadedGolem.Card[GameTag.MODULAR_ENTITY_PART_2] != 0,
            "BAR_079 snapshot-loaded mid-choice finishes crafting Golem");
        loadedMid.Player1.BaseMana = 10;
        loadedMid.Player1.UsedMana = 0;
        int loadedBoardBefore = loadedMid.Player1.BoardZone.Count;
        bool loadedHasBc = loadedGolem.Card[GameTag.BATTLECRY] == 1;
        bool loadedHasSp = loadedGolem.Card[GameTag.SPELLPOWER] > 0;
        Check(loadedHasBc || loadedHasSp, "BAR_079 snapshot crafted Golem retains battlecry or spell damage");
        Play(loadedMid, loadedGolem);
        Check(loadedMid.Player1.BoardZone.Count > loadedBoardBefore,
            "BAR_079 snapshot crafted Golem can be played onto board");

        PickFirstChoice(g, g.Player1);

        var golem = g.Player1.HandZone.LastOrDefault(p => p.Card.Id == "BAR_079_m1");
        Check(golem != null && golem.Card.AssetId == 63666,
            $"BAR_079 crafted Lesser Golem in hand (hand=[{string.Join(",", g.Player1.HandZone.Select(x => x.Card.Id))}])");
        Check(golem.Card[GameTag.MODULAR_ENTITY_PART_1] != 0 && golem.Card[GameTag.MODULAR_ENTITY_PART_2] != 0,
            "BAR_079 crafted Golem preserves modular part tags");

        // Deck WITH a 4-cost card does not trigger
        var gBlocked = NewGame(deckCard: "CS2_182", deckSize: 10); // 4-cost Chillwind Yeti
        var kb = PutInHand(gBlocked.Player1, "BAR_079");
        Check(!PoweredUp.IsMet(kb), "BAR_079 not glowing with 4-cost card in deck");
        Play(gBlocked, kb);
        Check(gBlocked.Player1.Choice == null, "BAR_079 does not open choice with 4-cost card in deck");
    }

    private static void TestExcessDamageSpells()
    {
        var g = NewGame(p1: CardClass.HUNTER);
        var m = Summon(g.Player2, "CS2_189"); // 1/1
        int hp = g.Player2.Hero.Health;
        Play(g, PutInHand(g.Player1, "BAR_032"), m); // 6 dmg
        Check(g.Player2.Hero.Health == hp - 5, "BAR_032 deals 5 excess damage to enemy hero");

        var g2 = NewGame(p1: CardClass.WARLOCK);
        var m2 = Summon(g2.Player2, "CS2_189"); // 1/1
        int ownHp = g2.Player1.Hero.Health;
        Play(g2, PutInHand(g2.Player1, "WC_021"), m2); // 6 dmg
        Check(g2.Player1.Hero.Health == ownHp - 5, "WC_021 deals 5 excess damage to own hero");
    }

    private static void TestMankrikAndOlgra()
    {
        var g = NewGame();
        foreach (var card in g.Player1.DeckZone.ToArray())
            Generic.RemoveFromZone(g.Player1, card);
        Play(g, PutInHand(g.Player1, "BAR_721"));
        Check(g.Player1.DeckZone.Count == 1 && g.Player1.DeckZone.TopCard.Card.Id == "BAR_721t",
            "BAR_721 shuffles Olgra into deck");
        int hpBefore = g.Player2.Hero.Health;
        Generic.Draw(g.Player1);
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "BAR_721t2"), "BAR_721t summons Mankrik, Consumed by Hatred");
        Check(g.Player2.Hero.Health == hpBefore - 3, "BAR_721t2 immediately attacks enemy hero for 3");
    }

    private static void TestWatchPostsAndKargal()
    {
        var g = NewGame();
        Play(g, PutInHand(g.Player1, "BAR_074"));
        Play(g, PutInHand(g.Player1, "BAR_075"));
        Play(g, PutInHand(g.Player1, "BAR_076"));
        var drawn = Generic.Draw(g.Player2);
        Check(drawn.Cost == drawn.Card.Cost + 1, "BAR_074 increases drawn enemy card cost by 1");
        g.Process(EndTurnTask.Any(g.Player1));
        Play(g, PutInHand(g.Player2, "GAME_005")); // Coin (spell)
        Check(g.Player1.BoardZone.First(m => m.Card.Id == "BAR_075").AttackDamage == 5, "BAR_075 buffs friendly minions on enemy spell");
        Play(g, PutInHand(g.Player2, "CS2_120")); // 2/3 minion without target req
        Check(g.Player1.BoardZone.Any(m => m.Card.Id == "BAR_076t"), "BAR_076 summons 2/2 Grunt on enemy minion play");
        g.Process(EndTurnTask.Any(g.Player2));
        g.Player1.UsedMana = 0;
        Play(g, PutInHand(g.Player1, "BAR_077"));
        Check(g.Player1.BoardZone.Count(m => m.Card.Id == "BAR_077t") >= 2, "BAR_077 summons Lookouts for Watch Posts summoned");
    }

    private static void TestVoljinSwapAndSouthseaScoundrel()
    {
        var g = NewGame();
        var target = Summon(g.Player2, "CS2_182");
        PutInHand(g.Player2, "CS2_120");
        int p2HandBefore = g.Player2.HandZone.Count;
        Play(g, PutInHand(g.Player1, "BAR_080"), target);
        Check(g.Player2.BoardZone.Count == 1 && !g.Player2.BoardZone.Any(m => m.Id == target.Id),
            $"BAR_080 swaps hand minion onto board (p2Board=[{string.Join(",", g.Player2.BoardZone.Select(m => m.Id))}], target={target.Id})");
        Check(g.Player2.HandZone.Count == p2HandBefore && g.Player2.HandZone.Any(p => p.Id == target.Id),
            "BAR_080 returns board minion to hand");

        // Buffed/damaged board minion resets cleanly when bounced; handbuffs on replacement survive onto board.
        var gBuff = NewGame();
        var boardTarget = Summon(gBuff.Player2, "CS2_182"); // 4/5 Chillwind Yeti
        int baseAtk = boardTarget.Card.ATK;
        int baseHealth = boardTarget.Card.Health;
        Generic.AddEnchantmentBlock(gBuff, Cards.FromId("CS2_087e"), boardTarget, boardTarget); // +3/+0 Blessing of Might
        boardTarget.Damage = 2;
        Check(boardTarget.AttackDamage == baseAtk + 3 && boardTarget.Damage == 2,
            "BAR_080 setup: board minion is buffed and damaged");
        var handMinion = (Minion)PutInHand(gBuff.Player2, "CS2_120"); // 2/3 River Crocolisk
        foreach (var extra in gBuff.Player2.HandZone.Where(x => x.Id != handMinion.Id).ToArray())
            gBuff.Player2.HandZone.Remove(extra);
        int handBaseAtk = handMinion.Card.ATK;
        int handBaseHealth = handMinion.Card.Health;
        Generic.AddEnchantmentBlock(gBuff, Cards.FromId("CS2_087e"), handMinion, handMinion); // +3/+0 handbuff
        int handEntriesBefore = gBuff.HistoryFacts.Query.HandEntries().Count(f => f.EntityId == boardTarget.Id);
        Play(gBuff, PutInHand(gBuff.Player1, "BAR_080"), boardTarget);
        Check(gBuff.Player2.HandZone.Contains(boardTarget), "BAR_080 bounced buffed target to hand");
        Check(boardTarget.AttackDamage == baseAtk && boardTarget.BaseHealth == baseHealth && boardTarget.Damage == 0
            && (boardTarget.AppliedEnchantments?.Count ?? 0) == 0,
            $"BAR_080 resets bounced minion buffs/enchantments/damage (atk={boardTarget.AttackDamage}, hp={boardTarget.BaseHealth}, dmg={boardTarget.Damage}, ench={boardTarget.AppliedEnchantments?.Count ?? 0})");
        Check(gBuff.HistoryFacts.Query.HandEntries().Count(f => f.EntityId == boardTarget.Id) == handEntriesBefore + 1,
            "BAR_080 records Facts.HandEntry for bounced minion");
        Check(handMinion.Zone == gBuff.Player2.BoardZone
            && handMinion.AttackDamage == handBaseAtk + 3 && handMinion.BaseHealth == handBaseHealth,
            $"BAR_080 preserves handbuffs on replacement minion (atk={handMinion.AttackDamage}, hp={handMinion.BaseHealth})");

        // Full-hand swap: removing replacement first frees a slot so chosen returns to hand instead of being destroyed.
        var gFull = NewGame();
        var fullTarget = Summon(gFull.Player2, "CS2_182");
        Generic.AddEnchantmentBlock(gFull, Cards.FromId("CS2_087e"), fullTarget, fullTarget);
        fullTarget.Damage = 1;
        while (!gFull.Player2.HandZone.IsFull)
            PutInHand(gFull.Player2, "CS2_120");
        Check(gFull.Player2.HandZone.Count == 10, "BAR_080 full-hand setup: opponent has 10 cards");
        Play(gFull, PutInHand(gFull.Player1, "BAR_080"), fullTarget);
        Check(gFull.Player2.HandZone.Count == 10 && gFull.Player2.HandZone.Contains(fullTarget)
            && fullTarget.AttackDamage == fullTarget.Card.ATK && fullTarget.Damage == 0
            && gFull.Player2.BoardZone.Count == 1 && !gFull.Player2.BoardZone.Contains(fullTarget),
            "BAR_080 full-hand swap frees slot, bounces and resets chosen, and summons replacement");

        var g2 = NewGame();
        int p1Hand = g2.Player1.HandZone.Count, p2Hand = g2.Player2.HandZone.Count;
        Play(g2, PutInHand(g2.Player1, "BAR_081"));
        PickFirstChoice(g2, g2.Player1);
        Check(g2.Player1.HandZone.Count == p1Hand + 1 && g2.Player2.HandZone.Count == p2Hand + 1,
            "BAR_081 gives copy to you and opponent draws theirs");
    }

    private static void TestCelestialAlignmentAndDruid()
    {
        var g = NewGame(p1: CardClass.DRUID);
        var h = PutInHand(g.Player1, "CS2_182"); // 4-cost
        Play(g, PutInHand(g.Player1, "BAR_539"));
        Check(g.Player1.BaseMana == 0 && h.Cost == 1, "BAR_539 sets mana to 0 and hand cost to 1");
    }

    private static void TestHunterAndMage()
    {
        var g = NewGame(p1: CardClass.MAGE);
        Play(g, PutInHand(g.Player1, "BAR_546")); // Wildfire
        Check(g.Player1.Hero.HeroPowerDamage == 1, "BAR_546 boosts Hero Power damage by 1");
        var e = Summon(g.Player2, "CS2_182");
        int hp = g.Player2.Hero.Health;
        Play(g, PutInHand(g.Player1, "BAR_544")); // Reckless Apprentice
        Check(g.Player2.Hero.Health < hp && e.Health < 5, "BAR_544 fires Hero Power at all enemies");

        // An untargeted power still runs once for every enemy, not once total. At Imbue 1 the Mage power
        // summons one Wisp and deals one damage per activation, so three enemies leave three Wisps and 3 damage.
        var g3 = NewGame(p1: CardClass.MAGE);
        ImbueRules.Imbue(g3.Player1, g3.Player1.Hero);
        Summon(g3.Player2, "CS2_182");
        Summon(g3.Player2, "CS2_182");
        var apprentice = PutInHand(g3.Player1, "BAR_544");
        int historyStart = g3.PowerHistory.Full.Count;
        Play(g3, apprentice);
        Check(g3.Player1.BoardZone.Count(m => m.Card.Id == "EDR_851t") == 3
            && g3.Player2.Hero.Damage + g3.Player2.BoardZone.Sum(m => m.Damage) == 3,
            "BAR_544 fires an untargeted Imbued Hero Power once per enemy");
        var rows = g3.PowerHistory.Full.Skip(historyStart).ToArray();
        int outer = Array.FindIndex(rows, row => row is PowerHistoryBlockStart block
            && block.BlockType == BlockType.POWER && block.Source == apprentice.Id);
        int nested = Array.FindIndex(rows, outer + 1, row => row is PowerHistoryBlockStart block
            && block.BlockType == BlockType.POWER && block.Source == g3.Player1.Hero.HeroPower.Id);
        Check(nested > outer + 1 && rows.Skip(outer + 1).Take(nested - outer - 1)
            .OfType<PowerHistoryMetaData>().Any(meta => meta.Type == MetaDataType.EFFECT_TIMING),
            "BAR_544 keeps its outer Battlecry activation non-empty for the card animation");

        // Sing-Along Buddy repeats every delegated Hero Power trigger, including targeted Fireblast at each enemy
        // and an untargeted Imbued power.
        var g4 = NewGame(p1: CardClass.MAGE);
        Summon(g4.Player1, "TOY_528");
        var enemy4 = Summon(g4.Player2, "CS2_182");
        Play(g4, PutInHand(g4.Player1, "BAR_544"));
        Check(g4.Player2.Hero.Damage == 2 && enemy4.Damage == 2,
            "TOY_528 doubles BAR_544's targeted Hero Power at the hero and a minion");

        var g5 = NewGame(p1: CardClass.MAGE);
        Summon(g5.Player1, "TOY_528");
        ImbueRules.Imbue(g5.Player1, g5.Player1.Hero);
        Play(g5, PutInHand(g5.Player1, "BAR_544"));
        Check(g5.Player1.BoardZone.Count(m => m.Card.Id == "EDR_851t") == 2 && g5.Player2.Hero.Damage == 2,
            "TOY_528 doubles BAR_544's untargeted Imbued Hero Power");

        // Friendly-only targeted Hero Powers (Shaman Imbue EDR_448p) never fire at enemies, and untargetable enemies
        // (Stealth, Immune, Elusive) are skipped by targeted Fireblast.
        var g6 = NewGame(p1: CardClass.SHAMAN);
        ImbueRules.Imbue(g6.Player1, g6.Player1.Hero);
        var foe6 = Summon(g6.Player2, "CS2_182");
        int g6Start = g6.PowerHistory.Full.Count;
        Play(g6, PutInHand(g6.Player1, "BAR_544"));
        Check(foe6.Card.Id == "CS2_182" && !g6.PowerHistory.Full.Skip(g6Start).OfType<PowerHistoryBlockStart>()
            .Any(b => b.BlockType == BlockType.POWER && b.Source == g6.Player1.Hero.HeroPower.Id),
            "BAR_544 skips friendly-only Hero Powers against enemy minions");

        var g7 = NewGame(p1: CardClass.MAGE);
        var stealthed = Summon(g7.Player2, "CS2_182"); stealthed.HasStealth = true;
        var immune = Summon(g7.Player2, "CS2_182"); immune.IsImmune = true;
        var elusive = Summon(g7.Player2, "CS2_182"); elusive[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = 1;
        var legal = Summon(g7.Player2, "CS2_182");
        Play(g7, PutInHand(g7.Player1, "BAR_544"));
        Check(stealthed.Damage == 0 && immune.Damage == 0 && elusive.Damage == 0 && legal.Damage == 1 && g7.Player2.Hero.Damage == 1,
            "BAR_544 skips Stealth, Immune, and Elusive enemies for targeted Hero Powers");

        // Sing-Along Buddy resolves deaths between repeats so a 1-Health minion killed on hit #1 is not shot again.
        var g8 = NewGame(p1: CardClass.MAGE);
        Summon(g8.Player1, "TOY_528");
        var wisp8 = Summon(g8.Player2, "CS2_231"); // 1/1
        Play(g8, PutInHand(g8.Player1, "BAR_544"));
        Check(wisp8.Zone.Type == Zone.GRAVEYARD && g8.Player2.Hero.Damage == 2
            && g8.Player1.NumHeroPowerDamageThisGame == 3,
            "TOY_528 + BAR_544 does not double-hit a 1-Health minion killed by the first Fireblast");

        // SuspendableTask Hero Power (Exarch Naielle's GDB_846hp Tracking) resolves automatically across multiple
        // enemies and Sing-Along Buddy repeats without crashing ResolutionScheduler.
        var g9 = NewGame(p1: CardClass.HUNTER);
        new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("GDB_846hp")).Process(g9, g9.Player1, g9.Player1.Hero, null);
        Summon(g9.Player1, "TOY_528");
        Summon(g9.Player2, "CS2_182");
        int handBefore9 = g9.Player1.HandZone.Count;
        Play(g9, PutInHand(g9.Player1, "BAR_544"));
        Check(!g9.Resolution.HasSuspendedEffect && g9.Player1.HandZone.Count == handBefore9 + 4,
            "BAR_544 + TOY_528 resolves SuspendableTask Hero Power (GDB_846hp) cleanly across 2 enemies");

        g.Player1.UsedMana = 0;
        g.Player1.NumHeroPowerDamageThisGame = 10;
        int hp2 = g.Player2.Hero.Health;
        Play(g, PutInHand(g.Player1, "BAR_547")); // Mordresh
        Check(g.Player2.Hero.Health == hp2 - 10, "BAR_547 deals 10 to all enemies when ready");

        var g2 = NewGame(p1: CardClass.MAGE);
        var f1 = Summon(g2.Player2, "CS2_182");
        var f2 = Summon(g2.Player2, "CS2_182");
        f2.IsFrozen = true;
        Play(g2, PutInHand(g2.Player1, "BAR_748"));
        Check(f1.IsFrozen && f2.Health == 1, "BAR_748 freezes unfrozen and deals 4 to already Frozen");
        Play(g2, PutInHand(g2.Player1, "WC_041"));
        Check(g2.Player2.BoardZone.Count == 0, "WC_041 destroys all Frozen minions");
    }

    private static void TestPaladinSmytheAndSecrets()
    {
        var g = NewGame(p1: CardClass.PALADIN);
        var sec = (Spell)Entity.FromCard(g.Player1, Cards.FromId("BAR_550"));
        g.Player1.SecretZone.Add(sec);
        Play(g, PutInHand(g.Player1, "BAR_879"));
        Check(g.Player1.SecretZone.Count == 0, "BAR_879 consumes secret");
        var soldier = g.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "BAR_879t");
        Check(soldier != null, "BAR_879 summons 3/3 Northwatch Soldier");
        soldier.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player1.SecretZone.Any(s => s.Card.Id == "BAR_550"), "BAR_879 soldier restores Secret on death");
    }

    private static void TestPriestHealingAndSerena()
    {
        var g = NewGame(p1: CardClass.PRIEST);
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 6);
        Play(g, PutInHand(g.Player1, "BAR_309")); // Desperate Prayer heals 5
        var e = Summon(g.Player2, "CS2_182"); // 4/5
        Play(g, PutInHand(g.Player1, "BAR_735")); // Xyrella deals 5 to all enemy minions
        Check(g.Player2.BoardZone.Count == 0, "BAR_735 deals restored amount to all enemy minions");

        var g2 = NewGame(p1: CardClass.PRIEST);
        var big = Summon(g2.Player2, "CS2_182"); // 4/5
        Play(g2, PutInHand(g2.Player1, "BAR_315"), big);
        var serena = g2.Player1.BoardZone.First(m => m.Card.Id == "BAR_315");
        Check(serena.AttackDamage > big.AttackDamage && serena.Health > big.Health, "BAR_315 steals stats until higher");
    }

    private static void TestRogueYoinkAmbusherAndPoisons()
    {
        var g = NewGame(p1: CardClass.ROGUE);
        var origHp = g.Player1.Hero.HeroPower.Card.Id;
        Play(g, PutInHand(g.Player1, "BAR_323"));
        PickFirstChoice(g, g.Player1);
        Check(g.Player1.Hero.HeroPower.Card.Id != origHp,
            $"BAR_323 swaps to discovered Hero Power (orig={origHp}, now={g.Player1.Hero.HeroPower.Card.Id})");
        Check(g.Player1.Hero.HeroPower.Cost == 0, "BAR_323 sets discovered Hero Power cost to 0");

        var g2 = NewGame(p1: CardClass.ROGUE);
        Play(g2, PutInHand(g2.Player1, "BAR_322"));
        var weapon = g2.Player1.Hero.Weapon;
        Play(g2, PutInHand(g2.Player1, "BAR_321")); // Paralytic Poison
        Check(weapon.Durability == 3 && weapon.AttackDamage == 3,
            $"BAR_322 gains +1 Durability and BAR_321 gives +1 Atk (dur={weapon.Durability}, atk={weapon.AttackDamage})");

        // Oil Rig Ambusher (drawn this turn deals 4)
        var g3 = NewGame(p1: CardClass.ROGUE, deckCard: "BAR_316", deckSize: 5);
        var drawn = Generic.Draw(g3.Player1);
        int hp = g3.Player2.Hero.Health;
        Play(g3, drawn, g3.Player2.Hero);
        Check(g3.Player2.Hero.Health == hp - 4, "BAR_316 deals 4 when entered hand this turn");
    }

    private static void TestShamanCards()
    {
        var g = NewGame(p1: CardClass.SHAMAN);
        var chieftain = PutInHand(g.Player1, "BAR_040");
        Check(PoweredAim.Dropped(chieftain), "BAR_040 drops target without another Murloc");
        Summon(g.Player1, "BAR_751"); // Murloc
        Check(!PoweredAim.Dropped(chieftain), "BAR_040 aims with another Murloc");
        int hp = g.Player2.Hero.Health;
        Play(g, chieftain, g.Player2.Hero);
        Check(g.Player2.Hero.Health == hp - 2, "BAR_040 deals 2 damage with another Murloc");

        // BAR_848 Lilypad Lurker: transform an enemy minion into a Frog on the enemy's board.
        {
            var g848 = NewGame(p1: CardClass.SHAMAN);
            Play(g848, PutInHand(g848.Player1, "CS2_042"), g848.Player2.Hero); // Fire Elemental
            Check(g848.Player1.NumElementalsPlayedThisTurn > 0, "BAR_848 precondition: elemental played this turn");
            var playedElemental = g848.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_042");
            Check(playedElemental != null, "BAR_848 precondition: Fire Elemental on board");
            playedElemental.Destroy();
            g848.DeathProcessingAndAuraUpdate();
            Check(g848.Player1.BoardZone.Count == 0, "BAR_848 precondition: board cleared so only Lurker remains");

            g848.Process(EndTurnTask.Any(g848.Player1));
            g848.Process(EndTurnTask.Any(g848.Player2));
            g848.DeathProcessingAndAuraUpdate();
            Check(g848.Player1.NumElementalsPlayedLastTurn > 0, "BAR_848 precondition: elemental played last turn");
            g848.Player1.BaseMana = 10;
            g848.Player1.UsedMana = 0;

            var victim = Summon(g848.Player2, "CS2_182"); // 4/5
            var attacker = Summon(g848.Player2, "CS2_120"); // 2/3
            int victimId = victim.Id;
            Play(g848, PutInHand(g848.Player1, "BAR_848"), victim);

            Check(g848.Player1.BoardZone.Count == 1 && g848.Player1.BoardZone.Single().Card.Id == "BAR_848",
                $"BAR_848 stays only on caster board (caster=[{string.Join(",", g848.Player1.BoardZone.Select(m => m.Card.Id))}])");
            Check(!g848.Player1.BoardZone.Any(m => m.Card.Id == "hexfrog"), "BAR_848 does not spawn hexfrog on caster board");
            var frog = g848.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "hexfrog");
            Check(frog != null, "BAR_848 spawns hexfrog on opponent board");
            Check(frog.AttackDamage == 0 && frog.Health == 1 && frog.HasTaunt, "BAR_848 frog is 0/1 Taunt");
            Check(!g848.Player2.BoardZone.Any(m => m.Id == victimId), "BAR_848 removes original enemy minion from opponent board");
            Check(g848.Player2.BoardZone.All(m => m.Zone.Type == Zone.PLAY),
                $"BAR_848 leaves no SETASIDE ghost on opponent board (zones=[{string.Join(",", g848.Player2.BoardZone.Select(m => m.Card.Id + ":" + m.Zone.Type))}])");
            Check(g848.Player2.BoardZone.Any(m => m.Id == attacker.Id), "BAR_848 leaves other enemy minion on opponent board");

            g848.Process(EndTurnTask.Any(g848.Player1));
            g848.DeathProcessingAndAuraUpdate();
            Check(g848.CurrentPlayer == g848.Player2, "BAR_848 test: opponent's turn after ending");
            var options = g848.Player2.Options().ToArray();
            var invalidAttacks = options.Where(t =>
            {
                if (t.PlayerTaskType != PlayerTaskType.MINION_ATTACK && t.PlayerTaskType != PlayerTaskType.HERO_ATTACK)
                    return false;
                if (!(t.Source is ICharacter sourceChar) || !sourceChar.CanAttack)
                    return true;
                // Heroes have no Zone (null by design); only minion targets must be in PLAY.
                if (t.Target is Minion targetMinion && (targetMinion.Zone == null || targetMinion.Zone.Type != Zone.PLAY))
                    return true;
                return t.Source is Minion sourceMinion && (sourceMinion.Zone == null || sourceMinion.Zone.Type != Zone.PLAY);
            }).ToArray();
            Check(invalidAttacks.Length == 0,
                $"BAR_848 opponent Options() has no invalid attacks ({string.Join(";", invalidAttacks.Select(t => t.ToString()))})");
            Check(!options.Any(t => t.Source?.Id == victimId || t.Target?.Id == victimId),
                "BAR_848 opponent Options() does not reference transformed minion");
            Check(!options.Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == frog.Id),
                "BAR_848 opponent Options() offers no attack from 0-attack frog");

            var legalAttack = options.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
                    && t.Source?.Id == attacker.Id && t.Target?.Id == g848.Player1.Hero.Id)
                ?? options.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id);
            Check(legalAttack != null, "BAR_848 opponent Options() offers attack from other enemy minion");
            Check(g848.Process(legalAttack), "BAR_848 opponent's legal attack executes cleanly");
            g848.DeathProcessingAndAuraUpdate();
        }
    }

    private static void TestWarlockCards()
    {
        var g = NewGame(p1: CardClass.WARLOCK, deckSize: 10);
        int p1Deck = g.Player1.DeckZone.Count, p2Deck = g.Player2.DeckZone.Count;
        Play(g, PutInHand(g.Player1, "BAR_913")); // Altar of Fire
        Check(g.Player1.DeckZone.Count == p1Deck - 3 && g.Player2.DeckZone.Count == p2Deck - 3, "BAR_913 destroys top 3 of each deck");

        var g2 = NewGame(p1: CardClass.WARLOCK, deckSize: 0);
        Play(g2, PutInHand(g2.Player1, "BAR_919")); // Neeru Fireblade
        Check(g2.Player1.BoardZone.Any(m => m.Card.Id == "BAR_919t"), "BAR_919 opens portal on empty deck");
        g2.Process(EndTurnTask.Any(g2.Player1));
        Check(g2.Player1.BoardZone.Count == 7, "BAR_919t fills board with 3/2 Imps at end of turn");

        var g3 = NewGame(p1: CardClass.WARLOCK);
        Summon(g3.Player1, "WC_023"); // Stealer of Souls
        g3.Process(EndTurnTask.Any(g3.Player1));
        g3.Process(EndTurnTask.Any(g3.Player2));
        g3.DeathProcessingAndAuraUpdate();
        var drawn = g3.Player1.HandZone.Last();
        Check(drawn.AppliedEnchantments?.Any(e => e.Card.Id == "WC_023e") == true,
            "WC_023 marks first drawn card to cost Health");
    }

    private static void TestWarriorCards()
    {
        var g = NewGame(p1: CardClass.WARRIOR);
        Summon(g.Player2, "CS2_189"); // 1/1
        Summon(g.Player2, "CS2_189"); // 1/1
        Play(g, PutInHand(g.Player1, "BAR_845")); // Rancor
        Check(g.Player1.Hero.Armor == 4, "BAR_845 grants 2 Armor per killed minion");

        var g2 = NewGame(p1: CardClass.WARRIOR);
        var dead = Summon(g2.Player1, "BAR_024"); // Frenzy minion
        dead.Destroy();
        g2.DeathProcessingAndAuraUpdate();
        Play(g2, PutInHand(g2.Player1, "BAR_334")); // Overlord Saurfang
        Check(g2.Player1.BoardZone.Any(m => m.Card.Id == "BAR_024"), "BAR_334 resurrects friendly Frenzy minion");
    }

    private static void TestArchdruidNaralex()
    {
        var g = NewGame(p1: CardClass.DRUID);
        Play(g, PutInHand(g.Player1, "WC_035"));
        var naralex = g.Player1.BoardZone.First(m => m.Card.Id == "WC_035");
        Check(naralex.IsDormant, "WC_035 starts Dormant");
        int hand = g.Player1.HandZone.Count;
        g.Process(EndTurnTask.Any(g.Player1));
        Check(g.Player1.HandZone.Count >= hand + 1, "WC_035 adds Dream card at end of turn while Dormant");
    }

    // A one-turn effect can sit on the player, who is not in the game's card list. Ending the turn must still undo it.
    private static void TestPlayerOneTurnEffects()
    {
        foreach (bool castSpell in new[] { false, true })
        foreach (bool clone in new[] { false, true })
        {
            var g = NewGame();
            Play(g, PutInHand(g.Player1, "BAR_064"));
            Check(g.Player1[GameTag.SPELLPOWER] == 2, "BAR_064 gives the next spell Spell Damage +2");
            if (castSpell)
            {
                Play(g, PutInHand(g.Player1, "CS2_029"), g.Player2.Hero);
                Check(g.Player2.Hero.Damage == 8 && g.Player1[GameTag.SPELLPOWER] == 0, "BAR_064 boosts one spell, then is used up");
            }
            if (clone) g = g.Clone();
            Check(g.Process(EndTurnTask.Any(g.Player1)) && g.CurrentPlayer == g.Player2, "the turn ends after BAR_064");
            Check(g.Player1[GameTag.SPELLPOWER] == 0, "BAR_064 lasts one turn");
        }

        var toys = NewGame(p1: CardClass.DRUID);
        var dollhouse = PutInHand(toys.Player1, "TOY_850");
        Play(toys, dollhouse);
        Check(LocationRules.Activate(toys.Player1, dollhouse) && toys.Player1[GameTag.SPELLPOWER] == 1, "TOY_850 gives Spell Damage +1");
        Check(toys.Process(EndTurnTask.Any(toys.Player1)) && toys.CurrentPlayer == toys.Player2, "the turn ends after TOY_850");
        Check(toys.Player1[GameTag.SPELLPOWER] == 0, "TOY_850 lasts one turn");
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        var g = NewGame(p1: CardClass.WARRIOR);
        Play(g, PutInHand(g.Player1, "BAR_020"));
        Play(g, PutInHand(g.Player1, "BAR_074"));
        g.Player1.UsedMana = 0;
        Play(g, PutInHand(g.Player1, "BAR_048"));
        var s = g.Player1.BoardZone.First(m => m.Card.Id == "BAR_020");
        var clone = g.CloneExact();
        Check(FrenzyRules.HasUnspent((Minion)clone.IdEntityDic[s.Id]), "Clone preserves BAR_020 Frenzy");
        var loaded = Game.LoadSnapshot(g.SaveSnapshot());
        Check(FrenzyRules.HasUnspent((Minion)loaded.IdEntityDic[s.Id]), "Snapshot preserves BAR_020 Frenzy");
    }

    private static void TestAstraReviewFixes()
    {
        // #1 BAR_545 Arcane Luminary: discounts generated cards in hand floored at 1, ignores deck-origin cards
        {
            var g = NewGame(p1: CardClass.MAGE, deckCard: "CS2_182", deckSize: 10);
            var origDeckCard = g.Player1.HandZone.First(p => p.Card.Id == "CS2_182");
            int origCost = origDeckCard.Cost;
            var gen4 = PutInHand(g.Player1, "CS2_182"); // 4-cost generated (not in initial deck)
            var gen2 = PutInHand(g.Player1, "CS2_120"); // 2-cost generated
            var gen0 = PutInHand(g.Player1, "GAME_005"); // 0-cost generated
            Play(g, PutInHand(g.Player1, "BAR_545"));
            g.AuraUpdate();
            Check(origDeckCard.Cost == origCost, $"BAR_545 does not discount deck-origin card (got {origDeckCard.Cost}, exp {origCost})");
            Check(gen4.Cost == 2, $"BAR_545 discounts generated 4-cost to 2 (got {gen4.Cost})");
            Check(gen2.Cost == 1, $"BAR_545 floors generated 2-cost at 1 (got {gen2.Cost})");
            Check(gen0.Cost == 0, $"BAR_545 leaves generated 0-cost at 0 (got {gen0.Cost})");
            var lum = g.Player1.BoardZone.First(m => m.Card.Id == "BAR_545");
            lum.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(gen4.Cost == 4 && gen2.Cost == 2, $"BAR_545 restores costs when removed (gen4={gen4.Cost}, gen2={gen2.Cost})");
        }

        // #2 BAR_321e Paralytic Poison: hero is Immune while attacking, clears when weapon leaves play
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Play(g, PutInHand(g.Player1, "CS2_106")); // 3/2 weapon
            Play(g, PutInHand(g.Player1, "BAR_321")); // Paralytic Poison
            var enemy = Summon(g.Player2, "CS2_182"); // 4/5
            int hpBefore = g.Player1.Hero.Health;
            g.Process(HeroAttackTask.Any(g.Player1, enemy));
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Health == hpBefore, $"BAR_321 protects hero while attacking (before={hpBefore}, after={g.Player1.Hero.Health})");
            Check(g.Player1.Hero[GameTag.IMMUNE_WHILE_ATTACKING] > 0, "BAR_321 sets hero IMMUNE_WHILE_ATTACKING aura");
            Play(g, PutInHand(g.Player1, "CS2_106")); // replace weapon
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero[GameTag.IMMUNE_WHILE_ATTACKING] == 0, "BAR_321 clears hero immunity when weapon replaced");
        }

        // #3 WC_020 Perpetual Flame: native recast triggers Overload(1) per cast
        {
            var g = NewGame(p1: CardClass.SHAMAN);
            Summon(g.Player2, "CS2_189"); // 1/1 (dies to 3)
            Summon(g.Player2, "CS2_189"); // 1/1 (dies to 3)
            int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == g.Player1.Id && f.Outcome == HistoryCastOutcome.Completed);
            Play(g, PutInHand(g.Player1, "WC_020"));
            int castsAfter = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == g.Player1.Id && f.Outcome == HistoryCastOutcome.Completed);
            int overload = g.Player1.OverloadOwed;
            Check(g.Player2.BoardZone.Count == 0, $"WC_020 clears both 1/1s via recast (left={g.Player2.BoardZone.Count})");
            Check(overload == 2, $"WC_020 accumulates Overload(1) per recast (got {overload})");
            Check(castsAfter - castsBefore == 2, $"WC_020 emits 2 real spell casts (got {castsAfter - castsBefore})");
        }

        // #4 BAR_843 Warsong Envoy: counts ALL damaged characters in simultaneous AoE wave
        {
            var g = NewGame(p1: CardClass.WARRIOR);
            var envoy = Summon(g.Player1, "BAR_843"); // 1/3
            var ally = Summon(g.Player1, "CS2_182");  // 4/5
            var enemy = Summon(g.Player2, "CS2_182"); // 4/5
            new SabberStoneCore.Tasks.SimpleTasks.DamageTask(1, SabberStoneCore.Tasks.SimpleTasks.EntityType.ALLMINIONS)
                .Process(g, g.Player2, g.Player2.Hero, null);
            g.DeathProcessingAndAuraUpdate();
            Check(envoy.AttackDamage == 4, $"BAR_843 counts all 3 damaged minions in AoE wave (got {envoy.AttackDamage})");
            Check(ally.Damage == 1 && enemy.Damage == 1, "AoE damaged both other minions");
        }

        // #5 BAR_541 Runed Orb shares CoreCostPools.Spell() / CORE_BAR_541 pool
        {
            var g = NewGame(p1: CardClass.MAGE);
            var e = Summon(g.Player2, "CS2_182");
            Play(g, PutInHand(g.Player1, "BAR_541"), e);
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "BAR_541 offers 3 spells from OfflineCardPools");
            PickFirstChoice(g, g.Player1);
            Check(g.Player1.HandZone.Any(p => p.Card.Type == CardType.SPELL), "BAR_541 adds discovered spell to hand");
        }

        // #6 BAR_308 Power Word: Fortitude counts itself while in hand
        {
            var g = NewGame(p1: CardClass.PRIEST, deckCard: "CS2_182", deckSize: 10);
            foreach (var h in g.Player1.HandZone.ToArray()) Generic.RemoveFromZone(g.Player1, h);
            var pwf = PutInHand(g.Player1, "BAR_308");
            g.AuraUpdate();
            Check(pwf.Cost == 7, $"BAR_308 counts itself (no other spells -> cost 7, got {pwf.Cost})");
            PutInHand(g.Player1, "BAR_309"); // 1 extra spell
            g.AuraUpdate();
            Check(pwf.Cost == 6, $"BAR_308 counts itself + 1 other spell -> cost 6 (got {pwf.Cost})");
        }

        // #7 WC_015 Water Moccasin ignores Dormant minions via CountInteractable()
        {
            var g = NewGame(p1: CardClass.ROGUE);
            var moccasin = Summon(g.Player1, "WC_015");
            Play(g, PutInHand(g.Player1, "WC_035")); // Archdruid Naralex (starts Dormant)
            g.AuraUpdate();
            Check(moccasin.Poisonous, "WC_015 keeps Poisonous beside Dormant minion");
            Summon(g.Player1, "CS2_182"); // awake minion
            g.AuraUpdate();
            Check(!moccasin.Poisonous, "WC_015 loses Poisonous beside awake minion");
        }

        // #8 BAR_032 & WC_021 do not forward excess damage through Immune targets
        // Target FRIENDLY Immune minions (enemy Immune minions are rejected by targeting rules)
        // and assert PlayCardTask.Any returns true so both spells genuinely execute.
        {
            var g = NewGame(p1: CardClass.HUNTER);
            var m = Summon(g.Player1, "CS2_189"); // 1/1 friendly
            m[GameTag.IMMUNE] = 1;
            int oppHp = g.Player2.Hero.Health;
            Check(g.Process(PlayCardTask.Any(g.Player1, PutInHand(g.Player1, "BAR_032"), m, 0)),
                "BAR_032 executed on friendly Immune minion");
            g.DeathProcessingAndAuraUpdate();
            Check(m.Health == 1 && g.Player2.Hero.Health == oppHp, "BAR_032 forwards 0 excess through Immune target");

            var g2 = NewGame(p1: CardClass.WARLOCK);
            var m2 = Summon(g2.Player1, "CS2_189"); // 1/1 friendly
            m2[GameTag.IMMUNE] = 1;
            int ownHp = g2.Player1.Hero.Health;
            Check(g2.Process(PlayCardTask.Any(g2.Player1, PutInHand(g2.Player1, "WC_021"), m2, 0)),
                "WC_021 executed on friendly Immune minion");
            g2.DeathProcessingAndAuraUpdate();
            Check(m2.Health == 1 && g2.Player1.Hero.Health == ownHp, "WC_021 forwards 0 excess through Immune target");
        }
    }

    private static void TestAstraPass2Fixes()
    {
        // Pass 2 #1: EVERY Kazakus crafted Golem herb variant survives SaveSnapshot + LoadSnapshot + CloneExact after crafting
        {
            var cases = new (int Tier, string Body, string Keyword, string Herb)[]
            {
                (0, "BAR_079_m1", "BAR_079t4", "BAR_079t10"),  // Wildvine T0
                (1, "BAR_079_m2", "BAR_079t5", "BAR_079t10b"), // Wildvine T1
                (2, "BAR_079_m3", "BAR_079t6", "bar_079t10c"), // Wildvine T2 (lowercase)
                (0, "BAR_079_m1", "BAR_079t7", "BAR_079t11"),  // Gromsblood
                (0, "BAR_079_m1", "BAR_079t8", "BAR_079t12"),  // Icecap T0
                (1, "BAR_079_m2", "BAR_079t9", "BAR_079t12b"), // Icecap T1
                (2, "BAR_079_m3", "BAR_079t4", "BAR_079t12c"), // Icecap T2
                (0, "BAR_079_m1", "BAR_079t5", "BAR_079t13"),  // Firebloom T0
                (1, "BAR_079_m2", "BAR_079t6", "BAR_079t13b"), // Firebloom T1
                (2, "BAR_079_m3", "BAR_079t7", "BAR_079t13c"), // Firebloom T2
                (0, "BAR_079_m1", "BAR_079t8", "BAR_079t14"),  // Mageroyal
                (0, "BAR_079_m1", "BAR_079t9", "BAR_079t15"),  // Kingsblood
            };
            foreach (var (tier, bodyId, kwId, herbId) in cases)
            {
                var g = NewGame(deckCard: "CS2_120", deckSize: 10);
                var crafted = SabberStoneCore.CardSets.Client.Sets.Wild.Barrens.BarrensKazakus.ComposeGolem(
                    Cards.FromId(bodyId), Cards.FromId(kwId), Cards.FromId(herbId), tier);
                Check(crafted != null, $"Kazakus ComposeGolem({bodyId},{kwId},{herbId}) succeeded");
                var entity = Entity.FromCard(g.Player1, crafted);
                g.Player1.HandZone.Add(entity);
                g.DeathProcessingAndAuraUpdate();

                var cloned = g.CloneExact();
                Check(cloned.IdEntityDic[entity.Id].Card.Id == bodyId, $"Kazakus clone kept {herbId}");

                byte[] snap = g.SaveSnapshot();
                var loaded = Game.LoadSnapshot(snap);
                var restored = loaded.IdEntityDic[entity.Id];
                Check(restored.Card.Id == bodyId, $"Kazakus snapshot kept {herbId}");
                loaded.Player1.BaseMana = 10;
                loaded.Player1.UsedMana = 0;
                Check(loaded.Process(PlayCardTask.Any(loaded.Player1, restored, null, 0)),
                    $"Kazakus snapshot-restored {herbId} Golem plays cleanly");
            }
        }

        // Pass 2 #2: Actual AoE cards (Rancor, Soul Rend, Saurfang, Whirling Combatant) defer Warsong Envoy Frenzy until wave completes
        {
            // Rancor (2 dmg to all minions): Envoy 1/3 survives with 1 HP; ally 4/5 and enemy 4/5 also hit in same wave
            var gR = NewGame(p1: CardClass.WARRIOR);
            var envR = Summon(gR.Player1, "BAR_843"); // 1/3 FIRST in board order!
            Summon(gR.Player1, "CS2_182");            // 4/5
            Summon(gR.Player2, "CS2_182");            // 4/5
            Check(gR.Process(PlayCardTask.Any(gR.Player1, PutInHand(gR.Player1, "BAR_845"), null, 0)), "Rancor played");
            gR.DeathProcessingAndAuraUpdate();
            Check(envR.AttackDamage == 4, $"Rancor wave: BAR_843 counts all 3 damaged minions (got {envR.AttackDamage})");

            // Soul Rend (5 dmg to all minions): buff Envoy to survive 5 dmg (+4 HP) and allies/enemies survive 5 dmg
            var gS = NewGame(p1: CardClass.WARLOCK);
            var envS = Summon(gS.Player1, "BAR_843");
            envS.BaseHealth += 4; // 1/7
            var allyS = Summon(gS.Player1, "CS2_182");
            allyS.BaseHealth += 2; // 4/7
            var enemyS = Summon(gS.Player2, "CS2_182");
            enemyS.BaseHealth += 2; // 4/7
            Check(gS.Process(PlayCardTask.Any(gS.Player1, PutInHand(gS.Player1, "BAR_911"), null, 0)), "Soul Rend played");
            gS.DeathProcessingAndAuraUpdate();
            Check(envS.AttackDamage == 4, $"Soul Rend wave: BAR_843 counts all 3 damaged minions (got {envS.AttackDamage})");

            // Overlord Saurfang (1 dmg to all other minions)
            var gO = NewGame(p1: CardClass.WARRIOR);
            var envO = Summon(gO.Player1, "BAR_843");
            Summon(gO.Player1, "CS2_182");
            Summon(gO.Player2, "CS2_182");
            Check(gO.Process(PlayCardTask.Any(gO.Player1, PutInHand(gO.Player1, "BAR_334"), null, 0)), "Saurfang played");
            gO.DeathProcessingAndAuraUpdate();
            Check(envO.AttackDamage == 4, $"Saurfang wave: BAR_843 counts all 3 damaged minions (got {envO.AttackDamage})");

            // Whirling Combatant Frenzy (1 dmg to all other minions)
            var gW = NewGame(p1: CardClass.WARRIOR);
            var envW = Summon(gW.Player1, "BAR_843");
            var wc = Summon(gW.Player1, "BAR_840");
            Summon(gW.Player2, "CS2_182");
            wc.TakeDamage(gW.Player2.Hero, 1);
            gW.DeathProcessingAndAuraUpdate();
            Check(envW.AttackDamage == 4, $"Whirling Combatant Frenzy wave: BAR_843 counts all 3 damaged minions (got {envW.AttackDamage})");
        }

        // Pass 2 #3: Arcane Luminary floors against effective cost (after prior discounts), never pushing 3->2->0
        {
            var g = NewGame(p1: CardClass.MAGE, deckCard: "CS2_182", deckSize: 10);
            var card3 = (Playable)PutInHand(g.Player1, "CS2_125"); // 3-cost generated
            CostRules.AddModifier(card3, SabberStoneCore.Enchants.EffectOperator.SUB, 1);
            Check(card3.Cost == 2, $"Prior discount brought 3-cost to effective 2 (got {card3.Cost})");
            Play(g, PutInHand(g.Player1, "BAR_545")); // Arcane Luminary
            g.AuraUpdate();
            Check(card3.Cost == 1, $"BAR_545 floors discounted 3-cost (effective 2) at 1, not 0 (got {card3.Cost})");
            var lum = g.Player1.BoardZone.First(m => m.Card.Id == "BAR_545");
            lum.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(card3.Cost == 2, $"Removing BAR_545 restores prior effective cost 2 (got {card3.Cost})");
        }

        // Pass 3 #1: Arcane Luminary + Scabbs temporary discount expiry (4 -> 2 (Scabbs) -> 1 (Luminary) -> 2 (Scabbs expires))
        {
            var g = NewGame(p1: CardClass.ROGUE, deckCard: "CS2_120", deckSize: 10);
            var gen4 = PutInHand(g.Player1, "CS2_182"); // 4-cost generated
            Play(g, PutInHand(g.Player1, "GAME_005")); // activate Combo
            Play(g, PutInHand(g.Player1, "BAR_552")); // Scabbs Cutterbutter: next 2 cards this turn cost (2) less
            g.AuraUpdate();
            Check(gen4.Cost == 2, $"Scabbs discounts generated 4-cost to 2 (got {gen4.Cost})");
            Play(g, PutInHand(g.Player1, "BAR_545")); // Arcane Luminary (also consumes 1 of Scabbs' 2 charges)
            g.AuraUpdate();
            Check(gen4.Cost == 1, $"Luminary + Scabbs floors generated 4-cost at 1 (got {gen4.Cost})");
            g.Process(EndTurnTask.Any(g.Player1)); // Scabbs temporary aura expires!
            g.DeathProcessingAndAuraUpdate();
            Check(gen4.Cost == 2, $"After Scabbs expires, Luminary leaves generated 4-cost at 2 (got {gen4.Cost})");
        }

        // Pass 3 #2: Rancor and Soul Rend capture kill counts BEFORE deferred Whirling Combatant Frenzy kills survivors
        {
            // Rancor (2 dmg): Whirling Combatant (3/6 -> 3/4, Frenzy deals 1 to all other) + 1/3 minion (3 -> 1, then dies to Frenzy!)
            var gR = NewGame(p1: CardClass.WARRIOR);
            Summon(gR.Player1, "BAR_840"); // 3/6 Frenzy survives 2-dmg Rancor at 4 HP
            var survivorR = Summon(gR.Player2, "BAR_020");
            survivorR.BaseHealth = 3; // 5/3 survives 2-dmg Rancor at 1 HP, killed by Combatant's Frenzy 1 dmg!
            Check(gR.Process(PlayCardTask.Any(gR.Player1, PutInHand(gR.Player1, "BAR_845"), null, 0)), "Rancor played");
            gR.DeathProcessingAndAuraUpdate();
            Check(survivorR.IsDead || survivorR.Zone != gR.Player2.BoardZone, "Combatant Frenzy finished off 1-HP survivor after Rancor");
            Check(gR.Player1.Hero.Armor == 0, $"Rancor grants 0 Armor for deferred Frenzy kill (got {gR.Player1.Hero.Armor})");

            // Soul Rend (5 dmg): Whirling Combatant (3/6 -> 3/1, Frenzy deals 1 to all other) + 5/6 minion (6 -> 1, then dies to Frenzy!)
            var gS = NewGame(p1: CardClass.WARLOCK, deckSize: 10);
            int deckBefore = gS.Player1.DeckZone.Count;
            Summon(gS.Player1, "BAR_840"); // 3/6 survives 5-dmg Soul Rend at 1 HP
            var survivorS = Summon(gS.Player2, "BAR_020"); // 5/6 survives 5-dmg Soul Rend at 1 HP, killed by Combatant's Frenzy 1 dmg!
            Check(gS.Process(PlayCardTask.Any(gS.Player1, PutInHand(gS.Player1, "BAR_911"), null, 0)), "Soul Rend played");
            gS.DeathProcessingAndAuraUpdate();
            Check(survivorS.IsDead || survivorS.Zone != gS.Player2.BoardZone, "Combatant Frenzy finished off 1-HP survivor after Soul Rend");
            Check(gS.Player1.DeckZone.Count == deckBefore, $"Soul Rend burns 0 cards for deferred Frenzy kill (before={deckBefore}, after={gS.Player1.DeckZone.Count})");
        }
    }
}
