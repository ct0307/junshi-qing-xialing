using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 无尽演武 V1.3 Rev 2 唯一正式默认配置审计器（严禁传实验覆盖参数）。
class EndlessV13Round2Audit
{
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 20000000 };
    static GameDatabase Db;
    static string MapJson;

    static LevelDefinition CopyMap() { return Js.Deserialize<LevelDefinition>(MapJson); }

    sealed class RunResult
    {
        public int Seed, Mode, Wave, Kills, FifthHero, SwapCount, SwappedHero, SwapSeat;
        public string Strategy, LastHitType;
        public float Time, FullTime, PostFullTime;
        public bool ReachedFull;
        public int[] Active6 = new int[8];
        public int[] Trig = new int[8];
    }

    static bool IsArmorCard(int h, int k) { return (h == 0 && k == 5) || (h == 4 && k == 7) || (h == 8 && k == 7) || (h == 11 && k == 8); }
    static bool IsIceCard(int h, int k) { return (h == 10 && (k == 3 || k == 5 || k == 6 || k == 7)) || (h == 2 && k == 4); }
    static bool IsAoeCard(int h, int k) { return (h == 2 && k == 7) || (h == 3 && k == 3) || (h == 12 && k == 5) || (h == 14 && (k == 7 || k == 8)) || (h == 7 && k == 4); }
    static bool IsBossCard(int h, int k) { return (h == 6 && (k == 4 || k == 7)) || (h == 5 && (k == 4 || k == 7)) || (h == 9 && (k == 3 || k == 4)) || (h == 13 && k == 6) || (h == 0 && k == 8); }

    static int PickCardByTheme(EndlessDraft d, int wave)
    {
        var theme = EndlessThemes.ThemeForWave(Math.Max(1, wave));
        int best = -1, bestScore = -1;
        for (int i = 0; i < d.Offers.Count; i++)
        {
            int id = d.Offers[i];
            if (!d.IsLegal(id)) continue;
            int h = id / 9, k = id % 9;
            int score = 0;
            if (theme == EndlessThemeKind.Armor && IsArmorCard(h, k)) score += 10;
            else if (theme == EndlessThemeKind.Cavalry && IsIceCard(h, k)) score += 10;
            else if ((theme == EndlessThemeKind.Swarm || theme == EndlessThemeKind.Shield) && IsAoeCard(h, k)) score += 10;
            else if (theme == EndlessThemeKind.Strong && IsBossCard(h, k)) score += 10;
            if (d.HeroTotal(h) == d.WakeRank - 1) score += 3;
            if (score > bestScore) { bestScore = score; best = id; }
        }
        return best >= 0 ? best : d.Offers.FirstOrDefault(d.IsLegal);
    }

    static bool IsSeatSensitiveFront(int h)
    {
        // 典韦(7) / 张辽(6) / 孙策(11) 更依赖靠近古道的席位 0/1
        return h == 7 || h == 6;
    }

    static RunResult SimulateOne(int seed, int mode, string strategy, int maxSteps = 54000)
    {
        // 严格只用正式默认配置，禁止 SetV13ExperimentConfig 覆盖！
        var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, 7);
        var d = s.Endless;
        bool isMain = strategy == "main";
        bool preferA = mode == 0 || mode == 2 || mode == 5 || mode == 7;
        bool activeStudy = mode == 0 || mode == 1 || mode == 5 || mode == 6;
        bool hireFirst = !isMain || mode == 2 || mode == 3 || mode == 7 || mode == 8;
        int fifthHero = -1, swapCount = 0, swappedHero = -1, swapSeat = -1;
        float fullTime = -1f;
        int awCounter = 0;

        for (int step = 0; step < maxSteps && s.State != BattleState.Defeat; step++)
        {
            if (d.Pending >= 0)
            {
                int awChoice = 1;
                if (strategy == "B_mix") awChoice = (awCounter++ % 2 == 0) ? 1 : 2;
                else if (strategy == "A_theme") awChoice = (EndlessThemes.ThemeForWave(Math.Max(1, s.CurrentWave)) == EndlessThemeKind.Strong || EndlessThemes.ThemeForWave(Math.Max(1, s.CurrentWave)) == EndlessThemeKind.Armor) ? 2 : 1;
                else awChoice = preferA ? 1 : 2;
                s.EndlessAwaken(awChoice);
            }
            else if (d.Roster.Count == 0 && d.Opening.Count > 0)
            {
                s.HireEndlessOpening(d.Opening[0]);
                s.Start();
            }
            else if (d.Roster.Count < 5 && d.Funds >= d.Price && d.Opening.Count > 0 && (hireFirst || d.Offers.Count == 0 || d.Funds >= d.Price + d.StudyPrice))
            {
                int pick = d.Opening[0];
                int batch = d.Roster.Count;
                bool didSwap = false;
                if (strategy == "C_swap" && !d.SeatSwapUsed && batch >= 2)
                {
                    int targetPick = d.Opening.FirstOrDefault(IsSeatSensitiveFront);
                    if (d.Opening.Contains(7)) targetPick = 7;
                    else if (d.Opening.Contains(6)) targetPick = 6;
                    if (IsSeatSensitiveFront(targetPick) && !IsSeatSensitiveFront(d.HeroAtSeat(0)))
                    {
                        if (s.HireEndlessChoiceWithSwap(targetPick, batch, 0, d.RecruitSerial))
                        {
                            didSwap = true; swapCount++; swappedHero = targetPick; swapSeat = 0; pick = targetPick;
                        }
                    }
                    else if (batch == 4 && !d.SeatSwapUsed)
                    {
                        // 若未遇前排敏感将，仍主动把后排近战或第 5 席与席位 1 对调以评估换位策略
                        int swapTo = 1;
                        if (s.HireEndlessChoiceWithSwap(pick, batch, swapTo, d.RecruitSerial))
                        {
                            didSwap = true; swapCount++; swappedHero = pick; swapSeat = swapTo;
                        }
                    }
                }
                if (!didSwap) s.HireEndlessChoice(pick, batch);
                if (d.Roster.Count == 5) fifthHero = d.Roster[4];
            }
            else if (d.Offers.Count > 0 && d.Funds >= d.StudyPrice && (d.Roster.Count == 5 || activeStudy || strategy != "main"))
            {
                int cardId;
                if (strategy == "A_theme") cardId = PickCardByTheme(d, s.CurrentWave);
                else cardId = d.Offers.FirstOrDefault(d.IsLegal);
                if (cardId >= 0) s.EndlessBuy(cardId);
            }
            s.Tick(1f / 30f);
            s.DrainEvents();
            if (fullTime < 0f && s.EndlessAllMaxV13()) fullTime = s.Time;
        }

        var rr = new RunResult
        {
            Seed = seed, Mode = mode, Strategy = strategy, Wave = s.CurrentWave,
            Kills = s.DefeatedCount, Time = s.Time, FifthHero = fifthHero,
            ReachedFull = fullTime >= 0f, FullTime = fullTime >= 0f ? fullTime : s.Time,
            PostFullTime = fullTime >= 0f ? Math.Max(0f, s.Time - fullTime) : 0f,
            LastHitType = s.LastBreach != null ? s.LastBreach.EnemyName : "",
            SwapCount = swapCount, SwappedHero = swappedHero, SwapSeat = swapSeat
        };
        for (int g = 0; g < 8; g++)
        {
            rr.Active6[g] = s.SynergyActiveWaves[g] >= 6 ? 1 : 0;
            rr.Trig[g] = s.SynergyTriggeredTotal[g];
        }
        return rr;
    }

    static double Median(List<double> vals)
    {
        if (vals == null || vals.Count == 0) return 0;
        var sorted = vals.OrderBy(x => x).ToList();
        int n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) * 0.5;
    }

    static double Percentile(List<double> vals, double p)
    {
        if (vals == null || vals.Count == 0) return 0;
        var sorted = vals.OrderBy(x => x).ToList();
        int idx = (int)Math.Floor((sorted.Count - 1) * p);
        return sorted[Math.Max(0, Math.Min(sorted.Count - 1, idx))];
    }

    static void RunBatch(int seedStart, int seedEnd, string tag, string outDir, bool includeStrategies)
    {
        Directory.CreateDirectory(outDir);
        int[] modes = { 0, 1, 2, 3, 5, 6, 7, 8 }; // 8 modes: 4 A-pairs + 4 B-pairs -> wait: 240 main = 60 x 4 modes (0,1,2,3) or 480 = 60 x 8? Use all 8 (or 4 pairs of 5th seat)
        // 主样本：每种子跑 0,1,2,3（甲乙/先后 4 模式 -> 240 局）再配对对比；另加 5,6,7,8 做全覆盖联动统计
        var mainResults = new List<RunResult>();
        var allSb = new StringBuilder();
        allSb.AppendLine("batch,seed,strategy,mode,wave,time,reachedFull,fullTime,postFullTime,kills,fifthHero,lastHit,swapCount,swappedHero,swapSeat");

        for (int seed = seedStart; seed <= seedEnd; seed++)
        {
            foreach (int m in modes)
            {
                var r = SimulateOne(seed, m, "main");
                mainResults.Add(r);
                allSb.AppendLine(string.Join(",", tag, r.Seed, r.Strategy, r.Mode, r.Wave, r.Time.ToString("F1", CultureInfo.InvariantCulture),
                    r.ReachedFull ? 1 : 0, r.FullTime.ToString("F1", CultureInfo.InvariantCulture), r.PostFullTime.ToString("F1", CultureInfo.InvariantCulture),
                    r.Kills, r.FifthHero, r.LastHitType, r.SwapCount, r.SwappedHero, r.SwapSeat));
            }
        }

        // 计算配对波差（以同 seed 同 study/hire 配置下的不同 5th seat，这里对比 A/B 配对：0 vs 5, 1 vs 6, 2 vs 7, 3 vs 8）
        // 同时按蓝图计算：甲路 0/1/2/3 与乙路 5/6/7/8 波次与时长统计
        var aSpreads = new List<double>();
        var bSpreads = new List<double>();
        int ge12 = 0;
        var bySeed = mainResults.GroupBy(r => r.Seed);
        foreach (var grp in bySeed)
        {
            var aWaves = grp.Where(x => x.Mode == 0 || x.Mode == 1 || x.Mode == 2 || x.Mode == 3).Select(x => x.Wave).ToList();
            var bWaves = grp.Where(x => x.Mode == 5 || x.Mode == 6 || x.Mode == 7 || x.Mode == 8).Select(x => x.Wave).ToList();
            // 甲路第五席波差 (pair 0-2, 1-3 -> study vs hire)
            var a02 = grp.First(x => x.Mode == 0).Wave; var a2 = grp.First(x => x.Mode == 2).Wave;
            var a1 = grp.First(x => x.Mode == 1).Wave; var a3 = grp.First(x => x.Mode == 3).Wave;
            int sa1 = Math.Abs(a02 - a2), sa2 = Math.Abs(a1 - a3);
            aSpreads.Add(sa1); aSpreads.Add(sa2);
            if (sa1 >= 12) ge12++; if (sa2 >= 12) ge12++;
            int b0 = grp.First(x => x.Mode == 5).Wave, b2 = grp.First(x => x.Mode == 7).Wave;
            int b1 = grp.First(x => x.Mode == 6).Wave, b3 = grp.First(x => x.Mode == 8).Wave;
            int sb1 = Math.Abs(b0 - b2), sb2 = Math.Abs(b1 - b3);
            bSpreads.Add(sb1); bSpreads.Add(sb2);
        }

        var waves = mainResults.Select(r => (double)r.Wave).ToList();
        var times = mainResults.Select(r => (double)r.Time).ToList();
        var postFulls = mainResults.Where(r => r.ReachedFull).Select(r => (double)r.PostFullTime).ToList();
        double fullRate = mainResults.Count(r => r.ReachedFull) * 100.0 / Math.Max(1, mainResults.Count);
        double eliteLastRate = mainResults.Count(r => r.LastHitType == "重甲精锐") * 100.0 / Math.Max(1, mainResults.Count);

        var sumSb = new StringBuilder();
        sumSb.AppendLine(string.Format("=== Audit Batch [{0}] seeds={1}..{2} (n={3}) ===", tag, seedStart, seedEnd, mainResults.Count));
        sumSb.AppendLine(string.Format("A-route spread median={0:F1} (target 3..7)", Median(aSpreads)));
        sumSb.AppendLine(string.Format("B-route spread median={0:F1} (target 3..6)", Median(bSpreads)));
        sumSb.AppendLine(string.Format("A-route spread>=12: {0}/{1} (target <=32/120)", ge12, aSpreads.Count));
        sumSb.AppendLine(string.Format("Wave median={0:F1} (target 47..55)", Median(waves)));
        sumSb.AppendLine(string.Format("Time median={0:F1}s, p90={1:F1}s (target <=830s)", Median(times), Percentile(times, 0.90)));
        sumSb.AppendLine(string.Format("Natural full-rank rate={0:F1}% (target 45..65%)", fullRate));
        sumSb.AppendLine(string.Format("Post-full duration median={0:F1}s (target <=270s)", Median(postFulls)));
        sumSb.AppendLine(string.Format("Elite last-hit share={0:F1}% (target 45..60%)", eliteLastRate));

        sumSb.AppendLine("--- Synergies (ActiveWaves>=6) ---");
        for (int g = 0; g < 8; g++)
        {
            int act = mainResults.Count(r => r.Active6[g] == 1);
            int tr = mainResults.Count(r => r.Active6[g] == 1 && r.Trig[g] > 0);
            double rate = act > 0 ? tr * 100.0 / act : -1;
            sumSb.AppendLine(string.Format("  G{0} {1}: {2}/{3} ({4:F1}%)", g, EndlessSynergies.Get(g).Name, tr, act, rate));
        }

        if (includeStrategies)
        {
            sumSb.AppendLine("--- Independent Strategies (3 x 60 runs) ---");
            foreach (string st in new[] { "A_theme", "B_mix", "C_swap" })
            {
                var stRes = new List<RunResult>();
                for (int seed = seedStart; seed <= seedEnd; seed++)
                {
                    var r = SimulateOne(seed, 0, st);
                    stRes.Add(r);
                    allSb.AppendLine(string.Join(",", tag, r.Seed, r.Strategy, r.Mode, r.Wave, r.Time.ToString("F1", CultureInfo.InvariantCulture),
                        r.ReachedFull ? 1 : 0, r.FullTime.ToString("F1", CultureInfo.InvariantCulture), r.PostFullTime.ToString("F1", CultureInfo.InvariantCulture),
                        r.Kills, r.FifthHero, r.LastHitType, r.SwapCount, r.SwappedHero, r.SwapSeat));
                }
                sumSb.AppendLine(string.Format("  {0}: waveMed={1:F1}, timeMed={2:F1}s, full={3:F1}%, swaps={4}",
                    st, Median(stRes.Select(x => (double)x.Wave).ToList()),
                    Median(stRes.Select(x => (double)x.Time).ToList()),
                    stRes.Count(x => x.ReachedFull) * 100.0 / Math.Max(1, stRes.Count),
                    stRes.Sum(x => x.SwapCount)));
            }
        }

        // 输出每将平均表现（用于 Batch 4 校准）
        sumSb.AppendLine("--- Per-Hero Summary (by 5th seat) ---");
        for (int h = 0; h < 15; h++)
        {
            var hs = mainResults.Where(r => r.FifthHero == h).ToList();
            if (hs.Count == 0) continue;
            sumSb.AppendLine(string.Format("  H{0:00} {1}: n={2} waveMed={3:F1} timeMed={4:F1}s",
                h, EndlessRoster.Get(h).Name, hs.Count,
                Median(hs.Select(x => (double)x.Wave).ToList()),
                Median(hs.Select(x => (double)x.Time).ToList())));
        }

        File.WriteAllText(Path.Combine(outDir, "audit-" + tag + ".csv"), allSb.ToString(), new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(outDir, "summary-" + tag + ".txt"), sumSb.ToString(), new UTF8Encoding(true));
        Console.WriteLine(sumSb.ToString());
    }

    static void Main(string[] args)
    {
        Db = Js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        MapJson = Js.Serialize(Db.FindLevel("huangjin"));
        string outDir = ".planning/endless-v13-round2-20261221/audit";
        int s = args.Length > 0 ? int.Parse(args[0]) : 1;
        int e = args.Length > 1 ? int.Parse(args[1]) : 60;
        string tag = args.Length > 2 ? args[2] : (s + "-" + e);
        bool inc = args.Length <= 3 || args[3] != "0";
        RunBatch(s, e, tag, outDir, inc);
    }
}
