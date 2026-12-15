using System;
using System.Globalization;

namespace YanyiSandpan.Domain
{
    // 第一批新增 19 名武将的三阶成长参数与描述，由 HeroGrowth 委托调用，保持原有 25 将零改动。
    public static class HeroGrowthExpanded
    {
        public static bool IsExpandedSkill(string skill)
        {
            switch (skill)
            {
                case "benevolence":
                case "frenzy":
                case "vendetta":
                case "berserk_axe":
                case "armor_break":
                case "discipline":
                case "adapt_net":
                case "wrath_cleave":
                case "balance_aura":
                case "conqueror":
                case "raid_reset":
                case "bulwark":
                case "bastion":
                case "phalanx":
                case "cooldown_tactic":
                case "poison_mist":
                case "anti_armor":
                case "shockwave":
                case "white_horse":
                    return true;
                default:
                    return false;
            }
        }

        public static void Apply(HeroDefinition definition, int stage, HeroGrowthProfile profile)
        {
            string skill = definition.Skill;
            bool second = stage >= 2;
            bool third = stage >= 3;
            switch (skill)
            {
                case "benevolence":
                    profile.OuterControlRadius = definition.Range * (second ? 1.25f : 1f);
                    profile.BuffOutside = second;
                    profile.AuraRefresh = third;
                    break;
                case "frenzy":
                    profile.MaxFrenzyStacks = second ? 10 : 6;
                    profile.FullCircle = third;
                    break;
                case "vendetta":
                    profile.TargetLimit = second ? 2 : 1;
                    profile.TransferVendetta = third;
                    break;
                case "berserk_axe":
                    profile.SecondDirection = second;
                    profile.FullCircle = third;
                    break;
                case "armor_break":
                    profile.IgnoreArmorRatio = 0.60f;
                    profile.ArmorBreakRatio = second ? 0.50f : 0f;
                    profile.FollowupOnKill = third;
                    break;
                case "discipline":
                    profile.BarrierDuration = second ? 5.5f : 4.0f;
                    profile.SlowAreaCount = third ? 2 : 1;
                    profile.AreaRadius = 95f;
                    break;
                case "adapt_net":
                    profile.TargetLimit = second ? 5 : 3;
                    profile.IgnoreArmorRatio = second ? 0.40f : 0f;
                    profile.AdaptiveRelay = third;
                    break;
                case "wrath_cleave":
                    profile.WaveLength = third ? 220f : 0f;
                    profile.CooldownSpeedBonus = second ? 0.2f : 0f;
                    break;
                case "balance_aura":
                    profile.CooldownSpeedBonus = second ? 0.28f : 0.18f;
                    profile.TargetLimit = 2;
                    profile.AuraRefresh = third;
                    break;
                case "conqueror":
                    profile.IgnoreArmorRatio = 0.35f;
                    profile.MultiHitCount = 3;
                    profile.FollowupOnKill = second;
                    profile.WaveRadius = third ? 115f : 0f;
                    break;
                case "raid_reset":
                    profile.KillCooldownReset = true;
                    profile.CooldownSpeedBonus = second ? 0.65f : 0.40f;
                    profile.FullCircle = third;
                    break;
                case "bulwark":
                    profile.SecondDirection = second;
                    profile.FullCircle = third;
                    break;
                case "bastion":
                    profile.ExtraTargets = second ? 3 : 2;
                    profile.AdaptiveRelay = third;
                    break;
                case "phalanx":
                    profile.BarrierDuration = second ? 3.5f : 2.5f;
                    profile.ArmorBreakRatio = second ? 0.40f : 0f;
                    profile.BarrierCounter = third;
                    break;
                case "cooldown_tactic":
                    profile.ExtraTargets = second ? 3 : 2;
                    profile.CooldownSpeedBonus = 0.25f;
                    profile.AdaptiveRelay = third;
                    break;
                case "poison_mist":
                    profile.PoisonRadius = second ? 136.5f : 105f;
                    profile.SpreadPoison = second;
                    profile.PoisonAntiHeal = third;
                    profile.FireGenerations = third ? 2 : 1;
                    profile.FireBudget = third ? 10 : 4;
                    break;
                case "anti_armor":
                    profile.IgnoreArmorRatio = 0.75f;
                    profile.ExtraTargets = second ? 1 : 0;
                    profile.MultiHitCount = third ? 3 : 1;
                    break;
                case "shockwave":
                    profile.WaveLength = second ? 340f : 260f;
                    profile.LineWidth = second ? 76f : 58f;
                    profile.DoubleWave = third;
                    break;
                case "white_horse":
                    profile.MaximumRangeMultiplier = second ? 1.12f : 1f;
                    profile.TargetLimit = second ? 2 : 1;
                    profile.ExtraTargets = third ? 6 : 0;
                    break;
            }
        }

