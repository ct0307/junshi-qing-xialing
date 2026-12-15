# 军师请下令 — 子项目 0：武将池第一批扩容（25 → 44 名）设计规格书

- **日期**：2026-12-14
- **状态**：待用户最终审阅（审阅通过后进入 `writing-plans` 实施计划阶段）
- **所属长线总蓝图**：
  1. **子项目 0（本文档）**：第一批武将池扩容（25 → 44 名，四阵营各 11 人 + 19 套专属攻击特效 + Google Flow 动感厚涂立绘管线 + 音频族路由预埋）
  2. **子项目 0.5（独立专项）**：音频重塑专项（商业级新国风交响民乐双轨 BGM + 真实材质 Foley 拟音 + 军令/招牌武将短语音 + 动态侧链混音）
  3. **子项目 A**：局内轻肉鸽「波间军策三选一」（数据驱动 Modifier/Event 管线 + 28 张军策卡 + IAA `IRewardProvider` 接口）
  4. **子项目 B**：主菜单外循环骨架（JSON 版本化存档 + 名将录 + 军功簿 + 军略养成 + **第二批 +16 名名将补齐至 60 将全明星**）
  5. **子项目 C**：无尽演武模式 + 经典三国名将小羁绊 + 跨关自选军师计策 + 战前/Boss 轻量气泡台词

---

## 1. 目标与边界

### 1.1 核心目标
1. **填补现有 25 将的结构空白**：消除魏国「路线拦截」为 0、吴国「协同谋略」为 0 以及群雄人数偏少（5 人，禁 Boss 后难凑 4 人合击）的短板。
2. **满足三国爱好者的阵容厚重感**：纳入刘备、孙权、孙策、典韦、徐晃、于禁、夏侯惇等核心君主/名将，同时补齐高顺、陈宫、贾诩、鞠义、法正、魏延、陆抗、张郃、甘宁、周泰、颜良、公孙瓒等高人气硬核实力派，将四阵营严格拉平为 **各 11 人（总计 44 名）**。
3. **坚持“绝不换皮”的视听与机制标准**：19 名新武将各自拥有独立技能标识、1/2/3 阶质变成长、专属普攻与技能视觉签名（新增 3 套透明发光特效素材）以及精细武器音频族路由。
4. **严守历史产物隔离**：绝不覆盖 `database-relief.json`、`database-topology.json` 及 `UnityGame/Builds/Relief-20261202`。

### 1.2 非目标（显式排除）
- 不在本阶段实现局内“军策三选一”、局外“名将录/军功/军略树”、无尽模式、经典名将小羁绊（分别归属 A / B / C 阶段）。
- 不在本阶段重做全套 BGM 与真实 Foley 音源（归属紧随其后的子项目 0.5「音频重塑专项」；本阶段只预埋清晰的武器音频族与 `skill.<heroId>` 路由并平滑回退）。
- 不在第一批落地其余 16 名蓝图武将（夏侯渊、曹仁、乐进、邓艾 / 徐庶、黄月英、王平、马岱 / 黄盖、凌统、程普、张昭 / 文丑、田丰、皇甫嵩、祝融；留作 B 阶段名将录第二弹扩至 60 将）。

---

## 2. 44 名武将总体阵营与定位矩阵

| 阵营 | 原有数量 | 第一批新增 | 扩容后数量 | 定位覆盖（破阵 / 清场 / 拦截 / 谋略 / 补位） |
| --- | --- | --- | --- | --- |
| **蜀（shu）** | 8 | +3（刘备、魏延、法正） | **11** | 2 / 2 / 3 / 3 / 1 |
| **魏（wei）** | 6 | +5（典韦、徐晃、于禁、张郃、夏侯惇） | **11** | 2 / 2 / 2 / 3 / 2 |
| **吴（wu）** | 6 | +5（孙权、孙策、甘宁、周泰、陆抗） | **11** | 2 / 2 / 2 / 2 / 3 |
| **群（qun）** | 5 | +6（高顺、陈宫、贾诩、鞠义、颜良、公孙瓒） | **11** | 2 / 3 / 2 / 2 / 2 |
| **总计** | **25** | **+19** | **44** | **8 / 9 / 9 / 10 / 8（零空白）** |

