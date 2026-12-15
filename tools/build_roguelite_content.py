"""以 database-expansion.json 为只读基底生成子项目 A 轻肉鸽配置 database-roguelite.json。"""
from __future__ import annotations

import argparse
import copy
import json
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
EXPANSION_DB = GAME_DIR / "database-expansion.json"
ROGUELITE_DB = GAME_DIR / "database-roguelite.json"

RULE_VERSION = "roguelite-a-20261214-v1"

TRIGGER_WAVES_BY_LEVEL = {
    "huangjin": [2, 5, 8],
    "hulao": [2, 5, 8],
    "guandu": [2, 5, 7],
    "chibi": [2, 4, 6],
    "finale": [2, 4, 6],
}


def make_card(
    card_id: str,
    name: str,
    rarity: str,
    archetype: str,
    summary: str,
    max_stacks: int = 1,
    **overrides: Any,
) -> dict[str, Any]:
    card: dict[str, Any] = {
        "Id": card_id,
        "Name": name,
        "Rarity": rarity,
        "Archetype": archetype,
        "Summary": summary,
        "MaxStacks": max_stacks,
        "RequireFaction": "",
        "RequireFactionMinCount": 0,
        "RequireRole": "",
        "RequireRoleMinCount": 0,
        "TargetFaction": "",
        "TargetRole": "",
        "DamageAdd": 0.0,
        "AttackSpeedAdd": 0.0,
        "RangeAdd": 0.0,
        "ArmorPierceAdd": 0.0,
        "UpgradeCostDiscount": 0.0,
        "StratagemChargeAdd": 0.0,
        "StratagemRadiusAdd": 0.0,
        "StratagemBossStunAdd": 0.0,
        "FactionComboCooldownReduce": 0.0,
        "FactionComboDistanceAdd": 0.0,
        "FactionComboDamageAdd": 0.0,
        "FactionComboRadiusAdd": 0.0,
        "BurnDurationAdd": 0.0,
        "StatusTargetDamageAdd": 0.0,
        "LowHpThreshold": 0.0,
        "LowHpDamageAdd": 0.0,
        "BossDamageAdd": 0.0,
        "ShieldEliteDamageAdd": 0.0,
        "Tier3DamageAdd": 0.0,
        "Tier3AttackSpeedAdd": 0.0,
        "PerTier3HeroDamageAdd": 0.0,
        "PerTier3HeroDamageCap": 0.0,
        "InstantGold": 0,
        "InstantCastleHeal": 0,
        "InstantFreeUpgradeCount": 0,
        "FallbackGold": 0,
        "FallbackDamageAdd": 0.0,
        "CleanWaveCastleHeal": 0,
        "HookId": "",
    }
    for k, v in overrides.items():
        if k not in card:
            raise KeyError(f"未知军策字段: {k}")
        card[k] = v
    return card


