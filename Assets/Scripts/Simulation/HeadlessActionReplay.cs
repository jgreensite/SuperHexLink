using System;
using System.Collections.Generic;
using CoreLogic.Models;
using CoreLogic.Serialization;

namespace SuperHexLink.Simulation
{
    /// <summary>
    /// Records and replays the roll/end-turn subset of headless simulation actions.
    /// Expanding the log to other action types requires their complete payloads.
    /// </summary>
    public static class HeadlessActionReplay
    {
        public static SimulationActionLog Record(
            int seed, int playerCount, int gridWidth, int gridHeight, IEnumerable<IGameAction> actions)
        {
            if (actions == null)
                throw new ArgumentNullException(nameof(actions));

            var log = new SimulationActionLog
            {
                Seed = seed,
                PlayerCount = playerCount,
                GridWidth = gridWidth,
                GridHeight = gridHeight
            };

            foreach (var action in actions)
            {
                if (!(action is RollDiceAction) && !(action is EndTurnAction))
                    throw new NotSupportedException($"Action '{action?.ActionId}' cannot be recorded by this log version.");

                log.Actions.Add(new SimulationActionRecord
                {
                    ActionId = action.ActionId,
                    PlayerId = action.PlayerId
                });
            }

            SimulationActionLogSerializer.Validate(log);
            return log;
        }

        public static HeadlessGameState Replay(SimulationActionLog log)
        {
            SimulationActionLogSerializer.Validate(log);
            var state = HeadlessGameState.CreateInitialState(log.PlayerCount, log.GridWidth, log.GridHeight, log.Seed);

            for (int index = 0; index < log.Actions.Count; index++)
            {
                var record = log.Actions[index];
                IGameAction action;
                switch (record.ActionId)
                {
                    case "roll_dice":
                        action = new RollDiceAction { PlayerId = record.PlayerId };
                        break;
                    case "end_turn":
                        action = new EndTurnAction { PlayerId = record.PlayerId };
                        break;
                    default:
                        throw new NotSupportedException($"Action '{record.ActionId}' at index {index} is unsupported.");
                }

                if (!action.IsValid(state))
                    throw new InvalidOperationException($"Action '{record.ActionId}' at index {index} is invalid for the current state.");

                state = state.ApplyAction(action);
            }

            return state;
        }
    }
}
