using System.Reflection;
using System.Text.Json;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class StarcraftNonStarshipProof
{
    private static readonly string[] CollectibleIds = StarcraftNonStarshipCards.CollectibleIds;

    private static readonly string[] ZergIds =
    {
        "SC_000", "SC_001", "SC_002", "SC_003", "SC_004", "SC_008", "SC_009", "SC_010",
        "SC_011", "SC_012", "SC_015", "SC_018", "SC_019", "SC_020", "SC_021", "SC_022", "SC_023"
    };

    private static readonly string[] ProtossIds =
    {
        "SC_750", "SC_751", "SC_752", "SC_753", "SC_754", "SC_755", "SC_756", "SC_757",
        "SC_758", "SC_759", "SC_760", "SC_761", "SC_762", "SC_763", "SC_764", "SC_765", "SC_783"
    };

    private static readonly string[] RelatedIds =
    {
        "SC_000te", "SC_000te2", "SC_002e", "SC_002e2", "SC_003t", "SC_003te", "SC_004hp",
        "SC_006", "SC_011e", "SC_012e", "SC_019t", "SC_021e", "SC_021e2",
        "SC_671t1", "SC_751e", "SC_751t", "SC_754e", "SC_754p", "SC_755e", "SC_755e2",
        "SC_756t", "SC_757e", "SC_759e", "SC_763e", "SC_783e"
    };

    [GroupProof("wild-sc")]
    internal static void Run()
    {
        MetadataAndFactionTags();
        ZergProofs();
        GruntyProof();
        ProtossProofs();
        SnapshotRoundTripProof();
        Console.WriteLine($"PASS wild-sc: {CollectibleIds.Length} collectible non-Starship StarCraft cards verified");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "wild-sc: " + message);

    private static Game Fresh(CardClass p1 = CardClass.WARLOCK, CardClass p2 = CardClass.MAGE, int seed = 1337)
    {
        var g = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            RandomSeed = seed,
            PoolFormat = GenerationFormat.Wild,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
        });
        g.StartGame();
        g.Player1.Choice = null;
        g.Player2.Choice = null;
        g.State = State.RUNNING;
        g.Step = Step.MAIN_ACTION;
        g.CurrentPlayer = g.Player1;
        g.Player1.BaseMana = 10;
        g.Player1.UsedMana = 0;
        g.Player2.BaseMana = 10;
        g.Player2.UsedMana = 0;
        return g;
    }

    private static IPlayable Play(Game g, Controller c, string cardId, IPlayable target = null, int pos = 0)
    {
        var card = Entity.FromCard(c, Cards.FromId(cardId));
        c.HandZone.Add(card);
        g.AuraUpdate();
        var task = PlayCardTask.Any(c, card, target, pos, 0);
        g.Process(task);
        return card;
    }

    private static void ClearDeck(Controller c)
    {
        while (c.DeckZone.Count > 0) c.DeckZone.Remove(0);
    }

    private static void EndTurn(Game g) => g.Process(EndTurnTask.Any(g.CurrentPlayer));

    private static void RoundTripTurn(Game g)
    {
        EndTurn(g);
        EndTurn(g);
    }

    private static Minion Summon(Controller c, string cardId) => Core2026Proof.Summon(c, cardId);

    private static void MetadataAndFactionTags()
    {
        var standard = new HashSet<string>(StandardSets.CollectibleIds, StringComparer.Ordinal);
        Check(CollectibleIds.Length == 35, $"expected 35 collectible IDs, got {CollectibleIds.Length}");

        foreach (string id in CollectibleIds)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, id + " implemented & collectible");
            Check(card.ExcludeFromLegacyRandomPools, id + " excluded from legacy random pools");
            Check(!standard.Contains(id), id + " not in StandardSets");
            Check(EffectModules.ByDbfId.ContainsKey(card.AssetId), id + " registered in EffectModules");
        }
        foreach (string id in RelatedIds)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, id + " related definition implemented");
            Check(EffectModules.ByDbfId.ContainsKey(card.AssetId), id + " related definition registered");
        }

        // Real faction tags (3457 Zerg, 3458 Terran, 3469 Protoss) — never ID prefixes!
        foreach (string id in ZergIds)
        {
            var c = Cards.FromId(id);
            Check(StarcraftNonStarshipCards.IsZergCard(c) && !StarcraftNonStarshipCards.IsTerranCard(c) && !StarcraftNonStarshipCards.IsProtossCard(c),
                id + " carries real Zerg tag only");
        }
        foreach (string id in ProtossIds)
        {
            var c = Cards.FromId(id);
            Check(StarcraftNonStarshipCards.IsProtossCard(c) && !StarcraftNonStarshipCards.IsTerranCard(c) && !StarcraftNonStarshipCards.IsZergCard(c),
                id + " carries real Protoss tag only");
        }
        var grunty = Cards.FromId("SC_013");
        Check(!StarcraftNonStarshipCards.IsZergCard(grunty) && !StarcraftNonStarshipCards.IsTerranCard(grunty) && !StarcraftNonStarshipCards.IsProtossCard(grunty),
            "SC_013 Grunty carries no StarCraft faction tag");

        // Verify Terran Starship cards carry real Terran faction tags (implemented by G02 StarshipsCards).
        foreach (string terranId in new[] { "SC_400", "SC_405", "SC_406", "SC_409" })
        {
            var tc = Cards.FromId(terranId);
            Check(tc != null && StarcraftNonStarshipCards.IsTerranCard(tc), terranId + " carries real Terran tag");
        }

        // Definition snapshot round-trip for every collectible and related card
        foreach (string id in CollectibleIds.Concat(RelatedIds))
        {
            string encoded = SnapshotCodec.EncodeDefinition(Cards.FromId(id), detached: true);
            var decoded = SnapshotCodec.DecodeDefinition(encoded);
            Check(decoded != null && decoded.Id == id, id + " definition snapshot round-trip");
        }
    }

    private static void ZergProofs()
    {
        // SC_000 Spawning Pool + SC_010 Zergling + SC_020 Consume
        {
            var g = Fresh();
            var p = g.Player1;
            p.Hero.Damage = 12;
            var pool = (BoardObject)Play(g, p, "SC_000");
            Check(pool.Zone == p.BoardZone && pool.Durability == 2, "SC_000 plays with 2 durability");
            Check(LocationRules.Activate(p, pool), "SC_000 activates");
            Check(p.HandZone.Any(c => c.Card.Id == "SC_010"), "SC_000 gives a Zergling");
            Check(pool.Durability == 1, "SC_000 drops to 1 durability");

            // Consume targets only friendly location, rejects enemy location and stale targets, and passes option + R7 checks
            {
                var cg = Fresh();
                var cp = cg.Player1;
                cp.Hero.Damage = 12;
                var locA = (BoardObject)Play(cg, cp, "SC_000"); // 2 dur
                var locB = (BoardObject)Play(cg, cp, "SC_019"); // 3 dur
                var enemyLoc2 = (BoardObject)Entity.FromCard(cp.Opponent, Cards.FromId("SC_000"));
                cp.Opponent.BoardZone.Add(enemyLoc2);
                var staleLoc = (BoardObject)Entity.FromCard(cp, Cards.FromId("SC_000"));
                cp.BoardZone.Add(staleLoc);
                staleLoc.Destroy();
                cg.DeathProcessingAndAuraUpdate();

                var consume = Entity.FromCard(cp, Cards.FromId("SC_020"));
                cp.HandZone.Add(consume);
                cg.AuraUpdate();
                var opts = cp.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == consume.Id).ToArray();
                var advertisedIds = opts.Select(t => t.ActionTarget?.Id ?? 0).OrderBy(id => id).ToArray();
                var expectedIds = new[] { locA.Id, locB.Id }.OrderBy(id => id).ToArray();
                Check(advertisedIds.SequenceEqual(expectedIds),
                    $"SC_020 options advertise exactly the two friendly locations (got [{string.Join(",", advertisedIds)}])");
                Check(opts.All(t => t.ZonePosition == -1), "SC_020 location-target spell options have no board placement slot");
                Check(!cg.Process(PlayCardTask.Any(cp, consume, enemyLoc2)), "SC_020 rejects enemy location via PlayCardTask");
                Check(!cg.Process(PlayCardTask.Any(cp, consume, staleLoc)), "SC_020 rejects stale destroyed friendly location");

                int historyBefore = cg.PowerHistory.Full.Count;
                Check(cg.Process(PlayCardTask.Any(cp, consume, locA)), "SC_020 accepts selected friendly location");
                Check(locA.Durability == 1 && locB.Durability == 3 && enemyLoc2.Durability == 2,
                    $"SC_020 damages only selected friendly location (locA={locA.Durability}, locB={locB.Durability}, enemy={enemyLoc2.Durability})");
                Check(cp.Hero.Damage == 4, $"SC_020 restores 8 Health (damage={cp.Hero.Damage})");

                // R7 check on the emitted PLAY block for Consume: no stray creation/zone move in the PLAY block's own rows
                var entries = cg.PowerHistory.Full.Skip(historyBefore).ToList();
                var stack = new Stack<PowerHistoryBlockStart>();
                PowerHistoryBlockStart playBlock = null;
                var ownRows = new List<IPowerHistoryEntry>();
                foreach (var entry in entries)
                {
                    if (entry is PowerHistoryBlockStart bs)
                    {
                        if (playBlock == null && bs.BlockType == BlockType.PLAY && bs.Source == consume.Id)
                            playBlock = bs;
                        stack.Push(bs);
                    }
                    else if (entry is PowerHistoryBlockEnd)
                    {
                        if (stack.Count > 0) stack.Pop();
                    }
                    else if (stack.Count > 0 && ReferenceEquals(stack.Peek(), playBlock))
                    {
                        ownRows.Add(entry);
                    }
                }
                Check(playBlock != null && playBlock.Target == locA.Id, "SC_020 emits PLAY block targeting selected friendly location");
                var stray = ownRows.Where(e =>
                    (e is PowerHistoryFullEntity full && full.Entity.Id != consume.Id)
                    || (e is PowerHistoryShowEntity show && show.Entity.Id != consume.Id)
                    || (e is PowerHistoryTagChange tag && (tag.Tag == GameTag.ZONE || tag.Tag == GameTag.CONTROLLER) && tag.EntityId != consume.Id)).ToList();
                Check(stray.Count == 0,
                    "SC_020 PLAY block passes R7 (no stray FULL_ENTITY/SHOW_ENTITY/ZONE/CONTROLLER at PLAY level): "
                    + string.Join(",", stray.Select(e => e.GetType().Name)));

                // Empty friendly location board: SC_020 is not offered and null target is rejected
                var eg = Fresh();
                var ep = eg.Player1;
                var eConsume = Entity.FromCard(ep, Cards.FromId("SC_020"));
                ep.HandZone.Add(eConsume);
                eg.AuraUpdate();
                Check(!ep.Options().OfType<PlayCardTask>().Any(t => t.Source?.Id == eConsume.Id),
                    "SC_020 is not offered when no friendly location is in play");
                Check(!eg.Process(PlayCardTask.Any(ep, eConsume, null)),
                    "SC_020 rejects null target when no friendly location is in play");

                // Another card can still cast it then (Chaotic Tendril): nothing happens.
                ep.Hero.Damage = 12;
                AutoPlayRules.Play(Entity.FromCard(ep, Cards.FromId("SC_020"), zone: ep.SetasideZone), ep.Hero);
                Check(ep.Hero.Damage == 12, "SC_020 cast without a friendly location restores nothing");
            }

            var enemyLoc = (BoardObject)Entity.FromCard(p.Opponent, Cards.FromId("SC_000"));
            p.Opponent.BoardZone.Add(enemyLoc);
            Check(!LocationRules.ValidFriendlyTarget(p, enemyLoc), "SC_020 rejects enemy location");
            Check(LocationRules.ValidFriendlyTarget(p, pool), "SC_020 accepts friendly location");
            Play(g, p, "SC_020", target: pool);
            Check(p.Hero.Damage == 4, $"SC_020 restores 8 Health (damage={p.Hero.Damage})");
            Check(pool.Zone != p.BoardZone, "SC_020 destroying last durability removes Spawning Pool");

            // Deathrattle grants Rush to Zerg minions this turn only
            var freshZerg = Summon(p, "SC_010");
            g.AuraUpdate();
            Check(freshZerg.IsRush, "SC_000 deathrattle grants Rush to Zerg minion");
            EndTurn(g);
            Check(!freshZerg.IsRush, "SC_000 Rush aura expires at end of turn");
        }

        // SC_001 Baneling Barrage + SC_019t Baneling
        {
            var g = Fresh();
            var p = g.Player1;
            Play(g, p, "SC_001");
            Check(p.HandZone.Count(c => c.Card.Id == "SC_019t") == 1, "SC_001 gives 1 Baneling with no Zerg on board");
            Summon(p, "SC_010");
            Play(g, p, "SC_001");
            Check(p.HandZone.Count(c => c.Card.Id == "SC_019t") == 3, "SC_001 gives 2 Banelings with Zerg on board");

            var enemy = Summon(p.Opponent, "CS2_200"); // 4/7 Boulderfist
            var baneling = Summon(p, "SC_019t");
            baneling.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(enemy.Damage == 1, $"SC_019t deathrattle deals attack damage to enemy minions (dmg={enemy.Damage})");
        }

        // SC_002 Infestor (persistent stacking +1 Atk to Zerg)
        {
            var g = Fresh();
            var p = g.Player1;
            var inf1 = Summon(p, "SC_002");
            inf1.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var z = Summon(p, "SC_010");
            g.AuraUpdate();
            Check(z.AttackDamage == 2, $"SC_002 grants +1 Attack (atk={z.AttackDamage})");
            var inf2 = Summon(p, "SC_002");
            inf2.Destroy();
            g.DeathProcessingAndAuraUpdate();
            g.AuraUpdate();
            Check(z.AttackDamage == 3, $"two SC_002 stack to +2 Attack (atk={z.AttackDamage})");
        }

        // SC_003 Hive Queen + SC_003t Larva shift
        {
            var g = Fresh();
            var p = g.Player1;
            Summon(p, "SC_003");
            EndTurn(g);
            Check(p.HandZone.Any(c => c.Card.Id == "SC_003t"), "SC_003 gives Larva at end of turn");
            EndTurn(g); // start of p1 next turn -> Larva transforms
            var shifted = p.HandZone.FirstOrDefault(c => c.Card.Id != "SC_003t" && StarcraftNonStarshipCards.IsZergCard(c.Card));
            Check(shifted != null && shifted.Card.Id != "SC_003", "SC_003t shifts into another Zerg minion (not Hive Queen)");
        }

        // SC_004 Kerrigan, Queen of Blades + SC_004hp Ravage
        {
            var g = Fresh();
            var p = g.Player1;
            var enemy = Summon(p.Opponent, "CS2_200");
            Play(g, p, "SC_004");
            Check(p.Hero.Card.Id == "SC_004" && p.Hero.Armor == 5, "SC_004 replaces hero with 5 Armor");
            Check(p.BoardZone.Count(m => m.Card.Id == "SC_003") == 2, "SC_004 summons two Hive Queens");
            Check(enemy.Damage == 3 && p.Opponent.Hero.Damage == 3, "SC_004 deals 3 damage to all enemies");
            int beforeTotal = p.Opponent.Hero.Damage + enemy.Damage;
            g.Process(HeroPowerTask.Any(p));
            int afterTotal = p.Opponent.Hero.Damage + enemy.Damage;
            // Base 3 + 2 Zerg Hive Queens = 5
            Check(afterTotal - beforeTotal == 5, $"SC_004hp deals 3 + Zerg count (5) damage (dealt={afterTotal - beforeTotal})");

            // Arcane Amplifier (+2 HEROPOWER_DAMAGE) and Prophet Velen (HERO_POWER_DOUBLE)
            Summon(p, "YOD_008");
            g.AuraUpdate();
            p.Hero.HeroPower.IsExhausted = false;
            p.UsedMana = 0;
            beforeTotal = p.Opponent.Hero.Damage + enemy.Damage;
            g.Process(HeroPowerTask.Any(p));
            afterTotal = p.Opponent.Hero.Damage + enemy.Damage;
            // Base 3 + 2 Zerg + 2 Arcane Amplifier = 7
            Check(afterTotal - beforeTotal == 7, $"SC_004hp with Arcane Amplifier deals 7 damage (dealt={afterTotal - beforeTotal})");

            Summon(p, "EX1_350");
            g.AuraUpdate();
            p.Hero.HeroPower.IsExhausted = false;
            p.UsedMana = 0;
            beforeTotal = p.Opponent.Hero.Damage + enemy.Damage;
            g.Process(HeroPowerTask.Any(p));
            afterTotal = p.Opponent.Hero.Damage + enemy.Damage;
            // (3 + 2 Zerg + 2 Arcane Amplifier) * 2 Velen = 14
            Check(afterTotal - beforeTotal == 14, $"SC_004hp with Arcane Amplifier + Velen deals 14 damage (dealt={afterTotal - beforeTotal})");
        }

        // SC_008 Hydralisk
        {
            var g = Fresh();
            var p = g.Player1;
            Summon(p, "SC_010");
            Summon(p, "SC_010");
            Play(g, p, "SC_008");
            Check(p.Opponent.Hero.Damage == 6, $"SC_008 hits 1 + 2 other Zerg = 3x2 = 6 (dmg={p.Opponent.Hero.Damage})");
        }

        // SC_009 Lurker
        {
            var g = Fresh();
            var p = g.Player1;
            Summon(p, "SC_009");
            var nonZerg = Summon(p, "CS2_182");
            var zerg = Summon(p, "SC_010");
            nonZerg.IsExhausted = false;
            zerg.IsExhausted = false;
            var dummy = Summon(p.Opponent, "CS2_200");
            g.Process(MinionAttackTask.Any(p, nonZerg, dummy));
            int afterNonZerg = p.Opponent.Hero.Damage + Math.Max(0, dummy.Damage - nonZerg.AttackDamage);
            Check(afterNonZerg == 1, $"SC_009 deals 1 after non-Zerg attack (dealt={afterNonZerg})");
            int prev = p.Opponent.Hero.Damage + dummy.Damage;
            g.Process(MinionAttackTask.Any(p, zerg, dummy));
            int afterZerg = (p.Opponent.Hero.Damage + dummy.Damage) - prev - zerg.AttackDamage;
            Check(afterZerg == 2, $"SC_009 deals 2 after Zerg attack (dealt={afterZerg})");
        }

        // SC_010 Zergling
        {
            var g = Fresh();
            var p = g.Player1;
            Play(g, p, "SC_010");
            Check(p.BoardZone.Count(m => m.Card.Id == "SC_010") == 2, "SC_010 summons a copy");
        }

        // SC_011 Creep Tumor (3-turn Objective aura)
        {
            var g = Fresh();
            var p = g.Player1;
            Play(g, p, "SC_011");
            var z = Summon(p, "SC_010");
            g.AuraUpdate();
            Check(z.AttackDamage == 2 && z.IsRush, "SC_011 grants +1 Attack and Rush");

            // CloneExact + Snapshot check while active
            var cloned = g.CloneExact();
            var cz = cloned.Player1.BoardZone.First(m => m.Card.Id == "SC_010");
            Check(cz.AttackDamage == 2 && cz.IsRush, "SC_011 aura survives CloneExact");

            RoundTripTurn(g); // tick 1
            Check(z.AttackDamage == 2 && z.IsRush, "SC_011 still active after turn 1");
            RoundTripTurn(g); // tick 2
            Check(z.AttackDamage == 2 && z.IsRush, "SC_011 still active after turn 2");
            RoundTripTurn(g); // tick 3 -> expires
            g.AuraUpdate();
            Check(z.AttackDamage == 1 && !z.IsRush, $"SC_011 expires after 3 turns (atk={z.AttackDamage}, rush={z.IsRush})");
        }

        // SC_012 Roach (draw copy + battlecry buff)
        {
            var g = Fresh();
            var p = g.Player1;
            var roachDeck = Entity.FromCard(p, Cards.FromId("SC_012"));
            p.DeckZone.Add(roachDeck);
            Generic.Draw(p, roachDeck);
            Check(p.HandZone.Count(c => c.Card.Id == "SC_012") == 2, "SC_012 copies itself when drawn");
            Summon(p, "SC_010");
            var played = (Minion)Play(g, p, "SC_012");
            Check(played.AttackDamage == 3 && played.Health == 4, $"SC_012 gains +1/+2 with another Zerg ({played.AttackDamage}/{played.Health})");
        }

        // SC_015 Nydus Worm (draw 2 Zerg cards, cost 1 less)
        {
            var g = Fresh();
            var p = g.Player1;
            ClearDeck(p);
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_182"))); // non-Zerg
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SC_008")));
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SC_019"))); // Zerg location
            Play(g, p, "SC_015");
            var drawnHydra = p.HandZone.FirstOrDefault(c => c.Card.Id == "SC_008");
            var drawnCavern = p.HandZone.FirstOrDefault(c => c.Card.Id == "SC_019");
            Check(drawnHydra != null && drawnHydra.Cost == 2, $"SC_015 drew & discounted Hydralisk (cost={drawnHydra?.Cost})");
            Check(drawnCavern != null && drawnCavern.Cost == 2, $"SC_015 drew & discounted Ultralisk Cavern (cost={drawnCavern?.Cost})");
            Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182", "SC_015 skipped non-Zerg card");
        }

        // SC_018 Viper (summon opponent hand minion onto opponent board, other Zerg gain Reborn & attack it)
        {
            var g = Fresh();
            var p = g.Player1;
            var z = Summon(p, "SC_010");
            while (p.Opponent.HandZone.Count > 0) p.Opponent.HandZone.Remove(p.Opponent.HandZone[0]);
            var oppMinion = Entity.FromCard(p.Opponent, Cards.FromId("CS2_200")); // 6/7
            p.Opponent.HandZone.Add(oppMinion);
            Play(g, p, "SC_018");
            Check(p.Opponent.HandZone.Count == 0, "SC_018 removed minion from opponent hand");
            Check(p.Opponent.BoardZone.Any(m => m.Card.Id == "CS2_200"), "SC_018 summoned minion onto opponent board");
            // 1/1 Zergling gained Reborn, attacked 6/7, died, and reborn as 1/1!
            var reborn = p.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_010");
            Check(reborn != null && reborn.Health == 1 && reborn.Damage == 0, "SC_018 gave other Zerg Reborn and it attacked pulled minion");
            var pulled = p.Opponent.BoardZone.First(m => m.Card.Id == "CS2_200");
            Check(pulled.Damage == 1, $"SC_018 pulled minion took Zergling attack (dmg={pulled.Damage})");
        }

        // SC_019 Ultralisk Cavern
        {
            var g = Fresh();
            var p = g.Player1;
            var enemy = Summon(p.Opponent, "CS2_200");
            var cav = (BoardObject)Play(g, p, "SC_019");
            LocationRules.Activate(p, cav);
            Check(enemy.Damage == 1 && p.Opponent.Hero.Damage == 1, "SC_019 deals 1 to all enemies");
            cav.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var ultra = p.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_006");
            Check(ultra != null && ultra.AttackDamage == 8 && ultra.Health == 8 && ultra.IsRush, "SC_019 deathrattle summons 8/8 Ultralisk with Rush");
        }

        // SC_021 Evolution Chamber
        {
            var g = Fresh();
            var p = g.Player1;
            var z = Summon(p, "SC_010"); // 1/1
            var nz = Summon(p, "CS2_182"); // 4/5
            Play(g, p, "SC_021");
            Check(z.AttackDamage == 3 && z.Health == 2, $"SC_021 gives Zerg +2/+1 ({z.AttackDamage}/{z.Health})");
            Check(nz.AttackDamage == 5 && nz.Health == 5, $"SC_021 gives non-Zerg +1/0 ({nz.AttackDamage}/{nz.Health})");
        }

        // SC_022 Mutalisk (cleave + hit enemy hero when a neighbor is missing)
        {
            var g = Fresh();
            var p = g.Player1;
            var muta = Summon(p, "SC_022");
            muta.IsExhausted = false;
            var left = Summon(p.Opponent, "CS2_200");
            var right = Summon(p.Opponent, "CS2_200");
            g.Process(MinionAttackTask.Any(p, muta, left));
            Check(right.Damage == 5, $"SC_022 cleaves right neighbor for 5 (dmg={right.Damage})");
            Check(p.Opponent.Hero.Damage == 5, $"SC_022 hits enemy hero when left neighbor missing (dmg={p.Opponent.Hero.Damage})");
        }

        // SC_023 Spine Crawler (Taunt, Can't attack, +3 Atk with location)
        {
            var g = Fresh();
            var p = g.Player1;
            var spine = Summon(p, "SC_023");
            g.AuraUpdate();
            Check(spine.HasTaunt && spine.CantAttack && spine.AttackDamage == 1, "SC_023 base 1/6 Taunt Can't attack");
            var loc = (BoardObject)Play(g, p, "SC_000");
            g.AuraUpdate();
            Check(spine.AttackDamage == 4, $"SC_023 gains +3 Attack with location (atk={spine.AttackDamage})");
            loc.Destroy();
            g.DeathProcessingAndAuraUpdate();
            g.AuraUpdate();
            Check(spine.AttackDamage == 1, $"SC_023 drops back to 1 Attack without location (atk={spine.AttackDamage})");
        }
    }

    private static void GruntyProof()
    {
        var g = Fresh();
        var p = g.Player1;
        var enemy = Summon(p.Opponent, "CS2_200"); // 6/7
        var grunty = Play(g, p, "SC_013");
        int murlocs = p.BoardZone.Count(m => m != grunty && m.Card.IsRace(Race.MURLOC));
        Check(murlocs == 4, $"SC_013 summoned 4 Murlocs (got {murlocs})");
        Check(p.Choice != null && p.Choice.ChoiceType == ChoiceType.TARGET && p.Choice.Choices.Contains(enemy.Id),
            "SC_013 opens enemy-minion TARGET choice");

        // Verify CloneExact mid-choice
        var clone = g.CloneExact();
        Check(clone.Player1.Choice != null && clone.Player1.Choice.Choices.Contains(enemy.Id),
            "SC_013 mid-choice survives CloneExact");

        int guard = 0;
        while (p.Choice != null && guard++ < 6)
        {
            int targetId = p.Choice.Choices[0];
            PlayerDecisionProof.Answer(g, targetId);
        }
        Check(p.Choice == null, "SC_013 finishes all target picks cleanly");
        Check(enemy.Damage > 0 || enemy.Zone != p.Opponent.BoardZone, "SC_013 shots damaged/killed enemy minion");
    }

    private static void ProtossProofs()
    {
        // SC_750 Chrono Boost + SC_751 Warp Gate + SC_751t Zealot
        {
            var g = Fresh();
            var p = g.Player1;
            ClearDeck(p);
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SC_752")));
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SC_755")));
            Play(g, p, "SC_750");
            Check(p.HandZone.Count(c => StarcraftNonStarshipCards.IsProtossCard(c.Card)) == 2, "SC_750 draws 2 Protoss cards");
            var zealot = p.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_751t");
            Check(zealot != null && zealot.HasCharge, "SC_750 summons 3/4 Zealot with Charge");

            p.UsedMana = 0;
            var gate = (BoardObject)Play(g, p, "SC_751");
            LocationRules.Activate(p, gate);
            g.AuraUpdate();
            var dt = p.HandZone.First(c => c.Card.Id == "SC_752");
            Check(dt.Cost == 3, $"SC_751 discounts next Protoss minion by 3 (cost={dt.Cost})");
            Play(g, p, "SC_752");
            var second = Entity.FromCard(p, Cards.FromId("SC_765"));
            p.HandZone.Add(second);
            g.AuraUpdate();
            Check(second.Cost == 6, $"SC_751 discount consumed after 1 Protoss minion (cost={second.Cost})");
        }

        // SC_752 Dark Templar + SC_765 High Templar + SC_671t1 Archon merge
        {
            var g = Fresh();
            var p = g.Player1;
            var enemy = Summon(p.Opponent, "CS2_200");
            var dt = (Minion)Play(g, p, "SC_752", target: enemy);
            Check(dt.HasStealth && enemy.Zone != p.Opponent.BoardZone, "SC_752 has Stealth and destroys enemy minion");
            var opp2 = Summon(p.Opponent, "CS2_200");
            p.UsedMana = 0;
            Play(g, p, "SC_765");
            Check(opp2.Damage == 2 && p.Opponent.Hero.Damage == 2, "SC_765 deals 2 to all enemies before merge");
            var archon = p.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_671t1");
            Check(archon != null && p.BoardZone.Count == 1, "two Templars merge into one 8/8 Archon");
            EndTurn(g);
            Check(p.Opponent.Hero.Damage == 10 && opp2.Damage == 4, "SC_671t1 deals 8 to enemy hero and 2 to enemy minions");

            // Templar merge position: left insertion with unrelated neighbor -> [Archon, neighbor]
            var lg = Fresh();
            var lp = lg.Player1;
            var leftExisting = Summon(lp, "SC_752");
            var leftNeighbor = Summon(lp, "CS2_182");
            Check(lp.BoardZone[0] == leftExisting && lp.BoardZone[1] == leftNeighbor, "left merge setup");
            Play(lg, lp, "SC_765", pos: 0);
            Check(lp.BoardZone.Count == 2 && lp.BoardZone[0].Card.Id == "SC_671t1" && lp.BoardZone[1] == leftNeighbor,
                $"left Templar merge keeps Archon before neighbor (got [{string.Join(",", lp.BoardZone.Select(m => m.Card.Id))}])");

            // Templar merge position: right insertion with unrelated neighbor -> [neighbor, Archon]
            var rg = Fresh();
            var rp = rg.Player1;
            var rightNeighbor = Summon(rp, "CS2_182");
            var rightExisting = Summon(rp, "SC_752");
            Check(rp.BoardZone[0] == rightNeighbor && rp.BoardZone[1] == rightExisting, "right merge setup");
            Play(rg, rp, "SC_765", pos: 2);
            Check(rp.BoardZone.Count == 2 && rp.BoardZone[0] == rightNeighbor && rp.BoardZone[1].Card.Id == "SC_671t1",
                $"right Templar merge keeps Archon after neighbor (got [{string.Join(",", rp.BoardZone.Select(m => m.Card.Id))}])");
        }

        // SC_753 Photon Cannon + SC_755e + SC_764 Sentry
        {
            var g = Fresh();
            var p = g.Player1;
            var weak = Summon(p.Opponent, "SC_010"); // 1/1
            Play(g, p, "SC_753", target: weak);
            var vr = Entity.FromCard(p, Cards.FromId("SC_783"));
            p.HandZone.Add(vr);
            g.AuraUpdate();
            Check(vr.Cost == 2, $"SC_753 killing a minion discounts Protoss minions by 1 (cost={vr.Cost})");
            var sentry = Summon(p, "SC_764");
            Check(sentry[GameTag.LIFESTEAL] > 0, "SC_764 has Lifesteal");
            sentry.Destroy();
            g.DeathProcessingAndAuraUpdate();
            g.AuraUpdate();
            Check(vr.Cost == 1, $"SC_764 deathrattle discounts Protoss minions by another 1 (cost={vr.Cost})");
        }

        // SC_754 Artanis + SC_754p Twin Blades
        {
            var g = Fresh();
            var p = g.Player1;
            var vr = Entity.FromCard(p, Cards.FromId("SC_783"));
            p.HandZone.Add(vr);
            Play(g, p, "SC_754");
            g.AuraUpdate();
            Check(p.Hero.Card.Id == "SC_754" && p.Hero.Armor == 5, "SC_754 replaces hero with 5 Armor");
            Check(p.BoardZone.Count(m => m.Card.Id == "SC_751t") == 2, "SC_754 summons two Zealots");
            Check(vr.Cost == 1, $"SC_754 discounts Protoss minions by 2 (cost={vr.Cost})");
            var z = p.BoardZone.First(m => m.Card.Id == "SC_751t");
            g.Process(HeroPowerTask.Any(p, z));
            Check(z.AttackDamage == 4 && z.HasDivineShield && p.Hero.AttackDamage == 1 && p.Hero[GameTag.DIVINE_SHIELD] == 1,
                "SC_754p buffs friendly minion and hero +1 Attack and Divine Shield");
        }

        // SC_755 Construct Pylons + SC_783 Void Ray (played for 0)
        {
            var g = Fresh();
            var p = g.Player1;
            var vr = Entity.FromCard(p, Cards.FromId("SC_783"));
            p.HandZone.Add(vr);
            Play(g, p, "SC_755");
            g.AuraUpdate();
            Check(vr.Cost == 1, $"SC_755 reduces Protoss card by 2 (cost={vr.Cost})");
            Play(g, p, "SC_755"); // playing a Protoss spell consumes the first SC_755 and refreshes one -2
            g.AuraUpdate();
            Check(vr.Cost == 1, $"second SC_755 consumes first and leaves Void Ray at 1 (cost={vr.Cost})");
            var sentry = Summon(p, "SC_764");
            sentry.Destroy();
            g.DeathProcessingAndAuraUpdate();
            g.AuraUpdate();
            Check(vr.Cost == 0, $"SC_755 (-2) + SC_764 (-1) reduce Void Ray to 0 (cost={vr.Cost})");
            g.Process(PlayCardTask.Any(p, vr, null, 0, 0));
            var vrm = (Minion)vr;
            Check(vrm.AttackDamage == 5 && vrm.Health == 4, $"SC_783 gains +2/+2 when played for 0 ({vrm.AttackDamage}/{vrm.Health})");
        }

        // SC_756 Carrier
        {
            var g = Fresh();
            var p = g.Player1;
            Summon(p, "SC_756");
            EndTurn(g);
            Check(p.BoardZone.Count(m => m.Card.Id == "SC_756t") == 4, "SC_756 summons 4 Interceptors");
            Check(p.Opponent.Hero.Damage == 16, $"4 Interceptors hit enemy hero for 16 (dmg={p.Opponent.Hero.Damage})");
        }

        // SC_757 Hallucination (copy Protoss minion, takes double damage)
        {
            var g = Fresh();
            var p = g.Player1;
            var nonProtoss = Summon(p, "CS2_182");
            var protoss = Summon(p, "SC_751t");
            var spell = Entity.FromCard(p, Cards.FromId("SC_757"));
            p.HandZone.Add(spell);
            Check(!spell.IsValidPlayTarget(nonProtoss) && spell.IsValidPlayTarget(protoss), "SC_757 targets only friendly Protoss minion");
            g.Process(PlayCardTask.Any(p, spell, protoss, 0, 0));
            var copy = p.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_751t" && m != protoss);
            Check(copy != null, "SC_757 summons copy");
            copy.TakeDamage(p.Opponent.Hero, 1);
            Check(copy.Damage == 2, $"SC_757 copy takes double damage (dmg={copy.Damage})");
        }

        // SC_758 Colossus (scaled by Protoss spells cast this game) + SC_759 Shield Battery + SC_760 Resonance Coil
        {
            var g = Fresh();
            var p = g.Player1;
            Play(g, p, "SC_759"); // +6 Armor, next Protoss spell -2, Protoss spell count = 1
            Check(p.Hero.Armor == 6, "SC_759 grants 6 Armor");
            var coil = Entity.FromCard(p, Cards.FromId("SC_760"));
            p.HandZone.Add(coil);
            g.AuraUpdate();
            Check(coil.Cost == 1, $"SC_759 discounts next Protoss spell by 2 (cost={coil.Cost})");
            var dummy = Summon(p.Opponent, "CS2_200");
            g.Process(PlayCardTask.Any(p, coil, dummy, 0, 0)); // Protoss spell count = 2
            Check(dummy.Damage == 5, "SC_760 deals 5 damage to minion");
            Check(p.HandZone.Any(c => c.Card.Type == CardType.SPELL && StarcraftNonStarshipCards.IsProtossCard(c.Card)),
                "SC_760 adds a random Protoss spell");
            p.BaseMana = 12;
            p.UsedMana = 0;
            Play(g, p, "SC_758"); // 1 + 2 = 3 damage, twice = 6 damage!
            Check(p.Opponent.Hero.Damage == 6, $"SC_758 deals 3x2 = 6 to enemy hero (dmg={p.Opponent.Hero.Damage})");
        }

        // SC_761 Blink (Combo discounts drawn Protoss minion by 2)
        {
            var g = Fresh();
            var p = g.Player1;
            ClearDeck(p);
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SC_752")));
            p.IsComboActive = true;
            Play(g, p, "SC_761");
            var drawn = p.HandZone.FirstOrDefault(c => c.Card.Id == "SC_752");
            Check(drawn != null && drawn.Cost == 4, $"SC_761 Combo draws and discounts Protoss minion by 2 (cost={drawn?.Cost})");
        }

        // SC_762 Mothership (Battlecry and Deathrattle add 2 random Protoss minions)
        {
            var g = Fresh();
            var p = g.Player1;
            p.BaseMana = 12;
            p.UsedMana = 0;
            var mother = (Minion)Play(g, p, "SC_762");
            Check(p.HandZone.Count(c => c.Card.Type == CardType.MINION && StarcraftNonStarshipCards.IsProtossCard(c.Card)) == 2,
                "SC_762 Battlecry gives 2 random Protoss minions");
            mother.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(p.HandZone.Count(c => c.Card.Type == CardType.MINION && StarcraftNonStarshipCards.IsProtossCard(c.Card)) == 4,
                "SC_762 Deathrattle gives 2 more random Protoss minions");
        }

        // SC_763 Immortal (spends 4 mana to double stats 5/8 -> 10/16)
        {
            var g = Fresh();
            var p = g.Player1;
            p.BaseMana = 12;
            p.UsedMana = 0;
            var imm = (Minion)Play(g, p, "SC_763");
            Check(imm.AttackDamage == 10 && imm.Health == 16 && p.RemainingMana == 1,
                $"SC_763 spends 4 Mana to double stats ({imm.AttackDamage}/{imm.Health}, rem={p.RemainingMana})");

            var g2 = Fresh();
            var p2 = g2.Player1;
            p2.BaseMana = 7;
            p2.UsedMana = 0;
            var imm2 = (Minion)Play(g2, p2, "SC_763");
            Check(imm2.AttackDamage == 5 && imm2.Health == 8 && p2.RemainingMana == 0,
                "SC_763 stays 5/8 when under 4 Mana remains");
        }
    }

    private static void SnapshotRoundTripProof()
    {
        var g = Fresh();
        var p = g.Player1;
        Play(g, p, "SC_011"); // active Creep Tumor Objective aura
        Summon(p, "SC_010");
        Play(g, p, "SC_754"); // Artanis hero + persistent Protoss discount
        var vr = Entity.FromCard(p, Cards.FromId("SC_783"));
        p.HandZone.Add(vr);
        g.AuraUpdate();

        byte[] snap = g.SaveSnapshot();
        var loaded = Game.LoadSnapshotWithPools(snap, g.OfflinePools);
        loaded.AuraUpdate();
        var lz = loaded.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "SC_010");
        var lvr = loaded.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "SC_783");
        Check(lz != null && lz.AttackDamage == 2 && lz.IsRush, "Snapshot round-trip preserves SC_011 aura");
        Check(loaded.Player1.Hero.Card.Id == "SC_754" && lvr != null && lvr.Cost == 1,
            "Snapshot round-trip preserves SC_754 hero and Protoss discount");
    }
}
