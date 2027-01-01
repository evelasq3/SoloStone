using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class HistoryScenes
{
    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static Game NewGame(CardClass hero = CardClass.ROGUE, int seed = 1)
    {
        var game = new Game(new GameConfig { RandomSeed = seed, EnableCorpses = hero == CardClass.DEATHKNIGHT, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = hero, Player2HeroClass = CardClass.ROGUE, History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray()) { owner.HandZone.Remove(opening); owner.SetasideZone.Add(opening); }
            owner.BaseMana = 10;
        }
        return game;
    }

    internal static IPlayable Add(Controller player, string id) => Generic.DrawCard(player, Cards.FromId(id));
    internal static Minion Summon(Controller player, string id)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id));
        Generic.SummonBlock(player.Game, minion, -1, null);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }
    internal static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }
    internal static void End(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");
    internal static IPlayable Play(Game game, Controller player, string id, ICharacter target = null)
    {
        var source = Add(player, id);
        PlayEntity(game, player, source, target);
        return source;
    }
    internal static void PlayEntity(Game game, Controller player, IPlayable source, ICharacter target = null)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = source.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + source.Card.Id);
        Check(game.Process(task), "legal play rejected: " + source.Card.Id);
        Check(player.UsedMana == cost, source.Card.Id + " current cost paid");
    }
}
