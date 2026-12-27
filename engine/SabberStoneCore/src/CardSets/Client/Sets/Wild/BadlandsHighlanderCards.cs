using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Identity;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsHighlanderCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure(card);
            });
            Add(99961,"WW_010",card=>card.Power.PowerTask=ComplexTask.Conditional(
                new SelfCondition(LegacyPoweredUpRules.StartedWithoutDuplicates),new WeaponTask("WW_010t")));
            Add(109363,"WW_010hexfrog",card=>{});
            Add(103489,"WW_010t",card=>card.Power.Trigger=new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource=TriggerSource.HERO,
                SingleTask=new CustomTask((g,c,s,t,k)=>
                {
                    int size=Math.Max(1,s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1]=size+1;s[GameTag.TAG_SCRIPT_DATA_NUM_2]=size+1;
                    if(c.BoardZone.IsFull)return;
                    var frog=(Minion)Entity.FromCard(c,Cards.FromId("WW_010hexfrog"));
                    frog.AttackDamage=size;frog.BaseHealth=size;
                    Generic.SummonBlock(g,frog,-1,s);
                })
            });
            Add(102741,"DEEP_037",card=>card.Power.PowerTask=new DecisionBattlecryTask("wild/DEEP_037/v1",
                new DiscoverThenContinueTask((g,c,s,k)=>
                {
                    if(!c.StartedWithoutDuplicates)return Array.Empty<Card>();
                    var list=Cards.RandomPool(g,PoolDestination.Hand,s,c).ClassAndNeutral(c.HeroClass)
                        .Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.ELEMENTAL)).Distinct(CardIdentity.Comparer).ToList();
                    var picks=DiscoverRealRules.Take(list,3,g).ToArray();
                    if(picks.Length>1)g.OnRandomHappened(true);
                    k.Number=picks.Length>0?picks[0].AssetId:0;
                    k.Number1=picks.Length>1?picks[1].AssetId:0;
                    k.Number2=picks.Length>2?picks[2].AssetId:0;
                    return picks;
                },markDiscover:true),
                new CustomTask((g,c,s,t,k)=>
                {
                    var chosen=k.Playables?.LastOrDefault();
                    if(chosen==null)return;
                    new SummonTask(SummonSide.DEFAULT,chosen.Card).Process(g,c,s,t,k);
                    foreach(int id in new[]{k.Number,k.Number1,k.Number2})
                        if(id!=0 && !Cards.FromAssetId(id).IsSameCardAs(chosen.Card) && !c.HandZone.IsFull)
                            Generic.DrawCard(c,Cards.FromAssetId(id));
                })));
        }
    }
}
