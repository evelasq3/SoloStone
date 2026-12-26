using System.Text.Json;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class WildNathriaLowRiskProof
{
    private static readonly string[] CollectibleIds =
    {
        "REV_307", "REV_308", "REV_351", "REV_505", "REV_845"
    };

    private static readonly string[] RelatedIds =
    {
        "REV_336t2", "REV_351e"
    };

    internal static void Run()
    {
        AdmissionAndMetadata();
        NaturalCauses();
        MazeGuide();
        RoostingGargoyle();
        VolatileSkeleton();
        ColdCase();
        Console.WriteLine("PASS Wild Castle Nathria low-risk batch: 5 collectible cards");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "WildNathriaLowRisk: " + message);

    private static void AdmissionAndMetadata()
    {
        var standard = new HashSet<string>(StandardSets.CollectibleIds, StringComparer.Ordinal);
        OfflinePoolPolicy policy = OfflinePoolPolicy.Load();
        foreach (string id in CollectibleIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, id + " is implemented and collectible");
            Check(card.AssetId == FactsDbf(id), id + " asset identity");
            Check(card.ExcludeFromLegacyRandomPools, id + " is excluded from legacy random pools");
            Check(!standard.Contains(id), id + " is not in StandardSets");
            Check(!policy.IsStandard(card) && policy.AllowsCard(card), id + " is outside the active Standard meta");
            Check(EffectModules.ByDbfId.ContainsKey(card.AssetId), id + " has an effect module");
        }

        foreach (string id in RelatedIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented && !card.Collectible, id + " related definition is implemented");
            Check(EffectModules.ByDbfId.ContainsKey(card.AssetId), id + " related definition is registered");
        }

        VerifyFacts();

        var naturalCauses = Cards.FromId("REV_307");
        Check(naturalCauses.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
                && !naturalCauses.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE),
            "Natural Causes requires a target");
        var roostingGargoyle = Cards.FromId("REV_351");
        Check(roostingGargoyle.PlayRequirements.GetValueOrDefault(PlayReq.REQ_TARGET_IF_AVAILABLE, -1) == 0
                && roostingGargoyle.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET)
                && roostingGargoyle.PlayRequirements.GetValueOrDefault(PlayReq.REQ_TARGET_WITH_RACE) == (int)Race.BEAST,
            "Roosting Gargoyle targets only a friendly Beast when one is available");
        foreach (string id in new[] { "REV_308", "REV_505", "REV_845" })
            Check(Cards.FromId(id).PlayRequirements.Count == 0, id + " has no target requirement");

        Check(CardClassRules.IsAllowedInDeck(Cards.FromId("REV_307"), CardClass.DRUID)
                && !CardClassRules.IsAllowedInDeck(Cards.FromId("REV_307"), CardClass.MAGE),
            "Natural Causes is a Druid deck card");
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId("REV_505"), CardClass.MAGE)
                && !CardClassRules.IsAllowedInDeck(Cards.FromId("REV_505"), CardClass.WARRIOR),
            "Cold Case is a Mage deck card");
        Check(new[] { "REV_308", "REV_351", "REV_845" }.All(id =>
                CardClassRules.IsAllowedInDeck(Cards.FromId(id), CardClass.MAGE)
                && CardClassRules.IsAllowedInDeck(Cards.FromId(id), CardClass.WARRIOR)
                && CardClassRules.IsAllowedInDeck(Cards.FromId(id), CardClass.ROGUE)),
            "the three minion cards are Neutral deck cards");

        Check(Cards.FromId("REV_351e").Power?.Enchant != null, "Invigorated carries its Attack enchantment");
        Check(Cards.FromId("REV_845").Power?.DeathrattleTask != null, "Volatile Skeleton carries its Deathrattle");
        Check(Cards.FromId("REV_505").Power?.PowerTask != null, "Cold Case carries its spell task");
    }

    private static void NaturalCauses()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            int actualSeat = seat;
            ForSeat(CardClass.DRUID, 10 + seat, (game, owner, opponent) =>
            {
                var victim = Core2026Proof.Summon(opponent, "CS2_182");
                int before = victim.Damage;
                Core2026Proof.Play(game, owner, "REV_307", victim);
                Check(victim.Damage - before == 2, "Natural Causes deals 2 to the chosen character");
                Minion treant = owner.BoardZone.Single(minion => minion.Card.Id == "REV_336t2");
                Check(treant.Controller == owner && treant.Cost == 1 && treant.AttackDamage == 2 && treant.Health == 2,
                    "Natural Causes summons the exact 2/2 Treant token");
                Check(!owner.BoardZone.Any(minion => minion.Card.Id == "EX1_tk9"),
                    "Natural Causes does not substitute the old Classic Treant");
            }, actualSeat);

            ForSeat(CardClass.DRUID, 20 + seat, (game, owner, opponent) =>
            {
                Core2026Proof.Summon(owner, "EX1_012");
                int before = opponent.Hero.Damage;
                Core2026Proof.Play(game, owner, "REV_307", opponent.Hero);
                Check(opponent.Hero.Damage - before == 3, "Natural Causes damage receives Spell Damage +1");
                Check(owner.BoardZone.Any(minion => minion.Card.Id == "REV_336t2"),
                    "Spell Damage does not alter the Treant");
            }, actualSeat);

            ForSeat(CardClass.DRUID, 30 + seat, (game, owner, opponent) =>
            {
                for (int i = 0; i < 7; i++) Core2026Proof.Summon(owner, "CS2_182");
                int before = opponent.Hero.Damage;
                Core2026Proof.Play(game, owner, "REV_307", opponent.Hero);
                Check(opponent.Hero.Damage - before == 2, "Natural Causes still damages on a full board");
                Check(owner.BoardZone.Count == 7 && !owner.BoardZone.Any(minion => minion.Card.Id == "REV_336t2"),
                    "Natural Causes cannot summon over a full board");
                VerifyStable(game, "Natural Causes full board seat " + actualSeat);
            }, actualSeat);
        }

        Game targetGame = NewGame(0, CardClass.DRUID, 41);
        Controller targetOwner = targetGame.Player1;
        IPlayable needsTarget = Core2026Proof.Add(targetOwner, "REV_307");
        PlayCardTask[] targetTasks = targetOwner.Options()
            .OfType<PlayCardTask>().Where(task => task.Source?.Id == needsTarget.Id).ToArray();
        Check(targetTasks.Length > 0 && targetTasks.All(task => task.Target != null)
                && targetTasks.Any(task => task.Target?.Id == targetOwner.Opponent.Hero.Id),
            "Natural Causes offers only targeted plays and can target a hero");
        Check(!targetGame.Process(PlayCardTask.Any(targetOwner, needsTarget)),
            "Natural Causes rejects a targetless play");

    }

    private static void MazeGuide()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            int actualSeat = seat;
            ForSeat(CardClass.WARRIOR, 50 + seat, (game, owner, _) =>
            {
                Core2026Proof.Play(game, owner, "REV_308");
                Check(owner.BoardZone.Count == 2, "Maze Guide plus its summoned minion occupy two slots");
                Check(owner.BoardZone.Count(minion => minion.Card.Id == "REV_308") == 1,
                    "Maze Guide appears once");
                Minion summoned = owner.BoardZone.Single(minion => minion.Card.Id != "REV_308");
                Check(summoned.Controller == owner && summoned.Cost == 2 && summoned.Card.Type == CardType.MINION
                        && summoned.Card.Implemented, "Maze Guide summons an implemented 2-Cost minion");
                VerifyStable(game, "Maze Guide seat " + actualSeat);
            }, actualSeat);

            ForSeat(CardClass.WARRIOR, 60 + seat, (game, owner, _) =>
            {
                for (int i = 0; i < 6; i++) Core2026Proof.Summon(owner, "CS2_182");
                Core2026Proof.Play(game, owner, "REV_308");
                Check(owner.BoardZone.Count == 7 && owner.BoardZone.Count(minion => minion.Card.Id == "REV_308") == 1,
                    "Maze Guide still plays when its Battlecry has no board space");
                VerifyStable(game, "Maze Guide full board seat " + actualSeat);
            }, actualSeat);
        }
    }

    private static void RoostingGargoyle()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            int actualSeat = seat;
            ForSeat(CardClass.WARRIOR, 70 + seat, (game, owner, _) =>
            {
                Minion beast = Core2026Proof.Summon(owner, "CS2_172");
                int before = beast.AttackDamage;
                Core2026Proof.Play(game, owner, "REV_351", beast);
                Check(beast.AttackDamage - before == 2, "Roosting Gargoyle gives the chosen Beast +2 Attack");
                Core2026Proof.Play(game, owner, "REV_351", beast);
                Check(beast.AttackDamage - before == 4, "repeated Battlecries stack +2 Attack");
                VerifyStable(game, "Roosting Gargoyle seat " + actualSeat);
            }, actualSeat);

            int actualNoBeastSeat = seat;
            ForSeat(CardClass.WARRIOR, 80 + seat, (game, owner, opponent) =>
            {
                Minion friendlyNonBeast = Core2026Proof.Summon(owner, "CS2_182");
                Minion enemyBeast = Core2026Proof.Summon(opponent, "CS2_172");
                int friendlyAttack = friendlyNonBeast.AttackDamage;
                int enemyAttack = enemyBeast.AttackDamage;
                IPlayable gargoyle = Core2026Proof.Add(owner, "REV_351");
                PlayCardTask[] plays = owner.Options().OfType<PlayCardTask>()
                    .Where(task => task.Source?.Id == gargoyle.Id).ToArray();
                Check(plays.Any(task => task.Target == null), "Roosting Gargoyle is playable with no friendly Beast");
                Check(plays.All(task => task.Target == null),
                    "enemy and non-Beast characters are not legal Roosting Gargoyle targets");
                Check(!game.Process(PlayCardTask.Any(owner, gargoyle, enemyBeast)),
                    "Roosting Gargoyle rejects an enemy Beast target");
                Core2026Proof.PlayEntity(game, owner, gargoyle);
                Check(friendlyNonBeast.AttackDamage == friendlyAttack && enemyBeast.AttackDamage == enemyAttack,
                    "targetless Roosting Gargoyle changes no board Attack");
                VerifyStable(game, "Roosting Gargoyle no-target seat " + actualNoBeastSeat);
            }, actualNoBeastSeat);

            int actualTargetSeat = seat;
            ForSeat(CardClass.WARRIOR, 90 + seat, (game, owner, opponent) =>
            {
                Minion friendlyBeast = Core2026Proof.Summon(owner, "CS2_172");
                Minion nonBeast = Core2026Proof.Summon(owner, "CS2_182");
                Minion enemyBeast = Core2026Proof.Summon(opponent, "CS2_172");
                IPlayable gargoyle = Core2026Proof.Add(owner, "REV_351");
                PlayCardTask[] plays = owner.Options().OfType<PlayCardTask>()
                    .Where(task => task.Source?.Id == gargoyle.Id).ToArray();
                Check(plays.Length > 0 && plays.All(task => task.Target?.Id == friendlyBeast.Id),
                    "a friendly Beast forces every legal Roosting Gargoyle play to target that Beast");
                Check(plays.All(task => task.Target?.Id != nonBeast.Id && task.Target?.Id != enemyBeast.Id),
                    "Roosting Gargoyle excludes friendly non-Beasts and enemy Beasts");
            }, actualTargetSeat);
        }

        Game wrongTargetGame = NewGame(0, CardClass.WARRIOR, 101);
        Minion enemy = Core2026Proof.Summon(wrongTargetGame.Player2, "CS2_172");
        IPlayable gargoyle = Core2026Proof.Add(wrongTargetGame.Player1, "REV_351");
        Check(!wrongTargetGame.Process(PlayCardTask.Any(wrongTargetGame.Player1, gargoyle, enemy)),
            "Roosting Gargoyle cannot target an enemy Beast");
    }

    private static void VolatileSkeleton()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            int actualSeat = seat;
            ForSeat(CardClass.MAGE, 110 + seat, (game, owner, opponent) =>
            {
                Minion skeleton = Core2026Proof.Summon(owner, "REV_845");
                int before = opponent.Hero.Damage;
                Core2026Proof.Play(game, owner, "CS2_029", skeleton);
                Check(skeleton.Zone == owner.GraveyardZone && opponent.Hero.Damage - before == 2,
                    "Volatile Skeleton deals 2 to the enemy hero when no enemy minion exists");
                VerifyStable(game, "Volatile Skeleton hero-only seat " + actualSeat);
            }, actualSeat);

            int actualSpellPowerSeat = seat;
            ForSeat(CardClass.MAGE, 120 + seat, (game, owner, opponent) =>
            {
                Core2026Proof.Summon(owner, "EX1_012");
                Minion skeleton = Core2026Proof.Summon(owner, "REV_845");
                int before = opponent.Hero.Damage;
                Core2026Proof.Play(game, owner, "CS2_029", skeleton);
                Check(opponent.Hero.Damage - before == 2,
                    "Spell Damage does not increase Volatile Skeleton's Deathrattle");
                VerifyStable(game, "Volatile Skeleton Spell Damage seat " + actualSpellPowerSeat);
            }, actualSpellPowerSeat);
        }

        bool sawHero = false;
        bool sawMinion = false;
        for (int seed = 131; seed < 151 && (!sawHero || !sawMinion); seed++)
        {
            Game game = NewGame(0, CardClass.MAGE, seed);
            Controller owner = game.Player1;
            Controller opponent = game.Player2;
            Minion enemyMinion = Core2026Proof.Summon(opponent, "CS2_182");
            Minion skeleton = Core2026Proof.Summon(owner, "REV_845");
            int heroBefore = opponent.Hero.Damage;
            int minionBefore = enemyMinion.Damage;
            Core2026Proof.Play(game, owner, "CS2_029", skeleton);
            int heroDelta = opponent.Hero.Damage - heroBefore;
            int minionDelta = enemyMinion.Damage - minionBefore;
            Check(heroDelta + minionDelta == 2 && (heroDelta == 2 ^ minionDelta == 2),
                "Volatile Skeleton chooses exactly one random enemy and deals exactly 2");
            sawHero |= heroDelta == 2;
            sawMinion |= minionDelta == 2;
            VerifyStable(game, "Volatile Skeleton random target seed " + seed);
        }
        Check(sawHero && sawMinion, "Volatile Skeleton's random-enemy pool reaches heroes and minions");
    }

    private static void ColdCase()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            int actualSeat = seat;
            ForSeat(CardClass.MAGE, 170 + seat, (game, owner, opponent) =>
            {
                int armorBefore = owner.Hero.Armor;
                Core2026Proof.Play(game, owner, "REV_505");
                Minion[] skeletons = owner.BoardZone.Where(minion => minion.Card.Id == "REV_845").ToArray();
                Check(skeletons.Length == 2 && skeletons.Select(minion => minion.Id).Distinct().Count() == 2,
                    "Cold Case summons two distinct Volatile Skeletons");
                Check(skeletons.All(minion => minion.Controller == owner && minion.AttackDamage == 2 && minion.Health == 2),
                    "Cold Case summons exact 2/2 Volatile Skeletons");
                Check(owner.Hero.Armor - armorBefore == 4, "Cold Case gains 4 Armor");

                int beforeHeroDamage = opponent.Hero.Damage;
                Core2026Proof.Play(game, owner, "CS2_029", skeletons[0]);
                Check(opponent.Hero.Damage - beforeHeroDamage == 2, "the first summoned Skeleton explodes for 2");
                Core2026Proof.Play(game, owner, "CS2_029", skeletons[1]);
                Check(opponent.Hero.Damage - beforeHeroDamage == 4,
                    "both Cold Case summons retain their Deathrattles");
                VerifyStable(game, "Cold Case deathrattles seat " + actualSeat);
            }, actualSeat);

            ForSeat(CardClass.MAGE, 180 + seat, (game, owner, _) =>
            {
                for (int i = 0; i < 6; i++) Core2026Proof.Summon(owner, "CS2_182");
                int armorBefore = owner.Hero.Armor;
                Core2026Proof.Play(game, owner, "REV_505");
                Check(owner.BoardZone.Count == 7 && owner.BoardZone.Count(minion => minion.Card.Id == "REV_845") == 1,
                    "Cold Case summons only what fits in one free slot");
                Check(owner.Hero.Armor - armorBefore == 4,
                    "Cold Case still gains Armor after the second summon is cut off");
                VerifyStable(game, "Cold Case one-slot seat " + actualSeat);
            }, actualSeat);

            ForSeat(CardClass.MAGE, 190 + seat, (game, owner, _) =>
            {
                for (int i = 0; i < 7; i++) Core2026Proof.Summon(owner, "CS2_182");
                int armorBefore = owner.Hero.Armor;
                Core2026Proof.Play(game, owner, "REV_505");
                Check(owner.BoardZone.Count == 7 && !owner.BoardZone.Any(minion => minion.Card.Id == "REV_845"),
                    "Cold Case summons nothing on a full board");
                Check(owner.Hero.Armor - armorBefore == 4, "Cold Case still gains Armor on a full board");
                VerifyStable(game, "Cold Case full board seat " + actualSeat);
            }, actualSeat);
        }

    }

    private static void VerifyFacts()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText("facts/violet-hold-2026-09.json"));
        var rows = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonElement row in document.RootElement.GetProperty("cards").EnumerateArray())
            rows[row.GetProperty("id").GetString()!] = row.Clone();
        foreach (JsonElement row in document.RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray())
            rows[row.GetProperty("id").GetString()!] = row.Clone();

        foreach (string id in CollectibleIds.Concat(RelatedIds))
        {
            Check(rows.TryGetValue(id, out JsonElement row), id + " exists in the pinned facts");
            Card card = Cards.FromId(id);
            Dictionary<int, int> tags = row.GetProperty("tags").EnumerateArray()
                .ToDictionary(pair => pair[0].GetInt32(), pair => pair[1].GetInt32());
            Check(card.AssetId == row.GetProperty("dbf").GetInt32(), id + " facts dbfId");
            Check(card.Name == row.GetProperty("name").GetString(), id + " facts name");
            Check(card.Cost == tags.GetValueOrDefault((int)GameTag.COST)
                    && card.ATK == tags.GetValueOrDefault((int)GameTag.ATK)
                    && card.Health == tags.GetValueOrDefault((int)GameTag.HEALTH),
                id + " facts cost and stats");
            Check((int)card.Type == tags[(int)GameTag.CARDTYPE]
                    && (int)card.Class == tags[(int)GameTag.CLASS]
                    && (int)card.Set == tags[(int)GameTag.CARD_SET]
                    && card.Collectible == (tags.GetValueOrDefault((int)GameTag.COLLECTIBLE) == 1),
                id + " facts type, class, set and collectibility");
            if (row.TryGetProperty("text", out JsonElement text))
            {
                string printed = text.GetString()!;
                Check(card.Text == printed || card.Text == printed + " @spelldmg", id + " facts rules text");
            }
        }
    }

    private static int FactsDbf(string id)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText("facts/violet-hold-2026-09.json"));
        foreach (JsonElement row in document.RootElement.GetProperty("cards").EnumerateArray())
            if (row.GetProperty("id").GetString() == id) return row.GetProperty("dbf").GetInt32();
        foreach (JsonElement row in document.RootElement.GetProperty("overlay").GetProperty("cards").EnumerateArray())
            if (row.GetProperty("id").GetString() == id) return row.GetProperty("dbf").GetInt32();
        throw new Exception("pinned facts missing " + id);
    }

    private static void ForSeat(CardClass ownerClass, int seed,
        Action<Game, Controller, Controller> scenario, int seat)
    {
        Game game = NewGame(seat, ownerClass, seed);
        Controller owner = seat == 0 ? game.Player1 : game.Player2;
        Controller opponent = owner.Opponent;
        scenario(game, owner, opponent);
        VerifyStable(game, ownerClass + " seat " + seat + " seed " + seed);
    }

    private static Game NewGame(int seat, CardClass ownerClass, int seed)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = seat == 0 ? ownerClass : CardClass.WARRIOR,
            Player2HeroClass = seat == 0 ? CardClass.WARRIOR : ownerClass,
            Player1Deck = deck.ToList(),
            Player2Deck = deck.ToList()
        });
        game.StartGame();
        foreach (Controller player in new[] { game.Player1, game.Player2 })
        {
            EmptyHand(player);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        if (seat == 1)
        {
            Core2026Proof.End(game);
            foreach (Controller player in new[] { game.Player1, game.Player2 })
            {
                EmptyHand(player);
                player.BaseMana = 10;
                player.UsedMana = 0;
                player.TemporaryMana = 0;
            }
        }
        Controller current = seat == 0 ? game.Player1 : game.Player2;
        Check(game.CurrentPlayer == current, "seat " + seat + " owns the turn");
        return game;
    }

    private static void EmptyHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray())
        {
            player.HandZone.Remove(card);
            player.SetasideZone.Add(card);
        }
    }

    private static void VerifyStable(Game game, string context)
    {
        string expected = Canonical.State(game);
        Check(expected == Canonical.State(game.CloneExact(history: true)), context + " exact clone");
        Check(expected == Canonical.State(Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)),
            context + " snapshot");
    }
}
