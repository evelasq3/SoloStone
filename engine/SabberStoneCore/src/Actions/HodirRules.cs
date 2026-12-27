using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Hodir's next three paid minion plays set stats before board entry, summon reactions and Battlecry.</summary>
    internal static class HodirRules
    {
        internal static void BeforeMinionPlay(Controller owner, Minion incoming)
        {
            var effect=owner.AppliedEnchantments?.FirstOrDefault(e=>e.Card.Id=="TTN_752e");
            if(effect==null)return;
            int count=effect[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if(count<=0)return;
            Generic.AddEnchantmentBlock(owner.Game,Cards.FromId("TTN_752e1"),effect,incoming);
            effect[GameTag.TAG_SCRIPT_DATA_NUM_1]=count-1;
            if(count==1)effect.Remove();
        }
    }
}
