using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// A copy of a game that looks the same from one seat while the hidden things in it are others. The engine's own records of
// the match (history facts, played cards, message log) are rewritten to match, so the copy is a complete other past. A Secret
// that was renamed on the table alone would leave its old name in those records, and a leak through them would go unseen.
internal static class Twin
{
    internal static readonly string[] Kinds =
        { "enemy hand and deck", "enemy Secrets", "enemy deck order", "own deck order", "random state" };

    // The cards that a hidden card may turn into: those of the format that is played.
    internal static Func<Card, bool> InFormat = c => c.Id.StartsWith("VAN_", StringComparison.Ordinal);

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", Any);

    internal static Controller Player(Game game, int playerId)
        => game.Player1.PlayerId == playerId ? game.Player1 : game.Player2;

    // counts: how many things of each kind were changed, added up; may be null.
    internal static Game Of(Game game, int viewer, int seed, string[] kinds, int[] counts)
    {
        var copy = game.CloneExact(true);
        var random = new Random(seed);
        var me = Player(copy, viewer);
        var foe = me == copy.Player1 ? copy.Player2 : copy.Player1;
        var renamed = new Dictionary<int, Card>();
        foreach (string kind in kinds)
        {
            int n;
            switch (Array.IndexOf(Kinds, kind))
            {
                case 0: n = HandAndDeck(copy, foe, viewer, random, renamed); break;
                case 1: n = Secrets(copy, foe, random, renamed); break;
                case 2: n = Shuffle(foe, random); break;
                case 3: n = Shuffle(me, random); break;
                case 4: n = Seed(copy, random.Next()); break;
                default: throw new ArgumentException(kind);
            }
            if (counts != null) counts[Array.IndexOf(Kinds, kind)] += n;
        }
        CopyLog(game, copy, renamed);
        return copy;
    }

    // Every enemy card in hand and deck that the player cannot name becomes another one. One time in two the hand and
    // the deck trade cards; else each becomes any card of the format, also one the AI has no rules for.
    private static int HandAndDeck(Game game, Controller foe, int viewer, Random random, Dictionary<int, Card> renamed)
    {
        var known = PublicHandKnowledge.Read(game, foe, game.HistoryFacts.ProjectForFairView(game, viewer));
        // A card that was played or died in the open and went back keeps its name: another one would change what everyone saw.
        var played = new HashSet<int>(game.HistoryFacts.Query.Plays().Select(p => p.EntityId).Concat(game.HistoryFacts.Query.Deaths().Select(d => d.EntityId)));
        var hand = foe.HandZone.Where(c => c.Id != game.OpeningCoinEntityId && !known.ContainsKey(c.Id) && !played.Contains(c.Id)).ToList();
        var deck = foe.DeckZone.Where(c => !played.Contains(c.Id)).OrderBy(_ => random.Next()).ToList();
        int n = 0;
        if (random.Next(2) == 0)
            for (int i = 0; i < hand.Count && i < deck.Count; i++)
            {
                Card a = hand[i].Card, b = deck[i].Card;
                if (a.Id == b.Id) continue;
                Become(game, foe, hand[i], b, renamed);
                Become(game, foe, deck[i], a, renamed);
                n++;
            }
        else
        {
            var pool = Cards.All.Where(c => InFormat(c) && c.Collectible
                && (c.Class == foe.BaseClass || c.Class == CardClass.NEUTRAL) && c.Type != CardType.HERO)
                .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            foreach (var card in hand.Concat(deck)) Become(game, foe, card, pool[random.Next(pool.Length)], renamed);
            for (int i = 0; i < foe.DeckCards.Count; i++) foe.DeckCards[i] = pool[random.Next(pool.Length)];
            n = hand.Count + deck.Count;
        }
        return n;
    }

    // The card keeps its place and its entity id.
    private static void Become(Game game, Controller owner, IPlayable old, Card card, Dictionary<int, Card> renamed)
    {
        var facts = Fork(game);
        old.OngoingEffect?.Remove();
        old.ActivatedTrigger?.Remove();
        var made = Entity.FromCard(owner, card, new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = owner.PlayerId,
            [GameTag.ZONE] = (int)old.Zone.Type, [GameTag.ZONE_POSITION] = old.ZonePosition + 1 }, id: old.Id);
        if (made.ChooseOnePlayables != null)
        {
            // With a given id the engine does not make the two halves, so they come from a card made the usual way.
            var fresh = Entity.FromCard(owner, card);
            made.ChooseOnePlayables = fresh.ChooseOnePlayables;
            foreach (var half in made.ChooseOnePlayables) half[GameTag.CREATOR] = half[GameTag.PARENT_CARD] = made.Id;
            fresh[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
        }
        if (old.Zone == owner.HandZone) owner.HandZone.ChangeEntity(old, made);
        else owner.DeckZone.ChangeEntity(old, made);
        game.IdEntityDic[old.Id] = made;
        renamed[old.Id] = card;
        Restore(game, facts);
        Rename(game, old.Id, card);
    }

