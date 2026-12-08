"""生成解压玩法版 database-relief.json 与朱红印章/计策图标；绝不修改 database-topology.json。"""
from __future__ import annotations

import argparse
import copy
import json
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
TOPOLOGY_DB = GAME_DIR / "database-topology.json"
RELIEF_DB = GAME_DIR / "database-relief.json"
MAPS_DIR = GAME_DIR / "MapsRelief"
SKIN_DIR = GAME_DIR / "UiSkin"
FONT_PATH = GAME_DIR / "Fonts/ChineseDisplay.otf"
FALLBACK_FONT_PATH = GAME_DIR / "Fonts/Chinese.otf"
VERSION = "relief-20261207-v1"


def smooth_route(points: list[tuple[float, float]]) -> list[dict]:
    result = [points[0]]
    for index in range(1, len(points) - 1):
        a, b, c = points[index - 1], points[index], points[index + 1]
        la, lc = math.dist(a, b), math.dist(b, c)
        radius = min(60.0, la * 0.28, lc * 0.28)
        p = (b[0] + (a[0] - b[0]) * radius / la, b[1] + (a[1] - b[1]) * radius / la)
        q = (b[0] + (c[0] - b[0]) * radius / lc, b[1] + (c[1] - b[1]) * radius / lc)
        result.append(p)
        for step in range(1, 11):
            t = step / 10.0
            result.append((
                (1 - t) ** 2 * p[0] + 2 * (1 - t) * t * b[0] + t * t * q[0],
                (1 - t) ** 2 * p[1] + 2 * (1 - t) * t * b[1] + t * t * q[1],
            ))
    result.append(points[-1])
    return [{"X": round(x, 3), "Y": round(y, 3)} for x, y in result]


# 五关长弯道折点与精选 28 战术阵台（vantage=湾心聚阵群, lone=孤峰瞭望台, flank=关隘侧翼位）
RELIEF_ROUTE_POINTS = {
    "hulao": {
        "north": [(1815, 125), (1320, 128), (835, 138), (800, 315), (1565, 320), (1595, 445), (960, 455), (795, 540), (610, 415), (445, 665), (285, 440), (195, 520)],
        "south": [(1815, 955), (1320, 952), (835, 942), (800, 765), (1565, 760), (1595, 635), (960, 625), (795, 540), (610, 415), (445, 665), (285, 440), (195, 520)],
    },
    "guandu": {
        "long_arc": [(115, 905), (265, 775), (160, 455), (160, 145), (465, 138), (480, 425), (775, 425), (790, 140), (1105, 142), (1120, 425), (1415, 425), (1430, 142), (1615, 155), (1615, 410), (1795, 185)],
        "short_arc": [(115, 905), (265, 775), (490, 945), (565, 645), (860, 645), (920, 945), (1210, 945), (1270, 645), (1560, 645), (1625, 945), (1825, 915), (1825, 550), (1705, 390), (1795, 185)],
    },
    "chibi": {
        "north_bank": [(1820, 110), (1595, 110), (1570, 420), (1295, 420), (1270, 110), (995, 110), (970, 420), (695, 420), (670, 110), (395, 110), (370, 420), (235, 420), (235, 150), (125, 235), (145, 520)],
        "south_bank": [(1820, 970), (1595, 970), (1570, 660), (1295, 660), (1270, 970), (995, 970), (970, 660), (695, 660), (670, 970), (395, 970), (370, 660), (235, 660), (235, 930), (125, 845), (145, 560)],
    },
    "finale": {
        "northwest": [(165, 105), (495, 105), (525, 325), (765, 325), (795, 105), (1215, 105), (1235, 365), (970, 415), (865, 540), (715, 420), (565, 765), (415, 420), (275, 760), (145, 540)],
        "southwest": [(1820, 130), (1435, 130), (1405, 390), (1760, 390), (1760, 600), (1425, 585), (1165, 495), (985, 540), (865, 540), (715, 420), (565, 765), (415, 420), (275, 760), (145, 540)],
        "east": [(1820, 955), (1445, 955), (1415, 695), (1140, 695), (1110, 955), (785, 955), (760, 705), (955, 650), (865, 540), (715, 420), (565, 765), (415, 420), (275, 760), (145, 540)],
    },
}

RELIEF_CURATED_SLOTS = {
    "huangjin": [
        (320, 360, "vantage"), (465, 380, "vantage"), (615, 375, "vantage"), (780, 385, "vantage"),
        (965, 382, "vantage"), (1140, 375, "vantage"), (1320, 375, "vantage"),
        (445, 595, "vantage"), (595, 600, "vantage"), (755, 595, "vantage"), (920, 592, "vantage"),
        (1085, 598, "vantage"), (1235, 608, "vantage"), (1375, 595, "vantage"),
        (935, 152, "lone"), (1665, 575, "lone"), (905, 835, "lone"), (1195, 175, "flank"),
        (680, 170, "flank"), (1375, 805, "flank"),
        (1535, 390, "vantage"), (320, 585, "vantage"), (320, 765, "vantage"), (590, 810, "vantage"),
        (1250, 795, "vantage"), (470, 780, "vantage"), (1430, 345, "vantage"), (1130, 810, "vantage"),
    ],
    "hulao": [
        (980, 540, "vantage"), (1100, 540, "vantage"), (1220, 540, "vantage"), (1340, 540, "vantage"),
        (615, 550, "vantage"), (465, 455, "vantage"), (745, 410, "vantage"), (745, 675, "vantage"),
        (1080, 225, "vantage"), (1320, 225, "vantage"), (1080, 855, "vantage"), (1320, 855, "vantage"),
        (585, 200, "lone"), (1745, 540, "lone"), (555, 880, "lone"), (285, 755, "lone"),
        (1535, 225, "flank"), (1535, 855, "flank"), (375, 285, "flank"), (1485, 540, "flank"),
        (950, 390, "vantage"), (950, 690, "vantage"), (950, 225, "vantage"), (950, 855, "vantage"),
        (350, 405, "vantage"), (215, 375, "vantage"), (1700, 855, "flank"), (1700, 225, "flank"),
    ],
    "guandu": [
        (365, 520, "vantage"), (495, 535, "vantage"), (630, 535, "vantage"), (760, 535, "vantage"),
        (895, 535, "vantage"), (1030, 535, "vantage"), (1265, 535, "vantage"),
        (325, 260, "vantage"), (630, 260, "vantage"), (945, 260, "vantage"), (1265, 260, "vantage"),
        (1515, 275, "vantage"), (720, 815, "vantage"),
        (1425, 835, "lone"), (1070, 845, "lone"), (85, 230, "lone"), (1725, 795, "lone"),
        (1465, 535, "flank"), (340, 935, "flank"), (100, 625, "flank"),
        (1505, 405, "vantage"), (1700, 510, "vantage"), (380, 735, "vantage"), (275, 390, "vantage"),
        (1610, 600, "vantage"), (395, 360, "vantage"), (290, 630, "vantage"), (1010, 390, "vantage"),
    ],
    "chibi": [
        (695, 540, "vantage"), (835, 540, "vantage"), (975, 540, "vantage"), (1115, 540, "vantage"),
        (305, 285, "vantage"), (535, 265, "vantage"), (835, 255, "vantage"), (1135, 195, "vantage"), (1135, 335, "vantage"),
        (305, 795, "vantage"), (535, 815, "vantage"), (835, 825, "vantage"), (1135, 885, "vantage"), (1135, 745, "vantage"),
        (1435, 265, "flank"), (1435, 815, "flank"),
        (1695, 255, "lone"), (1695, 825, "lone"), (325, 540, "lone"), (1660, 540, "lone"),
        (305, 150, "vantage"), (1355, 915, "vantage"), (1355, 165, "vantage"), (620, 720, "vantage"),
        (620, 360, "vantage"), (920, 915, "vantage"), (920, 165, "vantage"), (1490, 150, "vantage"),
    ],
    "finale": [
        (725, 605, "vantage"), (565, 545, "vantage"), (415, 645, "vantage"), (955, 215, "vantage"),
        (1135, 605, "vantage"), (1265, 625, "vantage"), (1315, 435, "vantage"), (1060, 295, "vantage"),
        (645, 215, "vantage"), (1320, 240, "vantage"), (1280, 835, "vantage"), (1605, 815, "vantage"),
        (285, 245, "lone"), (1585, 255, "lone"), (285, 875, "lone"), (965, 835, "lone"),
        (1600, 480, "flank"), (1570, 680, "flank"), (635, 845, "flank"), (1725, 755, "flank"),
        (515, 405, "vantage"), (650, 405, "vantage"), (485, 765, "vantage"), (845, 435, "vantage"),
        (275, 495, "vantage"), (695, 735, "vantage"), (935, 345, "vantage"), (125, 705, "lone"),
    ],
}

