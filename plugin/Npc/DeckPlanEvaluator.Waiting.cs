using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// What a held card gains by waiting. The search sees this turn and the reply, never the bot's next turn, so a card whose use
// comes later looked no better than any other card of its cost. Only public facts and the fair class prior are read.
public sealed partial class DeckPlanEvaluator
{
    // A later gain is worth less than the same gain now, so a use that is as good now is taken now.
    private const double WaitFade = .85;
    // Draws in which the opponent may still find a weapon while the card waits.
    private const int WeaponDraws = 3;
    // A hero power is what spare mana buys when no card fits.
    private const double HeroPowerGain = 3;

    private readonly struct CardUse
    {
        internal readonly bool BreaksWeapon, DrawsForWeapon;
        internal readonly int Mana;
        internal CardUse(bool breaksWeapon, bool drawsForWeapon, int mana) { BreaksWeapon = breaksWeapon; DrawsForWeapon = drawsForWeapon; Mana = mana; }
    }
    // Cached per card: Score asks on every search node.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CardUse> cardUses =
        new System.Collections.Concurrent.ConcurrentDictionary<string, CardUse>(StringComparer.Ordinal);
    private static string PlainText(string cardId) =>
        Regex.Replace(Regex.Replace(Cards.FromId(cardId)?.Text ?? "", @"<[^>]*>|\[x\]|[$#@]", ""), @"[\s_]+", " ").ToLowerInvariant();
    private static CardUse Use(string cardId) => cardUses.GetOrAdd(cardId, id => {
        string text = PlainText(id);
        // The whole text of The Coin and its like; a card that also does something else is not only waiting for mana.
        var mana = Regex.Match(text, @"^gain (\d+) mana crystals? this turn only\.?$");
        bool breaks = Regex.IsMatch(text, @"\bdestroy your opponent's weapon\b");
        return new CardUse(breaks, breaks && Regex.IsMatch(text, @"\bdraw cards? equal to its durability\b"),
            mana.Success ? int.Parse(mana.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0);
    });

    // ownTurnStarted: the reply is over, so the bot already has the crystal of the turn it waited for.
    private double WaitingValue(FairPlayer own, FairPlayer enemy, IReadOnlyList<FairCard> hand, bool ownTurnStarted)
    {
        double breaker = 0; int mana = 0;
        for (int i = 0; i < hand.Count; i++) {
            if (hand[i].Unknown) continue;
            var use = Use(hand[i].CardId);
            // One weapon at a time: a second card of this kind waits for nothing more.
            if (use.BreaksWeapon) breaker = Math.Max(breaker, WeaponToBreak(own, enemy, use.DrawsForWeapon));
            mana += use.Mana;
        }
        return WaitFade * breaker + (mana > 0 ? TemporaryMana(own, hand, mana, ownTurnStarted) : 0);
    }

    // Weapon destruction: the chance of a weapon worth destroying times what destroying it gains.
    private double WeaponToBreak(FairPlayer own, FairPlayer enemy, bool draws)
    {
        int room = Math.Min(Math.Max(0, 10 - own.Hand.Count), own.DeckCount);
        double coming = ComingWeapon(enemy, draws, room);
        // A weapon in play now is a certain target, so the card is worth most when it is played.
        return enemy.Weapon == null || enemy.Weapon.Durability <= 0 ? coming
            : Math.Max(coming, Weapon(enemy.Weapon, own.Board, enemy.Board, W.OwnLife * k.OwnLife) + DrawGain(enemy.Weapon.Durability, draws, room));
    }
    private double DrawGain(int durability, bool draws, int room) => draws ? Math.Min(room, durability) * 5.5 * k.UnknownCard * k.Hand : 0;
    // The Weapon formula for a weapon that is not in play yet; a weapon comes down when it has a minion to hit.
    private double BreakGain(int attack, int durability, bool draws, int room) => durability <= 0 ? 0
        : attack * (Math.Min(.6, W.OwnLife * k.OwnLife * .5) + .4) * (2 * (1 - Math.Pow(.5, durability))) * k.Weapon + DrawGain(durability, draws, room);
    private readonly Dictionary<(CardClass, string, int, int, int, bool), double> comingWeapons = new Dictionary<(CardClass, string, int, int, int, bool), double>();
    private double ComingWeapon(FairPlayer enemy, bool draws, int room)
    {
        CardClass heroClass;
        if (inferredClass.HasValue) heroClass = inferredClass.Value;
        else try { heroClass = Cards.FromId(enemy.Hero.CardId).Class; } catch (Exception) { return 0; }
        // The opponent's unseen cards, and how many of them it holds or draws in that time.
        int population = enemy.Hand.Count + enemy.DeckCount, cards = enemy.Hand.Count + Math.Min(WeaponDraws, enemy.DeckCount);
        string power = enemy.HeroPower?.CardId ?? "";
        var key = (heroClass, power, cards, population, room, draws); double value;
        if (comingWeapons.TryGetValue(key, out value)) return value;
        bool inferred = Brain != null && Brain.ReplyPrior != ReplyPrior.Class && inferredClass.HasValue;
        if (inferred && inferredTable == null) inferredTable = DeckInference.Table(inferredClass.Value, inferredPlays, Brain);
        var table = inferred ? inferredTable : CardFrequencies.ForOrEmpty(heroClass);
        // Its owner swings once before the bot can answer, so one charge is already gone.
        double total = table.Sum(f => f.Weight), copies = 0, gain = 0;
        foreach (var f in table) {
            var card = Cards.FromId(f.CardId); if (card.Type != CardType.WEAPON || card.ATK <= 0) continue;
            int seen; playedCopies.TryGetValue(f.CardId, out seen);
            double left = Math.Max(0, Math.Min(f.Copies - seen, 30 * f.Weight / total - seen));
            copies += left; gain += left * BreakGain(card.ATK, card[GameTag.DURABILITY] - 1, draws, room);
        }
        double miss = 1;
        for (int i = 0; i < cards; i++) miss *= Math.Max(0, (population - copies - i) / (population - i));
        // A hero power that equips a weapon is a target the opponent can always make.
        var made = power.Length == 0 ? Match.Empty : Regex.Match(PlainText(power), @"\bequip an? (\d+)/(\d+)\b");
        double always = !made.Success ? 0 : BreakGain(int.Parse(made.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
            int.Parse(made.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) - 1, draws, room);
        double drawn = copies > 0 ? gain / copies : 0;
        return comingWeapons[key] = Math.Max(always, (1 - miss) * drawn + miss * always);
    }

    // The Deathrattle a card in hand will have on the board, priced like a captured minion's (HeldValue).
    private readonly Dictionary<string, double> printedDeaths = new Dictionary<string, double>(StringComparer.Ordinal);
    private double PrintedDeath(string cardId)
    {
        double value; if (printedDeaths.TryGetValue(cardId, out value)) return value;
        var card = Cards.FromId(cardId);
        if (card.Power?.DeathrattleTask != null) {
            var death = DeathMeasures.For(card, card);
            value = .65 * (Vector(death.Now, 1, death.Now.Cards, death.Now.OpponentCards, true) + Vector(death.Later, 1, death.Later.Cards, death.Later.OpponentCards, true))
                + death.Now.Other + death.Later.Other;
        }
        return printedDeaths[cardId] = value;
    }
    // The Coin and its like: how much better the hand's best plays get with the mana, on the next turn or the one after.
    private double TemporaryMana(FairPlayer own, IReadOnlyList<FairCard> hand, int extra, bool ownTurnStarted)
    {
        int crystals = own.BaseMana + (ownTurnStarted ? 0 : 1);
        int next = Math.Min(10, crystals) - (ownTurnStarted ? own.OverloadLocked : own.OverloadOwed), after = Math.Min(10, crystals + 1);
        // best[m]: the most that m mana can add to the board from this hand.
        var best = new double[Math.Max(next, after) + extra + 1];
        for (int m = Math.Max(0, own.HeroPower?.Cost ?? int.MaxValue); m < best.Length; m++) best[m] = HeroPowerGain;
        // Extra mana never goes above the maximum, so it pays for more cards but not for a more expensive one.
        int dearest = Math.Max(10, own.BaseMana);
        for (int i = 0; i < hand.Count; i++) {
            var card = hand[i]; if (card.Unknown || card.Cost <= 0 || card.Cost > dearest || card.Cost >= best.Length) continue;
            double gain = card.Type == CardType.MINION ? (Board(card) + PrintedDeath(card.CardId)) * k.OwnBoard - HandCard(card) * k.Hand : 0;
            if (gain <= 0) continue;
            for (int m = best.Length - 1; m >= card.Cost; m--) best[m] = Math.Max(best[m], best[m - card.Cost] + gain);
        }
        double Gain(int mana) => mana < 0 ? 0 : best[mana + extra] - best[mana];
        return Math.Max(WaitFade * Gain(next), WaitFade * WaitFade * Gain(after));
    }
}
