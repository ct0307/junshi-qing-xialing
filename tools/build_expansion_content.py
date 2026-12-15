"""以 database-relief.json 为只读基底生成 44 名武将正式配置 database-expansion.json；绝不修改历史配置。"""
from __future__ import annotations

import argparse
import collections
import copy
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GAME_DIR = ROOT / "UnityGame/Assets/Resources/Game"
RELIEF_DB = GAME_DIR / "database-relief.json"
EXPANSION_DB = GAME_DIR / "database-expansion.json"
RULE_VERSION = "expansion-44-20261214-v1"


def make_hero(
    hero_id: str,
    name: str,
    faction: str,
    title: str,
    role: str,
    skill: str,
    accent: str,
    cost: int,
    rng: float,
    damage: float,
    basic_interval: float,
    basic_scale: float,
    skill_cooldown: float,
    skill_scale: float,
    description: str,
    feature: str,
    strength: str,
    limitation: str,
    use_case: str,
) -> dict:
    return {
        "Id": hero_id,
        "Name": name,
        "Faction": faction,
        "Title": title,
        "Role": role,
        "Description": description,
        "SelectionFeature": feature,
        "SelectionStrength": strength,
        "SelectionLimitation": limitation,
        "SelectionUseCase": use_case,
        "Skill": skill,
        "SpriteId": f"Game/Characters/{hero_id}",
        "Accent": accent,
        "Cost": cost,
        "Range": rng,
        "Damage": damage,
        "AttackInterval": round(basic_interval * 2.0, 2),
        "BasicAttackInterval": basic_interval,
        "BasicDamageScale": basic_scale,
        "SkillCooldown": skill_cooldown,
        "SkillDamageScale": skill_scale,
    }


