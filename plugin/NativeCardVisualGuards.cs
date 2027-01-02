using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Runtime client visual and actor lifecycle guards:
// - #598: exclude TAG_CARDTYPE.PET / TAG_ZONE.COSMETIC entities from Spell, SuperSpell, and SpellController single + bulk
//         target inference (preserving metadata/visual target index maps) so AoE and Deathrattle VFX never spill onto pets.
// - #732: fall back Golden custom summon/spawn/death/discard spell paths to the base custom spell path (37.2
//         variant-aware Func<TAG_PREMIUM,int,string> getter) when the Golden variant prefab is unavailable or fails
//         to instantiate.
// - #299: fall back unavailable Signature/Diamond/Golden actors to the next available premium tier, recover failed or
//         synchronously-rejected Card.LoadActor requests without re-entrant double completion, and guarantee
//         ZoneHand -> ZonePlay/ZoneHero transitions complete cleanly once without duplicate callbacks or per-frame allocations.
internal static class NativeCardVisualGuards
{
    private const float HandToPlayRecoveryTimeoutSeconds = 6f;

    private enum CustomSpellSlot { Unknown = -1, Summon = 0, Spawn = 1, Death = 2, Discard = 3 }

    private sealed class RecoveryTag
    {
        internal readonly int TransitionId;
        internal RecoveryTag(int transitionId) { TransitionId = transitionId; }
    }

    private sealed class ActorLoadState
    {
        internal bool RetryingNormalActor;
        internal int FailureGen;
        internal int TransitionId;
        internal int ActiveWatchId;
        internal bool SummonOutCompleted;
        internal bool SummonInArmed;
        internal bool SummonInCompleted;
        internal Actor ExpectedOldActor;
        internal object OutSpell;
        internal object InSpell;
        private readonly List<KeyValuePair<WeakReference, int>> spellTransitions =
            new List<KeyValuePair<WeakReference, int>>();

        internal void BindSpell(object spell, int transitionId)
        {
            if (spell == null) return;
            for (int i = spellTransitions.Count - 1; i >= 0; i--)
            {
                object target = spellTransitions[i].Key.Target;
                if (target == null) spellTransitions.RemoveAt(i);
                else if (ReferenceEquals(target, spell))
                {
                    spellTransitions[i] = new KeyValuePair<WeakReference, int>(spellTransitions[i].Key, transitionId);
                    return;
                }
            }
            spellTransitions.Add(new KeyValuePair<WeakReference, int>(new WeakReference(spell), transitionId));
        }

        internal bool TryGetSpellTransition(object spell, out int transitionId)
        {
            if (spell != null)
            {
                for (int i = spellTransitions.Count - 1; i >= 0; i--)
                {
                    object target = spellTransitions[i].Key.Target;
                    if (target == null) spellTransitions.RemoveAt(i);
                    else if (ReferenceEquals(target, spell))
                    {
                        transitionId = spellTransitions[i].Value;
                        return true;
                    }
                }
            }
            transitionId = 0;
            return false;
        }
    }

    private sealed class CustomSpellRetryState
    {
        internal int RetriedMask;
        internal int ProactiveFallbackMask;
        internal readonly string[] BasePaths = new string[4];
        internal readonly string[] GoldenPaths = new string[4];
    }

    [ThreadStatic]
    private static bool resolvingActorFallback;

    [ThreadStatic]
    private static bool inPluginPrefabRetry;

    private static readonly ConditionalWeakTable<Card, ActorLoadState> actorStates =
        new ConditionalWeakTable<Card, ActorLoadState>();
    private static readonly ConditionalWeakTable<Card, CustomSpellRetryState> customSpellRetries =
        new ConditionalWeakTable<Card, CustomSpellRetryState>();

