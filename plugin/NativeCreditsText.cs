using System;
using System.Globalization;

// SoloStone Credits popup: copy, pages, pagination state and test-control ids. Pure logic (no Unity), so deck-ui and test-control check it on the Mac.
// Opening Blizzard/core credits followed by the six contributor roles from Discord #credits.
// Plain text only (no em-dashes, rich tags, or emojis) so the pinned enUS font renders cleanly.
internal static class NativeCreditsText
{
    internal const string ButtonObject = "SoloStoneCreditsButton";
    internal const string ButtonLabel = "Credits";
    internal const string HomeId = "home.credits";
    internal const string PopupPrefix = "LOCAL_SOLOSTONE_CREDITS_";
    internal const string NextId = "credits.next", CloseId = "credits.close";
    internal const string NextLabel = "NEXT", CloseLabel = "CLOSE";

    internal readonly struct CreditsPage
    {
        internal readonly string Key, Role, Body;
        internal CreditsPage(string key, string role, string body) { Key = key; Role = role; Body = body; }
        internal string TitleKey => "credits." + Key + ".title";
        internal string BodyKey => "credits." + Key + ".body";
    }

    internal static readonly CreditsPage[] Pages = {
        new CreditsPage("intro", "CREDITS",
            "Hearthstone is made by Blizzard Entertainment.\n" +
            "Thanks to the designers, artists, writers, composers, voice actors, and engineers who created the game.\n\n" +
            "Hearthstone's cards, art, audio, characters, and game design belong to Blizzard Entertainment, Inc.\n" +
            "SoloStone is an unofficial fan mod, not affiliated with or endorsed by Blizzard.\n\n" +
            "SoloStone is a small volunteer project to run Hearthstone offline for single-player play and community mods.\n" +
            "Built on SabberStone, BepInEx, and Harmony."),
        new CreditsPage("stonesmiths", "STONESMITHS",
            "Code, modes, tools, and fixes.\n\n" +
            "KeyStarr - Creator: engine, plugin, launcher, Wild, Arena, Duels, AI\n" +
            "Slayer - Dungeon Run, Monster Hunt, Classic, Blackrock, Duels, macOS, CI\n" +
            "bubbl3 - Deck Tracker, Stats, Linux/Wine, Options, languages, DH\n" +
            "Wiggy - Wild card crashes & freezes, Proton/Linux, Solo Back, AI, CI\n" +
            "Vladislove - Tracker locales, 37.0, card flight, glow, save/FPS, VFX\n" +
            "AyLmao - AI wave 1, resizable tracker, Classic UI, Feats, Sylvanas\n" +
            "blamefire - Dalaran Heist, Tombs of Terror, chapter run framework\n" +
            "HY-Kai741 - Path of Arthas, Scholomance, Barrens, Stormwind, Nathria, Tides\n" +
            "Mryicode - Turn-90 draw, mulligan order, hero triggers, taught spells\n" +
            "Helmonhm (Imbue FX, Multi-Strike, HP UI), Ruslikisss (TITANS, MotLK, Badlands)\n" +
            "CR.OVER.9.8 & Tom (Catrina, Floop, buffs), evelasq3 (60 FPS, loaners)\n" +
            "More: Molter, Zephyrus00, 1269bc, Malekabokhatwa, kaister1231, youlingse"),
        new CreditsPage("lorekeepers", "LOREKEEPERS",
            "Retail rules checks and Wild animation logs.\n\n" +
            "Zephyrus00 - Retail rules across 18+ threads, 37.2/Brawl logs, video proofs\n" +
            "Evan - 874 scrubbed retail replays (5,578 cards) powering +56 animations\n" +
            "Vladislove - 591 HSReplay diff (923 missing effects across 699 cards, #746)\n" +
            "Zercrow - 6 build 37.2 Wild log drops, 7 rules verified, 26 card animations\n" +
            "krushkavodu - Build 37.2 Acolyte of Infinity logs and Azalina proof"),
        new CreditsPage("bugbanes", "BUGBANES",
            "Bug reports, logs, and playtesting.\n\n" +
            "SteamPoweredBot (38) - Rafaam portal, Watfin, -1 HP heal, C'Thun handbuff\n" +
            "krushkavodu (38) - Dungeon heroes, Betrug, Sargeras, Tamsin, N'Zoth, logs\n" +
            "tsukii (24) - Jin'zo + Barnes, S'thara, LoE Reno HP, Origin Stone\n" +
            "From Lions (24) - Lethal lag, Classic crashes, Sylvanas AoE, Phone rewards\n" +
            "TheBathMan (20) - Titan pips, Vol'jin, Zzeraku, Kil'jaeden, Starships, VFX\n" +
            "Blaidd (11) - DK turn-end locks, Amirdrassil, Dormant Rush\n" +
            "wegg (11) - Reno glow, Corrupted Awakening\n" +
            "Zephyrus00 (10) - Wild Legacy, Morchie Rewind, Stormbrewer, outdated Wild\n" +
            "johnny tightlips (9) - Dungeon secrets, C'Thun, Legend back, Fatespinner\n\n" +
            "Also: fiambre (8), yakikorosu (7), voodoodeer (6), Queen Chrysalis (6), Zercrow (5),\n" +
            "Kingleo, xiebian, Sheikah, Jennifer, Darshe0, Decoy13, stevenc, Arn, Bergium, Circular, bodelaier, Flandre"),
        new CreditsPage("hearthkeepers", "HEARTHKEEPERS",
            "Player support and bug triage.\n\n" +
            "Zephyrus00 - 19+ bug threads triaged, card IDs, retail vs. mod checks\n" +
            "krushkavodu - Live support, EaseUS/Malwarebytes help, 37.2.0, starter decks\n" +
            "bubbl3 - Firewall, VPN, and antivirus help, plus fixes on 9 bug threads\n" +
            "Slayer - Android/GameNative GPU guide, Steam Deck help, engine Q&A, PRs\n" +
            "Zercrow - General Q&A, log scrubber help, match freeze repros\n" +
            "Grayenjoyer50 - Steam Deck installs, error logs, log scrubber help\n" +
            "Cristian-Lucian - Steam Link touch setup, 37.2.0 recovery, save backups\n" +
            "From Lions - GameNative/AYN Thor guide, handheld sizing, Arena feedback"),
        new CreditsPage("dreamweavers", "DREAMWEAVERS",
            "Ideas that shaped SoloStone.\n\n" +
            "Grayenjoyer50 - Crowdsourced Wild animation logs, offline HSReplay scrubber\n" +
            "Fanny Chmelar - Classic mode (2014 Hearthstone)\n" +
            "Jennifer - Wave-by-wave Wild rollout (29 sets, 5,000+ cards), keep-client uninstall\n" +
            "Tylernol - Original Wild format request\n" +
            "mallery - Experimental custom cards collab (Kael'thas)\n" +
            "LetGaming - Selectable NPC difficulty tiers (Easy to Unfair)\n" +
            "From Lions - Random post-game drops, Phone tracker side, Arena wheel/skip\n\n" +
            "More ideas: tsukii (Ranked chest), Blaidd (AI concedes), fiambre (tracker),\n" +
            "xiebian (deck export), Liukupukki (multi-pack), Sheikah (Arena), Slayer (concede)"),
        new CreditsPage("modmancers", "MODMANCERS",
            "Community mods, plugins, and standalone experiences.\n\n" +
            "Lucho - ChronoClash: Dungeon Run roguelike with 11 classes, 250+ bosses,\n" +
            "branching map, 160+ relics, 4,600+ card smart draft, 33 HPs, Ascension\n" +
            "justincasen1 - SoloStoneCardInfo: right-click card-info overlay plugin\n" +
            "salvadorbastard - Source-only native Android port prototype (build notes)")
    };

