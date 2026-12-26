using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class WildLaunchFixesProof
{
    private static void Check(bool ok, string msg) { if (!ok) throw new Exception("WildLaunchFixesProof: " + msg); }

    private static Minion Summon(Controller c, string id) => Core2026Proof.Summon(c, id);

    private static bool HasAttachment(IPlayable playable, string cardId) =>
        playable.AppliedEnchantments?.Any(effect => effect.Card.Id == cardId) == true;

    private static IPlayable AddHand(Controller c, string id) => Generic.DrawCard(c, Cards.FromId(id));

    internal static void Run()
    {
        RefreshedFactsAndElusive();
        FlamecannonVsDormant();
        BoomBotHarmfulTarget();
        SparePartsAllSeven();
        Wave6KftKnC();
        Console.WriteLine("PASS WildLaunchFixes: facts (FP1_012/BRM_028/GVG_091 tag 1211), Flamecannon vs Dormant, Boom Bot Harmful, Spare Parts PART_001..PART_007 (incl. full-hand Deathrattle + 1-turn Stealth), Wave 6 KFT/KnC (ICC_910, LOOT_417, LOOT_504, LOOT_392, ICC_419, ICC_314t7/e)");
    }

    /// <summary>Focused Wave 6 proofs for the synced KFT &amp; KnC cards (ICC_*/LOOT_*).</summary>
    private static void Wave6KftKnC()
    {
        // ICC_910 Spectral Pillager: 5 mana; Combo deals 2x the number of other cards played this turn; minion-only target;
        // playable without a target while Combo is not active.
        {
            var g = WildSetsProof.CreateGame(1, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var card = Cards.FromId("ICC_910");
            Check(card.Cost == 5, $"ICC_910 expected 5 mana, got {card.Cost}");

            var noCombo = AddHand(p1, "ICC_910");
            Check(p1.Options().Any(t => t is PlayCardTask pt && pt.Source == noCombo && pt.Target == null),
                "ICC_910 is playable without a target before Combo is active");
            Check(g.Process(PlayCardTask.Any(p1, noCombo)), "play ICC_910 without Combo and without a target");

            g.Process(EndTurnTask.Any(p1));
            g.Process(EndTurnTask.Any(p2));

            var pillager2 = AddHand(p1, "ICC_910");
            var victim = Summon(p2, "CS2_182");
            var coin1 = AddHand(p1, "GAME_005");
            var coin2 = AddHand(p1, "GAME_005");
            g.Process(PlayCardTask.Any(p1, coin1));
            g.Process(PlayCardTask.Any(p1, coin2));
            Check(p1.Options().Any(t => t is PlayCardTask pt && pt.Source == pillager2 && pt.Target == victim)
                && !p1.Options().Any(t => t is PlayCardTask pt2 && pt2.Source == pillager2 && pt2.Target == p2.Hero),
                "ICC_910 targets minions only, never the enemy hero");
            Check(g.Process(PlayCardTask.Any(p1, pillager2, target: victim)), "play ICC_910 with Combo");
            Check(victim.Damage == 4, $"ICC_910 Combo with two other cards played deals 2x2 damage, got {victim.Damage}");
        }

        // LOOT_417 Cataclysm: 5 mana; destroys all minions and discards exactly 2 random cards; clean with <2 cards in hand.
        {
            var g = WildSetsProof.CreateGame(2, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            Check(Cards.FromId("LOOT_417").Cost == 5, $"LOOT_417 expected 5 mana, got {Cards.FromId("LOOT_417").Cost}");
            var cataclysm = AddHand(p1, "LOOT_417");
            for (int i = 0; i < 4; i++) AddHand(p1, "CS2_182");
            Summon(p1, "CS2_182");
            Summon(p2, "CS2_182");
            g.Process(PlayCardTask.Any(p1, cataclysm));
            Check(p1.BoardZone.Count == 0 && p2.BoardZone.Count == 0, "LOOT_417 destroys all minions");
            Check(p1.HandZone.Count == 2 && p1.DiscardedEntities.Count == 2,
                $"LOOT_417 discards exactly 2 of 4 cards, hand has {p1.HandZone.Count}, discarded {p1.DiscardedEntities.Count}");
        }
        {
            var g = WildSetsProof.CreateGame(3, GenerationFormat.Wild);
            var p1 = g.Player1;
            g.Process(PlayCardTask.Any(p1, AddHand(p1, "LOOT_417")));
            Check(p1.HandZone.Count == 0 && g.State != State.COMPLETE, "LOOT_417 resolves cleanly with no cards in hand");
        }

        // LOOT_504 Unstable Evolution: native Echo ghost copy, turn-end expiry, Echo cost floor at (1) with LOOTA_824.
        {
            var g = WildSetsProof.CreateGame(4, GenerationFormat.Wild);
            var p1 = g.Player1;
            var spell = AddHand(p1, "LOOT_504");
            Check(spell.IsEcho, "LOOT_504 is an Echo card");
            g.Process(PlayCardTask.Any(p1, spell, target: Summon(p1, "CS2_182")));
            var ghost = p1.HandZone.Single(c => c.Card.Id == "LOOT_504" && c[GameTag.GHOSTLY] == 1);
            Check(ghost != null, "playing LOOT_504 creates an Echo ghost copy");
            g.Process(EndTurnTask.Any(p1));
            Check(ghost.Zone == p1.SetasideZone, "the unused Echo ghost expires at turn end");
        }
        {
            var g = WildSetsProof.CreateGame(5, GenerationFormat.Wild);
            var p1 = g.Player1;
            var orb = Entity.FromCard(p1, Cards.FromId("LOOTA_824"));
            p1.SetasideZone.Add(orb);
            orb.Card.Power.Aura.Activate(orb);
            g.AuraUpdate();
            var spell = AddHand(p1, "LOOT_504");
            Check(spell.Cost == 1, $"Echo floors Unstable Evolution at (1) even with LOOTA_824, got {spell.Cost}");
            g.Process(PlayCardTask.Any(p1, spell, target: Summon(p1, "CS2_182")));
            var ghost = p1.HandZone.Single(c => c.Card.Id == "LOOT_504" && c[GameTag.GHOSTLY] == 1);
            Check(ghost.Cost == 1, $"the Echo ghost copy floors at (1), got {ghost.Cost}");
        }

        // LOOT_392 Twig of the World Tree: synced retail text; refresh mana already covered by the Deathrattle task.
        Check(Cards.FromId("LOOT_392").Text == "<b>Deathrattle:</b> Refresh your Mana Crystals.",
            $"LOOT_392 carries the synced retail text, got \"{Cards.FromId("LOOT_392").Text}\"");

        // ICC_419: Elusive — tag 1211, untargetable by spells and Hero Powers.
        {
            var g = WildSetsProof.CreateGame(6, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var elusive = Cards.FromId("ICC_419");
            Check(elusive[(GameTag)1211] == 1, "ICC_419 carries client tag 1211 (Elusive)");
            Check(elusive.CantBeTargetedBySpells, "ICC_419 sets CantBeTargetedBySpells from tag 1211");
            var m = Summon(p2, "ICC_419");
            var frostbolt = AddHand(p1, "CS2_024");
            Check(!p1.Options().Any(t => t.Source?.Id == frostbolt.Id && t.Target?.Id == m.Id),
                "ICC_419 cannot be targeted by spells");
            g.Process(EndTurnTask.Any(p1));
            Check(!p2.Options().Any(t => t is HeroPowerTask && t.Target?.Id == m.Id),
                "ICC_419 cannot be targeted by Hero Powers");
        }

        // ICC_314t7 / ICC_314t7e Anti-Magic Shell: +2/+2 and Can't be targeted by spells or Hero Powers.
        {
            var g = WildSetsProof.CreateGame(7, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var shell = AddHand(p1, "ICC_314t7");
            var m = Summon(p1, "CS2_182");
            g.Process(PlayCardTask.Any(p1, shell));
            Check(m.AttackDamage == 6 && m.Health == 7, $"ICC_314t7 grants +2/+2, got {m.AttackDamage}/{m.Health}");
            Check(m[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 && m[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] == 1
                && HasAttachment(m, "ICC_314t7e"), "ICC_314t7e grants Elusive (Can't be targeted by spells or Hero Powers)");
            var fireball = AddHand(p2, "CS2_029");
            Check(!fireball.IsValidPlayTarget(m), "the Anti-Magic Shell minion cannot be targeted by spells");
        }
    }

    private static void RefreshedFactsAndElusive()
    {
        var belcher = Cards.FromId("FP1_012");
        Check(belcher.Cost == 5 && belcher.ATK == 3 && belcher.Health == 6 && belcher.IsRace(Race.UNDEAD),
            $"FP1_012 expected 5-mana 3/6 Undead, got {belcher.Cost}-mana {belcher.ATK}/{belcher.Health} races={string.Join(",", belcher.Races)}");

        var thaurissan = Cards.FromId("BRM_028");
        Check(thaurissan.Cost == 5 && thaurissan.ATK == 4 && thaurissan.Health == 4,
            $"BRM_028 expected 5-mana 4/4, got {thaurissan.Cost}-mana {thaurissan.ATK}/{thaurissan.Health}");

        var nullifier = Cards.FromId("GVG_091");
        Check(nullifier.CantBeTargetedBySpells, "GVG_091 must set CantBeTargetedBySpells from client tag 1211 (Elusive)");

        var g = WildSetsProof.CreateGame(1, GenerationFormat.Wild);
        var p1 = g.Player1; var p2 = g.Player2;
        var m = Summon(p2, "GVG_091");
        var frostbolt = AddHand(p1, "CS2_024");
        Check(!p1.Options().Any(t => t.Source?.Id == frostbolt.Id && t.Target?.Id == m.Id), "Elusive GVG_091 cannot be targeted by Frostbolt");
    }

    private static void FlamecannonVsDormant()
    {
        var g = WildSetsProof.CreateGame(2, GenerationFormat.Wild);
        var p1 = g.Player1; var p2 = g.Player2;
        var cannon = AddHand(p1, "GVG_001");
        var sleeper = Summon(p2, "CS2_182");
        sleeper[GameTag.DORMANT] = 1;
        sleeper[GameTag.UNTOUCHABLE] = 1;
        Check(!cannon.IsPlayable, "GVG_001 Flamecannon cannot be played when the only enemy minion is Dormant/Untouchable");

        var live = Summon(p2, "CS2_182");
        Check(cannon.IsPlayable, "GVG_001 Flamecannon becomes playable once an interactable enemy minion exists");
        Check(g.Process(PlayCardTask.Any(p1, cannon)), "play Flamecannon");
        Check(live.Damage == 4 && sleeper.Damage == 0, "Flamecannon hits the live minion, never the Dormant one");
    }

    private static void BoomBotHarmfulTarget()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var g = WildSetsProof.CreateGame(seed, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var bot = Summon(p1, "GVG_110t");
            var dying = Summon(p2, "CS2_182");
            var dormant = Summon(p2, "CS2_182");
            dormant[GameTag.DORMANT] = 1;
            dormant[GameTag.UNTOUCHABLE] = 1;
            int hpBefore = p2.Hero.Health;
            // Mark both bot and enemy minion mortally wounded simultaneously, then run deaths.
            dying.Damage = dying.Health;
            bot.Damage = bot.Health;
            g.Process(EndTurnTask.Any(p1));
            Check(p2.Hero.Health < hpBefore && p2.Hero.Health >= hpBefore - 4,
                $"Boom Bot must skip simultaneously dead and Dormant enemy minions and hit enemy hero (seed={seed}, before={hpBefore}, after={p2.Hero.Health})");
        }
    }

    private static void SparePartsAllSeven()
    {
        // PART_001 Armor Plating (+1 Health), PART_003 Rusty Horn (Taunt), PART_005 Emergency Coolant (Freeze),
        // PART_006 Reversing Switch (swap ATK/HP), PART_007 Whirling Blades (+1 ATK)
        {
            var g = WildSetsProof.CreateGame(3, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var m = Summon(p1, "CS2_182"); // 4/5
            var p1Card = AddHand(p1, "PART_001");
            Check(g.Process(PlayCardTask.Any(p1, p1Card, target: m)), "PART_001");
            Check(m.Health == 6 && m.AttackDamage == 4, "PART_001 gives +1 Health");

            var p7Card = AddHand(p1, "PART_007");
            Check(g.Process(PlayCardTask.Any(p1, p7Card, target: m)), "PART_007");
            Check(m.AttackDamage == 5 && m.Health == 6, "PART_007 gives +1 Attack");

            var p6Card = AddHand(p1, "PART_006");
            Check(g.Process(PlayCardTask.Any(p1, p6Card, target: m)), "PART_006");
            Check(m.AttackDamage == 6 && m.Health == 5, "PART_006 swaps Attack and Health");

            var p3Card = AddHand(p1, "PART_003");
            Check(g.Process(PlayCardTask.Any(p1, p3Card, target: m)), "PART_003");
            Check(m.HasTaunt, "PART_003 gives Taunt");

            var enemy = Summon(p2, "CS2_182");
            var p5Card = AddHand(p1, "PART_005");
            Check(g.Process(PlayCardTask.Any(p1, p5Card, target: enemy)), "PART_005");
            Check(enemy.IsFrozen, "PART_005 Freezes target minion");
        }

        // PART_004 Finicky Cloakfield: Stealth lasts until start of controller's next turn.
        {
            var g = WildSetsProof.CreateGame(4, GenerationFormat.Wild);
            var p1 = g.Player1; var p2 = g.Player2;
            var m = Summon(p1, "CS2_182");
            var cloak = AddHand(p1, "PART_004");
            Check(g.Process(PlayCardTask.Any(p1, cloak, target: m)), "PART_004");
            Check(m.HasStealth, "PART_004 grants Stealth immediately");
            Check(g.Process(EndTurnTask.Any(p1)), "end p1 turn");
            Check(m.HasStealth, "PART_004 Stealth persists during opponent's turn");
            Check(g.Process(EndTurnTask.Any(p2)), "end p2 turn -> p1 turn starts");
            Check(!m.HasStealth, "PART_004 Stealth expires at the start of controller's next turn");
        }

        // PART_002 Time Rewinder: normal bounce returns to hand; full hand destroys minion and triggers Deathrattle.
        {
            var g = WildSetsProof.CreateGame(5, GenerationFormat.Wild);
            var p1 = g.Player1;
            var yeti = Summon(p1, "CS2_182");
            var rewinder = AddHand(p1, "PART_002");
            Check(g.Process(PlayCardTask.Any(p1, rewinder, target: yeti)), "PART_002 normal bounce");
            Check(p1.BoardZone.Count == 0 && p1.HandZone.Any(c => c.Card.Id == "CS2_182"), "PART_002 returns minion to hand when space exists");

            var egg = Summon(p1, "FP1_007"); // Nerubian Egg: Deathrattle summon 4/4 Nerubian
            // Fill hand to 10 (including the Time Rewinder? No: playing Time Rewinder leaves 9 cards, so we test 10 cards via Generic.ReturnToHandBlock or 10-card hand after play? Wait: playing a spell from a 10-card hand frees 1 slot first! A full-hand bounce happens when another effect fills hand, or when hand has 10 cards at resolution - e.g. Youthful Brewmaster/Vanish/etc. - wait: test PART_002 with a 10-card hand after spell leaves hand? A 10-card hand becomes 9 when spell is played, UNLESS a trigger adds a card on spell play, e.g. Gadgetzan Auctioneer / Violet Teacher? Auctioneer draws 1 on spell play BEFORE spell resolves, bringing hand right back to 10!)
            var auctioneer = Summon(p1, "EX1_095");
            for (int i = p1.HandZone.Count; i < 9; i++) AddHand(p1, "CS2_182");
            var fullRewinder = AddHand(p1, "PART_002"); // hand = 10 -> play leaves 9 -> Auctioneer draws to 10 -> PART_002 resolves with full hand!
            Check(p1.HandZone.Count == 10, "hand starts at 10");
            Check(g.Process(PlayCardTask.Any(p1, fullRewinder, target: egg)), "PART_002 into full hand (via Auctioneer draw)");
            Check(p1.HandZone.Count == 10 && !p1.BoardZone.Any(m => m.Card.Id == "FP1_007"), "Nerubian Egg leaves board when hand is full");
            Check(p1.BoardZone.Any(m => m.Card.Id == "FP1_007t"), "full-hand PART_002 destroys minion and fires its Deathrattle (4/4 Nerubian)");
        }
    }
}
