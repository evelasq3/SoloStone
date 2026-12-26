using System.Globalization;
using System.Runtime.Serialization;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Formats;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks;

internal static class EraStageProof
{
    private const string Body = "CS2_231";
    private const string DatedCard = "FP1_002";
    private const string Excluded = "FP1_001";
    private const string LaterCard = "LOE_077";
    private const string FarCard = "UNG_809";
    private const string ClassCard = "CS2_029";
    private const string Reprint = "CORE_EX1_289";
    private const string Original = "EX1_289";
    private const string Token = "FP1_002t";
    private const string RewindCard = "TIME_003";
    private const string LocalReprint = "ERA_PROOF_REPRINT";
    private const int LocalReprintDbf = 2_000_000_001;
    private const int AlternateBodyDbf = 2_000_000_000;
    private const EraCardPools Main = EraCardPools.Deck | EraCardPools.Generation;
    private static readonly DateTime Release = new(2014, 7, 22);
    private static readonly DateTime Closes = Release.AddDays(7);
    private static readonly string[] Dependencies = {
        "HERO_08", "CS2_034", "HERO_01", "CS2_102", "GAME_005", Token, "UNG_809t1", "TIME_003e", "TIME_000ta", "TIME_000tb"
    };

    private static void Check(bool condition, string label) => Core2026Proof.Check(condition, "era stage: " + label);

