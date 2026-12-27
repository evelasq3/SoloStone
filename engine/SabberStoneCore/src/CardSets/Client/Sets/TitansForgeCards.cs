using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansForgeCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Both identities are already in the published card-facts catalog. A printed Rush minion
            // needs no script; Forge uses the existing FORGES_INTO reference to its upgraded body.
            register(95935, "TTN_042", card => card.Implemented = true);
            register(95936, "TTN_042t", card => card.Implemented = true);
        }
    }
}
