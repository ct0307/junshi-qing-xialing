# 无尽演武 V1.0 技能收尾与战斗反馈底层改造验收记录（2026-12-18）

> 对应任务书：[endless-v1-skill-closeout-f0-20261218.md](endless-v1-skill-closeout-f0-20261218.md)。本轮只完成 A、B、C、D 底层改造与验收；未打包、未提交、未推送，三将视觉精修与真人盲测留待下一轮。证据目录：[endless-v1-closeout-20261218-evidence](endless-v1-closeout-20261218-evidence/)。

## 1. 结论

- A：张飞回音按末段结算顺序补弱震；孙尚香齐发按新口径不重复发弹/挂签，乙觉醒下只加强合爆。旧 RC1、旧 `DraftRules=2` 断点与修后 `DraftRules=3` 新局各自按原规则版本回放。
- B：无尽事件补齐根施法、段序号、稳定阶段与实扣字段；命中/击破/连破/漏怪/爆弹阶段由纯 C# `EndlessFeedbackState` 统一产生可核对请求；Unity 表现层按请求消费，不再猜阶段或最近一击。
- C：`AdvanceView` 移除 `freeze>0` 直接跳过 `Session.Tick` 的路径，规则时钟每帧只调用一次 Tick；镜头位移移到独立视觉层，输入参考层保持稳定。
- D：领域默认用例 `54,067` 项、`--cards` `135/135`、原模式与反馈专项、Unity Verify、Unity EndlessV1 均通过。Unity EndlessV1 实测最大屏幕→逻辑坐标误差 `0.000` 逻辑像素，`1×/2×` 下反馈关闭/开启/减闪/静音战果一致，Tick 调用数等于输入帧数（差值 0）。

## 2. A0 旧战局与版本分流

- 修改前 SHA256（`prefix-sha256.txt`）：`BattleSession.Endless.cs EB4548…`、`EndlessTests.cs 79365B…`、`EndlessStage.Effects.cs A29A1C…`、`EndlessStage.cs 3D29B8…`。
- 修前基线：`prefix-run.log` 退出码 0，`EndlessTests OK passed=53896`。
- 规则版本沿用 `DraftRules`：
  - 无 RC1 命令头或缺失版本：`DraftRules=1`，旧抽将顺序与旧战斗规则。
  - 旧版 `DraftRules=2`：继续按 v2 战斗规则回放，不再沿用新技能规则。
  - 新开局默认 `DraftRules=3`（`CreateEndless` 默认值改为 3），启用本轮技能收尾与反馈证据字段。
- 修前用真实招募、购牌、刷新、觉醒、集火/松开命令生成断点样本（规则版本 2）：
  - `zhangfei-aw1-k5k6-rules2.json`（seed=3，serial=7，54.10s）
  - `zhangfei-aw2-k5k6-rules2.json`（seed=3，serial=7，54.10s）
  - `sunshangxiang-aw2-k6k7-rules2.json`（seed=17，serial=9，118.43s）
  - `sunshangxiang-aw0-k6k7-rules2.json`（seed=17，serial=5，49.07s）
  - 每份保存种子、规则版本、断点命令与再推进 600 步后的对照值。
- 修后以同生成器另存 `*-rules3.json` 作为 B/C 对照样本；不复用或覆盖旧样本。`sample-verify.log` 验证 8 份样本全部可冷启回放，旧 v2 样本再推进结果与修前对照一致（规则版本、波次、城防、军功、逐将伤害/击破/阶数/觉醒/候选均一致）。
- 造访旧 `endless-v1-legacy-rc1-checkpoint.json` 的 `LegacySampleChecks` 仍在默认分支通过。

## 3. A1 张飞 H03 k6 回音