NEW_HEROES = [
    # === 蜀 (+3 → 11) ===
    make_hero(
        "liu_bei", "刘备", "shu", "昭烈仁君", "协同谋略", "benevolence", "#5E9A74",
        125, 245, 15, 0.70, 0.34, 4.2, 2.20,
        "仁德号令鼓舞友军并波末稳固城防，三阶缩减受鼓舞友军技能冷却。",
        "仁德号令增伤友军，波末修复城防（全局上限6点）。",
        "兼顾全队增伤、城防容错与三阶减冷却，纯蜀体系核心支点。",
        "单体直伤偏低，需要依托周边主力输出才能放大收益。",
        "高倍容错守关、纯蜀桃园阵核心枢纽与多核协同阵型。",
    ),
    make_hero(
        "wei_yan", "魏延", "shu", "镇汉狂骨", "群体清场", "frenzy", "#B35847",
        130, 205, 27, 0.56, 0.40, 3.4, 1.45,
        "重刀狂骨横扫，击退叠层越战越猛，三阶满层触发整圈震荡回斩。",
        "扇面重刀清场，每次击退叠加狂骨增伤，二阶附带攻速成长。",
        "在持续敌潮中滚雪球能力极强，满层清屏手感解压。",
        "脱战后会缓慢衰减狂骨层数，空窗过长时需重新暖机。",
        "黄巾人海、赤壁连营及多路汇合弯心主清场位。",
    ),
    make_hero(
        "fa_zheng", "法正", "shu", "蜀汉奇谋", "协同谋略", "vendetta", "#94637C",
        115, 255, 17, 0.68, 0.32, 3.5, 1.90,
        "锁定高威胁强敌施加必报印，友军集火附带额外真伤，三阶击退转移印记。",
        "优先锁定 Boss、精锐或逼近营寨者挂必报印，全队攻击触发真伤。",
        "克制高护甲重装与 Boss 推进，能把多将集火瞬间拉满。",
        "对零散杂兵群收益不如范围清场将，偏强敌攻坚。",
        "虎牢战吕布、官渡破盾阵、终局多 Boss 集火核心。",
    ),
    # === 魏 (+5 → 11) ===
    make_hero(
        "dian_wei", "典韦", "wei", "古之恶来", "路线拦截", "berserk_axe", "#6F655D",
        130, 180, 28, 0.50, 0.42, 3.2, 1.40,
        "近身双戟怒斩拦路，敌军越多攻速越狂，二阶掷戟穿透、三阶狂战溅射。",
        "敌群密度越高攻速越快，近身震荡兼顾短定身阻敌。",
        "填补魏国近战拦路空白，敌潮贴脸时输出与控制同步飙升。",
        "射界较短，必须放在贴路弯心或险要关口。",
        "虎牢合战、群雄终局汇合口及纯魏前排铁闸位。",
    ),
    make_hero(
        "xu_huang", "徐晃", "wei", "亚夫大斧", "定点破阵", "armor_break", "#7E8E99",
        125, 195, 31, 0.62, 0.42, 3.3, 1.85,
        "巨斧重劈无视高额护甲并重创盾兵精锐，二阶全队共享碎甲、三阶击杀连劈。",
        "无视 60% 护甲重劈，二阶起为全队破除目标 50% 护甲。",
        "破盾与融化重甲精锐效率顶尖，能显著放大全队物理输出。",
        "偏近中距重击，面对大范围高速分散杂兵覆盖不足。",
        "官渡坚阵破盾、重甲精锐压境及高甲 Boss 破防核心。",
    ),
    make_hero(
        "yu_jin", "于禁", "wei", "毅重严阵", "路线拦截", "discipline", "#4B6E8A",
        115, 235, 20, 0.62, 0.35, 3.8, 1.50,
        "沿道路布设严阵防线强力减速压制，二阶驱散轻骑加速、三阶双区易伤。",
        "持续道路严阵区稳定控速并压制推进，二阶专克冲锋加速。",
        "防线覆盖稳定、三阶可同时维持两处易伤减速带。",
        "爆发伤害不及纯粹猛将，更偏控场与防线协同。",
        "虎牢铁骑冲阵、双路拦截与纯魏稳健防守阵线。",
    ),
    make_hero(
        "zhang_he", "张郃", "wei", "巧变良将", "灵活补位", "adapt_net", "#5C889C",
        120, 260, 22, 0.52, 0.38, 3.0, 1.65,
        "按敌群数量自动切换单敌破甲穿刺与多敌扇形减速齐射，三阶切态立即追射。",
        "单敌重矢、群敌扇射自动切换，泛用性极高。",
        "几乎无明显地形死角，无论清杂还是补伤 Boss 都很稳健。",
        "需要频繁在单/群波次交错处才能最大化三阶切态追射。",
        "五关通吃万金油补位、侧翼支援与双路交汇点。",
    ),
    make_hero(
        "xiahou_dun", "夏侯惇", "wei", "拔矢刚烈", "群体清场", "wrath_cleave", "#8B5952",
        125, 200, 26, 0.58, 0.38, 3.6, 1.60,
        "重枪刚烈横扫克制轻骑并附短震慑，二阶命中减冷却、三阶迸发沿路烈焰波。",
        "宽扇面横扫重创冲锋骑兵，命中越多技能回转越快。",
        "人越多技能越频繁，三阶附带长距枪气波兼顾清屏纵深。",
        "射界偏近中，分散点状来敌时减冷却收益下降。",
        "虎牢冲锋铁骑、官渡与赤壁密集兵线主清场。",
    ),
    # === 吴 (+5 → 11) ===
    make_hero(
        "sun_quan", "孙权", "wu", "江东碧眼", "协同谋略", "balance_aura", "#3F877A",
        130, 250, 16, 0.68, 0.32, 4.0, 2.00,
        "常驻制衡光环大幅加快友军技能冷却，三阶齐射额外充能军师军令并刷新友军。",
        "常驻范围冷却加速光环，兼顾二阶增伤与三阶军令充能。",
        "填补吴国谋略核心空白，让周瑜/陆逊/孙策等高技能将质变。",
        "自身直接输出温和，价值取决于光环内覆盖的主力人数。",
        "湾心聚阵核心、纯吴火攻高频施技体系与军令永动流。",
    ),
    make_hero(
        "sun_ce", "孙策", "wu", "江东小霸王", "定点破阵", "conqueror", "#C2654A",
        135, 195, 29, 0.48, 0.40, 3.2, 1.75,
        "霸王三连枪瞬发破甲定身，二阶击退自动转火、三阶终击引发霸王震地波。",
        "高频率三连枪聚焦破阵，第 3 击附破甲与短定身。",
        "单点爆发与连击转火手感极佳，三阶兼具小范围清场。",
        "近战射界需要前置阵台，面对极远路敌军难以支援。",
        "前排爆发斩将、Boss 攻坚与吴国近战破阵尖刀。",
    ),
    make_hero(
        "gan_ning", "甘宁", "wu", "锦帆百骑", "灵活补位", "raid_reset", "#C98A42",
        115, 220, 24, 0.46, 0.38, 3.0, 1.80,
        "百骑高速突斩，击退敌军立刻返还大量技能冷却，三阶每三杀触发锦帆旋风。",
        "击退即大幅刷新技能冷却的收割型快刀悍将。",
        "在残兵成片的收割位可连续触发技能与旋风，解压感拉满。",
        "面对单只超高血量 Boss 且无杂兵垫刀时，刷新链较慢。",
        "中后段收割位、赤壁连营追杀与高速连破刷分。",
    ),
    make_hero(
        "zhou_tai", "周泰", "wu", "十二创不屈", "路线拦截", "bulwark", "#6A7866",
        115, 185, 24, 0.54, 0.38, 3.4, 1.55,
        "贴路重刀击退拦路，敌多愈勇且残城防爆发，三阶每两轮发动全周不屈回斩。",
        "重刀震荡拦截兼顾小幅击退，敌军越多越硬朗。",
        "在高压濒危局势中韧性极强，能硬生生顶住突破口。",
        "射界较短，孤立远离主路时难以发挥满额叠伤。",
        "营寨门前最后防线、双路收口死守位。",
    ),
    make_hero(
        "lu_kang", "陆抗", "wu", "西陵柱石", "协同谋略", "bastion", "#5E8C88",
        120, 260, 18, 0.65, 0.34, 3.6, 1.85,
        "链接周遭友军构筑乐乡防线共享射程加成，三阶友军施技时联动倾泻压制箭雨。",
        "防线连结扩增友军射界，并对异常状态敌军协同追伤。",
        "射程加成对近战与火攻将极友好，三阶联动箭雨频率高。",
        "需要与 2～3 名友军紧邻布阵才能发挥完整防线收益。",
        "湾心聚阵联动、吴国火船与异常状态协同阵型。",
    ),
    # === 群 (+6 → 11) ===
    make_hero(
        "gao_shun", "高顺", "qun", "陷阵统领", "路线拦截", "phalanx", "#525B6B",
        130, 205, 24, 0.58, 0.36, 4.2, 1.55,
        "路中竖起陷阵盾墙强停步兵与冲锋骑兵，二阶降甲、三阶盾散发动陷阵反冲。",
        "硬阻停冲锋骑兵与普通兵的路线壁垒，专克高速冲阵。",
        "能把高速铁骑强行按停在火力交叉点，战略价值独一无二。",
        "对 Boss 仅强减速不硬停，技能冷却相对偏长。",
        "虎牢关防铁骑、赤壁卡方阵及高倍稳防核心位。",
    ),
    make_hero(
        "chen_gong", "陈宫", "qun", "智迟谋主", "协同谋略", "cooldown_tactic", "#7D6994",
        115, 250, 16, 0.68, 0.32, 3.8, 1.90,
        "妙算缩短多名友军技能冷却并附普攻追伤，三阶友军施技时追加无视护甲雷击。",
        "定点加速友军技能回转，三阶与高频技能将形成雷击联动。",
        "让吕布、颜良、高顺等群雄或跨阵营重炮手技能频率飞跃。",
        "自身缺少硬控，需搭配高威技能主力发挥上限。",
        "群雄合击核心拐、多核重技能阵容加速器。",
    ),
    make_hero(
        "jia_xu", "贾诩", "qun", "乱武毒士", "群体清场", "poison_mist", "#4F8A68",
        125, 260, 19, 0.66, 0.30, 3.6, 1.60,
        "施放乱武毒瘴按生命比例蚀血并降甲，二阶毒杀传染、三阶重削敌方军医回血。",
        "持续范围毒瘴兼顾比例蚀血、降甲、传染与反治疗。",
        "打厚血盾兵、精锐与带军医坚阵极其致命，范围清场稳定。",
        "毒伤偏持续见效，瞬时抢击杀不如直接爆发型猛将。",
        "官渡克制军医坚阵、赤壁密集连营及终局混编潮。",
    ),
    make_hero(
        "ju_yi", "鞠义", "qun", "先登死士", "定点破阵", "anti_armor", "#9A855C",
        120, 295, 28, 0.60, 0.40, 3.3, 1.95,
        "先登重弩无视 75% 护甲专克轻骑重甲，二阶贯穿后排、三阶三连破甲重矢。",
        "超远射界重弩破甲，对轻骑与重甲精锐拥有巨额特攻。",
        "高护甲与高速铁骑的天敌，孤峰位架弩覆盖极广。",
        "纯单体/直线穿透，面对铺天盖地的低甲杂兵群清屏偏慢。",
        "孤峰瞭望台、虎牢斩骑兵、官渡穿重甲及纯群孤阵位。",
    ),
    make_hero(
        "yan_liang", "颜良", "qun", "河北庭柱", "群体清场", "shockwave", "#B3644B",
        130, 215, 30, 0.62, 0.40, 3.8, 1.65,
        "蓄力劈出沿路长距裂地冲击波成片清扫，二阶加长破盾、三阶交叉双波。",
        "沿道路纵深席卷的超长裂地冲击波，视觉与清屏双重解压。",
        "顺直道或长弯道一次可横扫整队敌兵，兼顾破盾压制。",
        "技能有 0.4 秒前摇蓄力，对贴身漏网极快残兵略慢半拍。",
        "长直道对正点、黄巾/赤壁大潮纵深收割。",
    ),
    make_hero(
        "gongsun_zan", "公孙瓒", "qun", "白马将军", "灵活补位", "white_horse", "#A8B6BE",
        110, 285, 20, 0.44, 0.36, 2.8, 1.60,
        "超宽射界高频机动骑射优先拦截高速轻骑与漏兵，三阶周期触发六目标白马齐射。",
        "高频远程骑射、优先点杀高速轻骑与后段漏兵。",
        "射程极宽且普攻极快，是防漏兵与凑群雄孤阵的绝佳灵活位。",
        "单发箭伤偏轻，面对高护甲重装单位需搭配破甲队友。",
        "孤峰瞭望补漏、虎牢拦轻骑与纯群乱世惊雷孤阵位。",
    ),
]


