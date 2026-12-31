using System.Collections.Generic;
using System.Linq;

namespace SuperHexLink.Simulation
{
    internal static class BuildRules
    {
        public static bool CanAfford(HeadlessGameState state, int playerId, Dictionary<ResourceType, int> cost)
        {
            if (state.CurrentTurn.Phase != TurnPhase.Build || state.CurrentTurn.CurrentPlayerId != playerId ||
                !state.Players.TryGetValue(playerId, out var player))
                return false;

            return cost.All(item => player.Resources.TryGetValue(item.Key, out int available) &&
                                    available >= item.Value);
        }

        public static bool CanPlaceSettlement(HeadlessGameState state, int cornerId, int playerId)
        {
            var grid = state.HexGrid;
            if (!grid.Corners.TryGetValue(cornerId, out var corner) || corner.OwnerId != -1)
                return false;

            foreach (int neighbor in grid.GetAdjacentCorners(cornerId))
            {
                if (grid.Corners.TryGetValue(neighbor, out var adjacent) && adjacent.OwnerId != -1)
                    return false;
            }

            // The initial two turns allow placement without an existing road.
            return state.CurrentTurn.TurnNumber <= 2 ||
                   grid.GetIncidentEdges(cornerId).Any(edge => edge.OwnerId == playerId);
        }

        public static bool CanPlaceRoad(HeadlessGameState state, int edgeId, int playerId)
        {
            var grid = state.HexGrid;
            return grid.Edges.TryGetValue(edgeId, out var edge) && edge.OwnerId == -1 &&
                   (ConnectsToNetwork(grid, edge.Corner1Id, playerId) ||
                    ConnectsToNetwork(grid, edge.Corner2Id, playerId));
        }

        private static bool ConnectsToNetwork(HexGridData grid, int cornerId, int playerId)
        {
            if (!grid.Corners.TryGetValue(cornerId, out var corner))
                return false;

            if (corner.OwnerId != -1)
                return corner.OwnerId == playerId;

            return grid.GetIncidentEdges(cornerId).Any(edge => edge.OwnerId == playerId);
        }

        public static bool CanUpgradeToCity(HeadlessGameState state, int cornerId, int playerId)
        {
            return state.HexGrid.Corners.TryGetValue(cornerId, out var corner) && corner.OwnerId == playerId &&
                   state.Players[playerId].Buildings.Values.Any(building =>
                       building.LocationId == cornerId && building.Type == BuildingType.Settlement);
        }
    }
}
