# 无尽演武 V2　Gemini Helium 详细实施计划与高连续执行任务书

> **For agentic workers:** 本文档既符合分步 TDD 实施计划标准，又适配《军师请下令》本地工程的 Helium 高连续开发与 Codex 独立复核流程。步骤使用复选框（`- [ ]`）跟踪；严禁跨过失败测试直接声明通过，严禁在本会话内调用 Codex 或其他外部代理。

**Goal:** 在规则号 `DraftRules = 8` 隔离边界内，落地《军师请下令》无尽演武 V2（三段式成长 + 方案 B+ 单货币四档品质抽卡 + 全员前线可达与 15 将 90 个全可视化立招 + A+C 宽路慢速出兵与数值护栏 + 四级视觉进化/32 槽分级飘字/全员 15 将喊招配音 + 彻底去暂停改造），并交付可复现测试证据与独立双端构建包。

**Architecture:** 沿用现有纯 C# 5 领域层（`Domain/`）与 uGUI 表现层（`Presentation/`）单向事件流解耦架构。规则 8 全部新增状态、经济、波次与技能结算放在独立的 `EndlessV2Defs.cs`、`EndlessV2Economy.cs`、`BattleSession.EndlessV2.cs` 中，表现层拆分为 `EndlessStage.V2Hud.cs` 与 `EndlessStage.V2Feel.cs`；原规则 `1～7`（含规则 6 RC2/RC3 与规则 7 Rev1/Rev2）代码路径、旧档回放与测试套件 100% 保持原样。

**Tech Stack:** Unity 6.3 LTS (`6000.3.28f1`), C# 5 (`.NET Framework 4.x csc.exe /langversion:5 /warnaserror+`), uGUI, Windows PowerShell 5.1, Python 3 + Pillow (内容校验).

---

## 复制给 Helium 的启动指令

按需要二选一复制给 Helium：

**选项 3.7（当前执行 · Phase 3.7 `v2.0-rc5` 翻倍拉长五峰兵海波次 + 4.3 倍单体/群攻单发代差与破将锁头真伤 + 根治小怪遮挡武将模型 + 修复结算面板专属贡献全 0）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 3.7（Task 3.12 ～ Task 3.15，`v2.0-rc5`）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 3.7 全部细则，保留现有全部工作区改动。按 TDD 顺序完成：① Task 3.12：推进至规则 8 修订 7（`V2CombatRevisionRc5 = 7`, `"v2.0-rc5"`，完整保留 `rev=1..6` 与规则 1～7 兼容），重构波次为**五轮双排长纵深波峰**（`Delay = 0.0/0.14`、`3.2/3.34`、`6.4/6.54`、`9.6/9.74`、`12.8/12.94`，单队 `Interval = 0.20s～0.25s`，总人数 `56→100→140→168→176`），将单波真实出兵时长翻倍拉长至 **`14.3s～16.5s`**（Boss 于 `6.0s` 率中军压阵）；步兵基准同步微调为 `175f`（匹配群攻单跳下调，第 1 波 `228`、第 30 波 `17,763`）并配置 `eliteMul = 3.1×→3.8×`、`bossMul = 7.2×→8.2×→8.8×→10.8×`（30 波吕布 ~15.6 万，纯群攻吃力、带破将爽斩）；清波军饷封顶 `115`（`28 + round(w * 3.0)`），Boss 赏金升至 `140 + 5 * w`（30 波 290 金）；② Task 3.13：**按市面主流塔防标准彻底拉大单体 vs 范围单发伤害代差（`4.3 倍` 常规 / `7～8 倍` 对 Boss）**——`rev >= 7` 引入定位基础单发威力倍率 `RoleBasePowerMul`（**单体破将强 6 将 `2.80×`**、**全能双修 4 将初始 `1.25×` / 乙路觉醒 `2.35×`**、**范围清兵强 5 将 `0.65×`**）；同时所有破将强及乙路双修将在 `CastEndlessV2` 自动启用**优先锁头 Boss/精锐**（`preferElite = true`），并对 Boss/精锐再享 **独立乘区 `×1.55` + `35%` 破甲穿透 + 命中附加 `1.5%` 最大生命破甲碎伤**（单敌 `1.2s` 冷却，可与红卡「屠龙破军」叠加）；同步更新招募与觉醒说明文案；跑主批 `1～60` + 留出批 `101～160` 模拟验证 `SmartReroll` 30 波通过率 `>= 65%`、`NoRefresh` 30 波通过率 `>= 25%`、10～30 波推进深度 `28%～60%`；③ Task 3.14：**根治“小怪行进遮挡武将模型”与“结算面板专属贡献全 0”两大视觉 Bug**——在 `army` 下拆分子容器 `troopLayer`（底层，承载所有敌兵 `s.Root`）与 `heroLayer`（上层，承载 5 席武将脚影、2.5D 椭圆光环与立绘），彻底杜绝后刷小兵 `SetAsLastSibling()` 踩在武将头上挡住模型（Boss 头顶血条仍在最顶 `stable` 不受影响）；并在 `BattleSession.EndlessV2.cs` 统计 `EndlessBossDamage[15]` 与 `EndlessV2Crits[15]`，升级 `DrawBattleReport`（`EndlessStage.InkUI.cs`）在 V2 下「专属贡献」列显示 `破将 X · 暴击 Y`（彻底消灭 `命中 0`）；④ Task 3.15：跑通全量领域测试、旧档回归、三尺寸 `EndlessV2` UI 检查（新增断言 `heroLayer` SiblingIndex 严格高于 `troopLayer`、截图目视核验战斗中武将模型绝不被小兵遮挡 & 城破结算页专属贡献列有真实非零数据）并打出独立目录的 Phase 3.7 (`v2.0-rc5`) Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。

**选项 3.6（Phase 3.6 已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 3.6（Task 3.8 ～ Task 3.11，`v2.0-rc4`）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 3.6 全部细则，保留现有全部工作区改动。按 TDD 顺序完成：① Task 3.8：推进至规则 8 修订 6（`V2CombatRevisionRc4 = 6`, `"v2.0-rc4"`，完整保留 `rev=1..5` 与规则 1～7 兼容），实施**方案 A 平缓微升概率**（1 阶 `58/30/10.0/2.0%` → 5 阶 `46/34/16.0/4.0%`、双保底回调 `6/18` 抽）并落地**绝世红卡全队武将轮转机制**（`V2MythicCycleMask` 确定性位掩码，保证在场武将轮流获得红卡，同时不破坏聚焦主将保底 0 号槽；同步接入断点严校验）；② Task 3.9：彻底打破“全员 AOE + 减速聚怪一锅端”——将 6 名 `【破将强】`（黄忠/张辽/典韦/孙策/司马懿/孙尚香）在 `rev >= 6` 下严格收敛为**精准单点 / 极少目标（普攻 1～2 敌、立招/大招严格限 2～5 敌且单点倍率微增）**，柔化常规减速（时长 `<=1.1s`、系数 `>=0.70f`、郭嘉冰冻内置 3s 同敌免疫防堵死出怪口）；扩军至 `48→88→124→148→156` 人三轮双排波峰，小怪基准血量提至 `210` 且四段加速（`1～6 ×1.170`、`7～18 ×1.176`、`19～30 ×1.152`、`31+ ×1.178`），**同时等比回调 `bossMul` 至 `5.8×→6.7×→8.2×` 精准保持第 30 波吕布 ~14～15 万血甜点**；下调小怪军功（确定性计数器步/弓每 3 杀 1 金、盾/骑每 2 杀 1 金、精锐 5 金），**大幅提升击杀 Boss 赏金至 `120 + 4 * w`**（30 波 240 金）；跑主批 `1～60` + 留出批 `101～160` 模拟验证 10～30 波小怪推进深度真正拉出 `28%～60%`、30 波 `SmartReroll` 通过率 `>= 55%`、普通兵/骑/盾末击占 `40%～65%`；③ Task 3.10：特效瘦身降透压底层——普攻气劲缩至 `78～96px`（`alpha=0.84`）、落点单层爆花 `72～92px`（`alpha=0.76`）、觉醒大招 `Signature[h,2]` 缩至 `145～185px`（`VisualEffectScale` 上限从 `1.35×` 压至 `1.18×`、`alpha=0.74`），扩散震环移至地面层 `field` 敌兵脚底，彻底不再遮盖小兵与 Boss；并彻底修复 `ShowInspect`（`UnityGame/Assets/Scripts/Presentation/EndlessStage.Readouts.cs`）在 V2 下误显 `0阶 / 尚未研习武技` 及截断增幅的 Bug，重写 `ShowV2Inspect` 全息浮层（长按战场武将或底栏将印零暂停完整展示：定位/V2 总阶数/觉醒白话效果 + 攻/速/实时出手间隔/暴击/暴伤/范围/冷却/破将/破甲/全队光环全属性面板 + 逐行已学立招/绝世/专属技能清单），并顺手修好暂歇/战绩面板的 V2 阶数与武技列；④ Task 3.11：跑通全套领域测试、旧档回归、三尺寸 `EndlessV2` UI 检查（新增截取并 `read_file` 目视核验「长按武将全息浮层图」+「瘦身后觉醒大招不遮敌兵图」+「研习新平缓概率条图」）并打出独立目录的 Phase 3.6 (`v2.0-rc4`) Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。

**选项 3.5（Phase 3.5 已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 3.5（Task 3.4 ～ Task 3.7，`v2.0-rc3`）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 3.5 全部细则，保留现有全部工作区改动。按 TDD 顺序完成：① Task 3.4：推进至规则 8 修订 5（`V2CombatRevisionRc3 = 5`, `"v2.0-rc3"`，完整保留 `rev=1..4` 与规则 1～7 兼容），扩容单波兵海人数至 `36→68→96→116→124` 并改为双排短间隔紧阵刷怪（`0.15s～0.20s`），采用四段平滑防悬崖曲线（`1～6 波 ×1.155`、`7～18 波 ×1.168`、`19～30 波 ×1.142`、`31+ 波 ×1.170`；Boss 倍率 `9.5×→12.5×→15.0×`）将 30 波吕布从 33 万回调至 ~13.4 万，回调研习五档价至 `100/140/190/240/280`、清波军饷封顶 `105`、兵海普通/盾/骑单杀统一 `1` 军功，并在战斗里补齐 `MythicRouteApex` 甲路每 2 击放大招/乙路大招必暴的实际生效；跑主批 `1～60` + 留出批 `101～160` 审计验证 `SmartReroll` 第 30 波通过率 `>= 60%`、中位城破 `34～43` 波、10～30 波中位推进深度 `28%～60%`；② Task 3.5：彻底废除纯黑直角框喊招条，改用 `HeroAuraGlow`/`HudHazeBottom` 羽化无边框水墨气韵底带 + 端正书法描边大字；全量切片并接入仓库现成 `Game/Endless/Vfx/Signature.png`（15 将 × 3 格透明底手绘特效：第 0 格兵刃飞行 `0.22～0.28s`、第 1 格落点爆花、第 2 格 `240～340px` 巨幅青龙/白龙/火船/猛虎/八卦/火凤等大招意象 + 3px 轻震屏）；武将脚底升格环换为压扁 2.5D 椭圆 `HeroAuraGlow + NodeGlowRing`（撤掉尖刺火环）；收紧普通伤害白字至 `21px` 微透明并扇形散开防挡特效；③ Task 3.6：全量重写并精修研习卡（叠加 `FrameDark9Slice` 雕花框 + `EndlessSkillArt` 暗纹意象、三段式富文本亮色数字说明、高品立招独立胶囊加成条、清零“扩频”等缩写）、V2 专属 15 将 30 路白话觉醒二选一说明（彻底取代旧 V1 火签/薪火/三破六破黑话，显式标注双修乙路转职【破将强】）、15 将 V2 招募提示与定位效果说明（修掉典韦/夏侯惇/甘宁过时站位提示）及长按武将浮层全息战力明细；④ Task 3.7：跑通全套领域测试、旧档回归、三尺寸 `EndlessV2` UI 检查（重点对 3 张关键图 `01-opening` / `02-upgrade-panel` / `03-battle` 做 `read_file` 逐帧目视审查确认零黑框、可见 `Signature` 大招、卡面富文本无溢出）并打出独立目录的 Phase 3.5 (`v2.0-rc3`) Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。

**选项 3（Phase 3 已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 3（含 Task 3.0 `v2.0-rc2` 校准 + Task 3.1 ～ Task 3.3）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 3 全部细则，保留现有全部工作区改动（包含 `UnityGame/Assets/Resources/Game/Endless/V2Base/` 下已就位的全部 15 将新立绘）。按 TDD 顺序完成：① Task 3.0：推进至规则 8 修订 4（`V2CombatRevisionRc2 = 4`, `"v2.0-rc2"`，完整保留 `rev=1/2/3` 及规则 1～7 兼容），将 1～3 阶未觉醒立招全面纳入四档品质（普/稀/珍/绝）与统一双保底（普通+0%、稀有攻+12%、珍贵攻+24%+速+12%、绝世攻+38%+速+18%+暴+10%），大幅收紧 1～5 阶金/红概率（5 阶珍贵 16% / 绝世 4%）、拉长保底至 7/24 抽并强制单轮至多 1 红/2 金，将敌军血量曲线改为三段陡峭加速（1～6 波 ×1.145、7～18 波 ×1.195、19+ 波 ×1.215）且清波军饷收紧至封顶 75、研习五档价微提至 100/160/240/330/420，跑主批 `1～60` + 留出批 `101～160` 模拟验证第 10～30 波敌军中位推进深度落在 `25%～65%`；② Task 3.1：落地毛笔书法喊招条（每将 7s 冷却、同屏上限 2、优先级门控）+ 四级脚底光环升格（青→紫→金→赤金）与随阶梯放大特效尺度；③ Task 3.2：补全/注册全员 15 将配音条目至 `catalog.json`（无 TTS 权限时按诚实降级规则保留安全兵器重音回退并如实标记）；④ Task 3.3：`AudioVoicePool` / `GameAudio` 接入 `±6%` 音高微随机、暴击低频重音、抽卡出金/出红清脆开箱爆音与语音单通道优先级门控。全部跑通领域测试、旧档回归、`AudioRegressions`、三尺寸 `EndlessV2` UI 检查（含截图 `read_file` 目视确认 15 将新立绘与毛笔喊招条/四级环色/四档立招卡面）并打出独立目录的 Phase 3 (`v2.0-rc2`) Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。

**选项 2（Phase 2 已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 2（Task 2.0 ～ Task 2.5）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 2 全部细则，保留现有全部工作区改动。按 TDD 顺序完成：① Task 2.0：推进至规则 8 修订 3（`V2CombatRevisionRc1 = 3`, `"v2.0-rc1"`，保留 `rev=1`/`rev=2` 与规则 1～7 完整兼容并正式放开全 15 将 5 席池），实施小怪加量提血（`24→65` 人、步兵基准 `132` 血）、Boss 倍率回调至 `10×～15×` / 精锐 `3.6×～4.4×`、15 将定位标签（`【破将强】` 天生对 Boss/精锐 `+35%` 与 `15%` 破甲 / `【清兵强】` / `【全能双修】` 乙路转破将）、补齐四档对 Boss 增伤/破甲/3% 最大生命真伤红卡、接入 `Game/Endless/V2Base/<id>` 优先未觉醒立绘加载槽位（并顺手清理 `CharactersRelief/lu_xun.png` 四周黑绿脏边）；② Task 2.1 ～ 2.3：补齐其余 12 将的 0 阶稳重普攻、72 个全可视化立招（全部走 `EffectsRelief` 精品特效管线 + 稳守帅位隔空兵刃气劲，绝不本体乱飞）、典韦/张飞/夏侯惇前线化改造及 30 路觉醒专属金/红词条；③ Task 2.4：8 组双将联动接入规则 8 与场内双色光束演出；④ Task 2.5：跑主批 `1～60` + 留出批 `101～160` 多策略百局模拟并校准达标。最后跑通全量测试、三尺寸 UI 检查（含截图 `read_file` 目视复核）并打出独立目录的 Phase 2 Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。

**选项 1.5（已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 1.5（Task 1.8 ～ Task 1.11）**。先读 `AGENTS.md`、更新后的 `docs/engineering/endless-v2-design.md` 及本文件 Phase 1.5 全部细则，保留现有全部工作区改动。按 TDD 顺序完成：① 规则 8 未觉醒立绘全面切换至 `Game/CharactersRelief/`（全 15 将适用）；② 彻底取消近战本体瞬移乱飞，改为「本体稳守帅位蓄势挥劈 + 隔空兵刃气劲连线前排 + 飘字武将色系归属与将印微闪」；③ 升至规则 8 修订 2（`V2CombatRevisionP15 = 2`, `"v2.0-p1.5"`，保留 `rev=1` 兼容）实施全期保难度数值与经济大校准并跑 60 局模拟校验；④ 全面接入仓库现成 `Game/EffectsRelief/` 精修精灵/序列帧图集与周瑜地面跳动火场、柔边渐变光柱。自行跑通全部领域测试、旧档兼容回归、三尺寸 UI 检查（含截图目视自查）并打出独立目录的 Phase 1.5 Windows 试玩包。不要中途停下询问，不要调用 Codex 或执行 git commit/reset。全部达标后向我汇报模拟数据、关键截图路径与新试玩包路径。

**选项一（Phase 1 初版已完成）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 的 **Phase 1（Task 1.1 ～ Task 1.7）**。先读 `AGENTS.md` 与 `docs/engineering/endless-v2-design.md`，检查工作区并保留全部现有未提交改动。按 TDD 顺序完成规则 8 隔离、方案 B+ 抽卡经济、A+C 出兵、去暂停改造以及关羽/黄忠/周瑜三将垂直切片（`v2.0-p1` 试玩切片默认将候选池锁定为关羽/黄忠/周瑜三将，避免试玩招出未改造的半成品武将；Phase 2 `v2.0-rc1` 再放开全 15 将 5 席），自行跑通领域测试、旧档兼容回归、三尺寸 UI 检查并打出独立目录的 Phase 1 Windows 试玩包。不要在步骤中途停下询问，不要调用 Codex 或做 git commit/reset。Phase 1 全部达标后把试玩包路径与验证结果汇总给我，等我试玩确认后再继续 Phase 2～4。

**选项二（高连续全自动跑完 Phase 1 ～ Phase 4）：**
> 在当前工程直接执行 `docs/engineering/endless-v2-plan-for-helium.md` 全部阶段（**Phase 1 ～ Phase 4**）。先读 `AGENTS.md` 与 `docs/engineering/endless-v2-design.md`，保留工作区全部现有改动。按文档顺序逐个 Task 以 TDD 实现、测试、修复并维护 `.planning/endless-v2/progress.md`，中断后读进度文件续跑。不要逐批询问，不要调用 Codex，不要执行 git commit/reset。全部完成后输出 `docs/engineering/endless-v2-final-handoff.md` 供我交由 Codex 独立验收，并如实列出所有未验项。

---

## 一、工作现场与硬性红线（开始任何改动前必读）

1. **基线冻结与工作区保护**：
   - 工作目录为仓库根目录，首次执行立刻记录 `git status --short`、`git rev-parse HEAD`、拟改文件基线哈希至 `.planning/endless-v2/baseline-hashes.csv`。
   - 当前工作区存在未提交的 V1.3 Rev 2 及商业 UI 改动。**严禁 `git reset`、`git checkout --`、清理未跟踪文件、提交 git commit 或覆盖任何历史包**（`ReleaseV1RC2`、`ReleaseV1RC3`、`EndlessV13`）。
