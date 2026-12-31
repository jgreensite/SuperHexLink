using System;
using System.Collections.Generic;
using CoreLogic.Models;
using CoreLogic.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SuperHexLink.Simulation;

namespace CoreLogic.Tests
{
    public class HeadlessActionReplayTests
    {
        [TestCase(42)]
        [TestCase(0)]
        public void SerializedActions_ReproduceSimulationAndSubsequentRoll(int seed)
        {
            var original = HeadlessGameState.CreateInitialState(3, 5, 5, seed);
            var actions = new List<IGameAction>();
            for (int turn = 0; turn < 15; turn++)
            {
                int player = original.CurrentTurn.CurrentPlayerId;
                var roll = new RollDiceAction { PlayerId = player };
                actions.Add(roll);
                original = original.ApplyAction(roll);

                var end = new EndTurnAction { PlayerId = player };
                actions.Add(end);
                original = original.ApplyAction(end);
            }

            var log = HeadlessActionReplay.Record(seed, 3, 5, 5, actions);
            string json = SimulationActionLogSerializer.Serialize(log);
            var restored = SimulationActionLogSerializer.Deserialize(json);
            var replayed = HeadlessActionReplay.Replay(restored);

            Assert.That(restored.Version, Is.EqualTo(1));
            Assert.That(restored.Seed, Is.EqualTo(seed));
            Assert.That(restored.Actions.Count, Is.EqualTo(actions.Count));
            AssertPublicStateMatches(original, replayed);

            int nextPlayer = original.CurrentTurn.CurrentPlayerId;
            var nextRoll = new RollDiceAction { PlayerId = nextPlayer };
            original = original.ApplyAction(nextRoll);
            replayed = replayed.ApplyAction(nextRoll.Clone());
            Assert.That(replayed.CurrentTurn.DiceRoll, Is.EqualTo(original.CurrentTurn.DiceRoll));
            AssertPublicStateMatches(original, replayed);
        }

        private static void AssertPublicStateMatches(HeadlessGameState expected, HeadlessGameState actual)
        {
            // State equality omits ownership, roads, building details and other replay data.
            // Compare public values structurally and test the private dice stream separately.
            Assert.That(JToken.FromObject(actual), Is.EqualTo(JToken.FromObject(expected)));
            foreach (int cornerId in expected.HexGrid.Corners.Keys)
            {
                Assert.That(actual.HexGrid.GetAdjacentHexes(cornerId), Is.EqualTo(expected.HexGrid.GetAdjacentHexes(cornerId)));
                Assert.That(actual.HexGrid.GetAdjacentCorners(cornerId), Is.EqualTo(expected.HexGrid.GetAdjacentCorners(cornerId)));
            }
        }

        [Test]
        public void Record_SnapshotsActionValuesBeforeCallerChangesThem()
        {
            var roll = new RollDiceAction { PlayerId = 0 };
            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new[] { roll });
            roll.PlayerId = 1;

            Assert.That(log.Actions[0].PlayerId, Is.Zero);
            var state = HeadlessActionReplay.Replay(log);
            Assert.That(state.CurrentTurn.Phase, Is.EqualTo(TurnPhase.Build));
        }

        [Test]
        public void Replay_RejectsActionOutOfSequence()
        {
            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new IGameAction[]
            {
                new RollDiceAction { PlayerId = 0 },
                new RollDiceAction { PlayerId = 0 }
            });

