# 军师请下令 · 无尽演武 Windows 试玩验收 20261218-161257

2026-12-18，Unity 6000.3.28f1，Windows x64，普通封面进入帅帐。[本轮任务书](endless-v1-playtest-fix-windows-20261218.md)以 20261218-132704 为对照。六项均有修复或验证证据，临阵调度按试验保留。典韦的席位差距、F1 性能警告和 D3D12 缓存写入问题仍需关注。

## 交付与证据

- EXE 位于 `C:\Users\chentao\Desktop\移动应用开发\UnityGame\Builds\EndlessV1RC1\20261218-161257\Windows\YanyiSandpan.exe`
- ZIP 位于 `C:\Users\chentao\Desktop\移动应用开发\UnityGame\Builds\EndlessV1RC1\20261218-161257\Endless-Playfix-Windows-20261218-161257.zip`。解压保留完整 Windows 目录。
- 证据根目录为仓库内 `.planning/endless-playfix-20261218-1600/`，下文短路径均相对此目录。可直接打开[十局对照](../../.planning/endless-playfix-20261218-1600/final/playfix-runs.csv)、[典韦换位](../../.planning/endless-playfix-20261218-1600/spaced/dianwei.csv)、[主局记录](../../.planning/endless-playfix-20261218-1600/final/83-dispatch/round.txt)和[画面目录](../../.planning/endless-playfix-20261218-1600/final/83-dispatch/)。
- 修前图与记录在 `.planning/endless-hands-on-20261218/evidence/`。接手批次 144749 的脚本在种子 17 请求不存在的招募按钮，且关闭调度只作用于大厅会话。新脚本在新开局后设置对照开关，按实际候选选将，取自然可招到赵云且典韦在第四席的 83、530、680。长局使用内存档、30 Hz、场景射线及按钮点击。隔离副本与主工程 152 个运行和编辑器 C# 文件哈希一致，见 source.txt。实包从主工程生成，隔离测试脚本不在包内。

## 01　临阵调度已修复，保留试玩

原局全员满阶后仍有 910.47 秒。新局五席全满后，每六波敌将战清波时开放一次，未处理窗口到期换新。入口位于右下角，取消可稍后再选，跳过免费。以 300 军功指定一将，至下次敌将战结束失效。手动集火优先。修复了弹层暂停时拒绝交易、旧机会占用下一窗口、周瑜自动改写落点和清波断点顺序问题。旧规则 1～3 不启用调度，新局使用规则 4。涉及 Domain 下 BattleSession.cs、BattleSession.Endless.cs、EndlessDraft.cs、EndlessSave.cs 及 Presentation 下 EndlessStage.cs。

|种子与做法|窗口|选择顺序|有效改靶|漏兵|秒|波次|击破|余额|
|---|---:|---|---:|---:|---:|---:|---:|---:|
|83 旧规则|0|无|0|6|1322.17|66|6122|5936|
|83 关闭|0|无|0|3|1362.27|66|6125|5951|
|83 跳过|4|全部跳过|0|3|1362.27|66|6125|5951|
|83 调度|3|跳过、周瑜密集、赵云追将|47|3|1004.90|60|5495|3816|
|530 关闭|0|无|0|15|736.60|50|4444|2038|
|530 跳过|2|全部跳过|0|15|736.60|50|4444|2038|
|530 调度|2|跳过、周瑜队首|76|15|895.87|54|4860|2767|
|680 关闭|0|无|0|15|742.50|49|4336|1783|
|680 跳过|2|全部跳过|0|15|742.50|49|4336|1783|
|680 调度|2|跳过、周瑜队首|37|15|824.90|51|4547|1968|

三组跳过与关闭的时长、漏兵、余额、波次、击破、满阶时间、枪印峰值和逐将统计一致。策略依据上一段敌将推进程度、漏兵和敌群规模选择，改靶按与默认目标或周瑜默认落点的差异统计。83 提前 6 波城破，另外两局多守 4 波和 2 波。早期试跑 long/ 中，530、680 让赵云拦截队首时均未改靶。选择可能无收益，脚本无法证明玩家偏好。

