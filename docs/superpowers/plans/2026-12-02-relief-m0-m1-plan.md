# 解压玩法 M0 与 M1（黄巾样板）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 完成 M0（五关旧版可量化解压指标基线采集）与 M1（《黄巾演武》完整解压样板：波次提前衔接、杂兵分层成批涌出、经济守恒、“军师下令 · 滚石”计策、阵营合击、单行顶栏+可折叠将册释放 ~80% 战场占屏、击飞/升调/高倍特效保护，以及 Windows 与 Android 独立出包）。

**Architecture:** 严格保持纯 C# `Domain` 与 Unity `Presentation` 分层：所有规则状态、计策充能与结算、阵营合击与波次衔接全部在纯 C# `Domain` 中以 1/30 秒固定步执行并触发 `BattleEvent`，表现层只读取会话状态、消费事件并按真实实秒推进特效与音频。新功能全部通过 `LevelDefinition` 上的显式 `Enabled = true` 开关与独立规则版本 `relief-20261202-v1`、独立配置 `database-relief.json` 及独立构建入口 `Relief / WindowsRelief / AndroidRelief` 激活，不改动或覆盖任何历史版本。

**Tech Stack:** Unity 6.3 LTS (`6000.3.28f1`)、C# 5（`csc.exe /langversion:5 /warnaserror+`，严禁使用 C# 6+ 语法）、uGUI、Python 3 + Pillow。

---

## 前置文件映射与阵营核对

### 文件地图

| 文件路径 | 职责与改动说明 | 所属阶段 |
| --- | --- | --- |
| `UnityGame/Tests/ReliefMetricsTests.cs` | 新建：M0 解压 7 项指标模拟采集与新旧基线 `--compare` 比对工具 | M0 |
| `UnityGame/Tests/Run-ReliefMetrics.ps1` | 新建：编译并执行 `ReliefMetricsTests.cs` 的 PowerShell 入口 | M0 |
| `UnityGame/Assets/Scripts/Domain/Definitions.cs` | 修改：新增 `WavePacingDefinition`、`StratagemDefinition`、`FactionComboDefinition` 可选配置结构 | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs` | 修改：补充上述 3 项可选配置在 `Enabled = true` 时的目录校验 | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | 修改：在 `EnemyUnit` 增加 Boss 充能刻度记录字段 | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | 修改：支持波次提前衔接（`WavePacing`）、瞄准期 0.3× 慢动作进军且不减竞速实秒 | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/StratagemRules.cs` | 新建：“军师下令”充能、3 秒瞄准自动落点、滚石结算与最近路线检索 | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/CombatSystem.cs` | 修改：将真实击退与 Boss 损血接入计策充能（计策自身击杀不反充） | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/BattleRace.cs` | 修改：在竞速动作序列记录 `"stratagem"` 下令时间点，保持 `all-boss-v1` | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/FactionCombo.cs` | 新建：阵营合击状态机、2/4 人自动联合出手结算与布阵实时预览 API | M1 Domain |
| `UnityGame/Assets/Scripts/Domain/FactionCombat.cs` | 修改：启用 `FactionCombo` 时停用旧百分比增伤（返回 `1f`），旧版不变 | M1 Domain |
| `UnityGame/Tests/ReliefDomainTests.cs` | 新建：M1 领域层单元测试（配置校验、波次衔接、滚石计策、慢放防作弊、阵营合击） | M1 Domain |
| `UnityGame/Tests/Run-ReliefDomainTests.ps1` | 新建：编译并运行 `ReliefDomainTests.cs` 的 PowerShell 入口 | M1 Domain |
| `tools/build_relief_content.py` | 新建：从 `database-topology.json` 派生 `database-relief.json`，并程序化生成朱红印章与滚石贴图 | M1 Data |
| `tools/test_relief_content.py` | 新建：校验 `database-relief.json` 黄巾赏金守恒、波次成批配置与贴图完整性 | M1 Data |
| `UnityGame/Assets/Scripts/Presentation/BattleFeedbackState.cs` | 修改：新增 `CreateRelief()`（1 秒续时、5/15/30/50 档）与 `FlushExpired()` 断连汇总，保留旧构造函数不变 | M1 UI |
| `UnityGame/Tests/FeedbackStateTests.cs` | 修改：补充续时连破与断连汇总单元测试 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleLayout.cs` | 修改：新增 `CreateGround(..., bool reliefCompact)`，支持单行顶栏 + ~80% 沙盘视口，旧方法不变 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleIntelView.cs` | 修改：支持将精简战况情报嵌入单行顶栏 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleStratagemView.cs` | 新建：底部右侧朱红“令”按钮、充能环、首次满能气泡提示、3 秒瞄准圈与超时指示 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleView.cs` | 修改：Relief 模式单行顶栏、开战自动收起将册为窄条、点击展开、接入计策瞄准、0.25s 轻顿帧与震屏、高倍特效改用 `realDeltaTime` | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleGridPlacement.cs` | 修改：在 `Inside` 与交互中适配动态沙盘布局，确保选将/拖放/瞄准命中坐标一致 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleEffects.cs` | 修改：滚石大印章与石块碾压表现、断连汇总飘字、合并飘金、阵营合击连线与特效 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/UnitView.cs` | 修改：杂兵击飞斜抛散开淡出退场 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/GameAudio.cs` | 修改：连破随 5/15/30/50 档位升调、“下令”与高档连破走 `critical` 优先通道 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/AudioVoicePool.cs` | 修改：为 `Play` 增加显式 `pitchOverride` 可选参数支持连破升调 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/BattleArmyPresentation.cs` | 修改：布阵时合击连线预览、战斗合击提示与“阵营合击”规则弹窗文案 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/FactionDistanceGuide.cs` | 修改：支持绘制同阵营 ≤300 绿/金合击连线与群雄 ≥220 孤阵辅助 | M1 UI |
| `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs` | 修改：加载 `Game/database-relief`（保留 `Game/database-topology` 回退兼容） | M1 Build |
| `UnityGame/Assets/Editor/UiReliefChecks.cs` | 新建：M1 单行顶栏、占屏 ≥78%、将册折叠/展开、下令滚石与三尺寸截图自动化验收 | M1 Build |
| `UnityGame/Assets/Editor/YanyiBuild.cs` | 修改：新增 `BuildWindowsRelief` 与 `BuildAndroidRelief` | M1 Build |
| `tools/Build-Game.ps1` | 修改：新增 `-Target Relief / WindowsRelief / AndroidRelief` | M1 Build |

### 五关 Boss 禁选后阵营可用人数静态核对（已实测 `database-topology.json`）

| 关卡 | 禁选 Boss | 蜀（可用/总8） | 魏（可用/总6） | 吴（可用/总6） | 群（可用/总5） | 2人/4人档可达性 |
| --- | --- | --- | --- | --- | --- | --- |
| `huangjin`（黄巾演武） | `zhang_jiao` | 8 | 6 | 6 | 4 | 全部可达 2/4 人档 |
| `hulao`（虎牢合战） | `zhang_liao`, `lv_bu` | 8 | 5 | 6 | 4 | 全部可达 2/4 人档 |
| `guandu`（官渡沙盘） | `yuan_shao` | 8 | 6 | 6 | 4 | 全部可达 2/4 人档 |
| `chibi`（赤壁两岸） | `xu_chu`, `cao_cao` | 8 | 4 | 6 | 5 | 全部可达 2/4 人档 |
| `finale`（群雄终局） | `guan_yu`, `lv_bu`, `sima_yi` | 7 | 5 | 6 | 4 | 全部可达 2/4 人档 |

---

## M0 阶段：解压指标采集器与五关旧版基线

### Task 1: 解压指标采集器与五关旧版基线落盘

**Files:**
- Create: `UnityGame/Tests/ReliefMetricsTests.cs`
- Create: `UnityGame/Tests/Run-ReliefMetrics.ps1`
- Output: `.planning/relief-gameplay-20261202/baseline-metrics.json`

- [ ] **Step 1: 编写 `UnityGame/Tests/ReliefMetricsTests.cs`（严格 C# 5 语法，无外部依赖）**

```csharp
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
        public int RollingComboEvents;
        public int FixedComboEvents;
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

    private static int CountRollingCombos(List<BattleEvent> kills)
    {
        int triggers = 0, count = 0;
        float until = -1;
        for (int i = 0; i < kills.Count; i++)
        {
            float t = kills[i].OccurredAt;
            if (count == 0 || t >= until) count = 1;
            else count++;
            until = t + 1.0f;
            if (count == 5) triggers++;
        }
        return triggers;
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
        long expectedIncomeSteps = 0;

        for (int step = 0; step < 8000 && (battle.State == BattleState.Preparation || battle.State == BattleState.Running); step++)
        {
            foreach (string id in roster)
            {
                HeroDefinition hero = db.FindHero(id);
                if (battle.IsRecruited(id) || battle.Gold < hero.Cost) continue;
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
                if (best >= 0 && battle.TryRecruit(id, level.Slots[best].Id) == null) spent += hero.Cost;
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

            foreach (BattleEvent e in battle.DrainEvents())
            {
                if (e.Kind == "kill")
                {
                    rewards += (int)e.Amount;
                    killEvents.Add(e);
                    if (midLateStart >= 0) midLateKills++;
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
            expectedIncomeSteps = consumedSteps;
            int income = (int)Math.Floor(expectedIncomeSteps * (double)(float)((1.0 / 30.0) * speed) * level.IncomePerSecond + 0.00001);
            if (level.InitialGold + income + rewards + supply - spent != battle.Gold) ledgerValid = false;
        }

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
            RollingComboEvents = CountRollingCombos(killEvents),
            FixedComboEvents = CountLegacyFixedCombos(killEvents),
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
                    "{0} {1}x | {2} | {3:F1}s | 空窗={4:P1} | 峰值={5} | 中后段击倒={6:F2}/s | 续时连破={7}(旧={8}) | 赏金={9} | 城防={10} | 账本={11}",
                    m.LevelId, m.Speed, m.State, m.DurationSeconds, m.EmptyFieldRatio, m.PeakAliveEnemies,
                    m.MidLateKillsPerSecond, m.RollingComboEvents, m.FixedComboEvents, m.TotalKillGold, m.CastleHealth, m.GoldLedgerValid);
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
                Console.WriteLine("{0}: 时长 {1:F1}->{2:F1}s | 空窗 {3:P1}->{4:P1} | 峰值 {5}->{6} | 中后段 {7:F2}->{8:F2}/s | 续时连破 {9}->{10} | 赏金差 {11:+0.0;-0.0;0.0}%",
                    cur.LevelId, prev.DurationSeconds, cur.DurationSeconds, prev.EmptyFieldRatio, cur.EmptyFieldRatio,
                    prev.PeakAliveEnemies, cur.PeakAliveEnemies, prev.MidLateKillsPerSecond, cur.MidLateKillsPerSecond,
                    prev.RollingComboEvents, cur.RollingComboEvents, goldDiffPct);
            }
        }
        return 0;
    }
}
```

- [ ] **Step 2: 编写 `UnityGame/Tests/Run-ReliefMetrics.ps1`**

```powershell
param(
    [string]$Database = (Join-Path $PSScriptRoot '../Assets/Resources/Game/database-topology.json'),
    [string]$Output = (Join-Path $PSScriptRoot '../../.planning/relief-gameplay-20261202/baseline-metrics.json'),
    [string]$Level = '',
    [string]$Compare = ''
)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'ReliefMetricsTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/ReliefMetricsTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw '解压指标采集器编译失败' }

$runArgs = @($Database, $Output)
if ($Level) { $runArgs += @('--level', $Level) }
if ($Compare) { $runArgs += @('--compare', $Compare) }
& $binary @runArgs
if ($LASTEXITCODE -ne 0) { throw '解压指标采集失败' }
```

- [ ] **Step 3: 运行采集器生成五关旧版基线**

Run:
```powershell
./UnityGame/Tests/Run-ReliefMetrics.ps1
```
Expected:
- 编译零警告，退出码 0；
- 控制台打印 `hulao / huangjin / guandu / chibi / finale` 在 1×/2×/3× 下全部指标，且每局 `账本=True`；
- 文件 `.planning/relief-gameplay-20261202/baseline-metrics.json` 生成成功。

