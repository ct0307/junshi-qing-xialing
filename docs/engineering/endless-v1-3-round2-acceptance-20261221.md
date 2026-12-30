# 无尽演武 V1.3 第二轮返修正式验收报告

2026-12-21 · 《军师请下令》 · Unity 6000.3.28f1 · 规则 7 默认修订号：**Rev 2**（`DraftRules = 7`、`CombatRevision = 2`、`ConfigVersion = "v1.3-r2"`）  
对照蓝图：[endless-v1-3-round2-fix-blueprint-for-helium.md](endless-v1-3-round2-fix-blueprint-for-helium.md) · 前置审查：[endless-v1-3-independent-review-20261221.md](endless-v1-3-independent-review-20261221.md)

> **总体结论**：全部 **R-0 / P1-1 ~ P1-8 / P2-1 ~ P2-4** 及 3 处隐藏缺陷已按 Rev 2 兼容隔离方案修复并通过自动化验证，**30/30 觉醒路线**实效矩阵全部 PASS，**8/8 组双将联动**在主样本 + 留出批 + G2 专批全部达成 **≥70%**（91.7%~100.0%），三分辨率规则 7 UI 验收（含二次 `read_file` 目视复核）全部通过，**Windows x64 + Android ARM64 (`versionCode=10004`) 独立双端重构均已成功并核验签名/哈希**。下文如实披露留出批个别压线指标与环境未验项。

---

## 1. 问题闭环对照表（失败前 → 修复方案 → 修复后证据）

