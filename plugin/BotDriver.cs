using EngineGame = SabberStoneCore.Model.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

public enum SearchStop { Terminal, Nodes, Clock, Depth, Exhausted, Forced }

public sealed class PilotDecision
{
    public BotAction Action;
    public double Value;
    public int Nodes, Depth;
    public SearchStop Stop;
    public IReadOnlyList<KeyValuePair<BotAction, double>> Candidates = new KeyValuePair<BotAction, double>[0];
    public static PilotDecision From(BotDecision decision) => new PilotDecision {
        Action = decision.Action, Value = decision.Value, Nodes = decision.Nodes, Depth = decision.Depth,
        Stop = decision.Stop, Candidates = decision.Candidates };
}

public sealed class DriverTrace
{
    public readonly string Kind, FallbackReason;
    public readonly PilotDecision PilotDecision;
    public DriverTrace(string kind, PilotDecision decision, string fallbackReason = null)
    { Kind = kind; PilotDecision = decision; FallbackReason = fallbackReason; }
    public static DriverTrace Forced(string kind, PlayerTask task) => new DriverTrace(kind,
        new PilotDecision { Action = BotAction.From(task), Stop = SearchStop.Forced });
}

public sealed class MulliganCard
{
    public readonly int EntityId, Cost;
    public readonly string CardId;
    public MulliganCard(int entityId, string cardId, int cost) { EntityId = entityId; CardId = cardId; Cost = cost; }
}

public sealed class MulliganView
{
    public readonly IReadOnlyList<MulliganCard> Offered;
    public readonly bool Coin;
    public readonly IReadOnlyList<string> OwnDeck;
    public readonly CardClass OpponentClass;
    public MulliganView(IEnumerable<MulliganCard> offered, bool coin, IEnumerable<string> ownDeck, CardClass opponentClass)
    { Offered = Array.AsReadOnly(offered.ToArray()); Coin = coin; OwnDeck = Array.AsReadOnly(ownDeck.ToArray()); OpponentClass = opponentClass; }
}

public abstract class MulliganPolicy
{
    public abstract IReadOnlyList<int> Keep(MulliganView view);
    public static readonly MulliganPolicy ReplaceAll = new Basic(false), KeepAll = new Basic(true);
    private sealed class Basic : MulliganPolicy
    {
        private readonly bool keep;
        internal Basic(bool keep) { this.keep = keep; }
        public override IReadOnlyList<int> Keep(MulliganView view) => keep
            ? view.Offered.Where(c => c.CardId != "GAME_005").Select(c => c.EntityId).ToArray() : new int[0];
    }
}

public sealed class RewindWeapon
{
    public readonly string CardId;
    public readonly int EntityId, Attack, Durability;
    internal RewindWeapon(SabberStoneCore.Model.Entities.Weapon weapon)
    { CardId = weapon.Card.Id; EntityId = weapon.Id; Attack = weapon.AttackDamage; Durability = weapon.Durability; }
}

public sealed class RewindView
{
    public readonly string SourceCardId;
    public readonly RewindWeapon OwnWeapon, OpponentWeapon;
    public readonly int KeepOptionId, RewindOptionId;
#if ENGINE_SOURCE
    internal RewindView(EngineGame game, SabberStoneCore.Model.Entities.Controller owner)
    {
        SourceCardId = game.Rewind.SourceCardId;
        OwnWeapon = owner.Hero.Weapon == null ? null : new RewindWeapon(owner.Hero.Weapon);
        var opponent = owner.PlayerId == game.Player1.PlayerId ? game.Player2 : game.Player1;
        OpponentWeapon = opponent.Hero.Weapon == null ? null : new RewindWeapon(opponent.Hero.Weapon);
        KeepOptionId = game.Rewind.KeepEntityId; RewindOptionId = game.Rewind.RewindEntityId;
    }
#endif
}

// Factories are host adapters; the search callback and Rewind policy receive value-only fair inputs.
public sealed class DriverOptions
{
    public Func<EngineGame, int, int, DeckStyle, FairBotState> FairViewFactory;
    public Func<RewindView, bool> Rewind;
    internal int LastEchoTurn = -1;
    internal string LastEchoCardId;
    internal (int OwnDeck, int OwnHand, int OwnBoard, int OppBoard, int OwnHp, int OwnArmor, int OppHp, int OppArmor, int Mana) LastEchoState;
    internal HashSet<string> BlockedEchoCards;
}