        public static string GetDescription(HeroDefinition definition, HeroGrowthProfile value)
        {
            bool second = value.Level >= 2;
            bool third = value.Level >= 3;
            switch (definition.Skill)
            {
                case "benevolence":
                    return "仁德号令鼓舞射界内友军+15%伤害，波末修复1点城防（全局上限6）。"
                        + (second ? "号令范围扩增25%，并额外增益最远1名蜀将。" : "")
                        + (third ? "触发号令时缩短受鼓舞友军25%剩余技能冷却。" : "");
                case "frenzy":
                    return "重刀扇面横扫，每次击退叠1层狂骨（+5%伤，上限" + value.MaxFrenzyStacks + "层）。"
                        + (second ? "每层狂骨额外+3%攻速。" : "")
                        + (third ? "满层时进化为整圈回旋重斩并引发震荡溅射。" : "");
                case "vendetta":
                    return "锁定" + value.TargetLimit + "名高威胁强敌挂必报印，友军命中附22%无视护甲真伤。"
                        + (second ? "友军命中必报目标获2秒+15%攻速。" : "")
                        + (third ? "目标倒下时印记转移至最近强敌并引爆范围真伤。" : "");
                case "berserk_axe":
                    return "双戟近身拦截，射界内每多1敌攻速+6%（上限+48%），技能附短定身。"
                        + (second ? "施技时向前方直线掷戟穿透敌群。" : "")
                        + (third ? "射界敌军≥4时进入狂战，普攻附范围横扫溅射。" : "");
                case "armor_break":
                    return "巨斧重劈无视60%护甲，对持盾甲兵与重甲精锐额外+45%伤害。"
                        + (second ? "命中使目标碎甲50%持续4秒（全队共享）。" : "")
                        + (third ? "击退或破盾时顺势追加二次破甲重劈。" : "");
                case "discipline":
                    return "沿路布设持续" + Format(value.BarrierDuration) + "秒的严阵区，强减速42%并持续压制。"
                        + (second ? "驱散并压制区内轻骑加速。" : "")
                        + (third ? "最多同时维持2处严阵区，区内敌军额外+18%易伤。" : "");
                case "adapt_net":
                    return "少敌时精准穿刺重射，敌群≥3切换" + value.TargetLimit + "箭扇形减速齐射。"
                        + (second ? "单敌穿刺无视40%护甲。" : "")
                        + (third ? "每次单/群切态立即追加一轮零冷却齐射。" : "");
                case "wrath_cleave":
                    return "刚烈重枪宽扇横扫，对轻骑额外+35%伤并附短暂震慑。"
                        + (second ? "扇面扩大，每命中1敌缩短下次冷却0.2秒（上限1.2秒）。" : "")
                        + (third ? "横扫末端迸发220长距烈焰枪气波。" : "");
                case "balance_aura":
                    return "常驻制衡光环令射界友军冷却加快" + Math.Round(value.CooldownSpeedBonus * 100) + "%，主动发动双目标齐射。"
                        + (second ? "光环内友军额外+12%伤害。" : "")
                        + (third ? "每次齐射充能4点军令，并令1名友军立减50%剩余冷却。" : "");
                case "conqueror":
                    return "霸王三连枪聚焦破阵，第3击无视35%护甲并附短定身。"
                        + (second ? "中途击退后自动转向下一名敌军打完剩余连击。" : "")
                        + (third ? "第3击引发半径115的霸王震地波重创周围敌群。" : "");
                case "raid_reset":
                    return "百骑高速突斩，击退敌军立即返还" + Math.Round(value.CooldownSpeedBonus * 100) + "%剩余技能冷却。"
                        + (second ? "击退后3秒内普攻伤害+30%。" : "")
                        + (third ? "每累计击退3敌自动触发锦帆旋风360°斩击。" : "");
                case "bulwark":
                    return "贴路重刀震荡拦截并小幅击退普通兵，射界每多1敌伤+4%（上限+40%）。"
                        + (second ? "拦截附2秒减速30%，城防低于20时自身伤害+25%。" : "")
                        + (third ? "每2次技能发动全周双段不屈回斩。" : "");
                case "bastion":
                    return "链接最近" + value.ExtraTargets + "名友军构筑乐乡防线，共享+12%射程并协同补射。"
                        + (second ? "对燃烧/减速/毒瘴目标追伤+25%。" : "")
                        + (third ? "防线友军施技时联动倾泻3目标压制箭雨。" : "");
                case "phalanx":
                    return "路中竖起" + Format(value.BarrierDuration) + "秒陷阵盾墙，强停普通兵与冲锋轻骑（Boss强减速）。"
                        + (second ? "阻停期间令墙前敌军护甲降低40%。" : "")
                        + (third ? "盾墙消散时发动陷阵反冲，重创并击退墙前敌群。" : "");
                case "cooldown_tactic":
                    return "妙算加速附近" + value.ExtraTargets + "名友军25%技能冷却并附普攻谋略追伤。"
                        + (second ? "普攻谋略追伤可溅射附近1名敌军。" : "")
                        + (third ? "受妙算友军施技时追加无视护甲的奇谋雷击。" : "");
                case "poison_mist":
                    return "施放4秒乱武毒瘴（半径" + Format(value.PoisonRadius) + "），比例蚀血并降甲35%。"
                        + (second ? "中毒敌军倒下时向周围传染残毒。" : "")
                        + (third ? "残毒可传染2代，并削弱毒区敌方军医70%回血。" : "");
                case "anti_armor":
                    return "先登重弩无视75%护甲，对轻骑与重甲精锐额外+55%破阵伤害。"
                        + (second ? "重弩贯穿后方1敌，且对Boss额外+25%破甲伤。" : "")
                        + (third ? "每轮连射3支破甲重矢集火强敌。" : "");
                case "shockwave":
                    return "蓄力沿路劈出" + Format(value.WaveLength) + "长距裂地冲击波成片清场。"
                        + (second ? "波幅拓宽且对持盾甲兵额外+35%破盾伤。" : "")
                        + (third ? "劈出交叉双道裂地波横扫整段道路。" : "");
                case "white_horse":
                    return "宽射界高频骑射，优先狙击高速轻骑与突进后段漏兵。"
                        + (second ? "每轮双箭追踪不同目标，射程+12%。" : "")
                        + (third ? "每2轮技能触发白马齐射，同时扫射至多6敌。" : "");
                default:
                    return definition.Description ?? "";
            }
        }

