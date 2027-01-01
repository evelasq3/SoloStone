using SabberStoneCore.Enums;
using SabberStoneCore.Loader;

internal static class EraWheelChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Year wheel: " + label);
    }

    internal static void Run()
    {
        Eras();
        Disc();
        Layout();
        Restart();
        Changes();
        Console.WriteLine("PASS year wheel: eras, disc, layout, restart screen and changed cards");
    }

    private static void Eras()
    {
        var campaign = EraHistory.Campaign;
        Check(EraHistory.Entries.Select(entry => entry.Id).SequenceEqual(campaign.Eras.Select(era => era.Id))
            && EraHistory.Entries.SelectMany(entry => entry.Patches).SequenceEqual(campaign.Formats), "every era and patch, in order");
        foreach (var entry in EraHistory.Entries)
        {
            Check(entry.Name.Length > 0 && entry.YearName.StartsWith("Year of the ") && entry.BoosterId > 0, "names and logo of " + entry.Id);
            for (int i = 0; i < entry.Patches.Count; i++)
            {
                Check(EraHistory.Entry(entry.Patches[i].Id) == entry, "era of " + entry.Patches[i].Id);
                Check(entry.IncludesCompanion(i) == (entry.HasCompanion && i >= entry.ReleaseIndex), "patch group " + entry.Patches[i].Id);
                if (entry.HasCompanion)
                    Check(entry.LogoPatch(i, true) == entry.ReleaseIndex && entry.LogoPatch(i, false) == (i < entry.ReleaseIndex ? i : 0), "both logos at " + entry.Patches[i].Id);
            }
        }
        Check(EraHistory.Entries.Select(entry => entry.BoosterId).Distinct().Count() == EraHistory.Entries.Count, "each era has its own logo");
        Check(EraHistory.Active == EraHistory.Today && EraHistory.Label(EraHistory.Today) == "Escape from Violet Hold Today"
            && EraHistory.Label("cataclysm-35.0.3") == "Cataclysm 35.0.3", "labels");
        Check(EraHistory.Entries.All(entry => entry.Patches.All(patch => !EraHistory.IsLater(patch.Id))), "nothing is later than today's game");

        var folder = Directory.CreateTempSubdirectory();
        try
        {
            using var save = RewardTrackChecks.Open(folder.FullName, out _);
            Check(EraHistory.PatchOf(save, EraHistory.Entries.Last()) == EraHistory.Today, "today's era opens at the patch being played");
            foreach (var entry in EraHistory.Entries.SkipLast(1))
                Check(EraHistory.PatchOf(save, entry) == entry.Era.Start, "a new era opens at its first patch");
            var move = save.BeginMoveTo("cataclysm-35.2.0");
            save.FinishProfileWrite(move, move.Task.GetAwaiter().GetResult());
            move = save.BeginMoveTo("violet-hold-36.0.3");
            save.FinishProfileWrite(move, move.Task.GetAwaiter().GetResult());
            Check(EraHistory.PatchOf(save, EraHistory.Entry("cataclysm-35.0.0")) == "cataclysm-35.2.0"
                && EraHistory.PatchOf(save, EraHistory.Entries.Last()) == "violet-hold-36.0.3", "an era opens where the save left it");
        }
        finally { folder.Delete(true); }
    }

    private static void Disc()
    {
        var now = EraYearWheel.BuildChapters(EraHistory.Entries);
        Check(now.Select(year => year.Title).SequenceEqual(EraHistory.Entries.Select(entry => entry.YearName).Distinct())
            && now.SelectMany(year => year.Entries).SequenceEqual(EraHistory.Entries) && now.Select((year, i) => year.Index == i).All(ok => ok), "one stop a year");
        Check(now.Last().ZodiacKey == "scarab" && now.Last().BannerText == "YEAR OF THE SCARAB · 2026", "the newest year");

        for (int stops = 1; stops <= EraYearWheel.Slots + 2; stops++)
        {
            var faces = new[] { EraYearWheel.Face(false, stops), EraYearWheel.Face(true, stops) };
            for (int tenth = -5; tenth <= (stops - 1) * 10 + 5; tenth++)
            {
                float at = tenth / 10f;
                var face = faces[EraYearWheel.LateFace(at * EraYearWheel.DegreesPerStop) ? 1 : 0];
                for (int place = -EraYearWheel.Slots; place < stops + EraYearWheel.Slots; place++)
                {
                    if (Math.Abs(place - at) > EraYearWheel.VisibleEachSide) continue;
                    int want = place >= 0 && place < stops ? place : -1, got = face[(place % EraYearWheel.Slots + EraYearWheel.Slots) % EraYearWheel.Slots];
                    Check(got == want, stops + " years, at " + at + ": place " + place + " shows " + got);
                }
            }
        }
    }

    private static bool Overlap(EraRect a, EraRect b) => a.X < b.Right && b.X < a.Right && a.Y < b.Top && b.Y < a.Top;
    private static bool AnyOverlap(IReadOnlyList<EraRect> rects) => rects.Where((a, i) => rects.Skip(i + 1).Any(b => Overlap(a, b))).Any();
    private static bool Inside(EraRect r, float w, float h) => r.Width > 0 && r.Height > 0 && r.X >= 0 && r.Y >= 0 && r.Right <= w + .01f && r.Top <= h + .01f;
    private static EraRect Hovered(EraRect r) => new EraRect(r.CenterX - r.Width * EraWheelLayout.HoverScale / 2, r.CenterY - r.Height * EraWheelLayout.HoverScale / 2,
        r.Width * EraWheelLayout.HoverScale, r.Height * EraWheelLayout.HoverScale);

    private static readonly (float, float)[] Screens = { (1280, 720), (1280, 800), (1440, 936), (1920, 1080), (3840, 2160), (1024, 768), (2560, 1080) };

    private static void Layout()
    {
        foreach (var (w, h) in Screens)
        {
            foreach (var year in EraYearWheel.BuildChapters(EraHistory.Entries))
            foreach (var entry in year.Entries)
                Plan(w, h, year.Entries.Select(e => e.HasCompanion).ToList(), entry.Patches.Select(patch => EraHistory.Tag(patch.Id)).ToList(), entry.ReleaseIndex, entry.Id);
            var tags = new[] { "9.0.0", "9.1.0", "10.0.0", "10.2.0", "10.4.0", "11.0.0", "11.1.1", "11.2.0", "11.4.0", "29.4.3" };
            foreach (int sets in new[] { 1, 2, 3, 4 })
            foreach (int patches in new[] { 1, 2, 4, 5, 10 })
            {
                Plan(w, h, Enumerable.Repeat(false, sets).ToList(), tags.Take(patches).ToList(), -1, sets + " sets, " + patches + " patches");
                if (patches > 1) Plan(w, h, Enumerable.Range(0, sets).Select(i => i == 0).ToList(), tags.Take(patches).ToList(), patches / 2, sets + " sets, " + patches + " patches, one in two parts");
            }
        }
    }

    private static void Plan(float w, float h, IReadOnlyList<bool> companions, IReadOnlyList<string> tags, int release, string what)
    {
        string at = " (" + what + ", " + w + "x" + h + ")";
        var plan = EraWheelLayout.Plan(companions.Count, tags, w, h, companions, release);
        Check(plan.LogoCells.Count == companions.Count && plan.Companions.Keys.SequenceEqual(Enumerable.Range(0, companions.Count).Where(i => companions[i])) && plan.PatchCells.Count == tags.Count, "a cell for every logo and patch" + at);
        var side = new List<EraRect> { plan.DetailLogo, plan.DetailTitle, plan.DetailText, plan.PatchHeading, plan.CtaButton };
        if (release > 0) side.AddRange(new[] { plan.Subtitle, plan.WithHeading });
        side.AddRange(plan.PatchCells);
        Check(!AnyOverlap(side) && side.All(r => Inside(r, w, h)), "the side window" + at);
        var logos = plan.LogoCells.Concat(plan.Companions.Values).ToList();
        Check(!AnyOverlap(logos) && !AnyOverlap(logos.Select(cell => Hovered(EraWheelLayout.LogoArea(cell, 1.6f))).ToList()), "the logos, also under the pointer" + at);
        var page = logos.Concat(new[] { plan.Title, plan.ClockViewport, plan.PrevButton, plan.NextButton, plan.BackButton, plan.YearPlate }).ToList();
        Check(page.All(r => Inside(r, w, h)) && !logos.Any(cell => Overlap(cell, plan.YearPlate) || Overlap(cell, plan.BackButton) || side.Any(part => Overlap(cell, part))), "the main window" + at);
        foreach (float aspect in new[] { .5f, 1f, 1.25f, 2f, 3f, 9f })
            foreach (var cell in logos)
            {
                var area = EraWheelLayout.LogoArea(cell, aspect);
                Check(Math.Abs(area.Width / area.Height - aspect) < .01f * aspect && area.X >= cell.X && area.Right <= cell.Right && area.Y >= cell.Y && area.Top <= cell.Top, "a logo of aspect " + aspect + " keeps its shape in its cell" + at);
            }
        for (int i = 0; i < tags.Count; i++)
            Check(EraWheelLayout.TextWidth(tags[i], plan.PatchPixels) < plan.PatchCells[i].Width && plan.PatchPixels >= 23 * plan.Scale, "the tag " + tags[i] + " can be read" + at);
        if (release > 0)
            Check(plan.PatchCells.Take(release).All(r => r.Y >= plan.WithHeading.Top) && plan.PatchCells.Skip(release).All(r => r.Top <= plan.WithHeading.Y), "the second release starts its own group" + at);
        var frame = plan.Art.Where(part => part.Order == 0).ToList();
        Check(frame.Min(part => part.Rect.X) <= .5f && frame.Max(part => part.Rect.Right) >= w - .5f && frame.Min(part => part.Rect.Y) <= .5f && frame.Max(part => part.Rect.Top) >= h - .5f, "the frame reaches every edge" + at);
        Check(plan.Art.All(part => Part(part.Art)), "art lies inside its texture" + at);
    }

    private static bool Part(EraArt art) => art.X >= 0 && art.Y >= 0 && art.Width > 0 && art.Height > 0 && art.X + art.Width <= 1.0001f && art.Y + art.Height <= 1.0001f;

    private static void Restart()
    {
        foreach (var (w, h) in Screens)
        {
            string at = " (" + w + "x" + h + ")";
            var plan = EraRelaunchLayout.Plan(w, h);
            var doors = plan.Art.Single(part => part.Order == 0);
            Check(plan.Art.All(part => Part(part.Art)) && doors.Rect.Width == w && doors.Rect.Height == h
                && Math.Abs(doors.Art.Width / doors.Art.Height - w / h) < .01f, "the doors cover the screen unstretched" + at);
            Check(Inside(plan.Logo, w, h) && Inside(plan.Note, w, h) && !Overlap(plan.Logo, plan.Note), "the sign can be read" + at);
        }
    }

    private static void Changes()
    {
        var formats = EraHistory.Campaign.FormatById;
        CampaignFormat start = formats["cataclysm-35.0.0"], next = formats["cataclysm-35.0.3"];
        var none = new Dictionary<string, int>();
        Check(PatchChanges.Between(start, start, none).Count == 0, "no patch differs from itself");
        var there = PatchChanges.Between(start, next, none);
        var back = PatchChanges.Between(next, start, none).ToDictionary(card => card.Id);
        Check(there.Count == 16 && back.Count == there.Count, "35.0.3 changed 16 cards, not " + there.Count);
        foreach (var card in there)
            Check(card.Parts.Select(part => (part.Tag, part.Buff)).SequenceEqual(back[card.Id].Parts.Select(part => (part.Tag, !part.Buff))), "the way back turns " + card.Id + " around");
        Check(there.Single(card => card.Id == "EDR_476").Parts.Any(part => part.Tag == (int)GameTag.COST && part.Buff == true), "Moonwell costs 6 instead of 7");
        Check(there.Single(card => card.Id == "CATA_158").Parts.Any(part => part.Tag == (int)GameTag.ATK && part.Buff == true), "Maniacal Follower gains an attack");
        Check(there.Single(card => card.Id == "EDR_845").Parts.Any(part => part.Tag == (int)GameTag.CARDTEXT && part.Buff == null), "a new wording is neither");
        void Changed(string from, string to, string ids) => Check(string.Join(" ", PatchChanges.Between(formats[from], formats[to], none)
            .Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal)) == ids, "cards changed from " + from + " to " + to);
        Changed("violet-hold-36.6.3", EraHistory.Today, "AT_011 CFM_606 DAL_177 EDR_271 EX1_323 EX1_614 JAIL_321 JAIL_734");
        Changed("violet-hold-36.6.0", EraHistory.Today, "AT_011 CFM_606 DAL_177 EDR_271 EX1_323 EX1_614 JAIL_200 JAIL_321 JAIL_734 TLC_600");
        Changed("cataclysm-35.6.0", "cataclysm-35.6.2", "CATA_210 CATA_560 MEND_502 TIME_446 TLC_233");
        Check(PatchChanges.Between(formats["cataclysm-35.0.3"], formats["cataclysm-35.2.0"], none).Single(card => card.Id == "VAC_436").Parts.Single().Buff == false,
            "another rune is a change");
        string played = there.Last().Id;
        Check(PatchChanges.Between(start, next, new Dictionary<string, int> { [played] = 1 })[0].Id == played, "played cards come first");

        var many = Enumerable.Range(0, 100).Select(i => new PatchChanges.Card { Id = i.ToString() }).ToList();
        Check(PatchChanges.ForDisplay(many, id => false).SequenceEqual(many.Take(60)), "at most 60 cards of others");
        var shown = PatchChanges.ForDisplay(many, id => id == "70" || id == "99");
        Check(shown.Count == 60 && shown[0].Id == "70" && shown[1].Id == "99", "the player's own cards come first");
        Check(PatchChanges.ForDisplay(many, id => true).Count == 100, "all of the player's own cards");
    }
}
