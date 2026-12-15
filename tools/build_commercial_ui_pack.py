"""商业级国风 UI 器物皮肤包处理管线。

输入：tools/ui_commercial_raw/ 下 4 张 Google Flow 2K 原图 + UnityGame/Assets/Resources/Game/UiSkin/paper_grain.png
输出：UnityGame/Assets/Resources/Game/UiSkin/Commercial/ 下：
- 8 枚主功能与军略分支大纹章（emblem_*）
- 12 枚军略星图节点专属纹章（node_doc_*）
- 6 枚武将定位与功勋印章（role_* / seal_merit_crest）
- 2 套雕花古铜九宫格面板框（frame_dark_9slice_128.png / frame_parchment_9slice_128.png）
- 4 套立体漆金九宫格按钮（btn_crimson_9slice.png / btn_jade_9slice.png / btn_ink_9slice.png / btn_mist_9slice.png）
- 辅助器物贴图（pill_capsule_9slice.png / node_glow_ring.png / hero_aura_glow.png）
"""
from __future__ import annotations

from collections import deque
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/ui_commercial_raw"
SKIN_DIR = ROOT / "UnityGame/Assets/Resources/Game/UiSkin"
OUT_DIR = SKIN_DIR / "Commercial"


def remove_outer_black(rgb_img: Image.Image, dark_threshold: int = 22, feather_hi: int = 44) -> Image.Image:
    """从图像四边向内泛洪去除纯黑外底，同时保护徽章内部暗色区域不被误抠。"""
    arr = np.array(rgb_img.convert("RGB"), dtype=np.uint8)
    h, w, _ = arr.shape
    max_c = arr.max(axis=2)

    visited = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    def seed(y: int, x: int) -> None:
        if not visited[y, x] and max_c[y, x] <= dark_threshold:
            visited[y, x] = True
            q.append((y, x))

    for x in range(w):
        seed(0, x)
        seed(h - 1, x)
    for y in range(h):
        seed(y, 0)
        seed(y, w - 1)

    while q:
        y, x = q.popleft()
        if y > 0 and not visited[y - 1, x] and max_c[y - 1, x] <= dark_threshold:
            visited[y - 1, x] = True
            q.append((y - 1, x))
        if y + 1 < h and not visited[y + 1, x] and max_c[y + 1, x] <= dark_threshold:
            visited[y + 1, x] = True
            q.append((y + 1, x))
        if x > 0 and not visited[y, x - 1] and max_c[y, x - 1] <= dark_threshold:
            visited[y, x - 1] = True
            q.append((y, x - 1))
        if x + 1 < w and not visited[y, x + 1] and max_c[y, x + 1] <= dark_threshold:
            visited[y, x + 1] = True
            q.append((y, x + 1))

    alpha = np.where(visited, 0, 255).astype(np.uint8)

    # 仅对紧邻透明外底的 2px 过渡带做柔和抗锯齿，去黑边不伤主体
    bg_mask = Image.fromarray(np.where(visited, 255, 0).astype(np.uint8), mode="L")
    dilated = np.array(bg_mask.filter(ImageFilter.MaxFilter(5))) > 0
    fringe = dilated & (~visited) & (max_c < feather_hi)
    if np.any(fringe):
        t = np.clip((max_c[fringe].astype(np.float32) - dark_threshold) / max(1.0, float(feather_hi - dark_threshold)), 0.0, 1.0)
        alpha[fringe] = (t * 255.0).astype(np.uint8)

    rgba = np.dstack([arr, alpha])
    return Image.fromarray(rgba, mode="RGBA")


