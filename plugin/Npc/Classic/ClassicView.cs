using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // What the network reads: one player's view of a position (own hand and remaining deck list, the public board, the
    // cards the opponent has shown), as indices into the network's tables. Nothing here reads the opponent's hidden
    // cards or any deck's order. The numbers are part of the network file: change them only together with it.
    internal sealed class ClassicView
    {
        internal const int Cards = NetworkCards;
        // Every table of card rows starts with the cards, one row each, and keeps its other rows after them.
        internal const int MinionTable = Cards + 80, HandTable = Cards + 20, DeckTable = Cards, SeenTable = 2 * Cards;
        internal const int ActionTable = Cards + 48;
        internal const int GlobalTable = 464;                    // numbers: none of its rows stands for a card
        internal const int MinionWidth = 22, HandWidth = 3, Minions = 14, Hands = 10, DeckMax = 60, SeenMax = 60;
        internal const int GlobalMax = 64;
        // Entries of one action: three table rows, an outcome row, the source slot, the target slot (0 = none,
        // board slots from 1, hand slots from 15).
        internal const int ActionWidth = 6;

        public readonly int[] Minion = new int[Minions * MinionWidth];      // slots 0-6 own, 7-13 enemy
        public readonly int[] MinionCount = new int[Minions];
        public readonly int[] Hand = new int[Hands * HandWidth];
        public readonly int[] Deck = new int[DeckMax], Seen = new int[SeenMax], Global = new int[GlobalMax];
        public int OwnMinions, FoeMinions, HandCount, DeckCount, SeenCount, GlobalCount;

        private static readonly int[] flagBits = { 0, 1, 2, 3, 4, 5, 6, 8, 9, 10 };       // of Flag
        private static readonly int[] secretCards =
        {
            EX1_287, EX1_289, EX1_294, EX1_295, EX1_594, EX1_130, EX1_136, EX1_533, EX1_554, EX1_609, EX1_610, EX1_611,
            tt_010, EX1_132, EX1_379,
        };
        private int offset;

        public void Read(ClassicSim s, int v)
        {
            var me = s.P[v]; var op = s.P[1 - v];
            bool mine = s.Current == v;
            OwnMinions = me.BoardCount; FoeMinions = op.BoardCount;
            HandCount = Math.Min(Hands, me.HandCount); DeckCount = Math.Min(DeckMax, me.DeckCount);
            SeenCount = 0; GlobalCount = 0;
            int ready = 0, threat = 0, taunts = 0;
            for (int side = 0; side < 2; side++)
            {
                int q = side == 0 ? v : 1 - v;
                var x = s.P[q];
                for (int i = 0; i < x.BoardCount; i++)
                {
                    ref Minion m = ref x.Board[i];
                    int slot = side * 7 + i, at = slot * MinionWidth, n = 0, attack = s.AttackOf(q, i);
                    Minion[at + n++] = m.Text ? m.Card : Cards;
                    Minion[at + n++] = Cards + 1 + Math.Min(15, attack);
                    Minion[at + n++] = Cards + 17 + Math.Min(16, Math.Max(0, (int)m.Health));
                    Minion[at + n++] = Cards + 34 + side;
                    bool can = q == s.Current && s.CanAttack(q, i);
                    if (can)
                    {
                        Minion[at + n++] = Cards + 36;
                        if (side == 0) ready += attack * (s.SwingsOf(q, i) - m.Attacks);
                    }
                    if (m.Health < m.MaxHealth) Minion[at + n++] = Cards + 37;
                    if (m.TempAttack > 0) Minion[at + n++] = Cards + 38;
                    foreach (int bit in flagBits)
                        if ((m.Flags >> bit & 1) != 0) Minion[at + n++] = Cards + 39 + bit;
                    // What was put on it: who will see it die, what comes back, and the rest.
                    const int more = Cards + 64;
                    if (n + 9 <= MinionWidth)
                    {
                        if ((m.Corrupt >> v & 1) != 0) Minion[at + n++] = more;
                        if ((m.Corrupt >> (1 - v) & 1) != 0) Minion[at + n++] = more + 1;
                        if (m.Treants > 0) Minion[at + n++] = more + 2 + Math.Min(1, m.Treants - 1);
                        if (m.Ancestral > 0) Minion[at + n++] = more + 4 + Math.Min(1, m.Ancestral - 1);
                        if (m.Has(Flag.Immune)) Minion[at + n++] = more + 6;
                        if (m.SpellBonus > 0) Minion[at + n++] = more + 7 + Math.Min(1, m.SpellBonus - 1);
                        if ((m.Nightmare >> v & 1) != 0) Minion[at + n++] = more + 9;
                        if ((m.Nightmare >> (1 - v) & 1) != 0) Minion[at + n++] = more + 10;
                    }
                    if (side == 1)
                    {
                        if (!m.Has(Flag.Frozen) && !(CantAttack[m.Card] && m.Text)) threat += attack * s.SwingsOf(q, i);
                        if (m.Has(Flag.Taunt) && !m.Has(Flag.Stealth)) taunts += m.Health;
                    }
                    MinionCount[slot] = n;
                }
            }
            for (int i = 0; i < HandCount; i++)
            {
                int cost = s.CostOf(v, i);
                bool soon = cost <= Math.Min(10, me.Crystals + 1);
                Hand[i * HandWidth] = me.Hand[i].Card;
                Hand[i * HandWidth + 1] = Cards + Math.Min(12, cost);
                Hand[i * HandWidth + 2] = Cards + 13 + (mine ? cost <= me.Mana ? 1 : 0 : soon ? 3 : 2);
            }
            for (int i = 0; i < DeckCount; i++) Deck[i] = me.Deck[i];
            for (int i = 0; i < op.SeenCount && SeenCount < SeenMax; i++) Seen[SeenCount++] = op.Seen[i];
            for (int i = 0; i < op.HandCount && SeenCount < SeenMax; i++)
                if (op.Hand[i].Public && op.Hand[i].Card >= 0) Seen[SeenCount++] = Cards + op.Hand[i].Card;
            ReadGlobals(s, v, ready, threat, taunts);
        }

        // One row of the next `size` rows, by value.
        private void Number(int value, int size)
        {
            Global[GlobalCount++] = offset + (value < 0 ? 0 : value >= size ? size - 1 : value);
            offset += size;
        }

        private void Truth(bool value)
        {
            if (value) Global[GlobalCount++] = offset;
            offset++;
        }

        private void ReadGlobals(ClassicSim s, int v, int ready, int threat, int taunts)
        {
            var me = s.P[v]; var op = s.P[1 - v];
            bool mine = s.Current == v;
            offset = 0;
            Number(me.Hp, 31); Number(op.Hp, 31); Number(me.Armor, 16); Number(op.Armor, 16);
            Number(mine ? me.Mana : 11, 12); Number(me.Crystals, 11); Number(op.Crystals, 11);
            Number(me.HandCount, 11); Number(op.HandCount, 11);
            Number(me.DeckCount < 10 ? me.DeckCount : 9 + me.DeckCount / 5, 16);
            Number(op.DeckCount < 10 ? op.DeckCount : 9 + op.DeckCount / 5, 16);
            Number(me.Class, 16); Number(op.Class, 16); Number(me.Power, 12); Number(op.Power, 12);
            Number(me.WeaponCard < 0 ? 0 : 1 + s.WeaponAttackOf(v), 10);
            Number(me.WeaponCard < 0 ? 0 : me.WeaponDurability, 9);
            Number(op.WeaponCard < 0 ? 0 : 1 + s.WeaponAttackOf(1 - v), 10);
            Number(op.WeaponCard < 0 ? 0 : op.WeaponDurability, 9);
            if (s.HeroCanAttack(v) && mine) ready += s.HeroAttackOf(v);
            if (op.WeaponCard >= 0) threat += s.WeaponAttackOf(1 - v);
            Number(me.Hp + me.Armor - threat + 6, 32);
            Number(op.Hp + op.Armor + taunts - ready + 4, 32);
            Number(Math.Min(19, ready), 20); Number(Math.Min(24, threat), 25);
            Number(op.SecretCount, 6); Number(me.OverloadOwed, 6); Number(s.Turn / 4, 12);
            Number(me.Fatigue, 6); Number(op.Fatigue, 6);
            Truth(mine); Truth(mine && !me.PowerUsed); Truth(mine && me.Played > 0);
            Truth(me.Preparation); Truth(me.KirinTor); Truth(me.Frozen); Truth(op.Frozen);
            Truth(mine && s.HeroCanAttack(v)); Truth(me.CommandingShout); Truth(op.Immune); Truth(s.PickCount > 0);
            for (int i = 0; i < me.SecretCount && GlobalCount < GlobalMax; i++)
            {
                int k = Array.IndexOf(secretCards, (int)me.Secrets[i]);
                if (k >= 0) Global[GlobalCount++] = offset + k;
            }
            // Later additions start here, so that the rows above keep their places.
            offset = 448;
            Number(me.Headcracks, 4);
            Truth(mine && me.MinionsPlayed > 0); Truth(me.FreeSpells); Truth(op.FreeSpells);
            Number(s.P[s.Current].MinionsPlayed == 0 ? s.CountText(v, EX1_076) : 0, 3);
        }

        // Describes one legal action of the player to act in ActionWidth numbers.
        public static void Action(ClassicSim s, int action, int[] to)
        {
            int t = ClassicSim.TargetOf(action), source = ClassicSim.SourceOf(action), v = s.Current;
            var me = s.P[v];
            to[0] = to[1] = to[2] = to[3] = ActionTable - 1;
            to[4] = to[5] = 0;
            switch (ClassicSim.TypeOf(action))
            {
                case ClassicSim.EndTurnType: to[0] = Cards; break;
                case ClassicSim.PlayType:
                    to[0] = me.Hand[source].Card;
                    to[4] = 15 + source;
                    if (ClassicSim.ChoiceOf(action) > 0) to[1] = Cards + ClassicSim.ChoiceOf(action);
                    break;
                case ClassicSim.PowerType: to[0] = Cards + 3 + me.Power; break;
                case ClassicSim.PickType: to[0] = s.Picks[source]; to[1] = Cards + 15; break;
                case ClassicSim.AttackType:
                    bool hero = source == ClassicSim.Hero;
                    to[0] = Cards + (hero ? 16 : 17);
                    if (!hero) to[4] = 1 + source;
                    int attack = hero ? s.HeroAttackOf(v) : s.AttackOf(v, source);
                    if ((t & 7) != ClassicSim.Hero)
                    {
                        int health = hero ? me.Hp + me.Armor : me.Board[source].Health;
                        ref Minion m = ref s.P[t >> 3].Board[t & 7];
                        bool kills = attack >= m.Health && !m.Has(Flag.DivineShield);
                        bool dies = s.AttackOf(t >> 3, t & 7) >= health
                            && !(!hero && me.Board[source].Has(Flag.DivineShield));
                        to[3] = Cards + 18 + (kills ? 1 : 0) + (dies ? 2 : 0);
                    }
                    else to[3] = Cards + (attack >= s.P[t >> 3].Hp + s.P[t >> 3].Armor ? 23 : 22);
                    break;
            }
            if (t != ClassicSim.None)
            {
                if ((t & 7) == ClassicSim.Hero) to[2] = Cards + (t >> 3 == v ? 24 : 25);
                else to[5] = 1 + (t >> 3 == v ? 0 : 7) + (t & 7);
            }
            if (ClassicSim.TypeOf(action) == ClassicSim.PlayType && Kind[me.Hand[source].Card] == CardKind.Minion
                && me.BoardCount > 0 && to[1] == ActionTable - 1)
            {
                int position = ClassicSim.PositionOf(action);
                to[1] = Cards + (position == me.BoardCount ? 26 : position == 0 ? 27 : 28);
            }
        }
    }
}
