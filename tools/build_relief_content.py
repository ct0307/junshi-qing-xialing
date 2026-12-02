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
    return [
        {
            "Name": "黄巾前哨",
            "StartDelay": 1.0,
            "Groups": (
                make_batch_groups("infantry", route_id, [7, 7, 7], 0.0, batch_gap=3.0, intra_interval=0.22, health_scale=1.0)
            ),
        },
        {
            "Name": "步弓试阵",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", route_id, [7, 7, 7], 0.0, batch_gap=3.0, intra_interval=0.22, health_scale=1.05)
                + make_batch_groups("archer", route_id, [5, 5], 3.2, batch_gap=3.3, intra_interval=0.22, health_scale=1.05)
            ),
        },
        {
            "Name": "持盾推进",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3, 3], 0.0, batch_gap=3.4, intra_interval=0.25, health_scale=1.08)
                + make_batch_groups("infantry", route_id, [7, 7, 7], 2.0, batch_gap=3.0, intra_interval=0.22, health_scale=1.1)
            ),
        },
        {
            "Name": "轻骑连突",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("cavalry", route_id, [6, 6, 6], 0.0, batch_gap=3.5, intra_interval=0.22, health_scale=1.12)
                + make_batch_groups("infantry", route_id, [6, 6, 6], 4.2, batch_gap=3.1, intra_interval=0.22, health_scale=1.12)
                + make_batch_groups("archer", route_id, [6, 6], 9.5, batch_gap=3.3, intra_interval=0.22, health_scale=1.12)
            ),
        },
        {
            "Name": "蚁聚合围",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=3.6, intra_interval=0.25, health_scale=1.18)
                + make_batch_groups("infantry", route_id, [7, 7, 7, 7], 2.5, batch_gap=2.9, intra_interval=0.20, health_scale=1.18)
                + make_batch_groups("archer", route_id, [6, 6], 7.5, batch_gap=3.3, intra_interval=0.22, health_scale=1.15)
            ),
        },
        {
            "Name": "黄巾人海",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", route_id, [8, 8, 8, 8, 8], 0.0, batch_gap=2.9, intra_interval=0.20, health_scale=1.2)
                + make_batch_groups("shield", route_id, [3, 3], 5.0, batch_gap=3.8, intra_interval=0.25, health_scale=1.2)
                + make_batch_groups("cavalry", route_id, [5, 5], 10.2, batch_gap=3.6, intra_interval=0.24, health_scale=1.2)
            ),
        },
        {
            "Name": "精锐压境",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("elite", route_id, [2, 2], 0.0, batch_gap=4.8, intra_interval=0.45, health_scale=1.25)
                + make_batch_groups("infantry", route_id, [9, 9, 9], 2.2, batch_gap=2.9, intra_interval=0.20, health_scale=1.22)
                + make_batch_groups("archer", route_id, [7, 7], 7.0, batch_gap=3.3, intra_interval=0.22, health_scale=1.2)
            ),
        },
        {
            "Name": "风起苍天",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=3.8, intra_interval=0.25, health_scale=1.25)
                + make_batch_groups("cavalry", route_id, [6, 6, 6], 2.8, batch_gap=3.5, intra_interval=0.22, health_scale=1.25)
                + make_batch_groups("infantry", route_id, [8, 8, 8], 8.2, batch_gap=2.9, intra_interval=0.20, health_scale=1.25)
                + make_batch_groups("archer", route_id, [6, 6], 12.8, batch_gap=3.4, intra_interval=0.22, health_scale=1.22)
            ),
        },
        {
            "Name": "苍天既立",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("infantry", route_id, [9, 9, 9, 9], 0.0, batch_gap=2.9, intra_interval=0.20, health_scale=1.28)
                + make_batch_groups("cavalry", route_id, [6, 6], 6.8, batch_gap=3.5, intra_interval=0.22, health_scale=1.28)
                + make_batch_groups("archer", route_id, [7, 7], 11.2, batch_gap=3.4, intra_interval=0.22, health_scale=1.25)
            ),
        },
        {
            "Name": "张角临关",
            "StartDelay": 2.5,
            "Groups": (
                make_batch_groups("shield", route_id, [3, 3], 0.0, batch_gap=3.6, intra_interval=0.25, health_scale=1.3)
                + make_batch_groups("infantry", route_id, [7, 7, 7, 7], 2.4, batch_gap=2.8, intra_interval=0.20, health_scale=1.3)
                + make_batch_groups("archer", route_id, [7, 7], 7.8, batch_gap=3.3, intra_interval=0.22, health_scale=1.25)
                + [{"EnemyId": "boss_zhang_jiao", "RouteId": route_id, "Count": 1, "Interval": 1.0, "Delay": 9.8, "HealthScale": 1.0, "SpeedScale": 1.0}]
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

    for lv in relief["Levels"]:
        if lv["Id"] != "huangjin":
            continue
        route_id = lv["Routes"][0]["Id"]
        lv["CombatRuleVersion"] = VERSION
        lv["InitialGold"] = 575
        lv["Waves"] = build_huangjin_waves(route_id)
        lv["WavePacing"] = {
            "Enabled": True,
            "EarlyCountdownThreshold": 3,
            "CountdownSeconds": 2.5,
        }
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
        lv["FactionCombo"] = {
            "Enabled": True,
            "ProximityDistance": 300.0,
            "TwoHeroCooldown": 8.0,
            "FourHeroCooldown": 5.0,
            "TwoHeroScale": 1.0,
            "FourHeroScale": 1.6,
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

    # 2. 滚石计策徽章（256x256）
    stone = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stone)
    sd.ellipse((24, 24, 232, 232), fill=(112, 98, 82, 255), outline=(64, 54, 44, 255), width=8)
    sd.polygon([(48, 118), (98, 52), (176, 62), (208, 128), (168, 198), (78, 188)], fill=(142, 126, 106, 255))
    sd.line([(72, 110), (144, 86), (174, 140)], fill=(74, 62, 50, 230), width=6)
    sd.arc((12, 12, 244, 244), start=200, end=330, fill=(212, 86, 56, 235), width=10)
    stone.save(SKIN_DIR / "stratagem_rolling_stone.png")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()
    data = build_database()
    if args.verify_only:
        existing = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
        assert existing == data, "database-relief.json 与生成源不一致"
        assert (SKIN_DIR / "stratagem_seal.png").exists()
        assert (SKIN_DIR / "stratagem_rolling_stone.png").exists()
        print("Verify passed.")
        return
    RELIEF_DB.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    generate_stratagem_assets()
    print("Generated:", RELIEF_DB)


if __name__ == "__main__":
    main()
