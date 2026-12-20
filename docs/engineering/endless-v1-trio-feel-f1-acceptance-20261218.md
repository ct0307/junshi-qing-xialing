# 无尽演武 V1.0　F1 打击感与三将样板验收记录（2026-12-18）

> 对应任务书：[endless-v1-trio-feel-f1-20261218.md](endless-v1-trio-feel-f1-20261218.md)。  
> 执行范围：A 批三项遗留修正、B 批共用表现与时钟、C 批关羽/赵云/周瑜 12 组样板、D 批联验。  
> 本轮没有打包、没有提交或推送；所有证据分“代码/规则、画面、音频登记、编辑器性能代理”记录，不以其中一项替代另一项。

## 1. 结论

- **A 批**：镜头位移只在独立视觉层叠加一次；音画共用同一份去重请求；暂停/选牌/战绩/后台保留连破与去重状态。三处均有修前失败日志与修后通过记录。
- **B 批**：无尽动作事件补齐稳定动作键、预计到达模拟时刻、伤害来源、动作根和火区归属；三将命中、持续火伤、重击/终段音画按 T 帧对齐；空挥只在起手播轻风声，无命中主音。
- **C 批**：关羽 G1～G4、赵云 Z1～Z4、周瑜 Y1～Y4 共 12 组真实 BattleSession 事件样板完成。修前/修后各 82 张、94 行采集清单逐行一致；每将一张前后对照板。修前画面由保留的旧演出分支生成（见第 2.2 节），不是旧二进制。
- **D 批**：规则、时钟、输入、五将压力、续守、原模式与音频回归均执行；旧 8 份 v2/v3 样本与 RC1 旧断点仍可回放。真机、人工听感与真实帧时间未验。编辑器无渲染逐 Step CPU 代理 P95 中位数较旧演出分支 +13.5%，已查热点，详见第 6.5 节。

**判定**：代码、规则、自动化和画面样板验收通过；性能代理存在 >10% 的回归记录，真机/人工听感未闭环，不能把本轮写成“真机/听感通过”。

## 2. 基线与证据保护

### 2.1 修前基线

- 开始时保存了 8 个 F1 相关源码快照、SHA256、现有构建状态和日志：`.planning/endless-feel-f1-20261218/before-src/`、`logs/prefix-sha256.txt`。
- 基线三项反例日志：
  - `logs/red-a-f1.log`：兵身期望 `(6,-4)`，实际 `(12,-8)`，证明 `Troop.Layer` 叠加了第二次镜头位移。
  - `logs/red-a2-f1.log`：同一枚弹重复 confirm 后 `mainFlash=2`，证明请求去重后仍从原始事件重复播主光/主音。
  - `logs/red-a3-f1.log`：打开暂停后面板连破 HUD 为空，证明 `ResetTransient` 把整局连破状态一并清掉。
- 基线纯 C# 结果：`EndlessTests OK passed=54067`；`--cards` 135/135；反馈状态 7/7。

### 2.2 修前/修后画面

- 修后：`docs/ui/runtime-endless-feel/20261218-f1-after/`，82 张 PNG + 清单。
- 修前：`docs/ui/runtime-endless-feel/20261218-f1-before/`，82 张 PNG + 清单。
- 两组清单逐行一致（种子、配牌、敌群、路线、标签、帧时刻均同）；修前图在最终源码上通过 `EndlessStage.LegacyTrioFeel` 回到技能收尾版的通用演出分支生成，修后为默认分支。旧二进制没有保留，因此这里是可复现的旧表现分支，不是旧构建产物。
- 逐将前后板：
  - [关羽](../ui/runtime-endless-feel/f1-guan-yu-before-after.png)
  - [赵云](../ui/runtime-endless-feel/f1-zhao-yun-before-after.png)
  - [周瑜](../ui/runtime-endless-feel/f1-zhou-yu-before-after.png)
- 连续批次放在 `.planning/endless-feel-f1-20261218/iterations/` 保留，不作为最终证据引用。

## 3. A 批：三项遗留修正

### A1　镜头位移只叠加一次，预警/焦点/HUD 稳定

