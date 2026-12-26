using System.Reflection;
using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class EventTraceProof
{
    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    // Stable callback identity includes its owning entity, not runtime object hashes.
    private sealed class Recorder
    {
        private readonly Dictionary<object, int> targets = new(ReferenceEqualityComparer.Instance);
        internal readonly List<string> Lines = new();

        internal void Record(string channel, TriggerManager.TriggerHandler handler, int order)
        {
            object target = handler.Target;
            int identity = 0;
            if (target != null && !targets.TryGetValue(target, out identity))
                targets.Add(target, identity = targets.Count + 1);
            var owners = new List<string>();
            for (System.Type type = target?.GetType(); type != null; type = type.BaseType)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public |
                             BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(f => f.Name))
                {
                    object value = field.GetValue(target);
                    if (value is IEntity entity) owners.Add(field.Name + "=" + entity.Id);
                    else if (field.Name is "_sourceId" or "_ownerId") owners.Add(field.Name + "=" + value);
                }
            Lines.Add($"{channel}|{order}|{identity}:{handler.Method.DeclaringType.FullName}.{handler.Method.Name}|{string.Join(',', owners)}");
        }
    }

    private static void Attach(TriggerManager manager, Recorder recorder)
    {
        manager.Events.Trace = (value, handler, order) => recorder.Record(value.Channel, handler, order);
    }

    private static Game Create(long seed)
    {
        var cards = new[] { "EX1_007", "NEW1_019", "NEW1_020", "EX1_044", "CS2_122",
            "CS2_024", "EX1_277", "EX1_096", "CS2_029", "CS2_182" }.Select(Cards.FromId).ToArray();
        return new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = -1, Shuffle = true, SkipMulligan = true,
            Logging = false, History = true, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Range(0, 30).Select(i => cards[i % cards.Length]).ToList(),
            Player2Deck = Enumerable.Range(0, 30).Select(i => cards[(i + 3) % cards.Length]).ToList()
        });
    }

    private static void Advance(Game game, PolicyRandom policy)
    {
        var legal = game.CurrentPlayer.Options().OrderBy(t => (int)t.PlayerTaskType)
            .ThenBy(t => t.Source?.Id ?? 0).ThenBy(t => t.Target?.Id ?? 0)
            .ThenBy(t => t is PlayCardTask play ? play.ZonePosition : 0).ThenBy(t => t.ChooseOne).ToList();
        Check(legal.Count > 0 && game.Process(legal[policy.Index(legal.Count)]), "trace game accepts legal action");
    }

    private sealed class RunResult
    {
        internal Game Game, Clone;
        internal Recorder Recorder, CloneRecorder;
        internal int ParentCountAfterClone; // recorder line count captured at the clone boundary
        internal int CloneCountBeforeParentResume; // clone recorder line count captured when the parent resumes
    }

    // Plays one seeded game. At step 30 the game pauses, an exact clone is taken and (with tracing)
    // continued to completion before the parent resumes, so cross-leaks in both directions are observable.
    private static RunResult Play(long seed, bool trace)
    {
        Game game = Create(seed);
        var recorder = new Recorder();
        if (trace) Attach(game.TriggerManager, recorder);
        game.StartGame();
        var policy = new PolicyRandom((ulong)seed);
        var result = new RunResult { Game = game, Recorder = recorder };
        int steps = 0;
        while (game.State != State.COMPLETE && steps < 2000)
        {
            Advance(game, policy);
            steps++;
            if (steps == 30)
            {
                result.Clone = game.CloneExact(history: true);
                result.CloneRecorder = new Recorder();
                if (trace) Attach(result.Clone.TriggerManager, result.CloneRecorder);
                result.ParentCountAfterClone = recorder.Lines.Count;
                break;
            }
        }
        Check(game.State != State.COMPLETE, "trace game reaches the clone boundary within bound");
        Check(result.Clone != null, "trace game exercises clone");
        var clonePolicy = new PolicyRandom((ulong)seed ^ 1234);
        steps = 0;
        while (result.Clone.State != State.COMPLETE && steps++ < 2000) Advance(result.Clone, clonePolicy);
        Check(result.Clone.State == State.COMPLETE, "trace clone terminates");
        if (trace)
        {
            Check(recorder.Lines.Count == result.ParentCountAfterClone,
                "continuing the clone appends nothing to the parent recorder");
            result.CloneCountBeforeParentResume = result.CloneRecorder.Lines.Count;
        }
        steps = 0;
        while (game.State != State.COMPLETE && steps++ < 2000) Advance(game, policy);
        Check(game.State == State.COMPLETE, "trace game terminates");
        if (trace)
        {
            Check(result.CloneRecorder.Lines.Count == result.CloneCountBeforeParentResume,
                "resuming the parent appends nothing to the clone recorder");
        }
        return result;
    }

    private static string Shas(RunResult run) =>
        $"history={Canonical.Sha(Canonical.History(run.Game))}\nstate={Canonical.Sha(Canonical.RecordedState(run.Game))}\n" +
        $"clone={Canonical.Sha(Canonical.History(run.Clone))}\ncloneState={Canonical.Sha(Canonical.RecordedState(run.Clone))}\n";

    private static void CheckWellFormed(List<string> lines, string label)
    {
        Check(lines.Count > 0, label + " records at least one callback");
        foreach (string line in lines)
        {
            string[] parts = line.Split('|');
            Check(parts.Length == 4, label + " line has four fields");
            Check(parts[0].Length > 0, label + " line has a non-empty channel");
            Check(int.TryParse(parts[1], out int order) && order >= 0, label + " line has a non-negative order");
            string[] idMethod = parts[2].Split(':', 2);
            Check(idMethod.Length == 2 && int.TryParse(idMethod[0], out int identity) && identity >= 0 &&
                idMethod[1].Contains('.'), label + " line has an identity:Type.Method callback");
        }
    }

    internal static void Run()
    {
        long[] seeds = { 1, 19, 42, 123 };
        foreach (long seed in seeds)
        {
            RunResult traced = Play(seed, true);
            RunResult repeated = Play(seed, true);
            RunResult untraced = Play(seed, false);

            CheckWellFormed(traced.Recorder.Lines, $"seed {seed} parent trace");
            CheckWellFormed(traced.CloneRecorder.Lines, $"seed {seed} clone trace");

            // Attaching TriggerManager callbacks must never alter simulation state or RNG.
            Check(Shas(traced) == Shas(untraced), $"seed {seed} trace on/off invariance");

            // Determinism: identical callback traces and hashes across repeated traced runs.
            Check(traced.Recorder.Lines.SequenceEqual(repeated.Recorder.Lines), $"seed {seed} parent trace determinism");
            Check(traced.CloneRecorder.Lines.SequenceEqual(repeated.CloneRecorder.Lines), $"seed {seed} clone trace determinism");
            Check(Shas(traced) == Shas(repeated), $"seed {seed} history/clone SHA determinism");

            // Clone isolation was asserted inside Play (zero callbacks leak in either direction).
            Check(traced.ParentCountAfterClone > 0 && traced.CloneCountBeforeParentResume > 0,
                $"seed {seed} both parent and clone record callbacks around the boundary");
        }
        Console.WriteLine("PASS seeded games terminate with clone exercise; trace on/off and run-to-run determinism " +
            "of history/clone SHAs and callback traces; well-formed callback lines; zero parent/clone callback leaks at the clone boundary");
    }
}
