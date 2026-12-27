using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// <summary>Wild March of the Lich King class cards; shared Core printings retain their native effects.</summary>
    internal static partial class MarchLichKingClassCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbf, string id, Action<Card> configure = null) => register(dbf,id,card => {
                card.Implemented=true; card.ExcludeFromLegacyRandomPools=true; configure?.Invoke(card);
            });

            // Death Knight. Reuse reviewed Core effects rather than replacing global definitions.
            Register(80083,"RLK_116",NecroticMortician.Configure);
            Register(80089,"RLK_121",AcolyteOfDeath.Configure);
            Register(80830,"RLK_506",BoneguardCommander.Configure);
            Register(80644,"RLK_706",AlexandrosMograine.Configure);
            Register(80088,"RLK_120",card=> SetPower(card,(g,c,s,t,k)=>{
                var food=Pick(g,c.DeckZone.OfType<Minion>());
                if(food==null)return;
                c.SetasideZone.Add(c.DeckZone.Remove(food)); CorpseRules.Gain(c,4);
            }));
            Register(86733,"RLK_225",card=>SetPower(card,(g,c,s,t,k)=>{
                foreach(var enemy in c.Opponent.BoardZone.Interactable.ToArray()) Buff(g,s,enemy,"RLK_225e");
            }));
            Register(86734,"RLK_225e",card=>card.Power=new Power{DeathrattleTask=new SummonOpTask("RLK_118t3")});

            // Druid.
            Register(85041,"RLK_650",card=>card.Power=new Power{DeathrattleTask=new SummonTask("RLK_650t")});
            Register(85043,"RLK_650t",card=>card.Power=new Power{DeathrattleTask=new SummonTask("RLK_650t2")});
            Register(85045,"RLK_650t2");
            Register(85046,"RLK_651",card=>card.Power=new Power{Aura=new AdaptiveCostEffect(p=>p.Controller.Hero.Armor)});
            Register(85047,"RLK_652",card=> {
                card.ConsumesHistory=true;
                SetPower(card,(g,c,s,t,k)=> {
                    var deaths=g.HistoryFacts.Query.FriendlyDeaths(c.Id).Where(f=>f.Definition.ReadDefinition().Cost<=2).ToArray();
                    foreach(var death in Sample(g,deaths,c.BoardZone.FreeSpace)) ComplexTask.SummonRecordedDeath(c,s,death);
                });
            });
            Register(85049,"RLK_654",card=>{ card.Power=new Power(); ChooseOneOptions.Overrides["RLK_654"]=new[]{"RLK_654a","RLK_654b"}; });
            Register(86224,"RLK_654a",card=>card.Power=new Power{PowerTask=new ArmorTask(12)});
            Register(86225,"RLK_654b",card=>card.Power=new Power{PowerTask=new SummonTask("RLK_654t",2)});
            Register(86175,"RLK_654t");
            Register(85050,"RLK_655",card=>{
                Target(card);
                SetPower(card,(g,c,s,t,k)=>{
                    if(t is not Minion victim)return;
                    foreach(var undead in c.BoardZone.Interactable.Where(m=>m.IsRace(Race.UNDEAD)).ToArray()) {
                        bool attack=victim.AttackDamage>0, health=victim.Health>0;
                        if(!attack&&!health)break;
                        string suffix=attack&&health?"":attack?"a":"b";
                        Buff(g,s,victim,"RLK_655e"+suffix); Buff(g,s,undead,"RLK_655e2"+suffix);
                    }
                    if(victim.Health<=0)victim.Destroy();
                });
            });
            Register(85098,"RLK_655e",card=>Enchant(card,Effects.AttackHealth_N(-1)));
            Register(96181,"RLK_655e2",card=>Enchant(card,Effects.AttackHealth_N(1)));
            Register(96182,"RLK_655e2a",card=>Enchant(card,Effects.Attack_N(1)));
            Register(96183,"RLK_655e2b",card=>Enchant(card,Effects.Health_N(1)));
            Register(96184,"RLK_655ea",card=>Enchant(card,Effects.Attack_N(-1)));
            Register(96185,"RLK_655eb",card=>Enchant(card,Effects.Health_N(-1)));
            Register(85051,"RLK_656",card=>card.Power=new Power{PowerTask=ComplexTask.Create(new ArmorTask(4),new AddEnchantmentTask("RLK_656e",EntityType.CONTROLLER))});
            Register(86212,"RLK_656e",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_START){
                TriggerSource=TriggerSource.FRIENDLY, SingleTask=ComplexTask.Create(new ArmorTask(4),new CustomTask((g,c,s,t,k)=>{if(s is Enchantment e)e.Remove();}))
            }});
            Register(85052,"RLK_657",Underking.Configure);
            Register(85053,"RLK_658",card=>{
                Target(card, friendly:true, optional:true, race:Race.UNDEAD);
                SetPower(card,(g,c,s,t,k)=>{
                    if(t is not Minion victim)return;
                    int attack=victim.AttackDamage; victim.Destroy();
                    if(attack<=0)return;
                    foreach(var ally in c.BoardZone.Interactable.Where(m=>m!=victim&&!m.IsDead).ToArray())
                        Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_658e"),(IPlayable)s,ally,attack);
                });
            });
            Register(86184,"RLK_658e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0)){UseScriptTag=true}});
            Register(86510,"NX2_012",card=>{
                Target(card);
                SetPower(card,(g,c,s,t,k)=>{
                    Buff(g,s,c.Hero,"NX2_012e");
                    new DamageTask(c.Hero.AttackDamage,EntityType.TARGET).Process(g,c,s,t,k);
                });
            });
            Register(86511,"NX2_012e",card=>TempAttack(card,2));

            Register(86508,"NX2_011",card=>{
                card.HandProgress=new HandProgressDefinition("NX2_011t",card[GameTag.TAG_SCRIPT_DATA_NUM_1],HandProgressMode.OwnerDeaths);
                card.Power=new Power{PowerTask=new DrawTask(3)};
            });
            Register(86509,"NX2_011t",card=>card.Power=new Power{PowerTask=new DrawTask(3)});

            // Hunter.
            Register(84007,"RLK_804",card=>{
                Target(card); card.PoweredUpWhen(ManathirstRules.Active);
                SetPower(card,(g,c,s,t,k)=>{
                    int amount=SpellDamageRules.Amount((IPlayable)s,2);
                    new DamageTask(2,EntityType.TARGET,true).Process(g,c,s,t,k);
                    if(ManathirstRules.Active((IPlayable)s))new DrawTask(amount).Process(g,c,s,t,k);
                });
            });
            Register(84250,"RLK_818",card=>SetPower(card,(g,c,s,t,k)=>{
                var enemies=c.Opponent.BoardZone.Interactable.Cast<IPlayable>().Append(c.Opponent.Hero).ToArray();
                foreach(var enemy in Sample(g,enemies,3)) new DamageTask(1,EntityType.TARGET,true).Process(g,c,s,enemy,k);
            }));
            Register(84266,"RLK_819",card=>SetPower(card,(g,c,s,t,k)=>{
                int count=Math.Min(c.BoardZone.FreeSpace,SpellDamageRules.Amount((IPlayable)s,1));
                if(count>0)new SummonTask("RLK_819t",count).Process(g,c,s,t,k);
            }));
            Register(84730,"RLK_819t");
            Register(84272,"RLK_820",card=>SetPower(card,(g,c,s,t,k)=>{
                foreach(var spell in c.HandZone.Concat(c.DeckZone).Where(Arcane).ToArray())Buff(g,s,spell,"RLK_826e");
            }));
            Register(84393,"RLK_826",card=>SetPower(card,(g,c,s,t,k)=>{
                foreach(var spell in c.HandZone.Where(Arcane).ToArray())Buff(g,s,spell,"RLK_826e");
            }));
            Register(98633,"RLK_826e",card=>Enchant(card,new Effect(GameTag.SPELLPOWER,EffectOperator.ADD,1)));
            Register(84398,"RLK_827",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.ATTACK){
                TriggerSource=TriggerSource.HERO, FastExecution=true, SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if(g.CurrentEventData?.EventTarget is Minion victim&&!victim.IsDead)Buff(g,s,victim,"RLK_827e");
                })
            }});
            Register(95150,"RLK_827e",card=>Enchant(card,Effects.SetMaxHealth(1)));
            Register(84400,"RLK_828",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_ATTACK){
                TriggerSource=TriggerSource.HERO, SingleTask=new CustomTask((g,c,s,t,k)=>{
                    foreach(var minion in c.BoardZone.Interactable.Cast<IPlayable>().Concat(c.HandZone).Concat(c.DeckZone).OfType<Minion>().Where(m=>!m.IsDead).ToArray())
                        Buff(g,s,minion,"RLK_828e");
                })
            }});
            Register(84401,"RLK_828e",card=>Enchant(card,Effects.AttackHealth_N(1)));
            Register(86570,"NX2_014",card=>SetPower(card,(g,c,s,t,k)=>{
                var pick=Pick(g,c.DeckZone.Where(p=>p is Spell&&p.Card.Cost==1)); if(pick!=null)Generic.Draw(c,pick);
            }));

            // Mage.
            Register(84421,"RLK_542",card=>card.Power=new Power{DeathrattleTask=new AddCardTo("RLK_843",EntityType.HAND,2)});
            Register(84426,"RLK_543",card=>card.Power=new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(1)){Condition=new SelfCondition(Arcane)}});
            Register(84428,"RLK_544",card=>card.Power=new Power{PowerTask=new SummonTask("RLK_544t",2)});
            Register(84427,"RLK_544t");
            Register(85035,"RLK_548",card=>card.Power=new Power{PowerTask=new AddCardTo("RLK_843",EntityType.HAND)});
            Register(86274,"RLK_843",card=>{
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}}); card.PoweredUpWhen(ManathirstRules.Active);
                SetPower(card,(g,c,s,t,k)=>new DamageTask(ManathirstRules.Active((IPlayable)s)?3:2,EntityType.TARGET,true).Process(g,c,s,t,k));
            });
            Register(86439,"NX2_002",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_CAST){
                TriggerSource=TriggerSource.FRIENDLY,SingleTask=new DamageTask(1,EntityType.OP_MINIONS)
            }});

            // Priest.
            Register(84132,"RLK_812",card=> {
                card.ConsumesHistory=true;
                SetPower(card,(g,c,s,t,k)=>Resurrect(g,c,s,f=>f.Definition.ReadDefinition().Cost<=3));
            });
            Register(84133,"RLK_813",card=>{
                card.ConsumesHistory=true;
                card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,k)=>Resurrect(g,c,s,f=>f.Races.Contains(Race.UNDEAD)||f.Races.Contains(Race.ALL)))};
            });
            Register(84204,"RLK_814",CrystalsmithCultist.Configure);
            Register(90644,"RLK_845",card=>card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,k)=>{
                var pick=Pick(g,c.Opponent.DeckZone.ToArray()); if(pick!=null)Generic.Copy(c,s,pick,Zone.HAND);
            })});
            Register(86619,"NX2_018",card=>card.Power=new Power{PowerTask=new DecisionBattlecryTask("wild/NX2_018/v1",
                DredgeRules.Choose(),new CustomTask((g,c,s,t,k)=>{
                    if(k.Playables.LastOrDefault()?.Card.IsRace(Race.UNDEAD)==true)new DamageTask(5,EntityType.OP_HERO).Process(g,c,s,t,k);
                }),DredgeRules.PutOnTop())});
            Register(86621,"NX2_019",card=>{
                Target(card);
                SetPower(card,(g,c,s,t,k)=>{
                    new DamageTask(2,EntityType.TARGET,true).Process(g,c,s,t,k);
                    if(t is Minion { IsDead:true })new DamageTask(3,EntityType.OP_HERO,true).Process(g,c,s,t,k);
                });
            });
            Register(86624,"NX2_020",card=>{
                Target(card);
                SetPower(card,(g,c,s,t,k)=>{
                    if(t is not Minion minion)return;
                    int health=minion.Health; minion.Destroy();
                    new HealTask(health,EntityType.FRIENDS).Process(g,c,s,t,k);
                });
            });

            // Paladin.
            Register(84388,"RLK_916",card=>{
                card.PoweredUpWhen(LegacyPoweredUpRules.HoldingDragon);
                SetPower(card,(g,c,s,t,k)=>{
                    if(LegacyPoweredUpRules.HoldingDragon((IPlayable)s))Buff(g,s,s,"RLK_916e");
                });
            });
            Register(95027,"RLK_916e",card=>Enchant(card,Effects.AttackHealth_N(1)));
            Register(84395,"RLK_918",card=>{
                Target(card,friendly:true); card.Power=new Power{PowerTask=ComplexTask.Create(
                    new AddEnchantmentTask("RLK_918e",EntityType.TARGET),new AddEnchantmentTask("RLK_918e2",EntityType.HERO))};
            });
            Register(84397,"RLK_918e",card=>Enchant(card,Effects.Attack_N(3)));
            Register(84996,"RLK_918e2",card=>TempAttack(card,2));
            Register(84737,"RLK_921",card=>card.Power=new Power{PowerTask=new DamageTask(2,EntityType.HERO)});
            Register(84739,"RLK_922",card=>{
                Target(card);
                SetPower(card,(g,c,s,t,k)=>{
                    Buff(g,s,t,"RLK_922e"); if(t is Minion m)m.HasDivineShield=true;
                    new DamageTask(3,EntityType.HERO,true).Process(g,c,s,t,k);
                });
            });
            Register(95028,"RLK_922e",card=>Enchant(card,Effects.AttackHealth_N(3)));
            Register(84749,"RLK_923",card=>{
                card.PoweredUpWhen(ManathirstRules.Active);
                SetPower(card,(g,c,s,t,k)=>{
                    Buff(g,s,c.Hero,"RLK_923e1"); if(ManathirstRules.Active((IPlayable)s))Buff(g,s,c.Hero,"RLK_923e3");
                });
            });
            Register(87293,"RLK_923e1",card=>TempAttack(card,3));
            Register(87294,"RLK_923e3",card=>card.Power=new Power{Enchant=new Enchant(Effects.Lifesteal){IsOneTurnEffect=true}});
            Register(84740,"RLK_924",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_SUMMON){
                TriggerSource=TriggerSource.MINIONS_EXCEPT_SELF,SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if((g.CurrentEventData?.EventSource as Minion??t as Minion) is Minion m &&
                        m!=s && m.Zone==c.BoardZone && !m.IsDead && m.AttackDamage<((Minion)s).AttackDamage) {
                        Buff(g,s,m,"RLK_924e"); m.HasDivineShield=true; ScorchingRavager.GrantRush(m);
                    }
                })
            }});
            Register(84927,"RLK_924e",card=>Enchant(card,Effects.Rush,new Effect(GameTag.DIVINE_SHIELD,EffectOperator.SET,1)));
            Register(86655,"NX2_021",card=>{
                card.PoweredUpWhen(ManathirstRules.Active);
                SetPower(card,(g,c,s,t,k)=>{
                    if(ManathirstRules.Active((IPlayable)s))new HealTask(5,EntityType.HERO).Process(g,c,s,t,k);
                    else new DamageTask(5,EntityType.HERO).Process(g,c,s,t,k);
                });
            });
            ApplyAdvanced(register);
        }

        private static bool Arcane(IPlayable card)=>card is Spell&&card.Card[GameTag.SPELL_SCHOOL]==1;
        private static void SetPower(Card card, Action<Game,Controller,IEntity,IPlayable,TaskStack> action)
            =>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,k)=>action(g,c,s,t,k))};
        private static void Enchant(Card card, params IEffect[] effects)=>card.Power=new Power{Enchant=new Enchant(effects)};
        private static void TempAttack(Card card,int amount)=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(amount)){IsOneTurnEffect=true}};
        private static void Buff(Game game,IEntity source,IEntity target,string id) {
            if(target!=null)Generic.AddEnchantmentBlock(game,Cards.FromId(id),(IPlayable)source,target);
        }
        private static void Target(Card card,bool friendly=false,bool optional=false,Race? race=null) {
            var req=new Dictionary<PlayReq,int>{{optional?PlayReq.REQ_TARGET_IF_AVAILABLE:PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}};
            if(friendly)req.Add(PlayReq.REQ_FRIENDLY_TARGET,0);
            if(race.HasValue)req.Add(PlayReq.REQ_TARGET_WITH_RACE,(int)race.Value);
            card.SetPlayRequirements(req);
        }
        private static T Pick<T>(Game game,IEnumerable<T> possible) where T:class {
            var choices=possible.ToArray(); if(choices.Length==0)return null;
            if(choices.Length>1)game.OnRandomHappened(true);
            return choices[game.Random.Next(choices.Length)];
        }
        private static T[] Sample<T>(Game game,IEnumerable<T> possible,int count) {
            var choices=possible.ToList(); var selected=new List<T>();
            while(selected.Count<count&&choices.Count>0){
                if(choices.Count>1)game.OnRandomHappened(true);
                int index=game.Random.Next(choices.Count); selected.Add(choices[index]);choices.RemoveAt(index);
            }
            return selected.ToArray();
        }
        private static void Resurrect(Game game,Controller c,IEntity source,Func<MinionDiedFact,bool> eligible) {
            if(c.BoardZone.IsFull)return;
            var death=Pick(game,c.Game.HistoryFacts.Query.FriendlyDeaths(c.Id).Where(eligible));
            if(death!=null)ComplexTask.SummonRecordedDeath(c,source,death);
        }
    }
}
