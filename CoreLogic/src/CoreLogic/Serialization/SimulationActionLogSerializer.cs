using System;
using CoreLogic.Models;
using Newtonsoft.Json;

namespace CoreLogic.Serialization
{
    public static class SimulationActionLogSerializer
    {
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
            if (log.Version != 1)
                throw new ArgumentException($"Unsupported simulation action log version {log.Version}.", nameof(log));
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
            }
        }
    }
}
