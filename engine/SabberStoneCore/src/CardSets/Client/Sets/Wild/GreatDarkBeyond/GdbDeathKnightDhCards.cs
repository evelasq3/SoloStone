using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.GreatDarkBeyond
{
    internal static class GdbDeathKnightDhCards
    {
        private static OfflinePoolFilter ThreeCostDeathrattle =>
            OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 3, maxCost: 3, keyword: GameTag.DEATHRATTLE);

        private static OfflinePoolFilter DemonCost3OrLess =>
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON, maxCost: 3);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbf, string id, Action<Card> cfg = null) => GdbSharedRules.Register(register, dbf, id, cfg);

            // ======================== DEATH KNIGHT (7) ========================

            // [GDB_113] Airlock Breach (6, 1B/1U) — Summon a 5/5 Undead with Taunt and give your hero +5 Health. Spend 5 Corpses to do it again.
            Reg(110880, "GDB_113", card =>
            {
                card.PoweredUpWhen(HasFiveCorpses);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        void DoIt()
                        {
                            GdbSharedRules.SummonCard(g, c, Cards.FromId("GDB_113t"), s);
                            GdbSharedRules.GiveEnchant(g, s, c.Hero, "GDB_113e");
                        }
                        DoIt();
                        if (CorpseRules.TrySpend(c, 5, s)) DoIt();
                    })
                };
            });
            Reg(114614, "GDB_113e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(5)) });
            Reg(111679, "GDB_113t");

            // [GDB_468] Wakener of Souls (10, 1U) — Taunt, Reborn. Deathrattle: Resurrect a different friendly Deathrattle minion.
            Reg(111678, "GDB_468", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.IsFull) return;
                        var sourceCard = ((IPlayable)s).Card;
                        var deaths = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id)
                            .Where(f => !f.Definition.ReadDefinition().IsSameCardAs(sourceCard))
                            .ToArray();
                        if (deaths.Length == 0) return;
                        var chosen = deaths[g.Random.Next(deaths.Length)];
                        ComplexTask.SummonRecordedDeath(c, s, chosen);
                    })
                };
            });

            // [GDB_469] Auchenai Death-Speaker (1, 1U) — After another friendly minion is Reborn, summon a copy of it.
            // Handled via WildEffectHooks.OnRebornSummoned in GdbSharedRules so non-GDB Reborn minions never get extra tags.
            Reg(111680, "GDB_469");

            // [GDB_470] Exarch Maladaar (6, 1U) — Battlecry: The next card you play this turn costs Corpses instead of Mana.
            Reg(111682, "GDB_470", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("GDB_470e"));
                    CostRules.AddNextCardRule(c, kind: SabberStoneCore.Model.Costs.CostPaymentKind.Corpses, expiryTurn: g.Turn, enchantmentId: actor.Id);
                })
            });
            Reg(111683, "GDB_470e", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(111993, "GDB_470e2");

            // [GDB_475] Orbital Moon (1, 2B) — Give a minion Taunt and Lifesteal. If you played an adjacent card this turn, also give it Reborn.
            Reg(111969, "GDB_475", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.PoweredUpWhen(GdbSharedRules.AdjacentPlayedThisTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        m[GameTag.TAUNT] = 1;
                        m[GameTag.LIFESTEAL] = 1;
                        if (GdbSharedRules.AdjacentPlayedThisTurn(s as IPlayable))
                        {
                            m[GameTag.REBORN] = 1;
                            m[GameTag.HAS_BEEN_REBORN] = 0;
                        }
                    })
                };
            });

            // [GDB_477] The 8 Hands From Beyond (8, 2B) — Battlecry: Destroy both players' decks EXCEPT the 8 highest Cost cards in each.
            Reg(112048, "GDB_477", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var who in new[] { c, c.Opponent })
                    {
                        var all = who.DeckZone.ToArray();
                        if (all.Length <= 8) continue;
                        var keep = new HashSet<IPlayable>(
                            all.OrderByDescending(p => p.Cost).ThenBy(_ => g.Random.Next()).Take(8));
                        foreach (var p in all)
                        {
                            if (keep.Contains(p)) continue;
                            DrawReplacementRules.DestroyOffboardCard(p, s);
                        }
                    }
                })
            });

            // [GDB_478] Assimilating Blight (3, 1B/2U) — Discover a 3-Cost Deathrattle minion. Summon it with Reborn.
            Reg(112093, "GDB_478", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_478/v1",
                    new DiscoverThenContinueTask(AssimilatingBlightOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        var m = GdbSharedRules.SummonCard(g, c, chosen.Card, s);
                        if (m != null && m.Zone == c.BoardZone)
                        {
                            m[GameTag.REBORN] = 1;
                            m[GameTag.HAS_BEEN_REBORN] = 0;
                        }
                    }))
            });

            // ======================== DEMON HUNTER (7) ========================

            // [GDB_116] Eldritch Being (1, 1/3) — Outcast and Spellburst: Shuffle your hand.
            Reg(110886, "GDB_116", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (OutcastRules.PlayedFromEdge((IPlayable)s)) GdbSharedRules.ShuffleHand(g, c);
                }),
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) => GdbSharedRules.ShuffleHand(g, c)))
            });

            // [GDB_117] Dirdra, Rebel Captain (4, 5/4) — Rush. Battlecry: Shuffle all 8 Crewmates into your deck. Deathrattle: Draw two Crewmates.
            Reg(110908, "GDB_117", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var cid in GdbSharedRules.CrewmateIds)
                    {
                        if (c.DeckZone.IsFull) break;
                        Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId(cid), new EntityData { [GameTag.CREATOR] = s.Id }));
                    }
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => GdbSharedRules.DrawMatchingCount(c, GdbSharedRules.IsCrewmate, 2))
            });

            // [GDB_118] Xor'toth, Breaker of Stars (5, 5/5) — Battlecry: Add two Stars to both sides of your hand. When they collide, deal 5 damage to all enemies.
            Reg(110923, "GDB_118", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    using (c.HandZone.DeferCardStateEntry())
                    {
                        GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId("GDB_118t"), slot: 0);
                        GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId("GDB_118t2"));
                    }
                    GdbSharedRules.CheckStarCollisions(c);
                })
            });
            Reg(110924, "GDB_118t", card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_CANNOT_PLAY_THIS, 0 } }));
            Reg(114260, "GDB_118t2", card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_CANNOT_PLAY_THIS, 0 } }));

            // [GDB_119] Emergency Meeting (1) — Get two 4/4 Crewmates. Put a random Demon that costs (3) or less between them.
            Reg(111075, "GDB_119", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var crew1 = Cards.FromId(GdbSharedRules.CrewmateIds[g.Random.Next(GdbSharedRules.CrewmateIds.Length)]);
                    var demon = OfflineCardPools.Pick(g, DemonCost3OrLess, c.HeroClass, 111075, PoolDestination.Hand, c);
                    var crew2 = Cards.FromId(GdbSharedRules.CrewmateIds[g.Random.Next(GdbSharedRules.CrewmateIds.Length)]);
                    GdbSharedRules.AddGeneratedToHand(c, s, crew1);
                    if (demon != null) GdbSharedRules.AddGeneratedToHand(c, s, demon);
                    GdbSharedRules.AddGeneratedToHand(c, s, crew2);
                })
            });
            Reg(112026, "GDB_119e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Lifesteal) { IsOneTurnEffect = true }
            });

            // [GDB_471] Voronei Recruiter (2, 2/3) — At the end of your turn, get a 4/4 Crewmate with a random Bonus Effect.
            Reg(111906, "GDB_471", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var cid = GdbSharedRules.CrewmateIds[g.Random.Next(GdbSharedRules.CrewmateIds.Length)];
                        GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId(cid));
                    })
                }
            });

            // The 8 Crewmates (GDB_471t .. GDB_471t8) — Battlecry: Summon every adjoining Crewmate.
            var summonAdjoiningCrewmates = new CustomTask((g, c, s, t, stack) =>
            {
                var adjoining = c.HandZone.Where(p => p[GdbSharedRules.AdjoiningCrewmateSource] == s.Id).ToArray();
                foreach (var p in adjoining) p.NativeTags.Remove(GdbSharedRules.AdjoiningCrewmateSource);
                foreach (var p in adjoining)
                {
                    if (c.BoardZone.IsFull) break;
                    if (p is Minion m && m.Zone == c.HandZone)
                    {
                        c.HandZone.Remove(m);
                        Generic.SummonBlock.Invoke(g, m, -1, s);
                    }
                }
            });
            Reg(110883, "GDB_471t", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111907, "GDB_471t2", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111908, "GDB_471t3", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111909, "GDB_471t4", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111910, "GDB_471t5", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111911, "GDB_471t6", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111912, "GDB_471t7", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });
            Reg(111913, "GDB_471t8", card => card.Power = new Power { PowerTask = summonAdjoiningCrewmates });

            // [GDB_473] Headhunt (1) — Deal $2 damage. Get a 4/4 Crewmate with a random Bonus Effect.
            Reg(111934, "GDB_473", card =>
            {
                GdbSharedRules.TargetAny(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var cid = GdbSharedRules.CrewmateIds[g.Random.Next(GdbSharedRules.CrewmateIds.Length)];
                            GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId(cid));
                        }))
                };
            });

            // [GDB_902] Infiltrate (3) — Choose a minion. Deal $3 damage to all other minions.
            Reg(114513, "GDB_902", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m != t && !m.IsDead && !m.ToBeDestroyed).ToArray();
                        foreach (var m in others)
                            Generic.DamageCharFunc((IPlayable)s, m, 3, true);
                    })
                };
            });
        }

        private static bool HasFiveCorpses(IPlayable card) => CorpseRules.Available(card.Controller) >= 5;

        private static Card[] AssimilatingBlightOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, ThreeCostDeathrattle, c.HeroClass, 112093, PoolDestination.Summon, controller: c);
    }
}
