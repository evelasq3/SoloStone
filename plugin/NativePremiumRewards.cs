using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using MiniJSON;
using UnityEngine;

// Presentation only. The pending match receipt owns persistence and the final reward Done owns acknowledgement.
internal sealed class NativePremiumRewards : ILocalTierRewardStep
{
    internal const string DoneId = "results.premium.done";
    private readonly ManualLogSource log;
    private Action done;
    private LocalResultsReceipt receipt;
    private sealed class Page
    {
        internal string Title, Description;
        internal Func<RewardListDataModel> Rewards;
    }
    private Page[] pages = Array.Empty<Page>();
    private readonly List<RewardItemDataModel> boundItems = new List<RewardItemDataModel>();
    private Widget widget;
    private RewardScroll scroll;
    private DialogBase dialog;
    private int generation, page, nextPageFrame;
    private float began, readyAt = -1, clickedAt = -1, fallbackAt;
    private readonly Dictionary<PegUIElement, UIEvent.Handler> dismissHandlers = new Dictionary<PegUIElement, UIEvent.Handler>();
    private readonly List<Clickable> dismissClickableBuffer = new List<Clickable>();
    private readonly List<PegUIElement> dismissPegBuffer = new List<PegUIElement>();
    private readonly List<PegUIElement> dismissScanBuffer = new List<PegUIElement>();
    private readonly HashSet<PegUIElement> dismissSeenBuffer = new HashSet<PegUIElement>();
    private Widget boundDismissWidget;
    private bool dismissSettledBound;
    private float nextDismissScanAt;
    private GameObject resultsHitbox;
    private bool resultsHitboxActive;
    internal int DismissalCount { get; private set; }
    private string lastDismissal = "", lastMatch = "";
    internal bool DismissalSettled => !nextPage && (done == null || (fallback ? dialog != null : DismissReady));
    internal JsonNode State => new JsonNode {
        { "active", done != null }, { "page", done == null ? 0 : page + 1 }, { "pages", pages.Length },
        { "dismissReady", DismissReady }, { "dismissed", DismissalCount > 0 && (receipt == null || lastMatch == receipt.MatchId) }, { "dismissals", DismissalCount },
        { "lastDismissal", lastDismissal }, { "match", receipt?.MatchId ?? lastMatch }
    };
    private bool fallback, popup, nextPage;
    private static readonly System.Reflection.FieldInfo ClickablePeg = AccessTools.Field(typeof(Clickable), "m_pegUiElement");

    internal NativePremiumRewards(ManualLogSource logger) { log = logger; }
    public bool AwaitingPlayer => done != null && (DismissReady || dialog != null);
    // CARD widgets have their own Clickables; prefer the scroll's catcher, never infer dismissal from a card rect.
    private Clickable DismissClickable => scroll == null || widget == null ? null : widget.GetComponentsInChildren<Clickable>(true)
        .OrderByDescending(clickable => ReferenceEquals(clickable.Owner, scroll.GetComponent<WidgetTemplate>()))
        .FirstOrDefault(clickable => clickable.isActiveAndEnabled && clickable.Active);
    internal PegUIElement DismissElement
    {
        get
        {
            var clickable = DismissClickable;
            return clickable == null ? null : ClickablePeg?.GetValue(clickable) as PegUIElement ?? clickable.GetComponent<PegUIElement>();
        }
    }
    private bool DismissReady
    {
        get
        {
            try
            {
                // The factory's ready callback precedes Initialize/Show; only live dismiss input pauses the watchdog.
                var clickable = DismissClickable;
                var element = DismissElement;
                return clickable != null && clickable.isActiveAndEnabled && clickable.Active
                    && clickable.Owner != null && !clickable.Owner.IsDesiredHiddenInHierarchy
                    && element != null && element.gameObject.activeInHierarchy && element.IsEnabled()
                    && element.IsEnabled(UIEventType.PRESS) && element.IsEnabled(UIEventType.RELEASE)
                    && (element.GetComponents<Collider>().Any(collider => collider.enabled && collider.gameObject.activeInHierarchy)
                        || Proxies.Any(proxy => ReferenceEquals(proxy.Owner, element) && proxy.GetComponents<Collider>().Any(collider => collider.enabled && collider.gameObject.activeInHierarchy)));
            }
            catch { return false; }
        }
    }
    internal IEnumerable<PegUIElement> Controls => done == null ? Enumerable.Empty<PegUIElement>() : dismissHandlers.Keys;
    internal string ControlId(PegUIElement element) => ReferenceEquals(element, DismissElement) ? DoneId
        : DoneId + "." + element.GetInstanceID();
    internal IEnumerable<PegUIElementProxy> Proxies => widget == null ? Enumerable.Empty<PegUIElementProxy>()
        : widget.GetComponentsInChildren<PegUIElementProxy>(true).Where(proxy => proxy.Owner != null && dismissHandlers.ContainsKey(proxy.Owner));
    internal bool OwnsInput(PegUIElement element) => done != null && element != null
        && (ReferenceEquals(element, DismissElement) || widget != null && element.transform.IsChildOf(widget.transform)
            || dialog != null && element.transform.IsChildOf(dialog.transform));
#if !SOLOSTONE_RELEASE
    internal JsonList ItemState() => TestControlProtocol.List((scroll == null ? Enumerable.Empty<RewardItemDataModel>() : boundItems).Select(item => (object)new JsonNode {
        { "type", item.ItemType.ToString() }, { "cardId", item.Card?.CardId }, { "dbfId", item.ItemId },
        { "premium", (int)(item.Card?.Premium ?? 0) }, { "quantity", item.Quantity }, { "page", page + 1 }, { "pages", pages.Length },
        { "ledgerCount", NativeUIProbe.RewardProfile?.OwnedCount(item.Card?.CardId, (int)(item.Card?.Premium ?? 0)) },
        { "nativeCount", item.Card == null ? null : CollectionManager.Get()?.GetOwnedCount(item.Card.CardId, item.Card.Premium) }
    }));
#endif

