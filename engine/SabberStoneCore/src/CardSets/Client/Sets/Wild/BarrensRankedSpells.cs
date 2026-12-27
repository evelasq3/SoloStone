using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Forged in the Barrens (BAR, set 1525) Ranked spells: ten collectible spells, one per class, that upgrade
    /// in the owner's hand and deck at 5 and 10 maximum Mana Crystals.
    /// </summary>
    internal static class BarrensRankedSpells
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // Tokens
            Register(65328, "BAR_034t3");
            Register(65329, "BAR_034t4");
            Register(65330, "BAR_034t5");
            Register(63194, "BAR_914t3");

            // Enchantments
            Register(63636, "BAR_536e", card => Enchant(card, Effects.ReduceCost(1)));
            Register(63637, "BAR_536te", card => Enchant(card, Effects.ReduceCost(2)));
            Register(63638, "BAR_536t2e", card => Enchant(card, Effects.ReduceCost(3)));
            Register(63610, "BAR_842e", card => Enchant(card, Effects.AttackHealth_N(1)));
            Register(63611, "BAR_842e2", card => Enchant(card, Effects.AttackHealth_N(2)));
            Register(63612, "BAR_842e3", card => Enchant(card, Effects.AttackHealth_N(3)));
            Register(63299, "BAR_880e", card => Enchant(card, Effects.Attack_N(3)));
            Register(63685, "BAR_891e", card => OneTurnEnchant(card, Effects.Attack_N(2)));
            Register(63686, "BAR_891e2", card => OneTurnEnchant(card, Effects.Attack_N(3)));
            Register(63687, "BAR_891e3", card => OneTurnEnchant(card, Effects.Attack_N(4)));

            // Hunter: Tame Beast
            Register(63002, "BAR_034", card => Spell(card, new SummonTask("BAR_034t3")));
            Register(63003, "BAR_034t", card => Spell(card, new SummonTask("BAR_034t4")));
            Register(63004, "BAR_034t2", card => Spell(card, new SummonTask("BAR_034t5")));

            // Shaman: Chain Lightning
            Register(63065, "BAR_044", card => TargetedSpell(card,
                new CustomTask((g, c, s, t, stack) => ChainLightning(g, c, s, t, stack, 2)),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            Register(63066, "BAR_044t", card => TargetedSpell(card,
                new CustomTask((g, c, s, t, stack) => ChainLightning(g, c, s, t, stack, 3)),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            Register(63067, "BAR_044t2", card => TargetedSpell(card,
                new CustomTask((g, c, s, t, stack) => ChainLightning(g, c, s, t, stack, 4)),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Mage: Flurry
            Register(62804, "BAR_305", card => Spell(card, FreezeRandomEnemies(1)));
            Register(62805, "BAR_305t", card => Spell(card, FreezeRandomEnemies(2)));
            Register(62806, "BAR_305t2", card => Spell(card, FreezeRandomEnemies(3)));

            // Priest: Condemn
            Register(62878, "BAR_314", card => Spell(card, new DamageTask(1, EntityType.OP_MINIONS, true)));
            Register(62883, "BAR_314t", card => Spell(card, new DamageTask(2, EntityType.OP_MINIONS, true)));
            Register(62884, "BAR_314t2", card => Spell(card, new DamageTask(3, EntityType.OP_MINIONS, true)));

            // Rogue: Wicked Stab
            Register(62890, "BAR_319", card => TargetedSpell(card,
                new DamageTask(2, EntityType.TARGET, true), PlayReq.REQ_TARGET_TO_PLAY));
            Register(62897, "BAR_319t", card => TargetedSpell(card,
                new DamageTask(4, EntityType.TARGET, true), PlayReq.REQ_TARGET_TO_PLAY));
            Register(62898, "BAR_319t2", card => TargetedSpell(card,
                new DamageTask(6, EntityType.TARGET, true), PlayReq.REQ_TARGET_TO_PLAY));

            // Druid: Living Seed
            Register(63030, "BAR_536", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => DrawBeast(g, c, s, "BAR_536e"))));
            Register(63031, "BAR_536t", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => DrawBeast(g, c, s, "BAR_536te"))));
            Register(63032, "BAR_536t2", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => DrawBeast(g, c, s, "BAR_536t2e"))));

            // Warrior: Conditioning
            Register(63128, "BAR_842", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => BuffHandMinions(g, c, s, "BAR_842e"))));
            Register(63608, "BAR_842t", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => BuffHandMinions(g, c, s, "BAR_842e2"))));
            Register(63609, "BAR_842t2", card => Spell(card,
                new CustomTask((g, c, s, t, stack) => BuffHandMinions(g, c, s, "BAR_842e3"))));

            // Paladin: Conviction
            Register(62947, "BAR_880", card => Spell(card, BuffRandomFriendlyMinions(1)));
            Register(62948, "BAR_880t", card => Spell(card, BuffRandomFriendlyMinions(2)));
            Register(62949, "BAR_880t2", card => Spell(card, BuffRandomFriendlyMinions(3)));

            // Demon Hunter: Fury
            Register(63682, "BAR_891", card => Spell(card, new AddEnchantmentTask("BAR_891e", EntityType.HERO)));
            Register(63683, "BAR_891t", card => Spell(card, new AddEnchantmentTask("BAR_891e2", EntityType.HERO)));
            Register(63684, "BAR_891t2", card => Spell(card, new AddEnchantmentTask("BAR_891e3", EntityType.HERO)));

            // Warlock: Imp Swarm
            Register(63220, "BAR_914", card => Spell(card, new SummonTask("BAR_914t3")));
            Register(63221, "BAR_914t", card => Spell(card, new SummonTask("BAR_914t3", 2)));
            Register(63222, "BAR_914t2", card => Spell(card, new SummonTask("BAR_914t3", 3)));

            RankedSpellRules.Register("BAR_034", "BAR_034t", "BAR_034t2");
            RankedSpellRules.Register("BAR_044", "BAR_044t", "BAR_044t2");
            RankedSpellRules.Register("BAR_305", "BAR_305t", "BAR_305t2");
            RankedSpellRules.Register("BAR_314", "BAR_314t", "BAR_314t2");
            RankedSpellRules.Register("BAR_319", "BAR_319t", "BAR_319t2");
            RankedSpellRules.Register("BAR_536", "BAR_536t", "BAR_536t2");
            RankedSpellRules.Register("BAR_842", "BAR_842t", "BAR_842t2");
            RankedSpellRules.Register("BAR_880", "BAR_880t", "BAR_880t2");
            RankedSpellRules.Register("BAR_891", "BAR_891t", "BAR_891t2");
            RankedSpellRules.Register("BAR_914", "BAR_914t", "BAR_914t2");
        }

        private static void Enchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) };

        private static void OneTurnEnchant(Card card, IEffect effect) =>
            card.Power = new Power { Enchant = new Enchant(effect) { IsOneTurnEffect = true } };

        private static void Spell(Card card, ISimpleTask task) =>
            card.Power = new Power { PowerTask = task };

        private static void TargetedSpell(Card card, ISimpleTask task, params PlayReq[] requirements)
        {
            card.SetPlayRequirements(requirements.ToDictionary(req => req, _ => 0));
            Spell(card, task);
        }

        private static ISimpleTask FreezeRandomEnemies(int amount) =>
            new CustomTask((game, controller, source, target, stack) =>
            {
                var pool = controller.Opponent.BoardZone.Interactable
                    .Where(m => !m.IsDead && !m.IsFrozen)
                    .ToList();
                if (pool.Count == 0) return;

                int count = Math.Min(amount, pool.Count);
                bool random = pool.Count > count;
                var picked = new List<IPlayable>(count);
                if (!random)
                {
                    picked.AddRange(pool);
                }
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        int index = game.Random.Next(pool.Count);
                        picked.Add(pool[index]);
                        pool.RemoveAt(index);
                    }
                    game.OnRandomHappened(true);
                }
                if (game.History) game.PowerHistory.SelectTargets(picked);
                ComplexTask.Freeze(EntityType.STACK).Process(game, controller, source, target,
                    new TaskStack { Playables = picked });
            });

        private static ISimpleTask BuffRandomFriendlyMinions(int amount) =>
            ComplexTask.Create(new RandomTask(amount, EntityType.MINIONS),
                new AddEnchantmentTask("BAR_880e", EntityType.STACK));

        private static void ChainLightning(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack, int damage)
        {
            if (!(target is Minion targetMinion) || targetMinion.Zone != targetMinion.Controller.BoardZone) return;

            var neighbors = targetMinion.GetAdjacentMinions().Where(m => !m.IsDead).ToArray();
            var hit = new List<IPlayable> { targetMinion };
            if (neighbors.Length != 0)
            {
                var adjacent = neighbors.Length == 1 ? neighbors[0] : neighbors[game.Random.Next(neighbors.Length)];
                if (neighbors.Length > 1) game.OnRandomHappened(true);
                hit.Add(adjacent);
                if (game.History) game.PowerHistory.SelectTargets(hit);
            }

            new DamageTask(damage, EntityType.STACK, true).Process(game, controller, source, target,
                new TaskStack { Playables = hit });
        }

        private static void DrawBeast(Game game, Controller controller, IEntity source, string enchantId)
        {
            var beasts = controller.DeckZone.Where(p => p.Card.IsRace(Race.BEAST)).ToArray();
            if (beasts.Length == 0) return;

            var chosen = beasts.Length == 1 ? beasts[0] : beasts[game.Random.Next(beasts.Length)];
            if (beasts.Length > 1) game.OnRandomHappened(true);
            if (game.History) game.PowerHistory.SelectTargets(new IPlayable[] { chosen });

            var drawn = Generic.Draw(controller, chosen);
            if (drawn is Minion && drawn.Card.IsRace(Race.BEAST) && drawn.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId(enchantId), (IPlayable)source, drawn);
        }

        private static void BuffHandMinions(Game game, Controller controller, IEntity source, string enchantId)
        {
            var enchant = Cards.FromId(enchantId);
            var minions = controller.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
            for (int i = 0; i < minions.Length; i++)
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, minions[i]);
        }
    }
}
