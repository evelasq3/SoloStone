using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// "Transform ... into ones that cost (N) more (keeping their original Cost)".
    /// Preserves co-op/run hooks and Shatter scopes via Generic.Transform / Generic.ChangeEntityBlock.
    /// </summary>
    public static class KeptCostTransform
    {
        public static int PickCost(IPlayable old, int more) => old.Cost + more;

        public static Power Mark() => new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };

        public static IPlayable Transform(Game game, IEntity source, IPlayable old, Card into, string mark)
        {
            if (game == null || old == null || into == null) return null;
            int kept = old.Cost;
            var owner = old.Controller;
            var before = old.Card;
            switch (old.Zone)
            {
                case BoardZone _ when old is Minion minion:
                    return Keep(game, source, Generic.ChangeEntityBlock(owner, minion, into, true), before, kept, mark);
                case HandZone hand:
                    using (hand.BeginCardStateMutation())
                        return Keep(game, source, Generic.ChangeEntityBlock(owner, old, into, true), before, kept, mark);
                case DeckZone _:
                    return Keep(game, source, Generic.ChangeEntityBlock(owner, old, into, true), before, kept, mark);
                default:
                    return null;
            }
        }

        private static IPlayable Keep(Game game, IEntity source, IPlayable made, Card before, int kept, string mark)
        {
            if (made == null || ReferenceEquals(made.Card, before)) return null;
            if (mark == null) made.Cost = kept;
            else Generic.AddEnchantmentBlock(game, Cards.FromId(mark), (IPlayable)source, made, kept);
            return made;
        }
    }
}
