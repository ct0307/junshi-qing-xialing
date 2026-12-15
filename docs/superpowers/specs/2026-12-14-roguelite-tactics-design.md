# 军师请下令 — 子项目 A：局内轻肉鸽「波间军策三选一」设计规格书

- **日期**：2026-12-14
- **状态**：待用户最终审阅（审阅通过后进入 `writing-plans` 实施计划阶段）
- **基线版本**：基于 44 将扩容版（`database-expansion.json` / `expansion-44-20261214-v1`）独立演进；与并行推进的子项目 0.5（音频重塑专项）完全解耦
- **所属长线总蓝图**：
  1. **子项目 0（已完成）**：武将池第一批扩容（25 → 44 名，四阵营各 11 人 + 5 个通用战场原语）
  2. **子项目 0.5（并行推进中）**：音频重塑专项（新国风交响民乐双轨 BGM + 12 武器族 Foley + 15 条短语音 + 12 声部侧链混音）
  3. **子项目 A（本文档）**：局内轻肉鸽「波间军策三选一」（数据驱动 `CombatModifiers` + 事件钩子管线 + 28 张军策卡池 + IAA `IRewardProvider` 契约）
  4. **子项目 B（后续）**：主菜单外循环骨架（JSON 版本化存档 + 名将录 + 军功簿 + 军略养成 + 第二批 +16 将扩至 60 将）
  5. **子项目 C（后续）**：无尽演武模式 + 经典名将小羁绊 + 跨关自选计策 + 战前/Boss 轻量气泡台词

---

## 1. 目标、非目标与架构原则

### 1.1 核心目标
1. **打破局内流程同质化**：通过每局固定 3 次的「波间军策三选一」，把 44 名武将、4 阵营合击、5 套军师计策与 5 种地形/状态原语串联为 5 大鲜明构筑流派（军令永动、阵营合击、割草清屏、单点斩将、滚雪球/铁壁），让同一关卡每局都有不同的成型路径与后期割草高潮。
2. **搭建一鱼三吃的修饰器底座**：以纯 C# 5、零反射、平铺 `[Serializable]` 数据模型落地 `CombatModifiers` 与统一事件钩子管线，使后续子项目 B（局外军略树永久词条）与子项目 C（经典名将小羁绊、无尽演武每 3 波抽卡）直接复用同一结算底座，无需二次返工。
3. **预留合规 IAA 变现接口**：在 Presentation 层落地 `IRewardProvider` 激励契约（含激励重抽与全策尽收能力及自动化测试覆盖），单机离线版默认挂载 `DisabledRewardProvider`（UI 干净无假广告占位符），未来接入微信/抖音小游戏激励视频 SDK 仅需替换 Provider 实现。
4. **严守历史产物隔离与微信小游戏兼容**：
   - 绝不修改 `database-relief.json`、`database-expansion.json`、`Builds/Relief-20261202` 与 `Builds/Expansion-20261214`；
   - 新增独立配置 `database-roguelite.json` 与独立规则版本 `roguelite-a-20261214-v1`，成绩与历史版本自动隔离；
   - 全程遵循 C# 5（`csc.exe /langversion:5 /warnaserror+`）与 Unity `JsonUtility` 平铺规范，零反射、零动态表达式解析，确保 WebGL/IL2CPP 兼容。

### 1.2 非目标（显式排除）
- 不在本阶段实现局外存档 JSON 迁移、名将录、军功簿、局外军略树（归属子项目 B）。
- 不在本阶段实现无尽演武、经典名将小羁绊、跨关自选军师计策、战前/Boss 气泡台词（归属子项目 C）。
- 不在本阶段修改任何音频资源、音频导入器或音频引擎内部实现（严格避让并行推进的子项目 0.5；本阶段弹窗与触发反馈仅复用 `GameAudio` 既有公开接口）。
- 不在本阶段上调现有五关基础波次敌军血量或改写旧 44 将基础属性（保持 1× 更爽解压、2×/3× 靠构筑破局，极限数值压力留给无尽模式）。

