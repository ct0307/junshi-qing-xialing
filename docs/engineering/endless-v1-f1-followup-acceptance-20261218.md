# 无尽演武 F1 五项补修与 Windows 试玩包交付验收记录

日期 2026-12-18。依据[任务书](endless-v1-f1-followup-windows-20261218.md)，复用[原 F1 任务书](endless-v1-trio-feel-f1-20261218.md)编号与[上轮验收记录](endless-v1-trio-feel-f1-acceptance-20261218.md)基线。已先读根目录 `AGENTS.md` 与任务书。报告编号保持不变。

## 0　结论与交付路径

五项补修全部通过，领域规则无漂移，Unity 编译/画面/专项/样板验证通过，新 Windows 实包启动验证通过，ZIP 完整可交付。未生成 Android 包，未提交、未推送，未覆盖任何历史包、旧 `build-*.log` 或旧 F1 目录，未修改玩法数值。

|交付物|绝对路径|
|---|---|
|新 EXE|`C:\Users\chentao\Desktop\移动应用开发\UnityGame\Builds\EndlessV1RC1\20261218-132704\Windows\YanyiSandpan.exe`|
|新 ZIP|`C:\Users\chentao\Desktop\移动应用开发\UnityGame\Builds\EndlessV1RC1\20261218-132704\Endless-F1-Fix-Windows-20261218-132704.zip`|
|本验收记录|`C:\Users\chentao\Desktop\移动应用开发\docs\engineering\endless-v1-f1-followup-acceptance-20261218.md`|

批次标记：F1 补修试玩版，复用 `YanyiBuild.BuildWindowsEndlessRC1`（Windows x64、普通帅帐入口、归津志标记）。

## 1　证据隔离与修前基线

- 新日志：`.planning/endless-f1-fix-20261218/logs/`（Unity 隔离日志在 `logs/unity/`）。
- 新截图与清单：`docs/ui/runtime-endless-feel/20261218-f1-fix/`，含 `checks/`～`checks-f/`、`samples/`、`samples-b/`。
- 修前源码 SHA256：`logs/prefix-sha256.txt`（7 个关键文件）；修前领域基线 `logs/prefix-endless.log` → `EndlessTests OK passed=54142`。
- 历史包 SHA256：`logs/history-packages-sha256.txt`；打包前最终源码指纹：`logs/final-src-sha256.txt`（10 个文件）。
- 交付验证汇总：`logs/delivery-verify.txt`。
- 修前错帧反例（保留、不替换）：`docs/ui/runtime-endless-feel/20261218-f1-before/` 的 `G4_05_hit.png`（1.600 秒误抓 `guan.cut`，同一组第一刀来自前一轮施法）与 `Y3_05_hit.png`（2.467 秒误抓 `zhou.fire.tick`）；任务书 §2 P2-05 表给出正确事件与模拟时刻。本批 `samples/` 为局部迭代旧图，`samples-b/` 为修复后正式 12 组，二者分别保留。

## 2　五项逐项对照

### P1-01　恢复其他十二将的受击反馈，消除跨将状态残留

