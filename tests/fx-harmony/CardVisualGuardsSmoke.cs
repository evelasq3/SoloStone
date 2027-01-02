using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

internal static class GameUtils
{
    internal static readonly HashSet<string> Denylist = new HashSet<string>();
    public static bool IsOnVFXDenylist(string path) => !string.IsNullOrEmpty(path) && Denylist.Contains(path);
}

internal static class ActorNames
{
    internal enum ACTOR_ASSET { HAND_MINION, PLAY_MINION }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string GetNameWithPremiumType(ACTOR_ASSET actorName, TAG_PREMIUM premiumType, string cardId = null, Entity player = null)
    {
        switch (premiumType)
        {
            case TAG_PREMIUM.DIAMOND: return actorName + "_Diamond_" + (cardId ?? "generic");
            case TAG_PREMIUM.SIGNATURE: return actorName + "_Signature_" + (cardId ?? "generic");
            case TAG_PREMIUM.GOLDEN: return actorName + "_Golden";
            default: return actorName + "_Normal";
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string GetZoneActor(Entity entity, TAG_ZONE zoneTag, Player controller, TAG_PREMIUM premium) =>
        GetNameWithPremiumType(zoneTag == TAG_ZONE.HAND ? ACTOR_ASSET.HAND_MINION : ACTOR_ASSET.PLAY_MINION, premium, entity?.CardId);
}

internal sealed class CardDefFixture
{
    public string m_CustomSummonSpellPath;
    public string m_GoldenCustomSummonSpellPath;
    public string m_CustomSpawnSpellPath;
    public string m_GoldenCustomSpawnSpellPath;
    public string m_CustomDeathSpellPath;
    public string m_GoldenCustomDeathSpellPath;
    public string m_CustomDiscardSpellPath;
    public string m_GoldenCustomDiscardSpellPath;

    public string GetCustomSummonSpellPath(TAG_PREMIUM premium, int variantId) =>
        premium == TAG_PREMIUM.GOLDEN
            ? (variantId != 0 ? m_GoldenCustomSummonSpellPath + ":v" + variantId : m_GoldenCustomSummonSpellPath)
            : m_CustomSummonSpellPath;

    public string GetCustomSpawnSpellPath(TAG_PREMIUM premium, int variantId) =>
        premium == TAG_PREMIUM.GOLDEN
            ? (variantId != 0 ? m_GoldenCustomSpawnSpellPath + ":v" + variantId : m_GoldenCustomSpawnSpellPath)
            : m_CustomSpawnSpellPath;
}

internal sealed class DisposableCardDefFixture
{
    public CardDefFixture CardDef { get; set; }
}

public delegate void PrefabCallback<T>(object assetRef, T go, object callbackData);

internal partial class Card
{
    public sealed class PrefabLoadRequest
    {
        internal readonly string Path;
        internal PrefabLoadRequest(string path) { Path = path; }
    }

    public delegate void CardPrefabLoadedHandler(Card card, object assetRef, GameObject go);

    internal DisposableCardDefFixture m_cardDef;
    internal bool m_actorLoading;
    internal bool m_inputEnabled = true;
    internal Zone m_zone;
    internal Zone m_prevZone;
    internal Spell BestSummonSpell;
    internal Spell LoadedSummonSpell, LoadedSpawnSpell, LoadedDeathSpell, LoadedDiscardSpell;
    internal int FinishSpellLoads, FinishActorLoads, SummonInFinishes, SummonOutFinishes;
    internal readonly List<IEnumerator> Coroutines = new List<IEnumerator>();

    public Zone GetPrevZone() => m_prevZone;
    public bool IsActorReady() => m_actorReady;
    public bool IsActorLoading() => m_actorLoading;
    public bool IsInputEnabled() => (Entity == null || !Entity.HasQueuedChangeEntity()) && m_inputEnabled;
    public object StartCoroutine(IEnumerator routine) { Coroutines.Add(routine); return routine; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public Spell GetBestSummonSpell() => BestSummonSpell;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public SpellType DetermineSummonOutSpell_HandToPlay(Card card) => SpellType.SUMMON_OUT;

