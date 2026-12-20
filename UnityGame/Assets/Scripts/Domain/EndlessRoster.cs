using System;

namespace YanyiSandpan.Domain
{
    // 无尽演武 V1.0 固定十五将名册。名册只描述武将身份、牌名与文案，不保存席位；席位由对局决定。
    public sealed class EndlessHeroDef
    {
        public readonly int Index;
        public readonly string Id, Name, Role, Intro;
        public readonly string[] Cards, Details, Ultimates, Legends;
        public EndlessHeroDef(int index, string id, string name, string role, string intro, string[] cards, string[] details, string[] ultimates, string[] legends)
        { Index = index; Id = id; Name = name; Role = role; Intro = intro; Cards = cards; Details = details; Ultimates = ultimates; Legends = legends; }
    }

    public static class EndlessRoster
    {
        public const int MaxSeats = 5, MaxPool = 15, CardsPerHero = 9, StandardCount = MaxPool * CardsPerHero;
        public const int OpenCost = 100, RefreshCost = 20, CardCost = 100;
        public const int AwakenLevel = 6, MaxLevel = 15;
        public static readonly string[] Tags = {
            "横斩 · 续刀", "贯穿 · 快攻", "范围 · 持续", "群控 · 蓄怒", "冲骑 · 沿路",
            "远射 · 贯穿", "局部 · 拦截", "近战 · 群攻", "越线 · 反击", "单体 · 延爆",
            "群控 · 冰冻", "冲锋 · 携兵", "持续 · 跳传", "连击 · 跳袭", "收割 · 爆破" };
        public static readonly string[] Tactics = {
            "横扫队首，适合长队", "沿队首穿刺，适合直路", "路口铺火，密集时更强", "满怒自动吼，敌多蓄怒快", "逆路冲锋，间隔较长",
            "从阵位穿射，每三箭满弓", "圈内拦截预警与精锐", "半径175，敌近才旋击", "越过警戒线才会反击", "记录受击，稍后结算",
            "寒风叠霜，冻结后碎冰", "沿直线冲入密集敌群", "种火接力，适合相邻敌群", "逐站跳袭，敌远易断", "追击低血量敌人引发大爆" };
        private static readonly int[] groups = {0,0,1,2,0,0,3,3,3,4,2,0,1,4,4};
        public static int RoleGroup(int h) { return groups[h]; }
        public static bool CanLead(int h) { return h == 0 || h == 1 || h == 2 || h == 5 || h == 10 || h == 11; }
        public static readonly int[] SeatCosts = { 100, 100, 150, 200, 250 };
        public static readonly EndlessHeroDef[] Heroes = {
            new EndlessHeroDef(0,"guan_yu","关羽","刀势重斩","重刀横斩一列，斩获续刀引动龙震",
                new[]{"长虹","横江","磨锋","倒卷","过关","开山","余威","斩旗","不移"},
                new[]{"刀路向前延长一段","横斩范围拓宽","重斩威力提高三成","刀锋沿原路回斩一刀","一刀斩三人才续下一刀","重甲与敌将受伤加深","刀锋尽头再震一圈","对残血敌军伤害翻倍","首个命中的敌人多受八成伤害"},
                new[]{"青龙过关","单刀赴会"},new[]{"斩三续刀，六破龙震","锁敌双斩，刀气外放"}),
            new EndlessHeroDef(1,"zhao_yun","赵云","银枪穿阵","银枪直穿长队，返刺与折向连突",
                new[]{"银胆","展翼","疾风","回马枪","留影","探路","游龙","破围","逆鳞"},
                new[]{"枪路向前延长","穿刺范围拓宽","出枪间隔缩短","收枪后沿原路返刺","残影沿原线再补一枪","枪刺自动折向新目标","折点留下旋枪震荡","每穿两敌追加一次折向","返刺击中枪印大幅增伤"},
                new[]{"长坂回龙","七进七出"},new[]{"返刺击印，溅射邻敌","七段连突，收枪爆裂"}),
            new EndlessHeroDef(2,"zhou_yu","周瑜","连营火攻","提前布火，在路口截住援兵",
                new[]{"东风","余温","添薪","连营","封江","炉心","赤壁","燎原","引炬"},
                new[]{"落火半径扩大","火场多燃一段时间","灼烧威力提高三成","相邻火场连成火带","卷中敌兵持续减速","灼烧间隔缩短","落火瞬间迸发烈焰","火场熄灭时再度爆燃","额外留下第二处火种"},
                new[]{"烈火封江","赤壁鏖兵"},new[]{"火浪回卷，封江增伤","重叠增伤，焚尽爆燃"}),
            new EndlessHeroDef(3,"zhang_fei","张飞","聚兵怒吼","阵前聚怒，一声震吼收拢敌群",
                new[]{"壮胆","洪钟","虎啸","擒阵","碰撞","震脚","回音","裂地","催阵"},
                new[]{"蓄怒速度加快","吼圈范围扩大","怒吼伤害提高三成","吼时向心牵引周围敌军","被牵引敌军相互碰撞追加伤害","圈心追加第二次震击","延迟片刻再吼一次回音","震后留下持续震带","命中精锐时额外返怒"},
                new[]{"长坂当阳","声震九军"},new[]{"收新入圈者，按人数爆发","三声沿队尾传递，单敌最多两次"}),
            new EndlessHeroDef(4,"ma_chao","马超","铁骑逆冲","逆路冲骑，蹄印先行",
                new[]{"飞蹄","长驱","压阵","并辔","踏浪","援军","回辔","折戟","夹击"},
                new[]{"冲骑速度加快","冲锋路程延长","冲撞伤害提高三成","加开一道并行侧骑","沿冲路留下震地","延迟召来援军跟骑","冲至终点折返半程","终点破甲","从起点另派迎击骑"},
                new[]{"西凉铁骑","铁骑回环"},new[]{"首骑立旗，后骑穿旗唤双骑","整程折返，接应骑相遇震地"}),
            new EndlessHeroDef(5,"huang_zhong","黄忠","重箭穿队","重箭穿队，满弓覆盖全路",
                new[]{"开弓","铁镞","望楼","穿杨","逐日","蓄弦","连珠","分翎","归群"},
                new[]{"拉弓速度加快","箭伤提高三成","射程扩大","重箭多贯穿一人","对远端敌军增伤","满弓可蓄爆","连珠追射残血目标","左右散射两支副箭","副箭折向队首敌军"},
                new[]{"百步穿杨","万箭归心"},new[]{"满弓直线重箭，穿五爆开","满弓副箭回收队首，最多八支"}),
            new EndlessHeroDef(6,"zhang_liao","张辽","挂旗扇斩","挂旗择敌，扇斩伏击",
                new[]{"斥候","夺先","断后","袭营","破鼓","威名","移旗","分兵","乱阵"},
                new[]{"搜索范围扩大","挂旗周期缩短","扇斩伤害提高三成","旗落时伏击扇斩","重创蓄力与精锐","击破后立刻再挂旗","旗主倒下转旗他人","追加侧翼分兵袭击","末击扫向队首"},
                new[]{"威震逍遥津","八百破阵"},new[]{"旗主留伏兵，追袭无预警","再袭两名强敌，末击扫队首"}),
            new EndlessHeroDef(7,"dian_wei","典韦","近战狂意","近身狂意，双戟旋击",
                new[]{"虎卫","攒劲","铁腕","双戟","恶风","磨盘","死守","咬定","血战"},
                new[]{"近战圈扩大","狂意衰减延缓","戟伤提高三成","提前挥出副手双戟","戟风向外扩张","周期旋击周围敌军","少敌时保持狂意","连续命中挂撕伤","撕伤溅射邻近敌军"},
                new[]{"古之恶来","独守辕门"},new[]{"满层后主手八击旋转","满层锁强敌六连撕伤"}),
            new EndlessHeroDef(8,"xiahou_dun","夏侯惇","越线反击","越线蓄反，震波回潮",
                new[]{"前哨","余怒","铁肩","逆浪","列阵","反潮","藏锋","怒目","索敌"},
                new[]{"警戒带加宽","卸力后保留余怒","震击伤害提高三成","震波再向前延伸","越线留下盾影","追加一次回震","蓄力可提升震伤","标记强敌目标","追加一次追砸"},
                new[]{"刚烈回潮","独眼怒神"},new[]{"留盾反震，半伤回敬","上限九格，锁记名者三连重砸"}),
            new EndlessHeroDef(9,"sima_yi","司马懿","影印暗算","影印记录，结算暗伤",
                new[]{"鹰视","早谋","深算","借刀","合谋","收网","伏笔","迁印","连坐"},
                new[]{"影印选取范围扩大","影印周期缩短","暗击伤害提高三成","目标承受的其余直伤加权","多人命中同一目标加权","收网范围扩大","额外留下一处副印","宿主演灭后印记转移","副印引爆溅射"},
                new[]{"鹰顾狼视","十面埋伏"},new[]{"末秒印环转金，直伤双份计入","结算再引两处副印，各复制四成"}),
            new EndlessHeroDef(10,"guo_jia","郭嘉","寒风碎冰","寒风凝霜，碎冰成雷",
                new[]{"寒潮","凝露","寒针","冬营","白雾","封路","裂玉","雪崩","霜刃"},
                new[]{"寒风范围扩大","霜痕延长","碎冰伤害提高三成","霜冻区域驻留","白雾持续减速","提前解冻补一层霜","解冻附加冰裂纹","碎冰扩大一圈","霜刃穿透后排"},
                new[]{"千里冰封","碎玉惊雷"},new[]{"自然解冻送寒风，沿途加霜","逐圈碎冰，每三纹落一冰锥"}),
            new EndlessHeroDef(11,"sun_ce","孙策","冲阵携兵","直线冲阵，携兵撞击",
                new[]{"扬帆","虎步","铁舷","裹阵","迎头","急停","霸王枪","三叠","定鼎"},
                new[]{"冲阵距离加长","冲阵路径拓宽","落地伤害提高三成","冲锋携带沿途普通兵","携兵与落点敌军相撞增伤","终点急停震圈","锁定强敌单次突刺","连续三叠刺击强敌","重落范围扩大并破甲"},
                new[]{"横江破阵","江东小霸王"},new[]{"携兵与落点敌成对震击，最多三次","锁一人三刺再重落，目标倒下转最近精锐"}),
            new EndlessHeroDef(12,"lu_xun","陆逊","火种跳传","火种跳传，连营焚阵",
                new[]{"火引","飞星","续薪","接炬","择木","分灯","积薪","候风","焚阵"},
                new[]{"火种跳跃距离扩大","传火速度加快","火种持续时间延长","火种多跳一次","优先残血敌军","分出第二处副火","每跳额外叠加薪火","延迟引爆增伤","火种耗尽时炸裂"},
                new[]{"火烧连营","夷陵伏火"},new[]{"每三跳沿三宿主同时爆燃","三层薪火延迟双爆，可提前点火"}),
            new EndlessHeroDef(13,"gan_ning","甘宁","逐站跳袭","逐站跳袭，铃响连斩",
                new[]{"夜航","短兵","游侠","探营","百骑","夜渡","挂铃","回营","截江"},
                new[]{"跳袭距离扩大","突袭伤害提高三成","跳袭周期缩短","优先残血目标","每站蓄势增伤","增加一段远跳","沿途留下铜铃标记","终点折返再袭","返程横斩后队"},
                new[]{"百骑劫营","锦帆夜袭"},new[]{"每站为精锐蓄势，末站兑现","沿途留铃，返程连铃截后队"}),
            new EndlessHeroDef(14,"sun_shangxiang","孙尚香","残血爆破","爆弹选低血，残血大爆",
                new[]{"试射","火药","窥隙","弹跳","子母","逐兔","预热","齐发","重彩"},
                new[]{"装填速度加快","爆炸伤害提高三成","大爆血量阈值提高","炸弹命中后弹向近敌","分裂出两枚小弹","追射最低生命目标","预热带火签","双敌连发追加一弹火签","重叠爆炸追加冲击"},
                new[]{"枭姬连珠","一炮定音"},new[]{"首次大爆追三名残敌，单敌三弹合一","最多屯三签，一签引爆全场并二次震荡"})
        };