def trim_and_square(rgba: Image.Image, target_size: int = 256, pad_ratio: float = 0.05) -> Image.Image:
    alpha = np.array(rgba.split()[-1])
    ys, xs = np.where(alpha > 16)
    if len(xs) == 0:
        return Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    crop = rgba.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
    cw, ch = crop.size
    inner = int(round(target_size * (1.0 - 2.0 * pad_ratio)))
    scale = min(inner / max(1, cw), inner / max(1, ch))
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    canvas.paste(resized, ((target_size - nw) // 2, (target_size - nh) // 2), resized)
    return canvas


def slice_grid(sheet_path: Path, cols: int, rows: int, names: list[str], out_size: int = 256) -> None:
    img = Image.open(sheet_path).convert("RGB")
    w, h = img.size
    cell_w = w / cols
    cell_h = h / rows
    assert len(names) == cols * rows
    for idx, name in enumerate(names):
        r = idx // cols
        c = idx % cols
        x0 = int(round(c * cell_w))
        y0 = int(round(r * cell_h))
        x1 = int(round((c + 1) * cell_w))
        y1 = int(round((r + 1) * cell_h))
        cell = img.crop((x0, y0, x1, y1))
        clean = remove_outer_black(cell, dark_threshold=22, feather_hi=46)
        squared = trim_and_square(clean, target_size=out_size, pad_ratio=0.04)
        squared.save(OUT_DIR / f"{name}.png", "PNG")


def build_ornate_frames() -> None:
    raw = Image.open(RAW_DIR / "ui_ornate_frame.jpg").convert("RGB")
    clean = remove_outer_black(raw, dark_threshold=20, feather_hi=40)
    alpha = np.array(clean.split()[-1])
    ys, xs = np.where(alpha > 20)
    cropped = clean.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))

    # 强制严格对称四象限平均，确保九宫格四角和四边像素级对齐无任何拉伸畸变
    frame_size = 512
    sq = cropped.resize((frame_size, frame_size), Image.Resampling.LANCZOS)
    arr = np.array(sq, dtype=np.float32)
    sym = (arr + arr[:, ::-1, :] + arr[::-1, :, :] + arr[::-1, ::-1, :]) * 0.25
    dark_frame = Image.fromarray(np.clip(sym, 0, 255).astype(np.uint8), mode="RGBA")
    # 文件名含 _9slice_128 供 UiFactory 自动识别 128px 九宫格雕花角边
    dark_frame.save(OUT_DIR / "frame_dark_9slice_128.png", "PNG")

    # 同步派生「暖宣纸雕花卷轴框」：保留完全一致的古铜雕花角与内金边，将中心松墨内腔替换为宣纸肌理
    parch = np.array(dark_frame, dtype=np.uint8).copy()
    paper_path = SKIN_DIR / "paper_grain.png"
    if paper_path.is_file():
        paper = Image.open(paper_path).convert("RGB").resize((frame_size, frame_size), Image.Resampling.LANCZOS)
        p_arr = np.array(paper, dtype=np.float32)
        # 调柔和象牙暖宣纸色（避免刺眼纯白）
        p_arr = p_arr * 0.88 + np.array([28.0, 25.0, 18.0], dtype=np.float32)
        p_arr = np.clip(p_arr, 0, 255)
    else:
        p_arr = np.full((frame_size, frame_size, 3), [245, 238, 222], dtype=np.float32)

    # 中心松墨区域坐标（位于内金边之内，约 54..458）
    margin = 52
    interior = np.zeros((frame_size, frame_size), dtype=bool)
    interior[margin:frame_size - margin, margin:frame_size - margin] = True
    # 排除四角雕花金纹（高暖金/亮色）只替换深松墨底
    r = parch[:, :, 0].astype(np.int16)
    g = parch[:, :, 1].astype(np.int16)
    b = parch[:, :, 2].astype(np.int16)
    is_pine = interior & (r < 55) & (g < 85) & (b < 85)
    # 沿内边缘加轻微古铜内阴影（6px），保留宣纸凹陷立体感
    ys_grid, xs_grid = np.mgrid[0:frame_size, 0:frame_size]
    edge_dist = np.minimum(
        np.minimum(xs_grid - margin, (frame_size - 1 - margin) - xs_grid),
        np.minimum(ys_grid - margin, (frame_size - 1 - margin) - ys_grid),
    )
    shade = np.clip(0.88 + 0.12 * np.clip(edge_dist / 12.0, 0.0, 1.0), 0.86, 1.0)
    for ch in range(3):
        parch[:, :, ch] = np.where(is_pine, np.clip(p_arr[:, :, ch] * shade, 0, 255).astype(np.uint8), parch[:, :, ch])
    Image.fromarray(parch, mode="RGBA").save(OUT_DIR / "frame_parchment_9slice_128.png", "PNG")


