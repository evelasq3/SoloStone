using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    public static class PlagueRules
    {
        internal static readonly string[] Ids={"TTN_450t","TTN_450t2","TTN_450t3"};
        private const GameTag EnemyShuffles=(GameTag)40050;
        public static bool IsInternalTag(GameTag tag) => tag == EnemyShuffles;
        internal static bool IsPlague(Card card)=>Ids.Contains(card.Id);
        internal static int Count(Controller c)=>c[EnemyShuffles];
        internal static void AfterShuffle(Controller destination,IPlayable shuffled)
        {
            if(IsPlague(shuffled.Card))destination.Opponent[EnemyShuffles]=checked(Count(destination.Opponent)+1);
        }
        internal static bool Unending(Controller c)=>c.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_850e1")==true;
        internal static void Shuffle(Controller destination,IEntity source,int count)
        {
            for(int i=0;i<count;i++)destination.DeckZone.AddGenerated(Cards.FromId(Ids[destination.Game.Random.Next(Ids.Length)]),source,shuffle:true);
        }
    }
}
