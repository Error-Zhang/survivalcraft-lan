using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("PlayerStats")]
    public class SubsystemPlayerStats : Subsystem {
        public PlayerStatsCollection m_playerStats = new();

        public PlayerStats GetPlayerStats(int playerIndex) => m_playerStats.GetOrAdd(playerIndex);

        public override void Load(ValuesDictionary valuesDictionary) {
            m_playerStats.Load(valuesDictionary);
            // 根据已启用模组中最高的GameplayImpactLevel设置所有玩家的该字段
            if (!SettingsManager.SafeMode) {
                GameplayImpactLevel highestImpactLevel = GameplayImpactLevel.Cosmetic;
                foreach (ModEntity modEntity in ModsManager.ModList) {
                    if (modEntity.modInfo != null
                        && modEntity.modInfo.GameplayImpactLevel > highestImpactLevel) {
                        highestImpactLevel = modEntity.modInfo.GameplayImpactLevel;
                    }
                }
                foreach (PlayerStats stats in m_playerStats.Values.Values) {
                    if ((int)highestImpactLevel > stats.HighestGameplayImpactLevel) {
                        stats.HighestGameplayImpactLevel = (int)highestImpactLevel;
                    }
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            m_playerStats.Save(valuesDictionary);
        }
    }
}