def build_database() -> dict:
    relief = json.loads(RELIEF_DB.read_text(encoding="utf-8"))
    data = copy.deepcopy(relief)
    existing_ids = {h["Id"] for h in data["Heroes"]}
    for hero in NEW_HEROES:
        if hero["Id"] in existing_ids:
            raise ValueError(f"重复武将 Id: {hero['Id']}")
        data["Heroes"].append(hero)
        existing_ids.add(hero["Id"])

    for lv in data["Levels"]:
        lv["CombatRuleVersion"] = RULE_VERSION

    validate_database(data, relief)
    return data


def validate_database(data: dict, relief: dict) -> None:
    heroes = data["Heroes"]
    if len(heroes) != 44:
        raise ValueError(f"预期 44 将，实际 {len(heroes)}")
    factions = collections.Counter(h["Faction"] for h in heroes)
    if dict(factions) != {"shu": 11, "wei": 11, "wu": 11, "qun": 11}:
        raise ValueError(f"阵营分布错误: {dict(factions)}")
    roles = collections.Counter(h["Role"] for h in heroes)
    for role in ("定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位"):
        if roles[role] < 8:
            raise ValueError(f"定位 {role} 不足: {roles[role]}")
    for idx, old_hero in enumerate(relief["Heroes"]):
        if heroes[idx] != old_hero:
            raise ValueError(f"旧武将 {old_hero['Id']} 顺序或字段变化")
    skills = [h["Skill"] for h in heroes]
    if len(set(skills)) != 44:
        raise ValueError("存在重复技能标识")


def serialize(data: dict) -> str:
    return json.dumps(data, ensure_ascii=False, indent=2) + "\n"


def main() -> None:
    parser = argparse.ArgumentParser(description="生成或校验 44 将 database-expansion.json")
    parser.add_argument("--verify-only", action="store_true", help="仅校验磁盘文件与期望输出一致")
    args = parser.parse_args()

    expected = build_database()
    expected_text = serialize(expected)

    if args.verify_only:
        if not EXPANSION_DB.exists():
            raise SystemExit(f"校验失败：缺少 {EXPANSION_DB}")
        actual_text = EXPANSION_DB.read_text(encoding="utf-8")
        if actual_text != expected_text:
            raise SystemExit("校验失败：database-expansion.json 与脚本生成结果不一致，请重新运行 build_expansion_content.py")
        print(f"OK: verify-only 通过 (44 heroes, version={RULE_VERSION})")
        return

    EXPANSION_DB.write_text(expected_text, encoding="utf-8", newline="\n")
    print(f"Generated {EXPANSION_DB} ({len(expected['Heroes'])} heroes, {len(expected['Levels'])} levels, version={RULE_VERSION})")


if __name__ == "__main__":
    main()
