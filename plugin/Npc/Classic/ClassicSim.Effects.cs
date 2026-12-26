using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // What cards do to the table: damage, healing, cards, weapons, Secrets and minions.
    internal sealed partial class ClassicSim
    {
        private const int EyeForAnEye = 0;          // in queuedId: not a minion, but the Secret's answer

        // Damaged minions whose triggers have not run yet; empty between actions.
        private int queued;
        private readonly int[] queuedSide = new int[64], queuedId = new int[64], queuedAmount = new int[64];

        private int Find(int s, int id)
        {
            var x = P[s];
            for (int i = 0; i < x.BoardCount; i++) if (x.Board[i].Id == id) return i;
            return -1;
        }

        private int OrderOf(int s, int id)
        {
            int i = Find(s, id);
            return i < 0 ? 0 : P[s].Board[i].Order;
        }

        private int RandomMinion(int s, int except, bool alive)
        {
            var x = P[s];
            int n = 0, got = -1;
            for (int i = 0; i < x.BoardCount; i++)
                if (i != except && (!alive || x.Board[i].Health > 0 && !x.Board[i].Has(Flag.Dead)) && Roll(++n) == 0)
                    got = i;
            return got;
        }

        // A random enemy character of s that is not already dying, or None.
        private int RandomEnemy(int s)
        {
            int e = 1 - s, n = 0, got = None;
            var x = P[e];
            if (x.Hp > 0) { n = 1; got = e * 8 + Hero; }
            for (int i = 0; i < x.BoardCount; i++)
                if (x.Board[i].Health > 0 && !x.Board[i].Has(Flag.Dead) && Roll(++n) == 0) got = e * 8 + i;
            return got;
        }

        // ---- damage and healing ----------------------------------------------------------------------------------------
        // Damage lands now; its triggers wait for Flush, so every hit of one wave comes before them.
        private int Hit(int t, int n)
        {
            if (n <= 0 || t == None) return 0;
            var x = P[t >> 3];
            int i = t & 7;
            if (i == Hero)
            {
                if (x.Immune) return 0;
                int past = n - x.Armor;
                if (past > 0 && x.Hp - past <= 0 && t >> 3 != Current && TakeSecret(t >> 3, EX1_295))     // Ice Block
                {
                    x.Immune = true;
                    return 0;
                }
                if (past <= 0) x.Armor -= n;
                else { x.Armor = 0; x.Hp -= past; }
                // Eye for an Eye answers on the other player's turn, and only what got past the armor.
                if (past > 0 && t >> 3 != Current && x.SecretCount > 0 && queued < queuedId.Length && HasSecret(t >> 3, EX1_132))
                {
                    queuedSide[queued] = t >> 3; queuedAmount[queued] = past; queuedId[queued++] = EyeForAnEye;
                }
                return n;
            }
            ref Minion m = ref x.Board[i];
            if (m.Has(Flag.Immune)) return 0;
            if (m.Has(Flag.DivineShield)) { m.Flags &= ~Flag.DivineShield; return 0; }
            if (x.CommandingShout && m.Health - n < 1) n = Math.Max(0, m.Health - 1);
            if (n == 0) return 0;
            m.Health -= (short)n;
            if (queued < queuedId.Length) { queuedSide[queued] = t >> 3; queuedId[queued++] = m.Id; }
            return n;
        }

        // Runs the triggers of the damage dealt since the last call.
        private void Flush()
        {
            for (int k = 0; k < queued; k++)
            {
                int s = queuedSide[k], id = queuedId[k];
                if (id == EyeForAnEye)
                {
                    int n = queuedAmount[k];
                    if (TakeSecret(s, EX1_132)) Hit((1 - s) * 8 + Hero, Doubled(s, n + SpellPowerOf(s)));
                    continue;
                }
                for (int q = 0; q < 2; q++)
                    for (int i = 0; i < P[q].BoardCount; i++)
                    {
                        ref Minion m = ref P[q].Board[i];
                        if (!m.Text) continue;
                        if (m.Card == EX1_604) m.Attack++;                              // Frothing Berserker
                        else if (m.Card == EX1_402 && q == s) P[q].Armor++;             // Armorsmith
                        else if (m.Id == id && m.Card == EX1_007) Draw(q);              // Acolyte of Pain
                        else if (m.Id == id && m.Card == EX1_399) m.Attack += 3;        // Gurubashi Berserker
                    }
            }
            queued = 0;
        }

        private int HitNow(int t, int n)
        {
            n = Hit(t, n);
            Flush();
            return n;
        }

        private void DamageAllBut(int except, int n)
        {
            // Minions first, and what their damage sets off (Armorsmith) happens before the heroes are hit.
            for (int k = 0; k < 2; k++)
            {
                int s = k == 0 ? Current : 1 - Current;
                for (int i = 0; i < P[s].BoardCount; i++) if (s * 8 + i != except) Hit(s * 8 + i, n);
            }
            Flush();
            for (int k = 0; k < 2; k++)
            {
                int s = k == 0 ? Current : 1 - Current;
                if (s * 8 + Hero != except) Hit(s * 8 + Hero, n);
            }
            Flush();
        }

        private void DamageSide(int s, int n, bool hero)
        {
            if (hero) Hit(s * 8 + Hero, n);
            for (int i = 0; i < P[s].BoardCount; i++) Hit(s * 8 + i, n);
            Flush();
        }

        // Healing by a card or power of side s (Auchenai Soulpriest turns it into damage).
        private void Heal(int s, int t, int n)
        {
            if (t == None) return;
            if (CountText(s, EX1_591) > 0) { HitNow(t, n); return; }
            var x = P[t >> 3];
            int i = t & 7;
            if (i == Hero)
            {
                if (x.Hp >= x.MaxHp || n <= 0) return;
                x.Hp = Math.Min(x.MaxHp, x.Hp + n);
                WhenHealed();
                return;
            }
            ref Minion m = ref x.Board[i];
            if (m.Health >= m.MaxHealth || n <= 0) return;
            m.Health = (short)Math.Min(m.MaxHealth, m.Health + n);
            WhenHealed();
            for (int q = 0; q < 2; q++)
                for (int k = CountText(q, CS2_235); k > 0; k--) Draw(q);                // Northshire Cleric
        }

        // Lightwarden, on either side.
        private void WhenHealed()
        {
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Card == EX1_001 && P[q].Board[i].Text) P[q].Board[i].Attack += 2;
        }

        // Prophet Velen doubles spell and Hero Power numbers.
        private int Doubled(int s, int n)
        {
            for (int k = CountText(s, EX1_350); k > 0; k--) n *= 2;
            return n;
        }

        // A damaging spell of the current player.
        private int SpellDamage(int n) => Doubled(Current, n + SpellPowerOf(Current));

        // ---- cards, weapons and Secrets --------------------------------------------------------------------------------
        public void Draw(int s)
        {
            var x = P[s];
            if (x.DeckCount == 0) { Hit(s * 8 + Hero, ++x.Fatigue); return; }
            ToHand(s, TakeFromDeck(x), 0, false);
        }

        // A card that does not fit the hand is burned, and everyone sees it.
        private void ToHand(int s, int card, int costMod, bool isPublic)
        {
            var x = P[s];
            if (x.HandCount >= 10) { x.Show(card); return; }
            x.Hand[x.HandCount++] = new HeldCard
            {
                Id = NextId++, Card = (short)card, CostMod = (sbyte)costMod, Public = isPublic,
            };
        }

        private void RemoveFromHand(int s, int i)
        {
            var x = P[s];
            x.HandCount--;
            for (int k = i; k < x.HandCount; k++) x.Hand[k] = x.Hand[k + 1];
        }

        private void Discard(int s)
        {
            var x = P[s];
            if (x.HandCount == 0) return;
            int i = Roll(x.HandCount);
            x.Show(x.Hand[i].Card);
            RemoveFromHand(s, i);
        }

        private void Equip(int s, int card)
        {
            var x = P[s];
            x.WeaponCard = card; x.WeaponAttack = Attack[card]; x.WeaponDurability = Health[card];
        }

        private void BreakWeapon(int s)
        {
            var x = P[s];
            x.WeaponCard = -1; x.WeaponAttack = x.WeaponDurability = 0;
            // A Charge given to a Southsea Deckhand goes with the weapon, as the engine has it.
            for (int i = 0; i < x.BoardCount; i++)
                if (x.Board[i].Card == CS2_146 && x.Board[i].Text) x.Board[i].Flags &= ~Flag.Charge;
        }

        private bool HasSecret(int s, int card)
        {
            var x = P[s];
            for (int i = 0; i < x.SecretCount; i++) if (x.Secrets[i] == card) return true;
            return false;
        }

        // Reveals that Secret if s has it.
        private bool TakeSecret(int s, int card)
        {
            var x = P[s];
            for (int i = 0; i < x.SecretCount; i++)
            {
                if (x.Secrets[i] != card) continue;
                x.SecretCount--;
                for (int k = i; k < x.SecretCount; k++) x.Secrets[k] = x.Secrets[k + 1];
                x.Show(card);
                for (int q = 0; q < 2; q++) if (P[q].WeaponCard == EX1_536) P[q].WeaponDurability++;     // Eaglehorn
                return true;
            }
            return false;
        }

        // ---- minions ---------------------------------------------------------------------------------------------------
        // Places a minion; returns its slot, or -1 on a full board.
        private int Put(int s, int card, int position = 99)
        {
            var x = P[s];
            if (x.BoardCount >= 7) return -1;
            if (position > x.BoardCount) position = x.BoardCount;
            for (int k = x.BoardCount; k > position; k--) x.Board[k] = x.Board[k - 1];
            x.BoardCount++;
            x.Board[position] = new Minion
            {
                Id = NextId++, Order = ++PlayOrder, Card = (short)card, Attack = Attack[card], Health = Health[card],
                MaxHealth = Health[card], Flags = Keywords[card] | Flag.Sick,
            };
            UpdateAuras();
            return position;
        }

        // "Whenever you summon": runs before the new minion's Battlecry.
        private void WhenSummoned(int s, int id)
        {
            int i = Find(s, id);
            if (i < 0) return;
            var x = P[s];
            if (Races[x.Board[i].Card] == Beast)
                for (int k = CountTextBut(s, CS2_237, i); k > 0; k--) Draw(s);                  // Starving Buzzard
            if (AttackOf(s, i) <= 3 && CountTextBut(s, EX1_084, i) > 0)                         // Warsong Commander
                x.Board[i].Flags |= Flag.Charge;
            if (Races[x.Board[i].Card] != Murloc) return;
            for (int q = 0; q < 2; q++)                                                        // Murloc Tidecaller
                for (int j = 0; j < P[q].BoardCount; j++)
                    if (P[q].Board[j].Card == EX1_509 && P[q].Board[j].Text && P[q].Board[j].Id != id)
                        P[q].Board[j].Attack++;
        }

        private int CountTextBut(int s, int card, int except)
        {
            int n = 0;
            var x = P[s];
            for (int i = 0; i < x.BoardCount; i++) if (i != except && x.Board[i].Card == card && x.Board[i].Text) n++;
            return n;
        }

        private readonly int[] jugglers = new int[8];

        // "After you summon": Sword of Justice, then Knife Juggler.
        private void AfterSummoned(int s, int id)
        {
            var x = P[s];
            int at = Find(s, id);
            if (at >= 0 && x.WeaponCard == EX1_366)
            {
                x.Board[at].Attack++; x.Board[at].Health++; x.Board[at].MaxHealth++;
                x.WeaponDurability--;       // a spent sword still works until the table next settles
            }
            int n = 0;
            for (int i = 0; i < x.BoardCount; i++)
                if (x.Board[i].Card == NEW1_019 && x.Board[i].Text && x.Board[i].Id != id) jugglers[n++] = x.Board[i].Id;
            for (int k = 0; k < n; k++)
            {
                int t = RandomEnemy(s);
                if (t != None) HitNow(t, 1);
            }
        }

        private int Summon(int s, int card, int position = 99)
        {
            int i = Put(s, card, position);
            if (i < 0) return -1;
            int id = P[s].Board[i].Id;
            WhenSummoned(s, id);
            AfterSummoned(s, id);
            return Find(s, id);
        }

        private void Remove(Side x, int i)
        {
            x.BoardCount--;
            for (int k = i; k < x.BoardCount; k++) x.Board[k] = x.Board[k + 1];
        }

        private void Steal(int from, int i, int to)
        {
            var x = P[from]; var y = P[to];
            var m = x.Board[i];
            Remove(x, i);
            // It leaves every aura before it enters the other side: a damaged Murloc gains 1 Health by this.
            m.MaxHealth -= m.AuraHealth;
            if (m.Health > m.MaxHealth) m.Health = m.MaxHealth;
            m.AuraHealth = m.AuraAttack = 0;
            UpdateAuras();
            m.Flags = (m.Flags | Flag.Sick) & ~Flag.Borrowed;
            m.Attacks = 0;
            // Conceal still ends when the turn of the player who cast it starts.
            if (m.Has(Flag.Concealed)) m.Flags ^= Flag.ConcealedByFoe;
            if (y.BoardCount < 7) { m.Order = ++PlayOrder; y.Board[y.BoardCount++] = m; }
            UpdateAuras();
        }

        private void ReturnToHand(int t, int costMod)
        {
            var x = P[t >> 3];
            int i = t & 7;
            if (x.HandCount >= 10) { x.Board[i].Flags |= Flag.Dead; return; }
            int card = x.Board[i].Card;
            Remove(x, i);
            ToHand(t >> 3, card, costMod, true);
            UpdateAuras();
        }

        private void Buff(int t, int attack, int health, int flags = 0)
        {
            ref Minion m = ref P[t >> 3].Board[t & 7];
            m.Attack += (short)attack; m.Health += (short)health; m.MaxHealth += (short)health; m.Flags |= flags;
        }

        private void Silence(int t)
        {
            ref Minion m = ref P[t >> 3].Board[t & 7];
            m.Flags = m.Flags & (Flag.Sick | Flag.Dead | Flag.Borrowed) | Flag.Silenced;
            m.Attack = Attack[m.Card]; m.TempAttack = 0; m.Wisdom0 = m.Wisdom1 = m.Nightmare = 0;
            m.Corrupt = m.Treants = m.Ancestral = m.SpellBonus = 0;
            short max = (short)(Health[m.Card] + m.AuraHealth);
            if (m.Health > max) m.Health = max;
            else if (max > m.MaxHealth) m.Health += (short)(max - m.MaxHealth);
            m.MaxHealth = max;
            if (m.Has(Flag.Borrowed)) { Steal(t >> 3, t & 7, 1 - (t >> 3)); return; }     // Shadow Madness ends
            UpdateAuras();
        }

        private void Transform(int t, int card)
        {
            ref Minion m = ref P[t >> 3].Board[t & 7];
            m = new Minion
            {
                Id = NextId++, Order = m.Order, Card = (short)card, Attack = Attack[card], Health = Health[card],
                MaxHealth = Health[card], Flags = Keywords[card] | Flag.Sick,
            };
            UpdateAuras();
        }

        private void Freeze(int t)
        {
            if ((t & 7) == Hero) P[t >> 3].Frozen = true;
            else P[t >> 3].Board[t & 7].Flags |= Flag.Frozen;
        }

        private void Kill(int t) => P[t >> 3].Board[t & 7].Flags |= Flag.Dead;
    }
}
