# 军师请下令 — PvP 非对称「攻守演武」Phase 2（单机双视角 HUD + 夜战氛围 + 人机陪练与 UI 实测）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 Phase 1 纯 C# PvP 内核之上，落地可完整单机试玩的《博望古道》横屏双视角舞台（守方/攻方双 HUD、月夜灯火与伏点林雾/斥候火把光环/中伏喊招视觉、半场上帝视角全图揭秘与终局战报）、纯 C# 攻守人机陪练 AI、帅帐「沙盘演武」正式入口，并通过 Unity 编译检查及 `1920×1080` / `2400×1080` 自动化截图视觉验收。

**Architecture:** 陪练 AI（`PvpBotPlayer.cs`）保持纯 C# 5 放入 `UnityGame/Assets/Scripts/Domain/` 并接入 `PvpDomainTests.cs` 独立回归；Unity 表现层严格复用 `EndlessStage` 独立舞台挂载模式（`GameFlow.OnOpenPvp` + `YanyiGame.OpenPvpStage`），以 4 个职责清晰的部分类文件（`PvpStage.cs`、`PvpStage.Field.cs`、`PvpStage.Hud.cs`、`PvpStage.Overlays.cs`）实现零耦合渲染，所有视野展示严格消费 `PvpMatchController.BuildViewSnapshot(localSide)` 与 `PvpViewFilter.FilterEvents(...)`，天然兼容 Phase 3 局域网联机直接切换传输层。

**Tech Stack:** C# 5（Domain）、Unity 6.3 LTS uGUI（`UiFactory`、`UiSkin`、`AppTheme`、`UnitView`、`StageBleed`/`StageShift`）、`UiCheckOutput` 自动化截图框架。

**Scope Boundary:** 本计划覆盖总规格书 [2026-12-26-pvp-bowang-asymmetric-design.md](../specs/2026-12-26-pvp-bowang-asymmetric-design.md) 的 **Phase 2**；`LanSocketTransport` 局域网联机留待 Phase 3，大厅仅清晰展示联机占位入口提示。

---

## 文件结构总览

| 动作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Create | `UnityGame/Assets/Scripts/Domain/PvpBotPlayer.cs` | 纯 C# 5 攻守双角色人机陪练 AI（选将、备战设伏/三路梯队、战中派斥候/改道/强攻/补位/升阶/移防/放计策），所有决策仅读 `PvpFilteredSnapshot` 绝不作弊窥屏 |
| Modify | `UnityGame/Tests/PvpDomainTests.cs` | 新增人机陪练双半场完整对战测试（AI 守 vs AI 攻、AI 斥候破伏与后队改道行为校验） |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.cs` | 舞台生命周期、`UnityPvpJsonCodec`、`pvp-catalog.json` 加载、演武大厅、选将页、帧驱动与 AI 陪练衔接 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs` | 《博望古道》`1920×1080` 底图 + 宽屏两翼延展、夜战暖灯呼吸光晕、8 处伏点流动林雾、24 阵位交互底座、武将/敌军 `UnitView` 池、斥候火把反隐光环、伏兵隐匿半透徽记与中伏/破伏喊招特效 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs` | 顶栏共享战况条（城防/半场/计时/军令/退出）+ 守方底部 HUD（备战设伏与撤回、战中预备补位/升阶/380px 移防高亮/提前暴起/博望火计）+ 攻方底部 HUD（备战三梯队三路编排、战中三路一键斥候/后队改道/预备奇兵/强攻号令） |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs` | 半场上帝视角全图揭秘（含未暴露伏兵徽章与三梯队原定/改道折线轨迹）与终局总战报弹窗 |
| Modify | `UnityGame/Assets/Scripts/Presentation/GameFlow.cs` | 新增 `OnOpenPvp` 与 `ShowPvp()` 入口钩子（对齐 `ShowEndlessV1`） |
| Modify | `UnityGame/Assets/Scripts/Presentation/MetaHubView.cs` | 在帅帐右侧中枢牌位下方新增「沙盘演武」按钮（零重叠现有 Dock 与旧档入口） |
| Modify | `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs` | 挂载 `PvpStage` 生命周期（打开、关闭、`UpdatePlayer`、`Back`、`Dispose`） |
| Create | `UnityGame/Assets/Editor/UiPvpChecks.cs` | Unity 自动化 UI 与交互闭环验收（`1920×1080` & `2400×1080` 双分辨率，输出至 `.planning/latest-ui/pvp-bowang/`） |
| Modify | `tools/Build-Game.ps1` | 注册 `-Target PvpBowang` 调用 `UiPvpChecks.Run` |

