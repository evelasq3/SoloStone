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

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class SunkenCity
    {
        // Called from PlayCard.cs after OnPlayTrigger so Blademaster Okani can counter played minions cleanly.
        internal static bool TryCounterPlayedMinion(Controller c, Minion minion, out Minion okani)
        {
            okani = c.Opponent.BoardZone.Interactable.FirstOrDefault(m =>
                m.Card.Id == "TSC_032" && !m.IsSilenced && !m.IsDead && m[OkaniCounterChoiceTag] == 1);
            if (okani == null) return false;
            okani[OkaniCounterChoiceTag] = 0;
            foreach (var e in okani.AppliedEnchantments?.Where(x => x.Card.Id == "TSC_032e3").ToList() ?? new List<Enchantment>())
                e.Remove();
            return true;
        }

        private static bool ControlsMech(IPlayable p) =>
            p.Controller.BoardZone.AnyInteractable(m => IsRace(m, Race.MECHANICAL));

        private static void NeutralCards(Action<int, string, Action<Card>> r)
        {
            // [TSC_001] Naval Mine (2) 0/2 — Deathrattle: Deal 4 damage to the enemy hero.
            R(r, 71688, "TSC_001", card => Death(card, Dmg(4, EntityType.OP_HERO)));

            // [TSC_002] Pufferfist (3) 3/4 — After your hero attacks, deal 1 damage to all enemies.
            R(r, 71690, "TSC_002", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) => DamageAll(s, Enemies(c), 1, false))));

            // [TSC_007] Gangplank Diver (5) 6/4 — Dormant for 1 turn. Rush. Immune while attacking.
            R(r, 71695, "TSC_007", card =>
            {
                ConfigureDormantDiver(card, 1);
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.ATTACK)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask((g, c, s, t, k) => { if (s is Minion me) me.IsImmune = true; })
                        },
                        new Trigger(TriggerType.AFTER_ATTACK)
                        {
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask((g, c, s, t, k) => { if (s is Minion me) me.IsImmune = false; })
                        })
                };
            });

            // [TSC_013] Slimescale Diver (3) 2/4 — Dormant for 1 turn. Rush, Poisonous.
            R(r, 71729, "TSC_013", card => ConfigureDormantDiver(card, 1));

            // [TSC_017] Baba Naga (4) 4/4 — Battlecry: If you've cast a spell while holding this, deal 3 damage.
            R(r, 71701, "TSC_017", card =>
            {
                card.ConsumesHistory = true;
                Target(card, optional: true);
                card.PoweredUpWhen(CastSpellWhileHolding);
                PoweredAim.Register(card, whilePowered: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (CastSpellWhileHolding((IPlayable)s) && t is ICharacter ch)
                        Generic.DamageCharFunc((IPlayable)s, ch, 3, false);
                }));
            });

            // [TSC_020] Barbaric Sorceress (6) 3/7 Taunt — Battlecry: Swap the Cost of a random spell in each player's hand.
            R(r, 71705, "TSC_020", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var a = Pick(g, c.HandZone.Where(p => p is Spell));
                var b = Pick(g, c.Opponent.HandZone.Where(p => p is Spell));
                if (a == null || b == null) return;
                int ca = a.Cost, cb = b.Cost;
                Buff(g, s, a, "TSC_020e2", cb);
                Effects.SetCost(cb).ApplyTo(a);
                Buff(g, s, b, "TSC_020e2", ca);
                Effects.SetCost(ca).ApplyTo(b);
            })));
            R(r, 73789, "TSC_020e");
            R(r, 78379, "TSC_020e2");

            // [TSC_032] Blademaster Okani (4) 2/6 — Battlecry: Secretly choose to Counter the next minion or spell your opponent plays while this is alive.
            R(r, 72007, "TSC_032", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TSC_032/v1",
                        new DiscoverThenContinueTask((g, c, s, k) => new[] { Cards.FromId("TSC_032t"), Cards.FromId("TSC_032t2") }),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var offer = k.Playables?.LastOrDefault();
                            if (offer == null || !(s is Minion me) || !Alive(me)) return;
                            int choice = offer.Card.Id == "TSC_032t" ? 1 : 2;
                            me[OkaniCounterChoiceTag] = choice;
                            Buff(g, s, me, "TSC_032e3", choice);
                        })),
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is Minion me) || !Alive(me) || me.IsSilenced || me[OkaniCounterChoiceTag] != 2) return;
                            if (!(t is Spell sp)) return;
                            sp.IsCountered = true;
                            me[OkaniCounterChoiceTag] = 0;
                            foreach (var e in me.AppliedEnchantments?.Where(x => x.Card.Id == "TSC_032e3").ToList() ?? new List<Enchantment>())
                                e.Remove();
                        })
                    }
                };
            });
            R(r, 72001, "TSC_032t");
            R(r, 72003, "TSC_032t2");
            R(r, 85926, "TSC_032e3");

            // [TSC_034] Gorloc Ravager (5) 4/3 — Battlecry: Draw 3 Murlocs.
            R(r, 72021, "TSC_034", card => Power(card, new CustomTask((g, c, s, t, k) =>
                DrawWhere(g, c, p => IsRace(p, Race.MURLOC), 3))));

            // [TSC_052] School Teacher (4) 5/4 — Battlecry: Add a 1/1 Nagaling to your hand. Discover a spell that costs (3) or less to teach it.
            R(r, 72598, "TSC_052", card => Power(card, new DecisionBattlecryTask("client/TSC_052/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    PickMany(g, RandomPool(g, c, s, x => x.Type == CardType.SPELL && x.Cost <= 3), 3).ToArray()),
                new CustomTask((g, c, s, t, k) =>
                {
                    var offer = k.Playables?.LastOrDefault();
                    if (offer == null || c.HandZone.IsFull) return;
                    var nagaling = Give(c, s, Cards.FromId("TSC_052t"));
                    if (nagaling != null) PayloadRules.StoreCard(nagaling, 1, offer.Card);
                }))));
            R(r, 72597, "TSC_052t", card => TaughtSpellRules.ConfigureBattlecry(card, chooseMode: true));

            // [TSC_053] Rainbow Glowscale (2) 2/3 — Spell Damage +1 (tag on card).
            R(r, 72648, "TSC_053");

            // [TSC_064] Slithering Deathscale (7) 5/9 — Battlecry: If you've cast 3 spells while holding this, deal 3 damage to all enemies.
            R(r, 73792, "TSC_064", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (Cast3SpellsWhileHolding((IPlayable)s)) DamageAll(s, Enemies(c), 3, false);
                }));
            });

            // [TSC_065] Helmet Hermit (1) 4/3 — Can't attack (tag on card).
            R(r, 73799, "TSC_065");

            // [TSC_067] Ambassador Faelin (4) 4/5 — Battlecry: Put 3 Colossal minions on the bottom of your deck.
            R(r, 74907, "TSC_067", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var col in PickMany(g, ColossalPool(g, c, s), 3))
                    PutOnBottom(c, s, col);
            })));

            // [TSC_069] Amalgam of the Deep (2) 2/3 — Battlecry: Choose a friendly minion. Discover a minion of the same minion type.
            R(r, 73906, "TSC_069", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0,
                    [PlayReq.REQ_TARGET_WITH_RACE] = (int)Race.ALL
                });
                Power(card, new DecisionBattlecryTask("client/TSC_069/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        var chosen = g.IdEntityDic.TryGetValue(((IPlayable)s).CardTarget, out var te) ? te as Minion : null;
                        if (chosen == null) return Array.Empty<Card>();
                        return PickMany(g, RandomPool(g, c, s, x =>
                            x.Type == CardType.MINION && chosen.Card.Races.Any(race => x.IsRace(race))), 3).ToArray();
                    }),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var offer = k.Playables?.LastOrDefault();
                        if (offer != null && !c.HandZone.IsFull) Give(c, s, offer.Card);
                    })));
            });

            // [TSC_632] Click-Clocker (1) 1/2 Divine Shield — Battlecry: Give a random Mech in your hand +1/+1.
            R(r, 72417, "TSC_632", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var mech = Pick(g, c.HandZone.Where(p => IsRace(p, Race.MECHANICAL)));
                if (mech != null) Buff(g, s, mech, "TSC_632e");
            })));
            R(r, 80796, "TSC_632e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_638] Piranha Swarmer (1) 1/1 Rush — After you summon a Piranha Swarmer, gain +1 Attack.
            void ConfigureSwarmer(Card card) => Triggered(card, TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && m.Card.Id.StartsWith("TSC_638", StringComparison.Ordinal))
                        Buff(g, s, (IPlayable)s, "TSC_638e");
                }));
            R(r, 72509, "TSC_638", ConfigureSwarmer);
            R(r, 80169, "TSC_638t", ConfigureSwarmer);
            R(r, 80170, "TSC_638t2", ConfigureSwarmer);
            R(r, 80171, "TSC_638t3", ConfigureSwarmer);
            R(r, 80172, "TSC_638t4", ConfigureSwarmer);
            R(r, 72552, "TSC_638e", card => Enchant(card, Effects.Attack_N(1)));

            // [TSC_640] Reefwalker (3) 2/2 — Battlecry and Deathrattle: Summon a 1/1 Piranha Swarmer.
            R(r, 72586, "TSC_640", card => card.Power = new Power
            {
                PowerTask = new SummonTask("TSC_638", SummonSide.DEFAULT),
                DeathrattleTask = new SummonTask("TSC_638", SummonSide.DEATHRATTLE)
            });

            // [TSC_641] Queen Azshara (5) 5/5 — Battlecry: If you've cast 3 spells while holding this, choose an Ancient Relic.
            R(r, 72923, "TSC_641", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                Power(card, new DecisionBattlecryTask("client/TSC_641/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        Cast3SpellsWhileHolding((IPlayable)s)
                            ? new[] { Cards.FromId("TSC_641ta"), Cards.FromId("TSC_641tb"), Cards.FromId("TSC_641tc"), Cards.FromId("TSC_641td") }
                            : Array.Empty<Card>()),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var offer = k.Playables?.LastOrDefault();
                        if (offer != null && !c.HandZone.IsFull) Give(c, s, offer.Card);
                    })));
            });
            R(r, 73732, "TSC_641ta", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is IPlayable ring) || ring.Zone != c.HandZone) return;
                    var sp = (g.CurrentEventData?.EventSource ?? t) as Spell;
                    if (sp == null || sp.Id == ring.Id) return;
                    var replaced = Generic.ChangeEntityBlock(c, ring, sp.Card, true);
                    if (replaced != null)
                    {
                        Effects.SetCost(1).ApplyTo(replaced);
                        if (replaced.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_641tae") != true)
                            Buff(g, replaced, replaced, "TSC_641tae");
                    }
                }),
                activation: TriggerActivation.HAND));
            R(r, 73803, "TSC_641tae", card =>
            {
                Generic.DeclareShiftPreservedHandEnchantment(card);
                Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Enchantment ench) || !(ench.Target is IPlayable ring)) return;
                        if (ring.Zone != c.HandZone) { ench.Remove(); return; }
                        var sp = (g.CurrentEventData?.EventSource ?? t) as Spell;
                        if (sp == null || sp.Id == ring.Id) return;
                        var replaced = Generic.ChangeEntityBlock(c, ring, sp.Card, true);
                        if (replaced != null) Effects.SetCost(1).ApplyTo(replaced);
                    }));
            });
            R(r, 73734, "TSC_641tb", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var given = Give(c, s, Pick(g, ColossalPool(g, c, s)));
                if (given != null) Effects.SetCost(1).ApplyTo(given);
            })));
            R(r, 73735, "TSC_641tc", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Weapon w) || w != c.Hero.Weapon) return;
                    Generic.DamageCharFunc(w, c.Opponent.Hero, 2, false);
                    w.Durability -= 1;
                    if (w.Durability <= 0) w.Destroy();
                })));
            R(r, 73736, "TSC_641td", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomPool(g, c, s, x => x.Type == CardType.SPELL);
                for (int i = 0; i < 5 && !c.DeckZone.IsFull; i++)
                {
                    var pick = Pick(g, pool);
                    if (pick == null) break;
                    var e = Entity.FromCard(c, pick, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Effects.SetCost(1).ApplyTo(e);
                    c.DeckZone.AddAtRandomPosition(e);
                }
                Generic.Draw(c);
                Generic.Draw(c);
            })));

            // [TSC_645] Stormcoil Mothership (6) 6/4 Rush — Deathrattle: Summon two random Mechs that cost (3) or less.
            R(r, 72931, "TSC_645", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomPool(g, c, s, x => x.Type == CardType.MINION && IsRaceCard(x, Race.MECHANICAL) && x.Cost <= 3);
                for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                {
                    var pick = Pick(g, pool);
                    if (pick != null) SummonCard(g, c, s, pick.Id);
                }
            })));

            // [TSC_646] Seascout Operator (3) 2/4 — Battlecry: If you control a Mech, summon two 2/1 Mechafish.
            R(r, 72932, "TSC_646", card =>
            {
                card.PoweredUpWhen(ControlsMech);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!FriendlyMinions(c).Any(m => m.Id != s.Id && IsRace(m, Race.MECHANICAL))) return;
                    for (int i = 0; i < 2; i++) SummonCard(g, c, s, "TSC_646t");
                }));
            });
            R(r, 72934, "TSC_646t");

            // [TSC_647] Pelican Diver (1) 4/1 — Dormant for 1 turn. Rush.
            R(r, 72938, "TSC_647", card => ConfigureDormantDiver(card, 1));
            R(r, 73788, "TSC_647e");

            // [TSC_649] Ini Stormcoil (5) 4/4 — Battlecry: Choose a friendly Mech. Summon a copy of it with Rush, Windfury, and Divine Shield.
            R(r, 73068, "TSC_649", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0,
                    [PlayReq.REQ_TARGET_WITH_RACE] = (int)Race.MECHANICAL
                });
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m) || c.BoardZone.IsFull) return;
                    var copy = (Minion)Generic.Copy(c, s, m, Zone.PLAY, zonePosition: m.ZonePosition + 1);
                    if (copy != null) Buff(g, s, copy, "TSC_649e2");
                }));
            });
            R(r, 89289, "TSC_649e2", card => Enchant(card,
                Keyword(GameTag.RUSH),
                Keyword(GameTag.WINDFURY),
                Keyword(GameTag.DIVINE_SHIELD)));

            // [TSC_823] Murkwater Scribe (2) 2/3 — Battlecry: The next spell you play costs (1) less.
            R(r, 71917, "TSC_823", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                CostRules.AddNextCardRule(c, cardType: CardType.SPELL, reduction: 1);
                Buff(g, s, c, "TSC_823e");
            })));
            R(r, 71918, "TSC_823e");

            // [TSC_826] Crushclaw Enforcer (3) 3/4 — Battlecry: If you've cast a spell while holding this, draw a Naga.
            R(r, 71940, "TSC_826", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastSpellWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (CastSpellWhileHolding((IPlayable)s))
                        DrawWhere(g, c, p => p is Minion && IsRace(p, Race.NAGA));
                }));
            });

            // [TSC_827] Vicious Slitherspear (1) 1/3 — After you cast a spell, gain +1 Attack until your next turn.
            R(r, 71944, "TSC_827", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) => Buff(g, s, (IPlayable)s, "TSC_827e"))
                    },
                    new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Minion me)
                                RemoveTemporaryAttackBuffs(me, "TSC_827e");
                        })
                    })
            });
            R(r, 75175, "TSC_827e", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Enchant = new Enchant(Effects.Attack_N(1))
            });

            // [TSC_829] Naga Giant (20) 8/8 — Costs (1) less for each Mana you've spent on spells this game.
            R(r, 71949, "TSC_829", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => ManaSpentOnSpellsThisGame(p.Controller)) };
            });

            // [TSC_909] Tuskarrrr Trawler (2) 2/3 — Battlecry: Dredge.
            R(r, 72105, "TSC_909", card => Power(card, DredgeBattlecry("client/TSC_909/v1", null)));

            // [TSC_911] Excavation Specialist (4) 3/4 — Battlecry: Dredge. Reduce its Cost by (1).
            R(r, 72109, "TSC_911", card => Power(card, DredgeBattlecry("client/TSC_911/v1", (g, c, s, chosen) =>
                Effects.ReduceCost(1).ApplyTo(chosen))));

            // [TSC_919] Azsharan Sentinel (5) 5/6 Taunt — Deathrattle: Put a 'Sunken Sentinel' on the bottom of your deck.
            R(r, 72212, "TSC_919", card => Death(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_919t")))));
            R(r, 72213, "TSC_919t");

            // [TSC_926] Smothering Starfish (3) 2/4 — Battlecry: Silence ALL other minions.
            R(r, 72333, "TSC_926", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in AllMinions(c).Where(m => m.Id != s.Id).ToArray()) m.Silence();
            })));

            // [TSC_928] Security Automaton (2) 1/3 — After you summon a Mech, gain +1/+1.
            R(r, 72338, "TSC_928", card => Triggered(card, TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF,
                new CustomTask((g, c, s, t, k) => Buff(g, s, (IPlayable)s, "TSC_928e")),
                condition: new SelfCondition(p => IsRace(p, Race.MECHANICAL))));
            R(r, 72887, "TSC_928e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_935] Selfish Shellfish (4) 7/7 — Deathrattle: Your opponent draws 2 cards.
            R(r, 72504, "TSC_935", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                Generic.Draw(c.Opponent);
                Generic.Draw(c.Opponent);
            })));

            // [TSC_938] Treasure Guard (3) 1/5 Taunt — Deathrattle: Draw a card.
            R(r, 72583, "TSC_938", card => Death(card, new DrawTask()));

            // [TSC_960] Twin-fin Fin Twin (3) 2/1 Rush — Battlecry: Summon a copy of this.
            R(r, 74652, "TSC_960", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                if (s is Minion me && !c.BoardZone.IsFull)
                    Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
            })));
        }
    }
}
