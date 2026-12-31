using System.Linq;
using FDL.Library.Numeric;
using NUnit.Framework;
using SuperHexLink.Simulation;

namespace CoreLogic.Tests
{
    public class SeededSimulationTests
    {
        [Test]
        public void RandomStream_HasStableKnownSequence()
        {
            var random = new SeededRandom(42);
            var expected = new[] { 13, 91, 58, 64, 50, 62, 25, 8 };
            var actual = new int[expected.Length];
            for (int i = 0; i < actual.Length; i++)
                actual[i] = random.Next(0, 100);

            CollectionAssert.AreEqual(expected, actual);
        }

        [TestCase(42)]
        [TestCase(0)]
        [TestCase(int.MinValue)]
        public void SameSeedAndActions_ReproduceBoardAndDice(int seed)
        {
            var first = HeadlessGameState.CreateInitialState(3, 5, 5, seed);
            var second = HeadlessGameState.CreateInitialState(3, 5, 5, seed);

            Assert.That(first.HexGrid.Equals(second.HexGrid), Is.True);
            for (int turn = 0; turn < 30; turn++)
            {
                int player = first.CurrentTurn.CurrentPlayerId;
                var roll = new RollDiceAction { PlayerId = player };
                Assert.That(roll.IsValid(first), Is.True);
                first = first.ApplyAction(roll);
                second = second.ApplyAction(roll.Clone());

                Assert.That(first.CurrentTurn.DiceRoll, Is.InRange(2, 12));
                Assert.That(first.CurrentTurn.DiceRoll, Is.EqualTo(second.CurrentTurn.DiceRoll));
                Assert.That(first.Equals(second), Is.True);
                Assert.That(first.EconomicState.Equals(second.EconomicState), Is.True);
                Assert.That(first.VictoryState.Equals(second.VictoryState), Is.True);

                var end = new EndTurnAction { PlayerId = player };
                first = first.ApplyAction(end);
                second = second.ApplyAction(end.Clone());
            }

            Assert.That(first.Equals(second), Is.True);
            Assert.That(first.EconomicState.Equals(second.EconomicState), Is.True);
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentBoards()
        {
            var first = HeadlessGameState.CreateInitialState(2, 5, 5, 42);
            var second = HeadlessGameState.CreateInitialState(2, 5, 5, 43);

            Assert.That(first.HexGrid.Hexes.Any(hex => !hex.Value.Equals(second.HexGrid.Hexes[hex.Key])), Is.True);
        }

        [Test]
        public void Clone_ReplaysSubsequentDiceWithoutSharingRandomState()
        {
            var original = HeadlessGameState.CreateInitialState(2, 3, 3, 17);
            original = original.ApplyAction(new RollDiceAction { PlayerId = 0 });
            original = original.ApplyAction(new EndTurnAction { PlayerId = 0 });
            var branch = original.Clone();

            for (int turn = 0; turn < 12; turn++)
            {
                int player = original.CurrentTurn.CurrentPlayerId;
                var roll = new RollDiceAction { PlayerId = player };
                original = original.ApplyAction(roll);
                branch = branch.ApplyAction(roll.Clone());
                Assert.That(original.CurrentTurn.DiceRoll, Is.EqualTo(branch.CurrentTurn.DiceRoll));
                var end = new EndTurnAction { PlayerId = player };
                original = original.ApplyAction(end);
                branch = branch.ApplyAction(end.Clone());
            }
        }

        [Test]
        public void Clone_BuildsAndUpgradesDoNotChangeTheSourcePlayerOrBoard()
        {
            var source = HeadlessGameState.CreateInitialState(2, 3, 3, 42)
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            var player = source.Players[0];
            foreach (var resource in player.Resources.Keys.ToArray())
                player.Resources[resource] = 10;

            var built = source.Clone();
            var settlement = built.GetValidMoves().OfType<PlaceSettlementAction>().First();
            built = built.ApplyAction(settlement);
            var road = built.GetValidMoves().OfType<PlaceRoadAction>().First();
            built = built.ApplyAction(road);

            Assert.That(player.Buildings, Is.Empty);
            Assert.That(player.Roads, Is.Empty);
            Assert.That(player.Resources[ResourceType.Wood], Is.EqualTo(10));
            Assert.That(player.VictoryPoints, Is.Zero);
            Assert.That(source.HexGrid.Corners[settlement.CornerId].OwnerId, Is.EqualTo(-1));
            Assert.That(source.HexGrid.Edges[road.EdgeId].OwnerId, Is.EqualTo(-1));
            Assert.That(built.Players[0].Resources[ResourceType.Wood], Is.EqualTo(8));

            var branch = built.Clone();
            var upgrade = branch.GetValidMoves().OfType<UpgradeToCityAction>().Single();
            branch = branch.ApplyAction(upgrade);
            branch.Players[0].Roads.Values.Single().ConstructionTurn = 99;
            branch.Players[1].Resources[ResourceType.Wood] = 1;

            Assert.That(branch.Players[0].Buildings.Values.Single().Type, Is.EqualTo(BuildingType.City));
            var builder = built.Players[0];
            Assert.That(builder.Buildings.Values.Single().Type, Is.EqualTo(BuildingType.Settlement));
            Assert.That(built.HexGrid.Corners[settlement.CornerId].BuildingType, Is.EqualTo(BuildingType.Settlement));
            Assert.That(builder.Roads.Values.Single().ConstructionTurn, Is.EqualTo(1));
            Assert.That(builder.Resources[ResourceType.Ore], Is.EqualTo(10));
            Assert.That(builder.VictoryPoints, Is.EqualTo(1));
            Assert.That(built.Players[1].Resources[ResourceType.Wood], Is.Zero);
        }

        [Test]
        public void ExistingUnseededState_CanStillRoll()
        {
            var state = HeadlessGameState.CreateInitialState(2, 3, 3);
            // Existing callers can also construct a state without a random stream.
            var external = new HeadlessGameState
            {
                HexGrid = state.HexGrid,
                Players = state.Players,
                CurrentTurn = state.CurrentTurn
            };

            external = external.ApplyAction(new RollDiceAction { PlayerId = 0 });
            Assert.That(external.CurrentTurn.DiceRoll, Is.InRange(2, 12));
        }
    }
}
