using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Identity;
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
    internal static class BadlandsGangCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            CombatRules.ReplaceAttackHook = ReplaceAttack;
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure(card);
            });
            Add(98734,"WW_300",card=>card.Power.Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource=TriggerSource.OP_MINIONS,
                SingleTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(s is Minion spider && spider.Zone==c.BoardZone && !spider.IsDead && !spider.IsFrozen
                        && t is Minion prey && prey.Zone==c.Opponent.BoardZone && !prey.IsDead && !prey.Untouchable)
                        PastColossalCombat.Force(spider,prey);
                })
            });
            Add(100641,"WW_359",card=>
            {
                card.PoweredUpWhen(LowHealth);
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(!LowHealth((IPlayable)s)||c.BoardZone.IsFull)return;
                    var jail=(BoardObject)Entity.FromCard(c,Cards.FromId("WW_359t"));
                    Generic.PlayLocation(c,g,jail,-1,true);
                });
            });
            Add(103339,"WW_359t",card=>card.Power.LocationActivation=new LocationActivation
            {
                Target=LocationTargetKind.Minion,
                Task=new CustomTask((g,c,s,t,k)=>
                {
                    if(t is Minion m)DormantRules.Make(m,3,null,s);
                })
            });
            Add(101549,"WW_418",card=>card.Power.Trigger=ForgetfulRules.Trigger());
            Add(101550,"WW_419",card=>{});
            Add(101972,"WW_419e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(3)){IsOneTurnEffect=true});
            Add(101551,"WW_420",card=>card.Power.Trigger=new Trigger(TriggerType.ATTACK)
            {
                TriggerSource=TriggerSource.SELF,
                SingleTask=new CustomTask((g,c,s,t,k)=>
                {
                    var ace=(Minion)s;g.OnRandomHappened(true);
                    if(g.Random.Next(2)==0)ace.HasDivineShield=true;else ace.HasLifeSteal=true;
                })
            });
            Add(101555,"WW_421",card=>{card.ConsumesHistory=true;card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var gang=new[]{"WW_418","WW_419","WW_420"};
                foreach(var id in gang)
                {
                    var dead=g.HistoryFacts.Query.Deaths().FirstOrDefault(f=>f.ControllerId==c.Id&&f.DefinitionKnown&&Cards.FromAssetId(f.DbfId).IsSameCardAs(Cards.FromId(id)));
                    if(dead!=null&&!c.BoardZone.IsFull)
                    {
                        var copy=(Minion)Entity.FromCard(c,Cards.FromId(id));
                        copy.HasWindfury=true;
                        Generic.SummonBlock(g,copy,-1,s);
                    }
                }
            });});
            Add(101881,"WW_431",card=>
            {
                card.Power.Trigger=new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask((g,c,s,t,k)=>
                    {
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1]+=2;
                        for(int i=0;i<2;i++)Generic.AddEnchantmentBlock(g,Cards.FromId("WW_431e"),(IPlayable)s,s);
                    })
                };
                card.Power.DeathrattleTask=new CustomTask((g,c,s,t,k)=>
                    new EnqueueTask(s[GameTag.TAG_SCRIPT_DATA_NUM_1],ComplexTask.DamageRandomTargets(1,EntityType.ENEMIES,1)).Process(g,c,s,t,k));
            });
            Add(101882,"WW_431e",card=>{});
            Add(101877,"WW_428",card=>
            {
                card.PoweredUpWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
                card.Power.PowerTask=new DecisionBattlecryTask("wild/WW_428/v1",
                    new DiscoverThenContinueTask((g,c,s,k)=>
                    {
                        if(!LegacyPoweredUpRules.PlayedElementalLastTurn((IPlayable)s))return Array.Empty<Card>();
                        var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.ELEMENTAL)&&!x.Id.StartsWith("WW_")&&!x.Id.StartsWith("DEEP_")).Distinct(CardIdentity.Comparer).ToList();
                        return DiscoverRealRules.Take(pool,3,g).ToArray();
                    },markDiscover:true),new AddStackTo(EntityType.HAND));
            });
        }
        private static bool LowHealth(IPlayable p)=>p.Controller.Hero.Health<=20;

        internal static bool ReplaceAttack(ICharacter source,bool forced)
        {
            if(source is not Minion rider||rider.Card.Id!="WW_419"||rider.IsSilenced)return false;
            var g=source.Game;g.OnRandomHappened(true);
            if(g.Random.Next(2)==0)return false;
            var target=(ICharacter)g.CurrentEventData.EventTarget;
            rider.IsAttacking=false;target.IsDefending=false;
            if(!forced)
            {
                rider.NumAttacksThisTurn++;
                if(rider.NumAttacksThisTurn>=CombatRules.AttackLimit(rider))rider.IsExhausted=true;
            }
            Generic.AddEnchantmentBlock(g,Cards.FromId("WW_419e"),rider,rider.Controller.Hero);
            return true;
        }
    }
}
