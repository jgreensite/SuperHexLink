using System;
using System.Collections.Generic;
using CoreLogic.Models;
using CoreLogic.Serialization;

namespace SuperHexLink.Simulation
{
    /// <summary>
    /// Records and replays the existing headless simulation actions.
    /// Turn-only logs use version 1. Build and trade payloads use version 2.
    /// Version 3 adds an explicit opening and phase transitions.
    /// </summary>
    public static class HeadlessActionReplay
    {
        public static SimulationActionLog Record(
            int seed, int playerCount, int gridWidth, int gridHeight, IEnumerable<IGameAction> actions)
        {
            return Record(seed, playerCount, gridWidth, gridHeight, actions, null);
        }

        public static SimulationActionLog Record(
            int seed, int playerCount, int gridWidth, int gridHeight, IEnumerable<IGameAction> actions,
            SimulationOpening opening)
        {
            if (actions == null)
                throw new ArgumentNullException(nameof(actions));

            var log = new SimulationActionLog
            {
                Version = opening == null ? 1 : 3,
                Opening = opening,
                Seed = seed,
                PlayerCount = playerCount,
                GridWidth = gridWidth,
                GridHeight = gridHeight
            };

            foreach (var action in actions)
            {
                var record = EncodeAction(action);
                if (action is AdvancePhaseAction)
                {
                    log.Version = 3;
                    log.Opening = opening ?? SimulationOpening.Empty;
                }
                else if (log.Version == 1 && record.ActionId != "roll_dice" && record.ActionId != "end_turn")
                {
                    log.Version = 2;
                }

                log.Actions.Add(record);
            }

            SimulationActionLogSerializer.Validate(log);
            return log;
        }

        public static HeadlessGameState Replay(SimulationActionLog log)
        {
            SimulationActionLogSerializer.Validate(log);
            var state = HeadlessGameState.CreateInitialState(
                log.PlayerCount, log.GridWidth, log.GridHeight, log.Seed, log.Opening);

            for (int index = 0; index < log.Actions.Count; index++)
            {
                var record = log.Actions[index];
                var action = DecodeAction(record);

                if (!state.TryApplyAction(action, out var next))
                    throw new InvalidOperationException($"Action '{record.ActionId}' at index {index} is invalid for the current state.");

                state = next;
            }

            return state;
        }

        private static SimulationActionRecord EncodeAction(IGameAction action)
        {
            if (action == null)
                throw new NotSupportedException("A null action cannot be recorded.");

            var record = new SimulationActionRecord
            {
                ActionId = action.ActionId,
                PlayerId = action.PlayerId
            };

            switch (action)
            {
                case AdvancePhaseAction _:
                case RollDiceAction roll when roll.GetType() == typeof(RollDiceAction):
                case EndTurnAction end when end.GetType() == typeof(EndTurnAction):
                    break;
                case PlaceSettlementAction settlement when settlement.GetType() == typeof(PlaceSettlementAction):
                    record.CornerId = settlement.CornerId;
                    break;
                case UpgradeToCityAction city when city.GetType() == typeof(UpgradeToCityAction):
                    record.CornerId = city.CornerId;
                    break;
                case PlaceRoadAction road when road.GetType() == typeof(PlaceRoadAction):
                    record.EdgeId = road.EdgeId;
                    break;
                case BankTradeAction trade when trade.GetType() == typeof(BankTradeAction):
                    record.FromResource = trade.FromResource.ToString();
                    record.ToResource = trade.ToResource.ToString();
                    ParseResource(record.FromResource);
                    ParseResource(record.ToResource);
                    record.GiveAmount = trade.GiveAmount;
                    record.GetAmount = trade.GetAmount;
                    break;
                default:
                    throw new NotSupportedException($"Action '{action.ActionId}' cannot be recorded.");
            }

            return record;
        }

        internal static IGameAction DecodeAction(SimulationActionRecord record)
        {
            switch (record.ActionId)
            {
                case "roll_dice":
                    return new RollDiceAction { PlayerId = record.PlayerId };
                case "advance_phase":
                    return new AdvancePhaseAction { PlayerId = record.PlayerId };
                case "end_turn":
                    return new EndTurnAction { PlayerId = record.PlayerId };
                case "place_settlement":
                    return new PlaceSettlementAction(record.CornerId.Value, record.PlayerId);
                case "upgrade_to_city":
                    return new UpgradeToCityAction(record.CornerId.Value, record.PlayerId);
                case "place_road":
                    return new PlaceRoadAction(record.EdgeId.Value, record.PlayerId);
                case "bank_trade":
                    return new BankTradeAction(record.PlayerId, ParseResource(record.FromResource),
                        ParseResource(record.ToResource), record.GiveAmount.Value, record.GetAmount.Value);
                default:
                    throw new NotSupportedException($"Action '{record.ActionId}' is unsupported.");
            }
        }

        private static ResourceType ParseResource(string name)
        {
            if (!Enum.TryParse(name, out ResourceType resource) || !Enum.IsDefined(typeof(ResourceType), resource) ||
                !string.Equals(resource.ToString(), name, StringComparison.Ordinal))
                throw new ArgumentException($"Invalid resource type '{name}'.");

            return resource;
        }
    }
}