def make_bevel_button(name: str, top_rgb: tuple[int, int, int], mid_rgb: tuple[int, int, int],
                      bot_rgb: tuple[int, int, int], rim_hi: tuple[int, int, int],
                      rim_lo: tuple[int, int, int], corner_cut: int = 12) -> None:
    """生成商业级立体漆金九宫格按钮（256x128，切角古铜双框 + 上缘高光 + 底部压暗 + 细腻微噪点）。"""
    w, h = 256, 128
    rng = np.random.default_rng(abs(hash(name)) % (2**32))

    def chamfer_poly(inset: float) -> list[tuple[float, float]]:
        c = max(2.0, corner_cut - inset * 0.4)
        l, t, r, b = inset, inset, w - 1 - inset, h - 1 - inset
        return [
            (l + c, t), (r - c, t), (r, t + c), (r, b - c),
            (r - c, b), (l + c, b), (l, b - c), (l, t + c),
        ]

    outer_m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outer_m).polygon(chamfer_poly(1.5), fill=255)
    inner_m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner_m).polygon(chamfer_poly(5.5), fill=255)

    # 金属边框渐变
    y_norm = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    rim_rgb = np.zeros((h, w, 3), dtype=np.float32)
    for ch in range(3):
        rim_rgb[:, :, ch] = rim_hi[ch] * (1.0 - y_norm) + rim_lo[ch] * y_norm

    # 内腔漆面三段渐变 + 极轻微磨砂噪点
    body_rgb = np.zeros((h, w, 3), dtype=np.float32)
    upper = y_norm <= 0.45
    t_up = np.clip(y_norm / 0.45, 0.0, 1.0)
    t_dn = np.clip((y_norm - 0.45) / 0.55, 0.0, 1.0)
    noise = rng.normal(0.0, 2.2, (h, w, 1)).astype(np.float32)
    for ch in range(3):
        up_val = top_rgb[ch] * (1.0 - t_up) + mid_rgb[ch] * t_up
        dn_val = mid_rgb[ch] * (1.0 - t_dn) + bot_rgb[ch] * t_dn
        body_rgb[:, :, ch] = np.where(upper, up_val, dn_val)
    body_rgb = np.clip(body_rgb + noise, 0, 255)

    # 上缘镜面高光带（细腻玻璃漆面反射）
    spec = np.exp(-((y_norm - 0.09) / 0.06) ** 2) * 26.0
    body_rgb = np.clip(body_rgb + spec[:, :, None], 0, 255)

    res = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    res.paste(Image.fromarray(rim_rgb.astype(np.uint8)), (0, 0), outer_m)
    res.paste(Image.fromarray(body_rgb.astype(np.uint8)), (0, 0), inner_m)

    # 内金线 + 底部暗槽阴影
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)
    draw.polygon(chamfer_poly(8.0), outline=(rim_hi[0], rim_hi[1], rim_hi[2], 125), width=2)
    draw.polygon(chamfer_poly(5.5), outline=(8, 18, 16, 150), width=2)
    res = Image.alpha_composite(res, overlay)

    res.resize((128, 64), Image.Resampling.LANCZOS).save(OUT_DIR / f"{name}.png", "PNG")


