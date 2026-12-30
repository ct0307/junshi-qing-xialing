# 无尽演武 V1.3 第二轮返修执行蓝图（Helium 交接版）

2026-12-21 · 基于 [独立验收清单](endless-v1-3-independent-review-20261221.md) · 前置诊断已全部落盘

> **当前状态**：已完成全部源码审查与失败基线复现（零源码修改、零历史包改动）。所有失败前证据已保存于 `.planning/endless-v13-round2-20261221/`（`baseline/guan-before.log`、`baseline/rulesprobe-before.log`、`diag/diag-before.log`）。Helium 请严格按本蓝图 Batch 1 → Batch 6 顺序独立执行，**禁止降低验收门槛、禁止修改历史参考数据/旧包、禁止中途停下逐阶段询问、禁止调用 Codex**。

---

## 0. 已证实的根因总表（含 3 处审查新发现隐藏缺陷）

| 编号 | 级别 | 问题 | 精确位置与实测根因 | 修复要点（Rev 2） |
|---|---|---|---|---|
| **R-0** | 架构 | 修订号与旧局隔离 | `EndlessDraft.cs` L24-25/48/60/166、`BattleSession.EndlessV13.cs` L19-39。已开始规则 7 Rev 1 (`v1.3-alpha1`) 局须按原行为回放。 | 保留 `V13CombatRevisionRev1 = 1` (`"v1.3-alpha1"`)；新增 `V13CombatRevision = 2` (`"v1.3-r2"`) 为规则 7 默认值。`IsValidCombatRevision(7, rev)` 接受 `1` 与 `2`。全部确定性战斗/时序/平衡改动门控在 `V13Rev2` (`Endless.CombatRevision >= 2`) 下，Rev 1 分支不动。 |
| **P1-1** | P1 | 关羽甲《横江》永不触发 | `BattleSession.Endless.cs` L2190：`cut.MaxHits = 4`（非 Legacy），导致 L1467 `a.Hit.Count >= 5` 永远不可达。基线 `guan-before.log` 实测 4/5/8/15 目标均只命中 4 人积 1 格。 | `V13Rev2 && V13RouteActive(0, 1)` 时 `cut.MaxHits = 5`。验证：4 人积 1 格、5+ 人积 2 格、缺牌/乙路不触发、三破走原收割链且 `dragonCharge=0`、满格续刀不重复加格、续刀 `guan.chain` 不再加格、规则 6 不变。 |
| **P1-2** | P1 | 换位后查阅显示对方武技 | `EndlessStage.Effects.cs` L404-406 热区 `"查阅武将_" + idx` 按招募索引 `idx` 绑定，但 `EndlessStage.Readouts.cs` L191-193 按 `HeroAtSeat(heldSeat)` 读取；`EndlessStage.cs` L139 `SelectSeat(seat)` 仍取 `draft.Roster[seat]`。 | **战场人物与热区严格按 `heroId` 绑定**（热区节点名保留 `"查阅武将_" + idx` 兼容旧检查，但回调传 `heroId` 或独立 `BindInspectHero(rt, h)`）；**底栏 5 个将印严格按物理席位 `draft.HeroAtSeat(seat)` 解析**（包括显示、`SelectSeat` 短按与 `BindInspectSeat` 长按）。交换前/成交后/冷启后三类手势（战场长按、将印长按、将印短按）全部指向同一武将。 |
| **P1-3** | P1 | 满阶挑战栏不可见 | `EndlessStage.cs` L155 调 `UpdateInkHud` 写入挑战进度后，L162-166 立刻覆盖 `trainLabel.text = "研习 " + StudyPrice` 并按 `hasCard=false` 隐藏 `trainButton`。同时注意 `UiEndlessV11Checks.cs` L555 断言满阶时无活跃名为 `"强化"` 的 Button。 | 在 `RefreshHud()` 统一收口：`Session.V13Rules && allMax` 时将 `trainButton` 设为**可见、只读**（`SetActive(true)`、`Button.interactable = false`、`Rect.name = "挑战进度"`），`trainLabel.text = Session.EndlessChallenge.ActiveBarText(Math.Max(1, Session.CurrentWave))`（`BestFit 15..21`、`PaleJade`）；非满阶或新局重置时恢复 `Rect.name = "强化"`、`fontSize = 29`。同时在未满阶 HUD 顶部/副条展示当前段主题与目标。三分辨率全走规则 7 核验。 |
| **P1-4** | P1 | 战报把溢出伤害算作实损 | `BattleSession.cs` L567 先 `CastleHealth = Math.Max(0, CastleHealth - CastleDamage)`，随后 L569 `V13OnEnemyLeaked` 累加标称 `enemy.Definition.CastleDamage`。`rulesprobe-before.log` 实测 6 局超计（种子 155 实损 30 记 42）。 | `int before = CastleHealth; CastleHealth = Math.Max(0, CastleHealth - enemy.Definition.CastleDamage); int actualLoss = before - CastleHealth;` 传入 `V13OnEnemyLeaked(enemy, actualLoss)` 与 `EndlessChallenge.OnEnemyLeaked(..., actualLoss)`。另在 `HealCastle` 独立统计 `TotalCastleHealed`（治疗不抵扣已记录实损）。 |
| **P1-5** | P1 | 两组联动 <70% + 缺表现反馈 + 预览误判 | ① `diag-before.log` 证实：**霸王鸣炮** `13/22`（6 局未买《裹阵》导致 `capacity=1` 永不可达，持牌局已达 `13/16 = 81.3%`）；**虎卫应援** `7/14`（席位 0/1 为 `4/4=100%`，席位 2/3/4 仅 `3/10=30%`，因警戒线 370 在 `(448,243)`，距席位 2/3/4 达 `385~1011px`，单敌 1.5s 根本走不到典韦外圈！）。② `endless_synergy` 未在表现层消费。③ `EndlessActiveSynergySummary` 调要求双将在队的 `IsUnlocked`，对未入队候选误报「待觉醒」。 | ① **霸王鸣炮 (Rev 2)**：`V13Rev2` 下孙策携兵触发窗口放宽为 `carriedCount >= 2 || (carriedCount >= 1 && guards.Count >= 1)`（含碰撞携兵达 2 人），且孙尚香主爆判定半径 `160f -> 210f`（弥补冲阵落点偏离主路）；② **虎卫应援 (Rev 2)**：敌越过警戒线开 1.5s 警报窗，窗内典韦优先迎击窗主，若窗主未在外圈则迎击**最近一名已越过警戒线 (`xiahouSeen.Contains`) 且位于典韦 `(r, r+90]` 外圈的活敌**（保持 1.5s 窗、6s 冷却、1 目标、90% 威力）；③ 消费 `endless_synergy`（`EndlessFeedback.cs` 透传 `"synergy"` 请求；首次触发画起手→接招连线 + 浮字，后续亮双方将印，减闪仅保文字，优先级低于敌将/低血警报）；④ 新增 `EndlessSynergies.IsUnlockedIfHired` 修复未入队预览，并显示缺失前置条件。 |
| **P1-6** | P1 | 觉醒 30 路线实效缺证 + **3 处隐藏 Bug** | 审查源码新发现 3 处真实路线 Bug：① **司马懿甲 (9A)** `BattleSession.Endless.cs` L714-721 `if/else` 跳过 `weight *= 2f`，导致开强化反而从 `2.0×` 降成 `1.2×`！② **张辽乙 (6B)** L1862 漏设 `extraFan.RootSequence = rr` 且 L1871 在 `extraFan` 落地前 0.66s 就提前判断 `Count >= 2`！③ **孙策甲 (11A)** L1410 只判 `land/overlord_land`，未含自身 `横江破阵/迎头` 的 `blast` 落点！ | 在 `V13Rev2` 下修齐全部 3 处隐藏 Bug（外加 P1-1 关羽甲 + P2-1 4 处目标限制），并编写 **30 路线专项实效矩阵**（固定持有关键牌，切换 `EnableRouteBuffs` 与对比对立路线，含真实触发场景与负例），证明 **30/30 路线**在至少一项适用指标上优于对立路线 **≥10%**（禁止零分母充数）。 |
| **P1-7 / P1-8** | P1 | 第五席平衡未达标 + 满阶后时长 355s + 验收配置不统一 | `diag-before.log` 证实极端 >18 波根因：高梯队（赵云/张飞/周瑜/郭嘉/关羽 5M~13.7M 伤，冲到 60~66 波拖长满阶后至 355s）与低梯队（典韦 63K~240K、孙策 73K~553K、司马懿 130K~197K、张辽 229K~695K、甘宁 303K~908K、夏侯惇 342K~1.12M）存在 **10×~100× 断层**。 | 在 `EndlessV13Config.ForRevision(2)` 冻结**唯一正式默认配置**（测试脚本严禁传覆盖参数！）。通过 Rev 2 英雄基础战力校准（抬升低梯队 6 将底盘、微调高梯队 4 将上限）与 49+ 波节奏校准，使 1~60 种子全部 9 项指标同时达标，再在 **101~160** 与**全新未接触留出批 201~260** 验证；模式 9 拆成「按敌情选牌 / 甲乙混搭 / 主动换位（记次数/对象/席次）」三套独立策略。 |
| **P2-1** | P2 | 4 处目标限制与交叠 Bug | ① `BattleSession.Endless.cs` L1338 关羽乙 `duel` 未限制同一首刀目标；② L1395/1903-1917 夏侯乙 `slam3` 未验前两砸命中且 `listed` 消失回退它敌；③ L2786-2789 典韦乙未在出圈时解锁且 `g2` 全圈增伤；④ L1238/1355/2999 周瑜乙复用 `Shared` 被普适写入污染。 | 在 `EndlessAction` 增加 `PrimaryTargets` 字段（与 `Shared` 彻底分离）：关羽乙 `duel.PrimaryTargets = cut.Hit`；周瑜乙 `wildfire.PrimaryTargets = overlapIds`；夏侯乙新增 `xiahouSlamMarkId` + `xiahouSlamHitMask`（仅 `listed != null` 生效且需 `slam1`&`slam2` 均命中 `listed`）；典韦乙在 `AdvanceEndlessStates` 检测离圈即清 `dianGateTarget=0; dianGateHits=0` 且 `g2` 仅对 `e.Id == TargetEnemyId` 增伤 25%。补齐 4 类反例测试。 |
| **P2-2** | P2 | 后期时序、跨段连续、零精锐段与 37+ 敌将提示 | ① `EndlessTheme.cs` L166 强敌非敌将波用 `elite.Delay + 1.5f` 仅延后 0.60s；② L204 `骑兵先行` 未推进剩余骑兵 `cav.Delay += take * cav.Interval`；③ `EndlessReport.cs` L54 跨段清零 `CurrentNoLeakStreak` 导致 18 波连无漏只记 6；④ 零精锐铁甲段记未达成并入分母；⑤ `def.BossHint` 写死首轮敌将导致 37+ 波错误。 | ① `ExactWaveTiming`（Rev 2=true）：强敌非敌将波 `Delay = elite.Delay + (origCount - 2) * elite.Interval + 1.5f`；`骑兵先行` 推进 `cav.Delay += take * cav.Interval`（逐兵验证未抽调者时刻完全不变）。② `EndlessChallengeTracker` 拆分 `RunNoLeakStreak`（仅漏兵清零）与 `SegNoLeakStreak`（跨段+漏兵清零）。③ `EndlessSegmentResult` 新增 `bool Unrated`，零精锐段标 `"不评"` 且不计入 `CompletedSegments` 分母。④ `EndlessThemes.BossNameForWave(int wave)` 按 `((segEnd-1)/6)%6` 动态计算 37+ 波敌将。 |
| **P2-3** | P2 | 规则 7 续守校验漏洞 | `BattleSession.Endless.cs` L283-284/380-387 允许删除 `ConfigVersion`/`SeatOrder` 且 `RecruitSerial=0` 通过；命令 13 忽略高 4 位保留位 `(1 << 30)`。 | 规则 7 强制要求：`!string.IsNullOrEmpty(cp.ConfigVersion)` 且等于 `EndlessDraft.ConfigVersionFor(7, cp.CombatRevision)`；`cp.SeatOrder != null && Length == 5 && ValidateSeatOrder`；`cp.RecruitSerial > 0 && == Endless.RecruitSerial`；命令 13 校验 `EncodeSwapRecruit(sh, sbatch, sswap, sserial) == cmd.Arg`（拒绝一切非规范保留位）。明确规则 1~6 豁免，验证坏槽保留与同版回退。 |
| **P2-4** | P2 | 信息展示缺失与假预览 | 缺段首主题播报、招募/研习页缺当前威胁与下段预告；`EndlessStage.V13.cs` L224-234 警戒线只是文字、直线英雄是固定横条；战报缺各组联动明细/兵种实损/觉醒与关键牌。 | ① 段首波（7/13/19/25/31/37...）弹出短时主题+动态敌将+目标播报（让位于敌将/低血警报）；② 招募页 & 研习页顶部增加当前段威胁与下段主题+敌将预告；③ `DrawPreviewOverlay` 警戒线按 `Session.RoutePositionAt` 在真实古道坐标画垂直警戒横标，直线英雄（黄忠/孙策）按将位指向最近古道路段的真实方向与射程绘制；④ 战报完整显示兵种实损、每组联动实伤与触发数、觉醒与关键牌、未完成段「未守完」、同版/旧版最佳。 |

