# 无尽演武下一阶段优化（修订 13 / `v2.0-rc11`）修改清单与验收报告

日期：2026-12-30  
依据方案：`docs/engineering/军师请下令-无尽演武下一阶段优化方案.docx`（基于叠峡回澜、规则 8、战斗修订 12 `v2.0-rc10`）  
结论：**全部四段优化功能、隔离演练、模拟对照、Codex L5 交叉审查及修复、Unity 编译与三分辨率实机截图检查、双端 `Latest` 试玩包已全部完成并通过对应自动化验证；保留正式默认新局入口为修订 12（`v2.0-rc10`），通过帅帐独立入口开放修订 13 试玩与演练（原因见下文放行判定）；真机 30 分钟连续压力与 12 人真人试玩待外部环境/人员补验。**

---

## 一、核心修改清单

| 模块 | 文件路径 | 主要改动 |
|---|---|---|
| 修订登记与兼容 | `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs` | 新增 `V2CombatRevisionRc11 = 13`（`v2.0-rc11`）；放行修订 `1..13`，拒绝 `14+`；默认 `V2CombatRevision` 暂保持修订 `12`（`v2.0-rc10`），旧逻辑与旧档完全保留。 |
| 存档与隔离印记 | `UnityGame/Assets/Scripts/Domain/EndlessSave.cs` | `EndlessCheckpoint` 新增可选 `OrderState`（修订 `12` 及更早恒为 `null`）；新增隔离的 `EndlessDrillRecords` / `EndlessDrillBestEntry` / `EndlessDrillBadge`（含空元素防御与最佳波次-原因同步更新）。 |
| 军令/战约/事件/选敌 | `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessOrders.cs`（新增） | 实现纯 C# 5、零 Unity 依赖、可确定性回放的修订 13 核心逻辑：`万箭齐发`（半径 `155`、最多 `10` 名非首领、普兵 `24%` / 精锐与支援 `12%`、先盾后血、不暴击/不触发合击、独立记账）、`固守城门`（`6` 战斗秒、`5` 点非首领抵挡、首领穿透、背水禁用、全挡仍计漏兵）、命令号 `22/24/25/26`（`23` 预留给斩将夺旗并拒绝执行）、三段提示、近六波统计、首漏/实损即时记账、战约「先破铁壁 / 守住渡口」（统一 `CanAssignContract()` 资格校验与城破终止）、局内事件「渡口来报」、`HasDenseNonBossCluster()` 无分配密集度采样、以及关羽/黄忠/周瑜选敌辅助。 |
| 战斗主流程接线 | `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | 仅在 `HasOrderSystem` 下接入开波、诊断采样、漏兵前固守抵消→背水→实损记账、清波收入/战约/提示/断点流程；修订 `12` 及战役模式零变化。 |
| 回放与断点校验 | `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs` | 接入 `InitOrderSystem()`、`OrderState` 强制校验（修订 `13` 缺失或篡改即拒绝）、命令 `22..26` 回放分发。 |
| 护盾/背水/经济/三将路线 | `BattleSession.EndlessRc7.cs`、`BattleSession.EndlessRc7Enemies.cs`、`BattleSession.EndlessRc7Heroes.cs`、`BattleSession.EndlessV2.cs`、`EndlessV2Economy.cs` | 背水重载体支持传入固守后剩余伤害；跟踪许褚首面自盾举盾/破盾/到期/未开盾即击破；记录受控命中与战术触发；接通可选背水减价开关（实测仅 `10.3%` < `30%`，默认关闭）；实现修订 13 关羽/黄忠/周瑜六路差异化逻辑并完成单系数 `+5%` 试调（关羽甲 `1.35→1.42`、周瑜乙 `1.50→1.58`）。 |
| 隔离存储 | `UnityGame/Assets/Scripts/Presentation/EndlessStorage.cs` | 新增独立键 `drill_records` 与 `last_defeat_snap`（FNV-1a 校验），绝不写入正式 `slot0/slot1/records`。 |
| 计策/演练/战报/提示 UI | `UnityGame/Assets/Scripts/Presentation/EndlessStage.Orders.cs`（新增） | 相邻 `军令` 印章放置 `计策` 入口（`148×108` 热区），展开暂停并绘制半径 `155` 实时预览圈，点外侧取消零扣费并恢复原倍速；单槽战局提示条；「渡口来报」默认折叠条（`y=616` 避开提示条）；战约角标；固守徽标；帅帐「重演险局 (27–29波)」「许褚铁壁 (第24波)」及印记汇总；固定起点断点缓存；回放校验通过后原子提交模式状态；演练统计重置隔离。 |
| 界面分部接线 | `EndlessStage.cs`、`EndlessStage.Guijin.cs`、`EndlessStage.V2Hud.cs`、`EndlessStage.Rc7.cs`、`EndlessStage.V2Feel.cs`、`EndlessStage.InkUI.cs` | 接入帅帐演练按钮排版（消除与三将/五将副标题重叠）、`计策` 入口替代被动状态签、研习重抽机会成本文案与聚焦说明、觉醒取舍与队友能力提示、军议近六波实绩与下段预告分离展示、城破战报「首破→末破」与「重演险局」按钮、个人败局首漏前快照只读保存。 |
| 审计与测试 | `EndlessOrderTests.cs`、`Run-EndlessOrderTests.ps1`、`EndlessNextAudit.cs`、`Run-EndlessNextAudit.ps1`、`EndlessRc7Audit.cs`、`Run-EndlessRc7Audit.ps1`、`UiEndlessOrdersChecks.cs`、`tools/Build-Game.ps1`、`EndlessRc7Tests.cs`、`EndlessV2Tests.cs` | 扩展 `EndlessRc7Audit` 支持 `-Road original/diexia`、`-Revision`、`-PerRunRandom`、`-DumpCommands`（默认保持原路修订 12）；新增 `EndlessOrderTests`（`74` 项断言）与 `EndlessNextAudit`（`diag/rescue/routes/full` 四模式）；新增 `UiEndlessOrdersChecks` 三分辨率验收并接入 `Build-Game.ps1 -Target EndlessOrders`。 |

> 未触碰范围：五关战役、三将演武 B7、PVP 模块、历史 `Baseline-RC8` 归档及既有美术基准原图。

---

## 二、逐阶段模拟与诊断结果

### 1. 第一段：第 26 波末复现与第 27 波急跌诊断（`.planning/endless-next-phase1/diag/`）
- 修订 12 种子 1 不刷新策略连续 3 次复跑状态完全一致：`castle=30 | funds=225 | leaks=0 | cleared=26`。
- 修订 13 第 26 波末断点回放一致：`castle=30 funds=225 leaks=0`。
- 第 27 波根因对照：
  - `baseline`：第 27 波触发背水，第 28 波城破，累计漏兵 `32`；
  - `no_gaoshun_guard`：漏兵 `36`；
  - `delay_0.4`：漏兵 `30`；
  - `delay_0.8`：漏兵 `32`。
- 阵容命中核查：张飞 `15,287` / 周瑜 `15,577`（群清）vs 张辽 `1,070` / 孙策 `702` / 甘宁 `1,015`（三名单体）。结论：非高顺护卫或末批叠兵所致，按方案**保留出兵原值**。

### 2. 第一段：救场对照（32 危局 + 10 稳局，`.planning/endless-next-phase1/`）
- 叠峡古道实测总长 `5324.6 px`；首轮 `Progress >= 0.88`（约距城门 `639 px ≈ 8.52 s`）触发 `4 s` 固守导致 `40/40` 次提前过期（`blocked > 0` 为 `0/40`）。修正为按真实抵城 ETA 触发后三轮对照结果：

| 参数组 | volleyBetter | guardBetter | ties | volleyBeatNone | guardBeatNone | 固守有效触发 |
|---|---:|---:|---:|---:|---:|---:|
| `3 挡 / 4s`（提案初值） | 6 | 4 | 22 | 6 | 5 | 24/32（均挡 2.12） |
| **`5 挡 / 6s`（最终锁定）** | **5** | **4** | **23** | **6** | **6** | **24/32（均挡 3.25）** |
| `5 挡 / 8s` | 5 | 4 | 23 | 6 | 6 | 无新增收益 |

### 3. 第二段：三将六路 360 局对照与背水军功差额（`.planning/endless-next-phase2/`）
- 背水清波后差 `1~20` 军功样本：`23/224`（`10.3%` < 方案 `30%` 门槛，中位数 `104`）→ **不启用背水研习减 10 点**。
- `routes_v2`（关羽甲 `1.35→1.42`、周瑜乙 `1.50→1.58` 单系数 `+5%` 试调后）：
  - **关羽**：甲路破盾大幅领先（`141~219` vs `119~130`，`+19%~+68%`），留出批漏兵 `15.4 → 10.8`（`-30%`）；乙路对敌将伤害显著领先（`1.65~2.37M` vs `0.55~1.56M`）。
  - **黄忠**：甲路对敌将伤害更高（T0 `+9%~+13%`）；乙路漏兵显著更少（留出批 T0 `7.7` vs `10.3`，`-25%`；主批 T0 `12.9` vs `16.2`，`-20%`）。
  - **周瑜**：甲路受控命中大幅领先（`31.3~41.5k` vs `20.1~30.7k`，`+35%~+56%`）；乙路总伤与甲路基本持平、主批漏兵 `10.1 → 8.7`。
  - **结论**：关羽与黄忠在主批与留出批同向实现 `≥10%` 双向优势互换，满足第二段放行条件。

### 4. 第四段：1,440 局配对对照（主批 `1–60` + 留出 `101–160`，`.planning/endless-next-phase4/full_1440/`）

| 批次 | 修订 | 城破 | 截尾(38分) | 过18波 | 过30波 | 过42波 | 首漏后≤4波城破 | 观察足4波口径 | 均值(箭雨/固守/挡损) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| 主批(1–60) | 12 | 299 | 61 | 348 | 256 | 125 | 243/299 (81.3%) | 243/313 (77.6%) | 0 / 0 / 0 |
| 主批(1–60) | 13 | 303 | 57 | 348 | 258 | 124 | 254/303 (83.8%) | 254/316 (80.4%) | 2.69 / 0.59 / 2.02 |
| 留出(101–160) | 12 | 313 | 47 | 342 | 254 | 111 | 257/313 (82.1%) | 257/326 (78.8%) | 0 / 0 / 0 |
| 留出(101–160) | 13 | 316 | 44 | 340 | 253 | 113 | 253/316 (80.1%) | 253/323 (78.3%) | 2.68 / 0.61 / 2.27 |
| **合计** | **12** | **612** | **108** | **690** | **510** | **236** | **500/612 (81.7%)** | **500/639 (78.2%)** | **0 / 0 / 0** |
| **合计** | **13** | **619** | **101** | **688** | **511** | **237** | **507/619 (81.9%)** | **507/639 (79.3%)** | **2.69 / 0.60 / 2.15** |

- 主力策略过 30 波变化：`SmartReroll 118→117 (-0.8%)`、`FixedCaptain 118→119 (+0.8%)`、`Balanced 117→117 (0.0%)`（通过 `≤5 pp` 门禁）。
- **未达标项**：合计「首漏后 ≤4 波城破」未下降 `10 pp`（留出批 `-2.0 pp`，合计 `+0.2 pp`）。故按方案要求，**正式默认入口保留修订 12，修订 13 通过独立演练入口提供完整试玩**。

---

## 三、自动化测试、交叉审查与 Unity 实机验证

| 验证项 | 命令/方法 | 结果 |
|---|---|---|
| 军令/战约/回放/兼容性 | `Run-EndlessOrderTests.ps1` | 通过（`74` 项断言） |
| RC7/RC8 专测 | `Run-EndlessRc7Tests.ps1` | 通过（`561` 项，`RC8 lastStand=27 checkpoint=27 hp=9`） |
| 15 将专测 | `Run-EndlessRc7HeroTests.ps1` | 通过（`1386` 项） |
| 无尽 V2 全量 | `Run-EndlessV2Tests.ps1` | 通过（`32151` 项） |
| 无尽 V1.3 全量 | `Run-EndlessV13Tests.ps1` | 通过（`67` 项，注：修复前基线全量跑通，末轮仅改动修订 13 分支） |
| 无尽 V1 全量 | `Run-EndlessTests.ps1` | 通过（修复前全量跑通） |
| 战役规则与五关模拟 | `Run-Tests.ps1 -Simulate` | 通过 `143`，失败 `0`（含五关战役与归津新版五关） |
| 内容配置校验 | `build_meta_content.py --verify-only` / `build_game_content.py --verify-only` | 全部 OK |
| RC7 审计工具自检 | `Run-EndlessRc7Audit.ps1 -CompileOnly` | `RC7_AUDIT_SELF_TEST OK` |
| Codex L5 只读交叉审查 | `invoke-codex.ps1 -Action review`（首轮 `review-codex-orders-01.md` + 增量 `review-codex-orders-02.md`） | 首轮 3 P1 / 4 P2 / 2 P3 已全修；复审 **0 P1**，发现 3 P2 / 3 P3，已修 5 项（剩首次生成同步耗时待真机测） |
| Unity 工程校验 | `Build-Game.ps1 -Target Verify` | 通过（`19s`） |
| Unity `EndlessOrders` | `Build-Game.ps1 -Target EndlessOrders` | 通过；已目检 `1920×1080`、`1920×1200`、`2400×1080` 截图，修复暂停预览禁用 Bug、军令小签重叠、描述换行、聚焦提示贴边与超宽屏遮罩 |
| Unity `EndlessV2` | `Build-Game.ps1 -Target EndlessV2` | 通过（`8741` 项，`2400x1080 maxHeroPostDisp=1.2px`） |
| Unity `EndlessV1` | `Build-Game.ps1 -Target EndlessV1` | 通过（`C1/C2` 坐标误差 `0.000` 像素） |

---

## 四、双端试玩包产出

- **Windows 试玩包**：`F:\Development\JunshiBuilds\Latest\Windows\YanyiSandpan.exe`（`667,136` bytes，总目录约 `1.36 GB`，`2026-12-30 11:27:18`，SHA-256：`6BCFBEECE56920791F00A04BECD2F6B58C7FD984E4CBC4FC4293A8053A8DA698`）
- **Android 试玩包**：`F:\Development\JunshiBuilds\Latest\Android\YanyiSandpan.apk`（`280,296,591` bytes，`2026-12-30 11:29:49`，SHA-256：`5396F26BA07B1613A2BB0EE27DC658EB1E1022C5723BC5AF5F6AE2B2209AF0A6`）
- **Baseline-RC8**：`F:\Development\JunshiBuilds\Baseline-RC8`（修改时间保持 `2026/12/25 22:14:41`，未覆盖）
- 注：`F:\Development\JunshiBuilds\Latest\SHA256SUMS.txt` 中 `Android\YanyiSandpan.apk` 行未随最新 APK 自动刷新，交付报告已采用 `Get-FileHash` 实测值。

---

## 五、未解决问题与待验项（诚实声明）

1. **未达 10 pp 翻盘门禁**：1,440 局配对中修订 13「首漏后 ≤4 波城破」合计 `81.9%` vs 修订 12 `81.7%`（留出批 `-2.0 pp`），因此尚未将正式默认新局切换至修订 13，仍以帅帐独立演练入口开放。
2. **救场对照 `guardBetter` 为 `4/32`（门槛 `5`）**：在 `32` 个危局中有 `23` 个因单波溃堤过重（30~100 人）导致两道令均打成平手；建议后续扩样至 `60+` 危局，或进一步评估针对后期指数波次的缓压曲线。
3. **周瑜乙路「赤壁鏖兵」未明显拉开甲路**：`+5%` 后总伤基本持平，后续可观察火场覆盖半径或延迟爆燃机制。
4. **首次进入固定演练的同步构建耗时（Codex 复审 P2-3）**：已加静态内存缓存使二次进入零耗时，但进程冷启后首次点击仍会在主线程跑至多 `60,000` Tick，建议后续改为预置校验断点资源或分帧异步准备。
5. **安卓真机实测待验**：当前无两档实体安卓设备，未完成连续 30 分钟运行、帧耗时 P95、温升、误触及后台切回实测。
6. **真人试玩待验**：尚未组织 12 名真人（新手/熟手各半）进行对比试玩及 48~72 小时回访。
7. **未提交的 PVP 文件提示**：工作区存在并行/历史未跟踪 PVP 改动，本次未修改；构建时已按现状打包。
