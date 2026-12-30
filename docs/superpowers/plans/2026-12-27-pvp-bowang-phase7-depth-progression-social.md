# 《博望古道》Phase 7 深度构筑、公平排位外循环与联机社交实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为《博望古道》补齐商业级复玩深度、公平排位与主线军功外循环、3 档三国名帅 AI 以及好友房一键再战与快捷战吼。

**Architecture:** `tools/build_pvp_content.py` 增量写入 `StratagemOptions`（3 大 PvP 军策）并保持 `MapHash=0732d10352ad8573` 不变；纯 C# 领域层新增 `PvpProgression.cs`（6 级公平段位、战绩、战史、3 套 44 将军阵、军功奖励与校验和）、扩展 `StratagemRules.cs`（八阵迷雾 / 奇兵急袭）、扩展 `PvpBotPlayer` & `PvpMirrorBot`（3 档名帅 AI）、扩展 `PvpMatchController` & `PvpClientSession`（`SelectStratagem`、`RequestRematch`、`PvpPacketKind.Emote`）；表现层新增 `PvpStorage.cs`、`PvpLoadoutCareerOverlay.cs`（44 将整军编阵 + 战绩簿），在 `MetaStorage.cs` 增 `AwardExternalMerit`，并在 `PvpStage*.cs` 接入三帅切换、阵营羁绊胶囊、军策视觉、战吼气泡、结算段位/军功条与双端一键再战。

**Tech Stack:** Python 3、C# 5 纯 Domain (`/langversion:5 /warnaserror+`)、Unity 6.3 LTS uGUI、`UiPvpChecks` 双分辨率自动化验证。

---

### Task 1: 3 大 PvP 军策内核与多图配置接口
**Files:**
- Modify: `tools/build_pvp_content.py`, `tools/test_pvp_content.py`, `UnityGame/Assets/Resources/Game/pvp-catalog.json`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/StratagemRules.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs`, `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs`
- Test: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1**: 在 `tools/build_pvp_content.py` 增加 `StratagemOptions`（`bowang_fire_order` / `bowang_mist_array` / `bowang_ambush_rally`），确保 `MapHash` 仅哈希地图拓扑保持 `0732d10352ad8573`，同步 `tools/test_pvp_content.py` 并重新生成 `pvp-catalog.json`。
- [ ] **Step 2**: 在 `PvpTypes.cs` 增 `PvpAiTier` 枚举、`PvpCommandKind.SelectStratagem = 20`、`PvpCommandKind.RequestRematch = 21`、`PvpPacketKind.Emote = 9`、`PvpEmotePayload`、`PvpCatalog.StratagemOptions`、`PvpCatalog.Maps`、`PvpCatalog.FindStratagem(id)`、`PvpBoardSnapshot.StratagemId / StratagemName` 与 `PvpFilteredSnapshot.HostRematchRequested / ClientRematchRequested`。
- [ ] **Step 3**: 在 `StratagemRules.cs` 新增 `bowang_mist_array`（`215px` 定身 + 4.5s `45%` 减速雾区 + 清除敌方强攻护盾与急行）与 `bowang_ambush_rally`（`260px` 己方守将 6 秒攻速/伤害鼓舞 + 回复 `45` 军饷 + 落点破甲震击），支持 `StratagemZone.SlowFactor`；零改动五关战役军策。
- [ ] **Step 4**: 在 `PvpBattleSession.cs` 与 `PvpMirrorSession.cs` 支持通过 `SelectStratagem`（或构造参数）应用所选 PvP 军策并在快照导出 `StratagemId / StratagemName`。
- [ ] **Step 5**: 在 `PvpDomainTests.cs` 新增 `TestThreePvpStratagemsDistinctMechanics`，运行 `Run-PvpDomainTests.ps1` 与 `Run-PvpBalanceSim.ps1` 验证全通。

---

### Task 2: 3 档三国名帅 AI + 联机一键再战与快捷战吼
**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpBotPlayer.cs`, `UnityGame/Assets/Scripts/Domain/PvpMirrorBot.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs`, `UnityGame/Assets/Scripts/Domain/PvpClientSession.cs`
- Test: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1**: `PvpBotPlayer` 与 `PvpMirrorBot` 新增可选 `PvpAiTier tier = PvpAiTier.Standard` 重载：
  - `Novice`（初阵·曹仁）：1 伏兵、宽松反应间隔（1.7×）、弱改道与低频斥候；
  - `Standard`（老练·张郃）：保持当前蒙特卡洛验平逻辑 100% 不变；
  - `Master`（毒士·司马懿）：3 伏封险道、攻方精准留 110 粮双路斥候 + 遇伏主动改道 + 强攻随 Boss 联动、守方优先升阶主 C 与火计锁密群。
- [ ] **Step 2**: `PvpMatchController` 新增 `SelectStratagem` 透传、终局 `RequestRematch` 双方同意原地重置对局并下发 `FullSync`（方案 A/B 均支持），以及 `SendEmote(int emoteId, bool fromHost)` / `DrainReceivedEmotes()` 双向透传 `PvpPacketKind.Emote`；`PvpClientSession` 同步补 `SendEmote(int emoteId)` 与 `DrainReceivedEmotes()`。
- [ ] **Step 3**: 在 `PvpDomainTests.cs` 新增 `TestAiPersonasAndLanRematchAndEmotes` 验证 3 档 AI、真实 TCP 一键再战原地重开与双向战吼帧同步。

---