2. **纯 C# 5 硬约束**：
   - `UnityGame/Assets/Scripts/Domain/` 下的全部 `.cs` 文件必须使用 `C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /langversion:5 /warnaserror+` 零警告通过编译。
   - **禁止使用任何 C# 6+ 语法**：禁用 `?.`、`??=`、`$""` 字符串插值、`nameof(...)`、表达式体属性/方法 `=>`、自动属性初始化器 `= value;`、`using static`、`out var`。
3. **规则 1～7 零退化铁律**：
   - 严禁全局把 `7` 替换成 `8`；规则 6（RC2/RC3）与规则 7（Rev1 `v1.3-alpha1` / Rev2 `v1.3-r2`）的抽牌、换位、联动、挑战、回放校验必须保持 `100%` 一致。
   - 任何修改 `EndlessDraft.cs`、`EndlessSave.cs`、`BattleSession.Endless.cs`、`EndlessStage.cs` 的改动都必须用 `if (V2Rules)`（即 `RulesVersion == EndlessDraft.V2RulesVersion`）显式隔离。
4. **进度日志与断点续跑**：
   - 首次建立 `.planning/endless-v2/progress.md`，每完成一个 Task 追加一行：`时间 | Phase/Task | 状态 | 改动文件 | 校验命令与结果 | 证据路径 | 下一动作`。
   - 每批日志/截图/CSV 均写入 `.planning/endless-v2/<yyyyMMdd-HHmmssfff>/` 独立时间戳目录。

---

## 二、文件结构地图（锁定模块化边界）

| 操作 | 精确文件路径 | 单一职责与边界 |
| :--- | :--- | :--- |
| **Create** | `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs` | 规则 8 全部静态元数据：四档品质枚举、`V2Offer` 结构、15 将×6 招（90 招）白话动作标签/说明定义、0 阶基础间隔表、四档通用+路线专属+绝世词条池、5 阶品阶概率表、数值护栏常量。 |
| **Create** | `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs` | 方案 B+ 纯 C# 经济状态机：四档同价阶梯、清波军饷与无损奖金、免费重抽库存(上限 2)、阶梯付费重抽(`20/40/60/80` 买后重置)、免费单槽锁卡、5/15 显性双保底、聚焦主将保底 0 号槽、确定性公共 3 选 1 生成器、命令 `14～17` 校验与状态序列化辅助。 |
| **Create** | `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs` | 规则 8 战斗核心分部：A+C 宽路 4 列分队波次生成器、统一 `WaveHp` 与固定兵种倍率、全员前线可达索敌（含典韦/张飞/夏侯惇前线化）、0 阶稳重普攻、90 招可视化触发与绝世词条结算、伤害四乘区与暴击溢出转化、8 组双将联动适配。 |
| **Create** | `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs` | 规则 8 UI 分部：方案 B+ 研习弹窗（顶部军帐品阶与实时概率条、双保底条、四档品质卡框、动作标签、免费重抽提示、单卡锁头）、底栏短按聚焦星标、长按不暂停轻量详情浮层、`1×/1.5×/2×` 同步倍速切换、清波呼吸窗播报。 |
| **Create** | `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs` | 规则 8 表现分部：突阵近战本体带水墨残影冲杀归位、远策本体起手弹道溯源、32 槽对象池分级弹跳伤害飘字、购卡品质色光柱与头顶跳字、新招首出高光提示、觉醒原地金光换装(`AwakenV11`)、4 级脚底光环升格、毛笔书法喊招条与双将联动双色光束。 |
| **Modify** | `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs` | 仅在 `BattleEvent` 末尾追加 4 个规则 8 可选只读元数据字段：`CritTier`, `QualityTier`, `CalloutText`, `FromHeroSeat`（默认值 0/null/-1，不影响旧事件）。 |
| **Modify** | `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs` | 新增 `V2RulesVersion = 8`、`V2CombatRevisionP1 = 1` / `V2CombatRevisionP15 = 2` / `V2CombatRevisionRc1 = 3`、`V2Rules` 属性、`EndlessV2Economy V2` 挂载，在 `RulesVersion == 8` 分流招将与抽卡；规则 1～7 零变更。 |
| **Modify** | `UnityGame/Assets/Scripts/Domain/EndlessSave.cs` | 在 `EndlessCheckpoint` 末尾追加规则 8 可选校验字段（`V2ShopTier`, `V2FreeRefreshes`, `V2FocusHero`, `V2LockedSlot`, `V2PityGold`, `V2PityRed`, `V2TotalBuys`）。 |
| **Modify** | `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs` | 仅在入口与分发处加最小路由：`CreateEndless` 接受规则 `8`、`ReplayEndlessCommand` 路由命令 `14～17`、`AdvanceEndless` / `SpawnWave` / `OnWaveCleared` 在 `V2Rules` 下转交 `BattleSession.EndlessV2.cs`；同步新增规则 8 断点严校验。 |
| **Modify** | `UnityGame/Assets/Scripts/Presentation/EndlessStage.cs` & `YanyiGame.cs` & `EndlessStage.Choices.cs` & `EndlessStage.Effects.cs` | 仅在规则 8 门控下接入：去短按将印暂停、去桌面失焦暂停、去空格暂停、去 `Show(9)` 觉醒静态页、接入 `V2Hud`/`V2Feel` 生命周期；`NewRunRules` 在 Phase 1 完成后切至 `8`（回退仅需改回 `7`）。 |
| **Modify** | `UnityGame/Assets/Scripts/Presentation/GameAudio.cs` & `UnityGame/Assets/Resources/Audio/catalog.json` | Phase 3：新增音高微随机（`±6%`）、开箱金红音效、暴击重音分层、语音通道优先级门控与 15 将配音条目注册。 |
| **Create** | `UnityGame/Tests/EndlessV2Tests.cs` & `UnityGame/Tests/Run-EndlessV2Tests.ps1` | 规则 8 全套 TDD 单元、边界、冷启续守、90 招显性触发与百局多策略模拟审计套件。 |
| **Create** | `UnityGame/Assets/Editor/UiEndlessV2Checks.cs` | 规则 8 三分辨率（`1920×1080` / `1920×1200` / `2400×1080`）UI 自动化与截图检查。 |
| **Modify** | `UnityGame/Assets/Editor/YanyiBuild.cs` & `tools/Build-Game.ps1` | 新增独立构建/检查入口：`EndlessV2`、`WindowsEndlessV2`、`AndroidEndlessV2`（Android `versionCode = 10005`）。 |

---

## 三、Phase 1：核心骨架 + 3 将垂直切片（预计 4～6 天，结束即交付可试玩包）

### Task 1.1：规则 8 版本门控、断点结构与旧档兼容基线

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs:115-125`
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs:20-75,169-185`
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessSave.cs:13-34`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs:490-515`
- Create: `UnityGame/Tests/EndlessV2Tests.cs`
- Create: `UnityGame/Tests/Run-EndlessV2Tests.ps1`

- [ ] **Step 1: 建立 `Run-EndlessV2Tests.ps1` 与首个失败测试**

在 `UnityGame/Tests/Run-EndlessV2Tests.ps1` 写入标准 C# 5 编译运行脚本：

```powershell
param([string[]]$TestArgs)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'EndlessV2Tests.cs'
$binary = Join-Path $PSScriptRoot 'bin/EndlessV2Tests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'EndlessV2Tests 编译失败' }
& $binary @TestArgs
if ($LASTEXITCODE -ne 0) { throw 'EndlessV2Tests 执行失败' }
```

在 `UnityGame/Tests/EndlessV2Tests.cs` 写入首批规则 8 版本门控失败测试：

```csharp
using System;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessV2Tests
{
    private static int passed;
    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new Exception("FAIL: " + msg);
        passed++;
    }
    private static void TestVersionGate()
    {
        Check(EndlessDraft.V2RulesVersion == 8, "V2RulesVersion must be 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 1), "rev 1 valid for rules 8");
        Check(!EndlessDraft.IsValidCombatRevision(8, 0), "rev 0 invalid for rules 8");
        Check(!EndlessDraft.IsValidCombatRevision(8, 99), "rev 99 invalid for rules 8");
        Check(EndlessDraft.ConfigVersionFor(8, 1) == "v2.0-p1", "config version v2.0-p1");
        var d8 = new EndlessDraft(101, 15, 8);
        Check(d8.V2Rules && !d8.V13Rules && d8.RulesVersion == 8, "rules 8 flags isolated from v13");
        var d7 = new EndlessDraft(101, 15, 7);
        Check(d7.V13Rules && !d7.V2Rules && d7.CombatRevision == 2, "rules 7 untouched");
    }
    public static void Main(string[] args)
    {
        TestVersionGate();
        Console.WriteLine("EndlessV2Tests OK passed=" + passed);
    }
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: 编译失败（提示 `EndlessDraft` 缺少 `V2RulesVersion`、`V2Rules`）。

- [ ] **Step 3: 实现规则 8 版本常量、`BattleEvent` 与 `EndlessCheckpoint` 可选扩展字段**

1. `EndlessDraft.cs` 顶部增加常量与校验分支（保持规则 1～7 原逻辑丝毫不改）：

```csharp
public const int V2RulesVersion = 8;
public const int V2CombatRevisionP1 = 1;
public const string V2ConfigVersionP1 = "v2.0-p1";
public const int V2CombatRevisionP15 = 2;
public const string V2ConfigVersionP15 = "v2.0-p1.5";
public const int V2CombatRevisionRc1 = 3;
public const string V2ConfigVersionRc1 = "v2.0-rc1";
public const int V2CombatRevision = V2CombatRevisionP15;
public bool V2Rules { get { return RulesVersion == V2RulesVersion; } }
```

在 `ConfigVersionFor`、`DefaultCombatRevision`、`IsValidCombatRevision`、构造函数上限检查中支持 `V2RulesVersion`（`rulesVersion > V2RulesVersion` 抛异常）；在 `BattleSession.Endless.cs` 的 `CreateEndless` 上限检查同步放宽至 `V2RulesVersion`。
2. `RuntimeTypes.cs` 的 `BattleEvent` 末尾追加：

```csharp
// V2 表现层只读元数据：暴击档(0普通/1暴击/2斩杀绝世)、品质档(0无/1普/2稀/3珍/4绝)、喊招文案、出招武将席位(-1默认)。
public int CritTier, QualityTier, FromHeroSeat;
public string CalloutText;
```

3. `EndlessSave.cs` 的 `EndlessCheckpoint` 末尾追加（旧档缺省均为 0/-1）：

```csharp
// 规则 8 (V2) 经济与保底状态校验字段；旧档缺省为 0。
public int V2ShopTier, V2FreeRefreshes, V2FocusHero, V2LockedSlot, V2PityGold, V2PityRed, V2TotalBuys;
```

- [ ] **Step 4: 跑通新测并立即验证规则 1～7 基线零退化**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
```
Expected: `EndlessV2Tests OK`；`--compat` 输出 `auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9`；`EndlessV13Tests` 全部 PASS。记录进 `.planning/endless-v2/progress.md`。

---

### Task 1.2：`EndlessV2Defs.cs` 全 15 将 90 招元数据、四档词条表与数值护栏常量

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 增加 `TestV2DefsIntegrity` 失败测试**

验证全部 15 将 × 6 招 = 90 招满足双白话铁律：
- `EndlessV2Defs.BasicSkills.Length == 15`，每将精确 `6` 招；
- 每招 `Name` 非空、`ActionTag` 长度为 `2..4` 字、`PlainDesc` 长度 `<= 24` 字；
- **黑话禁用扫描**：`PlainDesc` 与 `ActionTag` 绝不允许出现 `"火签"`, `"薪火"`, `"加权"`, `"藏锋"`, `"倒卷"`, `"不移"`, `"逐兔"`, `"候风"`；
- 每将 `BaseInterval` 严格落在 `[1.40f, 1.90f]` 之间；
- 5 档军帐品阶概率数组每行之和严格等于 `100`；
- 四档品质数值词条、30 路专属珍贵金卡（每路 2 张共 60 张）与绝世红卡池均非空且无重复 Key。

- [ ] **Step 2: 运行测试确认失败**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: 编译失败（`EndlessV2Defs` 尚未定义）。

- [ ] **Step 3: 编写完整的 `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（纯 C# 5）**

严格按 `docs/engineering/endless-v2-design.md` 第 2.4、2.5、3.2、3.3、5.2 节逐字逐项填入全部 15 将基础参数、90 招定义、四档词条池、5 阶品阶概率矩阵与数值护栏常量：

```csharp
using System;

namespace YanyiSandpan.Domain
{
    public enum EndlessV2Quality { BasicSkill = 0, Common = 1, Rare = 2, Precious = 3, Mythic = 4 }

    public enum EndlessV2StatKind
    {
        None = 0, AttackPct = 1, AttackSpeedPct = 2, CritRatePct = 3, CritDamagePct = 4,
        AreaPct = 5, CooldownReducePct = 6, BossEliteDamagePct = 7, ArmorPenPct = 8,
        CritAndCritDmg = 9, SpeedAndArea = 10, RouteSpecialA = 11, RouteSpecialB = 12,
        MythicThunderOnCrit = 13, MythicEchoUltEvery3 = 14, MythicExecuteAndCdr = 15,
        MythicTeamAura = 16, MythicRouteApex = 17
    }

    public sealed class V2BasicSkillDef
    {
        public readonly int HeroId, SkillSlot; // SkillSlot: 0..5
        public readonly string Key, Name, ActionTag, PlainDesc;
        public V2BasicSkillDef(int heroId, int skillSlot, string key, string name, string actionTag, string plainDesc)
        {
            HeroId = heroId; SkillSlot = skillSlot; Key = key; Name = name; ActionTag = actionTag; PlainDesc = plainDesc;
        }
    }

    public sealed class V2CardAffixDef
    {
        public readonly int AffixId;
        public readonly EndlessV2Quality Quality;
        public readonly EndlessV2StatKind Kind;
        public readonly string Name, ActionTag, PlainDesc;
        public readonly float ValueA, ValueB;
        public readonly int HeroFilter, RouteFilter; // -1 表示通用，>=0 限定某将/某觉醒路(1或2)
        public V2CardAffixDef(int affixId, EndlessV2Quality quality, EndlessV2StatKind kind, string name,
            string actionTag, string plainDesc, float valueA, float valueB, int heroFilter, int routeFilter)
        {
            AffixId = affixId; Quality = quality; Kind = kind; Name = name; ActionTag = actionTag; PlainDesc = plainDesc;
            ValueA = valueA; ValueB = valueB; HeroFilter = heroFilter; RouteFilter = routeFilter;
        }
    }

    public sealed class V2Offer
    {
        public int SlotIndex;       // 0..2
        public int HeroId;          // 0..14
        public bool IsBasicSkill;
        public int SkillSlot;       // 0..5 (当 IsBasicSkill=true)
        public int AffixId;         // 当 IsBasicSkill=false
        public EndlessV2Quality Quality;
        public string Title, ActionTag, Description;
        public bool Locked;
    }

    public static class EndlessV2Defs
    {
        public const int BasicSkillsPerHero = 6;
        public const int BasicPickCap = 3;
        public const float MinAttackInterval = 0.32f;
        public const float MinCooldownMul = 0.40f;
        public const float MaxAreaScale = 2.20f;
        public const float BaseCritRate = 0.05f;
        public const float BaseCritMultiplier = 1.65f;
        public const float CritOverflowToDmgRatio = 1.50f;
        public const float WaveRestSeconds = 2.20f;
        public const int MaxFreeRefreshes = 2;
        public const int PityGoldThreshold = 5;
        public const int PityRedThreshold = 15;

        // 0 阶稳重攻速表（索引 0..14 对应 EndlessRoster.Heroes）
        public static readonly float[] BaseInterval = {
            1.65f, 1.45f, 1.80f, 1.70f, 1.60f,
            1.55f, 1.55f, 1.40f, 1.75f, 1.65f,
            1.75f, 1.65f, 1.65f, 1.45f, 1.60f
        };

        // true = 突阵近战(9将)，false = 阵位远策(6将)
        public static readonly bool[] IsFrontlineDash = {
            true, true, false, true, true,
            false, true, true, true, false,
            false, true, false, true, false
        };

        // 5 阶军帐品阶概率表 [tier 0..4, {Common, Rare, Precious, Mythic}]
        public static readonly int[,] ShopTierWeights = {
            { 62, 28,  9, 1 },
            { 52, 33, 13, 2 },
            { 44, 35, 17, 4 },
            { 36, 36, 22, 6 },
            { 28, 36, 27, 9 }
        };

        public static readonly int[] StudyPriceTiers = { 100, 140, 190, 250, 300 };
        public static readonly int[] PaidRefreshSteps = { 20, 40, 60, 80 };

        public static readonly V2BasicSkillDef[][] BasicSkills = BuildBasicSkills();
        public static readonly V2CardAffixDef[] Affixes = BuildAffixes();

        // BuildBasicSkills() 按 design.md 3.3 节 15 将表逐项填入 15 x 6 = 90 条 V2BasicSkillDef（索引 0..14 与 EndlessRoster.Heroes 一一对应）；
        // BuildAffixes() 按 design.md 2.5 节逐项填入 5 普通 + 5 稀有 + 3 通用珍贵 + 60 条路线专属珍贵(15将x2路x2) + 4 通用绝世 + 30 条路线终极奥义绝世(15将x2路)。
    }
}
```

- [ ] **Step 4: 运行测试确认 `TestV2DefsIntegrity` 全部通过**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: `EndlessV2Tests OK`（90 招零黑话、零超长文案、零空项、概率和 100 全绿）。

---

### Task 1.3：`EndlessV2Economy.cs` 方案 B+ 单货币经济、锁卡、聚焦、双保底与命令 14～17

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 编写覆盖全部方案 B+ 经济边界的失败测试（`TestV2Economy`）**

在 `EndlessV2Tests.cs` 中添加以下具体断言用例：
1. **四档同价缓升封顶**：全队累计研习 `0/5/6/13/14/23/24/35/36/60` 次时，研习价格精确等于 `100/100/140/140/190/190/250/250/300/300`，且不论槽内是立招、普通、稀有、珍贵还是绝世，成交扣款严格一致。
2. **军帐品阶自动升级**：验证 `totalBuys` 或 `wave` 达到阈值 `(6/7, 15/16, 26/28, 40/42)` 时 `ShopTier` 自动从 `1→2→3→4→5`。
3. **免费重抽与阶梯递增重置**：清波 1 次得 1 免费重抽，连清 4 波库存封顶 `2`；点重抽先耗免费（0 军功），用完后连点 5 次分别扣 `20, 40, 60, 80, 80`；买走任意 1 张卡后下一次付费重抽立即重置回 `20`。
4. **单槽免费锁卡**：锁定槽 `1` 不扣费、不消耗 `CardRng`；点击重抽后槽 `1` 的 `HeroId/Title/Quality/AffixId` 原封不动，槽 `0` 与槽 `2` 刷新；锁定槽 `2` 自动解除槽 `1`（确保最多同时锁 1 张）；买走锁定槽后 `LockedSlot` 自动复位 `-1`。
5. **聚焦主将保底 0 号槽**：设置 `FocusHero = 2`（周瑜），连续刷 20 次（无锁卡），每次槽 `0` 必为周瑜；当槽 `0` 被锁住其他武将时，周瑜顺延至槽 `1`；取消聚焦后恢复全队均等随机；试图聚焦未上阵武将返回 `false`。
6. **明示双保底（含付费重抽 1:1 计入）**：用固定种子在觉醒后刷牌，连续 4 次未出珍贵+时第 5 次 `Offers` 中必含 `>= Precious`；连续 14 次未出绝世时第 15 次必含 `Mythic`；每次出金/红后对应计数器归零。
7. **6 选 3 立招与自动触发觉醒**：同一将买第 1、2、3 张立招卡均不重复；买第 3 张瞬间 `Pending == heroId`；选完觉醒（命令 `5`）后该将脱离基础池，下一次出现在 `Offers` 时必为品质卡（`!IsBasicSkill`）。
8. **清波军饷与 20% 无损奖金**：第 1 波无损得 `Math.Round(34 * 1.2) = 41`，有漏得 `34`；第 40 波封顶 `150`（无损 `180`）。
9. **确定性重放命令 `14～17`**：对一整串含招募、聚焦(14)、锁卡(15)、买卡(16)、重抽(17)、觉醒(5) 的指令流，在空会话重放后比对 `Funds/ShopTier/FreeRefreshes/FocusHero/LockedSlot/PityGold/PityRed/TotalBuys/Offers/CardRng.State` 100% 比特级一致。

- [ ] **Step 2: 运行测试确认失败**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: 编译失败（`EndlessV2Economy` 未定义）。

- [ ] **Step 3: 实现 `EndlessV2Economy.cs` 并接入 `EndlessDraft` 与命令 `14～17`**

核心数据结构与方法签名（纯 C# 5）：

```csharp
public sealed class HeroV2Stats
{
    public readonly bool[] BasicLearned = new bool[EndlessV2Defs.BasicSkillsPerHero];
    public int BasicCount, QualityBuyCount, MythicCount;
    public int PendingHighlightSkill = -1; // 刚学会的基础技，下次出手强制优先展示并清零
    public float AtkPct, SpeedPct, CritRatePct, CritDmgPct, AreaPct, CdrPct, BossElitePct, ArmorPenPct;
    public int RouteSpecialACount, RouteSpecialBCount;
    public bool HasMythicThunder, HasMythicEchoUlt, HasMythicExecute, HasMythicRouteApex;
}