- [ ] **Step 4: 提交 M0 采集工具（注：`.planning/` 已在 `.gitignore` 中，基线 JSON 本地保留不入库）**

```bash
git add UnityGame/Tests/ReliefMetricsTests.cs UnityGame/Tests/Run-ReliefMetrics.ps1
git commit -m "test: 新增 M0 解压指标采集与基线对比工具"
```

---

## M1 阶段（前半部分）：纯 C# 领域层与黄巾数据生成

> **顺序说明：** 先用纯 C# 命令行测试与指标脚本将黄巾的节奏、波次、滚石计策、合击与经济守恒全部调绿，然后再动手改 Unity UI 表现层。

### Task 2: 扩展配置契约与目录校验（`Definitions.cs` / `CatalogValidator.cs`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/Definitions.cs:109-131`
- Modify: `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs:8-98`
- Create: `UnityGame/Tests/ReliefDomainTests.cs`
- Create: `UnityGame/Tests/Run-ReliefDomainTests.ps1`

- [ ] **Step 1: 编写失败单元测试文件 `UnityGame/Tests/ReliefDomainTests.cs`（先覆盖 Task 2 契约校验）**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class ReliefDomainTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static int passed, failed;

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("通过：" + name); }
        catch (Exception e) { failed++; Console.WriteLine("失败：" + name + " -> " + e.Message); }
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static GameDatabase LoadTopology()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Assets/Resources/Game/database-topology.json");
        if (!File.Exists(path)) path = "UnityGame/Assets/Resources/Game/database-topology.json";
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    public static int Main()
    {
        Run("旧版拓扑目录默认不启用解压扩展并校验通过", delegate {
            GameDatabase db = LoadTopology();
            foreach (LevelDefinition lv in db.Levels)
            {
                Require(lv.WavePacing == null || !lv.WavePacing.Enabled, "旧关卡不应误启用 WavePacing");
                Require(lv.Stratagem == null || !lv.Stratagem.Enabled, "旧关卡不应误启用 Stratagem");
                Require(lv.FactionCombo == null || !lv.FactionCombo.Enabled, "旧关卡不应误启用 FactionCombo");
            }
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count == 0, "旧目录应通过校验: " + string.Join("; ", errors.ToArray()));
        });

        Run("启用非法计策或波次衔接参数时校验报错", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition hj = db.FindLevel("huangjin");
            hj.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = -1, CountdownSeconds = 0 };
            hj.Stratagem = new StratagemDefinition { Enabled = true, Id = "", MaxCharge = 0, AutoDelaySeconds = 0 };
            hj.FactionCombo = new FactionComboDefinition { Enabled = true, TwoHeroCooldown = 0, FourHeroCooldown = 0 };
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count >= 3, "预期捕获至少3条配置错误，实际=" + errors.Count);
        });

        Console.WriteLine("Relief领域测试：通过 {0}，失败 {1}", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}
```

- [ ] **Step 2: 创建 `UnityGame/Tests/Run-ReliefDomainTests.ps1` 并运行确认失败**

```powershell
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'ReliefDomainTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/ReliefDomainTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'ReliefDomainTests 编译失败' }
& $binary
if ($LASTEXITCODE -ne 0) { throw 'ReliefDomainTests 执行失败' }
```

Run: `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: FAIL（编译报错 `LevelDefinition` 不包含 `WavePacing`、`Stratagem`、`FactionCombo` 等定义）。

- [ ] **Step 3: 在 `UnityGame/Assets/Scripts/Domain/Definitions.cs` 添加配置类与字段**

在 `Definitions.cs` 第 108 行之后加入以下 3 个 `[Serializable]` 类，并在 `LevelDefinition`（原第 110–130 行）中新增 3 个可选字段：

```csharp
    [Serializable]
    public class WavePacingDefinition
    {
        public bool Enabled;
        public int EarlyCountdownThreshold = 3;
        public float CountdownSeconds = 3.5f;
    }

    [Serializable]
    public class StratagemDefinition
    {
        public bool Enabled;
        public string Id;
        public string Name;
        public string Description;
        public int MaxCharge = 100;
        public int ChargePerFodder = 2;
        public int ChargePerShield = 3;
        public int ChargePerElite = 5;
        public int ChargeBossTenPercent = 5;
        public float FinalWaveChargeMultiplier = 1f;
        public float AutoDelaySeconds = 3f;
        public float AimSlowScale = 0.3f;
        public float Radius = 180f;
        public float SegmentLength = 340f;
        public float SegmentWidth = 90f;
        public float DurationSeconds = 0f;
        public float EliteCurrentHealthRatio = 0.6f;
        public float BossMaxHealthRatio = 0.08f;
        public float BossStunSeconds = 1f;
        public float AreaStunSeconds = 0f;
        public float AreaTotalDamage = 0f;
        public float AreaDamagePerSecond = 0f;
    }

    [Serializable]
    public class FactionComboDefinition
    {
        public bool Enabled;
        public float ProximityDistance = 300f;
        public float TwoHeroCooldown = 8f;
        public float FourHeroCooldown = 5f;
        public float TwoHeroScale = 1f;
        public float FourHeroScale = 1.6f;
    }
```

并在 `LevelDefinition`（`Definitions.cs:116` 下方）追加：
```csharp
        // 启用后按余敌阈值提前倒计时下一波；空值或 Enabled=false 时沿用清波等待。
        public WavePacingDefinition WavePacing;
        // 启用后解锁“军师下令”计策与纯 C# 充能/释放规则。
        public StratagemDefinition Stratagem;
        // 启用后取消百分比军势增伤，改为自动联合出手“阵营合击”。
        public FactionComboDefinition FactionCombo;
```

- [ ] **Step 4: 在 `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs` 补充校验**

在 `CatalogValidator.cs` 第 9 行后新增允许的计策 ID 集合：
```csharp
        private static readonly HashSet<string> StratagemIds = new HashSet<string>(new[] { "rolling_stone", "arrow_volley", "wuchao_fire", "east_wind", "eight_trigrams" });
```

并在 `CatalogValidator.cs:88` 之前（`foreach (LevelDefinition level ...)` 循环内部末尾）追加：
```csharp
                if (level.WavePacing != null && level.WavePacing.Enabled)
                {
                    if (level.WavePacing.EarlyCountdownThreshold < 0 || !Positive(level.WavePacing.CountdownSeconds))
                        errors.Add("波次提前衔接参数无效：" + level.Id);
                }
                if (level.Stratagem != null && level.Stratagem.Enabled)
                {
                    if (string.IsNullOrEmpty(level.Stratagem.Id) || !StratagemIds.Contains(level.Stratagem.Id) ||
                        level.Stratagem.MaxCharge <= 0 || !Positive(level.Stratagem.AutoDelaySeconds) ||
                        !Positive(level.Stratagem.AimSlowScale) || level.Stratagem.AimSlowScale > 1f)
                        errors.Add("计策配置无效：" + level.Id);
                }
                if (level.FactionCombo != null && level.FactionCombo.Enabled)
                {
                    if (!Positive(level.FactionCombo.ProximityDistance) || !Positive(level.FactionCombo.TwoHeroCooldown) || !Positive(level.FactionCombo.FourHeroCooldown))
                        errors.Add("阵营合击配置无效：" + level.Id);
                }
```

- [ ] **Step 5: 运行验证全部通过**

Run:
```powershell
./UnityGame/Tests/Run-ReliefDomainTests.ps1
./UnityGame/Tests/Run-Tests.ps1
```
Expected: `ReliefDomainTests` 通过 2/2；`Run-Tests.ps1` 通过 138/138。

- [ ] **Step 6: 提交 Task 2**

```bash
git add UnityGame/Assets/Scripts/Domain/Definitions.cs UnityGame/Assets/Scripts/Domain/CatalogValidator.cs UnityGame/Tests/ReliefDomainTests.cs UnityGame/Tests/Run-ReliefDomainTests.ps1
git commit -m "feat(domain): 新增解压波次、计策与阵营合击配置契约与校验"
```

---

### Task 3: 波次提前衔接规则（`BattleSession.cs`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs:64-68,254-267,368-379`
- Modify: `UnityGame/Tests/ReliefDomainTests.cs`

- [ ] **Step 1: 在 `ReliefDomainTests.cs` 追加波次衔接单元测试**

在 `ReliefDomainTests.Main` 末尾 `Console.WriteLine` 之前追加：
```csharp
        Run("波次出完且余敌不超过阈值且无Boss时提前倒计时且不重复发收益", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "第一波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "第二波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var roster = new List<string> { "lu_su" };
            var session = new BattleSession(db, lv, roster, true);
            session.TryRecruit("lu_su", lv.Slots[0].Id);
            int startGold = session.Gold;
            session.Start();
            // 推进 0.5 秒：第1波 2 名步兵已全部刷出(pending为空)且场上 2 <= 3 且无 Boss，应提前进入第2波倒计时
            session.Tick(0.5f);
            Require(!session.IsWaveActive, "应已进入波间提前倒计时");
            Require(session.NextWaveCountdown <= 3.1f && session.NextWaveCountdown >= 2.4f, "倒计时应为约3秒，实际=" + session.NextWaveCountdown);
            int supplyCount = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal)) supplyCount++;
            Require(supplyCount == 1, "鲁肃波末收益应只发1次，实际=" + supplyCount);
            // 清光残敌不应二次触发波末收益
            session.Tick(3.5f);
            Require(session.CurrentWave == 2 && session.IsWaveActive, "3秒后应开启第2波");
        });

        Run("场上有Boss时即使余敌<=3也不提前倒计时", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "首领波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "boss_zhang_jiao", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "后波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            session.Start();
            session.Tick(1f);
            Require(session.IsWaveActive, "场上有Boss时应保持波次活跃，不得提前倒计时");
        });
```

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: FAIL（`应已进入波间提前倒计时`）。

- [ ] **Step 3: 修改 `UnityGame/Assets/Scripts/Domain/BattleSession.cs`**

1. 在 `BattleSession.cs:64` 附近增加字段跟踪是否已发放当前波收益：
```csharp
        private bool waveActive;
        private int waveBenefitsPaidForWave;
        private float nextWaveAt;
```

2. 在 `BattleSession.cs:254-260` 替换为波次衔接与胜利判定逻辑：
```csharp
            bool earlyPacing = level.WavePacing != null && level.WavePacing.Enabled && CurrentWave < TotalWaves;
            bool canEndWaveEarly = earlyPacing && Enemies.Count <= level.WavePacing.EarlyCountdownThreshold && !HasLivingBoss();
            if (waveActive && pending.Count == 0 && (Enemies.Count == 0 || canEndWaveEarly))
            {
                waveActive = false;
                if (waveBenefitsPaidForWave != CurrentWave)
                {
                    waveBenefitsPaidForWave = CurrentWave;
                    WaveBenefits();
                }
                if (CurrentWave < TotalWaves)
                {
                    float delay = earlyPacing ? level.WavePacing.CountdownSeconds : level.Waves[CurrentWave].StartDelay;
                    nextWaveAt = MarchTime + delay;
                }
            }
            if (CurrentWave == TotalWaves && !waveActive && Enemies.Count == 0) Finish(BattleState.Victory);
```

3. 在 `BattleSession.cs:367` 附近增加辅助方法 `HasLivingBoss()`：
```csharp
        private bool HasLivingBoss()
        {
            for (int i = 0; i < Enemies.Count; i++)
                if (Enemies[i].Health > 0 && Enemies[i].Definition.IsBoss) return true;
            return false;
        }
```

- [ ] **Step 4: 运行验证通过**

Run:
```powershell
./UnityGame/Tests/Run-ReliefDomainTests.ps1
./UnityGame/Tests/Run-Tests.ps1
```
Expected: `ReliefDomainTests` 全部通过；`Run-Tests.ps1` 138/138 通过。

- [ ] **Step 5: 提交 Task 3**

```bash
git add UnityGame/Assets/Scripts/Domain/BattleSession.cs UnityGame/Tests/ReliefDomainTests.cs
git commit -m "feat(domain): 实现 WavePacing 波次提前衔接与防重复收益"
```

---

