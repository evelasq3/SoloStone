using System;
using System.Linq;
using System.Collections.Generic;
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
 internal static class BadlandsRogueDemonHunterCards
 {
  private static void R(Action<int,string,Action<Card>> r,int dbf,string id,Action<Card> configure=null)=>r(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;configure?.Invoke(card);});
  private static void Power(Card card,ISimpleTask task)=>card.Power=new Power{PowerTask=task};
  private static void Target(Card card,bool minion=false){var req=new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}};if(minion)req[PlayReq.REQ_MINION_TARGET]=0;card.SetPlayRequirements(req);}
  private static T Pick<T>(Game g,IEnumerable<T> pool) where T:class {var a=pool.ToArray();if(a.Length==0)return null;if(a.Length>1)g.OnRandomHappened(true);return a[g.Random.Next(a.Length)];}
  private static bool Alive(Minion m)=>m!=null&&!m.IsDead&&!m.Untouchable&&!m.ToBeDestroyed;
  private static IEnumerable<ICharacter> Enemies(Controller c)=>c.Opponent.BoardZone.Interactable.Where(Alive).Cast<ICharacter>().Append(c.Opponent.Hero);
  private static bool Other(Card x,Controller c)=>OfflineCardPools.PrintedClassMask(x)!=0&&!CardClassRules.IsAllowedInDeck(x,c.HeroClass);
  private static Card[] Pool(Game g,Controller c,IEntity s,Func<Card,bool> filter)=>Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(filter).ToArray();
  private static Card[] Offers(Game g,Controller c,IEntity s,Func<Card,bool> filter)=>DiscoverTask.GetChoices(new[]{Pool(g,c,s,filter)},3,g.Random);
  private static IPlayable Give(Controller c,IEntity s,Card card,bool golden=false){
   if(card==null||c.HandZone.IsFull)return null;
   var e=Entity.FromCard(c,card,new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id,[GameTag.PREMIUM]=golden?1:0});
   return Generic.AddHandPhase(c,e)?e:null;
  }
  private static IPlayable Take(Controller c,TaskStack k){
   var chosen=k.Playables?.LastOrDefault();if(chosen==null||c.HandZone.IsFull)return null;
   Generic.RemoveFromZone(c,chosen);return Generic.AddHandPhase(c,chosen)?chosen:null;
  }
  private static long Entered(IPlayable p)=>p.Game.HistoryFacts.Query.HandEntries().LastOrDefault(f=>f.EntityId==p.Id&&f.ControllerId==p.Controller.Id)?.Sequence??long.MaxValue;
  private static bool PlayedNaga(IPlayable p)=>p.Game.HistoryFacts.Query.Plays().Any(f=>f.ControllerId==p.Controller.Id&&f.EntityId!=p.Id&&f.Sequence>Entered(p)&&f.DefinitionKnown&&f.Definition.ReadDefinition().IsRace(Race.NAGA));
  private static bool CastSinceHeld(IPlayable p)=>p.Game.HistoryFacts.Query.Casts().Any(f=>f.ControllerId==p.Controller.Id&&f.EntityId!=p.Id&&f.Sequence>Entered(p)&&f.Outcome==HistoryCastOutcome.Completed);
  private static ISimpleTask Damage(int n,EntityType type=EntityType.TARGET,bool spell=true)=>new DamageTask(n,type,spell);
  private static void Grant(Game g,Controller c,IEntity s,string id,IEntity wearer)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,wearer);
  private static void Discount(Card card,Func<IPlayable,bool> predicate,int delta)=>card.Power=new Power{
   Aura=new Aura(AuraType.HAND,Effects.AddCost(delta)){Condition=new SelfCondition(predicate)},
   Trigger=new Trigger(TriggerType.PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,Condition=new SelfCondition(predicate),SingleTask=RemoveEnchantmentTask.Task}
  };
  private static void Enchant(Card card,params IEffect[] effects)=>card.Power=new Power{Enchant=new Enchant(effects)};
  private static DiscoverThenContinueTask Discover(Func<Game,Controller,IEntity,TaskStack,Card[]> choices)=>new DiscoverThenContinueTask(choices,DiscoverRealRules.PrepareDiscover);
  private static readonly CustomTask Collect=new CustomTask((g,c,s,t,k)=>Take(c,k));
  internal static void Apply(Action<int,string,Action<Card>> r)
  {
   R(r,102252,"DEEP_013",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    Damage(2,EntityType.ALLMINIONS).Process(g,c,s,t,k);
    var token=(Spell)Entity.FromCard(c,Cards.FromId("DEEP_013t"),new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id});
    token.Power.Trigger.Activate(token);
    if(!SigilRules.Install(c,token))token.ActivatedTrigger?.Remove();
   })));
   R(r,105103,"DEEP_013t",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,RemoveAfterTriggered=true,SingleTask=Damage(2,EntityType.ALLMINIONS)}});
   R(r,102421,"DEEP_022",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    foreach(var race in new[]{Race.PIRATE,Race.ELEMENTAL})Give(c,s,Pick(g,Pool(g,c,s,x=>x.Type==CardType.MINION&&x.IsRace(race)&&Other(x,c))),true);
   })));
   R(r,99129,"WW_006",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    Minion first=null;bool same=true;for(int i=0;i<2;i++){
     var victim=Pick(g,c.Opponent.BoardZone.Interactable.Where(Alive));if(victim==null){same=false;break;}
     if(i==0)first=victim;else same=first.Id==victim.Id;
     Damage(2).Process(g,c,s,victim,k);g.DeathProcessingAndAuraUpdate();
    }
    if(first!=null&&same)Give(c,s,Cards.FromId("GAME_005"));
   })));
   R(r,101134,"WW_364",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD){TriggerActivation=TriggerActivation.HAND,TriggerSource=TriggerSource.FRIENDLY,
    SingleTask=new CustomTask((g,c,s,t,k)=>{if(t!=null&&s.Zone==c.HandZone&&Other(t.Card,c))Generic.ChangeEntityBlock(c,(IPlayable)s,Cards.FromId("WW_364t"),false);})}});
   R(r,101135,"WW_364t",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_ATTACK){TriggerSource=TriggerSource.SELF,
    SingleTask=AfterAttackRules.Register(101135,Discover((g,c,s,k)=>Offers(g,c,s,x=>Other(x,c))),new CustomTask((g,c,s,t,k)=>{var a=Take(c,k);if(a!=null)Grant(g,c,s,"WW_364te",a);}))}});
   R(r,102248,"WW_364te",card=>Enchant(card,Effects.ReduceCost(3)));
   R(r,100296,"WW_400",card=>Power(card,new DecisionBattlecryTask("client/WW_400/v1",
    new CustomTask((g,c,s,t,k)=>{k.Number=1+g.Random.Next(6);k.Number1=1+g.Random.Next(6);g.OnRandomHappened(true);}),
    Discover((g,c,s,k)=>Offers(g,c,s,x=>x.Cost==k.Number&&CardClassRules.IsAllowedInDeck(x,c.HeroClass))),Collect,
    Discover((g,c,s,k)=>Offers(g,c,s,x=>x.Cost==k.Number1&&CardClassRules.IsAllowedInDeck(x,c.HeroClass))),Collect,
    Discover((g,c,s,k)=>k.Number==k.Number1?Offers(g,c,s,x=>x.Cost==k.Number&&CardClassRules.IsAllowedInDeck(x,c.HeroClass)):Array.Empty<Card>()),Collect)));
   R(r,98652,"WW_401",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    if(!c.StartedWithoutDuplicates)return;
    for(int i=0;i<6;i++){var victim=Pick(g,c.Opponent.HandZone.OfType<Minion>());if(victim==null)break;
     if(victim.Health<=2)BadlandsDestructionRules.DestroyInZone(victim,c.Opponent.HandZone);
     else Effects.Health_N(-2).ApplyTo(victim);
    }
   })));
   R(r,100358,"WW_402",card=>card.Power=new Power{Trigger=new MultiTrigger(
    new Trigger(TriggerType.AFTER_PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>{
     if(s[GameTag.TAG_SCRIPT_DATA_NUM_2]!=0||t==null||t.Id==s.Id||!t.Card.IsRace(Race.NAGA))return;
     s[GameTag.TAG_SCRIPT_DATA_NUM_2]=1;var victim=Pick(g,Enemies(c));if(victim!=null)Damage(2,spell:false).Process(g,c,s,victim,k);
     new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(e=>e.Card.Type==CardType.SPELL);
    })},
    new Trigger(TriggerType.AFTER_CAST){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>{
     if(s[GameTag.TAG_SCRIPT_DATA_NUM_2]==0||t is not Spell sp||sp.IsCountered)return;
     s[GameTag.TAG_SCRIPT_DATA_NUM_2]=0;var victim=Pick(g,Enemies(c));if(victim!=null)Damage(2,spell:false).Process(g,c,s,victim,k);
     new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(e=>e.Card.IsRace(Race.NAGA));
    })}
   )});
   R(r,100359,"WW_403",card=>{card.PoweredUpWhen(QuickdrawRules.Active);Target(card);Power(card,new CustomTask((g,c,s,t,k)=>{Damage(3).Process(g,c,s,t,k);if(QuickdrawRules.Played((IPlayable)s)){
       var tax=Cards.FromId("WW_403e");var actor=Enchantment.GetInstance(c.Opponent,(IPlayable)s,c.Opponent,tax);
       tax.Power.Aura.Activate(actor);tax.Power.Trigger.Activate(actor);
      }}));});
   R(r,100699,"WW_403e",card=>Discount(card,p=>true,1));
   R(r,100361,"WW_404",card=>{card.ConsumesHistory=true;card.PoweredUpWhen(PlayedNaga);
    Power(card,new DecisionSpellTask("client/WW_404/v1",Discover((g,c,s,k)=>Offers(g,c,s,x=>x.IsRace(Race.NAGA)&&CardClassRules.IsAllowedInDeck(x,c.HeroClass))),
     new CustomTask((g,c,s,t,k)=>{var a=Take(c,k);if(a!=null&&PlayedNaga((IPlayable)s))Effects.ReduceCost(1).ApplyTo(a);})));});
   R(r,100362,"WW_405",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    int n=SpellDamageRules.Amount((IPlayable)s,6);for(int i=0;i<n&&g.State!=State.COMPLETE;i++){
     var arr=Enemies(c).ToArray();var target=Pick(g,arr.Where(x=>x.Health==arr.Min(y=>y.Health)));if(target==null)break;
     Damage(1,spell:false).Process(g,c,s,target,k);g.DeathProcessingAndAuraUpdate();
    }
   })));
   R(r,100363,"WW_406",card=>Power(card,new CustomTask((g,c,s,t,k)=>{if(OutcastRules.PlayedFromEdge((IPlayable)s)&&!c.BoardZone.IsFull)Generic.Copy(c,s,(IPlayable)s,Zone.PLAY);})));
   R(r,100365,"WW_407",card=>{card.ConsumesHistory=true;card.PoweredUpWhen(CastSinceHeld);Power(card,new CustomTask((g,c,s,t,k)=>{if(CastSinceHeld((IPlayable)s))Grant(g,c,s,"WW_407e",c.Hero);}));});
   R(r,100366,"WW_407e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(3)){IsOneTurnEffect=true}});
   R(r,100367,"WW_408",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    var drawn=new EffectContext(g,c.Id,s.Id,stack:k).DrawWhere(e=>e.Card[GameTag.OUTCAST]!=0);
    if(drawn?.Zone==c.HandZone)while(drawn.ZonePosition>0)c.HandZone.Swap(drawn,c.HandZone[drawn.ZonePosition-1]);
   })));
   R(r,100369,"WW_409",card=>{Target(card);Power(card,new CustomTask((g,c,s,t,k)=>{Damage(2).Process(g,c,s,t,k);foreach(var id in new[]{"WW_409e","WW_409e2","WW_409e3"})Grant(g,c,s,id,c);}));});
   R(r,109428,"WW_409e",card=>Discount(card,p=>p.Card.IsRace(Race.NAGA),-1));
   R(r,109430,"WW_409e2",card=>Discount(card,p=>p.Card.Type==CardType.SPELL&&p.Card[GameTag.SPELL_SCHOOL]==7,-1));
   R(r,109431,"WW_409e3",card=>Discount(card,p=>p.Card.Type==CardType.WEAPON,-1));
   R(r,100935,"WW_410",card=>{Target(card,true);Power(card,ComplexTask.Create(Damage(7),new DrawTask(7)));});
   R(r,100936,"WW_411",card=>Power(card,new DecisionSpellTask("client/WW_411/v1",Discover((g,c,s,k)=>{
       var choices=Pool(g,c,s,x=>Other(x,c)&&x[QuickdrawRules.Keyword]!=0);
       // Pre-Wave-12 fallback while Badlands is engine-only (not yet admitted to Wild pool manifest).
       if(choices.Length==0&&g.PoolFormat==SabberStoneCore.Config.GenerationFormat.Wild)
          choices=Cards.All.Where(x=>x.Collectible&&x.Implemented&&!x.Id.StartsWith("CORE_")&&Cards.IsFormatLegal(x,FormatType.FT_WILD)&&Other(x,c)&&x[QuickdrawRules.Keyword]!=0).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
       return DiscoverTask.GetChoices(new[]{choices},3,g.Random);
      }),Collect)));
   R(r,100942,"WW_415",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>{
    if(t?.Card.IsCoinCard!=true)return;var a=Give(c,s,Pick(g,Pool(g,c,s,x=>x.Type==CardType.MINION&&x.Rarity==Rarity.LEGENDARY&&Other(x,c))));if(a!=null)Effects.SetCost(1).ApplyTo(a);
   })}});
   R(r,100943,"WW_416",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    foreach(var rarity in new[]{Rarity.EPIC,Rarity.RARE,Rarity.COMMON})Give(c,s,Pick(g,Pool(g,c,s,x=>x.Rarity==rarity&&Other(x,c))));
   })));
  }
 }
}
