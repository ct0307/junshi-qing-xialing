# 《军师请下令》UI 商业级 V3 封箱优化方案（交接执行文档）

> **文档用途**：本方案面向下一个全新对话与生图协作（Codex / Skydive + Google Flow），完整记录在 **V1.0.0 RC3 + V2 商业美术升格** 基线上，消除“高定页与素胚页割裂感”的最后一批高性价比优化项。  
> **创建日期**：2026-12-21  
> **前置基线**：已完成 RC3 29 项缺陷修复、去油腻字体精修（保留 `ChineseDisplay.otf`、已删除 `ChineseCalligraphy.ttf`）、Google Flow V2 6 张原图（25 张运行期 PNG）接入，且 5 套 Unity 自动化回归（`Meta` / `Roguelite` / `EndlessV1` / `StoryV1` / `AudioRegressions`）全部 Exit 0。

---

## 0. 硬性边界与审美红线（开工前必读）

1. **禁止触碰的边界**：
   - 不修改 `UnityGame/Assets/Scripts/Domain/` 下的任何纯 C# 领域逻辑与数值公式。
   - 不改动存档格式、版本号、旧素材源目录（`tools/ui_commercial_raw/`、`tools/ui_commercial_v2_raw/`）以及历史交付包目录（`ReleaseV1RC2/`、`ReleaseV1RC3/20261220-193221/` 等）。
2. **UI 自动化兼容性铁律**：
   - 所有既有按钮和容器的 `Rect.name` 不得改名（如 `"强化_" + id`、`"随机招募  " + d.Price`、`"重抽  20"`、`"返回战场"`、`"返回帅帐"`、`"大厅出征"`、`"无尽演武"` 等）。
   - 给 `UiButton` 叠皮肤一律遵循 `UiSkin.ApplyButtonSkin` / `UiSkin.ApplyPlaqueSkin` 约定：新增非射线拦截子物体 `"器物漆金面"`（`raycastTarget = false`），保持 `button.Background.sprite == null` 兼容旧检查。
   - 严格兼容 **C# 5** 语法（不使用 `?.`、`$""`、pattern matching、`switch` expression 等高版本语法）。
3. **审美红线（已确认用户偏好）**：
   - **坚持**：清雅克制的古典国风（松墨深青 `#071718`~`#0E2627`、暖古铜金 `#DFC48B`、朱砂赤 `#8E2820`、温润宣纸 `#F3ECDC`）、`ChineseDisplay.otf` 衬线标题、轻柔单阴影。
   - **禁止**：粗黑描边（2px+ `Outline`）、廉价页游高饱和金红强渐变、卡通毛笔字、拉伸畸变的粗木边框。

---

## 1. Part A：零生图布局重构与既有 V2 素材复用（共 6 项，建议优先落地）

以下 6 项不依赖新图，直接修改 Presentation 脚本即可立即生效，消除当前最明显的跨页面风格割裂。

### A1. [P1] 无尽演武弹窗群：统一卷轴横幅与框体风格
- **现状问题**：
  - `城破结算`（`ReportPanel`）与`觉醒`（`AwakenPanel`）已使用 V2 `banner_scroll_title` 绢帛卷轴与深青细金框，质感出色；
  - 但 `暂歇`（`PausePanel`）、`研习武技`（`UpgradePanel`）、`召集名将`（`RecruitPanel`）顶上仍是光秃白字飘在暗底上；
  - `暂歇` 表格套用了粗厚且拉伸略显笨重的 `UiSkin.OrnatePanel(..., 2.85f)`，与 `城破结算` 极简深青细金框风格打架。
- **涉及文件**：
  - [EndlessStage.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.cs)（`RecruitPanel` L395、`UpgradePanel` L430、`PausePanel` L511）
  - [EndlessStage.InkUI.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.InkUI.cs)（`InkHeading` L27、`ReportPanel` L221）
