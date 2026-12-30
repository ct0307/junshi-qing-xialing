# 《军师请下令》无尽演武 V2　Codex 交接与后续实施指南

> 生成时间：2026-12-22 · 交接基线：`HEAD = 13ab0eb`（工作区含未提交的 V1.3 Rev 2、商业 UI 与无尽演武 V2 全部增量）· 当前规则号：`DraftRules = 8` · 当前默认战斗修订：`V2CombatRevisionRc5 = 7` (`"v2.0-rc5"`)  
> 协作切换说明：前期设计、美术立绘精抠及 Phase 1 ～ Phase 3.7 实现已全部落地并完成回归取证；后续试玩微调、Phase 4 终验收、Windows/Android 双端正式发包与独立代码复核统一交由 **Codex** 接棒完成。

---

## 一、当前真实进度快照（截至 `v2.0-rc5`）

| 阶段 | 状态 | 核心交付物与实证结果 |
| :--- | :---: | :--- |
| **Phase 1 (`v2.0-p1`, rev 1)** | 已完成 | 规则 8 隔离、方案 B+ 单货币抽卡经济（命令 14～17）、A+C 宽路出兵、去暂停改造、`1×/1.5×/2×` 同步倍速、32 槽飘字池、关/黄/周切片。 |
| **Phase 1.5 (`v2.0-p1.5`, rev 2)** | 已完成 | 取消近战本体瞬移乱飞（改为稳守帅位 `<=24px` + 隔空兵刃气劲）、接入 `EffectsRelief` 序列帧与地面火场、飘字武将色归属。 |
| **Phase 2 (`v2.0-rc1`, rev 3)** | 已完成 | 全 15 将 5 席开放、90 个全可视化立招、30 路觉醒专属金/红词条、8 组双将联动光束、`V2Base/` 立绘热替换槽位、15 将定位标签与四档破将卡。 |
| **15 将未觉醒立绘资产** | 已完成 | 全部 15 将修长国漫透明底立绘已精抠对齐脚底并落盘至 `UnityGame/Assets/Resources/Game/Endless/V2Base/<id>.png`（原图备份与质检图见 `tools/v2_base_raw/`，脚本 `tools/build_v2_base_sprites.py`）。 |
| **Phase 3 (`v2.0-rc2`, rev 4)** | 已完成 | 未觉醒立招纳入四档品质与双保底、单轮至多 1 红/2 金约束、`AudioVoicePool` ±6% 音高随机、开箱/暴击重音与 15 将 `catalog.json` 语音映射。 |
| **Phase 3.5 (`v2.0-rc3`, rev 5)** | 已完成 | 全量切片接入 `Game/Endless/Vfx/Signature.png`（45/45 格专属手绘大招）、废除纯黑直角框喊招条改用无边框水墨题字、2.5D 椭圆脚环、商业雕花研习卡与 15 将 30 路 V2 白话觉醒/招募文案。 |
| **Phase 3.6 (`v2.0-rc4`, rev 6)** | 已完成 | 方案 A 平缓微升概率（1 阶 `58/30/10/2%` → 5 阶 `46/34/16/4%`，保底 `6/18`）、绝世红卡全队轮转（`V2MythicCycleMask`）、破将强单体化收敛与减速柔化、小怪降金/Boss 高赏、特效瘦身压底层、重写 V2 长按全息浮层 `ShowV2Inspect`。 |
| **Phase 3.7 (`v2.0-rc5`, rev 7)** | **已完成（待用户试玩）** | 五峰长波次兵海（刷怪时长 `14.3s～16.5s`，人数 `56→176`）、单体 `2.80×` vs 双修 `1.25×/2.35×` vs 群攻 `0.65×`（4.31× 单发代差）+ 破将锁头 Boss + `×1.55` 独立乘区 + `35%` 破甲 + `1.5%` 最大生命碎伤、`army` 拆 `troopLayer`/`heroLayer` 根治小怪遮挡武将、结算页改显真实 `破将 X · 暴击 Y`。 |
| **Phase 4（终验 + 双端发包）** | **待 Codex 执行** | 三尺寸最终 UI 复核、全仓库回归、Windows x64 + Android ARM64 (`versionCode=10005`) 独立双端发包、输出终审交接报告与独立代码复核。 |

