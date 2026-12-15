"""校验 database-roguelite.json（28 张波间军策卡、44 将基底零修改、规则版本隔离）。"""
from __future__ import annotations

import collections
import copy
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
EXPANSION_DB = GAME_DIR / "database-expansion.json"
ROGUELITE_DB = GAME_DIR / "database-roguelite.json"

EXPECTED_RULE_VERSION = "roguelite-a-20261214-v1"
EXPECTED_RARITIES = {"common": 13, "rare": 10, "epic": 5}
EXPECTED_ARCHETYPES = {"stratagem": 5, "faction": 7, "aoe": 7, "single": 5, "snowball": 4}
VALID_FACTIONS = {"", "shu", "wei", "wu", "qun"}
VALID_ROLES = {"", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位"}
EXPECTED_TRIGGER_WAVES = {
    "huangjin": [2, 5, 8],
    "hulao": [2, 5, 8],
    "guandu": [2, 5, 7],
    "chibi": [2, 4, 6],
    "finale": [2, 4, 6],
}


def main() -> None:
    assert ROGUELITE_DB.exists(), f"缺少 {ROGUELITE_DB}"
    expansion = json.loads(EXPANSION_DB.read_text(encoding="utf-8"))
    roguelite = json.loads(ROGUELITE_DB.read_text(encoding="utf-8"))

    # 1. 44 将、敌军与基础目录零改动
    assert roguelite["SchemaVersion"] == expansion["SchemaVersion"] == 1
    assert roguelite["Heroes"] == expansion["Heroes"], "44 将基底数据被意外改动"
    assert roguelite["Enemies"] == expansion["Enemies"], "敌军基底数据被意外改动"
    assert len(roguelite["Levels"]) == len(expansion["Levels"]) == 5

    # 2. 五关基础数值、路线、阵位、波次零改动，仅升级版本与追加 TacticDraft
    exp_levels = {lv["Id"]: lv for lv in expansion["Levels"]}
    for lv in roguelite["Levels"]:
        lid = lv["Id"]
        assert lid in exp_levels, f"未知关卡 {lid}"
        assert lv["CombatRuleVersion"] == EXPECTED_RULE_VERSION, f"{lid} 规则版本不符: {lv.get('CombatRuleVersion')}"
        td = lv.get("TacticDraft")
        assert isinstance(td, dict) and td.get("Enabled") is True, f"{lid} 未启用 TacticDraft"
        assert td.get("TriggerWaves") == EXPECTED_TRIGGER_WAVES[lid], f"{lid} TriggerWaves 不符: {td.get('TriggerWaves')}"
        assert td.get("FreeRerollsPerBattle") == 1, f"{lid} 免费重策次数应为 1"
        assert td.get("MaxRewardRerollsPerDraft") == 1, f"{lid} 单轮激励重策上限应为 1"
        assert td.get("MaxRewardTakeAllPerBattle") == 1, f"{lid} 单局全策尽收上限应为 1"

        # 剥离新增字段后与 expansion 逐字段一致
        stripped = copy.deepcopy(lv)
        stripped["CombatRuleVersion"] = exp_levels[lid]["CombatRuleVersion"]
        stripped.pop("TacticDraft", None)
        assert stripped == exp_levels[lid], f"关卡 {lid} 基础波次/阵位/数值被意外修改"

    # 3. 28 张军策卡结构、品质、流派与入池条件校验
    cards = roguelite.get("TacticCards")
    assert isinstance(cards, list) and len(cards) == 28, f"预期 28 张军策卡，实际 {0 if not isinstance(cards, list) else len(cards)}"
    ids = [c["Id"] for c in cards]
    assert len(set(ids)) == 28, "存在重复军策卡 Id"

    rarities = collections.Counter(c["Rarity"] for c in cards)
    assert dict(rarities) == EXPECTED_RARITIES, f"品质分布不符: {dict(rarities)}"

    archetypes = collections.Counter(c["Archetype"] for c in cards)
    assert dict(archetypes) == EXPECTED_ARCHETYPES, f"流派分布不符: {dict(archetypes)}"

    for c in cards:
        cid = c["Id"]
        assert c.get("Name") and str(c["Name"]).strip(), f"{cid} 缺少 Name"
        assert c.get("Summary") and str(c["Summary"]).strip(), f"{cid} 缺少 Summary"
        assert c.get("MaxStacks") in (1, 2), f"{cid} MaxStacks 非法: {c.get('MaxStacks')}"
        assert c.get("RequireFaction", "") in VALID_FACTIONS, f"{cid} RequireFaction 非法"
        assert c.get("TargetFaction", "") in VALID_FACTIONS, f"{cid} TargetFaction 非法"
        assert c.get("RequireRole", "") in VALID_ROLES, f"{cid} RequireRole 非法"
        assert c.get("TargetRole", "") in VALID_ROLES, f"{cid} TargetRole 非法"
        if c.get("RequireFaction"):
            assert c.get("RequireFactionMinCount", 0) >= 2, f"{cid} 阵营入池下限应 >= 2"
        if c.get("RequireRole"):
            assert c.get("RequireRoleMinCount", 0) >= 2, f"{cid} 定位入池下限应 >= 2"
        # 数值字段非负校验
        for k, v in c.items():
            if isinstance(v, (int, float)):
                assert v >= 0, f"{cid}.{k} 不能为负: {v}"

    print("OK: database-roguelite.json 28 张军策与 44 将隔离校验全部通过")


if __name__ == "__main__":
    main()
