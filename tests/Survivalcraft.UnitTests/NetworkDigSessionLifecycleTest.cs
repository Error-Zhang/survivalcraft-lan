using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Client dig predictions")]
public sealed class NetworkDigSessionLifecycleTest {
    [Fact]
    public void RetiringOnePlayerDoesNotLeaveItsServerRequests() {
        NetworkDigConfirmationRuntime.Reset();
        try {
            IDictionary requests = GetServerRequests();
            Type keyType = typeof(NetworkDigConfirmationRuntime).GetNestedType(
                "ServerRequestKey",
                BindingFlags.NonPublic
            )!;
            Type requestType = typeof(NetworkDigConfirmationRuntime).GetNestedType(
                "ServerRequest",
                BindingFlags.NonPublic
            )!;

            requests.Add(
                Activator.CreateInstance(keyType, 7, 1)!,
                RuntimeHelpers.GetUninitializedObject(requestType)
            );
            requests.Add(
                Activator.CreateInstance(keyType, 8, 1)!,
                RuntimeHelpers.GetUninitializedObject(requestType)
            );

            NetworkDigConfirmationRuntime.RemovePendingForPlayer(7);

            Assert.Single(requests);
            object remainingKey = requests.Keys.Cast<object>().Single();
            Assert.Equal(8, (int)keyType.GetProperty("PlayerIndex")!.GetValue(remainingKey)!);
        }
        finally {
            NetworkDigConfirmationRuntime.Reset();
        }
    }

    static IDictionary GetServerRequests() => (IDictionary)typeof(NetworkDigConfirmationRuntime)
        .GetField("s_serverRequests", BindingFlags.Static | BindingFlags.NonPublic)!
        .GetValue(null)!;
}
