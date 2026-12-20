# 无尽演武 · 十五将技能二次补修验收报告（2026-12-18）

> 对应任务书：[endless-v1-skill-repair-followup-20261218.md](endless-v1-skill-repair-followup-20261218.md)。本轮只改无尽战斗逻辑与无尽测试，保留工作区其他改动，未打包、未提交、未推送。

## 1. 结论

- `P1-01`（孙尚香 k6 预热）、`P1-02`（甘宁 k7 回营、k8 截江）、`P1-03`（张辽 k8 乱阵）已修复并有修前失败、修后通过的对照记录。
- `P2-01`（孙尚香 k8 重彩）已按实际伤害圆相交（含相切）结算；乙火签震荡的同类判重风险已同步修复并分别验证。
- `P1 联查`（孙尚香 k7 齐发加强合爆）已修复：乙觉醒已有合爆，购牌后仅加强合爆段，保留“预热或乙”前置。
- 逐条核查 30 项 `OverlapText` 追加收益，另补齐 `H08 k4`、`H09 k6`、`H13 k6`、`H14 k7` 等被觉醒分支跳过/缺失的收益；30 项重叠牌的两种合法购入顺序均通过最终牌阶、觉醒与标记一致性断言。
- 新增用例全部进入默认分支。领域测试由基线 `52,993` 项增至 `53,896` 项，退出码 0；`--cards` 为 `135 fails=0`。

## 2. 逐项修前 / 修后对照

修前证据：`docs/engineering/endless-v1-skill-repair-followup-evidence/prefix-soft-run.log`（将 `Check` 临时改为软失败以收集全部修前失败，验证后已恢复抛错）。
修后证据：`docs/engineering/endless-v1-skill-repair-followup-evidence/postfix-run.log`。

| 编号 | 项目 | 修前实测（失败） | 修后实测（通过） |
|---|---|---|---|
| P1-01 | 孙尚香 k6 预热，乙觉醒同阶 | 无牌组首签三签半径 `134/110/110`，首签边缘敌命中 `false` | 无牌组 `110/110/110`、边缘敌不命中；买牌组两轮均为 `134/110/110`、边缘敌命中，后两签不扩边 |
| P1-02 | 甘宁 k7 回营、k8 截江，同阶四组 | 四组回营威力均为 `121.5752`；四组截江每段均为 `88.95744`；起点/线内实扣四组相同 | 回营 `101.3126/121.5752/101.3126/121.5752`，截江 `88.95744/88.95744/106.7489/106.7489`；起点实扣 `192.4922/230.9922/192.4922/230.9922`，线内实扣 `169.0156/169.0156/202.8203/202.8203`；回程/截江均各 3 段，逆序不重复 |
| P1-03 | 张辽 k8 乱阵，乙有牌/无牌 | 有牌扫尾宽度仍 `96`，新增范围内敌不命中（命中集合 `100`） | 有牌宽度 `128`，命中集合 `110`（中心+新增范围内命中，范围外不命中）；无牌仍 `96`、命中中心敌；每次根施法只扫尾一次 |
| P2-01 | 孙尚香 k8 重彩 | 间距 `120`、`172` 时重彩 `0` 次；不等半径相交也无重彩；多处重叠 `0` 次 | 间距 `0/120/172` 各 `1` 次、`300` 为 `0` 次；不等半径相交补 1 次；多处重叠只补 1 次；命中点落在交叠区；旧标记到期为 `0` 次 |
| P2-01 | 乙火签震荡判重 | 签位间距 `190`、`220` 均 `0` 次震荡 | `190`、`220`（相切）各 `1` 次，`221` 为 `0` 次 |
| P1 联查 | 孙尚香 k7 齐发加强合爆 | 单敌/双敌三签合爆段总威力均 `265.1737`（买卖牌无差） | 单敌/双敌均 `265.1737 → 318.2084`（×1.2），固定三签数与威力，单独核算合爆段 |
| P2 排查 | 夏侯惇 k4 列阵 | 乙觉醒有牌/无牌盾影均 `2.1333` 秒 | `2.1333 / 2.9333` 秒，仅叠加延长不生成第二面盾 |
| P2 排查 | 司马懿 k6 伏笔 | 乙觉醒有牌/无牌副印爆炸半径均 `70` | `70 / 100` |
| P2 排查 | 甘宁 k6 挂铃 | 乙觉醒下尾端敌实扣 `0 / 0` | `0 / 65.17188`，仅延长截击线覆盖尾端 |
| P2 补断言 | 孙尚香 k2 窥隙 | 原只测 0/1 级 | 已补 0/1/2/3 级阈值下方（大爆）与恰好等于阈值（小爆），严格小于生效 |
| P2 补断言 | 三签合爆 | 原只判有无合爆 | 现核对三签各爆一次、首签边缘命中 ID 与后两签范围 |
| P2 补断言 | 购入顺序 | 原未覆盖全部重叠牌 | 30 项重叠牌均以真实 `Buy`/`ChooseAwaken` 走“先觉醒后买牌”和“先买牌后觉醒”，最终牌阶、觉醒、总数与重叠标记一致 |

