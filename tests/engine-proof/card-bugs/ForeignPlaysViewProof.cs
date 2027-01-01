using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static CardBugKit;

internal static class ForeignPlaysViewProof
{
    [GroupProof("card-bug-foreign-plays-view")]
    internal static void Run()
    {
        foreach (string id in new[] { "DRG_109", "DINO_409" })
        {
            var game = NewGame();
            int full = Cards.FromId(id).Cost;
            Play(game.Player1, Wisp);
            End(game);
            Play(game.Player2, Wisp);
            Play(game.Player2, "EX1_287");
            End(game);
            Same(full - 1, Generic.DrawCard(game.Player1, Cards.FromId(id)).Cost, id + " after one card from elsewhere");
            Same(full - 2, Generic.DrawCard(game.Player2, Cards.FromId(id)).Cost, id + " after two cards from elsewhere");
            var view = HistoryFairOriginProof.FairGame(FairBotState.Create(game, game.Player1.PlayerId, 17, DeckStyle.Tempo,
                new FairOptions { TrackOwnDeck = true, MaterializeOwnDeckTriggers = true, RemoveOpponentSecrets = true }));
            Same(full - 1, Generic.DrawCard(view.Player1, Cards.FromId(id)).Cost, id + ", own, in the AI's view");
            Same(full - 1, Generic.DrawCard(view.Player2, Cards.FromId(id)).Cost, id + ", the opponent's, in the AI's view");
            Console.WriteLine("PASS " + id + " has a cost in the AI's view");
        }
    }
}
