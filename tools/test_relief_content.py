import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RELIEF_DB = ROOT / "UnityGame/Assets/Resources/Game/database-relief.json"
TOPOLOGY_DB = ROOT / "UnityGame/Assets/Resources/Game/database-topology.json"
SKIN_DIR = ROOT / "UnityGame/Assets/Resources/Game/UiSkin"


class ReliefContentTest(unittest.TestCase):
    def test_database_and_huangjin_rules(self):
        self.assertTrue(RELIEF_DB.exists(), "缺少 database-relief.json")
        topo = json.loads(TOPOLOGY_DB.read_text(encoding="utf-8"))
        relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))

        # 1. 黄巾启用新规则与版本隔离
        hj = next(l for l in relief["Levels"] if l["Id"] == "huangjin")
        self.assertEqual(hj["CombatRuleVersion"], "relief-20261202-v1")
        self.assertTrue(hj["WavePacing"]["Enabled"])
        self.assertTrue(hj["Stratagem"]["Enabled"])
        self.assertEqual(hj["Stratagem"]["Id"], "rolling_stone")
        self.assertTrue(hj["FactionCombo"]["Enabled"])

        # 2. 敌兵分层血量：杂兵减半左右，盾兵降~35%，精锐/军医/Boss不变
        old_e = {e["Id"]: e for e in topo["Enemies"]}
        new_e = {e["Id"]: e for e in relief["Enemies"]}
        for eid in ("infantry", "archer", "cavalry"):
            self.assertLessEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"] * 0.6)
        self.assertLessEqual(new_e["shield"]["MaxHealth"], old_e["shield"]["MaxHealth"] * 0.7)
        for eid in ("elite", "healer"):
            self.assertEqual(new_e[eid]["MaxHealth"], old_e[eid]["MaxHealth"])

        # 3. 黄巾全关击退赏金总额误差 <= 5%
        old_hj = next(l for l in topo["Levels"] if l["Id"] == "huangjin")
        old_gold = sum(old_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in old_hj["Waves"] for g in w["Groups"])
        new_gold = sum(new_e[g["EnemyId"]]["GoldReward"] * g["Count"] for w in hj["Waves"] for g in w["Groups"])
        diff_ratio = abs(new_gold - old_gold) / old_gold
        self.assertLessEqual(diff_ratio, 0.05, f"黄巾赏金误差超标: old={old_gold}, new={new_gold}")

        # 4. 贴图产物存在
        self.assertTrue((SKIN_DIR / "stratagem_seal.png").exists())
        self.assertTrue((SKIN_DIR / "stratagem_rolling_stone.png").exists())


if __name__ == "__main__":
    unittest.main()