def build_tactic_cards() -> list[dict[str, Any]]:
    return [
        # === 一、军令永动 (5) ===
        make_card(
            "tactic_rapid_edict", "急令催征", "common", "stratagem",
            "军令充能速度 +30%", max_stacks=2,
            StratagemChargeAdd=0.30,
        ),
        make_card(
            "tactic_thunder_edict", "雷厉风行", "common", "stratagem",
            "军师下令范围 +25%，Boss 定身 +0.6 秒", max_stacks=2,
            StratagemRadiusAdd=0.25, StratagemBossStunAdd=0.60,
        ),
        make_card(
            "tactic_mountain_command", "令出如山", "rare", "stratagem",
            "释放军师下令后，全军 6 秒内攻速 +30%", max_stacks=1,
            HookId="stratagem_haste_6s",
        ),
        make_card(
            "tactic_swift_burst", "兵贵神速", "rare", "stratagem",
            "达成 15/30/50 连破高潮时，各额外充能 12 点军令", max_stacks=1,
            HookId="burst_bonus_charge",
        ),
        make_card(
            "tactic_heaven_mandate", "天命军令", "epic", "stratagem",
            "下令后返还 35% 军令，并对精锐/Boss 追加 12% 当前生命破甲伤", max_stacks=1,
            HookId="stratagem_refund_35",
        ),

        # === 二、阵营合击 (7) ===
        make_card(
            "tactic_shu_unity", "蜀汉齐心", "common", "faction",
            "蜀将伤害 +20%，桃园合击伤害 +35%", max_stacks=2,
            RequireFaction="shu", RequireFactionMinCount=2,
            TargetFaction="shu", DamageAdd=0.20, FactionComboDamageAdd=0.35,
        ),
        make_card(
            "tactic_wei_tiger", "魏武虎贲", "common", "faction",
            "魏将攻速 +18%，虎豹骑合击加宽 30%", max_stacks=2,
            RequireFaction="wei", RequireFactionMinCount=2,
            TargetFaction="wei", AttackSpeedAdd=0.18, FactionComboRadiusAdd=0.30,
        ),
        make_card(
            "tactic_wu_inferno", "江东烈焰", "common", "faction",
            "吴将伤害 +18%，灼烧与余烬时长 +35%", max_stacks=2,
            RequireFaction="wu", RequireFactionMinCount=2,
            TargetFaction="wu", DamageAdd=0.18, BurnDurationAdd=0.35,
        ),
        make_card(
            "tactic_qun_warlord", "群雄割据", "common", "faction",
            "群将射程 +15%，乱世惊雷合击伤害 +40%", max_stacks=2,
            RequireFaction="qun", RequireFactionMinCount=2,
            TargetFaction="qun", RangeAdd=0.15, FactionComboDamageAdd=0.40,
        ),
        make_card(
            "tactic_chain_formation", "阵势连环", "rare", "faction",
            "全阵营合击冷却缩减 25%", max_stacks=1,
            FactionComboCooldownReduce=0.25,
        ),
        make_card(
            "tactic_sworn_distance", "义气相投", "rare", "faction",
            "阵营合击连携判定距离 +25%", max_stacks=1,
            FactionComboDistanceAdd=0.25,
        ),
        make_card(
            "tactic_all_hearts", "天下归心", "epic", "faction",
            "每次阵营合击触发后，全队刷新普攻并充能 10 点军令", max_stacks=1,
            HookId="combo_reset_charge",
        ),

        # === 三、割草清屏 (7) ===
        make_card(
            "tactic_aoe_mastery", "破阵强攻", "common", "aoe",
            "「群体清场」定位武将伤害 +22%", max_stacks=2,
            RequireRole="群体清场", RequireRoleMinCount=2,
            TargetRole="群体清场", DamageAdd=0.22,
        ),
        make_card(
            "tactic_gale_tempo", "疾风骤雨", "common", "aoe",
            "全军攻速 +15%", max_stacks=2,
            AttackSpeedAdd=0.15,
        ),
        make_card(
            "tactic_far_sight", "千里追魂", "common", "aoe",
            "全军射程 +14%", max_stacks=2,
            RangeAdd=0.14,
        ),
        make_card(
            "tactic_wind_fire", "借风助火", "rare", "aoe",
            "对燃烧/中毒/减速/易伤/必报敌军伤害 +22%", max_stacks=1,
            StatusTargetDamageAdd=0.22,
        ),
        make_card(
            "tactic_execute_weak", "穷寇必追", "rare", "aoe",
            "对生命低于 40% 的敌军伤害 +35%", max_stacks=1,
            LowHpThreshold=0.40, LowHpDamageAdd=0.35,
        ),
        make_card(
            "tactic_death_shatter", "死战余威", "rare", "aoe",
            "击退盾兵/重甲精锐时爆裂溅射周围敌军（22% 最大生命）", max_stacks=1,
            HookId="elite_death_splash",
        ),
        make_card(
            "tactic_flame_chain", "烈焰连营", "epic", "aoe",
            "击退普通敌军 25% 概率引爆烈焰冲击波，灼烧周围敌军并续连破", max_stacks=1,
            HookId="fodder_fire_nova",
        ),

        # === 四、单点斩将 (5) ===
        make_card(
            "tactic_slayer_banner", "斩将夺旗", "common", "single",
            "「定点破阵」定位武将伤害 +25%", max_stacks=2,
            RequireRole="定点破阵", RequireRoleMinCount=2,
            TargetRole="定点破阵", DamageAdd=0.25,
        ),
        make_card(
            "tactic_pierce_arrow", "破甲重矢", "common", "single",
            "全军无视 40% 护甲，对盾兵/精锐伤害 +20%", max_stacks=2,
            ArmorPierceAdd=0.40, ShieldEliteDamageAdd=0.20,
        ),
        make_card(
            "tactic_capture_king", "擒贼擒王", "rare", "single",
            "对 Boss 伤害 +30%，Boss 每掉 10% 血奖 15 军饷", max_stacks=1,
            BossDamageAdd=0.30, HookId="boss_step_gold",
        ),
        make_card(
            "tactic_lone_apex", "孤胆破阵", "rare", "single",
            "三阶满级武将伤害 +28%、攻速 +15%", max_stacks=1,
            Tier3DamageAdd=0.28, Tier3AttackSpeedAdd=0.15,
        ),
        make_card(
            "tactic_peerless_blade", "无双破军", "epic", "single",
            "武将释放主动技能时，追加一道 45% 技能威力的破甲剑气", max_stacks=1,
            HookId="skill_bonus_pierce",
        ),

        # === 五、滚雪球/铁壁 (4) ===
        make_card(
            "tactic_economy_plan", "开源节流", "common", "snowball",
            "立刻得 80 军饷，此后全军升阶消耗 -15%", max_stacks=2,
            InstantGold=80, UpgradeCostDiscount=0.15,
        ),
        make_card(
            "tactic_iron_fortress", "固若金汤", "common", "snowball",
            "立刻回 5 城防；波末零漏兵额外回 1 城防", max_stacks=2,
            InstantCastleHeal=5, CleanWaveCastleHeal=1,
        ),
        make_card(
            "tactic_field_marshal", "临阵督战", "rare", "snowball",
            "每有 1 名三阶满级武将，全军伤害 +4%（最高 +40%）", max_stacks=1,
            PerTier3HeroDamageAdd=0.04, PerTier3HeroDamageCap=0.40,
        ),
        make_card(
            "tactic_peerless_talent", "国士无双", "epic", "snowball",
            "随机令 2 名未满阶武将免费升 1 阶（已全满则转 260 军饷 + 全军伤 +18%）", max_stacks=1,
            InstantFreeUpgradeCount=2, FallbackGold=260, FallbackDamageAdd=0.18,
        ),
    ]


