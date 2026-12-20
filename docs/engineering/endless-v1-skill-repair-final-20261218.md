# 无尽演武 · 十五将技能修复交付报告（2026-12-18）

> 对应任务书：[endless-v1-skill-repair-20261217.md](endless-v1-skill-repair-20261217.md)。过程证据见[进度记录](endless-v1-skill-repair-progress-20261217.md)。本报告只汇总最终验收，不替代过程日志、截图和旧包。

## 1. 交付结论

- 15/15 武将、135/135 张牌（15 基础 + 45 精进 + 90 新招）均有固定逐牌断言。
- 30/30 项觉醒（15 甲 + 15 乙）均有固定场景。
- 15 选 5 共 3,003 个组合通过建队、定义唯一、位置、抽牌与第六人拒绝检查。
- E1 四组跨将组合全部有固定刺激与结果断言。
- 保留 RC1 真实旧断点、旧规则招募、旧游重放路径；未清档、未改历史包、未提交、未推送。
- A～D 机制修复、E1 重放/组合、E2 可自动核验部分均已完成；真机、真实听感与独立新包仍属未验项。

## 2. 逐将验收

| H | 武将 | 基础/精进/新招 | 觉醒 | 逐牌固定断言入口 | 结果 |
|---|---|---|---|---|---|
| H00 | 关羽 | 1/3/6 | 甲/乙 | `H00CardChecks` | 通过 |
| H01 | 赵云 | 1/3/6 | 甲/乙 | `H01CardChecks` | 通过 |
| H02 | 周瑜 | 1/3/6 | 甲/乙 | `H02CardChecks` | 通过 |
| H03 | 张飞 | 1/3/6 | 甲/乙 | `H03CardChecks` | 通过 |
| H04 | 马超 | 1/3/6 | 甲/乙 | `H04CardChecks` | 通过 |
| H05 | 黄忠 | 1/3/6 | 甲/乙 | `H05CardChecks` | 通过 |
| H06 | 张辽 | 1/3/6 | 甲/乙 | `H06CardChecks` | 通过 |
| H07 | 典韦 | 1/3/6 | 甲/乙 | `H07CardChecks` | 通过 |
| H08 | 夏侯惇 | 1/3/6 | 甲/乙 | `H08CardChecks` | 通过 |
| H09 | 司马懿 | 1/3/6 | 甲/乙 | `H09CardChecks` | 通过 |
| H10 | 郭嘉 | 1/3/6 | 甲/乙 | `H10CardChecks` | 通过 |
| H11 | 孙策 | 1/3/6 | 甲/乙 | `H11CardChecks` | 通过 |
| H12 | 陆逊 | 1/3/6 | 甲/乙 | `H12CardChecks` | 通过 |
| H13 | 甘宁 | 1/3/6 | 甲/乙 | `H13CardChecks` | 通过 |
| H14 | 孙尚香 | 1/3/6 | 甲/乙 | `H14CardChecks` | 通过 |

逐牌前提、固定敌、预期与实测见 `UnityGame/Tests/EndlessTests.cs` 的对应 `HxxCardChecks`，过程记录见进度文档。觉醒固定场景分布在 `BatchBChecks`、`BatchCChecks`、`BatchDChecks`、`BatchCDChecks` 及 `H08AwakeningChecks`。未把 `--cards` 总伤冒烟计作逐牌验收。

## 3. 关键真实修复

- H06 斥候按搜索半径硬限制，范围外不借全图最近敌回退。
- H08 独眼记名在 `EC(8,7)>0 || Aw(8)==2` 时设置，修复乙觉醒无效。
- H14 k5 逐兔改为飞行后追当前最低生命比例残敌，不再是无独立效果的牌；手动爆心仍固定。
- H00 链/龙震、H01 七进七出、H02 火带与乙双火、H03 共享回音上限、H04 铁骑旗/接应、H05 归群、H06 转旗、H07 蓄层/保层、H08 回潮、H09 影印分账、H10 霜痕/碎冰、H11 三叠/乙重落、H12 传火/薪火、H13 蓄层/铃线、H14 大爆与逐兔、H03/H04 等此前已按任务书修复并留证据。
- E2 表现：冲阵与线形反击不再一律画圆；挂旗/影印落到事件 Target；爆弹预告与实爆分阶段，实爆用最终中心与半径；格位映射由 Unity 自动检查。

## 4. 证据

- 领域：`UnityGame/Tests/Run-EndlessTests.ps1` → `EndlessTests OK passed=52993`，退出 0。
- 牌面冒烟：`-TestArgs @('--cards')` → `135 fails=0`。
- 元内容校验：`python tools/build_meta_content.py --verify-only` → 44 将、5 关、28 军策、12 军略、20 成就，退出 0。
- 基础内容校验：`python tools/build_game_content.py --verify-only` → 退出 1，原因是历史 `LevelDefinition` 字段口径差异（`WavePacing`、`CombatRuleVersion`、`FactionCombo`、`FreePrepDeployment`、`TacticDraft`、`Deployment`、`Stratagem`）；按任务书记录基线差异，未改数据制造通过。
- 3,003 组合：`combination checks passed=51507 total=3003`。
- 非法单将 `99`：非零退出，已由脚本收口。
- Unity Verify：`endless-skill-fix-20261218-verify-r9.log`，退出 0。
- Unity EndlessV1：`endless-skill-fix-20261218-endlessv1-r9.log`，退出 0，日志“Endless RC1 UI验收通过”，截图目录 `docs/ui/runtime-endless-v1-rc1/20261218-105927134/`。
- 最近回归：`r7` 的 Trio、Drill、Meta、全关模拟均退出 0；E2 表现改动后重跑 Verify/EndlessV1。
- 旧样本：`endless-v1-legacy-rc1-checkpoint.json` 经新 `ContinueEndless` 回放，军功/击破/波次/城防/候选/购牌/觉醒一致。

## 5. 未验项与剩余问题

- 未做真实逐将听感；当前只核对事件到音效映射，未用耳朵判定全部音频。
- 未做 Android/真机触控、全部 20:9 及异形安全区实测。
- 未获打包授权，未生成独立新包；历史 RC1 Windows 包保留。
- `tools/build_game_content.py --verify-only` 仍因历史字段口径返回 1，未为消除告警修改数据；元内容校验已通过。
- E2 逐段画面时序、密群限频和所有武将同时在场的手感仍需人工抽查。
- 少数深化机制仍以固定场景和代码路径为准，未做长局性能/数值拟合（任务书列为 P3）。
