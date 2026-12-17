# 军师请下令版本记录

本页按构建目录日期整理自根目录 [AGENTS.md](../../AGENTS.md)。以下保留当时的原文，“当前”“最新”“本轮”和验收结论仅指对应版本。路径均相对仓库根目录，旧命令可能覆盖已有产物。

## 2026-12-17 · B6 三将演武

- 承接 B5 单图独立样板，保留三将、9×3 武技与每将双觉醒、200 开局军功、100/100/150 招募、100 强化/20 重抽及无存档规则；不扩充武将，不改战役配置、共享 `DrillWave` 与军功口径。
- 技能质变：关羽「青龙过关」改为累计斩获续刀（三破续第二刀、累计六破续第三刀并引动龙震），斩获越多下一刀越快；「单刀赴会」斩敌后刀气外放并缩短下一刀。赵云「长坂回龙」回程击穿枪印时溅射并提高枪印倍率；「七进七出」连突枪势逐段递增、七进收枪爆裂、连突斩获回补枪势，折向优先串起更多新敌。周瑜「烈火封江」沿最近火场回卷至多三道火浪并给卷中敌人附加「封江」（随后灼烧伤害 +45%）；「赤壁鏖兵」焚尽敌人时爆燃并波及周围。武技/觉醒文案同步更新。
- 打击与割草表现：复用既有 Flow 2K 墨迹图集与商业国风 UI，未新增生图、音频或依赖；新增连破五档（连破→横扫千军→所向披靡→势不可挡→万人莫敌）、左下实时连破计数、高连破震屏/顿帧/闪白、三色击杀墨爆与觉醒脚下本色气势环、命中按强度缩放的震屏与粒子、七进残影、火浪亮焰锋线与常驻火场焦痕/呼吸火环的区分；三将技能音效拆分冷却与音色。
- 后期平衡：仅调整 `BattleSession.Trio.cs` 的 `TuneTrioWave` 第 19 波以后（成长平方项 0.0017→0.0006，后段精兵血量 ×0.86、敌将 ×0.78）；前 18 波、共享 `DrillWave`、军功与武将成长不变。长局模拟沿用 TrioTests 满编自动策略，跑至 900 秒或城破：首次满编 17.0–19.0 秒、全满阶 186.5–193.7 秒；首次漏怪第 74–80 波，6 局 900 秒快照中城防 2–24 或已城破；继续跑到城破时第 76–83 波、约 898–971 秒（见 `.planning/trio-b6-20261217/strategy-real-c0006.log`）。同技能回退 B5 波次公式的对照为首次漏怪 58–63 波、60–65 波城破（709–775 秒）。
- 自动化：`Run-TrioTests.ps1` 通过（3 主将×100 种子招募、原 15 局 450 秒断言并新增龙震/枪印溅射/单刀刀气/七进爆裂/赤壁爆燃断言、6 局长局）；`Run-Tests.ps1 -Simulate` 141/141；`Run-DrillTests.ps1` 三路线通过；`Run-MetaDomainTests.ps1` 9/9；`python tools/build_meta_content.py --verify-only` 通过（44 将、5 关、28 策、12 军略、20 功勋）。`build_game_content.py --verify-only` 仍按 25 将旧口径报告字段差异，本轮未改配置或该脚本。
- Unity `Trio` 退出 0，输出 14 张 1920×1080 截图至 [B6 验收目录](../ui/runtime-trio-b6-20261217/)（新增 `mow.png`，已抽查觉醒文案完整）；`WindowsTrio` 独立构建至 `UnityGame/Builds/TrioB6-20261217/Windows`，目录已存在时拒绝覆盖。独立包 Direct3D 12 启动冒烟通过并输出 `TrioB6 开局就绪`。ZIP `UnityGame/Builds/TrioB6-20261217/军师请下令-三将演武-B6-Windows.zip` 共 148 项、217,311,451 字节、SHA256 `306629681be41fa6e60514590f573e8b94c8e5d0693c9dc24deaa3488287b350`，CRC 通过。B5 ZIP 哈希仍为 `c34e2d17f07aaa97ed07f2275e972951d2870c3f93a83410615e08a28d450254`。未做 Android 构建、真人手感/听感或真机验收；策略日志与脚本保留在 `.planning/trio-b6-20261217/`。

## 2026-12-17 · B5 三将演武