def build_database() -> dict[str, Any]:
    if not EXPANSION_DB.exists():
        raise FileNotFoundError(f"缺少基底配置: {EXPANSION_DB}")
    base = json.loads(EXPANSION_DB.read_text(encoding="utf-8"))
    out = copy.deepcopy(base)
    out["TacticCards"] = build_tactic_cards()
    for lv in out["Levels"]:
        lid = lv["Id"]
        if lid not in TRIGGER_WAVES_BY_LEVEL:
            raise KeyError(f"未配置关卡军策触发波次: {lid}")
        lv["CombatRuleVersion"] = RULE_VERSION
        lv["TacticDraft"] = {
            "Enabled": True,
            "TriggerWaves": list(TRIGGER_WAVES_BY_LEVEL[lid]),
            "FreeRerollsPerBattle": 1,
            "MaxRewardRerollsPerDraft": 1,
            "MaxRewardTakeAllPerBattle": 1,
        }
    return out


def main() -> int:
    parser = argparse.ArgumentParser(description="生成或校验子项目 A database-roguelite.json")
    parser.add_argument("--verify-only", action="store_true", help="仅校验磁盘文件与生成器一致，不写盘")
    args = parser.parse_args()

    payload = build_database()
    rendered = json.dumps(payload, ensure_ascii=False, indent=2) + "\n"

    if args.verify_only:
        if not ROGUELITE_DB.exists():
            print(f"FAIL: 缺少 {ROGUELITE_DB}", file=sys.stderr)
            return 1
        actual = ROGUELITE_DB.read_text(encoding="utf-8")
        if actual != rendered:
            print("FAIL: database-roguelite.json 与生成器输出不一致", file=sys.stderr)
            return 1
        print(f"OK: {ROGUELITE_DB.name} 验证一致（{len(payload['Heroes'])} 将，{len(payload['TacticCards'])} 张军策）")
        return 0

    ROGUELITE_DB.write_text(rendered, encoding="utf-8", newline="\n")
    print(f"GENERATED: {ROGUELITE_DB}（{len(payload['Heroes'])} 将，{len(payload['TacticCards'])} 张军策）")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