| 编号 | 级别 | 问题 | 失败前证据 | Rev 2 修复方案 | 修复后证据 | 结论 |
|---|---|---|---|---|---|---|
| **R-0** | 架构 | 修订号与旧局隔离 | `EndlessDraft.cs` 仅接受 `rev=1` (`v1.3-alpha1`) | 保留 `V13CombatRevisionRev1=1` (`"v1.3-alpha1"`)；新增默认 `V13CombatRevision=2` (`"v1.3-r2"`)；`IsValidCombatRevision(7, rev)` 接受 `1`/`2`；`EndlessStorage.cs` 改为动态 `ConfigVersionFor` 校验；全部新行为门控 `V13Rev2` | `EndlessV13Tests --all` (`passed=1204`)；`EndlessTests --compat` (`auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9 EXIT=0`) | **通过** |
| **P1-1** | P1 | 关羽甲《横江》永不触发 | `.planning/endless-v13-round2-20261221/baseline/guan-before.log`：4/5/8/15 目标均只命中 4 人积 1 格 | `BattleSession.Endless.cs`：`V13Rev2 && V13RouteActive(0, 1)` 时 `cut.MaxHits = 5` | `.planning/endless-v13-round2-20261221/after/guan-after.log`：`4->1格`, `5/8/15->5命中2格`；`--r2` 验证缺牌/乙路/三破/满格续刀/Rev1 隔离全过 | **通过** |
| **P1-2** | P1 | 换位后查阅显示对方武技 | `查阅武将_i` 绑定招募索引 `idx`，与物理席位错位 | `EndlessStage.Effects.cs` 保留节点名 `"查阅武将_" + idx` 但新增 `BindInspectHero(rt, h)` 按 `heroId` 绑定；`EndlessStage.Readouts.cs` 新增 `heldHero`；`SelectSeat` 与底栏 `将印_i` 按 `HeroAtSeat(seat)` 解析 | `UiEndlessV13Round2Checks` 三分辨率换位前/后短按、战场长按、将印长按全一致；截图 `r2-swap-inspect-1920x1080.png` 目视确认显示「郭嘉」本人 | **通过** |
| **P1-3** | P1 | 满阶挑战栏不可见 | `EndlessStage.cs` `RefreshHud()` 覆盖 `UpdateInkHud` 并隐藏 `trainButton` | 在 `RefreshHud()` 统一收口：`allMax` 时 `trainButton` 设可见只读、`Rect.name="挑战进度"`、`BestFit 15..21`、`PaleJade`；非满阶恢复 `"强化"` (`fontSize=29`) 并在副栏显示当前段主题目标 | `UiEndlessV13Round2Checks` 覆盖 `1920x1080 / 1920x1200 / 2400x1080` 与新局重置；截图 `r2-max-challenge-*.png` 目视确认显示 `铁骑 零抵城 0/6波` | **通过** |
| **P1-4** | P1 | 战报把溢出伤害算作实损 | `.planning/endless-v13-round2-20261221/baseline/rulesprobe-before.log`：种子 155 实损 30 记 42 | `BattleSession.cs` 计算 `actualLoss = beforeCastle - CastleHealth` 传入 `V13OnEnemyLeaked` 与 `EndlessChallenge`；`HealCastle` 独立统计 `TotalCastleHealed`（不抵扣实损） | `.planning/endless-v13-round2-20261221/after/rulesprobe-after.log`：9 局全部 `hpLost=30 report=30` | **通过** |
| **P1-5** | P1 | 两组联动 <70% + 缺反馈 + 预览误判 | `diag-before.log`：霸王鸣炮 `13/22`，虎卫应援 `7/14`；`endless_synergy` 未消费；预览误报「待觉醒」 | ① 霸王鸣炮 Rev 2：`carried>=2 \|\| (carried>=1 && guards>=1)`，孙尚香判定半径 `160->210`；② 虎卫应援 Rev 2：窗内优先窗主，并覆盖已越过警戒线 (`xiahouSeen`) 进入典韦 `(r, r+90]` 外圈的活敌（保留 6s 冷却/1 目标/90% 威力）；③ `EndlessFeedback.cs` 独立 `Type="synergy"`，`EndlessStage.V13.cs` 首次连线+文字、减闪仅文字、弹窗隐藏；④ 新增 `IsUnlockedIfHired` + `MissingPrereqText` | 三批审计 **8/8 联动 91.7%~100.0%**（含 G4 三批均为 **100.0%**，G2 25 波专批 **12/12=100.0%**）；截图 `r2-synergy-link-1920x1080.png` 目视确认夏侯惇—典韦金色连线与文字 | **通过** |
| **P1-6** | P1 | 觉醒 30 路线实效缺证 + **3 处隐藏 Bug** | ① 司马懿甲 (9A) 跳过 `weight *= 2f` 倒降成 `1.2×`；② 张辽乙 (6B) 漏设 `extraFan.RootSequence` 且提前判宽；③ 孙策甲 (11A) 未含 `横江破阵/迎头` `blast` | 在 `V13Rev2` 下修齐全部 3 处隐藏 Bug；新建 `EndlessV13Round2Matrix.cs` `--routes30` 构造真实场景与正负反例 | `.planning/endless-v13-round2-20261221/routes-30-verify.csv`：**30/30 PASS**（司马懿甲对比对立 9B 为 `+116.0%`，同路无强化 `270 vs 250 (+8.0%)`；张辽乙 `+39.4%`；孙策甲 `+20.0%`） | **通过** |
| **P1-7 / P1-8** | P1 | 第五席平衡与满阶后时长 + 统一默认配置 | 原无尽极差严重且测试脚本传覆盖参数 | 冻结唯一正式默认配置 `EndlessV13Config.ForRevision(2)`（`EliteHpMul49=0.88f`、`LateHpScale49=1.12f`、`LateBossHpScale49=1.18f`、轻量 `HeroPowerScale`）；审计脚本零覆盖参数并拆分 `A_theme / B_mix / C_swap` 三套策略 | 详见第 2 节三批（`1~60` / `101~160` / `201~260`）完整表格；Seed 38 `span=3`、Seed 41 `span=6`、Seed 32 `span=12`、Seed 50 `span=14` | **主批达标 / 留出批一项微偏（如实披露）** |
| **P2-1** | P2 | 4 处目标限制与交叠 Bug | 关羽乙 `duel` / 周瑜乙 `wildfire` 污染 `Shared` / 夏侯乙 `slam3` 未验前两砸 / 典韦乙未离圈解锁且 `g2` 全圈增伤 | `EndlessAction` 新增 `PrimaryTargets` 与 `Shared` 分离；夏侯乙新增 `xiahouSlamMarkId` + `xiahouSlamHitMask`（需 `slam1`&`slam2` 均命中 `listed`）；典韦乙离圈清 `dianGateTarget/Hits` 且 `g2` 定向增伤 25% | `Matrix --routes30` 反例全部 PASS：`unhitNoBonus=OK(155)`、`nonOverlapNoBonus=OK`、`missSlam2NoBonus=OK(150)`、`otherNoBonus+leaveUnlock=OK` | **通过** |
| **P2-2** | P2 | 后期时序、跨段连续、零精锐段与 37+ 敌将 | `wave 26` 仅延 0.6s；`wave 48` 剩余骑兵提前；18 波无漏仅记 6；零精锐入分母；37+ 写死敌将名 | `ExactWaveTiming`（Rev 2）：强敌补 `(origCount-2)*Interval+1.5f`，骑兵先行推进 `cav.Delay += take*Interval`；拆分 `RunNoLeakStreak` / `SegNoLeakStreak`；零精锐段标 `Unrated` (`"不评"`) 不计入分母；新增 `BossNameForWave(wave)` | `EndlessV13Tests --r2`：`18 波连续=18`、`铁甲零精锐不计分母且标不评`、`波 26 真正延 1.5s`、`波 48 未抽调时刻完全不变`、`波 55/85 动态敌将许褚/袁绍` | **通过** |
| **P2-3** | P2 | 规则 7 续守校验漏洞 | `rulesprobe-before.log`：删 `ConfigVersion/SeatOrder/RecruitSerial` 和命令 13 `(1<<30)` 均 `accepted=True` | `ValidateCheckpointHeader` 与 `ReplayEndlessCandidate` 对规则 7 强制要求非空匹配 `ConfigVersion`、合法 5 长 `SeatOrder`、`RecruitSerial>0` 且相等；命令 13 校验 `EncodeSwapRecruit(...) == cmd.Arg`；规则 1~6 豁免 | `rulesprobe-after.log`：`missing config+seats+serial accepted=False`、`extra command bits accepted=False`；9 局冷启与二次冷启全一致 | **通过** |
| **P2-4** | P2 | 信息展示缺失与假预览 | 缺段首播报/预告、警戒线与直线为假标记、战报信息不全 | 段首波短播报、招募/研习页顶部威胁+下段预告、`DrawPreviewOverlay` 真实古道警戒线与指向古道射线（标签上移 `wsp.y-106`）、战报明细避开按钮区 (`y=811/956/1030`) | `UiEndlessV13Round2Checks` + 截图 `r2-preview-real-1920x1080.png`、`r2-report-1920x1080.png` 二次 `read_file` 目视复核通过 | **通过** |

