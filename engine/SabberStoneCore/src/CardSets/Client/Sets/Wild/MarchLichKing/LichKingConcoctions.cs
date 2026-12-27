using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class MarchLichKingRemainingCards
    {
        private static void Concoctions(Action<int,string,Action<Card>> r)
        {
            var generation = new CustomTask((g,c,s,t,k)=>Give(c,s,Pick(g,ConcoctionRules.Ingredients.Select(Cards.FromId))));
            R(r,86112,"RLK_568",card=>Power(card,generation));
            R(r,86111,"RLK_569",card=>{
                var offer=new DiscoverThenContinueTask((g,c,s,k)=>
                    DiscoverTask.GetChoices(new[]{ConcoctionRules.Ingredients.Select(Cards.FromId).ToArray()},3,g.Random),
                    DiscoverRealRules.PrepareDiscover);
                var collect=new CustomTask((g,c,s,t,k)=>{var chosen=k.Playables?.LastOrDefault();if(chosen!=null){Generic.RemoveFromZone(c,chosen);Generic.AddHandPhase(c,chosen);}});
                Power(card,new DecisionSpellTask("client/RLK_569/v1",offer,collect,offer,collect));
            });
            R(r,86109,"RLK_570",card=>Power(card,Grant("RLK_570e4",EntityType.CONTROLLER)));
            R(r,90529,"RLK_570e4",card=>card.Power=new Power{
                Aura=new Aura(AuraType.HAND,Effects.SetCost(0)){Condition=new SelfCondition(p=>ConcoctionRules.IsPotion(p.Card))},
                Trigger=new Trigger(TriggerType.PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,Condition=new SelfCondition(p=>ConcoctionRules.IsPotion(p.Card)),SingleTask=RemoveEnchantmentTask.Task}
            });
            R(r,86119,"RLK_571",card=>Triggered(card,TriggerType.TURN_END,TriggerSource.FRIENDLY,generation));
            R(r,86120,"RLK_572",card=>Triggered(card,TriggerType.DEATH,TriggerSource.ALL_MINIONS_EXCEPT_SELF,generation));

            ISimpleTask summon=new CustomTask((g,c,s,t,k)=>{var pick=Pick(g,Cards.RandomPool(g,PoolDestination.Summon,s,c).All.Where(x=>x.Type==CardType.MINION&&x.Cost==3));if(pick!=null)new SummonTask(pick.Id).Process(g,c,s,t,k);});
            ISimpleTask destroy=new CustomTask((g,c,s,t,k)=>{var pick=Pick(g,c.Opponent.BoardZone.Interactable.Where(Alive));if(pick!=null)pick.Destroy();});
            ISimpleTask damage=Dmg(3,EntityType.TARGET,true);
            ISimpleTask hazy=new CustomTask((g,c,s,t,k)=>{
                var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(x=>x.Class!=CardClass.NEUTRAL&&x.Class!=c.HeroClass);
                var gained=Give(c,s,Pick(g,pool));if(gained!=null)Buff(g,s,gained,"RLK_570e3");
            });
            ISimpleTask draw=new DrawTask(2);
            R(r,86211,"RLK_570e3",card=>Enchant(card,Effects.ReduceCost(3)));

            void Potion(int dbf,string id,bool targeted,params ISimpleTask[] tasks)=>R(r,dbf,id,card=>{
                if(targeted)Target(card);
                Power(card,tasks.Length==1?tasks[0]:ComplexTask.Create(tasks));
            });
            Potion(86115,"RLK_570t1",false,summon);
            Potion(86117,"RLK_570t2",false,destroy);
            Potion(86156,"RLK_570t3",true,damage);
            Potion(86157,"RLK_570t4",false,hazy);
            Potion(86162,"RLK_570t5",false,draw);
            // Preserve printed order for each actual mixture, including the draw-first recipes.
            Potion(88178,"RLK_570t1t4",false,summon,summon);
            Potion(86173,"RLK_570t1t2",false,summon,destroy);
            Potion(86174,"RLK_570t1t3",true,damage,summon);
            Potion(86172,"RLK_570t1t1",false,summon,hazy);
            Potion(86158,"RLK_570tt1",false,draw,summon);
            Potion(88179,"RLK_570t2t2",false,destroy,destroy);
            Potion(86182,"RLK_570t2t1",true,damage,destroy);
            Potion(86179,"RLK_570t4t1",false,hazy,destroy);
            Potion(86161,"RLK_570tt4",false,draw,destroy);
            Potion(88177,"RLK_570t3t",true,damage,damage);
            Potion(86180,"RLK_570t4t2",true,damage,hazy);
            Potion(86159,"RLK_570tt2",true,damage,draw);
            Potion(88180,"RLK_570t4t3",false,hazy,hazy);
            Potion(86160,"RLK_570tt3",false,draw,hazy);
            Potion(88181,"RLK_570tt5",false,new DrawTask(4));
        }
    }
}