---

## 3. 19 名新武将完整属性基准与三阶机制契约

> 所有数值对齐 `database-relief.json` 现有 25 将基线（单目标普攻 `Damage * BasicDamageScale`，技能 `Damage * SkillDamageScale * PrimarySkillDamageMultiplier`；`AttackInterval` 按 `CatalogValidator` 要求显式填为 `round(BasicAttackInterval * 2.0, 2)`，落在 `0.88 ~ 1.40` 区间）。所有新武将均须在配置中完整填写 `Title`、`Description`、`SelectionFeature`、`SelectionStrength`、`SelectionLimitation`、`SelectionUseCase`。

### 3.1 蜀（+3）

| Id / 名称 / 称号 | 定位 | 技能 Id | Cost / Range / Damage | BasicInt / BasicScl / SkillCd / SkillScl / Accent | 1 阶核心机制与 2/3 阶质变 |
| --- | --- | --- | --- | --- | --- |
| `liu_bei` / **刘备** / 昭烈仁君 | 协同谋略 | `benevolence` | 125 / 245 / 15 | 0.70 / 0.34 / 4.2 / 2.20 / `#5E9A74` | **1 阶**：仁德号令鼓舞射界内友军伤害 +15%（持续 3.5s），波末若城防未满则回复 1 点城防（每局全局上限 6）。<br>**2 阶**：号令范围 ×1.25，并额外增益场上最远 1 名蜀将。<br>**3 阶**：号令触发时令受鼓舞友军立即缩短 25% 当前剩余技能冷却。 |
| `wei_yan` / **魏延** / 镇汉狂骨 | 群体清场 | `frenzy` | 130 / 205 / 27 | 0.56 / 0.40 / 3.4 / 1.45 / `#B35847` | **1 阶**：狂骨大弧重斩（前方扇面），每次击退叠加 1 层狂骨（每层伤害 +5%，上限 6 层，脱战 5s 衰减 1 层）。<br>**2 阶**：狂骨上限增至 10 层，且每层附带 +3% 攻速。<br>**3 阶**：满层狂骨时技能进化为整圈回旋重斩并触发范围震荡溅射。 |
| `fa_zheng` / **法正** / 蜀汉奇谋 | 协同谋略 | `vendetta` | 115 / 255 / 17 | 0.68 / 0.32 / 3.5 / 1.90 / `#94637C` | **1 阶**：锁定射界内最具威胁目标（优先 Boss > 精锐 > 行进最远）施加 4.5s「必报印」，任意友军命中附加 22% 额外无视护甲真伤。<br>**2 阶**：同时标记 2 名敌军，友军命中必报目标获得 2s +15% 攻速。<br>**3 阶**：必报目标倒下时印记向附近最近强敌转移 1 次并引爆范围真伤。 |

### 3.2 魏（+5）

