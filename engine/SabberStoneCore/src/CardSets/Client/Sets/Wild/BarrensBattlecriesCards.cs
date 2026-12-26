using System;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Forged in the Barrens Battlecry cards (engine-only, outside the Standard corpus; Wild admission tracked separately).
    /// </summary>
    internal static class BarrensBattlecriesCards
    {
        private static readonly SelfCondition ControlsOtherFriendlyMurloc =
            new SelfCondition(source => source.Controller.BoardZone.AnyInteractable(minion =>
                minion != source && minion.IsRace(Race.MURLOC)));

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

            Register(62481, "BAR_060", card => card.Power = new Power
            {
                PowerTask = new SummonTask("BAR_060t")
            });
            Register(63189, "BAR_060t");

            Register(62482, "BAR_061", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsWeaponEquiped),
                    new FlagTask(true, new AddEnchantmentTask("BAR_061e", EntityType.WEAPON)))
            });
            Register(63379, "BAR_061e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1))
            });

            Register(62483, "BAR_062", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, ControlsOtherFriendlyMurloc),
                    new FlagTask(true, new AddEnchantmentTask("BAR_062e", EntityType.SOURCE)))
            });
            Register(62579, "BAR_062e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(1))
            });

            Register(63252, "BAR_745", card => card.Power = new Power
            {
                PowerTask = new DamageTask(3, EntityType.HERO)
            });

            Register(63373, "WC_024", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsWeaponEquiped),
                    new FlagTask(true, new AddEnchantmentTask("WC_024e", EntityType.SOURCE)))
            });
            Register(63377, "WC_024e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(1))
            });
        }
    }
}
