using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace CoreLogic.Grid
{
    /// <summary>
    /// Positive production token counts for one zone, ordered by ascending token value.
    /// </summary>
    public sealed class ZoneTokenInventory
    {
        public string ZoneId { get; }
        public IReadOnlyDictionary<int, int> Counts { get; }

        public ZoneTokenInventory(string zoneId, IEnumerable<KeyValuePair<int, int>> counts)
        {
            if (string.IsNullOrWhiteSpace(zoneId))
                throw new ArgumentException("A zone ID is required.", nameof(zoneId));
            if (counts == null)
                throw new ArgumentNullException(nameof(counts));

            var ordered = new SortedDictionary<int, int>();
            foreach (var entry in counts)
            {
                if (entry.Key <= 0)
                    throw new ArgumentException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Zone '{0}' requires a positive token value, received {1}.",
                            zoneId,
                            entry.Key),
                        nameof(counts));
                if (entry.Value <= 0)
                    throw new ArgumentException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Zone '{0}' requires a positive count for token {1}.",
                            zoneId,
                            entry.Key),
                        nameof(counts));
                if (ordered.ContainsKey(entry.Key))
                    throw new ArgumentException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Zone '{0}' repeats token {1}.",
                            zoneId,
                            entry.Key),
                        nameof(counts));

                ordered.Add(entry.Key, entry.Value);
            }

            if (ordered.Count == 0)
                throw new ArgumentException($"Zone '{zoneId}' has no tokens.", nameof(counts));

            ZoneId = zoneId;
            Counts = new ReadOnlyDictionary<int, int>(ordered);
        }
    }
}
