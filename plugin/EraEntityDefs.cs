using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;

// The client only has today's translations: other languages than English keep today's text.
internal static partial class EraEntityDefs
{
    internal static bool Historical => CampaignFormats.Past != null;

    internal static bool TryText(string id, string locale, Func<string, string> variant, out string text)
    {
        text = null;
        if (!Historical || (locale != null && locale != "enUS") || string.IsNullOrEmpty(id)
            || !Cards.TryFromId(id, out var card)) return false;
        text = string.IsNullOrEmpty(card.Text) ? "" : LocalizedCardText.DisplayText(variant(card.Text));
        return text != null;
    }

    private static readonly GameTag[] SyncedNumericTags =
    {
        GameTag.COST,
        GameTag.CARDTYPE,
        GameTag.ATK,
        GameTag.ARMOR,
        GameTag.CARDRACE,
        GameTag.RARITY,
        GameTag.OVERLOAD,
        GameTag.SPELLPOWER,
        GameTag.SPELL_SCHOOL,
    };

    private static readonly GameTag[] SyncedKeywordTags =
    {
        GameTag.TAUNT,
        GameTag.CHARGE,
        GameTag.DIVINE_SHIELD,
        GameTag.WINDFURY,
        GameTag.STEALTH,
        GameTag.LIFESTEAL,
        GameTag.POISONOUS,
        GameTag.RUSH,
        GameTag.ECHO,
        GameTag.NON_KEYWORD_ECHO,
        GameTag.IMMUNE,
        GameTag.CHOOSE_ONE,
        GameTag.MEGA_WINDFURY,
        GameTag.OVERKILL,
        GameTag.OUTCAST,
        GameTag.SPELLBURST,
        GameTag.TRADEABLE,
        GameTag.FORGE,
        GameTag.TITAN,
        GameTag.REBORN,
        GameTag.BATTLECRY,
        GameTag.DEATHRATTLE,
        GameTag.SECRET,
        GameTag.COMBO,
        GameTag.AURA,
        GameTag.ENRAGED,
        GameTag.FREEZE,
        GameTag.SILENCE,
        GameTag.CANT_ATTACK,
        GameTag.CANT_BE_TARGETED_BY_SPELLS,
        GameTag.CANT_BE_TARGETED_BY_HERO_POWERS,
    };

    internal static void Project(EngineCard card, Action<GameTag, int> set)
    {
        foreach (GameTag tag in SyncedNumericTags)
            set(tag, card[tag]);

        if (card.Type == CardType.WEAPON)
        {
            int durability = card[GameTag.DURABILITY];
            set(GameTag.DURABILITY, durability);
        }
        else
        {
            set(GameTag.HEALTH, card[GameTag.HEALTH]);
            if (card[GameTag.DURABILITY] != 0)
                set(GameTag.DURABILITY, card[GameTag.DURABILITY]);
        }

        foreach (GameTag tag in SyncedKeywordTags)
            set(tag, card[tag]);
        foreach (GameTag tag in EngineCard.AdditionalRaceTags.Keys)
            set(tag, card[tag]);
    }
}
