using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>Native non-collectible first-wave Excavate treasures. Rock already belongs to Rockskipper.</summary>
    internal static class BadlandsExcavateCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbf, string id, Action<Card> configure = null) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
            void Power(int dbf, string id, ISimpleTask task, params PlayReq[] targets) => Register(dbf, id, card =>
            {
                card.Power = new Power { PowerTask = task };
                if (targets.Length != 0) card.SetPlayRequirements(targets.ToDictionary(req => req, _ => 0));
            });
            void Enchant(int dbf, string id, params IEffect[] effects) => Register(dbf, id,
                card => card.Power = new Power { Enchant = new Enchant(effects) });

            Power(98739, "WW_001t2", ComplexTask.Create(new HealTask(3, EntityType.TARGET), new DrawTask()),
                PlayReq.REQ_TARGET_TO_PLAY);
            Power(98740, "WW_001t3", DiscoverCost("WW_001t3", 2));
            Register(98741, "WW_001t4");
            Power(98859, "WW_001t18", new AddCardTo("GAME_005", EntityType.HAND, 2));
            Power(104576, "DEEP_999t1", new CustomTask((g, c, s, t, stack) =>
            {
                Buff(g, s, t, "DEEP_999t1e");
                ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 2, true).Process(g, c, s, t, stack);
            }), PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_FRIENDLY_TARGET, PlayReq.REQ_MINION_TARGET);
            Enchant(104577, "DEEP_999t1e", Effects.Attack_N(2), Effects.Health_N(2));

            Power(98742, "WW_001t5", ComplexTask.Create(
                new DamageTask(3, EntityType.TARGET, true), new DamageTask(3, EntityType.OP_HERO, true)),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
            Power(98747, "WW_001t7", new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m && m.Zone == m.Controller.BoardZone && !m.IsDead)
                    Generic.ReturnToHandBlock(m.Controller, m);
            }), PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_ENEMY_TARGET, PlayReq.REQ_MINION_TARGET);
            Power(98748, "WW_001t8", new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m)
                    foreach (var ally in new[] { m }.Concat(m.GetAdjacentMinions()).Where(a => !a.Untouchable && !a.IsDead))
                        Buff(g, s, ally, "WW_001t8e");
            }), PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
            Enchant(98860, "WW_001t8e", Effects.Attack_N(1), Effects.Health_N(2));
            Power(98749, "WW_001t9", DiscoverCost("WW_001t9", 3));
            Register(98744, "WW_001t16", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.IsFull) return;
                    var candidates = Cards.RandomPool(g, PoolDestination.Summon, s, c).All
                        .Where(x => x.Type == CardType.MINION && x.Cost == 2).ToArray();
                    if (candidates.Length == 0) return;
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    new SummonTask(SummonSide.DEATHRATTLE, candidates[g.Random.Next(candidates.Length)])
                        .Process(g, c, s, t, stack);
                })
            });
            Register(104578, "DEEP_999t2", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DamageTask(2, EntityType.ENEMIES)
                }
            });

            Register(98755, "WW_001t11", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = ComplexTask.Create(new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion m) { Buff(g, s, m, "WW_001t11e"); m.Damage = 0; }
                        }))
                }
            });
            Enchant(98758, "WW_001t11e", Effects.SetAttack(6), Effects.SetMaxHealth(7));
            Power(98759, "WW_001t12", new DamageTask(3, EntityType.ENEMIES, true));
            Register(98760, "WW_001t13");
            Power(98761, "WW_001t14", DiscoverCost("WW_001t14", 5));
            Enchant(99205, "WW_001t14e", Effects.SetCost(0));
            Register(98857, "WW_001t17");
            Power(104579, "DEEP_999t3", new DecisionSpellTask("wild/DEEP_999t3/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var offers = Offers(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.IsRace(Race.ELEMENTAL));
                    // Offer definitions are part of the suspended recipe stack, not global state.
                    stack.Number = offers.ElementAtOrDefault(0)?.AssetId ?? 0;
                    stack.Number1 = offers.ElementAtOrDefault(1)?.AssetId ?? 0;
                    stack.Number2 = offers.ElementAtOrDefault(2)?.AssetId ?? 0;
                    return offers;
                }, MarkDiscover),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = stack.Playables.SingleOrDefault();
                    if (chosen == null) return;
                    var offers = new[] { stack.Number, stack.Number1, stack.Number2 };
                    if (!c.BoardZone.IsFull)
                        new SummonTask(SummonSide.DEFAULT, chosen.Card).Process(g, c, s, t, stack);
                    foreach (int dbf in offers)
                        if (dbf != 0 && !Cards.FromAssetId(dbf).IsSameCardAs(chosen.Card))
                            Add(g, c, s, Cards.FromAssetId(dbf));
                })));

            // Class reward scripts. Hawk uses the native Titan corpus; integrate only with the Titan wave.
            Power(102067, "WW_001t23", new CustomTask((g, c, s, t, stack) =>
            {
                var candidates = Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(x => x.Type == CardType.SPELL).ToArray();
                for (int i = 0; i < 4 && candidates.Length > 0 && !c.HandZone.IsFull; i++)
                {
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    var spell = Add(g, c, s, candidates[g.Random.Next(candidates.Length)]);
                    if (spell != null)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WW_001t23e"), (IPlayable)s, spell,
                            num1: Math.Min(ExcavateRules.Count(c), Math.Max(0, spell.Cost - 1)));
                }
            }));
            Register(109378, "WW_001t23e", card => card.Power = new Power
                { Enchant = new Enchant(Effects.ReduceCost(0)) { UseScriptTag = true } });

            Power(102027, "WW_001t24", new CustomTask((g,c,s,t,stack) =>
            {
                // Retail explicitly generates a Titan despite the general Titan random-pool ban.
                var titansQuery = Cards.All.Where(x => x.Collectible && x.Implemented && x.Type == CardType.MINION && !x.Id.StartsWith("CORE_") && x[(GameTag)2772] > 0);
                if (Loader.CampaignFormats.Past is { } fmt)
                    titansQuery = titansQuery.Where(x => fmt.WildNoBanIdentities.Contains(x.Identity));
                var titans = titansQuery.OrderBy(x=>x.AssetId).ToArray();
                if (titans.Length == 0)
                    throw new InvalidOperationException("Azerite Hawk requires the native TITANS card wave.");
                var titan = Add(g,c,s,titans[titans.Length==1?0:g.Random.Next(titans.Length)]);
                if (titans.Length>1) g.OnRandomHappened(true);
                if (titan!=null) new ApplyEffectTask(EntityType.TARGET,Effects.SetCost(1)).Process(g,c,s,titan,stack);
            }));
            Power(102068, "WW_001t25", new CustomTask((g, c, s, t, stack) =>
            {
                int amount = HealthLossRules.StealAmount(c.Opponent.Hero, 10);
                if (amount <= 0) return;
                Generic.AddEnchantmentBlock(g, Cards.FromId("WW_001t25e"), (IPlayable)s, c.Opponent.Hero, num1: amount);
                HealthLossRules.MarkIfDepleted(c.Opponent.Hero);
                Generic.AddEnchantmentBlock(g, Cards.FromId("WW_001t25e2"), (IPlayable)s, c.Hero, num1: amount);
            }));
            Register(104995, "WW_001t25e", card => card.Power = new Power
                { Enchant = new Enchant(Health.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true } });
            Register(105093, "WW_001t25e2", card => card.Power = new Power
                { Enchant = new Enchant(Health.Effect(EffectOperator.ADD, 0)) { UseScriptTag = true } });

            Power(102069, "WW_001t26", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.BoardZone.IsFull) return;
                var dead = c.GraveyardZone.OfType<Minion>().Where(x => x.ToBeDestroyed).ToArray();
                if (dead.Length == 0) return;
                int highest = dead.Max(x => x.Card.Cost);
                var pool = dead.Where(x => x.Card.Cost == highest).ToArray();
                if (pool.Length > 1) g.OnRandomHappened(true);
                var raised = (Minion)Entity.FromCard(c, pool[g.Random.Next(pool.Length)].Card);
                Buff(g, s, raised, "WW_001t26e");
                Generic.SummonBlock(g, raised, -1, s);
            }));
            Enchant(109436, "WW_001t26e", Effects.Attack_N(2), Effects.Health_N(2),
                new Effect(GameTag.REBORN, EffectOperator.SET, 1), Effects.Lifesteal);

            Power(104581, "DEEP_999t4", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>())
                    .Concat(c.BoardZone.Interactable).Where(x => x.Id != s.Id && !x.IsDead).ToArray())
                    Buff(g, s, m, "DEEP_999t4e");
            }));
            Enchant(104582, "DEEP_999t4e", Effects.Attack_N(3), Effects.Health_N(3));

            Power(104584, "DEEP_999t5", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in c.BoardZone.Interactable.Where(x => x.Id != s.Id && !x.IsDead).ToArray())
                    Transform(g, c, s, m, true);
                foreach (var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>()).ToArray())
                    Transform(g, c, s, m, true);
            }));
            Register(109427, "DEEP_999t5e", card => card.Power = new Power
                { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });

            Power(102039, "WW_001t27", new DecisionBattlecryTask("wild/WW_001t27/v1",
                new DiscoverThenContinueTask((g, c, s, stack) => Offers(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 8), MarkDiscover),
                new CustomTask((g, c, s, t, stack) => SummonChosen(g, c, s, t, stack)),
                new DiscoverThenContinueTask((g, c, s, stack) => Offers(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 8), MarkDiscover),
                new CustomTask((g, c, s, t, stack) => SummonChosen(g, c, s, t, stack))));
        }

        private static void Transform(Game g, Controller c, IEntity source, Minion m, bool keepCost)
        {
            int original = m.Cost;
            int targetCost = m.Card.Cost + 3;
            var candidates = Cards.RandomPool(g, PoolDestination.Transform, source, c).All
                .Where(x => x.Type == CardType.MINION && x.Cost == targetCost).ToArray();
            if (candidates.Length == 0) return;
            if (candidates.Length > 1) g.OnRandomHappened(true);
            var changed = Generic.ChangeEntityBlock(c, m, candidates[g.Random.Next(candidates.Length)], true);
            if (keepCost && changed != null)
                Generic.AddEnchantmentBlock(g, Cards.FromId("DEEP_999t5e"), (IPlayable)source, changed, num1: original);
        }

        private static ISimpleTask DiscoverCost(string id, int cost) => new DecisionSpellTask("wild/" + id + "/v1",
            new DiscoverThenContinueTask((g, c, s, stack) => Offers(g, c, s, PoolDestination.Hand, x => x.Cost == cost), MarkDiscover),
            new CustomTask((g, c, s, t, stack) =>
            {
                var card = stack.Playables.SingleOrDefault();
                if (card == null) return;
                Generic.RemoveFromZone(c, card);
                // The shared Azerite Glow is the zero-cost enchantment for all three tiers.
                Buff(g, s, card, "WW_001t14e");
                Generic.AddHandPhase(c, card);
            }));

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            if (source.Controller.Choice.HistoryDiscoverId == 0)
                source.Game.Facts.MarkDiscover(source.Controller);
        }

        private static Card[] Offers(Game g, Controller c, IEntity source, PoolDestination destination, Func<Card, bool> filter)
        {
            var candidates = Cards.RandomPool(g, destination, source, c).ClassAndNeutral(c.HeroClass).Where(filter).ToList();
            if (candidates.Count > 3) g.OnRandomHappened(true);
            var offers = new List<Card>();
            while (offers.Count < 3 && candidates.Count != 0)
            {
                int index = g.Random.Next(candidates.Count);
                offers.Add(candidates[index]); candidates.RemoveAt(index);
            }
            return offers.ToArray();
        }

        private static IPlayable Add(Game g, Controller c, IEntity s, Card card)
        {
            if (c.HandZone.IsFull) return null;
            var p = Entity.FromCard(c, card);
            p[GameTag.DISPLAYED_CREATOR] = s.Id;
            return Generic.AddHandPhase(c, p) ? p : null;
        }

        private static void Buff(Game g, IEntity s, IEntity target, string enchant)
        {
            if (target != null) Generic.AddEnchantmentBlock(g, Cards.FromId(enchant), (IPlayable)s, target);
        }

        private static void SummonChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.SingleOrDefault();
            if (chosen != null && !c.BoardZone.IsFull)
                new SummonTask(SummonSide.DEFAULT, chosen.Card).Process(g, c, s, t, stack);
        }
    }
}