- **改造细则**：
  1. 在 `RecruitPanel()`、`UpgradePanel()`、`PausePanel()` 顶部，将裸 `Type(popup, "召 集 名 将" / "研 习 武 技" / "暂 歇", ...)` 统一替换为 `InkHeading(title, y)`（复用 `UiSkin.BannerScrollTitle`；按需微调 `y` 与字号确保与副标题不重叠）。
  2. 将 `PausePanel()` L517 的 `UiSkin.OrnatePanel(ui, popup, "暂歇战况底板", 136, 224, 1648, 536, false, 2.85f)` 改为与 `ReportPanel` 一致的深青半透明细金线框（如底色 `new Color(.04f, .12f, .12f, .92f)` + 1.5px 古铜外框 + 极简内边距），去掉粗木雕花外框。
  3. 核验 `PausePanel` 底部 5 按钮（伤害数字、继续守关、重新选将、返回帅帐、减闪）位置与权重保持不变。

### A2. [P1] 无尽战绩表与暂歇表：小人立绘换为高清半身肖像
- **现状问题**：
  - `ReportPanel`（城破结算/演武战绩）和 `PausePanel`（暂歇战况）左侧每一行通过 `Portrait(...)` 加载的是 `Game/Characters/<id>` 全身战斗小人，缩到 `60px~80px` 后五官模糊、像小贴纸。
- **涉及文件**：
  - [EndlessStage.Choices.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs)（`Look` L11、`Portrait` L22）
  - [EndlessStage.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.cs)（`PausePanel` L531）
  - [EndlessStage.InkUI.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.InkUI.cs)（`ReportPanel` L269）
- **改造细则**：
  1. 新增辅助方法 `BustPortrait(RectTransform parent, int h, float x, float y, float size)`：优先加载名将录已有的高清半身肖像 `ui.LoadSprite(UiFactory.PortraitPath(EndlessRoster.Get(h).Id))`，缺失时兜底回退到 `Look(h, route)`。
  2. 为头像增加暗青底槽 + `1.5px` 阵营/古铜细边框（使用 `RectMask2D` 或方形裁切容器防止溢出），替换 `PausePanel` L531 和 `ReportPanel` L269 的行内小人图。
  3. **保留**：大尺寸展示位（如 `HeroPanel` 440px、`ChoicePanel` 230px、觉醒外观切换）继续使用全身造型与觉醒皮肤，不受影响。

### A3. [P2] 战役「本局已选军策」弹窗：接入 V2 军策缩略图与流派微标
- **现状问题**：
  - `BattleTacticModalView` 的三选一已拥有 12 张精美的 V2 专属军策画作和 8 枚状态图标，但「本局已选军策」总览弹窗仍为纯文本行，右侧大面积空白宣纸显得像日志。
- **涉及文件**：
  - [BattleTacticModalView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/BattleTacticModalView.cs)（L453 附近总览构建方法）
- **改造细则**：
  1. 每条已选军策左侧增加 `96×54`（16:9）小画框，加载 `ResolveTacticArtPath(card.Id)`，外包 `1px` 古铜细边。
  2. 军策名与流派标签旁增加 `20×20` 对应流派图标 `UiSkin.TacticArchetypeIconPath(card.Archetype)`。
  3. 同步右移标题与效果描述 `x` 坐标约 `112px`，并把右侧题记区对齐到清晰右栏，提升整页图文密度（同时兼容多页翻页/24 项满载不重叠，覆盖 `g18-tactics-0/12/24` 截图）。

### A4. [P2] 战役「敌将情报」右侧卡片与「前往选将」主按钮升级
- **现状问题**：
  - 左侧手绘沙盘地图非常精美，但右侧 Boss 情报卡仅为 `1px` 细黄线框 + 纯深绿平面底，右下「前往选将 ›」为一条宽扁红矩形，视觉重心左重右轻。
- **涉及文件**：
  - [MenuViews.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/MenuViews.cs)（敌将情报页构建方法，L336 `前往选将` 上下文）
- **改造细则**：
  1. 右侧每张敌将卡片增加：左侧 `4px` 朱砂竖饰条、极淡暗赤顶部渐层（危险氛围）、Boss 特性说明前加 `22×22` V2 状态图标（按 `enemy.Skill` 映射：`guard -> StatusIconShield`、`charge/rage -> StatusIconArmor`、`disrupt -> StatusIconStun`、`summon -> StatusIconEdict` 等）。
  2. 敌将血量/波次胶囊改用更精致的深墨描金底条，拉大 Boss 姓名与机制提示的对比层级。
  3. 右下「前往选将 ›」按钮升级为高质感朱漆金边主按钮（接入 `UiSkin.BtnCrimson9Slice` 或 V3 战斗朱漆按钮皮肤），避免单调扁平红块。

