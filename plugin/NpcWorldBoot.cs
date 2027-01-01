using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;

// Plugin-only (not linked into tests/harness). Loads data/npc/*.json from embedded resources with the strict
// Unity-Mono-safe EmbeddedJson parser and installs NpcWorldRuntime. Called once from ClientBridge.Initialize (seam S11).
internal static class NpcWorldBoot
{
    internal static string Read(string resourceName)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException("Missing embedded resource: " + resourceName))
        using (var reader = new StreamReader(stream))
            return reader.ReadToEnd();
    }

    internal static NpcWorldCatalogs LoadCatalogs() => LoadCatalogs(null, null);

#if ENGINE_SOURCE
    private static readonly Lazy<NpcDeckLibrary> pastDecks = new Lazy<NpcDeckLibrary>(() =>
        SabberStoneCore.Loader.CampaignFormats.Past is SabberStoneCore.Loader.CampaignFormat past ? NpcDeckLibrary.ForFormat(past, false) : null);
    private static NpcDeckLibrary StandardDecks() => pastDecks.Value ?? NpcDeckLibrary.Parse(Read(NpcDeckLibrary.ResourceName));
#else
    private static NpcDeckLibrary StandardDecks() => NpcDeckLibrary.Parse(Read(NpcDeckLibrary.ResourceName));
#endif

    internal static IReadOnlyDictionary<string, int> PlayedCards() => StandardDecks().Decks.SelectMany(deck => deck.Cards)
        .GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.Sum(card => card.Count));

    private static CasualDeckCatalog CasualDecks()
    {
        if (LocalCardCatalog.PastFormat == null) return CasualDeckCatalog.Parse(Read(CasualDeckCatalog.ResourceName));
        var library = StandardDecks();
        return new CasualDeckCatalog(new NpcDeckLibrary(library.Schema, library.LibraryVersion, library.ActiveMeta,
            library.Decks.Where(deck => deck.Admission == "casual")), null);
    }

    // casual: its decks join the ranked library (admission "casual": never generated, matched or inferred on the ladder).
    // arena (#6): its drafted decks join the library too (admission "arena": likewise never served by the ladder or Casual).
    internal static NpcWorldCatalogs LoadCatalogs(CasualDeckCatalog casual, ArenaDeckCatalog arena)
    {
        NpcWorldJson.Parser = EmbeddedJson.Parse;
        var ranked = StandardDecks();
        var withCasual = casual == null ? ranked : casual.MergeInto(ranked);
        return new NpcWorldCatalogs(arena == null ? withCasual : arena.MergeInto(withCasual),
            SkillCatalog.Parse(Read(SkillCatalog.ResourceName)), PersonalityCatalog.Parse(Read(PersonalityCatalog.ResourceName)),
            NpcNotables.Parse(Read(NpcNotables.ResourceName)), NpcNameTables.Parse(Read(NpcNameTables.ResourceName)),
            NpcCosmeticPool.Parse(Read(NpcCosmeticPool.ResourceName)));
    }

    // Seam S11 startup entry (ClientBridge.Initialize, after SelectedProfile.Initialize). Points every world diagnostics sink
    // at the plugin log (rate limited), then generates and installs the world with its client seams. A failed boot logs
    // once and leaves every hook null, so ladder play keeps today's opponents (LocalDecks.NextOpponent); past patches have none and refuse the match.
    internal static bool TryInstall(Action<string> log)
    {
        var limited = NpcWorldRuntime.RateLimited(log);
        NpcCatalog.ProfileHookFailed = error => limited?.Invoke("NpcCatalog.ForDeck hook failed: " + error.GetType().Name + ": " + error.Message);
        NpcPopulationRules.Log = limited;
        DeckPlans.SeamLog = limited;
#if ENGINE_SOURCE
        FairBotState.HistoryLimitLog = limited;
#endif
        LocalDecks.ExternalDecksLog = limited;
        CasualDeckCatalog casual = null;
        try { NpcWorldJson.Parser = EmbeddedJson.Parse; casual = CasualDecks(); }
        catch (Exception failure) { limited?.Invoke("npc-world casual catalog unavailable: " + failure.Message); }
        ArenaDeckCatalog arena = null;
        try { NpcWorldJson.Parser = EmbeddedJson.Parse; if (LocalCardCatalog.PastFormat == null) arena = ArenaDeckCatalog.Parse(Read(ArenaDeckCatalog.ResourceName)); }
        catch (Exception failure) { limited?.Invoke("npc-world arena catalog unavailable: " + failure.Message); }
        bool installed = NpcWorldRuntime.TryInstallClient(() => NpcWorld.Generate(LoadCatalogs(casual, arena)), PendingNpcForDeck, log, casual, arena);
        if (installed && ClassicCompatibility.Enabled && LocalDecks.ClassicStarters.Count != 0)
        {
            try { InstallClassic(limited); }
            catch (Exception failure) when (!(failure is OutOfMemoryException)) {
                limited?.Invoke("npc-world Classic catalog unavailable: " + failure.Message);
            }
        }
        if (installed && LocalDecks.WildEnabled)
        {
            try { InstallWild(); }
            catch (Exception failure) when (!(failure is OutOfMemoryException)) {
                limited?.Invoke("npc-world Wild catalog unavailable: " + failure.Message);
            }
        }
        return installed;
    }

