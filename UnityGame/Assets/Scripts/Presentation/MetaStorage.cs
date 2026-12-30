using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public interface IMetaStorage
    {
        string ReadString(string key);
        void WriteString(string key, string value);
        void Save();
    }

    public sealed class PlayerPrefsMetaStorage : IMetaStorage
    {
        public string ReadString(string key) { return PlayerPrefs.GetString(key, ""); }
        public void WriteString(string key, string value) { PlayerPrefs.SetString(key, value ?? ""); }
        public void Save() { PlayerPrefs.Save(); }
    }

    public sealed class InMemoryMetaStorage : IMetaStorage
    {
        private readonly Dictionary<string, string> data = new Dictionary<string, string>(StringComparer.Ordinal);
        public string ReadString(string key)
        {
            string value;
            return data.TryGetValue(key, out value) ? value : "";
        }
        public void WriteString(string key, string value) { data[key] = value ?? ""; }
        public void Save() { }
        public void CorruptRaw(string key, string raw) { data[key] = raw; }
    }

    // 管理版本化 JSON 存档（主/备双键热备 + 校验和）、旧档迁移与外循环操作。
    public sealed class MetaProfileService
    {
        public const string MainKey = "yanyi.meta.v1.main";
        public const string BackupKey = "yanyi.meta.v1.bak";

        private readonly IMetaStorage storage;
        private readonly GameDatabase database;
        private MetaProfileData profile;
        private bool readOnlyFutureVersion;

        public MetaProfileData Profile { get { return profile; } }
        public bool MetaEnabled { get { return database != null && database.Meta != null && database.Meta.Enabled; } }
        public bool ReadOnlyFutureVersion { get { return readOnlyFutureVersion; } }
        public bool LoadedFromBackup { get; private set; }
        public bool DoctrineEnabled { get { return profile != null && profile.DoctrineEnabled; } }
        public string AssistantHeroId { get { return profile == null || string.IsNullOrEmpty(profile.AssistantHeroId) ? "zhuge_liang" : profile.AssistantHeroId; } }
        public int MeritBalance { get { return profile == null ? 0 : profile.MeritBalance; } }
        public int TotalDoctrineLevel { get { return MetaEnabled ? MetaProgressionEngine.GetTotalDoctrineLevel(profile, database.Meta) : 0; } }
        public int InvestedMerit { get { return MetaEnabled ? MetaProgressionEngine.GetInvestedMerit(profile, database.Meta) : 0; } }
        public int ClaimableAchievementCount { get { return MetaEnabled ? MetaProgressionEngine.CountClaimableAchievements(profile, database) : 0; } }
        public int ClaimableAchievementMerit { get { return MetaEnabled ? MetaProgressionEngine.SumClaimableAchievementMerit(profile, database) : 0; } }

        public MetaProfileService(IMetaStorage storage, GameDatabase database, GameProgress legacyProgress = null)
        {
            this.storage = storage ?? new InMemoryMetaStorage();
            this.database = database;
            LoadOrCreate(legacyProgress);
        }

        private void LoadOrCreate(GameProgress legacyProgress)
        {
            LoadedFromBackup = false;
            readOnlyFutureVersion = false;

            MetaProfileData loaded;
            bool future;
            if (TryLoadFromKey(MainKey, out loaded, out future))
            {
                profile = loaded;
                readOnlyFutureVersion = future;
            }
            else if (TryLoadFromKey(BackupKey, out loaded, out future))
            {
                profile = loaded;
                readOnlyFutureVersion = future;
                LoadedFromBackup = true;
                if (!readOnlyFutureVersion) SaveProfile();
            }
            else
            {
                profile = MetaProgressionEngine.CreateDefaultProfile();
            }

            MetaProgressionEngine.EnsureLists(profile);
            if (!readOnlyFutureVersion && MetaEnabled && legacyProgress != null && !profile.LegacyMigrated)
            {
                MetaProgressionEngine.MigrateFromLegacy(
                    profile,
                    database,
                    legacyProgress.IsCleared,
                    legacyProgress.GetBestCastle);
                SaveProfile();
            }
        }

        private bool TryLoadFromKey(string key, out MetaProfileData data, out bool futureVersion)
        {
            data = null;
            futureVersion = false;
            string raw = storage.ReadString(key);
            if (string.IsNullOrEmpty(raw)) return false;
            try
            {
                MetaSaveEnvelope envelope = JsonUtility.FromJson<MetaSaveEnvelope>(raw);
                if (envelope == null || envelope.EnvelopeVersion <= 0) return false;
                if (envelope.EnvelopeVersion > 1)
                {
                    // 高版本信封在校验前即转入只读安全态，绝不当损坏覆盖。
                    futureVersion = true;
                    data = MetaProgressionEngine.CreateDefaultProfile();
                    data.LegacyMigrated = true;
                    return true;
                }
                if (string.IsNullOrEmpty(envelope.PayloadJson)) return false;
                if (MetaProgressionEngine.ComputeChecksum(envelope.PayloadJson) != envelope.Checksum) return false;
                MetaProfileData parsed = JsonUtility.FromJson<MetaProfileData>(envelope.PayloadJson);
                if (parsed == null || parsed.SchemaVersion <= 0) return false;
                if (parsed.SchemaVersion > MetaProfileData.CurrentSchemaVersion)
                {
                    // 高版本存档拒绝覆写，回退为只读安全态，避免低版本客户端抹除新字段。
                    futureVersion = true;
                    data = MetaProgressionEngine.CreateDefaultProfile();
                    data.LegacyMigrated = true;
                    return true;
                }
                MetaProgressionEngine.EnsureLists(parsed);
                data = parsed;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void SaveProfile()
        {
            if (profile == null || readOnlyFutureVersion) return;
            try
            {
                MetaProgressionEngine.EnsureLists(profile);
                // 先保留上一次已验证合法的主键内容到热备键，防止本次写入中断导致整档损坏。
                string previousMain = storage.ReadString(MainKey);
                MetaProfileData ignored;
                bool ignoredFuture;
                if (!string.IsNullOrEmpty(previousMain) && TryLoadFromKey(MainKey, out ignored, out ignoredFuture) && !ignoredFuture)
                    storage.WriteString(BackupKey, previousMain);

                string payload = JsonUtility.ToJson(profile);
                var envelope = new MetaSaveEnvelope
                {
                    EnvelopeVersion = 1,
                    Checksum = MetaProgressionEngine.ComputeChecksum(payload),
                    PayloadJson = payload
                };
                string encoded = JsonUtility.ToJson(envelope);
                storage.WriteString(MainKey, encoded);
                // 若热备键为空或已损坏（且非高版本），立即用当前合法快照自愈热备。
                MetaProfileData bakCheck;
                bool bakFuture;
                if (!TryLoadFromKey(BackupKey, out bakCheck, out bakFuture) && !bakFuture)
                    storage.WriteString(BackupKey, encoded);
                storage.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("局外存档保存失败：" + ex.Message);
            }
        }

        public MetaBattleBonus BuildBattleBonus()
        {
            return MetaEnabled ? MetaProgressionEngine.BuildBattleBonus(profile, database.Meta) : new MetaBattleBonus();
        }

        public bool IsMetaBonusActiveForBattle()
        {
            return BuildBattleBonus().IsActive;
        }

        public void SetDoctrineEnabled(bool enabled)
        {
            if (profile == null || readOnlyFutureVersion || profile.DoctrineEnabled == enabled) return;
            profile.DoctrineEnabled = enabled;
            SaveProfile();
        }

        public bool TryUpgradeDoctrine(string doctrineId, out string error)
        {
            if (readOnlyFutureVersion)
            {
                error = "当前为高版本存档只读保护态，无法写入修改";
                return false;
            }
            if (!MetaEnabled)
            {
                error = "军略系统未启用";
                return false;
            }
            bool ok = MetaProgressionEngine.TryUpgradeDoctrine(profile, database.Meta, doctrineId, out error);
            if (ok) SaveProfile();
            return ok;
        }

        public int ResetAllDoctrines()
        {
            if (!MetaEnabled || readOnlyFutureVersion) return 0;
            bool hadEntries = profile != null && profile.DoctrineLevels != null && profile.DoctrineLevels.Count > 0;
            int refund = MetaProgressionEngine.ResetAllDoctrines(profile, database.Meta);
            if (refund > 0 || hadEntries) SaveProfile();
            return refund;
        }

        public BattleMetaSummary SettleBattle(BattleSession session, LevelDefinition level)
        {
            if (!MetaEnabled || readOnlyFutureVersion || session == null || level == null) return null;
            BattleMetaInput input = MetaProgressionEngine.BuildInputFromSession(session, level);
            BattleMetaSummary summary = MetaProgressionEngine.SettleBattle(profile, database, input);
            SaveProfile();
            return summary;
        }

        public List<AchievementProgressSnapshot> EvaluateAchievements()
        {
            return MetaEnabled ? MetaProgressionEngine.EvaluateAchievements(profile, database) : new List<AchievementProgressSnapshot>();
        }

        public int TryClaimAchievement(string achievementId)
        {
            if (!MetaEnabled || readOnlyFutureVersion) return 0;
            int earned = MetaProgressionEngine.TryClaimAchievement(profile, database, achievementId);
            if (earned > 0) SaveProfile();
            return earned;
        }

        public int ClaimAllAchievements()
        {
            if (!MetaEnabled || readOnlyFutureVersion) return 0;
            int earned = MetaProgressionEngine.ClaimAllAchievements(profile, database);
            if (earned > 0) SaveProfile();
            return earned;
        }

        public HeroCareerStat GetHeroStat(string heroId)
        {
            return MetaProgressionEngine.GetHeroStat(profile, heroId);
        }

        public int CountDeployedUniqueHeroes()
        {
            return MetaProgressionEngine.CountDeployedUniqueHeroes(profile);
        }

        public void SetAssistantHero(string heroId)
        {
            if (profile == null || readOnlyFutureVersion || string.IsNullOrEmpty(heroId)) return;
            if (database != null && database.FindHero(heroId) == null) return;
            if (profile.AssistantHeroId == heroId) return;
            profile.AssistantHeroId = heroId;
            SaveProfile();
        }

        // 供《博望演武》等公平竞技模式赛后安全反哺主线军功，零破坏战役存档与高版本只读保护。
        public bool AwardExternalMerit(int amount)
        {
            if (profile == null || readOnlyFutureVersion || amount <= 0) return false;
            profile.MeritBalance += amount;
            profile.TotalMeritEarned += amount;
            SaveProfile();
            return true;
        }
    }
}
