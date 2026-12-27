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
 internal static partial class MarchLichKingRemainingCards
 {
  private static void Warlock(Action<int,string,Action<Card>> r)
  {
   R(r,84238,"RLK_531",card=>{card.ConsumesHistory=true;Power(card,new CustomTask((g,c,s,t,k)=>{
    var death=Pick(g,g.HistoryFacts.Query.FriendlyDeaths(c.Id,race:Race.UNDEAD));if(death!=null&&!c.BoardZone.IsFull){var body=ComplexTask.SummonRecordedDeath(c,s,death);if(body!=null)body[GameTag.REBORN]=1;}
   }));});
   R(r,84248,"RLK_532",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.DISCARD){TriggerActivation=TriggerActivation.HAND,TriggerSource=TriggerSource.SELF,SingleTask=new CustomTask((g,c,s,t,k)=>{
    if(s is Minion m&&m.Zone==c.GraveyardZone&&!c.BoardZone.IsFull)Generic.SummonBlock(g,(Minion)c.GraveyardZone.Remove(m),-1,s);
   })}});
   R(r,84261,"RLK_533",card=>Power(card,new DecisionSpellTask("client/RLK_533/v1",new DrawAndCaptureTask(3),new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedEntities)),
    EffectContext.Task(ctx=>ctx.LastChosenEntityId==0?TaskState.COMPLETE:ctx.RunLegacy(new DiscardTask(EntityType.TARGET),ctx.LastChosenEntityId)))));
   R(r,84267,"RLK_534",card=>{
    var barrage=new CustomTask((g,c,s,t,k)=>SplitHits.Inline(SpellDamageRules.Amount((IPlayable)s,5),ComplexTask.DamageRandomTargets(1,EntityType.ENEMIES,1),deathProcessing:false).Process(g,c,s,t,k));
    card.Power=new Power{PowerTask=barrage,Trigger=new Trigger(TriggerType.DISCARD){TriggerActivation=TriggerActivation.HAND,TriggerSource=TriggerSource.SELF,SingleTask=barrage}};
   });
   R(r,84273,"RLK_535",card=>Power(card,new CustomTask((g,c,s,t,k)=>{for(int i=0;i<2;i++){var victim=Pick(g,c.HandZone);if(victim==null)break;Generic.DiscardBlock(c,victim);}})));
   R(r,84288,"RLK_536",card=>{Target(card,true,friendly:true);Power(card,new CustomTask((g,c,s,t,k)=>{
    if(!Alive(t as Minion))return;new ActivateDeathrattleTask(EntityType.TARGET).Process(g,c,s,t,k);g.ProcessTasks();if(Alive(t as Minion))((Minion)t).Destroy();
   }));});
   R(r,84289,"RLK_537",card=>{Target(card,true);Power(card,new CustomTask((g,c,s,t,k)=>{
    if(!Alive(t as Minion))return;var m=(Minion)t;var ally=Pick(g,c.HandZone.OfType<Minion>().Where(e=>e.Card.IsRace(Race.UNDEAD)));
    if(ally!=null)Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_537e"),(IPlayable)s,ally,m.AttackDamage,m.Health);m.Destroy();
   }));});
   R(r,86738,"RLK_537e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0)){UseScriptTag=true}});
   R(r,84290,"RLK_538",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.DEATH){TriggerSource=TriggerSource.MINIONS_EXCEPT_SELF,FastExecution=true,
    SingleTask=new CustomTask((g,c,s,t,k)=>{var donor=g.CurrentEventData?.EventSource as Minion??t as Minion;if(Alive(s as Minion)&&donor!=null&&donor.Controller==c&&donor.Id!=s.Id)PayloadRules.GainDeathrattles((IPlayable)s,donor,"RLK_538e");})}});
   R(r,97827,"RLK_538e",card=>card.Power=new Power());
   R(r,84302,"RLK_539",card=>Triggered(card,TriggerType.TURN_END,TriggerSource.FRIENDLY,Dmg(6,EntityType.OP_HERO)));
   R(r,84357,"RLK_540",card=>card.Power=new Power{
    PowerTask=new CustomTask((g,c,s,t,k)=>{
     var discarded=Pick(g,c.HandZone.OfType<Minion>().Where(e=>e.Card.IsRace(Race.UNDEAD)));if(discarded==null)return;
     var stored=PayloadRules.Store(s,84357,discarded,PayloadPolicy.Copy|PayloadPolicy.Silence|PayloadPolicy.ShowAll);
     Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_540e"),(IPlayable)s,s,stored.Id);Generic.DiscardBlock(c,discarded);
    }),
    DeathrattleTask=new CustomTask((g,c,s,t,k)=>{foreach(var stored in PayloadRules.Entries(s,84357).ToArray()){if(c.BoardZone.IsFull)break;Generic.Copy(c,s,stored,Zone.PLAY);}})
   });
   R(r,97829,"RLK_540e",card=>card.Power=new Power());
   R(r,86595,"NX2_016",card=>Power(card,new CustomTask((g,c,s,t,k)=>{foreach(var ally in c.BoardZone.Interactable.Where(m=>Alive(m)&&(m.Card.IsRace(Race.DEMON)||m.Card.IsRace(Race.MURLOC))).ToArray())Buff(g,s,ally,"NX2_016e");})));
   R(r,94791,"NX2_016e",card=>Death(card,new SummonTask("NX2_016t")));
   R(r,86596,"NX2_016t");
   R(r,86597,"NX2_017",card=>{card.ConsumesHistory=true;card.PoweredUpWhen(GlowDiscard);Power(card,new CustomTask((g,c,s,t,k)=>Dmg(c.NumDiscardedThisGame>0?3:2,EntityType.ALLMINIONS,true).Process(g,c,s,t,k)));});
  }
  private static void Warrior(Action<int,string,Action<Card>> r)
  {
   R(r,84291,"RLK_600",card=>Power(card,ComplexTask.Create(new WeaponTask("RLK_600t"),new CustomTask((g,c,s,t,k)=>{var ally=Pick(g,c.HandZone.OfType<Minion>());if(ally!=null)Buff(g,s,ally,"RLK_600e");}))));
   R(r,86414,"RLK_600e",card=>Enchant(card,Effects.Attack_N(4),Effects.Health_N(2)));
   R(r,86415,"RLK_600t");
   R(r,84292,"RLK_601",card=>{card.PoweredUpWhen(ManathirstRules.Active);Power(card,new CustomTask((g,c,s,t,k)=>{
    var m=new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(e=>e is Minion&&e.Card[GameTag.TAUNT]>0) as Minion;
    if(m?.Zone==c.HandZone&&ManathirstRules.Active((IPlayable)s))Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_601e"),(IPlayable)s,m,m.AttackDamage,m.Health);
   }));});
   R(r,84327,"RLK_601e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0)){UseScriptTag=true}});
   R(r,84293,"RLK_602");
   R(r,84623,"RLK_603",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>Damaged(p.Controller)),PowerTask=new DrawTask(2)});
   R(r,84296,"RLK_605",card=>{Target(card,true);Power(card,new CustomTask((g,c,s,t,k)=>{for(int i=0,n=1+Damaged(c);i<n;i++)if(t!=null)Buff(g,s,t,"RLK_605e");}));});
   R(r,84329,"RLK_605e",card=>Enchant(card,Effects.Attack_N(1),Effects.Health_N(1)));
   R(r,84299,"RLK_607",card=>Triggered(card,TriggerType.TURN_END,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,k)=>{var spell=Pick(g,c.Opponent.HandZone.OfType<Spell>());if(spell!=null)Generic.DiscardBlock(c.Opponent,spell);})));
   R(r,84300,"RLK_608",card=>{card.ConsumesHistory=true;Power(card,new CustomTask((g,c,s,t,k)=>{
    var cast=g.HistoryFacts.Query.Casts().LastOrDefault(f=>f.ControllerId==c.Opponent.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed&&f.DefinitionKnown);
    if(cast==null)return;var spell=(Spell)Entity.FromCard(c,cast.Definition.Materialize(),new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id},c.SetasideZone);
    var ctx=new EffectContext(g,c.Id,s.Id,stack:k);int branch=spell.ChooseOne?g.Random.Next(spell.ChooseOnePlayables.Length)+1:0;
    var profile=Generic.SpellTargetingProfile(spell,branch);var victim=Pick(g,profile.ValidPlayTargets.Where(profile.IsValidPlayTarget));
    if(profile.Card.TargetingType!=TargetingType.None&&victim==null)return;ctx.CastSpell(spell.Id,HistoryCastKind.Effect,victim?.Id,branch);
   }));});
   R(r,84301,"RLK_609",card=>Triggered(card,TriggerType.AFTER_CAST,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,k)=>{if(t is Spell&&t.Card[GameTag.SPELL_SCHOOL]==2)Dmg(1,EntityType.ALLMINIONS).Process(g,c,s,t,k);})));
   R(r,86417,"RLK_960",card=>{card.PoweredUpWhen(ManathirstRules.Active);Power(card,new CustomTask((g,c,s,t,k)=>{
    var ctx=new EffectContext(g,c.Id,s.Id,stack:k);for(int i=0;i<2;i++){int id=ctx.Summon("RLK_960t");if(id!=0&&ManathirstRules.Active((IPlayable)s))Buff(g,s,g.IdEntityDic[id],"RLK_960e");}
   }));});
   R(r,90849,"RLK_960t");
   R(r,86500,"RLK_960e",card=>Enchant(card,Effects.Attack_N(1),Effects.Health_N(2)));
   R(r,86691,"NX2_027",card=>{card.PoweredUpWhen(GlowArmor);Power(card,new CustomTask((g,c,s,t,k)=>{if(c.Hero.Armor>=5&&!c.BoardZone.IsFull)Generic.Copy(c,s,(IPlayable)s,Zone.PLAY);}));});
   R(r,86692,"NX2_028",card=>Triggered(card,TriggerType.AFTER_ATTACK,TriggerSource.HERO,new CustomTask((g,c,s,t,k)=>{c.Hero.GainArmor((IPlayable)s,4);Generic.Draw(c);})));
  }
 }
}
