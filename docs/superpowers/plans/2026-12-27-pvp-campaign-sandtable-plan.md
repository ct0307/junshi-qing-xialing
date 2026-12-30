# 《军师请下令》PvP「沙盘会战 · 军师对弈」详细实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use `executing-plans` or `subagent-driven-development` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 用全新的 8～12 分钟实时战略玩法 **「沙盘会战 · 军师对弈」** 彻底替换旧塔防式 PvP（攻守/双线模式），落地 7 节点·10 边·6 伏点对称拓扑沙盘、6 将主力军团上路拦截与阵前斗将、实时粮道 BFS 断供与运粮车、三态迷雾/疑兵虚旗/伏兵断后与反斥候先手暴起、三档公平视野军师 AI、LAN & 6 位房码跨网联机、以及 6 阶排位难度封顶与主线军功反哺。

**Architecture:** 在 `UnityGame/Assets/Scripts/Domain/` 新建完全独立于旧塔防 `BattleSession` 的纯 C# 5 领域引擎家族（`PvpCampaign*`），严格保持 `BattleSession.cs`、`CombatSystem.cs`、`ExpandedSkills.cs`、`StratagemRules.cs`、`BattleSession.PvpHooks.cs` 与 `database-meta.json` **零改动**，确保五关战役、三将 B7 与无尽演武 V2 RC8 零回归。完整复用 3 张 `1920×1080` 手绘底图、`PvpGuijinArt`（44 将归津立绘 + 16 器物）、`LanPvpTransport`、`RelayPvpTransport`、`LoopbackPvpTransport`、`PvpStorage` 与 `YanyiGame.cs` 对 `PvpStage` 的外部调用契约。

**Tech Stack:**
- 领域层：纯 C# 5（`C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll`）
- 表现层：Unity 6.3 LTS (`6000.3.28f1`) uGUI（`UiFactory`、`AppTheme`、`GuijinTheme`、`UiSkin`）
- 内容管线：Python 3 + Pillow（`tools/build_pvp_content.py`）
- 命令行环境：Windows PowerShell 5.1（**禁止使用 `&&`/`||` 连接符**，使用 `;` 并检查 `$LASTEXITCODE`）

**Spec Reference:** [2026-12-27-pvp-campaign-sandtable-design.md](../specs/2026-12-27-pvp-campaign-sandtable-design.md)

---

## 执行铁律（Helium 动手前必读）

1. **C# 5 严格语法红线**（否则 `csc.exe /langversion:5 /warnaserror+` 编译直接失败）：
   - 禁止 `$""` 字符串插值（用 `+` 或 `string.Format`）；
   - 禁止 `?.` / `??=` / `out var` / `=>` 表达式体成员 / `nameof(...)` / 模式匹配 `is Type x` / 自动属性初始化器 `public int X { get; } = 1;`；
   - 禁止未使用的局部变量或字段（`/warnaserror+` 会把 CS0168/CS0219/CS0414 当错误）。
2. **Unity `JsonUtility` 序列化红线**：
   - 所有跨网络或加载 JSON 的 `[Serializable]` DTO **只能用 `public` 字段与 `List<T>`**，禁止在序列化 DTO 中使用 `Dictionary<,>`、嵌套数组 `T[][]` 或属性。
3. **主线零触碰红线**：
   - 严禁修改 `database-meta.json`、`BattleSession.cs`、`CombatSystem.cs`、`ExpandedSkills.cs`、`StratagemRules.cs`、`BattleSession.PvpHooks.cs`（保留 `BattleSession.PvpHooks.cs` 确保 `BattleSession.cs` 中的 `IsPvpMode` 零改动通过编译）。
   - 严禁修改 `YanyiGame.cs` 中对 `PvpStage` 的构造与生命周期签名：`new PvpStage(ui, logicalRoot, activeDatabase, onClose, botSeed, metaService, pvpStorage)`、`UpdatePlayer()`、`Back()`、`Dispose()`。
   - 严禁修改 `LanPvpTransport.cs`、`RelayPvpTransport.cs`、`LoopbackPvpTransport.cs`、`tools/pvp_relay_server.py`。
4. **PowerShell 执行策略兼容**：若本机禁止执行未签名 `.ps1`，可直接用计划中给出的 `csc.exe` 与 `bin/*.exe` 命令编译运行，严禁绕过系统执行策略。
5. **截图与构建目录规范**：UI 验收截图统一写入 `UiCheckOutput.Prepare("pvp-campaign")`（滚动覆写 `.planning/latest-ui/pvp-campaign/`），严禁向 `docs/ui/` 写入未跟踪 PNG。

---

## 文件结构总览

| 动作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Modify | `tools/build_pvp_content.py` | 升级生成 `UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json`（含三图对称 7 节点 / 10 边 / 6 伏点 / 常规支援兵 / 三大绝计 / 三幕平衡数值），保留 3 张 PNG 拷贝与 `--verify-only` |
| Create | `tools/test_pvp_campaign_content.py` | 校验三图拓扑东西完全对称、坐标位于 `1920×1080` 安全区、伏点绑定合法边、`MapHash` 与 `database-meta.json` 零改动 |
| Output | `UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json` | 沙盘会战运行时配置资源（同时删除旧 `pvp-catalog.json` 及 `.meta` 或在清理 Task 中处理） |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpTypes.cs` | 精简保留传输与排位共享基础类型（`IPvpTransport`、`IPvpJsonCodec`、`PvpPacket`、`PvpPacketKind`、`PvpRoomInfo`、`PvpAiTier`、`PvpMatchWinner`、`PvpEmotePayload`），移除旧塔防专用类型 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignTypes.cs` | 会战核心枚举与全部平铺 `[Serializable]` DTO（图、节点、边、伏点、部曲、支援兵、运粮车、区域特效、指令、防窥快照、结算结果） |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignHeroCatalog.cs` | 只读读取 `database-meta.json` 44 将，确定性映射 5 大兵团职阶、兵力/士气/武力/移速/射程/战法/特技与 2/4 阵营羁绊 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignMapGraph.cs` | 节点-通路索引、主道与跨路小道 Dijkstra 寻路、边进度↔2D 坐标互转、实时粮道 BFS 连通算法与三图地形修饰 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignVision.cs` | 三态视野仲裁（明视野 / 中距模糊尘烟 / 全盲）、疑兵伪装与识破、伏兵潜伏/自动断后/主动 240px 暴起杀斥候/185px 斥候照破、防窥快照与事件裁剪 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignSession.cs` | 30Hz 固定步长权威模拟器（6 将出征/重整/鸣金、沿边推进、路上拦阻、阵前斗将、腹背受敌夹击、要隘占领与 Lv2 矢塔、运粮车、粮道断供、三幕演进、三大绝计与双重决胜） |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignBot.cs` | 三档公平视野军师 AI（初阵曹仁 / 老练张郃 / 毒士司马懿），严格仅读 `CampaignSnapshot` |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignMatchController.cs` | 联机/本地对局控制器：握手校验 `pvp-campaign-v1`、20s 开局密筹、10Hz 防窥快照、事件同步、15s 断线挂起重连、战吼与原地一键再战 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpCampaignClientSession.cs` | 客机联机会话：连接握手、指令上行、快照/事件/战吼消费、3s 心跳 RTT、15s 自动重连 |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpProgression.cs` | 升级为 6 将主力军阵 + 3 大会战绝计 + **按 AI 难度分段排位封顶**（初阵≤200 / 老练≤750 / 毒士与联机无上限，军功全额）+ 旧档平滑迁移 |
| Delete | `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs` 等 6 个旧文件 | 清理旧塔防 `PvpBattleSession`、`PvpMirrorSession`、`AmbushVisionEngine`、`PvpViewFilter`、`PvpBotPlayer`、`PvpMirrorBot` 及对应 `.meta`（保留 `BattleSession.PvpHooks.cs` 不动） |
| Create | `UnityGame/Tests/PvpCampaignTests.cs` + `Run-PvpCampaignTests.ps1` | 全量纯 C# 领域单元测试（≥25 条核心用例），替代旧 `PvpDomainTests.cs` |
| Create | `UnityGame/Tests/PvpCampaignBalanceSim.cs` + `Run-PvpCampaignBalanceSim.ps1` | 三图 60 局蒙特卡洛 8～12 分钟平衡与对称性回归套件，替代旧 `PvpBalanceSim.cs` |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStorage.cs` | 适配 `PvpCampaignCatalog` 与 `CampaignMatchResult` 结算入账，保持双键热备 `yanyi.pvp.v1.main/bak` 兼容旧档 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpLoadoutCareerOverlay.cs` | 升级为 44 将 6 将军阵编成（展示兵团职阶、克制标签与真实 2/4 阵营羁绊预览 + 3 绝计）与新会战战绩簿 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpGuideOverlay.cs` | 更新为「沙盘会战」两步下令首局引导、军师速查指南与名将部曲详情浮窗 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpAudioDirector.cs` & `PvpFeelDirector.cs` | 接入 `CampaignSnapshot` 与会战事件（阵前斗将、腹背受敌、粮道已断、劫粮车、先手暴起、三大绝计） |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage*.cs` & `MetaHubView.cs` | 重构大厅、战略沙盘与粮道渲染、6 将兵牌+3 支援兵+两步军令浮控栏、战术暂停/倍速、LAN & 中继联机房、终局战报；删除 `PvpStage.Mirror.cs` |
| Modify | `UnityGame/Assets/Editor/UiPvpChecks.cs` | 重写 `1920×1080` 与 `2400×1080` 沙盘会战全流程自动化交互与截图验收 |

---

# Milestone M1：内容管线与纯 C# 5 沙盘会战核心引擎

## Task 1: 升级《博望/赤壁/定军山》沙盘会战配置管线与对称性校验

**Files:**
- Modify: `tools/build_pvp_content.py`
- Create: `tools/test_pvp_campaign_content.py`
- Output: `UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json`

- [ ] **Step 1: 编写失败的校验测试 `tools/test_pvp_campaign_content.py`**

```python
"""校验沙盘会战三图对称拓扑配置与底图资源。"""
from __future__ import annotations