    private static void Reject<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("era stage accepted " + label);
    }

    private static int SetOf(string id) => (int)Cards.FromId(id).Set;

    private static Card Reissue(Card printing, string id, int dbfId)
    {
        var tags = printing.Tags.Select(pair => new Tag(pair.Key, pair.Value))
            .Append(new Tag(GameTag.CARDNAME, printing.Name)).ToArray();
        return new Card(id, dbfId, tags, new Dictionary<PlayReq, int>(printing.PlayRequirements),
            printing.Entourage.ToArray(), printing.RefTags.Select(pair => new Tag(pair.Key, pair.Value)).ToArray())
        {
            Implemented = true
        };
    }

    private static Card[] Definitions(int cost)
    {
        // Use installed printings from distant sets alongside authored balance and printing facts.
        var sets = new[] { SetOf(Body), SetOf(DatedCard), SetOf(LaterCard), SetOf(FarCard) };
        var body = Cards.FromId(Body);
        var definitions = Cards.All.Where(card => card.Collectible && card.Implemented &&
                card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL && sets.Contains((int)card.Set))
            .Concat(Dependencies.Concat(new[] { Body, DatedCard, Excluded, LaterCard, FarCard, ClassCard,
                Original, Reprint, RewindCard }).Select(Cards.FromId))
            .DistinctBy(card => card.Id).Select(card => card.Id == Body && cost == 4
                ? Reissue(card, Body, AlternateBodyDbf) : card.CloneForStage(card.Identity))
            .Append(Reissue(body, LocalReprint, LocalReprintDbf)).ToArray();
        definitions.Single(card => card.Id == Body).SetPrintedCost(cost);
        return definitions;
    }

    private static EraCardOverride[] Overrides() => Dependencies
        .Select(id => new EraCardOverride(id, EraCardPools.Dependency))
        .Concat(new[] { new EraCardOverride(DatedCard, availableFrom: Release, availableUntil: Closes),
            new EraCardOverride(Excluded, EraCardPools.None), new EraCardOverride(ClassCard, Main),
            new EraCardOverride(Original, Main), new EraCardOverride(Reprint, Main),
            new EraCardOverride(RewindCard, EraCardPools.Deck) }).ToArray();

    private static EraStageSpec Spec(bool later = false, DateTime? date = null, string balance = "balance-1",
        string rule = "rules-1", string progression = null, int[] sets = null, EraCardOverride[] overrides = null)
    {
        sets ??= later ? new[] { SetOf(Body), SetOf(LaterCard), SetOf(FarCard) } : new[] { SetOf(Body), SetOf(DatedCard) };
        return new EraStageSpec("stage-proofs", later ? "distant-expansions" : "first-expansion", "1",
            balance, rule, later ? EraStageKind.Wild : EraStageKind.PreStandard, sets, sets,
            pastSets: later ? null : new[] { SetOf(FarCard) }, availabilityDate: date ?? Release,
            cardOverrides: overrides ?? Overrides(), progressionReference: progression);
    }

    [GroupProof("era-stage-resolution")]
    internal static void Resolution()
    {
        Card[] definitions = Definitions(1);
        int[] sets = { SetOf(Body), SetOf(DatedCard) };
        EraCardOverride[] overrides = Overrides();
        var spec = Spec(sets: sets, overrides: overrides);
        var stage = EraStageResolver.Resolve(spec, definitions);

        Check(stage.DeckAdmission(DatedCard) == EraDeckAdmission.Allowed, "start date is inclusive");
        Check(EraStageResolver.Resolve(Spec(date: Release.AddDays(-1)), definitions).DeckAdmission(DatedCard)
            == EraDeckAdmission.Unavailable, "printing is unavailable before release");
        Check(EraStageResolver.Resolve(Spec(date: Closes.AddDays(-1)), definitions).IsDeckLegal(DatedCard),
            "printing is available the day before the end");
        var closed = EraStageResolver.Resolve(Spec(date: Closes), definitions);
        Check(closed.DeckAdmission(DatedCard) == EraDeckAdmission.Unavailable && closed.FindCard(DatedCard) == null &&
            !closed.GenerationCardIds.Contains(DatedCard) && closed.Spec.BalanceVersion == stage.Spec.BalanceVersion &&
            closed.GameplayFingerprint != stage.GameplayFingerprint, "end date is exclusive and independent of balance");
        Check(stage.DeckAdmission(Excluded) == EraDeckAdmission.Excluded && stage.FindCard(Excluded) == null,
            "explicit exclusion removes the printing");
        Check(stage.DeckAdmission(Reprint, CardClass.MAGE) == EraDeckAdmission.Allowed &&
            stage.DeckAdmission(Reprint, CardClass.WARRIOR) == EraDeckAdmission.WrongClass,
            "explicit admission outside deck sets still enforces class");
        Check(stage.FindCard(Original).IsSameCardAs(stage.FindCard(Reprint)) &&
            stage.FindCard(Original).AssetId != stage.FindCard(Reprint).AssetId,
            "Core and original retain distinct printings and share copy identity");
        Check(stage.IsDeckLegal(RewindCard) && !stage.GenerationCardIds.Contains(RewindCard) &&
            stage.PastCardIds.Contains(FarCard) && !stage.IsDeckLegal(FarCard),
            "deck-only and Past-only cards keep their own roster boundaries");
        Check(stage.DeckAdmission(Token) == EraDeckAdmission.NotCollectible && stage.DependencyCardIds.Contains(Token),
            "a direct dependency remains noncollectible");
        Check(stage.DeckAdmission("not-a-printing") == EraDeckAdmission.UnknownPrinting, "unknown preview printing");

        foreach (var ids in new[] { stage.DeckCardIds, stage.GenerationCardIds, stage.PastCardIds, stage.DependencyCardIds })
        {
            var dbfs = ids.Select(id => stage.FindCard(id).AssetId).ToArray();
            Check(dbfs.SequenceEqual(dbfs.Order()), "each roster follows ascending DBF order");
        }

        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var reordered = EraStageResolver.Resolve(Spec(sets: sets.Reverse().ToArray(),
                overrides: overrides.Reverse().ToArray(), progression: "another-track"), definitions.Reverse());
            Check(stage.GameplayFingerprint == reordered.GameplayFingerprint &&
                stage.DeckCardIds.SequenceEqual(reordered.DeckCardIds) &&
                stage.GenerationCardIds.SequenceEqual(reordered.GenerationCardIds) &&
                stage.PastCardIds.SequenceEqual(reordered.PastCardIds) &&
                stage.DependencyCardIds.SequenceEqual(reordered.DependencyCardIds),
                "order, locale, and an unrelated progression reference preserve gameplay identity");
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
        Check(stage.GameplayFingerprint != EraStageResolver.Resolve(Spec(balance: "balance-2"), definitions).GameplayFingerprint &&
            stage.GameplayFingerprint != EraStageResolver.Resolve(Spec(rule: "rules-2"), definitions).GameplayFingerprint &&
            stage.GameplayFingerprint != EraStageResolver.Resolve(spec, Definitions(4)).GameplayFingerprint,
            "balance revision, rule revision and changed printing each affect gameplay identity");

        sets[0] = int.MaxValue;
        overrides[0] = new EraCardOverride(Body, EraCardPools.None);
        definitions.Single(card => card.Id == Body).SetPrintedCost(9);
        stage.FindCard(Body).SetPrintedCost(8);
        Check(stage.FindCard(Body).Cost == 1 && spec.DeckSets.Contains(SetOf(Body)) &&
            spec.CardOverrides.All(row => row.CardId != Body), "caller mutation cannot change the stage");

        Reject<ArgumentException>(() => Spec(sets: new[] { 0 }), "nonpositive set ID");
        Reject<ArgumentException>(() => Spec(sets: new[] { SetOf(Body), SetOf(Body) }), "duplicate set ID");
        Reject<ArgumentException>(() => Spec(overrides: new[] { new EraCardOverride(Body), new EraCardOverride(Body) }),
            "duplicate printing overrides");
        Reject<ArgumentException>(() => new EraCardOverride(Body, availableFrom: Release, availableUntil: Release),
            "empty availability window");
        Reject<ArgumentException>(() => Spec(date: Release.AddHours(1)), "time-of-day in a calendar date");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(Spec(sets: new[] { int.MaxValue }), definitions),
            "unknown set");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(Spec(overrides: new[] { new EraCardOverride("unlisted") }), definitions),
            "unknown requested printing");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(spec, Array.Empty<Card>()), "empty source");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(spec, definitions.Append(definitions[0])), "duplicate definitions");
        var alias = definitions[0].Clone();
        typeof(Card).GetProperty(nameof(Card.Id)).SetValue(alias, "duplicate-dbf");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(spec, definitions.Append(alias)), "ambiguous DBF identity");
        Reject<InvalidDataException>(() => EraStageResolver.Resolve(Spec(overrides: new[] { new EraCardOverride(Token, Main) }), definitions),
            "noncollectible in collectible pools");
        Console.WriteLine("PASS era stage resolution: half-open release, class and printing admission, canonical immutable identity, input validation");
    }

    private static List<Card> Deck(ResolvedEraStage stage, CardClass heroClass)
    {
        // Put a cheap tested printing and the Rewind actor in the opening hand. Fill with distinct neutral minions.
        var opening = new[] { Body, RewindCard }.Select(stage.FindCard);
        return opening.Concat(stage.DeckCardIds.Except(new[] { Body, RewindCard, ClassCard, Reprint, Original, LocalReprint })
            .Where(id => stage.IsDeckLegal(id, heroClass)).Select(stage.FindCard)
            .Where(card => card.Class == CardClass.NEUTRAL && card.Type == CardType.MINION))
            .DistinctBy(card => card.Identity).Take(30).ToList();
    }

    private static GameConfig Config(ResolvedEraStage stage)
    {
        var first = Deck(stage, CardClass.MAGE);
        var second = Deck(stage, CardClass.WARRIOR);
        Check(first.Count == 30 && second.Count == 30, "both stages provide a full deck for both seats");
        return new GameConfig { EraStage = stage, RandomSeed = 71, StartPlayer = 1, Shuffle = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, SkipMulligan = true,
            History = true, Logging = false, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1HeroCard = Cards.FromId("HERO_08"), Player1HeroPower = Cards.FromId("CS2_034"),
            Player2HeroCard = Cards.FromId("HERO_01"), Player2HeroPower = Cards.FromId("CS2_102"),
            Player1Deck = first, Player2Deck = second };
    }

    private static Game Start(GameConfig config)
    {
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static string[] Pool(Game game, PoolScope scope = PoolScope.Standard) =>
        OfflineCardPools.Candidates(game, CardClass.MAGE, OfflinePoolFilter.Random(scope: scope), 0)
            .Select(card => card.Id).ToArray();

    private static void PlayAndRestore(Game game, GameConfig matching, GameConfig different, int cost)
    {
        var hero = game.Player1;
        Check(hero.Hero.Card.Id == "HERO_08" && hero.Hero.HeroPower.Card.Id == "CS2_034" &&
            game.Player2.Hero.Card.Id == "HERO_01" && game.Player2.Hero.HeroPower.Card.Id == "CS2_102" &&
            game.Player2.HandZone.Any(card => card.Card.Id == "GAME_005"), "starting heroes, powers and Coin are bound");
        var token = Entity.FromCard(hero, Cards.FromId(Token), zone: hero.SetasideZone);
        Check(token.Card.Id == Token && !Pool(game).Contains(Token) && !Pool(game, PoolScope.Past).Contains(Token),
            "an explicit token resolves through entity creation without entering generation");
        var filter = new OfflinePoolFilter(PoolScope.Standard, minCost: cost, maxCost: cost, cardIds: new[] { Body });
        var generated = OfflineCardPools.Pick(game, filter, CardClass.MAGE, 0);
        Check(generated?.Cost == cost && OfflineCardPools.Pick(game, filter.WithCost(cost + 1), CardClass.MAGE, 0) == null &&
            Cards.RandomPool(game).All.Single(card => card.Id == Body).Cost == cost,
            "modern and legacy random helpers filter and return the same stage definition");
        var original = hero.HandZone.Single(card => card.Card.Id == Body);
        Check(original.Cost == cost && game.HistoryFacts.Query.StartedInDeck(original.Id, hero.Id),
            "opening hand retains stage cost and deck provenance");
        hero.BaseMana = 10;
        int available = hero.RemainingMana;
        Check(game.Process(PlayCardTask.Any(hero, original)) && available - hero.RemainingMana == cost,
            "stage cost is charged by a normal play");
        var print = game.EraStage.FindCard(LocalReprint);
        var printing = game.MatchCard(print);
        var form = printing.WithBaseStats(7, 8);
        var alternate = Generic.DrawCard(hero, form);
        Check(print.AssetId == LocalReprintDbf && print.IsSameCardAs(original.Card) &&
            game.Process(PlayCardTask.Any(hero, alternate)), "an authored reprint plays through the normal entry point");
        if (game.EraStage.IsDeckLegal(FarCard))
        {
            var fireFly = Generic.DrawCard(hero, Cards.FromId(FarCard));
            Check(game.Process(PlayCardTask.Any(hero, fireFly)) &&
                hero.HandZone.Any(card => card.Card.Id == "UNG_809t1") && !Pool(game).Contains("UNG_809t1"),
                "a real Battlecry creates its explicit direct-only token");
        }

        var rewind = hero.HandZone.Single(card => card.Card.Id == RewindCard);
        Check(game.Process(PlayCardTask.Any(hero, rewind)) && RewindTestHelpers.IsRewindOffered(game), "normal play offers Rewind");
        byte[] snapshot = game.SaveSnapshot();
        Reject<SerializationException>(() => Game.LoadSnapshot(snapshot), "custom snapshot without its selected stage");
        Reject<SerializationException>(() => Game.LoadSnapshot(snapshot, different), "custom snapshot loaded with another stage");
        var clone = game.CloneExact(history: true);
        var loaded = Game.LoadSnapshot(snapshot, matching);
        Check(snapshot.SequenceEqual(loaded.SaveSnapshot()), "active Rewind snapshot round-trips exactly");
        foreach (var branch in new[] { game, clone, loaded })
        {
            var spell = branch.HistoryFacts.Query.Plays().Single(play => play.EntityId == rewind.Id).Definition.Materialize();
            Check(spell.Power?.PowerTask != null, "installed fallback callback materializes in a staged play history");
            Check(branch.EraStage.GameplayFingerprint == matching.EraStage.GameplayFingerprint &&
                branch.OfflinePools.Hash == matching.EraStage.GameplayFingerprint &&
                branch.IdEntityDic[original.Id].Card.Cost == cost &&
                branch.IdEntityDic[original.Id].Card.AssetId == matching.EraStage.FindCard(Body).AssetId,
                "clone and replay restore stage and exact printing");
            RewindTestHelpers.AnswerRewind(branch);
            Check(branch.EraStage.GameplayFingerprint == matching.EraStage.GameplayFingerprint &&
                branch.HistoryFacts.Query.StartedInDeck(original.Id, branch.Player1.Id) &&
                branch.HistoryFacts.Query.Plays().Any(play => play.StartedInDeck) &&
                branch.IdEntityDic[original.Id].Card.Cost == cost, "Rewind preserves stage, exact printing and starting-deck provenance");
            var played = branch.HistoryFacts.Query.Plays().Single(play => play.EntityId == alternate.Id).Definition;
            var restoredForm = branch.IdEntityDic[alternate.Id].Card;
            var materialized = played.Materialize();
            Check(materialized.AssetId == LocalReprintDbf && materialized.Identity == restoredForm.Identity &&
                materialized.IsSameCardAs(branch.IdEntityDic[original.Id].Card) &&
                restoredForm.ATK == 7 && restoredForm.Health == 8 && materialized.ATK == 7 && materialized.Health == 8 &&
                !ReferenceEquals(materialized, restoredForm) && ReferenceEquals(played.ReadDefinition().StageOwner, branch.EraStage) &&
                ReferenceEquals(branch.MatchCard(restoredForm), restoredForm) &&
                ReferenceEquals(branch.MatchCard(materialized), materialized),
                "restored and historical forms keep authored stats, copy identity and match ownership");
            materialized.SetPrintedCost(9);
            Check(played.Materialize().Cost == printing.Cost, "history forms are detached from caller mutations");
        }
        Check(game.HistoryFacts.CanonicalText() == clone.HistoryFacts.CanonicalText() &&
            game.HistoryFacts.CanonicalText() == loaded.HistoryFacts.CanonicalText() &&
            game.Random.CaptureState().Equals(loaded.Random.CaptureState()), "clone and replay agree after Rewind");
    }

    [GroupProof("era-stage-matches")]
    internal static void Matches()
    {
        var installed = OfflinePoolSnapshotProof.Fixture();
        var first = EraStageResolver.Resolve(Spec(), Definitions(1));
        var second = EraStageResolver.Resolve(Spec(later: true, balance: "balance-2"), Definitions(4));
        var beforeRelease = EraStageResolver.Resolve(Spec(date: Release.AddDays(-1)), Definitions(1));
        var firstConfig = Config(first);
        var secondConfig = Config(second);
        var firstGame = Start(firstConfig);
        var secondGame = Start(secondConfig);
        Check(Pool(firstGame).Contains(DatedCard) && !Pool(firstGame).Contains(FarCard) &&
            Pool(firstGame, PoolScope.Past).Contains(FarCard) && !Pool(firstGame).Contains(LaterCard),
            "first match uses its release, ordinary roster and Past roster");
        Check(Pool(secondGame).Contains(LaterCard) && Pool(secondGame).Contains(FarCard) &&
            !Pool(secondGame).Contains(DatedCard) && Pool(secondGame, PoolScope.Past).Length == 0,
            "second match mixes distant sets without leaking installed Wild extras");
        var unborn = Start(Config(beforeRelease));
        Check(!Pool(unborn).Contains(DatedCard) && !Cards.RandomPool(unborn).All.Any(card => card.Id == DatedCard),
            "future collectible does not leak into an active match");
        var printings = new OfflinePoolFilter(cardIds: new[] { Original, Reprint });
        Check(OfflineCardPools.SampleDistinct(firstGame, printings, CardClass.MAGE, 0).Length == 1 &&
            OfflineCardPools.Candidates(firstGame, CardClass.MAGE, printings, Cards.FromId(Original).AssetId).Count == 0,
            "real generation deduplicates Core reprints and excludes all printings of its source");
        Reject<InvalidOperationException>(() => Entity.FromCard(firstGame.Player1, Cards.FromId(LaterCard)),
            "direct resolution of an unadmitted installed printing");
        var originalPrinting = firstGame.MatchCardById(Original);
        var otherPrinting = firstGame.MatchCardById(Reprint);
        var mismatchedPrinting = Reissue(originalPrinting, Original, otherPrinting.AssetId);
        Check(mismatchedPrinting.IsSameCardAs(originalPrinting), "the wrong DBF still belongs to the same reprint family");
        Reject<InvalidOperationException>(() => firstGame.MatchCard(mismatchedPrinting),
            "the right ID paired with a different reprint DBF");
        Reject<InvalidOperationException>(() => secondGame.MatchCard(firstGame.MatchCardById(Body)),
            "a foreign stage definition with the right ID and wrong DBF");
        Check(ReferenceEquals(secondGame.MatchCard(firstGame.MatchCardById(RewindCard)), secondGame.MatchCardById(RewindCard)),
            "a foreign printing with both keys matching uses the destination definition");
        mismatchedPrinting.BindStageForm(originalPrinting);
        Reject<InvalidOperationException>(() => firstGame.MatchCard(mismatchedPrinting), "a stage-owned form with mismatched printing keys");
        Reject<SerializationException>(() => SnapshotCodec.DecodeDefinition(
            SnapshotCodec.EncodeDefinition(mismatchedPrinting), firstGame.EraStage),
            "an encoded stage form paired with the wrong printing DBF");

        Check(installed.EraStage == null && Game.LoadSnapshot(installed.SaveSnapshot()).EraStage == null &&
            OfflinePoolSnapshotProof.Fixture().OfflinePools.Hash == installed.OfflinePools.Hash &&
            OfflinePoolPolicy.Load().ActiveMetaId == "violet-hold", "resolving and opening previews never retarget the installed catalog");
        var illegal = Config(first);
        illegal.Player2Deck[0] = Cards.FromId(ClassCard);
        Reject<InvalidOperationException>(() => Start(illegal), "off-class submitted deck entry");
        illegal.Player2Deck[0] = Cards.FromId(Excluded);
        Reject<InvalidOperationException>(() => Start(illegal), "excluded submitted deck entry");
        illegal.Player2Deck[0] = Cards.FromId(Token);
        Reject<InvalidOperationException>(() => Start(illegal), "direct-only submitted deck entry");
        var duplicate = Config(first);
        duplicate.Player1Deck[0] = Cards.FromId(Original);
        duplicate.Player1Deck[1] = Cards.FromId(Reprint);
        duplicate.Player1Deck[2] = Cards.FromId(Original);
        Reject<InvalidOperationException>(() => Start(duplicate), "copy limit bypass across original and Core reprint");
        var mismatched = Config(first);
        mismatched.FormatType = FormatType.FT_STANDARD;
        Reject<InvalidOperationException>(() => Start(mismatched), "mismatched match format");
        var replay = Config(first);
        replay.ReplayPools = second.Manifest;
        Reject<InvalidOperationException>(() => Start(replay), "conflicting replay manifest");
        replay.EraStage = null;
        replay.ReplayPools = first.Manifest;
        var reopened = Start(replay);
        Check(reopened.EraStage.GameplayFingerprint == first.GameplayFingerprint &&
            Pool(reopened).SequenceEqual(Pool(firstGame)), "replay manifest binds the original stage before opening");

        PlayAndRestore(firstGame, firstConfig, secondConfig, 1);
        PlayAndRestore(secondGame, secondConfig, firstConfig, 4);
        Console.WriteLine("PASS era stage matches: independent real decks and generation, exact costs, clone/snapshot identity, Rewind and provenance");
    }

    private static readonly SummonTask[] AuthoredSummonSteps = {
        new(SummonSide.LEFT, Cards.FromId(Token)), new(SummonSide.LEFT, Cards.FromId(Token))
    };

    private static readonly Lazy<DecisionBattlecryTask[]> VersionedBattlecries = new(() => new[]
    {
        VersionedBattlecry("era-proof/choice/v1", 2, AuthoredSummonSteps[0]),
        VersionedBattlecry("era-proof/choice/v2", 5, AuthoredSummonSteps[1])
    });

    private static DecisionBattlecryTask VersionedBattlecry(string key, int armor, SummonTask summon) =>
        new(key, new DiscoverThenContinueTask(Body, Token), summon,
            new CustomTask((g, c, s, t, stack) => c.Hero.Armor += armor));

    [GroupProof("era-stage-effects")]
    internal static void Effects()
    {
        GameConfig Version(int index, string rule = null)
        {
            const string template = "CATA_470t1";
            const int templateDbf = 2_000_000_002;
            var component = Reissue(Cards.FromId(FarCard), FarCard, 2_000_000_003);
            component.Power = new Power { PowerTask = VersionedBattlecries.Value[index] };
            var definitions = Definitions(1).Where(card => card.Id != FarCard).Append(component);
            var spec = Spec(later: true, rule: rule ?? "rules-" + (index + 1),
                overrides: Overrides().Append(new EraCardOverride(template, EraCardPools.Dependency)).ToArray());
            return Config(EraStageResolver.Resolve(spec, definitions.Append(Reissue(Cards.FromId(template), template, templateDbf))));
        }

        var first = Version(0);
        var second = Version(1);
        var resolvedAgain = Version(0);
        var shared = new SummonTask(SummonSide.LEFT, Cards.FromId(Token));
        var aliases = StateTaskList.Suspendable("era-proof/recipe-alias/v1", shared, shared);
        var pinned = EffectFrameRecipes.ResolveDefinition(aliases.RecipeKey, first.EraStage);
        var installed = EffectFrameRecipes.ResolveDefinition(aliases.RecipeKey, null);
        Check(ReferenceEquals(pinned[0], pinned[1]) && !ReferenceEquals(pinned[0], shared) &&
            ReferenceEquals(installed[0], shared), "stage registration pins shared steps and preserves legacy registration");

        Reject<NotSupportedException>(() => SuspendableTask.FromDefinitionKey("era-proof/absent", first.EraStage),
            "an unregistered recipe key");
        Reject<NotSupportedException>(() => SuspendableTask.FromDefinitionKey("generated/creation/v1/invalid", first.EraStage),
            "a malformed generated key");
        Check(first.EraStage.GameplayFingerprint == resolvedAgain.EraStage.GameplayFingerprint &&
            first.EraStage.GameplayFingerprint != second.EraStage.GameplayFingerprint &&
            first.EraStage.GameplayFingerprint != Version(1, "rules-1").EraStage.GameplayFingerprint,
            "a recipe can be reused when resolving the same stage version");
        Reject<InvalidOperationException>(() => VersionedBattlecry("era-proof/choice/v1", 9, AuthoredSummonSteps[0]),
            "a second registration of the same immutable recipe key");

        foreach (var (config, matching, mismatching, armor) in new[] { (first, resolvedAgain, second, 2), (second, second, first, 5) })
        foreach (var compose in new[] { true, false })
        {
            var game = Start(config);
            var owner = game.Player1;
            owner.ExtraBattlecry = true;
            owner.BaseMana = 10;
            var body = game.MatchCardById(Body);
            var component = game.MatchCardById(FarCard);
            var definition = compose ? GeneratedDefinitionRules.Creation(component, body) : component;
            var actor = Generic.DrawCard(owner, definition);
            Check(ReferenceEquals(actor.Card, definition) && (!compose || actor.Card[GameTag.MODULAR_ENTITY_PART_1] == component.AssetId),
                "the stage keeps both the direct and generated definitions");
            Check(game.Process(PlayCardTask.Any(owner, actor)), "play the composed stage version");
            byte[] snapshot = game.SaveSnapshot();
            AuthoredSummonSteps[armor == 2 ? 0 : 1].Side = SummonSide.DEFAULT;
            Reject<SerializationException>(() => Game.LoadSnapshot(snapshot, mismatching), "restore using another version's recipe");
            var restored = Game.LoadSnapshot(snapshot, matching);
            foreach (var branch in new[] { game, restored })
            {
                for (int activation = 1; activation <= 2; activation++)
                {
                    var decision = branch.GetPendingDecisions().Single();
                    var answer = new DecisionAnswer(decision.Id, decision.ControllerId, new[] { decision.Options[0].OptionId });
                    Check(branch.TryAnswer(answer, out var error) && branch.Player1.Hero.Armor == armor * activation,
                        "resume both activations of the selected recipe version: " + error);
                    Check(branch.Player1.BoardZone[0].Card.Id == Token &&
                        ((Minion)branch.IdEntityDic[actor.Id]).ZonePosition == activation,
                        "source task mutations cannot move staged recipe summons in live or restored play");
                }
            }
        }
        Console.WriteLine("PASS era stage effects: versioned recipes, staged generated components and suspended restore");
    }

    [GroupProof("era-stage-bindings")]
    internal static void Bindings()
    {
        const string malacrass = "TRL_318", fins = "TIME_706", escrow = "TIME_706e3";
        const string summonId = "ERA_PROOF_TOKEN", enchantmentId = "ERA_PROOF_BUFF";
        var token = Reissue(Cards.FromId(Token), summonId, 2_000_000_004);
        var enchant = Reissue(Cards.FromId("TIME_003e"), enchantmentId, 2_000_000_005);
        enchant.Power = Cards.FromId("TIME_003e").Power;
        var coin = Reissue(Cards.FromId("GAME_005"), "GAME_005", 2_000_000_006);
        coin.Power = Cards.FromId("GAME_005").Power;
        var fin = Cards.FromId(fins).CloneForStage(Cards.FromId(fins).Identity);
        fin.SetPrintedClass(CardClass.NEUTRAL);
        fin.SetPrintedCost(1);
        var definitions = Definitions(4).Where(card => card.Id != "GAME_005").ToArray();
        var body = definitions.Single(card => card.Id == Body);
        var summon = new SummonTask(SummonSide.DEFAULT, token, addToStack: true);
        body.Power = new Power { PowerTask = summon };
        var used = new[] { token, enchant, coin, fin, Cards.FromId(malacrass), Cards.FromId(escrow) };
        var spec = Spec(later: true, overrides: Overrides().Concat(new[] {
            new EraCardOverride(fins, EraCardPools.Deck),
            new EraCardOverride(malacrass, EraCardPools.Generation),
            new EraCardOverride(escrow, EraCardPools.Dependency),
            new EraCardOverride(summonId, EraCardPools.Dependency),
            new EraCardOverride(enchantmentId, EraCardPools.Dependency)
        }).ToArray());
        var stage = EraStageResolver.Resolve(spec, definitions.Concat(used));
        var config = Config(stage);
        config.Player1Deck[1] = stage.FindCard(fins);
        var game = Start(config);
        summon.RemoveFromStack = true;
        var preview = stage.FindCard(Body);
        ((SummonTask)preview.Power.PowerTask).RemoveFromStack = true;
        var another = Start(config);
        foreach (var match in new[] { game, another })
        {
            var owner = match.Player1;
            var canonical = match.MatchCardById(Body);
            Check(!((SummonTask)canonical.Power.PowerTask).RemoveFromStack &&
                !ReferenceEquals(canonical.Power.PowerTask, preview.Power.PowerTask) &&
                !ReferenceEquals(game.MatchCardById(Body).Power.PowerTask, another.MatchCardById(Body).Power.PowerTask),
                "source and preview mutation cannot change either match recipe");
            var filter = new OfflinePoolFilter(cardIds: new[] { Body });
            var pool = Cards.RandomPool(match);
            Check(pool.TryMinionsOfCost(canonical.Cost, out var bucket), "stage cost bucket exists");
            foreach (var exposed in new[] {
                OfflineCardPools.Candidates(match, CardClass.MAGE, filter, 0).Single(),
                OfflineCardPools.Pick(match, filter, CardClass.MAGE, 0),
                OfflineCardPools.SampleDistinct(match, filter, CardClass.MAGE, 0).Single(),
                pool.All.Single(card => card.Id == Body),
                pool.ClassAndNeutral(CardClass.MAGE).Single(card => card.Id == Body),
                pool.NonClass(CardClass.MAGE).Single(card => card.Id == Body),
                bucket.Single(card => card.Id == Body),
                pool.MinionsOfCost(canonical.Cost).Single(card => card.Id == Body)
            })
            {
                exposed.Tags[GameTag.MULTIPLE_CLASSES] = 1;
                ((SummonTask)exposed.Power.PowerTask).RemoveFromStack = true;
                Check(exposed.StageOwner == null, "pool views return detached definitions");
            }
            var classCard = pool.ClassOnly(CardClass.MAGE).First();
            var secret = pool.Secrets(CardClass.MAGE).First();
            classCard.Tags[GameTag.MULTIPLE_CLASSES] = 1;
            secret.Tags[GameTag.MULTIPLE_CLASSES] = 1;
            Check(canonical[GameTag.MULTIPLE_CLASSES] == 0 && match.EraStage.IsDeckLegal(Body, CardClass.MAGE) &&
                !((SummonTask)canonical.Power.PowerTask).RemoveFromStack &&
                classCard.StageOwner == null && secret.StageOwner == null,
                "public list, pick and cost views cannot edit a match definition or its recipe");
            Check(match.Player2.HandZone.Any(card => card.Card.AssetId == coin.AssetId) &&
                match.Player2.OpeningHand.Count == 4 && match.Player2.OpeningHand.All(card => card.Id != "GAME_005") &&
                owner.OpeningHand.Any(card => card.AssetId == body.AssetId),
                "generation-only Malacrass captures authored opening DBFs without the stage Coin");

            var finsCard = owner.HandZone.Single(card => card.Card.Id == fins);
            owner.BaseMana = 10;
            var generated = OfflineCardPools.Pick(match,
                new OfflinePoolFilter(cardIds: new[] { malacrass }), CardClass.MAGE, 0);
            var malacrassActor = Generic.DrawCard(owner, generated);
            int openingBodyCount = owner.HandZone.Count(card => card.Card.AssetId == body.AssetId);
            Check(match.Process(PlayCardTask.Any(owner, malacrassActor)) &&
                owner.HandZone.Count(card => card.Card.AssetId == body.AssetId) > openingBodyCount,
                "generation-only Malacrass plays and copies the staged opening");
            Check(match.Process(PlayCardTask.Any(owner, finsCard)) &&
                owner.HandZone.Any(card => card.Card.AssetId == body.AssetId), "Fins plays with the recorded stage opening hand");
            var bodyEntity = owner.HandZone.First(card => card.Card.Id == Body);
            var ctx = new EffectContext(match, owner.Id, bodyEntity.Id);
            var minion = (Minion)match.IdEntityDic[ctx.Summon(summonId)];
            int before = minion.AttackDamage;
            ctx.GiveBuff(minion.Id, enchantmentId, 2);
            ctx.AddPlayerEffect(enchantmentId);
            Check(minion.Card.AssetId == token.AssetId && minion.AttackDamage > before &&
                owner.AppliedEnchantments.Any(effect => effect.Card.AssetId == enchant.AssetId),
                "effects summon or apply stage-only token and enchantment definitions");
        }

        var beatrix = Cards.FromId(DeckbuildingRules.Beatrix).Clone();
        beatrix.SetPrintedClass(CardClass.NEUTRAL);
        var smallSpec = Spec(sets: new[] { SetOf(Body) }, overrides: Dependencies
            .Select(id => new EraCardOverride(id, EraCardPools.Dependency))
            .Append(new EraCardOverride(beatrix.Id, EraCardPools.Deck))
            .Append(new EraCardOverride(DatedCard, EraCardPools.Deck)).ToArray(),
            later: true);
        var bodyInstalled = Cards.FromId(Body);
        var small = EraStageResolver.Resolve(smallSpec, Dependencies.Select(Cards.FromId)
            .Concat(new[] { bodyInstalled, Cards.FromId(DatedCard), beatrix }));
        var fill = Config(stage);
        fill.EraStage = small;
        fill.DraftedDecks = true;
        fill.FillDecks = true;
        fill.FillDecksPredictably = true;
        fill.Player1Deck = Enumerable.Repeat(bodyInstalled, 29).ToList();
        fill.Player2Deck = fill.Player1Deck.ToList();
        var filled = Start(fill);
        Check(filled.Player1.DeckCards.Count == 30 && filled.Player1.DeckCards[^1].Id == DatedCard &&
            filled.Player1.DeckCards.All(card => card.Id != beatrix.Id), "fill uses only candidates with no missing sideboard choice");
        fill.Player1Deck[0] = beatrix;
        Reject<InvalidOperationException>(() => Start(fill), "manual submission missing the required sideboard");
        Console.WriteLine("PASS era stage bindings: opening hands, effect dependencies, recipe and pool isolation, sideboard-safe fill");
    }

    [GroupProof("era-stage-fins-opening")]
    internal static void FinsOpening()
    {
        const string fins = "TIME_706", escrow = "TIME_706e3";
        var definitions = Definitions(1);
        var withoutFins = Start(Config(EraStageResolver.Resolve(Spec(later: true), definitions)));
        Check(TurnQueueRules.StartingHand(withoutFins.Player1).Length == 0, "a stage without Fins keeps the opening gate closed");
        var fin = Cards.FromId(fins).Clone();
        fin.SetPrintedCost(1);
        foreach (var membership in new[] { EraCardPools.Dependency, EraCardPools.Past })
        {
            var stage = EraStageResolver.Resolve(Spec(later: true, overrides: Overrides().Concat(new[] {
                new EraCardOverride(fins, membership), new EraCardOverride(escrow, EraCardPools.Dependency)
            }).ToArray()), definitions.Append(fin).Append(Cards.FromId(escrow)));
            var config = Config(stage);
            config.Player1StartingHand = new[] { fins };
            var game = Start(config);
            foreach (var branch in new[] { game, Game.LoadSnapshot(game.SaveSnapshot(), config) })
            {
                var owner = branch.Player1;
                var opening = TurnQueueRules.StartingHand(owner);
                Check(!owner.DeckCards.Any(card => card.Id == fins) && opening.Any(card => card.Id == fins) &&
                    opening.Any(card => card.Id == Body), "starting-hand-only Fins records the opening");
                var actor = owner.HandZone.Single(card => card.Card.Id == fins);
                owner.BaseMana = 10;
                Check(branch.Process(PlayCardTask.Any(owner, actor)) &&
                    owner.HandZone.Select(card => card.Card.Id).SequenceEqual(opening.Select(card => card.Id)),
                    "starting-hand-only Fins restores the captured hand after play");
            }
        }
        Console.WriteLine("PASS era stage Fins opening: dependency and Past setup paths, snapshot-safe opening definitions");
    }

    [GroupProof("era-stage-compatibility")]
    internal static void Compatibility()
    {
        var defaultGame = OfflinePoolSnapshotProof.Fixture();
        var violet = ResolvedEraStage.VioletHold;
        Check(violet.Manifest.PolicyVersion == defaultGame.OfflinePools.PolicyVersion &&
            violet.GameplayFingerprint == defaultGame.OfflinePools.Hash &&
            violet.GenerationCardIds.SequenceEqual(defaultGame.OfflinePools.Standard.Select(member => member.CardId)) &&
            violet.PastCardIds.SequenceEqual(defaultGame.OfflinePools.Past.Select(member => member.CardId)),
            "explicit Violet Hold uses the exact default manifest, hash and generation order");
        var config = new GameConfig { EraStage = violet, RandomSeed = 71, StartPlayer = 1,
            FormatType = FormatType.FT_STANDARD,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR };
        var neutral = violet.DeckCardIds.Select(Cards.FromId).Where(card => card.Class == CardClass.NEUTRAL)
            .DistinctBy(card => card.Identity).Take(30).ToArray();
        config.Player1Deck = neutral.ToList();
        config.Player2Deck = neutral.ToList();
        var selected = Start(config);
        Check(Game.LoadSnapshot(selected.SaveSnapshot()).EraStage?.GameplayFingerprint == violet.GameplayFingerprint,
            "explicit Violet Hold is retained in snapshots");
        Check(selected.EraStage?.GameplayFingerprint == violet.GameplayFingerprint && Pool(selected).SequenceEqual(Pool(defaultGame)),
            "explicit Violet Hold offers the same generation candidates");
        config.FormatType = FormatType.FT_WILD;
        Reject<InvalidOperationException>(() => Start(config), "Violet Hold selected for a Wild match");
        config.EraStage = null;
        config.PoolFormat = GenerationFormat.Wild;
        var wild = Start(config);
        Check(wild.EraStage == null && ReferenceEquals(wild.OfflinePools, defaultGame.OfflinePools) &&
            Cards.RandomPool(wild).Format == GenerationFormat.Wild, "ordinary Wild retains its existing generation policy");
        config.LegacyPoolReplay = true;
        var legacy = Start(config);
        Check(legacy.EraStage == null && Cards.RandomPool(legacy).Legacy, "legacy replay still selects the frozen pools");
        Reject<InvalidOperationException>(() => Pool(legacy), "offline random primitive in a legacy replay");
        Console.WriteLine("PASS era stage compatibility: explicit Violet Hold parity, ordinary Wild, and frozen replay defaults");
    }
}
