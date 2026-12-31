using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FDL.Library.Numeric;
using SuperHexLink.Simulation;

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
        /// Build an independent grid in canonical axial order across all zones.
        /// </summary>
        public HexGridData CreateGrid() => HexGridData.CreateFromCells(_zonesByCell.Keys);
    }
}
