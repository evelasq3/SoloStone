using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// Schedule TSV fields: ID, deck 1, deck 2, seed, first seat, neural seat, strength, opponent skill.
internal static class NeuralPolicyBench
{
    private static double Now() => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency;

    internal static int Run(string schedule, string log, string pool, IDictionary<string, NpcDeckEntry> decks,
        SkillCatalog skills, Func<NpcDeckEntry, NpcDeckEntry, int, int, Game> makeGame, ClassicBrainSource brain)
    {
        const string header = "id\tdeck1\tdeck2\tseed\tfirst\tneural_seat\tstrength\topponent_skill\twinner\tturns\tmoves"
            + "\tneural_moves\tweakening\truntime_fallbacks\tsoft_stops\tsearch_ms\tmedian_ms\tp95_ms\tmulligan_fallback\tfallback_reasons";
        var rows = File.ReadLines(schedule).Where(line => line.Length != 0 && !line.StartsWith("#")).ToArray();
        var known = File.Exists(log) ? new HashSet<string>(File.ReadLines(log).Skip(1).Select(r => r.Split('\t')[0])) : new HashSet<string>();
        _ = brain(out _); // load the shipped data before the first measured decision
        int failures = 0;
        using (var output = new StreamWriter(log, true) { AutoFlush = true })
        {
            if (output.BaseStream.Length == 0) output.WriteLine(header);
            foreach (var line in rows)
            {
                var fields = line.Split('\t');
                if (known.Contains(fields[0])) continue;
                try
                {
                    var pair = new[] { decks[fields[1]], decks[fields[2]] };
                    int seed = int.Parse(fields[3]), first = int.Parse(fields[4]), model = int.Parse(fields[5]) - 1;
                    int strength = int.Parse(fields[6]);
                    if (model < 0 || model > 1 || first < 1 || first > 2) throw new ArgumentException("Expected seat 1 or 2.");
                    var opponent = skills.Find(fields[7]) ?? throw new ArgumentException("Unknown opponent skill: " + fields[7]);
                    var request = NpcAiPolicy.Casual(pool, NpcAiPolicy.Neural, strength);
                    var game = makeGame(pair[0], pair[1], seed, first);
                    var seats = pair.Select((deck, i) => new Seat(game, i, deck,
                        i == model ? CasualOpponent.Skill(skills, strength) : opponent, seed,
                        i == model ? request : null, brain)).ToArray();
                    foreach (var seat in seats) seat.Mulligan(seed);
                    if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
                    int moves = 0;
                    while (game.State != State.COMPLETE && game.Turn <= 120 && moves < 1500)
                    {
                        int i = game.Player1.Choice != null ? 0 : game.Player2.Choice != null ? 1
                            : game.CurrentPlayer == game.Player1 ? 0 : 1;
                        int added = seats[i].Play();
                        if (added == 0) throw new InvalidOperationException("Active seat made no move.");
                        moves += added;
                    }
                    string winner = game.State != State.COMPLETE ? "unfinished" : game.Player1.PlayState == PlayState.WON ? "P1"
                        : game.Player2.PlayState == PlayState.WON ? "P2" : "tie";
                    output.WriteLine(string.Join("\t", line, winner, game.Turn, moves, seats[model].Metrics()));
                }
                catch (Exception error) when (!(error is OutOfMemoryException))
                {
                    failures++;
                    Console.Error.WriteLine(fields[0] + " " + error);
                }
            }
        }
        return failures == 0 ? 0 : 1;
    }

    private sealed class Seat
    {
        private readonly Game game;
        private readonly Controller player;
        private readonly NpcDeckEntry deck;
        private readonly DeckPlan plan;
        private readonly SkillProfile skill;
        private readonly NpcProfile profile;
        private readonly DeckStyle style;
        private readonly SkilledPilot heuristic;
        private readonly ClassicAiPilot neural;
        private readonly NpcAiTuning tuning;
        private readonly ClassicBrainSource brain;
        private readonly List<double> think = new List<double>();
        private readonly Dictionary<string, int> fallback = new Dictionary<string, int>();
        private NpcTurnRunner runner;
        private readonly int matchSeed;
        private int outTurn = -1;
        private int index, moves, neuralMoves, weakened, softStops, mulliganFallback, turn = -1;
        private double thinkBeforeTurn;

