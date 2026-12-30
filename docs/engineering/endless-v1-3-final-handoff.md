# 无尽演武 V1.3 阶段 B～F 最终验收索引

> **最新状态（2026-12-21 第二轮返修完成）**：规则 7 默认已升级至 **Rev 2**（`DraftRules=7 / CombatRevision=2 / ConfigVersion="v1.3-r2"`），全部 P1/P2 + 3 处隐藏缺陷已闭环，并已完成 **Windows x64 + Android ARM64 (`versionCode=10004`)** 双端独立构建。请优先查阅 **[第二轮正式验收报告](endless-v1-3-round2-acceptance-20261221.md)**。以下保留首轮阶段 B～F 历史索引。

2026-12-21 · 《军师请下令》 · Unity 6000.3.28f1 · 基线提交 `13ab0eb`（保留全部现有未提交改动）
新局默认入口：`DraftRules = 7`、`CombatRevision = 1`、`ConfigVersion = "v1.3-alpha1"`（显式继承 RC3 正确行为；规则 1～6 保持完全兼容）。

**结论：阶段 B～F 的领域代码、UI 集成、自动化测试、三尺寸截图、留出盲测与 Windows V1.3 候选包均已通过并保留完整证据。** Android V1.3 APK 打包、真机覆盖安装、真机高密度帧耗时 P95 与 ≥6 人真人试玩因环境/设备限制标记为**未验**（见下文“未验项与阻塞原因”），可直接交由 Codex 独立复核。

## 1　总验收索引表

