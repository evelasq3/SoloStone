namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;

    /// Between the rules engine and the simulator. Read(game, viewer) copies only what the viewer's player can see: of the other
    /// player's hand, deck and secrets it reads counts and entity ids, never a card (card 0 stands there); the viewer's own deck is
    /// copied as a sorted list, so its order is not carried over. Read(game, -1) copies everything and is used only by the rules check.
    internal static class Bridge
    {
        internal const short Hidden = 0;
        internal static short Card(IEntity e) => Db.Of(e?.Card);
        internal static short Card(string id) => Db.Of(id);
        internal static int CountTurn(Controller c, CardType type) => c.CardsPlayedThisTurn.Count(q => q.Type == type);
        /// Notes on hand cards whose cost is lower only for this turn (enchantment card ids).
        internal static readonly HashSet<short> TurnCosts = new HashSet<short>();
        /// Extra reading for a card file: (game, controller, side) after everything else of that player is read. Public facts only, or `see`.
        internal static readonly List<Action<Game, Controller, Side, bool>> Extra = new List<Action<Game, Controller, Side, bool>>();

        /// The visible game, plus what a player remembers: how each of the opponent's cards came to its hand, and the cards of its
        /// starting deck that each side has shown. secrets: how many Secrets of the opponent the view has taken out.
        internal static Sim See(Game game, int seat, SeatMemory from, int secrets)
        {
            var players = new[] { game.Player1, game.Player2 };
            var op = players[1 - seat];
            var g = Read(game, seat, from);
            var history = game.HistoryFacts.Query;
            var y = g.p[1 - seat];
            CardFiles.PoolNeutralA.StartingList(g.p[seat], from.OwnList);
            CardFiles.HunterDh.Beasts(g.p[seat], from.OwnBeasts);
            g.p[seat].groups = Meta.GroupsOf(from.OwnList.Select(Db.Of).ToArray());
            for (int i = 0; i < y.nh && i < from.Drawn.Length; i++)
            {
                short card = i == from.Coin ? C.GAME_005 : from.Returned[i] ? Card(op.HandZone[i]) : Hidden;
                if (card != Hidden) { y.h[i].card = card; y.h[i].st = (ushort)(y.h[i].st | Held.PUB); }
            }
            for (; secrets > 0 && y.nx < Side.FxMax; secrets--) y.fx[y.nx++] = new Fx { code = Hidden, id = 70000 + secrets };
            // The spell that an enemy Treant of Bashana Runetotem still carries: of no use on the board, and not to be known if it was never cast.
            for (int i = 0; i < y.nb; i++) if (y.b[i].card == C.MEND_046t) y.b[i].d = 0;
            // Choices the enemy made in secret: a fixed guess here, a new one in every guessed world.
            foreach (var f in Library.Guess) f(g, seat, _ => 0);
            // Own minions that came from the deck without being played. (An enemy one may have been shuffled in; a player cannot tell.)
            for (int s = seat; s == seat; s++)
                foreach (var e in players[s].BoardZone.Where(m => !m.Card.Untouchable).Cast<IPlayable>()
                    .Concat(players[s].GraveyardZone.Where(e => e is Minion m && m.OrderOfPlay > 0)))
                    if (history.StartedInDeck(e.Id, players[s].Id) && !players[s].PlayHistory.Any(q => q.SourceId == e.Id))
                        g.p[s].See(Card(e));
            return g;
        }
        /// How a card came to its hand; null for an opening card. (A fair view's own LatestHandEntry refuses to say "never".)
        internal static HandEnteredFact Entry(HistoryQuery history, int id) => history.HandEntries().LastOrDefault(f => f.EntityId == id);
        internal static ulong Keys(IPlayable m)
        {
            ulong f = 0;
            void K(GameTag t, ulong k) { if (m[t] > 0) f |= k; }
            K(GameTag.TAUNT, Db.TAUNT);
            K(GameTag.DIVINE_SHIELD, Db.DIVINE);
            K(GameTag.STEALTH, Db.STEALTH);
            K(GameTag.CHARGE, Db.CHARGE);
            K(GameTag.WINDFURY, Db.WINDFURY);
            K(GameTag.LIFESTEAL, Db.LIFESTEAL);
            K(GameTag.POISONOUS, Db.POISON);
            K(GameTag.RUSH, Db.RUSH);
            K(GameTag.REBORN, Db.REBORN);
            K(GameTag.CANT_ATTACK, Db.CANTATTACK);
            K(GameTag.FREEZE, Db.FREEZES);
            if (m[GameTag.MEGA_WINDFURY] > 0 || m[GameTag.WINDFURY] == 3) f |= Db.MEGA;
            return f;
        }

        internal static Sim Read(Game g, int viewer, SeatMemory from = null)
        {
            Db.Init();
            var sim = new Sim { ordered = viewer < 0 };
            var players = new[] { g.Player1, g.Player2 };
            sim.turn = g.Turn;
            sim.cur = g.CurrentPlayer == g.Player1 ? 0 : 1;
            sim.first = g.FirstPlayer == g.Player1 ? 0 : 1;
            var history = g.HistoryFacts.Query;
            for (int s = 0; s < 2; s++)
            {
                var c = players[s];
                var x = sim.p[s];
                var hero = c.Hero;
                bool see = viewer < 0 || viewer == s;
                x.hp = hero.Health;
                x.maxHp = hero.BaseHealth;
                x.armor = hero.Armor;
                x.atkN = hero.NumAttacksThisTurn;
                x.cls = (byte)Math.Max(0, (int)c.HeroClass);
                x.groups = see ? (byte)((int)GenerationBans.Unlocked(c) | (CompositeLocationRules.Eligible(c) ? Side.TENCOSTS : 0))
                    : (byte)((HeraldRules.Count(c) > 0 ? 1 : 0) | (ImbueRules.Count(c) > 0 ? 2 : 0));
                if (hero.IsFrozen) x.fl |= Db.FROZEN;
                if (hero.IsImmune) x.fl |= Db.IMMUNE;
                if (hero.HasStealth) x.fl |= Db.STEALTH;
                if (hero[GameTag.DIVINE_SHIELD] > 0) x.fl |= Db.DIVINE;
                if (hero[GameTag.CANT_ATTACK] > 0) x.fl |= Db.CANTATTACK;
                if (hero[GameTag.LIFESTEAL] > 0) x.fl |= Db.LIFESTEAL;
                if (hero[GameTag.WINDFURY] > 0) x.fl |= Db.WINDFURY;
                if (hero[GameTag.CANNOT_ATTACK_HEROES] > 0) x.fl |= Db.NOHERO;
                x.crystals = c.BaseMana;
                x.cap = Math.Max(10, c[GameTag.MAXRESOURCES]);
                x.mana = Math.Max(0, c.RemainingMana);
                x.owed = c.OverloadOwed;
                x.locked = c.OverloadLocked;
                x.fatigue = hero.Fatigue;
                x.extraTurns = Math.Max(0, c.NumTurnsLeft - 1);
                x.power = Card(hero.HeroPower);
                x.powerUses = hero.HeroPower?.IsExhausted == true ? 1 : 0;
                x.powerOrder = hero.HeroPower?.OrderOfPlay ?? 0;
                if (c.SecondaryHeroPower is { } second) { x.power2 = Card(second); x.power2Uses = second.IsExhausted ? 1 : 0; }
                for (int k = 0; k < K.n; k++) x.k[k] = K.Read[k]?.Invoke(g, c) ?? 0;
                x.pd = Library.IsBlessing(x.power) ? x.k[K.Imbue] : 0;
                if (Db.D[x.power].Data is { } own) x.pd = own(hero.HeroPower);
                x.spellPower = Math.Max(0, hero.GetNativeGameTag(GameTag.SPELLPOWER)) + Math.Max(0, c.GetNativeGameTag(GameTag.SPELLPOWER));
                var weapon = hero.Weapon;
                if (weapon != null)
                {
                    x.wCard = Card(weapon);
                    x.wDur = (short)weapon.Durability;
                    x.wId = weapon.Id;
                    x.wOrder = weapon.OrderOfPlay;
                    x.wFl = Keys(weapon) & (Db.LIFESTEAL | Db.POISON | Db.WINDFURY | Db.MEGA | Db.IMMUNE | Db.NOHERO);
                    var d = Db.D[x.wCard];
                    x.wd = d.Data?.Invoke(weapon) ?? 0;
                    x.wd2 = d.Data2?.Invoke(weapon) ?? 0;
                    x.wFl |= d.Keys & Db.NOHERO;
                    if (weapon.IsImmune) x.wFl |= Db.IMMUNE;
                    foreach (var e in weapon.AppliedEnchantments
                        ?? Enumerable.Empty<Enchantment>()) if (Live(e, out var one)) if (x.w0.code == 0) x.w0 = one;
                        else if (x.w1.code == 0) x.w1 = one;
                }
                foreach (var slot in c.BoardZone.Slots)
                {
                    if (x.nb >= 7) break;
                    short card = Card(slot);
                    var d = Db.D[card];
                    var r = new Min { id = slot.Id, order = slot.OrderOfPlay, card = card };
                    if (slot is BoardObject place)
                    {
                        r.fl = Db.LOCATION;
                        r.hp = r.max = (short)place.Durability;
                        r.atkN = (byte)(place.IsExhausted ? place[GameTag.LOCATION_ACTION_COOLDOWN] > 0 ? 2 : 1 : 0);
                    }
                    else if (slot is Minion m)
                    {
                        r.fl = Keys(m) & ~Db.FREEZES | d.Keys & Db.FREEZES;
                        r.hp = (short)m.Health;
                        r.max = (short)m.BaseHealth;
                        r.atk = (short)m.AttackDamage;
                        r.atkN = (byte)Math.Min(9, m.NumAttacksThisTurn);
                        if (m.CantBeTargetedBySpells) r.fl |= Db.ELUSIVE;
                        if (m.IsImmune) r.fl |= Db.IMMUNE;
                        if (m.IsFrozen) r.fl |= Db.FROZEN;
                        if (m.IsSilenced) r.fl |= Db.SILENCED;
                        if (m.CantAttackHeroes) r.fl |= Db.NOHERO;
                        if (m.CantAttack) r.fl |= Db.CANTATTACK;
                                    else r.fl &= ~Db.CANTATTACK;
                        if (m.HasCharge) r.fl |= Db.CHARGE;
                        if (m.IsDormant)
                        {
                            r.fl |= Db.DORMANT;
                            int left = DormantRules.TurnsRemaining(m);
                            r.sleep = (byte)(Db.D[card].Dormant < 0 || left <= 0 || left > 200 ? 255 : left);
                        }
                        else if (m.Card.Untouchable) r.fl |= Db.UNTOUCHABLE;
                        if (m.ToBeDestroyed) r.fl |= Db.DEAD;
                        if (m.IsExhausted && m.NumAttacksThisTurn == 0 || m.AttackableByRush
                            || m[GameTag.NUM_TURNS_IN_PLAY] == 0) r.fl |= Db.SICK;
                        r.sp = (byte)Math.Max(0, m[GameTag.SPELLPOWER] - (m.IsSilenced ? 0 : d.SpellPower));
                        if (Library.Tiered(card)) r.d2 = HeraldRules.FactorToTier(Math.Max(1, m[HeraldRules.RealizedFactor]));
                        if (DarkGifts.GiftsOf(m).Count > 0) r.fl |= Db.GIFTED;
                        foreach (var e in m.AppliedEnchantments
                            ?? Enumerable.Empty<Enchantment>()) if (Live(e, out var one)) r.Gain(one.code, one.d, one.n);
                    }
                    if (d.Data != null) r.d = d.Data(slot);
                    if (d.Data2 != null) r.d2 = d.Data2(slot);
                    sim.orders = Math.Max(sim.orders, r.order);
                    x.b[x.nb++] = r;
                }
                foreach (var h in c.HandZone) x.h[x.nh++] = see ? Hand(h, c, history)
                    : new Held { id = 50000 + s * 200 + x.nh, card = Hidden, fix = -1, st = from.Drawn[x.nh - 1] ? Held.START : Held.NEW };
                if (see)
                {
                    foreach (var d in c.DeckZone) if (x.nd < Side.DeckMax)
                    {
                        x.d[x.nd] = Card(d) > 0 ? Hand(d, c, history)
                            : StandIn(g, x, d.Id, x.nd, from?.OwnTen);
                        x.nd++;
                    }
                }
                else
                {
                    x.nd = Math.Min(Side.DeckMax, c.DeckZone.Count);
                    for (int i = 0; i < x.nd; i++) x.d[i] = new Held { fix = -1, id = 60000 + s * 200 + i };
                }
                void Lasting(IPlayable z, int turns)
                {
                    if (x.nx >= Side.FxMax) return;
                    bool open = see || !z.Card.IsSecret;
                    short code = open ? Card(z) : Hidden;
                    var d = Db.D[code];
                    x.fx[x.nx++] = new Fx { code = code, id = z.Id, order = z.OrderOfPlay, turns = (short)turns, d = d.Data?.Invoke(z)
                            ?? 0, d2 = d.Data2?.Invoke(z) ?? 0 };
                }
                foreach (var z in c.SecretZone) if (!z.IsAura && z.Card[GameTag.QUEST] == 0 && z.Card[(GameTag)1725] == 0) Lasting(z,
                    ObjectiveRules.IsObjective(z) ? ObjectiveRules.Remaining(z) : Db.D[Card(z)].Turns);
                if (c.SecretZone.Quest != null) Lasting(c.SecretZone.Quest, 0);
                foreach (var z in c.SecretZone.ModernQuests) Lasting(z, 0);
                foreach (var z in c.SecretZone.Auras) Lasting(z, AuraSpellRules.Remaining(z));
                foreach (var e in (c.AppliedEnchantments ?? Enumerable.Empty<Enchantment>()).Concat(hero.AppliedEnchantments
                    ?? Enumerable.Empty<Enchantment>()))
                    if (Live(e, out var one) && x.nx < Side.FxMax) x.fx[x.nx++] = new Fx { code = one.code, id = e.Id,
                        order = e.OrderOfPlay, turns = (short)(e[(GameTag)32801] is var left && left > 0 ? left : Db.D[one.code].Turns),
                        d = one.d, d2 = one.n };
                // A Secret that was countered never showed its face.
                var stopped = new HashSet<int>(history.Counters().Select(q => q.SpellEntityId));
                foreach (var play in history.Plays())
                {
                    // Of an enemy card a player only sees that it was drawn, not whether it began in the deck.
                    if (play.ControllerId != c.Id) continue;
                    short card = play.DefinitionKnown ? Db.Of(Cards.FromAssetId(play.DbfId))
                        : Hidden;
                    if (card == 0 && play.DefinitionKnown) continue;
                    if (play.Turn < g.Turn) x.turnAt = x.nplay + 1;
                    bool veiled = !play.DefinitionKnown || Db.D[card].Secret
                        && (c.SecretZone.Any(z => z.Id == play.EntityId) || stopped.Contains(play.EntityId));
                    if (!veiled && (see ? play.OriginKnown && play.StartedInDeck : from.DrawnPlays.Contains(play.PlayId))) x.See(card);
                    if (x.nplay < Side.Hist) x.play[x.nplay++] = veiled && !see ? Hidden : card;
                }
                x.turnAt = Math.Min(x.turnAt, x.nplay);
                {
                    int last = 0;
                    foreach (var t in history.Events<TurnStartedFact>()) if (t.ControllerId == c.Id && t.Turn < g.Turn) last = t.Turn;
                    int n = 0;
                    foreach (var play in history.Plays()) if (play.ControllerId == c.Id && play.Turn < last) n++;
                    x.lastAt = Math.Min(n, x.nplay);
                    // On the enemy's turn the player's own latest turn is still the current one: StartTurn moves it on.
                    if (s != sim.cur)
                    {
                        x.turnAt = x.lastAt;
                        int earlier = 0;
                        foreach (var t in history.Events<TurnStartedFact>()) if (t.ControllerId == c.Id && t.Turn < last) earlier = t.Turn;
                        n = 0;
                        foreach (var play in history.Plays()) if (play.ControllerId == c.Id && play.Turn < earlier) n++;
                        x.lastAt = Math.Min(n, x.nplay);
                    }
                }
                foreach (var death in history.Deaths())
                {
                    if (death.ControllerId != c.Id || !death.DefinitionKnown || x.ndead >= Side.Hist) continue;
                    if (death.Turn < g.Turn) x.deadAt = x.ndead + 1;
                    x.deadTier[x.ndead] = (byte)HeraldRules.FactorToTier(Math.Max(1, death.HeraldFactor));
                    x.dead[x.ndead++] = Db.Of(Cards.FromAssetId(death.DbfId));
                }
                foreach (var f in Extra) f(g, c, x, see);
                // A choice made in secret: that there is one is seen, not which.
                if (!see)
                {
                    for (int i = 0; i < x.nb; i++) for (int k = 0; k < 4; k++)
                        if (Db.D[x.b[i].E(k).code].Secretive) x.b[i].E(k).d = 0;
                    for (int i = 0; i < x.nx; i++) if (Db.D[x.fx[i].code].Secretive) x.fx[i].d = x.fx[i].d2 = 0;
                }
            }
            // What auras give is taken out of the bodies again.
            sim.Refresh();
            for (int s = 0; s < 2; s++)
            {
                var c = players[s];
                var x = sim.p[s];
                var weapon = c.Hero.Weapon;
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    if (!(c.BoardZone.GetSlot(i) is Minion e)) continue;
                    m.hp = (short)e.Health;
                    m.max = (short)e.BaseHealth;
                    foreach (var one in g.OneTurnEffects)
                        if (one.entityId == m.id)
                            if (one.effect.Tag == GameTag.ATK)
                                m.tmp += (short)(one.effect.Operator == SabberStoneCore.Enchants.EffectOperator.SUB ? -one.effect.Value
                                    : one.effect.Value);
                            else { ulong k = KeyOf(one.effect.Tag); m.fl &= ~k; m.tfl |= k; }
                    m.fl &= ~(m.afl & ~Db.D[m.card].Keys);
                    m.atk = (short)(Math.Min(e.AttackDamage, Sim.Endless) - m.tmp - m.aAtk);
                }
                if (weapon != null)
                {
                    foreach (var one in g.OneTurnEffects) if (one.entityId == weapon.Id
                        && one.effect.Tag == GameTag.ATK) x.wTmp += (short)one.effect.Value;
                    if (weapon.AttackDamage > Sim.Endless)
                    {
                        x.wAtk = (short)(weapon.AppliedEnchantments?.FirstOrDefault(e =>
                            e.Card.Id == "END_012e")?[GameTag.TAG_SCRIPT_DATA_NUM_1] ?? Db.D[x.wCard].Atk);
                        x.wTmp = (short)(Sim.Endless - x.wAtk);
                    }
                    else x.wAtk = (short)(weapon.AttackDamage - x.wTmp - x.waAtk);
                }
                x.tmp = Math.Min(c.Hero.AttackDamage, s == sim.cur && weapon != null && weapon.AttackDamage > Sim.Endless ? Sim.Endless
                    : int.MaxValue) - x.aAtk;
                if (s == sim.cur && weapon != null) x.tmp -= x.wAtk + x.wTmp + x.waAtk;
                x.fl &= ~x.afl;
                foreach (var one in g.OneTurnEffects) if (one.entityId == c.Hero.Id && KeyOf(one.effect.Tag) is var k
                    && k != 0) { x.fl &= ~k; x.tfl |= k; }
            }
            sim.winner = g.State != State.COMPLETE ? -1 : g.Player1.PlayState == PlayState.WON ? 0 : g.Player2.PlayState == PlayState.WON
                ? 1 : 2;
            for (int s = 0; s < 2; s++)
            {
                var c = players[s];
                var x = sim.p[s];
                if (viewer >= 0 && viewer != s) continue;
                for (int i = 0; i < x.nh; i++) Price(sim, s, ref x.h[i], c.HandZone[i]);
                for (int i = 0; i < x.nd; i++)
                {
                    var e = c.DeckZone[i];
                    if (x.d[i].born == Unshown) x.d[i].born = 0;
                    else if (e.Cost != e.Card.Cost || x.d[i].d != 0) Price(sim, s, ref x.d[i], e);
                }
                if (viewer >= 0)
                {
                    for (int i = 0; i < x.nd; i++) x.d[i].id = 0;
                    Array.Sort(x.d, 0, x.nd, ByCard);
                    for (int i = 0; i < x.nd; i++) x.d[i].id = 60000 + s * 200 + i;
                }     // a list, not an order
                if (c.Choice != null && c.Choice.ChoiceType != ChoiceType.MULLIGAN)
                    foreach (int id in c.Choice.Choices)
                        if (sim.npick < Sim.MaxPick)
                        {
                            var e = g.IdEntityDic[id];
                            sim.Offer(Card(e), Real(e) ? id : 0, (c.Choice.Controller.Game.IdEntityDic.TryGetValue(c.Choice.SourceId,
                                out var asker) && asker.Card.Id == "EDR_102t") ? Gift(e) : (short)0);
                        }
            }
            return sim;
        }
        private static ulong KeyOf(GameTag t) => t switch { GameTag.IMMUNE => Db.IMMUNE, GameTag.LIFESTEAL => Db.LIFESTEAL,
            GameTag.WINDFURY => Db.WINDFURY, GameTag.STEALTH => Db.STEALTH, GameTag.TAUNT => Db.TAUNT, GameTag.RUSH => Db.RUSH,
            GameTag.CHARGE => Db.CHARGE, GameTag.POISONOUS => Db.POISON, GameTag.CANT_ATTACK => Db.CANTATTACK, _ => 0 };
        private static readonly Comparer<Held> ByCard = Comparer<Held>.Create((a, b) => a.card != b.card ? a.card.CompareTo(b.card)
            : a.st != b.st ? a.st.CompareTo(b.st) : a.atk != b.atk ? a.atk.CompareTo(b.atk) : a.hp != b.hp ? a.hp.CompareTo(b.hp)
            : a.mod != b.mod ? a.mod.CompareTo(b.mod) : a.fl != b.fl ? a.fl.CompareTo(b.fl) : a.d != b.d ? a.d.CompareTo(b.d)
            : a.d2.CompareTo(b.d2));
        private static bool Real(IPlayable e) => e.Zone?.Type == Zone.HAND || e.Zone?.Type == Zone.PLAY || e.Zone?.Type == Zone.DECK;
        private static short Gift(IPlayable e)
        {
            int id = e[GameTag.DARK_GIFT_ENTITY];
            return id > 0
                && e.Game.IdEntityDic.TryGetValue(id, out var gift) ? Card(gift) : (short)0;
        }
        /// Does this enchantment do something by itself that the simulator must keep?
        private static bool Live(Enchantment e, out Ench one)
        {
            one = default;
            short code = Card(e);
            if (code == 0 || !Db.D[code].Live || Db.D[code].ReadByCard) return false;
            var d = Db.D[code];
            one = new Ench { code = code, d = d.Data?.Invoke(e) ?? 0, n = (short)(d.Data2?.Invoke(e) ?? 0) };
            return true;
        }

        /// A card that waits somewhere outside hand and deck.
        internal static Held Item(IPlayable h, Controller c)
        {
            var r = Hand(h, c, c.Game.HistoryFacts.Query);
            r.mod = (sbyte)(h.Cost - h.Card.Cost);
            return r;
        }
        /// A card that an effect shuffled into the own deck without showing it: the view hides it. The first ten are taken for the
        /// copies that the player chose for Commander Beatrix, also when some of those are drawn. For the rest another card of the
        /// class stands in, by the turn and the count of such cards, never by the place in the deck, which is hidden too.
        private static Held StandIn(Game g, Side x, int id, int before, SabberStoneCore.Model.Card ten)
        {
            int nth = 0;
            for (int i = 0; i < before; i++) if (x.d[i].born == Unshown) nth++;
            var any = Meta.Of[x.cls] ?? Meta.Any;
            return new Held { id = id, card = ten != null && nth < 10 ? Db.Of(ten.Id)
                : any[(uint)(g.Turn * 31 + nth * 7) % (uint)any.Length],
                born = Unshown, fix = -1, st = Held.NEW };
        }
        private const int Unshown = -7;
        private static Held Hand(IPlayable h, Controller c, HistoryQuery history)
        {
            var r = new Held { id = h.Id, card = Card(h), fix = -1 };
            var d = Db.D[r.card];
            r.st = history.StartedInDeck(h.Id, c.Id)
                ? Held.START : Held.NEW;
            if (h is Minion m)
            {
                r.atk = (short)(m[GameTag.ATK] - d.Atk);
                r.hp = (short)(m[GameTag.HEALTH] - d.Hp);
                r.fl = Keys(m) & ~d.Keys & ~Db.FREEZES;
                if (m.CantBeTargetedBySpells && (d.Keys & Db.ELUSIVE) == 0) r.fl |= Db.ELUSIVE;
            }
            else if (h is Weapon w)
            {
                r.atk = (short)(w[GameTag.ATK] - d.Atk);
                r.hp = (short)(w[GameTag.DURABILITY] - d.Hp);
                r.fl = Keys(w) & ~d.Keys;
            }
            else if (h is Spell) r.fl = Keys(h) & ~d.Keys & (Db.LIFESTEAL | Db.POISON);
            if (TemporaryRules.IsTemporary(h) || h[GameTag.GHOSTLY] == 1) r.st |= Held.TEMP;
            if (h[GameTag.PREPARED] != 0) r.st |= Held.PREPARED;
            if (h[GameTag.PREPARING] != 0) r.st |= Held.PREPARING;
            if (h[GameTag.PREPARE] != 0 && !d.Prepare) r.st |= Held.CANPREPARE;
            if (d.Half1 > 0 && h.Zone?.Type == Zone.HAND) r.st |= Held.COMBINED;
            if (DarkGifts.GiftsOf(h).Count > 0) r.st |= Held.GIFTED;
            if (h is Playable q && d.Pay == 0 && CostRules.PaymentKind(q) == SabberStoneCore.Model.Costs.CostPaymentKind.Health)
                    r.st |= Held.PAYHP;
            foreach (var e in h.AppliedEnchantments ?? Enumerable.Empty<Enchantment>()) if (Live(e, out var one)) r.Gain(one.code, one.d,
                one.n);
            if (d.Data != null) r.d = d.Data(h);
            if (d.Data2 != null) r.d2 = d.Data2(h);
            return r;
        }
        private static void Price(Sim sim, int s, ref Held h, IPlayable e)
        {
            int cost = CostRules.EffectiveCost(e);
            h.mod = 0;
            h.tmod = 0;
            bool hand = e.Zone?.Type == Zone.HAND;
            int plain = sim.Cost(s, ref h, hand);
            if (plain == cost) return;
            for (int k = 1; k <= 25; k++) for (int sign = -1; sign <= 1; sign += 2)
            {
                h.mod = (sbyte)(k * sign);
                if (sim.Cost(s, ref h, hand) == cost) goto found;
            }
            h.mod = 0;
            h.fix = (sbyte)cost;
            return;
            found: foreach (var q in e.AppliedEnchantments
                ?? Enumerable.Empty<Enchantment>()) if (TurnCosts.Contains(Card(q))) { h.tmod = h.mod; h.mod = 0; return; }
        }

        /// The engine option that is this simulator action. ids: simulator id to engine id, where they differ.
        internal static PlayerTask Find(Sim sim, int a, List<PlayerTask> options, Dictionary<int, int> ids = null)
        {
            var me = sim.p[sim.cur];
            int type = Sim.TypeOf(a), src = Sim.SrcOf(a), sub = Sim.SubOf(a);
            int target = sim.Unpack(Sim.TargetOf(a));
            int Id(int i) => ids != null && ids.TryGetValue(i, out int e) ? e : i;
            int aim = target > 0 ? Id(target) : target;
            bool Aimed(PlayerTask o) => target == 0 ? o.ActionTarget == null : target > 0 ? o.ActionTarget != null
                && o.ActionTarget.Id == aim : o.Target is Hero h && (h.Controller == h.Game.Player1 ? 0 : 1) == -1 - target;
            PlayerTask best = null;
            foreach (var o in options)
                switch (type)
                {
                    case Sim.END: if (o.PlayerTaskType == PlayerTaskType.END_TURN) return o; break;
                    case Sim.POWER: if (o is HeroPowerTask p && Aimed(o)
                        && Db.Of(p.Source?.Card ?? p.Controller.Hero.HeroPower.Card) == (src == 1 ? me.power2 : me.power)) return o; break;
                    case Sim.ATTACK: if (src == Sim.HERO ? o.PlayerTaskType == PlayerTaskType.HERO_ATTACK && Aimed(o)
                        : o.PlayerTaskType == PlayerTaskType.MINION_ATTACK && o.Source.Id == Id(me.b[src].id) && Aimed(o)) return o; break;
                    case Sim.PLAY: if (o is PlayCardTask play && o.Source.Id == Id(me.h[src].id) && Aimed(o)
                        && Math.Max(0, o.ChooseOne) == sub)
                    {
                        byte t = Db.D[me.h[src].card].Type;
                        if (t != Def.MINION && t != Def.LOCATION || play.ZonePosition == Sim.PosOf(a)) return o;
                        best = o;
                    } break;
                    case Sim.TRADE: if (o is TradeCardTask && o.Source.Id == Id(me.h[src].id)) return o; break;
                    case Sim.PREPARE: if (o is PrepareCardTask && o.Source.Id == Id(me.h[src].id)) return o; break;
                    case Sim.USE: if (!(o is PlayCardTask) && o.PlayerTaskType != PlayerTaskType.MINION_ATTACK && o.HasSource
                        && o.Source.Id == Id(me.b[src].id) && Aimed(o) && Math.Max(0, o.ChooseOne) == sub) return o; break;
                    case Sim.PICK: if (o is ChooseTask c && c.Choices.Count == 1)
                    {
                        var e = o.Game.IdEntityDic[c.Choices[0]];
                        if (Card(e) == sim.pick[src] && (sim.pickGift[src] == 0 || Gift(e) == sim.pickGift[src])
                            && (sim.pickId[src] == 0 || !Real(e) || Id(sim.pickId[src]) == e.Id)) return o;
                    } break;
                }
            if (best == null && Sim.TypeOf(a) == Sim.PICK) foreach (var o in options) if (o is ChooseTask c && c.Choices.Count == 1
                && o.Game.IdEntityDic[c.Choices[0]] is var e && e.Zone?.Type == Zone.DECK
                && Card(e) == sim.pick[Sim.SrcOf(a)]) return o;   // another copy in the deck
            return best;
        }

        /// Differences that matter to play; null when the two positions agree.
        internal static string Diff(Sim a, Sim b)
        {
            var text = new StringBuilder();
            void Is(string what, object x, object y)
            {
                if (!Equals(x, y)) text.Append(what).Append(' ')
                    .Append(x).Append(" vs ").Append(y).Append("; ");
            }
            Is("winner", a.winner, b.winner);
            if (a.winner >= 0 || b.winner >= 0) return text.Length == 0 ? null : text.ToString();
            Is("cur", a.cur, b.cur);
            Is("turn", a.turn, b.turn);
            string Offers(Sim q) => string.Join(",", Enumerable.Range(0, q.npick)
                .Select(i => Name(q.pick[i]) + (q.pickGift[i] > 0 ? "+" + Name(q.pickGift[i]) : ""))
                .OrderBy(n => n, StringComparer.Ordinal));
            Is("pick", Offers(a), Offers(b));
            bool mid = a.npick > 0;
            for (int s = 0; s < 2; s++)
            {
                var x = a.p[s];
                var y = b.p[s];
                string w = "p" + s + ".";
                bool own = s == a.cur;
                const ulong heroKeys = Db.FROZEN
                    | Db.IMMUNE | Db.STEALTH | Db.DIVINE | Db.CANTATTACK | Db.LIFESTEAL | Db.WINDFURY | Db.NOHERO;
                Is(w + "hp", x.hp, y.hp);
                Is(w + "maxhp", x.maxHp, y.maxHp);
                Is(w + "armor", x.armor, y.armor);
                Is(w + "crystals", x.crystals, y.crystals);
                Is(w + "cap", x.cap, y.cap);
                Is(w + "mana", own ? x.mana : 0, own ? y.mana : 0);
                Is(w + "owed", x.owed, y.owed);
                Is(w + "locked", own ? x.locked : 0, own ? y.locked : 0);
                Is(w + "fatigue", x.fatigue, y.fatigue);
                Is(w + "class", x.cls, y.cls);
                Is(w + "keys", Words((x.fl | x.tfl | x.afl) & heroKeys), Words((y.fl | y.tfl | y.afl) & heroKeys));
                Is(w + "atk", a.HeroAtk(s), b.HeroAtk(s));
                Is(w + "atkN", x.atkN, y.atkN);
                Is(w + "power", Name(x.power), Name(y.power));
                Is(w + "powerUsed", own && x.powerUses > 0, own && y.powerUses > 0);
                Is(w + "pd", x.pd, y.pd);
                Is(w + "power2", Name(x.power2), Name(y.power2));
                Is(w + "extraTurns", x.extraTurns, y.extraTurns);
                string Blade(Side q, Sim z) => q.wCard <= 0 ? "" : Name(q.wCard) + " " + (q.wAtk + q.wTmp + q.waAtk) + "/" + q.wDur + " "
                    + Words((q.wFl | q.wtFl) & (Db.LIFESTEAL | Db.POISON | Db.WINDFURY | Db.IMMUNE))
                    + (Db.D[q.wCard].Data != null ? " d" + q.wd : "") + (Db.D[q.wCard].Data2 != null ? "/" + q.wd2 : "") + One(q.w0)
                    + One(q.w1);
                Is(w + "weapon", Blade(x, a), Blade(y, b));
                for (int k = 0; k < K.n; k++) if (K.Read[k] != null) Is(w + K.Name[k], x.k[k], y.k[k]);
                Is(w + "plays", x.nplay, y.nplay);
                if (!mid) Is(w + "dead",
                    string.Join(",", x.dead.Take(x.ndead).Skip(x.ndead - 6).Select(q => Name(q)).OrderBy(n => n, StringComparer.Ordinal)),
                    string.Join(",", y.dead.Take(y.ndead).Skip(y.ndead - 6).Select(q => Name(q)).OrderBy(n => n, StringComparer.Ordinal)));
                string Lasting(Side q) => string.Join(",", q.fx.Take(q.nx)
                    .Select(f => Name(f.code) + (Db.D[f.code].Clock > 0 ? " t" + f.turns : "")
                    + (Db.D[f.code].Data != null ? " d" + f.d : "") + (Db.D[f.code].Data2 != null ? "/" + f.d2 : ""))
                    .OrderBy(n => n, StringComparer.Ordinal));
                Is(w + "lasting", Lasting(x), Lasting(y));
                if (x.nd != y.nd) Is(w + "deck size", x.nd, y.nd);
                    else
                    {
                        var la = x.d.Take(x.nd).Select(h => Text(a, s, h, false)).ToList();
                        foreach (var h in y.d.Take(y.nd)) la.Remove(Text(b, s, h, false));
                        if (la.Count > 0)
                        {
                            var lb = y.d.Take(y.nd).Select(h => Text(b, s, h, false)).ToList();
                            foreach (var h in x.d.Take(x.nd)) lb.Remove(Text(a, s, h, false));
                            Is(w + "deck", string.Join(",", la), string.Join(",", lb));
                        }
                    }
                {
                    var la = x.h.Take(x.nh).Select(h => Text(a, s, h)).ToList();
                    var lb = y.h.Take(y.nh).Select(h => Text(b, s, h)).ToList();
                    foreach (var one in la.ToArray()) if (lb.Remove(one)) la.Remove(one);
                    if (la.Count + lb.Count > 0) Is(w + "hand", string.Join(",", la), string.Join(",", lb));
                }
                Is(w + "board", Row(a, s), Row(b, s));
                string Aside(Sim q) => string.Join(",", Enumerable.Range(0, q.p[s].nbag).Select(i => Text(q, s, q.p[s].bag[i], false))
                    .OrderBy(n => n, StringComparer.Ordinal));
                Is(w + "aside", Aside(a), Aside(b));
            }
            return text.Length == 0 ? null : text.ToString();
        }
        private static string One(in Ench e) => e.code == 0 ? "" : " <" + Db.D[e.code].Id + (Db.D[e.code].Data != null ? " " + e.d : "")
            + (Db.D[e.code].Data2 != null ? "/" + e.n : "") + ">";
        private static readonly (ulong, string)[] words = { (Db.TAUNT, "taunt"), (Db.DIVINE, "shield"), (Db.STEALTH, "stealth"),
            (Db.CHARGE, "charge"), (Db.WINDFURY, "windfury"), (Db.LIFESTEAL, "lifesteal"), (Db.POISON, "poison"), (Db.ELUSIVE, "elusive"),
            (Db.RUSH, "rush"), (Db.REBORN, "reborn"), (Db.IMMUNE, "immune"), (Db.FROZEN, "frozen"), (Db.SILENCED, "silenced"),
            (Db.CANTATTACK, "cantattack"), (Db.NOHERO, "nohero"), (Db.MEGA, "mega"), (Db.UNTOUCHABLE, "untouchable") };
        internal static string Words(ulong f) => string.Join("+", words.Where(w => (f & w.Item1) != 0).Select(w => w.Item2));
        internal static string Text(Sim q, int s, Held h, bool hand = true)
        {
            var d = Db.D[h.card];
            return Name(h.card) + "("
                + q.Cost(s, ref h, hand) + (h.atk != 0 || h.hp != 0 ? " +" + h.atk + "/" + h.hp : "") + (h.fl != 0 ? " " + Words(h.fl) : "")
                + (h.Is(Held.TEMP) ? " temp" : "") + (h.Is(Held.PREPARED) ? " prepared" : "") + (h.Is(Held.GIFTED) ? " gift" : "")
                + (h.Is(Held.PAYHP) ? " health" : "") + (d.Data != null ? " d" + h.d : "") + (d.Data2 != null ? "/" + h.d2 : "") + One(h.e0)
                + One(h.e1) + One(h.e2) + ")";
        }
        internal static string Row(Sim q, int s)
        {
            var l = new List<string>();
            var x = q.p[s];
            for (int i = 0; i < x.nb; i++)
            {
                var m = x.b[i];
                var d = Db.D[m.card];
                string data = (d.Data != null ? " d" + m.d : "")
                    + (d.Data2 != null ? "/" + m.d2 : "") + (Library.Tiered(m.card) ? " tier" + m.d2 : "");
                if (!m.Minion)
                {
                    l.Add(Name(m.card) + " " + m.hp + (m.atkN > 0 ? " waits" : "") + data);
                    continue;
                }
                if ((m.fl & Db.DORMANT) != 0) { l.Add(Name(m.card) + " asleep " + m.sleep + data); continue; }
                l.Add(Name(m.card) + " " + m.Attack + "/" + m.hp + "/" + m.max + (m.tmp != 0 ? " t" + m.tmp : "") + " "
                    + Words((m.fl | m.tfl | m.afl) & ~(Db.CHARGE | Db.RUSH))
                    + (s == q.cur && q.CanAttack(s, i) ? q.MinionsOnly(m) ? "!m" : "!" : "") + (m.sp > 0 ? " sp" + m.sp : "") + data
                    + One(m.e0) + One(m.e1) + One(m.e2) + One(m.e3));
            }
            return string.Join(" | ", l);
        }
        internal static string Name(int card) => card <= 0 ? "?" : Db.D[card].Name
            + (!Db.D[card].Collectible ? "[" + Db.D[card].Id + "]" : "");
        internal static string Text(Sim s, int a)
        {
            if (Sim.TypeOf(a) == Sim.END) return "end turn";
            var me = s.p[s.cur];
            int src = Sim.SrcOf(a), t = Sim.TargetOf(a);
            string to = t == Sim.NONE ? "" : " -> " + (t >> 3 == s.cur ? "own " : "enemy ")
                + ((t & 7) == Sim.HERO ? "hero" : Name(s.p[t >> 3].b[t & 7].card)), pick = Sim.SubOf(a) > 0 ? " #" + Sim.SubOf(a) : "";
            switch (Sim.TypeOf(a))
            {
                case Sim.PLAY: return "play " + Name(me.h[src].card) + pick + to
                    + (Db.D[me.h[src].card].Type == Def.MINION ? " @" + Sim.PosOf(a) : "");
                case Sim.ATTACK: return "attack "
                    + (src == Sim.HERO ? "hero" : Name(me.b[src].card)) + to;
                case Sim.POWER: return "power "
                    + Name(src == 1 ? me.power2 : me.power) + to;
                case Sim.USE: return "use " + Name(me.b[src].card) + pick + to;
                case Sim.TRADE: return "trade " + Name(me.h[src].card);
                case Sim.PREPARE: return "prepare " + Name(me.h[src].card);
                default: return "pick for " + Name(s.pend.card) + ": "
                    + Name(s.pick[src]);
            }
        }
    }
}