        internal Seat(Game game, int seat, NpcDeckEntry deck, SkillProfile skill, int seed, NpcAiRequest request, ClassicBrainSource brain)
        {
            this.game = game;
            player = seat == 0 ? game.Player1 : game.Player2;
            this.deck = deck;
            this.skill = skill;
            this.brain = brain;
            matchSeed = seed;
            style = NpcDeckLibrary.StyleFor(deck.Tags.Archetype);
            plan = AutoDeckPlan.Derive(deck);
            profile = new NpcProfile(deck.Id, 1, deck.Name, deck.Id, null, 0, NpcCatalog.All[0].Personality,
                skill.Budget, deck.EffectivePlanId, fixes: new AiFixes().ForSoftmax(skill.Temperature));
            heuristic = SkilledPilot.Wrap(profile, skill, seed, plan);
            if (request?.UseNeural != true) return;
            tuning = NpcAiPolicy.Tune(request);
            neural = new ClassicAiPilot(brain, tuning.Lines, tuning.SoftMilliseconds);
        }

        internal void Mulligan(int seed)
        {
            var view = new MulliganView(player.Choice.Choices.Select(id => new MulliganCard(id,
                game.IdEntityDic[id].Card.Id, game.IdEntityDic[id].Card.Cost)), player != game.FirstPlayer,
                deck.ExpandedCardIds(), player.Opponent.Hero.Card.Class);
            IReadOnlyList<int> keep = null;
            if (neural != null && !NpcAiPolicy.Weaken(StableSeed.Derive(seed, 0x4d554c4c), tuning.WeakeningPercent))
            {
                var snapshot = NeuralOpeningOffer.FromGame(game, player, player.Choice,
                    deck.ExpandedCardIds(), deck.Sideboards.ToDictionary(s => s.Owner,
                        s => s.Cards.SelectMany(c => Enumerable.Repeat(c.Id, c.Count)).ToArray()));
                var opening = new NeuralOpeningJob(snapshot, player.HeroClass, brain);
                // Headless play has no scene-loading interval. Give it the same opening computation window.
                SpinWait.SpinUntil(() => opening.Finished, (int)NeuralOpeningJob.WindowMilliseconds);
                keep = opening.Take(snapshot);
                if (keep == null) mulliganFallback++;
            }
            if (keep == null) keep = BotDriver.Mulligan(view, new SkilledMulligan(plan, skill,
                StableSeed.Derive(seed, SkilledPilot.StableHash(profile.Id), 0x4d554c)));
            Submit(ChooseTask.Mulligan(player, keep.ToList()));
        }

        internal int Play()
        {
            var before = moves;
            if (game.Turn == turn && runner != null) runner.Resume();
            else
            {
                turn = game.Turn;
                thinkBeforeTurn = 0;
                // The live runner retains measured node rate and search accounting across turns.
                runner = runner ?? new NpcTurnRunner(profile, "neural-policy-bench", Now,
                    () => game.State != State.COMPLETE && game.Turn == turn && player.Opponent.Choice == null
                        && (game.CurrentPlayer == player || player.Choice != null),
                    () =>
                    {
                        index++;
                        return new GoldenContext(turn, index, Seed, profile);
                    },
                    Begin, Fallback, Act, () => true, beginAgain: HandOff);
                runner.Start();
            }
            runner.RunSynchronously();
            thinkBeforeTurn = runner.ThinkWallMilliseconds;
            return moves - before;
        }

        private int Seed => unchecked(997 * game.Turn + index * 31);
        private List<PlayerTask> Tasks() => LocalBot.FilterTargets(player.Options());
        private FairBotState View() => heuristic.Options.FairViewFactory(game, player.PlayerId, Seed, style);

        private IGoldenDecisionJob Begin(GoldenContext context)
        {
            var tasks = Tasks();
            var forced = BotDriver.Forced(game, tasks, out var trace, heuristic.Options);
            if (forced != null)
            {
                var move = trace.PilotDecision;
                return new Ready(new GoldenDecision(move.Action, move.Value, move.Nodes, move.Depth, move.Stop.ToString(),
                    null, move.Candidates, trace.Kind));
            }
            var view = View();
            IGoldenDecisionJob job;
            if (neural == null || outTurn == game.Turn)
                job = heuristic.Begin(view, new GoldenContext(context.Turn, context.DecisionIndex, context.ArtificialSeed,
                    context.NpcProfile, heuristic.PublicInputs));
            else
            {
                var legal = tasks.Select(BotAction.From).ToArray();
                if (NpcAiPolicy.Weaken(NpcAiPolicy.DecisionSeed(matchSeed, context.Turn, context.DecisionIndex), tuning.WeakeningPercent))
                    job = new NeuralWeakeningJob(view, legal);
                else
                {
                    SeatMemory.AddTo(view, game);
                    job = neural.Begin(view, legal);
                }
            }
            return BackgroundDecisionJob.WrapIfEligible(job, false, true, reporter => view.FaultReporter = reporter, null);
        }

