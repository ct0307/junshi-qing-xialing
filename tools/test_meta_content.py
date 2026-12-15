"""子项目 B1 外循环配置单元测试。"""
from __future__ import annotations

import json
import unittest
from pathlib import Path

import build_meta_content as builder

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"


class MetaContentTest(unittest.TestCase):
    def test_generated_matches_disk_and_validates(self) -> None:
        self.assertTrue(builder.META_DB.is_file(), "缺少 database-meta.json")
        db = json.loads(builder.META_DB.read_text("utf-8"))
        builder.validate_database(db)
        expected = builder.serialize(builder.build_database())
        self.assertEqual(builder.META_DB.read_text("utf-8"), expected)

    def test_roguelite_database_untouched(self) -> None:
        rog = json.loads((GAME_DIR / "database-roguelite.json").read_text("utf-8"))
        self.assertNotIn("Meta", rog)
        for lv in rog["Levels"]:
            self.assertEqual(lv["CombatRuleVersion"], "roguelite-a-20261214-v1")

    def test_doctrine_economy_and_caps(self) -> None:
        db = json.loads(builder.META_DB.read_text("utf-8"))
        meta = db["Meta"]
        total_doctrine_cost = sum(sum(d["LevelCosts"]) for d in meta["Doctrines"])
        total_ach_reward = sum(a["RewardMerit"] for a in meta["Achievements"])
        total_first_clear = sum(r["BaseVictoryMerit"] + r["FirstClearBonus"] for r in meta["LevelRewards"])
        # 5 关首通 + 20 项成就应足以解锁大部分军略，但仍有重玩成长空间
        self.assertGreater(total_ach_reward + total_first_clear, total_doctrine_cost * 0.45)
        self.assertLess(total_ach_reward, total_doctrine_cost)

        # 确认各项满级加成位于合理安全边界内
        by_key = {d["EffectKey"]: d["ValuePerLevel"] * d["MaxLevel"] for d in meta["Doctrines"]}
        self.assertAlmostEqual(by_key["global_damage"], 0.15, places=4)
        self.assertAlmostEqual(by_key["armor_pierce"], 0.16, places=4)
        self.assertAlmostEqual(by_key["global_range"], 0.12, places=4)
        self.assertAlmostEqual(by_key["initial_gold"], 125.0, places=4)
        self.assertAlmostEqual(by_key["upgrade_discount"], 0.12, places=4)
        self.assertAlmostEqual(by_key["castle_health"], 12.0, places=4)
        self.assertAlmostEqual(by_key["stratagem_charge"], 0.20, places=4)
        self.assertAlmostEqual(by_key["stratagem_radius"], 0.18, places=4)
        self.assertAlmostEqual(by_key["free_reroll"], 2.0, places=4)
        self.assertAlmostEqual(by_key["combo_cooldown"], 0.16, places=4)
        self.assertAlmostEqual(by_key["combo_damage"], 0.25, places=4)
        self.assertAlmostEqual(by_key["status_damage"], 0.16, places=4)


if __name__ == "__main__":
    unittest.main()
