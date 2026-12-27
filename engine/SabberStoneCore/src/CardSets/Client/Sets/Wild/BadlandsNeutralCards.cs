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

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsNeutralCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true;
                card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power();
                configure(card);
            });
            Add(102732,"DEEP_034",card =>
            {
                card.PoweredUpWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
                card.Power.PowerTask=ComplexTask.Conditional(SelfCondition.ElementalPlayedLastTurn,new DrawTask());
            });
            Add(100286,"WW_024",card =>
            {
                card.PoweredUpWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
                card.Power.PowerTask=ComplexTask.Conditional(SelfCondition.ElementalPlayedLastTurn,new SummonTask("WW_024t",2));
            });
            Add(100287,"WW_024t",card=>{});
            Add(102733,"DEEP_035",card=>card.Power.DeathrattleTask=new CustomTask((g,c,s,t,k)=>
            {
                foreach (var minion in c.BoardZone.Interactable.Where(m=>m!=s && !m.IsDead).ToArray())
                    BonusEffects.GiveRandom(minion,(IPlayable)s,1);
            }));
            Add(102129,"WW_397",card=>card.Power.DeathrattleTask=new CustomTask((g,c,s,t,k)=>
            {
                var targets=c.BoardZone.Interactable.Where(m=>!m.IsRace(Race.ELEMENTAL) && !m.IsDead)
                    .Concat(c.Opponent.BoardZone.Interactable.Where(m=>!m.IsDead)).Cast<IPlayable>().ToList();
                new DamageTask(2,EntityType.STACK).Process(g,c,s,t,new TaskStack{Playables=targets});
            }));
            Add(101871,"WW_423",card=>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{
                    [PlayReq.REQ_TARGET_IF_AVAILABLE]=0,[PlayReq.REQ_FRIENDLY_TARGET]=0,[PlayReq.REQ_MINION_TARGET]=0});
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(t is Minion m && Generic.ReturnToHandBlock(c,m) && m.Zone==c.HandZone)
                        Generic.AddEnchantmentBlock(g,Cards.FromId("WW_423e"),(IPlayable)s,m);
                });
            });
            Add(109377,"WW_423e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(2)));
            Add(101968,"WW_433",card=>
            {
                card.PoweredUpWhen(HoldingThree);
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(!HoldingThree((IPlayable)s)||c.BoardZone.IsFull)return;
                    var candidates=Cards.RandomPool(g,PoolDestination.Summon,s,c).All.Where(x=>x.Cost==3&&x.Type==CardType.MINION).ToArray();
                    if(candidates.Length==0)return;
                    if(candidates.Length>1)g.OnRandomHappened(true);
                    new SummonTask(SummonSide.DEFAULT,candidates[g.Random.Next(candidates.Length)]).Process(g,c,s,t,k);
                });
            });
            Add(101971,"WW_435",card=>card.Power.Aura=new Aura(AuraType.BOARD,new Effect(GameTag.RUSH,EffectOperator.SET,1))
                {Condition=SelfCondition.IsRace(Race.BEAST)});
            Add(109376,"WW_435e",card=>card.Power.Enchant=new Enchant(Effects.Rush));
            Add(102902,"WW_440",card=>card.Power.DeathrattleTask=ComplexTask.Create(
                new RecruitTask(1,SelfCondition.IsRace(Race.ELEMENTAL)),new RecruitTask(1,SelfCondition.IsRace(Race.BEAST))));
            Add(98704,"WW_901",card=>
            {
                card.PoweredUpWhen(HoldingTwo);
                card.Power.PowerTask=ComplexTask.Conditional(new SelfCondition(HoldingTwo),new AddCardTo("GAME_005",EntityType.HAND));
            });
            Add(98750,"WW_906",card=>
            {
                card.PoweredUpWhen(HoldingFour);
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{[PlayReq.REQ_TARGET_IF_AVAILABLE]=0});
                card.SourceTargetingPredicate=(p,t)=>HoldingFour(p);
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(HoldingFour((IPlayable)s)&&t is ICharacter)
                        new DamageTask(4,EntityType.TARGET).Process(g,c,s,t,k);
                });
            });
        }

        private static bool Holding(IPlayable p,int cost)=>p.Controller.HandZone.Any(x=>x!=p&&x.Cost==cost);
        private static bool HoldingTwo(IPlayable p)=>Holding(p,2);
        private static bool HoldingThree(IPlayable p)=>Holding(p,3);
        private static bool HoldingFour(IPlayable p)=>Holding(p,4);
    }
}