### A5. [P2] 战役战报页右侧信息层级与留白精修
- **现状问题**：
  - `1920x1080-victory.png` 与 `1920x1080-defeat.png` 右侧：中间「首次竞速纪录 / 首次突破」黑条色块过重，下方军功收益条文字偏小挤在一行，再下方两行灰字之间空白过大。
- **涉及文件**：
  - [RaceResultView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/RaceResultView.cs)
- **改造细则**：
  1. 柔化中间纪录条底色（从纯暗黑改为低对比温润松墨 `new Color(.09f, .19f, .19f, .92f)` + 左侧 `3px` 金/赤色竖标）。
  2. 提升军功收益条高度（约 `+10px`），适当放大「本局军功 +XXX」数值字号并加暖金高亮，保证与右侧「全领 X 项」按钮垂直居中对齐。
  3. 收紧下半部规则说明与历史参考两行文字的间距，消除视觉断裂感（确保 `1920x1080` 与 `2400x1080` 都不裁切、不碰底部 4 按钮）。

### A6. [P3] 无尽「召集名将」14 张候选卡阵营色分层
- **现状问题**：
  - `RecruitPanel` 14 张候选名牌清一色深绿，缺少阵营区分，玩家扫视找人不够直观。
- **涉及文件**：
  - [EndlessStage.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.cs)（`RecruitPanel` L405~L417）
- **改造细则**：
  1. 在每张名牌左侧（`x=10, y=18, w=5, h=108`）增加阵营色竖饰条（蜀 `#2F9E6E`、魏 `#4B86C5`、吴 `#C84B31`、群 `#B8933C`），并在名称上方/左侧配小型阵营徽字块（如 `蜀/魏/吴/群` 24×24）。
  2. 名称与定位文字 `x` 微调避免与阵营徽重叠，同时保持右侧技能特效图位置不变。

---

## 2. Part B：V3 补强生图包（4 张 Google Flow 2K 原图，给 Codex / Skydive 执行）

### 存放约定与通用画风规范
- **原始大图存放目录**：`tools/ui_commercial_v3_raw/`（**绝对不要覆盖** `tools/ui_commercial_raw/` 或 `tools/ui_commercial_v2_raw/`）。
- **画风统一关键词**：`Classical Chinese ink-wash and antique bronze-lacquer strategy game UI art, restrained Song-Ming elegance, dark pine-ink jade (#0B2223), antique muted bronze-gold (#C8A96E), aged cinnabar red (#8E2820), warm xuan paper (#F3ECDC), zero text, zero Chinese characters, zero letters, zero numbers, zero watermark, clean sharp edges`.

---

### 图 1 [P1]：无尽武技 8 流派意象徽记图集（彻底解决研习三选一撞图）
- **目标文件**：`tools/ui_commercial_v3_raw/endless_skill_emblems_sheet.jpg`
- **推荐参数**：`16:9` 横图，2K（`2720×1530` 或同比例高分辨率）
- **布局要求**：严格 **4 列 × 2 行** 均分网格（每格独立暗松墨底 `#091819`，格子四周留充足深色纯底边距，不要画外框线与文字），依次对应 8 种武技意象：
  1. （行1列1）**破甲重斩**：青铜重刃劈开铁甲碎光，暖金裂纹（破甲/单点爆发）
  2. （行1列2）**连击追影**：双弧银青刀气回旋残影，流光连斩（连击/攻速/续刀）
  3. （行1列3）**范围横扫**：广袖长枪/青龙偃月横扫千军弧光（群攻/范围/穿透）
  4. （行1列4）**烈焰灼烧**：赤壁火羽与金红流火符纹（灼烧/爆破/火种）
  5. （行2列1）**寒霜迟滞**：玄冰霜花与冷月青雾气旋（减速/冰冻/控场）
  6. （行2列2）**铁壁护盾**：汉代虎纹玄铁圆盾与金钟护体气环（反击/近战/生存）
  7. （行2列3）**疾风突进**：墨风羽箭与奔雷白马虚影（位移/跳袭/射程/暴击）
  8. （行2列4）**真意觉醒**：盘龙金印与古玉灵光绽放（高阶秘技/觉醒联动/综合增幅）