- **修前反例／原因**：`Troop.HitDuration` 初值 0；三将专用路径写入 `Red`/`HitDuration`/`HitPush`/`HitFire`，其他十二将只改 `Red` 和局部停顿，首次普通命中无亮边。周瑜灼烧后接普通攻击会沿用火伤色调、零位移或上一击时长；对象池复用继承旧重击时长与方向。
- **实现**：`Troop` 增 `HitDir`；`ApplyRequest` 每次有效命中统一重设 `Red`、`HitDuration`、`HitPush`、`HitFire`、`HitDir`，再按招式覆盖；`TrioHit` 签名增 `Vector2 dir`；`ResetEffects`、`ResetTransient`、`GetSoldier`、`Soldiers` 覆盖新建、借出、回收、暂停恢复、重开；`zhou.fire.tick` / `zhou.wildfire` 强制零位移零白闪，结束后恢复正常色；区分真实命中与装饰限频。
- **修后实测**（`checks-f/f1-followup-checks.txt` 的 15 行 `p101|`）：H3～H14 十二组参数化普通命中全部 `T=0.120`、`tColor=RGBA(1.000, 0.640, 0.500, 1.000)`、`peak=RGBA(1.000, 0.940, 0.917, 1.000)`、`dir=(1.00, 0.00)`、`recover=RGBA(1.000, 1.000, 1.000, 1.000)`、`recoverMat=false`；`灼烧→张辽` 后 `duration=0.120`、`dir=(1.00, 0.00)`，`张辽→灼烧` 后 `fire=True`、`push=0.00`、`dir=(0.00, 0.00)`；对象复用用例 `heavy=0.080`、`heavyDir=(-1.00, 0.00)`、`sameFrameHits=2`、`sameFrameKills=1`、`reusedColor` 纯白、`reusedDir=(0.00, 0.00)`。
- **用例**：H03～H14 各一次全新高血步兵普通命中；灼烧与普通攻击双向切换；关羽重斩后普通命中、敌人退场后对象复用、同帧跨将命中。T 帧、峰值帧与恢复帧在 Unity 中实测记录，非仅查 `HitCount`。
- **证据**：`checks-f/f1-followup-checks.txt`、`checks-f/f1-five-*.png`、`logs/unity/build-endlessf1.log`、`logs/after-endless.log`（含 22 项新增领域断言）。

### P1-02　首领退场时同步清除独立预警

- **修前反例／原因**：`Warn` 挂在 `stable` 层，退场只隐藏 `Root`；首领对象未被复用时，名称或"蓄势！"留在战场。局部迭代中还出现 `Soldiers()` 的 `boss` 分支无条件重建 `Warn.text` 并 `SetActive(true)`，覆盖 `done` 当帧的清除。
- **实现**：新增 `ClearWarn()`；`Soldiers()` 在 `done` 当帧立即清预警，首领预警重建限定 `boss && !done`，否则走 `ClearWarn`；退场完成关闭独立文字节点并清内容；对象池重新绑定名称、状态、位置与可见性；`Warn` 仍留在 `stable`，A1 断言未变。
- **修后实测**（2 行 `p102|`）：`kill` 与 `leak` 两路，`id=1|visible=1`（初始 2 个首领预警，退场者清掉后仅存未退场者），快照 `1:off: 2:on:张角  蓄势！`，`retire` 与 `after1s` 三个检查点一致且退场者无旧预警，`rebind=4:张角`，`restartVisible=0`。
- **用例**：真实首领蓄势后击杀/漏城，刻意 1 秒不生成下一名敌人；双首领只移除退场者；同一对象 首领→步兵→另一首领；暂停恢复、重开、回帅帐；A1 震屏下预警误差 ≤1 逻辑像素断言保留。
- **证据**：`checks-f/f1-followup-checks.txt`、`checks-f/f1-a1-shift.png`、`logs/endlessf1-run.log`（`F1 A 批验收通过`）。

### P2-03　赵云长坂回龙补齐去程挂印与返刺碎印

- **修前反例／原因**：`zhao.mark_splash` 只画溅射，去程到返刺间缺可辨认、跟随具体目标的枪印；`Z3` 只验证返刺和溅射事件。
- **实现**：`BattleEvent` 增只读方向元数据并新增无尽专用通知 `endless_zhao_mark` / `endless_zhao_mark_break`，由 `AddZhaoMark` 在 `roots.Add(root)` 成功时发挂印、`ConsumeZhaoMark` 成功移除 root 后发碎印；`EndlessFeedback.Consume` 生成静默 `mark` / `mark_break` 请求（`PlayCue=false`、`Announce=false`、`Decoration=false`）；表现层 `zhaoVisualMarks` 按 `enemyId -> HashSet<int> roots` 管理，`GetSoldier()` 复用 `triInk`/`Cell(2)` 小型银蓝印记，跟随兵身，不挡血条与预警；溅射仍由原 `zhao.mark_splash` 事件驱动，不产生伤害或主音主光。
- **修后实测**（4 行 `p203|`）：未觉醒 `awaken=0|still` → `breaks=0`、`breakTargets=0`、`splash=0`，无假碎印；甲觉醒静止 → `breaks=556`、`breakTargets=2`、`splash=548`、`endMarks=` 空、`afterMark[frame=11|id=2|root=1|marks=2=[1] 1=[1]]`、`atBreak[frame=27|id=1|root=1|marks=]`、`afterSplash[frame=28|target=0|marks=]`；甲觉醒移动目标 → `breaks=491`、`breakTargets=1`、`splash=485`；边界行 `sharedTargetRoots=81001,81002|consumeOneLeft=81002|pauseKept=true|deathRecycled=true|restartCleared=true`（共用目标消费一枚不误删另一枚）。
- **用例**：挂印前、挂印后至返刺前、碎印、溅射后四时点；静止与移动目标；未觉醒与甲觉醒对照；假碎印、目标先死/漏城、暂停、重开、根动作结束回收。
- **证据**：`checks-f/f1-followup-checks.txt`、`samples-b/Z3_*.png`、`samples-b/f1-capture-manifest.txt`（`verify|Z3|actions=13|hits=13|judges=0|shots=27|firstRoot=1`）。

