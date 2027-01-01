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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Barrens
{
    /// <summary>
    /// Forged in the Barrens + Wailing Caverns Neutral cards (excluding already-on-main BAR_060, BAR_061, BAR_062, BAR_745, WC_030).
    /// </summary>
    internal static class BarrensNeutralCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbfId, string id, Action<Card> configure = null) => BarrensShared.Register(register, dbfId, id, configure);

            // [BAR_020] Razormane Raider (5/6) — Frenzy: Attack a random enemy.
            Reg(62701, "BAR_020", card => FrenzyRules.Register(card, RazormaneRaiderFrenzy));

            // [BAR_021] Gold Road Grunt (3/7) — Taunt. Frenzy: Gain Armor equal to the damage taken.
            Reg(62702, "BAR_021", card => FrenzyRules.Register(card, GoldRoadGruntFrenzy));

            // [BAR_022] Peon (2/3) — Frenzy: Add a random spell from your class to your hand.
            Reg(62703, "BAR_022", card => FrenzyRules.Register(card, PeonFrenzy));

            // [BAR_024] Oasis Thrasher (2/3) — Frenzy: Deal 3 damage to the enemy hero.
            Reg(62705, "BAR_024", card => FrenzyRules.Register(card, OasisThrasherFrenzy));

            // [BAR_025] Sunwell Initiate (3/4) — Frenzy: Gain Divine Shield.
            Reg(62706, "BAR_025", card => FrenzyRules.Register(card, SunwellInitiateFrenzy));

            // [BAR_026] Death's Head Cultist (2/4) — Taunt. Deathrattle: Restore 4 Health to your hero.
            Reg(62744, "BAR_026", card => card.Power = new Power { DeathrattleTask = new HealTask(4, EntityType.HERO) });

            // [BAR_027] Darkspear Berserker (5/7) — Deathrattle: Deal 5 damage to your hero.
            Reg(62745, "BAR_027", card => card.Power = new Power { DeathrattleTask = new DamageTask(5, EntityType.HERO) });

            // [BAR_042] Primordial Protector (6/6) — Battlecry: Draw your highest Cost spell. Summon a random minion with the same Cost.
            Reg(63070, "BAR_042", card => card.Power = new Power { PowerTask = new CustomTask(PrimordialProtector) });

            // [BAR_063] Lushwater Scout (1/3) — After you summon a Murloc, give it +1 Attack and Rush.
            Reg(62484, "BAR_063", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MURLOC)),
                    SingleTask = new AddEnchantmentTask("BAR_063e", EntityType.TARGET)
                }
            });
            Reg(62492, "BAR_063e", card => BarrensShared.ConfigureEnchant(card, Effects.Attack_N(1), new Effect(GameTag.RUSH, EffectOperator.SET, 1)));

            // [BAR_064] Talented Arcanist (1/3) — Battlecry: Your next spell this turn has Spell Damage +2.
            Reg(62485, "BAR_064", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_064e", EntityType.CONTROLLER) });
            Reg(63707, "BAR_064e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = RemoveEnchantmentTask.Task }
            });
            Reg(63708, "BAR_064e2", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) { IsOneTurnEffect = true }
            });

            // [BAR_065] Venomous Scorpid (1/3) — Poisonous. Battlecry: Discover a spell.
            Reg(62486, "BAR_065", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("barrens/BAR_065/v1",
                    new DiscoverThenContinueTask(DiscoverScorpidSpells),
                    new CustomTask(AddDiscoveredToHand))
            });

            // [BAR_069] Injured Marauder (5/10) — Taunt. Battlecry: Deal 6 damage to this minion.
            Reg(62548, "BAR_069", card => card.Power = new Power { PowerTask = new DamageTask(6, EntityType.SOURCE) });

            // [BAR_070] Gruntled Patron (3/3) — Frenzy: Summon another Gruntled Patron.
            Reg(62549, "BAR_070", card => FrenzyRules.Register(card, GruntledPatronFrenzy));

            // [BAR_071] Taurajo Brave (4/8) — Frenzy: Destroy a random enemy minion.
            Reg(62550, "BAR_071", card => FrenzyRules.Register(card, TaurajoBraveFrenzy));

            // [BAR_072] Burning Blade Acolyte (1/1) — Deathrattle: Summon a 5/8 Demonspawn with Taunt.
            Reg(62581, "BAR_072", card => card.Power = new Power { DeathrattleTask = new SummonTask("BAR_072t") });
            Reg(62589, "BAR_072t");

            // [BAR_073] Barrens Blacksmith (3/5) — Frenzy: Give your other minions +2/+2.
            Reg(62582, "BAR_073", card => FrenzyRules.Register(card, BarrensBlacksmithFrenzy));
            Reg(63241, "BAR_073e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));

            // [BAR_074] Far Watch Post (2/3) — Can't attack. After your opponent draws a card, it costs (1) more (up to 10).
            Reg(62583, "BAR_074", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask(FarWatchPostTrigger)
                }
            });
            Reg(65555, "BAR_074e", card => BarrensShared.ConfigureEnchant(card, Effects.AddCost(1)));

            // [BAR_075] Crossroads Watch Post (4/6) — Can't attack. Whenever your opponent casts a spell, give your minions +1/+1.
            Reg(62584, "BAR_075", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.GiveAll(g, s, c.BoardZone.Interactable, "BAR_075e"))
                }
            });
            Reg(63255, "BAR_075e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_076] Mor'shan Watch Post (3/5) — Can't attack. After your opponent plays a minion, summon a 2/2 Grunt.
            Reg(62585, "BAR_076", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new SummonTask("BAR_076t")
                }
            });
            Reg(63256, "BAR_076t");

            // [BAR_077] Kargal Battlescar (5/5) — Battlecry: Summon a 5/5 Lookout for each Watch Post you've summoned this game.
            Reg(62586, "BAR_077", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(KargalBattlescar) };
            });
            Reg(63534, "BAR_077t");

            // [BAR_078] Blademaster Samuro (1/6) — Rush. Frenzy: Deal damage equal to this minion's Attack to all enemy minions.
            Reg(62587, "BAR_078", card => FrenzyRules.Register(card, BlademasterSamuroFrenzy));

            // [BAR_079] Kazakus, Golem Shaper (3/3) — 3-step custom Golem crafting.
            BarrensKazakus.Apply(register);

            // [BAR_080] Shadow Hunter Vol'jin (3/6) — Battlecry: Choose a minion. Swap it with a random one in its owner's hand.
            Reg(62176, "BAR_080", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(VoljinSwap) };
            });

            // [BAR_081] Southsea Scoundrel (5/5) — Battlecry: Discover a card in your opponent's deck. They draw theirs as well.
            Reg(63380, "BAR_081", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("barrens/BAR_081/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyDeck, DiscoverEntityAction.Select, markDiscover: true),
                    new CustomTask(SouthseaScoundrelFinish))
            });

            // [BAR_082] Barrens Trapper (2/4) — Your Deathrattle cards cost (1) less.
            Reg(63381, "BAR_082", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p.Card[GameTag.DEATHRATTLE] > 0)
                }
            });
            Reg(63735, "BAR_082e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(1)));

            // [BAR_430] Horde Operative (3/4) — Battlecry: Copy your opponent's Secrets and put them into play.
            Reg(63726, "BAR_430", card => card.Power = new Power { PowerTask = new CustomTask(HordeOperative) });

            // [BAR_721] Mankrik (3/4) — Battlecry: Shuffle Olgra into your deck.
            Reg(63591, "BAR_721", card => card.Power = new Power { PowerTask = new CustomTask(MankrikBattlecry) });
            Reg(63593, "BAR_721t", card => card.Power = new Power { TopdeckTask = new CustomTask(OlgraCastsWhenDrawn) });
            Reg(63594, "BAR_721t2");

            // [BAR_743] Toad of the Wilds (2/2) — Taunt. Battlecry: If you're holding a Nature spell, gain +2 Health.
            Reg(63250, "BAR_743", card =>
            {
                card.PoweredUpWhen(HoldingNatureSpell);
                card.Power = new Power
                {
                    PowerTask = BarrensShared.If((g, c, s) => HoldingNatureSpell((IPlayable)s),
                        new AddEnchantmentTask("BAR_743e", EntityType.SOURCE))
                };
            });
            Reg(63258, "BAR_743e", card => BarrensShared.ConfigureEnchant(card, Effects.Health_N(2)));

            // [BAR_744] Spirit Healer (3/6) — After you cast a Holy spell, give a random friendly minion +2 Health.
            Reg(63251, "BAR_744", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = BarrensShared.IsHolySpell,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.GiveAll(g, s, BarrensShared.PickRandomInteractable(g, c.BoardZone.Interactable, 1), "BAR_744e"))
                }
            });
            Reg(63529, "BAR_744e", card => BarrensShared.ConfigureEnchant(card, Effects.Health_N(2)));

            // [BAR_854] Kindling Elemental (1/2) — Battlecry: The next Elemental you play costs (1) less.
            Reg(63277, "BAR_854", card => card.Power = new Power { PowerTask = new CustomTask(KindlingElementalBattlecry) });
            Reg(63278, "BAR_854e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(1)));

            // [BAR_890] Crossroads Gossiper (4/3) — After a friendly Secret is revealed, gain +2/+2.
            Reg(63019, "BAR_890", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.SECRET_REVEALED)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("BAR_890e", EntityType.SOURCE)
                }
            });
            Reg(63427, "BAR_890e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));

            // [WC_027] Devouring Ectoplasm (3/2) — Deathrattle: Summon a 2/2 Adventurer with a random bonus effect.
            Reg(63400, "WC_027", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    BarrensShared.SummonCard(g, c, s, BarrensShared.RandomAdventurer(g)))
            });

            // [WC_028] Meeting Stone (0/2) — At the end of your turn, add a 2/2 Adventurer with a random bonus effect to your hand.
            Reg(63396, "WC_028", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.AddCardToHand(c, s, BarrensShared.RandomAdventurer(g)))
                }
            });

            // [WC_029] Selfless Sidekick (6/6) — Battlecry: Equip a random weapon from your deck.
            Reg(63397, "WC_029", card => card.Power = new Power { PowerTask = new CustomTask(SelflessSidekick) });

            // [WC_035] Archdruid Naralex (3/3) — Dormant for 2 turns. While Dormant, add a Dream card to your hand at the end of your turn.
            Reg(63432, "WC_035", card =>
            {
                card.Dormant = new DormantDefinition(2, "WC_035e2", "WC_035e");
            });
            Reg(68190, "WC_035e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // untouchable-ok: checks the enchantment's own dormant minion target
                        if (s is Enchantment e && e.Target is Minion m && m.IsDormant)
                            BarrensShared.AddCardToHand(c, m, BarrensShared.RandomDreamCard(g));
                    })
                }
            });
            Reg(74915, "WC_035e2", card => card.Power = new Power());

            // Adventurer tokens (WC_034t..WC_034t8)
            Reg(63103, "WC_034t");
            Reg(63104, "WC_034t2");
            Reg(63105, "WC_034t3");
            Reg(63106, "WC_034t4");
            Reg(63107, "WC_034t5");
            Reg(63108, "WC_034t6");
            Reg(63109, "WC_034t7");
            Reg(63110, "WC_034t8");
        }

        private static bool HoldingNatureSpell(IPlayable source) =>
            source?.Controller != null && source.Controller.HandZone.Any(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == BarrensShared.SchoolNature);

        private static void RazormaneRaiderFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            var enemies = new List<ICharacter>();
            if (!c.Opponent.Hero.IsDead) enemies.Add(c.Opponent.Hero);
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) enemies.Add(m);
            if (enemies.Count == 0) return;
            var target = enemies.Count == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Count)];
            if (enemies.Count > 1) g.OnRandomHappened(true);
            BarrensShared.ForcedAttack(g, me, target);
        }

        private static void GoldRoadGruntFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            if (dealt > 0) c.Hero.GainArmor(me, dealt);
        }

        private static void PeonFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            var filter = new OfflinePoolFilter(Loader.DatedRules.MatchScope, PoolClassMode.Exact, c.HeroClass, type: CardType.SPELL);
            var spell = BarrensShared.RandomPoolCard(g, c, me, filter, PoolDestination.Hand);
            BarrensShared.AddCardToHand(c, me, spell);
        }

        private static void OasisThrasherFrenzy(Game g, Controller c, Minion me, int dealt) =>
            Generic.DamageCharFunc(me, c.Opponent.Hero, 3, false);

        private static void SunwellInitiateFrenzy(Game g, Controller c, Minion me, int dealt) =>
            me.HasDivineShield = true;

        private static void GruntledPatronFrenzy(Game g, Controller c, Minion me, int dealt) =>
            BarrensShared.SummonId(g, c, me, "BAR_070", me.ZonePosition + 1);

        private static void TaurajoBraveFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            var picked = BarrensShared.PickRandomInteractable(g, c.Opponent.BoardZone.Interactable, 1);
            if (picked.Count > 0) picked[0].Destroy();
        }

        private static void BarrensBlacksmithFrenzy(Game g, Controller c, Minion me, int dealt) =>
            BarrensShared.GiveAll(g, me, c.BoardZone.Interactable.Where(m => m.Id != me.Id), "BAR_073e");

        private static void BlademasterSamuroFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            int dmg = me.AttackDamage;
            if (dmg <= 0) return;
            BarrensShared.DamageWave(me, c.Opponent.BoardZone.Interactable, dmg, false);
        }

        private static void PrimordialProtector(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.DeckZone.Where(p => p is Spell).ToArray();
            if (spells.Length == 0) return;
            int topCost = spells.Max(p => p.Cost);
            var highest = spells.Where(p => p.Cost == topCost).ToArray();
            var pick = highest.Length == 1 ? highest[0] : highest[g.Random.Next(highest.Length)];
            if (highest.Length > 1) g.OnRandomHappened(true);
            var drawn = Generic.Draw(c, pick);
            int summonCost = drawn?.Cost ?? topCost;
            var minionFilter = OfflinePoolFilter.Random(type: CardType.MINION, minCost: summonCost, maxCost: summonCost, scope: Loader.DatedRules.MatchScope);
            var minion = BarrensShared.RandomPoolCard(g, c, s, minionFilter, PoolDestination.Summon);
            BarrensShared.SummonCard(g, c, s, minion);
        }

        private static Card[] DiscoverScorpidSpells(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var filter = OfflinePoolFilter.Discover(type: CardType.SPELL, scope: Loader.DatedRules.MatchScope);
            return BarrensShared.DiscoverPoolOffers(g, c, s, filter, 3, PoolDestination.Hand);
        }

        private static void AddDiscoveredToHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var chosen in stack.Playables.ToArray())
            {
                Generic.RemoveFromZone(c, chosen);
                Generic.AddHandPhase(c, chosen);
            }
            stack.Playables.Clear();
        }

        private static void FarWatchPostTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (drawn != null && drawn.Zone == c.Opponent.HandZone && drawn.Cost < 10)
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), (IPlayable)s, drawn);
        }

        private static void KargalBattlescar(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int posts = g.HistoryFacts.Query.Summons()
                .Count(f => f.ControllerId == c.Id && f.DefinitionKnown && BarrensShared.IsWatchPost(f.Definition.ReadDefinition()));
            for (int i = 0; i < posts && !c.BoardZone.IsFull; i++)
                BarrensShared.SummonId(g, c, s, "BAR_077t");
        }

        private static void VoljinSwap(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion chosen) || chosen.Id == s.Id || chosen.Zone != chosen.Controller.BoardZone || chosen.Untouchable) return;
            var owner = chosen.Controller;
            var handMinions = owner.HandZone.OfType<Minion>().ToArray();
            if (handMinions.Length == 0) return;
            var replacement = handMinions.Length == 1 ? handMinions[0] : handMinions[g.Random.Next(handMinions.Length)];
            if (handMinions.Length > 1) g.OnRandomHappened(true);

            int position = chosen.ZonePosition;
            if (!Generic.RemoveFromZone(owner, replacement)) return;
            if (!Generic.ReturnToHandBlock(owner, chosen))
            {
                Generic.AddHandPhase(owner, replacement);
                return;
            }
            Generic.SummonBlock(g, replacement, position, s);
        }

        private static void SouthseaScoundrelFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.FirstOrDefault();
            stack.Playables.Clear();
            if (chosen == null) return;
            BarrensShared.AddCardToHand(c, s, chosen.Card);
            if (chosen.Zone == chosen.Controller.DeckZone)
                Generic.Draw(chosen.Controller, chosen);
        }

        private static void HordeOperative(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var secret in c.Opponent.SecretZone.Where(x => x.IsSecret).ToList())
                BarrensShared.PutSecretIntoPlay(g, c, s, secret.Card);
        }

        private static void MankrikBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var olgra = Entity.FromCard(c, Cards.FromId("BAR_721t"), new EntityData
            {
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            Generic.ShuffleIntoDeck(c, s, olgra);
        }

        private static void OlgraCastsWhenDrawn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var mankrik = BarrensShared.SummonId(g, c, s, "BAR_721t2");
            if (mankrik != null && mankrik.Zone == c.BoardZone)
                BarrensShared.ForcedAttack(g, mankrik, c.Opponent.Hero);
        }

        private static void KindlingElementalBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enchant = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("BAR_854e"));
            CostRules.AddNextCardRule(c, cardType: CardType.MINION, race: Race.ELEMENTAL, reduction: 1, enchantmentId: enchant.Id);
        }

        private static void SelflessSidekick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var weapons = c.DeckZone.OfType<Weapon>().ToArray();
            if (weapons.Length == 0) return;
            var picked = weapons.Length == 1 ? weapons[0] : weapons[g.Random.Next(weapons.Length)];
            if (weapons.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone(c, picked);
            new WeaponTask(null).Process(g, c, s, null, new TaskStack { Playables = new List<IPlayable> { picked } });
        }
    }
}
