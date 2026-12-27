using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-wave-two", ProofKind.PoweredUp)]
    internal static void TitansWaveTwo()
    {
        Scenario("TTN_080", (fixture, card, met) =>
        {
            if (met) fixture.Summon("CS2_182",fixture.Player);
        }, (fixture, card) => PlayCardTask.Any(fixture.Player,card), (fixture, card) =>
        {
            var minion = (Minion)card;
            return minion.AttackDamage == minion.Card.ATK+2 && minion.BaseHealth == minion.Card.Health+2;
        });
        Scenario("YOG_527", (fixture, card, met) =>
        {
            fixture.Summon("CS2_182",fixture.Game.Player2);
            if (met) fixture.Summon("GVG_082",fixture.Player);
        }, (fixture, card) => PlayCardTask.Any(fixture.Player,card,fixture.Player.BoardZone.Count > 0
            ? fixture.Game.Player2.BoardZone.Interactable.First() : null), (fixture, card) =>
                fixture.Game.Player2.BoardZone.Interactable.Single().Damage == 4);
    }
}
