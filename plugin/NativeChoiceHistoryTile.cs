using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// The history tile of a Choose One play shows the chosen option's art. The first postfix gives the tile the played card's art
// instead. The hover preview shows both cards and draws the option with the picture the tile keeps, so the second postfix puts the
// option's art back once the tile is built. A card that changed form when it was played (Druid of the Claw) also gets its own tile
// material back, since the client takes that from the card as it is now. Its art is set only then: the client keeps the first picture
// an empty material gets, so the new form's materials get the form's own art first. A Titan ability keeps its own art, as the client intends.
// The hooks are optional: a miss logs one warning and leaves the stock tile.
internal static class NativeChoiceHistoryTile
{
    private static ManualLogSource log;
    private static bool warned;
    private static FieldInfo ownerInfo, portrait, hoverPortrait, fullTile, halfTile;
    private static MethodInfo fullTileOf, halfTileOf;
    private static Entity replacedOption, changedCard;
    private static object optionPortrait;
    private static Texture changedPortrait;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            var original = AccessTools.Method(typeof(HistoryManager), "DeterminePortraitTextureForTiles")
                ?? throw new MissingMethodException("HistoryManager", "DeterminePortraitTextureForTiles");
            var info = original.GetParameters()[1].ParameterType.GetElementType();
            ownerInfo = AccessTools.Field(info, "m_ownerInfo") ?? throw new MissingFieldException(info.Name, "m_ownerInfo");
            portrait = AccessTools.Field(info, "m_portraitTexture") ?? throw new MissingFieldException(info.Name, "m_portraitTexture");
            hoverPortrait = AccessTools.Field(typeof(HistoryCard), "m_portraitTexture") ?? throw new MissingFieldException("HistoryCard", "m_portraitTexture");
            fullTile = AccessTools.Field(info, "m_fullTileMaterialHandle") ?? throw new MissingFieldException(info.Name, "m_fullTileMaterialHandle");
            halfTile = AccessTools.Field(info, "m_halfTileMaterialHandle") ?? throw new MissingFieldException(info.Name, "m_halfTileMaterialHandle");
            fullTileOf = AccessTools.Method(typeof(CardDef), "TryGetHistoryTileFullPortrait") ?? throw new MissingMethodException("CardDef", "TryGetHistoryTileFullPortrait");
            halfTileOf = AccessTools.Method(typeof(CardDef), "TryGetHistoryTileHalfPortrait") ?? throw new MissingMethodException("CardDef", "TryGetHistoryTileHalfPortrait");
            var load = AccessTools.Method(typeof(HistoryCard), "LoadTile") ?? throw new MissingMethodException("HistoryCard", "LoadTile");
            // First, so the tile's art is never replaced without being put back for the hover preview.
            harmony.Patch(load, postfix: new HarmonyMethod(typeof(NativeChoiceHistoryTile), nameof(RestoreOptionPortrait)));
            harmony.Patch(load, prefix: new HarmonyMethod(typeof(NativeChoiceHistoryTile), nameof(UsePlayedCardTile)));
            ClientChecks.NoteSelfAdapting(load);
            harmony.Patch(original, postfix: new HarmonyMethod(typeof(NativeChoiceHistoryTile), nameof(UsePlayedCardPortrait)));
            ClientChecks.NoteSelfAdapting(original);
        }
        catch (Exception error) { log?.LogWarning("Choose One history tile hook unavailable: " + error.Message); }
    }

    private static void UsePlayedCardPortrait(object[] __args)
    {
        try
        {
            var option = (Entity)__args[0];
            // The copy taken when the card was played: a Druid of the Claw has already changed form by now.
            var owner = ownerInfo.GetValue(__args[1]) as HistoryInfo;
            var played = owner?.GetDuplicatedEntity() ?? owner?.GetOriginalEntity();
            if (played == null || played.GetEntityId() != option.GetTag(GAME_TAG.PARENT_CARD) || played.IsActivatableMinion()) return;
            var texture = NativeCreationPortrait.PortraitOf(GameUtils.TranslateCardIdToDbId(played.GetCardId()), option.GetPremiumType());
            if (texture == null) return;
            optionPortrait = portrait.GetValue(__args[1]);
            replacedOption = option;
            var now = GameState.Get()?.GetEntity(played.GetEntityId());
            changedCard = now != null && now.GetCardId() != played.GetCardId() ? played : null;
            if (changedCard != null)
            {
                changedPortrait = texture;
                texture = NativeCreationPortrait.PortraitOf(GameUtils.TranslateCardIdToDbId(now.GetCardId()), now.GetPremiumType());
            }
            if (texture != null) portrait.SetValue(__args[1], texture);
        }
        catch (Exception error) { Warn(error); }
    }

    private static void UsePlayedCardTile(HistoryTileInitInfo __0)
    {
        if (changedCard == null || __0.m_entity != replacedOption) return;
        try
        {
            portrait.SetValue(__0, changedPortrait);
            // PortraitOf keeps this CardDef loaded.
            using (var def = DefLoader.Get().GetCardDef(GameUtils.TranslateCardIdToDbId(changedCard.GetCardId())))
            {
                UseTile(__0, fullTile, fullTileOf, def.CardDef);
                UseTile(__0, halfTile, halfTileOf, def.CardDef);
            }
        }
        catch (Exception error) { Warn(error); }
    }

    // Without a material of its own, the tile draws the portrait set above.
    private static void UseTile(object info, FieldInfo tile, MethodInfo tileOf, CardDef played)
    {
        var args = new object[] { replacedOption.GetPremiumType(), 0, null };
        tileOf.Invoke(played, args);
        var stock = tile.GetValue(info) as IDisposable;
        tile.SetValue(info, args[2]);
        stock?.Dispose();
        if (args[2]?.GetType().GetProperty("Asset")?.GetValue(args[2], null) is Material material && material.mainTexture == null)
            material.mainTexture = (Texture)portrait.GetValue(info);
    }

    private static void RestoreOptionPortrait(HistoryCard __instance)
    {
        try
        {
            if (replacedOption != null && __instance.GetEntity() == replacedOption) hoverPortrait.SetValue(__instance, optionPortrait);
        }
        catch (Exception error) { Warn(error); }
        finally { replacedOption = changedCard = null; optionPortrait = changedPortrait = null; }
    }

    private static void Warn(Exception error)
    {
        if (warned) return;
        warned = true;
        log?.LogWarning("Choose One history tile art is incomplete: " + error.Message);
    }
}