public sealed class EndlessV2Economy
{
    public readonly HeroV2Stats[] Heroes = new HeroV2Stats[EndlessRoster.MaxPool];
    public readonly V2Offer[] Offers = new V2Offer[3];
    public int OfferCount, TotalBuys, CurrentWave = 1;
    public int FreeRefreshes, PaidRefreshIndex;
    public int FocusHero = -1, LockedSlot = -1;
    public int PityGold, PityRed;
    public float TeamAuraAtkPct, TeamAuraCritPct, TeamAuraSpeedPct;

    public int ShopTier
    {
        get
        {
            if (TotalBuys >= 40 || CurrentWave >= 42) return 5;
            if (TotalBuys >= 26 || CurrentWave >= 28) return 4;
            if (TotalBuys >= 15 || CurrentWave >= 16) return 3;
            if (TotalBuys >= 6 || CurrentWave >= 7) return 2;
            return 1;
        }
    }
    public int StudyPrice
    {
        get
        {
            if (TotalBuys >= 36) return EndlessV2Defs.StudyPriceTiers[4];
            if (TotalBuys >= 24) return EndlessV2Defs.StudyPriceTiers[3];
            if (TotalBuys >= 14) return EndlessV2Defs.StudyPriceTiers[2];
            if (TotalBuys >= 6) return EndlessV2Defs.StudyPriceTiers[1];
            return EndlessV2Defs.StudyPriceTiers[0];
        }
    }
    public int NextRefreshCost { get { return FreeRefreshes > 0 ? 0 : EndlessV2Defs.PaidRefreshSteps[Math.Min(3, PaidRefreshIndex)]; } }
    public int GoldPityRemaining { get { return Math.Max(1, EndlessV2Defs.PityGoldThreshold - PityGold); } }
    public int RedPityRemaining { get { return Math.Max(1, EndlessV2Defs.PityRedThreshold - PityRed); } }

    public int GrantWaveReward(EndlessDraft draft, int clearedWave, bool zeroLeak);
    public bool SetFocusHero(EndlessDraft draft, int heroId);
    public bool ToggleLock(int slotIndex);
    public void DealOffers(EndlessDraft draft, bool countPity);
    public bool RefreshOffers(EndlessDraft draft);
    public bool BuyOffer(EndlessDraft draft, int slotIndex, out V2Offer bought);
}
```

在 `BattleSession.Endless.cs` 中新增命令接口：
- `public bool SetEndlessV2FocusHero(int heroId)` → 记命令 `14`（`Arg = heroId + 1`）
- `public bool ToggleEndlessV2Lock(int slotIndex)` → 记命令 `15`（`Arg = slotIndex`）
- `public bool BuyEndlessV2Offer(int slotIndex)` → 记命令 `16`（`Arg = slotIndex`）
- `public bool RefreshEndlessV2Offers()` → 记命令 `17`（`Arg = 0`）
并在 `ReplayEndlessCommand` 接入 `case 14..17`，在断点生成与恢复校验中读写 7 个 `V2*` 字段。

- [ ] **Step 4: 运行测试验证 `TestV2Economy` 与旧档回归全绿**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
```
Expected: 全部 PASS。

---

### Task 1.4：`BattleSession.EndlessV2.cs`（上半部）——A+C 宽路分队波次与四条数值硬护栏

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 编写波次曲线与数值护栏失败测试（`TestV2WaveAndGuardrails`）**

验证具体量化断言：
1. **A+C 波次结构**：
   - 第 `1` 波总人数 `16..20`，至少分 `2` 组且组间存在 `>= 1.4s` 间隙；
   - 第 `15` 波总人数 `28..38`，含精锐组；第 `30/50` 波总人数严格 `<= 50`；
   - 波间倒计时 `CountdownSeconds == 2.20f`；
   - 第 `1` 波移速系数 `1.25f`，第 `60` 波移速系数 `<= 1.25f * 1.35f + 0.001f`；
   - 同波内精锐血量严格等于普通兵血量的 `4.50× ～ 5.50×`，Boss 血量严格等于 `22.0× ～ 28.0×`（彻底消灭平方血量割裂）。
2. **四大数值硬护栏**：
   - 攻速加到 `+1000%` 时，`ComputeV2AttackInterval(h)` 严格 `== 0.32f`；
   - 冷却缩减加到 `95%` 时，`ComputeV2CooldownMul(h)` 严格 `== 0.40f`；
   - 范围加成加到 `+500%` 时，`ComputeV2AreaScale(h)` 严格 `== 2.20f`；
   - 暴击率 `120%`（即超出 100% 部分 `20%`）时，`EffectiveCrit == 1.0f` 且 `CritMultiplier == 1.65f + CritDmgPct + 0.20f * 1.50f`。
3. **清波自动奖励**：打完第 1 波无漏兵后，`Funds` 精准增加清波奖金、`FreeRefreshes == 1`、发射 `v2_wave_clear` 播报事件。

- [ ] **Step 2: 运行测试确认失败**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: 编译失败（V2 波次与公式方法未定义）。

- [ ] **Step 3: 实现 `BattleSession.EndlessV2.cs` 波次与护栏模块**

实现：
- `public static WaveDefinition BuildV2Wave(int displayWave)`（按设计 5.1/5.2 节生成宽路 4 列分队波表、沿用六波敌情主题与每 6 波一名敌将）；
- `public float ComputeV2AttackInterval(int h)`、`ComputeV2CooldownMul(int h)`、`ComputeV2AreaScale(int h)`、`ComputeV2Damage(int h, float coef, EnemyUnit target, out int critTier, out bool executed)`；
- 在 `BattleSession.Endless.cs` 中，当 `Endless.V2Rules` 为 `true` 时，出波调用 `BuildV2Wave`，清波调用 `Endless.V2.GrantWaveReward` 并触发 `v2_wave_clear`。

- [ ] **Step 4: 运行测试验证全部通过**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: `EndlessV2Tests OK`。

---

### Task 1.5：3 位标杆将垂直切片实现（关羽·突阵、黄忠·远策、周瑜·远策）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 编写 3 将 0 阶普攻 + 18 招可视化立招 + 觉醒 + 绝世红卡失败测试（`TestV2Phase1TrioSlice`）**

对 **关羽(0)、黄忠(5)、周瑜(2)** 逐项构造木桩场景断言：
1. **0 阶前线可达与稳重间隔**：即便放在第 5 席（右下），开波后 `<= 2.0s` 内必然打出首次有效命中（零发呆），且相邻两次普攻间隔与 `BaseInterval` (`1.65s / 1.55s / 1.80s`) 误差 `< 0.05s`；事件带 `FromHeroSeat >= 0`。
2. **18 招逐一显性可观测**：分别只给武将学 1 张基础技，校验战场确实发射该招专属 `ActionKey` 与额外段数/范围/控制事件（例如关羽 6 招：`v2.guan.back` / `v2.guan.wide` / `v2.guan.wave` / `v2.guan.quake` / `v2.guan.thunder` / `v2.guan.exec_chain`；黄忠 6 招：`v2.huang.pierce` / `v2.huang.triple` / `v2.huang.double` / `v2.huang.firebomb` / `v2.huang.boomerang` / `v2.huang.rain`；周瑜 6 招：`v2.zhou.blast` / `v2.zhou.link` / `v2.zhou.twin` / `v2.zhou.wave` / `v2.zhou.burnout` / `v2.zhou.phoenix`）。
3. **新招首出必亮**：买完立招后 `PendingHighlightSkill` 在下一次出手发出 `v2_skill_highlight` 事件并清零。
4. **觉醒与绝世词条**：买满 3 招触发觉醒；选甲/乙路后释放对应大招并发出带 `CalloutText` 的喊招事件；持有 `MythicThunderOnCrit` 时暴击必定派生 1 次非递归天雷爆（不可递归触发第二次天雷）；持有 `MythicExecuteAndCdr` 对 `<25%` 血小怪触发 `CritTier = 2` 赤红斩杀。

- [ ] **Step 2: 运行测试确认失败**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: 失败（3 将 V2 结算未实现）。

- [ ] **Step 3: 实现关羽、黄忠、周瑜 V2 结算核心与公共前线索敌工具**

- 在 `BattleSession.EndlessV2.cs` 与 `EndlessDraft.cs` 的 `V2CombatRevisionP1`（`"v2.0-p1"`）模式下，将无尽候选池显式收敛为 **关羽(0)、黄忠(5)、周瑜(2)** 三将（3 席可招齐，确保 Phase 1 试玩包 100% 体验已精修完的 V2 武将，绝不招出未迁移的半成品；进入 Phase 2 `V2CombatRevisionRc1` 时即刻切换为完整 15 将 5 席池）；
- 实现：
  - `FindFrontlineTarget(int h, bool preferElite, bool preferLowHp)`（全路扫描前线交战区，返回队首/密集区/强敌坐标）；
- `CastV2GuanYu`、`CastV2HuangZhong`、`CastV2ZhouYu` 完整逻辑（含 `0 阶稳重普攻` + `6 招独立显性分支` + `甲/乙觉醒大招` + `珍贵路线专属倍增` + `4 种绝世红卡非递归特效`）；
- 统一 `ApplyV2Hit(int h, EnemyUnit target, float coef, string actionKey, bool allowProc, bool forceCrit)`：走四乘区护栏公式、写 `CritTier` (`0/1/2`)、防递归触发 `MythicThunderOnCrit` 与 `MythicExecuteAndCdr`。

- [ ] **Step 4: 运行测试验证全部通过**

Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1`
Expected: `EndlessV2Tests OK`（3 将全部 18 招 + 6 路觉醒 + 绝世红卡均通过）。

---

### Task 1.6：`EndlessStage.V2Hud.cs` 方案 B+ 抽卡 UI 与彻底去暂停改造

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.cs:134-190,300-355,736-793`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.InkUI.cs:115-165`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs:165-180`
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs:340-356`

- [ ] **Step 1: 编写去暂停与 V2 HUD 行为规范检查点（接入 `UiEndlessV2Checks.cs` 初版）**

验证 5 条硬交互断言：
1. 规则 8 局内短按底栏将印 `0`：`mode` 保持 `0`（**绝不暂停**），`draft.V2.FocusHero` 切为席位 0 武将；再短按取消聚焦归 `-1`。
2. 规则 8 长按将印 `>= 0.28s`：弹出半透明轻量详情浮层，期间 `Session.State` 保持 `BattleState.Running`（**零暂停**）。
3. 桌面端触发 `HandleApplicationFocus(false)`：规则 8 下 `mode` 仍为 `0`（不强弹暂停菜单）；仅 `HandleApplicationPause(true)` 时才安全暂停。
4. 规则 8 选完觉醒直接回到 `mode == 0`，绝不进入 `mode == 9` 静态暂停页。
5. 顶栏同步倍速点击循环 `1× → 1.5× → 2× → 1×`，且前 3 波 `tempo` 恒为 `1.0f`（不再偷偷变 `0.75×`）。

- [ ] **Step 2: 实现 `EndlessStage.V2Hud.cs` 与去暂停分流**

实现以下完整 UI 与交互：
- **V2 研习弹窗（`V2UpgradePanel`）**：
  - 顶部条：左侧显示 `军帐 X 阶` + 实时四色概率条（`普XX% 稀XX% 珍XX% 绝XX%`）；右侧显示明示双保底进度（`距珍贵还差 X 次 · 距绝世还差 Y 次`）；
  - 中部 3 张卡：按品质渲染四档边框与底光（立招青玉 / 普通素青 / 稀有紫电 / 珍贵鎏金流光 / 绝世赤金爆闪）；左上显眼印章标出 `2～4 字动作标签`；右上提供可点击**免费锁头按钮**（锁定显示金锁）；卡底标明统一研习价；
  - 底部重抽键：有免费重抽时显示 `免费重抽 (余 X 次)`（绿金高亮），否则显示 `重抽 XX 军功`；
- **底栏聚焦星标**：在 5 个将印右上渲染金色星标图标，点亮当前 `FocusHero`；
- **无暂停长按浮层**：显示该将已学 3 个立招名、觉醒路线、累计攻击/攻速/暴击/品质卡数及实时伤害占比，松手即收；
- **彻底去暂停修改**：按 `design.md` 4.4 节精确加上 `if (IsV2)` 分流，保留规则 1～7 原交互不破坏现有 `UiEndlessV11Checks` 与 `UiEndlessV13Round2Checks`。

- [ ] **Step 3: 跑 Unity `Verify` 与 `EndlessV1` 确认零编译错误、旧检查零回归**

Run:
```powershell
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p1-hud-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
```
Expected: 均退出码 `0`。

---

### Task 1.7：`EndlessStage.V2Feel.cs` 突阵残影冲杀、32 槽分级飘字与 Phase 1 切片包交付

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`
- Create: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`
- Modify: `UnityGame/Assets/Editor/YanyiBuild.cs`
- Modify: `tools/Build-Game.ps1`

- [ ] **Step 1: 实现 `EndlessStage.V2Feel.cs` 核心视觉反馈模块**

1. **突阵近战残影出阵冲杀（`UpdateV2HeroDash`）**：
   - 当 `EndlessV2Defs.IsFrontlineDash[h] == true` 收到攻击事件时，记录冲锋起点（观赏位）→ 目标点（前排敌群），`0.11s` 疾冲到点（沿途生成 2～3 个半透明水墨残影淡出），`0.16s` 挥斩演出，若 `0.55s` 内有下一次出手则原地顺势连击，否则 `0.18s` 干脆折返归位；
   - 远策型武将起手从自身阵位坐标发射带亮尾的箭矢/火球/冰潮/法球飞向目标点。
2. **32 槽对象池分级弹跳飘字（`SpawnV2DamageNumber` + `UpdateV2DamageNumbers`）**：
   - 预建 32 个 `Text` 节点对象池（`Outline` 描边）；
   - `CritTier == 0`：`26px` 素白字，上飘 `0.55s`；
   - `CritTier == 1`：`40px` 鎏金字（前缀 `暴 `），入场 `1.38→1.0` 弹性缩放 + `0.08s` 微顿，持续 `0.72s`；
   - `CritTier == 2`：`50px` 赤红亮金大字（斩杀/绝世，前缀 `斩杀 ` 或 `绝世 `），强弹性弹出，持续 `0.85s`；
   - 池满时优先淘汰最老的低级槽，高优先级（`CritTier 2 > 1 > 0`）永不被低级普攻顶掉。
3. **升级感即时视觉反馈**：
   - 购卡回场：`PlayV2UpgradePillar(heroId, quality, shortLabel)` 在武将脚底生成 `0.55s` 品质色垂直光柱 + 上飘强化字；
   - 新招首出必亮：消费 `v2_skill_highlight` 在武将头顶闪出 `【新招】XXX！`；
   - 觉醒原地变身：消费 `v2_awaken_transform` 立即把场内立绘切为 `AwakenV11`、爆开冲天金光柱（减闪模式自动省去全屏闪白）。
4. **宽路 4 列视觉偏移**：在 `EndlessStage.Effects.cs` 渲染规则 8 敌兵时，读取宽路横向偏移（`-28, -9, +9, +28`），清晰拉开 4 列军阵。

- [ ] **Step 2: 接入 `EndlessV2` 专项检查与 `WindowsEndlessV2` 构建入口（独立目录）**

- 在 `YanyiBuild.cs` 新增 `BuildWindowsEndlessV2()`（输出至 `UnityGame/Builds/EndlessV2/<yyyyMMdd-HHmmss>/Windows/`）与 `BuildAndroidEndlessV2()`（`versionCode = 10005`，输出至 `UnityGame/Builds/EndlessV2/<yyyyMMdd-HHmmss>/Android/YanyiSandpan.apk`）；
- 在 `tools/Build-Game.ps1` 注册 `EndlessV2`、`WindowsEndlessV2`、`AndroidEndlessV2`；
- 编写 `UiEndlessV2Checks.cs` 覆盖 Phase 1 切片（规则 8 开局仅锁定测试 3 将关/黄/周或自然开局、聚焦、锁卡、重抽、保底、32 槽飘字、突阵冲杀、觉醒原地换装、去暂停断言，输出截图并二次 `read_file` 目视检查）。

- [ ] **Step 3: 跑通 Phase 1 全量验证并打出 Phase 1 Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p1-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；对生成的 Windows `YanyiSandpan.exe` 做无图形冒烟启动验证通过；更新 `.planning/endless-v2/progress.md`。
> **若用户采用「选项一」**：在此停止，向用户报告 Phase 1 Windows 试玩包路径、三尺寸截图路径与测试结论，等待试玩反馈后再启动 Phase 2。

---

## 三点五、Phase 1.5：Phase 1 试玩反馈定向精修（Task 1.8 ～ Task 1.11，修订 `v2.0-p1.5`）

本阶段专门针对 Phase 1 真机试玩暴露的 4 项核心痛点做彻底返修，**修订号推进至 `V2CombatRevisionP15 = 2`（`ConfigVersion = "v2.0-p1.5"`），保留 `rev=1` (`"v2.0-p1"`) 兼容分支与规则 1～7 零退化**；Phase 2 全 15 将冻结修订顺延为 `V2CombatRevisionRc1 = 3`（`"v2.0-rc1"`）。

### Task 1.8：未觉醒武将外观全面切换 `Game/CharactersRelief/`（零美术成本质变）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs:11-22`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`（确认战场 `SpawnHero` / 刷新立绘统一经由 `Look(h, route)`）
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 在 `UiEndlessV2Checks.cs` 新增立绘来源断言**
  - 断言规则 8 下关羽(0)、黄忠(5)、周瑜(2) 未觉醒时 `Look(h, 0)` 加载的贴图来自 `Game/CharactersRelief/`（严禁回落至旧版大头木偶 `Game/Characters/`），觉醒后（`route=1/2`）仍正常切换至 `Game/Endless/AwakenV11/<id>_a/b`；规则 1～7 行为不受影响。
- [ ] **Step 2: 修改 `EndlessStage.Choices.cs` 的 `Look(int h, int route)`**

```csharp
private Sprite Look(int h, int route)
{
    string id = EndlessRoster.Get(h).Id;
    if (route == 1 || route == 2)
    {
        var sprite = ui.LoadSprite("Game/Endless/AwakenV11/" + id + (route == 1 ? "_a" : "_b"));
        if (sprite != null) return sprite;
    }
    if (IsV2)
    {
        var relief = ui.LoadSprite("Game/CharactersRelief/" + id);
        if (relief != null) return relief;
    }
    return ui.LoadSprite("Game/Characters/" + id);
}
```

  - 同时核查底栏将印头像、招募三选一卡片、战场武将本体、长按轻量浮层四处，确保规则 8 未觉醒时均显示 `CharactersRelief`（或 `PortraitsRefined` 半身像，不再出现旧版矢量大头图）。
- [ ] **Step 3: 跑 `EndlessV2` UI 检查并 `read_file` 目视检查开局招募与战场截图，确认关羽、黄忠未觉醒立绘清晰帅气、缩放比例与脚底阴影对齐**

---

### Task 1.9：取消近战本体瞬移乱飞，改为「稳守帅位强力挥斩 + 隔空兵刃气劲 + 飘字武将色系归属」

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 在 `UiEndlessV2Checks.cs` 新增「近战不乱飞」坐标断言与「来源色系归属」断言**
  - 规则 8 战斗连续推进 120 帧期间，记录所有在场武将的 `officers[h].rectTransform.anchoredPosition`，断言其与观赏位基准点 `home` 的欧氏距离**全程严格 `<= 28f`**（彻底杜绝本体飞到路中央叠罗汉）；
  - 断言 `SpawnV2DamageNumber` 接收 `heroId` 后，普攻飘字颜色按 `V2HeroDamageTint(heroId)` 区分（如关羽翡翠浅玉 `#B8F6DC`、黄忠鎏金暖白 `#FFE7A8`、周瑜炽焰暖白 `#FFC49B`），且暴击/大招触发时对应底栏将印触发 `0.24s` 高亮脉冲。
