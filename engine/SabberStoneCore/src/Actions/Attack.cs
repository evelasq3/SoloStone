#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using System;
using System.Collections.Generic;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
	public static partial class Generic
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
	{
		public static Func<Controller, ICharacter, ICharacter, bool, bool, bool> AttackBlock
			=> delegate (Controller c, ICharacter source, ICharacter target, bool skipPrePhase, bool skipDeathPhase)
			{
				source = HeroSwapRules.ResolvePhaseHero(source);
				target = HeroSwapRules.ResolvePhaseHero(target);
				using var resolution = c.Game.Resolution.Sequence(ResolutionKind.Attack, c.Game, source);
				Game g = c.Game;
				// Only the outer attack controls the turn. Even a canceled attack may have run a
				// nested AttackPhase that switched the game to MAIN_COMBAT before cancellation.
				int depth = g[CombatRules.AttackEntryDepth];
				Step entry = g.Step;
				g[CombatRules.AttackEntryDepth] = depth + 1;
				try
				{
					return RunAttackBlock(c, source, target, skipPrePhase, skipDeathPhase, depth == 0 && entry != Step.MAIN_END);
				}
				finally
				{
					if (depth == 0)
					{
						g.NativeTags.Remove(CombatRules.AttackEntryDepth);
						if ((entry == Step.MAIN_END || entry == Step.MAIN_ACTION)
							&& g.Step == Step.MAIN_COMBAT && g.State != State.COMPLETE)
							g.Step = entry;
					}
					else
						g[CombatRules.AttackEntryDepth] = depth;
				}
			};

		// Forced combat keeps normal attack allowance and events, without letting a swing (whether
		// executed, rejected, or trigger-canceled) corrupt the controller's turn option counter.
		internal static bool ForcedAttack(Controller controller, ICharacter attacker, ICharacter defender, bool skipDeathPhase = false)
		{
			Game game = controller.Game;
			EventMetaData context = game.CurrentEventData;
			int before = controller.NumOptionsPlayedThisTurn;
			bool accepted = AttackBlock(controller, attacker, defender, true, skipDeathPhase);
			controller.NumOptionsPlayedThisTurn = before;
			game.CurrentEventData = context;
			return accepted;
		}

		private static bool RunAttackBlock(Controller c, ICharacter source, ICharacter target,
			bool skipPrePhase, bool skipDeathPhase, bool returnToAction)
		{
				Game g = c.Game;
				if (!IsCombatParticipant(source) || !IsCombatParticipant(target))
					return false;

				if (skipPrePhase)
				{
					if (g.History)
					{
						g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.ATTACK, source.Id, "", -1, target.Id));

						// Force proposals even when the previous attack left the same engine values.
						if (g.ProposedAttacker == source.Id)
							g.PowerHistory.Add(PowerHistoryBuilder.TagChange(g.Id, GameTag.PROPOSED_ATTACKER, source.Id));
						if (g.ProposedDefender == target.Id)
							g.PowerHistory.Add(PowerHistoryBuilder.TagChange(g.Id, GameTag.PROPOSED_DEFENDER, target.Id));
						g.ProposedAttacker = source.Id;
						g.ProposedDefender = target.Id;
					}
					g.CurrentEventData = new EventMetaData(source, target);
				}
				else if (!PreAttackPhase.Invoke(c, source, target))
					return false;

				g.Facts.AcceptPlayerAction(source);
				using var historyAttack = g.Facts.Attack(source,target);
                using var combatContext = DeathContextRules.EnterAttack(source);

				int previousDepth = g[CombatRules.PreparationDepth], previousPasses = g[CombatRules.DeathPasses];
                bool continues; int deathPasses;
                g[CombatRules.PreparationDepth] = previousDepth + 1;
                g[CombatRules.DeathPasses] = 0;
                try { continues = OnAttackTrigger.Invoke(g, source, target); deathPasses = g[CombatRules.DeathPasses]; }
                finally
                {
                    if (previousDepth == 0) { g.NativeTags.Remove(CombatRules.PreparationDepth); g.NativeTags.Remove(CombatRules.DeathPasses); }
                    else { g[CombatRules.PreparationDepth] = previousDepth; g[CombatRules.DeathPasses] += previousPasses; }
                }
                if (!continues)
				{
					historyAttack.SetTarget((ICharacter)g.CurrentEventData.EventTarget);
                    historyAttack.Finish(false);
                    if (!historyAttack.IsForced && (g.CurrentEventData.LethalPreAttackHit || deathPasses >= 2))
                    {
                        var attacker = HeroSwapRules.ResolvePhaseHero(source);
                        attacker.NumAttacksThisTurn++;
                        if (!skipDeathPhase && attacker.NumAttacksThisTurn >= CombatRules.AttackLimit(attacker)) attacker.IsExhausted = true;
                    }
					// end block
					if (g.History)
						EndAttackHistory(g);
					if (!skipDeathPhase)
						g.DeathProcessingAndAuraUpdate();
					g.CurrentEventData = null;
					// A trigger canceled combat after a valid attack was accepted.
					return true;
				}
                source = HeroSwapRules.ResolvePhaseHero(source);
                target = HeroSwapRules.ResolvePhaseHero(target);
                if (PastColossalCombat.Replace(source, historyAttack.IsForced) || CombatRules.ReplaceAttackHook?.Invoke(source, historyAttack.IsForced) == true)
                {
                    historyAttack.SetTarget((ICharacter)g.CurrentEventData.EventTarget);
                    historyAttack.Finish(false);
                    if (g.History) EndAttackHistory(g);
                    if (!skipDeathPhase) g.DeathProcessingAndAuraUpdate();
                    g.CurrentEventData = null;
                    if (returnToAction) g.NextStep = Step.MAIN_ACTION;
                    return true;
                }
				Trigger.ValidateTriggers(g, source, SequenceType.Target);
				g.Resolution.CaptureValidation(SequenceType.Target);
				if (!AttackPhase.Invoke(c, source, target,
                    skipDeathPhase, skipPrePhase && historyAttack.IsForced))
				{
					historyAttack.SetTarget((ICharacter)g.CurrentEventData.EventTarget);
                    historyAttack.Finish(false);
					// end block
					if (g.History)
						EndAttackHistory(g);
					if (!skipDeathPhase)
						g.DeathProcessingAndAuraUpdate();
					g.CurrentEventData = null;
					return true;
				}
				// end block
				if (g.History)
					EndAttackHistory(g);

				historyAttack.Finish(true);
				using (g.Resolution.Enter(ResolutionKind.AttackAfter, source.Id))
				{
					g.TaskQueue.StartEvent();
					var attacker = HeroSwapRules.ResolvePhaseHero(source);
					attacker.OnAfterAttackTrigger();
					g.TriggerManager.OnAfterAttackTrigger(attacker);
                    if (attacker is Hero attackingHero) HandProgressRules.CaptureHeroAttack(attackingHero.Controller);
					g.ProcessTasks();
					g.TaskQueue.EndEvent();
				}

				if (!skipDeathPhase)
					g.DeathProcessingAndAuraUpdate();
				g.CurrentEventData = null;
				if (returnToAction) g.NextStep = Step.MAIN_ACTION;
				CthunRules.AfterAttack(g, c);
                AfterAttackRules.Flush(g);

				return true;
		}

		private static bool IsCombatParticipant(ICharacter character) =>
			character != null && !character.IsDead && (character switch
			{
				Minion minion => minion.Zone == minion.Controller.BoardZone && !minion.Untouchable,
				Hero hero => hero == hero.Controller.Hero && (hero.Zone == null || hero.Zone.Type == Zone.PLAY),
				_ => false
			});

		private static void FollowPhaseCombatant(Game game, ref ICharacter character, GameTag flag, GameTag proposal, bool flagsPublished)
		{
			var successor = HeroSwapRules.ResolvePhaseHero(character);
			if (successor == character) return;
			bool active = character[flag] != 0;
			if (flagsPublished) character[flag] = 0;
			else character.NativeTags[flag] = 0;
			if (game[proposal] == character.Id) game[proposal] = successor.Id;
			if (flagsPublished) successor[flag] = active ? 1 : 0;
			else successor.NativeTags[flag] = active ? 1 : 0;
			character = successor;
		}

		private static void EndAttackHistory(Game game)
		{
			game.PowerHistory.Add(PowerHistoryBuilder.TagChange(game.Id, GameTag.PROPOSED_ATTACKER, 0));
			game.PowerHistory.Add(PowerHistoryBuilder.TagChange(game.Id, GameTag.PROPOSED_DEFENDER, 0));
			game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
		}

		private static Func<Controller, ICharacter, ICharacter, bool> PreAttackPhase
			=> delegate (Controller c, ICharacter source, ICharacter target)
			{
				if (c != source.Controller || c == target.Controller)
				{
					if (source[GameTag.AUTOATTACK] == 1)
						return true;
					c.Game.Log(LogLevel.ERROR, BlockType.ATTACK, "PreAttackPhase", !c.Game.Logging? "":"wrong controller in phase.");
					return false;
				}
				if (!source.CanAttack || !source.IsValidAttackTarget(target))
				{
					if (source[GameTag.AUTOATTACK] == 1)
						return true;
					c.Game.Log(LogLevel.ERROR, BlockType.ATTACK, "PreAttackPhase", !c.Game.Logging? "":"can't attack with this card.");
					return false;
				}
				var hero = source as Hero;

				c.Game.Log(LogLevel.INFO, BlockType.ATTACK, "PreAttackPhase", !c.Game.Logging? "":$"[PreAttackPhase]{source}[ATK:{source.AttackDamage}/HP:{source.Health}{(hero != null ? $"/ARM:{hero.Armor}" : "")}] " +
						$"{(hero?.Weapon != null ? $"[{hero.Weapon}[A:{hero.Weapon.AttackDamage}/D:{hero.Weapon.Durability}]] " : "")}is attacking " +
						$"{target}[ATK:{target.AttackDamage}/HP:{target.Health}].");

				// attack block
				if (c.Game.History)
				{
					c.Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.ATTACK, source.Id, "", -1, target.Id));

					// Force proposals even when the previous attack left the same engine values.
					if (c.Game.ProposedAttacker == source.Id)
						c.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(c.Game.Id, GameTag.PROPOSED_ATTACKER, source.Id));
					if (c.Game.ProposedDefender == target.Id)
						c.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(c.Game.Id, GameTag.PROPOSED_DEFENDER, target.Id));
					c.Game.ProposedAttacker = source.Id;
					c.Game.ProposedDefender = target.Id;
				}

				c.Game.CurrentEventData = new EventMetaData(source, target);

				// TODO: need to be manipulated for 50% chance to attack  someone else 

				return true;
			};

		private static Func<Game, ICharacter, ICharacter, bool> OnAttackTrigger
			=> delegate (Game g, ICharacter source, ICharacter target)
			{
				using var resolution = g.Resolution.Enter(ResolutionKind.AttackPreparation, source.Id);
				// The client draws a hit when ATTACKING and DEFENDING arrive with the proposal. Attack triggers see both
				// set, but the client is told only once they resolve and the attack goes ahead; an attack they cancel
				// (Freezing Trap) stays a proposal, and the client draws it cancelled.
				source.NativeTags[GameTag.ATTACKING] = 1;
				target.NativeTags[GameTag.DEFENDING] = 1;

                ICharacter defending = target;
                HashSet<int> checkedTargets = null;
                while (true)
                {
                    g.TaskQueue.StartEvent();
                    if (checkedTargets == null) g.TriggerManager.OnAttackTrigger(source);
                    else g.TriggerManager.OnRedirectedAttackSecrets(source);
                    g.ProcessTasks();
                    g.TaskQueue.EndEvent();

                    bool cancelled = DeathContextRules.ConsumeAttackCancellation(source);
                    FollowPhaseCombatant(g, ref source, GameTag.ATTACKING, GameTag.PROPOSED_ATTACKER, flagsPublished: false);
                    FollowPhaseCombatant(g, ref defending, GameTag.DEFENDING, GameTag.PROPOSED_DEFENDER, flagsPublished: false);
                    g.CurrentEventData.EventSource = HeroSwapRules.ResolvePhaseHero(g.CurrentEventData.EventSource);
                    g.CurrentEventData.EventTarget = HeroSwapRules.ResolvePhaseHero(g.CurrentEventData.EventTarget);
                    var targetAfterTriggers = g.CurrentEventData.EventTarget as ICharacter;
                    var actual = g.CurrentEventData.ForgetfulRedirected ? targetAfterTriggers : defending;
                    // A Secret can kill a Hero while it resolves; combat damage must not run into a game whose
                    // attacker or defender seat already lost (or is losing) its Hero.
                    if (cancelled || !IsCombatParticipant(source) || !IsCombatParticipant(actual)
                        || (targetAfterTriggers != actual && !IsCombatParticipant(targetAfterTriggers))
                        || !IsCombatParticipant(source.Controller.Hero) || !IsCombatParticipant(source.Controller.Opponent.Hero))
                    {
                        source.NativeTags[GameTag.ATTACKING] = 0;
                        defending.NativeTags[GameTag.DEFENDING] = 0;
                        return false;
                    }
                    if (actual == defending) break;

                    // Forgetful's new target may qualify for Secrets that stayed hidden. Repeat only the Secret listeners.
                    checkedTargets ??= new HashSet<int> { defending.Id };
                    defending.NativeTags[GameTag.DEFENDING] = 0;
                    actual.NativeTags[GameTag.DEFENDING] = 1;
                    defending = actual;
                    if (!checkedTargets.Add(actual.Id)) break;
                }

				if (g.History)
				{
					g.PowerHistory.Add(PowerHistoryBuilder.TagChange(source.Id, GameTag.ATTACKING, 1));
					g.PowerHistory.Add(PowerHistoryBuilder.TagChange(HeroSwapRules.ResolvePhaseHero(target).Id, GameTag.DEFENDING, 1));
				}
				return true;
			};

		private static Func<Controller, ICharacter, ICharacter, bool, bool, bool> AttackPhase
			=> delegate (Controller c, ICharacter source, ICharacter publishedDefender, bool noExhaustion, bool forcedAttack)
			{
				using var resolution = c.Game.Resolution.Enter(ResolutionKind.AttackDamage, source.Id);
				Game game = c.Game;
				// Preparation publishes the phase-resolved declared defender. A redirect can already have moved
				// the engine flag to a different character while leaving the published flag on that defender.
				var defending = game.CurrentEventData.ForgetfulRedirected
					? (ICharacter)game.CurrentEventData.EventTarget : publishedDefender;

				game.TaskQueue.StartEvent();
				game.TriggerManager.OnTargetTrigger(source);
				game.ProcessTasks();
				game.TaskQueue.EndEvent();

				var originalTarget = (ICharacter)game.CurrentEventData.EventTarget;
				var target = HeroSwapRules.ResolvePhaseHero(originalTarget);
				bool targetPhaseSwapped = target != originalTarget;
				FollowPhaseCombatant(game, ref source, GameTag.ATTACKING, GameTag.PROPOSED_ATTACKER, flagsPublished: true);
				game.CurrentEventData.EventSource = HeroSwapRules.ResolvePhaseHero(game.CurrentEventData.EventSource);
				game.CurrentEventData.EventTarget = target;
				if (!IsCombatParticipant(source) || !IsCombatParticipant(target)
					|| !IsCombatParticipant(source.Controller.Hero) || !IsCombatParticipant(source.Controller.Opponent.Hero))
				{
					source.IsAttacking = false;
					if (publishedDefender != defending) defending.NativeTags[GameTag.DEFENDING] = 0;
					publishedDefender.IsDefending = false;
					return false;
				}
				if ((game.CurrentEventData.ForgetfulRedirected || targetPhaseSwapped) && defending != target)
				{
					defending.NativeTags[GameTag.DEFENDING] = 0;
					target.NativeTags[GameTag.DEFENDING] = 1;
				}
				if (publishedDefender != target)
				{
					if (game.History)
						game.PowerHistory.Add(PowerHistoryBuilder.TagChange(publishedDefender.Id, GameTag.DEFENDING, 0));
					game.ProposedDefender = target.Id;
					if (game.History)
						game.PowerHistory.Add(PowerHistoryBuilder.TagChange(target.Id, GameTag.DEFENDING, 1));
				}
				var minion = source as Minion;
                game.Facts.BeginCombat(source, target);

				// Force the game into MAIN_COMBAT step!
				game.Step = Step.MAIN_COMBAT;

				// Save defender's attack as it might change after being damaged (e.g. enrage)
				int targetAttack = /*targetHero != null ? 0 : */target.AttackDamage;
				int sourceAttack = CombatRules.OutgoingAttackDamage(source);

				var cleaveTargets = CombatRules.CleaveTargets(source, target);
                int previousTargetHealth = target.Health;
                bool targetHadDivineShield = target is Character targetCharacter && targetCharacter.HasDivineShield;
                int excess = DeathContextRules.AllocateExcess(source, target, sourceAttack);

                // hslog-tests/139963_battlegrounds_perfect_game.power.log:99182-99240: both hits precede poison.
                using (game.History ? game.PowerHistory.DamageWave(2 + cleaveTargets.Length) : null)
                using (FrenzyRules.EnterWave())
                {
				int targetRealDamage = target.TakeDamage(source, sourceAttack, combat: true);
                if (excess > 0 && !targetHadDivineShield) excess = Math.Min(excess, Math.Max(0, targetRealDamage - previousTargetHealth));
				bool targetDamaged = targetRealDamage > 0;

				// freeze target if attacker is freezer
				if (targetDamaged && minion != null && minion.Freeze)
				{
					game.Log(LogLevel.VERBOSE, BlockType.ATTACK, "AttackPhase", !game.Logging? "":$"freezer attacker has frozen target.");
					game.Facts.Freeze(HeroSwapRules.ResolvePhaseHero(target), (IEntity)source);
				}

				// ignore damage from defenders with 0 attack
				if (targetAttack > 0)
				{
					int sourceRealDamage = HeroSwapRules.ResolvePhaseHero(source).TakeDamage(target, targetAttack, combat: true);
					bool sourceDamaged = sourceRealDamage > 0;

					// freeze source if defender is freezer
					var targetMinion = target as Minion;
					if (sourceDamaged && targetMinion != null && targetMinion.Freeze)
					{
						game.Facts.Freeze(HeroSwapRules.ResolvePhaseHero(source), (IEntity)target);
					}


				}

                DeathContextRules.ApplyExcess(source, excess);

                foreach (var neighbor in cleaveTargets)
                    neighbor.TakeDamage(source, sourceAttack);
                }

				if (minion != null && minion.HasStealth && !PermanentStealthRules.Keeps(minion))
				{
					minion.HasStealth = false;
				}

                if (game.CurrentEventData.ForgetfulRedirected && target is Minion defender
                    && targetAttack > 0 && defender.HasStealth && !PermanentStealthRules.Keeps(defender))
                    defender.HasStealth = false;

				// A hero can change phase before its retaliatory damage returns.
				var attacker = HeroSwapRules.ResolvePhaseHero(source);
				var hero = attacker as Hero;
				// remove durability from weapon if hero attack
				if (hero?.Weapon != null)
					SabberStoneCore.CardSets.Client.Adventures.TombsOfTerror.TombsRules.RecordWeaponAttack(hero.Controller);
				if (hero?.Weapon != null && !hero.Weapon.IsImmune && !CombatRules.WeaponKeepsDurability(hero.Weapon))
				{
					//hero.Weapon.Durability -= hero.Weapon.Durability > 0 ? 1 : 0;
					hero.Weapon.Damage += 1;
				}

				//if (game.History)
				//{

				//}
				if (game.History)
				{
					if (!source.IsAttacking) game.PowerHistory.Add(PowerHistoryBuilder.TagChange(source.Id, GameTag.ATTACKING, 0));
					if (!target.IsDefending) game.PowerHistory.Add(PowerHistoryBuilder.TagChange(target.Id, GameTag.DEFENDING, 0));
				}
				source.IsAttacking = false;
				target.IsDefending = false;

				int numAtk = attacker.NumAttacksThisTurn + 1;

				c.NumOptionsPlayedThisTurn++;
				if (minion != null)
					c.NumFriendlyMinionsThatAttackedThisTurn++;

				// set exhausted ...
				if (!noExhaustion && !forcedAttack && numAtk >= CombatRules.AttackLimit(attacker))
				{
					game.Log(LogLevel.INFO, BlockType.ATTACK, "AttackPhase", !game.Logging? "":$"{source} is now exhausted.");
					attacker.IsExhausted = true;
				}

				// Forced combat keeps normal attack allowance; events and damage still count.
				if (!forcedAttack) attacker.NumAttacksThisTurn = numAtk;

				game.Log(LogLevel.INFO, BlockType.ATTACK, "AttackPhase", !game.Logging? "":$"[AttackPhase]{source}[ATK:{source.AttackDamage}/HP:{source.Health}{(hero != null ? $"/ARM:{hero.Armor}" : "")}] " +
						$"{(hero?.Weapon != null ? $"[{hero.Weapon}[A:{hero.Weapon.AttackDamage}/D:{hero.Weapon.Durability}]] " : "")}attacked " +
						$"{target}[ATK:{target.AttackDamage}/HP:{target.Health}].");
				return true;
			};
	}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
}
