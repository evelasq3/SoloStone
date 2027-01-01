namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Config;
    using SabberStoneCore.Enchants;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Costs;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Model.Zones;

    internal sealed class CardInfo
    {
        internal const byte MINION = 0, SPELL = 1, WEAPON = 2, HERO = 3, POWER = 4, LOCATION = 5, ENCH = 6;
        internal const int Mine = 1, Foe = 2, Minions = 4, Heroes = 8, Must = 16, Optional = 32;

        internal Card Card;
        internal short Row;
        internal string Id = "", Text = "";
        internal byte Type, Cls, School, Pay;
        internal short Cost, Atk, Hp;
        internal int Races, Classes, Aim, Dormant;
        internal ulong Keys;
        internal byte SpellPower, Overload;
        internal bool Collectible, Never, Secret, Quest, ChooseOne, HasCry, HasRattle, HasCombo,
            Outcast, Tradeable, Prepare, Rewind, Colossal, Shatter, Legendary, EitherSide, Adjacent;
        internal bool Asks;
        internal bool? Counts;
        internal bool OffBoard, ByTier, Many, Numbered;
        internal bool? Plain;
        internal bool? Told;
        internal short Half1, Whole;
        internal short[] Branches = Array.Empty<short>();
    }

    // What training told the networks about single cards where their printed facts say otherwise (data/npc/card-traits.txt).
    internal static class Traits
    {
        private static readonly Lazy<Dictionary<string, bool>> told = new Lazy<Dictionary<string, bool>>(() =>
        {
            var all = new Dictionary<string, bool>(StringComparer.Ordinal);
            using (var reader = new System.IO.StreamReader(NetworkCatalog.Resource("card-traits.txt")))
                for (string line; (line = reader.ReadLine()) != null;)
                {
                    int at = line.IndexOf(' ');
                    if (at > 1 && line[0] != '#') all[line.Substring(0, at - 1) + line.Substring(at)] = line[at - 1] == '+';
                }
            return all;
        });
        internal static bool? Of(string trait, string id) => told.Value.TryGetValue(trait + " " + id, out bool yes) ? yes : (bool?)null;
    }

    internal static class Catalog
    {
        internal const ulong TAUNT = 1, DIVINE = 2, STEALTH = 4, CHARGE = 8, WINDFURY = 16, LIFESTEAL = 32, POISON = 64, ELUSIVE = 128,
            RUSH = 256, REBORN = 512,
            IMMUNE = 1024, FROZEN = 2048, SILENCED = 4096, DORMANT = 32768,
            CANTATTACK = 1 << 17, NOHERO = 1 << 18, MEGA = 1 << 19, UNTOUCHABLE = 1 << 20,
            FREEZES = 1 << 23, GIFTED = 1UL << 24, ATTACKIMMUNE = 1UL << 26;

        internal const int MURLOC = 14, DEMON = 15, MECH = 17, BEAST = 20, DRAGON = 24;
        internal const int FEL = 7;

        private static readonly Regex AdjacentPattern = new Regex(
            @"\b(adjacent|neighbor|neighbour|left-?most|right-?most|opposite|left of|right of|between)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal const int Capacity = (short.MaxValue - View.CountAt - 2 * 160 * 8) / 2;
        private static readonly object gate = new object();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, short> byId =
            new System.Collections.Concurrent.ConcurrentDictionary<string, short>(StringComparer.Ordinal);
        private static readonly CardInfo[] table = new CardInfo[Capacity];
        private static readonly List<Net> nets = new List<Net>();
        private static int used;

        internal static CardInfo[] Info => table;
        internal static int Used => used;
        internal static Card CoinCard { get; private set; }
        internal static readonly Card[] ClassPower = new Card[16];
        internal static readonly short[] ClassPowerRow = new short[16];

        private static int RaceBit(int race) => race switch { 43 => 28, 92 => 29, 38 => 30, _ => race };

        internal static Game Blank(GenerationFormat mode, NpcDeckEntry deck)
        {
            bool classic = mode == GenerationFormat.Classic;
            var hero = classic ? (CardClass)Enum.Parse(typeof(CardClass), deck.Class.Replace("_", ""), true) : CardClass.MAGE;
            List<Card> List() => classic ? deck.ExpandedCardIds().Select(Cards.FromId).ToList() : null;
            var g = new Game(new GameConfig
            {
                FormatType = mode == GenerationFormat.Wild ? FormatType.FT_WILD
                    : classic ? FormatType.FT_CLASSIC : FormatType.FT_STANDARD,
                PoolFormat = mode,
                Player1HeroClass = hero,
                Player2HeroClass = hero,
                Player1Deck = List(),
                Player2Deck = List(),
                FillDecks = !classic,
                History = false,
                SkipMulligan = true,
                Logging = false
            });
            g.StartGame();
            return g;
        }

        internal static void Add(Game blank, IEnumerable<Card> cards)
        {
            lock (gate)
            {
                if (used == 0)
                {
                    table[0] = new CardInfo { Id = "", Type = CardInfo.SPELL };
                    used = 1;
                    if (blank.IdEntityDic.TryGetValue(blank.OpeningCoinEntityId, out var coin)) CoinCard = coin.Card;
                }
                var ordered = new List<Card>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                void Consider(Card c)
                {
                    if (c == null || string.IsNullOrEmpty(c.Id) || c.Type == CardType.INVALID || byId.ContainsKey(c.Id) || !seen.Add(c.Id)) return;
                    ordered.Add(c);
                }
                void Named(string id) { if (!string.IsNullOrEmpty(id) && Cards.TryFromId(id, out var c)) Consider(c); }
                IEnumerable<IPlayable> Branches(Card c)
                {
                    try { return Entity.FromCard(blank.Player1, c, null, blank.Player1.SetasideZone)?.ChooseOnePlayables; }
                    catch (Exception error) when (!(error is OutOfMemoryException)) { return null; }
                }

                foreach (var c in cards.OrderBy(c => c?.Id, StringComparer.Ordinal)) Consider(c);
                Consider(CoinCard);
                foreach (var cls in Cards.HeroClasses)
                {
                    int ci = (int)cls;
                    if (ci <= 0 || ci >= 16) continue;
                    var power = Cards.HeroCard(cls) is Card hero ? Cards.FromAssetId(hero[GameTag.HERO_POWER]) : null;
                    if (power != null) { ClassPower[ci] = power; Consider(power); }
                }
                foreach (string module in DeckbuildingRules.ZilliaxFunctionalModules) Named(module);
                foreach (var gift in DarkGifts.Registry) { Named(gift.SpellId); Named(gift.EnchantmentId); }
                for (int i = 0; i < ordered.Count; i++)
                {
                    var c = ordered[i];
                    if (c.ColossalAppendageIds != null) foreach (string id in c.ColossalAppendageIds) Named(id);
                    if (c.Shatter != null) { Named(c.Shatter.ParentId); Named(c.Shatter.FirstHalfId); Named(c.Shatter.SecondHalfId); }
                    if (c.ChooseOne) foreach (var part in Branches(c) ?? Array.Empty<IPlayable>()) Consider(part.Card);
                }

                int first = used;
                foreach (var c in ordered)
                {
                    if (used >= Capacity) break;
                    short row = (short)used;
                    table[row] = Fill(row, c, blank);
                    byId[c.Id] = row;
                    used++;
                }
                for (int i = first; i < used; i++)
                {
                    var d = table[i];
                    var c = Cards.FromId(d.Id);
                    if (c.Shatter != null)
                    {
                        if (c.Shatter.ParentId == c.Id) d.Half1 = LookupRow(c.Shatter.FirstHalfId);
                        else d.Whole = LookupRow(c.Shatter.ParentId);
                    }
                    if (!d.ChooseOne) continue;
                    var parts = Branches(c)?.Select(q => LookupRow(q.Card?.Id)).ToArray();
                    if (parts != null && parts.Length > 0) d.Branches = parts;
                    else d.ChooseOne = false;
                }
                for (int ci = 1; ci < 16; ci++)
                    if (ClassPower[ci] != null) ClassPowerRow[ci] = LookupRow(ClassPower[ci].Id);
                foreach (var net in nets) for (int i = first; i < used; i++) net.BuildRow((short)i, table[i]);
            }
        }

        internal static void Serve(Net net)
        {
            lock (gate)
            {
                for (int i = 0; i < used; i++) net.BuildRow((short)i, table[i]);
                nets.Add(net);
            }
        }

        internal static short LookupRow(string id) =>
            !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out short row) ? row : (short)0;

        internal static short RowOf(Card card)
        {
            if (card == null || string.IsNullOrEmpty(card.Id) || card.Type == CardType.INVALID) return 0;
            // An assembled Zilliax carries the id of its portrait: each pair of modules is a card of its own.
            string id = card[GameTag.MODULAR_ENTITY_PART_2] == 0 || !DeckbuildingRules.IsZilliaxCard(card.Id) ? card.Id
                : card.Id + "+" + card[GameTag.MODULAR_ENTITY_PART_1] + "+" + card[GameTag.MODULAR_ENTITY_PART_2];
            if (byId.TryGetValue(id, out short existing)) return existing;
            lock (gate)
            {
                if (byId.TryGetValue(id, out existing)) return existing;
                if (used >= Capacity) return 0;
                short row = (short)used;
                table[row] = Fill(row, card, null);
                foreach (var net in nets) net.BuildRow(row, table[row]);
                used++;
                byId[id] = row;
                return row;
            }
        }

        internal static CardInfo Of(Card card) => table[RowOf(card)];
        internal static CardInfo At(short row) => row >= 0 && row < used ? table[row] : table[0];

        internal static int HandIndex(HandZone hand, IEntity card)
        {
            if (hand == null || card == null) return -1;
            for (int i = 0; i < hand.Count; i++) if (hand[i].Id == card.Id) return i;
            return -1;
        }

        internal static int SlotIndex(BoardZone board, IEntity slot)
        {
            if (board == null || slot == null) return -1;
            for (int i = 0; i < board.SlotCount; i++) if (board.GetSlot(i).Id == slot.Id) return i;
            return -1;
        }

        internal static ulong KeysOf(IPlayable m)
        {
            ulong f = 0;
            void K(GameTag t, ulong k) { if (m[t] > 0) f |= k; }
            K(GameTag.TAUNT, TAUNT);
            K(GameTag.DIVINE_SHIELD, DIVINE);
            K(GameTag.STEALTH, STEALTH);
            K(GameTag.CHARGE, CHARGE);
            K(GameTag.WINDFURY, WINDFURY);
            K(GameTag.LIFESTEAL, LIFESTEAL);
            K(GameTag.POISONOUS, POISON);
            K(GameTag.RUSH, RUSH);
            K(GameTag.REBORN, REBORN);
            K(GameTag.CANT_ATTACK, CANTATTACK);
            K(GameTag.FREEZE, FREEZES);
            if (m[GameTag.MEGA_WINDFURY] > 0 || m[GameTag.WINDFURY] == 3) f |= MEGA;
            return f;
        }

        internal static ulong KeysOfCard(Card c)
        {
            ulong f = 0;
            void K(GameTag t, ulong k) { if (c[t] > 0) f |= k; }
            K(GameTag.TAUNT, TAUNT);
            K(GameTag.DIVINE_SHIELD, DIVINE);
            K(GameTag.STEALTH, STEALTH);
            K(GameTag.CHARGE, CHARGE);
            K(GameTag.WINDFURY, WINDFURY);
            K(GameTag.LIFESTEAL, LIFESTEAL);
            K(GameTag.POISONOUS, POISON);
            K(GameTag.RUSH, RUSH);
            K(GameTag.REBORN, REBORN);
            K(GameTag.CANT_ATTACK, CANTATTACK);
            K(GameTag.FREEZE, FREEZES);
            if (c[GameTag.MEGA_WINDFURY] > 0 || c[GameTag.WINDFURY] == 3) f |= MEGA;
            if (c.Type == CardType.MINION && c.CantBeTargetedBySpells) f |= ELUSIVE;
            return f;
        }

        private static CardInfo Fill(short row, Card c, Game blank)
        {
            var d = new CardInfo
            {
                Card = c,
                Row = row,
                Id = c.Id,
                Text = (c.Text ?? "").Replace("\n", " "),
                Collectible = c.Collectible,
                Asks = Traits.Of("asks", c.Id) ?? (c.Text ?? "").Contains("Discover"),
                Counts = Traits.Of("counts", c.Id),
                OffBoard = Traits.Of("board", c.Id) == false,
                Many = Traits.Of("many", c.Id) == true,
                Plain = Traits.Of("plain", c.Id),
                Numbered = c[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0 || (c.Text ?? "").Contains("@") || (c.Text ?? "").Contains("{0}"),
                ByTier = Traits.Of("tier", c.Id) == true,
                Told = Traits.Of("told", c.Id),
                Type = c.Type switch
                {
                    CardType.MINION => CardInfo.MINION,
                    CardType.WEAPON => CardInfo.WEAPON,
                    CardType.HERO => CardInfo.HERO,
                    CardType.HERO_POWER => CardInfo.POWER,
                    CardType.LOCATION => CardInfo.LOCATION,
                    CardType.ENCHANTMENT => CardInfo.ENCH,
                    _ => CardInfo.SPELL
                },
                Cls = (byte)Math.Max(0, (int)c.Class),
                Cost = (short)c.Cost,
                Atk = (short)c.ATK,
                School = (byte)c[GameTag.SPELL_SCHOOL],
                SpellPower = (byte)Math.Max(0, c[GameTag.SPELLPOWER]),
                Overload = (byte)Math.Max(0, c[GameTag.OVERLOAD]),
                Legendary = c[GameTag.ELITE] == 1,
                Never = GenerationBans.AlwaysBanned(c),
                Keys = KeysOfCard(c),
                Secret = c.IsSecret,
                Quest = c[GameTag.QUEST] == 1 || c[SabberStoneCore.Actions.QuestRules.QuestlineTag] == 1,
                ChooseOne = c.ChooseOne,
                Tradeable = c[GameTag.TRADEABLE] == 1,
                Outcast = c[GameTag.OUTCAST] == 1,
                HasCry = c[GameTag.BATTLECRY] > 0,
                HasRattle = c[GameTag.DEATHRATTLE] > 0,
                HasCombo = c[GameTag.COMBO] > 0,
                Prepare = c[GameTag.PREPARE] > 0,
                Rewind = c[GameTag.REWIND] > 0,
                Colossal = c.ColossalAppendageIds != null && c.ColossalAppendageIds.Count > 0,
                Shatter = c.Shatter != null && c.Shatter.ParentId == c.Id,
            };
            d.Hp = (short)(d.Type == CardInfo.WEAPON ? c[GameTag.DURABILITY]
                : d.Type == CardInfo.LOCATION ? Math.Max(c.Health, c[GameTag.DURABILITY]) : c.Health);
            d.Classes = 1 << d.Cls;
            int mask = c[GameTag.MULTIPLE_CLASSES];
            for (int k = 1; k <= 14; k++) if ((mask >> k - 1 & 1) != 0) d.Classes |= 1 << k;

            foreach (var race in new[] { Race.UNDEAD, Race.MURLOC, Race.DEMON, Race.MECHANICAL, Race.ELEMENTAL, Race.BEAST, Race.TOTEM,
                Race.PIRATE, Race.DRAGON, Race.QUILBOAR, Race.NAGA, Race.DRAENEI })
                if (d.Type != CardInfo.SPELL && c.IsRace(race)) d.Races |= 1 << RaceBit((int)race);

            if (c.Dormant != null) d.Dormant = c.Dormant.Turns == 0 ? 0 : c.Dormant.Turns ?? -1;
            if (EitherSideRules.Supports(c)) { d.EitherSide = true; d.ChooseOne = false; }

            var t = c.TargetingType;
            int a = 0;
            if (t != TargetingType.None && t != 0)
            {
                a = (int)t == 16 ? CardInfo.Mine | CardInfo.Foe | CardInfo.Minions
                    : ((t & TargetingType.Friendly) != 0 ? CardInfo.Mine : 0)
                    | ((t & TargetingType.Enemy) != 0 ? CardInfo.Foe : 0)
                    | ((t & TargetingType.Minion) != 0 ? CardInfo.Minions : 0)
                    | ((t & TargetingType.Hero) != 0 ? CardInfo.Heroes : 0);
                a |= c.MustHaveTargetToPlay ? CardInfo.Must : CardInfo.Optional;
            }
            if (c.Power?.LocationActivation != null)
                a = c.Power.LocationActivation.Target switch
                {
                    LocationTargetKind.Minion => CardInfo.Mine | CardInfo.Foe | CardInfo.Minions | CardInfo.Must,
                    LocationTargetKind.Character => CardInfo.Mine | CardInfo.Foe | CardInfo.Minions | CardInfo.Heroes | CardInfo.Must,
                    _ => 0
                };
            d.Aim = a;

            if (blank != null && d.Type <= CardInfo.LOCATION && d.Type != CardInfo.POWER)
            {
                try
                {
                    if (Entity.FromCard(blank.Player1, c, null, blank.Player1.SetasideZone) is Playable q)
                        d.Pay = CostRules.PaymentKind(q) switch
                        {
                            CostPaymentKind.Health => (byte)1,
                            CostPaymentKind.Armor => (byte)2,
                            CostPaymentKind.Corpses => (byte)3,
                            _ => (byte)0
                        };
                }
                catch (Exception) { }
            }

            if ((d.Type == CardInfo.MINION || d.Type == CardInfo.LOCATION) && d.Text.Length > 0)
                d.Adjacent = AdjacentPattern.IsMatch(d.Text);

            return d;
        }
    }
}
