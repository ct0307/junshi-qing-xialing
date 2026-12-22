# -*- coding: utf-8 -*-
"""
将 Google Flow 生成的纯白底无尽演武 V2 未觉醒武将立绘批量精抠为透明底 PNG，
对齐 768x768 画布与 Pivot(0.5, 0.14) 脚底锚点，输出至 UnityGame/Assets/Resources/Game/Endless/V2Base/，
同时生成深色/棋盘底拼图用于目视质检。
"""
import os
import shutil
from collections import deque
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DOWNLOADS = r"C:\Users\chentao\Downloads"
RAW_DIR = os.path.join(REPO_ROOT, "tools", "v2_base_raw")
OUT_DIR = os.path.join(REPO_ROOT, "UnityGame", "Assets", "Resources", "Game", "Endless", "V2Base")
PREVIEW_PATH = os.path.join(REPO_ROOT, "tools", "v2_base_raw", "_qa_contact_sheet.png")

MAPPING = [
    ("guan_yu", "Gemini_Generated_Image_7a4d745532456c83.jpeg"),
    ("huang_zhong", "Gemini_Generated_Image_8b18d8810afefdd7.jpeg"),
    ("zhang_liao", "Gemini_Generated_Image_caf2bab66d04e729.jpeg"),
    ("sima_yi", "Gemini_Generated_Image_17fdb1d20db68e52.jpeg"),
    ("zhou_yu", "Gemini_Generated_Image_30847da0537c773e.jpeg"),
    ("ma_chao", "Gemini_Generated_Image_d1ca343b1eeef184.jpeg"),
    ("guo_jia", "Gemini_Generated_Image_37c14dbee7b58e49.jpeg"),
    ("zhang_fei", "Gemini_Generated_Image_6a76d71c31104848.jpeg"),
    ("sun_ce", "Gemini_Generated_Image_8df42f3e66856a4b.jpeg"),
    ("xiahou_dun", "Gemini_Generated_Image_c3e10679f0f9a65f.jpeg"),
    ("gan_ning", "Gemini_Generated_Image_33383f581dd45de0.jpeg"),
    ("sun_shangxiang", "Gemini_Generated_Image_34376a286ea3cf03.jpeg"),
    ("lu_xun", "Gemini_Generated_Image_85ecffcd31665b63.jpeg"),
    ("dian_wei", "Gemini_Generated_Image_a00411a7390f1f54.jpeg"),
]

CANVAS = 768
FOOT_Y = 664        # 距离底部 104px (13.54%), 精准对齐 Unity Pivot(0.5, 0.14)
TOP_MARGIN = 36
SIDE_MARGIN = 34
MAX_H = FOOT_Y - TOP_MARGIN
MAX_W = CANVAS - SIDE_MARGIN * 2


def is_bg_pixel(r, g, b, lum_thresh=240, sat_thresh=16):
    mx = max(r, g, b)
    mn = min(r, g, b)
    return mn >= lum_thresh and (mx - mn) <= sat_thresh