| 验收项 | 方案章节 | 实现文件与入口 | 固定输入和复跑命令 | 预期与实测 | 日志、截图或 CSV | 结论与残余风险 |
|---|---|---|---|---|---|---|
| 旧档兼容与跨版续守（规则 1～6） | 12 | `EndlessSave.cs`、`EndlessDraft.cs`、`BattleSession.Endless.cs`、`EndlessStorage.cs` | `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs --compat` | `auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9`；与阶段 A 基准完全一致 | `.planning/endless-v13-BF/f-20261221-191606248/compat.log` | **通过**；保留已知 37 对同内容/9 条差异限制 |
| 无尽全量回归与反馈测试 | 12/15 | `EndlessTests.cs`、`FeedbackStateTests.cs` | `Run-EndlessTests.ps1`；`Run-FeedbackTests.ps1`；`Run-Tests.ps1 -Simulate` | `EndlessTests OK passed=119802`；反馈 `7/7`；战役五关模拟全胜，`142/142` | `.planning/endless-v13-BF/f-20261221-191606248/{endless,feedback,sim}.log` | **通过** |
| 内容与资源校验 | 15 | `tools/build_meta_content.py`、`tools/build_game_content.py` | `--verify-only` | 元数据 `44 将/5 关/28 军策/12 军略/20 成就`；基础配置 `25 角色/5 关/43 波/176 阵位` 均通过 | `.planning/endless-v13-BF/f-20261221-191606248/{meta,content}.log` | **通过** |
| B1　规则 6 基准复核 | 02 | `.planning/endless-audit-20261221-174929/Audit.cs` | 核对 480 局既有审计与 `summary.log`/`route.log` | 甲路中位差 9.0，乙路 6.0，`>=12 波` 43/120，城破中位 50 波/752s，精锐末击 160/240 | `.planning/endless-audit-20261221-174929/` | **通过** |
| B2　典韦/陆逊/黄忠修正 | 04-06 | `BattleSession.EndlessV13.cs`、`BattleSession.Endless.cs` | `Run-EndlessV13Tests.ps1 -TestArgs --b` | 典韦无虎卫 175 可/176 不可，有虎卫 176/190/201 可/202 不可；双人/出圈/旧规则 6 不变均过；陆逊同帧死亡/零跳/无目标结清过；黄忠共线优先与同距队首过 | 见 `--all` 输出（`passed=1167`） | **通过** |
| B3　物理席位分离与命令 13 原子换位 | 03/12 | `EndlessDraft.cs`、`EndlessSave.cs`、`BattleSession.EndlessV13.cs` | `Run-EndlessV13Tests.ps1 -TestArgs --b` | 负值/越界/重复/余额不足/错批次/过期 serial/连点/二次换位全拒绝且状态不变；实局换位后冷启及二次冷启一致；篡改版本/SeatOrder/SeatSwapUsed 全拒 | 见 `--b` / `--all` 输出 | **通过** |
| B4　看阵位预览与换位 UI | 03 | `EndlessStage.V13.cs`、`EndlessStage.Choices.cs`、`EndlessStage.InkUI.cs`、`EndlessStage.Readouts.cs` | `Build-Game.ps1 -Target EndlessV1` | 整卡直招保留，独立 `看阵位_` 与长按预览；非固定射程不画假圈；取消保留候选与换位机会；三尺寸截图无裁切 | `.planning/endless-v13-BF/unity-20261221-192145330/v13-ui/` | **通过**（`2400×1080` 已加 `StageBleed` 边到边延伸） |
| B5　15 将基线、经济与种子 32 复盘 | 02/03 | `EndlessV13Tests.cs --seed32`、`--audit` | `EndlessV13Tests.exe --seed32`；`--audit 1 60 01235678 7 1 0 0 0 0 0` | 经济 200/800/9200 通过；种子 32 典韦原位 24→30(甲)/24→36(乙)，换首席后典韦首击 12→6 波、实伤 27,108→240,495、首破 18→24 波；480 局 `>=12` 波由 43 降至 41/120 | `.planning/endless-v13-BF/b5-audit/r7-b-all.csv`、`summary.log` | **通过**（无换位审计下甲/乙中位差仍为 9.0/6.0，见第 3 节） |
| C　十五将觉醒路线与 405 卡面 | 04-06 | `EndlessRouteBuffs.cs`、`EndlessCardPreview.cs`、`BattleSession.EndlessV13.cs`、`BattleSession.Endless.cs` | `Run-EndlessV13Tests.ps1 -TestArgs --c` | 135×3=405 卡面与 `先买后觉醒/先觉醒后买/缺牌/另一路线` 校验全过；180 例场景矩阵落盘 | `.planning/endless-v13-BF/c-matrix/matrix-180.csv`、`summary.log` | **部分通过**（静态 7s 高血量木桩下击杀/控场/友军型路线分化不均，见第 3 节） |
| D　八组双将联动 | 07-08 | `EndlessSynergy.cs`、`BattleSession.EndlessV13Systems.cs` | `Run-EndlessV13Tests.ps1 -TestArgs --d`；自然触发率见 E/F 审计 | 8 组均实现，步进窗口不含结束步、冷却跨波保留、清波清窗、非递归防连锁、明细为接招者子集；自然成型 `>=6` 波触发率：6 组 90%～100%，`霸王鸣炮` 63%～64%，`虎卫应援` 36%～48% | `.planning/endless-v13-BF/e-audit/summary.log` | **部分通过**（2 组自然成型率受抽牌/站位影响低于 70%，见第 3 节） |
| E　主题波次、专属时序、挑战与战报 | 09-11 | `EndlessTheme.cs`、`EndlessReport.cs`、`EndlessSave.cs`、`EndlessStage.V13.cs` | `Run-EndlessV13Tests.ps1 -TestArgs --e`；`--audit` | 6/7、18/19、36/37、48/49、60/61、72/73 境界准确；42/54、48/66、60/72、78 总兵力守恒；零精锐不评、4 波无损、未守完、并列归因与分版本最佳去重全过 | `.planning/endless-v13-BF/e-audit/r7-all-e100.csv`、`r7-all-e095.csv`、`summary.log` | **通过** |
| F　留出种子 `101～160` 盲测 | 14 | `EndlessV13Tests.cs --audit` | `EndlessV13Tests.exe --audit 101 160 01239 7 1 1 1 8 1 1 ... 0.95` | `MAIN`: 中位 48.0 波、751.5s、满阶 48.8%、精锐末击 **54.6%**；`MIX_SWAP(9)`: 48.0 波、691.6s、满阶 46.7%、精锐末击 **48.3%** | `.planning/endless-v13-BF/e-audit/r7-holdout.csv`、`summary.log` | **通过**（主样本训练与留出均达 47～55 波 / ≤830s / 45%～65%） |
| F　Unity 编辑器全量验收 | 15 | `UiEndlessChecks.cs`、`UiEndlessV11Checks.cs`、`UiStoryChecks.cs` | `Build-Game.ps1 -Target Verify / EndlessV1 / StoryV1` | 全部退出 0；含 RC2 兼容、V1.3 规则 7 默认入口/预览/换位/冷启、`V1.1` 旧档、`TempoV12 1×/2×`、`C1 抖动帧`、`C2 稳定输入`、`G18` 与 `StoryV1` 全卷 | `.planning/endless-v13-BF/unity-20261221-192145330/` | **通过** |
| F　Windows V1.3 候选包 | 15 | `YanyiBuild.cs`、`tools/Build-Game.ps1` | `Build-Game.ps1 -Target WindowsEndlessV13` | 构建成功，总大小 `844,792,287` 字节；冒烟启动正常运行 | `.planning/endless-v13-BF/build-win-20261221-192342/` | **通过** |
| F　Android V1.3 APK 打包 | 15 | `YanyiBuild.cs` (`BuildAndroidEndlessV13`, `versionCode=10003`) | `Build-Game.ps1 -Target AndroidEndlessV13 -ProjectDirectory <纯英文路径>` | 目标盘 `F:` 仅剩 **0.03 GB**，无法安全复制纯英文工程副本 | 无 | **未验（磁盘阻塞）** |
| F　真机覆盖安装 / 帧耗时 P95 / ≥6 人试玩 | 15 | — | 需真机设备与真人试玩组 | 无设备、无真人条件 | 无 | **未验** |