def make_glow_textures() -> None:
    # 1. 星图节点外环辉光（256x256）
    size = 256
    ys, xs = np.mgrid[0:size, 0:size]
    cx = cy = (size - 1) * 0.5
    r = np.sqrt((xs - cx) ** 2 + (ys - cy) ** 2) / (size * 0.5)
    ring = np.exp(-((r - 0.78) / 0.14) ** 2) * 0.95 + np.exp(-((r - 0.62) / 0.25) ** 2) * 0.28
    ring = np.where(r > 0.99, 0.0, np.clip(ring, 0.0, 1.0))
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[:, :, 0] = 255
    rgba[:, :, 1] = 224
    rgba[:, :, 2] = 138
    rgba[:, :, 3] = (ring * 255).astype(np.uint8)
    Image.fromarray(rgba, mode="RGBA").save(OUT_DIR / "node_glow_ring.png", "PNG")

    # 2. 名将录破框立绘背光晕（512x512）
    s2 = 512
    ys2, xs2 = np.mgrid[0:s2, 0:s2]
    cx2 = cy2 = (s2 - 1) * 0.5
    r2 = np.sqrt((xs2 - cx2) ** 2 + (ys2 - cy2) ** 2) / (s2 * 0.5)
    aura = np.clip(1.0 - r2, 0.0, 1.0) ** 2.1
    rgba2 = np.zeros((s2, s2, 4), dtype=np.uint8)
    rgba2[:, :, 0] = 255
    rgba2[:, :, 1] = 246
    rgba2[:, :, 2] = 224
    rgba2[:, :, 3] = (aura * 210).astype(np.uint8)
    Image.fromarray(rgba2, mode="RGBA").save(OUT_DIR / "hero_aura_glow.png", "PNG")


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # 1. 8 枚主功能与分支大纹章
    slice_grid(
        RAW_DIR / "ui_emblems_sheet.jpg", 4, 2,
        [
            "emblem_branch_offense", "emblem_branch_economy", "emblem_branch_stratagem", "emblem_branch_synergy",
            "emblem_dock_roster", "emblem_dock_achievements", "emblem_dock_doctrine", "emblem_merit_token",
        ],
        out_size=256,
    )

    # 2. 12 枚军略星图节点专属纹章（按行读取，4 列对应 4 分支）
    slice_grid(
        RAW_DIR / "ui_doctrine_nodes_sheet.jpg", 4, 3,
        [
            "node_doc_off_damage", "node_doc_eco_gold", "node_doc_str_charge", "node_doc_syn_combo_cd",
            "node_doc_off_pierce", "node_doc_eco_discount", "node_doc_str_radius", "node_doc_syn_combo_dmg",
            "node_doc_off_range", "node_doc_eco_castle", "node_doc_str_reroll", "node_doc_syn_status",
        ],
        out_size=256,
    )

    # 3. 6 枚武将定位与功勋印章
    slice_grid(
        RAW_DIR / "ui_roles_seals_sheet.jpg", 3, 2,
        [
            "role_breaker", "role_aoe", "role_blocker",
            "role_support", "role_flex", "seal_merit_crest",
        ],
        out_size=256,
    )

    # 4. 对称雕花古铜九宫格面板框（深墨 + 暖宣纸）
    build_ornate_frames()

    # 5. 4 套立体漆金九宫格按钮 + 资源胶囊
    make_bevel_button("btn_crimson_9slice", (196, 66, 46), (156, 42, 30), (108, 24, 18), (242, 212, 146), (156, 114, 58))
    make_bevel_button("btn_jade_9slice", (52, 114, 92), (34, 84, 68), (20, 56, 46), (234, 206, 142), (144, 108, 56))
    make_bevel_button("btn_ink_9slice", (34, 66, 62), (20, 46, 44), (12, 30, 30), (206, 174, 114), (118, 88, 48))
    make_bevel_button("btn_mist_9slice", (246, 236, 212), (228, 212, 178), (200, 180, 142), (196, 152, 86), (134, 96, 48))
    make_bevel_button("pill_capsule_9slice", (24, 54, 50), (14, 36, 35), (10, 26, 26), (224, 190, 122), (138, 102, 52), corner_cut=24)

    # 6. 辉光贴图
    make_glow_textures()

    files = sorted(OUT_DIR.glob("*.png"))
    print(f"Commercial UI skin pack built: {len(files)} PNG assets -> {OUT_DIR}")


if __name__ == "__main__":
    main()
