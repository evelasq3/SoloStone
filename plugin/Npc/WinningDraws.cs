using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

// The search sees one sampled or masked card per draw, not that others still in the own deck would win at once, and it ranks
// a line with any losing reply below every line without one. For a finished turn that leaves a draw unused, this counts the cards
// that win right after it and draws when that chance is worth more than the added risk. Without such a card it changes nothing.
// Runs one simulation per step.
internal sealed class WinningDraws
{
    // Share of games the bot won from self-play positions it survived: what living on is worth next to winning now.
    private const double WinIfAlive = .44;
    // One card rarely deals more than this; it only decides whether counting is worth the time.
    private const int CardReach = 12;
    private const int LethalNodes = 80;
    private readonly FairBotState root;
    private readonly TurnLine line;
    private readonly Func<TurnLine, IEnumerable<bool>> score;
    private readonly IEnumerator<bool> steps;
    // The line up to and including the draw, or null to end the turn as planned. The turn is planned again with the new card.
    internal IReadOnlyList<BotAction> Line { get; private set; }

    // score: like SpareSpells, its last value is false when the line could not be scored.
    internal WinningDraws(FairBotState root, TurnLine line, Func<TurnLine, IEnumerable<bool>> score)
    { this.root = root; this.line = line; this.score = score; steps = Search().GetEnumerator(); }
    internal static bool Applies(FairFacts facts, IReadOnlyList<BotAction> line) => facts.OwnDeckKnowledge.Count > 0
        && facts.Own.DeckCount > 0 && line.All(a => a.Type != PlayerTaskType.CHOOSE);
    // False when done.
    internal bool Step() => steps.MoveNext();

    internal static bool WorthDrawing(double winNow, double survivalAfter, double survivalBefore) =>
        winNow > 0 && winNow + (1 - winNow) * WinIfAlive * survivalAfter > WinIfAlive * survivalBefore;

    private IEnumerable<bool> Search()
    {
        var end = root; var played = new List<BotAction>();
        foreach (var action in line.Actions.Where(a => a.Type != PlayerTaskType.END_TURN)) {
            var legal = RollOrder.Legal(end, action); end = legal == null ? null : RollOrder.Try(end, legal); yield return true;
            // The turn is planned again after a draw or a choice anyway.
            if (end == null || end.HasPendingChoice || end.Facts.Own.DeckCount < root.Facts.Own.DeckCount) yield break;
            played.Add(legal);
        }
        var facts = end.Facts;
        if (!end.CanExpand || facts.Own.DeckCount == 0 || facts.Opponent.EffectiveLife
            > DeckPlanEvaluator.PublicFaceDamage(facts.Own, facts.Opponent, facts.CurrentPlayerId) + CardReach) yield break;
        double best = 0;
        foreach (var draw in end.Actions.Where(a => a.Type != PlayerTaskType.END_TURN && !TurnLine.IsAttack(a))
            .GroupBy(a => a.WithoutPosition).Select(g => g.First()).ToList()) {
            var after = RollOrder.Try(end, draw); yield return true;
            if (after == null || after.HasPendingChoice || !after.CanExpand || after.Facts.Own.DeckCount >= facts.Own.DeckCount) continue;
            int winning = 0, most = 0;
            foreach (var card in facts.OwnDeckKnowledge) {
                // Not every play can draw every card: Sense Demons finds only Demons.
                var filled = end.WithDeckOf(card.Key); var taken = RollOrder.Try(filled, draw); yield return true;
                if (taken == null || taken.HasPendingChoice || !taken.CanExpand) continue;
                var drawn = taken.DrawnSince(filled); if (drawn.Length == 0) continue;
                var known = taken.WithDrawnCard(card.Key, drawn);
                var plays = known.OrderedActions.Where(a => a.Source == drawn[0]).ToArray(); yield return true;
                if (plays.Length == 0) continue;
                var lethal = new LethalJob(known, LethalNodes, null, plays);
                while (!lethal.IsDone) { lethal.StepNode(); yield return true; }
                if (lethal.Result.Outcome == LethalOutcome.Found) { winning += card.Value; most = Math.Max(most, drawn.Length); }
            }
            if (winning == 0) continue;
            double chance = 1 - Math.Pow(1 - Math.Min(1, winning / (double)facts.Own.DeckCount), most);
            var tried = new TurnLine { State = after, Actions = played.Concat(new[] { draw }).ToList(), Completed = true, EndTurnAction = line.EndTurnAction };
            bool scored = false; foreach (bool done in score(tried)) { scored = done; yield return true; }
            if (!scored) continue;
            double survival = tried.Survival ?? 1, total = chance + (1 - chance) * WinIfAlive * survival;
            if (total > best && WorthDrawing(chance, survival, line.Survival ?? 1)) { best = total; Line = tried.Actions; }
        }
    }
}
