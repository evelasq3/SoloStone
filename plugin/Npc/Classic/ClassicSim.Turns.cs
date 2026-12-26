using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // The end of one turn and the start of the next.
    internal sealed partial class ClassicSim
    {
        private readonly int[] ending = new int[16], starting = new int[8], hurt = new int[16];

        private int PlayedAt(int id)
        {
            int i = Find(0, id);
            return i >= 0 ? P[0].Board[i].Order : OrderOf(1, id);
        }

        private void EndTurn()
        {
            int s = Current; var me = P[s];
            int n = 0;
            for (int i = 0; i < me.BoardCount; i++) ending[n++] = me.Board[i].Id;
            // Gruul grows at the end of either player's turn, and a doomed minion dies at the end of either (one that
            // Spellbender drew the spell to is the other side's).
            var other = P[1 - s];
            for (int i = 0; i < other.BoardCount; i++)
                if (other.Board[i].Card == NEW1_038 || other.Board[i].Has(Flag.Doomed)) ending[n++] = other.Board[i].Id;
            // Triggers run in order of play.
            for (int i = 1; i < n; i++)
                for (int j = i; j > 0 && PlayedAt(ending[j]) < PlayedAt(ending[j - 1]); j--)
                {
                    int x = ending[j]; ending[j] = ending[j - 1]; ending[j - 1] = x;
                }
            for (int k = 0; k < n; k++)
            {
                int q = s, i = Find(s, ending[k]);
                if (i < 0) { q = 1 - s; i = Find(q, ending[k]); }
                if (i < 0) continue;
                ref Minion m = ref P[q].Board[i];
                if (m.Has(Flag.Doomed)) m.Flags |= Flag.Dead;
                if (m.Text && (q == s || m.Card == NEW1_038)) EndOfTurnTrigger(q, i);
            }
            for (; me.Headcracks > 0; me.Headcracks--) ToHand(s, EX1_137, 0, true);
            Settle();
            if (Winner >= 0) return;
            // One-turn effects end, borrowed minions go home, frozen characters that could not attack thaw.
            for (int q = 0; q < 2; q++)
            {
                var x = P[q];
                x.TempAttack = 0; x.CommandingShout = false; x.Preparation = false; x.KirinTor = false; x.Immune = false;
                for (int i = 0; i < x.BoardCount; i++)
                {
                    x.Board[i].TempAttack = 0;
                    if (!x.Board[i].Has(Flag.ImmuneForGood)) x.Board[i].Flags &= ~Flag.Immune;
                    if (q != s) x.Board[i].Flags &= ~Flag.Borrowed;        // taken on from its borrower: it stays
                }
            }
            for (int i = 0; i < me.BoardCount; i++)
                if (me.Board[i].Has(Flag.Borrowed)) { Steal(s, i, 1 - s); i--; }
            for (int i = 0; i < me.BoardCount; i++)
                if (me.Board[i].Has(Flag.Frozen) && me.Board[i].Attacks == 0 && !me.Board[i].Has(Flag.Sick))
                    me.Board[i].Flags &= ~Flag.Frozen;
            if (me.Frozen && me.Attacks == 0) me.Frozen = false;
            me.FreeSpells = false;
            Settle();
            if (Winner >= 0) return;
            StartTurn(1 - s);
        }

        private void EndOfTurnTrigger(int s, int i)
        {
            var me = P[s];
            ref Minion m = ref me.Board[i];
            switch (m.Card)
            {
                case NEW1_009:                                      // Healing Totem
                    for (int j = 0; j < me.BoardCount; j++) Heal(s, s * 8 + j, 1);
                    break;
                case EX1_004:                                       // Young Priestess
                    int other = RandomMinion(s, i, false);
                    if (other >= 0) { me.Board[other].Health++; me.Board[other].MaxHealth++; }
                    break;
                case EX1_249: DamageAllBut(s * 8 + i, 2); break;    // Baron Geddon
                case EX1_298:                                       // Ragnaros
                    int t = RandomEnemy(s);
                    if (t != None) Hit(t, 8);
                    Flush();
                    break;
                case EX1_274:                                       // Ethereal Arcanist
                    if (me.SecretCount > 0) { m.Attack += 2; m.Health += 2; m.MaxHealth += 2; }
                    break;
                case EX1_572: ToHand(s, DREAM_01 + Roll(5), 0, false); break;       // Ysera
                case EX1_575: Draw(s); break;                                        // Mana Tide Totem
                case EX1_tk9: m.Flags |= Flag.Dead; break;
                case NEW1_038: m.Attack++; m.Health++; m.MaxHealth++; break;         // Gruul
                case EX1_597:                                                        // Imp Master
                    HitNow(s * 8 + i, 1);
                    Summon(s, EX1_598, i + 1);
                    break;
                case NEW1_040: Summon(s, NEW1_040t, i + 1); break;                   // Hogger
                case NEW1_037:                                                       // Master Swordsmith
                    int sharpened = RandomMinion(s, i, false);
                    if (sharpened >= 0) me.Board[sharpened].Attack++;
                    break;
                case CS2_059:                                                        // Blood Imp
                    int fed = RandomMinion(s, i, false);
                    if (fed >= 0) { me.Board[fed].Health++; me.Board[fed].MaxHealth++; }
                    break;
                case Mekka2: RepairBot(s); break;
                case Mekka3:                                                         // Emboldener 3000
                    int chosen = AnyMinion();
                    if (chosen != None) Buff(chosen, 1, 1);
                    break;
            }
        }

        public void StartTurn(int s)
        {
            Current = s; Turn++;
            if (Turn > 89) { Winner = 2; return; }
            for (int q = 0; q < 2; q++)
            {
                var x = P[q];
                x.Attacks = 0;
                for (int i = 0; i < x.BoardCount; i++) x.Board[i].Attacks = 0;
            }
            var me = P[s];
            if (me.Crystals < 10) me.Crystals++;
            me.OverloadLocked = me.OverloadOwed; me.OverloadOwed = 0;
            me.Mana = me.Crystals - me.OverloadLocked;     // below zero after Felguard
            me.PowerUsed = false; me.Played = 0; P[1 - s].Played = 0;
            me.MinionsPlayed = P[1 - s].MinionsPlayed = 0;
            for (int i = 0; i < me.BoardCount; i++)
            {
                me.Board[i].Flags &= ~Flag.Sick;
                Reveal(ref me.Board[i], false);
            }
            for (int i = 0; i < P[1 - s].BoardCount; i++) Reveal(ref P[1 - s].Board[i], true);
            int n = me.BoardCount;
            for (int i = 0; i < n; i++) starting[i] = me.Board[i].Id;
            // In order of play, which is not always left to right.
            for (int i = 1; i < n; i++)
                for (int j = i; j > 0 && PlayedAt(starting[j]) < PlayedAt(starting[j - 1]); j--)
                {
                    int x = starting[j]; starting[j] = starting[j - 1]; starting[j - 1] = x;
                }
            for (int k = 0; k < n; k++)
            {
                int i = Find(s, starting[k]);
                if (i >= 0 && me.Board[i].Text) StartOfTurnTrigger(s, i);
            }
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (((P[q].Board[i].Nightmare | P[q].Board[i].Corrupt) >> s & 1) != 0)
                        P[q].Board[i].Flags |= Flag.Dead;
            Settle();
            if (Winner >= 0) return;
            Draw(s);
            Settle();
        }

        // A random minion of either side that is not already dying.
        private int AnyMinion()
        {
            int n = 0, got = None;
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Health > 0 && !P[q].Board[i].Has(Flag.Dead) && Roll(++n) == 0) got = q * 8 + i;
            return got;
        }

        private void RepairBot(int s)
        {
            int n = 0;
            for (int q = 0; q < 2; q++)
            {
                if (P[q].Hp < P[q].MaxHp) hurt[n++] = q * 8 + Hero;
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Health < P[q].Board[i].MaxHealth) hurt[n++] = q * 8 + i;
            }
            if (n > 0) Heal(s, hurt[Roll(n)], 6);
        }

        // Alarm-o-Bot changes places with a random minion of the hand.
        private void SwapWithHand(int s, int at)
        {
            var me = P[s];
            int n = 0, got = -1;
            for (int i = 0; i < me.HandCount; i++)
                if (Kind[me.Hand[i].Card] == CardKind.Minion && Roll(++n) == 0) got = i;
            if (got < 0) return;
            int card = me.Hand[got].Card, bot = me.Board[at].Card;
            RemoveFromHand(s, got);
            Remove(me, at);
            UpdateAuras();
            me.Show(card);
            Summon(s, card);                  // the engine puts it at the right end
            ToHand(s, bot, 0, true);
        }

        private void StartOfTurnTrigger(int s, int at)
        {
            var me = P[s];
            switch (me.Board[at].Card)
            {
                case EX1_006: SwapWithHand(s, at); break;           // Alarm-o-Bot
                case EX1_102:                                       // Demolisher
                    int hit = RandomEnemy(s);
                    if (hit != None) HitNow(hit, 2);
                    break;
                case Mekka1:                                        // Homing Chicken
                    me.Board[at].Flags |= Flag.Dead;
                    Draw(s); Draw(s); Draw(s);
                    break;
                case Mekka4:                                        // Poultryizer
                    int struck = AnyMinion();
                    if (struck != None) Transform(struck, Mekka4t);
                    break;
                case NEW1_021:                                      // Doomsayer
                    for (int q = 0; q < 2; q++)
                        for (int i = 0; i < P[q].BoardCount; i++) P[q].Board[i].Flags |= Flag.Dead;
                    break;
                case EX1_341:                                       // Lightwell
                    int n = 0;
                    for (int i = 0; i < me.BoardCount; i++)
                        if (me.Board[i].Health < me.Board[i].MaxHealth) hurt[n++] = s * 8 + i;
                    if (me.Hp < me.MaxHp) hurt[n++] = s * 8 + Hero;
                    if (n > 0) Heal(s, hurt[Roll(n)], 3);
                    break;
                case EX1_557:                                       // Nat Pagle
                    if (Roll(2) == 0) Draw(s);
                    break;
            }
        }

        private static void Reveal(ref Minion m, bool taken)
        {
            if (m.Has(Flag.Concealed) && m.Has(Flag.ConcealedByFoe) == taken)
                m.Flags &= ~(Flag.Concealed | Flag.ConcealedByFoe | Flag.Stealth);
        }
    }
}