### P2-04　受击方向跟随真实攻击，限制首领表现位移

- **修前反例／原因**：原以敌人行军朝向 `s.Dir` 计算横向偏移，正反两击可能把敌人推向同侧；重斩、七段终结可用 7/8 px 推力，缺统一首领上限。
- **实现**：`BattleEvent` 增领域坐标只读元数据 `ImpactDirX/ImpactDirY`，`CombatSystem` 写入 `hit` 事件，`BattleSession.Endless` 用 `EndlessImpactDir` 按直线 `From→To`、回程交换后 `From/To`、爆心 `From→受击者` 计算，零向量返回 `0,0`；`zhou.fire.tick` 上下文强制 0；`EndlessFeedbackRequest` 携带方向，展示层只转换一次 uGUI Y 轴；`Soldiers()` 用 `HitDir * (HitPush * hit)` 求力，首领生存期间 `Vector2.ClampMagnitude(force, 2f)`（合成后限幅，非逐轴）；只动兵身图像，不改路线坐标、脚底、碰撞、血条或预警。
- **修后实测**（4 行 `p204|`）：`projection|cut=(1.00, 0.00)|back=(-1.00, 0.00)|dot=-1.000|pierce=(-1.00, 0.00)|return=(1.00, 0.00)|dot=-1.000`（关羽正斩/倒卷、赵云去程/返刺前后方向相反）；`bossCap|speed=1|peak=2.000|residual=0.0000|limit=2` 与 `speed=2` 同值；`edge|diagonalMirror=4|zeroVectors=3|firePush=0|brightEdgeKept=true`。
- **用例**：同一行军方向下的正反攻击投影、斜线与左右镜像、爆心两侧与中心重合、未知来源零偏推、周瑜持续火伤零位移；高血首领承受重斩、七段终结、同帧多击，固定动画相位扣除呼吸/行军/镜头后逐帧测峰值，1×/2× 均验。
- **证据**：`checks-f/f1-followup-checks.txt`、`samples-b/G3_*.png`、`samples-b/Z4_*.png`、`logs/unity/build-endlessf1.log`。

### P2-05　修复按全局命中计数抓错帧的问题

- **修前反例**：旧 `F1WaitLabel` 按文字等待、`F1WaitHit` 只判断全局 `HitCount` 是否增加，交叠动作抢走下一帧。G4 旧图在 1.600 秒抓到 `guan.cut` 且同组第一刀来自前一轮；Y3 旧图在 2.467 秒抓到 `zhou.fire.tick`。
- **实现**：`EndlessStage.Effects.cs` 增 `EndlessFrameObservation`、`frameObservations`、`ObserveFrames`、`FrameObservations`，在 `AdvanceView()` 里用 `Session.DrainEvents()` 已消费的同一份事件建立逐显示帧观测流，不追加 `DrainEvents`、不重放历史事件；`UiEndlessFeelChecks.cs` 替换旧取帧逻辑，新增 `F1ActionObs`、`F1EventRoot()`、观察式 `F1Capture()`、`F1VerifySample()`，用 `HeroId`、`ActionKey`、`AttackSequenceId`、`ActionRoot`/`RootSequence`、`Segment`、`ZoneId`、目标 ID、`ActualDamage` 定位具体动作；命中帧必须含匹配有效命中与正实扣，空挥/无邻敌命中单独标注，指定命中缺失、超时、误配、跨轮或画面未刷新均令验收失败。仅 G4/Z4 强制同根。
- **修后实测**（2 行 `p205|`）：`G4|root=1|hits=guan.cut@0.467 ; guan.duel@0.500 ; guan.qi@0.700`（专用夹具独立采样）；`Y3|surgeHits=6|firstSurgeAt=2.567|fireTicks=45`。12 组正式清单 `samples-b/f1-capture-manifest.txt` 中与任务书正确事件吻合的是 `guan.cut@0.433`、`guan.duel@0.467`、`guan.qi@0.667` 与 `zhou.surge@2.533 ... actual=210.45`，不再被持续跳伤截获。
- **证据**：`samples-b/f1-capture-manifest.txt`（220 行，196 张 PNG + 12 `verify|` 行）、`samples-b/*.png`、`logs/endlessf1samples-run.log`、`checks-f/f1-followup-checks.txt`。

