# 军师请下令 — 子项目 B1：主菜单外循环骨架设计规格书

- **日期**：2026-12-15
- **状态**：已确认并进入实施（用户授权围绕游玩体验自主收敛并推进）
- **基线版本**：基于 44 将 + 音频重塑/V3《关山有令》+ 轻肉鸽军策版（`database-roguelite.json` / `roguelite-a-20261214-v1`）独立演进
- **所属长线总蓝图**：
  1. 子项目 0（已完成）：武将池一期扩容（25 → 44 将）
  2. 子项目 0.5（已完成）：音频重塑与 V3《关山有令》原生配乐
  3. 子项目 A（已完成）：局内轻肉鸽「波间军策三选一」与 `CombatModifiers` 底座
  4. **子项目 B1（本文档）**：主菜单外循环骨架（JSON 版本化存档 + 名将录 + 军功簿 + 局外军略养成）
  5. 子项目 B2（后续）：名将池二期扩容（44 → 60 将）
  6. 子项目 C（后续）：无尽演武模式 + 经典名将小羁绊 + 跨关自选计策 + 气泡台词

---

## 1. 目标、体验原则与隔离边界

### 1.1 玩家体验目标
1. **每局必有正反馈，消除卡关挫败感**：无论守关大捷还是失守撤退，结算都按真实表现发放单货币「军功」（首通双倍、满城防零漏兵额外加奖、败北按推进波次发放 40% 保底军功），确保玩家每一局都能推进局外成长。
2. **爽感立竿见影、无痛试错**：军略首级门槛低（30–50 军功，首战结束即可连点 2–3 级），且支持**免费一键重置返还 100% 军功**，鼓励玩家围绕 4 大分支自由洗点。
3. **兼顾养成爽感与硬核公平竞速**：默认开启局外军略，同时在军略页与选关/点将流程提供一键**「军略生效 / 净阵挑战」**切换；两种模式使用独立规则版本（`meta-b1-20261215-v1` 与 `meta-b1-20261215-pure-v1`），既不混榜，也与历史 `roguelite-a-20261214-v1` 等旧成绩完全隔离。
4. **44 将全开放、零倒退**：不把已开放的 44 名武将重新锁回，名将录定位为「全将图鉴 + 个人生涯战绩（出阵次数/胜场/三阶次数）」，直观沉淀玩家对喜爱武将的陪伴感并自然驱动军功簿。
5. **低操作摩擦**：军功簿自动把「可领取」成就置顶，提供「一键领取全部」与主菜单红点角标；不增加弹窗轰炸。

### 1.2 技术与隔离硬约束
- **纯 C# 5 领域层**：`MetaDefinitions.cs` 与 `MetaProgressionEngine.cs` 零 Unity 依赖、零反射、通过 `csc.exe /langversion:5 /warnaserror+` 编译，确保 WebGL/IL2CPP 与纯 C# 单元测试安全。
- **严守历史产物隔离**：
  - 绝不修改 `database-relief.json`、`database-expansion.json`、`database-roguelite.json` 与历史构建产物；
  - 新增正式配置 `UnityGame/Assets/Resources/Game/database-meta.json`（由 `tools/build_meta_content.py` 从 `database-roguelite.json` 派生注入 `Meta` 配置段与新规则版本）；
  - `BattleSession` 构造函数仅通过可选参数 `MetaBattleBonus metaBonus = null` 扩展，既有 140+ 规则/解压/扩容/肉鸽领域测试保持零改动全过；
  - 保留原 `GameProgress` 与 `RaceProgress` 的 `PlayerPrefs` 键零破坏。

---

## 2. JSON 版本化存档与双键热备架构

### 2.1 平铺存档模型（`MetaProfileData`）
严格遵循 `UnityEngine.JsonUtility` 序列化规则（无 `Dictionary`、无嵌套多态，键值统一用 `[Serializable] KeyIntPair` 与 `List<T>`）：