- **Google Flow Prompt（直接复制）**：
  > `A clean 4 columns by 2 rows sprite sheet grid of 8 distinct classical Chinese Three Kingdoms martial skill emblems for a dark-jade ink-wash strategy game UI. Pure uniform solid deep pine-ink background (#091819) across the entire canvas, generous empty dark margin around each emblem, strictly NO grid lines, NO borders, NO frames, NO text, NO Chinese characters, NO numbers. Centered in each of the 8 grid cells, exquisite luminous brushwork and antique bronze-gold magical motif: Row 1 Col 1: heavy antique halberd blade cleaving armored plate with golden sparks; Row 1 Col 2: twin swirling jade-silver crescent slash trails; Row 1 Col 3: sweeping broad dragon-blade energy arc with ink splashes; Row 1 Col 4: crimson-gold phoenix flame crest and glowing embers; Row 2 Col 1: crystalline frost lotus and pale ice mist spiral; Row 2 Col 2: ornate bronze tiger shield with subtle amber aura ring; Row 2 Col 3: swift silver wind-arrow piercing cloud ripples; Row 2 Col 4: imperial jade dragon seal radiating refined warm golden light. High detail, crisp readable silhouettes, cohesive restrained classical Chinese aesthetic, 2K resolution.`
- **切图产物**：`UnityGame/Assets/Resources/Game/EndlessSkillArt/skill_art_01.png` ~ `skill_art_08.png`（每张 `360×240` 3:2 比例，边缘羽化渐变透明融合暗卡底）。

---

### 图 2 [P1]：战役失败结算专属竖版底景（解决失守仍站阳光晨曦图的违和感）
- **目标文件**：`tools/ui_commercial_v3_raw/result_defeat_backdrop_raw.jpg`
- **推荐参数**：`3:4` 竖图（与 `result_mvp_backdrop_raw.jpg` 保持同比例，约 `1752×2336`）
- **构图要求**：与胜利晨曦图构成**同一座关城石台、截然不同的天色与情绪**——暮色铅云、细雨斜飘、远方关隘残烟袅袅、左侧半倾破损朱红军旗、前景湿润暗青石台与残阶，中央偏上留出柔和灰青雾气托举失败战将立绘，上下边缘预留暗墨过渡区。
- **Google Flow Prompt（直接复制）**：
  > `Vertical 3:4 classical Chinese ink-wash illustration for a Three Kingdoms tower-defense defeat screen hero pedestal backdrop. Same stone watchtower terrace viewpoint as a mountain fortress, but set at solemn dusk under heavy slate-blue storm clouds and light drifting rain. Distant misty crags with faint smoke rising from a besieged pass, a weathered torn crimson war banner leaning on the left edge, wet dark blue-grey stone balustrade and steps in the lower foreground ready for a standing hero figure. Soft pale mist in the upper-center to provide clear contrast behind a character sprite, darker pine-ink vignette along the top and bottom edges. Restrained melancholic Song-dynasty painting tone, atmospheric, dignified rather than gruesome, strictly NO characters, NO soldiers, NO text, NO borders, NO frames, 2K vertical artwork.`
- **切图产物**：`UnityGame/Assets/Resources/Game/UiSkin/Commercial/result_defeat_backdrop.png`（`600×976`，与 `result_mvp_backdrop.png` 完全同尺寸，顶部 15% 与底部 30% 松墨渐隐）。

---

