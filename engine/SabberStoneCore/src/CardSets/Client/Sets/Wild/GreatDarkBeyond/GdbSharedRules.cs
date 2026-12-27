using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.GreatDarkBeyond
{
    internal static class GdbCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            GdbSharedRules.InstallHooks();
            GdbDeathKnightDhCards.Apply(register);
            GdbDruidHunterMageCards.Apply(register);
            GdbPaladinPriestRogueCards.Apply(register);
            GdbShamanWarlockWarriorCards.Apply(register);
            GdbNeutralCards.Apply(register);
        }
    }

    internal static class GdbSharedRules
    {
        // Internal tags in 35100..35139 (registered in Generic.IsDecisionInternalTag; clone-safe & never leaked to client).
        internal const GameTag AdjacentPlayedCount = (GameTag)35100;
        internal const GameTag AdjacentPlayedTurn = (GameTag)35101;
        internal const GameTag AdjoiningCrewmateSource = (GameTag)35102;
        internal const GameTag NextComboTwice = (GameTag)35115;
        internal const GameTag AsteroidBonusTag = (GameTag)35116;
        internal const GameTag FireSpellPowerTag = (GameTag)35117;
        internal const GameTag VelenDepthTag = (GameTag)35118;
        internal const GameTag StarCollisionGuard = (GameTag)35119;
        internal const GameTag PocketDimSawRepeat = (GameTag)35120;
        internal const GameTag KiljaedenPortalActive = (GameTag)35121;
        internal const GameTag KiljaedenPortalCard = (GameTag)35122;

        // Shared with BtPaladinCards.cs so Outland and Great Dark Beyond Librams share one game-wide discount.
        internal const GameTag LibramDiscount = (GameTag)34801;

        // Exported client fact tags.
        internal const GameTag LibramTag = (GameTag)1546;
        internal const GameTag CrewmateTag = (GameTag)3631;

        // Payload keys (stored in PayloadRules, snapshot- and clone-safe).
        internal const int LensAbsorbedSpellKey = 193501;
        internal const int SporeStoredMinionKey = 193502;
        internal const int PocketDimSeenKey = 193503;

        internal const int SchoolArcane = 1;
        internal const int SchoolFire = 2;
        internal const int SchoolFrost = 3;
        internal const int SchoolNature = 4;
        internal const int SchoolHoly = 5;
        internal const int SchoolShadow = 6;
        internal const int SchoolFel = 7;

        internal static readonly string[] CrewmateIds =
        {
            "GDB_471t", "GDB_471t2", "GDB_471t3", "GDB_471t4",
            "GDB_471t5", "GDB_471t6", "GDB_471t7", "GDB_471t8"
        };

        internal static void InstallHooks()
        {
            WildEffectHooks.OnCardEnteredHand = OnCardEnteredHand;
            WildEffectHooks.OnCaptureHandPlay = OnCaptureHandPlay;
            WildEffectHooks.OnFinishHandPlay = OnFinishHandPlay;
            WildEffectHooks.OnHandStabilized = CheckStarCollisions;
            WildEffectHooks.OnMinionOverhealed = OnMinionOverhealed;
            WildEffectHooks.MinionDamageDoubleCount = MinionDamageDoubleCount;
            WildEffectHooks.SchoolSpellPower = SchoolSpellPower;
            WildEffectHooks.OnDiscoverRepeatCheck = OnDiscoverRepeatCheck;
            WildEffectHooks.OnConsumeNextComboTwice = OnConsumeNextComboTwice;
            WildEffectHooks.OnRebornSummoned = OnRebornSummoned;
            WildEffectHooks.OnPreDrawEmptyDeck = GdbNeutralCards.EnsureKiljaedenPortal;
        }

        internal static void Register(Action<int, string, Action<Card>> register, int dbf, string id, Action<Card> configure = null)
        {
            register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
                if (card.Type == CardType.ENCHANTMENT && card.Power == null)
                    card.Power = new Power();
            });
        }

        internal static void TargetMinion(Card card, bool enemyOnly = false, bool optional = false)
        {
            var reqs = new Dictionary<PlayReq, int>
            {
                { optional ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }
            };
            if (enemyOnly) reqs[PlayReq.REQ_ENEMY_TARGET] = 0;
            card.SetPlayRequirements(reqs);
        }

        internal static void TargetAny(Card card, bool enemyOnly = false)
        {
            var reqs = new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } };
            if (enemyOnly) reqs[PlayReq.REQ_ENEMY_TARGET] = 0;
            card.SetPlayRequirements(reqs);
        }

        internal static bool AdjacentPlayedThisTurn(IPlayable card) =>
            card != null && card[AdjacentPlayedTurn] == card.Game.Turn && card.Game.Turn > 0;

        internal static bool CostsZeroInHand(IPlayable card) =>
            card != null && card.Cost == 0;

        internal static bool PlayedForZero(IEntity source)
        {
            if (!(source is IPlayable p)) return false;
            var latest = p.Game.HistoryFacts.Query.LatestPlay(p.Id);
            return latest != null ? latest.PaidCost == 0 : p.Cost == 0;
        }

        internal static bool IsLibram(IPlayable p) => p != null && p.Card[LibramTag] > 0;
        internal static bool IsCrewmate(IPlayable p) => p != null && p.Card[CrewmateTag] > 0;
        internal static bool MatchesRace(IReadOnlyList<Race> races, Race target) =>
            races != null && (races.Contains(target) || races.Contains(Race.ALL));

        internal static void GiveEnchant(Game g, IEntity source, IEntity target, string enchantId, int data1 = 0, int data2 = 0)
        {
            if (target == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), source as IPlayable ?? target.Controller.Hero, target, data1, data2, 0);
        }

        internal static void RefreshMana(Controller c, int amount)
        {
            if (amount <= 0) return;
            c.UsedMana = Math.Max(0, c.UsedMana - amount);
        }

        internal static IPlayable AddGeneratedToHand(Controller c, IEntity source, Card card, int slot = -1)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = source?.Id ?? 0 });
            bool added = slot >= 0 ? Generic.AddHandPhaseAt(c, entity, slot) : Generic.AddHandPhase(c, entity);
            return added ? entity : null;
        }

        internal static Minion SummonCard(Game g, Controller c, Card card, IEntity source, int position = -1)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = source?.Id ?? 0 });
            Generic.SummonBlock.Invoke(g, minion, position, source);
            return minion.Zone == c.BoardZone ? minion : null;
        }

        internal static ICharacter[] LivingEnemies(Controller c)
        {
            var list = new List<ICharacter>();
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) list.Add(m);
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed)
                list.Add(c.Opponent.Hero);
            return list.ToArray();
        }

        internal static ICharacter[] AttackableEnemies(Controller c)
        {
            var list = new List<ICharacter>();
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed && !m.HasStealth && !m.IsImmune) list.Add(m);
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed && !c.Opponent.Hero.HasStealth && !c.Opponent.Hero.IsImmune)
                list.Add(c.Opponent.Hero);
            return list.ToArray();
        }

        internal static Minion[] LivingEnemyMinions(Controller c) =>
            c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();

        internal static void ShuffleHand(Game g, Controller c)
        {
            var cards = c.HandZone.GetAll().ToList();
            if (cards.Count < 2) return;
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = g.Random.Next(i + 1);
                var tmp = cards[i]; cards[i] = cards[j]; cards[j] = tmp;
            }
            c.HandZone.Reorder(cards);
        }

        internal static IPlayable DrawMatching(Controller c, Func<IPlayable, bool> predicate)
        {
            var matches = c.DeckZone.Where(predicate).ToArray();
            if (matches.Length == 0) return null;
            var picked = matches[c.Game.Random.Next(matches.Length)];
            return Generic.Draw(c, picked);
        }

        internal static void DrawMatchingCount(Controller c, Func<IPlayable, bool> predicate, int count)
        {
            for (int i = 0; i < count; i++)
                if (DrawMatching(c, predicate) == null) break;
        }

        /// <summary>
        /// Native Next-Draenei future buff (PLAY_MINION, before Battlecry).
        /// Consumes and removes the enchantment BEFORE invoking <paramref name="apply"/> so nested Battlecries
        /// or reentrant plays can never double-trigger.
        /// </summary>
        internal static Power DraeneiFutureBuff(Action<Game, Enchantment, Minion> apply) => new Power
        {
            Trigger = new Trigger(TriggerType.PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.DRAENEI)),
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Enchantment e) || e.Target != c || c.AppliedEnchantments?.Contains(e) != true) return;
                    if (!((t ?? g.CurrentEventData?.EventSource as IPlayable) is Minion played)) return;
                    e.Remove();
                    apply(g, e, played);
                })
            }
        };

        /// <summary>
        /// Native Next-Draenei after-play buff (AFTER_PLAY_MINION, after Battlecry).
        /// Consumes and removes the enchantment BEFORE invoking <paramref name="apply"/> so forced attacks,
        /// Deathrattles, or reentrant summons can never double-trigger.
        /// </summary>
        internal static Power DraeneiAfterPlayBuff(Action<Game, Enchantment, Minion> apply) => new Power
        {
            Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.DRAENEI)),
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Enchantment e) || e.Target != c || c.AppliedEnchantments?.Contains(e) != true) return;
                    if (!((t ?? g.CurrentEventData?.EventSource as IPlayable) is Minion played)) return;
                    e.Remove();
                    apply(g, e, played);
                })
            }
        };

        // --- Asteroids (GDB_430, GDB_434, GDB_435, GDB_445, GDB_901) ---

        internal static int AsteroidDamage(IPlayable card) =>
            2 + (card?.Controller?[AsteroidBonusTag] ?? 0);

        internal static void ShuffleAsteroids(Controller c, IEntity source, int count)
        {
            var asteroidCard = Cards.FromId("GDB_430");
            for (int i = 0; i < count; i++)
            {
                if (c.DeckZone.IsFull) break;
                var entity = Entity.FromCard(c, asteroidCard, new EntityData { [GameTag.CREATOR] = source?.Id ?? 0 });
                Generic.ShuffleIntoDeck(c, source, entity);
            }
        }

        internal static void ResolveAsteroidHit(Game g, Controller c, IEntity source)
        {
            var enemies = LivingEnemies(c);
            if (enemies.Length == 0) return;
            var victim = enemies[g.Random.Next(enemies.Length)];
            int dmg = AsteroidDamage(source as IPlayable);
            Generic.DamageCharFunc(source as IPlayable ?? c.Hero, victim, dmg, true);
        }

        // --- Hand adjacency, Crewmate run capture, and Star collisions ---

        private static bool TracksAdjacentPlay(IPlayable card) =>
            card != null && card.Card.Id is "GDB_475" or "GDB_462" or "GDB_439" or "GDB_341";

        private static void OnCardEnteredHand(IPlayable entity)
        {
            if (entity == null) return;
            if (TracksAdjacentPlay(entity))
            {
                entity.NativeTags.Remove(AdjacentPlayedCount);
                entity.NativeTags.Remove(AdjacentPlayedTurn);
            }
            if (IsCrewmate(entity))
                entity.NativeTags.Remove(AdjoiningCrewmateSource);
        }

        private static void OnCaptureHandPlay(IPlayable source)
        {
            if (source == null) return;
            var hand = source.Controller.HandZone;
            int pos = source.ZonePosition;
            if (pos < 0 || pos >= hand.Count) return;

            int turn = source.Game.Turn;
            if (pos > 0 && TracksAdjacentPlay(hand[pos - 1]))
            {
                var left = hand[pos - 1];
                left[AdjacentPlayedCount] = left[AdjacentPlayedCount] + 1;
                left[AdjacentPlayedTurn] = turn;
            }
            if (pos + 1 < hand.Count && TracksAdjacentPlay(hand[pos + 1]))
            {
                var right = hand[pos + 1];
                right[AdjacentPlayedCount] = right[AdjacentPlayedCount] + 1;
                right[AdjacentPlayedTurn] = turn;
            }

            if (source.Card[CrewmateTag] > 0)
            {
                for (int i = pos - 1; i >= 0 && hand[i].Card[CrewmateTag] > 0; i--)
                    hand[i][AdjoiningCrewmateSource] = source.Id;
                for (int i = pos + 1; i < hand.Count && hand[i].Card[CrewmateTag] > 0; i++)
                    hand[i][AdjoiningCrewmateSource] = source.Id;
            }
        }

        private static void OnFinishHandPlay(IPlayable source)
        {
            if (source == null || !IsCrewmate(source)) return;
            foreach (var card in source.Controller.HandZone)
                if (card[AdjoiningCrewmateSource] == source.Id)
                    card.NativeTags.Remove(AdjoiningCrewmateSource);
        }

        private static bool HasAdjacentStars(Controller c)
        {
            var hand = c.HandZone;
            for (int i = 0; i + 1 < hand.Count; i++)
            {
                string a = hand[i].Card.Id, b = hand[i + 1].Card.Id;
                if ((a == "GDB_118t" && b == "GDB_118t2") || (a == "GDB_118t2" && b == "GDB_118t"))
                    return true;
            }
            return false;
        }

        internal static void CheckStarCollisions(Controller c)
        {
            if (c == null || c.Game.State == State.COMPLETE || c[StarCollisionGuard] != 0 || !HasAdjacentStars(c)) return;
            c[StarCollisionGuard] = 1;
            try
            {
                while (c.Game.State != State.COMPLETE)
                {
                    var hand = c.HandZone;
                    IPlayable first = null, second = null;
                    for (int i = 0; i + 1 < hand.Count; i++)
                    {
                        string a = hand[i].Card.Id, b = hand[i + 1].Card.Id;
                        if ((a == "GDB_118t" && b == "GDB_118t2") || (a == "GDB_118t2" && b == "GDB_118t"))
                        {
                            first = hand[i];
                            second = hand[i + 1];
                            break;
                        }
                    }
                    if (first == null) break;
                    // Remove both Stars BEFORE dealing damage so nested triggers cannot re-collide them.
                    c.GraveyardZone.Add(hand.Remove(first));
                    c.GraveyardZone.Add(hand.Remove(second));
                    foreach (var enemy in LivingEnemies(c))
                        Generic.DamageCharFunc(first, enemy, 5, true);
                    c.Game.DeathProcessingAndAuraUpdate();
                }
            }
            finally
            {
                c.NativeTags.Remove(StarCollisionGuard);
            }
        }

        // --- Auchenai Death-Speaker (GDB_469) ---

        private static void OnRebornSummoned(Minion reborn)
        {
            if (reborn == null) return;
            var c = reborn.Controller;
            if (reborn.Zone != c.BoardZone || reborn.IsDead || reborn.ToBeDestroyed) return;
            var speakers = c.BoardZone.Interactable
                .Where(m => m.Card.Id == "GDB_469" && m != reborn && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed)
                .OrderBy(m => m.OrderOfPlay)
                .ToArray();
            foreach (var speaker in speakers)
            {
                if (reborn.Zone != c.BoardZone || reborn.IsDead || reborn.ToBeDestroyed || c.BoardZone.IsFull) break;
                Generic.Copy(c, speaker, reborn, Zone.PLAY,
                    zonePosition: reborn.ZonePosition + 1, preserveBoardMinionState: true);
            }
        }

        // --- Overheal (Anchorite GDB_441) ---

        private static void OnMinionOverhealed(Minion overhealed, IPlayable source, int excess)
        {
            if (overhealed == null || excess <= 0) return;
            var game = overhealed.Game;
            var anchorites = game.Player1.BoardZone.Interactable
                .Concat(game.Player2.BoardZone.Interactable)
                .Where(m => m.Card.Id == "GDB_441" && m != overhealed && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed)
                .OrderBy(m => m.OrderOfPlay)
                .ToArray();
            foreach (var anchorite in anchorites)
            {
                if (overhealed.Zone != overhealed.Controller.BoardZone || overhealed.IsDead || overhealed.ToBeDestroyed) break;
                GiveEnchant(game, anchorite, overhealed, "GDB_441e", excess);
            }
        }

        // --- Undamaged enemy minion double damage (Talgath GDB_472) ---

        private static int MinionDamageDoubleCount(Minion victim, IPlayable source)
        {
            if (victim == null || victim.Damage != 0) return 0;
            return victim.Controller.Opponent.BoardZone.CountInteractable(m =>
                m.Card.Id == "GDB_472" && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed);
        }

        // --- Fire Spell Damage (Saruun GDB_304 / GDB_304e) ---

        private static int SchoolSpellPower(Controller c, int spellSchool)
        {
            if (c == null || spellSchool != SchoolFire) return 0;
            int total = 0;
            foreach (var m in c.BoardZone.Interactable)
                if (!m.IsSilenced && !m.IsDead && !m.ToBeDestroyed)
                    total += m[FireSpellPowerTag];
            return total;
        }

        // --- Pocket Dimension (GDB_133) repeat-until-duplicate check ---

        private static bool OnDiscoverRepeatCheck(Controller c, IEntity source, Choice choice, int selected)
        {
            if (source == null || source.Card.Id != "GDB_133") return false;
            var chosen = c.Game.IdEntityDic[selected];
            if (chosen.Zone == c.SetasideZone)
                Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            bool shouldRepeat = source[PocketDimSawRepeat] == 0 && !c.HandZone.IsFull && c.Game.State != State.COMPLETE;
            if (!shouldRepeat)
            {
                foreach (var entry in PayloadRules.Entries(source, PocketDimSeenKey)) PayloadRules.Remove(entry);
                source.NativeTags.Remove(PocketDimSawRepeat);
            }
            return shouldRepeat;
        }

        // --- Lucky Comet (GDB_873e) display cleanup ---

        private static void OnConsumeNextComboTwice(Controller c)
        {
            var e = c.AppliedEnchantments?.FirstOrDefault(x => x.Card.Id == "GDB_873e");
            e?.Remove();
        }
    }
}
