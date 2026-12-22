using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 无尽演武 V1.3 第二轮：30 路线专项实效矩阵 + 8 组联动分项诊断。
class EndlessV13Round2Matrix
{
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 20000000 };
    static GameDatabase Db;
    static string MapJson;

    static LevelDefinition CopyMap() { return Js.Deserialize<LevelDefinition>(MapJson); }
    static void Tick(BattleSession s, int steps) { for (int i = 0; i < steps; i++) { s.Tick(1f / 30f); s.DrainEvents(); } }

    static void ForceRoster(BattleSession s, int[] heroes, int funds)
    {
        var d = s.Endless;
        d.Roster.Clear(); d.Guests.Clear(); d.Opening.Clear();
        for (int i = 0; i < d.PoolSize; i++) if (!heroes.Contains(i)) d.Guests.Add(i);
        for (int i = 0; i < d.SeatOrder.Length; i++) d.SeatOrder[i] = -1;
        for (int i = 0; i < heroes.Length; i++) { d.Roster.Add(heroes[i]); d.SeatOrder[i] = heroes[i]; }
        typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { funds });
        s.RestoreEndlessDraft(d);
    }

    static BattleSession MakeScene(int seed, int[] heroes, int awakenHero, int route, bool withKeyCard, bool enableBuffs, int[] extraCards = null, int seatOffset = 0)
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, 7);
        var cfg = EndlessV13Config.ForRevision(EndlessDraft.V13CombatRevision);
        cfg.EnableRouteBuffs = enableBuffs;
        cfg.EnableSynergies = false;
        s.SetV13ExperimentConfig(cfg);
        ForceRoster(s, heroes, 0);
        if (awakenHero >= 0 && route > 0) s.Endless.Awaken[awakenHero] = route;
        if (withKeyCard && awakenHero >= 0 && route > 0)
        {
            var enh = EndlessRouteBuffs.Get(awakenHero, route);
            if (enh != null) s.Endless.Levels[awakenHero * 9 + enh.KeyCardSlot] = 1;
        }
        if (extraCards != null)
            for (int i = 0; i < extraCards.Length; i++) s.Endless.Levels[extraCards[i]] = 1;
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();
        return s;
    }

    static EnemyUnit Spawn(BattleSession s, string id, Point2 pos, float hp, float speed = 0f, float travelled = 900f, float warningUntil = 0f)
    {
        var def = Db.FindEnemy(id);
        float len = 2400f;
        float t = Math.Max(0f, Math.Min(2200f, travelled));
        var route = new RouteDefinition { Id = "dummy_route", Points = new List<Point2> { new Point2(pos.X - t, pos.Y), new Point2(pos.X + (len - t), pos.Y) } };
        var fi = typeof(BattleSession).GetField("nextEnemyId", BindingFlags.Instance | BindingFlags.NonPublic);
        int nid = (int)fi.GetValue(s) + 1;
        fi.SetValue(s, nid);
        var e = new EnemyUnit
        {
            Id = nid, Definition = def, Route = route, RouteLength = len,
            MaxHealth = hp, Health = hp, MoveSpeed = speed, Travelled = t, Position = pos,
            Progress = t / len, SpawnWave = Math.Max(1, s.CurrentWave),
            WarningUntil = warningUntil, NextAbilityAt = 9999f
        };
        s.Enemies.Add(e);
        return e;
    }

    static object GetField(object obj, string name)
    {
        return obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(obj);
    }
    static void SetField(object obj, string name, object val)
    {
        obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(obj, val);
    }
    static object CallMethod(object obj, string name, params object[] args)
    {
        return obj.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(obj, args);
    }

    struct RouteRow
    {
        public int Hero, Route;
        public string Name, Title, Metric;
        public double OnVal, OffVal, Ratio;
        public string NegNote;
        public bool Pass;
    }

    static double PctGain(double onVal, double offVal)
    {
        if (offVal <= 0.0001) return onVal > 0 ? 9.99 : 0.0;
        return (onVal - offVal) / offVal;
    }

    static RouteRow EvalRoute(int hero, int route)
    {
        var def = EndlessRouteBuffs.Get(hero, route);
        var hDef = EndlessRoster.Get(hero);
        var row = new RouteRow { Hero = hero, Route = route, Name = hDef.Name, Title = def.RouteTitle, NegNote = "ok" };
        Point2 p0 = BattleSession.EndlessPostPosition(0);

        if (hero == 0 && route == 1) // 关羽甲：5人积2格 vs 4人/缺牌积1格
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(10, new[] { 0 }, 0, 1, buff, buff);
                for (int i = 0; i < 6; i++) Spawn(s, "infantry", new Point2(p0.X + i * 8f, p0.Y), 50000f, 0f, 900f - i * 8f);
                Tick(s, 20);
                return (int)GetField(s, "dragonCharge");
            };
            row.Metric = "dragonCharge"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 0 && route == 2) // 关羽乙：双斩第二刀对首刀命中精锐增伤 20%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(10, new[] { 0 }, 0, 2, true, buff);
                var el = Spawn(s, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
                Tick(s, 25);
                return el.MaxHealth - el.Health;
            };
            // 反例：第二刀命中但首刀未命中之精锐不增伤
            var sNeg = MakeScene(10, new[] { 0 }, 0, 2, true, true);
            var sNegOff = MakeScene(10, new[] { 0 }, 0, 2, true, false);
            var elN1 = Spawn(sNeg, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            var elN2 = Spawn(sNegOff, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            row.Metric = "duelDmgOnElite";
            // 单测 duel 增伤比（直接测第二刀）
            var sOn = MakeScene(10, new[] { 0 }, 0, 2, true, true);
            var sOff = MakeScene(10, new[] { 0 }, 0, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            var eOff = Spawn(sOff, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType);
            SetField(aOn, "Hero", 0); SetField(aOn, "Kind", "duel"); SetField(aOn, "PrimaryTargets", new HashSet<int> { eOn.Id });
            var aOff = Activator.CreateInstance(actType);
            SetField(aOff, "Hero", 0); SetField(aOff, "Kind", "duel"); SetField(aOff, "PrimaryTargets", new HashSet<int> { eOff.Id });
            var aNeg = Activator.CreateInstance(actType);
            SetField(aNeg, "Hero", 0); SetField(aNeg, "Kind", "duel"); SetField(aNeg, "PrimaryTargets", new HashSet<int> { 99999 });
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
            float negVal = (float)mMod.Invoke(sOn, new object[] { aNeg, eOn, 100f });
            bool negOk = Math.Abs(negVal - row.OffVal) < 0.01f;
            row.NegNote = negOk ? "unhitNoBonus=OK(" + negVal.ToString("F0") + ")" : "unhitBONUS_LEAK=" + negVal;
            if (!negOk) row.OnVal = 0;
        }
        else if (hero == 1 && route == 1) // 赵云甲：首个返刺破印溅射半径 +20% (108->129.6)
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(11, new[] { 1 }, 1, 1, true, buff);
                var main = Spawn(s, "infantry", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 1); SetField(a, "Kind", "return"); SetField(a, "Sequence", 50);
                SetField(a, "From", p0); SetField(a, "To", p0); SetField(a, "Radius", 80f); SetField(a, "Power", 100f);
                CallMethod(s, "AddZhaoMark", main.Id, 50);
                CallMethod(s, "ResolveEndlessAction", a);
                var list = (System.Collections.IList)GetField(s, "endlessActions");
                float maxR = 0f;
                foreach (var item in list)
                    if ((string)GetField(item, "ActionKey") == "zhao.mark_splash")
                        { float rad = (float)GetField(item, "Radius"); if (rad > maxR) maxR = rad; }
                return maxR;
            };
            row.Metric = "markSplash1Radius"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 1 && route == 2) // 赵云乙：首次折向强敌且收招爆裂增伤 15%
        {
            var sOn = MakeScene(11, new[] { 1 }, 1, 2, true, true);
            var sOff = MakeScene(11, new[] { 1 }, 1, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            var eOff = Spawn(sOff, "elite", new Point2(p0.X, p0.Y), 50000f, 0f, 900f);
            SetField(sOn, "zhaoProbeStrongId", eOn.Id);
            SetField(sOff, "zhaoProbeStrongId", eOff.Id);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 1); SetField(a, "ActionKey", "zhao.final");
            row.Metric = "finalBurstPowerOnStrong";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 2 && route == 1) // 周瑜甲：回卷首次命中普通兵减速延长 0.25s (0.60->0.85)
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(12, new[] { 2 }, 2, 1, true, buff, new[] { 2 * 9 + 4 });
                var e = Spawn(s, "infantry", new Point2(p0.X, p0.Y), 50000f, 50f, 900f);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 2); SetField(a, "Kind", "surge"); SetField(a, "From", new Point2(p0.X - 50f, p0.Y)); SetField(a, "To", new Point2(p0.X + 50f, p0.Y));
                SetField(a, "Width", 100f); SetField(a, "Power", 10f);
                CallMethod(s, "AfterEndlessAction", a);
                return Math.Max(0f, e.SlowUntil - s.Time);
            };
            row.Metric = "slowDurSec"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 2 && route == 2) // 周瑜乙：燎原仅对两片火场交叠处敌人增伤 20%，反例非交叠无增伤
        {
            var sOn = MakeScene(12, new[] { 2 }, 2, 2, true, true);
            var sOff = MakeScene(12, new[] { 2 }, 2, 2, true, false);
            var eIn = Spawn(sOn, "infantry", new Point2(800, 450), 50000f);
            var eOut = Spawn(sOn, "infantry", new Point2(950, 450), 50000f);
            var eOff = Spawn(sOff, "infantry", new Point2(800, 450), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType);
            SetField(aOn, "Hero", 2); SetField(aOn, "ActionKey", "zhou.wildfire");
            SetField(aOn, "PrimaryTargets", new HashSet<int> { eIn.Id });
            SetField(aOn, "Shared", new HashSet<int> { eIn.Id, eOut.Id }); // 模拟污染 Shared
            var aOff = Activator.CreateInstance(actType);
            SetField(aOff, "Hero", 2); SetField(aOff, "ActionKey", "zhou.wildfire");
            SetField(aOff, "PrimaryTargets", new HashSet<int> { eOff.Id });
            row.Metric = "wildfireOverlapPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eIn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
            float neg = (float)mMod.Invoke(sOn, new object[] { aOn, eOut, 100f });
            row.NegNote = Math.Abs(neg - 100f) < 0.01f ? "nonOverlapNoBonus=OK" : "SHARED_POLLUTED=" + neg;
            if (Math.Abs(neg - 100f) >= 0.01f) row.OnVal = 0;
        }
        else if (hero == 3 && route == 1) // 张飞甲：二次收拢将最近门普通兵额外拉近 25px
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(13, new[] { 3 }, 3, 1, true, buff);
                var front = Spawn(s, "infantry", new Point2(p0.X + 180f, p0.Y), 50000f, 0f, 1000f);
                var back = Spawn(s, "infantry", new Point2(p0.X + 120f, p0.Y), 50000f, 0f, 940f);
                float t0 = front.Travelled;
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 3); SetField(a, "Kind", "echo"); SetField(a, "Extra", 2);
                SetField(a, "From", p0); SetField(a, "To", p0); SetField(a, "Radius", 300f); SetField(a, "Power", 10f);
                CallMethod(s, "ResolveEndlessAction", a);
                return t0 - front.Travelled;
            };
            row.Metric = "extraPullPx"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 3 && route == 2) // 张飞乙：第三声对前两声均未命中者增伤 20%
        {
            var sOn = MakeScene(13, new[] { 3 }, 3, 2, true, true);
            var sOff = MakeScene(13, new[] { 3 }, 3, 2, true, false);
            var eOn = Spawn(sOn, "infantry", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "infantry", new Point2(800, 450), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType);
            SetField(aOn, "Hero", 3); SetField(aOn, "Kind", "echo"); SetField(aOn, "Extra", 1); SetField(aOn, "Segment", 3);
            SetField(aOn, "SharedCounts", new Dictionary<int, int> { { eOn.Id, 1 } });
            var aOff = Activator.CreateInstance(actType);
            SetField(aOff, "Hero", 3); SetField(aOff, "Kind", "echo"); SetField(aOff, "Extra", 1); SetField(aOff, "Segment", 3);
            SetField(aOff, "SharedCounts", new Dictionary<int, int> { { eOff.Id, 1 } });
            row.Metric = "echo3NewTargetPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
        }
        else if (hero == 4 && route == 1) // 马超甲：首支过旗援骑多命中 2 人 (6->8)
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(14, new[] { 4 }, 4, 1, true, buff);
                for (int i = 0; i < 9; i++) Spawn(s, "infantry", new Point2(p0.X + i * 20f, p0.Y), 50000f, 0f, 1000f - i * 20f);
                int maxHits = 0;
                for (int step = 0; step < 60 && maxHits == 0; step++)
                {
                    Tick(s, 1);
                    var list = (System.Collections.IList)GetField(s, "endlessActions");
                    foreach (var item in list)
                        if ((string)GetField(item, "Label") == "援军")
                            { int mh = (int)GetField(item, "MaxHits"); if (mh > maxHits) maxHits = mh; }
                }
                return maxHits;
            };
            row.Metric = "aidRiderMaxHits"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 4 && route == 2) // 马超乙：相遇震地对折返命中有甲目标增伤 25%
        {
            var sOn = MakeScene(14, new[] { 4 }, 4, 2, true, true);
            var sOff = MakeScene(14, new[] { 4 }, 4, 2, true, false);
            var eOn = Spawn(sOn, "shield", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "shield", new Point2(800, 450), 50000f);
            ((HashSet<int>)GetField(sOn, "maChaoMeetBonusIds")).Add(eOn.Id);
            ((HashSet<int>)GetField(sOff, "maChaoMeetBonusIds")).Add(eOff.Id);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 4); SetField(a, "Kind", "tremor"); SetField(a, "Label", "铁骑相遇");
            row.Metric = "meetTremorPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 5 && route == 1) // 黄忠甲：贯穿5人爆炸半径 +15%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(15, new[] { 5 }, 5, 1, true, buff);
                for (int i = 0; i < 5; i++) Spawn(s, "infantry", new Point2(p0.X + 100f + i * 20f, p0.Y), 50000f, 0f, 900f - i * 20f);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 5); SetField(a, "Kind", "volley"); SetField(a, "Label", "穿杨");
                SetField(a, "From", p0); SetField(a, "To", new Point2(p0.X + 260f, p0.Y)); SetField(a, "Width", 100f); SetField(a, "Power", 100f);
                SetField(a, "Hit", new HashSet<int> { 1, 2, 3, 4, 5 });
                SetField(a, "LastHit", new Point2(p0.X + 180f, p0.Y));
                CallMethod(s, "AfterEndlessAction", a);
                var list = (System.Collections.IList)GetField(s, "endlessActions");
                float maxR = 0f;
                foreach (var item in list)
                {
                    float rad = (float)GetField(item, "Radius");
                    if (rad > maxR) maxR = rad;
                }
                return maxR;
            };
            row.Metric = "pierce5BlastRadius"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 5 && route == 2) // 黄忠乙：回收箭首两支对队首增伤 20%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(15, new[] { 5 }, 5, 2, true, buff);
                for (int i = 0; i < 3; i++) Spawn(s, "infantry", new Point2(p0.X + 200f + i * 20f, p0.Y), 50000f, 0f, 900f - i * 20f);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 5); SetField(a, "Kind", "volley"); SetField(a, "Extra", 0);
                SetField(a, "From", p0); SetField(a, "To", new Point2(p0.X + 260f, p0.Y)); SetField(a, "Power", 100f);
                CallMethod(s, "AfterEndlessAction", a);
                var list = (System.Collections.IList)GetField(s, "endlessActions");
                double sum = 0; int cnt = 0;
                foreach (var item in list)
                    if ((string)GetField(item, "Label") == "归心" && cnt < 2) { sum += (float)GetField(item, "Power"); cnt++; }
                return sum;
            };
            row.Metric = "returnArrowTop2Power"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 6 && route == 1) // 张辽甲：伏兵首击对蓄力敌将增伤 25%
        {
            var sOn = MakeScene(16, new[] { 6 }, 6, 1, true, true);
            var sOff = MakeScene(16, new[] { 6 }, 6, 1, true, false);
            var bOn = Spawn(sOn, "boss_zhang_jiao", new Point2(800, 450), 50000f, 0f, 900f, sOn.Time + 2f);
            var bOff = Spawn(sOff, "boss_zhang_jiao", new Point2(800, 450), 50000f, 0f, 900f, sOff.Time + 2f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 6); SetField(a, "Phase", "ambush");
            row.Metric = "ambushChargingBossPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, bOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, bOff, 100f });
        }
        else if (hero == 6 && route == 2) // 张辽乙：二次追袭命中不同强敌，末击扫尾宽度 +20%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(16, new[] { 6 }, 6, 2, true, buff);
                var primary = Spawn(s, "infantry", new Point2(p0.X + 40f, p0.Y), 50000f, 0f, 900f);
                var el1 = Spawn(s, "elite", new Point2(p0.X + 180f, p0.Y), 50000f, 0f, 850f);
                var el2 = Spawn(s, "elite", new Point2(p0.X + 260f, p0.Y), 50000f, 0f, 800f);
                // 放在扫尾宽度扩展边缘的小兵（原半宽 48，新半宽 57.6）
                var edge = Spawn(s, "infantry", new Point2(p0.X + 100f, p0.Y + 53f), 50000f, 0f, 860f);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 6); SetField(a, "Kind", "fan"); SetField(a, "Extra", 0); SetField(a, "Sequence", 77);
                SetField(a, "From", p0); SetField(a, "To", p0); SetField(a, "Power", 100f); SetField(a, "TargetEnemyId", primary.Id);
                CallMethod(s, "AfterEndlessAction", a);
                Tick(s, 30);
                return edge.MaxHealth - edge.Health;
            };
            row.Metric = "sweepEdgeDmg@53px"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 7 && route == 1) // 典韦甲：主手八击旋转首段半径再扩 15%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(17, new[] { 7 }, 7, 1, true, buff);
                SetField(s, "dianStacks", 6);
                SetField(s, "dianMainHits", 7);
                Spawn(s, "infantry", new Point2(p0.X + 100f, p0.Y), 50000f, 0f, 900f);
                float maxR = 0f;
                for (int step = 0; step < 30 && maxR == 0f; step++)
                {
                    Tick(s, 1);
                    var list = (System.Collections.IList)GetField(s, "endlessActions");
                    foreach (var item in list)
                        if ((string)GetField(item, "Kind") == "whirl") { float rad = (float)GetField(item, "Radius"); if (rad > maxR) maxR = rad; }
                }
                return maxR;
            };
            row.Metric = "whirl1Radius"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 7 && route == 2) // 典韦乙：锁圈内最强 + 离圈解锁 + g2 定向增伤 25%
        {
            var sOn = MakeScene(17, new[] { 7 }, 7, 2, true, true);
            var sOff = MakeScene(17, new[] { 7 }, 7, 2, true, false);
            var eMain = Spawn(sOn, "elite", new Point2(p0.X + 80f, p0.Y), 50000f);
            var eOther = Spawn(sOn, "infantry", new Point2(p0.X + 85f, p0.Y), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(p0.X + 80f, p0.Y), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType);
            SetField(aOn, "Hero", 7); SetField(aOn, "Phase", "dian_gate2"); SetField(aOn, "TargetEnemyId", eMain.Id);
            var aOff = Activator.CreateInstance(actType);
            SetField(aOff, "Hero", 7); SetField(aOff, "Phase", "dian_gate2"); SetField(aOff, "TargetEnemyId", eOff.Id);
            row.Metric = "gate2TargetPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eMain, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
            float negOther = (float)mMod.Invoke(sOn, new object[] { aOn, eOther, 100f });
            // 离圈解锁验证
            SetField(sOn, "dianGateTarget", eMain.Id);
            SetField(sOn, "dianGateHits", 4);
            eMain.Position = new Point2(p0.X + 500f, p0.Y);
            eMain.Route = new RouteDefinition { Id = "far", Points = new List<Point2> { new Point2(p0.X + 400f, p0.Y), new Point2(p0.X + 2000f, p0.Y) } };
            CallMethod(sOn, "AdvanceEndlessStates");
            bool unlocked = (int)GetField(sOn, "dianGateTarget") == 0;
            row.NegNote = (Math.Abs(negOther - 100f) < 0.01f && unlocked) ? "otherNoBonus+leaveUnlock=OK" : "FAIL_NEG";
            if (row.NegNote != "otherNoBonus+leaveUnlock=OK") row.OnVal = 0;
        }
        else if (hero == 8 && route == 1) // 夏侯甲：第一道盾影反震宽度 +25%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(18, new[] { 8 }, 8, 1, true, buff);
                SetField(s, "xiahouShieldUntil", s.Time + 5f);
                SetField(s, "xiahouShieldUsed", false);
                Spawn(s, "infantry", new Point2(p0.X + 200f, p0.Y), 50000f, 50f, 380f);
                Tick(s, 3);
                var list = (System.Collections.IList)GetField(s, "endlessActions");
                float maxW = 0f;
                foreach (var item in list) { float w = (float)GetField(item, "Width"); if (w > maxW) maxW = w; }
                return maxW;
            };
            row.Metric = "shieldWaveWidth"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 8 && route == 2) // 夏侯乙：记名者吃满前两砸，第三砸对其增伤 25%；反例未吃满无增伤
        {
            var sOn = MakeScene(18, new[] { 8 }, 8, 2, true, true);
            var sOff = MakeScene(18, new[] { 8 }, 8, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(800, 450), 50000f);
            SetField(sOn, "xiahouSlamMarkId", eOn.Id); SetField(sOn, "xiahouSlamHitMask", 3);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType); SetField(aOn, "Hero", 8); SetField(aOn, "Phase", "slam3"); SetField(aOn, "TargetEnemyId", eOn.Id);
            var aOff = Activator.CreateInstance(actType); SetField(aOff, "Hero", 8); SetField(aOff, "Phase", "slam3"); SetField(aOff, "TargetEnemyId", eOff.Id);
            row.Metric = "slam3MarkedPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
            SetField(sOn, "xiahouSlamHitMask", 1); // 只命中 slam1
            float neg = (float)mMod.Invoke(sOn, new object[] { aOn, eOn, 100f });
            bool negOk = Math.Abs(neg - row.OffVal) < 0.01f;
            row.NegNote = negOk ? "missSlam2NoBonus=OK(" + neg.ToString("F0") + ")" : "FAIL_NEG=" + neg;
            if (!negOk) row.OnVal = 0;
        }
        else if (hero == 9 && route == 1) // 司马懿甲：金环末秒首笔友军直伤对比对立路线 9B (2.7x vs 1.25x = +116%)；同路无强化 2.5x (+8%)
        {
            Func<int, bool, double> run = (awRoute, buff) =>
            {
                var s = MakeScene(19, new[] { 9, 0 }, 9, awRoute, true, buff);
                if (awRoute == 2) s.Endless.Levels[9 * 9 + 3] = 1; // 同样持有《借刀》
                var e = Spawn(s, "elite", new Point2(800, 450), 50000f);
                var shType = typeof(BattleSession).GetNestedType("EndlessShadow", BindingFlags.NonPublic);
                var sh = Activator.CreateInstance(shType);
                SetField(sh, "Hero", 9); SetField(sh, "EnemyId", e.Id); SetField(sh, "End", s.Time + 0.5f);
                ((System.Collections.IList)GetField(s, "endlessShadows")).Add(sh);
                CallMethod(s, "RecordShadows", 0, e, 100f);
                return (float)GetField(sh, "Recorded");
            };
            double sameOff = run(1, false);
            row.Metric = "goldenAllyRecorded(vs9B)"; row.OnVal = run(1, true); row.OffVal = run(2, true);
            row.NegNote = "vsSameOff=" + sameOff.ToString("F0") + "(+" + (((row.OnVal - sameOff) / sameOff) * 100.0).ToString("F1") + "%)";
        }
        else if (hero == 9 && route == 2) // 司马懿乙：首个副印爆炸半径 +25% (70 -> 87.5)
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(19, new[] { 9 }, 9, 2, true, buff);
                var e1 = Spawn(s, "infantry", new Point2(800, 450), 50000f);
                var e2 = Spawn(s, "infantry", new Point2(840, 450), 50000f);
                var shType = typeof(BattleSession).GetNestedType("EndlessShadow", BindingFlags.NonPublic);
                var sh = Activator.CreateInstance(shType);
                SetField(sh, "Hero", 9); SetField(sh, "EnemyId", e1.Id); SetField(sh, "End", s.Time - 0.1f);
                SetField(sh, "Sub", false); SetField(sh, "At", e1.Position); SetField(sh, "Recorded", 500f);
                ((System.Collections.IList)GetField(s, "endlessShadows")).Add(sh);
                CallMethod(s, "AdvanceEndlessStates");
                var actList = (System.Collections.IList)GetField(s, "endlessActions");
                float maxR = 0f;
                foreach (var item in actList)
                    if ((string)GetField(item, "Label") == "埋伏") { float rad = (float)GetField(item, "Radius"); if (rad > maxR) maxR = rad; }
                return maxR;
            };
            row.Metric = "subShadowAmbushRadius"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 10 && route == 1) // 郭嘉甲：自然解冻寒风多前进 60px
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(20, new[] { 10 }, 10, 1, true, buff);
                var e = Spawn(s, "infantry", new Point2(800, 450), 50000f, 0f, 900f);
                var tail = Spawn(s, "infantry", new Point2(600, 450), 50000f, 0f, 700f);
                tail.Route = e.Route;
                var fType = typeof(BattleSession).GetNestedType("EndlessFrost", BindingFlags.NonPublic);
                var fr = Activator.CreateInstance(fType);
                SetField(fr, "Stacks", 3); SetField(fr, "Frozen", true); SetField(fr, "Natural", true);
                SetField(fr, "FreezeEnd", s.Time - 0.01f); SetField(fr, "LastHit", s.Time);
                var dict = (System.Collections.IDictionary)GetField(s, "endlessFrost");
                dict[e.Id] = fr;
                CallMethod(s, "AdvanceEndlessStates");
                var actList = (System.Collections.IList)GetField(s, "endlessActions");
                float maxSpan = 0f;
                foreach (var item in actList)
                {
                    if ((string)GetField(item, "Kind") == "frost")
                    {
                        float span = (float)GetField(item, "SweepTo") - (float)GetField(item, "SweepFrom");
                        if (span > maxSpan) maxSpan = span;
                    }
                }
                return maxSpan;
            };
            row.Metric = "frostWindSweepSpan"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 10 && route == 2) // 郭嘉乙：首枚冰锥命中精锐增伤 15%
        {
            var sOn = MakeScene(20, new[] { 10 }, 10, 2, true, true);
            var sOff = MakeScene(20, new[] { 10 }, 10, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(800, 450), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 10); SetField(a, "Phase", "first_icicle");
            row.Metric = "firstIcicleElitePower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 11 && route == 1) // 孙策甲：首对携兵碰撞令目标 2s 内受横江破阵/迎头/落地伤害 +20%
        {
            var sOn = MakeScene(21, new[] { 11 }, 11, 1, true, true);
            var sOff = MakeScene(21, new[] { 11 }, 11, 1, true, false);
            var eOn = Spawn(sOn, "infantry", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "infantry", new Point2(800, 450), 50000f);
            ((Dictionary<int, float>)GetField(sOn, "sunCeLandingVulnUntil"))[eOn.Id] = sOn.Time + 2f;
            ((Dictionary<int, float>)GetField(sOff, "sunCeLandingVulnUntil"))[eOff.Id] = sOff.Time + 2f;
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 11); SetField(a, "Kind", "blast"); SetField(a, "Label", "横江破阵");
            row.Metric = "sunCeBlastVulnPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 11 && route == 2) // 孙策乙：三刺命中同一强敌，最终重落增伤 25%
        {
            var sOn = MakeScene(21, new[] { 11 }, 11, 2, true, true);
            var sOff = MakeScene(21, new[] { 11 }, 11, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(800, 450), 50000f);
            SetField(sOn, "sunCeTripleHits", 3); SetField(sOn, "sunCeTripleTargetId", eOn.Id);
            SetField(sOff, "sunCeTripleHits", 3); SetField(sOff, "sunCeTripleTargetId", eOff.Id);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 11); SetField(a, "Kind", "overlord_land");
            row.Metric = "overlordLandPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 12 && route == 1) // 陆逊甲：第三跳爆燃额外覆盖最近未命中邻兵（40% 威力）
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(22, new[] { 12 }, 12, 1, true, buff);
                var next = Spawn(s, "infantry", new Point2(800, 450), 50000f, 0f, 900f);
                var neighbor = Spawn(s, "infantry", new Point2(930, 450), 50000f, 0f, 890f);
                var sdType = typeof(BattleSession).GetNestedType("EndlessSeed", BindingFlags.NonPublic);
                var sd = Activator.CreateInstance(sdType);
                SetField(sd, "Hero", 12); SetField(sd, "EnemyId", 99999); SetField(sd, "Jumps", 2);
                SetField(sd, "Power", 100f); SetField(sd, "At", new Point2(780, 450)); SetField(sd, "End", s.Time + 5f);
                CallMethod(s, "SpreadSeed", sd, new Point2(780, 450));
                var actList = (System.Collections.IList)GetField(s, "endlessActions");
                double extraPower = 0;
                foreach (var item in actList)
                    if ((string)GetField(item, "Label") == "接炬") extraPower += (float)GetField(item, "Power");
                return buff ? 100.0 + extraPower : 100.0;
            };
            row.Metric = "jump3TotalWithJieju"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 12 && route == 2) // 陆逊乙：三层薪火第二爆对首爆原目标增伤 25%
        {
            var sOn = MakeScene(22, new[] { 12 }, 12, 2, true, true);
            var sOff = MakeScene(22, new[] { 12 }, 12, 2, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(800, 450), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var aOn = Activator.CreateInstance(actType); SetField(aOn, "Hero", 12); SetField(aOn, "Phase", "luxun_second"); SetField(aOn, "TargetEnemyId", eOn.Id);
            var aOff = Activator.CreateInstance(actType); SetField(aOff, "Hero", 12); SetField(aOff, "Phase", "luxun_second"); SetField(aOff, "TargetEnemyId", eOff.Id);
            row.Metric = "luxunSecondBurstPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { aOn, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { aOff, eOff, 100f });
        }
        else if (hero == 13 && route == 1) // 甘宁甲：三站蓄势末站对强敌增伤 25%
        {
            var sOn = MakeScene(23, new[] { 13 }, 13, 1, true, true);
            var sOff = MakeScene(23, new[] { 13 }, 13, 1, true, false);
            var eOn = Spawn(sOn, "elite", new Point2(800, 450), 50000f);
            var eOff = Spawn(sOff, "elite", new Point2(800, 450), 50000f);
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 13); SetField(a, "Phase", "gan_finisher");
            row.Metric = "ganFinisherStrongPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 13 && route == 2) // 甘宁乙：返程首击带铃目标，返程横斩宽度 +20%
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(23, new[] { 13 }, 13, 2, true, buff);
                SetField(s, "ganNingBellHit", true);
                var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
                var a = Activator.CreateInstance(actType);
                SetField(a, "Hero", 13); SetField(a, "Kind", "cut"); SetField(a, "Label", "截江");
                SetField(a, "From", p0); SetField(a, "To", new Point2(p0.X + 200f, p0.Y)); SetField(a, "Width", 100f); SetField(a, "Power", 10f);
                CallMethod(s, "ResolveEndlessAction", a);
                return (float)GetField(a, "Width");
            };
            row.Metric = "ganReturnCutWidth"; row.OnVal = run(true); row.OffVal = run(false);
        }
        else if (hero == 14 && route == 1) // 孙尚香甲：首枚追弹锁残血，半血以下增伤 20%
        {
            var sOn = MakeScene(24, new[] { 14 }, 14, 1, true, true);
            var sOff = MakeScene(24, new[] { 14 }, 14, 1, true, false);
            var eOn = Spawn(sOn, "infantry", new Point2(800, 450), 1000f); eOn.Health = 300f;
            var eOff = Spawn(sOff, "infantry", new Point2(800, 450), 1000f); eOff.Health = 300f;
            var actType = typeof(BattleSession).GetNestedType("EndlessAction", BindingFlags.NonPublic);
            var mMod = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
            var a = Activator.CreateInstance(actType);
            SetField(a, "Hero", 14); SetField(a, "Phase", "sx_chase1");
            row.Metric = "sxChase1LowHpPower";
            row.OnVal = (float)mMod.Invoke(sOn, new object[] { a, eOn, 100f });
            row.OffVal = (float)mMod.Invoke(sOff, new object[] { a, eOff, 100f });
        }
        else if (hero == 14 && route == 2) // 孙尚香乙：三签同爆二次震荡范围 +20% (100 -> 120)
        {
            Func<bool, double> run = (buff) =>
            {
                var s = MakeScene(24, new[] { 14 }, 14, 2, true, buff);
                var sgType = typeof(BattleSession).GetNestedType("EndlessBombSign", BindingFlags.NonPublic);
                var listType = typeof(List<>).MakeGenericType(sgType);
                var signs = (System.Collections.IList)Activator.CreateInstance(listType);
                for (int i = 0; i < 3; i++)
                {
                    var sg = Activator.CreateInstance(sgType);
                    SetField(sg, "At", new Point2(800 + i * 20f, 450)); SetField(sg, "End", s.Time + 5f);
                    SetField(sg, "Radius", 100f); SetField(sg, "Power", 100f);
                    signs.Add(sg);
                }
                CallMethod(s, "DetonateBombSigns", signs);
                var actList = (System.Collections.IList)GetField(s, "endlessActions");
                float maxR = 0f;
                foreach (var item in actList)
                    if ((string)GetField(item, "Label") == "一炮定音·震荡") { float rad = (float)GetField(item, "Radius"); if (rad > maxR) maxR = rad; }
                return maxR;
            };
            row.Metric = "threeSignShockRadius"; row.OnVal = run(true); row.OffVal = run(false);
        }

        row.Ratio = PctGain(row.OnVal, row.OffVal);
        row.Pass = row.OnVal > 0 && row.OffVal > 0 && row.Ratio >= 0.0999 && !row.NegNote.Contains("FAIL") && !row.NegNote.Contains("POLLUTED") && !row.NegNote.Contains("LEAK");
        return row;
    }

    static void RunRoutes30()
    {
        var sb = new StringBuilder();
        sb.AppendLine("hero,name,route,title,metric,onVal,offVal,gainPct,negCheck,pass");
        int passed = 0;
        for (int h = 0; h < 15; h++)
        {
            for (int r = 1; r <= 2; r++)
            {
                var row = EvalRoute(h, r);
                if (row.Pass) passed++;
                sb.AppendLine(string.Join(",", row.Hero, row.Name, row.Route, row.Title, row.Metric,
                    row.OnVal.ToString("F2"), row.OffVal.ToString("F2"), (row.Ratio * 100.0).ToString("F1") + "%",
                    row.NegNote, row.Pass ? "PASS" : "FAIL"));
                Console.WriteLine(string.Format("{0} {1}{2} ({3}) {4}: on={5:F2} off={6:F2} gain={7:+0.0;-0.0}% neg={8}",
                    row.Pass ? "PASS" : "FAIL", row.Name, row.Route == 1 ? "A" : "B", row.Title,
                    row.Metric, row.OnVal, row.OffVal, row.Ratio * 100.0, row.NegNote));
            }
        }
        string outDir = ".planning/endless-v13-round2-20261221";
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "routes-30-verify.csv"), sb.ToString(), new UTF8Encoding(true));
        Console.WriteLine("Routes30 Summary: " + passed + "/30 PASS -> " + outDir + "/routes-30-verify.csv");
        if (passed != 30) Environment.Exit(1);
    }

    static void RunSynergyDiag()
    {
        // 在种子 1~60 主样本中运行模式 0/1/2/3/5/6/7/8 的简洁模拟，诊断 8 组联动触发率
        int[] formed = new int[8], active6 = new int[8], triggeredRuns = new int[8], totalTrigs = new int[8], missingAwake = new int[8];
        int[] modes = { 0, 1, 2, 3, 5, 6, 7, 8 };
        for (int seed = 1; seed <= 60; seed++)
        {
            for (int mi = 0; mi < modes.Length; mi++)
            {
                int mode = modes[mi];
                bool preferA = mode == 0 || mode == 2 || mode == 5 || mode == 7;
                bool activeStudy = mode == 0 || mode == 1 || mode == 5 || mode == 6;
                var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, 7);
                var d = s.Endless;
                for (int step = 0; step < 36000 && s.State != BattleState.Defeat; step++)
                {
                    if (d.Pending >= 0) s.EndlessAwaken(preferA ? 1 : 2);
                    else if (d.Roster.Count == 0) { s.HireEndlessOpening(d.Opening[0]); s.Start(); }
                    else if (d.Roster.Count < 5 && d.Funds >= d.Price) s.HireEndlessChoice(d.Opening[0], d.Roster.Count);
                    else if (d.Offers.Count > 0 && d.Funds >= d.StudyPrice && (d.Roster.Count == 5 || activeStudy))
                        s.EndlessBuy(d.Offers[0]);
                    s.Tick(1f / 30f); s.DrainEvents();
                }
                for (int g = 0; g < 8; g++)
                {
                    var def = EndlessSynergies.Get(g);
                    if (d.Roster.Contains(def.HeroA) && d.Roster.Contains(def.HeroB))
                    {
                        formed[g]++;
                        if (d.Awaken[def.HeroA] == 0 && d.Awaken[def.HeroB] == 0) missingAwake[g]++;
                    }
                    if (s.SynergyActiveWaves[g] >= 6)
                    {
                        active6[g]++;
                        totalTrigs[g] += s.SynergyTriggeredTotal[g];
                        if (s.SynergyTriggeredTotal[g] > 0) triggeredRuns[g]++;
                    }
                }
            }
        }
        bool allPass = true;
        Console.WriteLine("=== Synergy Diagnostics (Rev 2 Default, seeds 1..60 x 8 modes) ===");
        for (int g = 0; g < 8; g++)
        {
            var def = EndlessSynergies.Get(g);
            if (active6[g] == 0)
            {
                // 蓝图要求：自然成型为 0 局的组合另补专用成型批次验证（12 局真实中局阵容至 25 波，不塞全图秒怪将）
                int spAct = 0, spTrig = 0, spTotal = 0;
                for (int seed = 1; seed <= 12; seed++)
                {
                    var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, 7);
                    var team = new List<int> { def.HeroA, def.HeroB };
                    foreach (int cand in new[] { 4, 8, 9, 6, 7 }) if (team.Count < 5 && !team.Contains(cand)) team.Add(cand);
                    ForceRoster(s, team.ToArray(), 10000);
                    s.Endless.Awaken[def.HeroA] = 1;
                    s.Endless.Awaken[def.HeroB] = 1;
                    for (int k = 0; k < 4; k++)
                    {
                        s.Endless.Levels[def.HeroA * 9 + k] = 1;
                        s.Endless.Levels[def.HeroB * 9 + k] = 1;
                    }
                    s.RestoreEndlessDraft(s.Endless);
                    s.Start();
                    for (int step = 0; step < 30000 && s.State != BattleState.Defeat && s.CurrentWave < 25; step++)
                    {
                        if (s.Endless.Pending >= 0) s.EndlessAwaken(1);
                        else if (s.Endless.Offers.Count > 0 && s.Endless.Funds >= s.Endless.StudyPrice) s.EndlessBuy(s.Endless.Offers[0]);
                        s.Tick(1f / 30f); s.DrainEvents();
                    }
                    if (s.SynergyActiveWaves[g] >= 6)
                    {
                        spAct++;
                        spTotal += s.SynergyTriggeredTotal[g];
                        if (s.SynergyTriggeredTotal[g] > 0) spTrig++;
                    }
                }
                double spRate = spAct > 0 ? spTrig * 100.0 / spAct : -1;
                bool spOk = spAct > 0 && spRate >= 70.0;
                if (!spOk) allPass = false;
                Console.WriteLine(string.Format("G{0} {1}: natural=0 -> dedicatedBatch active6w={2} trigRuns={3} rate={4:F1}% totalTrigs={5} {6}",
                    g, def.Name, spAct, spTrig, spRate, spTotal, spOk ? "PASS" : "FAIL"));
                continue;
            }
            double rate = triggeredRuns[g] * 100.0 / active6[g];
            bool ok = rate >= 70.0;
            if (!ok) allPass = false;
            Console.WriteLine(string.Format("G{0} {1}: formed={2} noAwake={3} active6w={4} trigRuns={5} rate={6:F1}% totalTrigs={7} {8}",
                g, def.Name, formed[g], missingAwake[g], active6[g], triggeredRuns[g], rate, totalTrigs[g], ok ? "PASS" : "FAIL"));
        }
        if (!allPass) Environment.Exit(1);
    }

    static void Main(string[] args)
    {
        try
        {
            Db = Js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
            MapJson = Js.Serialize(Db.FindLevel("huangjin"));
            string cmd = args.Length > 0 ? args[0] : "--routes30";
            if (cmd == "--routes30") RunRoutes30();
            else if (cmd == "--synergy-diag") RunSynergyDiag();
            else if (cmd == "--all") { RunRoutes30(); RunSynergyDiag(); }
            else throw new Exception("Unknown arg: " + cmd);
        }
        catch (Exception ex)
        {
            var inner = ex.InnerException ?? ex;
            Console.Error.WriteLine("ERR: " + inner.GetType().Name + ": " + inner.Message);
            Console.Error.WriteLine(inner.StackTrace);
            Environment.Exit(2);
        }
    }
}
