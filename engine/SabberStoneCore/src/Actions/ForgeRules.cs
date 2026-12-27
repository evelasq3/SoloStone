using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Post-action reactions use the native completed, paid Forge, not a play or draw hook.</summary>
    internal static class ForgeRules
    {
        internal static void AfterForge(Controller owner,IPlayable forged)
        {
            var game=owner.Game;
            foreach(var maker in owner.BoardZone.Interactable.Where(m=>m.Card.Id=="TTN_729" && !m.IsSilenced && !m.IsDead).OrderBy(m=>m.OrderOfPlay).ToArray())
            {
                if(maker.Zone!=owner.BoardZone || maker.IsDead || maker.IsSilenced || forged.Zone!=owner.HandZone) continue;
                if(owner.HandZone.IsFull) break;
                if(game.History)game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER,maker.Id,"",0,0,triggerKeyword:(int)GameTag.TRIGGER_VISUAL));
                Generic.Copy(owner,maker,forged,Zone.HAND);
                if(game.History)game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }
    }
}
