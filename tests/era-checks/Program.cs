using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using static SabberStoneCore.Enums.FormatType;

const string usage = "EraChecks FORMAT [--decks] [--games] [--count N] [--seed N]";
int count = 200, seed = 1;
var checks = new HashSet<string>();
if (args.Length == 0) { Console.Error.WriteLine(usage); return 2; }
for (int i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--decks" or "--games": checks.Add(args[i]); break;
        case "--count" when i+1 < args.Length && int.TryParse(args[i+1], out count) && count > 0: i++; break;
        case "--seed" when i+1 < args.Length && int.TryParse(args[i+1], out seed): i++; break;
        default: Console.Error.WriteLine(usage); return 2;
    }
}
bool Run(string option) => checks.Count == 0 || checks.Contains(option);
var errors = new List<string>();
string decks = "-", games = "-";
void Check(string label, Action test)
{
    try { test(); }
    catch (Exception ex)
    {
        var cause = ex.GetBaseException();
        var method = new System.Diagnostics.StackTrace(cause).GetFrame(0)?.GetMethod();
        errors.Add($"{label} {cause.GetType().Name} {cause.Message} at {method?.DeclaringType?.Name}.{method?.Name}");
    }
}

Check("load", () =>
{
    var format = CampaignFormats.Select(args[0]);
    if (Run("--decks")) Check("decks", () => decks = CheckDecks(format));
    if (Run("--games"))
    {
        for (int i = 0; i < count; i++)
        {
            int gameSeed = unchecked(seed + i);
            var mode = format.HasWild && (gameSeed & 1) == 0 ? FT_WILD : FT_STANDARD;
            string label = $"game {mode} seed={gameSeed}";
            Check(label, () => Matches.Play(format, mode, gameSeed, message => errors.Add($"{label} {message}")));
        }
        games = count.ToString();
    }
});
Console.WriteLine($"{args[0]} {decks} {games} {errors.Count}");
foreach (string error in errors) Console.WriteLine(error.ReplaceLineEndings(" "));
return errors.Count == 0 ? 0 : 1;

string CheckDecks(CampaignFormat format)
{
    int total = 0;
    void Validate(string id, FormatType mode, CardClass hero, IEnumerable<string> ids, IReadOnlyDictionary<string,string[]> boards)
    {
        total++;
        if (!CampaignFormats.IsDeckLegal(format, mode, hero, ids, boards, out var reason))
            errors.Add($"deck {mode} {hero} {id} {reason}");
    }
    foreach (var mode in new[] { FT_STANDARD, FT_WILD }.Where(format.HasMode))
    {
        var opponents = format.OpponentsFor(mode);
        foreach (var hero in format.ClassEnums)
            if (!opponents.Any(d => d.Class == hero)) errors.Add($"deck {mode} {hero} missing opponent");
        foreach (var d in opponents) Validate(d.Id, mode, d.Class, d.MainCardIds(), d.SideboardMap());
    }
    var starters = new List<CardClass>();
    if (format.IsLatest && format.StarterDecks == format.Id)
    {
        foreach (var d in LocalDecks.PlayerCoreStarterDecks)
        {
            var hero = Cards.FromId(d.Hero).Class;
            starters.Add(hero);
            Validate(d.Id, FT_STANDARD, hero, d.CardIds, d.Sideboards);
        }
    }
    else foreach (var d in format.Starters)
    {
        starters.Add(d.Class);
        Validate(d.Id, FT_STANDARD, d.Class, d.MainCardIds(), d.SideboardMap());
    }
    foreach (var hero in format.ClassEnums)
        if (starters.Count(c => c == hero) != 1) errors.Add($"deck {hero} expected one starter");
    return total.ToString();
}
