using SabberStoneCore.Model;
using SabberStoneCore.Actions;

internal static class TitansAggregateProof
{
    internal static void Inventory()
    {
        var printed=Cards.All.Where(c=>c.Collectible&&(c.Id.StartsWith("TTN_")||c.Id.StartsWith("YOG_"))).OrderBy(c=>c.Id).ToArray();
        var missing=printed.Where(c=>!c.Implemented).Select(c=>c.Id+" "+c.Name).ToArray();
        var original=printed.Where(c=>(int)c.Set==1858).ToArray();
        Console.WriteLine($"TITANS historical set 1858: {original.Count(c=>c.Implemented)}/{original.Length}; prefix/reprint exceptions: {string.Join(", ",printed.Where(c=>(int)c.Set!=1858).Select(c=>c.Id))}");
        if(original.Length!=183)throw new Exception("TITANS historical set metadata drift");
        Console.WriteLine($"TITANS public collectible implementation: {printed.Length-missing.Length}/{printed.Length}");
        foreach(var id in missing)Console.WriteLine("MISSING "+id);
        if(printed.Length!=185||missing.Length!=0)throw new Exception("TITANS collectible implementation inventory incomplete");
    }
    internal static void Mechanics()
    {
        BonusEffectsProof.Run();
        ForgeProof.Run();IgnisWeaponProof.Run();IgnisBattlecryProof.Run();
        NativeTitansProof.Run();
        TitansMagneticProof.Run();TitansCardWaveOneProof.Run();TitansCardWaveTwoProof.Run();
        TitansCardWaveThreeProof.Run();TitansCardWaveFourProof.Run();TitansConductivityProof.Run();
        TitansDruidPaladinProof.Run();TitansClassWaveAProof.Run();TitansFinalSevenProof.Run();TitansHunterWarlockDemonHunterProof.Run();TitansPlagueProof.Run();TitansNeutralDiscoverProof.Run();TitansAnomalyProof.Run();
        Console.WriteLine("PASS TITANS aggregate native gameplay proofs");
    }
}
