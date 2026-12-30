#!/usr/bin/env python3
"""
从 `.planning/归津美术概念稿/界面与小窗/原画/` 离线构建博望古道 PvP 专用归津图集：
1. PvpArtifacts.png    (1024x1024, 4x4 透明手绘铜玉器物图标，共 16 枚)
2. PvpHeroBodies44.png (3072x2304, 8x6 透明 44 将归津三头身站桩与 MVP 大立绘)
3. PvpHeroFaces44.png  (2048x1536, 8x6 44 将归津夜战头肩头像)
4. pvp-guijin-atlas.json (44 将 ID 顺序与 16 器物键名切片清单)

用法：
  python tools/build_pvp_art.py                # 生成全部图集与清单
  python tools/build_pvp_art.py --verify-only  # 仅校验产物存在、规格与 44 将完整性
"""

import argparse
import json
import os
import sys
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC_DIR = os.path.join(REPO_ROOT, ".planning", "归津美术概念稿", "界面与小窗", "原画")
DB_META_PATH = os.path.join(REPO_ROOT, "UnityGame", "Assets", "Resources", "Game", "database-meta.json")
OUT_DIR = os.path.join(REPO_ROOT, "UnityGame", "Assets", "Resources", "Game", "Guijin")

ARTIFACTS_PNG = os.path.join(OUT_DIR, "PvpArtifacts.png")
BODIES_PNG = os.path.join(OUT_DIR, "PvpHeroBodies44.png")
FACES_PNG = os.path.join(OUT_DIR, "PvpHeroFaces44.png")
ATLAS_JSON = os.path.join(OUT_DIR, "pvp-guijin-atlas.json")

ARTIFACT_KEYS = [
    "map_scroll", "helmet", "jade_pendant", "formation_flags",
    "doctrine_book", "command_arrow", "tiger_tally", "crossed_swords",
    "gold_coin", "iron_shield", "castle_gate", "hourglass",
    "lantern", "bamboo_scroll", "war_drum", "imperial_seal",
]

# 与 `.planning/归津美术概念稿/界面与小窗/名册.js` 的 groups 顺序严格 1:1 对齐
HERO_SHEETS = [
    ("h0.png", ["赵云", "马超", "孙策", "张飞", "许褚", "典韦"]),
    ("h1.png", ["刘备", "曹操", "孙权", "袁绍", "吕布"]),
    ("h2.png", ["诸葛亮", "庞统", "郭嘉", "荀彧", "司马懿"]),
    ("h3.png", ["黄忠", "太史慈", "孙尚香", "姜维", "鞠义", "公孙瓒"]),
    ("h4.png", ["关羽", "张辽", "魏延", "徐晃", "夏侯惇", "颜良"]),
    ("h5.png", ["周瑜", "陆逊", "吕蒙", "鲁肃", "甘宁", "周泰"]),
    ("h6.png", ["张角", "华佗", "貂蝉", "贾诩", "法正"]),
    ("h7.png", ["于禁", "陈宫", "高顺", "张郃", "陆抗"]),
]


def load_name_to_id():
    with open(DB_META_PATH, "r", encoding="utf-8") as f:
        data = json.load(f)
    mapping = {}
    for h in data.get("Heroes", []):
        mapping[h["Name"]] = h["Id"]
    return mapping


def border_connected_mask(candidate):
    """返回 candidate 中与图像四条外边界 4-连通的区域掩码。"""
    labeled, num = ndimage.label(candidate)
    if num == 0:
        return np.zeros_like(candidate, dtype=bool)
    border_labels = set()
    border_labels.update(np.unique(labeled[0, :]).tolist())
    border_labels.update(np.unique(labeled[-1, :]).tolist())
    border_labels.update(np.unique(labeled[:, 0]).tolist())
    border_labels.update(np.unique(labeled[:, -1]).tolist())
    border_labels.discard(0)
    if not border_labels:
        return np.zeros_like(candidate, dtype=bool)
    lut = np.zeros(num + 1, dtype=bool)
    for lb in border_labels:
        lut[lb] = True
    return lut[labeled]


