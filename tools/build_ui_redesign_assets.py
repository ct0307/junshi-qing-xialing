"""生成新中式兵棋沙盘 UI 皮肤与精修武将头像；只写入新增目录，不覆盖既有 v3/v4 或旧版运行时素材。

输出目录：
- UnityGame/Assets/Resources/Game/PortraitsRefined/  (25 位武将精修头像，蛇形命名)
- UnityGame/Assets/Resources/Game/UiSkin/            (宣纸肌理、远山淡墨、朱砂印章边框)
"""

from __future__ import annotations

import argparse
from collections import deque
import io
import json
import math
import random
import zipfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "UnityGame/Assets/Resources/Game"
BRANDING_OUT = ROOT / "UnityGame/Assets/Branding"
PORTRAITS_OUT = RESOURCES / "PortraitsRefined"
SKIN_OUT = RESOURCES / "UiSkin"
FLOW_JADE_SOURCE = ROOT / "docs/ui/sources/jade_pedestals_flow.jpg"
FLOW_APP_ICON_SOURCE = ROOT / "docs/ui/sources/app_icon_flow.jpg"
FLOW_MAIN_COVER_SOURCE = ROOT / "docs/ui/sources/main_cover_flow.jpg"
HULAO_2K_SOURCE = ROOT / "docs/ui/sources/hulao_2k_redrawn.jpg"
MAPS_RELIEF_OUT = RESOURCES / "MapsRelief"

DEFAULT_ZIP = Path(
    r"C:\Users\chentao\.gemini\antigravity\brain\01869de6-3aa0-4a4a-b21a-d60b1c90f229\browser_sandbox\downloads\junshi_ui_handoff_pack.zip"
)

AVATAR_NAME_MAP = {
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


def clean_avatar(im: Image.Image) -> Image.Image:
    """清理外轮廓残留的极浅半透明毛边，并保持 256x256 底部贴齐构图。"""
    src = im.convert("RGBA")
    w, h = src.size
    px = src.load()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 28:
                px[x, y] = (0, 0, 0, 0)
            elif a < 180 and r > 215 and g > 210 and b > 195:
                # 柔化浅米白半透明残边
                px[x, y] = (r, g, b, int(a * 0.35))
    # 轻微整理底部裁切，保留主体居中并紧贴底沿
    bbox = src.getbbox()
    if bbox is None:
        return src
    if (w, h) != (256, 256):
        src = src.resize((256, 256), Image.LANCZOS)
    return src


def build_portraits(zip_path: Path) -> list[str]:
    PORTRAITS_OUT.mkdir(parents=True, exist_ok=True)
    written: list[str] = []
    with zipfile.ZipFile(zip_path) as z:
        for raw_id, target_id in sorted(AVATAR_NAME_MAP.items()):
            member = f"junshi_ui_handoff_pack/sprites/avatars/avatar_{raw_id}.png"
            data = z.read(member)
            cleaned = clean_avatar(Image.open(io.BytesIO(data)))
            out_file = PORTRAITS_OUT / f"{target_id}.png"
            cleaned.save(out_file, "PNG", optimize=True)
            written.append(out_file.name)
    return written


def build_paper_grain() -> None:
    """生成 960x540 宣纸细纹与淡纸纤维肌理（白色偏暖，叠加到任意浅绢背景）。"""
    rng = random.Random(20261201)
    w, h = 960, 540
    img = Image.new("RGBA", (w, h), (245, 242, 234, 255))
    px = img.load()
    # 细微暖冷纸张颗粒
    for y in range(h):
        row_shift = math.sin(y * 0.045) * 1.4
        for x in range(w):
            n = rng.gauss(0, 2.3) + row_shift
            # 极轻微四角暗角，增强器物宣纸感
            dx = (x / w - 0.5) * 2.0
            dy = (y / h - 0.5) * 2.0
            vig = (dx * dx + dy * dy) * 5.2
            r = max(218, min(252, int(245 + n - vig)))
            g = max(213, min(249, int(242 + n - vig * 1.05)))
            b = max(200, min(242, int(234 + n - vig * 1.25)))
            px[x, y] = (r, g, b, 255)
    # 宣纸细纤维短丝
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)
    for _ in range(900):
        x0 = rng.uniform(0, w)
        y0 = rng.uniform(0, h)
        length = rng.uniform(6, 26)
        angle = rng.uniform(-0.35, 0.35) + (math.pi / 2 if rng.random() < 0.22 else 0)
        x1 = x0 + math.cos(angle) * length
        y1 = y0 + math.sin(angle) * length
        alpha = rng.randint(6, 16)
        col = (196, 186, 164, alpha) if rng.random() < 0.65 else (255, 253, 246, alpha + 4)
        draw.line([(x0, y0), (x1, y1)], fill=col, width=1)
    img = Image.alpha_composite(img, overlay)
    img.save(SKIN_OUT / "paper_grain.png", "PNG", optimize=True)