- endless.log 的固定布局中默认目标为 6，赵云追将命中 5、拦截命中 6、密集命中 1，分别实扣 416.5156、156.5859、156.5859。三组均由 400 降至 100。另测 299 拒绝、300 成交、暂停、重复、非法、失效、集火与释放。
- final/83-dispatch/ 中 408.03 秒第 42 波中途满阶，419.77 秒清波后仅 210 军功，确认不可用，取消后跳过。第 48 波 1660 降至 1360，第 54 波 2751 降至 2451。跳过和付款各连续冷启两次，见 COLD 行。19-resumed.png 验证续守显示周瑜指令，确认重开后无残留。第一次冷启取内存存储，第二次取推进至下一清波后的序列化断点。
- 全程从普通帅帐进入，20 秒暂停开启减闪、第五席及全队按住与释放、重抽一次、100.03 秒切换 2×、查看战绩、研习 75 次、觉醒 5 次、城破返回再进入。194 次计数操作，无射线遮挡。结算 1983 + 577 + 2564 + 1 + 370 = 5495，逐将实伤求和约 22,435,790，纪录只增加 1 局，已结束断点无续守入口。后置续守检查单独注入测试内存档。

## 02　枪印黑底及失效残留已修复

原 14-dense.png、15-max.png、leak.png 出现黑底，单敌最多 25 根。EndlessStage.Effects.cs 复用去黑底材质。BattleSession.Endless.cs 按根保留待返刺和可能衍生返刺的探路动作，最后一次结算、取消、死亡、漏过和城破后回收。EndlessFeedback.cs 用静默 mark_expire 区分自然过期与真实碎印。

- final/83-legacy/ 复现原 411.70 秒满阶及 1322.17 秒城破，五将击破与实伤逐项相同。挂印峰值领域和画面各 82，单敌峰值降至 2。新规则 83 调度组峰值 66/66，跳过组 95/95。十局终场均为 0/0。
- spaced/marks.txt 及同目录 marked、return 图覆盖普通兵与张角、1×/2×、减闪开关。实中均碎两印，合计实伤 2011.25。移出返刺线后两枚静默过期，零碎印，仅去程 331.296875。audit/ 保存贴身目标样例。final/83-dispatch/14-dense.png、15-max.png 与 leak.png 无原黑块。双根并存、暂停保留、单根消费、取消和重开见 EndlessTests.cs 与 regression/build-endlessf1.log。

## 03　卡牌特效已归框

原 01-opening.png、10-upgrade.png、11-awake-1.png 横向锚点落在左沿。EndlessStage.cs 的 CardBase 按 488 或 580 宽度取中心，图集格保持 3∶2，光晕同心。复核 final/83-dispatch/ 同名及 wide 图。spaced/keys.txt 记录开局、研习、觉醒各卡 10%、50%、90% 横向位置的第一射线命中，插图不拦截。旧三将及双列图集映射见 regression/build-endlessv1.log。

## 04　选将说明和战场将印已修复

孙策、马超觉醒说明原为 42 高，五席觉醒名曾截字。EndlessStage.cs 将说明分成两个 72 高区域，内收文字避开花纹，价格移至内框上方，将印用两行。spaced/text-clipping-audit.csv 对 15 将、未觉醒和甲乙、0/6/9/10/15 阶、研习详情及放大将印共检查 1530 组，截字 0。对照 1920×1080 与 2400×1080 的 01-opening、10-upgrade、11-awake-1、15-max、15-max-2400 及 spaced/selected.png。字符检查复用实际字体及控件尺寸，画面抽检覆盖拥挤状态。

## 05　典韦空挥挂伤已修复，站位差异仍在

原局典韦仅 23 击破、约 58 万伤害。red.log 证明近战半径 175 外的 176 处仍凭空触发两跳咬定，合计 32.03125。BattleSession.Endless.cs 改为只从本段命中且存活的目标中选择，保留旧局重放。endless.log 中 100 处敌将、175 边缘、176 和 500 圈外分别受伤 270.421875、101.6640625、0、0，双戟对 1 血目标只计 1 点 1 杀。无全局伤害或卡价调整。

受控组固定各自自然五将和敌潮，交换第一与第四席，六阶入队，80 秒全满，240 秒截止。spaced/dianwei.csv 共 36 行，分入队、全满、敌将波三类，敌将波与前两类重叠。记录圈内接敌秒数、出手、实中、狂意峰值/增加/衰减、旋转段、实伤、击破、漏兵与城防。狂意按敌数变化，旋转以主手计数触发。下表仅统计满阶后 160 秒。

|种子|旧第四席实伤|新第四席接敌秒 / 实伤|新第一席接敌秒|新第一席出手 / 命中|新第一席伤害 / 击破|
|---|---:|---|---:|---|---|
|83|27607.81|0 / 0|55.80|201 / 1705|142410.09 / 40|
|530|22651.44|0 / 0|62.83|229 / 2528|220785.60 / 130|
|680|19469.91|0 / 0|61.10|218 / 2076|186839.56 / 126|

