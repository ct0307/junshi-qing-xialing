# 《博望古道》Phase 6：商业级视听打击感、新概念图接入与界面引导设计规格

- **日期**：2026-12-27
- **所属路线**：商业化三里程碑（**P6 视听手感与界面引导** → P7 深度构筑/排位军功/联机社交 → P8 多图词条与双端发版）
- **定位前提**：100% 公平竞技；以《博望古道》为王牌图打磨至商业发行水准；严格对齐 [归津美术基准执行标准](../../ui/归津美术基准/执行标准.md) 与 `.planning/归津美术概念稿/` 全套新原画。
- **硬性边界**：
  - 零修改 `UnityGame/Assets/Resources/Game/database-meta.json`、五关战役、无尽演武 V2、三将演武 B7、剧情系统与旧双键存档；
  - 零改动 Phase 5 已通过蒙特卡洛验平的 PvP 战斗与经济平衡数值（`PvpBalanceSim` 全部指标与 `pvp-catalog.json` `MapHash=0732d10352ad8573` 保持不变）；
  - 严格保留全部既有 `PvP_*` 自动化测试控件名与 `PvpViewFilter` 防泄密铁律。

---

## 1. 新概念图资产管线（零旧半写实立绘残留）

新增独立离线资源构建脚本 `tools/build_pvp_art.py`（纯 Python + Pillow，支持 `--verify-only`），直接从 `.planning/归津美术概念稿/界面与小窗/原画/` 消费已审定的新版原画，生成 **3 张统一图集 + 1 份只读切图索引** 供博望 PvP 专用（不覆盖战役/无尽既有资源）：

| 输出资源（`UnityGame/Assets/Resources/Game/Guijin/`） | 源图 | 规格与处理规则 | 用途 |
| :--- | :--- | :--- | :--- |
| `PvpArtifacts.png` | `器物.png` (`1254×1254` 4×4 黑底) | 基于边界连通暗色去底 + 柔化边缘抗锯齿，输出 `1024×1024` RGBA（每格 `256×256` 共 16 枚器物） | 博望大厅 4 卡徽章、顶栏城防/军饷/急令/倒计时、强攻战鼓、火计朱印、复盘竹简、好友房虎符与引导图标 |
| `PvpHeroBodies44.png` | `h0.png`..`h7.png`（44 将全集，顺序严格对应 `名册.js` `groups`） | 按列定位单将、自动裁剪底部中文名与红印、宣纸背景边缘漫水去底（保留亮甲/白须/素袍不误抠）、底部对齐脚点并轻度夜战环境色调融合，输出 `3072×2304` RGBA（8×6 网格，每格 `384×384`，含 44 将） | 博望沙盘非已有 15 夜间将的其余 29 将站桩立绘（已有 `Trio`/`HeroesA`/`HeroesB` 15 将继续优先使用原夜战精绘，确保全场 44 将 100% 归津三头身） |
| `PvpHeroFaces44.png` | 同上 `h0.png`..`h7.png`（人物上半身/面部热区） | 从单将透明裁剪中自动锁定头肩重心构图，配暗青夜幕径向微光托底，输出 `2048×1536` RGBA（8×6 网格，每格 `256×256`，含 44 将） | 博望守城底栏、选将面板、方案 B 双线底栏、MVP 柱石展示与详情浮窗，**PvP 内彻底清除旧版半写实头像** |
| `pvp-guijin-atlas.json` | 同上自动生成 | 记录 `HeroIds` 顺序（0..43）与 `Artifacts` 16 键名映射（`map_scroll / helmet / jade_pendant / formation_flags / doctrine_book / command_arrow / tiger_tally / crossed_swords / gold_coin / iron_shield / castle_gate / hourglass / lantern / bamboo_scroll / war_drum / imperial_seal`） | 供 `PvpGuijinArt.cs` 零硬编码精确切片；缺失时自动回退现有图集，绝不白块 |

