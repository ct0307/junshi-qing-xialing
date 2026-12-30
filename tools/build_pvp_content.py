"""确定性生成《军师请下令》PvP「沙盘会战 · 军师对弈」三图对称运行时配置与底图资源。"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import shutil
import sys
from pathlib import Path
from typing import Any

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SPEC_ASSETS = ROOT / "docs/superpowers/specs/assets/pvp-bowang"
CHIBI_ASSETS = ROOT / "docs/superpowers/specs/assets/pvp-chibi"
DINGJUN_ASSETS = ROOT / "docs/superpowers/specs/assets/pvp-dingjun"
RESOURCES = ROOT / "UnityGame/Assets/Resources"
GAME = RESOURCES / "Game"
META_DB = GAME / "database-meta.json"
OUT_CATALOG = GAME / "pvp-campaign-catalog.json"
OUT_BOWANG_MAP = GAME / "MapsPvp/pvp_bowang.png"
OUT_CHIBI_MAP = GAME / "MapsPvp/pvp_chibi.png"
OUT_DINGJUN_MAP = GAME / "MapsPvp/pvp_dingjun.png"

SRC_BOWANG_PNG = SPEC_ASSETS / "bowang_concept_night.png"
SRC_CHIBI_PNG = CHIBI_ASSETS / "chibi_concept_night.png"
SRC_DINGJUN_PNG = DINGJUN_ASSETS / "dingjun_concept_day.png"

PROTOCOL_VERSION = "pvp-campaign-v1"
EXPECTED_MAP_SIZE = (1920, 1080)

# CampaignSide: Neutral=0, West=1, East=2
SIDE_NEUTRAL = 0
SIDE_WEST = 1
SIDE_EAST = 2


def pt(x: float, y: float) -> dict[str, float]:
    return {"X": round(float(x), 1), "Y": round(float(y), 1)}


def polyline_length(points: list[dict[str, float]]) -> float:
    total = 0.0
    for i in range(1, len(points)):
        dx = points[i]["X"] - points[i - 1]["X"]
        dy = points[i]["Y"] - points[i - 1]["Y"]
        total += math.hypot(dx, dy)
    return total


def project_edge_t(points: list[dict[str, float]], target: dict[str, float]) -> float:
    """计算目标点沿折线 Waypoints 的归一化弧长比例 [0..1]。"""
    total = polyline_length(points)
    if total <= 1e-4:
        return 0.5
    best_dist = 1e18
    best_s = total * 0.5
    accum = 0.0
    for i in range(1, len(points)):
        ax, ay = points[i - 1]["X"], points[i - 1]["Y"]
        bx, by = points[i]["X"], points[i]["Y"]
        vx, vy = bx - ax, by - ay
        seg_len_sq = vx * vx + vy * vy
        seg_len = math.sqrt(seg_len_sq)
        if seg_len <= 1e-6:
            continue
        t = ((target["X"] - ax) * vx + (target["Y"] - ay) * vy) / seg_len_sq
        t = max(0.0, min(1.0, t))
        px, py = ax + vx * t, ay + vy * t
        d = math.hypot(target["X"] - px, target["Y"] - py)
        if d < best_dist:
            best_dist = d
            best_s = accum + seg_len * t
        accum += seg_len
    return round(max(0.15, min(0.85, best_s / total)), 3)


def make_nodes(coords: dict[str, tuple[float, float]]) -> list[dict[str, Any]]:
    return [
        {
            "Id": "camp_west",
            "Name": "西军大营",
            "Position": pt(*coords["camp_west"]),
            "IsCamp": True,
            "InitialOwner": SIDE_WEST,
            "FoodPerSecond": 4.5,
            "Lv2FoodPerSecond": 4.5,
            "UpgradeCost": 0,
            "Lv2TowerDps": 0.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 340.0,
        },
        {
            "Id": "camp_east",
            "Name": "东军大营",
            "Position": pt(*coords["camp_east"]),
            "IsCamp": True,
            "InitialOwner": SIDE_EAST,
            "FoodPerSecond": 4.5,
            "Lv2FoodPerSecond": 4.5,
            "UpgradeCost": 0,
            "Lv2TowerDps": 0.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 340.0,
        },
        {
            "Id": "pass_west_mid",
            "Name": "西前哨关",
            "Position": pt(*coords["pass_west_mid"]),
            "IsCamp": False,
            "InitialOwner": SIDE_WEST,
            "FoodPerSecond": 1.6,
            "Lv2FoodPerSecond": 2.6,
            "UpgradeCost": 120,
            "Lv2TowerDps": 28.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 280.0,
        },
        {
            "Id": "pass_east_mid",
            "Name": "东前哨关",
            "Position": pt(*coords["pass_east_mid"]),
            "IsCamp": False,
            "InitialOwner": SIDE_EAST,
            "FoodPerSecond": 1.6,
            "Lv2FoodPerSecond": 2.6,
            "UpgradeCost": 120,
            "Lv2TowerDps": 28.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 280.0,
        },
        {
            "Id": "pass_center",
            "Name": "中军要隘",
            "Position": pt(*coords["pass_center"]),
            "IsCamp": False,
            "InitialOwner": SIDE_NEUTRAL,
            "FoodPerSecond": 2.4,
            "Lv2FoodPerSecond": 3.6,
            "UpgradeCost": 140,
            "Lv2TowerDps": 35.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 280.0,
        },
        {
            "Id": "pass_north",
            "Name": "北路粮仓",
            "Position": pt(*coords["pass_north"]),
            "IsCamp": False,
            "InitialOwner": SIDE_NEUTRAL,
            "FoodPerSecond": 2.8,
            "Lv2FoodPerSecond": 4.2,
            "UpgradeCost": 140,
            "Lv2TowerDps": 26.0,
            "StratagemChargeBonus": 0.0,
            "VisionRadius": 280.0,
        },
        {
            "Id": "pass_south",
            "Name": "南路渡口",
            "Position": pt(*coords["pass_south"]),
            "IsCamp": False,
            "InitialOwner": SIDE_NEUTRAL,
            "FoodPerSecond": 2.4,
            "Lv2FoodPerSecond": 3.6,
            "UpgradeCost": 140,
            "Lv2TowerDps": 26.0,
            "StratagemChargeBonus": 0.18,
            "VisionRadius": 280.0,
        },
    ]


def build_edges_and_ambushes(
    coords: dict[str, tuple[float, float]],
    mid_lengths: tuple[float, float, float, float, float, float],
    mids: dict[str, list[tuple[float, float]]],
    ambush_meta: list[tuple[str, str, str, tuple[float, float]]],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    len_w_mid, len_wm_c, len_w_n, len_w_s, len_x_nc, len_x_sc = mid_lengths

    def edge(
        eid: str, a: str, b: str, length: float, shortcut: bool, lane: str
    ) -> dict[str, Any]:
        pts = [pt(*coords[a])]
        for mxy in mids.get(eid, []):
            pts.append(pt(*mxy))
        pts.append(pt(*coords[b]))
        return {
            "Id": eid,
            "NodeA": a,
            "NodeB": b,
            "TravelLength": float(length),
            "IsShortcut": shortcut,
            "LaneTag": lane,
            "Waypoints": pts,
        }

    edges = [
        edge("e_w_mid", "camp_west", "pass_west_mid", len_w_mid, False, "mid"),
        edge("e_e_mid", "pass_east_mid", "camp_east", len_w_mid, False, "mid"),
        edge("e_wm_c", "pass_west_mid", "pass_center", len_wm_c, False, "mid"),
        edge("e_em_c", "pass_center", "pass_east_mid", len_wm_c, False, "mid"),
        edge("e_w_n", "camp_west", "pass_north", len_w_n, False, "north"),
        edge("e_e_n", "pass_north", "camp_east", len_w_n, False, "north"),
        edge("e_w_s", "camp_west", "pass_south", len_w_s, False, "south"),
        edge("e_e_s", "pass_south", "camp_east", len_w_s, False, "south"),
        edge("e_x_nc", "pass_north", "pass_center", len_x_nc, True, "shortcut"),
        edge("e_x_sc", "pass_south", "pass_center", len_x_sc, True, "shortcut"),
    ]
    edge_map = {e["Id"]: e for e in edges}

    ambushes: list[dict[str, Any]] = []
    for aid, aname, eid, xy in ambush_meta:
        apos = pt(*xy)
        et = project_edge_t(edge_map[eid]["Waypoints"], apos)
        ambushes.append(
            {
                "Id": aid,
                "Name": aname,
                "EdgeId": eid,
                "EdgeT": et,
                "Position": apos,
            }
        )
    return edges, ambushes


def build_maps() -> list[dict[str, Any]]:
    # 1. 博望古道（均衡经典图：北路设伏快至 2.0s，南路粮仓 +15%）
    bw_coords = {
        "camp_west": (235, 515),
        "pass_west_mid": (568, 514),
        "pass_center": (960, 465),
        "pass_east_mid": (1394, 464),
        "camp_east": (1760, 455),
        "pass_north": (965, 226),
        "pass_south": (980, 695),
    }
    bw_mids = {
        "e_w_n": [(543, 450), (715, 320)],
        "e_e_n": [(1175, 285), (1440, 290)],
        "e_w_s": [(545, 650), (695, 688)],
        "e_e_s": [(1365, 690), (1560, 610)],
        "e_x_nc": [(962, 345)],
        "e_x_sc": [(970, 582)],
    }
    bw_amb = [
        ("amb_nw", "北坡西林", "e_w_n", (715, 320)),
        ("amb_ne", "北坡东林", "e_e_n", (1175, 285)),
        ("amb_sw", "南湾西苇", "e_w_s", (695, 688)),
        ("amb_se", "南湾东苇", "e_e_s", (1365, 690)),
        ("amb_xn", "北中隘林", "e_x_nc", (962, 345)),
        ("amb_xs", "南中溪林", "e_x_sc", (970, 582)),
    ]
    bw_edges, bw_ambushes = build_edges_and_ambushes(
        bw_coords, (360, 400, 620, 760, 270, 280), bw_mids, bw_amb
    )

    # 2. 赤壁连环岸（水火奇谋图：中路火伤 +25% 且引燃同路，南湾探伏 155px）
    cb_coords = {
        "camp_west": (235, 512),
        "pass_west_mid": (595, 510),
        "pass_center": (981, 502),
        "pass_east_mid": (1388, 502),
        "camp_east": (1748, 465),
        "pass_north": (1040, 205),
        "pass_south": (980, 752),
    }
    cb_mids = {
        "e_w_n": [(548, 445), (767, 305)],
        "e_e_n": [(1215, 210), (1460, 275)],
        "e_w_s": [(575, 665), (740, 700)],
        "e_e_s": [(1365, 712), (1565, 625)],
        "e_x_nc": [(1010, 354)],
        "e_x_sc": [(980, 626)],
    }
    cb_amb = [
        ("amb_nw", "栈桥西松", "e_w_n", (767, 305)),
        ("amb_ne", "栈桥东松", "e_e_n", (1215, 210)),
        ("amb_sw", "芦苇西湾", "e_w_s", (740, 700)),
        ("amb_se", "芦苇东湾", "e_e_s", (1365, 712)),
        ("amb_xn", "江心北隙", "e_x_nc", (1010, 354)),
        ("amb_xs", "江心南隙", "e_x_sc", (980, 626)),
    ]
    cb_edges, cb_ambushes = build_edges_and_ambushes(
        cb_coords, (320, 350, 640, 780, 260, 270), cb_mids, cb_amb
    )

    # 3. 定军山险道（山地奇袭图：南路急坡 +14% 移速，北路高地 +45px 视野）
    dj_coords = {
        "camp_west": (235, 515),
        "pass_west_mid": (640, 535),
        "pass_center": (1052, 607),
        "pass_east_mid": (1350, 567),
        "camp_east": (1715, 455),
        "pass_north": (1040, 192),
        "pass_south": (920, 762),
    }
    dj_mids = {
        "e_w_n": [(535, 360), (665, 245)],
        "e_e_n": [(1340, 152), (1545, 265)],
        "e_w_s": [(540, 620), (660, 720)],
        "e_e_s": [(1260, 740), (1505, 620)],
        "e_x_nc": [(1046, 400)],
        "e_x_sc": [(986, 684)],
    }
    dj_amb = [
        ("amb_nw", "悬崖西松", "e_w_n", (665, 245)),
        ("amb_ne", "悬崖东松", "e_e_n", (1340, 152)),
        ("amb_sw", "急坡西林", "e_w_s", (660, 720)),
        ("amb_se", "急坡东林", "e_e_s", (1260, 740)),
        ("amb_xn", "盘山北道", "e_x_nc", (1046, 400)),
        ("amb_xs", "盘山南道", "e_x_sc", (986, 684)),
    ]
    dj_edges, dj_ambushes = build_edges_and_ambushes(
        dj_coords, (420, 480, 660, 560, 260, 260), dj_mids, dj_amb
    )

    return [
        {
            "Id": "pvp_bowang",
            "Name": "博望古道",
            "Subtitle": "月夜林隘 · 均衡沙盘对弈",
            "Story": "北路设伏仅需 2.0s，南路粮仓产粮额外 +15%。两翼伏兵卡住粮道，正面斗将争中隘。",
            "Theme": "bowang_night",
            "MapResource": "Game/MapsPvp/pvp_bowang",
            "AmbushPrepSecondsOverride": 2.0,
            "SouthFoodMultiplier": 1.15,
            "MidFireDamageMultiplier": 1.0,
            "MidFireSpreads": False,
            "SouthScoutRevealRadius": 0.0,
            "SouthSpeedMultiplier": 1.0,
            "NorthVisionBonus": 0.0,
            "RecommendedRoster": [
                "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo"
            ],
            "Nodes": make_nodes(bw_coords),
            "Edges": bw_edges,
            "AmbushSpots": bw_ambushes,
        },
        {
            "Id": "pvp_chibi",
            "Name": "赤壁连环岸",
            "Subtitle": "江火夜战 · 水火奇谋对弈",
            "Story": "中路连环艨艟最短直冲，火烧连营与中路火攻伤害 +25% 且引燃同路敌军；南湾芦苇遮蔽斥候探伏至 155px。",
            "Theme": "chibi_firewater",
            "MapResource": "Game/MapsPvp/pvp_chibi",
            "AmbushPrepSecondsOverride": 0.0,
            "SouthFoodMultiplier": 1.0,
            "MidFireDamageMultiplier": 1.25,
            "MidFireSpreads": True,
            "SouthScoutRevealRadius": 155.0,
            "SouthSpeedMultiplier": 1.0,
            "NorthVisionBonus": 0.0,
            "RecommendedRoster": [
                "zhou_yu", "lu_xun", "lv_meng", "sun_ce", "taishi_ci", "lu_su"
            ],
            "Nodes": make_nodes(cb_coords),
            "Edges": cb_edges,
            "AmbushSpots": cb_ambushes,
        },
        {
            "Id": "pvp_dingjun",
            "Name": "定军山险道",
            "Subtitle": "秋山白昼 · 山地奇袭对弈",
            "Story": "南路急坡行军移速 +14%，北路悬崖高地明视野半径 +45px，中路曲折最长最易遭小道截粮。",
            "Theme": "dingjun_day",
            "MapResource": "Game/MapsPvp/pvp_dingjun",
            "AmbushPrepSecondsOverride": 0.0,
            "SouthFoodMultiplier": 1.0,
            "MidFireDamageMultiplier": 1.0,
            "MidFireSpreads": False,
            "SouthScoutRevealRadius": 0.0,
            "SouthSpeedMultiplier": 1.14,
            "NorthVisionBonus": 45.0,
            "RecommendedRoster": [
                "huang_zhong", "zhao_yun", "ma_chao", "wei_yan", "fa_zheng", "liu_bei"
            ],
            "Nodes": make_nodes(dj_coords),
            "Edges": dj_edges,
            "AmbushSpots": dj_ambushes,
        },
    ]


def build_stratagems() -> list[dict[str, Any]]:
    return [
        {
            "Id": "camp_fire_chain",
            "Name": "火烧连营",
            "Description": "目标 175px 点燃 8 秒火带：每秒 38 灼烧与 -5 士气，并临时阻断覆盖路段通行与粮道连通。",
            "Radius": 175.0,
            "DurationSeconds": 8.0,
            "Dps": 38.0,
            "MoraleDrainPerSecond": 5.0,
            "SlowRatio": 0.0,
            "HasteBonus": 0.0,
            "InstantMoraleBoost": 0.0,
            "BlocksSupplyAndRoad": True,
            "CloaksAlliesAndBreaksFlank": False,
        },
        {
            "Id": "camp_eight_mist",
            "Name": "八阵迷雾",
            "Description": "目标 220px 布下 8 秒寒雾：敌军减速 40%，阵内己方对外隐形并立刻解除腹背受敌锁退。",
            "Radius": 220.0,
            "DurationSeconds": 8.0,
            "Dps": 0.0,
            "MoraleDrainPerSecond": 0.0,
            "SlowRatio": 0.40,
            "HasteBonus": 0.0,
            "InstantMoraleBoost": 0.0,
            "BlocksSupplyAndRoad": False,
            "CloaksAlliesAndBreaksFlank": True,
        },
        {
            "Id": "camp_forced_rally",
            "Name": "疾行鼓舞",
            "Description": "目标 260px 鼓舞己方部曲 8 秒：移速 +35%、士气立即 +25、斗将攻速 +25%。",
            "Radius": 260.0,
            "DurationSeconds": 8.0,
            "Dps": 0.0,
            "MoraleDrainPerSecond": 0.0,
            "SlowRatio": 0.0,
            "HasteBonus": 0.35,
            "InstantMoraleBoost": 25.0,
            "BlocksSupplyAndRoad": False,
            "CloaksAlliesAndBreaksFlank": False,
        },
    ]


def build_aux_units() -> list[dict[str, Any]]:
    return [
        {
            "Id": "aux_scout",
            "Name": "轻骑斥候",
            "Kind": "scout",
            "FoodCost": 30,
            "CooldownSeconds": 8.0,
            "UnlockAct": 1,
            "MaxHealth": 140.0,
            "MoveSpeed": 124.0,
            "AttackDamage": 12.0,
            "SiegeMultiplier": 0.5,
            "VisionRadius": 340.0,
            "RevealAmbushRadius": 185.0,
        },
        {
            "Id": "aux_decoy",
            "Name": "疑兵虚旗",
            "Kind": "decoy",
            "FoodCost": 35,
            "CooldownSeconds": 14.0,
            "UnlockAct": 1,
            "MaxHealth": 1.0,
            "MoveSpeed": 76.0,
            "AttackDamage": 0.0,
            "SiegeMultiplier": 0.0,
            "VisionRadius": 150.0,
            "RevealAmbushRadius": 0.0,
        },
        {
            "Id": "aux_siege",
            "Name": "护粮冲车",
            "Kind": "siege",
            "FoodCost": 65,
            "CooldownSeconds": 18.0,
            "UnlockAct": 2,
            "MaxHealth": 520.0,
            "MoveSpeed": 64.0,
            "AttackDamage": 20.0,
            "SiegeMultiplier": 2.2,
            "VisionRadius": 200.0,
            "RevealAmbushRadius": 0.0,
        },
    ]


def build_balance() -> dict[str, Any]:
    return {
        "PrepSeconds": 20,
        "MaxMatchSeconds": 720,
        "Act2StartSeconds": 180,
        "Act3StartSeconds": 450,
        "CampMaxHealth": 1000.0,
        "MaxMomentum": 1000.0,
        "InitialFood": 260.0,
        "BaseCampFoodPerSecond": 4.5,
        "ConvoyStartSeconds": 120.0,
        "ConvoyIntervalSeconds": 20.0,
        "ConvoyHealth": 260.0,
        "ConvoySpeed": 58.0,
        "ConvoyDeliverFood": 55.0,
        "ConvoyRaidFood": 65.0,
        "ConvoyRaidMomentumLoss": 25.0,
        "SquadRoutMomentumLoss": 24.0,
        "OutpostFlipMomentumLoss": 22.0,
        "SquadRecoverySeconds": 28.0,
        "RedeployCostRatio": 0.45,
        "MaxSimultaneousAmbushes": 2,
        "AmbushPrepSeconds": 2.5,
        "AmbushAutoRadius": 150.0,
        "AmbushAutoMultiplier": 1.75,
        "AmbushAutoMoraleHit": 25.0,
        "AmbushManualRadius": 240.0,
        "AmbushManualMultiplier": 1.35,
        "AmbushManualMoraleHit": 15.0,
        "ScoutRevealRadius": 185.0,
        "FogDetectRadius": 480.0,
        "StratagemMaxCharge": 100.0,
        "StratagemPassiveChargePerSecond": 0.09,
        "OutOfSupplyMoraleLossPerSecond": 4.0,
        "FlankedDamageBonus": 0.25,
        "FlankedMoraleLossPerSecond": 7.0,
        "SnapshotIntervalSteps": 3,
    }


def validate_against_meta(catalog: dict[str, Any]) -> None:
    if not META_DB.is_file():
        raise FileNotFoundError(f"缺少只读基底配置: {META_DB}")
    meta = json.loads(META_DB.read_text(encoding="utf-8-sig"))
    meta_heroes = {h["Id"] for h in meta["Heroes"]}
    assert len(meta_heroes) == 44, f"期望 44 名武将，实际 {len(meta_heroes)}"
    for m in catalog["Maps"]:
        for hid in m["RecommendedRoster"]:
            assert hid in meta_heroes, f"推荐阵容包含未知武将: {hid}"
        edges = {e["Id"]: e for e in m["Edges"]}
        assert edges["e_w_mid"]["TravelLength"] == edges["e_e_mid"]["TravelLength"]
        assert edges["e_wm_c"]["TravelLength"] == edges["e_em_c"]["TravelLength"]
        assert edges["e_w_n"]["TravelLength"] == edges["e_e_n"]["TravelLength"]
        assert edges["e_w_s"]["TravelLength"] == edges["e_e_s"]["TravelLength"]
        for a in m["AmbushSpots"]:
            assert a["EdgeId"] in edges
            assert 0.15 <= a["EdgeT"] <= 0.85, f"{m['Id']} {a['Id']} EdgeT 越界: {a['EdgeT']}"


def build_catalog() -> dict[str, Any]:
    maps = build_maps()
    hash_payload = [
        {
            "Id": m["Id"],
            "Nodes": m["Nodes"],
            "Edges": m["Edges"],
            "AmbushSpots": m["AmbushSpots"],
        }
        for m in maps
    ]
    map_hash_input = json.dumps(
        hash_payload, sort_keys=True, separators=(",", ":")
    ).encode("utf-8")
    map_hash = hashlib.sha256(map_hash_input).hexdigest()[:16]

    catalog = {
        "SchemaVersion": 2,
        "ProtocolVersion": PROTOCOL_VERSION,
        "MapHash": map_hash,
        "Maps": maps,
        "Stratagems": build_stratagems(),
        "AuxUnits": build_aux_units(),
        "Balance": build_balance(),
    }
    validate_against_meta(catalog)
    return catalog


def serialize(catalog: dict[str, Any]) -> bytes:
    return (json.dumps(catalog, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(
        description="生成或校验《军师请下令》沙盘会战 PvP 运行时配置与底图资源"
    )
    parser.add_argument(
        "--verify-only",
        action="store_true",
        help="仅逐字节校验现存 pvp-campaign-catalog.json 与底图尺寸，不写入文件",
    )
    args = parser.parse_args()

    map_pairs = [
        (SRC_BOWANG_PNG, OUT_BOWANG_MAP),
        (SRC_CHIBI_PNG, OUT_CHIBI_MAP),
        (SRC_DINGJUN_PNG, OUT_DINGJUN_MAP),
    ]
    for src_p, _ in map_pairs:
        if not src_p.is_file():
            print(f"缺失概念底图: {src_p}", file=sys.stderr)
            return 1

    catalog = build_catalog()
    expected_bytes = serialize(catalog)

    if args.verify_only:
        if not OUT_CATALOG.is_file():
            print(f"缺失配置文件: {OUT_CATALOG}", file=sys.stderr)
            return 1
        if OUT_CATALOG.read_bytes() != expected_bytes:
            print(
                "pvp-campaign-catalog.json 与生成结果存在字节差异，请重新运行 build_pvp_content.py",
                file=sys.stderr,
            )
            return 1
        for src_p, out_p in map_pairs:
            if not out_p.is_file():
                print(f"缺失运行时底图: {out_p}", file=sys.stderr)
                return 1
            with Image.open(out_p) as img:
                if img.size != EXPECTED_MAP_SIZE:
                    print(
                        f"底图尺寸错误 ({out_p.name}): 期望 {EXPECTED_MAP_SIZE}，实际 {img.size}",
                        file=sys.stderr,
                    )
                    return 1
            with Image.open(src_p) as src_img:
                if src_img.size == EXPECTED_MAP_SIZE and out_p.read_bytes() != src_p.read_bytes():
                    print(
                        f"{out_p.name} 与源概念底图内容不一致，请重新运行 build_pvp_content.py",
                        file=sys.stderr,
                    )
                    return 1
        print(
            "PvP 沙盘会战配置与地图验证通过：",
            catalog["ProtocolVersion"],
            f"Maps={len(catalog['Maps'])}",
            "MapHash=" + catalog["MapHash"],
        )
        return 0

    OUT_BOWANG_MAP.parent.mkdir(parents=True, exist_ok=True)
    for src_p, out_p in map_pairs:
        with Image.open(src_p) as src_img:
            if src_img.size == EXPECTED_MAP_SIZE:
                shutil.copy2(src_p, out_p)
            else:
                resized = src_img.resize(EXPECTED_MAP_SIZE, Image.Resampling.LANCZOS)
                resized.save(out_p, format="PNG")

    OUT_CATALOG.write_bytes(expected_bytes)
    print(
        "已生成 PvP 沙盘会战配置与地图：",
        OUT_CATALOG,
        f"Maps={len(catalog['Maps'])}",
        "MapHash=" + catalog["MapHash"],
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