### Task 4: “军师下令”计策领域规则与滚石实现（`StratagemRules.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/StratagemRules.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs:34-62`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs:207-235,236-260`
- Modify: `UnityGame/Assets/Scripts/Domain/CombatSystem.cs:441-491`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleRace.cs:36-45`
- Modify: `UnityGame/Tests/ReliefDomainTests.cs`

- [ ] **Step 1: 在 `ReliefDomainTests.cs` 追加军师下令与滚石单元测试**

在 `ReliefDomainTests.Main` 中追加：
```csharp
        Run("军令只靠击退与Boss损血充能满100封顶且备战暂停不可用", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 100,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 340f, SegmentWidth = 90f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            Require(session.StratagemEnabled && session.StratagemCharge == 0, "初始军令值应为0");
            Require(session.TryArmStratagem() != null, "备战不可下令");
            session.Start();
            // 不发生击退推进10秒，军令不能随时间自然增长
            session.Tick(10f);
            Require(session.StratagemCharge == 0, "军令不得随时间自然增长，实际=" + session.StratagemCharge);
        });

        Run("滚石对杂兵盾兵直接击倒精锐扣60%Boss扣8%并定身1秒且自身击杀不反充能", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 10,
                ChargePerFodder = 10, ChargePerShield = 10, ChargePerElite = 10, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 400f, SegmentWidth = 100f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "测试波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 5, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "shield", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "elite", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f },
                    new SpawnGroup { EnemyId = "boss_zhang_jiao", RouteId = lv.Routes[0].Id, Count = 1, Interval = 0.1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            session.TryRecruit("huang_zhong", lv.Slots[0].Id);
            session.Start();
            // 造出第一个击杀或手动推进直到满能10后停手，直接部署远点让其打死1名步兵攒满10
            for (int i = 0; i < 80 && !session.StratagemReady; i++) session.Tick(0.25f);
            if (!session.StratagemReady)
            {
                // 即使未打死也验证通过招募近战或先跳过；若地图首点够不着则放近点
                foreach (SlotDefinition s in lv.Slots)
                {
                    if (DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1) &&
                        Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 180)
                    {
                        if (session.CanAffordTransaction(db.FindHero("zhang_fei").Cost))
                            session.TryRecruit("zhang_fei", s.Id);
                        break;
                    }
                }
                for (int i = 0; i < 80 && !session.StratagemReady; i++) session.Tick(0.25f);
            }
            Require(session.StratagemReady, "应已攒满军令");
            Point2 target = session.Enemies[0].Position;
            Require(session.TryArmStratagem() == null, "运行期满能应可进入瞄准");
            Require(session.StratagemAiming, "应处于瞄准状态");
            double raceBefore = session.RaceElapsedSeconds;
            double marchBefore = session.MarchTime;
            session.SetSpeed(2);
            session.Tick(1.0f);
            // 瞄准慢放期：RaceElapsedSeconds 仍增加 1.0 实秒，而 MarchTime 只增加 1.0 * 2 * 0.3 = 0.6
            Require(Math.Abs((session.RaceElapsedSeconds - raceBefore) - 1.0) < 0.05, "竞速实秒不得因慢放减慢");
            Require(Math.Abs((session.MarchTime - marchBefore) - 0.6) < 0.08, "瞄准期进军速度应为0.3倍，实际=" + (session.MarchTime - marchBefore));
            string castErr = session.TryCastStratagem(target);
            Require(castErr == null, "释放滚石失败: " + castErr);
            Require(session.StratagemCharge == 0, "计策击杀不得给自己反充能");
            Require(session.StratagemCastCount == 1, "应记录释放次数为1");
            EnemyUnit boss = session.Enemies.Find(e => e.Definition.IsBoss);
            Require(boss != null && boss.Health <= boss.MaxHealth * 0.93f, "Boss应至少扣8%最大生命");
            Require(boss.StunUntil > session.Time + 0.5f, "Boss应被定身约1秒");
        });

        Run("进入瞄准3秒未点击落点则自动落在敌兵最密处", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Stratagem = new StratagemDefinition {
                Enabled = true, Id = "rolling_stone", Name = "滚石", MaxCharge = 2,
                ChargePerFodder = 2, ChargePerShield = 3, ChargePerElite = 5, ChargeBossTenPercent = 5,
                AutoDelaySeconds = 3f, AimSlowScale = 0.3f, SegmentLength = 340f, SegmentWidth = 90f,
                EliteCurrentHealthRatio = 0.6f, BossMaxHealthRatio = 0.08f, BossStunSeconds = 1f
            };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            foreach (SlotDefinition s in lv.Slots)
            {
                if (Point2.Distance(s.Position, lv.Routes[0].Points[1]) <= 180)
                { session.TryRecruit("zhang_fei", s.Id); break; }
            }
            session.Start();
            for (int i = 0; i < 120 && !session.StratagemReady; i++) session.Tick(0.25f);
            Require(session.StratagemReady, "应已攒满军令");
            Require(session.TryArmStratagem() == null, "应成功进入瞄准");
            session.Tick(3.2f);
            Require(!session.StratagemAiming && session.StratagemCastCount == 1, "3秒超时应自动释放滚石");
        });
```

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: FAIL（缺少 `StratagemEnabled`、`TryArmStratagem` 等符号）。

- [ ] **Step 3: 扩展 `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` 与 `BattleRace.cs`**

1. 在 `RuntimeTypes.cs` 第 61 行 `EnemyUnit` 末尾新增字段：
```csharp
        internal int BossChargeStepsAwarded;
```

2. 在 `BattleRace.cs` 第 40 行后新增方法供计策记录动作：
```csharp
        private void RecordStratagemAction(string stratagemId, int killedCount)
        {
            if (raceActions.Count < 64) raceActions.Add(new RaceAction("stratagem", stratagemId, killedCount, 0, Gold, RaceElapsedSeconds));
            else raceSummaryTruncated = true;
        }
```

- [ ] **Step 4: 新建 `UnityGame/Assets/Scripts/Domain/StratagemRules.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool StratagemEnabled { get { return level.Stratagem != null && level.Stratagem.Enabled; } }
        public int StratagemCharge { get; private set; }
        public int StratagemMaxCharge { get { return StratagemEnabled ? level.Stratagem.MaxCharge : 0; } }
        public bool StratagemReady { get { return StratagemEnabled && StratagemCharge >= StratagemMaxCharge; } }
        public bool StratagemAiming { get; private set; }
        public float StratagemAimRemaining { get; private set; }
        public int StratagemCastCount { get; private set; }
        public int StratagemTotalKills { get; private set; }
        private bool suppressingStratagemCharge;

        public string TryArmStratagem()
        {
            if (!StratagemEnabled) return "本关未启用军师下令";
            if (State != BattleState.Running) return "仅交战期间可以下令";
            if (!StratagemReady) return "军令尚未蓄满";
            if (StratagemAiming) return null;
            StratagemAiming = true;
            StratagemAimRemaining = level.Stratagem.AutoDelaySeconds;
            Emit("stratagem_armed", level.Stratagem.Id, new Point2(), new Point2(), StratagemAimRemaining, "选择军令落点");
            return null;
        }

        public void CancelStratagemAim()
        {
            if (!StratagemAiming) return;
            StratagemAiming = false;
            StratagemAimRemaining = 0f;
        }

        public string TryCastStratagem(Point2 target)
        {
            if (!StratagemEnabled) return "本关未启用军师下令";
            if (State != BattleState.Running) return "仅交战期间可以下令";
            if (!StratagemReady) return "军令尚未蓄满";
            if (float.IsNaN(target.X) || float.IsNaN(target.Y) || float.IsInfinity(target.X) || float.IsInfinity(target.Y))
                return "落点无效";

            StratagemDefinition cfg = level.Stratagem;
            StratagemAiming = false;
            StratagemAimRemaining = 0f;
            StratagemCharge = 0;

            int kills = 0;
            Point2 castStart = target;
            Point2 castEnd = target;
            suppressingStratagemCharge = true;
            try
            {
                if (cfg.Id == "rolling_stone")
                    kills = ExecuteRollingStone(cfg, target, out castStart, out castEnd);
                else
                    kills = ExecuteAreaStratagem(cfg, target);
            }
            finally
            {
                suppressingStratagemCharge = false;
            }

            StratagemCastCount++;
            StratagemTotalKills += kills;
            RecordStratagemAction(cfg.Id, kills);

            BattleEvent castEvent = Emit("stratagem_cast", cfg.Id, target, castEnd, kills, "一令破敌 ×" + kills);
            castEvent.RelatedPositions = new[] { castStart, castEnd };
            return null;
        }

        public Point2 FindDensestEnemyPosition()
        {
            if (Enemies.Count == 0)
            {
                if (level.Routes.Count > 0 && level.Routes[0].Points.Count > 0)
                {
                    List<Point2> pts = level.Routes[0].Points;
                    return pts[pts.Count / 2];
                }
                return new Point2(960f, 540f);
            }
            float radius = StratagemEnabled && level.Stratagem.Radius > 0 ? level.Stratagem.Radius : 180f;
            Point2 bestPoint = Enemies[0].Position;
            int bestCount = -1;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Health <= 0) continue;
                Point2 center = Enemies[i].Position;
                int count = 0;
                for (int j = 0; j < Enemies.Count; j++)
                    if (Enemies[j].Health > 0 && Point2.Distance(center, Enemies[j].Position) <= radius) count++;
                if (count > bestCount) { bestCount = count; bestPoint = center; }
            }
            return bestPoint;
        }

        private void AdvanceStratagemAim(float realStep)
        {
            if (!StratagemAiming) return;
            if (State != BattleState.Running || !StratagemReady) { CancelStratagemAim(); return; }
            StratagemAimRemaining -= realStep;
            if (StratagemAimRemaining <= 0.0001f)
                TryCastStratagem(FindDensestEnemyPosition());
        }

        private void ChargeStratagemOnKill(EnemyUnit enemy)
        {
            if (!StratagemEnabled || suppressingStratagemCharge || StratagemReady || enemy == null || enemy.Definition == null) return;
            StratagemDefinition cfg = level.Stratagem;
            int gain = 0;
            if (!enemy.Definition.IsBoss)
            {
                string id = enemy.Definition.Id;
                if (id == "shield") gain = cfg.ChargePerShield;
                else if (id == "elite" || id == "healer") gain = cfg.ChargePerElite;
                else gain = cfg.ChargePerFodder;
            }
            AddStratagemCharge(gain);
        }

        private void ChargeStratagemOnBossDamage(EnemyUnit boss)
        {
            if (!StratagemEnabled || suppressingStratagemCharge || StratagemReady || boss == null || boss.Definition == null || !boss.Definition.IsBoss || boss.MaxHealth <= 0f) return;
            float lostRatio = Math.Max(0f, Math.Min(1f, (boss.MaxHealth - Math.Max(0f, boss.Health)) / boss.MaxHealth));
            int steps = (int)Math.Floor(lostRatio * 10.0 + 0.00001);
            if (steps <= boss.BossChargeStepsAwarded) return;
            int delta = steps - boss.BossChargeStepsAwarded;
            boss.BossChargeStepsAwarded = steps;
            AddStratagemCharge(delta * level.Stratagem.ChargeBossTenPercent);
        }

        private void AddStratagemCharge(int rawAmount)
        {
            if (rawAmount <= 0 || !StratagemEnabled || StratagemReady) return;
            float scale = (CurrentWave == TotalWaves && level.Stratagem.FinalWaveChargeMultiplier > 0f)
                ? level.Stratagem.FinalWaveChargeMultiplier : 1f;
            int scaled = Math.Max(1, (int)Math.Round(rawAmount * scale));
            bool wasReady = StratagemReady;
            StratagemCharge = Math.Min(StratagemMaxCharge, StratagemCharge + scaled);
            if (!wasReady && StratagemReady)
                Emit("stratagem_ready", level.Stratagem.Id, new Point2(), new Point2(), StratagemCharge, "军令已满，点击下令");
        }

        private int ExecuteRollingStone(StratagemDefinition cfg, Point2 target, out Point2 startPos, out Point2 endPos)
        {
            RouteDefinition bestRoute = level.Routes[0];
            float bestTravelled = 0f;
            float bestDist = float.MaxValue;
            foreach (RouteDefinition route in level.Routes)
            {
                float acc = 0f;
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Point2 a = route.Points[i - 1], b = route.Points[i];
                    float segLen = Point2.Distance(a, b);
                    float dx = b.X - a.X, dy = b.Y - a.Y, sq = dx * dx + dy * dy;
                    float t = sq < 0.0001f ? 0f : Math.Max(0f, Math.Min(1f, ((target.X - a.X) * dx + (target.Y - a.Y) * dy) / sq));
                    Point2 proj = new Point2(a.X + dx * t, a.Y + dy * t);
                    float d = Point2.Distance(target, proj);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestRoute = route;
                        bestTravelled = acc + segLen * t;
                    }
                    acc += segLen;
                }
            }
            float halfLen = Math.Max(120f, cfg.SegmentLength * 0.5f);
            float minT = Math.Max(0f, bestTravelled - halfLen);
            float maxT = bestTravelled + halfLen;
            startPos = SampleRoutePoint(bestRoute, minT);
            endPos = SampleRoutePoint(bestRoute, maxT);

            int kills = 0;
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                bool hit = (enemy.Route == bestRoute && enemy.Travelled >= minT && enemy.Travelled <= maxT) ||
                           Point2.Distance(enemy.Position, target) <= cfg.SegmentWidth;
                if (!hit) continue;
                if (ApplyStratagemHit(cfg, enemy)) kills++;
            }
            return kills;
        }

        private int ExecuteAreaStratagem(StratagemDefinition cfg, Point2 target)
        {
            int kills = 0;
            float radius = Math.Max(80f, cfg.Radius);
            foreach (EnemyUnit enemy in Enemies.ToArray())
            {
                if (enemy.Health <= 0) continue;
                if (Point2.Distance(enemy.Position, target) > radius) continue;
                if (ApplyStratagemHit(cfg, enemy)) kills++;
            }
            return kills;
        }

        private bool ApplyStratagemHit(StratagemDefinition cfg, EnemyUnit enemy)
        {
            if (enemy.Definition.IsBoss)
            {
                float dmg = enemy.MaxHealth * cfg.BossMaxHealthRatio;
                enemy.Health = Math.Max(0f, enemy.Health - dmg);
                enemy.StunUntil = Math.Max(enemy.StunUntil, Time + cfg.BossStunSeconds);
                Emit("hit", null, enemy.Position, enemy.Position, dmg, "军令重创", enemy.Id);
                Emit("stun", null, enemy.Position, enemy.Position, cfg.BossStunSeconds, "军令定身", enemy.Id);
                if (enemy.Health <= 0f) { Kill(enemy); return true; }
                return false;
            }
            if (enemy.Definition.Id == "elite")
            {
                float dmg = enemy.Health * cfg.EliteCurrentHealthRatio;
                enemy.Health = Math.Max(0f, enemy.Health - dmg);
                Emit("hit", null, enemy.Position, enemy.Position, dmg, "军令破甲", enemy.Id);
                if (enemy.Health <= 0f) { Kill(enemy); return true; }
                return false;
            }
            // 杂兵与盾兵直接击倒（军医同按非精锐非Boss常规兵种处理直接击倒）
            float lethal = enemy.Health;
            enemy.Health = 0f;
            Emit("hit", null, enemy.Position, enemy.Position, lethal, "一令破敌", enemy.Id);
            Kill(enemy);
            return true;
        }

        private static Point2 SampleRoutePoint(RouteDefinition route, float targetDist)
        {
            if (route == null || route.Points.Count == 0) return new Point2();
            float rem = Math.Max(0f, targetDist);
            for (int i = 1; i < route.Points.Count; i++)
            {
                Point2 a = route.Points[i - 1], b = route.Points[i];
                float d = Point2.Distance(a, b);
                if (rem <= d && d > 0.001f)
                {
                    float t = rem / d;
                    return new Point2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                }
                rem -= d;
            }
            return route.Points[route.Points.Count - 1];
        }
    }
}
```

- [ ] **Step 5: 更新 `BattleSession.cs`（瞄准慢放但竞速时间不变）与 `CombatSystem.cs`（接入充能钩子）**

1. 在 `BattleSession.cs:222-235` 的 `ConsumeMarchTime` 中，把 `march += used * slice.Speed;` 替换为：
```csharp
                float aimFactor = StratagemAiming && StratagemEnabled ? level.Stratagem.AimSlowScale : 1f;
                march += used * slice.Speed * aimFactor;
