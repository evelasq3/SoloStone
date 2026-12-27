using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsDeathKnightWarriorCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Reg(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                if(id is "WW_348" or "WW_358")card.PoweredUpWhen(QuickdrawRules.Active);
                configure(card);
            });
            void Power(int dbf,string id,ISimpleTask task,params PlayReq[] req)=>Reg(dbf,id,card=>{
                card.Power=new Power {PowerTask=task};
                if(req.Length>0)card.SetPlayRequirements(req.ToDictionary(x=>x,_=>0));
            });
            void Enchant(int dbf,string id,params IEffect[] effects)=>Reg(dbf,id,card=>card.Power=new Power {Enchant=new Enchant(effects)});
            Reg(102175,"DEEP_010",card=>{
                card.ConsumesHistory=true;card.PoweredUpWhen(SpellLastTurn);
                card.Power=new Power {Aura=new AdaptiveCostEffect(p=>SpellLastTurn(p)?2:0),PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    for(int i=0;i<3;i++){new DamageTask(1,EntityType.ALLMINIONS,true).Process(g,c,s,t,stack);g.DeathProcessingAndAuraUpdate();}
                })};
            });
            Power(102249,"DEEP_011",new CustomTask((g,c,s,t,stack)=>{
                if(t is not Minion m)return;
                new DamageTask(2,EntityType.TARGET,true).Process(g,c,s,t,stack);
                if(!m.IsDead && m.Zone==m.Controller.BoardZone)Buff(g,s,c.Hero,"DEEP_011e");
            }),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Reg(105125,"DEEP_011e",card=>card.Power=new Power {Enchant=new Enchant(Effects.Attack_N(3)){IsOneTurnEffect=true}});
            Reg(104523,"DEEP_016",card=>card.Power=new Power {Trigger=new Trigger(TriggerType.DEAL_DAMAGE){
                TriggerSource=TriggerSource.HERO,SingleTask=new CustomTask((g,c,s,t,stack)=>{
                    if(g.CurrentEventData?.EventTarget is ICharacter hit && hit!=c.Hero)g.Facts.Freeze(hit,s);
                })
            }});
            Power(102418,"DEEP_017",new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<2&&!c.BoardZone.IsFull;i++){
                    var minion=(Minion)Entity.FromCard(c,Cards.FromId("CS2_101t"));
                    Buff(g,s,minion,"DEEP_017e");
                    Generic.SummonBlock(g,minion,-1,s);
                }
            }));
            Reg(102420,"DEEP_017e",card=>card.Power=new Power {Enchant=new Enchant(),DeathrattleTask=new SummonTask("HERO_11bpt",SummonSide.DEATHRATTLE)});
            Reg(104530,"DEEP_019",card=>card.Power=new Power {LocationActivation=new LocationActivation{
                Target=LocationTargetKind.Minion,RequiresFreeSlot=true,TargetCondition=(c,p)=>p is Minion m&&m.Damage>0,
                Task=ComplexTask.Create(new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN,1,EntityType.SOURCE),
                    new CustomTask((g,c,s,t,stack)=>{
                        if(t is not Minion m||c.BoardZone.IsFull)return;
                        Generic.Copy(c,s,m,Zone.PLAY,initialize:copy=>DormantRules.MarkPending(copy,1,"DEEP_019e"),preserveBoardMinionState:true);
                    }))
            }});
            Enchant(104991,"DEEP_019e");
            Reg(104528,"DEEP_020",card=>{
                card.Power=new Power {PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    if(c.StartedWithoutDuplicates&&c.AppliedEnchantments?.Any(e=>e.Card.Id=="DEEP_020e")!=true)Buff(g,s,c,"DEEP_020e");
                })};
            });
            Reg(104529,"DEEP_020e",card=>card.Power=new Power {Aura=new Aura(AuraType.CONTROLLER,new Effect(GameTag.EXTRA_BATTLECRIES_BASE,EffectOperator.SET,1))});
            Power(100062,"WW_329",new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.HandZone.OfType<Minion>().Where(m=>m.HasTaunt).ToArray())Buff(g,s,m,"WW_329e");
            }));
            Power(100537,"WW_346",new CustomTask((g,c,s,t,stack)=>{
                if(s is Minion m)new DamageTask(m.AttackDamage,EntityType.OP_MINIONS).Process(g,c,s,t,stack);
            }));
            Reg(100539,"WW_347",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.PLAY_MINION){
                TriggerSource=TriggerSource.FRIENDLY,Condition=new SelfCondition(p=>p is Minion m&&m.HasTaunt),
                SingleTask=new AddEnchantmentTask("WW_347e",EntityType.SOURCE)
            }});
            Enchant(104460,"WW_347e",new Effect(GameTag.DURABILITY,EffectOperator.ADD,1));
            Reg(100540,"WW_348",card=>{
                var selector=new SelectorSpec(SelectorSource.CapturedBoard,SelectorSide.Both);
                card.Power=new Power {PowerTask=new DecisionSpellTask("wild/WW_348/v1",
                    CaptureMisfire(),new SelectEntityThenContinueTask(selector),MisfireHit(3),
                    CaptureMisfire(),new SelectEntityThenContinueTask(selector),MisfireHit(2),
                    CaptureMisfire(),new SelectEntityThenContinueTask(selector),MisfireHit(1))};
            });
            Power(100611,"WW_354",new CustomTask((g,c,s,t,stack)=>{
                new DamageTask(CorpseRules.Available(c),EntityType.TARGET,true).Process(g,c,s,t,stack);
            }),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Reg(100619,"WW_357",card=>card.Power=new Power{Trigger=new MultiTrigger(
                new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,stack)=>CorpseRules.Gain(c,5))},
                new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,stack)=>{if(CorpseRules.TrySpend(c,5,s))Buff(g,s,c.Hero,"WW_357e");})}
            )});
            Enchant(116984,"WW_357e",Effects.Health_N(5));
            Reg(100627,"WW_358",card=>card.Power=new Power{PowerTask=new DecisionBattlecryTask("wild/WW_358/v1",
                new DiscoverThenContinueTask((g,c,s,stack)=>{
                    var candidates=Cards.RandomPool(g,PoolDestination.Hand,s,c).ClassAndNeutral(c.HeroClass)
                        .Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.UNDEAD)).ToList();
                    var result=new List<Card>();if(candidates.Count>3)g.OnRandomHappened(true);
                    while(result.Count<3&&candidates.Count>0){int i=g.Random.Next(candidates.Count);result.Add(candidates[i]);candidates.RemoveAt(i);}
                    return result.ToArray();
                },MarkDiscover),
                new CustomTask((g,c,s,t,stack)=>{
                    var chosen=stack.Playables.SingleOrDefault();if(chosen==null)return;
                    Generic.RemoveFromZone(c,chosen);
                    if(Generic.AddHandPhase(c,chosen)&&QuickdrawRules.Played((IPlayable)s))Buff(g,s,chosen,"WW_358e");
                }))});
            Enchant(111091,"WW_358e",Effects.ReduceCost(2));
            Reg(101264,"WW_367",card=>card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>()).Where(m=>m.HasTaunt).ToArray())Buff(g,s,m,"WW_367e");
            })});
            Enchant(103567,"WW_367e",Effects.Attack_N(1),Effects.Health_N(1));
            Power(101265,"WW_368",new SummonTask("WW_368t",4));
            Reg(102105,"WW_368t",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_END){
                TriggerSource=TriggerSource.FRIENDLY,SingleTask=new DestroyTask(EntityType.SOURCE)
            }});
            Reg(101375,"WW_373",card=>{ card.ConsumesHistory=true;card.Power=new Power{
                Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Deaths().Count()),
                DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                    if(c.BoardZone.IsFull)return;
                    var pool=c.Opponent.BoardZone.Interactable.Where(m=>!m.IsDead).ToArray();
                    if(pool.Length==0)return;if(pool.Length>1)g.OnRandomHappened(true);
                    new ControlTask(EntityType.TARGET).Process(g,c,s,pool[g.Random.Next(pool.Length)],stack);
                })
            };});
            Reg(101376,"WW_374",SabberStoneCore.CardSets.Client.Sets.CorpseFarm.Configure);
        }
        private static ISimpleTask CaptureMisfire()=>new CustomTask((g,c,s,t,stack)=>{
            g.Resolution.CurrentEffect.CapturedCandidateIds=QuickdrawRules.Played((IPlayable)s)
                ? c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m=>!m.IsDead).Select(m=>m.Id).ToArray()
                : Array.Empty<int>();
        });
        private static ISimpleTask MisfireHit(int amount)=>new CustomTask((g,c,s,t,stack)=>{
            int id=g.Resolution.CurrentEffect.LastSelectionEntityId;
            if(QuickdrawRules.Played((IPlayable)s)){
                if(id!=0&&g.IdEntityDic[id] is Minion target&&target.Zone==target.Controller.BoardZone)
                    new DamageTask(amount,EntityType.TARGET,true).Process(g,c,s,target,stack);
            }else{
                ComplexTask.DamageRandomTargets(1,EntityType.ALLMINIONS,amount,true).Process(g,c,s,t,stack);
            }
            g.DeathProcessingAndAuraUpdate();
        });
        private static bool SpellLastTurn(IPlayable source){
            var q=source.Game.HistoryFacts.Query;
            return q.Casts(q.PreviousTurnOf(source.Controller.Id)).Any(f=>f.ControllerId==source.Controller.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed);
        }
        private static void MarkDiscover(IEntity source,IPlayable offer){if(source.Controller.Choice.HistoryDiscoverId==0)source.Game.Facts.MarkDiscover(source.Controller);}
        private static void Buff(Game g,IEntity s,IEntity target,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,target);
    }
}
