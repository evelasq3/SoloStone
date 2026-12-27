using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static BlackTempleProof;

internal static class FreeLegacyProof
{
    private static readonly string[] NewlyOwnedIds =
    {
        "BT_035", "BT_036", "BT_142", "BT_235", "BT_323", "BT_352", "BT_495", "BT_512", "BT_740", "BT_921",
        "CS2_005", "CS2_007", "CS2_008", "CS2_009", "CS2_011", "CS2_012", "CS2_013",
        "CS2_037", "CS2_039", "CS2_041", "CS2_042", "CS2_045", "CS2_046",
        "CS2_057", "CS2_061", "CS2_062", "CS2_063", "CS2_064", "CS2_065",
        "CS2_072", "CS2_074", "CS2_075", "CS2_076", "CS2_077", "CS2_080", "CS2_084",
        "CS2_232", "CS2_235", "CS2_236", "CS2_237",
        "DS1_070", "DS1_175", "DS1_178", "DS1_183", "DS1_184", "DS1_185",
        "EX1_129", "EX1_169", "EX1_173", "EX1_191", "EX1_192", "EX1_193", "EX1_194",
        "EX1_244", "EX1_246", "EX1_278", "EX1_302", "EX1_306", "EX1_308",
        "EX1_539", "EX1_565", "EX1_581", "EX1_587", "NEW1_003", "NEW1_031"
    };

    private static readonly string[] DhBtIds =
    {
        "BT_035", "BT_036", "BT_142", "BT_235", "BT_323",
        "BT_352", "BT_495", "BT_512", "BT_740", "BT_921"
    };

    [GroupProof("wild-free-legacy")]
    internal static void Run()
    {
        AllImplementedAndExcludedFromPacks();
        ProfileWildLegalityCraftingAndPersistence();
        PsychicConjurer();
        PowerInfusion();
        BasicPriestCards();
        RepresentativeBasicLegacy();
        DhBasicRoundTrip();
        Console.WriteLine($"PASS wild-free-legacy ({NewlyOwnedIds.Length} FREE Basic/Legacy cards verified)");
    }

    private static void Check(bool condition, string message) =>
        BlackTempleProof.Check(condition, "FreeLegacy: " + message);

    private static void AllImplementedAndExcludedFromPacks()
    {
        Check(NewlyOwnedIds.Length == 65, "expected 65 newly owned FREE Basic/Legacy IDs, got " + NewlyOwnedIds.Length);
        Check(NewlyOwnedIds.Distinct(StringComparer.Ordinal).Count() == NewlyOwnedIds.Length,
            "NewlyOwnedIds must contain no duplicates");

        var wildAdmitted = new HashSet<string>(WildCatalog.AdmittedIds, StringComparer.Ordinal);
        foreach (string id in NewlyOwnedIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null, id + " exists in Cards.All");
            Check(card.Collectible, id + " is collectible");
            // facts/violet-hold-2026-09.json marks all 65 tag 203=2 (FREE); legacy SabberStone keeps DS1_184 as RARE
            // (overridden back to FREE for Classic in ClassicMatchCatalog.cs).
            Check(card.Rarity == Rarity.FREE || (id == "DS1_184" && card.Rarity == Rarity.RARE),
                id + " has Rarity.FREE (got " + card.Rarity + ")");
            Check(card.MaxAllowedInDeck == 2, id + " has MaxAllowedInDeck == 2");
            Check(card.Implemented, id + " is implemented");
            Check(!wildAdmitted.Contains(id), id + " must NOT enter WildCatalog/wild-eligibility-v1.json");
        }