# 方案 3.2：杂兵血量降 40~50%、盾兵降 ~35%，赏金随成批总兵力同比下调以保持总赏金守恒（±5%）；精锐/军医/Boss 保持不变。
ENEMY_REBALANCE = {
    "infantry": {"MaxHealth": 36, "GoldReward": 2},
    "archer":   {"MaxHealth": 32, "GoldReward": 2},
    "cavalry":  {"MaxHealth": 42, "GoldReward": 4},
    "shield":   {"MaxHealth": 70, "GoldReward": 4},
}


def make_batch_groups(enemy_id: str, route_id: str, batches: list[int], start_delay: float,
                      batch_gap: float = 2.8, intra_interval: float = 0.22,
                      health_scale: float = 1.0, speed_scale: float = 1.0) -> list[dict]:
    groups = []
    delay = start_delay
    for count in batches:
        groups.append({
            "EnemyId": enemy_id,
            "RouteId": route_id,
            "Count": count,
            "Interval": intra_interval,
            "Delay": round(delay, 3),
            "HealthScale": health_scale,
            "SpeedScale": speed_scale,
        })
        delay += (count - 1) * intra_interval + batch_gap
    return groups


def build_huangjin_waves(route_id: str) -> list[dict]:
    # 黄巾演武（人海教学）：1× 满城防轻松割草，2× 合理布阵可过，全程固定 3× 高速冲阵压迫极强（目标总赏金 ~1330，Boss 220）
    return [
        {
            "Name": "黄巾前哨",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", route_id, [7, 7, 7], 0.0, batch_gap=2.6, intra_interval=0.20, health_scale=1.0, speed_scale=1.18)
            ),
        },
        {
            "Name": "步弓试阵",
            "StartDelay": 2.2,
            "Groups": (
                make_batch_groups("infantry", route_id, [7, 7, 7], 0.0, batch_gap=2.6, intra_interval=0.20, health_scale=1.05, speed_scale=1.22)
                + make_batch_groups("archer", route_id, [5, 5], 2.8, batch_gap=2.8, intra_interval=0.20, health_scale=1.05, speed_scale=1.22)
            ),
        },
        {
            "Name": "持盾推进",
            "StartDelay": 2.2,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3, 3], 0.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.25, speed_scale=1.24)
                + make_batch_groups("infantry", route_id, [7, 7, 7], 1.6, batch_gap=2.5, intra_interval=0.19, health_scale=1.10, speed_scale=1.24)
            ),
        },
        {
            "Name": "轻骑连突",
            "StartDelay": 2.2,
            "Groups": (
                make_batch_groups("cavalry", route_id, [6, 6, 6], 0.0, batch_gap=2.7, intra_interval=0.19, health_scale=1.20, speed_scale=1.32)
                + make_batch_groups("infantry", route_id, [6, 6, 6], 3.2, batch_gap=2.5, intra_interval=0.19, health_scale=1.12, speed_scale=1.26)
                + make_batch_groups("archer", route_id, [5, 5], 7.4, batch_gap=2.8, intra_interval=0.20, health_scale=1.12, speed_scale=1.26)
            ),
        },
        {
            "Name": "蚁聚合围",
            "StartDelay": 2.2,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=2.9, intra_interval=0.22, health_scale=1.38, speed_scale=1.28)
                + make_batch_groups("infantry", route_id, [7, 7, 7, 7], 1.8, batch_gap=2.4, intra_interval=0.18, health_scale=1.18, speed_scale=1.28)
                + make_batch_groups("cavalry", route_id, [5, 5], 5.4, batch_gap=2.7, intra_interval=0.19, health_scale=1.24, speed_scale=1.36)
            ),
        },
        {
            "Name": "黄巾人海",
            "StartDelay": 2.0,
            "Groups": (
                make_batch_groups("infantry", route_id, [8, 8, 8, 8, 8], 0.0, batch_gap=2.0, intra_interval=0.16, health_scale=1.35, speed_scale=1.45)
                + make_batch_groups("shield", route_id, [3, 3], 3.0, batch_gap=2.4, intra_interval=0.20, health_scale=1.85, speed_scale=1.45)
                + make_batch_groups("cavalry", route_id, [6, 6], 6.2, batch_gap=2.2, intra_interval=0.17, health_scale=1.55, speed_scale=1.65)
            ),
        },
        {
            "Name": "精锐压境",
            "StartDelay": 2.0,
            "Groups": (
                make_batch_groups("elite", route_id, [2, 2], 0.0, batch_gap=3.0, intra_interval=0.32, health_scale=2.25, speed_scale=1.50)
                + make_batch_groups("infantry", route_id, [8, 8, 8], 1.2, batch_gap=2.0, intra_interval=0.16, health_scale=1.40, speed_scale=1.48)
                + make_batch_groups("cavalry", route_id, [5, 5], 4.4, batch_gap=2.2, intra_interval=0.17, health_scale=1.60, speed_scale=1.70)
            ),
        },
        {
            "Name": "风起苍天",
            "StartDelay": 2.0,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=2.4, intra_interval=0.20, health_scale=2.00, speed_scale=1.50)
                + make_batch_groups("cavalry", route_id, [6, 6, 6], 1.4, batch_gap=2.1, intra_interval=0.16, health_scale=1.65, speed_scale=1.75)
                + make_batch_groups("infantry", route_id, [8, 8, 8], 5.0, batch_gap=2.0, intra_interval=0.16, health_scale=1.45, speed_scale=1.50)
                + make_batch_groups("archer", route_id, [5, 5], 7.8, batch_gap=2.2, intra_interval=0.17, health_scale=1.40, speed_scale=1.50)
            ),
        },
        {
            "Name": "苍天既立",
            "StartDelay": 2.0,
            "Groups": (
                make_batch_groups("infantry", route_id, [8, 8, 8, 8], 0.0, batch_gap=1.9, intra_interval=0.16, health_scale=1.48, speed_scale=1.52)
                + make_batch_groups("cavalry", route_id, [5, 5], 3.8, batch_gap=2.1, intra_interval=0.16, health_scale=1.75, speed_scale=1.78)
                + make_batch_groups("elite", route_id, [2], 6.2, batch_gap=3.0, intra_interval=0.32, health_scale=2.35, speed_scale=1.55)
            ),
        },
        {
            "Name": "张角临关",
            "StartDelay": 2.0,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=2.2, intra_interval=0.20, health_scale=2.10, speed_scale=1.55)
                + make_batch_groups("infantry", route_id, [7, 7, 7, 7], 1.2, batch_gap=1.9, intra_interval=0.16, health_scale=1.50, speed_scale=1.55)
                + make_batch_groups("cavalry", route_id, [5, 5], 4.2, batch_gap=2.0, intra_interval=0.16, health_scale=1.80, speed_scale=1.82)
                + [{"EnemyId": "boss_zhang_jiao", "RouteId": route_id, "Count": 1, "Interval": 1.0, "Delay": 5.4, "HealthScale": 2.20, "SpeedScale": 1.62}]
            ),
        },
    ]


