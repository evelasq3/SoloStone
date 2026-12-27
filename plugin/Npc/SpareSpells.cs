using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

// The beam keeps few lines, so the chosen one can carry a spell that adds nothing while the same line without it was never
// built. This tries a finished line again without each of its spells. A spell is dropped when the turn ends in the same
// position anyway, or when the shorter line looks better at once and then also ranks better after the opponent's reply.
// Runs one simulation per step.
internal sealed class SpareSpells
{
    // The beam saw one roll of every random effect; a shorter line shifts the rolls, so it has to look better over several.
    private const int Samples = 4;
    private readonly FairBotState root;
    private readonly Func<FairBotState, double> evaluate;
    // Scores a line like a finalist; its last value is false when the line could not be scored.
    private readonly Func<TurnLine, IEnumerable<bool>> score;
    private readonly IEnumerator<bool> steps;
    // The line to play; the original one until a shorter one is proven. END_TURN is not part of it.
    internal TurnLine Line { get; private set; }

    internal SpareSpells(FairBotState root, TurnLine line, Func<FairBotState, double> evaluate, Func<TurnLine, IEnumerable<bool>> score)
    { this.root = root; this.evaluate = evaluate; this.score = score; Line = line; steps = Trim().GetEnumerator(); }
    internal static bool Applies(FairFacts facts, IReadOnlyList<BotAction> line) => line.All(a => a.Type != PlayerTaskType.CHOOSE)
        && line.Any(a => a.Type == PlayerTaskType.PLAY_CARD);
    // False when done.
    internal bool Step() => steps.MoveNext();

    private IEnumerable<bool> Trim()
    {
        var full = new Replay(); foreach (var _ in Play(full, root, Line.Actions, -1)) yield return true;
        if (full.End == null) yield break;
        // False while the line still carries the score of a longer one, without the card that stayed in hand.
        bool current = true;
        for (int at = Line.Actions.Count - 1; at >= 0; at--) {
            if (Line.Actions[at].Type != PlayerTaskType.PLAY_CARD) continue;
            // An earlier spell may be there to draw out a Secret that would stop a later one.
            if (!full.Spells[at] || root.Facts.OpponentSecretCount > 0 && full.Spells.Skip(at + 1).Any(s => s)) continue;
            int card = Line.Actions[at].Source;
            // Neither comparison below would see what it does later.
            if (full.End.WaitsUnseen(card)) continue;
            var without = new Replay(); foreach (var _ in Play(without, root, Line.Actions, at)) yield return true;
            if (without.End == null) continue;
            // A full hand would burn the next draw.
            bool kept = without.End.Facts.Own.Hand.Any(c => c.EntityId == card) && without.End.Facts.Own.Hand.Count < 10;
            var shorter = new TurnLine { State = without.End, Actions = without.Actions, Completed = true, EndTurnAction = Line.EndTurnAction,
                Value = Line.Value, Preference = Line.Preference, Survival = Line.Survival, Resistance = Line.Resistance,
                FaceDamage = Line.FaceDamage, UnusedResources = Line.UnusedResources };
            if (kept && DeckPlanEvaluator.SameExceptCard(full.End, without.End, card)) { Line = shorter; full = without; current = false; continue; }
            double gain = evaluate(without.End) - evaluate(full.End);
            if (gain <= 0) continue;
            for (int i = 1; i < Samples && gain > 0; i++) {
                var seeded = root.WithArtificialSeed(i); var a = new Replay(); var b = new Replay();
                foreach (var _ in Play(a, seeded, Line.Actions, -1)) yield return true;
                foreach (var _ in Play(b, seeded, Line.Actions, at)) yield return true;
                gain = a.End == null || b.End == null ? 0 : gain + evaluate(b.End) - evaluate(a.End);
            }
            if (gain <= 0) continue;
            bool scored = false;
            if (!current) {
                // A copy, because running out of budget would leave it half scored.
                var again = new TurnLine { State = full.End, Actions = Line.Actions, Completed = true, EndTurnAction = Line.EndTurnAction, Preference = Line.Preference };
                foreach (bool done in score(again)) { scored = done; yield return true; }
                if (!scored) yield break;
                Line = again; current = true; scored = false;
            }
            foreach (bool done in score(shorter)) { scored = done; yield return true; }
            if (scored && TurnLine.Rank(new[] { Line, shorter }).First() == shorter) { Line = shorter; full = without; }
        }
    }
    private sealed class Replay
    {
        internal FairBotState End; // null when the line cannot be played like this
        internal List<BotAction> Actions = new List<BotAction>();
        internal List<bool> Spells = new List<bool>();
    }
    private static IEnumerable<bool> Play(Replay replay, FairBotState state, IReadOnlyList<BotAction> line, int skip)
    {
        for (int i = 0; i < line.Count; i++) {
            if (i == skip) continue;
            if (line[i].Type == PlayerTaskType.END_TURN) break;
            var legal = RollOrder.Legal(state, line[i]); if (legal == null) yield break;
            var card = state.Facts.Own.Hand.FirstOrDefault(c => c.EntityId == legal.Source);
            replay.Spells.Add(legal.Type == PlayerTaskType.PLAY_CARD && card != null && card.Type == CardType.SPELL);
            replay.Actions.Add(legal);
            state = RollOrder.Try(state, legal); yield return true;
            if (state == null || state.HasPendingChoice) yield break;
        }
        replay.End = state;
    }
}