| 项目 | 修前 | 修后 |
|---|---|---|
| 未觉醒 | 固定 0.58s 延迟一次回音 | 保留原延迟；无 k6 不补，有 k6 一次；震脚不派生 |
| 甲·长坂当阳（无新增敌） | 固定延迟与第二次收拢无结算关联 | 第二次收拢结算后补弱震；实测收拢步 22，弱震步 28，命中 ID 1，实扣 59.05 |
| 甲·有新增敌 | 可能早于收拢爆 | 等收拢爆结清；收拢爆 0.967s，弱震步 34，命中 ID 1、2，各实扣 59.05 |
| 乙·声震九军 | k6 固定延迟，与第三声可能同一步 | 第三声结算后至少隔一步；第三声步 18，弱震步 24，命中 ID 1，实扣 35.31；派生传声数 2 不变，弱震不重开传声、不改共享上限、不刷催阵怒（有/无 k6 两次对照怒值一致） |
| 空场/跨波 | 仅有出现断言 | 敌群提前清空无后续命中、动作队列可收束；旧波死目标无实扣，跨波弱震只命中新活敌一次 |

测试：`EndlessTests.cs` 的 `CloseoutSkillChecks`（A1 段），默认分支执行；日志 `postfix-run.log`。实现按 `RootSequence` 关联末段，弱震独立 `Segment=4`，不再依赖固定延迟碰运气。

## 4. A2 孙尚香 H14 k7 齐发

| 同阶对照 | 实测修后 |
|---|---|
| 无乙、无预热 | 真实 `Draft` 前置验证不可购买齐发；注入 k7 亦不触发一炮定音、不挂签 |
| 无乙、有预热和齐发 | 双敌追加第二弹并各挂一签（2 签），单敌只主弹（1 签）；4.3s 后到期清理；不因屯签触发乙合爆 |
| 乙、无齐发 | 单敌/双敌均只主弹、基础一签；从零签连续三次签数实测 `1→2→0`，第三次合爆三处（3 次） |
| 乙、有齐发 | 单敌/双敌均不追加齐发弹、不多挂签；合爆总威力相对同阶对照 `>1.1×`（既有断言实测 1.2×），普通主弹不额外增强 |
| 派生与固定爆心 | 弹跳只触发一次不递归；逐兔带手动焦点时爆心固定在指定点；重彩相切/预热首签扩大沿用既有对照用例通过 |
| 牌面说明 | `EndlessRoster` 齐发说明改为“双敌连发追加一弹火签”，乙重叠说明补“不追加齐发弹，只加强合爆” |

测试：`CloseoutSkillChecks`（A2 段）及既有 `FollowupChecks`/`H14CardChecks`，日志 `postfix-run.log`。

## 5. B1 事件来源与消费

- `BattleEvent` 增加可选 `RootSequence`、`Segment`、`Phase`、`ActualDamage`（旧事件保持默认值），不改变存档结构。
- 无尽 `hit` 使用真实实扣 `ActualDamage`/Amount 并补上下文；无尽 `kill` 补真实致死者 `HeroId`（无法确认时保持空，表现层中性处理，不归关羽）。
- 爆弹阶段使用稳定标识：`AttackSequenceId` + `Phase`（`launch` / `confirm` / `blast`）+ `RootSequence`。预告不抢播主爆，伤害圈不再重复主爆光/音；真实副弹以各自 `AttackSequenceId` 独立计数。
- `EndlessStage.Effects` 在播放前完成阶段识别与去重：预览/爆弹伤害圈跳过主声音，主爆由 confirm 请求和 `bomb_blast` 请求控制。
- `EndlessFeedbackState` 为纯 C# 领域文件（C# 5 兼容，随 Unity/Tests 编译），不扣血、不选敌、不发钱、不重复 DrainEvents。

测试：`FeedbackFixtureChecks`（B3）与 Unity 真实事件接入；日志 `postfix-run.log`、`unity-endlessv1-20261218.log`。

## 6. B2/B3 同屏命中、连破与事件夹具

- 移除全场 `lastHit` 单点互斥与 `killerOf` 最近一击推断；每个有效命中都更新目标受击状态，同敌 60ms 内亮边取强者，不同目标互不压制。Unity 中受击顿挫只停在目标图像子节点。
- 连破统一按有效且未消费的死亡 ID 与 `OccurredAt` 计算，间隔 `>0.52` 模拟秒断开；跨波重置，漏怪/重复 ID 不计杀；档位 `12/25/40/60`；同帧跨多档只播最高新档一次，音效冷却内只更新计数不补播；漏怪/敌将预警压过连破播报。
- 事件夹具实测：
  - 同敌双将：`hits=2 kills=1 owner=zhao_yun streak=1`（重复投递死亡不重复计数）
  - 双路同帧命中 + 一人漏城：`hits=2 leaks=1 kills=0`
  - 空点双爆弹：`preview=2 main=2 hits=0`，同一枚弹重复 confirm 不重复主爆
  - 连破边界：0.52s 延续、0.52s+1 步重计；30Hz 15 步延续、16 步重计；同一事件流重复运行请求摘要完全一致
  - 触发/归属/目标/模拟时刻/主音次数均在 `EndlessFeedbackRequest` 中可核对

