"""生成 3 套第一批扩容专属高燃国风透明发光特效贴图至 Game/EffectsRelief/。"""
from __future__ import annotations

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
VFX_DIR = ROOT / "UnityGame/Assets/Resources/Game/EffectsRelief"
SIZE = 512


def make_poison_mist() -> Image.Image:
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    cx = cy = SIZE * 0.5
    dx = (x - cx) / (SIZE * 0.48)
    dy = (y - cy) / (SIZE * 0.48)
    r = np.sqrt(dx * dx + dy * dy)
    theta = np.arctan2(dy, dx)

    swirl = 0.5 + 0.5 * np.sin(theta * 3.0 + r * 7.5)
    wisps = 0.5 + 0.5 * np.cos(theta * 5.0 - r * 11.0)
    radial = np.clip(1.0 - r, 0.0, 1.0) ** 1.45
    ring = np.exp(-((r - 0.56) ** 2) / 0.045)
    alpha = np.clip((radial * (0.45 + 0.55 * swirl) + ring * 0.55 * wisps) * (r < 0.98), 0.0, 1.0)

    # 核心亮翠 -> 中层幽绿 -> 外圈深毒青
    core = np.clip(1.0 - r * 1.35, 0.0, 1.0)
    r_ch = (42.0 * (1.0 - core) + 145.0 * core + 35.0 * ring * wisps)
    g_ch = (165.0 * (1.0 - core) + 250.0 * core + 55.0 * swirl)
    b_ch = (95.0 * (1.0 - core) + 175.0 * core + 25.0 * ring)

    rgba = np.stack([
        np.clip(r_ch, 0, 255),
        np.clip(g_ch, 0, 255),
        np.clip(b_ch, 0, 255),
        np.clip(alpha * 235.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    img = Image.fromarray(rgba, mode="RGBA").filter(ImageFilter.GaussianBlur(radius=1.8))

    # 叠加亮点毒泡粒子
    draw = ImageDraw.Draw(img)
    for idx in range(18):
        ang = idx * (2.0 * math.pi / 18.0) + (idx % 3) * 0.22
        dist = 72 + (idx * 37) % 145
        px = cx + math.cos(ang) * dist
        py = cy + math.sin(ang) * dist
        rad = 4 + (idx % 4) * 2
        draw.ellipse((px - rad, py - rad, px + rad, py + rad), fill=(185, 255, 210, 210))
    return img


def make_shield_wall() -> Image.Image:
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    cx = cy = SIZE * 0.5
    nx = (x - cx) / (SIZE * 0.44)
    ny = (y - cy) / (SIZE * 0.44)

    # 弧形玄铁重盾结界 + 鎏金光栅柱
    arc = ny + 0.24 * (nx * nx)
    band = np.exp(-((arc) ** 2) / 0.085) * np.clip(1.0 - np.abs(nx) * 0.92, 0.0, 1.0)
    pillars = (0.5 + 0.5 * np.cos(nx * math.pi * 6.0)) ** 3.0
    rim = np.exp(-((np.abs(arc) - 0.24) ** 2) / 0.006) * np.clip(1.0 - np.abs(nx) * 0.9, 0.0, 1.0)
    core_glow = np.exp(-(nx * nx * 1.4 + arc * arc * 9.0))

    alpha = np.clip(band * (0.55 + 0.45 * pillars) + rim * 0.95 + core_glow * 0.45, 0.0, 1.0)
    gold_mix = np.clip(rim * 1.1 + pillars * 0.45 * band + core_glow * 0.5, 0.0, 1.0)

    r_ch = 95.0 * (1.0 - gold_mix) + 250.0 * gold_mix
    g_ch = 148.0 * (1.0 - gold_mix) + 216.0 * gold_mix
    b_ch = 198.0 * (1.0 - gold_mix) + 115.0 * gold_mix

    rgba = np.stack([
        np.clip(r_ch, 0, 255),
        np.clip(g_ch, 0, 255),
        np.clip(b_ch, 0, 255),
        np.clip(alpha * 245.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    img = Image.fromarray(rgba, mode="RGBA").filter(ImageFilter.GaussianBlur(radius=1.2))
    return img


def make_shockwave_gold() -> Image.Image:
    y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    cx = cy = SIZE * 0.5
    nx = (x - cx) / (SIZE * 0.46)
    ny = (y - cy) / (SIZE * 0.46)
    r = np.sqrt(nx * nx + ny * ny)
    theta = np.arctan2(ny, nx)

    # 炽金核心 + 朱红烈焰外缘冲击环 + 放射裂纹
    outer_ring = np.exp(-((r - 0.72) ** 2) / 0.016)
    inner_ring = np.exp(-((r - 0.44) ** 2) / 0.022)
    rays = (0.5 + 0.5 * np.cos(theta * 12.0 + r * 4.0)) ** 2.2 * np.clip(1.0 - r, 0.0, 1.0)
    alpha = np.clip(outer_ring * 0.95 + inner_ring * 0.75 + rays * 0.55, 0.0, 1.0) * (r < 0.98)

    hot = np.clip(inner_ring * 0.9 + outer_ring * 0.55 + rays * 0.3, 0.0, 1.0)
    r_ch = 235.0 * (1.0 - hot) + 255.0 * hot
    g_ch = 86.0 * (1.0 - hot) + 236.0 * hot
    b_ch = 42.0 * (1.0 - hot) + 158.0 * hot

    rgba = np.stack([
        np.clip(r_ch, 0, 255),
        np.clip(g_ch, 0, 255),
        np.clip(b_ch, 0, 255),
        np.clip(alpha * 245.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA").filter(ImageFilter.GaussianBlur(radius=1.1))


def main() -> None:
    VFX_DIR.mkdir(parents=True, exist_ok=True)
    outputs = {
        "vfx_poison_mist.png": make_poison_mist(),
        "vfx_shield_wall.png": make_shield_wall(),
        "vfx_shockwave_gold.png": make_shockwave_gold(),
    }
    for name, img in outputs.items():
        path = VFX_DIR / name
        img.save(path, format="PNG")
        assert img.size == (SIZE, SIZE) and img.mode == "RGBA"
        print(f"Generated {path} ({img.size[0]}x{img.size[1]} RGBA)")


if __name__ == "__main__":
    main()
