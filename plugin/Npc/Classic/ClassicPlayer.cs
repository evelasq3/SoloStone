using System;
using System.Collections.Generic;
using System.IO;

namespace SoloStone.ClassicAi
{
    // Inside the namespace, so that these names win over the game client's own global types (Card, Entity, ...).
    using SabberStoneCore.Enums;
    using static SoloStone.ClassicAi.ClassicCards;

    // The Classic model owns its seat’s search state. Live games step it exclusively on the NPC worker.
    internal sealed class ClassicPlayer
    {
        // Set once by the host (plugin: embedded resources; tests: files).
        internal static Func<TextReader> OpenNetwork { get; set; }
        internal static Func<string> ReadDecks { get; set; }      // the text of classic-decks-v1.json
        internal static Func<string> ReadArenaDecks { get; set; } // the text of arena-classic-decks-v1.json
        internal static Func<TextReader> OpenMulligan { get; set; } // classic-ai-mulligan.txt

        private const int DeckSize = 30;

        private readonly int lines;
        private readonly ClassicSearch search;
        private readonly ClassicBelief belief;
        private readonly ClassicMulligan mulligan;
        private readonly ClassicSim position = new ClassicSim();
        private readonly int[] actions = new int[ClassicSim.MaxActions];
        private readonly bool[] usable = new bool[ClassicSim.MaxActions];
        private int turn = -1;

        private ClassicPlayer(int lines, bool arena)
        {
            this.lines = lines;
            Load();
            search = new ClassicSearch(ClassicNet.Shared(OpenNetwork));
            mulligan = ClassicMulligan.Shared(OpenMulligan);
            belief = arena ? new ClassicBelief(ReadArenaDecks, true) : new ClassicBelief(ReadDecks);
        }

        // lines: how many search lines one decision may use. Throws if a network or the deck lists cannot be read, or
        // the Classic card catalog is not loaded; the networks themselves are read once per process.
        // arena: the opponent's deck was drafted, so hidden cards are guessed from the Arena lists.
        internal static ClassicPlayer Create(int lines, bool arena = false) => new ClassicPlayer(lines, arena);

        // For tests: a belief like a player's own.
        internal static ClassicBelief Belief() => new ClassicBelief(ReadDecks);

        // Starts a decision. Null and a reason when the AI cannot play this position: a card it has no rules for
        // ("unknown card <id>"), not this seat's turn, or no legal move. Only the latest decision of a player is valid.
        internal ClassicDecision Begin(FairBotState view, out string reason)
        {
            var game = view.FingerprintGame;
            var facts = view.Facts;
            if (game.FormatType != FormatType.FT_CLASSIC) { reason = "not a Classic match"; return null; }
            int seat = game.Player1.PlayerId == facts.Own.PlayerId ? 0 : 1;
            var options = view.NeuralActions ?? view.OrderedActions;
            if (options.Length == 0) { reason = "no legal move in the view"; return null; }
            reason = ClassicBridge.Read(game, position, seat, facts.OpponentSecretCount, facts.OwnDeckKnowledge, view.Memory?.Coin ?? -1);
            if (reason != null) return null;
            if (position.Current != seat) { reason = "not this seat's turn"; return null; }

            int count = position.LegalActions(actions);
            var moves = new BotAction[count];
            int found = 0;
            for (int k = 0; k < count; k++)
            {
                moves[k] = ClassicBridge.Find(game, position, actions[k], options);
                usable[k] = moves[k] != null;
                if (usable[k]) found++;
            }
            if (found == 0) { reason = "no move of the simulator is legal in the view"; return null; }

            // The tree is kept within one turn.
            if (turn != game.Turn) search.Forget();
            turn = game.Turn;
            belief.Update(position, seat);
            // The search's dice come from the visible position, never from the game's seed.
            int seed = (int)(ClassicSearch.Key(position, seat) & 0x3FFFFFFF);
            search.Begin(position, belief, actions, usable, count, lines, seed);
            return new ClassicDecision(search, position, actions, moves);
        }