- 承接 B4 单图独立样板。200 军功开局，100 自选主将，100 随机增援，150 招募最后一人。强化 100，首轮保证至少一张动作牌，重抽 20。每将六阶免费觉醒。不开启战役存档。
- 青龙过关每段斩三人续刀，最多追加两段。七进七出每命中两名新敌获得一次续突，优先找新目标，余势追击强敌，最多七段。烈火封江沿最近三处火场反卷。保留另外三种觉醒、27 项专属武技及 B4 的 Flow 图集。
- `Run-TrioTests.ps1` 覆盖三位主将各 100 个招募种子及 15 局战斗，赵云实测达到七段。战役 140 项、B3 三条路线通过。六局满编在 450 秒时均未漏怪，后期难度待调。
- `./tools/Build-Game.ps1 -Target Trio` 产出 [13 张编辑器截图](../ui/runtime-trio-b5-20261217/123606267/)。`WindowsTrio` 产物在 `UnityGame/Builds/TrioB5-20261217/Windows/`，目录已存在时拒绝覆盖。独立包 Direct3D 12 启动通过。ZIP 共 148 项，CRC 通过，SHA256 `c34e2d17f07aaa97ed07f2275e972951d2870c3f93a83410615e08a28d450254`。未验证 Android 或真人手感。
- B4 包保留在 `UnityGame/Builds/TrioB4-20261217/`，旧版截图保留在 [B4 验收目录](../ui/runtime-trio-b4-20261217/)。

## 2026-12-17 · 移动版与名将录

- 移动端迭代见 [B2](mobile-b2-20261217.md) 和 [B3 黄巾无尽](mobile-b3-20261217.md)。B3 的 Windows 与 Android 产物位于 `UnityGame/Builds/MobileB3-20261217/`。
- 名将录的 Windows 试玩包依次保存在 `UnityGame/Builds/` 下的 `RosterBio-20261217/`、`RosterIntro-20261217/`、`RosterCareer-20261217/`。人物小传数据见 `UnityGame/Assets/Resources/Game/hero-biographies.json`。

## 2026-12-15 · Meta B1 帅帐与主菜单

- 当前最新子项目 B1「主菜单外循环骨架 + 启动封面/帅帐主大厅分离 + 商业级国风 UI 重塑」版：`UnityGame/Builds/MetaB1-20261215/Windows`（不覆盖 `MusicV3-20261215`、`Roguelite-20261214`、`AudioRemaster-20261214`、`Expansion-20261214` 与 `Relief-20261202`）。在保留全部 44 将、V3《关山有令》配乐与波间轻肉鸽 28 军策的基础上，落地纯 C# 5 领域外循环引擎（`MetaDefinitions.cs` / `MetaProgressionEngine.cs`，零反射、`/warnaserror+` 与 WebGL/IL2CPP 安全）、`IMetaStorage` 双键热备 JSON 版本化存档（`MetaStorage.cs`：`SchemaVersion=1` + FNV-1a 校验和 + 主/备键自动回退 + 高版本信封/存档只读保护 + 看板名将 `AssistantHeroId` 持久化 + 旧 `GameProgress` 一次性迁移补发首通军功，原成绩键零破坏）、单货币「军功」正反馈结算（首通翻倍 / 完美加奖 / 全 Boss 奖 / 败北 40% 保底）、**商业级国风器物 UI 皮肤与统一微动效层**（Google Flow 2K 生成 + `tools/build_commercial_ui_pack.py` 切图去背 36 枚资产：8 枚主功能/分支纹章 + 12 枚军略星图节点纹章 + 6 枚定位与朱砂龙纹印章 + 深墨/暖宣纸对称古铜雕花九宫格框 + 5 套立体漆金九宫格按钮/胶囊 + 2K「军师帅帐」独立大厅底图 `hub_command_tent_bg.png`；`UiTween.cs` 全站按钮按下 `0.945` 回弹、面板 `Scale+Fade` 缓动展开与红点/光环呼吸脉动）、**纯净仪式感启动封面（`MenuViews.Title`，零 HUD/红点干扰，仅保留主按钮「踏入沙盘」与音量）与独立「军师帅帐」主大厅（`MetaHubView.cs`：顶部帅帐状态/统帅头像/玉璧军功胶囊/返回封面/音量 + 左侧可点击回弹、触发 10 名招牌将真实中文战吼语音 `GameAudio.PlayHeroVoicePreview`、暖宣纸台词气泡与 44 将持久化切换的看板名将舞台 + 右上雕花出征沙盘含 2K 推荐关山图与竖版漆金「出征推演」/「直入本关」+ 右下四联商业纹章 Dock；非 Meta 旧配置仍保持零破坏直进旧主页）**、**四脉连线兵书星图版 12 节点军略阵图 + 右侧暖宣纸雕花单点详卡**（免费洗点 + 一键「军略生效 / 净阵挑战」分榜）、**20 项雕花宣纸功勋墙军功簿**（可领置顶 + 朱砂“已领”龙纹印 + 一键全领）及 **44 将八角古铜将牌名将录**（阵营/定位双筛选 + 定位纹章 + 三维属性条 + 破框立绘背光 + 生涯统计）。正式配置 `database-meta.json`、版本 `meta-b1-20261215-v1`（净阵态 `meta-b1-20261215-pure-v1`，旧版 `database-roguelite.json` / `database-expansion.json` / `database-relief.json` 零修改）。入口 `Meta` / `WindowsMetaB1` / `AndroidMetaB1`；专项 `tools/build_meta_content.py --verify-only`、`tools/test_meta_content.py`（3/3）、`Run-MetaDomainTests.ps1 -Simulate`（10/10）、既有 `Run-Tests.ps1`（140/140）、`Run-ReliefDomainTests.ps1`（15/15）、`Run-ExpansionDomainTests.ps1`（20/20）与 `Run-RogueliteDomainTests.ps1`（11/11）、Unity `Meta`（9 张 1920/2400 商业 UI 截图留档 `docs/ui/runtime-meta-b1-20261215/`，覆盖独立启动封面与帅帐大厅双分辨率）与 `Audio` 回归、独立代码审查全量修复、`WindowsMetaB1` 独立构建（616,524,943 字节）及无界面启动冒烟均通过；Android APK（需英文路径副本）与实机人工手测待后续合并验收。

