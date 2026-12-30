# 博望演武 Phase 5（数值调平 + 归津风美术全面升级 + 双模式联机 + 全游视觉精修）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 修复博望火计逻辑缺陷并用纯 C# 蒙特卡洛仿真完成方案 A/B 数值调平，打通 LAN/6 位房码中继双模式联机（方案 A + 方案 B），将博望 PvP 全面升级对齐最新 `GuijinTheme` / `Game/Guijin/` 夜间美术体系并补齐方案 B 10 将/4 主将/告急回防体验，同时修复全游巡检发现的 3 处视觉瑕疵并完成全游双分辨率实测验收。

**Architecture:** 严格保持 `UnityGame/Assets/Scripts/Domain/` 纯 C# 5 零 UnityEngine 依赖与 `database-meta.json` 零改动。按「先纯 C# 逻辑与仿真闭环 → 再联机双模式领域层 → 再归津美术表现层与全游视觉微调 → 最后全游 Unity 自动化与目视复核」四步分阶段交付。

**Tech Stack:** Unity 6.3 LTS (6000.3.28f1), C# 5 (`.NET 4.x /warnaserror+`), uGUI + `GuijinTheme` + `Game/Guijin/`, Python 3 stdlib + Pillow.

---

### Task 1: 修复 `StratagemRules.cs` 逻辑缺陷、落地调优数值并建立永久 `PvpBalanceSim` 回归套件

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/StratagemRules.cs`
- Modify: `tools/build_pvp_content.py`
- Modify: `tools/test_pvp_content.py`
- Regenerate: `UnityGame/Assets/Resources/Game/pvp-catalog.json`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMirrorBot.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`
- Create: `UnityGame/Tests/PvpBalanceSim.cs`
- Create: `UnityGame/Tests/Run-PvpBalanceSim.ps1`

- [ ] **Step 1: 在 `PvpDomainTests.cs` 增加博望火计充能与火区灼烧失败测试**
  - 构造 `PvpBattleSession`，击杀 `pvp_shield` 与 `pvp_healer` 验证充能高于 `ChargePerFodder` 且达到 `StratagemMaxCharge`；
  - 施放 `CastStratagem` 后验证：1) `pvp_shield`（460 血）不被单次直伤秒杀但承受爆伤 + 0.55s 震慑；2) 随后 3 秒持续受到 `stratagemZones` 火区灼烧伤害且 `pvp_healer` 治疗被中断；3) 战役既有 `Run-ReliefDomainTests.ps1` 15/15 零回归。
- [ ] **Step 2: 修复 `StratagemRules.cs`（最小增量，严守战役零影响）**
  - `ChargeStratagemOnKill`：改为优先识别 `enemy.Definition.Id == "shield" || enemy.Definition.Skill == "shield"`（给 `ChargePerShield`）与 `id == "elite" || id == "healer" || skill == "healer" || skill == "runner"`（给 `ChargePerElite`）。
  - `TryCastStratagem`：新增 `else if (cfg.Id == "bowang_fire_order") kills = ExecuteBowangFire(cfg, target);`。
  - 新增 `ExecuteBowangFire(StratagemDefinition cfg, Point2 target)`：对半径内普通/盾/骑/医敌军造成 `cfg.AreaTotalDamage` 爆伤并施加 `cfg.AreaStunSeconds` 震慑，对 Boss 造成 `BossMaxHealthRatio` 伤害与 `BossStunSeconds` 震慑，同时生成 `DurationSeconds` 持续灼烧并打断军医的 `StratagemZone` 并发射 `"fire"` 事件。
- [ ] **Step 3: 更新 `tools/build_pvp_content.py`、`tools/test_pvp_content.py` 并重新生成 `pvp-catalog.json`**
  - 落地经过仿真验证的 Mode A 与 Mode B 平衡参数（守方 540 饷 / 3.6s、Boss 1280~1480 血与 8 破城伤、斥候 25 粮 60 血、火计 MaxCharge 55、Mode B 初始 520 饷 / 4.0s / 冷却 5.0s / 收益增幅 +0.2~+0.85/s）。
  - 运行 `python tools/build_pvp_content.py` 与 `python tools/test_pvp_content.py` 验证确定性与 `MapHash` 不变。
