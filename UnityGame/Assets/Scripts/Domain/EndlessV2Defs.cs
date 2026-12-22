using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum EndlessV2Quality { BasicSkill = 0, Common = 1, Rare = 2, Precious = 3, Mythic = 4 }

    public enum V2HeroSpecialty { BossKiller = 0, WaveClear = 1, AllRounder = 2 }

    public enum EndlessV2StatKind
    {
        None = 0, AttackPct = 1, AttackSpeedPct = 2, CritRatePct = 3, CritDamagePct = 4,
        AreaPct = 5, CooldownReducePct = 6, BossEliteDamagePct = 7, ArmorPenPct = 8,
        CritAndCritDmg = 9, SpeedAndArea = 10, RouteSpecialA = 11, RouteSpecialB = 12,
        MythicThunderOnCrit = 13, MythicEchoUltEvery3 = 14, MythicExecuteAndCdr = 15,
        MythicTeamAura = 16, MythicRouteApex = 17, ArmorPenAndBossPct = 18, MythicDragonSlayer = 19
    }

    public sealed class V2BasicSkillDef
    {
        public readonly int HeroId, SkillSlot;
        public readonly string Key, Name, ActionTag, PlainDesc;

        public V2BasicSkillDef(int heroId, int skillSlot, string key, string name, string actionTag, string plainDesc)
        {
            HeroId = heroId; SkillSlot = skillSlot; Key = key; Name = name; ActionTag = actionTag; PlainDesc = plainDesc;
        }
    }

    public sealed class V2CardAffixDef
    {
        public readonly int AffixId;
        public readonly EndlessV2Quality Quality;
        public readonly EndlessV2StatKind Kind;
        public readonly string Name, ActionTag, PlainDesc;
        public readonly float ValueA, ValueB;
        public readonly int HeroFilter, RouteFilter; // -1 表示通用；>=0 限定武将与觉醒路(1/2)

        public V2CardAffixDef(int affixId, EndlessV2Quality quality, EndlessV2StatKind kind, string name,
            string actionTag, string plainDesc, float valueA, float valueB, int heroFilter, int routeFilter)
        {
            AffixId = affixId; Quality = quality; Kind = kind; Name = name; ActionTag = actionTag; PlainDesc = plainDesc;
            ValueA = valueA; ValueB = valueB; HeroFilter = heroFilter; RouteFilter = routeFilter;
        }
    }

    public sealed class V2Offer
    {
        public int SlotIndex;       // 0..2
        public int HeroId;          // 0..14
        public bool IsBasicSkill;
        public int SkillSlot;       // 0..5
        public int AffixId;         // >=0 when !IsBasicSkill
        public EndlessV2Quality Quality;
        public string Title, ActionTag, Description, BonusText;
        public bool Locked;

        public V2Offer Clone()
        {
            return new V2Offer
            {
                SlotIndex = SlotIndex, HeroId = HeroId, IsBasicSkill = IsBasicSkill,
                SkillSlot = SkillSlot, AffixId = AffixId, Quality = Quality,
                Title = Title, ActionTag = ActionTag, Description = Description, BonusText = BonusText, Locked = Locked
            };
        }
    }

    public static class EndlessV2Defs
    {
        public const int BasicSkillsPerHero = 6;
        public const int BasicPickCap = 3;
        public const float MinAttackInterval = 0.32f;
        public const float MinCooldownMul = 0.40f;
        public const float MaxAreaScale = 2.20f;
        public const float BaseCritRate = 0.05f;
        public const float BaseCritMultiplier = 1.65f;
        public const float CritOverflowToDmgRatio = 1.50f;
        public const float WaveRestSeconds = 2.20f;
        public const int MaxFreeRefreshes = 2;
        public const int PityGoldThreshold = 5;
        public const int PityRedThreshold = 15;
        public const int PityGoldThresholdRc2 = 7;
        public const int PityRedThresholdRc2 = 24;
        public const int PityGoldThresholdRc4 = 6;
        public const int PityRedThresholdRc4 = 18;
        public const int MaxMythicPerRoundRc2 = 1;
        public const int MaxPreciousPerRoundRc2 = 2;

        // Phase 1 垂直切片默认候选池：关羽(0)、黄忠(5)、周瑜(2)
        public static readonly int[] Phase1TrioPool = { 0, 5, 2 };

        // 0 阶稳重攻速表（索引 0..14 对应 EndlessRoster.Heroes）
        public static readonly float[] BaseInterval = {
            1.65f, 1.45f, 1.80f, 1.70f, 1.60f,
            1.55f, 1.55f, 1.40f, 1.75f, 1.65f,
            1.75f, 1.65f, 1.65f, 1.45f, 1.60f
        };

        // true = 突阵近战(9将)，false = 阵位远策(6将)
        public static readonly bool[] IsFrontlineDash = {
            true, true, false, true, true,
            false, true, true, true, false,
            false, true, false, true, false
        };

        // 15 将战场定位：破将强(黄忠5/张辽6/典韦7/司马懿9/孙策11/孙尚香14)、清兵强(周瑜2/张飞3/马超4/郭嘉10/陆逊12)、全能双修(关羽0/赵云1/夏侯惇8/甘宁13)
        public static readonly V2HeroSpecialty[] HeroSpecialty = {
            V2HeroSpecialty.AllRounder, V2HeroSpecialty.AllRounder, V2HeroSpecialty.WaveClear, V2HeroSpecialty.WaveClear, V2HeroSpecialty.WaveClear,
            V2HeroSpecialty.BossKiller, V2HeroSpecialty.BossKiller, V2HeroSpecialty.BossKiller, V2HeroSpecialty.AllRounder, V2HeroSpecialty.BossKiller,
            V2HeroSpecialty.WaveClear, V2HeroSpecialty.BossKiller, V2HeroSpecialty.WaveClear, V2HeroSpecialty.AllRounder, V2HeroSpecialty.BossKiller
        };

        public const float BossKillerBonusPct = 0.35f;
        public const float BossKillerArmorPenPct = 0.15f;
        public const float BossKillerBonusPctRc5 = 0.55f;
        public const float BossKillerArmorPenPctRc5 = 0.35f;
        public const float BossKillerShatterRatio = 0.015f;
        public const float BossKillerShatterCooldown = 1.20f;
        public const float DragonSlayerMaxHpRatio = 0.03f;
        public const float DragonSlayerCooldown = 0.80f;

        public static float RoleBasePowerMul(int heroId, int awakenRoute)
        {
            if (heroId < 0 || heroId >= HeroSpecialty.Length) return 1.0f;
            switch (HeroSpecialty[heroId])
            {
                case V2HeroSpecialty.BossKiller: return 2.80f;
                case V2HeroSpecialty.WaveClear: return 0.65f;
                default: return awakenRoute == 2 ? 2.35f : 1.25f;
            }
        }

        public static float RolePower(int heroId, int route, int revision, bool primaryMob)
        {
            if (revision >= EndlessDraft.V2CombatRevisionRc6)
            {
                if (HeroSpecialty[heroId] == V2HeroSpecialty.WaveClear) return .72f;
                if (primaryMob && HeroSpecialty[heroId] == V2HeroSpecialty.BossKiller) return 3.50f;
            }
            return RoleBasePowerMul(heroId,route);
        }

        public static string SpecialtyTag(int heroId)
        {
            if (heroId < 0 || heroId >= HeroSpecialty.Length) return "";
            switch (HeroSpecialty[heroId])
            {
                case V2HeroSpecialty.BossKiller: return "【破将强】";
                case V2HeroSpecialty.WaveClear: return "【清兵强】";
                default: return "【全能双修】";
            }
        }

        public static string SpecialtyExplain(int heroId)
        {
            if (heroId < 0 || heroId >= HeroSpecialty.Length) return "";
            switch (HeroSpecialty[heroId])
            {
                case V2HeroSpecialty.BossKiller: return "超高单发(群攻4.3倍)锁杀敌将\n对Boss×1.55 · 35%破甲 · 1.5%碎伤";
                case V2HeroSpecialty.WaveClear: return "宽幅群攻清兵主力\n擅长压制绵延百人兵海";
                default: return "清兵攻坚兼备；选乙路觉醒\n升为2.35×单发并获锁头破将";
            }
        }

        // 15 将 V2 专属招募提示（严格匹配全员前线可达）
        public static readonly string[] V2RecruitAdvice = {
            "全路前排重刀横扫，乙路觉醒转攻坚破将",
            "长枪贯穿前排敌群，乙路连突专克强敌",
            "火球留场持续焚烧，兵海越密清场越快",
            "前线敌多自动蓄怒，满怒震吼聚怪压制",
            "每 3 击召西凉铁骑，沿路冲锋碾压兵潮",
            "全路贯通狙杀重箭，天生破甲专克敌将",
            "优先插旗锁杀敌将，破甲爆发定点斩首",
            "前线敌密速叠狂意，双戟重劈专破敌将",
            "前线自动立盾警戒，敌军越线即反震清排",
            "给强敌套紫金法印，累计全队伤害后引爆",
            "寒风叠满 3 层即冻结，控住高压兵海与快骑",
            "霸王枪冲阵推聚敌群，天生破甲强杀敌将",
            "火种在敌群连续弹跳，兵海密集伤害成倍增",
            "高速水影多段跳斩，乙路觉醒兼顾破将斩杀",
            "自动锁定低血量目标，天生破将擅长收割强敌"
        };

        // 15 将 × 2 路 V2 觉醒流派短标与真实机制说明
        public static readonly string[,] V2AwakenFocus = {
            { "群战横扫", "转职【破将强】" },
            { "游龙清阵", "转职【破将强】" },
            { "封江控场", "赤壁焚爆" },
            { "当阳重震", "声震破阵" },
            { "西凉冲阵", "铁骑强突" },
            { "穿杨狙将", "万箭清场" },
            { "逍遥斩首", "八百破阵" },
            { "恶来巨旋", "辕门死斗" },
            { "刚烈清波", "转职【破将强】" },
            { "鹰顾重爆", "十面法阵" },
            { "千里冰控", "碎玉惊雷" },
            { "横江推阵", "霸王破将" },
            { "连营火海", "夷陵爆燃" },
            { "百骑突杀", "转职【破将强】" },
            { "连珠收割", "一炮定音" }
        };

        public static readonly string[,] V2AwakenDesc = {
            { "每3击大范围青龙横斩（135%威力，175宽幅），清扫前排", "转破将(2.35×)：锁将×1.55、破甲35%、碎伤1.5%；每3击猛斩180%" },
            { "每3击释放长坂回龙枪芒，穿透打击3名敌军（135%威力）", "转破将(2.35×)：锁将×1.55、破甲35%、碎伤1.5%；每3击4连突155%" },
            { "每3击烈火封江（125%威力），令敌群减速50%达2秒", "每3击引爆赤壁鏖兵（150%威力），大幅拔高火场爆发" },
            { "每3击轰出当阳虎啸（155%威力），大范围狠压兵海", "每3击释放连环九军声波（140%威力），远近全覆盖震伤" },
            { "每3击召西凉铁骑冲杀（145%威力，210宽幅），碾碎兵海", "每3击铁骑回环重冲（160%威力），击穿精锐盾阵" },
            { "每3箭射出穿杨金箭（175%威力，贯通5敌），专杀敌将", "每3箭降下万箭归心（125%威力，覆盖8敌），强力清兵" },
            { "每3击双段突袭锁定强敌（175%威力），极致点杀敌将", "每3击连续穿袭3名强敌（150%威力），应对多精锐并进" },
            { "每3击挥出赤金旋风（145%威力），兼顾清场与破将", "每3击锁定最强敌将狂劈（165%威力），拉满单体破将" },
            { "每3击推出赤红震波（138%威力，195宽幅），稳守前线", "转破将(2.35×)：锁将×1.55、破甲35%、碎伤1.5%；每3击重砸165%" },
            { "法印记伤1.5倍且引爆+45%；每3击收网（190%威力）", "每3击引爆广域八卦法阵（155%威力），强化群体暗伤" },
            { "每3击掀起200宽幅寒潮（130%），减速75%控1.8秒", "每3击降下碎玉雷冰（150%威力），强化冰冻目标输出" },
            { "每3击宽幅冲锋震爆（150%威力），碾扫兵海与盾阵", "每3击打出霸王绝杀（175%威力），轰杀重甲敌将" },
            { "每3击200宽幅火烧连营（140%威力），大面积焚尽兵潮", "每3击引爆夷陵伏火（155%威力），强化精锐敌将伤害" },
            { "每3击蓄势直斩最强敌将（175%高伤），专注定点斩首", "转破将(2.35×)：锁将×1.55、破甲35%、碎伤1.5%；每3击夜袭150%" },
            { "每3击轰出220超宽核爆（150%威力），速清残血兵海", "每3击发射定音重炮（185%威力），专轰敌将与精锐" }
        };

        public static bool HasInnateBossKiller(int heroId, int awakenRoute)
        {
            if (heroId < 0 || heroId >= HeroSpecialty.Length) return false;
            if (HeroSpecialty[heroId] == V2HeroSpecialty.BossKiller) return true;
            return HeroSpecialty[heroId] == V2HeroSpecialty.AllRounder && awakenRoute == 2;
        }

        // 5 阶军帐品阶概率表 [tier 0..4, {Common, Rare, Precious, Mythic}]（rev=1..3 百分比）
        public static readonly int[,] ShopTierWeights = {
            { 62, 28,  9, 1 },
            { 52, 33, 13, 2 },
            { 44, 35, 17, 4 },
            { 36, 36, 22, 6 },
            { 28, 36, 27, 9 }
        };

        // 5 阶军帐品阶概率表 [tier 0..4, {Common, Rare, Precious, Mythic}]（rev>=4 千分比，防金红泛滥）
        public static readonly int[,] ShopTierWeightsRc2 = {
            { 720, 230,  45,  5 },
            { 640, 280,  70, 10 },
            { 560, 320, 100, 20 },
            { 480, 360, 130, 30 },
            { 420, 380, 160, 40 }
        };

        // 5 阶军帐品阶概率表 [tier 0..4, {Common, Rare, Precious, Mythic}]（rev>=6 方案 A 平缓微升千分比）
        public static readonly int[,] ShopTierWeightsRc4 = {
            { 580, 300, 100, 20 },
            { 550, 310, 115, 25 },
            { 520, 320, 130, 30 },
            { 490, 330, 145, 35 },
            { 460, 340, 160, 40 }
        };

        public static readonly int[] StudyPriceTiers = { 100, 140, 190, 250, 300 };
        public static readonly int[] StudyPriceTiersP15 = { 100, 150, 220, 300, 380 };
        public static readonly int[] StudyPriceTiersRc2 = { 100, 160, 240, 330, 420 };
        public static readonly int[] StudyPriceTiersRc6 = { 100, 140, 180, 210, 230 };
        public static readonly int[] StudyPriceTiersRc3 = { 100, 140, 190, 240, 280 };

        public static int GetShopWeightPerMille(int tierIdx, int qualityIdx, int combatRevision)
        {
            int t = tierIdx < 0 ? 0 : (tierIdx > 4 ? 4 : tierIdx);
            int q = qualityIdx < 0 ? 0 : (qualityIdx > 3 ? 3 : qualityIdx);
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc4) return ShopTierWeightsRc4[t, q];
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc2) return ShopTierWeightsRc2[t, q];
            return ShopTierWeights[t, q] * 10;
        }

        public static void GetBasicQualityBonus(EndlessV2Quality q, out float atkPct, out float speedPct, out float critRatePct)
        {
            atkPct = 0f; speedPct = 0f; critRatePct = 0f;
            if (q == EndlessV2Quality.Rare) { atkPct = 0.12f; }
            else if (q == EndlessV2Quality.Precious) { atkPct = 0.24f; speedPct = 0.12f; }
            else if (q == EndlessV2Quality.Mythic) { atkPct = 0.38f; speedPct = 0.18f; critRatePct = 0.10f; }
        }

        public static string BasicQualityBonusText(EndlessV2Quality q)
        {
            if (q == EndlessV2Quality.Rare) return "稀有加成：攻击 +12%";
            if (q == EndlessV2Quality.Precious) return "珍贵加成：攻击 +24% · 攻速 +12%";
            if (q == EndlessV2Quality.Mythic) return "绝世加成：攻击 +38% · 攻速 +18% · 暴击 +10%";
            return "";
        }
        public static readonly int[] PaidRefreshSteps = { 20, 40, 60, 80 };
        public static readonly float[] LaneOffsets = { -28f, -9f, 9f, 28f };

        public static readonly V2BasicSkillDef[][] BasicSkills = BuildBasicSkills();
        public static readonly V2CardAffixDef[] Affixes = BuildAffixes();

        public static string QualityName(EndlessV2Quality q)
        {
            switch (q)
            {
                case EndlessV2Quality.BasicSkill: return "立招";
                case EndlessV2Quality.Common: return "普通";
                case EndlessV2Quality.Rare: return "稀有";
                case EndlessV2Quality.Precious: return "珍贵";
                case EndlessV2Quality.Mythic: return "绝世";
                default: return "";
            }
        }

        public static V2CardAffixDef FindAffix(int affixId)
        {
            for (int i = 0; i < Affixes.Length; i++)
                if (Affixes[i].AffixId == affixId) return Affixes[i];
            return null;
        }

        public static int WaveRewardGold(int clearedWave, bool zeroLeak)
        {
            return WaveRewardGold(clearedWave, zeroLeak, EndlessDraft.V2CombatRevisionP1);
        }

        public static int WaveRewardGold(int clearedWave, bool zeroLeak, int combatRevision)
        {
            int baseGold;
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc6)
                baseGold = Math.Min(180, 28 + 3 * clearedWave + 2 * Math.Max(0, clearedWave - 18));
            else if (combatRevision >= EndlessDraft.V2CombatRevisionRc5)
                baseGold = Math.Min(115, 28 + (int)Math.Round(clearedWave * 3.0, MidpointRounding.AwayFromZero));
            else if (combatRevision >= EndlessDraft.V2CombatRevisionRc4)
                baseGold = Math.Min(105, 24 + (int)Math.Round(clearedWave * 2.7, MidpointRounding.AwayFromZero));
            else if (combatRevision >= EndlessDraft.V2CombatRevisionRc3)
                baseGold = Math.Min(105, 22 + (int)Math.Round(clearedWave * 2.8, MidpointRounding.AwayFromZero));
            else if (combatRevision >= EndlessDraft.V2CombatRevisionRc2)
                baseGold = Math.Min(75, 16 + (int)Math.Round(clearedWave * 1.8, MidpointRounding.AwayFromZero));
            else if (combatRevision >= EndlessDraft.V2CombatRevisionP15)
                baseGold = Math.Min(100, 20 + (int)Math.Round(clearedWave * 2.5, MidpointRounding.AwayFromZero));
            else
                baseGold = Math.Min(150, 30 + clearedWave * 4);
            if (!zeroLeak) return baseGold;
            return (int)Math.Round(baseGold * 1.2, MidpointRounding.AwayFromZero);
        }

        public static bool IsPhase1Hero(int heroId)
        {
            for (int i = 0; i < Phase1TrioPool.Length; i++)
                if (Phase1TrioPool[i] == heroId) return true;
            return false;
        }

        private static V2BasicSkillDef[][] BuildBasicSkills()
        {
            return new V2BasicSkillDef[][]
            {
                // 0: 关羽
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(0, 0, "v2.guan.back", "回马反劈", "多劈一刀", "横劈后原路反手补第二道青刀光"),
                    new V2BasicSkillDef(0, 1, "v2.guan.wide", "巨刃横江", "巨型刀光", "刀光宽长暴涨50%铺满整条道路"),
                    new V2BasicSkillDef(0, 2, "v2.guan.wave", "刀气纵贯", "飞出刀波", "向前射出金色月牙刀波切穿后排"),
                    new V2BasicSkillDef(0, 3, "v2.guan.quake", "斩地余震", "落地裂震", "落刀点炸碎石震波震退周围敌兵"),
                    new V2BasicSkillDef(0, 4, "v2.guan.thunder", "破阵青雷", "天劈青雷", "命中精锐敌将头顶劈下破甲青雷"),
                    new V2BasicSkillDef(0, 5, "v2.guan.exec_chain", "斩杀连刀", "斩杀瞬连", "劈死敌人立刻闪影高速补砍一刀")
                },
                // 1: 赵云
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(1, 0, "v2.zhao.return", "回马一枪", "原路返刺", "收枪立刻原路拉出第二道枪芒"),
                    new V2BasicSkillDef(1, 1, "v2.zhao.twin", "残影重枪", "分身双枪", "分出银白虚影同步刺出并排双枪"),
                    new V2BasicSkillDef(1, 2, "v2.zhao.turn", "游龙折突", "拐弯二突", "穿敌后折向二段突刺并炸枪花"),
                    new V2BasicSkillDef(1, 3, "v2.zhao.vortex", "旋枪龙卷", "枪尖旋风", "枪刺终点卷起银蓝旋风吸扯小兵"),
                    new V2BasicSkillDef(1, 4, "v2.zhao.thunder", "穿心雷枪", "粗壮雷枪", "每三枪化粗大雷枪贯穿整列敌军"),
                    new V2BasicSkillDef(1, 5, "v2.zhao.armor", "破甲亮枪", "碎甲金星", "戳精锐敌将爆碎甲金星并破甲")
                },
                // 2: 周瑜
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(2, 0, "v2.zhou.blast", "落火炸裂", "落地先爆", "火球落地先炸一圈炽白烈焰冲击"),
                    new V2BasicSkillDef(2, 1, "v2.zhou.link", "连营火带", "火区相连", "两片火场之间自动燃起火焰通道"),
                    new V2BasicSkillDef(2, 2, "v2.zhou.twin", "双火齐投", "一次两火", "抬手同时扔出两团大火球覆前后"),
                    new V2BasicSkillDef(2, 3, "v2.zhou.wave", "封江火浪", "减速火圈", "火场每1.5秒涌出一圈减速火浪"),
                    new V2BasicSkillDef(2, 4, "v2.zhou.burnout", "熄灭大爆", "焚尽爆燃", "火场燃尽剧烈爆燃喷射四周火星"),
                    new V2BasicSkillDef(2, 5, "v2.zhou.phoenix", "火凤巡江", "召唤火凤", "投火召唤赤焰火凤沿路低飞穿烧")
                },
                // 3: 张飞
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(3, 0, "v2.zhang.pull", "咆哮聚敌", "气浪聚怪", "怒吼向心红气浪猛拽周围敌兵"),
                    new V2BasicSkillDef(3, 1, "v2.zhang.collide", "猛撞崩飞", "互撞火花", "被拽到一起的敌兵互撞爆火花"),
                    new V2BasicSkillDef(3, 2, "v2.zhang.stomp", "踏地双震", "重踏二波", "吼完重踏再震一圈更大裂地波"),
                    new V2BasicSkillDef(3, 3, "v2.zhang.echo", "回声连吼", "延迟再吼", "0.6秒后原地再爆第二声金怒吼"),
                    new V2BasicSkillDef(3, 4, "v2.zhang.rift", "碎岩震带", "裂地减速", "吼过路面留赤红碎石带减速灼伤"),
                    new V2BasicSkillDef(3, 5, "v2.zhang.sweep", "狂矛横扫", "大弧矛光", "吼完甩出一记超大血红丈八矛光")
                },
                // 4: 马超
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(4, 0, "v2.ma.twin", "双骑并驱", "双马并冲", "冲骑多出1匹银骑并排碾满宽路"),
                    new V2BasicSkillDef(4, 1, "v2.ma.hoof", "铁蹄震地", "沿路震环", "战马冲过路面踩出金色震波环"),
                    new V2BasicSkillDef(4, 2, "v2.ma.reinforce", "援骑连冲", "跟骑接力", "主骑冲完再冲2匹援骑接力碾压"),
                    new V2BasicSkillDef(4, 3, "v2.ma.turn", "回马折冲", "调头返碾", "冲至终点调头反向再碾半程道路"),
                    new V2BasicSkillDef(4, 4, "v2.ma.lance", "枪挑重甲", "扬枪破甲", "撞精锐敌将扬枪猛挑炸破甲爆光"),
                    new V2BasicSkillDef(4, 5, "v2.ma.pincer", "前后夹击", "双向对冲", "起终点各出一骑相向对冲交汇爆")
                },
                // 5: 黄忠
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(5, 0, "v2.huang.pierce", "穿杨重矢", "粗金穿箭", "箭矢变粗发金光多贯穿2名敌兵"),
                    new V2BasicSkillDef(5, 1, "v2.huang.triple", "三箭齐发", "扇形三箭", "一次拉弓扇形射出3支箭铺箭幕"),
                    new V2BasicSkillDef(5, 2, "v2.huang.double", "连珠速射", "快速二连", "射主箭后紧补1支高速追箭"),
                    new V2BasicSkillDef(5, 3, "v2.huang.firebomb", "爆裂火箭", "落点爆火", "重箭终点炸开火药烈焰溅射周围"),
                    new V2BasicSkillDef(5, 4, "v2.huang.boomerang", "折返飞翎", "副箭拐弯", "副箭飞过后拐弯折回再扎队首"),
                    new V2BasicSkillDef(5, 5, "v2.huang.rain", "天降箭雨", "满弓箭雨", "每三箭满弓在目标区降密集箭雨")
                },
                // 6: 张辽
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(6, 0, "v2.liao.flag", "落旗伏击", "插旗即斩", "大旗插强敌头顶先爆紫光扇斩"),
                    new V2BasicSkillDef(6, 1, "v2.liao.stun", "破鼓震眩", "碎钟眩晕", "斩中精锐敌将炸金钟并短暂眩晕"),
                    new V2BasicSkillDef(6, 2, "v2.liao.relay", "连旗追杀", "死后飞旗", "旗主死后大旗飞插下一人再斩"),
                    new V2BasicSkillDef(6, 3, "v2.liao.wings", "双翼突袭", "影兵合斩", "正斩时左右闪出影兵交叉合斩"),
                    new V2BasicSkillDef(6, 4, "v2.liao.sweep", "月牙扫尾", "扇形刀浪", "收招向队首甩巨型紫月刀浪"),
                    new V2BasicSkillDef(6, 5, "v2.liao.darts", "暗影镖雨", "先甩三镖", "现身前从阵位先甩3枚减速紫镖")
                },
                // 7: 典韦
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(7, 0, "v2.dian.twin", "双戟连舞", "双戟快砍", "左右双戟交替狂劈刀光翻倍"),
                    new V2BasicSkillDef(7, 1, "v2.dian.spin", "狂风巨旋", "大陀螺旋", "每4挥化金红双戟大陀螺旋扫"),
                    new V2BasicSkillDef(7, 2, "v2.dian.throw", "飞戟投掷", "回旋飞戟", "挥砍甩出2把回旋铁戟飞穿回手"),
                    new V2BasicSkillDef(7, 3, "v2.dian.aura", "恶风扩刃", "气浪外扩", "每次挥戟喷赤金气浪范围外扩"),
                    new V2BasicSkillDef(7, 4, "v2.dian.bleed", "撕裂血爆", "连击血花", "连击炸赤红血爆溅射周围3敌"),
                    new V2BasicSkillDef(7, 5, "v2.dian.slam", "铁躯砸地", "起手震僵", "冲入敌群起手砸地将前排震僵直")
                },
                // 8: 夏侯惇
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(8, 0, "v2.xiahou.shield", "巨盾留影", "留盾阻敌", "反击后前线立红光巨盾减速撞敌"),
                    new V2BasicSkillDef(8, 1, "v2.xiahou.longwave", "千里逆浪", "加长震波", "赤红震波向前延伸翻倍推扫直道"),
                    new V2BasicSkillDef(8, 2, "v2.xiahou.echo", "双重回潮", "补第二波", "首波后0.5秒再补宽幅赤红震波"),
                    new V2BasicSkillDef(8, 3, "v2.xiahou.hammer", "怒目重锤", "跃起砸锤", "跃起向最肉强敌砸金红裂地锤"),
                    new V2BasicSkillDef(8, 4, "v2.xiahou.spikes", "刚烈地刺", "越线冒刺", "敌踩前线警戒线冒一排赤红地刺"),
                    new V2BasicSkillDef(8, 5, "v2.xiahou.ram", "烈焰盾冲", "火盾撞退", "举火盾冲撞将路径小兵向后撞退")
                },
                // 9: 司马懿
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(9, 0, "v2.sima.twin", "双印齐落", "同时双印", "出手同时给2敌套旋转紫金法印"),
                    new V2BasicSkillDef(9, 1, "v2.sima.chain", "紫电锁链", "电链弹射", "带印敌受击向周围2敌弹紫色电链"),
                    new V2BasicSkillDef(9, 2, "v2.sima.expand", "印爆扩圈", "八卦大爆", "法印引爆炸出巨大黑紫八卦震波"),
                    new V2BasicSkillDef(9, 3, "v2.sima.jump", "亡魂迁印", "死后飞跳", "宿主早死法印原地爆并飞跳下敌"),
                    new V2BasicSkillDef(9, 4, "v2.sima.sword", "幽影落剑", "天降紫剑", "法印期间每0.8秒天降紫剑劈敌"),
                    new V2BasicSkillDef(9, 5, "v2.sima.stun", "阴雷定身", "紫雷僵直", "印爆劈紫雷令范围敌僵直大减速")
                },
                // 10: 郭嘉
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(10, 0, "v2.guo.twin", "双股寒潮", "双风铺霜", "同时扇出两股宽幅冰蓝寒风结霜"),
                    new V2BasicSkillDef(10, 1, "v2.guo.fog", "寒冰雾阵", "冰雾减速", "寒风过后留翻涌冰雾持续大减速"),
                    new V2BasicSkillDef(10, 2, "v2.guo.icicle", "冰锥天降", "砸大冰锥", "冻结碎冰时头顶砸2根晶莹大冰锥"),
                    new V2BasicSkillDef(10, 3, "v2.guo.avalanche", "雪崩碎裂", "大圈冰片", "碎冰炸超大放射冰晶溅射周围"),
                    new V2BasicSkillDef(10, 4, "v2.guo.blades", "穿刺霜刃", "三道冰刃", "寒风前端飞出3道穿透冰刃切后排"),
                    new V2BasicSkillDef(10, 5, "v2.guo.refreeze", "二次凝霜", "解冻再冻", "碎冰震冰环令周围敌立刻再结霜")
                },
                // 11: 孙策
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(11, 0, "v2.sunce.push", "裹阵推兵", "顶推敌群", "冲锋将沿途小兵一路顶推到终点"),
                    new V2BasicSkillDef(11, 1, "v2.sunce.crash", "连环撞击", "撞群爆环", "被推敌人互撞炸出青金冲击环"),
                    new V2BasicSkillDef(11, 2, "v2.sunce.stop", "急停裂地", "终点巨震", "终点急停跺脚炸超大青裂地震圈"),
                    new V2BasicSkillDef(11, 3, "v2.sunce.triple", "霸王三刺", "瞬戳三枪", "落地对强敌瞬间戳出三道亮金枪"),
                    new V2BasicSkillDef(11, 4, "v2.sunce.wave", "惊涛江浪", "两侧水浪", "冲锋身后翻两条青浪向两侧拍击"),
                    new V2BasicSkillDef(11, 5, "v2.sunce.slam", "定鼎破甲", "跃空重砸", "终点跃空重砸巨枪爆金色破甲光")
                },
                // 12: 陆逊
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(12, 0, "v2.luxun.hop", "多跳流火", "多弹两次", "火种弹跳+2如流星在敌群连跳"),
                    new V2BasicSkillDef(12, 1, "v2.luxun.twin", "一分二火", "双火齐飞", "起手直接投出2颗火种双线弹跳"),
                    new V2BasicSkillDef(12, 2, "v2.luxun.ring", "跳点爆燃", "每跳炸环", "火种每次落身炸出一圈溅射火环"),
                    new V2BasicSkillDef(12, 3, "v2.luxun.line", "火线炙路", "地面火线", "弹跳轨迹在路面留短暂燃烧火线"),
                    new V2BasicSkillDef(12, 4, "v2.luxun.lotus", "终跳火莲", "末跳大爆", "火种最后一跳炸出巨大赤焰火莲"),
                    new V2BasicSkillDef(12, 5, "v2.luxun.flare", "火焰燎身", "头顶火苗", "被弹中敌人头顶冒火苗持续喷火星")
                },
                // 13: 甘宁
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(13, 0, "v2.gan.hop", "飞身多跳", "多跳两站", "化蓝水影连跳+2站Z字高速穿梭"),
                    new V2BasicSkillDef(13, 1, "v2.gan.bell", "铜铃索命", "挂铃连爆", "跳斩挂发光金铃2秒后齐响爆炸"),
                    new V2BasicSkillDef(13, 2, "v2.gan.return", "锦帆返程", "终点折返", "跳到最远站折返回起点再连斩"),
                    new V2BasicSkillDef(13, 3, "v2.gan.arc", "浪刃横截", "水蓝大月", "折返甩宽幅水蓝弯月横切后队"),
                    new V2BasicSkillDef(13, 4, "v2.gan.cross", "双刀交叉", "十字双斩", "每次落点X形双刀交叉重斩火花翻倍"),
                    new V2BasicSkillDef(13, 5, "v2.gan.arrows", "水箭齐射", "溅射三箭", "每次跳斩向四周溅射3道水蓝飞箭")
                },
                // 14: 孙尚香
                new V2BasicSkillDef[]
                {
                    new V2BasicSkillDef(14, 0, "v2.sx.bounce", "弹跳手雷", "落地再弹", "主爆弹炸完向前再弹1次二次爆"),
                    new V2BasicSkillDef(14, 1, "v2.sx.cluster", "子母分裂", "炸出三小", "主爆炸开蹦出3颗小炸弹噼啪连爆"),
                    new V2BasicSkillDef(14, 2, "v2.sx.twin", "双炮齐发", "两枚主炮", "一次开炮同时轰2枚主弹双圈爆"),
                    new V2BasicSkillDef(14, 3, "v2.sx.nuke", "残血核爆", "残血巨环", "炸半血下敌半径翻倍爆粉金巨环"),
                    new V2BasicSkillDef(14, 4, "v2.sx.ring", "震荡火环", "红圈击退", "爆心扩散赤红冲击圈击退并伤敌"),
                    new V2BasicSkillDef(14, 5, "v2.sx.missiles", "追踪飞弹", "双追踪弹", "开炮附带2枚自动拐弯追踪飞弹")
                }
            };
        }

        private static V2CardAffixDef[] BuildAffixes()
        {
            var list = new List<V2CardAffixDef>();
            int id = 1;

            // 普通 (6 通用，含破将)
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.AttackPct, "精钢利刃", "攻击提升", "攻击力 +15%", 0.15f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.AttackSpeedPct, "疾风步法", "攻速提升", "攻速 +12%", 0.12f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.CritRatePct, "锐眼观敌", "暴击提升", "暴击率 +8%", 0.08f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.AreaPct, "广域阵势", "范围扩大", "技能范围 +12%", 0.12f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.CooldownReducePct, "迅捷回气", "冷却缩减", "招牌技冷却 -8%", 0.08f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Common, EndlessV2StatKind.BossEliteDamagePct, "破将锋刃", "专打敌将", "对敌将与精锐伤害 +22%", 0.22f, 0f, -1, -1));

            // 稀有 (6 通用，含破将猛攻与穿甲重击)
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.AttackPct, "百炼神兵", "攻击大增", "攻击力 +28%", 0.28f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.AttackSpeedPct, "连环快打", "攻速大增", "攻速 +22%", 0.22f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.CritAndCritDmg, "会心一击", "双暴提升", "暴击率 +12%，暴伤 +25%", 0.12f, 0.25f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.BossEliteDamagePct, "破将猛攻", "专打强敌", "对敌将与精锐伤害 +38%", 0.38f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.ArmorPenPct, "破甲重锋", "无视护甲", "破甲穿透 +20%", 0.20f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Rare, EndlessV2StatKind.ArmorPenAndBossPct, "穿甲重击", "穿甲破将", "破甲 +25%，对敌将 +18%", 0.25f, 0.18f, -1, -1));

            // 珍贵 (4 通用，含斩将绝技)
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.AttackPct, "绝世虎符", "巨额攻击", "攻击力 +48%", 0.48f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.CritAndCritDmg, "天罡怒意", "暴伤飙升", "暴击率 +10%，暴伤 +65%", 0.10f, 0.65f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.SpeedAndArea, "卷席八荒", "攻速范围", "攻速 +32%，范围 +20%", 0.32f, 0.20f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.ArmorPenAndBossPct, "斩将绝技", "破将极杀", "破甲 +25%，对敌将 +75%", 0.25f, 0.75f, -1, -1));

            // 珍贵路线专属 (15 将 x 2 路 x 2 = 60)
            string[,] routePreciousA = {
                { "龙刃拓宽", "刀宽+30%并每2击续刀", "青龙连斩", "续刀威力+40%震波扩圈" },
                { "枪印扩爆", "枪印溅射范围+35%", "银龙双返", "返刺额外补发1道枪芒" },
                { "火海连营", "火场上限+2且减速翻倍", "封江烈焰", "火浪伤害+45%范围+20%" },
                { "狂吼聚心", "聚怪牵引距+45%再震", "当阳虎啸", "怒吼每命中1敌增伤+8%" },
                { "双旗铁骑", "冲骑宽度+30%多唤1骑", "踏破山河", "沿路震波伤害+50%" },
                { "重箭连弦", "满弓重箭额外连射1支", "穿杨破甲", "贯穿敌数+3且破甲+25%" },
                { "暗影扩营", "伏兵数量+1且伤害+35%", "逍遥斩将", "对预警敌将增伤+50%" },
                { "双旋狂飙", "陀螺旋半径+30%持续增", "恶来血勇", "前线满层攻速额外+25%" },
                { "双盾镇关", "留盾虚影数量+1更减速", "刚烈逆潮", "震波伤害+45%范围+25%" },
                { "金环倍算", "法印爆伤+45%范围+20%", "鹰顾锁魂", "受印强敌受全队增伤" },
                { "极寒扩流", "解冻寒风范围+35%", "冰封千里", "冻结碎裂额外+40%伤" },
                { "携兵震爆", "推兵碰撞半径+35%", "破阵横江", "冲锋终点震伤+50%" },
                { "连环爆种", "火种爆燃伤害+45%", "三跳烈焰", "每3跳火环范围+30%" },
                { "蓄势百骑", "每站跳斩蓄势增伤翻倍", "劫营破将", "末站暴击率+35%伤+40%" },
                { "残血连珠", "大爆阈值升至65%血", "枭姬追击", "追踪飞弹伤害+45%" }
            };
            string[,] routePreciousB = {
                { "单刀必暴", "双斩对敌将必定暴击", "外放刀气", "刀气范围+35%威力+40%" },
                { "疾影七突", "连突段数+2且提速", "终段十字", "十字爆裂威力+50%" },
                { "赤壁重炎", "重叠火场增伤+40%", "焚尽余威", "熄灭大爆范围+35%" },
                { "声波连传", "声波传递数量+1", "九军震颤", "远端声波额外破甲" },
                { "全路折返", "返骑伤害+45%必带震环", "铁骑交锋", "对冲交汇爆范围+40%" },
                { "万箭扩幕", "满弓副箭额外+3支", "归心折锋", "折返副箭威力+45%" },
                { "连袭强敌", "破阵多袭1名强敌", "紫月扩扫", "队首扫尾宽度+35%" },
                { "辕门狂斩", "锁强敌连斩段数+2", "撕裂加深", "血爆溅射威力+45%" },
                { "怒神重砸", "重砸伤害+45%范围+20%", "三连破盾", "连续砸击破甲+30%" },
                { "三印齐鸣", "副印数量+1连环引爆", "十面扩圈", "八卦震波范围+35%" },
                { "雷霆冰锥", "碎冰冰锥数量+2", "碎玉惊霜", "冰锥对精锐敌将必暴" },
                { "霸王破甲", "三刺全部附带破甲", "重落威压", "重落威力+50%晕眩" },
                { "伏火双爆", "伏火延迟爆伤+45%", "火莲扩张", "火莲半径+35%带灼烧" },
                { "锦帆加铃", "铜铃引爆范围+35%", "夜袭浪刃", "折返弯月威力+50%" },
                { "定音巨炮", "主炮爆裂半径+30%", "双倍震荡", "二次震荡伤害+50%" }
            };

            for (int h = 0; h < EndlessRoster.MaxPool; h++)
            {
                string hName = EndlessRoster.Get(h).Name;
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.RouteSpecialA,
                    hName + "·" + routePreciousA[h, 0], "路线专属", routePreciousA[h, 1], 0.35f, 0.20f, h, 1));
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.RouteSpecialA,
                    hName + "·" + routePreciousA[h, 2], "路线专属", routePreciousA[h, 3], 0.40f, 0.25f, h, 1));
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.RouteSpecialB,
                    hName + "·" + routePreciousB[h, 0], "路线专属", routePreciousB[h, 1], 0.35f, 0.20f, h, 2));
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Precious, EndlessV2StatKind.RouteSpecialB,
                    hName + "·" + routePreciousB[h, 2], "路线专属", routePreciousB[h, 3], 0.40f, 0.25f, h, 2));
            }

            // 绝世 (5 通用，含屠龙破军 3% 最大生命真伤)
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicThunderOnCrit, "天雷震爆", "暴击落雷", "每次暴击劈120%范围天雷", 1.20f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicEchoUltEvery3, "无双连发", "三击必大", "每第3击追加觉醒终结技", 1.00f, 0f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicExecuteAndCdr, "破军斩杀", "残血斩杀", "冷却-24%，25%血下斩杀", 0.24f, 0.25f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicDragonSlayer, "屠龙破军", "真伤斩将", "打敌将附带3%最大生命真伤", 0.03f, 0.80f, -1, -1));
            list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicTeamAura, "全军号令", "全队光环", "全军攻+25%暴+15%速+12%", 0.25f, 0.15f, -1, -1));

            // 绝世路线终极奥义 (15 将 x 2 路 = 30)
            string[] apexA = {
                "青龙啸天", "龙胆无双", "焚江煮海", "当阳断桥", "神威天将军",
                "百步绝杀", "威震华夏", "鬼神双戟", "镇关神盾", "天机算尽",
                "冰河时代", "江东怒涛", "连营天火", "锦帆劫营", "箭舞倾城"
            };
            string[] apexB = {
                "刀圣独尊", "七进绝影", "赤壁神炎", "狮吼九天", "西凉奔雷",
                "万箭落星", "八百铁骑", "恶来灭世", "独眼雷神", "十面绝阵",
                "碎玉惊天", "霸王无双", "夷陵火神", "铃音夺魄", "炮火连天"
            };
            for (int h = 0; h < EndlessRoster.MaxPool; h++)
            {
                string hName = EndlessRoster.Get(h).Name;
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicRouteApex,
                    hName + "·" + apexA[h], "终极奥义", "觉醒大招威力翻倍（×2），改为每 2 击释放；全伤 +35%", 1.00f, 0.30f, h, 1));
                list.Add(new V2CardAffixDef(id++, EndlessV2Quality.Mythic, EndlessV2StatKind.MythicRouteApex,
                    hName + "·" + apexB[h], "终极奥义", "觉醒大招威力翻倍（×2）且必定暴击；全伤 +35%", 1.00f, 0.30f, h, 2));
            }

            return list.ToArray();
        }
    }
}
