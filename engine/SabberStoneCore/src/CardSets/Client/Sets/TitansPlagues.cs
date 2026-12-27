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
    internal static class TitansPlagues
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg(card);});
            void Plague(int dbf,string id,ISimpleTask payload)=>Add(dbf,id,card=>{
                var body=new CustomTask((g,c,s,t,stack)=>{
                    new DamageTask(2,EntityType.HERO).Process(g,c,s,t,stack);
                    if(g.State!=State.COMPLETE)payload.Process(g,c,s,t,stack);
                });
                card.Power=new Power{PowerTask=body,TopdeckTask=new CustomTask((g,c,s,t,stack)=>{
                    var spell=(Spell)s;bool unending=PlagueRules.Unending(c);
                    new PlayTask(PlayType.SPELL,randTarget:true).Process(g,c,s,null,new TaskStack{Playables=new[]{(IPlayable)spell}});
                    g.CheckDeadHeroes();
                    if(g.State==State.COMPLETE)return;
                    // Wait until the complete replacement-draw chain ends before reintroducing any plague.
                    Generic.Draw(c);
                    if(unending&&g.State!=State.COMPLETE)c.DeckZone.AddGenerated(spell.Card,spell,shuffle:true);
                })};
            });
            Plague(101924,"TTN_450t",new HealTask(2,EntityType.OP_HERO));
            Plague(101927,"TTN_450t2",new CustomTask((g,c,s,t,stack)=>{
                if(!c.Opponent.BoardZone.IsFull){var m=(Minion)Entity.FromCard(c.Opponent,Cards.FromId("RLK_070t"));Generic.SummonBlock(g,m,c.Opponent.BoardZone.SlotCount,s);}
            }));
            Plague(101928,"TTN_450t3",new CustomTask((g,c,s,t,stack)=>CostRules.GrantFrostTax(c,(IPlayable)s)));
            Add(97359,"TTN_450e",card=>card.Power=new Power{RetainEnchantmentActor=true});
            Add(97269,"TTN_450",card=>card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,stack)=>PlagueRules.Shuffle(c.Opponent,s,2))});
            Add(97282,"TTN_454",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});
                card.Power=new Power{PowerTask=ComplexTask.Create(new DamageTask(3,EntityType.TARGET,true),
                    new CustomTask((g,c,s,t,stack)=>PlagueRules.Shuffle(c.Opponent,s,2)))};
            });
            Add(97394,"TTN_455",card=>{
                card.PoweredUpWhen(TraitorReady);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    var candidates=c.Opponent.DeckZone.Where(m=>PlagueRules.IsPlague(m.Card)).ToArray();
                    if(candidates.Length==0)return;
                    var chosen=candidates[g.Random.Next(candidates.Length)];c.Opponent.GraveyardZone.Add(c.Opponent.DeckZone.Remove(chosen));
                    new DamageTask(3,EntityType.OP_MINIONS).Process(g,c,s,t,stack);
                })};
            });
            Add(97467,"TTN_459",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>PlagueRules.Count(p.Controller))});
            Add(98283,"TTN_736",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_ATTACK){TriggerSource=TriggerSource.HERO,
                SingleTask=new CustomTask((g,c,s,t,stack)=>PlagueRules.Shuffle(c.Opponent,s,1))}});
            Add(97683,"TTN_850",card=>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                foreach(var id in PlagueRules.Ids)c.Opponent.DeckZone.AddGenerated(Cards.FromId(id),s,shuffle:true);
                if(!PlagueRules.Unending(c.Opponent))Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_850e1"),(IPlayable)s,c.Opponent);
            })});
            Add(102033,"TTN_850e1",card=>card.Power=new Power{RetainEnchantmentActor=true});
        }
        private static bool TraitorReady(IPlayable p)=>p.Controller.Opponent.DeckZone.Any(m=>PlagueRules.IsPlague(m.Card));
    }
}
