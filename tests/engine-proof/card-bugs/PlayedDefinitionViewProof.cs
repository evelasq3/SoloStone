using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static CardBugKit;

internal static class PlayedDefinitionViewProof
{
    [GroupProof("card-bug-played-definition-view")]
    internal static void Run()
    {
        Answered("Nefarian's Creation", () => (OfflinePoolTestRecipes.NewGame(), GeneratedDefinitionRules.Creation(Cards.FromId("CORE_KAR_057"), Cards.FromId("CS2_172"))));
        Answered("Zombeast", () => (OfflinePoolTestRecipes.NewGame(), GeneratedDefinitionRules.Zombeast(Cards.FromId("CORE_KAR_057"), Cards.FromId("CS2_172"), false)));
        Answered("Watfin's suspicious minion", () =>
        {
            var game = OfflinePoolTestRecipes.NewGame();
            var all = game.OfflinePools;
            var xml = OfflinePoolFixtures.Catalog();
            xml.Root.Element("Members").Elements("Card").Where(row => (string)row.Attribute("type") == "MINION"
                && (string)row.Attribute("cardId") != "EDR_105").Remove();
            var pools = typeof(Game).GetProperty(nameof(Game.OfflinePools));
            pools.SetValue(game, OfflinePoolFixtures.Manifest(xml));
            var card = Watfin.Offers(game, game.Player1, game.Player1.Hero, new()).Single();
            pools.SetValue(game, all);
            Same("JAIL_EVENT_100t", card.Id, "offer");
            return (game, card);
        });
    }

    private static void Answered(string name, Func<(Game, Card)> setup)
    {
        foreach (bool twice in new[] { false, true })
        foreach (var options in new[] { null, new FairOptions(), new FairOptions { TrackOwnDeck = true, MaterializeOwnDeckTriggers = true, RemoveOpponentSecrets = true } })
        {
            var (game, card) = setup();
            game.Player1.BaseMana = 10;
            var held = Generic.DrawCard(game.Player1, card);
            if (twice) Summon(game.Player1, "LOE_077");
            Generic.PlayCard(game.Player1, held);
            Require(game.Player1.Choice != null, name + " asks");
            var view = HistoryFairOriginProof.FairGame(FairBotState.Create(game, game.Player1.PlayerId, 17, DeckStyle.Tempo, options));
            foreach (var next in new[] { game, view, view.CloneForSimulation(5), Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools) })
            {
                int asked = 0;
                for (; next.Player1.Choice != null; asked++) CoreCostProof.Answer(next, next.Player1.Choice.Choices[0]);
                Same(twice ? 2 : 1, asked, name + " choices");
                Require(!next.Resolution.HasSuspendedEffect, name + " finished");
                Same(twice ? 2 : 1, next.Player1.BoardZone.Count, name + " in play");
                Same(asked, next.Player1.HandZone.Count(c => c.Id > held.Id), "picked cards in hand");
            }
        }
        Console.WriteLine("PASS " + name + " finishes after its choice, in the game, a loaded save and the AI's view");
    }
}