| 字段 | 类型 | 说明 |
|---|---|---|
| `SchemaVersion` | `int` | 固定当前版本 `1`；若读取到更高版本则拒绝覆写并降级为只读安全态 |
| `LegacyMigrated` | `bool` | 是否已执行旧 `GameProgress` 通关记录一次性迁移 |
| `DoctrineEnabled` | `bool` | 默认 `true`；一键切换局外军略生效或净阵挑战 |
| `MeritBalance` | `int` | 当前可用军功余额（始终 ≥ 0） |
| `TotalMeritEarned` | `int` | 历史累计获得军功总量（仅增不减，用于洗点守恒校验与成就） |
| `TotalBattles` | `int` | 总出战局数 |
| `TotalVictories` | `int` | 总胜利局数 |
| `TotalDefeatedEnemies` | `int` | 累计击退敌军总数 |
| `HighestBurst` | `int` | 历史单局最高连破档位（0/5/15/30/50） |
| `TotalTacticsPicked` | `int` | 累计局内选用军策次数 |
| `ClearedLevelIds` | `List<string>` | 已通关关卡 ID 列表（去重） |
| `PerfectLevelIds` | `List<string>` | 零漏兵满城防通关关卡 ID 列表（去重） |
| `FactionVictoryCounts` | `List<KeyIntPair>` | 四阵营纯队/主阵营（≥4 同阵营出阵）胜利次数 |
| `DoctrineLevels` | `List<KeyIntPair>` | 12 项军略节点等级（`nodeId -> level`） |
| `HeroStats` | `List<HeroCareerStat>` | 每名武将生涯战绩（`HeroId`, `DeployCount`, `VictoryCount`, `Tier3Count`） |
| `ClaimedAchievementIds` | `List<string>` | 已领取奖励的成就 ID 列表 |

### 2.2 `IMetaStorage` 双键热备与容错
- 抽象接口 `IMetaStorage`：`string ReadString(string key)`、`void WriteString(string key, string value)`、`void Save()`。
- 运行时实现 `PlayerPrefsMetaStorage`（兼容 Android / Windows / 未来微信小游戏 WebGL）；纯 C# 单测实现 `InMemoryMetaStorage`。
- 存储键：主键 `yanyi.meta.v1.main`，热备键 `yanyi.meta.v1.bak`。
- 外层信封 `MetaSaveEnvelope { int EnvelopeVersion; uint Checksum; string PayloadJson; }`，校验和采用确定性 FNV-1a 32 位算法。
- 写入顺序：先将当前已验证合法的旧主键内容（若存在）同步写入 `bak`，再将新信封写入 `main` 并调用 `Save()`；加载时若 `main` 损坏/校验失败/JSON 异常，自动回退读取 `bak`，若均不可用则初始化全新合法 `MetaProfileData`。

### 2.3 旧档一次性迁移规则
- 首次初始化（`LegacyMigrated == false`）时，外部传入只读委托 `Func<string, bool> isLegacyCleared` 与 `Func<string, int> getLegacyBestCastle`：
  - 遍历 `database.Levels`：若旧 `GameProgress.IsCleared(level.Id)` 为真，则补录进 `ClearedLevelIds` 并补发对应关卡的首通奖励军功；
  - 若 `getLegacyBestCastle(level.Id) >= level.CastleMaxHealth`，同步补录进 `PerfectLevelIds`；
  - 同步更新 `TotalVictories = Math.Max(TotalVictories, ClearedLevelIds.Count)` 与 `TotalBattles = Math.Max(TotalBattles, TotalVictories)`；
  - 标记 `LegacyMigrated = true` 立即落盘，后续启动绝不重复补发。

---

## 3. 局外经济循环、12 节点军略树与 20 项军功簿成就

