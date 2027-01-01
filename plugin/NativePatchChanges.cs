using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BepInEx.Logging;
using UnityEngine;

internal static class NativePatchChanges
{
    private const float WaitForPopup = 6f;

    private static ManualLogSource log;
    private static Task<IReadOnlyList<PatchChanges.Card>> comparison;
    private static CardListPopup.Info open;
    private static CardListPopup popup;
    private static Action done;
    private static float since;
    private static bool appeared;

    internal static bool Open => open != null;

    internal static void Initialize(ManualLogSource logger) { log = logger; }

    internal static void Show(string from, Action seen)
    {
        if (open != null) return;
        done = seen;
        try
        {
            if (comparison == null)
            {
                string active = EraHistory.Active;
                comparison = Task.Run(() => EraHistory.Campaign.FormatById.TryGetValue(from, out var before)
                    ? PatchChanges.Between(before, EraHistory.Campaign.FormatById[active], NpcWorldBoot.PlayedCards()) : Array.Empty<PatchChanges.Card>());
            }
            if (!comparison.IsCompleted) return;
            var collection = CollectionManager.Get();
            if (collection != null) Show(comparison.GetAwaiter().GetResult(), collection);
        }
        catch (Exception error) { Close(error.ToString()); }
    }

    private static void Show(IReadOnlyList<PatchChanges.Card> changes, CollectionManager collection)
    {
        var rows = new List<(int Id, PatchChanges.Card Card)>();
        foreach (var card in PatchChanges.ForDisplay(changes, id => collection.GetTotalOwnedCount(id) > 0))
        {
            int id = GameUtils.TranslateCardIdToDbId(card.Id);
            if (id > 0 && DefLoader.Get().GetEntityDef(card.Id) != null) rows.Add((id, card));
        }
        if (rows.Count == 0) { Close("nothing changed"); return; }
        var info = new CardListPopup.Info {
            m_description = NativeStrings.Get(rows.Count == 1 ? "GLUE_SINGLE_CARD_UPDATED" : "GLUE_CARDS_UPDATED", rows.Count == 1 ? "This card has changed." : "These cards have changed."),
            m_cards = rows.Select(row => row.Id).ToList(),
            m_changes = rows.ToDictionary(row => row.Id, row => row.Card.Parts.Where(part => part.Buff.HasValue).Select(part => Record(row.Id, part)).ToList())
        };
        info.m_callbackOnHide = (dialog, data) => { if (ReferenceEquals(open, info)) Close("seen"); };
        open = info;
        appeared = false;
        since = Time.realtimeSinceStartup;
        DialogManager.Get().ShowCardListPopup(UserAttentionBlocker.NONE, info);
        log?.LogInfo("PATCH_CHANGES shown cards=" + rows.Count);
    }

    internal static void Update()
    {
        if (open == null) return;
        if (popup == null) popup = UnityEngine.Object.FindFirstObjectByType<CardListPopup>();
        if (popup != null && NativeGuideCards.ShowsInfo(popup, open)) appeared = true;
        else if (appeared) Close("gone");
        else if (Time.realtimeSinceStartup - since > WaitForPopup) { NativeGuideCards.CancelQueued(open); Close("did not appear"); }
    }

    internal static bool Owns(CardListPopup popup) => open != null && appeared && NativeGuideCards.ShowsInfo(popup, open);

    private static CardChangeDbfRecord Record(int card, PatchChanges.Part part)
    {
        var record = new CardChangeDbfRecord();
        record.SetVar("CARD_ID", card);
        record.SetTagId(part.Tag);
        record.SetChangeType(part.Buff.Value ? Assets.CardChange.ChangeType.BUFF : Assets.CardChange.ChangeType.NERF);
        return record;
    }

    private static void Close(string how)
    {
        log?.LogInfo("PATCH_CHANGES " + how);
        open = null;
        comparison = null;
        done();
    }
}