- [ ] **Step 4: 升级 `PvpMirrorBot.cs`（增加中局守将升阶与满额 6 将防线补位，提升双线 AI 强度）**
- [ ] **Step 5: 编写并运行永久纯 C# 平衡仿真器 `UnityGame/Tests/PvpBalanceSim.cs` + `Run-PvpBalanceSim.ps1`**
  - 跑 40 半场 Mode A（含均衡/重伏兵/多斥候对照）+ 20 局 Mode B，强制断言全部核心健康红线：
    - Mode A：破城率 `<= 45%`、平均余血 `[5.0, 22.0]`、Boss 击杀率 `>= 25%`、火计平均 `>= 0.8 次/半场`、中伏与识破均 `> 0`；
    - Mode B：平均时长 `[85s, 175s]`、平均每方派主将 `>= 0.5`、P0/P1 胜率均 `>= 30%`（无一边倒）。
  - 同时运行 `Run-PvpDomainTests.ps1`、`Run-Tests.ps1 -Simulate`、`Run-ReliefDomainTests.ps1` 验证全绿。

---

### Task 2: 联机双模式（方案 A + 方案 B）全链路打通（领域层 + 传输层 + 单元测试）

**Files:**
- Modify: `UnityGame/Assets/Scripts/Domain/PvpTypes.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMirrorSession.cs`
- Modify: `UnityGame/Assets/Scripts/Domain/PvpMatchController.cs`
- Modify: `UnityGame/Tests/PvpDomainTests.cs`

- [ ] **Step 1: 统一 `PvpMirrorSession.BuildSnapshot(viewerIdx)` 面板语义**
  - 保证无论 `viewerIdx == 0` 还是 `1`，快照中 `Boards[0]` 永远为**观察者己方防线（可见己方伏兵）**、`Boards[1]` 永远为**对手防线（严格过滤对手未暴露伏兵）**；且 `MatchResult.Half1` / `Half2` 保留双方战报供两端正确归属。
  - 在 `PvpTypes.cs` 为 `PvpHandshakeAck` 增加 `public PvpModeKind Mode;`。
- [ ] **Step 2: 扩展 `PvpMatchController.cs` 支持托管 `PvpModeKind.MirrorDualLine`**
  - 构造函数支持 `PvpModeKind mode = PvpModeKind.AsymmetricTwoHalf`（保留旧 3 参重载以兼容全部既有调用）。
  - 握手接受后：若 `Mode == MirrorDualLine`，创建 `MirrorSession = new PvpMirrorSession(...)` 直接进入 `Half1Prep`，将房主/客机指令分别路由到 `MirrorSession.Execute(0, cmd)` / `MirrorSession.Execute(1, cmd)`，并在 10Hz 节拍、`FullSync`、断线 15s 重连恢复时向客机推送 `MirrorSession.BuildSnapshot(1, ...)` 与 `MirrorSession.DrainViewEvents(1, 0/1)`！
- [ ] **Step 3: 在 `PvpDomainTests.cs` 新增 2 组双模式联机测试并验证全通过**
  - `TestMirrorLanTcpFullMatchAndAntiLeak`：真实 `LanPvpTransport` TCP 建房选方案 B → 客机加入 → 双向设伏互相防窥 → 派兵增收 → 断线 15s 挂起与 `FullSync` 恢复。
  - `TestMirrorRelayRoomCodePairing`：通过 `LocalRelayHub` + `RelayPvpTransport` 6 位房间码完成方案 B 跨网联机配对与双向指令同步。
  - 运行 `Run-PvpDomainTests.ps1` 全部通过。

---

### Task 3: 博望 PvP 全面对齐归津夜战美术大改 + 方案 B 操盘补齐 + 全游 3 处视觉瑕疵精修

**Files:**
- Create: `UnityGame/Assets/Scripts/Presentation/PvpGuijinArt.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Field.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Hud.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Mirror.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Lan.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/PvpStage.Overlays.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/MetaHubView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/RaceResultView.cs`
- Modify: `UnityGame/Assets/Scripts/Presentation/EndlessStage.Guijin.cs`

- [ ] **Step 1: 创建 `PvpGuijinArt.cs`（轻量归津夜间图集切片器与缓存，自动随 `PvpStage.Dispose` 释放）**
  - 按 `EndlessStage.Guijin.cs` 精确坐标切出归津玉石阵台（`Pedestal`）、归津核心英雄全身/头像（`Trio`/`HeroesA`/`HeroesB`）、归津全套 PvP 敌军与四大主将（`Guard`/`Assault`/`Strike`/`Warlords`/`Vanguard`/`Legion`）以及 `Bolts`/`Sparks`/`Spirits` 战技特效切片。
