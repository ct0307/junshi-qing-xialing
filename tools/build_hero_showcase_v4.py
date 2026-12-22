"""核心 16 名将市场化高定立绘（V4.5 单将精绘优先，兼顾 2×2 拼图兼容）切图、高精度抠图与头像衍生管线。

输入目录：tools/hero_showcase_v4_raw/（绝不覆盖旧 tools/ui_commercial*_raw/）
优先读取单将独立 3:4 2K 原图（V4.5 推荐，纯净深松墨底 #0D1F21 + 电影级暖金逆光）：
  tools/hero_showcase_v4_raw/<hero_id>.jpg  (亦自动识别 .png / .webp)
若对应单将原图不存在，则回退检查旧版 2×2 拼图：
  hero_sheet_01_silver_white.jpg / hero_sheet_02_warlords.jpg /
  hero_sheet_03_strategists_beauties.jpg / hero_sheet_04_sovereigns_veterans.jpg

输出（全新独立目录，绝不覆盖旧 Characters / PortraitsRefined）：
- UnityGame/Assets/Resources/Game/HeroShowcase/<id>.png      (640×880 RGBA，透明抠图 + 底部 12% 柔和渐隐)
- UnityGame/Assets/Resources/Game/PortraitsShowcase/<id>.png (256×256 RGB，头部黄金裁切 + 统一深松墨微光暗底)
"""
from __future__ import annotations

import argparse
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/hero_showcase_v4_raw"
CHIBI_RAW_DIR = ROOT / "tools/battle_chibi_v4_raw"
CHIBI_BACKUP_DIR = ROOT / "tools/battle_chibi_v4_backup"
SHOWCASE_OUT = ROOT / "UnityGame/Assets/Resources/Game/HeroShowcase"
PORTRAIT_OUT = ROOT / "UnityGame/Assets/Resources/Game/PortraitsShowcase"
RELIEF_OUT = ROOT / "UnityGame/Assets/Resources/Game/CharactersRelief"

SHOWCASE_SIZE = (640, 880)
PORTRAIT_SIZE = (256, 256)
RELIEF_SIZE = (768, 768)
RELIEF_Y0 = 172
RELIEF_Y1 = 663

HERO_IDS = [
    # 第一批核心 16 将
    "zhuge_liang",
    "lv_bu",
    "zhao_yun",
    "diao_chan",
    "guan_yu",
    "zhou_yu",
    "sun_shangxiang",
    "cao_cao",
    "zhang_fei",
    "lu_xun",
    "ma_chao",
    "sima_yi",
    "huang_zhong",
    "guo_jia",
    "liu_bei",
    "sun_quan",
    # 第二批补齐全部剩余 11 位老画风将
    "xu_chu",
    "taishi_ci",
    "yuan_shao",
    "zhang_jiao",
    "lv_meng",
    "pang_tong",
    "xun_yu",
    "zhang_liao",
    "jiang_wei",
    "hua_tuo",
    "lu_su",
]

BATTLE_CHIBI_IDS = [
    "diao_chan",
    "lv_bu",
    "cao_cao",
    "lu_xun",
]

LEGACY_SHEET_SPECS = [
    ("hero_sheet_01_silver_white.jpg", "dark", ["zhuge_liang", "zhao_yun", "lu_xun", "ma_chao"]),
    ("hero_sheet_02_warlords.jpg", "light", ["guan_yu", "zhang_fei", "lv_bu", "cao_cao"]),
    ("hero_sheet_03_strategists_beauties.jpg", "light", ["zhou_yu", "diao_chan", "sun_shangxiang", "sima_yi"]),
    ("hero_sheet_04_sovereigns_veterans.jpg", "light", ["huang_zhong", "guo_jia", "liu_bei", "sun_quan"]),
]