## 2026-12-15 · Music V3《关山有令》

- 当前最新 V3 配乐《关山有令》+ 44 将 + 轻肉鸽试玩版：`UnityGame/Builds/MusicV3-20261215`（含 Windows 与 Android APK，V2 验签通过，不覆盖 `Roguelite-20261214`、`AudioRemaster-20261214`、`Expansion-20261214` 与 `Relief-20261202`）。将已确认的 10 首 V3 母带 WAV（8 首完整乐句无缝循环曲 103.78–123.43s + 2 首胜负单次结算曲 10.71s/11.67s，44.1 kHz 立体声 `-16 LUFS`）按原路径与原 GUID 接入 `UnityGame/Assets/Resources/Audio/Music/`（未再裁短母带，旧曲备份至 `.planning/music-v3-20261215/before/`，其余 243 个音频资源与 `catalog.json` 音量/循环设定保持不变）；在 `YanyiBuild.cs` 与 `tools/Build-Game.ps1` 新增独立打包入口 `WindowsMusicV3` 与 `AndroidMusicV3`，并修正 `AudioPlaybackChecks.cs` 的 12 声部与 `music.prep` 备战曲断言，补齐全部 10 首曲目的 PlayMode 实播时长/声道/循环检查。验收项：`python .planning/music-v3-20261215/deploy.py`（10/10 逐字节一致 + 10 份备份 + 243 项未变）、`./tools/Build-Game.ps1 -Target Audio`、`-Target WindowsMusicV3`、`-Target AndroidMusicV3 -ProjectDirectory F:\Development\YanyiMusicV3_20261215`（ARM64/IL2CPP，168.65 MB，`apksigner` V2 验签通过）、`-Target AudioPlayback`（18/18 阶段与 10/10 V3 曲目实播通过、无削波）、`-Target AudioRegressions`（5/5 阶段 0 失败）、`Run-Tests.ps1`（140/140）、`Run-RogueliteDomainTests.ps1`（11/11）及 Windows 独立包无界面启动冒烟均通过，详见 `.planning/music-v3-20261215/acceptance-20261215.md`；实机外放/耳机人工听测与 Android 真机实测待用户验证。

## 2026-12-14 · Roguelite 波间军策