### 3.1 单局军功结算公式（`MetaProgressionEngine.SettleBattle`）
| 关卡 ID | 胜利基础军功 | 首通额外奖励 | 零漏兵满城防奖励 | 击退全部 Boss 奖励 | 败北保底军功 |
|---|---:|---:|---:|---:|---|
| `huangjin` | 60 | +60 | +20 | +15 | `max(15, round(60 * 0.40 * waveRatio))` |
| `hulao` | 80 | +80 | +25 | +20 | `max(15, round(80 * 0.40 * waveRatio))` |
| `guandu` | 100 | +100 | +30 | +20 | `max(15, round(100 * 0.40 * waveRatio))` |
| `chibi` | 120 | +120 | +35 | +25 | `max(15, round(120 * 0.40 * waveRatio))` |
| `finale` | 150 | +150 | +45 | +30 | `max(15, round(150 * 0.40 * waveRatio))` |

注：`waveRatio = clamp(currentWave / totalWaves, 0, 1)`。败北最低保底 15 军功，首通额外奖励仅在首次通关该关卡时触发一次。

### 3.2 四分支 12 节点局外军略树（总上限 48 级，直接复用 `CombatModifiers`）

| 分支 | 节点 ID | 名称 | 满级 | 每级效果 | 满级总计 | 升级消耗（军功） | 对应 `CombatModifiers` / `BattleSession` 字段 |
|---|---|---|---:|---|---|---|---|
| **兵法** `offense` | `doc_off_damage` | 锋刃淬火 | 5 | 全军伤害 +3% | +15% | 30 / 50 / 80 / 120 / 170 | `GlobalDamageAdd` |
| **兵法** `offense` | `doc_off_pierce` | 破甲锥锋 | 4 | 无视护甲 +4% | +16% | 40 / 70 / 110 / 160 | `ArmorPierceAdd`（受 85% 封顶） |
| **兵法** `offense` | `doc_off_range` | 登高望远 | 3 | 全军射程 +4% | +12% | 50 / 90 / 140 | `GlobalRangeAdd` |
| **军政** `economy` | `doc_eco_gold` | 粮草先行 | 5 | 初始军饷 +25 | +125 | 30 / 50 / 80 / 120 / 170 | 开局 `Gold += BonusInitialGold` |
| **军政** `economy` | `doc_eco_discount` | 精兵简政 | 4 | 升阶费用 -3% | -12% | 45 / 75 / 115 / 165 | `UpgradeCostDiscount`（受 40% 封顶） |
| **军政** `economy` | `doc_eco_castle` | 固若金汤 | 4 | 城防上限 +3 | +12 | 35 / 60 / 95 / 140 | 开局 `MaxCastleHealth` 与 `CastleHealth += BonusCastleHealth` |
| **策令** `stratagem` | `doc_str_charge` | 令行禁止 | 4 | 军令充能 +5% | +20% | 40 / 70 / 110 / 160 | `StratagemChargeAdd` |
| **策令** `stratagem` | `doc_str_radius` | 雷霆万钧 | 3 | 军令范围 +6% | +18% | 50 / 90 / 140 | `StratagemRadiusAdd` |
| **策令** `stratagem` | `doc_str_reroll` | 谋定后动 | 2 | 波间免费重策 +1 次 | +2 次 | 80 / 160 | 开局 `FreeRerollsRemaining += BonusFreeRerolls` |
| **合击** `synergy` | `doc_syn_combo_cd` | 同舟共济 | 4 | 阵营合击冷却 -4% | -16% | 40 / 70 / 110 / 160 | `FactionComboCooldownReduce`（受 55% 封顶） |
| **合击** `synergy` | `doc_syn_combo_dmg` | 奇正相生 | 5 | 全阵营合击伤害 +5% | +25% | 35 / 60 / 95 / 140 / 190 | `GlobalFactionComboDamageAdd` |
| **合击** `synergy` | `doc_syn_status` | 乘胜追击 | 4 | 对异常状态增伤 +4% | +16% | 40 / 70 / 110 / 160 | `StatusTargetDamageAdd` |

