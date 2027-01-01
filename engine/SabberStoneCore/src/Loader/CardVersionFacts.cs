using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
	internal static partial class CardFacts
	{
		private const string PatchPrefix = "SabberStoneCore.Resources.Facts.Patches.";

		private static Document WithPatches(Document main, PatchVersion date)
		{
			var assembly = typeof(CardFacts).Assembly;
			var patches = new SortedDictionary<PatchVersion, string>();
			foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(PatchPrefix, StringComparison.Ordinal)))
			{
				var patch = PatchVersion.Parse(name.Substring(PatchPrefix.Length, name.Length - PatchPrefix.Length - ".json".Length));
				if (patch > date || (date >= CardVersions.MainFile && patch <= CardVersions.MainFile)) continue;
				using (var text = new StreamReader(assembly.GetManifestResourceStream(name), Encoding.UTF8)) patches.Add(patch, text.ReadToEnd());
			}
			if (CardVersions.Preview?.Facts != null && CardVersions.Preview.Patch <= date) patches.Add(CardVersions.Preview.Patch, CardVersions.Preview.Facts);
			if (patches.Count == 0) return main;
			var latest = new Dictionary<string, ClientOverlay.Definition>(StringComparer.Ordinal);
			foreach (var patch in patches)
			{
				try
				{
					foreach (var row in new Reader(patch.Value).ReadPatch(patch.Key))
						latest[row.CardId] = row;
				}
				catch (Exception error) when (error is InvalidDataException || error is ArgumentException)
				{
					throw new InvalidDataException($"Invalid card file for patch {patch.Key}: {error.Message}", error);
				}
			}
			var rows = latest.Values.ToArray();
			if (date < CardVersions.MainFile) KeepSets(main, rows);
			return WithPatch(main, rows);
		}

		// Retail moved some Basic and Classic cards to other sets since. Saves, prices and packs go by today's sets.
		private static void KeepSets(Document today, IReadOnlyList<ClientOverlay.Definition> rows)
		{
			var sets = new Dictionary<string, Tag>(StringComparer.Ordinal);
			foreach (var card in today.Cards.Concat(today.Overlay.Cards.Select(d => d.Entity)))
				foreach (var tag in card.Tags.Where(t => t.GameTag == GameTag.CARD_SET)) sets[card.Id] = tag;
			foreach (var row in rows)
				if (sets.TryGetValue(row.CardId, out var set))
					row.Entity.Tags = row.Entity.Tags.Select(t => t.GameTag == GameTag.CARD_SET ? set : t).ToArray();
		}

		private static Document WithPatch(Document before, IReadOnlyList<ClientOverlay.Definition> rows)
		{
			var changed = rows.ToDictionary(r => r.CardId, StringComparer.Ordinal);
			var known = new HashSet<string>(StringComparer.Ordinal);
			var cards = before.Cards.Select(c => known.Add(c.Id) && changed.TryGetValue(c.Id, out var row) ? row.Entity : c).ToArray();
			ClientOverlay.Definition Newer(ClientOverlay.Definition old)
			{
				if (old.ScopedSnapshot || !known.Add(old.CardId) || !changed.TryGetValue(old.CardId, out var row)) return old;
				row.OriginalId = old.OriginalId;
				row.OriginalDbfId = old.OriginalDbfId;
				return row;
			}
			var overlay = before.Overlay.Cards.Select(Newer).ToList();
			overlay.AddRange(rows.Where(r => !known.Contains(r.CardId)));
			return new Document
			{
				Meta = before.Meta,
				Cards = cards,
				Overlay = new ClientOverlay.Document
				{
					SchemaVersion = before.Overlay.SchemaVersion,
					SourceBuild = before.Overlay.SourceBuild,
					ExportSha256 = before.Overlay.ExportSha256,
					Cards = overlay.ToArray(),
				},
			};
		}

		private sealed partial class Reader
		{
			internal IReadOnlyList<ClientOverlay.Definition> ReadPatch(PatchVersion patch)
			{
				int schema = 0;
				string id = null, source = null;
				var rows = new List<ClientOverlay.Definition>();
				var keys = new HashSet<string>(StringComparer.Ordinal);
				var ids = new HashSet<string>(StringComparer.Ordinal);
				Expect('{');
				do
				{
					string key = Key();
					if (!keys.Add(key)) throw Bad($"duplicate key {key} in patch {patch}");
					switch (key)
					{
						case "schemaVersion": schema = Int(); break;
						case "patch": id = Str(); break;
						case "source": source = Str(); break;
						case "cards":
							ReadArray(() =>
							{
								var row = new ClientOverlay.Definition();
								ReadRow(row);
								if (!ids.Add(row.CardId)) throw Bad($"duplicate card {row.CardId} in patch {patch}");
								row.Entity.FromPatch = true;
								rows.Add(row);
							});
							break;
						default: throw Bad("unknown key " + key);
					}
				} while (Next('}'));
				SkipSpace();
				if (_at != _json.Length) throw Bad("trailing data");
				if (schema != 1 || !keys.Contains("cards") || !PatchVersion.TryParse(id, out var parsed) || parsed != patch || string.IsNullOrWhiteSpace(source))
					throw Bad("invalid header");
				return rows;
			}
		}
	}
}