- [ ] **Step 2: 重写 `EndlessStage.V2Feel.cs` 中的近战出招动作与飘字来源表现**
  - 移除 `TriggerV2Dash` 中把本体 `Vector2.Lerp(home, d.Target, u)` 飞向敌人的瞬移逻辑；
  - 改为 `UpdateV2HeroStance(int h, Vector2 home, RectTransform rt, Image aura, float now)`：
    - 出手瞬间 `castAt[h] = playTime`，前 `0.09s` 向目标反方向微后拉蓄势（`-8px`, 轻仰 `7°`），随后 `0.14s` 朝目标方向爆发前压挥斩（`+20px`, 前倾 `-12°`, `scale` 短促弹至 `1.10`），接着 `0.16s` 干脆回正；
    - 脚底光环在出手瞬间亮度翻倍脉冲 `0.22s`；
    - **隔空兵刃气劲连线**：近战挥斩同时自武将本体向目标发射高速（`0.12s`）专属色气劲轨（如关羽飞出青玉月牙刃波），命中后在落点炸开三层刀光，一眼连线“谁出的招”，画面彻底清爽不杂乱；
    - 仅觉醒终结技（如青龙龙震/单刀刀气）允许在落点短闪 `0.22s` 半透明水墨大招纹样即收，绝不滞留人物贴图。
- [ ] **Step 3: 跑 `EndlessV2` 检查确认新坐标断言与飘字色系断言全绿**

---

### Task 1.10：全期保难度数值与经济大校准（`V2CombatRevisionP15 = 2`, `"v2.0-p1.5"`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（新增 `V2CombatRevisionP15 = 2` / `V2ConfigVersionP15 = "v2.0-p1.5"` 设为默认，保留 `rev=1` 兼容分支，Phase 2 冻结版顺延为 `rev=3` `"v2.0-rc1"`）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2P15DifficultyAndEconomy` 失败测试与 `--audit-p15` 60 局模拟入口**
  - 断言 `rev=2` (`"v2.0-p1.5"`) 开局 `Funds == 140`（选主将后余 `40`，**不能**开局零战斗白嫖第 2 将或首张卡）；
  - 断言研习阶梯价为 `{ 100, 150, 220, 300, 380 }`；击破军功 `1/2/6/60`；第 1 波清波军饷 `23`（无损 `28`），第 40 波封顶 `100`（无损 `120`）；
  - 断言第 1 波普通步兵 `MaxHealth >= 120f`，0 阶关羽/黄忠单次常规非暴击普攻伤害严格 `< 0.55f * MaxHealth`（确保至少 2～3 击才击杀，**严禁第 1 波一刀秒怪**）；
  - 断言指数 `WaveHp` 第 10 波 `>= 3.0×` 第 1 波、第 20 波 `>= 10.0×` 第 1 波，且同波精锐严格保持 `4.5×～5.5×`、Boss 严格保持 `22×～28×`；
  - 保留一条 `rev=1` (`"v2.0-p1"`) 旧数值回放兼容断言，确认不破坏既有修订。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实施 `rev=2` (`"v2.0-p1.5"`) 数值与经济校准**
  - `EndlessDraft.cs`：`V2Rules && CombatRevision >= V2CombatRevisionP15` 开局 `Funds = 140`；且 `CombatRevision <= V2CombatRevisionP15`（含 `rev=1` 与 `rev=2`）继续保持 3 将试玩池 `{0, 5, 2}`（直至 `rev=3` `"v2.0-rc1"` 才放开全 15 将 5 席），避免试玩招出未改造武将；
  - `EndlessV2Defs.cs`：`StudyPriceTiersP15 = { 100, 150, 220, 300, 380 }`；
  - `EndlessV2Economy.cs`：清波军饷 `Math.Min(100, 20 + (int)Math.Round(clearedWave * 2.5f))`（无损 `+20%`）；
  - `BattleSession.EndlessV2.cs`：
    - `rev >= 2` 步兵基准生命 `110f`（旧 `rev=1` 保持 `36f`）、0 阶 `basePower = 52f`（旧 `rev=1` 保持 `66f`）；
    - `rev >= 2` 指数曲线 `baseWaveHp = 1.12f * (float)Math.Pow(1.135, w - 1)`（依据 60 局模拟实测可在 `1.125 ~ 1.148` 区间微调底数直到满足下方全部量化门槛）；
    - 击破军功 `EndlessV2KillGold`：`1 / 2 / 6 / 60`。
- [ ] **Step 4: 跑 60 局 30 Hz 三将模拟校验（种子 `1～60` × 3 策略：`IdleNoBuy` 摆烂 / `NoRefresh` 稳健不重抽 / `SmartReroll` 积极重抽锁卡）**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit-p15', '1', '60')
```
Expected（全部硬门槛达标后冻结 `v2.0-p1.5` 底数）:
- `IdleNoBuy`（只招首将不买牌）：中位在第 **`3 ～ 6` 波**即城破（证明前期不操作绝不能躺赢）；
- `NoRefresh`（不重抽）：首觉醒中位 `8 ～ 13` 波，城破中位 **`24 ～ 34` 波**；
- `SmartReroll`（积极重抽锁卡赌高品）：城破中位 **`32 ～ 44` 波**，相对 `NoRefresh` 提升 **`+5 ～ +12` 波**；
- 精锐+Boss 末击占比落在 **`45% ～ 65%`**（小怪与 Boss 均具威胁，无数值割裂）；
- 输出 CSV 与统计汇总至 `.planning/endless-v2/p15-audit/`。

---

### Task 1.11：全面接入 `Game/EffectsRelief/` 精修特效图集、地面跳动火场与 Phase 1.5 试玩包交付

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`（补充只读 `GetV2FireZones(List<EndlessZoneInfo> output)` 供表现层实时绘制地面火场）
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 在 `EndlessStage.V2Feel.cs` 搭建 `EffectsRelief` 精灵与序列帧播放器（参考 `BattleEffects.cs:723-726,921-945`）**
  - 加载并缓存：
    - 单帧精灵：`vfx_slash_jade`、`vfx_slash_crimson`、`vfx_arrow_gold`、`vfx_fire_burst`、`vfx_shockwave_gold`、`vfx_frost_wind`、`vfx_lightning_purple`、`vfx_shield_wall`、`vfx_poison_mist`；
    - 序列帧条带图集（横向切片 `size = tex.height, count = tex.width / size`）：`slash_atlas`、`slash_crimson_atlas`、`fire_atlas`、`frost_atlas`、`lightning_atlas`；
  - 新增对象池化 `V2SpriteFx`（支持：位置插值飞行 + 朝向旋转 + 序列帧播放 + 缩放展开曲线 + 尾迹粒子 + 淡出），彻底替换掉 Task 1.7 里敷衍的单色 `StrokeAt` 贴条。
- [ ] **Step 2: 逐一精修关羽、黄忠、周瑜与通用特效（必须肉眼可辨每一招差异）**
  - **关羽**：
    - 主劈/回马反劈/巨刃横江：自关羽阵位发出飞行青玉刀气弧（`vfx_slash_jade`），落点叠加 `slash_atlas` 序列帧 + 白金高光核心 + 翡翠余光（巨刃横江放大 `1.5×`）；
    - 刀气纵贯：沿前排纵穿飞行旋转的金青月牙 `vfx_slash_jade`；
    - 斩地余震：落点扩散 `vfx_shockwave_gold` 地面裂震环；
    - 破阵青雷：`lightning_atlas` 竖劈青色雷柱直落敌将/精锐头顶；
    - 觉醒大招（青龙过关/单刀赴会）：叠加双层巨幅 `vfx_slash_jade` + `vfx_shockwave_gold` 金龙震环。
  - **黄忠**：
    - 普攻/穿杨重矢/连珠速射：使用 `vfx_arrow_gold` 做真实带亮金尾迹的高速飞行金箭（穿杨重矢箭体放大 `1.45×` 并泛炽金高光）；
    - 三箭齐发：肉眼可见 3 支 `vfx_arrow_gold` 呈扇形同时飞出；
    - 折返飞翎：副箭飞过后在空中 180° 旋转掉头再射回队首；
    - 爆裂火箭：命中点播 `vfx_fire_burst` 烈焰冲击；
    - 天降箭雨 / 觉醒满弓：多支 `vfx_arrow_gold` 从斜上方 `60°` 齐射落入目标圈并伴地面 `vfx_shockwave_gold`。
  - **周瑜**：
    - 暴露只读 `Session.GetV2FireZones(zoneBuffer)`，在地面层 `field` 实时渲染每片火场：**底层暗红焦痕光圈 + 多簇循环播放的 `fire_atlas` 跳动烈焰**（连营火带沿两片火场连线铺设火焰点）；
    - 抛火球/双火齐投：从周瑜手部沿抛物线飞出炽焰火球（`vfx_fire_burst` 缩球+尾焰火花）；
    - 落火炸裂/熄灭大爆/封江火浪：播放大号 `vfx_fire_burst` + `vfx_shockwave_gold`（染炽橙红）扩圈；
    - 火凤巡江：炽金烈焰形态沿路低飞并每隔 `0.05s` 撒落 `fire_atlas` 火星尾迹。
  - **绝世天雷与柔边升级光柱**：
    - `v2.mythic.thunder`：使用 `lightning_atlas`（染赤金色）竖劈落地 + `vfx_shockwave_gold` 爆环；
    - `PlayV2UpgradePillar`：彻底废除硬边 `ui.Box` 矩形，改用 `UiSkin.HeroAuraGlow` 叠加竖向柔边拉伸渐变光晕 + 脚底扩散光环（`vfx_shockwave_gold` 染品质色）。
- [ ] **Step 3: 跑通全量验证、二次目视检查截图并交付 Phase 1.5 Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p15-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；对 `EndlessV2` 产出的 `1920×1080`、`1920×1200`、`2400×1080` 截图（含未觉醒立绘、关羽刀光、黄忠金箭、周瑜地面火场、柔边光柱、飘字与稳守阵位）逐一执行 `read_file` 目视复核无异常；Windows 包无图形冒烟启动 `RUNNING_OK`；更新 `.planning/endless-v2/progress.md` 并汇总汇报给用户试玩。

---

## 四、Phase 2：破将分工与小怪/Boss 平衡 + 剩余 12 将全覆盖 + 8 组联动 + 百局数值平衡（`v2.0-rc1`）

### Task 2.0：小怪/Boss 剪刀差校准、15 将定位标签、四档破将卡与 `V2Base` 皮肤槽位（`V2CombatRevisionRc1 = 3`, `"v2.0-rc1"`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（将默认修订推进至 `V2CombatRevisionRc1 = 3` / `"v2.0-rc1"`，保留 `rev=1`/`rev=2` 兼容分支；`rev >= 3` 正式放开全 15 将 5 席池）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（新增 `V2HeroSpecialty` 枚举与 15 将定位表、补齐四档对 Boss 增伤/破甲/绝世 3% 真伤卡）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`（同步挂载新破将词条与 `HasMythicDragonSlayer` 统计）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`（小怪数量 `24→65` 人、步兵基准 `132` 血、Boss 倍率 `10×～15×` / 精锐 `3.6×～4.4×`、`【破将强】` 天生 `+35%` 对将与 `15%` 破甲、乙路双修将觉醒转破将、绝世 `3%` 最大生命真伤带 `0.8s` 单敌冷却）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs`（`Look(h, 0)` 优先加载 `Game/Endless/V2Base/<id>`，缺失再回退 `Game/CharactersRelief/<id>`；招募卡与详情卡醒目渲染红金 `【破将强】` / 青玉 `【清兵强】` / 鎏金 `【全能双修】` 标签）
- Modify: `UnityGame/Assets/Resources/Game/CharactersRelief/lu_xun.png`（仅清除外轮廓黑绿抠图残边，不改人物内容）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc1BalanceAndBossKiller` 失败测试**
  - 断言 `rev=3` 默认放开全 15 将 5 席池（`PoolSize == 15, MaxSeats == 5`），而 `rev=1`/`rev=2` 仍保持 3 将兼容；
  - 断言第 1 波人数 `>= 24`、第 6 波人数 `>= 36`、第 25 波起人数 `55..65`；普通步兵基准血量 `132f`；第 6 波 Boss 血量倍率 `== 10.0f`（第 30+ 波封顶 `15.0f`），精锐 `3.6f..4.4f`；
  - 断言 `【破将强】` 武将（黄忠/张辽/典韦/孙策/司马懿/孙尚香）在 0 阶无卡时对 Boss/精锐伤害严格比对普通兵（不计护甲外）高 `+35%` 且无视 `15%` 护甲；`【全能双修】` 武将（关羽/赵云/夏侯惇/甘宁）选乙路觉醒后获得同等破将被动；
  - 断言四档品质卡池均包含对 Boss/精锐特攻词条，且绝世红卡「屠龙破军」对 Boss 触发 `3%` 最大生命真实伤害（无视护甲、单敌 `0.8s` 冷却防攻速鬼畜秒 Boss）。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实施 Task 2.0 全部改动（含 `Look()` 支持 `Game/Endless/V2Base/<id>` 优先热替换，并用 Python/Pillow 清理 `lu_xun.png` 轮廓暗边）**
- [ ] **Step 4: 跑通 `Run-EndlessV2Tests.ps1` 与 `--compat` 确认全绿**

---

### Task 2.1：气劲近战组 A（赵云、张飞前线化、马超、张辽）0 阶 + 24 招可视化（接入 `EffectsRelief` 稳守帅位）+ 觉醒与金红词条

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 为赵云(1)、张飞(3)、马超(4)、张辽(6)编写 24 招逐一可观测 + 张飞前线蓄怒单元测试**
- [ ] **Step 2: 跑测试确认失败**
- [ ] **Step 3: 按 `docs/engineering/endless-v2-design.md` 3.2/3.3 节完整实现 `CastV2ZhaoYun`、`CastV2ZhangFei`（前线蓄怒+跃入敌群震吼）、`CastV2MaChao`、`CastV2ZhangLiao` 及各自甲/乙觉醒与路线金/红词条**
- [ ] **Step 4: 运行 `Run-EndlessV2Tests.ps1` 确认全部 24 招、8 路觉醒与前线化断言全绿**

---

### Task 2.2：气劲近战组 B（典韦前线化、夏侯惇前线警戒、孙策、甘宁）0 阶 + 24 招可视化（接入 `EffectsRelief` 稳守帅位）+ 觉醒与金红词条

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`（补绘夏侯惇前线红色盾影警戒带）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 为典韦(7)、夏侯惇(8)、孙策(11)、甘宁(13)编写 24 招逐一可观测测试 + 典韦/夏侯惇置于第 5 席仍可在 2.5s 内首击前排的防发呆测试**
- [ ] **Step 2: 跑测试确认失败**
- [ ] **Step 3: 实现 `CastV2DianWei`（前线敌群密度叠狂意+突阵旋击）、`CastV2XiahouDun`（道路咽喉前线警戒带+越线反震）、`CastV2SunCe`（默认自带轻量推兵+6 招显性强化）、`CastV2GanNing`（水影多跳+挂铃连爆）及各自甲/乙觉醒与路线金/红词条**
- [ ] **Step 4: 运行 `Run-EndlessV2Tests.ps1` 确认全部通过**

---

### Task 2.3：远策组（司马懿、郭嘉、陆逊、孙尚香）0 阶 + 24 招可视化 + 觉醒与金红词条

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 为司马懿(9)、郭嘉(10)、陆逊(12)、孙尚香(14)编写 24 招逐一可观测测试（含司马懿双印/紫电链/亡魂迁印/幽影落剑、郭嘉冰锥/冰雾/霜刃、陆逊双火/火线/火莲、孙尚香弹跳/子母/双炮/追踪弹）**
- [ ] **Step 2: 跑测试确认失败**
- [ ] **Step 3: 实现 `CastV2SimaYi`、`CastV2GuoJia`、`CastV2LuXun`、`CastV2SunShangxiang` 及各自甲/乙觉醒与路线金/红词条（确保所有远策技能事件均携带 `FromHeroSeat`，供表现层从武将本体拉出弹道）**
- [ ] **Step 4: 运行 `Run-EndlessV2Tests.ps1` 确认全 15 将 90 招 + 30 路觉醒 + 全部绝世红卡 100% 通过**

---

### Task 2.4：8 组双将联动接入规则 8 与场内双色光束演出

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 编写规则 8 下全部 8 组双将联动的窗口、冷却、非递归防连锁及自然触发率测试**
- [ ] **Step 2: 将既有 `EndlessSynergy` 8 组联动接入 `BattleSession.EndlessV2.cs` 伤害管线（保留非递归护栏），并在 `EndlessStage.V2Feel.cs` 绘制双将间 `0.45s` 双色水墨光束连线 + 双方底栏将印同亮 + 落点联动大字（减闪模式下隐藏光束、保留文字与将印提示）**
- [ ] **Step 3: 运行 `Run-EndlessV2Tests.ps1` 确认 8 组联动单测与自然触发率全部 ≥75%**

---

### Task 2.5：百局多策略 30 Hz 模拟审计与 `v2.0-rc1` 数值冻结

**Files:**
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`（新增 `--audit` 批量审计入口）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（冻结 `V2CombatRevision = V2CombatRevisionRc1` (`3`) / `"v2.0-rc1"`，同时保留 `rev=1` 与 `rev=2` 兼容分支）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`（按模拟结果校准参数）

- [ ] **Step 1: 跑主批种子 `1～60` × 4 种策略（共 240 局）**
  - 策略 A：`NoRefresh`（稳健有钱就买、不点付费重抽）
  - 策略 B：`SmartReroll`（善用免费首刷 + 全普卡时重抽赌珍贵/绝世 + 合理锁卡）
  - 策略 C：`FocusCarry`（始终聚焦主 C 追高阶品质）
  - 策略 D：`MixRandom`（甲乙混搭随机选招）
