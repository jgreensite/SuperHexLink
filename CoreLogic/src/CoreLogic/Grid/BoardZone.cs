using System;
using System.Collections.Generic;
using System.Linq;

namespace CoreLogic.Grid
{
    public enum ZoneRole
    {
        StartingSector,
        OpenSpace,
        ExplorationRegion
    }

    /// <summary>
    /// A named set of cells. Coordinates are ordered by Q then R.
    /// </summary>
    public sealed class BoardZone
    {
        public string Id { get; }
        public ZoneRole Role { get; }
        public IReadOnlyList<AxialCoord> Cells { get; }

        public BoardZone(string id, ZoneRole role, IEnumerable<AxialCoord> cells)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A zone ID is required.", nameof(id));
            if (!Enum.IsDefined(typeof(ZoneRole), role))
                throw new ArgumentOutOfRangeException(nameof(role), role, $"Unknown role for zone '{id}'.");
            if (cells == null)
                throw new ArgumentNullException(nameof(cells));

            var ordered = cells.OrderBy(cell => cell.Q).ThenBy(cell => cell.R).ToArray();
            if (ordered.Length == 0)
                throw new ArgumentException($"Zone '{id}' must contain at least one cell.", nameof(cells));

            for (int i = 1; i < ordered.Length; i++)
            {
                if (ordered[i].Equals(ordered[i - 1]))
                    throw new ArgumentException($"Zone '{id}' repeats cell {ordered[i]}.", nameof(cells));
            }

            Id = id;
            Role = role;
            Cells = Array.AsReadOnly(ordered);
        }
    }
}
