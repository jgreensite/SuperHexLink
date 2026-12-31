using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using FDL.Library.Numeric;
using SuperHexLink.Simulation;
using SuperHexLink.Validation;

namespace CoreLogic.Grid
{
    /// <summary>
    /// A board with exactly one zone per included coordinate. Omitted cells are outside the board.
    /// Disconnected layouts are permitted; callers validating connectivity should inspect <see cref="CreateGrid"/>.
    /// </summary>
    public sealed class BoardLayout
    {
        private readonly Dictionary<string, BoardZone> _zonesById = new Dictionary<string, BoardZone>(StringComparer.Ordinal);
        private readonly Dictionary<AxialCoord, BoardZone> _zonesByCell = new Dictionary<AxialCoord, BoardZone>();

        public IReadOnlyList<BoardZone> Zones { get; }

        public BoardLayout(IEnumerable<BoardZone> zones)
        {
            if (zones == null)
                throw new ArgumentNullException(nameof(zones));

            foreach (var zone in zones)
            {
                if (zone == null)
                    throw new ArgumentException("A board cannot contain a null zone.", nameof(zones));
                if (_zonesById.ContainsKey(zone.Id))
                    throw new ArgumentException($"Duplicate zone ID '{zone.Id}'.", nameof(zones));

                _zonesById.Add(zone.Id, zone);
                foreach (var cell in zone.Cells)
                {
                    if (_zonesByCell.TryGetValue(cell, out var existing))
                        throw new ArgumentException(
                            $"Cell {cell} belongs to both '{existing.Id}' and '{zone.Id}'.", nameof(zones));

                    _zonesByCell.Add(cell, zone);
                }
            }

            if (_zonesById.Count == 0)
                throw new ArgumentException("A board must contain at least one zone.", nameof(zones));

            Zones = Array.AsReadOnly(_zonesById.Values.OrderBy(zone => zone.Id, StringComparer.Ordinal).ToArray());
        }

        public bool TryGetZone(string id, out BoardZone zone)
        {
            if (id == null)
            {
                zone = null;
                return false;
            }

            return _zonesById.TryGetValue(id, out zone);
        }

        public bool TryGetZone(AxialCoord cell, out BoardZone zone) => _zonesByCell.TryGetValue(cell, out zone);

        /// <summary>
        /// Assign terrain to each cell using a layout-local seed. Every zone must have exactly
        /// one inventory whose total matches its cell count.
        /// </summary>
        public IReadOnlyDictionary<AxialCoord, string> AllocateTerrain(
            int seed, IEnumerable<ZoneTerrainInventory> inventories)
        {
            if (inventories == null)
                throw new ArgumentNullException(nameof(inventories));

            var byZone = new Dictionary<string, ZoneTerrainInventory>(StringComparer.Ordinal);
            foreach (var inventory in inventories)
            {
                if (inventory == null)
                    throw new ArgumentException("A terrain inventory cannot be null.", nameof(inventories));
                if (!TryGetZone(inventory.ZoneId, out var zone))
                    throw new ArgumentException($"Unknown zone '{inventory.ZoneId}'.", nameof(inventories));
                if (byZone.ContainsKey(zone.Id))
                    throw new ArgumentException($"Duplicate inventory for zone '{zone.Id}'.", nameof(inventories));

                long total = inventory.Counts.Values.Sum(count => (long)count);
                if (total != zone.Cells.Count)
                    throw new ArgumentException(
                        $"Zone '{zone.Id}' requires {zone.Cells.Count} terrain cells, received {total}.",
                        nameof(inventories));

                byZone.Add(zone.Id, inventory);
            }

            foreach (var zone in Zones)
                if (!byZone.ContainsKey(zone.Id))
                    throw new ArgumentException($"Missing inventory for zone '{zone.Id}'.", nameof(inventories));

            var random = new SeededRandom(seed);
            var result = new Dictionary<AxialCoord, string>(_zonesByCell.Count);
            foreach (var zone in Zones)
            {
                var terrain = new List<string>(zone.Cells.Count);
                foreach (var entry in byZone[zone.Id].Counts)
                    for (int i = 0; i < entry.Value; i++)
                        terrain.Add(entry.Key);

                // Fisher-Yates shuffle over the canonical inventory, independent of input order.
                for (int i = terrain.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(0, i + 1);
                    (terrain[i], terrain[swap]) = (terrain[swap], terrain[i]);
                }

                for (int i = 0; i < zone.Cells.Count; i++)
                    result.Add(zone.Cells[i], terrain[i]);
            }

            return new ReadOnlyDictionary<AxialCoord, string>(result);
        }

