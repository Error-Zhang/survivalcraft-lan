using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemPlayersStateBoundaryTest
{
    [Fact]
    public void ModerationListsUseExplicitMutationEntrypoints()
    {
        SubsystemPlayers players = new();

        players.SetBlackPlayer("guid", "player");
        players.AddNoMsgPlayer("7");

        Assert.Equal("player", players.BlackPlayerGuidList["guid"]);
        Assert.Contains("7", players.NoMsgPlayerGuidList);
        Assert.Throws<NotSupportedException>(() => ((ICollection<string>)players.NoMsgPlayerGuidList).Add("8"));

        Assert.True(players.RemoveBlackPlayer("guid"));
        Assert.True(players.RemoveNoMsgPlayer("7"));
    }
}
