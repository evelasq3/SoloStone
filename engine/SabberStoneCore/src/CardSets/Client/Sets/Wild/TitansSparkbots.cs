using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // Register only the reviewed public definitions. Admission to Wild is a separate catalog wave.
    internal static class TitansSparkbots
    {
        private static readonly string[] Tokens = { "TTN_719t", "TTN_719t1", "TTN_719t2", "TTN_719t3",
            "TTN_719t4", "TTN_719t5", "TTN_719t6", "TTN_719t7" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            for (int i = 0; i < Tokens.Length; i++)
            {
                string attachmentId = Tokens[i].Replace("TTN_719t", "TTN_719e");
                register(97630 + i, Tokens[i], card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Power = new Power { PowerTask = new MagneticTask() };
                    MagneticTask.RegisterSparkbot(card.Identity, attachmentId);
                });
            }

            register(97638, "TTN_719", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            var token = Entity.FromCard(c, Cards.FromId(Tokens[g.Random.Next(Tokens.Length)]));
                            token[GameTag.DISPLAYED_CREATOR] = s.Id;
                            Generic.AddHandPhase(c, token);
                        }
                    })
                };
            });
        }
    }
}
