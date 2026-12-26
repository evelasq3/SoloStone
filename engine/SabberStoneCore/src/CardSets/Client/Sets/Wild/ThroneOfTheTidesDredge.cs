using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class ThroneOfTheTidesDredge
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(75070, "TID_703", ToppleTheIdol);
            register(75631, "TID_714", IgneousLavagorger);
        }

        internal static void ToppleTheIdol(Card card)
        {
            Mark(card);
            card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/TID_703/v1",
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop(),
                    new CustomTask((game, controller, source, target, stack) =>
                    {
                        IPlayable chosen = Chosen(game, stack);
                        if (chosen == null) return;
                        Generic.RevealCardBlock((IPlayable)source, chosen);
                        new DamageTask(Math.Max(0, chosen.Cost), EntityType.ALLMINIONS, true)
                            .Process(game, controller, source, target, new TaskStack());
                    }))
            };
        }

        internal static void IgneousLavagorger(Card card)
        {
            Mark(card);
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/TID_714/v1",
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop(),
                    new CustomTask((game, controller, source, target, stack) =>
                    {
                        IPlayable chosen = Chosen(game, stack);
                        if (chosen != null)
                            controller.Hero.GainArmor((IPlayable)source, Math.Max(0, chosen.Cost));
                    }))
            };
        }

        private static void Mark(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        private static IPlayable Chosen(Game game, TaskStack stack)
        {
            IPlayable offer = stack?.Playables?.LastOrDefault();
            return offer != null
                && game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out IPlayable chosen)
                ? chosen
                : null;
        }
    }
}
