using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-march-lich-king-native", ProofKind.PoweredUp)]
    private static void MarchLichKingNativeGlows()
    {
        static void Death(Fixture f, Controller owner, string id)
        {
            var body = f.Summon(id, owner);
            body.ToBeDestroyed = true;
            f.Game.DeathProcessingAndAuraUpdate();
        }

        void UndeadCondition(Fixture f, IPlayable card, bool met)
        {
            Death(f, f.Player, "CS2_182"); // non-Undead friendly death
            Death(f, f.Game.Player2, "RLK_909t"); // opposing Undead death
            f.Flush();
            f.Expected(card, 0, card.Card.Id + " irrelevant deaths do not light glow");
            if (met) Death(f, f.Player, "RLK_909t");
        }

        Scenario("RLK_123", UndeadCondition,
            (f, card) => card.ValidPlayTargets.Contains(f.Game.Player2.Hero)
                ? PlayCardTask.MinionTarget(f.Player, (Minion)card, f.Game.Player2.Hero)
                : PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Game.Player2.Hero.Damage == 2);

        Scenario("RLK_529", (f, card, met) => {
            UndeadCondition(f, card, met);
            var victim = f.Summon("CS2_200", f.Game.Player2);
            Check(card.ValidPlayTargets.Contains(victim) == met
                && !card.ValidPlayTargets.Contains(f.Game.Player2.Hero), "Infiltrator target condition");
        }, (f, card) => card.ValidPlayTargets.Contains(f.Game.Player2.BoardZone.Single())
            ? PlayCardTask.MinionTarget(f.Player, (Minion)card, f.Game.Player2.BoardZone.Single())
            : PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => !f.Game.Player2.BoardZone.Any(m => m.Card.Id == "CS2_200"));

        Scenario("RLK_552", UndeadCondition,
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => {
                int zombies = f.Player.BoardZone.Count(m => m.Card.Id == "RLK_909t");
                Check(zombies == 0 || zombies == 2, "Champion summons exactly two Zombies if active");
                return zombies == 2;
            });

        Scenario("RLK_956", UndeadCondition,
            (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => f.Player.BoardZone.Any(m => m.Card.Id == "RLK_956t"));

        Scenario("RLK_815", (f, card, met) => {
            UndeadCondition(f, card, met);
            f.Summon("CS2_200", f.Game.Player2);
        }, (f, card) => PlayCardTask.Spell(f.Player, card), (f, card) => {
            int heroDamage = f.Game.Player2.Hero.Damage;
            Check((heroDamage == 2 || heroDamage == 4)
                && f.Game.Player2.BoardZone.Single().Damage == heroDamage, "Undeath hits all enemies");
            return heroDamage == 4;
        });

        int drawsBefore = 0;
        Scenario("RLK_829", (f, card, met) => {
            UndeadCondition(f, card, met);
            f.Flush();
            Check(card.Cost == (met ? 1 : 4) && card[GameTag.COST] == card.Cost
                && f.Match.SnapshotVisibleTransportTags(card)[(int)GameTag.COST] == card.Cost,
                "Grave Digging projected cost agrees with glow");
            drawsBefore = f.Player.NumCardsDrawnThisTurn;
        }, (f, card) => PlayCardTask.Spell(f.Player, card), (f, card) => {
            Check(f.Player.NumCardsDrawnThisTurn == drawsBefore + 2, "Grave Digging always draws two");
            return f.Player.UsedMana == 1;
        });

        Scenario("RLK_832", UndeadCondition, (f, card) => PlayCardTask.Minion(f.Player, (Minion)card),
            (f, card) => {
                Check(!f.Player.BoardZone.Any(m => m.Card.Id == "CS2_182"), "Basaleph does not resurrect non-Undead");
                return f.Player.BoardZone.Any(m => m.Card.Id == "RLK_909t");
            });
    }
}