        Card enchant = Cards.FromId("EX1_194e");
        Check(enchant != null && enchant.Implemented && enchant.AssetId == 61897,
            "EX1_194e enchant is registered and implemented");
        Check(Cards.FromId("EX1_193").AssetId == 60066, "EX1_193 dbfId == 60066");
        Check(Cards.FromId("EX1_194").AssetId == 60067, "EX1_194 dbfId == 60067");
    }

    private static void ProfileWildLegalityCraftingAndPersistence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "solostone-free-legacy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "profile.xml");
            var craftable = new HashSet<string>(LocalCrafting.CraftableCardIds, StringComparer.Ordinal);

            long dhDeckId;
            long priestDeckId;
            using (var profile = new LocalProfile(path))
            {
                var owned = profile.Collection;
                foreach (string id in NewlyOwnedIds)
                {
                    Check(owned.TryGetValue(id, out int count) && count == 2,
                        "fresh LocalProfile must own 2 copies of Basic/Legacy card " + id + " (got " + (owned.TryGetValue(id, out int c) ? c : 0) + ")");
                    Check(LocalDecks.IsFreeLegacyCard(id) && LocalDecks.IsWildCollectionCard(id) && LocalDecks.IsLegalWildCard(id),
                        id + " must be legal for Wild play");
                    Check(!LocalCardCatalog.IsStandardId(id),
                        id + " must NOT become Standard-legal");
                    Check(LocalProfile.KnownLedgerCard(id),
                        id + " must be in the ledger card catalog for VisibleDrafts");
                    Check(LocalCrafting.GetIneligibility(id) == CraftIneligibility.FreeCard
                        && !LocalCrafting.TryGetPrice(id, out _, out _)
                        && !craftable.Contains(id),
                        id + " must be uncraftable and nondisencantable (CraftIneligibility.FreeCard)");
                }
                Check(LocalCrafting.GetIneligibility("DS1_184") == CraftIneligibility.FreeCard,
                    "DS1_184 (legacy RARE) must explicitly refuse craft/disenchant as FreeCard");
                Check(!LocalDecks.IsLegalWildCard("VAN_CS2_029"),
                    "Classic VAN_ printings stay excluded from Wild legality");

                // Save a complete 30-card Wild Demon Hunter deck containing all 10 BT_* cards + 5 Level-1 Core neutrals (2 each).
                var dhCards = new[] {
                    "BT_035", "BT_036", "BT_142", "BT_235", "BT_323",
                    "BT_352", "BT_495", "BT_512", "BT_740", "BT_921",
                    "CORE_CS2_188", "CORE_ULD_191", "CORE_CS2_189", "CORE_UNG_809", "CORE_UNG_205"
                }.SelectMany(id => new[] { id, id }).ToArray();
                var dhDraft = profile.CreateDraft("L01 Wild DH", "HERO_10");
                dhDeckId = dhDraft.Id;
                profile.SaveDraft(dhDeckId, dhDraft.Name, dhDraft.Hero, dhCards, dhDraft.SortOrder, format: LocalProfile.WildFormat);
                Check(profile.IsDeckComplete(dhDeckId), "Wild DH deck with all 10 BT_* cards is complete before reload");

                // Save a complete 30-card Wild Priest deck containing EX1_193, EX1_194, CS2_235, CS2_236, EX1_192 + 10 Level-1 Core cards (2 each).
                var priestCards = new[] {
                    "EX1_193", "EX1_194", "CS2_235", "CS2_236", "EX1_192",
                    "CORE_RLK_814", "CORE_AT_055", "CORE_CS1_130", "CORE_CS2_004", "CORE_ICC_210",
                    "CORE_BAR_311", "CORE_CS1_112", "CORE_SW_442", "CORE_CS2_188", "CORE_ULD_191"
                }.SelectMany(id => new[] { id, id }).ToArray();
                var priestDraft = profile.CreateDraft("L01 Wild Priest", "HERO_09");
                priestDeckId = priestDraft.Id;
                profile.SaveDraft(priestDeckId, priestDraft.Name, priestDraft.Hero, priestCards, priestDraft.SortOrder, format: LocalProfile.WildFormat);
                Check(profile.IsDeckComplete(priestDeckId), "Wild Priest deck with EX1_193/EX1_194/CS2_235/CS2_236/EX1_192 is complete before reload");

                // Verify DS1_184 and every single newly owned ID passes WildDraft admission for its own hero.
                foreach (string id in NewlyOwnedIds)
                {
                    Card card = Cards.FromId(id);
                    string hero = card.Class switch {
                        CardClass.DRUID => "HERO_06",
                        CardClass.HUNTER => "HERO_05",
                        CardClass.MAGE => "HERO_08",
                        CardClass.PALADIN => "HERO_04",
                        CardClass.PRIEST => "HERO_09",
                        CardClass.ROGUE => "HERO_03",
                        CardClass.SHAMAN => "HERO_02",
                        CardClass.WARLOCK => "HERO_07",
                        CardClass.WARRIOR => "HERO_01",
                        CardClass.DEMONHUNTER => "HERO_10",
                        _ => "HERO_08"
                    };
                    var single = LocalDecks.WildDraft("Single " + id, hero, new[] { id, id }, null, complete: false);
                    Check(single.CardIds.Count == 2, "WildDraft admits " + id);
                }

                // Save a Wild Hunter deck containing DS1_184 (legacy RARE) to verify reload visibility too.
                var hunterDraft = profile.CreateDraft("L01 Wild Hunter", "HERO_05");
                profile.SaveDraft(hunterDraft.Id, hunterDraft.Name, hunterDraft.Hero, new[] { "DS1_184", "DS1_184" }, hunterDraft.SortOrder, format: LocalProfile.WildFormat);
            }

            // Reload from disk: verify VisibleDeckSummaries, IsDeckComplete, and PlayableDeck!
            using (var reloaded = new LocalProfile(path))
            {
                var visibleIds = new HashSet<long>(reloaded.VisibleDeckSummaries().Select(d => d.Id));
                Check(visibleIds.Contains(dhDeckId) && visibleIds.Contains(priestDeckId) && visibleIds.Count == 3,
                    "reloaded VisibleDeckSummaries must keep all 3 Wild decks using Basic/Legacy cards");
                Check(reloaded.IsDeckComplete(dhDeckId), "reloaded Wild DH deck remains complete and playable");
                Check(reloaded.IsDeckComplete(priestDeckId), "reloaded Wild Priest deck remains complete and playable");
                var dhSaved = reloaded.GetDraft(dhDeckId);
                var dhPlayable = LocalProfile.PlayableDeck(dhSaved.Name, dhSaved.Hero, dhSaved.Cards, dhSaved.Sideboards, dhSaved.Format);
                Check(dhPlayable.CardIds.Count == 30, "PlayableDeck constructs 30-card Wild DH deck after reload");
                var priestSaved = reloaded.GetDraft(priestDeckId);
                var priestPlayable = LocalProfile.PlayableDeck(priestSaved.Name, priestSaved.Hero, priestSaved.Cards, priestSaved.Sideboards, priestSaved.Format);
                Check(priestPlayable.CardIds.Count == 30, "PlayableDeck constructs 30-card Wild Priest deck after reload");
                foreach (string id in NewlyOwnedIds)
                    Check(reloaded.Collection.TryGetValue(id, out int count) && count == 2,
                        "reloaded LocalProfile owns 2 copies of " + id);
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static void PsychicConjurer()
    {
        // Normal case: copies a card from opponent's deck into hand.
        var oppDeck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList();
        var game = NewGame(CardClass.PRIEST, opponentDeck: oppDeck);
        int handBefore = game.Player1.HandZone.Count;
        int oppDeckBefore = game.Player2.DeckZone.Count;
        Check(oppDeckBefore > 0, "opponent deck has cards after StartGame");
        Play(game, AddToHand(game.Player1, "EX1_193"));
        Check(game.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "EX1_193"),
            "EX1_193 enters the board");
        Check(game.Player2.DeckZone.Count == oppDeckBefore,
            "EX1_193 copies without removing from opponent's deck");
        Check(game.Player1.HandZone.Count == handBefore + 1
            && game.Player1.HandZone[game.Player1.HandZone.Count - 1].Card.Id == "CS2_182",
            "EX1_193 adds a copy of the opponent's deck card to hand");
        VerifyCloneAndSnapshot(game, "EX1_193 after copy");

        // Empty opponent deck edge case.
        var emptyGame = NewGame(CardClass.PRIEST, opponentDeck: new List<Card>());
        int emptyHand = emptyGame.Player1.HandZone.Count;
        Play(emptyGame, AddToHand(emptyGame.Player1, "EX1_193"));
        Check(emptyGame.Player1.HandZone.Count == emptyHand,
            "EX1_193 with empty opponent deck adds nothing");
        VerifyCloneAndSnapshot(emptyGame, "EX1_193 empty deck");
    }

    private static void PowerInfusion()
    {
        var game = NewGame(CardClass.PRIEST);
        var minion = Summon(game.Player1, "CS2_120"); // 2/3 River Crocolisk
        Play(game, AddToHand(game.Player1, "EX1_194"), minion);
        Check(minion.AttackDamage == 4 && minion.Health == 9 && minion.Damage == 0,
            $"EX1_194 gives +2/+6 (got {minion.AttackDamage}/{minion.Health})");
        VerifyCloneAndSnapshot(game, "EX1_194 buffed");

        minion.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(minion.AttackDamage == 2 && minion.Health == 3,
            "EX1_194 buff is removable by Silence");
        VerifyCloneAndSnapshot(game, "EX1_194 silenced");
    }

    private static void BasicPriestCards()
    {
        // CS2_235 Northshire Cleric
        var clericGame = NewGame(CardClass.PRIEST);
        var cleric = Summon(clericGame.Player1, "CS2_235");
        var target = Summon(clericGame.Player1, "CS2_182");
        target.Damage = 2;
        int handBefore = clericGame.Player1.HandZone.Count;
        Play(clericGame, AddToHand(clericGame.Player1, "CS2_007"), target); // Healing Touch
        Check(clericGame.Player1.HandZone.Count == handBefore + 1, "CS2_235 draws when a minion is healed");

        // CS2_236 Divine Spirit
        var spiritGame = NewGame(CardClass.PRIEST);
        var yeti = Summon(spiritGame.Player1, "CS2_182"); // 4/5
        Play(spiritGame, AddToHand(spiritGame.Player1, "CS2_236"), yeti);
        Check(yeti.Health == 10 && yeti.Damage == 0, "CS2_236 doubles minion Health");

        // EX1_192 Radiance
        var radGame = NewGame(CardClass.PRIEST);
        radGame.Player1.Hero.Damage = 8;
        Play(radGame, AddToHand(radGame.Player1, "EX1_192"));
        Check(radGame.Player1.Hero.Damage == 3, "EX1_192 restores 5 Health to your hero");
        VerifyCloneAndSnapshot(radGame, "EX1_192 healed");
    }

    private static void RepresentativeBasicLegacy()
    {
        // EX1_191 Plaguebringer: Battlecry gives friendly minion Poisonous.
        var rogueGame = NewGame(CardClass.ROGUE);
        var ally = Summon(rogueGame.Player1, "CS2_120");
        Play(rogueGame, AddToHand(rogueGame.Player1, "EX1_191"), ally);
        Check(ally[GameTag.POISONOUS] > 0, "EX1_191 gives a friendly minion Poisonous");
        VerifyCloneAndSnapshot(rogueGame, "EX1_191 poisonous");

        // CS2_042 Fire Elemental: Battlecry deals 4 damage.
        var shamanGame = NewGame(CardClass.SHAMAN);
        Play(shamanGame, AddToHand(shamanGame.Player1, "CS2_042"), shamanGame.Player2.Hero);
        Check(shamanGame.Player2.Hero.Damage == 4, "CS2_042 deals 4 damage");

        // EX1_539 Kill Command: 3 without Beast, 5 with Beast.
        var noBeast = NewGame(CardClass.HUNTER);
        Play(noBeast, AddToHand(noBeast.Player1, "EX1_539"), noBeast.Player2.Hero);
        Check(noBeast.Player2.Hero.Damage == 3, "EX1_539 deals 3 damage without a Beast");
        var withBeast = NewGame(CardClass.HUNTER);
        Summon(withBeast.Player1, "CS2_120"); // Beast
        Play(withBeast, AddToHand(withBeast.Player1, "EX1_539"), withBeast.Player2.Hero);
        Check(withBeast.Player2.Hero.Damage == 5, "EX1_539 deals 5 damage with a Beast");

        // CS2_005 Claw: +2 Attack this turn, +2 Armor.
        var druidGame = NewGame(CardClass.DRUID);
        Play(druidGame, AddToHand(druidGame.Player1, "CS2_005"));
        Check(druidGame.Player1.Hero.AttackDamage == 2 && druidGame.Player1.Hero.Armor == 2,
            "CS2_005 grants +2 Attack and +2 Armor");

        // CS2_062 Hellfire: 3 damage to ALL characters.
        var lockGame = NewGame(CardClass.WARLOCK);
        var e = Summon(lockGame.Player2, "CS2_182");
        Play(lockGame, AddToHand(lockGame.Player1, "CS2_062"));
        Check(e.Damage == 3 && lockGame.Player1.Hero.Damage == 3 && lockGame.Player2.Hero.Damage == 3,
            "CS2_062 deals 3 damage to all characters");

        // NEW1_003 Sacrificial Pact: destroys friendly Demon, restores 5 Health.
        var pactGame = NewGame(CardClass.WARLOCK);
        pactGame.Player1.Hero.Damage = 8;
        var demon = Summon(pactGame.Player1, "CS2_065"); // Voidwalker (Demon)
        Play(pactGame, AddToHand(pactGame.Player1, "NEW1_003"), demon);
        Check(demon.Zone.Type == Zone.GRAVEYARD && pactGame.Player1.Hero.Damage == 3,
            "NEW1_003 destroys friendly Demon and restores 5 Health");
        VerifyCloneAndSnapshot(pactGame, "NEW1_003 after pact");
    }

    private static void DhBasicRoundTrip()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        foreach (string id in DhBtIds)
            Check(Cards.FromId(id).Implemented, id + " DH Basic Legacy is implemented");
        Play(game, AddToHand(game.Player1, "BT_036"));
        Check(game.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "BT_036t") == 3,
            "BT_036 summons 3 Illidari Initiates");
        VerifyCloneAndSnapshot(game, "DH BT_036 board");
    }
}
