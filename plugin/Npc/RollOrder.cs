using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

// The beam simulates every random effect with one fixed roll, so it cannot see that an attack made after the roll may still
// react to it, nor that an attack made first may remove a bad target from the roll. For a finished line that attacks before
// its last play, this compares that order with "plays first, attacks after" over several artificial seeds and keeps the
// better average, unless the opponent's replies to it win more often. Runs one simulation per step.
internal sealed class RollOrder
{
    private const int Samples = 8;
    private const double Margin = .01;
    // Rolls whose end is compared after the reply, which costs far more than the position itself.
    private const int Replies = 4;
    private readonly FairBotState root;
    private readonly Func<FairBotState, double> evaluate;
    // Like SpareSpells: its last value is false when the line could not be scored.
    private readonly Func<TurnLine, IEnumerable<bool>> score;
    private readonly bool risky;
    private readonly IEnumerator<bool> steps;
    // The order to play; the original one until a better one is proven.
    internal IReadOnlyList<BotAction> Line { get; private set; }
    // Of the new order over the compared rolls; null when no reply wins or none was compared.
    internal double? Survival { get; private set; }

    // risky: some reply to the line wins, so an order that cannot be compared on every roll is not worth the risk.
    internal RollOrder(FairBotState root, IReadOnlyList<BotAction> line, Func<FairBotState, double> evaluate,
        Func<TurnLine, IEnumerable<bool>> score = null, bool risky = false)
    { this.root = root; this.evaluate = evaluate; this.score = score; this.risky = risky; Line = line; steps = Compare(line).GetEnumerator(); }
    // Hidden secrets are not simulated, and an attack may be there to test for one.
    internal static bool Applies(FairFacts facts, IReadOnlyList<BotAction> line) => facts.OpponentSecretCount == 0
        && line.All(a => a.Type != PlayerTaskType.CHOOSE) && line.Take(LastPlay(line)).Any(TurnLine.IsAttack);
    // False when done.
    internal bool Step() => steps.MoveNext();