import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "UnityGame/Assets/Resources/Game"
CATALOG = GAME / "pvp-campaign-catalog.json"
META_DB = GAME / "database-meta.json"


def main() -> None:
    assert CATALOG.is_file(), f"缺少 {CATALOG}"
    data = json.loads(CATALOG.read_text(encoding="utf-8"))
    assert data["ProtocolVersion"] == "pvp-campaign-v1"
    assert len(data["MapHash"]) == 16

    maps = data["Maps"]
    assert [m["Id"] for m in maps] == ["pvp_bowang", "pvp_chibi", "pvp_dingjun"]

    for m in maps:
        png = ROOT / "UnityGame/Assets/Resources" / (m["MapResource"] + ".png")
        assert png.is_file(), f"缺少底图 {png}"
        with Image.open(png) as img:
            assert img.size == (1920, 1080), f"{m['Id']} 底图尺寸异常: {img.size}"

        nodes = {n["Id"]: n for n in m["Nodes"]}
        assert set(nodes.keys()) == {
            "camp_west", "camp_east",
            "pass_west_mid", "pass_east_mid",
            "pass_center", "pass_north", "pass_south",
        }, f"{m['Id']} 节点集合不符合 7 节点规范"

        for n in nodes.values():
            x, y = n["Position"]["X"], n["Position"]["Y"]
            assert 180 <= x <= 1820 and 140 <= y <= 820, f"{m['Id']} 节点越界: {n['Id']}"

        edges = {e["Id"]: e for e in m["Edges"]}
        assert len(edges) == 10, f"{m['Id']} 应为 10 条边"
        # 严格校验东西逻辑路长对称
        assert edges["e_w_mid"]["TravelLength"] == edges["e_e_mid"]["TravelLength"]
        assert edges["e_wm_c"]["TravelLength"] == edges["e_em_c"]["TravelLength"]
        assert edges["e_w_n"]["TravelLength"] == edges["e_e_n"]["TravelLength"]
        assert edges["e_w_s"]["TravelLength"] == edges["e_e_s"]["TravelLength"]
        assert edges["e_x_nc"]["IsShortcut"] is True
        assert edges["e_x_sc"]["IsShortcut"] is True

        ambushes = m["AmbushSpots"]
        assert len(ambushes) == 6, f"{m['Id']} 应为 6 处伏点"
        for a in ambushes:
            assert a["EdgeId"] in edges, f"{m['Id']} 伏点绑定了未知边: {a}"
            assert 0.15 <= a["EdgeT"] <= 0.85

    strats = {s["Id"]: s for s in data["Stratagems"]}
    assert set(strats.keys()) == {"camp_fire_chain", "camp_eight_mist", "camp_forced_rally"}
    aux = {u["Id"]: u for u in data["AuxUnits"]}
    assert set(aux.keys()) == {"aux_scout", "aux_decoy", "aux_siege"}
    assert META_DB.is_file()
    print("test_pvp_campaign_content PASS")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 运行测试确认失败**

Run: `python tools/test_pvp_campaign_content.py`
Expected: FAIL (`AssertionError: 缺少 .../pvp-campaign-catalog.json`)

- [ ] **Step 3: 改写 `tools/build_pvp_content.py` 生成 `pvp-campaign-catalog.json`**

将 `tools/build_pvp_content.py` 更新为确定性生成 `UnityGame/Assets/Resources/Game/pvp-campaign-catalog.json` 并复制验证 3 张 `1920×1080` 底图 PNG（`MapsPvp/pvp_bowang.png`、`pvp_chibi.png`、`pvp_dingjun.png`）。核心数据结构严格对齐 `PvpCampaignTypes.cs`：
- `ProtocolVersion`: `"pvp-campaign-v1"`
- `MapHash`: 对 3 张图所有 `Nodes`、`Edges`、`AmbushSpots` 做 `sort_keys=True` JSON SHA-256 前 16 位十六进制。
- `Maps`: 3 张战图（坐标与对称路长严格按规格书第 2.2 节写入）：
  - `pvp_bowang`：
    - 节点：`camp_west(235,515)`、`pass_west_mid(568,514)`、`pass_center(960,465)`、`pass_east_mid(1394,464)`、`camp_east(1760,455)`、`pass_north(965,226)`、`pass_south(980,695)`
    - 逻辑路长：`e_w_mid/e_e_mid=360`、`e_wm_c/e_em_c=400`、`e_w_n/e_e_n=620`、`e_w_s/e_e_s=760`、`e_x_nc=270`、`e_x_sc=280`
    - 地形参数：`AmbushPrepSecondsOverride=2.0`（北路伏点）、`SouthFoodMultiplier=1.15`
    - 伏点：`amb_nw(e_w_n, 0.58, 715, 320)`、`amb_ne(e_e_n, 0.42, 1175, 285)`、`amb_sw(e_w_s, 0.56, 695, 688)`、`amb_se(e_e_s, 0.44, 1365, 690)`、`amb_xn(e_x_nc, 0.50, 962, 345)`、`amb_xs(e_x_sc, 0.50, 970, 582)`
    - 每条边附带 `Waypoints`（起止节点坐标 + 中段 1～2 个顺应手绘路线的控制点，确保部队沿底图道路平滑行军）。
  - `pvp_chibi`：
    - 节点：`camp_west(235,512)`、`pass_west_mid(595,510)`、`pass_center(981,502)`、`pass_east_mid(1388,502)`、`camp_east(1748,465)`、`pass_north(1040,205)`、`pass_south(980,752)`
    - 逻辑路长：`e_w_mid/e_e_mid=320`、`e_wm_c/e_em_c=350`、`e_w_n/e_e_n=640`、`e_w_s/e_e_s=780`、`e_x_nc=260`、`e_x_sc=270`
    - 地形参数：`MidFireDamageMultiplier=1.25`、`MidFireSpreads=true`、`SouthScoutRevealRadius=155.0`
    - 伏点：`amb_nw(e_w_n, 0.56, 767, 305)`、`amb_ne(e_e_n, 0.44, 1215, 210)`、`amb_sw(e_w_s, 0.56, 740, 700)`、`amb_se(e_e_s, 0.44, 1365, 712)`、`amb_xn(e_x_nc, 0.50, 1010, 354)`、`amb_xs(e_x_sc, 0.50, 980, 626)`
  - `pvp_dingjun`：
    - 节点：`camp_west(235,515)`、`pass_west_mid(640,535)`、`pass_center(1052,607)`、`pass_east_mid(1350,567)`、`camp_east(1715,455)`、`pass_north(1040,192)`、`pass_south(920,762)`
    - 逻辑路长：`e_w_mid/e_e_mid=420`、`e_wm_c/e_em_c=480`、`e_w_n/e_e_n=660`、`e_w_s/e_e_s=560`、`e_x_nc=260`、`e_x_sc=260`
    - 地形参数：`SouthSpeedMultiplier=1.14`、`NorthVisionBonus=45.0`
    - 伏点：`amb_nw(e_w_n, 0.55, 665, 245)`、`amb_ne(e_e_n, 0.45, 1340, 152)`、`amb_sw(e_w_s, 0.55, 660, 720)`、`amb_se(e_e_s, 0.45, 1260, 740)`、`amb_xn(e_x_nc, 0.50, 1046, 400)`、`amb_xs(e_x_sc, 0.50, 986, 684)`
- `Stratagems`（3 项）：`camp_fire_chain`、`camp_eight_mist`、`camp_forced_rally`（数值严格对齐规格书第 5.3 节）。
- `AuxUnits`（3 项）：`aux_scout`（30 粮，CD 8s，HP 140，速 124，视 340，探伏 185）、`aux_decoy`（35 粮，CD 14s，HP 1，速 76，伪装主力）、`aux_siege`（65 粮，CD 18s，二幕解锁，HP 520，速 64，攻城倍率 2.2）。
- `Balance`：
  - `PrepSeconds=20`, `MaxMatchSeconds=720`, `Act2StartSeconds=180`, `Act3StartSeconds=450`
  - `CampMaxHealth=1000`, `MaxMomentum=1000`, `InitialFood=260`, `BaseCampFoodPerSecond=4.5`
  - `ConvoyStartSeconds=120`, `ConvoyIntervalSeconds=20`, `ConvoyHealth=260`, `ConvoySpeed=58`, `ConvoyDeliverFood=55`, `ConvoyRaidFood=65`, `ConvoyRaidMomentumLoss=25`
  - `SquadRoutMomentumLoss=45`, `OutpostFlipMomentumLoss=35`, `SquadRecoverySeconds=26`, `RedeployCostRatio=0.45`
  - `MaxSimultaneousAmbushes=2`, `AmbushPrepSeconds=2.5`, `AmbushAutoRadius=150`, `AmbushAutoMultiplier=1.75`, `AmbushAutoMoraleHit=25`, `AmbushManualRadius=240`, `AmbushManualMultiplier=1.35`, `AmbushManualMoraleHit=15`, `ScoutRevealRadius=185`, `FogDetectRadius=480`
  - `StratagemMaxCharge=100`, `StratagemPassiveChargePerSecond=1.4`, `OutOfSupplyMoraleLossPerSecond=4.0`, `FlankedDamageBonus=0.25`, `FlankedMoraleLossPerSecond=8.0`, `SnapshotIntervalSteps=3`

- [ ] **Step 4: 生成并校验配置**

