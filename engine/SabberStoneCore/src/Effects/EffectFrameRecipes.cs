using System;
using System.Collections.Concurrent;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Tasks;
using SabberStoneCore.Formats;

namespace SabberStoneCore.Model.Effects
{
    // Definitions live in the installed module, never in a saved frame. Keys must include module/version.
    internal static class EffectFrameRecipes
    {
        private static readonly ConcurrentDictionary<string, (ISimpleTask[] installed, ISimpleTask[] staged)> Recipes =
            new ConcurrentDictionary<string, (ISimpleTask[], ISimpleTask[])>(StringComparer.Ordinal);

        internal static void Register(string key, ISimpleTask[] tasks)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A versioned effect recipe key is required.", nameof(key));
            if (tasks == null || tasks.Any(t => t == null)) throw new ArgumentException("Effect steps cannot be null.", nameof(tasks));
            var installed = tasks.ToArray();
            // Keep legacy registration semantics and pin one independent graph for all stage matches.
            if (!Recipes.TryAdd(key, (installed, Power.CopyStageRecipe(installed))))
                throw new InvalidOperationException("Duplicate effect recipe: " + key);
        }

        internal static ISimpleTask[] Resolve(string key, Game game) => ResolveDefinition(key, game.OfflinePools?.EraStage);

        internal static ISimpleTask[] ResolveDefinition(string key, ResolvedEraStage stage)
        {
            if (key != null && Recipes.TryGetValue(key, out var tasks))
                return stage == null || stage.UsesInstalledDefinitions ? tasks.installed : tasks.staged;
            return Actions.GeneratedDefinitionRules.ResolveRecipe(key, stage) ??
                throw new NotSupportedException("Unregistered effect recipe: " + key);
        }
    }
}
