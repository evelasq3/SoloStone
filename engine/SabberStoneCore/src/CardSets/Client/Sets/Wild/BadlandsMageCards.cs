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
    internal static class BadlandsMageCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> configure) => register(dbf,id,card =>
            {
                card.Implemented=true;
                card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power();
                configure(card);
            });
            Add(102149,"DEEP_000",card => card.Power.Trigger = new Trigger(TriggerType.TURN_START)
            {
                OwnerCondition = new SelfCondition(p=>!p.Controller.BoardZone.IsFull && p.Controller.BoardZone.AnyInteractable()),
                SingleTask=ComplexTask.Secret(new CustomTask((g,c,s,t,k)=>
                {
                    var units=c.BoardZone.Interactable.ToArray();
                    if (units.Length==0 || c.BoardZone.IsFull) return;
                    var eligible=units.Where(m=>m.Cost==units.Max(x=>x.Cost)).ToArray();
                    if (eligible.Length>1) g.OnRandomHappened(true);
                    Generic.Copy(c,s,eligible[g.Random.Next(eligible.Length)],Zone.PLAY,preserveBoardMinionState:true);
                }))
            });
            Add(102160,"DEEP_004",card =>
            {
                card.ConsumesHistory=true;
                card.Power.Aura=new AdaptiveCostEffect(MantleDiscount);
            });
            Add(101849,"WW_422",card =>
            {
                card.ConsumesHistory=true;
                card.Power.Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource=TriggerSource.ENEMY,
                    Condition=new SelfCondition(p=>p.Game.HistoryFacts.Query.LatestHandEntry(p.Id)?.Turn==p.Game.Turn),
                    OwnerCondition=new SelfCondition(p=>!p.Controller.HandZone.IsFull),
                    SingleTask=ComplexTask.Secret(new CustomTask((g,c,s,t,k)=>
                    {
                        if(t!=null && !c.HandZone.IsFull)
                            Generic.Copy(c,s,t,Zone.HAND,initialize: p=>p.Cost=0);
                    }))
                };
            });
            Add(101873,"WW_424",card =>
            {
                card.ConsumesHistory=true;
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    int count=ElementalStreak((IPlayable)s,true);
                    for(int i=0;i<count && !c.BoardZone.IsFull;i++)
                        new SummonCopyTask(EntityType.SOURCE,side:SummonSide.RIGHT).Process(g,c,s,t,k);
                });
            });
            Add(100234,"WW_025",card =>
            {
                card.ConsumesHistory=true;
                card.Power.Aura=new AdaptiveCostEffect(p=>ElementalStreak(p,false));
            });
            Add(100288,"WW_026",card =>
            {
                card.ConsumesHistory=true;
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                    new DamageTask(1+ElementalStreak((IPlayable)s,true),EntityType.ENEMIES).Process(g,c,s,t,k));
            });
            Add(101876,"WW_427",card => card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    int shots=SpellDamageRules.Amount((IPlayable)s,10);
                    for(int i=0;i<shots&&g.State!=State.COMPLETE;i++)
                    {
                        ComplexTask.DamageRandomTargets(1,EntityType.ENEMIES,1).Process(g,c,s,t,k);
                        g.DeathProcessingAndAuraUpdate();
                    }
                    if(c.BoardZone.IsFull || g.State==State.COMPLETE) return;
                    var candidates=Cards.RandomPool(g,PoolDestination.Summon,s,c).All.Where(x=>x.Type==CardType.MINION && x.Cost==10).ToArray();
                    if(candidates.Length==0)return;
                    if(candidates.Length>1) g.OnRandomHappened(true);
                    new SummonTask(SummonSide.DEFAULT,candidates[g.Random.Next(candidates.Length)]).Process(g,c,s,t,k);
                }));
            Add(101880,"WW_430",card=>
            {
                card.ConsumesHistory=true;
                card.Power.Aura=new Aura(AuraType.HAND,Cost.Effect(EffectOperator.SUB_TO_ONE,4))
                {
                    Condition=new SelfCondition(p=>!p.Game.HistoryFacts.Query.StartedInDeck(p.Id,p.Controller.Id))
                };
            });
            Add(101962,"WW_430e",card=>{});
            Add(101851,"WW_422e",card=>card.Power.Enchant=new Enchant(Effects.SetCost(0)){UseScriptTag=true});
            Add(101852,"WW_422e2",card=>card.Power.Enchant=new Enchant(Effects.SetAttack(0),Effects.SetMaxHealth(0)){UseScriptTag=true});
            Add(101879,"WW_429",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var pool=c.DeckZone.Where(p=>p is Minion && p.Card.IsRace(Race.ELEMENTAL)).ToArray();
                if(pool.Length==0)return;
                if(pool.Length>1)g.OnRandomHappened(true);
                var drawn=Generic.Draw(c,pool[g.Random.Next(pool.Length)]) as Minion;
                if(drawn==null || drawn.Zone!=c.HandZone)return;
                int cost=(drawn.Cost+1)/2,attack=(drawn.AttackDamage+1)/2,health=Math.Max(1,(drawn.Health+1)/2);
                void Half(IPlayable m)
                {
                    Generic.AddEnchantmentBlock(g,Cards.FromId("WW_422e"),(IPlayable)s,m,cost);
                    Generic.AddEnchantmentBlock(g,Cards.FromId("WW_422e2"),(IPlayable)s,m,attack,health);
                }
                if(!c.HandZone.IsFull)Generic.Copy(c,s,drawn,Zone.HAND,initialize:Half);
                Half(drawn);
            }));
        }

        private static int MantleDiscount(IPlayable p)
        {
            var entered=p.Game.HistoryFacts.Query.LatestHandEntry(p.Id);
            if(entered==null)return 0;
            return p.Game.HistoryFacts.Query.Casts().Count(f=>f.Sequence>entered.Sequence
                && f.ControllerId==p.Controller.Id && f.CasterKind==HistoryCastKind.Player && f.Outcome==HistoryCastOutcome.Completed);
        }

        internal static int ElementalStreak(IPlayable p,bool excludePrimary)
        {
            var q=p.Game.HistoryFacts.Query;
            var primary=excludePrimary?q.LatestPlay(p.Id):null;
            var played=new HashSet<int>(q.Plays().Where(f=>f.ControllerId==p.Controller.Id && f.PlayId!=primary?.PlayId
                && (f.Races.Contains(Race.ELEMENTAL)||f.Races.Contains(Race.ALL))).Select(f=>f.Turn));
            int count=0;
            foreach(int turn in q.Events<TurnStartedFact>().Where(f=>f.ControllerId==p.Controller.Id)
                .Select(f=>f.Turn).Distinct().OrderByDescending(t=>t))
            {
                if(played.Contains(turn))count++;
                else if(turn!=p.Game.Turn || p.Controller!=p.Game.CurrentPlayer)break;
            }
            return count;
        }
    }
}
