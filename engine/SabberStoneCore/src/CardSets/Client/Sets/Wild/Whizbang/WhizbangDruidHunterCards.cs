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
using static SabberStoneCore.CardSets.Client.Sets.Wild.WhizbangKit;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WhizbangDruidHunterCards
    {
        private static bool HasTenMana(IPlayable card) => card.Controller.BaseMana >= 10;
        private static bool ControllerHasSpellDamage(IPlayable card) => HasSpellDamage(card.Controller);

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // ========================== DRUID (13) ==========================

            // [MIS_300] Snuggle Teddy + Gigantic (MIS_300t)
            R(r, 108615, "MIS_300");
            R(r, 108616, "MIS_300t");

            // [MIS_301] Overgrown Beanstalk + Treant (MIS_301t)
            R(r, 108617, "MIS_301", card => Power(card, (g, c, s, t, k) =>
            {
                SummonCard(g, c, Cards.FromId("MIS_301t"), s);
                int treants = c.BoardZone.CountInteractable(IsTreant);
                for (int i = 0; i < treants; i++) Generic.Draw(c);
            }));
            R(r, 108618, "MIS_301t");

            // [MIS_712] Toyrantus
            R(r, 105582, "MIS_712", card =>
            {
                card.PoweredUpWhen(HasTenMana);
                Power(card, (g, c, s, t, k) =>
                {
                    if (c.BaseMana >= 10) Buff(g, s, s, "MIS_712e");
                });
            });
            R(r, 114221, "MIS_712e", card => Enchant(card, Effects.AttackHealth_N(7)));

            // [TOY_800] Sparkling Phial
            R(r, 104575, "TOY_800", card =>
            {
                Target(card, minion: false);
                Power(card, (g, c, s, t, k) =>
                {
                    int amount = SpellDamageRules.Amount(s as IPlayable, 2);
                    if (t is ICharacter ch) ch.TakeDamage(s as IPlayable, amount);
                    if (amount > 0)
                    {
                        var actor = Enchantment.GetInstance(c, s as IPlayable, c, Cards.FromId("TOY_800e1"));
                        CostRules.AddNextCardRule(c, reduction: amount, expiryTurn: g.Turn, enchantmentId: actor.Id);
                    }
                });
            });
            R(r, 112880, "TOY_800e1", card => OneTurnEnchant(card));

            // [TOY_801] Chia Drake + Mini (TOY_801t) + Choose One branches
            R(r, 104583, "TOY_801", card =>
            {
                card.Power = new Power();
                ChooseOneOptions.Overrides["TOY_801"] = new[] { "TOY_801b", "TOY_801a" };
            });
            R(r, 104590, "TOY_801t", card =>
            {
                card.Power = new Power();
                ChooseOneOptions.Overrides["TOY_801t"] = new[] { "TOY_801b", "TOY_801a" };
            });
            R(r, 104585, "TOY_801a", card => Power(card, (g, c, s, t, k) => DrawWhere(g, c, p => p is Spell)));
            R(r, 104586, "TOY_801b", card => Power(card, new AddEnchantmentTask("TOY_801e", EntityType.SOURCE)));
            R(r, 105312, "TOY_801e", card => Enchant(card, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)));

            // [TOY_802] Wind-Up Sapling
            R(r, 104594, "TOY_802", card =>
            {
                CombatRules.RegisterTradeUpgrade(card);
                Power(card, (g, c, s, t, k) =>
                {
                    int refresh = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    c.UsedMana = Math.Max(0, c.UsedMana - refresh);
                });
            });

            // [TOY_803] Jade Display
            R(r, 104598, "TOY_803", card => Death(card, (g, c, s, t, k) =>
            {
                Buff(g, s, c, "TOY_803e");
                for (int i = 0; i < 2; i++) ShuffleNew(c, s, Cards.FromId("TOY_803"));
            }));
            R(r, 111518, "TOY_803e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND_AND_BOARD, "TOY_803e2")
                {
                    Condition = new SelfCondition(p => p.Card.IsSameCardAs(Cards.FromId("TOY_803")))
                }
            });
            R(r, 111519, "TOY_803e2", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [TOY_804] Woodland Wonders + Grove Beetle (TOY_804t)
            R(r, 104615, "TOY_804", card =>
            {
                card.PoweredUpWhen(ControllerHasSpellDamage);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => HasSpellDamage(p.Controller) ? 3 : 0),
                    PowerTask = new SummonTask("TOY_804t", 2)
                };
            });
            R(r, 104616, "TOY_804t");

            // [TOY_805] Ensmallen
            R(r, 104617, "TOY_805", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.DeckZone.OfType<Minion>().ToArray())
                {
                    Buff(g, s, m, "TOY_805e");
                    if (m.AttackDamage > 0) Buff(g, s, m, "TOY_805e2");
                }
            }));
            R(r, 113320, "TOY_805e", card => Enchant(card, Effects.ReduceCost(1)));
            R(r, 107081, "TOY_805e2", card => Enchant(card, Effects.Attack_N(-1)));

            // [TOY_806] Sky Mother Aviana
            R(r, 104618, "TOY_806", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Other,
                    x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY).ToArray();
                for (int i = 0; i < 10 && !c.DeckZone.IsFull; i++)
                    ShuffleNew(c, s, Pick(g, pool), "TOY_806e");
            }));
            R(r, 112849, "TOY_806e", card => Enchant(card, Effects.SetCost(1)));

            // [TOY_807] Owlonius (Spell Damage +1 + double bonus from Spell Damage via SpellDamageRules)
            R(r, 104619, "TOY_807", card => card.Tags[SpellDamageRules.DoubleSpellDamageBonus] = 1);

            // [TOY_850] Magical Dollhouse (Location)
            R(r, 104596, "TOY_850", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new AddEnchantmentTask("TOY_850e", EntityType.CONTROLLER)
                }
            });
            R(r, 105197, "TOY_850e", card => OneTurnEnchant(card, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)));

            // [TOY_851] Bottomless Toy Chest
            R(r, 104665, "TOY_851", card =>
            {
                card.PoweredUpWhen(ControllerHasSpellDamage);
                Power(card, new DecisionSpellTask("wild/TOY_851/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw, markDiscover: true),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var drawn = k.Playables?.LastOrDefault();
                        if (drawn != null && drawn.Zone == c.HandZone && HasSpellDamage(c) && !c.HandZone.IsFull)
                            Generic.Copy(c, s, drawn, Zone.HAND);
                    })));
            });

            // ========================== HUNTER (13) ==========================

            // [MIS_104] Wilderness Pack
            R(r, 105521, "MIS_104", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x.IsRace(Race.BEAST)).ToArray();
                for (int i = 0; i < 5; i++) GiveTempCard(c, s, Pick(g, pool));
            }));

            // [MIS_105] Bargain Bin (Secret)
            R(r, 105564, "MIS_105", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p is Minion || p is Spell || p is Weapon),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                    {
                        var played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (!(played is Minion)) DrawWhere(g, c, p => p is Minion);
                        if (!(played is Spell)) DrawWhere(g, c, p => p is Spell);
                        if (!(played is Weapon)) DrawWhere(g, c, p => p is Weapon);
                    }))
                }
            });

            // [MIS_914] Product 9
            R(r, 105260, "MIS_914", card => Power(card, (g, c, s, t, k) =>
            {
                var triggered = c.GraveyardZone
                    .Where(p => p is Spell && p.Card.IsSecret && p[GameTag.REVEALED] == 1)
                    .Select(p => p.Card)
                    .GroupBy(x => x.Identity)
                    .Select(grp => grp.First())
                    .ToArray();
                foreach (var secCard in triggered)
                {
                    if (c.SecretZone.IsFull || c.SecretZone.Any(up => up.Card.IsSameCardAs(secCard))) continue;
                    var sec = (Spell)Entity.FromCard(c, secCard, new EntityData { [GameTag.CREATOR] = s.Id });
                    Generic.CastSpell(c, g, sec, null, 0);
                }
            }));

            // [TOY_350] Painted Canvasaur
            R(r, 103143, "TOY_350", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var beast in c.BoardZone.Interactable.Where(m => m.Id != s.Id && Alive(m) && m.IsRace(Race.BEAST)).ToArray())
                    BonusEffects.GiveRandom(beast, s as IPlayable, 1);
            }));

            // [TOY_351] Mystery Egg + Mini (TOY_351t)
            void ConfigMysteryEgg(Card card) => Death(card, (g, c, s, t, k) =>
            {
                var beast = Pick(g, c.DeckZone.Where(IsBeastCard));
                if (beast == null || c.HandZone.IsFull) return;
                var copy = Generic.Copy(c, s, beast, Zone.HAND);
                if (copy != null && copy.Zone == c.HandZone) Buff(g, s, copy, "TOY_351e1");
            });
            R(r, 103144, "TOY_351", ConfigMysteryEgg);
            R(r, 103163, "TOY_351t", ConfigMysteryEgg);
            R(r, 109160, "TOY_351e1", card => Enchant(card, Effects.ReduceCost(3)));

            // [TOY_352] Fetch!
            R(r, 103146, "TOY_352", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, p => p is Minion);
                if (drawn != null && drawn.Card.IsRace(Race.BEAST))
                    DrawWhere(g, c, p => p is Spell);
            }));

            // [TOY_353] Patchwork Pals
            R(r, 103153, "TOY_353", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var id in new[] { "NEW1_034", "NEW1_032", "NEW1_033" })
                {
                    var got = GiveCard(c, s, Cards.FromId(id));
                    if (got != null && got.Zone == c.HandZone) Buff(g, s, got, "TOY_353e");
                }
            }));
            R(r, 103651, "TOY_353e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TOY_354] R.C. Rampage
            R(r, 103154, "TOY_354", card => Power(card, (g, c, s, t, k) =>
            {
                var hounds = new List<Minion>();
                for (int i = 0; i < 6; i++)
                {
                    var h = SummonCard(g, c, Cards.FromId("TOY_358t"), s);
                    if (h != null) hounds.Add(h);
                }
                int overflow = 6 - hounds.Count;
                if (overflow > 0)
                    foreach (var h in hounds)
                        for (int i = 0; i < overflow; i++) Buff(g, s, h, "TOY_354e");
            }));
            R(r, 113215, "TOY_354e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [TOY_355] Hemet, Foam Marksman
            R(r, 103156, "TOY_355", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = SelfCondition.IsRace(Race.BEAST),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var pool = PastCards(g, c, x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY && x.IsRace(Race.BEAST)).ToArray();
                        var got = GiveCard(c, s, Pick(g, pool));
                        if (got != null && got.Zone == c.HandZone) Buff(g, s, got, "TOY_355e2");
                    })
                }
            });
            R(r, 106704, "TOY_355e2", card => Enchant(card, Effects.ReduceCost(2)));

            // [TOY_356] Toyrannosaurus
            R(r, 103162, "TOY_356", card => Death(card, (g, c, s, t, k) => DamageRandomEnemy(g, c, s, 7)));

            // [TOY_357] King Plush
            R(r, 103166, "TOY_357", card => Power(card, (g, c, s, t, k) =>
            {
                if (!(s is Minion king)) return;
                foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => m.Id != king.Id && Alive(m) && m.AttackDamage < king.AttackDamage).ToArray())
                    new MoveToDeck(EntityType.TARGET).Process(g, m.Controller, s, m);
            }));

            // [TOY_358] Remote Control + R.C. Hound (TOY_358t)
            R(r, 103167, "TOY_358", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) => SummonCard(g, c, Cards.FromId("TOY_358t"), s))
                }
            });
            R(r, 103168, "TOY_358t");

            // [TOY_359] Jungle Gym (Location)
            R(r, 103186, "TOY_359", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        int shots = 1 + c.BoardZone.CountInteractable(m => m.IsRace(Race.BEAST));
                        for (int i = 0; i < shots; i++) DamageRandomEnemy(g, c, s, 1);
                    })
                }
            });
        }
    }
}