---

## Task 1: 纯 C# 5 攻守人机陪练 AI（`PvpBotPlayer.cs`）与领域测试

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpBotPlayer.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1: 在 `PvpDomainTests.cs` 新增失败测试 `TestBotVersusBotFullTwoHalfMatch`**
  - 构造 `PvpMatchController` + 两个 `PvpBotPlayer`（分别托管 Host 与 Client），驱动整局 `RosterSelect → Half1Prep → Half1Battle → Half1Reveal → Half2Prep → Half2Battle → MatchResult`；
  - 断言：AI 备战会布阵且至少设伏 1 处、攻方 AI 会编排 3 批梯队且战中会派斥候、两半场均正常完结并产出合法 `PvpMatchResult`。
- [ ] **Step 2: 运行 `Run-PvpDomainTests.ps1` 确认编译失败**
- [ ] **Step 3: 实现 `UnityGame/Assets/Scripts/Domain/PvpBotPlayer.cs`**
  - 严格遵守公平视野：仅依据 `PvpMatchController.BuildViewSnapshot(botSide)` 决策（不偷看对手未暴露伏兵或未出发梯队）；
  - **守方 AI**：
    - 选将：从 `RecommendedRoster` 选择均衡 10 将；
    - 备战：按确定性种子在中路/关前部署 2–3 名明阵守将，并在北/南伏点秘密埋伏 2 名伏兵，保留 ~25%–30% 军饷作预备；
    - 战中：每 1.5s 评估一次；若某路线敌军推进且有预备将和军饷，优先在该路线邻近空明阵位补位或升阶主 C；若发现主力路线空虚且邻近有闲置明阵将（`<= 380px`），消耗 1 令移防；若军师计策蓄满，在最密集敌群释放 `CastStratagem`。
  - **攻方 AI**：
    - 选将：按种子选 2 名 Boss；
    - 备战：编排 3 批梯队（留 ~100–130 兵粮用于战中派斥候与增援）：第 1 梯队走北/中佯攻或试探、第 2/3 梯队编入 Boss 与护卫/军医；
    - 战中：开局 1s 派首名斥候探主力路线；若收到或快照观察到己方主力路出现被识破/已暴露高威胁伏兵且仍有未发梯队和急令，执行 `RerouteWave` 改道避伏；若某路存在 Boss 或推进度 `>= 0.45` 的大股敌军，吹响 `IssueChargeOrder`；余粮充裕时投入 `DeployReinforcement`。
- [ ] **Step 4: 运行 `Run-PvpDomainTests.ps1` 验证全部 14 项通过**

---