def build_hulao_waves(north: str, south: str) -> list[dict]:
    # 虎牢合战（铁骑）：10 波，双路错峰铁骑冲锋，第5波张辽、第10波吕布（控制同屏峰值 <= 45，总赏金误差 <= 5%）
    return [
        {
            "Name": "轻骑探关",
            "StartDelay": 0.8,
            "Groups": (
                make_batch_groups("cavalry", north, [6, 6], 0.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.0, speed_scale=1.12)
                + make_batch_groups("infantry", south, [7, 7], 3.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.0, speed_scale=1.12)
            ),
        },
        {
            "Name": "双翼游骑",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [6, 6], 0.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.04, speed_scale=1.12)
                + make_batch_groups("cavalry", south, [6, 6], 3.2, batch_gap=2.8, intra_interval=0.22, health_scale=1.04, speed_scale=1.12)
                + make_batch_groups("archer", south, [5, 5], 7.0, batch_gap=2.8, intra_interval=0.22, health_scale=1.04, speed_scale=1.12)
            ),
        },
        {
            "Name": "步骑合进",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("shield", north, [3, 3], 0.0, batch_gap=3.0, intra_interval=0.24, health_scale=1.08, speed_scale=1.12)
                + make_batch_groups("cavalry", north, [6, 6, 6], 2.0, batch_gap=2.8, intra_interval=0.20, health_scale=1.08, speed_scale=1.12)
                + make_batch_groups("infantry", south, [7, 7, 7], 5.4, batch_gap=2.8, intra_interval=0.20, health_scale=1.08, speed_scale=1.12)
            ),
        },
        {
            "Name": "铁骑奔袭",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [7, 7, 7], 0.0, batch_gap=2.8, intra_interval=0.20, health_scale=1.12, speed_scale=1.12)
                + make_batch_groups("cavalry", south, [7, 7], 4.2, batch_gap=2.8, intra_interval=0.20, health_scale=1.12, speed_scale=1.12)
                + make_batch_groups("archer", north, [6, 6], 8.6, batch_gap=2.8, intra_interval=0.22, health_scale=1.10, speed_scale=1.12)
            ),
        },
        {
            "Name": "张辽突阵",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [7, 7, 7], 0.0, batch_gap=2.8, intra_interval=0.20, health_scale=1.15, speed_scale=1.14)
                + make_batch_groups("cavalry", south, [6, 6, 6], 4.2, batch_gap=2.8, intra_interval=0.20, health_scale=1.15, speed_scale=1.14)
                + make_batch_groups("shield", south, [3, 3], 8.2, batch_gap=3.0, intra_interval=0.24, health_scale=1.15, speed_scale=1.12)
                + [{"EnemyId": "boss_zhang_liao", "RouteId": north, "Count": 1, "Interval": 1.0, "Delay": 10.2, "HealthScale": 1.0, "SpeedScale": 1.08}]
            ),
        },
        {
            "Name": "重骑压境",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("elite", north, [2, 2], 0.0, batch_gap=3.6, intra_interval=0.45, health_scale=1.15, speed_scale=1.12)
                + make_batch_groups("cavalry", south, [7, 7, 7], 2.4, batch_gap=2.8, intra_interval=0.20, health_scale=1.18, speed_scale=1.14)
                + make_batch_groups("infantry", north, [7, 7, 7], 6.4, batch_gap=2.8, intra_interval=0.20, health_scale=1.18, speed_scale=1.14)
            ),
        },
        {
            "Name": "并州骁骑",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.19, health_scale=1.14, speed_scale=1.24)
                + make_batch_groups("cavalry", south, [7, 7, 7], 6.4, batch_gap=2.9, intra_interval=0.19, health_scale=1.14, speed_scale=1.24)
                + make_batch_groups("archer", south, [6, 6], 11.8, batch_gap=2.9, intra_interval=0.22, health_scale=1.12, speed_scale=1.24)
            ),
        },
        {
            "Name": "两路合围",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("shield", north, [3, 3], 0.0, batch_gap=3.0, intra_interval=0.24, health_scale=1.14, speed_scale=1.22)
                + make_batch_groups("cavalry", north, [7, 7, 7], 2.6, batch_gap=2.9, intra_interval=0.19, health_scale=1.14, speed_scale=1.26)
                + make_batch_groups("elite", south, [2, 2], 7.2, batch_gap=3.6, intra_interval=0.45, health_scale=1.14, speed_scale=1.22)
                + make_batch_groups("infantry", south, [8, 8], 11.4, batch_gap=2.9, intra_interval=0.20, health_scale=1.14, speed_scale=1.26)
            ),
        },
        {
            "Name": "虎牢狂潮",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.15, speed_scale=1.28)
                + make_batch_groups("cavalry", south, [8, 8, 8], 6.8, batch_gap=2.9, intra_interval=0.18, health_scale=1.15, speed_scale=1.28)
                + make_batch_groups("archer", north, [7, 7], 12.6, batch_gap=2.9, intra_interval=0.20, health_scale=1.14, speed_scale=1.28)
            ),
        },
        {
            "Name": "温侯亲征",
            "StartDelay": 1.4,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.18, speed_scale=1.28)
                + make_batch_groups("cavalry", south, [8, 8, 8], 6.8, batch_gap=2.9, intra_interval=0.18, health_scale=1.18, speed_scale=1.28)
                + make_batch_groups("elite", south, [2], 11.4, batch_gap=3.4, intra_interval=0.45, health_scale=1.16, speed_scale=1.24)
                + [{"EnemyId": "boss_lv_bu", "RouteId": north, "Count": 1, "Interval": 1.0, "Delay": 14.2, "HealthScale": 1.0, "SpeedScale": 1.18}]
            ),
        },
    ]