    public void Present(LocalResultsReceipt value, Action completed)
    {
        Retire();
        pages = PagesOf(value);
        if (pages.Length == 0) { completed(); return; }
        receipt = value; done = completed; began = Time.realtimeSinceStartup;
        // RewardPresenter.ShowNextReward does this; ShowFakeRewardWidget (welcome/HUB path) does not.
        var end = EndGameScreen.Get();
        if (end != null && NativeResultsUI.OwnsScreen(end) && end.m_hitbox != null)
        {
            resultsHitbox = end.m_hitbox.gameObject; resultsHitboxActive = resultsHitbox.activeSelf;
            resultsHitbox.SetActive(false);
        }
        ShowPage();
    }
    private static Page[] PagesOf(LocalResultsReceipt value)
    {
        var list = new List<Page>();
        foreach (var paid in value.TrackPaid)
            list.Add(new Page { Title = paid.Title, Description = RewardTrackText.Describe(paid.Reward), Rewards = () => NativeRewardTrack.RewardList(paid.Reward) });
        var cards = value.PremiumUnlockPages;
        for (int i = 0; i < cards.Length; i++)
        {
            var rows = cards[i];
            list.Add(new Page { Title = "Premium cards unlocked", Description = "Earned through Card Mastery and class levels."
                    + (cards.Length > 1 ? " (" + (i + 1) + "/" + cards.Length + ")" : ""),
                Rewards = () => CardList(rows) });
        }
        return list.ToArray();
    }
    private static RewardListDataModel CardList(IEnumerable<LocalCardCount> rows)
    {
        var list = new DataModelList<RewardItemDataModel>();
        foreach (var item in rows)
        {
            var model = new RewardItemDataModel { ItemType = RewardItemType.CARD,
                ItemId = GameUtils.TranslateCardIdToDbId(item.Id), Quantity = item.Count };
            if (model.ItemId <= 0 || !NativeClientApi.InitializeReward(model, TAG_RARITY.INVALID, (TAG_PREMIUM)item.Premium, out string reason))
                throw new InvalidOperationException("Premium reward card unavailable: " + item.Id);
            list.Add(model);
        }
        return new RewardListDataModel { Items = list };
    }
    private void ShowPage()
    {
        readyAt = clickedAt = -1;
        var shownPage = pages[page];
        boundItems.Clear();
        int token = ++generation;
        try
        {
            var rewards = shownPage.Rewards();
            if (rewards.Items.Count == 0) throw new InvalidOperationException("Reward page has no items.");
            boundItems.AddRange(rewards.Items);
            var modelList = new RewardScrollDataModel {
                DisplayName = shownPage.Title, Description = shownPage.Description, RewardList = rewards,
                WillFavoriteItem = false, AllowQuickEquip = false, AllowGoToCollection = false
            };
            widget = RewardScroll.ShowFakeRewardWidget(modelList, () => {
                if (token != generation || done == null) return;
                if (scroll == null || FatalErrorMgr.IsInitialized() && FatalErrorMgr.Get().HasError())
                { Failed(new InvalidOperationException("Premium scroll hidden without completion.")); return; }
                AdvancePage("native", nativeHidden: true);
            }, shown => {
                if (token != generation || done == null)
                {
                    if (shown != null) UnityEngine.Object.Destroy(shown.GetComponentInParent<WidgetInstance>()?.gameObject ?? shown.gameObject);
                    return;
                }
                scroll = shown;
                log?.LogInfo("NATIVE_PREMIUM_SHOWN match=" + receipt.MatchId + ";items=" + boundItems.Count);
            }) ?? throw new InvalidOperationException("Premium reward scroll missing.");
        }
        catch (Exception error) { Failed(error); }
    }

