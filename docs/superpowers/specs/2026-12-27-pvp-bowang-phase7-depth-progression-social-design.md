# 《博望古道》Phase 7：深度构筑、公平排位外循环与联机社交设计规格

- **日期**：2026-12-27
- **所属路线**：商业化三里程碑（P6 视听手感与界面引导 ✅ → **P7 深度构筑、排位外循环与联机社交** → P8 多图词条与双端发版）
- **核心定位**：100% 公平数值竞技（不带入主线军略养成碾压），以 44 将全池自由编阵、魏蜀吴群公平阵营羁绊、3 大可选军策与 3 档三国名帅 AI 构筑高复玩深度，以双键版本化排位/生涯存档反哺主线 `军功`，并补齐好友联机一键再战与快捷军师战吼。
- **硬性边界**：
  - 零修改 `UnityGame/Assets/Resources/Game/database-meta.json`、五关战役、无尽演武 V2、三将演武 B7 与剧情逻辑；
  - 纯 C# 5 领域层严格零 `UnityEngine` / `System.Web` 依赖，通过 `/langversion:5 /warnaserror+`；
  - 默认 `bowang_fire_order` + 标准 AI（张郃）的蒙特卡洛平衡指标保持达标（`Run-PvpBalanceSim` 全部红线 PASS），同时新增 3 军策 × 3 难度专项验证；
  - 保留全部既有 `PvP_*` 自动化测试控件名与 `PvpViewFilter` 防泄密铁律。

---

## 1. 策略构筑深化（44 将全池、3 套自存军阵、阵营羁绊与 3 大军策）

### 1.1 44 将全池自由编阵与 3 套自存军阵（方案 A / B 共用）
- **数据模型**：在纯 C# `PvpProfileData` 中保存 3 套命名的自存军阵槽位（`PvpLoadoutSlot`：`常备一阵 · 伏兵奇袭` / `常备二阵 · 烈焰压制` / `常备三阵 · 铁壁反打`），每套含：
  - `HeroIds`：从 `database-meta.json` **全部 44 将**中任选 10 名守城武将（支持按 `全阵营 / 蜀 / 魏 / 吴 / 群` 筛选 + 实时预览阵营羁绊激活状态）；
  - `BossCardIds`：从 4 位攻城主将（吕布 / 张辽 / 司马懿 / 张角）中选 2 位；
  - `StratagemId`：从 3 大 PvP 专属军策中选 1 个（见 1.3）。
- **入口打通**：
  - 博望大厅顶部新增「整军编阵（`PvP_整军编阵`）」按钮，随时调整并保存 3 套军阵，方案 A 与方案 B 开局均直接沿用当前激活军阵；
  - 方案 A 战前点将页（`RosterSelect`）同步升级为 44 将阵营筛选 + 3 套军阵一键切换 + 3 军策直选，兼容联机双端同步（通过现有 `SubmitDefenderRoster` + 新增 `SelectStratagem` 指令）。

### 1.2 魏 / 蜀 / 吴 / 群公平阵营羁绊实时可视
- 复用 `BattleSession` 内建的 [FactionRules.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Domain/FactionRules.cs)（100% 公平机制，无需改动战役代码）：
  - **2 将 / 4 将自动生效**：`魏` 普攻 +6%/+12%、`蜀` 对强敌/Boss +6%/+12%、`吴` 技能与灼烧 +6%/+12%、`群` 孤阵（距友军≥220px）直伤 +8%/+16%；
- **可视化联动**：
  - 编阵页与战中顶栏/底栏旁新增紧凑**阵营羁绊胶囊**（`PvP_阵营羁绊条`），实时显示当前场上已激活的 `蜀/魏/吴/群` 人数（如 `蜀4 · 破强+12%`、`吴2 · 技伤+6%`），让玩家直观围绕阵营搭配构筑与布阵。

### 1.3 3 大 PvP 专属可选军策（零影响五关战役）
在 `tools/build_pvp_content.py`（写入 `pvp-catalog.json` 新增 `StratagemOptions` 数组，兼容旧单字段 `Map.Stratagem`）与 [StratagemRules.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Domain/StratagemRules.cs) 中实现 3 套差异化战术军策：

| 军策 ID | 名称 | 充能 | 效果定位 | 针对克制场景 |
| :--- | :--- | :---: | :--- | :--- |
| `bowang_fire_order` | **博望火计** | 55 | 现有验平主力：半径 `175px` 首爆 `155` + `0.55s` 眩晕 + 4 秒 `42 DPS` 燃烧区并打断军医回血（Boss 14% 最大生命 + `0.85s` 定身） | 压制人海步盾 + 专克随军医官 |
| `bowang_mist_array` | **八阵迷雾** | 50 | 控场反推：半径 `215px` 群体 `1.15s` 震慑定身（Boss `0.95s`）+ 4.5 秒 `45%` 强减速雾区 + **即时清除范围内敌军强攻护盾与急行状态**，并附轻伤 `70`（Boss 8% 最大生命） | 专克北路铁骑速推与攻方「强攻号令」 |
| `bowang_ambush_rally` | **奇兵急袭** | 52 | 守军爆发：半径 `260px` 内全部己方守将获得 **6 秒攻速 +28% & 伤害 +22% 狂飙鼓舞** + 立即回复守方 `45` 军饷 + 对落点附近 `150px` 敌军造成 `95` 破甲震击（Boss 9% 最大生命） | 适配多核明阵 / 魏蜀吴阵营爆发体系与急补升阶 |

