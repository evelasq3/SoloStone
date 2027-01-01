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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Alterac.AlteracCards;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Alterac
{
    /// <summary>
    /// Priest, Rogue, Shaman, Warlock, and Warrior cards for Alterac Valley + Onyxia's Lair.
    /// </summary>
    internal static class AlteracClassCardsB
    {
        private static readonly string[] InvocationPowers =
            { "AV_258pt", "AV_258p2", "AV_258pt3", "AV_258pt4" };

        private static readonly string[] InvocationSpells =
            { "AV_258t", "AV_258t2", "AV_258t3", "AV_258t4" };

        private const int BrukanFirstPickKey = 32951;

        private static Card PickRandomInvocationPower(Game g, string excludeId = null)
        {
            var others = InvocationPowers.Where(id => id != excludeId).ToArray();
            return TryCard(Pick(g, others));
        }

        private static Trigger SwapInvocationEachTurn() => new Trigger(TriggerType.TURN_END)
        {
            SingleTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is HeroPower hp) || c.Hero?.HeroPower != hp) return;
                var next = PickRandomInvocationPower(g, hp.Card.Id);
                if (next != null) new ReplaceHeroPower(next).Process(g, c, s, null);
            })
        };

        private static Trigger FlipHeroPowerTo(string nextId) => new Trigger(TriggerType.TURN_END)
        {
            SingleTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is HeroPower hp) || c.Hero?.HeroPower != hp) return;
                if (TryCard(nextId) is Card next)
                    new ReplaceHeroPower(next).Process(g, c, s, null);
            })
        };

        private static Card[] BrukanFirstOptions(Game g, Controller c, IEntity s, TaskStack stack)
            => InvocationSpells.Select(TryCard).Where(x => x != null).ToArray();

        private static Card[] BrukanSecondOptions(Game g, Controller c, IEntity s, TaskStack stack)
        {
            int firstDbf = s != null ? (PayloadRules.Entries(s, BrukanFirstPickKey).FirstOrDefault()?.Card?.AssetId ?? 0) : 0;
            return InvocationSpells.Select(TryCard)
                .Where(x => x != null && x.AssetId != firstDbf).ToArray();
        }

        private static void CastBrukanChoice(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack, bool saveFirst)
        {
            var picked = stack?.Playables?.FirstOrDefault();
            if (picked == null) return;
            var card = picked.Card;
            if (saveFirst && s != null)
                PayloadRules.StoreCard(s, BrukanFirstPickKey, card, (PayloadPolicy)0);
            Generic.RemoveFromZone(c, picked);
            CastSpellEffect(g, c, s, card, randTarget: true);
            stack.Playables.Clear();
        }

        private static bool PoweredHolyAndShadow(IPlayable p) => p.Controller.HandZone.Any(IsHolySpell) && p.Controller.HandZone.Any(IsShadowSpell);
        private static bool PoweredOtherClassInHand(IPlayable p) => p.Controller.HandZone.Any(x => x.Id != p.Id && IsFromAnotherClass(x.Card, p.Controller));
        private static bool PoweredGalvangar(IPlayable p) => p.Game.HistoryFacts.Query.ArmorGainedAmount(p.Controller.Id, new HistoryWindow(0, long.MaxValue)) >= 15;

        private static void HkDeliverance(Game g, Controller c, IPlayable s, ICharacter t)
        {
            if (!(t is Minion killed) || c.BoardZone.IsFull) return;
            var copy = SummonCard(g, c, killed.Card, s);
            if (copy != null) GiveEnchant(g, s, copy, "AV_315e2");
        }
        private static void HkLobotomizer(Game g, Controller c, IPlayable s, ICharacter t)
        {
            if (c.Opponent.DeckZone.Count > 0)
                AddToHand(c, c.Opponent.DeckZone.TopCard.Card, s);
        }
        private static void HkToothOfNefarian(Game g, Controller c, IPlayable s, ICharacter t)
            => s[HonorableKillRules.HonorablyKilledTag] = 1;

        private static bool ToothHkReady(IPlayable s) => s[HonorableKillRules.HonorablyKilledTag] != 0;

        private static readonly SelfCondition ToothHkCondition = new SelfCondition(ToothHkReady);

        private static Card[] ToothOffers(Game g, Controller c, IEntity s, TaskStack stack)
            => DiscoverOffers(g, c, s, PoolDestination.Hand, x => x.Type == CardType.SPELL && IsFromAnotherClass(x, c));

        private static void AddPickedToHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack?.Playables?.FirstOrDefault();
            if (picked != null && Generic.RemoveFromZone(c, picked))
                Generic.AddHandPhase(c, picked);
            stack?.Playables?.Clear();
        }

        private static void HkFrostbite(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, c.Opponent, "AV_259e");
        private static void HkHollowAbomination(Game g, Controller c, IPlayable s, ICharacter t)
        {
            if (t is Minion killed && killed.AttackDamage > 0 && s is Minion me)
                GiveEnchant(g, me, me, "AV_313e", killed.AttackDamage);
        }
        private static void HkAxeBerserker(Game g, Controller c, IPlayable s, ICharacter t) => DrawWhere(g, c, p => p is Weapon);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ================================================================ PRIEST
            // AV_207 Xyrella, the Devout — Hero. Battlecry: Trigger the Deathrattle of every friendly minion that died this game.
            Register(register, 67048, "AV_207", card =>
            {
                PayloadRules.RegisterDeathTrackingConsumer("AV_207");
                card.ConsumesHistory = true;
                card.Tags[GameTag.HERO_POWER] = 67049;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        PayloadRules.ReplayDeathsThisGame(c, s))
                };
            });
            Register(register, 67049, "AV_207p", card =>
            {
                TargetAny(card, new HealTask(5, EntityType.TARGET));
                card.Power.Trigger = FlipHeroPowerTo("AV_207p2");
            });
            Register(register, 67050, "AV_207p2", card =>
            {
                TargetAny(card, new DamageTask(5, EntityType.TARGET));
                card.Power.Trigger = FlipHeroPowerTo("AV_207p");
            });

            // AV_315 Deliverance — Deal $3 damage to a minion. Honorable Kill: Summon a new 3/3 copy of it.
            Register(register, 67759, "AV_315", card =>
            {
                TargetMinion(card, new DamageTask(3, EntityType.TARGET, true));
                SetHonorableKill(card, HkDeliverance);
            });
            Enchant(register, 67869, "AV_315e2", Effects.SetAttackHealth(3));

            // AV_324 Shadow Word: Devour — Choose a minion. It steals 1 Health from ALL other minions.
            Register(register, 70020, "AV_324", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion devourer)) return;
                int stolen = 0;
                foreach (var m in AllMinions(c).Where(x => x.Id != devourer.Id && !x.IsDead))
                {
                    GiveEnchant(g, s, m, m.Controller == devourer.Controller ? "AV_324eb" : "AV_324e3");
                    stolen++;
                }
                for (int i = 0; i < stolen; i++)
                    GiveEnchant(g, s, devourer, devourer.Controller == c ? "AV_324e2" : "AV_324e2b");
            })));
            Enchant(register, 76050, "AV_324e2", Effects.Health_N(1));
            Enchant(register, 76056, "AV_324e2b", Effects.Health_N(1));
            Enchant(register, 76057, "AV_324e3", Effects.Health_N(-1));
            Enchant(register, 76052, "AV_324eb", Effects.Health_N(-1));

            // AV_325 Undying Disciple — Taunt. Deathrattle: Deal damage equal to this minion's Attack to all enemy minions.
            Register(register, 70021, "AV_325", card =>
            {
                PayloadRules.DeclareCaptureOnCopy(card);
                PayloadRules.DeclareModifiedAtkLedger(card);
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int atk = s is Minion me ? me.AttackDamage : 0;
                        if (atk <= 0) return;
                        foreach (var m in EnemyMinions(c)) DamageCharacter((IPlayable)s, m, atk);
                    })
                };
            });

            // AV_326 Luminous Geode — After a friendly minion is healed, give it +2 Attack.
            Register(register, 70022, "AV_326", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.HEAL)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion healed && healed.Zone == c.BoardZone && !healed.IsDead)
                                GiveEnchant(g, s, healed, "AV_326e");
                        })
                    }
                });
            Enchant(register, 71092, "AV_326e", Effects.Attack_N(2));

            // AV_328 Spirit Guide — Taunt. Deathrattle: Draw a Holy spell and a Shadow spell.
            Register(register, 70024, "AV_328", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        DrawWhere(g, c, IsHolySpell);
                        DrawWhere(g, c, IsShadowSpell);
                    })
                });

            // AV_329 Bless — Give a minion +2 Health, then set its Attack to be equal to its Health.
            Register(register, 70025, "AV_329", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                GiveEnchant(g, s, m, "AV_329e2");
                GiveEnchant(g, s, m, "AV_329e", m.Health);
            })));
            Register(register, 70029, "AV_329e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } });
            Enchant(register, 79572, "AV_329e2", Effects.Health_N(2));

            // AV_330 Gift of the Naaru — Restore #3 Health to all characters. If any are still damaged, draw a card.
            Register(register, 70026, "AV_330", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var all = AllCharacters(c);
                foreach (var ch in all) ch.TakeHeal((IPlayable)s, 3);
                if (all.Any(ch => !ch.IsDead && ch.Damage > 0)) Generic.Draw(c);
            })));

            // AV_331 Najak Hexxen — Battlecry: Take control of an enemy minion. Deathrattle: Give the minion back.
            Register(register, 70027, "AV_331", card =>
            {
                TargetedSpell(card, new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion stolen) || c.BoardZone.IsFull) return;
                    new ControlTask(EntityType.TARGET).Process(g, c, s, stolen);
                    if (stolen.Controller == c) GiveEnchant(g, s, stolen, "AV_331e2");
                }), PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
                card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in FriendlyMinions(c)
                        .Where(x => x.AppliedEnchantments?.Any(e => e.Card.Id == "AV_331e2" && e.Creator?.Id == s.Id) == true))
                    {
                        if (c.Opponent.BoardZone.IsFull) continue;
                        new ControlTask(EntityType.TARGET, opposite: true).Process(g, c, s, m);
                    }
                });
            });
            Register(register, 73814, "AV_331e");
            Register(register, 82325, "AV_331e2", card => card.Power = new Power { RetainEnchantmentActor = true });

            // AV_664 Stormpike Aid Station — Objective: At the end of your turn, give your minions +2 Health. Lasts 3 turns.
            Register(register, 72563, "AV_664", card =>
                DeclareTurnEndObjective(card, new CustomTask((g, c, s, t, stack) => GiveAll(g, s, FriendlyMinions(c), "AV_664e2"))));
            Enchant(register, 73454, "AV_664e2", Effects.Health_N(2));

            // ONY_017 Horn of Wrathion — Draw a minion. If it's a Dragon, summon two 2/1 Whelps with Rush.
            Register(register, 71240, "ONY_017", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var minions = c.DeckZone.OfType<Minion>().ToArray();
                if (minions.Length == 0) return;
                var chosen = Pick(g, minions);
                bool dragon = chosen.Card.IsRace(Race.DRAGON);
                Generic.Draw(c, chosen);
                if (dragon)
                {
                    SummonCard(g, c, "ONY_001t", s);
                    SummonCard(g, c, "ONY_001t", s);
                }
            })));

            // ONY_026 Lightmaw Netherdrake — Battlecry: If you're holding a Holy and a Shadow spell, deal 3 damage to all other minions.
            Register(register, 71252, "ONY_026", card =>
            {
                card.PoweredUpWhen(PoweredHolyAndShadow);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.HandZone.Any(IsHolySpell) || !c.HandZone.Any(IsShadowSpell)) return;
                        foreach (var m in AllMinions(c).Where(x => x.Id != s.Id))
                            DamageCharacter((IPlayable)s, m, 3);
                    })
                };
            });

            // ONY_028 Mi'da, Pure Light — Divine Shield, Lifesteal. Deathrattle: Shuffle a Fragment into your deck that resummons Mi'da when drawn.
            Register(register, 71254, "ONY_028", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                        Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId("ONY_028t"))))
                });
            Register(register, 71255, "ONY_028t", card =>
            {
                card.Tags[GameTag.CASTSWHENDRAWN] = 1;
                Spell(card, new SummonTask("ONY_028", SummonSide.SPELL));
            });

            // ================================================================ ROGUE
            // AV_201 Coldtooth Yeti — Combo: Gain +3 Attack.
            Register(register, 66874, "AV_201", card =>
                card.Power = new Power { ComboTask = new AddEnchantmentTask("AV_201e", EntityType.SOURCE) });
            Enchant(register, 67215, "AV_201e", Effects.Attack_N(3));

            // AV_298 Wildpaw Gnoll — Rush. Costs (1) less for each non-Rogue Class card added to your hand this game.
            Register(register, 70395, "AV_298", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.HandEntries()
                        .Count(f => f.ControllerId == p.Controller.Id
                            && p.Game.IdEntityDic.TryGetValue(f.EntityId, out var ent)
                            && IsFromAnotherClass(ent.Card, p.Controller)))
                };
            });

            // AV_400 Snowfall Graveyard — Objective: Your Deathrattles trigger twice. Lasts 3 turns.
            Register(register, 70396, "AV_400", card =>
                DeclarePassiveObjective(card, aura: new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.SET, 1))));
            Register(register, 70398, "AV_400e");

            // AV_402 The Lobotomizer — Weapon 2/2. Honorable Kill: Get a copy of the top card of your opponent's deck.
            Register(register, 70488, "AV_402", card =>
                SetHonorableKill(card, HkLobotomizer));

            // AV_403 Cera'thine Fleetrunner — Battlecry: Replace your minions in hand and deck with ones from other classes. They cost (2) less.
            Register(register, 70523, "AV_403", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = DiscoverPool(g, c, s, PoolDestination.Transform, x => x.Type == CardType.MINION && IsFromAnotherClass(x, c));
                        if (pool.Length == 0) return;
                        foreach (var m in c.HandZone.OfType<Minion>().ToArray())
                        {
                            var now = Generic.ChangeEntityBlock(c, m, Pick(g, pool), true);
                            if (now != null) GiveEnchant(g, s, now, "AV_403e2");
                        }
                        foreach (var m in c.DeckZone.OfType<Minion>().ToArray())
                        {
                            var now = Generic.ChangeEntityBlock(c, m, Pick(g, pool), true);
                            if (now != null) GiveEnchant(g, s, now, "AV_403e2");
                        }
                    })
                });
            Enchant(register, 73041, "AV_403e2", Effects.ReduceCost(2));

            // AV_405 Contraband Stash — Replay 5 cards from other classes you've played this game.
            Register(register, 70636, "AV_405", card =>
            {
                card.ConsumesHistory = true;
                Spell(card, new CustomTask((g, c, s, t, stack) =>
                {
                    var played = g.HistoryFacts.Query.Plays()
                        .Where(f => f.ControllerId == c.Id && f.EntityId != s.Id && f.DefinitionKnown)
                        .Select(f => f.Definition.ReadDefinition())
                        .Where(d => d != null && d.Type != CardType.HERO_POWER && IsFromAnotherClass(d, c))
                        .ToList();
                    for (int i = 0; i < 5 && played.Count > 0; i++)
                    {
                        if (c.Hero.IsDead || c.Opponent.Hero.IsDead) return;
                        int idx = played.Count == 1 ? 0 : g.Random.Next(played.Count);
                        if (played.Count > 1) g.OnRandomHappened(true);
                        var picked = played[idx];
                        played.RemoveAt(idx);
                        PlayCardForFree(g, c, s, picked);
                    }
                }));
            });

            // AV_601 Forsaken Lieutenant — Stealth. After you play a Deathrattle minion, become a 2/2 copy of it with Rush.
            Register(register, 76041, "AV_601", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card[GameTag.DEATHRATTLE] > 0),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(g.CurrentEventData?.EventSource is Minion played) || !(s is Minion me) || me.Zone != c.BoardZone || me.Id == played.Id) return;
                            var now = Generic.ChangeEntityBlock(c, me, played.Card, true);
                            if (now != null) GiveEnchant(g, s, now, "AV_601e");
                        })
                    }
                });
            Enchant(register, 76043, "AV_601e", Effects.SetAttack(2), Effects.SetMaxHealth(2), Effects.Rush);

            // AV_710 Reconnaissance — Discover a Deathrattle minion from another class. It costs (2) less.
            Register(register, 70202, "AV_710", card => Spell(card, new DecisionSpellTask("wild/AV_710/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                    DiscoverOffers(g, c, s, PoolDestination.Hand,
                        x => x.Type == CardType.MINION && x[GameTag.DEATHRATTLE] > 0 && IsFromAnotherClass(x, c))),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var picked = stack?.Playables?.FirstOrDefault();
                    if (picked != null && Generic.RemoveFromZone(c, picked) && Generic.AddHandPhase(c, picked))
                        GiveEnchant(g, s, picked, "AV_710e");
                    stack?.Playables?.Clear();
                }))));
            Enchant(register, 70209, "AV_710e", Effects.ReduceCost(2));

            // AV_711 Double Agent — Battlecry: If you're holding a card from another class, summon a copy of this.
            Register(register, 70203, "AV_711", card =>
            {
                card.PoweredUpWhen(PoweredOtherClassInHand);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.HandZone.Any(x => IsFromAnotherClass(x.Card, c)) && s is Minion me && !c.BoardZone.IsFull)
                            Generic.Copy(c, s, me, Zone.PLAY);
                    })
                };
            });

            // ONY_030 SI:7 Smuggler — Battlecry: Summon a random @-Cost minion. (Upgraded for each other SI:7 card you have played this game.)
            Register(register, 71294, "ONY_030", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int cost = Math.Max(1, s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1])
                            + g.HistoryFacts.Query.Plays()
                                .Count(f => f.ControllerId == c.Id && f.EntityId != s.Id && f.DefinitionKnown && IsSI7(f.Definition.ReadDefinition()));
                        var pool = DiscoverPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == cost);
                        if (pool.Length == 0) pool = DiscoverPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost <= cost);
                        if (pool.Length > 0) SummonCard(g, c, Pick(g, pool), s);
                    })
                };
            });

            // ONY_031 Smokescreen — Draw 5 cards. Trigger any Deathrattles drawn.
            Register(register, 71293, "ONY_031", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = new List<IPlayable>();
                for (int i = 0; i < 5; i++)
                    if (Generic.Draw(c) is IPlayable d && d.Zone == c.HandZone) drawn.Add(d);
                foreach (var d in drawn)
                    if (d.Card[GameTag.DEATHRATTLE] > 0) TriggerCardDeathrattle(g, c, d);
            })));

            // ONY_032 Tooth of Nefarian — Deal $3 damage. Honorable Kill: Discover a spell from another class.
            Register(register, 71289, "ONY_032", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/ONY_032/v1",
                        new DamageTask(3, EntityType.TARGET, true),
                        new ConditionTask(EntityType.SOURCE, ToothHkCondition),
                        new FlagTask(false, StopTask),
                        new DiscoverThenContinueTask(ToothOffers),
                        new CustomTask(AddPickedToHand))
                };
                SetHonorableKill(card, HkToothOfNefarian);
            });

            // ================================================================ SHAMAN
            // AV_107 Glaciate — Discover an 8-Cost minion. Summon and Freeze it.
            Register(register, 67192, "AV_107", card => Spell(card, new DecisionSpellTask("wild/AV_107/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                    DiscoverOffers(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 8)),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var picked = stack?.Playables?.FirstOrDefault() as Minion;
                    if (picked != null && !c.BoardZone.IsFull)
                    {
                        Generic.RemoveFromZone(c, picked);
                        Generic.SummonBlock(g, picked, c.BoardZone.SlotCount, s);
                        FreezeTarget(g, picked, s);
                    }
                    stack?.Playables?.Clear();
                }))));

            // AV_250 Snowball Fight! — Deal $1 damage to a minion and Freeze it. If it survives, repeat this on another minion!
            Register(register, 67751, "AV_250", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                var hit = new HashSet<int>();
                var current = t as Minion;
                while (current != null && hit.Count < 30)
                {
                    hit.Add(current.Id);
                    DamageCharacter((IPlayable)s, current, 1, spellDamage: true);
                    if (!current.IsDead && current.Health > 0) FreezeTarget(g, current, s);
                    if (current.IsDead || current.Health <= 0) return;
                    var next = AllMinions(c).Where(x => !hit.Contains(x.Id) && !x.IsDead && x.Health > 0).ToArray();
                    current = next.Length > 0 ? Pick(g, next) : null;
                }
            })));

            // AV_251 Cheaty Snobold — After an enemy is Frozen, deal 3 damage to it.
            Register(register, 67761, "AV_251", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.FROZEN)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventSource is ICharacter frozen && !frozen.IsDead)
                                DamageCharacter((IPlayable)s, frozen, 3);
                        })
                    }
                });

            // AV_255 Snowfall Guardian — Battlecry: Freeze all other minions.
            Register(register, 67769, "AV_255", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        FreezeAll(g, AllMinions(c).Where(m => m.Id != s.Id), s))
                });
            Register(register, 67860, "AV_255e");

            // AV_257 Bearon Gla'shear — Battlecry: For each Frost spell you've cast this game, summon a 3/4 Elemental that Freezes.
            Register(register, 67778, "AV_257", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int n = g.HistoryFacts.Query.Casts()
                            .Count(f => f.ControllerId == c.Id && f.SpellSchool == FrostSchool);
                        for (int i = 0; i < n && !c.BoardZone.IsFull; i++)
                            SummonCard(g, c, "AV_257t", s);
                    })
                };
            });
            Register(register, 72818, "AV_257t", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is ICharacter hit && !hit.IsDead)
                                FreezeTarget(g, hit, s);
                        })
                    }
                });

            // AV_258 Bru'kan of the Elements — Hero. Battlecry: Call upon the power of two Elements!
            Register(register, 67779, "AV_258", card =>
            {
                card.Tags[GameTag.HERO_POWER] = 82021;
                HeroSwapRules.DeclareInitialPower(card, g => PickRandomInvocationPower(g));
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/AV_258/v1",
                        new DiscoverThenContinueTask(BrukanFirstOptions),
                        new CustomTask((g, c, s, t, stack) => CastBrukanChoice(g, c, s, t, stack, saveFirst: true)),
                        new DiscoverThenContinueTask(BrukanSecondOptions),
                        new CustomTask((g, c, s, t, stack) => CastBrukanChoice(g, c, s, t, stack, saveFirst: false)))
                };
            });
            Register(register, 67802, "AV_258p", card => card.Power = new Power { Trigger = SwapInvocationEachTurn() });
            Register(register, 82021, "AV_258pt7", card => card.Power = new Power { Trigger = SwapInvocationEachTurn() });
            Register(register, 70519, "AV_258pt", card => card.Power = new Power { PowerTask = new SummonTask("AV_258t6", 2, SummonSide.SPELL), Trigger = SwapInvocationEachTurn() });
            Register(register, 70520, "AV_258p2", card => card.Power = new Power { PowerTask = new HealTask(6, EntityType.FRIENDS), Trigger = SwapInvocationEachTurn() });
            Register(register, 70521, "AV_258pt3", card => card.Power = new Power { PowerTask = new DamageTask(6, EntityType.OP_HERO), Trigger = SwapInvocationEachTurn() });
            Register(register, 70522, "AV_258pt4", card => card.Power = new Power { PowerTask = new DamageTask(2, EntityType.OP_MINIONS), Trigger = SwapInvocationEachTurn() });
            Register(register, 67815, "AV_258t", card => Spell(card, new SummonTask("AV_258t6", 2, SummonSide.SPELL)));
            Register(register, 67816, "AV_258t2", card => Spell(card, new HealTask(6, EntityType.FRIENDS)));
            Register(register, 67817, "AV_258t3", card => Spell(card, new DamageTask(6, EntityType.OP_HERO)));
            Register(register, 67818, "AV_258t4", card => Spell(card, new DamageTask(2, EntityType.OP_MINIONS)));
            Register(register, 70123, "AV_258t6");

            // AV_259 Frostbite — Deal $3 damage. Honorable Kill: Your opponent's next spell costs (2) more.
            Register(register, 67833, "AV_259", card =>
            {
                TargetAny(card, new DamageTask(3, EntityType.TARGET, true));
                SetHonorableKill(card, HkFrostbite);
            });
            Register(register, 81891, "AV_259e", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e)
                            CostRules.AddNextCardRule(c, cardType: CardType.SPELL, enchantmentId: e.Id, reduction: 0);
                    }),
                    Aura = new Aura(AuraType.HAND, Effects.AddCost(2)) { Condition = SelfCondition.IsSpell },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsSpell,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                });
            Enchant(register, 81892, "AV_259e2", Effects.AddCost(2));

            // AV_260 Sleetbreaker — Battlecry: Add a Windchill to your hand.
            Register(register, 67861, "AV_260", card => card.Power = new Power { PowerTask = new AddCardTo("AV_266", EntityType.HAND) });

            // AV_266 Windchill — Freeze a minion. Draw a card.
            Register(register, 67932, "AV_266", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m) FreezeTarget(g, m, s);
                Generic.Draw(c);
            })));

            // AV_268 Wildpaw Cavern — Objective: At the end of your turn, summon a 3/4 Elemental that Freezes. Lasts 3 turns.
            Register(register, 68187, "AV_268", card =>
                DeclareTurnEndObjective(card, new SummonTask("AV_257t", SummonSide.SPELL)));

            // ONY_011 Don't Stand in the Fire! — Deal $10 damage randomly split among all enemy minions. Overload: (1)
            Register(register, 71234, "ONY_011", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
                SplitDamage(g, c, (IPlayable)s, 10, minionsOnly: true, spellDamage: true))));

            // ONY_012 Spirit Mount — Give a minion +1/+2 and Spell Damage +1. When it dies, summon a Spirit Raptor.
            Register(register, 71235, "ONY_012", card => TargetMinion(card, new AddEnchantmentTask("ONY_012e", EntityType.TARGET)));
            Register(register, 71524, "ONY_012e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2), new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                    DeathrattleTask = new SummonTask("ONY_012t", SummonSide.DEATHRATTLE)
                });
            Register(register, 71525, "ONY_012t");

            // ONY_013 Bracing Cold — Restore #5 Health to your hero. Reduce the Cost of a random spell in your hand by (2).
            Register(register, 71236, "ONY_013", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                c.Hero.TakeHeal((IPlayable)s, 5);
                var spells = c.HandZone.OfType<Spell>().ToArray();
                if (spells.Length > 0) GiveEnchant(g, s, Pick(g, spells), "ONY_013e");
            })));
            Enchant(register, 71523, "ONY_013e", Effects.ReduceCost(2));

            // ================================================================ WARLOCK
            // AV_277 Seeds of Destruction — Shuffle four Rifts into your deck. (AV_316t4 already registered)
            Register(register, 69986, "AV_277", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 4; i++)
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId("AV_316t4")));
            })));

            // AV_281 Felfire in the Hole! — Draw a spell and deal $2 damage to all enemies. If it's a Fel spell, deal $1 more.
            Register(register, 70003, "AV_281", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = DrawWhere(g, c, p => p is Spell);
                int dmg = 2 + (drawn != null && IsFelSpell(drawn) ? 1 : 0);
                foreach (var e in EnemyCharacters(c)) DamageCharacter((IPlayable)s, e, dmg, spellDamage: true);
            })));

            // AV_285 Full-Blown Evil — Deal $5 damage randomly split among all enemy minions. Repeatable this turn.
            Register(register, 70107, "AV_285", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
                SplitDamage(g, c, (IPlayable)s, 5, minionsOnly: true, spellDamage: true))));

            // AV_286 Felwalker — Taunt. Battlecry: Cast the highest Cost Fel spell from your hand.
            Register(register, 70118, "AV_286", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var fel = c.HandZone.OfType<Spell>().Where(IsFelSpell).ToArray();
                        if (fel.Length == 0) return;
                        int top = fel.Max(p => p.Cost);
                        CastSpellFromZone(g, c, s, Pick(g, fel.Where(p => p.Cost == top).ToArray()));
                    })
                });
            Enchant(register, 73820, "AV_286e2", Effects.AttackHealth_N(1));

            // AV_308 Grave Defiler — Battlecry: Choose a Fel spell in your hand. Get a copy of it.
            Register(register, 67826, "AV_308", card =>
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/AV_308/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                        {
                            var fel = c.HandZone.OfType<Spell>().Where(IsFelSpell).Select(p => p.Card);
                            return Loader.DatedRules.ChooseFromWholeHand ? fel.ToArray() : PickDistinct(g, fel, 3).ToArray();
                        }),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var picked = stack?.Playables?.FirstOrDefault();
                            if (picked != null && Generic.RemoveFromZone(c, picked))
                                Generic.AddHandPhase(c, picked);
                            stack?.Playables?.Clear();
                        }))
                });

            // AV_312 Sacrificial Summoner — Battlecry: Destroy a friendly minion. Summon a minion from your deck that costs (1) more.
            Register(register, 67756, "AV_312", card =>
                TargetedSpell(card, new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(t is Minion victim)) return;
                    int cost = victim.Cost + 1;
                    victim.Destroy();
                    g.DeathProcessingAndAuraUpdate();
                    SummonFromDeck(g, c, s, p => p.Cost == cost);
                }), PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // AV_313 Hollow Abomination — Battlecry: Deal 1 damage to all enemy minions. Honorable Kill: Gain the minion's Attack.
            Register(register, 67757, "AV_313", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in EnemyMinions(c)) DamageCharacter((IPlayable)s, m, 1);
                    })
                };
                SetHonorableKill(card, HkHollowAbomination);
            });
            Register(register, 73425, "AV_313e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } });

            // AV_317 Tamsin's Phylactery — Discover a friendly Deathrattle minion that died this game. Give your minions its Deathrattle.
            Register(register, 67825, "AV_317", card =>
            {
                card.ConsumesHistory = true;
                Spell(card, new DecisionSpellTask("wild/AV_317/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                        PickDistinct(g, g.HistoryFacts.Query.Deaths()
                            .Where(f => f.ControllerId == c.Id && f.DefinitionKnown)
                            .Select(f => f.Definition.ReadDefinition())
                            .Where(d => d != null && d.Type == CardType.MINION && d[GameTag.DEATHRATTLE] > 0 && d.Power?.DeathrattleTask != null)
                            .GroupBy(d => d.Id).Select(grp => grp.First()), 3).ToArray()),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var picked = stack?.Playables?.FirstOrDefault();
                        if (picked != null)
                        {
                            var drCard = picked.Card;
                            Generic.RemoveFromZone(c, picked);
                            foreach (var m in FriendlyMinions(c))
                                GiveEnchant(g, s, m, "AV_317e", capturedCard: drCard);
                        }
                        stack?.Playables?.Clear();
                    })));
            });
            Register(register, 70000, "AV_317e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Enchantment e && e.CapturedCard?.Power?.DeathrattleTask is ISimpleTask copied)
                            copied.Process(g, c, s, null);
                    })
                });

            // AV_657 Desecrated Graveyard — Objective: At the end of your turn, destroy your lowest Attack minion to summon a 4/4 Shade. Lasts 3 turns.
            Register(register, 72440, "AV_657", card =>
                DeclareTurnEndObjective(card, new CustomTask((g, c, s, t, stack) =>
                {
                    var mine = FriendlyMinions(c);
                    if (mine.Length == 0) return;
                    int low = mine.Min(m => m.AttackDamage);
                    var victim = Pick(g, mine.Where(m => m.AttackDamage == low).ToArray());
                    int pos = victim.ZonePosition;
                    victim.Destroy();
                    g.DeathProcessingAndAuraUpdate();
                    SummonCard(g, c, "AV_657t", s, Math.Min(pos, c.BoardZone.SlotCount));
                })));
            Register(register, 72498, "AV_657e");
            Register(register, 72441, "AV_657t");

            // ONY_033 Impfestation — Summon a 3/3 Dread Imp to attack each enemy minion.
            Register(register, 67758, "ONY_033", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var enemy in EnemyMinions(c))
                {
                    if (c.BoardZone.IsFull) return;
                    var imp = SummonCard(g, c, "AV_316t", s);
                    if (imp != null) ForceAttack(g, c, imp, enemy);
                }
            })));

            // ONY_034 Curse of Agony — Shuffle three Agonies into the opponent's deck. They deal Fatigue damage when drawn.
            Register(register, 71292, "ONY_034", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(c.Opponent, s, Entity.FromCard(c.Opponent, Cards.FromId("ONY_034t")));
            })));
            Register(register, 71291, "ONY_034t", card =>
            {
                card.Tags[GameTag.CASTSWHENDRAWN] = 1;
                Spell(card, new CustomTask((g, c, s, t, stack) =>
                {
                    int fatigue = c.Hero.Fatigue + 1;
                    c.Hero.Fatigue = fatigue;
                    c.Hero.TakeDamage((IPlayable)s, fatigue);
                }));
            });

            // ONY_035 Spawn of Deathwing — Battlecry: Destroy a random enemy minion. Discard a random card.
            Register(register, 71295, "ONY_035", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = EnemyMinions(c);
                        if (enemies.Length > 0) Pick(g, enemies).Destroy();
                        if (c.HandZone.Count > 0) Generic.DiscardBlock(c, Pick(g, c.HandZone.ToArray()));
                    })
                });

            // ================================================================ WARRIOR
            // AV_108 Shield Shatter — Deal $5 damage to all minions. Costs (1) less for each Armor you have.
            Register(register, 67193, "AV_108", card =>
                card.Power = new Power
                {
                    PowerTask = new DamageTask(5, EntityType.ALLMINIONS, true),
                    Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor)
                });

            // AV_109 Frozen Buckler — Gain 10 Armor. At the start of your next turn, lose 5 Armor.
            Register(register, 67194, "AV_109", card => Spell(card, ComplexTask.Create(
                new ArmorTask(10),
                new AddEnchantmentTask("AV_109e", EntityType.CONTROLLER))));
            Register(register, 71035, "AV_109e", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = ComplexTask.Create(new CustomTask((g, c, s, t, stack) =>
                        {
                            c.Hero.Armor = Math.Max(0, c.Hero.Armor - 5);
                        }), RemoveEnchantmentTask.Task)
                    }
                });

            // AV_119 To the Front! — Your minions cost (2) less this turn (but not less than 1).
            Register(register, 70012, "AV_119", card => Spell(card, new AddEnchantmentTask("AV_119e", EntityType.CONTROLLER)));
            Register(register, 70013, "AV_119e", card =>
            {
                CostRules.DeclareHandMinionDiscountEnchantment(card, 2);
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power { Enchant = new Enchant() { IsOneTurnEffect = true }, RetainEnchantmentActor = true };
            });

            // AV_145 Captain Galvangar — Battlecry: If you have gained 15 or more Armor this game, gain +3/+3 and Charge.
            Register(register, 70282, "AV_145", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(PoweredGalvangar);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.HistoryFacts.Query.ArmorGainedAmount(c.Id, new HistoryWindow(0, long.MaxValue)) >= 15)
                            GiveEnchant(g, s, s, "AV_145e");
                    })
                };
            });
            Enchant(register, 71041, "AV_145e", Effects.Attack_N(3), Effects.Health_N(3), Effects.Charge);

            // AV_321 Glory Chaser — After you play a Taunt minion, draw a card.
            Register(register, 68244, "AV_321", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.HasTaunt),
                        SingleTask = new DrawTask()
                    }
                });

            // AV_322 Snowed In — Destroy a damaged minion. Freeze all other minions.
            Register(register, 68246, "AV_322", card => TargetedSpell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m) m.Destroy();
                FreezeAll(g, AllMinions(c).Where(x => x.Id != t?.Id), s);
            }), PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_DAMAGED_TARGET));

            // AV_323 Scrapsmith — Taunt. Battlecry: Add two 2/4 Grunts with Taunt to your hand.
            Register(register, 68255, "AV_323", card =>
                card.Power = new Power { PowerTask = new AddCardTo("AV_323t", EntityType.HAND, 2) });
            Register(register, 71040, "AV_323t");

            // AV_565 Axe Berserker — Rush. Honorable Kill: Draw a weapon.
            Register(register, 73459, "AV_565", card =>
                SetHonorableKill(card, HkAxeBerserker));

            // AV_660 Iceblood Garrison — Objective: At the end of your turn, deal $1 damage to all minions. Lasts 3 turns.
            Register(register, 72460, "AV_660", card =>
                DeclareTurnEndObjective(card, new DamageTask(1, EntityType.ALLMINIONS, true)));

            // ONY_023 Hit It Very Hard — Gain +10 Attack and "Can't attack heroes" this turn.
            Register(register, 71249, "ONY_023", card => Spell(card, new AddEnchantmentTask("ONY_023e", EntityType.HERO)));
            OneTurnEnchant(register, 71262, "ONY_023e", Effects.Attack_N(10), new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1));

            // ONY_024 Onyxian Drake — Taunt. Battlecry: Deal damage equal to your Armor to an enemy minion.
            Register(register, 71250, "ONY_024", card => TargetedSpell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m && c.Hero.Armor > 0)
                    DamageCharacter((IPlayable)s, m, c.Hero.Armor);
            }), PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));

            // ONY_025 Shoulder Check — Tradeable. Give a minion +2/+1 and Rush.
            Register(register, 71251, "ONY_025", card => TargetMinion(card, new AddEnchantmentTask("ONY_025e", EntityType.TARGET)));
            Enchant(register, 80068, "ONY_025e", Effects.Attack_N(2), Effects.Health_N(1), Effects.Rush);
        }
    }
}
