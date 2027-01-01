namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;

    internal static class MoreCounters
    {
        private static readonly (string Name, Func<Game, Controller, int> Read)[] Direct =
        {
            ("totems summoned", (g, c) => c.NumTotemSummonedThisGame),
            ("secrets played", (g, c) => c.NumSecretsPlayedThisGame),
            ("invocations", (g, c) => c[GameTag.INVOKE_COUNTER]),
            ("ritual attack", (g, c) => c.SeenCthun && g.IdEntityDic.TryGetValue(c.ProxyCthun, out var p) ? p[GameTag.ATK] - 6 : 0),
            ("hero power damage this game", (g, c) => c.NumHeroPowerDamageThisGame),
            ("bonus hero power damage", (g, c) => c.Hero.HeroPowerDamage),
            ("weapons equipped for bassist", (g, c) => FestivalHandRules.WeaponsEquippedCount(c)),
            ("secrets triggered", (g, c) => c[CombatRules.SecretTriggeredCount]),
            ("health restored this turn", (g, c) => HealingRules.RestoredHealthAmountThisTurn(c)),
            ("next launch discount", (g, c) => c[StarshipRules.LaunchCostDiscountTag]),
            ("starships launched", (g, c) => StarshipRules.LaunchedCount(c)),
            ("armor from hero power", (g, c) => c[FestivalHandRules.HeroPowerExtraArmor]),
            ("attack from hero power", (g, c) => c[FestivalHandRules.HeroPowerExtraAttack]),
            ("lightshows", (g, c) => c[FestivalHandRules.LightshowsCast]),
            ("Abyssal Curses received", (g, c) => c.Hero[(GameTag)31090]),
            ("asteroid bonus", (g, c) => c[(GameTag)35116]),
            ("libram discount", (g, c) => c[(GameTag)34801]),
            ("locations used", (g, c) => c[LocationRules.UsesThisGame]),
            ("excavations", (g, c) => ExcavateRules.Count(c)),
            ("mine tier", (g, c) => ExcavateRules.NextTier(c)),
            ("has forged", (g, c) => ForgeCardTask.HasForged(c) ? 1 : 0),
            ("waiting piles of bones", (g, c) => c[(GameTag)34942]),
            ("corpses spent this game", (g, c) => c[GameTag.CORPSES_SPENT_THIS_GAME]),
            ("jade golems", (g, c) => c.JadeGolem),
            ("chaotic tendrils", (g, c) => c[(GameTag)33903]),
            ("mana next turn", (g, c) => c[(GameTag)32810]),
            ("leylines cheaper", (g, c) => c[(GameTag)31120]),
            ("leylines again", (g, c) => c[(GameTag)31121]),
            ("leylines stronger", (g, c) => c[(GameTag)31122]),
            ("companion cost", (g, c) => c[(GameTag)31070]),
            ("companion 1", (g, c) => Set(c[(GameTag)31071])),
            ("companion 2", (g, c) => Set(c[(GameTag)31072])),
            ("companion 3", (g, c) => Set(c[(GameTag)31073])),
            ("coin replacement", (g, c) => c[(GameTag)32318] > 0 ? 1 : 0),
            ("void souls", (g, c) => c.PlayHistory.Count(p => p.SourceCard?.Id == "JAIL_732")),
            ("extra companions", (g, c) => c[(GameTag)31074]),
            ("time warp spent", (g, c) => c[(GameTag)33066]),
            ("non-Rogue hand entries", (g, c) => c[(GameTag)32703]),
        };

        // In training the row number told which card it is: always the top step.
        private static int Set(int card) => card > 0 ? 99 : 0;

        private enum H
        {
            Beasts, SpellMana, HealthChanges, PlayerSpells, Discoveries, DiscoveriesTurn, SpellsOnCharacters, LastOnEnemy, Schools,
            OwnTurnHits, OwnTurnDamage, OwnTurnHeroDamage, Holy, HolyTurn, Drawn, ArmorChanged, ArmorGained, SpellLastTurn, Dragons,
            Deaths, OneCost, AllSchools, NatureTurn, Outcasts, OldDeaths, LastSpell, ElementalTurns, PlayedSchools, SpellsOnFriends, Count
        }
        private static readonly string[] Told =
        {
            "beasts summoned", "mana spent on spells", "own-turn health changes", "completed player spells", "discoveries made",
            "discoveries this turn", "spells played on characters", "last spell played on an enemy", "spell schools used",
            "damage events on own turns", "damage taken on own turns", "hero damage during own turns", "holy spells cast",
            "holy spells cast this turn", "cards drawn after mulligan", "armor changed this turn", "armor gained on own turn",
            "spell cast on previous own turn", "dragon summons", "minions died this game", "one-cost cards played",
            "schools of all spells cast", "nature spells cast this turn", "outcast cards played",
            "death records before previous turn ended", "last completed player spell", "previous elemental turns",
            "schools of spells played", "spells played on friendly characters",
        };
        // the enemy's would tell of its hand or of a choice it made in secret
        private static readonly int[] Own = Enumerable.Range(0, Direct.Length)
            .Where(i => Direct[i].Name == "non-Rogue hand entries" || Direct[i].Name.StartsWith("companion ", StringComparison.Ordinal) && Direct[i].Name != "companion cost").ToArray();
        internal static readonly string[] Names = Direct.Select(d => d.Name).Concat(Told).ToArray();

        internal sealed class Pad
        {
            internal readonly int[][] k = { new int[Names.Length], new int[Names.Length] };
            private readonly int[][] h = { new int[(int)H.Count], new int[(int)H.Count] };
            internal readonly int[] Kept = new int[2];
            private readonly bool[] elemental = new bool[2];
            private readonly HashSet<long> spells = new HashSet<long>();
            private readonly List<(int side, long play, int mana)> paid = new List<(int, long, int)>();

            internal void Read(Game g, Controller me, Controller op, int[] slots, int first)
            {
                bool history = false;
                for (int i = first + Direct.Length; i < slots.Length && !history; i++) history = slots[i] >= 0;
                spells.Clear();
                paid.Clear();
                elemental[0] = elemental[1] = false;
                Kept[0] = Kept[1] = 0;
                bool started = false;
                for (int side = 0; side < 2; side++)
                {
                    var c = side == 0 ? me : op;
                    Array.Clear(h[side], 0, h[side].Length);
                    for (int i = 0; i < Direct.Length; i++) k[side][i] = Direct[i].Read(g, c);
                    if (side == 1) foreach (int i in Own) k[1][i] = 0;
                    if (!history) continue;
                    foreach (var play in c.PlayHistory)
                    {
                        if (play.SourceCard?.Type != CardType.SPELL) continue;
                        if (play.TargetCard?.Type == CardType.MINION || play.TargetCard?.Type == CardType.HERO) h[side][(int)H.SpellsOnCharacters]++;
                        if ((play.TargetCard?.Type == CardType.MINION || play.TargetCard?.Type == CardType.HERO) && play.TargetController == c.PlayerId) h[side][(int)H.SpellsOnFriends]++;
                        if (play.TargetCard != null && play.TargetController == c.Opponent.PlayerId) h[side][(int)H.LastOnEnemy] = 1;
                    }
                }
                if (!history)      // Standard's network heard of the Reborns only
                {
                    foreach (var f in g.HistoryFacts.Query.Reborns()) Kept[f.ControllerId == me.Id ? 0 : 1]++;
                    return;
                }
                Kept[0] = TurnQueueRules.StartingHand(me).Length + h[0][(int)H.SpellsOnFriends];
                for (int side = 0; side < 2; side++)
                    foreach (var e in (side == 0 ? me : op).GraveyardZone)
                        if (e.Card.IsSecret && e[GameTag.REVEALED] == 1 || side == 0 && e is Weapon w && w.ToBeDestroyed) Kept[side]++;
                foreach (var f in g.HistoryFacts.Query.Events<HistoryFact>())
                {
                    int side = f.ControllerId == me.Id ? 0 : 1;
                    var x = h[side];
                    bool now = f.Turn == g.Turn, own = f.ActiveControllerId == f.ControllerId;
                    switch (f)
                    {
                        case TurnStartedFact _:
                            started = true;
                            x[(int)H.SpellLastTurn] = x[(int)H.SpellLastTurn] >> 1;
                            x[(int)H.ElementalTurns] = elemental[side] ? x[(int)H.ElementalTurns] + 1 : 0;
                            elemental[side] = false;
                            h[1 - side][(int)H.OldDeaths] = h[1 - side][(int)H.Deaths];
                            break;
                        case CardPlayedFact p:
                            if (p.CardType == CardType.SPELL) spells.Add(p.PlayId);
                            if (side == 0 && p.DefinitionKnown && p.OriginKnown && !p.StartedInDeck)
                                Kept[0] += p.CardType == CardType.SPELL ? 1 : p.CardType != CardType.MINION ? 0 : Is(p, Race.DEMON) ? 2 : 1;
                            if (p.PaidCost == 1) x[(int)H.OneCost]++;
                            if (p.DefinitionKnown && Cards.FromAssetId(p.DbfId)[GameTag.OUTCAST] != 0) x[(int)H.Outcasts]++;
                            if (Is(p, Race.ELEMENTAL)) elemental[side] = true;
                            break;
                        case ManaSpentFact m:
                            if (m.ActionKind == HistoryPaymentKind.Play && m.RelatedPlayId != 0) paid.Add((side, m.RelatedPlayId, m.Mana));
                            break;
                        case MinionSummonedFact s:
                            if (s.EntityId <= 0 && s.FromPlayId <= 0) break;
                            if (Is(s, Race.BEAST)) x[(int)H.Beasts]++;
                            if (Is(s, Race.DRAGON)) x[(int)H.Dragons]++;
                            break;
                        case MinionDiedFact _: x[(int)H.Deaths]++; break;
                        case MinionRebornFact _: Kept[side]++; break;
                        case CardDiscardedFact _: if (side == 0) Kept[0]++; break;
                        case DiscoverCompletedFact _:
                            x[(int)H.Discoveries]++;
                            if (now) x[(int)H.DiscoveriesTurn]++;
                            break;
                        case HandEnteredFact e:
                            if (started && (e.EntryKind == HistoryHandEntryKind.Draw || e.EntryKind == HistoryHandEntryKind.TurnStartDraw)) x[(int)H.Drawn]++;
                            break;
                        case ArmorGainedFact a:
                            if (now) { x[(int)H.ArmorChanged] = 1; if (own) x[(int)H.ArmorGained] += a.Amount; }
                            break;
                        case HeroHealthChangedFact c:
                            if (own && c.Reason != HistoryHealthChangeReason.Payment) x[(int)H.HealthChanges]++;
                            break;
                        case DamageResolvedHistoryFact d:
                            if (d.VictimType != CardType.HERO) break;
                            var y = h[d.VictimControllerId == me.Id ? 0 : 1];
                            if (now && d.ArmorDamage > 0) y[(int)H.ArmorChanged] = 1;
                            if (d.ActiveControllerId != d.VictimControllerId || d.Amount <= 0) break;
                            y[(int)H.OwnTurnHits]++;
                            y[(int)H.OwnTurnDamage] += d.Amount;
                            y[(int)H.OwnTurnHeroDamage] += d.Amount;
                            break;
                        case SpellCastFact s:
                            Cast(g, s, x, now);
                            break;
                    }
                }
                foreach (var one in paid) if (spells.Contains(one.play)) h[one.side][(int)H.SpellMana] += one.mana;
                for (int side = 0; side < 2; side++)
                {
                    if ((side == 0 ? me : op) != g.CurrentPlayer) h[side][(int)H.SpellLastTurn] >>= 1;
                    Array.Copy(h[side], 0, k[side], Direct.Length, (int)H.Count);
                }
            }

            private static void Cast(Game g, SpellCastFact s, int[] x, bool now)
            {
                // the school of a Secret that nobody has seen would tell which one it is
                bool told = s.DefinitionKnown && s.SpellSchool > 0 && !View.NeverShown(g, Cards.FromAssetId(s.DbfId), s.EntityId);
                if (told) x[(int)H.Schools] = 1;
                if (s.Outcome != HistoryCastOutcome.Completed) return;
                if (told) x[(int)H.AllSchools] = 1;
                if (s.CasterKind != HistoryCastKind.Player) return;
                if (told) x[(int)H.PlayedSchools] = 1;
                x[(int)H.PlayerSpells]++;
                x[(int)H.LastSpell] = 1;
                x[(int)H.SpellLastTurn] |= 2;
                if (!told) return;
                if (s.SpellSchool == 5) { x[(int)H.Holy]++; if (now) x[(int)H.HolyTurn]++; }
                if (s.SpellSchool == 4 && now) x[(int)H.NatureTurn]++;
            }

            private static bool Is(HistoryCardFact f, Race race)
            {
                var races = f.Races;
                for (int i = 0; i < races.Count; i++) if (races[i] == race || races[i] == Race.ALL) return true;
                return false;
            }
        }
    }
}
