"""以 database-roguelite.json 为只读基底生成子项目 B1 主菜单外循环配置 database-meta.json。"""
from __future__ import annotations

import argparse
import copy
import json
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
ROGUELITE_DB = GAME_DIR / "database-roguelite.json"
META_DB = GAME_DIR / "database-meta.json"

RULE_VERSION = "meta-b1-20261215-v1"
RULE_VERSION_PURE = "meta-b1-20261215-pure-v1"


def build_level_rewards() -> list[dict[str, Any]]:
    return [
        {
            "LevelId": "huangjin",
            "BaseVictoryMerit": 60,
            "FirstClearBonus": 60,
            "PerfectClearBonus": 20,
            "AllBossBonus": 15,
            "DefeatMinMerit": 15,
            "DefeatWaveRatioScale": 0.40,
        },
        {
            "LevelId": "hulao",
            "BaseVictoryMerit": 80,
            "FirstClearBonus": 80,
            "PerfectClearBonus": 25,
            "AllBossBonus": 20,
            "DefeatMinMerit": 15,
            "DefeatWaveRatioScale": 0.40,
        },
        {
            "LevelId": "guandu",
            "BaseVictoryMerit": 100,
            "FirstClearBonus": 100,
            "PerfectClearBonus": 30,
            "AllBossBonus": 20,
            "DefeatMinMerit": 15,
            "DefeatWaveRatioScale": 0.40,
        },
        {
            "LevelId": "chibi",
            "BaseVictoryMerit": 120,
            "FirstClearBonus": 120,
            "PerfectClearBonus": 35,
            "AllBossBonus": 25,
            "DefeatMinMerit": 15,
            "DefeatWaveRatioScale": 0.40,
        },
        {
            "LevelId": "finale",
            "BaseVictoryMerit": 150,
            "FirstClearBonus": 150,
            "PerfectClearBonus": 45,
            "AllBossBonus": 30,
            "DefeatMinMerit": 15,
            "DefeatWaveRatioScale": 0.40,
        },
    ]


def make_doctrine(
    doctrine_id: str,
    branch: str,
    branch_name: str,
    name: str,
    summary: str,
    effect_key: str,
    value_per_level: float,
    costs: list[int],
    is_percent: bool = True,
) -> dict[str, Any]:
    return {
        "Id": doctrine_id,
        "Branch": branch,
        "BranchName": branch_name,
        "Name": name,
        "Summary": summary,
        "EffectKey": effect_key,
        "ValuePerLevel": value_per_level,
        "MaxLevel": len(costs),
        "LevelCosts": list(costs),
        "IsPercent": is_percent,
    }


def build_doctrines() -> list[dict[str, Any]]:
    return [
        # === 兵法（offense）===
        make_doctrine(
            "doc_off_damage", "offense", "兵法", "锋刃淬火",
            "全军普攻与技能伤害每级 +3%", "global_damage", 0.03,
            [30, 50, 80, 120, 170], True,
        ),
        make_doctrine(
            "doc_off_pierce", "offense", "兵法", "破甲锥锋",
            "全军无视敌军护甲每级 +4%", "armor_pierce", 0.04,
            [40, 70, 110, 160], True,
        ),
        make_doctrine(
            "doc_off_range", "offense", "兵法", "登高望远",
            "全军射程每级 +4%", "global_range", 0.04,
            [50, 90, 140], True,
        ),
        # === 军政（economy）===
        make_doctrine(
            "doc_eco_gold", "economy", "军政", "粮草先行",
            "每局初始军饷每级 +25", "initial_gold", 25.0,
            [30, 50, 80, 120, 170], False,
        ),
        make_doctrine(
            "doc_eco_discount", "economy", "军政", "精兵简政",
            "武将升阶消耗每级 -3%", "upgrade_discount", 0.03,
            [45, 75, 115, 165], True,
        ),
        make_doctrine(
            "doc_eco_castle", "economy", "军政", "固若金汤",
            "每局城防上限与初始城防每级 +3", "castle_health", 3.0,
            [35, 60, 95, 140], False,
        ),
        # === 策令（stratagem）===
        make_doctrine(
            "doc_str_charge", "stratagem", "策令", "令行禁止",
            "军师下令充能速度每级 +5%", "stratagem_charge", 0.05,
            [40, 70, 110, 160], True,
        ),
        make_doctrine(
            "doc_str_radius", "stratagem", "策令", "雷霆万钧",
            "军师下令作用范围与宽度每级 +6%", "stratagem_radius", 0.06,
            [50, 90, 140], True,
        ),
        make_doctrine(
            "doc_str_reroll", "stratagem", "策令", "谋定后动",
            "每局波间军策免费重策次数每级 +1", "free_reroll", 1.0,
            [80, 160], False,
        ),
        # === 合击（synergy）===
        make_doctrine(
            "doc_syn_combo_cd", "synergy", "合击", "同舟共济",
            "阵营合击冷却时间每级 -4%", "combo_cooldown", 0.04,
            [40, 70, 110, 160], True,
        ),
        make_doctrine(
            "doc_syn_combo_dmg", "synergy", "合击", "奇正相生",
            "全阵营合击伤害每级 +5%", "combo_damage", 0.05,
            [35, 60, 95, 140, 190], True,
        ),
        make_doctrine(
            "doc_syn_status", "synergy", "合击", "乘胜追击",
            "对燃烧/毒瘴/减速/易伤目标伤害每级 +4%", "status_damage", 0.04,
            [40, 70, 110, 160], True,
        ),
    ]


