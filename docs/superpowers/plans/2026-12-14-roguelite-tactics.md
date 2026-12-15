# 子项目 A：局内轻肉鸽「波间军策三选一」实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在严格保留 `database-relief.json`、`database-expansion.json` 及既有构建产物的前提下，按规格书 [2026-12-14-roguelite-tactics-design.md](../specs/2026-12-14-roguelite-tactics-design.md) 落地纯数据驱动的 `CombatModifiers` + 事件钩子管线、28 张 5 大流派军策卡池、`TacticDraft` 停表状态机、绘卷风三选一 UI、IAA `IRewardProvider` 预留契约、全量自动化测试与独立构建验收体系。

**Architecture:** 领域层新增 `TacticDefinitions.cs`、`CombatModifiers.cs`、`TacticDraftEngine.cs`、`BattleSession.Tactics.cs` 四个纯 C# 5 模块，零反射、零动态表达式，确保 `.NET Framework 4 csc.exe /langversion:5 /warnaserror+` 与 Unity WebGL/IL2CPP 100% 兼容；对 `BattleSession.cs`、`CombatSystem.cs`、`StratagemRules.cs`、`FactionCombo.cs`、`CatalogValidator.cs` 仅做最小清晰挂钩。表现层新增 `RewardProvider.cs`（离线默认 `DisabledRewardProvider`，测试桩 `MockRewardProvider`）与 `BattleTacticModalView.cs`（绘卷玉简三联卡 + 0.35s 防误触锁），仅复用既有 `GameAudio` 接口与 `EffectsRelief/` 贴图，零外部资产阻塞。数据层以 `database-expansion.json` 为只读基底生成独立 `database-roguelite.json`（规则版本 `roguelite-a-20261214-v1`）。

**Tech Stack:** Unity 6.3 LTS (`6000.3.28f1`)、C# 5（`csc.exe /langversion:5 /warnaserror+`）、uGUI、Python 3、Windows PowerShell 5.1。

---

## 文件结构总览

