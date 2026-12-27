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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static void ApplyPaladin(Action<int, string, Action<Card>> register)
        {
            // MAW_015 / MAW_015e Jury Duty: Summon two Silver Hand Recruits. Give your Silver Hand Recruits +1/+1.
            R(register, 78145, "MAW_015", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 2; i++) SummonId(g, c, s, "CS2_101t");
                    foreach (var recruit in FriendlyBoard(c).Where(IsRecruit))
                        Buff(g, s, recruit, "MAW_015e");
                }));
            });
            R(register, 79601, "MAW_015e", card => SetEnchant(card, Effects.AttackHealth_N(1)));

            // MAW_016 Order in the Court: Reorder your deck from highest Cost to lowest Cost. Draw a card.
            R(register, 78144, "MAW_016", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var ordered = c.DeckZone.OrderBy(e => e.Cost).ToArray();
                // Top of SabberStone DeckZone (drawn first) is the end of the list, so sort ascending by Cost.
                for (int idx = 0; idx < ordered.Length; idx++) c.DeckZone.SetEntity(idx, ordered[idx]);
                Generic.Draw(c);
            })));

            // MAW_017 / MAW_017e Class Action Lawyer: Battlecry: If your deck has no Neutral cards, set a minion's stats to 1/1.
            R(register, 79602, "MAW_017", card =>
            {
                Target(card, minion: true, optional: true, nonSelf: true);
                card.PoweredUpWhen(IsNoNeutrals);
                PoweredAim.Register(card, whilePowered: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (PoweredAim.IsPowered((IPlayable)s) && t is Minion m && Alive(m))
                        Buff(g, s, m, "MAW_017e");
                }));
            });
            R(register, 79936, "MAW_017e", card => SetEnchant(card, Effects.SetAttack(1), Effects.SetMaxHealth(1)));

            // REV_842 / REV_842e Promotion: Give a Silver Hand Recruit +3/+3 and Taunt.
            R(register, 79741, "REV_842", card =>
            {
                Target(card, minion: true);
                card.SourceTargetingPredicate = (_, chosen) => IsRecruit(chosen);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && Alive(m) && IsRecruit(m))
                        Buff(g, s, m, "REV_842e");
                }));
            });
            R(register, 79743, "REV_842e", card => SetEnchant(card,
                Effects.Attack_N(3), Effects.Health_N(3), new Effect(GameTag.TAUNT, EffectOperator.SET, 1)));

            // REV_947 Muckborn Servant: Taunt. Battlecry: Discover a Paladin card.
            R(register, 78080, "REV_947", card => SetPower(card, new DecisionBattlecryTask("client/REV_947/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                        .Where(x => x.Class == CardClass.PALADIN).ToArray();
                    return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen != null && !c.HandZone.IsFull)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                    }
                }))));

            // REV_948 Service Bell: Discover a Class card from your deck and draw all copies of it.
            R(register, 78081, "REV_948", card => SetPower(card, new DecisionSpellTask("client/REV_948/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var classCards = DistinctCards(c.DeckZone
                        .Where(e => !(e is Unknown) && e.Card.Class != CardClass.NEUTRAL && e.Card.Class != CardClass.INVALID)
                        .Select(e => e.Card));
                    return PickDistinct(g, classCards, 3);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    foreach (var copy in c.DeckZone.Where(e => !(e is Unknown) && e.Card.IsSameCardAs(chosen.Card)).ToArray())
                        Generic.Draw(c, copy);
                }))));

            // REV_950 / REV_950e Divine Toll: Shoot 5 rays at random minions. Friendly +2/+2, enemy 2 damage.
            R(register, 78085, "REV_950", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                int dmg = SpellDamageRules.Amount((IPlayable)s, 2);
                for (int i = 0; i < 5; i++)
                {
                    var victim = Pick(g, AllBoard(g));
                    if (victim == null) break;
                    if (victim.Controller == c) Buff(g, s, victim, "REV_950e");
                    else new DamageTask(dmg, EntityType.TARGET, false).Process(g, c, s, victim, k);
                }
            })));
            R(register, 84350, "REV_950e", card => SetEnchant(card, Effects.AttackHealth_N(2)));

            // REV_951 / REV_951t / REV_951e The Countess: If deck has no Neutral cards, add 3 Legendary Invitations to hand.
            R(register, 78086, "REV_951", card =>
            {
                card.PoweredUpWhen(IsNoNeutrals);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!IsNoNeutrals((IPlayable)s)) return;
                    for (int i = 0; i < 3; i++) AddHandCard(c, s, Cards.FromId("REV_951t"));
                }));
            });
            R(register, 79922, "REV_951t", card => SetPower(card, new DecisionSpellTask("client/REV_951t/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                        .Where(x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY
                            && x.Class != c.HeroClass && x.Class != CardClass.NEUTRAL && x.Class != CardClass.INVALID).ToArray();
                    return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null || c.HandZone.IsFull) return;
                    Generic.RemoveFromZone(c, chosen);
                    if (Generic.AddHandPhase(c, chosen)) Buff(g, s, chosen, "REV_951e");
                }))));
            R(register, 78500, "REV_951e", card => SetEnchant(card, Effects.SetCost(0)));

            // REV_952 Sinful Sous Chef: Deathrattle: Add 2 Silver Hand Recruits to your hand.
            R(register, 78143, "REV_952", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++) AddHandCard(c, s, Cards.FromId("CS2_101t"));
            })));

            // REV_955 / REV_955e / REV_955e2 Stewart the Steward: Deathrattle: Give next Silver Hand Recruit +3/+3 and this Deathrattle.
            R(register, 78146, "REV_955", card => SetDeath(card, new AddEnchantmentTask("REV_955e", EntityType.CONTROLLER)));
            R(register, 78151, "REV_955e", card => SetTrigger(card, TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Enchantment e) || !(t is Minion recruit) || !IsRecruit(recruit) || !Alive(recruit)) return;
                    Buff(g, e, recruit, "REV_955e2");
                    e.Remove();
                })));
            R(register, 78152, "REV_955e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(3)),
                DeathrattleTask = new AddEnchantmentTask("REV_955e", EntityType.CONTROLLER)
            });

            // REV_958 / REV_958t / REV_958e Buffet Biggun: Summon two Silver Hand Recruits. Infuse (3): +2 Attack and Divine Shield.
            InfuseRules.Register("REV_958", "REV_958t", 3);
            R(register, 78156, "REV_958", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++) SummonId(g, c, s, "CS2_101t");
            })));
            R(register, 78390, "REV_958t", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var recruit = SummonId(g, c, s, "CS2_101t");
                    if (recruit != null)
                    {
                        Buff(g, s, recruit, "REV_958e");
                        recruit.HasDivineShield = true;
                    }
                }
            })));
            R(register, 84349, "REV_958e", card => SetEnchant(card, Effects.Attack_N(2)));

            // REV_961 Elitist Snob: Battlecry: For each Paladin card in your hand, randomly gain Divine Shield, Lifesteal, Rush, or Taunt.
            R(register, 78393, "REV_961", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion snob) || !Alive(snob)) return;
                int count = c.HandZone.Count(e => e.Id != s.Id && e.Card.Class == CardClass.PALADIN);
                for (int i = 0; i < count; i++)
                {
                    var missing = new List<int>();
                    if (!snob.HasDivineShield) missing.Add(0);
                    if (!snob.HasLifeSteal) missing.Add(1);
                    if (!snob.IsRush) missing.Add(2);
                    if (!snob.HasTaunt) missing.Add(3);
                    if (missing.Count == 0) break;
                    g.OnRandomHappened(true);
                    int pick = missing[g.Random.Next(missing.Count)];
                    switch (pick)
                    {
                        case 0: snob.HasDivineShield = true; break;
                        case 1: snob.HasLifeSteal = true; break;
                        case 2: GainRush(snob); break;
                        default: snob.HasTaunt = true; break;
                    }
                }
            })));

            // REV_983 / REV_983e Great Hall (Location): Set a minion's Attack and Health to 3.
            R(register, 82316, "REV_983", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = new AddEnchantmentTask("REV_983e", EntityType.TARGET)
                }
            });
            R(register, 84047, "REV_983e", card => SetEnchant(card, Effects.SetAttack(3), Effects.SetMaxHealth(3)));
        }

        private static void ApplyPriest(Action<int, string, Action<Card>> register)
        {
            // MAW_021 / MAW_021e Clear Conscience: Give a friendly minion +2/+3 and "Elusive on your opponent's turn."
            R(register, 79739, "MAW_021", card =>
            {
                Target(card, minion: true, friendly: true);
                SetPower(card, new AddEnchantmentTask("MAW_021e", EntityType.TARGET));
            });
            R(register, 79740, "MAW_021e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)),
                Aura = new Aura(AuraType.ATTACHED, Effects.CantBeTargetedBySpellsAndHeroPowers)
                {
                    Condition = SelfCondition.IsOpTurn,
                    Restless = true
                }
            });

            // MAW_022 Incriminating Psychic: Taunt. Deathrattle: Copy two random cards from your opponent's hand.
            R(register, 79742, "MAW_022", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var copies = PickDistinct(g, c.Opponent.HandZone.ToArray(), 2);
                foreach (var orig in copies)
                    AddHandCard(c, s, orig.Card, fromOpponent: true, originalEntityId: orig.Id);
            })));

            // MAW_023 / MAW_023e2 Theft Accusation: Choose a minion. Destroy it after you play a card copied from the opponent.
            RegisterAccusation(register, 79745, "MAW_023", 79747, "MAW_023e2", TriggerType.AFTER_PLAY_CARD,
                (g, e, t) => t != null && t.Controller.PlayerId == e.ScriptTag1 && PayloadRules.CopiedFromOpponent(t));

            // REV_002 Suspicious Usher: Battlecry: Discover a Legendary minion. If opponent guesses, they get a copy.
            R(register, 75922, "REV_002", card => card.Power = SuspiciousBattlecry("client/REV_002/v1",
                (g, c, s) => Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                    .Where(x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY
                        && (x.Class == c.HeroClass || x.Class == CardClass.NEUTRAL)).ToArray()));

            // REV_011 The Harvester of Envy: After you play a card copied from the opponent, steal the original.
            R(register, 78405, "REV_011", card => SetTrigger(card, TriggerType.AFTER_PLAY_CARD, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion harvester) || !Alive(harvester) || t == null || !PayloadRules.CopiedFromOpponent(t)) return;
                    IPlayable orig = null;
                    int linkedId = t[PayloadRules.Link];
                    if (linkedId != 0)
                    {
                        // Known linked original: only steal that exact entity if still in opponent's eligible zones.
                        if (!g.IdEntityDic.TryGetValue(linkedId, out var linked) || linked.Controller != c.Opponent)
                            return;
                        if (linked.Zone != c.Opponent.HandZone && linked.Zone != c.Opponent.DeckZone && linked.Zone != c.Opponent.BoardZone)
                            return;
                        orig = linked;
                    }
                    else
                    {
                        orig = c.Opponent.HandZone.Concat(c.Opponent.DeckZone)
                            .FirstOrDefault(e => !(e is Unknown) && e.Card.IsSameCardAs(t.Card))
                            ?? EnemyBoard(c).FirstOrDefault(m => m.Card.IsSameCardAs(t.Card));
                    }
                    if (orig == null) return;
                    if (orig.Zone == c.Opponent.HandZone)
                    {
                        if (!c.HandZone.IsFull) SwapRules.TransferHandCard(orig, c, s);
                        else c.Opponent.SetasideZone.Add(c.Opponent.HandZone.Remove(orig));
                    }
                    else if (orig.Zone == c.Opponent.DeckZone)
                    {
                        c.Opponent.DeckZone.Remove(orig);
                        SwapRules.TransferController(orig, c);
                        Generic.ShuffleIntoDeck(c, s, orig);
                    }
                    else if (orig is Minion m && orig.Zone == c.Opponent.BoardZone && Alive(m) && !c.BoardZone.IsFull)
                    {
                        new ControlTask(EntityType.TARGET).Process(g, c, s, m, k);
                    }
                })));

            // REV_246 / REV_246e2 Mysterious Visitor: Battlecry: Reduce the Cost of cards copied from your opponent by (3).
            R(register, 77298, "REV_246", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var held in c.HandZone.Where(PayloadRules.CopiedFromOpponent).ToArray())
                    Buff(g, s, held, "REV_246e2");
            })));
            R(register, 78404, "REV_246e2", card => SetEnchant(card, Effects.ReduceCost(3)));

            // REV_247 / REV_247e Partner in Crime: Battlecry: Summon a copy of this minion at the end of your turn.
            R(register, 77299, "REV_247", card => SetPower(card, new AddEnchantmentTask("REV_247e", EntityType.SOURCE)));
            R(register, 77643, "REV_247e", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Enchantment e) || !(e.Target is Minion me) || !Alive(me)) return;
                    if (!c.BoardZone.IsFull) Generic.Copy(c, e, me, Zone.PLAY, preserveBoardMinionState: true);
                    e.Remove();
                })));

            // REV_248 / REV_248e / REV_248t Boon of the Ascended: Give a minion +2 Health. Summon a Kyrian with its stats and Taunt.
            R(register, 77300, "REV_248", card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m) || !Alive(m)) return;
                    Buff(g, s, m, "REV_248e");
                    if (c.BoardZone.IsFull) return;
                    var kyrian = (Minion)Entity.FromCard(c, Cards.FromId("REV_248t"), new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    kyrian.AttackDamage = m.AttackDamage;
                    kyrian.BaseHealth = Math.Max(1, m.Health);
                    Generic.SummonBlock(g, kyrian, -1, s);
                }));
            });
            R(register, 77301, "REV_248e", card => SetEnchant(card, Effects.Health_N(2)));
            R(register, 77443, "REV_248t");

            // REV_249 The Light! It Burns!: Deal damage to a minion equal to its Attack.
            R(register, 77305, "REV_249", card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && Alive(m) && m.AttackDamage > 0)
                        new DamageTask(m.AttackDamage, EntityType.TARGET, true).Process(g, c, s, m, k);
                }));
            });

            // REV_250 / REV_250e1 Pelagos: After you cast a spell on a friendly minion, set its Attack and Health to the higher of the two.
            R(register, 77306, "REV_250", card => SetTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion pelagos) || !Alive(pelagos)) return;
                    var spell = t as Spell ?? g.CurrentEventData?.EventSource as Spell;
                    if (spell == null || spell.CardTarget == 0 || !g.IdEntityDic.TryGetValue(spell.CardTarget, out var target)) return;
                    if (!(target is Minion m) || m.Controller != c || !Alive(m)) return;
                    int high = Math.Max(m.AttackDamage, m.Health);
                    if (m.AttackDamage < high) Effects.SetAttack(high).ApplyTo(m);
                    if (m.Health < high) Effects.SetMaxHealth(high).ApplyTo(m);
                })));

            // REV_252 / REV_252t Clean the Scene: Destroy all minions with 3 or less Attack. Infuse (3): 6 or less.
            ISimpleTask CleanScene(int maxAtk) => new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in AllBoard(g).Where(x => x.AttackDamage <= maxAtk)) m.Destroy();
            });
            InfuseRules.Register("REV_252", "REV_252t", 3);
            R(register, 77370, "REV_252", card => SetPower(card, CleanScene(3)));
            R(register, 79977, "REV_252t", card => SetPower(card, CleanScene(6)));

            // REV_253 Identity Theft: Discover a copy of a card from your opponent's hand and deck.
            R(register, 77368, "REV_253", card => SetPower(card, new DecisionSpellTask("client/REV_253/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, DiscoverEntityAction.Select, markDiscover: true),
                new CustomTask((g, c, s, t, k) =>
                {
                    var orig = ResolveBoundEntity(g, k.Playables?.LastOrDefault());
                    if (orig != null) AddHandCard(c, s, orig.Card, fromOpponent: true, originalEntityId: orig.Id);
                }),
                new DiscoverThenContinueTask(DiscoverEntitySource.EnemyDeck, DiscoverEntityAction.Select, markDiscover: true),
                new CustomTask((g, c, s, t, k) =>
                {
                    var orig = ResolveBoundEntity(g, k.Playables?.LastOrDefault());
                    if (orig != null) AddHandCard(c, s, orig.Card, fromOpponent: true, originalEntityId: orig.Id);
                }))));

            // REV_290 / REV_290e Cathedral of Atonement (Location): Give a minion +2/+1 and draw a card.
            R(register, 82310, "REV_290", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = ComplexTask.Create(new AddEnchantmentTask("REV_290e", EntityType.TARGET), new DrawTask(1))
                }
            });
            R(register, 82312, "REV_290e", card => SetEnchant(card, Effects.Attack_N(2), Effects.Health_N(1)));
        }
    }
}
