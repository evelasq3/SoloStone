using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static class TitansClassWaveA
    {
        private static OfflinePoolFilter PriestLegend=>new OfflinePoolFilter(Loader.CardVersions.Date < Loader.CardVersions.MainFile ? PoolScope.Past : PoolScope.Wild,PoolClassMode.Exact,CardClass.PRIEST,CardType.MINION,rarity:Rarity.LEGENDARY);
        private static OfflinePoolFilter OtherSpell=>new OfflinePoolFilter(Loader.DatedRules.MatchScope,PoolClassMode.OtherClass,type:CardType.SPELL,maxCost:3);
        private static OfflinePoolFilter OtherMech=>new OfflinePoolFilter(Loader.DatedRules.MatchScope,PoolClassMode.OtherClass,type:CardType.MINION,race:Race.MECHANICAL);
        private static OfflinePoolFilter Overload=>OfflinePoolFilter.Random(keyword:GameTag.OVERLOAD,scope:Loader.DatedRules.MatchScope);
        [OfflinePool("TTN_484",98252)] internal static PoolRequirement[] DisciplePools()=>new[]{new PoolRequirement("past-legendary",PriestLegend,new[]{"PRIEST"})};
        [OfflinePool("TTN_925",97640)] internal static PoolRequirement[] KajaPools()=>new[]{new PoolRequirement("other-class-cheap-spell",OtherSpell,new[]{"ROGUE"})};
        [OfflinePool("YOG_410",101696)] internal static PoolRequirement[] AssemblyPools()=>new[]{new PoolRequirement("other-class-mech",OtherMech,new[]{"ROGUE"})};
        [OfflinePool("YOG_524",101100)] internal static PoolRequirement[] HopperPools()=>new[]{new PoolRequirement("overload-card",Overload,new[]{"SHAMAN"})};
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,c=>{c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;cfg(c);});
            void Play(int dbf,string id,ISimpleTask task)=>Add(dbf,id,c=>c.Power=new Power{PowerTask=task});
            Add(96875,"TTN_071",c=>{c.ConsumesHistory=true;c.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,SpellDamageRules.SifDisplay);c.Power=new Power();});
            Add(97697,"TTN_469",c=>{c.ConsumesHistory=true;c.PoweredUpWhen(ArmorChanged);c.Power=new Power{PowerTask=new CustomTask((g,p,s,t,st)=>{if(ArmorChanged((IPlayable)s))new DrawTask(2).Process(g,p,s,t,st);})};});
            Add(98224,"TTN_482",c=>c.Power=new Power{DeathrattleTask=new CustomTask((g,p,s,t,st)=>{
                int bonus=checked(s[GameTag.TAG_SCRIPT_DATA_NUM_1]+3);Generic.Copy(p,s,(IPlayable)s,Zone.DECK,initialize:copy=>{copy[GameTag.TAG_SCRIPT_DATA_NUM_1]=bonus;Effects.Attack_N(bonus).ApplyTo(copy);Effects.Health_N(bonus).ApplyTo(copy);});
            })});
            Play(98252,"TTN_484",new DecisionBattlecryTask("wild/TTN_484/v1",new DiscoverThenContinueTask(PriestLegend,recipeDbfId:98252),new CustomTask(AddChoice)));
            Play(97640,"TTN_925",new DecisionBattlecryTask("wild/TTN_925/v1",new DiscoverThenContinueTask(OtherSpell,recipeDbfId:97640),new CustomTask(AddChoice)));
            Play(101696,"YOG_410",StateTaskList.Suspendable("wild/YOG_410/v1",new DiscoverThenContinueTask(OtherMech,recipeDbfId:101696),new CustomTask(AddChoice)));
            Play(101100,"YOG_524",new CustomTask((g,p,s,t,st)=>{
                var ctx=new EffectContext(g,p.Id,s.Id,null,st);var pick=ctx.PickRandomCard(Overload,recipeDbfId:101100);
                if(pick!=null)Generic.AddHandPhase(p,Entity.FromCard(p,pick));
            }));
            Play(97354,"TTN_830",new CustomTask((g,p,s,t,st)=>{Generic.Draw(p);Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_830e"),(IPlayable)s,p);}));
            Add(97356,"TTN_830e",c=>c.Power=new Power{Trigger=new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,
                SingleTask=new CustomTask((g,p,s,t,st)=>{Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_830e2"),(IPlayable)s,p);((Enchantment)s).Remove();})}});
            Add(97357,"TTN_830e2",c=>c.Power=new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(1)){Condition=new SelfCondition(p=>p.Card.Type==CardType.SPELL&&p.Card[GameTag.SPELL_SCHOOL]==4),RemoveTrigger=(TriggerType.TURN_END,SelfCondition.IsMyTurn)}});
        }
        private static bool ArmorChanged(IPlayable p)
        {
            var h=p.Game.HistoryFacts.Query;
            return h.ArmorGains(h.ThisTurn).Any(f=>f.ControllerId==p.Controller.Id)||h.Events<DamageResolvedHistoryFact>(h.ThisTurn).Any(f=>f.VictimControllerId==p.Controller.Id&&f.VictimType==CardType.HERO&&f.ArmorDamage>0);
        }
        private static void AddChoice(Game g,Controller c,IEntity s,IPlayable t,TaskStack st)
        {var pick=st.Playables?.LastOrDefault();if(pick!=null&&pick.Zone==c.SetasideZone)Generic.AddHandPhase(c,c.SetasideZone.Remove(pick));}
    }
}
