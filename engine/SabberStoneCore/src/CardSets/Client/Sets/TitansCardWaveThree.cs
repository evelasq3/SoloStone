using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansCardWaveThree
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg(card);
            });
            void Five(int dbf,string id,ISimpleTask effect)=>Add(dbf,id,card=>{
                card.ConsumesHistory=true;card.PoweredUpWhen(FiveReady);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,FiveProgress);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    if(FiveReady((IPlayable)s))effect.Process(g,c,s,t,stack);
                })};
            });
            Five(101698,"YOG_411",new DamageTask(2,EntityType.ENEMIES));
            Five(101075,"YOG_518",new DrawTask(2));
            Five(101080,"YOG_521",new AddEnchantmentTask("YOG_521e",EntityType.HERO));
            Add(101081,"YOG_521e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(4)){IsOneTurnEffect=true}});
            Five(101563,"YOG_528",new CustomTask((g,c,s,t,stack)=>c.UsedMana=Math.Max(0,c.UsedMana-4)));
            Add(97132,"TTN_085",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{Aura=new AdaptiveCostEffect(Schools),PowerTask=new DrawTask(2)};
            });
            Add(98136,"TTN_478",card=>{
                card.ConsumesHistory=true;card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,SchoolDamage);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>new DamageTask(SchoolDamage((IPlayable)s),EntityType.OP_MINIONS).Process(g,c,s,t,stack))};
            });
            Add(97355,"TTN_831",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Casts(p.Game.HistoryFacts.Query.ThisTurn)
                    .Count(f=>f.ControllerId==p.Controller.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed&&f.SpellSchool==4)),
                    PowerTask=new DamageTask(3,EntityType.ENEMIES,true)};
            });
            Add(97614,"TTN_462",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Events<DamageResolvedHistoryFact>()
                    .Where(f=>f.VictimControllerId==p.Controller.Id&&f.VictimType==CardType.HERO&&f.ActiveControllerId==p.Controller.Id).Sum(f=>f.Amount))};
            });
            Add(101661,"YOG_402",card=>{
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Draws);
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0}});
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>new DamageTask(c.NumCardsDrawnThisTurn,EntityType.TARGET).Process(g,c,s,t,stack))};
            });
            Add(101076,"YOG_519",card=>{
                card.PoweredUpWhen(PlayedElemental);
                var hits=SplitHits.Inline(7,ComplexTask.Create(new RandomTask(1,EntityType.ENEMIES),new DamageTask(1,EntityType.STACK)),true);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{if(PlayedElemental((IPlayable)s))hits.Process(g,c,s,t,stack);})};
            });
        }
        private static int Draws(IPlayable p)=>p.Controller.NumCardsDrawnThisTurn;
        private static bool PlayedElemental(IPlayable p)=>p.Controller.NumElementalsPlayedLastTurn>0;
        private static int FiveProgress(IPlayable p)=>Math.Min(5,p.Game.HistoryFacts.Query.Casts().Count(f=>
            f.ControllerId==p.Controller.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed));
        private static bool FiveReady(IPlayable p)=>FiveProgress(p)>=5;
        private static int Schools(IPlayable p)=>p.Game.HistoryFacts.Query.Casts().Where(f=>
            f.ControllerId==p.Controller.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed&&f.SpellSchool!=0)
            .Select(f=>f.SpellSchool).Distinct().Count();
        private static int SchoolDamage(IPlayable p)=>1+Schools(p);
    }
}
