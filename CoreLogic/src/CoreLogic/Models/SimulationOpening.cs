using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using SuperHexLink.Simulation;

namespace CoreLogic.Models
{
    /// <summary>
    /// Starting inventory for each player. Placement is recorded as ordinary build actions.
    /// </summary>
    public sealed class SimulationOpening
    {
        [JsonProperty("wood", Required = Required.Always)]
        public int Wood { get; }

        [JsonProperty("brick", Required = Required.Always)]
        public int Brick { get; }

        [JsonProperty("sheep", Required = Required.Always)]
        public int Sheep { get; }

        [JsonProperty("wheat", Required = Required.Always)]
        public int Wheat { get; }

        [JsonProperty("ore", Required = Required.Always)]
        public int Ore { get; }

        [JsonProperty("gold", Required = Required.Always)]
        public int Gold { get; }

        [JsonConstructor]
        public SimulationOpening(int wood, int brick, int sheep, int wheat, int ore, int gold)
        {
            if (wood < 0 || brick < 0 || sheep < 0 || wheat < 0 || ore < 0 || gold < 0)
                throw new ArgumentException("Starting resources must be nonnegative.");

            Wood = wood;
            Brick = brick;
            Sheep = sheep;
            Wheat = wheat;
            Ore = ore;
            Gold = gold;
        }

        internal static SimulationOpening Empty { get; } = new SimulationOpening(0, 0, 0, 0, 0, 0);

        internal Dictionary<ResourceType, int> CreateInventory()
        {
            return new Dictionary<ResourceType, int>
            {
                [ResourceType.Wood] = Wood,
                [ResourceType.Brick] = Brick,
                [ResourceType.Sheep] = Sheep,
                [ResourceType.Wheat] = Wheat,
                [ResourceType.Ore] = Ore,
                [ResourceType.Gold] = Gold
            };
        }
    }
}
