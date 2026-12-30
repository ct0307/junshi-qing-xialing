# 军师请下令版本记录

本页按构建目录日期整理自根目录 [AGENTS.md](../../AGENTS.md)。以下保留当时的原文，“当前”“最新”“本轮”和验收结论仅指对应版本。路径均相对仓库根目录，旧命令可能覆盖已有产物。

## 2026-12-23 · V1.0.0 RC8 演示整合版（当前基线）

- 整合五关战役（44 将、28 张军策）、归津志整卷与无尽演武 V2（规则 8 修订 10，`v2.0-rc8`，含背水一战、短按集火、军议界面优化与旧局兼容）。提交 `84bdbdc`，详阅 [RC8 验收](endless-v2-rc8-release.md)。
- 2026-12-25 工作区瘦身清理了历史构建包与过程缓存，RC8 基线包已外置归档至 `F:\Development\JunshiBuilds\Baseline-RC8\`（`Android\YanyiSandpan.apk` 与 Windows 目录中 5/5 现有核心文件 SHA-256 匹配；原 `YanyiSandpan-1.0.0-RC8-Windows-x64.zip` 清理前已不在源目录，原 `Windows\YanyiSandpan.exe` 启动壳已由同哈希构建补全）；后续开发统一使用 `WindowsLatest` / `AndroidLatest` 滚动输出至 `F:\Development\JunshiBuilds\Latest\`。

## 2026-12-22 · 无尽演武 V2 RC7 Windows 试玩

- 新局规则 8 rev9，新增主将培养、15 将深修、14 敌将反制、三次军议、名条集火及六类军情。旧局按原修订续守。
- 独立 Windows x64 试玩通过冒烟。固定主将过 30 波为 53/60 与 47/60，旧集中策略的早败率和陆逊首发仍需后续试玩验证。 [试玩包](../../UnityGame/Builds/EndlessV2/20261222-183613/Windows/YanyiSandpan.exe) · [RC7 验收](endless-v2-rc7-playtest.md)

## 2026-12-21 · V1.0.0 RC3 商业 UI V3 + V4.6 新国漫立绘双端封箱版

- 最新双端独立交付目录：`UnityGame/Builds/ReleaseV1RC3/20261221-183951/`（保留历史 `ReleaseV1RC3/20261220-193221/`、`20261220-190353/` 与 `ReleaseV1RC2/20261220-174531/`）：
  - Windows x64：`UnityGame/Builds/ReleaseV1RC3/20261221-183951/Windows/YanyiSandpan.exe`（整包 `805.61 MB`，主程序 SHA256 `6BCFBEECE56920791F00A04BECD2F6B58C7FD984E4CBC4FC4293A8053A8DA698`）；
  - Android ARM64 IL2CPP APK：`UnityGame/Builds/ReleaseV1RC3/20261221-183951/Android/YanyiSandpan.apk`（`269.63 MB` / `282,722,550` 字节，`versionCode=10002`，本机调试证书，SHA256 `639847B017070B92933F6F59C84E5290CF336758B973C595EDA6A0D2B6F53E66`）。
- 视觉与资产升格：
  - 完成商业 UI V3 封箱（无尽弹窗卷轴/细金框/阵营分层、高清半身战绩头像、已选军策缩略图、敌将情报右侧卡片、战报排版与暮雨失败石台底景、双模式战斗 HUD 器物九宫格皮肤、归津志/军策宣纸水墨水印及 `GameAssetImporter.cs` 精确九宫格 border 对齐）；
  - 落地 **V4.6 精致新国漫双轨制立绘体系**（`tools/build_hero_showcase_v4.py`）：全部 27 位核心及老画风将升级为统一深松墨暗底新国漫七分身立绘（`Game/HeroShowcase/`）与黄金居中高清半身头像（`Game/PortraitsShowcase/`），彻底消灭 44 将图鉴简笔画断层与陆逊白底问题；同时将落差最大的 4 位高人气将（貂蝉、吕布、曹操、陆逊）战场棋子升格为 4.5 头身精修国漫全身战姿（`CharactersRelief/`，旧图已备份至 `tools/battle_chibi_v4_backup/`），无尽战斗底栏 5 席同步换用描金暗槽高清半身头像。
- 自动化校验：`build_hero_showcase_v4.py --verify-only`（27/27 严格模式）、`build_commercial_ui_v3.py --verify-only`、`build_commercial_ui_v2.py --verify-only`、`build_meta_content.py --verify-only`、`check_story_content.py`、以及 Unity 5 套全量回归（`Meta` / `Roguelite` / `EndlessV1` / `StoryV1` / `AudioRegressions`）全部 Exit 0；关键实机截图全部目视复核通过。未验项：Windows 实窗动态游玩手感、外放/耳机真实听感及 Android 真机安装实测。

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

## 2026-12-17 · 归津志首卷 Windows 独立交付（G13）

- 隔离工程以 a1cb04c 加世界观改动构建；Unity 6000.3.28f1 的 N4 退出 0。整卷包位于 UnityGame/Builds/StoryV1/20261217-153046/full/Windows/，比对 147 文件 SHA256 一致。见[验收记录](story-v1-acceptance-20261217-153046.md)。
- 实包人工进书、补最后一关及重启回看仍待验。隔离结果不等于与并行无尽演武的主工作区集成结果。

## 2026-12-17 · 归津志首卷 Android 独立验证（G14）

- Unity N5 与 apksigner 验证退出 0。包位于 UnityGame/Builds/StoryV1/20261217-224452/full/Android/YanyiSandpan.apk，含 G13 首卷，不含后续收藏扩展。未做真机验收。见[验收记录](story-v1-acceptance-20261217-224452.md)。

## 2026-12-17 · 无尽演武 V1.0 RC1（Windows 试玩）

- 基于现有十五将与六张 Flow 图集，补郭嘉和孙策第二觉醒、单席/全队集火及冷启之后的断点延续。保留战役、归津志、B3 旧档、历史三将输出。
- 3635 项专项检查、60 局长局模拟、Unity 完整流程、独立实包启动均有记录；17 张实际渲染图位于 docs/ui/runtime-endless-v1-rc1/20261217-225709467/。
- 新包：UnityGame/Builds/EndlessV1RC1/20261217-225812/Windows/YanyiSandpan.exe；ZIP 同目录。详见[验收记录](endless-v1-rc1-acceptance-20261217-225812.md)。真人手感与 Android RC1 未验。

## 2026-12-18 · 归津志 G18 全量文案

- 七批已启用，名将逸闻和归津夜话各 44 篇，双人故事 4 组，军策题记 28 条。Unity 编辑器逐人翻页、单批停用和总览检查通过。
- Windows 整卷包为 StoryV1/20261217-230631，Android 验证包为 StoryV1/20261217-230736。实包资源比对和 APK 签名检查通过，人工试玩与真机待验。见[验收记录](story-v1-acceptance-20261217-230121.md)。

## 2026-12-19 · 无尽演武 V1.1（Windows 试玩）

- 规则 5 新局自动迎敌、五席三选一、研习收益预览、六阶换装与专属攻击特效。修正旧重抽按钮重复扣费。规则 1～4 同运行环境续守通过。
- Windows 目录为 `UnityGame/Builds/EndlessV1RC1/20261219-232010/Windows/`，完整 ZIP 和清单在其上级。隔离实包已验 2×、乙路觉醒和再次进入，147 文件校验一致。
- 典韦后排接敌、跨运行时长局回放、F1 性能与 D3D12 缓存仍有限制。真人体验、Android 待验。详见[验收报告](endless-v1-1-acceptance-20261219-232010.md)。

## 2026-12-20 · 无尽演武 V1.2（Windows 试玩）

- 新局采用规则 6，移除新旧局的临阵调度操作，保留历史指令重放。每将八阶、四阶觉醒、九选八，全队每八次研习进一档。调整开局速率、关羽续刀、张飞蓄怒和聚怪位移。保留研习卡原框与整卡点击，更新双字印、战场和战报。
- [独立批次 20261220-093203](../../UnityGame/Builds/EndlessV1RC1/20261220-093203/)含 Windows 目录、ZIP 和清单。实包自检退出 0，147 个文件校验一致。六局平均第 57.17 波城破，对照为 57.50 波，其中一局未满阶。
- [验收报告](endless-v1-2-acceptance-20261220-093203.md)与[界面对照、逐帧图和录音](../../.planning/v12-20261220-003248/review/index.html)。高密度牵引仍有显示滞后，退出时有 D3D12 缓存写入报错。真人手感、听辨、触控和 Android 待验。

## 2026-12-20 · 无尽演武 V1.2 水墨渐变版（Windows 试玩）

- [Windows ZIP](../../UnityGame/Builds/EndlessV1RC1/20261220-094606/Endless-V1.2-Windows-20261220-094606.zip) 和 [直接启动](../../UnityGame/Builds/EndlessV1RC1/20261220-094606/Windows/YanyiSandpan.exe)。战场与结算恢复半透明渐变，见[效果对比](../../delivery/V1.2-水墨渐变-20261220-0943/效果对比.html)。
- 相比 093203，展示程序集更新，领域程序集和三种尺寸研习截图一致。EndlessV1、WindowsEndlessRC1、隔离实包自检均退出 0，147 个文件通过校验。[日志](../../.planning/v12-ink-20261220-0943/closeout/)。退出时仍有 D3D12 缓存写入报错，真人和 Android 待验。

## 2026-12-20 · 无尽演武 V1.2 战斗反馈版（Windows 试玩）

- [直接启动](../../UnityGame/Builds/EndlessV1RC1/20261220-103658/Windows/YanyiSandpan.exe) · [完整 ZIP](../../UnityGame/Builds/EndlessV1RC1/20261220-103658/Endless-V1.2-Impact-Windows-20261220-103658.zip) · [6 秒无声预览](../../.planning/endless-inspect-20261220-1002/final/Endless-preview.mp4)。预览是 Unity 编辑器按 30 帧每秒连续取帧，使用固定满阶阵容和高生命张角，便于观察集火、掉血与长按。
- 首领名、蓄势、血槽和数值共用脚下锚点。[旧版第 6 波](../../.planning/v12-ink-20261220-0943/preview/ui/max-rank-1920x1080.png)上沿偏移 132，见[本次同场景](../../.planning/endless-inspect-20261220-1002/final/ui/max-rank-1920x1080.png)。命中飘字读取实际扣血，同将同敌在 0.32 秒内合计，每席至多一条，群攻优先首领，拥挤时省略部分数字。战报统计全部伤害。暂停页可开关数字。
- [第 35 波长按](../../.planning/endless-inspect-20261220-1002/final/ui/wave35.png)和[满阶技能](../../.planning/endless-inspect-20261220-1002/final/ui/inspect-1920x1080.png)。自动守城时按住武将或将印约 0.38 秒，松手或滑出关闭，保留原倍速。轻点将印仍进详情，旧手动规则保留集火。[战绩](../../.planning/endless-inspect-20261220-1002/final/ui/report-1920x1080.png)突出单局伤害最高者。
- [验收日志](../../.planning/endless-inspect-20261220-1002/final/)覆盖 Verify、EndlessV1、WindowsEndlessRC1，三项退出 0。三种尺寸验收，固定种子 680 自然局第 53 波结束，击破 4,752。无尽断言 120,429，反馈 7，常规 140，加模拟 141，内容检查通过。[清单](../../UnityGame/Builds/EndlessV1RC1/20261220-103658/manifest.json)内 147 个文件与 ZIP 解压数据逐项比对通过。Windows 实包自检等待系统安全提示确认，Android 和真人触控待验。

## 2026-12-20 · 《军师请下令》V1.0.0 RC1 双端整合

- [本机直接启动](../../UnityGame/Builds/ReleaseV1RC1/20261220-104718/Windows/YanyiSandpan.exe) · [Windows x64 完整 ZIP](../../UnityGame/Builds/ReleaseV1RC1/20261220-104718/Junshi-V1.0.0-RC1-Windows-x64.zip) · [Android ARM64 APK](../../UnityGame/Builds/ReleaseV1RC1/20261220-104718/Android/Junshi-V1.0.0-RC1-Android-arm64.apk) · [校验和](../../UnityGame/Builds/ReleaseV1RC1/20261220-104718/SHA256SUMS.txt) · [文件清单](../../UnityGame/Builds/ReleaseV1RC1/20261220-104718/manifest.json)。
- 普通帅帐包含五关战役、44 将、28 军策、名将录、20 项军功、12 节点军略、五章归津志和无尽演武 V1.2 战斗反馈版。保留黄巾旧档。两端均启用 `YANYI_STORY_V1`，未启用独立三将入口 `YANYI_TRIO`。
- 通过 `tools/Build-Game.ps1` 的 `WindowsReleaseRC1` 和 `AndroidReleaseRC1` 构建。两份独立英文路径工程副本的 Assets、Packages、ProjectSettings 共 1,408 个文件，构建前各文件 SHA256 相同。两端包内主配置、人物传记、归津志与收藏文本逐字节一致。工程版本 1.0.0，RC1 标记见交付文件名和清单。
- Windows 采用 Mono、Direct3D 11，ZIP 内 147 个文件解压后逐项校验一致。使用 `-batchmode -checkReleaseRC1` 验证整合入口时使用内存存档，普通启动使用本机存档。实包启动待 Windows 安全确认，尚未核实退出时的缓存行为。
- Android 首轮并行编译耗尽内存，单独构建并将本次进程的 `BEE_BUILD_THREADS` 设为 6 后通过。APK 使用 IL2CPP、ARM64、最低 API 26、目标 API 36，包名 `com.course.yanyisandpan`，版本码 10000。v2 验签、16 KB 页对齐检查及 1,052 项 ZIP 完整性通过。Android Debug 证书与 StoryV1 20261217-230736 相同，仅供本地测试。尚未实测覆盖安装、离线冷启、触控、性能、后台恢复及长局续守。
- [本批次验收资料](../../.planning/rc1-20261220-104718/)含 Unity Verify、StoryV1、EndlessV1、双端构建日志和三尺寸图。常规测试 140 项、含模拟 141 项，五关均胜。无尽 120,429 项断言、旧规则 1～5 续守、剧情、养成、旧演武、军策、竞速和反馈回归通过。种子 680 自动守城第 53 波结束，击破 4,752。高密度牵引时仍有显示滞后，帅帐首句提示在部分布局中会把逗号排到行首。见[帅帐](../../.planning/rc1-20261220-104718/story-ui/full/g12-matrix/1920x1080-hub.png)和[无尽战场](../../.planning/rc1-20261220-104718/ui/max-rank-1920x1080.png)。

## 2026-12-20 · 《军师请下令》V1.0.0 RC2

- [本机直接启动](../../UnityGame/Builds/ReleaseV1RC2/20261220-174531/Windows/YanyiSandpan.exe) · [Windows x64 ZIP](../../UnityGame/Builds/ReleaseV1RC2/20261220-174531/Junshi-V1.0.0-RC2-Windows-x64.zip) · [Android ARM64 APK](../../UnityGame/Builds/ReleaseV1RC2/20261220-174531/Android/Junshi-V1.0.0-RC2-Android-arm64.apk) · [SHA256](../../UnityGame/Builds/ReleaseV1RC2/20261220-174531/SHA256SUMS.txt) · [清单](../../UnityGame/Builds/ReleaseV1RC2/20261220-174531/manifest.json)。
- 无尽演武在最新断点回放失败时尝试同局、同规则的上一槽。两槽均无法回放时保留数据并提示。结算后双槽写入终局标记，并核对最近结算记录。[原问题](../../.planning/rc1-20261220-104718/playtest-1059/batch/test-173225.log)与[同种子复验](../../.planning/rc2-20261220-174531/test-175518.log)均在内存中模拟故障。第 18 波城破后破坏最新槽，RC2 保留终局和一次战绩，无法再从第 17 波续守。规则 1～5 续守通过。
- 战役暂停时[调整阵容](../../.planning/rc2-20261220-174531/screens/confirm.png)、重新推演和返回关卡要二次确认。取消或按返回键仍暂停。普通通关纪录和战报改用相同的模拟时钟，旧记录保留。[第十波结算](../../.planning/rc2-20261220-174531/screens/result.png)两处均为 03:07.533。
- 自动布阵时按两步引导，手动布阵保留三步。全员上阵后[升阶框](../../.planning/rc2-20261220-174531/screens/battle.png)使用底栏，军饷不足或满阶时使用金色文字。调整[帅帐首句](../../.planning/rc2-20261220-174531/screens/hub.png)字号，避免逗号落在第二行开头。附加检查中，旧截图助手将 1120×630 实际尺寸直接与逻辑尺寸比较，缩放断言失败。另按像素复核落脚坐标通过，帅帐截图为 1920×1080。
- 构建入口为 `WindowsReleaseRC2` 和 `AndroidReleaseRC2`。双端构建前 1,408 个文件逐项相同，原工程交付前复核一致。两份临时副本在构建后各有 638 个输入文件缺失，剩余 749 份 Assets 和 Packages 文件与输入一致。对照 RC1，APK 全部 1,052 个条目名称一致，640 份数据逐字节一致，Windows 仅启动配置及两个游戏程序集变化。Windows ZIP 解压后 147 项逐一核对。[Windows 实包](../../.planning/rc2-20261220-174531/smoke.log)沿用 `-batchmode -checkReleaseRC1` 内存自检入口，退出 0。Android 版本码 10001，包名与 RC1 相同，调试证书一致，v2 验签、CRC 与 zipalign 检查通过。
- [自动化验收](../../.planning/rc2-20261220-174531/)覆盖 Verify、StoryV1、EndlessV1、五关模拟和无尽 120,429 项断言。本批未操作玩家窗口和存档。Android 覆盖安装、真机触控、后台续守与帧率待验。高密度牵引显示滞后仍需跟进。

## 2026-12-20 · 《军师请下令》V1.0.0 RC3

- [本机直接启动](../../UnityGame/Builds/ReleaseV1RC3/20261220-190353/Windows/YanyiSandpan.exe) · [Windows x64 ZIP](../../UnityGame/Builds/ReleaseV1RC3/20261220-190353/Junshi-V1.0.0-RC3-Windows-x64.zip) · [Android ARM64 APK](../../UnityGame/Builds/ReleaseV1RC3/20261220-190353/Android/Junshi-V1.0.0-RC3-Android-arm64.apk) · [SHA256](../../UnityGame/Builds/ReleaseV1RC3/20261220-190353/SHA256SUMS.txt) · [清单](../../UnityGame/Builds/ReleaseV1RC3/20261220-190353/manifest.json)。
- 依据 RC2 深度试玩缺陷报告与修复方案，按 Batch A→D 一次性修复全部 29 项缺陷（含 10 项 P1、14 项 P2、5 项 P3）：无尽演武暂停重开重叠/清档承诺/双槽坏槽优先覆盖/`mode==9` 失焦冻结/觉醒音效与城破失败曲/顶栏返回二次确认/`StageBleed` 与 `huangjin_wide` 全面屏无缝铺展；规则 6 门控下马超「飞蹄」提速、孙尚香「预热」+18%、典韦 175px 索敌、孙策乙觉醒普通波回退与落点、主将 7 阶招 2 号将补满 3 张且可重抽、郭嘉「封路」文案与张飞「催阵」7 点返怒保真；战役议策/浮窗暂停音乐修复、声音设置关闭恢复倍率按钮、备战重选保留名单、`dt <= 0.1f` 钳制、结算「全领」实时刷新余额与音效、新手引导时机与瞄准返回键取消、射程预览同步加成、快捷将牌对齐与气泡间距、军策总览暂停与拖拽守卫、蓄力失目标清零 `ChargeUntil`、终局清 `-1` 飘字；外循环军功簿达成进度、净阵研习文案、名将录射程与吕蒙冷却、归津志零改动字符串避头点排版与长回信滚动指示、帅帐返回封面。
- 新增独立构建入口 `WindowsReleaseRC3` 与 `AndroidReleaseRC3`，输出至 `UnityGame/Builds/ReleaseV1RC3/20261220-190353/`（未覆盖 `ReleaseV1RC2` 与任何历史包）。Windows x64 使用 Mono、Direct3D 11，ZIP 共 147 项、246,022,952 字节、CRC 正常，SHA256 `cd4a5f5b234719a7fe99ad797d9e1ec226d22b58fb92d19b519d897a42111bda`；实包 `-batchmode -checkReleaseRC1`（Direct3D 11）冒烟退出 0，无报错。
- Android 使用纯英文副本 `F:\Development\YanyiReleaseRC3_20261220-190353` 构建（ARM64、IL2CPP、最低 API 26、目标 API 36、`BEE_BUILD_THREADS=6`），包名 `com.course.yanyisandpan`，**`versionCode` 递增至 `10002`**，`versionName` `1.0.0`，APK 共 1,052 项、241,411,562 字节（230.23 MB），CRC 正常，SHA256 `d80e3f88fbb0a1078e12873b4a15d70c927738e15dbad7c75b76a47743d91888`。Android Debug 证书（SHA-256 `baa132746c4e66ff0d3c5a1b62f9f44eff883e7335112bcf054f950912f741f8`）、`apksigner` v2 验签与 16 KB `zipalign` 校验均通过。
- 回归验证：内容校验通过、`Run-Tests.ps1 -Simulate` 141/141、`Run-EndlessTests.ps1` 119,726 项断言（含 6 项 `Rc3Checks`）、`MetaDomainTests` 9/9、`StoryDomainTests` 8/8、`RogueliteDomainTests` 11/11、`FeedbackTests` 7/7、`RaceTests` 16/16 + 24/24；Unity `Verify`、`EndlessV1`、`StoryV1`、`Meta`、`AudioRegressions` 全部退出 0，关键新图已目视复核。真窗口手感/听感与 Android 真机实测仍待验收。

## 2026-12-20 · 《军师请下令》V1.0.0 RC3（商业级 UI 升格版）

- [本机直接启动](../../UnityGame/Builds/ReleaseV1RC3/20261220-193221/Windows/YanyiSandpan.exe) · [Windows x64 ZIP](../../UnityGame/Builds/ReleaseV1RC3/20261220-193221/Junshi-V1.0.0-RC3-Windows-x64.zip) · [Android ARM64 APK](../../UnityGame/Builds/ReleaseV1RC3/20261220-193221/Android/Junshi-V1.0.0-RC3-Android-arm64.apk) · [SHA256](../../UnityGame/Builds/ReleaseV1RC3/20261220-193221/SHA256SUMS.txt) · [清单](../../UnityGame/Builds/ReleaseV1RC3/20261220-193221/manifest.json)（保留初版 RC3 `20261220-190353` 与 RC2 `20261220-174531`）。
- 在 29 项缺陷修复基线上，零新增外部美术/依赖完成商业级 UI 升格（Phase 1→3）与 2 处边距收口精修：`BattleTypography` 三层排版分级、`AppTheme.Button` 全站漆金九宫格皮肤、`GameFlow` 雕花宣纸弹窗、无尽暂停深墨战况底板与行内缩（`x=80, w=1488`）、战役结算页龙纹印章/阵容头像排/对称内缩（`main`/`details` `x=72, w=1096`、底栏 4 按钮 `256px`）、顶栏微胶囊分组、帅帐「旧档」降噪与「归津志」纹章、军策/研习数值高亮与角标、三档飘字、EditMode 安全动效（`UiStaggerReveal` / `UiStampSlam` / `UiNumberRoll`）及归津志宣纸肌理与左侧高亮竖标。
- Windows x64 ZIP 共 147 项、`246,026,563` 字节、CRC 正常，SHA256 `3e763edf3ecfcb0172d0c53b81b8eeca5636b7ab8fd6b946127d2e79cffeac9b`；Direct3D 11 `-batchmode -checkReleaseRC1` 冒烟退出 0，无报错。
- Android ARM64 APK（`com.course.yanyisandpan`、`versionCode=10002`、`versionName=1.0.0`、最低 API 26、目标 API 36）共 1,052 项、`241,422,754` 字节，CRC 正常，SHA256 `d64e37a8ebe2bdd296c92f68a68c5cf4fb7a08bcee44169519ce915d2c481f14`；`apksigner` v2 验签与 16 KB `zipalign` 通过（证书 SHA-256 `baa132746c4e66ff0d3c5a1b62f9f44eff883e7335112bcf054f950912f741f8`）。
- 验证：纯 C# 领域回归（`Run-Tests.ps1 -Simulate` 141/141、`EndlessTests` 119,726、`MetaDomainTests` 9/9、`StoryDomainTests` 8/8）与 Unity 6 套（`Verify`、`Meta`、`Roguelite`、`EndlessV1`、`StoryV1`、`AudioRegressions`）全部通过，关键截图已目视复核。真窗口交互/听感与 Android 真机实测待验收。