---

## 1. 分批执行顺序（严格串行门禁）

### Batch 1：Rev 2 版本框架 + 全部确定性领域修复（P1-1、P1-4、P2-1、P2-2、P2-3 + 3 处隐藏 Bug）
修改文件（纯 C# 5，`/langversion:5 /warnaserror+`）：
1. `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`
   - `V13CombatRevisionRev1 = 1` (`"v1.3-alpha1"`), `V13CombatRevision = 2` (`"v1.3-r2"`).
   - `DefaultCombatRevision(7) => 2`; `IsValidCombatRevision(7, rev) => rev == 1 || rev == 2`; `ConfigVersionFor(rules, rev)`.
2. `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV13.cs`
   - `EndlessV13Config` 增加 `ExactWaveTiming`、`HeroPowerScale`（`float[15]`，Rev 1 全 `1f`）、`LateHpScale49`、`LateBossHpScale49` 等正式字段，`ForRevision(1)` 保持原样、`ForRevision(2)` 走 Rev 2 默认值。
   - `BattleSession` 增加 `private bool V13Rev2 { get { return V13Rules && Endless.CombatRevision >= 2; } }` 与 `public Point2 GetEndlessRoutePointAt(float travel)` + `GetEndlessRouteTangentAt(float travel)` + `GetNearestRoadPoint(Point2 post)` 供预览真实绘制。