---

## 2. 核心玩法循环与弹卡规则

### 2.1 弹卡触发节点（每局固定 3 次）

所有触发波次由 `LevelDefinition.TacticDraft.TriggerWaves` 配置驱动（便于后续无尽演武切换为 `RepeatIntervalWaves = 3`）：

| 关卡类型 | 对应关卡 | `TriggerWaves`（完成该波后弹出） | 品质保底策略（3 选 1） |
| --- | --- | --- | --- |
| 10 波关 | 黄巾演武（`huangjin`）、虎牢合战（`hulao`） | `[2, 5, 8]` | **第 1 轮**：常策 65% / 良策 25% / 奇谋 10%（允许惊喜奇谋）<br>**第 2 轮**：保底 ≥1 良策；其余槽位常策 40% / 良策 30% / 奇谋 30%<br>**第 3 轮（决战前）**：保底 ≥1 奇谋 + ≥1 良策；剩余 1 槽常策 30% / 良策 45% / 奇谋 25% |
| 9 波关 | 官渡沙盘（`guandu`） | `[2, 5, 7]` | 同上 |
| 8 波关 | 赤壁两岸（`chibi`）、群雄终局（`finale`） | `[2, 4, 6]` | 同上 |

### 2.2 触发时机与停表边界
- 当 `CurrentWave` 在 `TriggerWaves` 中且尚未为该波弹出过军策时，在 **波次清场过渡完成且 `WaveBenefits()` 结算之后** 自动进入 `BattleState.TacticDraft`：
  1. 若此时处于 `StratagemAiming == true`，先自动调用 `CancelStratagemAim()` 退出军令瞄准慢放；
  2. 冻结 `Tick()`、战斗时间 `Time`、进军时间 `MarchTime` 以及竞速时钟 `ElapsedSeconds`（选卡思考时间**绝不计入竞速成绩**）；
  3. 禁止布阵、调位、升阶、撤回与下令操作；
  4. 玩家确认选卡（或通过激励全拿）后，立即应用即时效果并重算 `CombatModifiers`，状态切回 `BattleState.Running`，并将波间过渡 `nextWaveAt` 校准为 `Math.Max(nextWaveAt, MarchTime + 1.2f)`，给玩家 1.2s 的视觉缓冲再接下一波；
  5. 若处于 `TacticDraft` 期间触发系统切后台（`PauseForSystem`），保持 `BattleState.TacticDraft` 不降级为 `Paused`，回到前台后无缝继续当前 3 张候选卡。

### 2.3 智能防“死卡”抽卡与去重规则
1. **确定性伪随机**：每局初始化 `TacticDraftEngine` 时接收显式 `uint seed`（正式对局默认由当前关卡 ID + 阵容哈希 + 启动时间戳构造；单元测试与模拟传入固定 `seed` 实现 100% 确定性复现），内部采用纯值类型 `XorShift32`，不依赖 `System.Random` 跨平台实现差异。
2. **阵容条件过滤**：
   - `RequireFaction` 非空时，统计本局**有效可用阵容（`roster - excluded`）**中该阵营武将数，必须 `>= RequireFactionMinCount`（默认 2）才允许入池；
   - `RequireRole` 非空时，统计有效阵容中该定位武将数，必须 `>= RequireRoleMinCount`（默认 2）才允许入池；
   - 严禁出现“全蜀阵容抽到吴国增益”或“无定点破阵将却抽到定点破阵卡”的废卡。
3. **叠层上限与去重**：
   - 已达到 `MaxStacks` 的卡牌自动移出候选池；
   - 同一轮 3 张候选卡 `Id` 互不重复；
   - 执行「重策（重抽）」时，优先排除刚展示的 3 张卡（仅当剩余合法池不足 3 张时，允许按固定顺序补足，避免死循环或空槽）。
