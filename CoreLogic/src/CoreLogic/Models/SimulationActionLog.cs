using System.Collections.Generic;
using Newtonsoft.Json;

namespace CoreLogic.Models
{
    /// <summary>
    /// Versioned starting conditions and ordered actions for a seeded simulation.
    /// </summary>
    public sealed class SimulationActionLog
    {
        [JsonProperty("version", Required = Required.Always)]
        public int Version { get; set; } = 1;

        [JsonProperty("seed", Required = Required.Always)]
        public int Seed { get; set; }

        [JsonProperty("playerCount", Required = Required.Always)]
        public int PlayerCount { get; set; }

        [JsonProperty("gridWidth", Required = Required.Always)]
        public int GridWidth { get; set; }

        [JsonProperty("gridHeight", Required = Required.Always)]
        public int GridHeight { get; set; }

        [JsonProperty("actions", Required = Required.Always)]
        public List<SimulationActionRecord> Actions { get; set; } = new List<SimulationActionRecord>();
    }

    public sealed class SimulationActionRecord
    {
        [JsonProperty("actionId", Required = Required.Always)]
        public string ActionId { get; set; }

        [JsonProperty("playerId", Required = Required.Always)]
        public int PlayerId { get; set; }
    }
}