        /// <summary>
        /// Assign production tokens to eligible (non-excluded) cells in each zone using a
        /// layout-local seed. Zones with eligible cells must have exactly one inventory whose
        /// total matches their eligible cell count; fully excluded zones must have no inventory.
        /// </summary>
        public IReadOnlyDictionary<AxialCoord, int> AllocateTokens(
            int seed,
            IEnumerable<ZoneTokenInventory> inventories,
            IEnumerable<AxialCoord> excludedCells = null)
        {
            if (inventories == null)
                throw new ArgumentNullException(nameof(inventories));

            var excluded = new HashSet<AxialCoord>();
            if (excludedCells != null)
            {
                foreach (var cell in excludedCells)
                {
                    if (!_zonesByCell.ContainsKey(cell))
                        throw new ArgumentException($"Excluded cell {cell} is outside the board layout.", nameof(excludedCells));

                    excluded.Add(cell);
                }
            }

            var eligibleByZone = new Dictionary<string, List<AxialCoord>>(StringComparer.Ordinal);
            foreach (var zone in Zones)
            {
                var eligible = new List<AxialCoord>(zone.Cells.Count);
                foreach (var cell in zone.Cells)
                {
                    if (!excluded.Contains(cell))
                        eligible.Add(cell);
                }

                eligibleByZone.Add(zone.Id, eligible);
            }

            var byZone = new Dictionary<string, ZoneTokenInventory>(StringComparer.Ordinal);
            foreach (var inventory in inventories)
            {
                if (inventory == null)
                    throw new ArgumentException("A token inventory cannot be null.", nameof(inventories));
                if (!TryGetZone(inventory.ZoneId, out var zone))
                    throw new ArgumentException($"Unknown zone '{inventory.ZoneId}'.", nameof(inventories));
                if (byZone.ContainsKey(zone.Id))
                    throw new ArgumentException($"Duplicate token inventory for zone '{zone.Id}'.", nameof(inventories));

                int expected = eligibleByZone[zone.Id].Count;
                long total = inventory.Counts.Values.Sum(count => (long)count);
                if (total != expected)
                    throw new ArgumentException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Zone '{0}' requires {1} token cells, received {2}.",
                            zone.Id,
                            expected,
                            total),
                        nameof(inventories));

                byZone.Add(zone.Id, inventory);
            }

            foreach (var zone in Zones)
            {
                if (eligibleByZone[zone.Id].Count > 0 && !byZone.ContainsKey(zone.Id))
                    throw new ArgumentException($"Missing token inventory for zone '{zone.Id}'.", nameof(inventories));
            }

            var random = new SeededRandom(seed);
            var result = new Dictionary<AxialCoord, int>();
            foreach (var zone in Zones)
            {
                var eligible = eligibleByZone[zone.Id];
                if (eligible.Count == 0)
                    continue;

                var tokens = new List<int>(eligible.Count);
                foreach (var entry in byZone[zone.Id].Counts)
                    for (int i = 0; i < entry.Value; i++)
                        tokens.Add(entry.Key);

                // Fisher-Yates shuffle over the canonical inventory, independent of input order.
                for (int i = tokens.Count - 1; i > 0; i--)
                {
                    int swap = random.Next(0, i + 1);
                    (tokens[i], tokens[swap]) = (tokens[swap], tokens[i]);
                }

                for (int i = 0; i < eligible.Count; i++)
                    result.Add(eligible[i], tokens[i]);
            }

            return new ReadOnlyDictionary<AxialCoord, int>(result);
        }

        /// <summary>
        /// Validate that all assigned token cells belong to this layout and that no two adjacent
        /// cells both carry tokens in <paramref name="restrictedTokens"/>. Adjacent pairs are
        /// reported once in canonical axial order.
        /// </summary>
        public MapValidationResult ValidateTokenAdjacency(
            IReadOnlyDictionary<AxialCoord, int> tokensByCell,
            IEnumerable<int> restrictedTokens)
        {
            if (tokensByCell == null)
                throw new ArgumentNullException(nameof(tokensByCell));
            if (restrictedTokens == null)
                throw new ArgumentNullException(nameof(restrictedTokens));

            var restricted = new HashSet<int>(restrictedTokens);
            var result = new MapValidationResult();

            foreach (var cell in tokensByCell.Keys.OrderBy(coord => coord.Q).ThenBy(coord => coord.R))
            {
                if (!_zonesByCell.ContainsKey(cell))
                {
                    result.AddError(
                        ValidationCategory.NumConfig,
                        $"Token assigned to cell {cell} outside the board layout.",
                        cell.Q,
                        cell.R);
                    continue;
                }

                int token = tokensByCell[cell];
                if (!restricted.Contains(token))
                    continue;

                foreach (var neighbor in HexGrid.GetNeighbors(cell).OrderBy(coord => coord.Q).ThenBy(coord => coord.R))
                {
                    bool isCanonicalPair = neighbor.Q > cell.Q || (neighbor.Q == cell.Q && neighbor.R > cell.R);
                    if (!isCanonicalPair || !_zonesByCell.ContainsKey(neighbor))
                        continue;

                    if (tokensByCell.TryGetValue(neighbor, out int neighborToken) && restricted.Contains(neighborToken))
                    {
                        var issue = ValidationIssue.Error(
                            ValidationCategory.NumConfig,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Adjacent restricted tokens {0} at {1} and {2} at {3}.",
                                token,
                                cell,
                                neighborToken,
                                neighbor),
                            cell.Q,
                            cell.R);
                        issue.FieldName = "ProductionNumber";
                        issue.CurrentValue = string.Format(CultureInfo.InvariantCulture, "{0},{1}", token, neighborToken);
                        result.AddIssue(issue);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Build an independent grid in canonical axial order across all zones.
        /// </summary>
        public HexGridData CreateGrid() => HexGridData.CreateFromCells(_zonesByCell.Keys);
    }
}
