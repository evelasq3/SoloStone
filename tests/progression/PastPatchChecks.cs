using System.Diagnostics;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

internal static class PastPatchChecks
{
    private const string Child = "--past-patch";

    private static readonly List<string> faults = new List<string>();

    private static void Check(bool ok, string label)
    {
        if (ok) return;
        if (LocalCardCatalog.PastFormat == null) throw new Exception(label);
        faults.Add(label);
    }

    private static void MoveTo(LocalProfile save, string format)
    {
        var write = save.BeginMoveTo(format);
        if (write != null) save.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult());
    }

    private static void Refused(Action action, string label)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        Check(false, label);
    }

    internal static void Run(string[] only)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var formats = CampaignFormats.Eras.SelectMany(era => era.Formats).Where(CampaignFormats.IsPast)
                .Where(format => only.Length == 0 || only.Contains(format)).ToArray();
            string start = Path.Combine(root.FullName, "start");
            string path = Setup(start);
            string file = Path.GetRelativePath(start, path);
            var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
            Parallel.ForEach(formats, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount)) }, format =>
            {
                string folder = Path.Combine(root.FullName, format);
                foreach (string source in Directory.GetFiles(start, "*", SearchOption.AllDirectories))
                {
                    string target = Path.Combine(folder, Path.GetRelativePath(start, source));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(source, target);
                }
                string copy = Path.Combine(folder, file);
                try
                {
                    using (var save = new LocalProfile(copy)) MoveTo(save, format);
                    Visit(copy);
                }
                catch (Exception failure) { failures.Add(format + ": " + failure.Message); return; }
                lock (formats) Console.WriteLine("PASS " + format);
            });
            if (!failures.IsEmpty) throw new Exception(string.Join("\n", failures));
            foreach (string format in formats) Return(Path.Combine(root.FullName, format, file), path, format);
            Journey(path, formats);
        }
        finally { root.Delete(true); }
    }

    private static void Visit(string path)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath) { RedirectStandardError = true, RedirectStandardOutput = true };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") start.ArgumentList.Add(typeof(PastPatchChecks).Assembly.Location);
        start.ArgumentList.Add(Child);
        start.ArgumentList.Add(path);
        using var child = Process.Start(start);
        var output = child.StandardOutput.ReadToEndAsync();
        string error = child.StandardError.ReadToEnd();
        child.WaitForExit();
        if (child.ExitCode != 0) throw new Exception(output.Result + error);
    }

    private static string Setup(string root)
    {
        using var save = RewardTrackChecks.Open(root, out var path);
        save.ClaimStarter("player-core-mage");
        save.CommitChange(next =>
        {
            next.DustBalance += 100000;
            next.GoldBalance += 1000000;
            next.Collection.RemoveAll(card => LocalCrafting.CraftableCardIds.Contains(card.Id));
            next.Collection.AddRange(LocalCrafting.CraftableCardIds.Select(id => { int count = LocalCrafting.Playset(id); return new LocalCardCount { Id = id, Count = count, Acquired = count }; }));
            next.CoreGrants = LocalCoreProgression.AvailableCards.Where(card => LocalCoreProgression.ById.ContainsKey(card.Id))
                .Select(card => new LocalCardCount { Id = card.Id, Count = LocalCoreProgression.ById[card.Id].Copies }).ToList();
            next.UnopenedPacks = FairPackRules.PackTypes.Concat(FairPackRules.WildExpansionPackTypes).Append(FairPackRules.Legacy).Append(FairPackRules.Wild).Distinct()
                .Where(type => type == FairPackRules.Legacy || FairPackRules.CanOpen(type)).Select(type => new LocalPackCount { PackType = type, Count = 100 }).ToList();
            return true;
        });
        foreach (var recipe in LocalShop.Default.Library.Recipes.Where(recipe => !recipe.IsClassic))
            save.CreateDraftFromCode(recipe.Name, recipe.Hero, recipe.Cards.SelectMany(card => Enumerable.Repeat(card.Id, card.Count)),
                recipe.Sideboards.Select(board => new LocalSideboard { Source = board.Owner, Cards = board.Cards.SelectMany(card => Enumerable.Repeat(card.Id, card.Count)).ToList() }),
                recipe.IsWild ? LocalProfile.WildFormat : LocalProfile.StandardFormat);
        var arena = new ArenaService(save, () => true);
        var view = arena.Begin("draft");
        for (int slot = 0; view.Error == null && slot <= 30; slot++) view = arena.Choose(slot, 0);
        Check(save.ArenaRun != null, "Arena draft: " + view.Error);
        // Grove Shaper was banned in Wild until 37.0.0.
        var druid = save.Ledger.CustomDecks.First(deck => deck.Hero == "HERO_06" && deck.Format == LocalProfile.WildFormat && deck.Sideboards.Count == 0 && !deck.Cards.Contains("EDR_271"));
        save.CreateDraftFromCode("Grove", druid.Hero, druid.Cards.Skip(1).Append("EDR_271"), null, LocalProfile.WildFormat);
        foreach (var deck in save.Ledger.CustomDecks) Check(save.IsDeckComplete(deck.Id), "today: " + deck.Name + ": " + save.NotPlayableReason(deck.Id));
        return path;
    }

    internal static bool IsChild(string[] args) => args.Length == 2 && args[0] == Child;

    internal static void Play(string path)
    {
        try { PlayPatch(path); }
        finally { if (faults.Count != 0) Console.Error.WriteLine(faults.Count + " faults: " + string.Join("; ", faults.Take(20))); }
        if (faults.Count != 0) throw new Exception("See above.");
    }

    private static void PlayPatch(string path)
    {
        string format = EraStartup.ReadFormat(path);
        if (format == null) throw new Exception("The save names no past patch.");
        var past = CampaignFormats.Select(format);
        Check(LocalCardCatalog.PastFormat == format && EraHistory.Active == format && EraHistory.IsLater(EraHistory.Today) && !EraHistory.IsLater(format), "selected");
        NewSave(Path.GetDirectoryName(path));
        string match;
        using (var save = new LocalProfile(path))
        {
            Collection(save, past);
            Crafting(save, past);
            Shop(save, past);
            Decks(save, past);
            Starters(save, past);
            Packs(save, past);
            match = save.BeginLaunch("mage", "priest", 7, _ => { }).Id;
        }
        using (var save = new LocalProfile(path))
        {
            save.Settle(match, "Won", 12, false, RewardTrackChecks.FullGame);
            save.AcknowledgeRewardPresentation(match);
            if (!save.Ledger.RewardTrack.Claimed.Contains(1)) Check(save.ClaimTrackLevel(1), "first track reward");
            var type = save.Ledger.UnopenedPacks.First(pack => pack.Count > 0 && FairPackRules.CanOpen(pack.PackType) && pack.PackType == past.NewestSet).PackType;
            save.BeginNativePack(type);
        }
        using (var save = new LocalProfile(path))
        {
            Check(save.PackRevealPending && save.LastPack.Format == format, "pack reveal survives a restart");
            save.CompleteNativePackReveal(save.PackSequence, save.PendingPacks.SelectMany(pack => pack.Cards.Select(card => card.Key)));
        }
    }

    private static void NewSave(string folder)
    {
        string format = LocalCardCatalog.PastFormat, root = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "new-" + format)).FullName, "profile.xml");
        string here = ProfileCatalog.ProfilePathForId(root, ProfileCatalog.Create(root, "Here", new ProfileOptions { AllCards = true }, false, format).Id);
        using (var save = new LocalProfile(here))
        {
            Check(save.Format == format && save.IsDeckComplete(save.ClaimStarter("player-core-mage").Id), "a new save at " + format);
            var gift = save.Welcome.Cards.Where(card => card.Count > 0 && LocalCardCatalog.Released(card.CardId)).ToList();
            Check(gift.Count == 0 || LocalWelcomeGift.CardSummary(save.Welcome).StartsWith(gift.Select(card => card.CardId).Distinct().Count() + " card"), "the welcome gift names later cards");
            RewardTrackChecks.Play(save, "mage", "Won");
        }
        new LocalProfile(here).Dispose();
        var slot = ProfileCatalog.Create(root, "All decks", new ProfileOptions { AllDecks = true });
        int decks = System.Xml.Linq.XDocument.Load(ProfileCatalog.ProfilePathForId(root, slot.Id)).Descendants("LocalCustomDeck").Count(),
            all = LocalShop.Default.Products.Count(product => product.Kind == "Deck" && !product.verify && !LocalShop.Default.Library.IsWithheld(product.RecipeId));
        Check(EraStartup.ReadFormat(ProfileCatalog.ProfilePathForId(root, slot.Id)) == null && decks == all, "a new save with all decks: " + decks + " of " + all);
    }

    private static HashSet<string> Later(CampaignFormat past)
    {
        var never = new PatchVersion(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue);
        return Cards.All.Where(card => card.Collectible && (!past.EarliestFrom(card.Id).Equals(never) || card.Id == "BE_036") && !past.WildLegalNoBanIds.Contains(card.Id))
            .Select(card => card.Id).ToHashSet();
    }

    private static void Collection(LocalProfile save, CampaignFormat past)
    {
        var later = Later(past);
        Check(later.Contains("BE_036") == past.SetsAsOf < new PatchVersion(36, 6, 0, 0) && later.Contains("JAIL_407") == past.SetsAsOf < new PatchVersion(35, 6, 0, 0),
            "later cards: " + later.Count + ", BE_036 " + later.Contains("BE_036") + ", JAIL_407 " + later.Contains("JAIL_407"));
        Check(!save.Collection.Keys.Any(later.Contains) && !save.TotalOwnedSnapshot().Keys.Any(later.Contains), "the collection shows a later card");
        Check(save.StoredCollection.Keys.Count(later.Contains) >= Math.Min(1, later.Count), "later cards stay in the save");
        foreach (string id in past.WildLegalNoBanIds.Where(id => LocalCrafting.GetIneligibility(id) == CraftIneligibility.None))
            Check(save.Collection.TryGetValue(id, out int count) && count >= LocalCrafting.Playset(id), "owned card " + id + " is missing");
        foreach (string id in past.StandardLegalNoBanIds.Where(id => past.TrialSets.Contains(past.SetOf(id))))
            Check(save.Collection.ContainsKey(id), "trial card " + id + " is missing");
    }

    private static void Crafting(LocalProfile save, CampaignFormat past)
    {
        var later = Later(past);
        foreach (string card in Cards.All.Select(card => card.Id).Where(card => LocalCrafting.GetIneligibility(card) == CraftIneligibility.None))
            Check(LocalCrafting.TryGetPrice(card, out _, out _) == (!later.Contains(card) && !past.TrialSets.Contains(past.SetOf(card))), "price of " + card);
        var ledger = new LocalCraftingLedger(save);
        string id = LocalCrafting.CraftableCardIds.First(card => past.SetOf(card) == past.NewestSet && save.OwnedCount(card) == LocalCrafting.Playset(card) && LocalCrafting.TryGetPrice(card, out _, out _));
        int owned = save.OwnedCount(id);
        long dust = save.DustBalance;
        var sale = ledger.CommitBatch(id, CraftDirection.Disenchant, 1, owned);
        Check(sale.Ok && save.OwnedCount(id) == owned - 1, "disenchant " + id + ": " + sale.Error);
        var craft = ledger.CommitBatch(id, CraftDirection.Craft, 1, owned - 1);
        Check(craft.Ok && save.OwnedCount(id) == owned && save.DustBalance < dust, "craft " + id + ": " + craft.Error);
        Check(!ledger.CommitBatch("BE_036", CraftDirection.Craft, 1, 0).Ok, "a later card was crafted");
    }

    private static void Shop(LocalProfile save, CampaignFormat past)
    {
        int offered = 0;
        foreach (var product in LocalShop.Default.Products.Where(product => product.Kind == "Deck" && !LocalShop.Default.Withheld(product)))
        {
            var recipe = LocalShop.Default.Library.FindRecipe(product.RecipeId);
            if (recipe.IsClassic) continue;
            offered++;
            Check(recipe.Cards.Concat(recipe.Sideboards.SelectMany(board => board.Cards)).All(card => LocalCardCatalog.Released(card.Id)), "the shop sells " + recipe.Id);
        }
        Check(offered > 0, "the shop sells no deck");
        var later = LocalShop.Default.Products.First(product => product.Kind == "Pack" && product.PackType == FairPackRules.NewestSet);
        Check(LocalShop.Default.Withheld(later) == (past.NewestSet != FairPackRules.NewestSet), "the pack of today's newest set");
        if (LocalShop.Default.Withheld(later)) Refused(() => save.Purchase(later.Id, 1, later.Price, Guid.NewGuid().ToString()), "a later pack was sold");
        var newest = LocalShop.Default.Products.First(product => product.Kind == "Pack" && product.PackType == past.NewestSet);
        save.Purchase(newest.Id, 1, newest.Price, Guid.NewGuid().ToString());
    }

    private static void Decks(LocalProfile save, CampaignFormat past)
    {
        foreach (var board in new[] { new[] { "ETC_080", "CS2_029", "CS2_029" }, new[] { "TOY_330", "TOY_330t10", "TOY_330t10" } })
            try
            {
                save.CreateDraftFromCode("Double", "HERO_08", new[] { board[0] }, new[] { new LocalSideboard { Source = board[0], Cards = board.Skip(1).ToList() } }, LocalProfile.WildFormat);
                Check(false, board[0] + " holds the same card twice");
            }
            catch (InvalidOperationException) { }
        var visible = save.CustomDecks.ToDictionary(deck => deck.Id);
        bool later = LocalShop.Default.Library.Recipes.Any(recipe => !recipe.IsClassic && !recipe.Cards.All(card => LocalCardCatalog.Released(card.Id)));
        int hidden = 0, refused = 0, playable = 0;
        foreach (var deck in save.Ledger.CustomDecks.Where(deck => deck.Name != "Runes"))
        {
            var ids = deck.Cards.Concat(deck.Sideboards.SelectMany(board => board.Cards)).ToList();
            bool released = ids.All(LocalCardCatalog.Released);
            Check(visible.ContainsKey(deck.Id) == released, deck.Name + " is " + (released ? "missing" : "shown"));
            if (!released) { hidden++; continue; }
            var mode = deck.Format == LocalProfile.WildFormat ? FormatType.FT_WILD : FormatType.FT_STANDARD;
            bool legal = ids.Select(Cards.FromId).Where(card => card.Collectible && !deck.Sideboards.Any(board => board.Source == "TOY_330" && board.Cards.Contains(card.Id)))
                .All(card => past.IsCardLegal(card, mode));
            Check(save.IsDeckComplete(deck.Id) == legal, deck.Name + " (" + mode + ") playable: " + !legal + ", " + save.NotPlayableReason(deck.Id));
            if (legal) playable++; else { refused++; Check(save.NotPlayableReason(deck.Id).StartsWith("Not allowed at this patch: "), save.NotPlayableReason(deck.Id)); }
        }
        Check(playable > 0 && (hidden > 0) == later && refused == 1, "decks playable " + playable + ", hidden " + hidden + ", refused " + refused);
        Check(save.HiddenDecks.Select(deck => deck.Id).Order().SequenceEqual(save.Ledger.CustomDecks.Select(deck => deck.Id).Except(visible.Keys).Order()), "the list of hidden decks");
        Console.WriteLine($"decks playable {playable}, hidden {hidden}, refused {refused}");
        // Brittlebone Buccaneer needed no rune before 35.2.0, so this deck fits the three runes only there.
        if (past.SetsAsOf < new PatchVersion(35, 2, 0, 0))
        {
            save.CreateDraftFromCode("Runes", "HERO_11", new[] { "RLK_713", "ETC_080" }, new[] { new LocalSideboard { Source = "ETC_080", Cards = new List<string> { "VAC_436" } } }, LocalProfile.WildFormat);
            var others = past.WildLegalIds.Select(Cards.FromId).Where(card => card.Class == CardClass.NEUTRAL && card.Type == CardType.MINION && card.Rarity == Rarity.COMMON).Take(14).Select(card => card.Id).ToArray();
            save.CommitChange(next =>
            {
                next.LegendDeck = new LocalLegendDeck { MatchId = "legend", DeckName = "Runes", Hero = "HERO_11",
                    Cards = new[] { "RLK_713", "VAC_436", "VAC_436", others[13] }.Concat(others.Take(13)).Concat(others.Take(13)).ToList() };
                return true;
            });
        }
    }

    private static void Starters(LocalProfile save, CampaignFormat past)
    {
        Check(LocalDecks.PlayerCoreStarterDecks.Count == 11 && LocalDecks.PlayerCoreStarterDecks.Select(deck => deck.Hero).Distinct().Count() == 11, "a starter per class");
        foreach (var deck in LocalDecks.PlayerCoreStarterDecks)
        {
            deck.Build();
            Check(CampaignFormats.IsDeckLegal(past, FormatType.FT_STANDARD, Cards.FromId(deck.Hero).Class, deck.CardIds,
                deck.Sideboards, out string reason), deck.Id + ": " + reason);
        }
        foreach (var deck in LocalDecks.BuiltIn)
        {
            try { deck.Build(); }
            catch (Exception failure) { Check(false, "match start, " + deck.Id + ": " + failure.Message); }
        }
        if (save.StarterGroupClaimed(false)) Refused(() => save.ClaimStarter("player-core-priest"), "a second starter");
        else Check(save.IsDeckComplete(save.ClaimStarter("player-core-priest").Id), "the claimed starter is incomplete");
    }

    private static void Packs(LocalProfile save, CampaignFormat past)
    {
        Check(save.ClosedPacks + save.PackInventory.Sum(pack => pack.Count) == save.Ledger.UnopenedPacks.Sum(pack => pack.Count), "the count of packs that wait");
        foreach (var pack in save.Ledger.UnopenedPacks.Where(row => row.Count > 0).ToList())
        {
            if (pack.PackType == FairPackRules.Legacy || pack.PackType == FairPackRules.Classic) { save.OpenPack(pack.PackType); continue; }
            bool open = pack.PackType == FairPackRules.Standard || pack.PackType == FairPackRules.Wild || past.WildLegalNoBanIds.Any(id => past.SetOf(id) == pack.PackType);
            Check(FairPackRules.CanOpen(pack.PackType) == open && save.PackInventory.Any(row => row.PackType == pack.PackType) == open, pack.PackType + " pack open: " + !open);
            if (!open) { Refused(() => save.OpenPack(pack.PackType), pack.PackType + " pack opened"); continue; }
            if (pack.PackType != FairPackRules.Standard && pack.PackType != FairPackRules.Wild && !past.StandardSets.Contains(pack.PackType)) continue;
            var results = save.BeginNativePacks(pack.PackType, pack.PackType == FairPackRules.Standard || pack.PackType == past.NewestSet ? Math.Min(40, pack.Count) : 1);
            save.CompleteNativePackReveal(save.PackSequence, results.SelectMany(result => result.Cards.Select(card => card.Key)));
            foreach (string id in results.SelectMany(result => result.Cards.Select(card => card.Key.Split(':')[0])))
                Check(pack.PackType == FairPackRules.Standard ? past.StandardLegalNoBanIds.Contains(id) : LocalCardCatalog.Released(id)
                    && (pack.PackType == FairPackRules.Wild || past.SetOf(id) == pack.PackType), pack.PackType + " pack held " + id);
        }
    }

    private static void Return(string path, string before, string format)
    {
        using (var save = new LocalProfile(path)) MoveTo(save, null);
        using var back = new LocalProfile(path);
        using var start = new LocalProfile(before);
        Check(back.Format == null && back.Gold != start.Gold, "return from " + format);
        foreach (var card in start.Collection)
            Check(back.Collection.TryGetValue(card.Key, out int count) && count >= card.Value, card.Key + " lost at " + format);
        foreach (var deck in start.Ledger.CustomDecks)
        {
            var row = back.Ledger.CustomDecks.Single(other => other.Id == deck.Id);
            Check(row.Cards.SequenceEqual(deck.Cards) && row.Hero == deck.Hero && row.Name == deck.Name && back.IsDeckComplete(deck.Id) == start.IsDeckComplete(deck.Id), deck.Name + " changed at " + format);
        }
        Check(back.History.Count == 1 && back.Ladder.StarIndex == start.Ladder.StarIndex == (LocalCardCatalog.EraOf(format) != null), "the rank of " + format);
        bool runes = CampaignFormats.Current.FormatById[format].SetsAsOf < new PatchVersion(35, 2, 0, 0);
        Check(back.Ledger.CustomDecks.Any(deck => deck.Name == "Runes") == runes && (back.Ledger.LegendDeck != null) == runes && !back.CustomDecks.Any(deck => deck.Name == "Runes"),
            "a deck that only " + format + " allows waits in the save");
        Check(back.ArenaRun.Deck.SequenceEqual(start.ArenaRun.Deck), "the Arena draft of " + format);
    }

    private static void Journey(string path, string[] formats)
    {
        var visits = new[] { formats.First(), formats.Last(), formats[formats.Length / 2] }.Distinct().ToArray();
        foreach (string format in visits)
        {
            using (var save = new LocalProfile(path)) MoveTo(save, format);
            Visit(path);
        }
        using (var save = new LocalProfile(path)) MoveTo(save, null);
        using var back = new LocalProfile(path);
        Check(back.History.Count == visits.Length && back.Collection.ContainsKey("BE_036"), "three patches in a row");
        Console.WriteLine("PASS one save through " + formats.Length + " past patches, and " + visits.Length + " in a row");
    }
}
