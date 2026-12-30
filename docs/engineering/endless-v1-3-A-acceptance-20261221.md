# 无尽演武 V1.3 阶段 A 验收记录

2026-12-21 · 《军师请下令》 · Unity 6000.3.28f1 · 工作区基线 `13ab0eb0` 加原有未提交改动

**阶段 A 的代码与本地验收通过。** 新局仍为规则 6 的 RC3。此结论覆盖续守、版本判定和结算去重，未开放规则 7，未做 Android 覆盖安装、设备性能测试或发行打包。

## 验收依据

按[开发方案第 12、15 节](endless-v1-3-plan.md)执行。Gemini Helium 高提供领域层主要补丁，Codex 独立构造历史回放对照、验证差异、调整候选回放并完成界面集成与验收。仅保留源码和测试数据，运行时不引用旧版 DLL。

| 检查 | 实测结果 |
|---|---|
| 修复前 | 原 RC3 只能恢复 RC2 的 37/60 个断点，有 11 局两个相邻断点都失败。种子 10 第 18 波在修改前复现失败。 |
| 自动识别 | RC2、RC3 各 60/60 成功。各有 23 个断点唯一匹配，另有 37 对内容相同。保留原始命令、余额、城防、击破、阵容、候选、时间、调度等校验。 |
| 指定版本 | 为同一批断点明确标记来源后，120/120 的恢复及两波后快照与各自历史程序一致。错标且结果不符时拒绝，未知版本不降级。 |
| 二次冷启 | 自动 120 次、指定 120 次均续打两波，再次冷启与续打快照一致。检查出手、累计实伤、个人击破、抽牌及招募随机状态等。 |
| 历史规则 | 规则 1～5 逐一冷启、续打两波、再次冷启，保留旧指令，历史调度不开放。另测付款、跳过、到期和指令校验。 |
| 存储与界面 | 在 Unity 内存双槽中验证读取不迁移、下次清波写入、未来版本保护、同局回退和波号提示、双槽失败、结算中断、重启后重复回调、终局备份。 |

## 无标记旧档的实际影响

按种子 1～30 各取第 17、18 波。比对两套历史程序以 30 Hz 运行，尚待觉醒时选甲，可买时买首牌。每次续打两波，保存后再恢复。以下计数为断点数，不能当成玩家占比。

同一份无标记断点可能支持两种完整重放。优先用同局、较早、指令前缀与实际清波结果均吻合的上一槽判定。候选回放时同步检查上一槽，每份未标记断点最多试跑两次。缺少有效证据时依方案采用 RC3 并记录警告，读取不修改原档。明确版本后仅以该版本再次续守。

**37 对旧档内容完全相同，其中 9 个 RC2 样本按默认 RC3 恢复后存在统计差异。** 种子 4、9、12、29 各为第 17、18 波，另有种子 8 第 17 波。前八个样本续打两波后的波数、耗时、城防、击破、漏兵、军功、阵容和候选一致，但部分武将统计不同。种子 8 续至第 19 波，耗时从约 275.67 秒变为 276.77 秒，两者城防均为 30、击破 1354、军功 7。未推断此后整局相同。种子 8 第 18 波和种子 10 两波可按真实规则区分。

## 复验方法

仓库根目录 PowerShell 运行。固定数据位于 `UnityGame/Tests/Fixtures/endless-rule6-pairs.json`，含两套历史输入和独立输出。三个小夹具用于常规快速回归。不得从当前待测程序重新生成参考值。

```powershell
./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--compat')
./UnityGame/Tests/Run-EndlessTests.ps1
./UnityGame/Tests/Run-FeedbackTests.ps1
./UnityGame/Tests/Run-Tests.ps1 -Simulate
python tools/build_meta_content.py --verify-only
python tools/build_game_content.py --verify-only
```

| 执行项 | 关键结果 |
|---|---|
| 历史矩阵 | `Compatibility OK auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9` |
| 无尽、反馈、模拟 | `EndlessTests OK passed=119802`，反馈 7 项、规则 142 项通过，全部关卡模拟胜利。 |
| 内容校验 | 元数据 44 将、5 关、28 军策，基础配置 25 角色、5 关、43 波，均通过。 |
| Unity | `Build-Game.ps1` 的 `Verify` 和 `EndlessV1` 均退出 0，包含旧规则、满阶界面、稳定输入和双槽测试。 |

本机证据目录为 `.planning/endless-v13-A-20261221/`，最终使用 `a3-compat.log`、`a3-endless.log`、`a1-feedback.log`、`a1-sim.log`、`a1-meta.log`、`a1-content.log`、`unity-a1/`、`screens-a1/`。早期同目录 a1 无尽用例曾错误共用不同规则的开局种子，已按各规则生成合法开局并重跑。历史输入来源为 `.planning/endless-audit-20261221-174929/cp` 和 `cp3`。

## 交接边界

- `EndlessSave.cs`、`EndlessDraft.cs`、`BattleSession.Endless.cs` 分离战斗修订、牌池和判定。规则 1～5 保持 0，规则 6 的 0 只供旧档识别，2/3 为确定版本。
- `EndlessCardPreview.cs` 校准旧版马超冲骑和孙尚香火签提示。`EndlessStage.cs`、`EndlessStorage.cs` 负责续守、失败保护及终局版本。保留原有界面改动。
- `EndlessTests.cs`、`Tests/Fixtures/`、`UiEndlessChecks.cs` 覆盖回放、错误分支和界面恢复。后续按[Helium 执行书](endless-v1-3-helium-B-F.md)扩展，分版本最佳成绩与挑战在 E 实现。