Run:
```powershell
python tools/build_pvp_content.py
if ($LASTEXITCODE -ne 0) { throw "build failed" }
python tools/build_pvp_content.py --verify-only
if ($LASTEXITCODE -ne 0) { throw "verify failed" }
python tools/test_pvp_campaign_content.py
if ($LASTEXITCODE -ne 0) { throw "test failed" }
```
Expected: 全部退出码 0，输出 `test_pvp_campaign_content PASS`。

---

## Task 2: 精简共享传输协议 `PvpTypes.cs` 并建立 `PvpCampaignTypes.cs`

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignTypes.cs`

- [ ] **Step 1: 梳理 `PvpTypes.cs` 保留最小共享传输与基础类型**

在 `PvpTypes.cs` 中保留 `LanPvpTransport.cs`、`RelayPvpTransport.cs`、`LoopbackPvpTransport.cs` 与 `PvpProgression.cs` 依赖的全部共享契约（**保持命名空间 `YanyiSandpan.Domain` 与序列化字段名完全不变**）：
- `enum PvpAiTier { Novice = 0, Standard = 1, Master = 2 }`
- `enum PvpPacketKind { Handshake = 1, HandshakeAck = 2, Command = 3, CommandReject = 4, Snapshot = 5, Events = 6, Heartbeat = 7, FullSync = 8, Emote = 9 }`
- `enum PvpMatchWinner { Draw = 0, Host = 1, Client = 2 }`
- `sealed class PvpCommandResult { public bool Ok; public string Error; ... }`
- `sealed class PvpRoomInfo { public string RoomName; public string HostName; public string MapId; public string ProtocolVersion; public string MapHash; public string Endpoint; public int Port; }`
- `sealed class PvpHandshakePayload { public string ProtocolVersion; public string MapHash; public string PlayerName; public List<string> RosterHeroIds; public string StratagemId; }`
- `sealed class PvpHandshakeAckPayload { public bool Accepted; public string Reason; public string ProtocolVersion; public string MapHash; public string MapId; }`
- `sealed class PvpEmotePayload { public int EmoteId; public bool FromHost; public string SenderName; }`
- `sealed class PvpPacket { public PvpPacketKind Kind; public int Sequence; public string PayloadJson; }`
- `interface IPvpJsonCodec`, `interface IPvpTransport`

> 注意：在全部任务完成迁移前，如果旧文件尚未删除，可以先保持 `PvpTypes.cs` 仅增量添加 `Campaign` 字段，直到 **Task 8** 统一清理旧塔防 `PvpBattleSession` 等 6 个文件后再删去 `PvpTypes.cs` 中旧的 `PvpRuleBalance`/`PvpBoardSnapshot` 等废弃类——这样每一个 Task 中间态都能随时 `csc.exe` 零报错编译！

- [ ] **Step 2: 创建 `UnityGame/Assets/Scripts/Domain/PvpCampaignTypes.cs`**

定义全部平铺 `[Serializable]` 数据契约（严格 C# 5，无 `Dictionary` 字段）：

```csharp
using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum CampaignSide
    {
        Neutral = 0,
        West = 1, // 房主默认西方（左大营）
        East = 2  // 客机 / AI 默认东方（右大营）
    }

    public enum CampaignPhase
    {
        Lobby = 0,
        OpeningPrep = 1, // 20s 密筹初阵（单人可随时直接开战）
        Battle = 2,
        MatchResult = 3
    }

    public enum CampaignAct
    {
        Act1Vanguard = 1,  // 0:00 ~ 3:00 前哨争隘
        Act2Standoff = 2,  // 3:00 ~ 7:30 相持谋势
        Act3Showdown = 3   // 7:30 ~ 12:00 天时决战
    }

    public enum SquadClass
    {
        Vanguard = 0,   // 重盾 / 镇守
        Cavalry = 1,    // 铁骑 / 突击
        Archer = 2,     // 强弓 / 狙击
        Strategist = 3, // 谋士 / 奇谋
        Specialist = 4  // 奇兵 / 后勤
    }

    public enum SquadState
    {
        InCamp = 0,     // 大营待命（未出征或已休整完毕）
        Marching = 1,   // 行军中
        Garrisoned = 2, // 固守要隘
        Engaged = 3,    // 正面交锋 / 阵前斗将
        AmbushPrep = 4, // 正在林隘潜伏（2.5s 读条）
        AmbushHidden = 5, // 隐匿设伏态
        Retreating = 6, // 鸣金撤退中
        Recovering = 7  // 败退休整冷却中
    }

    public enum CampaignOrderKind
    {
        None = 0,
        Advance = 1,     // 进军 / 攻隘
        Garrison = 2,    // 固守要隘
        RaidSupply = 3,  // 跨路奇袭 / 劫粮道
        SetAmbush = 4,   // 前往林隘设伏
        Retreat = 5      // 鸣金收兵
    }

    public enum CampaignCommandKind
    {
        SubmitLoadout = 1,        // 同步 6 将军阵 + 绝计（密筹阶段可用）
        SelectStratagem = 2,      // 切换军师绝计（密筹阶段可用）
        LockPrepReady = 3,        // 锁定密筹立即开战
        DeploySquad = 4,          // 派在营名将沿某路/向某节点出征
        IssueSquadOrder = 5,      // 给在场名将下达军令（Advance/Garrison/RaidSupply/SetAmbush/Retreat）
        ManualAmbushStrike = 6,   // 主动先手暴起（240px 内打击敌军且必杀斥候）
        DispatchAuxUnit = 7,      // 派出斥候 / 疑兵 / 护粮冲车
        UpgradeOutpost = 8,       // 升级己方连通要隘至 Lv2
        CastStratagem = 9,        // 施放军师绝计
        RequestRematch = 10       // 终局原地一键再战
    }

    [Serializable]
    public sealed class CampaignNodeDef
    {
        public string Id;
        public string Name;
        public Point2 Position;
        public bool IsCamp;
        public CampaignSide InitialOwner;
        public float FoodPerSecond;
        public float Lv2FoodPerSecond;
        public int UpgradeCost;
        public float Lv2TowerDps;
        public float StratagemChargeBonus;
        public float VisionRadius;
    }

    [Serializable]
    public sealed class CampaignEdgeDef
    {
        public string Id;
        public string NodeA;
        public string NodeB;
        public float TravelLength;
        public bool IsShortcut;
        public string LaneTag; // "north" | "mid" | "south" | "shortcut"
        public List<Point2> Waypoints = new List<Point2>();
    }

    [Serializable]
    public sealed class CampaignAmbushSpotDef
    {
        public string Id;
        public string Name;
        public string EdgeId;
        public float EdgeT; // [0..1] 沿 NodeA->NodeB 的挂载比例
        public Point2 Position;
    }

    [Serializable]
    public sealed class CampaignMapDef
    {
        public string Id;
        public string Name;
        public string Subtitle;
        public string Story;
        public string Theme;
        public string MapResource;
        public float AmbushPrepSecondsOverride;
        public float SouthFoodMultiplier = 1f;
        public float MidFireDamageMultiplier = 1f;
        public bool MidFireSpreads;
        public float SouthScoutRevealRadius;
        public float SouthSpeedMultiplier = 1f;
        public float NorthVisionBonus;
        public List<string> RecommendedRoster = new List<string>();
        public List<CampaignNodeDef> Nodes = new List<CampaignNodeDef>();
        public List<CampaignEdgeDef> Edges = new List<CampaignEdgeDef>();
        public List<CampaignAmbushSpotDef> AmbushSpots = new List<CampaignAmbushSpotDef>();
    }

    [Serializable]
    public sealed class CampaignStratagemDef
    {
        public string Id;
        public string Name;
        public string Description;
        public float Radius;
        public float DurationSeconds;
        public float Dps;
        public float MoraleDrainPerSecond;
        public float SlowRatio;
        public float HasteBonus;
        public float InstantMoraleBoost;
        public bool BlocksSupplyAndRoad;
        public bool CloaksAlliesAndBreaksFlank;
    }

    [Serializable]
    public sealed class CampaignAuxUnitDef
    {
        public string Id;
        public string Name;
        public string Kind; // "scout" | "decoy" | "siege"
        public int FoodCost;
        public float CooldownSeconds;
        public int UnlockAct;
        public float MaxHealth;
        public float MoveSpeed;
        public float AttackDamage;
        public float SiegeMultiplier;
        public float VisionRadius;
        public float RevealAmbushRadius;
    }

    [Serializable]
    public sealed class CampaignBalanceConfig
    {
        public int PrepSeconds = 20;
        public int MaxMatchSeconds = 720;
        public int Act2StartSeconds = 180;
        public int Act3StartSeconds = 450;
        public float CampMaxHealth = 1000f;
        public float MaxMomentum = 1000f;
        public float InitialFood = 260f;
        public float BaseCampFoodPerSecond = 4.5f;
        public float ConvoyStartSeconds = 120f;
        public float ConvoyIntervalSeconds = 20f;
        public float ConvoyHealth = 260f;
        public float ConvoySpeed = 58f;
        public float ConvoyDeliverFood = 55f;
        public float ConvoyRaidFood = 65f;
        public float ConvoyRaidMomentumLoss = 25f;
        public float SquadRoutMomentumLoss = 45f;
        public float OutpostFlipMomentumLoss = 35f;
        public float SquadRecoverySeconds = 26f;
        public float RedeployCostRatio = 0.45f;
        public int MaxSimultaneousAmbushes = 2;
        public float AmbushPrepSeconds = 2.5f;
        public float AmbushAutoRadius = 150f;
        public float AmbushAutoMultiplier = 1.75f;
        public float AmbushAutoMoraleHit = 25f;
        public float AmbushManualRadius = 240f;
        public float AmbushManualMultiplier = 1.35f;
        public float AmbushManualMoraleHit = 15f;
        public float ScoutRevealRadius = 185f;
        public float FogDetectRadius = 480f;
        public float StratagemMaxCharge = 100f;
        public float StratagemPassiveChargePerSecond = 1.4f;
        public float OutOfSupplyMoraleLossPerSecond = 4.0f;
        public float FlankedDamageBonus = 0.25f;
        public float FlankedMoraleLossPerSecond = 8.0f;
        public int SnapshotIntervalSteps = 3;
    }

    [Serializable]
    public sealed class PvpCampaignCatalog
    {
        public int SchemaVersion = 2;
        public string ProtocolVersion = "pvp-campaign-v1";
        public string MapHash;
        public List<CampaignMapDef> Maps = new List<CampaignMapDef>();
        public List<CampaignStratagemDef> Stratagems = new List<CampaignStratagemDef>();
        public List<CampaignAuxUnitDef> AuxUnits = new List<CampaignAuxUnitDef>();
        public CampaignBalanceConfig Balance = new CampaignBalanceConfig();

        public CampaignMapDef FindMap(string mapId)
        {
            if (Maps == null || Maps.Count == 0) return null;
            if (!string.IsNullOrEmpty(mapId))
            {
                CampaignMapDef hit = Maps.Find(m => m != null && m.Id == mapId);
                if (hit != null) return hit;
            }
            return Maps[0];
        }

        public CampaignStratagemDef FindStratagem(string id)
        {
            if (Stratagems == null || Stratagems.Count == 0) return null;
            if (!string.IsNullOrEmpty(id))
            {
                CampaignStratagemDef hit = Stratagems.Find(s => s != null && s.Id == id);
                if (hit != null) return hit;
            }
            return Stratagems[0];
        }

        public CampaignAuxUnitDef FindAux(string id)
        {
            if (AuxUnits == null || string.IsNullOrEmpty(id)) return null;
            return AuxUnits.Find(u => u != null && u.Id == id);
        }
    }

    [Serializable]
    public sealed class CampaignCommand
    {
        public CampaignSide Side;
        public CampaignCommandKind Kind;
        public string HeroId;
        public string TargetNodeId;
        public string TargetAmbushId;
        public string AuxUnitId;
        public string StratagemId;
        public CampaignOrderKind OrderKind;
        public Point2 TargetPoint;
        public List<string> HeroIds = new List<string>();
    }

    [Serializable]
    public sealed class CampaignOutpostStateDto
    {
        public string NodeId;
        public CampaignSide Owner;
        public int Level;
        public float CaptureProgress; // -100..+100（负=西军占领进度，正=东军）
        public bool SupplyConnected;
        public bool UnderContest;
    }

    [Serializable]
    public sealed class CampaignSquadDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string HeroId;
        public string Name;
        public string Faction;
        public SquadClass Class;
        public SquadState State;
        public CampaignOrderKind OrderKind;
        public string TargetNodeId;
        public string AmbushSpotId;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public float Morale;
        public float RecoveryRemaining;
        public bool OutOfSupply;
        public bool Flanked;
        public bool InDuel;
        public int DuelTargetId;
        public bool ScoutAlertNearby; // 仅对自己隐匿伏兵为 true
        public float DamageDealt;
        public int RoutsCaused;
    }

    [Serializable]
    public sealed class CampaignAuxDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string UnitId;
        public string Kind;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public bool IsDecoy; // 仅己方可见真实标记；对手快照恒为 false
    }

    [Serializable]
    public sealed class CampaignConvoyDto
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string TargetNodeId;
        public Point2 Position;
        public float Health;
        public float MaxHealth;
    }

    [Serializable]
    public sealed class CampaignFogContactDto
    {
        public int ContactId;
        public Point2 Position;
        public string EstimatedScale; // "Heavy"（真主力与疑兵一致，无法从尘烟区分）
    }

    [Serializable]
    public sealed class CampaignZoneDto
    {
        public int ZoneId;
        public CampaignSide Owner;
        public string StratagemId;
        public Point2 Center;
        public float Radius;
        public float RemainingSeconds;
    }

    [Serializable]
    public sealed class CampaignEventDto
    {
        public string Kind; // "duel_start"|"duel_win"|"ambush_auto"|"ambush_manual"|"ambush_spotted"|"decoy_exposed"|"supply_cut"|"convoy_raided"|"convoy_delivered"|"outpost_captured"|"stratagem_cast"|"squad_routed"|"flanked"
        public CampaignSide Side;
        public string HeroId;
        public string Text;
        public Point2 Position;
        public Point2 Target;
        public float Amount;
        public float OccurredAt;
    }

    [Serializable]
    public sealed class CampaignEventBatchPayload
    {
        public List<CampaignEventDto> Events = new List<CampaignEventDto>();
    }

    // 领域层内部运行态容器（不走 JsonUtility 序列化），供 PvpCampaignSession / PvpCampaignVision / PvpCampaignHeroCatalog 共享。
    public sealed class CampaignSquadRuntime
    {
        public int RuntimeId;
        public CampaignSide Side;
        public CampaignHeroProfile Profile;
        public SquadState State;
        public CampaignOrderKind OrderKind;
        public string CurrentNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress; // [0..1]
        public string TargetNodeId;
        public string AmbushSpotId;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float Morale;
        public float RecoveryRemaining;
        public float AmbushPrepElapsed;
        public float OutOfSupplyElapsed;
        public bool OutOfSupply;
        public bool Flanked;
        public bool InDuel;
        public int DuelTargetId;
        public bool ScoutAlertNearby;
        public float AttackCooldown;
        public float SkillCooldown;
        public float ChargeReadyAt;
        public float RallyBuffUntil;
        public float SlowUntil;
        public float DamageDealt;
        public int RoutsCaused;
    }

    public sealed class CampaignAuxRuntime
    {
        public int RuntimeId;
        public CampaignSide Side;
        public CampaignAuxUnitDef Definition;
        public string CurrentNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress;
        public string TargetNodeId;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float AttackCooldown;
        public bool Alive;
    }

    public sealed class CampaignConvoyRuntime
    {
        public int RuntimeId;
        public CampaignSide Side;
        public string TargetNodeId;
        public string CurrentEdgeId;
        public string EdgeFromNodeId;
        public float EdgeProgress;
        public List<string> PlannedNodePath = new List<string>();
        public Point2 Position;
        public float Health;
        public float MaxHealth;
        public bool Alive;
    }

    public sealed class CampaignZoneRuntime
    {
        public int ZoneId;
        public CampaignSide Owner;
        public CampaignStratagemDef Definition;
        public Point2 Center;
        public float Radius;
        public float RemainingSeconds;
        public string AffectedEdgeId;
    }

    public sealed class CampaignRuntimeState
    {
        public PvpCampaignCatalog Catalog;
        public CampaignMapDef Map;
        public PvpCampaignMapGraph Graph;
        public CampaignPhase Phase;
        public CampaignAct Act;
        public float MatchTime;
        public float PhaseTimerSeconds;
        public float WestCampHealth;
        public float EastCampHealth;
        public float WestMomentum;
        public float EastMomentum;
        public float WestFood;
        public float EastFood;
        public float WestFoodPerSecond;
        public float EastFoodPerSecond;
        public float WestStratagemCharge;
        public float EastStratagemCharge;
        public string WestStratagemId;
        public string EastStratagemId;
        public bool WestPrepReady;
        public bool EastPrepReady;
        public List<string> WestRoster = new List<string>();
        public List<string> EastRoster = new List<string>();
        public Dictionary<string, CampaignOutpostStateDto> Outposts = new Dictionary<string, CampaignOutpostStateDto>(StringComparer.Ordinal);
        public List<string> WestSuppliedEdges = new List<string>();
        public List<string> WestCutEdges = new List<string>();
        public List<string> EastSuppliedEdges = new List<string>();
        public List<string> EastCutEdges = new List<string>();
        public List<CampaignSquadRuntime> Squads = new List<CampaignSquadRuntime>();
        public List<CampaignAuxRuntime> AuxUnits = new List<CampaignAuxRuntime>();
        public List<CampaignConvoyRuntime> Convoys = new List<CampaignConvoyRuntime>();
        public List<CampaignZoneRuntime> Zones = new List<CampaignZoneRuntime>();
        public List<CampaignEventDto> StepEvents = new List<CampaignEventDto>();
        public float WestScoutReadyAt;
        public float WestDecoyReadyAt;
        public float WestSiegeReadyAt;
        public float EastScoutReadyAt;
        public float EastDecoyReadyAt;
        public float EastSiegeReadyAt;
        public CampaignSideStats WestStats = new CampaignSideStats { Side = CampaignSide.West };
        public CampaignSideStats EastStats = new CampaignSideStats { Side = CampaignSide.East };
        public CampaignMatchResult Result;
    }

    [Serializable]
    public sealed class CampaignSideStats
    {
        public CampaignSide Side;
        public float RemainingCampHealth;
        public float RemainingMomentum;
        public int OutpostsHeld;
        public int SquadRoutsCaused;
        public int DuelWins;
        public int AmbushTriggers;
        public int ScoutsSpottedAmbushes;
        public int DecoysFooledOrCast;
        public int SupplyCutsCaused;
        public int ConvoysRaided;
        public int StratagemsCast;
        public string MvpHeroId;
        public float MvpHeroDamage;
    }

    [Serializable]
    public sealed class CampaignMatchResult
    {
        public string MatchId;
        public string MapId;
        public PvpMatchWinner Winner;
        public string Reason;
        public float DurationSeconds;
        public CampaignSideStats WestStats;
        public CampaignSideStats EastStats;
    }

    [Serializable]
    public sealed class CampaignSnapshot
    {
        public int Sequence;
        public string MapId;
        public CampaignPhase Phase;
        public CampaignAct Act;
        public float MatchTimeSeconds;
        public float PhaseTimerSeconds;
        public CampaignSide ViewerSide;
        public bool FullReveal;

        public float WestCampHealth;
        public float EastCampHealth;
        public float WestMomentum;
        public float EastMomentum;
        public bool WestPrepReady;
        public bool EastPrepReady;

        // 仅己方可见私密标量（对手不泄露）
        public float OwnFood;
        public float OwnFoodPerSecond;
        public float OwnStratagemCharge;
        public float OwnStratagemMaxCharge;
        public string OwnStratagemId;
        public List<string> OwnRoster = new List<string>();
        public float OwnScoutCooldown;
        public float OwnDecoyCooldown;
        public float OwnSiegeCooldown;

        public List<CampaignOutpostStateDto> Outposts = new List<CampaignOutpostStateDto>();
        public List<string> OwnSuppliedEdgeIds = new List<string>();
        public List<string> OwnCutEdgeIds = new List<string>();
        public List<CampaignSquadDto> OwnSquads = new List<CampaignSquadDto>();
        public List<CampaignSquadDto> VisibleEnemySquads = new List<CampaignSquadDto>();
        public List<CampaignAuxDto> VisibleAuxUnits = new List<CampaignAuxDto>();
        public List<CampaignConvoyDto> VisibleConvoys = new List<CampaignConvoyDto>();
        public List<CampaignFogContactDto> FogContacts = new List<CampaignFogContactDto>();
        public List<CampaignZoneDto> ActiveZones = new List<CampaignZoneDto>();

        public bool HasResult;
        public CampaignMatchResult Result;
        public bool HostRematchRequested;
        public bool ClientRematchRequested;
    }
}
```

- [ ] **Step 3: 确认 `PvpCampaignTypes.cs` 在 C# 5 严格模式下零警告编译**

Run:
```powershell
$sources = @(Get-ChildItem "UnityGame/Assets/Scripts/Domain" -Filter *.cs | ForEach-Object FullName)
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /target:library /reference:System.Web.Extensions.dll /out:UnityGame/Tests/bin/domain_check.dll $sources
if ($LASTEXITCODE -ne 0) { throw "compile failed" }
```
Expected: 退出码 0，零错误零警告。

---

## Task 3: 实现 44 将重铸映射与真实阵营羁绊 `PvpCampaignHeroCatalog.cs`

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignHeroCatalog.cs`
- Create: `UnityGame/Tests/PvpCampaignTests.cs`（首批测试：44 将全覆盖 + 职阶克制 + 2/4 阵营羁绊）

