using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessRc7EnemyTests
{
    private static int assertions;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        assertions++;
    }

    private static object Call(BattleSession session, string method, params object[] args)
    {
        var hook = typeof(BattleSession).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        Check(hook != null, "缺少敌将机制入口 " + method);
        return hook.Invoke(session, args);
    }

    private static void At(BattleSession session, float time)
    {
        typeof(BattleSession).GetProperty("Time").GetSetMethod(true).Invoke(session, new object[] { time });
    }

    private static int EnemyCounter(EnemyUnit enemy, string name)
    {
        var field = typeof(EnemyUnit).GetField(name);
        Check(field != null, "缺少敌将状态 " + name);
        return (int)field.GetValue(enemy);
    }

    private static EnemyUnit Spawn(BattleSession session, RouteDefinition route, string id, float distance = 180, int wave = 30)
    {
        return (EnemyUnit)Call(session, "Spawn", EndlessV2Enemies.Get(id), route, 5f, 1f, distance, wave);
    }

    private static void Advance(BattleSession session, EnemyUnit enemy, float time)
    {
        At(session, time);
        Call(session, "AdvanceRc6Skill", enemy);
    }

    private static void CheckWave()
    {
        var old = BattleSession.BuildV2Wave(30, 8);
        var next = BattleSession.BuildV2Wave(30, 9);
        var chief = next.Groups.Find(x => x.EnemyId == "boss_lv_bu");
        var deputy = next.Groups.Find(x => x.EnemyId == "boss_dong_zhuo");
        Check(chief != null && deputy != null && chief.Delay == 6 && deputy.Delay == 10.6f,
            "第 30 波保留吕布与董卓和入场时间");
        Check(Math.Abs(deputy.HealthScale / chief.HealthScale - .55f) < .0001f,
            "RC7 董卓按主将 55% 计血");
        Check(Math.Abs(old.Groups.Find(x => x.EnemyId == "boss_dong_zhuo").HealthScale / deputy.HealthScale - 1.25f) < .0001f,
            "RC6 董卓仍使用原额外血量");
    }

    public static int Main()
    {
        try
        {
            CheckWave();
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var db = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
            var map = json.Deserialize<LevelDefinition>(json.Serialize(db.FindLevel("huangjin")));
            var create = typeof(BattleSession).GetMethod("CreateEndlessWithRevision", BindingFlags.Static | BindingFlags.NonPublic);
            var session = (BattleSession)create.Invoke(null, new object[] { db, map, 555, 15, 8, 9 });
            var route = map.Routes[0];
            Check(session.Endless.CombatRevision == 9, "敌将测试使用 rev9");
            var chief = Spawn(session, route, "boss_lv_bu", 220);
            var deputy = Spawn(session, route, "boss_dong_zhuo", 240);
            chief.Health = chief.MaxHealth * .49f;
            Advance(session, deputy, 1);
            Check(deputy.WarningUntil == 0, "待发的半血无双优先于暴敛");
            Advance(session, chief, 1);
            Check(Math.Abs(chief.WarningUntil - 2.5f) < .001f, "无双预警 1.5 秒");
            Advance(session, deputy, 2.4f);
            Check(deputy.WarningUntil == 0, "双将蓄势互斥");
            Advance(session, chief, 2.5f);
            Advance(session, deputy, 3.9f);
            Check(deputy.WarningUntil == 0, "双将结算后间隔 1.5 秒");
            Advance(session, deputy, 4.0f);
            Check(deputy.WarningUntil > 4 && EnemyCounter(deputy, "Rc7HealStacks") == 0, "暴敛启动后可累计回血");
            var expendable = Spawn(session, route, "infantry", 240);
            Call(session, "Kill", expendable, null);
            Check(EnemyCounter(deputy, "Rc7HealStacks") == 1, "紫圈内非召唤小兵死亡计一层");
            Call(session, "RecordRc7Hit", 0, deputy, deputy.MaxHealth * .08f, false);
            Check(deputy.WarningUntil == 0 && session.DrainEvents().Exists(e => e.Kind == "rc7_interrupt" && e.TargetEnemyId == deputy.Id),
                "打掉董卓 8% 生命立即打断");
            session.Enemies.Clear();
            var xu = Spawn(session, route, "boss_xu_chu", wave: 24);
            Advance(session, xu, 5);
            Advance(session, xu, 6.25f);
            Check(Math.Abs(xu.V2Shield / xu.MaxHealth - .16f) < .0001f, "铁壁护盾为最大生命 16%");
            float shield = xu.V2Shield;
            float passed = (float)Call(session, "AbsorbRc7Shield", xu, shield + 4f, 1f);
            Check(Math.Abs(passed - 4f) < .001f && xu.V2Shield == 0 && xu.StunUntil > session.Time, "盾破时停步且溢出转血");
            Check(Math.Abs((float)Call(session, "Rc7DamageMultiplier", xu) - 1.2f) < .001f, "盾破后 20% 易伤");
            var meng = Spawn(session, route, "boss_meng_huo");
            Check(EnemyCounter(meng, "Rc7LivesRemaining") == 2, "孟获登场两命结");
            meng.Health = 0;
            Check((bool)Call(session, "Rc6Revive", meng) && Math.Abs(meng.Health / meng.MaxHealth - .23f) < .001f, "孟获首段恢复 23%");
            meng.Health = 0;
            Check((bool)Call(session, "Rc6Revive", meng) && Math.Abs(meng.Health / meng.MaxHealth - .12f) < .001f && meng.V2Shield > 0, "孟获次段恢复 12% 并获短盾");
            meng.Health = 0;
            Check(!(bool)Call(session, "Rc6Revive", meng), "孟获最终击杀");
            Console.WriteLine("EndlessRc7EnemyTests passed=" + assertions);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