- **免费一键重置**：清空所有 `DoctrineLevels` 并将已消耗的全部军功精确退回 `MeritBalance`（按 `Config` 累计原价返还，保证 `MeritBalance + InvestedMerit == TotalMeritEarned` 守恒不变式）。
- **规则版本切换**：
  - `BattleSession` 增加 `EffectiveCastleMaxHealth`（`= level.CastleMaxHealth + metaBonus.BonusCastleHealth`），血条显示、华佗/刘备/军策回城防均以 `EffectiveCastleMaxHealth` 为上限；
  - `BattleSession.ResolveRuleVersion(level, factionEnabled, metaActive)`：当 `level.CombatRuleVersion` 为 `meta-b1-20261215-v1` 且 `metaActive == false`（净阵）时返回 `meta-b1-20261215-pure-v1-army`，确保净阵成绩与带军略成绩自动分榜；旧版两参重载保持原签名与返回值不变。

### 3.3 军功簿成就体系（20 项，覆盖 4 类体验目标）

| 类别 | ID | 名称 | 条件（`Metric` / `Target`） | 奖励军功 |
|---|---|---|---|---:|
| **战役征程** | `ach_first_battle` | 初登沙盘 | 完成任意 1 场推演（`total_battles >= 1`） | 40 |
| **战役征程** | `ach_clear_huangjin` | 平定黄巾 | 通关「黄巾演武」（`level_clear:huangjin >= 1`） | 50 |
| **战役征程** | `ach_clear_hulao` | 虎牢扬威 | 通关「虎牢合战」（`level_clear:hulao >= 1`） | 60 |
| **战役征程** | `ach_clear_guandu` | 官渡破袁 | 通关「官渡沙盘」（`level_clear:guandu >= 1`） | 70 |
| **战役征程** | `ach_clear_chibi` | 赤壁借风 | 通关「赤壁两岸」（`level_clear:chibi >= 1`） | 80 |
| **战役征程** | `ach_clear_finale` | 天下归心 | 通关「群雄终局」（`level_clear:finale >= 1`） | 120 |
| **战役征程** | `ach_clear_all_5` | 五关全捷 | 通关全部 5 处关山（`cleared_levels_count >= 5`） | 150 |
| **战役征程** | `ach_perfect_1` | 滴水不漏 | 任意 1 关零漏兵满城防通关（`perfect_levels_count >= 1`） | 80 |
| **战役征程** | `ach_perfect_3` | 金汤铁壁 | 累计 3 关零漏兵满城防通关（`perfect_levels_count >= 3`） | 140 |
| **阵营兵道** | `ach_faction_shu` | 蜀汉兴师 | 含 ≥4 名蜀将出阵获胜 1 次（`faction_win:shu >= 1`） | 70 |
| **阵营兵道** | `ach_faction_wei` | 魏武虎贲 | 含 ≥4 名魏将出阵获胜 1 次（`faction_win:wei >= 1`） | 70 |
| **阵营兵道** | `ach_faction_wu` | 江东水师 | 含 ≥4 名吴将出阵获胜 1 次（`faction_win:wu >= 1`） | 70 |
| **阵营兵道** | `ach_faction_qun` | 群雄逐鹿 | 含 ≥4 名群将出阵获胜 1 次（`faction_win:qun >= 1`） | 70 |
| **战场锋芒** | `ach_kills_500` | 斩将搴旗 | 累计击退 500 名敌军（`total_kills >= 500`） | 60 |
| **战场锋芒** | `ach_kills_2000` | 万人敌 | 累计击退 2000 名敌军（`total_kills >= 2000`） | 100 |
| **战场锋芒** | `ach_burst_30` | 势如破竹 | 单局触发 30 连破（`highest_burst >= 30`） | 80 |
| **战场锋芒** | `ach_tactics_9` | 运筹帷幄 | 累计局内选用 9 次波间军策（`total_tactics >= 9`） | 60 |
| **名将养成** | `ach_heroes_12` | 广纳贤才 | 累计出阵过 12 名不同名将（`unique_heroes_deployed >= 12`） | 80 |
| **名将养成** | `ach_tier3_10` | 登峰造极 | 累计将武将升至三阶 10 次（`total_tier3 >= 10`） | 80 |
| **名将养成** | `ach_doctrine_10` | 兵书大成 | 局外军略总等级达到 10 级（`doctrine_total_level >= 10`） | 120 |

