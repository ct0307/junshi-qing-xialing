using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 无尽演武下一阶段优化方案：统一对照与诊断模拟工具。
// 支持模式：
//   diag    - 第 26 波末断点锁定、3 次复跑一致性验证、第 27 波急跌根因对照（原局 / 关闭高顺护卫 / 末批延后 0.4s 与 0.8s）
//   rescue  - 至少 30 个危局起点 + 10 个稳局起点：不干预 / 提前箭雨 / 临门固守 三路同断点对照
//   routes  - 关羽/黄忠/周瑜三将六路 × 2 套不含主将固定队友 × 调试 15 + 留出 15 种子 = 360 局
//   rhythm  - 整局令值（开局 40 / 上限 100 / 清波 +20 / 耗 60 / 每波 1 次）与背水差额诊断
//   full    - 六策略 × 种子 1-60（主批）+ 101-160（留出批）基线(rev12) vs 候选(rev13) 各 720 局配对对照（随机买牌独立种子）
internal static class EndlessNextAudit
{
    private static readonly string[] Strategies = { "NoRefresh", "SmartReroll", "FocusCarry", "MixRandom", "FixedCaptain", "Balanced" };
    private static readonly int[] AnchorA = { 0, 2, 5, 10 }, AnchorB = { 1, 6, 7, 12 };
    private static readonly int[] AltTeamFor0 = { 1, 6, 7, 12 }, AltTeam2For0 = { 3, 4, 10, 14 };
    private static readonly int[] AltTeamFor2 = { 0, 6, 7, 12 }, AltTeam2For2 = { 1, 3, 5, 14 };
    private static readonly int[] AltTeamFor5 = { 0, 6, 7, 12 }, AltTeam2For5 = { 1, 2, 3, 10 };
    private static GameDatabase database;
    private static string mapJson;