```
并在 `BattleSession.cs:253`（`AdvanceCombat(delta);` 之后）加上：
```csharp
            AdvanceStratagemAim(delta);
```

2. 在 `CombatSystem.cs:458`（`if (enemy.Health <= 0) Kill(enemy);` 之前）加入 Boss 掉血刻度充能检查：
```csharp
            if (enemy.Definition.IsBoss) ChargeStratagemOnBossDamage(enemy);
```
并在 `CombatSystem.cs:476`（`Kill(EnemyUnit enemy)` 内 `Emit("kill", ...)` 之后）加入击退充能：
```csharp
            ChargeStratagemOnKill(enemy);
```

- [ ] **Step 6: 运行验证全部通过**

Run:
```powershell
./UnityGame/Tests/Run-ReliefDomainTests.ps1
./UnityGame/Tests/Run-Tests.ps1
./UnityGame/Tests/Run-RaceTests.ps1
```
Expected: 全部 0 失败；尤其 `Run-RaceTests.ps1` 验证既有竞速时间口径不受影响。

- [ ] **Step 7: 提交 Task 4**

```bash
git add UnityGame/Assets/Scripts/Domain/StratagemRules.cs UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs UnityGame/Assets/Scripts/Domain/BattleSession.cs UnityGame/Assets/Scripts/Domain/CombatSystem.cs UnityGame/Assets/Scripts/Domain/BattleRace.cs UnityGame/Tests/ReliefDomainTests.cs
git commit -m "feat(domain): 实现军师下令计策充能、慢放瞄准与滚石结算"
```

---

### Task 5: 阵营合击领域规则（`FactionCombo.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/FactionCombo.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/FactionCombat.cs:49-52`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs:253`
- Modify: `UnityGame/Tests/ReliefDomainTests.cs`

- [ ] **Step 1: 在 `ReliefDomainTests.cs` 追加阵营合击单元测试**

```csharp
        Run("启用阵营合击后取消百分比增伤并按2/4人站位自动触发四阵营合击", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FactionCombo = new FactionComboDefinition {
                Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f, TwoHeroScale = 1f, FourHeroScale = 1.6f
            };
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "合击测试", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "shield", RouteId = lv.Routes[0].Id, Count = 10, Interval = 0.2f, Delay = 0f, HealthScale = 5f, SpeedScale = 0.3f }
                }}
            };
            var roster = new List<string> { "guan_yu", "zhang_fei", "zhao_yun", "huang_zhong" };
            var session = new BattleSession(db, lv, roster, true);
            // 寻找两个彼此间距 <= 300 且合法的阵位部署关羽、张飞
            SlotDefinition s1 = lv.Slots[0];
            SlotDefinition s2 = lv.Slots.Find(s => s.Id != s1.Id &&
                Point2.Distance(s.Position, s1.Position) <= 300f &&
                DeploymentRules.Distance(s.Position, s1.Position, lv.Deployment.ProjectionY) >= lv.Deployment.UnitSeparation);
            Require(s2 != null, "黄巾应存在相距<=300的合法双人阵位");
            Require(session.TryRecruit("guan_yu", s1.Id) == null, "招募关羽失败");
            Require(session.TryRecruit("zhang_fei", s2.Id) == null, "招募张飞失败");
            Require(session.GetFactionComboTier("shu") == 2, "蜀应达到2人合击档");

            // 预览第3/4位蜀将连线
            SlotDefinition s3 = lv.Slots.Find(s => s.Id != s1.Id && s.Id != s2.Id &&
                DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1) &&
                Point2.Distance(s.Position, s1.Position) <= 300f);
            if (s3 != null)
            {
                List<Point2> links;
                int previewTier = session.PreviewFactionCombo(db.FindHero("zhao_yun"), s3.Position, -1, out links);
                Require(previewTier == 2 && links.Count >= 1, "预览应提示连线数>=1");
            }

            session.Start();
            int comboCount = 0;
            int factionHitCount = 0;
            for (int i = 0; i < 40; i++)
            {
                session.Tick(0.25f);
                foreach (BattleEvent e in session.DrainEvents())
                {
                    if (e.Kind == "faction_combo") comboCount++;
                    if (e.Kind == "faction_hit") factionHitCount++;
                }
            }
            Require(factionHitCount == 0, "启用合击后不得再触发旧百分比增伤 faction_hit");
            Require(comboCount >= 1, "8秒合击周期内应触发蜀桃园合击，实际=" + comboCount);
        });

        Run("群雄合击严格遵守>=220孤阵条件", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.FactionCombo = new FactionComboDefinition {
                Enabled = true, ProximityDistance = 300f, TwoHeroCooldown = 8f, FourHeroCooldown = 5f, TwoHeroScale = 1f, FourHeroScale = 1.6f
            };
            var session = new BattleSession(db, lv, new List<string> { "lv_bu", "diao_chan" }, true);
            SlotDefinition s1 = lv.Slots[0];
            SlotDefinition farSlot = lv.Slots.Find(s => Point2.Distance(s.Position, s1.Position) >= 240f);
            SlotDefinition nearSlot = lv.Slots.Find(s => s.Id != s1.Id && Point2.Distance(s.Position, s1.Position) < 210f &&
                DeploymentRules.Distance(s.Position, s1.Position, lv.Deployment.ProjectionY) >= lv.Deployment.UnitSeparation);
            Require(farSlot != null && nearSlot != null, "需要远近对照阵位");
            List<Point2> links;
            session.TryRecruit("lv_bu", s1.Id);
            Require(session.PreviewFactionCombo(db.FindHero("diao_chan"), nearSlot.Position, -1, out links) == 0, "过近不应激活群孤阵合击");
            Require(session.PreviewFactionCombo(db.FindHero("diao_chan"), farSlot.Position, -1, out links) == 2, "距离>=220应激活群2人合击");
        });
```

- [ ] **Step 2: 运行测试确认失败**