**当前最新可试玩产物与证据路径：**
- 最新 Windows 试玩包：`UnityGame/Builds/EndlessV2/20261222-135956/Windows/YanyiSandpan.exe`（无图形冒烟 `RUNNING_OK`）
- 最新三尺寸 UI 截图（10 张，含 `04-v2-inspect` 长按浮层与 `05-report` 结算页）：`.planning/endless-v2/ui-20261222-135357/`
- 最新模拟审计 CSV：`.planning/endless-v2/audit/audit-rc5-1-60-1.145_1.195_1.215.csv` 与 `audit-rc5-101-160-1.145_1.195_1.215.csv`
- 完整实施与测试流水账：`.planning/endless-v2/progress.md`

---

## 二、权威参考文档与核心代码导航（请勿重复猜测，直接按路径查阅）

| 类别 | 精确路径 | 作用 |
| :--- | :--- | :--- |
| **项目规范** | `AGENTS.md` | 技术栈、目录、测试命令、构建路径与安全边界（最高优先级）。 |
| **完整设计规范** | `docs/engineering/endless-v2-design.md` | 无尽演武 V2 (`v2.0-rc5`) 玩法、经济、概率、15 将 90 招、视觉与数值公式定稿。 |
| **分步任务书** | `docs/engineering/endless-v2-plan-for-helium.md` | Phase 1 ～ Phase 4 全部原子 Task 细则与验证命令（重点关注 **第六章 Phase 4：Task 4.1 ～ Task 4.3**）。 |
| **进度与基线** | `.planning/endless-v2/progress.md`、`.planning/endless-v2/baseline-hashes.csv` | 历次修订校验记录、哈希与已披露差距。 |
| **V2 领域层（纯 C# 5）** | `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`<br>`UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`<br>`UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`<br>`UnityGame/Assets/Scripts/Domain/EndlessDraft.cs` / `EndlessSave.cs` / `BattleSession.Endless.cs` | 元数据、方案 B+ 经济与红卡轮转、波次/战斗/伤害乘区、规则 8 修订门控（`rev=1..7`）与断点校验。 |
| **V2 表现层（uGUI）** | `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs`<br>`UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`<br>`UnityGame/Assets/Scripts/Presentation/EndlessStage.Readouts.cs`<br>`UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs` / `EndlessStage.InkUI.cs` / `EndlessStage.Choices.cs` / `EndlessStage.cs` | 商业雕花研习卡、无边框水墨题字、`Signature.png` 45 格大招、瘦身特效、2.5D 椭圆脚环、`troopLayer`/`heroLayer` 隔离、`ShowV2Inspect` 全息浮层与 V2 结算贡献。 |
| **测试与构建入口** | `UnityGame/Tests/EndlessV2Tests.cs`、`Run-EndlessV2Tests.ps1`<br>`UnityGame/Assets/Editor/UiEndlessV2Checks.cs`<br>`UnityGame/Assets/Editor/YanyiBuild.cs`、`tools/Build-Game.ps1` | 领域单测 + 百局审计（`--audit`）、三尺寸 UI 检查（`EndlessV2`）、双端独立打包（`WindowsEndlessV2` / `AndroidEndlessV2`）。 |

---

## 三、当前已知数值信号与未完成 / 未验项（诚实透明交底）

1. **`v2.0-rc5` 审计数据实况（主批 `1～60` / 留出批 `101～160`）：**

