using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // Playing a card from hand: the shared steps, weapons, minions and their Battlecries.
    internal sealed partial class ClassicSim
    {
        private void PlayCard(int hand, int target, int choice, int position)
        {
            int s = Current;
            var me = P[s];
            int card = me.Hand[hand].Card, cost = CostOf(s, hand);
            // Shown before, returned to the hand and played again: one copy, not two.
            bool shownBefore = me.Hand[hand].Public && card != GAME_005;
            me.Mana -= cost;
            RemoveFromHand(s, hand);
            bool combo = me.Played > 0;
            me.Played++;
            if (Kind[card] == CardKind.Minion) me.MinionsPlayed++;
            if (!(Kind[card] == CardKind.Spell && HasSecret(1 - s, EX1_287)))     // a countered spell owes nothing
                me.OverloadOwed += Overload[card];
            if (Overload[card] > 0) GrowUnboundElementals(s);
            if (Secret[card])
            {
                me.KirinTor = false;
                if (!HasSecret(1 - s, EX1_287)) GrowSecretkeepers();        // a countered Secret is not played
            }
            else if (!shownBefore) me.Show(card);
            if (Kind[card] == CardKind.Spell) PlaySpell(card, target, choice, combo);
            else if (Kind[card] == CardKind.Weapon)
            {
                target = Kept(target, WhenPlayed(s, 0));
                Equip(s, card);
                if (card == EX1_133 && target != None) HitNow(target, combo ? 2 : 1);      // Perdition's Blade
                Settle();
            }
            else PlayMinion(card, target, choice, position, combo);
        }

        // "Whenever you play a card": what was there before it. Returns the slot a Flame of Azzinoth took, or -1.
        private int WhenPlayed(int s, int playedId)
        {
            var me = P[s];
            int n = 0, taken = -1;
            for (int i = 0; i < me.BoardCount; i++) if (me.Board[i].Id != playedId) there[n++] = me.Board[i].Id;
            for (int k = 0; k < n; k++)
            {
                int i = Find(s, there[k]);
                if (i < 0 || !me.Board[i].Text) continue;
                if (me.Board[i].Card == EX1_044)                                    // Questing Adventurer
                {
                    me.Board[i].Attack++; me.Board[i].Health++; me.Board[i].MaxHealth++;
                }
                else if (me.Board[i].Card == EX1_614 && Summon(s, EX1_614t, i + 1) >= 0) taken = i + 1;     // Illidan
            }
            return taken;
        }

        // The same character after a minion of the current player has moved in at `slot`.
        private int Kept(int target, int slot)
            => slot >= 0 && target != None && (target & 7) != Hero && target >> 3 == Current && (target & 7) >= slot
                ? target + 1 : target;

        private void GrowUnboundElementals(int s)
        {
            var me = P[s];
            for (int i = 0; i < me.BoardCount; i++)
                if (me.Board[i].Card == EX1_258 && me.Board[i].Text)
                {
                    me.Board[i].Attack++; me.Board[i].Health++; me.Board[i].MaxHealth++;
                }
        }

        private void GrowSecretkeepers()
        {
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Card == EX1_080 && P[q].Board[i].Text)
                    {
                        P[q].Board[i].Attack++; P[q].Board[i].Health++; P[q].Board[i].MaxHealth++;
                    }
        }

        private readonly int[] there = new int[8];

        private void PlayMinion(int card, int target, int choice, int position, bool combo)
        {
            int s = Current, e = 1 - s;
            var me = P[s];
            int at = Put(s, card, position), id = me.Board[at].Id;
            // The target keeps its identity when the new body shifts the row.
            if (target != None && (target & 7) != Hero && target >> 3 == s && (target & 7) >= at) target++;
            target = Kept(target, WhenPlayed(s, id));
            WhenSummoned(s, id);
            at = Find(s, id);
            if (at < 0) { Settle(); return; }
            Battlecry(card, id, at, target, choice, combo);
            Settle();
            if (Winner >= 0) return;
            // After it is played: the opponent's Secrets, then "after you summon".
            if (Find(s, id) >= 0)
            {
                var foe = P[e];
                for (int k = 0; k < foe.SecretCount; k++)
                {
                    int i = Find(s, id);
                    if (foe.Secrets[k] == EX1_609)                                  // Snipe
                    {
                        if (i < 0) continue;
                        TakeSecret(e, EX1_609);
                        k--;
                        HitNow(s * 8 + i, Doubled(e, 4 + SpellPowerOf(e)));
                    }
                    else if (foe.Secrets[k] == EX1_379)                             // Repentance
                    {
                        if (i < 0) continue;
                        TakeSecret(e, EX1_379);
                        k--;
                        SetHealth(ref me.Board[i], 1);
                    }
                    else if (foe.Secrets[k] == EX1_294 && foe.BoardCount < 7)       // Mirror Entity
                    {
                        if (i < 0) continue;
                        TakeSecret(e, EX1_294);
                        k--;
                        CopyMinion(me.Board[i], e);
                    }
                }
                AfterSummoned(s, id);
            }
            Settle();
        }

        // Mirror Entity's copy, with the original's buffs and damage but without its auras.
        private void CopyMinion(Minion original, int s)
        {
            int i = Put(s, original.Card);
            if (i < 0) return;
            var x = P[s];
            var copy = original;
            copy.Id = x.Board[i].Id; copy.Order = x.Board[i].Order; copy.Attacks = 0;
            copy.MaxHealth -= copy.AuraHealth; copy.Health -= copy.AuraHealth; copy.AuraHealth = copy.AuraAttack = 0;
            copy.Flags = copy.Flags & ~Flag.Borrowed | Flag.Sick;
            x.Board[i] = copy;
            UpdateAuras();
            WhenSummoned(s, copy.Id);
            AfterSummoned(s, copy.Id);
        }

        private void Battlecry(int card, int id, int at, int t, int choice, bool combo)
        {
            int s = Current, e = 1 - s, mine = s * 8 + Hero, theirs = e * 8 + Hero, self = s * 8 + at;
            var me = P[s]; var foe = P[e];
            bool aimed = t != None;
            switch (card)
            {
                case CS2_042: if (aimed) HitNow(t, 3); break;                       // Fire Elemental
                case CS2_064: DamageAllBut(self, 1); break;                         // Dread Infernal
                case CS2_088: Heal(s, mine, 6); break;                              // Guardian of Kings
                case CS2_117: if (aimed) Heal(s, t, 3); break;                      // Earthen Ring Farseer
                case CS2_147: case EX1_015: case EX1_284: Draw(s); break;
                case CS2_181: HitNow(self, 4); break;                               // Injured Blademaster
                case CS2_188: case EX1_046:                                         // +2 Attack this turn
                    if (aimed) P[t >> 3].Board[t & 7].TempAttack += 2;
                    break;
                case CS2_196: Summon(s, CS2_boar, at + 1); break;                   // Razorfen Hunter
                case CS2_203: case EX1_048: if (aimed) Silence(t); break;
                case DS1_070: if (aimed) Buff(t, 2, 2, Flag.Taunt); break;          // Houndmaster
                case EX1_002: case EX1_005: if (aimed) Kill(t); break;
                case EX1_014:                                                       // King Mukla
                    ToHand(e, EX1_014t, 0, true); ToHand(e, EX1_014t, 0, true);
                    break;
                case EX1_019: if (aimed) Buff(t, 1, 1); break;                      // Shattered Sun Cleric
                case EX1_043:                                                       // Twilight Drake
                    me.Board[at].Health += (short)me.HandCount; me.Board[at].MaxHealth += (short)me.HandCount;
                    break;
                case EX1_049: if (aimed) ReturnToHand(t, 0); break;                 // Youthful Brewmaster
                case EX1_050: Draw(s); Draw(s); Draw(e); Draw(e); break;            // Coldlight Oracle
                case EX1_058:                                                       // Sunfury Protector
                    if (at > 0) me.Board[at - 1].Flags |= Flag.Taunt;
                    if (at + 1 < me.BoardCount) me.Board[at + 1].Flags |= Flag.Taunt;
                    break;
                case EX1_066: BreakWeapon(e); break;                                // Acidic Swamp Ooze
                case EX1_089: if (foe.Crystals < 10) foe.Crystals++; break;         // Arcane Golem
                case EX1_091:                                                       // Cabal Shadow Priest
                    if (!aimed) break;
                    if (me.BoardCount < 7) Steal(e, t & 7, s);
                    else Kill(t);                                                   // no room: it is destroyed
                    break;
                case EX1_093:                                                       // Defender of Argus
                    if (at > 0) Buff(self - 1, 1, 1, Flag.Taunt);
                    if (at + 1 < me.BoardCount) Buff(self + 1, 1, 1, Flag.Taunt);
                    break;
                case EX1_116: Summon(e, EX1_116t); Summon(e, EX1_116t); break;      // Leeroy Jenkins
                case EX1_131: if (combo) Summon(s, EX1_131t, at + 1); break;        // Defias Ringleader
                case EX1_134: if (combo && aimed) HitNow(t, 2); break;              // SI:7 Agent
                case EX1_165:                                                       // Druid of the Claw
                    if (choice == 1) me.Board[at].Flags |= Flag.Charge;
                    else Buff(self, 0, 2, Flag.Taunt);
                    me.Board[at].Card = (short)(choice == 1 ? EX1_165t1 : EX1_165t2);
                    break;
                case EX1_166:                                                       // Keeper of the Grove
                    if (aimed) { if (choice == 1) HitNow(t, 2); else Silence(t); }
                    break;
                case EX1_178:                                                       // Ancient of War
                    if (choice == 1) Buff(self, 0, 5, Flag.Taunt); else Buff(self, 5, 0);
                    break;
                case EX1_310: Discard(s); Discard(s); break;                        // Doomguard
                case EX1_319: HitNow(mine, 3); break;                               // Flame Imp
                case EX1_323: BecomeJaraxxus(at); break;
                case EX1_362: if (aimed) P[t >> 3].Board[t & 7].Flags |= Flag.DivineShield; break;
                case EX1_382: if (aimed) SetAttack(t, 1); break;                    // Aldor Peacekeeper
                case EX1_398: Equip(s, EX1_398t); break;                            // Arathi Weaponsmith
                case EX1_558:                                                       // Harrison Jones
                    if (foe.WeaponCard < 0) break;
                    int cards = foe.WeaponDurability;
                    BreakWeapon(e);
                    while (cards-- > 0) Draw(s);
                    break;
                case EX1_561: if (aimed) P[t >> 3].Hp = 15; break;                  // Alexstrasza
                case EX1_564: if (aimed) BecomeCopy(at, t); break;                  // Faceless Manipulator
                case EX1_573:                                                       // Cenarius
                    if (choice == 1)
                    {
                        for (int i = 0; i < me.BoardCount; i++) if (i != at) Buff(s * 8 + i, 2, 2);
                    }
                    else if (me.BoardCount < 7)
                    {
                        Summon(s, EX1_573t, at);
                        Summon(s, EX1_573t, at + 2);
                    }
                    break;
                case EX1_590:                                                       // Blood Knight
                    int shields = 0;
                    for (int q = 0; q < 2; q++)
                        for (int i = 0; i < P[q].BoardCount; i++)
                            if (P[q].Board[i].Has(Flag.DivineShield))
                            {
                                P[q].Board[i].Flags &= ~Flag.DivineShield;
                                shields++;
                            }
                    Buff(self, 3 * shields, 3 * shields);
                    break;
                case EX1_593: HitNow(theirs, 3); break;                             // Nightblade
                case EX1_603: if (aimed) { HitNow(t, 1); P[t >> 3].Board[t & 7].Attack += 2; } break;
                case EX1_612: me.KirinTor = true; break;                            // Kirin Tor Mage
                case EX1_613:                                                       // Edwin VanCleef
                    int buff = 2 * (me.Played - 1);
                    if (buff > 0) Buff(self, buff, buff);
                    break;
                case EX1_623: if (aimed) Buff(t, 0, 3); break;                      // Temple Enforcer
                case NEW1_008:                                                      // Ancient of Lore
                    if (choice == 1) { Draw(s); Draw(s); }
                    else if (aimed) Heal(s, t, 5);
                    break;
                case NEW1_018: me.Board[at].Attack += (short)WeaponAttackOf(s); break;      // Bloodsail Raider
                case NEW1_030: DestroyForDeathwing(id); break;
                case CS2_141: case CS2_189: if (aimed) HitNow(t, 1); break;
                case CS2_150: if (aimed) HitNow(t, 2); break;
                case CS2_151: Summon(s, CS2_152, at + 1); break;                    // Silver Hand Knight
                case CS2_226:                                                       // Frostwolf Warlord
                    int others = me.BoardCount - 1;
                    if (others > 0) Buff(self, others, others);
                    break;
                case DS1_055:                                                       // Darkscale Healer
                    Heal(s, mine, 2);
                    for (int i = 0; i < me.BoardCount; i++) Heal(s, s * 8 + i, 2);
                    break;
                case EX1_011: if (aimed) Heal(s, t, 2); break;                      // Voodoo Doctor
                case EX1_025: Summon(s, EX1_025t, at + 1); break;                   // Dragonling Mechanic
                case EX1_057: if (aimed) ReturnToHand(t, 0); break;                 // Ancient Brewmaster
                case EX1_059: if (aimed) SwapStats(t); break;                       // Crazed Alchemist
                case EX1_082: MadBomber(id); break;
                case EX1_083: Tinker(id); break;
                case EX1_085:                                                       // Mind Control Tech
                    if (foe.BoardCount >= 4)
                    {
                        int taken = Roll(foe.BoardCount);
                        if (me.BoardCount >= 7) Kill(e * 8 + taken);
                        else Steal(e, taken, s);
                    }
                    break;
                case EX1_103:                                                       // Coldlight Seer
                    for (int q = 0; q < 2; q++)
                        for (int i = 0; i < P[q].BoardCount; i++)
                            if (Races[P[q].Board[i].Card] == Murloc && P[q].Board[i].Id != id) Buff(q * 8 + i, 0, 2);
                    break;
                case EX1_112: Summon(s, Mekka1 + Roll(4), at + 1); break;           // Gelbin Mekkatorque
                case EX1_283: if (aimed) Freeze(t); break;                          // Frost Elemental
                case EX1_301:                                                       // Felguard
                    if (me.Crystals > 0) me.Crystals--;
                    break;
                case EX1_304: Devour(at); break;                                    // Void Terror
                case EX1_306: Discard(s); break;                                    // Felstalker
                case EX1_313: HitNow(mine, 5); break;                               // Pit Lord
                case EX1_506: Summon(s, EX1_506a, at + 1); break;                   // Murloc Tidehunter
                case EX1_562: Whelps(id); break;                                    // Onyxia
                case EX1_583: Heal(s, mine, 4); break;                              // Priestess of Elune
                case EX1_584:                                                       // Ancient Mage
                    if (at > 0) me.Board[at - 1].SpellBonus++;
                    if (at + 1 < me.BoardCount) me.Board[at + 1].SpellBonus++;
                    break;
                case EX1_587: if (aimed) P[t >> 3].Board[t & 7].Flags |= Flag.Windfury; break;      // Windspeaker
                case NEW1_005: if (combo && aimed) ReturnToHand(t, 0); break;       // Kidnapper
                case NEW1_014: if (aimed) P[t >> 3].Board[t & 7].Flags |= Flag.Stealth; break;      // Master of Disguise
                case NEW1_016: DrawOfRace(s, Pirate); break;                        // Captain's Parrot
                case NEW1_017:                                                      // Hungry Crab
                    if (aimed) { Kill(t); Buff(self, 2, 2); }
                    break;
                case NEW1_024:                                                      // Captain Greenskin
                    if (me.WeaponCard >= 0) { me.WeaponAttack++; me.WeaponDurability++; }
                    break;
                case NEW1_025:                                                      // Bloodsail Corsair
                    if (foe.WeaponCard >= 0 && --foe.WeaponDurability <= 0) BreakWeapon(e);
                    break;
                case NEW1_029: foe.FreeSpells = true; break;                        // Millhouse Manastorm
                case PRO_001:                                                       // Elite Tauren Chieftain
                    ToHand(s, PRO_001a + Roll(3), 0, false);
                    ToHand(e, PRO_001a + Roll(3), 0, false);
                    break;
                case NEW1_041:                                                      // Stampeding Kodo
                    int n = 0, got = -1;
                    for (int i = 0; i < foe.BoardCount; i++) if (AttackOf(e, i) <= 2 && Roll(++n) == 0) got = i;
                    if (got >= 0) Kill(e * 8 + got);
                    break;
            }
        }

        private void SwapStats(int t)
        {
            ref Minion m = ref P[t >> 3].Board[t & 7];
            int attack = AttackOf(t >> 3, t & 7), health = m.Health;
            SetAttack(t, health);                       // first: an Enrage it ends still takes its bonus back
            m.Health = m.MaxHealth = (short)(attack + m.AuraHealth);
        }

        // Three single points of damage at random other characters.
        private void MadBomber(int id)
        {
            for (int k = 0; k < 3; k++)
            {
                int n = 0, got = None;
                for (int q = 0; q < 2; q++)
                {
                    var x = P[q];
                    if (x.Hp > 0 && Roll(++n) == 0) got = q * 8 + Hero;
                    for (int i = 0; i < x.BoardCount; i++)
                        if (x.Board[i].Id != id && x.Board[i].Health > 0 && !x.Board[i].Has(Flag.Dead) && Roll(++n) == 0)
                            got = q * 8 + i;
                }
                if (got != None) HitNow(got, 1);
            }
        }

        // Tinkmaster: another random minion becomes a Squirrel or a Devilsaur.
        private void Tinker(int id)
        {
            int n = 0, got = None;
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Id != id && Roll(++n) == 0) got = q * 8 + i;
            if (got != None) Transform(got, Roll(2) == 0 ? EX1_tk28 : EX1_tk29);
        }

        // Void Terror destroys its neighbours and takes their Attack and Health.
        private void Devour(int at)
        {
            var me = P[Current];
            int attack = 0, health = 0;
            for (int i = at - 1; i <= at + 1; i += 2)
                if (i >= 0 && i < me.BoardCount)
                {
                    attack += AttackOf(Current, i); health += me.Board[i].Health;
                    Kill(Current * 8 + i);
                }
            if (attack > 0 || health > 0) Buff(Current * 8 + at, attack, health);
        }

        // Onyxia fills the board with Whelps, to the right and to the left in turn.
        private void Whelps(int id)
        {
            for (int k = 0; k < 3; k++)
            {
                int i = Find(Current, id);
                if (i < 0) return;
                Summon(Current, EX1_116t, i + 1);
                i = Find(Current, id);
                if (i < 0) return;
                Summon(Current, EX1_116t, i);
            }
        }

        private void SetAttack(int t, int attack)
        {
            ref Minion m = ref P[t >> 3].Board[t & 7];
            // Setting the Attack overwrites a running Enrage, which still takes its bonus back when healed.
            m.Attack = (short)(attack - Enrage(ref m)); m.TempAttack = 0;
        }

        private void BecomeJaraxxus(int at)
        {
            var me = P[Current];
            Remove(me, at);
            me.Hp = me.MaxHp = 15; me.Fatigue = 0; me.Armor = 0;
            me.Power = HeroPowers.Inferno; me.PowerUsed = false;
            Equip(Current, EX1_323w);
            UpdateAuras();
        }

        private void BecomeCopy(int at, int t)
        {
            var me = P[Current];
            var copy = P[t >> 3].Board[t & 7];
            copy.Id = me.Board[at].Id; copy.Order = me.Board[at].Order; copy.Attacks = 0;
            copy.Attack += copy.TempAttack; copy.TempAttack = 0;
            copy.MaxHealth -= copy.AuraHealth; copy.Health -= copy.AuraHealth; copy.AuraHealth = copy.AuraAttack = 0;
            // A borrowed minion's copy keeps the lent Charge, and nothing takes it back.
            if (copy.Has(Flag.Borrowed)) copy.Flags |= Flag.Charge;
            // An Immune minion's copy stays Immune.
            if (copy.Has(Flag.Immune)) copy.Flags |= Flag.ImmuneForGood;
            // The engine copies these without the trigger that would ever run them: they do nothing on the copy.
            copy.Flags = copy.Flags & ~(Flag.Borrowed | Flag.Doomed | Flag.Concealed | Flag.ConcealedByFoe) | Flag.Sick;
            copy.Wisdom0 = copy.Wisdom1 = copy.Corrupt = 0;
            me.Board[at] = copy;
            UpdateAuras();
        }

        // Deathwing destroys every other minion and discards the hand.
        private void DestroyForDeathwing(int id)
        {
            var me = P[Current];
            for (int q = 0; q < 2; q++)
                for (int i = 0; i < P[q].BoardCount; i++)
                    if (P[q].Board[i].Id != id) P[q].Board[i].Flags |= Flag.Dead;
            for (int i = 0; i < me.HandCount; i++) me.Show(me.Hand[i].Card);
            me.HandCount = 0;
        }
    }
}
