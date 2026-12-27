using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // Native ForgeCardTask validates the published FORGES_INTO identity and removes the Choose One drawback.
    internal static class BadlandsGuardianCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Reg(int dbf,string id,Power power=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
            });
            Reg(102427,"DEEP_027");
            Reg(102431,"DEEP_027t");
            Reg(102428,"DEEP_027a",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                for(int i=0;i<2&&c.HandZone.Count>0;i++){
                    if(c.HandZone.Count>1)g.OnRandomHappened(true);
                    Generic.DiscardBlock(c,c.HandZone.ElementAt(g.Random.Next(c.HandZone.Count)));
                }
            })});
            Reg(102430,"DEEP_027b",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(c.BaseMana>0)Generic.ChangeManaCrystal(c,-1,false);
            })});
        }
    }
}