- **改动**：移除 `Troop.Layer.anchoredPosition = viewShake`；预警改挂稳定层并按目标绝对位置跟随；视觉层仍是唯一受震层；减闪时镜头位移关闭；对象池复用清空 `Layer` 残差。
- **实测**：固定普通兵与蓄势首领，冻结动作相位并关闭局部受击偏移，指定位移逻辑 `(6,-4)`。
  - 地图 `(6,-4)`、脚底 `(6,-4)`、兵身 `(6,-4)`、血条 `(6,-4)`、预警 `(0,0)`、焦点 `(0,0)`、HUD `(0,0)`。
  - 1920×1080 / 2400×1080 屏幕点反算误差均为 `0.000` 逻辑像素。
- **覆盖**：A 夹具另验证按住第五席、拖动、取消、松手、暂停、减闪、对象池复用；既有 `CloseoutRuntimeChecks` 继续覆盖 1×/2×、全队/第五席、军帐/失焦、减闪不误放专属技。
- **证据**：`logs/final-f1-checks-4-unity.log`；`docs/ui/runtime-endless-feel/20261218-f1-checks-final2/f1-a1-shift.png`；`logs/red-a-f1.log`。
- **未验**：尚未做 Android 真机异形安全区与真实多指触摸。

### A2　音画共用同一份去重结果

- **改动**：`EndlessFeedbackRequest` 保存来源事件；`AdvanceView` 只遍历一次去重请求，音画都从请求驱动；孙尚香同一枚弹按 `AttackSequenceId + Phase` 关联，launch/preview 不进主音，confirm 只产生一次主爆；配套 `endless_blast` 不再重复；两枚独立弹保留各自请求。
- **实测**：
  - 单弹 launch + confirm + 重复 confirm + 两次 blast，跨两帧：原事件 5、去重请求 2、主光 1、音频送播 1、实际播放 1、预算拒播 0。
  - 两枚同帧同点不同 ID 弹：原事件 4、请求 2、主光 2、送播 2，未合并成一枚。
  - 静音：请求 1、主光 1、送播 1、静音未播 1、预算拒播 0。
  - 音序夹具：`telegraph:guan_yu:played → hit:guan.cut:budget → kill:guan.cut:played`；同一动作多目标只保留一次命中主音请求。
- **边界**：`AudioBudgetSkipped` 是送入 `GameAudio` 后未实际起播（含冷却/预算），`AudioBlocked` 单列无音频实例/暂停/关闭；不把播放器冷却当作重复事件去重。
- **证据**：`logs/final-f1-checks-4-unity.log`、`logs/final-f1-checks-4.log`；`logs/red-a2-f1.log`；`docs/ui/runtime-endless-feel/20261218-f1-checks-final2/f1-a1-shift.png`（A2 计数为同一 Unity 检查日志）。
- **未验**：人工听感与真机外放/耳机混音。

### A3　暂停/选牌保留连破，重开清零

- **改动**：`ResetTransient` 不再调用 `feedback.Reset()`，不再清零 `streak/Peak` 与连破 HUD；仍清理震屏、焦点、局部顿帧、短暂笔画与过期位移。`ResetEffects` 仍在新开/重开时清空整局。
- **实测**：
  - 11 连破后依次打开暂停（含减闪切换）、招募、强化、战绩、后台挂起；等待 1.1 实秒后恢复；重复投递旧击杀 ID 不续计；15 模拟步内补第 12 杀，均达到 `combo=12`、`Peak=12`、跨档音效请求 1。
  - 相隔 16 步补杀从 `1` 重计，峰值仍 `11`。
  - 暂停恢复后 `Session.Time` 未推进，旧模拟事件不补播；重开后连破/峰值/HUD 清零。
- **证据**：`logs/final-f1-checks-4-unity.log`；`logs/red-a3-f1.log`。
- **边界**：既有 F0 `CloseoutRuntimeChecks` 的“暂停清空旧连破文字”断言已按本轮 A3 新契约改为“保留连破”；旧 F0 验收记录保持历史，不覆盖。

## 4. B 批：共用接触点、轻重节奏与时钟

