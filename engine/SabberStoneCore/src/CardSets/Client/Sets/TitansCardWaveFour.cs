using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansCardWaveFour
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg(card);});
            void Play(int dbf,string id,ISimpleTask effect)=>Add(dbf,id,card=>card.Power=new Power{PowerTask=effect});
            void Watch(int dbf,string id,TriggerType type,TriggerSource filter,ISimpleTask effect)=>Add(dbf,id,card=>card.Power=new Power{Trigger=new Trigger(type){TriggerSource=filter,SingleTask=effect}});
            Play(97099,"TTN_083",new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<4;i++)c.DeckZone.AddGenerated(Cards.FromId("TTN_083t"),s,shuffle:true);
            }));
            Add(97529,"TTN_083t",card=>{
                card.Tags[(GameTag)3128]=1; // public Summoned When Drawn text
                card.Power=new Power{TopdeckTask=new CustomTask((g,c,s,t,stack)=>{
                    var body=(Minion)s;
                    if(body.Zone==c.SetasideZone)
                    {
                        c.SetasideZone.Remove(body);
                        if(c.BoardZone.IsFull) c.GraveyardZone.Add(body);
                        else Generic.SummonBlock(g,body,c.BoardZone.SlotCount,s);
                    }
                    Generic.Draw(c);
                })};
            });
            Add(96422,"TTN_401",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{Aura=new MultiAura(new AdaptiveEffect(GameTag.ATK,EffectOperator.ADD,Automaton),
                    new AdaptiveEffect(GameTag.HEALTH,EffectOperator.ADD,Automaton))};
            });
            Add(97455,"TTN_457",card=>{
                card.Tags[GameTag.FORGES_INTO]=102032; // pinned entourage pair and Forged identity
                card.PoweredUpWhen(CorpseReady);
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0}});
                card.TargetingAvailabilityPredicate=(c,_)=>CorpseRules.Available(c)>=3;
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    if(t!=null&&CorpseRules.TrySpend(c,3,(IPlayable)s))new DamageTask(3,EntityType.TARGET).Process(g,c,s,t,stack);
                })};
            });
            Add(102032,"TTN_457t",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0}});
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    CorpseRules.Gain(c,3);if(t!=null)new DamageTask(3,EntityType.TARGET).Process(g,c,s,t,stack);
                })};
            });
            Add(98278,"TTN_486",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0}});
                card.Power=new Power{PowerTask=new AddEnchantmentTask("TTN_486e",EntityType.TARGET)};
            });
            Add(98416,"TTN_486e",card=>card.Power=new Power{
                Enchant=new Enchant(Effects.Attack_N(3),Effects.Health_N(3)),
                Trigger=new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,SingleTask=RemoveEnchantmentTask.Task}});
            Add(97572,"TTN_712",card=>{
                card.ConsumesHistory=true;card.PoweredUpWhen(SeekerReady);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    var candidates=c.DeckZone.Where(p=>!g.HistoryFacts.Query.StartedInDeck(p.Id,c.Id)).ToArray();
                    if(candidates.Length>0)Generic.Draw(c,candidates[g.Random.Next(candidates.Length)]);
                })};
            });
            Watch(98051,"TTN_733",TriggerType.AFTER_ATTACK,TriggerSource.SELF,new CustomTask((g,c,s,t,stack)=>{
                if(g.CurrentEventData?.EventTarget is Minion {IsDead:true}&&s is Minion self&&!self.IsDead)
                    new HealTask(self.Damage,EntityType.SOURCE).Process(g,c,s,t,stack);
            }));
            Watch(98058,"TTN_856",TriggerType.TURN_END,TriggerSource.FRIENDLY,new SummonTask("TTN_900t"));
            Add(95470,"TTN_900",card=>card.Power=new Power{DeathrattleTask=new SummonTask("TTN_900t",SummonSide.DEATHRATTLE)});
            Add(101547,"TTN_900t",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_SUMMON){TriggerSource=TriggerSource.SELF,
                    SingleTask=new CustomTask((g,c,s,t,stack)=>{
                        int prior=Math.Max(0,g.HistoryFacts.Query.Summons().Count(f=>f.ControllerId==c.Id&&f.DefinitionKnown&&f.DbfId==101547)-1);
                        for(int i=0;i<prior;i++)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_900e2"),(IPlayable)s,(IPlayable)s);
                    })}};
            });
            Add(101084,"TTN_900e2",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(2))});
            Add(98104,"TTN_859",card=>{
                card.ConsumesHistory=true;card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                    var last=g.HistoryFacts.Query.Plays().LastOrDefault(f=>f.ControllerId==c.Opponent.Id&&f.DefinitionKnown);
                    if(last!=null)Generic.AddHandPhase(c,Entity.FromCard(c,last.Definition.ReadDefinition(),new EntityData{[GameTag.CREATOR]=s.Id}));
                })};
            });
        }
        private static int Automaton(Playable p)=>Math.Max(0,p.Game.HistoryFacts.Query.Summons().Count(f=>f.ControllerId==p.Controller.Id&&f.DefinitionKnown&&f.DbfId==96422)-(p.Zone==p.Controller.BoardZone?1:0));
        private static bool CorpseReady(IPlayable p)=>CorpseRules.Available(p.Controller)>=3;
        private static bool SeekerReady(IPlayable p)=>p.Controller.DeckZone.Any(c=>!p.Game.HistoryFacts.Query.StartedInDeck(c.Id,p.Controller.Id));
    }
}
