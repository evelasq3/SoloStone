using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Text;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Model
{
    /// <summary>Immutable membership and metadata, independent of registration order and Game state.</summary>
    public sealed class OfflinePoolManifest
    {
        private static readonly Lazy<OfflinePoolManifest> InstalledCache =
            new Lazy<OfflinePoolManifest>(() => OfflinePoolPolicy.Load().BuildManifest());
        internal static OfflinePoolManifest Installed => InstalledCache.Value;
        public bool IsInstalled => ReferenceEquals(this, Installed);
        public static OfflinePoolManifest Active => Loader.CampaignFormats.SelectedManifest ?? Installed;

        public const int CurrentSchemaVersion = 1;
        public const string CurrentSamplingVersion = "partial-fisher-yates/1";
        public int SchemaVersion => CurrentSchemaVersion;
        public string PolicyVersion { get; }
        public string SamplingVersion { get; }
        public IReadOnlyList<string> Sets { get; }
        [field: NonSerialized] public int NewestSetId { get; }
        [NonSerialized] private readonly IReadOnlyList<string> _packEligibleSets;
        public IReadOnlyList<string> PackEligibleSets => _packEligibleSets ?? Array.AsReadOnly(Sets.Where(s => s != "CORE").ToArray());
        public IReadOnlyList<OfflinePoolPolicy.Member> Standard { get; }
        [field: NonSerialized] public IReadOnlyList<OfflinePoolPolicy.Member> Wild { get; }
        public IReadOnlyList<OfflinePoolPolicy.Member> Past { get; }
        public string CatalogDigest { get; }
        public string Hash { get; }

        internal static Card Definition(OfflinePoolPolicy.Member member)
        {
            var card = Cards.FromId(member.CardId);
            if (member.Scope != "Past" || member.Type != "SPELL" ||
                !member.Tags.TryGetValue((int)GameTag.SPELL_SCHOOL, out int school) || card[GameTag.SPELL_SCHOOL] == school)
                return card;
            // Generated historical spells need current schools without changing frozen legacy definitions.
            var qualified = card.Clone();
            qualified.Tags[GameTag.SPELL_SCHOOL] = school;
            return qualified;
        }

        private static readonly Lazy<OfflinePoolManifest> ClassicCache = new Lazy<OfflinePoolManifest>(() =>
            new OfflinePoolManifest(Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_CLASSIC)).OrderBy(c => c.AssetId).ToArray()));
        internal static OfflinePoolManifest Classic => ClassicCache.Value;

        private OfflinePoolManifest(Card[] cards)
        {
            if (cards.Length == 0) throw new InvalidDataException("Classic match catalog is missing.");
            PolicyVersion = "classic-v2"; SamplingVersion = CurrentSamplingVersion;
            NewestSetId = (int)CardSet.VANILLA; Sets = Array.AsReadOnly(new[] { "VANILLA" });
            Standard = Array.AsReadOnly(cards.Select(c => new OfflinePoolPolicy.Member(c)).ToArray());
            Past = Array.Empty<OfflinePoolPolicy.Member>();
            var metadata = new StringBuilder();
            foreach (var card in Cards.All.Where(c => Loader.ClassicMatchCatalog.Contains(c.Id)).OrderBy(c => c.AssetId))
            {
                Record(metadata, "card", card.Id, Number(card.AssetId));
                foreach (var tag in card.Tags.OrderBy(t => t.Key))
                    Record(metadata, "tag", Number((int)tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        private OfflinePoolManifest(
            string policyVersion,
            string[] sets,
            string[] packEligibleSets,
            int newestSetId,
            OfflinePoolPolicy.Member[] standard,
            OfflinePoolPolicy.Member[] wild,
            OfflinePoolPolicy.Member[] past)
        {
            PolicyVersion = policyVersion;
            SamplingVersion = CurrentSamplingVersion;
            Sets = Array.AsReadOnly(sets);
            _packEligibleSets = Array.AsReadOnly(packEligibleSets);
            NewestSetId = newestSetId;
            Standard = Array.AsReadOnly(standard);
            Wild = Array.AsReadOnly(wild);
            Past = Array.AsReadOnly(past);

            var metadata = new StringBuilder("offline-pool-metadata\n");
            Record(metadata, "campaign-policy", policyVersion);
            Record(metadata, "newest-set-id", Number(newestSetId));
            foreach (var m in standard.Concat(wild).Concat(past))
            {
                Record(metadata, "member", Number(m.DbfId), m.CardId, m.Scope, m.Set, m.Type, Number(m.Cost), m.Rarity, m.SpellSchool);
                Record(metadata, "classes", m.Classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                Record(metadata, "races", m.Races.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                foreach (var tag in m.Tags.OrderBy(p => p.Key)) Record(metadata, "tag", Number(tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        internal static OfflinePoolManifest ForCampaignFormat(Loader.CampaignFormat format, ISet<string> neverRandomIds)
        {
            if (format == null) throw new ArgumentNullException(nameof(format));
            if (format.IsLatest) throw new InvalidOperationException("Latest format uses the installed pool manifest directly.");

            OfflinePoolPolicy.Member[] BuildPool(IEnumerable<string> printingIds, string scope)
            {
                var groups = new Dictionary<int, Card>();
                foreach (string id in printingIds)
                {
                    if (neverRandomIds != null && neverRandomIds.Contains(id)) continue;
                    if (!Cards.TryFromId(id, out var card) || card == null) continue;
                    if (!card.Collectible || !card.Implemented || card.Id.StartsWith("HERO_", StringComparison.Ordinal)) continue;
                    if (!groups.TryGetValue(card.Identity, out var existing) || CompareRepresentative(format, card, existing) < 0)
                        groups[card.Identity] = card;
                }
                return groups.Values
                    .Select(c => new OfflinePoolPolicy.Member(c, scope, format.SetOf(c.Id)))
                    .OrderBy(m => m.DbfId)
                    .ToArray();
            }

            var standard = BuildPool(format.StandardLegalIds, "Standard");
            var wild = format.HasWild ? BuildPool(format.WildLegalIds, "Wild") : Array.Empty<OfflinePoolPolicy.Member>();
            var pastIds = format.WildLegalNoBanIds.Where(id =>
                Cards.TryFromId(id, out var c) && c != null && !format.StandardNoBanIdentities.Contains(c.Identity));
            var past = BuildPool(pastIds, "Past");

            int newestSetId = 0;
            var setIdCounts = new Dictionary<int, int>();
            foreach (string id in format.StandardLegalNoBanIds)
            {
                if (format.SetOf(id) != format.NewestSet) continue;
                if (!Cards.TryFromId(id, out var card) || card == null) continue;
                int sid = (int)card.Set;
                setIdCounts[sid] = setIdCounts.TryGetValue(sid, out int count) ? count + 1 : 1;
            }
            if (setIdCounts.Count > 0)
                newestSetId = setIdCounts.OrderByDescending(p => p.Value).ThenBy(p => p.Key).First().Key;

            var sets = format.StandardSets.ToArray();
            var packEligible = format.StandardSets.Where(s => format.Packs.Contains(s)).ToArray();
            return new OfflinePoolManifest($"campaign-format/{format.Id}/1", sets, packEligible, newestSetId, standard, wild, past);
        }

        private static int CompareRepresentative(Loader.CampaignFormat format, Card a, Card b)
        {
            int coreA = format.SetOf(a.Id) == "CORE" ? 0 : 1;
            int coreB = format.SetOf(b.Id) == "CORE" ? 0 : 1;
            int c = coreA.CompareTo(coreB);
            if (c != 0) return c;
            c = format.EarliestFrom(a.Id).CompareTo(format.EarliestFrom(b.Id));
            if (c != 0) return c;
            c = a.AssetId.CompareTo(b.AssetId);
            if (c != 0) return c;
            return string.CompareOrdinal(a.Id, b.Id);
        }

        internal OfflinePoolManifest(OfflinePoolPolicy policy, string policyVersion, string samplingVersion)
        {
            PolicyVersion = policyVersion; SamplingVersion = samplingVersion;
            Sets = Array.AsReadOnly(policy.Sets.ToArray());
            var selectedMeta = policy.Metas.SingleOrDefault(m => m.Id == policy.ActiveMetaId);
            // Frozen v1 catalogs predate meta metadata and always used Black Empire.
            NewestSetId = selectedMeta == null ? 1994 : selectedMeta.SetIds[policy.NewestSet];
            var members = policy.Members.OrderBy(m => m.DbfId).ToArray();
            if (members.Select(m => m.DbfId).Distinct().Count() != members.Length ||
                members.Select(m => m.CardId).Distinct(StringComparer.Ordinal).Count() != members.Length)
                throw new InvalidDataException("Duplicate/conflicting manifest identity");
            if (Loader.CardVersions.Date < Loader.CardVersions.MainFile)
                members = members.Select(m => new OfflinePoolPolicy.Member(Cards.FromId(m.CardId), m.Scope, m.Set)).ToArray();
            Standard = Array.AsReadOnly(members.Where(m => m.Scope == "Standard").ToArray());
            Past = Array.AsReadOnly(members.Where(m => m.Scope == "Past").ToArray());

            var metadata = new StringBuilder("offline-pool-metadata\n");
            Record(metadata, "client-build", policy.ClientBuild);
            if (policy.ActiveMetaId != null) Record(metadata, "active-meta", policy.ActiveMetaId);
            foreach (var meta in policy.Metas.OrderBy(m => m.Id, StringComparer.Ordinal))
            {
                Record(metadata, "meta", meta.Id);
                Record(metadata, "meta-newest-set", meta.NewestSet);
                foreach (var set in meta.Sets) Record(metadata, "meta-set", set, Number(meta.SetIds[set]));
                foreach (var id in meta.ExtraCards.OrderBy(id => id, StringComparer.Ordinal))
                    Record(metadata, "meta-extra-card", id, Number(meta.ExtraCardSetIds[id]));
            }
            foreach (var pair in policy.SourceHashes.OrderBy(p => p.Key, StringComparer.Ordinal))
                Record(metadata, "source", pair.Key, pair.Value);
            foreach (var m in members)
            {
                Record(metadata, "member", Number(m.DbfId), m.CardId, m.Scope, m.Set, m.Type, Number(m.Cost), m.Rarity, m.SpellSchool);
                Record(metadata, "classes", m.Classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                Record(metadata, "races", m.Races.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                foreach (var tag in m.Tags.OrderBy(p => p.Key)) Record(metadata, "tag", Number(tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        // UTF-8 without BOM, LF records, explicit labels, invariant numbers. Each field is
        // byte-length-prefixed (length:value), so even embedded separators cannot alias.
        internal string CanonicalText()
        {
            var text = new StringBuilder("offline-pool-manifest\n");
            Record(text, "schema", Number(SchemaVersion));
            Record(text, "policy", PolicyVersion);
            Record(text, "sampling", SamplingVersion);
            Record(text, "sets", Sets.ToArray());
            Record(text, "catalog-sha256", CatalogDigest);
            Record(text, "standard", Number(Standard.Count));
            foreach (var m in Standard) Record(text, "member", Number(m.DbfId), m.CardId);
            if (Wild != null)
            {
                Record(text, "wild", Number(Wild.Count));
                foreach (var m in Wild) Record(text, "member", Number(m.DbfId), m.CardId);
            }
            Record(text, "past", Number(Past.Count));
            foreach (var m in Past) Record(text, "member", Number(m.DbfId), m.CardId);
            return text.ToString();
        }

        internal static OfflinePoolManifest ValidateInstalled(string policyVersion, string manifestHash)
        {
            try
            {
                var selected = Loader.CampaignFormats.SelectedManifest;
                if (selected != null && policyVersion == selected.PolicyVersion && manifestHash == selected.Hash)
                    return selected;
                var installed = policyVersion == "classic-v2" ? Classic : Installed;
                if (policyVersion != installed.PolicyVersion || manifestHash != installed.Hash)
                    throw new SerializationException("Snapshot offline pool policy/hash missing or mismatched.");
                return installed;
            }
            catch (InvalidDataException error)
            {
                throw new SerializationException("Invalid installed offline pool manifest.", error);
            }
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static void Record(StringBuilder text, string label, params string[] fields)
        {
            text.Append(label);
            foreach (var field in fields) text.Append(' ').Append(Number(Encoding.UTF8.GetByteCount(field))).Append(':').Append(field);
            text.Append('\n');
        }
        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