- **事件证据**：`RuntimeTypes.BattleEvent` 新增 `ActionKey`、`ImpactAt`、`ActionRoot`、`DamageTag`、`ZoneId`；`BattleSession.Endless` 保留原有规则字段并用独立元数据标注动作根，不把元数据用于排序/选敌；`CombatSystem` 将上下文写入真实 `hit/kill`。
- **三将动作键**：`guan.cut / guan.chain / guan.dragon_shock / guan.back / guan.duel / guan.qi / guan.aftershock`，`zhao.pierce / zhao.return / zhao.echo / zhao.dash / zhao.mark_splash / zhao.turn / zhao.final`，`zhou.fire / zhou.fire.second / zhou.surge / zhou.chibi / zhou.burnout` 等。
- **时间**：主动作在 `ImpactAt` 首个显示帧出现；动作公告到命中之间只使用剩余模拟时间；`Paint` 用当前模拟时刻启动同帧命中光，短尾再用播放时钟；2× 不按实秒重播已过去的 delay。
- **接触**：真实 hit 当帧更新目标状态；重心/胸腹接触点用当前显示位置；伤害判定仍用领域位置。普通枪刺不震，重刀首次有效命中最多 2～3 px，觉醒终段最多 4～6 px；同一动作多目标只触发首个主音/重震。
- **火伤**：火场 `Start` 来自真实动作末端；`Zones` 用实际火区 ID/Start/End 绘制，不提前显示未落地火区；持续跳伤只保留炭红边和余烬，不白闪、不位移、不逐跳播落火音。
- **音频**：三将普通起手走轻风声 `Telegraph`，真实命中才送入主重音；`EndlessFeedbackState` 用 `AttackSequenceId` 记录已播主音，记录上限 4096；同一动作多目标/同帧多跳不再重复主音。原模式的 `GameAudio.Event` 路由保留。
- **自动化**：`F1EventChecks` 接入默认分支，覆盖 12 组动作键/到达时刻/伤害来源；`FeedbackFixtureChecks` 新增同动作多目标与火跳主音；A2 Unity 夹具核实实际送播顺序与拒绝原因。`EndlessTests` 从 54067 增至 **54142**。

## 5. C 批：12 组样板

修前问题集中为：旧分支在公告帧立即画通用线条/爆点，三将共用同一大墨迹；返还/回刺没有独立方向与尾迹；持续火区提前出现、无暗火带/双炭纹；空挥与重击使用同一声音。  
本轮改为：稳定动作键取招、真实 T 帧/尾迹/局部受击、按真实 a→b 路径和火区几何绘制、复用 TrioInk/TrioFlash/Endless 图集与音源池。