3. `UnityGame/Assets/Scripts/Domain/BattleSession.cs` & `BattleSession.EndlessV13Systems.cs`
   - P1-4：传 `actualLoss = before - CastleHealth` 给 `V13OnEnemyLeaked` 与 `EndlessChallenge.OnEnemyLeaked`；在 `HealCastle` 累计 `public int TotalCastleHealed { get; private set; }`。
   - P1-5 领域：Rev 2 修正 `霸王鸣炮` 与 `虎卫应援` 触发条件；新增 `EndlessSynergies.IsUnlockedIfHired` 及前置缺失提示 `MissingPrereqText`。
4. `UnityGame/Assets/Scripts/Domain/EndlessSynergy.cs` & `EndlessFeedback.cs`
   - `EndlessFeedback.cs` 在 `e.Kind == "endless_synergy"` 分支输出独立 `Type = "synergy"` 请求（不走普通 `action` 音频与主闪）。
5. `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`
   - P1-1（关羽甲 `MaxHits=5`）、P2-1（`PrimaryTargets` 分离关羽乙/周瑜乙、夏侯乙 `xiahouSlamMarkId/HitMask`、典韦乙离圈解锁 + `g2` 定向增伤）、3 处隐藏 Bug（司马懿甲 `2×+0.2`、张辽乙 `extraFan.RootSequence` + 结算期判宽、孙策甲 `迎头` 落点）、P2-3（规则 7 严格断点校验 + 命令 13 规范位校验）。
   - 应用 `V13Config.HeroPowerScale`（仅 `V13Rev2` 在 `BasePower(h)` 乘入）。
