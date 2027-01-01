using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using System.Linq;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class GladesongSiren
    {
        internal const int DbfId = 117563;
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.PoweredUpWhen(HolyAndShadowThisTurn);
            card.ConsumesHistory = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET, new SelfCondition(HolyAndShadowThisTurn)) };
        }

        private static bool HolyAndShadowThisTurn(IPlayable source)
        {
            if (Loader.DatedRules.SirenCountsPlays)
                return SpellPlayHistory.PlayedSchoolThisTurn(source.Controller, 5)
                    && SpellPlayHistory.PlayedSchoolThisTurn(source.Controller, 6);
            var history = source.Game.HistoryFacts.Query;
            var casts = history.PlayerCastsThisTurn(source.Controller.Id).Where(f => f.EntityId != source.Id).ToArray();
            return casts.Any(f => f.SpellSchool == 5) && casts.Any(f => f.SpellSchool == 6);
        }
    }
}