- **协议与向后兼容**：`PvpCommandKind.SelectStratagem`（`CardId` 传军策 ID）；未指定时默认 `bowang_fire_order`，旧测试与旧回放 100% 兼容。
- **视听与打击感对齐**：`PvpFeelDirector` 与 `PvpStage.Hud` 按所选军策自动切换宝印文案、蓄满提示色与专属特效（火计赤焰焦土 / 迷雾青墨八卦雾阵 / 急袭暖金战旗鼓舞光环）。

---

## 2. 三档三国名帅 AI 阶梯（方案 A / B 通用）

在 `PvpTypes.cs` 新增 `PvpAiTier` 枚举（`Novice = 0`、`Standard = 1`、`Master = 2`），并在大厅新增醒目的**三帅难易切换条**（`PvP_AI档位_0/1/2`）：

| 档位 | 三国对手称号 | 行为特征（严格遵守公平视野，绝不作弊窥伏） | 赛后军功倍率 |
| :--- | :--- | :--- | :---: |
| **初阵（入门）** | **守土校尉 · 曹仁** | 守城仅设 1 处伏兵、反应间隔放宽（1.8×）、不频繁移防；攻城留粮较松、斥候与改道频率减半，让新玩家 2–3 局稳健上手 | `0.85×` |
| **老练（标准）** | **巧变中郎 · 张郃** | 即 Phase 5 蒙特卡洛验平基线 AI：2–3 处伏兵、积极斥候探雾、及时升阶与中后期双 Boss 压进 | `1.00×` |
| **毒士（宗师）** | **鹰视毒士 · 司马懿** | 攻方：备战精准留 110 兵粮双路斥候清雾、遇伏后自动将未发第 2/3 梯队改道声东击西、强攻精准同步主将进场；守方：优先 3 伏封北/南险道、集火升阶核心主 C、精准锁定最密敌群/军医施放军策 | `1.35×` |

---

## 3. 公平排位段位、生涯战绩与主线 `军功` 反哺

### 3.1 独立双键版本化 PvP 存档（零破坏战役存档）
- **纯 C# 领域层**：新增 `UnityGame/Assets/Scripts/Domain/PvpProgression.cs`，定义：
  - `PvpProfileData`（`SchemaVersion = 1`）：`RankPoints`、`PeakRankPoints`、`CurrentWinStreak`、`BestWinStreak`、`TotalMatches / Wins / Losses / Draws`、`ModeAWins / ModeBWins`、`DefenderWins / AttackerWins`、`TotalAmbushesTriggered / TotalScoutsSpotted / TotalBossesSlain / TotalStratagemsCast`、`DefeatedMasterAiCount`、`ActiveLoadoutIndex`、`Loadouts[3]`、`RecentMatches`（最近 10 场战史）、`ClaimedRankMilestones`；
  - **6 大公平段位**（仅按 `RankPoints` 计算，不涉数值加成）：
    1. `校尉`（0–199）
    2. `中郎将`（200–449）
    3. `偏将军`（450–749）
    4. `征虏将军`（750–1099）
    5. `大都督`（1100–1499）
    6. `军师祭酒`（1500+）
  - **结算规则（`PvpProgressionEngine.SettleMatch`）**：
    - 胜：基础 `+28` 积分（联机 `+36`，宗师司马懿 `+34`，初阵曹仁 `+18`，3 连胜起连胜额外 `+6`）；平：`+6`；负：低段位（校尉）不掉分，中郎将起 `-14`（最低扣至 0）；
    - **反哺主线 `军功`**（100% 公平，打 PvP 也能养主线军略/名将录）：胜局基础 `+45` 军功、平局 `+25`、败局保底 `+15`，乘以对手难度/联机系数（联机 `1.3×`、宗师 `1.35×`、标准 `1.0×`、初阵 `0.85×`），首次晋升新段位再赠一次性晋阶贺礼（`+50 ~ +180` 军功，去重记录于 `ClaimedRankMilestones`）。
