using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Shudderblock (TOY_501 / TOY_501t) rules: next Battlecry triggers 3 times,
    /// but cannot damage the enemy hero across the original and all repeated Battlecries.
    /// All mutable state lives on entities (TOY_501e enchantment + private Controller tag)
    /// so SnapshotSchema stays unchanged and CloneExact / snapshots preserve it cleanly.
    /// </summary>
    public static class ShudderblockRules
    {
        public const GameTag ReadyTag = (GameTag)32131;
        internal const GameTag ActiveBattlecryEntity = (GameTag)32130;
        internal const GameTag BlockedCastSource = (GameTag)32133;

        public static bool IsInternalTag(GameTag tag) => tag == ActiveBattlecryEntity || tag == BlockedCastSource;

        public static bool HasReady(Controller controller) =>
            controller?.AppliedEnchantments?.Any(e => e.Card[ReadyTag] > 0) == true;

        public static void Grant(Game game, Controller controller, IPlayable source, Card readyEnchantment)
        {
            if (game == null || controller == null || source == null || readyEnchantment == null) return;
            if (HasReady(controller)) return;
            Generic.AddEnchantmentBlock(game, readyEnchantment, source, controller);
        }

        private static bool HasBattlecry(IPlayable source) =>
            source is Minion minion ? minion.HasBattleCry : source.Card[GameTag.BATTLECRY] > 0;

        internal static bool TryConsume(Controller controller, IPlayable source)
        {
            if (controller == null || source == null || !HasBattlecry(source) || !HasReady(controller))
                return false;
            foreach (var e in controller.AppliedEnchantments.Where(e => e.Card[ReadyTag] > 0).ToArray())
                e.Remove();
            controller[ActiveBattlecryEntity] = source.Id;
            return true;
        }

        internal static void Clear(Controller controller, int sourceId)
        {
            if (controller == null || sourceId == 0) return;
            if (controller[ActiveBattlecryEntity] == sourceId)
                controller.NativeTags.Remove(ActiveBattlecryEntity);
        }

        internal static void ClearAll(Controller controller) =>
            controller?.NativeTags.Remove(ActiveBattlecryEntity);

        internal static int PropagateCast(IPlayable card, IEntity caster)
        {
            if (card == null || caster == null || !(card is Spell)) return 0;
            var owner = caster.Controller;
            if (owner == null) return 0;
            int blockedId = owner[ActiveBattlecryEntity];
            if (blockedId == 0) return 0;
            if (caster.Id != blockedId && caster[BlockedCastSource] != blockedId) return 0;
            if (card[BlockedCastSource] == blockedId) return 0;
            card[BlockedCastSource] = blockedId;
            return blockedId;
        }

        internal static int PropagateAutomaticCast(Controller controller, Spell spell, IEntity caster)
        {
            if (controller == null || spell == null) return 0;
            int blockedId = controller[ActiveBattlecryEntity];
            if (blockedId == 0 || spell[BlockedCastSource] == blockedId) return 0;
            bool direct;
            if (caster != null)
            {
                direct = caster.Id == blockedId || caster[BlockedCastSource] == blockedId;
            }
            else
            {
                var game = controller.Game;
                direct = spell[GameTag.CREATOR] == blockedId
                    || game.Resolution.Current.Kind == ResolutionKind.Battlecry
                    || game.Resolution.CurrentEffect?.SourceId == blockedId;
            }
            if (!direct) return 0;
            spell[BlockedCastSource] = blockedId;
            return blockedId;
        }

        internal static void ClearCast(IPlayable card, int applied)
        {
            if (card != null && applied != 0 && card[BlockedCastSource] == applied)
                card.NativeTags.Remove(BlockedCastSource);
        }

        /// <summary>
        /// Blocks enemy-hero damage directly caused by the active Shudderblock-empowered Battlecry
        /// (including spells directly cast/created by that Battlecry such as Tortollan Pilgrim or Fairy Tale Slime),
        /// while still allowing indirect effects from other entities (e.g. summoned minions attacking
        /// or another minion's Deathrattle).
        /// </summary>
        internal static bool BlocksHeroDamage(IPlayable source, Hero target)
        {
            if (source == null || target == null) return false;
            var owner = source.Controller;
            if (owner == null || target != owner.Opponent?.Hero) return false;
            int blockedId = owner[ActiveBattlecryEntity];
            if (blockedId == 0) return false;
            return source.Id == blockedId
                || source[BlockedCastSource] == blockedId
                || (source is Spell && source[GameTag.CREATOR] == blockedId);
        }
    }
}
