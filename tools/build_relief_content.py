"""生成解压玩法版 database-relief.json 与朱红印章/计策图标；绝不修改 database-topology.json。"""
from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
TOPOLOGY_DB = GAME_DIR / "database-topology.json"
RELIEF_DB = GAME_DIR / "database-relief.json"
SKIN_DIR = GAME_DIR / "UiSkin"
FONT_PATH = GAME_DIR / "Fonts/ChineseDisplay.otf"
FALLBACK_FONT_PATH = GAME_DIR / "Fonts/Chinese.otf"
VERSION = "relief-20261202-v1"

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
    # 虎牢合战（铁骑）：10 波，双路铁骑高占比冲锋，第5波张辽、第10波吕布（目标总赏金 ~2090，Boss 370）
    return [
        {
            "Name": "轻骑探关",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("cavalry", north, [6, 6], 0.0, batch_gap=3.2, intra_interval=0.22, health_scale=1.0)
                + make_batch_groups("infantry", south, [7, 7], 1.8, batch_gap=3.1, intra_interval=0.22, health_scale=1.0)
            ),
        },
        {
            "Name": "双翼游骑",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [6, 6], 0.0, batch_gap=3.2, intra_interval=0.22, health_scale=1.04)
                + make_batch_groups("cavalry", south, [6, 6], 1.2, batch_gap=3.2, intra_interval=0.22, health_scale=1.04)
                + make_batch_groups("archer", south, [5, 5], 5.5, batch_gap=3.3, intra_interval=0.22, health_scale=1.04)
            ),
        },
        {
            "Name": "步骑合进",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", north, [3, 3], 0.0, batch_gap=3.5, intra_interval=0.24, health_scale=1.08)
                + make_batch_groups("cavalry", north, [6, 6, 6], 1.6, batch_gap=3.2, intra_interval=0.20, health_scale=1.08)
                + make_batch_groups("infantry", south, [7, 7, 7], 2.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.08)
            ),
        },
        {
            "Name": "铁骑奔袭",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [7, 7, 7], 0.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.12)
                + make_batch_groups("cavalry", south, [7, 7], 1.4, batch_gap=3.2, intra_interval=0.20, health_scale=1.12)
                + make_batch_groups("archer", north, [6, 6], 6.4, batch_gap=3.3, intra_interval=0.22, health_scale=1.10)
            ),
        },
        {
            "Name": "张辽突阵",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [7, 7, 7], 0.0, batch_gap=3.0, intra_interval=0.20, health_scale=1.15)
                + make_batch_groups("cavalry", south, [6, 6, 6], 1.2, batch_gap=3.1, intra_interval=0.20, health_scale=1.15)
                + make_batch_groups("shield", south, [3, 3], 5.4, batch_gap=3.5, intra_interval=0.24, health_scale=1.15)
                + [{"EnemyId": "boss_zhang_liao", "RouteId": north, "Count": 1, "Interval": 1.0, "Delay": 7.8, "HealthScale": 1.0, "SpeedScale": 1.0}]
            ),
        },
        {
            "Name": "重骑压境",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("elite", north, [2, 2], 0.0, batch_gap=4.6, intra_interval=0.45, health_scale=1.15)
                + make_batch_groups("cavalry", south, [7, 7, 7], 1.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.18)
                + make_batch_groups("infantry", north, [7, 7, 7], 3.8, batch_gap=2.9, intra_interval=0.20, health_scale=1.18)
            ),
        },
        {
            "Name": "并州骁骑",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=3.0, intra_interval=0.19, health_scale=1.20)
                + make_batch_groups("cavalry", south, [7, 7, 7], 1.0, batch_gap=3.0, intra_interval=0.19, health_scale=1.20)
                + make_batch_groups("archer", south, [6, 6], 6.0, batch_gap=3.2, intra_interval=0.22, health_scale=1.18)
            ),
        },
        {
            "Name": "两路合围",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", north, [3, 3], 0.0, batch_gap=3.5, intra_interval=0.24, health_scale=1.22)
                + make_batch_groups("cavalry", north, [7, 7, 7], 1.5, batch_gap=3.0, intra_interval=0.19, health_scale=1.22)
                + make_batch_groups("elite", south, [2, 2], 2.0, batch_gap=4.5, intra_interval=0.45, health_scale=1.20)
                + make_batch_groups("infantry", south, [8, 8], 5.6, batch_gap=2.9, intra_interval=0.20, health_scale=1.22)
            ),
        },
        {
            "Name": "虎牢狂潮",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.24)
                + make_batch_groups("cavalry", south, [8, 8, 8], 0.8, batch_gap=2.9, intra_interval=0.18, health_scale=1.24)
                + make_batch_groups("archer", north, [7, 7], 6.4, batch_gap=3.2, intra_interval=0.20, health_scale=1.22)
            ),
        },
        {
            "Name": "温侯亲征",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", north, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.18, health_scale=1.26)
                + make_batch_groups("cavalry", south, [8, 8, 8], 0.8, batch_gap=2.9, intra_interval=0.18, health_scale=1.26)
                + make_batch_groups("elite", south, [2], 4.8, batch_gap=4.0, intra_interval=0.45, health_scale=1.22)
                + [{"EnemyId": "boss_lv_bu", "RouteId": north, "Count": 1, "Interval": 1.0, "Delay": 7.6, "HealthScale": 1.0, "SpeedScale": 1.0}]
            ),
        },
    ]


