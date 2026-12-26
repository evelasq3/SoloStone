// SPDX-License-Identifier: AGPL-3.0-only
// Client-backed offline adventure regression tier consuming the shared C# inventory.
// Validates NativeMatch packet projection, Mulligan/choice contracts (cardinality, Coin exclusion, acknowledgement -> next legal input),
// Tavern host projection & exit invariants, Plague Lord checkpoints, and R1-R7 admission.
using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static partial class Program
{
    private static void AdventureRegressionNative()
    {
        NpcWorldJson.Parser ??= MiniJSON.Json.Deserialize;
        var defs = AdventureRegressionInventory.LoadCampaignDefinitions().ToDictionary(d => d.Id, StringComparer.Ordinal);
        var doc = AdventureRegressionInventory.Build(defs.Values);
        int before = admissionResults.Count;
        int checkedCases = 0;

        static RunEngine MakeEngine(RunDefinition def, RunDifficulty diff) =>
            new RunEngine(RunAdmission.Evaluate(def,
                id => Cards.TryFromId(id, out var card) && card.Implemented,
                id => Cards.TryFromId(id, out _), RunClassCards.ClassCards), difficulty: diff);

        var engines = new Dictionary<(string, RunDifficulty), RunEngine>();
        RunEngine GetEngine(string mode, RunDifficulty diff)
        {
            if (!engines.TryGetValue((mode, diff), out var e))
                engines[(mode, diff)] = e = MakeEngine(defs[mode], diff);
            return e;
        }

        // 1. Every chapter start (normal & heroic): verify R1-R7 + real NativeMatch Mulligan -> SendChoices -> Turn 1 OPTIONS -> R7.
        foreach (var c in doc.Cases.Where(x => x.Category == "chapter"))
        {
            var diff = c.Difficulty == "heroic" ? RunDifficulty.Heroic : RunDifficulty.Normal;
            var engine = GetEngine(c.Mode, diff);
            var chapter = engine.Definition.Chapter(c.ChapterId);
            var hero = c.Stage.Hero ?? chapter.FixedHeroId ?? engine.Definition.Classes[0].Hero;
            var cls = chapter.FixedClass ?? Cards.FromId(hero).Class.ToString();
            var starter = Enumerable.Repeat("CS2_231", 12).ToArray();
            RunLoadout loadout = null;
            if (c.Mode == "tombs-of-terror" && chapter.FixedHeroId == null)
            {
                var ex = TombsCampaign.Explorers.FirstOrDefault(e => e.Hero == hero) ?? TombsCampaign.Explorers[0];
                hero = ex.Hero;
                cls = ex.Class;
                loadout = new RunLoadout { HeroId = ex.Hero, HeroPowerId = ex.Powers[0], SignatureTreasureId = ex.Treasures[0] };
            }
            var run = engine.Start(cls, hero, c.RunSeed, chapterId: chapter.Id, loadout: loadout,
                starterDeck: chapter.FixedHeroId != null ? null : starter);
            var encounter = engine.NextEncounter(run, (_, _) => 0);
            var spec = encounter.ToSpec(engine.Definition);
            if (chapter.FixedHeroId == null)
            {
                spec.PlayerDeck = starter;
                spec.PlayerDeckSlotIds = null;
                spec.PlayerDeckEnchantments = null;
            }
            var (match, capture) = HeistAdmissionMatch(spec, first: 1, seed: c.MatchSeed);
            Check(match.Game.CurrentPlayer == match.Game.Player1, $"[{c.CaseId}] player 1 owns Turn 1");
            Check(capture.HistorySnapshots().Any(h => h.List.Count > 0), $"[{c.CaseId}] missing Turn 1 history packets");
            // Drive real NativeMatch Mulligan packet -> SendChoices -> Turn 1 AllOptions for encounters that do not skip Mulligan.
            if (!spec.SkipMulligan)
            {
                var mullCapture = new Capture();
                var dummyDeck = Enumerable.Repeat("CS2_182", 30).ToArray();
                var deck = new LocalDeck("AdvReg", "HERO_08", dummyDeck);
                var npcDeck = new LocalDeck("AdvRegNpc", "HERO_08", dummyDeck);
                var prevExt = LocalDecks.ExternalDecks;
                try
                {
                    LocalDecks.ExternalDecks = id => id == "adv-reg-h" ? deck : id == "adv-reg-b" ? npcDeck : prevExt?.Invoke(id);
                    var liveMull = new NativeMatch(mullCapture.Send, "adv-reg-h", "adv-reg-b", c.MatchSeed) {
                        Encounter = spec,
                        StartingPlayer = 1,
                    };
                    liveMull.Start();
                    var choicePkt = mullCapture.Packets.Select(p => p.Message).OfType<EntityChoices>()
                        .LastOrDefault(ch => ch.ChoiceType == (int)ChoiceType.MULLIGAN);
                    Check(choicePkt != null && choicePkt.Entities.Count == 3,
                        $"[{c.CaseId}] expected real NativeMatch MULLIGAN packet with 3 cards, got {choicePkt?.Entities.Count}");
                    foreach (int eid in choicePkt.Entities)
                        Check(liveMull.Game.IdEntityDic[eid].Card.Id != "GAME_005",
                            $"[{c.CaseId}] Coin leaked into NativeMatch MULLIGAN packet");
                    liveMull.SendChoices(choicePkt.Id, choicePkt.Entities.ToList());
                    var opts = mullCapture.Packets.Select(p => p.Message).OfType<AllOptions>().LastOrDefault();
                    Check(opts != null && opts.Options.Count > 0,
                        $"[{c.CaseId}] missing legal AllOptions packet after Mulligan acknowledgement");
                    int playIdx = opts.Options.FindIndex(o => o.Type_ == PegasusGame.Option.Type.POWER
                        && o.MainOption != null && o.MainOption.PlayError == 0
                        && liveMull.Game.IdEntityDic.TryGetValue(o.MainOption.Id, out var ent)
                        && ent.Card.Id == "CS2_231");
                    if (chapter.FixedHeroId == null)
                        Check(playIdx >= 0, $"[{c.CaseId}] controlled CS2_231 deck must offer a playable Wisp on Turn 1");
                    if (playIdx >= 0)
                    {
                        liveMull.SendOption(opts.Id, playIdx, 0, -1, 1);
                        Check(liveMull.Game.Player1.BoardZone.Any(m => m.Card.Id == "CS2_231"),
                            $"[{c.CaseId}] played Wisp missing from board after SendOption");
                    }
                    AdmitFixture("adv-reg-mulligan", c.ChapterId, 1, mullCapture.HistorySnapshots().ToArray(), liveMull.Game);
                }
                finally { LocalDecks.ExternalDecks = prevExt; }
            }
            AdmitFixture("adv-reg-chapter", c.ChapterId, 1, capture.HistorySnapshots().ToArray(), match.Game);
            checkedCases++;
        }

        // 2. Tavern cases (including both Bob and Bartendotron alternate hosts): use Stage.AddCards directly (no silent substitution).
        foreach (var c in doc.Cases.Where(x => x.Category == "tavern" && x.Mode == "dalaran-heist" && x.ChapterId == "dalaran-bank"))
        {
            var engine = GetEngine(c.Mode, RunDifficulty.Normal);
            var chapter = engine.Definition.Chapter(c.ChapterId);
            var run = engine.Start("MAGE", c.Stage.Hero, c.RunSeed, chapterId: chapter.Id,
                starterDeck: Enumerable.Repeat("CS2_182", 10).ToArray());
            foreach (var addId in c.Stage.AddCards ?? new List<string>()) run.AddCard(addId, passive: false);
            run.BossesDefeated = Math.Max(0, c.Stage.Round - 1);
            run.PendingTavernId = c.Stage.TavernId;
            var encounter = engine.NextEncounter(run, (_, _) => 0);
            var spec = encounter.ToSpec(engine.Definition);
            Check(spec.NpcHero == c.ExpectedHostCardId,
                $"[{c.CaseId}] expected tavern host {c.ExpectedHostCardId}, got {spec.NpcHero}");
            var (match, capture) = HeistAdmissionMatch(spec, first: 1, seed: c.MatchSeed);
            Check(match.Game.Player2.Hero.Card.Id == c.ExpectedHostCardId,
                $"[{c.CaseId}] match hero mismatch for tavern host");
            int turnBeforeEnd = match.Game.Turn;
            bool endedOk = match.Game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(match.Game.Player1));
            FlushFieldHistory(match);
            Check(endedOk && (match.Game.State == State.COMPLETE || match.Game.Turn > turnBeforeEnd || match.Game.CurrentPlayer != match.Game.Player1),
                $"[{c.CaseId}] Tavern end-turn did not complete or advance the encounter");
            AdmitFixture("adv-reg-tavern", c.ExpectedHostCardId, 1, capture.HistorySnapshots().ToArray(), match.Game);
            checkedCases++;
        }

        // 3. Plague Lord checkpoint cases: verify starting boss Health & R1-R7.
        foreach (var c in doc.Cases.Where(x => x.Category == "boss-checkpoint"))
        {
            var engine = GetEngine(c.Mode, RunDifficulty.Normal);
            var chapter = engine.Definition.Chapter(c.ChapterId);
            var boss = engine.Definition.Boss(c.Stage.Boss);
            var cpHero = c.Stage.Hero;
            var cpCls = chapter.FixedClass ?? engine.Definition.Classes[0].Class;
            RunLoadout cpLoadout = null;
            if (c.Mode == "tombs-of-terror" && chapter.FixedHeroId == null)
            {
                var ex = TombsCampaign.Explorers.FirstOrDefault(e => e.Hero == cpHero) ?? TombsCampaign.Explorers[0];
                cpHero = ex.Hero;
                cpCls = ex.Class;
                cpLoadout = new RunLoadout { HeroId = ex.Hero, HeroPowerId = ex.Powers[0], SignatureTreasureId = ex.Treasures[0] };
            }
            var run = engine.Start(cpCls, cpHero, c.RunSeed, chapterId: chapter.Id,
                loadout: cpLoadout, starterDeck: chapter.FixedHeroId != null ? null : Enumerable.Repeat("CS2_182", 12).ToArray());
            engine.AdvanceForTest(run, c.Stage.Round, c.Stage.Boss, Array.Empty<string>());
            run.CheckpointBossId = boss.Id;
            run.RemainingBossHealth = c.Stage.BossHealth;
            var encounter = engine.NextEncounter(run, (_, _) => 0);
            var spec = encounter.ToSpec(engine.Definition);
            Check(spec.NpcStartingHealth == c.Stage.BossHealth,
                $"[{c.CaseId}] expected checkpoint HP {c.Stage.BossHealth}, got {spec.NpcStartingHealth}");
            var (match, capture) = HeistAdmissionMatch(spec, first: 1, seed: c.MatchSeed);
            Check(spec.NpcHero == c.ExpectedHostCardId && match.Game.Player2.Hero.Card.Id == c.ExpectedHostCardId,
                $"[{c.CaseId}] expected checkpoint host {c.ExpectedHostCardId}, got spec={spec.NpcHero} match={match.Game.Player2.Hero.Card.Id}");
            Check(match.Game.Player2.Hero.Health == c.Stage.BossHealth,
                $"[{c.CaseId}] match boss HP mismatch: {match.Game.Player2.Hero.Health}!={c.Stage.BossHealth}");
            AdmitFixture("adv-reg-checkpoint", boss.Id, 1, capture.HistorySnapshots().ToArray(), match.Game);
            checkedCases++;
        }

        var fixtures = admissionResults.Skip(before).ToArray();
        Check(checkedCases > 0 && fixtures.All(f => f.Faults.Count == 0),
            "All inventory-driven adventure regression native-match fixtures must pass R1-R7.");
        Console.WriteLine($"PASS adventure regression native-match: cases={checkedCases} fixtures={fixtures.Length} R1-R7.");
    }
}
