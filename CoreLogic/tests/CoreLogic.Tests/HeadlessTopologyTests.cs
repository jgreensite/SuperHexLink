using System;
using System.Linq;
using CoreLogic.Grid;
using FDL.Library.Numeric;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SuperHexLink.Simulation;

namespace CoreLogic.Tests
{
    public class HeadlessTopologyTests
    {
        [TestCase(0, 3, 0, 0)]
        [TestCase(1, 1, 6, 6)]
        [TestCase(2, 1, 10, 11)]
        [TestCase(1, 2, 10, 11)]
        [TestCase(2, 2, 16, 19)]
        [TestCase(4, 3, 38, 49)]
        public void Grid_HasUniqueVerticesAndEdges(int width, int height, int corners, int edges)
        {
            var grid = HeadlessGameState.CreateInitialState(2, width, height, 42).HexGrid;
            Assert.That(grid.Corners.Count, Is.EqualTo(corners));
            Assert.That(grid.Edges.Count, Is.EqualTo(edges));
            Assert.That(grid.GetAdjacentCorners(-1), Is.Empty);
            Assert.That(grid.GetAdjacentHexes(-1), Is.Empty);
            Assert.That(grid.Edges.Values.Select(e => (e.Corner1Id, e.Corner2Id)), Is.Unique);

            foreach (var edge in grid.Edges.Values)
            {
                Assert.That(edge.OwnerId, Is.EqualTo(-1));
                Assert.That(edge.Corner1Id, Is.LessThan(edge.Corner2Id));
                Assert.That(grid.GetAdjacentCorners(edge.Corner1Id), Does.Contain(edge.Corner2Id));
                Assert.That(grid.GetAdjacentCorners(edge.Corner2Id), Does.Contain(edge.Corner1Id));
            }

            foreach (var corner in grid.Corners.Values)
            {
                Assert.That(corner.OwnerId, Is.EqualTo(-1));
                Assert.That(corner.BuildingType, Is.EqualTo(BuildingType.None));
                var neighbors = grid.GetAdjacentCorners(corner.CornerId);
                Assert.That(neighbors.Count, Is.InRange(2, 3));
                Assert.That(neighbors, Is.Unique);
                var hexes = grid.GetAdjacentHexes(corner.CornerId);
                Assert.That(hexes.Count, Is.InRange(1, 3));
                Assert.That(hexes, Is.Unique);
            }
        }

        [Test]
        public void EveryAxialNeighborSharesExactlyOneEdgeAndItsEndpoints()
        {
            var grid = HeadlessGameState.CreateInitialState(2, 4, 3, 17).HexGrid;
            var corners = grid.Hexes.Keys.ToDictionary(id => id, id =>
                grid.Corners.Keys.Where(c => grid.GetAdjacentHexes(c).Contains(id)).ToArray());

            foreach (var hex in grid.Hexes.Values)
            {
                var ring = corners[hex.HexId];
                Assert.That(ring.Length, Is.EqualTo(6));
                Assert.That(grid.Edges.Values.Count(e =>
                    ring.Contains(e.Corner1Id) && ring.Contains(e.Corner2Id)), Is.EqualTo(6));

                foreach (var other in grid.Hexes.Values.Where(h => h.HexId > hex.HexId))
                {
                    var shared = ring.Intersect(corners[other.HexId]).ToArray();
                    var distance = HexGrid.Distance(new AxialCoord(hex.Q, hex.R), new AxialCoord(other.Q, other.R));
                    Assert.That(shared.Length, Is.EqualTo(distance == 1 ? 2 : 0));
                    if (distance == 1)
                    {
                        Assert.That(grid.Edges.Values.Count(e =>
                            shared.Contains(e.Corner1Id) && shared.Contains(e.Corner2Id)), Is.EqualTo(1));
                    }
                }
            }
        }

