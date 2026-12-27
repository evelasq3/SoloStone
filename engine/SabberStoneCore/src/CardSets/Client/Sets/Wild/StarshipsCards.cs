#region copyright
// SoloStone rules built on SabberStone. SabberStone is AGPL; see LICENSE.
// Great Dark Beyond (SPACE, set 1935) Starships reference: OpenHS-Server commit 0907834
// (Actions/Starship.cs, Tasks/PlayerTasks/StarshipLaunchTask.cs, SpaceCardsGenHs*.cs, AGPL-3.0).
#endregion
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// All 38 collectible Starship &amp; Starship Piece cards from The Great Dark Beyond (SPACE, set 1935),
    /// including StarCraft Terran Starship pieces, launch ability GDB_905, Starship tokens, and related enchantments.
    /// </summary>
    internal static class StarshipsCards
    {
        private const int ArcaneSchool = 1;
        private static readonly string[] StarportPieces = { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" };

        private static readonly Dictionary<PlayReq, int> TargetAny = new Dictionary<PlayReq, int>
        {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 }
        };

        private static readonly Dictionary<PlayReq, int> TargetMinion = new Dictionary<PlayReq, int>
        {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 },
            { PlayReq.REQ_MINION_TARGET, 0 }
        };

        private static readonly Dictionary<PlayReq, int> TargetUndamaged = new Dictionary<PlayReq, int>
        {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 },
            { PlayReq.REQ_UNDAMAGED_TARGET, 0 }
        };

        private static readonly Dictionary<PlayReq, int> BattlecryAny = new Dictionary<PlayReq, int>
        {
            { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }
        };

        private static readonly Dictionary<PlayReq, int> BattlecryEnemyMinion = new Dictionary<PlayReq, int>
        {
            { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
            { PlayReq.REQ_MINION_TARGET, 0 },
            { PlayReq.REQ_ENEMY_TARGET, 0 }
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                    if (card.Power == null) card.Power = new Power();
                });
            }

            // ---------------------------------------------------------------- Core launch ability & Starship tokens
            StarshipRules.ConfigureLaunchCard("GDB_905");
            Register(115446, "GDB_905");
            Register(115447, "GDB_906");
            Register(110093, "GDB_100t1");

            Register(110094, "GDB_100t2"); // The Exile's Hope (Neutral / Mage / Priest)
            Register(113706, "GDB_100t4"); // The Spirits' Passage (Death Knight)
            Register(113707, "GDB_100t5"); // The Legion's Bane (Demon Hunter)
            Register(113708, "GDB_100t6"); // The Celestial Archive (Druid)
            Register(113709, "GDB_100t7"); // The Astral Compass (Hunter)
            Register(113710, "GDB_100t8"); // The Scavenger's Will (Rogue)
            Register(113711, "GDB_100t9"); // The Nether's Eye (Warlock)
            Register(114363, "SC_999t");   // Battlecruiser (Paladin / Shaman / Warrior)

            StarshipRules.RegisterStarshipToken(CardClass.NEUTRAL, "GDB_100t2");
            StarshipRules.RegisterStarshipToken(CardClass.DEATHKNIGHT, "GDB_100t4");
            StarshipRules.RegisterStarshipToken(CardClass.DEMONHUNTER, "GDB_100t5");
            StarshipRules.RegisterStarshipToken(CardClass.DRUID, "GDB_100t6");
            StarshipRules.RegisterStarshipToken(CardClass.HUNTER, "GDB_100t7");
            StarshipRules.RegisterStarshipToken(CardClass.ROGUE, "GDB_100t8");
            StarshipRules.RegisterStarshipToken(CardClass.WARLOCK, "GDB_100t9");
            StarshipRules.RegisterStarshipToken(CardClass.PALADIN, "SC_999t");
            StarshipRules.RegisterStarshipToken(CardClass.SHAMAN, "SC_999t");
            StarshipRules.RegisterStarshipToken(CardClass.WARRIOR, "SC_999t");

            // ---------------------------------------------------------------- GDB_100..GDB_112 Starship Pieces
            // [GDB_100] Arkonite Defense Crystal — Taunt. Deathrattle: Gain 4 Armor. Starship Piece.
            StarshipRules.RegisterPieceEffect("GDB_100", "GDB_100e");
            Register(110091, "GDB_100", card => card.Power = new Power { DeathrattleTask = new ArmorTask(4) });
            Register(110334, "GDB_100e", card => card.Power = new Power { DeathrattleTask = new ArmorTask(4) });

            // [GDB_101] Dimensional Core — Divine Shield. Starship Piece.
            StarshipRules.RegisterPieceEffect("GDB_101", "GDB_101e");
            Register(110108, "GDB_101");
            Register(118310, "GDB_101e");

            // [GDB_102] Starship Schematic — Discover a Starship Piece from another class. It costs (1) less.
            Register(110110, "GDB_102", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_102/v1",
                    new DiscoverThenContinueTask(OtherClassStarshipPieceOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen == null || c.HandZone.IsFull) return;
                        var added = Entity.FromCard(c, chosen.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                        if (Generic.AddHandPhase.Invoke(c, added) && added is Playable playable)
                            CostRules.AddModifier(playable, EffectOperator.SUB, 1);
                    }))
            });

            // [GDB_103] Sha'tari Cloakfield — Elusive. Your first spell each turn costs (1) less. Starship Piece.
            Aura CloakfieldAura() => new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Restless = true,
                Condition = new SelfCondition(p =>
                    p.Card.Type == CardType.SPELL
                    && p.Controller.CardsPlayedThisTurn.All(c => c.Type != CardType.SPELL)
                    && p.Game.CurrentPlayer == p.Controller)
            };
            StarshipRules.RegisterPieceEffect("GDB_103", "GDB_103e");
            Register(110111, "GDB_103", card => card.Power = new Power { Aura = CloakfieldAura() });
            Register(110112, "GDB_103e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.CantBeTargetedBySpellsAndHeroPowers),
                Aura = CloakfieldAura()
            });
            Register(117863, "GDB_103e2");

            // [GDB_104] Felfire Thrusters — Spellburst: Deal this minion's Attack damage to 2 random enemy minions. Starship Piece.
            ISimpleTask felfireTask = new CustomTask((g, c, s, t, stack) =>
            {
                Minion me = StarshipRules.OwnerMinion(s);
                if (me == null || me.AttackDamage <= 0) return;
                int damage = me.AttackDamage;
                var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToList();
                if (enemies.Count == 0) return;
                g.OnRandomHappened(true);
                int hits = Math.Min(2, enemies.Count);
                var picked = new List<Minion>(hits);
                for (int i = 0; i < hits; i++)
                {
                    int idx = g.Random.Next(enemies.Count);
                    picked.Add(enemies[idx]);
                    enemies.RemoveAt(idx);
                }
                foreach (Minion victim in picked)
                    Generic.DamageCharFunc(me, victim, damage, false);
            });
            StarshipRules.RegisterPieceEffect("GDB_104", "GDB_104e");
            Register(110113, "GDB_104", card => card.Power = new Power { Trigger = SpellburstRules.AfterSpell(felfireTask) });
            Register(110114, "GDB_104e", card => card.Power = new Power { Trigger = SpellburstRules.AfterSpell(felfireTask) });

            // [GDB_105] Shattershard Turret — Rush, Windfury. Starship Piece.
            StarshipRules.RegisterPieceEffect("GDB_105", "GDB_105e");
            Register(110115, "GDB_105");
            Register(118307, "GDB_105e");

            // [GDB_106] Guiding Figure — Spellburst: Trigger a random friendly minion's Deathrattle. Starship Piece.
            ISimpleTask guidingTask = new CustomTask((g, c, s, t, stack) =>
            {
                var candidates = c.BoardZone.Interactable.Where(m => Alive(m) && m.HasDeathrattle).ToArray();
                if (candidates.Length == 0) return;
                g.OnRandomHappened(true);
                Minion chosen = candidates[g.Random.Next(candidates.Length)];
                new ActivateDeathrattleTask(EntityType.TARGET).Process(g, c, StarshipRules.OwnerMinion(s) ?? s, chosen, stack);
            });
            StarshipRules.RegisterPieceEffect("GDB_106", "GDB_106e");
            Register(110117, "GDB_106", card => card.Power = new Power { Trigger = SpellburstRules.AfterSpell(guidingTask) });
            Register(110118, "GDB_106e", card => card.Power = new Power { Trigger = SpellburstRules.AfterSpell(guidingTask) });

            // [GDB_107] Specimen Claw — After your opponent plays a minion, attack it. Starship Piece.
            Trigger SpecimenClawTrigger() => new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Minion me = StarshipRules.OwnerMinion(s);
                    if (me == null || !Alive(me) || me.Untouchable || me.Zone != c.BoardZone) return;
                    Minion played = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Minion;
                    if (played == null || !Alive(played) || played.Untouchable || played.Zone != c.Opponent.BoardZone) return;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, me, played, stack);
                })
            };
            StarshipRules.RegisterPieceEffect("GDB_107", "GDB_107e");
            Register(110119, "GDB_107", card => card.Power = new Power { Trigger = SpecimenClawTrigger() });
            Register(110120, "GDB_107e", card => card.Power = new Power { Trigger = SpecimenClawTrigger() });

            // [GDB_108] Starlight Reactor — After you cast an Arcane spell, recast it (targets chosen randomly). Starship Piece.
            Trigger StarlightReactorTrigger() => new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c[AutoPlayRules.Active] != 0) return;
                    if (!(t is Spell cast) || cast.Card[GameTag.SPELL_SCHOOL] != ArcaneSchool) return;
                    Minion me = StarshipRules.OwnerMinion(s);
                    if (me == null || !Alive(me) || me.Untouchable || me.Zone != c.BoardZone) return;
                    IPlayable recast = Entity.FromCard(c, cast.Card, new EntityData { [GameTag.CREATOR] = me.Id, [GameTag.DISPLAYED_CREATOR] = me.Id });
                    AutoPlayRules.Play(recast, me);
                })
            };
            StarshipRules.RegisterPieceEffect("GDB_108", "GDB_108e");
            Register(110233, "GDB_108", card => card.Power = new Power { Trigger = StarlightReactorTrigger() });
            Register(110234, "GDB_108e", card => card.Power = new Power { Trigger = StarlightReactorTrigger() });

            // [GDB_109] Heart of the Legion — Lifesteal. Starship Piece.
            StarshipRules.RegisterPieceEffect("GDB_109", "GDB_109e");
            Register(110235, "GDB_109");
            Register(118309, "GDB_109e");

            // [GDB_110] Felfused Battery — After this attacks, give your other minions +1 Attack. Starship Piece.
            ISimpleTask felfusedTask = new CustomTask((g, c, s, t, stack) =>
            {
                Minion me = StarshipRules.OwnerMinion(s);
                if (me == null) return;
                Card buff = Cards.FromId("GDB_110e2");
                foreach (Minion ally in c.BoardZone.Interactable.Where(m => m != me && Alive(m)).ToArray())
                    Generic.AddEnchantmentBlock(g, buff, me, ally);
            });
            StarshipRules.RegisterPieceEffect("GDB_110", "GDB_110e");
            Register(110237, "GDB_110", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.SELF, SingleTask = felfusedTask }
            });
            Register(110238, "GDB_110e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.ENCHANTMENT_TARGET, SingleTask = felfusedTask }
            });
            Register(111087, "GDB_110e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // [GDB_111] Biopod — Deathrattle: Deal damage equal to this minion's Attack to a random enemy. Starship Piece.
            ISimpleTask biopodTask = new CustomTask((g, c, s, t, stack) =>
            {
                Minion me = StarshipRules.OwnerMinion(s);
                if (me == null || me.AttackDamage <= 0) return;
                var enemies = LivingEnemies(c);
                if (enemies.Count == 0) return;
                g.OnRandomHappened(true);
                Generic.DamageCharFunc(me, enemies[g.Random.Next(enemies.Count)], me.AttackDamage, false);
            });
            StarshipRules.RegisterPieceEffect("GDB_111", "GDB_111e");
            Register(110239, "GDB_111", card => card.Power = new Power { DeathrattleTask = biopodTask });
            Register(110240, "GDB_111e", card => card.Power = new Power { DeathrattleTask = biopodTask });

            // [GDB_112] Soulbound Spire — Deathrattle: Summon a minion with Cost equal to this minion's Attack (up to 10). Starship Piece.
            ISimpleTask soulboundTask = new CustomTask((g, c, s, t, stack) =>
            {
                Minion me = StarshipRules.OwnerMinion(s);
                if (me == null || c.BoardZone.IsFull) return;
                int cost = Math.Min(10, Math.Max(0, me.AttackDamage));
                var pool = Cards.RandomPool(g, PoolDestination.Summon, me, c);
                if (!pool.TryMinionsOfCost(cost, out var bucket) || bucket.Count == 0) return;
                g.OnRandomHappened(true);
                Card summoned = bucket[g.Random.Next(bucket.Count)];
                int pos = Math.Max(0, Math.Min(me.LastBoardPosition, c.BoardZone.SlotCount));
                Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, summoned, new EntityData { [GameTag.CREATOR] = me.Id }), pos, me);
            });
            StarshipRules.RegisterPieceEffect("GDB_112", "GDB_112e");
            Register(110878, "GDB_112", card => card.Power = new Power { DeathrattleTask = soulboundTask });
            Register(110879, "GDB_112e", card => card.Power = new Power { DeathrattleTask = soulboundTask });

            // ---------------------------------------------------------------- GDB_120 The Exodar & Protocols
            Register(110105, "GDB_100a");
            Register(110106, "GDB_100b");
            Register(110107, "GDB_100c");
            Register(110326, "GDB_120", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/GDB_120/v1",
                        new DiscoverThenContinueTask(ExodarProtocolOffers),
                        new CustomTask(ResolveExodarProtocol))
                };
            });

            // ---------------------------------------------------------------- GDB Starship synergy cards
            // [GDB_124] Bad Omen — In 2 turns, summon two 6/6 Demons with Taunt. If you're building a Starship, summon them now.
            ISimpleTask summonOverfiends = new CustomTask((g, c, s, t, stack) =>
            {
                Card demon = Cards.FromId("GDB_124t2");
                for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, demon, new EntityData { [GameTag.CREATOR] = s.Id }), -1, s);
            });
            Register(111928, "GDB_124t2");
            register(111927, "GDB_124t", card => ObjectiveRules.Declare(card, 2, summonOverfiends));
            Register(111176, "GDB_124", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (StarshipRules.IsBuildingStarship(c))
                        {
                            summonOverfiends.Process(g, c, s, t, stack);
                            return;
                        }
                        var omen = (Spell)Entity.FromCard(c, Cards.FromId("GDB_124t"), new EntityData { [GameTag.CREATOR] = s.Id });
                        ObjectiveRules.Install(omen);
                    })
                };
            });

            // [GDB_130] Crystal Welder — Taunt. Battlecry: If you're building a Starship, gain +2/+2.
            Register(111304, "GDB_130", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (StarshipRules.IsBuildingStarship(c))
                            Generic.AddEnchantmentBlock(g, Cards.FromId("GDB_130e"), (IPlayable)s, s);
                    })
                };
            });
            Register(117826, "GDB_130e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // [GDB_340] Star Vulpera — Tradeable. Battlecry: Destroy an enemy Starship or Starship Piece.
            Register(112060, "GDB_340", card =>
            {
                card.SetPlayRequirements(BattlecryEnemyMinion);
                card.SourceTargetingPredicate = (_, target) =>
                    target is Minion m && !m.Untouchable && (StarshipRules.IsStarship(m) || m.Card[StarshipRules.StarshipPieceTag] > 0);
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) };
            });

            // [GDB_465] Barrel Roll — Deal $5 damage to an undamaged character. Costs (1) if you're building a Starship.
            Register(111596, "GDB_465", card =>
            {
                card.SetPlayRequirements(TargetUndamaged);
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET, new SelfCondition(p => StarshipRules.IsBuildingStarship(p.Controller))),
                    PowerTask = new DamageTask(5, EntityType.TARGET, true)
                };
            });

            // [GDB_466] The Gravitational Displacer — Starship Piece. When this is launched, summon a copy of the Starship.
            StarshipRules.RegisterPieceEffect("GDB_466", "GDB_466e");
            StarshipRules.RegisterLaunchEffect("GDB_466e", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion ship) || ship.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                Generic.Copy(c, ship, ship, Zone.PLAY, zonePosition: ship.ZonePosition + 1, preserveBoardMinionState: true);
            }), (int)GameTag.TRIGGER_VISUAL);
            Register(111597, "GDB_466");
            Register(111599, "GDB_466e");

            // [GDB_474] Warp Drive — Draw 2 cards. If you're building a Starship, they cost (2) less.
            Register(111937, "GDB_474", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool building = StarshipRules.IsBuildingStarship(c);
                        for (int i = 0; i < 2; i++)
                        {
                            IPlayable drawn = Generic.Draw(c);
                            if (building && drawn is Playable playable && playable.Zone == c.HandZone)
                                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                        }
                    })
                };
            });

            // [GDB_476] Suffocate — Destroy a minion. If you're building a Starship, also destroy a random neighbor.
            Register(111979, "GDB_476", card =>
            {
                card.SetPlayRequirements(TargetMinion);
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        bool building = StarshipRules.IsBuildingStarship(c);
                        Minion[] neighbors = building ? NeighborsOf(m) : Array.Empty<Minion>();
                        m.Destroy();
                        if (building && neighbors.Length > 0)
                        {
                            g.OnRandomHappened(true);
                            neighbors[g.Random.Next(neighbors.Length)].Destroy();
                        }
                    })
                };
            });

            // [GDB_845] Laser Barrage — Deal $3 damage to a minion. If you're building a Starship, also damage its neighbors.
            Register(111073, "GDB_845", card =>
            {
                card.SetPlayRequirements(TargetMinion);
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        bool building = StarshipRules.IsBuildingStarship(c);
                        Minion[] neighbors = building ? NeighborsOf(m) : Array.Empty<Minion>();
                        Generic.DamageCharFunc((IPlayable)s, m, 3, true);
                        if (!building) return;
                        foreach (Minion neighbor in neighbors)
                            Generic.DamageCharFunc((IPlayable)s, neighbor, 3, true);
                    })
                };
            });

            // [GDB_856] Exarch Othaar — Battlecry: If you're building a Starship, get 3 different Arcane spells and reduce their Costs by (2).
            Register(111009, "GDB_856", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!StarshipRules.IsBuildingStarship(c)) return;
                        var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                            .Where(x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == ArcaneSchool).ToList();
                        if (pool.Count == 0) return;
                        g.OnRandomHappened(true);
                        int take = Math.Min(3, pool.Count);
                        for (int i = 0; i < take; i++)
                        {
                            int idx = g.Random.Next(pool.Count);
                            Card picked = pool[idx];
                            pool.RemoveAt(idx);
                            if (c.HandZone.IsFull) break;
                            IPlayable created = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                            if (Generic.AddHandPhase.Invoke(c, created) && created is Playable playable)
                                CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                        }
                    })
                };
            });

            // [GDB_876] Scrounging Shipwright — Battlecry: Get a random Starship Piece from another class.
            Register(111386, "GDB_876", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.HandZone.IsFull) return;
                    Card[] pool = OtherClassStarshipPieces(g, c, s);
                    if (pool.Length == 0) return;
                    g.OnRandomHappened(true);
                    Card picked = pool[g.Random.Next(pool.Length)];
                    IPlayable created = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.AddHandPhase.Invoke(c, created);
                })
            });

            // ---------------------------------------------------------------- StarCraft Terran Starship cards (SC_400..SC_414)
            // [SC_403t] Marine — 2/2 Taunt Terran token
            Register(112861, "SC_403t");

            // [SC_400] Jim Raynor — Battlecry: Relaunch every Starship that you launched this game.
            Register(112816, "SC_400e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });
            Register(112818, "SC_400p", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!c.BoardZone.IsFull)
                        Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, Cards.FromId("SC_403t"), new EntityData { [GameTag.CREATOR] = s.Id }), -1, s);
                    Card buff = Cards.FromId("SC_400e");
                    foreach (Minion m in c.BoardZone.Interactable.Where(x => Alive(x) && StarshipRules.IsTerran(x.Card)).ToArray())
                        Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, m);
                })
            });
            Register(112815, "SC_400", card =>
            {
                card.ConsumesHistory = true;
                card.Tags[GameTag.HERO_POWER] = 112818;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (StarshipLaunchedFact launched in StarshipRules.LaunchedStarships(c))
                            if (StarshipRules.Relaunch(c, launched, s) == null && c.BoardZone.IsFull) break;
                    })
                };
            });

            // [SC_401] SCV — Battlecry: Your next Starship launch costs (2) less.
            Register(112820, "SC_401", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => StarshipRules.DiscountNextLaunch(c, 2))
            });

            // [SC_403] Starport (Location) — Summon a 2/1 Starship Piece with an effect when launched.
            Register(112856, "SC_403", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    RequiresFreeSlot = true,
                    Task = new CustomTask((g, c, s, t, stack) => SummonStarportPiece(g, c, s))
                }
            });

            // Starport 2/1 Starship Pieces & launch effects
            StarshipRules.RegisterPieceEffect("SC_403a", "SC_403ae");
            StarshipRules.RegisterLaunchEffect("SC_403ae", new ArmorTask(5));
            Register(113237, "SC_403a");
            Register(113238, "SC_403ae");

            StarshipRules.RegisterPieceEffect("SC_403b", "SC_403be");
            StarshipRules.RegisterLaunchEffect("SC_403be", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (Minion enemy in c.Opponent.BoardZone.Interactable.Where(Alive).ToArray())
                    Generic.DamageCharFunc((IPlayable)s, enemy, 2, false);
            }));
            Register(113240, "SC_403b");
            Register(113241, "SC_403be");

            StarshipRules.RegisterPieceEffect("SC_403c", "SC_403ce");
            StarshipRules.RegisterLaunchEffect("SC_403ce", new CustomTask((g, c, s, t, stack) =>
            {
                if (s is Minion ship) BonusEffects.GiveRandom(ship, ship, 2);
            }));
            Register(113242, "SC_403c");
            Register(113243, "SC_403ce");

            StarshipRules.RegisterPieceEffect("SC_403d", "SC_403de");
            StarshipRules.RegisterLaunchEffect("SC_403de", new CustomTask((g, c, s, t, stack) =>
            {
                var enemies = LivingEnemies(c);
                if (enemies.Count == 0) return;
                g.OnRandomHappened(true);
                Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Count)], 3, false);
            }));
            Register(113244, "SC_403d");
            Register(113245, "SC_403de");

            StarshipRules.RegisterPieceEffect("SC_403f", "SC_403fe");
            StarshipRules.RegisterLaunchEffect("SC_403fe", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion ship) || ship.Zone != c.BoardZone) return;
                Card marine = Cards.FromId("SC_403t");
                if (!c.BoardZone.IsFull)
                    Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, marine, new EntityData { [GameTag.CREATOR] = ship.Id }),
                        Math.Min(ship.ZonePosition + 1, c.BoardZone.SlotCount), ship);
                if (!c.BoardZone.IsFull)
                    Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, marine, new EntityData { [GameTag.CREATOR] = ship.Id }),
                        Math.Max(0, ship.ZonePosition), ship);
            }));
            Register(113247, "SC_403f");
            Register(113248, "SC_403fe");

            // [SC_404] Salvage the Bunker — Summon two 2/2 Marines with Taunt. Your next Starship launch costs (2) less.
            Register(112858, "SC_404", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Card marine = Cards.FromId("SC_403t");
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, marine, new EntityData { [GameTag.CREATOR] = s.Id }), -1, s);
                    StarshipRules.DiscountNextLaunch(c, 2);
                })
            });

            // [SC_405] Ultra-Capacitor — Starship Piece. Battlecry: Gain +1/+1 for each other friendly minion. Also triggers on launch.
            ISimpleTask ultraCapacitorTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion me) || me.Zone != c.BoardZone) return;
                int n = c.BoardZone.CountInteractable(m => m != me && Alive(m));
                if (n > 0) Generic.AddEnchantmentBlock(g, Cards.FromId("SC_405e"), me, me, n, n);
            });
            StarshipRules.RegisterPieceEffect("SC_405", "SC_405te");
            StarshipRules.RegisterLaunchEffect("SC_405te", ultraCapacitorTask, (int)GameTag.TRIGGER_VISUAL);
            Register(112866, "SC_405", card => card.Power = new Power { PowerTask = ultraCapacitorTask });
            Register(113854, "SC_405e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } });
            Register(112870, "SC_405te");

            // [SC_406] Yamato Cannon — Starship Piece. Battlecry: Destroy a random enemy minion. Also triggers on launch.
            ISimpleTask yamatoTask = new CustomTask((g, c, s, t, stack) =>
            {
                var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
                if (enemies.Length == 0) return;
                g.OnRandomHappened(true);
                enemies[g.Random.Next(enemies.Length)].Destroy();
            });
            StarshipRules.RegisterPieceEffect("SC_406", "SC_406e");
            StarshipRules.RegisterLaunchEffect("SC_406e", yamatoTask);
            Register(112873, "SC_406", card => card.Power = new Power { PowerTask = yamatoTask });
            Register(112875, "SC_406e");

            // [SC_407] Lock On — Set a minion's Health to 1. Your next Starship launch costs (2) less.
            Register(112876, "SC_407", card =>
            {
                card.SetPlayRequirements(TargetMinion);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("SC_407e", EntityType.TARGET),
                        new CustomTask((g, c, s, t, stack) => StarshipRules.DiscountNextLaunch(c, 2)))
                };
            });
            Register(112877, "SC_407e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });

            // [SC_408] Ghost — Stealth. Battlecry: If you're building a Starship, destroy the lowest-Cost card in your opponent's hand.
            Register(112912, "SC_408", card =>
            {
                card.PoweredUpWhen(StarshipRules.IsBuildingStarshipForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!StarshipRules.IsBuildingStarship(c)) return;
                        var hand = c.Opponent.HandZone.ToArray();
                        if (hand.Length == 0) return;
                        int minCost = hand.Min(p => p.Cost);
                        var lowest = hand.Where(p => p.Cost == minCost).ToArray();
                        g.OnRandomHappened(true);
                        IPlayable victim = lowest[g.Random.Next(lowest.Length)];
                        c.Opponent.GraveyardZone.Add(c.Opponent.HandZone.Remove(victim));
                    })
                };
            });

            // [SC_409] Missile Pod — Starship Piece. Battlecry: Deal 1 damage to all enemies. Also triggers on launch.
            ISimpleTask missilePodTask = new DamageTask(1, EntityType.ENEMIES, false);
            StarshipRules.RegisterPieceEffect("SC_409", "SC_409e");
            StarshipRules.RegisterLaunchEffect("SC_409e", missilePodTask);
            Register(113209, "SC_409", card => card.Power = new Power { PowerTask = missilePodTask });
            Register(113210, "SC_409e");

            // [SC_410] Lift Off — Draw 2 Terran cards. Summon a 2/1 Starship Piece with an effect when launched.
            Register(113211, "SC_410", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var terrans = c.DeckZone.Where(p => StarshipRules.IsTerran(p.Card)).ToArray();
                        if (terrans.Length == 0) break;
                        g.OnRandomHappened(true);
                        Generic.Draw(c, terrans[g.Random.Next(terrans.Length)]);
                    }
                    SummonStarportPiece(g, c, s);
                })
            });

            // [SC_411] Concussive Shells — Deal $2 damage and gain 2 Armor. Your next Starship launch costs (2) less.
            Register(113212, "SC_411", card =>
            {
                card.SetPlayRequirements(TargetAny);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, true),
                        new ArmorTask(2),
                        new CustomTask((g, c, s, t, stack) => StarshipRules.DiscountNextLaunch(c, 2)))
                };
            });

            // [SC_412] Hellion -> [SC_412t] Hellbat
            StarshipRules.RegisterUpgradeAfterLaunch("SC_412", "SC_412t");
            Register(113855, "SC_412", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e1") };
            });
            Register(113856, "SC_412e1", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            Register(113858, "SC_412t", card => card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e2") });
            Register(113857, "SC_412e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Rush) });

            // [SC_413] Siege Tank -> [SC_413t] Siege Tank, Deployed
            StarshipRules.RegisterUpgradeAfterLaunch("SC_413", "SC_413t");
            Register(113864, "SC_413", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SiegeTankShot(g, c, (IPlayable)s, false)) };
            });
            Register(113865, "SC_413t", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => SiegeTankShot(g, c, (IPlayable)s, true))
            });

            // [SC_414] Thor -> [SC_414t] Thor, Explosive Payload
            StarshipRules.RegisterUpgradeAfterLaunch("SC_414", "SC_414t");
            Register(113869, "SC_414", card =>
            {
                card.ConsumesHistory = true;
                card.SetPlayRequirements(BattlecryAny);
                card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET, false) };
            });
            Register(113871, "SC_414t", card =>
            {
                card.ConsumesHistory = true;
                card.SetPlayRequirements(BattlecryAny);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, StarshipRules.LaunchedCountForCard);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter chosen) Generic.DamageCharFunc((IPlayable)s, chosen, 5, false);
                        int launches = StarshipRules.LaunchedCount(c);
                        for (int i = 0; i < launches; i++)
                        {
                            var enemies = LivingEnemies(c);
                            if (enemies.Count == 0) break;
                            g.OnRandomHappened(true);
                            Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Count)], 5, false);
                        }
                    })
                };
            });
        }

        private static bool Alive(Minion m) => m != null && !m.IsDead && !m.ToBeDestroyed && m.Health > 0;

        private static List<ICharacter> LivingEnemies(Controller c)
        {
            var result = new List<ICharacter>();
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed)
                result.Add(c.Opponent.Hero);
            foreach (Minion m in c.Opponent.BoardZone.Interactable)
                if (Alive(m)) result.Add(m);
            return result;
        }

        private static Minion[] NeighborsOf(Minion target)
        {
            if (target == null || target.Zone != target.Controller.BoardZone) return Array.Empty<Minion>();
            int pos = target.ZonePosition;
            return target.Controller.BoardZone.Interactable
                .Where(m => m != target && Alive(m) && Math.Abs(m.ZonePosition - pos) == 1)
                .ToArray();
        }

        private static Card[] OtherClassStarshipPieces(Game g, Controller c, IEntity source) =>
            Cards.RandomPool(g, PoolDestination.Hand, source, c).All
                .Where(x => StarshipRules.IsStarshipPieceCard(x)
                    && !StarshipRules.HasClass(x, c.HeroClass)
                    && !(x.Class == CardClass.NEUTRAL && x[GameTag.MULTIPLE_CLASSES] == 0))
                .ToArray();

        private static Card[] OtherClassStarshipPieceOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = OtherClassStarshipPieces(g, c, s).ToList();
            if (pool.Count == 0) return Array.Empty<Card>();
            g.OnRandomHappened(true);
            int take = Math.Min(3, pool.Count);
            var offers = new Card[take];
            for (int i = 0; i < take; i++)
            {
                int idx = g.Random.Next(pool.Count);
                offers[i] = pool[idx];
                pool.RemoveAt(idx);
            }
            return offers;
        }

        private static Card[] ExodarProtocolOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            Minion ship = StarshipRules.BuildingStarship(c);
            if (ship == null || !StarshipRules.Launch(c, ship, free: true))
                return Array.Empty<Card>();
            stack.Number = ship.Id;
            return new[] { Cards.FromId("GDB_100a"), Cards.FromId("GDB_100b"), Cards.FromId("GDB_100c") };
        }

        private static void ResolveExodarProtocol(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable chosen = stack.Playables?.LastOrDefault();
            if (chosen == null || stack.Number <= 0) return;
            if (!g.IdEntityDic.TryGetValue(stack.Number, out IPlayable shipEntity) || !(shipEntity is Minion ship)) return;
            IPlayable source = s as IPlayable ?? ship;

            switch (chosen.Card.Id)
            {
                case "GDB_100a": // Emergency Repairs: Gain Armor equal to the Starship's Health, twice.
                {
                    int armor = Math.Max(0, ship.Health);
                    if (armor > 0)
                    {
                        c.Hero.GainArmor(source, armor);
                        c.Hero.GainArmor(source, armor);
                    }
                    break;
                }
                case "GDB_100b": // Offensive Formation: Deal damage equal to the Starship's Attack randomly split between all enemies.
                {
                    int damage = Math.Max(0, ship.AttackDamage);
                    if (damage > 0)
                        SplitHits.Inline(g, c, source, damage, new CustomTask((g2, c2, s2, t2, st2) =>
                        {
                            var enemies = LivingEnemies(c2);
                            if (enemies.Count == 0) return;
                            g2.OnRandomHappened(true);
                            Generic.DamageCharFunc((IPlayable)s2, enemies[g2.Random.Next(enemies.Count)], 1, false);
                        }), deathProcessing: false);
                    break;
                }
                case "GDB_100c": // Crew Transport: Get copies of all of the Starship's Pieces. Set their Costs to (1).
                {
                    StarshipLaunchedFact fact = StarshipRules.LaunchedStarships(c).LastOrDefault(f => f.StarshipEntityId == ship.Id);
                    IEnumerable<Card> pieces = fact != null && !string.IsNullOrEmpty(fact.PieceCardIds)
                        ? fact.PieceCardIds.Split(',').Select(id => Cards.TryFromId(id, out Card pc) ? pc : null).Where(card => card != null)
                        : StarshipRules.PieceCards(ship);
                    foreach (Card piece in pieces)
                    {
                        if (c.HandZone.IsFull) break;
                        IPlayable copy = Entity.FromCard(c, piece, new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
                        if (Generic.AddHandPhase.Invoke(c, copy) && copy is Playable playable)
                            CostRules.AddModifier(playable, EffectOperator.SET, 1);
                    }
                    break;
                }
            }
        }

        private static void SummonStarportPiece(Game g, Controller c, IEntity source)
        {
            if (c.BoardZone.IsFull) return;
            g.OnRandomHappened(true);
            string id = StarportPieces[g.Random.Next(StarportPieces.Length)];
            Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.CREATOR] = source.Id }), -1, source);
        }

        private static void SiegeTankShot(Game g, Controller c, IPlayable source, bool excessToHero)
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
            if (enemies.Length == 0) return;
            g.OnRandomHappened(true);
            Minion victim = enemies[g.Random.Next(enemies.Length)];
            bool immune = victim.IsImmune;
            int preHealth = victim.Health;
            Generic.DamageCharFunc(source, victim, 10, false);
            if (!excessToHero || immune) return;
            int excess = Math.Max(0, 10 - preHealth);
            if (excess > 0 && !c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed)
                Generic.DamageCharFunc(source, c.Opponent.Hero, excess, false);
        }
    }
}