| Id / 名称 / 称号 | 定位 | 技能 Id | Cost / Range / Damage | BasicInt / BasicScl / SkillCd / SkillScl / Accent | 1 阶核心机制与 2/3 阶质变 |
| --- | --- | --- | --- | --- | --- |
| `dian_wei` / **典韦** / 古之恶来 | 路线拦截 | `berserk_axe` | 130 / 180 / 28 | 0.50 / 0.42 / 3.2 / 1.40 / `#6F655D` | **1 阶**：近身双戟怒斩拦路，射界内每多 1 名敌军攻速 +6%（上限 +48%），技能造成近身震荡并附 0.5s 短定身（Boss ≤0.25s）。<br>**2 阶**：每次释放技能向前方直线掷出双戟穿透敌群并短停顿。<br>**3 阶**：射界内敌军 ≥4 时进入恶来狂战，普攻附带小范围横扫溅射。 |
| `xu_huang` / **徐晃** / 亚夫大斧 | 定点破阵 | `armor_break` | 125 / 195 / 31 | 0.62 / 0.42 / 3.3 / 1.85 / `#7E8E99` | **1 阶**：巨斧重劈无视 60% 护甲，对持盾甲兵与重甲精锐额外 +45% 伤害。<br>**2 阶**：命中后施加 4s「碎甲」（降低目标 50% 护甲，全队共享）。<br>**3 阶**：巨斧击退或破盾后顺势向前方挥出二次宽幅破甲重劈。 |
| `yu_jin` / **于禁** / 毅重严阵 | 路线拦截 | `discipline` | 115 / 235 / 20 | 0.62 / 0.35 / 3.8 / 1.50 / `#4B6E8A` | **1 阶**：在目标道路段布设持续 4s 的「严阵区」（半径 95），区内敌军减速 42% 并持续受压制伤害。<br>**2 阶**：严阵区延长至 5.5s，并驱散/压制区内轻骑的疾驰加速。<br>**3 阶**：场上最多同时维持 2 处严阵区，区内敌军额外承受 18% 易伤。 |
| `zhang_he` / **张郃** / 巧变良将 | 灵活补位 | `adapt_net` | 120 / 260 / 22 | 0.52 / 0.38 / 3.0 / 1.65 / `#5C889C` | **1 阶**：智能切态——射界内 ≤2 敌时发出高伤穿刺重箭；≥3 敌时切 3 支扇形巧变齐射并附 1.5s 减速 25%。<br>**2 阶**：齐射箭数增至 5 支；单敌穿刺无视 40% 护甲。<br>**3 阶**：每次发生单/群形态切换时立即追加一轮零冷却齐射（每 2s 至多 1 次）。 |
| `xiahou_dun` / **夏侯惇** / 拔矢刚烈 | 群体清场 | `wrath_cleave` | 125 / 200 / 26 | 0.58 / 0.38 / 3.6 / 1.60 / `#8B5952` | **1 阶**：刚烈重枪宽扇面横扫，对冲锋轻骑额外 +35% 伤害并附 0.45s 震慑。<br>**2 阶**：扇面角度扩大，每命中 1 名敌军缩短下次刚烈怒斩冷却 0.2s（单次上限 1.2s）。<br>**3 阶**：横扫末端沿目标方向迸发一道 220 长度烈焰枪气波。 |

### 3.3 吴（+5）

