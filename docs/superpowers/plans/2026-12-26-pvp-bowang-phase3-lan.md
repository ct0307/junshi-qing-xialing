# 军师请下令 — PvP 非对称「攻守演武」Phase 3（纯 .NET 局域网好友房实时联机）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在零第三方联机框架的前提下，基于 .NET 内置 `System.Net.Sockets` 落地局域网好友房完整联机闭环（UDP 房间发现 + 手动 IP 直连兜底 + TCP 长度头帧通道 + 房主权威 10Hz 防窥快照 + 心跳 RTT 指示灯 + 15 秒断线挂起与 `FullSync` 秒级恢复），接入演武大厅真实建房/加房界面并通过真实 TCP Socket 纯 C# 测试与 Unity 双端联机截图验收。

**Architecture:** 传输层实现 `LanPvpTransport : IPvpTransport, IDisposable`（纯 C# 5，放入 `UnityGame/Assets/Scripts/Domain/`）；客机会话由纯 C# 5 `PvpClientSession` 统一托管（握手、心跳 RTT、事件队列、15 秒自动重连与 `FullSync` 恢复）；房主端 `PvpMatchController` 增加 15 秒断线挂起守卫；表现层新增 `PvpStage.Lan.cs` 扩展大厅局域网房界面、顶栏延迟灯、断线重连遮罩与客机 60fps 位置插值，无缝复用既有双视角 HUD 与战场舞台。

**Tech Stack:** C# 5（`System.Net.Sockets` / `System.Threading` / `System.Net.NetworkInformation`）、Unity 6.3 LTS uGUI、`UiCheckOutput`。

---

## 文件结构总览

| 动作 | 路径 | 职责 |
| :--- | :--- | :--- |
| Create | `UnityGame/Assets/Scripts/Domain/LanPvpTransport.cs` | 纯 .NET Socket `IPvpTransport`：UDP 广播/监听（主线程安全回调）、TCP `NoDelay` 长度头帧编解码、断线重连可复接监听与本机局域网 IP 探测 |
| Create | `UnityGame/Assets/Scripts/Domain/PvpClientSession.cs` | 纯 C# 5 客机会话：协议+`MapHash` 握手、命令发送、10Hz 快照与事件消费、3s 心跳 RTT 计算与 15s 自动重连恢复 |
| Modify | `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs` | 房主侧 15 秒断线挂起守卫（`WaitingForReconnect`、`ReconnectGraceRemaining`、`PeerDisconnectedPermanently`）与重连后立即下发 `FullSync` |
| Modify | `UnityGame/Tests/PvpDomainTests.cs` | 新增真实本机 TCP Socket 与 UDP 发现测试、真实 TCP 双端上下半场 + 战中断线 15s 挂起与重连防窥恢复测试 |
| Create | `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs` | 演武大厅「局域网好友房」界面（建房显示本机 IP:Port、局域网扫描列表、手动 IP 输入直连）、断线重连挂起遮罩、房主/客机联机生命周期与客机 60fps 位置平滑插值 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.cs` | 接入 `LanHost` / `LanClient` 模式、远程指令路由、顶栏延迟灯与资源清理 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs` | 客机模式支持基于速度与目标位置的 60fps 平滑插值 |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs` | 顶栏模式胶囊升级为实时 RTT 绿/黄/红延迟灯；客机模式按钮冷却改读本地追踪或快照数据不直接依赖 `Match.ActiveHalf` |
| Modify | `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs` | 客机模式复盘与终局战报完全读取 `LatestLocalSnapshot.Half1Summary` / `MatchResult`，零依赖房主 `Match` 实例 |
| Modify | `UnityGame/Assets/Editor/UiPvpChecks.cs` | 追加局域网好友房面板双分辨率截图 + 真实 Unity 双 `PvpStage` TCP 联机（建房→直连→握手→备战→战中防窥与延迟灯）自动化验收 |

---

## Task 1: 纯 C# 5 `LanPvpTransport.cs` + `PvpClientSession.cs` + 房主 15s 断线挂起守卫

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs`
- Create: `UnityGame/Assets/Scripts/Domain/LanPvpTransport.cs`
- Create: `UnityGame/Assets/Scripts/Domain/PvpClientSession.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1: 在 `PvpDomainTests.cs` 新增 2 项真实 Socket 失败测试**
  1. `TestLanTransportRealTcpAndUdpDiscovery`：真实 `127.0.0.1` TCP 建连、UDP 信标发现与双向分包收发；
  2. `TestLanClientHostFullMatchAndReconnect`：真实 `PvpMatchController` + `PvpClientSession` over `LanPvpTransport`，模拟战中断开 TCP 触发房主 `WaitingForReconnect` 暂停计时、重连后 `FullSync` 防窥恢复并跑通上下半场终局。
- [ ] **Step 2: 运行 `Run-PvpDomainTests.ps1` 确认编译失败**
- [ ] **Step 3: 实现 `LanPvpTransport.cs`、`PvpClientSession.cs` 及 `PvpMatchController.cs` 15 秒断线挂起守卫**
- [ ] **Step 4: 运行 `Run-PvpDomainTests.ps1` 验证全部 16 项通过**

---

## Task 2: `PvpStage.Lan.cs` 与双视角舞台零房主耦合适配（`PvpStage*.cs`）

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`