- 当前最新 44 将 + 音频重塑 + 局内轻肉鸽「波间军策三选一」版：`UnityGame/Builds/Roguelite-20261214/Windows`（不覆盖 `AudioRemaster-20261214`、`Expansion-20261214` 与 `Relief-20261202`）。在保留全部 44 将、五关原数值与新音频管线的基础上，落地纯数据驱动的 `CombatModifiers` 乘区底座与 6 大战斗事件钩子（`TacticDefinitions.cs` / `CombatModifiers.cs` / `TacticDraftEngine.cs` / `BattleSession.Tactics.cs`，零反射、C# 5 `/warnaserror+` 与 WebGL/IL2CPP 安全），内含 **28 张 5 大流派军策卡**（13 常策青玉 / 10 良策鎏金 / 5 奇谋朱砂，覆盖军令永动、阵营合击、割草清屏、单点斩将、滚雪球铁壁，智能阵容防死卡过滤与 44 将毒瘴/必报联动）、每局固定 3 次波间自动停表（`BattleState.TacticDraft`，冻结竞速时钟与防误触 0.35s 锁）、按波次精准零漏兵判定、免费重策 + IAA `IRewardProvider` 激励契约（离线默认 `DisabledRewardProvider` 隐藏广告位，测试桩 `MockRewardProvider` 全覆盖三态回调）、绘卷风三联玉简弹窗 `BattleTacticModalView`、顶栏「策 X/3」轮次胶囊与只读总览浮窗及结算战报军策摘要。正式配置 `database-roguelite.json`、版本 `roguelite-a-20261214-v1`（旧版 `database-expansion.json` / `database-relief.json` 零修改、成绩自动隔离）。入口 `Roguelite` / `WindowsRoguelite` / `AndroidRoguelite`；专项 `tools/build_roguelite_content.py --verify-only`、`tools/test_roguelite_content.py`、`Run-RogueliteDomainTests.ps1 -Simulate`（12/12，五关 × 5 阵容共 25 局全胜）、既有 `Run-Tests.ps1`（140/140）、`Run-ReliefDomainTests.ps1`（15/15）与 `Run-ExpansionDomainTests.ps1`（20/20）、Unity 1920/2400 自动化验收截图（`docs/ui/runtime-roguelite-20261214/`）、Windows 独立打包及 Codex 跨模型双批审查（全部 P1/P2/关键 P3 修复复验）均通过；Android APK（需英文路径副本）与真机实测待后续合并验收。

## 2026-12-14 · AudioRemaster 音频重塑

- 当前最新 44 将 + 音频重塑版：`UnityGame/Builds/AudioRemaster-20261214/Windows`（不覆盖 `Expansion-20261214` 与 `Relief-20261202`）。升级原生混音器为 **12 声部 / 5 组（新增独立 `Voice` 语音声道）** 与设置页独立「武将语音」开关（`AudioPreferences` 增量 `migration=2` 持久化迁移）；新增 **15 条三国多角色中文战吼短语音**（5 军师下令 + 10 招牌名将，播放时自动瞬态侧链压低 BGM）与 **98 个 12 武器族多层 Foley 拟音**（含 4 档古铜钱五声上行音阶 `reward.gold`、12 招牌武将大招音、备战静谧曲 `music.prep`，共 74 Cue）；`AudioAssetImporter.cs` 全量升级为 Vorbis 压缩以控制移动端/小游戏包体。配套 `tools/build_audio_remaster.py` 与 `tools/audio_remaster_raw/bgm/SUNO_PROMPTS.md`（支持随时投喂 Suno 10 首新国风交响民乐原曲自动无缝循环与 `-16 LUFS` 归一换装）。`./tools/Build-Game.ps1 -Target Audio`、`-Target WindowsAudioRemaster` 与 Codex 跨模型审查（全部 P2/P3 修复复验）均通过；真实耳机/手机听感与 Suno 定制 BGM 替换待用户实测。

## 2026-12-14 · Expansion 扩容至 44 将

