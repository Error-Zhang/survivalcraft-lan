try {
    var project = Game.GameManager.Project;
    var terrain = project.FindSubsystem<Game.SubsystemTerrain>();
    var blockEntities = project.FindSubsystem<Game.SubsystemBlockEntities>();
    var player = project.FindSubsystem<Game.SubsystemPlayers>().MainPlayerData?.ComponentPlayer;
    if (player == null) return "pending";
    var position = player.ComponentBody.Position;
    int playerX = Game.Terrain.ToCell(position.X);
    int playerZ = Game.Terrain.ToCell(position.Z);
    int localX = playerX & Game.TerrainColumn.SizeMinusOne;
    int x = playerX - localX + (localX == 3 ? 11 : 3);
    int z = playerZ;
    int y = System.Math.Clamp(Game.Terrain.ToCell(position.Y), 1, Game.TerrainColumn.HeightMinusOne - 1);
    var section = new Engine.Point3(x >> Game.TerrainColumn.SizeBits, y >> Game.TerrainColumn.SizeBits, z >> Game.TerrainColumn.SizeBits);
    if (!terrain.TerrainUpdater.IsNetworkSectionLoaded(section)) return "pending";

    terrain.ChangeCell(x, y, z, Game.Terrain.MakeBlockValue(Game.BuiltInBlocks.Furnace), false, null, fromNetwork: true);
    var localEntity = blockEntities.GetBlockEntity(x, y, z)?.Entity;
    if (localEntity == null) return "error: local block entity not created";

    var savedList = project.SaveEntities(new[] { localEntity });
    int localId = localEntity.Id;

    savedList.EntitiesData[0].Id = localId + 1000;
    var vd = new TemplatesDatabase.ValuesDictionary();
    savedList.Save(vd);
    var networkDataList = new GameEntitySystem.EntityDataList(project.GameDatabase, vd, false);

    var packet = new Game.Network.EntityLoadPacket { entityDataList = networkDataList };
    packet.Handle(isServer: false);

    if (project.FindEntity(localId) != null
        || blockEntities.GetBlockEntity(x, y, z)?.Entity != project.FindEntity(savedList.EntitiesData[0].Id)
        || project.FindEntity(savedList.EntitiesData[0].Id) == null) {
        return "error: block entity indexes disagree after replacement";
    }
    return "no_exception";
}
catch (System.Exception ex) {
    return ex.ToString();
}
