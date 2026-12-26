namespace SoloStone.ClassicAi
{
    using static SoloStone.ClassicAi.ClassicCards;

    // The legal actions of the player to act. An action is one int: type, source, target, choice and board position.
    internal sealed partial class ClassicSim
    {
        internal const int EndTurnType = 0, PlayType = 1, AttackType = 2, PowerType = 3, PickType = 4;
        internal const int MaxActions = 1024;

        internal static int Encode(int type, int source = 0, int target = None, int choice = 0, int position = 0)
            => type | source << 3 | target << 7 | choice << 12 | position << 14;
        internal static int TypeOf(int action) => action & 7;
        internal static int SourceOf(int action) => action >> 3 & 15;      // hand index, or board slot of an attacker
        internal static int TargetOf(int action) => action >> 7 & 31;
        internal static int ChoiceOf(int action) => action >> 12 & 3;
        internal static int PositionOf(int action) => action >> 14 & 7;

        private enum Aim { Nothing, Any, Minion, EnemyMinion, OwnMinion, OwnCharacter, Enemy, Heroes }

        private readonly int[] targets = new int[18];
        private static readonly int[] totemCards = { CS2_050, CS2_051, CS2_052, NEW1_009 };

        // Which characters a card may be aimed at. A Battlecry without a legal target is played without one; a spell
        // is not playable then.
        private Aim AimOf(int card, int choice)
        {
            switch (card)
            {
                case CS1_113: case CS2_076: case CS2_108: case EX1_002: case EX1_091: case EX1_334: case EX1_382:
                case EX1_581: case CS2_063: case EX1_126:
                    return Aim.EnemyMinion;
                case CS1_129: case CS2_004: case CS2_009: case CS2_022: case CS2_057: case CS2_072: case CS2_073:
                case CS2_084: case CS2_087: case CS2_092: case CS2_188: case CS2_203: case CS2_234: case CS2_236:
                case EX1_005: case EX1_046: case EX1_048: case EX1_154: case EX1_245: case EX1_246: case EX1_275:
                case EX1_302: case EX1_309: case EX1_332: case EX1_355: case EX1_363: case EX1_371: case EX1_391:
                case EX1_410: case EX1_537: case EX1_564: case EX1_603: case EX1_607: case EX1_622: case EX1_014t:
                case DREAM_04: case DREAM_05: case EX1_155: case EX1_360: case EX1_578: case EX1_596: case CS2_038:
                case CS2_039: case CS2_041: case CS2_104: case EX1_059: case EX1_549: case EX1_161: case NEW1_017:
                    return Aim.Minion;
                case EX1_166: return choice == 1 ? Aim.Any : Aim.Minion;
                case NEW1_007: return choice == 1 ? Aim.Nothing : Aim.Minion;
                case NEW1_008: return choice == 1 ? Aim.Nothing : Aim.Any;
                case EX1_019: case EX1_049: case EX1_144: case EX1_303: case EX1_316: case EX1_362: case EX1_623:
                case DS1_070: case CS2_103: case EX1_057: case EX1_587: case NEW1_014:
                    return Aim.OwnMinion;
                case EX1_561: return Aim.Heroes;
                case CS2_045: return Aim.OwnCharacter;
                case CS2_012: case CS2_037: return Aim.Enemy;
                case NEW1_003: return Aim.Any;
                case NEW1_005: return P[Current].Played > 0 ? Aim.Minion : Aim.Nothing;  // Kidnapper, combo
                case CS1_130: case CS2_024: case CS2_029: case CS2_031: case CS2_042: case CS2_089: case CS2_094:
                case CS2_117: case DS1_185: case EX1_124: case EX1_133: case EX1_173: case EX1_238: case EX1_241:
                case EX1_278: case EX1_279: case EX1_308: case EX1_354: case EX1_408: case EX1_539: case EX1_624:
                case CS2_007: case CS2_008: case CS2_061: case EX1_320: case PRO_001b: case EX1_365: case CS2_141:
                case CS2_150: case CS2_189: case EX1_011: case EX1_283:
                    return Aim.Any;
                case EX1_134: return P[Current].Played > 0 ? Aim.Any : Aim.Nothing;     // SI:7 Agent, combo
                // The engine asks for a target that the random steal then ignores.
                case EX1_085:
                    return Aim.EnemyMinion;
                default: return Aim.Nothing;
            }
        }

        // The card's own condition on a minion target.
        private bool Fits(int card, int s, int i)
        {
            ref Minion m = ref P[s].Board[i];
            switch (card)
            {
                case CS2_108: return m.Health < m.MaxHealth;
                case CS2_072: return m.Health >= m.MaxHealth;
                case EX1_002: return m.Has(Flag.Taunt);
                case EX1_091: return AttackOf(s, i) <= 2;
                case EX1_334: case CS2_234: return AttackOf(s, i) <= 3;
                case EX1_005: return AttackOf(s, i) >= 7;
                case EX1_622: return AttackOf(s, i) >= 5;
                case DS1_070: case EX1_549: return Races[m.Card] == Beast;
                case CS2_104: return m.Health < m.MaxHealth;
                case NEW1_017: return Races[m.Card] == Murloc;
                case NEW1_003: return Races[m.Card] == Demon;
                default: return true;
            }
        }

        // Fills `targets` and returns how many. card -1 is a targeted Hero Power.
        private int FindTargets(Aim aim, int card, bool spell)
        {
            int n = 0;
            for (int s = 0; s < 2; s++)
            {
                bool foe = s != Current;
                if (foe && (aim == Aim.OwnMinion || aim == Aim.OwnCharacter)) continue;
                if (!foe && (aim == Aim.EnemyMinion || aim == Aim.Enemy)) continue;
                if (aim != Aim.Heroes)
                    for (int i = 0; i < P[s].BoardCount; i++)
                    {
                        ref Minion m = ref P[s].Board[i];
                        if (foe && m.Has(Flag.Stealth | Flag.Immune) || spell && Elusive[m.Card] && m.Text) continue;
                        if (card >= 0 && !Fits(card, s, i)) continue;
                        targets[n++] = s * 8 + i;
                    }
                bool heroes = aim == Aim.Any || aim == Aim.OwnCharacter || aim == Aim.Enemy || aim == Aim.Heroes;
                // Sacrificial Pact may destroy a hero that is a Demon (Lord Jaraxxus).
                if (card == NEW1_003 && P[s].Power != HeroPowers.Inferno) continue;
                if (heroes && !(foe && P[s].Immune)) targets[n++] = s * 8 + Hero;
            }
            return n;
        }

        private bool Playable(int card)
        {
            var me = P[Current]; var foe = P[1 - Current];
            if (Kind[card] == CardKind.Minion) return me.BoardCount < 7;
            if (Secret[card])
            {
                if (me.SecretCount >= 5) return false;
                for (int i = 0; i < me.SecretCount; i++) if (me.Secrets[i] == card) return false;
                return true;
            }
            switch (card)
            {
                case CS2_074: case CS2_233: return me.WeaponCard >= 0;
                case CS2_114: case DS1_183: case EX1_617: return foe.BoardCount >= 1;
                case EX1_407: return me.BoardCount + foe.BoardCount >= 2;
                case EX1_538: return foe.BoardCount >= 1 && me.BoardCount < 7;
                case CS2_027: case EX1_248: case EX1_571: case NEW1_031: case CS1_113: case EX1_334: case EX1_345:
                case PRO_001a: case PRO_001c:
                    return me.BoardCount < 7;
                case EX1_251: return foe.BoardCount >= 1;
                default: return true;
            }
        }

        // Writes the legal actions to `to` (room for MaxActions) and returns how many. unique: one of two equal cards
        // in hand is enough. positions: offer every board position where it matters.
        public int LegalActions(int[] to, bool unique = true, bool positions = true)
        {
            int n = 0;
            if (Winner >= 0) return 0;
            if (PickCount > 0)
            {
                for (int i = 0; i < PickCount; i++) to[n++] = Encode(PickType, i);
                return n;
            }
            to[n++] = Encode(EndTurnType);
            var me = P[Current];
            bool neighbours = false;
            for (int i = 0; i < me.BoardCount; i++)
                neighbours |= (me.Board[i].Card == EX1_162 || me.Board[i].Card == EX1_565) && me.Board[i].Text;
            for (int hand = 0; hand < me.HandCount; hand++)
            {
                int card = me.Hand[hand].Card;
                if (unique)
                {
                    bool duplicate = false;
                    for (int j = 0; j < hand; j++)
                        duplicate |= me.Hand[j].Card == card && me.Hand[j].CostMod == me.Hand[hand].CostMod;
                    if (duplicate) continue;
                }
                if (CostOf(Current, hand) > me.Mana || !Playable(card)) continue;
                bool minion = Kind[card] == CardKind.Minion, choose = ChooseOne[card];
                int from = me.BoardCount, until = me.BoardCount;
                if (minion && positions && me.BoardCount > 0 && (CaresForPosition[card] || neighbours)) from = 0;
                for (int choice = choose ? 1 : 0; choice <= (choose ? 2 : 0); choice++)
                {
                    if (card == EX1_160 && choice == 1 && me.BoardCount >= 7) continue;     // no room for the Panther
                    Aim aim = AimOf(card, choice);
                    int found = 0;
                    if (aim != Aim.Nothing)
                    {
                        found = FindTargets(aim, card, Kind[card] == CardKind.Spell);
                        // A spell needs its target; so does the Silence of Keeper of the Grove.
                        if (found == 0 && (Kind[card] == CardKind.Spell || card == EX1_166)) continue;
                    }
                    for (int at = from; at <= until; at++)
                    {
                        int position = minion ? at : 0;
                        if (found == 0)
                        {
                            if (n < to.Length) to[n++] = Encode(PlayType, hand, None, choice, position);
                        }
                        else
                            for (int k = 0; k < found && n < to.Length; k++)
                                to[n++] = Encode(PlayType, hand, targets[k], choice, position);
                    }
                }
            }
            n = PowerActions(to, n);
            return AttackActions(to, n);
        }

        private int PowerActions(int[] to, int n)
        {
            var me = P[Current];
            if (me.PowerUsed || me.Mana < 2) return n;
            switch (me.Power)
            {
                case HeroPowers.Heal: case HeroPowers.Fireblast: case HeroPowers.MindSpike:
                case HeroPowers.MindShatter:
                    int found = FindTargets(Aim.Any, -1, true);
                    for (int k = 0; k < found && n < to.Length; k++) to[n++] = Encode(PowerType, 0, targets[k]);
                    break;
                case HeroPowers.Totem:
                    if (me.BoardCount < 7 && MissingTotems(Current) > 0 && n < to.Length) to[n++] = Encode(PowerType);
                    break;
                case HeroPowers.Recruit: case HeroPowers.Inferno:
                    if (me.BoardCount < 7 && n < to.Length) to[n++] = Encode(PowerType);
                    break;
                default:
                    if (n < to.Length) to[n++] = Encode(PowerType);
                    break;
            }
            return n;
        }

        private int AttackActions(int[] to, int n)
        {
            var me = P[Current]; var foe = P[1 - Current];
            int found = 0;
            bool taunt = false;
            for (int i = 0; i < foe.BoardCount; i++)
                taunt |= foe.Board[i].Has(Flag.Taunt) && !foe.Board[i].Has(Flag.Stealth | Flag.Immune);
            for (int i = 0; i < foe.BoardCount; i++)
                if (!foe.Board[i].Has(Flag.Stealth | Flag.Immune) && (!taunt || foe.Board[i].Has(Flag.Taunt)))
                    targets[found++] = (1 - Current) * 8 + i;
            if (!taunt && !foe.Immune) targets[found++] = (1 - Current) * 8 + Hero;
            for (int i = 0; i <= me.BoardCount; i++)
            {
                bool hero = i == me.BoardCount;
                if (hero ? !HeroCanAttack(Current) : !CanAttack(Current, i)) continue;
                for (int k = 0; k < found && n < to.Length; k++)
                    to[n++] = Encode(AttackType, hero ? Hero : i, targets[k]);
            }
            return n;
        }

        // Fills `targets` with the basic totems s does not have.
        private int MissingTotems(int s)
        {
            int n = 0;
            foreach (int card in totemCards)
            {
                bool has = false;
                for (int i = 0; i < P[s].BoardCount; i++) has |= P[s].Board[i].Card == card;
                if (!has) targets[n++] = card;
            }
            return n;
        }

        // Plays a legal action of the current position.
        public void Do(int action)
        {
            switch (TypeOf(action))
            {
                case EndTurnType: EndTurn(); break;
                case PlayType:
                    PlayCard(SourceOf(action), TargetOf(action), ChoiceOf(action), PositionOf(action));
                    break;
                case AttackType: DoAttack(SourceOf(action), TargetOf(action)); break;
                case PowerType: UsePower(TargetOf(action)); break;
                case PickType:
                    int got = Picks[SourceOf(action)];
                    PickCount = 0;
                    ToHand(Current, got, 0, false);
                    AfterPick();
                    break;
            }
        }
    }
}
