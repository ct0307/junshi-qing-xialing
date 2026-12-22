"""商业级国风 UI V3 封箱补强美术资产处理管线（Google Flow 2K 原图 -> Unity 运行时 PNG）。

输入：tools/ui_commercial_v3_raw/（不覆盖旧 tools/ui_commercial_raw/ 与 tools/ui_commercial_v2_raw/）
1. endless_skill_emblems_sheet.jpg  (16:9, 4×2 网格，8 枚无尽武技意象图，暗松墨纯底)
2. result_defeat_backdrop_raw.jpg   (3:4, 战役失败专属暮雨石台竖幅背景)
3. battle_hud_artifacts_sheet.jpg   (16:9, 3 行纯黑底：顶栏饰条、朱漆主按钮、青玉副按钮、底栏阵位槽)
4. parchment_ink_corners_sheet.jpg  (16:9, 可选，纯白底左右 2 组宣纸右下角淡墨水印)

输出：
- UnityGame/Assets/Resources/Game/EndlessSkillArt/
  - skill_art_01.png ~ skill_art_08.png (360×240 RGBA，四周柔和羽化渐变透明)
- UnityGame/Assets/Resources/Game/UiSkin/Commercial/
  - result_defeat_backdrop.png          (600×976 RGB)
  - hud_topbar_9slice.png               (RGBA + .meta spriteBorder)
  - hud_btn_crimson_9slice.png          (RGBA + .meta spriteBorder)
  - hud_btn_jade_9slice.png             (RGBA + .meta spriteBorder)
  - hud_slot_tray_9slice.png            (RGBA + .meta spriteBorder)
  - parchment_watermark_story.png       (512×360 RGBA，可选)
  - parchment_watermark_tactics.png     (512×360 RGBA，可选)
"""
from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path
import re
import uuid
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/ui_commercial_v3_raw"
COMMERCIAL_OUT = ROOT / "UnityGame/Assets/Resources/Game/UiSkin/Commercial"
SKILL_ART_OUT = ROOT / "UnityGame/Assets/Resources/Game/EndlessSkillArt"

HUD_SPECS = [
    # (输出文件名, 目标宽高, (left, bottom, right, top) 九宫格 border)
    ("hud_topbar_9slice.png", (512, 80), (44, 18, 44, 18)),
    ("hud_btn_crimson_9slice.png", (256, 82), (34, 18, 34, 18)),
    ("hud_btn_jade_9slice.png", (256, 82), (34, 18, 34, 18)),
    ("hud_slot_tray_9slice.png", (512, 80), (46, 18, 46, 18)),
]

WATERMARK_SPECS = [
    ("parchment_watermark_story.png", (512, 360)),
    ("parchment_watermark_tactics.png", (512, 360)),
]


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


def remove_outer_black(rgb_img: Image.Image, dark_threshold: int = 20, feather_hi: int = 44) -> Image.Image:
    """从四边泛洪去除纯黑外底，保护内部暗色像素并对边缘做平滑抗锯齿。"""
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


