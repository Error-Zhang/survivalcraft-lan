using Engine;
using Game;
using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class NetworkBodyInterpolationBatchTest : IDisposable {
    public void Dispose() => NetworkBodyInterpolation.Clear();

    [Fact]
    public void DueSnapshotsAreRemovedAsOneBatchAndKeepTheNextSample() {
        ComponentBody body = new() {
            Position = new Vector3(0f, 64f, 0f),
            Rotation = Quaternion.Identity,
            Velocity = Vector3.Zero
        };

        for (int index = 0; index < 8; index++) {
            NetworkBodyInterpolation.PushSnapshot(
                body,
                positionChanged: true,
                new Vector3(index, 64f, 0f),
                rotationChanged: false,
                Quaternion.Identity,
                velocityChanged: false,
                Vector3.Zero,
                index * 0.1,
                playbackDelay: 0.1);
        }

        NetworkBodyInterpolation.Update(body, 0.65f);

        NetworkBodyInterpolation.BodyInterpolationState state =
            NetworkBodyInterpolation.GetOrCreateState(body, 0.1);
        Assert.Equal(2, state.Snapshots.Count);
        Assert.Equal(0.6, state.Snapshots[0].Time, 10);
        Assert.Equal(0.7, state.Snapshots[1].Time, 10);
    }

    [Fact]
    public void DueBehaviorEntriesAreRemovedAsOneBatch() {
        ComponentBody body = new() {
            Position = new Vector3(0f, 64f, 0f),
            Rotation = Quaternion.Identity,
            Velocity = Vector3.Zero
        };
        NetworkBehaviorState firstState = new();
        NetworkBehaviorState secondState = new();
        NetworkBodyInterpolation.PushSnapshot(
            body, false, Vector3.Zero, false, Quaternion.Identity, false, Vector3.Zero,
            0.0, 0.1, firstState, [
                new NetworkBehaviorEvent { Time = 0.0, Sequence = 1, Type = NetworkBehaviorEventType.HumanRow },
                new NetworkBehaviorEvent { Time = 0.09, Sequence = 2, Type = NetworkBehaviorEventType.HumanRow }
            ], 1);
        NetworkBodyInterpolation.PushSnapshot(
            body, false, Vector3.Zero, false, Quaternion.Identity, false, Vector3.Zero,
            0.05, 0.1, secondState, sequence: 2);
        NetworkBodyInterpolation.PushSnapshot(
            body, false, Vector3.Zero, false, Quaternion.Identity, false, Vector3.Zero,
            0.2, 0.1, sequence: 3);

        NetworkBodyInterpolation.Update(body, 0.2f);

        NetworkBodyInterpolation.BodyInterpolationState state =
            NetworkBodyInterpolation.GetOrCreateState(body, 0.1);
        Assert.Empty(state.BehaviorSnapshots);
        Assert.Empty(state.BehaviorEvents);
        Assert.Equal(0.09, state.LastBehaviorEventTime, 10);
        Assert.Equal(2, state.LastBehaviorEventSequence);
    }
}
