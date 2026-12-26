using System;
using System.Collections.Generic;

namespace SoloStone.ClassicAi
{
    // Inside the namespace, so that these names win over the game client's own global types (Card, Entity, ...).
    using SabberStoneCore.Enchants;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;
    using static SoloStone.ClassicAi.ClassicCards;

    // Between the engine and the simulator. The plugin only ever passes it the masked copy of a FairBotState: for the
    // other player it takes counts, what the view shows openly and the public history, never a hidden card.
    internal static class ClassicBridge
    {
        internal const short Hidden = -1;        // a card the viewer does not know

        // A card or Hero Power in sight that the simulator has no rules for.
        private sealed class UnknownCard : Exception
        {
            internal UnknownCard(string id) : base("unknown card " + id) { }
        }

        // viewer: the seat (0 or 1) whose view `game` is; -1 reads both sides completely (the rules check only).
        // secrets: how many face-down Secrets the other side has, which a fair view has taken off the table.
        // deckKnowledge: what the viewer knows to be left in their own deck, for slots the view does not fill.
        // Null on success, else the reason the position cannot be played.
        internal static string Read(Game game, ClassicSim sim, int viewer, int secrets = 0,
            IReadOnlyDictionary<string, int> deckKnowledge = null, int opposingCoin = -1)
        {
            try
            {
                sim.Clear();
                sim.Turn = game.Turn;
                sim.Current = game.CurrentPlayer == game.Player1 ? 0 : 1;
                for (int s = 0; s < 2; s++) ReadSide(game, sim, s, viewer < 0 || viewer == s);
                for (int s = 0; s < 2; s++) ReadValues(game, sim, s, viewer < 0 || viewer == s);
                if (viewer >= 0)
                {
                    ReadOwnDeck(game, sim, viewer, deckKnowledge);
                    var other = sim.P[1 - viewer];
                    other.SecretCount = Math.Min(secrets, other.Secrets.Length);
                    for (int i = 0; i < other.SecretCount; i++) other.Secrets[i] = Hidden;
                    ReadShownCards(game, sim, viewer);
                    if (opposingCoin >= 0 && opposingCoin < other.HandCount)
                    {
                        other.Hand[opposingCoin].Card = GAME_005;
                        other.Hand[opposingCoin].Public = true;
                    }
                }
                for (int s = 0; s < 2; s++) ReadChoice(game, sim, s, viewer);
                if (game.State == State.COMPLETE)
                    sim.Winner = game.Player1.PlayState == PlayState.WON ? 0
                        : game.Player2.PlayState == PlayState.WON ? 1 : 2;
                return null;
            }
            catch (UnknownCard e) { return e.Message; }
        }

        private static Controller Player(Game game, int seat) => seat == 0 ? game.Player1 : game.Player2;

        private static short Entry(string id)
        {
            if (!TryIndex(id, out short entry)) throw new UnknownCard(id);
            return entry;
        }

        private static string BaseId(string id)
            => id != null && id.StartsWith("VAN_", StringComparison.Ordinal) ? id.Substring(4) : id;

