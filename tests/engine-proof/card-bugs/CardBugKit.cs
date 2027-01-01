using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CardBugKit
{
    internal const string Vanilla = "CS2_182";
    internal const string Wisp = "CS2_231";

    internal static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    internal static void Same<T>(T expected, T actual, string message) =>
        Require(EqualityComparer<T>.Default.Equals(expected, actual), message + ": expected " + expected + ", got " + actual);

    internal static Game NewGame(bool history = true, CardClass own = CardClass.MAGE, CardClass enemy = CardClass.MAGE,
        IEnumerable<string> deck = null, int seed = 1)
    {
        var filler = Enumerable.Repeat(Cards.FromId(Vanilla), 30).ToList();
        var g = new Game(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = history,
            Logging = false, Player1HeroClass = own, Player2HeroClass = enemy,
            Player1Deck = deck?.Select(id => Cards.FromId(id)).ToList() ?? filler, Player2Deck = filler });
        g.StartGame();
        foreach (var c in new[] { g.Player1, g.Player2 })
        {
            foreach (var card in c.HandZone.ToArray()) c.HandZone.Remove(card);
            c.BaseMana = 10; c.UsedMana = 0;
        }
        return g;
    }

    internal static IPlayable Add(Controller c, string id) => Generic.DrawCard(c, Cards.FromId(id));

    internal static Minion Summon(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, minion, -1, null);
        c.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    internal static void End(Game g)
    {
        Require(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end turn accepted");
        g.CurrentPlayer.BaseMana = 10; g.CurrentPlayer.UsedMana = 0;
    }

    internal static IEnumerable<PlayerTask> PlaysOf(IPlayable card) =>
        card.Controller.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);

    internal static void PlayCard(IPlayable card, ICharacter target = null, int choice = 0)
    {
        var c = card.Controller;
        c.BaseMana = 10; c.UsedMana = 0; c.TemporaryMana = 0;
        var task = PlaysOf(card).FirstOrDefault(t => t.Target?.Id == target?.Id && (choice == 0 || t.ChooseOne == choice));
        Require(task != null, card.Card.Name + ": no legal play" + (target == null ? " without a target" : " on " + target.Card.Name));
        Require(c.Game.Process(task), card.Card.Name + ": play accepted");
    }

    internal static IPlayable Play(Controller c, string id, ICharacter target = null, int choice = 0)
    {
        var card = Add(c, id);
        PlayCard(card, target, choice);
        return card;
    }
}