def build_guandu_waves(long_arc: str, short_arc: str) -> list[dict]:
    # 官渡沙盘（坚阵）：9 波，盾兵+弓手+军医混编，第9波袁绍携多名军医压境（目标总赏金 ~2440，Boss 260）
    return [
        {
            "Name": "粮道试探",
            "StartDelay": 0.8,
            "Groups": (
                make_batch_groups("shield", long_arc, [4, 4], 0.0, batch_gap=2.2, intra_interval=0.22, health_scale=1.0)
                + make_batch_groups("archer", long_arc, [7, 7], 1.4, batch_gap=2.2, intra_interval=0.20, health_scale=1.0)
                + make_batch_groups("infantry", short_arc, [7, 7], 2.6, batch_gap=2.2, intra_interval=0.20, health_scale=1.0)
            ),
        },
        {
            "Name": "盾弓推进",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("shield", long_arc, [4, 4, 4], 0.0, batch_gap=2.2, intra_interval=0.22, health_scale=1.05)
                + make_batch_groups("archer", long_arc, [8, 8], 1.6, batch_gap=2.2, intra_interval=0.19, health_scale=1.05)
                + make_batch_groups("healer", long_arc, [2], 2.8, batch_gap=3.0, intra_interval=0.40, health_scale=1.0)
                + make_batch_groups("infantry", short_arc, [7, 7, 7], 1.8, batch_gap=2.2, intra_interval=0.19, health_scale=1.05)
            ),
        },
        {
            "Name": "医营随军",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("shield", short_arc, [4, 4, 4], 0.0, batch_gap=2.2, intra_interval=0.22, health_scale=1.10)
                + make_batch_groups("healer", short_arc, [2, 2], 1.4, batch_gap=3.2, intra_interval=0.40, health_scale=1.05)
                + make_batch_groups("archer", long_arc, [8, 8, 8], 1.2, batch_gap=2.2, intra_interval=0.19, health_scale=1.10)
                + make_batch_groups("cavalry", long_arc, [6, 6], 4.8, batch_gap=2.4, intra_interval=0.20, health_scale=1.10)
            ),
        },
        {
            "Name": "铁壁缓压",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("shield", long_arc, [5, 5, 5], 0.0, batch_gap=2.2, intra_interval=0.22, health_scale=1.14)
                + make_batch_groups("archer", long_arc, [8, 8, 8], 1.4, batch_gap=2.2, intra_interval=0.19, health_scale=1.14)
                + make_batch_groups("healer", long_arc, [2, 2], 2.4, batch_gap=3.2, intra_interval=0.40, health_scale=1.08)
                + make_batch_groups("shield", short_arc, [4, 4], 2.2, batch_gap=2.4, intra_interval=0.22, health_scale=1.14)
                + make_batch_groups("infantry", short_arc, [8, 8], 4.2, batch_gap=2.2, intra_interval=0.19, health_scale=1.14)
            ),
        },
        {
            "Name": "重甲方阵",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("elite", long_arc, [2, 2], 0.0, batch_gap=3.4, intra_interval=0.40, health_scale=1.12)
                + make_batch_groups("shield", long_arc, [5, 5], 1.2, batch_gap=2.2, intra_interval=0.22, health_scale=1.18)
                + make_batch_groups("healer", long_arc, [2, 2], 2.2, batch_gap=3.2, intra_interval=0.40, health_scale=1.10)
                + make_batch_groups("archer", short_arc, [8, 8, 8], 1.6, batch_gap=2.2, intra_interval=0.19, health_scale=1.18)
                + make_batch_groups("cavalry", short_arc, [6, 6], 5.4, batch_gap=2.4, intra_interval=0.20, health_scale=1.18)
            ),
        },
        {
            "Name": "乌巢粮队",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("shield", long_arc, [5, 5, 5], 0.0, batch_gap=2.2, intra_interval=0.21, health_scale=1.20)
                + make_batch_groups("healer", long_arc, [3, 3], 1.4, batch_gap=3.2, intra_interval=0.38, health_scale=1.12)
                + make_batch_groups("archer", long_arc, [9, 9, 9], 2.0, batch_gap=2.1, intra_interval=0.19, health_scale=1.20)
                + make_batch_groups("shield", short_arc, [4, 4, 4], 1.6, batch_gap=2.3, intra_interval=0.21, health_scale=1.20)
                + make_batch_groups("infantry", short_arc, [9, 9], 4.8, batch_gap=2.2, intra_interval=0.19, health_scale=1.20)
            ),
        },
        {
            "Name": "双弧合逼",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("elite", short_arc, [2, 2], 0.0, batch_gap=3.4, intra_interval=0.40, health_scale=1.18)
                + make_batch_groups("shield", long_arc, [5, 5, 5], 1.0, batch_gap=2.2, intra_interval=0.21, health_scale=1.22)
                + make_batch_groups("healer", long_arc, [3, 2], 2.0, batch_gap=3.2, intra_interval=0.38, health_scale=1.15)
                + make_batch_groups("archer", short_arc, [9, 9, 9], 1.6, batch_gap=2.1, intra_interval=0.19, health_scale=1.22)
                + make_batch_groups("cavalry", long_arc, [6, 6], 6.0, batch_gap=2.4, intra_interval=0.20, health_scale=1.22)
            ),
        },
        {
            "Name": "河北精锐",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("elite", long_arc, [2, 2], 0.0, batch_gap=3.4, intra_interval=0.40, health_scale=1.20)
                + make_batch_groups("shield", long_arc, [6, 6, 6], 1.0, batch_gap=2.2, intra_interval=0.21, health_scale=1.25)
                + make_batch_groups("healer", long_arc, [3, 3], 2.0, batch_gap=3.2, intra_interval=0.38, health_scale=1.18)
                + make_batch_groups("archer", short_arc, [9, 9, 9], 1.4, batch_gap=2.1, intra_interval=0.18, health_scale=1.25)
                + make_batch_groups("shield", short_arc, [4, 4], 4.4, batch_gap=2.3, intra_interval=0.21, health_scale=1.25)
            ),
        },
        {
            "Name": "四世三公",
            "StartDelay": 1.2,
            "Groups": (
                make_batch_groups("shield", long_arc, [6, 6, 6], 0.0, batch_gap=2.2, intra_interval=0.21, health_scale=1.26)
                + make_batch_groups("healer", long_arc, [3, 3, 2], 1.4, batch_gap=3.0, intra_interval=0.38, health_scale=1.20)
                + make_batch_groups("archer", long_arc, [9, 9, 9], 2.0, batch_gap=2.1, intra_interval=0.18, health_scale=1.26)
                + make_batch_groups("elite", short_arc, [2, 2], 1.8, batch_gap=3.4, intra_interval=0.40, health_scale=1.22)
                + make_batch_groups("infantry", short_arc, [9, 9, 9], 3.4, batch_gap=2.1, intra_interval=0.18, health_scale=1.26)
                + [{"EnemyId": "boss_yuan_shao", "RouteId": long_arc, "Count": 1, "Interval": 1.0, "Delay": 6.4, "HealthScale": 0.75, "SpeedScale": 1.0}]
            ),
        },
    ]


