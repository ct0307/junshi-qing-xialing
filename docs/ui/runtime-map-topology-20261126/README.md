# 五关地图与自由布阵运行时验收

运行 `./tools/Build-Game.ps1 -Target MapTopology`，输出本目录。最新结果：664项断言、78张截图通过，详见 `verification.json`。

截图后缀1280、1920、2400分别对应1280×720、1920×1080、2400×1080。

- `*-empty-*`：五关空场，核对路线与城寨方向。
- `*-placement-*`：布阵预览，核对落点、射程、技能和军势辅助。
- `*-running-*`、`*-paused-*`：五关运行与暂停。
- `*-ten-generals-*`：正常资源策略重放的五关十将画面。
- `chibi-dense-*`：赤壁密集战斗。

推荐先看 [黄巾十将](huangjin-ten-generals-1920.png)、[虎牢运行](hulao-running-1920.png)、[官渡十将](guandu-ten-generals-1280.png)、[赤壁空场](chibi-empty-1280.png) 与 [终局布阵](finale-placement-1920.png)。

自动渲染、回调和射线检查不代表真人或真机验收通过。策略限制、复验命令与交付路径见 [实施验收](../../engineering/map-topology-implementation-20261126.md)。
