using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    public static class TradeRules
    {
        private static readonly Dictionary<int, Action<Game, Controller, IPlayable>> BeforeDrawHandlers =
            new Dictionary<int, Action<Game, Controller, IPlayable>>();
        private static readonly Dictionary<int, Action<Game, Controller, IPlayable>> AfterDrawHandlers =
            new Dictionary<int, Action<Game, Controller, IPlayable>>();
        private static readonly CardDefinitionSet TradeDiscoverMinions = new CardDefinitionSet();

        public static void RegisterBeforeDraw(int dbfId, Action<Game, Controller, IPlayable> handler) =>
            BeforeDrawHandlers[dbfId] = handler ?? throw new ArgumentNullException(nameof(handler));

        public static void RegisterAfterDraw(int dbfId, Action<Game, Controller, IPlayable> handler) =>
            AfterDrawHandlers[dbfId] = handler ?? throw new ArgumentNullException(nameof(handler));

        public static void DeclareTradeDiscover(Card minionCard)
        {
            if (minionCard == null) throw new ArgumentNullException(nameof(minionCard));
            TradeDiscoverMinions.Add(minionCard);
        }

        internal static void OnTradedBeforeDraw(Game game, Controller controller, IPlayable source)
        {
            if (source != null && BeforeDrawHandlers.TryGetValue(source.Card.AssetId, out var handler))
                handler(game, controller, source);
        }

        internal static void OnTradedAfterDraw(Game game, Controller controller, IPlayable source)
        {
            if (source != null && AfterDrawHandlers.TryGetValue(source.Card.AssetId, out var handler))
                handler(game, controller, source);
        }

        internal static readonly Action<Game, Controller, IEntity, IPlayable, TaskStack> DiscoverDrawContinuation = DrawChosenFromDeck;
        private static readonly ISimpleTask JaxonDrawChosen = new CustomTask(DiscoverDrawContinuation);

        private static void DrawChosenFromDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable traded = stack?.Playables?.FirstOrDefault();
            if (target != null && target.Zone == controller.DeckZone)
                Generic.Draw(controller, target);
            OnTradedAfterDraw(game, controller, traded);
            game.DeathProcessingAndAuraUpdate();
        }

        internal static bool TryDiscoverReplacement(Game game, Controller controller, IPlayable source)
        {
            if (TradeDiscoverMinions.IsEmpty || controller.Choice != null) return false;
            var jaxon = controller.BoardZone.Interactable.FirstOrDefault(m =>
                !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed && TradeDiscoverMinions.Includes(m.Card));
            if (jaxon == null) return false;

            var remaining = controller.DeckZone.Where(p => p.Id != source.Id).ToList();
            if (remaining.Count == 0 && controller.DeckZone.Count > 0)
                remaining.Add(controller.DeckZone[0]);
            if (remaining.Count == 0) return false;

            var picks = new List<int>(Math.Min(3, remaining.Count));
            while (picks.Count < 3 && remaining.Count > 0)
            {
                var pick = remaining[game.Random.Next(remaining.Count)];
                picks.Add(pick.Id);
                remaining.RemoveAll(p => p.Card.Identity == pick.Card.Identity);
            }

            Generic.CreateChoice(controller, jaxon, ChoiceType.GENERAL, ChoiceAction.STACK, picks);
            if (controller.Choice == null)
                return false;
            controller.Choice.AddToStack(source.Id);
            controller.Choice.AfterChooseTask = JaxonDrawChosen;
            game.Facts.MarkDiscover(controller.Choice);
            return true;
        }
    }
}