| Id / 名称 / 称号 | 定位 | 技能 Id | Cost / Range / Damage | BasicInt / BasicScl / SkillCd / SkillScl / Accent | 1 阶核心机制与 2/3 阶质变 |
| --- | --- | --- | --- | --- | --- |
| `sun_quan` / **孙权** / 江东碧眼 | 协同谋略 | `balance_aura` | 130 / 250 / 16 | 0.68 / 0.32 / 4.0 / 2.00 / `#3F877A` | **1 阶**：常驻制衡光环令射界内友军技能冷却加速 18%，主动技能发动江东齐射压制 2 名敌军。<br>**2 阶**：冷却加速升至 28%，并令光环内友军伤害 +12%。<br>**3 阶**：每次主动齐射额外充能 4 点军师军令，并随机令 1 名光环内友军立即减少 50% 剩余技能冷却。 |
| `sun_ce` / **孙策** / 江东小霸王 | 定点破阵 | `conqueror` | 135 / 195 / 29 | 0.48 / 0.40 / 3.2 / 1.75 / `#C2654A` | **1 阶**：霸王三连枪瞬发聚焦单目标，第 3 击无视 35% 护甲并附 0.5s 定身（Boss ≤0.25s）。<br>**2 阶**：连击中途击退目标时自动转向射界内下一名敌军打完剩余枪段。<br>**3 阶**：第 3 击触发半径 115 的霸王震地波，重创周围敌群。 |
| `gan_ning` / **甘宁** / 锦帆百骑 | 灵活补位 | `raid_reset` | 115 / 220 / 24 | 0.46 / 0.38 / 3.0 / 1.80 / `#C98A42` | **1 阶**：百骑高速突斩目标及附近 1 敌；凡由技能或普攻击退敌军，立即返还 40% 当前剩余技能冷却。<br>**2 阶**：冷却返还升至 65%，且击退后 3s 内普攻伤害 +30%。<br>**3 阶**：每累计击退 3 名敌军自动触发「锦帆旋风」大范围 360° 多段斩击。 |
| `zhou_tai` / **周泰** / 十二创不屈 | 路线拦截 | `bulwark` | 115 / 185 / 24 | 0.54 / 0.38 / 3.4 / 1.55 / `#6A7866` | **1 阶**：贴路重刀震荡拦截，对近身敌群造成伤害并小幅击退普通兵（Boss 仅停顿），射界内每有 1 敌伤害 +4%（上限 +40%）。<br>**2 阶**：每次拦截附带 2s 减速 30%，若当前城防 < 20，自身伤害额外 +25%。<br>**3 阶**：每释放 2 次技能触发「不屈回斩」，全周双段重刀清扫近身敌潮。 |
| `lu_kang` / **陆抗** / 西陵柱石 | 协同谋略 | `bastion` | 120 / 260 / 18 | 0.65 / 0.34 / 3.6 / 1.85 / `#5E8C88` | **1 阶**：链接最近 2 名友军构筑乐乡防线，双方射程 +12%，技能协同补射目标区。<br>**2 阶**：链接增至 3 名友军，对燃烧/减速/毒瘴目标协同追伤 +25%。<br>**3 阶**：防线内友军释放技能时（冷却 2.5s），陆抗同步向目标落点倾泻一轮 3 目标压制箭雨。 |

### 3.4 群（+6）

| Id / 名称 / 称号 | 定位 | 技能 Id | Cost / Range / Damage | BasicInt / BasicScl / SkillCd / SkillScl / Accent | 1 阶核心机制与 2/3 阶质变 |
| --- | --- | --- | --- | --- | --- |
| `gao_shun` / **高顺** / 陷阵统领 | 路线拦截 | `phalanx` | 130 / 205 / 24 | 0.58 / 0.36 / 4.2 / 1.55 / `#525B6B` | **1 阶**：在最近道路处竖起持续 2.5s 的「陷阵盾墙」（路宽阻停区），强行阻停普通步兵与冲锋轻骑（Boss 降速 55% 不硬停）并造成反震重伤。<br>**2 阶**：盾墙持续 3.5s，阻停期间敌军护甲降低 40%。<br>**3 阶**：盾墙结束瞬间发动「陷阵反冲」冲击波，重创并击退墙前全部普通兵。 |
| `chen_gong` / **陈宫** / 智迟谋主 | 协同谋略 | `cooldown_tactic` | 115 / 250 / 16 | 0.68 / 0.32 / 3.8 / 1.90 / `#7D6994` | **1 阶**：锁定附近 2 名主力友军施加 4s「妙算」（技能冷却加快 25%、普攻附带谋略追伤）。<br>**2 阶**：妙算同时覆盖 3 名友军，追伤可溅射附近 1 敌。<br>**3 阶**：受妙算友军触发专属技能时（单将 2s 间隔），陈宫对其目标劈下一道无视护甲的奇谋雷击。 |
| `jia_xu` / **贾诩** / 乱武毒士 | 群体清场 | `poison_mist` | 125 / 260 / 19 | 0.66 / 0.30 / 3.6 / 1.60 / `#4F8A68` | **1 阶**：在敌群密集处施放持续 4s 的「乱武毒瘴」（半径 105），持续蚀血（基础 DPS + 目标 1.8%/s 最大生命，Boss 上限封顶）并降甲 35%。<br>**2 阶**：毒瘴半径 +30%；中毒敌军倒下时向周围 90 内至多 3 名未中毒敌军传染 2.5s 残毒。<br>**3 阶**：残毒可传染 2 代（单次预算上限 10 人），并使毒区内敌方军医治疗效果降低 70%。 |
| `ju_yi` / **鞠义** / 先登死士 | 定点破阵 | `anti_armor` | 120 / 295 / 28 | 0.60 / 0.40 / 3.3 / 1.95 / `#9A855C` | **1 阶**：先登重弩无视 75% 护甲，对轻骑与重甲精锐额外 +55% 破阵伤害。<br>**2 阶**：重弩穿透命中后方 1 名直线敌军，且对 Boss 额外 +25% 破甲伤害。<br>**3 阶**：每轮连射 3 支破甲重矢（间隔 0.12s），优先集火强敌与高速骑兵。 |
| `yan_liang` / **颜良** / 河北庭柱 | 群体清场 | `shockwave` | 130 / 215 / 30 | 0.62 / 0.40 / 3.8 / 1.65 / `#B3644B` | **1 阶**：蓄力 0.4s 沿道路方向劈出 260 长度、半宽 58 的金红裂地冲击波，成片清扫杂兵并重创中排。<br>**2 阶**：冲击波长度增至 340、半宽 76，对持盾甲兵额外 +35% 破盾伤害。<br>**3 阶**：劈出交叉双道裂地波（每敌单次最多受 1 次主伤 + 40% 副波伤）。 |
| `gongsun_zan` / **公孙瓒** / 白马将军 | 灵活补位 | `white_horse` | 110 / 285 / 20 | 0.44 / 0.36 / 2.8 / 1.60 / `#A8B6BE` | **1 阶**：超宽射界高频机动骑射，优先锁定高速轻骑与已突进后半段的漏网敌兵。<br>**2 阶**：每轮齐发 2 支追踪箭分射不同目标，射程 +12%。<br>**3 阶**：每隔 2 轮技能触发「白马齐射」，对射界内至多 6 名敌军同时倾泻银矢。 |

