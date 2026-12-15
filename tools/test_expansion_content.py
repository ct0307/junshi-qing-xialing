"""校验 database-expansion.json（44 名武将、四阵营各 11 人、零破坏旧配置）。"""
from __future__ import annotations

import collections
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
RELIEF_DB = GAME_DIR / "database-relief.json"
EXPANSION_DB = GAME_DIR / "database-expansion.json"

EXPECTED_NEW_IDS = {
    "liu_bei", "wei_yan", "fa_zheng",
    "dian_wei", "xu_huang", "yu_jin", "zhang_he", "xiahou_dun",
    "sun_quan", "sun_ce", "gan_ning", "zhou_tai", "lu_kang",
    "gao_shun", "chen_gong", "jia_xu", "ju_yi", "yan_liang", "gongsun_zan",
}


def main() -> None:
    assert EXPANSION_DB.exists(), f"缺少 {EXPANSION_DB}"
    relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
    exp = json.loads(EXPANSION_DB.read_text(encoding="utf-8"))

    assert len(exp["Heroes"]) == 44, f"预期 44 名武将，实际 {len(exp['Heroes'])}"
    relief_map = {h["Id"]: h for h in relief["Heroes"]}
    exp_map = {h["Id"]: h for h in exp["Heroes"]}
    assert len(exp_map) == 44, "存在重复武将 Id"

    for hid, old_hero in relief_map.items():
        assert exp_map.get(hid) == old_hero, f"旧武将 {hid} 字段被意外改动"

    new_ids = set(exp_map) - set(relief_map)
    assert new_ids == EXPECTED_NEW_IDS, f"新增武将集合不符: {new_ids ^ EXPECTED_NEW_IDS}"

    factions = collections.Counter(h["Faction"] for h in exp["Heroes"])
    assert dict(factions) == {"shu": 11, "wei": 11, "wu": 11, "qun": 11}, f"阵营失衡: {dict(factions)}"

    roles = collections.Counter(h["Role"] for h in exp["Heroes"])
    for role in ("定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位"):
        assert roles[role] >= 8, f"定位 {role} 数量不足: {roles[role]}"

    for hid in EXPECTED_NEW_IDS:
        h = exp_map[hid]
        for field in (
            "Name", "Title", "Description", "SelectionFeature",
            "SelectionStrength", "SelectionLimitation", "SelectionUseCase",
            "Skill", "SpriteId", "Accent",
        ):
            assert h.get(field) and str(h[field]).strip(), f"{hid} 缺少 {field}"
        assert h["SpriteId"] == f"Game/Characters/{hid}", f"{hid} SpriteId 命名不规范"
        for num in (
            "Cost", "Range", "Damage", "AttackInterval",
            "BasicAttackInterval", "BasicDamageScale",
            "SkillCooldown", "SkillDamageScale",
        ):
            assert h[num] > 0, f"{hid}.{num} 必须大于 0"

    for lv in exp["Levels"]:
        assert lv["CombatRuleVersion"] == "expansion-44-20261214-v1", f"关卡 {lv['Id']} 规则版本未隔离"

    print("OK: database-expansion.json 44 将结构与隔离校验全部通过")


if __name__ == "__main__":
    main()
