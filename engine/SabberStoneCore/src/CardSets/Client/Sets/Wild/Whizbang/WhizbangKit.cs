using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Whizbang's Workshop + Dr. Boom's Incredible Inventions (set 1897) native card modules.
    /// TOY_330 (Zilliax Deluxe 3000) and TOY_700 (Splendiferous Whizbang) are intentionally excluded
    /// (special deckbuilder UI).
    /// </summary>
    internal static class WhizbangModules
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            PayloadRules.RegisterEntityReferenceCard("TOY_504t", 23);
            PayloadRules.RegisterEntityReferenceCard("TOY_822e", 19);
            WhizbangNeutralCards.Apply(register);
            WhizbangDkDhCards.Apply(register);
            WhizbangDruidHunterCards.Apply(register);
            WhizbangMagePaladinCards.Apply(register);
            WhizbangPriestRogueCards.Apply(register);
            WhizbangShamanWarlockWarriorCards.Apply(register);
        }
    }

    internal static class WhizbangKit
    {
        internal const int FrostSchool = 3;
        internal const int ShadowSchool = 6;
        internal const int HolySchool = 5;

        internal static void R(Action<int, string, Action<Card>> register, int dbfId, string id, Action<Card> configure = null) =>
            register(dbfId, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });

        internal static void Power(Card card, ISimpleTask task) =>
            card.Power = new Power { PowerTask = task };

        internal static void Power(Card card, Action<Game, Controller, IEntity, IPlayable, TaskStack> action) =>
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => action(g, c, s, t, k)) };

        internal static void Death(Card card, ISimpleTask task) =>
            card.Power = new Power { DeathrattleTask = task };

        internal static void Death(Card card, Action<Game, Controller, IEntity, IPlayable, TaskStack> action) =>
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => action(g, c, s, t, k)) };

        internal static void Enchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) };

        internal static void OneTurnEnchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) { IsOneTurnEffect = true } };

        internal static void Buff(Game g, IEntity source, IEntity target, string enchantmentId, int tag1 = 0, int tag2 = 0)
        {
            if (target == null) return;
            var card = Cards.FromId(enchantmentId);
            if (card != null) Generic.AddEnchantmentBlock(g, card, source as IPlayable, target, tag1, tag2);
        }

        internal static void Target(Card card, bool minion = true, bool friendly = false, bool enemy = false,
            bool optional = false, Race? race = null, bool divineShield = false)
        {
            var req = new Dictionary<PlayReq, int>
            {
                [optional ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY] = 0
            };
            if (minion) req[PlayReq.REQ_MINION_TARGET] = 0;
            if (friendly) req[PlayReq.REQ_FRIENDLY_TARGET] = 0;
            if (enemy) req[PlayReq.REQ_ENEMY_TARGET] = 0;
            if (race.HasValue) req[PlayReq.REQ_TARGET_WITH_RACE] = (int)race.Value;
            card.SetPlayRequirements(req);
            if (divineShield) card.SourceTargetingPredicate = (_, ch) => ch is Minion m && m.HasDivineShield;
        }

        internal static bool WasPlayedFromHandEdge(IPlayable played)
        {
            var play = played?.Game?.HistoryFacts.Query.LatestPlay(played.Id);
            return play != null && play.HandPosition >= 0
                && (play.HandPosition == 0 || play.HandPosition == play.HandCount - 1);
        }

        internal static bool Alive(Minion m) =>
            m != null && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable && m.Zone == m.Controller.BoardZone;

        internal static bool IsFrostSpell(IPlayable p) => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == FrostSchool;
        internal static bool IsHolySpell(IPlayable p) => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == HolySchool;
        internal static bool IsShadowSpell(IPlayable p) => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == ShadowSchool;

        internal static bool IsUndeadCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.UNDEAD);
        internal static bool IsDemonCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.DEMON);
        internal static bool IsBeastCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.BEAST);
        internal static bool IsDragonCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.DRAGON);
        internal static bool IsPirateCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.PIRATE);
        internal static bool IsMechCard(IPlayable p) => p is Minion && p.Card.IsRace(Race.MECHANICAL);

        internal static bool IsTreant(Minion m) =>
            m != null && (m.Card.Name == "Treant" || m.Card.Id == "MIS_301t" || m.Card.Id.EndsWith("Treant", StringComparison.OrdinalIgnoreCase));

        internal static bool NoMinionsInDeck(Controller c) =>
            !c.DeckZone.Any(p => p is Minion);

        internal static bool HasSpellDamage(Controller c) => c.CurrentSpellPower > 0;

        internal static T Pick<T>(Game g, IEnumerable<T> items) where T : class
        {
            var arr = items as T[] ?? items.ToArray();
            if (arr.Length == 0) return null;
            if (arr.Length > 1) g.OnRandomHappened(true);
            return arr[g.Random.Next(arr.Length)];
        }

        internal static T[] Sample<T>(Game g, IEnumerable<T> items, int count)
        {
            var pool = items.ToList();
            var result = new List<T>(Math.Min(count, pool.Count));
            while (result.Count < count && pool.Count > 0)
            {
                if (pool.Count > 1) g.OnRandomHappened(true);
                int idx = g.Random.Next(pool.Count);
                result.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return result.ToArray();
        }

        internal static Card[] DistinctOffers(Game g, IEnumerable<Card> pool, int count = 3)
        {
            var distinct = pool.Where(x => x != null && x.Implemented)
                .GroupBy(x => x.Identity)
                .Select(grp => grp.First())
                .ToList();
            return Sample(g, distinct, count);
        }

        internal static IEnumerable<Card> ClassOrNeutralPool(Game g, Controller c, IEntity source, PoolDestination dest, Func<Card, bool> predicate)
        {
            var pool = Cards.RandomPool(g, dest, source, c).All;
            return pool.Where(x => x.Implemented
                && (x.Class == CardClass.NEUTRAL || CardClassRules.IsAllowedInDeck(x, c.HeroClass))
                && predicate(x));
        }

        internal static IEnumerable<Card> AnyClassPool(Game g, Controller c, IEntity source, PoolDestination dest, Func<Card, bool> predicate)
        {
            var pool = Cards.RandomPool(g, dest, source, c).All;
            return pool.Where(x => x.Implemented && predicate(x));
        }

        internal static IEnumerable<Card> OtherClassPool(Game g, Controller c, IEntity source, PoolDestination dest, Func<Card, bool> predicate)
        {
            var pool = Cards.RandomPool(g, dest, source, c).All;
            return pool.Where(x => x.Implemented
                && x.Class != CardClass.NEUTRAL
                && !CardClassRules.IsAllowedInDeck(x, c.HeroClass)
                && predicate(x));
        }

        internal static IEnumerable<Card> PastCards(Game g, Controller c, Func<Card, bool> predicate)
        {
            var past = g.OfflinePools?.Past?.Select(e => Cards.FromAssetId(e.DbfId)).Where(x => x != null && x.Implemented).ToArray();
            if (past != null && past.Length > 0)
            {
                var matched = past.Where(predicate).ToArray();
                if (Loader.CampaignFormats.Past != null)
                    return matched.Where(x => !GenerationBans.Banned(x, GenerationBans.Unlocked(c))).ToArray();
                if (matched.Length > 0) return matched;
            }
            return Cards.All.Where(x => x != null && x.Implemented && x.Collectible && predicate(x));
        }

        internal static IPlayable GiveCard(Controller c, IEntity source, Card card)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var created = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            return Generic.AddHandPhase(c, created) ? created : null;
        }

        internal static IPlayable GiveTempCard(Controller c, IEntity source, Card card)
        {
            var got = GiveCard(c, source, card);
            if (got != null && got.Zone == c.HandZone) TemporaryRules.Make(got);
            return got;
        }

        internal static Minion SummonCard(Game g, Controller c, Card card, IEntity source)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            if (!(entity is Minion m)) return null;
            Generic.SummonBlock(g, m, -1, source);
            return m.Zone == c.BoardZone ? m : null;
        }

        internal static IPlayable DrawWhere(Game g, Controller c, Func<IPlayable, bool> predicate)
        {
            var match = Pick(g, c.DeckZone.Where(predicate));
            return match == null ? null : Generic.Draw(c, match);
        }

        internal static ICharacter[] AttackableEnemies(Controller c)
        {
            var list = new List<ICharacter>();
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (Alive(m)) list.Add(m);
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed)
                list.Add(c.Opponent.Hero);
            return list.ToArray();
        }

        internal static void DamageRandomEnemy(Game g, Controller c, IEntity source, int damage, bool spellDamage = false)
        {
            var enemies = AttackableEnemies(c);
            var target = Pick(g, enemies);
            if (target == null) return;
            int amount = spellDamage && source is IPlayable sp ? SpellDamageRules.Amount(sp, damage) : damage;
            target.TakeDamage(source as IPlayable, amount);
        }

        internal static void ShuffleNew(Controller c, IEntity source, Card card, string enchantmentId = null)
        {
            if (card == null || c.DeckZone.IsFull) return;
            var created = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            if (enchantmentId != null) Buff(c.Game, source, created, enchantmentId);
            Generic.ShuffleIntoDeck(c, source, created);
        }

        internal static void TriggerMinionDeathrattle(Game g, Controller c, Minion target)
        {
            if (target == null || target.IsSilenced) return;
            int repeats = DeathrattleRules.Repeats(c, target);
            for (int i = 0; i < repeats; i++)
                target.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
            if (target.AppliedEnchantments != null)
            {
                foreach (var e in target.AppliedEnchantments.ToArray())
                {
                    if (e.Power?.DeathrattleTask == null) continue;
                    var task = e.Power.DeathrattleTask;
                    int grantedRepeats = DeathrattleRules.Repeats(c, target, granted: true);
                    for (int i = 0; i < grantedRepeats; i++)
                        g.TaskQueue.Enqueue(in task, target.Controller, target, e, triggerKeyword: (int)GameTag.DEATHRATTLE);
                }
            }
        }

        internal static void TriggerCardDeathrattle(Game g, Controller c, IEntity source, Card deathrattleCard)
        {
            if (deathrattleCard?.Power?.DeathrattleTask == null) return;
            var proxy = Entity.FromCard(c, deathrattleCard, new EntityData { [GameTag.CREATOR] = source?.Id ?? 0 }, c.SetasideZone);
            int repeats = DeathrattleRules.Repeats(c, proxy);
            for (int i = 0; i < repeats; i++)
                proxy.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
        }

        internal static IPlayable ClaimChosenToHand(Controller c, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return null;
            Generic.RemoveFromZone(c, chosen);
            return Generic.AddHandPhase(c, chosen) ? chosen : null;
        }

        internal static Minion ClaimChosenToBoard(Game g, Controller c, IEntity source, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault() as Minion;
            if (chosen == null) return null;
            Generic.RemoveFromZone(c, chosen);
            if (c.BoardZone.IsFull)
            {
                c.GraveyardZone.Add(chosen);
                return null;
            }
            Generic.SummonBlock(g, chosen, -1, source);
            return chosen.Zone == c.BoardZone ? chosen : null;
        }

        internal static int PlayedCardCost(IPlayable card)
        {
            if (card == null) return 0;
            var play = card.Game.HistoryFacts.Query.LatestPlay(card.Id);
            if (play != null) return play.PaidCost;
            if (card.NativeTags.TryGetValue(GameTag.TAG_LAST_KNOWN_COST_IN_HAND, out int lastKnown)) return lastKnown;
            return card.Cost;
        }

        internal static int CountHolySpellsCast(Game g, Controller c, bool thisTurnOnly)
        {
            var query = thisTurnOnly ? g.HistoryFacts.Query.Casts(g.HistoryFacts.Query.ThisTurn) : g.HistoryFacts.Query.Casts();
            return query.Count(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool == HolySchool);
        }

        internal static int CountOtherDragonsPlayed(Game g, Controller c, int excludeId) =>
            g.HistoryFacts.Query.Plays().Count(f => f.ControllerId == c.Id && f.EntityId != excludeId
                && f.DefinitionKnown && f.Definition.ReadDefinition().Type == CardType.MINION
                && f.Definition.ReadDefinition().IsRace(Race.DRAGON));

        internal static void SwapMinionStats(Game g, IEntity source, Minion a, Minion b, string enchantmentId, bool swapAtk, bool swapHp)
        {
            if (a == null || b == null || a.Id == b.Id) return;
            int aAtk = a.AttackDamage, aHp = a.Health;
            int bAtk = b.AttackDamage, bHp = b.Health;
            if (swapAtk && swapHp)
            {
                Buff(g, source, a, enchantmentId, bAtk, bHp);
                Buff(g, source, b, enchantmentId, aAtk, aHp);
            }
            else if (swapAtk)
            {
                Buff(g, source, a, enchantmentId, bAtk, 0);
                Buff(g, source, b, enchantmentId, aAtk, 0);
            }
            else if (swapHp)
            {
                Buff(g, source, a, enchantmentId, bHp, 0);
                Buff(g, source, b, enchantmentId, aHp, 0);
            }
        }

        internal static IEnumerable<Card> AllMiniCards() =>
            MiniaturizeRules.AllLinks.Values.SelectMany(v => v)
                .Select(Cards.FromId)
                .Where(c => c != null && c.Implemented && c[MiniaturizeRules.MiniTag] > 0);
    }
}
