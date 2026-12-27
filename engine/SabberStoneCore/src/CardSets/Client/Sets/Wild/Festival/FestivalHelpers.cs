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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Festival
{
    internal static class FestivalModules
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            FestivalNeutralCards.Apply(register);
            FestivalDhDkDruidCards.Apply(register);
            FestivalHunterMagePaladinCards.Apply(register);
            FestivalPriestRogueCards.Apply(register);
            FestivalShamanWarlockWarriorCards.Apply(register);
        }
    }

    internal static class FestivalHelpers
    {
        internal const GameTag SpellSchoolTag = GameTag.SPELL_SCHOOL;
        internal const int SchoolArcane = 1;
        internal const int SchoolFire = 2;
        internal const int SchoolFrost = 3;
        internal const int SchoolNature = 4;
        internal const int SchoolHoly = 5;
        internal const int SchoolShadow = 6;
        internal const int SchoolFel = 7;

        internal const GameTag ScriptDataNum3 = (GameTag)2889;
        internal const GameTag ScriptDataNum4 = (GameTag)2919;

        private static readonly Race[] AllMinionTypes =
        {
            Race.MURLOC, Race.DEMON, Race.MECHANICAL, Race.ELEMENTAL, Race.BEAST,
            Race.TOTEM, Race.PIRATE, Race.DRAGON, Race.UNDEAD,
            (Race)43, // QUILBOAR
            (Race)92, // NAGA
            (Race)2   // DRAENEI
        };

        internal static void Register(Action<int, string, Action<Card>> register, int dbf, string id, Action<Card> configure = null)
        {
            register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
        }

        internal static void SetPower(Card card, Action<Game, Controller, IEntity, IPlayable, TaskStack> action) =>
            card.Power = new Power { PowerTask = new CustomTask(action) };

        internal static void SetDeathrattle(Card card, Action<Game, Controller, IEntity, IPlayable, TaskStack> action) =>
            card.Power = new Power { DeathrattleTask = new CustomTask(action) };

        internal static void Enchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) };

        internal static void OneTurn(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) { IsOneTurnEffect = true } };

        internal static void Target(Card card, bool friendly = false, bool enemy = false, bool anyCharacter = false, bool optional = false)
        {
            var reqs = new Dictionary<PlayReq, int>
            {
                { optional ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY, 0 }
            };
            if (!anyCharacter) reqs[PlayReq.REQ_MINION_TARGET] = 0;
            if (friendly) reqs[PlayReq.REQ_FRIENDLY_TARGET] = 0;
            if (enemy) reqs[PlayReq.REQ_ENEMY_TARGET] = 0;
            card.SetPlayRequirements(reqs);
        }

        internal static void Buff(Game g, IEntity source, IEntity target, string enchantId, int n1 = 0, int n2 = 0, int entityId = 0)
        {
            if (target == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), source as IPlayable, target, n1, n2, entityId);
        }

        internal static void BuffAll(Game g, IEntity source, IEnumerable<IPlayable> targets, string enchantId)
        {
            foreach (var target in targets.ToArray())
                Buff(g, source, target, enchantId);
        }

        internal static bool Alive(Minion m) => m != null && !m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone;

        internal static bool Soloist(Controller c, IEntity self) =>
            !c.BoardZone.AnyInteractable(m => m.Id != (self?.Id ?? 0) && !m.IsDead && !m.ToBeDestroyed);

        internal static bool SoloistHandReady(IPlayable card) =>
            card != null && card.Zone == card.Controller.HandZone
            && !card.Controller.BoardZone.AnyInteractable(m => !m.IsDead && !m.ToBeDestroyed);

        internal static bool Overloaded(Controller c) =>
            c != null && (c.OverloadLocked > 0 || c.OverloadOwed > 0);

        internal static bool OverloadedReady(IPlayable card) =>
            card != null && card.Zone == card.Controller.HandZone && Overloaded(card.Controller);

        internal static bool HeroHealedReady(IPlayable card) =>
            card != null && card.Zone == card.Controller.HandZone && FestivalHandRules.HeroHealedThisTurn(card.Controller);

        internal static bool PlayedCostIs1Ready(IPlayable card)
        {
            if (card == null || card.Zone != card.Controller.HandZone) return false;
            var last = card.Game.HistoryFacts.Query.Plays().LastOrDefault(f => f.ControllerId == card.Controller.Id);
            return last != null && last.PaidCost == 1;
        }

        internal static ICharacter[] Enemies(Controller c)
        {
            var list = new List<ICharacter>();
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) list.Add(m);
            if (!c.Opponent.Hero.IsDead && !c.Opponent.Hero.ToBeDestroyed)
                list.Add(c.Opponent.Hero);
            return list.ToArray();
        }

        internal static Minion RandomFriendly(Game g, Controller c, IEntity exclude = null)
        {
            var list = c.BoardZone.Interactable.Where(m => m.Id != (exclude?.Id ?? 0) && !m.IsDead && !m.ToBeDestroyed).ToArray();
            return list.Length == 0 ? null : list[g.Random.Next(list.Length)];
        }

        internal static IPlayable AddToHand(Controller c, Card card, IEntity creator = null)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var tags = creator != null ? new EntityData { [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id } : null;
            var created = Entity.FromCard(c, card, tags);
            return Generic.AddHandPhase(c, created) ? created : null;
        }

        internal static IPlayable DrawWhere(Game g, Controller c, Func<IPlayable, bool> predicate)
        {
            var matches = c.DeckZone.Where(predicate).ToArray();
            if (matches.Length == 0) return null;
            var pick = matches[g.Random.Next(matches.Length)];
            return Generic.Draw(c, pick);
        }

        internal static Minion Summon(Game g, Controller c, Card card, IEntity source)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var tags = source != null ? new EntityData { [GameTag.CREATOR] = source.Id } : null;
            var minion = (Minion)Entity.FromCard(c, card, tags);
            Generic.SummonBlock(g, minion, -1, source);
            return minion;
        }

        internal static Minion SummonWithStats(Game g, Controller c, Card card, int atk, int hp, IEntity source, bool allowZeroHealth = false)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            int a = Math.Max(0, atk);
            int h = allowZeroHealth ? Math.Max(0, hp) : Math.Max(1, hp);
            var tags = new EntityData
            {
                [GameTag.ATK] = a,
                [GameTag.HEALTH] = h
            };
            if (source != null) tags[GameTag.CREATOR] = source.Id;
            var minion = (Minion)Entity.FromCard(c, card, tags);
            minion.AttackDamage = a;
            minion.BaseHealth = h;
            Generic.SummonBlock(g, minion, -1, source);
            return minion;
        }

        internal static Minion SummonFromDeck(Game g, Controller c, IEntity source, Func<IPlayable, bool> predicate)
        {
            if (c.BoardZone.IsFull) return null;
            var matches = c.DeckZone.OfType<Minion>().Where(m => predicate(m)).ToArray();
            if (matches.Length == 0) return null;
            var pick = matches[g.Random.Next(matches.Length)];
            c.DeckZone.Remove(pick);
            Generic.SummonBlock(g, pick, -1, source);
            return pick;
        }

        internal static Card[] Sample(Game g, IEnumerable<Card> pool, int count = 3)
        {
            var distinct = pool.Where(x => x != null)
                .GroupBy(x => x.Identity)
                .Select(grp => grp.First()).ToList();
            var result = new List<Card>(Math.Min(count, distinct.Count));
            while (result.Count < count && distinct.Count > 0)
            {
                int idx = g.Random.Next(distinct.Count);
                result.Add(distinct[idx]);
                distinct.RemoveAt(idx);
            }
            return result.ToArray();
        }

        internal static T[] SampleEntities<T>(Game g, IEnumerable<T> items, int count)
        {
            var list = items.ToList();
            var result = new List<T>(Math.Min(count, list.Count));
            while (result.Count < count && list.Count > 0)
            {
                int idx = g.Random.Next(list.Count);
                result.Add(list[idx]);
                list.RemoveAt(idx);
            }
            return result.ToArray();
        }

        private static bool NotSelf(Card candidate, IEntity source) =>
            source?.Card == null || candidate.Identity != source.Card.Identity;

        internal static Card RandomPoolCard(Game g, Controller c, PoolDestination dest, IEntity source, Func<Card, bool> predicate, bool classOrNeutral = false)
        {
            var pool = Cards.RandomPool(g, dest, source, c);
            var seq = classOrNeutral ? pool.ClassAndNeutral(c.HeroClass) : pool.All;
            var list = seq.Where(x => NotSelf(x, source) && predicate(x)).ToArray();
            return list.Length == 0 ? null : list[g.Random.Next(list.Length)];
        }

        internal static Card[] DiscoverPoolOffers(Game g, Controller c, IEntity source, Func<Card, bool> predicate, bool classOrNeutral = true, PoolDestination dest = PoolDestination.Hand)
        {
            var pool = Cards.RandomPool(g, dest, source, c);
            var seq = classOrNeutral ? pool.ClassAndNeutral(c.HeroClass) : pool.All;
            return Sample(g, seq.Where(x => NotSelf(x, source) && predicate(x)), 3);
        }

        internal static DiscoverThenContinueTask DiscoverOf(Func<Game, Controller, IEntity, TaskStack, Card[]> offers) =>
            new DiscoverThenContinueTask(offers, DiscoverRealRules.PrepareDiscover);

        internal static IPlayable DeliverPickedToHand(Controller c, TaskStack stack)
        {
            if (stack?.Playables == null || stack.Playables.Count == 0) return null;
            var picked = stack.Playables[stack.Playables.Count - 1];
            stack.Playables = Array.Empty<IPlayable>();
            if (picked == null) return null;
            if (picked.Zone == c.HandZone) return picked;
            if (picked.Zone == c.SetasideZone) c.SetasideZone.Remove(picked);
            else if (picked.Zone != null) Generic.RemoveFromZone(picked.Controller, picked);
            return Generic.AddHandPhase(c, picked) ? picked : null;
        }

        internal static List<Race> TypesOf(Card card)
        {
            var list = new List<Race>();
            if (card == null) return list;
            if (card.IsRace(Race.ALL))
            {
                list.AddRange(AllMinionTypes);
                return list;
            }
            foreach (var r in AllMinionTypes)
                if (card.IsRace(r)) list.Add(r);
            return list;
        }

        /// <summary>Maximum bipartite matching of minions to distinct minion types (single, dual, and ALL-type minions).</summary>
        internal static List<T> OfDifferentTypes<T>(Game g, IEnumerable<T> minions, Func<T, Card> cardOf)
        {
            var list = minions.Where(m => TypesOf(cardOf(m)).Count > 0).ToList();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = g.Random.Next(i + 1);
                var tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
            var owner = new Dictionary<Race, int>();
            bool Assign(int i, HashSet<Race> seen)
            {
                foreach (var r in TypesOf(cardOf(list[i])))
                {
                    if (!seen.Add(r)) continue;
                    if (!owner.TryGetValue(r, out int other) || Assign(other, seen))
                    {
                        owner[r] = i;
                        return true;
                    }
                }
                return false;
            }
            for (int i = 0; i < list.Count; i++) Assign(i, new HashSet<Race>());
            return owner.Values.Distinct().OrderBy(i => i).Select(i => list[i]).ToList();
        }

        /// <summary>Returns all prior plays by <paramref name="c"/> excluding only the current play event of <paramref name="self"/>.</summary>
        internal static IEnumerable<CardPlayedFact> PriorPlays(Game g, Controller c, IEntity self)
        {
            var plays = g.HistoryFacts.Query.Plays().Where(f => f.ControllerId == c.Id).ToArray();
            long skipSeq = self != null && plays.Length > 0 && plays[plays.Length - 1].EntityId == self.Id
                ? plays[plays.Length - 1].Sequence
                : -1;
            return plays.Where(f => f.Sequence != skipSeq);
        }

        internal static int DifferentTypesPlayed(Game g, Controller c, IEntity self) =>
            OfDifferentTypes(g,
                PriorPlays(g, c, self).Where(f => f.DefinitionKnown && f.Definition.ReadDefinition()?.Type == CardType.MINION),
                f => f.Definition.ReadDefinition()).Count;

        internal static void ImproveWeapon(IEntity weapon, int by = 1)
        {
            if (weapon is Weapon w && w.Controller?.Hero?.Weapon?.Id == w.Id && !w.ToBeDestroyed)
                w[GameTag.TAG_SCRIPT_DATA_NUM_1] += by;
        }

        internal static Trigger Improves(TriggerType type, TriggerSource source, SelfCondition when = null) =>
            new Trigger(type)
            {
                TriggerSource = source,
                Condition = when,
                SingleTask = new CustomTask((g, c, s, t, stack) => ImproveWeapon(s))
            };

        internal static int Num1(IEntity s) => s[GameTag.TAG_SCRIPT_DATA_NUM_1];

        internal static void LoseDurability(IEntity s)
        {
            if (s is Weapon w && w.Controller?.Hero?.Weapon?.Id == w.Id && !w.ToBeDestroyed)
                w.Damage++;
        }

        internal static void RefreshMana(Controller c, int amount)
        {
            if (c == null || amount <= 0) return;
            c.UsedMana = Math.Max(0, c.UsedMana - amount);
        }

        internal static void ForcedAttack(Controller attackerOwner, ICharacter attacker, ICharacter defender) =>
            Generic.ForcedAttack(attackerOwner, attacker, defender, skipDeathPhase: true);

        internal static int PlayedCost(IPlayable card)
        {
            if (card == null) return 0;
            var play = card.Game.HistoryFacts.Query.Plays().LastOrDefault(f => f.EntityId == card.Id);
            if (play != null) return play.PaidCost;
            return card.Cost;
        }

        internal static void FanEnchant(Card card, params IEffect[] effects)
        {
            card.Power = new Power
            {
                Aura = new Aura(AuraType.ATTACHED, effects)
            };
        }

        internal static Action<Game, Controller, IEntity, IPlayable, TaskStack> FanBattlecry(string enchantId) =>
            (g, c, s, t, stack) =>
            {
                if (t is not Minion chosen || s is not Minion fan || !Alive(fan) || !Alive(chosen)) return;
                var enchDef = Cards.FromId(enchantId);
                var actor = Enchantment.GetInstance(c, fan, fan, enchDef);
                actor[FestivalHandRules.FanTargetEntity] = chosen.Id;
                enchDef.Power?.Aura?.Activate(actor);
                g.AuraUpdate();
            };

        internal static Card LastRiff(Game g, Controller c) =>
            g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition())
                .Where(def => def != null && def[FinaleRules.RiffTag] > 0)
                .LastOrDefault();

        internal static void RunLastRiffIfFinale(Game g, Controller c, IEntity s)
        {
            if (c[FestivalHandRules.RiffStopperDepth] > 0) return;
            if (!FinaleRules.IsActive(s)) return;
            var riff = LastRiff(g, c);
            if (riff == null) return;
            c[FestivalHandRules.RiffStopperDepth]++;
            var stopper = Enchantment.GetInstance(c, s as IPlayable, c, Cards.FromId("ETC_363e2"));
            try
            {
                var copy = (Spell)Entity.FromCard(c, riff, new EntityData { [GameTag.CREATOR] = s.Id });
                copy[FinaleRules.CapturedFinale] = 1; // Replayed Riff never chains Finale again.
                AutoPlayRules.Play(copy, s);
            }
            finally
            {
                stopper.Remove();
                c[FestivalHandRules.RiffStopperDepth]--;
            }
        }
    }
}