def build_guandu_waves(long_arc: str, short_arc: str) -> list[dict]:
    # 官渡沙盘（坚阵）：9 波，适度延长交战拉扯并控波间空窗 <= 6%，第9波袁绍携军医压境
    return [
        {
            "Name": "粮道试探",
            "StartDelay": 0.5,
            "Groups": (
                make_batch_groups("shield", long_arc, [4, 4], 0.0, batch_gap=2.5, intra_interval=0.24, health_scale=1.18, speed_scale=0.90)
                + make_batch_groups("archer", long_arc, [7, 7], 1.6, batch_gap=2.5, intra_interval=0.22, health_scale=1.18, speed_scale=0.90)
                + make_batch_groups("infantry", short_arc, [7, 7], 3.0, batch_gap=2.5, intra_interval=0.22, health_scale=1.18, speed_scale=0.90)
            ),
        },
        {
            "Name": "盾弓推进",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("shield", long_arc, [4, 4, 4], 0.0, batch_gap=2.6, intra_interval=0.24, health_scale=1.24, speed_scale=0.88)
                + make_batch_groups("archer", long_arc, [8, 8], 1.8, batch_gap=2.6, intra_interval=0.20, health_scale=1.24, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [2], 2.8, batch_gap=3.0, intra_interval=0.42, health_scale=1.18, speed_scale=0.88)
                + make_batch_groups("infantry", short_arc, [7, 7, 7], 3.4, batch_gap=2.6, intra_interval=0.20, health_scale=1.24, speed_scale=0.88)
            ),
        },
        {
            "Name": "医营随军",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("shield", short_arc, [4, 4, 4], 0.0, batch_gap=2.6, intra_interval=0.24, health_scale=1.28, speed_scale=0.88)
                + make_batch_groups("healer", short_arc, [2, 2], 1.6, batch_gap=3.0, intra_interval=0.42, health_scale=1.22, speed_scale=0.88)
                + make_batch_groups("archer", long_arc, [8, 8, 8], 2.2, batch_gap=2.6, intra_interval=0.20, health_scale=1.28, speed_scale=0.88)
                + make_batch_groups("cavalry", long_arc, [6, 6], 5.6, batch_gap=2.7, intra_interval=0.22, health_scale=1.28, speed_scale=0.88)
            ),
        },
        {
            "Name": "铁壁缓压",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("shield", long_arc, [5, 5, 5], 0.0, batch_gap=2.6, intra_interval=0.24, health_scale=1.32, speed_scale=0.88)
                + make_batch_groups("archer", long_arc, [8, 8, 8], 1.8, batch_gap=2.6, intra_interval=0.20, health_scale=1.32, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [2, 2], 2.8, batch_gap=3.0, intra_interval=0.42, health_scale=1.26, speed_scale=0.88)
                + make_batch_groups("shield", short_arc, [4, 4], 3.6, batch_gap=2.6, intra_interval=0.24, health_scale=1.32, speed_scale=0.88)
                + make_batch_groups("infantry", short_arc, [8, 8], 6.0, batch_gap=2.6, intra_interval=0.20, health_scale=1.32, speed_scale=0.88)
            ),
        },
        {
            "Name": "重甲方阵",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("elite", long_arc, [2, 2], 0.0, batch_gap=3.2, intra_interval=0.42, health_scale=1.30, speed_scale=0.88)
                + make_batch_groups("shield", long_arc, [5, 5], 1.6, batch_gap=2.6, intra_interval=0.24, health_scale=1.36, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [2, 2], 2.6, batch_gap=3.0, intra_interval=0.42, health_scale=1.28, speed_scale=0.88)
                + make_batch_groups("archer", short_arc, [8, 8, 8], 3.4, batch_gap=2.6, intra_interval=0.20, health_scale=1.36, speed_scale=0.88)
                + make_batch_groups("cavalry", short_arc, [6, 6], 6.6, batch_gap=2.7, intra_interval=0.22, health_scale=1.36, speed_scale=0.88)
            ),
        },
        {
            "Name": "乌巢粮队",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("shield", long_arc, [5, 5, 5], 0.0, batch_gap=2.6, intra_interval=0.23, health_scale=1.38, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [3, 3], 1.8, batch_gap=3.0, intra_interval=0.40, health_scale=1.30, speed_scale=0.88)
                + make_batch_groups("archer", long_arc, [9, 9, 9], 2.4, batch_gap=2.6, intra_interval=0.20, health_scale=1.38, speed_scale=0.88)
                + make_batch_groups("shield", short_arc, [4, 4, 4], 3.4, batch_gap=2.6, intra_interval=0.23, health_scale=1.38, speed_scale=0.88)
                + make_batch_groups("infantry", short_arc, [9, 9], 6.4, batch_gap=2.6, intra_interval=0.20, health_scale=1.38, speed_scale=0.88)
            ),
        },
        {
            "Name": "双弧合逼",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("elite", short_arc, [2, 2], 0.0, batch_gap=3.2, intra_interval=0.42, health_scale=1.36, speed_scale=0.88)
                + make_batch_groups("shield", long_arc, [5, 5, 5], 1.4, batch_gap=2.6, intra_interval=0.23, health_scale=1.40, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [3, 2], 2.4, batch_gap=3.0, intra_interval=0.40, health_scale=1.32, speed_scale=0.88)
                + make_batch_groups("archer", short_arc, [9, 9, 9], 3.2, batch_gap=2.6, intra_interval=0.20, health_scale=1.40, speed_scale=0.88)
                + make_batch_groups("cavalry", long_arc, [6, 6], 6.8, batch_gap=2.7, intra_interval=0.22, health_scale=1.40, speed_scale=0.88)
            ),
        },
        {
            "Name": "河北精锐",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("elite", long_arc, [2, 2], 0.0, batch_gap=3.2, intra_interval=0.42, health_scale=1.38, speed_scale=0.88)
                + make_batch_groups("shield", long_arc, [6, 6, 6], 1.4, batch_gap=2.6, intra_interval=0.23, health_scale=1.42, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [3, 3], 2.4, batch_gap=3.0, intra_interval=0.40, health_scale=1.34, speed_scale=0.88)
                + make_batch_groups("archer", short_arc, [9, 9, 9], 3.2, batch_gap=2.6, intra_interval=0.20, health_scale=1.42, speed_scale=0.88)
                + make_batch_groups("shield", short_arc, [4, 4], 6.2, batch_gap=2.6, intra_interval=0.23, health_scale=1.42, speed_scale=0.88)
            ),
        },
        {
            "Name": "四世三公",
            "StartDelay": 0.7,
            "Groups": (
                make_batch_groups("shield", long_arc, [6, 6, 6], 0.0, batch_gap=2.6, intra_interval=0.23, health_scale=1.44, speed_scale=0.88)
                + make_batch_groups("healer", long_arc, [3, 3, 2], 1.8, batch_gap=3.0, intra_interval=0.40, health_scale=1.36, speed_scale=0.88)
                + make_batch_groups("archer", long_arc, [9, 9, 9], 2.6, batch_gap=2.6, intra_interval=0.20, health_scale=1.44, speed_scale=0.88)
                + make_batch_groups("elite", short_arc, [2, 2], 3.4, batch_gap=3.2, intra_interval=0.42, health_scale=1.38, speed_scale=0.88)
                + make_batch_groups("infantry", short_arc, [9, 9, 9], 5.0, batch_gap=2.6, intra_interval=0.20, health_scale=1.44, speed_scale=0.88)
                + [{"EnemyId": "boss_yuan_shao", "RouteId": long_arc, "Count": 1, "Interval": 1.0, "Delay": 8.2, "HealthScale": 0.95, "SpeedScale": 0.95}]
            ),
        },
    ]