---

## 4. 纯 C# 领域层与表现层架构设计

### 4.1 领域层新增与修改清单（隔离原则）
为了保持原有 25 将逻辑零改动、避免 `CombatSystem.cs`（656 行）与 `HeroGrowth.cs`（160 行）失控，按单一职责拆分：

| 文件 | 操作 | 职责边界 |
| --- | --- | --- |
| `Domain/HeroGrowthExpanded.cs` | **新增** | 负责 19 个新技能的三阶 `HeroGrowthProfile` 解析、`GetExpandedDescription`、`GetExpandedUpgradeSummary`；扩展 `HeroGrowthProfile` 必要字段（如 `IgnoreArmorRatio`、`CooldownSpeedBonus`、`BarrierDuration`、`PoisonRadius`、`MaxFrenzyStacks`）。 |
| `Domain/HeroGrowth.cs` | 微调 | 在 `Resolve` / `GetDescription` / `GetUpgradeSummary` 中，命中新技能时委托给 `HeroGrowthExpanded`。 |
| `Domain/ExpandedSkills.cs` | **新增** | `BattleSession` partial 类。实现 5 个通用战场原语（`PoisonArea`、`BarricadeZone`、`GetHeroCooldownScale`、`VendettaUntil/ArmorBreakUntil`、`FrenzyStacks`）及 19 个新技能执行与每步更新 `AdvanceExpandedEffects(float delta)`；对外统一发 `BattleEvent`（含新事件类型 `poison`、`barricade`、`aura`、`shockwave`、`vendetta`）。 |
| `Domain/RuntimeTypes.cs` | 扩展字段 | `HeroUnit` 增加 `FrenzyStacks`, `LastCombatAt`, `RaidKillCounter`, `RaidBuffUntil`, `BulwarkCastCount`, `WhiteHorseCycle`, `LastAdaptMulti`, `AdaptSwitchReadyAt`, `BastionAssistReadyAt`, `TacticStrikeReadyAt`, `BenevolenceUntil`, `HasteBuffUntil`, `CooldownBuffUntil`, `CooldownBuffBonus`, `TacticBonusDamage`；`EnemyUnit` 增加 `PoisonUntil`, `PoisonDamage`, `PoisonPercentDps`, `PoisonOwner`, `PoisonBudget`, `PoisonGeneration`, `ArmorBreakUntil`, `ArmorBreakRatio`, `VendettaUntil`, `VendettaOwner`, `VendettaTransferred`, `BarricadeBlockedUntil`。 |
| `Domain/CombatSystem.cs` | 轻量挂钩 | ① `Damage()` 中结算 `ArmorBreakRatio`、`IgnoreArmorRatio` 与 `VendettaUntil` 额外真伤；② 敌方军医治疗中检查毒瘴 3 阶减疗系数；③ 技能冷却推进乘以 `GetHeroCooldownScale(hero)`；④ `AdvanceCombat` 开头调用 `AdvanceExpandedEffects(delta)`；⑤ 未命中旧 25 技能时委托 `TryCastExpandedSkill(...)`。 |
| `Domain/CatalogValidator.cs` | 扩展白名单 | `HeroSkills` 加入 19 个新技能 ID；校验新武将四项选将情报与正数属性。 |