public static class BotDriver
{
    private static (int, int, int, int, int, int, int, int, int) PublicEchoState(SabberStoneCore.Model.Entities.Controller bot)
    {
        var opp = bot.Opponent;
        return (bot.DeckZone.Count, bot.HandZone.Count, bot.BoardZone.Count, opp.BoardZone.Count,
            bot.Hero.Health, bot.Hero.Armor, opp.Hero.Health, opp.Hero.Armor, bot.RemainingMana);
    }
    // A run boss has no NPC profile, so no golden pilot builds its view: it searches a view that removes the player's
    // Secrets (counted, as the ladder pilot's view does) and tracks its own deck, which keeps its own Secrets live. One
    // instance per match: the own-deck ledger grows with the game. Without it, any Secret made the view throw and the
    // boss fell back to ending its turn.
    public static DriverOptions ForBoss()
    {
        var fair = new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true };
        return new DriverOptions { FairViewFactory = (game, owner, seed, style) => FairBotState.Create(game, owner, seed, style, fair) };
    }

    internal static BotAction BoundedFallback(FairBotState state, IEnumerable<BotAction> legal, Func<bool> spend)
        => BoundedFallback(state, legal, spend, out bool _);
    internal static BotAction BoundedFallback(FairBotState state, IEnumerable<BotAction> legal, Func<bool> spend, out bool complete)
        => BoundedFallback(state, legal, spend, out complete, out _);
    // complete: every non-END_TURN candidate was evaluated without truncation or exhausting validation (false: the result may be an unevaluated END_TURN).
    internal static BotAction BoundedFallback(FairBotState state, IEnumerable<BotAction> legal, Func<bool> spend, out bool complete,
        out IReadOnlyList<KeyValuePair<BotAction, double>> compared, bool requireUsableTemporaryAttack = false)
    {
        var job = new BoundedFallbackJob(state, legal, requireUsableTemporaryAttack: requireUsableTemporaryAttack);
        while (!job.IsDone && spend()) job.StepNode();
        complete = job.IsDone && !job.Truncated && !job.ValidationExhausted; compared = job.Compared;
        return job.Result;
    }
    // Only the live host checks the deadline; the shared driver never reads a clock.
    public static (PlayerTask Task, DriverTrace Trace) Timeout(PlayerTask endTurn)
    {
        if (endTurn.PlayerTaskType != PlayerTaskType.END_TURN) throw new ArgumentException("Timeout requires END_TURN.", nameof(endTurn));
        return (endTurn, DriverTrace.Forced("timeout", endTurn));
    }
    public static IReadOnlyList<int> Mulligan(MulliganView view, MulliganPolicy policy)
    {
        var keeps = policy.Keep(view).ToArray();
        var offered = new HashSet<int>(view.Offered.Where(c => c.CardId != "GAME_005").Select(c => c.EntityId));
        if (keeps.Distinct().Count() != keeps.Length || keeps.Any(id => !offered.Contains(id)))
            throw new InvalidOperationException("Mulligan policy returned an unoffered or duplicate card.");
        return Array.AsReadOnly(keeps);
    }

    // Controller.Options only covers the active player. An attack triggered by a Secret
    // can leave its owner owing a choice in the middle of the other player's turn.
    internal static List<PlayerTask> Options(SabberStoneCore.Model.Entities.Controller bot)
    {
        var choice = bot.Choice;
        if (choice != null && bot != bot.Game.CurrentPlayer && bot.Game.State == State.RUNNING &&
            (choice.ChoiceType == ChoiceType.GENERAL || choice.ChoiceType == ChoiceType.TARGET))
            return choice.Choices.Select(id => (PlayerTask)ChooseTask.Pick(bot, id)).ToList();
        return bot.Options();
    }

    // NativeMatch uses the same forced paths before starting its legacy turn/search clocks.
    internal static PlayerTask Forced(EngineGame game, List<PlayerTask> tasks, out DriverTrace trace, DriverOptions options = null)
    {
        trace = null;
#if ENGINE_SOURCE
        var keep = LocalBot.RewindKeep(tasks);
        if (keep != null)
        {
            var task = keep;
            if (options?.Rewind != null)
            {
                var view = new RewindView(game, keep.Controller);
                int selected = options.Rewind(view) ? view.KeepOptionId : view.RewindOptionId;
                task = tasks.OfType<ChooseTask>().Single(t => t.Choices.Count == 1 && t.Choices[0] == selected);
            }
            trace = DriverTrace.Forced("rewind", task); return task;
        }
        if (tasks.Count > 0 && tasks[0] is ChooseTask pick && pick.Controller != pick.Game.CurrentPlayer
            && pick.Controller.Choice?.ChoiceType != ChoiceType.MULLIGAN)
        {
            var answer = game.GetSelectorAnswer();
            var task = answer?.ControllerId == pick.Controller.Id
                ? tasks.OfType<ChooseTask>().FirstOrDefault(t => t.Choices.Contains(answer.SelectedOptionIds[0])) ?? pick
                : pick;
            trace = DriverTrace.Forced("off-turn choice", task);
            return task;
        }
#endif
        // An adventure boss's autocast Hero Power (AI_MUST_PLAY, e.g. Dungeon Run's Bink the Burglar: Coin) is used whenever it
        // can be, before anything else. Only adventure and brawl Hero Powers carry the tag; class Hero Powers never do.
        // Infinite Toki restarts at the first opportunity. Search copies suppress resets, so use her legal option directly.
        var timeline = tasks.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            t.Source?.Card.Id == "GILA_BOSS_48t" && t.Controller.Hero.Card.Id == "GILA_BOSS_48h");
        if (timeline != null) { trace = DriverTrace.Forced("alternate timeline", timeline); return timeline; }
        var mustPlay = tasks.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target == null
            && t.Controller.Hero.HeroPower.Card[GameTag.AI_MUST_PLAY] == 1);
        if (mustPlay != null) { trace = DriverTrace.Forced("must-play hero power", mustPlay); return mustPlay; }
        return null;
    }

    public static (PlayerTask Task, DriverTrace Trace) Decide(EngineGame game, int botId, DeckStyle style,
        Func<FairBotState, PilotDecision> search, ref int decisionIndex, DriverOptions options = null,
        List<PlayerTask> tasks = null, Func<PlayerTask, bool> nativeActionEnabled = null)
    {
        var bot = game.Player1.PlayerId == botId ? game.Player1 : game.Player2;
        if (bot.PlayerId != botId) throw new ArgumentOutOfRangeException(nameof(botId));
        bool headless = tasks == null;
        if (tasks == null)
        {
#if ENGINE_SOURCE
            // Options warms mutable engine caches; headless callers must not mutate the authoritative game.
            var copy = game.CloneExact();
            tasks = (copy.Player1.PlayerId == botId ? copy.Player1 : copy.Player2).Options();
#else
            tasks = bot.Options();
#endif
        }
        // Exact-clone options have the current decision token; bind only the chosen task to authority,
        // without warming authoritative option caches or returning a task owned by the disposable clone.
        PlayerTask ForGame(PlayerTask task)
        {
            if (!headless || task.Game == game) return task;
            task.Game = game;
            task.Controller = task.Controller.PlayerId == game.Player1.PlayerId ? game.Player1 : game.Player2;
            if (task.Source != null) task.Source = game.IdEntityDic[task.Source.Id];
#if ENGINE_SOURCE
            if (task.ActionTarget != null) task.ActionTarget = game.IdEntityDic[task.ActionTarget.Id];
#else
            if (task.Target != null) task.Target = (SabberStoneCore.Model.Entities.ICharacter)game.IdEntityDic[task.Target.Id];
#endif
            return task;
        }
        if (nativeActionEnabled != null) tasks = tasks.Where(nativeActionEnabled).ToList();
        tasks = LocalBot.FilterTargets(tasks);
        if (options != null)
        {
            if (options.LastEchoTurn != game.Turn)
            {
                options.LastEchoTurn = game.Turn;
                options.LastEchoCardId = null;
                options.BlockedEchoCards?.Clear();
            }
            else if (options.LastEchoCardId != null && PublicEchoState(bot) == options.LastEchoState)
            {
                (options.BlockedEchoCards ?? (options.BlockedEchoCards = new HashSet<string>(StringComparer.Ordinal))).Add(options.LastEchoCardId);
                options.LastEchoCardId = null;
            }
            if (options.BlockedEchoCards != null && options.BlockedEchoCards.Count > 0)
            {
                var filtered = tasks.Where(t => !(t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source != null
                    && t.Source[GameTag.GHOSTLY] == 1 && options.BlockedEchoCards.Contains(t.Source.Card.Id))).ToList();
                if (filtered.Count > 0) tasks = filtered;
            }
        }
        FairBotState state = null;
        try
        {
            var forced = Forced(game, tasks, out var trace, options);
            if (forced != null) return (ForGame(forced), trace);
            // Seed for the search's simulated copy of the game (including its draws for cards it cannot see). Built only from
            // public counters (turn and the caller's decision index), and the formula matches the live match in NativeMatch, so
            // headless runs and replays make the same draws as the live bot. Change the constants in both places together.
            int seed = unchecked(997 * game.Turn + ++decisionIndex * 31);
            state = options?.FairViewFactory == null ? FairBotState.Create(game, botId, seed, style)
                : options.FairViewFactory(game, botId, seed, style);
            var decision = search(state);
            state.ReportAllDiscarded();
            var task = decision.Action.Resolve(tasks);
            if (options != null)
            {
                if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source != null && task.Source[GameTag.GHOSTLY] == 1)
                {
                    options.LastEchoTurn = game.Turn;
                    options.LastEchoCardId = task.Source.Card.Id;
                    options.LastEchoState = PublicEchoState(bot);
                }
                else options.LastEchoCardId = null;
            }
            return (ForGame(task), new DriverTrace("search", decision));
        }
        catch (Exception error)
        {
            var original = error is SimulationFailureException wrapped ? wrapped.InnerException : error;
            string reason = original.GetType().Name + ":" + original.Message;
            PlayerTask task = null; int fallbackAttempts = 0;
            IReadOnlyList<KeyValuePair<BotAction, double>> compared = new KeyValuePair<BotAction, double>[0];
            if (state != null) {
                try { task = BoundedFallback(state, tasks.Select(BotAction.From), () => { if (fallbackAttempts >= 16) return false; fallbackAttempts++; return true; }, out bool _, out compared).Resolve(tasks); }
                catch (Exception fallbackError) when (!(fallbackError is OutOfMemoryException)) { state.FaultReporter?.Invoke("fallback-evaluation-fault=" + fallbackError.GetType().Name); }
            }
#if ENGINE_SOURCE
            // First-valid descriptor selection is an emergency policy, never a search restriction.
            if (task == null) {
                var answer = game.GetSelectorAnswer();
                if (answer != null) task = ChooseTask.Pick(game.ControllerById(answer.ControllerId), answer.SelectedOptionIds[0]);
            }
#endif
            task = task ?? tasks.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.END_TURN) ?? LocalBot.Choose(tasks);
            return (ForGame(task), new DriverTrace("fallback", new PilotDecision { Action = BotAction.From(task), Stop = SearchStop.Forced, Nodes = fallbackAttempts, Candidates = compared }, reason));
        }
    }
}

