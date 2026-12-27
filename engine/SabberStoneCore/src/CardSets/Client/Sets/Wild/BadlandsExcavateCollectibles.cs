using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsExcavateCollectibles
    {
        private static bool Powered(IPlayable p) => ExcavateRules.Twice(p.Controller);
        private static ISimpleTask Dig() => new CustomTask((g,c,s,t,stack) => ExcavateRules.Dig(c,s));
        private static ISimpleTask WhenTwice(ISimpleTask task) => new CustomTask((g,c,s,t,stack) => {
            if (ExcavateRules.Twice(c)) task.Process(g,c,s,t,stack);
        });

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Reg(int dbf,string id, Action<Card> configure) => register(dbf,id,card => {
                card.Implemented = true; card.ExcludeFromLegacyRandomPools = true;
                if (id is "WW_349" or "WW_356" or "WW_432" or "WW_437" or "DEEP_007") card.PoweredUpWhen(Powered);
                if (id == "WW_417") card.PoweredUpWhen(QuickdrawRules.Active);
                configure(card);
            });
            void Power(int dbf,string id, ISimpleTask task, params PlayReq[] req) => Reg(dbf,id,card => {
                card.Power = new Power { PowerTask = task };
                if(req.Length > 0) card.SetPlayRequirements(req.ToDictionary(r=>r,_=>0));
            });
            void Death(int dbf,string id, ISimpleTask task) => Reg(dbf,id,card=>card.Power=new Power { DeathrattleTask=task });
            void Enchant(int dbf,string id,params IEffect[] effects) => Reg(dbf,id,card=>card.Power=new Power { Enchant=new Enchant(effects) });
            Power(98762,"WW_001",Dig());
            Power(98768,"WW_002",Dig());
            Reg(98769,"WW_003",card=>card.Power=new Power { Aura=new Aura(AuraType.HAND,Effects.ReduceCost(1)) {
                Condition=new SelfCondition(p=>p.Card[(GameTag)3114]>0 || p.Card[(GameTag)2905]>0 || p.Card[(GameTag)1720]>0 || p.Card.Rarity==Rarity.LEGENDARY)
            }});
            Enchant(103338,"WW_003e",Effects.ReduceCost(1));
            Power(99221,"WW_009",ComplexTask.Create(ComplexTask.Freeze(EntityType.TARGET),Dig()),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_ENEMY_TARGET);
            Power(99957,"WW_322",new CustomTask((g,c,s,t,stack)=>{
                var reward=ExcavateRules.Dig(c,s);
                if(reward!=null) Generic.AddEnchantmentBlock(g,Cards.FromId("WW_001t14e"),(IPlayable)s,reward);
            }));
            Death(99959,"WW_324",new CustomTask((g,c,s,t,stack)=>c[ExcavateRules.PendingBonesTag]++));
            Enchant(99960,"WW_324e");
            Power(100114,"WW_334",ComplexTask.Create(new ArmorTask(6),Dig()));
            Power(100546,"WW_349",new CustomTask((g,c,s,t,stack)=>{
                var minions=c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m=>!m.IsDead).ToArray();
                if(minions.Length<2)return;
                if(g.History)g.PowerHistory.TargetRange(minions.Select(m=>m.Id));
                var survivor=ExcavateRules.Twice(c)&&s is Minion m&&minions.Contains(m)?m:CombatRules.BrawlSurvivor(g,minions);
                foreach(var victim in minions.Where(x=>x!=survivor)){ DeathContextRules.RecordDestroy(victim,(IPlayable)s);victim.Destroy(); }
            }));
            Power(100595,"WW_352",ComplexTask.Create(new DamageTask(3,EntityType.TARGET,true),Dig()),PlayReq.REQ_TARGET_TO_PLAY);
            Power(100616,"WW_356",WhenTwice(new CustomTask((g,c,s,t,stack)=>{
                var actor=Enchantment.GetInstance(c,(IPlayable)s,c,Cards.FromId("WW_356e"));
                CostRules.AddNextCardRule(c,expiryTurn:g.Turn,enchantmentId:actor.Id,reduction:7);
            })));
            Enchant(104459,"WW_356e");
            Reg(101454,"WW_375",card=>card.Dormant=new DormantDefinition(6,"WW_375e","WW_375e2"));
            Enchant(103568,"WW_375e"); Enchant(103569,"WW_375e2");
            Power(101464,"WW_378",new CustomTask((g,c,s,t,stack)=>{
                if(t is not Minion m)return;
                new DamageTask(1,EntityType.TARGET,true).Process(g,c,s,t,stack);
                if(m.IsDead)ExcavateRules.Dig(c,s);
            }),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Power(101480,"WW_380",ComplexTask.Create(new DestroyTask(EntityType.TARGET),Dig()),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET,PlayReq.REQ_ENEMY_TARGET,PlayReq.REQ_DAMAGED_TARGET);
            Death(100937,"WW_412",Dig());
            Reg(100938,"WW_413",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0},{PlayReq.REQ_ENEMY_TARGET,0},{PlayReq.REQ_MINION_TARGET,0}});
                card.TargetingAvailabilityPredicate=(c,_)=>ExcavateRules.Twice(c);
                card.PoweredUpWhen(Powered);
                card.Power=new Power { PowerTask=WhenTwice(new DestroyTask(EntityType.TARGET)) };
            });
            Reg(100944,"WW_417",card=>{
                card.Power=new Power {PowerTask=Dig(),DeathrattleTask=Dig()};
                QuickdrawRules.Declare(card,Dig());
            });
            Power(101875,"WW_426",new CustomTask((g,c,s,t,stack)=>{
                ExcavateRules.Dig(c,s);
                int count=c.HandZone.Count;
                for(int i=0;i<count;i++){
                    ComplexTask.DamageRandomTargets(1,EntityType.ENEMIES,1).Process(g,c,s,t,stack);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));
            Power(101939,"WW_432",WhenTwice(new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<2&&!c.SecretZone.IsFull;i++){
                    var pool=Cards.RandomPool(g,PoolDestination.Other,s,c).All.Where(x=>x.Class==CardClass.MAGE&&x.IsSecret&&!c.SecretZone.HasSameCard(x)).ToArray();
                    if(pool.Length==0)break;if(pool.Length>1)g.OnRandomHappened(true);
                    AutoPlayRules.Play(Entity.FromCard(c,pool[g.Random.Next(pool.Length)]),s);
                }
            })));
            Power(103463,"WW_437",WhenTwice(new SummonTask("WW_437t",6)));
            Death(102904,"WW_442",Dig());
            Power(102163,"DEEP_007",WhenTwice(new CustomTask((g,c,s,t,stack)=>{
                foreach(var m in c.Opponent.BoardZone.Interactable.ToArray())
                    Generic.TransformBlock(c.Opponent,Cards.FromId("LOEA10_3"),m);
            })));
            Power(102173,"DEEP_009",ComplexTask.Create(new DamageTask(8,EntityType.TARGET,true),Dig()),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Power(104526,"DEEP_018",ComplexTask.Create(new SetGameTagTask(GameTag.DIVINE_SHIELD,1,EntityType.TARGET),Dig()),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Power(102728,"DEEP_033",new CustomTask((g,c,s,t,stack)=>{
                if(s is Minion m && m.Zone==c.BoardZone)BonusEffects.GiveRandom(m,(IPlayable)s,2);
                ExcavateRules.Dig(c,s);
            }));
        }
    }
}