6. `UnityGame/Assets/Scripts/Domain/EndlessTheme.cs` & `EndlessReport.cs`
   - P2-2：Rev 2 精确波次时间戳、全局/段内连续拆分、零精锐 `Unrated` `"不评"`、动态 `BossNameForWave(wave)`。

**Batch 1 即时门禁**：
- 用系统 `csc.exe /langversion:5 /warnaserror+` 编译运行 `EndlessTests.cs --compat`（验证 120+120+240、**精确 37 对歧义与 9 条已知差异纹丝不动**）、`EndlessTests.cs` 全量、以及 Rev 1 断点回放用例（证明 `v1.3-alpha1` 原档完全一致恢复）。
- 复跑 `Guan.exe` 与 `RulesProbe.exe`（保存到 `.planning/endless-v13-round2-20261221/after/`），逐条确认此前全部 FAIL 变为 PASS。

---

### Batch 2：30 路线专项实效矩阵 + 8 组联动触发率验证（P1-5、P1-6）
在 `UnityGame/Tests/EndlessV13Tests.cs` 新增并运行：
1. **`--routes30`（30 路线专项实效矩阵）**：
   - 固定持有对应关键牌，为每条路线构造**真实可触发场景**（含击杀、友军直伤、越线、位移、Boss 蓄力、双火交叠、3 跳传火、多目标等）+ **负例**（缺牌/对立路线/条件未满足/反例目标限制）。
   - 输出 `.planning/endless-v13-round2-20261221/routes-30-verify.csv`，直接记录：触发次数、实伤、硬控时长、清场时间、命中目标身份、相对对立路线提升比。
   - **硬门槛**：**30/30 路线**全部观测到真实生效，且每路至少一项适用指标优于对立路线 **≥10%**（禁止零分母充数）。若有任意路线未达标，立即定位根因修复后重跑。
