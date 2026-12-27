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
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class RitualTask : SimpleTask
	{
		public enum RitualType
		{
			Check,
			Buff,
			Taunt,
			Blade
		}

		private static readonly Card BuffEnchantmentCard = Cards.FromId("OG_281e");
		private static readonly Card BladeofCThunEnchantmentCard = Cards.FromId("OG_282e");
		private static readonly Card TauntEnchantmentCard = Cards.FromId("OG_284e");
		private readonly int _amount;
		private readonly bool _grantTaunt;

		private readonly RitualType _type;

		public RitualTask(RitualType type = RitualType.Check)
		{
			_type = type;
		}

		public RitualTask(int amount, bool grantTaunt = false)
		{
			_type = RitualType.Buff;
			_amount = amount;
			_grantTaunt = grantTaunt;
		}

		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
			//[irc] Patashu @darkfriend77 yeah, that's the general idea. 
			// there's two kinds of triggers, one when a c'thun is summoned or 
			// generated in hand or moved to hand that copies the ritual buffs 
			// on the proxy to that c'thun, one when a new c'thun buff is made 
			// (or maybe it's a card effect not a trigger? or even an aura style 
			// effect ??) that copies the additional effect to c'thuns in your 
			// hand and board that aren't silenced

			IPlayable proxyCthun;
			if (!controller.SeenCthun)
			{
				// Give the ritual proxy its SETASIDE zone in the creation snapshot before publishing PROXY_CTHUN.
				proxyCthun = Entity.FromCard(in controller, Cards.FromId("OG_279"), zone: controller.SetasideZone);
				proxyCthun[GameTag.REVEALED] = 1;
				controller.ProxyCthun = proxyCthun.Id;
				controller.SeenCthun = true;
			}
			else
			{
				proxyCthun = game.IdEntityDic[controller.ProxyCthun];
			}

			var cthunCard = Cards.FromId("OG_280");
			var entities = new List<IPlayable> {proxyCthun};
			entities.AddRange(controller.BoardZone.GetAll(p => p.Card.IsSameCardAs(cthunCard)));
			entities.AddRange(controller.HandZone.GetAll(p => p.Card.IsSameCardAs(cthunCard)));

			switch (_type)
			{
				case RitualType.Buff:
					if (proxyCthun.OngoingEffect == null)
					{
						foreach (IPlayable p in entities)
						{
							Generic.AddEnchantmentBlock(game, BuffEnchantmentCard, (IPlayable) source, p,
								0, 0, 0);

							((OngoingEnchant) p.OngoingEffect).Count += _amount - 1;
						}

						break;
					}

					foreach (IPlayable p in entities)
						if (p.OngoingEffect == null)
						{
							Generic.AddEnchantmentBlock(game, BuffEnchantmentCard, (IPlayable) source, p,
								0, 0, 0);
							((OngoingEnchant) p.OngoingEffect).Count += _amount - 1;
						}
						else
						{
							((OngoingEnchant) p.OngoingEffect).Count += _amount;
						}

					break;

				case RitualType.Taunt:
					// A redundant Taunt grant skips the enchantment, but the card was still played and the
					// empowerment display still plays, so only the enchantment is guarded here.
					// Per-entity: the on-board C'Thun may lack Taunt (Silenced) even when the proxy
					// still carries it, so a later Geomancer must be able to re-grant.
					foreach (IPlayable p in entities)
						if (p[GameTag.TAUNT] != 1)
							Generic.AddEnchantmentBlock(game, TauntEnchantmentCard, (IPlayable) source, p, 0,
								0, 0);

					break;

				case RitualType.Blade:
					foreach (IPlayable p in entities)
						Generic.AddEnchantmentBlock(game, BladeofCThunEnchantmentCard, (IPlayable) source,
							p, stack.Number,
							stack.Number1, 0);

					break;
			}

			if (_grantTaunt)
				foreach (IPlayable p in entities)
					if (p[GameTag.TAUNT] != 1)
						Generic.AddEnchantmentBlock(game, TauntEnchantmentCard, (IPlayable) source, p, 0,
							0, 0);

			if (_type != RitualType.Check)
			{
				// Settle the proxy's accumulated stats before the ritual display reads them.
				// The proxy is off-board, so this cannot fire a stat-gain trigger.
				(proxyCthun.OngoingEffect as OngoingEnchant)?.Update();
				if (_type == RitualType.Buff || _type == RitualType.Blade)
				{
					// Eyestalk of C'Thun: mirror Attack/Health gains only (not Taunt), idempotently.
					foreach (var eye in controller.BoardZone.GetAll(p => CthunRules.IsEyestalk(p.Card)).OfType<Minion>())
						CthunRules.SyncEyestalk(game, controller, (IPlayable) source, eye);
					foreach (var eye in controller.HandZone.GetAll(p => CthunRules.IsEyestalk(p.Card)).OfType<Minion>())
						CthunRules.SyncEyestalk(game, controller, (IPlayable) source, eye);
				}
				if (game.History)
					PowerHistoryCthunRitual.Publish(source, controller, proxyCthun);
			}

			return TaskState.COMPLETE;
		}
	}
}
