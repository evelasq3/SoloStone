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
    /// Kazakusan (ONY_005) and its verified 28-card Duels treasure pool (tag 2054),
    /// plus Quel'Delar forging and related treasure tokens/enchantments.
    /// </summary>
    internal static class KazakusanCards
    {
        private const int PickPayloadKey = 32952;
        internal const GameTag KazakusanTreasureTag = (GameTag)2054;

        // Verified against facts/violet-hold-2026-09.json (tag 2054 == 1) and OpenHS-Server 0907834.
        internal static readonly string[] TreasurePoolIds =
        {
            "ONY_005ta1", "ONY_005ta2", "ONY_005ta3", "ONY_005ta4", "ONY_005ta5",
            "ONY_005ta6", "ONY_005ta7", "ONY_005ta8", "ONY_005ta9", "ONY_005ta10",
            "ONY_005ta11", "ONY_005ta12", "ONY_005ta13",
            "ONY_005tb1", "ONY_005tb2", "ONY_005tb4", "ONY_005tb5", "ONY_005tb7",
            "ONY_005tb8", "ONY_005tb9", "ONY_005tb12", "ONY_005tb13", "ONY_005tb14",
            "ONY_005tc1", "ONY_005tc2", "ONY_005tc3", "ONY_005tc5", "ONY_005tc6"
        };

        private static int OtherDragonsPlayed(Game g, Controller c, int excludeId)
            => g.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == c.Id && f.EntityId != excludeId && f.DefinitionKnown
                    && f.Definition.ReadDefinition().Type == CardType.MINION
                    && f.Definition.ReadDefinition().IsRace(Race.DRAGON));

        private static Card[] OfferTreasures(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var picked = new HashSet<int>();
            if (s != null)
            {
                foreach (var entry in PayloadRules.Entries(s, PickPayloadKey))
                    picked.Add(entry.Card.AssetId);
            }
            var remaining = TreasurePoolIds
                .Select(TryCard)
                .Where(x => x != null && !picked.Contains(x.AssetId))
                .ToArray();
            return PickDistinct(g, remaining, 3).ToArray();
        }

        private static void RecordTreasurePick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack?.Playables?.FirstOrDefault();
            if (picked == null) return;
            if (s != null) PayloadRules.StoreCard(s, PickPayloadKey, picked.Card, (PayloadPolicy)0);
            Generic.RemoveFromZone(c, picked);
            stack.Playables.Clear();
        }

        private static void FinishKazakusanDeck(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s == null) return;
            var picks = PayloadRules.Entries(s, PickPayloadKey).Select(e => e.Card).ToArray();
            if (picks.Length == 0) return;

            foreach (var old in c.DeckZone.ToArray())
                c.SetasideZone.Add(c.DeckZone.Remove(old));

            foreach (var card in picks)
            {
                for (int i = 0; i < 2; i++)
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, card));
            }
            PayloadRules.Clear(s);
            TryForgeQuelDelar(g, c, s);
        }

        private static void TryForgeQuelDelar(Game g, Controller c, IEntity source)
        {
            var pieces = c.HandZone.Concat(c.DeckZone)
                .Where(p => p.Card.Id == "ONY_005tc5" || p.Card.Id == "ONY_005tc6")
                .ToArray();
            if (!pieces.Any(p => p.Card.Id == "ONY_005tc5") || !pieces.Any(p => p.Card.Id == "ONY_005tc6")) return;
            CastSpellEffect(g, c, source, Cards.FromId("ONY_005tc7t"), randTarget: false);
        }

        private static void ExecuteLocusts(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is ICharacter prey)) return;
            for (int i = 0; i < 7 && !c.BoardZone.IsFull; i++)
            {
                var locust = SummonCard(g, c, "ONY_005tb3t2", s);
                if (locust != null && !prey.IsDead && prey.Zone?.Type == Zone.PLAY)
                {
                    if (prey is Minion m) ForceAttack(g, c, locust, m);
                    else new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, locust, prey);
                }
            }
        }

        private static bool PoweredKazakusan(IPlayable p) => OtherDragonsPlayed(p.Game, p.Controller, p.Id) >= 4;

        private static readonly SelfCondition KazakusanReady = new SelfCondition(PoweredKazakusan);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ONY_005 Kazakusan — Battlecry: If you played 4 other Dragons this game, craft a custom deck of Treasures.
            Register(register, 71684, "ONY_005", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(PoweredKazakusan);
                var decisionSteps = new List<ISimpleTask>
                {
                    new ConditionTask(EntityType.SOURCE, KazakusanReady),
                    new FlagTask(false, StopTask),
                    new CustomTask((g, c, s, t, stack) => PayloadRules.Clear(s))
                };
                for (int i = 0; i < 5; i++)
                {
                    decisionSteps.Add(new DiscoverThenContinueTask(OfferTreasures));
                    decisionSteps.Add(new CustomTask(RecordTreasurePick));
                }
                decisionSteps.Add(new CustomTask(FinishKazakusanDeck));

                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/ONY_005/v1", decisionSteps.ToArray())
                };
            });

            // ------------------------------------------------ Treasures (28 exact tag-2054 cards)
            // ONY_005ta1 Necrotic Poison — Destroy a minion.
            Register(register, 75790, "ONY_005ta1", card => TargetMinion(card, new DestroyTask(EntityType.TARGET)));

            // ONY_005ta2 Mutating Injection — Give a minion +4/+4 and Taunt.
            Register(register, 75791, "ONY_005ta2", card => TargetMinion(card, new AddEnchantmentTask("ONY_005ta2e", EntityType.TARGET)));
            Enchant(register, 75792, "ONY_005ta2e", Effects.Attack_N(4), Effects.Health_N(4), Effects.TauntEff);

            // ONY_005ta3 The Exorcisor — Weapon 3/3. Silence any minion attacked by this weapon.
            Register(register, 75794, "ONY_005ta3", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion attacked)
                                new SilenceTask(EntityType.TARGET).Process(g, c, s, attacked);
                        })
                    }
                });

            // ONY_005ta4 Pure Cold — Deal $8 damage to the enemy hero, and Freeze it.
            Register(register, 75795, "ONY_005ta4", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                DamageCharacter((IPlayable)s, c.Opponent.Hero, 8, spellDamage: true);
                if (!c.Opponent.Hero.IsDead) FreezeTarget(g, c.Opponent.Hero, s);
            })));

            // ONY_005ta5 Bubba — Battlecry: Summon six 1/1 Bloodhounds with Rush to attack an enemy minion.
            Register(register, 75796, "ONY_005ta5", card => TargetedSpell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion prey)) return;
                for (int i = 0; i < 6 && !c.BoardZone.IsFull; i++)
                {
                    var hound = SummonCard(g, c, "ONY_005ta5t", s);
                    if (hound != null) ForceAttack(g, c, hound, prey);
                }
            }), PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            Register(register, 81861, "ONY_005ta5t");

            // ONY_005ta6 Holy Book — Silence and destroy a minion. Summon a 10/10 copy of it.
            Register(register, 75797, "ONY_005ta6", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                var def = m.Card;
                new SilenceTask(EntityType.TARGET).Process(g, c, s, m);
                m.Destroy();
                g.DeathProcessingAndAuraUpdate();
                var copy = SummonCard(g, c, def, s);
                if (copy != null)
                {
                    copy.AttackDamage = 10;
                    copy.BaseHealth = 10;
                    copy.Damage = 0;
                }
            })));

            // ONY_005ta7 Crusty the Crustacean — Battlecry: Destroy a minion. Gain its Attack and Health.
            Register(register, 75798, "ONY_005ta7", card => BattlecryMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion prey) || !(s is Minion me)) return;
                int atk = prey.AttackDamage, hp = prey.Health;
                prey.Destroy();
                GiveEnchant(g, me, me, "ONY_005ta7e", atk, hp);
            })));
            Register(register, 81909, "ONY_005ta7e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } });

            // ONY_005ta8 Looming Presence — Draw 2 cards. Gain 4 Armor.
            Register(register, 75799, "ONY_005ta8", card => Spell(card, ComplexTask.Create(new DrawTask(2), new ArmorTask(4))));

            // ONY_005ta9 Beastly Beauty — Rush. After this attacks a minion and survives, transform this into an 8/8.
            Register(register, 75854, "ONY_005ta9", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion && p is Minion me && !me.IsDead && me.Health > 0),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is Minion me) Generic.ChangeEntityBlock(c, me, Cards.FromId("ONY_005ta9t"), true);
                        })
                    }
                });
            Register(register, 75835, "ONY_005ta9t");

            // ONY_005ta10 Spyglass — Put a copy of a random card in your opponent's hand into yours. It costs (3) less.
            Register(register, 75801, "ONY_005ta10", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (c.Opponent.HandZone.Count == 0 || c.HandZone.IsFull) return;
                var copy = Generic.Copy(c, s, Pick(g, c.Opponent.HandZone.ToArray()), Zone.HAND);
                if (copy != null) Effects.ReduceCost(3).ApplyTo(copy);
            })));

            // ONY_005ta11 Clockwork Assistant — Has +1/+1 for each spell you've cast this game.
            Register(register, 75802, "ONY_005ta11", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new MultiAura(
                        new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => p.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Controller.Id)),
                        new AdaptiveEffect(GameTag.HEALTH, EffectOperator.ADD, p => p.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Controller.Id)))
                };
            });

            // ONY_005ta12 Grimmer Patron — At the end of your turn, summon a copy of this minion.
            Register(register, 75853, "ONY_005ta12", card =>
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new SummonCopyTask(EntityType.SOURCE) } });

            // ONY_005ta13 Puzzle Box — Transform all minions into random ones that cost (3) more.
            Register(register, 75804, "ONY_005ta13", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in AllMinions(c))
                {
                    int targetCost = m.Card.Cost + 3;
                    var pool = DiscoverPool(g, c, s, PoolDestination.Transform, x => x.Type == CardType.MINION && x.Cost == targetCost);
                    if (pool.Length > 0) Generic.ChangeEntityBlock(m.Controller, m, Pick(g, pool), true);
                }
            })));

            // ONY_005tb1 Hyperblaster — Weapon 1/4. Poisonous. Your hero is Immune while attacking.
            Register(register, 75806, "ONY_005tb1", card =>
                card.Power = new Power { Aura = new Aura(AuraType.HERO, "ONY_005tb1e") });
            Enchant(register, 75807, "ONY_005tb1e", new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1));

            // ONY_005tb2 Gnomish Army Knife — Give a minion Rush, Windfury, Divine Shield, Lifesteal, Poisonous, Taunt, and Stealth.
            Register(register, 75816, "ONY_005tb2", card => TargetMinion(card, new AddEnchantmentTask("ONY_005tb2e", EntityType.TARGET)));
            Enchant(register, 81896, "ONY_005tb2e", Effects.Rush, Effects.Windfury,
                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1), Effects.Lifesteal,
                new Effect(GameTag.POISONOUS, EffectOperator.SET, 1), Effects.TauntEff, Effects.StealthEff);

            // ONY_005tb3 LOCUUUUSTS!!! — Twinspell. Choose an enemy. Fill your board with 2/2 Locusts that attack it.
            Register(register, 75817, "ONY_005tb3", card =>
            {
                card.Tags[GameTag.TWINSPELL_COPY] = 75819;
                TargetedSpell(card, new CustomTask(ExecuteLocusts), PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_ENEMY_TARGET);
            });
            Register(register, 75819, "ONY_005tb3t", card =>
                TargetedSpell(card, new CustomTask(ExecuteLocusts), PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_ENEMY_TARGET));
            Register(register, 75820, "ONY_005tb3t2");

            // ONY_005tb4 Wand of Disintegration — Silence and destroy all enemy minions.
            Register(register, 75821, "ONY_005tb4", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in EnemyMinions(c))
                {
                    new SilenceTask(EntityType.TARGET).Process(g, c, s, m);
                    m.Destroy();
                }
            })));

            // ONY_005tb5 Staff of Scales — Summon three 1/1 Snakes with Rush, Poisonous and Reborn.
            Register(register, 75822, "ONY_005tb5", card => Spell(card, new SummonTask("ONY_005tb5t", 3, SummonSide.SPELL)));
            Register(register, 80534, "ONY_005tb5t");

            // ONY_005tb6 Phaoris' Blade — Windfury. After your hero attacks and kills a minion, this gains +2/+1.
            Register(register, 75823, "ONY_005tb6", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is Minion m && (m.IsDead || m.Health <= 0))
                                GiveEnchant(g, s, s, "ONY_005tb6e");
                        })
                    }
                });
            Enchant(register, 81908, "ONY_005tb6e", Effects.Attack_N(2), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1));

            // ONY_005tb610 Zephrys's Lamp — Wish for the perfect card.
            Register(register, 75828, "ONY_005tb610", card =>
                Spell(card, new DecisionSpellTask("wild/ONY_005tb610/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => ZephrysWish.Offers(g, c, s)),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k?.Playables?.FirstOrDefault();
                        if (chosen != null) Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                        k?.Playables?.Clear();
                    }))));

            // ONY_005tb7 Canopic Jars — Give your minions "Deathrattle: Summon a random Legendary minion."
            Register(register, 75824, "ONY_005tb7", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
                GiveAll(g, s, FriendlyMinions(c), "ONY_005tb7e"))));
            Register(register, 75825, "ONY_005tb7e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = DiscoverPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY);
                        if (pool.Length > 0) SummonCard(g, c, Pick(g, pool), s);
                    })
                });

            // ONY_005tb8 Ancient Reflections — Choose a minion. Fill your board with 1/1 copies of it.
            Register(register, 75826, "ONY_005tb8", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                for (int i = 0; i < 7 && !c.BoardZone.IsFull; i++)
                {
                    var copy = SummonCard(g, c, m.Card, s);
                    if (copy == null) break;
                    GiveEnchant(g, s, copy, "ONY_005tb8e");
                }
            })));
            Enchant(register, 81907, "ONY_005tb8e", Effects.SetAttackHealth(1));

            // ONY_005tb9 Banana Split — Give a friendly minion +2/+2. Summon two copies of it.
            Register(register, 75827, "ONY_005tb9", card => TargetedSpell(card, ComplexTask.Create(
                new AddEnchantmentTask("ONY_005tb9e", EntityType.TARGET),
                new SummonCopyTask(EntityType.TARGET),
                new SummonCopyTask(EntityType.TARGET)),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            Enchant(register, 81897, "ONY_005tb9e", Effects.AttackHealth_N(2));

            // ONY_005tb12 Dr. Boom's Boombox — Summon 7 'Boom Bots'.
            Register(register, 75829, "ONY_005tb12", card => Spell(card, new SummonTask("GVG_110t", 7, SummonSide.SPELL)));

            // ONY_005tb13 Wax Rager — Deathrattle: Resummon this minion.
            Register(register, 75830, "ONY_005tb13", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion me) SummonCard(g, c, me.Card, s, Math.Min(me.ZonePosition, c.BoardZone.SlotCount));
                    })
                });

            // ONY_005tb14 Vampiric Fangs — Destroy a minion. Restore its Health to your hero.
            Register(register, 81895, "ONY_005tb14", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                int hp = m.Health;
                m.Destroy();
                if (hp > 0) c.Hero.TakeHeal((IPlayable)s, hp);
            })));

            // ONY_005tc1 Embers of Ragnaros — Shoot three fireballs at random enemies that deal $8 damage each.
            Register(register, 75831, "ONY_005tc1", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var enemies = EnemyCharacters(c);
                    if (enemies.Length == 0) return;
                    DamageCharacter((IPlayable)s, Pick(g, enemies), 8, spellDamage: true);
                }
            })));

            // ONY_005tc2 Book of the Dead — Deal $7 damage to all enemies. Costs (1) less for each minion that's died this game.
            Register(register, 75832, "ONY_005tc2", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Deaths().Count()),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var e in EnemyCharacters(c)) DamageCharacter((IPlayable)s, e, 7, spellDamage: true);
                    })
                };
            });

            // ONY_005tc3 Annoy-o Horn — Fill your board with annoying minions.
            Register(register, 75833, "ONY_005tc3", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                string[] annoying = { "ETC_109", "GVG_085", "BOT_911", "OG_145", "ETC_321" };
                var available = annoying.Select(TryCard).Where(x => x != null).ToArray();
                if (available.Length == 0) return;
                for (int i = 0; i < 7 && !c.BoardZone.IsFull; i++)
                    SummonCard(g, c, Pick(g, available), s);
            })));

            // ONY_005tc4 Flex-plosion — Blow up half your opponent's stuff.
            Register(register, 75834, "ONY_005tc4", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var targets = new List<IEntity>();
                targets.AddRange(EnemyMinions(c));
                if (c.Opponent.Hero.Weapon != null) targets.Add(c.Opponent.Hero.Weapon);
                foreach (var sec in c.Opponent.SecretZone.ToArray()) targets.Add(sec);
                int destroyCount = (targets.Count + 1) / 2;
                foreach (var victim in PickDistinct(g, targets, destroyCount))
                {
                    if (victim is Minion m) m.Destroy();
                    else if (victim is Weapon w) c.Opponent.Hero.Weapon?.Destroy();
                    else if (victim is Spell sec)
                    {
                        c.Opponent.SecretZone.Remove(sec);
                        c.Opponent.GraveyardZone.Add(sec);
                    }
                }
            })));

            // ONY_005tc5 Blade of Quel'Delar — Weapon 2/2.
            Register(register, 82089, "ONY_005tc5");

            // ONY_005tc6 Hilt of Quel'Delar — Give a minion +3/+3.
            Register(register, 82090, "ONY_005tc6", card => TargetMinion(card, new AddEnchantmentTask("ONY_005tc6e", EntityType.TARGET)));
            Enchant(register, 82095, "ONY_005tc6e", Effects.AttackHealth_N(3));

            // ONY_005tc7 Quel'Delar — Weapon 4/4. After your hero attacks, deal 4 damage to all enemies.
            Register(register, 82091, "ONY_005tc7", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            foreach (var e in EnemyCharacters(c)) DamageCharacter((IPlayable)s, e, 4);
                        })
                    }
                });

            // ONY_005tc7t Forging Quel'Delar — Removes Blade/Hilt from hand+deck and shuffles 2 Quel'Delars into deck.
            Register(register, 82098, "ONY_005tc7t", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var pieces = c.HandZone.Concat(c.DeckZone)
                    .Where(p => p.Card.Id == "ONY_005tc5" || p.Card.Id == "ONY_005tc6")
                    .ToArray();
                foreach (var p in pieces)
                {
                    if (Generic.RemoveFromZone(c, p))
                        c.SetasideZone.Add(p);
                }
                for (int i = 0; i < 2; i++)
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId("ONY_005tc7")));
            })));
        }
    }
}
