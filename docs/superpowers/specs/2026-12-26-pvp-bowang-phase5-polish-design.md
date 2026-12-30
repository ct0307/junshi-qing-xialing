# 《军师请下令》全游美术/逻辑体检与博望演武 Phase 5 三线打磨设计规格

**日期**：2026-12-26  
**基线分支**：`codex/unity-game`（`84bdbdc` + 归津夜战 `GuijinTheme`/`Game/Guijin/` 美术大改 + 博望 PvP P1~P4）  
**零破坏硬约束**：严格保持 `UnityGame/Assets/Resources/Game/database-meta.json` 零修改，保持 5 关战役、无尽演武 V2 RC8/RC9、三将演武 B7、归津志与双键存档完全兼容，不引入第三方框架。

---

## 一、全游体检结论（基于实拍截图与纯 C# 仿真取证）

### 1.1 全游美术巡检发现的遗漏与瑕疵

已逐屏审阅封面、军师帅帐（1920/2400）、名将录、军功簿、军略阵图、战役议策/结算、归津志、归津夜战无尽（1920/2400）及博望演武 20 张截屏，定位出以下真实瑕疵与落差：

| 编号 | 模块与截图证据 | 实测问题 | 优先级 | 处置方案 |
| :--- | :--- | :--- | :---: | :--- |
| **A1** | **博望演武战场 vs 归津夜战**（`00-guijin-action` vs `03-defender-battle` / `10-mirror-own-board`） | 归津夜战已全面升级为真实玉石阵台（`Guijin/Guard`）、统一夜间精修武将/敌军/Boss 图集（`Guijin/Trio/HeroesA/HeroesB/Guard/Assault/Strike/Warlords/Vanguard/Legion`）、专属弹道/命中/魂纹特效（`Bolts/Sparks/Spirits`）、Boss 大血条、伤害飘字、68px 归津琉璃顶栏与 `CommandSealOrb` 印玺球；博望 PvP 仍停留在旧扁平绿圈阵位、老小人贴图、细线弹道、无飘字/无 Boss 大血条、方案 B 纯文字发兵卡 | `P1` | 博望 PvP 全面复用 `GuijinTheme` + `Game/Guijin/` 精灵、玉石阵台、魂纹/火带特效、伤害飘字、Boss 大血条、圆球博望火计印玺与方案 B 图文发兵卡 |
| **A2** | **帅帐主大厅宽屏 `2400×1080`**（`02-main-menu-2400x1080.png`） | 1920 主图之外左右各裸露 ~240px 纯深绿硬切色带，未做宽屏镜像羽化延展 | `P1` | 在 `MetaHubView.cs` 为 `hub_command_tent_bg` 补充与归津/博望一致的两翼镜像延展 + 深墨软羽化（`UiEdgeFeather`），消除宽屏黑绿边 |
| **A3** | **战役结算页军功奖励条折行**（`04-battle-result-merit-1920x1080.png`） | `RaceResultView.cs` 军功条文案拼接后超宽，尾部「新达 5 / 项可领！」换行并贴底边 | `P2` | 精简军功横条展示文案并微调字号/宽度，保证 1920 与 2400 下稳定单行居中不折行 |
| **A4** | **归津无尽宽屏 `2400×1080` 接缝亮影**（`00-guijin-2400x1080.png`） | 两侧镜像延展的城楼屋顶与石桥靠近主图边缘处过亮，镜像对称感偏明显 | `P2` | 仅微调 `EndlessStage.Guijin.cs` 两翼渐暗雾层参数（`FeatherWidth` 改短至贴缝柔和过渡、提高外侧暗度），让两翼山水自然隐入夜雾 |
| **A5** | **博望 PvP 按钮换肤不一致**（`PvpStage.Hud.cs` / `PvpStage.Lan.cs`） | 此前部分 `AppTheme.Button` 页签通过改 `Background.color` 切换高亮，但新 `AppTheme.Button` 已将 `Background` 置为 `alpha=0.01`，视觉表面改由 `GuijinTheme.Face` 承载 | `P1` | 全量改用 `AppTheme.SelectTab` / `AppTheme.SetFinish` 切换漆金/青玉/朱砂/墨色切角器物面 |

---

### 1.2 全游核心逻辑与数值审计结论

全游既有 8 套纯 C# 领域测试（`Run-Tests -Simulate` 141/141、Meta 9/9、Roguelite 11/11、Expansion 20/20、Relief 15/15、Story 11297 断言、EndlessV2 32060 断言、PvP 19/19）均通过，战役/无尽/外循环主线逻辑健壮。但在 **PvP 博望计策逻辑与攻守/双线数值** 上查出 3 个真实逻辑缺陷与 2 组严重数值失衡：