- [ ] **Step 1: 编写失败单测（验证 44 将映射完整性与 4 阵营 2/4 羁绊）**

在 `PvpCampaignTests.cs` 中创建最小运行框架并加入 `TestHeroCatalog44AndFactionSynergy`：
- 读取 `database-meta.json`，对全部 44 将调用 `PvpCampaignHeroCatalog.BuildProfile(hero)`；
- 断言 44 将全部产出合法 `SquadClass`、兵力 `>= 620`、移速 `>= 60`、出征粮草 `80..125`、且 5 大职阶均有代表武将；
- 断言：华佗/鲁肃/刘备 `IsLogistics == true`，吕蒙/陆抗 `IsAmbushSpecialist == true`，诸葛亮/周瑜/司马懿 `CanExposeDecoy == true`；
- 断言：蜀/魏/吴/群 2 将与 4 将羁绊加成倍率严格等于规格书第 4.4 节（`1.08/1.16` 与群雄孤军 `1.10/1.20`）。

- [ ] **Step 2: 实现 `UnityGame/Assets/Scripts/Domain/PvpCampaignHeroCatalog.cs`**

核心公开接口：
- `public sealed class CampaignHeroProfile`：包含 `HeroId`, `Name`, `Faction`, `Class`, `DeployCost`, `MaxHealth`, `AttackDamage`, `AttackInterval`, `MoveSpeed`, `AttackRange`, `VisionRadius`, `SkillCooldown`, `SkillDamageMultiplier`, `SkillMoraleDamage`, `SkillRadius`, `SkillSlowSeconds`, `IsLogistics`, `IsAmbushSpecialist`, `CanExposeDecoy`, `LogisticsFoodBonus`, `RecoverySpeedBonus`, `OutOfSupplyMitigation`, `ClassTag`, `TraitSummary`。
- `public static CampaignHeroProfile BuildProfile(HeroDefinition hero)`：严格按规格书第 4.3 节 `hero.Skill` 分组映射 `SquadClass`，并基于 `hero.Cost`、`hero.Damage`、`hero.Range` 做确定性归一化（确保 44 将同价位总强度均衡，不出现塔防数值溢出）。
- `public static float GetClassCounterMultiplier(SquadClass attacker, SquadClass defender, bool defenderGarrisoned)`：
  - `Cavalry` 打 `Archer/Strategist` → `1.22f`；`Cavalry` 打 `Vanguard` → `0.78f`（重盾克铁骑）；
  - `Archer` 打 `Vanguard` → `1.25f`；`Strategist` 打 `Vanguard` → `1.18f`；
  - `Vanguard` 固守要隘时承伤乘 `0.80f`。