4. **保底降级**：若因过滤或已选满导致某品质池为空，自动向相邻可用低品质池回退（`epic → rare → common`），确保永远生成完整 3 张有效卡（除非全池剩余合法卡总数 `< 3`，此时展示全部剩余卡）。

---

## 3. 28 张军策完整数据契约（5 大流派 · 3 档品质）

> 共 **13 张常策（`common`，青玉）+ 10 张良策（`rare`，鎏金）+ 5 张奇谋（`epic`，朱砂金印）**，合计 28 张。
> 命名与字段完全对齐 `database-expansion.json` 既有标识符（阵营：`shu`/`wei`/`wu`/`qun`；定位：`定点破阵`/`群体清场`/`路线拦截`/`协同谋略`/`灵活补位`；负面状态：燃烧/中毒/减速/易伤/必报印）。

### 3.1 流派一：军令永动（`stratagem`，5 张）

| 编号 | `Id` | 策名 | 品质 | `MaxStacks` | 入池条件 | 核心效果与字段映射 |
| --- | --- | --- | --- | --- | --- | --- |
| ① | `tactic_rapid_edict` | 急令催征 | `common` | 2 | 无 | 军令充能速度 +30%（`StratagemChargeAdd = 0.30`） |
| ② | `tactic_thunder_edict` | 雷厉风行 | `common` | 2 | 无 | 军师下令作用范围/路段宽度 +25%（`StratagemRadiusAdd = 0.25`），Boss 定身 +0.6s（`StratagemBossStunAdd = 0.60`） |
| ③ | `tactic_mountain_command` | 令出如山 | `rare` | 1 | 无 | 释放军师下令后，全军 6s 内攻速 +30%（`HookId = "stratagem_haste_6s"`） |
| ④ | `tactic_swift_burst` | 兵贵神速 | `rare` | 1 | 无 | 单局内触发 15 / 30 / 50 连破高潮时，各额外立即充能 12 点军令（`HookId = "burst_bonus_charge"`） |
| ⑤ | `tactic_heaven_mandate` | 天命军令 | `epic` | 1 | 无 | 下令结算后立即返还 35% 军令充能，且对命中范围内的重甲精锐与 Boss 追加 12% 当前生命的无视护甲破阵伤（`HookId = "stratagem_refund_35"`） |

### 3.2 流派二：阵营合击（`faction`，7 张）

| 编号 | `Id` | 策名 | 品质 | `MaxStacks` | 入池条件 | 核心效果与字段映射 |
| --- | --- | --- | --- | --- | --- | --- |
| ⑥ | `tactic_shu_unity` | 蜀汉齐心 | `common` | 2 | `shu >= 2` | 蜀将伤害 +20%（`TargetFaction = "shu"`, `DamageAdd = 0.20`），蜀阵营合击伤害 +35%（`FactionComboDamageAdd = 0.35`） |
| ⑦ | `tactic_wei_tiger` | 魏武虎贲 | `common` | 2 | `wei >= 2` | 魏将攻速 +18%（`TargetFaction = "wei"`, `AttackSpeedAdd = 0.18`），魏虎豹骑合击波及半径 +30%（`FactionComboRadiusAdd = 0.30`） |
| ⑧ | `tactic_wu_inferno` | 江东烈焰 | `common` | 2 | `wu >= 2` | 吴将伤害 +18%（`TargetFaction = "wu"`, `DamageAdd = 0.18`），灼烧与余烬持续时间 +35%（`BurnDurationAdd = 0.35`） |
| ⑨ | `tactic_qun_warlord` | 群雄割据 | `common` | 2 | `qun >= 2` | 群将射程 +15%（`TargetFaction = "qun"`, `RangeAdd = 0.15`），群雄孤军/合击雷击伤害 +40%（`FactionComboDamageAdd = 0.40`） |
| ⑩ | `tactic_chain_formation` | 阵势连环 | `rare` | 1 | 无 | 全阵营合击冷却 -25%（`FactionComboCooldownReduce = 0.25`） |
| ⑪ | `tactic_sworn_distance` | 义气相投 | `rare` | 1 | 无 | 阵营合击连携判定距离 +25%（`FactionComboDistanceAdd = 0.25`） |
| ⑫ | `tactic_all_hearts` | 天下归心 | `epic` | 1 | 无 | 每次阵营合击触发时，立即重置全队普攻计时器并额外充能 10 点军令（`HookId = "combo_reset_charge"`） |

