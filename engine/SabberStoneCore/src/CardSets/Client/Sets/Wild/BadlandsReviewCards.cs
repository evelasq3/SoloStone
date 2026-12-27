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
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsReviewCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
                configure?.Invoke(card);
            });

            // Stargazing: mark the actual drawn spell, not its card definition. Native RepeatRules
            // finishes suspended choices before beginning the repeated cast.
            Add(102915, "WW_425e", card => card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1);
            Add(101874, "WW_425", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = new EffectContext(g, c.Id, s.Id).DrawWhere(x => x is Spell
                    && x.Card[GameTag.SPELL_SCHOOL] == 1 && !x.Card.IsSameCardAs(s.Card));
                if (drawn is Spell && drawn.Zone == c.HandZone && drawn.Card[GameTag.SPELL_SCHOOL] == 1
                    && !drawn.Card.IsSameCardAs(s.Card))
                    RepeatRules.Mark(drawn, (IPlayable)s, "WW_425e");
            }));

            // Shadow Word: Steal moves an existing enemy minion, never manufactures a replacement.
            Add(104537, "DEEP_021", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is Minion minion) Generic.ReturnToOtherHand(c, minion, s);
                });
            });

            // Gaslight Gatekeeper: capacity check occurs before removing a held card.
            Add(102170, "WW_398", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                int moved = 0;
                foreach (var held in c.HandZone.ToArray())
                {
                    if (c.DeckZone.IsFull) break;
                    c.HandZone.Remove(held);
                    foreach (var enchantment in held.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>())
                        enchantment.Remove();
                    held.Reset();
                    if (Generic.ShuffleIntoDeck(c, s, held)) moved++;
                }
                if (moved == 0) return;
                c.DeckZone.Shuffle();
                new DrawTask(moved).Process(g, c, s, t, stack);
            }));

            // Therazane: a real variable stat enchantment, no reflection-based ABI calls.
            Add(104574, "DEEP_036e", card => card.Power.Enchant =
                new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true });
            Add(104573, "DEEP_036", card => card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var minion in c.HandZone.Concat(c.DeckZone).OfType<Minion>()
                    .Where(m => m.Card.IsRace(Race.ELEMENTAL)).ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DEEP_036e"), (IPlayable)s, minion,
                        num1: minion.AttackDamage, num2: minion.BaseHealth);
            }));

            // Lay Down the Law: the normal stat setter happens even when Quickdraw is stale.
            Add(104990, "WW_365e", card => card.Power.Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)));
            Add(101142, "WW_365", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(QuickdrawRules.Active);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is not Minion minion) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WW_365e"), (IPlayable)s, minion);
                    minion.Damage = 0;
                    if (QuickdrawRules.Played((IPlayable)s))
                        new DamageTask(1, EntityType.TARGET, true).Process(g, c, s, minion, stack);
                });
            });

            Add(102162, "DEEP_006"); // Stone Drake: printed keywords.
            Add(101461, "WW_376");  // Cactus Rager: printed Poisonous.
            Add(101966, "WW_391", card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
                { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new DrawTask() });
            Add(102172, "DEEP_008", card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
                { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(new ArmorTask(2), new DrawTask()) });
            Add(102435, "DEEP_030", card =>
            {
                var effect = ComplexTask.Create(new DrawTask(), new DamageTask(2, EntityType.HERO));
                card.Power.PowerTask = effect;
                card.Power.DeathrattleTask = effect;
            });
        }
    }
}