2. **`--synergy-diag`（8 组联动分项诊断）**：
   - 统计每组：成型局数、同场满 6 波有效局数、缺前置局数、开窗次数、错失原因、有效触发局数与触发率。
   - **硬门槛**：**8/8 组**在 `SynergyActiveWaves >= 6` 有效样本上全部 **≥70%**；若某组在主样本自然成型为 0 局，另补专用成型批次验证。

---

### Batch 3：表现层全部修复（P1-2、P1-3、P1-5 UI、P2-4）
修改文件（严格保留所有旧节点 `Rect.name` 自动化契约与 V3/V4.6 商用 UI 资源）：
1. `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs` & `EndlessStage.Readouts.cs` & `EndlessStage.cs` & `EndlessStage.InkUI.cs`
   - **P1-2**：`SpawnHero` 与 `RebuildHeroViewsAfterSwap` 按 `heroId` 绑定战场长按（新增 `BindInspectHero(RectTransform, int heroId)`，长按记录 `heldHero` 而非 `heldSeat`；底栏 `将印_i` 使用 `BindInspectSeat(RectTransform, int seat)` 解析 `draft.HeroAtSeat(seat)`）；`SelectSeat(int seat)` 改为 `detailHero = draft.V13Rules ? draft.HeroAtSeat(seat) : draft.Roster[seat]`；验证交换前、成交后、冷启后三手势全一致。
   - **P1-3**：在 `RefreshHud()` 统一决定 `trainButton`/`trainLabel` 最终状态——`Session.V13Rules && allMax` 时 `SetActive(true)`、`interactable = false`、`Rect.name = "挑战进度"`、`text = ActiveBarText(...)`；非满阶时恢复 `Rect.name = "强化"` 并在 HUD 顶/副栏显示当前段主题目标（如 `"当前：铁骑穿阵 · 骑兵零抵城"`）。
   - **P1-5 UI**：`EndlessStage.Effects.cs` 的 `ApplyRequest` 消费 `r.Type == "synergy"`：首次触发画起手→接招连线 + 浮字提示（1.5s），后续高亮双方底栏将印，减闪仅保留文字；优先级：敌将警报/低城防 > 段末简报 > 联动提示。
   - **P2-4**：
     - 段首波（7/13/19/25/31/37...）弹出主题 + 动态敌将 + 目标短播报；
     - `EndlessStage.Choices.cs`（招募页）与 `EndlessStage.cs`（研习页）顶部增加当前段威胁 + 下段主题与动态敌将预告；招募页联动文案改用 `IsUnlockedIfHired` 并补缺失前置提示；
     - `EndlessStage.V13.cs` `DrawPreviewOverlay`：`WarningLine` 用 `Session.GetEndlessRoutePointAt(info.WarningLineTravel)` + 法向在古道真实位置画警戒横线；`Line`（黄忠/孙策）用 `GetNearestRoadPoint(info.Post)` 画指向古道的真实方向与射程指示；
     - `DrawV13ReportDetails` 补齐兵种实损明细、每组联动实伤与触发数、觉醒与关键牌、未完成段「未守完」、同版/旧版最佳对比。