#### 已定位的真实逻辑缺陷（`StratagemRules.cs`）
1. **缺陷 L1（`bowang_fire_order` 未生成火场与震慑）**：`StratagemRules.cs:88-98` 仅分支处理 `rolling_stone` / `wuchao_fire` / `east_wind` / `eight_trigrams`，`bowang_fire_order` 落入 `else ExecuteAreaStratagem`，导致配置的 4 秒持续火带灼烧（`DurationSeconds=4, AreaDamagePerSecond=45`）与 `0.5s` 震慑从未生效。
2. **缺陷 L2（PvP 火计对常规兵种直接秒杀）**：`ApplyStratagemHit` 为战役解压设计，对非 `elite` 非 `Boss` 敌军直接判死；在 PvP 中导致 `pvp_shield`（460 血）、`pvp_cavalry`、`pvp_healer` 被火计一击满血清屏，过于极端。需为 `bowang_fire_order` 增加专属平衡分支（直伤 + 4 秒烈焰火区 + 0.5s 震慑 + 阻断军医治疗 + 对 Boss 按比例重创与 `0.75s` 震慑），**零改动战役五关计策逻辑**。
3. **缺陷 L3（PvP 敌军击杀计策充能漏匹配）**：`ChargeStratagemOnKill` 仅按字面 `id == "shield" / "healer"` 匹配，忽略了 `pvp_shield`、`pvp_healer`、`pvp_cavalry` 的 `Skill` 分类，致使所有 PvP 单位只给最低档 `ChargePerFodder=3`，叠加 `MaxCharge=100` 导致整局 0 次释放。

#### 纯 C# 蒙特卡洛仿真基线 vs 候选调优对比（40 半场 Mode A + 20 局 Mode B）

| 指标 | Mode A 现状基线 | Mode A 调优目标 | Mode B 现状基线 | Mode B 调优目标 |
| :--- | :---: | :---: | :---: | :---: |
| **破城率 / 提前终局** | **100%**（全员 0/30） | **15% ~ 35%**（均势张力） | **100%**（55s 速崩） | **50% ~ 90%**（中后期破城或残局决胜） |
| **守方平均余血 / 对局时长** | `0.0 / 30`，63.5s | **`8 ~ 16 / 30`**，55~75s | `55.0s`（49~59s） | **`95 ~ 155s`** |
| **Boss 击杀率 / 主将派出** | **0 / 60（0%）** | **30% ~ 65%** 可被集火/中伏击杀 | `0.0 / 人`（来不及派） | **`0.8 ~ 1.8 / 人`** |
| **博望火计释放频率** | **0.00 次 / 半场** | **1.0 ~ 2.0 次 / 半场** | 几乎 0 次 | **1.0 ~ 2.5 次 / 局** |
| **伏兵触发 vs 斥候识破** | `26 vs 14` | 双向博弈均衡（各占 `35%~65%`） | — | — |
| **先后手/双边胜率公平性** | `8 : 8 : 4` | `40% ~ 60%` 对称 | `13 : 7 : 0` | `40% ~ 60%` 对称（实测候选 `10:10:0`） |

---

## 二、Phase 5 三线打磨架构设计

### 模块 1：纯 C# 数值重构与 `PvpBalanceSim` 永久回归套件
- **修复 `StratagemRules.cs`**：
  - `ChargeStratagemOnKill`：兼容 `Skill == "shield"` 与 `Skill == "healer" || Skill == "runner"` 对应 `ChargePerShield` / `ChargePerElite`（完全兼容旧战役敌军 ID）。
  - `TryCastStratagem`：新增 `cfg.Id == "bowang_fire_order"` 专属执行函数 `ExecuteBowangFire`，不秒杀高血盾兵，而是造成 `AreaTotalDamage` 烈焰爆伤 + 附加 `AreaStunSeconds` 短暂震慑 + 生成 `DurationSeconds` 持续火区（每帧灼烧并打断军医回血），Boss 受 `BossMaxHealthRatio` 重创与 `BossStunSeconds` 震慑。