- `public sealed class FactionSynergySnapshot` 与 `public static FactionSynergySnapshot EvaluateSynergy(IList<CampaignSquadRuntime> activeSquads)`：
  - 仅统计在场非 `InCamp`、非 `Recovering` 的己方名将，计算 4 阵营数量与 2/4 档位；
  - 提供 `GetDuelAndSiegeBonus(string faction)`（蜀 `+0.08/0.16`）、`GetBasicBonus(string faction)` & `GetMoraleLossScale(string faction)`（魏 `+0.08/0.16` & `0.88/0.78`）、`GetSkillAndAmbushBonus(string faction)`（吴 `+0.08/0.16`）、`GetQunSoloBonus(bool isolated)`（群 `+0.10/0.20`）。

- [ ] **Step 3: 编译并运行 `PvpCampaignTests.exe` 确认通过**

Run:
```powershell
$sources = @(Get-ChildItem "UnityGame/Assets/Scripts/Domain" -Filter *.cs | ForEach-Object FullName)
$sources += "UnityGame/Tests/PvpCampaignTests.cs"
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll /out:UnityGame/Tests/bin/PvpCampaignTests.exe $sources
if ($LASTEXITCODE -ne 0) { throw "compile failed" }
& "UnityGame/Tests/bin/PvpCampaignTests.exe"
```
Expected: 退出码 0，`TestHeroCatalog44AndFactionSynergy` 通过。

---

## Task 4: 实现战略节点图、寻路与实时粮道 BFS `PvpCampaignMapGraph.cs`

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignMapGraph.cs`
- Modify: `UnityGame/Tests/PvpCampaignTests.cs`（新增 `TestMapGraphSymmetryPathingAndSupplyBfs`）

- [ ] **Step 1: 编写失败单测 `TestMapGraphSymmetryPathingAndSupplyBfs`**

测试覆盖：
1. 对三张图验证东西双方到 `pass_north` / `pass_center` / `pass_south` 的最短主道逻辑路程完全相等；
2. 验证 `FindPath("pass_north", "pass_center", allowShortcuts: true)` 走跨路小道 `e_x_nc`，而 `allowShortcuts: false`（运粮车）禁止走小道；
3. 验证粮道 BFS 断粮：假设西军占领 `pass_west_mid`、`pass_center`、`pass_east_mid`，东军封锁 `e_wm_c`（或占领 `pass_center`），且西军未占南北隘 → `pass_east_mid` 立刻 `SupplyConnected == false`；若西军另外打通了 `pass_north` 与 `pass_center` 之外的合法主道连通（或打退封锁军）→ 立刻恢复 `SupplyConnected == true`。

- [ ] **Step 2: 实现 `UnityGame/Assets/Scripts/Domain/PvpCampaignMapGraph.cs`**

核心公开方法：
- `public CampaignNodeDef GetNode(string nodeId)` / `GetEdge(string edgeId)` / `GetAmbushSpot(string ambushId)`
- `public List<CampaignEdgeDef> GetIncidentEdges(string nodeId)`
- `public string GetOtherNode(CampaignEdgeDef edge, string fromNodeId)`
- `public Point2 SampleEdgePosition(CampaignEdgeDef edge, float t)`（沿 `Waypoints` 弧长线性插值，保证部队视觉上紧贴手绘道路移动）
- `public List<string> FindNodePath(string fromNodeId, string toNodeId, bool allowShortcuts, HashSet<string> blockedEdges, HashSet<string> blockedNodes)`（Dijkstra 按 `TravelLength` 计算最优节点序列）
- `public SupplyNetworkResult ComputeSupplyNetwork(CampaignSide side, Dictionary<string, CampaignSide> nodeOwners, HashSet<string> contestedNodes, HashSet<string> blockedEdges)`：
  - 返回 `ConnectedNodes`、`SuppliedEdgeIds`、`CutEdgeIds`（供引擎判断粮 + UI 渲染金色粮道与闪烁红虚线）。

- [ ] **Step 3: 编译运行 `PvpCampaignTests.exe` 确认通过**

Expected: 全部用例通过，退出码 0。

---

## Task 5: 实现三态迷雾、疑兵伪装、伏兵断后与防窥裁剪 `PvpCampaignVision.cs`

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignVision.cs`
- Modify: `UnityGame/Tests/PvpCampaignTests.cs`（新增 `TestVisionFogDecoyAndAmbushDualTriggers`）

- [ ] **Step 1: 编写失败单测 `TestVisionFogDecoyAndAmbushDualTriggers`**

