var sub = Game.GameManager.Project.FindSubsystem<Game.SubsystemPickables>();
var pickable = sub.Pickables.FirstOrDefault(p => p.Id == __PICKABLE_ID__)
    ?? throw new InvalidOperationException("The client lost pickable __PICKABLE_ID__ before its auto-pickup could be paused.");
pickable.CreationTime = sub.m_subsystemGameInfo.TotalElapsedGameTime + 60.0;
