"""商业级国风 UI V2 美术资产处理管线（Google Flow 2K 原图 -> Unity 运行时 PNG）。

输入：tools/ui_commercial_v2_raw/（不覆盖旧 tools/ui_commercial_raw/）
- ui_hero_plaques_sheet.jpg        (16:9, 3 行异形主副战牌 + 卷轴横幅，纯黑外底)
- tactics_art_sheet_1.jpg          (16:9, 3×2 网格，军策绘卷 01~06)
- tactics_art_sheet_2.jpg          (16:9, 3×2 网格，军策绘卷 07~12)
- ui_combat_status_icons_sheet.jpg (16:9, 4×2 网格，8 枚战斗状态与流派金石微标，纯黑外底)
- endless_lobby_bg_raw.jpg         (16:9, 无尽演武专属「烽火点将台」大厅全景底图)
- result_mvp_backdrop_raw.jpg      (3:4, 战役结算左栏「云山旌旗演武台」竖幅背景)

输出：
- UnityGame/Assets/Resources/Game/UiSkin/Commercial/
  - plaque_campaign_crimson.png (880×260 RGBA)
  - plaque_endless_jade.png     (760×200 RGBA)
  - banner_scroll_title.png     (1200×240 RGBA)
  - icon_status_armor.png / burn / frost / stun / poison / shield / edict / synergy (128×128 RGBA)
  - endless_lobby_bg.png        (1920×1080 RGB)
  - result_mvp_backdrop.png     (600×976 RGB)
- UnityGame/Assets/Resources/Game/TacticsArt/
  - tactic_art_01.png ~ tactic_art_12.png (512×288 RGB)
"""
from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/ui_commercial_v2_raw"
COMMERCIAL_OUT = ROOT / "UnityGame/Assets/Resources/Game/UiSkin/Commercial"
TACTICS_OUT = ROOT / "UnityGame/Assets/Resources/Game/TacticsArt"

PLAQUE_SPECS = [
    ("plaque_campaign_crimson.png", (880, 260)),
    ("plaque_endless_jade.png", (760, 200)),
    ("banner_scroll_title.png", (1200, 240)),
]

STATUS_ICON_NAMES = [
    "icon_status_armor",
    "icon_status_burn",
    "icon_status_frost",
    "icon_status_stun",
    "icon_status_poison",
    "icon_status_shield",
    "icon_status_edict",
    "icon_status_synergy",
]


def remove_outer_black(rgb_img: Image.Image, dark_threshold: int = 20, feather_hi: int = 44) -> Image.Image:
    """从图像四边向内泛洪去除纯黑外底，保护主体内部暗色像素并对紧邻外底的过渡带柔和抗锯齿。"""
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

    bg_mask = Image.fromarray(np.where(visited, 255, 0).astype(np.uint8), mode="L")
    dilated = np.array(bg_mask.filter(ImageFilter.MaxFilter(5))) > 0
    fringe = dilated & (~visited) & (max_c < feather_hi)
    if np.any(fringe):
        t = np.clip(
            (max_c[fringe].astype(np.float32) - dark_threshold) / max(1.0, float(feather_hi - dark_threshold)),
            0.0,
            1.0,
        )
        alpha[fringe] = (t * 255.0).astype(np.uint8)

    rgba = np.dstack([arr, alpha])
    return Image.fromarray(rgba, mode="RGBA")