def remove_white_bg(img_rgb):
    w, h = img_rgb.size
    pix = img_rgb.load()
    # 0 = unknown/fg, 1 = bg
    bg = bytearray(w * h)
    q = deque()

    def seed(x, y):
        idx = y * w + x
        if bg[idx]:
            return
        r, g, b = pix[x, y]
        if is_bg_pixel(r, g, b, 232, 22):
            bg[idx] = 1
            q.append((x, y))

    for x in range(w):
        seed(x, 0)
        seed(x, h - 1)
    for y in range(h):
        seed(0, y)
        seed(w - 1, y)

    while q:
        x, y = q.popleft()
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if 0 <= nx < w and 0 <= ny < h:
                idx = ny * w + nx
                if not bg[idx]:
                    r, g, b = pix[nx, ny]
                    if is_bg_pixel(r, g, b, 234, 20):
                        bg[idx] = 1
                        q.append((nx, ny))

    # 识别内部封闭纯白背景空洞（如弓弦与手臂间、双腿间、矛柄与披风间）
    # 白色衣袍/头发通常带暖灰/蓝灰明暗渐变，均值远低于 251；纯白背景孔洞核心极白 (>=250, 极低饱和度)
    visited = bytearray(w * h)
    for y in range(1, h - 1):
        row = y * w
        for x in range(1, w - 1):
            idx = row + x
            if bg[idx] or visited[idx]:
                continue
            r, g, b = pix[x, y]
            if not is_bg_pixel(r, g, b, 246, 8):
                continue
            # BFS 收集这一片极白连通域
            comp = []
            pure_white_cnt = 0
            border_dark_cnt = 0
            border_total = 0
            cq = deque([(x, y)])
            visited[idx] = 1
            while cq:
                cx, cy = cq.popleft()
                comp.append((cx, cy))
                cr, cg, cb = pix[cx, cy]
                if min(cr, cg, cb) >= 251 and (max(cr, cg, cb) - min(cr, cg, cb)) <= 4:
                    pure_white_cnt += 1
                for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                    if 0 <= nx < w and 0 <= ny < h:
                        nidx = ny * w + nx
                        if visited[nidx] or bg[nidx]:
                            continue
                        nr, ng, nb = pix[nx, ny]
                        if is_bg_pixel(nr, ng, nb, 242, 12):
                            visited[nidx] = 1
                            cq.append((nx, ny))
                        else:
                            border_total += 1
                            # 若紧贴深墨线轮廓（或高对比深色边），说明是被轮廓围住的背景洞
                            if (nr + ng + nb) < 420:
                                border_dark_cnt += 1
            area = len(comp)
            pure_ratio = pure_white_cnt / float(max(1, area))
            dark_ratio = border_dark_cnt / float(max(1, border_total))
            # 1) 被弓弦/手臂/武器围住的封闭背景大洞（>80% 为纯白核 >=251），或
            # 2) 紧贴深色墨线且有明显纯白核的中小镂空（如铁戟斧洞、披风与枪柄空隙）
            is_enclosed_bg = (area >= 400 and pure_ratio >= 0.78) or (area >= 90 and pure_ratio >= 0.55 and dark_ratio >= 0.45)
            if is_enclosed_bg:
                # 稍微向柔和边缘外扩 1px 到 lum>=234
                eq = deque(comp)
                for cx, cy in comp:
                    bg[cy * w + cx] = 1
                while eq:
                    cx, cy = eq.popleft()
                    for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                        if 0 <= nx < w and 0 <= ny < h:
                            nidx = ny * w + nx
                            if not bg[nidx]:
                                nr, ng, nb = pix[nx, ny]
                                if is_bg_pixel(nr, ng, nb, 234, 20):
                                    bg[nidx] = 1
                                    eq.append((nx, ny))

    # 生成 RGBA 并做 2 圈抗锯齿边缘去白晕（Color Decontamination）
    out = Image.new("RGBA", (w, h))
    opix = out.load()
    alpha_map = [0] * (w * h)

    for y in range(h):
        row = y * w
        for x in range(w):
            idx = row + x
            if bg[idx]:
                alpha_map[idx] = 0
            else:
                alpha_map[idx] = 255

    # 识别紧邻透明背景的 1~2px 前景过渡边，去掉 JPEG 白色混合光晕
    edge1 = []
    for y in range(h):
        row = y * w
        for x in range(w):
            idx = row + x
            if alpha_map[idx] == 0:
                continue
            adj_bg = False
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if 0 <= nx < w and 0 <= ny < h and alpha_map[ny * w + nx] == 0:
                    adj_bg = True
                    break
            if adj_bg:
                edge1.append((x, y))

    edge_set = set(edge1)
    edge2 = []
    for x, y in edge1:
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if 0 <= nx < w and 0 <= ny < h and alpha_map[ny * w + nx] > 0 and (nx, ny) not in edge_set:
                edge2.append((nx, ny))
                edge_set.add((nx, ny))

    for y in range(h):
        row = y * w
        for x in range(w):
            idx = row + x
            if alpha_map[idx] == 0:
                opix[x, y] = (0, 0, 0, 0)
            else:
                r, g, b = pix[x, y]
                opix[x, y] = (r, g, b, 255)

    def decontaminate(coords, strength):
        for x, y in coords:
            r, g, b = pix[x, y]
            lum = (r + g + b) / 3.0
            sat = max(r, g, b) - min(r, g, b)
            # 找周围非边缘实心像素的平均颜色，反解混合白底
            sr = sg = sb = cnt = 0
            for dx in (-2, -1, 0, 1, 2):
                for dy in (-2, -1, 0, 1, 2):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h:
                        if alpha_map[ny * w + nx] == 255 and (nx, ny) not in edge_set:
                            pr, pg, pb = pix[nx, ny]
                            sr += pr
                            sg += pg
                            sb += pb
                            cnt += 1
            if lum > 205 and sat < 30:
                # 明显偏白的抗锯齿边缘像素：按亮度降 alpha 并向内色去白晕
                a = int(max(0, min(255, (242.0 - lum) / 60.0 * 255.0 * strength)))
                if a <= 12:
                    opix[x, y] = (0, 0, 0, 0)
                    alpha_map[y * w + x] = 0
                else:
                    if cnt > 0:
                        nr, ng, nb = sr // cnt, sg // cnt, sb // cnt
                    else:
                        nr, ng, nb = int(r * 0.6), int(g * 0.6), int(b * 0.6)
                    opix[x, y] = (nr, ng, nb, a)
            elif lum > 165 and sat < 28 and cnt > 0:
                nr, ng, nb = sr // cnt, sg // cnt, sb // cnt
                if (nr + ng + nb) < (r + g + b) - 45:
                    # 墨线外圈白混边：拉回深色墨线并柔和 alpha
                    a = int(max(40, min(255, (245.0 - lum) / 85.0 * 255.0)))
                    opix[x, y] = (nr, ng, nb, a)

    decontaminate(edge1, 0.85)
    decontaminate(edge2, 1.0)
    return out


