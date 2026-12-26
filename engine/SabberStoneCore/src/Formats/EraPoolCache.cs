using System.Collections.Concurrent;
using System.Collections.Generic;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Formats
{
    // A derived cache, outside the snapshot codec's closed list of serialized namespaces.
    internal sealed class PoolCache : ConcurrentDictionary<(string, GenerationFormat, CardClass,
        OfflinePoolFilter, int, PoolDestination, bool, int, GenerationBans.Groups), IReadOnlyList<Card>> { }
}
