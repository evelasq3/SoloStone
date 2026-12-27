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
        private static void R(Action<int,string,Action<Card>> register,int dbf,string id,Action<Card> configure = null)
            => register(dbf,id,card => { card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;configure?.Invoke(card); });
        private static void Target(Card card,bool minion=false,bool optional=false,bool friendly=false,bool enemy=false)
        {
            var reqs=new Dictionary<PlayReq,int>{[optional?PlayReq.REQ_TARGET_IF_AVAILABLE:PlayReq.REQ_TARGET_TO_PLAY]=0};
            if(minion)reqs[PlayReq.REQ_MINION_TARGET]=0;if(friendly)reqs[PlayReq.REQ_FRIENDLY_TARGET]=0;if(enemy)reqs[PlayReq.REQ_ENEMY_TARGET]=0;
            card.SetPlayRequirements(reqs);
        }
        private static void Power(Card card,ISimpleTask task)=>card.Power=new Power{PowerTask=task};
        private static void Death(Card card,ISimpleTask task)=>card.Power=new Power{DeathrattleTask=task};
        private static void Triggered(Card card,TriggerType type,TriggerSource origin,ISimpleTask task)
            =>card.Power=new Power{Trigger=new Trigger(type){TriggerSource=origin,SingleTask=task}};
        private static void Enchant(Card card,params IEffect[] effects)=>card.Power=new Power{Enchant=new Enchant(effects)};
        private static void Buff(Game g,IEntity s,IPlayable target,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,target);
        private static T Pick<T>(Game g,IEnumerable<T> candidates) where T:class
        {
            var a=candidates.ToArray();if(a.Length==0)return null;if(a.Length>1)g.OnRandomHappened(true);return a.Length==1?a[0]:a[g.Random.Next(a.Length)];
        }
        private static bool Alive(Minion m)=>m!=null&&m.Zone==m.Controller.BoardZone&&!m.IsDead&&!m.Untouchable;
        private static IEnumerable<ICharacter> Characters(Controller c)=>c.BoardZone.Interactable.Where(Alive).Cast<ICharacter>().Append(c.Hero);
        private static bool GlowNoMinions(IPlayable p)=>NoMinions(p.Controller);
        private static bool GlowEvoker(IPlayable p)=>p[GameTag.TAG_SCRIPT_DATA_NUM_1]==0;
        private static bool GlowStitched(IPlayable p)=>p.Controller.IsComboActive||ManathirstRules.Active(p);
        private static bool GlowDiscard(IPlayable p)=>p.Controller.NumDiscardedThisGame>0;
        private static bool GlowArmor(IPlayable p)=>p.Controller.Hero.Armor>=5;
        private static bool GlowSix(IPlayable p)=>p.Controller.BaseMana>=6;
        private static bool GlowFive(IPlayable p)=>p.Controller.BaseMana>=5;
        private static bool GlowDragon(IPlayable p)=>p.Controller.HandZone.Any(e=>e.Id!=p.Id&&e.Card.IsRace(Race.DRAGON));
        private static bool NoMinions(Controller c)=>c.DeckZone.All(e=>!(e is Unknown)&&e.Card.Type!=CardType.MINION);
        private static bool Outcast(Card card)=>card[GameTag.OUTCAST]!=0;
        private static Card OutcastCard(Game g,Controller c,IEntity s)=>Pick(g,Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(Outcast));
        private static IPlayable Give(Controller c,IEntity s,Card card,int position=-1)
        {
            if(card==null||c.HandZone.IsFull)return null;
            var entity=Entity.FromCard(c,card,new EntityData{[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id});
            return Generic.AddHandPhaseAt(c,entity,position)?entity:null;
        }
        private static int Damaged(Controller c)=>Characters(c).Count(e=>e.Damage>0);
        private static ISimpleTask Dmg(int n,EntityType type,bool spell=false)=>new DamageTask(n,type,spell);
        private static ISimpleTask Grant(string id,EntityType entity)=>new AddEnchantmentTask(id,entity);
        private static ISimpleTask RandomEnemyDamage(int amount)=>new CustomTask((g,c,s,t,k)=>{
            var victim=Pick(g,Characters(c.Opponent));if(victim!=null)Dmg(amount,EntityType.TARGET).Process(g,c,s,victim,k);
        });
        internal static void Apply(Action<int,string,Action<Card>> r)
        {
            DemonHunter(r);Rogue(r);Shaman(r);Warlock(r);Warrior(r);Neutral(r);Concoctions(r);ComplexRemaining(r);
        }
        private static void DemonHunter(Action<int,string,Action<Card>> r)
        {
            R(r,84230,"RLK_206",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
                var drawn=Generic.Draw(c);if(drawn==null||drawn.Card.Type==CardType.MINION)return;
                var enemies=Characters(c.Opponent).ToArray();var victim=Pick(g,enemies.Where(e=>e.Health==enemies.Min(m=>m.Health)));
                if(victim!=null)Dmg(4,EntityType.TARGET,true).Process(g,c,s,victim,k);
            })));
            R(r,84232,"RLK_207",card=>Power(card,new CustomTask((g,c,s,t,k)=>{if(OutcastRules.PlayedFromEdge((IPlayable)s))Grant("RLK_207e",EntityType.CONTROLLER).Process(g,c,s,t,k);})));
            R(r,86408,"RLK_207e",IllidariStudies.ConfigureDiscount);
            R(r,84233,"RLK_208",card=>{Target(card);card.PoweredUpWhen(GlowNoMinions);Power(card,new CustomTask((g,c,s,t,k)=>{
                Dmg(4,EntityType.TARGET,true).Process(g,c,s,t,k);if(NoMinions(c))new SummonTask("BT_036t",4).Process(g,c,s,t,k);
            }));});
            R(r,84235,"RLK_209",card=>{card.PoweredUpWhen(ManathirstRules.Active);Power(card,new CustomTask((g,c,s,t,k)=>{
                if(ManathirstRules.Active((IPlayable)s))s[GameTag.LIFESTEAL]=1;Dmg(1,EntityType.ENEMIES,true).Process(g,c,s,t,k);
            }));});
            R(r,84239,"RLK_210",card=>Triggered(card,TriggerType.AFTER_PLAY_CARD,TriggerSource.FRIENDLY,new CustomTask((g,c,s,t,k)=>{
                if(t!=null&&Outcast(t.Card))Give(c,s,OutcastCard(g,c,s));
            })));
            R(r,84240,"RLK_211",card=>{card.PoweredUpWhen(GlowNoMinions);Power(card,new CustomTask((g,c,s,t,k)=>new SummonTask("RLK_211t",NoMinions(c)?4:2).Process(g,c,s,t,k)));});
            R(r,86611,"RLK_211t");
            R(r,84242,"RLK_212",card=>Triggered(card,TriggerType.TAKE_DAMAGE,TriggerSource.SELF,new CustomTask((g,c,s,t,k)=>{
                if(Alive(s as Minion)&&g.CurrentEventData?.EventNumber>0)Dmg(g.CurrentEventData.EventNumber,EntityType.OP_HERO).Process(g,c,s,t,k);
            })));
            R(r,84244,"RLK_213",card=>{card.ConsumesHistory=true;card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Game.HistoryFacts.Query.Plays().Count(f=>f.ControllerId==p.Controller.Id&&f.DefinitionKnown&&Outcast(f.Definition.ReadDefinition()))) };});
            R(r,84260,"RLK_215",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
                foreach(int position in new[]{0,-1}){var given=Give(c,s,OutcastCard(g,c,s),position);if(given!=null)Effects.ReduceCost(2).ApplyTo(given);}
            })));
            R(r,86669,"NX2_024",card=>Death(card,Dmg(4,EntityType.HERO)));
            R(r,86671,"NX2_025",card=>Death(card,new CustomTask((g,c,s,t,k)=>Give(c,s,OutcastCard(g,c,s)))));
            R(r,86672,"NX2_026",card=>{card.PoweredUpWhen(GlowEvoker);card.Power=new Power{
                HandEntryTask=new CustomTask((g,c,s,t,k)=>s[GameTag.TAG_SCRIPT_DATA_NUM_1]=3),
                Trigger=new Trigger(TriggerType.AFTER_CAST){TriggerActivation=TriggerActivation.HAND,TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask((g,c,s,t,k)=>{if(s.Zone==c.HandZone&&t is Spell)s[GameTag.TAG_SCRIPT_DATA_NUM_1]=Math.Max(0,s[GameTag.TAG_SCRIPT_DATA_NUM_1]-1);})},
                PowerTask=new CustomTask((g,c,s,t,k)=>{
                    if(s[GameTag.TAG_SCRIPT_DATA_NUM_1]!=0||c.BoardZone.IsFull)return;
                    var demon=Pick(g,c.DeckZone.OfType<Minion>().Where(m=>m.Card.Identity!=s.Card.Identity&&m.Card.IsRace(Race.DEMON)));
                    if(demon!=null)Generic.SummonBlock(g,(Minion)c.DeckZone.Remove(demon),-1,s);
                })};});
        }
        private static void Rogue(Action<int,string,Action<Card>> r)
        {
            R(r,84383,"RLK_216",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
                foreach(var d in c.DeckZone.Where(e=>e.Card[GameTag.DEATHRATTLE]>0).ToArray())Buff(g,s,d,"RLK_216e");
            })));
            R(r,84384,"RLK_216e",card=>Enchant(card,Effects.ReduceCost(1)));
            R(r,84385,"RLK_217",card=>Death(card,new CustomTask((g,c,s,t,k)=>{
                var donor=Pick(g,c.DeckZone.OfType<Minion>().Where(m=>!m.Card.IsSameCardAs(s.Card)&&m.HasDeathrattle));
                if(donor==null||c.HandZone.IsFull)return;
                Generic.Copy(c,s,donor,Zone.HAND,initialize:copy=>{Buff(g,s,copy,"RLK_217e");Buff(g,s,copy,"RLK_217e2");});
            })));
            R(r,84386,"RLK_217e",card=>Enchant(card,new Effect(GameTag.ATK,EffectOperator.SET,4),new Effect(GameTag.HEALTH,EffectOperator.SET,4)));
            R(r,96154,"RLK_217e2",card=>Enchant(card,Effects.ReduceCost(4)));
            R(r,86092,"RLK_567",ShadowOfDemise.Configure);
            R(r,86209,"RLK_573",card=>{Target(card);card.Power=new Power{PowerTask=Dmg(1,EntityType.TARGET,true),ComboTask=ComplexTask.Create(Dmg(1,EntityType.TARGET,true),new DrawTask(1))};});
            R(r,86481,"NX2_004",card=>{Target(card,true);card.ConsumesHistory=true;
                static bool Other(IPlayable p)=>p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.ThisTurn).Any(f=>f.ControllerId==p.Controller.Id&&f.EntityId!=p.Id&&f.DefinitionKnown&&f.Definition.ReadDefinition().Class!=CardClass.NEUTRAL&&f.Definition.ReadDefinition().Class!=p.Controller.HeroClass);
                card.PoweredUpWhen(Other);Power(card,new CustomTask((g,c,s,t,k)=>Dmg(Other((IPlayable)s)?4:1,EntityType.TARGET,true).Process(g,c,s,t,k)));});
            R(r,86487,"NX2_006",card=>Triggered(card,TriggerType.AFTER_ATTACK,TriggerSource.HERO,new SummonTask("NX2_006t")));
            R(r,86488,"NX2_006t");
        }
        private static void Shaman(Action<int,string,Action<Card>> r)
        {
            R(r,86132,"RLK_550",card=>Power(card,new CustomTask((g,c,s,t,k)=>{foreach(var ally in c.BoardZone.Interactable.Where(m=>Alive(m)&&m.Id!=s.Id).ToArray())Buff(g,s,ally,"RLK_550e");})));
            R(r,86133,"RLK_550e",card=>Death(card,Grant("RLK_550e2",EntityType.MINIONS)));
            R(r,98783,"RLK_550e2",card=>Enchant(card,Effects.Attack_N(1),Effects.Health_N(1)));
            R(r,86136,"RLK_551",card=>Death(card,RandomEnemyDamage(3)));
            R(r,86150,"RLK_553",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
                var ctx=new EffectContext(g,c.Id,s.Id,stack:k);for(int i=0;i<2;i++){var drawn=ctx.DrawWhere(e=>e.Card.Type==CardType.MINION);if(drawn==null)break;if(drawn.Card.Cost>=5)ctx.Summon("RLK_553t");}
            })));
            R(r,86140,"RLK_553t");
            R(r,86186,"RLK_554",card=>Death(card,new SummonTask("RLK_554t")));
            R(r,90202,"RLK_554t");
            R(r,84209,"RLK_909",card=>{Target(card,true);Power(card,Grant("RLK_909e",EntityType.TARGET));});
            R(r,84210,"RLK_909e",card=>Death(card,new SummonTask("RLK_909t",2)));
            R(r,84212,"RLK_910",card=>Power(card,Grant("RLK_910e",EntityType.MINIONS)));
            R(r,84218,"RLK_910e",card=>Death(card,RandomEnemyDamage(3)));
            R(r,84219,"RLK_911",card=>Power(card,new CustomTask((g,c,s,t,k)=>{
                var copies=new List<Minion>();foreach(var donor in c.HandZone.OfType<Minion>().ToArray()){if(c.BoardZone.IsFull)break;if(Generic.Copy(c,s,donor,Zone.PLAY)is Minion copy&&Alive(copy))copies.Add(copy);}
                foreach(var copy in copies.Where(Alive)){var victim=Pick(g,c.Opponent.BoardZone.Interactable.Where(Alive));if(victim!=null)Generic.AttackBlock(c,copy,victim,true,false);}
                foreach(var copy in copies.Where(Alive))copy.Destroy();
            })));
            R(r,84234,"RLK_913",card=>Triggered(card,TriggerType.AFTER_ATTACK,TriggerSource.SELF,new CustomTask((g,c,s,t,k)=>{
                if(g.CurrentEventData?.EventTarget is Minion victim&&victim.IsDead&&!c.BoardZone.IsFull)new SummonTask(victim.Card.Id).Process(g,c,s,t,k);
            })));
            R(r,86502,"NX2_007",card=>{card.ConsumesHistory=true;
                static bool Elemental(IPlayable p)=>p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.PreviousTurnOf(p.Controller.Id)).Any(f=>f.ControllerId==p.Controller.Id&&f.DefinitionKnown&&f.Definition.ReadDefinition().IsRace(Race.ELEMENTAL));
                card.PoweredUpWhen(Elemental);Power(card,new CustomTask((g,c,s,t,k)=>{if(Elemental((IPlayable)s))new SummonTask("NX2_007t",3).Process(g,c,s,t,k);}));});
            R(r,86503,"NX2_007t");
            R(r,86505,"NX2_009",card=>{Target(card,true);Power(card,new CustomTask((g,c,s,t,k)=>{
                if(t is Minion){ComplexTask.Freeze(EntityType.TARGET).Process(g,c,s,t,k);Generic.Copy(c,s,t,Zone.HAND);}
            }));});
        }
    }
}