| 策略 | 中位城破波次（主 / 留出） | 第 30 波通过率 | 中位买卡 | 10～30 波推进深度 | 死于 Boss/精锐占比 |
| :--- | :---: | :---: | :---: | :---: | :---: |
| `SmartReroll` | `33.5 / 34.0` | `61.7% / 56.7%` | `31.5 / 32.0` | `23.2% / 22.6%` | `1.7% / 0.0%` |
| `NoRefresh` | `24.0 / 26.0` | `18.3% / 18.3%` | `21.5 / 23.0` | `30.4% / 30.9%` | `3.3% / 5.0%` |
| `MixRandom` | `23.0 / 23.5` | `18.3% / 15.0%` | `19.0 / 20.0` | `34.4% / 33.9%` | `6.7% / 5.0%` |
| `FocusCarry` | `19.0 / 17.0` | `3.3% / 3.3%` | `15.0 / 13.0` | `39.8% / 37.0%` | `1.7% / 5.0%` |

   - **供 Codex 重点研判的微调线索**：`v2.0-rc5` 刚刚把破将强彻底解放出来，Boss/精锐致死占比骤降至 `0%～6.7%`，93% 以上城破变为小怪兵海突破；如果用户试玩 `20261222-135956` 包后觉得**「Boss 略脆或小怪略难清」**，只需在 `rev = 8`（或试玩确认后收口微调）将 `WaveClear` 从 `0.65f` 略抬至 `0.72f～0.75f` 并把 `bossMul` 上浮 `15%～20%`（或把破将碎伤从 `1.5%` 微调至 `1.0%～1.2%`），即可把 Boss/小怪致死比拉回黄金区间 `35%～55%`。
2. **12 将配音文件诚实降级状态**：`UnityGame/Assets/Resources/Audio/catalog.json` 已注册全 15 将 `voice.hero.*` 与 `voice.ult.*` 条目并带兵器重音安全回退，其中原有关羽/张飞/周瑜 3 将有真实登场 WAV，其余 12 将登场语音与 15 将大招喊招 WAV 当前标记 `PendingVoice=true`（待有 TTS 配音渠道时补录，验收报告必须如实披露）。
3. **尚未执行的交付与验证**：
   - `v2.0-rc5` 真人试玩验收；
   - Android ARM64 APK 构建（`AndroidEndlessV2`，纯英文工程副本，`versionCode = 10005`，`apksigner verify --verbose` 验签）；
   - Android 真机安装覆盖测试与高密度兵海真机帧耗时 P95 实测（无真机连接时须在最终报告明确列为未验项）；
   - 临时目录/杂项清理确认（如 `tools/v2_base_raw/_qa_contact_sheet.png` 等，删除前须征得用户确认）。

---

## 四、不可逾越的工程红线与已踩过废弃的坑

1. **纯 C# 5 硬约束**：`UnityGame/Assets/Scripts/Domain/` 全部 `.cs` 必须经 `C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /langversion:5 /warnaserror+` 零警告通过——禁用 `?.`、`??=`、`$""`、`nameof`、`=>` 表达式体、属性初始化器、`out var`。
2. **规则 1～7 与规则 8 历史修订零退化**：严禁修改规则 `1～7` 逻辑或全局替换版本号；若新增平衡调整，必须递增 `V2CombatRevision` 并保留 `rev=1..7` 兼容分支，确保 `Run-EndlessTests.ps1 --compat`（`auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9`）与 `Run-EndlessV13Tests.ps1 --all` 100% 通过。
3. **工作区与历史包保护**：严禁 `git reset`、`git checkout --`、擅自 `git commit`、清理未跟踪文件；严禁覆盖历史包（`ReleaseV1RC2`、`ReleaseV1RC3`、`EndlessV13`）及既有 `EndlessV2/<timestamp>` 目录。
4. **已明确废弃的设计（严禁回退）**：
   - ❌ 禁止近战武将本体瞬移飞到道路上叠罗汉（必须稳守帅位 `<=24px` + 隔空兵刃气劲）；
   - ❌ 禁止用纯黑直角矩形框画喊招条（必须用无边框羽化水墨气韵底 + 端正书法大字）；
   - ❌ 禁止把觉醒大招贴图做到 `250～450px` 糊住小怪与 Boss，或把小兵与武将混放在同一未分层容器下（必须保留 `troopLayer` 在下、`heroLayer` 在上）；
   - ❌ 禁止复现 V1 老黑话（火签、薪火、借刀加权、藏锋、三破六破、扩频等）；
   - ❌ 禁止引入任何外部 npm 包或擅自自动安装 Unity（Unity 路径遵循环境变量 `UNITY_EDITOR_PATH` 与 `AGENTS.md`）。

---

## 五、后续阶段安排路线图（交给 Codex 执行）