def make_achievement(
    ach_id: str,
    category: str,
    category_name: str,
    name: str,
    description: str,
    metric: str,
    param: str,
    target: int,
    reward_merit: int,
) -> dict[str, Any]:
    return {
        "Id": ach_id,
        "Category": category,
        "CategoryName": category_name,
        "Name": name,
        "Description": description,
        "Metric": metric,
        "Param": param,
        "Target": target,
        "RewardMerit": reward_merit,
    }


def build_achievements() -> list[dict[str, Any]]:
    return [
        # === 战役征程 (9) ===
        make_achievement("ach_first_battle", "campaign", "战役", "初登沙盘", "完成任意 1 场沙盘推演", "total_battles", "", 1, 40),
        make_achievement("ach_clear_huangjin", "campaign", "战役", "平定黄巾", "通关「黄巾演武」", "level_clear", "huangjin", 1, 50),
        make_achievement("ach_clear_hulao", "campaign", "战役", "虎牢扬威", "通关「虎牢合战」", "level_clear", "hulao", 1, 60),
        make_achievement("ach_clear_guandu", "campaign", "战役", "官渡破袁", "通关「官渡沙盘」", "level_clear", "guandu", 1, 70),
        make_achievement("ach_clear_chibi", "campaign", "战役", "赤壁借风", "通关「赤壁两岸」", "level_clear", "chibi", 1, 80),
        make_achievement("ach_clear_finale", "campaign", "战役", "天下归心", "通关「群雄终局」", "level_clear", "finale", 1, 120),
        make_achievement("ach_clear_all_5", "campaign", "战役", "五关全捷", "累计通关全部 5 处关山", "cleared_levels_count", "", 5, 150),
        make_achievement("ach_perfect_1", "campaign", "战役", "滴水不漏", "任意 1 关零漏兵满城防通关", "perfect_levels_count", "", 1, 80),
        make_achievement("ach_perfect_3", "campaign", "战役", "金汤铁壁", "累计 3 关零漏兵满城防通关", "perfect_levels_count", "", 3, 140),
        # === 阵营兵道 (4) ===
        make_achievement("ach_faction_shu", "faction", "阵营", "蜀汉兴师", "以至少 4 名蜀将出阵获胜 1 次", "faction_win", "shu", 1, 70),
        make_achievement("ach_faction_wei", "faction", "阵营", "魏武虎贲", "以至少 4 名魏将出阵获胜 1 次", "faction_win", "wei", 1, 70),
        make_achievement("ach_faction_wu", "faction", "阵营", "江东水师", "以至少 4 名吴将出阵获胜 1 次", "faction_win", "wu", 1, 70),
        make_achievement("ach_faction_qun", "faction", "阵营", "群雄逐鹿", "以至少 4 名群将出阵获胜 1 次", "faction_win", "qun", 1, 70),
        # === 战场锋芒 (4) ===
        make_achievement("ach_kills_500", "combat", "战场", "斩将搴旗", "累计击退 500 名敌军", "total_kills", "", 500, 60),
        make_achievement("ach_kills_2000", "combat", "战场", "万人敌", "累计击退 2000 名敌军", "total_kills", "", 2000, 100),
        make_achievement("ach_burst_30", "combat", "战场", "势如破竹", "单局达成 30 连破高潮", "highest_burst", "", 30, 80),
        make_achievement("ach_tactics_9", "combat", "战场", "运筹帷幄", "累计局内选用 9 次波间军策", "total_tactics", "", 9, 60),
        # === 名将养成 (3) ===
        make_achievement("ach_heroes_12", "roster", "养成", "广纳贤才", "累计出阵过 12 名不同名将", "unique_heroes_deployed", "", 12, 80),
        make_achievement("ach_tier3_10", "roster", "养成", "登峰造极", "累计将武将升至三阶 10 次", "total_tier3", "", 10, 80),
        make_achievement("ach_doctrine_10", "roster", "养成", "兵书大成", "局外军略总等级达到 10 级", "doctrine_total_level", "", 10, 120),
    ]