def build_chibi_waves(north_bank: str, south_bank: str) -> list[dict]:
    # 赤壁两岸（连营）：8 波精干精锐化方阵，错峰发兵控峰值 <= 45、时长 ~260s、赏金 ~2594 (误差 <= 1.3%)
    return [
        {
            "Name": "前锋渡江",
            "StartDelay": 0.8,
            "Groups": (
                make_batch_groups("infantry", north_bank, [6, 6], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=0.92, speed_scale=1.50)
                + make_batch_groups("archer", south_bank, [6, 6], 4.8, batch_gap=2.9, intra_interval=0.18, health_scale=0.92, speed_scale=1.50)
                + make_batch_groups("cavalry", north_bank, [5, 5], 8.6, batch_gap=3.0, intra_interval=0.20, health_scale=0.94, speed_scale=1.50)
            ),
        },
        {
            "Name": "水寨密阵",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", north_bank, [6, 6, 6], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=0.95, speed_scale=1.50)
                + make_batch_groups("shield", north_bank, [4, 4], 4.0, batch_gap=3.0, intra_interval=0.22, health_scale=0.96, speed_scale=1.46)
                + make_batch_groups("archer", south_bank, [6, 6], 7.0, batch_gap=2.9, intra_interval=0.18, health_scale=0.95, speed_scale=1.50)
                + make_batch_groups("cavalry", south_bank, [6, 6], 11.0, batch_gap=3.0, intra_interval=0.19, health_scale=0.96, speed_scale=1.50)
                + make_batch_groups("elite", south_bank, [2], 14.2, batch_gap=3.4, intra_interval=0.40, health_scale=0.96, speed_scale=1.44)
            ),
        },
        {
            "Name": "铁索连舟",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", south_bank, [6, 6], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=0.98, speed_scale=1.52)
                + make_batch_groups("shield", south_bank, [4, 4], 3.8, batch_gap=3.0, intra_interval=0.22, health_scale=1.00, speed_scale=1.46)
                + make_batch_groups("archer", north_bank, [6, 6], 6.8, batch_gap=2.9, intra_interval=0.18, health_scale=0.98, speed_scale=1.52)
                + make_batch_groups("cavalry", north_bank, [6, 6], 10.6, batch_gap=3.0, intra_interval=0.19, health_scale=1.00, speed_scale=1.52)
                + make_batch_groups("elite", north_bank, [2, 2], 13.8, batch_gap=3.4, intra_interval=0.40, health_scale=0.98, speed_scale=1.44)
            ),
        },
        {
            "Name": "虎痴压岸",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("shield", south_bank, [4, 4], 0.0, batch_gap=3.0, intra_interval=0.22, health_scale=1.02, speed_scale=1.48)
                + make_batch_groups("infantry", south_bank, [6, 6], 3.2, batch_gap=2.9, intra_interval=0.18, health_scale=1.02, speed_scale=1.54)
                + make_batch_groups("archer", north_bank, [6, 6], 6.8, batch_gap=2.9, intra_interval=0.18, health_scale=1.02, speed_scale=1.54)
                + make_batch_groups("cavalry", south_bank, [6, 6], 10.4, batch_gap=3.0, intra_interval=0.19, health_scale=1.02, speed_scale=1.54)
                + make_batch_groups("elite", north_bank, [3, 3], 13.8, batch_gap=3.4, intra_interval=0.38, health_scale=1.00, speed_scale=1.46)
                + make_batch_groups("healer", south_bank, [2], 15.6, batch_gap=3.4, intra_interval=0.42, health_scale=1.00, speed_scale=1.46)
                + [{"EnemyId": "boss_xu_chu", "RouteId": south_bank, "Count": 1, "Interval": 1.0, "Delay": 17.6, "HealthScale": 0.65, "SpeedScale": 1.32}]
            ),
        },
        {
            "Name": "连营十里",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", north_bank, [6, 6, 6], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.04, speed_scale=1.56)
                + make_batch_groups("archer", south_bank, [6, 6], 6.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.04, speed_scale=1.56)
                + make_batch_groups("healer", north_bank, [2, 2], 9.0, batch_gap=3.6, intra_interval=0.42, health_scale=1.02, speed_scale=1.46)
                + make_batch_groups("cavalry", south_bank, [7, 7], 12.0, batch_gap=3.0, intra_interval=0.19, health_scale=1.04, speed_scale=1.56)
                + make_batch_groups("elite", north_bank, [3, 3, 2], 15.0, batch_gap=3.4, intra_interval=0.38, health_scale=1.02, speed_scale=1.48)
            ),
        },
        {
            "Name": "北军合渡",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("elite", north_bank, [3, 3, 2], 0.0, batch_gap=3.4, intra_interval=0.38, health_scale=1.04, speed_scale=1.48)
                + make_batch_groups("infantry", north_bank, [6, 6, 6], 4.2, batch_gap=2.9, intra_interval=0.18, health_scale=1.06, speed_scale=1.58)
                + make_batch_groups("shield", south_bank, [5, 5], 8.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.06, speed_scale=1.48)
                + make_batch_groups("archer", south_bank, [6, 6], 12.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.06, speed_scale=1.58)
                + make_batch_groups("cavalry", north_bank, [7, 7], 15.8, batch_gap=3.0, intra_interval=0.19, health_scale=1.06, speed_scale=1.56)
                + make_batch_groups("healer", south_bank, [2, 2], 18.0, batch_gap=3.6, intra_interval=0.42, health_scale=1.04, speed_scale=1.48)
            ),
        },
        {
            "Name": "火锁长阵",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", north_bank, [6, 6, 6], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.08, speed_scale=1.58)
                + make_batch_groups("infantry", south_bank, [6, 6], 6.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.08, speed_scale=1.58)
                + make_batch_groups("shield", north_bank, [5, 5], 10.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.08, speed_scale=1.48)
                + make_batch_groups("elite", south_bank, [3, 3, 4], 13.0, batch_gap=3.4, intra_interval=0.38, health_scale=1.06, speed_scale=1.48)
                + make_batch_groups("healer", south_bank, [2, 2], 15.6, batch_gap=3.6, intra_interval=0.42, health_scale=1.04, speed_scale=1.48)
                + make_batch_groups("cavalry", north_bank, [8, 8], 18.4, batch_gap=3.0, intra_interval=0.18, health_scale=1.08, speed_scale=1.56)
            ),
        },
        {
            "Name": "赤壁决江",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", north_bank, [7, 7, 7], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.10, speed_scale=1.60)
                + make_batch_groups("archer", south_bank, [7, 7], 6.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.10, speed_scale=1.60)
                + make_batch_groups("shield", north_bank, [6, 6], 11.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.10, speed_scale=1.50)
                + make_batch_groups("cavalry", south_bank, [8, 8], 14.8, batch_gap=3.0, intra_interval=0.18, health_scale=1.10, speed_scale=1.58)
                + make_batch_groups("elite", north_bank, [4, 4, 4], 18.0, batch_gap=3.4, intra_interval=0.38, health_scale=1.08, speed_scale=1.50)
                + make_batch_groups("healer", north_bank, [2, 2], 20.4, batch_gap=3.6, intra_interval=0.42, health_scale=1.06, speed_scale=1.50)
                + [{"EnemyId": "boss_cao_cao", "RouteId": north_bank, "Count": 1, "Interval": 1.0, "Delay": 22.8, "HealthScale": 0.65, "SpeedScale": 1.32}]
            ),
        },
    ]