## 3　修改文件清单

|文件|改动|
|---|---|
|`UnityGame/Assets/Scripts/Domain/RuntimeTypes.cs`|`BattleEvent` 增 `ImpactDirX/ImpactDirY` 只读方向元数据|
|`UnityGame/Assets/Scripts/Domain/CombatSystem.cs`|`hitEvent` 写入方向元数据|
|`UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`|`endlessCtxDirX/Y`、`EndlessImpactDir()`、`EmitZhaoMark()`，`AddZhaoMark`/`ConsumeZhaoMark` 发通知，火伤上下文归零|
|`UnityGame/Assets/Scripts/Domain/EndlessFeedback.cs`|`EndlessFeedbackRequest` 增方向；`mark`/`mark_break` 静默请求|
|`UnityGame/Assets/Scripts/Presentation/EndlessStage.Effects.cs`|`Troop.Mark`/`HitDir`、逐帧观测流、印记视觉集合、`ClearWarn`、`GetSoldier`/`Soldiers`/`ApplyRequest`/`Reset*`/`AdvanceView` 调整|
|`UnityGame/Assets/Scripts/Presentation/EndlessStage.Feel.cs`|`TrioHit` 增 `Vector2 dir`，命中参数统一重设|
|`UnityGame/Assets/Editor/UiEndlessFeelChecks.cs`|观察式取帧替换旧 `F1WaitHit` 全局计数，`RunF1()` 追加 `RunFollowupChecks`，清单字段扩展|
|`UnityGame/Assets/Editor/UiEndlessFollowupChecks.cs`|新建五项专用夹具，输出 `f1-followup-checks.txt`|
|`UnityGame/Tests/EndlessTests.cs`|新增 `FollowupFixChecks` 并接入 `CloseoutChecks` 默认分支|
|`tools/Build-Game.ps1`|增 `-LogDirectory`，隔离固定 `build-*.log` 到批次目录，不覆盖历史日志|

领域新增字段均为只读元数据与无尽专用通知，不改技能判定、命中对象、伤害、冷却、随机序列、经济、敌潮、存档格式和 `DraftRules`。

## 4　回归与 Unity 验证（命令退出码）