| 文件路径 | 操作 | 单一职责 |
| --- | --- | --- |
| `tools/build_roguelite_content.py` | Create | 只读 `database-expansion.json`，注入 28 张军策卡与五关 `TacticDraft` 配置，生成 `database-roguelite.json`，支持 `--verify-only` |
| `tools/test_roguelite_content.py` | Create | 校验 28 卡结构、品质（13/10/5）、流派（5/7/7/5/4）、入池条件、44 将基底零改动、规则版本隔离 |
| `UnityGame/Assets/Resources/Game/database-roguelite.json` | Generate | 44 将 + 28 张军策正式配置（`roguelite-a-20261214-v1`） |
| `UnityGame/Assets/Scripts/Domain/TacticDefinitions.cs` | Create | `TacticCardDefinition`、`TacticDraftConfig`、`TacticDraftState`、`PickedTacticEntry` 平铺模型 |
| `UnityGame/Assets/Scripts/Domain/CombatModifiers.cs` | Create | 乘区聚合、硬上限封顶、零 GC 查询与动态状态判定 |
| `UnityGame/Assets/Scripts/Domain/TacticDraftEngine.cs` | Create | `XorShift32` 确定性 RNG、智能过滤、品质保底抽卡、重策去重、确定性选将与 25% 触发判定 |
| `UnityGame/Assets/Scripts/Domain/BattleSession.Tactics.cs` | Create | `BattleSession` partial：弹卡状态机、免费/激励重策与全拿入口、6 个统一事件钩子与连破窗口 |
| `UnityGame/Assets/Scripts/Domain/Definitions.cs` | Modify | `GameDatabase` 新增 `TacticCards`；`LevelDefinition` 新增 `TacticDraft` |
| `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | Modify | `BattleState` 新增 `TacticDraft`；`EnemyUnit` 新增 `BossTacticGoldStepsAwarded` |
| `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs` | Modify | 校验 `TacticCards` 与关卡 `TacticDraft` 合法性 |
| `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | Modify | 构造支持可选 `uint tacticSeed`；波末检查触发 `TacticDraft`；`GetUpgradeCost` 接折扣；`Tick`/`CanDeploy` 守卫停表 |
| `UnityGame/Assets/Scripts/Domain/CombatSystem.cs` | Modify | `Power`/`Damage`/`Kill`/攻速/射程/燃烧时长/主动技能释放接入 `CombatModifiers` 与钩子 |
| `UnityGame/Assets/Scripts/Domain/StratagemRules.cs` | Modify | 范围、Boss 定身、充能与 `TryCastStratagem` 接入 `CombatModifiers` 与 `OnStratagemCast` |
| `UnityGame/Assets/Scripts/Domain/FactionCombo.cs` | Modify | 合击冷却、距离、伤害与魏国范围接入 `CombatModifiers` 与 `OnFactionComboTriggered` |
| `UnityGame/Tests/RogueliteDomainTests.cs` | Create | 28 卡逐卡效果、防死卡过滤、同 Seed 确定性、停表冻结、防递归/封顶、免费重策与激励全拿、五关多流派模拟 |
| `UnityGame/Tests/Run-RogueliteDomainTests.ps1` | Create | `csc.exe /langversion:5 /warnaserror+` 编译并执行 `RogueliteDomainTests.cs` |
| `UnityGame/Assets/Scripts/Presentation/RewardProvider.cs` | Create | `RewardPlacement`、`RewardResult`、`IRewardProvider`、`DisabledRewardProvider`、`MockRewardProvider` |
| `UnityGame/Assets/Scripts/Presentation/BattleTacticModalView.cs` | Create | 绘卷风波间三选一玉简弹窗（青玉/鎏金/朱砂品质边框、0.35s 防误触锁、免费重策与按需显隐激励按钮） |
| `UnityGame/Assets/Scripts/Presentation/BattleView.cs` | Modify | 自动弹/关 `BattleTacticModalView`、顶栏「策 X/3」折叠胶囊与只读总览浮窗、复用特效渲染 `tactic_nova`/`tactic_pierce` |
| `UnityGame/Assets/Scripts/Presentation/BattleResultView.cs` | Modify | 结算战报页增加「本局军策」徽章行 |
| `UnityGame/Assets/Scripts/Presentation/GameFlow.cs` | Modify | 注入 `IRewardProvider`、处理 `TacticDraft` 切后台与返回键暂停保护 |
| `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs` | Modify | 配置加载优先级更新为 `database-roguelite` → `database-expansion` → `database-relief` → `database-topology` |
| `UnityGame/Assets/Editor/UiRogueliteChecks.cs` | Create | Unity 自动化 UI 验收：1920×1080 & 2400×1080 弹窗排版、0.35s 防误触、免费重策、激励全拿、已选军策浮窗、结算摘要与截图留档 |
| `UnityGame/Assets/Editor/YanyiBuild.cs` | Modify | 新增 `BuildWindowsRoguelite` / `BuildAndroidRoguelite`（输出 `Builds/Roguelite-20261214/`） |
| `tools/Build-Game.ps1` | Modify | 新增 `Roguelite`、`WindowsRoguelite`、`AndroidRoguelite` 目标 |

---

### Task 1: 内容生成脚本与 `database-roguelite.json` 配置基线

**Files:**
- Create: `tools/test_roguelite_content.py`
- Create: `tools/build_roguelite_content.py`
- Generate: `UnityGame/Assets/Resources/Game/database-roguelite.json`

- [ ] **Step 1: 编写失败的配置校验脚本 `tools/test_roguelite_content.py`**

断言以下契约：
1. `database-roguelite.json` 存在且可解析；
2. 44 名武将、全部敌军与五关路线/阵位/波次与 `database-expansion.json` 逐字段 100% 一致（除关卡 `CombatRuleVersion` 升级为 `roguelite-a-20261214-v1` 及新增 `TacticDraft` 外零修改）；
3. `TacticCards` 共 28 张，ID 唯一，品质精确分布 `{"common": 13, "rare": 10, "epic": 5}`，流派精确分布 `{"stratagem": 5, "faction": 7, "aoe": 7, "single": 5, "snowball": 4}`；
4. 所有 `RequireFaction` 均在 `{"", "shu", "wei", "wu", "qun"}`，所有 `RequireRole` 均在 `{"", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位"}`，`MaxStacks` 在 `{1, 2}`，所有 `Name` 与 `Summary` 非空；
5. 五关 `TacticDraft.Enabled == True`，`FreeRerollsPerBattle == 1`，`TriggerWaves` 精确对应 `huangjin/hulao=[2,5,8]`、`guandu=[2,5,7]`、`chibi/finale=[2,4,6]`。