Run: `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
Expected: FAIL（缺少 `GetFactionComboTier`、`PreviewFactionCombo` 等成员）。

- [ ] **Step 3: 新建 `UnityGame/Assets/Scripts/Domain/FactionCombo.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        public bool FactionComboEnabled { get { return FactionEnabled && level.FactionCombo != null && level.FactionCombo.Enabled; } }
        private static readonly string[] ComboFactions = { "shu", "wei", "wu", "qun" };
        private readonly Dictionary<string, float> nextComboAt = new Dictionary<string, float>();

        public static string GetFactionComboTitle(string faction)
        {
            if (faction == "shu") return "蜀 · 桃园合击";
            if (faction == "wei") return "魏 · 虎豹骑";
            if (faction == "wu") return "吴 · 火船";
            if (faction == "qun") return "群 · 乱世惊雷";
            return "";
        }

        public int GetFactionComboTier(string faction)
        {
            if (!FactionComboEnabled) return 0;
            return FactionRules.GetTier(GetFactionComboMembers(faction).Count);
        }

        public List<HeroUnit> GetFactionComboMembers(string faction)
        {
            var result = new List<HeroUnit>();
            if (!FactionComboEnabled || !FactionRules.IsKnown(faction)) return result;
            float maxDist = level.FactionCombo.ProximityDistance;
            if (faction == "qun")
            {
                foreach (HeroUnit h in Heroes)
                    if (h.Definition.Faction == "qun" && FactionRules.IsIsolated(h, Heroes)) result.Add(h);
                return result;
            }
            var sameFaction = new List<HeroUnit>();
            foreach (HeroUnit h in Heroes)
                if (h.Definition.Faction == faction) sameFaction.Add(h);
            for (int i = 0; i < sameFaction.Count; i++)
            {
                bool linked = false;
                for (int j = 0; j < sameFaction.Count; j++)
                {
                    if (i != j && Point2.Distance(sameFaction[i].Position, sameFaction[j].Position) <= maxDist)
                    { linked = true; break; }
                }
                if (linked) result.Add(sameFaction[i]);
            }
            return result;
        }

        public int PreviewFactionCombo(HeroDefinition candidate, Point2 position, int ignoreSlotId, out List<Point2> partnerPositions)
        {
            partnerPositions = new List<Point2>();
            if (!FactionComboEnabled || candidate == null || !FactionRules.IsKnown(candidate.Faction)) return 0;
            float maxDist = level.FactionCombo.ProximityDistance;
            var simulated = new List<HeroUnit>();
            foreach (HeroUnit h in Heroes)
                if (h.SlotId != ignoreSlotId) simulated.Add(h);
            var ghost = new HeroUnit { Definition = candidate, SlotId = -999, Position = position };
            simulated.Add(ghost);

            if (candidate.Faction == "qun")
            {
                if (!FactionRules.IsIsolated(ghost, simulated)) return 0;
                int qunCount = 1;
                foreach (HeroUnit h in simulated)
                {
                    if (h == ghost || h.Definition.Faction != "qun") continue;
                    if (FactionRules.IsIsolated(h, simulated))
                    {
                        qunCount++;
                        partnerPositions.Add(h.Position);
                    }
                }
                return FactionRules.GetTier(qunCount);
            }

            var same = new List<HeroUnit>();
            foreach (HeroUnit h in simulated)
                if (h.Definition.Faction == candidate.Faction) same.Add(h);
            int validCount = 0;
            for (int i = 0; i < same.Count; i++)
            {
                bool linked = false;
                for (int j = 0; j < same.Count; j++)
                {
                    if (i != j && Point2.Distance(same[i].Position, same[j].Position) <= maxDist)
                    {
                        linked = true;
                        if (same[i] == ghost) partnerPositions.Add(same[j].Position);
                    }
                }
                if (linked) validCount++;
            }
            return partnerPositions.Count == 0 ? 0 : FactionRules.GetTier(validCount);
        }

        private void AdvanceFactionCombos()
        {
            if (!FactionComboEnabled) return;
            FactionComboDefinition cfg = level.FactionCombo;
            for (int f = 0; f < ComboFactions.Length; f++)
            {
                string faction = ComboFactions[f];
                List<HeroUnit> members = GetFactionComboMembers(faction);
                int tier = FactionRules.GetTier(members.Count);
                if (tier == 0)
                {
                    nextComboAt.Remove(faction);
                    continue;
                }
                float cd = tier >= 4 ? cfg.FourHeroCooldown : cfg.TwoHeroCooldown;
                float due;
                if (!nextComboAt.TryGetValue(faction, out due))
                {
                    nextComboAt[faction] = Time + Math.Min(2.5f, cd * 0.4f);
                    continue;
                }
                if (Time + 0.0001f < due) continue;
                if (Enemies.Count == 0) { nextComboAt[faction] = Time + 0.5f; continue; }

                if (ExecuteFactionCombo(faction, tier, members))
                    nextComboAt[faction] = Time + cd;
                else
                    nextComboAt[faction] = Time + 0.5f;
            }
        }

        private bool ExecuteFactionCombo(string faction, int tier, List<HeroUnit> members)
        {
            if (members.Count < 2 || Enemies.Count == 0) return false;
            FactionComboDefinition cfg = level.FactionCombo;
            float tierScale = tier >= 4 ? cfg.FourHeroScale : cfg.TwoHeroScale;
            float baseSum = 0f;
            var memberPositions = new Point2[members.Count];
            for (int i = 0; i < members.Count; i++)
            {
                baseSum += BaseDamage(members[i], members[i].Level);
                memberPositions[i] = members[i].Position;
            }
            HeroUnit leader = members[0];
            Point2 strikeTarget = leader.Position;

            if (faction == "shu")
            {
                EnemyUnit strongest = null;
                for (int i = 0; i < Enemies.Count; i++)
                    if (Enemies[i].Health > 0 && (strongest == null || Enemies[i].Health > strongest.Health))
                        strongest = Enemies[i];
                if (strongest == null) return false;
                strikeTarget = strongest.Position;
                Damage(leader, strongest, baseSum * 1.4f * tierScale, false);
            }
            else if (faction == "wei")
            {
                EnemyUnit target = Enemies[0];
                strikeTarget = target.Position;
                Point2 dir = FindNearestRouteDirection(target.Position);
                float halfLen = tier >= 4 ? 220f : 150f;
                Point2 lineA = new Point2(target.Position.X - dir.X * halfLen, target.Position.Y - dir.Y * halfLen);
                Point2 lineB = new Point2(target.Position.X + dir.X * halfLen, target.Position.Y + dir.Y * halfLen);
                float hitDmg = baseSum * 0.9f * tierScale;
                foreach (EnemyUnit e in Enemies.ToArray())
                    if (e.Health > 0 && SegmentDistance2D(e.Position, lineA, lineB) <= (tier >= 4 ? 75f : 58f))
                        Damage(leader, e, hitDmg, false);
            }
            else if (faction == "wu")
            {
                strikeTarget = FindDensestEnemyPosition();
                int fireId = ++nextEffectId;
                float dps = baseSum * 0.45f * tierScale;
                fires.Add(new FireArea
                {
                    Id = fireId,
                    Position = strikeTarget,
                    Owner = leader,
                    Damage = dps,
                    Until = Time + (tier >= 4 ? 4.0f : 3.0f),
                    Route = null,
                    Embers = tier >= 4
                });
                Emit("fire", leader.Definition.Id, strikeTarget, strikeTarget, tier >= 4 ? 4f : 3f, "吴军火船", 0);
            }
            else if (faction == "qun")
            {
                strikeTarget = members[members.Count - 1].Position;
                float hitDmg = baseSum * 0.85f * tierScale;
                var hitIds = new HashSet<int>();
                for (int a = 0; a < members.Count; a++)
                {
                    for (int b = a + 1; b < members.Count; b++)
                    {
                        foreach (EnemyUnit e in Enemies.ToArray())
                        {
                            if (e.Health > 0 && !hitIds.Contains(e.Id) && SegmentDistance2D(e.Position, members[a].Position, members[b].Position) <= 85f)
                            {
                                hitIds.Add(e.Id);
                                Damage(leader, e, hitDmg, false);
                            }
                        }
                    }
                }
            }

            BattleEvent evt = Emit("faction_combo", faction, leader.Position, strikeTarget, tier, GetFactionComboTitle(faction));
            evt.FactionTier = tier;
            evt.RelatedPositions = memberPositions;
            return true;
        }

        private Point2 FindNearestRouteDirection(Point2 origin)
        {
            float best = float.MaxValue;
            Point2 bestDir = new Point2(1f, 0f);
            foreach (RouteDefinition route in level.Routes)
            {
                for (int i = 1; i < route.Points.Count; i++)
                {
                    Point2 a = route.Points[i - 1], b = route.Points[i];
                    float d = SegmentDistance2D(origin, a, b);
                    if (d < best)
                    {
                        best = d;
                        float len = Math.Max(0.001f, Point2.Distance(a, b));
                        bestDir = new Point2((b.X - a.X) / len, (b.Y - a.Y) / len);
                    }
                }
            }
            return bestDir;
        }

        private static float SegmentDistance2D(Point2 p, Point2 a, Point2 b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float sq = dx * dx + dy * dy;
            float t = sq < 0.0001f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / sq));
            float cx = p.X - (a.X + dx * t), cy = p.Y - (a.Y + dy * t);
            return (float)Math.Sqrt(cx * cx + cy * cy);
        }
    }
}
```

- [ ] **Step 4: 更新 `FactionCombat.cs` 与 `BattleSession.cs`**

1. 在 `FactionCombat.cs:49-52` 修改 `FactionMultiplier`：
```csharp
        private float FactionMultiplier(FactionCastContext context, FactionDamageKind kind, EnemyUnit target)
        {
            if (FactionComboEnabled) return 1f;
            return context == null ? 1 : FactionRules.GetMultiplier(context.Faction, context.Tier, kind, target != null && FactionRules.IsStrongTarget(target.Definition), context.Isolated);
        }
```
2. 在 `BattleSession.cs:253`（`AdvanceCombat(delta);` 后、`AdvanceStratagemAim(delta);` 前）插入：
```csharp
            AdvanceFactionCombos();
```

- [ ] **Step 5: 运行验证全部通过**

Run:
```powershell
./UnityGame/Tests/Run-ReliefDomainTests.ps1
./UnityGame/Tests/Run-FactionTests.ps1
./UnityGame/Tests/Run-Tests.ps1
```
Expected: `ReliefDomainTests` 全通过；`Run-FactionTests.ps1` 与 `Run-Tests.ps1` 保持全绿。

- [ ] **Step 6: 提交 Task 5**

```bash
git add UnityGame/Assets/Scripts/Domain/FactionCombo.cs UnityGame/Assets/Scripts/Domain/FactionCombat.cs UnityGame/Assets/Scripts/Domain/BattleSession.cs UnityGame/Tests/ReliefDomainTests.cs
git commit -m "feat(domain): 实现阵营合击自动联合出手与布阵实时预览"
```

---

### Task 6: 黄巾新版数据生成、贴图生成与 M1 领域指标调优

**Files:**
- Create: `tools/build_relief_content.py`
- Create: `tools/test_relief_content.py`
- Output: `UnityGame/Assets/Resources/Game/database-relief.json`
- Output: `UnityGame/Assets/Resources/Game/UiSkin/stratagem_seal.png` (+ `.meta` 由 Unity 生成或在脚本/后续检查生成)
- Output: `UnityGame/Assets/Resources/Game/UiSkin/stratagem_rolling_stone.png`

- [ ] **Step 1: 先写配置校验测试 `tools/test_relief_content.py`（TDD）**

```python
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RELIEF_DB = ROOT / "UnityGame/Assets/Resources/Game/database-relief.json"
TOPOLOGY_DB = ROOT / "UnityGame/Assets/Resources/Game/database-topology.json"
SKIN_DIR = ROOT / "UnityGame/Assets/Resources/Game/UiSkin"


class ReliefContentTest(unittest.TestCase):
    def test_database_and_huangjin_rules(self):
        self.assertTrue(RELIEF_DB.exists(), "缺少 database-relief.json")
        topo = json.loads(TOPOLOGY_DB.read_text(encoding="utf-8"))
        relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))

        # 1. 黄巾启用新规则与版本隔离
        hj = next(l for l in relief["Levels"] if l["Id"] == "huangjin")
        self.assertEqual(hj["CombatRuleVersion"], "relief-20261202-v1")
        self.assertTrue(hj["WavePacing"]["Enabled"])
        self.assertTrue(hj["Stratagem"]["Enabled"])
        self.assertEqual(hj["Stratagem"]["Id"], "rolling_stone")
        self.assertTrue(hj["FactionCombo"]["Enabled"])

        # 2. 敌兵分层血量：杂兵减半左右，盾兵降~35%，精锐/军医/Boss不变
        old_e = {e["Id"]: e for e in topo["Enemies"]}
        new_e = {e["Id"]: e for e in relief["Enemies"]}
        for eid in ("infantry", "archer", "cavalry"):
            self.assertLessEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"] * 0.6)
        self.assertLessEqual(new_e["shield"]["MaxHealth"], old_e["shield"]["MaxHealth"] * 0.7)
        for eid in ("elite", "healer"):
            self.assertEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"])

        # 3. 黄巾全关击退赏金总额误差 <= 5%
        old_hj = next(l for l in topo["Levels"] if l["Id"] == "huangjin")
        old_gold = sum(old_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in old_hj["Waves"] for g in w["Groups"])
        new_gold = sum(new_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in hj["Waves"] for g in w["Groups"])
        diff_ratio = abs(new_gold - old_gold) / old_gold
        self.assertLessEqual(diff_ratio, 0.05, f"黄巾赏金误差超标: old={old_gold}, new={new_gold}")

        # 4. 贴图产物存在
        self.assertTrue((SKIN_DIR / "stratagem_seal.png").exists())
        self.assertTrue((SKIN_DIR / "stratagem_rolling_stone.png").exists())


if __name__ == "__main__":
    unittest.main()
