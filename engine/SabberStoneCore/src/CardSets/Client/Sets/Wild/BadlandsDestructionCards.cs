using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    internal static class BadlandsDestructionCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
                configure(card);
            });

            Add(102251, "DEEP_012e", card => card.Power.Enchant =
                new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true });
            Add(102250, "DEEP_012", card =>
            {
                card.Power.PowerTask = new CustomTask((g,c,s,t,k) => WeaponBorrowRules.Borrow((IPlayable)s));
                card.Power.DeathrattleTask = new CustomTask((g,c,s,t,k) => WeaponBorrowRules.Return(s));
            });

            // Played, discarded or destroyed: use one effect recipe and native offboard destruction.
            Add(102903, "WW_441", card =>
            {
                card.Power.PowerTask = new DrawTask(2);
                card.Power.Trigger = Discard(new DrawTask(2));
            });
            Add(100963, "WW_044t", card =>
            {
                card.Power.PowerTask = new CustomTask(Barrel);
                card.Power.Trigger = Discard(new CustomTask(Barrel));
            });

            Add(101269, "WW_041", card =>
            {
                var bottom = new CustomTask(PutSludgeAtBottom);
                card.Power.PowerTask = bottom;
                card.Power.DeathrattleTask = bottom;
            });
            Add(101272, "WW_044", card =>
                card.Power.DeathrattleTask = new AddCardTo("WW_044t", EntityType.HAND));
            Add(101271, "WW_043", card => card.Power.Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = ComplexTask.Create(new AddCardTo("WW_044t", EntityType.HAND),
                    new CustomTask(PutSludgeAtBottom))
            });
            Add(101270, "WW_042", card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g,c,s,t,k) => BadlandsDestructionRules.DestroyBottom(c, 3))
            });

            Add(102443, "DEEP_031", card =>
            {
                card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq,int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power.PowerTask = ComplexTask.Create(new DamageTask(6, EntityType.TARGET, true),
                    new CustomTask((g,c,s,t,k) =>
                    {
                        var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c).All
                            .Where(x => x.Type == CardType.MINION && x.Cost == 6).ToArray();
                        if (pool.Length != 0 && !c.BoardZone.IsFull)
                        {
                            if (pool.Length > 1) g.OnRandomHappened(true);
                            new SummonTask(SummonSide.DEFAULT, pool[g.Random.Next(pool.Length)]).Process(g,c,s,t,k);
                        }
                    }),
                    new CustomTask((g,c,s,t,k) => BadlandsDestructionRules.DestroyBottom(c, 6)));
            });

            Add(102144, "WW_091", card =>
            {
                card.Power.Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    { Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 7) };
                card.Power.PowerTask = new AddCardTo("WW_044t", EntityType.HAND, 2);
            });
        }

        private static Trigger Discard(ISimpleTask task) => new Trigger(TriggerType.DISCARD)
            { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.SELF, SingleTask = task };

        private static void PutSludgeAtBottom(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            if (owner.DeckZone.IsFull) return;
            var spell = Entity.FromCard(owner, Cards.FromId("WW_044t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.InsertIntoDeck(owner, spell, 0);
        }

        private static void Barrel(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            var enemies = owner.Opponent.BoardZone.Interactable.Where(m => !m.IsDead)
                .Cast<ICharacter>().Append(owner.Opponent.Hero).ToArray();
            int lowest = enemies.Min(enemy => enemy.Health);
            var ties = enemies.Where(enemy => enemy.Health == lowest).ToArray();
            if (ties.Length > 1) game.OnRandomHappened(true);
            new DamageTask(4, EntityType.TARGET, true).Process(game, owner, source, ties[game.Random.Next(ties.Length)], stack);
        }
    }
}
