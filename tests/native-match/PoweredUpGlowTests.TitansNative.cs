using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-native", ProofKind.PoweredUp)]
    internal static void TitansNative()
    {
        Scenario("TTN_751", (fixture, card, met) =>
        {
            // Possession of a forged printing is not a paid Forge action.
            fixture.Draw("TTN_042t");
            if (!met) return;
            var crusher = fixture.Draw("TTN_042");
            fixture.Process(ForgeCardTask.Any(fixture.Player,crusher));
            Check(ForgeCardTask.HasForged(fixture.Player), "owner Forge payment");
        }, (fixture, card) => PlayCardTask.Any(fixture.Player,card), (fixture, card) =>
        {
            if (fixture.Player.Choice == null) return false;
            for (int stage = 0; stage < 3; stage++)
            {
                Check(fixture.Player.Choice?.Choices.Count == 3, "Ignis offers three choices in each native stage");
                fixture.Process(ChooseTask.Pick(fixture.Player,fixture.Player.Choice.Choices.First()));
            }
            Check(fixture.Player.Choice == null, "Ignis native choice flow settles");
            return fixture.Player.HandZone.Any(c => IgnisWeaponRules.IsCrafted(c.Card));
        });
    }
}