- 当前最新 44 将扩容版：`UnityGame/Builds/Expansion-20261214/Windows`（不覆盖历史 `Relief-20261202` 产物）。在保留全部原有 25 将与五关解压机制的基础上，新增第一批 **19 名三国核心与硬核名将**（蜀：刘备/魏延/法正；魏：典韦/徐晃/于禁/张郃/夏侯惇；吴：孙权/孙策/甘宁/周泰/陆抗；群：高顺/陈宫/贾诩/鞠义/颜良/公孙瓒），将四阵营严格拉平为 **各 11 人（总计 44 名）** 并消除魏拦截/吴谋略空白。领域层新增 `HeroGrowthExpanded.cs`、`ExpandedSkills.cs`（5 通用战场原语：毒瘴、陷阵盾墙/严阵、冷却光环、必报集火印、独立强/弱破甲，全部 19 技能三阶质变）；表现层新增 `BattleEffectsExpanded.cs`、3 套 Google Flow 2K 高燃国风透明特效（`vfx_poison_mist` / `vfx_shield_wall` / `vfx_shockwave_gold`）与 19 将 2K 去背立绘/头像，并预埋 `GameAudio.cs` 6 组新武器音频族路由与主菜单动态「四十四名将」徽章。正式配置 `database-expansion.json`、版本 `expansion-44-20261214-v1`（旧版 `database-relief.json` 零修改、成绩自动隔离）。入口 `Expansion` / `WindowsExpansion` / `AndroidExpansion`；专项 `tools/build_expansion_content.py --verify-only`、`tools/test_expansion_content.py`、`tools/process_expansion_portraits.py --check-assets`、`Run-ExpansionDomainTests.ps1 -Simulate`（21/21，四大纯阵营国家队 20 局五关全胜）、既有 `Run-Tests.ps1`（140/140）与 `Run-ReliefDomainTests.ps1`（15/15）、Unity 44 将自动化截图验收（`docs/ui/runtime-expansion-20261214/`）、Windows 独立打包及 Codex 跨模型审查（全部 P1/P2 修复复验）均通过；Android APK（需英文路径副本）与真机实测待后续一并验收。

## 2026-12-02 · Relief 解压全关版

- 当前最新解压全关版：`UnityGame/Builds/Relief-20261202`（含 Windows 与 Android APK，V2 验签通过）。已落地五关 3366–5097 蜿蜒长路、每关 **28 个** `vantage/lone/flank` 精选玉石阵台（含赤壁江心 4 连木筏）、备战期 `FreePrepDeployment` 免费全员出阵 + 一键智能布阵 + 备战互换/撤回 + 场上点击就地操作气泡（升阶/撤回/详情）与脚底金翠呼吸高亮环、取消冗余收起/展开将册按钮改为开战常驻底部单行 10 将快捷指挥条（含可升阶绿标，释放 ~83% 战场占屏）、五关专属“军师下令”计策、阵营合击、方案 A 难度重平衡（1× 满城防高潮解压、2× 战术挑战、3× 高压防翻车）、全量 **25 名无木底座动感厚涂名将**（`Game/CharactersRelief/`）与 **6 套高燃国风透明发光攻击特效**（`Game/EffectsRelief/`，根治备战时钟偏差导致出手特效被吞问题）、后三关（官渡/赤壁/终局）2K 厚涂古风绘卷重塑与黄巾齐平。正式资源 `database-relief.json`、版本 `relief-20261207-v1`（旧版 `relief-20261203-v1` / `relief-20261202-v1` 及历史成绩/旧包隔离保留）。入口 `Relief`/`WindowsRelief`/`AndroidRelief`，专项 `Run-ReliefDomainTests.ps1`（14/14）、`Run-ReliefMetrics.ps1`（五关 15 局全账本通过、1× 全胜零漏兵空窗 ≤5.8%、2× 五关险胜有压迫、3× 高压分流）、全量 C# 与 Python 回归、Unity 五关 UI 自动化与截图目录 `docs/ui/runtime-relief-20261202/` 及 Codex 跨模型审查均通过；Android 真机帧率/热区/切后台与跨进程存档待实机最终验收。

## 2026-11-26 · MapTopology 地图改造

- 当前地图改造版：`UnityGame/Builds/MapTopology-20261126/Windows`。五关大小弯与入口/营寨方向多样化，区域自由布阵＋网格吸附，选将时显示部署辅助。正式资源`database-topology.json`、`MapsTopology`；版本`map-grid-20261126-v1-army`，旧成绩隔离。入口`MapTopology`/`WindowsMapTopology`，专项`Run-MapDeploymentTests.ps1`/`Run-MapStrategyTests.ps1`。2614部署断言、30局策略、664项UI断言与78图通过；五关两套常速阵容全Boss无漏兵，高倍样本有失败。真人、Android/真机及听感待验。见`docs/engineering/map-topology-implementation-20261126.md`。不要调用旧入口覆盖历史产物。