        private static void ReadSide(Game game, ClassicSim sim, int s, bool all)
        {
            var player = Player(game, s);
            var x = sim.P[s];
            var hero = player.Hero;
            x.Hp = hero.Health; x.MaxHp = hero.BaseHealth; x.Armor = hero.Armor;
            x.Frozen = hero.IsFrozen; x.Immune = hero.IsImmune;
            x.Attacks = hero.NumAttacksThisTurn; x.Fatigue = hero.Fatigue; x.Class = (byte)player.HeroClass;
            x.Crystals = player.BaseMana; x.Mana = player.RemainingMana;
            x.OverloadOwed = player.OverloadOwed; x.OverloadLocked = player.OverloadLocked;
            x.Played = player.NumCardsPlayedThisTurn;
            x.MinionsPlayed = player.NumMinionsPlayedThisTurn;
            // Millhouse's effect sits on his owner and empties the other player's spell costs.
            var opponent = Player(game, 1 - s);
            if (opponent.AppliedEnchantments != null)
                foreach (var e in opponent.AppliedEnchantments)
                    if (BaseId(e.Card.Id) == "NEW1_029t") x.FreeSpells = true;
            foreach (var played in player.GraveyardZone)
                if (!(played is Unknown) && played[GameTag.HEADCRACK_COMBO] == 1) x.Headcracks++;
            x.Power = HeroPowers.Of(hero.HeroPower.Card.Id);
            if (x.Power < 0) throw new UnknownCard(hero.HeroPower.Card.Id);
            x.PowerUsed = hero.HeroPower.IsExhausted;
            if (player.AppliedEnchantments != null)
                foreach (var e in player.AppliedEnchantments)
                {
                    string id = BaseId(e.Card.Id);
                    if (id == "EX1_145o") x.Preparation = true;
                    else if (id == "EX1_612o") x.KirinTor = true;
                    else if (id.StartsWith("NEW1_036", StringComparison.Ordinal)) x.CommandingShout = true;
                }
            foreach (var minion in player.BoardZone)
            {
                var m = ReadMinion(game, minion);
                sim.PlayOrder = Math.Max(sim.PlayOrder, m.Order);
                x.Board[x.BoardCount++] = m;
            }
            foreach (var held in player.HandZone)
            {
                // A masked view shows an opponent's card only when the whole table knows it.
                bool masked = held is Unknown;
                if (masked && all) throw new UnknownCard("(a hidden card in the own hand)");
                int id = all ? held.Id : 50000 + s * 16 + x.HandCount;
                x.Hand[x.HandCount++] = new HeldCard
                {
                    Id = id, Card = masked ? Hidden : Entry(held.Card.Id), Public = !all && !masked,
                };
            }
            if (all)
            {
                foreach (var card in player.DeckZone)
                    if (!(card is Unknown)) x.Deck[x.DeckCount++] = Entry(card.Card.Id);
                foreach (var secret in player.SecretZone)
                    if (x.SecretCount < x.Secrets.Length) x.Secrets[x.SecretCount++] = Entry(secret.Card.Id);
            }
            else
            {
                x.DeckCount = Math.Min(x.Deck.Length, player.DeckZone.Count);
                for (int i = 0; i < x.DeckCount; i++) x.Deck[i] = Hidden;
            }
        }

        // Enchantments that act through a trigger; a copy of the minion (Faceless Manipulator) gets them without it.
        private static bool NeedsTrigger(string id)
            => id == "EX1_316e" || id == "EX1_128e" || id == "CS2_063e" || id == "EX1_363e" || id == "EX1_334e";

        private static Minion ReadMinion(Game game, SabberStoneCore.Model.Entities.Minion minion)
        {
            var m = new Minion
            {
                Id = minion.Id, Order = minion.OrderOfPlay, Card = Entry(minion.Card.Id), Health = (short)minion.Health,
                MaxHealth = (short)minion.BaseHealth, Attacks = (byte)Math.Min(9, minion.NumAttacksThisTurn),
            };
            int flags = 0;
            if (minion.HasTaunt) flags |= Flag.Taunt;
            if (minion.HasDivineShield) flags |= Flag.DivineShield;
            if (minion.HasStealth) flags |= Flag.Stealth;
            if (minion.IsFrozen) flags |= Flag.Frozen;
            if (minion.IsSilenced) flags |= Flag.Silenced;
            if (minion.IsImmune)
            {
                flags |= Flag.Immune | Flag.ImmuneForGood;
                foreach (var one in game.OneTurnEffects)
                    if (one.entityId == minion.Id && one.effect.Tag == GameTag.IMMUNE) flags &= ~Flag.ImmuneForGood;
            }
            if ((minion.IsExhausted || minion[GameTag.NUM_TURNS_IN_PLAY] == 0) && minion.NumAttacksThisTurn == 0)
                flags |= Flag.Sick;
            if (minion.AppliedEnchantments != null)
                foreach (var e in minion.AppliedEnchantments)
                {
                    bool first = e.Controller == game.Player1;
                    if (e.ActivatedTrigger == null && NeedsTrigger(BaseId(e.Card.Id))) continue;
                    switch (BaseId(e.Card.Id))
                    {
                        case "EX1_316e": flags |= Flag.Doomed; break;
                        case "EX1_334e": flags |= Flag.Borrowed; break;
                        case "DREAM_05e":
                            flags |= Flag.Nightmare;
                            m.Nightmare |= (byte)(first ? 1 : 2);
                            break;
                        case "EX1_128e":
                            flags |= Flag.Concealed;
                            if (e.Controller != minion.Controller) flags |= Flag.ConcealedByFoe;
                            break;
                        case "CS2_063e": m.Corrupt |= (byte)(first ? 1 : 2); break;
                        case "EX1_158e": m.Treants++; break;
                        case "CS2_038e": m.Ancestral++; break;
                        case "EX1_363e": if (first) m.Wisdom0++; else m.Wisdom1++; break;
                    }
                }
            // A borrowed minion has not been on this side for a turn and may attack all the same.
            if ((flags & Flag.Borrowed) != 0 && !minion.IsExhausted) flags &= ~Flag.Sick;
            m.Flags = flags;
            // Ancient Mage's Spell Damage is only a tag on the minion, without an enchantment to see.
            int printed = minion.IsSilenced ? 0 : SpellPower[m.Card];
            m.SpellBonus = (byte)Math.Max(0, minion[GameTag.SPELLPOWER] - printed);
            return m;
        }

