# 《博望古道》Phase 6 商业级视听手感、新概念图接入与界面引导实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将《博望古道》PvP 全面提升至商业发行水准：接入新版 16 枚铜玉器物图标与 44 将归津三头身原画（零旧半写实残留），打通全套音频语音与严守《归津美术基准》的打击感导演，重构攻方图文底栏与 MVP 五维结算战报，并补齐可跳过首局引导与单位详情浮窗。

**Architecture:** 离线 Python+Pillow 工具（`tools/build_pvp_art.py`）将新版概念图打包为 3 张轻量 RGBA 图集与 1 份 JSON 索引；Domain 层仅在 `PvpHalfSummary` 增补 4 个只读统计字段（零改战斗平衡与 `database-meta.json`）；Presentation 层拆分出 `PvpAudioDirector`、`PvpFeelDirector` 与 `PvpGuideOverlay` 三个低耦合模块，严格消费 `PvpViewFilter` 过滤后的可见快照与事件流，保障联机防泄密与移动端性能。

**Tech Stack:** Python 3 + Pillow、C# 5 纯 Domain + Unity 6.3 LTS (`6000.3.28f1`) uGUI、`GameAudio` 259 音轨体系、`UiPvpChecks` 双分辨率自动化实拍。

---

## 文件变更总览

| 操作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Create | `tools/build_pvp_art.py` | 从 `.planning/归津美术概念稿/界面与小窗/原画/` 切出 `PvpArtifacts.png`、`PvpHeroBodies44.png`、`PvpHeroFaces44.png` 与 `pvp-guijin-atlas.json`，支持 `--verify-only` |
| Create | `UnityGame/Assets/Resources/Game/Guijin/PvpArtifacts.png` | 1024×1024 4×4 透明铜玉器物图标图集（16 枚） |
| Create | `UnityGame/Assets/Resources/Game/Guijin/PvpHeroBodies44.png` | 3072×2304 8×6 透明 44 将归津三头身站桩与 MVP 大立绘图集 |
| Create | `UnityGame/Assets/Resources/Game/Guijin/PvpHeroFaces44.png` | 2048×1536 8×6 44 将归津夜战头肩肖像图集 |
| Create | `UnityGame/Assets/Resources/Game/Guijin/pvp-guijin-atlas.json` | 44 将 ID 顺序与 16 器物键名切片清单 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpGuijinArt.cs` | 加载新图集，提供 `GetHeroBody`、`GetHeroFace`、`GetHeroFullCutout`、`GetArtifact` |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpTypes.cs` | `PvpHalfSummary` 增补 `MvpHeroId / MvpHeroDamage / TotalHeroDamage / StratagemCastCount` |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs` | 旁路累加守将输出并写入 `PvpHalfSummary` |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs` | 旁路累加双线守将输出并写入 `PvpHalfSummary` |
| Modify | `UnityGame/Tests/PvpDomainTests.cs` | 新增 `TestHalfSummaryMvpAndStratagemStats` 单元测试 |
| Modify | `UnityGame/Assets/Scripts/Presentation/GameAudio.cs` | 新增 `SyncPvpMusic` 与 `PlayPvpCue`（战役/无尽零改动） |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpAudioDirector.cs` | PvP 全事件音频、武将语音与 4 态 BGM 导演 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpFeelDirector.cs` | 严守《归津美术基准》的对象池打击感、兵器短弧、Boss 横幅、升阶光柱、分级微震屏与减闪开关 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpGuideOverlay.cs` | 首局可跳过 3 步引导、大厅演武指南与将领/敌兵详情浮窗 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.cs` | 大厅器物徽章、指南/减闪入口、44 将归津选将页、接入三大导演生命周期 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs` | 接入 `PvpAudioDirector`/`PvpFeelDirector`、全 44 将归津战场立绘 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs` | 顶栏器物图标、守将全归津头像+阵营条+详情角标、攻方图文底栏+冷却进度条+3 梯队时间轴 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs` | 方案 B 守将头像统一归津 + 详情角标 + 音效/打击感回调 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs` | 好友房器物徽章与按钮音效反馈 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs` | 终局战报重做：功簿落桌面 + 左侧 MVP 柱石立绘 + 右侧五维双向对比条 |
| Modify | `UnityGame/Assets/Editor/UiPvpChecks.cs` | 扩充新图集、音频序列、首局引导、详情浮窗、减闪、MVP 战报断言与双分辨率留档 |

---

### Task 1: 构建新版概念图切图管线与 `PvpGuijinArt` 升级

**Files:**
- Create: `tools/build_pvp_art.py`
- Generate: `UnityGame/Assets/Resources/Game/Guijin/PvpArtifacts.png`, `PvpHeroBodies44.png`, `PvpHeroFaces44.png`, `pvp-guijin-atlas.json`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpGuijinArt.cs`