        // As in NativeMatch: the ordinary pilot plays the rest of a turn whose position the neural pilot cannot play.
        private bool HandOff(Exception error)
        {
            if (neural == null || outTurn == game.Turn) return false;
            outTurn = game.Turn;
            Count("handoff " + error.Message);
            return true;
        }

        private void Count(string why)
        {
            fallback.TryGetValue(why, out int count);
            fallback[why] = count + 1;
        }

        private GoldenDecision Fallback(string reason)
        {
            var tasks = Tasks();
            var forced = BotDriver.Forced(game, tasks, out var trace, heuristic.Options);
            var action = forced != null ? BotAction.From(forced) : reason == "action-limit"
                ? tasks.Where(t => t.PlayerTaskType == PlayerTaskType.END_TURN).Select(BotAction.From).FirstOrDefault() : null;
            string finish = null;
            if (action == null)
                action = FastFinish.Fallback(View(), tasks.Select(BotAction.From).ToArray(), reason,
                    () => runner.SpendFallbackNode(), out finish);
            return new GoldenDecision(action, 0, 0, 0, "Forced", reason, null,
                finish != null ? FastFinish.DriverKind : trace?.Kind ?? "fallback");
        }

        private void Act(GoldenDecision decision)
        {
            PlayerTask task;
            try { task = decision.Action.Resolve(Tasks()); }
            catch (InvalidOperationException)
            {
                decision = Fallback("stale-legal-action");
                task = decision.Action.Resolve(Tasks());
            }
            if (neural != null)
            {
                double latency = runner.ThinkWallMilliseconds - thinkBeforeTurn;
                if (decision.DriverKind == ClassicAiPilot.DriverKind)
                {
                    neuralMoves++;
                    think.Add(latency);
                    if (decision.Stop == "SoftClock") softStops++;
                }
                else if (decision.FallbackReason == ClassicAiPilot.PolicyWeakening) weakened++;
                else if (decision.FallbackReason != null)
                {
                    Count(decision.FallbackReason);
                    think.Add(latency);
                }
            }
            thinkBeforeTurn = runner.ThinkWallMilliseconds;
            Submit(task);
            if (decision.DriverKind != ClassicAiPilot.DriverKind && task.PlayerTaskType != PlayerTaskType.END_TURN)
                neural?.ObserveExternalAction();
            moves++;
        }

        private void Submit(PlayerTask task)
        {
            bool accepted;
            if (task is ChooseTask choice && game.Resolution.HasSuspendedEffect)
            {
                var pending = game.GetPendingDecisions().Single(q => q.ControllerId == player.Id);
                accepted = game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(pending.Id, player.Id, choice.Choices), out _);
            }
            else accepted = game.Process(task);
            if (!accepted) throw new InvalidOperationException("Rejected act: " + task);
        }

        internal string Metrics()
        {
            think.Sort();
            double Percentile(double at) => think.Count == 0 ? 0 : think[(int)Math.Ceiling(at * think.Count) - 1];
            return string.Join("\t", neuralMoves, weakened, fallback.Values.Sum(), softStops,
                think.Sum().ToString("F1", CultureInfo.InvariantCulture),
                Percentile(.5).ToString("F1", CultureInfo.InvariantCulture), Percentile(.95).ToString("F1", CultureInfo.InvariantCulture),
                mulliganFallback, string.Join(" | ", fallback.OrderBy(p => p.Key).Select(p => p.Key.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') + "=" + p.Value)));
        }
    }

    private sealed class Ready : IGoldenDecisionJob
    {
        internal Ready(GoldenDecision answer) { Result = answer; }
        public GoldenDecision Result { get; }
        public bool IsDone => true;
        public bool PlanReused => false;
        public string LethalResult => "unavailable";
        public void StepNode() { }
    }
}