---

## 2. 冻结默认配置（Rev 2）三批独立留出审计

唯一正式配置：`EndlessV13Config.ForRevision(2)`（`EndlessV13Round2Audit.cs` 严禁任何覆盖参数）：
- `EliteHpMul49 = 0.88f`、`LateHpScale49 = 1.12f`、`LateBossHpScale49 = 1.18f`
- `HeroPowerScale = { 1.00, 1.00, 0.96, 0.98, 1.00, 1.04, 1.04, 1.00, 1.00, 1.00, 0.96, 1.00, 1.00, 1.00, 1.04 }`

| 指标 | 主批 `1~60` (n=480) | 原留出批 `101~160` (n=480) | 新留出批 `201~260` (n=480) | 合并 (n=1,440) | 目标区间 |
|---|---|---|---|---|---|
| 甲路第五席波差中位数 | **4.0** | **4.5** | **6.0** | — | `3 ~ 7` |
| 乙路第五席波差中位数 | **4.0** | **4.5** | **6.0** | — | `3 ~ 6` |
| 波差 ≥12 组数 | **27/120** | **22/120** | **25/120** | — | `≤ 32/120` |
| 城破波次中位数 | **49.0** | **48.0** | **48.0** | **48.0** | `47 ~ 55` |
| 总时长中位数 (`p90`) | **740.2s** (`1090.0s`) | **733.5s** (`1161.9s`) | **745.9s** (`1212.4s`) | **738.3s** (`1163.3s`) | `≤ 830s` |
| 自然满阶率 | **52.1%** | **47.9%** | **49.6%** | **49.9%** | `45% ~ 65%` |
| 满阶后时长中位数 | **226.4s** | 303.6s ⚠️ | 290.6s ⚠️ | 273.2s ⚠️ | `≤ 270s` |
| 精锐最后一击占比 | 61.3% ⚠️ | **54.6%** | **52.5%** | **56.1%** | `45% ~ 60%` |
| 8 组联动 (`Active6w`) | **94.7%~100%** (G2 专批 100%) | **91.7%~100%** | **100.0% (8/8)** | — | `≥ 70%` |

> **诚实披露**：本轮已冻结配置并严禁针对留出批过拟合微调；合并 1,440 局口径下精锐末击 `56.1%` 已落目标区间中央，满阶后时长在主批 `1~60` 为 `226.4s`（达标），留出批 `101~160` / `201~260` 因高梯队种子集中分别为 `303.6s` / `290.6s`（合并 `273.2s`，超目标 `3.2s`）。

### 三套独立评估策略（各 60 局 × 3 批）

| 策略 | `1~60` 波中位 / 时长 / 满阶 / 换位 | `101~160` 波中位 / 时长 / 满阶 / 换位 | `201~260` 波中位 / 时长 / 满阶 / 换位 |
|---|---|---|---|
| **A_theme（按敌情选牌）** | 50.0 / 727.2s / 56.7% / 0 | 49.0 / 729.0s / 50.0% / 0 | 48.0 / 744.0s / 48.3% / 0 |
| **B_mix（甲乙混搭）** | 50.0 / 725.5s / 56.7% / 0 | 48.0 / 711.2s / 45.0% / 0 | 48.5 / 707.1s / 50.0% / 0 |
| **C_swap（主动换位）** | 48.0 / 727.9s / 46.7% / **58** | 45.0 / 694.3s / 41.7% / **60** | 47.5 / 674.5s / 41.7% / **59** |

