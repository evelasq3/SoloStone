using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansClassWaveE
    {
        private static OfflinePoolFilter Nature=>OfflinePoolFilter.Discover(type:CardType.SPELL,spellSchool:4,scope:Loader.DatedRules.MatchScope);
        [OfflinePool("TTN_317",96077)] internal static PoolRequirement[] NaturePools()=>new[]{new PoolRequirement("nature-spell",Nature,new[]{"SHAMAN"})};
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,c=>{c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;cfg(c);});
            void Play(int dbf,string id,ISimpleTask task)=>Add(dbf,id,c=>c.Power=new Power{PowerTask=task});
            Add(96077,"TTN_317",c=>{c.ConsumesHistory=true;c.Power=new Power{PowerTask=StateTaskList.Suspendable("wild/TTN_317/v1",new DiscoverThenContinueTask(Nature,recipeDbfId:96077),new CustomTask(ArmLightning))};});
            Add(100100,"TTN_317e",c=>c.Power=new Power{RetainEnchantmentActor=true,PowerTask=StateTaskList.Suspendable("wild/TTN_317e/v1",new DiscoverThenContinueTask(Nature,recipeDbfId:96077),new CustomTask(Store))});
            Add(98111,"TTN_476",c=>{c.ConsumesHistory=true;c.Power=new Power{PowerTask=StateTaskList.Suspendable("wild/TTN_476/v1",
                new DiscoverThenContinueTask(MagicOffers,MarkDiscovery),new CustomTask(Store))};});
            Play(97825,"TTN_728",StateTaskList.Suspendable("wild/TTN_728/v1",new DiscoverThenContinueTask(DiscoverEntitySource.DeckMechs,DiscoverEntityAction.Draw,markDiscover:true),new CustomTask((g,p,s,t,st)=>{
                var m=st.Playables?.LastOrDefault();if(m!=null&&m.Zone==p.HandZone)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_728e1"),(IPlayable)s,m);
            })));
            Add(102050,"TTN_728e1",c=>c.Power=new Power{Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(1))});
            Add(97078,"TTN_920",c=>c.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_PLAY_MINION){TriggerSource=TriggerSource.MINIONS,
                Condition=new SelfCondition(IsMech),SingleTask=new CustomTask(Gadget)}});
            var swaps=StateTaskList.Suspendable("wild/TTN_920t7/v1",new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard,SelectorSide.Both,cardType:CardType.MINION,groupKey:"mimiron-swap")),
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Both,cardType:CardType.MINION,groupKey:"mimiron-swap",excludeEarlierPicks:true)),new CustomTask(Swap));
            void Targeted(int dbf,string id,ISimpleTask task,bool minion=true,bool friendly=false)=>Add(dbf,id,c=>{
                var req=new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}};if(minion)req[PlayReq.REQ_MINION_TARGET]=0;if(friendly)req[PlayReq.REQ_FRIENDLY_TARGET]=0;c.SetPlayRequirements(req);c.Power=new Power{PowerTask=task};});
            Play(97690,"TTN_920t5",new AddEnchantmentTask("TTN_920e3",EntityType.CONTROLLER));
            Add(97716,"TTN_920e3",c=>c.Power=new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){RemoveTrigger=(TriggerType.TURN_END,SelfCondition.IsMyTurn)},
                Trigger=new Trigger(TriggerType.PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,SingleTask=RemoveEnchantmentTask.Task}});
            Targeted(97691,"TTN_920t6",new CustomTask((g,p,s,t,st)=>{Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_920e1"),(IPlayable)s,t);Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_920t6e1"),(IPlayable)s,t);}),friendly:true);
            Add(97714,"TTN_920e1",c=>c.Power=new Power{Enchant=new Enchant(Effects.Attack_N(3))});
            Add(105053,"TTN_920t6e1",c=>c.Power=Power.OneTurnStealthEnchantmentPower);
            Targeted(97692,"TTN_920t7",swaps);
            Targeted(97693,"TTN_920t8",new CustomTask((g,p,s,t,st)=>{if(t is Minion m){m.HasTaunt=true;m.HasDivineShield=true;}}));
            Targeted(97694,"TTN_920t9",new ReturnHandTask(EntityType.TARGET));
            Targeted(97695,"TTN_920t10",new DamageTask(3,EntityType.TARGET,true),minion:false);
        }
        private static void Store(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){var pick=st.Playables?.LastOrDefault();if(pick!=null&&pick.Zone==p.SetasideZone)Generic.AddHandPhase(p,p.SetasideZone.Remove(pick));}
        private static void ArmLightning(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){Store(g,p,s,t,st);var pick=st.Playables.LastOrDefault();if(pick?.Zone==p.HandZone)DiscoverRealRules.RetainLightning(s,pick);}
        private static Card[] MagicOffers(Game g,Controller p,IEntity s,TaskStack st){
            var known=g.HistoryFacts.Query.Casts().Where(f=>f.ControllerId==p.Id&&f.Outcome==HistoryCastOutcome.Completed&&f.SpellSchool>0).Select(f=>f.SpellSchool).ToHashSet();
            var pool=Cards.RandomPool(g,PoolDestination.Hand,s,p).All.Where(c=>c.Type==CardType.SPELL&&c[GameTag.SPELL_SCHOOL]>0&&!known.Contains(c[GameTag.SPELL_SCHOOL])&&c.Implemented).GroupBy(c=>c.Id).Select(x=>x.First()).ToList();
            var result=new List<Card>();for(int i=0;i<3&&pool.Count>0;i++){int index=g.Random.Next(pool.Count);result.Add(pool[index]);pool.RemoveAt(index);g.OnRandomHappened(true);}return result.ToArray();
        }
        private static void MarkDiscovery(IEntity s,IPlayable offer){if(s.Controller.Choice.Choices[0]==offer.Id)s.Game.Facts.MarkDiscover(s.Controller.Choice);}
        private static bool IsMech(IPlayable p)=>p is Minion m&&m.IsRace(Race.MECHANICAL);
        private static void Gadget(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){int idx=g.Random.Next(5,11);g.OnRandomHappened(true);Generic.AddHandPhase(p,Entity.FromCard(p,Cards.FromId("TTN_920t"+idx)));}
        private static void Swap(Game g,Controller p,IEntity s,IPlayable t,TaskStack st){
            var picks=g.Resolution.CurrentEffect.SelectedInGroup.Select(id=>g.IdEntityDic[id]).OfType<Minion>().ToArray();
            if(picks.Length!=2)return;int atk=picks[0].AttackDamage,hp=picks[0].Health,a2=picks[1].AttackDamage,h2=picks[1].Health;
            picks[0].AttackDamage=a2;picks[0].BaseHealth=h2;picks[0].Damage=0;picks[1].AttackDamage=atk;picks[1].BaseHealth=hp;picks[1].Damage=0;
        }
    }
}
