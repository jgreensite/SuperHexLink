using System;
using System.Collections.Generic;
using CoreLogic.Models;
using Newtonsoft.Json;

namespace CoreLogic.Serialization
{
    public static class SimulationActionLogSerializer
    {
        // Versions 2 and 3 store the exact simulation resource names in the wire format.
        private static readonly HashSet<string> TradeResourceNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Wood", "Brick", "Sheep", "Wheat", "Ore", "Gold"
        };

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            TypeNameHandling = TypeNameHandling.None
        };

        public static string Serialize(SimulationActionLog log)
        {
            Validate(log);
            return JsonConvert.SerializeObject(log, Settings);
        }

        public static SimulationActionLog Deserialize(string json)
        {
            var log = JsonConvert.DeserializeObject<SimulationActionLog>(json, Settings);
            Validate(log);
            return log;
        }

        public static void Validate(SimulationActionLog log)
        {
            if (log == null)
                throw new ArgumentNullException(nameof(log));
            if (log.Version < 1 || log.Version > 3)
                throw new ArgumentException($"Unsupported simulation action log version {log.Version}.", nameof(log));
            if ((log.Version == 3) != (log.Opening != null))
                throw new ArgumentException("An opening is required for version 3 and forbidden in older logs.", nameof(log));
            if (log.PlayerCount <= 0 || log.GridWidth <= 0 || log.GridHeight <= 0 ||
                (long)log.GridWidth * log.GridHeight > int.MaxValue)
                throw new ArgumentException("Invalid simulation starting dimensions.", nameof(log));
            if (log.Actions == null)
                throw new ArgumentException("Action list is required.", nameof(log));

            for (int index = 0; index < log.Actions.Count; index++)
            {
                var action = log.Actions[index];
                if (action == null || string.IsNullOrWhiteSpace(action.ActionId) ||
                    action.PlayerId < 0 || action.PlayerId >= log.PlayerCount)
                    throw new ArgumentException($"Invalid action at index {index}.", nameof(log));

                ValidatePayload(action, log.Version, index);
            }
        }

        private static void ValidatePayload(SimulationActionRecord action, int version, int index)
        {
            bool hasTrade = action.FromResource != null || action.ToResource != null ||
                            action.GiveAmount.HasValue || action.GetAmount.HasValue;
            bool hasLocation = action.CornerId.HasValue || action.EdgeId.HasValue;
            bool valid;

            switch (action.ActionId)
            {
                case "roll_dice":
                case "end_turn":
                    valid = !hasLocation && !hasTrade;
                    break;
                case "advance_phase":
                    valid = version == 3 && !hasLocation && !hasTrade;
                    break;
                case "place_settlement":
                case "upgrade_to_city":
                    valid = version >= 2 && action.CornerId >= 0 && !action.EdgeId.HasValue && !hasTrade;
                    break;
                case "place_road":
                    valid = version >= 2 && action.EdgeId >= 0 && !action.CornerId.HasValue && !hasTrade;
                    break;
                case "bank_trade":
                    valid = version >= 2 && !hasLocation &&
                            TradeResourceNames.Contains(action.FromResource) &&
                            TradeResourceNames.Contains(action.ToResource) &&
                            action.GiveAmount > 0 && action.GetAmount > 0;
                    break;
                default:
                    throw new NotSupportedException($"Action '{action.ActionId}' at index {index} is unsupported.");
            }

            if (!valid)
                throw new ArgumentException($"Invalid payload for action '{action.ActionId}' at index {index}.");
        }
    }
}
