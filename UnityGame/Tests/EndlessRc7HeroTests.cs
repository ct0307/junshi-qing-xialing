using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessRc7HeroTests
{
    private static readonly MethodInfo Cast = typeof(BattleSession).GetMethod("CastEndlessV2", BindingFlags.Instance | BindingFlags.NonPublic);
    private static int passed;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        passed++;
    }

    private static BattleSession Create(int hero, int route, int revision)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var database = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        var map = json.Deserialize<LevelDefinition>(json.Serialize(database.FindLevel("huangjin")));
        var session = BattleSession.CreateEndless(database, map, 42, 15, 8);
        int validRevision = EndlessDraft.IsValidCombatRevision(8, revision) ? revision : 8;
        var draft = new EndlessDraft(42, 15, 8, validRevision);
        draft.Roster.Add(hero);
        draft.Awaken[hero] = route;
        Check(session.RestoreEndlessDraft(draft), "装入指定修订的武将夹具");
        if (validRevision != revision)
            typeof(EndlessDraft).GetProperty("CombatRevision").GetSetMethod(true).Invoke(draft, new object[] { revision });
        session.Start();
        session.Enemies.Clear();
        for (int i = 0; i < 8; i++)
        {
            session.Enemies.Add(new EnemyUnit
            {
                Id = 9001 + i, Definition = database.FindEnemy("infantry"), Route = map.Routes[0],
                Position = new Point2(830f + i * 15f, 400f), Travelled = 400f + i * 15f, RouteLength = 1000f,
                Health = 50000f, MaxHealth = 50000f, MoveSpeed = 1f, SpawnWave = 1
            });
        }
        return session;
    }

    private static void TestEcho()
    {
        for (int revision = 8; revision <= 9; revision++)
        {
            BattleSession battle = Create(0, 1, revision);
            battle.Endless.V2.Heroes[0].HasMythicEchoUlt = true;
            for (int attack = 1; attack <= 9; attack++)
            {
                Check((bool)Cast.Invoke(battle, new object[] { 0, 0 }), "主动攻击必须出手");
                int echoes = 0;
                foreach (BattleEvent ev in battle.DrainEvents())
                {
                    if (ev.Kind != "hit" || ev.ActionKey != "v2.rc7.echo") continue;
                    Check(ev.CritTier == 0, "额外残影不暴击");
                    echoes++;
                }
                Check(echoes == (revision == 9 && attack % 3 == 0 ? 1 : 0), "第 3、6、9 次独立残影，修订 " + revision + " 第 " + attack + " 击");
            }
        }
    }

    private static void TestRosterScenarios()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var specialized = typeof(BattleSession).GetField("rc7CaptainMilestones", flags);
        var deep = typeof(BattleSession).GetField("rc7DeepStudyHero", flags);
        for (int hero = 0; hero < EndlessRoster.MaxPool; hero++)
        for (int route = 1; route <= 2; route++)
        for (int scenario = 0; scenario < 3; scenario++)
        {
            var s = Create(hero, route, 9);
            Check(s.SetRc7Captain(hero), "所有 15 名上阵武将均可任主将");
            specialized.SetValue(s, 2);
            deep.SetValue(s, hero);
            s.DrainEvents();
            if (scenario == 1)
            {
                s.Enemies[0].Definition = EndlessV2Enemies.Get("cavalry");
                s.Enemies[0].Progress = .9f;
                s.Enemies[0].Travelled = 900f;
            }
            if (scenario == 2)
            {
                s.Enemies[0].Definition = EndlessV2Enemies.Get("boss_lv_bu");
                s.Enemies[1].Definition = EndlessV2Enemies.Get("boss_dong_zhuo");
                s.Enemies[1].V2Shield = 320f;
                s.Enemies[1].WarningUntil = s.Time + 1.2f;
            }
            var actions = new HashSet<string>();
            for (int i = 0; i < 6; i++)
            {
                Check((bool)Cast.Invoke(s, new object[] { hero, 0 }), "三类战况及双觉醒路线均能出手");
                foreach (BattleEvent ev in s.DrainEvents())
                {
                    if (!string.IsNullOrEmpty(ev.ActionKey)) actions.Add(ev.ActionKey);
                    if (ev.Kind == "hit" && ev.ActionKey != null && ev.ActionKey.StartsWith("v2.rc7.", StringComparison.Ordinal))
                        Check(ev.CritTier == 0, "专精、进阶和后期额外段无独立暴击");
                }
            }
            Check(actions.Contains("v2.rc7.specialty") && s.EndlessDamage[hero] > 0, "专精可触发且战斗有效");
            if (scenario == 1) Check(s.Rc7SuccessfulRetargets > 0, "86% 临城始终优先");
        }
    }

    public static int Main()
    {
        try
        {
            TestEcho();
            TestRosterScenarios();
            Console.WriteLine("EndlessRc7HeroTests passed=" + passed);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message + "\n" + error.StackTrace);
            return 1;
        }
    }
}
