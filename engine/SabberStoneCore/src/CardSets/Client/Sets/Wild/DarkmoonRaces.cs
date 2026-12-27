using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class DarkmoonFaireCards
    {
        private static void Races(Registration Register)
        {
            Register(61940, "YOP_002", configure: card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.SELF, new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 1))
                        { Restless = true, Condition = SelfCondition.HasMyHeroNotAttackedThisTurn }
                };
            });
            Register(61942, "YOP_004", configure: card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var primes = new[] { "BT_136t", "BT_210t", "BT_028t", "BT_019t", "BT_197t", "BT_713t", "BT_109t", "BT_309t", "BT_123t" };
                    for (int i = 0; i < 3 && !c.DeckZone.IsFull; i++)
                    {
                        g.OnRandomHappened(true);
                        Shuffle(c, s, primes[g.Random.Next(primes.Length)]);
                    }
                })
            });
            Register(61943, "YOP_005", ComplexTask.Create(new SummonTask("YOP_005t"),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.Interactable.Count() == 1) new SummonTask("YOP_005t").Process(g, c, s, null, stack);
                })), configure: NeedsSlot);
            Register(62031, "YOP_005t");
            Register(61946, "YOP_008", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.HEAL_INTENT)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource.Controller == p.Controller),
                    SingleTask = new AddEnchantmentTask("YOP_008e", EntityType.TARGET)
                }
            });
            Register(62794, "YOP_008e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Health_N(2)));
            Register(61947, "YOP_009", new CustomTask((g, c, s, t, stack) =>
            {
                var dead = g.HistoryFacts.Query.FriendlyDeaths(c.Id).ToLookup(HeraldRules.TierCost);
                for (int cost = 1; cost <= 3 && !c.BoardZone.IsFull; cost++)
                {
                    var choices = dead[cost].ToArray();
                    if (choices.Length == 0) continue;
                    if (choices.Length > 1) g.OnRandomHappened(true);
                    var pick = choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)];
                    ComplexTask.SummonRecordedDeath(c, s, pick);
                }
            }), configure: card => { card.ConsumesHistory = true; NeedsSlot(card); });
            Register(61948, "YOP_010", configure: card =>
            {
                card.Dormant = new DormantDefinition(2, null);
                card.Power = new Power { Trigger = SpellburstRules.AfterSpell(
                    new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.MINIONS)) };
            });
            Register(61951, "YOP_013", configure: card => card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, "YOP_013e")
                    { Restless = true, Condition = new SelfCondition(p => p.Controller.Hero.Armor > 0) }
            });
            Register(62004, "YOP_013e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Attack_N(3)));
            Register(61952, "YOP_014", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.Hero.Armor > 0) Generic.AddEnchantmentBlock(g, Cards.FromId("YOP_014e"), (IPlayable)s, s);
            }));
            Register(62003, "YOP_014e", configure: Buff(2, 2));
            Register(61954, "YOP_016", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.SecretZone.IsFull) return;
                var choices = c.HandZone.OfType<Spell>().Where(x => x.IsSecret && !c.SecretZone.HasSameCard(x.Card)).ToArray();
                if (choices.Length == 0) return;
                if (choices.Length > 1) g.OnRandomHappened(true);
                var secret = choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)];
                c.HandZone.Remove(secret);
                Generic.CastAutomaticSpell(c, g, secret, null, 0);
                Generic.Draw(c);
            }));
            Register(61956, "YOP_018", new DecisionBattlecryTask("wild/YOP_018/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var choices = RandomCardTask.GetCardList(s, CardType.SPELL, controller: c)
                        .Where(x => DualClass(OfflineCardPools.PrintedClassMask(x))).ToArray();
                    return choices.Length > 3 ? DiscoverTask.GetChoices(new[] { choices }, 3, g.Random) : choices;
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Playables.Count > 0)
                    {
                        var entry = PayloadRules.StoreCard(s, 61956, stack.Playables[0].Card);
                        entry[PayloadRules.OriginPlayer] = c.PlayerId;
                    }
                }), TakeOffer()), configure: card => card.Power.Trigger = SpellburstRules.AfterSpell(
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var stored = PayloadRules.Entries(s, 61956).LastOrDefault();
                        if (stored != null) Generic.DrawCard(c, stored.Card);
                    })));
            Register(61957, "YOP_019", new AddCardTo("YOP_019t", EntityType.HAND));
            Register(61980, "YOP_019t", new CustomTask((g, c, s, t, stack) => c.UsedMana = Math.Max(0, c.UsedMana - 2)));
            Register(61958, "YOP_020", configure: card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    var frozen = c.Opponent.BoardZone.Interactable.Cast<ICharacter>().Append(c.Opponent.Hero)
                        .Where(x => x.IsFrozen).Cast<IPlayable>().ToArray();
                    new DamageTask(3, EntityType.STACK).Process(g, c, s, null, new TaskStack { Playables = frozen });
                }))
            });
            Register(61959, "YOP_021", configure: card => card.Dormant = new DormantDefinition(2, null));
            Register(61960, "YOP_022", new AddEnchantmentTask("YOP_022e", EntityType.TARGET), configure: card =>
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                    { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } }));
            Register(62958, "YOP_022e", configure: Buff(3, 3));
            Register(61961, "YOP_023", new CustomTask((g, c, s, t, stack) =>
            {
                int count = c.OverloadLocked > 0 || c.OverloadOwed > 0 ? 2 : 1;
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) g.DeathProcessingAndAuraUpdate();
                    new DamageTask(1, EntityType.OP_MINIONS, spellDmg: true).Process(g, c, s, null, stack);
                }
            }));
            Register(63148, "YOP_024t");
            Register(61962, "YOP_024", new DecisionSpellTask("wild/YOP_024/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var spells = RandomCardTask.GetCardList(s, CardType.SPELL, c.HeroClass, controller: c).ToArray();
                    if (spells.Length < 2) return spells;
                    var pair = DiscoverTask.GetChoices(new[] { spells }, 2, g.Random);
                    stack.Number = pair[0].AssetId;
                    stack.Number2 = pair[1].AssetId;
                    return pair.Concat(new[] { Cards.FromId("YOP_024t") }).ToArray();
                }),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Playables.Count == 0) return;
                    if (stack.Playables[0].Card.Id != "YOP_024t")
                    {
                        TakeOffer().Process(g, c, s, null, stack);
                        return;
                    }
                    Generic.DrawCard(c, Cards.FromAssetId(stack.Number));
                    Generic.DrawCard(c, Cards.FromAssetId(stack.Number2));
                    c.OverloadOwed++;
                    c.OverloadThisGame++;
                    g.TriggerManager.OnOverloadTrigger((IPlayable)s, 1);
                })), configure: card => card.HasOverload = false);
            Register(61964, "YOP_026", new CustomTask((g, c, s, t, stack) =>
            {
                new SummonTask("DMF_061t2", 2).Process(g, c, s, t, stack);
                new AddEnchantmentTask("YOP_026e", EntityType.MINIONS).Process(g, c, s, t, stack);
            }));
            Register(63818, "YOP_026e", configure: Buff(2, 1));
            Register(61965, "YOP_027", ComplexTask.Create(new IncludeAdjacentTask(EntityType.TARGET),
                new DamageTask(1, EntityType.TARGET, spellDmg: true),
                new DamageTask(2, EntityType.STACK, spellDmg: true)), configure: MinionTarget);
            Register(61966, "YOP_028", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = RandomCardTask.GetCardList(s, CardType.MINION, race: Race.BEAST, controller: c);
                        if (pool.Count == 0) return;
                        g.OnRandomHappened(true);
                        Generic.DrawCard(c, pool[g.Random.Next(pool.Count)]);
                    })
                }
            });
            Register(61967, "YOP_029", new DecisionSpellTask("wild/YOP_029/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var choices = Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(x =>
                        x.Cost == c.RemainingMana && !x.IsSameCardAs(s.Card) &&
                        (OfflineCardPools.PrintedClassMask(x) == 0 ||
                         (OfflineCardPools.PrintedClassMask(x) & (1 << ((int)c.HeroClass - 1))) != 0)).ToArray();
                    return choices.Length > 3 ? DiscoverTask.GetChoices(new[] { choices }, 3, g.Random) : choices;
                }, DiscoverRealRules.PrepareDiscover), TakeOffer()));
            Register(61968, "YOP_030", configure: card => card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.ReduceCost(1)) });
            Register(61969, "YOP_031");
            Register(61970, "YOP_032", ComplexTask.Create(new ArmorTask(4), new ArmorTask(4, opponent: true)));
            Register(61971, "YOP_033", ComplexTask.Create(new DrawTask(3), new DamageTask(3, EntityType.HERO, spellDmg: true)));
            Register(61973, "YOP_035", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventNumber > 1) g.CurrentEventData.EventNumber = 1;
                    })
                }
            });
        }

        private static bool DualClass(int mask)
        {
            if (mask == 0) return false;
            int rest = mask & (mask - 1);
            return rest != 0 && (rest & (rest - 1)) == 0;
        }
    }
}