| 编号 | 修前问题 | 本轮改动（复用素材） | 实测与证据 | 未验/边界 |
|---|---|---|---|---|
| G1 基础横斩 | 公告即出通用长线，未在命中帧落刃；整排视觉易白闪 | 深墨刃背、白金刃锋、青光内收三层；主光在真实命中帧；逐敌受击，不整排闪白；首次有效重击局部位移+轻震 | `20261218-f1-before/G1_03_hit.png` vs `after/G1_03_hit.png`；`F1EventChecks` G1；EndlessTests 54142 | 真机高密群像素级观感 |
| G2 倒卷 k3 | 回刀与正斩同权重、公告即播完整起手，无独立方向 | 从真实 `back` 终点反向；更短、更轻，碎墨沿回程；同根不重播完整蓄力；不镜像整将 | 前后 `G2_05_hit.png`；`F1EventChecks` G2；A3 保留同根证据 | 真人关声辨认 |
| G3 青龙过关 | 续刀/龙震共用通用爆点；终段标记不独立 | `guan.chain` 与 `guan.dragon_shock` 独立；三破续刀逐段接力，六破只推一圈；部分层可复用不堆叠 | 前后 `G3_07_hit.png`；原有 `MissingCardChecks` 3+3、4+2、3+2 门槛继续通过；F1 G3 | 多人同时在场时的视觉压叠 |
| G4 单刀赴会 | 双刀/刀气没有独立轻重标记；未死缺少外放 | 横斩、单刀、刀气三动作键；真实终点外放刀气；不依赖击杀、不伪造击飞 | 前后 `G4_07_hit.png`；F1 G4；A3 不补播 | 首领受击位移真机观感 |
| Z1 穿阵枪 | 通用线条、单段也会震，枪尖无先行 | 银蓝枪尖先行、窄尾沿真实路径、针状触点；`zhao.pierce` 不震；只给命中者局部反馈 | 前后 `Z1_03_hit.png`；F1 Z1；A2 多目标单主音 | 转向折点真人可读性 |
| Z2 回马枪 k3 | 返刺只加亮，无反向轨迹；整将可能翻面 | 原线反向、起止交换、更细尾迹；独立 `zhao.return`；不翻整将、不多刺 | 前后 `Z2_05_hit.png`；F1 Z2；`F1EventChecks` | 密群下细线可读 |
| Z3 长坂回龙 | 枪印/溅射没有稳定动作归属 | 去程带印，返刺命中带印者才触发 `zhao.mark_splash`；按真实位置展开 | 前后 `Z3_07_hit.png`；F1 Z3；既有 H01 带印/未带印/中途阵亡检查 | 多敌重叠时枪印辨识 |
| Z4 七进七出 | 七段只靠通用闪点，终段不唯一 | `zhao.dash` 尾迹按段缩短；`zhao.final` 只在真实第七段后交叉收束；带牌与无牌对照 | 前后 `Z4_13_hit.png`；F1 Z4（6 次 dash + final 1）；原有双高血不刷满七段 | 极端密群帧率 |
| Y1 落火 | 火区在动作命中前已出现；持续跳伤与普通命中同一闪白 | 火区按真实 `Start` 出现；落地短亮、暗红焦痕/橙焰；持续跳伤用炭红边余烬，不震不顿 | 前后 `Y1_03_hit.png`；F1 Y1；A2 持续火跳来源/主音 | 手机低端火焰叠层 |
| Y2 引炬 k8 | 第二火区与主火混成同一点，提前补爆 | 第二火区用独立 `Id`、`Start`、`zhou.fire.second`；只在真实第二火落地时亮第二点；主次层次 | 前后 `Y2_05_hit.png`；F1 Y2（2 个独立火区 ID） | 三国将同屏火区上限 |
| Y3 烈火封江 | 相邻火区之间无稳定暗带；火浪方向/起止不可读 | 相邻有效火区一层暗火带；`zhou.surge` 按真实起止方向回卷；`ActionRoot` 同根 | 前后 `Y3_05_hit.png`；F1 Y3；原 A1 F0 火带/封江逻辑回归 | 火区远距离相邻的真机观感 |
| Y4 赤壁鏖兵 | 重叠区无双层炭纹；死亡爆燃与普通击破混用 | 仅真实双火相交画两层炭纹；`zhou.burnout` 只在真实火伤致死；爆后底火继续由 `Zones` 显示 | 前后 `Y4_07_burst.png`；F1 Y4；原 H02 真双火重叠与灼杀检查 | 三火以上重叠的判断策略 |

**规则零漂移**：本轮只新增事件元数据、火区 `Start/Id` 视觉字段和表现层分支；三将伤害、攻击时刻、冷却、目标、随机序列、军功、敌潮、牌阶与存档格式未改。12 组修前/修后清单一致。旧 8 份 v2/v3 样本验证结果全部 PASS（`logs/final2-legacy-samples.log`）。

## 6. D 批：联验

### 6.1 规则与兼容

