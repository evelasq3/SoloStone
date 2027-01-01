using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class HiddenSecretViewProof
{
    [GroupProof("card-bug-hidden-secret-view")]
    internal static void Run()
    {
        Twins("in play", (g, p) => { });
        Twins("that Mad Scientist put into play", (g, p) => { }, viaDeck: true);
        Twins("in a Soldier of Cannonmaster Smythe", (g, p) =>
        {
            Play(p, "BAR_879");
            Same(1, p.BoardZone.Count(m => m.Card.Id == "BAR_879t"), "Soldiers");
        });
        Twins("back from a dead Soldier", (g, p) =>
        {
            Play(p, "BAR_879");
            Kill(p.BoardZone.Single(m => m.Card.Id == "BAR_879t"));
            Same(1, p.SecretZone.Count, "Secrets in play");
        });
        foreach (bool countered in new[] { false, true })
            Case("a Secret that was " + (countered ? "countered is not public" : "destroyed by Flare is public"), (g, p) =>
            {
                Play(p, countered ? "EX1_287" : "EX1_130");
                IPlayable secret = countered ? null : p.SecretZone.Single();
                End(g);
                if (countered) secret = Play(p.Opponent, "EX1_130");
                else Play(p.Opponent, "EX1_544");
                Same(0, secret.Controller.SecretZone.Count, "Secrets in play");
                Same(!countered, SecretRules.IsPublic(secret), "seen by both players");
            }, countered ? CardClass.MAGE : CardClass.PALADIN, countered ? CardClass.PALADIN : CardClass.HUNTER);
        foreach (string from in new[] { "the hand", "the deck", "a dead Soldier" })
            Case("a Secret from " + from + " is public once Flare destroyed it", (g, p) =>
            {
                Cast(g, "EX1_130", viaDeck: from == "the deck");
                if (from == "a dead Soldier")
                {
                    Play(p, "BAR_879");
                    Kill(p.BoardZone.Single(m => m.Card.Id == "BAR_879t"));
                }
                int id = p.SecretZone.Single().Id;
                End(g);
                Play(p.Opponent, "EX1_544");
                Same(0, p.SecretZone.Count, "Secrets in play");
                foreach (var options in new[] { null, new FairOptions(), Golden })
                {
                    var view = HistoryFairOriginProof.FairGame(FairBotState.Create(g, p.Opponent.PlayerId, 17, DeckStyle.Tempo, options));
                    Require(view.Player1.GraveyardZone.Any(c => c.Card.Id == "EX1_130"), "the Secret in the graveyard");
                    if (from != "the hand") continue;
                    Same("EX1_130", view.Player1.PlayHistory.First().SourceCard.Id, "record of the play");
                    if (g.History) Require(view.HistoryFacts.Query.Plays().Single(f => f.EntityId == id).DefinitionKnown, "history of the play");
                }
            }, CardClass.PALADIN, CardClass.HUNTER);
        Case("a player still knows the Secret it stole", (g, p) =>
        {
            Play(p, "EX1_130");
            End(g);
            Play(p.Opponent, "GVG_074");
            int id = p.Opponent.SecretZone.Single().Id;
            var view = HistoryFairOriginProof.FairGame(FairBotState.Create(g, p.Opponent.PlayerId, 17, DeckStyle.Tempo, Golden));
            Same("EX1_130", view.IdEntityDic[id].Card.Id, "stolen Secret");
            Same("EX1_130", view.Player1.PlayHistory.Single(h => h.SourceId == id).SourceCard.Id, "record of the play");
            if (g.History) Require(view.HistoryFacts.Query.Plays().Single(f => f.EntityId == id).DefinitionKnown, "history of the play");
        }, CardClass.PALADIN, CardClass.PRIEST);
    }

    private static readonly FairOptions Golden = new FairOptions { TrackOwnDeck = true, MaterializeOwnDeckTriggers = true, RemoveOpponentSecrets = true };

    private static void Cast(Game g, string secret, bool viaDeck)
    {
        if (!viaDeck) { Play(g.Player1, secret); return; }
        EmptyDeck(g.Player1);
        IntoDeck(g.Player1, secret);
        Kill(Summon(g.Player1, "FP1_004"));
        Same(1, g.Player1.SecretZone.Count, "Secrets put into play");
    }

    private static void Twins(string where, Action<Game, Controller> then, bool viaDeck = false)
    {
        foreach (var options in new[] { null, new FairOptions(), Golden })
        {
            if (options?.RemoveOpponentSecrets != true && where != "in a Soldier of Cannonmaster Smythe") continue;
            var views = new[] { "EX1_130", "EX1_136" }.Select(secret =>
            {
                var g = NewGame(own: CardClass.PALADIN);
                Cast(g, secret, viaDeck);
                then(g, g.Player1);
                End(g);
                return Text(HistoryFairOriginProof.FairGame(FairBotState.Create(g, g.Player2.PlayerId, 17, DeckStyle.Tempo, options)));
            }).ToArray();
            var differs = views[0].Zip(views[1]).Where(l => l.First != l.Second).Select(l => l.First + "  <>  " + l.Second).ToArray();
            Require(views[0].Length == views[1].Length && differs.Length == 0, "a Secret " + where + " shows: " + string.Join("; ", differs.Take(6)));
        }
        Console.WriteLine("PASS a Secret " + where + " stays hidden from the AI");
    }

    private static string[] Text(Game g) => g.IdEntityDic.Values.OrderBy(e => e.Id).Select(e =>
            e.Id + " " + e.Card.Id + " " + e.Zone?.Type + " " + (e as Enchantment)?.CapturedCard?.Id + " " + e.Card.Text?.Replace("\n", " ") + " "
            + string.Join(",", e.NativeTags.OrderBy(t => (int)t.Key).Select(t => (int)t.Key + "=" + t.Value)))
        .Concat(new[] { g.Player1, g.Player2 }.SelectMany(c => c.PlayHistory.Select(h => "played " + h.SourceId + " " + h.SourceCard.Id)))
        .Concat(g.HistoryFacts.CanonicalText().Split('\n', '|')).ToArray();

    private const string Vanilla = "CS2_182";
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Same<T>(T expected, T actual, string message) =>
        Require(EqualityComparer<T>.Default.Equals(expected, actual), message + ": expected " + expected + ", got " + actual);

    private static void Case(string name, Action<Game, Controller> check, CardClass own = CardClass.MAGE,
        CardClass enemy = CardClass.MAGE)
    {
        foreach (bool history in new[] { true, false })
        {
            try { var g = NewGame(history, own, enemy); check(g, g.Player1); }
            catch (Exception e) { throw new Exception(name + (history ? "" : " (without history)") + ": " + e.Message, e); }
        }
        Console.WriteLine("PASS " + name);
    }

    private static Game NewGame(bool history = true, CardClass own = CardClass.MAGE, CardClass enemy = CardClass.MAGE)
    {
        var filler = Enumerable.Repeat(Cards.FromId(Vanilla), 30).ToList();
        var g = new Game(new GameConfig { RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = history,
            Logging = false, Player1HeroClass = own, Player2HeroClass = enemy,
            Player1Deck = filler, Player2Deck = filler });
        g.StartGame();
        foreach (var c in new[] { g.Player1, g.Player2 })
        {
            foreach (var card in c.HandZone.ToArray()) c.HandZone.Remove(card);
            c.BaseMana = 10; c.UsedMana = 0;
        }
        return g;
    }

    private static IPlayable Add(Controller c, string id) => Generic.DrawCard(c, Cards.FromId(id));

    private static Minion Summon(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, minion, -1, null);
        c.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void Kill(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void End(Game g)
    {
        Require(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end turn accepted");
        g.CurrentPlayer.BaseMana = 10; g.CurrentPlayer.UsedMana = 0;
    }

    private static IPlayable Play(Controller c, string id)
    {
        var card = Add(c, id);
        c.BaseMana = 10; c.UsedMana = 0; c.TemporaryMana = 0;
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.Target == null);
        Require(task != null && c.Game.Process(task), card.Card.Name + ": play accepted");
        return card;
    }

    private static void EmptyDeck(Controller c) { foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card); }

    private static IPlayable IntoDeck(Controller c, string id)
    {
        var card = Entity.FromCard(c, Cards.FromId(id));
        c.DeckZone.Add(card, -1);
        return card;
    }
}