测试：`FeedbackFixtureChecks`，默认分支；日志 `postfix-run.log`。

## 7. C1 规则时钟与局部顿挫

| 指标 | 修前（旧 AdvanceView 逻辑复算） | 修后（Unity 实测） |
|---|---|---|
| 1× 固定 1800 帧 | `ticks=1587 skipped=213 time=52.900` | `frames=1800 ticks=1800 steps=1800 time=60.000`，差值 0 |
| 2× 固定 1800 帧 | `ticks=1439 skipped=361 time=95.933` | `frames=1800 ticks=1800 steps=3600 time=120.000`，差值 0 |
| 反馈关闭对照 | — | 1×/2× 均 `ticks=1800 skipped=0`，与开启/减闪/静音同速战果完全一致 |
| 抖动帧 | — | `frames=900 ticks=900 steps=1721 time=57.367 maxStepsPerFrame=5`，开关一致 |

说明：修前数值来自 `LegacyClockProbe` 按修前 `freeze>0` 直接 return 逻辑在同一 v2 规则流、同一固定帧序列上复算（`legacy-clock-probe.log`）；修前代码已被替换后未另留旧二进制。修后 Unity 固定帧测试由 `RunFixed` 直接计数 `Stage.TickCalls/InputFrames/Session.SimulationSteps`。

- `AdvanceView` 只在有效战斗帧调用一次 `Session.Tick(dt × speed)`；保留原 dt 上限与 30Hz 累积；真暂停/军帐/后台/终局仍由状态机阻断。
- 普通受击在图式子节点停顿 22ms，连破在攻击者收势停顿最高 85ms，均取 `max` 不叠加；连续触发不无限延长。
- 余光轨迹、镜头、文字与连破音效冷却使用播放时间 `playTime`，暂停不推进、恢复不补播；`GameAudio.ComboCue` 只接受最高新档请求，冷却内不排队。
- 减闪通过 `ReduceFlash` 仅影响展示；静音仅改变音频设置；Unity 对照结果一致。

## 8. C2 稳定输入与复位

- `board` 作为稳定输入参考层；地图/地面/兵将/锋芒放入独立 `view` 层，镜头位移只移动 `view`。兵将脚底、血条、预警与焦点（稳定图层）不随震；HUD/按钮保持稳定。
- Unity 实测屏幕→逻辑坐标最大误差 `0.000` 逻辑像素，覆盖 1920×1080 与 2400×1080、震前/震中/按住/拖动/松开、全队与第五席、1× 与 2×。
- 按住集火期间镜头位移归零；松开/取消后残差归零。
- 郭嘉松手：取消 `0` 次、正常松手 `1` 次；开军帐与失焦/后台 `0` 次；减闪切换不新增手指令；暂停/恢复复位位移、旧连破文字与反馈状态。
- 输入取消/移出经 `UpdateBattleFocus(null,false)` 走同一取消路径；第二指真实触摸序列需真机补充验证（批处理 `Input.touches` 不可模拟，见第 11 节）。
- Unity 截图设备：`docs/ui/runtime-endless-v1-closeout/20261218-121135799/`，含 `closeout-guan-yu-click.png`、`closeout-zhao-yun-run.png`、`closeout-zhou-yu-burn.png`、`closeout-five-lanes-1920.png`、`closeout-five-lanes-2400.png`、`closeout-seat5-hold.png`、`closeout-reduce-flash.png`、`pause.png`、`closeout-resumed.png` 与既有流程共 25 张截图。静帧只证明布局；时序证据在 `postfix-run.log` 与 `unity-endlessv1-20261218.log`。