### 视觉红线（强制执行）
- 每张生成图集必须人工用图像读取工具逐格复查：无底部文字残留、无主体被抠穿、头肩比例统一、16 器物边缘干净无黑边锯齿。
- `PvpGuijinArt.cs` 统一提供 `GetHeroBody(id)`、`GetHeroFace(id)`、`GetHeroFullCutout(id)`（用于 MVP 结算大立绘）、`GetArtifact(key)`。

---

## 2. 全套商业音频与语音导演（`PvpAudioDirector`）

### 2.1 `GameAudio.cs` 最小增量接口
在 [GameAudio.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/GameAudio.cs) 新增 1 个公开方法，不改动现有战役/无尽任何调用链：
- `public static void SyncPvpMusic(bool preparing, bool bossActive, bool terminal, bool won)`：
  - `terminal == true` → 仅首次触发 `Finish(won)`（播放 `music.victory` 或 `music.defeat` 短句并自然淡回）；
  - `preparing == true` → 请求 `music.prep`（强度 `0.78f`）；
  - `bossActive == true` → 请求 `music.boss`（强度 `1.0f`）；
  - 其余交战态 → 请求 `music.battle.chibi`（夜战氛围曲，缺失回退 `music.battle.huangjin`，强度 `0.95f`）。
- 补 1 个细粒度公共接口 `PlayPvpCue(string cueId, bool critical, float cooldownSeconds, float gain)`，直接复用 `GameAudio` 既有 `ordinary`/`critical` 声道池、音量偏好、后台挂起与冷却门控，不绕开全局音频静音设置。

### 2.2 `PvpAudioDirector.cs` 事件映射与防泄密规则
新增 `UnityGame/Assets/Scripts/Presentation/PvpAudioDirector.cs`，由 `PvpStage` 在快照/事件刷新与交互回调时驱动：

| 场景 / 触发源 | 音频行为 | 节流与防泄密规则 |
| :--- | :--- | :--- |
| **大厅 / 好友房** | `GameAudio.ShowMenu()`；按钮点选 `GameAudio.Button()`；非法操作 / 冷却 / 兵粮不足 `GameAudio.Reject()` | 沿用 `GameAudio` 0.04s / 0.08s UI 门控 |
| **状态切换与 BGM** | `SyncPvpMusic(preparing, anyLiveBoss, isResult, localWon)` | 仅在进入 `MatchResult` 首帧触发胜负短句，防重复播 |
| **武将上阵 / 选将** | `recruit` 音效 + `GameAudio.PlayHeroVoicePreview(heroId)`（点将/布阵） | 仅对本地明阵部署或**可见**事件发声；敌方隐藏伏兵零声响 |
| **武将升阶 / 移防** | 升阶播 `GameAudio.PlayAwaken()` + 武将语音；移防播 `action.recruit` 轻捷令声 | 最小冷却 `0.25s` |
| **伏兵暴起 (`ambush_trigger`)** | `GameAudio.PlayV2CritHit(true)` + `GameAudio.PlayHeroUltVoice(heroId, 90, false)` | 仅在 `PvpViewFilter` 输出真实 `ambush_trigger` 后触发 |
| **斥候破伏 (`ambush_spotted`)** | `PlayPvpCue("faction.combo", true, 0.25f, 0.92f)` | 仅消费过滤后可见事件 |
| **博望火计 (`stratagem_cast`)** | 经 `GameAudio.Event(BattleEvent("stratagem_cast"))` 触发火攻号令声与语料 | 冷却 `0.85s` |
| **强攻号令 (`charge_order`)** | `PlayPvpCue("wave.start", true, 0.40f, 0.95f)`（战鼓号角） | 同批不叠加 |
| **敌将压阵（新 Boss 登场）** | `PlayPvpCue("boss.warning", true, 1.50f, 1.0f)` | 每个 Boss 实体 `enemy.Id` 仅播 1 次 |
| **普攻 / 技能 / 击杀** | 将可见 `PvpBattleEventDto` 轻量桥接至 `GameAudio.Event`（`attack` / `skill_cast` / `kill` / `fire`），高伤暴击偶发 `PlayV2CritHit(false)` | 严格 0.20s 过期丢弃与 6 声道池限流，防群战吵杂 |
| **关城受创（我方 `CastleHealth` 下降）** | `PlayPvpCue("castle.leak", true, 0.45f, 0.95f)` | 方案 B 仅对我方防线（`OwnMirrorBoardIndex`）播警钟，看敌城时降音或不播 |

