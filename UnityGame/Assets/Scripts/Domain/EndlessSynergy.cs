using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class EndlessSynergyDef
    {
        public readonly int Index, HeroA, HeroB, WindowSteps, CooldownSteps, MaxTargets;
        public readonly string Id, Name, ShortHint, TriggerText, EffectText;
        public readonly float Range, PowerMul;
        public EndlessSynergyDef(int index, string id, string name, int heroA, int heroB, int windowSteps, int cooldownSteps, float range, int maxTargets, float powerMul, string shortHint, string triggerText, string effectText)
        {
            Index = index; Id = id; Name = name; HeroA = heroA; HeroB = heroB;
            WindowSteps = windowSteps; CooldownSteps = cooldownSteps;
            Range = range; MaxTargets = maxTargets; PowerMul = powerMul;
            ShortHint = shortHint; TriggerText = triggerText; EffectText = effectText;
        }
        public bool Involves(int hero) { return HeroA == hero || HeroB == hero; }
    }

    [Serializable]
    public sealed class EndlessSynergyRecord
    {
        public int GroupIndex, SourceHero, ResponderHero, RootActionSeq, Step, Hits, Kills;
        public double ActualDamage;
    }

    public sealed class EndlessSynergyWindow
    {
        public int GroupIndex, StartStep, EndStep, SourceActionSeq, PrimaryEnemyId, ZoneId;
        public Point2 Center;
        public HashSet<int> TargetIds;
        public bool Active;
    }

    public sealed class EndlessSynergyState
    {
        public int GroupIndex, CooldownReadyStep, Triggers, Assists;
        public double ActualDamage;
        public bool FirstAnnounced;
        public EndlessSynergyWindow Window = new EndlessSynergyWindow();
        public void ClearWindow()
        {
            Window.Active = false;
            Window.TargetIds = null;
            Window.PrimaryEnemyId = 0;
            Window.ZoneId = 0;
            Window.SourceActionSeq = 0;
        }
    }

    public static class EndlessSynergies
    {
        public const int GroupCount = 8;
        public static readonly EndlessSynergyDef[] All = {
            new EndlessSynergyDef(0, "changban_combo", "长坂合击", 3, 0, 60, 240, 120f, 4, 0.40f,
                "学《擒阵》或觉醒《长坂当阳》后可聚兵",
                "张飞聚兵，关羽接斩", "怒吼拉动3人后关羽主刀命中，追加半径120刀震"),
            new EndlessSynergyDef(1, "fire_wind", "火借东风", 12, 2, 0, 180, 160f, 1, 0.60f,
                "陆逊火种跳入周瑜主火场",
                "火种入场，东风余火", "向160内最近未访敌传余火，60%威力不再生跳"),
            new EndlessSynergyDef(2, "ice_spear", "冰河破阵", 10, 1, 30, 240, 130f, 3, 0.35f,
                "郭嘉冻结目标，赵云主枪破冰",
                "寒冰凝敌，银枪碎屑", "冰屑溅射130内最多3名邻敌，35%威力"),
            new EndlessSynergyDef(3, "overlord_cannon", "霸王鸣炮", 11, 14, 75, 270, 145f, 5, 0.35f,
                "学《裹阵》更容易携兵2人抵达落点",
                "孙策裹兵，尚香鸣炮", "携兵2人落点后主爆邻近160内，补一炮不挂签"),
            new EndlessSynergyDef(4, "tiger_assist", "虎卫应援", 8, 7, 45, 180, 90f, 1, 0.90f,
                "敌兵越过夏侯惇警戒线后由典韦迎击",
                "越线警报，戟风迎击", "越线目标距典韦外圈90内，戟风迎击90%威力"),
            new EndlessSynergyDef(5, "arrow_flag", "飞矢夺旗", 6, 5, 90, 210, 0f, 1, 0.85f,
                "张辽挂旗后黄忠主箭命中旗主",
                "斥候挂旗，重箭追矢", "旗主存活时补射一支85%威力重箭"),
            new EndlessSynergyDef(6, "cavalry_intercept", "轻骑截道", 4, 13, 60, 210, 0f, 1, 0.70f,
                "马超主骑命中后甘宁跳至同一目标",
                "铁骑先破，锦帆截击", "该站追加70%威力一击，不增跳数"),
            new EndlessSynergyDef(7, "scheme_cutoff", "伏谋断后", 9, 0, 60, 270, 0f, 1, 0.65f,
                "关羽主刀命中司马懿主印宿主后自然结算",
                "青龙触印，鹰视暗击", "主印自然结算时追加65%威力暗击，不计入印记")
        };

        public static EndlessSynergyDef Get(int index)
        {
            if (index < 0 || index >= All.Length) return null;
            return All[index];
        }

        public static bool IsUnlocked(EndlessDraft d, int index)
        {
            var def = Get(index);
            if (d == null || def == null) return false;
            if (!d.Roster.Contains(def.HeroA) || !d.Roster.Contains(def.HeroB)) return false;
            return d.Awaken[def.HeroA] > 0 || d.Awaken[def.HeroB] > 0;
        }

        public static bool IsUnlockedIfHired(EndlessDraft d, int index, int candidateHero)
        {
            var def = Get(index);
            if (d == null || def == null) return false;
            bool hasA = d.Roster.Contains(def.HeroA) || candidateHero == def.HeroA;
            bool hasB = d.Roster.Contains(def.HeroB) || candidateHero == def.HeroB;
            if (!hasA || !hasB) return false;
            return d.Awaken[def.HeroA] > 0 || d.Awaken[def.HeroB] > 0;
        }

        public static string MissingPrereqText(EndlessDraft d, int index, int candidateHero = -1)
        {
            var def = Get(index);
            if (d == null || def == null) return "";
            bool hasA = d.Roster.Contains(def.HeroA) || candidateHero == def.HeroA;
            bool hasB = d.Roster.Contains(def.HeroB) || candidateHero == def.HeroB;
            if (!hasA) return "需招募" + EndlessRoster.Get(def.HeroA).Name;
            if (!hasB) return "需招募" + EndlessRoster.Get(def.HeroB).Name;
            if (d.Awaken[def.HeroA] == 0 && d.Awaken[def.HeroB] == 0) return "需任一将觉醒";
            return "";
        }

        public static List<EndlessSynergyDef> RelatedTo(EndlessDraft d, int candidateHero)
        {
            var list = new List<EndlessSynergyDef>();
            if (d == null) return list;
            for (int i = 0; i < All.Length; i++)
            {
                var def = All[i];
                int partner = def.HeroA == candidateHero ? def.HeroB : def.HeroB == candidateHero ? def.HeroA : -1;
                if (partner >= 0 && d.Roster.Contains(partner)) list.Add(def);
            }
            return list;
        }
    }
}
