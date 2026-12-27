using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

internal static partial class Program
{
    private static void DarkmoonFxHistory()
    {
        DarkmoonPieceEffects();
        foreach (bool enemy in new[] { false, true })
        {
            var split = new[] { "DMF_254" };
            var empty = System.Array.Empty<string>();
            var (match, capture) = SogStart(enemy ? empty : split, enemy ? split : empty);
            SogComplete(match, capture);
            var sources = SogResolvedSources(match);
            Check(sources.Length == 1 && match.Game.IdEntityDic[sources[0]].Card.Id == "DMF_254",
                "Shattered C'Thun resolves after mulligan");
            SogAssertPresentation(match, capture, sources);
            capture.SerializeAll();
        }
        var forms = new (string Original, string Upgraded)[]
        {
            ("DMF_247", "DMF_247t"),
            ("DMF_248", "DMF_248t"),
            ("DMF_061", "DMF_061t"),
            ("DMF_730", "DMF_730t"),
            ("DMF_083", "DMF_083t"),
            ("DMF_090", "DMF_090t"),
            ("DMF_101", "DMF_101t"),
            ("DMF_105", "DMF_105t"),
            ("DMF_064", "DMF_064t"),
            ("DMF_244", "DMF_244t"),
            ("DMF_054", "DMF_054t"),
            ("DMF_184", "DMF_184t"),
            ("DMF_186", "DMF_186a"),
            ("DMF_517", "DMF_517a"),
            ("DMF_701", "DMF_701t"),
            ("DMF_703", "DMF_703t"),
            ("DMF_117", "DMF_117t"),
            ("DMF_118", "DMF_118t"),
            ("DMF_526", "DMF_526a"),
            ("DMF_073", "DMF_073t"),
            ("DMF_078", "DMF_078t"),
            ("DMF_080", "DMF_080t"),
            ("DMF_082", "DMF_082t"),
            ("DMF_124", "DMF_124t"),
            ("DMF_163", "DMF_163t"),
            ("DMF_174", "DMF_174t"),
            ("YOP_003", "YOP_003t"),
            ("YOP_011", "YOP_011t"),
            ("YOP_015", "YOP_015t"),
            ("YOP_025", "YOP_025t"),
            ("DMF_117t", "DMF_117t2"),
        };
        foreach (bool bot in new[] { false, true })
        for (int start = 0; start < forms.Length; start += 4)
        {
            var (match, capture) = AnimationMatch(botTurn: bot);
            var owner = match.Game.CurrentPlayer;
            foreach (var old in owner.HandZone.ToArray())
                owner.SetasideZone.Add(owner.HandZone.Remove(old));
            var group = forms.Skip(start).Take(4).ToArray();
            var hand = group.Select(pair => EngineEntity.FromCard(owner, Cards.FromId(pair.Original), zone: owner.HandZone)).ToArray();
            foreach (var held in hand.OfType<SabberStoneCore.Model.Entities.Minion>().Where(m => m.Card.Id == "DMF_248"))
            {
                held.AttackDamage = 6;
                held.BaseHealth = 5;
            }
            var source = EngineEntity.FromCard(owner, Cards.FromId("CORE_YOP_034"), zone: owner.HandZone);
            FlushFieldHistory(match);
            int cursor = capture.Packets.Count;
            InvokeProcess(match, PlayCardTask.Any(owner, source));
            FlushFieldHistory(match);
            var history = History(capture, cursor);
            for (int i = 0; i < hand.Length; i++)
            {
                var name = group[i].Upgraded;
                Check(owner.HandZone[i].Card.Id == name, "Corrupt in place " + name);
                var trigger = history.Single(r => r.HasPowerStart && r.PowerStart.Source == hand[i].Id
                    && r.PowerStart.TriggerKeyword == 1524).PowerStart;
                Check(trigger.HasEffectIndex && trigger.EffectIndex == 0, "Corrupt trigger slot " + name);
                Check((trigger.EffectCardId == "DMF_078") == (!bot && name.StartsWith("YOP_")),
                    "Races uses the shared Corrupt visual only in the visible hand " + name);
                var changes = history.Where(r => r.HasChangeEntity && r.ChangeEntity.Entity == hand[i].Id).ToArray();
                Check(bot ? changes.All(r => string.IsNullOrEmpty(r.ChangeEntity.Name))
                    : changes.Length == 1 && changes[0].ChangeEntity.Name == name, "Corrupt visibility " + name);
                if (!bot && name == "DMF_248t")
                {
                    var tags = changes.Single().ChangeEntity.Tags;
                    Check(TagValue(tags, SabberStoneCore.Enums.GameTag.ATK) == 6 &&
                        TagValue(tags, SabberStoneCore.Enums.GameTag.DURABILITY) == 5, "Felsteel preview includes hand buffs");
                }
            }
            var faults = NativeAdmission.ValidatePackets(capture.HistorySnapshots().Select(p =>
                (System.Collections.Generic.IReadOnlyList<PegasusGame.PowerHistoryData>)p.List));
            Check(!faults.Any(), "Corrupt native admission " + string.Join(", ", faults));
        }
    }

    private static void DarkmoonPieceEffects()
    {
        const string reformation = "test-shattered-reformation";
        var saved = NativeMatch.CardSubSpellPrefab;
        NativeMatch.CardSubSpellPrefab = (card, slot) => card == "DMF_254t3" && slot == 0 ? reformation : null;
        try
        {
            foreach (bool bot in new[] { false, true })
            {
                var (match, capture) = AnimationMatch(botTurn: bot);
                var owner = match.Game.CurrentPlayer;
                foreach (string id in new[] { "DMF_254t5", "DMF_254t7", "DMF_254t4", "DMF_254t4", "DMF_254t3" })
                {
                    owner.UsedMana = 0;
                    var source = EngineEntity.FromCard(owner, Cards.FromId(id), zone: owner.HandZone);
                    FlushFieldHistory(match);
                    int cursor = capture.Packets.Count;
                    InvokeProcess(match, PlayCardTask.Any(owner, source, id == "DMF_254t7" ? owner.BoardZone.Single() : null));
                    FlushFieldHistory(match);
                    var rows = History(capture, cursor);
                    if (id is "DMF_254t3" or "DMF_254t4")
                        Check(rows.Any(r => r.HasPowerStart && r.PowerStart.Source == source.Id &&
                            r.PowerStart.EffectCardId == (id == "DMF_254t3" ? "DMF_254" : "OG_161")), "Piece visual " + id);
                    int start = rows.FindIndex(r => r.HasSubSpellStart && r.SubSpellStart.SpellPrefabGuid == reformation);
                    Check((start >= 0) == (id == "DMF_254t3"), "Reformation only on the last distinct piece " + id);
                    if (start < 0) continue;
                    var scope = rows.Skip(start + 1).TakeWhile(r => !r.HasSubSpellEnd).ToList();
                    Check(scope.Count > 0 && scope[0].HasFullEntity && !scope.Any(r => r.HasSubSpellStart)
                        && scope.Any(r => r.HasShowEntity && (bot ? string.IsNullOrEmpty(r.ShowEntity.Name)
                            : r.ShowEntity.Name == "DMF_254"))
                        && scope.Any(r => r.HasHideEntity), "Reformation owns the deck target and preserves deck privacy");
                }
                capture.SerializeAll();
            }
        }
        finally { NativeMatch.CardSubSpellPrefab = saved; }
    }
}
