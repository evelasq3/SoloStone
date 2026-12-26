using System;
using BepInEx.Logging;
using HarmonyLib;

// The client shows a minion's Choose One options while the card is still in the hand, and takes its hand slot for a board slot.
// Above slot 5 it moves both options to the left, to keep them on screen beside a minion on the right edge. These hooks lend it a
// slot that keeps them centred, for that one call. They are optional: a miss logs one warning and leaves the stock layout.
internal static class NativeChooseOneLayout
{
    private const int LastCentredSlot = 5;

    internal static void Install(Harmony harmony, ManualLogSource log)
    {
        try
        {
            var original = AccessTools.Method(typeof(ChoiceCardMgr), "DisplaySubOptions")
                ?? throw new MissingMethodException("ChoiceCardMgr", "DisplaySubOptions");
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(NativeChooseOneLayout), nameof(UseCentredSlot)),
                finalizer: new HarmonyMethod(typeof(NativeChooseOneLayout), nameof(RestoreHandSlot)));
            ClientChecks.NoteSelfAdapting(original);
        }
        catch (Exception error) { log?.LogWarning("Choose One layout hook unavailable: " + error.Message); }
    }

    private static void UseCentredSlot(Card __0, out int __state)
    {
        __state = 0;
        if (__0 == null || !(__0.GetZone() is ZoneHand) || __0.GetZonePosition() <= LastCentredSlot) return;
        __state = __0.GetZonePosition();
        __0.SetZonePosition(LastCentredSlot);
    }

    // A finalizer also runs after an error, so the card never keeps the borrowed slot.
    private static void RestoreHandSlot(Card __0, int __state)
    {
        if (__state != 0) __0.SetZonePosition(__state);
    }
}
