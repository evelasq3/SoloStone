using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Definition callbacks hold no live state; eligible initial sources carry their saved phase.</summary>
    public static class StartOfGameRules
    {
        public const GameTag Pending = (GameTag)32600;
        /// <summary>A run's loadout card (AddLoadout): both players are shown it, so the opponent AI's fair view may keep it.
        /// Any other set-aside Start of Game card (an unchosen Discover option) stays private.</summary>
        public const GameTag Loadout = (GameTag)32603;
        internal const GameTag StartingHand = (GameTag)32604;
        internal const GameTag ReservedForOpening = (GameTag)32606;
        public static bool IsInternalTag(GameTag tag) => tag == Pending || tag == Loadout || tag == StartingHand || tag == ReservedForOpening;
        private static readonly Dictionary<int, (Action<IPlayable> Effect, Func<Controller,bool> Eligible, int Priority)>
            Definitions = new Dictionary<int, (Action<IPlayable>, Func<Controller,bool>, int)>();

        private static readonly Dictionary<int, Action<IPlayable>> PreDeal = new Dictionary<int, Action<IPlayable>>();

        private static readonly HashSet<int> NeverOpening = new HashSet<int>();
        private static readonly CardDefinitionSet OpeningExclusions = new CardDefinitionSet();
        private static readonly CardDefinitionSet OpeningUpgrades = new CardDefinitionSet();

        internal static void ExcludeFromOpening(Card card) => OpeningExclusions.Add(card);
        internal static void PrioritizeOpeningUpgrade(Card enchantment) => OpeningUpgrades.Add(enchantment);

        /// <param name="neverOpening">Self-removing source: never dealt in an opening hand or mulligan replacement.</param>
        public static void Declare(Card card, Action<IPlayable> effect, Func<Controller,bool> eligible = null, int priority = 0,
            bool neverOpening = false)
        {
            Definitions.Add(card.AssetId, (effect, eligible, priority));
            if (neverOpening) NeverOpening.Add(card.AssetId);
        }

        /// <summary>Register a preparatory reservation pass for an already declared card. Runs after
        /// initial eligibility capture; it may reserve physical deck cards without moving them.</summary>
        internal static void DeclarePreDeal(Card card, Action<IPlayable> prepare)
        {
            if (!HasEffect(card)) throw new ArgumentException("A pre-deal callback requires a Start of Game definition.", nameof(card));
            PreDeal.Add(card.AssetId, prepare ?? throw new ArgumentNullException(nameof(prepare)));
        }

        // Scripted passives use the same staged source, priority and visibility as other loadout cards.
        internal static void DeclareLoadoutPower(Card card, int priority = 0) => Declare(card, RunLoadoutPower, priority: priority);

        private static void RunLoadoutPower(IPlayable source)
        {
            var game = source.Game;
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Enqueue(source.Power.PowerTask, source.Controller, source, null);
                game.ProcessTasks();
            }
            finally { game.TaskQueue.EndEvent(); }
        }

        public static bool HasEffect(Card card) => card != null && Definitions.ContainsKey(card.AssetId);

        internal static void ApplyChosenPassive(IPlayable source)
        {
            if (!Definitions.TryGetValue(source.Card.AssetId, out var definition))
                throw new InvalidOperationException("Chosen passive " + source.Card.Id + " declares no Start of Game effect.");
            // The chosen treasure and its effects are public. Keep unchosen Discover options private.
            source.NativeTags.Remove(Generic.PrivateDecisionOfferTag);
            source[Loadout] = 1;
            if (source.Game.History)
                source.Game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.ShowEntity(source));
            definition.Effect(source);
        }

        /// <summary>Run modes' loadout (Dungeon Run's passive treasures): each card is set aside for its owner before the
        /// deal and resolves with the other Start of Game sources after both mulligans. A card without a declared Start of
        /// Game effect would do nothing, so it is refused.</summary>
        public static void AddLoadout(Controller owner, IReadOnlyList<string> cardIds)
            => AddLoadout(owner, cardIds, null, null);

        internal static void AddLoadout(Controller owner, IReadOnlyList<string> cardIds, IReadOnlyList<int> runSlots,
            List<(IPlayable Card, int Slot)> slottedCards)
        {
            if (runSlots != null && runSlots.Count != cardIds?.Count)
                throw new ArgumentException("Run passive slot IDs must match the starting loadout.");
            if (cardIds == null) return;
            for (int index = 0; index < cardIds.Count; index++)
            {
                string id = cardIds[index];
                Card card = Cards.FromId(id);
                if (!Definitions.TryGetValue(card.AssetId, out var definition))
                    throw new InvalidOperationException("Loadout card " + id + " declares no Start of Game effect.");
                IPlayable source = Entity.FromCard(owner, card, new EntityData { [GameTag.ZONE] = (int)Zone.SETASIDE }, owner.SetasideZone);
                if (runSlots != null) slottedCards.Add((source, runSlots[index]));
                source[Pending] = definition.Eligible == null || definition.Eligible(owner) ? 1 : -1;
                source[Loadout] = 1;
            }
        }

        /// <summary>Only for debug scenario staging between the deal and MainBegin.</summary>
        public static bool Stage(IPlayable source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source.Zone != source.Controller.DeckZone)
                throw new ArgumentException("Start of Game source must be in its controller's deck.", nameof(source));
            if (!Definitions.TryGetValue(source.Card.AssetId, out var definition))
                throw new ArgumentException("Card has no Start of Game definition: " + source.Card.Id, nameof(source));
            // The entity indexer clamps -1 to zero; read the saved phase without that clamp.
            if (!source.NativeTags.TryGetValue(Pending, out int pending) || pending == 0)
            {
                source[Pending] = definition.Eligible == null || definition.Eligible(source.Controller) ? 1 : -1;
                if (source[Pending] == 1 && PreDeal.TryGetValue(source.Card.AssetId, out var prepare)) prepare(source);
            }
            return source[Pending] == 1;
        }

        internal static void Capture(Game game)
        {
            foreach (var owner in new[]{game.Player1,game.Player2})
                foreach (var source in owner.DeckZone)
                    if (source[Pending] == 0 && Definitions.TryGetValue(source.Card.AssetId,out var definition))
                        source[Pending] = definition.Eligible == null || definition.Eligible(owner) ? 1 : -1;
            // Make reservations only after every original source has captured eligibility. A reservation is
            // a saved entity tag, not a physical deck change; mulligan and other initial effects share the deck.
            foreach (var owner in new[] { game.Player1, game.Player2 })
                foreach (var source in owner.DeckZone.Where(e => e[Pending] == 1).ToArray())
                    if (PreDeal.TryGetValue(source.Card.AssetId, out var prepare)) prepare(source);
        }

        /// <summary>Opening/mulligan pick that skips pending self-removing sources (data/rules-evidence/start-of-game/
        /// sog-timing-broxigar.yaml); null keeps the ordinary draw when no such source is in the deck.</summary>
        internal static IPlayable OpeningPick(Controller c)
        {
            if (!c.DeckZone.Any(Excluded)) return null;
            var candidates = c.DeckZone.Where(e => !Excluded(e)).ToArray();
            if (candidates.Length == 0) return null;
            return c.DeckZone.DrawWithRandom ? candidates[c.Game.Random.Next(candidates.Length)] : candidates[candidates.Length-1];
        }

        /// <summary>Only excluded sources remain: deal nothing rather than an excluded card.</summary>
        internal static bool OpeningBlocked(Controller c) => c.DeckZone.Any(Excluded) && c.DeckZone.All(Excluded);

        internal static bool Excluded(IPlayable e) => e[ReservedForOpening] != 0 || e[Pending] == 1 && NeverOpening.Contains(e.Card.AssetId)
            || !OpeningExclusions.IsEmpty && OpeningExclusions.Includes(e.Card);

        internal static IPlayable PickForDeal(Controller owner)
        {
            if (!OpeningUpgrades.IsEmpty)
                foreach (var card in owner.DeckZone)
                    if (!Excluded(card) && card.AppliedEnchantments?.Exists(e => OpeningUpgrades.Includes(e.Card)) == true)
                        return card;
            return OpeningPick(owner);
        }

        /// <summary>Runs in MainBegin: retail lands Start of Game effects after both mulligans, before MAIN_READY
        /// (data/rules-evidence/start-of-game/sog-timing-generic.yaml). Eligibility stays captured before the deal.</summary>
        internal static void Resolve(Game game)
        {
            var sources = game.IdEntityDic.Values.Where(e=>e[Pending] == 1)
                .OrderBy(e=>Definitions[e.Card.AssetId].Priority)
                .ThenBy(e=>e.Controller == game.FirstPlayer ? 0 : 1).ThenBy(e=>e.Id).ToArray();
            // Ordinary legacy games must keep their post-mulligan queue timing.
            if (sources.Length > 0) game.ProcessTasks();
            foreach (var source in sources)
            {
                source[Pending] = -1;
                if (game.History) game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.BlockStart(
                    BlockType.TRIGGER,source.Id,"",-1,0,effectIndex:-1));
                Definitions[source.Card.AssetId].Effect(source);
                game.ProcessTasks();
                if (game.History) game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.BlockEnd());
            }
        }

    }
}
