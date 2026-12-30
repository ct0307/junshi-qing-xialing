# Phase 8 设计规格：多图非对称演武生态与公平战场天时异变

## 1. 目标与边界

在 Phase 6~7 完整商业化闭环（44 将全池编阵、3 大军策、三档名帅 AI、6 阶公平段位、双键存档军功反哺、LAN/6 位中继联机再战与战吼）的基础上，推进 Phase 8：

1. **全引擎 100% 数据驱动多图架构（`PvpCatalog.Maps`）**：支持大厅、方案 A、方案 B、LAN 局域网与 6 位中继跨网房无缝选择并同步多张手绘非对称演武图。
2. **第 2 张手绘演武图：《赤壁连环岸》（`pvp_chibi`，Milestone 8A）**：对标《归津美术基准》04 夜战水灯画风，构建“**中路连环艨艟最短直冲无伏点 + 北路铁索栈桥 4 伏点 + 南路芦苇水湾最长 4 伏点**”的全新几何结构，与《博望古道》（北短中基南长）形成鲜明战术对比。
3. **4 种完全对称的公平战场天时异变（`PvpMutatorKind`）**：
   - `None`（朗月清风）：标准无异变，100% 维持既有平衡基线；
   - `SoutheastWind`（东南借风）：双方军策蓄能速率 +25%（满值 ×0.80）、军策范围 +18%、敌军移速 +8%；
   - `RiverFog`（大雾弥江）：明阵暴露半径 260→195px、斥候冷却 -20%、伏兵奇袭倍率 +0.15×；
   - `ForcedMarch`（轻骑急袭）：双方初始急令 +1（4/4）、初始军饷/兵粮 +12%（方案 B 基础收益 +15%）。
4. **第 3 张手绘昼战演武图：《定军山险道》（`pvp_dingjun`，Milestone 8B）**：对标《归津美术基准》03 稻村白昼画风，构建“**南路险坡最短奇袭 + 北路悬崖松林 + 中路盘山发夹弯最长集火**”白昼山地地形，并完善战绩簿分图精通统计与天时氛围特效。
5. **跨模型复核与零破坏底线（Milestone 8C）**：对 Phase 6~8 增量代码执行 Codex 只读审查并修毕所有有效问题；严禁触碰 `database-meta.json`、五关战役、无尽 V2 RC8、三将 B7 与现有双键存档。

## 2. 协议与存档前向兼容

- `PvpCatalog.Map` 与 `PvpCatalog.MapHash` 保留《博望古道》主图兼容，新增 `PvpCatalog.Maps`（含所有演武图）与 `PvpCatalog.MapHashes`（按图独立校验）；所有地图均沿用 `route_north` / `route_mid` / `route_south` 三路规范 ID，UI 文案按 `MapId` 映射对应地理路名。
- `PvpRoomInfo`、`PvpHandshakeAckPayload`、`PvpFilteredSnapshot`、`PvpMatchResult`、`PvpRecentMatchEntry` 新增 `MapId` 与 `Mutator` 字段；缺省自动回退 `pvp_bowang` + `PvpMutatorKind.None`。
- `PvpProfileData` 新增 `PreferredMapId`、`PreferredMutator`、`MapMastery` 列表，`SchemaVersion` 保持向后兼容，`EnsureLists` 自动补全旧档缺省字段。