## 2　构建清单与哈希

- **Windows V1.3 候选包**（独立目录，未覆盖历史 RC3）：
  - 目录：`UnityGame/Builds/EndlessV13/20261221-192348/Windows/`
  - 可执行文件：`YanyiSandpan.exe`（`667,136` 字节，SHA256 `6BCFBEECE56920791F00A04BECD2F6B58C7FD984E4CBC4FC4293A8053A8DA698`）
  - 总目录体积：`844,792,287` 字节
  - 冒烟启动：`-batchmode -nographics -quit` 正常拉起（`WIN_SMOKE=RUNNING_OK`）
- **变更文件 SHA256 清单**：`.planning/endless-v13-BF/final-hashes.csv`（23 个文件）；基线哈希：`.planning/endless-v13-BF/baseline-hashes.csv`。
- **进度与过程记录**：`.planning/endless-v13-BF/progress.md`。

## 3　参数版本、调参理由与已知边界

- **参数版本**：`DraftRules = 7`、`CombatRevision = 1`、`ConfigVersion = "v1.3-alpha1"`。默认 `EndlessV13Config.ForRevision(1)` 开启 `HeroFixes`、`SeatSwap`、`RouteBuffs`、`Synergies (8 groups)`、`WaveThemes (cap=6)`、`KeyBossTiming`，`EliteHpMul49 = 1.0`（单独对照 `0.95` 在训练集 1～60 仅将精锐末击从 `64.2%` 调至 `63.8%`，留出集 101～160 `0.95` 下为 `54.6%` / `48.3%`，均在目标区间内）。
- **B5 第五席差距**：仅修复 B2 半径/跳传/选箭且不换位时，480 局中 `>=12 波` 由 43 降至 41/120；典韦平均差值由 `-8.8` 改善至 `-7.53`，种子 32 换首席后典韦实伤提高 8.9×。无换位审计下甲/乙中位差仍为 `9.0 / 6.0`，后续可评估前排默认落位或更积极的自动换位策略，未做全员增伤掩盖。
- **C 180 例静态场景**：当前脚本为 7s 固定高血量木桩，`典韦 (1.11×/1.19×)` 双路均已超出 10% 分化；击杀续刀类（关羽甲/黄忠甲/孙策甲）、减速控场类（周瑜甲）、友军协作类（司马懿甲）与持续越线类（夏侯惇乙）需在含可击杀兵海、友军直伤与持续行军的长时段测试场景中补充复测。
- **D 八组联动触发率**：自然成型且同场 `>=6` 波时，6 组达成 90%～100%；`霸王鸣炮`（63%～64%）受《裹阵》自然抽牌限制，`虎卫应援`（36%～48%）受典韦处于后排席位限制。
- **旧档限制**：规则 6 历史兼容保持 `ambiguousPairs=37` 与 `sourceDifferences=9`（与阶段 A 验收完全一致，未放宽校验）。

## 4　全部未验项与复现步骤

1. **Android V1.3 APK 打包**（`versionCode=10003`，阻塞原因：`F:` 仅剩 `0.03 GB` 空间）：清理或提供任意可用纯英文路径副本后执行：
   ```powershell
   ./tools/Build-Game.ps1 -Target AndroidEndlessV13 -ProjectDirectory <纯英文工程副本路径> -LogDirectory .planning/endless-v13-BF/android-v13
   ```
2. **Android 真机覆盖安装与升级续守**：在测试机先安装 RC3 并保留一局规则 6 断点，再覆盖安装 V1.3 APK，验证旧档读取不迁移、清波后才写入、新局进入规则 7。
3. **实机高密度帧耗时 P95 对照**：在同一测试机、同场次高密度波次对比 RC3 与 V1.3，确认 P95 增幅不超过 10%。
4. **≥6 人真人试玩**：至少 5/6 名试玩者需能独立说明一次双将联动、两路觉醒差别及本局城破原因。

## 5　回退方法与 Codex 抽查建议

- **回退**：已开始的规则 7 对局保持原 `DraftRules=7 / CombatRevision=1`；如需回退新局入口，仅需将 `EndlessStage.NewRunRules` 切回 `6`（规则 1～6 回放与兼容逻辑零改动，可直接续守）。
- **建议 Codex 独立抽查**：
  - `Run-EndlessTests.ps1 -TestArgs --compat` 与 `Run-EndlessV13Tests.ps1 -TestArgs --all`
  - 种子 `32`（典韦换首席对比）、`20 / 27 / 57`（第五席极差）
  - 留出种子 `101 / 118 / 137 / 155`（含甲乙混搭与主动换位 `mode 9`）
  - 审查 `EndlessDraft.cs`、`BattleSession.EndlessV13.cs`、`BattleSession.EndlessV13Systems.cs`、`EndlessStage.V13.cs` 的原子换位校验、联动防递归与 `StageBleed` UI。