### 图 3 [P2]：战斗 HUD 器物皮肤合集（同时升级战役与无尽的 70% 核心游玩界面）
- **目标文件**：`tools/ui_commercial_v3_raw/battle_hud_artifacts_sheet.jpg`
- **推荐参数**：`16:9` 横图，2K（`2720×1530`）
- **布局要求**：纯黑色纯底（`#000000`），上下清晰分 3 行隔离摆放 4 件扁平正视 UI 器物（方便程序抠图+九宫格切边，严禁透视斜拍、严禁文字）：
  1. **顶部通栏（行 1）**：细长暗青铜松墨 HUD 顶栏饰条（`约 80% 宽`，极简深松墨底 + 上下细金线 + 左右端古铜小回纹包角，整体清透克制不厚重）。
  2. **中行左侧（行 2 左）**：战斗主行动朱漆金边按钮皮肤（用于「开战」「召集」，比帅帐虎符铭牌更简洁利落的战时军令牌，深朱砂漆底 + 双线古铜金包角 + 细腻暗漆纹理）。
  3. **中行右侧（行 2 右）**：战斗辅助青玉金边按钮皮肤（用于「一键布阵」「换将」「研习」，深玉青漆底 + 细腻古铜包角 + 柔光高光边）。
  4. **底部（行 3）**：无尽底栏阵位石台小底槽（扁平横长暗青玉石铭座，带微弱古铜内嵌细框，供 5 席武将底栏槽位九宫格复用）。
- **Google Flow Prompt（直接复制）**：
  > `Flat orthographic 2D game UI asset sheet on a completely solid pure black background (#000000), strictly front-facing with zero perspective tilt, generous black spacing between each isolated piece, strictly NO text, NO letters, NO icons inside, NO drop shadows bleeding into black. Four refined classical Chinese dark-jade and antique bronze-gold UI bars for a Three Kingdoms strategy game HUD: Top row centered: one wide sleek horizontal top HUD bar panel in deep dark pine-jade lacquer with thin antique bronze top/bottom trim and subtle small cloud-fretwork corner caps; Middle row left: one horizontal rectangular war-command primary button plate in rich aged cinnabar crimson lacquer with crisp double antique-gold bevel corners and subtle lacquer sheen; Middle row right: one horizontal rectangular secondary tactical button plate in deep imperial jade-teal lacquer with matching delicate bronze-gold corners; Bottom row centered: one sleek dark carved slate-jade unit slot tray frame with fine muted gold inner hairline border. Clean crisp silhouettes, understated high-end commercial UI craft, 2K resolution.`
- **切图产物**（全部输出到 `UnityGame/Assets/Resources/Game/UiSkin/Commercial/`）：
  - `hud_topbar_9slice.png`（带九宫格 border）
  - `hud_btn_crimson_9slice.png`（带九宫格 border）
  - `hud_btn_jade_9slice.png`（带九宫格 border）
  - `hud_slot_tray_9slice.png`（带九宫格 border）

---

### 图 4 [P3，可选]：宣纸卷宗水墨右下角暗纹（提升归津志与军策总览质感）
- **目标文件**：`tools/ui_commercial_v3_raw/parchment_ink_corners_sheet.jpg`
- **推荐参数**：`16:9` 横图，2K（`2720×1530`）
- **布局要求**：纯白色干净底（`#FFFFFF`，切图脚本按亮度转 Alpha 透明通道，直接得到丝滑无锯齿水墨透明 PNG！），左右隔离绘制 2 组优雅的右下角水墨角纹：
  1. **左半区**：淡墨远山与几枝疏竹剪影，配一枚极小的暗朱砂空白闲章轮廓（用于《归津志》信笺右下角）。
  2. **右半区**：极简淡墨沙盘山川等高线与羽扇/竹简淡影（用于「本局已选军策」宣纸弹窗右下角）。
- **Google Flow Prompt（直接复制）**：
  > `Two isolated delicate classical Chinese sumi-e ink-wash corner ornament vignettes placed side by side on a completely pure solid white background (#FFFFFF) with wide white separation between them, strictly NO borders, NO frames, NO text, NO calligraphy characters. Left composition: soft minimalist pale grey ink-wash distant mountain mist with two graceful bamboo sprigs sweeping into the bottom-right corner and one tiny subtle muted cinnabar seal dot. Right composition: ultra-delicate pale ink-wash ancient topographic river curves and subtle bamboo-slip scroll motif tucked neatly toward the bottom-right corner. Light airy brushwork meant to be used as low-opacity watermark on xuan paper UI panels, clean white background, 2K resolution.`
- **切图产物**：
  - `UnityGame/Assets/Resources/Game/UiSkin/Commercial/parchment_watermark_story.png`（`512×360` 透明 PNG）
  - `UnityGame/Assets/Resources/Game/UiSkin/Commercial/parchment_watermark_tactics.png`（`512×360` 透明 PNG）

---

