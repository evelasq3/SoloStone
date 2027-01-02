namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;
    using SabberStoneCore.Tasks.SimpleTasks;

    internal static class Moves
    {
        // Bit layout: [type:4][src:5][tgt:5][sub:4][pos:4]
        private const int T_END = 0, T_PLAY = 1, T_POWER = 2, T_ATTACK = 3, T_TRADE = 4, T_PREPARE = 5, T_USE = 6, T_PICK = 7,
            T_FORGE = 8, T_LAUNCH = 9, T_TITAN = 10, T_OLD_GOD = 11;
        private const int HERO_SLOT = 15, NO_TGT = 31;

        private static int TypeOf(int a) => a & 15;
        private static int SrcOf(int a) => (a >> 4) & 31;
        private static int TargetOf(int a) => (a >> 9) & 31;
        private static int SubOf(int a) => (a >> 14) & 15;

        private static int Pack(int type, int src = 0, int tgt = NO_TGT, int sub = 0, int pos = 0) =>
            (type & 15) | ((src & 31) << 4) | ((tgt & 31) << 9) | ((sub & 15) << 14) | ((pos & 15) << 18);

        private static bool IsUnknownPlay(PlayerTask t)
        {
            if (t is PlayCardTask || t is TradeCardTask || t is PrepareCardTask || t is ForgeCardTask)
            {
                var src = t.Source;
                if (src == null || src is Unknown || src.Card == null || src.Card.Type == CardType.INVALID || string.IsNullOrEmpty(src.Card.Id))
                    return true;
            }
            return false;
        }

        internal static int List(Game g, List<PlayerTask> outTasks, int[] outKeys, int max)
        {
            outTasks.Clear();
            var me = g.CurrentPlayer;
            if (me.Choice == null || me.Choice.ChoiceType == ChoiceType.MULLIGAN)
            {
                if (g.Player1.Choice != null && g.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN) me = g.Player1;
                else if (g.Player2.Choice != null && g.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN) me = g.Player2;
            }

            var raw = LocalBot.FilterTargets(me.Options());
            if (raw.Count == 0) return 0;

            var candidates = new List<PlayerTask>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                var t = raw[i];
                if (IsUnknownPlay(t)) continue;
                candidates.Add(t);
            }
            if (candidates.Count == 0) return 0;

            bool doDedup = candidates.Count > 1;
            int n = 0;

            for (int i = 0; i < candidates.Count && n < max; i++)
            {
                if (candidates[i].PlayerTaskType == PlayerTaskType.END_TURN)
                {
                    outTasks.Add(candidates[i]);
                    outKeys[n++] = Pack(T_END);
                    break;
                }
            }

            bool boardHasAdjacent = false;
            if (doDedup)
            {
                for (int i = 0; i < me.BoardZone.SlotCount; i++)
                    if (Catalog.Of(me.BoardZone.GetSlot(i).Card).Adjacent) { boardHasAdjacent = true; break; }
            }

            bool[] dupHand = null;
            if (doDedup && me.HandZone.Count > 1)
            {
                int nh = me.HandZone.Count;
                for (int i = 0; i < nh; i++)
                {
                    var hi = me.HandZone[i];
                    if (hi is Unknown || hi.Card == null) continue;
                    var di = Catalog.Of(hi.Card);
                    if (di.Outcast) continue;
                    for (int j = 0; j < i; j++)
                    {
                        var hj = me.HandZone[j];
                        if (hj is Unknown || hj.Card != hi.Card) continue;
                        if (SameVisibleHandCard(hi, hj))
                        {
                            if (dupHand == null) dupHand = new bool[nh];
                            dupHand[i] = true;
                            break;
                        }
                    }
                }
            }

            Dictionary<long, int> bestPos = null;
            if (doDedup && !boardHasAdjacent)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!(candidates[i] is PlayCardTask play)) continue;
                    var info = Catalog.Of(play.Source.Card);
                    if ((info.Type != CardInfo.MINION && info.Type != CardInfo.LOCATION) || info.Adjacent) continue;
                    long sig = ((long)play.Source.Id << 24) | ((long)Math.Max(0, play.ChooseOne) << 20) | (uint)(play.ActionTarget?.Id ?? 0);
                    if (bestPos == null) bestPos = new Dictionary<long, int>();
                    if (!bestPos.TryGetValue(sig, out int prev) || play.ZonePosition > prev) bestPos[sig] = play.ZonePosition;
                }
            }

            HashSet<long> seenChoices = null;

            for (int i = 0; i < candidates.Count && n < max; i++)
            {
                var t = candidates[i];
                if (t.PlayerTaskType == PlayerTaskType.END_TURN) continue;

                if (doDedup && t is PlayCardTask play)
                {
                    int hIdx = Catalog.HandIndex(me.HandZone, play.Source);
                    if (dupHand != null && hIdx >= 0 && hIdx < dupHand.Length && dupHand[hIdx]) continue;
                    var info = Catalog.Of(play.Source.Card);
                    if (!boardHasAdjacent && (info.Type == CardInfo.MINION || info.Type == CardInfo.LOCATION) && !info.Adjacent && bestPos != null)
                    {
                        long sig = ((long)play.Source.Id << 24) | ((long)Math.Max(0, play.ChooseOne) << 20) | (uint)(play.ActionTarget?.Id ?? 0);
                        if (bestPos.TryGetValue(sig, out int wanted) && play.ZonePosition != wanted
                            && !(play.Source is Minion magnetic && MagneticTask.HostAt(magnetic, play.ZonePosition) != null)) continue;
                    }
                }
                else if (doDedup && (t is TradeCardTask || t is PrepareCardTask || t is ForgeCardTask))
                {
                    int hIdx = Catalog.HandIndex(me.HandZone, t.Source);
                    if (dupHand != null && hIdx >= 0 && hIdx < dupHand.Length && dupHand[hIdx]) continue;
                }
                else if (doDedup && t is ChooseTask ch && ch.Choices.Count == 1)
                {
                    if (g.IdEntityDic.TryGetValue(ch.Choices[0], out var ent) && !View.IsRealEntity(ent))
                    {
                        int giftId = ent[GameTag.DARK_GIFT_ENTITY];
                        int giftDbf = giftId > 0 && g.IdEntityDic.TryGetValue(giftId, out var gEnt) ? gEnt.Card.AssetId : 0;
                        long sig = ((long)ent.Card.AssetId << 32) | (uint)giftDbf;
                        if (seenChoices == null) seenChoices = new HashSet<long>();
                        if (!seenChoices.Add(sig)) continue;
                    }
                }

                outTasks.Add(t);
                outKeys[n++] = PackTask(t);
            }

            return n;
        }

        private static bool SameVisibleHandCard(IPlayable a, IPlayable b)
        {
            if (CostRules.EffectiveCost(a) != CostRules.EffectiveCost(b)) return false;
            if (a[GameTag.ATK] != b[GameTag.ATK] || a[GameTag.HEALTH] != b[GameTag.HEALTH]) return false;
            if (a[GameTag.DURABILITY] != b[GameTag.DURABILITY]) return false;
            if (Catalog.KeysOf(a) != Catalog.KeysOf(b)) return false;
            if (TemporaryRules.IsTemporary(a) != TemporaryRules.IsTemporary(b)) return false;
            if (a[GameTag.GHOSTLY] != b[GameTag.GHOSTLY]) return false;
            if (a[GameTag.PREPARED] != b[GameTag.PREPARED] || a[GameTag.PREPARING] != b[GameTag.PREPARING]) return false;
            if (a[GameTag.TAG_SCRIPT_DATA_NUM_1] != b[GameTag.TAG_SCRIPT_DATA_NUM_1]) return false;
            if (a[GameTag.TAG_SCRIPT_DATA_NUM_2] != b[GameTag.TAG_SCRIPT_DATA_NUM_2]) return false;
            if (CostRules.PaymentKind(a) != CostRules.PaymentKind(b)) return false;
            if (DarkGifts.GiftsOf(a).Count != DarkGifts.GiftsOf(b).Count) return false;
            var ea = a.AppliedEnchantments;
            var eb = b.AppliedEnchantments;
            int ca = ea?.Count ?? 0, cb = eb?.Count ?? 0;
            if (ca != cb) return false;
            for (int i = 0; i < ca; i++)
                if (ea[i].Card != eb[i].Card) return false;
            return true;
        }

        private static int PackTask(PlayerTask task)
        {
            var me = task.Controller;
            var op = me.Opponent;
            int tgt = PackTarget(me, op, task.ActionTarget);
            int sub = Math.Max(0, task.ChooseOne);
            switch (task.PlayerTaskType)
            {
                case PlayerTaskType.END_TURN:
                    return Pack(T_END);
                case PlayerTaskType.PLAY_CARD:
                {
                    var play = (PlayCardTask)task;
                    int src = Math.Max(0, Catalog.HandIndex(me.HandZone, play.Source));
                    int pos = Math.Max(0, Math.Min(15, play.ZonePosition));
                    return Pack(T_PLAY, src, tgt, sub, pos);
                }
                case PlayerTaskType.HERO_POWER:
                {
                    int isSecond = me.SecondaryHeroPower != null && task.Source == me.SecondaryHeroPower ? 1 : 0;
                    return Pack(T_POWER, isSecond, tgt, sub);
                }
                case PlayerTaskType.HERO_ATTACK:
                    return Pack(T_ATTACK, HERO_SLOT, tgt);
                case PlayerTaskType.MINION_ATTACK:
                {
                    int src = Math.Max(0, Catalog.SlotIndex(me.BoardZone, task.Source));
                    return Pack(T_ATTACK, src, tgt);
                }
                case PlayerTaskType.TRADE_CARD:
                    return Pack(T_TRADE, Math.Max(0, Catalog.HandIndex(me.HandZone, task.Source)));
                case PlayerTaskType.PREPARE_CARD:
                    return Pack(T_PREPARE, Math.Max(0, Catalog.HandIndex(me.HandZone, task.Source)));
                case PlayerTaskType.FORGE_CARD:
                    return Pack(T_FORGE, Math.Max(0, Catalog.HandIndex(me.HandZone, task.Source)));
                case PlayerTaskType.LAUNCH_STARSHIP:
                    return Pack(T_LAUNCH, task.Source != null ? Math.Max(0, Catalog.SlotIndex(me.BoardZone, task.Source)) : 0, tgt, sub);
                case PlayerTaskType.ACTIVATE_TITAN:
                    return Pack(T_TITAN, task.Source != null ? Math.Max(0, Catalog.SlotIndex(me.BoardZone, task.Source)) : 0, tgt, sub);
                case PlayerTaskType.ACTIVATE_OLD_GOD:
                    return Pack(T_OLD_GOD, task.Source != null ? Math.Max(0, Catalog.SlotIndex(me.BoardZone, task.Source)) : 0, tgt, sub);
                case PlayerTaskType.CHOOSE:
                {
                    var ch = (ChooseTask)task;
                    int idx = me.Choice != null && ch.Choices.Count > 0 ? Math.Max(0, me.Choice.Choices.IndexOf(ch.Choices[0])) : 0;
                    return Pack(T_PICK, idx);
                }
                default:
                {
                    int src = task.Source != null ? Math.Max(0, Catalog.SlotIndex(me.BoardZone, task.Source)) : 0;
                    return Pack(T_USE, src, tgt, sub);
                }
            }
        }

        private static int PackTarget(Controller me, Controller op, IEntity target)
        {
            if (target == null) return NO_TGT;
            if (target is Hero h) return h.Controller == me ? 7 : 15;
            if (target.Zone == me.BoardZone)
            {
                int idx = Catalog.SlotIndex(me.BoardZone, target);
                return idx >= 0 && idx < 7 ? idx : NO_TGT;
            }
            if (target.Zone == op.BoardZone)
            {
                int idx = Catalog.SlotIndex(op.BoardZone, target);
                return idx >= 0 && idx < 7 ? 8 + idx : NO_TGT;
            }
            if (target.Zone == me.HandZone)
            {
                int idx = Catalog.HandIndex(me.HandZone, target);
                return idx >= 0 && idx < 15 ? 16 + idx : NO_TGT;
            }
            return NO_TGT;
        }

        internal static PlayerTask ResolveKey(Game g, int key)
        {
            var me = g.Player1.Choice != null && g.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN ? g.Player1
                : g.Player2.Choice != null && g.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN ? g.Player2
                : g.CurrentPlayer;
            var options = LocalBot.FilterTargets(me.Options());
            int type = TypeOf(key), src = SrcOf(key), tgt = TargetOf(key), sub = SubOf(key);
            PlayerTask fallback = null;
            for (int i = 0; i < options.Count; i++)
            {
                var o = options[i];
                if (IsUnknownPlay(o)) continue;
                int ok = PackTask(o);
                if (ok == key) return o;
                if (type == T_PLAY && TypeOf(ok) == T_PLAY && SrcOf(ok) == src && TargetOf(ok) == tgt && SubOf(ok) == sub)
                    fallback = o;
            }
            return fallback;
        }
    }
}
