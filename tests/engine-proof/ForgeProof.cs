using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ForgeProof
{
    private static void Check(bool pass, string message)
    { if (!pass) throw new Exception("Forge: " + message); }

    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            var game = HeroDivineShieldProof.NewGame(history);
            var p = game.Player1;
            var card = (Minion)Generic.DrawCard(p, Cards.FromId("TTN_042"));
            Check(card.Card.Implemented && card.IsRush && card.AttackDamage == 3 && card.BaseHealth == 3, "printed Crusher");
            p.BaseMana = 1; p.UsedMana = 0;
            Check(!p.Options().Any(t => t is ForgeCardTask && t.Source == card), "not enough mana");
            Check(!game.Process(ForgeCardTask.Any(p, card)), "direct invalid Forge rejected");
            p.BaseMana = 5; p.TemporaryMana = 1;
            var old = ForgeCardTask.Any(p, card);
            var option = p.Options().Single(t => t is ForgeCardTask && t.Source == card);
            Check(p.Options().Any(t => t is PlayCardTask && t.Source == card), "Forge and play both available");
            if (history)
            {
                var packet = PowerOptionsBuilder.AllOptions(game, p.Options());
                Check(packet.PowerOptionList.Single(o => o.MainOption?.EntityId == card.Id && o.MainOption.PowerKeyword == (int)GameTag.FORGE).MainOption.Targets.Count == 0,
                    "native option uses Forge keyword without targets");
            }
            Check(!game.Process(ForgeCardTask.Any(p.Opponent, card)), "wrong controller rejected");
            // Explicit modifications, the printed body and the cost discount must not be lost on upgrade.
            card.AttackDamage += 2; card.BaseHealth += 1; card.Cost = 2;
            int id = card.Id, hand = p.HandZone.Count, deck = p.DeckZone.Count, plays = p.NumCardsPlayedThisTurn;
            var decision = game.GetPendingDecisions().Single();
            var offered = decision.Options.Single(o => o.TaskType == PlayerTaskType.FORGE_CARD && o.EntityId == id);
            Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { offered.OptionId }), out var error),
                "Forge decision accepted: " + error);
            Check(card.Card.Id == "TTN_042t" && card[GameTag.FORGED] == 1 && card[GameTag.FORGE] == 0 && card.Id == id
                && card.IsRush && card.AttackDamage == 8 && card.BaseHealth == 6 && card.Cost == 2, "same boosted forged body and cost");
            Check(p.TemporaryMana == 0 && p.UsedMana == 1 && p.TotalManaSpentThisGame == 2, "temporary mana first");
            Check(card.Zone == p.HandZone && p.HandZone.Count == hand && p.DeckZone.Count == deck && p.NumCardsPlayedThisTurn == plays,
                "no draw, play or hand replacement");
            Check(!game.Process(old) && !ForgeCardTask.IsValid(p, card), "stale and repeat action rejected");
            Check(ForgeCardTask.HasForged(p) && !ForgeCardTask.HasForged(p.Opponent) && game.HistoryFacts.Query.Payments().Count(f => f.ControllerId == p.Id && f.ActionKind == HistoryPaymentKind.Forge && f.Mana == 2) == 1,
                "one history payment");
            foreach (var resumed in new[] { game.CloneExact(history), Game.LoadSnapshot(game.SaveSnapshot()) })
            {
                var copy = (Minion)resumed.IdEntityDic[id];
                Check(copy.Card.Id == "TTN_042t" && copy.AttackDamage == 8 && copy.BaseHealth == 6 && copy.Cost == 2,
                    "clone/save retains identity and modifiers");
                Check(resumed.HistoryFacts.Query.Payments().Any(f => f.ActionKind == HistoryPaymentKind.Forge && f.Mana == 2), "clone/save payment");
                Check(resumed.Process(PlayCardTask.Any(resumed.Player1, copy)), "forged result playable");
            }
        }
        Console.WriteLine("PASS Forge primitive: cost, eligibility, native keyword, hand identity, retained modifiers, snapshot/clone, payment and actual play");
    }
}