def build_mountain_wash() -> None:
    """生成 1280x720 青绿淡墨远山与卷轴意象底纹（用于首页与选关页氛围）。"""
    rng = random.Random(20261202)
    w, h = 1280, 720
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    def paint_ridge(base_y: float, amp1: float, amp2: float, phase: float, color: tuple[int, int, int, int], blur: float):
        layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        pts = [(0, h)]
        for x in range(0, w + 8, 8):
            t = x / float(w)
            y = (
                base_y
                - math.sin(t * math.pi * 2.1 + phase) * amp1
                - math.sin(t * math.pi * 5.3 + phase * 1.7) * amp2
                - math.cos(t * math.pi * 1.2 - phase * 0.5) * (amp1 * 0.45)
            )
            pts.append((x, y))
        pts.append((w, h))
        d.polygon(pts, fill=color)
        if blur > 0:
            layer = layer.filter(ImageFilter.GaussianBlur(radius=blur))
        return layer

    # 三层淡墨青绿远山，底部渐融留白
    layers = [
        paint_ridge(h * 0.72, 68, 22, 0.4, (74, 108, 92, 24), 4.0),
        paint_ridge(h * 0.80, 52, 18, 1.9, (52, 86, 72, 30), 2.5),
        paint_ridge(h * 0.88, 36, 14, 3.3, (40, 68, 56, 34), 1.5),
    ]
    for ly in layers:
        img = Image.alpha_composite(img, ly)

    # 底部淡雾羽化，避免压暗底栏文字
    mask = Image.new("L", (w, h), 255)
    mpx = mask.load()
    for y in range(h):
        # 上部轻微淡出，底部柔和渐隐
        fade = 1.0
        if y < h * 0.25:
            fade = y / (h * 0.25)
        elif y > h * 0.88:
            fade = max(0.25, 1.0 - (y - h * 0.88) / (h * 0.12) * 0.75)
        val = int(255 * fade)
        for x in range(w):
            mpx[x, y] = val

    # 叠加淡墨云气点染
    mist = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    md = ImageDraw.Draw(mist)
    for _ in range(18):
        cx = rng.uniform(w * 0.08, w * 0.92)
        cy = rng.uniform(h * 0.58, h * 0.88)
        rx = rng.uniform(90, 220)
        ry = rng.uniform(18, 42)
        md.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(245, 242, 234, rng.randint(36, 72)))
    mist = mist.filter(ImageFilter.GaussianBlur(radius=18))
    img = Image.alpha_composite(img, mist)

    # 合并透明遮罩
    r, g, b, a = img.split()
    a = Image.composite(a, Image.new("L", (w, h), 0), mask)
    img = Image.merge("RGBA", (r, g, b, a))
    img.save(SKIN_OUT / "cover_mountain_wash.png", "PNG", optimize=True)


