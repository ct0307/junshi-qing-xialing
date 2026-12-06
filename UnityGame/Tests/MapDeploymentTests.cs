using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class MapDeploymentTests
{
    private static int count;
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); count++; }
    private static GameDatabase Fixture(string path)
    {
        GameDatabase db = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<GameDatabase>(File.ReadAllText(path));
        LevelDefinition level = db.Levels[0];
        level.Deployment = new DeploymentDefinition { Enabled = true, Minimum = new Point2(100, 180), Maximum = new Point2(900, 820),
            Step = 40, RoadClearance = 60, UnitSeparation = 120, ProjectionY = .67f };
        level.Routes = new List<RouteDefinition> { new RouteDefinition { Id = "north", Points = new List<Point2> { new Point2(0, 500), new Point2(1000, 500) } } };
        level.Slots = new List<SlotDefinition> {
            new SlotDefinition { Id = 10000, Position = new Point2(300, 300) },
            new SlotDefinition { Id = 10001, Position = new Point2(340, 300) },
            new SlotDefinition { Id = 10002, Position = new Point2(620, 300) },
            new SlotDefinition { Id = 10003, Position = new Point2(620, 500) }
        };
        level.Waves = new List<WaveDefinition>();
        level.InitialGold = 2000;
        return db;
    }
    private static void Rules(string path)
    {
        GameDatabase db = Fixture(path); LevelDefinition level = db.Levels[0];
        string first = level.RecommendedRoster[0], second = level.RecommendedRoster[1];
        var battle = new BattleSession(db, level, level.RecommendedRoster, true);
        Check(DeploymentRules.FindNearest(level, new Point2(309, 304)) == 10000, "指针应吸附邻近网格");
        Check(DeploymentRules.FindNearest(level, new Point2(700, 700)) == -1, "不能跨大片空地自动跳位");
        Check(!DeploymentRules.IsLegal(level, new Point2(620, 500)), "道路禁放");
        Check(!DeploymentRules.IsLegal(level, new Point2(float.NaN, 300)), "非法坐标禁放");
        Check(battle.TryRecruit(first, 10000) == null, "正常招募");
        int gold = battle.Gold; int actions = battle.GetRaceSnapshot().Actions.Count;
        Check(battle.TryRecruit(second, 10001) != null && battle.Gold == gold && !battle.IsRecruited(second), "邻格不能挤入且拒绝操作不能扣钱");
        Check(battle.TryRecruit(second, 10003) != null && battle.Gold == gold, "伪造道路槽也不能绕过规则");
        Check(battle.TryMoveHero(10000, 10002) == null && battle.Heroes[0].SlotId == 10002, "备战移动保持英雄身份");
        Check(battle.Heroes.Count == 1 && battle.Gold == gold && battle.GetRaceSnapshot().Actions.Count == actions + 1, "调位不改资源且只记录一次");
        Check(battle.TryRecruit(second, 10000) == null, "离开后的区域可被其他将使用");
        gold = battle.Gold; actions = battle.GetRaceSnapshot().Actions.Count;
        Check(battle.TryMoveHero(10002, 10001) != null && battle.Heroes[0].SlotId == 10002 && battle.Gold == gold && battle.GetRaceSnapshot().Actions.Count == actions, "失败移动不能部分修改状态");
        Check(battle.TryUpgrade(10002) == null && battle.Heroes[0].Level == 2, "新位置仍能升级");
        battle.Start(); Check(battle.TryMoveHero(10002, 10001) != null, "开战后禁止移动");
        Check(battle.RuleVersion.Contains("army"), "保留军势规则后缀");
        level.Deployment.BlockedAreas.Add(null);
        Check(!DeploymentRules.ValidDefinition(level.Deployment), "空禁放区必须拒绝");
        Check(!DeploymentRules.IsLegal(level, new Point2(300, 300)), "损坏配置不能落将或抛出空引用");
        level.Deployment.BlockedAreas[0] = new DeploymentBlock { Minimum = new Point2(500, 500), Maximum = new Point2(300, 300) };
        Check(!DeploymentRules.ValidDefinition(level.Deployment), "颠倒的禁放区边界必须拒绝");
        level.Deployment.BlockedAreas[0] = new DeploymentBlock { Minimum = new Point2(float.NaN, 200), Maximum = new Point2(500, 500) };
        Check(!DeploymentRules.ValidDefinition(level.Deployment), "非有限禁放区边界必须拒绝");
        level.Deployment.BlockedAreas[0] = new DeploymentBlock { Minimum = new Point2(280, 280), Maximum = new Point2(320, 320) };
        Check(DeploymentRules.ValidDefinition(level.Deployment) && !DeploymentRules.IsLegal(level, new Point2(300, 300)), "有效禁放区必须阻挡落将");
    }
    private static void Catalog(string path, string baseline)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        GameDatabase db = json.Deserialize<GameDatabase>(File.ReadAllText(path));
        GameDatabase old = json.Deserialize<GameDatabase>(File.ReadAllText(baseline));
        Check(CatalogValidator.Validate(db).Count == 0, "新目录须通过领域校验");
        // 预热 .NET Framework JavaScriptSerializer 反射字段顺序缓存，避免首次与二次序列化字段排列偶发差异
        json.Serialize(db);
        Check(json.Serialize(db.Heroes) == json.Serialize(old.Heroes) && json.Serialize(db.Enemies) == json.Serialize(old.Enemies), "武将敌军数值不能改变");
        foreach (LevelDefinition level in db.Levels) {
            LevelDefinition previous = old.FindLevel(level.Id);
            Check(json.Serialize(level.Waves) == json.Serialize(previous.Waves), "出兵保持不变：" + level.Id);
            Check(level.InitialGold == previous.InitialGold && level.IncomePerSecond == previous.IncomePerSecond, "经济保持不变");
            Check(level.Deployment != null && level.Slots.Count > 100, "自由部署区域须有足够网格");
            Check(level.CombatRuleVersion == "map-grid-20261126-v1", "新成绩版本隔离");
            foreach (SlotDefinition slot in level.Slots) {
                Check(DeploymentRules.IsLegal(level, slot.Position), "配置有非法槽：" + level.Id + "/" + slot.Id);
                Check(DeploymentRules.FindNearest(level, slot.Position) == slot.Id, "网格中心映射稳定");
            }
            Check(level.Routes.Select(r => r.Points[r.Points.Count - 1]).All(p => Point2.Distance(p, level.Routes[0].Points.Last()) < .01f), "路线终点一致");
        }
    }
    public static int Main(string[] args)
    {
        try { Rules(args[0]); if (args.Length > 1) Catalog(args[1], args[0]); Console.WriteLine("地图部署：通过 " + count + " 项断言。"); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