    private static LevelDefinition MapCopy()
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return json.Deserialize<LevelDefinition>(mapJson);
    }

    private static string Quote(string s) { return string.IsNullOrEmpty(s) ? "" : "\"" + s.Replace("\"", "\"\"") + "\""; }
    private static string Csv(params object[] xs)
    {
        return string.Join(",", xs.Select(x => x is string ? Quote((string)x) : Convert.ToString(x, CultureInfo.InvariantCulture)).ToArray());
    }
    private static bool IsBossKiller(int hero) { return EndlessV2Defs.HeroSpecialty[hero] == V2HeroSpecialty.BossKiller; }
    private static void PutInOpening(EndlessDraft d, int hero) { if (!d.Opening.Contains(hero)) d.Opening[d.Opening.Count - 1] = hero; }
    private static int[] GetRoster(int hero, out int team)
    {
        team = Array.IndexOf(AnchorA, hero) < 0 ? 0 : 1;
        return new[] { hero }.Concat(team == 0 ? AnchorA : AnchorB).ToArray();
    }

    private static int ScoreOffer(V2Offer offer)
    {
        if (offer == null) return -1;
        if (offer.Quality == EndlessV2Quality.Mythic) return 36;
        if (offer.Quality == EndlessV2Quality.Precious) return 22;
        int score = offer.IsBasicSkill ? 8 : (int)offer.Quality * 3;
        var af = offer.IsBasicSkill ? null : EndlessV2Defs.FindAffix(offer.AffixId);
        if (af != null && (af.Kind == EndlessV2StatKind.BossEliteDamagePct || af.Kind == EndlessV2StatKind.ArmorPenAndBossPct)) score += 5;
        return score;
    }

    private static bool BudgetedRefresh(int paid, int free, int score, int funds, int price, bool awakened, int threshold)
    {
        if (free > 0 && score < 20) return true;
        return paid == 0 && score < threshold && awakened && funds >= price + 20;
    }

    private sealed class PolicyState
    {
        public int FirstTwelve, Purchases, Refreshes, Paid, Free, FirstWake, FullWake;
        public EndlessRng PolicyRng;
    }

    private static void StepPolicy(BattleSession s, string strat, int captain, int route, int[] fixedRoster, int seed, PolicyState ps,
        bool enableFocus = true, bool enableFreeReroll = true, bool enablePaidReroll = true)
    {
        var d = s.Endless;
        if (d.Pending >= 0)
        {
            int r = strat == "MixRandom" ? 1 + ps.PolicyRng.Next(2) :
                d.Pending == captain && route > 0 ? route : 1 + seed % 2;
            s.EndlessAwaken(r);
            if (ps.FirstWake == 0) ps.FirstWake = Math.Max(1, s.CurrentWave);
            if (ps.FullWake == 0 && d.Roster.Count == 5 && d.Roster.TrueForAll(h => d.Awaken[h] > 0)) ps.FullWake = s.CurrentWave;
            return;
        }
        if (s.Rc7DecisionWave > 0)
        {
            int wave = s.Rc7DecisionWave, opt = 1, a = -1, b = -1;
            var awakened = d.Roster.FindAll(h => d.Awaken[h] > 0);
            if (wave == 18)
            {
                opt = captain >= 0 || seed % 2 == 0 ? 1 : 2;
                if (opt == 1) a = awakened.Contains(captain) ? captain : awakened.Count > 0 ? awakened[0] : -1;
                else
                {
                    var elig = d.Roster.FindAll(s.Rc7CanTeach);
                    if (elig.Count > 0) a = elig[0];
                    if (elig.Count > 1) b = elig[1];
                }
            }
            else if (wave == 42)
            {
                if (awakened.Count == 0) opt = 3;
                else if (seed % 2 == 0 || d.Roster.Count < 3) { opt = 1; a = awakened.Contains(captain) ? captain : awakened[0]; }
                else opt = 2;
            }
            else opt = wave > 42 && seed % 2 == 0 ? 0 : 1 + seed % 3;
            s.ChooseRc7Upgrade(opt, a, b);
            return;
        }
        if (s.Rc7PendingDeepStudy && d.Roster.Exists(h => d.Awaken[h] > 0))
        {
            s.ChooseRc7Upgrade(1, d.Roster.Find(h => d.Awaken[h] > 0));
            return;
        }
        if (s.Rc7TeachingCount > 0 && d.Roster.Exists(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)))
        {
            int rec = d.Roster.Where(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)).OrderByDescending(h => d.V2.Heroes[h].BasicCount).First();
            s.ClaimRc7Teaching(rec);
            return;
        }
        if (d.Roster.Count < 5 && d.Opening.Count > 0 && d.Funds >= d.Price && (d.Roster.Count == 1 || d.V2.TotalBuys >= d.Roster.Count))
        {
            int pick = d.Opening[0];
            if (fixedRoster != null) { pick = fixedRoster[d.Roster.Count]; PutInOpening(d, pick); }
            else if (strat == "SmartReroll" && !d.Roster.Exists(IsBossKiller) && d.Opening.Exists(IsBossKiller))
                pick = d.Opening.Find(IsBossKiller);
            s.HireEndlessChoice(pick, d.Roster.Count);
            return;
        }
        if (d.V2.OfferCount <= 0 || d.Funds < d.V2.StudyPrice) return;
        int carry = captain;
        if (strat == "FocusCarry") carry = d.Roster.Exists(IsBossKiller) ? d.Roster.Find(IsBossKiller) : d.Roster[0];
        if (s.Rc7CaptainHero < 0 && (captain >= 0 || (strat == "FocusCarry" && (IsBossKiller(carry) || d.Roster.Count == 5))))
            s.SetRc7Captain(carry);
        bool awaken = d.Roster.Exists(h => d.Awaken[h] > 0);
        if (enableFocus)
        {
            int want = carry;
            if (strat == "Balanced" || strat == "SmartReroll" || (strat == "FixedCaptain" && ps.Purchases >= 12))
                want = d.Roster.Exists(h => d.Awaken[h] == 0) ? d.Roster.Find(h => d.Awaken[h] == 0) :
                    d.Roster.Exists(IsBossKiller) ? d.Roster.Find(IsBossKiller) : d.Roster[0];
            if (want >= 0 && want != d.V2.FocusHero) s.SetEndlessV2FocusHero(want);
        }
        bool qualityPolicy = strat == "SmartReroll" || strat == "FixedCaptain" || strat == "Balanced";
        int slotPick = 0, bestScore = -1;
        if (qualityPolicy)
        {
            bool focusQuota = strat == "FixedCaptain" && ps.Purchases < 12 && ps.FirstTwelve < 7;
            for (int i = 0; i < d.V2.Offers.Length; i++)
            {
                V2Offer offer = d.V2.Offers[i];
                if (offer == null) continue;
                int os = ScoreOffer(offer);
                bool prio = focusQuota ? offer.HeroId == captain : strat == "Balanced" && ps.Purchases < 12 && d.Awaken[offer.HeroId] == 0;
                if (prio) os += 100;
                if (os > bestScore) { bestScore = os; slotPick = i; }
            }
            bool outsideQuota = focusQuota && (d.V2.Offers[slotPick] == null || d.V2.Offers[slotPick].HeroId != captain);
            int baseScore = bestScore % 100;
            int nextCost = d.V2.NextRefreshCost;
            bool allowR = nextCost == 0 ? enableFreeReroll : enablePaidReroll;
            bool canR = allowR && BudgetedRefresh(d.V2.PaidRefreshIndex, d.V2.TotalFreeRefreshes, outsideQuota ? 0 : baseScore,
                d.Funds, d.V2.StudyPrice, awaken, 18);
            if (strat == "FixedCaptain" || strat == "Balanced")
                canR = canR && (nextCost == 0 ? ps.Free < 1 + ps.Purchases / 4 : ps.Paid + nextCost <= 20 * (ps.Purchases / 8));
            if (strat == "SmartReroll" && awaken && d.V2.PaidRefreshIndex == 1 && baseScore <= 6 && d.Funds >= d.V2.StudyPrice + 40 && enablePaidReroll)
                canR = true;
            if (canR && s.RefreshEndlessV2Offers())
            {
                if (nextCost == 0) ps.Free++; else ps.Paid += nextCost;
                ps.Refreshes++;
                return;
            }
        }
        else if (strat == "MixRandom") { slotPick = ps.PolicyRng.Next(3); if (d.V2.Offers[slotPick] == null) slotPick = 0; }
        else if (strat == "FocusCarry")
        {
            int sl = Array.FindIndex(d.V2.Offers, x => x != null && x.HeroId == carry);
            if (sl >= 0) slotPick = sl;
        }
        else
        {
            int sl = Array.FindIndex(d.V2.Offers, x => x != null && x.IsBasicSkill);
            if (sl >= 0) slotPick = sl;
        }
        V2Offer bought = d.V2.Offers[slotPick];
        if (s.BuyEndlessV2Offer(slotPick))
        {
            if (ps.Purchases < 12 && bought != null && bought.HeroId == captain) ps.FirstTwelve++;
            ps.Purchases++;
        }
    }

    private static BattleSession BuildToWaveEnd(int seed, string strat, int rev, int targetWave, bool enableDiag,
        out PolicyState ps, out int[] fixedRoster, out int captain)
    {
        captain = -1; fixedRoster = null;
        if (strat == "FixedCaptain" || strat == "Balanced")
        {
            int team;
            int cap = (seed - 1) % EndlessRoster.MaxPool;
            fixedRoster = GetRoster(cap, out team);
            if (strat == "FixedCaptain") captain = cap;
        }
        var s = rev >= EndlessDraft.V2CombatRevisionRc11 ? BattleSession.CreateDiexiaRc11(database, MapCopy(), seed) : BattleSession.CreateDiexia(database, MapCopy(), seed);
        if (enableDiag && s.IsV2Rc11) s.EnableWaveDiagnostics = true;
        ps = new PolicyState { PolicyRng = new EndlessRng(unchecked((uint)(seed * 2654435761u + 98765u))) };
        s.Start();
        int first = fixedRoster == null ? s.Endless.Opening[0] : fixedRoster[0];
        PutInOpening(s.Endless, first);
        s.HireEndlessOpening(first);
        for (int tick = 0; tick < 38 * 60 * 30 && s.State == BattleState.Running; tick++)
        {
            StepPolicy(s, strat, captain, 0, fixedRoster, seed, ps);
            s.Tick(1f / 30f);
            s.DrainEvents();
            if (targetWave > 0 && s.LastCheckpoint != null && s.LastCheckpoint.Wave >= targetWave) return s;
        }
        return s;
    }

    private static void RunDiag(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var lines = new List<string> { "variant,repeat,wave26Castle,wave26Funds,wave26Leaks,finalWave,cleared,castle,lastStand,leaks,deathEnemy" };
        var batchLines = new List<string> { "variant,groupIndex,enemyId,delay,spawned,first75At,reached75,guardedAt75,leaked" };

        // 3 次复跑一致性检查（种子 1 NoRefresh 修订 12 与修订 13）
        string refSig = null;
        for (int r = 1; r <= 3; r++)
        {
            PolicyState ps; int[] roster; int cap;
            var s = BuildToWaveEnd(1, "NoRefresh", 12, 26, false, out ps, out roster, out cap);
            string sig = s.CastleHealth + "|" + s.Endless.Funds + "|" + s.LeakedCount + "|" + s.LastCheckpoint.Wave;
            if (refSig == null) refSig = sig;
            else if (refSig != sig) throw new InvalidOperationException("重复复跑不一致: " + refSig + " vs " + sig);
            lines.Add(Csv("rev12_w26_repeat", r, s.CastleHealth, s.Endless.Funds, s.LeakedCount, s.CurrentWave, s.LastCheckpoint.Wave, s.CastleHealth, s.Rc8LastStandWave, s.LeakedCount, ""));
        }
        Console.WriteLine("REPEAT_3X_REV12_OK " + refSig);

        // 锁定修订 13 第 26 波末断点并保存 JSON（种子 1 NoRefresh）
        PolicyState ps1; int[] ros1; int cap1;
        var base26 = BuildToWaveEnd(1, "NoRefresh", 13, 26, false, out ps1, out ros1, out cap1);
        var cp26 = base26.LastCheckpoint;
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        File.WriteAllText(Path.Combine(outDir, "seed1_w26_cp.json"), json.Serialize(cp26));
        // 也保存第 23 波末断点供许褚铁壁演练使用
        var base23 = BuildToWaveEnd(1, "NoRefresh", 13, 23, false, out ps1, out ros1, out cap1);
        File.WriteAllText(Path.Combine(outDir, "seed1_w23_cp.json"), json.Serialize(base23.LastCheckpoint));

        // 核对回放状态一致
        var rep26 = BattleSession.ContinueEndless(database, MapCopy(), cp26);
        if (rep26 == null || rep26.CastleHealth != cp26.Castle || rep26.Endless.Funds != cp26.Funds || rep26.LeakedCount != base26.LeakedCount)
            throw new InvalidOperationException("第 26 波末断点回放不一致");
        Console.WriteLine("W26_REPLAY_OK castle=" + rep26.CastleHealth + " funds=" + rep26.Endless.Funds + " leaks=" + rep26.LeakedCount);

        // 诊断对照：原局 / 关闭高顺护卫 / 末批普通兵延后 0.4s / 末批普通兵延后 0.8s
        string[] vars = { "baseline", "no_gaoshun_guard", "delay_0.4", "delay_0.8" };
        foreach (string v in vars)
        {
            var s = BattleSession.ContinueEndless(database, MapCopy(), cp26);
            s.EnableWaveDiagnostics = true;
            s.EnableOrderDrill("diag", 26, 30);
            if (v == "no_gaoshun_guard") s.DisableGaoShunGuardForDiag = true;
            else if (v == "delay_0.4") s.DelayLastInfantrySecondsForDiag = 0.4f;
            else if (v == "delay_0.8") s.DelayLastInfantrySecondsForDiag = 0.8f;
            int w26c = s.CastleHealth, w26f = s.Endless.Funds, w26l = s.LeakedCount;
            var dps = new PolicyState { PolicyRng = new EndlessRng(1u) };
            // 从第 26 波末跑至结束或第 30 波
            for (int tick = 0; tick < 12000 && s.State == BattleState.Running; tick++)
            {
                StepPolicy(s, "NoRefresh", -1, 0, null, 1, dps);
                s.Tick(1f / 30f);
                s.DrainEvents();
                if (s.LastCheckpoint != null && s.LastCheckpoint.Wave >= 28 && s.CurrentWave > 28) break;
            }
            lines.Add(Csv(v, 1, w26c, w26f, w26l, s.CurrentWave, s.LastCheckpoint != null ? s.LastCheckpoint.Wave : 26,
                s.CastleHealth, s.Rc8LastStandWave, s.LeakedCount, s.LastBreach != null ? s.LastBreach.EnemyName : ""));
            foreach (var b in s.DiagBatches)
                batchLines.Add(Csv(v, b.GroupIndex, b.EnemyId, b.Delay, b.Spawned, b.First75At, b.Reached75, b.GuardedAt75, b.Leaked));
            Console.WriteLine("DIAG " + v + " w=" + s.CurrentWave + " hp=" + s.CastleHealth + " lastStand=" + s.Rc8LastStandWave + " leaks=" + s.LeakedCount + " hits=" + string.Join("/", s.Endless.Roster.Select(h => EndlessRoster.Get(h).Name + ":" + s.HeroHitCountsSinceW26[h]).ToArray()));
        }
        File.WriteAllLines(Path.Combine(outDir, "diag_summary.csv"), lines);
        File.WriteAllLines(Path.Combine(outDir, "diag_batches.csv"), batchLines);
    }

    private sealed class CrisisCase
    {
        public int Seed;
        public string Strategy;
        public EndlessCheckpoint PreCp;
        public int FirstLeakWave;
        public bool IsCrisis;
    }

    private static void RunRescue(string outDir, float volleyRadius, float volleyNormalPct, float volleySpecialPct, int guardBlocks, float guardSecs)
    {
        Directory.CreateDirectory(outDir);
        // 扫描多种子与策略，收集 >=30 危局（首漏后四波内城破）和 >=10 稳局（无首漏或首漏后守足 4 波以上）
        var crisis = new List<CrisisCase>();
        var stable = new List<CrisisCase>();
        string[] scanStrats = { "NoRefresh", "FocusCarry", "MixRandom" };
        var found = new List<CrisisCase>();
        var tasks = new List<KeyValuePair<int, string>>();
        for (int seed = 1; seed <= 80; seed++)
            foreach (string st in scanStrats) tasks.Add(new KeyValuePair<int, string>(seed, st));

        object gate = new object();
        Parallel.ForEach(tasks, new ParallelOptions { MaxDegreeOfParallelism = 8 }, item =>
        {
            lock (gate) { if (crisis.Count >= 36 && stable.Count >= 14) return; }
            int cap; int[] ros; PolicyState ps;
            var s = BuildToWaveEnd(item.Key, item.Value, 13, 0, false, out ps, out ros, out cap);
            // 无军令基线评估：需要记录首次漏兵前一波的真实断点，改用逐波快照。
            int prevWave = 0; EndlessCheckpoint prevCp = null;
            var cps = new Dictionary<int, EndlessCheckpoint>();
            var s2 = BattleSession.CreateDiexiaRc11(database, MapCopy(), item.Key);
            var ps2 = new PolicyState { PolicyRng = new EndlessRng(unchecked((uint)(item.Key * 2654435761u + 98765u))) };
            s2.Start();
            int first = ros == null ? s2.Endless.Opening[0] : ros[0];
            PutInOpening(s2.Endless, first); s2.HireEndlessOpening(first);
            int lastSaved = 0;
            for (int tick = 0; tick < 38 * 60 * 30 && s2.State == BattleState.Running; tick++)
            {
                StepPolicy(s2, item.Value, cap, 0, ros, item.Key, ps2);
                s2.Tick(1f / 30f); s2.DrainEvents();
                if (s2.LastCheckpoint != null && s2.LastCheckpoint.Wave > lastSaved)
                {
                    lastSaved = s2.LastCheckpoint.Wave;
                    cps[lastSaved] = s2.LastCheckpoint;
                }
            }
            bool isDefeat = s2.State == BattleState.Defeat;
            int flw = s2.FirstLeakWave;
            int deathW = isDefeat ? s2.CurrentWave : 0;
            bool isCris = isDefeat && flw >= 21 && (deathW - flw) <= 4 && cps.ContainsKey(flw - 1);
            bool isStab = !isCris && cps.ContainsKey(26) && (flw == 0 || flw > 30 || (!isDefeat || deathW - flw > 4));
            if (isCris)
            {
                prevWave = flw - 1; prevCp = cps[prevWave];
                lock (gate) { if (crisis.Count < 40) crisis.Add(new CrisisCase { Seed = item.Key, Strategy = item.Value, PreCp = prevCp, FirstLeakWave = flw, IsCrisis = true }); }
            }
            else if (isStab)
            {
                lock (gate) { if (stable.Count < 16) stable.Add(new CrisisCase { Seed = item.Key, Strategy = item.Value, PreCp = cps[26], FirstLeakWave = 27, IsCrisis = false }); }
            }
            GC.KeepAlive(s);
        });

        var selected = crisis.OrderBy(c => c.Seed).ThenBy(c => c.Strategy).Take(32).Concat(stable.OrderBy(c => c.Seed).ThenBy(c => c.Strategy).Take(10)).ToList();
        Console.WriteLine("RESCUE_POOL crisis=" + selected.Count(c => c.IsCrisis) + " stable=" + selected.Count(c => !c.IsCrisis));

        var rows = new List<string> { "id,seed,strategy,isCrisis,startWave,endWave,policy,cleared,castle,leaks,rawLoss,orderWave,orderKilled,orderBlocked,lastStand" };
        int volleyBetter = 0, guardBetter = 0, ties = 0, volleyBeatNone = 0, guardBeatNone = 0;

        foreach (var c in selected)
        {
            string id = c.Seed + "/" + c.Strategy + "/w" + c.PreCp.Wave;
            int endW = c.PreCp.Wave + 3;
            int[] scoresCleared = new int[3];
            int[] scoresCastle = new int[3];
            string[] modes = { "none", "volley", "guard" };
            for (int mi = 0; mi < 3; mi++)
            {
                string md = modes[mi];
                var s = BattleSession.ContinueEndless(database, MapCopy(), c.PreCp);
                s.OrderVolleyRadiusTune = volleyRadius;
                s.OrderVolleyNormalPctTune = volleyNormalPct;
                s.OrderVolleySpecialPctTune = volleySpecialPct;
                s.OrderGuardBlocksTune = guardBlocks;
                s.OrderGuardDurationTune = guardSecs;
                // 隔离单次令：只给进入第一波（首漏波）1 次机会，精准比较提前箭雨 vs 临门固守。
                s.EnableOrderDrill(id, c.PreCp.Wave, endW);
                typeof(BattleSession).GetProperty("OrderCharges").SetValue(s, 1, null);
                var ps = new PolicyState { PolicyRng = new EndlessRng(unchecked((uint)(c.Seed * 2654435761u + 98765u))) };
                bool used = false;
                int orderW = 0;
                for (int tick = 0; tick < 18000 && s.State == BattleState.Running; tick++)
                {
                    StepPolicy(s, c.Strategy, -1, 0, null, c.Seed, ps);
                    if (!used && s.IsWaveActive && s.CurrentWave == c.FirstLeakWave)
                    {
                        if (md == "volley")
                        {
                            var pv = s.QueryOrder(EndlessOrderKind.Volley);
                            if (pv.Available && pv.CoveredCount >= 6)
                            {
                                // 优先在敌兵靠近后段密集时出手，或在 10 秒后兜底释放。
                                bool near = s.Enemies.Exists(e => !e.Definition.IsBoss && e.Progress >= 0.62f);
                                if (near && s.TryUseOrder(EndlessOrderKind.Volley)) { used = true; orderW = s.CurrentWave; }
                            }
                        }
                        else if (md == "guard")
                        {
                            // 叠峡全长 5325px，按实际抵城前 ETA <= GuardSecs * 0.72 触发临门固守（避免提前 8s 空开过期）。
                            float triggerDist = 5325f * 0.96f;
                            bool imminent = s.Enemies.Exists(e => !e.Definition.IsBoss && (BattleSession.RouteDistanceOf(e) >= triggerDist ||
                                e.Progress >= 1f - Math.Min(0.10f, guardSecs * 0.011f)));
                            if (imminent && s.TryUseOrder(EndlessOrderKind.GuardGate)) { used = true; orderW = s.CurrentWave; }
                        }
                    }
                    s.Tick(1f / 30f); s.DrainEvents();
                    if (s.LastCheckpoint != null && s.LastCheckpoint.Wave >= endW) break;
                }
                int cleared = s.LastCheckpoint != null ? s.LastCheckpoint.Wave : c.PreCp.Wave;
                scoresCleared[mi] = cleared;
                scoresCastle[mi] = s.CastleHealth;
                rows.Add(Csv(id, c.Seed, c.Strategy, c.IsCrisis ? 1 : 0, c.PreCp.Wave, endW, md, cleared, s.CastleHealth,
                    s.LeakedCount, s.TotalRawCastleLoss, orderW, s.VolleyTotalKills, s.GuardTotalBlocked, s.Rc8LastStandWave));
            }
            if (c.IsCrisis)
            {
                int cmpVG = scoresCleared[1] != scoresCleared[2] ? scoresCleared[1].CompareTo(scoresCleared[2]) : scoresCastle[1].CompareTo(scoresCastle[2]);
                if (cmpVG > 0) volleyBetter++;
                else if (cmpVG < 0) guardBetter++;
                else ties++;
                if (scoresCleared[1] > scoresCleared[0] || (scoresCleared[1] == scoresCleared[0] && scoresCastle[1] > scoresCastle[0])) volleyBeatNone++;
                if (scoresCleared[2] > scoresCleared[0] || (scoresCleared[2] == scoresCleared[0] && scoresCastle[2] > scoresCastle[0])) guardBeatNone++;
            }
        }
        File.WriteAllLines(Path.Combine(outDir, "rescue_matrix.csv"), rows);
        string summary = string.Format("RESCUE_SUMMARY volleyRadius={0} nPct={1} sPct={2} gBlk={3} gSec={4} volleyBetter={5} guardBetter={6} ties={7} volleyBeatNone={8} guardBeatNone={9}",
            volleyRadius, volleyNormalPct, volleySpecialPct, guardBlocks, guardSecs, volleyBetter, guardBetter, ties, volleyBeatNone, guardBeatNone);
        File.WriteAllText(Path.Combine(outDir, "rescue_summary.txt"), summary);
        Console.WriteLine(summary);
    }

    private static void RunRoutes(string outDir)
    {
        Directory.CreateDirectory(outDir);
        int[] heroes = { 0, 5, 2 };
        int[] seeds = Enumerable.Range(1, 15).Concat(Enumerable.Range(101, 15)).ToArray();
        var tasks = new List<Tuple<int, int, int, int, int, int, int>>(); // hero, route, teamIdx, seed, focus, freeR, paidR
        foreach (int h in heroes)
            for (int route = 1; route <= 2; route++)
                for (int ti = 0; ti < 2; ti++)
                    foreach (int seed in seeds)
                        tasks.Add(Tuple.Create(h, route, ti, seed, 1, 1, 1));
        var rows = new string[tasks.Count];
        Parallel.For(0, tasks.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, idx =>
        {
            var t = tasks[idx];
            int h = t.Item1, route = t.Item2, ti = t.Item3, seed = t.Item4;
            string batch = seed <= 15 ? "tune" : "holdout";
            int[] mates = h == 0 ? (ti == 0 ? AltTeamFor0 : AltTeam2For0) :
                h == 5 ? (ti == 0 ? AltTeamFor5 : AltTeam2For5) : (ti == 0 ? AltTeamFor2 : AltTeam2For2);
            int[] roster = new[] { h }.Concat(mates).ToArray();
            var s = BattleSession.CreateDiexiaRc11(database, MapCopy(), seed);
            s.EnableRc11HeroRoutes = true;
            var ps = new PolicyState { PolicyRng = new EndlessRng(unchecked((uint)(seed * 1337u + 17u))) };
            s.Start();
            PutInOpening(s.Endless, h); s.HireEndlessOpening(h);
            int lastW = 0, w30Leaks = 0, w30ShieldBreaks = 0, w30CtrlHits = 0;
            double w30BossDmg = 0, w30TotalDmg = 0;
            for (int tick = 0; tick < 38 * 60 * 30 && s.State == BattleState.Running; tick++)
            {
                StepPolicy(s, "FixedCaptain", h, route, roster, seed, ps, t.Item5 == 1, t.Item6 == 1, t.Item7 == 1);
                s.Tick(1f / 30f); s.DrainEvents();
                if (s.LastCheckpoint != null && s.LastCheckpoint.Wave > lastW)
                {
                    lastW = s.LastCheckpoint.Wave;
                    if (lastW == 30)
                    {
                        var sum = s.GetRecentSixWaveSummary(30);
                        w30Leaks = s.LeakedCount;
                        w30ShieldBreaks = sum.ShieldsBroken;
                        w30CtrlHits = sum.ControlledHits;
                        w30BossDmg = s.EndlessBossDamage[h];
                        w30TotalDmg = s.EndlessDamage[h];
                    }
                    if (lastW >= 42) break;
                }
            }
            if (lastW < 30) { w30BossDmg = s.EndlessBossDamage[h]; w30TotalDmg = s.EndlessDamage[h]; w30Leaks = s.LeakedCount; }
            rows[idx] = Csv(batch, h, EndlessRoster.Get(h).Name, route, ti, seed, s.State == BattleState.Defeat ? "defeat" : "clear",
                lastW, s.CastleHealth, s.LeakedCount, w30Leaks, w30ShieldBreaks, w30CtrlHits,
                Math.Round(s.EndlessDamage[h]), Math.Round(s.EndlessBossDamage[h]), Math.Round(w30TotalDmg), Math.Round(w30BossDmg),
                s.Time, s.VolleyTotalKills, s.GuardTotalBlocked, s.PostLastStandGapRecorded ? s.PostLastStandStudyGap : -1);
        });
        File.WriteAllLines(Path.Combine(outDir, "routes_360.csv"),
            new[] { "batch,hero,heroName,route,teamIdx,seed,result,cleared,castle,leaks,w30Leaks,w30ShieldBreaks,w30CtrlHits,heroDmg,heroBossDmg,w30HeroDmg,w30BossDmg,elapsed,volleyKills,guardBlocked,lastStandGap" }.Concat(rows));
        Console.WriteLine("ROUTES_360_DONE count=" + rows.Length + " -> " + outDir);
    }

    private static void RunFullCompare(string outDir)
    {
        Directory.CreateDirectory(outDir);
        int[] seeds = Enumerable.Range(1, 60).Concat(Enumerable.Range(101, 60)).ToArray();
        var tasks = new List<Tuple<int, int, string>>(); // rev, seed, strat
        foreach (int rev in new[] { 12, 13 })
            foreach (int seed in seeds)
                foreach (string st in Strategies)
                    tasks.Add(Tuple.Create(rev, seed, st));
        var rows = new string[tasks.Count];
        Parallel.For(0, tasks.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, idx =>
        {
            var t = tasks[idx];
            int rev = t.Item1, seed = t.Item2; string strat = t.Item3;
            string batch = seed <= 60 ? "tune" : "holdout";
            int cap; int[] ros; PolicyState ps;
            if (rev == 12)
            {
                var s = BuildToWaveEnd(seed, strat, 12, 0, false, out ps, out ros, out cap);
                int cleared = s.LastCheckpoint != null ? s.LastCheckpoint.Wave : 0;
                int flw = s.FirstBreach != null ? s.FirstBreach.Wave : 0;
                rows[idx] = Csv(batch, rev, seed, strat, s.State == BattleState.Defeat ? "defeat" : "timeout",
                    s.State == BattleState.Defeat ? s.CurrentWave : 0, cleared, s.Time, s.CastleHealth,
                    s.LeakedCount, flw, s.Rc8LastStandWave, 0, 0, 0, 0, -1);
            }
            else
            {
                if (strat == "FixedCaptain" || strat == "Balanced")
                {
                    int team; int c = (seed - 1) % EndlessRoster.MaxPool;
                    ros = GetRoster(c, out team); cap = strat == "FixedCaptain" ? c : -1;
                }
                else { ros = null; cap = -1; }
                var s = BattleSession.CreateDiexiaRc11(database, MapCopy(), seed);
                ps = new PolicyState { PolicyRng = new EndlessRng(unchecked((uint)(seed * 2654435761u + 98765u))) };
                s.Start();
                int first = ros == null ? s.Endless.Opening[0] : ros[0];
                PutInOpening(s.Endless, first); s.HireEndlessOpening(first);
                for (int tick = 0; tick < 38 * 60 * 30 && s.State == BattleState.Running; tick++)
                {
                    StepPolicy(s, strat, cap, 0, ros, seed, ps);
                    // 正式局智能军令策略（仅非 NoRefresh 策略主动使用；模拟有意识的玩家判断）
                    if (s.HasOrderSystem && s.IsWaveActive && tick % 5 == 0 && s.CanAffordCurrentOrder() && !s.OrderUsedThisWave && strat != "NoRefresh")
                    {
                        bool imminent = s.Enemies.Exists(e => !e.Definition.IsBoss && BattleSession.RouteDistanceOf(e) >= 5325f * 0.94f);
                        if (imminent) s.TryUseOrder(EndlessOrderKind.GuardGate);
                        else
                        {
                            var pv = s.QueryOrder(EndlessOrderKind.Volley);
                            if (pv.Available && pv.CoveredCount >= 7 && pv.PredictedKills >= 2 && s.Enemies.Exists(e => !e.Definition.IsBoss && e.Progress >= 0.65f))
                                s.TryUseOrder(EndlessOrderKind.Volley);
                        }
                    }
                    else if (s.HasOrderSystem && s.IsWaveActive && tick % 5 == 0 && s.CanAffordCurrentOrder() && !s.OrderUsedThisWave && strat == "NoRefresh")
                    {
                        // NoRefresh 对照也只做最基础救急：城防低且有敌临城才固守，避免不公平。
                        if (s.CastleHealth <= 15 && s.Enemies.Exists(e => !e.Definition.IsBoss && BattleSession.RouteDistanceOf(e) >= 5325f * 0.94f))
                            s.TryUseOrder(EndlessOrderKind.GuardGate);
                    }
                    s.Tick(1f / 30f); s.DrainEvents();
                }
                int cleared = s.LastCheckpoint != null ? s.LastCheckpoint.Wave : 0;
                rows[idx] = Csv(batch, rev, seed, strat, s.State == BattleState.Defeat ? "defeat" : "timeout",
                    s.State == BattleState.Defeat ? s.CurrentWave : 0, cleared, s.Time, s.CastleHealth,
                    s.LeakedCount, s.FirstLeakWave, s.Rc8LastStandWave, s.OrderPoints, s.VolleyUses, s.GuardUses, s.GuardTotalBlocked,
                    s.PostLastStandGapRecorded ? s.PostLastStandStudyGap : -1);
            }
        });
        File.WriteAllLines(Path.Combine(outDir, "full_1440.csv"),
            new[] { "batch,rev,seed,strategy,result,deathWave,cleared,t,castle,leaks,firstLeakWave,lastStandWave,orderPoints,volleyUses,guardUses,guardBlocked,lastStandGap" }.Concat(rows));
        Console.WriteLine("FULL_1440_DONE count=" + rows.Length + " -> " + outDir);
    }

    public static int Main(string[] args)
    {
        try
        {
            string mode = args[0], outDir = args[1];
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            database = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
            mapJson = json.Serialize(database.FindLevel("huangjin"));
            if (mode == "diag") RunDiag(outDir);
            else if (mode == "rescue")
            {
                float r = args.Length > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 155f;
                float np = args.Length > 3 ? float.Parse(args[3], CultureInfo.InvariantCulture) : 0.24f;
                float sp = args.Length > 4 ? float.Parse(args[4], CultureInfo.InvariantCulture) : 0.12f;
                int gb = args.Length > 5 ? int.Parse(args[5]) : 3;
                float gs = args.Length > 6 ? float.Parse(args[6], CultureInfo.InvariantCulture) : 4.0f;
                RunRescue(outDir, r, np, sp, gb, gs);
            }
            else if (mode == "routes") RunRoutes(outDir);
            else if (mode == "full") RunFullCompare(outDir);
            else throw new ArgumentException("Unknown mode: " + mode);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