- [ ] **Step 2: 按 `docs/engineering/endless-v2-design.md` 5.3 节 5 条量化门槛核验并微调**：
  - 首觉醒中位 `9～14` 波；全队觉醒中位 `24～31` 波；
  - 城破中位 `45～58` 波（1× 模拟时长 `12～18 分钟`）；
  - `SmartReroll` 相对 `NoRefresh` 中位波次提升 `+4 ～ +10` 波（验证重抽真实正收益）；
  - 精锐+Boss 末击占比 `45% ～ 65%`（验证无小怪/Boss 数值割裂）；
  - 15 将任意席位组合无明显“后排废位”（第 5 席极差中位 `<= 5` 波）；
  - 8 组双将联动自然成型满 6 波有效触发率全部 `>= 75%`。
- [ ] **Step 3: 冻结 `v2.0-rc1` 参数后，用全新未参与调参的留出批种子 `101～160` 复跑 240 局验证泛化，输出主批与留出批分表 CSV 至 `.planning/endless-v2/audit/`；随后跑通三尺寸 `EndlessV2` UI 检查（含截图 `read_file` 目视确认定位标签与新将特效）并打出独立目录的 Phase 2 Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '1', '60')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '101', '160')
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p2-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 主批与留出批全部落入验收目标区间（尤其核验“带破将强武将/破将卡 vs 纯清兵阵容”在 Boss 波的显著差异，以及小怪末击 `35%～55%` / 精锐+Boss 末击 `45%～65%` 的健康占比）；严禁针对留出批偷改参数；三尺寸 UI 检查与 Phase 2 Windows 试玩包均退出码 `0`。

---

## 五、Phase 3：`v2.0-rc2` 四档立招与陡峭难度校准 + 全员 15 将喊招配音与音画阶梯拉满

### Task 3.0：`v2.0-rc2`（修订 4）——未觉醒立招接入四档品质、收紧金红概率与防双红、三段陡峭曲线与军功收紧

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（新增 `V2CombatRevisionRc2 = 4` / `V2ConfigVersionRc2 = "v2.0-rc2"` 设为默认，完整保留 `rev=1/2/3` 及规则 1～7 兼容分支）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（新增 `ShopTierWeightsRc2` 千分比表、`PityGoldThresholdRc2 = 7`、`PityRedThresholdRc2 = 24`、`StudyPriceTiersRc2 = { 100, 160, 240, 330, 420 }`、立招四档附加属性常量表）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`（`rev >= 4` 取消未觉醒立招固定 `BasicSkill` 无品质特例，改为走同一套 `RollQuality` + 四档色框 + 统一 7/24 保底；强制单轮 3 槽**至多 1 张绝世红卡、至多 2 张珍贵金卡**；购入高品立招时除学会招式外永久累加对应品质属性：`Rare +12%攻`、`Precious +24%攻/+12%速`、`Mythic +38%攻/+18%速/+10%暴`；清波固定军饷收紧为 `min(75, 16 + round(w * 1.8))`）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`（`rev >= 4` 实施三段陡峭加速曲线：`1～6 波 ×1.145`、`7～18 波 ×1.195`、`19+ 波 ×1.215`；移速系数微升为 `1.30f * min(1.45f, 1.0f + 0.011f * (w - 1))`；新增每波敌军平均最大推进深度统计 `V2AvgEnemyPeakProgress` 供审计压线检测）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs`（更新顶部概率条显示一位小数如 `珍4.5% 绝0.5%`、立招卡面同时渲染「立招」角标 + 四档品质色框与附带属性行）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc2QualityBasicAndSteepCurve` 失败测试**
  - 断言 `rev=4` 未觉醒武将刷出的立招卡 `Quality` 均在 `Common..Mythic` 四档内（不再出现无品质 `BasicSkill`），买下珍贵金立招同时学会招式并增加 `+24% 攻 / +12% 速`，买下绝世红立招增加 `+38% 攻 / +18% 速 / +10% 暴`；
  - 断言 10,000 次连续抽牌统计中，5 阶军帐单槽绝世出率严格贴近 `4%`（误差 `<= 1.2%`），珍贵贴近 `16%`；**严禁任何单轮出现 `>= 2` 张绝世红卡或 `>= 3` 张珍贵金卡**；
  - 断言双保底阈值为 `7 / 24`（立招与精进共享计数）；研习价格五档为 `100/160/240/330/420`；清波军饷封顶 `75`（无损 `90`）；
  - 断言三段陡峭曲线：`WaveHp(12) / WaveHp(6) >= 2.85f`，`WaveHp(24) / WaveHp(18) >= 3.10f`；保留 `rev=1/2/3` 旧修订断言不退化。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实施 Task 3.0 全部改动，并跑主批 `1～60` + 留出批 `101～160` 模拟验证（重点验收第 10～30 波敌军中位推进深度落在 `25%～65%`，确认消灭“堵在出怪口发呆”且重抽正收益稳定 `+5～+12` 波）**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '1', '60')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '101', '160')
```
Expected: 全部单元测试与主批/留出批门槛（含压线深度 `25%～65%`）全部达标。

---

### Task 3.1：毛笔书法喊招条与四级脚底光环/特效密度进化

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 在 `EndlessStage.V2Feel.cs` 实现毛笔书法喊招条组件（`SpawnV2Callout`）**
  - 仅在觉醒变身、绝世红卡触发、双将联动、觉醒终结技时触发；
  - 单将冷却 `7.0s`，全局同屏最多 `2` 条（高优先级覆盖低优先级：觉醒变身 > 绝世/联动 > 招牌大招）；
  - 武将身侧斜向滑入 `0.12s` + 停留 `0.40s` + 淡出 `0.15s`，不遮挡敌军道路与血条。
- [ ] **Step 2: 实现四级脚底光环升格与招式尺度进化**
  - 按 `HeroV2Stats.QualityBuyCount` 与 `MythicCount` 自动切环色：青(`0..4`) → 紫(`5..11`) → 鎏金旋转(`12..19`) → 赤金双环(`>=20` 或持有绝世红卡)；
  - 同步将刀光/弹道/爆环宽度乘以对应档位视觉缩放系数（`1.00× / 1.12× / 1.24× / 1.35×`）。
- [ ] **Step 3: 接入 `UiEndlessV2Checks.cs` 截取毛笔喊招条与四级环色对比图并用 `read_file` 目视确认无裁切遮挡**

---

### Task 3.2：全员 15 将古风喊招配音补齐与 `catalog.json` 注册

**Files:**
- Create: `UnityGame/Assets/Resources/Audio/Voice/vo_hero_<id>.wav`（补齐剩余 12 将）与 `vo_ult_<id>.wav`（全 15 将大招喊招）
- Modify: `UnityGame/Assets/Resources/Audio/catalog.json`

- [ ] **Step 1: 严格按以下 15 将台词规范准备配音素材（Mono/Stereo 44.1kHz PCM WAV，峰值归一化 `-1 dBFS`，单条时长 `0.8s ～ 1.8s` 干脆利落）**

| 武将 ID | 登场语音 (`vo_hero_<id>`) | 觉醒/大招喊招 (`vo_ult_<id>`) |
| :--- | :--- | :--- |
| `guan_yu` | *(复用现有 `vo_hero_guan_yu.wav`)* | 「青龙偃月，斩！」 |
| `zhao_yun` | 「常山赵子龙在此！」 | 「七进七出，破阵！」 |
| `zhou_yu` | *(复用现有 `vo_hero_zhou_yu.wav`)* | 「东风既起，烈火焚江！」 |
| `zhang_fei` | *(复用现有 `vo_hero_zhang_fei.wav`)* | 「燕人张翼德在此，吼！」 |
| `ma_chao` | 「西凉铁骑，踏平敌阵！」 | 「铁骑冲锋，所向披靡！」 |
| `huang_zhong` | 「老夫一箭，百步穿杨！」 | 「满弓落星，万箭齐发！」 |
| `zhang_liao` | 「张文远领兵截杀！」 | 「威震逍遥津！」 |
| `dian_wei` | 「古之恶来，谁敢近身！」 | 「双戟狂旋，统统碾碎！」 |
| `xiahou_dun` | 「拔矢啖睛，敢越雷池！」 | 「刚烈重盾，给我退下！」 |
| `sima_yi` | 「鹰顾狼视，早入彀中。」 | 「十面埋伏，收网！」 |
| `guo_jia` | 「奇谋已定，请君入瓮。」 | 「千里冰封，碎玉惊雷！」 |
| `sun_ce` | 「江东小霸王来也！」 | 「横江破阵，霸王冲杀！」 |
| `lu_xun` | 「火攻连营，势不可挡。」 | 「火烧连营，寸草不留！」 |
| `gan_ning` | 「锦帆游侠，夜袭敌营！」 | 「百骑劫营，铃响索命！」 |
| `sun_shangxiang` | 「看本小姐的连珠炮！」 | 「枭姬齐发，一炮定音！」 |

> **环境降级规则（诚实透明）**：优先使用本机已配置的语音合成/TTS 工具（如 Gemini TTS / 本地合法音频脚本）批量生成并试听筛选，再将 WAV 放进 `UnityGame/Assets/Resources/Audio/Voice/` 并注册 `catalog.json`；若当前执行环境无 TTS 网络/密钥权限，先在 `catalog.json` 完整预留 `voice.ult.<id>` 映射与安全回退（无文件时自动回退至对应兵器重音效，绝不报错），并在最终验收报告中**如实将 12 将新增语音标为「待补录/未验」**，严禁造假或用空白静音文件冒充。

- [ ] **Step 2: 在 `catalog.json` 注册所有新 `voice.hero.<id>`、`voice.ult.<id>`、`sfx.v2.card.gold`、`sfx.v2.card.red`、`sfx.v2.crit` 条目并跑音频校验**

Run:
```powershell
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p3-audio-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
```
Expected: `AudioRegressions` 退出码 `0`。

---

### Task 3.3：`GameAudio.cs` 音高微随机、开箱爆音与语音优先级门控

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/GameAudio.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/AudioVoicePool.cs`（为 `Play` 扩展可选 `float pitch = 1f` 扰动参数）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs` & `EndlessStage.V2Feel.cs`

- [ ] **Step 1: 为常规战斗音效池增加 `±6%` 确定性/轻随机 `pitch` 扰动，消除高频攻速下的机械打铁味**
- [ ] **Step 2: 接入暴击/斩杀低频重击音层，以及抽卡出珍贵金（`sfx.v2.card.gold`）/绝世红（`sfx.v2.card.red`）清脆开箱爆音**
- [ ] **Step 3: 在 `GameAudio.cs` 单通道 `voice(1)` 增加 V2 优先级门控（觉醒变身 `95` > 敌将警告 `90` > 绝世/大招喊招 `84`，大招全局冷却 `4.5s` 防叠吵）**
- [ ] **Step 4: 重跑全量回归、音频专项与三尺寸 `EndlessV2` UI 检查（目视核验全 15 将 `V2Base` 新立绘、四档立招卡面、毛笔喊招条与四级脚底光环），并打出独立目录的 Phase 3 (`v2.0-rc2`) Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p3-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；Windows 试玩包无图形冒烟启动 `RUNNING_OK`；汇报模拟压线数据、音频实装/降级项与新试玩包路径。

---

## 五.五、Phase 3.5：`v2.0-rc3`（修订 5）兵海与 Boss 曲线重构 + 专属手绘大招 `Signature.png` + 无边框水墨题字 + 全量文案与卡面精修

> 针对 Phase 3 (`v2.0-rc2`) 真实试玩与 240 局审计暴露的四大问题一次性根治：① 兵量偏少且排队稀疏（推进深度仅 ~21%）；② `19+ 波 ×1.215` 指数悬崖叠加经济过紧导致 30 波吕布飙到 33.2 万血、45% 局数卡死；③ 喊招条为纯黑硬边矩形方块且仓库现成 15 将 45 格 `Signature.png` 顶级手绘特效未接入；④ 研习卡缺结构化高亮数字、含“扩频”缩写，且觉醒弹窗与招募卡仍在复用 V1 旧黑话与过时站位说明。

### Task 3.4：`v2.0-rc3`（修订 5）——双排紧阵兵海、四段平滑防悬崖曲线、经济松绑与 `MythicRouteApex` 完整实装

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（新增 `V2CombatRevisionRc3 = 5` / `V2ConfigVersionRc3 = "v2.0-rc3"` 设为默认；完整保留 `rev=1..4` 与规则 1～7 兼容）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（新增 `StudyPriceTiersRc3 = { 100, 140, 190, 240, 280 }`；`WaveRewardGold` 在 `rev >= 5` 改为 `min(105, 22 + round(w * 2.8))`）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`（`StudyPrice` 在 `rev >= 5` 切用 `StudyPriceTiersRc3`，保留四档立招与 7/24 保底及单轮至多 1 红/2 金约束）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc3SwarmAndBossCurve` 失败测试**
  - 断言 `EndlessDraft.V2CombatRevision == 5`、`ConfigVersionFor(8, 5) == "v2.0-rc3"`，且 `rev=1..4` 全部向后兼容不退化；
  - 断言第 1 波人数 `== 36`、第 10 波 `== 68`、第 20 波 `== 96`、第 30 波 `== 116`、第 40 波封顶 `124`；且每波存在 `>= 2` 个并行错开 `<= 0.15s` 的紧阵组，普通兵组 `Interval <= 0.20f`；
  - 断言四段平滑曲线：第 1 波步兵 `165 ± 2` 血；第 30 波步兵 `10,000..12,000` 血，第 30 波吕布倍率 `== 12.5f`、血量落在 `125,000..148,000` 区间（彻底告别 33 万铁板墙）；第 36 波 Boss 血量 `>= 340,000`（后期仍有明确极限压力）；
  - 断言经济：`rev >= 5` 研习五档价 `100/140/190/240/280`，清波固定军饷封顶 `105`（无损 `126`），击杀普通/弓/盾/骑统一 `1` 军功、精锐 `6`、Boss `70`；
  - 断言 `MythicRouteApex` 实际生效：甲路觉醒持有终极奥义时每第 2 击触发大招（`AttackCounter % 2 == 0`），乙路觉醒持有终极奥义时大招强制必定暴击（`forceCrit = true`）。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实现 Task 3.4 全部领域层改动**
  1. **四段平滑血量与移速公式（`rev >= 5`）**：
     - `baseWaveHp`：
       - `w <= 6`：`1.25f * Pow(1.155f, w - 1)`
       - `w <= 18`：`1.25f * Pow(1.155f, 5) * Pow(1.168f, w - 6)`
       - `w <= 30`：`1.25f * Pow(1.155f, 5) * Pow(1.168f, 12) * Pow(1.142f, w - 18)`
       - `w >= 31`：`1.25f * Pow(1.155f, 5) * Pow(1.168f, 12) * Pow(1.142f, 12) * Pow(1.170f, w - 30)`
     - `speedScale = 1.28f * Min(1.42f, 1.0f + 0.010f * (w - 1))`；
     - `eliteMul`：`w <= 30 ? 3.40f : Min(4.20f, 3.40f + (w - 30) * 0.04f)`；
     - `bossMul`：`w <= 6 ? 9.5f : (w <= 18 ? 9.5f + (w - 6) * (1.8f / 12f) : (w <= 30 ? 11.3f + (w - 18) * (1.2f / 12f) : Min(15.0f, 12.5f + (w - 30) * 0.14f)))`。
  2. **双排紧阵兵海分队（`rev >= 5`）**：
     - 总人数：`w <= 10` 为 `36 + Round((w - 1) * 32 / 9.0)`；`w <= 20` 为 `68 + Round((w - 10) * 28 / 10.0)`；`w <= 30` 为 `96 + Round((w - 20) * 20 / 10.0)`；`w > 30` 为 `Min(124, 116 + (w - 30))`；
     - 精锐数量：`w <= 10` 为 `0`；`w <= 24` 为 `Min(5, 2 + (w - 11) / 5)`；`w >= 25` 为 `Min(8, 5 + (w - 25) / 6)`；
     - 将余下小兵拆为 **前后两波紧阵波峰**（前阵再拆左右双排 `Delay = 0.0f` 与 `Delay = 0.08f` 并行出兵，`Interval = 0.16f～0.20f`；后阵在 `Delay = 2.10f` 与 `Delay = 2.18f` 接力压上；精锐随中阵 `Delay = 1.45f` 居中压阵；Boss 在 `Delay = 2.20f` 登场），确保战场上持续翻涌 15～30 名敌军。
  3. **军功防通胀与构筑松绑（`rev >= 5`）**：
     - `EndlessV2KillGold`：`rev >= 5` 普通/弓/盾/骑统一 `1`、精锐 `6`、Boss `70`；
     - `WaveRewardGold`：`rev >= 5` 固定基础 `Min(105, 22 + Round(w * 2.8))`，无损 `+20%`；
     - `StudyPriceTiersRc3 = { 100, 140, 190, 240, 280 }`。
  4. **兑现 `MythicRouteApex` 机制**：
     - 在 `CastEndlessV2` 中：`bool apexA = hs.HasMythicRouteApex && Endless.Awaken[heroId] == 1;` → `doUlt` 判定放宽为 `hs.AttackCounter == 1 || (apexA ? (hs.AttackCounter % 2 == 0) : (hs.AttackCounter % 3 == 0))`；
     - 在 15 将各自 `doUlt` 结算时：`bool apexCrit = hs.HasMythicRouteApex && Endless.Awaken[h] == 2;` → 传入 `forceCrit = existingForceCrit || apexCrit`。
- [ ] **Step 4: 跑单测与主批 `1～60` + 留出批 `101～160` 模拟验证并校准达标**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '1', '60')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '101', '160')
```
Expected（`v2.0-rc3` 硬门槛，若某项偏离仅允许在主批 `1～60` 微调曲线底数 `±0.012` 后冻结再用留出批验证）:
- `SmartReroll` 第 30 波通过率 **`>= 60%`**，中位城破 **`34 ～ 43` 波**，到 30 波累计买卡 **`25 ～ 32` 张**；
- `NoRefresh` 中位城破 **`28 ～ 35` 波**，`SmartReroll` 相对 `NoRefresh` 领先 **`+4 ～ +10` 波**；
- 第 `10 ～ 30` 波敌军中位推进深度落在 **`28% ～ 60%`**（告别出怪口秒清）；
- 精锐+Boss 末击占比 `40% ～ 65%`；旧修订 `rev=1..4` 与 `--compat` / `EndlessV13Tests` 全部全绿。

---

### Task 3.5：彻底告别“土黑框”——无边框水墨书法题字 + 全量接入 `Signature.png` 15 将 45 格专属手绘大招 + 柔和椭圆脚环与清爽飘字

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 切片并缓存 `Game/Endless/Vfx/Signature.png`（15 将 × 3 格 = 45 张真透明底手绘专属精灵）**
  - 在 `EndlessStage.V2Feel.cs` 新增 `LoadV2SignatureSprite(int heroId, int glyph)`（`heroId: 0..14, glyph: 0..2`）：
    - 加载 `Resources.Load<Texture2D>("Game/Endless/Vfx/Signature")`（`1536×1152` RGBA，8 列 × 6 行，每格 `192×192`）；
    - 按与 `EndlessStage.Signature.cs` 完全一致的格序切片：`int n = heroId * 3 + glyph; int col = n % 8; int row = 5 - (n / 8);` → `Sprite.Create(tex, new Rect(col * cellW, row * cellH, cellW, cellH), new Vector2(0.5f, 0.5f), 100f)` 并缓存；
    - 暴露只读计数 `V2LoadedSignatureSpriteCount`（验收断言 `== 45`）。
  - 扩展 `SpawnV2SpriteFx` 支持直接传入已切好的 `Sprite directSprite`（与原有 `spriteName/atlasName` 并存），并将对象池容量从 `72` 提至 `96` 防兵海大招高并发被提前顶掉。
