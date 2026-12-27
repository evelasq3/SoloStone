using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansConductivity
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            register(101097,"YOG_522",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power{PowerTask=new AddEnchantmentTask("YOG_522e",EntityType.CONTROLLER)};
            });
            register(101098,"YOG_522e",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=RemoveEnchantmentTask.Task}};
            });
        }
    }
}
