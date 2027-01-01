using System;
using BepInEx.Logging;

internal static class NativeOptionsEra
{
    internal const string Id = "options.era", ObjectName = "SoloStoneEraOption";
    private static ManualLogSource log;
    private static UIBButton button;

    internal static bool Available => log != null && EraSwitch.Enabled;
    internal static void Initialize(ManualLogSource logger) { log = logger; }
    internal static bool Wanted() => NativeOptionsPace.Wanted() && EraSwitch.Enabled && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB;

    internal static void Attach(UIBButton plank)
    {
        NativeButtonKit.Fit(plank, 1f);
        plank.AddEventListener(UIEventType.RELEASE, _ => Open());
        button = plank;
        Sync();
    }

    internal static void Sync()
    {
        try
        {
            if (button != null && Wanted()) button.SetText(LocalUiText.Format("era.options", "Era: {0}", EraHistory.Tag(EraHistory.Active)));
        }
        catch (Exception error) { log?.LogWarning("OPTIONS_ERA sync: " + error.Message); }
    }

    private static void Open()
    {
        try
        {
            if (!Wanted()) return;
            NativeOptionsPanels.LeaveForPace();
            if (!NativeEraPicker.Open(NativeOptionsPanels.ReturnFromPace)) NativeOptionsPanels.ReturnFromPace();
        }
        catch (Exception error) { log?.LogWarning("OPTIONS_ERA open: " + error.Message); }
    }
}
