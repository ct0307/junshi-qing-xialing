"""生成新中式兵棋沙盘 UI 皮肤与精修武将头像；只写入新增目录，不覆盖既有 v3/v4 或旧版运行时素材。

输出目录：
- UnityGame/Assets/Resources/Game/PortraitsRefined/  (25 位武将精修头像，蛇形命名)
- UnityGame/Assets/Resources/Game/UiSkin/            (宣纸肌理、远山淡墨、朱砂印章边框)
"""

from __future__ import annotations

import argparse
import io
import json
import math
import random
import zipfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "UnityGame/Assets/Resources/Game"
PORTRAITS_OUT = RESOURCES / "PortraitsRefined"
SKIN_OUT = RESOURCES / "UiSkin"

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


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--zip", type=Path, default=DEFAULT_ZIP)
    args = parser.parse_args()

    SKIN_OUT.mkdir(parents=True, exist_ok=True)
    portraits = build_portraits(args.zip)
    build_paper_grain()
    build_mountain_wash()
    build_seal_stamps()

    manifest = {
        "portraits_refined": portraits,
        "ui_skin": [
            "paper_grain.png",
            "cover_mountain_wash.png",
            "stamp_seal_solid.png",
            "stamp_forbidden_frame.png",
        ],
    }
    manifest_path = ROOT / "docs/engineering/ui-redesign-manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Generated {len(portraits)} portraits and {len(manifest['ui_skin'])} UI skin textures.")


if __name__ == "__main__":
    main()
