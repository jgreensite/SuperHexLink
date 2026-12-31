using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CoreLogic.Grid
{
    /// <summary>
    /// Positive terrain counts for one zone, ordered by ordinal terrain ID.
    /// </summary>
    public sealed class ZoneTerrainInventory
    {
        public string ZoneId { get; }
        public IReadOnlyDictionary<string, int> Counts { get; }

        public ZoneTerrainInventory(string zoneId, IEnumerable<KeyValuePair<string, int>> counts)
        {
            if (string.IsNullOrWhiteSpace(zoneId))
                throw new ArgumentException("A zone ID is required.", nameof(zoneId));
            if (counts == null)
                throw new ArgumentNullException(nameof(counts));

            var ordered = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var entry in counts)
            {
                if (string.IsNullOrWhiteSpace(entry.Key))
                    throw new ArgumentException($"Zone '{zoneId}' requires a terrain ID.", nameof(counts));
                if (entry.Value <= 0)
                    throw new ArgumentException(
                        $"Zone '{zoneId}' requires a positive count for '{entry.Key}'.", nameof(counts));
                if (ordered.ContainsKey(entry.Key))
                    throw new ArgumentException(
                        $"Zone '{zoneId}' repeats terrain '{entry.Key}'.", nameof(counts));

                ordered.Add(entry.Key, entry.Value);
            }

            if (ordered.Count == 0)
                throw new ArgumentException($"Zone '{zoneId}' has no terrain.", nameof(counts));

            ZoneId = zoneId;
            Counts = new ReadOnlyDictionary<string, int>(ordered);
        }
    }
}