- [ ] **Step 1: 编写 `PvpStage.Lan.cs`**
  - 局域网好友房面板：左侧「创建好友房（显示本机 IP:Port + 等待好友加入 + 取消建房）」、右侧「局域网房间自动扫描列表（一键加入）+ 手动 IP:Port 输入框直连兜底」；
  - 断线重连遮罩（`WaitingForReconnect` / `IsDisconnectedGraceActive` 实时显示 15s 倒计时，重连后自动消除）；
  - `StartLanHost(int tcpPort, int discoveryPort)` / `JoinLanDirect(string endpoint, int discoveryPort)` 公开入口。
- [ ] **Step 2: 适配 `PvpStage.cs` / `Field.cs` / `Hud.cs` / `Overlays.cs` 完整支持客机远端模式**
  - `PvpStage` 绝不在客机模式下访问 `Match.ActiveHalf`（所有血量、守将、敌军、冷却提示、半场摘要、终局战报全部从 `LatestLocalSnapshot` 与客机本地冷却计时读取）；
  - 顶栏右侧增加绿/黄/红延迟灯（`<60ms` 绿、`60~150ms` 黄、`>150ms` 红）；
  - `PvpStage.Field.cs` 为远端客机的敌军单位启用 60fps 位置平滑插值（`Vector2.Lerp` 消除 10Hz 快照顿挫）。

---

## Task 3: Unity 双端真实 TCP 联机 UI 验收与全量回归

**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1: 扩展 `UiPvpChecks.cs` 覆盖局域网好友房 UI 与真实双端联机闭环**
  - 截图 `08-pvp-lan-room-1920x1080.png`、`08b-pvp-lan-room-2400x1080.png`、`09-pvp-lan-client-battle-1920x1080.png`；
  - 校验双 `PvpStage` 实例通过真实本机 TCP 端口握手、进点将、盲布阵、开战、客机收到 10Hz 快照且零伏兵泄漏、RTT 延迟灯显示正常、断开清理无残留端口。
- [ ] **Step 2: 运行全量验证门禁并逐张人工目视核查新增截图**
  - `./tools/Build-Game.ps1 -Target PvpBowang`
  - `./tools/Build-Game.ps1 -Target Verify`
  - `./tools/Build-Game.ps1 -Target Meta`
  - `./UnityGame/Tests/Run-PvpDomainTests.ps1`
  - `./UnityGame/Tests/Run-Tests.ps1`
  - `./UnityGame/Tests/Run-MetaDomainTests.ps1`
  - `python tools/build_pvp_content.py --verify-only`
  - `python tools/build_meta_content.py --verify-only`