    private void BindDismissInput()
    {
        if (scroll == null || widget == null) return;
        bool ready = widget.IsReady && !widget.IsChangingStates;
        float now = Time.realtimeSinceStartup;
        if (!ReferenceEquals(boundDismissWidget, widget) || !ready)
        {
            boundDismissWidget = widget;
            dismissSettledBound = false;
        }
        else if (dismissSettledBound && now < nextDismissScanAt) return;
        int token = generation;
        int added = 0;
        // Bind native catchers AND item Clickables: a CARD hit is not wired to CODE_HIDE by every prefab variant.
        dismissClickableBuffer.Clear();
        dismissPegBuffer.Clear();
        dismissScanBuffer.Clear();
        dismissSeenBuffer.Clear();
        widget.GetComponentsInChildren(true, dismissClickableBuffer);
        for (int i = 0; i < dismissClickableBuffer.Count; i++)
        {
            var clickable = dismissClickableBuffer[i];
            var element = ClickablePeg?.GetValue(clickable) as PegUIElement ?? clickable.GetComponent<PegUIElement>();
            if (element != null && dismissSeenBuffer.Add(element)) dismissScanBuffer.Add(element);
        }
        widget.GetComponentsInChildren(true, dismissPegBuffer);
        for (int i = 0; i < dismissPegBuffer.Count; i++)
        {
            var element = dismissPegBuffer[i];
            if (element != null && dismissSeenBuffer.Add(element)) dismissScanBuffer.Add(element);
        }
        for (int i = 0; i < dismissScanBuffer.Count; i++)
        {
            var element = dismissScanBuffer[i];
            if (dismissHandlers.ContainsKey(element)) continue;
            UIEvent.Handler handler = _ => {
                if (token != generation || done == null || scroll == null || clickedAt >= 0) return;
                clickedAt = Time.realtimeSinceStartup;
                log?.LogInfo("NATIVE_PREMIUM_CLICK match=" + receipt.MatchId + ";page=" + (page + 1) + ";control=" + element.name);
                try { scroll.Hide(false); }
                catch (Exception error) { log?.LogWarning("NATIVE_PREMIUM_HIDE_FAILED " + error.Message); }
            };
            element.AddEventListener(UIEventType.RELEASE, handler);
            dismissHandlers.Add(element, handler);
            added++;
            log?.LogInfo("NATIVE_PREMIUM_CONTROL match=" + receipt.MatchId + ";page=" + (page + 1) + ";control=" + element.name);
        }
        dismissClickableBuffer.Clear();
        dismissPegBuffer.Clear();
        dismissScanBuffer.Clear();
        dismissSeenBuffer.Clear();
        if (ready && dismissHandlers.Count > 0 && added == 0)
        {
            dismissSettledBound = true;
            nextDismissScanAt = now + 0.5f;
        }
        else
        {
            dismissSettledBound = false;
        }
    }

    private void AdvancePage(string reason, bool nativeHidden = false)
    {
        log?.LogInfo("NATIVE_PREMIUM_DISMISSED match=" + receipt.MatchId + ";page=" + (page + 1)
            + ";pages=" + pages.Length + ";reason=" + reason);
        DismissalCount++; lastDismissal = reason; lastMatch = receipt.MatchId;
        generation++;
        if (nativeHidden) { UnbindDismissInput(); scroll = null; widget = null; }
        else Cleanup();
        page++;
        if (page < pages.Length) { nextPage = true; nextPageFrame = Time.frameCount + 1; }
        else Finish();
    }