### 4.2 表现层与特效/音频架构
1. **新增 3 套透明发光特效素材**（存入 `UnityGame/Assets/Resources/Game/EffectsRelief/`）：
   - `vfx_poison_mist.png`（幽碧旋转毒云，用于贾诩毒瘴区与毒杀传染）
   - `vfx_shield_wall.png`（玄铁金纹陷阵盾墙光栅，用于高顺陷阵盾墙与于禁严阵防线）
   - `vfx_shockwave_gold.png`（金红裂地冲击波，用于颜良双道裂地波、孙策震地波、徐晃破盾重劈）
2. **新增 `Presentation/BattleEffectsExpanded.cs`（`BattleEffects` partial）**：
   - 在 `BasicAttackCue` 和 `AttackCue` 中为 19 个新技能实现独立视觉分派（普攻弹道色系、持续毒云/盾墙/防线区域、友军光环连线、必报锁定印、双轨裂地波、白马银矢齐射），避免撑爆原有 `BattleEffects.cs`。
3. **音频路由预埋（[GameAudio.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/GameAudio.cs)）**：
   - 预埋 6 个新武器音频族：`heavy_axe`、`twin_blade`、`heavy_crossbow`、`poison`、`phalanx`、`command`，以及 6 位招牌新将（`gao_shun`, `jia_xu`, `dian_wei`, `sun_ce`, `ju_yi`, `liu_bei` / `sun_quan`）的 `skill.<heroId>` 优先查询逻辑；当前音库尚未包含新 Cue 时自动平滑回退至现有近战/弓箭/控制/谋略/辅助音，待子项目 0.5「音频重塑专项」落库后零改动生效。
4. **选将与主菜单自适应（[MenuViews.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/MenuViews.cs)）**：
   - 主菜单徽章「廿五名将」改为动态展示（44 名时显示「四十四名将」或 `database.Heroes.Count + "名将"`）；
   - 选将页已有顶部「全部 / 魏 / 蜀 / 吴 / 群」筛选条 + `ScrollRect` 滑动网格，支持 44 名武将平滑滑动浏览（每阵营筛选后恰好 11 人，2 行展示完毕，零拥挤）。

---

## 5. 数据生成、版本隔离与 Google Flow 美术管线

### 5.1 独立配置生成与版本隔离
- **新增 `tools/build_expansion_content.py`**：
  - 读取现有 `UnityGame/Assets/Resources/Game/database-relief.json` 作为只读基底（绝不回写旧文件）；
  - 无损追加 19 名新武将完整定义（中文字段、属性、技能、Accent、SpriteId `Game/Characters/<id>`）；
  - 将五关 `CombatRuleVersion` 升级为 `expansion-44-20261214-v1`（自动隔离普通与竞速历史成绩）；
  - 输出至 `UnityGame/Assets/Resources/Game/database-expansion.json`；
  - 支持 `--verify-only` 模式做严格只读校验（44 将总数、4 阵营各 11 人、旧 25 将字段零变化、五关配置完整）。
