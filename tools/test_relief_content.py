import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RELIEF_DB = ROOT / "UnityGame/Assets/Resources/Game/database-relief.json"
TOPOLOGY_DB = ROOT / "UnityGame/Assets/Resources/Game/database-topology.json"
SKIN_DIR = ROOT / "UnityGame/Assets/Resources/Game/UiSkin"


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
                self.assertEqual(lv["CombatRuleVersion"], "relief-20261202-v1")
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