    internal void Update()
    {
        if (done == null) return;
        if (nextPage)
        {
            if (Time.frameCount < nextPageFrame) return;
            nextPage = false; began = Time.realtimeSinceStartup; ShowPage();
        }
        float now = Time.realtimeSinceStartup;
        BindDismissInput();
        if (!fallback && DismissReady)
        {
            if (readyAt < 0) readyAt = now;
            began = now;
        }
        if (!fallback && (clickedAt >= 0 && now - clickedAt >= 5f || readyAt >= 0 && now - readyAt >= 120f))
        {
            AdvancePage(clickedAt >= 0 ? "click-timeout" : "ready-timeout");
            return;
        }
        // Native Hide can destroy the widget before a missing callback; keep the short click recovery deadline.
        if (!fallback && clickedAt >= 0) return;
        // Even an unavailable/unclickable fallback must eventually release results.
        if (fallback && now - fallbackAt >= 120f) { Finish(); return; }
        if (!fallback && (widget == null || Time.realtimeSinceStartup - began >= 45f))
            Failed(new InvalidOperationException("Premium reward scroll lost or timed out."));
        if (!fallback || popup || !(NativeUIProbe.RewardContextReady || NativeUIProbe.GameplayRewardContextReady)) return;
        int token = generation;
        popup = DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "LOCAL_PREMIUM_REWARDS_" + receipt.MatchId, m_headerText = pages[0].Title.ToUpperInvariant(),
            m_text = string.Concat(receipt.TrackPaid.Select(paid => RewardTrackText.Describe(paid.Reward) + "\n")) + string.Join("\n", receipt.PremiumUnlocks.Select(item => LocalResultsReceipt.PremiumName(item.Premium) + " "
                + (SabberStoneCore.Model.Cards.FromId(item.Id)?.Name ?? item.Id) + " x" + item.Count))
                + "\n\nYour rewards are already saved.",
            m_showAlertIcon = false, m_responseDisplay = AlertPopup.ResponseDisplay.CANCEL,
            m_cancelText = NativeStrings.Get("GLOBAL_CONTINUE", "CONTINUE").ToUpperInvariant(), m_keyboardEscIsCancel = false,
            m_responseCallback = (response, _) => {
                if (token != generation || done == null || response != AlertPopup.Response.CANCEL) return;
                dialog = null; Finish();
            }
        }, (shown, _) => {
            if (token != generation || done == null) return false;
            dialog = shown; return true;
        }) == true;
    }

    private void Failed(Exception error)
    {
        log?.LogWarning("NATIVE_PREMIUM_FALLBACK match=" + receipt?.MatchId + ";" + error.Message);
        generation++;
        Cleanup(); fallback = true; fallbackAt = Time.realtimeSinceStartup;
    }
    private void Finish()
    {
        var completed = done;
        Retire(); completed?.Invoke();
    }
    public void Retire()
    {
        generation++; done = null;
        if (resultsHitbox != null) resultsHitbox.SetActive(resultsHitboxActive);
        resultsHitbox = null;
        Cleanup(); receipt = null; pages = Array.Empty<Page>();
        boundItems.Clear();
        page = 0; fallback = popup = nextPage = false;
    }
    private void UnbindDismissInput()
    {
        foreach (var handler in dismissHandlers)
            if (handler.Key != null) handler.Key.RemoveEventListener(UIEventType.RELEASE, handler.Value);
        dismissHandlers.Clear();
        boundDismissWidget = null;
        dismissSettledBound = false;
        nextDismissScanAt = 0f;
    }
    private void Cleanup()
    {
        UnbindDismissInput();
        try
        {
            if (scroll != null && SceneMgr.Get()?.GetMode() != SceneMgr.Mode.GAMEPLAY)
                UIContext.GetRoot()?.DismissPopup(scroll.gameObject);
        }
        catch (Exception error) { log?.LogWarning("NATIVE_PREMIUM_POPUP_CLEANUP " + error.Message); }
        try
        {
            // The native factory can throw in Show after its ready callback, before returning the widget.
            var owner = widget != null ? widget.gameObject : scroll?.GetComponentInParent<WidgetInstance>()?.gameObject ?? scroll?.gameObject;
            if (owner != null) UnityEngine.Object.Destroy(owner);
            if (dialog != null) dialog.Hide();
        }
        catch (Exception error) { log?.LogWarning("NATIVE_PREMIUM_CLEANUP " + error.Message); }
        finally { widget = null; scroll = null; dialog = null; }
    }
}
