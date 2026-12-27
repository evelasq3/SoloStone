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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Paradise.ParadiseModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Paradise
{
    internal static class ParadiseMagePaladinCards
    {
        internal static void Apply(RegisterCard register)
        {
            // ======================== MAGE ========================

            // [VAC_428] Go with the Flow (1) — Choose a minion. If it's an enemy, Freeze it. If it's friendly, give it Spell Damage +1.
            register(107776, "VAC_428", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    if (m.Controller != c) ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, m, k);
                    else Buff(g, s, m, "VAC_428e");
                });
            });
            register(116919, "VAC_428e", card => Enchant(card, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)));

            // [VAC_431] Under the Sea (6) — Draw a different spell. Summon a random minion of that spell's Cost.
            register(107850, "VAC_431", card => SetPower(card, (g, c, s, t, k) =>
            {
                var drawn = DrawOne(g, c, p => p is Spell && !p.Card.IsSameCardAs(s.Card));
                if (drawn != null && !c.BoardZone.IsFull)
                    Summon(g, c, RandomMinionOfCost(g, c, s, drawn.Cost), s);
            }));

            // [VAC_435] Marooned Archmage (3) — Your first spell each turn costs (2) less.
            register(107878, "VAC_435", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = new SelfCondition(p => p is Spell && !p.Game.HistoryFacts.Query.PlayerCastsThisTurn(p.Controller.Id).Any())
                    }
                };
            });
            register(107886, "VAC_435e", card => card.Power = new Power());

            // [VAC_443] Surfalopod (5) — Battlecry: The next spell you draw is Cast When Drawn.
            register(108348, "VAC_443", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("VAC_443e", EntityType.CONTROLLER)
            });
            register(109394, "VAC_443e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment e) return;
                        var drawn = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Spell;
                        if (drawn == null || drawn.Zone != c.HandZone) return;
                        e.Remove();
                        AutoPlayRules.Play(drawn, e);
                        g.CheckDeadHeroes();
                        if (g.State != State.COMPLETE) Generic.Draw(c);
                    })
                }
            });
            register(108349, "VAC_443e2", card => card.Power = new Power());

            // [VAC_509] Tsunami (8) — Summon three 3/6 Water Elementals that Freeze. They attack random enemies.
            register(105797, "VAC_509", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, (g, c, s, t, k) =>
                {
                    var elementals = new List<Minion>();
                    for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                    {
                        var m = Summon(g, c, Cards.FromId("VAC_509t"), s);
                        if (m != null) elementals.Add(m);
                    }
                    foreach (var el in elementals)
                    {
                        if (el.IsDead || el.ToBeDestroyed || el.Zone != c.BoardZone) continue;
                        var enemies = LivingEnemies(c);
                        if (enemies.Count == 0) break;
                        ForceAttack(el, Pick(g, enemies));
                        g.DeathProcessingAndAuraUpdate();
                    }
                });
            });
            register(111536, "VAC_509t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = ComplexTask.Freeze(EntityType.TARGET)
                }
            });

            // [VAC_520] Seabreeze Chalice (1) — Drink chain: Deal $2 damage randomly split among all enemy minions. (3 Drinks)
            RegisterDrinkChain(register,
                106369, "VAC_520", 106370, "VAC_520t", 106371, "VAC_520t2",
                card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_MINIMUM_ENEMY_MINIONS] = 1 }),
                new CustomTask((g, c, s, t, k) =>
                {
                    int hits = SpellDamageRules.Amount((IPlayable)s, 2);
                    for (int i = 0; i < hits; i++)
                    {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                        if (enemies.Count == 0) break;
                        new DamageTask(1, EntityType.TARGET, false).Process(g, c, s, Pick(g, enemies), k);
                        g.DeathProcessingAndAuraUpdate();
                    }
                }));

            // [VAC_522] Tide Pools (3, Location) — Discover a spell that costs (3) or less. After you cast a spell, reopen this.
            register(106373, "VAC_522", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = StateTaskList.Suspendable("wild/VAC_522/v1",
                        new DiscoverThenContinueTask((g, c, s, k) =>
                            DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.SPELL && x.Cost <= 3),
                            DiscoverRealRules.PrepareDiscover),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen != null) AddToHand(c, s, chosen.Card);
                        }))
                },
                Trigger = ReopenLocationTrigger(TriggerType.AFTER_CAST)
            });

            // [VAC_524] King Tide (4) — Battlecry: Both players' spells cost (5) until the end of your next turn.
            register(106375, "VAC_524", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new AddEnchantmentTask("VAC_524e", EntityType.CONTROLLER),
                    new AddEnchantmentTask("VAC_524e2", EntityType.OP_CONTROLLER))
            });
            Trigger KingTideExpiry() => new Trigger(TriggerType.TURN_END)
            {
                EitherTurn = true,
                SingleTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (s is not Enchantment e || g.CurrentPlayer != e.Controller) return;
                    e[GameTag.TAG_SCRIPT_DATA_NUM_1] = e[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                    if (e[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 2) e.Remove();
                })
            };
            register(106376, "VAC_524e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(5)) { Condition = SelfCondition.IsSpell },
                Trigger = KingTideExpiry()
            });
            register(109149, "VAC_524e2", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.OP_HAND, Effects.SetCost(5)) { Condition = SelfCondition.IsSpell },
                Trigger = KingTideExpiry()
            });

            // [VAC_953] Rising Waves (3) — Deal $2 damage to all minions. If none die, deal $2 more.
            register(108337, "VAC_953", card => SetPower(card, (g, c, s, t, k) =>
            {
                var first = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                new DamageTask(2, EntityType.ALLMINIONS, true).Process(g, c, s, t, k);
                if (first.Any(m => m.IsDead || m.ToBeDestroyed || m.Health <= 0)) return;
                new DamageTask(2, EntityType.ALLMINIONS, true).Process(g, c, s, t, k);
            }));

            // [WORK_012] Huddle Up (7) — Fill your board with random Naga.
            register(110794, "WORK_012", card => SetPower(card, (g, c, s, t, k) =>
            {
                while (!c.BoardZone.IsFull)
                {
                    var naga = RandomCard(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.IsRace(Race.NAGA));
                    if (naga == null || Summon(g, c, naga, s) == null) break;
                }
            }));

            // [WORK_026] Burndown (3) — Draw 3 cards and light them on fire. In 3 turns, any still in hand are destroyed!
            register(110795, "WORK_026", card => SetPower(card, (g, c, s, t, k) =>
            {
                Buff(g, s, c, "WORK_026e", 3);
                var timer = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "WORK_026e");
                if (timer == null) return;
                for (int i = 0; i < 3; i++)
                {
                    var drawn = Generic.Draw(c);
                    if (drawn != null && drawn.Zone == c.HandZone)
                        Buff(g, timer, drawn, "WORK_026e3", timer.Id);
                }
            }));
            register(113338, "WORK_026e", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment timer) return;
                        int left = timer[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1;
                        timer[GameTag.TAG_SCRIPT_DATA_NUM_1] = left;
                        if (left > 0) return;
                        foreach (var held in c.HandZone.ToArray())
                        {
                            var flame = held.AppliedEnchantments?.FirstOrDefault(e =>
                                e.Card.Id == "WORK_026e3" && e[GameTag.TAG_SCRIPT_DATA_NUM_1] == timer.Id);
                            if (flame == null) continue;
                            flame.Remove();
                            Generic.DiscardBlock(c, held);
                        }
                        timer.Remove();
                    })
                }
            });
            register(113340, "WORK_026e2", card => card.Power = new Power());
            register(123428, "WORK_026e3", card => card.Power = new Power { RetainEnchantmentActor = true });

            // ======================== PALADIN ========================

            // [VAC_558] Sea Shanty (10) — Summon three 5/5 Pirates. Costs (1) less for each spell you've cast on characters this game.
            register(109262, "VAC_558", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.PlayHistory.Count(h =>
                    h.SourceCard?.Type == CardType.SPELL
                    && (h.TargetCard?.Type == CardType.MINION || h.TargetCard?.Type == CardType.HERO))),
                PowerTask = new SummonTask("VAC_558t", 3)
            });
            register(109261, "VAC_558t");

            // [VAC_915] Power Spike (6) — Deal $4 damage. Give a random friendly minion +4/+4.
            register(106432, "VAC_915", card =>
            {
                TargetAny(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(4, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var ally = Pick(g, c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
                            if (ally != null) Buff(g, s, ally, "VAC_915e");
                        }))
                };
            });
            register(107921, "VAC_915e", card => Enchant(card, Effects.AttackHealth_N(4)));

            // [VAC_916] Divine Brew (1) — Drink chain: Give a character Divine Shield. (3 Drinks)
            RegisterDrinkChain(register,
                106433, "VAC_916", 107066, "VAC_916t2", 107069, "VAC_916t3",
                TargetAny,
                new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET));
            register(106434, "VAC_916e", card => OneTurnEnchant(card, Effects.Attack_N(1)));

            // [VAC_917] Grillmaster (4) — Battlecry: Draw your lowest Cost card. Deathrattle: Draw your highest Cost card.
            register(106435, "VAC_917", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) => DrawByExtremeCost(g, c, lowest: true)),
                DeathrattleTask = new CustomTask((g, c, s, t, k) => DrawByExtremeCost(g, c, lowest: false))
            });
            register(106548, "VAC_917t", card =>
            {
                TargetMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("VAC_917e", EntityType.TARGET) };
            });
            register(110736, "VAC_917e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // [VAC_919] Lifeguard (4) — Taunt. Battlecry: The next spell you cast has Lifesteal.
            register(106439, "VAC_919", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("VAC_919e", EntityType.CONTROLLER)
            });
            register(106549, "VAC_919e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment e) return;
                        var spell = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Spell;
                        if (spell == null) return;
                        Buff(g, e.Creator ?? spell, spell, "VAC_919e2");
                        e.Remove();
                    })
                }
            });
            register(117641, "VAC_919e2", card => Enchant(card, Effects.Lifesteal));

            // [VAC_920] Service Ace (2) — After this minion gains Attack, reduce the Cost of the highest Cost card in your hand by (1).
            register(106442, "VAC_920", card =>
            {
                StatGainRules.DeclareListener(card, (minion, ev) =>
                {
                    if (ev.Attack <= 0 || minion.IsSilenced || minion.Zone != minion.Controller.BoardZone) return;
                    var c = minion.Controller;
                    var hand = c.HandZone.ToList();
                    if (hand.Count == 0) return;
                    int top = hand.Max(p => p.Cost);
                    var pick = Pick(minion.Game, hand.Where(p => p.Cost == top));
                    if (pick != null) Buff(minion.Game, minion, pick, "VAC_920e");
                });
                card.Power = new Power();
            });
            register(110733, "VAC_920e", card => Enchant(card, Effects.ReduceCost(1)));

            // [VAC_921] Volley Maul (3, Weapon) — After your hero attacks, get a 1-Cost Sunscreen that gives +1/+2.
            register(106444, "VAC_921", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new AddCardTo("VAC_917t", EntityType.HAND)
                }
            });

            // [VAC_922] Lifesaving Aura (1, Aura) — At the end of your turn, get a 1-Cost Sunscreen that gives +1/+2. Lasts 3 turns.
            register(106446, "VAC_922", card =>
                AuraSpellRules.Declare(card, ticks: 3, clock: AuraSpellClock.OwnerEnd,
                    effect: new AddCardTo("VAC_917t", EntityType.HAND)));

            // [VAC_923] Sanc'Azel (5) — Rush. After this attacks, turn into a location (VAC_923t).
            register(106449, "VAC_923", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || me.Zone != c.BoardZone || me.IsDead || me.ToBeDestroyed) return;
                        int pos = me.ZonePosition;
                        int priorCooldown = me[GameTag.TAG_SCRIPT_DATA_NUM_2];
                        var loc = (BoardObject)Entity.FromCard(c, Cards.FromId("VAC_923t"), new EntityData
                        {
                            [GameTag.CREATOR] = me.Id,
                            [GameTag.DISPLAYED_CREATOR] = me.Id
                        });
                        loc[GameTag.HEALTH] = Math.Max(1, me.BaseHealth);
                        loc[GameTag.DAMAGE] = me.Damage;
                        loc[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Max(0, me.AttackDamage);
                        c.BoardZone.Remove(me);
                        PayloadRules.Retain(loc, SancAzelPayloadKey, me, PayloadPolicy.Copy);
                        c.SetasideZone.Add(me);
                        Generic.PlayLocation(c, g, loc, Math.Min(pos, c.BoardZone.SlotCount), automatic: true, preserveDurability: true);
                        if (priorCooldown > 0 && loc.Zone == c.BoardZone)
                        {
                            loc.IsExhausted = true;
                            loc[GameTag.EXHAUSTED] = 1;
                            loc[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                        }
                    })
                }
            });
            register(106453, "VAC_923e", card => card.Power = new Power());
            register(106457, "VAC_923e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true }
            });
            register(106450, "VAC_923t", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion ally)
                        {
                            ally[GameTag.RUSH] = 1;
                            if (ally.IsExhausted && ally.NumAttacksThisTurn == 0)
                            {
                                ally.IsExhausted = false;
                                ally.AttackableByRush = true;
                                g.RushMinions.Add(ally.Id);
                            }
                            int bonusAtk = Math.Max(0, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                            if (bonusAtk > 0) Buff(g, s, ally, "VAC_923e2", bonusAtk);
                        }
                        if (s is not BoardObject loc || loc.Zone != c.BoardZone) return;
                        int nextDamage = loc[GameTag.DAMAGE] + 1;
                        if (nextDamage >= loc[GameTag.HEALTH]) return; // Final charge destroys location naturally
                        var stored = PayloadRules.Entries(loc, SancAzelPayloadKey).OfType<Minion>().FirstOrDefault();
                        if (stored == null || stored.Zone != c.SetasideZone) return;
                        int pos = loc.ZonePosition;
                        var back = (Minion)Generic.Copy(c, loc, stored, Zone.INVALID, preserveCapturedState: true);
                        if (back == null) return;
                        back[PayloadRules.Stored] = 0;
                        back.Damage = nextDamage;
                        back.NumAttacksThisTurn = 0;
                        back[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1; // Next location keeps cooldown from this activation
                        c.BoardZone.Remove(loc);
                        c.SetasideZone.Add(loc);
                        Generic.SummonBlock(g, back, Math.Min(pos, c.BoardZone.SlotCount), loc);
                    })
                }
            });

            // [WORK_001] Trust Fall (4) — Discover two minions that cost (5) or less. They gain each other's Attack and Health.
            register(110844, "WORK_001", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/WORK_001/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.MINION && x.Cost <= 5),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var one = k.Playables?.LastOrDefault()?.Card;
                        if (one == null) return;
                        var added = AddToHand(c, s, one);
                        if (added != null) k.Number1 = added.Id;
                    }),
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.MINION && x.Cost <= 5),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var twoCard = k.Playables?.LastOrDefault()?.Card;
                        if (twoCard == null) return;
                        var two = AddToHand(c, s, twoCard);
                        if (k.Number1 <= 0 || two == null || !g.IdEntityDic.TryGetValue(k.Number1, out var one)) return;
                        if (one.Zone != c.HandZone || two.Zone != c.HandZone) return;
                        int a1 = one.Card.ATK, h1 = one.Card.Health;
                        int a2 = two.Card.ATK, h2 = two.Card.Health;
                        Buff(g, s, one, "WORK_001e", a2, h2);
                        Buff(g, s, two, "WORK_001e2", a1, h1);
                    }))
            });
            register(110845, "WORK_001e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });
            register(110851, "WORK_001e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [WORK_002] Busy-Bot (2) — Battlecry: Give your 1-Attack minions +1/+1.
            register(110751, "WORK_002", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.BoardZone.Interactable.Where(m => !m.IsDead && m.AttackDamage == 1).ToArray())
                    Buff(g, s, m, "WORK_002e");
            }));
            register(110752, "WORK_002e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [WORK_003] Vacation Planning (4) — Restore #4 Health. Summon 3 Silver Hand Recruits. Draw 2 cards.
            register(110753, "WORK_003", card =>
            {
                TargetAny(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new HealTask(4, EntityType.TARGET),
                        new SummonTask("CS2_101t", 3),
                        new DrawTask(2))
                };
            });
        }

        private static void DrawByExtremeCost(Game g, Controller c, bool lowest)
        {
            var deck = c.DeckZone.ToList();
            if (deck.Count == 0) return;
            int targetCost = lowest ? deck.Min(p => p.Cost) : deck.Max(p => p.Cost);
            var chosen = Pick(g, deck.Where(p => p.Cost == targetCost));
            if (chosen != null) Generic.Draw(c, chosen);
        }
    }
}
