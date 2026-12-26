using System.Xml.Serialization;

// NPC difficulty on the save (owner 2026-11-15, plugin/NpcDifficultyIds.cs): absent = Hard (every save made before the setting),
// the Create save choice (default Medium) is written at creation, any selectable level can be set any time, Extreme is selectable,
// and each world match stamps the selected level it began on (Hard matches stay byte-identical).
internal static class NpcDifficultyChecks
{
    private static readonly XmlSerializer Xml = new XmlSerializer(typeof(LocalProfileData));
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
    private static LocalProfileData Read(string path) { using var input = File.OpenRead(path); return (LocalProfileData)Xml.Deserialize(input)!; }
    private static void Write(string path, LocalProfileData data) { using var output = File.Create(path); Xml.Serialize(output, data); }

    internal static void Run(string root)
    {
        Check(NpcDifficultyIds.All.SequenceEqual(new[] { "easy", "medium", "hard", "extreme" }), "four levels in order");
        Check(NpcDifficultyIds.Resolve(null) == "hard" && NpcDifficultyIds.NewSaveDefault == "medium", "absent = Hard, new saves Medium");
        Check(NpcDifficultyIds.IsSelectable("extreme") && !NpcDifficultyIds.IsLocked("extreme") && NpcDifficultyIds.Summary("extreme").Contains("Neural"), "Extreme selectable");
        Reject<InvalidOperationException>(() => NpcDifficultyIds.Resolve("nightmare"));

        string dir = Path.Combine(root, "npc-difficulty"); Directory.CreateDirectory(dir);
        // An existing save (no field) is Hard and stays byte-identical until the player changes it.
        string old = Path.Combine(dir, "old.xml");
        using (var profile = new LocalProfile(old)) { profile.PersistNewProfile(new ProfileOptions()); }
        var data = Read(old); data.NpcDifficulty = null; Write(old, data);
        byte[] before = File.ReadAllBytes(old);
        using (var profile = new LocalProfile(old))
        {
            Check(profile.NpcDifficulty == "hard", "a save without the field is Hard");
            Check(!profile.SetNpcDifficulty("hard") && File.ReadAllBytes(old).SequenceEqual(before), "picking Hard on an old save writes nothing");
            var hard = profile.Begin("player-core-mage", "priest", 11, "npc.a", "npc-dragon-warrior", 1200);
            Check(hard.NpcDifficulty == null, "a Hard match writes no difficulty");
            profile.Settle(hard.Id, "Won", 8, false); profile.AcknowledgeRewardPresentation(profile.History.Last().Id);
        }
        Check(!File.ReadAllText(old).Contains("NpcDifficulty"), "Hard saves and matches never write the element");

        // A new save takes the Create save choice; without one, Medium.
        string fresh = Path.Combine(dir, "fresh.xml");
        using (var profile = new LocalProfile(fresh)) { profile.PersistNewProfile(new ProfileOptions()); }
        Check(Read(fresh).NpcDifficulty == "medium", "new save defaults to Medium");
        // The picker reads the field and stops at the first other root element (NativeProfileSelector.ReadDifficulty): this order is its contract.
        string freshText = File.ReadAllText(fresh);
        int grind = freshText.IndexOf("<GrindTier>", StringComparison.Ordinal), level = freshText.IndexOf("<NpcDifficulty>", StringComparison.Ordinal),
            version = freshText.IndexOf("<Version>", StringComparison.Ordinal);
        Check(grind >= 0 && grind < level && level < version, "root order: GrindTier, NpcDifficulty, Version");
        // First launch (no Create form): the welcome path makes the save, and it starts at Medium; an existing save never gains the field.
        string launch = Path.Combine(dir, "launch", "profile.xml");
        using (var profile = new LocalProfile(launch)) Check(profile.GrantWelcomeIfNew() && profile.NpcDifficulty == "medium", "a first-launch save starts at Medium");
        Check(Read(launch).NpcDifficulty == "medium", "first-launch Medium is written");
        string oldBytes = File.ReadAllText(old);
        using (var profile = new LocalProfile(old)) Check(!profile.GrantWelcomeIfNew() && profile.NpcDifficulty == "hard", "an existing save is not granted again");
        Check(File.ReadAllText(old) == oldBytes && !oldBytes.Contains("NpcDifficulty"), "an existing save never gains the field");
        string chosen = Path.Combine(dir, "chosen.xml");
        using (var profile = new LocalProfile(chosen)) { profile.PersistNewProfile(new ProfileOptions { NpcDifficulty = "easy" }); }
        using (var profile = new LocalProfile(chosen))
        {
            Check(profile.NpcDifficulty == "easy", "Create save choice survives reopen");
            byte[] bytes = File.ReadAllBytes(chosen);
            Check(!profile.SetNpcDifficulty("easy") && File.ReadAllBytes(chosen).SequenceEqual(bytes), "same level is idempotent");
            Reject<ArgumentException>(() => profile.SetNpcDifficulty("nightmare"));
            Check(File.ReadAllBytes(chosen).SequenceEqual(bytes), "refused changes leave bytes untouched");

            // The match stamps the level it began on; a later change never rewrites it.
            profile.ArmNpcDifficulty("easy");
            var easy = profile.Begin("player-core-mage", "npc-core-priest", 12, "npc.b", "npc-core-priest", 980);
            Check(easy.NpcDifficulty == "easy", "Begin stamps the encounter's level");
            Check(profile.SetNpcDifficulty("hard"), "can change any time; the pending match keeps its level");
            var settled = profile.Settle(easy.Id, "Lost", 9, false);
            Check(settled.NpcDifficulty == "easy" && settled.Ladder != null, "settled record keeps Easy and a normal ladder receipt");
            profile.AcknowledgeRewardPresentation(settled.Id);
            profile.ArmNpcDifficulty("hard");
            var hard = profile.Begin("player-core-mage", "priest", 13, "npc.c", "npc-dragon-warrior", 1200);
            Check(hard.NpcDifficulty == null, "a Hard encounter stamps nothing");
            profile.Settle(hard.Id, "Won", 8, false); profile.AcknowledgeRewardPresentation(profile.History.Last().Id);
            profile.ArmNpcDifficulty("medium");
            var legacy = profile.Begin("player-core-mage", "priest", 14);
            Check(legacy.NpcDifficulty == null, "a legacy opponent (no NPC) stamps nothing");
            profile.Settle(legacy.Id, "Won", 8, false); profile.AcknowledgeRewardPresentation(profile.History.Last().Id);
            Check(profile.SetNpcDifficulty("extreme"), "Extreme can be selected on an existing save");
            profile.ArmNpcDifficulty("extreme");
            var extreme = profile.Begin("player-core-mage", "priest", 15, "npc.c", "npc-dragon-warrior", 1200);
            Check(extreme.NpcDifficulty == null && extreme.EffectiveNpcDifficulty == "extreme", "Extreme is stamped at match start");
            profile.Settle(extreme.Id, "Won", 8, false); profile.AcknowledgeRewardPresentation(extreme.Id);
        }
        using (var profile = new LocalProfile(chosen))
        {
            Check(profile.NpcDifficulty == "extreme" && profile.History.Count(m => m.NpcDifficulty == "easy") == 1
                && profile.History.Last().EffectiveNpcDifficulty == "extreme", "level and stamps reopen");
        }

        string interrupted = Path.Combine(dir, "interrupted-extreme.xml");
        File.Copy(chosen, interrupted);
        using (var profile = new LocalProfile(interrupted))
        {
            profile.ArmNpcDifficulty("extreme");
            profile.Begin("player-core-mage", "priest", 16, "npc.c", "npc-dragon-warrior", 1200);
        }
        using (var profile = new LocalProfile(interrupted))
        {
            Check(profile.NpcDifficulty == "extreme" && profile.Pending?.EffectiveNpcDifficulty == "extreme",
                "the setting and interrupted match stamp survive reopening");
            profile.RecoverInterrupted();
            Check(profile.Pending == null && profile.History.Last().Result == "Abandoned"
                && profile.History.Last().EffectiveNpcDifficulty == "extreme",
                "recovery moves the interrupted match into history with the Extreme label");
        }

        // Settle a pre-Track pending match so the historical fixture has a real legacy receipt and matching balances.
        string legacySource = Path.Combine(dir, "legacy-difficulty-source.xml");
        string legacyMatchId;
        using (var profile = new LocalProfile(legacySource))
        {
            profile.PersistNewProfile(new ProfileOptions { NpcDifficulty = NpcDifficultyIds.Easy });
            profile.ArmNpcDifficulty(NpcDifficultyIds.Easy);
            var match = profile.PaysGold(profile.Begin("player-core-mage", "priest", 17, "npc.b", "npc-dragon-warrior", 1200));
            var settled = profile.Settle(match.Id, "Won", 8, false);
            Check(settled.RewardVersion == LocalEconomy.ParticipationRewardVersion && settled.Track == null,
                "migration fixture contains a pre-Track match receipt");
            profile.AcknowledgeRewardPresentation(match.Id);
            legacyMatchId = match.Id;
        }

        foreach (int oldVersion in new[] { 15, 16 })
        {
            string migrate = Path.Combine(dir, $"v{oldVersion}-easy.xml");
            var older = Read(legacySource);
            older.Version = oldVersion;
            older.NpcDifficulty = NpcDifficultyIds.Easy;
            older.ExtremeNpcDifficulty = false;
            foreach (var record in older.Matches) record.ExtremeNpcDifficulty = false;
            Write(migrate, older);
            using var profile = new LocalProfile(migrate);
            Check(Read(migrate).Version == LocalProfile.SaveVersion && profile.NpcDifficulty == NpcDifficultyIds.Easy,
                $"V{oldVersion} upgrade preserves save difficulty");
            var match = profile.History.Single(row => row.Id == legacyMatchId);
            Check(match.NpcDifficulty == NpcDifficultyIds.Easy && match.RewardVersion == LocalEconomy.ParticipationRewardVersion,
                $"V{oldVersion} upgrade preserves match difficulty and receipt");
        }

        string catalog = Path.Combine(dir, "rollback", "profile.xml");
        var slot = ProfileCatalog.Create(catalog, "Extreme rollback", new ProfileOptions { NpcDifficulty = NpcDifficultyIds.Extreme });
        string slotPath = ProfileCatalog.ProfilePathForId(catalog, slot.Id);
        Check(Read(slotPath).NpcDifficulty == NpcDifficultyIds.Hard && Read(slotPath).ExtremeNpcDifficulty, "wizard stamps the compatible root fields");
        var options = ProfileCatalog.OptionsForProfile(catalog, slotPath);
        Check(options.NpcDifficulty == NpcDifficultyIds.Hard && !File.ReadAllText(Path.Combine(Path.GetDirectoryName(slotPath), "profile-options.xml")).Contains("ExtremeNpcDifficulty"),
            "wizard writes only a legacy Hard choice to portable options");
        using (var profile = new LocalProfile(slotPath, options))
        {
            Check(profile.NpcDifficulty == NpcDifficultyIds.Extreme, "profile choice overrides portable options");
            profile.CreateDraft("Retained draft", "HERO_08");
            profile.ArmNpcDifficulty(NpcDifficultyIds.Extreme);
            var ranked = profile.Begin("mage", "priest", 30, "npc.g.0001", "priest", 1450);
            profile.Settle(ranked.Id, "Won", 10, false);
            profile.AcknowledgeRewardPresentation(ranked.Id);
            profile.ArmChosenOpponent("Retained opponent", "PRIEST");
            const string synthetic = "npc-own-custom123-12345678";
            var casual = profile.Begin("mage", synthetic, 31, "npc.g.0001", synthetic, 1450, CasualRules.Mode);
            profile.Settle(casual.Id, "Won", 10, false);
            profile.AcknowledgeRewardPresentation(casual.Id);
            profile.SetNpcDifficulty(NpcDifficultyIds.Hard);
        }
        using (var profile = new LocalProfile(slotPath, options))
            Check(profile.NpcDifficulty == NpcDifficultyIds.Hard && profile.History.First().EffectiveNpcDifficulty == NpcDifficultyIds.Extreme
                && profile.History.Last().ChosenOpponent.Name == "Retained opponent", "Hard preference preserves historical metadata");

        string contradictory = Path.Combine(dir, "contradictory.xml");
        var invalid = Read(chosen);
        invalid.NpcDifficulty = NpcDifficultyIds.Easy;
        invalid.ExtremeNpcDifficulty = true;
        Write(contradictory, invalid);
        Reject<InvalidOperationException>(() => { using var _ = new LocalProfile(contradictory); });
        invalid.NpcDifficulty = NpcDifficultyIds.Hard;
        invalid.Matches.Last().NpcDifficulty = NpcDifficultyIds.Easy;
        Write(contradictory, invalid);
        Reject<InvalidOperationException>(() => { using var _ = new LocalProfile(contradictory); });

        // Unknown values in a save are refused, never silently changed.
        foreach (string bad in new[] { "nightmare", "extreme" })
        {
            string path = Path.Combine(dir, "bad-" + bad + ".xml");
            File.Copy(chosen, path);
            var broken = Read(path); broken.NpcDifficulty = bad; Write(path, broken);
            Reject<InvalidOperationException>(() => { using var _ = new LocalProfile(path); });
            string match = Path.Combine(dir, "bad-match-" + bad + ".xml");
            File.Copy(chosen, match);
            var stamped = Read(match); stamped.Matches.First(m => m.NpcDifficulty != null).NpcDifficulty = bad; Write(match, stamped);
            Reject<InvalidOperationException>(() => { using var _ = new LocalProfile(match); });
        }
        Console.WriteLine("PASS NPC difficulty on the save: absent = Hard, new saves Medium, set any time, Extreme selectable, match stamps");
    }
}
