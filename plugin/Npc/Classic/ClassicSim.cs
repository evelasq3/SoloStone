using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    internal struct Minion
    {
        public int Id, Order;                // entity id; order of entering play
        public short Card, Attack, TempAttack, Health, MaxHealth;
        public sbyte AuraAttack, AuraHealth;
        public byte Attacks;                 // made this turn
        public byte Wisdom0, Wisdom1;        // Blessings of Wisdom on it, by the player who draws
        public byte Nightmare;               // Nightmare on it, one bit per player who cast it
        public byte Corrupt;                 // Corruption on it, one bit per player who cast it
        public byte Treants, Ancestral;      // Soul of the Forest and Ancestral Spirit on it
        public byte SpellBonus;              // Spell Damage given by Ancient Mage
        public int Flags;                    // see Flag

        public bool Has(int flag) => (Flags & flag) != 0;
        public bool Text => (Flags & Flag.Silenced) == 0;     // its printed text still works
    }

    internal struct HeldCard
    {
        public int Id;
        public short Card;
        public sbyte CostMod;
        public bool Public;                  // the opponent knows what it is (returned from the board, given by a card)
    }

    internal sealed class Side
    {
        public int Hp, MaxHp, Armor, TempAttack, Attacks, Mana, Crystals, OverloadOwed, OverloadLocked, Fatigue;
        public int Played;                   // cards played this turn
        public int WeaponCard, WeaponAttack, WeaponDurability, Power;
        public bool Frozen, Immune, PowerUsed, CommandingShout, Preparation, KirinTor;
        public int BoardCount, HandCount, DeckCount, SecretCount, SeenCount;
        public int MinionsPlayed;            // from hand this turn
        public int Headcracks;               // copies of Headcrack that come back when the turn ends
        public bool FreeSpells;              // Millhouse: spells cost nothing until this player's turn ends
        public byte Class;
        public readonly Minion[] Board = new Minion[8];
        public readonly HeldCard[] Hand = new HeldCard[11];
        public readonly short[] Deck = new short[80], Secrets = new short[5];
        public readonly short[] Seen = new short[48];       // cards this side has shown

        public void CopyFrom(Side o)
        {
            Hp = o.Hp; MaxHp = o.MaxHp; Armor = o.Armor; TempAttack = o.TempAttack; Attacks = o.Attacks;
            Mana = o.Mana; Crystals = o.Crystals; OverloadOwed = o.OverloadOwed; OverloadLocked = o.OverloadLocked;
            Fatigue = o.Fatigue; Played = o.Played; Power = o.Power; Class = o.Class;
            WeaponCard = o.WeaponCard; WeaponAttack = o.WeaponAttack; WeaponDurability = o.WeaponDurability;
            Frozen = o.Frozen; Immune = o.Immune; PowerUsed = o.PowerUsed;
            CommandingShout = o.CommandingShout; Preparation = o.Preparation; KirinTor = o.KirinTor;
            BoardCount = o.BoardCount; HandCount = o.HandCount; DeckCount = o.DeckCount;
            SecretCount = o.SecretCount; SeenCount = o.SeenCount;
            MinionsPlayed = o.MinionsPlayed; Headcracks = o.Headcracks; FreeSpells = o.FreeSpells;
            Array.Copy(o.Board, Board, BoardCount);
            Array.Copy(o.Hand, Hand, HandCount);
            Array.Copy(o.Deck, Deck, DeckCount);
            Array.Copy(o.Secrets, Secrets, SecretCount);
            Array.Copy(o.Seen, Seen, SeenCount);
        }

        public void Show(int card) { if (SeenCount < Seen.Length) Seen[SeenCount++] = (short)card; }

        public void Clear()
        {
            Hp = MaxHp = 30;
            Armor = TempAttack = Attacks = Mana = Crystals = OverloadOwed = OverloadLocked = Fatigue = Played = 0;
            WeaponCard = -1; WeaponAttack = WeaponDurability = Power = 0; Class = 0;
            Frozen = Immune = PowerUsed = CommandingShout = Preparation = KirinTor = false;
            BoardCount = HandCount = DeckCount = SecretCount = SeenCount = 0;
            MinionsPlayed = Headcracks = 0; FreeSpells = false;
        }
    }

    // The Classic rules on plain arrays: a full world (both hands and decks known), built for speed. The player to act is
    // Current. The rules engine is the reference: tests/classic-ai compares the two after every action of random games.
    //
    // A character is addressed as side * 8 + board slot, with slot Hero for the hero.
    internal sealed partial class ClassicSim
    {
        internal const int Hero = 7, None = 31;
        public readonly Side[] P = { new Side(), new Side() };
        public int Current, Turn, Winner = -1;               // Winner: 0 or 1, 2 = tie, -1 = running
        public int PickCount, PlayOrder, NextId = 1000000;
        public readonly short[] Picks = new short[3];       // the choices of a pending Tracking
        public bool UnorderedDecks;                          // draw a random card, not the last (guessed worlds)
        private ulong random = 88172645463325252UL;

        public void CopyFrom(ClassicSim o)
        {
            P[0].CopyFrom(o.P[0]); P[1].CopyFrom(o.P[1]);
            Current = o.Current; Turn = o.Turn; Winner = o.Winner; random = o.random;
            PickCount = o.PickCount; PlayOrder = o.PlayOrder; NextId = o.NextId; UnorderedDecks = o.UnorderedDecks;
            Picks[0] = o.Picks[0]; Picks[1] = o.Picks[1]; Picks[2] = o.Picks[2];
            queued = 0;
        }

        public void Clear()
        {
            P[0].Clear(); P[1].Clear();
            Current = Turn = PickCount = PlayOrder = 0; Winner = -1; NextId = 1000000;
            UnorderedDecks = false; queued = 0;
        }

        // ---- randomness ------------------------------------------------------------------------------------------------
        public ulong RandomState => random;

        public void Seed(ulong seed)
        {
            random = seed * 0x9E3779B97F4A7C15UL ^ 0xD1B54A32D192ED03UL;
            if (random == 0) random = 1;
            Roll(2); Roll(2);
        }

        public int Roll(int n)
        {
            random ^= random << 13; random ^= random >> 7; random ^= random << 17;
            return (int)((random >> 32) * (ulong)n >> 32);
        }

        internal short TakeFromDeck(Side x)
        {
            if (UnorderedDecks && x.DeckCount > 1)
            {
                int j = Roll(x.DeckCount), last = x.DeckCount - 1;
                short card = x.Deck[j]; x.Deck[j] = x.Deck[last]; x.Deck[last] = card;
            }
            return x.Deck[--x.DeckCount];
        }

        // ---- current values --------------------------------------------------------------------------------------------
        public int AttackOf(int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            if (m.Card == EX1_335 && m.Text) return m.Health;            // Lightspawn
            int a = m.Attack + m.TempAttack + m.AuraAttack;
            a += Enrage(ref m);
            return a < 0 ? 0 : a;
        }

        // The Attack a damaged minion's Enrage adds.
        private static int Enrage(ref Minion m)
            => m.Health >= m.MaxHealth || !m.Text ? 0
                : m.Card == EX1_393 || m.Card == EX1_390 ? 3 : m.Card == EX1_412 ? 1 : m.Card == EX1_414 ? 6
                    : m.Card == EX1_009 ? 5 : 0;

        public int WeaponAttackOf(int s)
        {
            var x = P[s];
            if (x.WeaponCard < 0) return 0;
            int a = x.WeaponAttack;
            for (int i = 0; i < x.BoardCount; i++)
                if (x.Board[i].Card == CS2_221 && x.Board[i].Text && x.Board[i].Health < x.Board[i].MaxHealth) a += 2;
            return a;
        }

        public int HeroAttackOf(int s) => P[s].TempAttack + (s == Current ? WeaponAttackOf(s) : 0);

        public int SpellPowerOf(int s)
        {
            int n = 0; var x = P[s];
            for (int i = 0; i < x.BoardCount; i++)
                n += x.Board[i].SpellBonus + (x.Board[i].Text ? SpellPower[x.Board[i].Card] : 0);
            return n;
        }

        // Minions of that card whose text works.
        public int CountText(int s, int card)
        {
            int n = 0; var x = P[s];
            for (int i = 0; i < x.BoardCount; i++) if (x.Board[i].Card == card && x.Board[i].Text) n++;
            return n;
        }

        private bool HasBeast(int s)
        {
            var x = P[s];
            for (int i = 0; i < x.BoardCount; i++) if (Races[x.Board[i].Card] == Beast) return true;
            return false;
        }

        public bool HasCharge(int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            if (m.Has(Flag.Charge)) return true;
            if (m.Card == CS2_146 && m.Text && P[s].WeaponCard >= 0) return true;    // Southsea Deckhand
            return Races[m.Card] == Beast && CountText(s, DS1_178) > 0;               // Tundra Rhino
        }

        public int SwingsOf(int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            return m.Has(Flag.Windfury) || m.Card == EX1_412 && m.Text && m.Health < m.MaxHealth ? 2 : 1;
        }

        public bool CanAttack(int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            if (m.Has(Flag.Frozen) || m.Attacks >= SwingsOf(s, i) || CantAttack[m.Card] && m.Text) return false;
            if (AttackOf(s, i) <= 0) return false;
            return !m.Has(Flag.Sick) || m.Attacks > 0 || HasCharge(s, i);
        }

        public bool HeroCanAttack(int s)
        {
            var x = P[s];
            return !x.Frozen && x.Attacks < (x.WeaponCard == EX1_567 ? 2 : 1) && HeroAttackOf(s) > 0;
        }

        // The cost by the card's own text, without what others add or take off.
        private int OwnCost(int s, int card)
        {
            var x = P[s];
            switch (card)
            {
                case EX1_105: return Cost[card] - (x.HandCount - 1);                        // Mountain Giant
                case EX1_620: return Cost[card] - (x.MaxHp - x.Hp);                         // Molten Giant
                case NEW1_022: return Cost[card] - WeaponAttackOf(s);                       // Dread Corsair
                case EX1_586: return Cost[card] - (P[0].BoardCount + P[1].BoardCount);      // Sea Giant
                default: return Cost[card];
            }
        }

        public int CostOf(int s, int handIndex)
        {
            var x = P[s];
            int card = x.Hand[handIndex].Card, c = OwnCost(s, card);
            c += x.Hand[handIndex].CostMod;
            if (Kind[card] == CardKind.Spell)
            {
                c -= CountText(s, EX1_608);                         // Sorcerer's Apprentice
                if (x.Preparation) c -= 3;
                if (x.FreeSpells || x.KirinTor && Secret[card]) c = 0;
            }
            else if (Kind[card] == CardKind.Minion)
            {
                // Summoning Portal takes its share of the printed cost first, leaving at least 1 of that.
                int portals = CountText(s, EX1_315);
                if (portals > 0) c -= Math.Min(2 * portals, Math.Max(0, Cost[card] - 1));
                c += 3 * CountText(s, CS2_227);                                        // Venture Co.
                c += CountText(0, EX1_616) + CountText(1, EX1_616);                    // Mana Wraith
                // Pint-Sized Summoner: until a minion is played, for both hands.
                if (P[Current].MinionsPlayed == 0) c -= CountText(s, EX1_076);
            }
            return c < 0 ? 0 : c;
        }
    }
}
