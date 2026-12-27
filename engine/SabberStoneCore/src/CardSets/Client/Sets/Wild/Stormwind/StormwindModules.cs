using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind
{
    internal static class StormwindModules
    {
        internal const int SchoolArcane = 1;
        internal const int SchoolFire = 2;
        internal const int SchoolFrost = 3;
        internal const int SchoolNature = 4;
        internal const int SchoolHoly = 5;
        internal const int SchoolShadow = 6;
        internal const int SchoolFel = 7;

        internal const GameTag RepeatDepthTag = (GameTag)33079;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            StormwindQuestlines.Apply(register);
            StormwindTradeAndMounts.Apply(register);
            StormwindClassCardsA.Apply(register);
            StormwindClassCardsB.Apply(register);
            StormwindNeutralCards.Apply(register);
        }

        internal static void Reg(Action<int, string, Action<Card>> register, int dbfId, string id,
            Action<Card> configure = null)
        {
            register(dbfId, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
        }

        internal static void RegEnchant(Action<int, string, Action<Card>> register, int dbfId, string id,
            params IEffect[] effects)
        {
            Reg(register, dbfId, id, card => card.Power = new Power { Enchant = new Enchant(effects) });
        }

        internal static void RegOneTurnEnchant(Action<int, string, Action<Card>> register, int dbfId, string id,
            params IEffect[] effects)
        {
            Reg(register, dbfId, id, card => card.Power = new Power
            {
                Enchant = new Enchant(effects) { IsOneTurnEffect = true }
            });
        }

        internal static Dictionary<PlayReq, int> Reqs(params PlayReq[] reqs)
        {
            var dict = new Dictionary<PlayReq, int>(reqs.Length);
            foreach (var r in reqs)
                dict[r] = r == PlayReq.REQ_NUM_MINION_SLOTS ? 1 : 0;
            return dict;
        }

        internal static Dictionary<PlayReq, int> ReqsWithRace(Race race, params PlayReq[] reqs)
        {
            var dict = Reqs(reqs);
            dict[PlayReq.REQ_TARGET_WITH_RACE] = (int)race;
            return dict;
        }

        internal static bool IsSchool(Card card, int school) =>
            card != null && card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == school;

        internal static bool IsSchool(IPlayable p, int school) => p is Spell && IsSchool(p.Card, school);

        internal static bool IsPirate(Card card) => card != null && card.IsRace(Race.PIRATE);
        internal static bool IsPirate(IPlayable p) => p != null && IsPirate(p.Card);
        internal static bool IsSI7(Card card) => card?.Name != null && card.Name.IndexOf("SI:7", StringComparison.Ordinal) >= 0;
        internal static bool HasOverload(Card card) => card != null && card.HasOverload;
        internal static bool PlayedHadOverload(IPlayable played)
        {
            if (played?.Card == null) return false;
            if (played.Card.HasOverload) return true;
            if (!played.ChooseOne || played.ChooseOnePlayables == null) return false;
            var c = played.Controller;
            if (Generic.UsesChooseBoth(played, c))
                return played.ChooseOnePlayables.Any(b => b != null && b.Card.HasOverload);
            int subOption = 0;
            for (int i = c.PlayHistory.Count - 1; i >= 0; i--)
                if (c.PlayHistory[i].SourceId == played.Id) { subOption = c.PlayHistory[i].SubOption; break; }
            return subOption > 0 && subOption <= played.ChooseOnePlayables.Length
                && played.ChooseOnePlayables[subOption - 1]?.Card.HasOverload == true;
        }
        internal static bool PlayEntryHadOverload(Controller c, PlayHistoryEntry entry)
        {
            if (entry.SourceCard == null) return false;
            if (entry.SourceCard.HasOverload) return true;
            if (!entry.SourceCard.ChooseOne) return false;
            var branches = Loader.ChooseOneOptions.Resolve(entry.SourceCard);
            if (branches == null || branches.Length == 0) return false;
            if (entry.SubOption > 0 && entry.SubOption <= branches.Length)
                return branches[entry.SubOption - 1]?.HasOverload == true;
            return entry.SubOption <= 0 && branches.Any(b => b != null && b.HasOverload);
        }
        internal static bool IsDeathrattleMinion(Card card) => card != null && card.Type == CardType.MINION && card[GameTag.DEATHRATTLE] > 0;
        internal static bool IsBattlecryMinion(Card card) => card != null && card.Type == CardType.MINION && card[GameTag.BATTLECRY] > 0;
        internal static bool HasBattlecry(Card card) => card != null && card[GameTag.BATTLECRY] > 0
            && (card.Type == CardType.MINION || card.Type == CardType.WEAPON || card.Type == CardType.HERO);

        internal static IPlayable DrawMatching(Game game, Controller c, Func<IPlayable, bool> predicate)
        {
            var matches = c.DeckZone.Where(predicate).ToList();
            if (matches.Count == 0) return null;
            var picked = matches[game.Random.Next(matches.Count)];
            return Generic.Draw(c, picked);
        }

        internal static void Give(Game g, IEntity source, IPlayable target, string enchantId,
            int num1 = 0, int num2 = 0, int reference = 0)
        {
            if (target == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), source as IPlayable, target, num1, num2, reference);
        }

        internal static void GiveAll(Game g, IEntity source, IEnumerable<IPlayable> targets, string enchantId)
        {
            foreach (var target in targets.ToList())
                Give(g, source, target, enchantId);
        }

        internal static void BuffRandomInHand(Game g, Controller c, IEntity s, Func<IPlayable, bool> filter, string enchantId)
        {
            var candidates = c.HandZone.Where(filter).ToList();
            if (candidates.Count == 0) return;
            Give(g, s, candidates[g.Random.Next(candidates.Count)], enchantId);
        }

        internal static void LoseDurability(IEntity weaponSource)
        {
            if (weaponSource is Weapon w && w == w.Controller.Hero?.Weapon && w.Durability > 0)
            {
                w.Damage++;
                if (w.Durability <= 0)
                    w.Destroy();
            }
        }

        internal static List<Card> FriendlyDeadMinions(Game g, Controller c, Func<MinionDiedFact, bool> predicate = null)
        {
            var result = new List<Card>();
            foreach (var f in g.HistoryFacts.Query.Events<MinionDiedFact>())
            {
                if (f.ControllerId != c.Id || !f.DefinitionKnown) continue;
                if (predicate != null && !predicate(f)) continue;
                result.Add(f.Definition.ReadDefinition());
            }
            return result;
        }

        internal static void UnlockOverload(Controller c)
        {
            c.OverloadLocked = 0;
            c.OverloadOwed = 0;
        }

        internal static int UnlockOverloadCount(Controller c)
        {
            int total = c.OverloadLocked + c.OverloadOwed;
            c.OverloadLocked = 0;
            c.OverloadOwed = 0;
            return total;
        }

        internal static IPlayable AddToHand(Controller c, Card card, int creatorId = 0, bool golden = false)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var data = new EntityData { [GameTag.ZONE] = (int)Zone.HAND };
            if (creatorId != 0)
            {
                data[GameTag.CREATOR] = creatorId;
                data[GameTag.DISPLAYED_CREATOR] = creatorId;
            }
            if (golden) data[GameTag.PREMIUM] = 1;
            var entity = Entity.FromCard(c, card, data);
            Generic.AddHandPhase(c, entity);
            return entity;
        }

        internal static Minion Summon(Game g, Controller c, Card card, IEntity source, int pos = -1, EntityData extra = null)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(c, card, extra);
            Generic.SummonBlock(g, minion, pos, source);
            return minion;
        }

        internal static Card RandomPoolCard(Game g, Controller c, IEntity source, PoolDestination dest, Func<Card, bool> predicate)
        {
            var pool = Cards.RandomPool(g, dest, source, c);
            var candidates = pool.All.Where(x => x.Implemented && predicate(x)).ToArray();
            if (candidates.Length == 0) return null;
            g.OnRandomHappened(true);
            return candidates[g.Random.Next(candidates.Length)];
        }

        internal static Card[] PickDistinct(Game g, IEnumerable<Card> pool, int count)
        {
            var list = new List<Card>();
            var seen = new HashSet<int>();
            foreach (var card in pool)
                if (card != null && seen.Add(card.Identity))
                    list.Add(card);
            var picked = new List<Card>(Math.Min(count, list.Count));
            while (picked.Count < count && list.Count > 0)
            {
                int idx = g.Random.Next(list.Count);
                picked.Add(list[idx]);
                list.RemoveAt(idx);
            }
            return picked.ToArray();
        }

        internal static void ForceAttack(Game g, Minion attacker, ICharacter defender)
        {
            if (attacker == null || defender == null) return;
            if (attacker.Zone != attacker.Controller.BoardZone || attacker.IsDead || attacker.ToBeDestroyed || attacker.AttackDamage <= 0) return;
            if (defender is Minion dm && (dm.Zone != dm.Controller.BoardZone || dm.IsDead || dm.ToBeDestroyed || dm.Untouchable)) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, attacker.Controller, attacker, defender);
        }

        internal static int PlayedCostOf(Game g, IPlayable played)
        {
            if (played == null) return 0;
            var fact = g.HistoryFacts.Query.Events<CardPlayedFact>(g.HistoryFacts.Query.ThisTurn)
                .LastOrDefault(f => f.EntityId == played.Id);
            return fact != null ? fact.PaidCost : played.Cost;
        }

        internal static bool HeroTookDamageThisTurn(Game g, Controller c)
        {
            if (c.Hero.DamageTakenThisTurn > 0) return true;
            return g.HistoryFacts.Query.Events<DamageResolvedHistoryFact>(g.HistoryFacts.Query.ThisTurn)
                .Any(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Id && f.Amount > 0);
        }

        internal static int HeroDamageTakenThisTurn(Game g, Controller c)
        {
            int sum = 0;
            foreach (var f in g.HistoryFacts.Query.Events<DamageResolvedHistoryFact>(g.HistoryFacts.Query.ThisTurn))
                if (f.VictimType == CardType.HERO && f.VictimControllerId == c.Id && f.Amount > 0)
                    sum += f.Amount;
            return Math.Max(sum, c.Hero.DamageTakenThisTurn);
        }

        internal static void CastAutoSpell(Game g, Controller c, IEntity source, Card spellCard,
            bool enemiesIfPossible = false, ICharacter forcedTarget = null)
        {
            if (spellCard == null || spellCard.Type != CardType.SPELL || !spellCard.Implemented) return;
            var spell = (Spell)Entity.FromCard(c, spellCard);
            int chooseOne = 0;
            ICharacter chosenTarget = null;
            if (spell.ChooseOne && spell.ChooseOnePlayables.Length > 0)
                chooseOne = g.Random.Next(1, spell.ChooseOnePlayables.Length + 1);
            var profile = Generic.SpellTargetingProfile(spell, chooseOne);
            bool lockedTarget = forcedTarget != null;
            if (lockedTarget)
            {
                chosenTarget = forcedTarget;
            }
            else if (profile.Card.PlayRequirements != null && profile.Card.PlayRequirements.Count > 0)
            {
                var legal = profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
                if (legal.Length > 0)
                {
                    if (enemiesIfPossible)
                    {
                        var enemies = legal.Where(x => x.Controller != c).ToArray();
                        if (enemies.Length > 0) legal = enemies;
                    }
                    chosenTarget = legal[g.Random.Next(legal.Length)];
                }
                else if (profile.Card.MustHaveTargetToPlay)
                {
                    return;
                }
            }
            if (chosenTarget != null) spell.CardTarget = chosenTarget.Id;
            g.TaskQueue.StartEvent();
            Generic.CastAutomaticSpell(c, g, spell, chosenTarget, chooseOne, lockedTarget: lockedTarget);
            g.DeathProcessingAndAuraUpdate();
            g.TaskQueue.EndEvent();
            while (c.Choice != null)
            {
                g.TaskQueue.StartEvent();
                Generic.ChoicePick(c, g, c.Choice.Choices[g.Random.Next(c.Choice.Choices.Count)]);
                g.ProcessTasks();
                g.TaskQueue.EndEvent();
            }
        }

        internal static void RepeatBattlecry(Game g, Controller c, IEntity source, Card card)
        {
            if (card == null || card.Power?.PowerTask == null || c[RepeatDepthTag] >= 3) return;
            IPlayable target = null;
            if (card.PlayRequirements != null && card.PlayRequirements.Count > 0)
            {
                var probe = Entity.FromCard(c, card);
                var valid = probe.ValidPlayTargets.Where(x => x.Id != source.Id && probe.IsValidPlayTarget(x)).ToArray();
                if (valid.Length > 0) target = valid[g.Random.Next(valid.Length)];
                else if (card.MustHaveTargetToPlay) return;
            }
            c[RepeatDepthTag] = c[RepeatDepthTag] + 1;
            try
            {
                if (card.Power.PowerTask is DecisionBattlecryTask dbt)
                {
                    int prev = c[Generic.AutomaticDecisionTag];
                    c[Generic.AutomaticDecisionTag] = 1;
                    try
                    {
                        g.Resolution.RunAutomaticEffect(g, dbt.Recipe.RecipeKey, c, source, target, new TaskStack());
                    }
                    finally { c[Generic.AutomaticDecisionTag] = prev; }
                }
                else
                {
                    card.Power.PowerTask.Process(g, c, source, target);
                }
            }
            finally
            {
                if (c[RepeatDepthTag] > 1) c[RepeatDepthTag] = c[RepeatDepthTag] - 1;
                else c.NativeTags.Remove(RepeatDepthTag);
            }
        }

        internal static void CastSpellFromHand(Game g, Controller c, IEntity source, Spell spell)
        {
            if (spell == null || spell.Zone != c.HandZone) return;
            using (var cast = g.Facts.Cast(spell, HistoryCastKind.Effect))
            {
                cast.AllowBodyClaim = true;
                new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, spell, null,
                    new TaskStack { Playables = new List<IPlayable> { spell } });
                cast.Complete();
            }
        }

        internal static void TriggerDeathrattleOf(Game g, Controller c, IPlayable entity)
        {
            if (entity == null || (entity is Minion m && m.IsSilenced) || entity.Card?.Power?.DeathrattleTask == null) return;
            bool ownEvent = g.TaskQueue.CurrentTask == null;
            if (ownEvent) g.TaskQueue.StartEvent();
            entity.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
            if (ownEvent)
            {
                g.ProcessTasks();
                g.TaskQueue.EndEvent();
            }
        }
    }
}
