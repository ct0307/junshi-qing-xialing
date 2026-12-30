# 军师请下令 — PvP 演武 Phase 4（方案 B 镜像双线互攻 + 跨网 6 位房间码中继 `RelayPvpTransport`）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 基于 Phase 1–3 底座零破坏扩展**方案 B（镜像「双线互攻」博望对垒，含发育 vs 施压经济收益循环、双战场视野切换与严密双向防窥）**与**跨网 6 位房间码中继传输层（`RelayPvpTransport` + 零依赖 Python 参考中继服务 `tools/pvp_relay_server.py`）**，接入演武大厅与联机房界面，并通过纯 C# 真实 Socket 测试、Unity UI 自动化双分辨率截图与既有全量回归。

**Architecture:** 复用 `PvpTypes.cs` 预留的 `TargetBoardIndex`、`AttackerUnitCard.IncomeBonusPerSecond` 与 `PvpFilteredSnapshot.Boards[]` 契约：在 `pvp-catalog.json` 追加向后兼容的 `MirrorUnitCards` 与 `MirrorBalance`；纯 C# 5 新增 `PvpMirrorSession.cs`（双 `PvpBattleSession` 镜像引擎）、`PvpMirrorBot.cs`（双线互攻公平视野陪练 AI）与 `RelayPvpTransport.cs`（6 位房间码 TCP 中继客户端 + `CREATE`/`JOIN`/`REJOIN` 协议）；表现层新增 `PvpStage.Mirror.cs` 扩展双战场顶栏对照与一键切屏 HUD，并在 `PvpStage.Lan.cs` 追加「跨网 6 位房间码」页签。

**Tech Stack:** C# 5（Domain，无第三方依赖）、Python 3 标准库（`tools/build_pvp_content.py`、`tools/pvp_relay_server.py`）、Unity 6.3 LTS uGUI、`UiCheckOutput`。

---

## 文件结构总览