## 3. Part C：裁切脚本与 Unity 接线设计

### C1. 新增裁切与校验脚本 `tools/build_commercial_ui_v3.py`
参照现有 [build_commercial_ui_v2.py](file:///c:/Users/chentao/Desktop/移动应用开发/tools/build_commercial_ui_v2.py) 实现，要求：
- 支持 `--verify-only` 与 `--allow-missing`（允许先只生成前 3 张、省略可选第 4 张）。
- 自动完成：
  1. `endless_skill_emblems_sheet.jpg`：按 4×2 网格内缩裁切 8 格 → 缩放到 `360×240` → 四周加椭圆/边缘松墨透明度渐隐，确保无缝融入暗青卡底。
  2. `result_defeat_backdrop_raw.jpg`：居中裁切 600:976 比例 → 缩放到 `600×976` → 顶部 15%、底部 30% 做松墨平滑渐隐（与 V2 `result_mvp_backdrop` 算法完全一致）。
  3. `battle_hud_artifacts_sheet.jpg`：基于纯黑背景做连通域/行区间检测（或精细边界阈值+软抗锯齿抠图）导出 4 张九宫格 PNG，并写入对应 `.meta` 的 `spriteBorder`（确保 Unity `Image.Type.Sliced` 零拉伸变形）。
  4. `parchment_ink_corners_sheet.jpg`（若存在）：基于纯白背景按 `alpha = clamp((1 - luminance) * gain)` 转换为透明水墨 PNG（保留朱砂小红印色彩），导出 2 张 `512×360` 水印图。
- 校验模式断言所有期望 PNG 尺寸、非透明像素占比及九宫格 `.meta` `spriteBorder` 正确。

### C2. `UiSkin.cs` 新增 V3 常量与辅助方法
在 [UiSkin.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/UiSkin.cs) 增加：
- `EndlessSkillArtRoot = "Game/EndlessSkillArt/"`
- `ResultDefeatBackdrop = CommercialRoot + "result_defeat_backdrop"`
- `HudTopbar9Slice = CommercialRoot + "hud_topbar_9slice"`
- `HudBtnCrimson9Slice = CommercialRoot + "hud_btn_crimson_9slice"`
- `HudBtnJade9Slice = CommercialRoot + "hud_btn_jade_9slice"`
- `HudSlotTray9Slice = CommercialRoot + "hud_slot_tray_9slice"`
- `ParchmentWatermarkStory = CommercialRoot + "parchment_watermark_story"`
- `ParchmentWatermarkTactics = CommercialRoot + "parchment_watermark_tactics"`
- 新增纯呈现层映射函数 `EndlessSkillArtPath(string cardName, string benefitTag, int k, bool willWake)`：根据武技名称/效果关键词与槽位 `k` 映射到 `skill_art_01..08`（确保同一武将的 3 张候选卡视觉差异最大化，例如：`k < 3` 精进类区分 破甲/连击/范围/铁壁，`k >= 3` 秘技按火/冰/风/真意区分；若三张同源仍撞号则用 `k % 8` 兜底错开）。

### C3. Unity Presentation 精准接入点

| 模块 | 文件 | 接线点与行为 |
| --- | --- | --- |
| 无尽研习三选一 | [EndlessStage.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.cs) & [EndlessStage.Choices.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.Choices.cs) | 在 `SkillCard(...)` 与 `UpgradePanel(...)` 的卡面插图区，优先加载 `UiSkin.EndlessSkillArtPath(...)`；角落保留迷你半身头像（约 `44×44`）标明归属武将，彻底解决“同将三张研习卡完全同图” |
| 战役失败结算 | [RaceResultView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/RaceResultView.cs) | `BuildMvpStage(..., bool won)` 改为：`won ? UiSkin.ResultMvpBackdrop : UiSkin.ResultDefeatBackdrop`（缺失时回退 `ResultMvpBackdrop`） |
| 战役战斗 HUD | [BattleView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/BattleView.cs) & [BattleLayout.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/BattleLayout.cs) | 顶栏底条接入 `HudTopbar9Slice`；「开战」接入 `HudBtnCrimson9Slice`；「一键布阵 / 换将」接入 `HudBtnJade9Slice` |
| 无尽战斗 HUD | [EndlessStage.InkUI.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/EndlessStage.InkUI.cs) | 无尽顶栏底条接入 `HudTopbar9Slice`；底栏「召集」接入 `HudBtnCrimson9Slice`、「研习」接入 `HudBtnJade9Slice`、5 个阵位槽接入 `HudSlotTray9Slice` |
| 宣纸卷宗水印 | [StoryBookView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/StoryBookView.cs) & [BattleTacticModalView.cs](file:///c:/Users/chentao/Desktop/移动应用开发/UnityGame/Assets/Scripts/Presentation/BattleTacticModalView.cs) | 在宣纸主体容器内（文本层下方、`raycastTarget = false`）右下角贴入水印图，透明度 `0.15f`（资源缺失时静默跳过） |

---

## 4. Part D：新对话推荐执行顺序与验收门禁

### 推荐执行节奏（分两段，最快且最稳）
1. **阶段 1（立刻开工，无需等图）**：先落地 **Part A 全部 6 项** 纯布局/既有素材复用改造，顺手把 **Part C 的 `build_commercial_ui_v3.py` 和 Unity 兼容接线**（缺失图自动回退旧图）写完，跑一遍编译检查。
2. **阶段 2（Codex / Skydive 产图）**：把本文档 **Part B 的 4 个 Prompt** 交给 Codex/Skydive 用 Google Flow 生成 2K 原图，放到 `tools/ui_commercial_v3_raw/`。
3. **阶段 3（切图 + 全量回归 + 目视复核）**：
   - 运行内容与脚本校验：
     - `python tools/build_commercial_ui_v3.py`
     - `python tools/build_commercial_ui_v3.py --verify-only`
     - `python tools/build_commercial_ui_v2.py --verify-only`
     - `python tools/build_meta_content.py --verify-only`
     - `python tools/check_story_content.py`
   - 运行 Unity 编译校验与 **5 套全量回归**（注意：本机 PowerShell 执行策略拦截 `./tools/Build-Game.ps1`，建议用 `System.Diagnostics.ProcessStartInfo` 直调 `F:\Development\Unity\Editors\6000.3.28f1\Editor\Unity.exe -batchmode -quit -projectPath ... -executeMethod ... -logFile ...` 并保证 `ALLUSERSPROFILE` 环境变量存在）：
     - `YanyiBuild.VerifyProject`
     - `Meta`、`Roguelite`、`EndlessV1`、`StoryV1`、`AudioRegressions` 全部 Exit 0
   - **必须目视逐张复核的新截图清单**：
     - 无尽：`upgrade.png`（确认三张研习卡已彻底不同图 + 卷轴标题）、`pause.png`（卷轴标题 + 细金框 + 高清半身头像）、`defeat.png`（高清半身头像）、`recruit.png`（卷轴标题 + 阵营色分层）、`battle.png`（新 HUD 顶栏与底栏器物皮肤）
     - 战役：`1920x1080-prep.png`（新 HUD 顶栏与开战/换将按钮）、`g11-intel-entry-chibi-1920x1080.png`（敌将情报右侧精致化）、`g18-tactics-0.png` & `g18-tactics-24.png`（已选军策缩略图+水印）、`1920x1080-victory.png` & `1920x1080-defeat.png`（右侧排版 + 失败暮雨石台底图）、`1920x1080-ending.png`（归津志宣纸水印）
4. **阶段 4（可选封箱出包）**：
   - 视觉全部满意后，输出一版全新独立时间戳的 Windows x64 + Android ARM64 双端交付包（不覆盖历史 RC2/RC3 目录），供真窗口与 Android 真机实测。

---

## 5. 明天新开对话可直接复制的启动指令

> 请先阅读 `docs/ui/ui-commercial-v3-polish-plan.md`。按文档执行：
> 1. 先落实 Part A 的全部 6 项布局与既有 V2 素材复用优化，并写好 `tools/build_commercial_ui_v3.py` 及 Part C 的 Unity 接入代码（带缺失图回退）；
> 2. 完成后告诉我，我把 Part B 的 4 张 Google Flow 原图放进 `tools/ui_commercial_v3_raw/` 后，再由你运行切图脚本、全量 5 套 Unity 回归并目视复核全部关键截图。