        // Entity ids of the opening cards to keep, chosen by the mulligan network. If it cannot judge the offer (a card
        // newer than its file, a list it cannot read), what costs 3 or less is kept. The Coin is never one of them.
        internal IReadOnlyList<int> Mulligan(IGoldenMulliganView view, CardClass ownClass)
        {
            var offered = new List<GoldenMulliganCard>();
            foreach (var card in view.Offered)
                if (!TryIndex(card.CardId, out short entry) || entry != GAME_005) offered.Add(card);
            int seat = view.HasCoin ? 1 : 0;
            int chosen = offered.Count <= 4 && ReadOpening(view, ownClass, offered, seat)
                ? mulligan.Keep(OpeningList(seat), Offer(seat), position.P[1 - seat].Class, seat) : -1;
            var keep = new List<int>();
            for (int i = 0; i < offered.Count; i++)
                if (chosen < 0 ? offered[i].Cost <= 3 : (chosen >> i & 1) != 0) keep.Add(offered[i].EntityId);
            return keep;
        }

        // The offered cards of the position ReadOpening made: in the hand, ahead of the Coin.
        private short[] Offer(int seat)
        {
            var me = position.P[seat];
            var offer = new short[me.HandCount - seat];
            for (int i = 0; i < offer.Length; i++) offer[i] = me.Hand[i].Card;
            return offer;
        }

        // What the mulligan network reads as the own deck: the whole list, the offered cards included, once each.
        internal short[] OpeningList(int seat)
        {
            var me = position.P[seat];
            var offer = Offer(seat);
            var list = new short[me.DeckCount + offer.Length];
            Array.Copy(me.Deck, list, me.DeckCount);
            Array.Copy(offer, 0, list, me.DeckCount, offer.Length);
            return list;
        }

        // The position before the first turn, the first player in seat 0.
        private bool ReadOpening(IGoldenMulliganView view, CardClass ownClass, List<GoldenMulliganCard> offered,
            int seat)
        {
            position.Clear();
            var me = position.P[seat]; var other = position.P[1 - seat];
            me.Class = (byte)ownClass;
            other.Class = (byte)view.OpponentClass;
            me.Power = HeroPowers.OfClass(ownClass);
            other.Power = HeroPowers.OfClass(view.OpponentClass);
            var opening = view as NeuralOpeningOffer;
            if (opening != null && (opening.RemainingDeckIds == null || opening.OwnDeckIds.Count != DeckSize))
                return false;
            foreach (string id in opening?.RemainingDeckIds ?? view.OwnDeckIds)
            {
                if (!TryIndex(id, out short entry) || me.DeckCount >= me.Deck.Length) return false;
                me.Deck[me.DeckCount++] = entry;
            }
            foreach (var card in offered)
            {
                if (!TryIndex(card.CardId, out short entry)) return false;
                me.Hand[me.HandCount++] = new HeldCard { Id = card.EntityId, Card = entry };
                // The list may or may not still hold the offered cards: a whole list does, and they leave the deck.
                if (opening == null && me.DeckCount + me.HandCount > DeckSize) Take(me, entry);
            }
            Array.Sort(me.Deck, 0, me.DeckCount);
            int theirs = seat == 0 ? 4 : 3;
            for (int i = 0; i < theirs; i++)
                other.Hand[other.HandCount++] = new HeldCard { Card = ClassicBridge.Hidden };
            other.DeckCount = DeckSize - theirs;
            var second = position.P[1];
            second.Hand[second.HandCount++] = new HeldCard { Card = GAME_005, Public = true };
            return true;
        }

        private static void Take(Side x, short card)
        {
            int at = Array.IndexOf(x.Deck, card, 0, x.DeckCount);
            if (at < 0) return;
            x.DeckCount--;
            Array.Copy(x.Deck, at + 1, x.Deck, at, x.DeckCount - at);
        }
    }

    // One decision, searched a line at a time.
    internal sealed class ClassicDecision
    {
        private readonly ClassicSearch search;
        private readonly ClassicSim position;
        private readonly int[] actions;
        private readonly BotAction[] moves;      // the view's action for each of them, or null

        internal ClassicDecision(ClassicSearch search, ClassicSim position, int[] actions, BotAction[] moves)
        {
            this.search = search; this.position = position; this.actions = actions; this.moves = moves;
        }

        internal bool IsDone => search.IsDone;
        internal void Step() => search.Step();                       // one search line
        internal BotAction Best => moves[search.Best()];             // legal in the view at any time after Begin
        internal double Win => search.Win;                           // 0..1
        internal int Lines => search.Lines;                          // lines searched
        internal string Text => ClassicBridge.Describe(position, actions[search.Best()]);      // for the log
    }
}
