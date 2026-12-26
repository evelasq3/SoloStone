using System;

namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // Spells: the shared steps and what each one does.
    internal sealed partial class ClassicSim
    {
        private readonly int[] casters = new int[8];     // the minions that were there when the spell was cast

        private void PlaySpell(int card, int t, int choice, bool combo)
        {
            int s = Current, e = 1 - s;
            var me = P[s]; var foe = P[e];
            me.Preparation = false;
            int targetId = t != None && (t & 7) != Hero ? P[t >> 3].Board[t & 7].Id : 0;
            // A countered spell sets off nothing.
            if (foe.SecretCount > 0 && HasSecret(e, EX1_287) && TakeSecret(e, EX1_287)) { Settle(); return; }
            // "Whenever you play a card", then "whenever you cast a spell".
            t = Kept(t, WhenPlayed(s, 0));
            int count = me.BoardCount;
            for (int i = 0; i < count; i++) casters[i] = me.Board[i].Id;
            for (int k = 0; k < count; k++)
            {
                int i = Find(s, casters[k]);
                if (i >= 0 && me.Board[i].Text) SpellTrigger(s, i);
            }
            // Lorewalker Cho, on either side, hands the other player a copy.
            for (int k = CountText(0, EX1_100) + CountText(1, EX1_100); k > 0; k--) ToHand(e, card, 0, true);
            Settle();
            if (Winner >= 0) return;
            bool targetGone = false;
            if (targetId != 0)
            {
                int i = Find(t >> 3, targetId);
                if (i < 0) targetGone = true;
                else t = (t >> 3) * 8 + i;
            }
            // A spell aimed at a minion finds Spellbender's 1/3 in its place.
            if (targetId != 0 && !targetGone && foe.BoardCount < 7 && TakeSecret(e, tt_010))
            {
                int bender = Summon(e, tt_010a);
                if (bender >= 0) t = e * 8 + bender;
            }
            if (Secret[card]) { if (me.SecretCount < 5) me.Secrets[me.SecretCount++] = (short)card; }
            else if (!targetGone) Cast(card, t, choice, combo);
            Settle();
            // With Tracking's choice still open, the spell is not yet over.
            if (Winner >= 0 || PickCount > 0) return;
            // "After you cast a spell": Wild Pyromancer, if it was there before the spell.
            int pyromancers = 0;
            for (int i = 0; i < me.BoardCount; i++)
                if (me.Board[i].Card == NEW1_020 && me.Board[i].Text && Array.IndexOf(casters, me.Board[i].Id, 0, count) >= 0)
                    pyromancers++;
            Pyromancers(pyromancers);
        }

        private void Pyromancers(int count)
        {
            for (; count > 0; count--)
            {
                DamageSide(0, 1, false);
                DamageSide(1, 1, false);
            }
            Settle();
        }

        // What waited for Tracking's choice.
        private void AfterPick()
        {
            var me = P[Current];
            int pyromancers = 0;
            for (int i = 0; i < me.BoardCount; i++)
                if (me.Board[i].Card == NEW1_020 && me.Board[i].Text) pyromancers++;
            Pyromancers(pyromancers);
        }

        // Hunter's Mark and Equality: the new Health, with an aura's bonus still on top.
        private static void SetHealth(ref Minion m, int health)
            => m.Health = m.MaxHealth = (short)(health + m.AuraHealth);

        private void SpellTrigger(int s, int i)
        {
            var me = P[s];
            switch (me.Board[i].Card)
            {
                case EX1_055: me.Board[i].TempAttack += 2; break;              // Mana Addict
                case NEW1_012: me.Board[i].Attack++; break;                    // Mana Wyrm
                case EX1_095: Draw(s); break;                                  // Gadgetzan Auctioneer
                case EX1_559: ToHand(s, CS2_029, 0, false); break;             // Archmage Antonidas
                case NEW1_026: Summon(s, NEW1_026t, i + 1); break;             // Violet Teacher
            }
        }

        private void Cast(int card, int t, int choice, bool combo)
        {
            int s = Current, e = 1 - s, mine = s * 8 + Hero, theirs = e * 8 + Hero;
            var me = P[s]; var foe = P[e];
            switch (card)
            {
                case CS1_112:                                                   // Holy Nova
                    DamageSide(e, SpellDamage(2), true);
                    int healed = Doubled(s, 2);
                    Heal(s, mine, healed);
                    for (int i = 0; i < me.BoardCount; i++) Heal(s, s * 8 + i, healed);
                    break;
                case CS1_113: if (me.BoardCount < 7) Steal(e, t & 7, s); break;            // Mind Control
                case CS1_129:                                                              // Inner Fire
                    SetAttack(t, P[t >> 3].Board[t & 7].Health);
                    break;
                case CS1_130: case DS1_185: HitNow(t, SpellDamage(2)); break;
                case CS2_004: Buff(t, 0, 2); Draw(s); break;                               // Power Word: Shield
                case CS2_005: me.TempAttack += 2; me.Armor += 2; break;                    // Claw
                case CS2_009: Buff(t, 2, 2, Flag.Taunt); break;                            // Mark of the Wild
                case CS2_011:                                                              // Savage Roar
                    me.TempAttack += 2;
                    for (int i = 0; i < me.BoardCount; i++) me.Board[i].TempAttack += 2;
                    break;
                case CS2_012: Swipe(t); break;
                case CS2_013:                                                              // Wild Growth
                    if (me.Crystals >= 10) ToHand(s, CS2_013t, 0, true);
                    else me.Crystals++;
                    break;
                case CS2_022: Transform(t, CS2_tk1); break;                                // Polymorph
                case CS2_023: Draw(s); Draw(s); break;                                     // Arcane Intellect
                case CS2_024: if (HitNow(t, SpellDamage(3)) >= 0) Freeze(t); break;        // Frostbolt
                case CS2_026:                                                              // Frost Nova
                    for (int i = 0; i < foe.BoardCount; i++) Freeze(e * 8 + i);
                    break;
                case CS2_027: Summon(s, CS2_mirror); Summon(s, CS2_mirror); break;         // Mirror Image
                case CS2_028:                                                              // Blizzard
                    DamageSide(e, SpellDamage(2), false);
                    for (int i = 0; i < foe.BoardCount; i++) Freeze(e * 8 + i);
                    break;
                case CS2_029: HitNow(t, SpellDamage(6)); break;                            // Fireball
                case CS2_031:                                                              // Ice Lance
                    bool frozen = (t & 7) == Hero ? P[t >> 3].Frozen : P[t >> 3].Board[t & 7].Has(Flag.Frozen);
                    if (frozen) HitNow(t, SpellDamage(4));
                    else Freeze(t);
                    break;
                case CS2_032: DamageSide(e, SpellDamage(4), false); break;                 // Flamestrike
                case CS2_045:                                                              // Rockbiter Weapon
                    if ((t & 7) == Hero) P[t >> 3].TempAttack += 3;
                    else P[t >> 3].Board[t & 7].TempAttack += 3;
                    break;
                case CS2_046:                                                              // Bloodlust
                    for (int i = 0; i < me.BoardCount; i++) me.Board[i].TempAttack += 3;
                    break;
                case CS2_057: HitNow(t, SpellDamage(4)); break;                            // Shadow Bolt
                case CS2_062: DamageAllBut(None, SpellDamage(3)); break;                   // Hellfire
                case CS2_072: HitNow(t, SpellDamage(2)); break;                            // Backstab
                case CS2_073: Buff(t, combo ? 4 : 2, 0); break;                            // Cold Blood
                case CS2_074: me.WeaponAttack += 2; break;                                 // Deadly Poison
                case CS2_075: HitNow(theirs, SpellDamage(3)); break;                       // Sinister Strike
                case CS2_076: case CS2_108: case CS2_234: case EX1_622: Kill(t); break;
                case CS2_084:                                                              // Hunter's Mark
                    SetHealth(ref P[t >> 3].Board[t & 7], 1);
                    break;
                case CS2_087: Buff(t, 3, 0); break;                                        // Blessing of Might
                case CS2_089: Heal(s, t, Doubled(s, 6)); break;                            // Holy Light
                case CS2_092: Buff(t, 4, 4); break;                                        // Blessing of Kings
                case CS2_093: DamageSide(e, SpellDamage(2), true); break;                  // Consecration
                case CS2_094: HitNow(t, SpellDamage(3)); Draw(s); break;                   // Hammer of Wrath
                case CS2_105: me.TempAttack += 4; break;                                   // Heroic Strike
                case CS2_114: DamageTwoRandom(e, SpellDamage(2)); break;                   // Cleave
                case CS2_233:                                                              // Blade Flurry
                    int blade = WeaponAttackOf(s);
                    BreakWeapon(s);
                    if (blade > 0) DamageSide(e, SpellDamage(blade), true);
                    break;
                case CS2_236:                                                              // Divine Spirit
                    ref Minion spirit = ref P[t >> 3].Board[t & 7];
                    spirit.MaxHealth += spirit.Health; spirit.Health *= 2;
                    break;
                case DS1_183: DamageTwoRandom(e, SpellDamage(3)); break;                   // Multi-Shot
                case DS1_184:                                                              // Tracking
                    PickCount = 0;
                    while (PickCount < 3 && me.DeckCount > 0) Picks[PickCount++] = TakeFromDeck(me);
                    break;
                case DS1_233: HitNow(theirs, SpellDamage(5)); break;                       // Mind Blast
                case EX1_124: HitNow(t, SpellDamage(combo ? 4 : 2)); break;                // Eviscerate
                case EX1_128:                                                              // Conceal
                    for (int i = 0; i < me.BoardCount; i++) me.Board[i].Flags |= Flag.Stealth | Flag.Concealed;
                    break;
                case EX1_129: DamageSide(e, SpellDamage(1), false); Draw(s); break;        // Fan of Knives
                case EX1_144: ReturnToHand(t, -2); break;                                  // Shadowstep
                case EX1_145: me.Preparation = true; break;
                case EX1_154:                                                              // Wrath
                    if (choice == 1) HitNow(t, SpellDamage(3));
                    else { HitNow(t, SpellDamage(1)); Draw(s); }
                    break;
                case EX1_160:                                                              // Power of the Wild
                    if (choice == 1) Summon(s, EX1_160t);
                    else for (int i = 0; i < me.BoardCount; i++) Buff(s * 8 + i, 1, 1);
                    break;
                case EX1_164:                                                              // Nourish
                    if (choice == 1)
                    {
                        me.Crystals = Math.Min(10, me.Crystals + 2);
                        me.Mana = Math.Min(me.Crystals, me.Mana + 2);
                    }
                    else { Draw(s); Draw(s); Draw(s); }
                    break;
                case EX1_169: me.Mana += 2; break;                                         // Innervate
                case GAME_005: me.Mana += 1; break;                                        // The Coin
                case EX1_173: HitNow(t, SpellDamage(5)); Draw(s); break;                   // Starfire
                case EX1_238: HitNow(t, SpellDamage(3)); break;                            // Lightning Bolt
                case EX1_241: HitNow(t, SpellDamage(5)); break;                            // Lava Burst
                case EX1_245: Silence(t); HitNow(t, SpellDamage(1)); break;                // Earth Shock
                case EX1_246: Transform(t, hexfrog); break;                                // Hex
                case EX1_248: Summon(s, EX1_tk11); Summon(s, EX1_tk11); break;             // Feral Spirit
                case EX1_259:                                                              // Lightning Storm
                    for (int i = 0; i < foe.BoardCount; i++) Hit(e * 8 + i, SpellDamage(2 + Roll(2)));
                    Flush();
                    break;
                case EX1_275: ConeOfCold(t); break;
                case EX1_277: Missiles(Doubled(s, 3 + SpellPowerOf(s))); break;            // Arcane Missiles
                case EX1_384: Missiles(Doubled(s, 8 + SpellPowerOf(s))); break;            // Avenging Wrath
                case EX1_278: HitNow(t, SpellDamage(1)); Draw(s); break;                   // Shiv
                case EX1_279: HitNow(t, SpellDamage(10)); break;                           // Pyroblast
                case EX1_302:                                                              // Mortal Coil
                    HitNow(t, SpellDamage(1));
                    if (P[t >> 3].Board[t & 7].Health <= 0) Draw(s);
                    break;
                case EX1_303:                                                              // Shadowflame
                    int flame = AttackOf(s, t & 7);
                    Kill(t);
                    if (flame > 0) DamageSide(e, SpellDamage(flame), false);
                    break;
                case EX1_308: HitNow(t, SpellDamage(4)); Discard(s); break;                // Soulfire
                case EX1_309: Kill(t); Heal(s, mine, Doubled(s, 3)); break;                // Siphon Soul
                case EX1_316: Buff(t, 4, 4, Flag.Doomed); break;                           // Power Overwhelming
                case EX1_332: Silence(t); break;
                case EX1_334:                                                              // Shadow Madness
                    if (me.BoardCount >= 7) break;
                    Steal(e, t & 7, s);
                    ref Minion borrowed = ref me.Board[me.BoardCount - 1];
                    borrowed.Flags = borrowed.Flags & ~Flag.Sick | Flag.Borrowed;
                    break;
                case EX1_339: ThoughtSteal(); break;
                case EX1_349:                                                              // Divine Favor
                    while (me.HandCount < foe.HandCount)
                    {
                        int before = me.HandCount;
                        Draw(s);
                        if (me.HandCount == before) break;
                    }
                    break;
                case EX1_354: Heal(s, t, Doubled(s, 8)); Draw(s); Draw(s); Draw(s); break; // Lay on Hands
                case EX1_355:                                                              // Blessed Champion
                    ref Minion champion = ref P[t >> 3].Board[t & 7];
                    champion.Attack += (short)(champion.Attack + champion.TempAttack + Enrage(ref champion));
                    break;
                case EX1_363:                                                              // Blessing of Wisdom
                    if (s == 0) P[t >> 3].Board[t & 7].Wisdom0++;
                    else P[t >> 3].Board[t & 7].Wisdom1++;
                    break;
                case EX1_371: P[t >> 3].Board[t & 7].Flags |= Flag.DivineShield; break;    // Hand of Protection
                case EX1_391: HitNow(t, SpellDamage(2)); if (P[t >> 3].Board[t & 7].Health > 0) Draw(s); break;
                case EX1_392: BattleRage(); break;
                case EX1_400:                                                              // Whirlwind
                    int whirl = SpellDamage(1);
                    for (int q = 0; q < 2; q++) for (int i = 0; i < P[q].BoardCount; i++) Hit(q * 8 + i, whirl);
                    Flush();
                    break;
                case EX1_407: Brawl(); break;
                case EX1_408: HitNow(t, SpellDamage(me.Hp <= 12 ? 6 : 4)); break;          // Mortal Strike
                case EX1_409:                                                              // Upgrade!
                    if (me.WeaponCard >= 0) { me.WeaponAttack++; me.WeaponDurability++; }
                    else Equip(s, EX1_409t);
                    break;
                case EX1_410: if (me.Armor > 0) HitNow(t, SpellDamage(me.Armor)); break;   // Shield Slam
                case EX1_537: ExplosiveShot(t); break;
                case EX1_538:                                                              // Unleash the Hounds
                    for (int k = foe.BoardCount; k > 0; k--) Summon(s, EX1_538t);
                    break;
                case EX1_539: HitNow(t, SpellDamage(HasBeast(s) ? 5 : 3)); break;          // Kill Command
                case EX1_544: Flare(); break;
                case EX1_571: for (int k = 0; k < 3; k++) Summon(s, EX1_tk9); break;       // Force of Nature
                case EX1_581: ReturnToHand(t, 0); break;                                   // Sap
                case EX1_606: me.Armor += 5; Draw(s); break;                               // Shield Block
                case EX1_607: HitNow(t, SpellDamage(1)); P[t >> 3].Board[t & 7].Attack += 2; break;
                case EX1_617:                                                              // Deadly Shot
                    int shot = RandomMinion(e, -1, false);
                    if (shot >= 0) Kill(e * 8 + shot);
                    break;
                case EX1_619:                                                              // Equality
                    for (int q = 0; q < 2; q++)
                        for (int i = 0; i < P[q].BoardCount; i++) SetHealth(ref P[q].Board[i], 1);
                    break;
                case EX1_621: CircleOfHealing(); break;
                case EX1_624:                                                              // Holy Fire
                    HitNow(t, SpellDamage(5));
                    if (P[s].Hp > 0) Heal(s, mine, Doubled(s, 5));    // a hero it has just killed stays dead
                    break;
                case EX1_625:                                                              // Shadowform
                    me.Power = me.Power == HeroPowers.MindSpike ? HeroPowers.MindShatter : HeroPowers.MindSpike;
                    me.PowerUsed = false;
                    break;
                case NEW1_007:                                                             // Starfall
                    if (choice == 1) DamageSide(e, SpellDamage(2), false);
                    else HitNow(t, SpellDamage(5));
                    break;
                case NEW1_031: Summon(s, NEW1_032 + Roll(3)); break;                       // Animal Companion
                case NEW1_036: me.CommandingShout = true; Draw(s); break;
                case CS2_013t: Draw(s); break;                                             // Excess Mana
                case DREAM_02: YseraAwakens(); break;
                case DREAM_04: ReturnToHand(t, 0); break;                                  // Dream
                case DREAM_05:                                                             // Nightmare
                    Buff(t, 5, 5, Flag.Nightmare);
                    P[t >> 3].Board[t & 7].Nightmare |= (byte)(1 << s);
                    break;
                case EX1_014t: Buff(t, 1, 1); break;                                       // Bananas
                case CS2_007: Heal(s, t, Doubled(s, 8)); break;                            // Healing Touch
                case CS2_008: HitNow(t, SpellDamage(1)); break;                            // Moonfire
                case EX1_155:                                                              // Mark of Nature
                    if (choice == 1) Buff(t, 4, 0);
                    else Buff(t, 0, 4, Flag.Taunt);
                    break;
                case EX1_158:                                                              // Soul of the Forest
                    for (int i = 0; i < me.BoardCount; i++) me.Board[i].Treants++;
                    break;
                case EX1_570: me.TempAttack += 4; me.Armor += 4; break;                    // Bite
                case EX1_578:                                                              // Savagery
                    int savagery = HeroAttackOf(s);
                    HitNow(t, SpellDamage(savagery));
                    break;
                case EX1_549:                                                              // Bestial Wrath
                    P[t >> 3].Board[t & 7].TempAttack += 2;
                    P[t >> 3].Board[t & 7].Flags |= Flag.Immune;
                    break;
                case CS2_025: DamageSide(e, SpellDamage(1), false); break;                 // Arcane Explosion
                case EX1_360: SetAttack(t, 1); break;                                      // Humility
                case EX1_365: HolyWrath(t); break;
                case CS2_003:                                                              // Mind Vision
                    if (foe.HandCount > 0) ToHand(s, foe.Hand[Roll(foe.HandCount)].Card, 0, false);
                    break;
                case EX1_345: Mindgames(); break;
                case EX1_626:                                                              // Mass Dispel
                    for (int i = 0; i < foe.BoardCount; i++) Silence(e * 8 + i);
                    Draw(s);
                    break;
                case CS2_077: Draw(s); Draw(s); Draw(s); Draw(s); break;                   // Sprint
                case EX1_126: Betrayal(t); break;
                case EX1_137:                                                              // Headcrack
                    HitNow(theirs, SpellDamage(2));
                    if (combo) me.Headcracks++;
                    break;
                case NEW1_004: Vanish(); break;
                case CS2_037: if (HitNow(t, SpellDamage(1)) >= 0) Freeze(t); break;        // Frost Shock
                case CS2_038: P[t >> 3].Board[t & 7].Ancestral++; break;                   // Ancestral Spirit
                case CS2_039: P[t >> 3].Board[t & 7].Flags |= Flag.Windfury; break;        // Windfury
                case CS2_041:                                                              // Ancestral Healing
                    ref Minion healedOne = ref P[t >> 3].Board[t & 7];
                    int missing = healedOne.MaxHealth - healedOne.Health;
                    healedOne.Flags |= Flag.Taunt;
                    if (missing > 0) Heal(s, t, missing);
                    break;
                case CS2_053:                                                              // Far Sight
                    int held = me.HandCount;
                    Draw(s);
                    if (me.HandCount > held) me.Hand[held].CostMod -= 3;
                    break;
                case EX1_244:                                                              // Totemic Might
                    for (int i = 0; i < me.BoardCount; i++)
                        if (Races[me.Board[i].Card] == Totem) Buff(s * 8 + i, 0, 2);
                    break;
                case EX1_251: DamageTwoRandom(e, SpellDamage(2)); break;                   // Forked Lightning
                case CS2_061:                                                              // Drain Life
                    HitNow(t, SpellDamage(2));
                    if (me.Hp > 0) Heal(s, mine, Doubled(s, 2));        // aimed at the own hero, it may kill
                    break;
                case CS2_063: P[t >> 3].Board[t & 7].Corrupt |= (byte)(1 << s); break;     // Corruption
                case EX1_312:                                                              // Twisting Nether
                    for (int q = 0; q < 2; q++) for (int i = 0; i < P[q].BoardCount; i++) Kill(q * 8 + i);
                    break;
                case EX1_317: DrawOfRace(s, Demon); DrawOfRace(s, Demon); break;           // Sense Demons
                case EX1_320:                                                              // Bane of Doom
                    HitNow(t, 2);                       // spell damage does not raise this printing
                    if ((t & 7) != Hero && (P[t >> 3].Board[t & 7].Health <= 0 || P[t >> 3].Board[t & 7].Has(Flag.Dead)))
                        Summon(s, demons[Roll(demons.Length)]);
                    break;
                case EX1_596:                                                              // Demonfire
                    if (t >> 3 == s && Races[me.Board[t & 7].Card] == Demon) Buff(t, 2, 2);
                    else HitNow(t, SpellDamage(2));
                    break;
                case NEW1_003:                                                             // Sacrificial Pact
                    if ((t & 7) == Hero)
                    {
                        P[t >> 3].Hp = 0;
                        if (t == mine) break;               // a destroyed hero is not healed
                    }
                    else Kill(t);
                    Heal(s, mine, Doubled(s, 5));
                    break;
                case CS2_103: Buff(t, 2, 0, Flag.Charge); break;                           // Charge
                case CS2_104: Buff(t, 3, 3); break;                                        // Rampage
                case EX1_161: Kill(t); Draw(e); Draw(e); break;                            // Naturalize
                case PRO_001a:                                                             // I Am Murloc
                    for (int k = 3 + Roll(3); k > 0; k--) Summon(s, PRO_001at);
                    break;
                case PRO_001b: HitNow(t, 4); Draw(s); break;                              // Rogues Do It...
                case PRO_001c: Summon(s, hordes[Roll(hordes.Length)]); break;              // Power of the Horde
                default: throw new InvalidOperationException("spell without rules: " + Ids[card]);
            }
        }
    }
}