### Task 3: 6 级公平排位、44 将 3 套军阵、双键 PvP 存档与主线军功反哺
**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpProgression.cs`
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStorage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/MetaStorage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/YanyiGame.cs`
- Test: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1**: 创建纯 C# `PvpProgression.cs`：定义 `PvpLoadoutSlot`、`PvpRecentMatchEntry`、`PvpProfileData`（`SchemaVersion = 1`）、`PvpRankInfo`（6 大段位：`校尉/中郎将/偏将军/征虏将军/大都督/军师祭酒`）、`PvpMatchSettlement`、`PvpProgressionEngine`（创建默认 3 套军阵、44 将合法性规范化、胜负/难度/联机积分与连胜结算、主线 `军功` 与首次晋阶贺礼计算、FNV 校验和）。
- [ ] **Step 2**: 创建 `PvpStorage.cs`（`PvpProfileService`，沿用 `IMetaStorage` 实现 `yanyi.pvp.v1.main` / `yanyi.pvp.v1.bak` 双键热备、校验和与高版本只读安全态，与 `MetaProfileService` 可选联动自动发放主线 `军功`）；在 `MetaStorage.cs` 增 `AwardExternalMerit(int amount)`；在 `YanyiGame.cs` 将 `metaService` 传入 `PvpStage`。
- [ ] **Step 3**: 在 `PvpDomainTests.cs` 新增 `TestPvpProgressionRankMeritLoadoutsAndChecksum` 校验段位晋升、连胜加成、首次晋阶贺礼去重、3 套 44 将军阵保存校验与校验和确定性。

---

### Task 4: 44 将整军编阵弹窗、演武战绩簿、阵营羁绊条、三帅切换与战吼/再战 UI
**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpLoadoutCareerOverlay.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpFeelDirector.cs`

- [ ] **Step 1**: 创建 `PvpLoadoutCareerOverlay.cs`：
  - **44 将整军编阵弹窗（`PvP_编阵弹窗`）**：顶栏 3 套自存军阵页签（`PvP_军阵槽_0/1/2`）+ 阵营筛选（`全 / 蜀 / 魏 / 吴 / 群`）+ 44 将归津三头身卡片网格（10 将点选与阵营羁绊实时预览）+ 右侧 3 大军策切换（`PvP_选军策_bowang_fire_order / bowang_mist_array / bowang_ambush_rally`）+ 2 位攻城主将选择 + 保存关闭（`PvP_编阵保存`）；
  - **演武战绩簿弹窗（`PvP_战绩弹窗`）**：6 级段位勋章与进度条、胜率/双模式/伏兵/斩将/火计生涯面板、最近 10 场战史列表、`PvP_战绩关闭`。
- [ ] **Step 2**: 升级 `PvpStage.cs` 大厅与点将页：
  - 大厅顶部左侧（返回旁）挂**段位徽牌按钮（`PvP_段位战绩`）**，右上补「**整军编阵（`PvP_整军编阵`）**」按钮；
  - 标题下方增紧凑「**三国名帅难度选择条（`PvP_AI档位_0/1/2`：初阵·曹仁 / 老练·张郃 / 毒士·司马懿）**」；
  - 方案 A/B 开局自动读取当前激活军阵的 10 将、2 主将、所选军策与 AI 档位；
  - 局内新增快捷军师战吼按钮（`PvP_战吼开关` + 4 短语 `PvP_战吼_0..3`）与非阻塞水墨对话气泡（人机对手自动性格回嘴，联机双向同步）。
- [ ] **Step 3**: 升级 `PvpStage.Hud.cs`、`PvpStage.Mirror.cs`、`PvpFeelDirector.cs`：
  - 顶栏/底栏新增紧凑**实时阵营羁绊胶囊（`PvP_阵营羁绊条`）**，显示当前已出阵 `蜀/魏/吴/群` 人数及 2/4 将生效提示；
  - 军策印玺球动态展示当前所选军策名（`博望火计 / 八阵迷雾 / 奇兵急袭`）与对应色系/打击特效；
  - 终局战报（`PvpStage.Overlays.cs`）在结算时自动落盘排位/生涯/主线军功，并在底部上方呈现**段位积分 + 军功奖励条（`PvP_结算段位条`）**；联机终局按钮支持「一键再战」双向投票状态提示（`PvP_再来一局` 在联机下发起/响应 `RequestRematch` 原地重开，另保留返回好友房按钮）。

---

### Task 5: 扩充 `UiPvpChecks` 断言与全游回归 + 双分辨率目检
**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1**: 在 `UiPvpChecks.cs` 使用内存 `InMemoryMetaStorage`（零污染本机存档）新增 Phase 7 全链路验收：
  - 大厅切换 3 档名帅 AI；
  - 打开 44 将整军编阵弹窗、筛选阵营、切换军阵槽、切换至 `八阵迷雾` 并截图 `01d-pvp-loadout-1920x1080.png`、保存关闭；
  - 打开演武战绩簿弹窗并截图 `01e-pvp-career-1920x1080.png`；
  - 战中验证 `PvP_阵营羁绊条` 与快捷战吼弹窗/气泡；
  - 终局验证段位积分更新、战绩+1、主线 `MetaProfileService.MeritBalance` 真实入账与 `PvP_结算段位条` 渲染；
  - 真实双端 TCP 终局验证「一键再战」原地开新局闭环与双向战吼帧同步。
- [ ] **Step 2**: 跑通全部 5 Python + 9 纯 C# + 5 Unity 套件并逐张人工目检新截图，确认 `database-meta.json` 零修改。
