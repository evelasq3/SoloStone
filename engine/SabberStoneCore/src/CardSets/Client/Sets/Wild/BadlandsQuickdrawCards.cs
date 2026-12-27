using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>Initial Badlands Quickdraw cards. Keep the incomplete expansion out of legacy random pools.</summary>
    internal static class BadlandsQuickdrawCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Azerite Chain Gang: the independent Quickdraw clause is not multiplied by Brann.
            register(101093, "WW_360", card =>
            {
                Configure(card);
                card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT) };
                QuickdrawRules.Declare(card, new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT));
            });

            // Bounty Wrangler: one Coin on Quickdraw OR Combo, not two when both are active.
            register(101133, "WW_363", card =>
            {
                Configure(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (QuickdrawRules.Played((IPlayable)s))
                            new AddCardTo("GAME_005", EntityType.HAND).Process(g, c, s, t, stack);
                    }),
                    ComboTask = new AddCardTo("GAME_005", EntityType.HAND)
                };
            });

            // Silver Serpent: a separate Quickdraw power with an ordinary one-turn enchantment.
            register(101940, "WW_808e", card =>
            {
                card.Implemented = true;
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });
            register(100172, "WW_808", card =>
            {
                Configure(card);
                card.Power = new Power();
                QuickdrawRules.Declare(card, new AddEnchantmentTask("WW_808e", EntityType.SOURCE));
            });

            // Sunspot Dragon: only a fresh entry makes its optional damage target list available.
            register(101969, "WW_434", card =>
            {
                Configure(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 });
                card.SourceTargetingPredicate = (source, target) => QuickdrawRules.Active(source);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (QuickdrawRules.Played((IPlayable)s) && t is ICharacter)
                        new DamageTask(6, EntityType.TARGET).Process(g, c, s, t, stack);
                }) };
            });

            // Trolley Problem: ties at the minimum spell cost are picked using the match RNG.
            register(103464, "WW_437t", card => { card.Implemented = true; card.Power = new Power(); });
            register(103462, "WW_436", card =>
            {
                Configure(card);
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        if (QuickdrawRules.Played((IPlayable)s)) return;
                        var spells = c.HandZone.Where(x => x is Spell).ToArray();
                        if (spells.Length == 0) return;
                        int lowest = spells.Min(x => x.Cost);
                        var ties = spells.Where(x => x.Cost == lowest).ToArray();
                        if (ties.Length > 1) g.OnRandomHappened(true);
                        Generic.DiscardBlock(c, ties[g.Random.Next(ties.Length)]);
                    }),
                    new SummonTask("WW_437t", 2)) };
            });

            // Horseshoe Slinger chooses its neighbor before dealing damage to either target.
            register(98701, "WW_900", card =>
            {
                Configure(card);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                    if (enemies.Length == 0) return;
                    if (enemies.Length > 1) g.OnRandomHappened(true);
                    var minion = enemies[g.Random.Next(enemies.Length)];
                    Minion neighbor = null;
                    if (QuickdrawRules.Played((IPlayable)s))
                    {
                        var adjacent = minion.GetAdjacentMinions().Where(m =>
                            c.Opponent.BoardZone.Interactable.Contains(m) && !m.IsDead).ToArray();
                        if (adjacent.Length != 0)
                        {
                            if (adjacent.Length > 1) g.OnRandomHappened(true);
                            neighbor = adjacent[g.Random.Next(adjacent.Length)];
                        }
                    }
                    minion.TakeDamage((IPlayable)s, 2);
                    neighbor?.TakeDamage((IPlayable)s, 2);
                }) };
            });

            // Heat Wave: fresh Quickdraw changes the spell from mandatory enemy targeting to untargeted AoE.
            register(101462, "WW_377", card =>
            {
                Configure(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
                QuickdrawRules.DeclareUntargetedMode(card);
                card.SourceTargetingPredicate = (source, target) => !(QuickdrawRules.Active(source) || QuickdrawRules.Played(source));
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (QuickdrawRules.Played((IPlayable)s))
                        new DamageTask(2, EntityType.ENEMIES, true).Process(g, c, s, null, stack);
                    else if (t is Minion minion)
                    {
                        var targets = new[] { minion }.Concat(minion.GetAdjacentMinions().Where(m =>
                            c.Opponent.BoardZone.Interactable.Contains(m) && !m.IsDead)).Cast<IPlayable>().ToList();
                        new DamageTask(2, EntityType.STACK, true).Process(g, c, s, t,
                            new TaskStack { Playables = targets });
                    }
                }) };
            });

            // Rehydrate: the refresh is a modifier of the normal spell, not a permanent cost reduction.
            register(101054, "WW_823", card =>
            {
                Configure(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new HealTask(7, EntityType.TARGET),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (QuickdrawRules.Played((IPlayable)s)) c.UsedMana = Math.Max(0, c.UsedMana - 2);
                        }))
                };
            });
        }

        private static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ConsumesHistory = true;
            card.PoweredUpWhen(QuickdrawRules.Active);
        }
    }
}