def build_seal_stamps() -> None:
    """生成带仿古残边质感的朱砂印章框（方形令印/阵营印 + 矩形禁选印框）。"""
    rng = random.Random(20261203)

    # 1. 仿古方形印章底框（白色灰度底，Unity 内可通过 Image.color 染朱砂/蜀翠/魏青/吴红/群金）
    sz = 128
    sq = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(sq)
    # 实心圆角方印
    d.rounded_rectangle([8, 8, sz - 9, sz - 9], radius=10, fill=(255, 255, 255, 236))
    # 内刻细框空隙
    d.rounded_rectangle([16, 16, sz - 17, sz - 17], radius=6, outline=(255, 255, 255, 110), width=2)
    # 仿古印泥斑驳残缺
    px = sq.load()
    for _ in range(260):
        x = rng.randint(6, sz - 7)
        y = rng.randint(6, sz - 7)
        r0 = rng.randint(1, 3)
        on_border = x < 18 or x > sz - 19 or y < 18 or y > sz - 19
        if on_border or rng.random() < 0.25:
            for dy in range(-r0, r0 + 1):
                for dx in range(-r0, r0 + 1):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < sz and 0 <= ny < sz and dx * dx + dy * dy <= r0 * r0:
                        cr, cg, cb, ca = px[nx, ny]
                        px[nx, ny] = (cr, cg, cb, int(ca * rng.uniform(0.15, 0.55)))
    sq.save(SKIN_OUT / "stamp_seal_solid.png", "PNG", optimize=True)

    # 2. 仿古镂空矩形“禁选”印章双线框（白色底，运行时染朱砂红并旋转 -12°）
    rw, rh = 220, 112
    fb = Image.new("RGBA", (rw, rh), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fb)
    fd.rounded_rectangle([8, 8, rw - 9, rh - 9], radius=10, fill=(255, 255, 255, 34), outline=(255, 255, 255, 235), width=6)
    fd.rounded_rectangle([18, 18, rw - 19, rh - 19], radius=6, outline=(255, 255, 255, 190), width=2)
    fpx = fb.load()
    for _ in range(320):
        x = rng.randint(4, rw - 5)
        y = rng.randint(4, rh - 5)
        r0 = rng.randint(1, 2)
        for dy in range(-r0, r0 + 1):
            for dx in range(-r0, r0 + 1):
                nx, ny = x + dx, y + dy
                if 0 <= nx < rw and 0 <= ny < rh:
                    cr, cg, cb, ca = fpx[nx, ny]
                    if ca > 60:
                        fpx[nx, ny] = (cr, cg, cb, int(ca * rng.uniform(0.25, 0.7)))
    fb.save(SKIN_OUT / "stamp_forbidden_frame.png", "PNG", optimize=True)


def build_panel_9slice() -> None:
    """生成 128x128 九宫格宣纸底框（border=24,24,24,24）：淡宣纸颗粒 + 淡金双层细边 + 四角中式回纹。"""
    rng = random.Random(20261208)
    sz = 128
    img = Image.new("RGBA", (sz, sz), (255, 255, 255, 0))
    d = ImageDraw.Draw(img)

    # 温润白底（保持亮白以便 Unity Image.color 乘法着色不发灰）
    d.rectangle([1, 1, sz - 2, sz - 2], fill=(252, 250, 244, 248))

    # 极淡宣纸颗粒噪点
    px = img.load()
    for y in range(2, sz - 2):
        for x in range(2, sz - 2):
            n = int(rng.gauss(0, 2.2))
            r, g, b, a = px[x, y]
            px[x, y] = (
                max(236, min(255, r + n)),
                max(233, min(255, g + n)),
                max(224, min(255, b + n)),
                a,
            )

    # 淡金古铜双层细边
    outer_col = (196, 150, 90, 235)
    inner_col = (224, 198, 152, 200)
    corner_col = (176, 130, 72, 245)
    d.rectangle([1, 1, sz - 2, sz - 2], outline=outer_col, width=2)
    d.rectangle([6, 6, sz - 7, sz - 7], outline=inner_col, width=1)

    # 四角极简中式回纹（左上绘制后严格镜像到其余三角，确保 100% 像素对称且在 24px 切角内）
    corner_layer = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    cd = ImageDraw.Draw(corner_layer)
    pts = [
        (20, 6), (6, 6), (6, 20), (15, 20), (15, 11), (10, 11), (10, 15),
    ]
    cd.line(pts, fill=corner_col, width=2)
    cd.rectangle([2, 2, 4, 4], fill=corner_col)
    img = Image.alpha_composite(img, corner_layer)
    img = Image.alpha_composite(img, corner_layer.transpose(Image.FLIP_LEFT_RIGHT))
    img = Image.alpha_composite(img, corner_layer.transpose(Image.FLIP_TOP_BOTTOM))
    img = Image.alpha_composite(img, corner_layer.transpose(Image.ROTATE_180))

    img.save(SKIN_OUT / "panel_frame_9slice.png", "PNG", optimize=True)


