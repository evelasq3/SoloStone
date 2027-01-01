using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Loader
{
	public sealed class PrintedCard
	{
		public CardType Type { get; internal set; }
		public int Cost { get; internal set; }
		public int Attack { get; internal set; }
		public int Health { get; internal set; }
		public int Armor { get; internal set; }
		public int BloodRunes { get; internal set; }
		public int FrostRunes { get; internal set; }
		public int UnholyRunes { get; internal set; }
		public string Text { get; internal set; }
		public IReadOnlyList<int> TextNumbers { get; internal set; }
	}

	internal static partial class CardFacts
	{
		internal static IReadOnlyDictionary<string, PrintedCard> PrintedAt(CampaignFormat format, ISet<string> ids)
		{
			var date = format.CardsAsOf ?? CardVersions.Newest;
			var document = date == CardVersions.Date ? Embedded
				: WithPatches(Read(typeof(CardFacts).Assembly.GetManifestResourceStream(Resource), Meta), date);
			return document.Cards.Concat(document.Overlay.Cards.Where(card => !card.ScopedSnapshot).Select(card => card.Entity))
				.Where(card => ids.Contains(card.Id)).ToDictionary(card => card.Id, card =>
				{
					int Number(GameTag tag) => card.Tags.FirstOrDefault(t => t.GameTag == tag).TagValue;
					// A weapon can have its durability in the health tag.
					int durability = Number(GameTag.CARDTYPE) == (int)CardType.WEAPON ? Number(GameTag.DURABILITY) : 0;
					return new PrintedCard
					{
						Type = (CardType)Number(GameTag.CARDTYPE), Cost = Number(GameTag.COST), Attack = Number(GameTag.ATK), Armor = Number(GameTag.ARMOR),
						Health = durability != 0 ? durability : Number(GameTag.HEALTH),
						Text = (string)card.Tags.FirstOrDefault(t => t.GameTag == GameTag.CARDTEXT).TagValue ?? "",
						BloodRunes = Number(GameTag.COST_BLOOD), FrostRunes = Number(GameTag.COST_FROST), UnholyRunes = Number(GameTag.COST_UNHOLY),
						TextNumbers = new[] { Number(GameTag.TAG_SCRIPT_DATA_NUM_1), Number(GameTag.TAG_SCRIPT_DATA_NUM_2) },
					};
				}, StringComparer.Ordinal);
		}
	}
}
