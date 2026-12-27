using System;
using System.Collections.Generic;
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
namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
 internal static partial class MarchLichKingRemainingCards
 {
  private static void Neutral(Action<int,string,Action<Card>> r)
  {
   R(r,78329,"RLK_029",card=>Death(card,RandomEnemyDamage(4)));
   R(r,78607,"RLK_070",card=>Death(card,new SummonTask("RLK_070t")));
   R(r,79790,"RLK_104",card=>Power(card,Dmg(2,EntityType.ALLMINIONS_NOSOURCE)));
   R(r,80019,"RLK_113",card=>Death(card,new CustomTask((g,c,s,t,k)=>{if(g.CurrentPlayer==c.Opponent)Dmg(3,EntityType.OP_HERO).Process(g,c,s,t,k);})));
   R(r,80084,"RLK_117",card=>Triggered(card,TriggerType.AFTER_ATTACK,TriggerSource.SELF,new DestroyTask(EntityType.SOURCE)));
   R(r,80087,"RLK_119",card=>{card.SetPlayRequirements(new Dictionary<PlayReq,int>{[PlayReq.REQ_TARGET_IF_AVAILABLE]=0,[PlayReq.REQ_MINION_TARGET]=0,[PlayReq.REQ_FRIENDLY_TARGET]=0,[PlayReq.REQ_TARGET_WITH_RACE]=(int)Race.UNDEAD});Power(card,new CustomTask((g,c,s,t,k)=>{if(Alive(t as Minion))t[GameTag.REBORN]=1;}));});
   R(r,86559,"RLK_219",card=>{card.PoweredUpWhen(GlowSix);Power(card,new CustomTask((g,c,s,t,k)=>new HealTask(c.BaseMana>=6?6:3,EntityType.FRIENDS).Process(g,c,s,t,k)));});
   R(r,86572,"RLK_220",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.ATTACK){TriggerSource=TriggerSource.SELF,FastExecution=true,SingleTask=Dmg(2,EntityType.OP_HERO)}});
   R(r,86573,"RLK_221",card=>{card.PoweredUpWhen(GlowFive);ManathirstRules.Declare(card,new CustomTask((g,c,s,t,k)=>{
    if(c.BaseMana<5)return;var chosen=Pick(g,Cards.RandomPool(g,PoolDestination.Summon,s,c).All.Where(e=>e.Type==CardType.MINION&&e.Cost==(c.BaseMana>=10?8:3)));if(chosen!=null)new SummonTask(chosen.Id).Process(g,c,s,t,k);
   }));});
   R(r,82689,"RLK_518",card=>{card.PoweredUpWhen(ManathirstRules.Active);ManathirstRules.Declare(card,ComplexTask.Create(Grant("RLK_518e",EntityType.SOURCE),new CustomTask((g,c,s,t,k)=>{if(s is Minion m)m.HasDivineShield=true;})));});
   R(r,86556,"RLK_518e",card=>Enchant(card,Effects.Attack_N(2),Effects.Health_N(2)));
   R(r,86228,"RLK_590",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>Math.Max(0,p.Controller.HandZone.Count-(p.Zone==p.Controller.HandZone?1:0))),PowerTask=new CustomTask((g,c,s,t,k)=>{
    var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(e=>e.Type==CardType.SPELL).ToArray();int attempts=c.HandZone.FreeSpace;for(int i=0;i<attempts&&!c.HandZone.IsFull;i++)if(Give(c,s,Pick(g,pool))==null)break;
   })});
   var invincible=new CustomTask((g,c,s,t,k)=>{var ally=Pick(g,c.BoardZone.Interactable.Where(m=>Alive(m)&&m.Id!=s.Id&&m.Card.IsRace(Race.UNDEAD)));if(ally!=null)Buff(g,s,ally,"RLK_592e");});
   R(r,86367,"RLK_592",card=>card.Power=new Power{PowerTask=invincible,DeathrattleTask=invincible});
   R(r,86369,"RLK_592e",card=>Enchant(card,Effects.Attack_N(5),Effects.Health_N(5),new Effect(GameTag.TAUNT,EffectOperator.SET,1)));
   R(r,86383,"RLK_593",card=>Power(card,new CustomTask((g,c,s,t,k)=>{foreach(var m in c.DeckZone.OfType<Minion>().ToArray())Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_593e"),(IPlayable)s,m,m.AttackDamage,m.Health);})));
   R(r,86384,"RLK_593e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0)){UseScriptTag=true}});
   R(r,85048,"RLK_653",card=>Death(card,new CustomTask((g,c,s,t,k)=>{var ally=Pick(g,c.BoardZone.Interactable.Where(Alive));if(ally!=null)Buff(g,s,ally,"RLK_653e");})));
   R(r,86167,"RLK_653e",card=>Death(card,new SummonTask("RLK_653")));
   R(r,93434,"RLK_677",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TARGET){TriggerSource=TriggerSource.ENEMY,Condition=SelfCondition.IsSpellTargetingMinion,SingleTask=new CustomTask((g,c,s,t,k)=>{if(Alive(s as Minion)&&t is Spell&&t.CardTarget!=s.Id)t.CardTarget=s.Id;})}});
   R(r,84370,"RLK_824",card=>Triggered(card,TriggerType.AFTER_SUMMON,TriggerSource.MINIONS_EXCEPT_SELF,new CustomTask((g,c,s,t,k)=>{var summoned=t as Minion??g.CurrentEventData?.EventSource as Minion;if(Alive(summoned)&&summoned.Card.IsRace(Race.UNDEAD))Buff(g,s,summoned,"RLK_824e");})));
   R(r,84371,"RLK_824e",card=>Enchant(card,Effects.Attack_N(1)));
   R(r,84692,"RLK_830",card=>Death(card,new CustomTask((g,c,s,t,k)=>{var donor=new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(e=>e.Card.Type==CardType.MINION&&!e.Card.IsSameCardAs(s.Card)&&e.Card.IsRace(Race.UNDEAD));if(donor is Minion&&!c.BoardZone.IsFull)Generic.Copy(c,s,donor,Zone.PLAY);})));
   R(r,84856,"RLK_831",card=>Death(card,new CustomTask((g,c,s,t,k)=>{var donor=Pick(g,c.Opponent.HandZone.OfType<Minion>());if(donor!=null)Generic.ChangeEntityBlock(c.Opponent,donor,Cards.FromId("RLK_831"),true);})));
   R(r,85152,"RLK_833",card=>Death(card,new SummonTask("RLK_833t")));
   R(r,85153,"RLK_833t");
   R(r,85154,"RLK_834",card=>{card.ConsumesHistory=true;card.PoweredUpWhen(UndeadDeathRules.Satisfied);Power(card,new DecisionBattlecryTask("client/RLK_834/v1",new DiscoverThenContinueTask(CardType.SPELL),new CustomTask((g,c,s,t,k)=>{
    var chosen=k.Playables?.LastOrDefault();if(chosen==null)return;Generic.RemoveFromZone(c,chosen);if(Generic.AddHandPhase(c,chosen)&&UndeadDeathRules.Satisfied((IPlayable)s))Buff(g,s,chosen,"RLK_834e");
   })));});
   R(r,85155,"RLK_834e",card=>Enchant(card,Effects.ReduceCost(2)));
   R(r,90850,"RLK_867",card=>{Target(card,true,true,true);Power(card,new CustomTask((g,c,s,t,k)=>{if(t!=null)Buff(g,s,t,"RLK_867e");}));});
   R(r,96192,"RLK_867e",card=>Death(card,new SummonTask("RLK_018t")));
   R(r,80537,"RLK_900",card=>Power(card,new DestroyTask(EntityType.SOURCE)));
   R(r,84243,"RLK_914",card=>Death(card,new CustomTask((g,c,s,t,k)=>Give(c,s,Pick(g,Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(e=>e.Type==CardType.SPELL&&e[GameTag.SPELL_SCHOOL]==6))))));
   R(r,84387,"RLK_915",card=>{
    bool Dragon(Controller c,IEntity s)=>c.HandZone.Any(e=>e.Id!=s.Id&&e.Card.IsRace(Race.DRAGON));
    Target(card,optional:true);card.TargetingAvailabilityPredicate=(c,definition)=>c.HandZone.Count(e=>e.Card.IsRace(Race.DRAGON))>(definition.IsRace(Race.DRAGON)?1:0);card.PoweredUpWhen(GlowDragon);
    Power(card,new CustomTask((g,c,s,t,k)=>{if(t!=null&&Dragon(c,s))Dmg(3,EntityType.TARGET).Process(g,c,s,t,k);}));
   });
   R(r,84765,"RLK_926",card=>Triggered(card,TriggerType.TURN_END,TriggerSource.FRIENDLY,Dmg(2,EntityType.HERO)));
   R(r,85597,"RLK_950",card=>{Target(card,true,true,enemy:true);Power(card,new CustomTask((g,c,s,t,k)=>{if(!Alive(t as Minion))return;var outgoing=(Minion)t;var incoming=Pick(g,outgoing.Controller.DeckZone.OfType<Minion>());if(incoming!=null)SwapRules.ExchangeBoardAndDeck(outgoing,incoming,s);}));});
   R(r,85604,"RLK_951",card=>{Target(card,true,true,enemy:true);card.PoweredUpWhen(ManathirstRules.Active);Power(card,new CustomTask((g,c,s,t,k)=>{if(!Alive(t as Minion))return;if(ManathirstRules.Active((IPlayable)s))new SilenceTask(EntityType.TARGET).Process(g,c,s,t,k);ComplexTask.Freeze(EntityType.TARGET).Process(g,c,s,t,k);}));});
   R(r,85621,"RLK_952",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.PREDAMAGE){TriggerSource=TriggerSource.OP_MINIONS,FastExecution=true,SingleTask=new CustomTask((g,c,s,t,k)=>{if(Alive(s as Minion)&&g.CurrentPlayer==c&&g.CurrentEventData?.EventNumber>0)g.CurrentEventData.EventNumber=DamageArithmetic.Double(g.CurrentEventData.EventNumber,1);})}});
   R(r,85640,"RLK_955",card=>{card.PoweredUpWhen(ManathirstRules.Active);ManathirstRules.Declare(card,Grant("RLK_955e",EntityType.SOURCE));});
   R(r,85642,"RLK_955e",card=>Enchant(card,Effects.Attack_N(2),Effects.Health_N(2)));
   R(r,85651,"RLK_957",card=>Death(card,new CustomTask((g,c,s,t,k)=>{var ally=Pick(g,c.BoardZone.Interactable.Where(m=>Alive(m)&&m.Card.IsRace(Race.UNDEAD)));if(ally!=null)Buff(g,s,ally,"RLK_957e");})));
   R(r,86558,"RLK_957e",card=>Enchant(card,Effects.Attack_N(2),Effects.Health_N(1)));
   R(r,87301,"RLK_970",card=>Triggered(card,TriggerType.PLAY_MINION,TriggerSource.MINIONS,new CustomTask((g,c,s,t,k)=>{var played=t as Minion??g.CurrentEventData?.EventSource as Minion;if(played?.Id!=s.Id&&Alive(played))Buff(g,s,played,"RLK_970e");})));
   R(r,87302,"RLK_970e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(1),Effects.Health_N(1)),DeathrattleTask=new SummonTask("RLK_970t")});
   R(r,87303,"RLK_970t");
   R(r,90325,"NX2_032",card=>Death(card,new CustomTask((g,c,s,t,k)=>{int amount=c.RemainingMana;if(amount<=0)return;Generic.SpendMana(c,(IPlayable)s,amount);if(!c.BoardZone.IsFull)new SummonTask("RLK_018t",Math.Min(amount,c.BoardZone.FreeSpace)).Process(g,c,s,t,k);})));
   R(r,87317,"NX2_050");
   R(r,94889,"NX2_051",card=>{card.PoweredUpWhen(ManathirstRules.Active);ManathirstRules.Declare(card,new CustomTask((g,c,s,t,k)=>s[GameTag.REBORN]=1));});
  }
 }
}