def normalize_sprite(rgba):
    # 计算去除极淡残渣后的稳定包围盒
    alpha = rgba.split()[3]
    mask = alpha.point(lambda a: 255 if a >= 28 else 0)
    bbox = mask.getbbox()
    if not bbox:
        raise RuntimeError("Empty foreground bbox")
    crop = rgba.crop(bbox)
    cw, ch = crop.size
    scale = min(MAX_W / float(cw), MAX_H / float(ch))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.LANCZOS)

    # 按下半身（底部 25%）水平质心微调居中，让双脚稳踩脚底暗影正中
    r_alpha = resized.split()[3]
    rp = r_alpha.load()
    foot_start = int(nh * 0.78)
    sx = sc = 0
    for y in range(foot_start, nh):
        for x in range(nw):
            if rp[x, y] >= 64:
                sx += x
                sc += 1
    foot_cx = (sx / float(sc)) if sc > 0 else (nw * 0.5)
    ox = int(round(CANVAS * 0.5 - foot_cx))
    # 确保左右不越出画布
    ox = max(8, min(CANVAS - nw - 8, ox))
    oy = FOOT_Y - nh

    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.paste(resized, (ox, oy), resized)
    return canvas, (ox, oy, ox + nw, oy + nh)


def main():
    os.makedirs(RAW_DIR, exist_ok=True)
    os.makedirs(OUT_DIR, exist_ok=True)

    thumbs = []
    for hero_id, fname in MAPPING:
        src = os.path.join(DOWNLOADS, fname)
        if not os.path.exists(src):
            print("MISSING:", hero_id, src)
            continue
        raw_dst = os.path.join(RAW_DIR, hero_id + ".jpg")
        shutil.copy2(src, raw_dst)
        img = Image.open(src).convert("RGB")
        rgba = remove_white_bg(img)
        final_img, bounds = normalize_sprite(rgba)
        out_path = os.path.join(OUT_DIR, hero_id + ".png")
        final_img.save(out_path, "PNG", optimize=True)
        print("OK %-15s -> %s  bounds=%s  size=%dB" % (hero_id, out_path, bounds, os.path.getsize(out_path)))
        thumbs.append((hero_id, final_img))

    # 生成深青墨战场底色 + 脚底暗影辅助线的 4x4 质检总览图
    cols, rows = 4, 4
    cell = 360
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (28, 42, 38, 255))
    # 铺浅暗棋盘格方便肉眼捕捉任何白边与穿帮空洞
    spix = sheet.load()
    for y in range(rows * cell):
        for x in range(cols * cell):
            if ((x // 18) + (y // 18)) % 2 == 0:
                spix[x, y] = (34, 52, 46, 255)
    for idx, (hero_id, im) in enumerate(thumbs):
        c, r = idx % cols, idx // cols
        t = im.resize((cell, cell), Image.LANCZOS)
        sheet.alpha_composite(t, (c * cell, r * cell))
    sheet.save(PREVIEW_PATH, "PNG")
    print("QA_SHEET:", PREVIEW_PATH)


if __name__ == "__main__":
    main()