    internal static int PageCount => Pages.Length;
    internal static bool HasNext(int page) => page >= 0 && page < Pages.Length - 1;
    internal static string PopupId(int page) => PopupPrefix + page;

    internal static bool TryGetPage(string popupId, out int page)
    {
        page = -1;
        if (popupId == null || !popupId.StartsWith(PopupPrefix, StringComparison.Ordinal)) return false;
        string suffix = popupId.Substring(PopupPrefix.Length);
        if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            || parsed < 0 || parsed >= Pages.Length || PopupId(parsed) != popupId)
            return false;
        page = parsed;
        return true;
    }

    internal static bool IsPopupId(string popupId) => TryGetPage(popupId, out _);

    internal static string PageHeader(int page, string roleOverride = null) =>
        (roleOverride ?? Pages[page].Role) + " (" + (page + 1) + "/" + Pages.Length + ")";

    internal static string PageBody(int page) => Pages[page].Body;

    private const string SubtitleColor = "#c8bda8";
    private const string BulletPrefix = "<color=#e6b44c>• </color>";
    private const string NameOpen = "<color=#ffd966><b>", NameClose = "</b></color>";
    private const string CountOpen = "<color=#a9b8cc>", SepStyled = "<color=#8f98a6> - </color>";
    private const string FooterLabelOpen = "<color=#e6b44c><b>", FooterBodyOpen = "<color=#d8d2c5>", ColorClose = "</color>";

    // Styles contributor pages (1..N-1) at display time so all 14 locale JSON files stay clean plain text within budget.
    internal static string FormatForDisplay(int page, string body)
    {
        if (string.IsNullOrEmpty(body) || page <= 0) return body;
        string[] lines = body.Split('\n');
        bool inFooter = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (i == 0)
            {
                lines[i] = "<color=" + SubtitleColor + ">" + line + ColorClose;
                continue;
            }
            if (inFooter)
            {
                lines[i] = FooterBodyOpen + line + ColorClose;
                continue;
            }
            int dash = line.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                lines[i] = BulletPrefix + StyleNameWithCount(line.Substring(0, dash)) + SepStyled + line.Substring(dash + 3);
                continue;
            }
            int colon = FindFooterColon(line);
            if (colon > 0)
            {
                inFooter = true;
                lines[i] = FooterLabelOpen + line.Substring(0, colon + 1) + NameClose + FooterBodyOpen + line.Substring(colon + 1) + ColorClose;
                continue;
            }
            string paired = TryStylePairedLine(line);
            if (paired != null)
            {
                lines[i] = BulletPrefix + paired;
                continue;
            }
            lines[i] = line;
        }
        return string.Join("\n", lines);
    }

    private static string StyleNameWithCount(string left)
    {
        if (left.EndsWith(")", StringComparison.Ordinal))
        {
            int open = left.LastIndexOf(" (", StringComparison.Ordinal);
            if (open > 0)
                return NameOpen + left.Substring(0, open) + NameClose + " " + CountOpen + left.Substring(open + 1) + ColorClose;
        }
        return NameOpen + left + NameClose;
    }

    private static int FindFooterColon(string line)
    {
        int ascii = line.IndexOf(':');
        int full = line.IndexOf('：');
        int colon = ascii >= 0 && full >= 0 ? Math.Min(ascii, full) : Math.Max(ascii, full);
        if (colon <= 0 || colon > 24) return -1;
        int paren = FirstParen(line);
        return paren >= 0 && paren < colon ? -1 : colon;
    }

    private static string TryStylePairedLine(string line)
    {
        string sep = line.IndexOf("), ", StringComparison.Ordinal) >= 0 ? "), "
            : line.IndexOf("）、", StringComparison.Ordinal) >= 0 ? "）、" : null;
        if (sep == null) return null;
        int split = line.IndexOf(sep, StringComparison.Ordinal);
        string first = StyleNameBeforeParen(line.Substring(0, split + 1));
        string second = StyleNameBeforeParen(line.Substring(split + sep.Length));
        if (first == null || second == null) return null;
        return first + sep.Substring(1) + second;
    }

    private static string StyleNameBeforeParen(string segment)
    {
        int paren = FirstParen(segment);
        if (paren <= 0) return null;
        int nameEnd = paren;
        while (nameEnd > 0 && segment[nameEnd - 1] == ' ') nameEnd--;
        if (nameEnd <= 0) return null;
        return NameOpen + segment.Substring(0, nameEnd) + NameClose + segment.Substring(nameEnd);
    }

    private static int FirstParen(string text)
    {
        int ascii = text.IndexOf('(');
        int full = text.IndexOf('（');
        return ascii >= 0 && full >= 0 ? Math.Min(ascii, full) : Math.Max(ascii, full);
    }

    // Pages 0..N-2 show NEXT (confirm) and CLOSE (cancel); the last page shows CLOSE alone (also Escape). Other popups keep their ids (null here).
    internal static string DialogButtonId(string popupId, string button)
    {
        if (!TryGetPage(popupId, out int page)) return null;
        return button == "confirm" ? (HasNext(page) ? NextId : null) : button == "cancel" ? CloseId : null;
    }
}

