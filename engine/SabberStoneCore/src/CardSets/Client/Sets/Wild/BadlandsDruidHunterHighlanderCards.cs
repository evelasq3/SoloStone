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
    internal static class BadlandsDruidHunterHighlanderCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Reg(int dbf,string id,Power power=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
            });
            Reg(100180,"WW_815",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(!c.StartedWithoutDuplicates||s is not Minion body||body.IsDead)return;
                Generic.AddEnchantmentBlock(g,Cards.FromId("WW_815e"),body,body);
                var enemies=c.Opponent.BoardZone.Interactable.Cast<ICharacter>().Concat(new[]{(ICharacter)c.Opponent.Hero}).ToArray();
                foreach(var victim in enemies){
                    if(body.IsDead||body.Zone!=c.BoardZone||g.State==State.COMPLETE)break;
                    if(victim.IsDead||victim is Minion m&&m.Zone!=c.Opponent.BoardZone)continue;
                    BlackTemple.BlackTempleCards.ForceAttack(g,body,victim);
                    g.DeathProcessingAndAuraUpdate();
                }
            })});
            Reg(103446,"WW_815e",new Power{Enchant=new Enchant(GameTag.IMMUNE,EffectOperator.SET,1){IsOneTurnEffect=true}});
            Reg(101055,"WW_824",new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(c.StartedWithoutDuplicates)new SummonTask("WW_824t").Process(g,c,s,t,k);
            })});
            Reg(101056,"WW_824t");
            Reg(109375,"WW_824e",new Power{Enchant=new Enchant(Effects.ReduceCost(4))});
            StartOfTurnDecisionRules.Register("WW_824t",StateTaskList.Suspendable("wild/WW_824t/v1",
                new DiscoverThenContinueTask((g,c,s,k)=>{
                    var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).ClassAndNeutral(c.HeroClass).Where(x=>x.IsRace(Race.DRAGON)).ToList();
                    var result=new System.Collections.Generic.List<Card>();if(pool.Count>3)g.OnRandomHappened(true);
                    while(result.Count<3&&pool.Count>0){int i=g.Random.Next(pool.Count);result.Add(pool[i]);pool.RemoveAt(i);}
                    return result.ToArray();
                },(source,offer)=>{if(source.Controller.Choice.HistoryDiscoverId==0)source.Game.Facts.MarkDiscover(source.Controller);}),
                new CustomTask((g,c,s,t,k)=>{
                    var chosen=k.Playables.SingleOrDefault();if(chosen==null)return;
                    Generic.RemoveFromZone(c,chosen);
                    if(Generic.AddHandPhase(c,chosen))Generic.AddEnchantmentBlock(g,Cards.FromId("WW_824e"),(IPlayable)s,chosen);
                })));
        }
    }
}