        public static string GetUpgradeSummary(HeroDefinition definition, int currentLevel)
        {
            if (currentLevel >= 3) return "已达最高阶";
            bool third = currentLevel >= 2;
            string change;
            switch (definition.Skill)
            {
                case "benevolence": change = third ? "受鼓舞友军立减冷却：无 → 25%" : "号令范围+25%，额外增益最远蜀将"; break;
                case "frenzy": change = third ? "满层进化：整圈回旋重斩+震荡溅射" : "狂骨上限：6 → 10层，附每层+3%攻速"; break;
                case "vendetta": change = third ? "目标倒下：印记转移并引爆范围真伤" : "同时必报目标：1 → 2，友军命中提速"; break;
                case "berserk_axe": change = third ? "敌军≥4狂战：普攻附横扫溅射" : "施技掷双戟穿透前方直线"; break;
                case "armor_break": change = third ? "击退/破盾：顺势二次破甲重劈" : "全队共享碎甲：0 → 50%（4秒）"; break;
                case "discipline": change = third ? "严阵区上限：1 → 2，附+18%易伤" : "持续：4 → 5.5秒，驱散轻骑加速"; break;
                case "adapt_net": change = third ? "单/群切态：立即追加零冷却齐射" : "齐射箭数：3 → 5；单敌无视40%护甲"; break;
                case "wrath_cleave": change = third ? "横扫末端：迸发220长距烈焰枪气波" : "扇面扩大，每命中1敌减0.2秒冷却"; break;
                case "balance_aura": change = third ? "齐射充能4军令，令1友军立减50%冷却" : "冷却加速：18% → 28%，光环+12%伤"; break;
                case "conqueror": change = third ? "第3击触发半径115霸王震地波" : "连击击退后自动转向下一目标"; break;
                case "raid_reset": change = third ? "每累计3杀自动触发锦帆旋风" : "击退返冷却：40% → 65%，普攻+30%"; break;
                case "bulwark": change = third ? "每2轮技能发动全周双段不屈回斩" : "附2秒减速30%，残城防伤害+25%"; break;
                case "bastion": change = third ? "防线友军施技联动3目标压制箭雨" : "链接友军：2 → 3，异常目标+25%伤"; break;
                case "phalanx": change = third ? "盾墙消散发动陷阵反冲重创击退" : "持续：2.5 → 3.5秒，墙前降甲40%"; break;
                case "cooldown_tactic": change = third ? "受妙算友军施技追加无视护甲雷击" : "覆盖友军：2 → 3，追伤溅射1敌"; break;
                case "poison_mist": change = third ? "传染2代，削弱毒区军医70%回血" : "毒云半径+30%，毒杀传染周围敌军"; break;
                case "anti_armor": change = third ? "每轮破甲重矢：1 → 3连射" : "重弩贯穿后排1敌，对Boss+25%伤"; break;
                case "shockwave": change = third ? "裂地波进化为交叉双道冲击波" : "波距：260 → 340，破盾+35%伤"; break;
                case "white_horse": change = third ? "每2轮触发至多6目标白马齐射" : "双箭追踪不同目标，射程+12%"; break;
                default: change = "基础威力成长"; break;
            }
            HeroGrowthProfile before = HeroGrowth.Resolve(definition, currentLevel);
            HeroGrowthProfile after = HeroGrowth.Resolve(definition, currentLevel + 1);
            return change + "\n基础威力 " + Format(definition.Damage * before.DamageMultiplier) +
                " → " + Format(definition.Damage * after.DamageMultiplier);
        }

        private static string Format(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