def trim_and_fit(rgba: Image.Image, target_size: tuple[int, int], pad_px: int = 4) -> Image.Image:
    """裁去多余透明边并等比居中贴入目标画幅，外缘保留透明安全边防止采样伪影。"""
    alpha = np.array(rgba.split()[-1])
    ys, xs = np.where(alpha > 16)
    tw, th = target_size
    if len(xs) == 0:
        return Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    crop = rgba.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
    cw, ch = crop.size
    inner_w = max(1, tw - 2 * pad_px)
    inner_h = max(1, th - 2 * pad_px)
    scale = min(inner_w / max(1, cw), inner_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    canvas.paste(resized, ((tw - nw) // 2, (th - nh) // 2), resized)
    return canvas


def find_horizontal_bands(rgb_img: Image.Image, expected: int = 3, row_threshold: int = 24) -> list[tuple[int, int]]:
    """通过水平行亮度投影精确分离纯黑底上的 3 行横幅/战牌。"""
    arr = np.array(rgb_img.convert("RGB"), dtype=np.uint8)
    row_active = arr.max(axis=2).max(axis=1) > row_threshold
    bands: list[tuple[int, int]] = []
    in_band = False
    start = 0
    for y, active in enumerate(row_active):
        if active and not in_band:
            start = y
            in_band = True
        elif not active and in_band:
            if y - start >= 40:
                bands.append((start, y))
            in_band = False
    if in_band and len(row_active) - start >= 40:
        bands.append((start, len(row_active)))
    if len(bands) != expected:
        h = rgb_img.height
        step = h / expected
        bands = [(int(round(i * step)), int(round((i + 1) * step))) for i in range(expected)]
    return bands


def build_hero_plaques() -> None:
    src = RAW_DIR / "ui_hero_plaques_sheet.jpg"
    img = Image.open(src).convert("RGB")
    bands = find_horizontal_bands(img, expected=3)
    h = img.height
    for (y0, y1), (filename, size) in zip(bands, PLAQUE_SPECS):
        pad_y = 14
        crop = img.crop((0, max(0, y0 - pad_y), img.width, min(h, y1 + pad_y)))
        clean = remove_outer_black(crop, dark_threshold=20, feather_hi=44)
        fitted = trim_and_fit(clean, size, pad_px=6)
        fitted.save(COMMERCIAL_OUT / filename, "PNG")


def crop_aspect_center(img: Image.Image, target_w: int, target_h: int) -> Image.Image:
    w, h = img.size
    target_ratio = target_w / float(target_h)
    cur_ratio = w / float(h)
    if cur_ratio > target_ratio:
        nw = int(round(h * target_ratio))
        x0 = (w - nw) // 2
        img = img.crop((x0, 0, x0 + nw, h))
    elif cur_ratio < target_ratio:
        nh = int(round(w / target_ratio))
        y0 = (h - nh) // 2
        img = img.crop((0, y0, w, y0 + nh))
    return img.resize((target_w, target_h), Image.Resampling.LANCZOS)


def build_tactics_art() -> None:
    TACTICS_OUT.mkdir(parents=True, exist_ok=True)
    idx = 1
    for sheet_name in ("tactics_art_sheet_1.jpg", "tactics_art_sheet_2.jpg"):
        img = Image.open(RAW_DIR / sheet_name).convert("RGB")
        w, h = img.size
        cols, rows = 3, 2
        cell_w = w / cols
        cell_h = h / rows
        # 单元格四边内缩 14px，彻底消除 2K 原图中的细黑网格分割线
        inset = 14
        for r in range(rows):
            for c in range(cols):
                x0 = int(round(c * cell_w)) + inset
                y0 = int(round(r * cell_h)) + inset
                x1 = int(round((c + 1) * cell_w)) - inset
                y1 = int(round((r + 1) * cell_h)) - inset
                cell = img.crop((x0, y0, x1, y1))
                out = crop_aspect_center(cell, 512, 288)
                out.save(TACTICS_OUT / f"tactic_art_{idx:02d}.png", "PNG")
                idx += 1


def build_status_icons() -> None:
    img = Image.open(RAW_DIR / "ui_combat_status_icons_sheet.jpg").convert("RGB")
    w, h = img.size
    cols, rows = 4, 2
    cell_w = w / cols
    cell_h = h / rows
    for idx, name in enumerate(STATUS_ICON_NAMES):
        r = idx // cols
        c = idx % cols
        x0 = int(round(c * cell_w))
        y0 = int(round(r * cell_h))
        x1 = int(round((c + 1) * cell_w))
        y1 = int(round((r + 1) * cell_h))
        cell = img.crop((x0, y0, x1, y1))
        clean = remove_outer_black(cell, dark_threshold=18, feather_hi=42)
        fitted = trim_and_fit(clean, (128, 128), pad_px=8)
        fitted.save(COMMERCIAL_OUT / f"{name}.png", "PNG")


def build_endless_lobby_bg() -> None:
    img = Image.open(RAW_DIR / "endless_lobby_bg_raw.jpg").convert("RGB")
    out = crop_aspect_center(img, 1920, 1080)
    arr = np.array(out, dtype=np.float32)
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w]
    nx = (xx / (w - 1.0)) * 2.0 - 1.0
    ny = (yy / (h - 1.0)) * 2.0 - 1.0
    dist = np.sqrt(nx * nx * 0.72 + ny * ny * 0.95)
    # 轻微外围暗角压暗（最多 16%），保持前景卡片与顶部标题高对比度
    vignette = 1.0 - np.clip((dist - 0.55) / 0.85, 0.0, 1.0) * 0.16
    arr *= vignette[:, :, None]
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB").save(
        COMMERCIAL_OUT / "endless_lobby_bg.png", "PNG"
    )


def build_result_mvp_backdrop() -> None:
    src = RAW_DIR / "result_mvp_backdrop_raw.jpg"
    if not src.exists():
        print(f"[SKIP] 待生成原图尚不存在：{src.name}")
        return
    img = Image.open(src).convert("RGB")
    out = crop_aspect_center(img, 600, 976)
    arr = np.array(out, dtype=np.float32)
    h, w, _ = arr.shape
    pine_dark = np.array([12.0, 30.0, 29.0], dtype=np.float32)

    # 顶部 15% 柔和深松墨渐隐，确保“本局柱石”淡金细线标题在晨曦云层上清晰可读
    top_h = int(round(h * 0.15))
    top_t = np.linspace(0.52, 0.0, top_h, dtype=np.float32)[:, None, None]
    arr[:top_h] = arr[:top_h] * (1.0 - top_t) + pine_dark * top_t

    # 底部 30% 柔和深松墨渐隐，确保下方武将名、定位与 5 枚守将小头像清晰可读
    bot_h = int(round(h * 0.30))
    bot_t = np.linspace(0.0, 0.86, bot_h, dtype=np.float32)[:, None, None]
    arr[h - bot_h :] = arr[h - bot_h :] * (1.0 - bot_t) + pine_dark * bot_t

    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB").save(
        COMMERCIAL_OUT / "result_mvp_backdrop.png", "PNG"
    )


