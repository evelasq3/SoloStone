using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // The spells that take more than a line or two.
    internal sealed partial class ClassicSim
    {
        private static readonly int[] demons = { CS2_059, CS2_065, EX1_319, CS2_064, EX1_306, EX1_301 };
        private static readonly int[] hordes = { CS2_121, EX1_021, EX1_023, EX1_110, EX1_390, CS2_179 };
        private readonly int[] choosing = new int[80];

        // A random card of that race from the deck into the hand.
        private void DrawOfRace(int s, byte race)
        {
            var x = P[s];
            int n = 0;
            for (int i = 0; i < x.DeckCount; i++) if (Races[x.Deck[i]] == race) choosing[n++] = i;
            if (n == 0) return;
            int at = choosing[Roll(n)];
            short card = x.Deck[at];
            x.DeckCount--;
            Array.Copy(x.Deck, at + 1, x.Deck, at, x.DeckCount - at);
            ToHand(s, card, 0, false);
        }

        private void HolyWrath(int t)
        {
            var me = P[Current];
            int held = me.HandCount;
            Draw(Current);
            if (me.HandCount <= held) return;
            // What the card's own text takes off counts; what others change has not reached it yet.
            int cost = OwnCost(Current, me.Hand[held].Card);
            if (cost > 0) HitNow(t, SpellDamage(cost));
        }

        // A copy of a random minion of the enemy deck; a Shadow of Nothing if it holds none.
        private void Mindgames()
        {
            var foe = P[1 - Current];
            int n = 0;
            for (int i = 0; i < foe.DeckCount; i++) if (Kind[foe.Deck[i]] == CardKind.Minion) choosing[n++] = i;
            Summon(Current, n > 0 ? foe.Deck[choosing[Roll(n)]] : EX1_345t);
        }

        // The minion's Attack to both its neighbours, as if it struck them.
        private void Betrayal(int t)
        {
            int side = t >> 3, i = t & 7;
            int attack = AttackOf(side, i);
            bool poison = Poisonous[P[side].Board[i].Card] && P[side].Board[i].Text;
            bool water = P[side].Board[i].Card == CS2_033 && P[side].Board[i].Text;
            for (int k = i - 1; k <= i + 1; k += 2)
                if (k >= 0 && k < P[side].BoardCount && Hit(side * 8 + k, attack) > 0)
                {
                    if (poison) Kill(side * 8 + k);
                    if (water) Freeze(side * 8 + k);
                }
            Flush();
        }

        // Every minion back to its owner's hand, in the order they entered play.
        private void Vanish()
        {
            while (true)
            {
                int got = None, order = int.MaxValue;
                for (int q = 0; q < 2; q++)
                    for (int i = 0; i < P[q].BoardCount; i++)
                        if (P[q].Board[i].Order < order && !P[q].Board[i].Has(Flag.Dead))
                        {
                            order = P[q].Board[i].Order; got = q * 8 + i;
                        }
                if (got == None) return;
                ReturnToHand(got, 0);
            }
        }

        private void Swipe(int t)
        {
            int e = 1 - Current, theirs = e * 8 + Hero;
            var foe = P[e];
            int main = SpellDamage(4), rest = SpellDamage(1);
            Hit(t, main);
            if (t != theirs) Hit(theirs, rest);
            for (int i = 0; i < foe.BoardCount; i++) if (e * 8 + i != t) Hit(e * 8 + i, rest);
            Flush();
        }

        private void DamageTwoRandom(int e, int damage)
        {
            var x = P[e];
            if (x.BoardCount == 0) return;
            int a = Roll(x.BoardCount), b = a;
            if (x.BoardCount > 1) { b = Roll(x.BoardCount - 1); if (b >= a) b++; }
            Hit(e * 8 + a, damage);
            if (b != a) Hit(e * 8 + b, damage);
            Flush();
        }

        private void Missiles(int count)
        {
            for (int k = count; k > 0; k--)
            {
                int r = RandomEnemy(Current);
                if (r != None) HitNow(r, 1);
            }
        }

        private void ConeOfCold(int t)
        {
            int damage = SpellDamage(1), side = t >> 3, i = t & 7, first = Math.Max(0, i - 1);
            for (int k = first; k <= i + 1 && k < P[side].BoardCount; k++) Hit(side * 8 + k, damage);
            for (int k = first; k <= i + 1 && k < P[side].BoardCount; k++) Freeze(side * 8 + k);
            Flush();
        }

        private void ExplosiveShot(int t)
        {
            int main = SpellDamage(5), rest = SpellDamage(2), side = t >> 3, i = t & 7;
            Hit(t, main);
            if (i > 0) Hit(side * 8 + i - 1, rest);
            if (i + 1 < P[side].BoardCount) Hit(side * 8 + i + 1, rest);
            Flush();
        }

        // Copies of two cards of the enemy deck.
        private void ThoughtSteal()
        {
            var foe = P[1 - Current];
            if (foe.DeckCount == 0) return;
            int a = Roll(foe.DeckCount), b = a;
            if (foe.DeckCount > 1) { b = Roll(foe.DeckCount - 1); if (b >= a) b++; }
            ToHand(Current, foe.Deck[a], 0, false);
            if (b != a) ToHand(Current, foe.Deck[b], 0, false);
        }

        private void BattleRage()
        {
            var me = P[Current];
            int cards = me.Hp < me.MaxHp ? 1 : 0;
            for (int i = 0; i < me.BoardCount; i++) if (me.Board[i].Health < me.Board[i].MaxHealth) cards++;
            while (cards-- > 0) Draw(Current);
        }

        private void Brawl()
        {
            int s = Current, e = 1 - s;
            int mine = P[s].BoardCount, n = mine + P[e].BoardCount;
            if (n == 0) return;
            int winner = Roll(n);
            for (int k = 0; k < n; k++) if (k != winner) Kill(k < mine ? s * 8 + k : e * 8 + k - mine);
        }

        private void Flare()
        {
            var foe = P[1 - Current];
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++) P[q].Board[i].Flags &= ~(Flag.Stealth | Flag.Concealed | Flag.ConcealedByFoe);
            for (int i = 0; i < foe.SecretCount; i++) foe.Show(foe.Secrets[i]);
            foe.SecretCount = 0;
            Draw(Current);
        }

        private void CircleOfHealing()
        {
            int s = Current, amount = Doubled(s, 4);
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (CountText(s, EX1_591) > 0) Hit(q * 8 + i, amount);
                    else Heal(s, q * 8 + i, amount);
            Flush();
        }

        private void YseraAwakens()
        {
            int damage = SpellDamage(5);
            // Minions first, as in DamageAllBut: an Armorsmith's Armor is there when the heroes are hit.
            for (int k = 0; k < 2; k++)
            {
                int q = k == 0 ? Current : 1 - Current;
                for (int i = 0; i < P[q].BoardCount; i++) if (P[q].Board[i].Card != EX1_572) Hit(q * 8 + i, damage);
            }
            Flush();
            Hit(Current * 8 + Hero, damage);
            Hit((1 - Current) * 8 + Hero, damage);
            Flush();
        }
    }
}