---

## 3. 归津级战斗打击感导演（`PvpFeelDirector`）

严格遵守 [执行标准.md](file:///c:/Users/chentao/Desktop/移动应用开发/docs/ui/归津美术基准/执行标准.md) 战斗美学铁律：**稳定站姿、禁止立绘摇摆/拉伸/瞬移、刀口生短弧、命中点随真实目标亮一次、同屏只留一次主峰、效果避让血条与底栏、支持减闪开关**。

新增 `UnityGame/Assets/Scripts/Presentation/PvpFeelDirector.cs`（全部特效与跳字均使用固定容量对象池，零战斗期 GC 分配）：

1. **分级微震屏（遵循减闪开关）**：
   - 仅偏移 `fieldRoot.anchoredPosition`（每帧衰减并在结束或退出时强制归零 `(0, 0)`，**绝不晃动顶栏、底栏与弹窗**）；
   - 分级：伏兵暴起 `4px / 0.14s`、Boss 压阵或城门受创 `7px / 0.22s`、博望火计首爆 `9px / 0.28s`；
   - 新增可切换的「减闪模式」（默认关，读取/保存至 `PlayerPrefs` `Junshi_PvpReducedFlash`，在大厅顶栏与战中顶栏可一键切换；开启后取消震屏、闪白与多段强亮爆，只保留柔和轮廓提示）。
2. **兵器短弧与真实命中反馈（无立绘位移）**：
   - 武将始终稳立于归津玉石阵台，不位移不拉伸；
   - 出招时依据武将兵器/流派（如刀剑短青金弧、枪矛直穿光刺、弓弩细疾箭痕、策士符纹光环）在**武器前方外侧**生成 `0.18s` 短尾迹，命中真实目标时触发 `0.10s` 命中点星芒与敌军短暂高光（受减闪约束）；
   - **青龙纹只专属于关羽**，绝不向其他武将复用换色龙影。
3. **4 大战术高光与同屏主峰限流**：
   - **伏兵暴起**：阵位脚下暗青雾散冲击波 + 赤金奇袭环 + 大号绯红跳字 `奇袭 1.95×`；
   - **斥候破伏**：斥候脚下冰青扩散雷达环 + 被识破伏点锁链闪碎光效；
   - **升阶光柱**：升至 2/3 阶在阵台垂直升起 `0.55s` 暖金通天光束与脚下玉环波纹；
   - **博望火计（4 秒燃烧区）**：首爆赤金外环（0.35s）+ 持续 4 秒的暗焦土底影与双层错拍旋转跃动烈焰（复用 `FireSpirit`），半透明克制不遮挡路面小兵血条；
   - **敌将压阵水墨横幅**：当 `pvp_boss_*` 首次出现时，在顶部状态栏下方（`y=114`，完全避开战报与血条）滑入 `2.2s` 非阻塞水墨漆金横幅，左侧嵌入该主将归津三头身像，右侧显示称号与威名（如 `无双飞将 · 吕布压阵`），同时同一时刻只保留 1 条主横幅（同屏单一主峰原则）。
4. **关城受创反馈**：
   - 己方城防扣血瞬间，在左侧关门处叠 `0.30s` 暗绯红呼吸警报光晕，顶栏城防数值短亮告警色。

---

## 4. 商业级界面重塑与纯数据 MVP 统计

### 4.1 方案 A 攻方交战底栏与 3 梯队行军轴（[PvpStage.Hud.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs)）
- **轻骑斥候区（左）**：3 路斥候卡嵌入归津轻骑斥候手绘精灵图 + 路色徽标 + 底部横向冷却进度遮罩条 + 兵粮角标；冷却或兵粮不足时按钮压暗内沿并写明原因（如 `冷却 6s` / `缺 12 粮`），不靠单一变灰。
- **后队改道区（中左）**：保留 `第2梯 / 第3梯` 与 `北 / 中 / 南` 切换，以路色胶囊标出“原路线 → 新路线”与剩余急令印记。
- **预备奇兵增援区（中右）**：将步卒/盾卫/铁骑/军医 4 枚纯文字按钮升级为**归津兵种图文卡**（兵种精灵 + 名称 + 造价 + 共享冷却条），与方案 B 派兵卡视觉品质拉齐。
- **强攻号令区（右）**：叠加 `器物.png` 战鼓图标，生效期间外框赤金脉动，冷却态展示扇形/条形倒计时进度。
- **顶部 3 梯队时间轴薄条（`y=88, h=28`）**：攻方交战时在顶栏下方呈现极简半透明墨青时间轴，左到右依次标出第 1/2/3 梯队（`已开拔 / 改道 / 待发 X秒`）及对应路线色点，彻底消除“不知道下一波何时出兵”的盲区。

### 4.2 守将底栏、点将页与博望大厅全面接入新原画
- **守将底栏（方案 A / 方案 B）与选将面板**：头像全面切换至 `PvpHeroFaces44.png`（44 将 100% 统一归津三头身），每张卡配深青夜幕托底、古铜细框、左上**魏/蜀/吴/群阵营色徽**、下方姓名与造价，右上角加迷你 `?` 详情角标（点开单位详情浮窗）。
- **博望演武大厅**：4 张模式卡顶部嵌入 `器物.png` 手绘大徽章（守城先手→`iron_shield` 兽面铁盾、攻城先手→`war_drum` 战鼓、双线互攻→`crossed_swords` 双剑交锋、好友联机→`tiger_tally` 青玉虎符），文案精炼为 3 条高对比卖点；右上角新增「演武指南（`bamboo_scroll`）」与「减闪开关」按钮。
- **顶栏图标升级**：顶栏城防、军饷/兵粮、急令分别嵌入 `castle_gate`、`gold_coin`、`command_arrow` 器物小图标，视觉对齐 `06-无尽演武横屏界面.png` 的薄墨青横梁层次。

### 4.3 终局战报重做：功簿落桌面 + 本局柱石 MVP + 五维对比条
1. **Domain 纯只读统计扩展**（零改战斗规则与平衡）：
   - 在 [PvpTypes.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Domain/PvpTypes.cs) 的 `PvpHalfSummary` 增补 4 个可序列化只读字段：`MvpHeroId`、`MvpHeroDamage`、`TotalHeroDamage`、`StratagemCastCount`；
   - 在 [PvpBattleSession.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs) 与 [PvpMirrorSession.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs) 旁路统计 `Core.Events` 中各守将伤害累加与博望火计施放次数（若守将未造成伤害则回退为最高阶守将，仍无守将则为空），在 `BuildHalfSummary` / `BuildBoardSummary` 填入。
2. **商业级终局弹窗重构**（[PvpStage.Overlays.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs)）：
   - 遵循基准“结算让功簿落在桌面”与战役 `RaceResultView` 构图（`1480×860` 居中深漆铜框功簿卡，双分辨率安全无裁切）；
   - **左栏（本局柱石 MVP）**：展示我方守城半场（或我方防线）最高输出守将的**归津三头身整身精绘立绘**（`GetHeroFullCutout`）、主将名号、累计伤害与动态战功评语（如“伏兵破阵奇勋 / 斩将夺旗柱石 / 固守关城砥柱”）；
   - **右栏（五维双向对比条 + 精要战报）**：直观展示上下半场（或方案 B 敌我双城）的 5 项水平对比条——①剩余城防、②攻方总伤、③伏兵破袭（中伏/识破）、④斩将战果、⑤博望火计施放，下方保留交战耗时与裁决依据，以及原控件名不变的 `PvP_再来一局` / `PvP_终局返回帅帐`。

---

## 5. 首局轻量引导与单位详情浮窗（`PvpGuideOverlay`）

新增独立轻组件 `UnityGame/Assets/Scripts/Presentation/PvpGuideOverlay.cs`，专注新手指引与信息查验，零耦合核心战斗：

1. **首局 3 步战术引导浮签**：
   - 触发时机：首次进入守城备战（key `Junshi_PvpGuideDefSeen`）与首次进入攻城备战（key `Junshi_PvpGuideAtkSeen`）各自动弹出一次；
   - 形态：位于地图上方非全屏锁死的紧凑横条（`w=1080, h=124`，深漆铜边 + 器物图标），3 步一目了然（支持 `上一步 / 下一步 / 跳过不再提示`），**不阻挡玩家直接点击地图布阵**，点击锁定开战时自动收起；
   - 大厅右上角 `PvP_演武指南` 按钮可随时打开完整双栏速查卡（守城 3 诀 + 攻城 3 诀 + 斥候/伏兵/火计克制关系 + 方案 B 双线规则）。
2. **将领与兵种详情浮窗**：
   - 点选守将卡右上 `?`（或战场已部署守将详情区）与攻方兵种卡右上 `?`，在地图一侧弹出 `460×340` 深漆木托窄铜边浮窗（点击外部或关闭钮即关）；
   - 武将页展示：归津头像、阵营/定位徽标、攻击/射程/攻速/造价、技能机制说明与归津人物一句话风味志（来自新设定集）；
   - 敌兵/主将页展示：归津兵种图、血量/护甲/移速/兵粮成本、特殊机制与明确克制提示（例如轻骑斥候破伏半径 `150px`、军医需用博望火计或控场打断）。

---

## 6. 错误处理与降级保护

- **图集容错**：`PvpGuijinArt` 加载 `PvpArtifacts.png` / `PvpHeroFaces44.png` / `PvpHeroBodies44.png` 或 JSON 索引失败时，无缝降级到现有 `Trio`/`HeroesA`/`HeroesB` 及 `PortraitsRefined`，零空引用异常。
- **音频容错**：`GameAudio` 未初始化或静音时 `PvpAudioDirector` 安全空操作、不抛异常；自动化验收在开启音频的状态下校验 `CurrentMusicCue`、`SoundSequence` 与 `VoiceSequence` 真实推进。
- **震屏归零保护**：切换阶段、退出博望演武、开启减闪或断线重连时，强制重置 `fieldRoot.anchoredPosition = Vector2.zero`。
- **联机防泄密**：`PvpAudioDirector` 与 `PvpFeelDirector` 严禁直接访问 `Match.ActiveHalf.Core`，只允许读取过滤后的 `PvpFilteredSnapshot` 与 `PvpBattleEventDto`。

---

## 7. 自动化与人工验收标准

| 验证层 | 验收项 | 通过门槛 |
| :--- | :--- | :--- |
| **资产与内容管线** | `python tools/build_pvp_art.py --verify-only` + `build_pvp_content.py --verify-only` + `test_pvp_content.py` + `build_meta_content.py --verify-only` | 全部 PASS；人工目检 `PvpArtifacts.png`、`PvpHeroFaces44.png`、`PvpHeroBodies44.png` 确认 16 器物与 44 将无裁切失误、无字迹残留 |
| **纯 C# 领域与平衡** | `Run-PvpDomainTests`（新增 MVP 伤害与火计计数断言）+ `Run-PvpBalanceSim` + 全套 7 个既有领域套件 | 100% PASS，方案 A/B 蒙特卡洛平衡指标零回退，`database-meta.json` 零修改 |
| **Unity Batchmode 与 UI 实拍** | `-Target PvpBowang`（扩展音频序列增长、MVP 战报、引导弹窗、详情浮窗、攻方时间轴、减闪切换断言）+ `-Target Verify / Meta / EndlessV2 / Roguelite` | 全部 0 错 PASS；`1920×1080` 与 `2400×1080` 全场景实拍截图逐张目检确认无穿模、无旧半写实立绘、无文字折行溢出 |
