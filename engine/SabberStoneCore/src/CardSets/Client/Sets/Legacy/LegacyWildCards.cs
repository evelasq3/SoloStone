using System;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Legacy
{
    // Legacy (Wild) cards whose legacy definition was left empty, completed where run content needs them (strict admission:
    // every card a run mode offers must be implemented).
    internal static class LegacyWildCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Power of the Wild (Dungeon Run's Druid start deck): Choose One - its two halves (EX1_160a/b, shared with the
            // Core reprint CORE_EX1_160) carry the effects, as for the reprint.
            register(503, "EX1_160", card => card.Implemented = true);

            // Wrath (Blackseed's and Elder Jari's decks): Choose One - its halves (EX1_154a/b) are shared with the Core reprint.
            register(836, "EX1_154", card => card.Implemented = true);

            // Mogor's Champion (Whompwhisker's deck): 50% chance to attack the wrong enemy (Forgetful).
            register(2491, "AT_088", card => {
                card.Power = new Power { Trigger = Actions.ForgetfulRules.Trigger() };
                card.Implemented = true;
            });

            register(2022, "GVG_054", card => Forgetful(card, TriggerSource.HERO)); // Ogre Warmaul
            register(2033, "GVG_065", card => Forgetful(card, TriggerSource.SELF)); // Ogre Brute
            register(2056, "GVG_088", card => Forgetful(card, TriggerSource.SELF)); // Ogre Ninja
            register(2080, "GVG_112", card => Forgetful(card, TriggerSource.ALL_MINIONS)); // Mogor the Ogre

            register(530, "NEW1_016", card => {
                card.Power = new Power { PowerTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.PIRATE)) };
                card.Implemented = true;
            });

            // Animated Armor (Chronomancer Inara's deck): Your hero can only take 1 damage at a time.
            register(36111, "LOE_119", card => card.Implemented = true);

            // Psychic Conjurer (Legacy, FREE Priest minion): Battlecry: Copy a card in your opponent's deck and add it to your hand.
            // Reuses CORE_EX1_193's task without ExcludeFromLegacyRandomPools so the original Legacy printing stays in legacy pools.
            register(60066, "EX1_193", card => {
                card.Power = new Power { PowerTask = ComplexTask.RandomCardCopyToHandFrom(EntityType.OP_DECK) };
                card.Implemented = true;
            });

            // Power Infusion (Legacy, FREE Priest spell): Give a minion +2/+6.
            register(60067, "EX1_194", card => {
                card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_194e", EntityType.TARGET) };
                card.Implemented = true;
            });
            register(61897, "EX1_194e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(6)) };
                card.Implemented = true;
            });
        }

        private static void Forgetful(Card card, TriggerSource attacks)
        {
            card.Power = new Power { Trigger = Actions.ForgetfulRules.Trigger(attacks) };
            card.Implemented = true;
        }
    }
}