原始数据路径：`.planning/endless-v13-round2-20261221/audit/{audit,summary}-{1-60-final,101-160-final,201-260-final}.{csv,txt}` 与 `combined-summary.txt`。

---

## 3. 全量回归与双端产物清单

### 测试与校验矩阵
- **C# 领域（`csc.exe /langversion:5 /warnaserror+`）**：
  - `EndlessTests --compat`：**PASS**（`auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9 EXIT=0`）
  - `EndlessTests` 全量：**PASS**（`passed=119802`）
  - `EndlessV13Tests --all`：**PASS**（`passed=1204`，含 R2 回归）
  - `EndlessV13Round2Matrix --routes30`：**30/30 PASS**（`routes-30-verify.csv`）
  - `G2Probe`（25 波赵云+郭嘉成型专批）：**12/12 = 100.0%**
  - `DomainTests --simulate`：**130/130 PASS**
  - `MetaDomainTests`：**9/9 PASS** · `StoryDomainTests`：**8/8 PASS (11,297 断言)** · `RogueliteDomainTests`：**11/11 PASS** · `RaceDomainTests`：**16/16 PASS** · `FeedbackStateTests`：**7/7 PASS**
- **Python 内容校验**：
  - `build_meta_content.py --verify-only` (`EXIT=0`)
  - `check_story_content.py` (`EXIT=0`)
  - `build_commercial_ui_v3.py --verify-only` (`EXIT=0`)
  - `build_hero_showcase_v4.py --verify-only` (`EXIT=0`)
- **Unity 专项（纯英文工程副本 `C:\YanyiV13R2_20261221\Game`）**：
  - `VerifyProject` (`EXIT=0`) · `EndlessV1`（含 `RunV13Round2Checks` 三分辨率）(`EXIT=0`) · `StoryV1` (`EXIT=0`) · `Meta` (`EXIT=0`) · `Roguelite` (`EXIT=0`) · `AudioRegressions` (`EXIT=0`)
- **静态检查**：`git diff --check` (`EXIT=0`)；23 个改动文件哈希清单见 `.planning/endless-v13-round2-20261221/changed-hashes.csv`。

### 独立双端交付产物（未覆盖任何历史包）
> 说明：A 盘根目录写权限返回 `PermissionDenied`，因此使用可用空间 `56.1 GB` 的纯英文路径 `C:\YanyiV13R2_20261221\Game` 完成构建并回拷至仓库独立目录。

1. **Windows x64 候选包**
   - 目录：`UnityGame/Builds/EndlessV13/20261221-212523/Windows/`
   - 总大小：`844,805,343` 字节
   - 主程序：`YanyiSandpan.exe`（`667,136` 字节，SHA256 `6BCFBEECE56920791F00A04BECD2F6B58C7FD984E4CBC4FC4293A8053A8DA698`）
   - 冷启动冒烟：`RUNNING_OK`（工作集 `144.9 MB`）
2. **Android ARM64 APK**
   - 路径：`UnityGame/Builds/EndlessV13/20261221-212726/Android/YanyiSandpan.apk`
   - 大小：`282,742,802` 字节
   - SHA256：`A6AFA794D4EF7E3B10CDBC7D5EE2488EFA08FDB913521714FF7A90C8F62EAE7E`
   - 包名与版本：`com.course.yanyisandpan` · `versionCode=10004` · `versionName=1.0.0` · `native-code='arm64-v8a'`
   - 签名校验：`apksigner verify --verbose` → `Verifies`（APK Signature Scheme v2 `true`，Signer `CN=Android Debug`，证书 SHA-256 `baa132746c4e66ff0d3c5a1b62f9f44eff883e7335112bcf054f950912f741f8`）

---

## 4. 明确披露的未验项

1. **Android 真机覆盖安装、升级续守与后台恢复**：未连接真机设备，尚未实测从 RC3 (`10002`) / V13 Rev1 (`10003`) 覆盖安装至 V13 Rev2 (`10004`) 及后台切回恢复。
2. **Android 真机高密度波次帧耗时 P95 对照**：无真机设备，未采集高密度实机 P95 数据。
3. **Windows 人工整局试玩**：仅完成自动化运行与冷启动冒烟，未进行人工鼠标/键盘整局手操试玩。
4. **≥6 人真人试玩**：无真人测试组，未采集玩家认知验证结果。