### 3.3 流派三：割草清屏（`aoe`，7 张）

| 编号 | `Id` | 策名 | 品质 | `MaxStacks` | 入池条件 | 核心效果与字段映射 |
| --- | --- | --- | --- | --- | --- | --- |
| ⑬ | `tactic_aoe_mastery` | 破阵强攻 | `common` | 2 | `群体清场 >= 2` | 「群体清场」定位武将伤害 +22%（`TargetRole = "群体清场"`, `DamageAdd = 0.22`） |
| ⑭ | `tactic_gale_tempo` | 疾风骤雨 | `common` | 2 | 无 | 全军攻速 +15%（`AttackSpeedAdd = 0.15`） |
| ⑮ | `tactic_far_sight` | 千里追魂 | `common` | 2 | 无 | 全军射程 +14%（`RangeAdd = 0.14`） |
| ⑯ | `tactic_wind_fire` | 借风助火 | `rare` | 1 | 无 | 对处于燃烧、中毒（毒瘴）、减速、易伤或必报印状态下的敌军伤害 +22%（`StatusTargetDamageAdd = 0.22`） |
| ⑰ | `tactic_execute_weak` | 穷寇必追 | `rare` | 1 | 无 | 对生命值低于 40% 的敌军伤害 +35%（`LowHpThreshold = 0.40`, `LowHpDamageAdd = 0.35`） |
| ⑱ | `tactic_death_shatter` | 死战余威 | `rare` | 1 | 无 | 击退持盾甲兵（`shield`）或重甲精锐（`elite`）时，向周围 135 半径爆裂溅射目标最大生命 22% 的物理伤害（`HookId = "elite_death_splash"`） |
| ⑲ | `tactic_flame_chain` | 烈焰连营 | `epic` | 1 | 无 | 击退非 Boss 普通敌军时有 25% 确定性概率引爆 145 半径烈焰冲击波（造成目标最大生命 35% 伤害并附 3s 灼烧，续接连破；冲击波本身击杀不再二次递归引爆，`HookId = "fodder_fire_nova"`） |

### 3.4 流派四：单点斩将（`single`，5 张）

| 编号 | `Id` | 策名 | 品质 | `MaxStacks` | 入池条件 | 核心效果与字段映射 |
| --- | --- | --- | --- | --- | --- | --- |
| ⑳ | `tactic_slayer_banner` | 斩将夺旗 | `common` | 2 | `定点破阵 >= 2` | 「定点破阵」定位武将伤害 +25%（`TargetRole = "定点破阵"`, `DamageAdd = 0.25`） |
| ㉑ | `tactic_pierce_arrow` | 破甲重矢 | `common` | 2 | 无 | 全军攻击无视 40% 护甲（`ArmorPierceAdd = 0.40`），对盾兵与重甲精锐额外伤害 +20%（`ShieldEliteDamageAdd = 0.20`） |
| ㉒ | `tactic_capture_king` | 擒贼擒王 | `rare` | 1 | 无 | 对 Boss 伤害 +30%（`BossDamageAdd = 0.30`），Boss 每累计损失 10% 生命立即奖励 15 军饷（`HookId = "boss_step_gold"`） |
| ㉓ | `tactic_lone_apex` | 孤胆破阵 | `rare` | 1 | 无 | 场上三阶满级武将伤害 +28%（`Tier3DamageAdd = 0.28`）、攻速 +15%（`Tier3AttackSpeedAdd = 0.15`） |
| ㉔ | `tactic_peerless_blade` | 无双破军 | `epic` | 1 | 无 | 任意武将释放主动专属技能命中主目标时，额外追加一道 45% 技能威力的无视护甲穿刺剑气（设防重入标记不重复触发自身，`HookId = "skill_bonus_pierce"`） |