- [ ] **Step 2: 运行测试确认初始失败**

Run: `python tools/test_roguelite_content.py`
Expected: FAIL（`AssertionError: 缺少 database-roguelite.json`）

- [ ] **Step 3: 编写 `tools/build_roguelite_content.py` 并生成配置**

读取 `UnityGame/Assets/Resources/Game/database-expansion.json`，深拷贝并注入规格书第 3 节定义的全部 28 张军策卡（含精确数值、入池条件与 `HookId`）以及五关 `TacticDraft` 配置，统一写入 `CombatRuleVersion = "roguelite-a-20261214-v1"`，支持 `--verify-only` 对比哈希不写盘。

- [ ] **Step 4: 运行校验脚本确认通过**

Run: `python tools/build_roguelite_content.py; python tools/build_roguelite_content.py --verify-only; python tools/test_roguelite_content.py`
Expected: PASS（退出码 0，输出 `OK: database-roguelite.json 28 张军策与 44 将隔离校验全部通过`）

---

### Task 2: 纯 C# 领域数据契约与目录校验器

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/TacticDefinitions.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/Definitions.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs`

- [ ] **Step 1: 创建 `UnityGame/Assets/Scripts/Domain/TacticDefinitions.cs`**

严格使用 C# 5 语法与 `[Serializable]` 平铺字段（无 `Dictionary`、无表达式体、无 C# 6+ 语法），定义：
- `TacticCardDefinition`（覆盖 28 卡全部数值、阵营/定位限定、即时效果与 `HookId` 字段）
- `TacticDraftConfig`（`Enabled`、`TriggerWaves`、`FreeRerollsPerBattle`、`MaxRewardRerollsPerDraft`、`MaxRewardTakeAllPerBattle`）
- `PickedTacticEntry`（`CardId`、`Name`、`Rarity`、`Archetype`、`Summary`、`Stacks`、`MaxStacks`）
- `TacticDraftState`（`WaveCompleted`、`RoundIndex`、`Options`（`List<TacticCardDefinition>`）、`FreeRerollsRemaining`、`RewardRerollsRemaining`、`RewardTakeAllRemaining`）

- [ ] **Step 2: 扩展 `Definitions.cs` 与 `RuntimeTypes.cs`**

1. `Definitions.cs`：`LevelDefinition` 新增 `public TacticDraftConfig TacticDraft;`；`GameDatabase` 新增 `public List<TacticCardDefinition> TacticCards = new List<TacticCardDefinition>();` 与 `FindTacticCard(string id)`。
2. `RuntimeTypes.cs`：`BattleState` 扩展为 `{ Preparation, Running, Paused, TacticDraft, Victory, Defeat }`；`EnemyUnit` 新增 `internal int BossTacticGoldStepsAwarded;`。

- [ ] **Step 3: 扩展 `CatalogValidator.cs`**

当 `database.TacticCards` 非空时逐条校验：ID 非空唯一、`Rarity` 属于 `common/rare/epic`、`Archetype` 属于 `stratagem/faction/aoe/single/snowball`、`MaxStacks >= 1`、`Name`/`Summary` 非空、`RequireFaction`/`TargetFaction` 合法、`RequireRole`/`TargetRole` 合法、数值均非负；当 `level.TacticDraft != null && level.TacticDraft.Enabled` 时校验 `TriggerWaves` 非空、严格递增且每项在 `[1, level.Waves.Count - 1]` 且 `database.TacticCards.Count >= 3`。

- [ ] **Step 4: 用既有测试脚本验证向后零破坏**

Run: `./UnityGame/Tests/Run-Tests.ps1; ./UnityGame/Tests/Run-ReliefDomainTests.ps1; ./UnityGame/Tests/Run-ExpansionDomainTests.ps1`
Expected: 140/140 + 15/15 + 21/21 全部 PASS（`/langversion:5 /warnaserror+` 零警告）。

---

### Task 3: `CombatModifiers` 乘区底座与 `TacticDraftEngine` 确定性抽卡引擎

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/CombatModifiers.cs`
- Create: `UnityGame/Assets/Scripts/Domain/TacticDraftEngine.cs`

