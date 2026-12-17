# 军师请下令

三国名将 · 布阵守城｜军师一声令，名将守山河。

- Android 横屏离线塔防，Unity 6.3 LTS 6000.3.28f1、C#、uGUI。工程在 `UnityGame/`，内容工具在 `tools/`。
- 沟通、注释和文档用简体中文，标识符用英文。历史稿保留旧名“演义沙盘”，沿用现有包名、命名空间和构建路径。

## 当前项目（2026-12-17）

- `UnityGame/Assets/Resources/Game/database-meta.json` 含 44 将、5 关、28 张军策。封面与帅帐分离，保留 V3 配乐、军功、军略、名将录和版本化双键存档。
- 战役备战最多选 10 将，排除本关全部 Boss，每将每局最多招募一次，每关 28 个阵位。无尽演武另见 [B3 黄巾无尽](docs/engineering/mobile-b3-20261217.md)。
- 现有试玩包分平台记录，均在 `UnityGame/Builds/` 下。Windows 名将录生涯版为 `RosterCareer-20261217/Windows/YanyiSandpan.exe`，Android 黄巾无尽版为 `MobileB3-20261217/Android/YanyiSandpan.apk`。
- 三将演武的 `Trio` 验证和 `WindowsTrio` 构建入口当前指向 B6，Windows 试玩包在 `UnityGame/Builds/TrioB6-20261217/`（保留 B5 于 `TrioB5-20261217/`）。旧版命令、产物及验收按需查阅[版本记录](docs/engineering/version-history.md)。后续版本详情写入该文档，此处只更新现状。

## 开发与验证

- `UnityGame/Assets/Scripts/Domain/` 保持纯 C#，与 Unity 展示分离，兼容 C# 5、WebGL 和 IL2CPP。配置字段以 `Definitions.cs` 为准，参见[运行时契约](docs/engineering/runtime-contract.md)。保留旧配置、成绩和存档兼容性。
- 设计与验收以 `docs/ui/` 为准。已认可的 v3 视觉稿不重写，v4 为首批精修素材。运行时使用真实文字、按钮和阵位状态。
- 在仓库根目录运行 `./UnityGame/Tests/Run-Tests.ps1`，全关模拟加 `-Simulate`。使用系统 .NET Framework 编译器，无需 NuGet。按改动运行同目录对应专项测试。
- 内容检查用 `python tools/build_meta_content.py --verify-only`，基础配置用 `python tools/build_game_content.py --verify-only`。使用现有 Python 和 Pillow，完整生成会改写运行时素材与配置，保留 v3/v4 源稿。
- Unity 验证用 `./tools/Build-Game.ps1 -Target Verify`。编辑器需安装并激活，路径由 `UNITY_EDITOR_PATH` 指定，Android 工具链由编辑器管理，打包使用纯英文路径工程副本。见 [Unity 说明](UnityGame/README.md)。
- Unity 编译、画面、APK 和真机验证分别取证。构建前核对输出路径，使用独立目录，禁止用旧入口覆盖历史包、截图或验收记录。

## 操作边界

- 不安装第三方 npm 包或额外框架。安装工具、删除用户文件、重置分支、强推或批量覆盖资料前须确认。
- Unity 安装位置优先 `F:/Development/Unity`。自动安装曾被审批拒绝，不得换命令或工具绕过。
- 环境变量不放密钥。禁止提交 `Library`、`Temp`、`Obj`、`Logs`、`UserSettings`、构建缓存、Unity 许可或个人账号数据。
