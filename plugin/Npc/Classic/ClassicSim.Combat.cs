using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // Attacks, with the Secrets that answer them, and Hero Powers.
    internal sealed partial class ClassicSim
    {
        // An attack in progress: the attacker (id 0 = hero) and its present target (id 0 = a hero).
        private struct Strike
        {
            public int Attacker, Target, TargetSide;
            public bool Stopped;
        }

        private void DoAttack(int source, int target)
        {
            int me = Current, foe = 1 - Current;
            var x = P[me]; var y = P[foe];
            var strike = new Strike
            {
                Attacker = source == Hero ? 0 : x.Board[source].Id,
                Target = (target & 7) == Hero ? 0 : y.Board[target & 7].Id,
                TargetSide = target >> 3,
            };
            // "Whenever it attacks", then the defender's Secrets.
            if (source != Hero)
            {
                for (int k = x.Board[source].Wisdom0; k > 0; k--) Draw(0);
                for (int k = x.Board[source].Wisdom1; k > 0; k--) Draw(1);
            }
            else if (x.WeaponCard == CS2_097) Heal(me, me * 8 + Hero, 2);       // Truesilver Champion
            int struckWith = source == Hero ? HeroAttackOf(me) : AttackOf(me, source);
            AttackSecrets(ref strike, strike.Target == 0, source != Hero);

            int from = strike.Attacker == 0 ? Hero : Find(me, strike.Attacker);
            int onto = strike.Target == 0 ? Hero : Find(strike.TargetSide, strike.Target);
            if (strike.Stopped || from < 0 || onto < 0)
            {
                if (from == Hero) x.Attacks++;
                else if (from >= 0) x.Board[from].Attacks++;
                Settle();
                return;
            }
            Exchange(from, strike.TargetSide, onto, struckWith);
            Settle();
        }

        // Secrets of the defender, oldest first; each sees the attack as it now stands. atHero: the first target was a
        // hero (a redirect does not change which Secrets react).
        private void AttackSecrets(ref Strike strike, bool atHero, bool byMinion)
        {
            int me = Current, foe = 1 - Current;
            var x = P[me]; var y = P[foe];
            // Vaporize does not wait for the others: it goes first, however late it was set.
            if (atHero && byMinion && TakeSecret(foe, EX1_594))
            {
                x.Board[Find(me, strike.Attacker)].Flags |= Flag.Dead;
                strike.Stopped = true;
            }
            for (int k = 0; k < y.SecretCount; k++)
            {
                int card = y.Secrets[k];
                bool fires;
                switch (card)
                {
                    case EX1_289: case EX1_610: case EX1_533: fires = atHero; break;
                    case EX1_130: fires = y.BoardCount < 7; break;
                    case EX1_554: fires = !atHero && y.BoardCount < 7; break;
                    case EX1_611: fires = byMinion; break;
                    default: fires = false; break;
                }
                // Once the attack is off, the Secrets that act on it stay; the others still react.
                if (!fires || strike.Stopped && (card == EX1_611 || card == EX1_533)) continue;
                // Misdirection stays when there is nobody else to send the blow to (a hero and no minion).
                if (card == EX1_533 && !byMinion && !OtherMinion(strike)) continue;
                TakeSecret(foe, card);
                k--;
                AttackSecret(ref strike, card, byMinion);
                if (strike.Attacker != 0)
                {
                    int i = Find(me, strike.Attacker);
                    if (i < 0 || x.Board[i].Health <= 0 || x.Board[i].Has(Flag.Dead)) strike.Stopped = true;
                }
                if (x.Hp <= 0) strike.Stopped = true;
            }
        }

        private void AttackSecret(ref Strike strike, int card, bool byMinion)
        {
            int me = Current, foe = 1 - Current;
            var x = P[me]; var y = P[foe];
            int i;
            switch (card)
            {
                case EX1_289: y.Armor += 8; break;                                              // Ice Barrier
                case EX1_610: DamageSide(me, Doubled(foe, 2 + SpellPowerOf(foe)), true); break; // Explosive Trap
                case EX1_130:                                                                   // Noble Sacrifice
                    i = Summon(foe, EX1_130a);
                    if (i >= 0) { strike.Target = y.Board[i].Id; strike.TargetSide = foe; }
                    break;
                case EX1_554:                                                                   // Snake Trap
                    for (int k = 0; k < 3; k++) Summon(foe, EX1_554t);
                    break;
                case EX1_611:                                                                   // Freezing Trap
                    i = Find(me, strike.Attacker);
                    if (i >= 0) ReturnToHand(me * 8 + i, 2);
                    strike.Stopped = true;
                    break;
                case EX1_533:                                                                   // Misdirection
                    Redirect(ref strike, byMinion);
                    break;
            }
        }

        // Any other character except the attacker and its present target.
        private bool OtherMinion(Strike strike)
        {
            foreach (var side in P)
                for (int i = 0; i < side.BoardCount; i++)
                    if (side.Board[i].Id != strike.Target && side.Board[i].Health > 0 && !side.Board[i].Has(Flag.Dead))
                        return true;
            return false;
        }

        private void Redirect(ref Strike strike, bool byMinion)
        {
            int n = 0;
            for (int q = 0; q < 2; q++)
            {
                var side = P[q];
                for (int i = 0; i < side.BoardCount; i++)
                {
                    ref Minion m = ref side.Board[i];
                    if (m.Id != strike.Attacker && m.Id != strike.Target && m.Health > 0 && !m.Has(Flag.Dead)
                        && Roll(++n) == 0)
                    {
                        strike.Target = m.Id;
                        strike.TargetSide = q;
                    }
                }
                if (q == Current && byMinion && Roll(++n) == 0) { strike.Target = 0; strike.TargetSide = Current; }
            }
        }

        // The blows themselves.
        // before: the attacker's Attack as declared. An Enrage set off by a Secret comes too late for this attack.
        private void Exchange(int from, int targetSide, int onto, int before)
        {
            int me = Current;
            var x = P[me];
            if (from != Hero) { x.Board[from].Attacks++; x.Board[from].Flags &= ~Flag.Stealth; }
            else x.Attacks++;
            int t = targetSide * 8 + onto;
            int attack = Math.Min(before, from == Hero ? HeroAttackOf(me) : AttackOf(me, from));
            int back = onto == Hero ? HeroAttackOf(targetSide) : AttackOf(targetSide, onto);
            bool bow = from == Hero && x.WeaponCard == DS1_188 && !x.Immune;       // Gladiator's Longbow
            if (bow) x.Immune = true;
            int dealt = Hit(t, attack);
            if (dealt > 0 && from != Hero && x.Board[from].Card == CS2_033 && x.Board[from].Text) Freeze(t);
            if (dealt > 0 && onto != Hero && from != Hero && Poisonous[x.Board[from].Card] && x.Board[from].Text) Kill(t);
            int taken = Hit(me * 8 + from, back);
            if (taken > 0 && onto != Hero && P[targetSide].Board[onto].Card == CS2_033
                && P[targetSide].Board[onto].Text) Freeze(me * 8 + from);           // Water Elemental
            if (taken > 0 && onto != Hero && from != Hero && Poisonous[P[targetSide].Board[onto].Card]
                && P[targetSide].Board[onto].Text) Kill(me * 8 + from);
            Flush();
            if (bow) x.Immune = false;
            if (from != Hero || x.WeaponCard < 0) return;
            if (x.WeaponCard == EX1_411 && onto != Hero)                            // Gorehowl
            {
                // At no Attack left the engine keeps the weapon.
                if (x.WeaponAttack > 0) x.WeaponAttack--;
            }
            else x.WeaponDurability--;
        }

        private void UsePower(int t)
        {
            var me = P[Current];
            me.Mana -= 2; me.PowerUsed = true;
            switch (me.Power)
            {
                case HeroPowers.Heal: Heal(Current, t, Doubled(Current, 2)); break;
                case HeroPowers.Fireblast: HitNow(t, Doubled(Current, 1)); break;
                case HeroPowers.MindSpike: HitNow(t, Doubled(Current, 2)); break;
                case HeroPowers.MindShatter: HitNow(t, Doubled(Current, 3)); break;
                case HeroPowers.Shapeshift: me.TempAttack++; me.Armor++; break;
                case HeroPowers.Totem:
                    int n = MissingTotems(Current);
                    if (n > 0) Summon(Current, targets[Roll(n)]);
                    break;
                case HeroPowers.LifeTap:
                    HitNow(Current * 8 + Hero, Doubled(Current, 2));
                    Draw(Current);
                    break;
                case HeroPowers.Dagger: Equip(Current, CS2_082); break;
                case HeroPowers.Recruit: Summon(Current, CS2_101t); break;
                case HeroPowers.Armor: me.Armor += 2; break;
                case HeroPowers.SteadyShot: HitNow((1 - Current) * 8 + Hero, Doubled(Current, 2)); break;
                case HeroPowers.Inferno: Summon(Current, EX1_tk34); break;
            }
            Settle();
        }
    }
}
