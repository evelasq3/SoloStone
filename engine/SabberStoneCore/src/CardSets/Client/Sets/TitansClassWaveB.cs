using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansClassWaveB
    {
        private static OfflinePoolFilter Spells=>OfflinePoolFilter.Random(type:CardType.SPELL,scope:Loader.DatedRules.MatchScope);
        [OfflinePool("TTN_477",98123)] internal static PoolRequirement[] MoltenPools()=>new[]{new PoolRequirement("random-spell",Spells,new[]{"MAGE"})};
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,c=>{c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;cfg(c);});
            void Play(int dbf,string id,ISimpleTask task)=>Add(dbf,id,c=>c.Power=new Power{PowerTask=task});
            Play(97261,"TTN_430",StateTaskList.Suspendable("wild/TTN_430/v1",new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions,DiscoverEntityAction.CopyToHand,markDiscover:true)));
            Play(97264,"TTN_430t",StateTaskList.Suspendable("wild/TTN_430t/v1",new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions,DiscoverEntityAction.CopyToHand,markDiscover:true),new CustomTask(CopyChosen)));
            void Rune(int dbf,string id,int repeats)=>Add(dbf,id,c=>{
                c.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});
                c.Power=new Power{PowerTask=new CustomTask((g,p,s,t,st)=>{
                    for(int i=0;i<repeats;i++){new DamageTask(3,EntityType.TARGET,true).Process(g,p,s,t,st);
                        var pick=new EffectContext(g,p.Id,s.Id,t?.Id,st).PickRandomCard(Spells,recipeDbfId:98123);if(pick!=null)Generic.AddHandPhase(p,Entity.FromCard(p,pick));}
                })};
            });
            Rune(98123,"TTN_477",1);Rune(98124,"TTN_477t1",2);
            void Storm(int dbf,string id,string token)=>Add(dbf,id,c=>c.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_CAST){
                TriggerSource=TriggerSource.FRIENDLY,Condition=new SelfCondition(Nature),SingleTask=new SummonTask(token)}});
            Storm(96933,"TTN_801","TTN_801t1");Storm(96934,"TTN_801t","TTN_801t2");
            Add(100098,"TTN_801t1",c=>c.Power=new Power());Add(100099,"TTN_801t2",c=>c.Power=new Power());
        }
        private static bool Nature(IPlayable source)=>source.Card.Type==CardType.SPELL&&source.Card[GameTag.SPELL_SCHOOL]==4;
        private static void CopyChosen(Game g,Controller p,IEntity s,IPlayable t,TaskStack stack)
        {var selected=stack.Playables?.LastOrDefault();if(selected!=null)Generic.Copy(p,s,selected,Zone.HAND);}
    }
}
