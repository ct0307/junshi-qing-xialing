using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class PvpCampaignBalanceSim
{
    private sealed class DrillCodec : IPvpJsonCodec
    {
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer();
        public string Serialize<T>(T value) { return serializer.Serialize(value); }
        public T Deserialize<T>(string value) { return serializer.Deserialize<T>(value); }
    }

    private static int Main(string[] args)
    {
        string rootDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
        var ser = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        GameDatabase db = ser.Deserialize<GameDatabase>(
            File.ReadAllText(Path.Combine(rootDir, "UnityGame/Assets/Resources/Game/database-meta.json"), Encoding.UTF8));
        PvpCampaignCatalog catalog = ser.Deserialize<PvpCampaignCatalog>(
            File.ReadAllText(Path.Combine(rootDir, "UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json"), Encoding.UTF8));

        string[] mapIds = { "pvp_bowang", "pvp_chibi", "pvp_dingjun" };
        bool drill = args.Length > 1 && args[1] == "--bowang-drill";
        if (drill)
        {
            catalog = PvpBowangDrill.CreateCatalog(catalog, new DrillCodec());
            mapIds = new[] { "pvp_bowang" };
        }
        string[][] rosters =
        {
            new[] { "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo" },
            new[] { "zhou_yu", "lu_xun", "lv_meng", "sun_ce", "taishi_ci", "lu_su" },
            new[] { "cao_cao", "zhang_liao", "xu_chu", "sima_yi", "guo_jia", "zhang_he" },
            new[] { "lv_bu", "diao_chan", "jia_xu", "gao_shun", "huang_zhong", "liu_bei" }
        };
        string[] strats = { "camp_fire_chain", "camp_eight_mist", "camp_forced_rally" };

        int matchesPerMap = drill ? 40 : 20;
        int totalWestWins = 0;
        int totalEastWins = 0;
        int totalMatches = 0;
        var failures = new List<string>();

        for (int m = 0; m < mapIds.Length; m++)
        {
            string mapId = mapIds[m];
            int westWins = 0;
            int eastWins = 0;
            int draws = 0;
            float totalDur = 0f;
            int totalDuelWins = 0;
            int totalSupplyCuts = 0;
            int totalAmbushEvents = 0;
            int totalConvoysRaided = 0;
            int totalStratagems = 0;
            int totalRouts = 0;
            int campWins = 0;
            int momWins = 0;
            int timeWins = 0;

            int triggeredGames = 0;
            int spotted = 0;
            var talentCounts = new SortedDictionary<string, int>();
            for (int index = 0; index < matchesPerMap; index++)
            {
                int g = drill ? index / 2 : index;
                bool swap = drill && index % 2 != 0;
                // 偶数局同镜像阵容测纯地形对称；奇数局交叉换阵且轮换东西边，消除单边阵容红利（如赤壁吴火）。
                string[] wRoster = rosters[g % rosters.Length];
                string[] eRoster = (g % 2 == 0) ? rosters[g % rosters.Length] : rosters[(g + 1) % rosters.Length];
                string wStrat = strats[g % strats.Length];
                string eStrat = (g % 2 == 0) ? strats[g % strats.Length] : strats[(g + 1) % strats.Length];
                if (g % 4 == 3)
                {
                    string[] tmpR = wRoster; wRoster = eRoster; eRoster = tmpR;
                    string tmpS = wStrat; wStrat = eStrat; eStrat = tmpS;
                }
                // 同一场地种子对调阵容、军策和双方 AI 种子，保留正式三图的原始样本与门槛。
                if (swap)
                {
                    string[] tmpR = wRoster; wRoster = eRoster; eRoster = tmpR;
                    string tmpS = wStrat; wStrat = eStrat; eStrat = tmpS;
                }
                PvpAiTier tierA = (g % 3 == 0) ? PvpAiTier.Standard : PvpAiTier.Master;
                PvpAiTier tierB = tierA;

                var session = new PvpCampaignSession(db, catalog, mapId, wRoster, eRoster, wStrat, eStrat, (uint)(1000 + m * 100 + g));
                var westBot = new PvpCampaignBot(catalog, CampaignSide.West, tierA, (uint)((swap ? 2001 : 2000) + m * 100 + g * 2));
                var eastBot = new PvpCampaignBot(catalog, CampaignSide.East, tierB, (uint)((swap ? 2000 : 2001) + m * 100 + g * 2));

                for (int step = 0; step < 3000 && session.Phase != CampaignPhase.MatchResult; step++)
                {
                    CampaignSnapshot ws = session.BuildSnapshot(CampaignSide.West, false, step);
                    List<CampaignCommand> wCmds = westBot.Decide(ws);
                    for (int i = 0; i < wCmds.Count; i++) session.Execute(wCmds[i]);

                    CampaignSnapshot es = session.BuildSnapshot(CampaignSide.East, false, step);
                    List<CampaignCommand> eCmds = eastBot.Decide(es);
                    for (int i = 0; i < eCmds.Count; i++) session.Execute(eCmds[i]);

                    session.Tick(0.3f);
                }

                CampaignMatchResult res = session.Result;
                if (res == null)
                {
                    failures.Add(mapId + " 第 " + g + " 局未正常收束");
                    continue;
                }
                foreach (var unit in session.InternalState.Squads)
                {
                    if (unit.DrillTalent == null) continue;
                    if (!drill) failures.Add("正式对局不应启用绝活");
                    int n;
                    talentCounts.TryGetValue(unit.Profile.Name, out n);
                    talentCounts[unit.Profile.Name] = n + unit.DrillTalent.Count;
                }
                totalMatches++;
                totalDur += res.DurationSeconds;
                if (res.Winner == PvpMatchWinner.Host) { westWins++; totalWestWins++; }
                else if (res.Winner == PvpMatchWinner.Client) { eastWins++; totalEastWins++; }
                else draws++;

                if (res.Reason != null && res.Reason.Contains("攻破")) campWins++;
                else if (res.Reason != null && res.Reason.Contains("溃散")) momWins++;
                else timeWins++;

                totalDuelWins += res.WestStats.DuelWins + res.EastStats.DuelWins;
                totalSupplyCuts += res.WestStats.SupplyCutsCaused + res.EastStats.SupplyCutsCaused;
                int reveals = res.WestStats.ScoutsSpottedAmbushes + res.EastStats.ScoutsSpottedAmbushes;
                spotted += reveals;
                if (reveals + res.WestStats.AmbushTriggers + res.EastStats.AmbushTriggers > 0) triggeredGames++;
                totalAmbushEvents += res.WestStats.AmbushTriggers + res.EastStats.AmbushTriggers
                                   + res.WestStats.ScoutsSpottedAmbushes + res.EastStats.ScoutsSpottedAmbushes;
                totalConvoysRaided += res.WestStats.ConvoysRaided + res.EastStats.ConvoysRaided;
                totalStratagems += res.WestStats.StratagemsCast + res.EastStats.StratagemsCast;
                totalRouts += res.WestStats.SquadRoutsCaused + res.EastStats.SquadRoutsCaused;
            }

            if (drill)
            {
                Console.Write("绝活触发");
                foreach (var item in talentCounts) Console.Write(" {0}={1}", item.Key, item.Value);
                Console.WriteLine();
                if (talentCounts.Count != 12 || talentCounts.ContainsValue(0)) failures.Add("未覆盖十二将绝活触发");
            }
            if (drill) Console.WriteLine("博望换边演练 · 有伏击或探伏 {0}/{1} 局，伏击 {2}，照破 {3}", triggeredGames, matchesPerMap, totalAmbushEvents - spotted, spotted);
            float avgDur = totalDur / matchesPerMap;
            float avgStrats = (float)totalStratagems / matchesPerMap;
            Console.WriteLine(string.Format(
                "[{0}] 胜负 W={1} E={2} D={3} (营{4}/心{5}/时{6}) | 均时长={7:F1}s | 斗将胜={8} 击溃={9} 断粮={10} 伏/探={11} 劫粮={12} 绝计均值={13:F2}/局",
                mapId, westWins, eastWins, draws, campWins, momWins, timeWins, avgDur, totalDuelWins, totalRouts, totalSupplyCuts, totalAmbushEvents, totalConvoysRaided, avgStrats));

            if (drill)
            {
                if (avgDur < 360f || avgDur > 480f) failures.Add("演练均时长超出 6 至 8 分钟");
                if (campWins * 100 < matchesPerMap * 35 || campWins * 100 > matchesPerMap * 50)
                    failures.Add("演练攻营比例超出 35% 至 50%");
                if (spotted == 0 || triggeredGames < matchesPerMap * .8f) failures.Add("探伏或伏击样本不足");
            }
            else if (avgDur < 420f || avgDur > 710f)
                failures.Add(string.Format("{0} 均时长偏离 [420,710]s: {1:F1}s", mapId, avgDur));
            if (westWins * 10 < matchesPerMap * 3 || westWins * 10 > matchesPerMap * 7 ||
                eastWins * 10 < matchesPerMap * 3 || eastWins * 10 > matchesPerMap * 7)
                failures.Add(string.Format("{0} 阵营胜率失衡 W={1} E={2} D={3}", mapId, westWins, eastWins, draws));
            if (totalDuelWins < 15)
                failures.Add(string.Format("{0} 斗将胜利样本不足: {1} (<15)", mapId, totalDuelWins));
            if (totalSupplyCuts < 10)
                failures.Add(string.Format("{0} 断粮触发样本不足: {1} (<10)", mapId, totalSupplyCuts));
            if (totalAmbushEvents < 12)
                failures.Add(string.Format("{0} 伏兵/探伏样本不足: {1} (<12)", mapId, totalAmbushEvents));
            if (avgStrats < 2.5f || avgStrats > 6.0f)
                failures.Add(string.Format("{0} 绝计释放均值偏离 [2.5,6.0]: {1:F2}", mapId, avgStrats));
        }

        float winDiff = totalMatches > 0 ? Math.Abs(totalWestWins - totalEastWins) / (float)totalMatches : 1f;
        Console.WriteLine(string.Format("[汇总 {3} 局] W={0} E={1} 胜率差={2:P1}", totalWestWins, totalEastWins, winDiff, totalMatches));
        if (winDiff > 0.12f)
            failures.Add(string.Format("总样本东西胜率差过大: {0:P1} (>12%)", winDiff));

        if (failures.Count > 0)
        {
            Console.WriteLine("BALANCE SIM FAILED:");
            for (int i = 0; i < failures.Count; i++) Console.WriteLine("  - " + failures[i]);
            return 1;
        }
        Console.WriteLine(drill ? "BOWANG DRILL SIM PASS (paired runs)" : "BALANCE SIM PASS (ALL 3 MAPS HEALTHY)");
        return 0;
    }
}