### 3.5 流派五：滚雪球 / 铁壁（`snowball`，4 张）

| 编号 | `Id` | 策名 | 品质 | `MaxStacks` | 入池条件 | 核心效果与字段映射 |
| --- | --- | --- | --- | --- | --- | --- |
| ㉕ | `tactic_economy_plan` | 开源节流 | `common` | 2 | 无 | 立即获得 80 军饷（`InstantGold = 80`），此后全军升阶消耗 -15%（`UpgradeCostDiscount = 0.15`） |
| ㉖ | `tactic_iron_fortress` | 固若金汤 | `common` | 2 | 无 | 立即回复 5 点城防（不超过上限，`InstantCastleHeal = 5`）；此后每次波末若本波零漏兵额外回复 1 点城防（`CleanWaveCastleHeal = 1`） |
| ㉗ | `tactic_field_marshal` | 临阵督战 | `rare` | 1 | 无 | 场上每存在 1 名三阶满级武将，全军伤害 +4%，最高 +40%（`PerTier3HeroDamageAdd = 0.04`, `PerTier3HeroDamageCap = 0.40`） |
| ㉘ | `tactic_peerless_talent` | 国士无双 | `epic` | 1 | 无 | 立即随机令场上 2 名未满阶武将免费升 1 阶（不足 2 名时按剩余人数升阶；若场上全员已满阶或无可用目标，转为立即获得 260 军饷 + 全军伤害 +18%，`InstantFreeUpgradeCount = 2`, `FallbackGold = 260`, `FallbackDamageAdd = 0.18`） |

---

## 4. 领域层架构与结算规范

### 4.1 文件拆分与职责边界（纯 C# 5）

