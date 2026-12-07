using System.Xml.Linq;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WorldLocalPlayerSnapshotsTest {
    [Fact]
    public void ServerSaveRestoresImportedAvatarAndBodyReferences() {
        XElement imported = XElement.Parse("""
            <Project Name="GameProject">
              <Subsystems>
                <Values Name="Players">
                  <Values Name="Players">
                    <Values Name="0"><Value Name="PlayerIndex" Type="int" Value="0" /><Value Name="Name" Type="string" Value="Original owner" /></Values>
                    <Values Name="1"><Value Name="PlayerIndex" Type="int" Value="5" /></Values>
                  </Values>
                  <Values Name="OfflinePlayerEntities"><Values Name="2"><Value Name="Name" Type="string" Value="FemalePlayer" /></Values></Values>
                </Values>
              </Subsystems>
              <Entities NextID="35">
                <Entity Id="18" Name="Boat">
                  <Values Name="Body">
                    <Value Name="ParentBody" Type="Game.EntityReference" Value="id:42:Body" />
                    <Value Name="ParentBodyPositionOffset" Type="Engine.Vector3" Value="0,1,0" />
                  </Values>
                </Entity>
                <Entity Id="42" Name="MalePlayer">
                  <Values Name="Player"><Value Name="PlayerIndex" Type="int" Value="0" /></Values>
                  <Values Name="Inventory"><Values Name="Slots"><Values Name="0"><Value Name="Count" Type="int" Value="17" /></Values></Values></Values>
                </Entity>
              </Entities>
            </Project>
            """);
        XElement playerEntity = new(imported.Element("Entities").Elements("Entity").Last());
        XElement roster = new(imported.Element("Subsystems").Element("Values"));
        WorldLocalPlayerSnapshots snapshot = WorldLocalPlayerSnapshots.Detach(imported);

        Assert.True(snapshot.ReservesPlayerIndex(0));
        Assert.True(snapshot.ReservesPlayerIndex(2));
        Assert.True(snapshot.ReservesPlayerIndex(5));
        Assert.False(snapshot.ReservesPlayerIndex(1));
        snapshot.ActivatePlayer(5);
        Assert.False(snapshot.ReservesPlayerIndex(5));
        snapshot.DeactivatePlayer(5);
        Assert.True(snapshot.ReservesPlayerIndex(5));
        Assert.Equal(43, snapshot.GetNextEntityId(35));
        Assert.Empty(imported.Element("Subsystems").Element("Values").Elements());
        Assert.Single(imported.Element("Entities").Elements());

        // 模拟服务端写出活动实体，其父体暂未加入项目。
        imported.Descendants("Value").Where(e => ((string)e.Attribute("Name")).StartsWith("ParentBody", StringComparison.Ordinal)).Remove();
        XElement firstSave = new(imported);
        snapshot.Restore(firstSave);
        Assert.True(XNode.DeepEquals(roster, firstSave.Element("Subsystems").Element("Values")));
        Assert.True(XNode.DeepEquals(playerEntity, firstSave.Element("Entities").Elements("Entity").Last()));
        Assert.Equal("id:42:Body", firstSave.Descendants("Value").Single(e => (string)e.Attribute("Name") == "ParentBody").Attribute("Value")?.Value);

        XElement nextSave = new(imported);
        snapshot.Restore(nextSave);
        Assert.True(XNode.DeepEquals(firstSave, nextSave));
    }

    [Fact]
    public void RestoreRejectsAnActiveEntityReusingAnImportedAvatarId() {
        XElement project = XElement.Parse("""
            <Project><Subsystems><Values Name="Players" /></Subsystems><Entities>
              <Entity Id="7" Name="MalePlayer"><Values Name="Player"><Value Name="PlayerIndex" Value="0" /></Values></Entity>
            </Entities></Project>
            """);
        WorldLocalPlayerSnapshots snapshot = WorldLocalPlayerSnapshots.Detach(project);
        project.Element("Entities").Add(new XElement("Entity", new XAttribute("Id", 7), new XAttribute("Name", "Boat")));

        Assert.Throws<InvalidDataException>(() => snapshot.Restore(project));
    }
}
