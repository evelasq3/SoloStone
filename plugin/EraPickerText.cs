internal static class EraPickerText
{
    internal static string StartTitle => LocalUiText.Get("era.pickertitle", "Choose your starting point");
    internal static string BeginLabel => LocalUiText.Get("era.beginjourneylabel", "BEGIN JOURNEY");
    internal static string Title => LocalUiText.Get("era.optionspickertitle", "Choose an era");
    internal static string SwitchEraHeader => LocalUiText.Get("era.optionsswitcheraheader", "Switch era");
    internal static string SwitchPatchHeader => LocalUiText.Get("era.optionsswitchpatchheader", "Switch patch");
    internal static string SwitchLabel => LocalUiText.Get("era.optionsswitchlabel", "SWITCH");
    internal static string CurrentLabel => LocalUiText.Get("era.optionscurrentlabel", "CURRENT ERA");
    internal static string PatchHeading => LocalUiText.Get("era.patchheading", "Choose a patch");
    internal static string ChooseEraLabel => LocalUiText.Get("era.chooseeralabel", "Choose Era");
    internal static string RelaunchBody => LocalUiText.Get("era.relaunchbody", "Restarting Hearthstone...");
    internal static string Confirm(string label) => LocalUiText.Format("era.confirm", "Switch to {0}?\n\nSoloStone will restart.", label);
}