### 阶段 A：用户试玩 `v2.0-rc5` 后的定向微调（可选，按需触发）
- 用户试玩 `UnityGame/Builds/EndlessV2/20261222-135956/Windows/YanyiSandpan.exe` 并反馈体验。
- 若手感满意 → **直接跳过阶段 A，进入阶段 B**；
- 若需最后微调（例如将 `strongDeath` 拉回 `35%～55%` 或微调 `WaveClear`/`bossMul`）→ 递增 `V2CombatRevisionRc6 = 8`（保留 `rev=1..7`），按 TDD 修改、跑主批 `1～60` + 留出批 `101～160` 复核并更新 `endless-v2-design.md`。

### 阶段 B：Phase 4 终验收、全仓库零退化总回归与双端独立发包（核心必做）
严格按 `docs/engineering/endless-v2-plan-for-helium.md` 第六章（`Task 4.1 ～ Task 4.3`）执行：
1. **Task 4.1 三分辨率最终 UI 目视核验**：覆盖 `1920×1080`、`1920×1200`、`2400×1080` 全场景（含开局定位、商业雕花研习卡、觉醒白话页、瘦身专属大招 + `heroLayer > troopLayer`、长按全息浮层 `ShowV2Inspect`、结算页真实 `破将/暴击` 贡献），逐张检查无裁切/重叠/溢出。
2. **Task 4.2 全仓库串行零退化总回归**（日志写入 `.planning/endless-v2/p4-regression-<batch>/`）：
   ```powershell
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-FeedbackTests.ps1
   powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate
   python tools/build_meta_content.py --verify-only
   python tools/build_game_content.py --verify-only
   git diff --check
   ```
   再串行跑 Unity 批处理验收：
   ```powershell
   ./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
   ./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
   ./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
   ./tools/Build-Game.ps1 -Target StoryV1 -LogDirectory $out
   ./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
   ```
3. **Task 4.3 双端独立发包（Windows x64 + Android ARM64）**：
   - 先核查纯英文副本目标盘剩余空间 `>= 10 GB`（如 `C:\YanyiV2_<date>\Game`）；
   - 构建 `WindowsEndlessV2` → 无图形冒烟确认 `RUNNING_OK` 并记录主程序及核心 DLL SHA-256；
   - 构建 `AndroidEndlessV2`（纯英文工程副本）→ 检查 `com.course.yanyisandpan`、`versionCode = 10005`、`arm64-v8a`，执行 `apksigner verify --verbose` 验证 V2 签名并记录 APK SHA-256；
   - 产出终审交付报告 `docs/engineering/endless-v2-final-handoff.md`（含总验收索引表、冻结参数、主/留出批对照、构建产物路径与 SHA-256、一键回退步骤 `NewRunRules = 7`、如实披露的未验项）。

### 阶段 C：独立代码审查与收口整理（发包前后）
- 对本次 V2 全部改动做一次无盲区代码审计：重点检查 C# 5 边界、规则 1～7/旧修订回归隔离、断点防篡改严校验、`V2MythicCycleMask` 与 RNG 确定性、UI 对象池泄漏与 `Destroy` 清理、以及异常路径零静默吞错。
- 征得用户同意后再决定是否清理 `tools/v2_base_raw/_qa_contact_sheet.png` 或整理提交。

---

## 六、Suggested Skills（建议 Codex 调用的技能与规范）

- `verification-before-completion`：任何测试/回归/发包声称通过前必须实际执行命令并核对真实退出码与日志证据。
- `test-driven-development`：若阶段 A 需要做数值/机制微调，坚持先写失败测试再改代码。
- `systematic-debugging`：如遇 Unity 编译、Android 构建或回归断言失败，严格定位根因，禁止绕过或弱化断言。
- `review` / 代码审查规范：阶段 C 从“工程规范（C# 5、隔离边界、兼容）”与“设计规格（`endless-v2-design.md` 一致性）”双轴独立审查。

---

## 七、可直接复制给 Codex 的启动提示词

### 提示词 A（你试玩完 `v2.0-rc5` 觉得还要微调数值或手感时用）