三组第一席均蓄至 6 层，第四席均为 0 层，均无漏兵、城防 30。第四席早期接敌不足，原缺陷反而虚增贡献。长局进入后段仍能命中。暂不调高攻击力，未证明不同席位或所有阵容平衡。

## 06　快捷键、按钮和提示条件已统一

原 06-team.png、15-max.png 满员后仍提示 Q、满阶后仍提示 E。EndlessStage.cs 共用可执行状态，弹层阻止快捷键穿透，移动平台不展示键位。spaced/keys.txt 覆盖 99 军功均禁用、100 均可用、满员仅 E、最后一张后均不可用及待觉醒。调度开闭和满阶续守见主局图。通过调用实际快捷键分支和按钮射线验证，未注入系统按键。

## 回归、构建与完整性

以下命令从仓库根执行，最终各项退出码均为 0。测试文件为 UnityGame/Tests/EndlessTests.cs，运行时代码根为 UnityGame/Assets/Scripts/。失败定位及修复过程保留 red.log、first.log、second.log。Unity 专项输出分别使用独立且原先不存在的进程级 YANYI_F1_OUTPUT，未覆盖旧图。

~~~powershell
./UnityGame/Tests/Run-EndlessTests.ps1
./UnityGame/Tests/Run-EndlessTests.ps1 -TestArgs @('--cards')
./UnityGame/Tests/Run-FeedbackTests.ps1
./UnityGame/Tests/Run-Tests.ps1
$e = ".planning/endless-playfix-20261218-1600"
$id = Get-Date -Format 'yyyyMMdd-HHmmssfff'
& "$e/unity.ps1" "regression-$id"
& "$e/run.ps1" "audit-$id" -Audit
& "$e/run.ps1" "long-$id"
./tools/Build-Game.ps1 -Target WindowsEndlessRC1 -LogDirectory "$PWD/$e/build-$id"
~~~

- endless.log 54274 项断言，cards.log 135 张牌零失败，feedback.log 7 项，common.log 140 项。regression/results.txt 记录 Verify、EndlessV1、EndlessF1、EndlessF1Samples 全部完成，12 组样板齐全。自动截图在 docs/ui/runtime-endless-v1-closeout/20261218-160839285/。隔离工程的 PlayfixVerify-final.cs 为长局脚本快照，Game/Assets/Editor/PlayfixVerify.cs 仅另调了定向枪印目标间距和采样时刻。
- F1 的 75 秒编辑器夹具对比两种表现模式，P95 中位数首次为 0.241 / 0.269 ms，单独复测为 0.241 / 0.270 ms，约高 12%，两次均触发 10% 警告。见 regression/build-endlessf1.log、perf/build-endlessf1.log。该对比无法单独归因于本轮改动。未验证真人手感、音效听感、Android 及真机帧率。
- build/build-windowsendlessrc1.log 记录新构建成功。第一次交付脚本路径比对未规范化分隔符，核实日志与绝对路径后继续同一批次。以 Windows 目录为工作目录，Start-Process -WindowStyle Hidden -Wait -PassThru 执行新 EXE，传入 `-batchmode -checkEndlessRC1 -logFile "<独立日志绝对路径>"`。build/player.log 与额外带 `-force-d3d11` 的 build/d3d11.log 均含 `Endless RC1 player OK`，覆盖封面、帅帐、15 将池、选将、开战、暂停、重开、返回和剧情。默认 D3D12 查询调试接口失败，退出时报告 PSO 缓存写入错误，D3D11 未复现。未见未处理异常、资源缺失或着色器编译错误。长局和截图来自隔离 Unity 工程，实包仅做入口冒烟。
- 使用 `python "$e/package.py" "<新批次绝对目录>"` 创建 ZIP，脚本拒绝覆盖已有 ZIP。package.json 验证 AMD64、147 个文件、原始 720024575 字节、ZIP 235016269 字节、CRC 与逐文件 SHA256 全部一致。before.json 记录旧包，复核旧 EXE 与 ZIP 未变。Unity 启动器两版相同，managed.txt 中领域和表现 DLL 的哈希均已变化。

|文件|SHA256|
|---|---|
|两批 EXE|`6bcfbeece56920791f00a04becd2f6b58c7fd984e4cbc4fc4293a8053a8da698`|
|旧 ZIP|`9fc46c7401a7b81deb74bb826e7239170ede5a2e0b13e6aafd56877e559a1e0c`|
|新 ZIP|`4fbeac49c2f304bf509b4b61afc3761478fe925050f93b5648fd00c2176b3661`|
