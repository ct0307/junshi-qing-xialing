using System;

namespace YanyiSandpan.Domain
{
    // 无尽演武 V1.3 (阶段 C) 十五将甲乙觉醒路线关键牌增强定义。
    // 卡面提示与领域判定共用同一套参数与关键牌索引，防止文案与实战漂移。
    public sealed class EndlessRouteEnhancement
    {
        public readonly int Hero, Route, KeyCardSlot;
        public readonly string RouteTitle, FocusLine, KeyCardName, EffectSummary;
        public readonly float Param; // 单一主系数（倍率或像素/秒），具体含义见各将实现
        public EndlessRouteEnhancement(int hero, int route, int keyCardSlot, string routeTitle, string focusLine, string keyCardName, string effectSummary, float param)
        {
            Hero = hero; Route = route; KeyCardSlot = keyCardSlot;
            RouteTitle = routeTitle; FocusLine = focusLine; KeyCardName = keyCardName;
            EffectSummary = effectSummary; Param = param;
        }
        public int KeyCardId { get { return Hero * EndlessRoster.CardsPerHero + KeyCardSlot; } }
    }

    public static class EndlessRouteBuffs
    {
        // 15 将 × 2 路 = 30 条，按 hero * 2 + (route - 1) 索引。
        public static readonly EndlessRouteEnhancement[] All = {
            // 0 关羽
            new EndlessRouteEnhancement(0, 1, 1, "青龙过关", "聚兵续斩", "横江", "主刀命中五人多积一格（每刀至多一次）", 5f),
            new EndlessRouteEnhancement(0, 2, 5, "单刀赴会", "专破强敌", "开山", "双斩第二刀对同一精锐或敌将增伤 20%", 1.20f),
            // 1 赵云
            new EndlessRouteEnhancement(1, 1, 8, "长坂回龙", "返刺破印", "逆鳞", "首个返刺破印溅射半径增加 20%", 1.20f),
            new EndlessRouteEnhancement(1, 2, 5, "七进七出", "追斩强敌", "探路", "首次折向优先可达强敌，同强敌收招爆裂增伤 15%", 1.15f),
            // 2 周瑜
            new EndlessRouteEnhancement(2, 1, 4, "烈火封江", "长路减速", "封江", "回卷首次命中普通兵减速延长 0.25 秒", 0.25f),
            new EndlessRouteEnhancement(2, 2, 7, "赤壁鏖兵", "交叠爆燃", "燎原", "熄灭爆燃对处于两片火场交叠处的敌人增伤 20%", 1.20f),
            // 3 张飞
            new EndlessRouteEnhancement(3, 1, 3, "长坂当阳", "二次聚兵", "擒阵", "二次收拢将最近门普通兵额外拉近 25 像素", 25f),
            new EndlessRouteEnhancement(3, 2, 6, "声震九军", "补足漏网", "回音", "第三声对前两声均未命中者增伤 20%", 1.20f),
            // 4 马超
            new EndlessRouteEnhancement(4, 1, 5, "西凉铁骑", "援骑穿阵", "援军", "首支过旗援骑多命中 2 人", 2f),
            new EndlessRouteEnhancement(4, 2, 7, "铁骑回环", "破甲震地", "折戟", "折返首次命中有甲目标，相遇震地对其增伤 25%", 1.25f),
            // 5 黄忠
            new EndlessRouteEnhancement(5, 1, 3, "百步穿杨", "穿五扩爆", "穿杨", "贯穿五人触发爆炸半径提高 15%", 1.15f),
            new EndlessRouteEnhancement(5, 2, 7, "万箭归心", "回收集火", "分翎", "回收箭首两支对队首增伤 20%", 1.20f),
            // 6 张辽
            new EndlessRouteEnhancement(6, 1, 3, "威震逍遥津", "伏击打断", "袭营", "伏兵首击对蓄力敌将增伤 25%", 1.25f),
            new EndlessRouteEnhancement(6, 2, 7, "八百破阵", "多线扫尾", "分兵", "二次追袭命中不同强敌，末击扫尾宽度 +20%", 1.20f),
            // 7 典韦
            new EndlessRouteEnhancement(7, 1, 5, "古之恶来", "旋击清兵", "磨盘", "主手八击旋转首段半径再扩 15%", 1.15f),
            new EndlessRouteEnhancement(7, 2, 7, "独守辕门", "锁强六连", "咬定", "六连首击锁圈内最强目标，末击对其增伤 25%", 1.25f),
            // 8 夏侯惇
            new EndlessRouteEnhancement(8, 1, 4, "刚烈回潮", "宽盾反震", "列阵", "第一道盾影反震宽度增加 25%", 1.25f),
            new EndlessRouteEnhancement(8, 2, 7, "独眼怒神", "三砸记名", "怒目", "记名者吃满三砸，第三砸对其增伤 25%", 1.25f),
            // 9 司马懿
            new EndlessRouteEnhancement(9, 1, 3, "鹰顾狼视", "末秒借刀", "借刀", "金环末秒首次有效友军直伤额外计入原值 20%", 0.20f),
            new EndlessRouteEnhancement(9, 2, 5, "十面埋伏", "扩网爆印", "收网", "首个副印爆炸半径增加 25%", 1.25f),
            // 10 郭嘉
            new EndlessRouteEnhancement(10, 1, 3, "千里冰封", "远吹寒风", "冬营", "自然解冻寒风多前进 60 像素", 60f),
            new EndlessRouteEnhancement(10, 2, 6, "碎玉惊雷", "精准冰锥", "裂玉", "每组三纹首枚冰锥优先精锐，命中增伤 15%", 1.15f),
            // 11 孙策
            new EndlessRouteEnhancement(11, 1, 4, "横江破阵", "携兵破防", "迎头", "首对携兵碰撞令目标 2 秒内受落地伤害 +20%", 1.20f),
            new EndlessRouteEnhancement(11, 2, 7, "江东小霸王", "专攻强敌", "三叠", "三刺命中同一强敌，最终重落对其增伤 25%", 1.25f),
            // 12 陆逊
            new EndlessRouteEnhancement(12, 1, 3, "火烧连营", "余火扩燃", "接炬", "第三跳爆燃额外覆盖最近未命中邻兵（40% 威力）", 0.40f),
            new EndlessRouteEnhancement(12, 2, 6, "夷陵伏火", "双爆追伤", "积薪", "三层薪火第二爆对首爆原目标增伤 25%", 1.25f),
            // 13 甘宁
            new EndlessRouteEnhancement(13, 1, 4, "百骑劫营", "三站蓄势", "百骑", "经过至少三名不同敌人，末站对强敌增伤 25%", 1.25f),
            new EndlessRouteEnhancement(13, 2, 6, "锦帆夜袭", "响铃拓斩", "挂铃", "返程首击带铃目标，返程横斩宽度 +20%", 1.20f),
            // 14 孙尚香
            new EndlessRouteEnhancement(14, 1, 5, "枭姬连珠", "残血追弹", "逐兔", "首枚追弹锁最低血量，半血以下增伤 20%", 1.20f),
            new EndlessRouteEnhancement(14, 2, 6, "一炮定音", "签满扩震", "预热", "三签同爆时二次震荡范围增加 20%", 1.20f)
        };

        public static EndlessRouteEnhancement Get(int hero, int route)
        {
            if (hero < 0 || hero >= EndlessRoster.MaxPool || (route != 1 && route != 2)) return null;
            return All[hero * 2 + (route - 1)];
        }

        public static bool IsActive(EndlessDraft d, int hero, int route)
        {
            if (d == null || !d.V13Rules) return false;
            var def = Get(hero, route);
            if (def == null) return false;
            return d.Awaken[hero] == route && d.CardLevel(hero, def.KeyCardSlot) > 0;
        }

        public static string AwakenKeyCardLine(EndlessDraft d, int hero, int route)
        {
            var def = Get(hero, route);
            if (def == null) return "";
            bool owned = d != null && d.CardLevel(hero, def.KeyCardSlot) > 0;
            return (owned ? "已有《" : "研习《") + def.KeyCardName + (owned ? "》：" : "》后：") + def.EffectSummary;
        }
    }
}
