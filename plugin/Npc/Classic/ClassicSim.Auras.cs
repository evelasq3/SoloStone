using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // The bonuses minions give each other.
    internal sealed partial class ClassicSim
    {
        // Recomputes every aura bonus from the boards.
        internal void UpdateAuras()
        {
            UpdateAuras(0);
            UpdateAuras(1);
        }

        // The minions of both boards whose auras reach across.
        private void Count(ref int warleaders, ref int oracles, ref int murlocs)
        {
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                {
                    if (Races[P[q].Board[i].Card] == Murloc) murlocs++;
                    if (!P[q].Board[i].Text) continue;
                    if (P[q].Board[i].Card == EX1_507) warleaders++;
                    else if (P[q].Board[i].Card == EX1_508) oracles++;
                }
        }

        // The Health the auras of the table give minion i of side s.
        internal int HealthAura(int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            return HealthFrom(ref m, CountText(s, CS2_222), CountText(s, NEW1_027), CountText(0, EX1_507) + CountText(1, EX1_507));
        }

        // Stormwind Champion and Southsea Captain of its own side, Murloc Warleader of either; never its own.
        private static int HealthFrom(ref Minion m, int champions, int captains, int warleaders)
        {
            int self = m.Text ? m.Card : -1;
            int health = champions - (self == CS2_222 ? 1 : 0);
            if (Races[m.Card] == Pirate) health += captains - (self == NEW1_027 ? 1 : 0);
            if (Races[m.Card] == Murloc) health += warleaders - (self == EX1_507 ? 1 : 0);
            return health;
        }

        internal void UpdateAuras(int s)
        {
            var x = P[s];
            int champions = 0, wolves = 0, leokks = 0, leaders = 0, captains = 0;
            int warleaders = 0, oracles = 0, murlocs = 0;
            bool neighbours = false;
            Count(ref warleaders, ref oracles, ref murlocs);
            for (int i = 0; i < x.BoardCount; i++)
            {
                if (!x.Board[i].Text) continue;
                switch (x.Board[i].Card)
                {
                    case CS2_222: champions++; break;           // Stormwind Champion
                    case DS1_175: wolves++; break;              // Timber Wolf
                    case CS2_122: leaders++; break;             // Raid Leader
                    case NEW1_027: captains++; break;           // Southsea Captain
                    case NEW1_033: leokks++; break;
                    case EX1_162: case EX1_565: neighbours = true; break;
                }
            }
            for (int i = 0; i < x.BoardCount; i++)
            {
                ref Minion m = ref x.Board[i];
                bool text = m.Text;
                int self = text ? m.Card : -1;
                int health = HealthFrom(ref m, champions, captains, warleaders);
                int attack = champions - (self == CS2_222 ? 1 : 0)
                    + leokks - (self == NEW1_033 ? 1 : 0) + leaders - (self == CS2_122 ? 1 : 0);
                if (wolves > 0 && Races[m.Card] == Beast) attack += wolves - (self == DS1_175 ? 1 : 0);
                if (Races[m.Card] == Pirate) attack += captains - (self == NEW1_027 ? 1 : 0);
                if (Races[m.Card] == Murloc)
                {
                    attack += 2 * (warleaders - (self == EX1_507 ? 1 : 0)) + oracles - (self == EX1_508 ? 1 : 0);
                    if (self == EX1_062) attack += murlocs - 1;                     // Old Murk-Eye
                }
                if (neighbours)
                {
                    if (i > 0) attack += NeighbourAttack(ref x.Board[i - 1]);
                    if (i + 1 < x.BoardCount) attack += NeighbourAttack(ref x.Board[i + 1]);
                }
                m.AuraAttack = (sbyte)attack;
                if (health == m.AuraHealth) continue;
                int change = health - m.AuraHealth;
                m.MaxHealth += (short)change;
                if (change > 0) m.Health += (short)change;
                else if (m.Health > m.MaxHealth) m.Health = m.MaxHealth;
                m.AuraHealth = (sbyte)health;
            }
        }

        // Dire Wolf Alpha and Flametongue Totem.
        private static int NeighbourAttack(ref Minion m)
            => !m.Text ? 0 : m.Card == EX1_162 ? 1 : m.Card == EX1_565 ? 2 : 0;
    }
}