- [ ] **Step 1: 编写 `tools/build_pvp_art.py`**
  - 读取 `.planning/归津美术概念稿/界面与小窗/原画/器物.png` 与 `h0.png..h7.png`；
  - 精确映射 8 张表 44 名武将中文名至 `database-meta.json` 英文 `HeroId`（校验 44/44 零遗漏零重名）；
  - `器物.png`：按 4×4 等分单元格，基于边界 BFS 暗色漫水去底（保护内部深色金属阴影不被抠穿）+ 软羽化去黑边，规范化居中缩放至 `256×256` 拼成 `1024×1024` `PvpArtifacts.png`；
  - `h0..h7.png`：先裁掉底部 15% 中文名与朱红印章带，按该图人数（5 或 6）切片并对每格做宣纸底色（高亮度低饱和度）边界 BFS 漫水去底（自动保护亮甲/白须内部高光），求精准非透明包围盒：
    - 全身图：底部脚点对齐并施以轻度夜间冷青环境光融合，缩放至 `384×384` 填入 `3072×2304`（8×6）`PvpHeroBodies44.png`；
    - 头肩肖像：按包围盒顶部 54% 正方形构图裁出脸部/头肩居中，叠深青月华径向暗角托底，输出 `256×256` 填入 `2048×1536`（8×6）`PvpHeroFaces44.png`；
  - 输出 `pvp-guijin-atlas.json`，支持 `--verify-only` 校验文件存在、尺寸、透明度占比与 44 将 ID 完整性。

- [ ] **Step 2: 运行生成并逐张人工目检**
  - Run: `python tools/build_pvp_art.py`
  - Run: `python tools/build_pvp_art.py --verify-only`
  - 使用 `read_file` 目视检查 `PvpArtifacts.png`、`PvpHeroFaces44.png`、`PvpHeroBodies44.png`，确认无底部文字残留、无抠穿瑕疵、无黑边锯齿；若有瑕疵立即调参重跑。

- [ ] **Step 3: 升级 `PvpGuijinArt.cs`**
  - 解析 `Resources/Game/Guijin/pvp-guijin-atlas` JSON 清单，切片缓存 16 枚器物与 44 将头像/全身立绘；
  - `GetHeroBody(id)`：优先返回既有 `Trio/HeroesA/HeroesB` 夜战专绘，其余 29 将返回 `PvpHeroBodies44`；
  - `GetHeroFace(id)`：优先返回 `PvpHeroFaces44`（44 将 100% 统一归津风格），缺失时回退旧 `heroFaces`；
  - `GetHeroFullCutout(id)`：返回 `PvpHeroBodies44` 高清整身图供终局 MVP 展示；
  - `GetArtifact(key)`：返回 16 枚手绘铜玉器物 Sprite。

---

### Task 2: 扩展 `PvpHalfSummary` 只读 MVP 与火计统计（TDD）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs`
- Test: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1: 在 `PvpDomainTests.cs` 新增失败测试 `TestHalfSummaryMvpAndStratagemStats`**
  - 模拟半场交战并触发守将输出与博望火计，断言 `Half1Summary.MvpHeroId` 非空、`MvpHeroDamage > 0`、`TotalHeroDamage >= MvpHeroDamage`、`StratagemCastCount >= 1`；同样校验方案 B 双线 `MatchResult.Half1 / Half2`。

- [ ] **Step 2: 运行 `Run-PvpDomainTests.ps1` 确认新测试按预期失败（字段缺失编译报错）**
  - Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-PvpDomainTests.ps1`

- [ ] **Step 3: 实现只读统计累加**
  - `PvpTypes.cs`：`PvpHalfSummary` 新增 `public string MvpHeroId; public float MvpHeroDamage; public float TotalHeroDamage; public int StratagemCastCount;`；
  - `PvpBattleSession.cs`：新增 `heroDamageTotals` 字典与 `stratagemCastCount`，在 `Step` 消费 `Core.Events` 时对 `hit/attack/skill_cast/fire` 且 `Amount > 0` 的事件累加至 `heroDamageTotals[ev.HeroId]`，在 `CastStratagem` 成功时自增 `stratagemCastCount`，在 `BuildHalfSummary` 选出最高伤守将（0 伤则选最高阶已部署守将）填入 4 字段；
  - `PvpMirrorSession.cs`：在每个 `BoardState` 增 `HeroDamageTotals` 字典，在 `StepBoard` 同步累加并填入 `BuildBoardSummary`（复用既有 `StratagemCastCount`）。

- [ ] **Step 4: 跑通纯 C# 领域测试与蒙特卡洛回归**
  - Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-PvpDomainTests.ps1` -> Expected: 23/23 PASS
  - Run: `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-PvpBalanceSim.ps1` -> Expected: PASS，平衡数值零偏差。

