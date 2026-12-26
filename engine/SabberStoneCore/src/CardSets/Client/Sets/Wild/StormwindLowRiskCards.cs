using System;
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class StormwindLowRiskCards
    {
        internal static readonly string[] CollectibleIds =
        {
            "SW_055", "SW_067", "SW_093", "SW_094", "SW_107", "SW_442"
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
                });
            }

            Register(64703, "SW_055");

            Register(64715, "SW_067", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Taunt(EntityType.TARGET)
                };
            });

            Register(64975, "SW_093", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("SW_093e", EntityType.HERO)
                };
            });
            Register(64976, "SW_093e", card =>
            {
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true }
                };
            });

            Register(65656, "SW_094", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new ArmorTask(8)
                };
            });

            Register(64423, "SW_107", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DamageTask(3, EntityType.ALLMINIONS, true)
                };
            });

            Register(64392, "SW_442", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0
                });
                card.Power = new Power
                {
                    PowerTask = new DamageTask(4, EntityType.TARGET, true)
                };
            });
        }
    }
}