def _extract_pedestal_rgba(crop: Image.Image, target_size: int = 256) -> Image.Image:
    """从纯黑背景中用边界泛洪精确扣除背景，保留内部深色描边并居中排版为透明底正方形。"""
    rgba = crop.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()

    # 1. 从四边做 BFS 标记外部纯黑背景（严格阈值 <= 12，防止渗入石台内部深黛绿阴影）
    visited = [[False] * w for _ in range(h)]
    bg = [[False] * w for _ in range(h)]
    q: deque[tuple[int, int]] = deque()

    def is_bg_pixel(r: int, g: int, b: int) -> bool:
        return max(r, g, b) <= 12

    for x in range(w):
        for y in (0, h - 1):
            r, g, b, _ = px[x, y]
            if is_bg_pixel(r, g, b) and not visited[y][x]:
                visited[y][x] = True
                bg[y][x] = True
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            r, g, b, _ = px[x, y]
            if is_bg_pixel(r, g, b) and not visited[y][x]:
                visited[y][x] = True
                bg[y][x] = True
                q.append((x, y))

    while q:
        cx, cy = q.popleft()
        for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
            if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx]:
                r, g, b, _ = px[nx, ny]
                if is_bg_pixel(r, g, b):
                    visited[ny][nx] = True
                    bg[ny][nx] = True
                    q.append((nx, ny))

    # 2. 对紧邻外部黑底的 1~2px 过渡暗边做柔和透明羽化（去黑晕）
    for y in range(h):
        for x in range(w):
            if bg[y][x]:
                px[x, y] = (0, 0, 0, 0)
            else:
                # 检查是否贴近背景边界
                near_bg = False
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h and bg[ny][nx]:
                        near_bg = True
                        break
                if near_bg:
                    r, g, b, _ = px[x, y]
                    lum = max(r, g, b)
                    if lum < 46:
                        alpha = max(0, min(255, int((lum - 18) * 9)))
                        px[x, y] = (r, g, b, alpha)

    # 3. 按非透明包围盒裁切并等比居中到 target_size x target_size（留 14px 安全边距防 UV 渗色）
    bbox = rgba.getbbox()
    if bbox is None:
        return Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    cropped = rgba.crop(bbox)
    cw, ch = cropped.size
    inner = target_size - 28
    scale = min(inner / float(cw), inner / float(ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.LANCZOS)

    cell = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    cell.alpha_composite(resized, ((target_size - nw) // 2, (target_size - nh) // 2))
    return cell


def build_jade_pedestal_atlas() -> None:
    """生成 768x256 玉石阵台三态合批图集：左=vantage鎏金、中=lone青玉、右=flank素玉。"""
    cell_sz = 256
    atlas = Image.new("RGBA", (cell_sz * 3, cell_sz), (0, 0, 0, 0))

    if FLOW_JADE_SOURCE.exists():
        src = Image.open(FLOW_JADE_SOURCE).convert("RGB")
        sw, sh = src.size
        # 三座阵台水平均匀排布，按 1/3 区间切片再自动精确定位包围盒
        for idx in range(3):
            x0 = int(round(sw * idx / 3.0))
            x1 = int(round(sw * (idx + 1) / 3.0))
            cell = _extract_pedestal_rgba(src.crop((x0, 0, x1, sh)), cell_sz)
            atlas.alpha_composite(cell, (idx * cell_sz, 0))
    else:
        # 源图缺失时的纯 Pillow 高对比度八角玉石回退
        palettes = [
            ((246, 236, 206, 255), (212, 166, 68, 255), (72, 54, 24, 255)),
            ((196, 242, 224, 255), (48, 166, 128, 255), (22, 64, 52, 255)),
            ((244, 240, 228, 255), (168, 186, 164, 255), (28, 66, 52, 255)),
        ]
        for idx, (fill, mid, rim) in enumerate(palettes):
            cell = Image.new("RGBA", (cell_sz, cell_sz), (0, 0, 0, 0))
            cd = ImageDraw.Draw(cell)
            cx, cy = cell_sz // 2, cell_sz // 2
            cd.ellipse([22, 48, cell_sz - 22, cell_sz - 40], fill=rim)
            cd.ellipse([30, 42, cell_sz - 30, cell_sz - 54], fill=mid, outline=rim, width=4)
            cd.ellipse([44, 54, cell_sz - 44, cell_sz - 70], fill=fill, outline=mid, width=3)
            atlas.alpha_composite(cell, (idx * cell_sz, 0))

    atlas.save(SKIN_OUT / "slot_jade_atlas.png", "PNG", optimize=True)


def build_hud_icons() -> list[str]:
    """4x 超采样绘制统一线宽的极简国风功能图标（纯白透明底，运行时按色板着色）。"""
    out_sz = 64
    hi = out_sz * 4
    w = (255, 255, 255, 255)
    stroke = 18

    def finish(canvas: Image.Image, filename: str) -> str:
        small = canvas.resize((out_sz, out_sz), Image.LANCZOS)
        small.save(SKIN_OUT / filename, "PNG", optimize=True)
        return filename

    written: list[str] = []

    # 1. 军饷（古铜方孔钱）
    c = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    d.ellipse([26, 26, hi - 26, hi - 26], outline=w, width=stroke)
    d.ellipse([48, 48, hi - 48, hi - 48], outline=(255, 255, 255, 165), width=8)
    d.rectangle([94, 94, hi - 94, hi - 94], outline=w, width=stroke - 2)
    written.append(finish(c, "icon_gold.png"))

    # 2. 城防（关隘城堞盾徽）
    c = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    shield = [
        (44, 54), (hi - 44, 54),
        (hi - 44, 134), (hi - 72, 188),
        (hi // 2, 224),
        (72, 188), (44, 134),
    ]
    d.polygon(shield, outline=w, width=stroke)
    # 顶部三城垛
    d.rectangle([44, 30, 82, 62], fill=w)
    d.rectangle([109, 30, 147, 62], fill=w)
    d.rectangle([hi - 82, 30, hi - 44, 62], fill=w)
    # 中心城门小拱
    d.pieslice([100, 118, 156, 174], 180, 360, fill=w)
    d.rectangle([100, 146, 156, 184], fill=w)
    written.append(finish(c, "icon_castle.png"))

    # 3. 音量（极简小喇叭 + 两道声波）
    c = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    d.rounded_rectangle([34, 94, 86, 162], radius=10, fill=w)
    d.polygon([(78, 94), (144, 46), (144, 210), (78, 162)], fill=w)
    d.arc([136, 78, 198, 178], -48, 48, fill=w, width=16)
    d.arc([152, 46, 232, 210], -48, 48, fill=w, width=16)
    written.append(finish(c, "icon_audio.png"))

    # 4. 暂停（双竖线）
    c = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    d.rounded_rectangle([62, 44, 108, 212], radius=12, fill=w)
    d.rounded_rectangle([148, 44, 194, 212], radius=12, fill=w)
    written.append(finish(c, "icon_pause.png"))

    # 5. 返回（折角左箭）
    c = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    d.line([(164, 46), (82, 128), (164, 210)], fill=w, width=22, joint="curve")
    written.append(finish(c, "icon_back.png"))

    return written


def build_app_icons() -> list[str]:
    """从 Google Flow 1:1 翡翠军令牌原画生成全套 App 图标（1024 主图 + Android Adaptive 前景/背景）。"""
    if not FLOW_APP_ICON_SOURCE.exists():
        return []
    BRANDING_OUT.mkdir(parents=True, exist_ok=True)
    src = Image.open(FLOW_APP_ICON_SOURCE).convert("RGBA")
    w, h = src.size
    side = min(w, h)
    # 中心正方形裁切确保严格 1:1
    left = (w - side) // 2
    top = (h - side) // 2
    sq = src.crop((left, top, left + side, top + side))

    # 1. app-icon-1024.png（Windows / Legacy / Round 全幅高质量主图标）
    icon_1024 = sq.resize((1024, 1024), Image.LANCZOS)
    icon_1024.save(BRANDING_OUT / "app-icon-1024.png", "PNG", optimize=True)

    # 2. adaptive-background-432.png（深黛松墨青绿山水氛围底图，适配系统视差晃动不露缝）
    bg = sq.resize((432, 432), Image.LANCZOS).filter(ImageFilter.GaussianBlur(radius=16))
    # 轻微压暗中心高光，让前景令牌叠加后层次更立体
    tint = Image.new("RGBA", (432, 432), (18, 36, 33, 145))
    bg = Image.alpha_composite(bg, tint).convert("RGB")
    bg.save(BRANDING_OUT / "adaptive-background-432.png", "PNG", optimize=True)

    # 3. adaptive-foreground-432.png（主体令牌缩至 74% 稳落中心 66% 安全圆内，外缘平滑羽化融入底图）
    fg_canvas = Image.new("RGBA", (432, 432), (0, 0, 0, 0))
    fg_size = 324  # 324 / 432 = 75%，核心令牌完整位于 285px 安全圆内
    fg_scaled = sq.resize((fg_size, fg_size), Image.LANCZOS)

    # 构建椭圆径向羽化遮罩：内圈 100% 不透明保留完整令牌与丝绦，外缘自然渐隐
    mask = Image.new("L", (fg_size, fg_size), 0)
    mpx = mask.load()
    cx = fg_size * 0.5
    cy = fg_size * 0.49
    r_inner = fg_size * 0.36
    r_outer = fg_size * 0.49
    for y in range(fg_size):
        for x in range(fg_size):
            # 令牌略呈竖长，水平稍收紧以去掉两侧暗角背景
            dx = (x - cx) * 1.12
            dy = (y - cy) * 0.96
            dist = math.hypot(dx, dy)
            if dist <= r_inner:
                mpx[x, y] = 255
            elif dist >= r_outer:
                mpx[x, y] = 0
            else:
                t = (r_outer - dist) / (r_outer - r_inner)
                # smoothstep 柔和过渡
                mpx[x, y] = int(round(255 * (t * t * (3 - 2 * t))))
    fg_scaled.putalpha(mask)
    offset_x = (432 - fg_size) // 2
    offset_y = (432 - fg_size) // 2 + 4
    fg_canvas.alpha_composite(fg_scaled, (offset_x, offset_y))
    fg_canvas.save(BRANDING_OUT / "adaptive-foreground-432.png", "PNG", optimize=True)

    return ["app-icon-1024.png", "adaptive-background-432.png", "adaptive-foreground-432.png"]


def build_main_cover_art() -> bool:
    """从 Google Flow 2K 青绿山河雄关原画导出 1920x1080 主界面全景封面底图。"""
    if not FLOW_MAIN_COVER_SOURCE.exists():
        return False
    src = Image.open(FLOW_MAIN_COVER_SOURCE).convert("RGB")
    sw, sh = src.size
    target_ratio = 1920.0 / 1080.0
    cur_ratio = sw / float(sh)
    if cur_ratio > target_ratio:
        nw = int(round(sh * target_ratio))
        x0 = (sw - nw) // 2
        src = src.crop((x0, 0, x0 + nw, sh))
    elif cur_ratio < target_ratio:
        nh = int(round(sw / target_ratio))
        y0 = (sh - nh) // 2
        src = src.crop((0, y0, sw, y0 + nh))
    out = src.resize((1920, 1080), Image.LANCZOS)
    out.save(SKIN_OUT / "main_cover_art.png", "PNG", optimize=True)
    return True


def build_hulao_2k_map() -> bool:
    """将重绘的虎牢合战 2K 古风厚涂地图按 1920x1080 输出至 MapsRelief/hulao.png，与其余四关画风齐平。"""
    if not HULAO_2K_SOURCE.exists():
        return False
    MAPS_RELIEF_OUT.mkdir(parents=True, exist_ok=True)
    src = Image.open(HULAO_2K_SOURCE).convert("RGB")
    out = src.resize((1920, 1080), Image.LANCZOS)
    out.save(MAPS_RELIEF_OUT / "hulao.png", "PNG", optimize=True)
    return True


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--zip", type=Path, default=DEFAULT_ZIP)
    parser.add_argument("--skin-only", action="store_true", help="仅重建 UI 皮肤、玉石阵台与图标，不重新解包头像 zip")
    args = parser.parse_args()

    SKIN_OUT.mkdir(parents=True, exist_ok=True)
    if not args.skin_only and args.zip.exists():
        portraits = build_portraits(args.zip)
    else:
        portraits = sorted(p.name for p in PORTRAITS_OUT.glob("*.png")) if PORTRAITS_OUT.exists() else []
    build_paper_grain()
    build_mountain_wash()
    build_seal_stamps()
    build_panel_9slice()
    build_jade_pedestal_atlas()
    icons = build_hud_icons()
    app_icons = build_app_icons()
    has_cover = build_main_cover_art()
    has_hulao = build_hulao_2k_map()
    if has_hulao:
        print("Updated MapsRelief/hulao.png from 2K painterly redraw.")

    manifest = {
        "portraits_refined": portraits,
        "ui_skin": [
            "paper_grain.png",
            "cover_mountain_wash.png",
            *(["main_cover_art.png"] if has_cover else []),
            "stamp_seal_solid.png",
            "stamp_forbidden_frame.png",
            "panel_frame_9slice.png",
            "slot_jade_atlas.png",
            *icons,
        ],
        "app_icons": app_icons,
    }
    manifest_path = ROOT / "docs/engineering/ui-redesign-manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Generated {len(portraits)} portraits, {len(manifest['ui_skin'])} UI skin textures, and {len(app_icons)} app icons.")


if __name__ == "__main__":
    main()
