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
        private static void ComplexRemaining(Action<int,string,Action<Card>> r)
        {
            R(r,84229,"RLK_912");
            LichKingGuessRules.Register();
            R(r,87285,"NX2_044",card=>Power(card,new DecisionBattlecryTask("client/NX2_044/v1",
                new DiscoverThenContinueTask(LichKingGuessRules.Offer,DiscoverRealRules.PrepareDiscover),new CustomTask(LichKingGuessRules.Pick))));
            void Stitched(Card card,bool infused){
                if(!infused)card.HandProgress=new HandProgressDefinition("NX2_005t",card[GameTag.TAG_SCRIPT_DATA_NUM_1],HandProgressMode.OwnerDeaths);
                card.PoweredUpWhen(GlowStitched);
                card.Power=new Power{ComboTask=Grant("NX2_005e",EntityType.SOURCE)};
                ManathirstRules.Declare(card,Grant("NX2_005e2",EntityType.SOURCE));
            }
            R(r,86483,"NX2_005",card=>Stitched(card,false));
            R(r,86486,"NX2_005t",card=>Stitched(card,true));
            R(r,86484,"NX2_005e",card=>Enchant(card,Effects.Attack_N(2),Effects.Health_N(2)));
            R(r,86485,"NX2_005e2",card=>Enchant(card,Effects.Attack_N(4),Effects.Health_N(4)));
            void SetPolarity(Game g,Controller c,IEntity s,bool flip){
                if(!Alive(s as Minion))return;
                var minion=(Minion)s;
                var old=minion.AppliedEnchantments?.FirstOrDefault(e=>e.Card.Id=="NX2_033e"||e.Card.Id=="NX2_033e2");
                if(old!=null&&!flip)return;
                string next=old?.Card.Id=="NX2_033e"?"NX2_033e2":"NX2_033e";
                old?.Remove();
                Buff(g,s,minion,next);
            }
            R(r,86722,"NX2_033",card=>card.Power=new Power{
                Trigger=new MultiTrigger(
                    new Trigger(TriggerType.AFTER_SUMMON){TriggerSource=TriggerSource.SELF,SingleTask=new CustomTask((g,c,s,t,k)=>SetPolarity(g,c,s,false))},
                    new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.ALL,EitherTurn=true,SingleTask=new CustomTask((g,c,s,t,k)=>SetPolarity(g,c,s,true))})
            });
            R(r,86723,"NX2_033e",card=>card.Power=new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){Condition=new SelfCondition(p=>p.Card.Cost%2==1)}});
            R(r,86724,"NX2_033e2",card=>card.Power=new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){Condition=new SelfCondition(p=>p.Card.Cost%2==0)}});
            var taunt=new DiscoverThenContinueTask((g,c,s,k)=>{
                var candidates=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(x=>x.Type==CardType.MINION&&x[GameTag.TAUNT]>0).ToArray();
                return DiscoverTask.GetChoices(new[]{candidates},3,g.Random);
            },DiscoverRealRules.PrepareDiscover);
            var track=new CustomTask((g,c,s,t,k)=>{
                var chosen=k.Playables?.LastOrDefault();
                if(chosen==null||c.HandZone.IsFull)return;
                Generic.RemoveFromZone(c,chosen);
                if(Generic.AddHandPhase(c,chosen)){
                    Generic.AddEnchantmentBlock(g,Cards.FromId("NX2_029e"),(IPlayable)s,c,num1:chosen.Id);
                }
            });
            var training=StateTaskList.Suspendable("client/NX2_029/repeat/v1",taunt,track);
            R(r,86693,"NX2_029",card=>Power(card,new DecisionSpellTask("client/NX2_029/v1",taunt,track)));
            R(r,86694,"NX2_029e",card=>card.Power=new Power{Trigger=new MultiTrigger(
                new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=RemoveEnchantmentTask.Task},
                new Trigger(TriggerType.AFTER_PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if(t?.Id!=s[GameTag.TAG_SCRIPT_DATA_NUM_1])return;
                    ((Enchantment)s).Remove();
                    training.Process(g,c,s,t,k);
                })}
            )});

            R(r,86557,"RLK_218",card=>{
                card.Tags[GameTag.SPELLPOWER]=2;
                Power(card,Grant("RLK_218e3",EntityType.CONTROLLER));
            });
            R(r,99174,"RLK_218e3",card=>Triggered(card,TriggerType.TURN_END,TriggerSource.FRIENDLY,RemoveEnchantmentTask.Task));
            R(r,86504,"NX2_008",card=>{
                Target(card,true);
                var offer=new DiscoverThenContinueTask((g,c,s,k)=>{
                    var victim=g.IdEntityDic.TryGetValue(((IPlayable)s).CardTarget,out var v)?v:null;
                    if(!Alive(victim as Minion))return Array.Empty<Card>();
                    var candidates=Cards.RandomPool(g,PoolDestination.Transform,s,c).All
                        .Where(x=>x.Type==CardType.MINION&&x.Cost==victim.Card.Cost+1).ToArray();
                    return DiscoverTask.GetChoices(new[]{candidates},3,g.Random);
                },DiscoverRealRules.PrepareDiscover);
                Power(card,new DecisionSpellTask("client/NX2_008/v1",offer,new CustomTask((g,c,s,t,k)=>{
                    var chosen=k.Playables?.LastOrDefault();
                    if(chosen!=null&&Alive(t as Minion))Generic.ChangeEntityBlock(t.Controller,t,chosen.Card,true);
                })));
            });
            R(r,86317,"RLK_591",card=>Death(card,new CustomTask((g,c,s,t,k)=>{
                Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_591e"),(IPlayable)s,c,num1:3);
            })));
            R(r,86615,"RLK_591e",card=>card.Power=new Power{
                Aura=new Aura(AuraType.HAND,Effects.SetCost(0)){Restless=true,Condition=new SelfCondition(p=>p.Controller.NumCardsPlayedThisTurn==0)},
                Trigger=new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask((g,c,s,t,k)=>{if(--s[GameTag.TAG_SCRIPT_DATA_NUM_1]<=0)c.Hero.Destroy();})}
            });
            void Phoenix(Card card,string egg)=>Death(card,new CustomTask((g,c,s,t,k)=>{
                if(c.BoardZone.IsFull)return;
                var dormant=(Minion)Entity.FromCard(c,Cards.FromId(egg));
                DormantRules.PrepareConditionalEntry(dormant);
                Generic.SummonEntry(g,dormant,EffectSystem.EffectContext.DeathrattlePosition(c,s),s);
            }));
            void Egg(Card card,string next){
                card.ConsumesHistory=true;
                card.Dormant=new DormantDefinition(0,null,onAwaken:new CustomTask((g,c,s,t,k)=>{
                    Generic.ChangeEntityBlock(c,(IPlayable)s,Cards.FromId(next),true);
                }),awakenCondition:new SelfCondition(p=>p.Game.HistoryFacts.Query.Casts().Any(f=>
                    f.Sequence>DormantRules.SleepCheckpoint(p)&&f.ControllerId==p.Controller.Id&&
                    f.Outcome==HistoryCastOutcome.Completed&&f.DefinitionKnown&&
                    f.Definition.ReadDefinition()[GameTag.SPELL_SCHOOL]==2)));
            }
            R(r,93881,"RLK_604",card=>Phoenix(card,"RLK_604t"));
            R(r,93882,"RLK_604a",card=>Phoenix(card,"RLK_604t2"));
            R(r,93883,"RLK_604b");
            R(r,84295,"RLK_604t",card=>Egg(card,"RLK_604a"));
            R(r,93886,"RLK_604t2",card=>Egg(card,"RLK_604b"));
        }
    }
}
