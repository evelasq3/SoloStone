namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Costs;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;
    using ClassicCardList = SoloStone.ClassicAi.ClassicCardList;
    using ClassicMulligan = SoloStone.ClassicAi.ClassicMulligan;
    using ClassicNet = SoloStone.ClassicAi.ClassicNet;
    using ClassicTable = SoloStone.ClassicAi.ClassicTable;
    using HeroPowers = SoloStone.ClassicAi.HeroPowers;
    using NeuralOpeningOffer = SoloStone.ClassicAi.NeuralOpeningOffer;

    internal sealed class ClassicEvaluator : Evaluator
    {
        private readonly ClassicNet net;
        private readonly ClassicMulligan mulligan;
        private readonly Table table = new Table();
        private readonly ClassicNet.Pad pad;

        internal ClassicEvaluator(ClassicNet net, ClassicMulligan mulligan)
        {
            this.net = net;
            this.mulligan = mulligan;
            pad = net.NewPad(table);
        }

        internal override float Value(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand)
        {
            table.Read(g, v, mem, oppSecrets, sampled, pubEnemyHand);
            return net.Value(pad);
        }
        internal override void Policy(Game g, List<PlayerTask> moves, int n, float[] to) => net.Policy(n, (k, d) => Table.Action(moves[k], d), to, pad);
        protected override float Value(Opening position) => throw new NotSupportedException("Classic has a network of its own for the opening hand.");

        internal override IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass)
        {
            var offered = view.Offered.Where(c => Row(c.CardId) != coin).ToArray();
            if (view.RemainingDeckIds == null || offered.Length > 4) return null;
            var offer = offered.Select(c => Row(c.CardId)).ToArray();
            var deck = view.RemainingDeckIds.Select(Row).Concat(offer).ToArray();
            if (deck.Contains((short)-1)) return null;
            int keep = mulligan.Keep(deck, offer, (byte)view.OpponentClass, view.HasCoin ? 1 : 0);
            return keep < 0 ? null : offered.Where((c, i) => (keep >> i & 1) != 0).Select(c => c.EntityId).ToList();
        }

        private static readonly Dictionary<string, short> rows = Rows();
        private static readonly short coin = Row("GAME_005");
        private static Dictionary<string, short> Rows()
        {
            var to = new Dictionary<string, short>(StringComparer.Ordinal);
            for (short i = 0; i < ClassicCardList.NetworkCards; i++)
            {
                string id = ClassicCardList.Ids[i];
                if (!to.ContainsKey(id)) to[id] = i;
                to[ClassicCardList.EngineId(id)] = i;
            }
            return to;
        }
        private static string Plain(string id) => id.StartsWith("VAN_", StringComparison.Ordinal) ? id.Substring(4) : id;
        private static short Row(string id) => id != null && rows.TryGetValue(id, out short row) ? row : (short)-1;
        private static short Row(IPlayable card) => card is Unknown || card?.Card == null ? (short)-1 : Row(card.Card.Id);

        private sealed class Table : ClassicTable
        {
            private readonly HashSet<int> counted = new HashSet<int>();

            internal void Read(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand)
            {
                Controller me = v == 0 ? g.Player1 : g.Player2, op = v == 0 ? g.Player2 : g.Player1;
                bool mine = g.CurrentPlayer == me;
                GlobalCount = SeenCount = DeckCount = 0;
                OwnMinions = Math.Min(7, me.BoardZone.Count);
                FoeMinions = Math.Min(7, op.BoardZone.Count);
                int ready = 0, threat = 0, taunts = 0;
                for (int side = 0; side < 2; side++)
                {
                    var x = side == 0 ? me : op;
                    for (int i = 0; i < (side == 0 ? OwnMinions : FoeMinions); i++)
                    {
                        var m = x.BoardZone[i];
                        int slot = side * 7 + i, attack = Math.Max(0, m.AttackDamage), swings = CombatRules.AttackLimit(m);
                        bool attacks = x == g.CurrentPlayer && m.CanAttack && (!m.IsExhausted || m.HasCharge && m.NumAttacksThisTurn == 0) && !m.IsFrozen && attack > 0;
                        ReadMinion(g, m, slot, side, v, attack, attacks);
                        if (attacks && side == 0) ready += attack * (swings - m.NumAttacksThisTurn);
                        if (side == 0) continue;
                        if (!m.IsFrozen && !(m.Card[GameTag.CANT_ATTACK] == 1 && !m.IsSilenced)) threat += attack * swings;
                        if (m.HasTaunt && !m.HasStealth) taunts += m.Health;
                    }
                }

                HandCount = Math.Min(Hands, me.HandZone.Count);
                for (int i = 0; i < HandCount; i++)
                {
                    var h = me.HandZone[i];
                    int cost = h is Unknown ? 0 : CostRules.EffectiveCost(h), row = Row(h);
                    Hand[i * HandWidth] = row >= 0 ? row : HandTable - 1;
                    Hand[i * HandWidth + 1] = Cards + Math.Min(12, cost);
                    Hand[i * HandWidth + 2] = Cards + 13 + (mine ? cost <= me.RemainingMana ? 1 : 0 : cost <= Math.Min(10, me.BaseMana + 1) ? 3 : 2);
                }
                for (int i = 0; i < me.DeckZone.Count && DeckCount < DeckMax; i++)
                    if (Row(me.DeckZone[i]) is short row && row >= 0) Deck[DeckCount++] = row;
                Array.Sort(Deck, 0, DeckCount);
                ReadShown(g, op, mem, sampled, pubEnemyHand);
                ReadNumbers(g, me, op, mine, sampled ? op.SecretZone.Count(z => z.Card.IsSecret) : oppSecrets, ready, threat, taunts);
            }

            private void ReadMinion(Game g, Minion m, int slot, int side, int v, int attack, bool attacks)
            {
                int at = slot * MinionWidth, n = 0, row = Row(m), treants = 0, spirits = 0;
                bool ownCorrupt = false, foeCorrupt = false, ownNightmare = false, foeNightmare = false, doomed = false, borrowed = false;
                if (m.AppliedEnchantments != null)
                    foreach (var e in m.AppliedEnchantments)
                    {
                        bool own = e.Controller == (v == 0 ? g.Player1 : g.Player2);
                        switch (Plain(e.Card.Id))
                        {
                            case "EX1_316e": doomed |= e.ActivatedTrigger != null; break;
                            case "EX1_334e": borrowed |= e.ActivatedTrigger != null; break;
                            case "CS2_063e": if (e.ActivatedTrigger == null) break; if (own) ownCorrupt = true; else foeCorrupt = true; break;
                            case "DREAM_05e": if (own) ownNightmare = true; else foeNightmare = true; break;
                            case "EX1_158e": treants++; break;
                            case "CS2_038e": spirits++; break;
                        }
                    }
                void T(bool on, int place) { if (on && n < MinionWidth) Minion[at + n++] = Cards + place; }
                Minion[at + n++] = m.IsSilenced || row < 0 ? Cards : row;
                T(true, 1 + Math.Min(15, attack));
                T(true, 17 + Math.Min(16, Math.Max(0, m.Health)));
                T(true, 34 + side);
                T(attacks, 36);
                T(m.Health < m.BaseHealth, 37);
                bool raised = false;
                foreach (var one in g.OneTurnEffects) raised |= one.entityId == m.Id && one.effect.Tag == GameTag.ATK && one.effect.Operator != SabberStoneCore.Enchants.EffectOperator.SUB && one.effect.Value > 0;
                T(raised, 38);
                T(m.HasTaunt, 39);
                T(m.HasDivineShield, 40);
                T(m.HasStealth, 41);
                T(m.HasCharge, 42);
                T(m.HasWindfury, 43);
                T(m.IsFrozen, 44);
                T(m.IsSilenced, 45);
                T(doomed, 47);
                T(borrowed, 48);
                T(ownNightmare || foeNightmare, 49);
                int spell = m[GameTag.SPELLPOWER] - (m.IsSilenced ? 0 : m.Card.SpellPower);
                T(ownCorrupt, 64);
                T(foeCorrupt, 65);
                T(treants > 0, 66 + Math.Min(1, treants - 1));
                T(spirits > 0, 68 + Math.Min(1, spirits - 1));
                T(m.IsImmune, 70);
                T(spell > 0, 71 + Math.Min(1, spell - 1));
                T(ownNightmare, 73);
                T(foeNightmare, 74);
                MinionCount[slot] = n;
            }

            private void ReadShown(Game g, Controller op, SeatMemory mem, bool sampled, HashSet<int> pubEnemyHand)
            {
                counted.Clear();
                void Show(int row) { if (row >= 0 && SeenCount < SeenMax) Seen[SeenCount++] = row; }
                foreach (var fact in g.HistoryFacts.Query.Events<HistoryCardFact>())
                {
                    if (!(fact is CardPlayedFact) && !(fact is CardDiscardedFact) || !fact.DefinitionKnown || fact.ControllerId != op.Id) continue;
                    if (fact.EntityId != 0 && !counted.Add(fact.EntityId)) continue;
                    var card = Cards_(fact.DbfId);
                    if (card.Type == CardType.HERO_POWER) continue;
                    if (fact is CardPlayedFact && View.NeverShown(g, card, fact.EntityId)) continue;
                    Show(Row(card.Id));
                }
                foreach (var e in op.GraveyardZone)
                {
                    if (e is Unknown || e.Card.IsSecret || counted.Contains(e.Id) || Row(e) is short row && !e.Card.Collectible && row != coin) continue;
                    if (e is Minion && e[GameTag.CREATOR] != 0) continue;
                    Show(Row(e));
                }
                for (int i = 0; i < op.HandZone.Count; i++)
                {
                    bool own = !sampled && mem != null && i == mem.Coin;
                    int row = own ? coin : View.IsPublicEnemyHand(op.HandZone[i], i, mem, sampled, pubEnemyHand) ? Row(op.HandZone[i]) : (short)-1;
                    if (row >= 0) Show(Cards + row);
                }
            }
            private static Card Cards_(int dbf) => SabberStoneCore.Model.Cards.FromAssetId(dbf);

            private static bool Has(Controller c, string id)
            {
                if (c.AppliedEnchantments != null) foreach (var e in c.AppliedEnchantments) if (Plain(e.Card.Id).StartsWith(id, StringComparison.Ordinal)) return true;
                return false;
            }

            private void ReadNumbers(Game g, Controller me, Controller op, bool mine, int secrets, int ready, int threat, int taunts)
            {
                Hero hero = me.Hero, other = op.Hero;
                Weapon weapon = hero.Weapon, blade = other.Weapon;
                int heroAttack = Math.Max(0, hero.AttackDamage), bladeAttack = blade == null ? 0 : Math.Max(0, blade.AttackDamage);
                bool swing = mine && hero.CanAttack && !hero.IsExhausted && !hero.IsFrozen && heroAttack > 0;
                int Deck_(int count) => count < 10 ? count : 9 + count / 5;
                if (swing) ready += heroAttack;
                threat += bladeAttack;
                offset = 0;
                Number(hero.Health, 31); Number(other.Health, 31); Number(hero.Armor, 16); Number(other.Armor, 16);
                Number(mine ? me.RemainingMana : 11, 12); Number(me.BaseMana, 11); Number(op.BaseMana, 11);
                Number(me.HandZone.Count, 11); Number(op.HandZone.Count, 11);
                Number(Deck_(me.DeckZone.Count), 16); Number(Deck_(op.DeckZone.Count), 16);
                Number((int)me.HeroClass, 16); Number((int)op.HeroClass, 16);
                Number(HeroPowers.Of(hero.HeroPower.Card.Id), 12); Number(HeroPowers.Of(other.HeroPower.Card.Id), 12);
                Number(weapon == null ? 0 : 1 + Math.Max(0, weapon.AttackDamage), 10); Number(weapon?.Durability ?? 0, 9);
                Number(blade == null ? 0 : 1 + bladeAttack, 10); Number(blade?.Durability ?? 0, 9);
                Number(hero.Health + hero.Armor - threat + 6, 32); Number(other.Health + other.Armor + taunts - ready + 4, 32);
                Number(ready, 20); Number(threat, 25); Number(secrets, 6); Number(me.OverloadOwed, 6); Number(g.Turn / 4, 12);
                Number(hero.Fatigue, 6); Number(other.Fatigue, 6);
                Truth(mine); Truth(mine && !hero.HeroPower.IsExhausted); Truth(mine && me.NumCardsPlayedThisTurn > 0);
                Truth(Has(me, "EX1_145o")); Truth(Has(me, "EX1_612o")); Truth(hero.IsFrozen); Truth(other.IsFrozen); Truth(swing);
                Truth(Has(me, "NEW1_036")); Truth(other.IsImmune); Truth(me.Choice != null && me.Choice.ChoiceType != ChoiceType.MULLIGAN);
                foreach (var z in me.SecretZone)
                    if (SecretPlace(Plain(z.Card.Id)) is int k && k >= 0 && GlobalCount < GlobalMax) Global[GlobalCount++] = offset + k;
                offset = 448;
                Number(me.GraveyardZone.Count(e => !(e is Unknown) && e[GameTag.HEADCRACK_COMBO] == 1), 4);
                Truth(mine && me.NumMinionsPlayedThisTurn > 0); Truth(Has(op, "NEW1_029t")); Truth(Has(me, "NEW1_029t"));
                Number(g.CurrentPlayer.NumMinionsPlayedThisTurn == 0 ? me.BoardZone.Count(m => Plain(m.Card.Id) == "EX1_076" && !m.IsSilenced) : 0, 3);
            }

            internal static void Action(PlayerTask task, int[] to)
            {
                var me = task.Controller;
                const int none = ActionTable - 1;
                to[0] = to[1] = to[2] = to[3] = none;
                to[4] = to[5] = 0;
                int Place(int row) => row >= 0 ? row : none;
                int Slot(IEntity e) => e.Controller == me ? 1 + Catalog.SlotIndex(me.BoardZone, e) : 8 + Catalog.SlotIndex(me.Opponent.BoardZone, e);
                var target = task.ActionTarget;
                switch (task)
                {
                    case PlayCardTask play:
                        to[0] = Place(Row(play.Source));
                        int at = Catalog.HandIndex(me.HandZone, play.Source);
                        if (at >= 0 && at < Hands) to[4] = 15 + at;
                        if (play.ChooseOne > 0) to[1] = Cards + play.ChooseOne;
                        else if (play.Source is Minion && me.BoardZone.Count > 0)
                            to[1] = Cards + (play.ZonePosition >= me.BoardZone.Count ? 26 : play.ZonePosition == 0 ? 27 : 28);
                        break;
                    case HeroPowerTask _:
                        int power = HeroPowers.Of(me.Hero.HeroPower.Card.Id);
                        if (power >= 0) to[0] = Cards + 3 + power;
                        break;
                    case ChooseTask choose:
                        if (choose.Choices.Count > 0 && me.Game.IdEntityDic.TryGetValue(choose.Choices[0], out var pick)) to[0] = Place(Row(pick));
                        to[1] = Cards + 15;
                        return;
                    case HeroAttackTask _:
                    case MinionAttackTask _:
                        var body = task.Source as Minion;
                        to[0] = Cards + (body == null ? 16 : 17);
                        if (body != null) to[4] = Slot(body);
                        int attack = body?.AttackDamage ?? me.Hero.AttackDamage;
                        if (target is Minion m)
                        {
                            bool kills = attack >= m.Health && !m.HasDivineShield;
                            bool dies = m.AttackDamage >= (body?.Health ?? me.Hero.Health + me.Hero.Armor) && body?.HasDivineShield != true;
                            to[3] = Cards + 18 + (kills ? 1 : 0) + (dies ? 2 : 0);
                        }
                        else if (target is Hero h) to[3] = Cards + (attack >= h.Health + h.Armor ? 23 : 22);
                        break;
                    default:
                        if (task.PlayerTaskType == PlayerTaskType.END_TURN) to[0] = Cards;
                        break;
                }
                if (target is Hero) to[2] = Cards + (target.Controller == me ? 24 : 25);
                else if (target != null) to[5] = Slot(target);
            }
        }
    }
}
