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
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Enchants
{
	public class Power
	{
        internal Power CloneForStage() => CopyStageRecipe(this);

        internal static T CopyStageRecipe<T>(T root) where T : class
        {
            var copied = new Dictionary<object, object>(ReferenceEquality.Instance);
            return (T)Copy(root);

            object Copy(object value)
            {
                if (value == null) return null;
                if (copied.TryGetValue(value, out var existing)) return existing;
                if (value is Array array && array.Rank == 1)
                {
                    var clone = (Array)array.Clone();
                    copied.Add(value, clone);
                    for (int i = 0; i < clone.Length; i++)
                        clone.SetValue(Copy(clone.GetValue(i)), i);
                    return clone;
                }

                var type = value.GetType();
                if (value is IList list && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                {
                    var clone = (IList)Activator.CreateInstance(type);
                    copied.Add(value, clone);
                    foreach (var item in list) clone.Add(Copy(item));
                    return clone;
                }
                // Delegates, card references and immutable effect descriptors retain their registered identities.
                if (!(value is Power || value is ISimpleTask || value is Trigger || value is IAura ||
                      value is Enchant || value is LocationActivation)) return value;

                var recipe = value is Trigger trigger ? trigger.CloneForStage() :
                    typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, null);
                copied.Add(value, recipe);
                if (value is DiscoverThenContinueTask discover) discover.CopyDiscoverMarker((DiscoverThenContinueTask)recipe);
                for (var owner = type; owner != typeof(object); owner = owner.BaseType)
                    foreach (var field in owner.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!field.IsDefined(typeof(NonSerializedAttribute))) field.SetValue(recipe, Copy(field.GetValue(value)));
                return recipe;
            }
        }

		public string InfoCardId { get; set; } = null;

		public IAura Aura { get; set; }

		public Enchant Enchant { get; set; }

		public Trigger Trigger { get; set; }

		public ISimpleTask PowerTask { get; set; }

		private static readonly ConcurrentDictionary<int, int> CardEffectIndices = new ConcurrentDictionary<int, int>();

		internal static void RegisterEffectIndex(int dbfId, int effectIndex) => CardEffectIndices[dbfId] = effectIndex;

		internal static int? EffectIndexFor(Model.Card card) =>
			card != null && CardEffectIndices.TryGetValue(card.AssetId, out int idx) ? idx : (int?)null;

		public LocationActivation LocationActivation { get; set; }
        public LocationTargetKind BattlecryLocationTarget { get; set; }

		public ISimpleTask DeathrattleTask { get; set; }

		public ISimpleTask ComboTask { get; set; }

		public ISimpleTask TopdeckTask { get; set; }

        public ISimpleTask HandEntryTask { get; set; }
        public bool RetainInHeldForm { get; set; }

        internal bool RetainEnchantmentActor { get; set; }
        internal bool CreatesOwnRepeatCopy { get; set; }

		public ISimpleTask OverkillTask { get; set; }

		internal static Power OneTurnStealthEnchantmentPower =>
			new Power
			{
				Enchant = new Enchant(Effects.StealthEff),
				Trigger = new Trigger(TriggerType.TURN_START)
				{
					SingleTask = RemoveEnchantmentTask.Task,
					RemoveAfterTriggered = true,
				}
			};
	}
}
