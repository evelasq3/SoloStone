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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind.StormwindModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind
{
    internal static class StormwindTradeAndMounts
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Auctioneer Jaxon (SW_045) — Whenever you Trade, Discover a card from your deck to draw instead.
            Reg(register, 64487, "SW_045", card => TradeRules.DeclareTradeDiscover(card));

            // Blackwater Cutlass (DED_004) — Tradeable. After you Trade this, reduce the Cost of a spell in your hand by (1).
            Reg(register, 65597, "DED_004", card =>
                TradeRules.RegisterAfterDraw(65597, (g, c, s) => BuffRandomInHand(g, c, s, p => p is Spell, "DED_004e")));
            RegEnchant(register, 71166, "DED_004e", Effects.ReduceCost(1));

            // Doggie Biscuit (DED_009) — Tradeable. Give a minion +2/+3. After you Trade this, give a friendly minion Rush.
            Reg(register, 65603, "DED_009", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DED_009e", EntityType.TARGET) };
                TradeRules.RegisterAfterDraw(65603, (g, c, s) =>
                {
                    var board = c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                    if (board.Count == 0) return;
                    var pick = board[g.Random.Next(board.Count)];
                    pick.IsRush = true;
                });
            });
            RegEnchant(register, 66653, "DED_009e", Effects.Attack_N(2), Effects.Health_N(3));

            // Wicked Shipment (DED_504) — Tradeable. Summon @ 1/1 Imps. (Upgrades by 2 when Traded!)
            Reg(register, 65605, "DED_504", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0
                            ? s[GameTag.TAG_SCRIPT_DATA_NUM_1]
                            : s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                            Summon(g, c, Cards.FromId("GIL_191t"), s);
                    })
                };
                TradeRules.RegisterBeforeDraw(65605, (g, c, s) =>
                {
                    int now = s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0
                        ? s[GameTag.TAG_SCRIPT_DATA_NUM_1]
                        : s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1] = now + 2;
                });
            });

            // Need for Greed (DED_506) — Tradeable. Draw 3 cards. If drawn this turn, this costs (3).
            Reg(register, 65608, "DED_506", card =>
            {
                card.PoweredUpWhen(WasDrawnThisTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 3; i++) Generic.Draw(c);
                    }),
                    Aura = new AdaptiveCostEffect(_ => 3, EffectOperator.SET, new SelfCondition(WasDrawnThisTurn))
                };
            });

            // Amulet of Undying (DED_512) — Tradeable. Resurrect @ friendly Deathrattle minions. (Upgrades when Traded!)
            Reg(register, 65676, "DED_512", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int n = s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0
                            ? s[GameTag.TAG_SCRIPT_DATA_NUM_1]
                            : s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        var dead = FriendlyDeadMinions(g, c, f => f.HadDeathrattle || IsDeathrattleMinion(f.Definition.ReadDefinition()));
                        for (int i = 0; i < n && dead.Count > 0 && !c.BoardZone.IsFull; i++)
                        {
                            var pick = dead[g.Random.Next(dead.Count)];
                            dead.Remove(pick);
                            Summon(g, c, pick, s);
                        }
                    })
                };
                TradeRules.RegisterBeforeDraw(65676, (g, c, s) =>
                {
                    int now = s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0
                        ? s[GameTag.TAG_SCRIPT_DATA_NUM_1]
                        : s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1] = now + 1;
                });
            });

            // Blacksmithing Hammer (DED_527) — Tradeable. After you Trade this, gain +2 Durability.
            Reg(register, 64197, "DED_527", card =>
                TradeRules.RegisterBeforeDraw(64197, (g, c, s) => Give(g, s, s, "DED_527e")));
            RegEnchant(register, 80585, "DED_527e", new Effect(GameTag.DURABILITY, EffectOperator.ADD, 2));

            // Provoke (SW_023) — Tradeable. Choose a friendly minion. Enemy minions attack it.
            Reg(register, 64198, "SW_023", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion bait)) return;
                        foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(x => !x.IsDead && !x.ToBeDestroyed && x.AttackDamage > 0).ToList())
                        {
                            if (bait.Zone != c.BoardZone || bait.IsDead || bait.ToBeDestroyed) break;
                            ForceAttack(g, enemy, bait);
                        }
                    })
                };
            });

            // Persistent Peddler (SW_042) — Tradeable. Deathrattle: Summon a Persistent Peddler from your deck.
            Reg(register, 64395, "SW_042", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.IsFull) return;
                        var matches = c.DeckZone.OfType<Minion>().Where(m => m.Card.Id == "SW_042").ToList();
                        if (matches.Count == 0) return;
                        var picked = matches[g.Random.Next(matches.Count)];
                        c.DeckZone.Remove(picked);
                        Generic.SummonBlock(g, picked, -1, s);
                    })
                };
            });

            // City Tax (SW_046) — Tradeable. Lifesteal. Deal $1 damage to all enemy minions.
            Reg(register, 64523, "SW_046", card =>
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS, true) });

            // Guild Trader (SW_061) — Tradeable. Spell Damage +2.
            Reg(register, 64709, "SW_061", card => card.SetPrintedSpellPower(2));

            // Royal Librarian (SW_066) — Tradeable. Battlecry: Silence a minion.
            Reg(register, 64714, "SW_066", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power { PowerTask = new SilenceTask(EntityType.TARGET) };
            });

            // Rustrot Viper (SW_072) — Tradeable. Battlecry: Destroy your opponent's weapon.
            Reg(register, 64720, "SW_072", RustrotViper.Configure);

            // Shady Bartender (SW_086) — Tradeable. Battlecry: Give your Demons +2/+2.
            Reg(register, 64895, "SW_086", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        GiveAll(g, s, c.BoardZone.Interactable.Where(m => m.Id != s.Id && m.Card.IsRace(Race.DEMON)), "SW_086e"))
                };
            });
            RegEnchant(register, 64907, "SW_086e", Effects.AttackHealth_N(2));

            // Overdraft (SW_114) — Tradeable. Unlock your Overloaded Mana Crystals to deal that much damage.
            Reg(register, 64773, "SW_114", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int unlocked = UnlockOverloadCount(c);
                        if (t is ICharacter target && unlocked > 0)
                            Generic.DamageCharFunc((IPlayable)s, target, unlocked, true);
                    })
                };
            });

            // Traveling Merchant (SW_307) — Tradeable. Battlecry: Gain +1/+1 for each other friendly minion you control.
            Reg(register, 64010, "SW_307", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int n = c.BoardZone.CountInteractable(m => m.Id != s.Id);
                        if (n > 0) Give(g, s, (IPlayable)s, "SW_307e", n, n);
                    })
                };
            });
            Reg(register, 65484, "SW_307e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } });

            // SI:7 Extortion (SW_412) — Tradeable. Deal $3 damage to an undamaged character.
            Reg(register, 64033, "SW_412", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_UNDAMAGED_TARGET));
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, true) };
            });

            // Best in Shell (SW_429) — Tradeable. Summon two 2/7 Turtles with Taunt. (SW_429t already registered in Core.)
            Reg(register, 64292, "SW_429", BestInShell.Configure);

            // Shard of the Naaru (SW_441) — Tradeable. Silence all enemy minions.
            Reg(register, 64391, "SW_441", card =>
                card.Power = new Power { PowerTask = new SilenceTask(EntityType.OP_MINIONS) });

            // Imported Tarantula (SW_463) — Tradeable. Deathrattle: Summon two 1/1 Spiders with Poisonous and Rush.
            Reg(register, 65159, "SW_463", card =>
                card.Power = new Power { DeathrattleTask = new SummonTask("SW_463t", 2) });
            Reg(register, 66667, "SW_463t");

            // ---------------------------------------------------------------- Mount Spells (5)
            void MountSpell(int dbfId, string id, string enchantId)
            {
                Reg(register, dbfId, id, card =>
                {
                    card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                    card.Power = new Power { PowerTask = new AddEnchantmentTask(enchantId, EntityType.TARGET) };
                });
            }

            void MountEnchant(int dbfId, string id, string tokenId, params IEffect[] effects)
            {
                Reg(register, dbfId, id, card =>
                {
                    card.Power = new Power
                    {
                        Enchant = new Enchant(effects),
                        DeathrattleTask = new SummonTask(tokenId)
                    };
                });
            }

            // Dreaded Mount (SW_087)
            MountSpell(64896, "SW_087", "SW_087e");
            MountEnchant(64908, "SW_087e", "SW_087t", Effects.AttackHealth_N(1));
            Reg(register, 71221, "SW_087t", card =>
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("SW_087e2", EntityType.CONTROLLER) });
            Reg(register, 71222, "SW_087e2", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask(TamsinDreadsteedEndTurn)
                    }
                };
            });

            // Noble Mount (SW_316)
            MountSpell(64525, "SW_316", "SW_316e");
            MountEnchant(64526, "SW_316e", "SW_316t", Effects.Attack_N(1), Effects.Health_N(1),
                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1));
            Reg(register, 64370, "SW_316t");

            // Kodo Mount (SW_432)
            MountSpell(64346, "SW_432", "SW_432e");
            MountEnchant(64345, "SW_432e", "SW_432t", Effects.Attack_N(4), Effects.Health_N(2),
                new Effect(GameTag.RUSH, EffectOperator.SET, 1));
            Reg(register, 64347, "SW_432t");

            // Elekk Mount (SW_443)
            MountSpell(64416, "SW_443", "SW_443e");
            MountEnchant(64417, "SW_443e", "SW_443t", Effects.Attack_N(4), Effects.Health_N(7), Effects.TauntEff);
            Reg(register, 64418, "SW_443t");

            // Ramming Mount (SW_458)
            MountSpell(64965, "SW_458", "SW_458e");
            MountEnchant(64967, "SW_458e", "SW_458t", Effects.Attack_N(2), Effects.Health_N(2),
                new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1));
            Reg(register, 64966, "SW_458t");
        }

        private static void TamsinDreadsteedEndTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Enchantment e) e.Remove();
            if (!c.BoardZone.IsFull) Summon(g, c, Cards.FromId("SW_087t"), s);
        }

        private static bool WasDrawnThisTurn(IPlayable p)
        {
            if (p == null || p.Zone != p.Controller.HandZone) return false;
            var q = p.Game.HistoryFacts.Query;
            return q.Events<HandEnteredFact>(q.ThisTurn).Any(f =>
                f.EntityId == p.Id && f.ControllerId == p.Controller.Id
                && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw));
        }
    }
}