- **表现层持久化**：
  - 新增 `UnityGame/Assets/Scripts/Presentation/PvpStorage.cs`（`PvpProfileService`，沿用 `MetaStorage.cs` 同款 `yanyi.pvp.v1.main` / `yanyi.pvp.v1.bak` 双键热备 + 校验和 + 高版本只读保护，含 `InMemoryMetaStorage` 兼容供全自动化单测零污染本机存档）；
  - 在 [MetaStorage.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/MetaStorage.cs) 新增 1 个极简安全方法 `AwardExternalMerit(int amount)`（递增 `MeritBalance` 与 `TotalMeritEarned` 并原子落盘，高版本只读态自动跳过），并在 [YanyiGame.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/YanyiGame.cs) 将 `metaService` 可选注入 `PvpStage`。
- **界面呈现**：
  - 大厅顶部左侧（返回旁）展示**当前段位徽牌 + 积分进度条**，点击弹出「演武战绩簿（`PvP_战绩弹窗`）」展示 6 级段位阶梯、双模式/攻守胜率、伏兵破袭生涯数据与最近 10 场战史；
  - 终局战报底栏上方新增一条精致的**段位积分 & 军功奖励条**（如 `段位 中郎将 248 (+34) · 军功 +61 已入帅帐`），晋升段位时额外金光标注 `晋升新阶！`。

---

## 4. 好友联机社交升级与多图预留接口

### 4.1 好友房一键再战（`RequestRematch`）
- 扩展 `PvpCommandKind.RequestRematch = 20` 与 `PvpFilteredSnapshot` 两个只读字段 `HostRematchRequested` / `ClientRematchRequested`；
- 在 `PvpMatchController.cs` 的 `MatchResult` 态中接收双方 `RequestRematch`：
  - 单方点击后，立即通过快照广播给对方，对方结算弹窗显示 `好友邀你再战一局！` 提示，按钮高亮为 `应战 · 再来一局`；
  - 双方均确认后，**在现有已连接的 TCP / 6 位房码中继通道上原地重置对局**（无需断开重连或退回好友房），房主广播 `FullSync` 无缝进入下一局（方案 A 直接进 `RosterSelect`，方案 B 直接进 `Half1Prep`）。

### 4.2 局内 4 条快捷军师战吼（`PvpPacketKind.Emote = 9`）
- 4 条古风高频战术互动短语（内置 2.5 秒防刷屏冷却）：
  - `0`：「妙算！佩服」
  - `1`：「哈哈，中计了吧！」
  - `2`：「稳住阵脚，且看后招」
  - `3`：「承让，好一场博望对垒！」
- 在顶栏右侧（或底栏边角）提供紧凑「传令（`PvP_战吼开关`）」气泡按钮，点击展开 4 条快捷短语，通过 `PvpPacketKind.Emote` 双向实时同步（不干扰逻辑帧号与防窥）；收到敌我战吼时在战场上方偏右/偏左弹出 `2.4s` 非阻塞水墨对话气泡并伴 `GameAudio.Button()`；人机局下发战吼时名帅 AI 会按性格简短回嘴一句增强临场感。

### 4.3 多图配置预留接口（为 P8 零破坏铺路）
- 在 `PvpCatalog` 新增可选 `List<LevelDefinition> Maps` 与 `List<StratagemDefinition> StratagemOptions`（为空时无缝回退既有 `Map` 与 `Map.Stratagem`），`PvpRoomInfo` 与 `PvpHandshakePayload` 已携带 `MapId` / `MapHash`，使 Phase 8 新增第二张手绘非对称地图时无需改动联机协议或存档结构。

---

## 5. 测试与验收标准

| 层级 | 验收范围 | 通过门槛 |
| :--- | :--- | :--- |
| **Python 内容与资产** | `build_pvp_content.py`（写入 3 军策配置，保持 `MapHash` 稳定或精确更新校验测试）+ `test_pvp_content.py` + `build_pvp_art.py --verify-only` + `pvp_relay_server.py --self-test` + `build_meta_content.py --verify-only` | 全部 PASS |
| **纯 C# 领域与平衡** | `Run-PvpDomainTests` 新增：① 3 大军策功能与克制单测（火计/迷雾清盾减速/急袭鼓舞回饷）；② 3 档名帅 AI 公平视野完整对局单测；③ 6 级段位/连胜/晋阶军功/双键热备损坏恢复/3 套 44 将军阵单测；④ 联机 TCP 一键再战与战吼帧同步单测；`Run-PvpBalanceSim` 全部红线 PASS + 全套 7 个既有领域套件零回退 | 100% PASS |
| **Unity Batchmode 与双分辨率实拍** | `-Target PvpBowang` 新增：大厅 3 档名帅切换、44 将整军编阵与 3 套军阵保存/阵营筛选/3 军策切换、战绩簿弹窗、实战阵营羁绊条与战吼气泡、终局段位与主线军功同步、双端 TCP 一键再战闭环断言与新增截图；`-Target Verify / Meta / EndlessV2 / Roguelite` 全部通过并人工逐张目检 | 全部 0 错 PASS，`database-meta.json` 零修改 |