验证 5 个关键规则：
1. **三态视野与防窥**：敌军在纯迷雾中不出现在快照；进入 `480px` 中距侦知带时只进 `FogContacts` 且 `VisibleEnemySquads` 为空；进入明视野后显示真身；敌方 `OwnFood` / `OwnStratagemCharge` 绝不泄漏。
2. **疑兵真假难辨与识破**：敌方疑兵在 `350px` 中距带显示与真主力完全相同的 `FogContacts("Heavy")`，且敌方不可知 `IsDecoy`；当己方轻骑斥候（`340px`）或谋士（`220px`）靠近时，疑兵当场识破销毁并产生 `decoy_exposed` 事件。
3. **伏兵自动断后截杀**：绑定 `e_w_n` 的伏兵只对 `e_w_n` 路段非斥候敌军生效（绝不误触其他路段）；进入 `150px` 自动跳上大路，打出 `1.75×` 伤害 + `-25` 士气。
4. **伏兵主动先手暴起（反斥候）**：敌斥候距伏点 `220px`（`>185px` 未照破，`<240px` 在暴起圈内）时，触发 `ManualAmbushStrike` → **直接击杀迎面斥候**，并对周边 `240px` 内先头部队造成 `1.35×` 伤 + `-15` 士气。
5. **斥候抢先照破**：不暴起任由斥候走入 `185px`（赤壁南湾 `155px`）→ 伏兵强行显形、失去奇袭、己方士气 `-10`。

- [ ] **Step 2: 实现 `UnityGame/Assets/Scripts/Domain/PvpCampaignVision.cs`**

核心公开方法：
- `public bool IsPointInClearVision(CampaignSide viewer, Point2 pos, CampaignRuntimeState state)`（遍历 `viewer` 的大营、己方要隘、在场名将、斥候；定军山北路高地叠加 `+NorthVisionBonus`；敌方处于敌军 `camp_eight_mist` 寒雾阵内时强制对外界不可见，除非被斥候贴近 `155px`）。
- `public void AdvanceAmbushAndDecoyArbitration(CampaignRuntimeState state, float dt)`（每固定步执行：① 潜伏 2.5s 读条检查 ② 斥候 `185px` 反隐破伏 ③ 绑定边 `150px` 非斥候自动断后跳出 ④ 斥候/谋士识破疑兵 ⑤ 标定 `ScoutAlertNearby` 预警）。
- `public CampaignSnapshot BuildFilteredSnapshot(CampaignRuntimeState state, CampaignSide viewer, bool fullReveal, int sequence)`。
- `public List<CampaignEventDto> FilterEventsForViewer(IList<CampaignEventDto> rawEvents, CampaignRuntimeState state, CampaignSide viewer, bool fullReveal)`。

- [ ] **Step 3: 编译运行 `PvpCampaignTests.exe` 确认通过**

Expected: 全部用例通过。

---

## Task 6: 实现 30Hz 权威会战引擎 `PvpCampaignSession.cs`

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignSession.cs`
- Modify: `UnityGame/Tests/PvpCampaignTests.cs`（新增 `TestSessionDuelFlankSupplyCutConvoyAndVictory`）

- [ ] **Step 1: 编写失败单测 `TestSessionDuelFlankSupplyCutConvoyAndVictory`**

验证核心闭环：
1. **路上拦阻与阵前斗将**：西军关羽与东军张辽沿中路迎面推进 → 在中路相遇自动停步进入 `InDuel == true`，互相扣血扣士气；斩退一方后败方进入 `Recovering`（`26s`）、败方军心 `-45`、胜方全军获 `6s` 士气与移速鼓舞。
2. **腹背受敌与封锁鸣金**：张飞正面顶住吕布，吕蒙从伏点跳出或跨路小道从身后夹击 → 吕布 `Flanked == true`，调用 `IssueSquadOrder(Retreat)` 返回拒绝（`"腹背受敌无法鸣金撤退"`）；若东军对吕布施放 `camp_eight_mist`（八阵迷雾）→ 立即解除 `Flanked` 并允许鸣金脱困！
3. **粮道切断与运粮车劫杀**：西军占 `pass_east_mid` 后，东军断其身后连通 → 西军前线标记 `OutOfSupply == true` 且士气每秒下降 `4.0`；`t ≥ 120s` 后发出的运粮车被劫杀时，劫粮方粮草 `+65`、被劫方军心 `-25`。
4. **三大绝计生效**：`camp_fire_chain` 造成持续灼烧并临时阻断所在边粮道；`camp_eight_mist` 减速+掩护+解夹击；`camp_forced_rally` 群体加移速/士气。
5. **双重决胜**：大营归零判负；军心归零判负；12 分钟超时按 `军心 > 营防 > 要隘数` 裁决。

- [ ] **Step 2: 实现 `UnityGame/Assets/Scripts/Domain/PvpCampaignSession.cs`**

设计要点（固定逻辑步 `Step = 1.0 / 30.0`，确定性 PRNG，无 `System.Random` 时间种子漂移）：
- **构造器**：`public PvpCampaignSession(GameDatabase baseDb, PvpCampaignCatalog catalog, string mapId, IList<string> westRoster, IList<string> eastRoster, string westStratagemId, string eastStratagemId, uint seed = 101u)`
- **核心入口**：
  - `public PvpCommandResult Execute(CampaignCommand cmd)`（完整权限校验：阵营匹配、阶段匹配、冷却/粮草/上限校验）
  - `public void ForceStartBattle()`（20s 密筹结束或双方就绪时开战；若某方密筹期未出任何先锋将，不强行代操但立即保留全额 `260` 粮供战中自由出征）
  - `public void Tick(float deltaSeconds)`（按固定 30Hz 步进：推进幕次与时钟 → 每 0.5s 刷新粮道 BFS → 产粮与军策充能 → 运粮车生成/行军/送达/劫杀 → 名将与支援兵行军/拦截/斗将/夹击/回血回士气/断粮掉士气/败退休整 → 要隘占领与 Lv2 矢塔 → 三大绝计火带/寒雾/鼓舞 → 视野与伏兵/疑兵仲裁 → 军心扣减与胜负判定）
  - `public CampaignSnapshot BuildSnapshot(CampaignSide viewer, bool fullReveal, int sequence = 0)`
  - `public List<CampaignEventDto> DrainViewEvents(CampaignSide viewer, bool fullReveal)`
- **防卡死与数值边界**：
  - 所有浮点运算防 `NaN`/`Infinity`；士气钳制 `[0..100]`、兵力钳制 `[0..MaxHealth]`、军心与营防钳制 `[0..1000]`；
  - 同一名将每秒最多触发 1 次招牌战法冷却判定；`Cavalry` 首次冲锋增益有 `10s` 内置冷却防止反复贴边刷冲锋。

- [ ] **Step 3: 编译运行 `PvpCampaignTests.exe` 确认通过**

Expected: 全部用例通过，零警告。

---

## Task 7: 实现三档军师 AI、联机控制/客机会话与排位难度封顶

**Files:**
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignBot.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignMatchController.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpCampaignClientSession.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpProgression.cs`
- Modify: `UnityGame/Tests/PvpCampaignTests.cs`（新增 AI、Loopback/TCP/Relay 联机、重连锁死、排位封顶测试）

- [ ] **Step 1: 编写失败单测**

在 `PvpCampaignTests.cs` 增加 4 组测试：
1. `TestCampaignBotFairVisionAndPersonas`：三档 AI 仅接收 `CampaignSnapshot`（验证初阵/老练/毒士完整跑通一局至终局，且毒士会派出疑兵、设伏、见 `ScoutAlertNearby` 触发 `ManualAmbushStrike`、低血鸣金）。
2. `TestCampaignControllerLoopbackAndLanReconnect`：复用 `LoopbackPvpTransport` 与 `LanPvpTransport` 跑通握手（协议 `pvp-campaign-v1` + `MapHash` 校验）、20s 密筹同步、战中指令下达、防窥断言、断线 15s 挂起与超时锁死拒绝重握手、战吼与原地一键再战。
3. `TestCampaignRelayPairing`：复用 `RelayPvpTransport` 验证 6 位房码跨网配对。
4. `TestProgressionSixHeroMigrationAndRankCaps`：验证旧 10 将存档平滑截断迁移为 6 将；验证战胜 `Novice` AI 积分封顶 `200`（中郎将）、`Standard` AI 封顶 `750`（征虏将军）、`Master` AI 与联机可突破 `1500+`（军师祭酒）；验证封顶时**主线军功依然全额发放**且 `MatchId` 幂等去重。

- [ ] **Step 2: 实现 `PvpCampaignBot.cs`**

按三档难度差异化决策（严格仅读 `CampaignSnapshot`）：
- **开局出征**：优先派 1 重盾/先锋夺中隘 + 1 铁骑/奇兵夺北/南隘；粮草充裕陆续出齐 6 将。
- **信息战**：`Standard`/`Master` 每 `20~28s` 派轻骑斥候探雾；`Master` 每 `35~45s` 向无己方主力的侧翼派 `aux_decoy` 疑兵虚旗诱敌。
- **伏兵与反斥候**：`Standard` 最多设 1 伏、`Master` 设 2 伏（优先北粮道与跨路小道）；`Master` 侦测到己方隐匿伏兵 `ScoutAlertNearby == true` 时立即执行 `ManualAmbushStrike` 反杀斥候。
- **粮道与保将**：发现己方 `OutOfSupply` 时立刻派最近机动将回援打通粮道；名将血量 `<28%` 且 `!Flanked` 时执行 `Retreat` 鸣金保将；敌方有可见运粮车时派铁骑 `RaidSupply` 截杀；军策蓄满后自动选最优目标点施放。

- [ ] **Step 3: 实现 `PvpCampaignMatchController.cs` 与 `PvpCampaignClientSession.cs`**

- 完全复用既有 `IPvpTransport`、`PvpPacket`、`PvpPacketKind`、`PvpHandshakePayload`、`PvpHandshakeAckPayload`、`PvpEmotePayload`。
- 房主权威校验：客机只能提交 `cmd.Side == CampaignSide.East`，严防跨阵营伪造指令；断线 15s 宽限挂起 + 超时永久锁死拒绝重连握手；`RequestRematch` 双方同意后原地重建 `PvpCampaignSession` 进入 `OpeningPrep`。
- 客机收到握手响应同步 `MapId`，消费 10Hz 快照、事件批、战吼与 3s 心跳 RTT。

