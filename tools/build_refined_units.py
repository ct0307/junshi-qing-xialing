"""清洗并规范化新中式工笔战场棋兵素材（只写入新增目录，不覆盖旧版 Characters/Enemies/Bosses）：

输出目录：
- UnityGame/Assets/Resources/Game/CharactersRefined/  (25位我方守将，768×768，台座中心对齐 (360, 660))
- UnityGame/Assets/Resources/Game/BossesRefined/      (8位敌将Boss，768×768，去木座+朱砂威压脚环，脚底对齐 (360, 660))
- UnityGame/Assets/Resources/Game/EnemiesRefined/     (6种无底座敌兵，768×768，脚底对齐 (360, 660))
"""

from __future__ import annotations

import argparse
import io
import json
import math
import zipfile
from collections import deque
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "UnityGame/Assets/Resources/Game"
CHARS_OUT = RESOURCES / "CharactersRefined"
BOSSES_OUT = RESOURCES / "BossesRefined"
ENEMIES_OUT = RESOURCES / "EnemiesRefined"

DEFAULT_ZIP = Path(
    r"C:\Users\chentao\.gemini\antigravity\brain\01869de6-3aa0-4a4a-b21a-d60b1c90f229\browser_sandbox\downloads\junshi_ui_handoff_pack.zip"
)

NAME_MAP = {
    "caocao": "cao_cao",
    "diaochan": "diao_chan",
    "guanyu": "guan_yu",
    "guojia": "guo_jia",
    "huangzhong": "huang_zhong",
    "huatuo": "hua_tuo",
    "jiangwei": "jiang_wei",
    "lusu": "lu_su",
    "luxun": "lu_xun",
    "lvbu": "lv_bu",
    "lvmeng": "lv_meng",
    "machao": "ma_chao",
    "pangtong": "pang_tong",
    "simayi": "sima_yi",
    "sunshangxiang": "sun_shangxiang",
    "taishici": "taishi_ci",
    "xuchu": "xu_chu",
    "xunyu": "xun_yu",
    "yuanshao": "yuan_shao",
    "zhangfei": "zhang_fei",
    "zhangjiao": "zhang_jiao",
    "zhangliao": "zhang_liao",
    "zhaoyun": "zhao_yun",
    "zhouyu": "zhou_yu",
    "zhugeliang": "zhuge_liang",
}

BOSS_IDS = [
    "cao_cao",
    "guan_yu",
    "lv_bu",
    "sima_yi",
    "xu_chu",
    "yuan_shao",
    "zhang_jiao",
    "zhang_liao",
]

# 有大面积浅白袍服/羽扇/银甲的武将：启用更严格的宣纸底色匹配，避免误伤衣褶。
WHITE_GARMENT_HEROES = {
    "zhao_yun",
    "lu_xun",
    "zhuge_liang",
    "diao_chan",
    "hua_tuo",
    "huang_zhong",
}

PARCHMENT_RGB = (244, 240, 227)


def is_parchment_pixel(r: int, g: int, b: int, strict: bool) -> bool:
    """判断像素是否属于原稿宣纸米白底色 (244, 240, 227)。"""
    dr = abs(r - PARCHMENT_RGB[0])
    dg = abs(g - PARCHMENT_RGB[1])
    db = abs(b - PARCHMENT_RGB[2])
    l1 = dr + dg + db
    if strict:
        # 严格模式：贴合暖米宣纸色，排除冷银白与偏黄皮肤
        return l1 <= 26 and r >= 230 and g >= 226 and b >= 212 and (r - b) >= 6 and (r - b) <= 26
    return l1 <= 42 and r >= 222 and g >= 218 and b >= 200 and (r - b) >= 4 and (r - b) <= 32


