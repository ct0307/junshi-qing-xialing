using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 子项目 B1 外循环纯领域逻辑：存档校验和、旧档迁移、12 节点军略计算/洗点守恒、对局军功结算与 20 项军功簿成就。
    public static class MetaProgressionEngine
    {
        public static uint ComputeChecksum(string text)
        {
            uint hash = 2166136261u;
            if (string.IsNullOrEmpty(text)) return hash;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= (uint)text[i];
                hash *= 16777619u;
            }
            return hash;
        }

        public static MetaProfileData CreateDefaultProfile()
        {
            return new MetaProfileData
            {
                SchemaVersion = MetaProfileData.CurrentSchemaVersion,
                LegacyMigrated = false,
                DoctrineEnabled = true,
                AssistantHeroId = "zhuge_liang"
            };
        }

        public static void EnsureLists(MetaProfileData profile)
        {
            if (profile == null) return;
            if (profile.ClearedLevelIds == null) profile.ClearedLevelIds = new List<string>();
            if (profile.PerfectLevelIds == null) profile.PerfectLevelIds = new List<string>();
            if (profile.FactionVictoryCounts == null) profile.FactionVictoryCounts = new List<KeyIntPair>();
            if (profile.DoctrineLevels == null) profile.DoctrineLevels = new List<KeyIntPair>();
            if (profile.HeroStats == null) profile.HeroStats = new List<HeroCareerStat>();
            if (profile.ClaimedAchievementIds == null) profile.ClaimedAchievementIds = new List<string>();
            if (string.IsNullOrEmpty(profile.AssistantHeroId)) profile.AssistantHeroId = "zhuge_liang";

            if (profile.MeritBalance < 0) profile.MeritBalance = 0;
            if (profile.TotalBattles < 0) profile.TotalBattles = 0;
            if (profile.TotalVictories < 0) profile.TotalVictories = 0;
            if (profile.TotalDefeatedEnemies < 0) profile.TotalDefeatedEnemies = 0;
            if (profile.HighestBurst < 0) profile.HighestBurst = 0;
            if (profile.TotalTacticsPicked < 0) profile.TotalTacticsPicked = 0;
            if (profile.TotalMeritEarned < profile.MeritBalance) profile.TotalMeritEarned = profile.MeritBalance;

            SanitizeStringList(profile.ClearedLevelIds);
            SanitizeStringList(profile.PerfectLevelIds);
            SanitizeStringList(profile.ClaimedAchievementIds);
            SanitizeKeyIntList(profile.FactionVictoryCounts);
            SanitizeKeyIntList(profile.DoctrineLevels);
            SanitizeHeroStats(profile.HeroStats);
        }

        public static int MigrateFromLegacy(MetaProfileData profile, GameDatabase database,
            Func<string, bool> isLegacyCleared, Func<string, int> getLegacyBestCastle)
        {
            if (profile == null) return 0;
            EnsureLists(profile);
            if (profile.LegacyMigrated) return 0;
            if (database == null || database.Levels == null || database.Meta == null || !database.Meta.Enabled || isLegacyCleared == null)
                return 0;
            profile.LegacyMigrated = true;

            int granted = 0;
            MetaConfig config = database.Meta;
            for (int i = 0; i < database.Levels.Count; i++)
            {
                LevelDefinition lv = database.Levels[i];
                if (lv == null || string.IsNullOrEmpty(lv.Id)) continue;
                bool cleared = isLegacyCleared != null && isLegacyCleared(lv.Id);
                if (!cleared) continue;

                bool addedClear = AddUnique(profile.ClearedLevelIds, lv.Id);
                int bestCastle = getLegacyBestCastle != null ? getLegacyBestCastle(lv.Id) : 0;
                if (bestCastle >= lv.CastleMaxHealth)
                    AddUnique(profile.PerfectLevelIds, lv.Id);

                if (addedClear)
                {
                    LevelMeritReward reward = config == null ? null : config.FindLevelReward(lv.Id);
                    int firstBonus = reward != null ? reward.FirstClearBonus : 60;
                    profile.MeritBalance += firstBonus;
                    profile.TotalMeritEarned += firstBonus;
                    granted += firstBonus;
                }
            }
            if (profile.ClearedLevelIds.Count > profile.TotalVictories)
                profile.TotalVictories = profile.ClearedLevelIds.Count;
            if (profile.TotalVictories > profile.TotalBattles)
                profile.TotalBattles = profile.TotalVictories;
            return granted;
        }

        public static int GetDoctrineLevel(MetaProfileData profile, string doctrineId)
        {
            if (profile == null || profile.DoctrineLevels == null || string.IsNullOrEmpty(doctrineId)) return 0;
            for (int i = 0; i < profile.DoctrineLevels.Count; i++)
            {
                KeyIntPair pair = profile.DoctrineLevels[i];
                if (pair != null && pair.Key == doctrineId) return Math.Max(0, pair.Value);
            }
            return 0;
        }

        public static int GetTotalDoctrineLevel(MetaProfileData profile, MetaConfig config)
        {
            if (profile == null || config == null || config.Doctrines == null) return 0;
            int total = 0;
            for (int i = 0; i < config.Doctrines.Count; i++)
            {
                MetaDoctrineDefinition def = config.Doctrines[i];
                if (def == null) continue;
                int lv = Math.Min(def.MaxLevel, GetDoctrineLevel(profile, def.Id));
                if (lv > 0) total += lv;
            }
            return total;
        }

        public static int GetInvestedMerit(MetaProfileData profile, MetaConfig config)
        {
            if (profile == null || config == null || config.Doctrines == null) return 0;
            int spent = 0;
            for (int i = 0; i < config.Doctrines.Count; i++)
            {
                MetaDoctrineDefinition def = config.Doctrines[i];
                if (def == null || def.LevelCosts == null) continue;
                int lv = Math.Min(def.MaxLevel, Math.Min(def.LevelCosts.Count, GetDoctrineLevel(profile, def.Id)));
                for (int k = 0; k < lv; k++)
                    spent += Math.Max(0, def.LevelCosts[k]);
            }
            return spent;
        }

        public static int GetNextUpgradeCost(MetaProfileData profile, MetaDoctrineDefinition def)
        {
            if (profile == null || def == null || def.LevelCosts == null) return -1;
            int current = GetDoctrineLevel(profile, def.Id);
            if (current >= def.MaxLevel || current >= def.LevelCosts.Count) return -1;
            return def.LevelCosts[current];
        }

        public static bool TryUpgradeDoctrine(MetaProfileData profile, MetaConfig config, string doctrineId, out string error)
        {
            error = null;
            if (profile == null || config == null || !config.Enabled)
            {
                error = "军略系统未启用";
                return false;
            }
            EnsureLists(profile);
            MetaDoctrineDefinition def = config.FindDoctrine(doctrineId);
            if (def == null)
            {
                error = "未找到指定军略节点";
                return false;
            }
            int current = GetDoctrineLevel(profile, def.Id);
            if (current >= def.MaxLevel || def.LevelCosts == null || current >= def.LevelCosts.Count)
            {
                error = "该军略已臻满级";
                return false;
            }
            int cost = def.LevelCosts[current];
            if (cost < 0 || profile.MeritBalance < cost)
            {
                error = "军功不足，需要 " + cost + " 军功";
                return false;
            }
            profile.MeritBalance -= cost;
            SetKeyInt(profile.DoctrineLevels, def.Id, current + 1);
            return true;
        }

        public static int ResetAllDoctrines(MetaProfileData profile, MetaConfig config)
        {
            if (profile == null || config == null) return 0;
            EnsureLists(profile);
            int refund = GetInvestedMerit(profile, config);
            profile.DoctrineLevels.Clear();
            profile.MeritBalance += refund;
            return refund;
        }

        public static MetaBattleBonus BuildBattleBonus(MetaProfileData profile, MetaConfig config)
        {
            var bonus = new MetaBattleBonus();
            if (profile == null || config == null || !config.Enabled || !profile.DoctrineEnabled || config.Doctrines == null)
                return bonus;

            int totalLv = 0;
            for (int i = 0; i < config.Doctrines.Count; i++)
            {
                MetaDoctrineDefinition def = config.Doctrines[i];
                if (def == null) continue;
                int lv = Math.Min(def.MaxLevel, GetDoctrineLevel(profile, def.Id));
                if (lv <= 0) continue;
                totalLv += lv;
                float val = def.ValuePerLevel * lv;

                if (def.EffectKey == "global_damage") bonus.GlobalDamageAdd += val;
                else if (def.EffectKey == "armor_pierce") bonus.ArmorPierceAdd += val;
                else if (def.EffectKey == "global_range") bonus.GlobalRangeAdd += val;
                else if (def.EffectKey == "initial_gold") bonus.BonusInitialGold += (int)Math.Round(val);
                else if (def.EffectKey == "upgrade_discount") bonus.UpgradeCostDiscount += val;
                else if (def.EffectKey == "castle_health") bonus.BonusCastleHealth += (int)Math.Round(val);
                else if (def.EffectKey == "stratagem_charge") bonus.StratagemChargeAdd += val;
                else if (def.EffectKey == "stratagem_radius") bonus.StratagemRadiusAdd += val;
                else if (def.EffectKey == "free_reroll") bonus.BonusFreeRerolls += (int)Math.Round(val);
                else if (def.EffectKey == "combo_cooldown") bonus.FactionComboCooldownReduce += val;
                else if (def.EffectKey == "combo_damage") bonus.GlobalFactionComboDamageAdd += val;
                else if (def.EffectKey == "status_damage") bonus.StatusTargetDamageAdd += val;
            }
            bonus.TotalDoctrineLevel = totalLv;
            bonus.IsActive = totalLv > 0;
            return bonus;
        }

        public static BattleMetaInput BuildInputFromSession(BattleSession session, LevelDefinition level)
        {
            var input = new BattleMetaInput();
            if (session == null || level == null) return input;
            input.LevelId = level.Id;
            input.Victory = session.State == BattleState.Victory;
            input.CurrentWave = session.CurrentWave;
            input.TotalWaves = session.TotalWaves;
            input.CastleHealth = session.CastleHealth;
            input.EffectiveCastleMaxHealth = session.EffectiveCastleMaxHealth;
            input.LeakedCount = session.LeakedCount;
            input.DefeatedEnemies = session.DefeatedCount;
            input.ExpectedBossCount = session.ExpectedBossCount;
            input.DefeatedBossCount = session.DefeatedBossCount;
            input.BossBreachCount = session.BossBreachCount;
            input.HighestBurstTier = session.HighestBurstTier;
            input.PickedTacticsCount = session.PickedTactics == null ? 0 : session.PickedTactics.Count;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (session.Heroes != null)
            {
                for (int i = 0; i < session.Heroes.Count; i++)
                {
                    HeroUnit h = session.Heroes[i];
                    if (h == null || h.Definition == null || string.IsNullOrEmpty(h.Definition.Id)) continue;
                    if (!seen.Add(h.Definition.Id)) continue;
                    input.DeployedHeroes.Add(new HeroBattleParticipation
                    {
                        HeroId = h.Definition.Id,
                        Faction = h.Definition.Faction,
                        ReachedTier3 = h.Level >= BattleSession.MaxHeroLevel
                    });
                }
            }
            return input;
        }

        public static BattleMetaSummary SettleBattle(MetaProfileData profile, GameDatabase database, BattleMetaInput input)
        {
            var summary = new BattleMetaSummary();
            if (profile == null || database == null || input == null) return summary;
            EnsureLists(profile);

            int claimableBefore = CountClaimableAchievements(profile, database);
            MetaConfig config = database.Meta;
            LevelMeritReward reward = config == null ? null : config.FindLevelReward(input.LevelId);

            int baseVictory = reward != null ? reward.BaseVictoryMerit : 60;
            int firstBonusCfg = reward != null ? reward.FirstClearBonus : 60;
            int perfectBonusCfg = reward != null ? reward.PerfectClearBonus : 20;
            int allBossBonusCfg = reward != null ? reward.AllBossBonus : 15;
            int defeatMin = reward != null ? reward.DefeatMinMerit : 15;
            float defeatRatioScale = reward != null && reward.DefeatWaveRatioScale > 0f ? reward.DefeatWaveRatioScale : 0.40f;

            profile.TotalBattles++;
            profile.TotalDefeatedEnemies += Math.Max(0, input.DefeatedEnemies);
            if (input.HighestBurstTier > profile.HighestBurst)
                profile.HighestBurst = input.HighestBurstTier;
            profile.TotalTacticsPicked += Math.Max(0, input.PickedTacticsCount);

            summary.Victory = input.Victory;
            if (input.Victory)
            {
                profile.TotalVictories++;
                summary.BaseMerit = baseVictory;

                bool firstClear = !string.IsNullOrEmpty(input.LevelId) && AddUnique(profile.ClearedLevelIds, input.LevelId);
                summary.IsFirstClear = firstClear;
                if (firstClear) summary.FirstClearBonus = firstBonusCfg;

                bool perfect = input.LeakedCount == 0 && input.EffectiveCastleMaxHealth > 0 && input.CastleHealth >= input.EffectiveCastleMaxHealth;
                summary.IsPerfectClear = perfect;
                if (perfect)
                {
                    if (!string.IsNullOrEmpty(input.LevelId)) AddUnique(profile.PerfectLevelIds, input.LevelId);
                    summary.PerfectClearBonus = perfectBonusCfg;
                }

                bool allBoss = input.ExpectedBossCount > 0 && input.DefeatedBossCount >= input.ExpectedBossCount && input.BossBreachCount == 0;
                summary.AllBossDefeated = allBoss;
                if (allBoss) summary.AllBossBonus = allBossBonusCfg;
            }
            else
            {
                float ratio = input.TotalWaves > 0 ? Math.Max(0f, Math.Min(1f, (float)input.CurrentWave / input.TotalWaves)) : 0f;
                int scaled = (int)Math.Round(baseVictory * defeatRatioScale * ratio);
                summary.BaseMerit = Math.Max(defeatMin, scaled);
            }

            // 更新 44 将生涯统计与四阵营胜利数（>=4 同阵营出阵获胜记入该阵营胜场），按 HeroId 去重防刷。
            var factionCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var seenHeroIds = new HashSet<string>(StringComparer.Ordinal);
            if (input.DeployedHeroes != null)
            {
                for (int i = 0; i < input.DeployedHeroes.Count; i++)
                {
                    HeroBattleParticipation p = input.DeployedHeroes[i];
                    if (p == null || string.IsNullOrEmpty(p.HeroId)) continue;
                    if (!seenHeroIds.Add(p.HeroId)) continue;
                    HeroCareerStat stat = GetOrCreateHeroStat(profile, p.HeroId);
                    stat.DeployCount++;
                    if (input.Victory) stat.VictoryCount++;
                    if (p.ReachedTier3) stat.Tier3Count++;
                    if (input.Victory && !string.IsNullOrEmpty(p.Faction))
                    {
                        int cur;
                        factionCounts.TryGetValue(p.Faction, out cur);
                        factionCounts[p.Faction] = cur + 1;
                    }
                }
            }
            if (input.Victory)
            {
                foreach (KeyValuePair<string, int> kv in factionCounts)
                {
                    if (kv.Value >= 4)
                        SetKeyInt(profile.FactionVictoryCounts, kv.Key, GetKeyInt(profile.FactionVictoryCounts, kv.Key) + 1);
                }
            }

            summary.TotalMeritEarned = summary.BaseMerit + summary.FirstClearBonus + summary.PerfectClearBonus + summary.AllBossBonus;
            profile.MeritBalance += summary.TotalMeritEarned;
            profile.TotalMeritEarned += summary.TotalMeritEarned;
            summary.NewMeritBalance = profile.MeritBalance;

            int claimableAfter = CountClaimableAchievements(profile, database);
            summary.TotalClaimableAchievements = claimableAfter;
            summary.NewlyClaimableAchievements = Math.Max(0, claimableAfter - claimableBefore);
            return summary;
        }

        public static HeroCareerStat GetHeroStat(MetaProfileData profile, string heroId)
        {
            if (profile == null || profile.HeroStats == null || string.IsNullOrEmpty(heroId)) return null;
            for (int i = 0; i < profile.HeroStats.Count; i++)
                if (profile.HeroStats[i] != null && profile.HeroStats[i].HeroId == heroId)
                    return profile.HeroStats[i];
            return null;
        }

        public static int CountDeployedUniqueHeroes(MetaProfileData profile)
        {
            if (profile == null || profile.HeroStats == null) return 0;
            int count = 0;
            for (int i = 0; i < profile.HeroStats.Count; i++)
                if (profile.HeroStats[i] != null && profile.HeroStats[i].DeployCount > 0) count++;
            return count;
        }

        public static List<AchievementProgressSnapshot> EvaluateAchievements(MetaProfileData profile, GameDatabase database)
        {
            var list = new List<AchievementProgressSnapshot>();
            if (profile == null || database == null || database.Meta == null || database.Meta.Achievements == null)
                return list;
            EnsureLists(profile);

            MetaConfig config = database.Meta;
            for (int i = 0; i < config.Achievements.Count; i++)
            {
                MetaAchievementDefinition def = config.Achievements[i];
                if (def == null) continue;
                int current = EvaluateMetric(profile, config, def.Metric, def.Param);
                bool completed = current >= def.Target;
                bool claimed = profile.ClaimedAchievementIds.Contains(def.Id);
                list.Add(new AchievementProgressSnapshot
                {
                    Definition = def,
                    Current = Math.Min(current, def.Target),
                    Target = def.Target,
                    Completed = completed,
                    Claimed = claimed,
                    Claimable = completed && !claimed
                });
            }
            return list;
        }

        public static int CountClaimableAchievements(MetaProfileData profile, GameDatabase database)
        {
            List<AchievementProgressSnapshot> list = EvaluateAchievements(profile, database);
            int count = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Claimable) count++;
            return count;
        }

        public static int SumClaimableAchievementMerit(MetaProfileData profile, GameDatabase database)
        {
            List<AchievementProgressSnapshot> list = EvaluateAchievements(profile, database);
            int merit = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Claimable) merit += list[i].Definition.RewardMerit;
            return merit;
        }

        public static int TryClaimAchievement(MetaProfileData profile, GameDatabase database, string achievementId)
        {
            if (profile == null || database == null || string.IsNullOrEmpty(achievementId)) return 0;
            EnsureLists(profile);
            List<AchievementProgressSnapshot> list = EvaluateAchievements(profile, database);
            for (int i = 0; i < list.Count; i++)
            {
                AchievementProgressSnapshot snap = list[i];
                if (snap.Definition.Id == achievementId && snap.Claimable)
                {
                    profile.ClaimedAchievementIds.Add(achievementId);
                    profile.MeritBalance += snap.Definition.RewardMerit;
                    profile.TotalMeritEarned += snap.Definition.RewardMerit;
                    return snap.Definition.RewardMerit;
                }
            }
            return 0;
        }

        public static int ClaimAllAchievements(MetaProfileData profile, GameDatabase database)
        {
            if (profile == null || database == null) return 0;
            EnsureLists(profile);
            List<AchievementProgressSnapshot> list = EvaluateAchievements(profile, database);
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                AchievementProgressSnapshot snap = list[i];
                if (snap.Claimable)
                {
                    profile.ClaimedAchievementIds.Add(snap.Definition.Id);
                    profile.MeritBalance += snap.Definition.RewardMerit;
                    profile.TotalMeritEarned += snap.Definition.RewardMerit;
                    total += snap.Definition.RewardMerit;
                }
            }
            return total;
        }

        private static int EvaluateMetric(MetaProfileData profile, MetaConfig config, string metric, string param)
        {
            if (metric == "total_battles") return profile.TotalBattles;
            if (metric == "level_clear") return !string.IsNullOrEmpty(param) && profile.ClearedLevelIds.Contains(param) ? 1 : 0;
            if (metric == "cleared_levels_count") return profile.ClearedLevelIds.Count;
            if (metric == "perfect_levels_count") return profile.PerfectLevelIds.Count;
            if (metric == "faction_win") return GetKeyInt(profile.FactionVictoryCounts, param);
            if (metric == "total_kills") return profile.TotalDefeatedEnemies;
            if (metric == "highest_burst") return profile.HighestBurst;
            if (metric == "total_tactics") return profile.TotalTacticsPicked;
            if (metric == "unique_heroes_deployed") return CountDeployedUniqueHeroes(profile);
            if (metric == "total_tier3")
            {
                int sum = 0;
                for (int i = 0; i < profile.HeroStats.Count; i++)
                    if (profile.HeroStats[i] != null) sum += Math.Max(0, profile.HeroStats[i].Tier3Count);
                return sum;
            }
            if (metric == "doctrine_total_level") return GetTotalDoctrineLevel(profile, config);
            return 0;
        }

        private static HeroCareerStat GetOrCreateHeroStat(MetaProfileData profile, string heroId)
        {
            HeroCareerStat existing = GetHeroStat(profile, heroId);
            if (existing != null) return existing;
            var created = new HeroCareerStat { HeroId = heroId };
            profile.HeroStats.Add(created);
            return created;
        }

        private static bool AddUnique(List<string> list, string value)
        {
            if (list == null || string.IsNullOrEmpty(value) || list.Contains(value)) return false;
            list.Add(value);
            return true;
        }

        private static int GetKeyInt(List<KeyIntPair> list, string key)
        {
            if (list == null || string.IsNullOrEmpty(key)) return 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Key == key) return list[i].Value;
            return 0;
        }

        private static void SetKeyInt(List<KeyIntPair> list, string key, int value)
        {
            if (list == null || string.IsNullOrEmpty(key)) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Key == key)
                {
                    list[i].Value = value;
                    return;
                }
            }
            list.Add(new KeyIntPair { Key = key, Value = value });
        }

        private static void SanitizeStringList(List<string> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int write = 0;
            for (int i = 0; i < list.Count; i++)
            {
                string item = list[i];
                if (string.IsNullOrEmpty(item) || !seen.Add(item)) continue;
                list[write++] = item;
            }
            if (write < list.Count) list.RemoveRange(write, list.Count - write);
        }

        private static void SanitizeKeyIntList(List<KeyIntPair> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int write = 0;
            for (int i = 0; i < list.Count; i++)
            {
                KeyIntPair pair = list[i];
                if (pair == null || string.IsNullOrEmpty(pair.Key) || !seen.Add(pair.Key)) continue;
                if (pair.Value < 0) pair.Value = 0;
                list[write++] = pair;
            }
            if (write < list.Count) list.RemoveRange(write, list.Count - write);
        }

        private static void SanitizeHeroStats(List<HeroCareerStat> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int write = 0;
            for (int i = 0; i < list.Count; i++)
            {
                HeroCareerStat stat = list[i];
                if (stat == null || string.IsNullOrEmpty(stat.HeroId) || !seen.Add(stat.HeroId)) continue;
                if (stat.DeployCount < 0) stat.DeployCount = 0;
                if (stat.VictoryCount < 0) stat.VictoryCount = 0;
                if (stat.Tier3Count < 0) stat.Tier3Count = 0;
                list[write++] = stat;
            }
            if (write < list.Count) list.RemoveRange(write, list.Count - write);
        }
    }
}
