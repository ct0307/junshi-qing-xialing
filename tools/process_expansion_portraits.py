"""批量将 Google Flow 原始生图（19 名新武将 + 3 套透明发光特效）去背/提纯并导入 Unity Resources。

用法：
  python tools/process_expansion_portraits.py                # 处理 tools/expansion_art_raw/ 下所有已存在原图
  python tools/process_expansion_portraits.py --check-assets # 检查 19 将立绘/头像与 3 套特效是否全部就位且透明干净
"""
from __future__ import annotations

import argparse
import collections
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/expansion_art_raw"
PROMPTS_FILE = ROOT / "tools/expansion_art_prompts.json"
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
CHAR_DIR = GAME_DIR / "CharactersRelief"
PORTRAIT_DIR = GAME_DIR / "PortraitsRefined"
VFX_DIR = GAME_DIR / "EffectsRelief"

CHAR_SIZE = 768
PORTRAIT_SIZE = 256
VFX_SIZE = 512


def find_raw(asset_id: str) -> Path | None:
    for ext in (".png", ".jpg", ".jpeg", ".webp"):
        p = RAW_DIR / f"{asset_id}{ext}"
        if p.exists():
            return p
    return None


def remove_white_background_flood(img: Image.Image) -> Image.Image:
    """对纯白/浅灰底人物立绘做边缘连通域洪泛去背 + 抗锯齿羽化，保护内部白色铠甲与高光。"""
    rgba = img.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    h, w, _ = arr.shape

    # 如果原图四周已经透明，直接保留
    corners = np.concatenate([
        arr[0, :, 3], arr[-1, :, 3], arr[:, 0, 3], arr[:, -1, 3]
    ])
    if np.mean(corners < 20) > 0.8:
        return rgba

    # 估计背景色（取四边中位数 RGB）
    border_rgb = np.concatenate([
        arr[0, :, :3], arr[-1, :, :3], arr[:, 0, :3], arr[:, -1, :3]
    ], axis=0)
    bg_rgb = np.median(border_rgb, axis=0)

    rgb = arr[:, :, :3]
    diff = np.sqrt(np.sum((rgb - bg_rgb) ** 2, axis=-1))
    sat = np.max(rgb, axis=-1) - np.min(rgb, axis=-1)
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]

    # 背景判定：接近四边背景色且低饱和度
    bg_candidate = (diff < 46.0) & (sat < 36.0) & (lum > 185.0)

    visited = np.zeros((h, w), dtype=bool)
    q = collections.deque()
    for x in range(w):
        if bg_candidate[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if bg_candidate[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_candidate[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if bg_candidate[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and bg_candidate[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = arr[:, :, 3].copy()
    alpha[visited] = 0.0

    # 补充清理被弓弦/手臂/长兵器围住的“绝对纯白封闭背景洞”（不伤带明暗厚涂的白披风/银甲）
    pure_white = (~visited) & (np.min(rgb, axis=-1) > 243.0) & (sat < 10.0)
    hole_seen = np.zeros((h, w), dtype=bool)
    hole_mask = np.zeros((h, w), dtype=bool)
    ys_pw, xs_pw = np.where(pure_white)
    for start_y, start_x in zip(ys_pw.tolist(), xs_pw.tolist()):
        if hole_seen[start_y, start_x]:
            continue
        comp = []
        hq = collections.deque([(start_y, start_x)])
        hole_seen[start_y, start_x] = True
        while hq:
            cy, cx = hq.popleft()
            comp.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and not hole_seen[ny, nx] and pure_white[ny, nx]:
                    hole_seen[ny, nx] = True
                    hq.append((ny, nx))
        # 只清理面积 >= 80 像素的纯白封闭洞（避开铠甲微小高光点）
        if len(comp) >= 80:
            for cy, cx in comp:
                hole_mask[cy, cx] = True

    removed = visited | hole_mask
    alpha[removed] = 0.0

    # 对与背景接壤的 2 像素过渡边缘做柔化去白边
    dilated = removed.copy()
    for _ in range(2):
        up = np.pad(dilated[1:, :], ((0, 1), (0, 0)))
        dn = np.pad(dilated[:-1, :], ((1, 0), (0, 0)))
        lt = np.pad(dilated[:, 1:], ((0, 0), (0, 1)))
        rt = np.pad(dilated[:, :-1], ((0, 0), (1, 0)))
        dilated = dilated | up | dn | lt | rt
    fringe = dilated & (~removed)
    fringe_soft = np.clip((diff - 18.0) / 42.0, 0.0, 1.0)
    alpha[fringe] = np.minimum(alpha[fringe], fringe_soft[fringe] * 255.0)

    # 清除极孤立噪点
    out = arr.copy()
    out[:, :, 3] = alpha
    res = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGBA")
    return res


def normalize_character(rgba: Image.Image) -> tuple[Image.Image, Image.Image]:
    """标准化为 768x768 透明立绘 + 256x256 居中头肩头像。"""
    alpha = np.array(rgba)[:, :, 3]
    ys, xs = np.where(alpha > 24)
    if len(xs) == 0 or len(ys) == 0:
        raise ValueError("去背后未检测到有效人物主体像素")
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = rgba.crop((x0, y0, x1, y1))

    # 1. 768x768 立绘：留约 12% 边距，底部基线落在约 89% 处（与 guan_yu.png 对齐）
    cw, ch = crop.size
    max_w = int(CHAR_SIZE * 0.80)
    max_h = int(CHAR_SIZE * 0.78)
    scale = min(max_w / cw, max_h / ch)
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)

    char_canvas = Image.new("RGBA", (CHAR_SIZE, CHAR_SIZE), (0, 0, 0, 0))
    px = (CHAR_SIZE - nw) // 2
    py = int(CHAR_SIZE * 0.89) - nh
    py = max(int(CHAR_SIZE * 0.06), min(CHAR_SIZE - nh - 8, py))
    # 直接拷贝 RGBA 像素到透明空画布，避免传入 mask 导致半透明边缘 Alpha 平方变暗
    char_canvas.paste(resized, (px, py))

    # 2. 256x256 头像：聚焦人物主体上部 52% 头肩区域，带轻微古卷底色便于卡片裁切
    head_h = int(round(ch * 0.52))
    side = max(head_h, int(round(cw * 0.56)))
    side = min(side, max(cw, ch))
    # 用顶部 35% 区域质心找水平头部中心（避免长兵器拉偏中心）
    top_slice = alpha[y0 : y0 + max(1, int(ch * 0.35)), x0:x1]
    _, top_xs = np.where(top_slice > 24)
    head_cx = int(np.median(top_xs)) if len(top_xs) > 0 else cw // 2

    hx0 = max(0, min(cw - side, head_cx - side // 2))
    hy0 = max(0, int(ch * 0.01))
    hx1 = min(cw, hx0 + side)
    hy1 = min(ch, hy0 + side)
    head_crop = crop.crop((hx0, hy0, hx1, hy1))

    # 保持等比贴入 256x256 透明正方形，顶部微留气口
    hw, hh = head_crop.size
    pscale = min((PORTRAIT_SIZE - 16) / hw, (PORTRAIT_SIZE - 16) / hh)
    pnw, pnh = max(1, int(round(hw * pscale))), max(1, int(round(hh * pscale)))
    head_resized = head_crop.resize((pnw, pnh), Image.Resampling.LANCZOS)
    portrait_canvas = Image.new("RGBA", (PORTRAIT_SIZE, PORTRAIT_SIZE), (0, 0, 0, 0))
    portrait_canvas.paste(head_resized, ((PORTRAIT_SIZE - pnw) // 2, (PORTRAIT_SIZE - pnh) // 2))

    return char_canvas, portrait_canvas


def extract_glowing_vfx(img: Image.Image) -> Image.Image:
    """将纯黑底（或纯白底）发光特效图提纯为无杂边透明 RGBA 512x512 特效贴图；已有透明通道直接保留。"""
    rgba = img.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    border_alpha = np.concatenate([
        arr[0, :, 3], arr[-1, :, 3], arr[:, 0, 3], arr[:, -1, 3]
    ])
    if float(np.mean(border_alpha < 20.0)) > 0.8:
        return rgba.resize((VFX_SIZE, VFX_SIZE), Image.Resampling.LANCZOS)

    border_rgb = np.concatenate([
        arr[0, :, :3], arr[-1, :, :3], arr[:, 0, :3], arr[:, -1, :3]
    ], axis=0)
    border_lum = float(np.median(0.299 * border_rgb[:, 0] + 0.587 * border_rgb[:, 1] + 0.114 * border_rgb[:, 2]))

    if border_lum < 90.0:
        # 黑底发光模式：以最大通道亮度提取纯净发光 Alpha，并反解预乘颜色消除黑边
        rgb = arr[:, :, :3]
        max_ch = np.max(rgb, axis=-1)
        alpha = np.clip((max_ch - 14.0) / 185.0, 0.0, 1.0) ** 0.85
        # 边缘衰减避免切图硬框
        h, w = alpha.shape
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        rr = np.sqrt(((xx - w * 0.5) / (w * 0.48)) ** 2 + ((yy - h * 0.5) / (h * 0.48)) ** 2)
        edge_fade = np.clip((1.02 - rr) / 0.14, 0.0, 1.0)
        alpha = alpha * edge_fade
        safe_a = np.maximum(alpha[:, :, None], 0.08)
        unpremult = np.clip(rgb / safe_a, 0.0, 255.0)
        out = np.concatenate([unpremult, (alpha * 255.0)[:, :, None]], axis=-1)
        res = Image.fromarray(out.astype(np.uint8), mode="RGBA")
    else:
        res = remove_white_background_flood(rgba)

    return res.resize((VFX_SIZE, VFX_SIZE), Image.Resampling.LANCZOS)


def check_assets(manifest: dict) -> int:
    missing = []
    bad_alpha = []
    if len(manifest.get("heroes", [])) != 19 or len(manifest.get("vfx", [])) != 3:
        bad_alpha.append(f"清单数量异常: heroes={len(manifest.get('heroes', []))}, vfx={len(manifest.get('vfx', []))}")

    def verify_png(path: Path, expected_size: int, min_cov: float, max_cov: float) -> None:
        if not path.exists():
            missing.append(str(path.relative_to(ROOT)))
            return
        im = Image.open(path).convert("RGBA")
        if im.size != (expected_size, expected_size):
            bad_alpha.append(f"{path.name} 尺寸={im.size} 预期=({expected_size},{expected_size})")
            return
        arr = np.array(im)
        corners = [int(arr[0, 0, 3]), int(arr[0, -1, 3]), int(arr[-1, 0, 3]), int(arr[-1, -1, 3])]
        if max(corners) > 25:
            bad_alpha.append(f"{path.name} 四角不透明={corners}")
        cov = float(np.mean(arr[:, :, 3] > 32))
        if cov < min_cov or cov > max_cov:
            bad_alpha.append(f"{path.name} 有效覆盖率异常={cov:.3f}")

    for item in manifest["heroes"]:
        hid = item["id"]
        verify_png(CHAR_DIR / f"{hid}.png", CHAR_SIZE, 0.08, 0.72)
        verify_png(PORTRAIT_DIR / f"{hid}.png", PORTRAIT_SIZE, 0.15, 0.96)
    for item in manifest["vfx"]:
        vid = item["id"]
        verify_png(VFX_DIR / f"{vid}.png", VFX_SIZE, 0.10, 0.92)

    if missing:
        print(f"MISSING ({len(missing)}):")
        for m in missing:
            print("  -", m)
    if bad_alpha:
        print(f"BAD_ALPHA ({len(bad_alpha)}):")
        for b in bad_alpha:
            print("  -", b)
    if not missing and not bad_alpha:
        print(f"OK: 全部 {len(manifest['heroes'])} 名新武将立绘/头像与 {len(manifest['vfx'])} 套特效透明校验通过")
        return 0
    return 1


def main() -> None:
    parser = argparse.ArgumentParser(description="处理 Google Flow 新武将立绘与发光特效")
    parser.add_argument("--check-assets", action="store_true", help="仅检查目标资源是否齐全且透明")
    parser.add_argument("--only", nargs="*", help="仅处理指定 asset id")
    args = parser.parse_args()

    manifest = json.loads(PROMPTS_FILE.read_text(encoding="utf-8"))
    if args.check_assets:
        raise SystemExit(check_assets(manifest))

    RAW_DIR.mkdir(parents=True, exist_ok=True)
    CHAR_DIR.mkdir(parents=True, exist_ok=True)
    PORTRAIT_DIR.mkdir(parents=True, exist_ok=True)
    VFX_DIR.mkdir(parents=True, exist_ok=True)

    only_set = set(args.only) if args.only else None
    processed = 0

    for item in manifest["heroes"]:
        hid = item["id"]
        if only_set and hid not in only_set:
            continue
        raw = find_raw(hid)
        if raw is None:
            continue
        img = Image.open(raw)
        clean = remove_white_background_flood(img)
        char_img, port_img = normalize_character(clean)
        char_img.save(CHAR_DIR / f"{hid}.png", format="PNG")
        port_img.save(PORTRAIT_DIR / f"{hid}.png", format="PNG")
        print(f"Processed hero {hid} ({item['name']}) -> CharactersRelief & PortraitsRefined")
        processed += 1

    for item in manifest["vfx"]:
        vid = item["id"]
        if only_set and vid not in only_set:
            continue
        raw = find_raw(vid)
        if raw is None:
            continue
        img = Image.open(raw)
        vfx_img = extract_glowing_vfx(img)
        vfx_img.save(VFX_DIR / f"{vid}.png", format="PNG")
        print(f"Processed vfx {vid} ({item['name']}) -> EffectsRelief")
        processed += 1

    print(f"Done: 共处理 {processed} 项资产（原始目录：{RAW_DIR}）")


if __name__ == "__main__":
    main()
