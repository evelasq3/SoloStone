using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

internal static class Program
{
    private static int Main()
    {
        try
        {
            NativeFxTelemetry.Run();
            BoardCornerHookSmoke.Run();
            SpellStartupGuardSmoke.Run();
            TitanPipsSmoke.Run();
            WeaponDurabilityGateSmoke.Run();
            BigCardLoadRecoverySmoke.Run();
            CardVisualGuardsSmoke.Run();
            // The sub-spell pin reads the client's own library and the plugin built against it (run.py builds the plugin when a client is set up).
            if (File.Exists(PinnedSubSpellHooks.ClientLibrary) && File.Exists(PinnedSubSpellHooks.BuiltPlugin)) PinnedSubSpellHooks.Run();
            else Console.WriteLine("SKIP pinned sub-spell hooks: needs the client's Assembly-CSharp.dll (run.py --client) and the plugin built against it");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

// Native fixture: cancellation is a ref output, including when native execution throws.
internal sealed class InputManager
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void DropHeldSpellLikeCard(object card, object entity, ref bool cancelDrop)
    {
        cancelDrop = true;
        if (entity is Exception error) throw error;
    }
}

// Native fixture: models Spell's state and finished-callback lifecycle (without inventing same-state rejection).
internal class Spell
{
    private FixtureState m_activeStateType;
    private readonly List<Action> finishedCallbacks = new List<Action>();
    private readonly List<Action<Spell, FixtureState>> stateStartedCallbacks = new List<Action<Spell, FixtureState>>();
    internal bool m_finished;
    internal PowerTaskList m_taskList;
    internal int ForceDeactivates;
    internal string Name = "Spell";
    internal bool HasDeathState = true;
    internal FixtureState State => m_activeStateType;
    public override string ToString() => Name;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual bool IsValidSpellTarget(Entity ent) => ent != null && !ent.Enchantment;
    public bool HasUsableState(FixtureState state) => state != FixtureState.Death || HasDeathState;
    internal void AddFinishedCallback(Action callback) => finishedCallbacks.Add(callback);
    internal void AddStateStartedCallback(Action<Spell, FixtureState> callback) => stateStartedCallbacks.Add(callback);
    internal void RemoveStateStartedCallback(Action<Spell, FixtureState> callback) => stateStartedCallbacks.Remove(callback);
    internal void ClearCallbacks() { finishedCallbacks.Clear(); stateStartedCallbacks.Clear(); }
    protected void FireStateStarted(FixtureState prevState)
    {
        foreach (var callback in stateStartedCallbacks.ToArray()) callback(this, prevState);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void ChangeStateImpl(FixtureState state) { m_activeStateType = state; }
    public virtual void ChangeState(FixtureState state)
    {
        var prev = m_activeStateType;
        bool enteringActionFromNonAction = state == FixtureState.Action && m_activeStateType != FixtureState.Action;
        ChangeStateImpl(state);
        if (state == FixtureState.None)
        {
            m_finished = false;
            return;
        }
        if (state == FixtureState.Idle) FireStateStarted(prev);
        // Native ActivateState(ACTION) calls ChangeState(ACTION) even when repeated; if a prior
        // ACTION already finished without resetting to NONE, OnAction does not re-fire completion.
        if (enteringActionFromNonAction || (state == FixtureState.Action && !m_finished))
        {
            OnAction(prev);
        }
    }
    protected virtual void OnAction(FixtureState prevState)
    {
        FireStateStarted(prevState);
        m_finished = true;
        var callbacks = finishedCallbacks.ToArray();
        finishedCallbacks.Clear();
        foreach (var callback in callbacks) callback();
    }
    public bool IsActive() => m_activeStateType != FixtureState.None;
    public void ForceDeactivate()
    {
        ForceDeactivates++;
        var callbacks = finishedCallbacks.ToArray();
        finishedCallbacks.Clear();
        m_finished = false;
        m_activeStateType = FixtureState.None;
        foreach (var callback in callbacks) callback();
    }
    public bool ActivateState(FixtureState state)
    {
        ChangeState(state);
        return true;
    }
    internal readonly List<UnityEngine.GameObject> Targets = new List<UnityEngine.GameObject>();
    [MethodImpl(MethodImplOptions.NoInlining)]
    protected virtual Card GetTargetCardFromPowerTask(int index, PowerTask task) => task?.Power as Card;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void AddTarget(UnityEngine.GameObject go) { if (go != null) Targets.Add(go); }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void AddTargets(List<UnityEngine.GameObject> targets) { if (targets != null) Targets.AddRange(targets); }
    [MethodImpl(MethodImplOptions.NoInlining)]
    protected virtual void AddTargetFromMetaData(int metaDataIndex, Card targetCard)
    {
        if (targetCard?.Actor != null || targetCard != null)
            AddTarget(targetCard?.GameObj);
    }
    internal Card InvokeGetTargetCard(int index, PowerTask task) => GetTargetCardFromPowerTask(index, task);
    internal void InvokeAddTargetFromMetaData(int metaDataIndex, Card targetCard) => AddTargetFromMetaData(metaDataIndex, targetCard);
}

internal class SuperSpell : Spell
{
    protected readonly List<UnityEngine.GameObject> m_visualTargets = new List<UnityEngine.GameObject>();
    internal readonly Dictionary<int, int> m_visualToTargetIndexMap = new Dictionary<int, int>();
    internal readonly Dictionary<int, int> m_targetToMetaDataMap = new Dictionary<int, int>();
    private readonly List<int> m_createCardsInSetAside = new List<int>();
    internal List<int> SetAsideIds => m_createCardsInSetAside;

    public List<UnityEngine.GameObject> GetVisualTargets() => m_visualTargets;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void AddVisualTarget(UnityEngine.GameObject go) { if (go != null) m_visualTargets.Add(go); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public virtual void AddVisualTargets(List<UnityEngine.GameObject> targets) { if (targets != null) m_visualTargets.AddRange(targets); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    protected override void AddTargetFromMetaData(int metaDataIndex, Card targetCard)
    {
        int count = Targets.Count;
        m_targetToMetaDataMap[count] = metaDataIndex;
        AddTarget(targetCard?.GameObj);
    }

    internal void AddAllTargetsAsVisualTargets()
    {
        for (int i = 0; i < Targets.Count; i++)
        {
            int count = m_visualTargets.Count;
            m_visualToTargetIndexMap[count] = i;
            AddVisualTarget(Targets[i]);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GenerateCreatedCardsTargets(TAG_ZONE onlyAffectZone = TAG_ZONE.INVALID, bool includeZoneChange = false, bool onlyMinions = false, bool allShown = false)
    {
        if (m_taskList == null) return;
        foreach (var task in m_taskList.GetTaskList())
        {
            if (task.Power is Entity created)
            {
                if (created.GetZone() == TAG_ZONE.INVALID)
                    m_createCardsInSetAside.Add(created.GetEntityId());
                else if (created.GetCard()?.GameObj != null)
                    m_visualTargets.Add(created.GetCard().GameObj);
            }
        }
    }

    internal void InvokeGenerateCreatedCardsTargets(TAG_ZONE zone = TAG_ZONE.INVALID) =>
        GenerateCreatedCardsTargets(zone, false, false, false);
}

internal sealed class ActorAttackSpell : Spell
{
    private bool m_waitingToAct = true;
    internal bool WaitingToAct { get => m_waitingToAct; set => m_waitingToAct = value; }
    protected override void OnAction(FixtureState prevState)
    {
        // Native ActorAttackSpell.OnAction yields in WaitThenDoAction until m_waitingToAct is false.
        if (m_waitingToAct) return;
        base.OnAction(prevState);
    }
}

internal static class NativeTestControl { internal static bool DiagnosticsEnabled; }

internal partial class NativeFxTelemetry
{
    private static readonly List<string> installed = new List<string>(), failed = new List<string>();
    private static readonly FieldInfo spellState = typeof(Spell).GetField("m_activeStateType", BindingFlags.Instance | BindingFlags.NonPublic);
    private static Func<bool> configured;
    private static bool recording = true;
    private static bool ObservationActive => recording;
    private static object[] observedArgs;
    private static object observedResult;
    private static Exception observedException;
    private static void Warn(string message) { Console.Error.WriteLine(message); }
    private static void Observe(MethodBase method, object instance, object[] args, object result, Exception exception)
    { if (recording) { observedArgs = args; observedResult = result; observedException = exception; } }
    private static void Check(bool value, string name)
    { if (!value) throw new Exception(name); Console.WriteLine("PASS " + name); }

    internal static void Run()
    {
        // A finalizer requesting the magic argument array can overwrite native ref outputs in HarmonyX 2.9.0.
        foreach (var method in typeof(NativeFxTelemetry).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(method => method.Name.Contains("Finalizer")))
            Check(method.ReturnType == typeof(void) && method.GetParameters().All(parameter =>
                parameter.Name != "__args" && !parameter.ParameterType.IsByRef), "passive signature: " + method.Name);
        Check(typeof(NativeFxTelemetry).GetMethod("DropFinalizer", BindingFlags.Static | BindingFlags.NonPublic)
            .GetParameters().All(parameter => parameter.Name != "__2" && parameter.Name != "cancelDrop"),
            "drop never binds cancellation output");
        Check(typeof(Harmony).Assembly.GetName().Version == new Version(2, 9, 0, 0), "shipped HarmonyX 2.9.0");
        // The NuGet package must be byte-identical to the library the installer ships (installer/loader-inputs.json pins its hash).
        var pinned = System.Text.RegularExpressions.Regex.Match(File.ReadAllText("installer/loader-inputs.json"),
            "\"path\": \"BepInEx/core/0Harmony.dll\"[^}]*?\"sha256\": \"([0-9a-f]{64})\"");
        using (var sha = System.Security.Cryptography.SHA256.Create())
            Check(pinned.Success && BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(typeof(Harmony).Assembly.Location))).Replace("-", "").ToLowerInvariant()
                == pinned.Groups[1].Value, "HarmonyX from NuGet is the shipped 0Harmony.dll (hash pinned in loader-inputs.json)");
        var harmony = new Harmony("test.native-fx.ref-cancellation");
        try
        {
            Hook(harmony, typeof(InputManager), "DropHeldSpellLikeCard", typeof(void), typeof(object), typeof(object), typeof(bool).MakeByRefType());
            Check(failed.Count == 0 && installed.Count == 1, "production registration installs drop finalizer");
            foreach (var method in typeof(FxFixture).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                var arguments = method.GetParameters().Select(parameter => parameter.ParameterType == typeof(FixtureState)
                    ? (object)FixtureState.Power : parameter.ParameterType == typeof(FixtureAssetReference)
                        ? new FixtureAssetReference { Guid = "prefab-guid" } : new object()).ToArray();
                Hook(harmony, typeof(FxFixture), method.Name, method.ReturnType,
                    method.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
                Check(failed.Count == 0, "production registration: " + method.Name);
                object result = method.Invoke(null, arguments);
                Check(observedArgs.SequenceEqual(arguments) && Equals(observedResult, result) && observedException == null,
                    "by-value arguments and result: " + method.Name);
            }
            var input = new InputManager();
            object card = new object(), entity = new object();
            bool cancelDrop = false;
            input.DropHeldSpellLikeCard(card, entity, ref cancelDrop);
            Check(cancelDrop, "caller observes native cancelDrop=true");
            Check(observedArgs.SequenceEqual(new[] { card, entity }) && observedResult == null,
                "drop source observed without cancellation output or invented success result");
            recording = false;
            cancelDrop = false;
            input.DropHeldSpellLikeCard(card, entity, ref cancelDrop);
            Check(cancelDrop, "caller observes cancellation with observer disabled");
            recording = true;
            var failure = new InvalidOperationException("native failure");
            cancelDrop = false;
            Exception caught = null;
            try { input.DropHeldSpellLikeCard(card, failure, ref cancelDrop); }
            catch (Exception error) { caught = error; }
            Check(cancelDrop && ReferenceEquals(caught, failure) && ReferenceEquals(observedException, failure),
                "native exception identity and ref output survive finalizer");
            var spell = new Spell();
            Hook(harmony, typeof(Spell), "ChangeStateImpl", typeof(void), typeof(FixtureState));
            Check(failed.Count == 0, "production registration: ChangeStateImpl");
            observedArgs = null;
            spell.ChangeStateImpl(FixtureState.Power);
            Check(spell.State == FixtureState.Power && observedArgs == null, "state hook observes nothing without diagnostics");
            configured = () => true;
            spell.ChangeStateImpl(FixtureState.Power);
            Check(observedArgs != null && observedArgs.SequenceEqual(new object[] { FixtureState.Power }), "configured diagnostics observe the boxed native state");
            configured = null;
            observedArgs = null;
            NativeTestControl.DiagnosticsEnabled = true;
            spell.ChangeStateImpl(FixtureState.Power);
            Check(observedArgs != null && observedArgs.SequenceEqual(new object[] { FixtureState.Power }), "test-control diagnostics observe the boxed native state");
        }
        finally { harmony.UnpatchSelf(); }
    }
}

internal enum FixtureState { None = 0, Birth = 1, Idle = 2, Action = 3, Cancel = 4, Death = 5, Power = 6 }
internal struct FixtureAssetReference { internal string Guid; }
internal static class FxFixture
{
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Void0() { }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Void1(FixtureState state) { }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Void2(object effect, object card) { }
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Void3(FixtureAssetReference reference, object prefab, object callbackContext) { }
    [MethodImpl(MethodImplOptions.NoInlining)] public static bool Bool0() => true;
    [MethodImpl(MethodImplOptions.NoInlining)] public static bool Bool1(object task) => false;
    [MethodImpl(MethodImplOptions.NoInlining)] public static bool Bool2(object effect, object card) => true;
    [MethodImpl(MethodImplOptions.NoInlining)] public static bool Bool3(object state, object task, object entity) => false;
    [MethodImpl(MethodImplOptions.NoInlining)] public static object Object1(object path) => path;
    [MethodImpl(MethodImplOptions.NoInlining)] public static object Object2(object card, object task) => card;
}

internal enum FixtureCorner { TopLeft, TopRight, BottomLeft, BottomRight }
internal sealed class BoardCornerFixture
{
    public List<string> Assets = new List<string> { "active", "inactive" };
    public readonly List<string> EnabledCalls = new List<string>();

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void SetCornerEnabled(FixtureCorner corner, bool setEnabled)
    {
        if (setEnabled) EnabledCalls.AddRange(Assets);
    }
}

internal static class BoardCornerHookSmoke
{
    private static void BeforeSetCornerEnabled(BoardCornerFixture __instance, FixtureCorner __0, bool __1, ref List<string> __state)
    {
        if (__0 != FixtureCorner.TopRight || !__1) return;
        __state = __instance.Assets;
        __instance.Assets = __state.Where(item => item != "inactive").ToList();
    }

    private static void AfterSetCornerEnabled(BoardCornerFixture __instance, FixtureCorner __0, List<string> __state)
    {
        if (__0 == FixtureCorner.TopRight && __state != null) __instance.Assets = __state;
    }

    internal static void Run()
    {
        string source = File.ReadAllText("plugin/NativeBoardCorners.cs");
        if (!source.Contains("BeforeSetCornerEnabled(Board __instance, CornerReplacementPosition __0, bool __1, ref List<GameObject> __state)")
            || !source.Contains("AfterSetCornerEnabled(Board __instance, CornerReplacementPosition __0, List<GameObject> __state)"))
            throw new Exception("NativeBoardCorners hooks must bind Board.SetCornerEnabled positionally via __0/__1/__state");
        var harmony = new Harmony("test.native-board-corners.install");
        try
        {
            var target = AccessTools.Method(typeof(BoardCornerFixture), "SetCornerEnabled", new[] { typeof(FixtureCorner), typeof(bool) });
            var pre = typeof(BoardCornerHookSmoke).GetMethod(nameof(BeforeSetCornerEnabled), BindingFlags.Static | BindingFlags.NonPublic);
            var post = typeof(BoardCornerHookSmoke).GetMethod(nameof(AfterSetCornerEnabled), BindingFlags.Static | BindingFlags.NonPublic);
            harmony.Patch(target, prefix: new HarmonyMethod(pre), postfix: new HarmonyMethod(post));
            var board = new BoardCornerFixture();
            board.SetCornerEnabled(FixtureCorner.TopRight, true);
            if (!board.EnabledCalls.SequenceEqual(new[] { "active" }) || !board.Assets.SequenceEqual(new[] { "active", "inactive" }))
                throw new Exception("board corner Harmony prefix/postfix did not preserve inactive entry and restore full list");
            Console.WriteLine("PASS board corner HarmonyX positional patch install and restore");
        }
        finally { harmony.UnpatchSelf(); }
    }
}