        [Test]
        public void IdsAndAdjacency_AreStableAcrossSeedsAndClones()
        {
            var grid = HeadlessGameState.CreateInitialState(2, 3, 4, 42).HexGrid;
            foreach (var other in new[]
            {
                HeadlessGameState.CreateInitialState(2, 3, 4, 42).HexGrid,
                HeadlessGameState.CreateInitialState(2, 3, 4, 99).HexGrid,
                grid.Clone()
            })
            {
                foreach (var id in grid.Corners.Keys)
                {
                    Assert.That(other.Corners[id].CornerId, Is.EqualTo(id));
                    Assert.That(other.GetAdjacentHexes(id), Is.EqualTo(grid.GetAdjacentHexes(id)));
                    Assert.That(other.GetAdjacentCorners(id), Is.EqualTo(grid.GetAdjacentCorners(id)));
                }

                foreach (var id in grid.Edges.Keys)
                {
                    var edge = other.Edges[id];
                    Assert.That(edge.EdgeId, Is.EqualTo(id));
                    Assert.That(edge.Corner1Id, Is.EqualTo(grid.Edges[id].Corner1Id));
                    Assert.That(edge.Corner2Id, Is.EqualTo(grid.Edges[id].Corner2Id));
                }
            }
        }

        [Test]
        public void Generation_ConsumesOnlyTheOriginalResourceAndProductionDraws()
        {
            var random = new SeededRandom(42);
            var state = HeadlessGameState.CreateInitialState(2, 4, 3, 42);
            foreach (var hex in state.HexGrid.Hexes.Values.OrderBy(h => h.HexId))
            {
                Assert.That(hex.ResourceType, Is.EqualTo((ResourceType)random.Next(0, 6)));
                Assert.That(hex.ProductionNumber, Is.EqualTo(random.Next(2, 13)));
            }

            for (int turn = 0; turn < 12; turn++)
            {
                int player = state.CurrentTurn.CurrentPlayerId;
                state = state.ApplyAction(new RollDiceAction { PlayerId = player });
                Assert.That(state.CurrentTurn.DiceRoll, Is.EqualTo(random.Next(1, 7) + random.Next(1, 7)));
                state = state.ApplyAction(new EndTurnAction { PlayerId = player });
            }
        }

        [Test]
        public void BuildActionsAndMoveGeneration_UseTheSamePlacementAndResourceRules()
        {
            var state = HeadlessGameState.CreateInitialState(2, 2, 2, 42)
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            var grid = state.HexGrid;
            Assert.That(state.GetValidMoves().Single(), Is.TypeOf<AdvancePhaseAction>());

            var resources = state.Players[0].Resources;
            foreach (var resource in resources.Keys.ToArray())
                resources[resource] = 10;

            int corner = grid.Corners.Keys.First(id => grid.GetAdjacentHexes(id).Count == 3);
            var settlement = new PlaceSettlementAction(corner, 0);
            Assert.That(settlement.IsValid(state), Is.True);
            Assert.That(state.GetValidMoves().OfType<PlaceRoadAction>(), Is.Empty);
            state = state.ApplyAction(settlement);

            Assert.That(state.HexGrid.Corners[corner].OwnerId, Is.EqualTo(0));
            Assert.That(state.HexGrid.Corners[corner].BuildingType, Is.EqualTo(BuildingType.Settlement));
            var neighbors = state.HexGrid.GetAdjacentCorners(corner);
            foreach (int neighbor in neighbors)
                Assert.That(new PlaceSettlementAction(neighbor, 0).IsValid(state), Is.False);

            var available = state.GetValidMoves();
            Assert.That(available.OfType<PlaceSettlementAction>().Select(a => a.CornerId),
                Is.EquivalentTo(grid.Corners.Keys.Except(neighbors).Except(new[] { corner })));
            Assert.That(available.OfType<UpgradeToCityAction>().Single().CornerId, Is.EqualTo(corner));
            var roads = available.OfType<PlaceRoadAction>().Select(a => a.EdgeId);
            Assert.That(roads, Is.EquivalentTo(grid.Edges.Values
                .Where(e => e.Corner1Id == corner || e.Corner2Id == corner).Select(e => e.EdgeId)));
            Assert.That(available.All(action => action.IsValid(state)), Is.True);

            var remote = grid.Edges.Values.First(e => e.Corner1Id != corner && e.Corner2Id != corner);
            Assert.That(new PlaceRoadAction(remote.EdgeId, 0).IsValid(state), Is.False);

            var road = available.OfType<PlaceRoadAction>().First();
            state = state.ApplyAction(road);
            Assert.That(state.HexGrid.Edges[road.EdgeId].OwnerId, Is.EqualTo(0));
            Assert.That(road.IsValid(state), Is.False);

            state = state.ApplyAction(available.OfType<UpgradeToCityAction>().Single());
            Assert.That(state.HexGrid.Corners[corner].BuildingType, Is.EqualTo(BuildingType.City));
            Assert.That(state.Players[0].VictoryPoints, Is.EqualTo(2));
        }

