using System;
using System.Collections.Generic;
using BepInEx.Logging;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// The client's own "Your Daily Quests" and "Your Weekly Quests" windows, once for each save the game opens.
internal static class NativeQuestNotice
{
    private const string Prefab = "QuestNotificationPopup.prefab:23a71f92e200b3243b16be8e4d42c0c8";   // QuestManager.QUEST_NOTIFICATION_PREFAB
    private const float CheckSeconds = 0.5f, ReadySeconds = 10f;
    private static readonly Queue<bool> pages = new Queue<bool>();   // true: the weekly quests
    private static ManualLogSource log;
    private static LocalProfile greeted;
    private static WidgetInstance widget;
    private static QuestNotificationPopup popup;
    private static float nextCheck, waited;

    internal static bool Active { get; private set; }

    internal static void Initialize(ManualLogSource logger) => log = logger;

    internal static void Update(LocalProfile profile, Func<bool> idle)
    {
        if (Active)
        {
            if (ReferenceEquals(greeted, profile)) Watch();
            else Retire();
            return;
        }
        if (profile == null || Time.realtimeSinceStartup < nextCheck) return;
        nextCheck = Time.realtimeSinceStartup + CheckSeconds;
        if (!ReferenceEquals(greeted, profile))
        {
            if (profile.WelcomePopupPending || !idle()) return;
            greeted = profile;
            pages.Clear();
            pages.Enqueue(false);
            pages.Enqueue(true);
        }
        if (pages.Count > 0 && idle()) Open(pages.Dequeue());
    }

    // Escape closes the window like a click; while it loads Escape does nothing.
    internal static bool CloseOnEscape()
    {
        if (!Active) return false;
        if (popup != null) popup.Hide();
        return true;
    }

    internal static bool OwnsInput(PegUIElement element) => Active && element != null && widget != null && element.transform.IsChildOf(widget.transform);

    private static void Open(bool weekly)
    {
        try
        {
            if (!NativeRewardTrack.Refresh()) { pages.Enqueue(weekly); return; }
            var quests = NativeQuestPage.Notice(weekly);
            if (quests.Quests.Count == 0) return;
            Active = true;
            popup = null;
            waited = 0f;
            var created = widget = WidgetInstance.Create(Prefab);
            created.RegisterReadyListener(_ => {
                if (!Active || !ReferenceEquals(widget, created)) return;
                try
                {
                    var window = created.GetComponentInChildren<QuestNotificationPopup>(true);
                    window.m_maxQuestsPerRow = Math.Max(window.m_maxQuestsPerRow, quests.Quests.Count);
                    window.Initialize(quests, () => Closed(created), false);
                    popup = window;
                    window.Show();
                }
                catch (Exception error) { Fail(error); }
            });
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Watch()
    {
        if (widget == null) { Closed(widget); return; }
        if (popup != null) return;
        if (Application.isFocused) waited += Math.Min(Time.unscaledDeltaTime, 0.1f);
        if (waited > ReadySeconds) Fail(new TimeoutException("The quest window did not load."));
    }

    private static void Closed(WidgetInstance closed)
    {
        if (!ReferenceEquals(widget, closed)) return;
        widget = null;
        popup = null;
        Active = false;
    }

    private static void Fail(Exception error)
    {
        log?.LogWarning("NATIVE_QUESTS window: " + error);
        Retire();
    }

    private static void Retire()
    {
        pages.Clear();
        var broken = widget;
        Closed(broken);
        if (broken != null) UnityEngine.Object.Destroy(broken.gameObject);
    }
}