def build_finale_waves(nw: str, sw: str, east: str) -> list[dict]:
    # 群雄终局（混编）：8 波，三路汇合，降低波间空窗至 <= 6%，第4波关羽、第8波吕布+司马懿
    return [
        {
            "Name": "三路试探",
            "StartDelay": 0.8,
            "Groups": (
                make_batch_groups("infantry", nw, [7, 7], 0.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.0)
                + make_batch_groups("cavalry", sw, [5, 5], 1.2, batch_gap=3.3, intra_interval=0.20, health_scale=1.0)
                + make_batch_groups("archer", east, [6, 6], 2.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.0)
            ),
        },
        {
            "Name": "合围初成",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("shield", nw, [3, 3], 0.0, batch_gap=3.4, intra_interval=0.22, health_scale=1.06)
                + make_batch_groups("infantry", nw, [7, 7], 1.6, batch_gap=3.0, intra_interval=0.20, health_scale=1.06)
                + make_batch_groups("cavalry", sw, [6, 6], 1.2, batch_gap=3.2, intra_interval=0.20, health_scale=1.06)
                + make_batch_groups("archer", east, [7, 7], 2.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.06)
            ),
        },
        {
            "Name": "群雄并进",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("infantry", nw, [8, 8], 0.0, batch_gap=2.9, intra_interval=0.20, health_scale=1.12)
                + make_batch_groups("cavalry", sw, [6, 6, 6], 1.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.12)
                + make_batch_groups("shield", east, [3, 3], 1.6, batch_gap=3.4, intra_interval=0.22, health_scale=1.12)
                + make_batch_groups("healer", east, [2], 3.2, batch_gap=4.0, intra_interval=0.45, health_scale=1.08)
                + make_batch_groups("archer", east, [7, 7], 3.8, batch_gap=3.0, intra_interval=0.20, health_scale=1.12)
            ),
        },
        {
            "Name": "武圣临阵",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("infantry", nw, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.19, health_scale=1.16)
                + make_batch_groups("cavalry", sw, [6, 6], 1.2, batch_gap=3.2, intra_interval=0.20, health_scale=1.16)
                + make_batch_groups("archer", east, [7, 7], 1.6, batch_gap=3.0, intra_interval=0.20, health_scale=1.16)
                + make_batch_groups("elite", sw, [2], 4.2, batch_gap=4.2, intra_interval=0.45, health_scale=1.15)
                + [{"EnemyId": "boss_guan_yu", "RouteId": nw, "Count": 1, "Interval": 1.0, "Delay": 7.4, "HealthScale": 0.42, "SpeedScale": 1.0}]
            ),
        },
        {
            "Name": "铁骑破军",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("cavalry", nw, [8, 8, 8], 0.0, batch_gap=3.1, intra_interval=0.19, health_scale=1.20)
                + make_batch_groups("shield", sw, [4, 4], 1.0, batch_gap=3.3, intra_interval=0.22, health_scale=1.20)
                + make_batch_groups("healer", sw, [2], 2.4, batch_gap=4.0, intra_interval=0.45, health_scale=1.12)
                + make_batch_groups("infantry", east, [9, 9, 9], 1.2, batch_gap=2.9, intra_interval=0.19, health_scale=1.20)
                + make_batch_groups("archer", nw, [8, 8], 5.4, batch_gap=3.1, intra_interval=0.20, health_scale=1.20)
            ),
        },
        {
            "Name": "八方合势",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("elite", nw, [2, 2], 0.0, batch_gap=4.4, intra_interval=0.45, health_scale=1.20)
                + make_batch_groups("infantry", nw, [9, 9, 9], 1.2, batch_gap=2.8, intra_interval=0.19, health_scale=1.22)
                + make_batch_groups("cavalry", sw, [8, 8, 8], 1.0, batch_gap=3.1, intra_interval=0.19, health_scale=1.22)
                + make_batch_groups("shield", east, [4, 4], 1.8, batch_gap=3.3, intra_interval=0.22, health_scale=1.22)
                + make_batch_groups("archer", east, [8, 8], 3.6, batch_gap=3.0, intra_interval=0.19, health_scale=1.22)
            ),
        },
        {
            "Name": "天下大乱",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("infantry", nw, [9, 9, 9], 0.0, batch_gap=2.8, intra_interval=0.18, health_scale=1.24)
                + make_batch_groups("cavalry", sw, [8, 8, 8], 0.8, batch_gap=3.0, intra_interval=0.18, health_scale=1.24)
                + make_batch_groups("shield", east, [4, 4], 1.4, batch_gap=3.2, intra_interval=0.22, health_scale=1.24)
                + make_batch_groups("healer", east, [2, 2], 2.8, batch_gap=4.2, intra_interval=0.42, health_scale=1.18)
                + make_batch_groups("elite", sw, [2, 2], 5.2, batch_gap=4.2, intra_interval=0.45, health_scale=1.22)
            ),
        },
        {
            "Name": "群雄决战",
            "StartDelay": 1.6,
            "Groups": (
                make_batch_groups("infantry", nw, [9, 9, 9], 0.0, batch_gap=2.8, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("cavalry", sw, [8, 8, 8], 0.8, batch_gap=3.0, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("archer", east, [9, 9, 9], 1.4, batch_gap=2.9, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("elite", east, [2, 2], 4.2, batch_gap=4.2, intra_interval=0.45, health_scale=1.18)
                + [{"EnemyId": "boss_lv_bu", "RouteId": nw, "Count": 1, "Interval": 1.0, "Delay": 7.6, "HealthScale": 0.64, "SpeedScale": 1.0}]
                + [{"EnemyId": "boss_sima_yi", "RouteId": east, "Count": 1, "Interval": 1.0, "Delay": 15.2, "HealthScale": 0.56, "SpeedScale": 1.0}]
            ),
        },
    ]


def build_database() -> dict:
    db = json.loads(TOPOLOGY_DB.read_text(encoding="utf-8"))
    relief = copy.deepcopy(db)

    for enemy in relief["Enemies"]:
        patch = ENEMY_REBALANCE.get(enemy["Id"])
        if patch:
            enemy.update(patch)

    common_pacing = {
        "Enabled": True,
        "EarlyCountdownThreshold": 3,
        "CountdownSeconds": 2.5,
    }
    common_combo = {
        "Enabled": True,
        "ProximityDistance": 300.0,
        "TwoHeroCooldown": 8.0,
        "FourHeroCooldown": 5.0,
        "TwoHeroScale": 1.0,
        "FourHeroScale": 1.6,
    }

    for lv in relief["Levels"]:
        lid = lv["Id"]
        lv["CombatRuleVersion"] = VERSION
        lv["WavePacing"] = copy.deepcopy(common_pacing)
        lv["FactionCombo"] = copy.deepcopy(common_combo)
        lv["FreePrepDeployment"] = True
        lv["Deployment"] = {
            "Enabled": False,
            "Minimum": {"X": 80, "Y": 100},
            "Maximum": {"X": 1840, "Y": 980},
            "Step": 40,
            "RoadClearance": 62,
            "UnitSeparation": 105,
            "ProjectionY": 0.828,
            "BlockedAreas": [],
        }
        if lid in RELIEF_ROUTE_POINTS:
            lv["Routes"] = [
                {"Id": old_r["Id"], "Points": smooth_route(RELIEF_ROUTE_POINTS[lid][old_r["Id"]])}
                for old_r in lv["Routes"]
            ]
        lv["Slots"] = [
            {"Id": idx + 1, "Position": {"X": x, "Y": y}, "TerrainTag": tag}
            for idx, (x, y, tag) in enumerate(RELIEF_CURATED_SLOTS[lid])
        ]
        routes = [r["Id"] for r in lv["Routes"]]
        relief_map = MAPS_DIR / f"{lid}.png"
        if relief_map.exists():
            lv["MapResource"] = f"Game/MapsRelief/{lid}"

        if lid == "huangjin":
            lv["InitialGold"] = 120
            lv["Waves"] = build_huangjin_waves(routes[0])
            lv["Stratagem"] = {
                "Enabled": True,
                "Id": "rolling_stone",
                "Name": "滚石",
                "Description": "沿道路纵向碾压成片敌军：击倒杂兵与盾兵，重创精锐，定身 Boss。",
                "MaxCharge": 100,
                "ChargePerFodder": 2,
                "ChargePerShield": 3,
                "ChargePerElite": 5,
                "ChargeBossTenPercent": 5,
                "FinalWaveChargeMultiplier": 1.25,
                "AutoDelaySeconds": 3.0,
                "AimSlowScale": 0.3,
                "Radius": 180.0,
                "SegmentLength": 480.0,
                "SegmentWidth": 110.0,
                "EliteCurrentHealthRatio": 0.6,
                "BossMaxHealthRatio": 0.08,
                "BossStunSeconds": 1.0,
            }
        elif lid == "hulao":
            lv["InitialGold"] = 125
            lv["Waves"] = build_hulao_waves(routes[0], routes[1])
            lv["Stratagem"] = {
                "Enabled": True,
                "Id": "arrow_volley",
                "Name": "万箭齐发",
                "Description": "大圆范围万箭齐落：瞬间清扫两路冲锋铁骑与杂兵，重创精锐，定身 Boss。",
                "MaxCharge": 100,
                "ChargePerFodder": 2,
                "ChargePerShield": 3,
                "ChargePerElite": 5,
                "ChargeBossTenPercent": 5,
                "FinalWaveChargeMultiplier": 1.25,
                "AutoDelaySeconds": 3.0,
                "AimSlowScale": 0.3,
                "Radius": 250.0,
                "SegmentLength": 0.0,
                "SegmentWidth": 0.0,
                "EliteCurrentHealthRatio": 0.6,
                "BossMaxHealthRatio": 0.08,
                "BossStunSeconds": 1.0,
            }
        elif lid == "guandu":
            lv["InitialGold"] = 125
            lv["WavePacing"]["CountdownSeconds"] = 0.8
            lv["WavePacing"]["EarlyCountdownThreshold"] = 4
            lv["Waves"] = build_guandu_waves(routes[0], routes[1])
            lv["Stratagem"] = {
                "Enabled": True,
                "Id": "wuchao_fire",
                "Name": "火烧乌巢",
                "Description": "烈火焚阵并留下4秒火场：持续灼烧坚阵，并打断火场内敌方军医回血。",
                "MaxCharge": 100,
                "ChargePerFodder": 2,
                "ChargePerShield": 3,
                "ChargePerElite": 5,
                "ChargeBossTenPercent": 5,
                "FinalWaveChargeMultiplier": 1.25,
                "AutoDelaySeconds": 3.0,
                "AimSlowScale": 0.3,
                "Radius": 215.0,
                "DurationSeconds": 4.0,
                "AreaDamagePerSecond": 38.0,
                "EliteCurrentHealthRatio": 0.6,
                "BossMaxHealthRatio": 0.08,
                "BossStunSeconds": 1.0,
            }
        elif lid == "chibi":
            lv["InitialGold"] = 135
            lv["Waves"] = build_chibi_waves(routes[0], routes[1])
            lv["Stratagem"] = {
                "Enabled": True,
                "Id": "east_wind",
                "Name": "东风火攻",
                "Description": "借东风引燃连营方阵：范围内敌军受创，烈火沿紧密方阵自动传染周围同伴。",
                "MaxCharge": 100,
                "ChargePerFodder": 2,
                "ChargePerShield": 3,
                "ChargePerElite": 5,
                "ChargeBossTenPercent": 5,
                "FinalWaveChargeMultiplier": 1.25,
                "AutoDelaySeconds": 3.0,
                "AimSlowScale": 0.3,
                "Radius": 205.0,
                "AreaDamagePerSecond": 36.0,
                "EliteCurrentHealthRatio": 0.6,
                "BossMaxHealthRatio": 0.08,
                "BossStunSeconds": 1.0,
            }
        elif lid == "finale":
            lv["InitialGold"] = 140
            lv["WavePacing"]["CountdownSeconds"] = 1.8
            lv["Waves"] = build_finale_waves(routes[0], routes[1], routes[2])
            lv["Stratagem"] = {
                "Enabled": True,
                "Id": "eight_trigrams",
                "Name": "八阵图",
                "Description": "布下八阵大范围定身2秒并造成伤害；决战波次军令充能 +50%。",
                "MaxCharge": 100,
                "ChargePerFodder": 2,
                "ChargePerShield": 3,
                "ChargePerElite": 5,
                "ChargeBossTenPercent": 5,
                "FinalWaveChargeMultiplier": 1.5,
                "AutoDelaySeconds": 3.0,
                "AimSlowScale": 0.3,
                "Radius": 265.0,
                "AreaStunSeconds": 2.0,
                "EliteCurrentHealthRatio": 0.6,
                "BossMaxHealthRatio": 0.08,
                "BossStunSeconds": 2.0,
            }
        # 方案 A 难度重平衡：保留备战 10 将全员免费上阵与杂兵脆皮清屏底色，
        # 按关序与波次递增强化盾兵/精锐/军医/Boss 血量及推进速度，拉出 1×/2×/3× 真实战术张力。
        apply_difficulty_pressure(lv["Waves"], lid)
    return relief


DIFFICULTY_PROFILES = {
    "huangjin": {"fodder": 1.24, "shield": 1.58, "elite": 1.65, "boss": 1.95, "speed": 1.09},
    "hulao":    {"fodder": 1.32, "shield": 1.74, "elite": 1.84, "boss": 2.10, "speed": 1.12},
    "guandu":   {"fodder": 1.54, "shield": 2.12, "elite": 2.30, "boss": 2.65, "speed": 1.20},
    "chibi":    {"fodder": 1.12, "shield": 1.36, "elite": 1.46, "boss": 1.58, "speed": 1.05},
    "finale":   {"fodder": 1.36, "shield": 1.78, "elite": 1.92, "boss": 2.02, "speed": 1.13},
}


def apply_difficulty_pressure(waves: list[dict], level_id: str) -> None:
    prof = DIFFICULTY_PROFILES.get(level_id)
    if not prof or not waves:
        return
    total = max(1, len(waves) - 1)
    for idx, wave in enumerate(waves):
        progress = idx / total
        # 前期温和、中后段显著抬升压迫感
        wave_hp_ramp = 0.94 + 0.28 * progress
        wave_spd_ramp = 0.98 + 0.08 * progress
        for g in wave["Groups"]:
            eid = g["EnemyId"]
            if eid in ("infantry", "archer", "cavalry"):
                hp_mul = prof["fodder"]
            elif eid == "shield":
                hp_mul = prof["shield"]
            elif eid in ("elite", "healer"):
                hp_mul = prof["elite"]
            else:
                hp_mul = prof["boss"]
            g["HealthScale"] = round(g.get("HealthScale", 1.0) * hp_mul * wave_hp_ramp, 3)
            g["SpeedScale"] = round(g.get("SpeedScale", 1.0) * prof["speed"] * wave_spd_ramp, 3)


def generate_stratagem_assets() -> None:
    SKIN_DIR.mkdir(parents=True, exist_ok=True)
    font_file = FONT_PATH if FONT_PATH.exists() else FALLBACK_FONT_PATH
    if not font_file.exists():
        raise FileNotFoundError(f"找不到中文字体文件: {FONT_PATH} / {FALLBACK_FONT_PATH}")
    font = ImageFont.truetype(str(font_file), 136)

    # 1. 朱红“令”字印章（256x256 透明底）
    seal = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    d = ImageDraw.Draw(seal)
    cinnabar = (176, 46, 36, 255)
    cinnabar_dark = (128, 28, 22, 255)
    silk = (246, 239, 224, 255)
    d.rounded_rectangle((14, 14, 242, 242), radius=28, fill=cinnabar, outline=cinnabar_dark, width=6)
    d.rounded_rectangle((26, 26, 230, 230), radius=20, outline=(242, 212, 168, 200), width=3)
    d.text((128, 128), "令", fill=silk, font=font, anchor="mm")
    seal.save(SKIN_DIR / "stratagem_seal.png")

    # 2. 滚石计策徽章：若已落地高质量手绘艺术贴图则保留，否则程序生成回退
    if not (SKIN_DIR / "stratagem_rolling_stone.png").exists():
        stone = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        sd = ImageDraw.Draw(stone)
        sd.ellipse((24, 24, 232, 232), fill=(112, 98, 82, 255), outline=(64, 54, 44, 255), width=8)
        sd.polygon([(48, 118), (98, 52), (176, 62), (208, 128), (168, 198), (78, 188)], fill=(142, 126, 106, 255))
        sd.line([(72, 110), (144, 86), (174, 140)], fill=(74, 62, 50, 230), width=6)
        sd.arc((12, 12, 244, 244), start=200, end=330, fill=(212, 86, 56, 235), width=10)
        stone.save(SKIN_DIR / "stratagem_rolling_stone.png")

    # 3. 万箭齐发徽章（虎牢）：若已落地手绘贴图则保留
    if not (SKIN_DIR / "stratagem_arrow_volley.png").exists():
        arrow = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        ad = ImageDraw.Draw(arrow)
        ad.ellipse((18, 18, 238, 238), fill=(164, 122, 62, 48), outline=(176, 128, 60, 220), width=6)
        for ox, oy in [(-46, -24), (0, -40), (46, -24), (-24, 22), (28, 18)]:
            sx, sy = 100 + ox, 84 + oy
            ex, ey = 160 + ox, 188 + oy
            ad.line([(sx, sy), (ex, ey)], fill=(72, 52, 34, 255), width=7)
            ad.polygon([(ex, ey), (ex - 16, ey - 10), (ex - 4, ey - 22)], fill=(176, 46, 36, 255))
            ad.line([(sx - 8, sy - 6), (sx + 4, sy + 14)], fill=(238, 226, 198, 255), width=5)
        arrow.save(SKIN_DIR / "stratagem_arrow_volley.png")

    # 4. 火烧乌巢徽章（官渡）：若已落地手绘贴图则保留
    if not (SKIN_DIR / "stratagem_wuchao_fire.png").exists():
        wuchao = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        wd = ImageDraw.Draw(wuchao)
        wd.ellipse((18, 18, 238, 238), fill=(196, 68, 36, 55), outline=(188, 56, 32, 235), width=7)
        wd.polygon([(128, 32), (186, 118), (168, 206), (88, 206), (70, 118)], fill=(214, 78, 34, 255))
        wd.polygon([(128, 76), (162, 134), (150, 194), (106, 194), (94, 134)], fill=(244, 166, 62, 255))
        wd.ellipse((104, 152, 152, 198), fill=(252, 226, 152, 255))
        wuchao.save(SKIN_DIR / "stratagem_wuchao_fire.png")

    # 5. 东风火攻徽章（赤壁）：若已落地手绘贴图则保留
    if not (SKIN_DIR / "stratagem_east_wind.png").exists():
        east = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        ed = ImageDraw.Draw(east)
        ed.ellipse((18, 18, 238, 238), fill=(208, 86, 42, 48), outline=(212, 92, 44, 230), width=6)
        for y in (84, 128, 172):
            ed.arc((36, y - 34, 210, y + 34), start=190, end=350, fill=(236, 136, 54, 240), width=10)
        ed.polygon([(176, 64), (222, 118), (192, 178), (146, 124)], fill=(212, 62, 34, 245))
        east.save(SKIN_DIR / "stratagem_east_wind.png")

    # 6. 八阵图徽章（终局）：若已落地手绘贴图则保留
    if not (SKIN_DIR / "stratagem_eight_trigrams.png").exists():
        trigrams = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        td = ImageDraw.Draw(trigrams)
        import math
        oct_pts = [(128 + 104 * math.cos(math.radians(i * 45 + 22.5)), 128 + 104 * math.sin(math.radians(i * 45 + 22.5))) for i in range(8)]
        td.polygon(oct_pts, fill=(44, 114, 98, 62), outline=(44, 114, 98, 245))
        td.line(oct_pts + [oct_pts[0]], fill=(184, 146, 76, 255), width=7)
        td.ellipse((74, 74, 182, 182), fill=(246, 239, 224, 230), outline=(44, 114, 98, 255), width=6)
        td.pieslice((78, 78, 178, 178), start=90, end=270, fill=(44, 114, 98, 255))
        td.ellipse((103, 78, 153, 128), fill=(44, 114, 98, 255))
        td.ellipse((103, 128, 153, 178), fill=(246, 239, 224, 255))
        td.ellipse((120, 95, 136, 111), fill=(246, 239, 224, 255))
        td.ellipse((120, 145, 136, 161), fill=(44, 114, 98, 255))
        trigrams.save(SKIN_DIR / "stratagem_eight_trigrams.png")


STRATAGEM_ASSETS = (
    "stratagem_seal.png",
    "stratagem_rolling_stone.png",
    "stratagem_arrow_volley.png",
    "stratagem_wuchao_fire.png",
    "stratagem_east_wind.png",
    "stratagem_eight_trigrams.png",
)


def render_interim_relief_maps() -> None:
    """为尚未完成 AI 重绘的长弯道关卡（官渡/赤壁/终局）生成 2x 超采样水彩手绘风过渡底图，严格对齐新路线与精选阵台。"""
    MAPS_DIR.mkdir(parents=True, exist_ok=True)
    palettes = {
        "guandu": {
            "bg": "#95A46A", "hill": "#86975E", "meadow": "#A6B57A",
            "road_edge": "#876F4B", "road_base": "#CDB284", "road_core": "#DFC99D",
            "pad": "#B1BF82", "pad_rim": "#8E9E63",
        },
        "chibi": {
            "bg": "#869E6F", "hill": "#789062", "meadow": "#96AE7D",
            "road_edge": "#6D6857", "road_base": "#B8AE94", "road_core": "#CFC6AE",
            "pad": "#A0B886", "pad_rim": "#7D9566",
        },
        "finale": {
            "bg": "#8C9F74", "hill": "#7B8E64", "meadow": "#9BAE81",
            "road_edge": "#6F6857", "road_base": "#C4B99B", "road_core": "#DCD2B8",
            "pad": "#A4B888", "pad_rim": "#7E9266",
        },
    }
    scale = 2
    for lid, cfg in palettes.items():
        img = Image.new("RGB", (1920 * scale, 1080 * scale), cfg["bg"])
        d = ImageDraw.Draw(img)
        rng = random.Random(20261203 + sum(map(ord, lid)))

        def sc(pt):
            return (int(pt[0] * scale), int(pt[1] * scale))

        # 1. 柔和山坡层叠与纸面肌理
        for _ in range(18):
            cx, cy = rng.randint(60, 1860), rng.randint(40, 1040)
            rx, ry = rng.randint(160, 380), rng.randint(90, 210)
            col = rng.choice([cfg["hill"], cfg["meadow"]])
            d.ellipse((sc((cx - rx, cy - ry)), sc((cx + rx, cy + ry))), fill=col)

        for _ in range(12000):
            x, y = rng.randrange(1920 * scale), rng.randrange(1080 * scale)
            d.point((x, y), fill=rng.choice([cfg["hill"], cfg["meadow"], cfg["bg"]]))

        # 2. 关卡主题地貌（角落装饰，严禁挡路与阵台）
        if lid == "guandu":
            # 乌巢/四角麦田地块
            for fx, fy, fw, fh in [(40, 30, 220, 75), (1260, 15, 220, 65), (30, 975, 190, 75), (1680, 965, 210, 85)]:
                d.rectangle((sc((fx, fy)), sc((fx + fw, fy + fh))), fill="#D9B85C", outline="#8B6F42", width=3)
                for row in range(fy + 16, fy + fh - 8, 16):
                    d.line([sc((fx + 8, row)), sc((fx + fw - 8, row))], fill="#E8CA74", width=3)
        elif lid == "chibi":
            # 中央碧波长江、木船与江心连舟沙洲平台
            river = [(410, 480), (760, 470), (1180, 485), (1590, 475), (1590, 605), (1200, 615), (760, 598), (410, 608)]
            d.polygon([sc(p) for p in river], fill="#4E8384")
            d.line([sc(p) for p in river + [river[0]]], fill="#A7BC9A", width=8, joint="curve")
            for wy in (512, 542, 574):
                pts = [(430 + i * 55, wy + math.sin(i * 0.8 + wy) * 6) for i in range(21)]
                d.line([sc(p) for p in pts], fill="#6CA3A2", width=3)
            # 铁索连舟四连台与东西浅滩木筏
            d.line([sc((665, 540)), sc((1145, 540))], fill="#4A3A28", width=6)
            for rx in (695, 835, 975, 1115):
                d.rounded_rectangle((sc((rx - 52, 508)), sc((rx + 52, 572))), radius=14, fill="#B08A58", outline="#5A4026", width=4)
                for plank in range(-32, 40, 16):
                    d.line([sc((rx + plank, 512)), sc((rx + plank, 568))], fill="#8E6B3E", width=2)
            for bx, by in [(500, 544), (1320, 540)]:
                hull = [(bx - 40, by), (bx - 22, by + 18), (bx + 30, by + 16), (bx + 42, by - 4)]
                d.polygon([sc(p) for p in hull], fill="#7C5E3C", outline="#4E3822", width=3)
                d.line([sc((bx, by)), sc((bx, by - 42))], fill="#4E3822", width=4)
                d.polygon([sc((bx + 3, by - 40)), sc((bx + 34, by - 14)), sc((bx + 3, by - 8))], fill="#EAE0C6")

        # 3. 精选阵台下柔和开阔地坪
        for x, y, tag in RELIEF_CURATED_SLOTS[lid]:
            rx, ry = (48, 28) if tag == "vantage" else (44, 25)
            d.ellipse((sc((x - rx - 6, y - ry - 4)), sc((x + rx + 6, y + ry + 4))), fill=cfg["pad_rim"])
            d.ellipse((sc((x - rx, y - ry)), sc((x + rx, y + ry))), fill=cfg["pad"])

        # 4. 多层手绘古道与碎石纹理
        routes = [smooth_route(pts) for pts in RELIEF_ROUTE_POINTS[lid].values()]
        for pts_dicts in routes:
            pts = [sc((p["X"], p["Y"])) for p in pts_dicts]
            d.line(pts, fill=cfg["road_edge"], width=82 * scale, joint="curve")
            d.line(pts, fill=cfg["road_base"], width=68 * scale, joint="curve")
            d.line(pts, fill=cfg["road_core"], width=42 * scale, joint="curve")
            for i in range(0, len(pts_dicts), 3):
                px, py = pts_dicts[i]["X"], pts_dicts[i]["Y"]
                ox, oy = rng.randint(-28, 28), rng.randint(-18, 18)
                r = rng.randint(2, 4)
                d.ellipse((sc((px + ox - r, py + oy - r)), sc((px + ox + r, py + oy + r))), fill=cfg["road_edge"])

        # 5. 敌营木寨与守城雄关
        for pts_dicts in routes:
            sx, sy = pts_dicts[0]["X"], pts_dicts[0]["Y"]
            d.ellipse((sc((sx - 56, sy - 40)), sc((sx + 56, sy + 40))), fill="#B79263", outline="#5B4229", width=5)
            for ang in range(0, 360, 26):
                rad = math.radians(ang)
                px, py = sx + math.cos(rad) * 52, sy + math.sin(rad) * 36
                d.line([sc((px, py - 14)), sc((px, py + 8))], fill="#5B4229", width=6)
            d.polygon([sc((sx + 10, sy - 54)), sc((sx + 48, sy - 44)), sc((sx + 10, sy - 34))], fill="#B5382B")

        ex, ey = routes[0][-1]["X"], routes[0][-1]["Y"]
        gate_roof = "#2F5854" if lid != "finale" else "#C29434"
        d.rectangle((sc((ex - 68, ey - 54)), sc((ex + 68, ey + 54))), fill="#76736A", outline="#3E3C36", width=5)
        d.polygon([sc((ex - 80, ey - 28)), sc((ex, ey - 76)), sc((ex + 80, ey - 28))], fill=gate_roof, outline="#242420", width=4)

        out = img.resize((1920, 1080), Image.Resampling.LANCZOS)
        out.save(MAPS_DIR / f"{lid}.png")
        print("Rendered interim map:", MAPS_DIR / f"{lid}.png")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    parser.add_argument("--render-maps", action="store_true")
    args = parser.parse_args()
    if args.render_maps:
        render_interim_relief_maps()
    data = build_database()
    if args.verify_only:
        existing = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
        assert existing == data, "database-relief.json 与生成源不一致"
        for asset in STRATAGEM_ASSETS:
            assert (SKIN_DIR / asset).exists(), f"缺少计策贴图: {asset}"
        print("Verify passed.")
        return
    RELIEF_DB.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    generate_stratagem_assets()
    print("Generated:", RELIEF_DB)


if __name__ == "__main__":
    main()