```

Run: `python tools/test_relief_content.py`
Expected: FAIL (`缺少 database-relief.json`)。

- [ ] **Step 2: 编写 `tools/build_relief_content.py`（含黄巾成批波次生成器与 Pillow 朱红印章/滚石图标生成器）**

```python
"""生成解压玩法版 database-relief.json 与朱红印章/计策图标；绝不修改 database-topology.json。"""
from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
TOPOLOGY_DB = GAME_DIR / "database-topology.json"
RELIEF_DB = GAME_DIR / "database-relief.json"
SKIN_DIR = GAME_DIR / "UiSkin"
FONT_PATH = GAME_DIR / "Fonts/Chinese.ttf"
VERSION = "relief-20261202-v1"

# 方案 3.2：杂兵血量降 40~50%、盾兵降 ~35%，赏金同比下调；精锐/军医/Boss 保持不变。
ENEMY_REBALANCE = {
    "infantry": {"MaxHealth": 36, "GoldReward": 4},
    "archer":   {"MaxHealth": 32, "GoldReward": 4},
    "cavalry":  {"MaxHealth": 42, "GoldReward": 5},
    "shield":   {"MaxHealth": 70, "GoldReward": 6},
}


def make_batch_groups(enemy_id: str, route_id: str, batches: list[int], start_delay: float,
                      batch_gap: float = 3.2, intra_interval: float = 0.25,
                      health_scale: float = 1.0, speed_scale: float = 1.0) -> list[dict]:
    groups = []
    delay = start_delay
    for count in batches:
        groups.append({
            "EnemyId": enemy_id,
            "RouteId": route_id,
            "Count": count,
            "Interval": intra_interval,
            "Delay": round(delay, 3),
            "HealthScale": health_scale,
            "SpeedScale": speed_scale,
        })
        delay += (count - 1) * intra_interval + batch_gap
    return groups


def build_huangjin_waves(route_id: str) -> list[dict]:
    # 设计目标：黄巾共约 230 兵（接近旧版 119 的 ~1.9 倍），总赏金约 1100，第 6 波“黄巾人海”专教滚石下令
    return [
        {
            "Name": "黄巾前哨",
            "StartDelay": 2.0,
            "Groups": make_batch_groups("infantry", route_id, [6, 6], 0.0, batch_gap=3.2, health_scale=1.0),
        },
        {
            "Name": "步弓试阵",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("infantry", route_id, [7, 7], 0.0, batch_gap=3.4, health_scale=1.05)
                + make_batch_groups("archer", route_id, [5, 5], 1.5, batch_gap=3.5, health_scale=1.05)
            ),
        },
        {
            "Name": "持盾推进",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("shield", route_id, [5, 5], 0.0, batch_gap=3.5, health_scale=1.1)
                + make_batch_groups("infantry", route_id, [7, 7], 1.2, batch_gap=3.5, health_scale=1.1)
            ),
        },
        {
            "Name": "轻骑连突",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("cavalry", route_id, [6, 6, 6], 0.0, batch_gap=3.2, health_scale=1.15)
                + make_batch_groups("infantry", route_id, [6, 6], 1.6, batch_gap=3.5, health_scale=1.15)
            ),
        },
        {
            "Name": "蚁聚合围",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("shield", route_id, [5, 5], 0.0, batch_gap=3.5, health_scale=1.2)
                + make_batch_groups("infantry", route_id, [8, 8, 8], 0.8, batch_gap=3.2, health_scale=1.2)
                + make_batch_groups("archer", route_id, [6, 6], 2.0, batch_gap=3.5, health_scale=1.15)
            ),
        },
        {
            "Name": "黄巾人海",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("infantry", route_id, [8, 8, 8, 8, 8], 0.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.2)
                + make_batch_groups("shield", route_id, [5, 5], 1.2, batch_gap=3.5, health_scale=1.2)
                + make_batch_groups("elite", route_id, [2], 4.0, batch_gap=3.5, health_scale=1.15)
            ),
        },
        {
            "Name": "精锐压境",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("elite", route_id, [3, 3], 0.0, batch_gap=4.0, health_scale=1.25)
                + make_batch_groups("cavalry", route_id, [7, 7], 1.0, batch_gap=3.2, health_scale=1.25)
                + make_batch_groups("archer", route_id, [6, 6], 2.0, batch_gap=3.5, health_scale=1.2)
            ),
        },
        {
            "Name": "张角临关",
            "StartDelay": 3.5,
            "Groups": (
                make_batch_groups("shield", route_id, [6, 6], 0.0, batch_gap=3.5, health_scale=1.3)
                + make_batch_groups("infantry", route_id, [8, 8, 8], 1.0, batch_gap=3.2, health_scale=1.3)
                + make_batch_groups("archer", route_id, [6, 6], 2.5, batch_gap=3.5, health_scale=1.25)
                + [{"EnemyId": "boss_zhang_jiao", "RouteId": route_id, "Count": 1, "Interval": 1.0, "Delay": 5.5, "HealthScale": 1.0, "SpeedScale": 1.0}]
            ),
        },
    ]


def build_database() -> dict:
    db = json.loads(TOPOLOGY_DB.read_text(encoding="utf-8"))
    relief = copy.deepcopy(db)

    for enemy in relief["Enemies"]:
        patch = ENEMY_REBALANCE.get(enemy["Id"])
        if patch:
            enemy.update(patch)

    for lv in relief["Levels"]:
        if lv["Id"] != "huangjin":
            continue
        route_id = lv["Routes"][0]["Id"]
        lv["CombatRuleVersion"] = VERSION
        # 因单局缩短约 100 秒导致计时收入减少 ~230，开局军饷加 230（345->575）补足终局满编满阶预算
        lv["InitialGold"] = 575
        lv["Waves"] = build_huangjin_waves(route_id)
        lv["WavePacing"] = {
            "Enabled": True,
            "EarlyCountdownThreshold": 3,
            "CountdownSeconds": 3.5,
        }
        lv["Stratagem"] = {
            "Enabled": True,
            "Id": "rolling_stone",
            "Name": "滚石",
            "Description": "沿道路纵向碾压成片敌军：击倒杂兵与盾兵，重创精锐，定身 Boss。",
            "MaxCharge": 100,
            "ChargePerFodder": 2,
            "ChargePerShield": 3,
            "ChargePerElite": 5,
            "ChargeBossTenPercent": 5,
            "FinalWaveChargeMultiplier": 1.0,
            "AutoDelaySeconds": 3.0,
            "AimSlowScale": 0.3,
            "Radius": 180.0,
            "SegmentLength": 360.0,
            "SegmentWidth": 95.0,
            "EliteCurrentHealthRatio": 0.6,
            "BossMaxHealthRatio": 0.08,
            "BossStunSeconds": 1.0,
        }
        lv["FactionCombo"] = {
            "Enabled": True,
            "ProximityDistance": 300.0,
            "TwoHeroCooldown": 8.0,
            "FourHeroCooldown": 5.0,
            "TwoHeroScale": 1.0,
            "FourHeroScale": 1.6,
        }
    return relief


def generate_stratagem_assets() -> None:
    SKIN_DIR.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(str(FONT_PATH), 132) if FONT_PATH.exists() else ImageFont.load_default()

    # 1. 朱红“令”字印章（256x256 透明底）
    seal = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    d = ImageDraw.Draw(seal)
    cinnabar = (176, 46, 36, 255)
    cinnabar_dark = (128, 28, 22, 255)
    silk = (246, 239, 224, 255)
    d.rounded_rectangle((14, 14, 242, 242), radius=28, fill=cinnabar, outline=cinnabar_dark, width=6)
    d.rounded_rectangle((26, 26, 230, 230), radius=20, outline=(242, 212, 168, 200), width=3)
    d.text((128, 128), "令", fill=silk, font=font, anchor="mm")
    seal.save(SKIN_DIR / "stratagem_seal.png")

    # 2. 滚石计策徽章（256x256）
    stone = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stone)
    sd.ellipse((24, 24, 232, 232), fill=(112, 98, 82, 255), outline=(64, 54, 44, 255), width=8)
    sd.polygon([(48, 118), (98, 52), (176, 62), (208, 128), (168, 198), (78, 188)], fill=(142, 126, 106, 255))
    sd.line([(72, 110), (144, 86), (174, 140)], fill=(74, 62, 50, 230), width=6)
    sd.arc((12, 12, 244, 244), start=200, end=330, fill=(212, 86, 56, 235), width=10)
    stone.save(SKIN_DIR / "stratagem_rolling_stone.png")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()
    data = build_database()
    if args.verify_only:
        existing = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
        assert existing == data, "database-relief.json 与生成源不一致"
        assert (SKIN_DIR / "stratagem_seal.png").exists()
        assert (SKIN_DIR / "stratagem_rolling_stone.png").exists()
        print("Verify passed.")
        return
    RELIEF_DB.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    generate_stratagem_assets()
    print("Generated:", RELIEF_DB)


if __name__ == "__main__":
    main()
```

- [ ] **Step 3: 生成并运行校验 + 指标对比**

Run:
```powershell
python tools/build_relief_content.py
python tools/test_relief_content.py
./UnityGame/Tests/Run-ReliefMetrics.ps1 -Database "UnityGame/Assets/Resources/Game/database-relief.json" -Output ".planning/relief-gameplay-20261202/m1-huangjin-metrics.json" -Level huangjin -Compare ".planning/relief-gameplay-20261202/baseline-metrics.json"
```

- [ ] **Step 4: 根据指标输出调优参数直至全部目标达标**

检查 `m1-huangjin-metrics.json` 对比表是否满足方案 8.1：
- 空窗时间占比 `<= 8%`（若偏高，把 `CountdownSeconds` 或 `batch_gap` 从 `3.5/3.2` 微调到 `2.8~3.0`）；
- 中后段每秒击倒率 `2.0~3.0 人/秒`、同屏峰值 `25~35`（若峰值不足 25，略增第 5/6/8 波每批人数到 9 人）；
- 1× 时长 `4~5 分钟`（240~300 秒）、1× 通关且城防 30、连破 `>= 20` 次；
- 如需补测自动下令下的 3× 通关率，在 `ReliefMetricsTests.cs` 的 `SimulateLevel` 中，当 `battle.StratagemReady` 且场上敌兵聚集 `>= 8`（或有 Boss）时自动调用 `battle.TryCastStratagem(battle.FindDensestEnemyPosition())`，验证每次下令平均破敌 `>= 15` 且 3× 可配合过关；
- 调定最终参数后，重跑 `python tools/build_relief_content.py`、`python tools/test_relief_content.py` 与 `python tools/build_relief_content.py --verify-only`。

- [ ] **Step 5: 提交 Task 6**

```bash
git add tools/build_relief_content.py tools/test_relief_content.py UnityGame/Assets/Resources/Game/database-relief.json UnityGame/Assets/Resources/Game/UiSkin/stratagem_seal.png UnityGame/Assets/Resources/Game/UiSkin/stratagem_rolling_stone.png UnityGame/Tests/ReliefMetricsTests.cs
git commit -m "feat(content): 生成黄巾解压版配置与朱红印章贴图并验证量化指标"
```

---

## M1 阶段（后半部分）：表现层、占屏与双端出包

### Task 7: 连破续时逻辑与断连汇总（`BattleFeedbackState.cs`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleFeedbackState.cs:1-55`
- Modify: `UnityGame/Tests/FeedbackStateTests.cs:1-78`

- [ ] **Step 1: 在 `FeedbackStateTests.cs` 新增续时连破与断连汇总测试**

在 `FeedbackStateTests.cs` 第 57 行后追加：
```csharp
        Run("续时模式每次击退续时1秒并按5/15/30/50升档且断连可结算", delegate {
            Type type = typeof(BattleEvent).Assembly.GetType("YanyiSandpan.Presentation.BattleFeedbackState");
            MethodInfo factory = type.GetMethod("CreateRelief");
            Require(factory != null, "缺少 CreateRelief 工厂方法");
            object tracker = factory.Invoke(null, null);
            for (int id = 1; id <= 15; id++)
            {
                object r = Observe(tracker, Kill(id, id * 0.8f));
                Equal(id, Value<int>(r, "Count"));
                Equal(id >= 50 ? 4 : id >= 30 ? 3 : id >= 15 ? 2 : id >= 5 ? 1 : 0, Value<int>(r, "Tier"));
            }
            MethodInfo flush = type.GetMethod("FlushExpired");
            Require(flush != null, "缺少 FlushExpired 方法");
            Equal(0, (int)flush.Invoke(tracker, new object[] { 12.5f }));
            Equal(15, (int)flush.Invoke(tracker, new object[] { 13.5f }));
        });
```
（同时在 `FeedbackStateTests.cs` 补一个辅助 `private static void Require(bool cond, string msg) { if (!cond) throw new Exception(msg); }`。）