---

### Batch 4：Rev 2 数值调优、唯一配置冻结与三套独立留出集验证（P1-7、P1-8）
1. 在 `EndlessV13Config.ForRevision(2)` 中迭代校准 Rev 2 参数（**测试驱动严禁传任何实验覆盖**），基于种子 `1~60`（模式 `01235678`，240 主样本 + 配对）调至**全部指标同时达标**：
   - 甲路第五席波差中位数：`3 ≤ med ≤ 7`
   - 乙路第五席波差中位数：`3 ≤ med ≤ 6`
   - 波差 ≥ 12 组数：`≤ 32/120`
   - 城破波次中位数：`47 ~ 55`
   - 总时长中位数：`≤ 830s`（并报告最慢 10%）
   - 自然满阶率：`45% ~ 65%`
   - **满阶后时长中位数：`≤ 270s`**
   - 精锐最后一击占比：`45% ~ 60%`
   - 8 组联动有效触发率：全部 **`≥ 70%`**
2. 逐局复核极端 >18 波种子（27, 32, 38, 41, 50, 55, 57）的改善前后对比，并验证主动换位对典韦等席位敏感将具有真实选择价值。
3. **冻结 `ForRevision(2)` 配置**，拆分原模式 9 为三套独立评估策略：
   - 策略 A：按敌情选牌（据当前段主题选对应破甲/冰控/群攻/破将牌）
   - 策略 B：甲乙混搭
   - 策略 C：主动换位（记录每局实际换位次数、换位武将、目标席次）
4. 在 **两批留出集** 运行并分开标明批次保存 CSV + 汇总脚本至 `.planning/endless-v13-round2-20261221/audit/`：
   - 原留出批：`101~160`（主样本 240 局 + 3 套独立策略各 60 局）
   - **全新未接触留出批：`201~260`**（主样本 240 局 + 3 套独立策略各 60 局）

---

### Batch 5：全量 C# 领域回归 + 内容校验 + 三分辨率 Unity 自动化验收
1. 全部 C# 测试（使用系统 `csc.exe /langversion:5 /warnaserror+`）：
   - `EndlessTests --compat`、`EndlessTests`（全量）、`EndlessV13Tests --all`（含 `--routes30`、P1/P2 全套正反例）、`FeedbackTests`、`DomainTests`（含全关模拟）、`MetaDomainTests`、`StoryDomainTests`、`RogueliteDomainTests`、`RaceTests`。
2. 内容校验：
   - `python tools/build_meta_content.py --verify-only`
   - `python tools/check_story_content.py`
   - `python tools/build_commercial_ui_v3.py --verify-only`
   - `python tools/build_hero_showcase_v4.py --verify-only`
