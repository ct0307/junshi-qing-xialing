using System;
using System.Globalization;

namespace YanyiSandpan.Domain
{
    // 只读卡面与实战使用相同的基础系数，倍速不改变属性。
    public static class EndlessCardPreview
    {
        private static readonly string[] Labels = { "刀路长度", "横斩宽度", "重斩威力", "枪路长度", "穿刺宽度", "出枪间隔", "落火半径", "火场秒数", "灼烧威力", "蓄怒速度", "怒吼半径", "怒吼威力", "冲锋秒数", "冲锋长度", "冲撞威力", "开弓间隔", "重箭威力", "基础射程", "搜索半径", "挂旗间隔", "扇斩威力", "近战半径", "衰减间隔", "双戟威力", "震波宽度", "保留怒气", "震击威力", "入场距离门槛", "影印间隔", "暗击威力", "寒风半径", "霜痕秒数", "碎冰威力", "冲阵距离", "冲阵宽度", "落地威力", "传火半径", "传火间隔", "火种秒数", "跳袭距离", "突袭威力", "跳袭间隔", "装填间隔", "爆炸威力", "大爆血量" };
        // 固定加法顺序，避免浮点误差改变旧断点的末次灼烧帧。
        public static float FireEnd(float start, int level) { return start + 3.6f + .6f * level; }
        public static float SeedEnd(float start, int level) { return start + 3f + .8f * level; }
        public static float Value(int id, int level, int route)
        {
            switch (id)
            {
                case 0: return 265 + 45 * level + (route == 1 ? 70 : 0);
                case 1: return 148 + 28 * level;
                case 2: return 1f + .3f * level;
                case 9: return 335 + 55 * level;
                case 10: return 74 + 17 * level;
                case 11: return 1.22f - .13f * level;
                case 18: return 135 + 22 * level;
                case 19: return FireEnd(0, level);
                case 20: return 1f + .3f * level;
                case 27: return 1f + .3f * level;
                case 28: return 185 + 34 * level;
                case 29: return 1f + .3f * level;
                case 36: return .24f - .025f * level;
                case 37: return 300 + 65 * level;
                case 38: return 1f + .3f * level;
                case 45: return 2f - .15f * level;
                case 46: return 1f + .3f * level;
                case 47: return 380 + 80 * level;
                case 54: return 380f + 80f * level;
                case 55: return 2.8f - .28f * level;
                case 56: return 1f + .3f * level;
                case 63: return 175 + 26 * level;
                case 64: return .5f + .25f * level;
                case 65: return 1f + .3f * level;
                case 72: return 130 + 28 * level;
                case 73: return level;
                case 74: return 1f + .3f * level;
                case 81: return 380f - 60f * level;
                case 82: return 5f - .5f * level;
                case 83: return 1f + .3f * level;
                case 90: return 158 + 28 * level;
                case 91: return 3f + level;
                case 92: return 1f + .3f * level;
                case 99: return 320 + 55 * level;
                case 100: return 118 + 22 * level;
                case 101: return 1f + .3f * level;
                case 108: return 185 + 30 * level;
                case 109: return .28f - .06f * level;
                case 110: return SeedEnd(0, level);
                case 117: return 520f + 80f * level;
                case 118: return 1f + .3f * level;
                case 119: return 4f - .35f * level;
                case 126: return 2f - .15f * level;
                case 127: return 1f + .3f * level;
                case 128: return .3f + .05f * level;
                default: throw new ArgumentOutOfRangeException("id");
            }
        }
        // 每行对应名册中一名武将的六张秘技。精进从实战系数自动生成。
        private static readonly string[] Skills = {
            "追击沿原路回斩一刀","提速单刀击破 3 人，下刀快 0.42 秒","增伤对有甲敌人与敌将增伤 55%","爆发刀锋尽头再震一圈","斩杀对残血敌人伤害翻倍","增伤每段首个目标多受 80% 伤害",
            "追击收枪后沿原路返刺一次","追击残影沿原路补一枪","追击枪刺折向新目标","爆发折向处追加旋枪震荡","追击穿过两敌可多折向一次","增伤返刺击印倍率 145% → 190%",
            "范围相邻火场连成火带","减速落火命中使小兵减速 38%","提速灼烧间隔缩至 0.36 秒","爆发落火额外爆炸一次","爆发火场熄灭时再度爆燃","范围额外留下一处火场",
            "控场怒吼将周围敌人拉向中心","爆发牵引时追加碰撞伤害","爆发圈心再震一次","追击怒吼后补一次回音","范围震后留下持续震带","增益命中精锐或敌将返还怒气",
            "追击左右各增一队侧骑","范围冲锋沿途留下震地","追击援军延迟跟进冲锋","追击冲至终点折返半程","增伤对有甲敌人增伤 35%","追击起点增派一队接应骑",
            "贯穿重箭多穿一人","增伤对远处敌人增伤 50%","爆发满弓蓄力引爆","追击追射残血目标","追击左右各射一支副箭","追击副箭折向队首",
            "爆发扇斩追加一次伏击","增伤重创蓄力敌人和精锐","提速击破后提前挂旗","辅助旗主倒下时转移旗帜","追击侧翼分兵补斩","范围末击扫向队首",
            "追击副手双戟提前挥出","范围戟风向外扩张","范围周期旋击周围敌人","增益少敌时保持狂意","增伤连续命中附加撕伤","范围撕伤溅射附近敌人",
            "范围震波向前延伸","防御越线时留下盾影","追击追加一次回震","增伤提高蓄力震击伤害","增伤对标记与强敌增伤 50%","追击追加一次追砸",
            "增伤提高其他直接伤害的计入量","增伤合击同一目标提高结算伤害","范围扩大收网范围","追击额外留下一处副印","辅助宿主倒下时转移印记","范围副印引爆溅射邻敌",
            "控场留下持续霜冻区域","减速白雾持续减速","控场提前解冻时补一层霜","爆发解冻时附加冰裂纹","范围扩大碎冰范围","贯穿霜刃穿透后排",
            "控场冲锋最多携带 4 人","爆发携兵撞上守兵时追加伤害","爆发突进终点追加震圈","追击锁定强敌追加突刺","追击对强敌连续刺三次","范围终点追加破甲震圈",
            "追击火种多跳一次","增伤对半血以下敌人增伤 25%","范围分出第二处副火","增益每次跳传多积薪火","增伤延迟引爆提高伤害","爆发火种耗尽时炸裂",
            "追击优先跳袭残血目标","增伤逐站蓄势增伤","范围增加一段远跳","增伤铜铃标记目标多受 20% 伤害","追击到达终点后折返再袭","范围返程横斩后队",
            "追击炸弹命中后弹向近敌","爆发分裂出两枚小弹","追击追射生命最低的目标","增益预热附带火签","追击双敌连发追加一弹","爆发爆炸重叠时追加冲击"
        };
        private static readonly string[] Conditions = {
            "横斩收势后 · 威力 70%","单刀击破三人","命中有甲目标或敌将时","横斩收势后 · 半径 150","生命低于 30%","每段只强化首个目标",
            "主枪收势时","主枪收招后 · 威力 55%","主枪刺出后寻找新目标","只在折点触发","同一枪路只奖励一次","返刺命中枪印时",
            "两处火场相邻时","减速持续 0.5 秒","落火间隔缩短 0.05 秒","主火场落地时","火场结束时","副火场半径为主场的 80%",
            "怒吼命中范围内的普通兵","收拢敌人后触发","怒吼后 · 威力 72%","主吼结束后触发","主吼结束后触发","每段最多返怒 1.5",
            "每队侧骑最多命中 6 人","逆冲经过时触发","援骑最多命中 6 人","首骑冲至终点时","只对有护甲目标生效","主骑冲锋时出发",
            "普通箭上限 2 → 3 人","远距射击","满弓落点 · 半径 132","主箭命中后 · 最多穿 2 人","副箭各有主箭 50% 威力","射出副箭时",
            "扇斩后 · 威力 50%","蓄力时优先加成","击破后等待至多 0.35 秒","旗主被击破后","扇斩发动时","扇斩结束时",
            "近身挥戟时触发","近战圈外再扫一圈","每第 3 次出手触发","场上至多 2 名敌人时","连续命中同一目标时","撕伤造成伤害时",
            "反击后追加震波","敌人越过警戒线时","盾影反震时","反击释放时","对精锐、敌将及标记者","反击时有可追踪目标",
            "影印期间首次其他直伤","多名武将攻击宿主时","结算半径 60 → 118","主印结算时","印记结算前宿主倒下","副印爆开时",
            "寒风落点驻留 3.6 秒","移速降低 32% · 0.7 秒","提前解除冻结时","解除冻结时","碎冰半径增加 45","每次最多命中 4 人",
            "普通兵上限 1 → 4","最多触发 3 对碰撞","终点震圈半径 125","场上有强敌时","冲阵时锁定强敌","命中有甲目标额外增伤",
            "跳传上限 4 → 5 次","生命低于 50% 时","传火时分出","火种跳传时","积薪后触发","跳传结束且有落点时",
            "选择下一站时","每站威力提高 6%","路线不足五站时","命中带铃目标时","跳袭结束时","折返路径上的敌人受伤",
            "首弹附近有其他敌人时","小弹各有主爆 40% 威力","爆弹落地前择敌","爆弹命中时","有第二个目标时","两处爆炸相邻时"
        };
        private static string Skill(EndlessDraft d, int id)
        {
            int h = id / 9, k = id % 9;
            if (d.ShortTrack && id == 95) return "控场碎冰解冻时给周围补一层霜";
            if (d.Rc3Rules && id == 132 && d.Awaken[14] != 2) return "增益附带火签，命中签内敌军 +18%";
            if (EndlessRoster.OverlapWithAwaken(d,h,k))
            {
                if (id == 4) return "提速单刀击破 3 人，下刀快 0.42 秒";
                if (id == 12) return "增伤返刺威力提高";
                if (id == 57) return "爆发伏击提前，替代原有伏兵";
                if (id == 133) return "增伤提高合爆伤害";
                string detail = EndlessRoster.CardDetail(d,id);
                int pos = detail.IndexOf("改为",StringComparison.Ordinal);
                if (pos >= 0)
                {
                    string effect = detail.Substring(pos+2).TrimEnd('）');
                    return (effect.StartsWith("扩大") ? "范围" : effect.StartsWith("延长") ? "增益" :
                        effect.StartsWith("追加") || effect.Contains("补弱震") ? "追击" : "增伤") + effect;
                }
            }
            return Skills[h*6+k-3];
        }
        private static bool Faster(int id)
        {
            return id == 11 || id == 36 || id == 45 || id == 55 || id == 82 || id == 109 || id == 119 || id == 126;
        }
        public static string Seal(EndlessDraft d, int id)
        {
            if (id == 36 && d.ShortTrack && !d.Rc3Rules) return "旧版";
            if (id%9 >= 3) return Skill(d,id).Substring(0,2);
            string name = Labels[id/9*3+id%9];
            if (Faster(id) || id == 27) return "提速";
            if (name.EndsWith("威力")) return "增伤";
            if (id == 128) return "爆发";
            if (name.EndsWith("秒数") || id == 64 || id == 73) return "增益";
            return "范围";
        }
        public static string Benefit(EndlessDraft d, int id)
        {
            if (id == 36 && d.ShortTrack && !d.Rc3Rules) return "冲骑周期保持不变";
            if (id%9 >= 3) return Skill(d,id).Substring(2);
            int level = d.Level(id), route = d.Awaken[id/9];
            float x = Value(id,level,route), y = Value(id,level+1,route);
            string name = Labels[id/9*3+id%9];
            if (Faster(id))
            {
                string action = id == 36 ? "冲骑" : name.Replace("间隔","");
                return action + "速度 +" + Math.Round((x/y-1)*100,MidpointRounding.AwayFromZero) + "%";
            }
            if (id == 81) return "敌人入场后更早挂印";
            if (id == 128) return "更容易触发大爆";
            if (id == 73) return "卸力后保留更多怒气";
            if (id == 64) return "狂意衰减更慢";
            if (name.EndsWith("秒数")) return name.Replace("秒数","") + "持续更久";
            if (name.EndsWith("威力") || id == 27) return name + "提高";
            return name + "增加";
        }
        private static string Format(float value, string label)
        {
            if (label.EndsWith("威力") || label == "蓄怒速度" || label == "大爆血量")
                return (value*100).ToString("0",CultureInfo.InvariantCulture)+"%";
            bool seconds = label.EndsWith("间隔") || label.EndsWith("秒数");
            return value.ToString(seconds ? "0.00#" : "0.###",CultureInfo.InvariantCulture)+(seconds ? " 秒" : "");
        }
        // 已学武技显示当前值，避免沿用购买前的下一阶预览。
        public static string Learned(EndlessDraft draft, int id)
        {
            int h = id / 9, k = id % 9;
            string suffix = "";
            if (draft != null && draft.V13Rules && draft.Awaken[h] > 0)
            {
                var enh = EndlessRouteBuffs.Get(h, draft.Awaken[h]);
                if (enh != null && enh.KeyCardSlot == k) suffix = " · 已触发" + enh.RouteTitle;
            }
            if (k >= 3) return Benefit(draft, id) + suffix;
            if (draft.ShortTrack && id == 36) return "冲骑周期 " + (draft.Rc3Rules && draft.Level(36) > 0 ? "4.46 秒" : "5.00 秒") + suffix;
            string label = Labels[h * 3 + k];
            return label.Replace("秒数", "持续") + " " + Format(Value(id, draft.Level(id), draft.Awaken[h]), label) + suffix;
        }
        public static string Describe(EndlessDraft draft, int id)
        {
            int h = id/9, k = id%9, route = draft.Awaken[h];
            string routeNote = "";
            if (draft != null && draft.V13Rules && route > 0)
            {
                var enh = EndlessRouteBuffs.Get(h, route);
                if (enh != null && enh.KeyCardSlot == k)
                    routeNote = " · " + enh.RouteTitle + "：" + enh.EffectSummary;
            }
            if (k < 3)
            {
                if (draft.ShortTrack && id == 36) return (draft.Rc3Rules ? "5.00 秒 → 4.46 秒" : "旧局固定 5.00 秒") + routeNote;
                int level = draft.Level(id);
                string label = Labels[h*3+k];
                return Format(Value(id,level,route),label) + " → " + Format(Value(id,level+1,route),label) + routeNote;
            }
            if (id == 4) return (route == 1 ? "青龙过关 · 续刀威力再增 15%" : "只计击破，不计命中") + routeNote;
            if (id == 7) return "敌人生命低于 30% 时" + routeNote;
            if (id == 12) return (route == 1 ? "主枪的 135% → 155%" : "主枪收招时 · 威力 85%") + routeNote;
            if (id == 24) return "主火场落地时触发" + routeNote;
            if (id == 102) return "普通兵上限 1 → 4" + routeNote;
            if (id == 21 && route == 1) return "火浪宽度 105 → 150" + routeNote;
            if (id == 48 && route == 1) return "满弓爆炸半径 155 → 185" + routeNote;
            if (id == 30 && route == 1) return "二次收拢半径 110% → 130%" + routeNote;
            if (id == 49) return "距黄忠超过 420 时" + routeNote;
            if (id == 58) return "蓄力 +90% · 精锐或敌将 +45%" + routeNote;
            if (draft.ShortTrack && id == 95) return "冻结结束解冻时" + routeNote;
            if (draft.Rc3Rules && id == 132 && draft.Awaken[14] != 2) return "爆弹命中火签内 +18%（前置解锁齐发）" + routeNote;
            for (int child=3; child<9; child++)
                if (EndlessRoster.Prerequisite(h,child)==k && !EndlessRoster.MeetsPrerequisite(draft,h,child))
                    return "可解锁" + EndlessRoster.Get(h).Cards[child] + routeNote;
            if (id == 23) return "落火间隔同时缩短 0.05 秒" + routeNote;
            if (EndlessRoster.OverlapWithAwaken(draft,h,k)) return "强化觉醒 · " + EndlessRoster.Get(h).Ultimates[route-1] + routeNote;
            int need = EndlessRoster.Prerequisite(h,k);
            if (need >= 0) return "配合" + (draft.CardLevel(h,need)>0 ? EndlessRoster.Get(h).Cards[need] :
                h == 5 && draft.CardLevel(h,7)>0 ? "分翎" : route>0 ? EndlessRoster.Get(h).Ultimates[route-1] : EndlessRoster.Get(h).Cards[need]) + "生效" + routeNote;
            return Conditions[h*6+k-3] + routeNote;
        }
    }
}
