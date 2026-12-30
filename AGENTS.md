# 军师请下令

三国名将 · 布阵守城｜军师一声令，名将守山河。

- Android 横屏离线塔防，Unity 6.3 LTS 6000.3.28f1、C#、uGUI。工程在 `UnityGame/`，内容工具在 `tools/`。
- 沟通、注释和文档用简体中文，标识符用英文。历史稿保留旧名“演义沙盘”，沿用现有包名、命名空间和构建路径。

## 当前项目（2026-12-25）

- `UnityGame/Assets/Resources/Game/database-meta.json` 含 44 将、5 关、28 张军策。封面与帅帐分离，保留 V3 配乐、军功、军略、名将录和版本化双键存档。
- 战役备战最多选 10 将，排除本关全部 Boss，每将每局最多招募一次，每关 28 个阵位。无尽演武以 V2 为准（见 [RC8 验收](docs/engineering/endless-v2-rc8-release.md)），旧 B3 黄巾无尽已下线清理（保留三将演武 B7 及无尽 V1/V2 共享底层与旧档兼容）。
- 当前基线为 **V1.0.0 RC8**（`84bdbdc`，规则 8 修订 10，`v2.0-rc8`）。普通帅帐可进入五关战役、无尽演武 V2、归津志整卷、名将录、军功簿和军略阵图。三将演武 B7 单独保留。
- RC8 双端基线包已外置归档于 `F:\Development\JunshiBuilds\Baseline-RC8\`（`versionCode=10006`，本机调试证书，真机待验）；期末答辩终稿位于 `F:\Development\军师请下令-期末答辩\美术增强版19页\`。历次版本记录见[版本记录](docs/engineering/version-history.md)。

## 开发与验证

- `UnityGame/Assets/Scripts/Domain/` 保持纯 C#，与 Unity 展示分离，兼容 C# 5、WebGL 和 IL2CPP。配置字段以 `Definitions.cs` 为准，参见[运行时契约](docs/engineering/runtime-contract.md)。保留旧配置、成绩和存档兼容性。
- 设计与验收以 `docs/ui/` 为准。已认可的 v3 视觉稿不重写，v4 为首批精修素材。运行时使用真实文字、按钮和阵位状态。
- 新制、重绘和验收以[归津美术基准](docs/ui/归津美术基准/执行标准.md)及其附带的六张原图为准，叙事参照[归津有人增订一](docs/narrative/归津有人-世界观增订一.md)。先看对应原图，人物必看 01，帅帐看 02，昼夜战场看 03/04，觉醒看 05，实战界面看 06。旧半写实立绘、成人长身肖像和文字提示均不能替代原图。
- 角色保持约三头身，每将独立设计脸型、体态、器物和习惯动作，同将跨场景沿用同脸。先用相近武将做黑影、灰度小头像和昼夜实景盲测，禁止同脸换装换色。新稿通过造型验收再进入正式资源和试玩包。
- 在仓库根目录运行 `./UnityGame/Tests/Run-Tests.ps1`，全关模拟加 `-Simulate`。使用系统 .NET Framework 编译器，无需 NuGet。按改动运行同目录对应专项测试。
- 内容检查用 `python tools/build_meta_content.py --verify-only`，基础配置用 `python tools/build_game_content.py --verify-only`。使用现有 Python 和 Pillow，完整生成会改写运行时素材与配置，保留 v3/v4 源稿。
- Unity 验证用 `./tools/Build-Game.ps1 -Target Verify`。编辑器需安装并激活，路径由 `UNITY_EDITOR_PATH` 指定，Android 工具链由编辑器管理。见 [Unity 说明](UnityGame/README.md)。
- **防膨胀构建与验收约定**：日常双端构建统一使用 `./tools/Build-Game.ps1 -Target WindowsLatest` 与 `-Target AndroidLatest`（可用 `-OutputRoot` 切换磁盘，默认外置滚动覆写至 `F:\Development\JunshiBuilds\Latest\`，仅保留 `Baseline-RC8` + 最新 1 份开发包）；Android 构建默认通过 `-SyncAndroidStage` 增量同步复用单一纯英文目录 `F:\Development\YanyiAndroidStage`（保留 `Library/`）。UI 验收截图统一通过 `UiCheckOutput.Prepare("<suite>")` 滚动覆写至 `.planning/latest-ui/<suite>/`，禁止向 `docs/ui/` 堆积未跟踪 PNG 或覆盖历史基线截图。
- Unity 编译、画面、APK 和真机验证分别取证。仅正式里程碑外置归档，禁止覆盖 `Baseline-RC8`。

## 操作边界

- 不安装第三方 npm 包或额外框架。安装工具、删除用户文件、重置分支、强推或批量覆盖资料前须确认。
- Unity 安装位置优先 `F:/Development/Unity`。自动安装曾被审批拒绝，不得换命令或工具绕过。
- 环境变量不放密钥。禁止提交 `Library`、`Temp`、`Obj`、`Logs`、`UserSettings`、构建缓存、Unity 许可或个人账号数据。