        // What needs both boards: the weapon, one-turn bonuses, granted keywords, auras, and the hand's costs.
        private static void ReadValues(Game game, ClassicSim sim, int s, bool all)
        {
            var player = Player(game, s);
            var x = sim.P[s];
            bool rhino = false;
            for (int i = 0; i < x.BoardCount; i++)
            {
                if (!x.Board[i].Text) continue;
                rhino |= x.Board[i].Card == DS1_178;
            }
            x.WeaponCard = -1;
            var weapon = player.Hero.Weapon;
            if (weapon != null)
            {
                x.WeaponCard = Entry(weapon.Card.Id);
                x.WeaponDurability = weapon.Durability;
                x.WeaponAttack = 0;
                x.WeaponAttack = weapon.AttackDamage - sim.WeaponAttackOf(s);     // less Spiteful Smith
            }
            x.TempAttack = player.Hero.AttackDamage - (s == sim.Current && weapon != null ? weapon.AttackDamage : 0);
            for (int i = 0; i < x.BoardCount; i++)
            {
                ref Minion m = ref x.Board[i];
                var minion = player.BoardZone[i];
                // The engine's Health already counts the auras.
                m.AuraHealth = (sbyte)sim.HealthAura(s, i);
                bool printed = (Keywords[m.Card] & Flag.Charge) != 0 && m.Text;
                // Charge from Warsong Commander or the spell stays on the minion, unlike an aura's. The engine counts it
                // beside Tundra Rhino's, not beside Southsea Deckhand's own, and takes it with the Deckhand's weapon.
                bool fromAura = rhino && Races[m.Card] == Beast && minion[GameTag.CHARGE] < 2
                    || m.Card == CS2_146 && m.Text && player.Hero.Weapon != null
                    || m.Has(Flag.Borrowed);          // Shadow Madness lends the Charge for the turn
                if (printed || minion.HasCharge && !fromAura) m.Flags |= Flag.Charge;
                if (minion.HasWindfury && !(m.Card == EX1_412 && m.Text)) m.Flags |= Flag.Windfury;
                foreach (var one in game.OneTurnEffects)
                    if (one.entityId == m.Id && one.effect.Tag == GameTag.ATK)
                        m.TempAttack += (short)(one.effect.Operator == EffectOperator.SUB
                            ? -one.effect.Value : one.effect.Value);
            }
            sim.UpdateAuras(s);                   // this side only: the other may not have its AuraHealth yet
            // The stored Attack is the shown one without everything the simulator adds to it.
            for (int i = 0; i < x.BoardCount; i++)
            {
                ref Minion m = ref x.Board[i];
                m.Attack = 100;
                int bonus = m.Card == EX1_335 && m.Text ? 0 : sim.AttackOf(s, i) - 100;
                m.Attack = (short)(player.BoardZone[i].AttackDamage - bonus);
            }
            if (!all) return;
            for (int i = 0; i < x.HandCount; i++)
                x.Hand[i].CostMod = (sbyte)CostMod(sim, s, i, ((Playable)player.HandZone[i]).Cost);
        }

