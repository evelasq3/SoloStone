using EngineZone = SabberStoneCore.Enums.Zone;
using EngineState = SabberStoneCore.Enums.State;
using EngineUnknown = SabberStoneCore.Model.Entities.Unknown;
using EngineWeapon = SabberStoneCore.Model.Entities.Weapon;
using EngineMinion = SabberStoneCore.Model.Entities.Minion;
using EngineHero = SabberStoneCore.Model.Entities.Hero;
using EngineController = SabberStoneCore.Model.Entities.Controller;
using EngineGame = SabberStoneCore.Model.Game;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineCard = SabberStoneCore.Model.Card;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

public sealed class FairOptions
{
    public bool RemoveOpponentSecrets;
    public bool TrackOwnDeck;
    public bool MaterializeOwnDeckTriggers;
#if ENGINE_SOURCE
    internal OwnDeckLedger Observations;
#endif
    // Reply views only: the simulated replier's opponent is the bot, whose Secrets the bot itself placed and knows.
    internal bool KeepOpponentSecrets;
    // Reply outcome replay only: preserve the bot's own already-known Blademaster Okani choice (masked in policy search).
    internal bool KeepOpponentOkaniChoice;
    // Reply views only, own-deck-value: keep the simulated deck orders, so a card the line added is not sorted to the top by its new id.
    internal bool KeepDeckOrder;
    // AiFixes "carried-cards" (golden factory): the owner's own stored payload that its own hand/board host displays by
    // identity stays in the fair copy. Default false keeps every stored actor private (pre-fix behaviour).
    public bool ShowOwnCarriedCards;
    // AiFixes "death-held" (golden factory): an opponent card whose rules publicly name the minions it holds stays known.
    public bool ShowPublicCaptures;
    // AiFixes "death-chip" (golden factory): the search-free fallbacks score with the pilot's own evaluator. Null keeps the legacy one-ply score.
    public IStateEvaluator FallbackEvaluator;
    // Opt-in Unfair difficulty / diagnostic seam ONLY (default false): preserves full opponent hand, secrets, and deck order on a simulation clone.
    public bool UnfairFullInfo;
}

internal sealed class SimulationFailureException : Exception
{
    internal readonly BotAction Action;
    internal SimulationFailureException(BotAction action, Exception cause) : base("Speculative action failed.", cause) { Action = action; }
}

public interface IStateEvaluator
{
    double Evaluate(FairFacts facts);
}

// Snapshots contain values only, so an evaluator cannot walk back to a mutable engine game.
public sealed class FairCard
{
    public readonly int EntityId, Cost, Attack, Health, Damage, Armor, Durability, Position;
    public readonly string CardId;
    public readonly bool Unknown, Taunt, DivineShield, Frozen, Exhausted, GeneratedQuest;
    internal readonly bool HasAttachedEffects;
    // doomed-minions: carries a delayed self-destroy (see DoomedMinions); false off the board and for hidden cards.
    public readonly bool Doomed;
    public readonly CardType Type;
    public readonly IReadOnlyDictionary<GameTag, int> Tags;
    internal FairCard(IPlayable card)
    {
        Unknown = card is EngineUnknown; EntityId = Unknown ? 0 : card.Id; CardId = Unknown ? null : card.Card.Id;
#if ENGINE_SOURCE
        if (card.Card.IsQuest) {
            var origin = card;
            // Parallel quest components inherit their root's provenance; installation is not generation.
            for (int i = 0; i < 8 && origin[GameTag.DISPLAYED_CREATOR] != 0
                && card.Game.IdEntityDic.TryGetValue(origin[GameTag.DISPLAYED_CREATOR], out var parent)
                && !(parent is EngineUnknown) && QuestValue.IsQuest(parent.Card.Id); i++) origin = parent;
            GeneratedQuest = origin[GameTag.DISPLAYED_CREATOR] != 0
                || card.Game.HistoryFacts.Query.Discoveries().Any(f => f.EntityIdsKnown && f.SelectedEntityIds.Contains(origin.Id));
        }
#endif
        HasAttachedEffects = !Unknown && (card.AppliedEnchantments?.Count ?? 0) > 0;
        Type = card.Card.Type; Cost = card.Cost; Position = card.ZonePosition;
        var character = card as Character;
        Attack = character?.AttackDamage ?? (card as EngineWeapon)?.AttackDamage ?? 0;
        Health = character?.Health ?? 0; Armor = character?.Armor ?? 0; Damage = character?.Damage ?? 0;
        Durability = (card as EngineWeapon)?.Durability ?? 0;
#if ENGINE_SOURCE
        if (card is BoardObject location) Durability = location.Durability;
#endif
        Taunt = (card as EngineMinion)?.HasTaunt ?? false;
        DivineShield = (card as EngineMinion)?.HasDivineShield ?? false;
        Frozen = character?.IsFrozen ?? false; Exhausted = card[GameTag.EXHAUSTED] != 0;
        CantAttack = character?.CantAttack ?? false;
        CantAttackHeroes = character?.CantAttackHeroes ?? false;
        Stealth = character?.HasStealth ?? false; Immune = character?.IsImmune ?? false;
        AttacksThisTurn = character?.NumAttacksThisTurn ?? 0;
        AttackLimit = card[GameTag.MEGA_WINDFURY] > 0 ? 4 : character?.HasWindfury == true ? 2 : 1;
#if ENGINE_SOURCE
        Untouchable = (card as EngineMinion)?.Untouchable ?? false;
        RushOnly = (card as EngineMinion)?.AttackableByRush ?? false;
#endif
        var minion = card as EngineMinion;
        if (minion != null && card.Zone?.Type == EngineZone.PLAY) {
            PassiveCantAttack = IsPassiveNonAttacker(minion);
            Doomed = DoomedMinions.Of(minion);
            if (!minion.IsSilenced) Triggers = TriggerMeasures.For(card.Card.Id);
            if (minion.HasDeathrattle && !minion.IsSilenced && card.Power?.DeathrattleTask != null) {
                DeathValue = FairDeathValue.For(card.Card, card.Card);
                Death = DeathMeasures.For(card.Card, card.Card);
            }
            var effects = card.AppliedEnchantments;
            if (effects != null)
            {
                List<string> boardHeld = null;
                for (int i = 0; i < effects.Count; i++)
                {
#if ENGINE_SOURCE
                    // Carnivorous Cube (LOOT_161e) stores the publicly destroyed board minion's entity ID in TAG_SCRIPT_DATA_NUM_1.
                    // Summons TWO full-health printed copies on death; populate both legacy DeathValue and measured Death
                    // (which respects available board slots via DeckPlanEvaluator.MeasuredDeath).
                    if (!minion.IsSilenced && effects[i].Card.Id == "LOOT_161e")
                    {
                        int swallowedId = effects[i][GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (swallowedId > 0 && card.Game != null && card.Game.IdEntityDic.TryGetValue(swallowedId, out var swallowed)
                            && !(swallowed is EngineUnknown) && swallowed.Card.Type == CardType.MINION)
                        {
                            var copyBody = FairDeathValue.Body(swallowed.Card);
                            DeathValue = DeathValue.Plus(copyBody).Plus(copyBody);
                            var copyVec = DeathVector.Body(swallowed.Card);
                            var cubeNow = copyVec.Plus(copyVec);
                            var swallowedDr = swallowed.Card.Power?.DeathrattleTask != null
                                ? DeathMeasures.For(swallowed.Card, swallowed.Card) : null;
                            var cubeLater = swallowedDr != null
                                ? default(DeathVector).Plus(swallowedDr.Now, 1.3) : default(DeathVector);
                            var cubeMeasure = new FairDeathMeasure(cubeNow, cubeLater);
                            Death = Death == null ? cubeMeasure : Death.Plus(cubeMeasure);
                            if (boardHeld == null) boardHeld = new List<string>();
                            boardHeld.Add(swallowed.Card.Id);
                            continue;
                        }
                    }
#endif
                    if (effects[i].Power?.DeathrattleTask != null)
                    {
                        DeathValue = DeathValue.Plus(FairDeathValue.For(effects[i].Card, card.Card));
                        var granted = DeathMeasures.For(effects[i].Card, card.Card);
                        Death = Death == null ? granted : Death.Plus(granted);
                    }
                }
                if (boardHeld != null && boardHeld.Count > 0) Held = boardHeld.ToArray();
            }
            if (card[GameTag.REBORN] != 0 && card[GameTag.HAS_BEEN_REBORN] == 0) {
                RebornValue = FairDeathValue.Body(card.Card, 1);
                if (card.Card.Power?.DeathrattleTask != null) {
                    RebornDeathValue = FairDeathValue.For(card.Card, card.Card);
                    RebornDeath = DeathMeasures.For(card.Card, card.Card);
                }
            }
        }
#if ENGINE_SOURCE
        // Captured minions a held card brings back; the hand's privacy mask removes these enchantments from hidden hands.
        else if (!Unknown && (card.AppliedEnchantments?.Count ?? 0) > 0 && DeathMeasures.Holds(card.Card.Id)) {
            var held = new List<string>();
            foreach (var effect in card.AppliedEnchantments)
                if (effect.CapturedCard != null && effect.CapturedCard.Type == CardType.MINION) held.Add(effect.CapturedCard.Id);
            if (held.Count != 0) Held = held.ToArray();
        }
#endif
        Tags = new FairTags(card.NativeTags, card.Card.IsQuest ? card[GameTag.QUEST_PROGRESS] : 0, card.Card.IsQuest ? card[GameTag.QUEST_PROGRESS_TOTAL] : 0, card.Card.IsQuest);
    }
    public readonly FairDeathValue DeathValue, RebornValue, RebornDeathValue;
    // death-value (AiFixes): measured data for the same public effects; null when there is none. Only that flag reads them.
    public readonly FairDeathMeasure Death, RebornDeath;
    // trigger-value (AiFixes): measured printed event triggers of a working board minion; null when there are none. Only that flag reads them.
    public readonly FairTriggerMeasure[] Triggers;
    public readonly IReadOnlyList<string> Held;
    public readonly bool CantAttack, CantAttackHeroes, Stealth, Immune, Untouchable, RushOnly;
    internal readonly bool PassiveCantAttack;
    public readonly int AttacksThisTurn, AttackLimit;

    // A Deathrattle is priced on its own (BoardTotal), so it does not make the body an attacker: Brimstone Warden's Stone Golem.
    internal static bool IsPassiveNonAttacker(EngineMinion minion) =>
        minion.CantAttack && (minion.Card.CantAttack || minion[GameTag.CANT_ATTACK] != 0) && !minion.HasTaunt
        && (minion.IsSilenced || !ActiveText(minion.Power))
        && minion.AppliedEnchantments?.Any(effect => ActiveText(effect.Power)) != true;

    private static bool ActiveText(Power power) => power?.Trigger != null || power?.Aura != null;
}

// Value-only summaries of public card definitions; never execute tasks or inspect creator/payload identities.
public struct FairDeathValue
{
    public double Bodies, Attack, Health, Cost, Taunt, Shield, Cards, OpponentCards, Other;
    public bool Any => Bodies != 0 || Cards != 0 || OpponentCards != 0 || Other != 0;
    public FairDeathValue Plus(FairDeathValue b) => new FairDeathValue {
        Bodies = Bodies + b.Bodies, Attack = Attack + b.Attack, Health = Health + b.Health,
        Cost = Cost + b.Cost, Taunt = Taunt + b.Taunt, Shield = Shield + b.Shield,
        Cards = Cards + b.Cards, OpponentCards = OpponentCards + b.OpponentCards, Other = Other + b.Other };
    internal static FairDeathValue Body(SabberStoneCore.Model.Card c, int health = 0) => new FairDeathValue {
        Bodies = 1, Attack = c.ATK, Health = health > 0 ? health : c.Health, Cost = c.Cost,
        Taunt = c[GameTag.TAUNT] != 0 ? 1 : 0, Shield = c[GameTag.DIVINE_SHIELD] != 0 ? 1 : 0 };
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, FairDeathValue> definitions
        = new System.Collections.Concurrent.ConcurrentDictionary<string, FairDeathValue>(StringComparer.Ordinal);
    private static readonly Func<string, FairDeathValue> describe = Describe;
    // "Resummon this minion" enchantments bind the host at use; every other row is a pure function of the effect.
    internal static bool HostBound(string effectId) => definitions.GetOrAdd(effectId, describe).Bodies < 0;
    internal static FairDeathValue For(SabberStoneCore.Model.Card effect, SabberStoneCore.Model.Card host)
    {
        // Resummons use the printed body, not buffs, damage, Battlecry or granted Deathrattles.
        var value = definitions.GetOrAdd(effect.Id, describe);
        return value.Bodies < 0 ? Body(host) : value;
    }
    private static int Number(string value)
    {
        switch (value.ToLowerInvariant()) { case "a": case "an": case "one": return 1; case "two": return 2; case "three": return 3; }
        int n; return int.TryParse(value, out n) ? Math.Min(7, n) : 1;
    }
    private static FairDeathValue Describe(string id)
    {
        var card = SabberStoneCore.Model.Cards.FromId(id);
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text ?? "", "<[^>]+>|\\[x\\]", "")
            .Replace("\\n", " ").Replace("&", " ").Replace("#", "").Replace('_', ' ');
        text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
        int start = text.IndexOf("Deathrattle:", StringComparison.OrdinalIgnoreCase);
        if (start >= 0) text = text.Substring(start + "Deathrattle:".Length).Trim();
        if (text.Equals("Resummon this minion.", StringComparison.OrdinalIgnoreCase))
            return new FairDeathValue { Bodies = -1 }; // Cached template; For binds the public host definition.
        if (text.StartsWith("Summon", StringComparison.OrdinalIgnoreCase) && text.IndexOf("opponent", StringComparison.OrdinalIgnoreCase) >= 0)
            return new FairDeathValue { Other = -3 };
        // Recognise only simple standalone promises. Complex/conditional script text keeps the bounded fallback.
        var match = System.Text.RegularExpressions.Regex.Match(text,
            @"^Summon (a|an|one|two|three|[1-7]) random ([1-9])-Cost minions?\.$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success) {
            int n = Number(match.Groups[1].Value), cost = Number(match.Groups[2].Value);
            // shortcut: cost-sized vanilla body prior; use pool moments if random-summon decisions need finer pricing.
            return new FairDeathValue { Bodies = n, Attack = n * cost, Health = n * cost, Cost = n * cost };
        }
        match = System.Text.RegularExpressions.Regex.Match(text,
            @"^Summon (a|an|one|two|three|[1-7]) ([0-9]+)/([0-9]+) [^.]+\.$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success) {
            int n = Number(match.Groups[1].Value);
            var summon = card.Power?.DeathrattleTask as SabberStoneCore.Tasks.SimpleTasks.SummonTask;
            if (summon?.Card != null) {
                var body = Body(summon.Card); var result = new FairDeathValue();
                for (int i = 0; i < n; i++) result = result.Plus(body);
                return result;
            }
            return new FairDeathValue { Bodies = n, Attack = n * double.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                Health = n * double.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture), Taunt = text.IndexOf("Taunt", StringComparison.OrdinalIgnoreCase) >= 0 ? n : 0 };
        }
        match = System.Text.RegularExpressions.Regex.Match(text, @"^Draw (a|one|two|three|[1-7]) cards?\.$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success) return new FairDeathValue { Cards = Number(match.Groups[1].Value) };
        match = System.Text.RegularExpressions.Regex.Match(text,
            @"^Your opponent draws (a|one|two|three|[1-7]) cards?\.$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success) return new FairDeathValue { OpponentCards = Number(match.Groups[1].Value) };
        // Known drawbacks must not get the generic positive retained-effect premium.
        if (id == "FP1_001" || id == "CORE_FP1_001") return new FairDeathValue { Other = -5 };
        if (id == "FP1_029" || id == "CORE_FP1_029") return new FairDeathValue { OpponentCards = 1 };
        // shortcut: opaque/conditional effects retain a modest prior, not a claim about a sampled outcome.
        return new FairDeathValue { Other = 3 };
    }
}

public sealed class FairPlayer
{
    public readonly int PlayerId, Mana, BaseMana, MaxMana, ImbueCount, DeckCount;
    public readonly bool HeroDamageCappedToOne;
    public readonly bool HeroImmuneUntilNextTurn;
    public readonly CardClass Class;
    public readonly PlayState PlayState;
    public readonly FairCard Hero, HeroPower, Weapon;
    internal readonly int ResurrectionHealth;
    internal readonly int ManaSpent;
    internal readonly bool ComboActive;
    internal long EffectiveLife => (long)Hero.Health + Hero.Armor + ResurrectionHealth;
    public readonly IReadOnlyList<FairCard> Board, Hand, Locations, Auras, Quests, QuestEffects;
    // own-deck-value: deck cards this search added or improved. Simulated identities only: a masked real card stays out.
    public readonly IReadOnlyList<FairCard> DeckAdded, DeckUpgraded;
    public readonly IReadOnlyList<string> PendingQuestRewards;
    // Entity -> publicly completed quest ID; never the hidden reward definition.
    public readonly IReadOnlyDictionary<int, string> OpaqueQuestRewards;
    // Unknown opponent hand counts at the moments this player's simulated WC_030 Battlecries resolved without a confirmed WC_030e hit.
    public readonly IReadOnlyList<int> UnconfirmedMutanusUnknowns;
    internal FairPlayer(EngineController player, bool own = false, IReadOnlyDictionary<int, string> opaqueRewards = null,
        HashSet<int> deckRoot = null, IReadOnlyList<int> mutanusUnknowns = null)
    {
        UnconfirmedMutanusUnknowns = mutanusUnknowns == null || mutanusUnknowns.Count == 0 ? NoIds : Array.AsReadOnly(mutanusUnknowns.ToArray());
        List<FairCard> added = null, upgraded = null;
        if (deckRoot != null)
            foreach (var c in player.DeckZone) {
                if (c is EngineUnknown) continue;
                if (!deckRoot.Contains(c.Id)) (added ?? (added = new List<FairCard>())).Add(new FairCard(c));
                else if (c.AppliedEnchantments?.Count > 0) (upgraded ?? (upgraded = new List<FairCard>())).Add(new FairCard(c));
            }
        DeckAdded = added == null ? NoCards : Array.AsReadOnly(added.ToArray());
        DeckUpgraded = upgraded == null ? NoCards : Array.AsReadOnly(upgraded.ToArray());
        OpaqueQuestRewards = opaqueRewards == null || opaqueRewards.Count == 0 ? NoRewards : new ReadOnlyDictionary<int, string>(player.HandZone
            .Where(c => opaqueRewards.ContainsKey(c.Id)).ToDictionary(c => c.Id, c => opaqueRewards[c.Id]));
        PlayerId = player.PlayerId; Mana = player.RemainingMana; BaseMana = player.BaseMana;
#if ENGINE_SOURCE
        MaxMana = player[GameTag.MAXRESOURCES] > 0 ? Math.Min(99, player[GameTag.MAXRESOURCES]) : 10;
        ImbueCount = player[GameTag.IMBUE];
        HeroDamageCappedToOne = player.Hero.AppliedEnchantments != null && player.Hero.AppliedEnchantments.Any(e => e.Card.Id == "REV_504e");
        HeroImmuneUntilNextTurn = player.Hero.AppliedEnchantments != null && player.Hero.AppliedEnchantments.Any(e => e.Card.Id == "TRL_302e");
#else
        MaxMana = 10;
#endif
        ComboActive = player.IsComboActive;
        ManaSpent = player.TotalManaSpentThisGame;
        Class = player.BaseClass;
        OverloadOwed = player.OverloadOwed; OverloadLocked = player.OverloadLocked;
        // One pass over the secret zone, lists only on a hit: most players hold neither secrets nor quests.
        List<int> secretIds = null; List<FairCard> secretCards = null, quests = null;
        foreach (var c in player.SecretZone) {
            if (c.IsSecret) {
                (secretIds ?? (secretIds = new List<int>())).Add(c.Id);
                if (own) (secretCards ?? (secretCards = new List<FairCard>())).Add(new FairCard(c));
            }
            // Quests are revealed on installation, including the opponent's quests and parallel components.
            if (c.Card.IsQuest) (quests ?? (quests = new List<FairCard>())).Add(new FairCard(c));
        }
        SecretEntityIds = secretIds == null ? NoIds : Array.AsReadOnly(secretIds.ToArray());
        Secrets = secretCards == null ? NoCards : Array.AsReadOnly(secretCards.ToArray());
        Quests = quests == null ? NoCards : Array.AsReadOnly(quests.ToArray());
        List<FairCard> questEffects = null;
        var applied = player.AppliedEnchantments;
        if (applied != null)
            for (int i = 0; i < applied.Count; i++)
                if (QuestValue.IsPlayerEffect(applied[i].Card.Id)) (questEffects ?? (questEffects = new List<FairCard>())).Add(new FairCard(applied[i]));
        QuestEffects = questEffects == null ? NoCards : Array.AsReadOnly(questEffects.ToArray());
#if ENGINE_SOURCE
        // A full hand defers a publicly specified payout. Read only its public creator link, never queued card data.
        if (player.PendingQuestRewards.Count == 0) PendingQuestRewards = Array.Empty<string>();
        else {
            var publicQuests = player.SecretZone.Cast<IPlayable>().Concat(player.GraveyardZone)
                .Where(c => c.Card.IsQuest).ToDictionary(c => c.Id, c => QuestValue.For(c.Card.Id));
            PendingQuestRewards = Array.AsReadOnly(player.PendingQuestRewards.Select(r => {
                QuestValue.Recipe recipe; return publicQuests.TryGetValue(r.CreatorId, out recipe) ? recipe?.Reward : null;
            }).Where(id => id != null).ToArray());
        }
#else
        PendingQuestRewards = new string[0];
#endif
        DeckCount = player.DeckZone.Count; PlayState = player.PlayState;
        Hero = new FairCard(player.Hero); HeroPower = new FairCard(player.Hero.HeroPower);
        Weapon = player.Hero.Weapon == null ? null : new FairCard(player.Hero.Weapon);
        Board = Snapshot(player.BoardZone);
        Hand = Snapshot(player.HandZone);
#if ENGINE_SOURCE
        ResurrectionHealth = SabberStoneCore.Actions.CorpseRules.HeroResurrectionHealth(player);
        var locations = player.BoardZone.GetLocations();
        Locations = locations.Length == 0 ? NoCards : Array.AsReadOnly(locations.Select(c => new FairCard(c)).ToArray());
        var auras = player.SecretZone.Auras;
        Auras = auras.Count == 0 ? NoCards : Array.AsReadOnly(auras.Select(c => new FairCard(c)).ToArray());
#else
        Locations = new FairCard[0];
        Auras = new FairCard[0];
#endif
    }
    // Shared empties: immutable, and most snapshots have no secrets, quests, locations or auras.
    private static readonly IReadOnlyList<FairCard> NoCards = Array.AsReadOnly(new FairCard[0]);
    private static readonly IReadOnlyList<int> NoIds = Array.AsReadOnly(new int[0]);
    private static readonly IReadOnlyDictionary<int, string> NoRewards = new ReadOnlyDictionary<int, string>(new Dictionary<int, string>());
    private static IReadOnlyList<FairCard> Snapshot<T>(SabberStoneCore.Model.Zones.Zone<T> zone) where T : IPlayable
    {
        int count = zone.Count;
        if (count == 0) return NoCards;
        var cards = new FairCard[count];
        for (int i = 0; i < count; i++) cards[i] = new FairCard(zone[i]);
        return Array.AsReadOnly(cards);
    }
    public readonly int OverloadOwed, OverloadLocked;
    public readonly IReadOnlyList<FairCard> Secrets;
    public readonly IReadOnlyList<int> SecretEntityIds;
}

// Sorted arrays in place of SortedDictionary + ReadOnlyDictionary: same order and lookups, far fewer objects per snapshot card, no enum boxing on Mono.
internal sealed class FairTags : IReadOnlyDictionary<GameTag, int>
{
    private readonly int[] keys, values;
    public int Count { get; }
    internal FairTags(IEnumerable<KeyValuePair<GameTag, int>> native, int progress, int total, bool quest)
    {
        var k = new int[8]; var v = new int[8]; int n = 0;
        foreach (var pair in native) {
            if (n + 2 >= k.Length) { Array.Resize(ref k, k.Length * 2); Array.Resize(ref v, v.Length * 2); }
            k[n] = (int)pair.Key; v[n++] = pair.Value;
        }
        if (quest) {
            int pAt = Array.IndexOf(k, (int)GameTag.QUEST_PROGRESS, 0, n);
            if (pAt >= 0) v[pAt] = progress; else { k[n] = (int)GameTag.QUEST_PROGRESS; v[n++] = progress; }
            int tAt = Array.IndexOf(k, (int)GameTag.QUEST_PROGRESS_TOTAL, 0, n);
            if (tAt >= 0) v[tAt] = total; else { k[n] = (int)GameTag.QUEST_PROGRESS_TOTAL; v[n++] = total; }
        }
        Array.Sort(k, v, 0, n);
        keys = k; values = v; Count = n;
    }
    public bool TryGetValue(GameTag key, out int value)
    {
        int at = Array.BinarySearch(keys, 0, Count, (int)key);
        value = at >= 0 ? values[at] : 0; return at >= 0;
    }
    public bool ContainsKey(GameTag key) => Array.BinarySearch(keys, 0, Count, (int)key) >= 0;
    public int this[GameTag key] => TryGetValue(key, out int value) ? value : throw new KeyNotFoundException();
    public IEnumerable<GameTag> Keys { get { for (int i = 0; i < Count; i++) yield return (GameTag)keys[i]; } }
    public IEnumerable<int> Values { get { for (int i = 0; i < Count; i++) yield return values[i]; } }
    public IEnumerator<KeyValuePair<GameTag, int>> GetEnumerator() { for (int i = 0; i < Count; i++) yield return new KeyValuePair<GameTag, int>((GameTag)keys[i], values[i]); }
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
public sealed class FairFacts
{
    public readonly int Turn, CurrentPlayerId, DistinctFriendlyCharactersDamagedThisTurn, OpponentSecretCount;
    public readonly bool HealingDoesDamage;
    public readonly FairPlayer Own, Opponent;
    public readonly IReadOnlyDictionary<string, int> OwnDeckKnowledge;
    // Derived public bounds belong to this immutable snapshot, including the reversed reply perspective.
    internal long? OwnThreatBound, OpponentThreatBound;
    internal FairFacts(EngineGame game, EngineController owner, int opponentSecrets, IReadOnlyDictionary<string, int> ownDeck,
        IReadOnlyDictionary<int, string> opaqueRewards = null, Dictionary<int, HashSet<int>> deckRoots = null,
        IReadOnlyList<int> ownMutanus = null, IReadOnlyList<int> opponentMutanus = null)
    {
        Turn = game.Turn; CurrentPlayerId = game.CurrentPlayer.PlayerId;
        HashSet<int> ownRoot = null, opponentRoot = null;
        if (deckRoots != null) { deckRoots.TryGetValue(owner.PlayerId, out ownRoot); deckRoots.TryGetValue(owner.Opponent.PlayerId, out opponentRoot); }
        Own = new FairPlayer(owner, true, opaqueRewards, ownRoot, ownMutanus);
        Opponent = new FairPlayer(owner.Opponent, false, opaqueRewards, opponentRoot, opponentMutanus);
        OpponentSecretCount = opponentSecrets; OwnDeckKnowledge = ownDeck;
        HealingDoesDamage = owner.ControllerAuraEffects[GameTag.HEALING_DOES_DAMAGE] != 0;
#if ENGINE_SOURCE
        HealingDoesDamage |= owner.AppliedEnchantments?.Any(e => e.Card.Id == "CATA_301e") == true;
        HashSet<int> damaged = null;
        foreach (var f in game.HistoryFacts.Query.Damage(game.HistoryFacts.Query.ThisTurn))
            if (f.Amount > 0 && f.VictimControllerId == owner.Id) (damaged ?? (damaged = new HashSet<int>())).Add(f.VictimId);
        DistinctFriendlyCharactersDamagedThisTurn = damaged?.Count ?? 0;
#endif
    }
}

public sealed class BotAction : IEquatable<BotAction>
{
    public readonly PlayerTaskType Type;
    public readonly int Source, Target, ChooseOne, Position;
    private readonly int[] choiceIds;
    private readonly string choices;
    private BotAction(PlayerTask task)
    {
        Type = task.PlayerTaskType;
        Source = SourceId(task);
        Target = TargetId(task);
        ChooseOne = task.ChooseOne;
        Position = (task as PlayCardTask)?.ZonePosition ?? -1;
        choiceIds = task is ChooseTask pick ? pick.Choices.ToArray() : Array.Empty<int>();
        choices = choiceIds.Length == 0 ? "" : string.Join(",", choiceIds);
    }
    private static int SourceId(PlayerTask task) =>
        task.Source?.Id ?? (task.PlayerTaskType == PlayerTaskType.HERO_POWER ? task.Controller.Hero.HeroPower.Id
            : task.PlayerTaskType == PlayerTaskType.HERO_ATTACK ? task.Controller.Hero.Id : 0);
    private static int TargetId(PlayerTask task) =>
#if ENGINE_SOURCE
        task.ActionTarget?.Id ?? 0;
#else
        task.Target?.Id ?? 0;
#endif
    private bool Matches(PlayerTask task)
    {
        if (Type != task.PlayerTaskType || Source != SourceId(task) || Target != TargetId(task)
            || ChooseOne != task.ChooseOne || Position != ((task as PlayCardTask)?.ZonePosition ?? -1)) return false;
        if (!(task is ChooseTask pick)) return choiceIds.Length == 0;
        if (choiceIds.Length != pick.Choices.Count) return false;
        for (int i = 0; i < choiceIds.Length; i++)
            if (choiceIds[i] != pick.Choices[i]) return false;
        return true;
    }
    public static BotAction From(PlayerTask task) => new BotAction(task);
    public PlayerTask Resolve(IEnumerable<PlayerTask> legal)
    {
        if (legal == null) throw new ArgumentNullException(nameof(legal));
        PlayerTask match = null;
        if (legal is IReadOnlyList<PlayerTask> tasks)
        {
            for (int i = 0; i < tasks.Count; i++)
                FindMatch(tasks[i], ref match);
        }
        else
        {
            foreach (var task in legal)
                FindMatch(task, ref match);
        }
        return match ?? throw new InvalidOperationException("Sequence contains no matching element");
    }