- [ ] **Step 4: 升级 `PvpProgression.cs`**

- `MaxLoadoutHeroes = 6`（旧档若读入 `>6` 将，保留前 6 将；保留 `PvpLoadoutSlot.BossCardIds` 旧序列化字段不删除以保证旧 JSON 存档零报错反序列化；若旧档军策为旧 `bowang_fire_order` / `bowang_mist_array` / `bowang_ambush_rally`，自动映射为新 `camp_fire_chain` / `camp_eight_mist` / `camp_forced_rally`，零丢档！）。
- 新增 `SettleCampaignMatch(PvpProfileData profile, CampaignMatchResult result, bool localIsHost, bool isMultiplayer, PvpAiTier aiTier, string opponentLabel)`：
  - `int rankCap = isMultiplayer || aiTier == PvpAiTier.Master ? int.MaxValue : (aiTier == PvpAiTier.Novice ? 200 : 750);`
  - 若 `localWon && profile.RankPoints < rankCap`，按原规则加分但钳制 `Math.Min(rankCap, profile.RankPoints + delta)`；若已达该难度上限则 `delta = 0`（并标注已达当前难度排位上限，引导挑战更高难度或联机），**主线军功照常全额发放**。
- 新增 `PvpProfileData` 累计字段：`TotalSupplyCuts`、`TotalConvoysRaided`、`TotalDuelWins`（向后兼容旧档，缺省为 0）。

- [ ] **Step 5: 编译运行 `PvpCampaignTests.exe` 确认全部通过**

Expected: 全部单元测试通过，零警告。

---

## Task 8: 清理旧塔防 Domain 文件 + 运行 60 局三图蒙特卡洛平衡回归

**Files:**
- Delete: `UnityGame/Assets/Scripts/Domain/PvpBattleSession.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/AmbushVisionEngine.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpViewFilter.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpBotPlayer.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpMirrorBot.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Scripts/Domain/PvpClientSession.cs` (+ `.meta`)
- Delete: `UnityGame/Assets/Resources/Game/pvp-catalog.json` (+ `.meta`)
- Delete: `UnityGame/Tests/PvpDomainTests.cs`, `Run-PvpDomainTests.ps1`, `PvpBalanceSim.cs`, `Run-PvpBalanceSim.ps1`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`（清理不再被引用的旧塔防类型）
- Create: `UnityGame/Tests/PvpCampaignBalanceSim.cs`
- Create: `UnityGame/Tests/Run-PvpCampaignTests.ps1`
- Create: `UnityGame/Tests/Run-PvpCampaignBalanceSim.ps1`

- [ ] **Step 1: 编写 `UnityGame/Tests/PvpCampaignBalanceSim.cs`**

对 `pvp_bowang`、`pvp_chibi`、`pvp_dingjun` 三张图各跑 **20 局**（共 60 局）双 `Standard`/`Master` `PvpCampaignBot` 公平视野完整对弈，打印统计并硬性断言以下数值健康红线：
- 每图平均对局时长：`420s ～ 710s`（约 `7.0 ～ 11.8 分钟`，避免 2 分钟速推或全员拖满 12 分钟）；
- 东西阵营胜率对称：`WestWins` 与 `EastWins` 均落在 `6 ～ 14`（20 局内 `30%～70%`，总 60 局东西胜率差 `≤ 12%`）；
- 机制真实参与度（每图 20 局合计）：
  - 阵前斗将胜利 `≥ 15` 次；
  - 断粮事件触发 `≥ 10` 次；
  - 伏兵截杀与斥候识破/先手暴起均有样本（总计 `≥ 12` 次）；
  - 军师绝计每局释放均值为 **`2.5 ～ 6.0` 次/局**（绝不重演旧版 18 发火计刷屏）。

- [ ] **Step 2: 清理旧塔防 Domain 与旧测试文件，精简 `PvpTypes.cs`**

确认**绝对保留** `BattleSession.PvpHooks.cs`（不动 `BattleSession.cs`）、`LanPvpTransport.cs`、`RelayPvpTransport.cs`、`LoopbackPvpTransport.cs`、`PvpProgression.cs`。

- [ ] **Step 3: 编译并运行 `PvpCampaignTests` 与 `PvpCampaignBalanceSim`，按实测微调数值直至三图红线全绿**

Run:
```powershell
$domain = @(Get-ChildItem "UnityGame/Assets/Scripts/Domain" -Filter *.cs | ForEach-Object FullName)
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll /out:UnityGame/Tests/bin/PvpCampaignTests.exe ($domain + @("UnityGame/Tests/PvpCampaignTests.cs"))
if ($LASTEXITCODE -ne 0) { throw "PvpCampaignTests compile failed" }
& "UnityGame/Tests/bin/PvpCampaignTests.exe"
if ($LASTEXITCODE -ne 0) { throw "PvpCampaignTests run failed" }

& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll /out:UnityGame/Tests/bin/PvpCampaignBalanceSim.exe ($domain + @("UnityGame/Tests/PvpCampaignBalanceSim.cs"))
if ($LASTEXITCODE -ne 0) { throw "PvpCampaignBalanceSim compile failed" }
& "UnityGame/Tests/bin/PvpCampaignBalanceSim.exe" "."
if ($LASTEXITCODE -ne 0) { throw "PvpCampaignBalanceSim run failed" }
```
Expected: 25+ 项单元测试全通过 + 三图 60 局蒙特卡洛回归全部命中健康红线（若数值偏离红线，仅调整 `tools/build_pvp_content.py` 重建 `pvp-campaign-catalog.json` 后重跑，绝不放宽红线）。

---

# Milestone M2：Unity 表现层重构与双分辨率 UI 实测

## Task 9: 适配外循环存档、6 将整军编阵、会战指南与帅帐入口

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStorage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpLoadoutCareerOverlay.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpGuideOverlay.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/MetaHubView.cs`

- [ ] **Step 1: 更新 `PvpStorage.cs`**
  - 将内部引用的 `PvpCatalog` 改为 `PvpCampaignCatalog`，`RecordMatch` 接收 `CampaignMatchResult` 并调用 `PvpProgressionEngine.SettleCampaignMatch(...)`；保留 `MainKey = "yanyi.pvp.v1.main"` / `BackupKey = "yanyi.pvp.v1.bak"` 及高版本只读保护逻辑不变。
- [ ] **Step 2: 更新 `PvpLoadoutCareerOverlay.cs`**
  - 编阵上限从 10 将调整为 **6 将主力军团**（去掉旧“攻城主将 4 选 2”板块，原区域升级为 **当前 6 将兵团职阶配比总览**：重盾/铁骑/强弓/谋士/奇兵后勤计数与缺口建议）；
  - 保留 3 套自存军阵槽、44 将阵营筛选与归津立绘、实时 2/4 真实阵营羁绊预览、以及 3 大会战绝计（`火烧连营` / `八阵迷雾` / `疾行鼓舞`）切换；
  - 战绩簿展示新会战生涯数据（破营/军心胜、斗将斩退、断粮劫车、伏击与识破，以及分图精通和难度排位上限说明）。
- [ ] **Step 3: 更新 `PvpGuideOverlay.cs` 与 `MetaHubView.cs`**
  - `PvpGuideOverlay` 更新为「沙盘会战」3 步非阻塞首局引导（① 点底栏名将出征抢占要隘；② 点场上将再点要隘/小道/林隘下达进军、奇袭劫粮或设伏；③ 盯紧金色粮道线，善用疑兵调虎离山与 Space 战术暂停）+ 完整军师指南 + 名将部曲详情浮窗（展示兵团职阶、兵力、士气、移速、克制关系与招牌战法）。
  - `MetaHubView.cs:301` 将按钮文案更新为 `"沙盘会战 · 军师对弈"`，保留 `pvpEntry.Rect.name = "沙盘演武"` 以兼容既有帅帐布局断言。

---

## Task 10: 适配会战音频导演与归津打击感导演

**Files:**
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpAudioDirector.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpFeelDirector.cs`

- [ ] **Step 1: 更新 `PvpAudioDirector.cs`**
  - 将 `OnPhaseEntered` 与 `SyncSnapshot` 签名切为 `CampaignPhase` / `CampaignSnapshot`，消费 `CampaignEventDto`：
    - `duel_start` / `duel_win` 触发激昂战鼓与斩将提示音；
    - `supply_cut` / `convoy_raided` 触发警报音；
    - `ambush_auto` / `ambush_manual` / `ambush_spotted` / `decoy_exposed` / `stratagem_cast` 触发对应归津战斗音效；
    - 第三幕（`Act3Showdown`）自动提升配乐紧张度。
- [ ] **Step 2: 更新 `PvpFeelDirector.cs`**
  - 严守《归津美术基准》与「减闪模式」开关：对象池零战斗 GC，消费 `CampaignEventDto` 播放：
    - 阵前斗将交叉刀光与单轨横幅（同屏仅 1 个主峰）；
    - 断粮/劫粮车绯红边晕预警；
    - 火烧连营烈焰带、八阵迷雾寒雾环、疾行鼓舞金色光环；
    - 伏兵跃出与先手暴起斩斥候特效。

---

## Task 11: 全量重构 `PvpStage` 沙盘会战舞台（并移除旧双线文件）

**Files:**
- Delete: `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs` (+ `.meta`)
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`

