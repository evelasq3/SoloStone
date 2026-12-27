using System;
using System.Linq;
using System.Collections.Generic;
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

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansDruidPaladin
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg=null)=>register(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg?.Invoke(card);});
            void Play(int dbf,string id,ISimpleTask effect)=>Add(dbf,id,card=>card.Power=new Power{PowerTask=effect});
            void Choose(int dbf,string id,string a,string b)=>Add(dbf,id,card=>{card.Entourage=new[]{a,b};card.Power=new Power();});
            Choose(98017,"TTN_926","TTN_926a","TTN_926b");
            Play(98360,"TTN_926a",new SummonTask("TTN_950t2",3));
            Play(98362,"TTN_926b",new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.BoardZone.Interactable.Where(p=>Treant(p.Card)).ToArray())
                    new TransformTask("TTN_903t4",EntityType.TARGET,clearNativeKeywords:true).Process(g,c,s,m,stack);
            }));
            Add(98087,"TTN_927",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0}});
                card.SourceTargetingPredicate=(s,m)=>Treant(m.Card);
                card.Power=new Power{PowerTask=new TransformTask("TTN_903t4",EntityType.TARGET,clearNativeKeywords:true)};
            });
            Add(97627,"TTN_930",card=>{
                card.HandProgress=new HandProgressDefinition("TTN_930t",3,HandProgressMode.OwnerTurnEnds);
                card.Power=new Power{PowerTask=ComplexTask.Create(new DrawTask(),new ArmorTask(5))};
            });
            Play(97628,"TTN_930t",ComplexTask.Create(new DrawTask(2),new ArmorTask(10)));
            Add(97584,"TTN_950",card=>{
                card.HandProgress=new HandProgressDefinition("TTN_950t3",2,HandProgressMode.OwnerTurnEnds);
                card.Power=new Power{PowerTask=new SummonTask("TTN_950t",2)};
            });
            Add(97585,"TTN_950t");
            Play(100985,"TTN_950t3",new SummonTask("TTN_950t2",2));
            Play(97649,"TTN_951",new CustomTask((g,c,s,t,stack)=>DrawChoose(g,c,s,stack,false)));
            Play(98335,"TTN_951t",new CustomTask((g,c,s,t,stack)=>DrawChoose(g,c,s,stack,true)));
            Add(98265,"TTN_954",card=>{
                card.ConsumesHistory=true;card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Summons()
                    .Count(f=>f.ControllerId==p.Controller.Id&&f.DefinitionKnown&&Treant(f.Definition.ReadDefinition()))),
                    PowerTask=new AddEnchantmentTask("TTN_954e",EntityType.MINIONS)};
            });
            Add(101091,"TTN_954e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(2))});
            Choose(97629,"TTN_940","TTN_940a","TTN_940b");
            Play(98375,"TTN_940a",new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.BoardZone.Interactable.Where(p=>p.Id!=s.Id).ToArray())
                    if(!c.BoardZone.IsFull)Generic.Copy(c,s,m,Zone.PLAY,preserveBoardMinionState:true);
            }));
            Play(98376,"TTN_940b",new CustomTask((g,c,s,t,stack)=>{
                foreach(var held in c.HandZone.ToArray())if(!c.HandZone.IsFull)Generic.Copy(c,s,held,Zone.HAND);
            }));
            Add(98056,"TTN_854",card=>AuraSpellRules.Declare(card,2,aura:new Aura(AuraType.HAND,"TTN_854e"){Condition=SelfCondition.IsRace(Race.MECHANICAL)}));
            Add(100983,"TTN_854e",card=>card.Power=new Power{Enchant=new Enchant(Effects.ReduceCost(1))});
            Add(96917,"TTN_908",card=>{
                AuraSpellRules.Declare(card,3);
                card.Power.Trigger=new MultiTrigger(card.Power.Trigger,new Trigger(TriggerType.ATTACK){
                    TriggerSource=TriggerSource.FRIENDLY,Condition=SelfCondition.IsMinion,SingleTask=new AddEnchantmentTask("TTN_908e2",EntityType.EVENT_SOURCE)});
            });
            Add(96919,"TTN_908e2",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(1))});
            Add(101660,"YOG_401",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_START){RemoveAfterTriggered=true,SingleTask=new DrawTask(3)}});
        }
        private static bool Treant(Card card)=>card[(GameTag)2831]==1;
        private static void DrawChoose(Game game,Controller c,IEntity s,TaskStack stack,bool both)
        {
            var drawn=new SabberStoneCore.EffectSystem.EffectContext(game,c.Id,s.Id,stack:stack).DrawWhere(p=>p.Card.ChooseOne);
            if(both&&drawn!=null&&drawn.Zone==c.HandZone)drawn[GameTag.CHOOSE_BOTH]=1;
        }
    }
}
