using System;

namespace YanyiSandpan.Domain
{
    [Serializable]
    public sealed class EndlessCommand
    {
        public int Type, Arg;
        public float Time;
    }

    // 安全断点：仅保存到清波后的下一波起点；局内后续交易在冷启时按此断点回退。
    [Serializable]
    public sealed class EndlessCheckpoint
    {
        public int Version = 1, Seed, PoolSize, Wave, Castle, Funds, Kills, Serial;
        public int DraftRules;
        // 规则 6 的战斗与牌池修订号：0 表示未标记旧档，2 表示 RC2，3 表示 RC3；规则 1～5 保持 0；规则 7 固定正整数修订。
        public int CombatRevision;
        // 规则 7 (V1.3) 配置版本与物理席位映射；旧档缺省为 null/false/0。
        public string ConfigVersion;
        public int[] SeatOrder;
        public bool SeatSwapUsed;
        public int RecruitSerial;
        // 临阵调度：旧档缺省全 0（无调度）。窗口、席位、偏好、到期波次与已跳过窗口同时入断点，
        // 保证续守不重复付款、不丢有效选择、不重开已跳过的机会。
        // DispatchSeat 用 seat+1 编码，0 表示无调度；其余 0 值与旧档缺省一致。
        public int DispatchWindow, DispatchSeat, DispatchPref, DispatchUntilWave, DispatchSkipped;
        public float Time;
        public bool Ended;
        public int[] Roster, Offers;
        public EndlessCommand[] Commands;
        // 规则 8 (V2) 经济与保底状态校验字段；旧档缺省为 0。
        public int V2ShopTier, V2FreeRefreshes, V2FocusHero, V2LockedSlot, V2PityGold, V2PityRed, V2TotalBuys, V2MythicCycleMask;
        public int[] Rc7State;
    }

    [Serializable]
    public sealed class EndlessRecords
    {
        public int Version = 1, BestWave, BestKills, Runs, LastWave, LastKills, LastRunId;
        public float BestTime, LastTime;
        public bool HasRun;
        // V1.3 分版本最佳与主题挑战印记；旧档缺省为 null，界面按“旧版最佳”显示。
        public EndlessVersionBest[] VersionBests;
        public EndlessChallengeBadge[] Badges;

        // 城破只结算一次：同一局 ID 重复上报不改变任何纪录。
        public bool Apply(int runId, int wave, float time, int kills)
        {
            if (HasRun && LastRunId == runId) return false;
            Runs++;
            LastRunId = runId; LastWave = wave; LastTime = time; LastKills = kills; HasRun = true;
            if (wave > BestWave) BestWave = wave;
            if (time > BestTime) BestTime = time;
            if (kills > BestKills) BestKills = kills;
            return true;
        }

        public bool ApplyVersioned(int runId, int rulesVersion, int combatRevision, int wave, float time, int kills,
            EndlessChallengeTracker tracker, int[] roster, int[] awaken)
        {
            if (!Apply(runId, wave, time, kills)) return false;
            var list = VersionBests != null ? new System.Collections.Generic.List<EndlessVersionBest>(VersionBests) : new System.Collections.Generic.List<EndlessVersionBest>();
            EndlessVersionBest vb = null;
            for (int i = 0; i < list.Count; i++)
                if (list[i].RulesVersion == rulesVersion && list[i].CombatRevision == combatRevision) { vb = list[i]; break; }
            if (vb == null) { vb = new EndlessVersionBest { RulesVersion = rulesVersion, CombatRevision = combatRevision }; list.Add(vb); }
            vb.Runs++;
            if (wave > vb.BestWave) vb.BestWave = wave;
            if (time > vb.BestTime) vb.BestTime = time;
            if (kills > vb.BestKills) vb.BestKills = kills;
            VersionBests = list.ToArray();

            if (tracker != null && tracker.History.Count > 0)
            {
                var badges = Badges != null ? new System.Collections.Generic.List<EndlessChallengeBadge>(Badges) : new System.Collections.Generic.List<EndlessChallengeBadge>();
                for (int i = 0; i < tracker.History.Count; i++)
                {
                    var seg = tracker.History[i];
                    if (!seg.Completed || !seg.Passed) continue;
                    EndlessChallengeBadge found = null;
                    for (int j = 0; j < badges.Count; j++)
                        if (badges[j].RulesVersion == rulesVersion && badges[j].ThemeId == seg.ThemeId) { found = badges[j]; break; }
                    if (found == null)
                    {
                        badges.Add(new EndlessChallengeBadge
                        {
                            RulesVersion = rulesVersion, ThemeId = seg.ThemeId,
                            FirstWave = seg.EndWave, BestWave = seg.EndWave,
                            Roster = roster != null ? (int[])roster.Clone() : new int[0],
                            Awaken = awaken != null ? (int[])awaken.Clone() : new int[0]
                        });
                    }
                    else if (seg.EndWave > found.BestWave) found.BestWave = seg.EndWave;
                }
                Badges = badges.ToArray();
            }
            return true;
        }

        public EndlessVersionBest GetVersionBest(int rulesVersion, int combatRevision)
        {
            if (VersionBests == null) return null;
            for (int i = 0; i < VersionBests.Length; i++)
                if (VersionBests[i].RulesVersion == rulesVersion && VersionBests[i].CombatRevision == combatRevision)
                    return VersionBests[i];
            return null;
        }
    }
}
