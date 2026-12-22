using System;
using System.Collections.Generic;
using YanyiSandpan.Domain;

internal static partial class EndlessRc7Audit
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void TestAuditPlan()
    {
        List<Trial> main = Plan("strategies", 1, 60, -1);
        Require(main.Count == 360, "六种策略各有 60 局");
        var keys = new HashSet<string>();
        foreach (Trial trial in main)
            Require(keys.Add(trial.Strategy + ":" + trial.Seed), "每个策略及种子组合仅出现一次");
        List<Trial> hero = Plan("heroes", 1, 20, -1);
        Require(hero.Count == 600, "15 将两路配对，各使用相同的 20 个种子");
        keys.Clear();
        foreach (Trial trial in hero)
        {
            Require(trial.FixedRoster != null && trial.FixedRoster.Length == 5 &&
                new HashSet<int>(trial.FixedRoster).Count == 5, "固定阵容应为五名不同武将");
            Require(trial.Captain == trial.FixedRoster[0], "指定主将先入局");
            Require(keys.Add(trial.Seed + ":" + trial.Captain + ":" + trial.Route), "武将组合有唯一键");
        }
        List<Trial> variants = Plan("controls", 1, 60, -1);
        Require(variants.Count == 120, "单独追加同种子的手动集火与普通波对照");

        var beginner = new V2Offer { IsBasicSkill = true, Quality = EndlessV2Quality.Common, HeroId = 0 };
        var precious = new V2Offer { Quality = EndlessV2Quality.Precious, HeroId = 1 };
        Require(ScoreOffer(precious) > ScoreOffer(beginner), "公共品质评分保持优质牌优先");
        Require(BudgetedRefresh(0, 0, 17, 160, 100, true, 18) &&
            !BudgetedRefresh(1, 0, 17, 160, 100, true, 18),
            "同预算策略每次购买前至多允许一次付费刷新");
        Require(QuoteCsv("甲,乙\"") == "\"甲,乙\"\"\"", "CSV 引号与逗号必须可逆解析");
        Console.WriteLine("RC7_AUDIT_SELF_TEST OK strategies=360 heroes=600 controls=120");
    }
}
