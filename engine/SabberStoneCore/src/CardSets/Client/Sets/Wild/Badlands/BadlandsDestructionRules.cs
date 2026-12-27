using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace SabberStoneCore.Actions
{
    internal static class BadlandsDestructionRules
    {
        internal static bool Handles(IPlayable card) => card.Card.Id is "WW_044t" or "WW_441";

        /// <summary>Destruction of a card outside the board is not discard or a paid cast.</summary>
        internal static void Resolve(IPlayable card)
        {
            var game = card.Game;
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Enqueue(card.Card.Power.PowerTask, card.Controller, card, null);
                game.ProcessTasks();
                game.DeathProcessingAndAuraUpdate();
            }
            finally { game.TaskQueue.EndEvent(); }
        }

        /// <summary>Resolve only targets that remain in the zone the effect committed to.</summary>
        internal static bool DestroyInZone(IPlayable victim, IZone committedZone)
        {
            if (victim == null || victim.Zone != committedZone || committedZone == null) return false;
            if (committedZone == victim.Controller.BoardZone)
            {
                victim.Destroy();
                return true;
            }
            if (committedZone != victim.Controller.HandZone && committedZone != victim.Controller.DeckZone)
                return false;
            if (!DrawReplacementRules.DestroyOffboard(victim))
                victim.Controller.GraveyardZone.Add(committedZone.Remove(victim));
            return true;
        }

        internal static void DestroyBottom(Controller owner, int count)
        {
            var zone = owner.DeckZone;
            foreach (var victim in zone.Take(count).ToArray())
                DestroyInZone(victim, zone);
        }

        internal static bool HasFelLifesteal(IPlayable spell)
            => spell.Card[GameTag.SPELL_SCHOOL] == 7 && spell.Controller.BoardZone.AnyInteractable(
                m => m.Card.Id == "WW_091" && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed);
    }
}
