using System;
using System.Collections.Generic;
using System.Linq;
using CoreLogic.Grid;
using NUnit.Framework;

namespace CoreLogic.Tests
{
    public class BoardLayoutTests
    {
        [Test]
        public void CompactBoard_ConnectsTwoStartingSectorsThroughSharedSpace()
        {
            var west = new BoardZone("west", ZoneRole.StartingSector, new[] { new AxialCoord(-1, 0) });
            var east = new BoardZone("east", ZoneRole.StartingSector, new[] { new AxialCoord(1, 0) });
            var center = new BoardZone("center", ZoneRole.OpenSpace, new[] { new AxialCoord(0, 0) });
            var layout = new BoardLayout(new[] { west, center, east });

            var grid = layout.CreateGrid();
            Assert.That(grid.Hexes.Count, Is.EqualTo(3));
            Assert.That(grid.Corners.Count, Is.EqualTo(14));
            Assert.That(grid.Edges.Count, Is.EqualTo(16));
            Assert.That(grid.Hexes[0].Q, Is.EqualTo(-1));
            Assert.That(grid.Hexes[1].Q, Is.Zero);
            Assert.That(grid.Hexes[2].Q, Is.EqualTo(1));
            Assert.That(layout.TryGetZone(new AxialCoord(0, 0), out var shared), Is.True);
            Assert.That(shared, Is.SameAs(center));
            Assert.That(layout.TryGetZone("west", out var start), Is.True);
            Assert.That(start, Is.SameAs(west));
            Assert.That(layout.TryGetZone("WEST", out _), Is.False);
            Assert.That(layout.TryGetZone(new AxialCoord(0, 1), out _), Is.False);
        }

        [Test]
        public void RingBoard_PreservesMembershipAndGeometryAcrossInputOrders()
        {
            var ring = HexGrid.GetNeighbors(new AxialCoord(0, 0)).ToArray();
            var exploration = new BoardZone("outer", ZoneRole.ExplorationRegion, ring.Skip(3));
            var starts = ring.Take(3).Select((cell, index) =>
                new BoardZone($"start-{index}", ZoneRole.StartingSector, new[] { cell }));
            var zones = starts.Append(exploration).ToArray();
            var layout = new BoardLayout(zones);
            var reversed = new BoardLayout(zones.Reverse()
                .Select(zone => new BoardZone(zone.Id, zone.Role, zone.Cells.Reverse())));

            Assert.That(layout.Zones.Select(zone => zone.Id), Is.EqualTo(reversed.Zones.Select(zone => zone.Id)));
            Assert.That(layout.Zones[0], Is.SameAs(exploration));
            Assert.That(layout.TryGetZone(new AxialCoord(0, 0), out _), Is.False);
            var grid = layout.CreateGrid();
            var other = reversed.CreateGrid();
            Assert.That(grid.Hexes.Count, Is.EqualTo(6));
            Assert.That(grid.Corners.Count, Is.EqualTo(24));
            Assert.That(grid.Edges.Count, Is.EqualTo(30));
            foreach (var hex in grid.Hexes.Values)
            {
                var cell = new AxialCoord(hex.Q, hex.R);
                var match = other.Hexes[hex.HexId];
                Assert.That(new AxialCoord(match.Q, match.R), Is.EqualTo(cell));
                Assert.That(layout.TryGetZone(cell, out var zone), Is.True);
                Assert.That(reversed.TryGetZone(cell, out var otherZone), Is.True);
                Assert.That(otherZone.Id, Is.EqualTo(zone.Id));
                Assert.That(otherZone.Role, Is.EqualTo(zone.Role));
                Assert.That(otherZone.Cells, Is.EqualTo(zone.Cells));
                Assert.That(zone.Cells, Does.Contain(cell));
            }

            foreach (var edge in grid.Edges.Values)
                Assert.That(other.Edges[edge.EdgeId], Is.EqualTo(edge));
        }

        [Test]
        public void Layout_SnapshotsInputsAndCreatesIndependentGrids()
        {
            var cells = new List<AxialCoord> { new AxialCoord(2, 0), new AxialCoord(-1, 1) };
            var zone = new BoardZone("main", ZoneRole.OpenSpace, cells);
            var zones = new List<BoardZone> { zone };
            var layout = new BoardLayout(zones);
            cells.Clear();
            zones.Clear();

            Assert.That(layout.Zones.Count, Is.EqualTo(1));
            Assert.That(layout.Zones[0], Is.SameAs(zone));
            Assert.That(zone.Cells[0], Is.EqualTo(new AxialCoord(-1, 1)));
            var grid = layout.CreateGrid();
            grid.Hexes.Clear();
            Assert.That(layout.CreateGrid().Hexes.Count, Is.EqualTo(2));
        }

        [Test]
        public void Zone_RejectsInvalidDefinitionsAndIdentifiesDuplicateCells()
        {
            var cell = new AxialCoord(-2, 3);
            var cells = new[] { cell };
            Assert.Throws<ArgumentException>(() => new BoardZone(" ", ZoneRole.OpenSpace, cells));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardZone("main", (ZoneRole)99, cells));
            Assert.Throws<ArgumentNullException>(() => new BoardZone("main", ZoneRole.OpenSpace, null));
            Assert.Throws<ArgumentException>(() => new BoardZone("main", ZoneRole.OpenSpace, Array.Empty<AxialCoord>()));
            var error = Assert.Throws<ArgumentException>(() =>
                new BoardZone("main", ZoneRole.OpenSpace, new[] { cell, cell }));
            Assert.That(error.Message, Does.Contain("main").And.Contain("(-2,3)"));
        }

        [Test]
        public void Layout_RejectsInvalidZonesAndIdentifiesConflictingMembership()
        {
            var left = new BoardZone("left", ZoneRole.StartingSector, new[] { new AxialCoord(-1, 0) });
            var duplicate = new BoardZone("left", ZoneRole.OpenSpace, new[] { new AxialCoord(1, 0) });
            var right = new BoardZone("right", ZoneRole.OpenSpace, left.Cells);
            Assert.Throws<ArgumentNullException>(() => new BoardLayout(null));
            Assert.Throws<ArgumentException>(() => new BoardLayout(Array.Empty<BoardZone>()));
            Assert.Throws<ArgumentException>(() => new BoardLayout(new[] { left, null }));
            var idError = Assert.Throws<ArgumentException>(() => new BoardLayout(new[] { left, duplicate }));
            Assert.That(idError.Message, Does.Contain("left"));
            var overlap = Assert.Throws<ArgumentException>(() => new BoardLayout(new[] { left, right }));
            Assert.That(overlap.Message, Does.Contain("left").And.Contain("right").And.Contain("(-1,0)"));
        }
    }
}