        // What Shadowstep, Freezing Trap and the like did to a card's cost.
        private static int CostMod(ClassicSim sim, int s, int i, int cost)
        {
            sim.P[s].Hand[i].CostMod = 0;
            int plain = sim.CostOf(s, i);
            if (plain == cost) return 0;
            // A cost of zero hides how large the reduction is; the usual sizes are tried first.
            for (int size = 2; size <= 6; size += 2)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    sim.P[s].Hand[i].CostMod = (sbyte)(size * sign);
                    if (sim.CostOf(s, i) == cost) return size * sign;
                }
            return cost - plain;
        }

        // The viewer knows which cards are left in their deck, not their order: the simulator gets them sorted.
        private static void ReadOwnDeck(Game game, ClassicSim sim, int viewer,
            IReadOnlyDictionary<string, int> knowledge)
        {
            var x = sim.P[viewer];
            int size = Math.Min(x.Deck.Length, Player(game, viewer).DeckZone.Count);
            if (x.DeckCount < size && knowledge != null)
            {
                var left = new List<short>();
                foreach (var pair in knowledge)
                    for (int i = 0; i < pair.Value; i++) left.Add(Entry(pair.Key));
                left.Sort();
                for (int i = 0; i < x.DeckCount; i++) left.Remove(x.Deck[i]);
                // Fewer known cards than slots: repeat them. More: take an even spread of them.
                int missing = size - x.DeckCount;
                for (int i = 0; i < missing && left.Count > 0; i++)
                    x.Deck[x.DeckCount++] = left[left.Count >= missing ? i * left.Count / missing : i % left.Count];
            }
            if (x.DeckCount < size) throw new UnknownCard("(an unknown card in the own deck)");
            Array.Sort(x.Deck, 0, x.DeckCount);
        }

        // What each side has shown: the cards it played and discarded, from the public history (which names no
        // face-down Secret), and what lies in its graveyard.
        private static void ReadShownCards(Game game, ClassicSim sim, int viewer)
        {
            var counted = new HashSet<int>();
            var history = game.HistoryFacts.Query;
            foreach (var fact in history.Events<HistoryCardFact>())
            {
                if (!(fact is CardPlayedFact) && !(fact is CardDiscardedFact) || !fact.DefinitionKnown) continue;
                if (fact.EntityId != 0 && !counted.Add(fact.EntityId)) continue;
                var card = Cards.FromAssetId(fact.DbfId);
                if (card.Type == CardType.HERO_POWER) continue;
                // The history names an enemy Secret that was destroyed or countered face down; the game never shows it.
                if (card.IsSecret && fact is CardPlayedFact && fact.ControllerId != Player(game, viewer).Id
                    && !(game.IdEntityDic.TryGetValue(fact.EntityId, out var secret)
                        && secret[GameTag.REVEALED] != 0)) continue;
                // A card without rules that has left the table no longer matters to the position.
                if (!TryIndex(card.Id, out short played)) continue;
                sim.P[fact.ControllerId == game.Player1.Id ? 0 : 1].Show(played);
            }
            for (int s = 0; s < 2; s++)
                foreach (var e in Player(game, s).GraveyardZone)
                {
                    if (e is Unknown || counted.Contains(e.Id)) continue;
                    // Tokens and summoned copies are not cards of a deck. A Secret is shown only by the history.
                    if (!TryIndex(e.Card.Id, out short entry) || Secret[entry]) continue;
                    if (!Collectible[entry] && entry != GAME_005) continue;
                    if (e is SabberStoneCore.Model.Entities.Minion && e[GameTag.CREATOR] != 0) continue;
                    counted.Add(e.Id);
                    sim.P[s].Show(entry);
                }
        }

        private static void ReadChoice(Game game, ClassicSim sim, int s, int viewer)
        {
            var player = Player(game, s);
            if (player.Choice == null || viewer >= 0 && viewer != s) return;
            sim.Current = s;
            foreach (int id in player.Choice.Choices)
                if (sim.PickCount < sim.Picks.Length)
                    sim.Picks[sim.PickCount++] = Entry(game.IdEntityDic[id].Card.Id);
        }

        // ---- from the simulator's action to the engine's ---------------------------------------------------------------

