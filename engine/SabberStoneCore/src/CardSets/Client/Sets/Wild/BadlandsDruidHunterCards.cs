using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsDruidHunterCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Reg(int dbf,string id,Action<Card> configure=null)=>register(dbf,id,card=>{
                card.Implemented=true; card.ExcludeFromLegacyRandomPools=true; configure?.Invoke(card);
            });
            void Power(int dbf,string id,ISimpleTask task,params PlayReq[] req)=>Reg(dbf,id,card=>{
                card.Power=new Power{PowerTask=task};
                if(req.Length>0)card.SetPlayRequirements(req.ToDictionary(x=>x,x=>x==PlayReq.REQ_NUM_MINION_SLOTS?1:0));
            });
            void Death(int dbf,string id,ISimpleTask task)=>Reg(dbf,id,card=>card.Power=new Power{DeathrattleTask=task});
            void Enchant(int dbf,string id,params IEffect[] effects)=>Reg(dbf,id,card=>card.Power=new Power{Enchant=new Enchant(effects)});
            Power(102434,"DEEP_029",new CustomTask((g,c,s,t,k)=>{
                if(c.RemainingMana!=0)return;
                int count=c.BaseMana;
                for(int i=0;i<count&&g.State!=State.COMPLETE;i++){
                    ComplexTask.DamageRandomTargets(1,EntityType.ENEMIES,1).Process(g,c,s,t,k);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));
            Power(101975,"WW_816",new CustomTask((g,c,s,t,k)=>{
                var ctx=new EffectContext(g,c.Id,s.Id);
                for(int i=0;i<2;i++){
                    var drawn=ctx.DrawWhere(p=>p.Card.IsRace(Race.DRAGON));
                    if(drawn?.Zone==c.HandZone)Buff(g,s,drawn,"WW_816e");
                }
            }));
            Enchant(102127,"WW_816e",Effects.Attack_N(1),Effects.Health_N(1));
            Reg(101977,"WW_816t");
            Reg(102001,"WW_827",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_END){
                TriggerSource=TriggerSource.FRIENDLY,SingleTask=new AddCardTo("WW_816t",EntityType.HAND)
            }});
            Power(101976,"WW_818",new DecisionSpellTask("wild/WW_818/v1",
                Offer(x=>x.Type==CardType.MINION&&x.Cost==2,PoolDestination.Summon),
                new CustomTask((g,c,s,t,k)=>{
                    if(c.BoardZone.IsFull||k.Playables.SingleOrDefault() is not Minion offer)return;
                    var result=(Minion)Entity.FromCard(c,offer.Card);
                    Buff(g,s,result,"WW_818e"); Generic.SummonBlock(g,result,-1,s);
                })),PlayReq.REQ_NUM_MINION_SLOTS);
            Enchant(101983,"WW_818e",Effects.SetAttack(1),Effects.SetMaxHealth(2));
            Reg(101051,"WW_819",card=>{
                card.PoweredUpWhen(Holding);card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                    if(Holding((IPlayable)s))Generic.ChangeManaCrystal(c,1,false);
                })};
            });
            Reg(101052,"WW_820",card=>{
                card.PoweredUpWhen(Holding);
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE_AND_DRAGON_IN_HAND,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_ENEMY_TARGET,0}});
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                    if(t is Minion&&Holding((IPlayable)s))new DamageTask(5,EntityType.TARGET).Process(g,c,s,t,k);
                })};
            });
            Reg(101369,"WW_821",card=>card.Power=new Power());
            ChooseOneOptions.Overrides["WW_821"]=new[]{"WW_821t1","WW_821t2"};
            Power(102003,"WW_821t1",GiveDragons(true));
            Power(102004,"WW_821t2",GiveDragons(false));
            Power(101053,"WW_822",new CustomTask((g,c,s,t,k)=>{
                int count=c.HandZone.Count(p=>p.Card.IsRace(Race.DRAGON));
                for(int i=0;i<count&&!c.BoardZone.IsFull;i++)Generic.Copy(c,s,(IPlayable)s,Zone.PLAY,preserveBoardMinionState:true);
            }));
            Reg(101057,"WW_825",card=>{
                card.ConsumesHistory=true;card.Power=new Power{Aura=new AdaptiveCostEffect(p=>
                    p.Game.HistoryFacts.Query.Summons().Count(f=>f.ControllerId==p.Controller.Id&&f.DefinitionKnown&&f.Definition.Materialize().IsRace(Race.DRAGON)))};
            });
            Reg(101978,"WW_826",card=>{
                card.PoweredUpWhen(Holding);card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                    if(Holding((IPlayable)s))c.UsedMana-=Math.Min(c.UsedMana,4);
                })};
            });
            Power(102151,"DEEP_001",new DecisionSpellTask("wild/DEEP_001/v1",
                Offer(x=>x.IsRace(Race.BEAST)),new CustomTask((g,c,s,t,k)=>{
                    var chosen=Take(c,k);k.Number=chosen?.Id??0;
                }),
                Offer(x=>x.IsRace(Race.UNDEAD)),new CustomTask((g,c,s,t,k)=>{
                    if(Take(c,k) is not Minion second||k.Number<=0||!g.IdEntityDic.TryGetValue(k.Number,out var p)||p is not Minion first||first.Zone!=c.HandZone)return;
                    int a=first.AttackDamage,h=first.BaseHealth;
                    Generic.AddEnchantmentBlock(g,Cards.FromId("DEEP_001e"),(IPlayable)s,first,num1:second.AttackDamage,num2:second.BaseHealth);
                    Generic.AddEnchantmentBlock(g,Cards.FromId("DEEP_001e"),(IPlayable)s,second,num1:a,num2:h);
                })));
            Reg(104522,"DEEP_001e",card=>card.Power=new Power{Enchant=new Enchant(Effects.SetAttack(0),Effects.SetMaxHealth(0)){UseScriptTag=true}});
            Power(102158,"DEEP_003",new CustomTask((g,c,s,t,k)=>{
                int amount=SpellDamageRules.Amount((IPlayable)s,1);
                new DamageTask(1,EntityType.TARGET,true).Process(g,c,s,t,k);
                RandomSummon(g,c,s,x=>x.Cost==amount);
            }),PlayReq.REQ_TARGET_TO_PLAY);
            Power(100171,"WW_806",new SummonTask("WW_806t",2));
            Reg(100185,"WW_806t");
            Death(100191,"WW_807",new CustomTask((g,c,s,t,k)=>{
                new EffectContext(g,c.Id,s.Id).DrawWhere(p=>p.Card.IsRace(Race.BEAST));
                foreach(var m in c.HandZone.OfType<Minion>().ToArray())Buff(g,s,m,"WW_807e");
            }));
            Enchant(101074,"WW_807e",Effects.Attack_N(1),Effects.Health_N(1));
            Death(100173,"WW_809",new CustomTask((g,c,s,t,k)=>{
                if(s is Minion m&&m.AttackDamage>=4)new SummonTask("WW_809",SummonSide.DEATHRATTLE).Process(g,c,s,t,k);
            }));
            Power(100174,"WW_810",new CustomTask((g,c,s,t,k)=>{
                if(t is not Minion m)return;
                var eligible=BonusEffects.Eligible(m);
                int index=0;
                if(eligible.Length>0){
                    BonusEffects.GiveRandom(m,(IPlayable)s,1);
                    var granted=eligible.FirstOrDefault(x=>BonusEffects.Active(m,x));
                    index=Array.IndexOf(ChameleonKeywords,granted);if(index<0)index=0;
                }
                Buff(g,s,m,"WW_810t"+(index+1)+"e1");
            }),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            int[] tokenDbfs={100175,100176,100177,100183,100184,101944,101945,101946};
            int[] enchDbfs={100187,100188,100189,101942,101943,101947,101948,101949};
            for(int i=0;i<tokenDbfs.Length;i++){
                string token="WW_810t"+(i+1);
                Reg(tokenDbfs[i],token);
                Reg(enchDbfs[i],token+"e1",card=>card.Power=new Power{
                    Enchant=new Enchant(Effects.Attack_N(3),Effects.Health_N(3)),DeathrattleTask=new SummonTask(token,SummonSide.DEATHRATTLE)
                });
            }
            Power(101950,"WW_811",new CustomTask((g,c,s,t,k)=>{
                var m=new EffectContext(g,c.Id,s.Id).DrawWhere(p=>p.Card.Type==CardType.MINION);
                if(m?.Zone==c.HandZone)Buff(g,s,m,"WW_811e");
            }));
            Reg(101951,"WW_811e",card=>card.Power=new Power{
                Enchant=new Enchant(Effects.Attack_N(1),Effects.Health_N(1)),DeathrattleTask=new AddCardTo("WW_811",EntityType.HAND)
            });
            Power(100178,"WW_812",new CustomTask((g,c,s,t,k)=>{
                foreach(var m in c.BoardZone.Interactable.ToArray())Buff(g,s,m,"WW_812e");
            }));
            Reg(100190,"WW_812e",card=>card.Power=new Power{Enchant=new Enchant(),DeathrattleTask=new CustomTask((g,c,s,t,k)=>RandomSummon(g,c,s,x=>x.IsRace(Race.BEAST)&&x.Cost<=3))});
            Reg(101953,"WW_813",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_ATTACK){
                TriggerSource=TriggerSource.HERO,SingleTask=new AddCardTo("CORE_DS1_185",EntityType.HAND)
            }});
            var spur=new CustomTask((g,c,s,t,k)=>{
                if(s is Minion m)RandomSummon(g,c,s,x=>x.IsRace(Race.BEAST)&&x.Cost==m.AttackDamage);
            });
            Reg(100179,"WW_814",card=>card.Power=new Power{PowerTask=spur,DeathrattleTask=spur});
        }
        private static readonly GameTag[] ChameleonKeywords={GameTag.DIVINE_SHIELD,GameTag.TAUNT,GameTag.RUSH,GameTag.WINDFURY,BonusEffects.Elusive,GameTag.POISONOUS,GameTag.LIFESTEAL,GameTag.REBORN};
        private static bool Holding(IPlayable p)=>LegacyPoweredUpRules.HoldingDragon(p);
        private static void Buff(Game g,IEntity s,IEntity t,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,t);
        private static IPlayable Take(Controller c,TaskStack k){
            var chosen=k.Playables.SingleOrDefault();if(chosen==null)return null;
            Generic.RemoveFromZone(c,chosen);return Generic.AddHandPhase(c,chosen)?chosen:null;
        }
        private static ISimpleTask Offer(Func<Card,bool> filter,PoolDestination destination=PoolDestination.Hand)=>new DiscoverThenContinueTask((g,c,s,k)=>{
            var pool=Cards.RandomPool(g,destination,s,c).ClassAndNeutral(c.HeroClass).Where(filter).ToList();
            var result=new List<Card>();if(pool.Count>3)g.OnRandomHappened(true);
            while(result.Count<3&&pool.Count>0){int i=g.Random.Next(pool.Count);result.Add(pool[i]);pool.RemoveAt(i);}
            return result.ToArray();
        },(source,offer)=>{if(source.Controller.Choice.HistoryDiscoverId==0)source.Game.Facts.MarkDiscover(source.Controller);});
        private static ISimpleTask GiveDragons(bool cheap)=>new CustomTask((g,c,s,t,k)=>{
            var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.DRAGON)&&(x.Cost<=5)==cheap).ToArray();
            for(int i=0;i<2&&!c.HandZone.IsFull&&pool.Length>0;i++){
                if(pool.Length>1)g.OnRandomHappened(true);Generic.AddHandPhase(c,Entity.FromCard(c,pool[g.Random.Next(pool.Length)]));
            }
        });
        private static void RandomSummon(Game g,Controller c,IEntity s,Func<Card,bool> filter){
            if(c.BoardZone.IsFull)return;
            var pool=Cards.RandomPool(g,PoolDestination.Summon,s,c).All.Where(x=>x.Type==CardType.MINION&&filter(x)).ToArray();
            if(pool.Length==0)return;if(pool.Length>1)g.OnRandomHappened(true);
            Generic.SummonBlock(g,(Minion)Entity.FromCard(c,pool[g.Random.Next(pool.Length)]),-1,s);
        }
    }
}