    private static int LastPlay(IReadOnlyList<BotAction> line)
    {
        for (int i = line.Count - 1; i >= 0; i--)
            if (!TurnLine.IsAttack(line[i]) && line[i].Type != PlayerTaskType.END_TURN) return i;
        return 0;
    }
    private IEnumerable<bool> Compare(IReadOnlyList<BotAction> line)
    {
        // The reordered line must be playable, with positions resolved on the board it will really meet. An attack the
        // simulated roll makes illegal is left out, together with END_TURN: the turn is planned again there.
        var attacks = line.Where(TurnLine.IsAttack).ToList(); var reordered = new List<BotAction>(); var state = root;
        foreach (var action in line.Where(a => !TurnLine.IsAttack(a) && a.Type != PlayerTaskType.END_TURN).Concat(attacks)) {
            var legal = Legal(state, action); var next = legal == null ? null : Try(state, legal);
            yield return true;
            if (next == null && TurnLine.IsAttack(action)) continue;
            // A drawn card is no roll to attack around: it differs in every sample and may itself change the plan.
            // After a choice the turn is planned again, so nothing behind it can be compared.
            if (next == null || next.HasPendingChoice || next.Facts.Own.DeckCount < state.Facts.Own.DeckCount) yield break;
            reordered.Add(legal); state = next;
        }
        var end = line[line.Count - 1];
        if (end.Type == PlayerTaskType.END_TURN && reordered.Count == line.Count - 1) reordered.Add(end);
        int split = LastPlay(line) + 1;
        var orders = new[] {
            new Order { Fixed = line.Take(split).ToList(), Attacks = line.Skip(split).Where(TurnLine.IsAttack).ToList() },
            new Order { Fixed = reordered.Where(a => !TurnLine.IsAttack(a) && a.Type != PlayerTaskType.END_TURN).ToList(), Attacks = attacks } };
        // Sample 0 is the roll the beam saw; it only sets what each order expects.
        for (int i = 0; i <= Samples; i++) {
            var seed = i == 0 ? root : root.WithArtificialSeed(i);
            foreach (var order in orders) foreach (var _ in Play(seed, order, i == 0)) yield return true;
            if (orders.Any(o => o.Failed)) yield break;
        }
        // Without a roll the search already compared both orders, with replies.
        if (!orders[1].Rolled || orders[1].Total <= orders[0].Total + Margin * Samples) yield break;
        if (score != null) {
            double before = 0, after = 0; int rolls = 0; bool compared = true;
            for (; rolls < Replies; rolls++) {
                // The new order first: when it survives every reply, the old one cannot be safer on this roll.
                var survival = new[] { 1d, 1d };
                for (int o = 1; o >= 0 && compared && (o == 1 || survival[1] < 1); o--) {
                    var last = orders[o].Ends[rolls]; var play = last.Facts.Own.PlayState;
                    if (play != PlayState.PLAYING) { survival[o] = play == PlayState.WON ? 1 : 0; continue; }
                    var tried = new TurnLine { State = last, Actions = (o == 0 ? line : reordered).ToList(), Completed = true };
                    compared = false; foreach (bool done in score(tried)) { compared = done; yield return true; }
                    if (compared) survival[o] = tried.Survival ?? 1;
                }
                // Out of budget: a new order that dies on this roll still counts, against an old one taken as safe.
                if (!compared && survival[1] >= 1) break;
                before += survival[0]; after += survival[1];
                if (!compared) { rolls++; break; }
            }
            if (rolls == 0 || risky && !compared || after < before - 1e-9) yield break;
            if (after < rolls) Survival = after / rolls;
        }
        Line = reordered;
    }
    private sealed class Order
    {
        internal List<BotAction> Fixed, Attacks;
        internal string Expected;
        internal double Bias, Total;
        internal bool Failed, Rolled;
        internal readonly List<FairBotState> Ends = new List<FairBotState>();
    }
    // Like the pilot, an order keeps its remaining attacks while the roll is the expected one and otherwise chooses them again.
    // What that new choice gains on the expected roll is only this evaluation disagreeing with the full search: subtracted.
    private IEnumerable<bool> Play(FairBotState state, Order order, bool expected)
    {
        order.Failed = true;
        foreach (var action in order.Fixed) {
            var legal = Legal(state, action); if (legal == null) continue;
            state = Try(state, legal); yield return true;
            if (state == null || state.HasPendingChoice) yield break;
        }
        string key = GoldenPublicKey.For(state); if (expected) order.Expected = key;
        order.Rolled |= key != order.Expected;
        double follow = 0, choose = 0;
        if (key == order.Expected) {
            var after = state;
            foreach (var attack in order.Attacks) {
                var legal = Legal(after, attack); if (legal == null) continue;
                after = Try(after, legal); yield return true;
                if (after == null || after.HasPendingChoice) yield break;
            }
            follow = evaluate(after); if (!expected) order.Ends.Add(after);
        }
        if (expected || key != order.Expected) {
            choose = evaluate(state);
            while (state.CanExpand) {
                FairBotState top = null;
                foreach (var attack in state.Actions.Where(TurnLine.IsAttack).ToList()) {
                    var next = Try(state, attack); yield return true;
                    if (next == null) continue;
                    if (next.HasPendingChoice) yield break;
                    double v = evaluate(next);
                    if (v > choose) { choose = v; top = next; }
                }
                if (top == null) break;
                state = top;
            }
            if (!expected) order.Ends.Add(state);
        }
        if (expected) order.Bias = Math.Max(0, choose - follow);
        else order.Total += key == order.Expected ? follow : choose - order.Bias;
        order.Failed = false;
    }
    internal static BotAction Legal(FairBotState state, BotAction action) => !state.CanExpand ? null
        : state.Actions.FirstOrDefault(action.Equals) ?? state.Actions.LastOrDefault(a => a.WithoutPosition == action.WithoutPosition);
    internal static FairBotState Try(FairBotState state, BotAction action)
    {
        try { return state.Apply(action); }
        catch (Exception e) when (FairHistory.IsPrivate(e)) { return null; }
        catch (SimulationFailureException e) { state.ReportFault(e); return null; }
    }
}