def trim_and_fit(rgba: Image.Image, target_size: tuple[int, int], pad_px: int = 2) -> Image.Image:
    alpha = np.array(rgba.split()[-1])
    ys, xs = np.where(alpha > 16)
    tw, th = target_size
    if len(xs) == 0:
        return Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    crop = rgba.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
    cw, ch = crop.size
    inner_w = max(1, tw - 2 * pad_px)
    inner_h = max(1, th - 2 * pad_px)
    # 对九宫格器物条适度贴满目标尺寸，保持四角清晰
    scale = min(inner_w / max(1, cw), inner_h / max(1, ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    canvas.paste(resized, ((tw - nw) // 2, (th - nh) // 2), resized)
    return canvas


def ensure_9slice_meta(png_path: Path, border: tuple[int, int, int, int]) -> None:
    """为 Unity Resources 下的九宫格 PNG 创建或更新 .meta spriteBorder (x=L, y=B, z=R, w=T)。"""
    left, bottom, right, top = border
    meta_path = png_path.with_suffix(png_path.suffix + ".meta")
    border_line = f"  spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}"
    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8")
        if re.search(r"^\s*textureType:\s*\d+", text, flags=re.M):
            text = re.sub(r"^\s*textureType:\s*\d+", "  textureType: 8", text, flags=re.M)
        if re.search(r"^\s*spriteBorder:\s*\{[^}]*\}", text, flags=re.M):
            text = re.sub(r"^\s*spriteBorder:\s*\{[^}]*\}", border_line, text, flags=re.M)
        else:
            text = text + "\n" + border_line + "\n"
        meta_path.write_text(text, encoding="utf-8")
        return

    guid = uuid.uuid4().hex
    content = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    version: 1
  physicsShape: []
  bones: []
  spriteID:
  internalID: 0
  vertices: []
  indices:
  edges: []
  weights: []
  secondaryTextures: []
  spriteCustomMetadata:
    entries: []
  nameFileIdTable: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    meta_path.write_text(content, encoding="utf-8")


def find_bands(active: np.ndarray, min_len: int, expected: int, total_len: int) -> list[tuple[int, int]]:
    bands: list[tuple[int, int]] = []
    in_band = False
    start = 0
    for i, flag in enumerate(active):
        if flag and not in_band:
            start = i
            in_band = True
        elif not flag and in_band:
            if i - start >= min_len:
                bands.append((start, i))
            in_band = False
    if in_band and len(active) - start >= min_len:
        bands.append((start, len(active)))
    if len(bands) != expected:
        step = total_len / float(expected)
        bands = [(int(round(i * step)), int(round((i + 1) * step))) for i in range(expected)]
    return bands


def build_skill_emblems() -> bool:
    src = RAW_DIR / "endless_skill_emblems_sheet.jpg"
    if not src.exists():
        print(f"[SKIP] 待生成原图尚不存在：{src.name}")
        return False
    SKILL_ART_OUT.mkdir(parents=True, exist_ok=True)
    img = Image.open(src).convert("RGB")
    w, h = img.size
    cols, rows = 4, 2
    cell_w = w / float(cols)
    cell_h = h / float(rows)
    inset = 16

    # 预先生成椭圆边缘羽化透明遮罩（无缝融入深松墨卡底）
    tw, th = 360, 240
    yy, xx = np.mgrid[0:th, 0:tw]
    nx = (xx / (tw - 1.0)) * 2.0 - 1.0
    ny = (yy / (th - 1.0)) * 2.0 - 1.0
    dist = np.sqrt(nx * nx * 0.92 + ny * ny * 1.02)
    feather = np.clip((1.02 - dist) / 0.34, 0.0, 1.0)
    # 平滑曲线，中心完全不透明，外缘渐隐为 0
    feather_alpha = (feather * feather * (3.0 - 2.0 * feather) * 255.0).astype(np.uint8)

    for idx in range(8):
        r = idx // cols
        c = idx % cols
        x0 = int(round(c * cell_w)) + inset
        y0 = int(round(r * cell_h)) + inset
        x1 = int(round((c + 1) * cell_w)) - inset
        y1 = int(round((r + 1) * cell_h)) - inset
        cell = img.crop((x0, y0, x1, y1))
        out_rgb = crop_aspect_center(cell, tw, th)
        arr = np.array(out_rgb, dtype=np.uint8)
        rgba = np.dstack([arr, feather_alpha])
        Image.fromarray(rgba, mode="RGBA").save(SKILL_ART_OUT / f"skill_art_{idx + 1:02d}.png", "PNG")
    print("[OK] 已导出 8 张无尽武技意象图到 EndlessSkillArt/")
    return True


def build_defeat_backdrop() -> bool:
    src = RAW_DIR / "result_defeat_backdrop_raw.jpg"
    if not src.exists():
        print(f"[SKIP] 待生成原图尚不存在：{src.name}")
        return False
    img = Image.open(src).convert("RGB")
    out = crop_aspect_center(img, 600, 976)
    arr = np.array(out, dtype=np.float32)
    h, _, _ = arr.shape
    pine_dark = np.array([12.0, 26.0, 29.0], dtype=np.float32)

    # 与 V2 result_mvp_backdrop 完全一致：顶部 15%、底部 30% 松墨平滑渐隐
    top_h = int(round(h * 0.15))
    top_t = np.linspace(0.55, 0.0, top_h, dtype=np.float32)[:, None, None]
    arr[:top_h] = arr[:top_h] * (1.0 - top_t) + pine_dark * top_t

    bot_h = int(round(h * 0.30))
    bot_t = np.linspace(0.0, 0.88, bot_h, dtype=np.float32)[:, None, None]
    arr[h - bot_h :] = arr[h - bot_h :] * (1.0 - bot_t) + pine_dark * bot_t

    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB").save(
        COMMERCIAL_OUT / "result_defeat_backdrop.png", "PNG"
    )
    print("[OK] 已导出失败暮雨石台底景 result_defeat_backdrop.png")
    return True


def build_hud_artifacts() -> bool:
    src = RAW_DIR / "battle_hud_artifacts_sheet.jpg"
    if not src.exists():
        print(f"[SKIP] 待生成原图尚不存在：{src.name}")
        return False
    img = Image.open(src).convert("RGB")
    arr = np.array(img, dtype=np.uint8)
    row_active = arr.max(axis=2).max(axis=1) > 22
    row_bands = find_bands(row_active, min_len=40, expected=3, total_len=img.height)

    pad_y = 14
    crops: list[Image.Image] = []
    # 行 1：顶栏饰条
    y0, y1 = row_bands[0]
    crops.append(img.crop((0, max(0, y0 - pad_y), img.width, min(img.height, y1 + pad_y))))

    # 行 2：左朱漆主按钮 / 右青玉副按钮
    y0, y1 = row_bands[1]
    mid_band = img.crop((0, max(0, y0 - pad_y), img.width, min(img.height, y1 + pad_y)))
    mid_arr = np.array(mid_band, dtype=np.uint8)
    col_active = mid_arr.max(axis=2).max(axis=0) > 22
    col_bands = find_bands(col_active, min_len=60, expected=2, total_len=mid_band.width)
    pad_x = 14
    for x0, x1 in col_bands:
        crops.append(mid_band.crop((max(0, x0 - pad_x), 0, min(mid_band.width, x1 + pad_x), mid_band.height)))

    # 行 3：无尽底栏阵位槽
    y0, y1 = row_bands[2]
    crops.append(img.crop((0, max(0, y0 - pad_y), img.width, min(img.height, y1 + pad_y))))

    for crop, (filename, target_size, border) in zip(crops, HUD_SPECS):
        clean = remove_outer_black(crop, dark_threshold=20, feather_hi=44)
        fitted = trim_and_fit(clean, target_size, pad_px=2)
        out_path = COMMERCIAL_OUT / filename
        fitted.save(out_path, "PNG")
        ensure_9slice_meta(out_path, border)
    print("[OK] 已导出 4 张战斗 HUD 九宫格器物皮肤与 .meta border")
    return True


def build_parchment_watermarks() -> bool:
    src = RAW_DIR / "parchment_ink_corners_sheet.jpg"
    if not src.exists():
        print(f"[SKIP] 可选水印原图尚不存在：{src.name}")
        return False
    img = Image.open(src).convert("RGB")
    w, h = img.size
    halves = [
        img.crop((0, 0, w // 2, h)),
        img.crop((w // 2, 0, w, h)),
    ]
    for half, (filename, target_size) in zip(halves, WATERMARK_SPECS):
        arr = np.array(half, dtype=np.float32)
        # 按亮度提取透明水墨通道，同时保留朱砂小红印色彩
        lum = (0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]) / 255.0
        sat = (arr.max(axis=2) - arr.min(axis=2)) / 255.0
        alpha = np.clip((0.975 - lum) * 3.8 + sat * 1.6, 0.0, 1.0)
        alpha = np.where(alpha < 0.05, 0.0, alpha)
        rgba_img = Image.fromarray(np.dstack([np.clip(arr, 0, 255).astype(np.uint8), (alpha * 255.0).astype(np.uint8)]), mode="RGBA")
        # 紧裁有效水墨区域并等比贴合画幅右下角，避免偏左留白
        a_arr = np.array(rgba_img.split()[-1])
        ys, xs = np.where(a_arr > 12)
        tw, th = target_size
        canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        if len(xs) > 0:
            crop = rgba_img.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
            cw, ch = crop.size
            scale = min((tw - 12) / float(max(1, cw)), (th - 12) / float(max(1, ch)))
            nw = max(1, int(round(cw * scale)))
            nh = max(1, int(round(ch * scale)))
            resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
            canvas.paste(resized, (tw - nw - 6, th - nh - 6), resized)
        canvas.save(COMMERCIAL_OUT / filename, "PNG")
    print("[OK] 已导出 2 张宣纸右下角水墨水印")
    return True


def verify_outputs(allow_missing: bool = False) -> list[str]:
    issues: list[str] = []

    # 1. 8 张无尽武技意象图
    for i in range(1, 9):
        p = SKILL_ART_OUT / f"skill_art_{i:02d}.png"
        if not p.exists():
            if not allow_missing:
                issues.append(f"缺失武技意象图：{p}")
            continue
        im = Image.open(p).convert("RGBA")
        if im.size != (360, 240):
            issues.append(f"武技图尺寸不符：{p.name} 实为 {im.size}")
        alpha = np.array(im.split()[-1])
        if alpha.mean() < 80:
            issues.append(f"武技图有效像素过少：{p.name} mean_alpha={alpha.mean():.1f}")

    # 2. 失败暮雨石台底景
    defeat_bg = COMMERCIAL_OUT / "result_defeat_backdrop.png"
    if not defeat_bg.exists():
        if not allow_missing:
            issues.append(f"缺失失败底景：{defeat_bg}")
    else:
        im = Image.open(defeat_bg).convert("RGB")
        if im.size != (600, 976):
            issues.append(f"失败底景尺寸不符：{defeat_bg.name} 实为 {im.size}")

    # 3. 4 张 HUD 九宫格皮肤及 .meta spriteBorder
    for filename, target_size, border in HUD_SPECS:
        p = COMMERCIAL_OUT / filename
        if not p.exists():
            if not allow_missing:
                issues.append(f"缺失 HUD 器物皮肤：{p}")
            continue
        im = Image.open(p).convert("RGBA")
        if im.size != target_size:
            issues.append(f"HUD 尺寸不符：{filename} 实为 {im.size}，预期 {target_size}")
        alpha = np.array(im.split()[-1])
        ratio = float((alpha > 16).mean())
        if not (0.28 <= ratio <= 0.98):
            issues.append(f"HUD 主体占比异常：{filename} 非透明占比={ratio:.3f}")
        meta = p.with_suffix(p.suffix + ".meta")
        if not meta.exists():
            issues.append(f"缺失九宫格 meta：{meta.name}")
        else:
            meta_txt = meta.read_text(encoding="utf-8")
            left, bottom, right, top = border
            expect = f"spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}"
            if expect not in meta_txt:
                issues.append(f"九宫格 border 不符：{meta.name} 未包含 {expect}")

    # 4. 可选 2 张宣纸水印（存在即校验）
    for filename, target_size in WATERMARK_SPECS:
        p = COMMERCIAL_OUT / filename
        if not p.exists():
            continue
        im = Image.open(p).convert("RGBA")
        if im.size != target_size:
            issues.append(f"水印尺寸不符：{filename} 实为 {im.size}，预期 {target_size}")
        alpha = np.array(im.split()[-1])
        ratio = float((alpha > 12).mean())
        if ratio < 0.02:
            issues.append(f"水印几乎空白：{filename} 非透明占比={ratio:.3f}")

    return issues


def main() -> int:
    parser = argparse.ArgumentParser(description="商业级国风 UI V3 美术资产切图与校验")
    parser.add_argument("--verify-only", action="store_true", help="仅校验现有运行时产物，不重新切图")
    parser.add_argument("--allow-missing", action="store_true", help="允许部分 V3 原图尚未就位")
    args = parser.parse_args()

    COMMERCIAL_OUT.mkdir(parents=True, exist_ok=True)

    if not args.verify_only:
        build_skill_emblems()
        build_defeat_backdrop()
        build_hud_artifacts()
        build_parchment_watermarks()

    issues = verify_outputs(allow_missing=args.allow_missing)
    if issues:
        for line in issues:
            print("FAIL:", line)
        return 1
    print("commercial_ui_v3 verify OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