        public static EndlessHeroDef Get(int h)
        {
            if (h < 0 || h >= Heroes.Length) throw new ArgumentOutOfRangeException("h");
            return Heroes[h];
        }
        public static int IndexOf(string id)
        {
            for (int i = 0; i < Heroes.Length; i++) if (Heroes[i].Id == id) return i;
            return -1;
        }
        public static bool IsAction(int k) { return k >= 3 && k <= 8; }
        // 首抽与首次购买前重抽只保底这些无需前置、能直接看到动作变化的新招。
        private static readonly int[][] ActionWhitelist = {
            new[]{3,4,5,6,7,8}, new[]{3,4,5}, new[]{3,4,5,6,7,8}, new[]{3,5,6,7,8},
            new[]{3,4,5,6,7,8}, new[]{3,4,5,6,7}, new[]{3,4,5,6,7,8}, new[]{3,4,5,6,7},
            new[]{3,4,6,7,8}, new[]{3,4,5,6,7}, new[]{3,4,5,6,7,8}, new[]{3,4,5,6,7,8},
            new[]{3,4,5,6,8}, new[]{3,4,5,6,7}, new[]{3,4,5,6,8}
        };
        public static bool IsActionWhitelist(int h, int k)
        {
            if (h < 0 || h >= ActionWhitelist.Length || k < 0 || k >= 9) return false;
            int[] cards = ActionWhitelist[h];
            for (int i = 0; i < cards.Length; i++) if (cards[i] == k) return true;
            return false;
        }
        public static int Prerequisite(int h, int k)
        {
            switch (h)
            {
                case 1: if (k == 6 || k == 7) return 5; if (k == 8) return 3; break;
                case 3: if (k == 4) return 3; break;
                case 5: if (k == 8) return 6; break;
                case 7: if (k == 8) return 7; break;
                case 8: if (k == 5) return 4; break;
                case 9: if (k == 8) return 6; break;
                case 12: if (k == 7) return 6; break;
                case 13: if (k == 8) return 7; break;
                case 14: if (k == 7) return 6; break;
            }
            return -1;
        }
        // 前置与觉醒提供的动作分开判断：觉醒可补齐张飞碰撞、黄忠归群等前置，但不会免费加阶。
        public static bool MeetsPrerequisite(EndlessDraft d, int h, int k)
        {
            if (d != null && d.RulesVersion < 2) return MeetsLegacyPrerequisite(d, h, k);
            int need = Prerequisite(h, k);
            if (need < 0) return true;
            if (d == null) return false;
            if (d.CardLevel(h, need) > 0) return true;
            switch (h)
            {
                case 1:
                    if (k == 6 || k == 7) return d.Awaken[h] == 2;
                    if (k == 8) return d.Awaken[h] == 1;
                    break;
                case 3: if (k == 4) return d.Awaken[h] == 1; break;
                case 5: if (k == 8) return d.CardLevel(h, 7) > 0 || d.Awaken[h] == 2; break;
                case 7: if (k == 8) return d.Awaken[h] == 2; break;
                case 8: if (k == 5) return d.Awaken[h] == 1; break;
                case 9: if (k == 8) return d.Awaken[h] == 2; break;
                case 12: if (k == 7) return d.Awaken[h] == 2; break;
                case 13: if (k == 8) return d.Awaken[h] == 2; break;
                case 14: if (k == 7) return d.Awaken[h] == 2; break;
            }
            return false;
        }
        private static bool MeetsLegacyPrerequisite(EndlessDraft d, int h, int k)
        {
            int need = -1;
            switch (h)
            {
                case 3: if (k == 4) need = 3; break;
                case 5: if (k == 8) need = 6; break;
                case 7: if (k == 8) need = 7; break;
                case 8: if (k == 5) need = 4; break;
                case 9: if (k == 8) need = 6; break;
                case 12: if (k == 7) need = 6; break;
                case 13: if (k == 8) need = 7; break;
                case 14: if (k == 7) need = 6; break;
            }
            if (need < 0) return true;
            if (d.CardLevel(h, need) > 0) return true;
            switch (h)
            {
                case 3: return k == 4 && d.Awaken[h] == 1;
                case 5: return k == 8 && d.Awaken[h] == 2;
                case 7: return k == 8 && d.Awaken[h] == 2;
                case 8: return k == 5 && d.Awaken[h] == 1;
                case 9: return k == 8 && d.Awaken[h] == 2;
                case 12: return k == 7 && d.Awaken[h] == 2;
                case 13: return k == 8 && d.Awaken[h] == 2;
                case 14: return k == 7 && d.Awaken[h] == 2;
            }
            return false;
        }
        // 只有觉醒已经提供同一动作时才标记重叠；单纯补齐前置不算重叠。
        private static string OverlapText(int h, int k, int awaken)
        {
            if (awaken <= 0) return "";
            if (h == 0 && k == 4 && awaken == 1) return "（青龙过关已含三破续刀，改为提高续刀威力）";
            if (h == 1 && k == 3 && awaken == 1) return "（长坂回龙已含返刺，改为提高返刺威力）";
            if (h == 3 && k == 3 && awaken == 1) return "（长坂当阳已含收拢，改为扩大第二次收拢范围）";
            if (h == 3 && k == 6 && (awaken == 1 || awaken == 2)) return awaken == 1 ? "（长坂当阳已含延迟吼，改为末响后补弱震）" : "（声震九军已含回声，改为末声后补弱震）";
            if (h == 4 && k == 6 && awaken == 2) return "（铁骑回环已含整程返骑，改为提高返骑伤害）";
            if (h == 4 && k == 8 && awaken == 2) return "（铁骑回环已含接应，改为扩大相遇震圈）";
            if (h == 5 && k == 3 && awaken == 1) return "（百步穿杨已含穿透，改为扩大穿透后的爆发范围）";
            if (h == 5 && k == 8 && awaken == 2) return "（万箭归心已含折向，改为减轻同目标衰减）";
            if (h == 6 && k == 3 && awaken == 1) return "（威震逍遥津已含伏兵，独立伏击不再触发额外伏兵）";
            if (h == 6 && k == 7 && awaken == 2) return "（八百破阵已含侧袭，改为扩大侧斩宽度）";
            if (h == 6 && k == 8 && awaken == 2) return "（八百破阵已含末击扫尾，改为扩大扫尾范围）";
            if (h == 7 && k == 5 && awaken == 1) return "（古之恶来已含旋转，改为强化旋转末击）";
            if (h == 7 && k == 7 && awaken == 2) return "（独守辕门已含撕伤，改为增加撕伤）";
            if (h == 8 && k == 4 && awaken == 1) return "（刚烈回潮已含盾影，改为延长盾影）";
            if (h == 8 && k == 7 && awaken == 2) return "（独眼怒神已含锁敌，改为让首砸破甲）";
            if (h == 8 && k == 8 && awaken == 2) return "（独眼怒神已含追砸，改为追加一次余震）";
            if (h == 9 && k == 6 && awaken == 2) return "（十面埋伏已含副印，改为增加副印半径）";
            if (h == 10 && k == 6 && awaken == 2) return "（碎玉惊雷已含基础裂纹，改为再加一纹）";
            if (h == 11 && k == 4 && awaken == 1) return "（横江破阵已含携兵碰撞，改为提高碰撞伤害）";
            if (h == 11 && k == 7 && awaken == 2) return "（江东小霸王已含三刺，改为第三刺追加冲击）";
            if (h == 11 && k == 8 && awaken == 2) return "（江东小霸王已含重落，改为扩大重落范围）";
            if (h == 12 && k == 6 && awaken == 2) return "（夷陵伏火已含薪火，改为首跳额外加薪）";
            if (h == 13 && k == 4 && awaken == 1) return "（百骑劫营已含蓄势，改为提高每层收益）";
            if (h == 13 && k == 6 && awaken == 2) return "（锦帆夜袭已含留铃，改为延长截击线）";
            if (h == 13 && k == 7 && awaken == 2) return "（锦帆夜袭已含返程，改为强化起点末击）";
            if (h == 13 && k == 8 && awaken == 2) return "（锦帆夜袭已含截击，改为强化截击线）";
            if (h == 14 && k == 6 && awaken == 2) return "（一炮定音已含火签，改为扩大首签）";
            if (h == 14 && k == 7 && awaken == 2) return "（一炮定音已含合爆，不追加齐发弹，改为加强合爆）";
            if (h == 14 && k == 8 && awaken == 2) return "（一炮定音已含二次震荡，改为扩大重彩震圈）";
            return "";
        }
        public static bool OverlapWithAwaken(EndlessDraft d, int h, int k)
        {
            if (d == null || h < 0 || h >= Heroes.Length || d.Awaken[h] == 0) return false;
            return OverlapText(h, k, d.Awaken[h]).Length > 0;
        }
        public static int CardId(int h, int k) { return h * CardsPerHero + k; }
        public static int HeroOf(int id) { return id / CardsPerHero; }
        public static int SlotOf(int id) { return id % CardsPerHero; }
        public static string CardName(int id) { var h = Get(HeroOf(id)); return h.Name + " · " + h.Cards[SlotOf(id)]; }
        public static string CardDetail(EndlessDraft d, int id)
        {
            int h = HeroOf(id), k = SlotOf(id);
            string extra = d == null ? "" : OverlapText(h, k, d.Awaken[h]);
            return Get(h).Details[k] + extra;
        }
    }
}
