using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 沙盘会战独立双键热备 JSON 存档服务（yanyi.pvp.v1.main / bak + 校验和 + 高版本只读保护），
    // 并联动主线 MetaProfileService 自动将 PvP 军功安全入账至帅帐余额（全难度照常全额发放）。
    public sealed class PvpProfileService
    {
        public const string MainKey = "yanyi.pvp.v1.main";
        public const string BackupKey = "yanyi.pvp.v1.bak";

        private readonly IMetaStorage storage;
        private readonly GameDatabase database;
        private readonly PvpCampaignCatalog catalog;
        private readonly MetaProfileService metaService;
        private PvpProfileData profile;
        private bool readOnlyFutureVersion;

        public PvpProfileData Profile { get { return profile; } }
        public bool ReadOnlyFutureVersion { get { return readOnlyFutureVersion; } }
        public bool LoadedFromBackup { get; private set; }
        public PvpRankInfo CurrentRank { get { return PvpProgressionEngine.ResolveRank(profile != null ? profile.RankPoints : 0); } }
        public PvpLoadoutSlot ActiveLoadout { get { return PvpProgressionEngine.GetActiveCampaignLoadout(profile, database, catalog); } }

        public PvpAiTier PreferredAiTier
        {
            get { return profile != null ? (PvpAiTier)Mathf.Clamp(profile.PreferredAiTier, 0, (int)PvpAiTier.Master) : PvpAiTier.Standard; }
            set
            {
                if (profile == null || readOnlyFutureVersion) return;
                profile.PreferredAiTier = (int)value;
                SaveProfile();
            }
        }

        public string PreferredMapId
        {
            get
            {
                string id = profile != null ? profile.PreferredMapId : "";
                CampaignMapDef resolved = catalog != null ? catalog.FindMap(id) : null;
                return resolved != null ? resolved.Id : "pvp_bowang";
            }
            set
            {
                if (profile == null || readOnlyFutureVersion || string.IsNullOrEmpty(value)) return;
                profile.PreferredMapId = value;
                SaveProfile();
            }
        }

        public PvpProfileService(IMetaStorage storage, GameDatabase database, PvpCampaignCatalog catalog, MetaProfileService metaService = null)
        {
            this.storage = storage ?? new PlayerPrefsMetaStorage();
            this.database = database;
            this.catalog = catalog;
            this.metaService = metaService;
            LoadOrCreate();
        }

        private void LoadOrCreate()
        {
            LoadedFromBackup = false;
            readOnlyFutureVersion = false;

            PvpProfileData mainLoaded;
            bool mainFuture;
            bool mainOk = TryLoadFromKey(MainKey, out mainLoaded, out mainFuture);

            PvpProfileData bakLoaded;
            bool bakFuture;
            bool bakOk = TryLoadFromKey(BackupKey, out bakLoaded, out bakFuture);

            if (mainFuture || bakFuture)
            {
                profile = mainOk && !mainFuture ? mainLoaded : (bakOk && !bakFuture ? bakLoaded : PvpProgressionEngine.CreateDefaultCampaignProfile(database, catalog));
                readOnlyFutureVersion = true;
            }
            else if (mainOk)
            {
                profile = mainLoaded;
            }
            else if (bakOk)
            {
                profile = bakLoaded;
                LoadedFromBackup = true;
                SaveProfile();
            }
            else
            {
                profile = PvpProgressionEngine.CreateDefaultCampaignProfile(database, catalog);
            }

            PvpProgressionEngine.EnsureCampaignLists(profile, database, catalog);
        }

        private bool TryLoadFromKey(string key, out PvpProfileData data, out bool futureVersion)
        {
            data = null;
            futureVersion = false;
            string raw = storage.ReadString(key);
            if (string.IsNullOrEmpty(raw)) return false;
            try
            {
                PvpSaveEnvelope env = JsonUtility.FromJson<PvpSaveEnvelope>(raw);
                if (env == null || env.EnvelopeVersion <= 0) return false;
                if (env.EnvelopeVersion > 1)
                {
                    futureVersion = true;
                    data = PvpProgressionEngine.CreateDefaultCampaignProfile(database, catalog);
                    return true;
                }
                if (string.IsNullOrEmpty(env.PayloadJson)) return false;
                if (PvpProgressionEngine.ComputeChecksum(env.PayloadJson) != env.Checksum) return false;

                PvpProfileData parsed = JsonUtility.FromJson<PvpProfileData>(env.PayloadJson);
                if (parsed == null || parsed.SchemaVersion <= 0) return false;
                if (parsed.SchemaVersion > PvpProfileData.CurrentSchemaVersion)
                {
                    futureVersion = true;
                    data = PvpProgressionEngine.CreateDefaultCampaignProfile(database, catalog);
                    return true;
                }
                PvpProgressionEngine.EnsureCampaignLists(parsed, database, catalog);
                data = parsed;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool SaveProfile(bool syncBackupAfterMain = false)
        {
            if (profile == null || readOnlyFutureVersion) return false;
            try
            {
                PvpProgressionEngine.EnsureCampaignLists(profile, database, catalog);
                PvpProfileData bakProbe;
                bool bakFuture;
                bool bakValid = TryLoadFromKey(BackupKey, out bakProbe, out bakFuture);
                if (bakFuture)
                {
                    readOnlyFutureVersion = true;
                    return false;
                }

                string previousMain = storage.ReadString(MainKey);
                PvpProfileData ignored;
                bool ignoredFuture;
                if (!string.IsNullOrEmpty(previousMain) && TryLoadFromKey(MainKey, out ignored, out ignoredFuture) && !ignoredFuture)
                    storage.WriteString(BackupKey, previousMain);

                string payload = JsonUtility.ToJson(profile);
                var env = new PvpSaveEnvelope
                {
                    EnvelopeVersion = 1,
                    Checksum = PvpProgressionEngine.ComputeChecksum(payload),
                    PayloadJson = payload
                };
                string encoded = JsonUtility.ToJson(env);
                storage.WriteString(MainKey, encoded);
                storage.Save();

                PvpProfileData verifyMain;
                bool verifyFuture;
                if (!TryLoadFromKey(MainKey, out verifyMain, out verifyFuture) || verifyFuture)
                    return false;

                if (syncBackupAfterMain || !bakValid)
                {
                    storage.WriteString(BackupKey, encoded);
                    storage.Save();
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("沙盘会战存档保存失败：" + ex.Message);
                return false;
            }
        }

        public void SelectLoadout(int index)
        {
            if (profile == null || readOnlyFutureVersion) return;
            PvpProgressionEngine.EnsureCampaignLists(profile, database, catalog);
            profile.ActiveLoadoutIndex = Mathf.Clamp(index, 0, profile.Loadouts.Count - 1);
            SaveProfile();
        }

        public void UpdateLoadout(int index, IList<string> heroes, string stratagemId)
        {
            if (profile == null || readOnlyFutureVersion) return;
            PvpProgressionEngine.EnsureCampaignLists(profile, database, catalog);
            int idx = Mathf.Clamp(index, 0, profile.Loadouts.Count - 1);
            PvpLoadoutSlot slot = profile.Loadouts[idx];
            if (heroes != null && heroes.Count > 0)
            {
                slot.HeroIds.Clear();
                for (int i = 0; i < heroes.Count && slot.HeroIds.Count < PvpProgressionEngine.MaxLoadoutHeroes; i++)
                    slot.HeroIds.Add(heroes[i]);
            }
            if (!string.IsNullOrEmpty(stratagemId))
                slot.StratagemId = PvpProgressionEngine.MapLegacyStratagemId(stratagemId);

            profile.ActiveLoadoutIndex = idx;
            PvpProgressionEngine.EnsureCampaignLists(profile, database, catalog);
            SaveProfile();
        }

        public PvpMatchSettlement RecordMatch(CampaignMatchResult result, bool localIsHost, bool isMultiplayer, PvpAiTier aiTier, string opponentLabel)
        {
            if (profile == null || readOnlyFutureVersion || result == null) return null;
            PvpMatchSettlement settlement = PvpProgressionEngine.SettleCampaignMatch(profile, result, localIsHost, isMultiplayer, aiTier, opponentLabel);
            if (settlement == null) return null;
            // 仅在 PvP 主/备双键均校验落盘成功后，才向主线帅帐入账军功，防止主键回滚导致重复领奖。
            if (!SaveProfile(true)) return null;
            if (metaService != null && settlement.TotalMeritEarned > 0)
                metaService.AwardExternalMerit(settlement.TotalMeritEarned);
            return settlement;
        }
    }
}