        private static HeadlessGameState CreateFundedBoard()
        {
            var state = HeadlessGameState.CreateInitialState(2, 1, 1, 42);
            foreach (var player in state.Players.Values)
                foreach (var resource in player.Resources.Keys.ToArray())
                    player.Resources[resource] = 10;

            return state;
        }

        private static void AssertRejectedWithoutMutation(HeadlessGameState state, IGameAction action)
        {
            var before = JToken.FromObject(state);
            Assert.Throws<InvalidOperationException>(() => state.ApplyAction(action));
            Assert.That(JToken.FromObject(state), Is.EqualTo(before));
        }

        [Test]
        public void ApplyAction_LegalBuildsLeaveTheInputAndSiblingBranchesIndependent()
        {
            var source = CreateFundedBoard().ApplyAction(new RollDiceAction { PlayerId = 0 });
            var before = JToken.FromObject(source);
            var settlement = new PlaceSettlementAction(0, 0);
            var first = source.ApplyAction(settlement);
            Assert.That(JToken.FromObject(source), Is.EqualTo(before));
            Assert.That(settlement.IsValid(source), Is.True);

            var sibling = source.ApplyAction(settlement);
            var withRoad = first.ApplyAction(new PlaceRoadAction(0, 0));
            var city = withRoad.ApplyAction(new UpgradeToCityAction(0, 0));

            Assert.That(first.HexGrid.Edges[0].OwnerId, Is.EqualTo(-1));
            Assert.That(first.Players[0].Roads, Is.Empty);
            Assert.That(withRoad.HexGrid.Edges[0].OwnerId, Is.Zero);
            Assert.That(withRoad.Players[0].Buildings.Values.Single().Type, Is.EqualTo(BuildingType.Settlement));
            Assert.That(city.Players[0].Buildings.Values.Single().Type, Is.EqualTo(BuildingType.City));
            Assert.That(city.Players[0].VictoryPoints, Is.EqualTo(2));
            Assert.That(JToken.FromObject(sibling), Is.EqualTo(JToken.FromObject(first)));
            Assert.That(JToken.FromObject(source), Is.EqualTo(before));
        }

        [Test]
        public void ApplyAction_RejectsUnaffordableAndStaleBuildsBeforeMutation()
        {
            var state = HeadlessGameState.CreateInitialState(2, 1, 1, 42)
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            var settlement = new PlaceSettlementAction(0, 0);
            AssertRejectedWithoutMutation(state, settlement);

            state = CreateFundedBoard();
            AssertRejectedWithoutMutation(state, settlement);
            state = state.ApplyAction(new RollDiceAction { PlayerId = 0 });
            AssertRejectedWithoutMutation(state, new PlaceSettlementAction(0, 1));
            AssertRejectedWithoutMutation(state, new PlaceSettlementAction(99, 0));
            state = state.ApplyAction(settlement);
            AssertRejectedWithoutMutation(state, settlement);
            AssertRejectedWithoutMutation(state, new PlaceSettlementAction(1, 0));
            state = state.ApplyAction(new UpgradeToCityAction(0, 0));
            AssertRejectedWithoutMutation(state, new UpgradeToCityAction(0, 0));
        }

        [Test]
        public void Settlement_RequiresRoadStartingOnTurnThree()
        {
            var state = CreateFundedBoard().ApplyAction(new EndTurnAction { PlayerId = 0 })
                .ApplyAction(new RollDiceAction { PlayerId = 1 });
            Assert.That(new PlaceSettlementAction(0, 1).IsValid(state), Is.True);
            state = state.ApplyAction(new EndTurnAction { PlayerId = 1 })
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            Assert.That(state.CurrentTurn.TurnNumber, Is.EqualTo(3));
            AssertRejectedWithoutMutation(state, new PlaceSettlementAction(0, 0));
        }