def build_database() -> dict[str, Any]:
    if not ROGUELITE_DB.is_file():
        raise FileNotFoundError(f"缺少基底配置: {ROGUELITE_DB}")
    base = json.loads(ROGUELITE_DB.read_text("utf-8"))
    db = copy.deepcopy(base)
    for level in db.get("Levels", []):
        level["CombatRuleVersion"] = RULE_VERSION
    db["Meta"] = {
        "Enabled": True,
        "RuleVersion": RULE_VERSION,
        "RuleVersionPure": RULE_VERSION_PURE,
        "LevelRewards": build_level_rewards(),
        "Doctrines": build_doctrines(),
        "Achievements": build_achievements(),
    }
    return db


def serialize(db: dict[str, Any]) -> str:
    return json.dumps(db, ensure_ascii=False, indent=2) + "\n"


def validate_database(db: dict[str, Any]) -> None:
    heroes = db.get("Heroes", [])
    levels = db.get("Levels", [])
    cards = db.get("TacticCards", [])
    assert len(heroes) == 44, f"预期 44 名武将，实际 {len(heroes)}"
    assert len(levels) == 5, f"预期 5 关，实际 {len(levels)}"
    assert len(cards) == 28, f"预期 28 张军策卡，实际 {len(cards)}"

    meta = db.get("Meta")
    assert isinstance(meta, dict) and meta.get("Enabled") is True, "缺少 Meta 启用配置"
    assert meta.get("RuleVersion") == RULE_VERSION
    assert meta.get("RuleVersionPure") == RULE_VERSION_PURE

    level_ids = {lv["Id"] for lv in levels}
    for lv in levels:
        assert lv.get("CombatRuleVersion") == RULE_VERSION, f"关卡 {lv['Id']} 规则版本未切换"

    rewards = meta.get("LevelRewards", [])
    assert len(rewards) == 5
    assert {r["LevelId"] for r in rewards} == level_ids
    for r in rewards:
        assert r["BaseVictoryMerit"] > 0 and r["FirstClearBonus"] > 0 and r["DefeatMinMerit"] > 0

    doctrines = meta.get("Doctrines", [])
    assert len(doctrines) == 12, f"预期 12 个军略节点，实际 {len(doctrines)}"
    branches: dict[str, int] = {}
    doc_ids: set[str] = set()
    valid_effects = {
        "global_damage", "armor_pierce", "global_range",
        "initial_gold", "upgrade_discount", "castle_health",
        "stratagem_charge", "stratagem_radius", "free_reroll",
        "combo_cooldown", "combo_damage", "status_damage",
    }
    for d in doctrines:
        assert d["Id"] not in doc_ids, f"重复军略 ID: {d['Id']}"
        doc_ids.add(d["Id"])
        assert d["EffectKey"] in valid_effects, f"未知军略效果键: {d['EffectKey']}"
        assert d["MaxLevel"] == len(d["LevelCosts"]) and d["MaxLevel"] >= 2
        assert all(c > 0 for c in d["LevelCosts"])
        assert d["ValuePerLevel"] > 0
        branches[d["Branch"]] = branches.get(d["Branch"], 0) + 1
    assert branches == {"offense": 3, "economy": 3, "stratagem": 3, "synergy": 3}, f"分支数量异常: {branches}"

    achievements = meta.get("Achievements", [])
    assert len(achievements) == 20, f"预期 20 项成就，实际 {len(achievements)}"
    ach_ids: set[str] = set()
    valid_metrics = {
        "total_battles", "level_clear", "cleared_levels_count", "perfect_levels_count",
        "faction_win", "total_kills", "highest_burst", "total_tactics",
        "unique_heroes_deployed", "total_tier3", "doctrine_total_level",
    }
    for a in achievements:
        assert a["Id"] not in ach_ids, f"重复成就 ID: {a['Id']}"
        ach_ids.add(a["Id"])
        assert a["Metric"] in valid_metrics, f"未知成就指标: {a['Metric']}"
        assert a["Target"] > 0 and a["RewardMerit"] > 0
        if a["Metric"] == "level_clear":
            assert a["Param"] in level_ids
        if a["Metric"] == "faction_win":
            assert a["Param"] in {"shu", "wei", "wu", "qun"}


def main() -> int:
    parser = argparse.ArgumentParser(description="生成或校验 database-meta.json")
    parser.add_argument("--verify-only", action="store_true", help="仅校验现存文件是否与生成结果完全一致")
    args = parser.parse_args()

    db = build_database()
    validate_database(db)
    expected = serialize(db)

    if args.verify_only:
        if not META_DB.is_file():
            print(f"缺失文件: {META_DB}", file=sys.stderr)
            return 1
        actual = META_DB.read_text("utf-8")
        if actual != expected:
            print("database-meta.json 与生成脚本输出不一致，请重新运行 build_meta_content.py", file=sys.stderr)
            return 1
        print("database-meta.json verify OK (44 heroes, 5 levels, 28 tactics, 12 doctrines, 20 achievements)")
        return 0

    META_DB.write_text(expected, encoding="utf-8", newline="\n")
    print(f"Wrote {META_DB} (44 heroes, 5 levels, 28 tactics, 12 doctrines, 20 achievements)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