- [ ] **Step 1: 重构 `PvpStage.cs`（大厅 + 生命周期 + 快捷键）**
  - 严格保持 `YanyiGame.cs` 所需的构造器与公开方法签名不变；
  - 大厅精简为单屏直入式设计：顶部（返回帅帐 / 段位战绩 / 6 将整军编阵 / 军师指南 / 减闪开关）+ 3 张战图切换条（博望 / 赤壁 / 定军山）+ 3 档人机名帅选择条 + 2 张大模式战牌（**「单人沙盘会战 · 人机名帅」**〔支持选西营/东营或随机〕与 **「好友联机约战 · 局域网 / 6 位房码」**）+ 底部地形特点速览；
  - 完整保留单人 **Space 战术暂停下令**（暂停态仍允许点名将、点要隘/小道/林隘/浮控条下达全部军令，解暂停瞬间全军同步行动！）、`X` 切 `1×/1.5×/2×`、`1～6` 速选名将、`Q` 瞄准绝计、`B` 鸣金收兵、`V` 先手暴起。

- [ ] **Step 2: 重构 `PvpStage.Field.cs`（战略沙盘可视层）**
  - 渲染 3 张手绘底图（含宽屏 `2400×1080` 左右羽化远翼）；
  - 渲染 **10 条通路与实时粮道连线**：畅通己方粮道绘柔和暖金流线，断粮路段绘高对比闪烁绯红虚线，跨路小道绘青铜虚线；
  - 渲染 **7 座可点击战略节点**（西/东大营带营防条 + 5 座要隘带归属旗帜、Lv1/Lv2 徽章、占领环进度、断粮红标）；
  - 渲染 **6 处林隘伏点**（己方点选名将后亮出青雾可设伏圆环）；
  - 渲染 **名将部曲（归津三头身立绘 + 兵力/士气双条 + 职阶角标 + 斗将/夹击/断粮/隐匿/斥候逼近预警标）**、**运粮车**、**轻骑斥候/疑兵/冲车** 与 **模糊行军尘烟（`FogContacts`）**；
  - 两步点击交互：选中待命名将后点击要隘/路线即出征；选中在场名将后直接点目标要隘（进军/固守）、点跨路小道/敌后要隘（奇袭劫粮）、点林隘（设伏），并在名将身旁弹出紧凑浮控条（固守 / 劫粮 / 鸣金 / 暴起 / 详情）。

- [ ] **Step 3: 重构 `PvpStage.Hud.cs`（顶栏 + 底栏 + 实时指引）**
  - 顶栏（`Y: 0..108`）：退出、**西营 vs 东营双营防条**、**双军心拉锯主条**、幕次与战役时钟（`第一幕 02:14`）、粮草与每秒产粮（`285 (+9.2/s)`）、粮道状态灯（畅通/断粮警报）、减闪/倍速/战术暂停按钮；
  - 底栏（`Y: 862..1080`）：
    - 左区：6 名主力名将兵牌（归津头像 + 职阶标 + 状态：`待命出征 / 行军 / 斗将 / 伏兵 / 休整 Xs`）；
    - 中区：3 种常规支援兵按钮（轻骑斥候 `30粮` / 疑兵虚旗 `35粮` / 护粮冲车 `65粮·二幕解锁`，含路径选择北/中/南与实时冷却条）+ 选中要隘一键升 Lv2 按钮；
    - 右区：归津印玺军师绝计球（充能环 + `瞄准` 慢放选点按钮），密筹阶段提供 3 绝计快捷切换。
  - 左下保留「传令」战吼开关 + 实时 2/4 真实阵营羁绊胶囊。

- [ ] **Step 4: 更新 `PvpStage.Lan.cs` 与 `PvpStage.Overlays.cs`**
  - `PvpStage.Lan.cs` 接入 `PvpCampaignMatchController` 与 `PvpCampaignClientSession`，移除旧方案 A/B 切换按钮（统一为「沙盘会战」建房），保留局域网直连（UDP 扫描 + 手动 IP + 复制/粘贴）与跨网 6 位房码中继，以及 15s 断线重连遮罩；握手时自动携带本地 6 将军阵与所选绝计。
  - `PvpStage.Overlays.cs` 重做终局战报：左侧本局柱石 MVP 归津大立绘，右侧五维双向对比（剩余军心 / 剩余营防 / 击溃敌将 / 断粮与劫车 / 伏击与绝计）+ 军师数据化复盘锦囊 + 段位与主线军功结算条（标明难度封顶提示）+ 原地一键再战。

---

## Task 12: 重写 Unity 双分辨率自动化 UI 与交互验收 `UiPvpChecks.cs`

**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1: 重写 `UiPvpChecks.cs` 覆盖全流程与双分辨率截图**
  - 截图输出统一使用 `UiCheckOutput.Prepare("pvp-campaign")`（滚动写入 `.planning/latest-ui/pvp-campaign/`）；
  - 核心断言清单：
    1. 帅帐「沙盘演武」入口（文案“沙盘会战 · 军师对弈”）与底部 4 联 Dock 零重叠；
    2. 大厅三图切换（博望/赤壁/定军山）、三档名帅切换、6 将整军编阵（验证 44 将筛选、6 将上限、真实 2/4 羁绊预览、3 绝计切换）与段位战绩簿；
    3. 进入单人沙盘会战：验证 20s 密筹、派名将出征、**Space 战术暂停下令**、两步军令（进军中隘 + 跨路奇袭 + 林隘设伏 + 鸣金收兵）、派轻骑斥候与疑兵虚旗、触发阵前斗将与粮道状态渲染、施放军师绝计；
    4. 验证终局战报、段位与主线军功入账、以及 LAN/Relay 联机房界面与真实 TCP 握手进局；
    5. 同步采集 `1920×1080` 与 `2400×1080` 双分辨率关键画面截图并检查核心控件零重叠。

- [ ] **Step 2: 执行 Unity 编译与 `UiPvpChecks` 批处理验收**

Run:
```powershell
./tools/Build-Game.ps1 -Target Verify
if ($LASTEXITCODE -ne 0) { throw "Unity Verify failed" }
& $env:UNITY_EDITOR_PATH -batchmode -quit -projectPath (Resolve-Path "UnityGame").Path -executeMethod UiPvpChecks.Run -logFile ".planning/latest-ui/pvp-campaign-unity.log"
if ($LASTEXITCODE -ne 0) { throw "UiPvpChecks failed" }
```
Expected: Unity 编译零报错、`UiPvpChecks.Run` 退出码 0，打开关键截图目视复核无遮挡、无乱码、粮道与双条清晰可读。

---

# Milestone M3：全仓零回归与跨模型独立交叉审查

## Task 13: 主线五关 / 无尽 V2 RC8 / 内容配置全量回归校验

**Files:**
- Verify only（无代码改动）

- [ ] **Step 1: 运行全部配置校验与纯 C# 领域回归**

Run:
```powershell
python tools/build_pvp_content.py --verify-only
if ($LASTEXITCODE -ne 0) { throw "pvp catalog verify failed" }
python tools/test_pvp_campaign_content.py
if ($LASTEXITCODE -ne 0) { throw "pvp content test failed" }
python tools/build_meta_content.py --verify-only
if ($LASTEXITCODE -ne 0) { throw "meta verify failed" }
python tools/build_game_content.py --verify-only
if ($LASTEXITCODE -ne 0) { throw "game content verify failed" }
```
- 并运行主线 `Run-Tests.ps1`（或等效 `csc.exe` 编译执行 `DomainTests.cs`、`MetaDomainTests.cs`、`EndlessV2Tests.cs`、`EndlessRc7Tests.cs`）与 `PvpCampaignTests.exe`、`PvpCampaignBalanceSim.exe`，确认 `git diff -- UnityGame/Assets/Resources/Game/database-meta.json UnityGame/Assets/Scripts/Domain/BattleSession.cs UnityGame/Assets/Scripts/Domain/CombatSystem.cs` 为空。

---

## Task 14: 触发 Codex L4/L5 独立只读交叉审查并闭环收尾

**Files:**
- Output: `.ai/review-pvp-campaign-01.md`（审查记录）

- [ ] **Step 1: 按 `dual-agent-flow` 流程执行独立只读审查**

Run:
```powershell
$run = "$HOME/.gemini/config/skills/dual-agent-flow/scripts/invoke-codex.ps1"
$paths = @(
  'tools/build_pvp_content.py',
  'UnityGame/Assets/Scripts/Domain/PvpTypes.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignTypes.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignHeroCatalog.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignMapGraph.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignVision.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignSession.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignBot.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignMatchController.cs',
  'UnityGame/Assets/Scripts/Domain/PvpCampaignClientSession.cs',
  'UnityGame/Assets/Scripts/Domain/PvpProgression.cs',
  'UnityGame/Assets/Scripts/Presentation/PvpStage.cs',
  'UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs',
  'UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs',
  'UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs',
  'UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs'
)
$request = @{ Action='review'; ReviewTarget='uncommitted'; Paths=$paths; TaskType='review'; Level='L5' }
$preview = & $run @request -PreviewOnly
$preview
if ($LASTEXITCODE -ne 0 -or $preview -notcontains 'CODEX_STATUS=PREVIEW') { throw '预览未成功' }
$hash = ($preview -match '^PACK_SHA256=' | Select-Object -Last 1) -replace '^PACK_SHA256='
& $run @request -ExpectedDigest $hash -OutputFile '.ai/review-pvp-campaign-01.md'
```
- [ ] **Step 2: 逐条核实审查报告并修复全部有效 P1/P2 缺陷**
  - 重点复核：联机防窥裁剪（无伏兵/疑兵/资源泄漏）、重连状态机安全、结算幂等与排位封顶、C# 5 边界、以及 8～12 分钟均局时长与对称胜率。
  - 修复后重跑 `PvpCampaignTests.exe`、`PvpCampaignBalanceSim.exe` 与 `UiPvpChecks.Run`，全部实测通过后再向用户汇报最终交付证据。
