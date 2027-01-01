using System;
using System.Linq;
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

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansAbilitiesWave3
    {
        private static OfflinePoolFilter Legendary=>new OfflinePoolFilter(Loader.DatedRules.MatchScope,type:CardType.MINION,rarity:Rarity.LEGENDARY);
        private static OfflinePoolFilter Rune(GameTag rune)=>new OfflinePoolFilter(Loader.DatedRules.MatchScope,classMode:PoolClassMode.Exact,exactClass:CardClass.DEATHKNIGHT,keyword:rune);
        private static OfflinePoolFilter SixCost=>OfflinePoolFilter.Random(type:CardType.MINION,minCost:6,maxCost:6,scope:Loader.DatedRules.MatchScope);
        private static OfflinePoolFilter Deathrattle=>OfflinePoolFilter.Discover(type:CardType.MINION,keyword:GameTag.DEATHRATTLE,scope:Loader.DatedRules.MatchScope);
        [OfflinePool("TTN_429",97103)]
        internal static PoolRequirement[] AmanPools()=>new[]{
            new PoolRequirement("legendary-minion-any-class",Legendary,new[]{"PRIEST"}),
            new PoolRequirement("six-cost-minion",SixCost,new[]{"PRIEST"},destination:PoolDestination.Summon)};
        [OfflinePool("TTN_737",98285)]
        internal static PoolRequirement[] PrimusPools()=>new[]{
            new PoolRequirement("blood-rune",Rune((GameTag)2196),new[]{"DEATHKNIGHT"}),
            new PoolRequirement("unholy-rune",Rune((GameTag)2198),new[]{"DEATHKNIGHT"}),
            new PoolRequirement("frost-rune",Rune((GameTag)2197),new[]{"DEATHKNIGHT"})};
        [OfflinePool("TTN_862",98344)]
        internal static PoolRequirement[] ArgusPools()=>new[]{new PoolRequirement("deathrattle-minion",Deathrattle,new[]{"DEMONHUNTER"})};
        private static ISimpleTask DiscoverLegendary()=>new DiscoverThenContinueTask(Legendary,recipeDbfId:97103);
        private static ISimpleTask StoreChoice()=>new CustomTask(AddChosen);
        private static SuspendableTask AmanCopy=>StateTaskList.Suspendable("wild/TTN_429t/v1",new CustomTask(Copy),DiscoverLegendary(),StoreChoice());
        private static SuspendableTask AmanBanish=>StateTaskList.Suspendable("wild/TTN_429t2/v1",
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard,SelectorSide.Enemy,cardType:CardType.MINION,groupKey:"aman-banish")),
            new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Enemy,cardType:CardType.MINION,groupKey:"aman-banish",excludeEarlierPicks:true)),
            new CustomTask(BanishPicks),DiscoverLegendary(),StoreChoice());
        private static SuspendableTask AmanSummon=>StateTaskList.Suspendable("wild/TTN_429t3/v1",new CustomTask(Six),DiscoverLegendary(),StoreChoice());
        private static SuspendableTask PrimusBlood=>StateTaskList.Suspendable("wild/TTN_737t/v1",new CustomTask(Blood),new DiscoverThenContinueTask(Rune((GameTag)2196),recipeDbfId:98285),StoreChoice());
        private static SuspendableTask PrimusUnholy=>StateTaskList.Suspendable("wild/TTN_737t1/v1",new CustomTask(Unholy),new DiscoverThenContinueTask(Rune((GameTag)2198),recipeDbfId:98285),StoreChoice());
        private static SuspendableTask PrimusFrost=>StateTaskList.Suspendable("wild/TTN_737t3/v1",new CustomTask(Frost),new DiscoverThenContinueTask(Rune((GameTag)2197),recipeDbfId:98285),StoreChoice());
        private static SuspendableTask ArgusDiscover=>StateTaskList.Suspendable("wild/TTN_862t1/v1",
            new DiscoverThenContinueTask(Deathrattle,recipeDbfId:98344),
            new CustomTask(ArgusDiscountChoice));

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
                if(card[GameTag.TITAN]>0)card.Entourage=TitanRules.Catalog(id);
            });
            void Ability(int dbf,string id,ISimpleTask task)=>Add(dbf,id,new Power{PowerTask=task});
            Add(97103,"TTN_429");Ability(97105,"TTN_429t",AmanCopy);Ability(97106,"TTN_429t2",AmanBanish);Ability(97107,"TTN_429t3",AmanSummon);
            Add(98285,"TTN_737");Ability(98286,"TTN_737t",PrimusBlood);Ability(98287,"TTN_737t1",PrimusUnholy);Ability(98289,"TTN_737t3",PrimusFrost);
            Add(98344,"TTN_862",new Power{Aura=new MultiAura(
                new Aura(AuraType.BOARD,Effects.Rush){Restless=true,Condition=new SelfCondition(IsLeftOfArgus)},
                new Aura(AuraType.BOARD,Effects.Lifesteal){Restless=true,Condition=new SelfCondition(IsRightOfArgus)})});
            Ability(98345,"TTN_862t1",ArgusDiscover);Ability(98346,"TTN_862t2",new CustomTask(ArgusHand));Ability(98347,"TTN_862t3",new CustomTask(ArgusSummon));
        }
        private static void Buff(Game g,IEntity source,IEntity target,string id,int number=-1)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)source,target,number);
        private static void AddChosen(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            var chosen=stack.Playables?.LastOrDefault();if(chosen!=null&&chosen.Zone==c.SetasideZone)Generic.AddHandPhase(c,c.SetasideZone.Remove(chosen));
        }
        private static void Copy(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            if(t is Minion m&&m.Zone==m.Controller.BoardZone&&m[GameTag.TITAN]==0&&!c.BoardZone.IsFull)
                Generic.Copy(c,s,m,Zone.PLAY,preserveBoardMinionState:true,initialize:copy=>Buff(g,s,copy,"TTN_429e"));
        }
        private static void BanishPicks(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            foreach(int id in g.Resolution.CurrentEffect.SelectedInGroup.ToArray())
                if(g.IdEntityDic[id] is Minion m&&m.Zone==c.Opponent.BoardZone)Generic.RemoveMinionFromGame(m);
            g.DeathProcessingAndAuraUpdate();
        }
        private static void Six(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            if(c.BoardZone.IsFull)return;
            var ctx=new EffectContext(g,c.Id,s.Id,null,stack);
            var pick=ctx.PickRandomCard(SixCost,recipeDbfId:97103);
            if(pick==null)return;
            var m=(Minion)Entity.FromCard(c,pick);Effects.TauntEff.ApplyTo(m);Effects.Lifesteal.ApplyTo(m);Generic.SummonBlock(g,m,-1,s);
        }
        private static void Blood(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            if(t is Minion victim&&victim.Zone==c.Opponent.BoardZone){int hp=victim.Health;victim.Destroy();Buff(g,s,s,"TTN_737te",hp);Buff(g,s,c.Hero,"TTN_737te",hp);g.DeathProcessingAndAuraUpdate();}
        }
        private static void Unholy(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
            => new SummonTask("TTN_737t2",2).Process(g,c,s,t,stack);
        private static void Frost(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Buff(g,s,c,"TTN_737e");
        private static bool IsLeftOfArgus(IPlayable p)=>p.Controller.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_862"&&!m.IsSilenced&&m.ZonePosition>p.ZonePosition);
        private static bool IsRightOfArgus(IPlayable p)=>p.Controller.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_862"&&!m.IsSilenced&&m.ZonePosition<p.ZonePosition);
        private static void ArgusDiscountChoice(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            var chosen=stack.Playables?.LastOrDefault();if(chosen!=null&&chosen.Zone==c.SetasideZone){Buff(g,s,chosen,"TTN_862t1e");Generic.AddHandPhase(c,c.SetasideZone.Remove(chosen));}
        }
        private static void ArgusHand(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){foreach(var m in c.HandZone.OfType<Minion>().ToArray())Buff(g,s,m,"TTN_862t3e");}
        private static void ArgusSummon(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>new SummonTask("TTN_862t4",4).Process(g,c,s,t,stack);
    }
}
