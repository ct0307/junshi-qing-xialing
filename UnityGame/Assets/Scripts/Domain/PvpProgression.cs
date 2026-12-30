using System;
using System.Collections.Generic;
using System.Text;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public sealed class PvpLoadoutSlot
    {
        public string Name;
        public List<string> HeroIds = new List<string>();
        // 保留旧字段以确保旧档 JSON 零报错反序列化。
        public List<string> BossCardIds = new List<string>();
        public string StratagemId = "camp_fire_chain";
    }

    [Serializable]
    public sealed class PvpRecentMatchEntry
    {
        public string MapId;
        public string Outcome;
        public string OpponentLabel;
        public string ScoreSummary;
        public int PointsDelta;
        public int MeritEarned;
        public string MvpHeroId;
    }

    [Serializable]
    public sealed class PvpMapMasteryEntry
    {
        public string MapId;
        public int Matches;
        public int Wins;
    }

    [Serializable]
    public sealed class PvpProfileData
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public int RankPoints;
        public int PeakRankPoints;
        public int CurrentWinStreak;
        public int BestWinStreak;
        public int TotalMatches;
        public int Wins;
        public int Losses;
        public int Draws;
        public int ModeAWins;
        public int ModeBWins;
        public int DefenderWins;
        public int AttackerWins;
        public int TotalAmbushesTriggered;
        public int TotalScoutsSpotted;
        public int TotalBossesSlain;
        public int TotalStratagemsCast;
        public int TotalSupplyCuts;
        public int TotalConvoysRaided;
        public int TotalDuelWins;
        public int DefeatedMasterAiCount;
        public int PreferredAiTier = (int)PvpAiTier.Standard;
        public string PreferredMapId = "pvp_bowang";
        public int PreferredMutator;
        public int ActiveLoadoutIndex;
        public List<PvpLoadoutSlot> Loadouts = new List<PvpLoadoutSlot>();
        public List<PvpRecentMatchEntry> RecentMatches = new List<PvpRecentMatchEntry>();
        public List<int> ClaimedRankMilestones = new List<int>();
        public List<PvpMapMasteryEntry> MapMastery = new List<PvpMapMasteryEntry>();
        public List<string> SettledMatchIds = new List<string>();
    }

    [Serializable]
    public sealed class PvpSaveEnvelope
    {
        public int EnvelopeVersion = 1;
        public string Checksum;
        public string PayloadJson;
    }

    public sealed class PvpRankInfo
    {
        public int TierIndex;
        public string Title;
        public int MinPoints;
        public int NextTierPoints;
        public int PromotionBonusMerit;
    }

    public sealed class PvpMatchSettlement
    {
        public int PointsBefore;
        public int PointsAfter;
        public int PointsDelta;
        public PvpRankInfo RankBefore;
        public PvpRankInfo RankAfter;
        public bool Promoted;
        public int BaseMerit;
        public int PromotionMerit;
        public int TotalMeritEarned;
        public int WinStreakAfter;
        public bool HitRankCap;
        public int RankCapValue;
    }

    // 纯 C# 5 沙盘会战公平排位、44 将 6 将主力军阵与主线军功反哺结算引擎。
    public static class PvpProgressionEngine
    {
        public const int MaxLoadoutSlots = 3;
        public const int MaxLoadoutHeroes = 6;
        public const int MaxRecentMatches = 10;
        public const int NoviceRankCap = 200;
        public const int StandardRankCap = 750;

        private static readonly PvpRankInfo[] Ranks =
        {
            new PvpRankInfo { TierIndex = 0, Title = "校尉",     MinPoints = 0,    NextTierPoints = 200,  PromotionBonusMerit = 0 },
            new PvpRankInfo { TierIndex = 1, Title = "中郎将",   MinPoints = 200,  NextTierPoints = 450,  PromotionBonusMerit = 50 },
            new PvpRankInfo { TierIndex = 2, Title = "偏将军",   MinPoints = 450,  NextTierPoints = 750,  PromotionBonusMerit = 80 },
            new PvpRankInfo { TierIndex = 3, Title = "征虏将军", MinPoints = 750,  NextTierPoints = 1100, PromotionBonusMerit = 110 },
            new PvpRankInfo { TierIndex = 4, Title = "大都督",   MinPoints = 1100, NextTierPoints = 1500, PromotionBonusMerit = 150 },
            new PvpRankInfo { TierIndex = 5, Title = "军师祭酒", MinPoints = 1500, NextTierPoints = 1500, PromotionBonusMerit = 200 }
        };

        public static PvpRankInfo[] GetAllRanks() { return Ranks; }

        public static PvpRankInfo ResolveRank(int points)
        {
            int p = Math.Max(0, points);
            for (int i = Ranks.Length - 1; i >= 0; i--)
                if (p >= Ranks[i].MinPoints) return Ranks[i];
            return Ranks[0];
        }

        public static string AiTierDisplayName(PvpAiTier tier)
        {
            if (tier == PvpAiTier.Novice) return "初阵 · 曹仁";
            if (tier == PvpAiTier.Master) return "毒士 · 司马懿";
            return "老练 · 张郃";
        }

        public static string AiTierShortLabel(PvpAiTier tier)
        {
            if (tier == PvpAiTier.Novice) return "初阵·曹仁";
            if (tier == PvpAiTier.Master) return "毒士·司马懿";
            return "老练·张郃";
        }

        public static string MapLegacyStratagemId(string id)
        {
            if (id == "bowang_fire_order" || id == "camp_fire_chain") return "camp_fire_chain";
            if (id == "bowang_mist_array" || id == "camp_eight_mist") return "camp_eight_mist";
            if (id == "bowang_ambush_rally" || id == "camp_forced_rally") return "camp_forced_rally";
            return "camp_fire_chain";
        }

        public static int ResolveAiRankCap(bool isMultiplayer, PvpAiTier aiTier)
        {
            if (isMultiplayer || aiTier == PvpAiTier.Master) return int.MaxValue;
            if (aiTier == PvpAiTier.Novice) return NoviceRankCap;
            return StandardRankCap;
        }

        public static PvpProfileData CreateDefaultCampaignProfile(GameDatabase db, PvpCampaignCatalog catalog)
        {
            var profile = new PvpProfileData();
            EnsureCampaignLists(profile, db, catalog);
            return profile;
        }

        public static void EnsureCampaignLists(PvpProfileData profile, GameDatabase db, PvpCampaignCatalog catalog)
        {
            if (profile == null) return;
            if (profile.Loadouts == null) profile.Loadouts = new List<PvpLoadoutSlot>();
            if (profile.RecentMatches == null) profile.RecentMatches = new List<PvpRecentMatchEntry>();
            if (profile.ClaimedRankMilestones == null) profile.ClaimedRankMilestones = new List<int>();
            if (profile.MapMastery == null) profile.MapMastery = new List<PvpMapMasteryEntry>();
            if (profile.SettledMatchIds == null) profile.SettledMatchIds = new List<string>();
            if (string.IsNullOrEmpty(profile.PreferredMapId)) profile.PreferredMapId = "pvp_bowang";
            if (profile.RankPoints < 0) profile.RankPoints = 0;
            if (profile.PeakRankPoints < profile.RankPoints) profile.PeakRankPoints = profile.RankPoints;

            string[] defaultNames = { "常备一阵 · 博望奇袭", "常备二阵 · 蜀汉虎贲", "常备三阵 · 江东水火" };
            string[][] defaultRosters =
            {
                new[] { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" },
                new[] { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong", "zhuge_liang", "liu_bei" },
                new[] { "zhou_yu", "lu_xun", "lv_meng", "sun_ce", "taishi_ci", "lu_su" }
            };
            string[] defaultStrats = { "camp_fire_chain", "camp_forced_rally", "camp_eight_mist" };

            while (profile.Loadouts.Count < MaxLoadoutSlots)
            {
                int idx = profile.Loadouts.Count;
                profile.Loadouts.Add(new PvpLoadoutSlot
                {
                    Name = defaultNames[idx],
                    HeroIds = new List<string>(defaultRosters[idx]),
                    StratagemId = defaultStrats[idx]
                });
            }
            if (profile.Loadouts.Count > MaxLoadoutSlots)
                profile.Loadouts.RemoveRange(MaxLoadoutSlots, profile.Loadouts.Count - MaxLoadoutSlots);

            for (int i = 0; i < profile.Loadouts.Count; i++)
                NormalizeCampaignLoadout(profile.Loadouts[i], defaultNames[i], defaultRosters[i], defaultStrats[i], db, catalog);

            if (profile.ActiveLoadoutIndex < 0 || profile.ActiveLoadoutIndex >= profile.Loadouts.Count)
                profile.ActiveLoadoutIndex = 0;
            if (profile.PreferredAiTier < 0 || profile.PreferredAiTier > (int)PvpAiTier.Master)
                profile.PreferredAiTier = (int)PvpAiTier.Standard;
        }

        private static void NormalizeCampaignLoadout(PvpLoadoutSlot slot, string fallbackName, string[] fallbackHeroes, string fallbackStrat, GameDatabase db, PvpCampaignCatalog catalog)
        {
            if (slot == null) return;
            if (string.IsNullOrEmpty(slot.Name)) slot.Name = fallbackName;
            if (slot.HeroIds == null) slot.HeroIds = new List<string>();
            if (slot.BossCardIds == null) slot.BossCardIds = new List<string>();

            // 旧档 10 将自动平滑截断保留前 6 将，零丢档。
            var cleanHeroes = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < slot.HeroIds.Count && cleanHeroes.Count < MaxLoadoutHeroes; i++)
            {
                string id = slot.HeroIds[i];
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                if (db == null || db.FindHero(id) != null) cleanHeroes.Add(id);
            }
            for (int i = 0; i < fallbackHeroes.Length && cleanHeroes.Count < MaxLoadoutHeroes; i++)
            {
                string id = fallbackHeroes[i];
                if (!seen.Add(id)) continue;
                if (db == null || db.FindHero(id) != null) cleanHeroes.Add(id);
            }
            slot.HeroIds = cleanHeroes;

            string mapped = MapLegacyStratagemId(slot.StratagemId);
            if (catalog != null && catalog.FindStratagem(mapped) == null) mapped = fallbackStrat;
            slot.StratagemId = mapped;
        }

        public static PvpLoadoutSlot GetActiveCampaignLoadout(PvpProfileData profile, GameDatabase db, PvpCampaignCatalog catalog)
        {
            EnsureCampaignLists(profile, db, catalog);
            return profile.Loadouts[profile.ActiveLoadoutIndex];
        }

        public static PvpMatchSettlement SettleCampaignMatch(
            PvpProfileData profile,
            CampaignMatchResult result,
            bool localIsHost,
            bool isMultiplayer,
            PvpAiTier aiTier,
            string opponentLabel)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            if (result == null) throw new ArgumentNullException("result");
            EnsureCampaignLists(profile, null, null);

            if (!string.IsNullOrEmpty(result.MatchId))
            {
                if (profile.SettledMatchIds.Contains(result.MatchId)) return null;
                profile.SettledMatchIds.Add(result.MatchId);
                if (profile.SettledMatchIds.Count > 32)
                    profile.SettledMatchIds.RemoveRange(0, profile.SettledMatchIds.Count - 32);
            }

            bool isDraw = result.Winner == PvpMatchWinner.Draw;
            bool localWon = !isDraw && ((localIsHost && result.Winner == PvpMatchWinner.Host) || (!localIsHost && result.Winner == PvpMatchWinner.Client));

            PvpRankInfo rankBefore = ResolveRank(profile.RankPoints);
            int pointsBefore = profile.RankPoints;
            int rankCap = ResolveAiRankCap(isMultiplayer, aiTier);
            bool hitCap = false;

            int delta;
            if (localWon)
            {
                profile.CurrentWinStreak++;
                if (profile.CurrentWinStreak > profile.BestWinStreak)
                    profile.BestWinStreak = profile.CurrentWinStreak;
                int baseWin = isMultiplayer ? 36 : (aiTier == PvpAiTier.Master ? 34 : (aiTier == PvpAiTier.Novice ? 18 : 28));
                int streakBonus = profile.CurrentWinStreak >= 3 ? 6 : 0;
                int rawDelta = baseWin + streakBonus;
                if (profile.RankPoints >= rankCap)
                {
                    delta = 0;
                    hitCap = true;
                }
                else
                {
                    delta = Math.Min(rankCap - profile.RankPoints, rawDelta);
                    if (rankCap < int.MaxValue && profile.RankPoints + delta >= rankCap) hitCap = true;
                }
            }
            else if (isDraw)
            {
                if (profile.RankPoints >= rankCap)
                {
                    delta = 0;
                    hitCap = true;
                }
                else
                {
                    delta = Math.Min(rankCap - profile.RankPoints, 6);
                }
            }
            else
            {
                profile.CurrentWinStreak = 0;
                delta = rankBefore.TierIndex == 0 ? 0 : -14;
            }

            profile.RankPoints = Math.Max(0, profile.RankPoints + delta);
            if (profile.RankPoints > profile.PeakRankPoints)
                profile.PeakRankPoints = profile.RankPoints;

            PvpRankInfo rankAfter = ResolveRank(profile.RankPoints);
            bool promoted = rankAfter.TierIndex > rankBefore.TierIndex;

            // 主线军功全难度照常全额发放，不因排位封顶惩罚休闲玩家。
            int baseRaw = localWon ? 45 : (isDraw ? 25 : 15);
            double mult = isMultiplayer ? 1.30 : (aiTier == PvpAiTier.Master ? 1.35 : (aiTier == PvpAiTier.Novice ? 0.85 : 1.0));
            int baseMerit = Math.Max(10, (int)Math.Round(baseRaw * mult));
            int promoMerit = 0;
            for (int t = 1; t <= rankAfter.TierIndex; t++)
            {
                if (!profile.ClaimedRankMilestones.Contains(t))
                {
                    profile.ClaimedRankMilestones.Add(t);
                    promoMerit += Ranks[t].PromotionBonusMerit;
                }
            }

            profile.TotalMatches++;
            if (localWon)
            {
                profile.Wins++;
                if (!isMultiplayer && aiTier == PvpAiTier.Master) profile.DefeatedMasterAiCount++;
            }
            else if (isDraw) profile.Draws++;
            else profile.Losses++;

            CampaignSideStats ownStats = localIsHost ? result.WestStats : result.EastStats;
            CampaignSideStats oppStats = localIsHost ? result.EastStats : result.WestStats;
            if (ownStats != null)
            {
                profile.TotalAmbushesTriggered += ownStats.AmbushTriggers;
                profile.TotalScoutsSpotted += ownStats.ScoutsSpottedAmbushes;
                profile.TotalBossesSlain += ownStats.SquadRoutsCaused;
                profile.TotalStratagemsCast += ownStats.StratagemsCast;
                profile.TotalSupplyCuts += ownStats.SupplyCutsCaused;
                profile.TotalConvoysRaided += ownStats.ConvoysRaided;
                profile.TotalDuelWins += ownStats.DuelWins;
            }

            string scoreStr = ownStats != null && oppStats != null
                ? ("军心 " + (int)Math.Round(ownStats.RemainingMomentum) + ":" + (int)Math.Round(oppStats.RemainingMomentum)
                   + " · 营防 " + (int)Math.Round(ownStats.RemainingCampHealth) + ":" + (int)Math.Round(oppStats.RemainingCampHealth))
                : "—";

            string matchMapId = !string.IsNullOrEmpty(result.MapId) ? result.MapId : "pvp_bowang";
            PvpMapMasteryEntry mastery = profile.MapMastery.Find(m => m != null && m.MapId == matchMapId);
            if (mastery == null)
            {
                mastery = new PvpMapMasteryEntry { MapId = matchMapId };
                profile.MapMastery.Add(mastery);
            }
            mastery.Matches++;
            if (localWon) mastery.Wins++;

            profile.RecentMatches.Insert(0, new PvpRecentMatchEntry
            {
                MapId = matchMapId,
                Outcome = localWon ? "win" : (isDraw ? "draw" : "loss"),
                OpponentLabel = string.IsNullOrEmpty(opponentLabel) ? AiTierShortLabel(aiTier) : opponentLabel,
                ScoreSummary = scoreStr,
                PointsDelta = delta,
                MeritEarned = baseMerit + promoMerit,
                MvpHeroId = ownStats != null ? (ownStats.MvpHeroId ?? "") : ""
            });
            if (profile.RecentMatches.Count > MaxRecentMatches)
                profile.RecentMatches.RemoveRange(MaxRecentMatches, profile.RecentMatches.Count - MaxRecentMatches);

            return new PvpMatchSettlement
            {
                PointsBefore = pointsBefore,
                PointsAfter = profile.RankPoints,
                PointsDelta = delta,
                RankBefore = rankBefore,
                RankAfter = rankAfter,
                Promoted = promoted,
                BaseMerit = baseMerit,
                PromotionMerit = promoMerit,
                TotalMeritEarned = baseMerit + promoMerit,
                WinStreakAfter = profile.CurrentWinStreak,
                HitRankCap = hitCap,
                RankCapValue = rankCap
            };
        }

        // 与 MetaProgressionEngine 一致的确定性 FNV-1a 64 位十六进制校验和
        public static string ComputeChecksum(string payload)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            if (!string.IsNullOrEmpty(payload))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                for (int i = 0; i < bytes.Length; i++)
                {
                    hash ^= bytes[i];
                    hash *= prime;
                }
            }
            return hash.ToString("X16");
        }
    }
}