## 2026-11-19 · Sensation 战斗体验样板

- 当前战斗体验样板：UnityGame/Builds/Sensation-20261119。倍率三档直选、三将主表现、默认关闭的有界诊断、黄巾30槽及第4波16人（0.55间隔）。黄巾规则sensation-hj-mn-v1-army；普通最快/最近与竞速均隔离，其他关保留旧版本。验收见docs/engineering/combat-sensation-acceptance-20261119.md；真人乐趣/听感/真机待验。独立入口Sensation/WindowsSensation/AndroidSensation；不要调用旧入口覆盖历史输出。专项Run-CombatDiagnosticsTests.ps1、Run-SensationExperiments.ps1、Run-SensationFormation.ps1。

## 2026-11-19 · Race 独立竞速版

- 最新独立竞速版：UnityGame/Builds/Race-20261119，含Windows与Android。落地P1/P2全Boss击退主竞速、固定步终点计时、首次倍率说明与后台保护、竞速差值结算、UI精修、名单调整及轻量真实复盘。战斗规则faction-army-v1、资格all-boss-v1；旧普通纪录与FactionArmy／CombatExperience／JadeApp包保留。验收见docs/engineering/race-implementation-acceptance-20261119.md。
- 当前竞速专项：`./UnityGame/Tests/Run-RaceTests.ps1`；策略：`./UnityGame/Tests/Run-RaceSimulation.ps1 -Output .planning/race-implementation-20261119/race-simulation-results.json`；Unity：`./tools/Build-Game.ps1 -Target Race`；独立Windows：`-Target WindowsRace`；独立APK：`-Target AndroidRace -ProjectDirectory <新的ASCII工程副本>`。15组领域、20组存档、旧118断言、80局策略（69合格，5/5动态更快复跑一致）、UI177断言78图及两平台构建／APK验签通过。474工程输入构建前后一致，509旧产物保持；真实PlayerPrefs跨进程、真机、听感及真人乐趣待验。

## 早期 25 将规则、通用构建入口与专项验收

- 规则：25名角色，战前最多选择10名；本关全部Boss排除于己方；每名武将每局最多招募一次；大量阵位。
- Unity验证：`./tools/Build-Game.ps1 -Target Verify`；Android构建：`./tools/Build-Game.ps1 -Target Android`；Windows试玩构建：`./tools/Build-Game.ps1 -Target Windows`。编辑器需已安装并激活许可，详见UnityGame/README.md。
- 战斗体验专项：`./UnityGame/Tests/Run-FeedbackTests.ps1`；新图验收：`./tools/Build-Game.ps1 -Target Experience`；独立Windows：`./tools/Build-Game.ps1 -Target WindowsExperience`。不要运行App/WindowsJade覆盖历史证据。当前139项规则、6项反馈、五关模拟、301张新图及Windows构建通过；人工解压感、实际听感与手机性能待试玩验证。
- 军势规则回归：`./UnityGame/Tests/Run-FactionTests.ps1`，22组与40局通过。旧军势UI／构建入口FactionArmy／WindowsFactionArmy／AndroidFactionArmy会写入历史输出，本轮不调用覆盖；旧346图及包保留。先前桌面可见验收到战役情报，用户按Escape停止后未继续自动操作；本轮不使用Computer Use操控用户桌面。

## 2026-12-17 · G09《归津志》黄巾独立样板

- Windows 包位于 `UnityGame/Builds/StoryV1/20261217-144443/preview/Windows/YanyiSandpan.exe`。开放序章和黄巾，保留旧包。使用 `./tools/Build-Game.ps1 -Target WindowsStoryV1` 创建新批次。
- 战报短句独立排版，旧事注明敌将，临时回信翻页沿用可信进度。Unity 连续再战及实包无界面阅读检查通过。已构建，人工试玩待验。未做 Android、真机与整卷交付。竞速旧用例仍有一项参数不匹配。
- 见[本轮进度和验证记录](../../.planning/story-v1/progress.md)、[检查日志节选](../../.planning/story-v1/evidence/g09/)和[编辑器截图](../ui/runtime-story-v1/20261217-10/)。
