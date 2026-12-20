# 归津志 G18 文案接入与验收

2026-12-17 构建，2026-12-18 核对交付。Unity 6000.3.28f1。基线为 a1cb04c 加当时工作区内容，包含无尽演武 RC1 的接线。没有改动战斗数值和存档结构。

## 收录与开关

从帅帐进入名将录，选中武将后点“逸闻录”。出阵结算解锁该将逸闻，旧档沿用已有出阵记录。切换“归津夜话”后，目录隐藏出阵限制，架空短笺可以直接阅读。原有四组双人故事仍按关卡进度追加后段。军策题记在普通战役的已选军策总览展示。

[七批修订稿](../narrative/世界观开发交接/G18修订稿/)作为审稿记录保留。实际开关位于 [collections-v1.json](../../UnityGame/Assets/Resources/Game/Story/collections-v1.json) 的 Batches，七批均启用。只把目标批次的 Enabled 设为 false 就能单独关闭该批。各批文案和顺序与修订稿一致，未带入审稿状态。原试点与隔离副本比对一致。

| 批次 | 逸闻与夜话各累计 | 题记累计 |
|---|---:|---:|
| 试点 | 8 | 5 |
| G18a 蜀 | 17 | 5 |
| G18b 魏 | 26 | 5 |
| G18c 吴 | 35 | 5 |
| G18d 群 | 44 | 5 |
| G18e1 | 44 | 13 |
| G18e2 | 44 | 21 |
| G18e3 | 44 | 28 |

## 验证结果

- 内容与规则。运行 `python tools/build_meta_content.py --verify-only`、`python tools/check_story_content.py --self-test`。七个独立开关、七个重复 ID 负例和原有 34 个反例通过。标题与正文使用的两套字体均覆盖所查字符。核心、Meta 全关模拟、竞速、军略、演武、三将、无尽、剧情八组脚本均退出 0。
- Unity 编辑器。两轮 `UiStoryChecks.Run` 均退出 0。第一轮发现夜话页仍显示逸闻出阵状态，调整目录并补测空档切换。第二轮验证了按序接入七批、单批停用及坏条目隔离、0/1/44 解锁、六页选将、44 人逸闻与夜话、四组双人故事前后段、回看零写入和原有 88 次生涯关联跳转。
- 军策总览。用内存中的已选军策列表按三张一组装入真实卡牌，验证 28 张题记、叠层、原说明、预览隐藏及关闭后时间和军策不变。未逐张通过真实对局抽取。
- [第二轮共 107 张截图](../ui/runtime-story-v1/20261217-18/)。其中有[甘宁逸闻](../ui/runtime-story-v1/20261217-18/full/g18-gan_ning.png)、[太史慈夜话](../ui/runtime-story-v1/20261217-18/full/g18-night.png)、[末页旧档](../ui/runtime-story-v1/20261217-18/full/g18-last-page.png)、[军策总览](../ui/runtime-story-v1/20261217-18/full/g18-tactics-24.png)。日志位于本地 `.planning/story-v1/evidence/g18-20261217-230121/`。

## 独立包

两个英文路径副本各核对 Assets 1236 个、Packages 2 个、ProjectSettings 21 个文件，输入 SHA256 一致。通过 Build-Game.ps1 的 WindowsStoryV1 与 AndroidStoryV1 目标构建，均退出 0。两端包内的 collections-v1.json、guijin-v1.json 和 hero-biographies.json 与工作区原始字节一致。

| 平台 | 项目内位置 | 验证 |
|---|---|---|
| Windows | [20261217-230631/full/Windows](../../UnityGame/Builds/StoryV1/20261217-230631/full/Windows/) | 147 个文件，共 719955599 字节。交付文件逐个比对 SHA256 一致。 |
| Android | [20261217-230736/full/Android/YanyiSandpan.apk](../../UnityGame/Builds/StoryV1/20261217-230736/full/Android/YanyiSandpan.apk) | 230268944 字节。apksigner 36.0.0 验证 v2 签名通过，ZIP 完整性通过。 |

APK SHA256 为 `C37572B03D4D3E374CC400764E0162DF93F2E19D84AFF3FE34BAB04F5480C4FE`。

Windows 首次以 -nographics 检查时，无图形设备无法加载无尽演武着色器。改用 Direct3D 11 和 -checkEndlessRC1，内存档实包检查返回 player OK，覆盖封面、帅帐、开局、暂停、重开、返回和剧情启用。G18 逐人阅读验证在编辑器完成。Windows 人工试玩、Android 安装与真机体验、五人试读仍待验。G18f/g 新增授权图音素材和 G19 序章播放未纳入本次文案接入。