// Same bounded one-ply policy as emergency fallback, prepared before expensive lethal search.
internal sealed class BoundedFallbackJob : INodeJob
{
    private readonly FairBotState state;
    private readonly BotAction[] actions;
    private int index;
    private readonly double passValue;
    private double value;
    private readonly List<KeyValuePair<BotAction, double>> compared = new List<KeyValuePair<BotAction, double>>();
    // What this policy scored so far, for the decision log.
    internal IReadOnlyList<KeyValuePair<BotAction, double>> Compared => compared;
    internal BotAction Result { get; private set; }
    internal bool SkippedAction { get; private set; }
    internal bool ScoredAction { get; private set; }
    internal int Nodes { get; private set; }
    internal bool Truncated { get; }
    internal bool ValidationExhausted { get; private set; }
    public bool IsDone => pendingValidator == null && index == actions.Length;
    private readonly bool zeroDoomed;
    private readonly bool requireUsableTemporaryAttack;
    private readonly DeckPlanEvaluator evaluator;
    private int validationBudget = FastFinish.MaxValidationSimulations;
    private BotAction pendingAction;
    private FairBotState pendingNext;
    private FastFinish.AttackSelectionJob pendingValidator;
    internal BoundedFallbackJob(FairBotState state, IEnumerable<BotAction> legal, bool zeroDoomed = false,
        bool requireUsableTemporaryAttack = false, DeckPlanEvaluator evaluator = null)
    {
        this.state = state; this.zeroDoomed = zeroDoomed;
        this.requireUsableTemporaryAttack = requireUsableTemporaryAttack;
        this.evaluator = evaluator;
        var allowed = new HashSet<BotAction>(legal);
        var ordered = state.OrderedActions.Where(allowed.Contains).GroupBy(a => a.WithoutPosition).Select(g => g.First()).ToArray();
        Result = ordered.FirstOrDefault(a => a.Type == PlayerTaskType.END_TURN);
        passValue = Result == null ? double.NegativeInfinity : ScoreState(state);
        value = passValue;
        if (Result != null) compared.Add(new KeyValuePair<BotAction, double>(Result, value));
        if (Result == null) Result = ordered.First();
        var candidates = ordered.Where(a => a.Type != PlayerTaskType.END_TURN).ToArray();
        Truncated = candidates.Length > 16;
        actions = candidates.Take(16).ToArray();
    }
    private double ScoreState(FairBotState target) => evaluator != null ? target.Evaluate(evaluator) : target.FallbackValue(zeroDoomed);
    public void StepNode()
    {
        if (IsDone) return;
        if (pendingValidator != null)
        {
            validationBudget--;
            Nodes++;
            pendingValidator.Step();
            if (pendingValidator.IsDone)
            {
                var action = pendingAction; var next = pendingNext; var chosen = pendingValidator.Result;
                pendingValidator = null; pendingAction = null; pendingNext = null;
                if (chosen?.Source == action.Target) ScoreAction(action, next);
            }
            else if (validationBudget <= 0)
            {
                ValidationExhausted = true;
                pendingValidator = null; pendingAction = null; pendingNext = null;
            }
            return;
        }
        var current = actions[index++];
        Nodes++;
        try
        {
            var next = state.Apply(current);
            if (requireUsableTemporaryAttack && current.Type == PlayerTaskType.PLAY_CARD && current.Target != 0
                && next.ExpiringAttack(current.Target) > state.ExpiringAttack(current.Target))
            {
                if (validationBudget <= 0) { ValidationExhausted = true; return; }
                var validator = FastFinish.BeginAttackSelection(next, next.Actions);
                if (!validator.IsDone)
                {
                    pendingAction = current; pendingNext = next; pendingValidator = validator;
                    return;
                }
                if (validator.Result?.Source != current.Target) return;
            }
            ScoreAction(current, next);
        }
        catch (Exception error) when (FairHistory.IsPrivate(error)) { SkippedAction = true; }
        catch (SimulationFailureException error) { SkippedAction = true; state.ReportFault(error); }
    }
    private void ScoreAction(BotAction action, FairBotState next)
    {
        try
        {
            var card = TurnManaSetup.PlayedCard(state.Facts, action);
            if (TurnManaSetup.IsSetup(card) && !TurnManaSetup.ImmediatePayoff(state.Facts, next.Facts, card)) return;
            double score = ScoreState(next);
            compared.Add(new KeyValuePair<BotAction, double>(action, score));
            ScoredAction = true;
            if (action.Type == PlayerTaskType.ACTIVATE_LOCATION)
            {
                var effectiveEval = (IStateEvaluator)evaluator ?? state.FallbackEvaluator;
                double perDurability = effectiveEval is DeckPlanEvaluator dpe ? dpe.LocationDurabilityCredit
                    : effectiveEval != null ? 0.0 : 3.0;
                var beforeLoc = state.Facts.Own.Locations.FirstOrDefault(l => l.EntityId == action.Source);
                int afterDur = beforeLoc == null ? 0
                    : (next.Facts.Own.Locations.FirstOrDefault(l => l.EntityId == action.Source)?.Durability ?? 0);
                int spentDur = beforeLoc != null ? Math.Max(0, beforeLoc.Durability - afterDur) : 0;
                double locationCredit = spentDur > 0 ? spentDur * perDurability : 0;
                // Only real locations that actually spend durability receive the durability refund; Underfel Rift spends none.
                bool better = Result?.Type == PlayerTaskType.END_TURN ? score + locationCredit > passValue + 1e-9
                    : Result?.Type == PlayerTaskType.ACTIVATE_LOCATION && locationCredit > 0 ? score > value
                    : score > Math.Max(passValue, value);
                if (better) { Result = action; value = score; }
                return;
            }
            if (action.Type == PlayerTaskType.ACTIVATE_TITAN)
            {
                if (score > Math.Max(passValue, value) + 1e-9) { Result = action; value = score; }
                return;
            }
            if (action.Type == PlayerTaskType.LAUNCH_STARSHIP)
            {
                if (score > Math.Max(passValue, value)) { Result = action; value = score; }
                return;
            }
            if (score > Math.Max(passValue, value)) { Result = action; value = score; }
        }
        catch (Exception error) when (FairHistory.IsPrivate(error)) { SkippedAction = true; }
        catch (SimulationFailureException error) { SkippedAction = true; state.ReportFault(error); }
    }
}