| 文件路径 | 操作 | 职责 |
| --- | --- | --- |
| `UnityGame/Assets/Scripts/Domain/TacticDefinitions.cs` | Create | `TacticCardDefinition`、`TacticDraftConfig`、`TacticDraftState`（只读快照给 UI）、`PickedTacticEntry`（`CardId` + `Stacks`） |
| `UnityGame/Assets/Scripts/Domain/CombatModifiers.cs` | Create | 聚合静态与动态修饰器，提供 `Rebuild(cards, picked, fallbackDamageAdd)`、`GetDamageMultiplier(hero, enemy, tier3Count)`、`GetAttackSpeedMultiplier(hero, now)`、`GetRangeMultiplier(hero)`、`GetArmorPierce()`、`GetUpgradeCostMultiplier()` 等无 GC 纯查询方法 |
| `UnityGame/Assets/Scripts/Domain/TacticDraftEngine.cs` | Create | 纯值类型 `XorShift32` 确定性 RNG；智能过滤、品质保底抽卡、去重重策、㉘ 国士无双确定性选将与 ⑲ 烈焰连营 25% 确定性判定 |
| `UnityGame/Assets/Scripts/Domain/BattleSession.Tactics.cs` | Create | `BattleSession` partial：弹卡触发检查、`PendingTacticDraft`、`PickedTactics`、`TryPickTactic(cardId)`、`TryFreeRerollTactics()`、`TryRewardRerollTactics()`、`TryRewardTakeAllTactics()` 与 6 个内部钩子 |
| `UnityGame/Assets/Scripts/Domain/Definitions.cs` | Modify | `GameDatabase` 新增 `List<TacticCardDefinition> TacticCards`；`LevelDefinition` 新增 `TacticDraftConfig TacticDraft` |
| `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | Modify | `BattleState` 新增 `TacticDraft`；`EnemyUnit` 新增 `BossTacticGoldStepsAwarded`（与 `BossChargeStepsAwarded` 解耦，互不影响） |
| `UnityGame/Assets/Scripts/Domain/BattleSession.cs` | Modify | 构造函数支持可选 `uint tacticSeed = 0`；在波末结算后调用 `CheckTriggerTacticDraft()`；`GetUpgradeCost` 接入 `Modifiers.GetUpgradeCostMultiplier()`；`Tick`/`CanDeploy` 严守 `TacticDraft` 停表 |
| `UnityGame/Assets/Scripts/Domain/CombatSystem.cs` | Modify | 在 `Power`/`Damage`/`Kill`/`GetBasicCooldown`/`GetAttackCooldown`/技能释放与射程判定处挂接 `CombatModifiers` 与 `OnHeroPrimarySkillCast`/`OnEnemyKilled`/`OnEnemyDamaged` |
| `UnityGame/Assets/Scripts/Domain/StratagemRules.cs` | Modify | `GetStratagemRadius` 接入 `StratagemRadiusAdd`；Boss 定身接入 `StratagemBossStunAdd`；充能接入 `StratagemChargeAdd`；`TryCastStratagem` 末尾触发 `OnStratagemCast`（③ 令出如山 + ⑤ 天命军令） |
| `UnityGame/Assets/Scripts/Domain/FactionCombat.cs` | Modify | 合击冷却、判定距离、伤害与魏国范围接入 `CombatModifiers`；触发合击后回调 `OnFactionComboTriggered`（⑫ 天下归心） |
| `UnityGame/Assets/Scripts/Domain/CatalogValidator.cs` | Modify | 校验 `TacticCards` ID 唯一、品质/流派合法、数值非负、依赖的阵营/定位名有效、`TriggerWaves` 升序且不超出关卡总波数 |

### 4.2 乘区汇总与数值防失控上限

为保证构筑爽感同时杜绝极端组合数值失控或零除异常，统一执行以下公式与硬上限：

1. **攻方基础乘区（加法汇总）**：
   - `offenseAdd = GlobalDamageAdd + FactionDamageAdd(hero.Faction) + RoleDamageAdd(hero.Role) + (hero.Level >= 3 ? Tier3DamageAdd : 0) + Min(PerTier3HeroDamageCap, tier3HeroCount * PerTier3HeroDamageAdd) + FallbackDamageAdd`
2. **受击条件乘区（加法汇总）**：
   - `condAdd = (IsUnderNegativeStatus(enemy) ? StatusTargetDamageAdd : 0) + (enemy.Health / enemy.MaxHealth < LowHpThreshold ? LowHpDamageAdd : 0) + (enemy.Definition.IsBoss ? BossDamageAdd : 0) + (IsShieldOrElite(enemy) ? ShieldEliteDamageAdd : 0)`
   - 其中 `IsUnderNegativeStatus(enemy)` 统一判定：`Time < BurnUntil || Time < EmberUntil || Time < PoisonUntil || Time < SlowUntil || Time < VulnerableUntil || Time < DisciplineVulnUntil || Time < VendettaUntil`（天然兼容 44 将毒瘴与必报印）。
3. **跨区乘法结算**：`finalMultiplier = (1f + offenseAdd) * (1f + condAdd)`。
4. **安全硬上限与攻速换算**：
   - 军策额外攻速倍率封顶：`AttackSpeedMultiplier <= 2.40f`（含 ③ 令出如山 6s 爆发），实际普攻/技能间隔统一按 `effectiveInterval = baseInterval / AttackSpeedMultiplier` 计算
   - 阵营合击冷却缩减封顶：`FactionComboCooldownReduce <= 0.55f`
   - 升阶军饷折扣封顶：`UpgradeCostDiscount <= 0.40f`
   - 护甲穿透封顶：`ArmorPierceAdd <= 0.85f`（与武将固有破甲取叠加后截断至 `1.0f`）
   - 军令单次返还封顶：`StratagemRefundRatio <= 0.50f`
5. **防重入与递归保护**：
   - **⑲ 烈焰连营** 与 **⑱ 死战余威** 结算时置位 `inTacticDeathProc = true`，在 `finally` 复位；保护块内击杀的敌人不再触发二次死亡爆裂，但正常结算击杀赏金、连破计数与军令充能；
   - **㉔ 无双破军** 追加穿刺剑气时置位 `inTacticSkillProc = true`，禁止递归触发自身。
6. **连破高潮 ④ 兵贵神速 准确归属**：
   - 在 `BattleSession` 中维护与表现层 `BattleFeedbackState.CreateRelief()` 同构的 **`1.0s` 滚动续期连破窗口**（每次击杀将截止时刻顺延 `1.0s`，超时则重置计数），单窗口内首次越过 `15 / 30 / 50` 档时各触发一次 +12 军令充能（不受 `suppressingStratagemCharge` 屏蔽，但封顶于 `StratagemMaxCharge`），确保纯 C# Domain 无头验收与 UI 连破播报 100% 同步。

---

## 5. 交互 UI、IAA 预留流与表现复用

### 5.1 新增与修改的 Presentation 文件

| 文件路径 | 操作 | 职责 |
| --- | --- | --- |
| `UnityGame/Assets/Scripts/Presentation/RewardProvider.cs` | Create | `RewardPlacement`、`RewardResult`、`IRewardProvider`、`DisabledRewardProvider`（离线默认）与 `MockRewardProvider`（测试桩） |
| `UnityGame/Assets/Scripts/Presentation/BattleTacticModalView.cs` | Create | 波间军策三选一绘卷弹窗：3 张玉简卡片（青玉/鎏金/朱砂区分品质）、0.35s 弹出防误触输入锁、免费重策按钮、受 `IRewardProvider.IsAvailable` 门控的激励按钮槽位 |
| `UnityGame/Assets/Scripts/Presentation/BattleView.cs` | Modify | 检测 `Session.State == BattleState.TacticDraft` 自动唤起 `BattleTacticModalView`；顶栏增加极简「已选军策（`策 X/3`）」胶囊与点击展开的只读汇总浮窗；播放 `tactic_nova` / `tactic_pierce` / `tactic_buff` 视觉反馈 |
| `UnityGame/Assets/Scripts/Presentation/BattleResultView.cs` | Modify | 胜/负战报页新增「本局军策」徽章行（有选卡时展示，无选卡时隐藏） |
| `UnityGame/Assets/Scripts/Presentation/GameFlow.cs` | Modify | 持有可注入的 `IRewardProvider`（默认 `DisabledRewardProvider`）；处理 `TacticDraft` 状态下的系统切后台保护与 Android 返回键唤起暂停页 |
| `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs` | Modify | 配置加载顺序更新为 `database-roguelite` → `database-expansion` → `database-relief` → `database-topology` |

### 5.2 IAA 激励调用状态机

```text
[离线默认 DisabledRewardProvider]
  IsAvailable(TacticReroll) == false  ──▶ UI 不渲染激励重策按钮
  IsAvailable(TacticTakeAll) == false ──▶ UI 不渲染全策尽收按钮

