namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Enchants;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;

    /// What can happen. A card listens with On(...); Evt says who and what.
    internal enum Ev : byte
    {
        TurnStart, TurnEnd,          // side: whose turn
        Attack, AfterAttack,         // who attacks, other: the defender; n (after): damage dealt to the defender
        Damage,                      // who (of side) was hurt for n; src/srcCard of player `other` did it
        Dealt,                       // who dealt n damage to other
        Heal,                        // who was healed for n
        Shield,                      // who lost Divine Shield
        Death,                       // who (card) of side died; its last state is in s.corpse
        Summon, AfterSummon,         // who entered the board of side
        PlayCard, AfterPlay,         // side played card (who: the minion's id for a minion); n: mana paid
        PlayMinion, AfterMinion,     // a minion played from hand
        Cast, AfterCast,             // side cast the spell card; other: its target or 0
        Discard, Draw, HandAdd,      // who: the hand card's id; HandAdd: any card entering a hand, drawn or made
        Equip, Armor, Shuffle, Overload, // n: amount
        Power,                       // side used its Hero Power; other: target
        Gift, Prepared, Shatter,     // who: the hand card or minion
        Location,                    // who: a location was used by side, other: target
        Corpses,                     // side spent n Corpses
        Herald, Imbue, LastMana, Discover,
        Spend,                       // side paid n mana (cards, Hero Power, Trade, Prepare)
        Healing,                     // side is about to heal who (at full Health, too): before anything is restored
        Gain,                        // who (a minion) gained n Attack and other Health for good

        Count
    }

    internal struct Evt { public Ev ev; public int side, who, n, other, src; public short card, srcCard; }

    /// Where the text that is running lives.
    internal enum Host : byte { None, Min, Ench, Weapon, WeaponEnch, Fx, Hand, HandEnch, Power, Deck, Hero }

    /// Everything a running effect knows about itself.
    internal struct Ctx
    {
        public int side;        // its controller
        public int id;          // the source entity: minion, weapon, effect or played card. A hero is s.Hero(side)
        public short card;      // whose text runs (an enchantment's own card for gained effects)
        public int target;      // chosen target id, or 0
        public int pos;         // board slot of the source (kept after it died)
        public int stage;       // which question of a card is being answered
        public int n, m;        // free use: values carried to a later stage; for a Deathrattle/ench: its data
        public int sub;         // Choose One branch 1/2, or Titan ability number
        public byte index;      // which enchantment slot (Host.Ench)
        public Host host;
        public bool auto;       // no player can answer: questions are answered at random
        public bool outcast, combo, dead;
        public int paid;        // mana paid for the card
        public Held held;       // the hand card as it was when played (buffs, data, enchantments)
    }

    internal delegate void Do(Sim s, Ctx x);
    internal delegate void Hook(Sim s, Ctx x, Evt e);
    internal delegate void Picked(Sim s, Ctx x, int i);
    internal delegate bool Test(Sim s, int side);
    internal delegate bool Aimable(Sim s, int side, int id);
    /// A hand card's own cost change: returns what is added (usually negative).
    internal delegate int CostSelf(Sim s, int side, ref Held h);
    /// What a source in play does to the cost of a hand card of `side`: returns the new cost.
    internal delegate int CostAura(Sim s, Ctx x, int side, ref Held h, int cost);
    internal delegate void AuraDo(Sim s, Ctx x);

    /// One card: its printed facts, read from the engine's card list, and its behaviour, filled in by the files in Cards/.
    internal sealed class Def
    {
        internal const byte MINION = 0, SPELL = 1, WEAPON = 2, HERO = 3, POWER = 4, LOCATION = 5, ENCH = 6;
        internal const int Mine = 1, Foe = 2, Minions = 4, Heroes = 8, Must = 16, Optional = 32, Locations = 64;

        internal short id;
        internal string Id, Name = "", Text = "";
        internal bool Elite;
        internal byte Type, Cls, School, Rarity;
        internal short Cost, Atk, Hp;
        internal int Races, Num1, Num2;
        internal ulong Keys;
        internal byte SpellPower, Overload;
        internal byte Rewinds;
        internal bool Standard, Collectible, Secret, Quest, ChooseOne, Tradeable, Outcast, HasCry, HasRattle, HasCombo, Sigil,
            Prepare, EitherSide;
        internal string Set = "";
        internal bool Never;
        internal byte Group; // never made at random; only for decks built around it
        internal int Classes;               // bit per class
        internal short[] Limbs;             // Colossal
        internal int Dormant;               // turns asleep when it enters play (-1: until something wakes it)
        internal short Half1, Half2, Whole; // Shatter

        // Targets
        internal int Aim;
        internal Aimable AimIf;
        internal Test AimWhen;
        internal readonly List<(PlayReq, int)> Reqs = new List<(PlayReq, int)>();
        internal Test Playable;             // beyond mana, room and targets
        internal bool Adjacent;             // where it is placed matters
        internal bool Discovers;            // for reference: asks a question

        // Behaviour
        internal Do Cry, Cast, Rattle, Combo, Use, Enter, Drawn, Wake, Start, Equipped, Expire;
        internal Picked Pick;
        internal readonly Hook[] on = new Hook[(int)Ev.Count], inHand = new Hook[(int)Ev.Count], inDeck = new Hook[(int)Ev.Count];
        internal ulong onMask, handMask, deckMask;
        internal AuraDo Aura;
        internal CostAura Costs;
        internal CostSelf Self;
        internal Func<Sim, Ctx, int, int> Power_;
        internal bool Written;              // someone has written (or confirmed) its behaviour
        internal bool Live;                 // as an enchantment or player effect: does something the core must keep
        internal byte Pay;                  // 0 mana, 1 health, 2 armor, 3 corpses, 4 the enemy's health
        internal Func<SabberStoneCore.Model.Entities.IEntity, int> Data, Data2;  // how the bridge reads d and d2 from the engine
        // timed effects: 1 ticks at the owner's turn end, 2 owner's turn start, 3 enemy's turn end, 4 owner's turn start before anything else (objectives)
        internal byte Clock;
        internal int Turns;                 // and how many ticks it starts with
        internal bool ActiveAlways;         // triggers even while silenced or dormant (engine enchantments)
        internal bool Brief;                // an effect on the player that ends with the turn
        internal bool Legendary;            // has the legendary dragon frame, tokens too
        internal bool ReadByCard;            // an enchantment the bridge leaves to the card file (Bridge.Extra)
        internal bool DeckToo;
        internal Do Lost;
        internal Func<Held, Def> HandAim;     // a hand card that takes the target rules of another card (by its d or d2)
        internal bool Secretive;             // its number is a choice made in secret: not shown to the other side
        internal Do TurnDraw;                // an effect on the player: what happens in place of the turn's draw while the deck has cards
        internal Func<Sim, int, short, short> TurnsInto;     // (its owner, what it would become) -> what it becomes instead
        internal bool NoTurnDraw;            // while it is on the board its owner does not draw at the start of the turn
        // for a location whose parts differ from copy to copy (by its d): whose target rules hold, and is a free slot needed
        internal Func<int, Def> AimOf;
        internal Func<int, bool> RoomOf;
        internal bool Opening;               // always offered in the mulligan, as every Quest is
        internal bool NeverOpening, Vanishes;   // cannot be dealt in the opening hand; and leaves the deck as the game starts
        internal bool RoomFirst;            // a location that needs a free slot: on its last charge its own

        // ---- how the card files describe a card ------------------------------------------------------------------------
        /// Battlecry (runs twice under a doubling effect).
        internal Def OnPlay(Do f) { Cry = f; return Done(); }
        /// What the spell does.
        internal Def OnCast(Do f) { Cast = f; return Done(); }
        /// Deathrattle; x.pos is where it died.
        internal Def OnDeath(Do f) { Rattle = f; HasRattle = true; return Done(); }
        /// Combo text that replaces the Battlecry or spell text when another card was played first.
        internal Def OnCombo(Do f) { Combo = f; return Done(); }
        /// Using a location, a Hero Power or a Titan ability (x.sub).
        internal Def OnUse(Do f) { Use = f; return Done(); }
        /// Whenever it enters the board or the effect starts, played or summoned.
        internal Def OnEnter(Do f) { Enter = f; return Done(); }
        internal Def OnWake(Do f) { Wake = f; return Done(); }
        internal Def OnEquip(Do f) { Equipped = f; return Done(); }
        internal Def OnDrawn(Do f) { Drawn = f; return Done(); }
        internal Def OnStart(Do f) { Start = f; return Done(); }
        /// When a timed effect runs out.
        internal Def OnExpire(Do f) { Expire = f; Live = true; return Done(); }
        /// The answer to a question asked with s.Ask / s.Discover; x.stage tells which.
        internal Def OnPick(Picked f) { Pick = f; Discovers = true; return Done(); }
        /// A trigger while in play (minion, weapon, secret, quest, player effect, enchantment on a minion, Hero Power).
        internal Def On(Ev e, Hook f) { on[(int)e] = f; onMask |= 1UL << (int)e; Live = true; return Done(); }
        internal Def InHand(Ev e, Hook f) { inHand[(int)e] = f; handMask |= 1UL << (int)e; Live = true; return Done(); }
        internal Def InDeck(Ev e, Hook f) { inDeck[(int)e] = f; deckMask |= 1UL << (int)e; Live = true; return Done(); }
        /// A continuous effect on the board; may only call s.Give(id, atk, hp, flags) and set s.p[..].aura* fields.
        internal Def WithAura(AuraDo f) { Aura = f; Live = true; return Done(); }
        internal Def WithCosts(CostAura f) { Costs = f; Live = true; return Done(); }
        internal Def WithCost(CostSelf f) { Self = f; return Done(); }
        /// Extra Spell Damage while in play.
        internal Def WithSpellPower(Func<Sim, Ctx, int, int> f) { Power_ = f; Live = true; return Done(); }
        internal Def Aims(int aim, Aimable when = null) { Aim = aim; if (when != null) AimIf = when; return this; }
        /// The target is asked for only while this holds (otherwise the card is played without one).
        internal Def AimsWhen(Test when) { AimWhen = when; return this; }
        internal Def If(Test playable) { Playable = playable; return this; }
        /// This location needs a free slot; with its last charge it leaves before its effect.
        internal Def NeedsRoom() { RoomFirst = true; return this; }
        internal Def Beside() { Adjacent = true; return this; }
        internal Def Pays(byte kind) { Pay = kind; return this; }
        internal Def Reads(Func<SabberStoneCore.Model.Entities.IEntity, int> d, Func<SabberStoneCore.Model.Entities.IEntity, int> d2 = null)
        {
            Data = d;
            Data2 = d2;
            Live = true;
            return this;
        }
        internal Def Lasts(int turns, byte clock = 1) { Turns = turns; Clock = clock; Live = true; return Done(); }
        /// An effect on the player that is gone when the turn ends.
        internal Def ThisTurn() { Brief = true; Live = true; return Done(); }
        /// WithCosts of an effect on the player that also changes cards in the deck.
        internal Def InDeckToo() { DeckToo = true; return this; }
        /// An enchantment on a minion that does something when Silence takes it away.
        internal Def OnLost(Do f) { Lost = f; Live = true; return Done(); }
        internal Def Keep() { Live = true; return Done(); }
        internal Def Colossal(params short[] limbs) { Limbs = limbs; return Done(); }
        internal Def Sleeps(int turns) { Dormant = turns; return Done(); }
        /// The simulator plays this card by its rules. Enchantments without rules only show their numbers.
        internal bool Known => Written || Type == ENCH;
        internal bool Spent;                // no rules written, but its text does nothing any more once it lies on the board
        internal Def Done() { Written = true; return this; }
        internal bool Is(int race) => (Races >> RaceBit(race) & 1) != 0;
        internal static int RaceBit(int race) => race switch { 43 => 28, 92 => 29, 38 => 30, _ => race };
        public override string ToString() => Name + " (" + Id + ")";
    }

    /// The card table.
    internal static class Db
    {
        // Keywords and states of a minion (or a weapon, or a hero).
        internal const ulong TAUNT = 1, DIVINE = 2, STEALTH = 4, CHARGE = 8, WINDFURY = 16, LIFESTEAL = 32, POISON = 64, ELUSIVE = 128,
            RUSH = 256, REBORN = 512,
            IMMUNE = 1024, FROZEN = 2048, SILENCED = 4096, SICK = 8192, DEAD = 16384, DORMANT = 32768, LOCATION = 65536,
            CANTATTACK = 1 << 17, NOHERO = 1 << 18,
            // PASTTAUNT, on a player: friendly attacks ignore Taunt
            MEGA = 1 << 19, UNTOUCHABLE = 1 << 20, WASREBORN = 1 << 21, USED = 1 << 22, FREEZES = 1 << 23, GIFTED = 1 << 24,
            KEEPIMMUNE = 1 << 25, ATTACKIMMUNE = 1 << 26, NOTARGET = 1 << 27, PASTTAUNT = 1 << 28, ONLYSPELLS = 1 << 29,
            ONLYMINIONS = 1 << 30,
            KEYS = TAUNT | DIVINE | STEALTH | CHARGE | WINDFURY | LIFESTEAL | POISON | ELUSIVE | RUSH | REBORN | MEGA | FREEZES
            | CANTATTACK | NOHERO | IMMUNE | ATTACKIMMUNE | NOTARGET;
        internal const int UNDEAD = 11, MURLOC = 14, DEMON = 15, MECH = 17, ELEMENTAL = 18, BEAST = 20, TOTEM = 21, PIRATE = 23,
            DRAGON = 24, ALL = 26, QUILBOAR = 43, NAGA = 92, DRAENEI = 2;
        internal const int ARCANE = 1, FIRE = 2, FROST = 3, NATURE = 4, HOLY = 5, SHADOW = 6, FEL = 7;
        internal const int DEATHKNIGHT = 1, DRUID = 2, HUNTER = 3, MAGE = 4, PALADIN = 5, PRIEST = 6, ROGUE = 7, SHAMAN = 8, WARLOCK = 9,
            WARRIOR = 10, NEUTRAL = 12, DEMONHUNTER = 14;

        internal static Def[] D;
        internal static int N, Known;
        private static readonly Dictionary<string, short> index = new Dictionary<string, short>(StringComparer.Ordinal);
        internal static readonly List<(Ev, Hook)> Rules = new List<(Ev, Hook)>();
        internal static ulong RuleMask;
        internal static short Of(string id) => id != null && index.TryGetValue(id, out short i) ? i : (short)0;
        internal static short Of(Card card) => card == null ? (short)0 : Of(card.Id);
        private static readonly Lazy<bool> ready = new Lazy<bool>(Load);
        internal static void Init() { _ = ready.Value; }
        /// The first n of a list.
        internal static T[] First<T>(T[] from, int n) { var to = new T[n]; Array.Copy(from, to, n); return to; }

        private static bool Load()
        {
            var era = SoloStone_Cards();
            var list = new List<Def> { new Def() };
            void Add(string id)
            {
                if (id == null || index.ContainsKey(id)) return;
                var c = Cards.FromId(id);
                if (c == null) return;
                var d = new Def { id = (short)list.Count, Id = id };
                index[id] = d.id;
                list.Add(d);
            }
            foreach (string id in C.Ids) if (id != null)
            {
                int want = list.Count;
                Add(id);
                if (list.Count == want) list.Add(new Def { id = (short)want, Id = id, Name = "?" + id });
            }
            foreach (string id in era.OrderBy(i => i, StringComparer.Ordinal)) Add(id);
            Known = list.Count;
            foreach (var c in Cards.All.OrderBy(c => c.Id, StringComparer.Ordinal)) if (list.Count < 32000) Add(c.Id);
            D = list.ToArray();
            N = D.Length;
            for (int i = 1; i < N; i++)
            {
                var c = Cards.FromId(D[i].Id);
                if (c != null) Fill(D[i], c);
                D[i].Standard = era.Contains(D[i].Id);
            }
            Facts.Adjust();
            Library.Register();
            for (int i = 1; i < N; i++)
            {
                var d = D[i];
                if (!d.Written && Plain(d)) d.Written = true;
                if (!d.Written) d.Spent = Done(d);
                if (d.Type == Def.ENCH && d.Written) d.Live = true;
            }
            D[0].Type = Def.SPELL;
            D[0].Name = "?";
            return true;
        }
        /// A started game with nothing special about it, to ask the engine's pools.
        internal static Game Blank()
        {
            var g = new Game(new SabberStoneCore.Config.GameConfig { FormatType = FormatType.FT_STANDARD,
            PoolFormat = SabberStoneCore.Config.GenerationFormat.Standard, Player1HeroClass = CardClass.MAGE,
            Player2HeroClass = CardClass.MAGE, FillDecks = true, History = false, SkipMulligan = true, Logging = false });
            g.StartGame();
            return g;
        }
        private static HashSet<string> SoloStone_Cards()
        {
            var game = Blank();
            return OfflineCardPools.Candidates(game, CardClass.MAGE, new OfflinePoolFilter(), 0, PoolDestination.Hand)
                .Concat(Meta.Decks().SelectMany(d => d.ExpandedCardIds()).Select(Cards.FromId)).Select(c => c.Id)
                .ToHashSet(StringComparer.Ordinal);
        }

        /// Battlecry, Combo, Start of Game and a cost of its own are over when a minion lies on the board, unless the text goes on.
        private static bool Done(Def d)
        {
            // its owner's hand changes back at the end of the turn it was played
            if (d.Type != Def.MINION) return false;
            if (d.Id == "TIME_706") return true;
            var text = System.Text.RegularExpressions.Regex.Replace(d.Text, "<[^>]*>|\\[x\\]", "").Replace("_", " ");
            text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(text,
                "(?i)deathrattle:|at the (start|end)|whenever|\\bafter |rest of the game|frenzy:|spellburst|inspire:|overkill:|honorable kill|\\bcorrupt|while |until |dormant")) return false;
            text = System.Text.RegularExpressions.Regex.Replace(text,
                "(?i)\\b(colossal \\+\\d+|magnetic|taunt|divine shield|stealth|charge|rush|windfury|lifesteal|poisonous|elusive|reborn|spell damage \\+\\d+|tradeable|overload: \\(\\d+\\))|^[,. ]+", "").TrimStart(',', '.', ' ');
            return text.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(text,
                "^(Battlecry:|Combo:|Start of Game:|Costs \\(\\d+\\) (less|more)[^.]*\\.?$)");
        }

        private static bool Plain(Def d)
        {
            if (d.Type != Def.MINION && d.Type != Def.WEAPON) return false;
            var text = System.Text.RegularExpressions.Regex.Replace(d.Text, "<[^>]*>|\\[x\\]", "").Trim();
            text = System.Text.RegularExpressions.Regex.Replace(text,
                "(?i)\\b(taunt|divine shield|stealth|charge|rush|windfury|lifesteal|poisonous|elusive|reborn|spell damage \\+\\d+|tradeable|overload: \\(\\d+\\))\\b|[,.\\s]", "");
            return text.Length == 0;
        }

        private static void Fill(Def d, Card c)
        {
            d.Name = c.Name ?? c.Id;
            d.Text = (c.Text ?? "").Replace("\n", " ");
            d.Collectible = c.Collectible;
            d.Type = c.Type switch { CardType.MINION => Def.MINION, CardType.WEAPON => Def.WEAPON, CardType.HERO => Def.HERO,
                CardType.HERO_POWER => Def.POWER, CardType.LOCATION => Def.LOCATION, CardType.ENCHANTMENT => Def.ENCH, _ => Def.SPELL };
            d.Cls = (byte)Math.Max(0, (int)c.Class);
            d.Classes = 1 << d.Cls;
            { int mask = c[GameTag.MULTIPLE_CLASSES]; for (int k = 1; k <= 14; k++) if ((mask >> k - 1 & 1) != 0) d.Classes |= 1 << k; }
            d.Cost = (short)c.Cost;
            d.Atk = (short)c.ATK;
            d.Hp = (short)(d.Type == Def.WEAPON ? c[GameTag.DURABILITY] : d.Type == Def.LOCATION
                    ? Math.Max(c.Health, c[GameTag.DURABILITY]) : c.Health);
            d.School = (byte)c[GameTag.SPELL_SCHOOL];
            d.Rarity = (byte)Math.Max(0, (int)c.Rarity);
            d.Elite = c[GameTag.ELITE] == 1;
            d.SpellPower = (byte)Math.Max(0, c[GameTag.SPELLPOWER]);
            d.Overload = (byte)Math.Max(0, c[GameTag.OVERLOAD]);
            d.Num1 = c[GameTag.TAG_SCRIPT_DATA_NUM_1];
            d.Num2 = c[GameTag.TAG_SCRIPT_DATA_NUM_2];
            d.Set = c.Set.ToString();
            d.Legendary = c[GameTag.ELITE] == 1;
            d.Never = GenerationBans.AlwaysBanned(c);
            d.Group = (byte)GenerationBans.Group(c);
            foreach (var race in new[] { Race.UNDEAD, Race.MURLOC, Race.DEMON, Race.MECHANICAL, Race.ELEMENTAL, Race.BEAST, Race.TOTEM,
                Race.PIRATE, Race.DRAGON, Race.QUILBOAR, Race.NAGA, Race.DRAENEI })
                if (d.Type != Def.SPELL && c.IsRace(race)) d.Races |= 1 << Def.RaceBit((int)race);
            ulong k_ = 0;
            void K(GameTag t, ulong f) { if (c[t] > 0) k_ |= f; }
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
            if (c[GameTag.MEGA_WINDFURY] > 0 || c[GameTag.WINDFURY] == 3) k_ |= MEGA;
            if (d.Type == Def.MINION && c.CantBeTargetedBySpells) k_ |= ELUSIVE;
            d.Keys = k_;
            d.Secret = c.IsSecret;
            d.Quest = c[GameTag.QUEST] == 1;
            d.ChooseOne = c.ChooseOne;
            d.Tradeable = c[GameTag.TRADEABLE] == 1;
            d.Outcast = c[GameTag.OUTCAST] == 1;
            d.HasCry = c[GameTag.BATTLECRY] > 0;
            d.HasRattle = c[GameTag.DEATHRATTLE] > 0;
            d.HasCombo = c[GameTag.COMBO] > 0;
            d.Sigil = c[(GameTag)1749] == 1;
            d.Prepare = c[GameTag.PREPARE] > 0;
            d.Rewinds = (byte)(c[GameTag.REWIND] > 0 ? c.Id.StartsWith("TIME_038") ? 3 : 1 : 0);
            if (c.ColossalAppendageIds != null) d.Limbs = c.ColossalAppendageIds.Select(Of).ToArray();
            if (c.Shatter != null)
            {
                if (c.Shatter.ParentId == c.Id)
                {
                    d.Half1 = Of(c.Shatter.FirstHalfId);
                    d.Half2 = Of(c.Shatter.SecondHalfId);
                }
                else d.Whole = Of(c.Shatter.ParentId);
            }
            if (c.Dormant != null) d.Dormant = c.Dormant.Turns == 0 ? 0 : c.Dormant.Turns ?? -1;
            var t = c.TargetingType;
            int a = 0;
            if (t != TargetingType.None && t != 0)
            {
                a = (int)t == 16 ? Def.Mine | Def.Foe | Def.Minions | 128 : ((t & TargetingType.Friendly) != 0 ? Def.Mine : 0)
                    | ((t & TargetingType.Enemy) != 0 ? Def.Foe : 0) | ((t & TargetingType.Minion) != 0 ? Def.Minions : 0)
                    | ((t & TargetingType.Hero) != 0 ? Def.Heroes : 0);
                a |= c.MustHaveTargetToPlay ? Def.Must : Def.Optional;
            }
            if (c.Power?.LocationActivation != null) a = c.Power.LocationActivation.Target switch { LocationTargetKind.Minion => Def.Mine
                | Def.Foe | Def.Minions | Def.Must, LocationTargetKind.Character => Def.Mine | Def.Foe | Def.Minions | Def.Heroes
                | Def.Must, _ => 0 };
            d.Aim = a;
            if (c.PlayRequirements != null) foreach (var q in c.PlayRequirements) d.Reqs.Add((q.Key, q.Value));
        }
    }
}