---

## 4. UI 界面与导航流设计（全屏青绿绘卷风，适配 1920×1080 与 2400×1080）

### 4.1 主菜单入口（`MenuViews.Main`）
- 保持原有右侧三位名将与远山留白零遮挡；
- 将「开始推演 ›」微调至 `x=102, y=654, w=466, h=96`；
- 其下方 `x=102, y=766, h=74` 横排 3 枚国风玉简入口（每枚宽 `148`，间距 `11`，总宽 `466` 与主按钮严格左齐右齐）：
  1. `名将录`（进入 `MetaRosterView`，附 `44将` 细标）
  2. `军功簿`（进入 `MetaAchievementsView`，存在可领成就时右上角显示朱砂红点数字）
  3. `军略`（进入 `MetaDoctrineView`，显示当前可用军功或 `净阵` 标记）
- 底部注释微调至 `y=856`。

### 4.2 三个独立全屏子页（复用 `MenuViews` 页眉墨韵与铜边体系，各自独立成文件）
1. **名将录（`MetaRosterView.cs`）**：
   - 顶部栏：`‹ 返回` + 标题「名将录 · 四十四将」+ 右侧生涯摘要（已出阵名将 `X / 44` · 总胜场 `Y`）；
   - 左侧列表区（`x=48..1120`）：阵营筛选标签（`全部 / 蜀 / 魏 / 吴 / 群`）+ 定位筛选标签（`全定位 / 破阵 / 清场 / 拦截 / 谋略 / 补位`）+ 4×3 分页网格卡片（含立绘头像、阵营色条、名称、定位、胜场角标）与上一页/下一页控制；
   - 右侧详情卡（`x=1150..1872`）：2K 全身立绘、阵营印、称号与定位、四维基础数值（费用/射程/攻击/频率）、一/二/三阶完整质变文本（直读 `HeroGrowth.Resolve` / `HeroSkillPreview`）、以及底部**个人战绩卡（出阵次数 / 胜场 / 三阶次数）**。
2. **军功簿（`MetaAchievementsView.cs`）**：
   - 顶部栏：`‹ 返回` + 标题「军功簿 · 建功立业」+ 当前军功余额胶囊 + 右上角 **「一键领取全部（+N 军功）」** 朱砂主按钮（无可领项时灰态禁用）；
   - 分类页签（`全部 / 可领取 / 战役 / 阵营 / 战场 / 养成`）+ 2×4 分页成就卡（自动将可领取项排最前、进行中居中、已领取沉底）；每卡显示名称、条件、进度条与 `当前/目标`、奖励军功数及单卡「领取」按钮。
3. **军略养成（`MetaDoctrineView.cs`）**：
   - 顶部栏：`‹ 返回` + 标题「军略养成 · 运筹帷幄」+ 当前军功余额 + **「军略生效 / 净阵挑战」一键切换开关** + **「免费重置（返还 N）」** 按钮（零投入时禁用）；
   - 主体区：4 列并行绘卷分支面板（**兵法 / 军政 / 策令 / 合击**），每列 3 张军略节点卡，展示节点名、当前/满级进度条、当前效果与下一级增量、以及清晰的「研习（消耗 X 军功）」按钮（余额不足或满级自动呈现明确状态文案）；
   - 底部常驻「当前局外总览条」，实时汇总当前对局将生效的所有非零局外词条（或在净阵态明确提示「净阵模式：局外加成已临时关闭，成绩计入净阵榜」）。

### 4.3 选关页与战后结算页联动
- **选关页（`MenuViews.Levels`）**：在战役预览区清晰显示当前是「军略已启用」还是「净阵模式」，并按对应 `RuleVersion` 查询并展示该模式下的竞速最快纪录，附一键切换按钮或跳转军略提示。
- **结算页（`RaceResultView`）**：当存在 `BattleMetaSummary` 时，在战报区域新增醒目的「本局军功」横条，显示 `+总计军功`（明细如 `基础60 + 首通60 + 完美20`）以及新达成可领军功成就数（若有），同时支持一键返回结算后的军功/军略页。

