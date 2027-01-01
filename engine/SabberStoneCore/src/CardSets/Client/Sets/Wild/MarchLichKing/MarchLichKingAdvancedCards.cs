using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class MarchLichKingClassCards
    {
        internal static void RecastSpellsFromOutsideDeck(Game g,Controller c,IEntity s)
        {
            var spells=g.HistoryFacts.Query.Casts().Where(f=>f.ControllerId==c.Id&&f.CasterKind==HistoryCastKind.Player
                &&f.Outcome==HistoryCastOutcome.Completed&&f.DefinitionKnown&&!g.HistoryFacts.Query.StartedInDeck(f.EntityId,c.Id))
                .Select(f=>f.Definition.ReadDefinition()).ToArray();
            foreach(var spell in spells){
                if(g.State==State.COMPLETE)break;
                AutoPlayRules.Play(Entity.FromCard(c,spell,zone:c.SetasideZone),s);
            }
        }

        private static void ApplyAdvanced(Action<int,string,Action<Card>> register)
        {
            void Register(int dbf,string id,Action<Card> configure=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;configure?.Invoke(card);
            });

            Register(85054,"RLK_659",card=>card.Power=new Power{PowerTask=ComplexTask.Create(new ArmorTask(5),new CustomTask((g,c,s,t,k)=>CostRules.GrantMinionArmor((IPlayable)s)))});
            Register(86185,"RLK_659e",card=>card.Power=new Power());
            Register(83089,"RLK_527",card=>SetPower(card,(g,c,s,t,k)=>Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_527e2"),(IPlayable)s,c,2)));
            Register(83097,"RLK_527e2",card=>card.Power=new Power{Trigger=new MultiTrigger(
                new Trigger(TriggerType.AFTER_SUMMON){SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if((g.CurrentEventData?.EventSource as Minion??t as Minion) is Minion dragon&&dragon.Zone==c.BoardZone&&dragon.IsRace(Race.DRAGON)){
                        dragon.HasTaunt=true;dragon.HasDivineShield=true;
                    }
                })},
                new Trigger(TriggerType.TURN_END){SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if(s is Enchantment actor&&--actor[GameTag.TAG_SCRIPT_DATA_NUM_1]<=0)actor.Remove();
                })})});
            Register(84399,"RLK_919",card=>SetPower(card,(g,c,s,t,k)=>{
                foreach(var owner in new[]{c,c.Opponent}){
                    // untouchable-ok: Anachronos records raw physical Slots indices to restore minions around Locations.
                    foreach(var minion in owner.BoardZone.Slots.Select((entry,index)=>(m:entry as Minion,ZonePosition:index)).Where(item=>item.m!=null&&item.m!=s&&!item.m.Untouchable&&!item.m.IsDead&&!item.m.ToBeDestroyed).ToArray()){
                        owner.BoardZone.Remove(minion.m);
                        foreach(var att in minion.m.AppliedEnchantments?.ToArray()??Array.Empty<Enchantment>())
                            att.SuspendEffects();
                        PayloadRules.Retain(owner,s.Id,minion.m);
                        minion.m[PayloadRules.Policy]=(int)PayloadPolicy.ShowAll;
                        minion.m[PayloadRules.Value]=minion.ZonePosition;
                        owner.SetasideZone.Add(minion.m);
                    }
                }
                g.AuraUpdate();
                Generic.AddEnchantmentBlock(g,Cards.FromId("RLK_919e"),(IPlayable)s,c,g.Turn+2,s.Id);
            }));
            Register(84420,"RLK_919e",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.TURN_START){EitherTurn=true,
                SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if(s is not Enchantment actor||g.Turn<actor.ScriptTag1)return;
                    foreach(var owner in new[]{c,c.Opponent}){
                        foreach(var minion in PayloadRules.Entries(owner,actor[GameTag.TAG_SCRIPT_DATA_NUM_2]).OfType<Minion>().OrderBy(m=>m[PayloadRules.Value]).ToArray()){
                            int position=minion[PayloadRules.Value];owner.SetasideZone.Remove(minion);
                            minion[PayloadRules.Stored]=0;minion[PayloadRules.Owner]=0;minion[PayloadRules.Key]=0;minion[PayloadRules.Policy]=0;minion[PayloadRules.Value]=0;
                            if(!owner.BoardZone.IsFull){
                                owner.BoardZone.Add(minion,Math.Min(position,owner.BoardZone.SlotCount),false,true,true);
                                minion.NumAttacksThisTurn=0;minion.AttackableByRush=false;
                                if(!minion.IsFrozen)minion.IsExhausted=false;
                                if(!minion.IsSilenced)
                                    foreach(var att in minion.AppliedEnchantments?.ToArray()??Array.Empty<Enchantment>())
                                        att.ResumeEffects();
                            }
                            else owner.GraveyardZone.Add(minion);
                        }
                    }
                    g.AuraUpdate();
                    actor.Remove();
                })
            }});
            Register(87325,"NX2_035",card=>{
                card.ConsumesHistory=true;card.PoweredUpWhen(SirenReady);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,SirenProgress);
                SetPower(card,(g,c,s,t,k)=>{
                    if(!SirenReady((IPlayable)s))return;
                    var victims=Sample(g,c.Opponent.BoardZone.Interactable.ToArray(),3);
                    ComplexTask.Freeze(EntityType.STACK).Process(g,c,s,t,new TaskStack{Playables=victims.Cast<IPlayable>().ToList()});
                });
            });
            Register(86507,"NX2_010",card=>{
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card,new AddEnchantmentTask("NX2_010e",EntityType.SOURCE));
            });
            Register(93126,"NX2_010e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(4),Effects.Health_N(4),Effects.Charge)});

            Register(84237,"RLK_817",card=>card.Power=new Power{PowerTask=new DecisionSpellTask("wild/RLK_817/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells,DiscoverEntityAction.Select),
                new CustomTask((g,c,s,t,k)=>{
                    var chosen=k.Playables.LastOrDefault();
                    if(chosen?.Zone!=c.DeckZone)return;
                    if(Arcane(chosen))Buff(g,s,chosen,"RLK_826e");
                    Generic.Draw(c,chosen);
                }))});
            Register(84274,"RLK_821",BuildABeast.Configure);
            Register(84392,"RLK_825",card=>{
                card.ConsumesHistory=true;
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_IF_AVAILABLE,0}});
                SetPower(card,(g,c,s,t,k)=>{
                    int amount=2+g.HistoryFacts.Query.AttacksFinished().Count(f=>f.ControllerId==c.Id&&f.AttackerType==CardType.HERO&&f.ReachedCombat);
                    if(t!=null)new DamageTask(amount,EntityType.TARGET).Process(g,c,s,t,k);
                });
            });
            Register(86567,"NX2_013",card=>ConfigureZombees(card,"NX2_013t"));
            Register(87277,"NX2_013t");
            Register(87910,"NX2_013t2",card=>ConfigureZombees(card,"NX2_013t3"));
            Register(87911,"NX2_013t3");
            Register(86574,"NX2_015",card=>{
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power=new Power{PowerTask=new DecisionSpellTask("wild/NX2_015/v1",
                    new DiscoverThenContinueTask((g,c,s,k)=>c.BoardZone.IsFull?Array.Empty<Card>():
                        Sample(g,c.DeckZone.OfType<Minion>().Where(m=>m.IsRace(Race.BEAST))
                            .GroupBy(m=>m.Card.Identity).Select(gr=>gr.First().Card),3),
                        (s,offer)=>{
                            var candidate=Pick(s.Game,s.Controller.DeckZone.OfType<Minion>().Where(m=>m.Card.Identity==offer.Card.Identity));
                            if(candidate==null)return;
                            offer[DiscoverRealRules.BoundEntity]=candidate.Id;
                            DiscoverRealRules.CopyDisplay(offer,candidate);
                            DiscoverRealRules.PrepareDiscover(s,offer);
                        }),
                    new CustomTask((g,c,s,t,k)=>{
                        var proxy=k.Playables.LastOrDefault();
                        if(proxy==null||c.BoardZone.IsFull||!g.IdEntityDic.TryGetValue(proxy[DiscoverRealRules.BoundEntity],out var chosen)||chosen is not Minion beast||beast.Zone!=c.DeckZone)return;
                        Generic.SummonBlock(g,c.DeckZone.Remove(beast) as Minion,-1,s);
                        if(ManathirstRules.Active((IPlayable)s)&&beast.Zone==c.BoardZone&&!c.BoardZone.IsFull)Generic.Copy(c,s,beast,Zone.PLAY);
                    }))};
            });

            Register(84390,"RLK_541",card=>RepeatRules.Declare(card,RepeatRules.ArcaneSpell));
            Register(84736,"RLK_545",card=>SetPower(card,(g,c,s,t,k)=>{
                var pool=Cards.RandomPool(g,PoolDestination.Transform,s,c).All.Where(d=>d.Type==CardType.SPELL).ToArray();
                foreach(var spell in c.HandZone.OfType<Spell>().ToArray()){
                    int oldCost=spell.Cost;
                    var next=Pick(g,pool.Where(d=>d.Cost==oldCost+3));
                    if(next==null)continue;
                    var transformed=Generic.ChangeEntityBlock(c,spell,next,true);
                    if(transformed is Playable playable)CostRules.AddModifier(playable,EffectOperator.SET,oldCost);
                }
            }));
            Register(84752,"RLK_546",card=>card.Power=new Power{PowerTask=new DecisionSpellTask("wild/RLK_546/v1",
                new DiscoverThenContinueTask((g,c,s,k)=>SpellOffers(g,c,s,max:3),DiscoverRealRules.PrepareDiscover),
                new CustomTask((g,c,s,t,k)=>{var first=Receive(c,k);k.Number2=first?.Id??0;}),
                new DiscoverThenContinueTask((g,c,s,k)=>SpellOffers(g,c,s,max:3),DiscoverRealRules.PrepareDiscover),
                new CustomTask((g,c,s,t,k)=>{
                    var second=Receive(c,k);
                    if(second is not Playable b||!g.IdEntityDic.TryGetValue(k.Number2,out var first)||first is not Playable a||a.Zone!=c.HandZone)return;
                    int x=a.Card.Cost,y=b.Card.Cost;CostRules.AddModifier(a,EffectOperator.SET,y);CostRules.AddModifier(b,EffectOperator.SET,x);
                }))});
            Register(85034,"RLK_547",card=>card.Power=new Power{PowerTask=new DecisionBattlecryTask("wild/RLK_547/v1",
                new DiscoverThenContinueTask((g,c,s,k)=>SpellOffers(g,c,s,anyClass:true),DiscoverRealRules.PrepareDiscover),
                new CustomTask((g,c,s,t,k)=>{var chosen=Receive(c,k);if(chosen!=null)Buff(g,s,chosen,"RLK_547e");}))});
            Register(93962,"RLK_547e",card=>Enchant(card,Effects.ReduceCost(1)));
            Register(86438,"NX2_001",card=>SetPower(card,(g,c,s,t,k)=>{
                for(int i=0;i<2&&!c.HandZone.IsFull;i++){
                    var pool=new OfflinePoolFilter(PoolScope.Past,PoolClassMode.Exact,CardClass.MAGE,type:CardType.SPELL);
                    var pick=OfflineCardPools.Pick(g,pool,CardClass.MAGE,s.Card.AssetId,PoolDestination.Hand,c);
                    if(pick!=null&&Wild.Dragons.DragonsModules.AddCardToHand(c,s,pick) is Playable spell)CostRules.AddModifier(spell,EffectOperator.SUB,2);
                }
            }));
            Register(86440,"NX2_003",card=>{
                card.ConsumesHistory=true;card.PoweredUpWhen(SpellPreviousTurn);
                card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,k)=>{
                    if(SpellPreviousTurn((IPlayable)s))new DiscoverTask(CardType.MINION,tagValueCriteria:(GameTag.CARDRACE,RelaSign.EQ,(int)Race.ELEMENTAL)).Process(g,c,s,t,k);
                })};
            });
            Register(84003,"RLK_803",card=>{
                card.ConsumesHistory=true;
                SetPower(card,(g,c,s,t,k)=>{
                    if(c[RepeatRules.RommathUsed]!=0)return;
                    c[RepeatRules.RommathUsed]=1;
                    RecastSpellsFromOutsideDeck(g,c,s);
                });
            });

            Register(84391,"RLK_917",card=>{
                card.PoweredUpWhen(ManathirstRules.Active);
                card.Power=new Power{PowerTask=new DecisionSpellTask("wild/RLK_917/v1",
                    new DiscoverThenContinueTask((g,c,s,k)=>Sample(g,Cards.RandomPool(g,PoolDestination.Hand,s,c).ClassAndNeutral(c.HeroClass)
                        .Where(d=>d.Type==CardType.MINION&&d.IsRace(Race.DRAGON)).Distinct(CardIdentity.Comparer),3),DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g,c,s,t,k)=>{
                        Receive(c,k);
                        if(ManathirstRules.Active((IPlayable)s))new SummonTask("RLK_917t").Process(g,c,s,t,k);
                    }))};
            });
            Register(87295,"RLK_917t");
            Register(86661,"NX2_023",card=>{
                card.PoweredUpWhen(NoNeutral);
                SetPower(card,(g,c,s,t,k)=>{
                    if(!NoNeutral((IPlayable)s))return;
                    var candidates=c.DeckZone.OfType<Minion>().ToList();
                    var tribes=new[]{Race.UNDEAD,Race.MURLOC,Race.DEMON,Race.MECHANICAL,Race.ELEMENTAL,Race.BEAST,Race.TOTEM,Race.PIRATE,Race.DRAGON,Race.QUILBOAR,Race.NAGA,Race.DRAENEI};
                    foreach(var tribe in Sample(g,tribes,tribes.Length)){
                        var chosen=Pick(g,candidates.Where(m=>m.IsRace(tribe)));if(chosen==null)continue;
                        candidates.Remove(chosen);Generic.Draw(c,chosen);
                    }
                });
            });
            Register(84923,"RLK_927",card=>card.Power=new Power{PowerTask=new AddEnchantmentTask("RLK_927e",EntityType.CONTROLLER)});
            Register(90846,"RLK_927e",card=>card.Power=new Power{Aura=new Aura(AuraType.HAND,new Effect(GameTag.CARD_COSTS_HEALTH,EffectOperator.SET,1)){
                Condition=new SelfCondition(PaladinMinion),RemoveTrigger=(TriggerType.PLAY_MINION,new SelfCondition(PaladinMinion))
            }});

            Register(84207,"RLK_816",card=>card.Power=new Power{PowerTask=new AddCardTo("RLK_816t3",EntityType.HAND)});
            Register(85059,"RLK_816t3",card=>card.Power=new Power{PowerTask=new DecisionSpellTask("wild/RLK_816t3/v1",
                new CustomTask((g,c,s,t,k)=>{if(Generic.IsTrackedSpellBody(g,s))new AddCardTo("RLK_816t3",EntityType.HAND).Process(g,c,s,t,k);}),
                new DiscoverThenContinueTask((g,c,s,k)=>Sample(g,Cards.RandomPool(g,PoolDestination.Hand,s,c).ClassAndNeutral(c.HeroClass)
                    .Where(d=>d.Type==CardType.SPELL&&d[GameTag.SPELL_SCHOOL]==6).Distinct(CardIdentity.Comparer),3),DiscoverRealRules.PrepareDiscover),
                new CustomTask((g,c,s,t,k)=>Receive(c,k)))});
            Register(84358,"RLK_822",card=>card.Power=new Power{DeathrattleTask=new CustomTask((g,c,s,t,k)=>{
                var haunted=Pick(g,c.HandZone.ToArray());if(haunted!=null)FollowRules.Grant((IPlayable)s,haunted,"RLK_822e2");
            })});
            Register(86740,"RLK_822e2",card=>FollowRules.ConfigureGrant(card,new SummonTask("RLK_822t")));
            Register(93125,"RLK_822t");
            Register(84361,"RLK_823",card=>card.Power=new Power{PowerTask=new AddEnchantmentTask("RLK_823e",EntityType.CONTROLLER)});
            Register(84369,"RLK_823e",card=>card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_PLAY_MINION){
                TriggerSource=TriggerSource.MINIONS,SingleTask=new CustomTask((g,c,s,t,k)=>{
                    if((g.CurrentEventData?.EventSource as Minion??t as Minion) is Minion m&&m.Zone==c.BoardZone&&!m.IsDead&&m.IsRace(Race.UNDEAD))m[GameTag.REBORN]=1;
                })
            }});
        }

        private static int SirenProgress(IPlayable source){
            var query=source.Game.HistoryFacts.Query;
            long from=query.LatestHandEntry(source.Id)?.Sequence??long.MaxValue;
            return Math.Min(3,query.Casts(new HistoryWindow(from,long.MaxValue)).Count(f=>f.ControllerId==source.Controller.Id
                &&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed));
        }
        private static bool SirenReady(IPlayable source)=>SirenProgress(source)>=3;
        private static bool SpellPreviousTurn(IPlayable source){
            var query=source.Game.HistoryFacts.Query;
            return query.Casts(query.PreviousTurnOf(source.Controller.Id)).Any(f=>f.ControllerId==source.Controller.Id&&f.CasterKind==HistoryCastKind.Player&&f.Outcome==HistoryCastOutcome.Completed);
        }
        private static bool NoNeutral(IPlayable source)=>!source.Controller.DeckZone.Any(p=>p.Card.Class==CardClass.NEUTRAL);
        private static bool PaladinMinion(IPlayable source)=>source is Minion&&CardClassRules.IsAllowedInDeck(source.Card,CardClass.PALADIN)&&source.Card.Class!=CardClass.NEUTRAL;
        private static Card[] SpellOffers(Game g,Controller c,IEntity source,int max=int.MaxValue,bool anyClass=false)
            =>Sample(g,(anyClass?Cards.RandomPool(g,PoolDestination.Hand,source,c).All:
                Cards.RandomPool(g,PoolDestination.Hand,source,c).ClassAndNeutral(c.HeroClass))
                .Where(d=>d.Type==CardType.SPELL&&d.Cost<=max).Distinct(CardIdentity.Comparer),3);
        private static IPlayable Receive(Controller c,TaskStack k){
            var chosen=k.Playables.LastOrDefault();
            if(chosen==null||!Generic.RemoveFromZone(c,chosen))return null;
            Generic.AddHandPhase(c,chosen);return chosen.Zone==c.HandZone?chosen:null;
        }
        private static void ConfigureZombees(Card card,string token){
            card.Power=new Power{Trigger=new Trigger(TriggerType.AFTER_PLAY_MINION){
                TriggerSource=TriggerSource.OP_MINIONS,
                OwnerCondition=new SelfCondition(m=>!m.Controller.BoardZone.IsFull),
                SingleTask=ComplexTask.Secret(new CustomTask((g,c,s,t,k)=>{
                    if((g.CurrentEventData?.EventSource as Minion??t as Minion) is not Minion target||target.Zone!=c.Opponent.BoardZone)return;
                    var attackers=new List<Minion>();
                    for(int i=0;i<4&&!c.BoardZone.IsFull;i++){
                        var bee=(Minion)Entity.FromCard(c,Cards.FromId(token));Generic.SummonBlock(g,bee,-1,s);attackers.Add(bee);
                    }
                    foreach(var bee in attackers){
                        if(target.IsDead||target.Zone!=c.Opponent.BoardZone)break;
                        if(!bee.IsDead&&bee.Zone==c.BoardZone)new AttackTask(EntityType.SOURCE,EntityType.TARGET).Process(g,c,bee,target);
                    }
                }))
            }};
        }
    }
}