    // Every face-down enemy Secret becomes another one of its class.
    private static int Secrets(Game game, Controller foe, Random random, Dictionary<int, Card> renamed)
    {
        int n = 0;
        foreach (var old in foe.SecretZone.Where(c => c.IsSecret).ToArray())
        {
            var others = Cards.All.Where(c => c.IsSecret && c.Collectible && c.Class == old.Card.Class
                    && InFormat(c) && foe.SecretZone.All(x => x.Card.Id != c.Id))
                .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            if (others.Length == 0) continue;
            Card was = old.Card, card = others[random.Next(others.Length)];
            var facts = Fork(game);
            int order = old.OrderOfPlay, at = old.ZonePosition;
            old.ActivatedTrigger?.Remove();
            var made = (Spell)Entity.FromCard(foe, card, new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = foe.PlayerId,
                [GameTag.ZONE] = (int)Zone.SECRET, [GameTag.ZONE_POSITION] = at + 1 }, id: old.Id);
            foe.SecretZone.Remove(old);
            foe.SecretZone.Add(made);
            game.IdEntityDic[old.Id] = made;
            made.OrderOfPlay = order;
            for (int k = 0; k < foe.PlayHistory.Count; k++)
            {
                if (foe.PlayHistory[k].SourceId != old.Id) continue;
                object play = foe.PlayHistory[k];
                Field(play.GetType(), "SourceCard").SetValue(play, card);
                foe.PlayHistory[k] = (PlayHistoryEntry)play;
            }
            int last = foe.CardsPlayedThisTurn.LastIndexOf(was);
            if (last >= 0) foe.CardsPlayedThisTurn[last] = card;
            renamed[old.Id] = card;
            Restore(game, facts);
            Rename(game, old.Id, card);
            n++;
        }
        return n;
    }

    private static int Shuffle(Controller player, Random random)
    {
        var slots = (IPlayable[])Field(player.DeckZone.GetType(), "_entities").GetValue(player.DeckZone);
        int count = player.DeckZone.Count;
        for (int i = count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            var card = slots[i]; slots[i] = slots[j]; slots[j] = card;
        }
        return count > 1 ? 1 : 0;
    }

    // The state of the engine's dice, and the seed itself where the game and its setup keep it.
    private static int Seed(Game game, int seed)
    {
        game.SetRandomSeed(seed);
        Field(typeof(Game), "Seed").SetValue(game, (long)seed);
        object setup = Field(typeof(Game), "_gameConfig").GetValue(game);
        Field(setup.GetType(), "RandomSeed").SetValue(setup, (long?)seed);
        return 1;
    }

    // ---- the engine's records ------------------------------------------------------------------------------------------

    private static FieldInfo Field(System.Type type, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var field = t.GetField(name, Any | BindingFlags.DeclaredOnly)
                ?? t.GetField("<" + name + ">k__BackingField", Any | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        throw new MissingFieldException(type.Name, name);
    }

    private static HistoryFacts Fork(Game game) => (HistoryFacts)typeof(HistoryFacts)
        .GetMethod("Fork", Any, null, System.Type.EmptyTypes, null).Invoke(game.HistoryFacts, null);

    // Forgets what the exchange itself wrote into the record.
    private static void Restore(Game game, HistoryFacts saved)
    {
        foreach (var field in typeof(HistoryFacts).GetFields(Any)) field.SetValue(game.HistoryFacts, field.GetValue(saved));
    }

    // Every record that names this entity now names another card.
    private static void Rename(Game game, int id, Card card)
    {
        var facts = game.HistoryFacts;
        object definition = typeof(HistoryFacts).GetMethod("Definition", Any).Invoke(facts, new object[] { card });
        HistoryFact[] Map(HistoryFact[] old)
        {
            var made = (HistoryFact[])old.Clone();
            for (int i = 0; i < made.Length; i++)
            {
                if (!(made[i] is HistoryCardFact fact) || fact.EntityId != id) continue;
                made[i] = (HistoryFact)clone.Invoke(fact, null);
                Field(fact.GetType(), "_definition").SetValue(made[i], definition);
            }
            return made;
        }
        var chunks = Field(typeof(HistoryFacts), "_chunks");
        var tail = Field(typeof(HistoryFacts), "_tail");
        chunks.SetValue(facts, ((List<HistoryFact[]>)chunks.GetValue(facts)).Select(Map).ToList());
        tail.SetValue(facts, Map((HistoryFact[])tail.GetValue(facts)));
        Field(typeof(HistoryFacts), "_summaries").SetValue(facts, null);
    }

    // The message log names every card. A copied game starts without one, so it gets the real one with the new names.
    private static void CopyLog(Game from, Game to, Dictionary<int, Card> renamed)
    {
        if (from.PowerHistory == null || to.PowerHistory == null) return;
        PowerHistoryEntity Body(PowerHistoryEntity body)
        {
            if (string.IsNullOrEmpty(body.Name) || !renamed.TryGetValue(body.Id, out var card)) return body;
            var made = (PowerHistoryEntity)clone.Invoke(body, null);
            made.Name = card.Id;
            made.Tags = new Dictionary<GameTag, int>(body.Tags);
            foreach (var tag in new[] { GameTag.COST, GameTag.ATK, GameTag.HEALTH, GameTag.CARDTYPE, GameTag.CLASS, GameTag.RARITY })
                if (made.Tags.ContainsKey(tag)) made.Tags[tag] = card[tag];
            return made;
        }
        IPowerHistoryEntry Entry(IPowerHistoryEntry entry)
        {
            if (entry is PowerHistoryShowEntity show && !ReferenceEquals(Body(show.Entity), show.Entity))
            {
                var made = (PowerHistoryShowEntity)clone.Invoke(show, null);
                made.Entity = Body(show.Entity);
                return made;
            }
            if (entry is PowerHistoryFullEntity full && !ReferenceEquals(Body(full.Entity), full.Entity))
            {
                var made = (PowerHistoryFullEntity)clone.Invoke(full, null);
                made.Entity = Body(full.Entity);
                return made;
            }
            return entry;
        }
        to.PowerHistory.Full.Clear();
        to.PowerHistory.Full.AddRange(from.PowerHistory.Full.Select(Entry));
        to.PowerHistory.Last.Clear();
        to.PowerHistory.Last.AddRange(from.PowerHistory.Last.Select(Entry));
    }
}
