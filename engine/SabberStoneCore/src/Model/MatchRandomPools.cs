using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Model.RandomPools
{
    // Not in the closed snapshot schema's namespace list: this is derived state, never serialized.
    /// <summary>
    /// The card pool a match's random effects (random minion, random card, random spell, Discover) draw from.
    /// It is built from the match's pinned offline pool manifest with the current card values, so a
    /// Standard-policy game only ever generates Standard cards. The pool key is
    /// <see cref="GameConfig.PoolFormat"/>, never <see cref="Game.FormatType"/>.
    /// </summary>
    public sealed class MatchRandomPool
    {
        /// <summary>Recorded in new game records; a record without it replays on the frozen legacy lists.</summary>
        public const string PolicyVersion = "match-random/1";

        // Diagnostics only: (source card id or null, legacy — always false now) for every accessor call.
        // Tests and fuzz census set it.
        public static Action<string, bool> Census { get; set; }

        // Hook for the Wild pool: admitted Wild cards that Wild adds on top of Standard.
        // Never Cards.AllWild or the frozen legacy lists: those hold stub cards from unimplemented sets.
        internal static IReadOnlyList<OfflinePoolPolicy.Member> WildExtra(OfflinePoolManifest manifest) =>
            Loader.WildCatalog.PoolMembers(manifest);

        private sealed class Slot { public readonly ConcurrentDictionary<(GenerationFormat, PoolDestination, GenerationBans.Groups), MatchRandomPool> Pools =
            new ConcurrentDictionary<(GenerationFormat, PoolDestination, GenerationBans.Groups), MatchRandomPool>(); }
        private static readonly ConditionalWeakTable<OfflinePoolManifest, Slot> PerManifest = new ConditionalWeakTable<OfflinePoolManifest, Slot>();

        private readonly Card[] _all;
        private readonly OfflinePoolPolicy.Member[] _members;
        private readonly Dictionary<int, List<Card>> _costMinions;
        private readonly ConcurrentDictionary<CardClass, Card[]> _classOnly = new ConcurrentDictionary<CardClass, Card[]>();
        private readonly ConcurrentDictionary<CardClass, Card[]> _classAndNeutral = new ConcurrentDictionary<CardClass, Card[]>();
        private readonly ConcurrentDictionary<CardClass, Card[]> _secrets = new ConcurrentDictionary<CardClass, Card[]>();
        private readonly ConcurrentDictionary<CardClass, Card[]> _nonClass = new ConcurrentDictionary<CardClass, Card[]>();
        private readonly Dictionary<string, OfflinePoolPolicy.Member> _byId;

        // Discover's criteria pools, kept ON this pool so they live and die with their manifest and policy
        // (a process-wide cache once leaked the first game's pool into later games).
        internal ConcurrentDictionary<(object Criteria, CardClass Class), Card[][]> DiscoverMemo { get; } =
            new ConcurrentDictionary<(object, CardClass), Card[][]>();

        public GenerationFormat Format { get; }
        public PoolDestination Destination { get; }
        public string ManifestHash { get; }

        private MatchRandomPool(OfflinePoolManifest manifest, GenerationFormat format, PoolDestination destination,
            GenerationBans.Groups unlocked)
        {
            Format = format; Destination = destination; ManifestHash = manifest.Hash;
            var members = new List<OfflinePoolPolicy.Member>();
            var cards = new List<Card>();
            IEnumerable<OfflinePoolPolicy.Member> source = format == GenerationFormat.Wild
                ? (manifest.Wild ?? manifest.Standard.Concat(WildExtra(manifest)))
                : manifest.Standard;
            foreach (var m in source)
            {
                // Hero cards never belong to a random pool (legacy pools excluded them too). Neither did they hold
                // locations: each task keeps its current card-type behaviour (owner ruling, 2026-11-16).
                if (m.Type == "HERO" || m.Type == "LOCATION") continue;
                // Colossal bodies may be generated off-board, never selected for a direct summon/transform
                // (same destination rule as OfflineCardPools.Candidates).
                if (m.Tags.TryGetValue(2247, out int colossal) && colossal > 0 &&
                    destination != PoolDestination.Hand && destination != PoolDestination.Deck) continue;
                var card = OfflinePoolManifest.Definition(m);
                if (card == null || !card.Implemented) continue;
                // Retail-banned groups (#481): always-banned groups (Old Gods, quests, Fabled, three-rune, ...) never
                // roll; conditional groups (Herald, Imbue, C'Thun, Galakrond/Invoke) roll only for a controller whose
                // starting deck unlocked them.
                if (GenerationBans.Banned(card, m, unlocked)) continue;
                members.Add(m); cards.Add(card);
            }
            _members = members.ToArray(); _all = cards.ToArray();
            _byId = new Dictionary<string, OfflinePoolPolicy.Member>(StringComparer.Ordinal);
            for (int i = 0; i < _all.Length; i++) _byId[_all[i].Id] = _members[i];
            _costMinions = new Dictionary<int, List<Card>>();
            // Buckets follow the CURRENT card cost, not the frozen legacy buckets.
            foreach (var card in _all)
            {
                if (card.Type != CardType.MINION) continue;
                if (!_costMinions.TryGetValue(card.Cost, out var list)) _costMinions[card.Cost] = list = new List<Card>();
                list.Add(card);
            }
        }

        /// <summary>The acting controller unlocks their starting deck's conditional ban groups for the pool (#481);
        /// without one (or without a source), no conditional group is unlocked.</summary>
        public static MatchRandomPool For(Game game, PoolDestination destination = PoolDestination.Other, IEntity source = null,
            Controller controller = null)
        {
            if (game == null) throw new ArgumentNullException(nameof(game));
            Census?.Invoke(source?.Card?.Id, false);
            var manifest = game.OfflinePools ?? (game.FormatType == FormatType.FT_CLASSIC ? OfflinePoolManifest.Classic : OfflinePoolManifest.Active);
            var slot = PerManifest.GetValue(manifest, _ => new Slot());
            var unlocked = GenerationBans.Unlocked(controller ?? source?.Controller);
            var pool = slot.Pools.GetOrAdd((game.PoolFormat, destination, unlocked), key => new MatchRandomPool(manifest, key.Item1, key.Item2, key.Item3));
            OfflineCardPools.CandidatesRead?.Invoke(PoolScope.Standard, pool.All);
            return pool;
        }

        /// <summary>Every generatable card (the AllStandard shape): no heroes.</summary>
        public IReadOnlyList<Card> All => _all;

        /// <summary>Minions with exactly this CURRENT cost.</summary>
        public List<Card> MinionsOfCost(int cost)
        {
            return _costMinions.TryGetValue(cost, out var list) ? list : new List<Card>();
        }

        public bool TryMinionsOfCost(int cost, out List<Card> minions)
        {
            return _costMinions.TryGetValue(cost, out minions);
        }

        /// <summary>Cards for a deck of this class: the class's cards plus neutrals (the Standard[class] shape).</summary>
        public IReadOnlyList<Card> ClassAndNeutral(CardClass heroClass)
        {
            return _classAndNeutral.GetOrAdd(heroClass, c =>
            {
                string hero = OfflineCardPools.ClassName(c);
                return Pick(m => m.Classes.Contains(hero) || m.Classes.Contains("NEUTRAL"));
            });
        }

        /// <summary>Cards that list this class, a multi-class card counting for each class it lists.</summary>
        public IReadOnlyList<Card> ClassOnly(CardClass cardClass)
        {
            return _classOnly.GetOrAdd(cardClass, c =>
            {
                string name = OfflineCardPools.ClassName(c);
                return Pick(m => m.Classes.Contains(name));
            });
        }

        /// <summary>The neutral side of a class pool (class+neutral cards that do not list the class).</summary>
        public IReadOnlyList<Card> NonClass(CardClass heroClass)
        {
            return _nonClass.GetOrAdd(heroClass, c =>
            {
                string name = OfflineCardPools.ClassName(c);
                return Pick(m => !m.Classes.Contains(name) && m.Classes.Contains("NEUTRAL"));
            });
        }

        /// <summary>Does the card list this class (a multi-class card counts for each class it lists)?</summary>
        public bool InClass(Card card, CardClass cardClass)
        {
            return _byId.TryGetValue(card.Id, out var m) && m.Classes.Contains(OfflineCardPools.ClassName(cardClass));
        }

        /// <summary>Secrets of the class pool, cached on this pool.</summary>
        public IReadOnlyList<Card> Secrets(CardClass cardClass)
        {
            return _secrets.GetOrAdd(cardClass, c => ClassAndNeutral(c).Where(card => card.IsSecret).ToArray());
        }

        /// <summary>A generated card never rolls its own source (modern code's rule).</summary>
        public IReadOnlyList<Card> WithoutSource(IReadOnlyList<Card> cards, IEntity source)
        {
            if (source?.Card == null) return cards;
            // The source's reprints are the source too (#225).
            Card self = source.Card;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].IsSameCardAs(self)) return cards.Where(c => !c.IsSameCardAs(self)).ToArray();
            return cards;
        }

        private Card[] Pick(Func<OfflinePoolPolicy.Member, bool> test)
        {
            var result = new List<Card>();
            for (int i = 0; i < _all.Length; i++) if (test(_members[i])) result.Add(_all[i]);
            return result.ToArray();
        }

        /// <summary>The member metadata behind a new-mode pool, for proofs.</summary>
        internal IReadOnlyList<OfflinePoolPolicy.Member> Members => _members;
    }
}