|命令|退出|结果／证据|
|---|---|---|
|`./UnityGame/Tests/Run-EndlessTests.ps1`（修前）|0|`EndlessTests OK passed=54142`｜`logs/prefix-endless.log`|
|`./UnityGame/Tests/Run-EndlessTests.ps1`（修后）|0|`EndlessTests OK passed=54164`（+22）｜`logs/after-endless.log`|
|`./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--cards')`|0|`card diff checked=135 fails=0`｜`logs/after-cards.log`|
|`./UnityGame/Tests/Run-FeedbackTests.ps1`|0|通过 7、失败 0｜`logs/after-feedback.log`|
|`./UnityGame/Tests/Run-Tests.ps1 -Simulate`|0|规则测试通过 141、失败 0｜`logs/after-tests-sim.log`|
|`./UnityGame/Tests/Run-TrioTests.ps1`|0|`logs/after-trio.log`|
|`./UnityGame/Tests/Run-DrillTests.ps1`|0|`logs/after-drill.log`|
|`./UnityGame/Tests/Run-MetaDomainTests.ps1`|0|通过 9、失败 0｜`logs/after-meta-domain.log`|
|`python tools/build_meta_content.py --verify-only`|0|`database-meta.json verify OK (44 heroes, 5 levels, 28 tactics, 12 doctrines, 20 achievements)`｜`logs/after-meta-verify.log`|
|`python tools/build_game_content.py --verify-only`|1|历史基线字段差异，见 §6｜本轮复跑输出|
|`./tools/Build-Game.ps1 -Target Verify`|0|`logs/verify-final.log`、`logs/unity/build-verify.log`|
|`./tools/Build-Game.ps1 -Target EndlessV1`|0|1×/2×、抖动帧、C2 输入误差 `0.000`｜`logs/endlessv1-final.log`、`logs/unity/build-endlessv1.log`|
|`./tools/Build-Game.ps1 -Target EndlessF1`|0|A1/A2/A3、五将压力、性能代理、五项专用夹具｜`logs/endlessf1-run.log`、`logs/unity/build-endlessf1.log`|
|`./tools/Build-Game.ps1 -Target EndlessF1Samples`|0|196 张 PNG、12 组 `verify` 全通过｜`logs/endlessf1samples-run.log`、`logs/unity/build-endlessf1samples.log`|
|`./tools/Build-Game.ps1 -Target WindowsEndlessRC1`|0|`logs/windows-build.log`、`logs/unity/build-windowsendlessrc1.log`|

Unity 四个验证目标均出现 `Exiting batchmode successfully now!`、`return code 0`、`Unity task finished: <目标>`；`EndlessF1`、`EndlessF1Samples` 分别设置当前进程 `YANYI_F1_OUTPUT` 到不同全新绝对目录（`checks-f`、`samples-b`），未开启 `YANYI_F1_PREFIX` 或 `YANYI_F1_LEGACY`。

规则零漂移佐证：修前/修后领域日志均含 `RC1 replay passed: focus + recruitment, two waves, second cold resume, legacy`、`in-flight checkpoint passed: time=7.40 actions=1`、`legacy RC1 sample replay passed: time=57.33 commands=13`，`battle checks passed` 与城防/军功/各将实伤/击破/下一抽/觉醒同种子同指令一致。

## 5　12 组样板清单（修复后 `samples-b/`）

清单字段：`frame/step/sim/occurred/key/seq/root/segment/zone/target/actual/role`，共 220 行、196 张 PNG。

|组|actions|hits|judges|shots|firstRoot|组|actions|hits|judges|shots|firstRoot|
|---|---|---|---|---|---|---|---|---|---|---|---|
|G1|3|3|0|7|1|Z1|4|4|0|9|1|
|G2|5|5|0|11|1|Z2|7|7|0|15|1|
|G3|8|6|2|17|1|Z3|13|13|0|27|1|
|G4|3|3|0|7|1|Z4|6|6|0|13|1|
|Y1|2|2|0|5|1|Y4|6|1|5|13|1|
|Y2|32|16|16|65|1|Y3|3|3|0|7|1|

每组均含起手、有效命中或空挥判定、收势。人工重点复核 G4（三段同轮）、Y3（`zhou.surge` 未被 `zhou.fire.tick` 截获）、Z3（挂印/碎印/溅射）、正反受力与首领退场。

## 6　性能限制与已知风险

复用同一性能夹具（`logs/unity/build-endlessf1.log`），三次重复：

```text
F1 性能 P95 中位数较修前恶化超过 10% legacy=0.241 current=0.271 runs=0.241,0.241,0.251/0.266,0.271,0.273
F1 性能 legacy  rep=1 p95=0.241ms maxStrokes=67 rawEvents=3575 requests=4075 audioSubmit=3394 ... gc0=5
F1 性能 current rep=1 p95=0.271ms maxStrokes=71 rawEvents=3575 requests=4075 audioSubmit=2915 ... gc0=5
```