---

### Task 3: 实现 `PvpAudioDirector` 与归津打击感 `PvpFeelDirector`

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/GameAudio.cs`
- Create: `UnityGame/Assets/Scripts/Presentation/PvpAudioDirector.cs`
- Create: `UnityGame/Assets/Scripts/Presentation/PvpFeelDirector.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`, `PvpStage.Field.cs`, `PvpStage.Hud.cs`, `PvpStage.Mirror.cs`, `PvpStage.Lan.cs`

- [ ] **Step 1: 在 `GameAudio.cs` 新增 2 个只增不改公共入口**
  - `SyncPvpMusic(bool preparing, bool bossActive, bool terminal, bool won)`：4 态配乐无缝切换（`music.prep` / `music.battle.chibi` / `music.boss` / `Finish(won)`）；
  - `PlayPvpCue(string cueId, bool critical, float cooldownSeconds = 0.12f, float gain = 0.9f)`：复用既有 `ordinary/critical` 声道池与全局静音门控。

- [ ] **Step 2: 创建 `PvpAudioDirector.cs`**
  - 维护 `seenBossIds`、`lastOwnCastleHp`、`lastPhase`、`resultSoundPlayed`；
  - `SyncSnapshot(PvpFilteredSnapshot snap, PvpBoardSnapshot ownBoard, bool localWon)`：驱动 4 态 BGM、检测新 Boss 登场播 `boss.warning`、检测己方城防扣血播 `castle.leak`；
  - `OnVisibleEvent(BattleEvent ev)`：按事件类型分发 `ambush_triggered`（`PlayV2CritHit(true)` + `PlayHeroUltVoice`）、`ambush_spotted`（`faction.combo`）、`stratagem_cast`、`pvp_charge_order`（`wave.start`）、`attack/skill_cast/kill/fire`；
  - `OnLocalCommandResult(PvpCommand cmd, PvpCommandResult res)`：失败播 `GameAudio.Reject()`，成功按指令播点将/语音/升阶/移防/按钮反馈。

- [ ] **Step 3: 创建 `PvpFeelDirector.cs`（严格遵守《归津美术基准》）**
  - 管理减闪偏好 `ReducedFlash`（静态属性 + `PlayerPrefs` `Junshi_PvpReducedFlash`）；
  - 分级微震屏（仅偏移 `fieldRoot.anchoredPosition`，结束/切屏/开减闪强制归零）；
  - 对象池化兵器短弧（在武器前方生成，**绝不晃动/拉伸武将立绘**；关羽专享青龙青金弧）、目标命中星芒、敌兵受击短暂高光、升阶暖金通天光柱、伏兵破雾冲击波、斥候冰青雷达环、博望火计 4 秒暗焦土+双层错拍烈焰、关门受创红闪、非阻塞 2.2 秒 Boss 压阵水墨横幅（单主峰限流，附归津 Boss 立绘）。

- [ ] **Step 4: 接入 `PvpStage` 全生命周期**
  - 在 `PvpStage.cs` 初始化、阶段切换、销毁与关闭时驱动 `audioDirector` 与 `feelDirector`（保证 `Reset()` 归零震屏与清理对象池）；
  - 在 `PvpStage.Field.cs` 的 `HandleFieldEvent` 与 `RenderField` 中派发过滤后可见事件给双导演。

---

### Task 4: 重塑商业级 UI、MVP 五维结算战报与 `PvpGuideOverlay`

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpGuideOverlay.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`

- [ ] **Step 1: 创建 `PvpGuideOverlay.cs`**
  - 首局 3 步非阻塞引导横条（守城备战 `Junshi_PvpGuideDefSeen` / 攻城备战 `Junshi_PvpGuideAtkSeen`），含 `SuppressPersistence` 供自动化测试控制，`上一步/下一步/跳过不再提示` 按钮；
  - 大厅「演武指南」速查弹窗（`PvP_指南弹窗`、`PvP_指南关闭`），左右分栏简明呈现方案 A 攻守 3 诀、斥候破伏与方案 B 双线发育；
  - 将领与敌兵/主将详情浮窗（`PvP_单位详情弹窗`、`PvP_详情关闭`），读取 `GameDatabase` / `PvpCatalog` + 归津头像 + 44 将人物志短评 + 克制提示。