## 9. D 验证命令与结果

| 命令 | 退出码 | 摘要 / 日志 |
|---|---|---|
| `./UnityGame/Tests/Run-EndlessTests.ps1` | 0 | `EndlessTests OK passed=54067`，`postfix-run.log` |
| `./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--cards')` | 0 | `card diff checked=135 fails=0`，`postfix-cards.log` |
| `./UnityGame/Tests/Run-Tests.ps1 -Simulate` | 0 | `规则测试：通过 141，失败 0`，`run-tests-simulate.log` |
| `./UnityGame/Tests/Run-TrioTests.ps1` | 0 | 原 Trio 专项通过，`run-trio.log` |
| `./UnityGame/Tests/Run-DrillTests.ps1` | 0 | 原 Drill 专项通过，`run-drill.log` |
| `./UnityGame/Tests/Run-MetaDomainTests.ps1` | 0 | 9 项通过，`run-meta.log` |
| `./UnityGame/Tests/Run-FeedbackTests.ps1` | 0 | 反馈状态 7 项通过，`run-feedback.log` |
| `python tools/build_meta_content.py --verify-only` | 0 | 44 将/5 关/28 策/12 指导/20 成就，`meta-verify.log` |
| `python tools/build_game_content.py --verify-only` | 1 | 沿用历史基线字段差异（`GameDatabase`/`LevelDefinition` 7 字段），未改内容配置，`game-verify.log` |
| Unity Verify | 0 | `配置验证通过：25位人物，5张地图`，`unity-verify-final-20261218.log` |
| Unity EndlessV1 | 0 | `Endless RC1 UI验收通过 .../20261218-121135799 peakCombo=95`；C1/C2 指标见上；`unity-endlessv1-20261218.log` |
| Unity AudioRegressions | 0 | 音频 PlayMode 采样验证通过；日志中有既有 PlayMode 回调的 `ArgumentOutOfRangeException` 记录，非本轮新增路径；`unity-audioregressions-20261218.log` |

规则对照：C1 的 `RunFixed` 对同速 1×/2× 分别比较反馈关闭、开启、减闪、静音；`SameRun` 核对时间、模拟步、城防、军功、击破、波次、逐将实伤、逐将击破、阶数、觉醒、候选，结果完全一致。旧 RC1、旧 v2 在途/续守由默认测试与样本验证覆盖。

## 10. 改动文件清单

- 领域：`UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`、`EndlessFeedback.cs`（新增）、`EndlessRoster.cs`、`BattleSession.cs`、`CombatSystem.cs`、`RuntimeTypes.cs`（及 Unity 生成 `.meta`）。
- 表现：`UnityGame/Assets/Scripts/Presentation/EndlessStage.cs`、`EndlessStage.Effects.cs`、`GameAudio.cs`。
- 测试/验收：`UnityGame/Tests/EndlessTests.cs`、`UnityGame/Assets/Editor/UiEndlessChecks.cs`。
- 证据与记录：`docs/engineering/endless-v1-closeout-20261218-evidence/`、`docs/ui/runtime-endless-v1-closeout/20261218-121135799/`、本报告。
- 未改战役/B3/Trio 结算、共享音效策略、存档语义、历史包与内容配置；未安装依赖、未提交、未打包。

## 11. 剩余问题与未验项

- 修前 C1 少调次数为按旧逻辑复算值（旧代码未留旧二进制），修后为 Unity 实测；后续若需严格二进制对照，可在下一轮保留旧编辑器脚本快照。
- 第二指触摸干扰、Android 真机触摸/异形安全区、真机音频听感、五将长局性能与真人盲测未在批处理 Unity 中执行，留待下一轮/真机；本轮已用同一输入路径的取消、移出、失焦/后台与按钮射线覆盖可自动化部分。
- `build_game_content.py --verify-only` 的非零退出是历史字段差异基线，本轮未新增内容差异。
- Unity AudioRegressions 按 Unity 既有工具固定写入 `UnityGame/Logs/audio-playback-music-v3-regressions/`；本轮未改该工具，但该目录若原有同轮采样已被本次重写，特此记录。
- 三将视觉精修、十五将铺开、重新打包与提交流程按任务书不属本轮。
