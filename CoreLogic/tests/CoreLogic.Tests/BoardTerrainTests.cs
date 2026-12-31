using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CoreLogic.Grid;
using NUnit.Framework;
using SuperHexLink.Simulation;

namespace CoreLogic.Tests
{
    public class BoardTerrainTests
    {
        private static BoardLayout CreateLayout()
        {
            var ring = HexGrid.GetNeighbors(new AxialCoord(0, 0)).ToArray();
            return new BoardLayout(new[]
            {
                new BoardZone("west", ZoneRole.StartingSector, ring.Skip(3)),
                new BoardZone("east", ZoneRole.ExplorationRegion, ring.Take(3))
            });
        }

        private static ZoneTerrainInventory[] CreateInventories()
        {
            return new[]
            {
                new ZoneTerrainInventory("west", new Dictionary<string, int> { ["ice"] = 2, ["rock"] = 1 }),
                new ZoneTerrainInventory("east", new Dictionary<string, int> { ["gas"] = 1, ["rock"] = 2 })
            };
        }

        [Test]
        public void TryGetZone_ReturnsFalseForNullId()
        {
            var layout = CreateLayout();
            Assert.That(layout.TryGetZone((string)null, out var zone), Is.False);
            Assert.That(zone, Is.Null);
        }

        [Test]
        public void Allocation_PreservesEachZoneInventoryAndLeavesGapsEmpty()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var terrain = layout.AllocateTerrain(42, inventories);

            Assert.That(terrain.Count, Is.EqualTo(6));
            Assert.That(terrain.ContainsKey(new AxialCoord(0, 0)), Is.False);
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<AxialCoord, string>)terrain)[new AxialCoord(0, 0)] = "ice");
            foreach (var inventory in inventories)
            {
                Assert.That(layout.TryGetZone(inventory.ZoneId, out var zone), Is.True);
                var assigned = zone.Cells.Select(cell => terrain[cell]).ToArray();
                foreach (var entry in inventory.Counts)
                    Assert.That(assigned.Count(id => id == entry.Key), Is.EqualTo(entry.Value));
            }
        }

        [Test]
        public void Allocation_IsRepeatableAcrossInputOrdersAndVariesBySeed()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var reversed = new BoardLayout(layout.Zones.Reverse().Select(zone =>
                new BoardZone(zone.Id, zone.Role, zone.Cells.Reverse())));
            var reordered = inventories.Reverse().Select(inventory =>
                new ZoneTerrainInventory(inventory.ZoneId, inventory.Counts.Reverse()));
            var first = layout.AllocateTerrain(42, inventories);
            var second = reversed.AllocateTerrain(42, reordered);
            var different = layout.AllocateTerrain(17, inventories);

            Assert.That(second, Is.EquivalentTo(first));
            Assert.That(layout.AllocateTerrain(42, inventories), Is.EquivalentTo(first));
            Assert.That(first.Any(entry => different[entry.Key] != entry.Value), Is.True);
        }

        [Test]
        public void Allocation_DoesNotAdvanceSimulationDice()
        {
            var simulation = HeadlessGameState.CreateInitialState(2, 3, 3, 42);
            var control = simulation.Clone();
            var layout = CreateLayout();
            var inventories = CreateInventories();
            for (int turn = 0; turn < 10; turn++)
            {
                layout.AllocateTerrain(42 + turn, inventories);
                int player = simulation.CurrentTurn.CurrentPlayerId;
                var roll = new RollDiceAction { PlayerId = player };
                simulation = simulation.ApplyAction(roll);
                control = control.ApplyAction(roll);
                Assert.That(simulation.CurrentTurn.DiceRoll, Is.EqualTo(control.CurrentTurn.DiceRoll));
                var end = new EndTurnAction { PlayerId = player };
                simulation = simulation.ApplyAction(end);
                control = control.ApplyAction(end);
            }
        }

        [Test]
        public void Inventory_SnapshotsCountsAndRejectsInvalidTerrain()
        {
            var counts = new Dictionary<string, int> { ["rock"] = 3 };
            var inventory = new ZoneTerrainInventory("east", counts);
            counts.Clear();
            Assert.That(inventory.Counts["rock"], Is.EqualTo(3));

            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory(" ", counts));
            Assert.Throws<ArgumentNullException>(() => new ZoneTerrainInventory("east", null));
            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory("east", counts));
            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory("east", new Dictionary<string, int> { [" "] = 3 }));
            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory("east", new Dictionary<string, int> { ["rock"] = 0 }));
            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory("east", new Dictionary<string, int> { ["rock"] = -1 }));
            Assert.Throws<ArgumentException>(() => new ZoneTerrainInventory("east", inventory.Counts.Concat(inventory.Counts)));
        }

        [Test]
        public void Allocation_RejectsMissingExtraAndDuplicateInventories()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var extra = new ZoneTerrainInventory("other", inventories[0].Counts);
            Assert.Throws<ArgumentNullException>(() => layout.AllocateTerrain(42, null));
            Assert.Throws<ArgumentException>(() => layout.AllocateTerrain(42, new ZoneTerrainInventory[] { null }));
            var missing = Assert.Throws<ArgumentException>(() => layout.AllocateTerrain(42, inventories.Take(1)));
            Assert.That(missing.Message, Does.Contain("east"));
            var unknown = Assert.Throws<ArgumentException>(() => layout.AllocateTerrain(42, inventories.Append(extra)));
            Assert.That(unknown.Message, Does.Contain("other"));
            var duplicate = Assert.Throws<ArgumentException>(() => layout.AllocateTerrain(42, inventories.Append(inventories[0])));
            Assert.That(duplicate.Message, Does.Contain("west"));
        }

        [TestCase(2, 0)]
        [TestCase(4, 0)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void Allocation_ReportsExpectedAndActualCountsBeforeExpandingInventory(int rock, int gas)
        {
            var layout = CreateLayout();
            var counts = new Dictionary<string, int> { ["rock"] = rock };
            if (gas > 0)
                counts.Add("gas", gas);

            var inventories = CreateInventories();
            inventories[1] = new ZoneTerrainInventory("east", counts);
            var error = Assert.Throws<ArgumentException>(() => layout.AllocateTerrain(42, inventories));
            string total = ((long)rock + gas).ToString(CultureInfo.InvariantCulture);
            Assert.That(error.Message, Does.Contain("east").And.Contain("requires 3").And.Contain($"received {total}"));
        }
    }
}