| 动作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Modify | `tools/build_pvp_content.py` & `tools/test_pvp_content.py` | 向 `pvp-catalog.json` 追加 `MirrorUnitCards`（启用真实 `IncomeBonusPerSecond > 0` 发育收益）与 `MirrorBalance`，保持方案 A 字段零改动 |
| Output | `UnityGame/Assets/Resources/Game/pvp-catalog.json` | 重新生成含 `MirrorUnitCards` 与 `MirrorBalance` 的确定性配置 |
| Create | `tools/pvp_relay_server.py` | 零第三方依赖 Python 3 跨网 6 位房间码中继服务器（支持 `CREATE`/`JOIN`/`REJOIN`、房间超时清理与 `--self-test` 环回自检） |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpTypes.cs` | 追加 `PvpModeKind`、`PvpMirrorBalance`、`PvpMirrorResult` 及 `PvpCatalog.MirrorUnitCards` / `MirrorBalance`、`PvpBoardSnapshot.IncomePerSecond`（默认值完全兼容旧方案 A） |
| Create | `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs` | 方案 B 双战场镜像内核：双方同时守己城 + 向敌城派兵增收（发育 vs 施压）、18s 盲布阵、180s 决胜、即时破城与平局四级裁决、双向防窥 `BuildMirrorSnapshot` |
| Create | `UnityGame/Assets/Scripts/Domain/PvpMirrorBot.cs` | 方案 B 公平视野陪练 AI（同步布防设伏 + 权衡发育派兵 vs 攒钱冲 Boss + 斥候破伏 + 强攻号令） |
| Create | `UnityGame/Assets/Scripts/Domain/RelayPvpTransport.cs` | 跨网 6 位房间码 `IPvpTransport` 实现（`CREATE`/`JOIN`/`REJOIN` 握手 + 与 `LanPvpTransport` 同源长度头二进制帧通道 + 测试用轻量内置 `LocalRelayHub`） |
| Modify | `UnityGame/Tests/PvpDomainTests.cs` | 追加方案 B 经济发育收益、双战场双向防窥、双 AI 完整对局、以及 `RelayPvpTransport` 真实 TCP 6 位房间码建房/加房/错码拒接/战中断线 `REJOIN` 恢复测试 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs` | 方案 B 双战场视图切换（「我方防线 / 敌方战场」一键切换 + 双城防对照顶栏 + 守防/派兵增收双态底栏 + 双线终局战报） |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.cs` & `PvpStage.Lan.cs` | 大厅升级为 4 战牌（守城先手 / 攻城先手 / 双线互攻 / 好友联机房）；联机面板增加「局域网直连 / 跨网 6 位房间码」双通道切换 |
| Modify | `UnityGame/Assets/Editor/UiPvpChecks.cs` | 新增方案 B 双战场切屏防窥截图与跨网 6 位房间码联机面板双分辨率截图验收 |

---

## Task 1: 内容配置扩展（`MirrorUnitCards` + `MirrorBalance`）与 Python 参考中继服务

**Files:**
- Modify: `tools/build_pvp_content.py`
- Modify: `tools/test_pvp_content.py`
- Output: `UnityGame/Assets/Resources/Game/pvp-catalog.json`
- Create: `tools/pvp_relay_server.py`

- [ ] **Step 1: 在 `tools/test_pvp_content.py` 追加方案 B `MirrorUnitCards` 与 `MirrorBalance` 校验断言并确认失败**
- [ ] **Step 2: 更新 `tools/build_pvp_content.py` 输出 `MirrorUnitCards`（步卒 `+0.9/s`、盾卫 `+1.5/s`、铁骑 `+1.4/s`、军医 `+1.2/s`、斥候 `+0.3/s`、双 Boss `0.0/s`）与 `MirrorBalance`，重生成 `pvp-catalog.json` 并通过 `--verify-only` 与 `test_pvp_content.py`**
- [ ] **Step 3: 编写零依赖参考中继服务 `tools/pvp_relay_server.py` 并运行 `python tools/pvp_relay_server.py --self-test` 验证 6 位房间码 `CREATE`/`JOIN`/`REJOIN` 与二进制帧透传**

---

## Task 2: 纯 C# 5 方案 B 双战场内核（`PvpMirrorSession.cs` + `PvpMirrorBot.cs`）与 `RelayPvpTransport.cs`

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpMirrorBot.cs`
- Create: `UnityGame/Assets/Scripts/Domain/RelayPvpTransport.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1: 在 `PvpDomainTests.cs` 先写 3 项 Phase 4 失败测试**
  1. `TestMirrorDualLineEconomyAndAntiLeak`：验证发兵增收（`IncomeBonusPerSecond`）、双战场 `Boards.Count == 2`、双向防窥（双方均看不到对方未暴露伏兵与军饷）及即时破城判胜；
  2. `TestMirrorBotVersusBotFullMatch`：验证双 `PvpMirrorBot` 公平视野完成方案 B 完整对局并产出 `PvpMatchResult`；
  3. `TestRelayTransportRoomCodeAndRejoin`：验证 `RelayPvpTransport` 对接真实 TCP `LocalRelayHub`，走通 6 位房间码 `CREATE` → 错码被拒 → `JOIN` 配对 → `PvpMatchController` + `PvpClientSession` 握手开战 → 战中断线 `REJOIN` 恢复与防窥零泄漏。
- [ ] **Step 2: 运行 `Run-PvpDomainTests.ps1` 确认编译失败**
- [ ] **Step 3: 实现 `PvpTypes.cs` 扩展、`PvpMirrorSession.cs`、`PvpMirrorBot.cs` 与 `RelayPvpTransport.cs`**
- [ ] **Step 4: 运行 `Run-PvpDomainTests.ps1` 验证全部 19 项通过**

---

## Task 3: Unity 表现层（4 战牌大厅 + 方案 B 双战场切屏 HUD + 跨网 6 位房间码界面）

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`

- [ ] **Step 1: 升级大厅为 4 战牌横排（守城先手 / 攻城先手 / 双线互攻 / 好友联机房）**
- [ ] **Step 2: 实现 `PvpStage.Mirror.cs`（双战场一键切换「我方防线 ↔ 敌方战场」、顶栏双城防与实时每秒收入对照、底部守防与快速发兵增收操作条、双线终局战报）**
- [ ] **Step 3: 在 `PvpStage.Lan.cs` 扩展「跨网 6 位房间码中继」页签（中继服务器地址 + 生成 6 位房码 + 输入 6 位房码直连加入）**

---

## Task 4: Unity 全流程双分辨率自动化验收、视觉审查与既有仓库全量回归

**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1: 扩展 `UiPvpChecks.cs` 覆盖 4 战牌大厅、方案 B 双线互攻备战/切屏防窥实战/终局战报、以及跨网 6 位房间码中继 UI 截图**
- [ ] **Step 2: 运行全量验证门禁并逐张人工目视审查新增截图**
  - `python tools/build_pvp_content.py --verify-only`
  - `python tools/test_pvp_content.py`
  - `python tools/pvp_relay_server.py --self-test`
  - `./UnityGame/Tests/Run-PvpDomainTests.ps1`
  - `./UnityGame/Tests/Run-Tests.ps1`
  - `./UnityGame/Tests/Run-MetaDomainTests.ps1`
  - `./tools/Build-Game.ps1 -Target PvpBowang`
  - `./tools/Build-Game.ps1 -Target Verify`
  - `./tools/Build-Game.ps1 -Target Meta`
  - `python tools/build_meta_content.py --verify-only`