- `maxStrokes` 67→71（新增银蓝印记），`rawEvents`/`requests` 不变（3575 / 4075），`audioSubmit` 3394→2915（去重后统一派发，未新增音频），`gc0` 采样完整、堆增量无持续增长，印记与对象池未观察到持续增长。
- **保留已知风险**：编辑器 Step 耗时 P95 中位数仍较修前恶化 >10%（0.241→0.271 ms，约 +12.4%），与上轮 `0.230→0.261` 同量级。该指标是编辑器代理，不是实机帧时间；按任务书不因追求漂亮数字移除有效表现或扩大重构。
- **基础配置校验历史基线**：`python tools/build_game_content.py --verify-only` 本轮复跑退出 1，仅报告历史字段口径差异 —— `GameDatabase` 的 `{'TacticCards','Meta'}` 与 `LevelDefinition` 的七字段 `{'FreePrepDeployment','TacticDraft','Deployment','Stratagem','WavePacing','CombatRuleVersion','FactionCombo'}`（其中一关少 `CombatRuleVersion`）。与上轮验收记录、RC1 验收记录一致，本轮未改任何内容配置，未为消除旧告警改数据，非新增失败。元内容校验 `build_meta_content.py --verify-only` 通过。

## 7　构建、实包验证与 ZIP 交付

- 构建：`YanyiBuild.BuildWindowsEndlessRC1` 按时间戳新建 `Builds/EndlessV1RC1/20261218-132704/Windows/`，日志 `构建成功 ... 大小720014335`（Windows 目录总字节数，约 687 MiB），`Batchmode quit successfully invoked`，`Unity task finished: WindowsEndlessRC1`。打包前复核 `logs/final-src-sha256.txt` 与副本一致。
- 实包：以 Windows 目录为工作目录，`Start-Process -WindowStyle Hidden -Wait -PassThru` 传 `-batchmode -checkEndlessRC1 -logFile <独立绝对路径>`，未加 `-nographics`。退出码 0，日志出现 `Endless RC1 player OK: title, hub, roster15, opening, battle, pause, restart, return, story preserved` 与 `EndlessV1 正式入口已就绪`（`logs/player-check.log`）。冒烟使用隔离内存档，未改用户进度。
- 实包日志中唯一含 `error` 的行是 `d3d12: Error when writing PSO binary data to .../dx12_pso_cache_lib.bin`，属 D3D12 PSO cache 写入提示，非未处理异常、资源缺失或着色器报错；进程退出 0 且冒烟标志齐全，列为**非阻塞日志**。另有 `d3d12: failed to query info queue interface (0x80004002)` 为常规接口查询提示。
- ZIP：`Compress-Archive -LiteralPath <Windows>`，成品 `Endless-F1-Fix-Windows-20261218-132704.zip` 位于批次目录、Windows 文件夹外。`logs/delivery-verify.txt` 记录：`ZIP_OPEN=OK`、`ENTRIES=149 (147 文件 + 2 目录)`、`CRC_TESTZIP=OK`、`DISK_FILES=147`、`NAMES_MATCH=True`、`CRC_READ_OK=147/147`、`CONTENT_MISMATCH=0`、`ZIP_SIZE=235012483`、`ZIP_SHA256=9fc46c7401a7b81deb74bb826e7239170ede5a2e0b13e6aafd56877e559a1e0c`、`EXE_SIZE=667136`、`EXE_SHA256=6bcfbeece56920791f00a04becd2f6b58c7fd984e4cbc4fc4293a8053a8da698`。
- EXE 为 Unity 固定启动器 stub，与 20261217-225812 旧包同哈希属预期；新旧 Windows 目录 147/147 同名、6 个变化、141 个相同，其中 `YanyiSandpan.Domain.dll` 269824→303616、`YanyiSandpan.Presentation.dll` 488960→515584，证明新包确实启用 F1 补修表现。
- 历史包复核：`20261217-225812/Windows/YanyiSandpan.exe`（`6bcf...`）、`20261217-225812/EndlessV1RC1-Windows.zip`（`e23f...`）均 `MATCH`，未覆盖历史版本。

## 8　剩余限制

1. 本轮按授权只做 Windows 试玩包；Android RC1 与真人手感仍待验，实包冒烟不证明三将动态手感，视觉证据沿用同源 F1 专项。
2. 编辑器 Step 耗时 P95 中位数 >10% 警告保留（§6）；`build_game_content.py --verify-only` 的历史字段差异基线未消除（§6）。
3. D3D12 PSO cache 写入行为非阻塞日志，真机/其他 GPU 环境未覆盖。
4. 未提交、未推送、未部署；旧 `build-*.log`、旧 F1 目录及历史包均保留原状。
