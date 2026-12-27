using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Paradise
{
    /// <summary>
    /// Perils in Paradise + The Traveling Travel Agency (ISLAND_VACATION, Set 1905) Wild card modules.
    /// Registered via WildModules so they never enter StandardSets or legacy random pools.
    /// The 13 Tourists' off-class deckbuilding UI is excluded; VAC_437 and VAC_501 implement their in-game card effects.
    /// </summary>
    internal delegate void RegisterCard(int dbfId, string id, Action<Card> configure = null);

    internal static class ParadiseModules
    {
        internal const int SandwichPayloadKey = 109195; // VAC_525t2 Minion Sandwich
        internal const int SuitcasePayloadKey = 106716; // VAC_935t Carry-On Suitcase
        internal const int SancAzelPayloadKey = 106450; // VAC_923t Sanc'Azel Location
        internal const int CubiclePayloadKey = 110858;  // WORK_042 Carnivorous Cubicle

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            ParadiseNeutralA.Apply(Register);
            ParadiseNeutralB.Apply(Register);
            ParadiseDkDhCards.Apply(Register);
            ParadiseDruidHunterCards.Apply(Register);
            ParadiseMagePaladinCards.Apply(Register);
            ParadisePriestRogueCards.Apply(Register);
            ParadiseShamanWarlockWarriorCards.Apply(Register);

            LocationRules.OnLocationUsed = OnLocationUsed;
            WildEffectHooks.OnAuraUpdate = OnAuraUpdate;
        }

        private static void OnLocationUsed(Controller controller, BoardObject location)
        {
            if (controller == null) return;
            foreach (var m in controller.BoardZone.Interactable.Where(m => !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed && m.Card.Id == "VAC_956").ToArray())
                new ArmorTask(3).Process(controller.Game, controller, m, null);
        }

        private static void OnAuraUpdate(Game game)
        {
            if (game == null || game.State == State.COMPLETE) return;
            UpdateFortunes(game);
            CombineBreadInHand(game.Player1);
            CombineBreadInHand(game.Player2);
            foreach (var c in new[] { game.Player1, game.Player2 })
                if (c?.BoardZone != null)
                    foreach (var m in c.BoardZone.Interactable)
                        if (m.Card.Id == "VAC_328" && !m.IsSilenced && !m.IsFrozen) m.IsFrozen = true;
        }

        private static readonly GameTag[] FortuneScriptTags =
        {
            GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2,
            GameTag.TAG_SCRIPT_DATA_NUM_6, (GameTag)2889
        };

        internal static void CopyDeckScriptState(IPlayable from, IPlayable to)
        {
            if (from == null || to == null) return;
            foreach (var tag in FortuneScriptTags)
                if (from.NativeTags.ContainsKey(tag) || from[tag] != 0)
                    to[tag] = from[tag];
        }

        internal static int FortuneSignature(IPlayable entity)
        {
            if (entity == null) return 0;
            unchecked
            {
                int h = 17;
                h = h * 31 + entity.Card.AssetId;
                h = h * 31 + entity.Cost;
                h = h * 31 + (entity.AppliedEnchantments?.Count ?? 0);
                foreach (var tag in FortuneScriptTags)
                    h = h * 31 + entity[tag];
                if (entity is Minion m)
                {
                    h = h * 31 + m.AttackDamage;
                    h = h * 31 + m.Health;
                }
                else if (entity is Weapon w)
                {
                    h = h * 31 + w.AttackDamage;
                    h = h * 31 + w.Durability;
                }
                return h == 0 ? 1 : h;
            }
        }

        internal static void MarkFortune(Game game, IPlayable creator, IPlayable fortune, IPlayable topEntity)
        {
            var marker = Cards.FromId("VAC_420e1");
            Generic.AddEnchantmentBlock(game, marker, creator ?? fortune, fortune);
            var actor = fortune.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "VAC_420e1");
            if (actor != null)
            {
                actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = topEntity?.Id ?? 0;
                actor[GameTag.TAG_SCRIPT_DATA_NUM_2] = FortuneSignature(topEntity);
            }
        }

        /// <summary>
        /// Narain Soothfancy (VAC_420): Fortunes dynamically transform into copies of the top card of their owner's deck
        /// (preserving deck buffs/discounts/script values/payloads, or blank VAC_420t when empty) whenever the top card or its state changes.
        /// </summary>
        internal static void UpdateFortunes(Game game)
        {
            var blank = Cards.FromId("VAC_420t");
            foreach (var c in new[] { game.Player1, game.Player2 })
            {
                if (c?.HandZone == null) continue;
                var topEntity = c.DeckZone.Count > 0 ? c.DeckZone.TopCard : null;
                int topId = topEntity?.Id ?? 0;
                int sig = FortuneSignature(topEntity);
                foreach (var p in c.HandZone.ToArray())
                {
                    var actor = p.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "VAC_420e1");
                    if (actor == null) continue;
                    if (actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == topId && actor[GameTag.TAG_SCRIPT_DATA_NUM_2] == sig) continue;
                    int slot = p.ZonePosition;
                    using (c.HandZone.BeginCardStateMutation())
                    {
                        c.HandZone.Remove(p);
                        c.SetasideZone.Add(p);
                        IPlayable replacement = topEntity != null
                            ? Generic.Copy(c, p, topEntity, Zone.INVALID)
                            : Entity.FromCard(c, blank, new EntityData
                            {
                                [GameTag.CREATOR] = p.Id,
                                [GameTag.DISPLAYED_CREATOR] = p.Id
                            });
                        if (replacement != null)
                        {
                            CopyDeckScriptState(topEntity, replacement);
                            if (Generic.AddHandPhaseAt(c, replacement, Math.Min(slot, c.HandZone.Count)))
                                MarkFortune(game, p, replacement, topEntity);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The Ryecleaver (VAC_525): Whenever 2 Slices of Bread (VAC_525t1) are in hand, removes both Slices and all
        /// minions positioned strictly between them in hand order, stuffing those actual minion entities (in order) into a
        /// 2-Cost Minion Sandwich (VAC_525t2) stored via PayloadRules in SetasideZone.
        /// </summary>
        internal static void CombineBreadInHand(Controller c, IEntity source = null)
        {
            if (c?.HandZone == null) return;
            while (true)
            {
                var hand = c.HandZone.ToList();
                int first = -1, second = -1;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i].Card.Id == "VAC_525t1")
                    {
                        if (first < 0) first = i;
                        else { second = i; break; }
                    }
                }
                if (first < 0 || second < 0) return;

                var slice1 = hand[first];
                var slice2 = hand[second];
                var stuffed = new List<IPlayable>();
                for (int i = first + 1; i < second; i++)
                    if (hand[i] is Minion) stuffed.Add(hand[i]);

                using (c.HandZone.BeginCardStateMutation())
                {
                    c.HandZone.Remove(slice1);
                    c.SetasideZone.Add(slice1);
                    c.HandZone.Remove(slice2);
                    c.SetasideZone.Add(slice2);
                    foreach (var m in stuffed)
                        c.HandZone.DetachForEscrow(m);
                }

                var sandwichCard = Cards.FromId("VAC_525t2");
                var sandwich = Entity.FromCard(c, sandwichCard, new EntityData
                {
                    [GameTag.CREATOR] = source?.Id ?? slice2.Id,
                    [GameTag.DISPLAYED_CREATOR] = source?.Id ?? slice2.Id,
                    [GameTag.TAG_SCRIPT_DATA_NUM_1] = stuffed.Count
                });
                if (stuffed.Count > 0) sandwich[GameTag.USE_ALTERNATE_CARD_TEXT] = 1;
                for (int i = 0; i < stuffed.Count; i++)
                {
                    PayloadRules.Retain(sandwich, SandwichPayloadKey, stuffed[i], PayloadPolicy.Copy);
                    stuffed[i][PayloadRules.Value] = i;
                    c.SetasideZone.Add(stuffed[i]);
                }
                Generic.AddHandPhaseAt(c, sandwich, Math.Min(first, c.HandZone.Count));
            }
        }

        // ---- Registration & targeting helpers ----

        internal static void SetPower(Card card, Action<Game, Controller, IEntity, IPlayable, TaskStack> action) =>
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => action(g, c, s, t, k)) };

        internal static void Enchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) };

        internal static void OneTurnEnchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) { IsOneTurnEffect = true } };

        internal static void TargetAny(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });

        internal static void TargetEnemy(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });

        internal static void TargetMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });

        internal static void TargetEnemyMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });

        internal static void TargetFriendlyMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_FRIENDLY_TARGET] = 0 });

        internal static void BattlecryAny(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 });

        internal static void BattlecryMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });

        internal static void BattlecryEnemyMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });

        internal static void BattlecryFriendlyMinion(Card card) =>
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_FRIENDLY_TARGET] = 0 });

        internal static void Buff(Game g, IEntity source, IEntity target, string enchantId, int num1 = -1, int num2 = -1)
        {
            if (target != null)
                Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), source as IPlayable ?? target as IPlayable, target, num1, num2);
        }

        internal static void GiveCostLess(Game g, IEntity source, IPlayable target, int discount)
        {
            if (target is Playable p && discount > 0)
                CostRules.AddModifier(p, EffectOperator.SUB, discount);
        }

        /// <summary>Registers a 3-charge Drink spell chain using StayInHandRules.DeclareNext.</summary>
        internal static void RegisterDrinkChain(
            RegisterCard register,
            int dbf1, string id1,
            int dbf2, string id2,
            int dbf3, string id3,
            Action<Card> applyRequirements,
            ISimpleTask bodyTask)
        {
            Card c1 = null, c2 = null, c3 = null;
            void Wire(int dbf, string id, string nextId, Action<Card> save)
            {
                register(dbf, id, card =>
                {
                    save(card);
                    applyRequirements?.Invoke(card);
                    card.Power = new Power
                    {
                        PowerTask = nextId == null ? bodyTask : ComplexTask.Create(bodyTask, new CustomTask((g, c, s, t, k) =>
                            StayInHandRules.ReturnOrAddNext(c, (IPlayable)s)))
                    };
                });
            }
            Wire(dbf1, id1, id2, c => c1 = c);
            Wire(dbf2, id2, id3, c => c2 = c);
            Wire(dbf3, id3, null, c => c3 = c);
            if (c1 != null && c2 != null) StayInHandRules.DeclareNext(c1, c2);
            if (c2 != null && c3 != null) StayInHandRules.DeclareNext(c2, c3);
        }

        /// <summary>Attaches a hand turn-end flip trigger to a Brochure pair ("Flips each turn.").</summary>
        internal static Trigger BrochureFlipTrigger(string partnerId) => new Trigger(TriggerType.TURN_END)
        {
            TriggerActivation = TriggerActivation.HAND,
            SingleTask = new CustomTask((g, c, s, t, k) =>
            {
                if (s is not IPlayable me || me.Zone != c.HandZone) return;
                using (c.HandZone.BeginCardStateMutation())
                    Generic.ChangeEntityBlock(c, me, Cards.FromId(partnerId), true);
            })
        };

        /// <summary>Reopen trigger for Perils in Paradise Locations.</summary>
        internal static Trigger ReopenLocationTrigger(TriggerType type, TriggerSource source = TriggerSource.FRIENDLY, SelfCondition condition = null) =>
            new Trigger(type)
            {
                TriggerSource = source,
                Condition = condition,
                SingleTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (s is BoardObject loc && loc.Zone == c.BoardZone) LocationRules.Reopen(loc);
                })
            };

        // ---- Entity creation, summon, draw, attack, pool helpers ----

        internal static IPlayable AddToHand(Controller to, IEntity source, Card card)
        {
            if (card == null || to == null || to.HandZone.IsFull) return null;
            var created = Entity.FromCard(to, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            return Generic.AddHandPhase(to, created) ? created : null;
        }

        internal static Minion Summon(Game g, Controller c, Card card, IEntity source, int pos = -1)
        {
            if (card == null || c == null || c.BoardZone.IsFull) return null;
            var m = (Minion)Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            Generic.SummonBlock(g, m, pos, source);
            return m.Zone == c.BoardZone ? m : null;
        }

        internal static BoardObject SummonLocation(Game g, Controller c, Card card, IEntity source, int pos = -1)
        {
            if (card == null || c == null || c.BoardZone.IsFull || card.Type != CardType.LOCATION) return null;
            var loc = (BoardObject)Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            Generic.PlayLocation(c, g, loc, pos < 0 ? c.BoardZone.SlotCount : pos, automatic: true);
            return loc.Zone == c.BoardZone ? loc : null;
        }

        internal static IPlayable DrawOne(Game g, Controller c, Func<IPlayable, bool> predicate)
        {
            var candidates = c.DeckZone.Where(predicate).ToList();
            if (candidates.Count == 0) return null;
            if (candidates.Count > 1) g.OnRandomHappened(true);
            var chosen = candidates[g.Random.Next(candidates.Count)];
            return Generic.Draw(c, chosen);
        }

        internal static Minion SummonFromDeck(Game g, Controller c, IEntity source, Func<IPlayable, bool> predicate)
        {
            if (c.BoardZone.IsFull) return null;
            var candidates = c.DeckZone.Where(p => p is Minion && predicate(p)).ToList();
            if (candidates.Count == 0) return null;
            if (candidates.Count > 1) g.OnRandomHappened(true);
            var chosen = (Minion)candidates[g.Random.Next(candidates.Count)];
            c.DeckZone.Remove(chosen);
            Generic.SummonBlock(g, chosen, -1, source);
            return chosen.Zone == c.BoardZone ? chosen : null;
        }

        internal static void ForceAttack(Minion attacker, ICharacter defender)
        {
            if (attacker == null || defender == null || attacker.IsDead || attacker.ToBeDestroyed || attacker.Zone != attacker.Controller.BoardZone) return;
            if (defender.IsDead || defender.ToBeDestroyed) return;
            Generic.ForcedAttack(attacker.Controller, attacker, defender, skipDeathPhase: false);
        }

        internal static List<ICharacter> LivingEnemies(Controller c)
        {
            var list = new List<ICharacter>();
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed) list.Add(c.Opponent.Hero);
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) list.Add(m);
            return list;
        }

        internal static List<ICharacter> AllLivingCharacters(Controller c)
        {
            var list = new List<ICharacter>();
            if (!c.Hero.IsDead && !c.Hero.ToBeDestroyed) list.Add(c.Hero);
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed) list.Add(c.Opponent.Hero);
            foreach (var m in c.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) list.Add(m);
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) list.Add(m);
            return list;
        }

        internal static void RandomEnemyHits(Game g, Controller c, IEntity source, int hits, int damage, bool spellDmg)
        {
            int total = spellDmg ? SpellDamageRules.Amount((IPlayable)source, hits) : hits;
            for (int i = 0; i < total; i++)
            {
                var enemies = LivingEnemies(c);
                if (enemies.Count == 0) break;
                if (enemies.Count > 1) g.OnRandomHappened(true);
                new DamageTask(damage, EntityType.TARGET, false).Process(g, c, source, enemies[g.Random.Next(enemies.Count)]);
                g.DeathProcessingAndAuraUpdate();
            }
        }

        internal static T Pick<T>(Game g, IEnumerable<T> items) where T : class
        {
            var list = items as IList<T> ?? items.ToList();
            if (list.Count == 0) return null;
            if (list.Count > 1) g.OnRandomHappened(true);
            return list[g.Random.Next(list.Count)];
        }

        internal static List<T> Sample<T>(Game g, IEnumerable<T> items, int count)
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
            return result;
        }

        internal static IEnumerable<Card> CollectiblePool(Game g, Controller c, IEntity s, PoolDestination dest)
        {
            return Cards.RandomPool(g, dest, s, c).All;
        }

        internal static List<Card> ImplementedLocations(Game g, Controller c, IEntity s)
        {
            var manifest = g.OfflinePools ?? (g.FormatType == FormatType.FT_CLASSIC
                ? OfflinePoolManifest.Classic : OfflinePoolManifest.Installed);
            IEnumerable<OfflinePoolPolicy.Member> source = manifest.Standard;
            if (g.PoolFormat == GenerationFormat.Wild)
                source = source.Concat(MatchRandomPool.WildExtra(manifest));
            var unlocked = GenerationBans.Unlocked(c ?? s?.Controller);
            var seen = new HashSet<int>();
            var result = new List<Card>();
            foreach (var m in source)
            {
                if (m.Type != "LOCATION") continue;
                var card = OfflinePoolManifest.Definition(m);
                if (card == null || !card.Implemented || card.Power?.LocationActivation?.Task == null) continue;
                if (GenerationBans.Banned(card, m, unlocked)) continue;
                if (seen.Add(card.Identity)) result.Add(card);
            }
            return result;
        }

        internal static Card RandomCard(Game g, Controller c, IEntity s, PoolDestination dest, Func<Card, bool> pred) =>
            Pick(g, CollectiblePool(g, c, s, dest).Where(pred));

        internal static Card RandomMinionOfCost(Game g, Controller c, IEntity s, int cost) =>
            RandomCard(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == cost);

        internal static Card[] DiscoverClassOrNeutral(Game g, Controller c, IEntity s, Func<Card, bool> pred, int count = 3)
        {
            var pool = CollectiblePool(g, c, s, PoolDestination.Hand)
                .Where(x => (x.Class == CardClass.NEUTRAL || CardClassRules.IsAllowedInDeck(x, c.HeroClass)) && pred(x));
            return Sample(g, pool.GroupBy(x => x.Identity).Select(gr => gr.First()), count).ToArray();
        }

        internal static Card[] DiscoverAnyClass(Game g, Controller c, IEntity s, Func<Card, bool> pred, int count = 3)
        {
            var pool = CollectiblePool(g, c, s, PoolDestination.Hand).Where(pred);
            return Sample(g, pool.GroupBy(x => x.Identity).Select(gr => gr.First()), count).ToArray();
        }

        // ---- Shared rule predicates & queries ----

        internal static bool IsFromAnotherClass(Controller c, Card card) =>
            c != null && card != null && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
            && !CardClassRules.IsAllowedInDeck(card, c.HeroClass);

        internal static HashSet<int> SpellSchoolsCast(Controller c)
        {
            var set = new HashSet<int>();
            foreach (var f in c.Game.HistoryFacts.Query.Casts())
                if (f.ControllerId == c.Id && f.SpellSchool > 0) set.Add(f.SpellSchool);
            return set;
        }

        internal static int HeroDamageThisTurn(Controller c)
        {
            var q = c.Game.HistoryFacts.Query;
            return q.Damage(q.ThisTurn)
                .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Id)
                .Sum(f => f.Amount);
        }

        internal static int HeroDamagedTimesOnOwnTurns(Controller c) =>
            c.Game.HistoryFacts.Query.Damage()
                .Count(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Id && f.ActiveControllerId == c.Id && f.Amount > 0);

        internal static int DamageTakenOnOwnTurns(Controller c) =>
            c.Game.HistoryFacts.Query.Damage()
                .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Id && f.ActiveControllerId == c.Id)
                .Sum(f => f.Amount);

        internal static int ElementalStreak(Controller c, int excludeEntityId = 0)
        {
            var q = c.Game.HistoryFacts.Query;
            int streak = 0;
            // Count consecutive prior owner turns in which an Elemental was played.
            int turnsTaken = q.TurnsTaken(c.Id);
            for (int ago = 1; ago < turnsTaken; ago++)
            {
                var win = q.OwnerTurnWindow(c.Id, ago);
                if (q.Plays(win).Any(f => f.ControllerId == c.Id && f.Races.Contains(Race.ELEMENTAL)))
                    streak++;
                else
                    break;
            }
            // Also count the current owner turn if an Elemental (other than self) was already played this turn.
            var cur = q.OwnerTurnWindow(c.Id, 0);
            if (q.Plays(cur).Any(f => f.ControllerId == c.Id && f.EntityId != excludeEntityId && f.Races.Contains(Race.ELEMENTAL)))
                streak++;
            return streak;
        }

        internal static void RepeatCard(Game g, Controller c, IEntity source, Card card, bool preferEnemies = false)
        {
            if (card == null || g.State == State.COMPLETE) return;
            var fresh = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            }, c.SetasideZone);
            AutoPlayRules.Play(fresh, source, preferEnemies: preferEnemies, battlecry: false);
        }

        internal static int DealSpellDamageAndMeasureExcess(Game g, IPlayable source, IEnumerable<Minion> targets, int baseAmount)
        {
            var list = targets.Where(m => m != null && !m.IsDead && !m.ToBeDestroyed).ToList();
            if (list.Count == 0) return 0;
            int incoming = SpellDamageRules.Amount(source, baseAmount);
            if (incoming <= 0) return 0;
            int? artificers = source is Spell && list.Count > 1 ? SpellDamageRules.CountMoargArtificers(g) : null;
            bool collectLifesteal = HealingRules.BeginDamage(source);
            int totalExcess = 0;
            try
            {
                using var wave = g.History ? g.PowerHistory.DamageWave(list.Count) : null;
                foreach (var m in list)
                {
                    int preHealth = Math.Max(0, m.Health);
                    int dealt = m.TakeDamage(source, incoming, waveArtificers: artificers);
                    if (dealt > preHealth) totalExcess += dealt - preHealth;
                }
            }
            finally
            {
                if (collectLifesteal) HealingRules.EndDamage(source);
            }
            return totalExcess;
        }

        internal static bool PlayedFromAnotherClassPredicate(CardPlayedFact f, Controller c) =>
            f.ControllerId == c.Id && f.DefinitionKnown && IsFromAnotherClass(c, f.Definition.ReadDefinition());

        internal static readonly CardClass[] HeroClasses =
        {
            CardClass.DEATHKNIGHT, CardClass.DEMONHUNTER, CardClass.DRUID, CardClass.HUNTER,
            CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE,
            CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR
        };
    }
}