def clean_parchment_holes_and_fringe(im: Image.Image, hero_id: str) -> Image.Image:
    """清除内部封闭宣纸白洞，并修净外围与底座底边残留白边。"""
    src = im.convert("RGBA")
    w, h = src.size
    px = src.load()
    strict = hero_id in WHITE_GARMENT_HEROES

    # 1. 标记所有可能属于宣纸底色的不透明像素，寻找连通域
    cand = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a > 30 and is_parchment_pixel(r, g, b, strict):
                cand[y][x] = True

    visited = [[False] * w for _ in range(h)]
    holes_to_clear: list[tuple[int, int]] = []

    for sy in range(h):
        for sx in range(w):
            if not cand[sy][sx] or visited[sy][sx]:
                continue
            q = deque([(sx, sy)])
            visited[sy][sx] = True
            comp: list[tuple[int, int]] = []
            sum_r = sum_g = sum_b = 0
            sum_r2 = sum_g2 = sum_b2 = 0
            min_x = max_x = sx
            min_y = max_y = sy
            touches_transparent = False
            while q:
                x, y = q.popleft()
                comp.append((x, y))
                r, g, b, _ = px[x, y]
                sum_r += r; sum_g += g; sum_b += b
                sum_r2 += r * r; sum_g2 += g * g; sum_b2 += b * b
                if x < min_x: min_x = x
                if x > max_x: max_x = x
                if y < min_y: min_y = y
                if y > max_y: max_y = y
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h:
                        if px[nx, ny][3] <= 30:
                            touches_transparent = True
                        elif cand[ny][nx] and not visited[ny][nx]:
                            visited[ny][nx] = True
                            q.append((nx, ny))

            n = len(comp)
            if n < 18:
                # 极小亮点（眼睛高光、甲片反光）保留
                continue
            mr, mg, mb = sum_r / n, sum_g / n, sum_b / n
            vr = max(0.0, sum_r2 / n - mr * mr)
            vg = max(0.0, sum_g2 / n - mg * mg)
            vb = max(0.0, sum_b2 / n - mb * mb)
            std = math.sqrt((vr + vg + vb) / 3.0)
            dist_bg = abs(mr - PARCHMENT_RGB[0]) + abs(mg - PARCHMENT_RGB[1]) + abs(mb - PARCHMENT_RGB[2])
            cy = (min_y + max_y) * 0.5

            # 排除人物面部区域（避免极白皮肤被误删）：仅在严格白袍武将的头部中心区加保护
            in_face_zone = (h * 0.12 < cy < h * 0.34) and (w * 0.38 < (min_x + max_x) * 0.5 < w * 0.62)
            if in_face_zone and n < 180:
                continue

            # 陆逊/诸葛亮/貂蝉的白袍区域在躯干中段，保护躯干大块低对比白色
            if strict:
                # 严格模式下：只有均值极贴近宣纸色、色差极低（平坦无褶皱）才清为透明
                if dist_bg <= 14.0 and std <= 5.2:
                    # 额外保护：陆逊/诸葛亮/赵云/貂蝉躯干中线内部的白袍（若位于身体中段且很窄/偏中线则跳过，腿间和弓弦/飘带区可清）
                    cx_norm = ((min_x + max_x) * 0.5) / w
                    cy_norm = cy / h
                    if hero_id in ("lu_xun", "zhuge_liang", "zhao_yun") and 0.30 < cy_norm < 0.72 and 0.38 < cx_norm < 0.62 and not touches_transparent:
                        continue
                    holes_to_clear.extend(comp)
            else:
                if dist_bg <= 24.0 and std <= 8.5:
                    holes_to_clear.extend(comp)

    # 2. 清除识别到的封闭白洞，并对其 1px 邻接浅米白抗锯齿边做羽化
    cleared_mask = [[False] * w for _ in range(h)]
    for x, y in holes_to_clear:
        px[x, y] = (0, 0, 0, 0)
        cleared_mask[y][x] = True

    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if cleared_mask[y][x]:
                continue
            r, g, b, a = px[x, y]
            if a <= 30:
                continue
            adj_clear = (
                cleared_mask[y - 1][x] or cleared_mask[y + 1][x]
                or cleared_mask[y][x - 1] or cleared_mask[y][x + 1]
            )
            if adj_clear and r > 185 and g > 180 and b > 165:
                # 清除紧贴白洞的浅色半混合毛边
                if r > 215 and g > 210 and b > 195:
                    px[x, y] = (0, 0, 0, 0)
                else:
                    px[x, y] = (int(r * 0.75), int(g * 0.75), int(b * 0.75), int(a * 0.65))

    # 3. 清理底座底边残留的浅白/浅米色投影边（底部 40px 范围内紧邻透明的浅色像素，逐层剥离最多 4 轮）
    for _ in range(4):
        to_strip = []
        for y in range(max(0, h - 48), h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a <= 15:
                    continue
                is_border = (
                    x == 0 or y == 0 or x == w - 1 or y == h - 1
                    or px[x - 1, y][3] <= 15 or px[x + 1, y][3] <= 15
                    or px[x, y - 1][3] <= 15 or px[x, y + 1][3] <= 15
                )
                if is_border and r > 185 and g > 180 and b > 165:
                    to_strip.append((x, y))
        if not to_strip:
            break
        for x, y in to_strip:
            px[x, y] = (0, 0, 0, 0)

    # 4. 全局外轮廓极浅残边去白（a < 180 且近白）
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 24:
                px[x, y] = (0, 0, 0, 0)
            elif a < 170 and r > 212 and g > 208 and b > 192:
                px[x, y] = (r, g, b, int(a * 0.35))

    return src


def measure_pedestal(im: Image.Image) -> tuple[float, float, int, int]:
    """检测底座中心 X、底座宽度、底座顶 Y、底座底 Y。"""
    w, h = im.size
    px = im.load()
    bbox = im.getbbox()
    if not bbox:
        return w * 0.5, w * 0.4, h - 50, h - 16
    _, ymin, _, ymax = bbox
    # 在底部 10% 高度处（底座主体中腰）测底座左右边界
    band_y0 = max(ymin, ymax - int((ymax - ymin) * 0.10))
    band_y1 = max(band_y0 + 1, ymax - 4)
    xs = []
    for y in range(band_y0, band_y1):
        row_xs = [x for x in range(w) if px[x, y][3] > 120]
        if row_xs:
            xs.append((row_xs[0], row_xs[-1]))
    if not xs:
        return (bbox[0] + bbox[2]) * 0.5, (bbox[2] - bbox[0]) * 0.5, ymax - 45, ymax
    left = sorted(p[0] for p in xs)[len(xs) // 2]
    right = sorted(p[1] for p in xs)[len(xs) // 2]
    ped_cx = (left + right) * 0.5
    ped_w = max(60.0, float(right - left))
    # 估算底座高度约为底座宽度的 0.24 倍
    ped_top = int(ymax - ped_w * 0.23)
    return ped_cx, ped_w, ped_top, ymax


def compose_general_768(im: Image.Image) -> Image.Image:
    """按统一视觉比例与底座中心 (360, 660) 对齐到 768×768 画布。"""
    bbox = im.getbbox()
    if not bbox:
        return Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    ped_cx, ped_w, ped_top, ped_bot = measure_pedestal(im)
    xmin, ymin, xmax, ymax = bbox
    body_h = max(1, ymax - ymin)

    # 目标：高度约 650px（对齐旧版 630~700px），同时参考底座宽度避免宽兵器武将缩过小或瘦长文臣拉过大
    scale_by_h = 655.0 / body_h
    scale_by_ped = 290.0 / ped_w
    # 折中缩放：兼顾身形与底座一致性
    scale = 0.62 * scale_by_h + 0.38 * scale_by_ped
    # 边界夹紧：确保缩放后人物与兵器完整落在 768×768 安全区内（底座底 <= 748，顶部 >= 18，左右留 14px 边）
    max_scale_top = (660.0 - 20.0) / max(1.0, ((ped_top + ped_bot) * 0.5 - ymin))
    max_scale_bot = (750.0 - 660.0) / max(1.0, (ped_bot - (ped_top + ped_bot) * 0.5))
    max_scale_left = (360.0 - 14.0) / max(1.0, (ped_cx - xmin))
    max_scale_right = (754.0 - 360.0) / max(1.0, (xmax - ped_cx))
    scale = min(scale, max_scale_top, max_scale_bot, max_scale_left, max_scale_right)
    scale = max(0.85, min(1.55, scale))

    nw = max(1, int(round(im.width * scale)))
    nh = max(1, int(round(im.height * scale)))
    resized = im.resize((nw, nh), Image.LANCZOS)

    ped_cy = (ped_top + ped_bot) * 0.52 + ped_bot * 0.48 - (ped_bot - ped_top) * 0.25
    # 底座椭圆视觉中心对齐 (360, 680)，使得底座底边落在 ~732..744，与旧版接地阴影和锚点高度一致
    target_cx = 360.0
    target_ped_bot = 738.0
    ox = int(round(target_cx - ped_cx * scale))
    oy = int(round(target_ped_bot - ped_bot * scale))

    canvas = Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def strip_wooden_pedestal(im: Image.Image, extra_trim: int = 0) -> Image.Image:
    """精确剥离底部雕木圆台，同时完整保留角色双脚与鞋靴。"""
    out = im.copy()
    w, h = out.size
    px = out.load()
    ped_cx, ped_w, ped_top, ped_bot = measure_pedestal(out)

    # 先按比例给出保守截断行，再用宽度突降修正
    cut_y = int(ped_bot - (ped_bot - ped_top) * 0.96)
    widths = []
    for y in range(max(0, ped_bot - 100), ped_bot):
        xs = [x for x in range(w) if px[x, y][3] > 120]
        widths.append((y, (xs[-1] - xs[0]) if xs else 0))
    if widths:
        max_w = max(ww for _, ww in widths)
        for y, ww in reversed(widths):
            if ww < max_w * 0.68 and y < ped_bot - 30:
                cut_y = min(cut_y, y + 2)
                break
    cut_y = max(0, cut_y - extra_trim)

    for y in range(cut_y, h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            if y < cut_y + 3:
                factor = max(0.0, 1.0 - (y - cut_y) / 3.0)
                px[x, y] = (r, g, b, int(a * factor))
            else:
                px[x, y] = (0, 0, 0, 0)

    # 清除截断线以上 16px 内残留的台面浅米白/台座边缘色（排除深色靴子）
    for y in range(max(0, cut_y - 16), cut_y):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a <= 20:
                continue
            if r > 205 and g > 198 and b > 175 and (r - b) < 35:
                px[x, y] = (0, 0, 0, 0)
    return out


BOSS_EXTRA_TRIM = {
    "lv_bu": 18,
    "guan_yu": 14,
    "sima_yi": 12,
    "cao_cao": 6,
    "yuan_shao": 6,
}


def build_boss_from_general(cleaned_general: Image.Image, boss_id: str) -> Image.Image:
    """从清洗后的武将图去掉底部木质圆台，并叠加暗朱砂 Boss 威压脚环，对齐 768×768 锚点。"""
    ped_cx, _, _, _ = measure_pedestal(cleaned_general)
    im = strip_wooden_pedestal(cleaned_general, BOSS_EXTRA_TRIM.get(boss_id, 4))
    w, h = im.size

    bbox = im.getbbox()
    if not bbox:
        return Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    xmin, ymin, xmax, ymax = bbox
    body_h = max(1, ymax - ymin)
    max_scale_left = (360.0 - 18.0) / max(1.0, (ped_cx - xmin))
    max_scale_right = (750.0 - 360.0) / max(1.0, (xmax - ped_cx))
    scale = min(640.0 / body_h, 710.0 / max(1, xmax - xmin), max_scale_left, max_scale_right)
    nw = max(1, int(round(w * scale)))
    nh = max(1, int(round(h * scale)))
    resized = im.resize((nw, nh), Image.LANCZOS)

    feet_y = 708.0
    ox = int(round(360.0 - ped_cx * scale))
    oy = int(round(feet_y - ymax * scale))

    # 绘制克制的暗朱砂 Boss 威压脚环（与我方木底座明确区分，彰显强敌身份）
    canvas = Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    aura = Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    ad = ImageDraw.Draw(aura)
    ad.ellipse([205, 650, 515, 742], fill=(138, 38, 28, 86))
    aura = aura.filter(ImageFilter.GaussianBlur(radius=14))
    ring = Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    rd.ellipse([215, 658, 505, 736], outline=(168, 56, 42, 210), width=5)
    rd.ellipse([232, 666, 488, 728], outline=(218, 168, 102, 160), width=2)
    canvas = Image.alpha_composite(canvas, aura)
    canvas = Image.alpha_composite(canvas, ring)
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def clean_white_bg_enemy(im: Image.Image) -> Image.Image:
    """清除纯白底生成敌兵的外围与内部封闭白洞（含抗锯齿去白边）。"""
    src = im.convert("RGBA")
    w, h = src.size
    px = src.load()

    # 采样四角确认背景基色（纯白/极浅灰白）
    corners = [px[4, 4][:3], px[w - 5, 4][:3], px[4, h - 5][:3], px[w - 5, h - 5][:3]]
    bg_r = sum(c[0] for c in corners) / 4.0
    bg_g = sum(c[1] for c in corners) / 4.0
    bg_b = sum(c[2] for c in corners) / 4.0

    def is_bg(r: int, g: int, b: int, thresh: float) -> bool:
        sat = max(r, g, b) - min(r, g, b)
        dist = abs(r - bg_r) + abs(g - bg_g) + abs(b - bg_b)
        return dist <= thresh and sat <= 24 and min(r, g, b) >= 218

    # 1. 四边泛洪清除外部背景
    visited = [[False] * w for _ in range(h)]
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg(*px[x, y][:3], 55):
                visited[y][x] = True
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if not visited[y][x] and is_bg(*px[x, y][:3], 55):
                visited[y][x] = True
                q.append((x, y))
    while q:
        x, y = q.popleft()
        px[x, y] = (0, 0, 0, 0)
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx]:
                if is_bg(*px[nx, ny][:3], 55):
                    visited[ny][nx] = True
                    q.append((nx, ny))

    # 2. 清除内部封闭纯白空洞（弓弦内侧、双腿间、马腿间、盾与手间）
    seen_in = [[False] * w for _ in range(h)]
    for sy in range(h):
        for sx in range(w):
            if seen_in[sy][sx] or px[sx, sy][3] == 0:
                continue
            if not is_bg(*px[sx, sy][:3], 42):
                continue
            iq = deque([(sx, sy)])
            seen_in[sy][sx] = True
            comp = []
            while iq:
                x, y = iq.popleft()
                comp.append((x, y))
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h and not seen_in[ny][nx] and px[nx, ny][3] > 0:
                        if is_bg(*px[nx, ny][:3], 42):
                            seen_in[ny][nx] = True
                            iq.append((nx, ny))
            if len(comp) >= 24:
                for x, y in comp:
                    px[x, y] = (0, 0, 0, 0)

    # 3. 边缘 2 轮去白毛边（对紧邻透明且偏亮的抗锯齿边缘做软透明）
    for _ in range(2):
        edits = []
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                r, g, b, a = px[x, y]
                if a <= 20:
                    continue
                if (px[x - 1, y][3] <= 20 or px[x + 1, y][3] <= 20 or px[x, y - 1][3] <= 20 or px[x, y + 1][3] <= 20):
                    lum = (r + g + b) / 3.0
                    sat = max(r, g, b) - min(r, g, b)
                    if lum > 224 and sat < 26:
                        edits.append((x, y, (0, 0, 0, 0)))
                    elif lum > 195 and sat < 30:
                        edits.append((x, y, (int(r * 0.72), int(g * 0.72), int(b * 0.72), int(a * 0.55))))
        for x, y, val in edits:
            px[x, y] = val

    return src


def compose_enemy_768(cleaned_enemy: Image.Image, enemy_id: str) -> Image.Image:
    """将无底座敌兵按脚底居中对齐到 768×768，锚点对齐 (360, 660)。"""
    bbox = cleaned_enemy.getbbox()
    if not bbox:
        return Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    crop = cleaned_enemy.crop(bbox)
    cw, ch = crop.size
    # 骑兵宽一些、精锐高大些、普通小兵适中
    target_h = 620.0 if enemy_id == "elite" else 560.0 if enemy_id == "cavalry" else 590.0
    max_w = 700.0 if enemy_id == "cavalry" else 650.0
    scale = min(target_h / max(1, ch), max_w / max(1, cw))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.LANCZOS)

    # 测量脚部横向重心（底部 12% 区域）对齐 x=360，脚底对齐 y=704
    rpx = resized.load()
    foot_xs = []
    for y in range(max(0, nh - max(10, int(nh * 0.12))), nh):
        for x in range(nw):
            if rpx[x, y][3] > 100:
                foot_xs.append(x)
    foot_cx = (min(foot_xs) + max(foot_xs)) * 0.5 if foot_xs else nw * 0.5
    ox = int(round(360.0 - foot_cx))
    ox = max(14, min(754 - nw, ox))
    oy = int(round(704.0 - nh))

    canvas = Image.new("RGBA", (768, 768), (0, 0, 0, 0))
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def strip_pedestal_for_enemy(im: Image.Image, enemy_id: str) -> Image.Image:
    """清除素材包敌兵的内部宣纸白洞并剥离底部木质圆台，使其与其他无底座敌兵一致。"""
    cleaned = clean_parchment_holes_and_fringe(im, "enemy_pack")
    extra = 12 if enemy_id == "healer" else 4
    return strip_wooden_pedestal(cleaned, extra)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--zip", type=Path, default=DEFAULT_ZIP)
    parser.add_argument("--enemies-dir", type=Path, default=None)
    parser.add_argument("--qa-dir", type=Path, default=None)
    args = parser.parse_args()

    CHARS_OUT.mkdir(parents=True, exist_ok=True)
    BOSSES_OUT.mkdir(parents=True, exist_ok=True)
    ENEMIES_OUT.mkdir(parents=True, exist_ok=True)

    cleaned_generals: dict[str, Image.Image] = {}
    pack_enemies: dict[str, Image.Image] = {}
    with zipfile.ZipFile(args.zip) as z:
        for raw_id, target_id in sorted(NAME_MAP.items()):
            member = f"junshi_ui_handoff_pack/sprites/generals/general_{raw_id}.png"
            raw_im = Image.open(io.BytesIO(z.read(member))).convert("RGBA")
            cleaned = clean_parchment_holes_and_fringe(raw_im, target_id)
            cleaned_generals[target_id] = cleaned
            out_768 = compose_general_768(cleaned)
            out_768.save(CHARS_OUT / f"{target_id}.png", "PNG", optimize=True)

        # 备选素材包敌兵（去木座后供 healer 及无独立原画的兵种兜底）
        pack_fallback_map = {
            "healer": "junshi_ui_handoff_pack/sprites/enemies/enemy_yellow_priest.png",
            "cavalry": "junshi_ui_handoff_pack/sprites/enemies/enemy_yellow_boss.png",
            "infantry": "junshi_ui_handoff_pack/sprites/enemies/enemy_yellow_infantry.png",
            "archer": "junshi_ui_handoff_pack/sprites/enemies/enemy_yellow_archer.png",
        }
        for eid, member in pack_fallback_map.items():
            if member in z.namelist():
                pack_enemies[eid] = Image.open(io.BytesIO(z.read(member))).convert("RGBA")

    for boss_id in BOSS_IDS:
        boss_768 = build_boss_from_general(cleaned_generals[boss_id], boss_id)
        boss_768.save(BOSSES_OUT / f"{boss_id}.png", "PNG", optimize=True)

    enemies_written = []
    for enemy_id in ("infantry", "shield", "cavalry", "archer", "elite", "healer"):
        candidates = list(args.enemies_dir.glob(f"{enemy_id}.*")) if (args.enemies_dir and args.enemies_dir.exists()) else []
        if candidates:
            raw_e = Image.open(candidates[0]).convert("RGBA")
            cleaned_e = clean_white_bg_enemy(raw_e)
        elif enemy_id in pack_enemies:
            cleaned_e = strip_pedestal_for_enemy(pack_enemies[enemy_id], enemy_id)
        else:
            continue
        out_e = compose_enemy_768(cleaned_e, enemy_id)
        out_e.save(ENEMIES_OUT / f"{enemy_id}.png", "PNG", optimize=True)
        enemies_written.append(enemy_id)

    if args.qa_dir:
        args.qa_dir.mkdir(parents=True, exist_ok=True)
        # 25 武将清洗后质检拼图
        cell = 260
        g_sheet = Image.new("RGB", (cell * 5, (cell + 24) * 5), (91, 115, 88))
        gd = ImageDraw.Draw(g_sheet)
        for idx, tid in enumerate(sorted(NAME_MAP.values())):
            im = Image.open(CHARS_OUT / f"{tid}.png").convert("RGBA").resize((cell, cell), Image.LANCZOS)
            r, c = divmod(idx, 5)
            ox, oy = c * cell, r * (cell + 24)
            gd.rectangle([ox, oy, ox + cell - 1, oy + cell - 1], outline=(50, 70, 50))
            by = oy + int(738 / 768.0 * cell)
            gd.line([ox, by, ox + cell - 1, by], fill=(220, 90, 80), width=1)
            g_sheet.paste(im, (ox, oy), im)
            gd.rectangle([ox, oy + cell, ox + cell - 1, oy + cell + 23], fill=(32, 46, 36))
            gd.text((ox + 6, oy + cell + 4), tid, fill=(240, 236, 220))
        g_sheet.save(args.qa_dir / "generals_768_qa.png")

        # 8 Boss + 6 敌兵拼图
        bcell = 260
        cols = 4
        b_sheet = Image.new("RGB", (bcell * cols, (bcell + 24) * 4), (91, 115, 88))
        bd = ImageDraw.Draw(b_sheet)
        items = [("BOSS:" + b, BOSSES_OUT / f"{b}.png") for b in BOSS_IDS] + [
            ("ENEMY:" + e, ENEMIES_OUT / f"{e}.png") for e in enemies_written
        ]
        for idx, (label, path) in enumerate(items):
            im = Image.open(path).convert("RGBA").resize((bcell, bcell), Image.LANCZOS)
            r, c = divmod(idx, cols)
            ox, oy = c * bcell, r * (bcell + 24)
            bd.rectangle([ox, oy, ox + bcell - 1, oy + bcell - 1], outline=(50, 70, 50))
            b_sheet.paste(im, (ox, oy), im)
            bd.rectangle([ox, oy + bcell, ox + bcell - 1, oy + bcell + 23], fill=(32, 46, 36))
            bd.text((ox + 6, oy + bcell + 4), label, fill=(240, 236, 220))
        b_sheet.save(args.qa_dir / "bosses_and_enemies_768_qa.png")

    print(
        f"Generated {len(cleaned_generals)} generals, {len(BOSS_IDS)} bosses, {len(enemies_written)} enemies."
    )


if __name__ == "__main__":
    main()
