using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Infuse support for Murder at Castle Nathria (set 1691) and unified deck-Infuse
    /// support for HandProgressMode.OwnerDeaths cards (NX2_005, NX2_011).
    /// Kept in Actions so no SnapshotSchema namespace-discovered type IDs shift.
    /// </summary>
    public static class InfuseRules
    {
        private const GameTag AttackSum = (GameTag)33500;
        internal const GameTag Residence = (GameTag)33501;
        private const GameTag DeckProgress = (GameTag)33502;

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 33500 && (int)tag <= 33502;

        private sealed class Definition
        {
            internal readonly string TargetId;
            internal readonly int Threshold;
            internal readonly Func<Minion, bool> Filter;
            internal readonly bool Endless;
            internal readonly string AttackSumEnchantId;
            internal readonly int SecondStageOffset;

            internal Definition(string targetId, int threshold, Func<Minion, bool> filter,
                bool endless, string attackSumEnchantId, int secondStageOffset)
            {
                TargetId = targetId;
                Threshold = threshold;
                Filter = filter;
                Endless = endless;
                AttackSumEnchantId = attackSumEnchantId;
                SecondStageOffset = secondStageOffset;
            }
        }

        private static readonly Dictionary<string, Definition> Definitions =
            new Dictionary<string, Definition>(StringComparer.Ordinal);

        public static void Register(string cardId, string targetId, int threshold,
            Func<Minion, bool> filter = null, bool endless = false,
            string attackSumEnchantId = null, int secondStageOffset = 0)
        {
            if (string.IsNullOrEmpty(cardId) || threshold <= 0)
                throw new ArgumentException("Invalid Infuse registration.");
            Definitions[cardId] = new Definition(targetId, threshold, filter, endless, attackSumEnchantId, secondStageOffset);
        }

        public static bool HasInfuse(Card card) => card != null
            && (Definitions.ContainsKey(card.Id) || card.HandProgress?.Mode == HandProgressMode.OwnerDeaths);

        private static bool InHand(IPlayable card) => card != null && card.Zone == card.Controller.HandZone
            && card.Game.IdEntityDic.TryGetValue(card.Id, out var actual) && ReferenceEquals(actual, card);

        internal static bool ConsumeDeckProgress(IPlayable card)
        {
            if (card == null || card[DeckProgress] == 0) return false;
            card[DeckProgress] = 0;
            return true;
        }

        internal static void OnHandEntry(IPlayable card, bool freshResidence)
        {
            if (card == null || !freshResidence || !InHand(card)) return;
            if (!Definitions.TryGetValue(card.Card.Id, out var def)) return;
            card[Residence] = checked(card[Residence] + 1);
            if (ConsumeDeckProgress(card)) return;
            ResetToPrinted(card, def);
        }

        internal static void OnDeckEntry(IPlayable card)
        {
            if (card == null) return;
            if (Definitions.TryGetValue(card.Card.Id, out var def))
            {
                if (card[DeckProgress] != 0) card[DeckProgress] = 0;
                if (card[Residence] != 0) card[Residence] = 0;
                ResetToPrinted(card, def);
                return;
            }
            var hp = card.Card.HandProgress;
            if (hp?.Mode == HandProgressMode.OwnerDeaths)
            {
                if (card[DeckProgress] != 0) card[DeckProgress] = 0;
                if (card[GameTag.TAG_SCRIPT_DATA_NUM_1] != hp.Initial)
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] = hp.Initial;
            }
        }

        internal static void CopyState(IPlayable source, IPlayable copy)
        {
            if (copy == null) return;
            if (Definitions.TryGetValue(copy.Card.Id, out var def))
            {
                if (copy[DeckProgress] != 0) copy[DeckProgress] = 0;
                if (copy[Residence] != 0) copy[Residence] = 0;
                ResetToPrinted(copy, def);
            }
            else if (copy.Card.HandProgress?.Mode == HandProgressMode.OwnerDeaths)
            {
                if (copy[DeckProgress] != 0) copy[DeckProgress] = 0;
            }
        }

        private static void ResetToPrinted(IPlayable card, Definition def)
        {
            if (card[AttackSum] != 0) card[AttackSum] = 0;
            if (card[GameTag.TAG_SCRIPT_DATA_NUM_1] != def.Threshold)
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = def.Threshold;
            if (def.Endless)
            {
                int printed2 = card.Card[GameTag.TAG_SCRIPT_DATA_NUM_2] > 0 ? card.Card[GameTag.TAG_SCRIPT_DATA_NUM_2] : 6;
                if (card[GameTag.TAG_SCRIPT_DATA_NUM_2] != printed2)
                    card[GameTag.TAG_SCRIPT_DATA_NUM_2] = printed2;
            }
            else if (def.SecondStageOffset > 0)
            {
                int printed2 = def.Threshold + def.SecondStageOffset;
                if (card[GameTag.TAG_SCRIPT_DATA_NUM_2] != printed2)
                    card[GameTag.TAG_SCRIPT_DATA_NUM_2] = printed2;
            }
        }

        private static readonly CardDefinitionSet DeckInfuseEnablers = new CardDefinitionSet();
        internal static void DeclareDeckInfuseEnabler(Card card) => DeckInfuseEnablers.Add(card);

        internal static void CaptureFriendlyDeath(Minion fallen)
        {
            if (fallen == null) return;
            var owner = fallen.Controller;
            if (owner == null) return;

            bool infuseInDeck = !DeckInfuseEnablers.IsEmpty && owner.BoardZone.Interactable.Any(m =>
                !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed && DeckInfuseEnablers.Includes(m.Card));

            var candidates = new List<(int EntityId, int ResidenceGen, bool FromDeck)>();
            if (Definitions.Count > 0)
                foreach (var card in owner.HandZone)
                    if (Definitions.ContainsKey(card.Card.Id))
                        candidates.Add((card.Id, card[Residence], false));
            if (infuseInDeck)
                foreach (var card in owner.DeckZone)
                    if (Definitions.ContainsKey(card.Card.Id) || card.Card.HandProgress?.Mode == HandProgressMode.OwnerDeaths)
                        candidates.Add((card.Id, 0, true));

            if (candidates.Count == 0) return;
            var game = owner.Game;
            int fallenAttack = Math.Max(0, fallen.AttackDamage);

            for (int i = 0; i < candidates.Count; i++)
            {
                var item = candidates[i];
                if (!game.IdEntityDic.TryGetValue(item.EntityId, out var card)) continue;
                if (card.Controller != owner) continue;
                bool inHand = !item.FromDeck && card.Zone == owner.HandZone && card[Residence] == item.ResidenceGen;
                bool inDeck = item.FromDeck && infuseInDeck && card.Zone == owner.DeckZone;
                if (!inHand && !inDeck) continue;

                // Deck Infuse for unified HandProgressMode.OwnerDeaths cards (e.g., NX2_005, NX2_011).
                // Hand deaths for those cards are already handled by HandProgressRules.CaptureFriendlyDeath.
                if (inDeck && !Definitions.ContainsKey(card.Card.Id))
                {
                    var hp = card.Card.HandProgress;
                    if (hp?.Mode != HandProgressMode.OwnerDeaths) continue;
                    int hpRemaining = card[DeckProgress] == 0 ? hp.Initial : card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (hpRemaining <= 0) hpRemaining = hp.Initial;
                    hpRemaining--;
                    if (hpRemaining > 0)
                    {
                        card[DeckProgress] = 1;
                        card[GameTag.TAG_SCRIPT_DATA_NUM_1] = hpRemaining;
                    }
                    else
                    {
                        card[DeckProgress] = 0;
                        card[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        Upgrade(card, Cards.FromId(hp.TargetId), inHand: false, 0, null);
                    }
                    continue;
                }

                if (!Definitions.TryGetValue(card.Card.Id, out var def)) continue;
                if (def.Filter != null && !def.Filter(fallen)) continue;

                if (inDeck && card[DeckProgress] == 0)
                    ResetToPrinted(card, def);
                else if (inHand && card[Residence] == 0)
                {
                    ResetToPrinted(card, def);
                    card[Residence] = 1;
                }

                if (def.AttackSumEnchantId != null)
                    card[AttackSum] = card[AttackSum] + fallenAttack;

                int remaining = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (remaining <= 0) remaining = def.Threshold;
                remaining--;

                if (remaining > 0)
                {
                    if (inDeck) card[DeckProgress] = 1;
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining;
                    if (def.SecondStageOffset > 0)
                        card[GameTag.TAG_SCRIPT_DATA_NUM_2] = remaining + def.SecondStageOffset;
                    continue;
                }

                if (def.Endless)
                {
                    if (inDeck) card[DeckProgress] = 1;
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] = def.Threshold;
                    card[GameTag.TAG_SCRIPT_DATA_NUM_2] = Math.Max(6, card[GameTag.TAG_SCRIPT_DATA_NUM_2]) + 1;
                    continue;
                }

                int bonusAttack = card[AttackSum];
                card[AttackSum] = 0;
                card[DeckProgress] = 0;
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                Upgrade(card, Cards.FromId(def.TargetId), inHand, bonusAttack, def.AttackSumEnchantId);
            }
        }

        private static void Upgrade(IPlayable card, Card target, bool inHand, int bonusAttack, string attackSumEnchantId)
        {
            if (target == null) return;
            var owner = card.Controller;
            var old = card.Card;

            if (inHand)
            {
                owner.HandZone.Auras.ForEach(a => a.DeApply(card));
            }
            var attachments = card.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
            if (card is Playable playable) playable.ResetCost();
            foreach (var tag in old.Tags.Keys.Except(target.Tags.Keys).ToArray())
                if (tag != GameTag.COST && card.NativeTags.ContainsKey(tag)) card[tag] = 0;

            var retained = card.AppliedEnchantments?.ToList();
            var result = Generic.ChangeEntityBlock(owner, card, target, false);
            result.AppliedEnchantments = retained;
            foreach (var e in attachments.Where(e => result.AppliedEnchantments?.Contains(e) == true))
                e.RebindCardStateTarget(result);

            result[DeckProgress] = 0;
            result[AttackSum] = 0;
            result[GameTag.TAG_SCRIPT_DATA_NUM_1] = target[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (target[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0)
                result[GameTag.TAG_SCRIPT_DATA_NUM_2] = target[GameTag.TAG_SCRIPT_DATA_NUM_2];
            if (inHand && Definitions.ContainsKey(target.Id))
                result[Residence] = checked(result[Residence] + 1);
            else if (!inHand)
                result[Residence] = 0;

            if (target.Type == CardType.MINION && result is Minion minion)
            {
                result.NativeTags.Remove(GameTag.ATK);
                result.NativeTags.Remove(GameTag.HEALTH);
                minion.AttackDamage = target.ATK;
                minion.BaseHealth = target.Health;
                foreach (var attachment in attachments)
                {
                    var enchant = attachment.Card.Power?.Enchant;
                    if (enchant == null) continue;
                    for (int i = 0; i < enchant.Effects.Length; i++)
                    {
                        var effect = enchant.Effects[i];
                        if (effect.Tag != GameTag.ATK && effect.Tag != GameTag.HEALTH) continue;
                        if (enchant.UseScriptTag && i < 2)
                            effect = effect.ChangeValue(i == 1 && attachment.ScriptTag2 >= 0 ? attachment.ScriptTag2 : attachment.ScriptTag1);
                        effect.ApplyTo(result);
                    }
                }
            }

            if (bonusAttack > 0 && !string.IsNullOrEmpty(attackSumEnchantId))
                Generic.AddEnchantmentBlock(owner.Game, Cards.FromId(attackSumEnchantId), result, result,
                    num1: bonusAttack, num2: bonusAttack);

            if (inHand && owner.Game.History && owner.Game.PowerHistory?.Enabled == true)
            {
                var change = owner.Game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>()
                    .LastOrDefault(e => e.Entity.Id == result.Id);
                if (change != null)
                {
                    foreach (var tag in old.Tags.Keys.Union(target.Tags.Keys))
                        change.Entity.Tags[tag] = target[tag];
                    change.Entity.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = result[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (result[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0)
                        change.Entity.Tags[GameTag.TAG_SCRIPT_DATA_NUM_2] = result[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    change.Entity.Tags[GameTag.COST] = result.Cost;
                    if (result is Minion current)
                    {
                        change.Entity.Tags[GameTag.ATK] = current.AttackDamage;
                        change.Entity.Tags[GameTag.HEALTH] = current.BaseHealth;
                    }
                    change.Entity.Tags[GameTag.CARD_ALTERNATE_COST] = (int)CostRules.PaymentKind(result);
                }
            }

            if (inHand) CostRules.RefreshHandAuras(owner.Game);
        }
    }
}
