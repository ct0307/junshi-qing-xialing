# 军师请下令 · 无尽演武 V1.0 RC1 验收

本次在现有十五将的工作区上定点修复；Windows 打包从校验指纹的工程副本执行。既有战役、剧情、B3 「黄巾旧档」、旧三将与其他并行文件沿用原路径。复用无尽演武目录中六张 Flow 图集，图集和元数据与开工哈希一致。未提交、未推送或发布。

## 实施

- BattleSession.Endless.cs：郭嘉自然解冻与选将引碎收敛到同一判定，碎玉惊雷两圈、每三纹一锥、至多三锥；孙策江东小霸王先突进，再锁一人三刺与重落，目标死亡可转最近强敌，找不到则落回阵位。单位、特效和事件都仍归原 HeroId。保留旧版回放规则，RC1 用现有命令列表的首条标记读取，不迁移战役或旧演武存档。
- EndlessStage.cs、EndlessStage.Effects.cs、EndlessStorage.cs：区分全队和单席集火，入军帐、切后台、取消触摸清焦点；军功更新到当步按钮，断点轮写后回读确认，续守后的下一断点保留旧日志及新指令。采用稳定局标识，城破结算防重复。已知旧断点如果原来未记录手动集火，缺失输入不能从旧文件推断；保留原数据。
- UiEndlessChecks.cs、EndlessTests.cs：保留原断言并追加普通帅帐真实射线、自然经济满五席、旧槽回退、连续两波和再次冷启、战败与重开。复验中发现渲染顿帧会令墙钟步数不同，最终按相同模拟时间与同一未退出会话对账，不绕过结果断言。
- YanyiBuild.cs、Build-Game.ps1、YanyiGame.cs：新增 WindowsEndlessRC1、全新批次目录及显式独立包内验收。正常版仍走旧存档路由，只有指定验收开关的进程用隔离内存档。

## 证据

- 专项：Run-EndlessTests.ps1 退出 0，3635 项检查；45 局单将（每将基础及双觉醒）、3003 个五人组建映射、郭嘉自然/手动碎冰与二次冷启，另有孙策独立三刺/重落事件。
- 长局：EndlessTests.exe --long 30 1800 退出 0，30 种子 × 两策略，55 局城破、5 局截断尚存。记录 long-60-1800.log；不是玩家真机数据。
- Unity：UiEndlessChecks.Run 退出 0，从普通封面及帅帐进入，验证十五将三选一、军功招募到五席、强化觉醒、单席/全队集火、暂停后台取消、续守、战绩、败后重开与返回，16:9 和 20:9 留 17 张截图。截图目录：docs/ui/runtime-endless-v1-rc1/20261217-225709467/。证据：.planning/endless-v1-rc1-20261217/ui-rc1-seventh.log。
- 战役全关自动布阵胜利，规则 141 项零失败；Meta、竞速、局内军策、B3、三将、剧情纯规则通过。build_meta_content.py 与正式剧情内容校验通过；旧 build_game_content.py 仍按旧口径校验，报告 Meta、TacticCards 等预先存在的字段差异，没有改数据库掩盖。实际退出码：
~~~text
Run-Tests.ps1 0
Run-MetaDomainTests.ps1 0
Run-RaceTests.ps1 0
Run-RogueliteDomainTests.ps1 0
Run-DrillTests.ps1 0
Run-TrioTests.ps1 0
Run-StoryDomainTests.ps1 0
build_meta_content.py 0
build_game_content.py 1
check_story_content.py 0
~~~
- 独立 Windows：Unity 6000.3.28f1 构建退出 0；复制文件哈希逐项相同。实包用 Direct3D 启动，内存档走封面、帅帐、十五将池、开战、暂停、重开、返回，且归津志已启用；进程退出 0。包内验收不等于真人试玩。日志：.planning/endless-v1-rc1-20261217/build-windows.log 与 player-smoke.log。

## 交付

- UnityGame/Builds/EndlessV1RC1/20261217-225812/Windows/YanyiSandpan.exe（需保留旁边的数据文件夹）
- UnityGame/Builds/EndlessV1RC1/20261217-225812/EndlessV1RC1-Windows.zip
~~~text
File count: 147
EXE sha256: 6bcfbeece56920791f00a04becd2f6b58c7fd984e4cbc4fc4293a8053a8da698
ZIP bytes: 238939616
ZIP SHA256: e23f316e8ae9dc50bdb892872c4af04186e0a59236cd4451086b27f91b3aefb0
ZIP CRC: PASS
Historical ZIPs unchanged: 2
~~~
- 未验：真人长局、真实鼠标/触屏手感和逐将听感、异形真机安全区及温升、安卓 RC1。长局五局至 1800 秒仍存活，未算作城破；当前不据此给最终平衡结论。
