using System.Linq;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Actions
{
    internal static class LichKingTargetRules
    {
        internal static bool BlocksHero(Controller owner) => owner.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_218e3") == true;
    }
}