#if ENGINE_SOURCE
    internal static void WarmNeuralModels()
    {
        var profile = LocalLadder.Profile;
        NetworkCatalog.Warm(profile != null && (NpcAiPolicy.WantsNeural(profile.NpcDifficulty, profile.CasualAiMode)
            || NpcAiPolicy.ValidStrength(profile.SpectatorStrength)));
    }
#endif

    private static void InstallWild()
    {
#if ENGINE_SOURCE
        if (SabberStoneCore.Loader.CampaignFormats.Past is SabberStoneCore.Loader.CampaignFormat past)
        {
            NpcWorldRuntime.InstallWild(NpcDeckLibrary.ForFormat(past, true));
            return;
        }
#endif
        NpcWorldRuntime.InstallWild(NpcDeckLibrary.Parse(Read("SoloStone.Npc.wild-decks-v1.json")));
    }

    private static void InstallClassic(Action<string> log)
    {
        var library = NpcDeckLibrary.Parse(Read("SoloStone.Npc.classic-decks-v1.json"));
        // Classic Arena drafts (npc-arena-classic-*) join the Classic library; a catalog that cannot be read only costs
        // Classic Arena opponents, never the Classic ladder.
        ArenaDeckCatalog arenaClassic = null;
        try { NpcWorldJson.Parser = EmbeddedJson.Parse; arenaClassic = ArenaDeckCatalog.Parse(Read(ArenaDeckCatalog.ClassicResourceName)); }
        catch (Exception failure) when (!(failure is OutOfMemoryException)) {
            log?.Invoke("npc-world Classic arena catalog unavailable: " + failure.Message);
        }
        try { NpcWorldRuntime.InstallClassic(WithClassicRecipes(library), arenaClassic); return; }
        catch (Exception failure) when (!(failure is OutOfMemoryException)) {
            log?.Invoke("npc-world Classic recipe adaptation unavailable: " + failure.Message);
        }
        NpcWorldRuntime.InstallClassic(library, arenaClassic);
    }

    private static NpcDeckLibrary WithClassicRecipes(NpcDeckLibrary library)
    {
        var adapted = library.Decks.Where(d => d.Id == "npc-classic-beast-tracker" || d.Id == "npc-classic-apprentice-burn"
            || d.Id == "npc-classic-recruit-captain").Select(budget => {
                var templates = NativeClassicRecipes.ForClass((TAG_CLASS)LocalDecks.HeroClass(budget.Hero));
                // Pick the closest native theme to the budget list; stable template IDs break ties in every language.
                var ids = new HashSet<string>(budget.Cards.Select(c => c.Id));
                var template = templates.OrderByDescending(t => t.m_cardIds.Where(p => ids.Contains(p.Key)).Sum(p => p.Value))
                    .ThenBy(t => t.m_deckTemplateId).FirstOrDefault();
                if (template == null) return null;
                return NpcDeckLibrary.BudgetRecipe(budget, template.m_cardIds.OrderBy(p => p.Key, StringComparer.Ordinal)
                    .SelectMany(p => Enumerable.Repeat(p.Key, p.Value)));
            });
        return new NpcDeckLibrary(library.Schema, library.LibraryVersion, library.ActiveMeta, library.Decks.Concat(adapted.Where(d => d != null)));
    }

    // The saved, unsettled match's NPC when it plays this deck (pins and names the deck while NpcWorldRuntime.Active is
    // unset). Normal builds settle an interrupted pending match as Abandoned at profile open, before this boot runs.
    private static string PendingNpcForDeck(string deckId)
    {
        var pending = LocalLadder.Profile?.Pending;
        return pending != null && pending.NpcId != null && (pending.NpcDeckId ?? pending.Opponent) == deckId ? pending.NpcId : null;
    }
}