## 3. 改动文件

- `UnityGame/Assets/Scripts/Domain/BattleSession.Endless.cs`
  - 预热首签扩大改为 `乙觉醒 + 已购预热` 且每轮首签；齐发只加强合爆段；新增 `OverlapPoint` 计算交叠区内命中点。
  - 重彩与乙火签震荡均按实际伤害圆相交（含相切）判定，终点标记按到期时刻移除。
  - 张辽乙乱阵扫尾按已购 k8 扩大；甘宁回营末击按已购 k7 强化、截江按已购 k8 强化、挂铃按已购 k6 延长；夏侯惇列阵延长盾影；司马懿伏笔扩大副印半径。
- `UnityGame/Tests/EndlessTests.cs`
  - 新增 `FollowupChecks` 并纳入默认分支；强化窥隙、三签合爆、重彩相切/不等半径/到期/多重叠断言；新增 30 项购入顺序一致性断言。
- 本报告：`docs/engineering/endless-v1-skill-repair-followup-acceptance-20261218.md`
- 证据目录：`docs/engineering/endless-v1-skill-repair-followup-evidence/`

未改战役配置、全局数值、存档格式、`tools/Build-Game.ps1` 仓库脚本或历史包。

## 4. 验证命令与结果

在仓库根执行，日志均已留存在证据目录：

| 命令 | 退出码 | 关键输出 |
|---|---|---|
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1` | 0 | `EndlessTests OK passed=53896`；含 `combination checks passed=51507 total=3003`、旧 RC1 样本、在途断点、连续续守 |
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--cards')` | 0 | `card diff checked=135 fails=0` |
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-Tests.ps1 -Simulate` | 0 | `规则测试：通过 141，失败 0` |
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-TrioTests.ps1` | 0 | 原 Trio 专项通过 |
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-DrillTests.ps1` | 0 | 原 Drill 专项通过 |
| `powershell -ExecutionPolicy Bypass -File ./UnityGame/Tests/Run-MetaDomainTests.ps1` | 0 | `MetaB1领域测试：通过 9，失败 0` |
| `python tools/build_meta_content.py --verify-only` | 0 | `database-meta.json verify OK（44 heroes, 5 levels, 28 tactics, 12 doctrines, 20 achievements）` |
| `python tools/build_game_content.py --verify-only` | 1 | 历史基线差异：`GameDatabase` 字段 `{'Meta','TacticCards'}` 与 `LevelDefinition` 七字段（`Deployment`、`CombatRuleVersion`、`FactionCombo`、`Stratagem`、`FreePrepDeployment`、`TacticDraft`、`WavePacing`）；未为消除旧告警改数据 |
| Unity `Verify` | 0 | `配置验证通过：25位人物，5张地图`，日志 `unity-verify-20261218.log` |
| Unity `EndlessV1` | 0 | `Endless RC1 UI验收通过 .../docs/ui/runtime-endless-v1-rc1/20261218-113145861 peakCombo=95`，日志 `unity-endlessv1-20261218.log` |

Unity 说明：本机 PowerShell 5.1 会话下直接运行仓库 `tools/Build-Game.ps1` 第 78 行读取 `ProcessStartInfo.EnvironmentVariables` 出现空值；为完成既定验收，使用该脚本的临时副本，仅在该行增加 null 安全判断，以相同 Unity 6000.3.28f1 批处理和参数执行 `VerifyProject` / `UiEndlessChecks.Run`。仓库内 `tools/Build-Game.ps1` 未改，临时副本已清理；历史 `UnityGame/Logs/build-*.log` 已保留原状。新日志与截图使用独立路径。

## 5. 未验项与后续

- 未生成新包，按本次要求暂不打包。
- 未做 Android/真机触控、异形安全区与全部机型实测。
- 未做真实逐将听感与长局性能/数值拟合（任务书原列为 P3）。
- 未发现遗留的 P1 阻塞项；以上未验项不影响本轮领域与 Unity 验收结论。