- [ ] **Step 2: 全面重构全 15 将出招与大招特效（高辨识度、高打击感、持续时间足够肉眼看清）**
  1. **出招溯源起手闪光**：每次 `v2_attack` 在武将胸前 `fromChest` 生成一枚 `0.16s` 柔和武将色闪光（`HeroAuraGlow`，`76px` 收缩淡出），让人一眼锁定“谁出手了”；
  2. **普攻专属气劲飞行**：全部 15 将的 `v2_attack` 优先发射 `LoadV2SignatureSprite(h, 0)` 专属兵刃/法术轨迹（飞行时长提升至 **`0.22s ～ 0.28s`**，尺寸 `135～168px * fxScale`），落点叠加 `LoadV2SignatureSprite(h, 1)` 专属爆裂火花（`0.24s`）+ `EffectsRelief` 序列帧（`slash` / `slash_crimson` / `fire` / `frost` / `lightning`）；
  3. **招牌立招与觉醒大招巨幅意象**：
     - 所有 `ult_a` / `ult_b` / `mythic` 及核心立招爆发，在目标区凌空绽放 **`LoadV2SignatureSprite(h, 2)` 巨幅专属手绘大招**（尺寸 **`250px ～ 340px * fxScale`**，如关羽青龙、赵云白龙、周瑜火船、张飞猛虎、马超奔马、黄忠万箭、张辽幽影戟、典韦赤炎链戟、夏侯惇魔眼盾、司马懿紫金八卦、郭嘉玄冰扇、孙策巨浪三戟、陆逊朱雀火莲、甘宁惊涛铃、孙尚香烟花爆弹），持续 **`0.48s`**（缩放 `0.62 → 1.18`，前 25% 迅速张开、后 35% 柔和淡出），叠加 `EffectsRelief` 序列帧与柔光扩散环；
     - 觉醒大招、绝世触发、双将联动在 `!ReduceFlash` 下触发 **`3.2px` 短促命中微震屏**（`shake = Mathf.Max(shake, 3.2f)`），大幅增强出招分量感。
- [ ] **Step 3: 废除“纯黑直角框”喊招条，重写为「无边框水墨飞白题字」**
  - 删除 `SpawnV2Callout` 中的深黑不透明矩形 `bg`、左侧直角印章方块 `seal`、`DrawRectBorder` 死板框与 `±2.5°` 歪斜旋转；
  - 新视觉结构（水平 `0°` 端正、通透飘逸、绝不显土）：
    - 底层气韵拖尾：使用 `ui.LoadSprite(UiSkin.HeroAuraGlow)` 拉宽成 `360 × 94` 的深墨青/暗朱羽化雾带（低透明渐变至四周完全隐没，零任何硬边）；
    - 上下极细渐变流光丝（用 `HeroAuraGlow` 压成 `260 × 3` 居中柔和金/将色丝带，两端自然淡隐，绝不用硬直 `Line`）；
    - 顶部极简副标：`15px` 将名（如 `关羽` / `双将联动`，色值带 `0.85` 透明）；
    - 中央书法大字：`33px` `BattleTypography.Display` 鎏金/象牙白主招式名（双层柔墨描边 + 轻投影，如 `青龙过关！`、`火烧连营！`）；
    - 动效曲线：水平轻滑 `32px` 展开 `0.14s`（缩放 `0.88 → 1.04 → 1.0` 弹性落定）→ 稳停 `0.48s` → 上浮 `14px` 随风淡散 `0.20s`（总计 `0.82s`），严禁斜歪；保留单将 `7.0s` 冷却与同屏上限 `2` 条。
- [ ] **Step 4: 柔和 2.5D 椭圆脚底光环 + 清爽防挡伤害飘字**
  - `EnsureV2OuterAuraRing` 与 `UpdateV2HeroAura` 撤掉尖刺火焰图 `vfx_shockwave_gold`，改用 `ui.LoadSprite(UiSkin.NodeGlowRing)` + `UiSkin.HeroAuraGlow` 压扁为 2.5D 椭圆（`localScale = new Vector3(s, s * 0.56f, 1f)`）紧贴脚底阴影层，按四级环色（青→紫→鎏金→赤金双环）缓慢旋转呼吸，彻底不与武将衣甲打架；
  - `SpawnV2DamageNumber` 收紧普通伤害字号从 `26` 降至 **`21`**、透明度 `0.84`、描边 `1.2px` 并加大水平扇形散开避免挤成黑团；暴击金字 `36px`、绝世/斩杀红字 `46px`，主次分明且绝不遮盖大招特效。

---

### Task 3.6：研习卡 / 觉醒弹窗 / 招募卡 / 长按浮层全量文案精修与商业卡面升级

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（重写 90 招清晰量化白话说明、重写 15 将 × 2 路 = 30 条 V2 真实机制觉醒说明 `V2AwakenFocus` / `V2AwakenDesc`、新增 15 将 V2 招募提示 `V2RecruitAdvice` 与定位解释 `SpecialtyExplain`、清零“扩频”等缩写并优化路线专属/绝世词条说明）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`（立招卡将技能说明与品质加成字段分离，供 UI 独立渲染高亮胶囊条，避免挤在同一行纯白字里）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs`（研习卡叠加商业雕花九宫格 `FrameDark9Slice` + `EndlessSkillArt` 暗纹意象、富文本数字高亮、品质附加独立徽条、长按浮层全面升级显示已学立招/觉醒/破将破甲面板）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs` & `EndlessStage.cs`（规则 8 下招募卡使用 `V2RecruitAdvice` + 定位机制小字；觉醒二选一弹窗 `AwakenPanel` 在 `IsV2` 下使用 `V2AwakenFocus` + `V2AwakenDesc`，彻底脱离 V1 旧黑话）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc3CopyAndTextHygiene` 失败测试**
  - 扫描全部 90 条立招 `PlainDesc`、全部 107 条 `Affixes`、全部 30 条 `V2AwakenDesc`、全部 15 条 `V2RecruitAdvice`：
    - **严禁出现以下旧黑话或策划缩写**：`"火签"`, `"薪火"`, `"加权"`, `"藏锋"`, `"倒卷"`, `"不移"`, `"逐兔"`, `"候风"`, `"扩频"`, `"三破续刀"`, `"六破龙震"`, `"屯三签"`, `"贴近道路才能"`, `"越线后才会"`, `"相隔太远会断跳"`；
    - 断言 `V2AwakenDesc.GetLength(0) == 15 && V2AwakenDesc.GetLength(1) == 2`，每条非空且 `<= 42` 字；
    - 断言 `V2RecruitAdvice.Length == 15`，每条非空且 `<= 24` 字；
    - 断言 4 名【全能双修】武将（关羽 0 / 赵云 1 / 夏侯惇 8 / 甘宁 13）的乙路 `V2AwakenDesc` 均显式包含 `"破将"` 或 `"敌将"` 提示。
- [ ] **Step 2: 逐字落盘 V2 全量精修文案（零占位符、全部直接对应真实战斗代码）**

1. **15 将定位解释（`EndlessV2Defs.SpecialtyExplain(int heroId)`）**：
   - `BossKiller` → `"天生对敌将/精锐伤害 +35%，并附带 15% 破甲"`
   - `WaveClear` → `"大范围群攻压制，擅长速清密集兵海"`
   - `AllRounder` → `"清兵攻坚兼备；选乙路觉醒额外获 +35% 破将"`

2. **15 将 V2 专属招募提示（`EndlessV2Defs.V2RecruitAdvice`——严格匹配全员前线可达）**：
   - `0 关羽`：`"全路前排重刀横扫，乙路觉醒转攻坚破将"`
   - `1 赵云`：`"长枪贯穿前排敌群，乙路连突专克强敌"`
   - `2 周瑜`：`"火球留场持续焚烧，兵海越密清场越快"`
   - `3 张飞`：`"前线敌多自动蓄怒，满怒震吼聚怪压制"`
   - `4 马超`：`"每 3 击召西凉铁骑，沿路冲锋碾压兵潮"`
   - `5 黄忠`：`"全路贯通狙杀重箭，天生破甲专克敌将"`
   - `6 张辽`：`"优先插旗锁杀敌将，破甲爆发定点斩首"`
   - `7 典韦`：`"前线敌密速叠狂意，双戟重劈专破敌将"`
   - `8 夏侯惇`：`"前线自动立盾警戒，敌军越线即反震清排"`
   - `9 司马懿`：`"给强敌套紫金法印，累计全队伤害后引爆"`
   - `10 郭嘉`：`"寒风叠满 3 层即冻结，控住高压兵海与快骑"`
   - `11 孙策`：`"霸王枪冲阵推聚敌群，天生破甲强杀敌将"`
   - `12 陆逊`：`"火种在敌群连续弹跳，兵海密集伤害成倍增"`
   - `13 甘宁`：`"高速水影多段跳斩，乙路觉醒兼顾破将斩杀"`
   - `14 孙尚香`：`"自动锁定低血量目标，天生破将擅长收割强敌"`

3. **15 将 × 2 路 = 30 条 V2 真实觉醒说明（`EndlessV2Defs.V2AwakenFocus` 与 `V2AwakenDesc`，觉醒弹窗 `AwakenPanel` 在 `IsV2` 下强制使用）**：

| 武将 | 甲路流派短标 / V2 真实效果说明 | 乙路流派短标 / V2 真实效果说明 |
| :--- | :--- | :--- |
| **关羽** | **群战横扫** / `每3击施展大范围青龙横斩（135%威力，175宽幅），清扫整片前排` | **转职【破将强】** / `天生对敌将+35%且15%破甲；每3击锁定敌将猛斩（180%高倍率）` |
| **赵云** | **游龙清阵** / `每3击释放长坂回龙枪芒，穿透打击3名敌军（135%威力）` | **转职【破将强】** / `天生对敌将+35%且15%破甲；每3击向强敌发动4段连突（155%威力）` |
| **周瑜** | **封江控场** / `每3击释放大范围烈火封江（125%威力），令敌群减速50%达2秒` | **赤壁焚爆** / `每3击引爆高伤害赤壁鏖兵（150%威力），大幅拔高火场爆发伤害` |
| **张飞** | **当阳重震** / `每3击轰出超大范围当阳虎啸（155%威力），狠压整片兵海` | **声震破阵** / `每3击释放连环九军声波（140%威力），远近敌群全覆盖震伤` |
| **马超** | **西凉冲阵** / `每3击召西凉铁骑大范围冲杀（145%威力，210宽幅），碾碎兵海` | **铁骑强突** / `每3击发动高倍率铁骑回环重冲（160%威力），兼顾击穿精锐盾阵` |
| **黄忠** | **穿杨狙将** / `每3箭射出极高倍率穿杨金箭（175%威力，贯通5敌），专杀敌将` | **万箭清场** / `每3箭降下万箭归心齐射（125%威力，覆盖8敌），大幅补强清兵` |
| **张辽** | **逍遥斩首** / `每3击双段高伤突袭锁定强敌（175%威力），极致点杀敌将` | **八百破阵** / `每3击连续穿袭3名强敌（150%威力），应对多名精锐并进` |
| **典韦** | **恶来巨旋** / `每3击挥出超大范围赤金旋风（145%威力），兼顾清场与破将` | **辕门死斗** / `每3击锁定最强敌将狂劈（165%威力），拉满单体破将输出` |
| **夏侯惇** | **刚烈清波** / `每3击推出宽幅赤红震波（138%威力，195宽幅），稳守前线兵海` | **转职【破将强】** / `天生对敌将+35%且15%破甲；每3击怒神重砸敌将（165%高伤）` |
| **司马懿** | **鹰顾重爆** / `法印记伤倍率升至1.5倍且引爆加成45%；每3击高伤收网（190%）` | **十面法阵** / `每3击引爆广域八卦法阵（155%威力），大幅强化群体暗伤` |
| **郭嘉** | **千里冰控** / `每3击掀起200宽幅寒潮（130%威力），深度减速75%控场1.8秒` | **碎玉惊雷** / `每3击降下高倍率碎玉雷冰（150%威力），显著提升对冰冻敌输出` |
| **孙策** | **横江推阵** / `每3击发动宽幅冲锋震爆（150%威力），碾扫大群兵海与盾阵` | **霸王破将** / `每3击打出超高倍率霸王绝杀（175%威力），全力轰杀重甲敌将` |
| **陆逊** | **连营火海** / `每3击引发200宽幅火烧连营（140%威力），大面积焚尽兵潮` | **夷陵爆燃** / `每3击引爆高倍率夷陵伏火（155%威力），强化精锐与敌将伤害` |
| **甘宁** | **百骑突杀** / `每3击蓄势暴击直斩最强敌将（175%高伤），专注定点斩首` | **转职【破将强】** / `天生对敌将+35%且15%破甲；每3击锦帆夜袭强敌（150%威力）` |
| **孙尚香** | **连珠收割** / `每3击轰出220超宽核爆（150%威力），快速清扫成片残血兵海` | **一炮定音** / `每3击发射超高倍率定音重炮（185%威力），专轰敌将与重甲精锐` |

4. **清理研习卡文案缩写与统一数字高亮**：
   - 将 `MythicRouteApex` 描述从 `"甲路大招威力翻倍并扩频"` / `"乙路大招威力翻倍并必暴"` 改为：
     - 甲路：`"觉醒大招威力翻倍（×2），且触发缩短为每 2 击释放；全伤 +35%"`
     - 乙路：`"觉醒大招威力翻倍（×2）且必定暴击；全伤 +35%"`
   - 审校 90 条立招 `PlainDesc` 与 60 条路线珍贵词条，补齐标点断句，去除生涩连字与缩写（统一使用直白中文短句，如 `"横劈后反手补第2刀，造成78%伤害"`、`"齐发2枚主炮，副弹造成88%范围爆破"`；`BasicSkills.PlainDesc` 保持 `<= 24` 字以兼容 `TestV2DefsIntegrity`）；
   - 在 `EndlessStage.V2Hud.cs` 中添加轻量数字高亮辅助 `HighlightV2Numbers(string text)`（自动把 `+数字%`、`×数字`、`数字秒`、`数字名/枚/支/击/把/道` 包裹 `<color=#7BFFB8><b>...</b></color>` 并开启 `supportRichText = true`），让所有卡牌一眼扫出核心数值！
- [ ] **Step 3: 升级研习卡商业卡面与长按武将全息浮层（`EndlessStage.V2Hud.cs`）**
  1. **研习卡商业卡面**：
     - 底层使用 `UiSkin.FrameDark9Slice` 九宫格雕花框（按四档品质微调染色）+ 内部上半区铺 `cover_mountain_wash` 暗纹渐变 + 对应 `UiSkin.EndlessSkillArtPath(...)` 柔和半透明武技意象图（`alpha = 0.28f` 作氛围背景，居中仍保持清晰半身像，绝不抢戏）+ 四档品质发光边框（珍贵/绝世双层内金/赤红高光）；
     - 卡片中下区清晰三段排布：① **招式/词条标题** → ② **带亮绿高亮数字的清晰效果说明** → ③ 若为稀/珍/绝品质立招，独立渲染一行**高亮小胶囊徽条**（如 `珍贵附加：攻击 +24% · 攻速 +12%`），不再混在同一段白字里；
  2. **招募卡升级（`EndlessStage.Choices.cs`）**：
     - 在 `IsV2` 下，把 `【破将强】` / `【清兵强】` / `【全能双修】` 标签的机制解释（`SpecialtyExplain`）与 `V2RecruitAdvice` 清晰排入卡片，彻底替换旧版过时 `RecruitAdvice`（典韦不再显示“近战半径175/贴近道路才能输出”）；
  3. **长按武将浮层升级（`RefreshV2Inspect`）**：
     - 展示 3 行清晰可读信息：
       - 第 1 行：`定位 + 觉醒路线 + 总伤害与占比`；
       - 第 2 行：`攻 +X% · 速 +X% · 暴 X% · 破将 +X% · 破甲 X%`（包含天生破将被动，玩家一眼知道自己够不够打 30 波 Boss！）；
       - 第 3 行：`已学立招：回马反劈 / 巨刃横江 / 破阵青雷 · 精进 N 次 · 绝世 M 张`。
- [ ] **Step 4: 跑通 `Run-EndlessV2Tests.ps1` 确认文案卫生测试与全部领域测试全绿**

---

### Task 3.7：Phase 3.5 (`v2.0-rc3`) 全量回归、三尺寸目视审查与独立 Windows 试玩包交付

- [ ] **Step 1: 在 `UiEndlessV2Checks.cs` 增加 `v2.0-rc3` 专项视觉断言**
  - 断言 `V2LoadedSignatureSpriteCount == 45`；
  - 断言战斗中实际触发了 `Signature.png` 专属大招特效、无边框书法题字（`V2CalloutSpawnCount > 0`）、新兵海规模；
  - 截取 `1920×1080`、`1920×1200`、`2400×1080` 全套图（开局选将含新定位说明、研习军帐商业雕花四档卡面与富文本高亮、觉醒二选一新白话说明、战斗中专属 `Signature` 大招 + 无边框书法题字 + 2.5D 椭圆光环 + 兵海画面），全部用 `read_file` 目视审查确认零遮挡、零裁切、零土黑框。
- [ ] **Step 2: 串行执行全量回归并打出独立目录的 Phase 3.5 (`v2.0-rc3`) Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-FeedbackTests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate
python tools/build_meta_content.py --verify-only
python tools/build_game_content.py --verify-only
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p35-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；Windows 试玩包冒烟 `RUNNING_OK` 并计算 SHA-256；记录进 `.planning/endless-v2/progress.md`，汇总模拟 30 波通过率/压线深度、关键截图路径与新试玩包路径交付用户试玩。

---

## 五.六、Phase 3.6：`v2.0-rc4`（修订 6）单体破将与兵海重构 + 小怪降金/Boss 高赏 + 平缓红金概率与红卡轮转 + 特效瘦身 + 长按全息浮层修复

> 针对 Phase 3.5 (`v2.0-rc3`) 真实试玩反馈与 240 局审计（`medPeak` 仅 `5.2%～11.3%`、`SmartReroll` 买卡 41 次溢出）一次性精准根治：① 15 将里 14 人全员大圈 AOE + 强减速导致小怪堵在 5% 出怪口被瞬秒；② 小怪偏脆偏少且单杀军功泛滥，而 Boss 击杀赏金偏平；③ 觉醒后 `Signature[h,2]` 最大达 `459px` 且叠双层不透明贴图完全盖住小兵和 Boss；④ 1→5 阶金红概率差距高达 8 倍且红卡可连砸同一名武将；⑤ `ShowInspect` 未写 V2 分支，导致长按武将误显旧版 `0阶 / 尚未研习武技` 并截断属性行。