| 检查 | 结果 | 证据 |
|---|---|---|
| `./UnityGame/Tests/Run-EndlessTests.ps1` | 退出 0，`EndlessTests OK passed=54142` | `logs/final2-endless.log` |
| `./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--cards')` | 退出 0，135/135 | `logs/final2-cards.log` |
| `./UnityGame/Tests/Run-FeedbackTests.ps1` | 退出 0，7 通过 0 失败 | `logs/final2-feedback.log` |
| 旧 8 份 v2/v3 断点样本 | 8/8 PASS，规则版本、时间、击杀、军功、逐将伤害/击破/阶数/觉醒/候选一致 | `logs/final2-legacy-samples.log` |
| 旧 RC1 断点 / 两次续守 | 默认分支通过；RC1 旧命令回放通过 | `logs/final2-endless.log` |
| `./UnityGame/Tests/Run-Tests.ps1 -Simulate` | 退出 0，141 通过 0 失败 | `logs/final2-tests-sim.log` |
| `./UnityGame/Tests/Run-TrioTests.ps1` | 退出 0 | `logs/final2-trio.log` |
| `./UnityGame/Tests/Run-DrillTests.ps1` | 退出 0 | `logs/final2-drill.log` |
| `./UnityGame/Tests/Run-MetaDomainTests.ps1` | 退出 0，9 通过 0 失败 | `logs/final-meta-domain.log` |
| `python tools/build_meta_content.py --verify-only` | 退出 0，44 将/5 关/28 策/12 指导/20 成就 | `logs/final-meta-verify.log` |
| `python tools/build_game_content.py --verify-only` | 退出 1，沿用历史的 `LevelDefinition` 7 字段差异基线；本轮未改基础配置 | `logs/final-game-verify.log` |

### 6.2 时钟与输入

- Unity `EndlessV1` 通过（退出 0）：
  - 1× 固定 1800 帧：`frames=1800 ticks=1800 steps=1800 time=60.000`。
  - 2× 固定 1800 帧：`frames=1800 ticks=1800 steps=3600 time=120.000`。
  - 抖动帧：`frames=900 ticks=900 steps=1721 maxStepsPerFrame=5`。
  - C2 最大屏幕→逻辑坐标误差 `0.000`；取消 0 次、正常松手 1 次、军帐/失焦 0 次；1×/2×、全队/第五席通过。
- A1 固定位移下 1920×1080/2400×1080 反算误差 `0.000/0.000`。
- 反馈开关、减闪、静音同速结果由 `CloseoutRuntimeChecks` 的 `SameRun` 覆盖，时间/步数/城防/军功/击破/逐将伤害/阶数/候选一致。
- 证据：`logs/final2-unity-endlessv1-unity.log`、`logs/final-f1-checks-4-unity.log`。

### 6.3 五将压力与可读性

- 关羽、赵云、周瑜、张辽、孙尚香同场；固定双路敌群、首领蓄势、火场与爆弹同场。
- 16:9 与 20:9、正常与减闪、1×与 2× 均留图；首领预警文本可见，队首/火场/爆弹可辨。
- 证据：`docs/ui/runtime-endless-feel/20261218-f1-checks-final2/f1-five-1920.png`、`f1-five-2400.png`、`f1-five-reduce.png`、`f1-five-speed2.png`。
- 边界：这是离屏 Unity 场景；未做真实手机触控、分屏/异形屏和人工观察记录。

### 6.4 声音与可读性

- 同一根起手、段命中、终结/击破的送播顺序已在 A2 音序夹具中记录；三将空挥只走轻风声，真实命中/击破才进主音；持续火跳不逐跳播落火音。
- `AudioRegressions` 退出 0，PlayMode 采样 5 段；本轮输出隔离到 `.planning/endless-feel-f1-20261218/audio-regressions-final/`，没有覆盖历史 `UnityGame/Logs/audio-playback-music-v3-regressions/`。
- 证据：`logs/final2-unity-audioregressions-unity.log`、`audio-regressions-final/report.json`。
- **未验**：没有人听测；没有手机外放、耳机、蓝牙或真实系统事件投递结论。A2 的 `4 提交/2 播放/2 拒播` 中包含无独立音效 cue 的 `boss_spawn` 文本提示，不能等同于 2 个可听预警丢失。

### 6.5 性能代理

- 环境：Unity 2026-12-18 批处理，5 将、全部觉醒/牌阶，15 秒热身 + 60 秒采样；指标是逐 `Stage.Step` 的 C# CPU 用时，不含渲染提交，不等同真机帧时间。
- 三次采样中位数：
  - 旧演出分支：P95 `0.230 ms`（三次 `0.227 / 0.230 / 0.239`），活跃笔画峰值 67。
  - 当前分支：P95 `0.261 ms`（三次 `0.258 / 0.261 / 0.262`），活跃笔画峰值 71。
  - 变化约 **+13.5%**，绝对增加约 `0.031 ms`。