[接入 WeChatRewardProvider / 测试 MockRewardProvider]
  点击激励按钮 ──▶ 锁定弹窗交互(防连点) ──▶ RequestReward(placement, callback)
    ├── Granted     ──▶ 调用 Session.TryRewardRerollTactics() 或 TryRewardTakeAllTactics()，扣减单轮/单局激励配额
    ├── Cancelled   ──▶ 解锁交互，停留在原 3 张候选卡，提示“未完成激励，可继续选策”，不吞配额
    └── Unavailable ──▶ 解锁交互，隐藏该按钮并提示“暂不可用”，不卡死流程
```

配额约束（防滥用）：每轮三选一最多 1 次激励重策；每局最多 1 次「全策尽收」（同时获得当前展示的 3 张卡，依次执行即时效果并重算 `CombatModifiers` 后恢复战斗）。

### 5.3 全面屏与视听解耦约束
- **全面屏安全区**：`BattleTacticModalView` 锚定在 `StageFit` 安全区内，3 张卡片宽度与间距同时在 `1920×1080` 与 `2400×1080`（含左右挖孔安全距）下保持居中无裁切、按钮点击热区 ≥ `48dp`；
- **音频避让**：仅调用 `GameAudio` 现有公开方法（不改 `GameAudio.cs` / `AudioCatalog.cs` / `AudioAssetImporter.cs` 及 `Resources/Audio/`）；
- **特效复用**：`tactic_nova`（⑱/⑲）复用 `vfx_shockwave_gold` / `vfx_fire_slash`，`tactic_pierce`（㉔）复用 `vfx_spear_thrust`，零新增外部贴图依赖。

---

## 6. 数据生成、版本隔离与验收标准

### 6.1 数据与构建隔离
- **生成脚本**：`tools/build_roguelite_content.py`（只读 `database-expansion.json` → 写入 `database-roguelite.json`，规则版本 `roguelite-a-20261214-v1`，支持 `--verify-only`）；
- **内容单测**：`tools/test_roguelite_content.py`（校验 28 张卡完整性、旧 44 将逐字段零变化、五关 `TriggerWaves` 合规、规则版本隔离）；
- **独立构建**：`YanyiBuild.cs` 新增 `BuildWindowsRoguelite` / `BuildAndroidRoguelite`，`tools/Build-Game.ps1` 新增 `Roguelite` / `WindowsRoguelite` / `AndroidRoguelite`，产物独立输出至 `UnityGame/Builds/Roguelite-20261214/`，绝不覆盖 `Relief-20261202` 与 `Expansion-20261214`。

### 6.2 4 层自动化验收清单

| 层级 | 验收命令 / 工具 | 必过断言 |
| --- | --- | --- |
| **1. Python 配置校验** | `python tools/build_roguelite_content.py --verify-only`<br>`python tools/test_roguelite_content.py` | 28 卡结构、品质（13/10/5）、流派（5/7/7/5/4）、入池条件、44 将基底零变更、版本隔离 |
| **2. 纯 C# 领域 & 模拟** | `./UnityGame/Tests/Run-RogueliteDomainTests.ps1 -Simulate` | `csc.exe /langversion:5 /warnaserror+` 零警告通过；全部 28 张卡逐卡效果断言；防死卡过滤；同 Seed 100% 确定性；`TacticDraft` 停表期间 `ElapsedSeconds` 绝对冻结；防递归/乘区上限；免费重策与 `MockRewardProvider`（Granted/Cancelled/Unavailable）全路径；五关多流派自动模拟全胜 |
| **3. 既有全量回归** | `./UnityGame/Tests/Run-Tests.ps1`<br>`./UnityGame/Tests/Run-ReliefDomainTests.ps1`<br>`./UnityGame/Tests/Run-ExpansionDomainTests.ps1` | 原有 140 + 15 + 21 项测试全部绿灯，旧规则零破坏 |
| **4. Unity UI & 构建** | `./tools/Build-Game.ps1 -Target Roguelite`<br>`./tools/Build-Game.ps1 -Target WindowsRoguelite` | `UiRogueliteChecks.cs` 校验 `1920×1080` 与 `2400×1080` 弹卡排版、0.35s 防误触、免费重策、选卡续战、已选军策浮窗、结算摘要与截图留档（`docs/ui/runtime-roguelite-20261214/`）；Windows 独立包与跨模型审查通过 |
