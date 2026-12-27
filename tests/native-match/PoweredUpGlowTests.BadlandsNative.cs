using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-badlands-native", ProofKind.PoweredUp)]
    private static void BadlandsNativeGlows()
    {
        void Age(Fixture fixture, bool fresh)
        {
            if (fresh) return;
            fixture.Process(EndTurnTask.Any(fixture.Player));
            fixture.Process(EndTurnTask.Any(fixture.Game.Player2));
        }

        Scenario("WW_360", (f, card, met) => Age(f, met),
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Player.BoardZone.Count(m => m.Card.Id == "WW_360") == 3);

        Scenario("WW_363", (f, card, met) => Age(f, met),
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Player.HandZone.Any(c => c.Card.Id == "GAME_005"));

        Scenario("WW_808", (f, card, met) => Age(f, met),
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => ((Minion)card).IsImmune);

        Scenario("WW_434", (f, card, met) =>
            {
                Age(f, met);
                f.Player.Hero.Damage = 10;
                f.Game.Player2.Hero.Damage = 0;
            },
            (f, card) => card.ValidPlayTargets.Contains(f.Game.Player2.Hero)
                ? PlayCardTask.MinionTarget(f.Player, (Minion)card, f.Game.Player2.Hero)
                : PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Game.Player2.Hero.Damage == 6 && f.Player.Hero.Damage == 4);

        Scenario("WW_436", (f, card, met) =>
            {
                Age(f, met);
                f.Draw("GAME_005");
            },
            (f, card) => PlayCardTask.Spell(f.Player, card),
            (f, card) => f.Player.HandZone.Any(c => c.Card.Id == "GAME_005"));

        Scenario("WW_900", (f, card, met) =>
            {
                Age(f, met);
                f.Summon("CS2_182", f.Game.Player2);
                f.Summon("CS2_182", f.Game.Player2);
            },
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Game.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").Sum(m => m.Damage) == 4);

        Scenario("WW_377", (f, card, met) =>
            {
                Age(f, met);
                f.Game.Player2.Hero.Damage = 0;
                f.Summon("CS2_182", f.Game.Player2);
                f.Summon("CS2_182", f.Game.Player2);
            },
            (f, card) => card.ValidPlayTargets.FirstOrDefault() is ICharacter target
                ? PlayCardTask.SpellTarget(f.Player, card, target)
                : PlayCardTask.Spell(f.Player, card),
            (f, card) => f.Game.Player2.Hero.Damage == 2);

        Scenario("WW_365", (f, card, met) =>
            {
                Age(f, met);
                f.Summon("CS2_182", f.Game.Player2);
            },
            (f, card) => PlayCardTask.SpellTarget(f.Player, card, f.Game.Player2.BoardZone.First()),
            (f, card) => f.Game.Player2.BoardZone.Count == 0);

        Scenario("WW_325", (f, card, met) =>
            {
                Age(f, met);
                f.Summon("CS2_182", f.Game.Player2);
            },
            (f, card) => PlayCardTask.SpellTarget(f.Player, card, f.Game.Player2.BoardZone.First()),
            (f, card) => f.Player.UsedMana == 1);

        Scenario("WW_823", (f, card, met) =>
            {
                Age(f, met);
                f.Player.Hero.Damage = 8;
            },
            (f, card) => PlayCardTask.SpellTarget(f.Player, card, f.Player.Hero),
            (f, card) => f.Player.UsedMana == 0 && f.Player.Hero.Damage == 1);
    }
}