- **确定性更新 `tools/build_pvp_content.py` → `pvp-catalog.json`**：
  - **Mode A**：守方初始军饷 `540`、每秒收益 `3.6`；攻方初始兵粮 `470`、每秒 `0.8`；4 位 PvP Boss 血量校准至 `1280 ~ 1480`、护甲 `0.18 ~ 0.22`、破城伤 `8`；斥候 `60 血 / 108 速 / 25 粮 / 单路 10s 全局 5s`；伏兵触发半径 `140px`、奇袭倍率 `1.95×`；博望火计 `MaxCharge=55`，`ChargePerFodder=5 / Shield=9 / Elite=10 / Boss10%=8`，`AreaTotalDamage=155 / DPS=42 / Duration=4.0s / Stun=0.55s / BossMaxHealthRatio=0.11 / BossStun=0.75s`。
  - **Mode B**：初始军饷 `520`、基础收益 `4.0/s`、上限 bonus `+14.0/s`、发兵冷却 `5.0s`、中立演武波 `26s`、主将冷却 `22s`；重平衡 9 张 `MirrorUnitCards` 的单次编组数、造价与收益增幅（`+0.2 ~ +0.85/s`）。
- **升级 `PvpMirrorBot.cs`**：补齐中局守将升阶与满额预备补防逻辑，使人机在双线模式中具备真实攻防切换与发育压制。
- **落地永久仿真验证套件**：新增 `UnityGame/Tests/PvpBalanceSim.cs` 与 `UnityGame/Tests/Run-PvpBalanceSim.ps1`（独立执行、可复现种子矩阵，涵盖普通均衡、速攻主将、重伏兵、多斥候 4 组策略与 Mode B 20 局对弈，设置健康数值红线断言）。

### 模块 2：联机双模式（方案 A + 方案 B）全链路打通
- **协议向后兼容扩展（`PvpTypes.cs`、`PvpMatchController.cs`、`PvpClientSession.cs`）**：
  - `PvpHandshakeAck` 增加 `public PvpModeKind Mode;`（默认为 `AsymmetricTwoHalf = 0`，旧客户端/旧测试 100% 兼容）。
  - `PvpMatchController` 构造函数新增可选参数 `PvpModeKind mode = PvpModeKind.AsymmetricTwoHalf`，新增 `public PvpModeKind Mode { get; private set; }` 与 `public PvpMirrorSession MirrorSession { get; private set; }`。
  - 当 `Mode == PvpModeKind.MirrorDualLine` 时：
    - 握手完成后跳过攻守双帅页（或沿用 10 将阵容）直接进入 `PvpMirrorSession` 的 `Half1Prep`（18s 双线盲布阵）；
    - 房主指令路由至 `MirrorSession.Execute(0, cmd)`，客机指令路由至 `MirrorSession.Execute(1, cmd)`；
    - 10Hz 快照与 `FullSync` 自动调用 `MirrorSession.BuildSnapshot(1, fullReveal, seq)` 下发给客机（客机视角自动将 `Boards[0]`/`Boards[1]` 按自身索引对齐或保留 `OwnerBoardIndex` 语义：规定 `BuildSnapshot(viewerIdx)` 始终保证 `Boards[0] = 观察者己方防线`、`Boards[1] = 敌方战场`，客机与单机体验完全一致！）；
    - 完整复用 15 秒断线挂起保护与重连 `FullSync` 恢复！
- **好友联机房 UI 升级（`PvpStage.Lan.cs`）**：
  - 局域网建房卡与跨网 6 位房码建房卡均新增**模式切换开关**（`PvP_模式_方案A`：`方案 A · 非对称攻守` / `PvP_模式_方案B`：`方案 B · 镜像双线互攻`），通过 `AppTheme.SelectTab` 高亮当前模式；客机加入后根据 `LatestLocalSnapshot.Mode` 自动切换为方案 A 或方案 B 战场 HUD（无需客机手动选模式）。

