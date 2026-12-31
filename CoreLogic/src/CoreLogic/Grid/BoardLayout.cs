using System;
using System.Collections.Generic;
using System.Linq;
using SuperHexLink.Simulation;

namespace CoreLogic.Grid
{
    /// <summary>
    /// A board with exactly one zone per included coordinate. Omitted cells are outside the board.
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

        public bool TryGetZone(string id, out BoardZone zone) => _zonesById.TryGetValue(id, out zone);

        public bool TryGetZone(AxialCoord cell, out BoardZone zone) => _zonesByCell.TryGetValue(cell, out zone);

        /// <summary>
        /// Build an independent grid in canonical axial order across all zones.
        /// </summary>
        public HexGridData CreateGrid() => HexGridData.CreateFromCells(_zonesByCell.Keys);
    }
}