// Tracks generation tokens for async Credits page transitions so stale callbacks after cancel/timeout/departure never reopen popups.
internal sealed class CreditsPaginationState
{
    private int generation;
    private bool pending;
    private float pendingAt;

    internal bool Pending => pending;

    internal int BeginSession()
    {
        pending = false;
        return ++generation;
    }

    internal bool TryBeginOpen(float now, out int token)
    {
        pending = true;
        pendingAt = now;
        token = ++generation;
        return true;
    }

    internal bool TryBeginAdvance(int expectedGeneration, int currentPage, float now, out int nextPage, out int nextToken)
    {
        nextPage = currentPage + 1;
        nextToken = 0;
        if (expectedGeneration != generation || currentPage < 0 || nextPage >= NativeCreditsText.PageCount)
            return false;
        pending = true;
        pendingAt = now;
        nextToken = ++generation;
        return true;
    }

    internal void OnScheduleRejected(int token)
    {
        if (token == generation) Cancel();
    }

    internal bool CanOpenScheduled(int token, bool hubSettled, float now)
    {
        if (token != generation || !pending) return false;
        pending = false;
        if (!hubSettled || now - pendingAt > 1f)
        {
            generation++;
            return false;
        }
        return true;
    }

    internal bool CanDisplay(int token, bool hubSettled)
    {
        if (token != generation || !hubSettled)
        {
            if (token == generation) Cancel();
            return false;
        }
        return true;
    }

    internal void Cancel()
    {
        pending = false;
        generation++;
    }

    internal void Tick(bool atHome, float now)
    {
        if (pending && (!atHome || now - pendingAt > 1f)) Cancel();
    }
}