        [Test]
        public void Road_CannotOverwriteAnOpponentOrExtendThroughTheirSettlement()
        {
            // On one hex, edges 0, 1 and 2 connect corners 0 through 3 in order.
            var state = CreateFundedBoard()
                .ApplyAction(new RollDiceAction { PlayerId = 0 })
                .ApplyAction(new PlaceSettlementAction(0, 0))
                .ApplyAction(new PlaceRoadAction(0, 0))
                .ApplyAction(new PlaceRoadAction(1, 0))
                .ApplyAction(new EndTurnAction { PlayerId = 0 })
                .ApplyAction(new RollDiceAction { PlayerId = 1 })
                .ApplyAction(new PlaceSettlementAction(2, 1));

            AssertRejectedWithoutMutation(state, new PlaceRoadAction(1, 1));
            state = state.ApplyAction(new EndTurnAction { PlayerId = 1 })
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            AssertRejectedWithoutMutation(state, new PlaceRoadAction(2, 0));
            Assert.That(new PlaceRoadAction(5, 0).IsValid(state), Is.True);
        }

        [Test]
        public void EditedEdges_UpdateAdjacencyAndSettlementConnectivity()
        {
            var state = CreateFundedBoard()
                .ApplyAction(new EndTurnAction { PlayerId = 0 })
                .ApplyAction(new EndTurnAction { PlayerId = 1 })
                .ApplyAction(new RollDiceAction { PlayerId = 0 });
            var grid = state.HexGrid;
            var settlement = new PlaceSettlementAction(0, 0);
            Assert.That(settlement.IsValid(state), Is.False);

            grid.Edges.Add(6, new EdgeData { EdgeId = 6, Corner1Id = 0, Corner2Id = 3, OwnerId = 0 });
            Assert.That(grid.GetAdjacentCorners(0), Is.EqualTo(new[] { 1, 3, 5 }));
            Assert.That(settlement.IsValid(state), Is.True);

            grid.Edges.Remove(6);
            grid.Edges[0] = new EdgeData { EdgeId = 0, Corner1Id = 1, Corner2Id = 3, OwnerId = 0 };
            Assert.That(grid.GetAdjacentCorners(0), Is.EqualTo(new[] { 5 }));
            Assert.That(grid.GetAdjacentCorners(3), Is.EqualTo(new[] { 1, 2, 4 }));
            AssertRejectedWithoutMutation(state, settlement);
            Assert.That(new PlaceSettlementAction(3, 0).IsValid(state), Is.True);
        }

        [Test]
        public void Production_UsesOnlyTheHexesIncidentToTheBuilding()
        {
            var state = HeadlessGameState.CreateInitialState(2, 3, 3, 42);
            var grid = state.HexGrid;
            int corner = grid.Corners.Keys.First(id => grid.GetAdjacentHexes(id).Count == 3);
            var preview = state.Clone().ApplyAction(new RollDiceAction { PlayerId = 0 });
            foreach (int id in grid.Hexes.Keys.ToArray())
            {
                var hex = grid.Hexes[id];
                hex.ResourceType = ResourceType.Wood;
                hex.ProductionNumber = preview.CurrentTurn.DiceRoll;
                grid.Hexes[id] = hex;
            }

            var site = grid.Corners[corner];
            site.OwnerId = 0;
            site.BuildingType = BuildingType.Settlement;
            grid.Corners[corner] = site;
            state.Players[0].Buildings.Add(1, new BuildingState
            {
                BuildingId = 1,
                LocationId = corner,
                Type = BuildingType.Settlement
            });
            state = state.ApplyAction(new RollDiceAction { PlayerId = 0 });
            Assert.That(state.Players[0].Resources[ResourceType.Wood], Is.EqualTo(3));
            Assert.That(state.EconomicState.TotalResourcesProduced, Is.EqualTo(3));
        }
    }
}
