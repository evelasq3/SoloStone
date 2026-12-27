using System;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    public static class DeathrattleRules
    {
        internal static bool IsMultiplier(GameTag tag) => tag == GameTag.EXTRA_DEATHRATTLES_BASE
            || tag == GameTag.EXTRA_MINION_DEATHRATTLES_BASE || tag == GameTag.EXTRA_DEATHRATTLES_ADDITIONAL;
        internal static int AuraValue(Controller owner, GameTag tag)
        {
            int value = owner.Game.Auras?.OfType<Aura>().Sum(a => a.DeathrattleValue(owner,tag)) ?? 0;
            return tag == GameTag.EXTRA_DEATHRATTLES_ADDITIONAL ? value : Math.Min(1,Math.Max(0,value));
        }
        private static bool Suppressed(Controller side) =>
            side.BoardZone.AnyInteractable(m => !m.IsDead && !m.IsSilenced && m.Card.Id == "YOP_012");

        public static int Repeats(Controller owner, IEntity source, bool granted = false) =>
            Suppressed(owner) || Suppressed(owner.Opponent) ? 0 : (granted && source is Minion troll && !troll.IsSilenced && troll.Card.Id == "RLK_912" ? 2 : 1) * (1
            + (owner[GameTag.EXTRA_DEATHRATTLES_BASE] > 0
                || source is Minion && owner[GameTag.EXTRA_MINION_DEATHRATTLES_BASE] > 0 ? 1 : 0)
            + Math.Max(0, owner[GameTag.EXTRA_DEATHRATTLES_ADDITIONAL]));
    }
}
