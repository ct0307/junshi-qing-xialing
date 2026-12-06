using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class ReliefMetricsTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    private sealed class LevelMetrics
    {
        public string LevelId;
        public int Speed;
        public string State;
        public double DurationSeconds;
        public double EmptyFieldRatio;
        public double MidLateKillsPerSecond;
        public int PeakAliveEnemies;
        public double AvgHitsPerFodderKill;
        public int FixedComboEvents;
        public int RollingComboBursts;
        public int RollingTierCrossings;
        public int MaxRollingCombo;
        public int StratagemCasts;
        public double AvgKillsPerStratagem;
        public int ComboTriggers;
        public int TotalKillGold;
        public int CastleHealth;
        public int LeakedCount;
        public bool GoldLedgerValid;
        public bool Eligible;
    }

    private static double Coverage(RouteDefinition route, Point2 origin, float radius)
    {
        double total = 0, covered = 0;
        for (int i = 1; i < route.Points.Count; i++)
        {
            Point2 a = route.Points[i - 1], b = route.Points[i];
            double dx = b.X - a.X, dy = b.Y - a.Y, square = dx * dx + dy * dy, length = Math.Sqrt(square);
            total += length;
            if (square < 0.0001) continue;
            double projection = ((origin.X - a.X) * dx + (origin.Y - a.Y) * dy) / square;
            double px = a.X + projection * dx - origin.X, py = a.Y + projection * dy - origin.Y;
            double remaining = radius * radius - px * px - py * py;
            if (remaining <= 0) continue;
            double half = Math.Sqrt(remaining / square), from = Math.Max(0, projection - half), to = Math.Min(1, projection + half);
            if (to > from) covered += (to - from) * length;
        }
        return covered / Math.Max(1, total);
    }

    private static int CountLegacyFixedCombos(List<BattleEvent> kills)
    {
        int triggers = 0, count = 0;
        float until = -1;
        for (int i = 0; i < kills.Count; i++)
        {
            float t = kills[i].OccurredAt;
            if (count == 0 || t >= until)
            {
                count = 1;
                until = t + 0.7f;
            }
            else
            {
                count++;
            }
            if (count == 3) triggers++;
        }
        return triggers;
    }

    private static void ComputeRollingComboStats(List<BattleEvent> kills, out int bursts, out int crossings, out int maxCombo)
    {
        bursts = 0;
        crossings = 0;
        maxCombo = 0;
        int count = 0;
        float until = -1f;
        for (int i = 0; i < kills.Count; i++)
        {
            float t = kills[i].OccurredAt;
            if (count == 0 || t >= until) count = 1;
            else count++;
            until = t + 1.0f;
            if (count > maxCombo) maxCombo = count;
            if (count == 5) bursts++;
            if (count == 5 || count == 15 || count == 30 || count == 50) crossings++;
        }
    }

    private static bool IsFodderKillText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return text.StartsWith("执矛步兵", StringComparison.Ordinal) ||
               text.StartsWith("弓手", StringComparison.Ordinal) ||
               text.StartsWith("轻骑先锋", StringComparison.Ordinal);
    }

    private static int MaxClusterCount(List<EnemyUnit> enemies, float radius)
    {
        int best = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i].Health <= 0) continue;
            int count = 0;
            Point2 center = enemies[i].Position;
            for (int j = 0; j < enemies.Count; j++)
                if (enemies[j].Health > 0 && Point2.Distance(center, enemies[j].Position) <= radius) count++;
            if (count > best) best = count;
        }
        return best;
    }

    private static bool ShouldAutoCastStratagem(BattleSession battle)
    {
        if (battle.State != BattleState.Running || !battle.StratagemReady) return false;
        int alive = battle.Enemies.Count;
        if (alive >= 15) return true;
        if (MaxClusterCount(battle.Enemies, 180f) >= 15) return true;
        bool hasBoss = battle.Enemies.Exists(e => e.Definition.IsBoss);
        if (hasBoss && alive >= 8) return true;
        bool finalWaveSpawnsDone = battle.CurrentWave == battle.TotalWaves && battle.RemainingEnemies == alive;
        if (finalWaveSpawnsDone && alive >= 8) return true;
        return false;
    }

    private static LevelMetrics SimulateLevel(GameDatabase db, LevelDefinition level, int speed)
    {
        var roster = new List<string>(level.RecommendedRoster);
        var battle = new BattleSession(db, level, roster, true);
        battle.SetSpeed(speed);

        var scores = new Dictionary<string, double[][]>();
        foreach (string id in roster)
        {
            float range = BattleSession.GetMaximumRange(db.FindHero(id), 1);
            scores[id] = level.Slots.Select(s => level.Routes.Select(r => Coverage(r, s.Position, range)).ToArray()).ToArray();
        }

        int rewards = 0, supply = 0, spent = 0;
        int totalSteps = 0, emptySteps = 0, peakAlive = 0;
        int midLateKills = 0;
        double midLateStart = -1;
        int stratagemCasts = 0, stratagemKills = 0, comboTriggers = 0;
        bool ledgerValid = true;
        var killEvents = new List<BattleEvent>();
        var hitCounts = new Dictionary<int, int>();
        long fodderHits = 0;
        int fodderKills = 0;

        for (int step = 0; step < 8000 && (battle.State == BattleState.Preparation || battle.State == BattleState.Running); step++)
        {
            if (battle.State == BattleState.Preparation && level.FreePrepDeployment)
            {
                List<KeyValuePair<string, int>> plan = battle.SuggestPrepFormation(roster);
                foreach (KeyValuePair<string, int> item in plan)
                {
                    HeroDefinition hDef = db.FindHero(item.Key);
                    int recruitCost = battle.GetRecruitCost(hDef);
                    if (battle.TryRecruit(item.Key, item.Value) == null) spent += recruitCost;
                }
            }
            else
            {
                foreach (string id in roster)
                {
                    HeroDefinition hero = db.FindHero(id);
                    int recruitCost = battle.GetRecruitCost(hero);
                    if (battle.IsRecruited(id) || battle.Gold < recruitCost) continue;
                    int best = -1;
                    double bestScore = -1;
                    double[] defended = level.Routes.Select(r => battle.Heroes.Sum(h => Coverage(r, h.Position, BattleSession.GetMaximumRange(h.Definition, h.Level)) * 0.6)).ToArray();
                    for (int i = 0; i < level.Slots.Count; i++)
                    {
                        SlotDefinition slot = level.Slots[i];
                        if (!DeploymentRules.IsAvailable(level, slot.Position, battle.Heroes, -1)) continue;
                        double score = 0;
                        for (int r = 0; r < defended.Length; r++) score += scores[id][i][r] / (0.18 + defended[r]);
                        if (hero.Skill == "assist" || hero.Skill == "buff")
                            score *= 1 + battle.Heroes.Count(h => Point2.Distance(h.Position, slot.Position) < hero.Range) * 0.3;
                        if (score > bestScore) { bestScore = score; best = i; }
                    }
                    if (best >= 0 && battle.TryRecruit(id, level.Slots[best].Id) == null) spent += recruitCost;
                }
            }

            if (battle.Heroes.Count == roster.Count)
            {
                foreach (HeroUnit hero in battle.Heroes.OrderBy(h => h.Level))
                {
                    if (hero.Level < 3)
                    {
                        int cost = battle.GetUpgradeCost(hero.SlotId);
                        if (battle.Gold >= cost && battle.TryUpgrade(hero.SlotId) == null) spent += cost;
                    }
                }
            }

            if (battle.State == BattleState.Preparation) battle.Start();
            battle.Tick(0.25f);
            totalSteps++;
            if (battle.Enemies.Count == 0 && battle.State == BattleState.Running) emptySteps++;
            if (battle.Enemies.Count > peakAlive) peakAlive = battle.Enemies.Count;
            if (midLateStart < 0 && battle.CurrentWave >= Math.Min(4, battle.TotalWaves)) midLateStart = battle.RaceElapsedSeconds;
            if (ShouldAutoCastStratagem(battle)) battle.TryCastStratagem(battle.FindDensestEnemyPosition());

            foreach (BattleEvent e in battle.DrainEvents())
            {
                if (e.Kind == "hit" && e.TargetEnemyId > 0)
                {
                    int currentHits;
                    hitCounts.TryGetValue(e.TargetEnemyId, out currentHits);
                    hitCounts[e.TargetEnemyId] = currentHits + 1;
                }
                else if (e.Kind == "kill")
                {
                    rewards += (int)e.Amount;
                    killEvents.Add(e);
                    if (midLateStart >= 0) midLateKills++;
                    if (e.TargetEnemyId > 0)
                    {
                        if (IsFodderKillText(e.Text))
                        {
                            int hitsForTarget;
                            hitCounts.TryGetValue(e.TargetEnemyId, out hitsForTarget);
                            fodderHits += Math.Max(1, hitsForTarget);
                            fodderKills++;
                        }
                        hitCounts.Remove(e.TargetEnemyId);
                    }
                }
                else if (e.Kind == "leak" && e.TargetEnemyId > 0)
                {
                    hitCounts.Remove(e.TargetEnemyId);
                }
                else if (e.Kind == "notice" && e.Text != null && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal))
                {
                    supply += (int)e.Amount;
                }
                else if (e.Kind == "stratagem_cast")
                {
                    stratagemCasts++;
                    stratagemKills += (int)e.Amount;
                }
                else if (e.Kind == "faction_combo")
                {
                    comboTriggers++;
                }
            }

            long consumedSteps = (long)Math.Round(battle.RaceElapsedSeconds * 30.0);
            int income = (int)Math.Floor(consumedSteps * (double)(float)((1.0 / 30.0) * speed) * level.IncomePerSecond + 0.00001);
            if (level.InitialGold + income + rewards + supply - spent != battle.Gold) ledgerValid = false;
        }

        int rollingBursts, rollingCrossings, maxRolling;
        ComputeRollingComboStats(killEvents, out rollingBursts, out rollingCrossings, out maxRolling);
        double midLateDuration = midLateStart >= 0 ? Math.Max(0.1, battle.RaceElapsedSeconds - midLateStart) : 0.1;

        return new LevelMetrics
        {
            LevelId = level.Id,
            Speed = speed,
            State = battle.State.ToString(),
            DurationSeconds = Math.Round(battle.RaceElapsedSeconds, 2),
            EmptyFieldRatio = Math.Round(totalSteps > 0 ? (double)emptySteps / totalSteps : 0, 4),
            MidLateKillsPerSecond = Math.Round(midLateKills / midLateDuration, 3),
            PeakAliveEnemies = peakAlive,
            AvgHitsPerFodderKill = fodderKills > 0 ? Math.Round((double)fodderHits / fodderKills, 2) : 0,
            FixedComboEvents = CountLegacyFixedCombos(killEvents),
            RollingComboBursts = rollingBursts,
            RollingTierCrossings = rollingCrossings,
            MaxRollingCombo = maxRolling,
            StratagemCasts = stratagemCasts,
            AvgKillsPerStratagem = stratagemCasts > 0 ? Math.Round((double)stratagemKills / stratagemCasts, 2) : 0,
            ComboTriggers = comboTriggers,
            TotalKillGold = rewards,
            CastleHealth = battle.CastleHealth,
            LeakedCount = battle.LeakedCount,
            GoldLedgerValid = ledgerValid,
            Eligible = battle.IsRaceEligible
        };
    }

    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("用法: ReliefMetricsTests.exe <database.json> <output.json> [--level <id>] [--compare <baseline.json>]");
            return 1;
        }
        string dbPath = args[0];
        string outPath = args[1];
        string onlyLevel = null;
        string comparePath = null;
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--level" && i + 1 < args.Length) onlyLevel = args[++i];
            else if (args[i] == "--compare" && i + 1 < args.Length) comparePath = args[++i];
        }

        GameDatabase db = Json.Deserialize<GameDatabase>(File.ReadAllText(dbPath));
        var list = new List<LevelMetrics>();
        foreach (LevelDefinition level in db.Levels)
        {
            if (onlyLevel != null && level.Id != onlyLevel) continue;
            foreach (int speed in new[] { 1, 2, 3 })
            {
                LevelMetrics m = SimulateLevel(db, level, speed);
                list.Add(m);
                Console.WriteLine(
                    "{0} {1}x | {2} | {3:F1}s | 空窗={4:P1} | 峰值={5} | 中后段={6:F2}/s | 杂兵击倒受击={7:F2} | 续时连破段={8}(升档={9},最大={10},旧={11}) | 下令={12}(均破={13:F1}) | 合击={14} | 赏金={15} | 城防={16} | 漏={17} | 资格={18} | 账本={19}",
                    m.LevelId, m.Speed, m.State, m.DurationSeconds, m.EmptyFieldRatio, m.PeakAliveEnemies,
                    m.MidLateKillsPerSecond, m.AvgHitsPerFodderKill, m.RollingComboBursts, m.RollingTierCrossings,
                    m.MaxRollingCombo, m.FixedComboEvents, m.StratagemCasts, m.AvgKillsPerStratagem, m.ComboTriggers,
                    m.TotalKillGold, m.CastleHealth, m.LeakedCount, m.Eligible, m.GoldLedgerValid);
                if (!m.GoldLedgerValid)
                {
                    Console.Error.WriteLine("经济账本校验失败: " + m.LevelId + " " + m.Speed + "x");
                    return 1;
                }
            }
        }

        string outDir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
        File.WriteAllText(outPath, Json.Serialize(list));

        if (!string.IsNullOrEmpty(comparePath) && File.Exists(comparePath))
        {
            List<LevelMetrics> baseline = Json.Deserialize<List<LevelMetrics>>(File.ReadAllText(comparePath));
            Console.WriteLine("=== 新旧基线对比 (1x) ===");
            foreach (LevelMetrics cur in list)
            {
                if (cur.Speed != 1) continue;
                LevelMetrics prev = baseline.Find(b => b.LevelId == cur.LevelId && b.Speed == 1);
                if (prev == null) continue;
                double goldDiffPct = prev.TotalKillGold > 0 ? ((double)(cur.TotalKillGold - prev.TotalKillGold) / prev.TotalKillGold) * 100.0 : 0;
                Console.WriteLine("{0}: 时长 {1:F1}->{2:F1}s | 空窗 {3:P1}->{4:P1} | 峰值 {5}->{6} | 中后段 {7:F2}->{8:F2}/s | 杂兵受击 {9:F2}->{10:F2} | 续时连破 {11}->{12} | 赏金差 {13:+0.0;-0.0;0.0}%",
                    cur.LevelId, prev.DurationSeconds, cur.DurationSeconds, prev.EmptyFieldRatio, cur.EmptyFieldRatio,
                    prev.PeakAliveEnemies, cur.PeakAliveEnemies, prev.MidLateKillsPerSecond, cur.MidLateKillsPerSecond,
                    prev.AvgHitsPerFodderKill, cur.AvgHitsPerFodderKill, prev.RollingComboBursts, cur.RollingComboBursts, goldDiffPct);
            }
        }
        return 0;
    }
}