### Task 3.8：`v2.0-rc4`（修订 6）——方案 A 平缓微升概率、6/18 双保底与绝世红卡全队轮转（`V2MythicCycleMask`）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（新增 `V2CombatRevisionRc4 = 6` / `V2ConfigVersionRc4 = "v2.0-rc4"` 设为默认，保留 `rev=1..5` 与规则 1～7 兼容）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessSave.cs`（在 `EndlessCheckpoint` 末尾追加可选校验字段 `public int V2MythicCycleMask;`；旧档缺省为 `0`）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`（在规则 8 断点生成与恢复校验中同步校验 `V2MythicCycleMask`）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（新增 `ShopTierWeightsRc4` 千分比表、`PityGoldThresholdRc4 = 6`、`PityRedThresholdRc4 = 18`）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc4FlatProbAndMythicRotation` 失败测试**
  - 断言 `EndlessDraft.V2CombatRevision == 6`、`ConfigVersionFor(8, 6) == "v2.0-rc4"`，且 `rev=1..5` 全兼容；
  - 断言 `ShopTierWeightsRc4` 5 行千分比之和均为 `1000`，1 阶为 `{ 580, 300, 100, 20 }`、5 阶为 `{ 460, 340, 160, 40 }`；`rev >= 6` 下双保底阈值为 `6 / 18`；
  - **红卡全队轮转断言**：5 名在场武将连续刷牌直至累计出现 `5` 张绝世红卡，这 `5` 张绝世红卡对应的 `HeroId` 必须**精确覆盖全部 5 名在场武将各 1 次（无任何一人出现 2 次、无任何一人挂零）**；紧接着第 `6～10` 张红卡同样覆盖全部 5 名在场武将各 1 次；
  - **聚焦主将兼容性断言**：设定 `FocusHero = h0` 后连续刷牌出现 5 次红卡，每一次刷牌槽 `0` 的 `HeroId` 仍严格等于 `h0`（聚焦铁律零破坏），且 5 次红卡仍均匀覆盖 5 名不同武将；
  - 断点严校验断言：篡改 `V2MythicCycleMask` 后冷启恢复被拒绝。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实现平缓概率表与确定性红卡全队轮转算法**
  1. `EndlessV2Defs.cs` 新增：
     ```csharp
     public const int PityGoldThresholdRc4 = 6;
     public const int PityRedThresholdRc4 = 18;
     public static readonly int[,] ShopTierWeightsRc4 = {
         { 580, 300, 100, 20 },
         { 550, 310, 115, 25 },
         { 520, 320, 130, 30 },
         { 490, 330, 145, 35 },
         { 460, 340, 160, 40 }
     };
     ```
     并在 `GetShopWeightPerMille` 与 `RollQuality` 中为 `combatRevision >= EndlessDraft.V2CombatRevisionRc4` 路由至 `ShopTierWeightsRc4`；`ActiveGoldPityThreshold` / `ActiveRedPityThreshold` 在 `rev >= 6` 返回 `6 / 18`。
  2. `EndlessV2Economy.cs` 新增 `public int MythicCycleMask;` 与确定性轮转逻辑（在 `DealOffers` 完成 3 槽初始品质 Roll 与单轮至多 1 红/2 金裁剪后、正式 `BuildBasicOffer`/`BuildQualityOffer` 之前执行，仅 `rev >= 6` 启用）：
     - 查找本轮未锁定槽位中是否存在 `q[s] == EndlessV2Quality.Mythic` 的槽 `mythicSlot`；
     - 若存在：
       - 计算所有在场武将中「本轮未出过红卡」的集合 `unseen`（即 `(MythicCycleMask & (1 << h)) == 0`）；
       - 若 `unseen.Count == 0`（全员已轮完一圈），先清除在场武将对应位（`for each h in Roster: MythicCycleMask &= ~(1 << h)`）并重新填满 `unseen`；
       - 情况 A：若 `assigned[mythicSlot]` 已在 `unseen` 中 → 直接保留，标记 `MythicCycleMask |= (1 << assigned[mythicSlot])`；
       - 情况 B：若 `assigned[mythicSlot]` 不在 `unseen` 中 → 先检查另两个未锁定槽里有没有某槽 `other` 满足 `assigned[other]` 在 `unseen` 中；若有，则**交换两槽品质 `q[mythicSlot]` 与 `q[other]`**（不改动 `assigned[]`，完全保护槽 0 聚焦主将），并标记 `MythicCycleMask |= (1 << assigned[other])`；
       - 情况 C：若本轮未锁定 3 槽上的武将都已出过红卡（但 `unseen` 非空，例如 5 人上阵）→ 找一个**非锁定且非聚焦槽** `targetSlot`（若不存在则回退 `mythicSlot`），用 `CardRng` 从 `unseen` 中选一名武将 `pick` 替换 `assigned[targetSlot] = pick`，将 `Mythic` 品质交换给 `targetSlot`，并标记 `MythicCycleMask |= (1 << pick)`。
- [ ] **Step 4: 跑通 `Run-EndlessV2Tests.ps1` 与 `--compat` 确认全绿**

---

### Task 3.9：单体破将 vs 群攻清兵严格分工 + 前排减速柔化 + 兵海再扩容 + 小怪翻倍强/锁 Boss 甜点 + 小怪降金/Boss 高赏

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.cs`（在 `Kill` 的 V2 击杀发钱入口路由确定性计数器 `V2ResolveKillGold(EnemyDefinition def)`）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（`WaveRewardGold` 在 `rev >= 6` 设为 `min(105, 24 + round(w * 2.7))`）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc4SingleTargetAndSwarmEconomy` 失败测试**
  - **破将强单点收敛断言**：构造密集 12 名敌兵站同一点，`rev=6` 下 0 阶典韦/张辽/孙策/黄忠普攻单次命中敌数严格 `<= 2`、0 阶司马懿 `== 1`、0 阶孙尚香 `<= 3`；同时验证 `【清兵强】`（周瑜/张飞/郭嘉/马超）仍能命中大片敌群；
  - **减速柔化断言**：`rev >= 6` 下通过 `ApplyV2Slow` 施加的常规减速时长 `<= 1.1f`、减速系数 `>= 0.70f`；郭嘉 3 层冻结持续 `0.85f` 且同敌解冻后 `3.0s` 内不会二次被冻；
  - **兵海扩容 + 强小怪稳 Boss 断言**：第 1 波 `48` 人（步兵 `269 ± 3` 血）、第 10 波 `88` 人、第 20 波 `124` 人、第 30 波 `148` 人（步兵 `21,500..23,500` 血、吕布倍率 `6.7f`、血量落在 `142,000..158,000` 甜点区间）；
  - **小怪降金 / Boss 高赏断言**：`rev >= 6` 击杀 6 名步兵精确得 `2` 军功（每 3 杀 1 金），击杀 4 名盾兵精确得 `2` 军功（每 2 杀 1 金），击杀 1 名精锐得 `5` 军功，第 6/18/30 波击杀 Boss 精确得 `144 / 192 / 240` 军功。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实施 Task 3.9 全部战斗与波次重构（所有改动严控在 `rev >= 6` 分支内，保留 `rev=1..5` 原样）**
  1. **6 名 `【破将强】` 单点 / 小目标上限收敛（`rev >= 6`）**：
     - 新增轻量辅助 `bool rc4 = Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc4;` 与按距离取最近 `maxTargets` 个存活敌人的确定性选择器 `FindV2NearestTargets(Point2 center, float radius, int maxTargets, EnemyUnit primary)`（`primary` 必占首席，其余按距 `center` 升序补足至 `maxTargets`）；
     - **黄忠（5）**：0 阶普攻保持穿 `2` 敌（穿杨 `+2` 上限 4）；爆裂火箭在 `rc4` 缩至 `72px` 且 `maxTargets = 4`；天降箭雨 `maxTargets = 5`；大招甲路穿 `5` 敌（单点倍率提至 `1.90f`）、乙路 `8` 敌；
     - **张辽（6）**：`rc4` 普攻 `v2.liao.slash` 用 `FindV2NearestTargets(at, 64f * area, 2, strong)`（倍率提至 `1.10f`，旗主 `1.40f`）；双翼突袭限 `2` 敌；月牙扫尾 `95px` 限 `4` 敌；大招点杀 `2～3` 强敌；
     - **典韦（7）**：`rc4` 普攻 `v2.dian.halberd` 用 `FindV2NearestTargets(at, 66f * area, 2, target)`（倍率提至 `1.12f`）；狂风巨旋缩至 `95px` 限 `4` 敌；飞戟限 `3` 敌；大招甲路 `maxTargets = 5`、乙路独守辕门对 `strong` 连续 `3` 段单点重斩（每段 `0.78f`）；
     - **孙策（11）**：`rc4` 普攻 `v2.sunce.thrust` 用 `FindV2NearestTargets(at, 66f * area, 2, target)`（倍率提至 `1.12f`）；连环撞击/急停裂地/惊涛江浪半径缩至 `92～105px` 且 `maxTargets = 4`；大招甲路 `maxTargets = 5`、乙路 `maxTargets = 2`（倍率 `1.95f`）；
     - **司马懿（9）**：普攻保持单体（倍率提至 `1.12f`）；法印引爆在 `rc4` 缩至 `82px` 限 `3` 敌（扩圈 `108px` 限 `5` 敌）；大招甲路限 `2` 敌（倍率 `2.10f`）、乙路限 `5` 敌；
     - **孙尚香（14）**：`rc4` 普攻爆弹半径缩至 `66px` 且 `maxTargets = 3`（主目标倍率提至 `1.16f`，残血 `1.45f`；残血核爆 `98px` 限 `5` 敌）；弹跳/双炮限 `3` 敌；子母分裂每小弹限 `1` 敌；大招乙路一炮定音半径 `88px` 限 `3` 敌（倍率 `2.05f`），甲路 `maxTargets = 5`。
  2. **前排减速柔化防堵出怪口（`rev >= 6`）**：
     - 在 `BattleSession.EndlessV2.cs` 统一封装 `V2ApplySlow(EnemyUnit e, float dur, float factor)`：当 `rc4` 时将常规减速钳制为 `dur = Math.Min(1.1f, dur)`、`factor = Math.Max(0.70f, factor)`；
     - 郭嘉 3 层冻结新增 `V2FrostState.ImmuneUntil`：`rc4` 下冻结时长 `0.85f`（`factor = 0.08f`），解冻后设置 `ImmuneUntil = Time + 3.0f` 防出怪口无限永冻叠怪。
  3. **兵海三峰扩容 + 强小怪稳 Boss 曲线（`rev >= 6`）**：
     - 基准步兵血量：`V2ApplyEnemyUnitStats` 在 `rev >= 6` 使用 **`210f`**；
     - 四段曲线：`1～6 波 1.28f * Pow(1.170f, w - 1)`、`7～18 波 ×1.176f`、`19～30 波 ×1.152f`、`31+ 波 ×1.178f`；
     - 移速：`1.32f * Min(1.44f, 1.0f + 0.010f * (w - 1))`；
     - 兵种倍率：盾 `1.60×`、精锐 `2.65× → 3.30×`、Boss **`5.8×`（W6）→ `6.5×`（W18）→ `6.7×`（W30）→ `8.2×`（封顶）**；
     - 总人数：`w <= 10` 为 `48 + Round((w - 1) * 40 / 9.0)`；`w <= 20` 为 `88 + Round((w - 10) * 36 / 10.0)`；`w <= 30` 为 `124 + Round((w - 20) * 24 / 10.0)`；`w > 30` 为 `Min(156, 148 + (w - 30))`；拆成 **3 轮双排波峰**（`Delay = 0.0/0.12`、`2.30/2.42`、`4.60/4.72`，单队 `Interval = 0.16f～0.20f`；精锐于 `1.60s` 与 `3.90s` 混编推进；Boss 于 `2.50s` 压阵）。
  4. **小怪降金 + Boss 高赏（`rev >= 6`）**：
     - 新增确定性字段 `v2WeakKillCounter`、`v2MedKillCounter` 与 `V2ResolveKillGold(EnemyDefinition def)`：
       - `def.IsBoss` → `120 + 4 * Math.Max(1, CurrentWave)`；
       - `def.Id == "elite"` → `5`；
       - `def.Id == "shield" || def.Id == "cavalry"` → `v2MedKillCounter++`，每逢 `v2MedKillCounter % 2 == 0` 返 `1`，否则 `0`；
       - 其余步/弓 → `v2WeakKillCounter++`，每逢 `v2WeakKillCounter % 3 == 0` 返 `1`，否则 `0`；
     - `WaveRewardGold` 在 `rev >= 6` 设为 `Min(105, 24 + Round(w * 2.7))`（无损 `+20%`）。
- [ ] **Step 4: 跑单测与主批 `1～60` + 留出批 `101～160` 模拟并校准达标**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '1', '60')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '101', '160')
```
Expected（`v2.0-rc4` 硬门槛，如个别项略偏仅允许在主批微调小怪曲线底数 `±0.012` 并同步微调 `bossMul` 锁死 30 波 Boss ~14～15 万甜点，再用留出批验证）:
- 第 `10 ～ 30` 波敌军中位推进深度 **`28% ～ 60%`**（彻底告别 `5.2%` 出怪口瞬秒）；
- `SmartReroll` 第 30 波通过率 **`>= 55%`**、中位城破 **`32 ～ 40` 波**、30 波累计买卡 `22 ～ 28` 张；
- `NoRefresh` 中位城破 **`26 ～ 33` 波**，`SmartReroll` 领先 `+4 ～ +9` 波；
- 普通兵/骑/盾末击占比提升至 **`40% ～ 65%`**（小怪真正有威胁），精锐+Boss 占 `35% ～ 60%`；
- 额外单测验证：任意单开 1 名 `【破将强】`（6 将逐一测）在自动买卡策略下均能稳定通过前 4 波不暴毙。

---

### Task 3.10：特效瘦身降透压底层（绝不遮盖小兵与 Boss）+ 重写 V2 长按全息浮层 `ShowV2Inspect` 与战绩面板适配

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Economy.cs`（`HeroV2Stats.VisualEffectScale` 收紧为 `1.00f / 1.06f / 1.12f / 1.18f`）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Readouts.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.cs`（适配 `PausePanel` / `CardsOf` 在 `IsV2` 下显示真实 V2 阶数与已学技能）

- [ ] **Step 1: 特效瘦身 + 降透 + 震环下沉地面层（`EndlessStage.V2Feel.cs`）**
  - 对象池支持指定挂载层（`field` 地面层 vs `air` 空中层），或新增专用于地面震环的 `SpawnV2GroundRing(Vector2 at, float w, float h, float dur, Color tint, float s0, float s1)` 直接挂在 `field` 层（位于所有敌兵 `army` 之下，绝不遮挡敌兵与血条）；
  - **普攻 `v2_attack` 瘦身**：
    - 起手闪光缩至 `56px`（`alpha = 0.72`）；
    - `Signature[h, 0]` 气劲飞行尺寸从 `138～168px` 收紧至 **`78～96px * fxScale`**（`projH = 44～76px`），飞行 `0.20s～0.25s`，透明度 `0.84`；
    - 落点爆花改为**单层精炼**（优先 `Signature[h, 1]`，尺寸 **`72～92px * fxScale`**，`alpha = 0.76`，不再叠第二层大号不透明 `hitAtlas`）；
  - **立招与觉醒大招 `v2_effect` 瘦身**：
    - 觉醒大招 `ult_*` 的 `Signature[h, 2]` 尺寸从 `250～340px` 收紧至 **`145～185px * fxScale`**（满阶最大 `<= 218px`），**透明度 `0.74`**，持续 `0.40s`，不再叠巨型不透明 `ultAtlas`；扩散震环改用 `SpawnV2GroundRing` 放地面 `field` 层；
    - 招牌立招中的 `Signature[h, 2]`（`v2.guan.wide` 等）收紧至 **`125～155px * fxScale`**、`alpha = 0.72`、持续 `0.34s`；其余常规特效 `s1` 尺寸上限钳制在 **`115px`**、`alpha = 0.74`；
    - 地面火场 `UpdateV2FireZonesView` 火焰透明度微降至 `0.78`，火苗尺寸系数从 `0.62/0.46` 收至 `0.46/0.34`，既烧得鲜明又清楚看见火里的小怪。
- [ ] **Step 2: 彻底修复长按武将浮层——编写专属 `ShowV2Inspect(int h)` 与实时刷新 `RefreshV2Inspect(int h)`**
  - 在 `EndlessStage.Readouts.cs` 的 `ShowInspect(int h)` 开头加明确分流：`if (IsV2 && draft != null && draft.V2 != null) { ShowV2Inspect(h); return; }`；
  - `ShowV2Inspect(int h)` 构建清晰三段式不暂停浮层（宽 `620px`，高度按已学技能与绝世行数自适应，严防截断或越出屏幕）：
    1. **头部区（132px）**：头像 + 武将名 + `【破将强】`/`【清兵强】`/`【全能双修】` 定位徽章 + **真实 V2 总阶数**（`立招数 + 精进数`，如 `7阶 · 已觉醒`）+ 觉醒名称与 `EndlessV2Defs.V2AwakenDesc[h, route - 1]`（未觉醒则显示 `"立招 " + hs.BasicCount + "/3 · 学满3招免费觉醒"`）；
    2. **当前增幅区（双列网格，实时刷新）**：
       - 左列：`攻击 +X%` / `暴击率 X% · 暴伤 X%` / `对敌将/精锐 +X%`（含天生破将）
       - 右列：`攻速 +X%（X.XX秒/击）` / `范围 +X% · 冷却 -X%` / `破甲穿透 X%`（含天生破甲）
       - 若有全队光环额外亮金提示一行：`全军号令光环：攻+X% · 暴+X% · 速+X%`；下方附总伤害、伤害占比进度条与实时击破数；
    3. **已学技能与绝世清单区（逐行独立行高 `44px`，绝不挤在一起）**：
       - **已学立招**（`hs.BasicLearned[0..5]`）：逐行展示 `[招式名]`（金色）+ `PlainDesc`（亮白）；未学时写 `尚未研习立招`；
       - **已获绝世/专属强化**：逐行列出已激活的绝世红卡（`天雷震爆` / `无双连发` / `破军斩杀` / `屠龙破军` / `终极奥义`）与路线专属珍贵层数（`路线专属强化 ×N`），底部注 `累计精进 X 次 · 松开收起`；
  - 同步适配 `EndlessStage.cs` 中的 `PausePanel` 与 `CardsOf(int h)`：在 `IsV2` 下显示真实 V2 阶数与已学立招/绝世摘要，不再出现 `0阶` 与 `尚未研习武技`。

---

### Task 3.11：Phase 3.6 (`v2.0-rc4`) 全量回归、三尺寸 UI 含长按浮层目视审查与独立 Windows 试玩包交付

- [ ] **Step 1: 在 `UiEndlessV2Checks.cs` 新增 `v2.0-rc4` 专项验收与截图**
  - 断言 `VisualEffectScale <= 1.18f`；
  - 新增自动化步骤触发长按某已觉醒且有增幅+立招+绝世的武将，断言浮层激活且文本包含真实增幅百分比与已学立招名、**严禁包含 `"尚未研习武技"` 或 `"0阶"`**，并单独输出截图 `04-v2-inspect-1920x1080.png`；
  - 对 `01-opening`、`02-upgrade-panel`（核验 1 阶新概率 `普58.0% 稀30.0% 珍10.0% 绝2.0%` 与 `6/18` 保底）、`02b-awaken-panel`、`03-battle`（核验瘦身后觉醒大招不遮盖敌兵与血条）、`04-inspect`（核验长按增幅+已学立招/绝世清晰无截断）全部执行 `read_file` 逐张目视审查。
- [ ] **Step 2: 串行执行全仓库零退化回归并打出独立目录的 Phase 3.6 (`v2.0-rc4`) Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-FeedbackTests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate
python tools/build_meta_content.py --verify-only
python tools/build_game_content.py --verify-only
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p36-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；Windows 试玩包无图形冒烟启动 `RUNNING_OK` 并计算 SHA-256；更新 `.planning/endless-v2/progress.md`，汇总模拟 10～30 波推进深度、小怪/Boss 末击占比、30 波通过率、关键截图路径（含长按浮层图）与新试玩包路径交付用户试玩。

---

## 五.七、Phase 3.7：`v2.0-rc5`（修订 7）五峰长波次兵海 + 破将强锁头独立真伤重塑 + 图层隔离防小怪挡将 + 结算面板修复

> 针对 Phase 3.6 (`v2.0-rc4`) 真实试玩与城破结算截图暴露的四项精确问题彻底收口：① RC4 6 队并行最后组 `Delay=4.72s` 导致整波刷怪仅 `6～8s` 感觉过短；② `CastEndlessV2` 仍默认只打最前排小兵，且破将加成仅 `+35%` 加法稀释，导致关羽/夏侯惇/甘宁三名乙路破将合计仅打 `24.7%` 伤害且 30 波吕布根本打不过（`NoRefresh` 0% 过 30 波）；③ `GetSoldier()` 对小兵执行 `s.Root.SetAsLastSibling()` 且与武将同处 `army` 下，导致行进小兵踩在武将模型上严重遮挡；④ 城破结算页「专属贡献」列仍在读 V1 旧字段，全员显示 `命中 0`。

### Task 3.12：`v2.0-rc5`（修订 7）——五峰长纵深兵海（14.3s～16.5s 刷怪）、小怪保硬稳 Boss 与经济校准

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessDraft.cs`（新增 `V2CombatRevisionRc5 = 7` / `V2ConfigVersionRc5 = "v2.0-rc5"` 设为默认，完整保留 `rev=1..6` 与规则 1～7 兼容）
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（`WaveRewardGold` 在 `rev >= 7` 改为 `min(115, 28 + round(w * 3.0))`）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc5LongWavesAndEconomy` 失败测试**
  - 断言 `EndlessDraft.V2CombatRevision == 7`、`ConfigVersionFor(8, 7) == "v2.0-rc5"`，且 `rev=1..6` 全兼容；
  - 断言第 1 波总人数 `== 56`、第 10 波 `== 100`、第 20 波 `== 140`、第 30 波 `== 168`、第 40 波封顶 `176`；
  - **波次刷怪时长断言**：计算每波 `max(g.Delay + Math.Max(0, g.Count - 1) * g.Interval)`，第 1 波 `>= 13.8s`、第 10/20/30 波 `>= 14.5s`（彻底翻倍拉长波次纵深）；Boss 分组 `Delay == 6.0f`；
  - 断言血量与赏金：第 1 波步兵 `228 ± 3` 血（步兵基准 `175f` 适配群攻 `0.65×`），第 30 波步兵 `17,000..18,500` 血、吕布倍率 `8.8f`、血量落在 `148,000..164,000` 区间；`rev >= 7` 击杀 Boss 赏金为 `140 + 5 * w`（第 6/18/30 波精确 `170 / 230 / 290` 金），清波固定军饷封顶 `115`（无损 `138`）。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实现 `rev >= 7` 五峰长波次与血量/赏金曲线**
  1. `baseWaveHp`（`rev >= 7`）：`1～6 波 1.30f * Pow(1.168f, w - 1)`、`7～18 波 ×1.174f`、`19～30 波 ×1.148f`、`31+ 波 ×1.175f`；`V2ApplyEnemyUnitStats` 在 `rev >= 7` 使用步兵基准 **`175f`**（保留 `rev == 6` 为 `210f`、`rev == 3..5` 为 `132f`）；
  2. 移速沿用 `rc4` 缓起步曲线；`eliteMul` 为 `3.10f → 3.80f`；`bossMul` 为 `7.2f`（W6）→ `8.2f`（W18）→ `8.8f`（W30）→ `10.8f`（封顶）；
  3. **五轮双排长波峰**：总人数按 `56→100→140→168→176` 生成；余下非精锐/非 Boss 小兵均分为 5 轮（每轮再拆 `A/B` 双排，`Delay` 分别为 `0.00/0.14`、`3.20/3.34`、`6.40/6.54`、`9.60/9.74`、`12.80/12.94`，单队 `Interval = Math.Max(0.20f, 0.25f - Math.Min(0.05f, n * 0.002f))`）；精锐分 3 组穿插于 `3.60s / 8.20s / 12.40s`；Boss 于 `6.00s` 率中军压阵登场；
  4. `V2ResolveKillGold`：`rev >= 7` 下 Boss 返回 `140 + 5 * Math.Max(1, CurrentWave)`，小怪仍保持步/弓每 3 杀 1 金、盾/骑每 2 杀 1 金、精锐 5 金。
- [ ] **Step 4: 跑通 `Run-EndlessV2Tests.ps1` 确认新测通过**

---

### Task 3.13：按主流塔防标准拉开单体 vs 范围 `4.3×` 单发代差 + 重塑「破将强」锁头 Boss、`×1.55` 独立乘区、`35%` 破甲与 `1.5%` 碎伤

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/EndlessV2Defs.cs`（新增 `RoleBasePowerMul(int heroId, int awakenRoute)` 单发基础威力阶梯、`BossKillerBonusPctRc5 = 0.55f`、`BossKillerArmorPenPctRc5 = 0.35f`、`BossKillerShatterRatio = 0.015f`、`BossKillerShatterCooldown = 1.20f`，同步更新 `SpecialtyExplain` 与 4 名双修将乙路 `V2AwakenDesc` 文案）
- Modify: `UnityGame/Assets/Scripts/Domain/BattleSession.EndlessV2.cs`（新增 `EndlessBossDamage[15]` 与 `EndlessV2Crits[15]` 实时统计；实现 `rev >= 7` 定位单发威力阶梯、破将武将优先锁头 Boss/精锐、独立 `×1.55` 破将乘区、35% 破甲及 `1.5%` 最大生命破甲碎伤）
- Modify: `UnityGame/Tests/EndlessV2Tests.cs`

