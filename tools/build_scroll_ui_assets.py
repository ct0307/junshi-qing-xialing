# -*- coding: utf-8 -*-
"""生成「柔和国风军事绘卷」高质感 UI 贴图资源（不修改 v3/v4 源稿）。

输出目录：UnityGame/Assets/Resources/Game/UiSkin/
- hud_haze_top.png       顶部多段平滑渐隐墨晕
- hud_haze_bottom.png    底部多段平滑渐隐墨晕
- hero_tile_bg.png       八角切角古铜金渐变将牌（常态，含玉墨径向底光）
- hero_tile_active.png   八角切角亮金将牌（选中/可升阶）
- hero_tile_name_fade.png 将牌底部柔和姓名衬底渐隐
- command_seal_orb.png   立体径向朱砂军印（常态，双内金环）
- command_seal_charged.png 立体炽热朱砂军印（满令）
- command_seal_glow.png  满令暖金径向柔光晕
- menu_header_wash.png   菜单与弹窗柔和墨韵渐变眉带（下沿羽化）
"""

import math
import os
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = os.path.join("UnityGame", "Assets", "Resources", "Game", "UiSkin")


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def lerp_rgba(c1, c2, t):
    return tuple(int(round(lerp(c1[i], c2[i], t))) for i in range(4))


def eval_stops(stops, t):
    if t <= stops[0][0]:
        return stops[0][1]
    for i in range(1, len(stops)):
        p0, c0 = stops[i - 1]
        p1, c1 = stops[i]
        if t <= p1:
            local = (t - p0) / max(1e-6, p1 - p0)
            return lerp_rgba(c0, c1, smoothstep(local))
    return stops[-1][1]


def make_vertical_gradient(width, height, stops, out_name):
    img = Image.new("RGBA", (width, height))
    px = img.load()
    for y in range(height):
        t = y / max(1, height - 1)
        col = eval_stops(stops, t)
        for x in range(width):
            px[x, y] = col
    path = os.path.join(OUT_DIR, out_name)
    img.save(path, "PNG")
    return path


def octagon_points(w, h, inset=0.0):
    # 对齐示意图八角盾形切角：polygon(10% 0,90% 0,100% 9%,100% 87%,92% 95%,50% 100%,8% 95%,0 87%,0 9%)
    l = inset
    r = w - 1 - inset
    t = inset
    b = h - 1 - inset
    iw = r - l
    ih = b - t
    return [
        (l + iw * 0.10, t),
        (l + iw * 0.90, t),
        (r, t + ih * 0.09),
        (r, t + ih * 0.87),
        (l + iw * 0.92, t + ih * 0.95),
        (l + iw * 0.50, b),
        (l + iw * 0.08, t + ih * 0.95),
        (l, t + ih * 0.87),
        (l, t + ih * 0.09),
    ]


def make_hero_tile(out_name, active=False):
    # 2x 超采样抗锯齿
    w, h = 512, 576
    outer_mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(outer_mask).polygon(octagon_points(w, h, 2.0), fill=255)

    inner_mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner_mask).polygon(octagon_points(w, h, 9.0), fill=255)

    rim_stops = (
        [(0.0, (255, 246, 172, 255)), (0.48, (242, 202, 108, 255)), (0.78, (214, 168, 78, 255)), (1.0, (255, 240, 158, 255))]
        if active
        else [(0.0, (234, 210, 150, 255)), (0.55, (166, 134, 78, 255)), (0.76, (133, 106, 56, 255)), (1.0, (224, 181, 118, 255))]
    )

    rim_img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rim_px = rim_img.load()
    for y in range(h):
        c = eval_stops(rim_stops, y / (h - 1))
        for x in range(w):
            rim_px[x, y] = c

    # 内部玉墨径向光底：center (50%, 24%)
    inner_img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    in_px = inner_img.load()
    cx, cy = w * 0.50, h * 0.24
    rx, ry = w * 0.62, h * 0.66
    c_center = (142, 158, 128, 255) if active else (119, 133, 113, 255)
    c_mid = (36, 74, 66, 255) if active else (32, 66, 59, 255)
    c_edge = (18, 46, 43, 255) if active else (18, 44, 41, 255)
    for y in range(h):
        dy = (y - cy) / ry
        for x in range(w):
            dx = (x - cx) / rx
            d = math.sqrt(dx * dx + dy * dy)
            if d < 0.65:
                col = lerp_rgba(c_center, c_mid, smoothstep(d / 0.65))
            else:
                col = lerp_rgba(c_mid, c_edge, smoothstep((d - 0.65) / 0.55))
            in_px[x, y] = col

    # 合成：外切角金框 + 内切角玉墨底 + 极细内暗边增强层次
    result = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    result.paste(rim_img, (0, 0), outer_mask)
    result.paste(inner_img, (0, 0), inner_mask)

    # 内凹暗环线
    bevel = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    pts = octagon_points(w, h, 10.0)
    ImageDraw.Draw(bevel).polygon(pts, outline=(10, 26, 25, 165), width=3)
    result = Image.alpha_composite(result, bevel)

    final = result.resize((256, 288), Image.Resampling.LANCZOS)
    path = os.path.join(OUT_DIR, out_name)
    final.save(path, "PNG")
    return path


