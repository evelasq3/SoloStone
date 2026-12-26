internal static class Program
{
    private static int Main(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--export-inventory" && i + 1 < args.Length)
            {
                AdventureRegressionInventory.ExportJson(args[i + 1]);
                return 0;
            }
            if (args[i] == "--batch-d-proof")
                return AdventureRegressionInventory.RunBatchDProof();
        }
        RunServiceTests.Run();
        TombsRunTests.Run();
        AdventureRegressionInventory.RunPublicCi();
        return 0;
    }
}