def verify_outputs(allow_missing_mvp: bool = False) -> list[str]:
    issues: list[str] = []

    # 1. 异形战牌与卷轴横幅（RGBA，外缘透明，主体占幅合理）
    for filename, expected_size in PLAQUE_SPECS:
        p = COMMERCIAL_OUT / filename
        if not p.exists():
            issues.append(f"缺失产物：{p}")
            continue
        im = Image.open(p).convert("RGBA")
        if im.size != expected_size:
            issues.append(f"尺寸不符：{filename} 实为 {im.size}，预期 {expected_size}")
        alpha = np.array(im.split()[-1])
        border_max = int(max(alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()))
        if border_max > 0:
            issues.append(f"透明外缘漏抠：{filename} 四周最大 alpha={border_max}")
        ratio = float((alpha > 16).mean())
        if not (0.28 <= ratio <= 0.94):
            issues.append(f"主体占比异常：{filename} 非透明占比={ratio:.3f}")

    # 2. 8 枚状态微标（128×128 RGBA）
    for name in STATUS_ICON_NAMES:
        p = COMMERCIAL_OUT / f"{name}.png"
        if not p.exists():
            issues.append(f"缺失状态图标：{p}")
            continue
        im = Image.open(p).convert("RGBA")
        if im.size != (128, 128):
            issues.append(f"图标尺寸不符：{p.name} 实为 {im.size}")
        alpha = np.array(im.split()[-1])
        border_max = int(max(alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()))
        if border_max > 0:
            issues.append(f"图标外缘漏抠：{p.name} 四周最大 alpha={border_max}")
        ratio = float((alpha > 16).mean())
        if not (0.25 <= ratio <= 0.92):
            issues.append(f"图标主体占比异常：{p.name} 非透明占比={ratio:.3f}")

    # 3. 12 幅军策绘卷（512×288 RGB，四边 2px 不得残留纯黑分割线）
    for i in range(1, 13):
        p = TACTICS_OUT / f"tactic_art_{i:02d}.png"
        if not p.exists():
            issues.append(f"缺失军策绘卷：{p}")
            continue
        im = Image.open(p).convert("RGB")
        if im.size != (512, 288):
            issues.append(f"军策绘卷尺寸不符：{p.name} 实为 {im.size}")
        arr = np.array(im, dtype=np.uint8)
        edges = [
            arr[:2, :, :].mean(),
            arr[-2:, :, :].mean(),
            arr[:, :2, :].mean(),
            arr[:, -2:, :].mean(),
        ]
        if min(edges) < 6.0:
            issues.append(f"军策绘卷边缘疑残留黑分隔线：{p.name} edges={[round(v, 1) for v in edges]}")

    # 4. 两张大背景
    bg_specs = [("endless_lobby_bg.png", (1920, 1080), False), ("result_mvp_backdrop.png", (600, 976), allow_missing_mvp)]
    for filename, expected_size, optional in bg_specs:
        p = COMMERCIAL_OUT / filename
        if not p.exists():
            if not optional:
                issues.append(f"缺失背景产物：{p}")
            continue
        im = Image.open(p).convert("RGB")
        if im.size != expected_size:
            issues.append(f"背景尺寸不符：{filename} 实为 {im.size}，预期 {expected_size}")

    return issues


def main() -> int:
    parser = argparse.ArgumentParser(description="商业级国风 UI V2 美术资产去背切图与校验")
    parser.add_argument("--verify-only", action="store_true", help="仅校验现有运行时产物，不重新切图")
    parser.add_argument("--allow-missing-mvp", action="store_true", help="允许第 6 张结算竖幅背景尚未就位")
    args = parser.parse_args()

    COMMERCIAL_OUT.mkdir(parents=True, exist_ok=True)
    TACTICS_OUT.mkdir(parents=True, exist_ok=True)

    if not args.verify_only:
        build_hero_plaques()
        build_tactics_art()
        build_status_icons()
        build_endless_lobby_bg()
        build_result_mvp_backdrop()

    issues = verify_outputs(allow_missing_mvp=args.allow_missing_mvp)
    if issues:
        for line in issues:
            print("FAIL:", line)
        return 1
    print("commercial_ui_v2 verify OK (3 plaques, 12 tactics art, 8 status icons, 2 backdrops)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
