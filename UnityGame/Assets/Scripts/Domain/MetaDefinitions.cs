using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public class LevelMeritReward
    {
        public string LevelId;
        public int BaseVictoryMerit;
        public int FirstClearBonus;
        public int PerfectClearBonus;
        public int AllBossBonus;
        public int DefeatMinMerit;
        public float DefeatWaveRatioScale;
    }

    [Serializable]
    public class MetaDoctrineDefinition
    {
        public string Id;
        public string Branch;
        public string BranchName;
        public string Name;
        public string Summary;
        public string EffectKey;
        public float ValuePerLevel;
        public int MaxLevel;
        public List<int> LevelCosts = new List<int>();
        public bool IsPercent;
    }

    [Serializable]
    public class MetaAchievementDefinition
    {
        public string Id;
        public string Category;
        public string CategoryName;
        public string Name;
        public string Description;
        public string Metric;
        public string Param;
        public int Target;
        public int RewardMerit;
    }

    [Serializable]
    public class MetaConfig
    {
        public bool Enabled;
        public string RuleVersion;
        public string RuleVersionPure;
        public List<LevelMeritReward> LevelRewards = new List<LevelMeritReward>();
        public List<MetaDoctrineDefinition> Doctrines = new List<MetaDoctrineDefinition>();
        public List<MetaAchievementDefinition> Achievements = new List<MetaAchievementDefinition>();

        public LevelMeritReward FindLevelReward(string levelId)
        {
            if (LevelRewards == null || string.IsNullOrEmpty(levelId)) return null;
            for (int i = 0; i < LevelRewards.Count; i++)
                if (LevelRewards[i] != null && LevelRewards[i].LevelId == levelId) return LevelRewards[i];
            return null;
        }

        public MetaDoctrineDefinition FindDoctrine(string doctrineId)
        {
            if (Doctrines == null || string.IsNullOrEmpty(doctrineId)) return null;
            for (int i = 0; i < Doctrines.Count; i++)
                if (Doctrines[i] != null && Doctrines[i].Id == doctrineId) return Doctrines[i];
            return null;
        }

        public MetaAchievementDefinition FindAchievement(string achievementId)
        {
            if (Achievements == null || string.IsNullOrEmpty(achievementId)) return null;
            for (int i = 0; i < Achievements.Count; i++)
                if (Achievements[i] != null && Achievements[i].Id == achievementId) return Achievements[i];
            return null;
        }
    }

    [Serializable]
    public class KeyIntPair
    {
        public string Key;
        public int Value;
    }

    [Serializable]
    public class HeroCareerStat
    {
        public string HeroId;
        public int DeployCount;
        public int VictoryCount;
        public int Tier3Count;
    }

    [Serializable]
    public class MetaProfileData
    {
        public const int CurrentSchemaVersion = 1;
        public int SchemaVersion = CurrentSchemaVersion;
        public bool LegacyMigrated;
        public bool DoctrineEnabled = true;
        public string AssistantHeroId = "zhuge_liang";
        public int MeritBalance;
        public int TotalMeritEarned;
        public int TotalBattles;
        public int TotalVictories;
        public int TotalDefeatedEnemies;
        public int HighestBurst;
        public int TotalTacticsPicked;
        public List<string> ClearedLevelIds = new List<string>();
        public List<string> PerfectLevelIds = new List<string>();
        public List<KeyIntPair> FactionVictoryCounts = new List<KeyIntPair>();
        public List<KeyIntPair> DoctrineLevels = new List<KeyIntPair>();
        public List<HeroCareerStat> HeroStats = new List<HeroCareerStat>();
        public List<string> ClaimedAchievementIds = new List<string>();
    }

    [Serializable]
    public class MetaSaveEnvelope
    {
        public int EnvelopeVersion = 1;
        public uint Checksum;
        public string PayloadJson;
    }

    public sealed class MetaBattleBonus
    {
        public bool IsActive;
        public int TotalDoctrineLevel;
        public float GlobalDamageAdd;
        public float ArmorPierceAdd;
        public float GlobalRangeAdd;
        public int BonusInitialGold;
        public float UpgradeCostDiscount;
        public int BonusCastleHealth;
        public float StratagemChargeAdd;
        public float StratagemRadiusAdd;
        public int BonusFreeRerolls;
        public float FactionComboCooldownReduce;
        public float GlobalFactionComboDamageAdd;
        public float StatusTargetDamageAdd;
    }

    public sealed class HeroBattleParticipation
    {
        public string HeroId;
        public string Faction;
        public bool ReachedTier3;
    }

    public sealed class BattleMetaInput
    {
        public string LevelId;
        public bool Victory;
        public int CurrentWave;
        public int TotalWaves;
        public int CastleHealth;
        public int EffectiveCastleMaxHealth;
        public int LeakedCount;
        public int DefeatedEnemies;
        public int ExpectedBossCount;
        public int DefeatedBossCount;
        public int BossBreachCount;
        public int HighestBurstTier;
        public int PickedTacticsCount;
        public List<HeroBattleParticipation> DeployedHeroes = new List<HeroBattleParticipation>();
    }

    public sealed class BattleMetaSummary
    {
        public bool Victory;
        public bool IsFirstClear;
        public bool IsPerfectClear;
        public bool AllBossDefeated;
        public int BaseMerit;
        public int FirstClearBonus;
        public int PerfectClearBonus;
        public int AllBossBonus;
        public int TotalMeritEarned;
        public int NewMeritBalance;
        public int NewlyClaimableAchievements;
        public int TotalClaimableAchievements;
    }

    public sealed class AchievementProgressSnapshot
    {
        public MetaAchievementDefinition Definition;
        public int Current;
        public int Target;
        public bool Completed;
        public bool Claimed;
        public bool Claimable;
    }
}