3. 升级 `UnityGame/Assets/Editor/UiEndlessV11Checks.cs`（新增 `RunV13Round2Checks` 挂入 `EndlessV1`）：
   - 在 `1920x1080`、`1920x1200`、`2400x1080` 三种分辨率下以**规则 7**实测：
     - 换位前/成交后/冷启后：战场长按、将印长按、将印短按全部严格匹配实际武将；
     - 满阶挑战栏：早满、段中满、自然满阶、跨段、冷启、新局重置均可见且只读，未满阶可见当前主题目标；
     - 联动首次触发连线 + 文字、减闪仅文字、招募页搭档已觉醒正确状态 + 缺失条件；
     - 预告/警戒线/直线英雄真实道路预览 + 战报明细；
   - **必须使用 `read_file` 目视复核关键截图**（换位查阅、三分辨率满阶挑战栏、联动连线、预告与预览、战报），严禁只看退出码！
4. 运行 Unity 全量专项：`VerifyProject`、`EndlessV1`、`StoryV1`、`Meta`、`Roguelite`、`AudioRegressions` 全部 `Exit 0`。

---

### Batch 6：独立双端重构（Windows x64 + Android ARM64）与第二轮验收报告
1. 使用全新纯英文副本目录在 **A 盘**（剩余 ~68 GB，避开 F 盘空间风险）如 `A:\YanyiV13R2_<timestamp>\Game`，配置 `ALLUSERSPROFILE=C:\ProgramData`、`YANYI_STORY_CHECKER=...`、`BEE_BUILD_THREADS=6`，分别执行 `YanyiBuild.BuildWindowsEndlessV13` 与 `YanyiBuild.BuildAndroidEndlessV13`（均输出到独立 `Builds/EndlessV13/<new-timestamp>/`，绝不覆盖任何历史包，Android `versionCode` 递增至 `10004` 或确认不与旧复现包 `10003` 混淆）。
2. 复制产物回仓库独立目录 `UnityGame/Builds/EndlessV13/<new-timestamp>/`（不覆盖历史 `ReleaseV1RC3`、`ReleaseV1RC2`、`20261221-183951` 等），核验：
   - Windows x64 目录大小、主程序 SHA256、冷启动冒烟；
   - Android APK 大小、SHA256、`apksigner verify --verbose` 签名一致且 `arm64-v8a`、`com.course.yanyisandpan`。
3. 运行 `git diff --check`，生成改动文件哈希清单。
4. 编写正式第二轮验收报告 `docs/engineering/endless-v1-3-round2-acceptance-20261221.md`（并更新 `docs/engineering/endless-v1-3-final-handoff.md`），逐项对照提供：**失败前证据 → 修复方案 → 修复后证据 → 测试入口 → 原始 CSV/日志路径 → 明确披露未验项（Android 真机覆盖安装/后台恢复/高密度 P95 帧耗时、Windows 人工整局试玩、6 人玩家试玩）**。

---

## 2. 本机关键命令与环境提示（防踩坑）
- 本机 PowerShell 执行策略禁止直接运行 `.ps1`，**禁止使用 `-ExecutionPolicy Bypass`**。
  - 编译 C# 测试统一直接调用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll ...`。
  - 调用 Unity Editor (`F:\Development\Unity\Editors\6000.3.28f1\Editor\Unity.exe`) 统一使用 `System.Diagnostics.ProcessStartInfo`，设置环境变量 `ALLUSERSPROFILE=C:\ProgramData`、`YANYI_STORY_CHECKER`、`BEE_BUILD_THREADS=6`。
- 磁盘空间参考：A 盘 ~68 GB（推荐放 Android 构建纯英文副本）、C 盘 ~65 GB、F 盘 ~12 GB。
- 已落盘的基线证据（勿删勿改）：
  - `.planning/endless-v13-round2-20261221/baseline/guan-before.log`
  - `.planning/endless-v13-round2-20261221/baseline/rulesprobe-before.log`
  - `.planning/endless-v13-round2-20261221/diag/diag-before.log`
  - `.planning/endless-v13-review-20261221/`（Codex 首轮验收证据，原样保留）
