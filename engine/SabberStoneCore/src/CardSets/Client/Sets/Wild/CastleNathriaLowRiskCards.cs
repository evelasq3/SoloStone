using System;
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Castle Nathria (set 1691) low-risk Wild cards. Registered through WildModules so they never enter StandardSets.
    /// </summary>
    internal static class CastleNathriaLowRiskCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // Natural Causes (2): Deal 2 damage. Summon a 2/2 Treant.
            Register(77490, "REV_307", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, true),
                        new SummonTask("REV_336t2", SummonSide.SPELL))
                };
            });
            Register(86213, "REV_336t2");

            // Maze Guide (2, 1/1): Battlecry: Summon a random 2-Cost minion.
            Register(77491, "REV_308", card => card.Power = new Power
            {
                PowerTask = ComplexTask.SummonRandomMinion(GameTag.COST, 2)
            });

            // Roosting Gargoyle (2, 2/3): Battlecry: Give a friendly Beast +2 Attack.
            Register(78267, "REV_351", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0,
                    [PlayReq.REQ_TARGET_WITH_RACE] = (int)Race.BEAST
                });
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("REV_351e", EntityType.TARGET)
                };
            });
            Register(85055, "REV_351e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2))
            });

            // Volatile Skeleton (2, 2/2): Deathrattle: Deal 2 damage to a random enemy.
            Register(84169, "REV_845", card => card.Power = new Power
            {
                DeathrattleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2)
            });

            // Cold Case (4): Summon two 2/2 Volatile Skeletons. Gain 4 Armor.
            Register(77659, "REV_505", card => card.Power = new Power
            {
                PowerTask = new CustomTask(ResolveColdCase)
            });
        }

        private static void ResolveColdCase(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            // SummonTask reports STOP when the board fills. Resolve the independent Armor clause regardless.
            new SummonTask("REV_845", 2).Process(in game, in controller, in source, null, in stack);
            new ArmorTask(4).Process(in game, in controller, in source, target, in stack);
        }
    }
}
