using SabberStoneCore.Enums;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Finale (tag 2820) and Riff (tag 2819) rules for Festival of Legends.
    /// Finale triggers when playing a card spends the player's last remaining Mana (i.e. remaining Mana becomes 0).
    /// Captured atomically at play payment using positive markers (1 = inactive, 2 = active) so negative values
    /// are never clamped to 0 by entity reads, and cleared by key removal on play completion.
    /// </summary>
    public static class FinaleRules
    {
        public const GameTag RiffTag = (GameTag)2819;
        public const GameTag FinaleTag = (GameTag)2820;

        internal const GameTag CapturedFinale = (GameTag)33361;
        private const int CapturedInactive = 1;
        private const int CapturedActive = 2;

        public static bool IsInternalTag(GameTag tag) => tag == CapturedFinale;

        /// <summary>True while this card is in hand and paying its current Mana cost would leave 0 Mana.</summary>
        public static bool IsReady(IPlayable card)
        {
            if (card == null || card.Zone != card.Controller.HandZone) return false;
            var owner = card.Controller;
            var quote = CostRules.Quote(owner, card);
            if (quote.Kind != CostPaymentKind.Mana) return false;
            int remaining = owner.RemainingMana;
            return remaining >= quote.Amount && remaining - quote.Amount == 0;
        }

        /// <summary>Captures whether this play satisfied Finale right after CostRules.CommitPayment.</summary>
        internal static void CapturePlay(IPlayable card, CostQuote quote)
        {
            if (card == null || card.Controller == null || card[FinaleTag] == 0) return;
            bool spentLast = quote.Kind == CostPaymentKind.Mana && card.Controller.RemainingMana == 0;
            card[CapturedFinale] = spentLast ? CapturedActive : CapturedInactive;
        }

        internal static void FinishPlay(IPlayable card)
        {
            if (card == null) return;
            card.NativeTags.Remove(CapturedFinale);
        }

        /// <summary>True if the resolving Finale card satisfied Finale on play.</summary>
        public static bool IsActive(IEntity source)
        {
            if (source is not IPlayable playable) return false;
            int marker = playable[CapturedFinale];
            if (marker == CapturedActive) return true;
            if (marker == CapturedInactive) return false;
            return playable.Controller != null && playable.Controller.RemainingMana == 0;
        }
    }
}