- [ ] **Step 1: 在 `EndlessV2Tests.cs` 新增 `TestV2Rc5BossKillerFocusAndPower` 失败测试**
  - **单体 vs 范围单发威力差断言**：同等 0 阶无卡同系数打普通步兵，`rev=7` 下单体破将强（黄忠/典韦等 `2.80×`）的单次伤害严格高于范围清兵强（周瑜/张飞等 `0.65×`） **`>= 4.25×`**（约 `4.31 倍`）；双修将（关羽/赵云/夏侯惇/甘宁）初始 `1.25×`、选乙路觉醒后升至 `2.35×`（约为群攻的 `3.62 倍`）；
  - **优先锁头断言**：在道路前排 `Progress=0.55` 放 3 名小兵、中段 `Progress=0.35` 放 1 名 Boss，验证 `rev=7` 下黄忠/典韦/孙策/张辽/司马懿/孙尚香以及**乙路觉醒后的关羽/赵云/夏侯惇/甘宁**出手目标均为 Boss（而非前排小兵），而清兵强（周瑜/张飞）仍优先打前排兵群；
  - **独立乘区与碎伤断言**：对比同一名 `【破将强】` 在 `rev=7` 下打普通兵 vs 打 Boss，验证破将被动作为独立乘区 `×1.55`（叠加基础 `2.80×` 后对 Boss 单体输出约为群攻将的 **`6.68 倍`**，含破甲碎伤直逼 **`7～8 倍`**）+ `35%` 破甲 + 触发 `1.5%` 最大生命破甲碎伤（内置 `1.2s` 单敌冷却，且可与绝世「屠龙破军」叠加）；
  - **统计字段断言**：战斗后 `Session.EndlessBossDamage[h]` 准确累计该将对 Boss/精锐的伤害，`Session.EndlessV2Crits[h]` 准确累计暴击次数。
- [ ] **Step 2: 运行 `Run-EndlessV2Tests.ps1` 确认新断言失败**
- [ ] **Step 3: 实现 Task 3.13 全部单体威力阶梯与破将强化逻辑**
  1. 在 `EndlessV2Defs.cs` 新增定位单发威力倍率函数：
     ```csharp
     public static float RoleBasePowerMul(int heroId, int awakenRoute)
     {
         if (heroId < 0 || heroId >= HeroSpecialty.Length) return 1.0f;
         switch (HeroSpecialty[heroId])
         {
             case V2HeroSpecialty.BossKiller: return 2.80f;
             case V2HeroSpecialty.WaveClear:  return 0.65f;
             default: return awakenRoute == 2 ? 2.35f : 1.25f;
         }
     }
     ```
  2. 在 `CastEndlessV2` 中：`bool preferStrong = Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc5 && EndlessV2Defs.HasInnateBossKiller(heroId, Endless.Awaken[heroId]);` → `EnemyUnit target = FindV2FrontlineTarget(preferStrong, false);`（确保 6 名天生破将 + 4 名乙路觉醒双修将全员自动锁头 Boss/精锐！）；
  3. 在 `ComputeV2Damage` 中（`rev >= 7` 分支，保留 `rev <= 6` 原计算不变）：
     - `float roleMul = EndlessV2Defs.RoleBasePowerMul(h, Endless.Awaken[h]);`
     - `float innateBkMul = (isStrong && innateBk) ? (1f + EndlessV2Defs.BossKillerBonusPctRc5) : 1f;`（独立乘区 `1.55f`！）；
     - `float innatePen = (isStrong && innateBk) ? EndlessV2Defs.BossKillerArmorPenPctRc5 : 0f;`（`35%` 破甲穿透！）；
     - `dmg = (basePower * roleMul) * atkMul * routeMul * innateBkMul * armorMul * finalCritMul;`
  4. 在 `ApplyV2Hit` 中（`rev >= 7`）：
     - 同步累加 `if (target.Definition.IsBoss || target.Definition.Id == "elite") EndlessBossDamage[heroId] += actual;` 及 `if (critTier >= 1) EndlessV2Crits[heroId]++;`；
     - 新增 `v2ShatterNextAt`（`Dictionary<long, float>` 按 `(long)heroId * 1000000L + target.Id` 分将分敌独立冷却 `1.20s`）：当 `allowProc && innateBk && target.Health > 0f && (target.Definition.IsBoss || target.Definition.Id == "elite")` 触发 `target.MaxHealth * 0.015f` 无视护甲碎伤并记入 `EndlessDamage` / `EndlessBossDamage` / `ChiefDamage`；
  5. 同步刷新 `EndlessV2Defs.SpecialtyExplain`（`BossKiller` 改为 `"超高单发(群攻4.3倍)且锁杀敌将，对Boss再享×1.55、35%破甲与1.5%碎伤"`；`WaveClear` 改为 `"宽幅群攻清兵主力，擅长压制绵延百人兵海"`）与 4 名双修将乙路 `V2AwakenDesc` 及 `RefreshV2Inspect` 中的破将显示。
- [ ] **Step 4: 跑单测与主批 `1～60` + 留出批 `101～160` 模拟验证并校准达标**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '1', '60')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1 -TestArgs @('--audit', '101', '160')
```
Expected（`v2.0-rc5` 验收门槛）:
- `SmartReroll` 第 30 波通过率 **`>= 65%`**、中位城破 **`34 ～ 42` 波**、30 波累计买卡 `25 ～ 30` 张；
- `NoRefresh` 第 30 波通过率 **`>= 25%`**、中位城破 **`28 ～ 34` 波**；
- 第 `10 ～ 30` 波敌军中位推进深度 **`28% ～ 60%`**；小怪/骑/盾末击占比 `40% ～ 65%`；
- 破将强武将对 Boss 伤害显著领先清兵将。

---

### Task 3.14：根治“小怪遮挡武将模型”图层 Bug + 修复城破/战绩结算面板「专属贡献全 0」

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.cs`（在 `army` 下新建两个有序子容器：`troopLayer` 在索引 0、`heroLayer` 在索引 1）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`（`GetSoldier()` 将所有敌兵 `s.Root` 挂载至 `troopLayer`，`SpawnHero()` 将所有武将脚影、光环、立绘挂载至 `heroLayer`）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.V2Feel.cs`（`EnsureV2OuterAuraRing` 将 2.5D 椭圆外环同样挂载至 `heroLayer` 武将立绘下方）
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.InkUI.cs`（`Contribution(int h)` 在 `IsV2` 下展示真实 `破将伤 X · 暴击 Y`，彻底消灭全 `0`）

- [ ] **Step 1: 拆分 `army` 子层级（`troopLayer` 在下、`heroLayer` 在上）**
  - 在 `EndlessStage.cs` 的 `BuildPageShell()` 中紧随 `army = ui.Rect(view, "兵将", 0, 0, 1920, 1080);` 创建：
    ```csharp
    troopLayer = ui.Rect(army, "敌军层", 0, 0, 1920, 1080);
    heroLayer = ui.Rect(army, "武将层", 0, 0, 1920, 1080);
    ```
    （`troopLayer` SiblingIndex 为 0，`heroLayer` SiblingIndex 为 1，永久保证 5 席武将模型位于全部行进小兵之上；Boss 血条与预警仍在更上层的 `stable`，绝不被遮挡）；
  - `GetSoldier` 将 `s.Root` 挂在 `troopLayer ?? army` 下（`s.Root.SetAsLastSibling()` 仅在 `troopLayer` 内部排序，绝不再跑到武将上面！）；
  - `SpawnHero` 将脚影、`officerAura[h]`、`officers[h]` 挂在 `heroLayer ?? army` 下；`EnsureV2OuterAuraRing` 同步挂在 `heroLayer ?? army` 位于 `officers[h]` 之前。
- [ ] **Step 2: 修复 V2 结算与战绩面板「专属贡献全 0」**
  - 在 `EndlessStage.InkUI.cs` 的 `Contribution(int h)` 开头增加 V2 分支：
    ```csharp
    if (IsV2 && Session != null)
    {
        double bossDmg = Session.EndlessBossDamage[h];
        int crits = Session.EndlessV2Crits[h];
        string bossStr = bossDmg >= 10000 ? (bossDmg / 10000.0).ToString("0.0") + "万" : Math.Round(bossDmg).ToString("N0");
        return "破将 " + bossStr + " · 暴击 " + crits;
    }
    ```
    让玩家在城破/战绩面板一眼看清每位武将对 Boss/精锐的破将贡献与暴击次数！

---

### Task 3.15：Phase 3.7 (`v2.0-rc5`) 全量回归、三尺寸 UI 图层与结算目视审查及独立 Windows 试玩包交付

- [ ] **Step 1: 在 `UiEndlessV2Checks.cs` 新增图层隔离与结算贡献断言**
  - 断言 `troopLayer != null && heroLayer != null && heroLayer.GetSiblingIndex() > troopLayer.GetSiblingIndex()`，且所有在场 `officers[h]` 父节点为 `heroLayer`、所有在场 `troops` 父节点为 `troopLayer`；
  - 截取并 `read_file` 目视审查：`03-battle`（确认小怪行进绝不遮挡武将模型）、`04-inspect`（确认显示新的单体基础威力与 `+55%` 独立破将 / `35%` 破甲）、`05-report`（确认城破/战绩结算面板「专属贡献」显示真实 `破将 X · 暴击 Y`，严禁出现 `命中 0`）。
- [ ] **Step 2: 串行执行全仓库零退化回归并打出独立目录的 Phase 3.7 (`v2.0-rc5`) Windows 试玩包**

Run:
```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-FeedbackTests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate
python tools/build_meta_content.py --verify-only
python tools/build_game_content.py --verify-only
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p37-final-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out
```
Expected: 全部退出码 `0`；Windows 试玩包冒烟 `RUNNING_OK` 并计算 SHA-256；记录进 `.planning/endless-v2/progress.md`，汇总 30 波通过率（`SmartReroll` / `NoRefresh`）、10～30 波推进深度、单波刷怪时长、图层与结算截图目视结果及新试玩包路径交付用户试玩。

---

## 六、Phase 4：全量回归、三尺寸 UI 验收与双端独立发包（预计 2～3 天）

### Task 4.1：三分辨率规则 8 完整 UI 自动化与目视验收

**Files:**
- Modify: `UnityGame/Assets/Editor/UiEndlessV2Checks.cs`

- [ ] **Step 1: 覆盖 `1920×1080`、`1920×1200`、`2400×1080` 三种比例，截取并目视核验以下全套场景**：
  1. 规则 8 开局三选一与首波宽路 4 列慢速行军；
  2. 方案 B+ 研习弹窗（顶部军帐品阶概率条、右上双保底条、四档色框、动作标签大白话、锁卡红/金卡与免费重抽）；
  3. 底栏短按聚焦星标（不暂停）与长按轻量浮层（不暂停）；
  4. 突阵近战残影出阵冲杀 + 32 槽大号分级飘字 + 购卡品质光柱；
  5. 四阶觉醒原地变身（无 `Show(9)` 静态暂停页）+ 毛笔书法喊招条 + 四级环色升格；
  6. 8 组双将联动双色水墨连线 + 减闪模式纯文字降级；
  7. `1× / 1.5× / 2×` 倍速切换、清波呼吸窗、冷启断点续守与城破战报。
- [ ] **Step 2: 对每张关键截图执行 `read_file` 人工目视审查，修复任何裁切、遮挡、文字溢出或热区重叠**

---

### Task 4.2：全仓库零退化总回归

- [ ] **Step 1: 串行执行全套领域测试、内容校验与 Unity 专项检查（日志写入 `.planning/endless-v2/p4-regression-<batch>/`）**

```powershell
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV13Tests.ps1 -TestArgs @('--all')
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessV2Tests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-FeedbackTests.ps1
powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate
python tools/build_meta_content.py --verify-only
python tools/build_game_content.py --verify-only
$batch = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$out = [System.IO.Path]::GetFullPath(".planning/endless-v2/p4-regression-$batch")
New-Item -ItemType Directory -Path $out -Force | Out-Null
./tools/Build-Game.ps1 -Target Verify -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target EndlessV2 -LogDirectory $out
./tools/Build-Game.ps1 -Target StoryV1 -LogDirectory $out
./tools/Build-Game.ps1 -Target AudioRegressions -LogDirectory $out
```
Expected: 全部退出码 `0`；`git diff --check` 退出码 `0`。

---

### Task 4.3：独立双端发包与最终验收交接索引

- [ ] **Step 1: 独立目录构建 Windows x64 与 Android ARM64 (`versionCode = 10005`)**
  - 先检查目标盘剩余空间（确保纯英文副本盘剩余 `>= 10 GB`，优先 `C:\YanyiV2_<date>\Game` 或可用英文盘）；
  - 严禁覆盖 `ReleaseV1RC3`、`EndlessV13` 等任何历史产物；
  - Windows：`./tools/Build-Game.ps1 -Target WindowsEndlessV2 -LogDirectory $out` → 冒烟启动验证 `RUNNING_OK` 并计算 SHA-256；
  - Android：`./tools/Build-Game.ps1 -Target AndroidEndlessV2 -ProjectDirectory <纯英文工程副本> -LogDirectory $out` → `apksigner verify --verbose` 验证 V2 签名、检查包名 `com.course.yanyisandpan` / `versionCode=10005` / `arm64-v8a` / SHA-256。
- [ ] **Step 2: 产出 `docs/engineering/endless-v2-final-handoff.md` 验收索引（供用户直接交给 Codex 独立复核）**
  - 包含：总验收索引表（验收项 / 方案章节 / 实现文件 / 复跑命令 / 预期与实测 / 日志截图路径 / 结论与残余风险）、冻结默认参数 `v2.0-rc1` 与主批/留出批百局审计对照、构建产物路径与 SHA-256、变更文件哈希清单、明确披露的未验项（如真机安装覆盖、真机高密度帧耗时 P95、真人试玩及若未配音的语音项）、一键回退方案（将 `EndlessStage.NewRunRules` 切回 `7` 即可无损退回 V1.3 Rev 2）及建议 Codex 重点抽查清单。