def detect_bg_mode(arr: np.ndarray) -> str:
    """根据四边中位亮度自动识别暗底（深松墨）或浅底（暖灰白）。"""
    h, w, _ = arr.shape
    pad = max(8, min(h, w) // 48)
    border = np.concatenate(
        [
            arr[:pad, :, :].reshape(-1, 3),
            arr[-pad:, :, :].reshape(-1, 3),
            arr[:, :pad, :].reshape(-1, 3),
            arr[:, -pad:, :].reshape(-1, 3),
        ],
        axis=0,
    ).astype(np.float32)
    return "light" if float(np.median(border.mean(axis=1))) >= 128.0 else "dark"


def estimate_border_bg(arr: np.ndarray, mode: str) -> np.ndarray:
    """从四边窄带中稳健估算纯底 RGB（排除偶发触底的衣摆/武器）。"""
    h, w, _ = arr.shape
    pad = max(8, min(h, w) // 48)
    border_pixels = np.concatenate(
        [
            arr[:pad, :, :].reshape(-1, 3),
            arr[-pad:, :, :].reshape(-1, 3),
            arr[:, :pad, :].reshape(-1, 3),
            arr[:, -pad:, :].reshape(-1, 3),
        ],
        axis=0,
    ).astype(np.float32)

    lum = border_pixels.mean(axis=1)
    if mode == "light":
        keep = border_pixels[lum >= np.percentile(lum, 45)]
    else:
        keep = border_pixels[lum <= np.percentile(lum, 60)]
    if len(keep) == 0:
        keep = border_pixels
    return np.median(keep, axis=0).astype(np.float32)


def cutout_character(img: Image.Image, mode: str | None = None) -> Image.Image:
    """基于背景色偏判别 + 外缘/内部封闭纯底清除 + 抗锯齿去溢色，保护黑甲黑发并清除武器/羽翎围合空腔。"""
    rgb = np.array(img.convert("RGB"), dtype=np.float32)
    h, w, _ = rgb.shape
    if mode is None:
        mode = detect_bg_mode(rgb)
    bg = estimate_border_bg(rgb, mode)

    diff = rgb - bg[None, None, :]
    dist = np.sqrt(np.sum(diff * diff, axis=2))
    sat = rgb.max(axis=2) - rgb.min(axis=2)

    # 局部纹理梯度：背景高度平坦，盔甲/衣褶存在高频纹理
    gx = np.abs(np.diff(rgb, axis=1, prepend=rgb[:, :1, :])).max(axis=2)
    gy = np.abs(np.diff(rgb, axis=0, prepend=rgb[:1, :, :])).max(axis=2)
    grad = np.maximum(gx, gy)

    if mode == "light":
        bg_candidate = (dist <= 28.0) & (sat <= 34.0)
        inner_hole_candidate = (dist <= 16.0) & (sat <= 24.0) & (grad <= 10.0)
        soft_lo, soft_hi = 16.0, 44.0
    else:
        # 深松墨底 (#0D1F21) 具有明显青色偏 (G > R 且 B > R)，而玄铁甲/暖黑阴影偏中性暖灰
        bg_teal_bias = (bg[1] - bg[0] >= 6.0) and (bg[2] - bg[0] >= 6.0)
        if bg_teal_bias:
            is_teal_pixel = (rgb[:, :, 1] - rgb[:, :, 0] >= 5.0) & (rgb[:, :, 2] - rgb[:, :, 0] >= 5.0)
            bg_candidate = ((dist <= 14.0) | ((dist <= 22.0) & is_teal_pixel)) & (sat <= 36.0)
            inner_hole_candidate = (dist <= 15.0) & is_teal_pixel & (grad <= 8.0)
        else:
            bg_candidate = (dist <= 18.0) & (sat <= 30.0)
            inner_hole_candidate = (dist <= 12.0) & (sat <= 22.0) & (grad <= 8.0)
        soft_lo, soft_hi = 11.0, 34.0

    # 1. 移除与四边连通的外围纯底
    labeled, _ = ndimage.label(bg_candidate)
    border_labels = set(np.unique(labeled[0, :]).tolist())
    border_labels.update(np.unique(labeled[-1, :]).tolist())
    border_labels.update(np.unique(labeled[:, 0]).tolist())
    border_labels.update(np.unique(labeled[:, -1]).tolist())
    border_labels.discard(0)
    is_bg = np.isin(labeled, list(border_labels))

    # 2. 清除由雉鸡翎、长戟、衣袖围合形成的内部大块纯底封闭空腔（仅限大片极纯平滑背景）
    inner_mask = inner_hole_candidate & (~is_bg)
    in_labeled, in_count = ndimage.label(inner_mask)
    if in_count > 0:
        in_sizes = ndimage.sum(inner_mask, in_labeled, range(1, in_count + 1))
        min_hole_area = max(900.0, (h * w) * 0.00055)
        hole_ids = [idx + 1 for idx, sz in enumerate(in_sizes) if sz >= min_hole_area]
        if hole_ids:
            holes = np.isin(in_labeled, hole_ids)
            # 轻度向平滑背景色微扩 1px 吃净空腔内缘
            holes = ndimage.binary_dilation(holes, iterations=1) & bg_candidate
            is_bg = is_bg | holes

    # 3. 清理角落孤立碎点，保留主角色与武器/飘带
    fg_raw = ~is_bg
    fg_labeled, fg_count = ndimage.label(fg_raw)
    if fg_count > 1:
        sizes = ndimage.sum(fg_raw, fg_labeled, range(1, fg_count + 1))
        max_size = float(np.max(sizes)) if len(sizes) > 0 else 0.0
        keep_ids = [idx + 1 for idx, sz in enumerate(sizes) if sz >= max(64.0, max_size * 0.008)]
        is_bg = ~np.isin(fg_labeled, keep_ids)

    # 4. 仅在前景紧贴背景的 2px 边界做柔化抗锯齿，不侵蚀内部深甲
    edge_band = ndimage.binary_dilation(is_bg, iterations=2) & (~is_bg)
    alpha = np.where(is_bg, 0.0, 1.0).astype(np.float32)
    soft_a = np.clip((dist - soft_lo) / max(1.0, soft_hi - soft_lo), 0.0, 1.0)
    alpha = np.where(edge_band, np.minimum(alpha, soft_a), alpha)

    alpha_blur = ndimage.gaussian_filter(alpha, sigma=0.65)
    alpha = np.where(edge_band | ndimage.binary_dilation(edge_band, iterations=1), alpha_blur, alpha)
    alpha = np.where(is_bg & (alpha < 0.08), 0.0, alpha)

    # 5. 半透明边缘去底色溢色
    out_rgb = rgb.copy()
    semi = (alpha > 0.05) & (alpha < 0.96)
    if np.any(semi):
        a_s = np.maximum(alpha[semi], 0.28)[:, None]
        unmixed = (rgb[semi] - (1.0 - a_s) * bg[None, :]) / a_s
        out_rgb[semi] = np.clip(unmixed, 0.0, 255.0)

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


def find_alpha_bbox(rgba_img: Image.Image, alpha_thresh: int = 24) -> tuple[int, int, int, int]:
    arr = np.array(rgba_img, dtype=np.uint8)
    mask = arr[:, :, 3] >= alpha_thresh
    ys, xs = np.where(mask)
    if len(xs) == 0:
        return (0, 0, rgba_img.width, rgba_img.height)
    return (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)


def compose_showcase(cutout: Image.Image) -> Image.Image:
    """将抠好的人物居中排版为 640×880 七分身透明图，并在底部 12% 施加平滑渐隐。"""
    x0, y0, x1, y1 = find_alpha_bbox(cutout)
    cropped = cutout.crop((x0, y0, x1, y1))
    cw, ch = cropped.size
    tw, th = SHOWCASE_SIZE

    max_w = tw * 0.92
    max_h = th * 0.95
    scale = min(max_w / max(1, cw), max_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    px = (tw - nw) // 2
    py = max(int(th * 0.03), th - nh)
    canvas.paste(resized, (px, py), resized)

    arr = np.array(canvas, dtype=np.float32)
    fade_h = int(round(th * 0.12))
    y_start = th - fade_h
    t = np.linspace(0.0, 1.0, fade_h, dtype=np.float32)
    smooth = 1.0 - (t * t * (3.0 - 2.0 * t))
    arr[y_start:, :, 3] *= smooth[:, None]
    return Image.fromarray(np.clip(np.round(arr), 0, 255).astype(np.uint8), mode="RGBA")


def make_pine_ink_backdrop(size: int) -> np.ndarray:
    """生成统一古典深松墨放射微光底色（与名将录、战绩表、选将框完美融合）。"""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = size * 0.50
    cy = size * 0.42
    dist = np.sqrt(((xx - cx) / (size * 0.62)) ** 2 + ((yy - cy) / (size * 0.62)) ** 2)
    t = np.clip(dist, 0.0, 1.0)
    center_col = np.array([25.0, 54.0, 56.0], dtype=np.float32)
    edge_col = np.array([7.0, 21.0, 22.0], dtype=np.float32)
    bg = center_col[None, None, :] * (1.0 - t[:, :, None]) + edge_col[None, None, :] * t[:, :, None]
    bottom_t = np.clip((yy / size - 0.68) / 0.32, 0.0, 1.0)
    bg *= (1.0 - 0.28 * bottom_t)[:, :, None]
    return bg


def compose_portrait(cutout: Image.Image) -> Image.Image:
    """从七分身透明图中基于人脸肤色质心自动定位头肩部，生成 256×256 统一深松墨暗底高清肖像。"""
    x0, y0, x1, y1 = find_alpha_bbox(cutout)
    arr = np.array(cutout, dtype=np.uint8)
    bw = max(1, x1 - x0)
    bh = max(1, y1 - y0)

    # 在人物上半身 (顶部 34%) 中定位最紧凑、最靠近头部黄金位的人脸肤色块，彻底排除飘带/红袍误判
    top_y1 = min(y1, y0 + max(32, int(round(bh * 0.34))))
    patch_rgba = arr[y0:top_y1, x0:x1]
    r = patch_rgba[:, :, 0].astype(np.int16)
    g = patch_rgba[:, :, 1].astype(np.int16)
    b = patch_rgba[:, :, 2].astype(np.int16)
    al = patch_rgba[:, :, 3]
    # 严格排除半透明丝帛（要求高不透明 al > 235）且色度符合东方肤色
    skin = (al > 235) & (r > 135) & (g > 85) & (b > 58) & (r > g + 8) & (g > b + 4) & (r - b < 95)

    face_cx: float | None = None
    face_cy: float | None = None
    skin_labeled, skin_count = ndimage.label(skin)
    if skin_count > 0:
        best_score = -1.0
        min_area = max(120.0, (bw * bh) * 0.0018)
        for comp_id in range(1, skin_count + 1):
            f_ys, f_xs = np.where(skin_labeled == comp_id)
            area = float(len(f_xs))
            if area < min_area:
                continue
            cw_f = float(f_xs.max() - f_xs.min() + 1)
            ch_f = float(f_ys.max() - f_ys.min() + 1)
            fill_ratio = area / max(1.0, cw_f * ch_f)
            aspect = cw_f / max(1.0, ch_f)
            # 飘带/衣袖往往细长且填充度低；人脸呈近似椭圆（fill_ratio 高、宽高比适中）
            if fill_ratio < 0.32 or aspect < 0.38 or aspect > 2.1:
                continue
            cx_norm = float(f_xs.mean()) / max(1.0, float(bw))
            cy_norm = float(f_ys.mean()) / max(1.0, float(bh))
            # 越接近头部黄金中心 (cx≈0.50, cy≈0.16) 得分越高
            pos_weight = max(0.15, 1.0 - abs(cx_norm - 0.50) * 1.35 - abs(cy_norm - 0.16) * 2.2)
            score = area * (fill_ratio ** 1.5) * pos_weight
            if score > best_score:
                best_score = score
                face_cx = x0 + float(f_xs.mean())
                face_cy = y0 + float(f_ys.mean())

    if face_cx is None or face_cy is None:
        head_alpha = patch_rgba[:, :, 3].astype(np.float32)
        if head_alpha.sum() > 10.0:
            xs_local = np.arange(head_alpha.shape[1], dtype=np.float32)
            face_cx = x0 + float((head_alpha.sum(axis=0) * xs_local).sum() / head_alpha.sum())
        else:
            face_cx = (x0 + x1) * 0.5
        face_cy = y0 + bh * 0.18

    # 以人脸中心为核心取头肩胸方框（脸部略位于画面上 44% 黄金视觉点，且尽量不越过原图边界导致偏心）
    side = int(round(max(bh * 0.36, bw * 0.44)))
    side = max(160, min(side, max(cutout.width, cutout.height)))
    crop_x0 = int(round(face_cx - side * 0.50))
    crop_y0 = int(round(face_cy - side * 0.44))

    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    src_x0 = max(0, crop_x0)
    src_y0 = max(0, crop_y0)
    src_x1 = min(cutout.width, crop_x0 + side)
    src_y1 = min(cutout.height, crop_y0 + side)
    if src_x1 > src_x0 and src_y1 > src_y0:
        patch = cutout.crop((src_x0, src_y0, src_x1, src_y1))
        sq.paste(patch, (src_x0 - crop_x0, src_y0 - crop_y0), patch)

    fg_resized = sq.resize(PORTRAIT_SIZE, Image.Resampling.LANCZOS)
    fg_arr = np.array(fg_resized, dtype=np.float32)
    a = fg_arr[:, :, 3:4] / 255.0
    bg_arr = make_pine_ink_backdrop(PORTRAIT_SIZE[0])
    comp = fg_arr[:, :, :3] * a + bg_arr * (1.0 - a)
    return Image.fromarray(np.clip(np.round(comp), 0, 255).astype(np.uint8), mode="RGB")


def find_single_raw(hero_id: str, folder: Path = RAW_DIR) -> Path | None:
    for ext in (".jpg", ".jpeg", ".png", ".webp"):
        p = folder / f"{hero_id}{ext}"
        if p.exists():
            return p
    return None


def compose_battle_chibi(cutout: Image.Image) -> Image.Image:
    """将抠好的 4.5 头身全身战棋棋子精准对齐到 CharactersRelief 768×768 规范（y ∈ [172, 663]，水平居中）。"""
    x0, y0, x1, y1 = find_alpha_bbox(cutout)
    cropped = cutout.crop((x0, y0, x1, y1))
    cw, ch = cropped.size
    tw, th = RELIEF_SIZE
    target_h = RELIEF_Y1 - RELIEF_Y0 + 1  # 492px，与既有 44 将完全一致
    max_w = 640
    scale = min(max_w / max(1, cw), target_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    px = (tw - nw) // 2
    py = RELIEF_Y1 - nh + 1
    canvas.paste(resized, (px, py), resized)
    return canvas


def process_battle_chibis(allow_missing: bool) -> int:
    """将 tools/battle_chibi_v4_raw/ 中已就位的 4 张新战棋棋子抠图并安全备份后写入 CharactersRelief/。"""
    CHIBI_BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    processed = 0
    missing: list[str] = []
    for hero_id in BATTLE_CHIBI_IDS:
        src = find_single_raw(hero_id, CHIBI_RAW_DIR)
        if src is None:
            missing.append(hero_id)
            if allow_missing:
                print(f"SKIP_CHIBI: 尚未放置新战棋原图 {hero_id}")
            else:
                print(f"FAIL: 缺少新战棋原图 {CHIBI_RAW_DIR / (hero_id + '.jpg')}")
            continue
        dst = RELIEF_OUT / f"{hero_id}.png"
        bak = CHIBI_BACKUP_DIR / f"{hero_id}.png"
        if dst.exists() and not bak.exists():
            bak.write_bytes(dst.read_bytes())
            print(f"BACKUP: 已备份原战棋图 -> {bak.name}")
        img = Image.open(src).convert("RGB")
        cutout = cutout_character(img, mode=None)
        composed = compose_battle_chibi(cutout)
        composed.save(dst, format="PNG", optimize=True)
        processed += 1
        print(f"OK_CHIBI: {hero_id:15s} <- {src.name:24s} -> CharactersRelief/{hero_id}.png {RELIEF_SIZE}")
    if missing and not allow_missing:
        return 1
    print(f"DONE_CHIBI: 共升级 {processed} 位核心武将的战场精修棋子。")
    return 0


def fix_existing_relief_white_holes() -> int:
    """零生图秒修既有 CharactersRelief 中明显的惨白围合空洞（diao_chan/lv_bu）与 lu_xun 左侧孤立红噪点。"""
    CHIBI_BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    fixed = 0
    for hero_id in ("diao_chan", "lv_bu", "lu_xun"):
        dst = RELIEF_OUT / f"{hero_id}.png"
        if not dst.exists():
            continue
        bak = CHIBI_BACKUP_DIR / f"{hero_id}.png"
        if not bak.exists():
            bak.write_bytes(dst.read_bytes())
        im = Image.open(dst).convert("RGBA")
        arr = np.array(im, dtype=np.uint8)
        changed = False

        if hero_id in ("diao_chan", "lv_bu"):
            # 仅针对面积大于 500 像素的极纯死白平坦围合块 (R,G,B >= 248)，精准挖透不伤高光
            pure_white = (arr[:, :, 3] >= 230) & (arr[:, :, 0] >= 248) & (arr[:, :, 1] >= 248) & (arr[:, :, 2] >= 248)
            lbl, cnt = ndimage.label(pure_white)
            if cnt > 0:
                sizes = ndimage.sum(pure_white, lbl, range(1, cnt + 1))
                hole_ids = [i + 1 for i, sz in enumerate(sizes) if sz >= 500.0]
                if hole_ids:
                    holes = np.isin(lbl, hole_ids)
                    # 轻度外扩 1px 吃净白边灰毛
                    near_white = (arr[:, :, 0] >= 215) & (arr[:, :, 1] >= 215) & (arr[:, :, 2] >= 215)
                    holes_clean = ndimage.binary_dilation(holes, iterations=1) & (holes | near_white)
                    arr[holes_clean, 3] = 0
                    changed = True

        # 清除任何与主体分离的微小孤立噪点（如 lu_xun 左侧飘着的红渣）
        fg = arr[:, :, 3] > 24
        fg_lbl, fg_cnt = ndimage.label(fg)
        if fg_cnt > 1:
            sizes = ndimage.sum(fg, fg_lbl, range(1, fg_cnt + 1))
            max_sz = float(np.max(sizes))
            tiny_ids = [i + 1 for i, sz in enumerate(sizes) if sz < max(120.0, max_sz * 0.002)]
            if tiny_ids:
                arr[np.isin(fg_lbl, tiny_ids), 3] = 0
                changed = True

        if changed:
            Image.fromarray(arr, mode="RGBA").save(dst, format="PNG", optimize=True)
            fixed += 1
            print(f"FIXED_RELIEF: 已清理 {hero_id}.png 的未抠净白洞/孤立噪点（原图已备份至 battle_chibi_v4_backup/）")
    return fixed


def load_legacy_quads() -> dict[str, tuple[Image.Image, str, str]]:
    quads: dict[str, tuple[Image.Image, str, str]] = {}
    for filename, mode, hero_ids in LEGACY_SHEET_SPECS:
        raw_path = RAW_DIR / filename
        if not raw_path.exists():
            continue
        img = Image.open(raw_path).convert("RGB")
        w, h = img.size
        mx, my = int(round(w * 0.01)), int(round(h * 0.01))
        inner = img.crop((mx, my, w - mx, h - my))
        iw, ih = inner.size
        hw, hh = iw // 2, ih // 2
        boxes = [(0, 0, hw, hh), (hw, 0, iw, hh), (0, hh, hw, ih), (hw, hh, iw, ih)]
        for hero_id, box in zip(hero_ids, boxes):
            quads[hero_id] = (inner.crop(box), mode, filename)
    return quads


def process_all(allow_missing: bool, include_legacy_sheets: bool = False) -> int:
    SHOWCASE_OUT.mkdir(parents=True, exist_ok=True)
    PORTRAIT_OUT.mkdir(parents=True, exist_ok=True)
    legacy_quads = load_legacy_quads() if include_legacy_sheets else {}
    processed = 0
    missing: list[str] = []

    for hero_id in HERO_IDS:
        single_path = find_single_raw(hero_id)
        if single_path is not None:
            src_img = Image.open(single_path).convert("RGB")
            cutout = cutout_character(src_img, mode=None)
            src_label = f"{single_path.name} (single)"
        elif hero_id in legacy_quads:
            q_img, mode, fname = legacy_quads[hero_id]
            cutout = cutout_character(q_img, mode=mode)
            src_label = f"{fname} (sheet:{mode})"
        else:
            missing.append(hero_id)
            if not allow_missing:
                print(f"FAIL: 缺少原图 {RAW_DIR / (hero_id + '.jpg')}")
            else:
                print(f"SKIP: 尚未放置原图 {hero_id}")
            continue

        showcase = compose_showcase(cutout)
        portrait = compose_portrait(cutout)
        showcase.save(SHOWCASE_OUT / f"{hero_id}.png", format="PNG", optimize=True)
        portrait.save(PORTRAIT_OUT / f"{hero_id}.png", format="PNG", optimize=True)
        processed += 1
        print(f"OK: {hero_id:15s} <- {src_label:38s} -> showcase {SHOWCASE_SIZE}, portrait {PORTRAIT_SIZE}")

    if missing and not allow_missing:
        return 1
    print(f"DONE: 共生成 {processed} 位名将的高定展示立绘与深松墨半身头像。")
    return 0


def verify_all(allow_missing: bool, include_legacy_sheets: bool = False) -> int:
    errors: list[str] = []
    checked = 0
    legacy_present = (
        {
            hero_id
            for filename, _m, hero_ids in LEGACY_SHEET_SPECS
            if (RAW_DIR / filename).exists()
            for hero_id in hero_ids
        }
        if include_legacy_sheets
        else set()
    )

    for hero_id in HERO_IDS:
        raw_exists = (find_single_raw(hero_id) is not None) or (hero_id in legacy_present)
        s_path = SHOWCASE_OUT / f"{hero_id}.png"
        p_path = PORTRAIT_OUT / f"{hero_id}.png"
        if not s_path.exists() or not p_path.exists():
            if allow_missing and not raw_exists:
                continue
            errors.append(f"缺失产物：{hero_id} (showcase={s_path.exists()}, portrait={p_path.exists()})")
            continue
        s_img = Image.open(s_path).convert("RGBA")
        if s_img.size != SHOWCASE_SIZE:
            errors.append(f"展示立绘尺寸不符：{s_path.name} 为 {s_img.size}，期望 {SHOWCASE_SIZE}")
        s_arr = np.array(s_img, dtype=np.uint8)
        opaque_ratio = float((s_arr[:, :, 3] > 24).mean())
        if opaque_ratio < 0.12 or opaque_ratio > 0.90:
            errors.append(f"展示立绘透明抠图异常：{s_path.name} 非透明占比 {opaque_ratio:.2%}")
        bottom_alpha = float(s_arr[-2:, :, 3].mean())
        if bottom_alpha > 15.0:
            errors.append(f"展示立绘底部未渐隐：{s_path.name} 底缘均 Alpha={bottom_alpha:.1f}")

        p_img = Image.open(p_path)
        if p_img.size != PORTRAIT_SIZE:
            errors.append(f"半身头像尺寸不符：{p_path.name} 为 {p_img.size}，期望 {PORTRAIT_SIZE}")
        checked += 1

    if errors:
        for e in errors:
            print("FAIL:", e)
        return 1
    print(f"OK: V4.5 核心名将展示立绘与半身头像校验通过（已检 {checked} 将，allow_missing={allow_missing}）。")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="构建或校验核心 27 名将 V4.6 展示立绘、半身头像及精修战场棋子")
    parser.add_argument("--verify-only", action="store_true", help="仅校验产物不重新生成")
    parser.add_argument("--allow-missing", action="store_true", help="允许原图尚未就位时跳过缺失项")
    parser.add_argument("--include-legacy-sheets", action="store_true", help="兼容回退旧 2×2 拼图")
    parser.add_argument("--with-chibis", action="store_true", help="同步处理 tools/battle_chibi_v4_raw/ 的 4 张精修战场棋子")
    parser.add_argument("--fix-relief-holes", action="store_true", help="清理现有 CharactersRelief 中的纯白未抠净空洞与孤立噪点")
    args = parser.parse_args()
    if args.fix_relief_holes:
        fix_existing_relief_white_holes()
        if args.verify_only:
            return verify_all(args.allow_missing, args.include_legacy_sheets)
    if args.verify_only:
        return verify_all(args.allow_missing, args.include_legacy_sheets)
    rc = process_all(args.allow_missing, args.include_legacy_sheets)
    if rc != 0:
        return rc
    if args.with_chibis:
        rc2 = process_battle_chibis(args.allow_missing)
        if rc2 != 0:
            return rc2
    return verify_all(args.allow_missing, args.include_legacy_sheets)


if __name__ == "__main__":
    raise SystemExit(main())