- [ ] **Step 2: 运行确认测试失败**

Run: `./UnityGame/Tests/Run-FeedbackTests.ps1`
Expected: FAIL（`缺少 CreateRelief 工厂方法`）。

- [ ] **Step 3: 更新 `UnityGame/Assets/Scripts/Presentation/BattleFeedbackState.cs`**

保留原 `public BattleFeedbackState(float window)` 行为（固定窗、3/6/10 档）不变，新增：
```csharp
        private readonly bool rolling;
        private readonly int[] thresholds;
        private bool expiredReported;

        public BattleFeedbackState(float window) : this(window, false, new[] { 3, 6, 10 }) { }

        private BattleFeedbackState(float window, bool rolling, int[] thresholds)
        {
            if (float.IsNaN(window) || float.IsInfinity(window) || window <= 0) throw new ArgumentOutOfRangeException("window");
            this.window = window;
            this.rolling = rolling;
            this.thresholds = thresholds;
        }

        public static BattleFeedbackState CreateRelief()
        {
            return new BattleFeedbackState(1.0f, true, new[] { 5, 15, 30, 50 });
        }

        public int FlushExpired(float currentTime)
        {
            if (count == 0 || expiredReported || currentTime < until) return 0;
            int endedCount = count;
            count = 0;
            sum = new Point2();
            expiredReported = true;
            return endedCount;
        }
```
在 `Observe` 中：
- 过期判断之后增加：如果是 `rolling`，每次接纳击退都刷新 `until = item.OccurredAt + window;`；如果是旧固定窗，只在 `count == 0 || item.OccurredAt >= until` 时设置 `until = item.OccurredAt + window;`。
- 每次有效击退重置 `expiredReported = false;`。
- `Tier(int value)` 改为按 `thresholds` 数组倒序判定（1..thresholds.Length）。

- [ ] **Step 4: 运行验证通过**

Run: `./UnityGame/Tests/Run-FeedbackTests.ps1`
Expected: 通过 7，失败 0。

- [ ] **Step 5: 提交 Task 7**

```bash
git add UnityGame/Assets/Scripts/Presentation/BattleFeedbackState.cs UnityGame/Tests/FeedbackStateTests.cs
git commit -m "feat(ui): 支持 1 秒续时连破、5/15/30/50 升档与断连计数"
```

---