            var error = Assert.Throws<InvalidOperationException>(() => HeadlessActionReplay.Replay(log));
            Assert.That(error.Message, Does.Contain("index 1"));
        }

        [Test]
        public void Record_RejectsUnsupportedActionRatherThanDroppingIt()
        {
            var unsupported = new UnregisteredRollAction();
            Assert.Throws<NotSupportedException>(() => HeadlessActionReplay.Record(5, 2, 3, 3, new[] { unsupported }));
        }

        [Test]
        public void Replay_RejectsUnknownActionIdentifier()
        {
            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new IGameAction[0]);
            log.Actions.Add(new SimulationActionRecord { ActionId = "unknown", PlayerId = 0 });

            Assert.Throws<NotSupportedException>(() => HeadlessActionReplay.Replay(log));
        }

        [Test]
        public void Deserialize_RejectsMissingSeedOrFutureVersion()
        {
            const string missingSeed = "{\"version\":1,\"playerCount\":2,\"gridWidth\":3,\"gridHeight\":3,\"actions\":[]}";
            Assert.Throws<JsonSerializationException>(() => SimulationActionLogSerializer.Deserialize(missingSeed));

            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new IGameAction[0]);
            string future = SimulationActionLogSerializer.Serialize(log).Replace("\"version\":1", "\"version\":3");
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Deserialize(future));
        }

        [Test]
        public void Version2_RoundTripsEveryExistingActionPayload()
        {
            var actions = new IGameAction[]
            {
                new RollDiceAction { PlayerId = 0 },
                new PlaceSettlementAction(14, 0),
                new PlaceRoadAction(27, 0),
                new UpgradeToCityAction(14, 0),
                new BankTradeAction(0, ResourceType.Wood, ResourceType.Ore, 4, 1),
                new EndTurnAction { PlayerId = 0 }
            };

            var log = HeadlessActionReplay.Record(42, 2, 3, 3, actions);
            var restored = SimulationActionLogSerializer.Deserialize(SimulationActionLogSerializer.Serialize(log));

            Assert.That(restored.Version, Is.EqualTo(2));
            Assert.That(restored.Actions.Count, Is.EqualTo(actions.Length));
            for (int i = 0; i < actions.Length; i++)
            {
                var decoded = HeadlessActionReplay.DecodeAction(restored.Actions[i]);
                Assert.That(decoded.GetType(), Is.EqualTo(actions[i].GetType()));
                Assert.That(decoded.PlayerId, Is.EqualTo(actions[i].PlayerId));
                Assert.That(decoded.ActionId, Is.EqualTo(actions[i].ActionId));
            }

            Assert.That(((PlaceSettlementAction)HeadlessActionReplay.DecodeAction(restored.Actions[1])).CornerId, Is.EqualTo(14));
            Assert.That(((PlaceRoadAction)HeadlessActionReplay.DecodeAction(restored.Actions[2])).EdgeId, Is.EqualTo(27));
            Assert.That(((UpgradeToCityAction)HeadlessActionReplay.DecodeAction(restored.Actions[3])).CornerId, Is.EqualTo(14));
            var trade = (BankTradeAction)HeadlessActionReplay.DecodeAction(restored.Actions[4]);
            Assert.That(trade.FromResource, Is.EqualTo(ResourceType.Wood));
            Assert.That(trade.ToResource, Is.EqualTo(ResourceType.Ore));
            Assert.That(trade.GiveAmount, Is.EqualTo(4));
            Assert.That(trade.GetAmount, Is.EqualTo(1));
        }

        [Test]
        public void Serializer_RejectsVersion1BuildPayload()
        {
            var log = HeadlessActionReplay.Record(42, 2, 3, 3, new[] { new PlaceRoadAction(27, 0) });
            log.Version = 1;

            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));
        }

        [Test]
        public void Serializer_RejectsWrongOrMissingLocationPayload()
        {
            var log = HeadlessActionReplay.Record(42, 2, 3, 3, new[] { new PlaceRoadAction(27, 0) });
            log.Actions[0].CornerId = 14;
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));

            log.Actions[0].CornerId = null;
            log.Actions[0].EdgeId = null;
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));
        }

        [Test]
        public void Serializer_RejectsNonpositiveTradeAmounts()
        {
            Assert.Throws<ArgumentException>(() => HeadlessActionReplay.Record(42, 2, 3, 3,
                new[] { new BankTradeAction(0, ResourceType.Wood, ResourceType.Ore, 0, 1) }));
        }

        [TestCase("Bogus", "Ore")]
        [TestCase("Wood", "Bogus")]
        [TestCase("0", "Ore")]
        [TestCase("Wood", "1")]
        [TestCase("wood", "Ore")]
        [TestCase("Wood", "Ore ")]
        public void Serializer_RejectsNoncanonicalTradeNamesOnReadAndWrite(string from, string to)
        {
            var log = HeadlessActionReplay.Record(42, 2, 3, 3,
                new[] { new BankTradeAction(0, ResourceType.Wood, ResourceType.Ore, 4, 1) });
            log.Actions[0].FromResource = from;
            log.Actions[0].ToResource = to;

            // Construct the incoming JSON without calling the validator under test.
            var json = JsonConvert.SerializeObject(log);
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Deserialize(json));
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));
        }

        [Test]
        public void Serializer_AcceptsAllSimulationResourceNames()
        {
            foreach (ResourceType resource in Enum.GetValues(typeof(ResourceType)))
            {
                var target = resource == ResourceType.Ore ? ResourceType.Wood : ResourceType.Ore;
                var log = HeadlessActionReplay.Record(42, 2, 3, 3,
                    new[] { new BankTradeAction(0, resource, target, 4, 1) });
                var restored = SimulationActionLogSerializer.Deserialize(SimulationActionLogSerializer.Serialize(log));
                Assert.That(restored.Actions[0].FromResource, Is.EqualTo(resource.ToString()));
            }
        }

        [Test]
        public void Record_RejectsUndefinedResource()
        {
            Assert.Throws<ArgumentException>(() => HeadlessActionReplay.Record(42, 2, 3, 3,
                new[] { new BankTradeAction(0, (ResourceType)999, ResourceType.Ore, 4, 1) }));
        }

        [Test]
        public void DecodedTrade_UsesTheSerializedResourcesAndAmounts()
        {
            var log = HeadlessActionReplay.Record(42, 2, 3, 3,
                new[] { new BankTradeAction(0, ResourceType.Wood, ResourceType.Ore, 4, 1) });
            var restored = SimulationActionLogSerializer.Deserialize(SimulationActionLogSerializer.Serialize(log));
            var action = HeadlessActionReplay.DecodeAction(restored.Actions[0]);

            var state = HeadlessGameState.CreateInitialState(2, 3, 3, 42);
            var turn = state.CurrentTurn;
            turn.Phase = TurnPhase.Trade;
            state.CurrentTurn = turn;
            state.Players[0].Resources[ResourceType.Wood] = 4;

            Assert.That(action.IsValid(state), Is.True);
            state = state.ApplyAction(action);
            Assert.That(state.Players[0].Resources[ResourceType.Wood], Is.Zero);
            Assert.That(state.Players[0].Resources[ResourceType.Ore], Is.EqualTo(1));
        }

        [Test]
        public void Replay_RejectsBuildWithoutValidStartingResourcesAndLocation()
        {
            var log = HeadlessActionReplay.Record(42, 2, 3, 3, new IGameAction[]
            {
                new RollDiceAction { PlayerId = 0 },
                new PlaceSettlementAction(14, 0)
            });
            var error = Assert.Throws<InvalidOperationException>(() => HeadlessActionReplay.Replay(log));
            Assert.That(error.Message, Does.Contain("index 1"));
        }

        [Test]
        public void Serializer_RejectsPlayerIdOutsideStartingPlayers()
        {
            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new IGameAction[0]);
            log.Actions.Add(new SimulationActionRecord { ActionId = "roll_dice", PlayerId = 2 });

            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));
        }

        private sealed class UnregisteredRollAction : RollDiceAction
        {
        }
    }
}
