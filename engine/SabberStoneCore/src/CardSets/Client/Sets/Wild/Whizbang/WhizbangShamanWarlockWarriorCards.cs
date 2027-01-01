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
using static SabberStoneCore.CardSets.Client.Sets.Wild.WhizbangKit;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WhizbangShamanWarlockWarriorCards
    {
        private const int SlimeSpellKey = 103125;

        private static void OnLabPatronArmorGained(Game g, Controller c, Minion patron, int amount)
        {
            if (patron[CombatRules.ScratchTag1] == g.Turn || c.BoardZone.IsFull) return;
            patron[CombatRules.ScratchTag1] = g.Turn;
            SummonCard(g, c, patron.Card, patron);
        }

        private static bool NoArmor(IPlayable card) => card.Controller.Hero.Armor == 0;

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // ========================== SHAMAN (13) ==========================

            // [MIS_306] Rocket Hopper (Rush, Overload: 4)
            R(r, 108624, "MIS_306", card => { card.Overload = 4; card.Tags[GameTag.OVERLOAD] = 4; });

            // [MIS_307] Murloc Growfin + Gigantic (MIS_307t1) + Molded Tinyfin (MIS_307t)
            void ConfigMurlocGrowfin(Card card) => Power(card, (g, c, s, t, k) =>
            {
                if (!(s is Minion me) || c.BoardZone.IsFull) return;
                var tinyfin = (Minion)Entity.FromCard(c, Cards.FromId("MIS_307t"), new EntityData
                {
                    [GameTag.CREATOR] = me.Id,
                    [GameTag.DISPLAYED_CREATOR] = me.Id
                });
                tinyfin.AttackDamage = me.AttackDamage;
                tinyfin.BaseHealth = Math.Max(1, me.Health);
                Generic.SummonBlock(g, tinyfin, -1, me);
            });
            R(r, 108625, "MIS_307", ConfigMurlocGrowfin);
            R(r, 108627, "MIS_307t1", ConfigMurlocGrowfin);
            R(r, 108626, "MIS_307t");

            // [MIS_701] Wave of Nostalgia
            R(r, 105500, "MIS_701", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = PastCards(g, c, x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY).ToArray();
                if (pool.Length == 0) return;
                foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(Alive).ToArray())
                    Generic.TransformBlock(m.Controller, Pick(g, pool), m);
            }));

            // [TOY_046] Incredible Value
            R(r, 102463, "TOY_046", card => Power(card, new DecisionSpellTask("wild/TOY_046/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand,
                        x => x.Type == CardType.MINION && x.Cost == 4)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var got = ClaimChosenToHand(c, k);
                    if (got != null) Buff(g, s, got, "TOY_046e");
                }))));
            R(r, 111669, "TOY_046e", card => Enchant(card, Effects.SetAttack(7), Effects.SetMaxHealth(7)));

            // [TOY_500] Baking Soda Volcano
            R(r, 103079, "TOY_500", card => Power(card, (g, c, s, t, k) =>
            {
                int hits = SpellDamageRules.Amount(s as IPlayable, 10);
                for (int i = 0; i < hits; i++)
                {
                    var targets = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(Alive).ToArray();
                    var victim = Pick(g, targets);
                    if (victim == null) break;
                    victim.TakeDamage(s as IPlayable, 1);
                }
            }));

            // [TOY_501] Shudderblock + Mini (TOY_501t) + Ready for Action (TOY_501e)
            // REAL implementation: empowers next Battlecry to trigger 3 times, CANNOT damage enemy hero across all 3 triggers.
            void ConfigShudderblock(Card card) => Power(card, (g, c, s, t, k) =>
                ShudderblockRules.Grant(g, c, s as IPlayable, Cards.FromId("TOY_501e")));
            R(r, 103080, "TOY_501", ConfigShudderblock);
            R(r, 108516, "TOY_501t", ConfigShudderblock);
            R(r, 108517, "TOY_501e", card =>
            {
                card.Tags[ShudderblockRules.ReadyTag] = 1;
                card.Power = new Power { Enchant = new Enchant(), RetainEnchantmentActor = true };
            });

            // [TOY_503] Shining Sentinel
            R(r, 103119, "TOY_503", card => Power(card, (g, c, s, t, k) =>
            {
                if (s is Minion me && !c.BoardZone.IsFull) Generic.Copy(c, s, me, Zone.PLAY);
            }));

            // [TOY_504] Hagatha the Fabled + Fairy Tale Slime (TOY_504t)
            R(r, 103124, "TOY_504", card => Power(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var spell = DrawWhere(g, c, p => p is Spell && p.Cost >= 5);
                    if (spell == null || spell.Zone != c.HandZone) continue;
                    int cost = Math.Max(1, spell.Cost);
                    var spellCard = spell.Card;
                    if (!(Generic.ChangeEntityBlock(c, spell, Cards.FromId("TOY_504t"), true) is Minion slime)) continue;
                    var stored = PayloadRules.StoreCard(slime, SlimeSpellKey, spellCard, PayloadPolicy.Copy | PayloadPolicy.ShowOwner);
                    slime[GameTag.TAG_SCRIPT_DATA_NUM_1] = stored.Id;
                    slime.AttackDamage = cost;
                    slime.BaseHealth = cost;
                    slime.Cost = cost;
                }
            }));
            R(r, 103125, "TOY_504t", card => Power(card, (g, c, s, t, k) =>
            {
                var stored = PayloadRules.Entries(s, SlimeSpellKey).FirstOrDefault();
                if (stored == null) return;
                var cast = Entity.FromCard(c, stored.Card, new EntityData { [GameTag.CREATOR] = s.Id });
                AutoPlayRules.Play(cast, s);
            }));

            // [TOY_506] Once Upon a Time...
            R(r, 103330, "TOY_506", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var race in new[] { Race.BEAST, Race.DRAGON, Race.ELEMENTAL, Race.MURLOC })
                {
                    if (c.BoardZone.IsFull) break;
                    var pool = AnyClassPool(g, c, s, PoolDestination.Summon,
                        x => x.Type == CardType.MINION && x.Cost == 3 && x.IsRace(race)).ToArray();
                    SummonCard(g, c, Pick(g, pool), s);
                }
            }));

            // [TOY_507] Fairy Tale Forest (Location)
            R(r, 103332, "TOY_507", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        var drawn = DrawWhere(g, c, p => p is Minion && p.Card[GameTag.BATTLECRY] > 0);
                        if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "TOY_507e");
                    })
                }
            });
            R(r, 113291, "TOY_507e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TOY_508] Pop-Up Book
            R(r, 103336, "TOY_508", card =>
            {
                Target(card, minion: false);
                Power(card, ComplexTask.Create(new DamageTask(2, EntityType.TARGET, true), new SummonTask("hexfrog", 2)));
            });

            // [TOY_513] Sand Art Elemental + Mini (TOY_513t)
            void ConfigSandArt(Card card) => Power(card, new AddEnchantmentTask("TOY_513e", EntityType.HERO));
            R(r, 103379, "TOY_513", ConfigSandArt);
            R(r, 103380, "TOY_513t", ConfigSandArt);
            R(r, 105506, "TOY_513e", card => OneTurnEnchant(card, Effects.Attack_N(1), new Effect(GameTag.WINDFURY, EffectOperator.ADD, 1)));

            // [TOY_877] Wish Upon a Star
            R(r, 105473, "TOY_877", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>())
                    .Concat(c.BoardZone.Interactable.Where(Alive)).ToArray())
                    Buff(g, s, m, "TOY_877e1");
            }));
            R(r, 106703, "TOY_877e1", card => Enchant(card, Effects.Attack_N(2), Effects.Health_N(3)));

            // ========================== WARLOCK (13) ==========================

            // [MIS_027] Domino Effect
            R(r, 104853, "MIS_027", card =>
            {
                Target(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion first)) return;
                    var row = first.Controller.BoardZone.Interactable.ToList();
                    int at = row.IndexOf(first);
                    if (at < 0) return;
                    bool left = at > 0, right = at < row.Count - 1;
                    int step = left && right ? (g.Random.Next(2) == 0 ? -1 : 1) : left ? -1 : 1;
                    int baseDmg = 2;
                    first.TakeDamage(s as IPlayable, SpellDamageRules.Amount(s as IPlayable, baseDmg));
                    for (int i = at + step; i >= 0 && i < row.Count; i += step)
                    {
                        var next = row[i];
                        if (!Alive(next)) break;
                        baseDmg += 1;
                        next.TakeDamage(s as IPlayable, SpellDamageRules.Amount(s as IPlayable, baseDmg));
                    }
                });
            });

            // [MIS_703] INFERNAL!
            R(r, 105502, "MIS_703", card => Power(card, (g, c, s, t, k) =>
            {
                int before = c.Hero.Health;
                if (c.Hero.BaseHealth < 15) { c.Hero.BaseHealth = 15; c.Hero.Damage = 0; }
                else c.Hero.Damage = Math.Max(0, c.Hero.BaseHealth - 15);
                if (c.Hero.Health != before) Buff(g, s, c.Hero, "MIS_703e");
            }));
            R(r, 114582, "MIS_703e", card => card.Power = new Power { Enchant = new Enchant() });

            // [MIS_707] Mass Production
            R(r, 105539, "MIS_707", card => Power(card, (g, c, s, t, k) =>
            {
                Generic.Draw(c);
                Generic.Draw(c);
                c.Hero.TakeDamage(s as IPlayable, SpellDamageRules.Amount(s as IPlayable, 3));
                ShuffleNew(c, s, s.Card);
                ShuffleNew(c, s, s.Card);
            }));

            // [TOY_524] Game Master Nemsy
            R(r, 104852, "TOY_524", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    var drawn = DrawWhere(g, c, IsDemonCard);
                    if (drawn != null) s[CombatRules.ScratchTag1] = drawn.Id;
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int linkedId = s[CombatRules.ScratchTag1];
                    if (linkedId <= 0 || !g.IdEntityDic.TryGetValue(linkedId, out var linked)
                        || !(linked is Minion demon) || demon.Zone != c.HandZone || demon.Controller != c
                        || c.BoardZone.IsFull) return;
                    c.HandZone.Remove(demon);
                    Generic.SummonBlock(g, demon, -1, s);
                    if (demon.Zone == c.BoardZone) GiveCard(c, s, s.Card);
                })
            });

            // [TOY_526] Malefic Rook
            R(r, 104860, "TOY_526", card => Power(card, (g, c, s, t, k) =>
            {
                if (s is Minion rook && Alive(rook)) Generic.ForcedAttack(c, rook, c.Hero);
            }));

            // [TOY_527] Cursed Campaign + Final Session (TOY_527e) + Awakened Evil (TOY_527e1)
            R(r, 104862, "TOY_527", card =>
            {
                Target(card, friendly: true);
                Power(card, new AddEnchantmentTask("TOY_527e", EntityType.TARGET));
            });
            R(r, 109227, "TOY_527e", card => Death(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var copy = SummonCard(g, c, s.Card, s);
                    if (copy != null && Alive(copy)) DormantRules.Make(copy, 2, "TOY_527e1", s);
                }
            }));
            R(r, 109228, "TOY_527e1", card => card.Power = new Power());

            // [TOY_529] Wheel of DEATH!!! + Wheel of Death Counter (TOY_529e1)
            R(r, 104938, "TOY_529", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var deckCard in c.DeckZone.ToArray())
                    c.GraveyardZone.Add(c.DeckZone.Remove(deckCard));
                var ench = Enchantment.GetInstance(c, s as IPlayable, c.Opponent.Hero, Cards.FromId("TOY_529e1"));
                ench[GameTag.TAG_SCRIPT_DATA_NUM_1] = 5;
                ench[CombatRules.ScratchTag1] = c.PlayerId;
                ench.Power?.Trigger?.Activate(ench);
            }));
            R(r, 109229, "TOY_529e1", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Enchantment e) || g.CurrentPlayer.PlayerId != e[CombatRules.ScratchTag1]) return;
                        int next = Math.Max(0, e[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1);
                        e[GameTag.TAG_SCRIPT_DATA_NUM_1] = next;
                        if (next == 0 && e.Target is Hero doomed)
                        {
                            doomed.Destroy();
                            g.CheckDeadHeroes();
                        }
                    })
                }
            });

            // [TOY_883] Table Flip
            R(r, 105097, "TOY_883", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller.HandZone.Count(x => x.Id != p.Id))),
                PowerTask = new DamageTask(3, EntityType.OP_MINIONS, true)
            });

            // [TOY_884] Crane Game
            R(r, 105098, "TOY_884", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var demon in Sample(g, c.DeckZone.Where(IsDemonCard), 2))
                    if (!c.BoardZone.IsFull) Generic.Copy(c, s, demon, Zone.PLAY);
            }));

            // [TOY_886] Endgame
            R(r, 106652, "TOY_886", card =>
            {
                card.ConsumesHistory = true;
                Power(card, (g, c, s, t, k) =>
                {
                    if (c.BoardZone.IsFull) return;
                    var lastDemon = g.HistoryFacts.Query.FriendlyDeaths(c.Id, race: Race.DEMON).LastOrDefault();
                    if (lastDemon != null) ComplexTask.SummonRecordedDeath(c, s, lastDemon);
                });
            });

            // [TOY_914] Wretched Queen + Ignoble Knight (TOY_914t)
            R(r, 104854, "TOY_914", card => Death(card, new SummonTask("TOY_914t", 2)));
            R(r, 106281, "TOY_914t");

            // [TOY_915] Tabletop Roleplayer + Mini (TOY_915t) + In Character (TOY_915e)
            void ConfigRoleplayer(Card card)
            {
                Target(card, friendly: true, optional: true, race: Race.DEMON);
                Power(card, new AddEnchantmentTask("TOY_915e", EntityType.TARGET));
            }
            R(r, 104855, "TOY_915", ConfigRoleplayer);
            R(r, 104857, "TOY_915t", ConfigRoleplayer);
            R(r, 104856, "TOY_915e", card => OneTurnEnchant(card, Effects.Attack_N(2), new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)));

            // [TOY_916] Sketch Artist
            R(r, 104858, "TOY_916", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, IsShadowSpell);
                if (drawn == null || c.HandZone.IsFull) return;
                var copy = Generic.Copy(c, s, drawn, Zone.HAND);
                if (copy != null && copy.Zone == c.HandZone) TemporaryRules.Make(copy);
            }));

            // ========================== WARRIOR (13) ==========================

            // [MIS_705] Standardized Pack
            R(r, 105505, "MIS_705", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x[GameTag.TAUNT] > 0);
                foreach (var pick in DistinctOffers(g, pool, 5))
                    GiveTempCard(c, s, pick);
            }));

            // [MIS_711] Safety Expert
            R(r, 105570, "MIS_711", card => Death(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++) ShuffleNew(c.Opponent, s, Cards.FromId("BOT_511t"));
            }));

            // [MIS_902] Part Scrapper + Scrapped Parts (MIS_902e)
            R(r, 102376, "MIS_902", card => Power(card, (g, c, s, t, k) =>
            {
                int lost = Math.Min(5, c.Hero.Armor);
                if (lost <= 0) return;
                c.Hero.Armor -= lost;
                var actor = Enchantment.GetInstance(c, s as IPlayable, c, Cards.FromId("MIS_902e"));
                CostRules.AddNextCardRule(c, cardType: CardType.MINION, race: Race.MECHANICAL, reduction: lost, enchantmentId: actor.Id);
            }));
            R(r, 114352, "MIS_902e", card => card.Power = new Power { Enchant = new Enchant(), RetainEnchantmentActor = true });

            // [TOY_602] Chemical Spill
            R(r, 103439, "TOY_602", card => Power(card, (g, c, s, t, k) =>
            {
                if (c.BoardZone.IsFull) return;
                var minions = c.HandZone.OfType<Minion>().ToArray();
                if (minions.Length == 0) return;
                int maxCost = minions.Max(m => m.Cost);
                var chosen = Pick(g, minions.Where(m => m.Cost == maxCost));
                if (chosen == null) return;
                c.HandZone.Remove(chosen);
                Generic.SummonBlock(g, chosen, -1, s);
                if (Alive(chosen)) chosen.TakeDamage(s as IPlayable, SpellDamageRules.Amount(s as IPlayable, 5));
            }));

            // [TOY_603] Wreck'em and Deck'em
            R(r, 103440, "TOY_603", card =>
            {
                Target(card, friendly: true, race: Race.MECHANICAL);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion mech) || c.BoardZone.IsFull) return;
                    if (!(Generic.Copy(c, s, mech, Zone.PLAY) is Minion copy) || !Alive(copy)) return;
                    var enemy = Pick(g, AttackableEnemies(c));
                    if (enemy != null) Generic.ForcedAttack(c, copy, enemy);
                    if (Alive(copy)) copy.Destroy();
                });
            });

            // [TOY_604] Boom Wrench + Mini (TOY_604t)
            void ConfigBoomWrench(Card card) => Death(card, (g, c, s, t, k) =>
            {
                var mechs = c.BoardZone.Interactable.Where(m => Alive(m) && m.IsRace(Race.MECHANICAL) && !m.IsSilenced
                    && (m.Card.Power?.DeathrattleTask != null || (m.AppliedEnchantments?.Any(e => e.Power?.DeathrattleTask != null) == true)));
                var target = Pick(g, mechs);
                if (target != null) TriggerMinionDeathrattle(g, c, target);
            });
            R(r, 103444, "TOY_604", ConfigBoomWrench);
            R(r, 105916, "TOY_604t", ConfigBoomWrench);

            // [TOY_605] Quality Assurance
            R(r, 103441, "TOY_605", card => Power(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                    DrawWhere(g, c, p => p is Minion m && (m.HasTaunt || m.Card[GameTag.TAUNT] > 0));
            }));

            // [TOY_606] Testing Dummy
            R(r, 103442, "TOY_606", card => Death(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 8; i++)
                {
                    var victim = Pick(g, c.Opponent.BoardZone.Interactable.Where(Alive));
                    if (victim == null) break;
                    victim.TakeDamage(s as IPlayable, 1);
                }
            }));

            // [TOY_607] Inventor Boom
            R(r, 103443, "TOY_607", card =>
            {
                card.ConsumesHistory = true;
                Power(card, (g, c, s, t, k) =>
                {
                    var deadMechs = g.HistoryFacts.Query.FriendlyDeaths(c.Id, race: Race.MECHANICAL)
                        .Where(f => f.Definition.ReadDefinition().Cost >= 5)
                        .GroupBy(f => f.Definition.ReadDefinition().Identity)
                        .Select(grp => grp.First());
                    var summoned = new List<Minion>();
                    foreach (var death in Sample(g, deadMechs, 2))
                    {
                        if (c.BoardZone.IsFull) break;
                        var m = SummonCard(g, c, death.Definition.ReadDefinition(), s);
                        if (m != null) summoned.Add(m);
                    }
                    foreach (var m in summoned)
                    {
                        if (!Alive(m)) continue;
                        var enemy = Pick(g, AttackableEnemies(c));
                        if (enemy == null) break;
                        Generic.ForcedAttack(c, m, enemy);
                        g.DeathProcessingAndAuraUpdate();
                    }
                });
            });

            // [TOY_651] Lab Patron
            R(r, 103448, "TOY_651", card => CombatRules.RegisterArmorGainMinion(card, OnLabPatronArmorGained));

            // [TOY_906] Botface
            R(r, 102405, "TOY_906", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var minis = AllMiniCards().ToArray();
                        for (int i = 0; i < 2; i++) GiveCard(c, s, Pick(g, minis));
                    })
                }
            });

            // [TOY_907] Safety Goggles
            R(r, 102407, "TOY_907", card =>
            {
                card.PoweredUpWhen(NoArmor);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor == 0 ? p.Card.Cost : 0),
                    PowerTask = new ArmorTask(6)
                };
            });

            // [TOY_908] Fireworker
            R(r, 102408, "TOY_908", card => Death(card, new SummonTask("GVG_110t", 2)));
        }
    }
}