- [ ] **Step 1: 创建 `UnityGame/Assets/Scripts/Domain/CombatModifiers.cs`**

实现无 GC、可确定性重算的 `CombatModifiers` 类：
- 字段聚合：全军/四阵营/五定位伤害与攻速/射程加成、三阶专属加成、`PerTier3HeroDamageAdd/Cap`、`FallbackDamageAdd`、`StatusTargetDamageAdd`、`LowHpThreshold/Add`、`BossDamageAdd`、`ShieldEliteDamageAdd`、`ArmorPierceAdd`、`UpgradeCostDiscount`、`StratagemChargeAdd/RadiusAdd/BossStunAdd/RefundRatio`、`FactionComboCooldownReduce/DistanceAdd/ShuDamageAdd/QunDamageAdd/WeiRadiusAdd`、`BurnDurationAdd`、`CleanWaveCastleHeal`，以及各 `HookId` 布尔标志位（`HasStratagemHaste`、`HasBurstBonusCharge`、`HasStratagemRefundAndExecute`、`HasComboResetCharge`、`HasEliteDeathSplash`、`HasFodderFireNova`、`HasBossStepGold`、`HasSkillBonusPierce`）；
- 运行时临时状态：`StratagemHasteUntil`（供 ③ 令出如山 6s 攻速爆发使用）；
- 统一查询方法（严格落盘规格书第 4.2 节硬上限）：
  - `GetDamageMultiplier(HeroUnit hero, EnemyUnit enemy, int tier3HeroCount, float now)`
  - `GetAttackSpeedMultiplier(HeroUnit hero, float now)`（封顶 `2.40f`）
  - `GetRangeMultiplier(HeroUnit hero)`
  - `GetArmorPierce()`（封顶 `0.85f`）
  - `GetUpgradeCostMultiplier()`（折扣封顶 `0.40f`，返回 `1f - discount`）
  - `GetFactionComboCooldownMultiplier()`（缩减封顶 `0.55f`）
  - `GetFactionComboDamageMultiplier(string faction)`
  - `GetStratagemRefundRatio()`（封顶 `0.50f`）
  - `IsUnderNegativeStatus(EnemyUnit enemy, float now)`（含燃烧/余烬/毒瘴/减速/易伤/严阵易伤/必报印）
  - `IsShieldOrElite(EnemyUnit enemy)`（`shield` 或 `elite` 或 `armored` 且非 Boss）

- [ ] **Step 2: 创建 `UnityGame/Assets/Scripts/Domain/TacticDraftEngine.cs`**

实现纯 C# 5 确定性引擎：
- `XorShift32` 内部状态（`seed == 0` 时自动落回 `0x9E3779B9u`，杜绝全零锁死）；
- `NextInt(int maxExclusive)` / `NextFloat01()`；
- `RollOptions(IList<TacticCardDefinition> allCards, IList<HeroDefinition> validRoster, Dictionary<string, int> pickedStacks, int roundIndex, IList<string> excludeIds)`：
  1. 过滤 `RequireFaction`/`RequireRole`（统计 `validRoster` 中达标数量）与已满层卡；
  2. 优先排除 `excludeIds`（重策不与刚展示的 3 张重叠；池不够 3 张时允许补回）；
  3. 按规格书第 2.1 节轮次品质保底（第 1 轮 65/25/10；第 2 轮保底 ≥1 `rare`；第 3 轮保底 ≥1 `epic` + ≥1 `rare`）与 `epic → rare → common` 优雅降级抽取最多 3 张互异卡；
  4. 按 `Id` 确定性顺序洗牌落槽，保证相同 `seed` 与输入永远给出完全一致的 3 张卡。

---

