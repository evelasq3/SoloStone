using System;
using System.Collections.Generic;
using System.Linq;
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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Festival.FestivalHelpers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Festival
{
    internal static class FestivalNeutralCards
    {
        private const int FizzleSnapshotKey = 18113;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbf, string id, Action<Card> cfg = null) => Register(register, dbf, id, cfg);

            // ETC_086 Amplified Elekk (10, 6/12 Beast): Taunt. Deathrattle: Deal 3 damage to all enemy minions.
            R(91076, "ETC_086", card => card.Power = new Power { DeathrattleTask = new DamageTask(3, EntityType.OP_MINIONS) });

            // ETC_087 Audio Amplifier (2, 2/3 Mech): Battlecry: Set your maximum Mana and hand size to 11.
            R(91078, "ETC_087", card => SetPower(card, (g, c, s, t, k) =>
            {
                c[GameTag.MAXRESOURCES] = 11;
                c[GameTag.MAXHANDSIZE] = 11;
            }));

            // ETC_088 Ghost Writer (5, 4/4 Undead): Battlecry: Discover a spell. Finale: Discover another.
            R(91080, "ETC_088", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/ETC_088/v1",
                        DiscoverOf(SpellOffers),
                        new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)),
                        DiscoverOf(SpellOffersIfFinale),
                        new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
                };
            });

            // ETC_089 Static Waveform (3, 5/6 Elemental): At the start of EACH turn, lose 1 Attack or Health (chosen randomly).
            R(91175, "ETC_089", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me))
                            Buff(g, me, me, g.Random.Next(2) == 0 ? "ETC_089e" : "ETC_089e2");
                    })
                }
            });
            R(91176, "ETC_089e", card => Enchant(card, Effects.Attack_N(-1)));
            R(95220, "ETC_089e2", card => Enchant(card, Effects.Health_N(-1)));

            // ETC_098 Worgen Roadie (3, 3/4): Battlecry: Summon a 0/3 Instrument Case for your opponent.
            R(91511, "ETC_098", card => SetPower(card, (g, c, s, t, k) => Summon(g, c.Opponent, Cards.FromId("ETC_098t"), s)));
            R(94860, "ETC_098t", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                var w = RandomPoolCard(g, c.Opponent, PoolDestination.Hand, s, x => x.Type == CardType.WEAPON);
                if (w != null) AddToHand(c.Opponent, w, s);
            }));

            // ETC_099 Concert Promo-Drake (8, 8/8 Dragon): Tradeable. Finale: Destroy an enemy minion.
            R(91659, "ETC_099", card =>
            {
                Target(card, enemy: true, optional: true);
                card.PoweredUpWhen(FinaleRules.IsReady);
                PoweredAim.Register(card, whilePowered: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s) && t is Minion m && Alive(m))
                        m.Destroy();
                });
            });

            // ETC_101 Cowbell Soloist (3, 4/2): Battlecry: If you control no other minions, deal 2 damage.
            R(91885, "ETC_101", card =>
            {
                Target(card, anyCharacter: true, optional: true);
                card.PoweredUpWhen(SoloistHandReady);
                PoweredAim.Register(card, whilePowered: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (Soloist(c, s) && t is ICharacter ch)
                        ch.TakeDamage((IPlayable)s, 2);
                });
            });

            // ETC_102 Air Guitarist (1, 1/1): Battlecry: Give your weapon +1 Durability.
            R(91986, "ETC_102", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_102e", EntityType.WEAPON) });
            R(95146, "ETC_102e", card => Enchant(card, new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // ETC_103 Hipster (2, 1/3): Battlecry: Discover a spell from your opponent's class that isn't in their deck.
            R(91989, "ETC_103", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/ETC_103/v1",
                    DiscoverOf(HipsterOffers),
                    new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
            });

            // ETC_104 Crowd Surfer (1, 1/1 Murloc): Deathrattle: Give ANY other minion +1/+1 and this Deathrattle.
            Action<Game, Controller, IEntity, IPlayable, TaskStack> crowdSurf = (g, c, s, t, k) =>
            {
                var dead = s as IPlayable;
                var all = g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable)
                    .Where(m => m.Id != (dead?.Id ?? 0) && !m.IsDead && !m.ToBeDestroyed).ToArray();
                if (all.Length > 0)
                    Buff(g, dead ?? s, all[g.Random.Next(all.Length)], "ETC_104e");
            };
            R(92243, "ETC_104", card => SetDeathrattle(card, crowdSurf));
            R(92244, "ETC_104e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(1)),
                DeathrattleTask = new CustomTask(crowdSurf)
            });

            // ETC_105 Stereo Totem (2, 0/3 Totem): At the end of your turn, give a random minion in your hand +2/+2.
            R(92246, "ETC_105", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var minions = c.HandZone.Where(p => p is Minion).ToArray();
                        if (minions.Length > 0) Buff(g, s, minions[g.Random.Next(minions.Length)], "ETC_105e");
                    })
                }
            });
            R(92247, "ETC_105e", card => Enchant(card, Effects.AttackHealth_N(2)));

            // ETC_106 Frequency Oscillator (1, 2/1 Mech): Battlecry: The next Mech you play costs (1) less.
            R(92249, "ETC_106", card => SetPower(card, (g, c, s, t, k) =>
            {
                var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("ETC_106e"));
                CostRules.AddNextCardRule(c, race: Race.MECHANICAL, reduction: 1, enchantmentId: actor.Id);
            }));
            R(95141, "ETC_106e", card => Enchant(card));

            // ETC_107 Rowdy Fan / ETC_108 Obsessive Fan / ETC_109 Annoying Fan
            R(92250, "ETC_107", card => { Target(card, optional: true); SetPower(card, FanBattlecry("ETC_107e")); });
            R(92251, "ETC_107e", card => FanEnchant(card, Effects.Attack_N(4)));
            R(103356, "ETC_107e2", card => Enchant(card));

            R(92252, "ETC_108", card => { Target(card, optional: true); SetPower(card, FanBattlecry("ETC_108e")); });
            R(92253, "ETC_108e", card => FanEnchant(card, Effects.StealthAuraEff));

            R(92254, "ETC_109", card => { Target(card, optional: true); SetPower(card, FanBattlecry("ETC_109e")); });
            R(92255, "ETC_109e", card => FanEnchant(card, new Effect(GameTag.CANT_ATTACK, EffectOperator.ADD, 1)));

            // ETC_110 Cover Artist (4, 3/3): Battlecry: Transform into a 3/3 copy of a minion.
            R(92256, "ETC_110", card =>
            {
                Target(card, optional: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion target || s is not Minion me || !Alive(me)) return;
                    new TransformCopyTask().Process(g, c, me, target);
                    if (g.IdEntityDic.TryGetValue(me.Id, out var now) && now is Minion copied && Alive(copied))
                        Buff(g, copied, copied, "ETC_110e");
                });
            });
            R(92257, "ETC_110e", card => Enchant(card, Effects.SetAttackHealth(3)));

            // ETC_111 Merch Seller (4, 3/5 Naga): At the end of your turn, put a random spell on the top of your opponent's deck.
            R(92258, "ETC_111", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var spell = RandomPoolCard(g, c, PoolDestination.Deck, s, x => x.Type == CardType.SPELL);
                        if (spell == null || c.Opponent.DeckZone.IsFull) return;
                        var entity = Entity.FromCard(c.Opponent, spell, new EntityData { [GameTag.CREATOR] = s.Id });
                        c.Opponent.DeckZone.Add(entity); // Top of deck
                    })
                }
            });

            // ETC_113 Photographer Fizzle (3, 3/3): Battlecry: Take a Snapshot of your current hand and shuffle it into your deck. (Once per game)
            R(92332, "ETC_113", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c[FestivalHandRules.FizzleSnapshotTaken] > 0) return;
                c[FestivalHandRules.FizzleSnapshotTaken] = 1;
                var hand = c.HandZone.Where(p => p.Id != s.Id).ToArray();
                var snapshot = Entity.FromCard(c, Cards.FromId("ETC_113t"), new EntityData
                {
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.TAG_SCRIPT_DATA_NUM_1] = hand.Length
                });
                snapshot[GameTag.TAG_SCRIPT_DATA_NUM_1] = hand.Length;
                for (int i = 0; i < hand.Length; i++)
                {
                    var stored = PayloadRules.Store(snapshot, FizzleSnapshotKey, hand[i], PayloadPolicy.Copy);
                    stored[PayloadRules.Value] = i;
                }
                Generic.ShuffleIntoDeck(c, s, snapshot);
            }));
            R(104621, "ETC_113e", card => Enchant(card));
            R(92333, "ETC_113t", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (s is not IPlayable snapshot || c[FestivalHandRules.FizzleSnapshotPlayed] > 0) return;
                c[FestivalHandRules.FizzleSnapshotPlayed] = 1;
                var entries = PayloadRules.Entries(snapshot, FizzleSnapshotKey).OrderBy(e => e[PayloadRules.Value]).ToArray();
                foreach (var entry in entries)
                    if (!c.HandZone.IsFull) Generic.Copy(c, snapshot, entry, Zone.HAND, preserveCapturedState: true);
            }));

            // ETC_325 Audio Medic (2, 2/3): Rush. Finale: Gain Lifesteal.
            R(90699, "ETC_325", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s) && s is Minion m) m[GameTag.LIFESTEAL] = 1;
                });
            });

            // ETC_326 Paparazzi (3, 3/4): Battlecry: Discover a Legendary minion.
            R(90700, "ETC_326", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/ETC_326/v1",
                    DiscoverOf(LegendaryMinionOffers),
                    new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
            });

            // ETC_336 Freebird (4, 2/2 Beast): Charge. Battlecry: Gain +1/+1 for each other Freebird you've played this game.
            R(90972, "ETC_336", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (s is not Minion me) return;
                    int count = PriorPlays(g, c, me).Count(f => f.DefinitionKnown
                        && f.Definition.ReadDefinition()?.Identity == me.Card.Identity);
                    for (int i = 0; i < count; i++) Buff(g, me, me, "ETC_336e");
                });
            });
            R(98085, "ETC_336e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_349 Unpopular Has-Been (6, 5/5 Undead): Deathrattle: Summon a random 5-Cost minion from the past.
            R(91872, "ETC_349", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                var filter = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, maxCost: 5, scope: PoolScope.Past);
                var list = OfflineCardPools.Candidates(g, c.HeroClass, filter, s.Card.AssetId, PoolDestination.Summon, controller: c)
                    .Where(x => x.Identity != s.Card.Identity).ToArray();
                if (list.Length > 0) Summon(g, c, list[g.Random.Next(list.Length)], s);
            }));

            // ETC_350 Party Animal (2, 2/3 Beast): Battlecry: Give +1/+1 to each minion of a different type in your hand.
            R(91874, "ETC_350", card => SetPower(card, (g, c, s, t, k) =>
            {
                var picked = OfDifferentTypes(g, c.HandZone.Where(p => p is Minion), p => p.Card);
                BuffAll(g, s, picked, "ETC_350e");
            }));
            R(95147, "ETC_350e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_409 The One-Amalgam Band (7, 6/6 All): Battlecry: Gain a random Bonus Effect for each minion of a different type you've played this game.
            R(90543, "ETC_409", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (s is not Minion me) return;
                    int count = DifferentTypesPlayed(g, c, me);
                    if (count > 0) BonusEffects.GiveRandom(me, me, count);
                });
            });
            R(91024, "ETC_409e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_418 Instrument Tech (2, 1/2): Battlecry: Draw a weapon.
            R(90808, "ETC_418", card => SetPower(card, (g, c, s, t, k) => DrawWhere(g, c, p => p is Weapon)));

            // ETC_419 Mish-Mash Mosher (8, 3/10 Undead): Rush. After this attacks, gain +1 Attack and attack a random enemy minion.
            R(90966, "ETC_419", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    Condition = new SelfCondition(p => p[FestivalHandRules.MosherDepth] == 0),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || !Alive(me) || me[FestivalHandRules.MosherDepth] > 0) return;
                        me[FestivalHandRules.MosherDepth] = 1;
                        try
                        {
                            const int maxExtraAttacks = 14;
                            for (int step = 0; step < maxExtraAttacks && Alive(me) && g.State != State.COMPLETE; step++)
                            {
                                Buff(g, me, me, "ETC_419e");
                                var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
                                if (enemies.Length == 0 || me.AttackDamage <= 0) break;
                                ForcedAttack(c, me, enemies[g.Random.Next(enemies.Length)]);
                                g.DeathProcessingAndAuraUpdate();
                            }
                        }
                        finally { me.NativeTags.Remove(FestivalHandRules.MosherDepth); }
                    })
                }
            });
            R(92245, "ETC_419e", card => Enchant(card, Effects.Attack_N(1)));

            // ETC_420 Outfit Tailor (3, 2/2): Battlecry: Give a friendly minion Attack and Health equal to this minion's.
            R(90968, "ETC_420", card =>
            {
                Target(card, friendly: true, optional: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is Minion m && s is Minion me)
                        Buff(g, me, m, "ETC_420e", me.AttackDamage, me.Health);
                });
            });
            R(92341, "ETC_420e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // ETC_422 Metrognome (3, 2/4 Mech): After you play a {0}-Cost card, draw a {1}-Cost card. (Then increase!)
            R(91215, "ETC_422", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventSource is not IPlayable played || s is not Minion me || !Alive(me)) return;
                        int want = me[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (PlayedCost(played) != want) return;
                        int drawCost = me[GameTag.TAG_SCRIPT_DATA_NUM_2];
                        DrawWhere(g, c, p => p.Cost == drawCost);
                        me[GameTag.TAG_SCRIPT_DATA_NUM_1] = want + 1;
                        me[GameTag.TAG_SCRIPT_DATA_NUM_2] = drawCost + 1;
                    })
                }
            });

            // ETC_425 Pozzik, Audio Engineer (4, 5/4): Battlecry: Add two 3/3 Bots to your opponent's hand. Deathrattle: Summon them for yourself.
            R(91252, "ETC_425", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 2; i++) AddToHand(c.Opponent, Cards.FromId("ETC_425t"), s);
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var bots = c.Opponent.HandZone.Concat(c.Opponent.DeckZone)
                        .Where(p => p.Card.Id == "ETC_425t" && p[GameTag.CREATOR] == s.Id).ToArray();
                    foreach (var bot in bots)
                    {
                        if (c.BoardZone.IsFull) break;
                        Generic.RemoveFromZone(c.Opponent, bot);
                        bot.Controller = c;
                        Generic.SummonBlock(g, (Minion)bot, -1, s);
                    }
                })
            });
            R(92238, "ETC_425t");

            // ETC_540 Pyrotechnician (4, 2/5): After you cast a spell, add a random Fire spell to your hand.
            R(92235, "ETC_540", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var fire = RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.SPELL && x[SpellSchoolTag] == SchoolFire);
                        if (fire != null) AddToHand(c, fire, s);
                    })
                }
            });

            // ETC_541 Tony, King of Piracy (7, 4/6 Pirate): Battlecry: Replace your deck with a copy of your opponent's. Finale: Draw a card.
            R(92237, "ETC_541", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    var theirs = c.Opponent.DeckZone.ToArray();
                    foreach (var old in c.DeckZone.ToArray())
                        c.SetasideZone.Add(c.DeckZone.Remove(old));
                    foreach (var orig in theirs)
                    {
                        if (c.DeckZone.IsFull) break;
                        var copy = Generic.Copy(c, s, orig, Zone.INVALID);
                        if (copy != null) c.DeckZone.Add(copy);
                    }
                    if (FinaleRules.IsActive(s)) Generic.Draw(c);
                });
            });

            // ETC_542 Festival Security (3, 2/5): Taunt. Finale: Force all enemy minions to attack this.
            R(92240, "ETC_542", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!FinaleRules.IsActive(s) || s is not Minion me) return;
                    foreach (var enemy in c.Opponent.BoardZone.Interactable.ToArray())
                    {
                        if (!Alive(me)) break;
                        if (!Alive(enemy) || enemy.AttackDamage <= 0 || enemy.CantAttack) continue;
                        ForcedAttack(c.Opponent, enemy, me);
                    }
                });
            });

            // ETC_543 Candleraiser (4, 3/3): Divine Shield. Finale: Give adjacent minions Divine Shield.
            R(92242, "ETC_543", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!FinaleRules.IsActive(s) || s is not Minion me) return;
                    foreach (var adj in me.GetAdjacentMinions())
                        adj.HasDivineShield = true;
                });
            });

            // ETC_742 Rolling Stone (2, 2/2 Elemental): Rush. Battlecry: If the last card you played costs (1), gain +1/+1.
            R(88982, "ETC_742", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(PlayedCostIs1Ready);
                SetPower(card, (g, c, s, t, k) =>
                {
                    var prev = PriorPlays(g, c, s).LastOrDefault();
                    if (prev != null && prev.PaidCost == 1)
                        Buff(g, s, (IPlayable)s, "ETC_742e");
                });
            });
            R(88983, "ETC_742e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // JAM_033 Remixed Musician (3, 3/3): Rush. Gains an extra effect in your hand that changes each turn.
            R(95464, "JAM_033");
            R(95465, "JAM_033t");
            R(95466, "JAM_033t2");
            R(95467, "JAM_033t3");
            R(95468, "JAM_033t4");
            FestivalHandRules.RegisterRemixed("JAM_033", "JAM_033t", "JAM_033t2", "JAM_033t3", "JAM_033t4");

            // JAM_034 Speaker Stomper (4, 4/4): Tradeable. Battlecry: Enemy spells cost (2) more next turn.
            R(95405, "JAM_034", card => SetPower(card, (g, c, s, t, k) =>
            {
                var tax = Cards.FromId("JAM_034e");
                var effect = Enchantment.GetInstance(c, (IPlayable)s, c.Opponent, tax);
                tax.Power.Trigger.Activate(effect);
            }));
            R(95406, "JAM_034e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.OP_HAND, "JAM_034e2") { Condition = SelfCondition.IsSpell },
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.TURN_START)
                    {
                        EitherTurn = true,
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(owner => owner.OngoingEffect == null),
                        SingleTask = new CustomTask((g, c, s, t, k) => s.Card.Power.Aura.Activate((IPlayable)s))
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(owner => owner.OngoingEffect != null),
                        SingleTask = RemoveEnchantmentTask.Task
                    })
            });
            R(95407, "JAM_034e2", card => Enchant(card, Effects.AddCost(2)));

            // JAM_035 Grimtotem Buzzkill (4, 5/4): Battlecry: Discard a weapon to draw 3 cards.
            R(95630, "JAM_035", card => SetPower(card, (g, c, s, t, k) =>
            {
                var weapons = c.HandZone.Where(p => p is Weapon).ToArray();
                if (weapons.Length == 0) return;
                Generic.DiscardBlock(c, weapons[g.Random.Next(weapons.Length)]);
                for (int i = 0; i < 3; i++) Generic.Draw(c);
            }));

            // JAM_036 Magatha, Bane of Music (5, 5/5): Battlecry: Draw 5 cards. Give any spells drawn to your opponent.
            R(94822, "JAM_036", card => SetPower(card, (g, c, s, t, k) =>
            {
                var spells = new List<IPlayable>();
                for (int i = 0; i < 5; i++)
                    if (Generic.Draw(c) is Spell drawn && drawn.Zone == c.HandZone)
                        spells.Add(drawn);
                foreach (var spell in spells)
                {
                    if (spell.Zone != c.HandZone) continue;
                    c.HandZone.Remove(spell);
                    spell.Controller = c.Opponent;
                    if (!c.Opponent.HandZone.IsFull) Generic.AddHandPhase(c.Opponent, spell);
                    else c.Opponent.GraveyardZone.Add(spell);
                }
            }));

            // JAM_037 Elite Tauren Champion (5, 5/5): Finale: Start a ROCK DUEL! Players must spend all their Mana each turn or take 8 (or more) damage!
            R(96621, "JAM_037", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s)) GiveRockPick(c.Opponent, null, s);
                });
            });
            ISimpleTask passPick = new CustomTask((g, c, s, t, k) =>
            {
                if (s is not Spell pick || pick.Zone != c.HandZone || g.CurrentPlayer != c || c.RemainingMana != 0) return;
                GiveRockPick(c.Opponent, pick, pick);
            });
            R(98419, "JAM_037t", card =>
            {
                card.Tags[FestivalHandRules.RockDuelUnplayable] = 1;
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.LAST_MANA_SPENT) { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.FRIENDLY, SingleTask = passPick },
                        new Trigger(TriggerType.TURN_END)
                        {
                            TriggerActivation = TriggerActivation.HAND,
                            SingleTask = new CustomTask((g, c, s, t, k) =>
                            {
                                if (s is not Spell pick || pick.Zone != c.HandZone) return;
                                int dmg = pick[GameTag.TAG_SCRIPT_DATA_NUM_1];
                                if (dmg <= 0) dmg = 8;
                                c.SetasideZone.Add(c.HandZone.Remove(pick));
                                c.Hero.TakeDamage(pick, dmg);
                            })
                        })
                };
            });
        }

        private static void GiveRockPick(Controller recipient, Spell oldPick, IEntity source)
        {
            int dmg = oldPick == null
                ? Math.Max(8, Cards.FromId("JAM_037t")[GameTag.TAG_SCRIPT_DATA_NUM_1])
                : Math.Max(8, oldPick[GameTag.TAG_SCRIPT_DATA_NUM_1]) + 2;
            if (oldPick != null && oldPick.Zone == oldPick.Controller.HandZone)
            {
                oldPick.ActivatedTrigger?.Remove();
                oldPick.Controller.SetasideZone.Add(oldPick.Controller.HandZone.Remove(oldPick));
            }
            if (recipient.HandZone.IsFull) return;
            var next = Entity.FromCard(recipient, Cards.FromId("JAM_037t"), new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = dmg,
                [FestivalHandRules.RockDuelUnplayable] = 1
            });
            next[GameTag.TAG_SCRIPT_DATA_NUM_1] = dmg;
            next[FestivalHandRules.RockDuelUnplayable] = 1;
            if (Generic.AddHandPhase(recipient, next) && next.ActivatedTrigger == null)
                next.Card.Power?.Trigger?.Activate(next, TriggerActivation.HAND);
        }

        private static Card[] SpellOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL);

        private static Card[] SpellOffersIfFinale(Game g, Controller c, IEntity s, TaskStack k) =>
            FinaleRules.IsActive(s) ? DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL) : Array.Empty<Card>();

        private static Card[] HipsterOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var inDeck = new HashSet<int>(c.Opponent.DeckZone.Select(p => p.Card.Identity));
            return DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL && CardClassRules.IsClassCard(x, c.Opponent.HeroClass) && !inDeck.Contains(x.Identity), classOrNeutral: false);
        }

        private static Card[] LegendaryMinionOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY);
    }
}