    private static readonly CardPrefabLoadedHandler s_onSummonLoaded =
        (card, asset, go) => card.InvokeOnCustomSummonSpellLoaded(go);
    private static readonly CardPrefabLoadedHandler s_onSpawnLoaded =
        (card, asset, go) => card.InvokeOnCustomSpawnSpellLoaded(go);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private PrefabLoadRequest MakeCustomSpellLoadRequest(Func<TAG_PREMIUM, int, string> customPathGetter, CardPrefabLoadedHandler loadCallback)
    {
        TAG_PREMIUM premium = Entity?.GetPremiumType() ?? TAG_PREMIUM.NORMAL;
        int variant = Entity?.GetPremiumVariantID() ?? 0;
        string text = customPathGetter(premium, variant);
        if (string.IsNullOrEmpty(text) || GameUtils.IsOnVFXDenylist(text)) return null;
        return new PrefabLoadRequest(text);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnCustomSummonSpellLoaded(object assetRef, GameObject go, object callbackData)
    {
        LoadedSummonSpell = go?.GetComponent(typeof(Spell)) as Spell;
        FinishSpellLoads++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnCustomSpawnSpellLoaded(object assetRef, GameObject go, object callbackData)
    {
        LoadedSpawnSpell = go?.GetComponent(typeof(Spell)) as Spell;
        FinishSpellLoads++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnCustomDeathSpellLoaded(object assetRef, GameObject go, object callbackData)
    {
        LoadedDeathSpell = go?.GetComponent(typeof(Spell)) as Spell;
        FinishSpellLoads++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnCustomDiscardSpellLoaded(object assetRef, GameObject go, object callbackData)
    {
        LoadedDiscardSpell = go?.GetComponent(typeof(Spell)) as Spell;
        FinishSpellLoads++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnActorLoaded(object assetRef, GameObject go, object callbackData)
    {
        if (go == null) return;
        var loaded = go.GetComponent<Actor>();
        if (loaded == null) return;
        var prev = Actor;
        Actor = loaded;
        FinishActorLoad(prev);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void FinishActorLoad(Actor oldActor)
    {
        m_actorLoading = false;
        FinishActorLoads++;
        OnActorChanged(oldActor);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnActorChanged(Actor oldActor)
    {
        if (m_prevZone is ZoneHand && (m_zone is ZonePlay || m_zone is ZoneHero))
        {
            if (oldActor?.LoadedOutSpell != null && BestSummonSpell != null)
            {
                m_inputEnabled = false;
                m_actorReady = false;
            }
            Actor?.Hide();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OnSpellFinished_HandToPlay_SummonOut(Spell spell, object userData)
    {
        SummonOutFinishes++;
        Actor?.Show();
        if (BestSummonSpell == null) return;
    }

    internal string InvokeMakeSummonRequest(Func<TAG_PREMIUM, int, string> getter) =>
        MakeCustomSpellLoadRequest(getter, s_onSummonLoaded)?.Path;
    internal string InvokeMakeSpawnRequest(Func<TAG_PREMIUM, int, string> getter) =>
        MakeCustomSpellLoadRequest(getter, s_onSpawnLoaded)?.Path;
    internal void InvokeOnCustomSummonSpellLoaded(GameObject go) => OnCustomSummonSpellLoaded("summon", go, null);
    internal void InvokeOnCustomSpawnSpellLoaded(GameObject go) => OnCustomSpawnSpellLoaded("spawn", go, null);
    internal void InvokeOnCustomDeathSpellLoaded(GameObject go) => OnCustomDeathSpellLoaded("death", go, null);
    internal void InvokeOnCustomDiscardSpellLoaded(GameObject go) => OnCustomDiscardSpellLoaded("discard", go, null);
    internal void InvokeOnActorLoaded(GameObject go) => OnActorLoaded("actor", go, null);
    internal void InvokeOnActorChanged(Actor oldActor) => OnActorChanged(oldActor);
    internal void InvokeSummonOutFinished(Actor oldActor, Spell spell = null) =>
        OnSpellFinished_HandToPlay_SummonOut(spell ?? oldActor?.LoadedOutSpell, oldActor);
    internal void InvokeSummonInFinished(Spell spell = null) =>
        OnSpellFinished_HandToPlay_SummonIn(spell ?? BestSummonSpell, null);
    internal AssetLoader.PrefabCallback ActorLoadedCallback => OnActorLoaded;
}

// Decoy overloads with mismatched callback delegate or mismatched return type must never be patched.
internal sealed class CardDecoyOverloads : Card
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private PrefabLoadRequest MakeCustomSpellLoadRequest(Func<TAG_PREMIUM, int, string> getter, Action<Card, object, GameObject> wrong37_2Callback) =>
        new PrefabLoadRequest(getter(TAG_PREMIUM.GOLDEN, 0));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private object MakeCustomSpellLoadRequest(Func<TAG_PREMIUM, int, string> getter, CardPrefabLoadedHandler rightCallbackWrongReturn) =>
        getter(TAG_PREMIUM.GOLDEN, 0);

    internal string InvokeDecoy37_2Callback(Func<TAG_PREMIUM, int, string> g) => MakeCustomSpellLoadRequest(g, (Action<Card, object, GameObject>)((_, __, ___) => { }))?.Path;
    internal string InvokeDecoy37_2Return(Func<TAG_PREMIUM, int, string> g) => (string)MakeCustomSpellLoadRequest(g, (CardPrefabLoadedHandler)((_, __, ___) => { }));
}

// Class carrying decoy overloads alongside the real 37.2 overload: only the exact 37.2 overload may be patched.
internal sealed class Card37_2WithDecoys : Card
{
    private static readonly CardPrefabLoadedHandler s_onSummonLoaded =
        (card, asset, go) => card.InvokeOnCustomSummonSpellLoaded(go);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private PrefabLoadRequest MakeCustomSpellLoadRequest(Func<TAG_PREMIUM, int, string> getter, Action<GameObject> decoyCallback) =>
        new PrefabLoadRequest(getter(TAG_PREMIUM.GOLDEN, 0));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private string MakeCustomSpellLoadRequest(string customPath, string goldenCustomPath, PrefabCallback<GameObject> decoyReturn37_0) =>
        goldenCustomPath ?? customPath;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private PrefabLoadRequest MakeCustomSpellLoadRequest(Func<TAG_PREMIUM, int, string> getter, CardPrefabLoadedHandler loadCallback)
    {
        string text = getter(Entity?.GetPremiumType() ?? TAG_PREMIUM.NORMAL, Entity?.GetPremiumVariantID() ?? 0);
        return string.IsNullOrEmpty(text) ? null : new PrefabLoadRequest(text);
    }

    internal string InvokeDecoyCallback(Func<TAG_PREMIUM, int, string> g) => MakeCustomSpellLoadRequest(g, _ => { })?.Path;
    internal string InvokeDecoyReturn(string baseP, string goldP) => MakeCustomSpellLoadRequest(baseP, goldP, (_, __, ___) => { });
    internal string InvokeReal37_2(Func<TAG_PREMIUM, int, string> g) => MakeCustomSpellLoadRequest(g, s_onSummonLoaded)?.Path;
}

internal static class CardVisualGuardsSmoke
{
    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception("CardVisualGuardsSmoke: " + description);
    }

    internal static void Run()
    {
        var harmony = new Harmony("test.native-card-visual-guards");
        var log = new ManualLogSource();
        var loader = new AssetLoader { Accept = true };
        AssetLoader.Instance = loader;
        ClientBridge.OwnsLiveMatch = true;
        try
        {
            NativeCardVisualGuards.Initialize(harmony, log);
            NativeCardVisualGuards.InstallMakeCustomSpellLoadRequestPatch(harmony, typeof(Card37_2WithDecoys));
            Check(log.Messages.Count == 0, "visual guards (37.2 shape) install cleanly under HarmonyX 2.9.0");
            NativeCardVisualGuards.InstallMakeCustomSpellLoadRequestPatch(harmony, typeof(CardDecoyOverloads));
            Check(log.Messages.Count == 1 && log.Messages[0].Contains("CardDecoyOverloads.MakeCustomSpellLoadRequest"),
                "decoy-only type logs missing target and patches zero decoy overloads");
            VerifyPetSpellTargetIsolation();
            VerifyGoldenCustomSpellFallback(loader);
            VerifyPremiumActorAndHandToPlayRecovery(loader);
        }
        finally
        {
            ClientBridge.OwnsLiveMatch = false;
            AssetLoader.Instance = null;
            GameUtils.Denylist.Clear();
            harmony.UnpatchSelf();
        }
        Console.WriteLine("PASS native card visual guards (#598 single+bulk pet VFX isolation, #732 37.2 Golden custom spells, #299 actor/hand-to-play recovery)");
    }

    private static Card AttachCard(Entity entity)
    {
        var card = new Card { Entity = entity };
        var go = new GameObject { AttachedCard = card };
        card.GameObj = go;
        entity.Card = card;
        return card;
    }

    private static void VerifyPetSpellTargetIsolation()
    {
        var petByType = new Entity { Id = 901, CardType = TAG_CARDTYPE.PET, Zone = TAG_ZONE.PLAY };
        var petByZone = new Entity { Id = 902, CardType = TAG_CARDTYPE.MINION, Zone = TAG_ZONE.COSMETIC };
        var minionAEnt = new Entity { Id = 101, CardType = TAG_CARDTYPE.MINION, Zone = TAG_ZONE.PLAY };
        var minionBEnt = new Entity { Id = 102, CardType = TAG_CARDTYPE.MINION, Zone = TAG_ZONE.PLAY };
        var setAsidePet = new Entity { Id = 903, CardType = TAG_CARDTYPE.PET, Zone = TAG_ZONE.INVALID };

        var petCardA = AttachCard(petByType);
        var petCardB = AttachCard(petByZone);
        var minionA = AttachCard(minionAEnt);
        var minionB = AttachCard(minionBEnt);
        AttachCard(setAsidePet);

        var spell = new Spell();
        var controller = new SpellController();
        Check(!spell.IsValidSpellTarget(petByType) && !spell.IsValidSpellTarget(petByZone) && spell.IsValidSpellTarget(minionAEnt),
            "#598 Spell.IsValidSpellTarget rejects PET and COSMETIC entities and keeps real targets");
        Check(spell.InvokeGetTargetCard(0, new PowerTask { Power = petCardA }) == null
            && spell.InvokeGetTargetCard(0, new PowerTask { Power = petCardB }) == null
            && spell.InvokeGetTargetCard(0, new PowerTask { Power = minionA }) == minionA,
            "#598 Spell.GetTargetCardFromPowerTask filters out cosmetic pet tasks");
        Check(controller.InvokeGetTargetCard(new PowerTask { Power = petCardA }) == null
            && controller.InvokeGetTargetCard(new PowerTask { Power = petCardB }) == null
            && controller.InvokeGetTargetCard(new PowerTask { Power = minionA }) == minionA,
            "#598 SpellController.GetTargetCardFromPowerTask filters out cosmetic pet tasks");

        spell.AddTarget(petCardA.GameObj);
        spell.AddTarget(minionA.GameObj);
        controller.AddTarget(petCardA);
        controller.AddTarget(petCardB);
        controller.AddTarget(minionA);
        Check(spell.Targets.SequenceEqual(new[] { minionA.GameObj })
            && controller.ControllerTargets.SequenceEqual(new[] { minionA }),
            "#598 single AddTarget blocks pet GameObjects/Cards while allowing real targets");

        // Bulk Spell.AddTargets & SuperSpell.AddVisualTargets preserve caller list and keep non-pet order:
        var mixedList = new List<GameObject> { minionA.GameObj, petCardA.GameObj, minionB.GameObj, petCardB.GameObj };
        var bulkSpell = new Spell();
        bulkSpell.AddTargets(mixedList);
        Check(mixedList.Count == 4 && bulkSpell.Targets.SequenceEqual(new[] { minionA.GameObj, minionB.GameObj }),
            "#598 bulk Spell.AddTargets strips cosmetic pets without mutating caller list");

        // SuperSpell metadata target-index mapping preservation when skipping a pet in the middle:
        var super = new SuperSpell();
        super.InvokeAddTargetFromMetaData(10, minionA);
        super.InvokeAddTargetFromMetaData(20, petCardA);
        super.InvokeAddTargetFromMetaData(30, minionB);
        super.AddAllTargetsAsVisualTargets();
        Check(super.Targets.SequenceEqual(new[] { minionA.GameObj, minionB.GameObj })
            && super.GetVisualTargets().SequenceEqual(new[] { minionA.GameObj, minionB.GameObj })
            && super.m_targetToMetaDataMap.Count == 2
            && super.m_targetToMetaDataMap[0] == 10 && super.m_targetToMetaDataMap[1] == 30
            && super.m_visualToTargetIndexMap.Count == 2
            && super.m_visualToTargetIndexMap[0] == 0 && super.m_visualToTargetIndexMap[1] == 1,
            "#598 SuperSpell.AddTargetFromMetaData skips pets before recording metadata index maps");

        var visualBulk = new SuperSpell();
        visualBulk.AddVisualTarget(petCardA.GameObj);
        visualBulk.AddVisualTargets(mixedList);
        Check(visualBulk.GetVisualTargets().SequenceEqual(new[] { minionA.GameObj, minionB.GameObj }),
            "#598 SuperSpell.AddVisualTarget/AddVisualTargets strip cosmetic pets");

        // SuperSpell.GenerateCreatedCardsTargets filters created pet visual targets and set-aside pet IDs:
        var gs = new GameState(new PowerProcessor());
        gs.Entities[setAsidePet.Id] = setAsidePet;
        gs.Entities[minionAEnt.Id] = minionAEnt;
        GameState.Instance = gs;
        var createdSpell = new SuperSpell
        {
            m_taskList = new PowerTaskList
            {
                Tasks = new List<PowerTask>
                {
                    new PowerTask { Power = minionAEnt },
                    new PowerTask { Power = petByType },
                    new PowerTask { Power = minionBEnt },
                    new PowerTask { Power = setAsidePet }
                }
            }
        };
        createdSpell.InvokeGenerateCreatedCardsTargets(TAG_ZONE.PLAY);
        GameState.Instance = null;
        Check(createdSpell.GetVisualTargets().SequenceEqual(new[] { minionA.GameObj, minionB.GameObj })
            && !createdSpell.SetAsideIds.Contains(setAsidePet.Id),
            "#598 SuperSpell.GenerateCreatedCardsTargets removes pet visual targets and set-aside pet IDs");
    }

    private static void VerifyGoldenCustomSpellFallback(AssetLoader loader)
    {
        var def = new CardDefFixture
        {
            m_CustomSummonSpellPath = "Base_Vereesa_Summon.prefab:1111",
            m_GoldenCustomSummonSpellPath = "Golden_Vereesa_Summon.prefab:2222",
            m_CustomSpawnSpellPath = "Base_Spawn.prefab:3333",
            m_GoldenCustomSpawnSpellPath = "Golden_Spawn.prefab:4444",
            m_CustomDeathSpellPath = "Base_Death.prefab:5555",
            m_GoldenCustomDeathSpellPath = "Golden_Death.prefab:6666",
            m_CustomDiscardSpellPath = "Base_Discard.prefab:7777",
            m_GoldenCustomDiscardSpellPath = "Golden_Discard.prefab:8888"
        };

        // --- Reactive retry across all 4 slots (Summon/Spawn/Death/Discard) when Golden instantiation returns null ---
        var goldenCardDef = new Card
        {
            Entity = new Entity { CardId = "TIME_609t2", Premium = TAG_PREMIUM.GOLDEN },
            m_cardDef = new DisposableCardDefFixture { CardDef = def }
        };
        loader.Unavailable.Clear();
        var fallbackSpell = new Spell();
        var requested = new List<string>();
        loader.CustomInstantiate = (asset, callback, entry, options) =>
        {
            requested.Add(asset.ToString());
            callback(asset, new GameObject { AttachedSpell = fallbackSpell }, entry);
            return true;
        };
        goldenCardDef.InvokeOnCustomSummonSpellLoaded(null);
        goldenCardDef.InvokeOnCustomSpawnSpellLoaded(null);
        goldenCardDef.InvokeOnCustomDeathSpellLoaded(null);
        goldenCardDef.InvokeOnCustomDiscardSpellLoaded(null);
        loader.CustomInstantiate = null;

        Check(goldenCardDef.LoadedSummonSpell == fallbackSpell && goldenCardDef.LoadedSpawnSpell == fallbackSpell
            && goldenCardDef.LoadedDeathSpell == fallbackSpell && goldenCardDef.LoadedDiscardSpell == fallbackSpell
            && goldenCardDef.FinishSpellLoads == 4 && requested.Count == 4,
            "#732 failed Golden Summon/Spawn/Death/Discard instantiation retries base custom spell once");

        // --- 37.2 variant-aware Func<TAG_PREMIUM,int,string> getter shape ---
        var golden37_2 = new Card
        {
            Entity = new Entity { CardId = "JAIL_882", Premium = TAG_PREMIUM.GOLDEN, PremiumVariantId = 7 },
            // Intentionally leave m_cardDef null to prove 37.2 uses the variant-aware getter directly!
            m_cardDef = null
        };
        string variantGoldenSummon = def.GetCustomSummonSpellPath(TAG_PREMIUM.GOLDEN, 7);
        Check(golden37_2.InvokeMakeSummonRequest(def.GetCustomSummonSpellPath) == variantGoldenSummon,
            "#732 37.2 available variant Golden custom spell preserves variant Golden path");

        loader.Unavailable.Add(variantGoldenSummon);
        Check(golden37_2.InvokeMakeSummonRequest(def.GetCustomSummonSpellPath) == def.m_CustomSummonSpellPath,
            "#732 37.2 unavailable variant Golden custom spell falls back to base path via wrapped getter");
        loader.Unavailable.Clear();

        // Pass 2 Finding 2: 37.2 empty ("") or null Golden path falls back to available base path instead of dropping request:
        Check(golden37_2.InvokeMakeSummonRequest((p, v) => p == TAG_PREMIUM.GOLDEN ? "" : def.m_CustomSummonSpellPath)
            == def.m_CustomSummonSpellPath,
            "#732 37.2 empty Golden path from getter falls back to available base custom spell path");
        Check(golden37_2.InvokeMakeSummonRequest((p, v) => p == TAG_PREMIUM.GOLDEN ? null : def.m_CustomSummonSpellPath)
            == def.m_CustomSummonSpellPath,
            "#732 37.2 null Golden path from getter falls back to available base custom spell path");

        // Pass 2 Finding 3: Decoy overloads with wrong callback delegate or return type are never patched:
        loader.Unavailable.Add("Missing_Golden.prefab:9999");
        var decoyOnly = new CardDecoyOverloads
        {
            Entity = new Entity { CardId = "JAIL_882", Premium = TAG_PREMIUM.GOLDEN }
        };
        Check(decoyOnly.InvokeDecoy37_2Callback((p, _) => p == TAG_PREMIUM.GOLDEN ? "Missing_Golden.prefab:9999" : def.m_CustomSummonSpellPath) == "Missing_Golden.prefab:9999"
            && decoyOnly.InvokeDecoy37_2Return((p, _) => p == TAG_PREMIUM.GOLDEN ? "Missing_Golden.prefab:9999" : def.m_CustomSummonSpellPath) == "Missing_Golden.prefab:9999",
            "#732 decoy overloads with mismatched callback or return type remain unpatched");
        var mixedDecoys = new Card37_2WithDecoys
        {
            Entity = new Entity { CardId = "JAIL_882", Premium = TAG_PREMIUM.GOLDEN }
        };
        Func<TAG_PREMIUM, int, string> missingGoldenGetter =
            (p, _) => p == TAG_PREMIUM.GOLDEN ? "Missing_Golden.prefab:9999" : def.m_CustomSummonSpellPath;
        Check(mixedDecoys.InvokeDecoyCallback(missingGoldenGetter) == "Missing_Golden.prefab:9999"
            && mixedDecoys.InvokeDecoyReturn(def.m_CustomSummonSpellPath, "Missing_Golden.prefab:9999") == "Missing_Golden.prefab:9999"
            && mixedDecoys.InvokeReal37_2(missingGoldenGetter) == def.m_CustomSummonSpellPath,
            "#732 exact signature + return-type match patches real 37.2 overload while skipping sibling decoys");
        loader.Unavailable.Clear();

        // 37.2 reactive retry after variant getter returned available path whose prefab instantiated without a Spell:
        string variantGoldenSpawn = def.GetCustomSpawnSpellPath(TAG_PREMIUM.GOLDEN, 7);
        Check(golden37_2.InvokeMakeSpawnRequest(def.GetCustomSpawnSpellPath) == variantGoldenSpawn,
            "#732 37.2 records variant spawn paths during request");
        requested.Clear();
        loader.CustomInstantiate = (asset, callback, entry, options) =>
        {
            requested.Add(asset.ToString());
            callback(asset, new GameObject { AttachedSpell = fallbackSpell }, entry);
            return true;
        };
        golden37_2.InvokeOnCustomSpawnSpellLoaded(null);
        loader.CustomInstantiate = null;
        Check(golden37_2.LoadedSpawnSpell == fallbackSpell && golden37_2.FinishSpellLoads == 1
            && requested.SequenceEqual(new[] { def.m_CustomSpawnSpellPath }),
            "#732 37.2 reactive fallback retries recorded base path once even without legacy CardDef fields");
    }

    private static void VerifyPremiumActorAndHandToPlayRecovery(AssetLoader loader)
    {
        // 1. #299 Signature play actor bundle unavailable -> cascades Signature -> Golden -> Normal.
        loader.Unavailable.Clear();
        loader.Unavailable.Add("PLAY_MINION_Signature_JAIL_850");
        Check(ActorNames.GetNameWithPremiumType(ActorNames.ACTOR_ASSET.PLAY_MINION, TAG_PREMIUM.SIGNATURE, "JAIL_850") == "PLAY_MINION_Golden",
            "#299 missing Signature actor falls back to Golden when Golden is available");
        loader.Unavailable.Add("PLAY_MINION_Golden");
        Check(ActorNames.GetNameWithPremiumType(ActorNames.ACTOR_ASSET.PLAY_MINION, TAG_PREMIUM.SIGNATURE, "JAIL_850") == "PLAY_MINION_Normal",
            "#299 missing Signature and Golden actors fall back to Normal");
        loader.Unavailable.Clear();

        // 2. #299 Rejected Signature actor load retries Normal actor and completes load once.
        var maiev = new Card
        {
            Entity = new Entity { CardId = "JAIL_850", Premium = TAG_PREMIUM.SIGNATURE, Zone = TAG_ZONE.PLAY },
            m_prevZone = new ZoneHand(),
            m_zone = new ZonePlay(),
            m_actorLoading = true
        };
        var recoveredActor = new Actor();
        loader.CustomInstantiate = (asset, callback, entry, options) =>
        {
            if (asset.ToString() == "PLAY_MINION_Normal")
            {
                callback(asset, new GameObject { AttachedActor = recoveredActor }, entry);
                return true;
            }
            return false;
        };
        loader.InstantiatePrefab("PLAY_MINION_Signature_JAIL_850", maiev.ActorLoadedCallback, null, AssetLoadingOptions.IgnorePrefabPosition);
        loader.CustomInstantiate = null;
        Check(!maiev.IsActorLoading() && maiev.Actor == recoveredActor && recoveredActor.IsShown()
            && maiev.IsActorReady() && maiev.IsInputEnabled() && maiev.FinishActorLoads == 1 && maiev.SummonInFinishes == 1,
            "#299 rejected Signature actor load retries Normal actor and completes FinishActorLoad/SummonIn once");

        // 3. Finding 2: Double synchronous rejection (both initial load AND Normal retry return false synchronously)
        // must NOT re-enter AfterInstantiatePrefab or call FinishActorLoad / SummonIn twice!
        var existingActor = new Actor { Shown = false };
        var doubleRejected = new Card
        {
            Entity = new Entity { CardId = "JAIL_850", Premium = TAG_PREMIUM.SIGNATURE, Zone = TAG_ZONE.PLAY },
            Actor = existingActor,
            m_prevZone = new ZoneHand(),
            m_zone = new ZonePlay(),
            m_actorLoading = true,
            m_actorReady = false,
            m_inputEnabled = false
        };
        int retryAttempts = 0;
        loader.CustomInstantiate = (asset, callback, entry, options) => { retryAttempts++; return false; };
        loader.InstantiatePrefab("PLAY_MINION_Signature_JAIL_850", doubleRejected.ActorLoadedCallback, null, AssetLoadingOptions.IgnorePrefabPosition);
        loader.CustomInstantiate = null;
        Check(retryAttempts == 2 && doubleRejected.FinishActorLoads == 1 && doubleRejected.SummonInFinishes == 1
            && !doubleRejected.IsActorLoading() && existingActor.IsShown() && doubleRejected.IsActorReady(),
            "#299 double synchronous InstantiatePrefab rejection suppresses nested re-entry and completes FinishActorLoad exactly once");

        // 4. Finding 3a: Normal completion while Entity.HasQueuedChangeEntity() makes card.IsInputEnabled() return false
        // must NOT trick AfterHandToPlaySummonOut or WatchHandToPlay into running SummonIn a second time!
        var queuedEntity = new Entity { CardId = "JAIL_850", Zone = TAG_ZONE.PLAY, QueuedChangeEntity = true };
        var normalOut = new Spell();
        normalOut.ChangeStateImpl(FixtureState.Birth);
        var normalIn = new Spell();
        normalIn.ChangeStateImpl(FixtureState.Action);
        var normalHandActor = new Actor { Shown = true, LoadedOutSpell = normalOut };
        var normalPlayActor = new Actor { Shown = true };
        var normalCard = new Card
        {
            Entity = queuedEntity,
            Actor = normalPlayActor,
            BestSummonSpell = normalIn,
            m_prevZone = new ZoneHand(),
            m_zone = new ZonePlay()
        };
        Time.Now = 20f;
        normalCard.InvokeOnActorChanged(normalHandActor);
        Check(normalCard.Coroutines.Count == 1, "watchdog armed while HandToPlay spells are active");
        normalOut.ChangeStateImpl(FixtureState.None);
        normalCard.InvokeSummonOutFinished(normalHandActor);
        normalIn.ChangeStateImpl(FixtureState.None);
        normalCard.InvokeSummonInFinished();
        // Because QueuedChangeEntity is true, normalCard.IsInputEnabled() is still false even though SummonIn finished!
        Check(!normalCard.IsInputEnabled() && normalCard.m_inputEnabled && normalCard.SummonInFinishes == 1,
            "native SummonIn completed once while IsInputEnabled() remains false due to queued entity change");
        Time.Now = 30f;
        Check(!normalCard.Coroutines[0].MoveNext() && normalCard.SummonInFinishes == 1,
            "watchdog invalidates immediately on native SummonIn completion despite IsInputEnabled()==false");

        // 5. Finding 3b: Watchdog timeout recovery followed by late native SummonOut / SummonIn callbacks
        // must suppress duplicate callbacks so SummonInFinishes stays 1!
        var activeOut = new Spell();
        activeOut.ChangeStateImpl(FixtureState.Birth);
        var activeIn = new Spell();
        activeIn.ChangeStateImpl(FixtureState.Action);
        var handActor2 = new Actor { Shown = true, LoadedOutSpell = activeOut };
        var playActor2 = new Actor { Shown = true };
        var stalled = new Card
        {
            Entity = new Entity { CardId = "JAIL_850", Zone = TAG_ZONE.PLAY },
            Actor = playActor2,
            BestSummonSpell = activeIn,
            m_prevZone = new ZoneHand(),
            m_zone = new ZonePlay()
        };
        Time.Now = 40f;
        stalled.InvokeOnActorChanged(handActor2);
        Check(!playActor2.IsShown() && !stalled.IsInputEnabled() && stalled.Coroutines.Count == 1,
            "while transition spells are genuinely active, native transition owns visibility");
        var watch = stalled.Coroutines[0];
        Check(watch.MoveNext() && !playActor2.IsShown(), "watchdog waits while transition spells remain active before timeout");
        Time.Now = 47f;
        Check(!watch.MoveNext() && handActor2.ActorDestroyed && playActor2.IsShown()
            && stalled.IsActorReady() && stalled.IsInputEnabled() && stalled.SummonInFinishes == 1,
            "#299 stalled custom summon transition recovers JAIL_850 visibility and attack input at timeout");
        // Fire late native SummonOut and SummonIn callbacks after watchdog recovery:
        stalled.InvokeSummonOutFinished(handActor2);
        stalled.InvokeSummonInFinished();
        Check(stalled.SummonOutFinishes == 0 && stalled.SummonInFinishes == 1,
            "late native SummonOut and SummonIn callbacks after watchdog recovery are suppressed");

        // 6. Pass 2 Finding 1: Overlapping HandToPlay transitions on the SAME Card (e.g. bounce + replay):
        // Late SummonOut and SummonIn callbacks from Transition 1 must NOT complete Transition 2 or invalidate Transition 2's watchdog!
        var outT1 = new Spell(); outT1.ChangeStateImpl(FixtureState.Birth);
        var inT1 = new Spell(); inT1.ChangeStateImpl(FixtureState.Action);
        var handActorT1 = new Actor { Shown = true, LoadedOutSpell = outT1 };
        var playActorT1 = new Actor { Shown = true };
        var replayed = new Card
        {
            Entity = new Entity { CardId = "JAIL_850", Zone = TAG_ZONE.PLAY },
            Actor = playActorT1,
            BestSummonSpell = inT1,
            m_prevZone = new ZoneHand(),
            m_zone = new ZonePlay()
        };
        Time.Now = 60f;
        replayed.InvokeOnActorChanged(handActorT1); // Transition 1 starts
        // Bounce & immediate replay on the SAME Card before Transition 1 callbacks arrive:
        var outT2 = new Spell(); outT2.ChangeStateImpl(FixtureState.Birth);
        var inT2 = new Spell(); inT2.ChangeStateImpl(FixtureState.Action);
        var handActorT2 = new Actor { Shown = true, LoadedOutSpell = outT2 };
        var playActorT2 = new Actor { Shown = true };
        replayed.Actor = playActorT2;
        replayed.BestSummonSpell = inT2;
        Time.Now = 61f;
        replayed.InvokeOnActorChanged(handActorT2); // Transition 2 starts (Coroutines[1])
        var watchT1 = replayed.Coroutines[0];
        var watchT2 = replayed.Coroutines[1];
        Check(!watchT1.MoveNext(), "Transition 1 watchdog invalidates as soon as Transition 2 begins");
        // Late SummonOut and SummonIn from Transition 1 arrive while Transition 2's outT2 is still running:
        replayed.InvokeSummonOutFinished(handActorT1, outT1);
        replayed.InvokeSummonInFinished(inT1);
        Check(replayed.SummonOutFinishes == 0 && replayed.SummonInFinishes == 0 && !playActorT2.IsShown() && watchT2.MoveNext(),
            "late Transition 1 SummonOut/SummonIn callbacks during Transition 2 SummonOut are ignored and keep Transition 2 watchdog alive");
        // Transition 2's own SummonOut finishes (arming SummonIn for inT2):
        outT2.ChangeStateImpl(FixtureState.None);
        replayed.InvokeSummonOutFinished(handActorT2, outT2);
        Check(replayed.SummonOutFinishes == 1 && replayed.SummonInFinishes == 0,
            "Transition 2's own SummonOut executes normally");
        // Another late SummonIn callback carrying Transition 1's inT1 arrives AFTER Transition 2 armed SummonIn:
        replayed.InvokeSummonInFinished(inT1);
        Check(replayed.SummonInFinishes == 0 && !replayed.IsActorReady() && watchT2.MoveNext(),
            "late Transition 1 SummonIn callback is still rejected after Transition 2 arms SummonIn, preserving Transition 2 watchdog");
        // Now let Transition 2 stall past its timeout to prove Transition 2's watchdog was never invalidated and recovers cleanly:
        Time.Now = 68f;
        Check(!watchT2.MoveNext() && handActorT2.ActorDestroyed && playActorT2.IsShown()
            && replayed.IsActorReady() && replayed.IsInputEnabled() && replayed.SummonInFinishes == 1,
            "Transition 2 watchdog remains active and recovers Transition 2 cleanly at timeout");
    }
}