### Task 4: `BattleSession.Tactics.cs` 与核心战斗/计策/合击挂钩

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/BattleSession.Tactics.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/CombatSystem.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/StratagemRules.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/FactionCombo.cs`

- [ ] **Step 1: 创建 `UnityGame/Assets/Scripts/Domain/BattleSession.Tactics.cs`**

在 `BattleSession` partial 中落地：
- 公开属性：`TacticsEnabled`、`Modifiers`（只读 `CombatModifiers`）、`PendingTacticDraft`、`PickedTactics`、`TacticSeed`、`FreeRerollsRemaining`、`RewardTakeAllRemaining`；
- 触发器 `CheckTriggerTacticDraft(int completedWave)`：检查 `level.TacticDraft.Enabled`、`TriggerWaves` 包含 `completedWave` 且未触发过、且 `completedWave < TotalWaves` → 若 `StratagemAiming` 先 `CancelStratagemAim()` → 调 `draftEngine.RollOptions(...)` → 设置 `State = BattleState.TacticDraft` 并发出 `tactic_draft_open` 事件；
- 玩家/激励操作：
  - `TryPickTactic(string cardId)`：校验处于 `TacticDraft` 且 `cardId` 在当前候选中 → 写入 `PickedTactics` → 应用即时效果（军饷、回城防、㉘ 国士无双确定性升阶或满阶 fallback `260 军饷 + 18% 全军伤`）→ `RebuildModifiers()` → 清空 `PendingTacticDraft` → 切回 `Running` 并校准 `nextWaveAt = Math.Max(nextWaveAt, MarchTime + 1.2f)` → 发出 `tactic_picked` 事件；
  - `TryFreeRerollTactics()`：消耗 1 次免费重策，排除当前展示的 3 张卡重新抽取并刷新 `PendingTacticDraft`；
  - `TryRewardRerollTactics()`：校验单轮 `RewardRerollsRemaining > 0` 后消耗并重抽；
  - `TryRewardTakeAllTactics()`：校验单局 `RewardTakeAllRemaining > 0` 后依次获取当前全部候选卡、执行即时效果与重算修饰器并恢复 `Running`；
- 6 个统一钩子实现：
  - `OnTacticStratagemCast(Point2 target, float radius, ref int kills)`：③ 令出如山（`StratagemHasteUntil = Time + 6f`）、⑤ 天命军令（保护块内对范围内精锐/Boss 追加 `Health * 0.12f` 无视护甲伤，保护块外返还 `StratagemMaxCharge * 0.35f` 充能）；
  - `OnTacticFactionComboTriggered()`：⑫ 天下归心（将全部己方武将 `NextBasicAt = Math.Min(NextBasicAt, Time)` + 充能 10 点军令）；
  - `OnTacticHeroPrimarySkillCast(HeroUnit hero, EnemyUnit primaryTarget, float baseSkillDamage)`：㉔ 无双破军（受 `inTacticSkillProc` 防重入保护，对主目标追加 `baseSkillDamage * 0.45f` 无视护甲穿刺伤害并发出 `tactic_pierce` 事件）；
  - `OnTacticBossDamaged(EnemyUnit boss)`：㉒ 擒贼擒王（每跨过一个 10% 生命台阶奖 15 军饷，更新 `boss.BossTacticGoldStepsAwarded`）；
  - `OnTacticEnemyKilled(HeroUnit killer, EnemyUnit enemy)`：
    - ④ 兵贵神速：维护与 `BattleFeedbackState.CreateRelief()` 同构的 `1.0s` 滚动续期连破窗口，越过 `15 / 30 / 50` 档各立即额外充能 12 点军令；
    - ⑱ 死战余威（`!inTacticDeathProc && IsShieldOrElite(enemy)`）：置位 `inTacticDeathProc` 对周围 135 半径造成 `enemy.MaxHealth * 0.22f` 伤害并发出 `tactic_nova` 事件；
    - ⑲ 烈焰连营（`!inTacticDeathProc && !enemy.Definition.IsBoss && draftEngine.NextFloat01() < 0.25f`）：置位 `inTacticDeathProc` 对周围 145 半径造成 `enemy.MaxHealth * 0.35f` 伤害并附 3s 灼烧，发出 `tactic_nova` 事件；
  - `OnTacticWaveCompleted(bool cleanWave)`：㉖ 固若金汤（`cleanWave && Modifiers.CleanWaveCastleHeal > 0` 时回复城防，不超过 `CastleMaxHealth`）。

- [ ] **Step 2: 最小侵入挂钩 `BattleSession.cs`、`CombatSystem.cs`、`StratagemRules.cs`、`FactionCombo.cs`**

1. `BattleSession.cs`：
   - 构造函数增加可选参数 `uint tacticSeed = 0`（默认 0 自动派生确定性种子，老调用方零破坏），初始化 `InitializeTactics(tacticSeed)`；
   - `GetUpgradeCost(int slotId)` 乘以 `Modifiers.GetUpgradeCostMultiplier()`（至少为 1）；
   - 记录 `waveLeakedCount` 并在波末 `WaveBenefits()` 后调用 `OnTacticWaveCompleted(waveLeakedCount == 0)` 与 `CheckTriggerTacticDraft(CurrentWave)`；
   - `SetPaused` 仅在 `Running/Paused` 间切换，不破坏 `TacticDraft`。
2. `CombatSystem.cs`：
   - `GetHeroEffectiveRange` 与技能射程乘以 `Modifiers.GetRangeMultiplier(hero)`；
   - `GetHeroAttackSpeedScale` 乘以 `Modifiers.GetAttackSpeedMultiplier(hero, Time)`；
   - `Damage` 接入 `Modifiers.GetDamageMultiplier(owner, enemy, CountTier3Heroes(), Time)`、`Modifiers.GetArmorPierce()`（叠加并截断至 `1.0f`）、以及 Boss 受击时调用 `OnTacticBossDamaged(enemy)`；
   - `Kill` 调用 `OnTacticEnemyKilled(killer, enemy)`；
   - 主动技能释放命中主目标时调用 `OnTacticHeroPrimarySkillCast`；
   - `Ignite` / 燃烧区域与余烬时长乘以 `(1f + Modifiers.BurnDurationAdd)`。
3. `StratagemRules.cs`：
   - `GetStratagemRadius` 乘以 `(1f + Modifiers.StratagemRadiusAdd)`；
   - 军令充能增量乘以 `(1f + Modifiers.StratagemChargeAdd)`；
   - Boss 定身时间加上 `Modifiers.StratagemBossStunAdd`；
   - `TryCastStratagem` 在保护块内执行 ⑤ 天命军令的精锐/Boss 12% 破甲伤、在 `finally` 后执行 ③ 令出如山与 ⑤ 35% 返还充能。
4. `FactionCombo.cs`：
   - `GetFactionComboMembers` / `PreviewFactionCombo` 判定距离乘以 `(1f + Modifiers.FactionComboDistanceAdd)`；
   - 合击冷却乘以 `Modifiers.GetFactionComboCooldownMultiplier()`；
   - 蜀/群合击伤害乘以 `Modifiers.GetFactionComboDamageMultiplier(faction)`；魏合击宽度乘以 `(1f + Modifiers.FactionComboWeiRadiusAdd)`；吴火船持续时间乘以 `(1f + Modifiers.BurnDurationAdd)`；
   - 合击成功结尾调用 `OnTacticFactionComboTriggered()`。

---

### Task 5: 纯 C# 领域测试套件与全量模拟回归

**Files:**
- Create: `UnityGame/Tests/RogueliteDomainTests.cs`
- Create: `UnityGame/Tests/Run-RogueliteDomainTests.ps1`

- [ ] **Step 1: 编写 `UnityGame/Tests/RogueliteDomainTests.cs` 与 `Run-RogueliteDomainTests.ps1`**

使用 `csc.exe /langversion:5 /warnaserror+` 编译全部 `Assets/Scripts/Domain/*.cs`，覆盖以下测试组：
1. `database-roguelite.json` 目录校验 0 错误；
2. 确定性 Seed 测试：同 Seed 两局在相同节点生成完全一致的 3 张候选卡，不同 Seed 产生多样性；
3. 智能防死卡过滤：全蜀阵容绝不抽到 ⑦ 魏武虎贲 / ⑧ 江东烈焰 / ⑨ 群雄割据；无「群体清场」武将阵容绝不抽到 ⑬ 破阵强攻；
4. 停表与竞速隔离：`TacticDraft` 期间调用 `Tick(10f)` 后 `ElapsedSeconds`、`Time`、`MarchTime` 增量严格为 0，且 `TryRecruit`/`TryUpgrade`/`TryCastStratagem` 均返回拒绝提示；
5. 重策与 IAA 能力边界：免费重策去重且次数耗尽后拒绝；激励重策单轮限 1 次；激励全拿一次获得全部 3 张卡且每局限 1 次；
6. **全部 28 张军策逐卡生效断言**（含 ③ 6s 攻速爆发、④ 15 连破充能、⑤ 35% 返还与 12% 破甲、⑫ 刷新普攻与充能、⑯ 联动 44 将毒瘴/必报印、⑱/⑲ 防无限递归、㉒ Boss 掉血奖军饷、㉔ 穿刺剑气不自递归、㉖ 零漏兵回城防、㉘ 免费升 2 阶及满阶 fallback）；
7. 乘区硬上限断言（攻速 ≤2.4×、合击 CD 缩减 ≤55%、升阶折扣 ≤40%）；
8. `-Simulate` 模式：五关 × 推荐阵容 + 4 套纯阵营国家队自动选卡打通全关，验证零异常、每局精确触发 3 次选卡且 1× 100% 满胜。

- [ ] **Step 2: 运行全部领域与既有回归测试**

Run:
1. `./UnityGame/Tests/Run-RogueliteDomainTests.ps1 -Simulate`
2. `./UnityGame/Tests/Run-ExpansionDomainTests.ps1 -Simulate`
3. `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
4. `./UnityGame/Tests/Run-Tests.ps1`

Expected: 全部退出码 0，零编译警告。

---

### Task 6: IAA 激励接口、绘卷三选一 UI 与战报摘要

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/RewardProvider.cs`
- Create: `UnityGame/Assets/Scripts/Presentation/BattleTacticModalView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/BattleResultView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/GameFlow.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs`

- [ ] **Step 1: 创建 `RewardProvider.cs`**

实现 `RewardPlacement`、`RewardResult`、`IRewardProvider`、`DisabledRewardProvider`（默认离线实现，`IsAvailable` 恒返回 `false`）与 `MockRewardProvider`（供 `UiRogueliteChecks` 测试 `Granted`/`Cancelled`/`Unavailable` 三态）。

- [ ] **Step 2: 创建 `BattleTacticModalView.cs`**

基于 `UiFactory` / `AppTheme` / `BattlePalette` 绘卷规范：
- 半透明暗墨遮罩 + 标题栏「军师议策 · 第 X 波告捷」+ 副标题「择一军策以定乾坤（当前停表不计入竞速）」；
- 三张等宽玉简卡片，依 `Rarity` 自动配青玉（常策）/ 鎏金（良策）/ 朱砂金印（奇谋）边框与角标，显示流派标签、策名、叠层进度、清晰效果说明与底部「采用此策」按钮；
- 弹出后强制 **0.35s 输入保护锁**（使用 `Time.unscaledDeltaTime` 或 `BattleView` 传入的真实 `realDeltaTime` 倒计时），保护期内不响应卡片点击；
- 底部左「重策（免费 1/1）」按钮；底部右根据 `rewardProvider.IsAvailable(...)` 动态显隐「激励重策」「全策尽收」按钮（离线 `DisabledRewardProvider` 时完全隐藏）；激励请求中加交互锁防连点，回调 `Cancelled`/`Unavailable` 时解锁并提示文案、保持当前 3 卡不丢失。

- [ ] **Step 3: 集成进 `BattleView.cs`、`BattleResultView.cs`、`GameFlow.cs`、`YanyiGame.cs`**

1. `BattleView.cs`：
   - 每帧同步 `Session.State == BattleState.TacticDraft` → 自动打开/刷新/关闭 `BattleTacticModalView`；
   - 顶栏空闲位置加极简折叠胶囊「`策 X/3`」（点击切换只读已选军策浮窗，展示已选卡牌列表与汇总加成，仅 `TacticsEnabled` 时显示）；
   - 处理 `tactic_nova` / `tactic_pierce` / `tactic_buff` 事件，复用 `BattleEffects` 现有 `vfx_shockwave_gold`、`vfx_fire_slash`、`vfx_spear_thrust` 与短飘字，调用 `GameAudio` 既有公开方法（不修改音频文件）。
2. `BattleResultView.cs`：若 `session.PickedTactics.Count > 0`，在战报摘要区渲染一行「本局军策：xxx · xxx · xxx」。
3. `GameFlow.cs`：持有 `IRewardProvider`（默认 `DisabledRewardProvider`，提供 `SetRewardProvider` 供测试与未来小游戏启动入口注入）；在 `PauseForSystem()` 与 `HandleBack()` 保护 `BattleState.TacticDraft` 不被误覆盖为普通 `Paused`，暂停页关闭后自动返回原 `TacticDraft`。
4. `YanyiGame.cs`：加载顺序改为 `database-roguelite` → `database-expansion` → `database-relief` → `database-topology`。

---

### Task 7: Unity 自动化 UI 验收与独立构建入口

**Files:**
- Create: `UnityGame/Assets/Editor/UiRogueliteChecks.cs`
- Modify: `UnityGame/Assets/Editor/YanyiBuild.cs`
- Modify: `tools/Build-Game.ps1`

- [ ] **Step 1: 创建 `UnityGame/Assets/Editor/UiRogueliteChecks.cs`**

实现无头/批处理自动化验收 `UiRogueliteChecks.Run`：
1. 校验 `database-roguelite.json` 加载与 `CatalogValidator.Validate` 0 错误；
2. 分别在 `1920×1080` 与 `2400×1080` 下进入黄巾战局并推进至第 2 波结波，断言自动进入 `BattleState.TacticDraft` 且 `BattleTacticModalView` 弹出、3 张卡全部位于安全区内无重叠越界；
3. 断言 0.35s 防误触锁生效（0.1s 点击无效，0.4s 后有效）；
4. 测试免费重策（候选卡刷新且剩余次数归 0）；
5. 注入 `MockRewardProvider` 验证 `Cancelled` 停留在原卡、`Granted` 执行「全策尽收」恢复 `Running` 并更新顶栏「策 X/3」与已选浮窗；
6. 推进至结算页断言战报包含「本局军策」摘要；
7. 截图留档至 `docs/ui/runtime-roguelite-20261214/`。

- [ ] **Step 2: 扩展 `YanyiBuild.cs` 与 `tools/Build-Game.ps1`**

新增独立构建方法 `BuildWindowsRoguelite` / `BuildAndroidRoguelite`（输出 `UnityGame/Builds/Roguelite-20261214/`）以及 `Build-Game.ps1` 的 `Roguelite` / `WindowsRoguelite` / `AndroidRoguelite` 目标，绝不触碰 `Relief-20261202` 与 `Expansion-20261214`。

---

### Task 8: 全量回归、独立构建与跨模型代码审查

- [ ] **Step 1: 执行全量自动化测试与 Unity 构建验证**

Run:
1. `python tools/build_roguelite_content.py --verify-only`
2. `python tools/test_roguelite_content.py`
3. `./UnityGame/Tests/Run-RogueliteDomainTests.ps1 -Simulate`
4. `./UnityGame/Tests/Run-ExpansionDomainTests.ps1 -Simulate`
5. `./UnityGame/Tests/Run-ReliefDomainTests.ps1`
6. `./UnityGame/Tests/Run-Tests.ps1`
7. `./tools/Build-Game.ps1 -Target Roguelite`
8. `./tools/Build-Game.ps1 -Target WindowsRoguelite`

Expected: 全部退出码 0，`docs/ui/runtime-roguelite-20261214/` 截图完整无异常。

- [ ] **Step 2: 跨模型代码审查（遵循 `dual-agent-flow` 规范）**

通过 `$HOME\.gemini\config\skills\dual-agent-flow\scripts\invoke-codex.ps1 -Action review` 对子项目 A 全部新增与修改文件执行只读审查，逐条核实并修复任何有效缺陷后复跑全部验证，最后同步更新 `AGENTS.md`。

---

## Self-Review 检查结论

- **Spec 覆盖度**：28 张卡与配置隔离（Task 1）、平铺数据契约与目录校验（Task 2）、`CombatModifiers` 乘区与 `TacticDraftEngine` 确定性引擎（Task 3）、`BattleSession.Tactics.cs` 与 6 个钩子/停表保护（Task 4）、全 28 卡单测与五关模拟（Task 5）、`IRewardProvider` + 绘卷三选一 UI + 防误触 + 结算摘要（Task 6）、Unity 1920/2400 自动化验收与独立出包（Task 7）、跨模型审查与文档同步（Task 8）——100% 覆盖规格书所有章节，零缺口。
- **占位符扫描**：无 `TBD`、`TODO` 或模糊表述；所有 28 卡 ID、数值、上限、窗口与事件名均与规格书严格一致。
- **兼容性与隔离**：全程 C# 5 + `JsonUtility` 平铺模型，零反射；不触碰任何音频文件与旧版配置/产物。
