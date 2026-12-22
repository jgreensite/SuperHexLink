using System;
using System.Collections.Generic;
using CoreLogic.Models;
using CoreLogic.Serialization;
using Newtonsoft.Json;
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

            Assert.That(restored.Seed, Is.EqualTo(seed));
            Assert.That(restored.Actions.Count, Is.EqualTo(actions.Count));
            Assert.That(replayed.Equals(original), Is.True);
            Assert.That(replayed.EconomicState.Equals(original.EconomicState), Is.True);
            Assert.That(replayed.VictoryState.Equals(original.VictoryState), Is.True);

            int nextPlayer = original.CurrentTurn.CurrentPlayerId;
            var nextRoll = new RollDiceAction { PlayerId = nextPlayer };
            original = original.ApplyAction(nextRoll);
            replayed = replayed.ApplyAction(nextRoll.Clone());
            Assert.That(replayed.CurrentTurn.DiceRoll, Is.EqualTo(original.CurrentTurn.DiceRoll));
            Assert.That(replayed.Equals(original), Is.True);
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
            var unsupported = new PlaceSettlementAction(1, 0);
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
            string future = SimulationActionLogSerializer.Serialize(log).Replace("\"version\":1", "\"version\":2");
            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Deserialize(future));
        }

        [Test]
        public void Serializer_RejectsPlayerIdOutsideStartingPlayers()
        {
            var log = HeadlessActionReplay.Record(5, 2, 3, 3, new IGameAction[0]);
            log.Actions.Add(new SimulationActionRecord { ActionId = "roll_dice", PlayerId = 2 });

            Assert.Throws<ArgumentException>(() => SimulationActionLogSerializer.Serialize(log));
        }
    }
}
