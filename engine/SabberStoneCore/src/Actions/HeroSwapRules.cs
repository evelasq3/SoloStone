using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
	/// <summary>What a hero replacement does after the new hero and its hero power are in place. One helper for PlayCard.PlayHeroCore (a hero
	/// card played from hand) and ReplaceHeroTask (Lord Jaraxxus, Majordomo Executus), so the two paths cannot drift.</summary>
	internal static class HeroSwapRules
	{
		private static readonly Dictionary<int, Func<Game, Card>> InitialPowers = new Dictionary<int, Func<Game, Card>>();

		internal static void DeclareInitialPower(Card hero, Func<Game, Card> select) => InitialPowers.Add(hero.AssetId, select);

		internal static Card InitialPower(Hero hero) => InitialPowers.TryGetValue(hero.Card.AssetId, out var select)
			? select(hero.Game) : Cards.GetHeroPower(hero.Card[GameTag.HERO_POWER]);

		internal static Hero ReplacePhaseHero(Controller owner, Card definition, Card power, int maximumHealth)
		{
			Hero previous = owner.Hero;
			int health = previous.Health;
			var tags = new EntityData
			{
				[GameTag.ZONE] = (int)Zone.PLAY,
				[GameTag.HEALTH] = maximumHealth,
				[GameTag.DAMAGE] = Math.Max(0, maximumHealth - health),
				[GameTag.ARMOR] = previous.Armor,
				[GameTag.FATIGUE] = previous.Fatigue,
				[GameTag.FROZEN] = previous[GameTag.FROZEN],
				[GameTag.EXHAUSTED] = previous[GameTag.EXHAUSTED],
				[GameTag.ATK] = previous._modifiedATK ?? previous.Card.ATK,
				[GameTag.WEAPON] = previous.Weapon?.Id ?? 0
			};
			// Remove the retiring hero's own trigger while it is still the controller's active hero.
			previous.ActivatedTrigger?.Remove();
			owner.AddHeroAndPower(definition, power, tags);
			Hero hero = owner.Hero;
			previous[PayloadRules.HeroPhaseSuccessor] = hero.Id;
			previous.Weapon = null;
			hero.DamageTakenThisTurn = previous.DamageTakenThisTurn;
			CarryEffects(previous, hero);
			RebindAuras(owner, previous, hero);
			foreach (var attachment in previous.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>())
				attachment.MoveHeroAttachment(hero);
			owner.Game.AuraUpdate();
			hero.CarryAttackStateFrom(previous);
			if (hero.BaseHealth != maximumHealth)
				hero.BaseHealth = maximumHealth - (hero.AuraEffects?.Health ?? 0);
			GalakrondRules.OnHeroInstalled(owner, hero);
			return hero;
		}

		private static void CarryEffects(Hero previous, Hero hero)
		{
			var modifiedTags = new HashSet<GameTag>();
			if (previous.AppliedEnchantments != null)
				foreach (var attachment in previous.AppliedEnchantments)
					if (attachment.Power.Enchant is { } enchant)
						foreach (var effect in enchant.Effects)
							modifiedTags.Add(effect.Tag);

			var expiry = hero.Game.OneTurnEffects;
			for (int i = 0; i < expiry.Count; i++)
			{
				var (id, effect) = expiry[i];
				if (id != previous.Id) continue;
				modifiedTags.Add(effect.Tag);
				expiry[i] = (hero.Id, effect);
			}

			// Expiring enchantment actors keep their existing registration and expiry through MoveHeroAttachment.
			// Carry the realized native state once. Aura instances rebind their own contributions.
			if (previous._modifiedCantBeTargetedBySpells is bool untargetable)
				hero.CantBeTargetedBySpells = untargetable;
			if (previous._modifiedImmune is bool immune)
				hero.IsImmune = immune;
			if (previous._modifiedTaunt is bool taunt)
				hero.HasTaunt = taunt;
			if (previous._modifiedStealth is bool stealth)
				hero.HasStealth = stealth;
			foreach (GameTag tag in modifiedTags)
			{
				if (tag is GameTag.ATK or GameTag.HEALTH or GameTag.DAMAGE or GameTag.ARMOR or GameTag.FROZEN
					or GameTag.EXHAUSTED or GameTag.CANT_BE_TARGETED_BY_SPELLS or GameTag.CANT_BE_TARGETED_BY_HERO_POWERS
					or GameTag.IMMUNE or GameTag.TAUNT or GameTag.STEALTH or GameTag.COST)
					continue;
				if (previous.NativeTags.TryGetValue(tag, out int value)) hero[tag] = value;
			}

			// Cost expiry scans the overlay on its owning entity rather than using OneTurnEffects.
			hero._costOverlay = previous._costOverlay;
			previous._costOverlay = null;
		}

		// Follow only explicit phase links. A hero replaced by a normal hero card has no successor link.
		internal static T ResolvePhaseHero<T>(T entity) where T : class, IEntity
			=> entity is Hero hero && hero.Controller.Hero is T active && active != entity && HasPhaseSuccessor(hero, active.Id)
				? active : entity;

		internal static bool HasPhaseSuccessor(Hero previous, int successorId)
		{
			while (previous[PayloadRules.HeroPhaseSuccessor] > previous.Id
				&& previous.Game.IdEntityDic.TryGetValue(previous[PayloadRules.HeroPhaseSuccessor], out var entity)
				&& entity is Hero successor && successor.Controller == previous.Controller)
			{
				if (successor.Id == successorId) return true;
				previous = successor;
			}
			return false;
		}

		/// <summary>Moves the controller's "your hero" triggers and hero-targeted auras to the new hero (AdaptiveEffect.RebindHero, HERO
		/// auras), then activates the new hero's own trigger.</summary>
		internal static void RebindAuras(Controller c, Hero oldHero, Hero hero)
		{
			RebindTriggers(oldHero, hero);
			BasicHeroPowerRules.EnrollPowerAuras(c, hero.HeroPower);
			void Rebind(IAura aura)
			{
				if (aura is MultiAura multiple)
					foreach (var child in multiple) Rebind(child);
				if (aura is AdaptiveEffect adaptive) adaptive.RebindHero(oldHero, hero);
				if (aura is Aura fixedAura && fixedAura.Type == AuraType.HERO && fixedAura.Owner.Controller == c)
				{
					fixedAura.DeApply(oldHero);
					fixedAura.EntityAdded(hero);
				}
			}
			foreach (var aura in c.Game.Auras.ToArray()) Rebind(aura);
			hero.Power?.Trigger?.Activate(hero);
		}

		/// <summary>Trigger.Activate subscribes TriggerSource.HERO triggers (Eyemaul's "after your hero attacks", "whenever your hero takes
		/// damage") to the hero entity itself. Without this they stay on the old hero in the setaside zone and never fire again, although the
		/// weapon or minion that owns them is still in play. The old hero's and its hero power's own triggers leave play with them.</summary>
		private static void RebindTriggers(Hero oldHero, Hero hero)
		{
			bool Moves(GameEventSubscription s) => s.Owner is Trigger t && t.TriggerSource == TriggerSource.HERO
				&& t.SourceId != oldHero.Id && t.SourceId != oldHero.HeroPower?.Id;
			foreach (var s in oldHero.Events.GetSubscriptions(default(AfterAttackEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.AfterAttackTrigger -= s.Handler;
				hero.AfterAttackTrigger += s.Handler;
			}
			foreach (var s in oldHero.Events.GetSubscriptions(default(TakeDamageEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.TakeDamageTrigger -= s.Handler;
				hero.TakeDamageTrigger += s.Handler;
			}
			foreach (var s in oldHero.Events.GetSubscriptions(default(PreDamageEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.PreDamageTrigger -= s.Handler;
				hero.PreDamageTrigger += s.Handler;
			}
		}
	}
}
