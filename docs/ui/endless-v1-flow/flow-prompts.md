# 无尽演武十二将的 Flow 特效图集

六张原图已保存于本目录，文件名为下表图集名加 `.jpg`。已核对六张均为 2048 × 2048，36 个格位都有可见特效。下列提示词留作复用。尚未在 Unity 中验证新图集的动态效果。

## 接入时需复核的格位

- B8 黄忠「百步穿杨」第 2 格的光束尾端触及左边界。先检查现有着色器的边缘渐隐是否足以消除硬切，保留完整箭头。
- B8 黄忠「万箭归心」第 4 格的箭束画有九条箭路。用作合击装饰时，伤害按领域层最多八支副箭结算。若要画面逐箭对应命中，用第 0 格重箭按实际数量绘制。
- B10 孙尚香「爆弹」第 1 格的弹头朝左。若以朝右为默认方向，只将该格的 UV 水平翻转，再按弹道角度旋转。不要翻转整张图集。验收时检查左右两种射向，确保尾焰在后方。

## 接入约定

按现有 TrioStage.Effects.cs 的 Cell(k) 从左上逐行取 0～5。左列与右列各一名武将，从上到下为基础、觉醒甲、觉醒乙。使用 InkEdge.shader 的黑底亮度采样。每格外围约 9% 渐隐，主体不可跨格。文字、数值和预警由程序绘制。

|批次与图集|左列 0、2、4|右列 1、3、5|
|---|---|---|
|B8　zhang_fei__ma_chao|张飞　虎吼、长坂当阳、声震九军|马超　逆冲、西凉铁骑、铁骑回环|
|B8　huang_zhong__zhang_liao|黄忠　重箭、百步穿杨、万箭归心|张辽　挂旗、威震逍遥津、八百破阵|
|B9　dian_wei__xiahou_dun|典韦　双戟、古之恶来、独守辕门|夏侯惇　警戒线、刚烈回潮、独眼怒神|
|B9　sima_yi__guo_jia|司马懿　影印、鹰顾狼视、十面埋伏|郭嘉　寒风、千里冰封、碎玉惊雷|
|B10　sun_ce__lu_xun|孙策　冲阵、横江破阵、江东小霸王|陆逊　火种、火烧连营、夷陵伏火|
|B10　gan_ning__sun_shangxiang|甘宁　跳袭、百骑劫营、锦帆夜袭|孙尚香　爆弹、枭姬连珠、一炮定音|

## 01　张飞与马超

原图建议命名为 `zhang_fei__ma_chao`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left column: vermilion, copper and white-hot ochre. Right column: moon silver, wind cyan and pale gold.

TOP LEFT — a roaring tiger face formed of torn sound ripples within a wide foreshortened shock ring, open jaws.
TOP RIGHT — one riderless silver warhorse spirit galloping right, its full body streaming into tapered cyan brushstrokes.
MIDDLE LEFT — a broad elliptical inward vortex of red copper dust and claw streaks pinching into a bright impact at the center.
MIDDLE RIGHT — three clearly separated silver spectral horses charging right abreast, one small pennon and tapering speed wakes.
BOTTOM LEFT — three staggered rightward pressure crescents of increasing size, each with a crisp vibrating rim.
BOTTOM RIGHT — two opposing equine energy silhouettes curving into one another along a looping oval trail, bright spark where they meet.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```

## 02　黄忠与张辽

原图建议命名为 `huang_zhong__zhang_liao`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left: amber gold, bright ivory fletching. Right: dark vermilion silk, cold blue steel, pale electric edges.

TOP LEFT — single elegant ancient Chinese heavy arrow pointing right, brilliant amber tip and fine split feather trail.
TOP RIGHT — one small sharp torn red silk cavalry pennant flowing right on a short spear, luminous icy targeting notch beneath, blank cloth.
MIDDLE LEFT — a long straight horizontal armor piercing shaft of golden light punching right through concentric air rings with a starpoint tip.
MIDDLE RIGHT — ambush strike: a phantom blue-steel halberd head sweeping through a broad blood-red silk arc with a sharp white impact.
BOTTOM LEFT — eight fine incandescent arrows flying on curved paths converging to the same point at the right, a fan closing like feathers.
BOTTOM RIGHT — a three-beat zigzag rush, three consecutive narrow blue saber slashes along a wind-torn red streak, final slash much wider.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```

## 03　典韦与夏侯惇

原图建议命名为 `dian_wei__xiahou_dun`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left: molten brass, charcoal iron and amber white. Right: cinnabar, antique bronze, ruby light.