### Task 8: 单行顶栏、开战自动收起将册与 ~80% 战场占屏

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleLayout.cs:1-39`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleIntelView.cs:35-51`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleView.cs:57-239,342-352,438-458,517-544`

- [ ] **Step 1: 在 `BattleLayout.cs` 新增 Relief 模式紧凑沙盘布局（保留原常量与方法给旧校验）**

在 `BattleLayout.cs` 添加常量与重载方法：
```csharp
        public const float ReliefHeaderBottom = 84f;
        public const float ReliefDockCollapsedTop = 1002f;
        public const float ReliefGroundScale = 0.80f;
        public const float ReliefGroundOffset = 133f;

        public static RectTransform CreateGround(UiFactory ui, RectTransform parent, string mapResource, bool reliefCompact)
        {
            if (!reliefCompact) return CreateGround(ui, parent, mapResource);
            Image frame = ui.Box(parent, "独立沙盘边框", 24, 86, 1872, 910, BattlePalette.Card, false);
            UiSkin.DoubleFrame(ui, frame.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            ui.Box(parent, "沙盘内侧", 32, 94, 1856, 894, UiFactory.Hex("94A47B"));
            RectTransform viewport = ui.Rect(parent, "沙盘视口", 32, 94, 1856, 894);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform ground = ui.Rect(viewport, "战场坐标层", -32, ReliefGroundOffset - 94, 1920, 1080);
            ground.localScale = new Vector3(1, ReliefGroundScale, 1);
            Sprite map = ui.LoadSprite(mapResource);
            if (map != null)
            {
                bool gridMap = mapResource != null && mapResource.StartsWith("Game/MapsTopology/");
                RawImage image = ui.Rect(ground, "地图内侧", gridMap ? 0 : 38, gridMap ? 0 : 144, gridMap ? 1920 : 1844, gridMap ? 1080 : 698).gameObject.AddComponent<RawImage>();
                image.texture = map.texture;
                image.uvRect = gridMap ? new Rect(0, 0, 1, 1) : new Rect(38f / 1920, 238f / 1080, 1844f / 1920, 698f / 1080);
                image.raycastTarget = false;
                if (!gridMap) image.gameObject.AddComponent<GroundEdgeFade>();
            }
            return ground;
        }
```

- [ ] **Step 2: 适配 `BattleIntelView.cs` 支持单行紧凑插入模式**

在 `BattleIntelView.cs` 新增构造函数或可选参数 `bool compactInline = false`：
- 旧构造 `public BattleIntelView(UiFactory ui, RectTransform parent, GameDatabase db, LevelDefinition level) : this(ui, parent, db, level, false) {}`
- 当 `compactInline == true` 时，`root` 放在单行顶栏中间空段（`x = 1030, y = 14, w = 368, h = 56`），隐藏 `summary`，仅显示 `title`（`w=190`，如 `第3/8波 · 持盾推进` 或 `张角 · 敌将`）与右对齐 `count`（`x=196, w=170`，如 `余敌 18` 或 `2100/2350`）及细血槽（`y=48`），确保所有文本框均不换行、无交叉重叠。

- [ ] **Step 3: 改造 `BattleView.cs` 顶栏单行化 + 底部将册折叠/展开容器**

在 `BattleView.cs` 中：
1. 定义 `private readonly bool reliefMode;`（在构造里设为 `level.Stratagem != null && level.Stratagem.Enabled`）；
2. 调用 `BattleLayout.CreateGround(ui, root, level.MapResource, reliefMode)`，并将 `UnitView` 创建时的垂直抵消缩放参数由硬编码 `BattleLayout.GroundScale` 改为 `reliefMode ? BattleLayout.ReliefGroundScale : BattleLayout.GroundScale`（同时检查 `BattleGridPlacement.cs:31` 同样使用此缩放值）；
3. 当 `reliefMode == true` 时：
   - **单行顶栏**（`y = 0, h = 84`）：从左至右严格定距排布（确保相邻间距 >= 8px）：
     - `x=20..124`：`< 返回`
     - `x=134..304`：关卡名（28号字，超宽自动缩至 22） + `phaseText`（`x=312..396`）
     - `x=404..568`：`军饷`数值与实秒收入
     - `x=576..760`：`城防`数值、状态与槽
     - `x=768..896`：`用时`
     - `x=904..1020`：`第 X/Y 波`
     - `x=1030..1398`：紧凑 `BattleIntelView`（余敌 / Boss 血条）
     - `x=1408..1476`：`规则` 按钮
     - `x=1484..1782`：`进军` 1× / 2× / 3× 按钮组
     - `x=1792..1900`：`开战 / 暂停` 主按钮
   - **双态底部操作栏**：
     - `rosterExpandedPanel`（`y = 844, h = 236`）：完整随军将册、5 张卡、分页、右侧成长详情，另在右上角放置 `收起将册 ▾` 按钮（`SetRosterExpanded(false)`）；备战期默认显示；
     - `collapsedDockBar`（`y = 1002, h = 78`）：包含左侧 `展开将册 ▴` 按钮（`x=24, w=172`）、中间窄条 `notice` 与 4 个小型阵营合击徽章（`x=210..1620`）、右侧预留给 Task 9 的朱红“军师下令”按钮区（`x=1636, w=260`）。
     - 在 `StartBattle()` 时自动调用 `SetRosterExpanded(false)`，将沙盘从 `844` 解放到 `1002`，实现约 **80%** 战场占屏；选将时若处于收起态，点击`展开将册 ▴`即可弹出完整将册，选卡开始拖拽或部署完自动/手动收起。

- [ ] **Step 4: 本地编译校验与运行**

Run: `./tools/Build-Game.ps1 -Target Verify`
Expected: `VerifyProject()` 仍以旧 `database.json` 全通过（证明未破坏旧布局与 `UiBattleLayoutChecks`）。

- [ ] **Step 5: 提交 Task 8**

```bash
git add UnityGame/Assets/Scripts/Presentation/BattleLayout.cs UnityGame/Assets/Scripts/Presentation/BattleIntelView.cs UnityGame/Assets/Scripts/Presentation/BattleView.cs UnityGame/Assets/Scripts/Presentation/BattleGridPlacement.cs
git commit -m "feat(ui): 实现单行顶栏与开战自动收起将册（释放约80%战场占屏）"
```

---

### Task 9: “军师下令”交互、滚石特效、顿帧震屏、击飞手感与高倍保护

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/BattleStratagemView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleGridPlacement.cs:49-59`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleEffects.cs:203-228,401-463`
- Modify: `UnityGame/Assets/Scripts/Presentation/UnitView.cs:190-233`
- Modify: `UnityGame/Assets/Scripts/Presentation/AudioVoicePool.cs:33-53`
- Modify: `UnityGame/Assets/Scripts/Presentation/GameAudio.cs:170-260`

- [ ] **Step 1: 新建 `UnityGame/Assets/Scripts/Presentation/BattleStratagemView.cs`**

负责以下职责：
1. 在 `collapsedDockBar`（以及展开态右侧不遮挡操作区的位置）创建朱红“令”字按钮（加载 `Game/UiSkin/stratagem_seal` 与 `Game/UiSkin/stratagem_rolling_stone`），显示充能百分比或 `军令 68/100`；
2. 满能时按钮高亮朱红色并在 `Update` / `Refresh` 中做呼吸跳动缩放（`1 + 0.06 * sin(uiClock * 7)`）；
3. 黄巾首次攒满时，在按钮上方弹出气泡 `"军令已满，点击下令"`，检查并写入 `PlayerPrefs` 标记 `"yanyi.relief.stratagem_hint_shown"`（仅出现一次）；
4. 点击按钮调用 `Session.TryArmStratagem()`；处于瞄准态时在战场层绘制目标落点跟随圆环 + 3 秒倒计时条，并在点击战场任意坐标时通过 `BattleView.CastStratagemAt(point)` 调用 `Session.TryCastStratagem(point)`（不触发选格报错）。

- [ ] **Step 2: 更新 `BattleView.cs` 与 `BattleGridPlacement.cs` 接通下令、0.25s 轻顿帧与震屏**

1. `BattleGridPlacement.ClickGrid(Point2 point)`：首行判断 `if (TryHandleStratagemClick(point)) return;`；
2. `BattleView.Tick(float realDeltaTime)`：
   - 增加 `private float hitStopRemaining;`（表现层轻顿帧计时器）与 `private float shakeRemaining;`（沙盘震屏计时器）；
   - 当 `hitStopRemaining > 0` 时：`hitStopRemaining -= realDeltaTime;`，此期间**不推进 `Session.Tick`（即只冻结画面 0.25 秒制造强停顿感）**，但继续刷新震屏位移（沙盘视口 `RectTransform` 做幅度 `12 -> 0` 衰减抖动，结束后归零）；
   - `effects.Advance(Session.State == BattleState.Paused ? 0f : realDeltaTime);`：**改用实秒 `realDeltaTime` 推进特效寿命**，确保 2×/3× 下击飞、滚石、连破飘字不被高倍时钟瞬间吞没；
   - 每次 Tick 检查 `int endedCombo = feedback.FlushExpired(Session.Time);`，若 `endedCombo >= 5` 则调用 `effects.EmitComboSummary(lastComboCenter, endedCombo);` 显示断连总结；
3. `BattleView.HandleEvents()` 处理 `stratagem_cast`：
   - 设置 `hitStopRemaining = 0.25f; shakeRemaining = 0.28f;`；
   - 调用 `effects.EmitStratagemCast(battleEvent);`。

- [ ] **Step 3: 更新 `BattleEffects.cs` 与 `UnitView.cs` 实现滚石印章、合并飘金与杂兵击飞**

1. `BattleEffects.cs`：
   - `EmitStratagemCast(BattleEvent item)`：在 `item.Position` 盖下朱红 `"stratagem_seal"` 印章（缩放 `1.6 -> 1.0` 定格 0.55 秒淡出）、沿 `item.RelatedPositions[0] -> [1]` 路径每隔 60 逻辑单位延迟生成滚动碎石与烟尘波纹，居中飘大字 `"一令破敌 ×" + Mathf.RoundToInt(item.Amount)`；
   - 赏金合并飘字：在 `BattleEffects` 中新增 `pendingGoldAmount`、`pendingGoldCenter`、`pendingGoldUntil`（窗口 0.18 实秒）；连续 `kill` 累计赏金并在窗口期结束或累计满 5 人时合并飘出一次 `+28` 金字，减少同屏飘字杂乱（保护最大 14 并发数字上限）；
   - `EmitComboSummary(Point2 center, int count)`：断连时在最近中心飘出 `"连破总计 ×" + count`。
2. `UnitView.cs`（`Retire` 与 `Animate`）：
   - `SetDefinition` 记录 `IsBoss` 与重置 `retireVelocity`；
   - 非 Boss 杂兵在 `Retire(time)` 时赋予向后上方的随机散开向量（基于 `GetHashCode()` 或位置确定的稳定方向：`dx = -facing * 48..76, dy = -34..-54`）与旋转角度（`±28°`），在 `0.28s` 退场期间做抛物线击飞并缩放淡出，代替原版仅向下沉 `8px`。

- [ ] **Step 4: 更新 `AudioVoicePool.cs` 与 `GameAudio.cs`（连破升调 + 高倍通道保护）**

1. `AudioVoicePool.Play(...)` 尾部增加可选参数 `float pitchOverride = 0f`：`source.pitch = pitchOverride > 0f ? pitchOverride : (variedPitch ? Random.Range(.97f, 1.03f) : 1f);`；
2. `GameAudio.EventBatch` 与 `HandleEvent`：
   - 识别新事件 `stratagem_cast`：强制走 `critical` 通道（priority 95，播放 `boss.phase` / `identity.zhang_fei` 组合或鼓印强音并短压低音乐 `duckUntil = now + 0.6`），不受普通战斗声部 16 次/秒预算限制；
   - 识别连破 `burst.Tier`（5/15/30/50 对应 `Tier 1..4`）：高档连破（`Tier >= 2`）走 `critical` 或提升优先度，且按档位设置 `pitch = 1.0f, 1.08f, 1.16f, 1.25f` 逐档升高；
   - 普通击退与普攻保持严格 16 次/秒预算，避免高倍群杀把下令、Boss 预警和高档连破挤掉。

- [ ] **Step 5: 本地测试验证**

Run:
```powershell
./UnityGame/Tests/Run-FeedbackTests.ps1
./UnityGame/Tests/Run-Tests.ps1
```
Expected: 全通过 0 失败。

- [ ] **Step 6: 提交 Task 9**

```bash
git add UnityGame/Assets/Scripts/Presentation/BattleStratagemView.cs UnityGame/Assets/Scripts/Presentation/BattleView.cs UnityGame/Assets/Scripts/Presentation/BattleGridPlacement.cs UnityGame/Assets/Scripts/Presentation/BattleEffects.cs UnityGame/Assets/Scripts/Presentation/UnitView.cs UnityGame/Assets/Scripts/Presentation/AudioVoicePool.cs UnityGame/Assets/Scripts/Presentation/GameAudio.cs
git commit -m "feat(ui): 实现军师下令交互、滚石顿帧震屏、杂兵击飞与连破升调"
```

---

### Task 10: 阵营合击连线可视化与布阵实时预览

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/FactionDistanceGuide.cs:1-53`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleArmyPresentation.cs:24-139`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleEffects.cs`

- [ ] **Step 1: 扩展 `FactionDistanceGuide.cs` 绘制同阵营 ≤300 连线预览**

在 `FactionDistanceGuide.cs` 增加 `ShowComboPreview(Point2 origin, IList<Point2> partners, bool isQun, Color factionColor)`：
- 当 `isQun == false` 时，用 `factionColor` 从 `origin` 向 `partners` 中每一位同阵营武将绘制加粗实线，并绘制半径 `300` 的淡色虚线参考圆；
- 当 `isQun == true` 时，保留原 `220` 孤阵参考圈及与已成势孤阵群雄的连线预览。

- [ ] **Step 2: 更新 `BattleArmyPresentation.cs` 接入合击预览、计数条与规则弹窗**

1. `RefreshFactionPlacement(...)`：
   - 当 `Session.FactionComboEnabled` 为真时，调用 `List<Point2> partners; int tier = Session.PreviewFactionCombo(definition, position, selected == null ? -1 : selected.SlotId, out partners);`；
   - 调用 `isolationGuide.ShowComboPreview(position, partners, definition.Faction == "qun", BattlePalette.FactionColor(definition.Faction));`；
   - 将 `detailInfo.text` 更新为明确反馈，如：`"此位可与 2 名同营武将连线 · 构成 2人合击（每8秒）"` 或 `"距离不足 · 暂未连线"`；
2. `RefreshFactionBar()`：基于 `Session.GetFactionComboTier(fid)` 刷新底部 4 枚阵营徽章，显示 `"2人·8s"` / `"4人·5s"` / `"0/2"`；
3. `ShowFactionRules()`：当 `Session.FactionComboEnabled` 时将弹窗规则文本替换为方案第 6 节“阵营合击”（蜀桃园合击、魏虎豹骑、吴火船、群乱世惊雷，2 人 8s / 4 人 5s）。

- [ ] **Step 3: 在 `BattleEffects.cs` 实现 `faction_combo` 战斗连线与飘字**

在 `BattleEffects.EmitCore` 新增 `case "faction_combo":`：
- 遍历 `item.RelatedPositions` 在参战武将之间绘制 0.65 秒亮色粗连线（使用对应阵营色）；
- 连线汇聚至 `item.Target` 并生成对应特效（蜀金色冲击波、魏青铜直线突刺光带、吴火环、群紫金闪电折线）；
- 在主将头顶/落点飘字 `item.Text`（如 `"蜀 · 桃园合击"`）。

- [ ] **Step 4: 提交 Task 10**

```bash
git add UnityGame/Assets/Scripts/Presentation/FactionDistanceGuide.cs UnityGame/Assets/Scripts/Presentation/BattleArmyPresentation.cs UnityGame/Assets/Scripts/Presentation/BattleEffects.cs
git commit -m "feat(ui): 实现阵营合击布阵连线预览与战斗联合出手表现"
```

---

### Task 11: 独立构建入口、UI 自动化验收与双端（Windows / Android）交付

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs:66-70`
- Create: `UnityGame/Assets/Editor/UiReliefChecks.cs`
- Modify: `UnityGame/Assets/Editor/YanyiBuild.cs:104-215`
- Modify: `tools/Build-Game.ps1:1-50`

- [ ] **Step 1: 更新 `YanyiGame.cs` 优先加载 `database-relief`（保留回退）**

在 `YanyiGame.cs:67` 替换为：
```csharp
                TextAsset json = Resources.Load<TextAsset>("Game/database-relief") ?? Resources.Load<TextAsset>("Game/database-topology");
                if (json == null) throw new InvalidOperationException("未找到解压版或拓扑版配置，请先运行内容生成。");
```

- [ ] **Step 2: 编写 `UnityGame/Assets/Editor/UiReliefChecks.cs`**

验收内容（写入独立目录 `docs/ui/runtime-relief-20261202/`，绝不覆盖旧目录）：
1. 加载 `Game/database-relief` 并运行 `CatalogValidator.Validate`，校验 `stratagem_seal` 与 `stratagem_rolling_stone` 资源存在；
2. 对黄巾演武执行备战、招募并验证布阵时阵营合击预览连线可见；
3. 验证单行顶栏所有文本高度 `<= 84`、同屏零重叠、无换行；
4. 验证点击开战后将册自动收起，沙盘视口高度 `>= 880`（占比 `>= 78%`），点击“展开将册”后恢复完整面板；
5. 推进黄巾直到第 6 波“黄巾人海”，充能并调用 `TryArmStratagem` + `TryCastStratagem`，验证滚石事件、朱红印章与“一令破敌 ×N”生效；
6. 捕获三尺寸截图（1280×720、1920×1080、2400×1080，含备战展开、开战收起、选落点瞄准、下令滚石瞬间、合击连线）输出至 `docs/ui/runtime-relief-20261202/` 并写入 `verification.json`。

- [ ] **Step 3: 扩展 `YanyiBuild.cs` 与 `tools/Build-Game.ps1` 新增独立入口**

1. 在 `YanyiBuild.cs` 新增：
   - `BuildWindowsRelief()`：校验 `Game/database-relief`，输出至 `Builds/Relief-20261202/Windows/YanyiSandpan.exe`；
   - `BuildAndroidRelief()`：校验 `Game/database-relief`，调用 `BuildAndroidTo("Builds/Relief-20261202/Android")`。
2. 在 `tools/Build-Game.ps1`：
   - `[ValidateSet(...)]` 追加 `'Relief','WindowsRelief','AndroidRelief'`；
   - 映射 `Relief -> UiReliefChecks.Run`、`WindowsRelief -> YanyiBuild.BuildWindowsRelief`、`AndroidRelief -> YanyiBuild.BuildAndroidRelief`；
   - 将 `'Relief'` 加入非 `-nographics` 渲染验收列表，将 `'AndroidRelief'` 加入纯英文目录检查与 `-buildTarget Android` 列表。

- [ ] **Step 4: 执行全量自动化测试、Unity UI 验收与双端构建**

Run:
```powershell
python tools/test_relief_content.py
python tools/build_relief_content.py --verify-only
./UnityGame/Tests/Run-Tests.ps1
./UnityGame/Tests/Run-ReliefDomainTests.ps1
./UnityGame/Tests/Run-FeedbackTests.ps1
./UnityGame/Tests/Run-FactionTests.ps1
./UnityGame/Tests/Run-RaceTests.ps1
./UnityGame/Tests/Run-MapDeploymentTests.ps1
./UnityGame/Tests/Run-ReliefMetrics.ps1 -Database "UnityGame/Assets/Resources/Game/database-relief.json" -Output ".planning/relief-gameplay-20261202/m1-final-metrics.json" -Level huangjin -Compare ".planning/relief-gameplay-20261202/baseline-metrics.json"
./tools/Build-Game.ps1 -Target Relief
./tools/Build-Game.ps1 -Target WindowsRelief
```

Android APK 构建（按 `AGENTS.md` 要求使用纯英文路径工程副本）：
```powershell
# 将 UnityGame\Assets、Packages、ProjectSettings 同步到 F:\Development\YanyiReliefBuild 再执行：
./tools/Build-Game.ps1 -Target AndroidRelief -ProjectDirectory "F:\Development\YanyiReliefBuild"
```

- [ ] **Step 5: 用户真机实测与 5 项对比打分（M1 关口验收）**

交付 Windows 包（`UnityGame/Builds/Relief-20261202/Windows/YanyiSandpan.exe`）与 Android APK（`<ASCII副本>/Builds/Relief-20261202/Android/YanyiSandpan.apk`）给用户同关对比旧版（`MapTopology-20261126`）试玩黄巾演武：
- 确认真机同屏峰值（25~35 敌兵）帧率 `>= 30fps`；
- 按方案 8.2 完成 5 项 1~5 分对比打分（爽快感 / 等待感 / 大招满足感 / 合击可读 / 再玩意愿）+ 一句话备注；
- 满足“5 项均分高于旧版且没有一项低于旧版”后，即可解锁进入 M2（赤壁 → 虎牢 → 官渡 → 终局）。

- [ ] **Step 6: 提交 Task 11**

```bash
git add UnityGame/Assets/Scripts/Presentation/YanyiGame.cs UnityGame/Assets/Editor/UiReliefChecks.cs UnityGame/Assets/Editor/YanyiBuild.cs tools/Build-Game.ps1 docs/ui/runtime-relief-20261202/
git commit -m "feat(build): 新增 Relief 独立验收入口与 Windows/Android 出包流程"
```