---

## 5. 模块边界与文件清单

| 层级 | 文件 | 职责 |
|---|---|---|
| 内容工具 | `tools/build_meta_content.py`、`tools/test_meta_content.py` | 从 `database-roguelite.json` 派生生成并严格校验 `database-meta.json`（含 12 军略、20 成就、关卡军功表与 `meta-b1-20261215-v1`） |
| Domain | `UnityGame/Assets/Scripts/Domain/MetaDefinitions.cs` | 全部 `[Serializable]` 平铺配置、存档、战绩、结算摘要与 `MetaBattleBonus` 数据模型 |
| Domain | `UnityGame/Assets/Scripts/Domain/MetaProgressionEngine.cs` | 军略加成合成、升级/洗点守恒、对局军功结算、20 项成就评估/领取、旧档迁移与校验和编解码 |
| Domain（微改） | `CombatModifiers.cs`、`BattleSession.cs`、`BattleSession.Tactics.cs`、`FactionCombat.cs`、`Definitions.cs`、`CatalogValidator.cs` | 挂载可选 `MetaBattleBonus`（默认 `null`）、新增 `EffectiveCastleMaxHealth` 与 `GlobalFactionComboDamageAdd`、追踪单局最高连破 `HighestBurstTier`、校验 `Meta` 配置段 |
| Presentation | `UnityGame/Assets/Scripts/Presentation/MetaStorage.cs` | `IMetaStorage` 接口、`PlayerPrefsMetaStorage`、`InMemoryMetaStorage` 与 `MetaProfileService` |
| Presentation | `MetaRosterView.cs`、`MetaAchievementsView.cs`、`MetaDoctrineView.cs` | 三个独立全屏青绿绘卷子页 |
| Presentation（微改） | `MenuViews.cs`、`GameFlow.cs`、`BattleView.cs`、`RaceResultView.cs`、`YanyiGame.cs` | 主菜单 3 玉简入口、页面导航与返回键栈、战后自动结算军功与生涯战绩、优先加载 `database-meta.json` |
| Tests & Editor | `UnityGame/Tests/MetaDomainTests.cs`、`Run-MetaDomainTests.ps1`、`UiMetaChecks.cs`、`YanyiBuild.cs`、`tools/Build-Game.ps1` | 纯 C# 领域全覆盖测试、Unity 1920/2400 自动化 UI 验证与截图留档、独立 `Meta` / `WindowsMetaB1` / `AndroidMetaB1` 构建入口 |

---

## 6. 验收标准

1. **内容校验**：`tools/build_meta_content.py --verify-only` 与 `tools/test_meta_content.py` 全过，历史 `database-roguelite.json` / `database-expansion.json` / `database-relief.json` 零修改。
2. **纯 C# 领域测试**：`Run-MetaDomainTests.ps1` 覆盖存档 JSON 序列化、损坏回退热备、高版本拒写、旧档迁移幂等、升级/洗点军功守恒、净阵/军略分榜、`CombatModifiers` 合并封顶、胜/败/首通/完美军功结算、20 项成就与一键领奖、以及 5 关带满级军略全胜模拟；既有 `Run-Tests.ps1`（140/140）、`Run-ReliefDomainTests.ps1`、`Run-ExpansionDomainTests.ps1`、`Run-RogueliteDomainTests.ps1` 零回归。
3. **Unity 自动化验收**：`./tools/Build-Game.ps1 -Target Meta` 验证主菜单 3 入口、名将录 44 将筛选与生涯统计、军功簿一键领奖、军略升级/洗点/净阵切换、完整通关结算军功，并在 `docs/ui/runtime-meta-b1-20261215/` 输出 1920×1080 与 2400×1080 无越界截图；`-Target Audio` 与 `-Target WindowsMetaB1` 独立构建及无界面启动冒烟全部通过。
