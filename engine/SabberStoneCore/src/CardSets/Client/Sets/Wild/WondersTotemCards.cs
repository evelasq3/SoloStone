using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Caverns of Time (WONDERS) Totem spell WON_091 (Totally Totems) and its non-collectible fifth basic Totem
    /// CS2_058 (Strength Totem) + buff enchantment CS2_058e (Strength of Earth).
    /// Registered through WildModules so they never enter StandardSets or legacy random pools.
    /// </summary>
    internal static class WondersTotemCards
    {
        // Retail summon order from OpenHS-Server WondersCardsGenHs5.cs (commit 0907834, AGPL-3.0).
        private static readonly string[] BasicTotemOrder =
        {
            "CS2_051", // Stoneclaw Totem
            "CS2_050", // Searing Totem
            "CS2_052", // Wrath of Air Totem
            "CS2_058", // Strength Totem
            "NEW1_009", // Healing Totem
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure) => register(dbfId, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure(card);
            });

            // [WON_091] Totally Totems (4) — Summon all FIVE?! basic Totems. Overload: (1)
            Register(102633, "WON_091", card =>
            {
                card.HasOverload = true;
                card.Overload = 1;
                card.Tags[GameTag.OVERLOAD] = 1;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (string totemId in BasicTotemOrder)
                        {
                            if (c.BoardZone.IsFull)
                                break;
                            new SummonTask(totemId).Process(g, c, s, t, stack);
                        }
                    })
                };
            });

            // [CS2_058] Strength Totem (1) — At the end of your turn, give another friendly minion +1 Attack.
            Register(62320, "CS2_058", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var candidates = c.BoardZone.Interactable
                                .Where(m => m != s && !m.IsDead && !m.ToBeDestroyed)
                                .ToArray();
                            if (candidates.Length == 0)
                                return;
                            if (candidates.Length > 1)
                                g.OnRandomHappened(true);
                            Minion chosen = candidates.Length == 1
                                ? candidates[0]
                                : candidates[g.Random.Next(candidates.Length)];
                            new AddEnchantmentTask("CS2_058e", EntityType.TARGET).Process(g, c, s, chosen, stack);
                        })
                    }
                };
            });

            // [CS2_058e] Strength of Earth — +1 Attack.
            Register(62321, "CS2_058e", card =>
            {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });
        }
    }
}