def cutout_artifact_cell(cell_img):
    """将纯黑底 4x4 铜玉器物单格去底为干净透明 RGBA，并缩放居中至 256x256。"""
    rgb = np.asarray(cell_img.convert("RGB"), dtype=np.float32)
    max_ch = np.max(rgb, axis=2)

    # 边界漫水去除外部纯黑底，保护物体内部暗色金属阴影
    bg_cand = max_ch < 22.0
    bg_mask = border_connected_mask(bg_cand)

    # 同时清除纯黑（#000000 背景漏进的封闭孔洞，如古铜钱方孔与夜灯挂钩环内，保留暗金属阴影）
    pure_black_holes = (~bg_mask) & (max_ch < 10.0)
    bh_lbl, bh_num = ndimage.label(pure_black_holes)
    if bh_num > 0:
        bh_sizes = ndimage.sum(pure_black_holes, bh_lbl, range(1, bh_num + 1))
        for lb in range(1, bh_num + 1):
            if bh_sizes[lb - 1] < 90:
                continue
            ys, xs = np.where(bh_lbl == lb)
            if max_ch[ys, xs].mean() < 5.5:
                bg_mask[ys, xs] = True

    # 仅保留主体前景，清除孤立噪点
    fg_mask = ~bg_mask
    labeled, num = ndimage.label(fg_mask)
    if num > 1:
        sizes = ndimage.sum(fg_mask, labeled, range(1, num + 1))
        keep = np.zeros(num + 1, dtype=bool)
        for idx, sz in enumerate(sizes, start=1):
            if sz >= 45:
                keep[idx] = True
        fg_mask = keep[labeled]
        bg_mask = ~fg_mask

    # 1~2px 柔和抗锯齿边缘 + 去黑边提纯
    alpha = np.where(fg_mask, 255.0, 0.0)
    near_fg = ndimage.binary_dilation(fg_mask, iterations=2) & bg_mask
    soft = np.clip((max_ch - 8.0) / 18.0, 0.0, 1.0) * 210.0
    alpha = np.where(near_fg, np.maximum(alpha, soft), alpha)

    # 对半透明边缘做轻度反预乘消除黑晕
    edge_px = (alpha > 4.0) & (alpha < 250.0)
    out_rgb = rgb.copy()
    if np.any(edge_px):
        factor = np.clip(255.0 / np.maximum(alpha[edge_px], 65.0), 1.0, 1.85)[:, None]
        out_rgb[edge_px] = np.clip(out_rgb[edge_px] * factor, 0.0, 255.0)

    rgba = np.dstack([out_rgb, alpha]).astype(np.uint8)
    im = Image.fromarray(rgba, mode="RGBA")

    # 紧致裁剪并等比居中至 256x256
    bbox = im.getbbox()
    if bbox is None:
        return Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    crop = im.crop(bbox)
    cw, ch = crop.size
    target_box = 224
    scale = min(target_box / max(1, cw), target_box / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    canvas.paste(resized, ((256 - nw) // 2, (256 - nh) // 2), resized)
    return canvas


def build_artifacts_atlas():
    src_path = os.path.join(SRC_DIR, "器物.png")
    if not os.path.exists(src_path):
        raise FileNotFoundError(f"缺少源图：{src_path}")
    src = Image.open(src_path).convert("RGB")
    w, h = src.size
    atlas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    for idx in range(16):
        row = idx // 4
        col = idx % 4
        x0 = int(round(col * w / 4.0))
        x1 = int(round((col + 1) * w / 4.0))
        y0 = int(round(row * h / 4.0))
        y1 = int(round((row + 1) * h / 4.0))
        # 向内微缩 2px 避免邻格边缘渗色
        cell = src.crop((x0 + 2, y0 + 2, x1 - 2, y1 - 2))
        clean = cutout_artifact_cell(cell)
        atlas.paste(clean, (col * 256, row * 256), clean)
    atlas.save(ARTIFACTS_PNG, "PNG", optimize=True)


def find_vertical_splits(rgb, count):
    """在近似等分边界附近自动搜索最低前景密度的缝隙，绝不裁断长柄兵器或披风。"""
    h, w, _ = rgb.shape
    top_strip = rgb[:24, :, :].reshape(-1, 3)
    bg_med = np.median(top_strip, axis=0)
    dist = np.linalg.norm(rgb - bg_med[None, None, :], axis=2)
    sat = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    fg = (dist > 34.0) | (sat > 28.0)
    # 排除底部中文名区域，专注角色主体区间
    body_fg = fg[: int(h * 0.85), :]
    col_density = body_fg.sum(axis=0).astype(np.float32)

    cuts = [0]
    search_rad = int(w * 0.055)
    for k in range(1, count):
        ideal = int(round(k * w / float(count)))
        lo = max(cuts[-1] + 80, ideal - search_rad)
        hi = min(w - 80, ideal + search_rad)
        window = col_density[lo : hi + 1]
        # 优先最低前景像素列，同时加极小距离惩罚防止无谓偏移
        xs = np.arange(lo, hi + 1)
        score = window + np.abs(xs - ideal) * 0.08
        best_x = int(xs[int(np.argmin(score))])
        cuts.append(best_x)
    cuts.append(w)
    return cuts, bg_med


def cutout_hero_slice(slice_rgb, bg_med):
    """从宣纸群像单将切片中：去底部中文名与红印 + 边界漫水去宣纸底 + 抗锯齿反预乘去白边。"""
    h, w, _ = slice_rgb.shape
    rgb = slice_rgb.astype(np.float32)
    min_ch = np.min(rgb, axis=2)
    max_ch = np.max(rgb, axis=2)
    sat = max_ch - min_ch
    dist = np.linalg.norm(rgb - bg_med[None, None, :], axis=2)

    # 宣纸与淡墨远山背景判定（低饱和、高亮度、接近底纸色）
    parchment = (min_ch >= 166.0) & (sat <= 34.0) & (dist <= 56.0)
    # 顶部与底部淡山雾偶有微暗灰阶，放宽边界连通阈值
    parchment_soft = (min_ch >= 156.0) & (sat <= 26.0) & (dist <= 64.0)

    # 1. 先从外边界漫水得到外部背景
    bg_mask = border_connected_mask(parchment | parchment_soft)
    fg_mask = ~bg_mask

    # 2. 彻底清除底部中文名与红印（任何独立连通块，若其顶部在底 15% 内或质心在底 13% 且非主角色体）
    labeled, num = ndimage.label(fg_mask)
    if num > 0:
        # 找上半区（y < 0.85*h）最大的连通块作为角色主躯干
        upper_cut = int(h * 0.855)
        main_label = 0
        main_area = -1
        areas = ndimage.sum(fg_mask, labeled, range(1, num + 1))
        for lb in range(1, num + 1):
            ys, _ = np.where(labeled == lb)
            if len(ys) == 0:
                continue
            upper_hits = np.sum(ys < upper_cut)
            if upper_hits > 0 and areas[lb - 1] > main_area:
                main_area = areas[lb - 1]
                main_label = lb

        keep = np.zeros(num + 1, dtype=bool)
        if main_label > 0:
            keep[main_label] = True
            main_ys, main_xs = np.where(labeled == main_label)
            my0, my1 = int(main_ys.min()), int(main_ys.max())
            mx0, mx1 = int(main_xs.min()), int(main_xs.max())
            for lb in range(1, num + 1):
                if lb == main_label:
                    continue
                area = areas[lb - 1]
                if area < 35:
                    continue
                ys, xs = np.where(labeled == lb)
                cy = float(ys.mean())
                y0 = int(ys.min())
                # 底部文字带（中文姓名与红色小印）一律剔除
                if y0 >= int(h * 0.84) or cy >= h * 0.865:
                    continue
                # 贴着切片左右边缘的孤立残片必为邻近武将的兵器/披风边角，一律剔除
                if int(xs.min()) <= 4 or int(xs.max()) >= w - 5:
                    continue
                # 位于角色主体高度内的分离小件（飘带、羽尖、箭羽、武器断笔）保留
                if y0 <= my1 and xs.max() >= mx0 - 20 and xs.min() <= mx1 + 20:
                    keep[lb] = True
        fg_mask = keep[labeled]
        bg_mask = ~fg_mask

    # 3. 清除高置信度封闭宣纸空洞（如黄忠/太史慈弓弦内、鞠义弩架内、周瑜/貂蝉飘带环与双腿间露白底纸）
    # 以该页实际宣纸饱和度为基准（适应暖黄宣纸如 h3），利用极均匀低方差特征避开有褶皱纹理的白袍与白须
    bg_sat = float(bg_med.max() - bg_med.min())
    inner_holes = (~bg_mask) & (min_ch >= 182.0) & (sat <= bg_sat + 10.0) & (dist <= 30.0)
    hole_lbl, hole_num = ndimage.label(inner_holes)
    if hole_num > 0:
        hole_sizes = ndimage.sum(inner_holes, hole_lbl, range(1, hole_num + 1))
        for lb in range(1, hole_num + 1):
            if hole_sizes[lb - 1] < 130:
                continue
            ys, xs = np.where(hole_lbl == lb)
            patch = rgb[ys, xs]
            mean_rgb = patch.mean(axis=0)
            std_rgb = float(patch.std())
            mean_sat = float(mean_rgb.max() - mean_rgb.min())
            if np.linalg.norm(mean_rgb - bg_med) <= 23.0 and std_rgb <= 13.0 and mean_sat <= bg_sat + 8.0:
                fg_mask[ys, xs] = False
                bg_mask[ys, xs] = True

    # 4. 清除脚下独立灰淡阴影毛边：底行极淡像素收软透明度
    alpha = np.where(fg_mask, 255.0, 0.0)
    # 对紧邻背景的 1px 前景边界做去宣纸白晕（Color Decontamination）
    outer_edge = fg_mask & ndimage.binary_dilation(bg_mask, iterations=1)
    edge_parch = outer_edge & (dist < 78.0) & (sat < 40.0) & (min_ch > 135.0)
    if np.any(edge_parch):
        # 估算该像素混入的背景比例，收低 alpha 并向深墨色回拉消除白边
        t = np.clip((dist[edge_parch] - 28.0) / 48.0, 0.18, 0.92)
        alpha[edge_parch] = t * 255.0
        out_rgb = rgb.copy()
        # 反解前景真色：C_fg = (C - (1-t)*C_bg) / t
        c_est = (rgb[edge_parch] - (1.0 - t[:, None]) * bg_med[None, :]) / np.maximum(t[:, None], 0.35)
        out_rgb[edge_parch] = np.clip(c_est, 0.0, 255.0)
    else:
        out_rgb = rgb.copy()

    # 极细微柔和轮廓羽化（0.4px 高斯只作用于边缘 1px，避免生硬像素阶梯）
    alpha_img = Image.fromarray(alpha.astype(np.uint8), mode="L")
    alpha_soft = np.asarray(alpha_img.filter(ImageFilter.GaussianBlur(radius=0.45)), dtype=np.float32)
    border_band = ndimage.binary_dilation(outer_edge, iterations=1)
    final_alpha = np.where(border_band, alpha_soft, alpha)
    final_alpha = np.where(final_alpha < 14.0, 0.0, final_alpha)

    rgba = np.dstack([out_rgb, final_alpha]).astype(np.uint8)
    im = Image.fromarray(rgba, mode="RGBA")
    bbox = im.getbbox()
    if bbox is None:
        return im
    return im.crop(bbox)


def make_body_cell(cutout):
    """生成 384x384 底部脚点对齐的归津全身立绘格（含轻度夜战环境色调融合）。"""
    cw, ch = cutout.size
    max_w, max_h = 348, 354
    scale = min(max_w / max(1, cw), max_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cutout.resize((nw, nh), Image.LANCZOS)

    # 极克制的夜战环境融合（保持暖肤与金甲通透，仅微收 4% 过白高光以融入博望夜色）
    arr = np.asarray(resized, dtype=np.float32)
    arr[:, :, 0] = np.clip(arr[:, :, 0] * 0.97, 0, 255)
    arr[:, :, 1] = np.clip(arr[:, :, 1] * 0.985, 0, 255)
    arr[:, :, 2] = np.clip(arr[:, :, 2] * 1.01, 0, 255)
    graded = Image.fromarray(arr.astype(np.uint8), mode="RGBA")

    canvas = Image.new("RGBA", (384, 384), (0, 0, 0, 0))
    px = (384 - nw) // 2
    py = 372 - nh  # 统一脚点基线 y=372
    canvas.paste(graded, (px, py), graded)
    return canvas


def make_night_backdrop(size=256):
    """绘制归津夜战深青月华头像底托（匹配 06-无尽演武横屏界面底栏质感）。"""
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    cx, cy = size * 0.5, size * 0.42
    r = np.sqrt(((x - cx) / (size * 0.62)) ** 2 + ((y - cy) / (size * 0.62)) ** 2)
    t = np.clip(r, 0.0, 1.0)
    # 中心温润青金月光 -> 四角深青墨夜
    inner = np.array([34.0, 68.0, 82.0], dtype=np.float32)
    outer = np.array([10.0, 22.0, 32.0], dtype=np.float32)
    rgb = inner[None, None, :] * (1.0 - t[:, :, None] ** 1.35) + outer[None, None, :] * (t[:, :, None] ** 1.35)
    alpha = np.full((size, size, 1), 255.0, dtype=np.float32)
    return Image.fromarray(np.concatenate([rgb, alpha], axis=2).astype(np.uint8), mode="RGBA")


_FACE_BACKDROP = None


def make_face_cell(cutout):
    """自动跳过长枪/翎毛细尖，精准锁定三头身头肩重心，合成 256x256 归津夜战头像。"""
    global _FACE_BACKDROP
    if _FACE_BACKDROP is None:
        _FACE_BACKDROP = make_night_backdrop(256)

    arr = np.asarray(cutout, dtype=np.uint8)
    alpha = arr[:, :, 3] > 32
    ch, cw = alpha.shape
    row_mass = alpha.sum(axis=1).astype(np.float32)
    max_mass = float(row_mass.max()) if row_mass.size else 1.0

    # 跳过上方细长武器尖/雉鸡翎（行像素占比 > 24% 峰值起视为头部顶缘）
    head_top = 0
    for y in range(ch):
        if row_mass[y] >= max_mass * 0.24:
            head_top = y
            break
    # 适度留出头冠呼吸空间
    crop_top = max(0, head_top - int(ch * 0.075))

    # 在头部至上胸区间内求水平质心（避免左侧长刀或右侧方天画戟把脸拉偏）
    band_y0 = head_top
    band_y1 = min(ch, head_top + max(40, int(ch * 0.34)))
    band = alpha[band_y0:band_y1, :]
    col_mass = band.sum(axis=0).astype(np.float32)
    if col_mass.sum() > 0:
        # 找高密度核心（大于 30% 列峰值的区间）求质心，过滤远处孤立武器杆
        core_cols = np.where(col_mass >= col_mass.max() * 0.30)[0]
        head_cx = float(core_cols.mean()) if len(core_cols) > 0 else cw * 0.5
    else:
        head_cx = cw * 0.5

    # 三头身头肩方框尺度：兼顾头冠、面部与衣领肩甲
    side = int(round(max(ch * 0.52, min(cw * 0.72, ch * 0.62))))
    side = max(120, min(side, max(cw, ch)))

    x0 = int(round(head_cx - side * 0.5))
    y0 = crop_top
    x1 = x0 + side
    y1 = y0 + side

    # 允许轻微越界补透明，确保头永远居中不顶死边缘
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sx0 = max(0, x0)
    sy0 = max(0, y0)
    sx1 = min(cw, x1)
    sy1 = min(ch, y1)
    if sx1 > sx0 and sy1 > sy0:
        part = cutout.crop((sx0, sy0, sx1, sy1))
        square.paste(part, (sx0 - x0, sy0 - y0), part)

    portrait_fg = square.resize((248, 248), Image.LANCZOS)
    canvas = _FACE_BACKDROP.copy()
    canvas.paste(portrait_fg, (4, 8), portrait_fg)
    return canvas


def build_hero_atlases(name_to_id):
    bodies_atlas = Image.new("RGBA", (384 * 8, 384 * 6), (0, 0, 0, 0))
    faces_atlas = Image.new("RGBA", (256 * 8, 256 * 6), (0, 0, 0, 0))
    hero_ids = []

    idx = 0
    for filename, names in HERO_SHEETS:
        path = os.path.join(SRC_DIR, filename)
        if not os.path.exists(path):
            raise FileNotFoundError(f"缺少武将设定图：{path}")
        im = Image.open(path).convert("RGB")
        arr = np.asarray(im, dtype=np.float32)
        cuts, bg_med = find_vertical_splits(arr, len(names))

        for k, zh_name in enumerate(names):
            if zh_name not in name_to_id:
                raise KeyError(f"database-meta.json 中找不到武将：{zh_name}")
            hero_id = name_to_id[zh_name]
            hero_ids.append(hero_id)

            slice_rgb = arr[:, cuts[k] : cuts[k + 1], :]
            cutout = cutout_hero_slice(slice_rgb, bg_med)

            col = idx % 8
            row = idx // 8
            body_cell = make_body_cell(cutout)
            face_cell = make_face_cell(cutout)
            bodies_atlas.paste(body_cell, (col * 384, row * 384), body_cell)
            faces_atlas.paste(face_cell, (col * 256, row * 256), face_cell)
            idx += 1

    if len(hero_ids) != 44 or len(set(hero_ids)) != 44:
        raise RuntimeError(f"武将数量异常：共 {len(hero_ids)}，唯一 {len(set(hero_ids))}")

    bodies_atlas.save(BODIES_PNG, "PNG", optimize=True)
    faces_atlas.save(FACES_PNG, "PNG", optimize=True)
    return hero_ids


def write_manifest(hero_ids):
    manifest = {
        "SchemaVersion": 1,
        "ArtifactCols": 4,
        "ArtifactRows": 4,
        "ArtifactKeys": ARTIFACT_KEYS,
        "HeroCols": 8,
        "HeroRows": 6,
        "HeroIds": hero_ids,
    }
    with open(ATLAS_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
        f.write("\n")


def verify_outputs():
    name_to_id = load_name_to_id()
    expected_ids = set(name_to_id.values())

    for path, expected_size in [
        (ARTIFACTS_PNG, (1024, 1024)),
        (BODIES_PNG, (3072, 2304)),
        (FACES_PNG, (2048, 1536)),
    ]:
        if not os.path.exists(path):
            raise FileNotFoundError(f"缺少生成图集：{path}")
        im = Image.open(path)
        if im.size != expected_size or im.mode != "RGBA":
            raise AssertionError(f"{os.path.basename(path)} 规格不符：{im.size} {im.mode} != {expected_size} RGBA")

    if not os.path.exists(ATLAS_JSON):
        raise FileNotFoundError(f"缺少清单：{ATLAS_JSON}")
    with open(ATLAS_JSON, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    if manifest.get("ArtifactKeys") != ARTIFACT_KEYS:
        raise AssertionError("ArtifactKeys 与预期 16 项不一致")
    hero_ids = manifest.get("HeroIds", [])
    if len(hero_ids) != 44 or set(hero_ids) != expected_ids:
        raise AssertionError(f"HeroIds 覆盖不全：{len(hero_ids)} / {len(expected_ids)}")

    # 抽检每个有效格的非空像素比例，防止误抠空或未去底
    art_arr = np.asarray(Image.open(ARTIFACTS_PNG))[:, :, 3] > 20
    for idx in range(16):
        r, c = idx // 4, idx % 4
        ratio = art_arr[r * 256 : (r + 1) * 256, c * 256 : (c + 1) * 256].mean()
        if ratio < 0.12 or ratio > 0.92:
            raise AssertionError(f"器物格 {ARTIFACT_KEYS[idx]} 有效像素占比异常：{ratio:.3f}")

    body_arr = np.asarray(Image.open(BODIES_PNG))[:, :, 3] > 20
    for idx in range(44):
        r, c = idx // 8, idx % 8
        ratio = body_arr[r * 384 : (r + 1) * 384, c * 384 : (c + 1) * 384].mean()
        if ratio < 0.10 or ratio > 0.85:
            raise AssertionError(f"武将立绘格 {hero_ids[idx]} 有效像素占比异常：{ratio:.3f}")

    print(f"PVP GUIJIN ART VERIFY OK: 16 artifacts + {len(hero_ids)} heroes (bodies + faces)")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()

    if args.verify_only:
        verify_outputs()
        return

    os.makedirs(OUT_DIR, exist_ok=True)
    name_to_id = load_name_to_id()
    build_artifacts_atlas()
    hero_ids = build_hero_atlases(name_to_id)
    write_manifest(hero_ids)
    verify_outputs()


if __name__ == "__main__":
    main()