- 热点已查：主要来自新增的三将墨迹层与真实火区/暗带/重叠层（活跃笔画 +4）；已把暗火带从两层减为一层、减少重复碎点和余烬层；音画送播数下降（3394→2915），音频不是热点。
- 同环境 `rawEvents=3541`、`requests=4041`、`comboPeak=85` 一致；Gen0 GC 采样 5 次（旧分支有一轮 6 次）；托管堆差值波动，未作为正式分配结论。
- 证据：`logs/final-f1-checks-4-unity.log`（`F1 性能 ...` 行）。
- **未验/风险**：真实渲染帧、手机 CPU/GPU、内存带宽和 120 局长稳未采样；P95 代理超过 10%，应在真机采样后再决定是否合并额外墨层或进一步隔离火区层。不能把本项写成性能无回归。

### 6.6 Unity/音频命令

| 命令 | 退出码 | 结果 |
|---|---|---|
| `./tools/Build-Game.ps1 -Target Verify` | 0 | 25 人物 5 地图；文字/布局/战斗反馈/覆盖/安全区/最快纪录检查通过 |
| `./tools/Build-Game.ps1 -Target EndlessV1` | 0 | RC1 UI 与 C1/C2 联验通过；页面截图新时间戳 `20261218-124953721` |
| `./tools/Build-Game.ps1 -Target AudioRegressions` | 0 | 5 段 PlayMode 采样通过，日志隔离到 planning |
| `./tools/Build-Game.ps1 -Target EndlessF1` | 0 | A1～A3、五将、性能代理与音序检查通过；画面在 `20261218-f1-checks-final2` |
| `./tools/Build-Game.ps1 -Target EndlessF1Samples` | 0 | 修前（legacy 分支）与修后各 82 帧，清单一致 |

## 7. 改动文件

- 领域：`UnityGame/Assets/Scripts/Domain/EndlessFeedback.cs`、`BattleSession.Endless.cs`、`CombatSystem.cs`、`RuntimeTypes.cs`。
- 表现：`UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`、`EndlessStage.Feel.cs`（新增）、`GameAudio.cs`。
- 测试/验收入口：`UnityGame/Tests/EndlessTests.cs`、`UnityGame/Assets/Editor/UiEndlessChecks.cs`、`UiEndlessFeelChecks.cs`（新增）、`AudioPlaybackChecks.cs`（仅增加隔离输出环境变量，默认路由不变）。
- 工具：`tools/Build-Game.ps1`（新增 `EndlessF1`/`EndlessF1Samples`，并改用子进程 `Environment` 字典避免启动环境缺失）。
- 证据与记录：
  - `docs/engineering/endless-v1-trio-feel-f1-acceptance-20261218.md`（本文件）
  - `docs/ui/runtime-endless-feel/20261218-f1-before/`、`20261218-f1-after/`、`20261218-f1-checks-final2/`
  - 三张 `f1-*-before-after.png`
  - `.planning/endless-feel-f1-20261218/`（源码快照、日志、样本验证器、音频隔离输出、迭代记录）。
- 未改：B3/Trio/战役共享规则与结算语义、历史包、内容配置、存档格式；未安装依赖、未打包、未提交或推送。

## 8. 剩余风险与未验项

1. 无 Android 真机、无真实触摸/异形屏/后台 OS 回调验证；触摸最大误差与双指覆盖仍是编辑器和既有脚本证据。
2. 无人听测；关声/开声能否只看路径与重音辨认三将路径，需真人复验。
3. 性能代理 P95 中位数 +13.5%（绝对值约 0.03 ms/Step），真实帧时间、手机功耗、GC 分配与 120 局长稳未测。
4. 修前图是最终源码上的旧演出分支复现，不是旧二进制；旧 F0“暂停清空连破”断言已按 A3 新语义更新，历史 F0 记录保留。
5. 三将效果图的位置/朝向已在 1920×1080 和 2400×1080 离屏复核；更密集敌群、极端速度与真人视觉偏好仍需试玩。
6. `build_game_content.py --verify-only` 的历史字段差异基线未消除，本轮未改基础配置。
