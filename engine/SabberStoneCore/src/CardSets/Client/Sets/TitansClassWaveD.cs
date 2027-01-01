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
    internal static class TitansClassWaveD
    {
        private static OfflinePoolFilter SpellChoice=>OfflinePoolFilter.Discover(type:CardType.SPELL,scope:Loader.DatedRules.MatchScope);
        private static OfflinePoolFilter Shadow=>new OfflinePoolFilter(Loader.DatedRules.MatchScope,PoolClassMode.Exact,CardClass.PRIEST,CardType.SPELL,spellSchool:5);
        private static OfflinePoolFilter Transform=>OfflinePoolFilter.Random(type:CardType.MINION,scope:Loader.DatedRules.MatchScope);
        private static OfflinePoolFilter Overheal=>OfflinePoolFilter.Discover(scope:Loader.DatedRules.MatchScope);
        [OfflinePool("YOG_507",100995)]internal static PoolRequirement[] VoidPools()=>new[]{new PoolRequirement("spell",SpellChoice,new[]{"MAGE"})};
        [OfflinePool("YOG_520",101077)]internal static PoolRequirement[] VariaPools()=>new[]{new PoolRequirement("shadow-priest-spell",Shadow,new[]{"PRIEST"})};
        [OfflinePool("TTN_485",98253)]internal static PoolRequirement[] AlignPools()=>new[]{new PoolRequirement("minion-cost",Transform,new[]{"PRIEST"},PoolCostBinding.StackNumber,ordinaryCost:6,allowThinExactCost:true,destination:PoolDestination.Transform)};
        [OfflinePool("TTN_745",98434)]internal static PoolRequirement[] GracePools()=>new[]{new PoolRequirement("overheal-cost",Overheal,new[]{"PRIEST"},PoolCostBinding.StackNumber,ordinaryCost:5,allowThinExactCost:true)};
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,c=>{c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;cfg(c);});
            void Play(int dbf,string id,ISimpleTask task)=>Add(dbf,id,c=>c.Power=new Power{PowerTask=task});
            Add(98212,"TTN_480",c=>{c.ConsumesHistory=true;c.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,SchoolCount);c.Power=new Power{PowerTask=new CustomTask(Vortex)};});
            Add(98357,"TTN_480t",c=>c.Power=new Power());for(int i=1;i<=7;i++)Add(102136+i,"TTN_480t"+i,c=>c.Power=new Power());
            Add(98223,"TTN_481",c=>{c.ConsumesHistory=true;c.Power=new Power{DeathrattleTask=new CustomTask(Raden)};});
            Play(98253,"TTN_485",new CustomTask(Align));Add(100166,"TTN_485e1",c=>c.Power=new Power{Enchant=new Enchant(Effects.SetCost(0)){UseScriptTag=true}});
            Add(98434,"TTN_745",c=>{c.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});
                c.Power=new Power{PowerTask=StateTaskList.Suspendable("wild/TTN_745/v1",new CustomTask(Heal),new DiscoverThenContinueTask(Overheal,PoolCostBinding.StackNumber,98434),new CustomTask(Store))};});
            Play(100995,"YOG_507",StateTaskList.Suspendable("wild/YOG_507/v1",new DiscoverThenContinueTask(SpellChoice,recipeDbfId:100995),new CustomTask(VoidCast)));
            Add(101077,"YOG_520",c=>c.Power=new Power{Trigger=new Trigger(TriggerType.DEATH){TriggerSource=TriggerSource.MINIONS,Condition=new SelfCondition(IsUndead),SingleTask=new CustomTask(Varia)}});
            Add(97738,"TTN_727",c=>c.Power=new Power{Trigger=new Trigger(TriggerType.ATTACK){TriggerSource=TriggerSource.SELF,SingleTask=new CustomTask(Thorignir)}});
            Add(97737,"TTN_727t",c=>c.Power=new Power());
        }
        private static int SchoolCount(IPlayable p)=>p.Game.HistoryFacts.Query.Casts().Where(f=>f.ControllerId==p.Controller.Id&&f.Outcome==HistoryCastOutcome.Completed&&f.SpellSchool>0).Select(f=>f.SpellSchool).Distinct().Count();
        private static void Vortex(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            var n=SchoolCount((IPlayable)s);
            for(int i=0;i<n&&!p.BoardZone.IsFull;i++){int idx=g.Random.Next(8);g.OnRandomHappened(true);new SummonTask("TTN_480t"+(idx==0?"":idx.ToString())).Process(g,p,s,t,st);}
        }
        private static void Raden(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            foreach(var fact in g.HistoryFacts.Query.Plays().Where(f=>f.ControllerId==p.Id&&f.EntityId!=s.Id&&f.CardType==CardType.MINION&&f.DefinitionKnown&&f.OriginKnown&&!f.StartedInDeck).ToArray()){
                if(p.BoardZone.IsFull)break;var minion=(Minion)Entity.FromCard(p,fact.Definition.ReadDefinition());Generic.SummonBlock(g,minion,-1,s);
            }
        }
        private static void Align(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            st ??= new TaskStack();
            foreach(var m in p.HandZone.OfType<Minion>().ToArray()){
                int cost=m.Cost;st.Number=Math.Min(int.MaxValue-3,cost)+3;
                var pick=new EffectContext(g,p.Id,s.Id,null,st).PickRandomCard(Transform,PoolCostBinding.StackNumber,98253);
                if(pick==null)continue;
                var changed=Generic.ChangeEntityBlock(p,m,pick,true);
                Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_485e1"),(IPlayable)s,changed,cost);
            }
        }
        private static void Heal(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            if(t is ICharacter target){int amount=HealingRules.Amount((IPlayable)s,8);st.Number=Math.Max(0,amount-target.Damage);target.TakeHeal((IPlayable)s,8);}else st.Number=0;
        }
        private static void Store(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){var chosen=st.Playables?.LastOrDefault();if(chosen!=null&&chosen.Zone==p.SetasideZone)Generic.AddHandPhase(p,p.SetasideZone.Remove(chosen));}
        private static void VoidCast(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            var chosen=st.Playables?.LastOrDefault();if(chosen==null||chosen.Zone!=p.SetasideZone)return;
            Generic.AddHandPhase(p,p.SetasideZone.Remove(chosen));g.AuraUpdate();
            if(chosen.Zone==p.HandZone&&chosen.Cost<=p.RemainingMana)AutoPlayRules.Play(Generic.Copy(p,s,chosen,Zone.INVALID),s,preferEnemies:true);
        }
        private static bool IsUndead(IPlayable minion)=>minion is Minion m&&m.IsRace(Race.UNDEAD);
        private static void Varia(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            p.Opponent.Hero.TakeDamage((IPlayable)s,2);var pick=new EffectContext(g,p.Id,s.Id,null,st).PickRandomCard(Shadow,recipeDbfId:101077);
            if(pick!=null)Generic.AddHandPhase(p,Entity.FromCard(p,pick));
        }
        private static void Thorignir(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            var target=g.CurrentEventData?.EventTarget as ICharacter;if(target==null)return;
            for(int i=0;i<2&&!p.BoardZone.IsFull;i++){
                var whelp=(Minion)Entity.FromCard(p,Cards.FromId("TTN_727t"));Generic.SummonBlock(g,whelp,-1,s);
                if(!target.IsDead&&whelp.Zone==p.BoardZone)new AttackTask(EntityType.SOURCE,EntityType.TARGET).Process(g,p,whelp,(IPlayable)target,new TaskStack());
                g.DeathProcessingAndAuraUpdate();
            }
        }
    }
}
