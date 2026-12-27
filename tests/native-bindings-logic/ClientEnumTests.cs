internal static class ClientEnumTests
{
    // The same option in the two supported client lines: 37.2 added a member above it, so every later number moved up by one.
    private enum Option370 { SPECTATOR_OPEN_JOIN = 267, HAS_STARTED_A_DECK = 268 }
    private enum Option372 { SPECTATOR_OPEN_JOIN = 268, HAS_STARTED_A_DECK = 269 }

    internal static void Run()
    {
        if ((int)ClientEnum.Named<Option370>("SPECTATOR_OPEN_JOIN") != 267 || (int)ClientEnum.Named<Option372>("SPECTATOR_OPEN_JOIN") != 268)
            throw new Exception("A client enum member must take the number the running client gives its name.");
        string missing = null;
        try { ClientEnum.Named<Option370>("NOT_IN_THIS_CLIENT"); }
        catch (MissingFieldException error) { missing = error.Message; }
        if (missing == null || !missing.Contains("Option370") || !missing.Contains("NOT_IN_THIS_CLIENT"))
            throw new Exception("A name the client lacks must fail with the enum and the name, not fall back to another member.");
        Console.WriteLine("PASS client enum members resolve by name in both client lines");
    }
}
