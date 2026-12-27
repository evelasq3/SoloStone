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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
 internal static class TitansHunterWarlockDemonHunterCards
 {
  private static void R(Action<int,string,Action<Card>> r,int dbf,string id,Action<Card> cfg=null)=>r(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg?.Invoke(card);});
  private static void Power(Card card,ISimpleTask task)=>card.Power=new Power{PowerTask=task};
  private static void Target(Card card,bool minion=false,bool friendly=false,bool optional=false){
   var req=new Dictionary<PlayReq,int>{{optional?PlayReq.REQ_TARGET_IF_AVAILABLE:PlayReq.REQ_TARGET_TO_PLAY,0}};
   if(minion)req[PlayReq.REQ_MINION_TARGET]=0;if(friendly)req[PlayReq.REQ_FRIENDLY_TARGET]=0;card.SetPlayRequirements(req);
  }
  private static bool Alive(Minion m)=>m!=null&&!m.IsDead&&!m.ToBeDestroyed&&!m.Untouchable&&m.Zone==m.Controller.BoardZone;
  private static T Pick<T>(Game g,IEnumerable<T> candidates) where T:class {var arr=candidates.ToArray();if(arr.Length==0)return null;if(arr.Length>1)g.OnRandomHappened(true);return arr[g.Random.Next(arr.Length)];}
  private static ISimpleTask Dmg(int n,EntityType type=EntityType.TARGET,bool spell=true)=>new DamageTask(n,type,spell);
  private static void Buff(Game g,IEntity s,IEntity target,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,target);
  private static void Enchant(Card card,params IEffect[] fx)=>card.Power=new Power{Enchant=new Enchant(fx)};
  private static void Triggered(Card card,TriggerType type,TriggerSource filter,ISimpleTask task)=>card.Power=new Power{Trigger=new Trigger(type){TriggerSource=filter,SingleTask=task}};
  private static Card[] Offers(Game g,Controller c,IEntity s,Func<Card,bool> filter)=>DiscoverTask.GetChoices(new[]{Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(filter).ToArray()},3,g.Random);
  private static Minion SummonStats(Game g,Controller c,IEntity s,string id,int atk,int hp,int position=-1)
  {
   if(c.BoardZone.IsFull)return null;var m=(Minion)Entity.FromCard(c,Cards.FromId(id),new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id});
   m.AttackDamage=atk;m.BaseHealth=hp;Generic.SummonBlock(g,m,position,s);return m;
  }
  internal static void Apply(Action<int,string,Action<Card>> r)
  {
   R(r,97049,"TTN_079",card=>{Target(card,true);Power(card,ComplexTask.Create(new AddEnchantmentTask("TTN_079e",EntityType.TARGET),new AddEnchantmentTask("TTN_079e1",EntityType.TARGET)));});
   R(r,97050,"TTN_079e",card=>Enchant(card,new Effect(DeathContextRules.ExcessCombat,EffectOperator.SET,1)));
   R(r,102257,"TTN_079e1",card=>Enchant(card,Effects.Attack_N(2)));
   R(r,97404,"TTN_088",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Controller[CombatRules.SecretTriggeredCount])});
   var secret=new DiscoverThenContinueTask((g,c,s,k)=>Offers(g,c,s,x=>x.IsSecret&&CardClassRules.IsAllowedInDeck(x,c.HeroClass)&&!c.SecretZone.HasSameCard(x)&&!c.SecretZone.IsFull),DiscoverRealRules.PrepareDiscover);
   var castSecret=new CustomTask((g,c,s,t,k)=>{var chosen=k.Playables?.LastOrDefault();if(chosen!=null&&chosen is Spell&&!c.SecretZone.IsFull&&!c.SecretZone.HasSameCard(chosen.Card))AutoPlayRules.Play(chosen,s);});
   R(r,95967,"TTN_302",card=>Power(card,new DecisionSpellTask("client/TTN_302/v1",secret,castSecret)));
   R(r,95968,"TTN_302t",card=>Power(card,new DecisionSpellTask("client/TTN_302t/v1",secret,castSecret,secret,castSecret)));
   R(r,101869,"TTN_504",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.ATTACK){
    TriggerSource=TriggerSource.ENEMY,OwnerCondition=new SelfCondition(owner=>owner.Game.CurrentEventData?.EventTarget is Minion d&&d.Controller==owner.Controller),
    SingleTask=ComplexTask.Secret(new CustomTask((g,c,s,t,k)=>{if(g.CurrentEventData?.EventTarget is Minion defender&&defender.Controller==c)Buff(g,s,defender,"TTN_504e");}))
   }});
   // Condition evaluated before a secret reveals.
   R(r,101870,"TTN_504e",card=>Enchant(card,Effects.Attack_N(3),Effects.Health_N(3)));
   R(r,97098,"YOG_082",card=>{Target(card);Power(card,ComplexTask.Create(Dmg(3),new AddEnchantmentTask("YOG_082e",EntityType.CONTROLLER)));});
   R(r,101868,"YOG_082e",card=>card.Power=new Power{
    Aura=new Aura(AuraType.CONTROLLER,new Effect(GameTag.SPELLPOWER,EffectOperator.ADD,2)),
    Trigger=new Trigger(TriggerType.AFTER_CAST){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,c,s,t,k)=>{if(s is Enchantment e&&t?.Id!=e.Creator.Id)e.Remove();})}
   });
   R(r,97530,"TTN_460",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    int n=SpellDamageRules.Amount((IPlayable)s,5);for(int i=0;i<n;i++){
     var victim=Pick(g,c.Opponent.BoardZone.Interactable.Where(Alive));if(victim==null)break;
     Dmg(1,spell:false).Process(g,c,s,victim,k);bool killed=victim.ToBeDestroyed||victim.IsDead;
     g.DeathProcessingAndAuraUpdate();
     if(killed)new HealTask(2,EntityType.HERO).Process(g,c,s,t,k);
    }
   })));
   R(r,97619,"TTN_463",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    var hand=c.HandZone.ToArray();if(hand.Length==0)return;
    int highest=hand.Max(e=>e.Cost);var victim=Pick(g,hand.Where(e=>e.Cost==highest));Generic.DiscardBlock(c,victim);
    Dmg(highest,EntityType.ALLMINIONS).Process(g,c,s,t,k);
   })));
   R(r,97623,"TTN_465",card=>card.Power=new Power{LocationActivation=new LocationActivation{
    Target=LocationTargetKind.Minion,TargetCondition=(c,t)=>t?.Controller==c,RequiresFreeSlot=true,
    Task=new CustomTask((g,c,s,t,k)=>{if(Alive(t as Minion)){
       var location=(BoardObject)s;
       int position=location.Zone==c.BoardZone?location.ZonePosition+1:location.LastBoardPosition;
       SummonStats(g,c,s,"TTN_465t",((Minion)t).AttackDamage,((Minion)t).Health,Math.Clamp(position,0,c.BoardZone.SlotCount));
      }
      s[GameTag.LOCATION_ACTION_COOLDOWN]=1;})
   }});
   R(r,97624,"TTN_465t");
   R(r,98280,"TTN_487",card=>Power(card,new DecisionBattlecryTask("client/TTN_487/v1",
    new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions,markDiscover:true),
    new CustomTask((g,c,s,t,k)=>{if(k.Playables?.LastOrDefault() is Minion chosen)SummonStats(g,c,s,"TTN_487t",chosen.AttackDamage,chosen.Health);}))));
   R(r,100853,"TTN_487t");
   void Disciple(Card card,bool forged)=>Power(card,new CustomTask((g,c,s,t,k)=>{
    var discard=Pick(g,c.HandZone.OfType<Spell>());if(discard==null)return;Generic.DiscardBlock(c,discard);
    for(int i=0;i<2&&!c.BoardZone.IsFull;i++){
      var imp=(Minion)Entity.FromCard(c,Cards.FromId("TTN_960t6"),new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id});
      if(forged){imp.BaseHealth=4;imp.HasTaunt=true;}Generic.SummonBlock(g,imp,-1,s);
    }
   }));
   R(r,98394,"TTN_490",card=>Disciple(card,false));R(r,98395,"TTN_490t",card=>Disciple(card,true));
   R(r,98030,"TTN_932",card=>{
     // Both selections use the native typed selector; no random replacement of either chosen physical minion.
     Power(card,new DecisionSpellTask("client/TTN_932/v1",
      new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Friendly,cardType:CardType.MINION,ifEmpty:EmptySelectorAction.StopRecipe)),
      new CustomTask((g,c,s,t,k)=>k.Number=g.Resolution.CurrentEffect.LastSelectionEntityId),
      new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Enemy,cardType:CardType.MINION,ifEmpty:EmptySelectorAction.StopRecipe)),
      new CustomTask((g,c,s,t,k)=>{
       int second=g.Resolution.CurrentEffect.LastSelectionEntityId;
       if(k.Number>0&&second>0&&g.IdEntityDic[k.Number] is Minion ally&&g.IdEntityDic[second] is Minion enemy&&Alive(ally)&&Alive(enemy)){ally.Destroy();enemy.Destroy();}
      })));
     card.PlayAvailabilityPredicate=(c,_)=>c.BoardZone.Interactable.Any(m=>Alive(m)&&!m.CantBeTargetedBySpells)&&c.Opponent.BoardZone.Interactable.Any(m=>Alive(m)&&!m.CantBeTargetedBySpells&&!m.HasStealth&&!m.IsImmune);
   });
   R(r,100887,"YOG_503",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
    var def=Cards.FromId("YOG_503e1");var actor=Enchantment.GetInstance(c.Opponent,(IPlayable)s,c.Opponent,def);def.Power.Aura.Activate(actor);def.Power.Trigger.Activate(actor);
   })));
   R(r,101512,"YOG_503e1",card=>card.Power=new Power{
    Aura=new Aura(AuraType.HAND,new Effect(GameTag.CARD_COSTS_HEALTH,EffectOperator.SET,1)){Restless=true,Condition=new SelfCondition(p=>p is Minion&&p.Game.CurrentPlayer==p.Controller)},
    Trigger=new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=RemoveEnchantmentTask.Task}
   });
   R(r,97475,"TTN_840",card=>card.Dormant=new DormantDefinition(null,"TTN_840e1"));
   R(r,101038,"TTN_840e1",card=>Triggered(card,TriggerType.DRAW,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,k)=>{
    // untouchable-ok: awakens its own dormant host
    if(s is Enchantment e&&e.Target is Minion statue&&statue.IsDormant){int count=Math.Max(0,s[GameTag.TAG_SCRIPT_DATA_NUM_1]-1);s[GameTag.TAG_SCRIPT_DATA_NUM_1]=count;statue[GameTag.TAG_SCRIPT_DATA_NUM_1]=count;s[(GameTag)451]=count;if(count==0)DormantRules.Awaken(statue);}
   })));
   R(r,97478,"TTN_842",card=>Power(card,new AddEnchantmentTask("TTN_842t1",EntityType.CONTROLLER)));
   R(r,101096,"TTN_842t1",card=>Triggered(card,TriggerType.DRAW,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,k)=>{
    if(t is not Spell spell||s[GameTag.TAG_SCRIPT_DATA_NUM_1]==g.Turn)return;
    s[GameTag.TAG_SCRIPT_DATA_NUM_1]=g.Turn;
    var copy=Generic.Copy(c,s,spell,Zone.SETASIDE);
    AutoPlayRules.Play(copy,s,preferEnemies:true);
   })));
   R(r,97527,"TTN_845",card=>Power(card,new DecisionSpellTask("client/TTN_845/v1",
    new DiscoverThenContinueTask((g,c,s,k)=>Offers(g,c,s,x=>x.Type==CardType.SPELL&&x.Cost<=3&&CardClassRules.IsAllowedInDeck(x,c.HeroClass)),DiscoverRealRules.PrepareDiscover),
    new CustomTask((g,c,s,t,k)=>{var chosen=k.Playables?.LastOrDefault();if(chosen==null)return;
     for(int i=0;i<2;i++){var copy=c.DeckZone.AddGenerated(chosen.Card,s,shuffle:true);if(copy!=null){copy[GameTag.CASTSWHENDRAWN]=1;Buff(g,s,copy,"TTN_845e");}}
    }))));
   R(r,101039,"TTN_845e",card=>card.Power=new Power{RetainEnchantmentActor=true});
   R(r,97406,"TTN_090",card=>card.Power=new Power{LocationActivation=new LocationActivation{
    Target=LocationTargetKind.Character,Task=new CustomTask((g,c,s,t,k)=>{
      for(int i=0;i<4&&g.State!=State.COMPLETE;i++){
       var chosen=Pick(g,Cards.RandomPool(g,PoolDestination.Other,s,c).All.Where(x=>x.Type==CardType.SPELL));
       if(chosen==null)break;var spell=(Spell)Entity.FromCard(c,chosen,new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id},c.SetasideZone);
       int mode=spell.ChooseOne?g.Random.Next(1,spell.ChooseOnePlayables.Length+1):0;
       var profile=Generic.SpellTargetingProfile(spell,mode);var targets=profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
       var victim=t is ICharacter unit&&targets.Contains(unit)?unit:Pick(g,targets);
       Generic.CastAutomaticSpell(c,g,spell,victim,mode);g.DeathProcessingAndAuraUpdate();
      }
      s[GameTag.LOCATION_ACTION_COOLDOWN]=1;
    })
   }});
   R(r,100929,"TTN_330",card=>card.Power=new Power{
    Trigger=new Trigger(TriggerType.ATTACK){TriggerSource=TriggerSource.SELF,FastExecution=true,SingleTask=new CustomTask((g,c,s,t,k)=>{
     if(g.CurrentEventData?.EventTarget is not Minion victim||!Alive(victim)||victim.Controller==c)return;
     s[DeathContextRules.CancelAttack]=1;var original=victim.Controller;var previous=victim.Zone;
     previous.Remove(victim);victim.Reset();SwapRules.TransferController(victim,c);Generic.AddHandPhase(c,victim);
     if(victim.Zone==c.HandZone)PayloadRules.StoreValue(s,100929,victim.Id);
    })},
    DeathrattleTask=new CustomTask((g,c,s,t,k)=>{foreach(var item in PayloadRules.Entries(s,100929)){
     if(g.IdEntityDic.TryGetValue(item[PayloadRules.Value],out var victim)&&victim.Zone==c.HandZone){
      c.HandZone.Remove(victim);SwapRules.TransferController(victim,c.Opponent);Generic.AddHandPhase(c.Opponent,victim);
     }
    }})
   });
   R(r,98680,"TTN_754",card=>{Target(card,true,true,true);card.Power=new Power{
    PowerTask=new CustomTask((g,c,s,t,k)=>{if(!Alive(t as Minion)||t.Id==s.Id)return;PayloadRules.Store(s,98680,t);((Minion)t).Destroy();}),
    DeathrattleTask=new CustomTask((g,c,s,t,k)=>{foreach(var victim in PayloadRules.Entries(s,98680))if(!c.BoardZone.IsFull)Generic.Copy(c,s,victim,Zone.PLAY,preserveCapturedState:true);})
   };});
   R(r,104536,"TTN_754e",card=>card.Power=new Power());
   R(r,97352,"TTN_924");
  }
 }
}
