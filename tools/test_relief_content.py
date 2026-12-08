import json
import math
import unittest
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
RELIEF_DB = ROOT / "UnityGame/Assets/Resources/Game/database-relief.json"
TOPOLOGY_DB = ROOT / "UnityGame/Assets/Resources/Game/database-topology.json"
SKIN_DIR = ROOT / "UnityGame/Assets/Resources/Game/UiSkin"
MAPS_DIR = ROOT / "UnityGame/Assets/Resources/Game/MapsRelief"


def _pt_seg_distance(px: float, py: float, ax: float, ay: float, bx: float, by: float) -> float:
    dx, dy = bx - ax, by - ay
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 == 0.0 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / l2))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))


class ReliefContentTest(unittest.TestCase):
    def test_database_and_all_five_levels_rules(self):
        self.assertTrue(RELIEF_DB.exists(), "缺少 database-relief.json")
        topo = json.loads(TOPOLOGY_DB.read_text(encoding="utf-8"))
        relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))

        expected_stratagems = {
            "huangjin": "rolling_stone",
            "hulao": "arrow_volley",
            "guandu": "wuchao_fire",
            "chibi": "east_wind",
            "finale": "eight_trigrams",
        }
        old_e = {e["Id"]: e for e in topo["Enemies"]}
        new_e = {e["Id"]: e for e in relief["Enemies"]}

        # 1. 五关全部启用解压规则、专属计策与版本隔离
        self.assertEqual(5, len(relief["Levels"]))
        for old_lv, lv in zip(topo["Levels"], relief["Levels"]):
            lid = lv["Id"]
            with self.subTest(level=lid):
                self.assertEqual(lv["CombatRuleVersion"], "relief-20261207-v1")
                self.assertTrue(lv["WavePacing"]["Enabled"])
                self.assertTrue(lv["Stratagem"]["Enabled"])
                self.assertEqual(lv["Stratagem"]["Id"], expected_stratagems[lid])
                self.assertTrue(lv["FactionCombo"]["Enabled"])
                if lid == "finale":
                    self.assertGreaterEqual(lv["Stratagem"]["FinalWaveChargeMultiplier"], 1.5)
                if lid == "guandu":
                    self.assertGreaterEqual(lv["Stratagem"]["DurationSeconds"], 4.0)
                if lid == "finale":
                    self.assertGreaterEqual(lv["Stratagem"]["AreaStunSeconds"], 2.0)

                # 长路径、精选阵台与筹备期免费全员上阵校验
                self.assertTrue(lv.get("FreePrepDeployment", False), f"{lid} 应启用 FreePrepDeployment")
                self.assertFalse(lv.get("Deployment", {}).get("Enabled", True), f"{lid} 应关闭旧网格 Deployment.Enabled")

                routes = lv["Routes"]
                for r in routes:
                    pts = r["Points"]
                    rlen = sum(math.hypot(pts[i + 1]["X"] - pts[i]["X"], pts[i + 1]["Y"] - pts[i]["Y"]) for i in range(len(pts) - 1))
                    self.assertGreaterEqual(rlen, 3350.0, f"{lid}/{r['Id']} 路径过短: {rlen:.1f}")

                slots = lv["Slots"]
                self.assertGreaterEqual(len(slots), 24, f"{lid} 阵台过少: {len(slots)}")
                self.assertLessEqual(len(slots), 32, f"{lid} 阵台过多: {len(slots)}")
                valid_tags = {"vantage", "lone", "flank"}
                for s in slots:
                    self.assertIn(s.get("TerrainTag"), valid_tags, f"{lid} 阵台 {s['Id']} TerrainTag 无效: {s.get('TerrainTag')}")

                min_road = min(
                    _pt_seg_distance(s["Position"]["X"], s["Position"]["Y"], p0["X"], p0["Y"], p1["X"], p1["Y"])
                    for s in slots
                    for r in routes
                    for p0, p1 in zip(r["Points"], r["Points"][1:])
                )
                self.assertGreaterEqual(min_road, 60.0, f"{lid} 存在阵台距道路过近: {min_road:.1f}")

                min_pair = min(
                    math.hypot(a["Position"]["X"] - b["Position"]["X"], a["Position"]["Y"] - b["Position"]["Y"])
                    for i, a in enumerate(slots)
                    for b in slots[i + 1 :]
                )
                self.assertGreaterEqual(min_pair, 100.0, f"{lid} 存在阵台间距过近: {min_pair:.1f}")

                lone_distances = [
                    min(math.hypot(s["Position"]["X"] - o["Position"]["X"], s["Position"]["Y"] - o["Position"]["Y"]) for o in slots if o["Id"] != s["Id"])
                    for s in slots
                    if s.get("TerrainTag") == "lone"
                ]
                isolated_lones = [d for d in lone_distances if d >= 220.0]
                self.assertGreaterEqual(len(isolated_lones), 2, f"{lid} 合格独守位 (<220 排他) 不足 2 个: {lone_distances}")

                vantages = [s for s in slots if s.get("TerrainTag") == "vantage"]
                max_cluster = max(
                    sum(1 for o in vantages if math.hypot(v["Position"]["X"] - o["Position"]["X"], v["Position"]["Y"] - o["Position"]["Y"]) <= 300.0)
                    for v in vantages
                )
                self.assertGreaterEqual(max_cluster, 4, f"{lid} 缺少 >=4 个高台合击聚团 (<=300): {max_cluster}")

                map_path = MAPS_DIR / f"{lid}.png"
                self.assertTrue(map_path.exists(), f"缺少解压版地图贴图: {map_path}")
                with Image.open(map_path) as im:
                    self.assertEqual((1920, 1080), im.size, f"{lid}.png 分辨率非 1920x1080: {im.size}")

                # 每关击退赏金总额误差 <= 5%
                old_gold = sum(old_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in old_lv["Waves"] for g in w["Groups"])
                new_gold = sum(new_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in lv["Waves"] for g in w["Groups"])
                diff_ratio = abs(new_gold - old_gold) / old_gold
                self.assertLessEqual(diff_ratio, 0.05, f"{lid} 赏金误差超标: old={old_gold}, new={new_gold}")

        # 2. 敌兵分层血量：杂兵减半左右，盾兵降~35%，精锐/军医/Boss不变
        for eid in ("infantry", "archer", "cavalry"):
            self.assertLessEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"] * 0.6)
        self.assertLessEqual(new_e["shield"]["MaxHealth"], old_e["shield"]["MaxHealth"] * 0.7)
        for eid in ("elite", "healer"):
            self.assertEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"])

        # 3. 全部 6 张计策与印章贴图产物存在
        for asset in (
            "stratagem_seal.png",
            "stratagem_rolling_stone.png",
            "stratagem_arrow_volley.png",
            "stratagem_wuchao_fire.png",
            "stratagem_east_wind.png",
            "stratagem_eight_trigrams.png",
        ):
            self.assertTrue((SKIN_DIR / asset).exists(), f"缺少贴图 {asset}")


if __name__ == "__main__":
    unittest.main()
