using System;

namespace SoloStone.ClassicAi
{
    // The numbers are part of the network file: change them only together with it.
    internal abstract class ClassicTable
    {
        internal const int Cards = ClassicCardList.NetworkCards;
        internal const int MinionTable = Cards + 80, HandTable = Cards + 20, DeckTable = Cards, SeenTable = 2 * Cards;
        internal const int ActionTable = Cards + 48;
        internal const int GlobalTable = 464;
        internal const int MinionWidth = 22, HandWidth = 3, Minions = 14, Hands = 10, DeckMax = 60, SeenMax = 60;
        internal const int GlobalMax = 64;
        internal const int ActionWidth = 6;

        public readonly int[] Minion = new int[Minions * MinionWidth];
        public readonly int[] MinionCount = new int[Minions];
        public readonly int[] Hand = new int[Hands * HandWidth];
        public readonly int[] Deck = new int[DeckMax], Seen = new int[SeenMax], Global = new int[GlobalMax];
        public int OwnMinions, FoeMinions, HandCount, DeckCount, SeenCount, GlobalCount;

        private static readonly string[] secrets =
        {
            "EX1_287", "EX1_289", "EX1_294", "EX1_295", "EX1_594", "EX1_130", "EX1_136", "EX1_533",
            "EX1_554", "EX1_609", "EX1_610", "EX1_611", "tt_010", "EX1_132", "EX1_379",
        };
        protected static int SecretPlace(string id) => Array.IndexOf(secrets, id);
        protected int offset;

        protected void Number(int value, int size)
        {
            Global[GlobalCount++] = offset + (value < 0 ? 0 : value >= size ? size - 1 : value);
            offset += size;
        }

        protected void Truth(bool value)
        {
            if (value) Global[GlobalCount++] = offset;
            offset++;
        }
    }
}
