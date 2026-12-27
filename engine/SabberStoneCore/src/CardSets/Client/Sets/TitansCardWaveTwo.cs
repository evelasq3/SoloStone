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

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansCardWaveTwo
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg=null)=>register(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg?.Invoke(card);});
            void Play(int dbf,string id,ISimpleTask effect,params PlayReq[] req)=>Add(dbf,id,card=>{
                card.Power=new Power{PowerTask=effect};if(req.Length>0)card.SetPlayRequirements(req.ToDictionary(x=>x,x=>0));});
            void Death(int dbf,string id,ISimpleTask effect)=>Add(dbf,id,card=>card.Power=new Power{DeathrattleTask=effect});
            void Watch(int dbf,string id,TriggerType type,TriggerSource src,ISimpleTask effect)=>Add(dbf,id,card=>
                card.Power=new Power{Trigger=new Trigger(type){TriggerSource=src,SingleTask=effect}});
            void Enchant(int dbf,string id,params IEffect[] effects)=>Add(dbf,id,card=>card.Power=new Power{Enchant=new Enchant(effects)});
            Watch(97047,"TTN_078",TriggerType.AFTER_SUMMON,TriggerSource.MINIONS_EXCEPT_SELF,new CustomTask(Observer));
            Enchant(97048,"TTN_078e",Effects.Attack_N(1));
            Add(97051,"TTN_080",card=>{
                card.PoweredUpWhen(StablehandReady);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    if(StablehandReady((IPlayable)s))Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_080e1"),(IPlayable)s,s);
                })};
            });
            Enchant(98305,"TTN_080e1",Effects.Attack_N(2),Effects.Health_N(2));
            Add(102040,"TTN_095",card=>card.Power=new Power{PowerTask=new AddEnchantmentTask("TTN_095e",EntityType.CONTROLLER)});
            Add(102041,"TTN_095e",NextElementalDiscount);
            Watch(97571,"TTN_711",TriggerType.ATTACK,TriggerSource.SELF_AS_TARGET,new DrawTask());
            Add(97573,"TTN_713",card=>card.Power=new Power{Aura=new AdaptiveEffect(GameTag.ATK,EffectOperator.ADD,p=>p.Game.CurrentPlayer==p.Controller?4:0)});
            Add(97575,"TTN_715",card=>card.Power=new Power{TopdeckTask=ComplexTask.Create(new RandomCardTask(CardType.MINION,CardClass.INVALID,Race.DRAGON),new AddStackTo(EntityType.HAND))});
            Add(97682,"TTN_723",card=>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                new EffectContext(g,c.Id,s.Id,stack:stack).DrawWhere(p=>p is Minion&&p.Card.IsRace(Race.MECHANICAL));
                Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_723e"),(IPlayable)s,c);
            })});
            Add(97685,"TTN_723e",NextMechDiscount);
            Watch(97729,"TTN_725",TriggerType.AFTER_ATTACK,TriggerSource.HERO,new CustomTask(TempestHammer));
            Watch(98019,"TTN_731",TriggerType.DRAW,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,stack)=>{
                if(c.NumCardsDrawnThisTurn==2 && s is Minion self)self.ToBeDestroyed=true;
            }));
            Watch(97678,"TTN_466",TriggerType.DEAL_DAMAGE,TriggerSource.SELF,new CustomTask((g,c,s,t,stack)=>{
                c.Hero.GainArmor((IPlayable)s,Math.Max(0,g.CurrentEventData?.EventNumber??0));
            }));
            Add(98097,"TTN_475",card=>{
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,GladiatorDraws);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>new DrawTask(1+c.NumElementalsPlayedLastTurn).Process(g,c,s,t,stack))};
            });
            Add(97477,"TTN_841",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Controller.NumCardsDrawnThisTurn),
                PowerTask=new AddEnchantmentTask("TTN_841e1",EntityType.HERO)});
            Add(100567,"TTN_841e1",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(4)){IsOneTurnEffect=true}});
            Add(97526,"TTN_844",card=>card.Power=new Power{Aura=new AdaptiveEffect(GameTag.ATK,EffectOperator.ADD,p=>p.Controller.NumCardsDrawnThisTurn)});
            Add(97207,"TTN_441",card=>card.Power=new Power{PowerTask=new CustomTask(Shapeless)});
            Enchant(98239,"TTN_441e2",Effects.SetAttackHealth(8));
            Play(101003,"YOG_508",new CustomTask(TwilightTorrent),PlayReq.REQ_TARGET_TO_PLAY);
            Death(101009,"YOG_510",new CustomTask(Securitybot));
            Enchant(101010,"YOG_510e",Effects.SetAttackHealth(5));
            Enchant(101011,"YOG_510e2",Effects.SetCost(5));
            Watch(101015,"YOG_512",TriggerType.AFTER_SUMMON,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,stack)=>{
                if(t is Minion m&&m.Controller==c&&m.Zone==c.BoardZone&&m.Card.IsRace(Race.UNDEAD))m.Poisonous=true;
            }));
            Add(101016,"YOG_513",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0},{PlayReq.REQ_TARGET_WITH_RACE,(int)Race.UNDEAD}});
                card.Power=new Power{PowerTask=new CustomTask(Soulcage)};
            });
            Enchant(101017,"YOG_513e",Effects.Attack_N(2),Effects.Health_N(2));
            Play(101029,"YOG_515",new AddCardTo("YOG_514",EntityType.HAND,2));
            Watch(101045,"YOG_517",TriggerType.TURN_END,TriggerSource.FRIENDLY,new AddCardTo("YOG_514",EntityType.HAND));
            Death(101099,"YOG_523",new AddCardTo("YOG_514",EntityType.HAND,2));
            Add(101557,"YOG_526",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});
                card.Power=new Power{PowerTask=new DamageTask(3,EntityType.TARGET,true),
                    ComboTask=ComplexTask.Create(new DamageTask(3,EntityType.TARGET,true),new AddCardTo("YOG_514",EntityType.HAND))};
            });
            Add(101559,"YOG_527",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0}});
                card.TargetingAvailabilityPredicate=(c,_)=>c.BoardZone.AnyInteractable(m=>m.Card.IsRace(Race.MECHANICAL));
                card.PoweredUpWhen(WorldbreakerReady);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    if(WorldbreakerReady((IPlayable)s)&&t!=null)new DamageTask(4,EntityType.TARGET).Process(g,c,s,t,stack);
                })};
            });
            Add(100870,"YOG_500",card=>card.Power=new Power{PowerTask=new ArmorTask(4),DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                if(c.Hero.Armor<4)return;c.Hero.Armor-=4;new SummonTask("YOG_500",SummonSide.DEATHRATTLE).Process(g,c,s,t,stack);
            })});
            Add(100874,"YOG_501",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0},{PlayReq.REQ_MINION_TARGET,0}});
                card.SourceTargetingPredicate=(s,m)=>m.Id!=s.Id&&m.Damage>0;
                card.Power=new Power{PowerTask=new TransformCopyTask()};
            });
        }
        private static int GladiatorDraws(IPlayable p)=>1+p.Controller.NumElementalsPlayedLastTurn;
        private static bool StablehandReady(IPlayable source)=>source.Controller.BoardZone.AnyInteractable(m=>m.Id!=source.Id&&m.AttackDamage>=4);
        private static bool WorldbreakerReady(IPlayable source)=>source.Controller.BoardZone.AnyInteractable(m=>m.Id!=source.Id&&m.Card.IsRace(Race.MECHANICAL));
        private static void Observer(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            if(!(s is Minion watcher)||!(t is Minion summoned)||summoned.AttackDamage<=watcher.AttackDamage)return;
            foreach(var m in c.BoardZone.Interactable.ToArray())Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_078e"),(IPlayable)s,m);
        }
        private static void NextElementalDiscount(Card card)=>card.Power=new Power{
            Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){Condition=SelfCondition.IsRace(Race.ELEMENTAL)},
            Trigger=new Trigger(TriggerType.PLAY_MINION){TriggerSource=TriggerSource.FRIENDLY,Condition=SelfCondition.IsRace(Race.ELEMENTAL),SingleTask=RemoveEnchantmentTask.Task}};
        private static void NextMechDiscount(Card card)=>card.Power=new Power{
            Aura=new Aura(AuraType.HAND,Effects.ReduceCost(2)){Condition=SelfCondition.IsRace(Race.MECHANICAL)},
            Trigger=new Trigger(TriggerType.PLAY_MINION){TriggerSource=TriggerSource.FRIENDLY,Condition=SelfCondition.IsRace(Race.MECHANICAL),SingleTask=RemoveEnchantmentTask.Task}};
        private static T Pick<T>(Game g,T[] choices)where T:class=>choices.Length==0?null:choices[g.Random.Next(choices.Length)];
        private static void TempestHammer(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var targets=c.Opponent.BoardZone.Interactable.Where(m=>!m.IsDead).Cast<ICharacter>().Concat(new[]{c.Opponent.Hero}).ToArray();
            int lowest=targets.Min(m=>m.Health);var pick=Pick(g,targets.Where(m=>m.Health==lowest).ToArray());
            if(pick!=null)new DamageTask(3,EntityType.TARGET).Process(g,c,s,pick,stack);
        }
        private static void Shapeless(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var pick=Pick(g,c.HandZone.OfType<Minion>().ToArray());
            if(pick==null)return;new TransformCopyTask().Process(g,c,s,pick,stack);
            if(g.IdEntityDic.TryGetValue(s.Id,out var changed))Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_441e2"),(IPlayable)s,changed);
        }
        private static void TwilightTorrent(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            if(t==null)return;if(t.Controller==c)new HealTask(6,EntityType.TARGET).Process(g,c,s,t,stack);
            else new DamageTask(3,EntityType.TARGET,true).Process(g,c,s,t,stack);
        }
        private static void Securitybot(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var m=new EffectContext(g,c.Id,s.Id,stack:stack).DrawWhere(p=>p is Minion);
            if(m==null||m.Zone!=c.HandZone)return;
            Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_510e"),(IPlayable)s,m);
            Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_510e2"),(IPlayable)s,m);
        }
        private static void Soulcage(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            if(!(t is Minion m))return;Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_513e"),(IPlayable)s,m);
            if(CorpseRules.TrySpend(c,5,(IPlayable)s)&&!c.BoardZone.IsFull)
                Generic.Copy(c,s,m,Zone.PLAY,zonePosition:m.ZonePosition+1,preserveBoardMinionState:true);
        }
    }
}
