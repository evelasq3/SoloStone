using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind.StormwindModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind
{
    internal static class StormwindClassCardsA
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ApplyDemonHunter(register);
            ApplyDruid(register);
            ApplyHunter(register);
            ApplyMage(register);
            ApplyPaladin(register);
        }

        // ================================================================ DEMON HUNTER (10)
        private static void ApplyDemonHunter(Action<int, string, Action<Card>> register)
        {
            // Crow's Nest Lookout (DED_507) — Battlecry: Deal 2 damage to the left and right-most enemy minions.
            Reg(register, 65609, "DED_507", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var left = c.Opponent.BoardZone.FirstInteractable;
                        var right = c.Opponent.BoardZone.LastInteractable;
                        if (left != null) Generic.DamageCharFunc((IPlayable)s, left, 2, false);
                        if (right != null && right != left) Generic.DamageCharFunc((IPlayable)s, right, 2, false);
                    })
                };
            });

            // Proving Grounds (DED_508) — Summon two minions from your deck. They fight!
            Reg(register, 65610, "DED_508", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var fighters = new List<Minion>();
                        for (int i = 0; i < 2; i++)
                        {
                            if (c.BoardZone.IsFull) break;
                            var deck = c.DeckZone.OfType<Minion>().ToList();
                            if (deck.Count == 0) break;
                            var m = deck[g.Random.Next(deck.Count)];
                            c.DeckZone.Remove(m);
                            Generic.SummonBlock(g, m, -1, s);
                            if (m.Zone == c.BoardZone) fighters.Add(m);
                        }
                        if (fighters.Count == 2) ForceAttack(g, fighters[0], fighters[1]);
                    })
                };
            });

            // Irebound Brute (SW_037) — Taunt. Costs (1) less for each card drawn this turn.
            Reg(register, 64373, "SW_037", card =>
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsDrawnThisTurn) });
            RegEnchant(register, 64378, "SW_037e", Effects.ReduceCost(1));

            // Fel Barrage (SW_040) — Deal $2 damage to the lowest Health enemy, twice.
            Reg(register, 64393, "SW_040", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            var enemies = c.Opponent.BoardZone.Interactable
                                .Where(m => !m.IsDead && !m.ToBeDestroyed)
                                .Cast<ICharacter>()
                                .Append(c.Opponent.Hero).ToList();
                            int low = enemies.Min(e => e.Health);
                            var lowest = enemies.Where(e => e.Health == low).ToList();
                            Generic.DamageCharFunc((IPlayable)s, lowest[g.Random.Next(lowest.Count)], 2, true);
                        }
                    })
                };
            });

            // Sigil of Alacrity (SW_041) — At the start of your next turn, draw a card and reduce its Cost by (1).
            Reg(register, 64394, "SW_041", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask(SigilOfAlacrityTrigger)
                    }
                };
            });
            RegEnchant(register, 71167, "SW_041e2", Effects.ReduceCost(1));

            // Felgorger (SW_043) — Battlecry: Draw a Fel spell. Reduce its Cost by (2).
            Reg(register, 64396, "SW_043", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = DrawMatching(g, c, p => IsSchool(p, SchoolFel));
                        if (drawn != null && drawn.Zone == c.HandZone)
                            Give(g, s, drawn, "SW_043e");
                    })
                };
            });
            RegEnchant(register, 64399, "SW_043e", Effects.ReduceCost(2));

            // Jace Darkweaver (SW_044) — Battlecry: Cast all Fel spells you've played this game (targets enemies if possible).
            Reg(register, 64397, "SW_044", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var felSpells = g.HistoryFacts.Query.Events<CardPlayedFact>()
                            .Where(f => f.ControllerId == c.Id && f.CardType == CardType.SPELL && f.SpellSchool == SchoolFel && f.DefinitionKnown)
                            .Select(f => f.Definition.ReadDefinition())
                            .ToList();
                        foreach (var spellCard in felSpells)
                            CastAutoSpell(g, c, s, spellCard, enemiesIfPossible: true);
                    })
                };
            });

            // Metamorfin (SW_451) — Taunt. Battlecry: If you've cast a Fel spell this turn, gain +2/+2.
            Reg(register, 64629, "SW_451", card =>
            {
                card.PoweredUpWhen(CastFelThisTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (CastSchoolThisTurn(g, c, SchoolFel))
                            Give(g, s, (IPlayable)s, "SW_451e");
                    })
                };
            });
            RegEnchant(register, 64664, "SW_451e", Effects.AttackHealth_N(2));

            // Chaos Leech (SW_452) — Lifesteal. Deal $3 damage to a minion. Outcast: Deal $5 instead.
            Reg(register, 64665, "SW_452", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m)
                            Generic.DamageCharFunc((IPlayable)s, m, OutcastRules.PlayedFromEdge((IPlayable)s) ? 5 : 3, true);
                    })
                };
            });

            // Lion's Frenzy (SW_454) — Has Attack equal to the number of cards you've drawn this turn.
            Reg(register, 64688, "SW_454", card =>
                card.Power = new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => p.Controller.NumCardsDrawnThisTurn, applyAttackToWeapon: true) });
        }

        private static bool CastFelThisTurn(IPlayable p) => CastSchoolThisTurn(p.Game, p.Controller, SchoolFel);

        private static bool CastSchoolThisTurn(Game g, Controller c, int school) =>
            g.HistoryFacts.Query.Events<SpellCastFact>(g.HistoryFacts.Query.ThisTurn)
                .Any(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool == school);

        // ================================================================ DRUID (9)
        private static void ApplyDruid(Action<int, string, Action<Card>> register)
        {
            // Druid of the Reef (DED_001) — Choose One - Transform into a 3/1 Shark with Rush; or a 1/3 Turtle with Taunt.
            ChooseOneOptions.Overrides["DED_001"] = new[] { "DED_001a", "DED_001b" };
            Reg(register, 65580, "DED_001", card =>
                card.Power = new Power { PowerTask = new TransformTask("DED_001c", EntityType.SOURCE) });
            Reg(register, 65581, "DED_001a", card =>
                card.Power = new Power { PowerTask = new TransformTask("DED_001at", EntityType.SOURCE) });
            Reg(register, 65582, "DED_001b", card =>
                card.Power = new Power { PowerTask = new TransformTask("DED_001bt", EntityType.SOURCE) });
            Reg(register, 65586, "DED_001at");
            Reg(register, 65587, "DED_001bt");
            Reg(register, 65588, "DED_001c");

            // Jerry Rig Carpenter (DED_003) — Battlecry: Draw a Choose One spell and split it.
            Reg(register, 65584, "DED_003", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = DrawMatching(g, c, p => p is Spell && p.Card.ChooseOne);
                        if (drawn == null || drawn.Zone != c.HandZone) return;
                        var options = drawn.ChooseOnePlayables;
                        if (options == null || options.Length == 0) return;
                        c.HandZone.Remove(drawn);
                        c.SetasideZone.Add(drawn);
                        foreach (var opt in options)
                            AddToHand(c, opt.Card, s.Id);
                    })
                };
            });

            // Oracle of Elune (SW_419) — After you play a minion that costs (2) or less, summon a copy of it.
            Reg(register, 64201, "SW_419", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (!(played is Minion m) || m.Id == s.Id || m.Zone != c.BoardZone || m.ToBeDestroyed || c.BoardZone.IsFull) return;
                            if (PlayedCostOf(g, m) > 2) return;
                            Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true);
                        })
                    }
                };
            });

            // Sow the Soil (SW_422) — Choose One - Give your minions +1 Attack; or Summon a 2/2 Treant.
            ChooseOneOptions.Overrides["SW_422"] = new[] { "SW_422b", "SW_422a" };
            Reg(register, 64236, "SW_422", card =>
            {
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("SW_422e", EntityType.MINIONS),
                        new SummonTask("SW_422t", SummonSide.SPELL))
                };
            });
            Reg(register, 65545, "SW_422a", card =>
                card.Power = new Power { PowerTask = new SummonTask("SW_422t", SummonSide.SPELL) });
            Reg(register, 65546, "SW_422b", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_422e", EntityType.MINIONS) });
            RegEnchant(register, 64237, "SW_422e", Effects.Attack_N(1));
            Reg(register, 68188, "SW_422t");

            // Park Panther (SW_431) — Rush. Whenever this attacks, give your hero +3 Attack this turn.
            Reg(register, 64337, "SW_431", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("SW_431e", EntityType.HERO)
                    }
                };
            });
            RegOneTurnEnchant(register, 65505, "SW_431e", Effects.Attack_N(3));

            // Wickerclaw (SW_436) — After your hero gains Attack, this minion gains +2 Attack.
            QuestRules.RegisterHeroAttackListener(64384, (listener, delta) =>
            {
                if (listener is Minion m && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed)
                    Give(m.Game, m, m, "SW_436e");
            });
            Reg(register, 64384, "SW_436");
            RegEnchant(register, 64389, "SW_436e", Effects.Attack_N(2));

            // Composting (SW_437) — Give your minions "Deathrattle: Draw a card."
            Reg(register, 64385, "SW_437", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_437e", EntityType.MINIONS) });
            Reg(register, 65544, "SW_437e", card =>
                card.Power = new Power { DeathrattleTask = new DrawTask() });

            // Vibrant Squirrel (SW_439) — tokens SW_439t & SW_439t2 already registered in Core!
            Reg(register, 64388, "SW_439", VibrantSquirrel.Configure);

            // Sheldras Moontree (SW_447) — Battlecry: The next 3 spells you draw are Cast When Drawn.
            Reg(register, 64439, "SW_447", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_447e", EntityType.CONTROLLER) });
            Reg(register, 64440, "SW_447e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsSpell,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (!(drawn is Spell spell) || spell.Zone != c.HandZone) return;
                            e[GameTag.TAG_SCRIPT_DATA_NUM_1] = e[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                            if (e[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 3) e.Remove();
                            CastSpellFromHand(g, c, s, spell);
                            Generic.Draw(c);
                        })
                    }
                };
            });
            Reg(register, 76266, "SW_447e2");
        }

        // ================================================================ HUNTER (9)
        private static void ApplyHunter(Action<int, string, Action<Card>> register)
        {
            // Defias Blastfisher (DED_007) — Battlecry: Deal 2 damage to a random enemy. Repeat for each of your Beasts.
            Reg(register, 65601, "DED_007", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int shots = 1 + c.BoardZone.CountInteractable(m => m.Card.IsRace(Race.BEAST));
                        for (int i = 0; i < shots; i++)
                        {
                            var enemies = c.Opponent.BoardZone.Interactable
                                .Where(m => !m.IsDead && !m.ToBeDestroyed)
                                .Cast<ICharacter>()
                                .Append(c.Opponent.Hero).ToList();
                            Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Count)], 2, false);
                        }
                    })
                };
            });

            // Monstrous Parrot (DED_008) — Battlecry: Get a copy of the last friendly Deathrattle minion that died.
            Reg(register, 65602, "DED_008", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var dead = FriendlyDeadMinions(g, c, f => f.HadDeathrattle || IsDeathrattleMinion(f.Definition.ReadDefinition()));
                        if (dead.Count > 0) AddToHand(c, dead[dead.Count - 1], s.Id);
                    })
                };
            });

            // Rats of Extraordinary Size (SW_320) — Summon seven 1/1 Rats. Any that can't fit go to hand with +4/+4.
            Reg(register, 64627, "SW_320", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ratCard = Cards.FromId("SW_455t");
                        for (int i = 0; i < 7; i++)
                        {
                            if (!c.BoardZone.IsFull)
                            {
                                Summon(g, c, ratCard, s);
                                continue;
                            }
                            if (c.HandZone.IsFull) break;
                            var rat = AddToHand(c, ratCard, s.Id);
                            if (rat != null) Give(g, s, rat, "SW_320e");
                        }
                    })
                };
            });
            RegEnchant(register, 64628, "SW_320e", Effects.AttackHealth_N(4));

            // Aimed Shot (SW_321) — Deal $3 damage. Your next Hero Power deals 2 more damage.
            Reg(register, 64631, "SW_321", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY));
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, true),
                        new AddEnchantmentTask("SW_321e", EntityType.HERO))
                };
            });
            Reg(register, 64632, "SW_321e", card =>
            {
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 2),
                    Trigger = new Trigger(TriggerType.INSPIRE)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // The Rat King (SW_323) — Rush. Deathrattle: Go Dormant. Revive after 5 friendly minions die.
            Reg(register, 64970, "SW_323", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.IsFull) return;
                        var sleeper = Summon(g, c, Cards.FromId("SW_323"), s);
                        if (sleeper != null && sleeper.Zone == c.BoardZone)
                            DormantRules.Make(sleeper, turns: null, conditionId: "SW_323e", source: s);
                    })
                };
            });
            Reg(register, 64982, "SW_323e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e) || !(e.Target is Minion king)) return;
                            int rem = e[GameTag.TAG_SCRIPT_DATA_NUM_1];
                            if (rem <= 0) rem = 5;
                            rem--;
                            e[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                            king[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                            if (rem <= 0) DormantRules.Awaken(king);
                        })
                    }
                };
            });

            // Rodent Nest (SW_455) — Deathrattle: Summon five 1/1 Rats.
            Reg(register, 64960, "SW_455", card =>
                card.Power = new Power { DeathrattleTask = new SummonTask("SW_455t", 5) });
            Reg(register, 64961, "SW_455t");

            // Leatherworking Kit (SW_457) — After three friendly Beasts die, draw a Beast and give it +1/+1. Lose 1 Durability.
            Reg(register, 64964, "SW_457", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.BEAST)),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            s[GameTag.TAG_SCRIPT_DATA_NUM_1] = s[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                            if (s[GameTag.TAG_SCRIPT_DATA_NUM_1] < 3) return;
                            s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                            var beast = DrawMatching(g, c, p => p.Card.IsRace(Race.BEAST));
                            if (beast != null && beast.Zone == c.HandZone) Give(g, s, beast, "SW_457e");
                            LoseDurability(s);
                        })
                    }
                };
            });
            RegEnchant(register, 71220, "SW_457e", Effects.AttackHealth_N(1));

            // Stormwind Piper (SW_459) — After this minion attacks, give your Beasts +1/+1.
            Reg(register, 64968, "SW_459", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                            GiveAll(g, s, c.BoardZone.Interactable.Where(m => m.Card.IsRace(Race.BEAST)), "SW_459e"))
                    }
                };
            });
            RegEnchant(register, 64969, "SW_459e", Effects.AttackHealth_N(1));

            // Devouring Swarm (SW_460) — Choose an enemy minion. Your minions attack it, then return any that die to your hand.
            Reg(register, 65044, "SW_460", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion prey)) return;
                        var swarm = c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                        var died = new List<Card>();
                        foreach (var m in swarm)
                        {
                            if (prey.Zone != c.Opponent.BoardZone || prey.IsDead || prey.ToBeDestroyed) break;
                            ForceAttack(g, m, prey);
                            if (m.IsDead || m.ToBeDestroyed || m.Zone == c.GraveyardZone)
                                died.Add(m.Card);
                        }
                        g.DeathProcessingAndAuraUpdate();
                        foreach (var deadCard in died) AddToHand(c, deadCard, s.Id);
                    })
                };
            });
        }

        // ================================================================ MAGE (11)
        private static void ApplyMage(Action<int, string, Action<Card>> register)
        {
            // Grey Sage Parrot (DED_515) — Battlecry: Repeat the last spell you've cast that costs (6) or more.
            Reg(register, 65682, "DED_515", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var last = g.HistoryFacts.Query.Events<SpellCastFact>()
                            .LastOrDefault(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                                && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown
                                && f.Definition.ReadDefinition().Cost >= 6);
                        if (last != null) CastAutoSpell(g, c, s, last.Definition.ReadDefinition());
                    })
                };
            });

            // Deepwater Evoker (DED_516) — Battlecry: Draw a spell. Gain Armor equal to its Cost.
            Reg(register, 65683, "DED_516", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = DrawMatching(g, c, p => p is Spell);
                        if (drawn != null && drawn.Cost > 0)
                            new ArmorTask(drawn.Cost).Process(g, c, s, null);
                    })
                };
            });

            // Arcane Overflow (DED_517) — Deal $8 damage to an enemy minion. Summon a Remnant with stats equal to the excess damage.
            Reg(register, 65684, "DED_517", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        Generic.DamageCharFunc((IPlayable)s, m, 8, true);
                        int excess = -m.Health;
                        if (excess <= 0 || c.BoardZone.IsFull) return;
                        var rem = (Minion)Entity.FromCard(c, Cards.FromId("DED_517t"));
                        rem.AttackDamage = excess;
                        rem.BaseHealth = excess;
                        Generic.SummonBlock(g, rem, -1, s);
                    })
                };
            });
            Reg(register, 69499, "DED_517t");

            // Celestial Ink Set (SW_001) — After you spend 5 Mana on spells, reduce the Cost of a spell in your hand by (5). Lose 1 Durability.
            Reg(register, 63673, "SW_001", card =>
            {
                card.ConsumesHistory = true;
                CostRules.RegisterWeaponSpellManaListener(63673, CelestialInkSetOnSpellMana);
            });
            RegEnchant(register, 63674, "SW_001e", Effects.ReduceCost(5));
            RegEnchant(register, 63675, "SW_001e2", Effects.ReduceCost(5));

            // First Flame (SW_108) — SW_108t already registered in Core!
            Reg(register, 64430, "SW_108", FirstFlame.Configure);

            // Clumsy Courier (SW_109) — Battlecry: Cast the highest Cost spell from your hand.
            Reg(register, 64433, "SW_109", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spells = c.HandZone.OfType<Spell>().ToList();
                        if (spells.Count == 0) return;
                        int top = spells.Max(x => x.Cost);
                        var highest = spells.Where(x => x.Cost == top).ToList();
                        CastSpellFromHand(g, c, s, highest[g.Random.Next(highest.Count)]);
                    })
                };
            });

            // Ignite (SW_110) — Deal $@ damage. Shuffle an Ignite into your deck that deals one more damage.
            Reg(register, 64434, "SW_110", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int damage = s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0
                            ? s[GameTag.TAG_SCRIPT_DATA_NUM_1]
                            : s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (damage <= 0) damage = 2;
                        if (t is ICharacter target) Generic.DamageCharFunc((IPlayable)s, target, damage, true);
                        var next = Entity.FromCard(c, s.Card, new EntityData { [GameTag.TAG_SCRIPT_DATA_NUM_1] = damage + 1 });
                        Generic.ShuffleIntoDeck(c, s, next);
                    })
                };
            });

            // Sanctum Chandler (SW_111) — After you cast a Fire spell, draw a spell.
            Reg(register, 64435, "SW_111", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsSchool(p, SchoolFire)),
                        SingleTask = new CustomTask((g, c, s, t, stack) => DrawMatching(g, c, p => p is Spell))
                    }
                };
            });

            // Prestor's Pyromancer (SW_112) — Battlecry: Your next Fire spell has Spell Damage +2.
            Reg(register, 64436, "SW_112", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_112e", EntityType.CONTROLLER) });
            Reg(register, 64437, "SW_112e", card =>
            {
                SpellDamageRules.DeclareSchoolSpellPower(card, SchoolFire, 2);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsSchool(p, SchoolFire)),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });
            Reg(register, 66298, "SW_112e2");

            // Grand Magus Antonidas (SW_113) — Battlecry: If you've cast a Fire spell on each of your last three turns, cast 3 Fireballs at random enemies.
            Reg(register, 64438, "SW_113", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(AntonidasReady);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!CastFireLastThreeTurns(g, c)) return;
                        var fireball = Cards.FromId("CS2_029");
                        for (int i = 0; i < 3; i++)
                            CastAutoSpell(g, c, s, fireball, enemiesIfPossible: true);
                    })
                };
            });

            // Hot Streak (SW_462) — Your next Fire spell this turn costs (2) less.
            Reg(register, 65140, "SW_462", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_462e", EntityType.CONTROLLER) });
            Reg(register, 65141, "SW_462e", card =>
            {
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = new SelfCondition(p => IsSchool(p, SchoolFire))
                    },
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_CAST)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            Condition = new SelfCondition(p => IsSchool(p, SchoolFire)),
                            SingleTask = RemoveEnchantmentTask.Task
                        },
                        new Trigger(TriggerType.TURN_END)
                        {
                            EitherTurn = true,
                            SingleTask = RemoveEnchantmentTask.Task
                        })
                };
            });
        }

        private static bool AntonidasReady(IPlayable p) => CastFireLastThreeTurns(p.Game, p.Controller);

        private static bool CastFireLastThreeTurns(Game g, Controller c)
        {
            var turns = g.HistoryFacts.Query.Events<TurnStartedFact>()
                .Where(f => f.ControllerId == c.Id)
                .Select(f => f.Turn)
                .Distinct()
                .ToList();
            if (!turns.Contains(g.Turn) && g.CurrentPlayer == c) turns.Add(g.Turn);
            if (turns.Count < 3) return false;
            var lastThree = turns.Skip(turns.Count - 3).ToArray();
            var fireTurns = new HashSet<int>(
                g.HistoryFacts.Query.Events<SpellCastFact>()
                    .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                        && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool == SchoolFire)
                    .Select(f => f.Turn));
            return lastThree.All(t => fireTurns.Contains(t));
        }

        // ================================================================ PALADIN (10)
        private static void ApplyPaladin(Action<int, string, Action<Card>> register)
        {
            // Wealth Redistributor (DED_500) — Taunt. Battlecry: Swap the Attack of the highest and lowest Attack minion.
            Reg(register, 65579, "DED_500", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var all = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                        if (all.Count < 2) return;
                        int hi = all.Max(m => m.AttackDamage);
                        int lo = all.Min(m => m.AttackDamage);
                        var highs = all.Where(m => m.AttackDamage == hi).ToList();
                        var high = highs[g.Random.Next(highs.Count)];
                        var lows = all.Where(m => m.AttackDamage == lo && m != high).ToList();
                        if (lows.Count == 0) return;
                        var low = lows[g.Random.Next(lows.Count)];
                        Give(g, s, high, "DED_500e", lo);
                        Give(g, s, low, "DED_500e", hi);
                    })
                };
            });
            Reg(register, 71178, "DED_500e", card =>
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.SetAttackScriptTag });

            // Sunwing Squawker (DED_501) — Battlecry: Repeat the last spell you've cast on a friendly minion on this.
            Reg(register, 65590, "DED_501", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion me) || me.Zone != c.BoardZone) return;
                        Card chosenSpell = LastCompletedFriendlyMinionSpell(g, c);
                        if (chosenSpell != null)
                            CastAutoSpell(g, c, s, chosenSpell, forcedTarget: me);
                    })
                };
            });

            // Righteous Defense (DED_502) — Set a minion's stats to 1/1. Give the stats it lost to a random minion in your hand.
            Reg(register, 65591, "DED_502", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        int atk = Math.Max(0, m.AttackDamage - 1);
                        int hp = Math.Max(0, m.BaseHealth - 1);
                        Give(g, s, m, "DED_502e");
                        var handMinions = c.HandZone.OfType<Minion>().ToList();
                        if (handMinions.Count > 0 && (atk > 0 || hp > 0))
                            Give(g, s, handMinions[g.Random.Next(handMinions.Count)], "DED_502e2", atk, hp);
                    })
                };
            });
            RegEnchant(register, 65592, "DED_502e", Effects.SetAttackHealth(1));
            Reg(register, 65595, "DED_502e2", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0))
                    {
                        UseScriptTag = true
                    }
                });

            // Highlord Fordragon (SW_047) — SW_047e already registered in Core!
            Reg(register, 64546, "SW_047", HighlordFordragon.Configure);

            // Prismatic Jewel Kit (SW_048) — After a friendly minion loses Divine Shield, give minions in your hand +1/+1. Lose 1 Durability.
            Reg(register, 64554, "SW_048", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            GiveAll(g, s, c.HandZone.OfType<Minion>(), "SW_048e");
                            LoseDurability(s);
                        })
                    }
                };
            });
            RegEnchant(register, 64561, "SW_048e", Effects.AttackHealth_N(1));

            // Blessed Goods (SW_049) — Discover a Secret, weapon, or Divine Shield minion.
            Reg(register, 64661, "SW_049", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/SW_049/v1",
                        new DiscoverThenContinueTask(BlessedGoodsOffers),
                        new CustomTask(AddFirstStackToHand))
                };
            });

            // First Blade of Wrynn (SW_305) — Divine Shield. Battlecry: Gain Rush if this has at least 4 Attack.
            Reg(register, 64007, "SW_305", card =>
            {
                card.PoweredUpWhen(FirstBladeReady);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion m && m.AttackDamage >= 4)
                            m.IsRush = true;
                    })
                };
            });

            // Lightbringer's Hammer (SW_314) — Lifesteal. Can't attack heroes.
            Reg(register, 64367, "SW_314", card =>
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HERO, new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1))
                });

            // Alliance Bannerman (SW_315) — Battlecry: Draw a minion. Give minions in your hand +1/+1.
            Reg(register, 64368, "SW_315", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        DrawMatching(g, c, p => p is Minion);
                        GiveAll(g, s, c.HandZone.OfType<Minion>(), "SW_315e");
                    })
                };
            });
            RegEnchant(register, 64369, "SW_315e", Effects.AttackHealth_N(1));

            // Catacomb Guard (SW_317) — Lifesteal. Battlecry: Deal damage equal to this minion's Attack to an enemy minion.
            Reg(register, 64371, "SW_317", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion enemy && s is Minion me && me.AttackDamage > 0)
                            Generic.DamageCharFunc(me, enemy, me.AttackDamage, false);
                    })
                };
            });
        }

        private static void SigilOfAlacrityTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = Generic.Draw(c);
            if (drawn != null && drawn.Zone == c.HandZone)
                Give(g, s, drawn, "SW_041e2");
        }

        private static void CelestialInkSetOnSpellMana(Game g, Controller c, Weapon weapon, Spell spell, int manaSpent)
        {
            if (manaSpent <= 0 || weapon == null || weapon.ToBeDestroyed) return;
            int progress = weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] + manaSpent;
            if (progress < 5)
            {
                weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] = progress;
                return;
            }
            weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] = progress - 5;
            BuffRandomInHand(g, c, weapon, p => p is Spell, "SW_001e2");
            LoseDurability(weapon);
        }

        private static Card LastCompletedFriendlyMinionSpell(Game g, Controller c)
        {
            var playerCastsByEntity = new Dictionary<int, List<SpellCastFact>>();
            foreach (var cast in g.HistoryFacts.Query.Casts())
            {
                if (cast.ControllerId != c.Id || cast.CasterKind != HistoryCastKind.Player
                    || cast.Outcome == HistoryCastOutcome.Started) continue;
                if (!playerCastsByEntity.TryGetValue(cast.EntityId, out var list))
                    playerCastsByEntity[cast.EntityId] = list = new List<SpellCastFact>();
                list.Add(cast);
            }

            var seenCount = new Dictionary<int, int>();
            Card last = null;
            for (int i = 0; i < c.PlayHistory.Count; i++)
            {
                var h = c.PlayHistory[i];
                if (h.SourceCard?.Type != CardType.SPELL || h.SourceController != c.PlayerId) continue;
                seenCount.TryGetValue(h.SourceId, out int occ);
                seenCount[h.SourceId] = occ + 1;
                if (!playerCastsByEntity.TryGetValue(h.SourceId, out var casts) || occ >= casts.Count) continue;
                if (casts[occ].Outcome != HistoryCastOutcome.Completed) continue;
                if (h.TargetCard?.Type == CardType.MINION && h.TargetController == c.PlayerId)
                    last = h.SourceCard;
            }
            return last;
        }

        private static bool FirstBladeReady(IPlayable p) => p is Minion m && m.AttackDamage >= 4;

        private static Card[] BlessedGoodsOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && (x.IsSecret || x.Type == CardType.WEAPON
                || (x.Type == CardType.MINION && x[GameTag.DIVINE_SHIELD] > 0))), 3);
        }

        private static void AddFirstStackToHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen != null) AddToHand(c, chosen.Card, s.Id);
        }
    }
}
