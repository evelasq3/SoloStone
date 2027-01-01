using System;
using System.Linq;
using UnityEngine;

internal static class EraSwitch
{
    private const float RetryAfter = 5f;
    private static Action<string> log;
    private static bool told;
    private static string saveId, moving, invitation;
    private static LocalProfile.PendingProfileWrite writing;
    private static Action written;
    private static float restartAt;

    internal static bool Enabled => saveId != null && LocalLadder.Profile != null;
    internal static bool Moving => moving != null;

    internal static void AfterBind(string id, Action<string> logger) { saveId = id; log = logger; }

    internal static string Request(string format)
    {
        if (!Enabled || Moving || writing != null) return LocalUiText.Get("era.moveFailed", "Could not switch patches.");
        if (format == EraHistory.Active) return null;
        string blocked = NativeProfileSelector.SwitchBlocker() ?? LocalLadder.Profile.MoveBlock;
        if (blocked != null) return blocked;
        try
        {
            var write = LocalLadder.Profile.BeginMoveTo(format == EraHistory.Today ? null : format);
            moving = format;
            log("ERA_MOVE from=" + EraHistory.Active + " to=" + format);
            Write(write, () => restartAt = 0);
            NativeEraPicker.ShowRestarting(format);
            return null;
        }
        catch (InvalidOperationException error) { return error.Message; }
    }

    internal static void Invite(string format)
    {
        if (EraHistory.IsLater(format)) invitation = format;
    }

    internal static void Update(Func<bool> idle)
    {
        if (writing?.Task.IsCompleted == true) Finish();
        if (Moving)
        {
            if (writing == null && Time.realtimeSinceStartup >= restartAt) Restart();
            return;
        }
        if (!Enabled || writing != null || NativePatchChanges.Open) return;
        var profile = LocalLadder.Profile;
        if (invitation == null && (told || profile.MissingFormat == null && profile.MovedFrom == null) || !idle()) return;
        if (!told && profile.MissingFormat != null)
        {
            if (Show(LocalUiText.Format("era.missing", "The patch {0} is no longer part of SoloStone. This save continues in today's game.", EraHistory.Number(profile.MissingFormat)), null))
                Acknowledge();
        }
        else if (!told && profile.MovedFrom != null) NativePatchChanges.Show(profile.MovedFrom == "" ? EraHistory.Today : profile.MovedFrom, Acknowledge);
        else if (invitation != null && Show(LocalUiText.Format("era.offer", "{0} is out. Move there?", EraHistory.Label(invitation)), invitation)) invitation = null;
    }

    private static void Acknowledge()
    {
        told = true;
        try { Write(LocalLadder.Profile.BeginAcknowledgeMove(), null); }
        catch (InvalidOperationException error) { log("ERA_ACKNOWLEDGE " + error.Message); }
    }

    private static void Write(LocalProfile.PendingProfileWrite write, Action done) { writing = write; written = done; }

    private static void Finish()
    {
        var write = writing;
        var done = written;
        writing = null;
        written = null;
        try { write.Owner.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult()); done?.Invoke(); }
        catch (Exception error)
        {
            write.Owner.AbortProfileWrite(write);
            log("ERA_WRITE " + error);
            if (!Moving) return;
            moving = null;
            NativeEraPicker.CloseRestarting();
            NativeProfileSelector.ShowError(error.Message);
        }
    }

    // The save is already at the new patch and this process has the old cards: nothing but the restart may follow.
    private static void Restart()
    {
        void Failed(string error) { log("ERA_RESTART " + error); restartAt = Time.realtimeSinceStartup + RetryAfter; }
        restartAt = float.MaxValue;
        try { NativeProfileSelector.Relaunch(saveId, Failed); }
        catch (Exception error) { Failed(error.Message); }
    }

    private static bool Show(string text, string target) => DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
        m_id = "LOCAL_SOLOSTONE_ERA_PROMPT", m_headerText = EraPickerText.ChooseEraLabel, m_text = text, m_showAlertIcon = false,
        m_responseDisplay = target == null ? AlertPopup.ResponseDisplay.OK : AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
        m_confirmText = EraPickerText.SwitchLabel, m_cancelText = NativeStrings.Get("GLOBAL_CANCEL", "Cancel"),
        m_okText = NativeStrings.Get("GLOBAL_OKAY", "OK"), m_keyboardEscIsCancel = true,
        m_responseCallback = (response, _) => {
            if (response != AlertPopup.Response.CONFIRM || target == null) return;
            string error = Request(target);
            if (error != null) NativeProfileSelector.ShowError(error);
        }
    }) == true;
}
