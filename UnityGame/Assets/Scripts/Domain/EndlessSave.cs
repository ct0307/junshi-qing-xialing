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
        // 临阵调度：旧档缺省全 0（无调度）。窗口、席位、偏好、到期波次与已跳过窗口同时入断点，
        // 保证续守不重复付款、不丢有效选择、不重开已跳过的机会。
        // DispatchSeat 用 seat+1 编码，0 表示无调度；其余 0 值与旧档缺省一致。
        public int DispatchWindow, DispatchSeat, DispatchPref, DispatchUntilWave, DispatchSkipped;
        public float Time;
        public bool Ended;
        public int[] Roster, Offers;
        public EndlessCommand[] Commands;
    }

    [Serializable]
    public sealed class EndlessRecords
    {
        public int Version = 1, BestWave, BestKills, Runs, LastWave, LastKills, LastRunId;
        public float BestTime, LastTime;
        public bool HasRun;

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
    }
}
