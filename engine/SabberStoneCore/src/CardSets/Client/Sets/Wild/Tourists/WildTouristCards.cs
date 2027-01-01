// SPDX-License-Identifier: AGPL-3.0-only
// Perils in Paradise / Traveling Travel Agency: the 13 Tourist legendaries.
// Card behavior cross-checked against OpenHS-Server (commit 0907834, IslandCardsGenHs2-5.cs)
// and ChronoClash (commit 461a3e62fc, RemixTourists.cs and RemixPerilsThird.cs); see NOTICE.
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Tourists
{
    internal static class WildTouristCards
    {
        private const int ScenicVistaDbfId = 107900;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
                configure?.Invoke(card);
            });

            // VAC_336 — Maestra, Mask Merchant (Rogue -> Warlock)
            // Warlock Tourist. Battlecry: Discover a Hero card from the past (from another class).
            Add(107764, "VAC_336", card => card.Power.PowerTask = new DecisionBattlecryTask("wild/VAC_336/v1",
                new DiscoverThenContinueTask(MaestraHeroOffers, MarkDiscover),
                new CustomTask(DeliverDiscoverToHand)));

            // VAC_340 — Hamm, the Hungry (Warrior -> Druid)
            // Druid Tourist. Taunt. At the end of your turn, eat a minion in the enemy's deck to gain +2/+2.
            Add(107770, "VAC_340", card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion hamm) || hamm.Zone != c.BoardZone || hamm.IsDead || hamm.ToBeDestroyed) return;
                    var minions = c.Opponent.DeckZone.Where(p => p is Minion).ToArray();
                    if (minions.Length == 0) return;
                    if (minions.Length > 1) g.OnRandomHappened(true);
                    var eaten = minions[g.Random.Next(minions.Length)];
                    if (!BadlandsDestructionRules.DestroyInZone(eaten, c.Opponent.DeckZone)) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_340e"), hamm, hamm);
                })
            });
            Add(109193, "VAC_340e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)));

            // VAC_413 — Ranger Gilly (Hunter -> Warrior)
            // Warrior Tourist. At the end of your turn, get a 2/3 Crocolisk. Deathrattle: Give all minions in your hand +2/+3.
            Add(106638, "VAC_413", card =>
            {
                card.Power.Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddCardTo("VAC_413t", EntityType.HAND)
                };
                card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var minion in c.HandZone.Where(p => p is Minion).ToArray())
                        Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_413e3"), (IPlayable)s, minion);
                });
            });
            Add(113343, "VAC_413t");
            Add(111676, "VAC_413e3", card => card.Power.Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)));

            // VAC_424 — Raylla, Sand Sculptor (Mage -> Paladin)
            // Paladin Tourist. After you cast a spell, summon a random 2-Cost minion and give it Divine Shield.
            Add(107187, "VAC_424", card => card.Power.Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if ((t ?? g.CurrentEventData?.EventSource as IPlayable) is Spell spell && spell.IsCountered) return;
                    if (c.BoardZone.IsFull) return;
                    var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c).All
                        .Where(x => x.Type == CardType.MINION && x.Cost == 2).ToArray();
                    if (pool.Length == 0) return;
                    if (pool.Length > 1) g.OnRandomHappened(true);
                    var chosen = pool[g.Random.Next(pool.Length)];
                    var summoned = (Minion)Entity.FromCard(c, chosen, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    int position = s is Minion me && me.Zone == c.BoardZone ? me.ZonePosition + 1 : -1;
                    Generic.SummonBlock.Invoke(g, summoned, position, s);
                    if (summoned.Zone == c.BoardZone && !summoned.IsDead && !summoned.ToBeDestroyed)
                        summoned.HasDivineShield = true;
                })
            });

            // VAC_437 — Buttons (Death Knight -> Shaman)
            // Shaman Tourist. Battlecry: Draw a spell of each spell school.
            Add(107926, "VAC_437", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var schools = c.DeckZone
                    .Where(p => p is Spell && p[GameTag.SPELL_SCHOOL] > 0)
                    .Select(p => p[GameTag.SPELL_SCHOOL])
                    .Distinct()
                    .OrderBy(school => school)
                    .ToList();
                if (schools.Count > 1) g.OnRandomHappened(true);
                while (schools.Count > 0 && g.State == State.RUNNING)
                {
                    int idx = g.Random.Next(schools.Count);
                    int school = schools[idx];
                    schools.RemoveAt(idx);
                    var matching = c.DeckZone.Where(p => p is Spell && p[GameTag.SPELL_SCHOOL] == school).ToArray();
                    if (matching.Length == 0) continue;
                    if (matching.Length > 1) g.OnRandomHappened(true);
                    Generic.Draw(c, matching[g.Random.Next(matching.Length)]);
                }
            }));

            // VAC_450 — Carefree Cookie (Shaman -> Demon Hunter)
            // Demon Hunter Tourist. After a friendly minion dies, summon a random minion that costs (1) more.
            Add(108965, "VAC_450", card => card.Power.Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.MINIONS,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion self) || self.Zone != c.BoardZone || self.IsDead || self.ToBeDestroyed) return;
                    var dead = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                    if (dead == null || dead.Id == self.Id || dead.Controller != c || c.BoardZone.IsFull) return;
                    int targetCost = dead.Card.Cost + 1;
                    var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c).All
                        .Where(x => x.Type == CardType.MINION && x.Cost == targetCost).ToArray();
                    if (pool.Length == 0) return;
                    if (pool.Length > 1) g.OnRandomHappened(true);
                    var chosen = pool[g.Random.Next(pool.Length)];
                    var summoned = (Minion)Entity.FromCard(c, chosen, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Generic.SummonBlock.Invoke(g, summoned, -1, s);
                })
            });

            // VAC_501 — Aranna, Thrill Seeker (Demon Hunter -> Priest)
            // Priest Tourist. Damage your hero takes on your turn is redirected to a random enemy.
            Add(105540, "VAC_501", card => CombatRules.DeclareHeroDamageRedirect(card));

            // VAC_503 — Summoner Darkmarrow (Warlock -> Death Knight)
            // Death Knight Tourist. Your Deathrattles trigger twice. After you play a Deathrattle minion, destroy it.
            Add(105543, "VAC_503", card =>
            {
                card.Power.Aura = new Aura(AuraType.CONTROLLER,
                    new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.SET, 1));
                card.Power.Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var played = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                        if (played == null || played.Id == s.Id || !played.HasDeathrattle) return;
                        if (played.Zone == c.BoardZone && !played.IsDead && !played.ToBeDestroyed)
                            played.Destroy();
                    })
                };
            });
            Add(115552, "VAC_503e");

            // VAC_507 — Sunsapper Lynessa (Paladin -> Rogue)
            // Rogue Tourist. Your spells that cost (2) or less cast twice.
            Add(105682, "VAC_507", card => RepeatRules.Declare(card, RepeatRules.TwoOrLess));
            Add(105683, "VAC_507e");

            // VAC_519 — Mistah Vistah (Druid -> Mage) & VAC_519t3 — Scenic Vista
            // Mage Tourist. Battlecry: In 3 turns, replay every spell you've cast between now and then.
            Add(105893, "VAC_519", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (c.SecretZone.IsFull) return;
                var vista = (Spell)Entity.FromCard(c, Cards.FromId("VAC_519t3"), new EntityData
                {
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                ObjectiveRules.Install(vista);
            }));
            register(ScenicVistaDbfId, "VAC_519t3", card =>
            {
                ObjectiveRules.Declare(card, 3, new CustomTask(ReplayScenicVista));
                card.Power.Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Spell vista) || vista.Zone != c.SecretZone) return;
                        var cast = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Spell;
                        if (cast == null || cast.IsCountered) return;
                        PayloadRules.StoreCard(vista, ScenicVistaDbfId, cast.Card, 0);
                    })
                };
            });

            // VAC_957 — Chillin' Vol'jin (Priest -> Hunter)
            // Hunter Tourist. Battlecry: Choose 2 minions. Swap their stats.
            Add(108887, "VAC_957", card => card.Power.PowerTask = new DecisionBattlecryTask("wild/VAC_957/v1",
                new SelectEntityThenContinueTask(new SelectorSpec(
                    SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION,
                    groupKey: "vac957-swap", excludeSource: true, minimumCandidates: 2,
                    ifEmpty: EmptySelectorAction.StopRecipe)),
                new SelectEntityThenContinueTask(new SelectorSpec(
                    SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION,
                    groupKey: "vac957-swap", excludeSource: true, excludeEarlierPicks: true,
                    ifEmpty: EmptySelectorAction.StopRecipe)),
                new CustomTask(SwapVoljinTargets)));
            Add(116212, "VAC_957e", card => card.Power.Enchant =
                new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true });

            // WORK_013 — Turbulus (Shaman -> Hunter)
            // Hunter Tourist. Battlecry: Give +1/+1 to all other Battlecry minions in your hand, deck, and battlefield.
            Add(110765, "WORK_013", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var targets = c.HandZone.Concat(c.DeckZone).Concat(c.BoardZone.Interactable)
                    .Where(p => p is Minion && p.Id != s.Id && (p.Card[GameTag.BATTLECRY] > 0 || p[GameTag.BATTLECRY] > 0))
                    .ToArray();
                foreach (var minion in targets)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_013e"), (IPlayable)s, minion);
            }));
            Add(110766, "WORK_013e", card => card.Power.Enchant = new Enchant(Effects.AttackHealth_N(1)));

            // WORK_063 — Portalmancer Skyla (Mage -> Rogue)
            // Rogue Tourist. Battlecry: Swap the Costs of the lowest and highest Cost spells in your hand.
            Add(110965, "WORK_063", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var spells = c.HandZone.Where(p => p is Spell).ToArray();
                if (spells.Length < 2) return;
                int lowCost = spells.Min(p => p.Cost);
                int highCost = spells.Max(p => p.Cost);
                if (lowCost == highCost) return;
                var lows = spells.Where(p => p.Cost == lowCost).ToArray();
                var highs = spells.Where(p => p.Cost == highCost).ToArray();
                if (lows.Length > 1 || highs.Length > 1) g.OnRandomHappened(true);
                var lo = lows[g.Random.Next(lows.Length)];
                var hi = highs[g.Random.Next(highs.Length)];
                Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_063e"), (IPlayable)s, lo, highCost);
                Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_063e"), (IPlayable)s, hi, lowCost);
            }));
            Add(113336, "WORK_063e", card => card.Power.Enchant =
                new Enchant(Effects.SetCost(0)) { UseScriptTag = true });
        }

        private static Card[] MaestraHeroOffers(Game game, Controller owner, IEntity source, TaskStack stack)
        {
            var unlocked = GenerationBans.Unlocked(owner);
            IEnumerable<Card> sourceCards = Loader.CampaignFormats.Past != null
                ? (game.OfflinePools ?? OfflinePoolManifest.Active).Past.Select(OfflinePoolManifest.Definition)
                : Cards.All.Where(c => c.Collectible && c.Implemented && !StandardSets.CollectibleIds.Contains(c.Id));
            var candidates = sourceCards
                .Where(c => c != null && c.Collectible && c.Implemented && c.Type == CardType.HERO && c.Cost > 0
                    && c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID
                    && !CardClassRules.IsAllowedInDeck(c, owner.HeroClass)
                    && !GenerationBans.Banned(c, unlocked))
                .Distinct(CardIdentity.Comparer)
                .OrderBy(c => c.AssetId)
                .ToArray();
            if (candidates.Length > 3) game.OnRandomHappened(true);
            return DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            var choice = source.Controller.Choice;
            if (choice != null && choice.HistoryDiscoverId == 0)
                source.Game.Facts.MarkDiscover(choice);
        }

        private static void DeliverDiscoverToHand(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            var pick = stack?.Playables?.LastOrDefault();
            if (pick != null && pick.Zone == owner.SetasideZone)
                Generic.AddHandPhase(owner, owner.SetasideZone.Remove(pick));
        }

        private static void ReplayScenicVista(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Spell vista)) return;
            vista.ActivatedTrigger?.Remove();
            var recorded = PayloadRules.Entries(vista, ScenicVistaDbfId);
            foreach (var entry in recorded)
            {
                var card = entry.Card;
                PayloadRules.Remove(entry);
                if (game.State != State.RUNNING) continue;
                var copy = (Spell)Entity.FromCard(owner, card, new EntityData
                {
                    [GameTag.CREATOR] = vista.Id,
                    [GameTag.DISPLAYED_CREATOR] = vista.Id
                });
                new PlayTask(PlayType.SPELL, randTarget: true).Process(game, owner, vista, null,
                    new TaskStack { Playables = new List<IPlayable> { copy } });
                game.DeathProcessingAndAuraUpdate();
            }
        }

        private static void SwapVoljinTargets(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            var selected = game.Resolution.CurrentEffect?.SelectedInGroup;
            Minion[] picks = selected != null && selected.Length == 2
                ? selected.Select(id => game.IdEntityDic.TryGetValue(id, out var e) ? e as Minion : null)
                    .Where(m => m != null && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed)
                    .Distinct().ToArray()
                : (stack?.Playables?.OfType<Minion>()
                    .Where(m => m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed)
                    .Distinct().Take(2).ToArray() ?? Array.Empty<Minion>());
            if (picks.Length != 2) return;
            int a1 = picks[0].AttackDamage, h1 = picks[0].Health;
            int a2 = picks[1].AttackDamage, h2 = picks[1].Health;
            var swapCard = Cards.FromId("VAC_957e");
            Generic.AddEnchantmentBlock(game, swapCard, (IPlayable)source, picks[0], a2, h2);
            Generic.AddEnchantmentBlock(game, swapCard, (IPlayable)source, picks[1], a1, h1);
        }
    }
}
