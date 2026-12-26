internal static partial class NativeArena
{
    private static string[] BaseHeroes => LocalCoreProgression.Heroes;

    // An Arena match owns the match while its pending record says Arena, or after settlement until the client leaves
    // GAMEPLAY (tracked explicitly by LocalLadder for the current match). Run fights, co-op and hot-seat matches are
    // always excluded, and historical matches from prior scenes/sessions (LastSettledMode) never claim ownership.
    private static bool OwnsArenaMatch()
    {
        var profile = LocalLadder.Profile;
        if (profile == null) return false;
        bool nonArenaOwner = NativeRunModes.OwnsMatch
            || NativeCoopMode.OwnsMatch(ClientBridge.CurrentMatch)
            || ClientBridge.CurrentMatch?.HotSeat == true;
        bool inGameplay = SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY;
        if (!inGameplay) LocalLadder.ClearSettledArenaMatch();
        return ArenaRules.IsMatchOwned(nonArenaOwner, profile.HasPendingMatch, profile.PendingMode,
            inGameplay, LocalLadder.CurrentMatchIsArena);
    }

    // Presentation only: show the player's favorite hero skin on the Arena draft screen when the client defines it
    // (and its hero power), while ArenaRun / ArenaService keep the base HERO_01..HERO_11 class id.
    private static string DisplayHero(string baseHero)
    {
        if (string.IsNullOrEmpty(baseHero)) return string.Empty;
        string skin = LocalLadder.Profile?.DeckHero(null, baseHero) ?? baseHero;
        if (skin == baseHero) return baseHero;
        return DefLoader.Get()?.GetEntityDef(skin) != null
            && !string.IsNullOrEmpty(GameUtils.GetHeroPowerCardIdFromHero(skin)) ? skin : baseHero;
    }

    // Share the match's ownership rule: an owned Golden version applies to the base portrait.
    private static TAG_PREMIUM DisplayHeroPremium(string baseHero, string displayHero) =>
        !string.IsNullOrEmpty(baseHero) && LocalLadder.Profile?.HeroPremium(baseHero, displayHero) == 1
            ? TAG_PREMIUM.GOLDEN : TAG_PREMIUM.NORMAL;

    private static TAG_PREMIUM ClassHeroPremium(TAG_CLASS heroClass)
    {
        foreach (string hero in BaseHeroes)
            if ((int)LocalDecks.HeroClass(hero) == (int)heroClass)
                return DisplayHeroPremium(hero, DisplayHero(hero));
        return TAG_PREMIUM.NORMAL;
    }
}