## Task 2: 帅帐入口接线与 `PvpStage.cs` 骨架（大厅 + 选将 + 状态机驱动）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/GameFlow.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/MetaHubView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs`
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`

- [ ] **Step 1: 在 `GameFlow.cs`、`MetaHubView.cs`、`YanyiGame.cs` 接入「沙盘演武」入口**
  - `GameFlow.cs`：新增 `public Action OnOpenPvp;` 与 `public void ShowPvp()`（与 `ShowEndlessV1()` 对称，先 `NewPage("Pvp")` 再回调 `OnOpenPvp()`）；
  - `MetaHubView.cs`：在 `BuildCampaign` 的 `无尽演武` 下方 `x=98, y=434, w=356, h=72` 渲染「**沙盘演武**」按钮（`name = "沙盘演武"`，深墨描金漆面风格 + 右侧副标「博望攻守」），保证与下方 4 联 Dock 净距 `>= 60px`；
  - `YanyiGame.cs`：新增 `private PvpStage pvp;`，在 `LoadContent` 绑定 `flow.OnOpenPvp = OpenPvpStage;`，并在 `Update` / `HandleBack` / `OnDestroy` 正确接管。
- [ ] **Step 2: 编写 `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`**
  - 实现 `UnityPvpJsonCodec : IPvpJsonCodec`（桥接 `UnityEngine.JsonUtility`）；
  - 加载 `Resources.Load<TextAsset>("Game/pvp-catalog")`；
  - 驱动 `PvpMatchController` + `LoopbackPvpTransport`（或单机人机 `PvpBotPlayer`，支持玩家选择「**守城先手**」或「**攻城先手**」）；
  - 实现「**演武大厅**」页（背景复用《博望古道》夜色底图 + 暗墨宣纸遮罩，展示单机人机先守/先攻双战牌 + Phase 3 局域网好友房预告卡）与「**选将与统帅确认**」页（守方 10 将多选/一键推荐、攻方 2 名 Boss 统帅选择、倒计时与确认开阵）。

---

## Task 3: 《博望古道》月夜战场舞台与伏兵/斥候视觉（`PvpStage.Field.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs`

- [ ] **Step 1: 搭建《博望古道》底图、宽屏两翼延展与夜战氛围层**
  - 加载 `Game/MapsPvp/pvp_bowang` 铺满 `1920×1080`；仿照 `EndlessStage.Guijin.cs` 为 `2400×1080` 宽屏添加两侧镜像羽化暗夜远翼；
  - 在关城拱门 `(235, 515)`、中路官道哨灯 `(650, 505)/(1040, 488)/(1450, 476)` 与攻方三营篝火 `(1430, 195)/(1790, 425)/(1775, 815)` 叠加柔和呼吸暖琥珀光晕（`nightLights`）；
  - 在全部 8 处 `IsAmbushSpot` 阵位叠加轻薄青灰林雾环与「林隘伏点」微标；在 16 处明阵位叠加暗玉高地底座；为 24 阵位挂载透明点击热区按钮 `阵位_<Id>`。
- [ ] **Step 2: 实体渲染与核心博弈反馈**
  - 复用 `UnitView` 渲染己方/可见敌方守将与在场敌军；
  - 己方未暴露伏兵附加半透暗金光环与顶部「**伏**」朱金印记；
  - `scout_cavalry` 附加半径 `145px` 的暖金火把反隐扫描光环（随步态柔和呼吸）；
  - 处于 `ChargeHasted` / `PvpShield > 0` 的敌军附加赤金强攻护盾环；
  - 消费过滤事件流：渲染攻击弹道线、`ambush_spotted`「斥候破伏！」青金扩散环、`ambush_triggered`「伏兵暴起 · 中伏！」朱金爆裂环与顶部战术播报条、`pvp_charge_order`「强攻号令」赤旗横幅、`stratagem_cast`「博望火计」火环。

---

## Task 4: 共享顶栏与守方/攻方双视角 HUD（`PvpStage.Hud.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`

- [ ] **Step 1: 顶部共享战况栏（`Y: 0–116`）**
  - 左侧：返回/认输圆钮、半场与身份胶囊（`上半场 · 守城军师` / `下半场 · 攻城统帅`）、守城血条（`城防 30/30`）；
  - 中部：阶段提示与实时倒计时/梯队进度（`密筹备战 38s` / `第 2/3 梯队交战`）；
  - 右侧：己方专属军令/急令徽章（`军令 3/3` / `急令 3/3`）与资源胶囊（守方 `军饷` / 攻方 `兵粮`）。
- [ ] **Step 2: 守方底部操作栏（`Y: 868–1080`）**
  - 备战期：10 将横排头像将牌（标注费用与「已出阵」）、选中阵位浮窗（空位点击直接招募，已部署伏点提供「设为伏兵 / 转为明阵 (`X/3`)」「撤回」、明阵提供「撤回」）、右侧「锁定开战」按钮；
  - 战中：预备将补位卡栏（仅可点空明阵位）、选中在场守将呼出浮窗（「升阶」「临阵移防(1令)」点击后高亮所有 `<= 380px` 合法空明阵位、「提前暴起(免费)」仅对己方隐匿伏兵显示）、右侧「博望火计」军师计策充能按钮。
- [ ] **Step 3: 攻方底部操作栏（`Y: 868–1080`）**
  - 备战期：左侧「第 1 / 2 / 3 梯队」页签 + 「北路 / 中路 / 南路」三路切换钮，中部 8 张可编排兵种/Boss 卡牌（含兵粮造价与已选 Boss 标注），右侧当前梯队已编组预览 +「清空本梯」+「锁定开战」；
  - 战中：左侧三路常驻「北路斥候 / 中路斥候 / 南路斥候（15粮）」一键钮（带冷却秒数提示），中部「后队改道(1令)」未发梯队+目标路线选择器与「预备奇兵」快捷卡（步卒/盾卫/铁骑/军医），右侧「强攻号令(1令)」按钮。

---

## Task 5: 半场上帝视角全图揭秘与终局战报（`PvpStage.Overlays.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`

- [ ] **Step 1: 半场上帝视角全图揭秘（`Half1Reveal`）**
  - 在《博望古道》真实地图上绘制所有守将（含全部未触发伏兵），并在每处伏点贴出状态徽标（`未暴露` / `斥候识破` / `中伏破阵` / `提前暴起`）；
  - 沿三路绘制 3 批梯队的战术轨迹标识（标明每批走哪路、是否执行过「后队改道」）；
  - 右侧悬浮半透明宣纸墨韵复盘卡：展示剩余城防、击退敌将、伏兵战果计数、倒计时与「攻守互换·进入下半场」按钮。
- [ ] **Step 2: 终局总战报弹窗（`MatchResult`）**
  - 顶部大字横幅（`演武大捷` / `惜败一筹` / `棋逢对手·平局`）+ 四级裁决精准原因；
  - 上下半场并列战绩对照卡（房主守城 vs 客机守城：剩余城防、击退 Boss、破城用时、伏兵命中）；
  - 底部「再来一局」与「返回帅帐」双按钮。

---

## Task 6: Unity 自动化 UI 验收、双分辨率截图与全量回归

**Files:**
- Create: `UnityGame/Assets/Editor/UiPvpChecks.cs`
- Modify: `tools/Build-Game.ps1`

- [ ] **Step 1: 编写 `UnityGame/Assets/Editor/UiPvpChecks.cs` 并在 `tools/Build-Game.ps1` 注册 `-Target PvpBowang`**
  - 校验 `1920×1080` 与 `2400×1080` 双分辨率：
    1. 帅帐出现「沙盘演武」入口且与 4 联 Dock 零重叠；
    2. 进入演武大厅 → 选将 → 上半场守方盲布阵（招募明阵 + 设伏，验证林雾与「伏」徽标）→ 截图 `01-lobby`、`02-defender-prep`；
    3. 锁定开战 → 推进实战至 AI 斥候破伏/伏兵触发、验证临阵移防按钮与血条/弹道渲染 → 截图 `03-defender-battle`；
    4. 推进至上半场结束 → 验证 `Half1Reveal` 上帝视角全图揭秘（含未触发伏兵揭秘与梯队摘要）→ 截图 `04-half1-reveal`；
    5. 确认进入下半场（玩家切换为攻城统帅）→ 编排 3 梯队 → 截图 `05-attacker-prep`；
    6. 开战并验证防窥（攻方场上绝对不显示未暴露的 AI 伏兵！）、点击「派斥候」「后队改道」「强攻号令」→ 截图 `06-attacker-battle`；
    7. 推进至终局 → 验证 `MatchResult` 战报显示与「返回帅帐」正常恢复 → 截图 `07-match-result`。
- [ ] **Step 2: 运行 Unity 编译与 UI 自动化验收 + 既有全量回归**
  - `./tools/Build-Game.ps1 -Target Verify`
  - `./tools/Build-Game.ps1 -Target PvpBowang`
  - `./UnityGame/Tests/Run-PvpDomainTests.ps1`
  - `./UnityGame/Tests/Run-Tests.ps1`
  - `./UnityGame/Tests/Run-MetaDomainTests.ps1`
  - 人工读取 `.planning/latest-ui/pvp-bowang/*.png` 逐张核查排版、清晰度、字体与宽屏适配。
