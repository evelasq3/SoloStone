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
    internal static class BadlandsPriestPaladinCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            PlayLockRules.BlocksPlayHook = target => target.Card.Id == "WW_337t";
            void R(int dbf,string id,Action<Card> configure=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure?.Invoke(card);
            });
            R(102424,"DEEP_024",card=>{
                Target(card,optional:true);card.PoweredUpWhen(QuickdrawRules.Active);
                card.SourceTargetingPredicate=(source,target)=>QuickdrawRules.Active(source);
                QuickdrawRules.Declare(card,new DamageTask(5,EntityType.TARGET));
            });
            R(102425,"DEEP_024t",card=>{Target(card);card.Power.PowerTask=new DamageTask(5,EntityType.TARGET);});
            R(102423,"DEEP_025",card=>{Target(card,minion:true);card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(t is not Minion m)return;
                if(!c.HandZone.IsFull)Generic.Copy(c,s,m,Zone.HAND);
                if(!c.DeckZone.IsFull)Generic.Copy(c,s,m,Zone.DECK);
                if(!c.BoardZone.IsFull)Generic.Copy(c,s,m,Zone.PLAY,preserveBoardMinionState:true);
            });});
            R(102426,"DEEP_026",card=>card.Power.PowerTask=new DecisionSpellTask("wild/DEEP_026/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions,DiscoverEntityAction.Select,markDiscover:true),
                new CustomTask((g,c,s,t,k)=>{
                    var chosen=k.Playables.LastOrDefault();if(chosen?.Zone!=c.DeckZone)return;
                    int amount=chosen.Cost;Generic.Draw(c,chosen);
                    HealingRules.Heal((IPlayable)s,new[]{(ICharacter)c.Hero},amount);
                })));
            R(101109,"WW_051",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                for(int i=0;i<3;i++){
                    if(!c.BoardZone.IsFull){
                        var m=(Minion)Entity.FromCard(c,Cards.FromId("WW_051t"));m[GameTag.RUSH]=1;
                        Generic.SummonBlock(g,m,-1,s);
                    }
                    if(!c.Opponent.BoardZone.IsFull)
                        Generic.SummonBlock(g,(Minion)Entity.FromCard(c.Opponent,Cards.FromId("WW_051t")),-1,s);
                }
            }));
            R(101431,"WW_051t");
            R(101110,"WW_052",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                int count=SummonLightbugs(g,c,s,10);Bottle(c,s,"WW_052t2",10-count);
            }));
            R(102058,"WW_052t");
            R(102057,"WW_052t2",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>SummonLightbugs(g,c,s,s[GameTag.TAG_SCRIPT_DATA_NUM_1])));
            R(101382,"WW_053",card=>{
                card.ConsumesHistory=true;
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                    foreach(var play in g.HistoryFacts.Query.Plays(g.HistoryFacts.Query.PreviousTurnOf(c.Opponent.Id))
                        .Where(f=>f.ControllerId==c.Opponent.Id&&f.DefinitionKnown))
                    {
                        if(c.HandZone.IsFull)break;
                        Generic.AddHandPhase(c,Entity.FromCard(c,play.Definition.Materialize(),new EntityData{[GameTag.DISPLAYED_CREATOR]=s.Id}));
                    }
                });
            });
            R(100118,"WW_335",card=>card.Power.PowerTask=new AddEnchantmentTask("WW_335e",EntityType.CONTROLLER));
            R(100119,"WW_335e",card=>card.Power.Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){
                Condition=new SelfCondition(Holy),RemoveTrigger=(TriggerType.CAST_SPELL,new SelfCondition(Holy))
            });
            R(100124,"WW_337",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(c.StartedWithoutDuplicates)BadlandsMirageRules.Create(c,(IPlayable)s);
            }));
            R(101444,"WW_337e",card=>card.Power=new Power{Trigger=new MultiTrigger(
                new Trigger(TriggerType.TURN_START){SingleTask=new CustomTask((g,c,s,t,k)=>BadlandsMirageRules.Tick((Enchantment)s))},
                new Trigger(TriggerType.AFTER_PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>BadlandsMirageRules.AfterPlay((Enchantment)s,g.CurrentEventData?.EventSource as IPlayable??t))})});
            R(101422,"WW_337t");
            R(100195,"WW_341",card=>AuraSpellRules.Declare(card,aura:new Aura(AuraType.BOARD,"WW_341e"){
                Restless=true,Condition=new SelfCondition(m=>m.Controller.BoardZone.FirstInteractable==m)
            }));
            R(101931,"WW_341e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(2),Effects.Lifesteal));
            R(100285,"WW_345",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                for(int i=1;i<=8;i++){
                    var bandit=Entity.FromCard(c,Cards.FromId("WW_345t"+i),new EntityData{[GameTag.DISPLAYED_CREATOR]=s.Id});
                    if(!c.HandZone.IsFull)Generic.AddHandPhase(c,bandit);
                    else if(!c.BoardZone.IsFull)Generic.SummonBlock(g,(Minion)bandit,-1,s);
                }
            }));
            R(102920,"WW_345t1");R(102921,"WW_345t2");R(102922,"WW_345t3");R(102924,"WW_345t4");
            R(102926,"WW_345t5");R(102927,"WW_345t6");R(102928,"WW_345t7");R(102929,"WW_345t8");
            R(101481,"WW_381",card=>{
                card.Power.PowerTask=new DamageTask(4,EntityType.SOURCE);
                HealingRules.DeclareOverheal(card,new DamageTask(2,EntityType.OP_MINIONS));
            });
            R(101955,"WW_384",card=>{
                card.PoweredUpWhen(QuickdrawRules.Active);
                card.Power.PowerTask=new DecisionBattlecryTask("wild/WW_384/v1",
                    new DiscoverThenContinueTask((g,c,s,k)=>Sample(g,(QuickdrawRules.Played((IPlayable)s)?c.Opponent:c).DeckZone.OfType<Spell>()
                        .GroupBy(x=>x.Card.Identity).Select(gr=>gr.First().Card),3),
                        (s,offer)=>{
                            var owner=QuickdrawRules.Played((IPlayable)s)?s.Controller.Opponent:s.Controller;
                            var original=Pick(s.Game,owner.DeckZone.OfType<Spell>().Where(spell=>spell.Card.Identity==offer.Card.Identity));
                            if(original!=null){offer[DiscoverRealRules.BoundEntity]=original.Id;DiscoverRealRules.CopyDisplay(offer,original);}
                            DiscoverRealRules.PrepareDiscover(s,offer);
                        }),
                    new CustomTask((g,c,s,t,k)=>{
                        var proxy=k.Playables.LastOrDefault();if(proxy==null||!g.IdEntityDic.TryGetValue(proxy[DiscoverRealRules.BoundEntity],out var original))return;
                        if(original.Zone==c.DeckZone)Generic.Draw(c,original);
                        else if(original.Zone==c.Opponent.DeckZone)Generic.DrawFrom(c,c.Opponent,original);
                    }));
            });
            R(101958,"WW_387",card=>{
                card.ConsumesHistory=true;card.Power.Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Plays().Count(f=>f.ControllerId==p.Controller.Id&&f.PaidCost==1));
            });
            R(101989,"WW_392",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                if(!c.StartedWithoutDuplicates)return;
                foreach(var minion in Sample(g,c.DeckZone.OfType<Minion>(),4)){
                    if(c.BoardZone.IsFull)break;
                    Generic.Copy(c,s,minion,Zone.PLAY,initialize:p=>Generic.AddEnchantmentBlock(g,Cards.FromId("WW_392e"),(IPlayable)s,p));
                }
            }));
            R(101990,"WW_392e",card=>card.Power.Enchant=new Enchant(Effects.SetAttack(5),Effects.SetMaxHealth(5)));
            R(102051,"WW_393",card=>{Target(card,minion:true,enemy:true);card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Shadeleaf(g,c,s,t,10,true));});
            R(102056,"WW_393t",card=>{Target(card,minion:true,enemy:true);card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Shadeleaf(g,c,s,t,s[GameTag.TAG_SCRIPT_DATA_NUM_1],false));});
            R(102052,"WW_394",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                foreach(var held in c.HandZone.Where(p=>p.Cost==1).ToArray()){
                    if(c.HandZone.IsFull)break;Generic.Copy(c,s,held,Zone.HAND);
                }
            }));
            R(102054,"WW_395",card=>{Target(card,damaged:true);card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Springwater(c,s,t,8,true));});
            R(102055,"WW_395t",card=>{Target(card,damaged:true);card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Springwater(c,s,t,s[GameTag.TAG_SCRIPT_DATA_NUM_1],false));});
            R(104999,"WW_600",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>{
                var minion=Pick(g,c.Opponent.HandZone.OfType<Minion>());if(minion==null||c.BoardZone.IsFull)return;
                Generic.Copy(c,s,minion,Zone.PLAY,initialize:p=>Generic.AddEnchantmentBlock(g,Cards.FromId("WW_600e"),(IPlayable)s,p));
            }));
            R(105000,"WW_600e",card=>card.Power.Enchant=new Enchant(Effects.SetAttack(4),Effects.SetMaxHealth(4)));
        }
        private static bool Holy(IPlayable source)=>source is Spell&&source.Card[GameTag.SPELL_SCHOOL]==5;
        private static void Target(Card c,bool minion=false,bool enemy=false,bool damaged=false,bool optional=false){
            var req=new Dictionary<PlayReq,int>{{optional?PlayReq.REQ_TARGET_IF_AVAILABLE:PlayReq.REQ_TARGET_TO_PLAY,0}};
            if(minion)req[PlayReq.REQ_MINION_TARGET]=0;if(enemy)req[PlayReq.REQ_ENEMY_TARGET]=0;if(damaged)req[PlayReq.REQ_DAMAGED_TARGET]=0;
            c.SetPlayRequirements(req);
        }
        private static T Pick<T>(Game g,IEnumerable<T> items) where T:class=>Sample(g,items,1).FirstOrDefault();
        private static T[] Sample<T>(Game g,IEnumerable<T> items,int count){
            var pool=items.ToList();var result=new List<T>();
            while(result.Count<count&&pool.Count>0){int i=pool.Count==1?0:g.Random.Next(pool.Count);if(pool.Count>1)g.OnRandomHappened(true);result.Add(pool[i]);pool.RemoveAt(i);}
            return result.ToArray();
        }
        private static int SummonLightbugs(Game g,Controller c,IEntity s,int amount){
            int count=0;for(;count<amount&&!c.BoardZone.IsFull;count++)Generic.SummonBlock(g,(Minion)Entity.FromCard(c,Cards.FromId("WW_052t")),-1,s);
            return count;
        }
        private static void Bottle(Controller c,IEntity source,string id,int amount){
            if(amount<=0||c.HandZone.IsFull)return;
            Generic.AddHandPhase(c,Entity.FromCard(c,Cards.FromId(id),new EntityData{[GameTag.TAG_SCRIPT_DATA_NUM_1]=amount,[GameTag.DISPLAYED_CREATOR]=source.Id}));
        }
        private static void Shadeleaf(Game g,Controller c,IEntity s,IPlayable target,int amount,bool bottle){
            if(target is not Minion m)return;
            int damage=SpellDamageRules.Amount((IPlayable)s,amount),remaining=m.HasDivineShield?0:Math.Max(0,damage-m.Health);
            m.TakeDamage((IPlayable)s,damage,outgoingApplied:true);
            if(bottle)Bottle(c,s,"WW_393t",remaining);
        }
        private static void Springwater(Controller c,IEntity s,IPlayable target,int amount,bool bottle){
            if(target is not ICharacter character)return;
            int heal=HealingRules.Amount((IPlayable)s,amount);int excess=Math.Max(0,heal-character.Damage);
            HealingRules.Heal((IPlayable)s,new[]{character},heal,alreadyScaled:true);
            if(bottle)Bottle(c,s,"WW_395t",excess);
        }
    }
}
