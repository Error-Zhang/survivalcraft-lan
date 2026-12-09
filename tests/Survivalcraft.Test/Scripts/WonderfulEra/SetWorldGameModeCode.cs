var gameInfo = Game.GameManager.Project.FindSubsystem<Game.SubsystemGameInfo>();
            gameInfo.WorldSettings.Rules.GameMode = Survivalcraft.Simulation.GameMode.Survival;
            return gameInfo.WorldSettings.Rules.GameMode.ToString();