    private static ManualLogSource log;
    private static MethodInfo assetLoaderGet, isVariantAvailable, isAssetAvailable, instantiatePrefab4;
    private static Type assetRefType, assetOptionsType, prefabCallbackType;
    private static object assetOptionsNone, assetOptionsIgnorePos;
    private static MethodInfo onActorLoadedMethod, finishActorLoadMethod;
    private static MethodInfo onSummonLoaded, onSpawnLoaded, onDeathLoaded, onDiscardLoaded;
    private static MethodInfo handToPlaySummonInMethod, determineSummonOutMethod, getBestSummonSpellMethod;
    private static MethodInfo actorGetSpellIfLoadedMethod;
    private static Func<Card, object> getBestSummonSpellGetter;
    private static Func<object, bool> spellIsActiveGetter;
    private static FieldInfo cardDefWrapperField, cardActorLoadingField, cardActorReadyField, cardInputEnabledField;
    private static FieldInfo superSpellVisualTargetsField, superSpellSetAsideField;
    private static PropertyInfo disposableCardDefProp;
    private static FieldInfo customSummonField, goldenSummonField, customSpawnField, goldenSpawnField;
    private static FieldInfo customDeathField, goldenDeathField, customDiscardField, goldenDiscardField;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        ResolveAssetLoaderBindings();
        InstallPetSpellTargetGuards(harmony);
        InstallGoldenCustomSpellGuards(harmony);
        InstallActorAndHandToPlayGuards(harmony);
    }

    private static void TryPatch(Harmony harmony, MethodBase target, string label, string prefix = null, string postfix = null)
    {
        if (target == null)
        {
            log?.LogWarning("VISUAL_GUARD_MISSING_TARGET " + label);
            return;
        }
        try
        {
            harmony.Patch(target,
                prefix: prefix != null ? new HarmonyMethod(typeof(NativeCardVisualGuards), prefix) : null,
                postfix: postfix != null ? new HarmonyMethod(typeof(NativeCardVisualGuards), postfix) : null);
        }
        catch (Exception error)
        {
            log?.LogWarning("VISUAL_GUARD_PATCH_FAILED " + label + ": " + error.Message);
        }
    }

    private static void ResolveAssetLoaderBindings()
    {
        try
        {
            assetLoaderGet = AccessTools.Method(typeof(AssetLoader), "Get", Type.EmptyTypes);
            isVariantAvailable = typeof(AssetLoader).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == "IsRuntimeAssetVariantAvailable" && m.ReturnType == typeof(bool) && m.GetParameters().Length == 2);
            isAssetAvailable = typeof(AssetLoader).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == "IsAssetAvailable" && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1
                    && m.GetParameters()[0].ParameterType != typeof(string));
            instantiatePrefab4 = typeof(AssetLoader).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(m =>
                {
                    var ps = m.GetParameters();
                    return m.Name == "InstantiatePrefab" && m.ReturnType == typeof(bool) && ps.Length == 4
                        && typeof(Delegate).IsAssignableFrom(ps[1].ParameterType) && ps[2].ParameterType == typeof(object)
                        && ps[3].ParameterType.IsEnum;
                });
            var refSource = isVariantAvailable ?? instantiatePrefab4 ?? isAssetAvailable;
            if (refSource != null) assetRefType = refSource.GetParameters()[0].ParameterType;
            var optSource = isVariantAvailable != null ? isVariantAvailable.GetParameters()[1].ParameterType
                : instantiatePrefab4?.GetParameters()[3].ParameterType;
            if (optSource != null && optSource.IsEnum)
            {
                assetOptionsType = optSource;
                assetOptionsNone = Enum.ToObject(assetOptionsType, 0);
                assetOptionsIgnorePos = Enum.ToObject(assetOptionsType, 2);
            }
            if (instantiatePrefab4 != null) prefabCallbackType = instantiatePrefab4.GetParameters()[1].ParameterType;
        }
        catch (Exception error) { log?.LogWarning("VISUAL_GUARDS_ASSET_BINDINGS_FAILED " + error.Message); }
    }

    private static void InstallPetSpellTargetGuards(Harmony harmony)
    {
        TryPatch(harmony, AccessTools.Method(typeof(Spell), "IsValidSpellTarget", new[] { typeof(Entity) }),
            "Spell.IsValidSpellTarget", postfix: nameof(AfterIsValidSpellTarget));
        TryPatch(harmony, AccessTools.Method(typeof(Spell), "GetTargetCardFromPowerTask", new[] { typeof(int), typeof(PowerTask) }),
            "Spell.GetTargetCardFromPowerTask", postfix: nameof(AfterTargetCardFromPowerTask));
        TryPatch(harmony, AccessTools.Method(typeof(SpellController), "GetTargetCardFromPowerTask", new[] { typeof(PowerTask) }),
            "SpellController.GetTargetCardFromPowerTask", postfix: nameof(AfterTargetCardFromPowerTask));
        TryPatch(harmony, AccessTools.Method(typeof(Spell), "AddTarget", new[] { typeof(GameObject) }),
            "Spell.AddTarget", prefix: nameof(BeforeSpellAddTarget));
        TryPatch(harmony, AccessTools.Method(typeof(Spell), "AddTargets", new[] { typeof(List<GameObject>) }),
            "Spell.AddTargets", prefix: nameof(BeforeSpellAddTargets));
        TryPatch(harmony, AccessTools.Method(typeof(Spell), "AddTargetFromMetaData", new[] { typeof(int), typeof(Card) }),
            "Spell.AddTargetFromMetaData", prefix: nameof(BeforeAddTargetFromMetaData));
        TryPatch(harmony, AccessTools.DeclaredMethod(typeof(SuperSpell), "AddTargetFromMetaData", new[] { typeof(int), typeof(Card) }),
            "SuperSpell.AddTargetFromMetaData", prefix: nameof(BeforeAddTargetFromMetaData));
        TryPatch(harmony, AccessTools.DeclaredMethod(typeof(SuperSpell), "AddVisualTarget", new[] { typeof(GameObject) }),
            "SuperSpell.AddVisualTarget", prefix: nameof(BeforeSpellAddTarget));
        TryPatch(harmony, AccessTools.DeclaredMethod(typeof(SuperSpell), "AddVisualTargets", new[] { typeof(List<GameObject>) }),
            "SuperSpell.AddVisualTargets", prefix: nameof(BeforeSpellAddTargets));
        TryPatch(harmony, AccessTools.DeclaredMethod(typeof(SuperSpell), "GenerateCreatedCardsTargets",
                new[] { typeof(TAG_ZONE), typeof(bool), typeof(bool), typeof(bool) }),
            "SuperSpell.GenerateCreatedCardsTargets", postfix: nameof(AfterGenerateCreatedCardsTargets));
        TryPatch(harmony, AccessTools.Method(typeof(SpellController), "AddTarget", new[] { typeof(Card) }),
            "SpellController.AddTarget", prefix: nameof(BeforeControllerAddTarget));
        superSpellVisualTargetsField = AccessTools.Field(typeof(SuperSpell), "m_visualTargets");
        superSpellSetAsideField = AccessTools.Field(typeof(SuperSpell), "m_createCardsInSetAside");
    }

    private static void InstallGoldenCustomSpellGuards(Harmony harmony)
    {
        try
        {
            cardDefWrapperField = AccessTools.Field(typeof(Card), "m_cardDef");
            if (cardDefWrapperField != null)
                disposableCardDefProp = AccessTools.Property(cardDefWrapperField.FieldType, "CardDef");
            Type cardDefType = disposableCardDefProp?.PropertyType ?? AccessTools.TypeByName("CardDef");
            if (cardDefType != null)
            {
                customSummonField = AccessTools.Field(cardDefType, "m_CustomSummonSpellPath");
                goldenSummonField = AccessTools.Field(cardDefType, "m_GoldenCustomSummonSpellPath");
                customSpawnField = AccessTools.Field(cardDefType, "m_CustomSpawnSpellPath");
                goldenSpawnField = AccessTools.Field(cardDefType, "m_GoldenCustomSpawnSpellPath");
                customDeathField = AccessTools.Field(cardDefType, "m_CustomDeathSpellPath");
                goldenDeathField = AccessTools.Field(cardDefType, "m_GoldenCustomDeathSpellPath");
                customDiscardField = AccessTools.Field(cardDefType, "m_CustomDiscardSpellPath");
                goldenDiscardField = AccessTools.Field(cardDefType, "m_GoldenCustomDiscardSpellPath");
            }
        }
        catch (Exception error) { log?.LogWarning("GOLDEN_CUSTOM_SPELL_FIELD_BINDINGS_FAILED " + error.Message); }

        InstallMakeCustomSpellLoadRequestPatch(harmony, typeof(Card));

        onSummonLoaded = AccessTools.DeclaredMethod(typeof(Card), "OnCustomSummonSpellLoaded");
        onSpawnLoaded = AccessTools.DeclaredMethod(typeof(Card), "OnCustomSpawnSpellLoaded");
        onDeathLoaded = AccessTools.DeclaredMethod(typeof(Card), "OnCustomDeathSpellLoaded");
        onDiscardLoaded = AccessTools.DeclaredMethod(typeof(Card), "OnCustomDiscardSpellLoaded");
        TryPatch(harmony, onSummonLoaded, "Card.OnCustomSummonSpellLoaded", prefix: nameof(BeforeCustomSummonSpellLoaded));
        TryPatch(harmony, onSpawnLoaded, "Card.OnCustomSpawnSpellLoaded", prefix: nameof(BeforeCustomSpawnSpellLoaded));
        TryPatch(harmony, onDeathLoaded, "Card.OnCustomDeathSpellLoaded", prefix: nameof(BeforeCustomDeathSpellLoaded));
        TryPatch(harmony, onDiscardLoaded, "Card.OnCustomDiscardSpellLoaded", prefix: nameof(BeforeCustomDiscardSpellLoaded));
    }

    internal static void InstallMakeCustomSpellLoadRequestPatch(Harmony harmony, Type ownerType)
    {
        const BindingFlags DeclaredInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        MethodInfo variant37_2 = null;
        foreach (MethodInfo candidate in ownerType.GetMethods(DeclaredInstance))
        {
            if (candidate.Name != "MakeCustomSpellLoadRequest" || candidate.GetMethodBody() == null
                || !IsExpectedCustomSpellRequestReturn(candidate.ReturnType, ownerType))
                continue;
            ParameterInfo[] ps = candidate.GetParameters();
            if (ps.Length == 2 && ps[0].ParameterType == typeof(Func<TAG_PREMIUM, int, string>)
                && IsVariantCardPrefabLoadedCallback(ps[1].ParameterType, ownerType))
            {
                variant37_2 = candidate;
            }
        }
        if (variant37_2 != null)
            TryPatch(harmony, variant37_2, ownerType.Name + ".MakeCustomSpellLoadRequest", prefix: nameof(BeforeMakeCustomSpellLoadRequest));
        else
            log?.LogWarning("VISUAL_GUARD_MISSING_TARGET " + ownerType.Name + ".MakeCustomSpellLoadRequest");
    }

    private static bool IsExpectedCustomSpellRequestReturn(Type returnType, Type ownerType) =>
        returnType != null && returnType.Name == "PrefabLoadRequest"
        && returnType.DeclaringType != null && returnType.DeclaringType.IsAssignableFrom(ownerType);

    private static bool IsVariantCardPrefabLoadedCallback(Type callbackType, Type ownerType) =>
        callbackType != null && !callbackType.IsGenericType && callbackType.Name == "CardPrefabLoadedHandler"
        && callbackType.DeclaringType != null && callbackType.DeclaringType.IsAssignableFrom(ownerType);

    private static void InstallActorAndHandToPlayGuards(Harmony harmony)
    {
        TryPatch(harmony, AccessTools.DeclaredMethod(typeof(ActorNames), "GetNameWithPremiumType"),
            "ActorNames.GetNameWithPremiumType", postfix: nameof(AfterGetNameWithPremiumType));

        onActorLoadedMethod = AccessTools.DeclaredMethod(typeof(Card), "OnActorLoaded");
        finishActorLoadMethod = AccessTools.DeclaredMethod(typeof(Card), "FinishActorLoad", new[] { typeof(Actor) });
        handToPlaySummonInMethod = AccessTools.DeclaredMethod(typeof(Card), "OnSpellFinished_HandToPlay_SummonIn");
        determineSummonOutMethod = AccessTools.Method(typeof(Card), "DetermineSummonOutSpell_HandToPlay", new[] { typeof(Card) });
        getBestSummonSpellMethod = AccessTools.Method(typeof(Card), "GetBestSummonSpell", Type.EmptyTypes);
        getBestSummonSpellGetter = BindCardObjectGetter(getBestSummonSpellMethod);
        actorGetSpellIfLoadedMethod = typeof(Actor).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(m => m.Name == "GetSpellIfLoaded" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum);
        spellIsActiveGetter = BindInstanceBoolGetter(AccessTools.Method(typeof(Spell), "IsActive", Type.EmptyTypes));
        cardActorLoadingField = AccessTools.Field(typeof(Card), "m_actorLoading");
        cardActorReadyField = AccessTools.Field(typeof(Card), "m_actorReady");
        cardInputEnabledField = AccessTools.Field(typeof(Card), "m_inputEnabled");

        if (onActorLoadedMethod != null)
        {
            TryPatch(harmony, onActorLoadedMethod, "Card.OnActorLoaded", prefix: nameof(BeforeOnActorLoaded));
            if (instantiatePrefab4 != null)
                TryPatch(harmony, instantiatePrefab4, "AssetLoader.InstantiatePrefab(4)", postfix: nameof(AfterInstantiatePrefab));
        }

        var onActorChanged = AccessTools.DeclaredMethod(typeof(Card), "OnActorChanged", new[] { typeof(Actor) });
        if (onActorChanged != null && handToPlaySummonInMethod != null)
            TryPatch(harmony, onActorChanged, "Card.OnActorChanged",
                prefix: nameof(BeforeOnActorChanged), postfix: nameof(AfterOnActorChanged));

        var onSummonOutFinished = AccessTools.DeclaredMethod(typeof(Card), "OnSpellFinished_HandToPlay_SummonOut");
        if (onSummonOutFinished != null && handToPlaySummonInMethod != null)
            TryPatch(harmony, onSummonOutFinished, "Card.OnSpellFinished_HandToPlay_SummonOut",
                prefix: nameof(BeforeHandToPlaySummonOut), postfix: nameof(AfterHandToPlaySummonOut));

        if (handToPlaySummonInMethod != null)
            TryPatch(harmony, handToPlaySummonInMethod, "Card.OnSpellFinished_HandToPlay_SummonIn",
                prefix: nameof(BeforeHandToPlaySummonIn));
    }

    private static Func<object, bool> BindInstanceBoolGetter(MethodInfo method)
    {
        if (method == null || method.IsStatic || method.ReturnType != typeof(bool) || method.GetParameters().Length != 0
            || method.DeclaringType == null || method.DeclaringType.IsValueType)
            return null;
        try
        {
            var binder = typeof(NativeCardVisualGuards)
                .GetMethod(nameof(BindInstanceBoolGetterGeneric), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(method.DeclaringType);
            return (Func<object, bool>)binder.Invoke(null, new object[] { method });
        }
        catch { return null; }
    }

    private static Func<object, bool> BindInstanceBoolGetterGeneric<TTarget>(MethodInfo method) where TTarget : class
    {
        var typed = (Func<TTarget, bool>)Delegate.CreateDelegate(typeof(Func<TTarget, bool>), method);
        return instance => instance is TTarget target && typed(target);
    }

    private static Func<Card, object> BindCardObjectGetter(MethodInfo method)
    {
        if (method == null || method.IsStatic || method.GetParameters().Length != 0
            || method.DeclaringType == null || !method.DeclaringType.IsAssignableFrom(typeof(Card))
            || method.ReturnType.IsValueType)
            return null;
        try
        {
            var binder = typeof(NativeCardVisualGuards)
                .GetMethod(nameof(BindCardObjectGetterGeneric), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(method.ReturnType);
            return (Func<Card, object>)binder.Invoke(null, new object[] { method });
        }
        catch { return null; }
    }

    private static Func<Card, object> BindCardObjectGetterGeneric<TReturn>(MethodInfo method) where TReturn : class
    {
        var typed = (Func<Card, TReturn>)Delegate.CreateDelegate(typeof(Func<Card, TReturn>), method);
        return card => card != null ? typed(card) : null;
    }

    internal static bool IsCosmeticPet(Entity entity) =>
        entity != null && (entity.GetCardType() == TAG_CARDTYPE.PET || entity.GetZone() == TAG_ZONE.COSMETIC);

    private static bool IsCosmeticPetObject(GameObject target)
    {
        if (target == null) return false;
        Card card = target.GetComponent<Card>();
        return card != null && IsCosmeticPet(card.GetEntity());
    }

    private static void AfterIsValidSpellTarget(Entity __0, ref bool __result)
    {
        if (ClientBridge.OwnsLiveMatch && __result && IsCosmeticPet(__0)) __result = false;
    }

    private static void AfterTargetCardFromPowerTask(ref Card __result)
    {
        if (ClientBridge.OwnsLiveMatch && __result != null && IsCosmeticPet(__result.GetEntity())) __result = null;
    }

    private static bool BeforeSpellAddTarget(GameObject __0) =>
        !ClientBridge.OwnsLiveMatch || !IsCosmeticPetObject(__0);

    private static void BeforeSpellAddTargets(ref List<GameObject> __0)
    {
        if (!ClientBridge.OwnsLiveMatch || __0 == null || __0.Count == 0) return;
        List<GameObject> filtered = null;
        for (int i = 0; i < __0.Count; i++)
        {
            GameObject item = __0[i];
            if (IsCosmeticPetObject(item))
            {
                if (filtered == null)
                {
                    filtered = new List<GameObject>(__0.Count - 1);
                    for (int j = 0; j < i; j++) filtered.Add(__0[j]);
                }
            }
            else if (filtered != null)
            {
                filtered.Add(item);
            }
        }
        if (filtered != null) __0 = filtered;
    }

    private static bool BeforeAddTargetFromMetaData(Card __1) =>
        !ClientBridge.OwnsLiveMatch || __1 == null || !IsCosmeticPet(__1.GetEntity());

    private static void AfterGenerateCreatedCardsTargets(object __instance)
    {
        if (!ClientBridge.OwnsLiveMatch || __instance == null || __instance.Equals(null)) return;
        if (superSpellVisualTargetsField?.GetValue(__instance) is List<GameObject> visualTargets)
        {
            for (int i = visualTargets.Count - 1; i >= 0; i--)
                if (IsCosmeticPetObject(visualTargets[i]))
                    visualTargets.RemoveAt(i);
        }
        if (superSpellSetAsideField?.GetValue(__instance) is List<int> setAside && setAside.Count > 0)
        {
            var gameState = GameState.Get();
            if (gameState != null)
            {
                for (int i = setAside.Count - 1; i >= 0; i--)
                    if (IsCosmeticPet(gameState.GetEntity(setAside[i])))
                        setAside.RemoveAt(i);
            }
        }
    }

    private static bool BeforeControllerAddTarget(Card __0) =>
        !ClientBridge.OwnsLiveMatch || __0 == null || !IsCosmeticPet(__0.GetEntity());

    private static void BeforeMakeCustomSpellLoadRequest(Card __instance, ref Func<TAG_PREMIUM, int, string> __0, Delegate __1)
    {
        if (!ClientBridge.OwnsLiveMatch || __instance == null || __0 == null) return;
        if (__instance.GetEntity()?.GetPremiumType() != TAG_PREMIUM.GOLDEN) return;
        var getter = __0;
        var card = __instance;
        CustomSpellSlot slot = IdentifySlot(getter.Method);
        if (slot == CustomSpellSlot.Unknown) slot = IdentifySlot(__1?.Method);
        __0 = (premium, variant) =>
        {
            string chosen = getter(premium, variant);
            if (premium != TAG_PREMIUM.GOLDEN) return chosen;
            string basePath = getter(TAG_PREMIUM.NORMAL, variant);
            if (string.IsNullOrEmpty(basePath) && variant != 0)
                basePath = getter(TAG_PREMIUM.NORMAL, 0);
            if (!string.IsNullOrEmpty(basePath) && chosen != basePath
                && IsDeniedOrUnavailable(chosen) && !IsDeniedOrUnavailable(basePath))
            {
                RecordCustomSpellPaths(card, slot, basePath, chosen, proactiveFallback: true);
                log?.LogInfo("GOLDEN_CUSTOM_SPELL_PREFALLBACK card=" + (card.GetEntity()?.GetCardId() ?? "?")
                    + " variant=" + variant + " missingGolden=" + (string.IsNullOrEmpty(chosen) ? "<empty>" : chosen)
                    + " usingBase=" + basePath);
                return basePath;
            }
            RecordCustomSpellPaths(card, slot, basePath, chosen, proactiveFallback: false);
            return chosen;
        };
    }

    private static CustomSpellSlot IdentifySlot(MethodInfo method)
    {
        string name = method?.Name;
        if (string.IsNullOrEmpty(name)) return CustomSpellSlot.Unknown;
        if (name.IndexOf("Summon", StringComparison.OrdinalIgnoreCase) >= 0) return CustomSpellSlot.Summon;
        if (name.IndexOf("Spawn", StringComparison.OrdinalIgnoreCase) >= 0) return CustomSpellSlot.Spawn;
        if (name.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0) return CustomSpellSlot.Death;
        if (name.IndexOf("Discard", StringComparison.OrdinalIgnoreCase) >= 0) return CustomSpellSlot.Discard;
        return CustomSpellSlot.Unknown;
    }

    private static void RecordCustomSpellPaths(Card card, CustomSpellSlot slot, string basePath, string goldenPath, bool proactiveFallback)
    {
        if (card == null || slot == CustomSpellSlot.Unknown) return;
        var state = customSpellRetries.GetOrCreateValue(card);
        int bit = 1 << (int)slot;
        state.BasePaths[(int)slot] = basePath;
        state.GoldenPaths[(int)slot] = goldenPath;
        if (proactiveFallback) state.ProactiveFallbackMask |= bit;
        else state.ProactiveFallbackMask &= ~bit;
    }

    private static bool BeforeCustomSummonSpellLoaded(Card __instance, GameObject __1) =>
        HandleCustomSpellLoaded(__instance, __1, CustomSpellSlot.Summon, onSummonLoaded);

    private static bool BeforeCustomSpawnSpellLoaded(Card __instance, GameObject __1) =>
        HandleCustomSpellLoaded(__instance, __1, CustomSpellSlot.Spawn, onSpawnLoaded);

    private static bool BeforeCustomDeathSpellLoaded(Card __instance, GameObject __1) =>
        HandleCustomSpellLoaded(__instance, __1, CustomSpellSlot.Death, onDeathLoaded);

    private static bool BeforeCustomDiscardSpellLoaded(Card __instance, GameObject __1) =>
        HandleCustomSpellLoaded(__instance, __1, CustomSpellSlot.Discard, onDiscardLoaded);

    private static bool HandleCustomSpellLoaded(Card card, GameObject prefab, CustomSpellSlot slot, MethodInfo callbackMethod)
    {
        if (!ClientBridge.OwnsLiveMatch || card == null) return true;
        int bit = 1 << (int)slot;
        if (prefab != null && prefab.GetComponent(typeof(Spell)) != null)
        {
            if (customSpellRetries.TryGetValue(card, out var cleared))
            {
                cleared.RetriedMask &= ~bit;
                cleared.ProactiveFallbackMask &= ~bit;
            }
            return true;
        }
        if (card.GetEntity()?.GetPremiumType() != TAG_PREMIUM.GOLDEN || callbackMethod == null) return true;
        var retryState = customSpellRetries.GetOrCreateValue(card);
        if ((retryState.ProactiveFallbackMask & bit) != 0)
        {
            retryState.ProactiveFallbackMask &= ~bit;
            return true;
        }
        if (!TryReadCustomSpellPaths(card, slot, out string basePath, out string goldenPath)
            || string.IsNullOrEmpty(basePath) || string.IsNullOrEmpty(goldenPath) || basePath == goldenPath
            || GameUtils.IsOnVFXDenylist(basePath))
            return true;
        if ((retryState.RetriedMask & bit) != 0)
        {
            retryState.RetriedMask &= ~bit;
            return true;
        }
        retryState.RetriedMask |= bit;
        if (!TryInstantiatePrefab(basePath, card, callbackMethod, useIgnorePos: false))
        {
            retryState.RetriedMask &= ~bit;
            return true;
        }
        if (prefab != null) UnityEngine.Object.Destroy(prefab);
        log?.LogWarning("GOLDEN_CUSTOM_SPELL_RETRY_BASE card=" + (card.GetEntity()?.GetCardId() ?? "?")
            + " slot=" + slot + " base=" + basePath);
        return false;
    }

    private static bool TryReadCustomSpellPaths(Card card, CustomSpellSlot slot, out string basePath, out string goldenPath)
    {
        basePath = null;
        goldenPath = null;
        if (slot != CustomSpellSlot.Unknown && customSpellRetries.TryGetValue(card, out var cached))
        {
            basePath = cached.BasePaths[(int)slot];
            goldenPath = cached.GoldenPaths[(int)slot];
            if (!string.IsNullOrEmpty(basePath) || !string.IsNullOrEmpty(goldenPath))
                return true;
        }
        object wrapper = cardDefWrapperField?.GetValue(card);
        object cardDef = wrapper == null ? null : disposableCardDefProp?.GetValue(wrapper, null);
        if (cardDef == null) return false;
        switch (slot)
        {
            case CustomSpellSlot.Summon:
                basePath = customSummonField?.GetValue(cardDef) as string;
                goldenPath = goldenSummonField?.GetValue(cardDef) as string;
                break;
            case CustomSpellSlot.Spawn:
                basePath = customSpawnField?.GetValue(cardDef) as string;
                goldenPath = goldenSpawnField?.GetValue(cardDef) as string;
                break;
            case CustomSpellSlot.Death:
                basePath = customDeathField?.GetValue(cardDef) as string;
                goldenPath = goldenDeathField?.GetValue(cardDef) as string;
                break;
            case CustomSpellSlot.Discard:
                basePath = customDiscardField?.GetValue(cardDef) as string;
                goldenPath = goldenDiscardField?.GetValue(cardDef) as string;
                break;
        }
        return true;
    }

    private static void AfterGetNameWithPremiumType(ActorNames.ACTOR_ASSET __0, TAG_PREMIUM __1, string __2, Entity __3, ref string __result)
    {
        if (!ClientBridge.OwnsLiveMatch || resolvingActorFallback || __1 == TAG_PREMIUM.NORMAL || string.IsNullOrEmpty(__result))
            return;
        if (IsPrefabAvailable(__result)) return;
        resolvingActorFallback = true;
        try
        {
            foreach (TAG_PREMIUM candidate in FallbackPremiumOrder(__1))
            {
                string fallback = ActorNames.GetNameWithPremiumType(__0, candidate, __2, __3);
                if (string.IsNullOrEmpty(fallback)) continue;
                if (candidate == TAG_PREMIUM.NORMAL || IsPrefabAvailable(fallback))
                {
                    log?.LogWarning("ACTOR_PREFAB_PREMIUM_FALLBACK card=" + (__2 ?? "?") + " asset=" + __0
                        + " from=" + __1 + " to=" + candidate + " missing=" + __result + " using=" + fallback);
                    __result = fallback;
                    return;
                }
            }
        }
        finally { resolvingActorFallback = false; }
    }

    private static IEnumerable<TAG_PREMIUM> FallbackPremiumOrder(TAG_PREMIUM premium)
    {
        if (premium == TAG_PREMIUM.DIAMOND)
        {
            yield return TAG_PREMIUM.SIGNATURE;
            yield return TAG_PREMIUM.GOLDEN;
        }
        else if (premium == TAG_PREMIUM.SIGNATURE)
            yield return TAG_PREMIUM.GOLDEN;
        yield return TAG_PREMIUM.NORMAL;
    }

    private static void AfterInstantiatePrefab(bool __result, Delegate __1)
    {
        if (__result || inPluginPrefabRetry || !ClientBridge.OwnsLiveMatch || __1?.Method != onActorLoadedMethod || !(__1.Target is Card card))
            return;
        HandleFailedActorLoad(card, null);
    }

    private static bool BeforeOnActorLoaded(Card __instance, GameObject __1)
    {
        if (!ClientBridge.OwnsLiveMatch || __instance == null) return true;
        if (__1 != null && __1.GetComponent<Actor>() != null)
        {
            if (actorStates.TryGetValue(__instance, out var state)) state.RetryingNormalActor = false;
            return true;
        }
        HandleFailedActorLoad(__instance, __1);
        return false;
    }

    private static void HandleFailedActorLoad(Card card, GameObject invalidPrefab)
    {
        try
        {
            if (invalidPrefab != null) UnityEngine.Object.Destroy(invalidPrefab);
            var state = actorStates.GetOrCreateValue(card);
            var entity = card.GetEntity();
            var zone = card.GetZone();
            if (!state.RetryingNormalActor && entity != null && zone != null)
            {
                string normalActor = ActorNames.GetZoneActor(entity, zone.m_ServerTag, entity.GetController(), TAG_PREMIUM.NORMAL);
                if (!string.IsNullOrEmpty(normalActor))
                {
                    state.RetryingNormalActor = true;
                    int retryGen = ++state.FailureGen;
                    if (TryInstantiatePrefab(normalActor, card, onActorLoadedMethod, useIgnorePos: true))
                    {
                        log?.LogWarning("CARD_ACTOR_LOAD_RETRY_NORMAL card=" + (entity.GetCardId() ?? "?")
                            + " zone=" + zone.m_ServerTag + " fallback=" + normalActor);
                        return;
                    }
                    // If a synchronous callback inside InstantiatePrefab already completed recovery, do not complete twice.
                    if (state.FailureGen != retryGen) return;
                }
            }
            state.FailureGen++;
            state.RetryingNormalActor = false;
            if (finishActorLoadMethod != null)
                finishActorLoadMethod.Invoke(card, new object[] { card.GetActor() });
            else
                cardActorLoadingField?.SetValue(card, false);
            EnsurePlayActorReadyAndVisible(card, null, state, state.TransitionId, "actor-load-fallback");
        }
        catch (Exception error) { log?.LogWarning("CARD_ACTOR_LOAD_RECOVERY_FAILED " + error); }
    }

    private static void BeforeOnActorChanged(Card __instance, Actor __0, out int __state)
    {
        if (ClientBridge.OwnsLiveMatch && __instance != null
            && __instance.GetPrevZone() is ZoneHand
            && (__instance.GetZone() is ZonePlay || __instance.GetZone() is ZoneHero))
        {
            var state = actorStates.GetOrCreateValue(__instance);
            __state = ++state.TransitionId;
            state.SummonOutCompleted = false;
            state.SummonInArmed = false;
            state.SummonInCompleted = false;
            state.ActiveWatchId++;
            state.ExpectedOldActor = __0;
            state.OutSpell = null;
            state.InSpell = null;
        }
        else
        {
            __state = 0;
        }
    }

    private static void AfterOnActorChanged(Card __instance, Actor __0, int __state)
    {
        if (__state == 0 || !ClientBridge.OwnsLiveMatch || __instance == null) return;
        try
        {
            var state = actorStates.GetOrCreateValue(__instance);
            if (state.TransitionId != __state || state.SummonInCompleted) return;
            if (__0 == null && __instance.IsActorReady() && __instance.GetActor()?.IsShown() == true)
            {
                state.SummonInCompleted = true;
                return;
            }
            state.OutSpell = ResolveHandToPlayOutSpell(__instance, __0);
            state.BindSpell(state.OutSpell, __state);
            state.InSpell = GetBestSummonSpellObject(__instance);
            bool outActive = IsSpellObjectActive(state.OutSpell);
            bool inActive = IsSpellObjectActive(state.InSpell);
            if (!outActive && !inActive)
            {
                EnsurePlayActorReadyAndVisible(__instance, __0, state, __state, "no-active-transition-spell");
                return;
            }
            if (!outActive && inActive)
            {
                state.SummonInArmed = true;
                state.BindSpell(state.InSpell, __state);
                __instance.GetActor()?.Show();
            }
            int watchId = ++state.ActiveWatchId;
            __instance.StartCoroutine(WatchHandToPlay(__instance, __0, state, __state, watchId));
        }
        catch (Exception error) { log?.LogWarning("HAND_TO_PLAY_POSTFIX_FAILED " + error); }
    }

    private static bool BeforeHandToPlaySummonOut(Card __instance, object __0, object __1, out int __state)
    {
        __state = 0;
        if (!ClientBridge.OwnsLiveMatch || __instance == null) return true;
        if (!actorStates.TryGetValue(__instance, out var state) || state.TransitionId == 0) return true;
        if (state.SummonInCompleted || state.SummonOutCompleted) return false;
        if (__0 != null)
        {
            if (state.TryGetSpellTransition(__0, out int outTid))
            {
                if (outTid != state.TransitionId) return false;
            }
            else if (state.OutSpell != null && !ReferenceEquals(__0, state.OutSpell))
            {
                return false;
            }
        }
        if (__1 is Actor cbActor && state.ExpectedOldActor != null && !ReferenceEquals(cbActor, state.ExpectedOldActor))
            return false;
        if (__0 == null && __1 == null && state.OutSpell != null)
            return false;
        state.SummonOutCompleted = true;
        __state = state.TransitionId;
        return true;
    }

    private static void AfterHandToPlaySummonOut(Card __instance, object __1, int __state)
    {
        if (__state == 0 || !ClientBridge.OwnsLiveMatch || __instance == null) return;
        if (!(__instance.GetZone() is ZonePlay || __instance.GetZone() is ZoneHero)) return;
        var state = actorStates.GetOrCreateValue(__instance);
        if (state.TransitionId != __state || state.SummonInCompleted) return;
        state.OutSpell = null;
        state.InSpell = GetBestSummonSpellObject(__instance);
        if (!IsSpellObjectActive(state.InSpell))
        {
            EnsurePlayActorReadyAndVisible(__instance, __1 as Actor, state, __state, "summon-out-finished-without-in-spell");
        }
        else
        {
            state.SummonInArmed = true;
            state.BindSpell(state.InSpell, __state);
        }
    }

    private static bool BeforeHandToPlaySummonIn(Card __instance, object __0, ref object __1)
    {
        if (!ClientBridge.OwnsLiveMatch || __instance == null) return true;
        if (__1 is RecoveryTag recovery)
        {
            __1 = null;
            if (!actorStates.TryGetValue(__instance, out var recState)
                || recState.TransitionId != recovery.TransitionId
                || recState.SummonInCompleted)
                return false;
            recState.ActiveWatchId++;
            recState.OutSpell = null;
            recState.InSpell = null;
            recState.SummonInCompleted = true;
            return true;
        }
        if (!actorStates.TryGetValue(__instance, out var state) || state.TransitionId == 0) return true;
        if (state.SummonInCompleted || !state.SummonInArmed) return false;
        if (__0 != null)
        {
            if (state.TryGetSpellTransition(__0, out int inTid))
            {
                if (inTid != state.TransitionId) return false;
            }
            else if (state.InSpell != null && !ReferenceEquals(__0, state.InSpell))
            {
                return false;
            }
        }
        state.ActiveWatchId++;
        state.OutSpell = null;
        state.InSpell = null;
        state.SummonInCompleted = true;
        return true;
    }

    private static IEnumerator WatchHandToPlay(Card card, Actor oldActor, ActorLoadState state, int transitionId, int watchId)
    {
        float start = Time.realtimeSinceStartup;
        bool refreshedInAfterOut = state.OutSpell == null;
        while (ClientBridge.OwnsLiveMatch && card != null && state.TransitionId == transitionId
            && state.ActiveWatchId == watchId && !state.SummonInCompleted)
        {
            yield return null;
            if (!ClientBridge.OwnsLiveMatch || card == null || state.TransitionId != transitionId
                || state.ActiveWatchId != watchId || state.SummonInCompleted)
                yield break;
            var zone = card.GetZone();
            if (!(zone is ZonePlay || zone is ZoneHero)) yield break;
            var entity = card.GetEntity();
            if (entity != null && entity.GetZone() != TAG_ZONE.PLAY) yield break;
            bool outActive = IsSpellObjectActive(state.OutSpell);
            if (!outActive && !refreshedInAfterOut)
            {
                refreshedInAfterOut = true;
                state.OutSpell = null;
                state.InSpell = GetBestSummonSpellObject(card);
                if (IsSpellObjectActive(state.InSpell))
                {
                    state.SummonInArmed = true;
                    state.BindSpell(state.InSpell, transitionId);
                }
            }
            bool inActive = IsSpellObjectActive(state.InSpell);
            if ((!outActive && !inActive) || Time.realtimeSinceStartup - start >= HandToPlayRecoveryTimeoutSeconds)
            {
                EnsurePlayActorReadyAndVisible(card, oldActor, state, transitionId,
                    !outActive && !inActive ? "transition-spells-ended" : "transition-timeout");
                yield break;
            }
        }
    }

    private static object GetBestSummonSpellObject(Card card)
    {
        if (card == null) return null;
        if (getBestSummonSpellGetter != null)
        {
            try { return getBestSummonSpellGetter(card); }
            catch { return null; }
        }
        if (getBestSummonSpellMethod == null) return null;
        try { return getBestSummonSpellMethod.Invoke(card, null); }
        catch { return null; }
    }

    private static object ResolveHandToPlayOutSpell(Card card, Actor oldActor)
    {
        if (oldActor == null || oldActor == card.GetActor()) return null;
        try
        {
            if (determineSummonOutMethod != null && actorGetSpellIfLoadedMethod != null)
            {
                object spellType = determineSummonOutMethod.Invoke(card, new object[] { card });
                if (spellType != null)
                    return actorGetSpellIfLoadedMethod.Invoke(oldActor, new[] { spellType });
            }
        }
        catch { }
        return null;
    }

    private static bool IsSpellObjectActive(object spellObj) =>
        spellObj != null && !spellObj.Equals(null) && spellIsActiveGetter != null && spellIsActiveGetter(spellObj);

    private static void EnsurePlayActorReadyAndVisible(Card card, Actor oldActor, ActorLoadState state, int transitionId, string reason)
    {
        if (card == null || !(card.GetZone() is ZonePlay || card.GetZone() is ZoneHero)) return;
        if (state != null)
        {
            if (transitionId != 0 && state.TransitionId != transitionId) return;
            if (transitionId != 0 && state.SummonInCompleted) return;
            state.ActiveWatchId++;
            state.OutSpell = null;
            state.InSpell = null;
        }
        var currentActor = card.GetActor();
        if (oldActor != null && oldActor != currentActor)
        {
            try { oldActor.Destroy(); } catch { }
        }
        if (handToPlaySummonInMethod != null)
        {
            // BeforeHandToPlaySummonIn validates RecoveryTag.TransitionId against state.TransitionId and suppresses late callbacks.
            handToPlaySummonInMethod.Invoke(card, new object[] { null, new RecoveryTag(transitionId) });
        }
        else
        {
            if (state != null) state.SummonInCompleted = true;
            currentActor?.Show();
            cardActorReadyField?.SetValue(card, true);
            cardInputEnabledField?.SetValue(card, true);
        }
        log?.LogWarning("HAND_TO_PLAY_ACTOR_RECOVERED card=" + (card.GetEntity()?.GetCardId() ?? "?")
            + " reason=" + reason);
    }

    private static bool IsDeniedOrUnavailable(string prefabPath) =>
        string.IsNullOrEmpty(prefabPath) || GameUtils.IsOnVFXDenylist(prefabPath) || !IsPrefabAvailable(prefabPath);

    private static bool IsPrefabAvailable(string prefabPath)
    {
        if (string.IsNullOrEmpty(prefabPath)) return false;
        if (assetLoaderGet == null || assetRefType == null) return true;
        try
        {
            object loader = assetLoaderGet.Invoke(null, null);
            if (loader == null) return true;
            object assetRef = CreateAssetReference(prefabPath);
            if (assetRef == null) return true;
            if (isVariantAvailable != null && assetOptionsNone != null)
                return (bool)isVariantAvailable.Invoke(loader, new[] { assetRef, assetOptionsNone });
            if (isAssetAvailable != null)
                return (bool)isAssetAvailable.Invoke(loader, new[] { assetRef });
        }
        catch { }
        return true;
    }

    private static bool TryInstantiatePrefab(string prefabPath, object target, MethodInfo callbackMethod, bool useIgnorePos)
    {
        if (string.IsNullOrEmpty(prefabPath) || target == null || callbackMethod == null
            || assetLoaderGet == null || instantiatePrefab4 == null || assetRefType == null || prefabCallbackType == null)
            return false;
        bool prevRetry = inPluginPrefabRetry;
        inPluginPrefabRetry = true;
        try
        {
            object loader = assetLoaderGet.Invoke(null, null);
            object assetRef = CreateAssetReference(prefabPath);
            object options = useIgnorePos ? assetOptionsIgnorePos : assetOptionsNone;
            if (loader == null || assetRef == null || options == null) return false;
            Delegate callback = Delegate.CreateDelegate(prefabCallbackType, target, callbackMethod);
            return (bool)instantiatePrefab4.Invoke(loader, new[] { assetRef, callback, null, options });
        }
        catch { return false; }
        finally { inPluginPrefabRetry = prevRetry; }
    }

    private static object CreateAssetReference(string prefabPath)
    {
        if (assetRefType == typeof(object) || assetRefType == typeof(string)) return prefabPath;
        var ctor = assetRefType.GetConstructor(new[] { typeof(string) });
        if (ctor != null) return ctor.Invoke(new object[] { prefabPath });
        var op = assetRefType.GetMethod("op_Implicit", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        return op?.Invoke(null, new object[] { prefabPath });
    }
}