def build_chibi_waves(north_bank: str, south_bank: str) -> list[dict]:
    # 赤壁两岸（连营）：8 波，批内间隔 0.15s 的紧密方阵，第4波许褚、第8波曹操（目标总赏金 ~2628，Boss 450）
    return [
        {
            "Name": "前锋渡江",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", north_bank, [10, 10, 10], 0.0, batch_gap=3.0, intra_interval=0.15, health_scale=1.0)
                + make_batch_groups("archer", south_bank, [8, 8, 8], 1.4, batch_gap=3.1, intra_interval=0.15, health_scale=1.0)
            ),
        },
        {
            "Name": "水寨密阵",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", north_bank, [10, 10, 10], 0.0, batch_gap=2.9, intra_interval=0.15, health_scale=1.06)
                + make_batch_groups("shield", north_bank, [4, 4], 2.4, batch_gap=3.4, intra_interval=0.18, health_scale=1.06)
                + make_batch_groups("archer", south_bank, [9, 9, 9], 1.2, batch_gap=2.9, intra_interval=0.15, health_scale=1.06)
                + make_batch_groups("cavalry", south_bank, [6, 6], 5.6, batch_gap=3.3, intra_interval=0.16, health_scale=1.06)
            ),
        },
        {
            "Name": "铁索连舟",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", south_bank, [12, 12, 12], 0.0, batch_gap=2.9, intra_interval=0.15, health_scale=1.12)
                + make_batch_groups("shield", south_bank, [5, 5], 2.2, batch_gap=3.3, intra_interval=0.18, health_scale=1.12)
                + make_batch_groups("archer", north_bank, [10, 10, 10], 1.2, batch_gap=2.9, intra_interval=0.15, health_scale=1.12)
                + make_batch_groups("cavalry", north_bank, [7, 7], 5.2, batch_gap=3.2, intra_interval=0.16, health_scale=1.12)
            ),
        },
        {
            "Name": "虎痴压岸",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", south_bank, [5, 5, 5], 0.0, batch_gap=3.2, intra_interval=0.18, health_scale=1.16)
                + make_batch_groups("infantry", south_bank, [12, 12, 12], 1.4, batch_gap=2.8, intra_interval=0.15, health_scale=1.16)
                + make_batch_groups("archer", north_bank, [10, 10, 10], 1.0, batch_gap=2.9, intra_interval=0.15, health_scale=1.16)
                + make_batch_groups("elite", north_bank, [2, 2], 4.2, batch_gap=4.4, intra_interval=0.40, health_scale=1.15)
                + [{"EnemyId": "boss_xu_chu", "RouteId": south_bank, "Count": 1, "Interval": 1.0, "Delay": 7.6, "HealthScale": 0.52, "SpeedScale": 1.0}]
            ),
        },
        {
            "Name": "连营十里",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", north_bank, [12, 12, 12, 12], 0.0, batch_gap=3.8, intra_interval=0.15, health_scale=1.20)
                + make_batch_groups("archer", south_bank, [12, 12, 12], 2.4, batch_gap=3.8, intra_interval=0.15, health_scale=1.20)
                + make_batch_groups("cavalry", south_bank, [8, 8], 7.4, batch_gap=3.8, intra_interval=0.16, health_scale=1.20)
                + make_batch_groups("healer", north_bank, [2, 2], 5.2, batch_gap=4.6, intra_interval=0.40, health_scale=1.15)
            ),
        },
        {
            "Name": "北军合渡",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("elite", north_bank, [2, 2], 0.0, batch_gap=5.0, intra_interval=0.40, health_scale=1.20)
                + make_batch_groups("infantry", north_bank, [12, 12, 12, 12], 1.8, batch_gap=3.8, intra_interval=0.15, health_scale=1.22)
                + make_batch_groups("shield", south_bank, [6, 6, 6], 2.2, batch_gap=3.9, intra_interval=0.17, health_scale=1.22)
                + make_batch_groups("archer", south_bank, [12, 12, 12], 4.4, batch_gap=3.8, intra_interval=0.15, health_scale=1.22)
                + make_batch_groups("cavalry", north_bank, [8, 8], 9.2, batch_gap=3.8, intra_interval=0.16, health_scale=1.22)
            ),
        },
        {
            "Name": "火锁长阵",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", north_bank, [14, 14, 14, 14], 0.0, batch_gap=3.9, intra_interval=0.15, health_scale=1.24)
                + make_batch_groups("infantry", south_bank, [12, 12, 12, 12], 2.6, batch_gap=3.9, intra_interval=0.15, health_scale=1.24)
                + make_batch_groups("shield", north_bank, [5, 5], 5.6, batch_gap=4.0, intra_interval=0.17, health_scale=1.24)
                + make_batch_groups("elite", south_bank, [2, 2], 6.4, batch_gap=4.8, intra_interval=0.40, health_scale=1.22)
                + make_batch_groups("healer", south_bank, [2, 2], 7.4, batch_gap=4.6, intra_interval=0.40, health_scale=1.18)
            ),
        },
        {
            "Name": "赤壁决江",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", north_bank, [14, 14, 14, 14], 0.0, batch_gap=3.9, intra_interval=0.15, health_scale=1.26)
                + make_batch_groups("archer", south_bank, [12, 12, 12, 12], 2.4, batch_gap=3.9, intra_interval=0.15, health_scale=1.26)
                + make_batch_groups("shield", north_bank, [6, 6], 5.4, batch_gap=4.0, intra_interval=0.17, health_scale=1.26)
                + make_batch_groups("cavalry", south_bank, [8, 8], 8.6, batch_gap=3.8, intra_interval=0.16, health_scale=1.26)
                + make_batch_groups("elite", north_bank, [2, 2], 6.8, batch_gap=4.8, intra_interval=0.40, health_scale=1.24)
                + [{"EnemyId": "boss_cao_cao", "RouteId": north_bank, "Count": 1, "Interval": 1.0, "Delay": 11.4, "HealthScale": 0.52, "SpeedScale": 1.0}]
            ),
        },
    ]