def make_command_seal(out_name, charged=False):
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()
    cx, cy = size * 0.5, size * 0.5
    hx, hy = size * 0.45, size * 0.40  # 轻微左上高光偏移增强立体球感
    outer_r = size * 0.475

    c_hi = (242, 122, 56, 255) if charged else (196, 74, 46, 255)
    c_mid = (204, 58, 30, 255) if charged else (154, 46, 30, 255)
    c_dark = (132, 28, 16, 255) if charged else (94, 28, 18, 255)
    gold_outer = (255, 224, 134, 255) if charged else (226, 192, 122, 255)
    gold_inner = (255, 232, 152, 235) if charged else (223, 191, 122, 210)
    groove = (98, 36, 24, 255) if charged else (86, 34, 24, 255)

    for y in range(size):
        for x in range(size):
            dx = x - cx
            dy = y - cy
            r = math.sqrt(dx * dx + dy * dy)
            if r > outer_r + 1.5:
                continue
            alpha = 255
            if r > outer_r - 1.5:
                alpha = int(round(255 * max(0.0, min(1.0, (outer_r + 1.5 - r) / 3.0))))

            # 外古铜金环
            if outer_r - 11.0 <= r <= outer_r + 1.5:
                col = gold_outer
            # 内凹暗槽
            elif outer_r - 22.0 <= r < outer_r - 11.0:
                col = groove
            # 内极细金线
            elif outer_r - 27.5 <= r < outer_r - 22.0:
                col = gold_inner
            else:
                # 内部立体朱砂球面径向渐变
                dh = math.sqrt((x - hx) ** 2 + (y - hy) ** 2) / (outer_r * 1.15)
                if dh < 0.55:
                    col = lerp_rgba(c_hi, c_mid, smoothstep(dh / 0.55))
                else:
                    col = lerp_rgba(c_mid, c_dark, smoothstep((dh - 0.55) / 0.65))
                # 边缘轻柔暗角增加球体感
                edge_t = smoothstep(max(0.0, (r / (outer_r - 27.5) - 0.72) / 0.28))
                col = lerp_rgba(col, (58, 16, 10, 255), edge_t * 0.42)

            px[x, y] = (col[0], col[1], col[2], int(round(col[3] * (alpha / 255.0))))

    final = img.resize((256, 256), Image.Resampling.LANCZOS)
    path = os.path.join(OUT_DIR, out_name)
    final.save(path, "PNG")
    return path


def make_seal_glow(out_name):
    size = 320
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()
    cx = cy = size * 0.5
    max_r = size * 0.49
    for y in range(size):
        for x in range(size):
            r = math.sqrt((x - cx) ** 2 + (y - cy) ** 2) / max_r
            if r >= 1.0:
                continue
            # 中心亮暖金，外缘柔和消散
            if r < 0.52:
                a = 210
                col = (255, 212, 98)
            else:
                t = smoothstep((r - 0.52) / 0.48)
                a = int(round(210 * (1.0 - t) * (1.0 - t)))
                col = (int(lerp(255, 255, t)), int(lerp(206, 152, t)), int(lerp(92, 66, t)))
            px[x, y] = (col[0], col[1], col[2], a)
    img = img.filter(ImageFilter.GaussianBlur(radius=3))
    path = os.path.join(OUT_DIR, out_name)
    img.save(path, "PNG")
    return path


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    generated = []

    # 1. 顶部柔雾墨晕：0% -> 100% 平滑渐隐，完全对齐示意图 .haze
    generated.append(make_vertical_gradient(
        64, 220,
        [
            (0.00, (7, 29, 30, 238)),
            (0.28, (9, 31, 31, 192)),
            (0.56, (11, 33, 33, 98)),
            (0.82, (11, 33, 33, 24)),
            (1.00, (11, 33, 33, 0)),
        ],
        "hud_haze_top.png",
    ))

    # 2. 底部柔雾墨晕：上缘完全透明，平滑过渡到屏底深墨
    generated.append(make_vertical_gradient(
        64, 260,
        [
            (0.00, (10, 31, 29, 0)),
            (0.24, (10, 31, 29, 32)),
            (0.55, (10, 31, 29, 148)),
            (0.80, (9, 30, 29, 224)),
            (1.00, (8, 28, 28, 246)),
        ],
        "hud_haze_bottom.png",
    ))

    # 3. 将牌底部姓名渐隐衬底
    generated.append(make_vertical_gradient(
        64, 96,
        [
            (0.00, (15, 34, 34, 0)),
            (0.42, (15, 34, 34, 178)),
            (0.78, (12, 28, 28, 232)),
            (1.00, (10, 24, 24, 242)),
        ],
        "hero_tile_name_fade.png",
    ))

    # 4. 菜单与弹窗柔和墨韵眉带（柔和深墨微渐变 + 下沿温润羽化，告别生硬黑块）
    generated.append(make_vertical_gradient(
        64, 180,
        [
            (0.00, (15, 42, 41, 242)),
            (0.58, (22, 56, 53, 226)),
            (0.84, (28, 66, 61, 188)),
            (0.95, (32, 70, 64, 64)),
            (1.00, (32, 70, 64, 0)),
        ],
        "menu_header_wash.png",
    ))

    # 5. 八角切角金属将牌（常态 & 选中/可升阶亮金）
    generated.append(make_hero_tile("hero_tile_bg.png", active=False))
    generated.append(make_hero_tile("hero_tile_active.png", active=True))

    # 6. 立体径向朱砂军印（常态 & 满令）+ 暖金柔光晕
    generated.append(make_command_seal("command_seal_orb.png", charged=False))
    generated.append(make_command_seal("command_seal_charged.png", charged=True))
    generated.append(make_seal_glow("command_seal_glow.png"))

    for p in generated:
        print(f"Generated: {p} ({os.path.getsize(p)} bytes)")


if __name__ == "__main__":
    main()
