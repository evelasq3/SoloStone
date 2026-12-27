using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.GreatDarkBeyond
{
    internal static class GdbDruidHunterMageCards
    {
        private static OfflinePoolFilter TenCostPastMinion =>
            OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 10, maxCost: 10, scope: PoolScope.Past);

        private static OfflinePoolFilter TwoCostRandomMinion =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2);

        private static OfflinePoolFilter BeastCost5Plus =>
            OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.BEAST, minCost: 5);

        private static OfflinePoolFilter ClassOrNeutralSpell =>
            OfflinePoolFilter.Discover(type: CardType.SPELL);

        private static OfflinePoolFilter RandomFireSpell =>
            OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: GdbSharedRules.SchoolFire);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbf, string id, Action<Card> cfg = null) => GdbSharedRules.Register(register, dbf, id, cfg);

            // ======================== DRUID (7) ========================

            // [GDB_851] Astral Phaser (2) — Choose One - Deal $2 damage to two random enemy minions; or Make one Dormant for 2 turns.
            Reg(110891, "GDB_851", card =>
            {
                card.Power = new Power();
                ChooseOneOptions.Overrides["GDB_851"] = new[] { "GDB_851a", "GDB_851b" };
            });
            Reg(113436, "GDB_851a", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var targets = GdbSharedRules.LivingEnemyMinions(c)
                        .OrderBy(_ => g.Random.Next()).Take(2).ToArray();
                    foreach (var m in targets)
                        Generic.DamageCharFunc((IPlayable)s, m, 2, true);
                })
            });
            Reg(114206, "GDB_851b", card =>
            {
                GdbSharedRules.TargetMinion(card, enemyOnly: true);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m) DormantRules.Make(m, 2, "GDB_851e", s);
                    })
                };
            });
            Reg(113435, "GDB_851e");

            // [GDB_852] Arkonite Revelation (1) — Draw a card. If it's a spell, it costs (1) less.
            Reg(110893, "GDB_852", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (Generic.Draw(c) is Spell drawn && drawn.Zone == c.HandZone)
                        CostRules.AddModifier(drawn, EffectOperator.SUB, 1);
                })
            });

            // [GDB_854] Uluu, the Everdrifter (4, 5/4) — Each turn this is in your hand, gain two random Choose One choices.
            Reg(110940, "GDB_854", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is IPlayable uluu && uluu.Zone == c.HandZone) RollUluuChoices(g, c, uluu);
                    })
                }
            });

            // [GDB_855] Star Grazer (8, 8/8) — Elusive, Taunt. Spellburst: Give your hero +8 Attack this turn and gain 8 Armor.
            Reg(111005, "GDB_855", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => GdbSharedRules.GiveEnchant(g, s, c.Hero, "GDB_855e")),
                    new ArmorTask(8)))
            });
            Reg(111007, "GDB_855e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true }
            });

            // [GDB_857] Final Frontier (7) — Discover a 10-Cost minion from the past. Set its Cost to (1).
            Reg(111008, "GDB_857", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_857/v1",
                    new DiscoverThenContinueTask(FinalFrontierOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        if (chosen.Zone == c.SetasideZone) Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                        if (chosen is Playable p && chosen.Zone == c.HandZone)
                            CostRules.AddModifier(p, EffectOperator.SET, 1);
                    }))
            });

            // [GDB_882] Cosmic Phenomenon (5) — Summon three 2/3 Elementals with Taunt. If your board is full, give your minions +1/+1.
            Reg(114581, "GDB_882", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new SummonTask("GDB_882t", 3, SummonSide.SPELL),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.BoardZone.IsFull) return;
                        foreach (var m in c.BoardZone.Interactable.ToArray())
                            GdbSharedRules.GiveEnchant(g, s, m, "GDB_882e");
                    }))
            });
            Reg(114640, "GDB_882e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Reg(114583, "GDB_882t");

            // [GDB_883] Distress Signal (4) — Summon two random 2-Cost minions. Refresh 2 Mana Crystals.
            Reg(114584, "GDB_883", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var pick = OfflineCardPools.Pick(g, TwoCostRandomMinion, c.HeroClass, 114584, PoolDestination.Summon, c);
                        GdbSharedRules.SummonCard(g, c, pick, s);
                    }
                    GdbSharedRules.RefreshMana(c, 2);
                })
            });

            // ======================== HUNTER (7) ========================

            // [GDB_237] Alien Encounters (5) — Summon two 2/5 Beasts with Taunt. Costs (1) less for each card you Discovered this game.
            Reg(112045, "GDB_237", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p.Controller.Id)),
                    PowerTask = new SummonTask("GDB_237t", 2, SummonSide.SPELL)
                };
            });
            Reg(112046, "GDB_237t");

            // [GDB_840] Extraterrestrial Egg (2, 0/2) — Deathrattle: Summon a 3/5 Beast that attacks the lowest Health enemy.
            Reg(110867, "GDB_840", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int pos = s is Minion egg ? Math.Min(egg.LastBoardPosition, c.BoardZone.SlotCount) : -1;
                    var beast = GdbSharedRules.SummonCard(g, c, Cards.FromId("GDB_840t"), s, pos);
                    if (beast == null) return;
                    var enemies = GdbSharedRules.AttackableEnemies(c);
                    if (enemies.Length == 0) return;
                    int minHp = enemies.Min(e => e.Health);
                    var lowest = enemies.Where(e => e.Health == minHp).ToArray();
                    Generic.ForcedAttack(c, beast, lowest[g.Random.Next(lowest.Length)], skipDeathPhase: false);
                })
            });
            Reg(112024, "GDB_840t");

            // [GDB_841] Rangari Scout (1, 1/2) — After you Discover a card, get a copy of it.
            Reg(110869, "GDB_841", card =>
            {
                DiscoverRealRules.RegisterCompletionListener(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t != null && !c.HandZone.IsFull)
                            Generic.Copy(c, s, t, Zone.HAND);
                    })
                };
            });

            // [GDB_842] Gorm the Worldeater (3, 12/12) — Dormant for 5 turns. At the end of your turn, destroy the minion to the right of this to awaken 2 turns sooner.
            Reg(110870, "GDB_842", card =>
            {
                card.Dormant = new DormantDefinition(5, "GDB_842e2", "GDB_842e3");
                card.Power = new Power();
            });
            Reg(114227, "GDB_842e2");
            Reg(114229, "GDB_842e3", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment e) || !(e.Target is Minion gorm) || gorm[GameTag.DORMANT] == 0
                            || gorm.Zone != gorm.Controller.BoardZone) return;
                        int right = gorm.ZonePosition + 1;
                        // untouchable-ok: Gorm eats the board slot immediately to its right while Dormant
                        if (right >= gorm.Controller.BoardZone.SlotCount) return;
                        // untouchable-ok: inspect slot to the right of Dormant Gorm and skip Untouchable/Location
                        var slot = gorm.Controller.BoardZone.Slots[right];
                        if (!(slot is Minion victim) || victim.Untouchable || victim.ToBeDestroyed || victim.IsDead) return;
                        victim.Destroy();
                        g.DeathProcessingAndAuraUpdate();
                        DormantRules.Accelerate(gorm, 2);
                    })
                }
            });

            // [GDB_843] Parallax Cannon (3, 2/3 weapon) — Has +2 Attack if you've Discovered this turn. Spellburst: Your hero is Immune this turn.
            Reg(111068, "GDB_843", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                        p => p.Game.HistoryFacts.Query.Discoveries(p.Game.HistoryFacts.Query.ThisTurn)
                            .Any(f => f.ControllerId == p.Controller.Id) ? 2 : 0,
                        applyAttackToWeapon: true),
                    Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                        GdbSharedRules.GiveEnchant(g, s, c.Hero, "GDB_843e2")))
                };
            });
            Reg(116252, "GDB_843e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true }
            });

            // [GDB_844] Detailed Notes (2) — Discover a Beast that costs (5) or more. Reduce its Cost by (2).
            Reg(111071, "GDB_844", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_844/v1",
                    new DiscoverThenContinueTask(DetailedNotesOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        if (chosen.Zone == c.SetasideZone) Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                        if (chosen is Playable p && chosen.Zone == c.HandZone)
                            CostRules.AddModifier(p, EffectOperator.SUB, 2);
                    }))
            });

            // [GDB_846] Exarch Naielle (3, 3/4) — Battlecry: Replace your Hero Power with Tracking (Discover a card from your deck).
            Reg(111074, "GDB_846", card => card.Power = new Power
            {
                PowerTask = new ReplaceHeroPower(Cards.FromId("GDB_846hp"))
            });
            Reg(114016, "GDB_846hp", card => card.Power = new Power
            {
                PowerTask = StateTaskList.Suspendable("wild/GDB_846hp/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw, markDiscover: true))
            });

            // ======================== MAGE (10) ========================

            // [GDB_133] Pocket Dimension (4) — Discover a spell. Repeat until you see one for the second time.
            Reg(111344, "GDB_133", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_133/v1",
                    new DiscoverThenContinueTask(PocketDimensionOffers, DiscoverRealRules.PrepareDiscover))
            });

            // [GDB_134] Arkwing Pilot (6, 4/3) — At the end of your turn, deal 3 damage to a random enemy. Spellburst: Summon an Arkwing Pilot.
            Reg(111345, "GDB_134", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var enemies = GdbSharedRules.LivingEnemies(c);
                            if (enemies.Length > 0)
                                Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Length)], 3, false);
                        })
                    },
                    SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                    {
                        int pos = s is Minion me && me.Zone == c.BoardZone ? me.ZonePosition + 1 : -1;
                        GdbSharedRules.SummonCard(g, c, Cards.FromId("GDB_134"), s, pos);
                    })))
            });

            // [GDB_135] Ingenious Artificer (4, 4/5) — Battlecry: The next Draenei you play refreshes Mana Crystals equal to its Attack.
            Reg(111346, "GDB_135", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_135e", EntityType.CONTROLLER)
            });
            Reg(111347, "GDB_135e", card => card.Power = GdbSharedRules.DraeneiFutureBuff((g, e, played) =>
                GdbSharedRules.RefreshMana(played.Controller, Math.Max(0, played.AttackDamage))));

            // [GDB_136] Exarch Hataaru (5, 5/5) — Battlecry: Discover a spell and reduce its Cost by (1). If you play it this turn, repeat this effect.
            var hataaruAfterPick = new CustomTask((g, c, s, t, stack) =>
            {
                var chosen = stack?.Playables?.LastOrDefault() ?? t;
                if (chosen == null) return;
                if (chosen.Zone == c.SetasideZone) Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                if (chosen is Playable p && chosen.Zone == c.HandZone)
                {
                    CostRules.AddModifier(p, EffectOperator.SUB, 1);
                    IPlayable creator = s is Enchantment e ? e.Creator ?? (IPlayable)c.Hero : (IPlayable)s;
                    GdbSharedRules.GiveEnchant(g, creator, c, "GDB_136e", chosen.Id);
                }
            });
            Reg(111893, "GDB_136", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/GDB_136/v1",
                    new DiscoverThenContinueTask(HataaruOffers, DiscoverRealRules.PrepareDiscover),
                    hataaruAfterPick)
            });
            Reg(114355, "GDB_136e", card => card.Power = new Power
            {
                PowerTask = hataaruAfterPick,
                Enchant = new Enchant(Array.Empty<IEffect>()) { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (!(s is Enchantment mark) || played == null || mark[GameTag.TAG_SCRIPT_DATA_NUM_1] != played.Id) return;
                        mark[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        mark.Remove();
                        var offers = OfflineCardPools.SampleDistinct(g, ClassOrNeutralSpell, c.HeroClass, 111893, PoolDestination.Hand, controller: c);
                        if (offers.Length == 0) return;
                        Generic.CreateChoiceCards.Invoke(c, mark.Creator ?? (IEntity)c.Hero, null, ChoiceType.GENERAL, ChoiceAction.STACK, offers, hataaruAfterPick);
                        if (c.Choice != null)
                        {
                            g.Facts.MarkDiscover(c.Choice);
                            foreach (int id in c.Choice.Choices)
                                DiscoverRealRules.PrepareDiscover(mark.Creator ?? (IEntity)c.Hero, g.IdEntityDic[id]);
                        }
                    })
                }
            });

            // [GDB_301] Supernova (8) — Fill your hand with random Fire spells. They cost (1).
            Reg(111896, "GDB_301", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    while (!c.HandZone.IsFull)
                    {
                        var fire = OfflineCardPools.Pick(g, RandomFireSpell, c.HeroClass, 111896, PoolDestination.Hand, c);
                        var added = GdbSharedRules.AddGeneratedToHand(c, s, fire);
                        if (added is Playable p) CostRules.AddModifier(p, EffectOperator.SET, 1);
                        else break;
                    }
                })
            });

            // [GDB_302] Blazing Accretion (3, 3/1) — Battlecry: Destroy the top 3 cards of your deck. Any Fire spells or Elementals are drawn instead.
            Reg(111897, "GDB_302", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 3 && !c.DeckZone.IsEmpty; i++)
                    {
                        var top = c.DeckZone.TopCard;
                        bool keep = (top is Spell && top.Card[GameTag.SPELL_SCHOOL] == GdbSharedRules.SchoolFire)
                            || (top is Minion m && m.IsRace(Race.ELEMENTAL));
                        if (keep) Generic.Draw(c, top);
                        else DrawReplacementRules.DestroyOffboardCard(top, s);
                    }
                })
            });

            // [GDB_303] Blasteroid (3, 3/4) — Battlecry: Shuffle 5 random Fire spells into your deck. They cost (2) less.
            Reg(111899, "GDB_303", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 5 && !c.DeckZone.IsFull; i++)
                    {
                        var fire = OfflineCardPools.Pick(g, RandomFireSpell, c.HeroClass, 111899, PoolDestination.Deck, c);
                        if (fire == null) break;
                        var entity = (Playable)Entity.FromCard(c, fire, new EntityData { [GameTag.CREATOR] = s.Id });
                        Generic.ShuffleIntoDeck(c, s, entity);
                        CostRules.AddModifier(entity, EffectOperator.SUB, 2);
                    }
                })
            });

            // [GDB_304] Saruun (6, 7/6) — Battlecry: Give all Elementals in your deck Fire Spell Damage +1.
            Reg(111938, "GDB_304", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.DeckZone.OfType<Minion>().Where(x => x.IsRace(Race.ELEMENTAL)).ToArray())
                        GdbSharedRules.GiveEnchant(g, s, m, "GDB_304e");
                })
            });
            Reg(114356, "GDB_304e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GdbSharedRules.FireSpellPowerTag, EffectOperator.ADD, 1))
            });

            // [GDB_305] Solar Flare (5) — Deal $2 damage to all enemies. Costs (1) less for each Elemental you control.
            Reg(111967, "GDB_305", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.CountInteractable(m => m.IsRace(Race.ELEMENTAL))),
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var enemy in GdbSharedRules.LivingEnemies(c))
                        Generic.DamageCharFunc((IPlayable)s, enemy, 2, true);
                })
            });

            // [GDB_456] Spontaneous Combustion (2) — Deal $4 damage to a random enemy. If you played an Elemental last turn, choose the target.
            Reg(111067, "GDB_456", card =>
            {
                GdbSharedRules.TargetAny(card, enemyOnly: true);
                card.PoweredUpWhen(ElementalPlayedLastTurn);
                PoweredAim.Register(card, whilePowered: true);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter chosen)
                        {
                            Generic.DamageCharFunc((IPlayable)s, chosen, 4, true);
                            return;
                        }
                        var enemies = GdbSharedRules.LivingEnemies(c);
                        if (enemies.Length > 0)
                            Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Length)], 4, true);
                    })
                };
            });
        }

        private static bool ElementalPlayedLastTurn(IPlayable card) =>
            card != null && card.Controller.NumElementalsPlayedLastTurn > 0;

        private static Card[] FinalFrontierOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, TenCostPastMinion, c.HeroClass, 111008, PoolDestination.Hand, controller: c);

        private static Card[] DetailedNotesOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, BeastCost5Plus, c.HeroClass, 111071, PoolDestination.Hand, controller: c);

        private static Card[] HataaruOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, ClassOrNeutralSpell, c.HeroClass, 111893, PoolDestination.Hand, controller: c);

        private static Card[] PocketDimensionOffers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            var offers = OfflineCardPools.SampleDistinct(g, ClassOrNeutralSpell, c.HeroClass, 111344, PoolDestination.Hand, controller: c);
            if (offers.Length == 0)
            {
                source[GdbSharedRules.PocketDimSawRepeat] = 1;
                return offers;
            }
            var seen = new HashSet<int>(PayloadRules.Entries(source, GdbSharedRules.PocketDimSeenKey).Select(e => e[PayloadRules.Value]));
            bool sawRepeat = offers.Any(x => seen.Contains(x.AssetId));
            source[GdbSharedRules.PocketDimSawRepeat] = sawRepeat ? 1 : 0;
            foreach (var x in offers)
                if (seen.Add(x.AssetId))
                    PayloadRules.StoreValue(source, GdbSharedRules.PocketDimSeenKey, x.AssetId, 0);
            return offers;
        }

        private static void RollUluuChoices(Game g, Controller c, IPlayable uluu)
        {
            var options = Cards.RandomPool(g, source: uluu, controller: c).All
                .Where(x => x.Implemented && x.Collectible && x.ChooseOne && !x.IsSameCardAs(uluu.Card)
                    && (x.Text == null || (!x.Text.Contains("Transform") && !x.Text.Contains("transform"))))
                .SelectMany(x => ChooseOneOptions.Resolve(x) ?? Array.Empty<Card>())
                .Where(o => o != null && o.Implemented)
                .GroupBy(o => o.Id)
                .Select(grp => grp.First())
                .ToList();
            if (options.Count < 2) return;

            bool NeedsTarget(Card o) => o.PlayRequirements != null &&
                (o.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
                 || o.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE));

            Card first = options[g.Random.Next(options.Count)];
            var rest = options.Where(x => x != first && !(NeedsTarget(first) && NeedsTarget(x))).ToList();
            if (rest.Count == 0) return;
            Card second = rest[g.Random.Next(rest.Count)];

            if (uluu.ChooseOnePlayables != null)
            {
                foreach (var old in uluu.ChooseOnePlayables)
                    if (old != null && old.Zone != null)
                    {
                        old.Zone.Remove(old);
                        old[GameTag.PARENT_CARD] = 0;
                        old[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                    }
            }

            var ea = Entity.FromCard(c, first, new EntityData { [GameTag.CREATOR] = uluu.Id, [GameTag.PARENT_CARD] = uluu.Id }, c.SetasideZone);
            var eb = Entity.FromCard(c, second, new EntityData { [GameTag.CREATOR] = uluu.Id, [GameTag.PARENT_CARD] = uluu.Id }, c.SetasideZone);
            uluu[GameTag.CHOOSE_ONE] = 1;
            uluu.ChooseOnePlayables = new[] { ea, eb };
            uluu[GameTag.TAG_SCRIPT_DATA_NUM_1] = ea.Id;
            uluu[GameTag.TAG_SCRIPT_DATA_NUM_2] = eb.Id;
        }
    }
}
