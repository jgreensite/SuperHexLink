using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CoreLogic.Grid;
using NUnit.Framework;
using SuperHexLink.Simulation;
using SuperHexLink.Validation;

namespace CoreLogic.Tests
{
    public class BoardTokenTests
    {
        private static readonly int[] RestrictedHighPips = { 6, 8 };

        private static BoardLayout CreateLayout()
        {
            var ring = HexGrid.GetNeighbors(new AxialCoord(0, 0)).ToArray();
            return new BoardLayout(new[]
            {
                new BoardZone("west", ZoneRole.StartingSector, ring.Skip(3)),
                new BoardZone("east", ZoneRole.ExplorationRegion, ring.Take(3)),
                new BoardZone("space", ZoneRole.OpenSpace, new[] { new AxialCoord(0, 0) })
            });
        }

        private static ZoneTokenInventory[] CreateInventories()
        {
            return new[]
            {
                new ZoneTokenInventory("west", new Dictionary<int, int> { [4] = 1, [6] = 1, [9] = 1 }),
                new ZoneTokenInventory("east", new Dictionary<int, int> { [5] = 1, [8] = 1, [10] = 1 })
            };
        }

        [Test]
        public void AllocateTokens_PreservesInventoriesAndSkipsExcludedCells()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var excluded = new[] { new AxialCoord(0, 0), new AxialCoord(0, 0) };
            var tokens = layout.AllocateTokens(42, inventories, excluded);

