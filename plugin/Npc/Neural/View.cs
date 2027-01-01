namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Costs;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;

    // Slot order and widths are part of the network files: change them only together with them.
    internal sealed class View
    {
        internal const int N = Catalog.Capacity;
        internal const int WasMinX = 96, WasHandX = 48, WasDeckX = 4, WasGlobX = 640, WasActX = 80;
        internal const int MinX = WasMinX + 64, HandX = WasHandX + 48, DeckX = WasDeckX + 4, CountAt = WasGlobX + 256, ActX = WasActX + 48;
        internal const int MinW = 26, HandW = 14, Mins = 14, Hands = 10, DeckMax = 48, SeenMax = 48, DeadMax = 40, GlobMax = 144;
        internal const int ActW = 6;

        internal readonly short[] min = new short[Mins * MinW], hand = new short[Hands * HandW];
        internal readonly byte[] minN = new byte[Mins], handN = new byte[Hands];
        internal readonly short[] deck = new short[DeckMax], seen = new short[SeenMax], dead = new short[DeadMax],
            glob = new short[GlobMax];
        internal int own, foe, nh, nd, ns, nx, ng;

        internal const int
            C_Cards = 0, C_Minions = 1, C_Spells = 2, C_SpellsGame = 3, C_Died = 4, C_Drawn = 5, C_Hurt = 6,
            C_Healed = 7, C_Discards = 8, C_Corpses = 9, C_Attacks = 10, C_Spent = 11, C_Powers = 12,
            C_PowersTurn = 13, C_Fel = 14, C_Foreign = 15, C_Overloads = 16, C_HeroAttacksGame = 17,
            C_TurnsTaken = 18, C_TypesThisTurn = 19, C_TypesLastTurn = 20, C_DiscoveredTurn = 21,
            C_DealtSpellDmgTurn = 22, C_PlayedQuest = 23, C_UndeadDiedSinceLast = 24, C_HeroTookDmgTurn = 25,
            C_HeroHpChangedTurn = 26, C_HeroHpTurnStart = 27, C_SpellDmgTurn = 28, C_LastCardPaidCost = 29,
            C_RestoredHpTurn = 30, C_CardsPlayedFor2 = 31, C_ShufflesOwn = 32, C_DragonsThisTurn = 33,
            C_DragonsLastTurn = 34, C_FriendlyAttacksGame = 35, C_EnemyHeroHitsTurn = 36,
            C_Herald = 37, C_Imbue = 38, C_HeraldClass = 39, C_StartingMinions = 40, C_JustPlayed = 41, C_PlayedMinion = 44,
            C_HurtOne = 50, C_Count = 54;

        private static readonly string[] CounterNames =
        {
            "cards this turn",
            "minions this turn",
            "spells this turn",
            "spells this game",
            "friendly deaths this turn",
            "drawn this turn",
            "hero damage this turn",
            "hero healing this turn",
            "discards this game",
            "corpses",
            "minion attacks this turn",
            "mana spent this turn",
            "hero powers this game",
            "hero powers this turn",
            "fel spells this game",
            "plays that did not start in the deck",
            "overload this game",
            "hero attacks this game",
            "turns taken",
            "minion types this turn",
            "minion types last turn",
            "discovered this turn",
            "dealt spell damage this turn",
            "played a quest",
            "undead died since own last turn",
            "hero took damage this turn",
            "hero health changed this turn",
            "hero health as the turn began",
            "spell damage this turn",
            "cost paid for the last card played",
            "restored health this turn",
            "cards played for 2 mana",
            "shuffles into own deck",
            "dragons this turn",
            "dragons last turn",
            "friendly attacks this game",
            "enemy hero hits this turn",
            "heralds",
            "imbues",
            "herald class",
            "cost of the starting minions",
            "minions just played a", "minions just played b", "minions just played c",
            "minion played on own turn 0", "minion played on own turn 1", "minion played on own turn 2",
            "minion played on own turn 3", "minion played on own turn 4", "minion played on own turn 5",
            "hurt 0", "hurt 1", "hurt 2", "hurt 3",
        };

        internal static int[] Places(IReadOnlyList<string> names)
        {
            var slots = CounterNames.Concat(MoreCounters.Names).Select(name => names.ToList().IndexOf(name)).ToArray();
            if (slots.Take(C_Count).Any(slot => slot < 0)) throw new InvalidOperationException("The network has no place for a counter.");
            return slots;
        }

        private static int Step(int v) => v <= 0 ? -1 : v < 5 ? v - 1 : v < 7 ? 4 : v < 10 ? 5 : v < 15 ? 6 : 7;

        private static int Flag(int bit)
        {
            if (bit < 8) return bit;
            switch (1UL << bit)
            {
                case Catalog.RUSH: return 20;
                case Catalog.FROZEN: return 8;
                case Catalog.SILENCED: return 9;
                case Catalog.IMMUNE: return 16;
                case Catalog.NOHERO: return 17;
                default: return -1;
            }
        }
        private static readonly int[] flags = Enumerable.Range(0, 40).Select(Flag).ToArray();

        private readonly int[] k0 = new int[C_Count], k1 = new int[C_Count];
        private readonly short[] dead0 = new short[90], dead1 = new short[90];
        private struct DeckEntry : IComparable<DeckEntry>
        {
            public short Row;
            public bool Buffed, Cheap;
            public int CompareTo(DeckEntry o)
            {
                if (Row != o.Row) return Row.CompareTo(o.Row);
                if (Buffed != o.Buffed) return Buffed.CompareTo(o.Buffed);
                return Cheap.CompareTo(o.Cheap);
            }
        }
        private readonly DeckEntry[] deckBuf = new DeckEntry[90];
        private readonly MoreCounters.Pad moreCounters = new MoreCounters.Pad();
        private readonly HashSet<int> postDeckEntriesBuf = new HashSet<int>();
        private readonly HashSet<long> shuffleOps0Buf = new HashSet<long>();
        private readonly HashSet<long> shuffleOps1Buf = new HashSet<long>();
        private readonly HashSet<int> hurtBuf = new HashSet<int>();

        private static int ScriptNum1(IPlayable e, CardInfo info)
        {
            if (e?.Card == null || info.Row == 0) return 0;
            if (info.Many) return 12;
            if (PayloadRules.ReferencesEntity(e.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)) return 0;
            int v = e[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (v < 0 || v > 100) return 0;
            int printed = e.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (info.ByTier) return HeraldRules.FactorToTier(v / Math.Max(1, printed));
            return info.Plain == true || info.Plain == false && v != printed ? v : Math.Abs(v - printed);
        }
        private static int BoardNum1(IPlayable e, CardInfo info) => info.OffBoard ? 0 : SpentOnce(e) ? 1 : ScriptNum1(e, info);

        private const GameTag FRENZY = (GameTag)1637;
        private static bool SpentOnce(IPlayable e) => e?.Card != null
            && (e.Card[GameTag.SPELLBURST] != 0 && e[GameTag.SPELLBURST] == 0 && e[GameTag.SILENCED] == 0 || e.Card[FRENZY] != 0 && e[FRENZY] == 0);

        internal static bool IsLiveEnchantment(Enchantment e)
        {
            if (e?.Card == null) return false;
            if (Catalog.At(Catalog.RowOf(e.Card)).Told is bool told) return told;
            return ActsByItself(e.Card);
        }
        internal static bool ActsByItself(Card card)
        {
            var p = card.Power;
            if (p == null) return false;
            return p.Trigger != null || p.DeathrattleTask != null || p.Aura != null
                || p.Enchant == null || p.Enchant.IsOneTurnEffect || p.Enchant.RemoveWhenPlayed;
        }

        internal static bool NeverShown(Game g, Card card, int entityId) => card.IsSecret
            && !(g.IdEntityDic.TryGetValue(entityId, out var secret) && SabberStoneCore.Actions.SecretRules.IsPublic(secret));

        internal static bool IsPublicEnemyHand(IPlayable h, int idx, SeatMemory mem, bool sampled, HashSet<int> pubEnemyHand)
        {
            if (sampled) return pubEnemyHand != null && pubEnemyHand.Contains(h.Id);
            if (mem != null && idx == mem.Coin) return true;
            if (mem != null && idx < mem.Returned.Length && mem.Returned[idx]) return true;
            return false;
        }

        private static bool HasTempAttack(Game g, int entityId)
        {
            var list = g.OneTurnEffects;
            for (int i = 0; i < list.Count; i++)
                if (list[i].entityId == entityId && list[i].effect.Tag == GameTag.ATK
                    && list[i].effect.Value > 0 && list[i].effect.Operator != SabberStoneCore.Enchants.EffectOperator.SUB)
                    return true;
            return false;
        }

        private static int ClampAtk(int v) => v <= 0 ? 0 : v > 20000 ? 20000 : v;

        internal void Read(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand, int[] slots)
        {
            var p1 = g.Player1;
            var p2 = g.Player2;
            var me = v == 0 ? p1 : p2;
            var op = v == 0 ? p2 : p1;
            bool mine = g.CurrentPlayer == me;
            int myId = me.Id, opId = op.Id, turn = g.Turn;
            ns = nx = ng = 0;
            Array.Clear(k0, 0, C_Count);
            Array.Clear(k1, 0, C_Count);

            own = Math.Min(7, me.BoardZone.SlotCount);
            foe = Math.Min(7, op.BoardZone.SlotCount);
            nh = Math.Min(Hands, me.HandZone.Count);
            int ready = 0, threat = 0, taunts = 0;

            for (int side = 0; side < 2; side++)
            {
                var x = side == 0 ? me : op;
                bool isCur = x == g.CurrentPlayer;
                int count = side == 0 ? own : foe;
                for (int i = 0; i < count; i++)
                {
                    var boardSlot = x.BoardZone.GetSlot(i);
                    int slot = side * 7 + i, at = slot * MinW, n = 0, b = N, far = N + WasMinX;
                    void T(ref int c, int val) { if (c < MinW) min[at + c++] = (short)val; }

                    short row = Catalog.RowOf(boardSlot.Card);
                    var info = Catalog.At(row);
                    T(ref n, row);

                    if (boardSlot is BoardObject loc)
                    {
                        T(ref n, b + 0);
                        b += 21;
                        T(ref n, b + Math.Min(25, Math.Max(0, loc.Durability)));
                        b += 26;
                        T(ref n, b + side);
                        b += 2;
                        b += 1 + 1 + 1 + 3 + 1;
                        bool locRattle = loc.HasDeathrattle;
                        if (!locRattle && loc.AppliedEnchantments != null)
                            for (int e = 0; e < loc.AppliedEnchantments.Count; e++)
                                if (loc.AppliedEnchantments[e].HasDeathrattle) { locRattle = true; break; }
                        if (locRattle) T(ref n, b);
                        b++;
                        int cool = loc.IsExhausted ? (loc[GameTag.LOCATION_ACTION_COOLDOWN] > 0 ? 2 : 1) : 0;
                        T(ref n, far + 1 + Math.Min(2, cool));
                        int d = BoardNum1(loc, info);
                        if (info.Counts ?? info.Numbered && d > 0) T(ref n, far + 9 + (d < 8 ? d : d < 12 ? 8 : 9));
                        minN[slot] = (byte)n;
                        continue;
                    }

                    if (boardSlot is Minion m)
                    {
                        int a = ClampAtk(m.AttackDamage);
                        int hp = m.Health;
                        ulong f = Catalog.KeysOf(m) & ~Catalog.FREEZES | (info.Keys & Catalog.FREEZES);
                        if (m.CantBeTargetedBySpells) f |= Catalog.ELUSIVE;
                        if (m.IsImmune) f |= Catalog.IMMUNE;
                        if (m.IsFrozen) f |= Catalog.FROZEN;
                        if (m.IsSilenced) f |= Catalog.SILENCED;
                        if (m.CantAttackHeroes) f |= Catalog.NOHERO;
                        if (m.CantAttack) f |= Catalog.CANTATTACK; else f &= ~Catalog.CANTATTACK;
                        if (m.HasCharge) f |= Catalog.CHARGE;
                        if (m[GameTag.IMMUNE_WHILE_ATTACKING] > 0) f |= Catalog.ATTACKIMMUNE;
                        bool dormant = m.IsDormant;
                        if (!dormant && m.Card.Untouchable) f |= Catalog.UNTOUCHABLE;

                        T(ref n, b + Math.Min(20, a));
                        b += 21;
                        T(ref n, b + Math.Min(25, Math.Max(0, hp)));
                        b += 26;
                        T(ref n, b + side);
                        b += 2;
                        bool canAtk = isCur && m.CanAttack && (!m.IsExhausted || (m.HasCharge && m.NumAttacksThisTurn == 0)) && !m.IsFrozen && a > 0;
                        int atkLimit = CombatRules.AttackLimit(m);
                        if (canAtk)
                        {
                            T(ref n, b);
                            if (m.CantAttackHeroes || m.AttackableByRush) T(ref n, far);
                            else if (side == 0) ready = Math.Min(20000, ready + a * Math.Max(0, atkLimit - m.NumAttacksThisTurn));
                        }
                        b++;
                        if (hp < m.BaseHealth) T(ref n, b);
                        b++;
                        if (HasTempAttack(g, m.Id)) T(ref n, b);
                        b++;
                        int extraSp = Math.Max(0, m[GameTag.SPELLPOWER] - (m.IsSilenced ? 0 : info.SpellPower));
                        if (extraSp > 0) T(ref n, b);
                        b += 3;
                        if ((f & Catalog.LIFESTEAL) != 0) T(ref n, b);
                        b++;
                        if (!dormant && m.HasDeathrattle) T(ref n, b);
                        b++;
                        f &= ~Catalog.LIFESTEAL;
                        if (DarkGifts.GiftsOf(m).Count > 0) f |= Catalog.GIFTED;
                        if (dormant) T(ref n, b + 18);
                        for (ulong w = f; w != 0; w &= w - 1)
                        {
                            int bit = Bits.Lowest(w);
                            if (bit < 40) T(ref n, flags[bit] >= 0 ? b + flags[bit] : far + 19 + bit);
                        }
                        if (dormant)
                        {
                            int left = DormantRules.TurnsRemaining(m);
                            int sleep = info.Dormant < 0 || left <= 0 || left > 200 ? 4 : Math.Min(3, left);
                            T(ref n, far + 4 + sleep);
                        }
                        int d = HeraldRules.IsSoldier(m.Card) && m[HeraldRules.RealizedFactor] > 0
                            ? HeraldRules.FactorToTier(m[HeraldRules.RealizedFactor]) : BoardNum1(m, info);
                        if (info.Counts ?? info.Numbered && d > 0) T(ref n, far + 9 + (d < 8 ? d : d < 12 ? 8 : 9));
                        if (m.AppliedEnchantments != null)
                        {
                            int added = 0;
                            for (int e = 0; e < m.AppliedEnchantments.Count && added < 3; e++)
                            {
                                var enc = m.AppliedEnchantments[e];
                                if (!IsLiveEnchantment(enc)) continue;
                                short erow = Catalog.RowOf(enc.Card);
                                if (erow > 0) { T(ref n, erow); added++; }
                            }
                        }
                        bool here = !dormant && !m.Card.Untouchable;
                        if (side == 1 && here)
                        {
                            if ((f & (Catalog.FROZEN | Catalog.CANTATTACK | Catalog.NOHERO)) == 0) threat = Math.Min(20000, threat + a * atkLimit);
                            if ((f & Catalog.TAUNT) != 0 && (f & Catalog.STEALTH) == 0) taunts += hp;
                        }
                    }
                    minN[slot] = (byte)n;
                }
            }

            int cap = Math.Max(10, me[GameTag.MAXRESOURCES]);
            int opCap = Math.Max(10, op[GameTag.MAXRESOURCES]);
            for (int i = 0; i < nh; i++)
            {
                var h = me.HandZone[i];
                bool unknown = h is Unknown || h.Card == null || h.Card.Type == CardType.INVALID;
                short row = unknown ? (short)0 : Catalog.RowOf(h.Card);
                var info = Catalog.At(row);
                int at = i * HandW, n = 0, cost = unknown ? 0 : CostRules.EffectiveCost(h), far = N + WasHandX;
                void T(ref int c, int val) { if (c < HandW) hand[at + c++] = (short)val; }
                T(ref n, row);
                T(ref n, N + Math.Min(12, Math.Max(0, cost)));
                T(ref n, N + 13 + (mine ? cost <= Math.Max(0, me.RemainingMana) ? 1 : 0 : cost <= Math.Min(cap, me.BaseMana + 1) - me.OverloadOwed ? 3 : 2));
                int plus = 0;
                if (h is Minion hm) plus = (hm[GameTag.ATK] - info.Atk) + (hm[GameTag.HEALTH] - info.Hp);
                else if (h is Weapon hw) plus = (hw[GameTag.ATK] - info.Atk) + (hw[GameTag.DURABILITY] - info.Hp);
                if (plus != 0) T(ref n, N + 17 + Bits.Clamp(plus + 3, 0, 14));
                if (TemporaryRules.IsTemporary(h) || h[GameTag.GHOSTLY] == 1) T(ref n, N + 40);
                int d = unknown ? 0 : info.Counts == true && PayloadRules.HeldOpponentCopy(h) ? 1 : ScriptNum1(h, info);
                if (!info.ByTier && (info.Counts ?? info.Numbered && d > 0)) T(ref n, far + (d < 8 ? d : d < 12 ? 8 : 9));
                far += 10;
                if (h[GameTag.PREPARED] != 0) T(ref n, far);
                if (h[GameTag.PREPARING] != 0) T(ref n, far + 1);
                if (!unknown && h is Playable pq && info.Pay == 0 && CostRules.PaymentKind(pq) == CostPaymentKind.Health) T(ref n, far + 2);
                if (DarkGifts.GiftsOf(h).Count > 0) T(ref n, far + 3);
                if (!unknown && PayloadRules.CopiedFromOpponent(h)) T(ref n, far + 4);
                far += 5;
                bool edge = i == 0 || i == me.HandZone.Count - 1;
                if (info.Outcast && edge) T(ref n, far);
                if (info.Half1 != 0 || info.Whole != 0) T(ref n, far + (edge ? 2 : 1));
                far += 3;
                ulong hfl = unknown ? 0UL : (Catalog.KeysOf(h) & ~info.Keys & ~Catalog.FREEZES);
                if (h is Minion && !unknown && h is Character hc && hc.CantBeTargetedBySpells && (info.Keys & Catalog.ELUSIVE) == 0)
                    hfl |= Catalog.ELUSIVE;
                if ((hfl & Catalog.LIFESTEAL) != 0) T(ref n, far);
                if ((hfl & ~Catalog.LIFESTEAL) != 0) T(ref n, far + 1);
                if (h.AppliedEnchantments != null)
                {
                    int added = 0;
                    for (int e = 0; e < h.AppliedEnchantments.Count && added < 2; e++)
                    {
                        var enc = h.AppliedEnchantments[e];
                        if (!IsLiveEnchantment(enc)) continue;
                        short erow = Catalog.RowOf(enc.Card);
                        if (erow > 0) { T(ref n, erow); added++; }
                    }
                }
                handN[i] = (byte)n;
            }

            // Sort before truncating: the input must not reveal the deck's order.
            int rawNd = me.DeckZone.Count;
            nd = Math.Min(DeckMax - 4, rawNd);
            int buffed = 0, cheap = 0, more = rawNd - nd;
            int nDeckBuf = Math.Min(deckBuf.Length, rawNd);
            var guessed = sampled ? null : mem?.OwnDeckGuess;
            for (int i = 0; i < nDeckBuf; i++)
            {
                var c = me.DeckZone[i];
                bool unknown = c is Unknown || c.Card == null || c.Card.Type == CardType.INVALID;
                short row = !unknown ? Catalog.RowOf(c.Card) : guessed?[i] == null ? (short)0 : Catalog.LookupRow(guessed[i]);
                bool isBuffed = false, isCheap = false;
                if (!unknown)
                {
                    var info = Catalog.At(row);
                    int bonus = c is Minion dm ? (dm[GameTag.ATK] - info.Atk) + (dm[GameTag.HEALTH] - info.Hp)
                        : c is Weapon dw ? (dw[GameTag.ATK] - info.Atk) + (dw[GameTag.DURABILITY] - info.Hp) : 0;
                    bool hasLive = false;
                    if (c.AppliedEnchantments != null)
                        for (int e = 0; e < c.AppliedEnchantments.Count; e++)
                            if (IsLiveEnchantment(c.AppliedEnchantments[e])) { hasLive = true; break; }
                    isBuffed = bonus > 0 || hasLive;
                    isCheap = c.Cost < info.Cost;
                }
                deckBuf[i] = new DeckEntry { Row = row, Buffed = isBuffed, Cheap = isCheap };
            }
            Array.Sort(deckBuf, 0, nDeckBuf);
            for (int i = 0; i < nd; i++)
            {
                deck[i] = deckBuf[i].Row;
                if (deckBuf[i].Buffed) buffed++;
                if (deckBuf[i].Cheap) cheap++;
            }
            if (buffed > 0) deck[nd++] = (short)(N + (buffed > 5 ? 1 : 0));
            if (cheap > 0) deck[nd++] = (short)(N + WasDeckX + (cheap > 5 ? 1 : 0));
            if (more > 0) deck[nd++] = (short)(N + WasDeckX + 2);

            postDeckEntriesBuf.Clear();
            shuffleOps0Buf.Clear();
            shuffleOps1Buf.Clear();
            hurtBuf.Clear();
            int minions0 = 0, minions1 = 0;

            int nd0 = 0, nd1 = 0;
            int typesCur0 = 0, typesLast0 = 0, typesCur1 = 0, typesLast1 = 0;
            int dragCur0 = 0, dragLast0 = 0, dragCur1 = 0, dragLast1 = 0;
            bool hpStartSet0 = false, hpStartSet1 = false;
            int hpStart0 = me.Hero.Health, hpStart1 = op.Hero.Health;
            int curTurn0 = -1, curTurn1 = -1;
            int prevTurnControllerId = -1;

            foreach (var f in g.HistoryFacts.Query.Events<HistoryFact>())
            {
                int cid = f.ControllerId;
                bool isMe = cid == myId;
                bool isThisTurn = f.Turn == turn;

                if (f is TurnStartedFact ts)
                {
                    if (prevTurnControllerId == myId) k0[C_UndeadDiedSinceLast] = 0;
                    else if (prevTurnControllerId == opId) k1[C_UndeadDiedSinceLast] = 0;
                    prevTurnControllerId = cid;
                    if (isMe)
                    {
                        k0[C_TurnsTaken] = ts.TurnsTaken;
                        curTurn0 = ts.Turn;
                        minions0 = 0;
                        typesLast0 = typesCur0; typesCur0 = 0;
                        dragLast0 = dragCur0; dragCur0 = 0;
                    }
                    else
                    {
                        k1[C_TurnsTaken] = ts.TurnsTaken;
                        curTurn1 = ts.Turn;
                        minions1 = 0;
                        typesLast1 = typesCur1; typesCur1 = 0;
                        dragLast1 = dragCur1; dragCur1 = 0;
                    }
                }
                else if (f is HandEnteredFact he)
                {
                    if (sampled && !isMe && he.FromZone == Zone.DECK && he.EntityId != 0)
                        postDeckEntriesBuf.Add(he.EntityId);
                }
                else if (f is ManaSpentFact mp)
                {
                    if (isThisTurn)
                    {
                        if (isMe && mine) k0[C_Spent] += mp.Mana;
                        else if (!isMe && !mine) k1[C_Spent] += mp.Mana;
                    }
                    if (mp.Mana == 2 && mp.Health == 0 && mp.ActionKind == HistoryPaymentKind.Play)
                    {
                        if (isMe) k0[C_CardsPlayedFor2]++; else k1[C_CardsPlayedFor2]++;
                    }
                }
                else if (f is CardPlayedFact cp)
                {
                    var k = isMe ? k0 : k1;
                    k[C_LastCardPaidCost] = cp.PaidCost;
                    if (isMe && cp.OriginKnown && !cp.StartedInDeck) k[C_Foreign]++;
                    if (cp.CardType == CardType.MINION)
                    {
                        bool isDragon = cp.Races.Contains(Race.DRAGON) || cp.Races.Contains(Race.ALL);
                        int types = cp.DefinitionKnown ? Catalog.At(Catalog.RowOf(Cards.FromAssetId(cp.DbfId))).Races : 0;
                        if (isMe)
                        {
                            if (f.Turn == curTurn0) { minions0++; typesCur0 |= types; if (isDragon) dragCur0++; }
                        }
                        else if (f.Turn == curTurn1) { minions1++; typesCur1 |= types; if (isDragon) dragCur1++; }
                    }
                    if (!isMe && cp.DefinitionKnown && ns < SeenMax)
                    {
                        bool fromDeck = mem != null && mem.DrawnPlays.Contains(cp.PlayId)
                            || sampled && postDeckEntriesBuf.Contains(cp.EntityId);
                        if (fromDeck)
                        {
                            var card = Cards.FromAssetId(cp.DbfId);
                            short row = Catalog.RowOf(card);
                            if (row > 0)
                            {
                                if (!NeverShown(g, card, cp.EntityId)) seen[ns++] = row;
                            }
                        }
                    }
                }
                else if (f is SpellCastFact sf)
                {
                    if (sf.SpellSchool == Catalog.FEL && sf.Outcome == HistoryCastOutcome.Completed
                        && (sf.CasterKind == HistoryCastKind.Player || sf.CasterKind == HistoryCastKind.Repeat))
                    {
                        if (isMe) k0[C_Fel]++; else k1[C_Fel]++;
                    }
                }
                else if (f is MinionDiedFact md)
                {
                    if (md.DefinitionKnown)
                    {
                        short row = Catalog.RowOf(Cards.FromAssetId(md.DbfId));
                        if (isMe) { if (nd0 < dead0.Length) dead0[nd0++] = row; }
                        else { if (nd1 < dead1.Length) dead1[nd1++] = row; }
                    }
                    bool undead = false;
                    for (int ri = 0; ri < md.Races.Count; ri++)
                        if (md.Races[ri] == Race.UNDEAD || md.Races[ri] == Race.ALL) { undead = true; break; }
                    if (undead)
                    {
                        if (isMe) k0[C_UndeadDiedSinceLast] = 1;
                        else k1[C_UndeadDiedSinceLast] = 1;
                    }
                }
                else if (f is AttackFinishedFact af)
                {
                    if (af.ReachedCombat)
                    {
                        var k = isMe ? k0 : k1;
                        k[C_FriendlyAttacksGame]++;
                        if (af.AttackerType == CardType.HERO) k[C_HeroAttacksGame]++;
                    }
                }
                else if (f is DiscoverCompletedFact)
                {
                    if (isThisTurn) { if (isMe) k0[C_DiscoveredTurn] = 1; else k1[C_DiscoveredTurn] = 1; }
                }
                else if (f is DamageResolvedHistoryFact dm)
                {
                    if (isThisTurn)
                    {
                        if (dm.Amount > 0 && dm.VictimControllerId == g.CurrentPlayer.Id) hurtBuf.Add(dm.VictimId);
                        if (dm.SourceKind == CardType.SPELL)
                        {
                            var k = isMe ? k0 : k1;
                            k[C_DealtSpellDmgTurn] = 1;
                            k[C_SpellDmgTurn] += dm.Amount;
                        }
                        if (dm.VictimType == CardType.HERO)
                        {
                            if (dm.VictimControllerId == myId) k0[C_EnemyHeroHitsTurn]++;
                            else if (dm.VictimControllerId == opId) k1[C_EnemyHeroHitsTurn]++;
                        }
                    }
                }
                else if (f is HeroHealthChangedFact hh)
                {
                    if (isThisTurn)
                    {
                        if (isMe)
                        {
                            k0[C_HeroHpChangedTurn] = 1;
                            if (!hpStartSet0) { hpStartSet0 = true; hpStart0 = hh.OldHealth; }
                        }
                        else
                        {
                            k1[C_HeroHpChangedTurn] = 1;
                            if (!hpStartSet1) { hpStartSet1 = true; hpStart1 = hh.OldHealth; }
                        }
                    }
                }
                else if (f is ShuffleOperationFact sh && sh.ControllerId == sh.DestinationControllerId)
                {
                    if (sh.DestinationControllerId == myId) { if (shuffleOps0Buf.Add(sh.OperationId)) k0[C_ShufflesOwn]++; }
                    else if (sh.DestinationControllerId == opId) { if (shuffleOps1Buf.Add(sh.OperationId)) k1[C_ShufflesOwn]++; }
                }
            }

            k0[C_TypesThisTurn] = mine ? typesCur0 : 0;
            k0[C_TypesLastTurn] = mine ? typesLast0 : typesCur0;
            k1[C_TypesThisTurn] = !mine ? typesCur1 : 0;
            k1[C_TypesLastTurn] = !mine ? typesLast1 : typesCur1;
            k0[C_DragonsThisTurn] = mine ? dragCur0 : 0;
            k0[C_DragonsLastTurn] = mine ? dragLast0 : dragCur0;
            k1[C_DragonsThisTurn] = !mine ? dragCur1 : 0;
            k1[C_DragonsLastTurn] = !mine ? dragLast1 : dragCur1;
            k0[C_HeroHpTurnStart] = hpStart0;
            k1[C_HeroHpTurnStart] = hpStart1;
            k1[C_Foreign] = 0; // Veiled for opponent: never leak origin knowledge.

            FillDirectCounters(k0, me, g);
            FillDirectCounters(k1, op, g);
            for (int side = 0; side < 2; side++)
            {
                var k = side == 0 ? k0 : k1;
                int minions = side == 0 ? minions0 : minions1;
                k[C_HeroTookDmgTurn] = k[C_EnemyHeroHitsTurn] > 0 ? 1 : 0;
                for (int i = 0; i < 3; i++) k[C_JustPlayed + i] = minions > 2 * i ? 1 : 0;
                for (int i = 0; i < 6; i++) k[C_PlayedMinion + i] = minions > i ? 1 : 0;
                if ((side == 0) == mine) for (int i = 0; i < 4; i++) k[C_HurtOne + i] = hurtBuf.Count > i ? 1 : 0;
            }
            if (mem != null) foreach (var c in mem.OwnList) if (c.Type == CardType.MINION) k0[C_StartingMinions] += c.Cost;

            for (int i = 0; i < op.HandZone.Count && ns < SeenMax; i++)
            {
                var eh = op.HandZone[i];
                if (!sampled && mem != null && i == mem.Coin && Catalog.CoinCard != null)
                {
                    short coinRow = Catalog.RowOf(Catalog.CoinCard);
                    if (coinRow > 0) seen[ns++] = (short)(N + coinRow);
                }
                else if (IsPublicEnemyHand(eh, i, mem, sampled, pubEnemyHand) && !(eh is Unknown))
                {
                    short erow = Catalog.RowOf(eh.Card);
                    if (erow > 0) seen[ns++] = (short)(N + erow);
                }
            }

            for (int i = Math.Max(0, nd0 - 24); i < nd0; i++) dead[nx++] = dead0[i];
            for (int i = Math.Max(0, nd1 - 16); i < nd1; i++) dead[nx++] = (short)(N + dead1[i]);

            int o = 2 * N;
            void G(int value, int size)
            {
                if (ng < GlobMax) glob[ng++] = (short)(o + (value < 0 ? 0 : value >= size ? size - 1 : value));
                o += size;
            }
            void B(bool value) { if (value && ng < GlobMax) glob[ng++] = (short)o; o++; }
            void Q(short row, int role) { if (row > 0 && ng < GlobMax) glob[ng++] = (short)(role * N + row); }

            int myQuest = me.SecretZone.Quest != null ? 1 + Math.Min(10, me.SecretZone.Quest.QuestProgress) : 0;
            if (myQuest == 0)
                foreach (var q in me.SecretZone.ModernQuests) myQuest = 1 + Math.Min(10, q.QuestProgress);
            int theirQuest = op.SecretZone.Quest != null ? 1 + Math.Min(10, op.SecretZone.Quest.QuestProgress) : 0;
            if (theirQuest == 0)
                foreach (var q in op.SecretZone.ModernQuests) theirQuest = 1 + Math.Min(10, q.QuestProgress);

            int secrets = sampled ? op.SecretZone.Count(z => z.IsSecret) : oppSecrets;
            var myHero = me.Hero;
            var opHero = op.Hero;
            var myWep = myHero.Weapon;
            var opWep = opHero.Weapon;
            int myWepAtk = myWep != null ? ClampAtk(myWep.AttackDamage) : 0;
            int opWepAtk = opWep != null ? ClampAtk(opWep.AttackDamage) : 0;
            int myHeroAtk = ClampAtk(myHero.AttackDamage);
            bool heroCanAtk = mine && myHero.CanAttack && !myHero.IsExhausted && !myHero.IsFrozen && myHeroAtk > 0;
            bool hasChoice = me.Choice != null && me.Choice.ChoiceType != ChoiceType.MULLIGAN;

            G(myHero.Health, 41);
            G(opHero.Health, 41);
            G(myHero.Armor / 2, 16);
            G(opHero.Armor / 2, 16);
            G(mine ? Math.Min(10, Math.Max(0, me.RemainingMana)) : 11, 12);
            G(me.BaseMana, 11);
            G(op.BaseMana, 11);
            G(me.HandZone.Count, 11);
            G(op.HandZone.Count, 11);
            G(me.DeckZone.Count < 10 ? me.DeckZone.Count : 9 + me.DeckZone.Count / 5, 18);
            G(op.DeckZone.Count < 10 ? op.DeckZone.Count : 9 + op.DeckZone.Count / 5, 18);
            G(myWep == null ? 0 : 1 + myWepAtk, 10);
            G(myWep == null ? 0 : myWep.Durability, 9);
            G(opWep == null ? 0 : 1 + opWepAtk, 10);
            G(opWep == null ? 0 : opWep.Durability, 9);
            if (heroCanAtk) ready = Math.Min(20000, ready + myHeroAtk);
            if (opWep != null && !opHero.IsFrozen) threat = Math.Min(20000, threat + opWepAtk);
            G(myHero.Health + myHero.Armor - threat + 6, 32);
            G(opHero.Health + opHero.Armor + taunts - ready + 4, 32);
            G(Math.Min(19, ready), 20);
            G(Math.Min(24, threat), 25);
            G(secrets, 6);
            G(me.OverloadOwed, 6);
            G(turn / 4, 16);
            G(myHero.Fatigue, 8);
            G(opHero.Fatigue, 8);
            G(0, 14);
            G(0, 14);
            G(myQuest, 12);
            G(theirQuest, 12);
            G(0, 14);
            G(0, 14);
            G(0, 8);
            G(hasChoice && mine ? 2 : 0, 40);
            G(0, 3);
            B(mine);
            B(mine && myHero.HeroPower != null && !myHero.HeroPower.IsExhausted);
            B(mine && k0[C_Cards] > 0);
            o += 3;
            B(myHero.IsFrozen);
            B(opHero.IsFrozen);
            B(heroCanAtk);
            o++;
            B(opHero.IsImmune);
            B(hasChoice);
            B(me.NumTurnsLeft > 1);
            B(op.NumTurnsLeft > 1);
            o += 12;
            G(mine && myHero.HeroPower != null ? CostRules.EffectiveCost(myHero.HeroPower) : 0, 5);
            G(0, 3);
            G(0, 3);
            G(mine ? k0[C_Spells] : 0, 6);
            G(0, 6);
            G(k0[C_Powers] / 2, 8);
            G(0, 6);
            G(0, 5);
            G(0, 3);
            G(0, 3);
            G(k0[C_Died] + k1[C_Died], 6);
            G(mine ? k0[C_Cards] : 0, 6);
            Q(myWep != null ? Catalog.RowOf(myWep.Card) : (short)0, 0);
            Q(opWep != null ? Catalog.RowOf(opWep.Card) : (short)0, 1);
            Q(myHero.HeroPower != null ? Catalog.RowOf(myHero.HeroPower.Card) : (short)0, 0);
            Q(opHero.HeroPower != null ? Catalog.RowOf(opHero.HeroPower.Card) : (short)0, 1);

            o = 2 * N + WasGlobX;
            G(mine ? Math.Max(0, me.RemainingMana) - 10 : 0, 6);
            G(me.BaseMana - 10, 5);
            G(op.BaseMana - 10, 5);
            G(op.OverloadOwed, 6);
            G((myHero.BaseHealth - 20) / 5, 8);
            G((opHero.BaseHealth - 20) / 5, 8);
            G(me.CurrentSpellPower, 6);
            moreCounters.Read(g, me, op, slots, C_Count);
            G((mem?.OwnBeasts.Count ?? 0) + moreCounters.Kept[0], 8);
            G(moreCounters.Kept[1], 8);
            G(hasChoice && mine ? 1 : 0, 6);
            B(mine && me.SecondaryHeroPower != null && !me.SecondaryHeroPower.IsExhausted);
            B(myHero.IsImmune);
            B(opHero.HasStealth);
            B(cap > 10);
            B(opCap > 10);
            B(true);
            Q(me.SecondaryHeroPower != null ? Catalog.RowOf(me.SecondaryHeroPower.Card) : (short)0, 0);
            Q(op.SecondaryHeroPower != null ? Catalog.RowOf(op.SecondaryHeroPower.Card) : (short)0, 1);
            if (hasChoice && mine && g.IdEntityDic.TryGetValue(me.Choice.SourceId, out var asker))
                Q(Catalog.RowOf(asker.Card), 0);

            int fxAt = o;
            o += 2 * 10;
            int hidden = 0;
            for (int side = 0; side < 2; side++)
            {
                var x = side == 0 ? me : op;
                int far = 0, fxCount = 0;
                void AddFx(IPlayable z)
                {
                    if (fxCount >= 9) return;
                    fxCount++;
                    if (side == 1 && z.Card.IsSecret) { hidden++; return; }
                    short row = Catalog.RowOf(z.Card);
                    if (row <= 0) { if (side == 1) hidden++; return; }
                    Q(row, side);
                    var info = Catalog.At(row);
                    int d = z is Spell quest && info.Quest ? quest.QuestProgress
                        : z is Enchantment && info.Counts == true ? Math.Min(100, Math.Max(0, z[GameTag.TAG_SCRIPT_DATA_NUM_1])) : 0;
                    if (d > far) far = d;
                }
                foreach (var z in x.SecretZone)
                    if (!z.IsAura && z.Card[GameTag.QUEST] == 0 && z.Card[GameTag.SIDEQUEST] == 0 && z.Card[QuestRules.QuestlineTag] == 0) AddFx(z);
                if (x.SecretZone.Quest != null) AddFx(x.SecretZone.Quest);
                foreach (var z in x.SecretZone.ModernQuests) AddFx(z);
                foreach (var z in x.SecretZone.Auras) AddFx(z);
                if (x.AppliedEnchantments != null)
                    foreach (var enc in x.AppliedEnchantments) if (IsLiveEnchantment(enc)) AddFx(enc);
                if (x.Hero.AppliedEnchantments != null)
                    foreach (var enc in x.Hero.AppliedEnchantments) if (IsLiveEnchantment(enc)) AddFx(enc);
                if (side == 1 && !sampled)
                {
                    int extraHidden = Math.Max(0, oppSecrets - op.SecretZone.Count(z => z.IsSecret));
                    hidden += extraHidden;
                }
                if (far > 0 && ng < GlobMax) glob[ng++] = (short)(fxAt + side * 10 + Math.Min(9, far));
            }
            G(hidden, 6);
            if (o > 2 * N + CountAt) throw new InvalidOperationException("the view needs " + (o - 2 * N) + " facts");

            for (int side = 0; side < 2; side++)
            {
                var k = side == 0 ? k0 : k1;
                for (int i = 0; i < C_Count && ng < GlobMax; i++)
                {
                    int z = Step(k[i]);
                    if (z >= 0) glob[ng++] = (short)(2 * N + CountAt + (2 * slots[i] + side) * 8 + z);
                }
                for (int i = C_Count; i < slots.Length && ng < GlobMax; i++)
                {
                    int z = slots[i] < 0 ? -1 : Step(moreCounters.k[side][i - C_Count]);
                    if (z >= 0) glob[ng++] = (short)(2 * N + CountAt + (2 * slots[i] + side) * 8 + z);
                }
            }
        }

        private static void FillDirectCounters(int[] k, Controller c, Game g)
        {
            bool cur = c == g.CurrentPlayer;
            k[C_Cards] = cur ? c.NumCardsPlayedThisTurn : 0;
            k[C_Minions] = cur ? c.NumMinionsPlayedThisTurn : 0;
            int spellsTurn = 0;
            if (cur)
                for (int i = 0; i < c.CardsPlayedThisTurn.Count; i++)
                    if (c.CardsPlayedThisTurn[i].Type == CardType.SPELL) spellsTurn++;
            k[C_Spells] = spellsTurn;
            k[C_SpellsGame] = c.NumSpellsPlayedThisGame;
            k[C_Died] = c.NumFriendlyMinionsThatDiedThisTurn;
            k[C_Drawn] = c.NumCardsDrawnThisTurn;
            k[C_Hurt] = c.Hero.DamageTakenThisTurn;
            k[C_Healed] = c.AmountHeroHealedThisTurn;
            k[C_Discards] = c.NumDiscardedThisGame;
            k[C_Corpses] = CorpseRules.Available(c);
            k[C_Attacks] = cur ? c.NumFriendlyMinionsThatAttackedThisTurn : 0;
            k[C_Powers] = c.NumTimesHeroPowerUsedThisGame;
            k[C_PowersTurn] = cur ? c.HeroPowerActivationsThisTurn : 0;
            k[C_Overloads] = c.OverloadThisGame;
            k[C_PlayedQuest] = QuestRules.HasPlayedQuest(c) ? 1 : 0;
            k[C_RestoredHpTurn] = HealingRules.RestoredHealthThisTurn(c) ? 1 : 0;
            k[C_Herald] = HeraldRules.Count(c);
            k[C_Imbue] = ImbueRules.Count(c);
            k[C_HeraldClass] = c[HeraldRules.Profile];
        }

        internal void ReadOpening(int seat, int ownHp, int opHp,
            short[] ownHand, int ownNh, short[] ownDeck, int ownNd, int opNh, int opNd,
            short ownPower, short opPower)
        {
            ns = nx = ng = 0;
            own = foe = 0;
            nh = Math.Min(Hands, ownNh);
            bool mine = seat == 0;
            int mana = mine ? 1 : 0;
            int crystals = mine ? 1 : 0;
            int opCrystals = mine ? 0 : 1;
            int cap = 10;

            for (int i = 0; i < nh; i++)
            {
                short row = ownHand[i];
                var d = Catalog.At(row);
                int at = i * HandW, n = 0, c = d.Cost, far = N + WasHandX;
                void T(ref int cnt, int val) { if (cnt < HandW) hand[at + cnt++] = (short)val; }
                T(ref n, row);
                T(ref n, N + Math.Min(12, Math.Max(0, c)));
                T(ref n, N + 13 + (mine ? c <= mana ? 1 : 0 : c <= Math.Min(cap, crystals + 1) ? 3 : 2));
                if (d.Outcast && (i == 0 || i == ownNh - 1)) T(ref n, far + 15);
                if (d.Half1 != 0 || d.Whole != 0) T(ref n, far + 15 + (i == 0 || i == ownNh - 1 ? 2 : 1));
                handN[i] = (byte)n;
            }

            nd = Math.Min(DeckMax - 4, ownNd);
            for (int i = 0; i < nd; i++) deck[i] = ownDeck[i];
            if (ownNd > nd) deck[nd++] = (short)(N + WasDeckX + 2);

            int o = 2 * N;
            void G(int value, int size)
            {
                if (ng < GlobMax) glob[ng++] = (short)(o + (value < 0 ? 0 : value >= size ? size - 1 : value));
                o += size;
            }
            void B(bool value) { if (value && ng < GlobMax) glob[ng++] = (short)o; o++; }
            void Q(short row, int role) { if (row > 0 && ng < GlobMax) glob[ng++] = (short)(role * N + row); }

            G(ownHp, 41); G(opHp, 41); G(0, 16); G(0, 16);
            G(mine ? mana : 11, 12); G(crystals, 11); G(opCrystals, 11);
            G(ownNh, 11); G(opNh, 11);
            G(ownNd < 10 ? ownNd : 9 + ownNd / 5, 18);
            G(opNd < 10 ? opNd : 9 + opNd / 5, 18);
            G(0, 10); G(0, 9); G(0, 10); G(0, 9);
            G(ownHp + 6, 32); G(opHp + 4, 32);
            G(0, 20); G(0, 25); G(0, 6); G(0, 6); G(0, 16); G(0, 8); G(0, 8);
            G(0, 14); G(0, 14); G(0, 12); G(0, 12); G(0, 14); G(0, 14); G(0, 8); G(0, 40); G(0, 3);
            B(mine); B(mine); B(false); o += 3;
            B(false); B(false); B(false); o++; B(false); B(false); B(false); B(false); o += 12;
            G(mine ? Catalog.At(ownPower).Cost : 0, 5);
            G(0, 3); G(0, 3); G(0, 6); G(0, 6); G(0, 8); G(0, 6); G(0, 5); G(0, 3); G(0, 3); G(0, 6); G(0, 6);
            Q(ownPower, 0); Q(opPower, 1);

            o = 2 * N + WasGlobX;
            G(0, 6); G(crystals - 10, 5); G(opCrystals - 10, 5); G(0, 6);
            G((ownHp - 20) / 5, 8); G((opHp - 20) / 5, 8);
            G(0, 6); G(0, 8); G(0, 8); G(0, 6);
            B(false); B(false); B(false); B(false); B(false); B(true);
            o += 20;
            G(0, 6);
        }

        internal void Action(Game g, PlayerTask task, short[] to)
        {
            var me = task.Controller;
            var op = me.Opponent;
            int x = N, far = N + WasActX, again = N + ActX;
            to[0] = to[1] = to[2] = to[3] = -1;
            to[4] = to[5] = 0;

            void PlaceSlot(IEntity entity, bool asTarget)
            {
                if (entity == null) return;
                if (entity is Hero h)
                {
                    if (asTarget) to[2] = (short)(h.Controller == me ? x + 48 : x + 49);
                    return;
                }
                if (entity.Zone == me.BoardZone)
                {
                    int idx = Catalog.SlotIndex(me.BoardZone, entity);
                    if (idx >= 0 && idx < 7) { if (asTarget) to[5] = (short)(1 + idx); else to[4] = (short)(1 + idx); }
                }
                else if (entity.Zone == op.BoardZone)
                {
                    int idx = Catalog.SlotIndex(op.BoardZone, entity);
                    if (idx >= 0 && idx < 7) to[5] = (short)(8 + idx);
                }
                else if (entity.Zone == me.HandZone)
                {
                    int idx = Catalog.HandIndex(me.HandZone, entity);
                    if (idx >= 0 && idx < Hands) to[4] = (short)(15 + idx);
                }
            }

            void Part(CardInfo info, int sub)
            {
                if (sub == 0) return;
                short branchRow = !info.EitherSide && sub <= info.Branches.Length ? info.Branches[sub - 1] : (short)0;
                to[1] = branchRow > 0 ? branchRow : (short)(sub <= 2 ? x + sub : far + Math.Min(3, sub - 3));
            }

            switch (task.PlayerTaskType)
            {
                case PlayerTaskType.END_TURN:
                    to[0] = (short)x;
                    return;

                case PlayerTaskType.PLAY_CARD:
                {
                    var play = (PlayCardTask)task;
                    short row = Catalog.RowOf(play.Source.Card);
                    var info = Catalog.At(row);
                    to[0] = row;
                    int handIdx = Catalog.HandIndex(me.HandZone, play.Source);
                    if (handIdx >= 0 && handIdx < Hands) to[4] = (short)(15 + handIdx);
                    int sub = Math.Max(0, play.ChooseOne);
                    Part(info, sub);
                    if (info.Type == CardInfo.MINION && me.BoardZone.SlotCount > 0)
                    {
                        int nb = me.BoardZone.SlotCount;
                        int pos = play.ZonePosition;
                        to[sub == 0 ? 1 : 3] = (short)(pos >= nb ? x + 3 : pos == 0 ? x + 4 : x + 5);
                        if (play.ActionTarget == null && pos >= 0 && pos < nb) to[5] = (short)(1 + pos);
                    }
                    if (play.ActionTarget != null) PlaceSlot(play.ActionTarget, true);
                    break;
                }

                case PlayerTaskType.HERO_POWER:
                {
                    var hp = (HeroPowerTask)task;
                    var srcCard = hp.Source?.Card ?? me.Hero.HeroPower?.Card;
                    to[0] = Catalog.RowOf(srcCard);
                    int sub = Math.Max(0, hp.ChooseOne);
                    to[1] = (short)(x + 6 + Math.Min(2, sub));
                    if (hp.ActionTarget != null) PlaceSlot(hp.ActionTarget, true);
                    break;
                }

                case PlayerTaskType.TRADE_CARD:
                {
                    to[0] = Catalog.RowOf(task.Source.Card);
                    to[1] = (short)(far + 4);
                    int handIdx = Catalog.HandIndex(me.HandZone, task.Source);
                    if (handIdx >= 0 && handIdx < Hands) to[4] = (short)(15 + handIdx);
                    break;
                }

                case PlayerTaskType.FORGE_CARD:
                case PlayerTaskType.PREPARE_CARD:
                {
                    to[0] = Catalog.RowOf(task.Source.Card);
                    to[1] = (short)(far + 5);
                    int handIdx = Catalog.HandIndex(me.HandZone, task.Source);
                    if (handIdx >= 0 && handIdx < Hands) to[4] = (short)(15 + handIdx);
                    break;
                }

                case PlayerTaskType.CHOOSE:
                {
                    var ch = (ChooseTask)task;
                    var choice = me.Choice;
                    int offerId = ch.Choices.Count > 0 ? ch.Choices[0] : 0;
                    int offerIdx = choice != null ? choice.Choices.IndexOf(offerId) : 0;
                    if (offerIdx < 0) offerIdx = 0;
                    g.IdEntityDic.TryGetValue(offerId, out var offerEnt);
                    short offerRow = offerEnt != null ? Catalog.RowOf(offerEnt.Card) : (short)0;
                    to[0] = offerRow;
                    if (choice != null && g.IdEntityDic.TryGetValue(choice.SourceId, out var asker))
                        to[1] = (short)(again + Catalog.RowOf(asker.Card));
                    if (offerEnt != null && offerEnt[GameTag.DARK_GIFT_ENTITY] is int giftId && giftId > 0
                        && g.IdEntityDic.TryGetValue(giftId, out var giftEnt))
                        to[2] = (short)(again + Catalog.RowOf(giftEnt.Card));
                    bool isRewind = choice != null && choice.ChoiceAction == ChoiceAction.REWIND;
                    to[3] = (short)(isRewind ? far + 7 + Math.Min(1, offerIdx) : x + 11);
                    if (offerEnt != null && IsRealEntity(offerEnt)) PlaceSlot(offerEnt, offerEnt.Zone == me.BoardZone || offerEnt.Zone == op.BoardZone);
                    break;
                }

                case PlayerTaskType.HERO_ATTACK:
                case PlayerTaskType.MINION_ATTACK:
                {
                    bool isHero = task.PlayerTaskType == PlayerTaskType.HERO_ATTACK;
                    to[0] = (short)(isHero ? x + 40 : x + 41);
                    if (!isHero) PlaceSlot(task.Source, false);
                    int myAtk = isHero ? Math.Max(0, me.Hero.AttackDamage)
                        : task.Source is Minion am ? Math.Max(0, am.AttackDamage) : 0;
                    bool myPoison = isHero ? (me.Hero.Weapon?[GameTag.POISONOUS] ?? 0) > 0
                        : task.Source != null && task.Source[GameTag.POISONOUS] > 0;
                    bool myDivine = !isHero && task.Source != null && task.Source[GameTag.DIVINE_SHIELD] > 0;
                    if (task.ActionTarget is Minion dm)
                    {
                        int myHp = isHero ? me.Hero.Health + me.Hero.Armor : task.Source is Minion m2 ? m2.Health : 0;
                        bool kills = (myAtk >= dm.Health || myPoison) && dm[GameTag.DIVINE_SHIELD] <= 0;
                        bool dies = (dm.AttackDamage >= myHp || !isHero && dm[GameTag.POISONOUS] > 0) && !myDivine;
                        to[3] = (short)(x + 42 + (kills ? 1 : 0) + (dies ? 2 : 0));
                    }
                    else if (task.ActionTarget is Hero dh)
                        to[3] = (short)(myAtk >= dh.Health + dh.Armor ? x + 47 : x + 46);
                    if (task.ActionTarget != null) PlaceSlot(task.ActionTarget, true);
                    break;
                }

                default:
                {
                    short row = task.Source != null ? Catalog.RowOf(task.Source.Card) : (short)0;
                    to[0] = row;
                    if (task.Source != null) PlaceSlot(task.Source, false);
                    to[3] = (short)(far + 6);
                    Part(Catalog.At(row), Math.Max(0, task.ChooseOne));
                    if (task.ActionTarget != null) PlaceSlot(task.ActionTarget, true);
                    break;
                }
            }
        }

        internal static bool IsRealEntity(IEntity e) =>
            e?.Zone != null && (e.Zone.Type == Zone.HAND || e.Zone.Type == Zone.PLAY || e.Zone.Type == Zone.DECK);
    }
}
