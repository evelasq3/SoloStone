using System;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;

internal static partial class EraEntityDefs
{
    private static bool entityDefsApplied;

    internal static void ApplyEntityDefs(Action<string> log = null)
    {
        if (!Historical || entityDefsApplied) return;
        var loader = DefLoader.Get();
        if (loader == null || !loader.HasLoadedEntityDefs()) return;
        var defs = loader.GetAllEntityDefs();
        if (defs == null || defs.Count == 0) return;

        int updated = 0;
        foreach (EngineCard card in Cards.All)
        {
            if (card == null || string.IsNullOrEmpty(card.Id)) continue;
            if (!defs.TryGetValue(card.Id, out EntityDef def) || def == null) continue;
            Project(card, (tag, value) => def.SetTag((GAME_TAG)tag, value));
            updated++;
        }
        entityDefsApplied = true;
        log?.Invoke("ERA_ENTITY_DEFS_SYNCED format=" + CampaignFormats.Past.Id + " updated=" + updated);
    }
}