- [ ] **Step 2: 升级大厅、选将页与好友房（`PvpStage.cs` / `PvpStage.Lan.cs`）**
  - 博望大厅 4 模式卡嵌入 `PvpArtifacts` 铜玉大图标（`iron_shield / war_drum / crossed_swords / tiger_tally`），压缩为 3 行高反差卖点；右上角增 `PvP_演武指南` 与 `PvP_减闪开关`；
  - 选将页 15 将卡全部改用 `PvpHeroFaces44` 归津头像 + 阵营色条 + 右上 `?` 详情角标；
  - 好友房标题两侧补 `tiger_tally` 虎符徽记。

- [ ] **Step 3: 升级顶栏、守将底栏与方案 A 攻方图文底栏（`PvpStage.Hud.cs` / `PvpStage.Mirror.cs`）**
  - 顶栏接入 `castle_gate`、`gold_coin`、`command_arrow` 器物小图标与紧凑减闪切换按钮；
  - 方案 A/B 全部守将底栏卡换为 `PvpHeroFaces44` 归津头像 + 阵营色边 + `?` 详情按钮（点击弹出详情浮窗不误选将）；
  - 方案 A 攻方交战底栏全面图文重构：
    - 3 路斥候卡：归津轻骑精灵 + 底部实时冷却进度条 + 明确不可用原因（`冷却 Xs` / `缺 X粮`）；
    - 4 枚奇兵增援卡：归津步/盾/骑/医手绘小兵图 + 名称 + 造价 + 共享冷却条 + 右上 `?` 详情角标；
    - 强攻号令区：嵌入 `war_drum` 战鼓图 + 冷却进度条；
    - 顶栏下方新增 `PvP_攻方梯队时间轴`（`y=88, h=28`），直观呈现第 1/2/3 梯队发兵状态、倒计时与改道路线。

- [ ] **Step 4: 重构终局战报为“功簿落桌面 + MVP 柱石 + 五维对抗条”（`PvpStage.Overlays.cs`）**
  - `1480×860` 居中深漆铜框功簿卡；
  - 左栏（`400×640`）：`本局柱石` 标题 + `GetHeroFullCutout(mvpHeroId)` 归津整身大立绘 + 武将名号 + 累计输出 + 战功评语（无旧半写实立绘）；
  - 右栏（`960×640`）：5 组水平双向对比条（剩余城防 / 攻方总伤 / 伏兵破袭 / 斩将战果 / 博望火计）+ 精简上下半场（或方案 B 敌我防线）耗时摘要；
  - 保留 `PvP_终局标题`、`PvP_终局理由`、`PvP_再来一局`、`PvP_终局返回帅帐` 名称不变。

---

### Task 5: 扩充 `UiPvpChecks` 断言与全游回归 + 双分辨率视觉验收

**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1: 扩展 `UiPvpChecks.cs` 验收项**
  - 开启 `PvpGuideOverlay.SuppressPersistence = true` 避免污染本机偏好；
  - 断言 `PvpArtifacts` 16 枚与 44 将归津头像/立绘均非空；
  - 断言大厅打开/关闭 `PvP_演武指南` 并截 `01c-pvp-guide-1920x1080.png`；
  - 断言减闪开关可切换与还原；
  - 断言守方备战自动弹首局引导条、可点跳过；点开守将详情 `?` 弹出 `PvP_单位详情弹窗` 并截 `02c-defender-inspector-1920x1080.png`；
  - 断言攻方交战期 `PvP_攻方梯队时间轴` 可见；
  - 断言实战期间 `GameAudio.SoundSequence` 真实推进（若 `GameAudio` 已初始化）；
  - 断言终局战报显示 MVP 柱石且 `MatchResult.Half1.MvpHeroId` 或 `Half2.MvpHeroId` 非空，加拍 `07b-match-result-2400x1080.png`。

- [ ] **Step 2: 运行全链路回归套件**
  - Python: `build_pvp_art.py --verify-only`, `build_pvp_content.py --verify-only`, `test_pvp_content.py`, `pvp_relay_server.py --self-test`, `build_meta_content.py --verify-only`
  - Pure C#: `Run-PvpDomainTests`, `Run-PvpBalanceSim`, `Run-Tests -Simulate`, `Meta`, `Relief`, `Roguelite`, `Expansion`, `Story`, `EndlessV2`
  - Unity Batchmode: `-Target PvpBowang`, `-Target Verify`, `-Target Meta`, `-Target EndlessV2`, `-Target Roguelite`

- [ ] **Step 3: 人工逐张目检新截图与最终卫生核查**
  - 使用 `read_file` 查看大厅、引导弹窗、守方备战+详情浮窗、守方实战、攻方图文底栏+时间轴、MVP 五维结算（1920/2400）、方案 B、好友房全部实拍截图；
  - 核查 `git status --short UnityGame/Assets/Resources/Game/database-meta.json` 为空。