        // The entity a target number stands for.
        private static int TargetId(Game game, ClassicSim sim, int target)
        {
            if (target == ClassicSim.None) return 0;
            if ((target & 7) == ClassicSim.Hero) return Player(game, target >> 3).Hero.Id;
            return sim.P[target >> 3].Board[target & 7].Id;
        }

        // The one of `options` that is this action of the simulator's position, or null. The position must be the one
        // read from `game`.
        internal static BotAction Find(Game game, ClassicSim sim, int action, IReadOnlyList<BotAction> options)
        {
            var me = sim.P[sim.Current];
            int type = ClassicSim.TypeOf(action), source = ClassicSim.SourceOf(action);
            int target = TargetId(game, sim, ClassicSim.TargetOf(action));
            BotAction near = null;
            for (int i = 0; i < options.Count; i++)
            {
                var o = options[i];
                switch (type)
                {
                    case ClassicSim.EndTurnType:
                        if (o.Type == PlayerTaskType.END_TURN) return o;
                        break;
                    case ClassicSim.PowerType:
                        if (o.Type == PlayerTaskType.HERO_POWER && o.Target == target) return o;
                        break;
                    case ClassicSim.AttackType:
                        if (o.Target != target) break;
                        if (source == ClassicSim.Hero ? o.Type == PlayerTaskType.HERO_ATTACK
                            : o.Type == PlayerTaskType.MINION_ATTACK && o.Source == me.Board[source].Id) return o;
                        break;
                    case ClassicSim.PlayType:
                        if (o.Type != PlayerTaskType.PLAY_CARD || o.Source != me.Hand[source].Id) break;
                        if (o.Target != target || Math.Max(0, o.ChooseOne) != EngineChoice(me.Hand[source].Card, ClassicSim.ChoiceOf(action))) break;
                        if (Kind[me.Hand[source].Card] != CardKind.Minion) return o;
                        if (o.Position == ClassicSim.PositionOf(action)) return o;
                        // No option for that position: the append option, else any.
                        if (near == null || o.Position < 0) near = o;
                        break;
                    case ClassicSim.PickType:
                        if (o.Type == PlayerTaskType.CHOOSE && PickedCard(game, o) == sim.Picks[source]) return o;
                        break;
                }
            }
            return near;
        }

        // The network's action features retain their trained branch numbers.
        // The engine offers these three Classic cards in card-text order.
        private static int EngineChoice(int card, int choice)
        {
            if (choice == 0) return 0;
            return card == EX1_160 || card == EX1_178 || card == NEW1_007 ? 3 - choice : choice;
        }

        // The card a one-card choice takes. BotAction keeps the chosen entity ids only in its text form.
        private static int PickedCard(Game game, BotAction action)
        {
            string text = action.ToString();
            if (!int.TryParse(text.Substring(text.LastIndexOf(':') + 1), out int id)) return Hidden;
            return game.IdEntityDic.TryGetValue(id, out var entity) && TryIndex(entity.Card.Id, out short entry)
                ? entry : Hidden;
        }

        // The action in words, for the log.
        internal static string Describe(ClassicSim sim, int action)
        {
            if (ClassicSim.TypeOf(action) == ClassicSim.EndTurnType) return "end turn";
            var me = sim.P[sim.Current];
            int source = ClassicSim.SourceOf(action), t = ClassicSim.TargetOf(action);
            string to = "";
            if (t != ClassicSim.None)
                to = " -> " + (t >> 3 == sim.Current ? "own " : "enemy ")
                    + ((t & 7) == ClassicSim.Hero ? "hero" : Name(sim.P[t >> 3].Board[t & 7].Card));
            switch (ClassicSim.TypeOf(action))
            {
                case ClassicSim.PlayType:
                    int choice = ClassicSim.ChoiceOf(action), card = me.Hand[source].Card;
                    return "play " + Name(card) + (choice > 0 ? " #" + choice : "") + to
                        + (Kind[card] == CardKind.Minion ? " @" + ClassicSim.PositionOf(action) : "");
                case ClassicSim.AttackType:
                    return "attack with " + (source == ClassicSim.Hero ? "hero" : Name(me.Board[source].Card)) + to;
                case ClassicSim.PowerType: return "hero power" + to;
                default: return "pick " + Name(sim.Picks[source]);
            }
        }
    }
}
