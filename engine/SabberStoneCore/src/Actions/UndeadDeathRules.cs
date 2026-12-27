using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Shared history window for March of the Lich King's "after your last turn" condition.</summary>
    internal static class UndeadDeathRules
    {
        // Race is the race at death, not its original printing or its current graveyard entity.
        internal static IEnumerable<MinionDiedFact> SinceLastTurn(Controller controller)
        {
            var query = controller.Game.HistoryFacts.Query;
            return query.Deaths(query.SincePreviousTurnEnded(controller.Id))
                .Where(f => f.ControllerId == controller.Id &&
                    (f.Races.Contains(Race.UNDEAD) || f.Races.Contains(Race.ALL)));
        }

        internal static bool Satisfied(Controller controller) => SinceLastTurn(controller).Any();
        internal static bool Satisfied(IPlayable source) => Satisfied(source.Controller);
    }
}