TOP LEFT — crossing twin short crescent halberd slashes, asymmetric diagonal X with hot amber leading edges.
TOP RIGHT — a low horizontal line of six distinct small spectral bronze shield scales, warm red rim, like a defensive barricade.
MIDDLE LEFT — a wide spinning double-ended halberd whirlwind viewed slightly from above, serrated gold paint trails orbiting a black center.
MIDDLE RIGHT — an ornate single ancient shield phantom releasing two outward flared red sonic waves, a low wide defensive shape.
BOTTOM LEFT — two bright ripping vertical claw cuts slamming into one concentrated ground fracture with amber splinters.
BOTTOM RIGHT — one enormous ancient stylized red eye of light above three downward hammer-like crimson streaks, ground impact at center.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```

## 04　司马懿与郭嘉

原图建议命名为 `sima_yi__guo_jia`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left: royal violet, amethyst and sparse gold. Right: glacial turquoise, arctic blue, frost white.

TOP LEFT — an incomplete circular purple ink eclipse with one small bright golden countdown bead, empty black core, no letters or digits.
TOP RIGHT — one elongated rightward gust of winter wind curling at the tip with small sharp white snow crystals.
MIDDLE LEFT — a pair of bright golden hawk eyes shaped out of sweeping plum ink wings and a closing golden crescent.
MIDDLE RIGHT — a long horizontal advancing ridge of layered frozen wave crests and jagged pale ice, rising towards the right.
BOTTOM LEFT — three separate violet shadow eclipse seals joined by thin purple triangular energy threads, large central seal and two smaller flanking ones.
BOTTOM RIGHT — ice shattering outward in a starburst of large angular transparent shards, three distinct razor icicles dropping into the burst.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```

## 05　孙策与陆逊

原图建议命名为 `sun_ce__lu_xun`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left: deep ocean teal, seafoam white and pale brass. Right: persimmon orange, red-gold sparks and red ink.

TOP LEFT — a right-facing ancient bronze spearhead cutting a foamy V wake through a jade wave, horizontal dash silhouette.
TOP RIGHT — one bright teardrop ember seed, glowing gold center with delicate orange flame petals and a trailing red thread.
MIDDLE LEFT — two huge opposed curling waves crashing together at center, concentric wide seafoam shock arcs, scattered droplets.
MIDDLE RIGHT — a slender winding ember thread joining exactly three spaced erupting fire blossoms, traveling left to right.
BOTTOM LEFT — three downward jade thrust streaks ending in a heavy spearhead smash with a compact golden sea-spray crown.
BOTTOM RIGHT — a compact amber core bursting out of a nested double ring of rising scarlet flames, three burning sparks in the center.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```

## 06　甘宁与孙尚香

原图建议命名为 `gan_ning__sun_shangxiang`，扩展名沿用下载格式。

```text
Create ONE production-ready SQUARE 1:1 2D combat VFX sprite atlas with exactly SIX separate isolated effects. Invisible uniform grid of TWO COLUMNS and THREE ROWS. Each cell is wide (3:2); left and right centers at 25% and 75% of canvas width, row centers at 16.67%, 50% and 83.33% of canvas height. Each effect fits fully inside the central 76% of its own cell. Leave clean empty black gutters, no grid lines. Flat pure black RGB 0,0,0 background everywhere outside each effect, including the outer edges. Nothing connects between cells.

Art direction: premium hand-painted historical Chinese fantasy action game, kinetic dry-brush ink silhouettes, fine mineral pigment, controlled gold flecks, decisive bright ivory cutting edges tapering into broken bristle streaks, restrained bloom, high contrast for additive compositing. Bold shapes readable at 96px. All isolated flat game effects. Left: deep peacock blue and luminous brass with midnight indigo. Right: bright coral-red, pale rose and yellow gold.

TOP LEFT — one elegant small ancient Chinese brass handbell with long peacock-blue silk streaming behind it and a short crescent wake.
TOP RIGHT — one compact rightward incandescent round projectile with a tiny gold fuse and a sharp coral wake, no modern weapon.
MIDDLE LEFT — five tight ascending blue hook-shaped slash marks connected by one fast arc, culminating in a concentrated gold flare at the right.
MIDDLE RIGHT — a burst splitting into three small incandescent coral projectiles with interwoven curved gold tails diverging toward the right.
BOTTOM LEFT — a swift looping indigo saber trail with three distinct tiny brass bells along a luminous blue tripwire, wide open black center.
BOTTOM RIGHT — three red diamond sparks collapsing into one large layered gold and coral peony-shaped blast, explosive tapered rays and gold fragments.

No people, no portraits, no terrain, no scenery, no sky, no cards or UI, no text, no calligraphy, no lettering, no numbers, no borders, no checkerboard, no plastic 3D toys, no lens flare, no haze. Deliver exactly six uncropped sprites with pure black gaps in a square image.
```