            Assert.That(tokens.Count, Is.EqualTo(6));
            Assert.That(tokens.ContainsKey(new AxialCoord(0, 0)), Is.False);
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<AxialCoord, int>)tokens)[new AxialCoord(0, 0)] = 6);

            foreach (var inventory in inventories)
            {
                Assert.That(layout.TryGetZone(inventory.ZoneId, out var zone), Is.True);
                var assigned = zone.Cells.Select(cell => tokens[cell]).ToArray();
                foreach (var entry in inventory.Counts)
                    Assert.That(assigned.Count(value => value == entry.Key), Is.EqualTo(entry.Value));
            }
        }

        [Test]
        public void AllocateTokens_IsRepeatableAcrossInputOrdersAndVariesBySeed()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var excluded = new[] { new AxialCoord(0, 0) };
            var reversed = new BoardLayout(layout.Zones.Reverse().Select(zone =>
                new BoardZone(zone.Id, zone.Role, zone.Cells.Reverse())));
            var reordered = inventories.Reverse().Select(inventory =>
                new ZoneTokenInventory(inventory.ZoneId, inventory.Counts.Reverse()));

            var first = layout.AllocateTokens(42, inventories, excluded);
            var second = reversed.AllocateTokens(42, reordered, excluded);
            var different = layout.AllocateTokens(19, inventories, excluded);

            Assert.That(second, Is.EquivalentTo(first));
            Assert.That(layout.AllocateTokens(42, inventories, excluded), Is.EquivalentTo(first));
            Assert.That(first.Any(entry => different[entry.Key] != entry.Value), Is.True);
        }

        [Test]
        public void AllocateTokens_DoesNotAdvanceSimulationDice()
        {
            var simulation = HeadlessGameState.CreateInitialState(2, 3, 3, 42);
            var control = simulation.Clone();
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var excluded = new[] { new AxialCoord(0, 0) };

            for (int turn = 0; turn < 10; turn++)
            {
                layout.AllocateTokens(42 + turn, inventories, excluded);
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
        public void Inventory_SnapshotsCountsAndRejectsInvalidTokens()
        {
            var counts = new Dictionary<int, int> { [6] = 2 };
            var inventory = new ZoneTokenInventory("east", counts);
            counts.Clear();
            Assert.That(inventory.Counts[6], Is.EqualTo(2));
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<int, int>)inventory.Counts)[8] = 1);

            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory(" ", counts));
            Assert.Throws<ArgumentNullException>(() => new ZoneTokenInventory("east", null));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", counts));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", new Dictionary<int, int> { [0] = 1 }));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", new Dictionary<int, int> { [-6] = 1 }));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", new Dictionary<int, int> { [6] = 0 }));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", new Dictionary<int, int> { [6] = -1 }));
            Assert.Throws<ArgumentException>(() => new ZoneTokenInventory("east", inventory.Counts.Concat(inventory.Counts)));
        }

        [Test]
        public void AllocateTokens_RejectsInvalidInventoriesAndExcludedCells()
        {
            var layout = CreateLayout();
            var inventories = CreateInventories();
            var excluded = new[] { new AxialCoord(0, 0) };
            var spaceInventory = new ZoneTokenInventory("space", new Dictionary<int, int> { [3] = 1 });
            var unknown = new ZoneTokenInventory("other", inventories[0].Counts);

            Assert.Throws<ArgumentNullException>(() => layout.AllocateTokens(42, null));
            Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, new ZoneTokenInventory[] { null }, excluded));
            Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, inventories, new[] { new AxialCoord(9, 9) }));

            var missing = Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, inventories.Take(1), excluded));
            Assert.That(missing.Message, Does.Contain("east"));
            var extra = Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, inventories.Append(unknown), excluded));
            Assert.That(extra.Message, Does.Contain("other"));
            var duplicate = Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, inventories.Append(inventories[0]), excluded));
            Assert.That(duplicate.Message, Does.Contain("west"));
            var unexpected = Assert.Throws<ArgumentException>(() => layout.AllocateTokens(42, inventories.Append(spaceInventory), excluded));
            Assert.That(unexpected.Message, Does.Contain("space").And.Contain("requires 0").And.Contain("received 1"));
        }

        [TestCase(2, 0)]
        [TestCase(4, 0)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void AllocateTokens_ReportsExpectedAndActualCountsBeforeExpanding(int sixes, int eights)
        {
            var layout = CreateLayout();
            var counts = new Dictionary<int, int> { [6] = sixes };
            if (eights > 0)
                counts.Add(8, eights);

            var inventories = CreateInventories();
            inventories[1] = new ZoneTokenInventory("east", counts);
            var error = Assert.Throws<ArgumentException>(() =>
                layout.AllocateTokens(42, inventories, new[] { new AxialCoord(0, 0) }));
            string total = ((long)sixes + eights).ToString(CultureInfo.InvariantCulture);
            Assert.That(error.Message, Does.Contain("east").And.Contain("requires 3").And.Contain($"received {total}"));
        }

        [Test]
        public void ValidateTokenAdjacency_ReportsEachAdjacentRestrictedPairOnceInOrder()
        {
            var layout = new BoardLayout(new[]
            {
                new BoardZone("main", ZoneRole.ExplorationRegion, new[]
                {
                    new AxialCoord(0, 0),
                    new AxialCoord(1, 0),
                    new AxialCoord(0, 1),
                    new AxialCoord(-1, 1)
                })
            });

            var invalidTokens = new Dictionary<AxialCoord, int>
            {
                [new AxialCoord(0, 0)] = 6,
                [new AxialCoord(1, 0)] = 8,
                [new AxialCoord(0, 1)] = 6,
                [new AxialCoord(-1, 1)] = 5
            };

            var invalidResult = layout.ValidateTokenAdjacency(invalidTokens, RestrictedHighPips);
            Assert.That(invalidResult.IsValid, Is.False);
            Assert.That(invalidResult.ErrorCount, Is.EqualTo(3));
            Assert.That(invalidResult.Issues.All(issue => issue.Category == ValidationCategory.NumConfig), Is.True);
            Assert.That(invalidResult.Issues.All(issue => issue.FieldName == "ProductionNumber"), Is.True);
            Assert.That(invalidResult.Issues[0].Message, Does.Contain("(0,0)").And.Contain("(0,1)"));
            Assert.That(invalidResult.Issues[1].Message, Does.Contain("(0,0)").And.Contain("(1,0)"));
            Assert.That(invalidResult.Issues[2].Message, Does.Contain("(0,1)").And.Contain("(1,0)"));

            var validTokens = new Dictionary<AxialCoord, int>
            {
                [new AxialCoord(0, 0)] = 4,
                [new AxialCoord(1, 0)] = 6,
                [new AxialCoord(0, 1)] = 5,
                [new AxialCoord(-1, 1)] = 8
            };
            var validResult = layout.ValidateTokenAdjacency(validTokens, RestrictedHighPips);
            Assert.That(validResult.IsValid, Is.True);
            Assert.That(validResult.TotalIssues, Is.Zero);
        }

        [Test]
        public void ValidateTokenAdjacency_RejectsNullsAndFlagsOutOfLayoutCells()
        {
            var layout = CreateLayout();
            var tokens = new Dictionary<AxialCoord, int>
            {
                [new AxialCoord(5, 5)] = 6,
                [new AxialCoord(0, 0)] = 8
            };

            Assert.Throws<ArgumentNullException>(() => layout.ValidateTokenAdjacency(null, RestrictedHighPips));
            Assert.Throws<ArgumentNullException>(() => layout.ValidateTokenAdjacency(tokens, null));

            var result = layout.ValidateTokenAdjacency(tokens, Array.Empty<int>());
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.ErrorCount, Is.EqualTo(1));
            Assert.That(result.Issues[0].Category, Is.EqualTo(ValidationCategory.NumConfig));
            Assert.That(result.Issues[0].Message, Does.Contain("(5,5)"));
        }
    }
}