- **运行时加载（[YanyiGame.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/YanyiGame.cs)）**：
  - 按 `Game/database-expansion` → `Game/database-relief` → `Game/database-topology` 顺序加载。

### 5.2 Google Flow 立绘与头像自动化管线
- **统一美术风格提示词母版（供浏览器 Google Flow 批量生成）**：
  > `Chinese ink and heavy impasto game character illustration, Three Kingdoms general <Name & Weapon & Dynamic Action Pose>, vibrant cel-shaded painterly armor in <Faction Palette>, dramatic battle stance, full body floating silhouette, NO wooden base, NO pedestal, NO text, clean solid pure white background #FFFFFF, crisp edges, high detail mobile strategy game art`
- **目录与自动化脚本**：
  - 原始出图保存至 `tools/expansion_art_raw/<hero_id>.png`；
  - 新增 `tools/process_expansion_portraits.py`：
    1. 智能连通域 + 边缘羽化去背，输出透明 PNG 立绘至 `UnityGame/Assets/Resources/Game/CharactersRelief/<hero_id>.png`（统一对齐现有 25 将画布比例与脚底基线）；
    2. 基于非透明主体包围盒上部自动聚焦头肩区域，等比裁切并导出至 `UnityGame/Assets/Resources/Game/PortraitsRefined/<hero_id>.png`；
    3. 附带 `--check-assets` 模式，检查 19 名新将的立绘、头像与 3 套新特效贴图是否全部就位且含有效 Alpha 通道。
- **工程与美术并行解耦**：在所有 19 张 Google Flow 立绘全部精修定稿前，自动化脚本可检查资产缺口；一旦原图落盘，一条命令即可全量转换导入 Unity。

---

## 6. 测试与验收标准

| 层次 | 验收命令 / 产物 | 通过标准 |
| --- | --- | --- |
| **1. 数据与目录校验** | `python tools/build_expansion_content.py --verify-only` | 44 名武将、四阵营各 11 人、19 新将四项选将情报齐全、`CatalogValidator` 0 错误、旧 `database-relief.json` 哈希未变 |
| **2. 19 新技能纯 C# 单测** | `./UnityGame/Tests/Run-ExpansionDomainTests.ps1` | 全部 19 个新技能 × 1/2/3 阶质变行为断言全绿（毒瘴传染减疗、陷阵盾墙停骑兵、严阵驱散加速、碎甲共享、必报印转移、制衡/妙算减冷却、百骑击杀返冷却、狂骨满层整圈等边界全覆盖） |
| **3. 四大纯阵营实战模拟** | `./UnityGame/Tests/Run-ExpansionDomainTests.ps1 -Simulate` | 纯魏 / 纯蜀 / 纯吴 / 纯群 4 套满编队（均含大量新武将）跑通五关 1× 与 2× 模拟，无 NaN/越界异常，1× 全胜，数值强度落在原 25 将合理区间内（不出现单将秒杀 Boss 或零伤害废卡） |
| **4. 既有回归零破坏** | `./UnityGame/Tests/Run-Tests.ps1` 与 `./UnityGame/Tests/Run-ReliefDomainTests.ps1` | 100% 全绿，原 25 将与 Relief 指标无任何退化 |
| **5. 独立构建与 UI 截图** | `./tools/Build-Game.ps1 -Target Expansion`（及 `WindowsExpansion` / `AndroidExpansion`） | 独立产物落盘不覆盖 `Relief-20261202`；选将页 4 阵营筛选/滚动、19 新将立绘头像清晰无白边、局内 19 将专属特效触发截图人工复核通过 |