- [ ] **Step 2: 升级 `PvpStage.Field.cs` 战场视觉与空间反馈**
  - 24 阵位叠加归津玉石雕花阵台 + 柔和台下暗影；
  - 守方选中阵位/守将时实时绘制**金色攻击射程环** + **140px 伏兵触发圈**；
  - 攻方备战时动态高亮选中路线行军流光与三处敌营已编排兵力清单；
  - 单位切换优先使用 `PvpGuijinArt` 归津夜间精灵 + 柔和接地阴影；斥候叠加**暖金探照光锥 + 「斥」旗标**；Boss 叠加**暗红足底光环 + 顶部大血条与血量数字**；
  - 特效升级为归津 `Bolts` 弹道 + `Sparks` 命中火花 + **伤害飘字** + **博望火计 4 秒烈焰灼烧火区** + **中伏破阵/斥候识破飘字横幅** + **持久「伏破」地标**；
  - 方案 B 切至「视察敌城」时叠加淡绯红**敌境侦察边晕**。
- [ ] **Step 3: 升级 `PvpStage.Hud.cs`、`PvpStage.Mirror.cs`、`PvpStage.Lan.cs` 与 `PvpStage.Overlays.cs`**
  - 顶栏接入 `GuijinTheme.Glass` + 铜线分割 + `IconCastlePath`；博望火计按钮换装为 `CommandSealOrb` / `CommandSealCharged` 圆形径向充能印玺球；
  - 全部页签/路线/梯队高亮统一改用 `AppTheme.SelectTab` / `AppTheme.SetFinish`；
  - 方案 B 补齐：**10 将预备翻页（`PvP_镜像翻页将`）+ 4 主将切换（`PvP_镜像切主将`）+ 6 张图文收益发兵卡 + 视察敌城时的闪烁「⚠ 我方告急 · 一键回防」按钮（`PvP_我方告急回防`）**；
  - 方案 B 全面兼容 **LAN / 6 位房码中继联机**（`PvpStage.Lan.cs` 建房页新增 `PvP_模式_方案A` / `PvP_模式_方案B` 模式选择；`IsMirrorMode` 自动同时覆盖单机 `MirrorBot` 与联机 `MirrorDualLine` 会话！）。
- [ ] **Step 4: 修复全游 3 处遗漏视觉瑕疵（最小精准修改）**
  - `MetaHubView.cs`：宽屏 `2400×1080` 下为帅帐底图补充两翼延展 + 深墨 `UiEdgeFeather` 软羽化，消除左右硬切色带；
  - `RaceResultView.cs`：收紧军功奖励条文本与宽度，消除 `新达 5 / 项可领！` 折行；
  - `EndlessStage.Guijin.cs`：微调两翼 `岸边渐暗` 遮罩以柔和隐藏镜像接缝。

---

### Task 4: 全游 Unity 自动化验收、双分辨率实拍与人工目视复核

**Files:**
- Modify: `UnityGame/Assets/Editor/UiPvpChecks.cs`

- [ ] **Step 1: 扩展 `UiPvpChecks.cs` 验收断言与截图覆盖**
  - 验证方案 A 博望火计在实战中真实蓄满并成功释放火区、方案 B 10 将翻页/切主将/图文发兵卡/敌城边晕/告急预警，以及**联机房切至方案 B 后通过 6 位房码完成双线互攻双端联机**；
- [ ] **Step 2: 执行全量自动化回归门禁**
  - Python 校验：`build_pvp_content.py --verify-only`、`test_pvp_content.py`、`pvp_relay_server.py --self-test`、`build_meta_content.py --verify-only`
  - 纯 C# 领域 + 仿真：`Run-PvpBalanceSim.ps1`、`Run-PvpDomainTests.ps1`、`Run-Tests.ps1 -Simulate`、`Run-MetaDomainTests.ps1`、`Run-ReliefDomainTests.ps1`、`Run-RogueliteDomainTests.ps1`、`Run-ExpansionDomainTests.ps1`、`Run-StoryDomainTests.ps1`、`Run-EndlessV2Tests.ps1`
  - Unity 实机批量校验：`Build-Game.ps1 -Target PvpBowang`、`-Target Verify`、`-Target Meta`、`-Target EndlessV2`、`-Target Roguelite`
- [ ] **Step 3: 逐张目视复核更新后的 `1920×1080` 与 `2400×1080` 全游关键截图**
  - 核查帅帐宽屏、战役结算军功条、归津宽屏、博望新归津战场（守方射程/伏圈、攻方路线高亮、博望火计烈焰、伤害飘字、Boss 大血条、方案 B 图文卡与敌城边晕、联机房双模式开关），确认零穿帮、零折行、零重叠后收官汇报。
