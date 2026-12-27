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
        private static void PaladinPriestRogue(Registration Register)
        {
            Register(61305, "DMF_194", configure: card => card.Power = new Power
                { DeathrattleTask = DrawMatching(p => p is Minion m && m.IsRace(Race.DRAGON)) });
            Register(61306, "DMF_195", new DecisionSpellTask("wild/DMF_195/v1", SpellOffers(),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Playables.Count == 0) return;
                    int cost = stack.Playables[0].Cost;
                    TakeOffer().Process(g, c, s, null, stack);
                    if (cost > 0) new HealTask(cost, EntityType.HERO).Process(g, c, s, null, stack);
                })));
            Register(61186, "DMF_235", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in c.BoardZone.Interactable.Where(IsRecruit).ToArray())
                {
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_235e"), (IPlayable)s, m);
                    m.HasDivineShield = true;
                }
            }));
            Register(61194, "DMF_235e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Attack_N(1)));
            Register(61188, "DMF_237", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && !m.Untouchable && m.Health == 1),
                    SingleTask = new AddEnchantmentTask("DMF_237e", EntityType.TARGET)
                }
            });
            Register(61704, "DMF_237e", configure: Buff(1, 2));
            Register(61189, "DMF_238", new SummonTask("DMF_238t"));
            Register(62190, "DMF_238t");
            Register(61191, "DMF_240", new AddEnchantmentTask("DMF_240e", EntityType.CONTROLLER));
            Register(61200, "DMF_240e", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(IsRecruit),
                    SingleTask = new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET)
                }
            });
            Register(61192, "DMF_241", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion yrel) || !Dragons.DragonsModules.DeckHasNoNeutralCards(yrel)) return;
                Effects.Rush.ApplyTo(yrel);
                Effects.Lifesteal.ApplyTo(yrel);
                Effects.TauntEff.ApplyTo(yrel);
                yrel.HasDivineShield = true;
            }), configure: card => card.PoweredUpWhen(Dragons.DragonsModules.DeckHasNoNeutralCards));

            Register(61434, "DMF_053", configure: card => card.Power = new Power
                { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = DeckCopy("DMF_053e") } });
            Register(62043, "DMF_053e", configure: SetStats(5));
            Register(61436, "DMF_055", DeckCopy("DMF_055e"), configure: NeedsSlot);
            Register(62044, "DMF_055e", configure: SetStats(10));
            Register(61642, "DMF_120", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = BuffHand("DMF_120e2", p => p.Cost > 0)
                }
            });
            Register(63483, "DMF_120e2", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.ReduceCost(1)));
            Register(61643, "DMF_121", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var spell in c.HandZone.OfType<Spell>().ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_121e2"), (IPlayable)s, s);
            }));
            Register(62100, "DMF_121e2", configure: Buff(1, 1));
            Register(61282, "DMF_187", new DecisionSpellTask("wild/DMF_187/v1", SpellOffers(), TakeOffer(),
                new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var spell in c.HandZone.OfType<Spell>().ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_187e"), (IPlayable)s, spell);
                })));
            Register(62042, "DMF_187e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.ReduceCost(1)));

            Register(61635, "DMF_071", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                Generic.ReturnToHandBlock(c, m);
                if (m.Zone == c.HandZone) Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_071e"), (IPlayable)s, m);
            }), configure: card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } }));
            Register(61634, "DMF_071e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.SetCost(1), true));
            Register(61154, "DMF_512", new AddEnchantmentTask("DMF_512e", EntityType.HERO));
            Register(61155, "DMF_512e", configure: card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = ComplexTask.Create(new SetGameTagTask(GameTag.STEALTH, 0, EntityType.HERO),
                        RemoveEnchantmentTask.Task)
                }
            });
            Register(61156, "DMF_513", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget == p.Controller.Opponent.Hero &&
                        !p.Controller.Opponent.BoardZone.IsFull),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion attacker && Generic.Copy(c, s, attacker, Zone.PLAY, preserveBoardMinionState: true) is Minion copy)
                            Effects.StealthEff.ApplyTo(copy);
                    }))
                }
            });
            Register(61159, "DMF_515", configure: card => card.Power = new Power
            {
                PowerTask = DrawMatching(p => p is Spell),
                ComboTask = ComplexTask.Create(DrawMatching(p => p is Spell), DrawMatching(p => p is Minion))
            });
            Register(61162, "DMF_516", new DecisionBattlecryTask("wild/DMF_516/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Select, markDiscover: true),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var choice = stack.Playables.LastOrDefault();
                    if (choice == null || choice.Zone != c.DeckZone) return;
                    bool known = !(choice is Unknown);
                    var chosenCard = choice.Card;
                    Generic.Draw(c, choice);
                    if (!known) return;
                    foreach (var card in c.DeckZone.Where(x => !(x is Unknown) && x.Card.IsSameCardAs(chosenCard)).ToArray())
                        if (card.Zone == c.DeckZone) Generic.Draw(c, card);
                })));
            Register(61169, "DMF_518", new DestroyTask(EntityType.TARGET), configure: card =>
            {
                MinionTarget(card);
                card.ConsumesHistory = true;
                card.Power.Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone.Count(x =>
                    !p.Game.HistoryFacts.Query.StartedInDeck(x.Id, p.Controller.Id)));
            });
            Register(61171, "DMF_519", configure: card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                    { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_TARGET_FOR_COMBO, 0 } });
                card.Power = new Power { ComboTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (t is Minion m) m.TakeDamage((IPlayable)s, Math.Max(0, c.NumCardsPlayedThisTurn - 1));
                }) };
            });
        }

        private static bool IsRecruit(IPlayable p) => p.Card.IsSameCardAs(Cards.FromId("CS2_101t"));

        private static ISimpleTask SpellOffers() => new DiscoverThenContinueTask((g, c, s, stack) =>
        {
            var spells = RandomCardTask.GetCardList(s, CardType.SPELL, c.HeroClass, controller: c).ToArray();
            return spells.Length > 3 ? DiscoverTask.GetChoices(new[] { spells }, 3, g.Random) : spells;
        }, DiscoverRealRules.PrepareDiscover);

        private static Action<Card> SetStats(int n) => card =>
            BlackTemple.BlackTempleCards.ConfigureEnchant(card, false, Effects.SetAttack(n), Effects.SetMaxHealth(n));

        private static ISimpleTask DeckCopy(string enchant)
        {
            return new CustomTask((g, c, s, t, stack) =>
            {
                if (c.BoardZone.IsFull) return;
                var choices = c.DeckZone.OfType<Minion>().ToArray();
                if (choices.Length == 0) return;
                if (choices.Length > 1) g.OnRandomHappened(true);
                var chosen = choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)];
                Generic.Copy(c, s, chosen, Zone.PLAY, initialize: copy =>
                    Generic.AddEnchantmentBlock(g, Cards.FromId(enchant), (IPlayable)s, copy));
            });
        }
    }
}
