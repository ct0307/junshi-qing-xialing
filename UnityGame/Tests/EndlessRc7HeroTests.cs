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
        int validRevision = EndlessDraft.IsValidCombatRevision(8, revision) ? revision : EndlessDraft.V2CombatRevision;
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

    private static void TestGuanContacts()
    {
        var deep = typeof(BattleSession).GetField("rc7DeepStudyHero", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int route = 1; route <= 2; route++)
        for (int scenario = 0; scenario < 4; scenario++)
        {
            var battle = Create(0, route, EndlessDraft.V2CombatRevisionRc10);
            bool strong = (scenario & 1) != 0;
            if (strong) battle.Enemies[0].Definition = EndlessV2Enemies.Get("boss_lv_bu");
            if (scenario >= 2) deep.SetValue(battle, 0);
            bool triple = route == 2 && strong && scenario >= 2;
            string key = route == 1 ? "v2.guan.ult_a" : "v2.guan.ult_b";
            int main = 0, cuts = 0, hits = 0, marks = 0;
            for (int attack = 0; attack < 4 && cuts == 0; attack++)
            {
                Check((bool)Cast.Invoke(battle, new object[] { 0, 0 }), "关羽出手");
                foreach (BattleEvent ev in battle.DrainEvents())
                {
                    if (ev.ActionKey != key) continue;
                    if (ev.Kind == "v2_effect") marks++;
                    if (ev.Kind == "v2_route_contact")
                    {
                        if (cuts == 0) main = ev.TargetEnemyId;
                        Check(ev.TargetEnemyId == main && ev.Amount == cuts, "主刀锁定同一目标且按段出刀");
                        cuts++;
                    }
                    if (ev.Kind == "hit") hits++;
                }
            }
            Check(marks == 1 && cuts == (triple ? 3 : 1), "每次绝技按实际段数出刀 route=" + route + " scenario=" + scenario + " casts=" + marks + " cuts=" + cuts + " hits=" + hits);
            Check(triple ? main == battle.Enemies[0].Id && hits == 3 : hits > 1, "深研锁将三斩，其余按范围结算");
        }
    }

    private static void TestEcho()
    {
        BattleSession battle = Create(0, 1, EndlessDraft.V2CombatRevision);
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
            Check(echoes == (attack % 3 == 0 ? 1 : 0), "第 3、6、9 次独立残影，第 " + attack + " 击");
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
            var s = Create(hero, route, EndlessDraft.V2CombatRevision);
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

    private static void TestAwakeningRoutes()
    {
        var draft = new EndlessDraft(133, 15, 8);
        int lead = draft.Opening[0];
        Check(draft.HireOpening(lead) && draft.Funds == 40, "赠招不扣研习军功");
        Check(draft.V2.TotalBuys == 0 && draft.V2.Heroes[lead].Rc7PaidCards == 0 &&
            draft.V2.Heroes[lead].BasicCount == 1 && draft.V2.Heroes[lead].BasicLearned[0], "首将仅赠第一招");
        foreach (var offer in draft.V2.Offers)
            Check(offer != null && offer.SkillSlot != 0 && offer.HeroId == lead, "排除已赠招式");
        draft.Earn(1000);
        V2Offer bought;
        Check(draft.V2.BuyOffer(draft, 0, out bought) && draft.Pending < 0, "第二招");
        Check(draft.V2.BuyOffer(draft, 0, out bought) && draft.Pending == lead && draft.V2.TotalBuys == 2, "第三招免费觉醒");
        Check(draft.ChooseAwaken(2) && !draft.ChooseAwaken(1), "觉醒互斥");
        int next = draft.Opening[0];
        Check(draft.HireChoice(next, 1) && draft.V2.Heroes[next].BasicCount == 0, "援军不重复赠招");
        bool rejected = false;
        Check(new EndlessDraft(133, 15, 8, 11).ConfigVersion == "v2.0-rc9", "兼容旧修订 rev11");
        try { new EndlessDraft(133, 15, 8, 14); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "未来未知修订 rev14 必须被拒绝");

        foreach (int h in new[] {1, 5, 7})
        for (int route = 1; route <= 2; route++)
        {
            var game = Create(h, 0, 12);
            var stats = game.Endless.V2.Heroes[h];
            stats.AttackCounter = 1;
            game.Endless.SetPending(h);
            Check(game.EndlessAwaken(route), "选择分支");
            game.DrainEvents();
            int expected = h == 1 ? (route == 1 ? 3 : 4) : h == 5 ? (route == 1 ? 5 : 8) : route == 1 ? 5 : 3;
            for (int count = 2; count <= 6; count++)
            {
                Check((bool)Cast.Invoke(game, new object[] { h, 0 }), "施放");
                var events = game.DrainEvents();
                int hits = 0;
                var targets = new HashSet<int>();
                foreach (var ev in events)
                {
                    if (ev.Kind != "v2_route_contact") continue;
                    Check((int)ev.Amount == hits && ev.ActionKey.EndsWith(route == 1 ? "ult_a" : "ult_b"), "命中序号与路线");
                    targets.Add(ev.TargetEnemyId);
                    hits++;
                }
                bool active = count == 2 || count == 6;
                Check(hits == (active ? expected : 0), "提前释放后抵扣第3击，第6击恢复");
                if (active) Check(targets.Count == (route == 2 && h != 5 ? 1 : expected), "目标数");
            }
            var fragile = Create(h, route, 12);
            foreach (var enemy in fragile.Enemies) enemy.Health = 1f;
            Cast.Invoke(fragile, new object[] { h, 0 });
            Check(fragile.DrainEvents().Exists(x => x.Kind == "v2_route_contact"), "小兵不能被普攻提前清空");
        }

        var fire = Create(2, 0, 12);
        fire.Endless.V2.Heroes[2].BasicLearned[4] = true;
        int bursts = 0;
        for (int i = 0; i < 600; i++)
        {
            fire.Tick(1f / 30);
            foreach (var ev in fire.DrainEvents())
                if (ev.Kind == "v2_effect" && ev.ActionKey == "v2.zhou.burnout") bursts++;
        }
        Check(bursts > 0 && bursts <= fire.EndlessCasts[2], "旧火场提前移除亦能触发一次燃尽");
    }

    public static int Main()
    {
        try
        {
            TestAwakeningRoutes();
            TestGuanContacts();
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
