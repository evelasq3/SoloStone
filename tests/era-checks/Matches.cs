using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class Matches
{
    internal static void Play(CampaignFormat format, FormatType mode, int seed, Action<string> report)
    {
        var random = new Random(seed);
        var decks = format.OpponentsFor(mode);
        var first = decks[random.Next(decks.Count)];
        var second = decks[random.Next(decks.Count)];
        var game = new Game(new GameConfig {
            Player1HeroClass = first.Class, Player2HeroClass = second.Class,
            Player1HeroCard = Cards.HeroCard(first.Class), Player2HeroCard = Cards.HeroCard(second.Class),
            Player1Deck = first.MainCardIds().Select(Cards.FromId).ToList(),
            Player2Deck = second.MainCardIds().Select(Cards.FromId).ToList(),
            Player1Sideboards = first.SideboardMap(), Player2Sideboards = second.SideboardMap(),
            FormatType = FormatType.FT_WILD, RandomSeed = seed, StartPlayer = 1, Shuffle = true,
            PoolFormat = mode == FormatType.FT_WILD ? GenerationFormat.Wild : GenerationFormat.Standard,
            SkipMulligan = false, History = true, EnableCorpses = true
        });
        var sampled = new HashSet<string>();
        var lists = new List<(PoolScope scope, IReadOnlyList<Card> cards)>();
        OfflineCardPools.CandidatesRead = (scope, cards) => lists.Add((scope, cards));
        int step = 0;
        OfflineCardPools.Sampled = (scope, card) =>
        {
            sampled.Add(card.Id);
            bool legal = scope == PoolScope.Past
                ? game.OfflinePools.Past.Any(m => m.CardId == card.Id)
                : format.IsPrintingLegal(card.Id, mode);
            if (!legal) report($"step={step} sampled {card.Id} scope={scope}");
        };
        try
        {
            var seen = game.IdEntityDic.Select(pair => (pair.Key, pair.Value.Card.Id)).ToHashSet();
            var existing = new HashSet<string>();
            var fixedSummons = new HashSet<(int creator, string card)>();
            void RememberEntities()
            {
                fixedSummons.Clear();
                foreach (var minion in game.Player1.BoardZone.Concat(game.Player2.BoardZone))
                {
                    void Record(Card source)
                    {
                        if (source.Power?.DeathrattleTask is SummonTask { Card: { } summon })
                            fixedSummons.Add((minion.Id, summon.Id));
                    }
                    Record(minion.Card);
                    if (minion.AppliedEnchantments != null)
                        foreach (var enchantment in minion.AppliedEnchantments) Record(enchantment.Card);
                }
                existing.Clear();
                foreach (var pair in game.IdEntityDic)
                    if (pair.Value.Card.Collectible) existing.Add(pair.Value.Card.Id);
            }
            RememberEntities();
            long draws = game.RandomDraws;
            game.StartGame();
            for (;;)
            {
                foreach (var pair in game.IdEntityDic)
                {
                    var card = pair.Value.Card;
                    if (!card.Collectible || !seen.Add((pair.Key, card.Id)) || sampled.Contains(card.Id)
                        || game.RandomDraws == draws || format.IsPrintingLegal(card.Id, mode)) continue;
                    if (pair.Value[DiscoverRealRules.BoundEntity] != 0 || PayloadRules.IsStored(pair.Value)) continue;
                    bool candidate = lists.Any(list => list.scope != PoolScope.Past && list.cards.Contains(card));
                    if (!candidate && (existing.Contains(card.Id) ||
                        lists.Any(list => list.scope == PoolScope.Past && list.cards.Contains(card)))) continue;
                    var creator = Creator(game, pair.Value);
                    if (creator != null && fixedSummons.Contains((creator.Id, card.Id))) continue;
                    if (creator?.Card.Text?.Replace('_', ' ').ReplaceLineEndings(" ").Contains(card.Name) == true) continue;
                    report($"step={step} generated {card.Id} entity={pair.Key} creator={creator?.Card.Id}");
                }
                RememberEntities();
                sampled.Clear();
                lists.Clear();
                draws = game.RandomDraws;
                Validate(game);
                if (game.State == State.COMPLETE) return;
                if (game.Turn > 200 || ++step > 20000)
                    throw new InvalidOperationException($"unfinished turn={game.Turn} step={step}");
                var task = Move(game, random);
                if (!Apply(game, task)) throw new InvalidOperationException($"rejected step={step} {task}");
            }
        }
        finally
        {
            OfflineCardPools.Sampled = null;
            OfflineCardPools.CandidatesRead = null;
        }
    }

    static IPlayable Creator(Game game, IPlayable entity)
    {
        int id = entity[GameTag.DISPLAYED_CREATOR];
        if (id == 0) id = entity[GameTag.CREATOR];
        return id > 0 && game.IdEntityDic.TryGetValue(id, out var creator) ? creator : null;
    }

    static void Validate(Game game)
    {
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            if (player.HandZone.Count > player.HandZone.Capacity || player.BoardZone.SlotCount > Game.MAX_MINIONS_ON_BOARD)
                throw new InvalidOperationException($"zone capacity exceeded player={player.Id}");
            foreach (var card in player.HandZone.Concat(player.DeckZone).Concat(player.BoardZone))
                if (card.Controller != player || !game.IdEntityDic.TryGetValue(card.Id, out var entity) || card != entity)
                    throw new InvalidOperationException($"inconsistent entity {card.Id} {card.Card.Id}");
        }
    }

    static PlayerTask Move(Game game, Random random)
    {
        foreach (var player in new[] { game.Player2, game.Player1 })
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
                return ChooseTask.Mulligan(player, player.Choice.Choices.Where(_ => random.Next(2) == 1).ToList());
        if (game.CurrentPlayer.Choice == null && game.CurrentOpponent.Choice != null)
        {
            var choices = game.CurrentOpponent.Choice.Choices;
            return ChooseTask.Pick(game.CurrentOpponent, choices[random.Next(choices.Count)]);
        }
        var legal = game.CurrentPlayer.Options();
        if (legal.Count == 0) throw new InvalidOperationException($"no legal moves turn={game.Turn}");
        return legal[random.Next(legal.Count)];
    }

    static bool Apply(Game game, PlayerTask task)
    {
        if (game.Resolution.HasSuspendedEffect)
        {
            var view = game.GetPendingDecisions().Single();
            return task is ChooseTask choice && game.TryAnswer(new DecisionAnswer(view.Id, task.Controller.Id, choice.Choices), out _);
        }
        bool accepted = game.Process(task);
        if (game.Step == Step.BEGIN_MULLIGAN && game.Player1.MulliganState == Mulligan.DONE
            && game.Player2.MulliganState == Mulligan.DONE) game.MainBegin();
        return accepted;
    }
}