> 请先完整阅读 `AGENTS.md`、`docs/engineering/endless-v2-codex-handoff.md`、`docs/engineering/endless-v2-design.md` 和 `.planning/endless-v2/progress.md`，保留当前工作区全部未提交改动，严禁 git reset/commit 或覆盖历史构建包。我刚试玩了最新的 `UnityGame/Builds/EndlessV2/20261222-135956/Windows/YanyiSandpan.exe`，有以下需要微调的体验问题：【在这里填入你的试玩反馈，例如：Boss 有点太脆 / 小怪稍微偏硬 / 某武将体验问题】。请先定位对应源码根因并给出简洁修改方案，经我确认后按 TDD 递增规则 8 修订号（完整保留 `rev=1..7` 与规则 1～7 兼容、严守 Domain 纯 C# 5 零警告）实施修改、重跑主批 `1～60` 与留出批 `101～160` 模拟校验、全量测试与三尺寸 `EndlessV2` UI 目视审查，并打出独立目录的新 Windows 试玩包。

### 提示词 B（你试玩满意，直接推进 Phase 4 全量回归 + Windows & Android 双端正式发包时用）

> 请先完整阅读 `AGENTS.md`、`docs/engineering/endless-v2-codex-handoff.md` 及 `docs/engineering/endless-v2-plan-for-helium.md` 的第六章（Phase 4：Task 4.1 ～ Task 4.3），保留当前工作区全部未提交改动，严禁执行 `git reset`、`git checkout --`、擅自 `git commit` 或覆盖任何历史构建目录。请直接接棒执行 **Phase 4 全流程**：① 检查并补齐三分辨率（`1920×1080` / `1920×1200` / `2400×1080`）`UiEndlessV2Checks` 全场景截图并逐张目视审查修复任何 UI 瑕疵；② 串行跑通全仓库零退化总回归（`Run-EndlessTests.ps1 --compat`、`Run-EndlessTests.ps1`、`Run-EndlessV13Tests.ps1 --all`、`Run-EndlessV2Tests.ps1`、`Run-FeedbackTests.ps1`、`Run-Tests.ps1 -Simulate`、Python `--verify-only`、`git diff --check` 及 Unity `Verify` / `EndlessV1` / `EndlessV2` / `StoryV1` / `AudioRegressions`，日志落盘至独立时间戳目录）；③ 检查目标英文盘剩余空间（`>= 10 GB`），分别打出独立目录的 `WindowsEndlessV2`（完成无图形冒烟 `RUNNING_OK` 与 SHA-256 计算）与纯英文工程副本的 `AndroidEndlessV2`（核验 `com.course.yanyisandpan`、`versionCode = 10005`、`arm64-v8a`、`apksigner verify --verbose` V2 验签与 SHA-256）；④ 同步更新 `.planning/endless-v2/progress.md` 并产出最终交付报告 `docs/engineering/endless-v2-final-handoff.md`（完整记录验证矩阵、产物路径、哈希、一键回退步骤，并如实列出真机实测与待补配音等未验项）。

### 提示词 C（单独让 Codex 做终审级只读代码复核时用）

> 请先阅读 `AGENTS.md`、`docs/engineering/endless-v2-codex-handoff.md` 与 `docs/engineering/endless-v2-design.md`，对当前工作区无尽演武 V2（规则 8，`rev=1..7`）的全部 Domain / Presentation / Tests / Editor 改动执行一次严格的只读独立复核（不要修改任何文件）。重点排查：① `Domain/` 是否存在任何 C# 5 隐患、确定性 RNG 漂移、断点恢复漏洞或规则 1～7/旧修订回归风险；② 战斗公式（`RoleBasePowerMul`、破将独立乘区与碎伤、减速柔化、90 招与 8 组联动防递归）与 `endless-v2-design.md` 是否 100% 一致；③ 表现层（`troopLayer`/`heroLayer`、`Signature.png` 切片对象池、无边框题字、`ShowV2Inspect`、结算页与减闪模式）是否存在内存/对象泄漏、越界或遮挡隐患；④ 实跑领域与兼容测试核实当前绿灯状态。按 `P1 / P2 / P3` 优先级以表格输出审计结论与精确文件行号修复建议。
