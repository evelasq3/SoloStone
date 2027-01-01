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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Barrens
{
    /// <summary>
    /// Forged in the Barrens + Wailing Caverns: Demon Hunter, Druid, Hunter, and Mage.
    /// </summary>
    internal static class BarrensClassCardsA
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbfId, string id, Action<Card> configure = null) => BarrensShared.Register(register, dbfId, id, configure);

            // ================================================================ Demon Hunter
            // [BAR_306] Sigil of Flame (2) — At the start of your next turn, deal $3 damage to all minions.
            Reg(62845, "BAR_306", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true)
                }
            });

            // [BAR_705] Sigil of Silence (0) — At the start of your next turn, Silence all enemy minions.
            Reg(63467, "BAR_705", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.Opponent.BoardZone.Interactable.ToList())
                            m.Silence();
                    })
                }
            });
            Reg(63468, "BAR_705e", card => card.Power = new Power());

            // [WC_003] Sigil of Summoning (2) — At the start of your next turn, summon two 2/2 Demons with Taunt.
            Reg(63264, "WC_003", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = ComplexTask.Repeat(new SummonTask("WC_003t"), 2)
                }
            });
            Reg(63500, "WC_003t");

            // [WC_040] Taintheart Tormenter (8/8) — Taunt. Your opponent's spells cost (2) more.
            Reg(63230, "WC_040", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2))
                {
                    Condition = BarrensShared.IsSpellCard
                }
            });
            Reg(71656, "WC_040e", card => BarrensShared.ConfigureEnchant(card, Effects.AddCost(2)));

            // [WC_701] Felrattler (3/2) — Rush. Deathrattle: Deal 1 damage to all enemy minions.
            register(63407, "WC_701", Felrattler.Configure);

            // ================================================================ Druid
            // [BAR_533] Thorngrowth Sentries (2) — Summon two 1/2 Turtles with Taunt.
            Reg(63021, "BAR_533", card => card.Power = new Power { PowerTask = ComplexTask.Repeat(new SummonTask("BAR_533t"), 2) });
            Reg(63026, "BAR_533t");

            // [BAR_534] Pride's Fury (4) — Give your minions +1/+3.
            Reg(63027, "BAR_534", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_534e", EntityType.MINIONS) });
            Reg(63028, "BAR_534e", card => BarrensShared.ConfigureEnchant(card, Effects.Attack_N(1), Effects.Health_N(3)));

            // [BAR_535] Thickhide Kodo (3/5) — Taunt. Deathrattle: Gain 5 Armor.
            Reg(63029, "BAR_535", card => card.Power = new Power { DeathrattleTask = new ArmorTask(5) });

            // [BAR_537] Razormane Battleguard (2/3) — The first Taunt minion you play each turn costs (2) less.
            Reg(63033, "BAR_537", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.TAUNT] > 0 &&
                        !p.Controller.CardsPlayedThisTurn.Any(h => h.Type == CardType.MINION && h[GameTag.TAUNT] > 0))
                }
            });
            Reg(63037, "BAR_537e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [BAR_538] Druid of the Plains (7/6) — Rush. Frenzy: Transform into a 6/7 Kodo with Taunt.
            Reg(63038, "BAR_538", card => FrenzyRules.Register(card, DruidOfThePlainsFrenzy));
            Reg(63039, "BAR_538t");

            // [BAR_539] Celestial Alignment (8) — Set your Mana Crystals to 0. Set the Cost of cards in your hand and deck to (1).
            Reg(63040, "BAR_539", card => card.Power = new Power { PowerTask = new CustomTask(CelestialAlignment) });
            Reg(63041, "BAR_539e", card => BarrensShared.ConfigureEnchant(card, Effects.SetCost(1)));

            // [BAR_540] Plaguemaw the Rotting (3/4) — After a friendly minion with Taunt dies, summon a new copy of it without Taunt.
            Reg(63042, "BAR_540", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = new SelfCondition(p => p is Minion m && m.HasTaunt),
                    SingleTask = new CustomTask(PlaguemawTrigger)
                }
            });

            // [BAR_549] Mark of the Spikeshell (2) — Give a minion +2/+2. If it has Taunt, add a copy of it to your hand.
            Reg(63114, "BAR_549", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(MarkOfTheSpikeshell) };
            });
            Reg(63115, "BAR_549e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));

            // [BAR_720] Guff Runetotem (2/4) — After you cast a Nature spell, give another friendly minion +2/+2.
            Reg(63227, "BAR_720", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = BarrensShared.IsNatureSpell,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.GiveAll(g, s,
                            BarrensShared.PickRandomInteractable(g, c.BoardZone.Interactable.Where(m => m.Id != s.Id), 1),
                            "BAR_720e"))
                }
            });
            Reg(63228, "BAR_720e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));

            // [WC_004] Fangbound Druid (4/3) — Taunt. Deathrattle: Reduce the Cost of a Beast in your hand by (2).
            Reg(63329, "WC_004", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    BuffRandomInHand(g, c, s, p => p.Card.IsRace(Race.BEAST), "WC_004t"))
            });
            Reg(63330, "WC_004t", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [WC_006] Lady Anacondra (3/7) — Your Nature spells cost (2) less.
            Reg(63332, "WC_006", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = BarrensShared.IsNatureSpell
                }
            });
            Reg(63428, "WC_006e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [WC_036] Deviate Dreadfang (4/9) — After you cast a Nature spell, summon a 4/2 Viper with Rush.
            Reg(63502, "WC_036", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = BarrensShared.IsNatureSpell,
                    SingleTask = new SummonTask("WC_036t1")
                }
            });
            Reg(63503, "WC_036t1");

            // ================================================================ Hunter
            // [BAR_030] Pack Kodo (3/3) — Battlecry: Discover a Beast, Secret, or weapon.
            Reg(62750, "BAR_030", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("barrens/BAR_030/v1",
                    new DiscoverThenContinueTask(DiscoverPackKodo),
                    new CustomTask(AddDiscoveredToHand))
            });

            // [BAR_031] Sunscale Raptor (1/3) — Frenzy: Shuffle a Sunscale Raptor into your deck with permanent +2/+1.
            Reg(62811, "BAR_031", card => FrenzyRules.Register(card, SunscaleRaptorFrenzy));

            // [BAR_032] Piercing Shot (4) — Deal $6 damage to a minion. Excess damage hits the enemy hero.
            Reg(62812, "BAR_032", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m)
                            BarrensShared.DamageWithExcess((IPlayable)s, m, 6, c.Opponent.Hero, spellDmg: true);
                    })
                };
            });

            // [BAR_033] Prospector's Caravan (1/3) — At the start of your turn, give all minions in your hand +1/+1.
            Reg(62813, "BAR_033", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.GiveAll(g, s, c.HandZone.Where(BarrensShared.IsMinionCard), "BAR_033e"))
                }
            });
            Reg(65147, "BAR_033e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_035] Kolkar Pack Runner (2/3) — After you cast a spell, summon a 1/1 Hyena with Rush.
            Reg(63007, "BAR_035", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new SummonTask("BAR_035t")
                }
            });

            // [BAR_037] Warsong Wrangler (3/4) — Battlecry: Discover a Beast from your deck. Give all copies of it +2/+1 (wherever they are).
            Reg(63088, "BAR_037", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("barrens/BAR_037/v1",
                    new DiscoverThenContinueTask(DiscoverBeastFromDeck),
                    new CustomTask(WarsongWranglerFinish))
            });
            Reg(63460, "BAR_037e", card => BarrensShared.ConfigureEnchant(card, Effects.Attack_N(2), Effects.Health_N(1)));

            // [BAR_038] Tavish Stormpike (2/5) — After a friendly Beast attacks, summon a Beast from your deck that costs (1) less.
            Reg(63010, "BAR_038", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                    SingleTask = new CustomTask(TavishTrigger)
                }
            });

            // [BAR_551] Barak Kodobane (3/5) — Battlecry: Draw a 1, 2, and 3-Cost spell.
            Reg(63461, "BAR_551", card => card.Power = new Power { PowerTask = new CustomTask(BarakKodobane) });

            // [BAR_801] Wound Prey (1) — Deal $1 damage. Summon a 1/1 Hyena with Rush.
            register(63195, "BAR_801", WoundPrey.Configure);

            // [WC_007] Serpentbloom (0) — Give a friendly Beast Poisonous.
            Reg(63334, "WC_007", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("WC_007e", EntityType.TARGET) };
            });
            Reg(63692, "WC_007e", card => BarrensShared.ConfigureEnchant(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));

            // [WC_008] Sin'dorei Scentfinder (1/6) — Frenzy: Summon four 1/1 Hyenas with Rush.
            Reg(63335, "WC_008", card => FrenzyRules.Register(card, ScentfinderFrenzy));

            // [WC_037] Venomstrike Bow (1/2) — Poisonous.
            Reg(63632, "WC_037");

            // ================================================================ Mage
            // [BAR_541] Runed Orb (2) — Deal $2 damage. Discover a spell. (Matches CORE_BAR_541 pool & filter!)
            Reg(63056, "BAR_541", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/BAR_541/v1",
                        new DamageTask(2, EntityType.TARGET, spellDmg: true),
                        new DiscoverThenContinueTask(CoreCostPools.Spell(), recipeDbfId: RunedOrb.DbfId),
                        new CustomTask(AddDiscoveredToHand))
                };
            });

            // [BAR_542] Refreshing Spring Water (5) — Draw 2 cards. Refresh 2 Mana Crystals for each spell drawn.
            Reg(63057, "BAR_542", card => card.Power = new Power { PowerTask = new CustomTask(RefreshingSpringWater) });

            // [BAR_544] Reckless Apprentice (3/5) — Battlecry: Fire your Hero Power at all enemies.
            Reg(63059, "BAR_544", card => card.Power = new Power { PowerTask = new CustomTask(RecklessApprentice) });

            // [BAR_545] Arcane Luminary (4/3) — Cards that didn't start in your deck cost (2) less (but not less than 1).
            Reg(63060, "BAR_545", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Cost.Effect(EffectOperator.SUB_TO_ONE, 2))
                {
                    Condition = new SelfCondition(p => p.Game.HistoryFacts.Query.KnownOrigin(p.Id, p.Controller.Id) == false)
                }
            });
            Reg(63061, "BAR_545e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [BAR_546] Wildfire (1) — Your Hero Power deals 1 more damage this game.
            Reg(63062, "BAR_546", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_546e", EntityType.HERO) });
            Reg(63063, "BAR_546e", card => BarrensShared.ConfigureEnchant(card, new Effect(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 1)));
            Reg(85108, "BAR_546e2", card => BarrensShared.ConfigureEnchant(card, new Effect(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 1)));

            // [BAR_547] Mordresh Fire Eye (8/8) — Battlecry: If you've dealt 10 damage with your Hero Power this game, deal 10 damage to all enemies.
            Reg(63064, "BAR_547", card =>
            {
                card.PoweredUpWhen(MordreshReady);
                card.Power = new Power
                {
                    PowerTask = BarrensShared.If((g, c, s) => c.NumHeroPowerDamageThisGame >= 10,
                        new DamageTask(10, EntityType.ENEMIES))
                };
            });

            // [BAR_748] Varden Dawngrasp (3/3) — Battlecry: Freeze all enemy minions. If any are already Frozen, deal 4 damage to them instead.
            Reg(63261, "BAR_748", card => card.Power = new Power { PowerTask = new CustomTask(VardenDawngrasp) });

            // [BAR_812] Oasis Ally (3) — Secret: When a friendly minion is attacked, summon a 3/6 Water Elemental.
            register(63553, "BAR_812", OasisAlly.Configure);

            // [BAR_888] Rimetongue (3/4) — After you cast a Frost spell, summon a 1/1 Elemental that Freezes.
            Reg(63112, "BAR_888", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = BarrensShared.IsFrostSpell,
                    SingleTask = new SummonTask("BAR_888t")
                }
            });
            Reg(63631, "BAR_888t");

            // [WC_041] Shattering Blast (3) — Destroy all Frozen minions.
            Reg(63515, "WC_041", card => card.Power = new Power { PowerTask = new CustomTask(ShatteringBlast) });

            // [WC_805] Frostweave Dungeoneer (2/3) — Battlecry: Draw a spell. If it's a Frost spell, summon two 1/1 Elementals that Freeze.
            Reg(63058, "WC_805", card => card.Power = new Power { PowerTask = new CustomTask(FrostweaveDungeoneer) });

            // [WC_806] Floecaster (5/5) — Costs (2) less for each Frozen enemy.
            Reg(63520, "WC_806", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 2 * (
                    p.Controller.Opponent.BoardZone.CountInteractable(m => m.IsFrozen) +
                    (p.Controller.Opponent.Hero.IsFrozen ? 1 : 0)))
            });
        }

        private static bool MordreshReady(IPlayable source) =>
            source?.Controller != null && source.Controller.NumHeroPowerDamageThisGame >= 10;

        private static void DruidOfThePlainsFrenzy(Game g, Controller c, Minion me, int dealt) =>
            Generic.TransformBlock(c, Cards.FromId("BAR_538t"), me);

        private static void SunscaleRaptorFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            int nextBonus = me[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            var raptor = (Minion)Entity.FromCard(c, Cards.FromId("BAR_031"), new EntityData
            {
                [GameTag.CREATOR] = me.Id,
                [GameTag.DISPLAYED_CREATOR] = me.Id
            });
            raptor[GameTag.ATK] = me.Card.ATK + nextBonus * 2;
            raptor[GameTag.HEALTH] = me.Card.Health + nextBonus * 1;
            raptor[GameTag.TAG_SCRIPT_DATA_NUM_1] = nextBonus;
            Generic.ShuffleIntoDeck(c, me, raptor);
        }

        private static void ScentfinderFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            for (int i = 0; i < 4 && !c.BoardZone.IsFull; i++)
                BarrensShared.SummonId(g, c, me, "BAR_035t", me.ZonePosition + 1);
        }

        private static void CelestialAlignment(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            c.BaseMana = 0;
            c.UsedMana = 0;
            c.TemporaryMana = 0;
            BarrensShared.GiveAll(g, s, c.HandZone.Concat(c.DeckZone), "BAR_539e");
        }

        private static void PlaguemawTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable dead = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (dead == null || c.BoardZone.IsFull) return;
            var copy = BarrensShared.SummonCard(g, c, s, dead.Card);
            if (copy != null && copy.Zone == c.BoardZone)
                copy.HasTaunt = false;
        }

        private static void MarkOfTheSpikeshell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion m)) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_549e"), (IPlayable)s, m);
            if (m.HasTaunt)
                BarrensShared.AddCardToHand(c, s, m.Card);
        }

        private static void BuffRandomInHand(Game g, Controller c, IEntity s, Func<IPlayable, bool> predicate, string enchantId)
        {
            var pool = c.HandZone.Where(predicate).ToArray();
            if (pool.Length == 0) return;
            var chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), (IPlayable)s, chosen);
        }

        private static Card[] DiscoverPackKodo(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var filter = OfflinePoolFilter.Union(
                OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.BEAST, scope: Loader.DatedRules.MatchScope),
                OfflinePoolFilter.Discover(type: CardType.SPELL, keyword: GameTag.SECRET, scope: Loader.DatedRules.MatchScope),
                OfflinePoolFilter.Discover(type: CardType.WEAPON, scope: Loader.DatedRules.MatchScope));
            return BarrensShared.DiscoverPoolOffers(g, c, s, filter, 3, PoolDestination.Hand);
        }

        private static Card[] DiscoverBeastFromDeck(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var beasts = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.BEAST))
                .GroupBy(p => p.Card.Identity)
                .Select(grp => grp.First().Card)
                .ToList();
            return BarrensShared.PickDistinct(g, beasts, 3);
        }

        private static void WarsongWranglerFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.FirstOrDefault();
            stack.Playables.Clear();
            if (chosen == null) return;
            var inDeck = c.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
            if (inDeck != null)
                Generic.Draw(c, inDeck);
            BarrensShared.GiveAll(g, s,
                c.HandZone.Concat(c.DeckZone).Concat(c.BoardZone.Interactable).Where(p => p.Card.IsSameCardAs(chosen.Card)),
                "BAR_037e");
        }

        private static void AddDiscoveredToHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var chosen in stack.Playables.ToArray())
            {
                Generic.RemoveFromZone(c, chosen);
                Generic.AddHandPhase(c, chosen);
            }
            stack.Playables.Clear();
        }

        private static void TavishTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(g.CurrentEventData?.EventSource is IPlayable attacker)) return;
            int targetCost = attacker.Cost - 1;
            if (targetCost < 0) return;
            BarrensShared.RecruitMatching(g, c, s, p => p.Card.IsRace(Race.BEAST) && p.Cost == targetCost, 1);
        }

        private static void BarakKodobane(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int cost = 1; cost <= 3; cost++)
            {
                int k = cost;
                BarrensShared.DrawMatching(g, c, p => p is Spell && p.Cost == k);
            }
        }

        private static void RefreshingSpringWater(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                var drawn = Generic.Draw(c);
                if (drawn is Spell)
                    c.UsedMana = Math.Max(0, c.UsedMana - 2);
            }
        }

        private static void RecklessApprentice(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hp = c.Hero.HeroPower;
            var effect = hp?.Card.Power?.PowerTask;
            if (effect == null) return;
            bool targeted = hp.Card.RequiresTarget ||
                            (hp.Card.PlayRequirements?.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE) == true);
            if (targeted)
            {
                var enemies = new List<ICharacter>();
                if (!c.Opponent.Hero.IsDead) enemies.Add(c.Opponent.Hero);
                foreach (var m in c.Opponent.BoardZone.Interactable)
                    if (!m.IsDead && !m.ToBeDestroyed) enemies.Add(m);
                foreach (var enemy in enemies)
                    effect.Process(g, c, hp, (IPlayable)enemy);
            }
            else
            {
                effect.Process(g, c, hp, null);
            }
        }

        private static void VardenDawngrasp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var targets = c.Opponent.BoardZone.Interactable.ToList();
            var alreadyFrozen = targets.Where(m => m.IsFrozen).ToList();
            foreach (var m in targets.Where(x => !x.IsFrozen))
                m.IsFrozen = true;
            BarrensShared.DamageWave((IPlayable)s, alreadyFrozen, 4, false);
        }

        private static void ShatteringBlast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                         .Where(x => x.IsFrozen).ToList())
                m.Destroy();
        }

        private static void FrostweaveDungeoneer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = BarrensShared.DrawMatching(g, c, p => p is Spell);
            if (drawn is Spell && drawn.Card[GameTag.SPELL_SCHOOL] == BarrensShared.SchoolFrost)
            {
                BarrensShared.SummonId(g, c, s, "BAR_888t");
                BarrensShared.SummonId(g, c, s, "BAR_888t");
            }
        }
    }
}
