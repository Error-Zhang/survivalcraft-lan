var relay = Game.NetworkManager.RelayHost
    ?? throw new System.InvalidOperationException("中继主机未启动。");
System.Type relayType = typeof(Game.Network.RelayHost);
var clearSessions = relayType.GetMethod(
    "ClearSessions",
    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
    System.Type.EmptyTypes)
    ?? throw new System.MissingMethodException(relayType.FullName, "ClearSessions");
clearSessions.Invoke(relay, null);
return true;