### 模块 3：博望 PvP 全面对齐归津夜战美术大改 + 方案 B 操盘补齐 + 全游 3 处美术精修
1. **博望夜战视觉全面接入 `Game/Guijin/` 与 `GuijinTheme`（新增轻量工具 `PvpGuijinArt.cs`）**：
   - **统一夜间精灵映射**：优先加载 `Game/Guijin/` 精修夜间图集（`Trio`/`HeroesA`/`HeroesB` 覆盖关羽/赵云/张飞/周瑜/诸葛亮/吕蒙/张辽/黄忠/孙尚香/司马懿/马超/典韦/郭嘉/夏侯惇/甘宁等核心将；`Guard`/`Assault`/`Strike`/`Warlords`/`Vanguard`/`Legion` 覆盖步卒/盾卫/铁骑/军医及吕布/张辽/司马懿/张角四大 Boss），未在归津图集中的将领无缝回退 `CharactersRelief` 与 V4 `PortraitsShowcase`。
   - **真实玉石雕花阵台**：24 个阵位底部叠加 `Guijin/Guard` 裁切的玉石阵台（`guijinArt[9]`）+ 柔和落地暗影；8 个林隘伏点叠加呼吸青雾与玉金「伏」印。
   - **空间态势可视化**：
     - 守方选中武将或空阵位时，地图实时渲染**金色攻击射程环** +（若为伏点）**140px 伏兵触发圈**；
     - 攻方备战选路时，当前路线亮起**动态流光方向箭标**，三处敌营入口实时更新已编排兵力标签；
     - 斥候附加**暖金火把探照光锥 + 「斥」旗徽**；4 位 Boss 附加**暗红足底光环 + 醒目宽血条与血量数字**；所有单位补落地暗影；
     - 战斗特效全面升级：复用 `Guijin/Bolts`、`Sparks`、`Spirits` 渲染弹道与命中火花；新增**跳动伤害数字飘字**、**博望火计 4 秒烈焰灼烧火区特效**、**中伏破阵/斥候识破飘字横幅**以及被识破伏点的**持久「伏破」地标**。
   - **归津琉璃顶栏 & 博望火计印玺球**：顶栏改用 `GuijinTheme.Glass` + 铜线分割 + `IconCastlePath` + 军饷金标；博望火计按钮升级为 `CommandSealOrb` / `CommandSealCharged` 圆形径向蓄能印玺球；全界面页签与按钮状态统一改用 `AppTheme.SelectTab` / `AppTheme.SetFinish`。
   - **方案 B 完整操盘与敌城视觉区分**：
     - 方案 B 预备将区增加 `前5将 / 后5将` 切换键（`PvP_镜像翻页将`），10 将全部可调遣；
     - 主将卡新增循环切换键（`PvP_镜像切主将`），可在 **吕布 / 张辽 / 司马懿 / 张角** 间自由切换；
     - 6 张跨线发兵卡升级为**带归津兵种图标 + 收益绿标胶囊 + 冷却遮罩条**的精致战卡；
     - 切至「视察敌城」时，屏幕四周叠加淡绯红**敌境侦察边晕**；当我方城防受损或有敌军进度 `>= 0.72` 逼近城门时，顶栏弹出醒目红色闪烁警报键 **`PvP_我方告急回防`**（一键切回我方防线）。
2. **全游 3 处遗漏美术瑕疵同步修复**：
   - `MetaHubView.cs`：为 `hub_command_tent_bg` 增加宽屏两翼镜像延展 + 深墨 `UiEdgeFeather` 软羽化（消除 `2400×1080` 左右硬切纯绿条）。
   - `RaceResultView.cs`：精简军功横条尾缀并微调布局，根治 `04-battle-result-merit` 折行贴边问题。
   - `EndlessStage.Guijin.cs`：微调两翼 `岸边渐暗` 雾罩与内侧羽化，柔化 `00-guijin-2400x1080` 镜像接缝。

---

## 三、验收门禁（纯 C# 模拟 → 实现 → 全游实测）

1. **纯 C# 领域与仿真门禁**：
   - `python tools/build_pvp_content.py --verify-only` & `python tools/test_pvp_content.py` & `python tools/pvp_relay_server.py --self-test`
   - `python tools/build_meta_content.py --verify-only`（确认 `database-meta.json` 零修改）
   - `Run-PvpBalanceSim.ps1`（Mode A 40 半场 + 策略矩阵 + Mode B 20 局全部落入健康数值红线）
   - `Run-PvpDomainTests.ps1`（含方案 B 联机端到端 + 博望火计火区灼烧/充能单测）
   - 全游 7 套既有领域回归（`Run-Tests -Simulate`、`Meta`、`Roguelite`、`Expansion`、`Relief`、`Story`、`EndlessV2`）
2. **Unity 全游 UI 与视觉实测门禁**：
   - `Build-Game.ps1 -Target PvpBowang`（覆盖方案 A/B 归津新视觉、博望火计实放、方案 B 10 将翻页/切主将/告急回防、LAN + Relay 双模式联机实测）
   - `Build-Game.ps1 -Target Verify` / `-Target Meta` / `-Target EndlessV2` / `-Target Roguelite`
   - 人工目视复核所有关键 `1920×1080` 与 `2400×1080` 更新截图（含帅帐宽屏、战役结算军功条、归津宽屏、博望全新夜战战场/方案 B 图文卡/敌城侦察边晕/联机双模式房）。