def build_finale_waves(nw: str, sw: str, east: str) -> list[dict]:
    # 群雄终局（混编）：8 波，三路汇合，第4波关羽、第8波吕布+司马懿（决战充能+50%，目标总赏金 ~2310，Boss 720）
    return [
        {
            "Name": "三路试探",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", nw, [7, 7], 0.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.0)
                + make_batch_groups("cavalry", sw, [5, 5], 1.2, batch_gap=3.3, intra_interval=0.20, health_scale=1.0)
                + make_batch_groups("archer", east, [6, 6], 2.0, batch_gap=3.1, intra_interval=0.20, health_scale=1.0)
            ),
        },
        {
            "Name": "合围初成",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", nw, [3, 3], 0.0, batch_gap=3.4, intra_interval=0.22, health_scale=1.06)
                + make_batch_groups("infantry", nw, [7, 7], 1.6, batch_gap=3.0, intra_interval=0.20, health_scale=1.06)
                + make_batch_groups("cavalry", sw, [6, 6], 1.2, batch_gap=3.2, intra_interval=0.20, health_scale=1.06)
                + make_batch_groups("archer", east, [7, 7], 2.2, batch_gap=3.0, intra_interval=0.20, health_scale=1.06)
            ),
        },
        {
            "Name": "群雄并进",
            "StartDelay": 2.5,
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
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", nw, [8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.19, health_scale=1.16)
                + make_batch_groups("cavalry", sw, [6, 6], 1.2, batch_gap=3.2, intra_interval=0.20, health_scale=1.16)
                + make_batch_groups("archer", east, [7, 7], 1.6, batch_gap=3.0, intra_interval=0.20, health_scale=1.16)
                + make_batch_groups("elite", sw, [2], 4.2, batch_gap=4.2, intra_interval=0.45, health_scale=1.15)
                + [{"EnemyId": "boss_guan_yu", "RouteId": nw, "Count": 1, "Interval": 1.0, "Delay": 7.4, "HealthScale": 0.32, "SpeedScale": 1.0}]
            ),
        },
        {
            "Name": "铁骑破军",
            "StartDelay": 2.5,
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
            "StartDelay": 2.5,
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
            "StartDelay": 2.5,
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
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", nw, [9, 9, 9], 0.0, batch_gap=2.8, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("cavalry", sw, [8, 8, 8], 0.8, batch_gap=3.0, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("archer", east, [9, 9, 9], 1.4, batch_gap=2.9, intra_interval=0.18, health_scale=1.20)
                + make_batch_groups("elite", east, [2, 2], 4.2, batch_gap=4.2, intra_interval=0.45, health_scale=1.18)
                + [{"EnemyId": "boss_lv_bu", "RouteId": nw, "Count": 1, "Interval": 1.0, "Delay": 7.6, "HealthScale": 0.56, "SpeedScale": 1.0}]
                + [{"EnemyId": "boss_sima_yi", "RouteId": east, "Count": 1, "Interval": 1.0, "Delay": 15.2, "HealthScale": 0.48, "SpeedScale": 1.0}]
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
        routes = [r["Id"] for r in lv["Routes"]]
        lv["CombatRuleVersion"] = VERSION
        lv["WavePacing"] = copy.deepcopy(common_pacing)
        lv["FactionCombo"] = copy.deepcopy(common_combo)
        relief_map = ROOT / "UnityGame" / "Assets" / "Resources" / "Game" / "MapsRelief" / f"{lid}.png"
        if relief_map.exists():
            lv["MapResource"] = f"Game/MapsRelief/{lid}"

        if lid == "huangjin":
            lv["InitialGold"] = 355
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
            lv["InitialGold"] = 600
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
            lv["InitialGold"] = 500
            lv["WavePacing"]["CountdownSeconds"] = 1.0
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
            lv["InitialGold"] = 660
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
            lv["InitialGold"] = 720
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
    return relief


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


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()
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