    private void FindMatch(PlayerTask task, ref PlayerTask match)
    {
        if (!Matches(task)) return;
        if (match != null) throw new InvalidOperationException("Sequence contains more than one matching element");
        match = task;
    }
    public bool Equals(BotAction other) => other != null && Type == other.Type && Source == other.Source
        && Target == other.Target && ChooseOne == other.ChooseOne && Position == other.Position && choices == other.choices;
    public override bool Equals(object obj) => Equals(obj as BotAction);
    public string WithoutPosition => $"{Type}:{Source}:{Target}:{ChooseOne}:{choices}";
    public override int GetHashCode() => ToString().GetHashCode();
    public override string ToString() => $"{Type}:{Source}:{Target}:{ChooseOne}:{Position}:{choices}";
}

// A fair view fails closed on hidden history. Debug engines wrap task failures in TaskException, so search
// boundaries must recognise the private-history cause anywhere in the chain (live 2026-10-26: EDR_251).
internal static class FairHistory
{
    internal static bool IsPrivate(Exception error)
    {
        for (var e = error; e != null; e = e.InnerException)
            if (e is NotSupportedException && e.Message.StartsWith("Private historical ", StringComparison.Ordinal)) return true;
        return false;
    }
    internal static string PrivateCause(Exception error)
    {
        for (var e = error; e != null; e = e.InnerException)
            if (e is NotSupportedException && e.Message.StartsWith("Private historical ", StringComparison.Ordinal)) return e.Message;
        return error.Message;
    }
}
internal sealed class PrivateDiscardTally
{
    private int applied, discarded; private string first;
    internal int Applied => Volatile.Read(ref applied);
    internal int Discarded => Volatile.Read(ref discarded);
    internal string First => first;
    private int reported;
    internal bool TryReport() => Interlocked.Exchange(ref reported, 1) == 0;
    internal void Apply() => Interlocked.Increment(ref applied);
    internal void Discard(Exception error)
    {
        if (Interlocked.Increment(ref discarded) == 1) first = FairHistory.PrivateCause(error);
    }
}
// The planner gets this sealed view, never an authoritative EngineGame or a foreign PlayerTask.
public sealed class FairBotState
{
    // Only effects created by this player's known cards can add their identity to a fair search key.
    // carried-reuse: what the bot's own entity-reference hosts carry. A payload hidden from this view reads as its masked definition.
    internal string OwnCarriedKey()
    {
#if ENGINE_SOURCE
        var bot = Bot;
        var b = new System.Text.StringBuilder();
        foreach (var host in bot.HandZone.Cast<IPlayable>().Concat(bot.BoardZone.Slots)) {
            if (host == null || !SabberStoneCore.Actions.PayloadRules.ReferencesEntity(host.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)) continue;
            if (game.IdEntityDic.TryGetValue(host[GameTag.TAG_SCRIPT_DATA_NUM_1], out var payload)) b.Append(host.Id).Append('=').Append(payload.Card.Id).Append(',');
        }
        return b.ToString();
#else
        return "";
#endif
    }
    // UnfairFullInfo continuation reuse depends on exact ordered decks on both sides (e.g. after random deck insertions like Garrote).
    internal string UnfairExactDeckOrderKey()
    {
        if (!unfairFullInfo) return "";
        var b = new System.Text.StringBuilder();
        var opp = Bot == game.Player1 ? game.Player2 : game.Player1;
        foreach (var p in new[] { Bot, opp }) {
            b.Append(p.PlayerId).Append(':');
            foreach (var c in p.DeckZone)
                b.Append(c.Id).Append('=').Append(c.Card.Id).Append(',');
            b.Append(';');
        }
        return b.ToString();
    }
    // False for a spell that stays in play, such as a Sigil or Quest.
    internal bool InGraveyard(int id) => game.IdEntityDic.TryGetValue(id, out var card) && card.Zone?.Type == EngineZone.GRAVEYARD;
    // A spell in play that the facts do not show, such as a Sigil or an objective: its effect is still to come.
    internal bool WaitsUnseen(int id) => game.IdEntityDic.TryGetValue(id, out var card) && card.Zone?.Type == EngineZone.SECRET
        && !Facts.Own.Secrets.Concat(Facts.Own.Quests).Concat(Facts.Own.Auras).Any(c => c.EntityId == id);
    internal string OwnVisibleEffectsKey()
    {
#if ENGINE_SOURCE
        var bot = Bot;
        var hosts = new IEntity[] { bot, bot.Hero, bot.Hero.HeroPower, bot.Hero.Weapon, bot.Opponent, bot.Opponent.Hero, bot.Opponent.Hero.HeroPower, bot.Opponent.Hero.Weapon }
            .Concat(bot.BoardZone.Slots.Cast<IEntity>()).Concat(bot.Opponent.BoardZone.Slots.Cast<IEntity>())
            .Concat(bot.HandZone.Cast<IEntity>()).Concat(bot.SecretZone.Cast<IEntity>())
            .Concat(bot.GraveyardZone.Cast<IEntity>()).Concat(bot.Opponent.GraveyardZone.Cast<IEntity>()).Where(e => e != null);
        var effects = new List<string>();
        foreach (var host in hosts.Where(e => !(e is EngineUnknown)))
        foreach (var effect in host.AppliedEnchantments ?? Enumerable.Empty<Enchantment>())
        {
            var creator = effect.Creator;
            if (creator == null || creator is EngineUnknown || creator.Controller.PlayerId != owner) continue;
            var zone = creator.Zone?.Type;
            if (zone != EngineZone.PLAY && zone != EngineZone.GRAVEYARD && zone != EngineZone.HAND) continue;
            effects.Add(host.Id + ":" + effect.Card.Id + ":" + creator.Id);
        }
        return string.Join(",", effects.OrderBy(x => x, StringComparer.Ordinal));
#else
        return "";
#endif
    }
    internal Action<string> FaultReporter;
    // Shared by every state of one decision: how many simulated actions applied, and how many a fair view discarded as private history.
    private PrivateDiscardTally discards;
    internal int AppliedCount => discards?.Applied ?? 0;
    // A decision whose every simulated action was discarded as private history has not been searched at all; say so (#81).
    internal void ReportAllDiscarded()
    {
        if (discards != null && discards.Discarded > 0 && discards.Applied == 0 && discards.TryReport())
            FaultReporter?.Invoke("private-history-all-discarded discarded=" + discards.Discarded + " error=" + discards.First);
    }
    // Card.HistoryDisplay targets that render a stored card's identity in its host's text.
    private static readonly GameTag[] DisplayTags = { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, (GameTag)2921 }; // 2921 = TAG_SCRIPT_DATA_NUM_6 (absent from the vendor engine DLL)
    internal void ReportFault(SimulationFailureException error) =>
        FaultReporter?.Invoke("simulation-fault action=" + error.Action + " error=" + error.InnerException);
    private static readonly IReadOnlyDictionary<int, string> EmptyOpaqueRewards = new Dictionary<int, string>();
    private static readonly int[] EmptyMutanus = Array.Empty<int>();
    private int[] ownMutanusUnknowns = EmptyMutanus, opponentMutanusUnknowns = EmptyMutanus;
    private FairBotState InheritReporter(FairBotState state, IReadOnlyDictionary<int, int> ids = null)
    {
        state.FaultReporter = FaultReporter;
        state.discards = discards;
        state.fallbackEvaluator = fallbackEvaluator;
        state.sampledBranchIds = state.sampledBranchIds ?? sampledBranchIds;
        state.replySourceIds = ids == null ? replySourceIds : ids.ToDictionary(p => p.Value, p => p.Key);
        state.deckRoots = ids == null ? deckRoots : deckRoots?.ToDictionary(p => p.Key,
            p => new HashSet<int>(p.Value.Where(ids.ContainsKey).Select(id => ids[id])));
        if (state.owner == owner)
        {
            state.ownMutanusUnknowns = ownMutanusUnknowns;
            state.opponentMutanusUnknowns = opponentMutanusUnknowns;
        }
        else
        {
            state.ownMutanusUnknowns = opponentMutanusUnknowns;
            state.opponentMutanusUnknowns = ownMutanusUnknowns;
        }
        if (opaqueQuestRewards.Count == 0)
            state.opaqueQuestRewards = EmptyOpaqueRewards;
        else
        {
            var rewards = ids == null ? opaqueQuestRewards : opaqueQuestRewards.Where(p => ids.ContainsKey(p.Key))
                .ToDictionary(p => ids[p.Key], p => p.Value);
            state.opaqueQuestRewards = rewards.Count == 0
                ? EmptyOpaqueRewards
                : rewards.Where(p => state.game.IdEntityDic.TryGetValue(p.Key, out var card)
                    && card.Zone?.Type == EngineZone.HAND).ToDictionary(p => p.Key, p => p.Value);
        }
        return state;
    }
    private IReadOnlyDictionary<int, string> opaqueQuestRewards = EmptyOpaqueRewards;
    private IReadOnlyDictionary<int, int> replySourceIds;
    // own-deck-value: each player's deck slots, by PlayerId, when the root view was built. Reply views keep them across the owner flip.
    private Dictionary<int, HashSet<int>> deckRoots;
    private IStateEvaluator fallbackEvaluator;
    // The search-free policies (BoundedFallbackJob, FastFinish) value a state here, so a clock cut plays by the same rules as the search.
    internal IStateEvaluator FallbackEvaluator => fallbackEvaluator;
    internal bool FallbackUsesEvaluator => fallbackEvaluator != null;
    internal double FallbackValue(bool zeroDoomed = false) => fallbackEvaluator != null ? fallbackEvaluator.Evaluate(Facts) : Evaluate(zeroDoomed);
    private readonly EngineGame game;
    internal EngineGame FingerprintGame => game;
#if ENGINE_SOURCE
    internal SeatMemory Memory;
    internal BotAction[] NeuralActions;
#endif
    private readonly int owner;
    private readonly DeckStyle style;
    private readonly int opponentSecretCount;
    private readonly int[] opponentSecretSlots;
    private readonly IReadOnlyDictionary<string, int> ownDeckKnowledge;
    private readonly bool materializeOwnDeckTriggers;
    private readonly bool unfairFullInfo;
    public bool IsUnfairFullInfo => unfairFullInfo;
    internal BotAction RewindKeep { get; }
    private EngineController Bot => game.Player1.PlayerId == owner ? game.Player1 : game.Player2;
    private FairBotState(EngineGame game, int owner, DeckStyle style, BotAction rewindKeep = null,
        int opponentSecretCount = 0, IReadOnlyDictionary<string, int> ownDeckKnowledge = null, bool materializeOwnDeckTriggers = false,
        int[] opponentSecretSlots = null, bool unfairFullInfo = false)
    {
        this.game = game; this.owner = owner; this.style = style; RewindKeep = rewindKeep;
        this.opponentSecretCount = opponentSecretCount;
        this.opponentSecretSlots = opponentSecretSlots ?? Array.Empty<int>();
        this.materializeOwnDeckTriggers = materializeOwnDeckTriggers;
        this.unfairFullInfo = unfairFullInfo;
        this.ownDeckKnowledge = ownDeckKnowledge ?? new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(StringComparer.Ordinal));
    }
    public static FairBotState Create(EngineGame source, int owner, int artificialSeed, DeckStyle style, FairOptions options = null)
        => CreateCore(source, owner, artificialSeed, style, options, false);
    // Bound the optional public-hand reconstruction, never the ability to make a move.
    // These are work bounds for the root-state scans, not a deadline. Past 8,192 history facts or 65,536 packet entries
    // the opponent-hand reconstruction is skipped (the hand stays unknown); past 8,192 facts the Secret-coverage check
    // also reports "incomplete" instead of certifying anything. The bot keeps searching and moving either way.
    internal const int RootHistoryLimit = 8192;
    internal const int RootPacketHistoryLimit = 65536;
#if ENGINE_SOURCE
    // Match TombsBossPhases' stored payload keys.
    internal const int TombsPhaseKey = 19021, TombsPhaseCardKey = 19022;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EngineGame, object> historyLimitLogged
        = new System.Runtime.CompilerServices.ConditionalWeakTable<EngineGame, object>();
    internal static Action<string> HistoryLimitLog = message => Console.Error.WriteLine(message);
#endif
    private static FairBotState CreateCore(EngineGame source, int owner, int artificialSeed, DeckStyle style, FairOptions options, bool exact)
        => CreateCore(source, owner, artificialSeed, style, options, exact, null, out _);
    private static FairBotState CreateCore(EngineGame source, int owner, int artificialSeed, DeckStyle style, FairOptions options,
        bool exact, HashSet<int> sourceSampledBranches, out Dictionary<int, int> replyIds)
    {
        replyIds = null;
        var sampledBranches = new HashSet<int>(sourceSampledBranches ?? Enumerable.Empty<int>());
#if ENGINE_SOURCE
        bool reconstructHand = source.HistoryFacts.RecordCount <= RootHistoryLimit
            && (source.PowerHistory?.Full.Count ?? 0) <= RootPacketHistoryLimit;
        if (!exact && !reconstructHand) lock (historyLimitLogged) {
            if (!historyLimitLogged.TryGetValue(source, out _)) {
                historyLimitLogged.Add(source, new object());
                HistoryLimitLog?.Invoke("fair-hand-knowledge-limit facts=" + source.HistoryFacts.RecordCount
                    + " packets=" + (source.PowerHistory?.Full.Count ?? 0) + "; opponent hand reconstruction skipped");
            }
        }
#endif
        BotAction keep = null;
        var chooser = source.Player1.PlayerId == owner ? source.Player1 : source.Player2;
        if (chooser.PlayerId != owner) throw new ArgumentOutOfRangeException(nameof(owner));
        var known = new Dictionary<string, int>(StringComparer.Ordinal);
        var originals = new Dictionary<string, int>(StringComparer.Ordinal);
        var sampledCosts = new Dictionary<string, List<int?>>(StringComparer.Ordinal);
        var retained = new List<string>();
        // Controller.Opponent initializes a serialized cache; do not touch it on the authoritative game.
        var opponent = chooser == source.Player1 ? source.Player2 : source.Player1;
        int secretCount = opponent.SecretZone.Count(card => card.IsSecret);
        if (!exact && options?.UnfairFullInfo == true)
        {
#if ENGINE_SOURCE
            if (chooser.Choice?.ChoiceAction == ChoiceAction.REWIND)
                keep = BotAction.From(ChooseTask.Pick(chooser, source.Rewind.KeepEntityId));
            var unfairCopy = source.CloneForSimulation(artificialSeed);
            unfairCopy.MarkSearchCopy();
            var unfairChooser = unfairCopy.Player1.PlayerId == owner ? unfairCopy.Player1 : unfairCopy.Player2;
            foreach (var c in unfairChooser.DeckZone)
                if (!(c is EngineUnknown))
                    known[c.Card.Id] = (known.TryGetValue(c.Card.Id, out int cnt) ? cnt : 0) + 1;
            var unfairState = new FairBotState(unfairCopy, owner, style, keep, secretCount,
                new ReadOnlyDictionary<string, int>(new SortedDictionary<string, int>(known, StringComparer.Ordinal)),
                options.MaterializeOwnDeckTriggers, Array.Empty<int>(), unfairFullInfo: true);
            unfairState.fallbackEvaluator = options.FallbackEvaluator;
            unfairState.discards = new PrivateDiscardTally();
            if (options.TrackOwnDeck)
                unfairState.deckRoots = new[] { unfairCopy.Player1, unfairCopy.Player2 }.ToDictionary(p => p.PlayerId, p => new HashSet<int>(p.DeckZone.Select(c => c.Id)));
            unfairState.sampledBranchIds = sampledBranches;
            return unfairState;
#else
            int unfairCloneIdx = source.NextCloneIndex;
            EngineGame unfairCopy;
            try { unfairCopy = source.Clone(logging:false, resetRandomSeed:true, history:false); }
            finally { source.NextCloneIndex = unfairCloneIdx; }
            unfairCopy.SetRandomSeed(artificialSeed);
            var unfairChooser = unfairCopy.Player1.PlayerId == owner ? unfairCopy.Player1 : unfairCopy.Player2;
            foreach (var c in unfairChooser.DeckZone)
                if (!(c is EngineUnknown))
                    known[c.Card.Id] = (known.TryGetValue(c.Card.Id, out int cnt) ? cnt : 0) + 1;
            var unfairState = new FairBotState(unfairCopy, owner, style, keep, secretCount,
                new ReadOnlyDictionary<string, int>(new SortedDictionary<string, int>(known, StringComparer.Ordinal)),
                false, Array.Empty<int>(), unfairFullInfo: true);
            unfairState.fallbackEvaluator = options.FallbackEvaluator;
            unfairState.discards = new PrivateDiscardTally();
            return unfairState;
#endif
        }
#if ENGINE_SOURCE
        if (!exact && options != null && (options.TrackOwnDeck || options.MaterializeOwnDeckTriggers))
        {
            options.Observations = OwnDeckLedger.Observe(source, chooser, options.Observations);
            known = options.Observations.Sample(source, chooser, artificialSeed, retained, originals, sampledCosts);
        }
        if (chooser.Choice?.ChoiceAction == ChoiceAction.REWIND)
            keep = BotAction.From(ChooseTask.Pick(chooser, source.Rewind.KeepEntityId));
        // Own Secrets are the bot's own knowledge: the golden path (TrackOwnDeck) keeps them live in the clone so they
        // trigger in simulated replies. Opponent Secrets are always removed and only counted. Legacy views still reject.
        if (keep == null && (chooser.SecretZone.Any(card => card.IsSecret) && options?.TrackOwnDeck != true
            || secretCount != 0 && options?.RemoveOpponentSecrets != true && options?.KeepOpponentSecrets != true))
            throw new NotSupportedException("Fair search does not model secrets.");
        // The chooser sees its own pending offers, including Dark Gift/Tracking picks that are still DECK entities.
        var offered = new HashSet<int>(chooser.Choice?.Choices ?? new List<int>());
        if (chooser.Choice?.SourceId > 0) offered.Add(chooser.Choice.SourceId);
        foreach (int id in offered.ToArray())
        {
            int bound = source.IdEntityDic[id][SabberStoneCore.Actions.DiscoverRealRules.BoundEntity];
            if (bound != 0) offered.Add(bound);
            int gift = source.IdEntityDic[id][GameTag.DARK_GIFT_ENTITY];
            if (gift != 0) offered.Add(gift);
        }
        // The reply caller transfers a private clone. Keep its original history query before projection replaces the store.
        var sourceHistory = source.HistoryFacts.Query;
        var copy = exact ? source : source.CloneForSimulation(artificialSeed);
        // The summary and simulated delivery must use the same public promise, never a queued private ID.
        foreach (var player in new[] { copy.Player1, copy.Player2 }) {
            var recipes = player.SecretZone.Cast<IPlayable>().Concat(player.GraveyardZone)
                .Where(c => c.Card.IsQuest).ToDictionary(c => c.Id, c => QuestValue.For(c.Card.Id));
            var pending = player.PendingQuestRewards.ToArray(); player.PendingQuestRewards.Clear();
            foreach (var reward in pending)
                if (recipes.TryGetValue(reward.CreatorId, out var recipe) && recipe != null)
                    player.PendingQuestRewards.Enqueue((recipe.Reward, reward.CreatorId));
        }
        var publicHand = exact || !reconstructHand ? null : PublicHandKnowledge.Read(source, opponent, copy.HistoryFacts.ProjectForFairView(copy, owner), options?.ShowPublicCaptures == true);
        // Retain the public quest as the prior's source, not the privately crafted reward identity.
        var opaqueRewards = publicHand?.Where(p => p.Value.OpaqueQuest != null).ToDictionary(p => p.Key, p => p.Value.OpaqueQuest)
            ?? new Dictionary<int, string>();
        foreach (int id in opaqueRewards.Keys) publicHand.Remove(id);
        // Promoted offers can leave duplicate Setaside references; clone creates a separate actor for each residence.
        foreach (var player in new[] { copy.Player1, copy.Player2 })
            foreach (var stale in player.SetasideZone.Where(c => !ReferenceEquals(c, copy.IdEntityDic[c.Id])).ToArray())
                player.SetasideZone.Remove(stale);
        copy.RedactSetupDecksForFairView();
        copy.MarkSearchCopy();
        var copyChooser = copy.Player1.PlayerId == owner ? copy.Player1 : copy.Player2;
        // Rebuild remembered slots before history projection too: current hidden transforms/tags are not observations.
        if (publicHand != null)
            foreach (var pair in publicHand) {
                var actor = copy.IdEntityDic[pair.Key]; var player = actor.Controller;
                Mask(copy, player, actor);
                ReplaceUnknown(copy, player, copy.IdEntityDic[pair.Key], pair.Value.Id);
                copy.IdEntityDic[pair.Key][GameTag.COST] = pair.Value.Cost;
            }
        var choices = copyChooser.Choice?.Choices;
        // Proxy offers reveal their bound deck actors too; project their residence before restoring the real offer list.
        if (choices != null) copyChooser.Choice.Choices = offered.ToList();
        try { copy.ProjectHistoryForFairView(owner, publicHand?.Keys); }
        finally { if (choices != null) copyChooser.Choice.Choices = choices; }
#else
        var offered = new HashSet<int>();
        if (options != null && (options.TrackOwnDeck || options.MaterializeOwnDeckTriggers))
            throw new NotSupportedException("Own-deck knowledge requires the source engine history API.");
        if (chooser.SecretZone.Any(card => card.IsSecret) || secretCount != 0 && options?.RemoveOpponentSecrets != true)
            throw new NotSupportedException("Fair search does not model secrets.");
        int cloneIndex = source.NextCloneIndex;
        EngineGame copy;
        try { copy = source.Clone(logging:false, resetRandomSeed:true, history:false); }
        finally { source.NextCloneIndex = cloneIndex; }
#endif
        // Resolve dependents before replacing parents: some Choose One options have no privacy tag.
        var privateActors = new HashSet<int>(new[] { copy.Player1, copy.Player2 }.SelectMany(player =>
            player.DeckZone.Where(card => !offered.Contains(card.Id)
                && !(exact && options?.MaterializeOwnDeckTriggers == true && !(card is EngineUnknown)))
                .Concat(player.PlayerId == owner ? Enumerable.Empty<IPlayable>() : player.HandZone.Where(card => !offered.Contains(card.Id)))
                .Select(card => card.Id)));
#if ENGINE_SOURCE
        var observations = exact ? null : options?.Observations ?? OwnDeckLedger.Observe(source, chooser, null);
        var visibleOffboard = new HashSet<int>(copy.HistoryFacts.Query.Events<HistoryCardFact>()
            .Where(f => f.DefinitionKnown).Select(f => f.EntityId));
        foreach (var actor in copy.IdEntityDic.Values.Where(c => c.Controller.PlayerId == owner && observations?.Observed(c.Id) == true))
            visibleOffboard.Add(actor.Id);
        // A known definition does not identify the actor after a hidden deck departure.
        var publicAppearances = copy.HistoryFacts.Query.Events<HistoryCardFact>().Where(f => f.DefinitionKnown).ToLookup(f => f.EntityId);
        foreach (var residence in sourceHistory.Events<ResidenceChangedFact>().GroupBy(f => f.EntityId).Select(g => g.Last()))
            if (residence.Zone == EngineZone.DECK && !residence.Entered
                && !publicAppearances[residence.EntityId].Any(f => f.Sequence > residence.Sequence)) visibleOffboard.Remove(residence.EntityId);
        foreach (var actor in copyChooser.HandZone.Concat(copyChooser.BoardZone.Slots)
            .Concat(copyChooser.Opponent.BoardZone.Slots)
            .Concat(new IPlayable[] { copyChooser.Hero?.HeroPower, copyChooser.Opponent.Hero?.HeroPower }.Where(p => p != null))
            .Concat(offered.Where(copy.IdEntityDic.ContainsKey).Select(id => copy.IdEntityDic[id])))
            foreach (var branch in actor.ChooseOnePlayables ?? Array.Empty<IPlayable>())
                if (branch != null) visibleOffboard.Add(branch.Id);
        // The chooser saw and kept its own Discover selection. A suspended recipe can still hold it offboard
        // (Qonzu's second choice); it stays known until it next enters or leaves a hand or deck.
        foreach (var discovery in sourceHistory.Discoveries().Where(d => d.ControllerId == chooser.Id && d.EntityIdsKnown))
            foreach (int id in discovery.SelectedEntityIds)
                if (copy.IdEntityDic.TryGetValue(id, out var kept) && kept.Controller.PlayerId == owner && kept.Zone?.Type == EngineZone.SETASIDE
                    && !sourceHistory.Events<ResidenceChangedFact>().Any(f => f.EntityId == id && f.Sequence > discovery.Sequence))
                {
                    visibleOffboard.Add(id);
                    foreach (var branch in kept.ChooseOnePlayables ?? Array.Empty<IPlayable>())
                        if (branch != null) visibleOffboard.Add(branch.Id);
                }
        // A run's loadout (passive treasures, StartOfGameRules.AddLoadout) is shown to both players; dropping one left its aura
        // behind, so every search copy failed (Game clone: aura owner missing) and a run boss facing a passive treasure fell
        // back on each decision. Only marked loadout cards: other set-aside Start of Game cards (an unchosen Discover option)
        // stay hidden.
        foreach (var actor in copy.IdEntityDic.Values.Where(c => c.Zone?.Type == EngineZone.SETASIDE
            && c[SabberStoneCore.Actions.StartOfGameRules.Loadout] == 1))
            visibleOffboard.Add(actor.Id);
        // C'Thun's set-aside proxy (RitualTask) carries the buffs from rituals both players saw played; masked, the next ritual
        // found no ongoing effect on it and the search copy failed.
        foreach (var player in new[] { copy.Player1, copy.Player2 })
        {
            if (player.SeenCthun && copy.IdEntityDic.ContainsKey(player.ProxyCthun)) visibleOffboard.Add(player.ProxyCthun);
            var launchActor = SabberStoneCore.Actions.StarshipRules.LaunchActor(
                SabberStoneCore.Actions.StarshipRules.BuildingStarship(player));
            if (launchActor != null) visibleOffboard.Add(launchActor.Id);
        }
        // Nellie's chooser knows its selected crew; a later controller does not inherit that knowledge.
        var knownCrew = new HashSet<int>();
        var crew = copyChooser.SetasideZone.Where(c => c[SabberStoneCore.Actions.PayloadRules.Key] == 74894).ToArray();
        if (crew.Length != 0)
        {
            var crewSources = new HashSet<int>(copy.HistoryFacts.Query.Discoveries().Where(d => d.ControllerId == copyChooser.Id && d.EntityIdsKnown)
                .SelectMany(d => d.SelectedEntityIds).Where(copy.IdEntityDic.ContainsKey)
                .Select(id => copy.IdEntityDic[id][GameTag.DISPLAYED_CREATOR]));
            foreach (var card in crew)
                if (copy.IdEntityDic.TryGetValue(card[SabberStoneCore.Actions.PayloadRules.Owner], out var ship)
                    && ship.Card.Id == "TSC_660t" && crewSources.Contains(ship[GameTag.CREATOR])) knownCrew.Add(card.Id);
        }
        // Keywarden Ivory's chooser knows its discovered dual-class spell until Spellburst fires,
        // even if the selected spell later returned to the deck before Spellburst triggers.
        var ivoryPayloads = copyChooser.SetasideZone.Where(c => c[SabberStoneCore.Actions.PayloadRules.Key] == 61956).ToArray();
        if (ivoryPayloads.Length != 0)
        {
            foreach (var card in ivoryPayloads)
                if (card[SabberStoneCore.Actions.PayloadRules.OriginPlayer] == owner
                    && copy.IdEntityDic.TryGetValue(card[SabberStoneCore.Actions.PayloadRules.Owner], out var ivory)
                    && ivory.Card.Id == "YOP_018") knownCrew.Add(card.Id);
        }
        // carried-cards: a stored payload its owner's own hand/board card displays by identity (the card text names it, e.g.
        // a carved Treant's "Battlecry: Cast {0}" = TAG_SCRIPT_DATA_NUM_1 of the stored spell's dbf) is the owner's
        // knowledge. Live 2026-11-01 (tater96): masking it made the search play a carved Typhoon Treant as a plain 2/2.
        // The identity must match exactly, so any other stored actor, and every opponent payload, stays private.
        bool showCarried = !exact && options?.ShowOwnCarriedCards == true;
        var displayedPayloads = new HashSet<int>(copy.IdEntityDic.Values.Where(c => showCarried
            && SabberStoneCore.Actions.PayloadRules.IsStored(c) && c.Card.AssetId != 0
            && copy.IdEntityDic.TryGetValue(c[SabberStoneCore.Actions.PayloadRules.Owner], out var host)
            && host.Controller.PlayerId == owner && c.Controller.PlayerId == owner
            && (host.Zone?.Type == EngineZone.HAND || host.Zone?.Type == EngineZone.PLAY)
            && (DisplayTags.Any(tag => host[tag] == c.Card.AssetId)
                // Entity-reference hosts (Treant, Pupil, Hammer, Egg) display the stored entity's id, not its dbfId.
                || SabberStoneCore.Actions.PayloadRules.ReferencesEntity(host.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)
                    && host[GameTag.TAG_SCRIPT_DATA_NUM_1] == c.Id))
            .Select(c => c.Id));
        // Souleater's Scythe reveals the consumed identities only to its owner. Retain this explicit
        // knowledge for their own Bound Soul search, never the opposing controller's pool.
        var knownSouls = new HashSet<int>(SabberStoneCore.CardSets.Client.Sets.Wild.SouleatersScythe
            .Souls(copyChooser).Select(c => c.Id));
        // The chooser knows its own deck-declared sideboard cards (E.T.C., Underbelly Angler); the opponent's stay masked.
        var knownSideboard = new HashSet<int>(SabberStoneCore.Actions.DeckbuildingRules
            .Remaining(copyChooser, SabberStoneCore.Actions.DeckbuildingRules.EtcBandManager)
            .Concat(SabberStoneCore.Actions.DeckbuildingRules.Remaining(copyChooser, SabberStoneCore.Actions.DeckbuildingRules.Underbelly))
            .Select(c => c.Id));
        var playedDefinition = new HashSet<int>(SabberStoneCore.Actions.PayloadRules.PlayedDefinition(copyChooser).Select(c => c.Id));
        bool IsPublicAnachronosPayload(EngineGame game, IPlayable entity)
        {
            if (!SabberStoneCore.Actions.PayloadRules.IsStored(entity)
                || (entity[SabberStoneCore.Actions.PayloadRules.Policy] & (int)SabberStoneCore.Actions.PayloadPolicy.ShowAll) == 0)
                return false;
            int payloadKey = entity[SabberStoneCore.Actions.PayloadRules.Key];
            return new[] { game.Player1, game.Player2 }.Any(p => p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_919e"
                && e[GameTag.TAG_SCRIPT_DATA_NUM_2] == payloadKey) == true);
        }
        bool IsKnownStarshipPayload(EngineGame game, IPlayable entity)
        {
            if (!SabberStoneCore.Actions.PayloadRules.IsStored(entity)
                || entity[SabberStoneCore.Actions.PayloadRules.Key] != SabberStoneCore.Actions.StarshipRules.PiecePayloadKey
                || (entity[SabberStoneCore.Actions.PayloadRules.Policy] & (int)SabberStoneCore.Actions.PayloadPolicy.ShowAll) == 0)
                return false;
            if (!game.IdEntityDic.TryGetValue(entity[SabberStoneCore.Actions.PayloadRules.Owner], out var host))
                return false;
            var zone = host.Zone?.Type;
            return zone == EngineZone.PLAY || zone == EngineZone.GRAVEYARD
                || (zone == EngineZone.HAND && host.Controller.PlayerId == owner);
        }
        bool canonicalize = !exact;
        foreach (var actor in copy.IdEntityDic.Values.Where(c => !(c is Enchantment)
            && (c.Zone?.Type == EngineZone.SETASIDE || c[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME)))
        {
            bool stored = SabberStoneCore.Actions.PayloadRules.IsStored(actor);
            int key = actor[SabberStoneCore.Actions.PayloadRules.Key];
            bool publicAnachronos = IsPublicAnachronosPayload(copy, actor);
            bool knownStarshipPiece = IsKnownStarshipPayload(copy, actor);
            if (stored && (key == TombsPhaseKey || key == TombsPhaseCardKey))
            {
                // Install binds phases to the boss controller. Recheck ownership when a reply flips the chooser.
                if (actor.Controller != copyChooser || actor.Zone != copyChooser.SetasideZone
                    || actor[SabberStoneCore.Actions.PayloadRules.Owner] != copyChooser.Id)
                {
                    privateActors.Add(actor.Id);
                    canonicalize = true; // Drop the hidden payloads and their private branch topology in replies too.
                }
            }
            else if (!exact && !offered.Contains(actor.Id) && !knownCrew.Contains(actor.Id)
                && !displayedPayloads.Contains(actor.Id) && !knownSouls.Contains(actor.Id)
                && !knownSideboard.Contains(actor.Id) && !playedDefinition.Contains(actor.Id)
                && !publicAnachronos && !knownStarshipPiece
                && !SabberStoneCore.Actions.WeaponBorrowRules.IsPublicBorrowedWeapon(actor)
                && (stored || !visibleOffboard.Contains(actor.Id))) privateActors.Add(actor.Id);
        }
        // Retain only the public queue membership, never original links or queue order.
        var retainedSlots = copyChooser.SetasideZone.Where(c => privateActors.Contains(c.Id)
            && copy.IdEntityDic.TryGetValue(c[SabberStoneCore.Actions.PayloadRules.Owner], out var host)
            && (host.Card.Id == "JAIL_719e2" || host.Card.Id == "JAIL_509e"))
            .OrderBy(c => c.Id).Select(c => new { c.Id, Host = c[SabberStoneCore.Actions.PayloadRules.Owner],
                Key = c[SabberStoneCore.Actions.PayloadRules.Key] }).ToArray();
#endif
        if (!exact)
            foreach (var player in new[] { copy.Player1, copy.Player2 })
                foreach (var titan in player.BoardZone)
                    if (SabberStoneCore.Actions.TitanRules.IsTitan(titan.Card))
                        for (int ability = 1; ability <= 3; ability++)
                        {
                            var titanActor = SabberStoneCore.Actions.TitanRules.Actor(titan, ability);
                            if (titanActor != null) privateActors.Add(titanActor.Id);
                            titan.NativeTags.Remove((GameTag)(33760 + ability - 1));
                        }
        int privateCount;
        do
        {
            privateCount = privateActors.Count;
            foreach (var actor in copy.IdEntityDic.Values)
            {
                if (privateActors.Contains(actor.Id) && actor.ChooseOnePlayables != null)
                    foreach (var branch in actor.ChooseOnePlayables.Where(branch => branch != null)) privateActors.Add(branch.Id);
                if ((actor.Zone?.Type == EngineZone.SETASIDE || actor[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME)
                    && (privateActors.Contains(actor[GameTag.CREATOR]) || privateActors.Contains(actor[GameTag.PARENT_CARD])))
                    privateActors.Add(actor.Id);
            }
        } while (privateCount != privateActors.Count);
#if ENGINE_SOURCE
        // The engine's projector discovers hidden roots through deck membership. Extend that read-only
        // projection input to offboard roots too, without moving actors or recording artificial events.
        var offboard = copy.IdEntityDic.Values.Where(c => privateActors.Contains(c.Id)
            && (c.Zone?.Type == EngineZone.SETASIDE || c[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME)).ToArray();
        if (offboard.Length != 0)
        {
            var firstDeck = copy.Player1.DeckZone; var secondDeck = copy.Player2.DeckZone;
            try
            {
                copy.Player1.DeckZone = new PrivacyDeck(copy.Player1, firstDeck.Concat(offboard.Where(c => c.Controller == copy.Player1)));
                copy.Player2.DeckZone = new PrivacyDeck(copy.Player2, secondDeck.Concat(offboard.Where(c => c.Controller == copy.Player2)));
                if (choices != null) copyChooser.Choice.Choices = offered.ToList();
                copy.ProjectHistoryForFairView(owner, publicHand?.Keys);
            }
            finally
            {
                copy.Player1.DeckZone = firstDeck; copy.Player2.DeckZone = secondDeck;
                if (choices != null) copyChooser.Choice.Choices = choices;
            }
        }
#endif
#if ENGINE_SOURCE
        // Silence every actor about to be masked BEFORE any zone ChangeEntity: HandZone.ChangeEntity refreshes hand
        // auras (HandAdjacencyCostAura, e.g. Stickybomb Saboteur's Sabotage), and a still-live aura owned by a hidden
        // card would re-attach its presentation to a neighbour mid-mask (CATA_186te leak).
        foreach (var player in new[] { copy.Player1, copy.Player2 })
            foreach (var card in player.DeckZone.Where(c => !offered.Contains(c.Id)
                    && !(exact && options?.MaterializeOwnDeckTriggers == true && !(c is EngineUnknown)))
                .Concat(player.PlayerId == owner ? Enumerable.Empty<IPlayable>() : player.HandZone.Where(c => !offered.Contains(c.Id))).ToArray())
            {
                card.ActivatedTrigger?.Remove();
                card.OngoingEffect?.Remove();
            }
#endif
        foreach (var player in new[] { copy.Player1, copy.Player2 })
        {
            foreach (var card in player.DeckZone.ToArray())
                // Exact reply inputs are already masked; retain the parent's canonical from-deck actors.
                if (!offered.Contains(card.Id) && !(exact && options?.MaterializeOwnDeckTriggers == true && !(card is EngineUnknown)))
                    Mask(copy, player, card);
#if ENGINE_SOURCE
            if (!(exact && options?.KeepDeckOrder == true)) player.DeckZone.MaskOrderForFairView();
#else
            var deck = player.DeckZone.OrderBy(c => c.Id).ToArray();
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            foreach (var card in deck) player.DeckZone.Add(card);
#endif
            if (player.PlayerId != owner)
            {
#if ENGINE_SOURCE
                var unseen = sourceHistory.FaceDownSecrets(copy, player.Id);
                for (int i = 0; i < player.PlayHistory.Count; i++)
                {
                    var play = player.PlayHistory[i];
                    if (play.SourceCard.IsSecret && (unseen.Contains(play.SourceId)
                        || player.SecretZone.Any(c => c.Id == play.SourceId && c[GameTag.REVEALED] == 0)))
                        player.ReplacePlayForFairView(i, play.HideSecret());
                }
                foreach (var actor in copy.IdEntityDic.Values)
                    if (actor is Enchantment kept && kept.Controller == player && kept.CapturedCard?.IsSecret == true)
                        kept.CapturedCard = null;
#endif
                if (options?.RemoveOpponentSecrets == true)
                    foreach (var secret in player.SecretZone.Where(card => card.IsSecret).ToArray())
                    {
                        secret.ActivatedTrigger?.Remove();
                        secret.OngoingEffect?.Remove();
                        player.SecretZone.Remove(secret);
                        player.SetasideZone.Add(secret);
                        Mask(copy, player, secret);
                    }
#if ENGINE_SOURCE
                SabberStoneCore.Actions.TurnQueueRules.RedactOpening(player);
#endif
                foreach (var card in player.HandZone.ToArray()) if (!offered.Contains(card.Id)) Mask(copy, player, card);
#if ENGINE_SOURCE
                // A countered Secret never turned face-up.
                foreach (int id in unseen)
                    if (copy.IdEntityDic.TryGetValue(id, out var stopped) && stopped.Zone == player.GraveyardZone)
                        Mask(copy, player, stopped);
                foreach (var card in copy.IdEntityDic.Values.Where(c => c.Controller == player && !(c is Enchantment)
                    && (c.Zone?.Type == EngineZone.SETASIDE || c[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME)
                    && !IsPublicAnachronosPayload(copy, c)
                    && !IsKnownStarshipPayload(copy, c)
                    && !SabberStoneCore.Actions.WeaponBorrowRules.IsPublicBorrowedWeapon(c)
                    && (SabberStoneCore.Actions.CardStateBoundary.HasPrivateAttachments(c)
                        || c[SabberStoneCore.Actions.Generic.PrivateDecisionOfferTag] == player.PlayerId)).ToArray()) Mask(copy, player, card);
#endif
            }
#if ENGINE_SOURCE
            player.PrepareFairDeckView(player.PlayerId == owner);
#endif
            int count = player.DeckCards.Count;
            player.DeckCards.Clear();
            player.DeckCards.AddRange(Enumerable.Repeat(EngineUnknown.UnknownCard, count));
        }
        foreach (int id in privateActors.OrderBy(id => id))
            if (copy.IdEntityDic.TryGetValue(id, out var actor) && !(actor is EngineUnknown)
                && (actor.Zone?.Type == EngineZone.SETASIDE || actor[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME))
                Mask(copy, actor.Controller, actor);
#if ENGINE_SOURCE
        var projectedChooser = copy.Player1.PlayerId == owner ? copy.Player1 : copy.Player2;
        for (var next = projectedChooser.Choice?.NextChoice; next != null; next = next.NextChoice)
            if (next.Choices != null)
                foreach (int id in next.Choices.Where(id => !offered.Contains(id)))
                    Mask(copy, copy.IdEntityDic[id].Controller, copy.IdEntityDic[id]);
        // The owner cannot know the designation either; both viewpoints use anonymous pair records.
        foreach (var entry in copy.IdEntityDic.Values.Where(e => !(e is EngineUnknown)
            && SabberStoneCore.Actions.PayloadRules.IsStored(e)
            && e[SabberStoneCore.Actions.PayloadRules.Key] == SabberStoneCore.Actions.NativeTailRules.IllusionKey).ToArray())
            Mask(copy, entry.Controller, entry);
        SabberStoneCore.Actions.NativeTailRules.RedactIllusions(copy);
        // Tome forms are hidden even from their owner; Reveal samples from the artificial RNG.
        foreach (var actor in copy.IdEntityDic.Values) actor.NativeTags.Remove(SabberStoneCore.Actions.TurnQueueRules.TomeSelection);
        // shortcut: fair search scores guesses as misses, model belief outcomes when search needs this accuracy.
        foreach (var actor in copy.IdEntityDic.Values) actor.NativeTags.Remove(SabberStoneCore.Actions.DiscoverRealRules.CorrectAnswer);
        SabberStoneCore.Actions.DiscoverRealRules.RedactSuspiciousOffers(copy);
        // Check for Okani secret-choice tags/enchantments first so non-Okani games incur zero history-scan overhead.
        if (!(options != null && options.KeepOpponentOkaniChoice))
        {
            List<IPlayable> okaniActors = null;
            List<Enchantment> okaniEnchs = null;
            foreach (var actor in copy.IdEntityDic.Values)
            {
                if (actor is IPlayable p && p.NativeTags.TryGetValue((GameTag)31091, out int ov) && ov != 0)
                    (okaniActors ?? (okaniActors = new List<IPlayable>())).Add(p);
                if (actor is Enchantment e && e.Card.Id == "TSC_032e3")
                    (okaniEnchs ?? (okaniEnchs = new List<Enchantment>())).Add(e);
            }
            if (okaniActors != null || okaniEnchs != null)
            {
                int viewerEntityId = (copy.Player1.PlayerId == owner ? copy.Player1 : copy.Player2).Id;
                var okaniPlayController = new Dictionary<int, int>();
                foreach (var pf in source.HistoryFacts.Query.Events<CardPlayedFact>())
                    if (pf.DefinitionKnown && pf.DbfId == 72007) okaniPlayController[pf.EntityId] = pf.ControllerId;
                bool KnowsCreatorId(int creatorId) => creatorId > 0
                    && okaniPlayController.TryGetValue(creatorId, out int cid) && cid == viewerEntityId;
                bool ViewerKnowsOkaniChoice(IPlayable okani)
                {
                    if (okani == null) return false;
                    if (KnowsCreatorId(okani.Id)) return true;
                    if (okani.AppliedEnchantments != null)
                        foreach (var e in okani.AppliedEnchantments)
                            if (e.Card.Id == "TSC_032e3")
                            {
                                int creatorId = e[GameTag.CREATOR] > 0 ? e[GameTag.CREATOR] : (e.Creator?.Id ?? 0);
                                if (KnowsCreatorId(creatorId)) return true;
                            }
                    // Unknown provenance (e.g. copied by Shadow Clone DMF_513) defaults to redacted.
                    return false;
                }
                if (okaniActors != null)
                    foreach (var p in okaniActors)
                        if (!ViewerKnowsOkaniChoice(p)) p.NativeTags.Remove((GameTag)31091);
                if (okaniEnchs != null)
                    foreach (var e in okaniEnchs)
                    {
                        int creatorId = e[GameTag.CREATOR] > 0 ? e[GameTag.CREATOR] : (e.Creator?.Id ?? 0);
                        if (!KnowsCreatorId(creatorId) && !ViewerKnowsOkaniChoice(e.Target as IPlayable))
                        {
                            e.NativeTags.Remove(GameTag.TAG_SCRIPT_DATA_NUM_1);
                            e.NativeTags.Remove(GameTag.TAG_SCRIPT_DATA_NUM_2);
                        }
                    }
            }
        }
        foreach (var actor in copy.IdEntityDic.Values)
        {
            if (actor.Controller.PlayerId != owner)
                foreach (var tag in actor.NativeTags.Keys.Where(tag => SabberStoneCore.Actions.DiscoverRealRules.IsInternalTag(tag)
                    || SabberStoneCore.Actions.StartOfGameRules.IsInternalTag(tag)
                    || (SabberStoneCore.Actions.QuestRules.IsInternalTag(tag) && tag != (GameTag)33067)
                    || SabberStoneCore.CardSets.Client.Sets.DragonSoulShattered.IsInternalTag(tag)).ToArray())
                    actor.NativeTags.Remove(tag);
        }
        // Opponent controllers store Hunter Questline tracking tags (33070..33077) and RepeatDepthTag (33079); preserve 33066.
        var oppController = copy.Player1.PlayerId == owner ? copy.Player2 : copy.Player1;
        foreach (var tag in oppController.NativeTags.Keys.Where(tag => (int)tag >= 33070 && (int)tag <= 33079).ToArray())
            oppController.NativeTags.Remove(tag);
        ReconstructPublicOpponentQuestProgress(source, copy, oppController);
        // Redact private draw entity IDs on opponent-owned Acrobatics / Stiltstepper markers.
        if (!exact)
            foreach (var marker in copy.IdEntityDic.Values.OfType<Enchantment>()
                .Where(e => e.Controller.PlayerId != owner && (e.Card.Id == "DMF_249e" || e.Card.Id == "DMF_229e2")))
            {
                marker.NativeTags.Remove(SabberStoneCore.Actions.PayloadRules.Link);
                marker.NativeTags.Remove(SabberStoneCore.Actions.PayloadRules.Value);
            }
        RedactHiddenTargetEnchantments(copy);
#endif
#if !ENGINE_SOURCE
        copy.SetRandomSeed(artificialSeed);
#endif
#if ENGINE_SOURCE
        if (publicHand != null)
            foreach (var pair in publicHand) {
                var actor = copy.IdEntityDic[pair.Key];
                ReplaceUnknown(copy, actor.Controller, actor, pair.Value.Id, sampledBranches);
                copy.IdEntityDic[pair.Key][GameTag.COST] = pair.Value.Cost;
            }
        var branchesToRebuild = new List<(IPlayable Parent, IPlayable[] Options)>();
        if (canonicalize && sampledBranches.Count != 0)
        {
            // Only untouched sampled options can be renumbered. Preserve actors with gameplay history or live offers.
            var historyIds = new HashSet<int>(copy.HistoryFacts.Query.Events<HistoryCardFact>().Select(f => f.EntityId));
            foreach (var player in new[] { copy.Player1, copy.Player2 })
                for (var choice = player.Choice; choice != null; choice = choice.NextChoice)
                    if (choice.Choices != null)
                        historyIds.UnionWith(choice.Choices);
            foreach (var parent in copy.IdEntityDic.Values.OrderBy(c => c.Id).ToArray())
            {
                var branches = parent.ChooseOnePlayables;
                if (branches == null || branches.Length == 0 || historyIds.Contains(parent.Id)
                    || branches.Any(b => b == null || b is EngineUnknown || !sampledBranches.Contains(b.Id) || historyIds.Contains(b.Id))) continue;
                branchesToRebuild.Add((parent, branches));
                parent.ChooseOnePlayables = null;
                foreach (var branch in branches) Mask(copy, branch.Controller, branch);
            }
        }
        var canonicalIds = canonicalize ? CanonicalizePrivateActors(copy, retainedSlots.Select(s => s.Id), exact) : null;
        if (exact && canonicalIds != null)
        {
            if (choices != null) choices = choices.Select(id => canonicalIds.TryGetValue(id, out int mapped) ? mapped : id).ToList();
            if (offered != null) offered = new HashSet<int>(offered.Select(id => canonicalIds.TryGetValue(id, out int mapped) ? mapped : id));
        }
        foreach (var entry in branchesToRebuild)
        {
            CreateSampledBranches(copy, entry.Parent);
            for (int i = 0; i < entry.Options.Length; i++)
                canonicalIds.Add(entry.Options[i].Id, entry.Parent.ChooseOnePlayables[i].Id);
        }
        if (canonicalize)
            sampledBranches = new HashSet<int>(sampledBranches.Where(canonicalIds.ContainsKey).Select(id => canonicalIds[id]));
        if (exact) replyIds = canonicalIds;
        if (canonicalize)
        {
            if (choices != null) copyChooser.Choice.Choices = offered.ToList();
            try { copy.ProjectHistoryForFairView(owner, publicHand?.Keys); }
            finally { if (choices != null) copyChooser.Choice.Choices = choices; }
        }
        // Rebuild Titan ability actors from canonical NextId after private allocations are erased.
        if (!exact) SabberStoneCore.Actions.TitanRules.Refresh(copy);
        // Sampled own-deck slots carry the bot's belief of their origin; the real slot origin stays erased.
        var sampledOrigins = new Dictionary<int, bool>();
#endif
        // The ledger's slot origins apply whenever it ran; only MaterializeOwnDeckTriggers turns samples into cards.
        bool materialize = options?.MaterializeOwnDeckTriggers == true;
        if (!exact && options != null && (options.TrackOwnDeck || materialize))
        {
            var bot = copy.Player1.PlayerId == owner ? copy.Player1 : copy.Player2;
            // Assign a sampled multiset to canonical slots, never a live card's identity or deck position.
            var remaining = new SortedDictionary<string, int>(known, StringComparer.Ordinal);
            var remainingOriginals = new Dictionary<string, int>(originals, StringComparer.Ordinal);
            var remainingCosts = sampledCosts.ToDictionary(p => p.Key, p => new List<int?>(p.Value), StringComparer.Ordinal);
            foreach (var visible in bot.DeckZone.Where(c => !(c is EngineUnknown)))
                if (remaining.ContainsKey(visible.Card.Id))
                {
                    remaining[visible.Card.Id]--;
                    bool matchedOrig = false;
#if ENGINE_SOURCE
                    int left;
                    if (copy.HistoryFacts.Query.KnownOrigin(visible.Id, bot.Id) == true
                        && remainingOriginals.TryGetValue(visible.Card.Id, out left) && left > 0)
                    {
                        remainingOriginals[visible.Card.Id] = left - 1;
                        matchedOrig = true;
                    }
#endif
                    if (remainingCosts.TryGetValue(visible.Card.Id, out var costList) && costList.Count > 0)
                        costList.RemoveAt(matchedOrig ? 0 : costList.Count - 1);
                }
            var samples = remaining.SelectMany(pair => Enumerable.Repeat(pair.Key, Math.Max(0, pair.Value))).ToList();
            // Equal definitions are interchangeable: the flags never change the sampled definition order.
            var flags = remaining.SelectMany(pair => {
                int count = Math.Max(0, pair.Value), original;
                remainingOriginals.TryGetValue(pair.Key, out original);
                original = Math.Max(0, Math.Min(count, original));
                return Enumerable.Repeat(true, original).Concat(Enumerable.Repeat(false, count - original));
            }).ToList();
            var sampleCosts = remaining.SelectMany(pair => {
                int count = Math.Max(0, pair.Value);
                if (!remainingCosts.TryGetValue(pair.Key, out var costList))
                    return Enumerable.Repeat((int?)null, count);
                return costList.Take(count).Concat(Enumerable.Repeat((int?)null, Math.Max(0, count - costList.Count)));
            }).ToList();
            var slots = bot.DeckZone.OfType<EngineUnknown>().OrderBy(c => c.Id).ToArray();
            while (samples.Count < slots.Length) { samples.Add(null); flags.Add(false); sampleCosts.Add(null); }
            var random = new Random(artificialSeed);
            for (int i = samples.Count - 1; i > 0; i--) {
                int j = random.Next(i + 1); var card = samples[i]; samples[i] = samples[j]; samples[j] = card;
                bool flag = flags[i]; flags[i] = flags[j]; flags[j] = flag;
                int? sc = sampleCosts[i]; sampleCosts[i] = sampleCosts[j]; sampleCosts[j] = sc;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                if (materialize && samples[i] != null)
                {
                    ReplaceUnknown(copy, bot, slots[i], samples[i], sampledBranches);
                    if (sampleCosts[i].HasValue)
                        ((Playable)copy.IdEntityDic[slots[i].Id]).Cost = sampleCosts[i].Value;
                }
#if ENGINE_SOURCE
                // An unsampled slot is an unobserved addition, so it did not start in this deck.
                sampledOrigins[slots[i].Id] = samples[i] != null && flags[i];
#endif
            }
        }
#if ENGINE_SOURCE
        if (options?.MaterializeOwnDeckTriggers == true && !exact && retainedSlots.Length != 0)
        {
            retained.Sort(StringComparer.Ordinal);
            var random = new Random(artificialSeed);
            for (int i = retained.Count - 1; i > 0; i--) {
                int j = random.Next(i + 1); var card = retained[i]; retained[i] = retained[j]; retained[j] = card;
            }
            for (int i = 0; i < retainedSlots.Length; i++)
            {
                var slot = retainedSlots[i];
                int id = canonicalIds[slot.Id];
                if (i < retained.Count && retained[i] != null) ReplaceUnknown(copy, copyChooser, copy.IdEntityDic[id], retained[i], sampledBranches);
                var sample = copy.IdEntityDic[id];
                sample[SabberStoneCore.Actions.PayloadRules.Owner] = slot.Host;
                sample[SabberStoneCore.Actions.PayloadRules.Key] = slot.Key;
                sample[SabberStoneCore.Actions.PayloadRules.Stored] = 1;
            }
        }
#endif
        var secretSlots = options?.RemoveOpponentSecrets == true && secretCount > 0 ? new int[secretCount] : Array.Empty<int>();
#if ENGINE_SOURCE
        // Reserve from the public count after canonicalization, never the hidden actors' allocation history.
        for (int i = 0; i < secretSlots.Length; i++) {
            int id = copy.NextId;
            secretSlots[i] = id;
            copy.IdEntityDic[id] = new EngineUnknown(copyChooser.Opponent, new Dictionary<GameTag, int> {
                [GameTag.CONTROLLER] = copyChooser.Opponent.PlayerId, [GameTag.ZONE] = (int)EngineZone.REMOVEDFROMGAME }, id);
        }
        // The player can see Malevolent Strike's current price. Derive the root discount
        // from the visible quote before finalizing unknown deck origins so inferred origins
        // reconcile with the visible price and removing the last deck card drops the discount to 0.
        var malevolentStrikes = new List<(Playable Held, int Price, int RootDiscount)>();
        if (!exact)
            for (int i = 0; i < copyChooser.HandZone.Count; i++)
            {
                var held = copyChooser.HandZone[i];
                if (held.Card.Id != "DMF_518") continue;
                var price = chooser.HandZone[i].Cost;
                int maxDiscount = copyChooser.DeckZone.Count;
                held.OngoingEffect?.Remove();
                int rootDiscount = Math.Min(maxDiscount, Math.Max(0, held.Cost - price));
                while (rootDiscount < maxDiscount)
                {
                    int candidate = rootDiscount;
                    new SabberStoneCore.Auras.AdaptiveCostEffect(_ => candidate).Activate((Playable)held);
                    int quoted = held.Cost;
                    held.OngoingEffect?.Remove();
                    if (quoted <= price) break;
                    rootDiscount++;
                }
                malevolentStrikes.Add(((Playable)held, price, rootDiscount));
            }
        if (malevolentStrikes.Count != 0)
        {
            int requiredForeign = malevolentStrikes.Max(s => s.RootDiscount);
            if (observations != null && (options == null || (!options.TrackOwnDeck && !materialize)))
            {
                var ledgerOriginals = new Dictionary<string, int>(StringComparer.Ordinal);
                observations.Sample(source, chooser, artificialSeed, null, ledgerOriginals);
                int observableForeign = Math.Max(0, copyChooser.DeckZone.Count - ledgerOriginals.Values.Sum());
                if (observableForeign > requiredForeign && malevolentStrikes.All(s =>
                {
                    new SabberStoneCore.Auras.AdaptiveCostEffect(_ => observableForeign).Activate(s.Held);
                    int quoted = s.Held.Cost;
                    s.Held.OngoingEffect?.Remove();
                    return quoted == s.Price;
                }))
                    requiredForeign = observableForeign;
            }
            int alreadyForeign = copyChooser.DeckZone.Count(x =>
                copy.HistoryFacts.Query.KnownOrigin(x.Id, copyChooser.Id) == false
                || sampledOrigins.TryGetValue(x.Id, out bool orig) && !orig);
            if (alreadyForeign < requiredForeign)
                foreach (var slot in copyChooser.DeckZone.OfType<EngineUnknown>().OrderBy(x => x.Id))
                {
                    if (alreadyForeign >= requiredForeign) break;
                    if (copy.HistoryFacts.Query.KnownOrigin(slot.Id, copyChooser.Id) != null) continue;
                    if (sampledOrigins.TryGetValue(slot.Id, out bool orig) && !orig) continue;
                    sampledOrigins[slot.Id] = false;
                    alreadyForeign++;
                }
        }
        AssumeFairOrigins(exact ? sourceHistory : null, copy, sampledOrigins,
            replyIds?.ToDictionary(p => p.Value, p => p.Key));
        if (malevolentStrikes.Count != 0)
        {
            int baselineNonOriginal = copyChooser.DeckZone.Count(x =>
                !copy.HistoryFacts.Query.StartedInDeck(x.Id, copyChooser.Id));
            foreach (var (held, price, rootDiscount) in malevolentStrikes)
            {
                int anchoredDiscount = rootDiscount;
                if (baselineNonOriginal > rootDiscount)
                {
                    new SabberStoneCore.Auras.AdaptiveCostEffect(_ => baselineNonOriginal).Activate(held);
                    int quoted = held.Cost;
                    held.OngoingEffect?.Remove();
                    if (quoted == price) anchoredDiscount = baselineNonOriginal;
                }
                new SabberStoneCore.Auras.AdaptiveCostEffect(p =>
                {
                    int currentNonOriginal = p.Controller.DeckZone.Count(x =>
                        !p.Game.HistoryFacts.Query.StartedInDeck(x.Id, p.Controller.Id));
                    return Math.Min(p.Controller.DeckZone.Count,
                        Math.Max(0, anchoredDiscount + (currentNonOriginal - baselineNonOriginal)));
                }).Activate(held);
            }
        }
        // Masking removed the holder's attachments; restore only the public minions, after every id is final.
        if (publicHand != null)
            foreach (var pair in publicHand.Where(p => p.Value.Captured != null)) {
                int held = canonicalIds != null && canonicalIds.TryGetValue(pair.Key, out int mapped) ? mapped : pair.Key;
                var holder = copy.IdEntityDic[held]; var controller = holder.Controller;
                foreach (string captured in pair.Value.Captured)
                    Enchantment.GetInstance(controller, controller.Hero, holder, Cards.FromId(pair.Value.CaptureEffect)).CapturedCard = Cards.FromId(captured);
            }
#endif
        var result = new FairBotState(copy, owner, style, keep, secretCount,
            new ReadOnlyDictionary<string, int>(new SortedDictionary<string, int>(known, StringComparer.Ordinal)),
            options?.MaterializeOwnDeckTriggers == true, secretSlots);
        result.fallbackEvaluator = options?.FallbackEvaluator;
        result.discards = new PrivateDiscardTally();
        if (!exact && options?.TrackOwnDeck == true) {
            result.deckRoots = new[] { copy.Player1, copy.Player2 }.ToDictionary(p => p.PlayerId, p => new HashSet<int>(p.DeckZone.Select(c => c.Id)));
        }
#if ENGINE_SOURCE
        result.sampledBranchIds = sampledBranches;
        result.opaqueQuestRewards = opaqueRewards.ToDictionary(p => canonicalIds != null && canonicalIds.TryGetValue(p.Key, out int id) ? id : p.Key, p => p.Value);
#endif
        return result;
    }
#if ENGINE_SOURCE
    // Every erased origin gets a fair belief, so origin-reading cards resolve in search instead of failing closed:
    // the owner's sampled deck slots use the sample's origin; a reply view keeps its parent fair view's beliefs;
    // any other hidden actor (masked hand/deck card) is assumed to have started in its controller's deck.
    private static void AssumeFairOrigins(SabberStoneCore.Model.HistoryQuery parent, EngineGame copy, IReadOnlyDictionary<int, bool> sampled,
        IReadOnlyDictionary<int, int> sourceIds)
    {
        var query = copy.HistoryFacts.Query;
        var initial = new List<KeyValuePair<int, int>>();
        var foreign = new List<int>();
        foreach (var actor in copy.IdEntityDic.Values)
        {
            if (query.KnownOrigin(actor.Id, actor.Controller.Id) != null) continue;
            bool started;
            int controller = actor.Controller.Id, sourceId = actor.Id;
            if (sampled.TryGetValue(actor.Id, out started)) { }
            else if (parent != null && (sourceIds == null || sourceIds.TryGetValue(actor.Id, out sourceId))
                && parent.KnownOrigin(sourceId, copy.Player1.Id) is bool first
                && parent.KnownOrigin(sourceId, copy.Player2.Id) is bool second)
            {
                started = first || second;
                controller = first ? copy.Player1.Id : copy.Player2.Id;
            }
            else started = true;
            if (started) initial.Add(new KeyValuePair<int, int>(actor.Id, controller));
            else foreign.Add(actor.Id);
        }
        copy.HistoryFacts.AssumeOrigins(initial, foreign);
    }
    private static readonly FieldInfo entityCount = typeof(EntityList).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo zoneEntities = typeof(SabberStoneCore.Model.Zones.Zone<IPlayable>).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly PropertyInfo enchantmentCreator = typeof(Enchantment).GetProperty(nameof(Enchantment.Creator));
    private static readonly PropertyInfo enchantmentTarget = typeof(Enchantment).GetProperty(nameof(Enchantment.Target));
    // A public aura can still refresh onto a neighbour while that neighbour is masked (the hidden card's id is reused),
    // leaving an enchantment whose Target is Unknown: its presence and counters describe a hidden card. Retire every
    // such enchantment the same way Mask retires attachments (structural Unknown, references redacted).
    private static readonly Dictionary<CardClass, string[]> secretPools = new Dictionary<CardClass, string[]>();
    private static bool IsClassicSecret(EngineCard card) => Cards.IsFormatLegal(card, FormatType.FT_CLASSIC);

    // Overlay candidates come only from the public hero and match format, never the boss's live deck.
    internal static IEnumerable<EngineCard> TrackerSecretPool(SabberStoneCore.Config.GenerationFormat format, CardClass heroClass, string heroId)
    {
        var classes = heroId == "LOOTA_BOSS_48h"
            ? new[] { CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.ROGUE }
            : new[] { heroClass };
        var cards = format == SabberStoneCore.Config.GenerationFormat.Wild
            ? Cards.All.Where(card => classes.Contains(card.Class) && card.IsSecret && Cards.IsFormatLegal(card, FormatType.FT_WILD))
            : classes.SelectMany(cls => SecretPool(format, cls)).Select(Cards.FromId);
        // Elder Brandlemar's public Hero Power (Dampen Magic) installs Counterspell despite Shaman having no class Secrets.
        if (heroId == "LOOTA_BOSS_35h")
        {
            var counterspell = Cards.FromId("EX1_287");
            if (counterspell != null) cards = cards.Concat(new[] { counterspell });
        }
        return cards.Where(card => card.Power?.Trigger != null && !card.IsQuest)
            .OrderBy(card => card.Id, StringComparer.Ordinal).GroupBy(card => card.Name).Select(group => group.First());
    }

    private static string[] SecretPool(SabberStoneCore.Config.GenerationFormat format, CardClass cardClass)
    {
        if (format == SabberStoneCore.Config.GenerationFormat.Classic)
            return ClassicSecrets.Value.Where(card => card.Class == cardClass).Select(card => card.Id).ToArray();
        lock (secretPools)
        {
            string[] pool;
            if (secretPools.TryGetValue(cardClass, out pool)) return pool;
            var policy = OfflinePoolPolicy.Load();
            pool = SabberStoneCore.CardSets.Client.StandardSets.CollectibleIds.Select(Cards.FromId)
                .Where(card => card != null && card.Implemented && card.IsSecret && card.Class == cardClass && policy.AllowsCard(card))
                .Select(card => card.Id).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            secretPools.Add(cardClass, pool);
            return pool;
        }
    }
    private IReadOnlyList<string[]> secretWorlds;
    private bool secretWorldsComplete;
    private double secretWorldPriorMass;
    // A certificate covers every ordered assignment. Overflow still supplies bounded hypotheses to heuristic replay.
    internal IReadOnlyList<string[]> OpponentSecretWorlds()
    {
        var worlds = PlausibleOpponentSecretWorlds(out bool complete, out _);
        return complete ? worlds : null;
    }
    internal IReadOnlyList<string[]> PlausibleOpponentSecretWorlds(out bool complete, out double priorMass)
    {
        if (secretWorlds != null) { complete = secretWorldsComplete; priorMass = secretWorldPriorMass; return secretWorlds; }
        complete = true;
        priorMass = 1;
        if (opponentSecretCount == 0 || Bot.Opponent.SecretZone.Any(c => c.IsSecret)) return Array.Empty<string[]>();
        bool classic = game.PoolFormat == SabberStoneCore.Config.GenerationFormat.Classic;
        bool IsCandidate(EngineCard card) => card != null && card.IsSecret && (classic ? IsClassicSecret(card)
            : !card.Id.StartsWith("VAN_", StringComparison.Ordinal));
        var prior = CardFrequencies.ForOrEmpty(Bot.Opponent.BaseClass).Where(f => IsCandidate(Cards.FromId(f.CardId)))
            .ToDictionary(f => f.CardId, f => f.Weight, StringComparer.Ordinal);
        var pool = new HashSet<string>(SecretPool(game.PoolFormat, Bot.Opponent.BaseClass), StringComparer.Ordinal);
        pool.UnionWith(prior.Keys);
        bool broad = game.HistoryFacts.RecordCount > RootHistoryLimit, spellResolved = false;
        if (broad) complete = false; // The work cap must not turn a partial history into a certificate.
        else {
            var history = game.HistoryFacts.Query;
            var publicCards = history.Events<HistoryCardFact>().Where(f => f.DefinitionKnown).ToArray();
            pool.UnionWith(publicCards.Where(f => f.ControllerId == Bot.Opponent.Id && IsCandidate(Cards.FromAssetId(f.DbfId)))
                .Select(f => Cards.FromAssetId(f.DbfId).Id));
            var knownNonSecrets = new HashSet<int>(publicCards.Where(f => f.EntityId != 0
                && !Cards.FromAssetId(f.DbfId).IsSecret).Select(f => f.EntityId));
            long firstTurn = history.Events<TurnStartedFact>().Select(f => f.Sequence).DefaultIfEmpty(0).First();
            var hiddenPlays = history.Plays().Where(f => f.ControllerId == Bot.Opponent.Id && !f.DefinitionKnown).ToArray();
            long lastSecretPlay = hiddenPlays.Length == opponentSecretCount ? hiddenPlays.Max(f => f.Sequence) : long.MaxValue;
            // Our spell resolved while every Secret that is still hidden was already in play.
            spellResolved = history.Events<SpellCastFact>().Any(f => f.Sequence > lastSecretPlay && f.ControllerId == Bot.Id
                && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed);
            // Coin and ordinary hero powers do not create off-class Secrets. Unexplained installation,
            // generation, transfer or shuffle widens to every implemented Secret, including historical sets.
            broad = firstTurn == 0
                || hiddenPlays.Length != opponentSecretCount
                || history.HandEntries().Any(f => f.Sequence > firstTurn && f.Sequence <= lastSecretPlay && f.ControllerId == Bot.Opponent.Id
                    && f.EntryKind == HistoryHandEntryKind.Generated && !knownNonSecrets.Contains(f.EntityId))
                || history.Events<ShuffleOperationFact>().Any(f => f.Sequence > firstTurn && f.Sequence <= lastSecretPlay && f.DestinationControllerId == Bot.Opponent.Id)
                || history.Events<CardTransferredFact>().Any(f => f.ControllerId == Bot.Opponent.Id)
                || publicCards.Any(f => Cards.FromAssetId(f.DbfId).Id == "TIME_860");
        }
        if (broad || pool.Count < opponentSecretCount)
            pool.UnionWith(classic ? ClassicSecrets.Value.Select(card => card.Id) : AllImplementedSecrets.Value);
        if (spellResolved) pool.RemoveWhere(StopsAnySpell);
        // Priors order work only: even tiny-prior blockers remain in exhaustive certification.
        var ordered = pool.OrderByDescending(id => prior.TryGetValue(id, out double weight) ? weight : 0)
            .ThenBy(id => id, StringComparer.Ordinal).ToArray();
        // Include omitted assignments in the denominator without enumerating them (ordered, distinct weighted draws).
        var mass = new double[opponentSecretCount + 1]; mass[0] = 1;
        foreach (string id in ordered) {
            double weight = prior.TryGetValue(id, out double frequency) ? frequency : .001;
            for (int n = opponentSecretCount; n > 0; n--) mass[n] += mass[n - 1] * weight;
        }
        priorMass = mass[opponentSecretCount];
        for (int n = 2; n <= opponentSecretCount; n++) priorMass *= n;
        var worlds = new List<string[]>();
        var selected = new string[opponentSecretCount];
        bool Visit(int depth)
        {
            if (depth == selected.Length) {
                if (worlds.Count == 128) return false;
                worlds.Add((string[])selected.Clone()); return true;
            }
            foreach (string id in ordered) {
                bool used = false;
                for (int j = 0; j < depth; j++) if (selected[j] == id) used = true;
                if (used) continue;
                selected[depth] = id;
                if (!Visit(depth + 1)) return false;
            }
            return true;
        }
        complete &= Visit(0) && worlds.Count != 0;
        secretWorldsComplete = complete;
        secretWorldPriorMass = priorMass;
        return secretWorlds = worlds;
    }
    // A Secret that goes off on any spell the opponent casts (Counterspell). One that also needs a target is not ruled out, nor one
    // whose effect can fail unseen: Mana Bind stays in play while its owner's hand is full. Only a counter interrupts the cast at once.
    private static bool StopsAnySpell(string id)
    {
        var trigger = Cards.FromId(id).Power?.Trigger;
        return trigger != null && trigger.Type == SabberStoneCore.Enums.TriggerType.CAST_SPELL
            && trigger.Condition == null && trigger.OwnerCondition == null && trigger.FastExecution;
    }
    private static readonly Lazy<EngineCard[]> ClassicSecrets = new Lazy<EngineCard[]>(() => Cards.All
        .Where(card => card.IsSecret && IsClassicSecret(card)).OrderBy(card => card.Id, StringComparer.Ordinal).ToArray());
    private static readonly Lazy<string[]> AllImplementedSecrets = new Lazy<string[]>(() => Cards.All
        .Where(c => c.Implemented && c.IsSecret && !c.Id.StartsWith("VAN_", StringComparison.Ordinal))
        .Select(c => c.Id).Distinct(StringComparer.Ordinal).ToArray());
    internal FairBotState WithOpponentSecrets(IReadOnlyList<string> secrets, int sample)
    {
        if (secrets.Count != opponentSecretSlots.Length) throw new ArgumentException("Sample must match the reserved Secret slots.", nameof(secrets));
        var state = WithArtificialSeed(sample);
        for (int i = 0; i < secrets.Count; i++) {
            var actor = EngineEntity.FromCard(state.Bot.Opponent, Cards.FromId(secrets[i]),
                zone: state.Bot.Opponent.SecretZone, id: opponentSecretSlots[i]);
            actor.Card.Power?.Trigger?.Activate(actor);
        }
        return state;
    }
    private static int StableHash(IEnumerable<string> ids, int seed)
    {
        unchecked
        {
            uint hash = 2166136261u ^ (uint)seed;
            foreach (string id in ids) { foreach (char c in id) hash = (hash ^ c) * 16777619u; hash = (hash ^ '|') * 16777619u; }
            return (int)hash;
        }
    }
    private static void SampleOwnSecrets(EngineGame game, int botId, int seed)
    {
        var bot = game.Player1.PlayerId == botId ? game.Player1 : game.Player2;
        var own = bot.SecretZone.Where(card => card.IsSecret).OrderBy(card => card.Id).ToArray();
        if (own.Length == 0) return;
        // Remove all private Secrets first so later real slots never bias earlier slots' sampling pools.
        foreach (var old in own)
        {
            old.ActivatedTrigger?.Remove(); old.OngoingEffect?.Remove();
            bot.SecretZone.Remove(old);
        }
        var pool = SecretPool(game.PoolFormat, bot.BaseClass).ToList();
        var random = new Random(seed);
        foreach (var old in own)
        {
            var free = pool.Where(id => !bot.SecretZone.Any(c => c.Card.Id == id)).ToList();
            if (free.Count == 0) { bot.SetasideZone.Add(old); Mask(game, bot, old); continue; }
            var fresh = EngineEntity.FromCard(bot, Cards.FromId(free[random.Next(free.Count)]), zone: bot.SecretZone, id: old.Id);
            fresh.Card.Power?.Trigger?.Activate(fresh);
        }
    }
#if ENGINE_SOURCE
    private sealed class PlayBlockFrame
    {
        public int Source;
        public int Occ = -1;
        public bool Committed;
        public PlayBlockFrame(int source, int occ = -1, bool committed = false) { Source = source; Occ = occ; Committed = committed; }
    }
    private static readonly Race[] SpiritQuestTypes = {
        Race.BEAST, Race.DEMON, Race.DRAGON, Race.ELEMENTAL, Race.MECHANICAL,
        Race.MURLOC, Race.PIRATE, Race.TOTEM, Race.UNDEAD, Race.NAGA, Race.QUILBOAR, Race.DRAENEI
    };
    private static readonly int[] MageQuestSchools = { 2, 3, 1 }; // Fire, Frost, Arcane (StormwindModules).
    // Rebuild publicly observable opponent quest tracking strictly from qualifying projected fair-history events
    // anchored to public PowerHistory PLAY/resumed-POWER -> QUEST_PROGRESS transitions (same public wire-protocol
    // pattern as PublicHandKnowledge.QuestRewards). Never reads hidden entity names/tags, countered plays/minions,
    // or non-player repeat casts, and aligns bounced/replayed entities by exact occurrence index.
    private static bool IsSupportedTrackedQuest(string cid) =>
        cid == "TLC_229" || cid == "SW_433" || cid == "SW_433t" || cid == "SW_433t2"
        || cid == "SW_450" || cid == "SW_450t" || cid == "SW_450t2"
        || cid == "SW_313" || cid == "SW_313t" || cid == "SW_313t2";
    private static void ReconstructPublicOpponentQuestProgress(EngineGame source, EngineGame copy, EngineController opp)
    {
        var quests = opp.SecretZone.ModernQuests;
        if (quests == null || quests.Count == 0) return;
        var supportedQuests = quests.Where(q => q.QuestProgress > 0 && IsSupportedTrackedQuest(q.Card.Id)).ToArray();
        if (supportedQuests.Length == 0) return;
        if (copy.HistoryFacts.RecordCount > RootHistoryLimit || source.HistoryFacts.RecordCount > RootHistoryLimit)
        {
            HistoryLimitLog?.Invoke("fair-quest-reconstruction-limit facts=" + source.HistoryFacts.RecordCount
                + " copy=" + copy.HistoryFacts.RecordCount);
            return;
        }
        var completedPlaySeq = copy.HistoryFacts.Query.Events<CardPlayCompletedFact>()
            .Where(f => f.ControllerId == opp.Id)
            .GroupBy(f => f.PlayId).ToDictionary(g => g.Key, g => g.Max(x => x.Sequence));
        var summonIncarnationByPlayId = copy.HistoryFacts.Query.Events<MinionSummonedFact>()
            .Where(f => f.FromPlayId > 0)
            .GroupBy(f => f.FromPlayId).ToDictionary(g => g.Key, g => g.First().Incarnation);
        var magneticCreatorIds = new HashSet<int>();
        foreach (var ench in copy.IdEntityDic.Values.OfType<Enchantment>())
        {
            if (ench.Controller != opp) continue;
            int creatorId = ench[GameTag.CREATOR] > 0 ? ench[GameTag.CREATOR] : (ench.Creator?.Id ?? 0);
            if (creatorId > 0) magneticCreatorIds.Add(creatorId);
        }
        var allPlays = copy.HistoryFacts.Query.Events<CardPlayedFact>()
            .Where(f => f.ControllerId == opp.Id).ToArray();
        var castStarts = copy.HistoryFacts.Query.Events<SpellCastFact>()
            .Where(f => f.ControllerId == opp.Id && f.Outcome == HistoryCastOutcome.Started)
            .GroupBy(f => f.CastId).ToDictionary(g => g.Key, g => g.First().Sequence);
        var allPlayerCasts = copy.HistoryFacts.Query.Events<SpellCastFact>()
            .Where(f => f.ControllerId == opp.Id && f.CasterKind == HistoryCastKind.Player && f.Outcome != HistoryCastOutcome.Started).ToArray();

        // Pair each spell play chronologically with its own player cast within [play.Sequence, nextSpellPlay.Sequence)
        // (handles bounced spells countered on replay without a cast-less play stealing the next spell's cast).
        var spellPlays = allPlays.Where(p => p.CardType == CardType.SPELL).ToArray();
        var playSpellCast = new Dictionary<long, SpellCastFact>();
        int castCursor = 0;
        for (int i = 0; i < spellPlays.Length; i++)
        {
            var play = spellPlays[i];
            long nextSeq = i + 1 < spellPlays.Length ? spellPlays[i + 1].Sequence : 0;
            while (castCursor < allPlayerCasts.Length)
            {
                var candidate = allPlayerCasts[castCursor];
                long cStart = castStarts.TryGetValue(candidate.CastId, out long cs) ? cs : candidate.Sequence;
                if (cStart < play.Sequence) { castCursor++; continue; }
                if (nextSeq > 0 && cStart >= nextSeq) break;
                playSpellCast[play.PlayId] = candidate;
                castCursor++;
                break;
            }
        }

        bool IsQualifyingPlay(CardPlayedFact play)
        {
            if (play == null || !completedPlaySeq.ContainsKey(play.PlayId)) return false;
            if (play.CardType == CardType.MINION)
            {
                if (summonIncarnationByPlayId.ContainsKey(play.PlayId)) return true;
                return play.DefinitionKnown && Cards.FromAssetId(play.DbfId)[GameTag.MODULAR] != 0
                    && magneticCreatorIds.Contains(play.EntityId);
            }
            if (play.CardType == CardType.SPELL && playSpellCast.TryGetValue(play.PlayId, out var sc)
                && sc.Outcome != HistoryCastOutcome.Completed)
                return false;
            return true;
        }

        // Map each quest entity ID -> sequence of public (Source, Occurrence) card-play triggers (including resumed
        // suspended DecisionBattlecry POWER blocks per DecisionBattlecry.cs:89) that raised QUEST_PROGRESS.
        // Only commit a PLAY block when NUM_CARDS_PLAYED_THIS_TURN > 0 is written (PlayCard.cs:121), establishing an
        // exact 1-to-1 bijection with HistoryFacts CardPlayedFact across both controllers while ignoring Location,
        // Starship, Rift, Hero Power, and EffectPlay blocks. Also track active quest stages to retain publicly
        // established duplicate spell schools for SW_450 after hidden Secrets.
        var questIds = new HashSet<int>(supportedQuests.Select(q => q.Id));
        var progressTriggers = new Dictionary<int, List<(int Source, int Occurrence)>>();
        var firstProgress = new Dictionary<int, int>();
        var lastProgress = new Dictionary<int, int>();
        var cardPlayOcc = new Dictionary<int, int>();
        var activeQuestStage = new HashSet<int>();
        var playsDuringQuest = new Dictionary<int, List<(int Source, int Occurrence)>>();
        var allWireCardPlays = new List<(int Source, int Occurrence)>();
        var rawPackets = source?.PowerHistory?.Full;
        var fullPackets = rawPackets != null && rawPackets.Count <= RootPacketHistoryLimit ? rawPackets : null;
        if (fullPackets != null)
        {
            var playStack = new Stack<PlayBlockFrame>();
            var isPlayOrResume = new Stack<bool>();
            foreach (var packet in fullPackets)
            {
                if (packet is SabberStoneCore.Kettle.PowerHistoryBlockStart bs)
                {
                    if (bs.BlockType == BlockType.PLAY && !(bs is SabberStoneCore.Kettle.PowerHistoryEffectPlayStart))
                    {
                        playStack.Push(new PlayBlockFrame(bs.Source));
                        isPlayOrResume.Push(true);
                    }
                    else if (bs.BlockType == BlockType.POWER && playStack.Count == 0
                        && cardPlayOcc.TryGetValue(bs.Source, out int prevOcc) && prevOcc > 0)
                    {
                        // Resumed suspended DecisionBattlecry emits a top-level POWER block for the original play source.
                        playStack.Push(new PlayBlockFrame(bs.Source, prevOcc - 1, true));
                        isPlayOrResume.Push(true);
                    }
                    else
                    {
                        isPlayOrResume.Push(false);
                    }
                }
                else if (packet is SabberStoneCore.Kettle.PowerHistoryBlockEnd)
                {
                    if (isPlayOrResume.Count > 0 && isPlayOrResume.Pop() && playStack.Count > 0)
                        playStack.Pop();
                }
                else if (packet is SabberStoneCore.Kettle.PowerHistoryFullEntity fe)
                {
                    if (fe.Entity != null && questIds.Contains(fe.Entity.Id)
                        && fe.Entity.Tags.TryGetValue(GameTag.ZONE, out int z) && z == (int)EngineZone.SECRET
                        && activeQuestStage.Add(fe.Entity.Id))
                    {
                        playsDuringQuest[fe.Entity.Id] = new List<(int, int)>();
                    }
                }
                else if (packet is SabberStoneCore.Kettle.PowerHistoryTagChange tc)
                {
                    if (tc.Tag == GameTag.NUM_CARDS_PLAYED_THIS_TURN && tc.Value > 0
                        && playStack.Count > 0 && !playStack.Peek().Committed)
                    {
                        var frame = playStack.Peek();
                        int occ = cardPlayOcc.TryGetValue(frame.Source, out int n) ? n : 0;
                        cardPlayOcc[frame.Source] = occ + 1;
                        frame.Occ = occ;
                        frame.Committed = true;
                        allWireCardPlays.Add((frame.Source, occ));
                        foreach (int qid in activeQuestStage)
                            playsDuringQuest[qid].Add((frame.Source, occ));
                    }
                    else if (tc.Tag == GameTag.ZONE && tc.Value == (int)EngineZone.SECRET && questIds.Contains(tc.EntityId))
                    {
                        if (activeQuestStage.Add(tc.EntityId))
                            playsDuringQuest[tc.EntityId] = new List<(int, int)>();
                    }
                    else if (tc.Tag == GameTag.QUEST_PROGRESS && tc.Value > 0 && questIds.Contains(tc.EntityId))
                    {
                        if (!firstProgress.ContainsKey(tc.EntityId)) firstProgress[tc.EntityId] = tc.Value;
                        int prev = lastProgress.TryGetValue(tc.EntityId, out int p) ? p : 0;
                        if (tc.Value <= prev) continue;
                        lastProgress[tc.EntityId] = tc.Value;
                        if (playStack.Count == 0 || !playStack.Peek().Committed) continue;
                        var frame = playStack.Peek();
                        if (!progressTriggers.TryGetValue(tc.EntityId, out var list))
                            progressTriggers[tc.EntityId] = list = new List<(int, int)>();
                        list.Add((frame.Source, frame.Occ));
                    }
                }
            }
        }

        // Bridge wire (Source, Occurrence) -> Sequence using source facts ONLY (indexed across both controllers
        // and suffix-aligned against partial PowerHistory), then read strictly from projected copy facts.
        // This preserves always-public PaidCost on hidden Secrets (EntityId == 0 in projected history) without leaking definitions.
        var projectedPlaysBySeq = allPlays.ToDictionary(f => f.Sequence);
        var sourcePlaySeqs = source.HistoryFacts.Query.Events<CardPlayedFact>()
            .GroupBy(f => f.EntityId).ToDictionary(g => g.Key, g => g.Select(f => f.Sequence).ToList());
        bool TryGetPlay(int entityId, int occ, out CardPlayedFact fact, bool confirmedProgress = false)
        {
            fact = null;
            if (!sourcePlaySeqs.TryGetValue(entityId, out var seqs)) return false;
            if (!cardPlayOcc.TryGetValue(entityId, out int wireCount) || wireCount <= 0) return false;
            int idx = seqs.Count - wireCount + occ;
            if (occ < 0 || occ >= wireCount || idx < 0 || idx >= seqs.Count) return false;
            return projectedPlaysBySeq.TryGetValue(seqs[idx], out fact) && (confirmedProgress || IsQualifyingPlay(fact));
        }
        bool TryGetCast(int entityId, int occ, out SpellCastFact fact, bool confirmedProgress = false)
        {
            fact = null;
            return TryGetPlay(entityId, occ, out var play, confirmedProgress)
                && playSpellCast.TryGetValue(play.PlayId, out fact)
                && (confirmedProgress || fact.Outcome == HistoryCastOutcome.Completed);
        }
        bool HasInGraveyard(int dbfId) => opp.GraveyardZone.Any(c => c.Card.AssetId == dbfId);
        int BitCount(int m) { int c = 0; while (m != 0) { m &= m - 1; c++; } return c; }

        foreach (var q in supportedQuests)
        {
            if (q.QuestProgress <= 0) continue;
            string cid = q.Card.Id;
            bool hasWireTriggers = progressTriggers.TryGetValue(q.Id, out var triggers) && triggers.Count > 0
                && firstProgress.TryGetValue(q.Id, out int fp) && fp == 1 && triggers.Count >= q.QuestProgress;
            long fallbackStart = allPlays.LastOrDefault(f => f.EntityId == q.Id)?.Sequence ?? 0;

            if (cid == "TLC_229")
            {
                var masks = new List<int>(6);
                void TryAdd(CardPlayedFact play)
                {
                    if (play == null || play.CardType != CardType.MINION || !play.DefinitionKnown) return;
                    int mask = 0;
                    for (int i = 0; i < SpiritQuestTypes.Length; i++)
                        if (play.Races.Contains(Race.ALL) || play.Races.Contains(SpiritQuestTypes[i])) mask |= 1 << i;
                    if (mask == 0 || masks.Count >= 6 || masks.Count >= q.QuestProgress) return;
                    var trial = masks.Append(mask).ToArray();
                    var assigned = Enumerable.Repeat(-1, SpiritQuestTypes.Length).ToArray();
                    bool Match(int idx, bool[] seen)
                    {
                        for (int t = 0; t < SpiritQuestTypes.Length; t++)
                        {
                            if ((trial[idx] & (1 << t)) == 0 || seen[t]) continue;
                            seen[t] = true;
                            if (assigned[t] < 0 || Match(assigned[t], seen)) { assigned[t] = idx; return true; }
                        }
                        return false;
                    }
                    for (int i = 0; i < trial.Length; i++)
                        if (!Match(i, new bool[SpiritQuestTypes.Length])) return;
                    masks.Add(mask);
                }
                if (hasWireTriggers)
                {
                    foreach (var trig in triggers)
                        if (TryGetPlay(trig.Source, trig.Occurrence, out var play, confirmedProgress: true)) TryAdd(play);
                }
                else
                {
                    foreach (var play in allPlays)
                        if (play.Sequence > fallbackStart && IsQualifyingPlay(play)) TryAdd(play);
                }
                for (int i = 0; i < masks.Count; i++) q[(GameTag)(33060 + i)] = masks[i];
            }
            else if (cid == "SW_433" || cid == "SW_433t" || cid == "SW_433t2")
            {
                int targetStage = cid == "SW_433" ? 0 : cid == "SW_433t" ? 1 : 2;
                int[][] stageCosts = { new[] { 2, 3, 4 }, new[] { 5, 6 }, new[] { 7, 8 } };
                int mask = 0;
                if (hasWireTriggers)
                {
                    foreach (var trig in triggers)
                    {
                        if (!TryGetPlay(trig.Source, trig.Occurrence, out var play, confirmedProgress: true)) continue;
                        int idx = Array.IndexOf(stageCosts[targetStage], play.PaidCost);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                else
                {
                    long startSeq = targetStage == 0 ? fallbackStart : (allPlays.LastOrDefault(f => f.DefinitionKnown && f.DbfId == 64349)?.Sequence ?? 0);
                    if (targetStage == 0 || startSeq > 0)
                    {
                        var events = new List<(CardPlayedFact Play, bool Countered)>();
                        var counteredPos = new Dictionary<int, int>();
                        var counteredIdx = new List<int>();
                        foreach (var play in allPlays)
                        {
                            if (play.Sequence <= startSeq || play.EntityId == q.Id) continue;
                            bool qualifying = IsQualifyingPlay(play);
                            bool countered = !qualifying && play.CardType == CardType.SPELL
                                && completedPlaySeq.ContainsKey(play.PlayId)
                                && playSpellCast.TryGetValue(play.PlayId, out var sc) && sc.Outcome == HistoryCastOutcome.Countered;
                            if (!qualifying && !countered) continue;
                            int ei = events.Count;
                            events.Add((play, countered));
                            if (countered)
                            {
                                bool relevant = false;
                                for (int s = 0; s <= targetStage; s++)
                                    if (Array.IndexOf(stageCosts[s], play.PaidCost) >= 0) { relevant = true; break; }
                                if (relevant) { counteredPos[ei] = counteredIdx.Count; counteredIdx.Add(ei); }
                            }
                        }
                        int subsetCount = counteredIdx.Count <= 10 ? (1 << counteredIdx.Count) : 1;
                        int consistentCount = 0;
                        int commonMask = -1;
                        for (int sub = 0; sub < subsetCount; sub++)
                        {
                            int stage = 0, simMask = 0;
                            for (int ei = 0; ei < events.Count; ei++)
                            {
                                var ev = events[ei];
                                if (ev.Countered && (!counteredPos.TryGetValue(ei, out int bitIdx) || (sub & (1 << bitIdx)) == 0)) continue;
                                if (stage > targetStage) break;
                                int idx = Array.IndexOf(stageCosts[stage], ev.Play.PaidCost);
                                if (idx < 0) continue;
                                simMask |= 1 << idx;
                                if (simMask == (1 << stageCosts[stage].Length) - 1) { stage++; simMask = 0; }
                            }
                            if (stage == targetStage && BitCount(simMask) == q.QuestProgress)
                            {
                                commonMask = consistentCount == 0 ? simMask : (commonMask & simMask);
                                consistentCount++;
                            }
                        }
                        if (consistentCount > 0) mask = commonMask;
                    }
                    else if (!HasInGraveyard(64349))
                    {
                        foreach (var play in allPlays)
                        {
                            if (play.EntityId == q.Id || !IsQualifyingPlay(play)) continue;
                            int idx = Array.IndexOf(stageCosts[targetStage], play.PaidCost);
                            if (idx >= 0) mask |= 1 << idx;
                        }
                    }
                }
                // Preserve individually confirmed current-stage wire triggers even under partial PowerHistory.
                if (!hasWireTriggers && triggers != null)
                {
                    foreach (var trig in triggers)
                    {
                        if (!TryGetPlay(trig.Source, trig.Occurrence, out var play, confirmedProgress: true)) continue;
                        int idx = Array.IndexOf(stageCosts[targetStage], play.PaidCost);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                if (fullPackets != null)
                {
                    var stagePlays = playsDuringQuest.TryGetValue(q.Id, out var seenStagePlays) ? seenStagePlays : allWireCardPlays;
                    foreach (var sp in stagePlays)
                    {
                        if (!TryGetPlay(sp.Source, sp.Occurrence, out var play) || play.EntityId == q.Id) continue;
                        int idx = Array.IndexOf(stageCosts[targetStage], play.PaidCost);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                if (mask != 0) q[(GameTag)33075] = mask;
            }
            else if (cid == "SW_450" || cid == "SW_450t" || cid == "SW_450t2")
            {
                int targetStage = cid == "SW_450" ? 0 : cid == "SW_450t" ? 1 : 2;
                int mask = 0;
                if (hasWireTriggers)
                {
                    foreach (var trig in triggers)
                    {
                        if (!TryGetCast(trig.Source, trig.Occurrence, out var cast, confirmedProgress: true) || !cast.DefinitionKnown) continue;
                        int idx = Array.IndexOf(MageQuestSchools, cast.SpellSchool);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                else
                {
                    long startSeq = targetStage == 0 ? fallbackStart : (allPlays.LastOrDefault(f => f.DefinitionKnown && f.DbfId == 64488)?.Sequence ?? 0);
                    if (targetStage == 0 || startSeq > 0)
                    {
                        var events = new List<(SpellCastFact Cast, bool Countered)>();
                        var counteredPos = new Dictionary<int, int>();
                        var counteredIdx = new List<int>();
                        foreach (var cast in allPlayerCasts)
                        {
                            if (cast.Outcome != HistoryCastOutcome.Completed && cast.Outcome != HistoryCastOutcome.Countered) continue;
                            long castSeq = castStarts.TryGetValue(cast.CastId, out long cs) ? cs : cast.Sequence;
                            if (castSeq <= startSeq) continue;
                            bool countered = cast.Outcome == HistoryCastOutcome.Countered;
                            int ei = events.Count;
                            events.Add((cast, countered));
                            if (countered && (!cast.DefinitionKnown || Array.IndexOf(MageQuestSchools, cast.SpellSchool) >= 0))
                            {
                                counteredPos[ei] = counteredIdx.Count;
                                counteredIdx.Add(ei);
                            }
                        }
                        int subsetCount = counteredIdx.Count <= 10 ? (1 << counteredIdx.Count) : 1;
                        bool anyUncertain = false;
                        int consistentCount = 0;
                        int commonMask = -1;
                        for (int sub = 0; sub < subsetCount; sub++)
                        {
                            int stage = 0, simMask = 0, hiddenInTarget = 0, uncertainIdx = -1;
                            bool uncertain = false;
                            for (int ei = 0; ei < events.Count; ei++)
                            {
                                var ev = events[ei];
                                if (ev.Countered && (!counteredPos.TryGetValue(ei, out int bitIdx) || (sub & (1 << bitIdx)) == 0)) continue;
                                if (stage > targetStage) break;
                                if (!ev.Cast.DefinitionKnown)
                                {
                                    // A hidden cast before the target stage boundary makes the boundary uncertain; omit conservatively.
                                    if (stage < targetStage) { uncertain = true; uncertainIdx = ei; break; }
                                    hiddenInTarget++;
                                    continue;
                                }
                                int idx = Array.IndexOf(MageQuestSchools, ev.Cast.SpellSchool);
                                if (idx < 0) continue;
                                simMask |= 1 << idx;
                                if (simMask == 7) { stage++; simMask = 0; }
                            }
                            if (uncertain)
                            {
                                // Discard this subset if no completion of the remaining active events can reach (targetStage, q.QuestProgress).
                                int reachable = 1 << (stage * 7 + simMask);
                                for (int j = uncertainIdx; j < events.Count && reachable != 0; j++)
                                {
                                    var ej = events[j];
                                    if (ej.Countered && (!counteredPos.TryGetValue(j, out int jBit) || (sub & (1 << jBit)) == 0)) continue;
                                    int next = 0;
                                    if (ej.Cast.DefinitionKnown)
                                    {
                                        int jIdx = Array.IndexOf(MageQuestSchools, ej.Cast.SpellSchool);
                                        if (jIdx < 0) continue;
                                        for (int st = 0; st < 21; st++)
                                        {
                                            if ((reachable & (1 << st)) == 0) continue;
                                            int s = st / 7, m = st % 7;
                                            int nm = m | (1 << jIdx), ns = s;
                                            if (nm == 7) { ns++; nm = 0; }
                                            if (ns <= targetStage) next |= 1 << (ns * 7 + nm);
                                        }
                                    }
                                    else
                                    {
                                        next = reachable;
                                        for (int st = 0; st < 21; st++)
                                        {
                                            if ((reachable & (1 << st)) == 0) continue;
                                            int s = st / 7, m = st % 7;
                                            for (int jIdx = 0; jIdx < 3; jIdx++)
                                            {
                                                int nm = m | (1 << jIdx), ns = s;
                                                if (nm == 7) { ns++; nm = 0; }
                                                if (ns <= targetStage) next |= 1 << (ns * 7 + nm);
                                            }
                                        }
                                    }
                                    reachable = next;
                                }
                                bool feasible = false;
                                for (int m = 0; m < 7; m++)
                                    if ((reachable & (1 << (targetStage * 7 + m))) != 0 && BitCount(m) == q.QuestProgress) { feasible = true; break; }
                                if (feasible) { anyUncertain = true; break; }
                                continue;
                            }
                            int bits = BitCount(simMask);
                            if (stage == targetStage && bits <= q.QuestProgress && bits + hiddenInTarget >= q.QuestProgress)
                            {
                                commonMask = consistentCount == 0 ? simMask : (commonMask & simMask);
                                consistentCount++;
                            }
                        }
                        if (!anyUncertain && consistentCount > 0) mask = commonMask;
                    }
                    else if (!HasInGraveyard(64488))
                    {
                        foreach (var cast in allPlayerCasts)
                        {
                            if (cast.Outcome != HistoryCastOutcome.Completed || !cast.DefinitionKnown) continue;
                            int idx = Array.IndexOf(MageQuestSchools, cast.SpellSchool);
                            if (idx >= 0) mask |= 1 << idx;
                        }
                    }
                }
                // Preserve individually confirmed current-stage triggers and all public stage plays
                // (including plays before the first post-fork progress packet on an already-active stage).
                if (!hasWireTriggers && triggers != null)
                {
                    foreach (var trig in triggers)
                    {
                        if (!TryGetCast(trig.Source, trig.Occurrence, out var cast, confirmedProgress: true) || !cast.DefinitionKnown) continue;
                        int idx = Array.IndexOf(MageQuestSchools, cast.SpellSchool);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                if (fullPackets != null)
                {
                    var stagePlays = playsDuringQuest.TryGetValue(q.Id, out var seenStagePlays) ? seenStagePlays : allWireCardPlays;
                    foreach (var sp in stagePlays)
                    {
                        if (!TryGetCast(sp.Source, sp.Occurrence, out var cast) || !cast.DefinitionKnown) continue;
                        int idx = Array.IndexOf(MageQuestSchools, cast.SpellSchool);
                        if (idx >= 0) mask |= 1 << idx;
                    }
                }
                if (mask != 0) q[(GameTag)33075] = mask;
            }
            else if (cid == "SW_313" || cid == "SW_313t" || cid == "SW_313t2")
            {
                int targetStage = cid == "SW_313" ? 0 : cid == "SW_313t" ? 1 : 2;
                int slotCap = Math.Min(3, q.QuestProgress);
                var formChanges = copy.HistoryFacts.Query.Events<MinionFormChangedFact>().ToArray();
                int ResolvedIdentity(CardPlayedFact play)
                {
                    int curId = play.EntityId;
                    long curInc = summonIncarnationByPlayId.TryGetValue(play.PlayId, out long inc) ? inc : 0;
                    int dbfId = play.DbfId;
                    if ((curId > 0 || curInc > 0) && completedPlaySeq.TryGetValue(play.PlayId, out long endSeq))
                    {
                        foreach (var fc in formChanges)
                        {
                            if (fc.Sequence <= play.Sequence || fc.Sequence >= endSeq) continue;
                            bool match = (curInc > 0 && fc.OldIncarnation == curInc)
                                || (curInc == 0 && curId > 0 && fc.OldEntityId == curId);
                            if (match)
                            {
                                curId = fc.NewEntityId;
                                curInc = fc.NewIncarnation;
                                if (fc.NewDefinition != null && fc.NewDefinition.DbfId > 0) dbfId = fc.NewDefinition.DbfId;
                            }
                        }
                    }
                    return Cards.FromAssetId(dbfId).Identity;
                }
                var seen = new List<int>(3);
                void TryAdd(CardPlayedFact play)
                {
                    if (play == null || play.EntityId == q.Id || play.PaidCost != 1 || !play.DefinitionKnown) return;
                    int identity = ResolvedIdentity(play);
                    if (!seen.Contains(identity) && seen.Count < slotCap) seen.Add(identity);
                }
                if (hasWireTriggers)
                {
                    foreach (var trig in triggers)
                        if (TryGetPlay(trig.Source, trig.Occurrence, out var play, confirmedProgress: true)) TryAdd(play);
                }
                else
                {
                    long startSeq = targetStage == 0 ? fallbackStart : (allPlays.LastOrDefault(f => f.DefinitionKnown && f.DbfId == 64308)?.Sequence ?? 0);
                    if (targetStage == 0 || startSeq > 0)
                    {
                        var events = new List<(CardPlayedFact Play, bool Countered)>();
                        var counteredPos = new Dictionary<int, int>();
                        var counteredIdx = new List<int>();
                        foreach (var play in allPlays)
                        {
                            if (play.Sequence <= startSeq || play.EntityId == q.Id || play.PaidCost != 1) continue;
                            bool qualifying = IsQualifyingPlay(play);
                            bool countered = !qualifying && play.CardType == CardType.SPELL
                                && completedPlaySeq.ContainsKey(play.PlayId)
                                && playSpellCast.TryGetValue(play.PlayId, out var sc) && sc.Outcome == HistoryCastOutcome.Countered;
                            if (!qualifying && !countered) continue;
                            int ei = events.Count;
                            events.Add((play, countered));
                            if (countered) { counteredPos[ei] = counteredIdx.Count; counteredIdx.Add(ei); }
                        }
                        int subsetCount = counteredIdx.Count <= 10 ? (1 << counteredIdx.Count) : 1;
                        bool anyUncertain = false;
                        int consistentCount = 0;
                        HashSet<int> commonIds = null;
                        List<int> orderedFirst = null;
                        for (int sub = 0; sub < subsetCount; sub++)
                        {
                            int stage = 0, hiddenInTarget = 0, uncertainIdx = -1;
                            bool uncertain = false;
                            var simSeen = new List<int>(3);
                            for (int ei = 0; ei < events.Count; ei++)
                            {
                                var ev = events[ei];
                                if (ev.Countered && (!counteredPos.TryGetValue(ei, out int bitIdx) || (sub & (1 << bitIdx)) == 0)) continue;
                                if (stage > targetStage) break;
                                if (!ev.Play.DefinitionKnown)
                                {
                                    // A hidden 1-cost play before the target stage boundary makes the boundary uncertain; omit conservatively.
                                    if (stage < targetStage) { uncertain = true; uncertainIdx = ei; break; }
                                    hiddenInTarget++;
                                    continue;
                                }
                                int identity = ResolvedIdentity(ev.Play);
                                if (simSeen.Contains(identity)) continue;
                                simSeen.Add(identity);
                                if (simSeen.Count == 3) { stage++; simSeen.Clear(); }
                            }
                            if (uncertain)
                            {
                                // Discard this subset if no completion of the remaining active events can reach (targetStage, q.QuestProgress).
                                var frontier = new Dictionary<string, (int Stage, int[] Seen, int Hidden)>();
                                void AddState(Dictionary<string, (int Stage, int[] Seen, int Hidden)> dict, int s, int[] arr, int h)
                                {
                                    if (s > targetStage) return;
                                    var sorted = arr.Length <= 1 ? arr : arr.OrderBy(x => x).ToArray();
                                    string key = s + ":" + h + ":" + string.Join(",", sorted);
                                    if (!dict.ContainsKey(key)) dict[key] = (s, sorted, h);
                                }
                                AddState(frontier, stage, simSeen.ToArray(), 0);
                                bool feasible = false;
                                bool overflowed = false;
                                for (int j = uncertainIdx; j < events.Count && frontier.Count > 0; j++)
                                {
                                    var ej = events[j];
                                    if (ej.Countered && (!counteredPos.TryGetValue(j, out int jBit) || (sub & (1 << jBit)) == 0)) continue;
                                    var next = new Dictionary<string, (int Stage, int[] Seen, int Hidden)>();
                                    if (!ej.Play.DefinitionKnown)
                                    {
                                        foreach (var st in frontier.Values)
                                        {
                                            AddState(next, st.Stage, st.Seen, st.Hidden);
                                            if (st.Seen.Length + st.Hidden + 1 == 3)
                                                AddState(next, st.Stage + 1, Array.Empty<int>(), 0);
                                            else
                                                AddState(next, st.Stage, st.Seen, st.Hidden + 1);
                                        }
                                    }
                                    else
                                    {
                                        int jIdentity = ResolvedIdentity(ej.Play);
                                        foreach (var st in frontier.Values)
                                        {
                                            if (Array.IndexOf(st.Seen, jIdentity) >= 0)
                                            {
                                                AddState(next, st.Stage, st.Seen, st.Hidden);
                                            }
                                            else
                                            {
                                                if (st.Seen.Length + st.Hidden + 1 == 3)
                                                    AddState(next, st.Stage + 1, Array.Empty<int>(), 0);
                                                else
                                                    AddState(next, st.Stage, st.Seen.Append(jIdentity).ToArray(), st.Hidden);
                                                if (st.Hidden > 0)
                                                    AddState(next, st.Stage, st.Seen.Append(jIdentity).ToArray(), st.Hidden - 1);
                                            }
                                        }
                                    }
                                    frontier = next;
                                    if (frontier.Count > 64) { overflowed = true; feasible = true; break; }
                                }
                                if (!overflowed)
                                    feasible = frontier.Values.Any(st => st.Stage == targetStage && st.Seen.Length + st.Hidden == q.QuestProgress);
                                if (feasible) { anyUncertain = true; break; }
                                continue;
                            }
                            if (stage == targetStage && simSeen.Count <= q.QuestProgress && simSeen.Count + hiddenInTarget >= q.QuestProgress)
                            {
                                if (consistentCount == 0) { commonIds = new HashSet<int>(simSeen); orderedFirst = new List<int>(simSeen); }
                                else commonIds.IntersectWith(simSeen);
                                consistentCount++;
                            }
                        }
                        if (!anyUncertain && consistentCount > 0 && commonIds != null)
                        {
                            foreach (int id in orderedFirst)
                                if (commonIds.Contains(id) && seen.Count < slotCap) seen.Add(id);
                        }
                    }
                    else if (!HasInGraveyard(64308))
                    {
                        foreach (var play in allPlays)
                            if (IsQualifyingPlay(play)) TryAdd(play);
                    }
                }
                // Preserve individually confirmed current-stage wire triggers even under partial PowerHistory.
                if (!hasWireTriggers && triggers != null)
                {
                    foreach (var trig in triggers)
                        if (TryGetPlay(trig.Source, trig.Occurrence, out var play, confirmedProgress: true)) TryAdd(play);
                }
                if (fullPackets != null)
                {
                    var stagePlays = playsDuringQuest.TryGetValue(q.Id, out var seenStagePlays) ? seenStagePlays : allWireCardPlays;
                    foreach (var sp in stagePlays)
                        if (TryGetPlay(sp.Source, sp.Occurrence, out var play)) TryAdd(play);
                }
                for (int i = 0; i < seen.Count; i++) q[(GameTag)(33070 + i)] = seen[i];
            }
        }
    }
#endif
    private static void RedactHiddenTargetEnchantments(EngineGame game)
    {
        var orphans = game.IdEntityDic.Values.OfType<Enchantment>().Where(e => e.Target is EngineUnknown
            || e.Target is IPlayable target && game.IdEntityDic.TryGetValue(target.Id, out var live) && !ReferenceEquals(live, target))
            .ToArray();
        if (orphans.Length == 0) return;
        var replacements = new List<IPlayable>();
        foreach (var actor in orphans)
        {
            actor.ActivatedTrigger?.Remove(); actor.OngoingEffect?.Remove();
            (actor.Target as IPlayable)?.AppliedEnchantments?.Remove(actor);
            var redacted = new EngineUnknown(actor.Controller, new Dictionary<GameTag, int> {
                [GameTag.CONTROLLER] = actor.Controller.PlayerId, [GameTag.ZONE] = (int)EngineZone.REMOVEDFROMGAME
            }, actor.Id);
            game.IdEntityDic[actor.Id] = redacted;
            replacements.Add(redacted);
        }
        foreach (var actor in game.IdEntityDic.Values.OfType<Enchantment>())
            foreach (var replacement in replacements) actor.RedactReferencesForFairView(replacement);
    }
    private static readonly PropertyInfo effectFrames = typeof(SabberStoneCore.Model.Events.ResolutionScheduler).GetProperty("EffectFrames", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo[] assembleBodyFields = new[] { "_number", "_number1" }
        .Select(name => typeof(SabberStoneCore.Model.Effects.EffectFrame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
    private static readonly FieldInfo entityIdField = typeof(EngineEntity).GetField("<Id>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo enchantmentIdField = typeof(Enchantment).GetField("<Id>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo enchantmentCreatorIdField = typeof(Enchantment).GetField("_creatorId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo enchantmentTargetIdField = typeof(Enchantment).GetField("_targetId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo auraOwnerIdField = typeof(SabberStoneCore.Auras.Aura).GetField("_ownerId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo conditionalAuraTargetIdField = typeof(SabberStoneCore.Auras.ConditionalHeroPowerCostAura).GetField("_targetId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo conditionalAuraPresentationIdField = typeof(SabberStoneCore.Auras.ConditionalHeroPowerCostAura).GetField("_presentationId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo handAdjacencyTargetsField = typeof(SabberStoneCore.Auras.HandAdjacencyCostAura).GetField("_targets", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo handAdjacencyPresentationsField = typeof(SabberStoneCore.Auras.HandAdjacencyCostAura).GetField("_presentations", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo costManagerField = typeof(SabberStoneCore.Model.Entities.Playable).GetField("_costManager", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo costEffectsField = costManagerField.FieldType.GetField("_costEffects", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo adjacencySourcesField = costManagerField.FieldType.GetField("AdjacencySources", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo auraSetEffectsField = typeof(SabberStoneCore.Enchants.AuraEffects).GetField("_setEffects", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo controllerAuraSetEffectsField = typeof(SabberStoneCore.Enchants.ControllerAuraEffects).GetField("_setEffects", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo controllerAuraEntityIdField = typeof(SabberStoneCore.Enchants.ControllerAuraEffects).GetField("_controllerEntityId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo triggerSourceId = typeof(SabberStoneCore.Triggers.Trigger).GetField("_sourceId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly PropertyInfo historyFactsProp = typeof(EngineGame).GetProperty(nameof(EngineGame.HistoryFacts));
    private static readonly MethodInfo remapHistoryFacts = typeof(SabberStoneCore.Model.HistoryFacts).GetMethod("RemapEntityIds", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo clearWeaponsField = typeof(EngineGame).GetField("ClearWeapons", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo darkGiftRebirthsField = typeof(EngineGame).GetField("DarkGiftRebirths", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo prelateDeathEnchantmentsField = typeof(EngineGame).GetField("PrelateDeathEnchantments", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo spellCompletionField = typeof(EngineGame).GetField("SpellCompletion", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo spellSourceIdField = spellCompletionField.FieldType.GetField("SourceId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo spellTargetIdField = spellCompletionField.FieldType.GetField("TargetId", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo spellHandProgressField = spellCompletionField.FieldType.GetField("HandProgress", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly GameTag[] CanonicalEntityRefTags =
    {
        GameTag.CREATOR, GameTag.DISPLAYED_CREATOR, GameTag.PARENT_CARD,
        GameTag.LAST_CARD_PLAYED, GameTag.LAST_CARD_DRAWN, GameTag.LAST_CARD_DISCARDED,
        GameTag.ATTACHED, GameTag.LINKED_ENTITY, GameTag.PROXY_CTHUN,
        GameTag.WEAPON, GameTag.HERO_ENTITY, SabberStoneCore.Actions.BasicHeroPowerRules.SecondaryEntity,
        (GameTag)32120, SabberStoneCore.Actions.PayloadRules.Owner, SabberStoneCore.Actions.DiscoverRealRules.BoundEntity,
        (GameTag)33760, (GameTag)33761, (GameTag)33762, (GameTag)33770,
    };
    private static void RemapSetEffects(List<(GameTag Tag, int Source, int Value)> effects, Dictionary<int, int> ids, HashSet<int> dropped)
    {
        if (effects == null || effects.Count == 0) return;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            var e = effects[i];
            if (ids.TryGetValue(e.Source, out int mapped)) effects[i] = (e.Tag, mapped, e.Value);
            else if (dropped.Contains(e.Source)) effects.RemoveAt(i);
        }
    }
    private static void RemapIntList(List<int> list, Dictionary<int, int> ids, HashSet<int> removed)
    {
        if (list == null || list.Count == 0) return;
        var updated = new List<int>(list.Count);
        foreach (int id in list)
            if (ids.TryGetValue(id, out int mapped)) updated.Add(mapped);
            else if (!removed.Contains(id)) updated.Add(id);
        list.Clear();
        list.AddRange(updated);
    }
    private static void RemapDictionaryKeys(System.Collections.IDictionary dict, Dictionary<int, int> ids, HashSet<int> removed)
    {
        if (dict == null || dict.Count == 0) return;
        var entries = new List<KeyValuePair<int, object>>(dict.Count);
        foreach (System.Collections.DictionaryEntry entry in dict)
        {
            int key = (int)entry.Key;
            if (ids.TryGetValue(key, out int mapped)) entries.Add(new KeyValuePair<int, object>(mapped, entry.Value));
            else if (!removed.Contains(key)) entries.Add(new KeyValuePair<int, object>(key, entry.Value));
        }
        dict.Clear();
        foreach (var entry in entries) dict[entry.Key] = entry.Value;
    }
    private static Dictionary<int, int> CanonicalizePrivateActors(EngineGame game, IEnumerable<int> retained, bool compactVisible)
    {
        var hidden = game.IdEntityDic.Values.OfType<EngineUnknown>().ToArray();
        var privateIds = new HashSet<int>(hidden.Select(c => c.Id));
        var visible = game.IdEntityDic.Values.Where(c => !privateIds.Contains(c.Id)).ToArray();
        var kept = new HashSet<int>(retained);
        var assembleFrames = ((IEnumerable<SabberStoneCore.Model.Effects.EffectFrame>)effectFrames.GetValue(game.Resolution, null))
            .Where(frame => frame.RecipeKey.StartsWith("assemble/", StringComparison.Ordinal)).ToArray();
        kept.UnionWith(assembleFrames.SelectMany(frame => assembleBodyFields.Select(field => (int)field.GetValue(frame))).Where(id => id != 0));
        // Public parents may retain anonymous options after leaving play; their clone links must still resolve.
        kept.UnionWith(visible.SelectMany(c => c.ChooseOnePlayables ?? Array.Empty<IPlayable>())
            .Where(c => c != null).Select(c => c.Id));
        var queuedChoices = new List<Choice>();
        foreach (var player in new[] { game.Player1, game.Player2 })
            for (var choice = player.Choice; choice != null; choice = choice.NextChoice)
            {
                if (compactVisible || choice != player.Choice) queuedChoices.Add(choice);
                if (choice != player.Choice && choice.Choices != null) kept.UnionWith(choice.Choices);
            }
        // Keep only public memberships; private parents' option topology and retired attachments disappear.
        var slots = hidden.Where(c => c.Zone == c.Controller.HandZone || c.Zone == c.Controller.DeckZone
            || c.Zone == c.Controller.GraveyardZone || kept.Contains(c.Id) || SabberStoneCore.Actions.PayloadRules.IsStored(c)
            || c[SabberStoneCore.Actions.Generic.RetainedSupplier] != 0)
            .OrderBy(c => c.Controller.PlayerId).ThenBy(c => (int)c.Zone.Type).ThenBy(c => c.ZonePosition).ThenBy(c => c.Id).ToArray();
        kept.UnionWith(slots.Select(c => c.Id));
        foreach (var actor in visible.Cast<IEntity>().Concat(new IEntity[] { game, game.Player1, game.Player2 }))
            foreach (var tag in new[] { GameTag.CREATOR, GameTag.PARENT_CARD, GameTag.LAST_CARD_PLAYED, GameTag.LAST_CARD_DRAWN })
                if (privateIds.Contains(actor[tag])) actor.NativeTags.Remove(tag);
        foreach (var enchantment in visible.OfType<Enchantment>())
            if (privateIds.Contains(enchantment.Creator.Id)) enchantmentCreator.SetValue(enchantment, enchantment.Controller.Hero, null);
        foreach (var actor in hidden)
        {
            if (!kept.Contains(actor.Id) && actor.Controller.SetasideZone.Contains(actor)) actor.Controller.SetasideZone.Remove(actor);
            game.IdEntityDic.Remove(actor.Id);
        }
        // A trigger registered apart from its owner's ActivatedTrigger (an enchantment's hand trigger: Shifting Scroll,
        // Shadow Reflection) outlived its masked owner; cloning the view then failed to find the owner.
        foreach (var stale in game.Triggers.Where(t => !game.IdEntityDic.ContainsKey(t.SourceId)).ToList()) stale.Remove();
        var ids = new Dictionary<int, int>();
        var chooseOneOriginalIds = compactVisible
            ? visible.Where(c => c.ChooseOnePlayables != null)
                .ToDictionary(c => c, c => c.ChooseOnePlayables.Select(b => b?.Id ?? 0).ToArray())
            : null;
        int next;
        Queue<int> free;
        if (compactVisible)
        {
            // Compact visible and retained-slot IDs densely from 4 so removed private boss phase payloads never shift token IDs.
            foreach (var actor in visible) game.IdEntityDic.Remove(actor.Id);
            next = 4;
            foreach (var actor in visible.OrderBy(c => c.Id))
            {
                int oldId = actor.Id;
                int newId = oldId < 4 ? oldId : next++;
                ids.Add(oldId, newId);
                if (oldId != newId)
                {
                    (actor is Enchantment ? enchantmentIdField : entityIdField).SetValue(actor, newId);
                    actor.NativeTags[GameTag.ENTITY_ID] = newId;
                }
                game.IdEntityDic[newId] = actor;
            }
            free = new Queue<int>();
        }
        else
        {
            // EntityList.Remove deliberately leaves its count unchanged; repair the clone's registry before reuse.
            entityCount.SetValue(game.IdEntityDic, visible.Length);
            next = visible.Select(c => c.Id).DefaultIfEmpty(3).Max() + 1;
            free = new Queue<int>(Enumerable.Range(4, next - 4).Where(id => !game.IdEntityDic.ContainsKey(id)));
        }
        foreach (var old in slots)
        {
            var tags = new Dictionary<GameTag, int>(old.NativeTags);
            tags.Remove(GameTag.ENTITY_ID);
            var slot = new EngineUnknown(old.Controller, tags, free.Count == 0 ? next++ : free.Dequeue());
            ids.Add(old.Id, slot.Id);
            var members = (IPlayable[])zoneEntities.GetValue(old.Zone);
            int position = Array.IndexOf(members, old);
            if (position >= 0) members[position] = slot;
            slot.Zone = old.Zone;
            slot.ZonePosition = old.ZonePosition;
            game.IdEntityDic[slot.Id] = slot;
        }
        if (compactVisible)
            entityCount.SetValue(game.IdEntityDic, visible.Length + slots.Length);
        foreach (var choice in queuedChoices)
        {
            if (compactVisible && ids.TryGetValue(choice.SourceId, out int mappedSource)) choice.SourceId = mappedSource;
            if (choice.Choices != null)
                choice.Choices = choice.Choices.Select(id => ids.TryGetValue(id, out int mapped) ? mapped : id).ToList();
        }
        foreach (var frame in assembleFrames)
            foreach (var field in assembleBodyFields)
                if (ids.TryGetValue((int)field.GetValue(frame), out int mapped)) field.SetValue(frame, mapped);
        {
            var remappedKeys = new HashSet<int>(ids.Keys);
            var droppedIds = new HashSet<int>(privateIds.Where(id => !remappedKeys.Contains(id)));
            foreach (var marker in game.IdEntityDic.Values.OfType<Enchantment>()
                .Where(e => e.Card.Id == "DMF_249e" || e.Card.Id == "DMF_229e2"))
            {
                if (marker.NativeTags.TryGetValue(SabberStoneCore.Actions.PayloadRules.Link, out int linkId) && linkId > 0)
                {
                    if (ids.TryGetValue(linkId, out int mappedLink)) marker.NativeTags[SabberStoneCore.Actions.PayloadRules.Link] = mappedLink;
                    else if (droppedIds.Contains(linkId)) marker.NativeTags[SabberStoneCore.Actions.PayloadRules.Link] = -1;
                }
                if (marker.Card.Id == "DMF_249e"
                    && marker.NativeTags.TryGetValue(SabberStoneCore.Actions.PayloadRules.Value, out int secondId) && secondId > 0)
                {
                    if (ids.TryGetValue(secondId, out int mappedSecond)) marker.NativeTags[SabberStoneCore.Actions.PayloadRules.Value] = mappedSecond;
                    else if (droppedIds.Contains(secondId)) marker.NativeTags[SabberStoneCore.Actions.PayloadRules.Value] = -1;
                }
            }
        }
        if (compactVisible)
        {
            var remappedIds = new HashSet<int>(ids.Keys);
            var dropped = new HashSet<int>(privateIds.Where(id => !remappedIds.Contains(id)));
            var allEntities = game.IdEntityDic.Values.Cast<IEntity>().Concat(new IEntity[] { game, game.Player1, game.Player2 });
            foreach (var entity in allEntities)
            {
                foreach (var tag in CanonicalEntityRefTags)
                    if (entity.NativeTags.TryGetValue(tag, out int val))
                    {
                        if (ids.TryGetValue(val, out int mapped)) entity.NativeTags[tag] = mapped;
                        else if (dropped.Contains(val)) entity.NativeTags.Remove(tag);
                    }
                if (entity is IPlayable playable)
                {
                    if ((SabberStoneCore.Actions.PayloadRules.ReferencesEntity(playable.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)
                            || playable.Card.Id == "WW_337e" || playable.Card.Id == "WW_327e")
                        && entity.NativeTags.TryGetValue(GameTag.TAG_SCRIPT_DATA_NUM_1, out int refId))
                    {
                        if (ids.TryGetValue(refId, out int mappedRef)) entity.NativeTags[GameTag.TAG_SCRIPT_DATA_NUM_1] = mappedRef;
                        else if (dropped.Contains(refId)) entity.NativeTags.Remove(GameTag.TAG_SCRIPT_DATA_NUM_1);
                    }
                    if (playable is Enchantment ench)
                    {
                        int creatorId = (int)enchantmentCreatorIdField.GetValue(ench);
                        if (ids.TryGetValue(creatorId, out int mappedCreator)) enchantmentCreatorIdField.SetValue(ench, mappedCreator);
                        else if (dropped.Contains(creatorId)) enchantmentCreatorIdField.SetValue(ench, ench.Controller.Hero.Id);
                        int targetId = (int)enchantmentTargetIdField.GetValue(ench);
                        if (ids.TryGetValue(targetId, out int mappedTarget)) enchantmentTargetIdField.SetValue(ench, mappedTarget);
                    }
                    if (playable is SabberStoneCore.Model.Entities.Playable p)
                    {
                        var costManager = costManagerField.GetValue(p);
                        if (costManager != null)
                        {
                            var costEffects = (List<(SabberStoneCore.Enchants.EffectOperator Operator, int Value, int Source)>)costEffectsField.GetValue(costManager);
                            if (costEffects != null)
                                for (int i = costEffects.Count - 1; i >= 0; i--)
                                {
                                    var ce = costEffects[i];
                                    if (ids.TryGetValue(ce.Source, out int mappedSource)) costEffects[i] = (ce.Operator, ce.Value, mappedSource);
                                    else if (dropped.Contains(ce.Source)) costEffects.RemoveAt(i);
                                }
                            RemapIntList((List<int>)adjacencySourcesField.GetValue(costManager), ids, dropped);
                        }
                    }
                    if (playable.AuraEffects != null)
                        RemapSetEffects((List<(GameTag Tag, int Source, int Value)>)auraSetEffectsField.GetValue(playable.AuraEffects), ids, dropped);
                }
            }
            foreach (var player in new[] { game.Player1, game.Player2 })
            {
                if (player.ControllerAuraEffects == null) continue;
                RemapSetEffects((List<(GameTag Tag, int Source, int Value)>)controllerAuraSetEffectsField.GetValue(player.ControllerAuraEffects), ids, dropped);
                int controllerEntId = (int)controllerAuraEntityIdField.GetValue(player.ControllerAuraEffects);
                if (ids.TryGetValue(controllerEntId, out int mappedController))
                    controllerAuraEntityIdField.SetValue(player.ControllerAuraEffects, mappedController);
            }
            foreach (var trigger in game.Triggers)
                if (ids.TryGetValue(trigger.SourceId, out int mappedSource))
                    triggerSourceId.SetValue(trigger, mappedSource);
            foreach (var aura in game.Auras.SelectMany(AuraParts))
            {
                if (aura is SabberStoneCore.Auras.Aura stdAura)
                {
                    int ownerId = (int)auraOwnerIdField.GetValue(stdAura);
                    if (ids.TryGetValue(ownerId, out int mappedOwner))
                        auraOwnerIdField.SetValue(stdAura, mappedOwner);
                    var applied = (ICollection<int>)auraApplied.GetValue(stdAura);
                    if (applied.Count != 0)
                    {
                        var remapped = applied.Where(id => ids.ContainsKey(id) || !dropped.Contains(id))
                            .Select(id => ids.TryGetValue(id, out int mapped) ? mapped : id).ToArray();
                        applied.Clear();
                        foreach (int id in remapped) applied.Add(id);
                    }
                }
                else if (aura is SabberStoneCore.Auras.ConditionalHeroPowerCostAura condAura)
                {
                    int tid = (int)conditionalAuraTargetIdField.GetValue(condAura);
                    if (ids.TryGetValue(tid, out int mappedTid)) conditionalAuraTargetIdField.SetValue(condAura, mappedTid);
                    else if (dropped.Contains(tid)) conditionalAuraTargetIdField.SetValue(condAura, 0);
                    int pid = (int)conditionalAuraPresentationIdField.GetValue(condAura);
                    if (ids.TryGetValue(pid, out int mappedPid)) conditionalAuraPresentationIdField.SetValue(condAura, mappedPid);
                    else if (dropped.Contains(pid)) conditionalAuraPresentationIdField.SetValue(condAura, 0);
                    if (condAura.Owner != null)
                    {
                        foreach (var tag in new[] { (GameTag)31291, (GameTag)31292 })
                            if (condAura.Owner.NativeTags.TryGetValue(tag, out int secVal) && secVal != 0)
                            {
                                if (ids.TryGetValue(secVal, out int mappedSec)) condAura.Owner.NativeTags[tag] = mappedSec;
                                else if (dropped.Contains(secVal)) condAura.Owner.NativeTags[tag] = 0;
                            }
                    }
                }
                else if (aura is SabberStoneCore.Auras.HandAdjacencyCostAura adjAura)
                {
                    RemapIntList((List<int>)handAdjacencyTargetsField.GetValue(adjAura), ids, dropped);
                    var pres = (Dictionary<int, int>)handAdjacencyPresentationsField.GetValue(adjAura);
                    if (pres != null && pres.Count != 0)
                    {
                        var entries = new List<KeyValuePair<int, int>>(pres.Count);
                        foreach (var kv in pres)
                        {
                            int k = ids.TryGetValue(kv.Key, out int mk) ? mk : kv.Key;
                            int v = ids.TryGetValue(kv.Value, out int mv) ? mv : kv.Value;
                            if (!dropped.Contains(kv.Key) && !dropped.Contains(kv.Value))
                                entries.Add(new KeyValuePair<int, int>(k, v));
                        }
                        pres.Clear();
                        foreach (var kv in entries) pres[kv.Key] = kv.Value;
                    }
                }
            }
            for (int i = 0; i < game.OneTurnEffects.Count; i++)
            {
                var entry = game.OneTurnEffects[i];
                if (ids.TryGetValue(entry.entityId, out int mapped))
                    game.OneTurnEffects[i] = (mapped, entry.effect);
            }
            RemapIntList(game.RushMinions, ids, dropped);
            RemapIntList(game.GhostlyCards, ids, dropped);
            RemapIntList((List<int>)clearWeaponsField.GetValue(game), ids, dropped);
            RemapDictionaryKeys((System.Collections.IDictionary)darkGiftRebirthsField.GetValue(game), ids, dropped);
            RemapDictionaryKeys((System.Collections.IDictionary)prelateDeathEnchantmentsField.GetValue(game), ids, dropped);
            foreach (var player in new[] { game.Player1, game.Player2 })
                RemapIntList(player.DiscardedEntities, ids, dropped);
            var spellCompletion = spellCompletionField.GetValue(game);
            if (spellCompletion != null)
            {
                if (ids.TryGetValue((int)spellSourceIdField.GetValue(spellCompletion), out int mappedSource))
                    spellSourceIdField.SetValue(spellCompletion, mappedSource);
                if (ids.TryGetValue((int)spellTargetIdField.GetValue(spellCompletion), out int mappedTarget))
                    spellTargetIdField.SetValue(spellCompletion, mappedTarget);
                var progress = ((int EntityId, int ResidenceGeneration)[])spellHandProgressField.GetValue(spellCompletion);
                if (progress != null)
                    for (int i = 0; i < progress.Length; i++)
                        if (ids.TryGetValue(progress[i].EntityId, out int mappedHand))
                            progress[i] = (mappedHand, progress[i].ResidenceGeneration);
            }
            historyFactsProp.SetValue(game, remapHistoryFacts.Invoke(game.HistoryFacts, new object[] { ids, dropped }));
        }
        else
        {
            // Ido's retained-card tag points back to the spell's canonical slot.
            foreach (var actor in visible)
                if (ids.TryGetValue(actor[(GameTag)32120], out int mapped)) actor[(GameTag)32120] = mapped;
        }
        if (chooseOneOriginalIds != null)
        {
            foreach (var pair in chooseOneOriginalIds)
            {
                var actor = pair.Key; var origIds = pair.Value;
                for (int i = 0; i < origIds.Length; i++)
                {
                    int origId = origIds[i];
                    if (origId == 0) continue;
                    int targetId = ids.TryGetValue(origId, out int mapped) ? mapped : origId;
                    actor.ChooseOnePlayables[i] = game.IdEntityDic[targetId];
                }
            }
        }
        else
        {
            foreach (var actor in visible.Where(c => c.ChooseOnePlayables != null))
                for (int i = 0; i < actor.ChooseOnePlayables.Length; i++)
                    if (actor.ChooseOnePlayables[i] != null && ids.TryGetValue(actor.ChooseOnePlayables[i].Id, out int mapped))
                        actor.ChooseOnePlayables[i] = game.IdEntityDic[mapped];
        }
        // Engine spans assume dense ids. Fill only gaps implied by public ids, never private allocation history.
        foreach (int id in free) game.IdEntityDic[id] = new EngineUnknown(game.Player1,
            new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = game.Player1.PlayerId,
                [GameTag.ZONE] = (int)EngineZone.REMOVEDFROMGAME }, id);
        game.SetIndexer(next, game.NextOop);
        return ids;
    }
    private static readonly FieldInfo auraApplied = typeof(SabberStoneCore.Auras.Aura)
        .GetField("AppliedEntityIdCollection", BindingFlags.Instance | BindingFlags.NonPublic);
    // A public aura (the opponent's Sorcerer's Apprentice, Runeforge Haunter) lists the ids it buffed. The masked stand-in
    // carries no aura effects, and canonicalisation later renumbers or drops its id, so the entry would name nothing or
    // another stand-in, and removing the aura threw. The stand-in holds no buff, so the masked id leaves every aura.
    private static void ForgetAuraTarget(EngineGame game, int id)
    {
        foreach (var aura in game.Auras.SelectMany(AuraParts).OfType<SabberStoneCore.Auras.Aura>())
            ((ICollection<int>)auraApplied.GetValue(aura)).Remove(id);
    }
    private static IEnumerable<SabberStoneCore.Auras.IAura> AuraParts(SabberStoneCore.Auras.IAura aura) => aura is SabberStoneCore.Auras.MultiAura multi
        ? multi.SelectMany(AuraParts) : new[] { aura };
    private sealed class PrivacyDeck : SabberStoneCore.Model.Zones.DeckZone
    {
        internal PrivacyDeck(EngineController player, IEnumerable<IPlayable> roots) : base(player)
        { _entities = roots.ToArray(); _count = _entities.Length; }
    }

    internal void InstallGuess(EngineGame copy, int seat, string[] hand, string[] deck, string[] secrets)
    {
        var enemy = seat == 0 ? copy.Player2 : copy.Player1;
        if (enemy.HandZone.Count != hand.Length || enemy.DeckZone.Count != deck.Length ||
            secrets.Length != opponentSecretSlots.Length) throw new InvalidOperationException("Guess size mismatch");
        copy.HistoryFacts.AssumeResidences();
        for (int i = 0; i < hand.Length; i++)
            if (enemy.HandZone[i] is EngineUnknown || enemy.HandZone[i].Card.Id != hand[i])
                ReplaceUnknown(copy, enemy, enemy.HandZone[i], hand[i]);
        for (int i = 0; i < deck.Length; i++)
            ReplaceUnknown(copy, enemy, enemy.DeckZone[i], deck[i]);
        for (int i = 0; i < secrets.Length; i++)
        {
            var actor = EngineEntity.FromCard(enemy, Cards.FromId(secrets[i]), zone: enemy.SecretZone, id: opponentSecretSlots[i]);
            actor.Card.Power?.Trigger?.Activate(actor);
        }
        SabberStoneCore.Actions.CompanionRules.Guess(enemy);
        copy.Player1.DeckZone.Shuffle();
        copy.Player2.DeckZone.Shuffle();
    }
#endif

    internal static void ReplaceUnknown(EngineGame game, EngineController player, IPlayable old, string cardId, HashSet<int> sampledBranches = null)
    {
        var card = Cards.FromId(cardId);
        if (card == null || card.Type == CardType.INVALID) throw new ArgumentException("Unknown sampled card: " + cardId);
        var replacement = EngineEntity.FromCard(player, card, new Dictionary<GameTag, int> {
            [GameTag.CONTROLLER] = player.PlayerId, [GameTag.ZONE] = (int)old.Zone.Type,
            [GameTag.ZONE_POSITION] = old.ZonePosition + 1 }, id: old.Id);
        if (replacement.ChooseOnePlayables != null)
        {
            CreateSampledBranches(game, replacement);
            sampledBranches?.UnionWith(replacement.ChooseOnePlayables.Select(b => b.Id));
        }
        if (old.Zone == player.HandZone) player.HandZone.ChangeEntity(old, replacement);
        else if (old.Zone == player.SetasideZone) player.SetasideZone.ChangeEntity(old, replacement);
        else
        {
            // Projected hidden cards have no residence identity; a real deck actor needs a fresh one before it can leave.
            int position = player.DeckZone.ToList().IndexOf(old);
            player.DeckZone.Remove(old);
            player.DeckZone.Add(replacement, position);
        }
        replacement.ZonePosition = old.ZonePosition;
    }
    private static void CreateSampledBranches(EngineGame game, IPlayable parent)
    {
        // Fixed-id construction expects existing branches. Allocate fresh options and bind them to the retained id.
        var player = parent.Controller;
        var fresh = EngineEntity.FromCard(player, parent.Card);
        parent.ChooseOnePlayables = fresh.ChooseOnePlayables;
        foreach (var option in parent.ChooseOnePlayables)
        {
            option[GameTag.CREATOR] = parent.Id;
            option[GameTag.PARENT_CARD] = parent.Id;
        }
        // EntityList.Remove leaves a counted hole; keep an inert placeholder for subsequent clones.
        game.IdEntityDic[fresh.Id] = new EngineUnknown(player, new Dictionary<GameTag, int> {
            [GameTag.CONTROLLER] = player.PlayerId, [GameTag.ZONE] = (int)EngineZone.REMOVEDFROMGAME }, fresh.Id);
    }
    private FairFacts facts;
    public FairFacts Facts => facts ?? (facts = new FairFacts(game, Bot, opponentSecretCount, ownDeckKnowledge, opaqueQuestRewards, deckRoots, ownMutanusUnknowns, opponentMutanusUnknowns));
    public double Evaluate(IStateEvaluator evaluator) => evaluator == null ? Evaluate() : evaluator.Evaluate(Facts);
    // Each worker owns its lazy facts/options, game and RNG; callbacks drain on the pumping thread.
    // Fork on the thread that owns this state: tag arrays are shared copy-on-write, so a write during the fork would reach the fork.
    internal FairBotState ForkForSearch(Action<string> reporter)
    {
#if ENGINE_SOURCE
        var copy = new FairBotState(game.CloneExact(), owner, style, RewindKeep, opponentSecretCount,
            ownDeckKnowledge, materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo);
        InheritReporter(copy); copy.FaultReporter = reporter;
        return copy;
#else
        throw new NotSupportedException("Independent search workers require the source engine.");
#endif
    }
    // Sample indices derive distinct seeds from the fair simulation's artificial root seed, never live RNG.
#if ENGINE_SOURCE
    // Random numbers drawn since seeding: more after an action means that chance had a part in it.
    internal long RandomDraws => game.RandomDraws;
#endif
    public FairBotState WithArtificialSeed(int sampleIndex)
    {
#if ENGINE_SOURCE
        var clone = game.CloneExact();
        clone.SetRandomSeed(unchecked((int)game.Seed + sampleIndex * (int)0x9E3779B9u));
        if (materializeOwnDeckTriggers && !unfairFullInfo) (clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2).DeckZone.Shuffle();
        return InheritReporter(new FairBotState(clone, owner, style, RewindKeep, opponentSecretCount, ownDeckKnowledge, materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo));
#else
        // The vendor clone retains the authoritative root Seed, so it cannot safely derive fair samples.
        throw new NotSupportedException("Artificial seed samples require the source engine.");
#endif
    }
    private HashSet<int> sampledBranchIds;
    public FairBotState Determinize(IReadOnlyList<string> opponentHand, int seed)
    {
        var clone = DeterminizedGame(opponentHand, seed, out var branches);
        var sampled = InheritReporter(new FairBotState(clone, owner, style, RewindKeep, opponentSecretCount, ownDeckKnowledge,
            materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo));
        sampled.sampledBranchIds = branches;
        return sampled;
    }
    private EngineGame DeterminizedGame(IReadOnlyList<string> opponentHand, int seed, out HashSet<int> branches)
    {
        if (opponentHand == null || opponentHand.Count != Bot.Opponent.HandZone.Count(c => c is EngineUnknown))
            throw new ArgumentException("Sample must match the masked opponent hand.", nameof(opponentHand));
#if ENGINE_SOURCE
        var clone = game.CloneExact();
#else
        var clone = game.Clone(logging:false, resetRandomSeed:false, history:false);
#endif
        clone.SetRandomSeed(seed);
        var enemy = (clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2).Opponent;
        var slots = enemy.HandZone.Where(c => c is EngineUnknown).ToArray();
        branches = new HashSet<int>(sampledBranchIds ?? Enumerable.Empty<int>());
        for (int i = 0; i < slots.Length; i++) ReplaceUnknown(clone, enemy, slots[i], opponentHand[i], branches);
        return clone;
    }
    // Ids only: the drawn cards may be masked.
    internal int[] DrawnSince(FairBotState before) => Bot.HandZone.Select(c => c.Id).Intersect(before.Bot.DeckZone.Select(c => c.Id)).ToArray();
    // What if the first of these cards, just drawn in this simulation, were this one? The others of the same draw are set aside.
    internal FairBotState WithDrawnCard(string cardId, int[] drawn)
    {
#if ENGINE_SOURCE
        var clone = game.CloneExact();
        var own = clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2;
        // The deck list names ranked spells by their first rank; in hand they have the rank of the current mana.
        cardId = SabberStoneCore.Actions.RankedSpellRules.ResolveForMana(own, SabberStoneCore.Model.Cards.FromId(cardId)).Id;
        // A card that already is this one keeps what the play did to it, such as a lower cost.
        bool named = own.HandZone.Single(c => c.Id == drawn[0]).Card.Id == cardId;
        // The simulated draw may have named these cards already: their own auras, triggers and cost changes go first.
        foreach (var card in own.HandZone.Where(c => drawn.Contains(c.Id) && !(named && c.Id == drawn[0])).ToArray()) Mask(clone, own, card);
        using (own.HandZone.BeginCardStateMutation())
            foreach (var other in own.HandZone.Where(c => c.Id != drawn[0] && drawn.Contains(c.Id)).ToArray()) { own.HandZone.Remove(other); own.SetasideZone.Add(other); }
        if (!named) {
            ReplaceUnknown(clone, own, own.HandZone.Single(c => c.Id == drawn[0]), cardId);
            // Replacing a card in hand does not run its hand entry, so its own cost rules and the auras on the hand start here.
            var placed = own.HandZone.Single(c => c.Id == drawn[0]);
            placed.Power?.Trigger?.Activate(placed, SabberStoneCore.Enums.TriggerActivation.HAND);
            if (placed.Power?.Aura is SabberStoneCore.Auras.AdaptiveCostEffect adaptive) adaptive.Activate((Playable)placed);
            else if (placed.Power?.Aura is SabberStoneCore.Auras.HandAdjacencyCostAura adjacency) adjacency.Activate(placed);
            own.HandZone.Auras.ForEach(a => a.EntityAdded(placed));
        }
        clone.AuraUpdate();
        return InheritReporter(new FairBotState(clone, owner, style, RewindKeep, opponentSecretCount, ownDeckKnowledge, materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo));
#else
        throw new NotSupportedException("Naming a drawn card requires the source engine.");
#endif
    }
    // What if every card in the own deck were this one? A play that searches the deck draws it only if it is what the play looks for.
    internal FairBotState WithDeckOf(string cardId)
    {
#if ENGINE_SOURCE
        var clone = game.CloneExact();
        var own = clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2;
        foreach (var card in own.DeckZone.ToArray()) { Mask(clone, own, card); ReplaceUnknown(clone, own, clone.IdEntityDic[card.Id], cardId); }
        return InheritReporter(new FairBotState(clone, owner, style, RewindKeep, opponentSecretCount, ownDeckKnowledge, materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo));
#else
        throw new NotSupportedException("Naming the own deck requires the source engine.");
#endif
    }
    internal CardClass ReplyClass => Bot.Opponent.BaseClass;
#if ENGINE_SOURCE
    internal TriggerEvidence OwnEvidence => TriggerEvidence.Of(game, Bot);
    internal TriggerEvidence OpponentEvidence => TriggerEvidence.Of(game, Bot.Opponent);
#else
    internal TriggerEvidence OwnEvidence => default(TriggerEvidence);
    internal TriggerEvidence OpponentEvidence => default(TriggerEvidence);
#endif
    internal IReadOnlyList<FairCard> ForReplyHand(FairFacts leaf)
    {
        var known = leaf.Own.Hand.Where(c => !c.Unknown).ToDictionary(c => c.EntityId);
        // Masked snapshots hide ids; join only inside the already-fair simulation.
        return Bot.Opponent.HandZone.Select(c => {
            int source = c.Id;
            return c is EngineUnknown && (replySourceIds == null || replySourceIds.TryGetValue(c.Id, out source))
                && known.TryGetValue(source, out var card) ? card : new FairCard(c);
        }).ToArray();
    }
    internal IEnumerable<FairCard> ForReplySecrets(FairFacts leaf)
    {
        if (replySourceIds == null)
            return leaf.Own.Secrets.Where(c => Facts.Opponent.SecretEntityIds.Contains(c.EntityId));
        var surviving = new HashSet<int>();
        foreach (int id in Facts.Opponent.SecretEntityIds)
            if (replySourceIds.TryGetValue(id, out int source)) surviving.Add(source);
        return leaf.Own.Secrets.Where(c => surviving.Contains(c.EntityId));
    }
    internal bool HasOwnSecrets => Bot.SecretZone.Any(c => c.IsSecret);
    internal bool HasPendingChoice => Bot.Choice != null;
    internal bool IsTerminal => game.State == EngineState.COMPLETE;
    // Only inspect the already-redacted game. Unknown mechanisms/evaluators take the projection path.
    internal bool NeedsEndpointProjection(DeckPlanEvaluator evaluator, bool legacy = false)
    {
        if (HasPendingChoice || IsTerminal || game.CurrentPlayer.PlayerId != owner) return false;
#if ENGINE_SOURCE
        if (!legacy && (evaluator == null || evaluator.BoundaryChangesValue(Facts))) return true;
        if (!game.TaskQueue.IsEmpty || game.Resolution.HasSuspendedEffect || game.OneTurnEffects.Count != 0 || game.OneTurnEffectEnchantments.Count != 0
            || game.GhostlyCards.Count != 0 || game.SummonedMinions.Count != 0 || game.DeadMinions.Count != 0 || game.DeadBoardObjects.Count != 0
            || game.Auras.Count != 0 || SabberStoneCore.Actions.TurnQueueRules.Active(game)
            || SabberStoneCore.Actions.CostRules.HasTurnExpiry(game, game.Turn)) return true;
        // Draw/zone listeners can fire on the opponent's ordinary unknown draw, too.
        foreach (var channel in BoundaryChannels)
            if (game.TriggerManager.Events.GetSubscriptions(channel).Count != 0) return true;
        foreach (var player in new[] { Bot, Bot.Opponent }) {
            if (player.OverloadOwed != 0 || player.OverloadLocked != 0 || player.TemporaryMana != 0
                || player.NumTurnsLeft > 1 || player.TemporusFlag || player.SecretZone.Count != 0
                || player.SecretZone.Auras.Count != 0 || player.BoardZone.HasLocations
                || player.Hero.IsFrozen || player.Hero.ToBeDestroyed || player.Hero.Health <= 0
                || HasBoundaryState(player) || HasBoundaryState(player.Hero) || HasBoundaryState(player.Hero.HeroPower)
                || player.Hero.Weapon != null && (player.Hero.Weapon.ToBeDestroyed || player.Hero.Weapon.Durability <= 0
                    || HasBoundaryState(player.Hero.Weapon))) return true;
            foreach (var minion in player.BoardZone)
                if (minion.IsFrozen || minion.IsDormant || minion.ToBeDestroyed || minion.Health <= 0
                    || HasBoundaryState(minion)) return true;
            foreach (var card in player.HandZone)
                if (HasBoundaryState(card) || card.Card.HandProgress != null || card.Card.Shatter != null
                    || card.Power?.Aura != null) return true;
        }
        // No identity peek: masked opponent deck cards have no effects. Empty deck means fatigue.
        if (Bot.Opponent.DeckZone.Count == 0 || Bot.Opponent.DeckZone.Any(c => !(c is EngineUnknown))) return true;
        return false;
#else
        return true;
#endif
    }
#if ENGINE_SOURCE
    private static readonly string[] BoundaryChannels = {
        nameof(TriggerManager.EndTurnTrigger), nameof(TriggerManager.TurnStartTrigger),
        nameof(TriggerManager.DrawTrigger), nameof(TriggerManager.ZoneTrigger), nameof(TriggerManager.DiscardTrigger)
    };
    private static bool HasBoundaryState(IEntity entity) =>
        (entity.AppliedEnchantments?.Count ?? 0) != 0
        // Custom rule state lives in tags; unfamiliar state is never certified quiet.
        // Starting deck eligibility is immutable across turn boundaries; per-turn hero attack counters reset in MainReady.
        || entity.NativeTags.Any(t => t.Value != 0 && (int)t.Key >= 30000
            && t.Key != EngineController.SingletonOverride
            && t.Key != SabberStoneCore.Actions.CombatRules.MinionOnlyExtraAttacksThisTurn
            && t.Key != SabberStoneCore.Actions.CombatRules.EnemyHeroAttacksThisTurn)
        || entity[SabberStoneCore.Actions.TemporaryRules.Temporary] != 0;
    private int ExpiringAttack(Character character) => (int)Math.Min(character.AttackDamage, Math.Max(0, ExpiringAttack(character.Id)));
#endif
    // One-turn Attack on a character that never attacked: ending the turn here wastes whatever bought it.
    internal bool WastesTemporaryAttack =>
#if ENGINE_SOURCE
        Bot.BoardZone.Cast<Character>().Append(Bot.Hero).Any(c => c.NumAttacksThisTurn == 0 && ExpiringAttack(c) > 0);
#else
        false;
#endif
    internal double EndpointFailureValue(double value, DeckPlanEvaluator evaluator)
    {
        // Uncertainty policy: retain current value unless expiry is demonstrable. Unknown triggers,
        // Deathrattles and learned-value interactions are not estimated by this fallback.
        double credit = 0;
#if ENGINE_SOURCE
        foreach (var minion in Bot.BoardZone) {
            var card = Facts.Own.Board.First(c => c.EntityId == minion.Id);
            bool dies = minion.ActivatedTrigger?.UnconditionallyDestroysAtTurnEnd(minion) == true
                || minion.AppliedEnchantments?.Any(e => e.ActivatedTrigger?.UnconditionallyDestroysAtTurnEnd(minion) == true) == true;
            if (dies) {
                credit += evaluator == null ? Math.Max(0, BoardValue(minion)) : evaluator.FriendlyBoardCredit(card);
                continue;
            }
            int expiring = ExpiringAttack(minion);
            credit += evaluator == null ? expiring * 2.2
                - (minion.IsFrozen ? Math.Min(6, minion.AttackDamage) - Math.Min(6, minion.AttackDamage - expiring) : 0)
                : evaluator.FriendlyAttackCredit(card, expiring);
        }
#endif
        return Math.Max(-998000, value - credit);
    }
    internal long ExpiringAttack(int entityId)
    {
        long attack = 0;
#if ENGINE_SOURCE
        // Only reversible additive Attack is proven here.
        foreach (var entry in game.OneTurnEffects) {
            if (entry.entityId != entityId || entry.effect.Tag != GameTag.ATK) continue;
            if (entry.effect.Operator == SabberStoneCore.Enchants.EffectOperator.ADD) attack += entry.effect.Value;
            else if (entry.effect.Operator == SabberStoneCore.Enchants.EffectOperator.SUB) attack -= entry.effect.Value;
        }
#endif
        return attack;
    }
    internal BotAction ReplyEndTurnAction => BotAction.From(EndTurnTask.Any(Bot));
#if ENGINE_SOURCE
    private static readonly PropertyInfo historyRecorder = typeof(EngineGame).GetProperty("Facts", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo recordResidence = historyRecorder.PropertyType
        .GetMethod("Residence", BindingFlags.Instance | BindingFlags.NonPublic);
#endif
    internal FairBotState ForReplyEndTurn()
    {
        if (game.State == EngineState.COMPLETE || game.CurrentPlayer.PlayerId != owner) return this;
        // Unknown draws prohibit expansion, but ending the turn requires no private card identity.
        if (Bot.Choice != null) throw new InvalidOperationException("Cannot end a pending choice.");
        return Apply(BotAction.From(EndTurnTask.Any(Bot)));
    }
    public FairBotState ForReply(bool sampleSecrets = false, bool keepDeckOrder = false)
    {
#if ENGINE_SOURCE
        return ProjectReply(game.CloneExact(), sampleSecrets, keepDeckOrder, sampledBranchIds);
#else
        return ProjectReply(game.Clone(logging:false, resetRandomSeed:false, history:false), sampleSecrets, keepDeckOrder, sampledBranchIds);
#endif
    }
    internal bool HasOwnOkaniChoice =>
#if ENGINE_SOURCE
        Bot.BoardZone.Interactable.Any(m => m.Card.Id == "TSC_032" && !m.IsSilenced && !m.IsDead && m[(GameTag)31091] != 0);
#else
        false;
#endif
    internal bool HasPendingOwnOkaniChoice =>
#if ENGINE_SOURCE
        Bot.Choice?.Choices.Any(id => game.IdEntityDic.TryGetValue(id, out var ce)
            && (ce.Card.Id == "TSC_032t" || ce.Card.Id == "TSC_032t2")) == true;
#else
        false;
#endif
    internal bool NeedsActualReplay => !unfairFullInfo && (HasOwnSecrets || HasOwnOkaniChoice);
    internal bool MayNeedActualReplay => !unfairFullInfo && (NeedsActualReplay || HasPendingOwnOkaniChoice);
    internal (FairBotState Actual, FairBotState Policy) SampleReplyRoots(IReadOnlyList<string> opponentHand, int seed,
        bool keepDeckOrder, bool searchPolicy)
    {
        if (unfairFullInfo)
        {
#if ENGINE_SOURCE
            var exactClone = game.CloneExact();
#else
            var exactClone = game.Clone(logging:false, resetRandomSeed:false, history:false);
#endif
            exactClone.SetRandomSeed(seed);
            return (ProjectReply(exactClone, false, true, sampledBranchIds), null);
        }
        var actual = DeterminizedGame(opponentHand, seed, out var branches);
        EngineGame policy = null;
        // Fork before either perspective masks actors or replaces the actual known Secrets with a policy belief.
        if (searchPolicy && NeedsActualReplay)
#if ENGINE_SOURCE
            policy = actual.CloneExact();
#else
            policy = actual.Clone(logging:false, resetRandomSeed:false, history:false);
#endif
        return (ProjectReply(actual, false, keepDeckOrder, branches),
            policy == null ? null : ProjectReply(policy, true, keepDeckOrder, branches));
    }
    private FairBotState ProjectReply(EngineGame clone, bool sampleSecrets, bool keepDeckOrder, HashSet<int> branches)
    {
        if (clone.CurrentPlayer.PlayerId == owner || clone.State == EngineState.COMPLETE)
            throw new InvalidOperationException("Reply view requires the opponent turn after END_TURN.");
        var enemy = (clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2).Opponent;
        if (unfairFullInfo)
        {
            var bot = clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2;
            var replyKnown = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var c in enemy.DeckZone)
                if (!(c is EngineUnknown))
                    replyKnown[c.Card.Id] = (replyKnown.TryGetValue(c.Card.Id, out int cnt) ? cnt : 0) + 1;
            var unfairReply = new FairBotState(clone, enemy.PlayerId, style, null,
                bot.SecretZone.Count(card => card.IsSecret),
                new ReadOnlyDictionary<string, int>(replyKnown),
                materializeOwnDeckTriggers, Array.Empty<int>(), unfairFullInfo: true);
            return InheritReporter(unfairReply);
        }
        var samples = enemy.HandZone.ToArray();
        if (samples.Any(c => c is EngineUnknown)) throw new InvalidOperationException("Reply hand must be determinized first.");
        // These are already fair samples. Keep their residence: Remove/Add runs quest and reward mechanics.
#if ENGINE_SOURCE
        // Close anonymous history, then give the new viewer fresh belief residences. No zone callbacks run.
        foreach (var card in samples) recordResidence.Invoke(historyRecorder.GetValue(clone, null), new object[] { card, EngineZone.HAND, false });
#endif
        bool ownSecrets = materializeOwnDeckTriggers
            && (clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2).SecretZone.Any(card => card.IsSecret);
        // The replier's opponent is the bot. Opponent (human) Secrets were removed when the root view was built, so any
        // Secret left on the bot's side is the bot's own: keep it when the root kept own Secrets (golden path).
        var reply = CreateCore(clone, enemy.PlayerId, 0, style,
            new FairOptions { RemoveOpponentSecrets = !ownSecrets, KeepOpponentSecrets = ownSecrets,
                KeepOpponentOkaniChoice = !sampleSecrets && HasOwnOkaniChoice,
                MaterializeOwnDeckTriggers = materializeOwnDeckTriggers, KeepDeckOrder = keepDeckOrder }, true, branches, out var ids);
        InheritReporter(reply, ids);
#if ENGINE_SOURCE
        foreach (var card in reply.Bot.HandZone) recordResidence.Invoke(historyRecorder.GetValue(reply.game, null), new object[] { card, EngineZone.HAND, true });
        // Policy gets a class belief; the separate outcome replay retains the bot's actual known Secret.
        // Both paths start from the same determinized hand and artificial seed.
        if (ownSecrets && sampleSecrets) SampleOwnSecrets(reply.game, owner, StableHash(samples.Select(c => c.Card.Id), unchecked((int)clone.Seed)));
#endif
        return reply;
    }
    private FairBotState WithGame(EngineGame clone)
    {
        if (unfairFullInfo)
        {
            var unfairBot = clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2;
            var exactKnown = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var c in unfairBot.DeckZone)
                if (!(c is EngineUnknown))
                    exactKnown[c.Card.Id] = (exactKnown.TryGetValue(c.Card.Id, out int cnt) ? cnt : 0) + 1;
            int liveOppSecrets = unfairBot.Opponent.SecretZone.Count(card => card.IsSecret);
            return InheritReporter(new FairBotState(clone, owner, style, null, liveOppSecrets,
                new ReadOnlyDictionary<string, int>(exactKnown), materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo: true));
        }
        SortedDictionary<string, int> updated = null;
        if (ownDeckKnowledge.Count != 0)
        {
            var before = Bot.DeckZone;
            var after = (clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2).DeckZone;
            for (int i = 0; i < before.Count; i++)
            {
                var card = before[i];
                var known = (IReadOnlyDictionary<string, int>)updated ?? ownDeckKnowledge;
                if (card is EngineUnknown || !known.TryGetValue(card.Card.Id, out int count)) continue;
                int slot = 0;
                while (slot < after.Count && after[slot].Id != card.Id) slot++;
                if (slot < after.Count) continue;
                if (updated == null)
                {
                    updated = new SortedDictionary<string, int>(StringComparer.Ordinal);
                    foreach (var pair in ownDeckKnowledge) updated.Add(pair.Key, pair.Value);
                }
                if (count == 1) updated.Remove(card.Card.Id); else updated[card.Card.Id] = count - 1;
            }
        }
        var knowledge = updated == null ? ownDeckKnowledge : new ReadOnlyDictionary<string, int>(updated);
        return InheritReporter(new FairBotState(clone, owner, style, null, opponentSecretCount, knowledge, materializeOwnDeckTriggers, opponentSecretSlots, unfairFullInfo));
    }
    private static void Mask(EngineGame game, EngineController player, IPlayable old)
    {
#if ENGINE_SOURCE
        if (game.IdEntityDic[old.Id] is EngineUnknown) return;
        var registry = game.IdEntityDic;
        List<IPlayable> children = null;
        for (int id = 0; id < registry.Capacity; id++)
        {
            var actor = registry.At(id);
            if (actor != null && actor[GameTag.PARENT_CARD] == old.Id)
                (children ?? (children = new List<IPlayable>())).Add(actor);
        }
#endif
        old.ActivatedTrigger?.Remove();
#if ENGINE_SOURCE
        old.OngoingEffect?.Remove();
        // Include retired actors: their cached references still reveal the old definition and counters.
        var attachments = new List<Enchantment>();
        var privateIds = new HashSet<int> { old.Id };
        int before;
        do
        {
            before = privateIds.Count;
            for (int id = 0; id < registry.Capacity; id++)
                if (registry.At(id) is Enchantment actor && privateIds.Contains(actor.Target.Id) && privateIds.Add(actor.Id)) attachments.Add(actor);
        } while (privateIds.Count != before);
        // Keep the public schedule, but never the opponent's private ignition target.
        var fires = old.Zone == player.HandZone
            ? old.AppliedEnchantments?.Where(a => a.Card.Id == "CATA_EVENT_001e").ToArray() ?? Array.Empty<Enchantment>()
            : Array.Empty<Enchantment>();
        attachments.RemoveAll(a => fires.Contains(a));
        foreach (var actor in attachments)
        {
            if (actor.Target.AppliedEnchantments?.Contains(actor) == true) actor.Remove();
            else { actor.ActivatedTrigger?.Remove(); actor.OngoingEffect?.Remove(); }
        }
#endif
        var tags = new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = player.PlayerId,
            [GameTag.ZONE] = old[GameTag.ZONE] == (int)EngineZone.REMOVEDFROMGAME
                ? (int)EngineZone.REMOVEDFROMGAME : (int)old.Zone.Type,
            [GameTag.ZONE_POSITION] = old.Zone == player.HandZone || old.Zone == player.DeckZone ? old.ZonePosition + 1 : 0 };
#if ENGINE_SOURCE
        // Retain only pair structure; RedactIllusions samples Value after all private identities are erased.
        if (SabberStoneCore.Actions.PayloadRules.IsStored(old)
            && old[SabberStoneCore.Actions.PayloadRules.Key] == SabberStoneCore.Actions.NativeTailRules.IllusionKey)
            foreach (var tag in new[] { SabberStoneCore.Actions.PayloadRules.Owner, SabberStoneCore.Actions.PayloadRules.Key,
                SabberStoneCore.Actions.PayloadRules.Policy, SabberStoneCore.Actions.PayloadRules.Link,
                SabberStoneCore.Actions.PayloadRules.Recipient, SabberStoneCore.Actions.PayloadRules.Stored })
                tags[tag] = old[tag];
        // Preserve anonymous return links and order, never the stored minion's identity or state.
        if (SabberStoneCore.Actions.PayloadRules.IsStored(old)
            && old[SabberStoneCore.Actions.PayloadRules.Key] == SabberStoneCore.Actions.HandTimelineRules.RuniKey)
            foreach (var tag in new[] { SabberStoneCore.Actions.PayloadRules.Owner, SabberStoneCore.Actions.PayloadRules.Key,
                SabberStoneCore.Actions.PayloadRules.Value, SabberStoneCore.Actions.PayloadRules.Stored })
                tags[tag] = old[tag];
#endif
        var hidden = new EngineUnknown(player, tags, old.Id);
#if ENGINE_SOURCE
        // Keep source-bound lifetime without retaining the hidden card's definition or effects.
        if (old[SabberStoneCore.Actions.Generic.RetainedSupplier] != 0)
            hidden[SabberStoneCore.Actions.Generic.RetainedSupplier] = old[SabberStoneCore.Actions.Generic.RetainedSupplier];
#endif
        if (old.Zone == player.DeckZone) player.DeckZone.ChangeEntity(old, hidden);
        else if (old.Zone == player.HandZone) player.HandZone.ChangeEntity(old, hidden);
        else if (player.SetasideZone.Contains(old)) player.SetasideZone.ChangeEntity(old, hidden);
#if ENGINE_SOURCE
        else if (old.Zone == player.GraveyardZone) player.GraveyardZone.ChangeEntity(old, hidden);
#endif
        else hidden.Zone = old.Zone;
        game.IdEntityDic[old.Id] = hidden;
#if ENGINE_SOURCE
        ForgetAuraTarget(game, old.Id);
        if (fires.Length != 0)
        {
            if (player.AppliedEnchantments == null) player.AppliedEnchantments = new List<Enchantment>();
            foreach (var fire in fires)
            {
                old.AppliedEnchantments.Remove(fire);
                fire.RedactReferencesForFairView(hidden);
                enchantmentTarget.SetValue(fire, player, null);
                fire[GameTag.ATTACHED] = player.Id;
                player.AppliedEnchantments.Add(fire);
            }
        }
        var replacements = new List<IPlayable> { hidden };
        foreach (var actor in attachments)
        {
            // Keep structural identities for any surviving creator links, without retaining an attachment.
            var redacted = new EngineUnknown(actor.Controller, new Dictionary<GameTag, int> {
                [GameTag.CONTROLLER] = actor.Controller.PlayerId, [GameTag.ZONE] = (int)EngineZone.REMOVEDFROMGAME
            }, actor.Id);
            game.IdEntityDic[actor.Id] = redacted;
            replacements.Add(redacted);
        }
        for (int id = 0; id < registry.Capacity; id++)
            if (registry.At(id) is Enchantment actor)
                foreach (var replacement in replacements) actor.RedactReferencesForFairView(replacement);
        // A hidden definition must not survive in its Choose One/Either Side descendants.
        if (children != null)
            foreach (var child in children) Mask(game, child.Controller, child);
        for (int id = 0; id < registry.Capacity; id++)
        {
            var actor = registry.At(id);
            if (actor?.ChooseOnePlayables != null)
                for (int i = 0; i < actor.ChooseOnePlayables.Length; i++)
                    actor.ChooseOnePlayables[i] = game.IdEntityDic[actor.ChooseOnePlayables[i].Id];
        }
#endif
    }
    // shortcut: stop on an unknown draw/choice; replan when revealed. Only the eight curated decks are supported.
    public bool CanExpand => game.State != EngineState.COMPLETE && game.CurrentPlayer.PlayerId == owner
        && !Bot.HandZone.Any(c => c is EngineUnknown)
#if ENGINE_SOURCE
        && !(Bot.Choice?.Choices.Any(id => game.IdEntityDic[id] is EngineUnknown hidden && hidden.Zone != Bot.DeckZone) ?? false)
#endif
        ;
#if ENGINE_SOURCE
    internal bool HasLocationHand => Bot.HandZone.Any(card => card is BoardObject);
    internal bool IsLocation(int id) => game.IdEntityDic.TryGetValue(id, out var entity) && entity is BoardObject;
#endif
    internal static bool IsMagnetic(FairCard card)
    {
        if (card == null || card.Unknown || card.Type != CardType.MINION) return false;
        var def = Cards.FromId(card.CardId);
        return def != null && def.Modular
#if ENGINE_SOURCE
            && def.Power?.PowerTask is SabberStoneCore.Tasks.SimpleTasks.MagneticTask
#endif
            ;
    }
    internal static bool CanMagnetizeHost(FairCard source, FairCard host)
    {
        if (!IsMagnetic(source) || host == null || host.Unknown || host.Type != CardType.MINION || host.Untouchable) return false;
        var srcDef = Cards.FromId(source.CardId);
        var hostDef = Cards.FromId(host.CardId);
        if (srcDef == null || hostDef == null) return false;
        if (host.Tags.TryGetValue(GameTag.CARDRACE, out int raceTag)
            && (raceTag == (int)Race.MECHANICAL || raceTag == (int)Race.ALL)) return true;
#if ENGINE_SOURCE
        return SabberStoneCore.Tasks.SimpleTasks.MagneticTask.CanHost(srcDef, hostDef);
#else
        return hostDef.IsRace(Race.MECHANICAL);
#endif
    }
    internal static IEnumerable<BotAction> MagneticPlacements(FairFacts facts, IEnumerable<BotAction> family)
    {
        var options = family.OrderBy(a => a.Position).ToArray();
        if (options.Length <= 1) return null;
        var first = options[0];
        if (first.Type != PlayerTaskType.PLAY_CARD) return null;
        var source = facts.Own.Hand.FirstOrDefault(c => c.EntityId == first.Source);
        if (!IsMagnetic(source)) return null;
        var hostPositions = new HashSet<int>(facts.Own.Board
            .Where(c => CanMagnetizeHost(source, c)).Select(c => c.Position));
        if (hostPositions.Count == 0) return null;
        var kept = new List<BotAction>(hostPositions.Count + 1);
        for (int i = 0; i < options.Length; i++)
            if (hostPositions.Contains(options[i].Position)) kept.Add(options[i]);
        var standalone = options[options.Length - 1];
        if (!hostPositions.Contains(standalone.Position)) kept.Add(standalone);
        return kept;
    }
    private BotAction[] cachedActions, cachedOrderedActions;
    public BotAction[] Actions => cachedActions ?? (cachedActions = RewindKeep != null ? new[] { RewindKeep } : CanExpand ? LocalBot.FilterTargets(Bot.Options()).Select(BotAction.From).ToArray() : Array.Empty<BotAction>());
    public BotAction[] OrderedActions => cachedOrderedActions ?? (cachedOrderedActions = RewindKeep != null ? new[] { RewindKeep } : CanExpand ? LocalBot.FilterTargets(Bot.Options()).OrderByDescending(LocalBot.Score)
        .ThenBy(t => BotAction.From(t).ToString(), StringComparer.Ordinal).Select(BotAction.From).ToArray() : Array.Empty<BotAction>());
    public FairBotState Apply(BotAction action)
    {
#if ENGINE_SOURCE
        // CloneForSimulation already retained the candidate and removed its transaction/offer.
        if (RewindKeep != null && RewindKeep.Equals(action)) return WithGame(game.CloneExact());
        // Only record PowerHistory on simulation clones when opaque quest rewards need packet tracking.
        var clone = game.CloneExact(history: opaqueQuestRewards.Count != 0);
#else
        var clone = game.Clone(logging:false, resetRandomSeed:false, history:false);
#endif
        var player = clone.Player1.PlayerId == owner ? clone.Player1 : clone.Player2;
        var task = action.Resolve(player.Options());
#if ENGINE_SOURCE
        EngineMinion mutanus = task is PlayCardTask && task.Source is EngineMinion m && m.Card.Id == "WC_030"
            && m.Controller == player && m.Zone == player.HandZone ? m : null;
        int mutanusPreUnknown = mutanus != null ? player.Opponent.HandZone.Count(c => c is EngineUnknown) : 0;
        long mutanusPreFacts = mutanus != null ? clone.HistoryFacts.RecordCount : 0;
        HashSet<int> mutanusPreEnchIds = null;
        if (mutanus != null && mutanusPreUnknown > 0)
        {
            mutanusPreEnchIds = new HashSet<int>();
            for (int id = 0; id < clone.IdEntityDic.Capacity; id++)
                if (clone.IdEntityDic.At(id) is Enchantment e && e.Card.Id == "WC_030e") mutanusPreEnchIds.Add(id);
        }
#endif
        try {
#if ENGINE_SOURCE
        if (task.PlayerTaskType == PlayerTaskType.END_TURN)
            foreach (var fire in player.AppliedEnchantments?.Where(e => e.Card.Id == "CATA_EVENT_001e") ?? Enumerable.Empty<Enchantment>())
            {
                if (fire[SabberStoneCore.Actions.PayloadRules.Generation] == clone.Turn) continue;
                // Resolve no fuel or cancellation from private knowledge; replan after the public result.
                if (fire[GameTag.TAG_SCRIPT_DATA_NUM_2] <= 1)
                    throw new NotSupportedException("Private historical Phoenix ignition target is unavailable in a fair view.");
                fire[SabberStoneCore.Actions.PayloadRules.Generation] = clone.Turn;
                fire[GameTag.TAG_SCRIPT_DATA_NUM_2]--;
            }
        if (task is ChooseTask choice)
        {
            var decision = clone.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
            if (!clone.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId, choice.Choices), out var error))
                throw new InvalidOperationException(error);
        }
        else
#endif
        if (!clone.Process(task)) throw new InvalidOperationException("Simulation action rejected.");
        }
        catch (Exception error) when (FairHistory.IsPrivate(error)) { discards?.Discard(error); throw; }
        catch (Exception error) when (!(error is OutOfMemoryException)) { throw new SimulationFailureException(action, error); }
        discards?.Apply();
#if ENGINE_SOURCE
        if (!unfairFullInfo) SabberStoneCore.Actions.DiscoverRealRules.RedactSuspiciousOffers(clone);
#endif
        var result = WithGame(clone);
#if ENGINE_SOURCE
        if (mutanus != null && mutanusPreUnknown > 0)
        {
            bool summoned = clone.HistoryFacts.Query.Events<MinionSummonedFact>()
                .Any(f => f.Sequence > mutanusPreFacts && f.EntityId == mutanus.Id);
            bool confirmedHit = false;
            for (int id = 0; id < clone.IdEntityDic.Capacity; id++)
            {
                if (clone.IdEntityDic.At(id) is Enchantment ench && ench.Card.Id == "WC_030e"
                    && (mutanusPreEnchIds == null || !mutanusPreEnchIds.Contains(id))
                    && (ench.Creator?.Id == mutanus.Id || ench[GameTag.CREATOR] == mutanus.Id || ench.Target?.Id == mutanus.Id))
                { confirmedHit = true; break; }
            }
            if (summoned && !confirmedHit)
            {
                if (player.PlayerId == owner) result.ownMutanusUnknowns = result.ownMutanusUnknowns.Append(mutanusPreUnknown).ToArray();
                else result.opponentMutanusUnknowns = result.opponentMutanusUnknowns.Append(mutanusPreUnknown).ToArray();
            }
        }
        if (result.opaqueQuestRewards.Count != 0) {
            // A prior belongs to this hand residence, even if the actor returns or keeps its ID/definition.
            var retired = new HashSet<int>(clone.HistoryFacts.Query.Events<ResidenceChangedFact>()
                .Where(f => f.Sequence > game.HistoryFacts.RecordCount && f.Zone == EngineZone.HAND && !f.Entered)
                .Select(f => f.EntityId));
            foreach (var packet in clone.PowerHistory.Full) {
                if (packet is SabberStoneCore.Kettle.PowerHistoryChangeEntity changed) retired.Add(changed.Entity.Id);
                if (packet is SabberStoneCore.Kettle.PowerHistoryTagChange tag
                    && (tag.Tag == GameTag.CONTROLLER || tag.Tag == GameTag.ZONE && tag.Value != (int)EngineZone.HAND))
                    retired.Add(tag.EntityId);
            }
            result.opaqueQuestRewards = result.opaqueQuestRewards.Where(p => !retired.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        }
        // A source game built without history clones without a PowerHistory: nothing to clear.
        if (clone.PowerHistory != null && clone.PowerHistory.Full.Count != 0) clone.PowerHistory.Full.Clear();
        if (clone.PowerHistory != null && clone.PowerHistory.Last.Count != 0) clone.PowerHistory.Last.Clear();
#endif
        return result;
    }
    public double Evaluate() => Evaluate(false);
    // zeroDoomed (AiFixes doomed-minions): the bot's own doomed minions earn no board credit. Enemy ones keep theirs here: this
    // legacy evaluator has no swing term, and zeroing them would make Nightmare on an enemy a free removal.
    internal double Evaluate(bool zeroDoomed)
    {
        var bot = Bot; var enemy = bot.Opponent;
        if (bot.PlayState == PlayState.WON) return 1000000;
        if (bot.PlayState == PlayState.LOST) return -1000000;
        if (bot.PlayState == PlayState.TIED) return -100;
        double hpWeight = style == DeckStyle.Control || style == DeckStyle.Frost ? 1.3 : 1.1;
        double score = hpWeight * Life(Facts.Own.EffectiveLife) - Life(Facts.Opponent.EffectiveLife)
            + bot.BoardZone.Sum(m => zeroDoomed && DoomedMinions.Of(m) ? 0 : BoardValue(m)) - enemy.BoardZone.Sum(m => BoardValue(m))
            + bot.HandZone.Sum(c => c is EngineUnknown ? 5.5 : 2 + c.Cost * 1.8)
            + WeaponValue(bot.Hero.Weapon) - WeaponValue(enemy.Hero.Weapon);
#if ENGINE_SOURCE
        score += bot.BoardZone.GetLocations().Sum(location => location.Durability * 3.0)
            - enemy.BoardZone.GetLocations().Sum(location => location.Durability * 3.0);
#endif
        long incoming = enemy.BoardZone.Where(m => !m.IsFrozen && !m.CantAttack).Sum(m => (long)m.AttackDamage);
        if (incoming >= (long)bot.Hero.Health + bot.Hero.Armor && !bot.BoardZone.Any(m => m.HasTaunt)) score -= 200;
        return score;
    }
    private static double Life(long life) => life - Math.Max(0, 12 - life) * 2;
    private static double WeaponValue(EngineWeapon weapon) => weapon == null ? 0 : (long)weapon.AttackDamage * weapon.Durability * 1.8;
    private static double BoardValue(EngineMinion minion) => (FairCard.IsPassiveNonAttacker(minion) ? .1 : 1)
        * (2 + minion.AttackDamage * 2.2 + minion.Health * 1.2
        + minion.Cost * .6 + (minion.HasTaunt ? 2 : 0) + (minion.HasDivineShield ? 4 : 0)
        - (minion.IsFrozen ? Math.Min(6, minion.AttackDamage) : 0));
    public string Describe() => string.Join("|", new[] { game.Player1, game.Player2 }.Select(p =>
        $"{p.PlayerId}:{p.Hero.Health}:{p.Hero.Armor}:{p.RemainingMana}:" +
#if ENGINE_SOURCE
        (p.BoardZone.HasLocations ? string.Join(",", p.BoardZone.Slots.Select(c => c is BoardObject location
            ? $"{c.Id}:{c.Card.Id}:location:{location.Durability}:{c[GameTag.EXHAUSTED]}:{c[GameTag.LOCATION_ACTION_COOLDOWN]}:{location.Location.UsesCompleted}:{location.Location.Stage}:{location.Location.ConditionLocked}"
            : $"{c.Id}:{c.Card.Id}:{((EngineMinion)c).AttackDamage}:{((EngineMinion)c).Health}")) :
#endif
        string.Join(",", p.BoardZone.Select(c => $"{c.Id}:{c.Card.Id}:{c.AttackDamage}:{c.Health}"))
#if ENGINE_SOURCE
        )
#endif
        + ":" +
        string.Join(",", p.HandZone.Select(c => $"{c.Id}:{(c is EngineUnknown ? "UNKNOWN" : c.Card.Id)}")) + ":" +
        string.Join(",", p.DeckZone.Select(c => $"{c.Id}:UNKNOWN"))));
}
