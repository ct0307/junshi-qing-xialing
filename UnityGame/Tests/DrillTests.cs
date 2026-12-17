using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class DrillTests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) { Console.WriteLine(reason); throw new Exception(reason); }
    }

    public static void Main()
    {
        var json = new JavaScriptSerializer { MaxJsonLength = 10000000 };
        var db = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        var source = db.FindLevel("huangjin");
        string template = json.Serialize(source);
        for (int path = 0; path < 3; path++)
        {
            var level = json.Deserialize<LevelDefinition>(template);
            BattleSession.BuildDrill(level);
            Func<DrillSave, BattleSession> create = saved =>
            {
                var session = new BattleSession(db, level, level.RecommendedRoster, true, 1u);
                foreach (var pair in session.SuggestPrepFormation(level.RecommendedRoster))
                    Check(session.TryRecruit(pair.Key, pair.Value) == null, "布阵失败");
                session.StartDrill(saved);
                return session;
            };
            var effects = new HashSet<string>();
            var s = create(null);
            Check(s.Heroes.Count == 10, "演武阵容错误");
            var preview = new List<Point2>();
            float radius = s.PreviewStone(level.Routes[0].Points[2], preview);
            Check(preview.Count >= 2 && Math.Abs(radius - 110) < .01f, "滚石预览错误");
            if (path == 0)
            {
                var trial = create(null);
                while (trial.DrillLevel < 1 && trial.Time < 20) trial.Tick(.1f);
                Check(trial.DrillRank(0) == 1, "默认起手错误");
                trial.PreferDrillPath(1);
                while (trial.DrillLevel < 2 && trial.Time < 30)
                {
                    trial.FocusPoint = trial.Enemies.Count > 0 ? (Point2?)trial.Enemies[0].Position : null;
                    trial.Tick(.1f);
                }
                trial.FocusPoint = null;
                Check(trial.DrillRank(0) == 1 && trial.DrillRank(1) == 1, "更换流派损失已获能力");
            }
            else s.PreferDrillPath(path);
            s.SetPaused(true);
            s.Tick(.1f);
            Check(s.Time == 0, "暂停未冻结");
            s.SetPaused(false);
            bool resumed = false;
            int wave = 0;
            for (int i = 0; i < 36000 && s.State == BattleState.Running; i++)
            {
                s.Tick(.1f);
                foreach (BattleEvent item in s.DrainEvents())
                    if (item.Kind.StartsWith("drill_", StringComparison.Ordinal)) effects.Add(item.Kind);
                Check(s.State != BattleState.TacticDraft && s.State != BattleState.Victory, "自动战斗中断");
                if (s.CurrentWave == wave) continue;
                wave = s.CurrentWave;
                if (path == 0 && (wave % 24 == 1 || wave == 2)) Console.WriteLine("wave {0} time {1:F1} kills {2} leaks {3} rank {4} boss {5:F0}", wave, s.Time, s.DefeatedCount, s.LeakedCount, s.DrillLevel, s.ChiefDamage);
                if (wave == 2) Check(s.DrillRank(path) > 0, "首波未成长");
                if (wave == 7)
                    Check(s.DefeatedCount > 200 && s.ChiefDamage > 0 && s.LeakedCount == 0 && s.DrillLevel >= 5, "首领战后成长异常");
                if (wave == 8 && path == 1 && !resumed)
                {
                    var saved = json.Deserialize<DrillSave>(json.Serialize(s.Checkpoint));
                    s = create(saved);
                    Check(s.CurrentWave == 7 && s.DefeatedCount == saved.Kills && s.PickedTactics.Count == 1 && s.DrillRank(path) == saved.Ranks[path], "续守失败");
                    Check(s.Heroes.Select(h => h.Level).SequenceEqual(saved.Levels) && s.CastleHealth == saved.Castle &&
                        s.Time == saved.Time && s.ChiefDamage == saved.Damage && s.PeakChain == saved.Chain &&
                        s.StratagemCharge == saved.Charge && s.Gold == saved.Gold, "战局恢复不完整");
                    resumed = true;
                }
            }
            Console.WriteLine("path {0} wave {1} time {2:F1} kills {3} leaks {4} chain {5} end {6}", path, wave, s.Time, s.DefeatedCount, s.LeakedCount, s.PeakChain, s.State);
            Check(wave > 36 && s.State == BattleState.Defeat && s.CastleHealth <= 0, "连续守关或城破结算错误");
            Check(effects.IsSupersetOf(new [] { "drill_slash", "drill_return", "drill_arrow", "drill_fire" }), "流派表现未触发");
            Check(path != 1 || resumed, "没有续守");
            Check(s.TacticDraftTriggeredCount == 3 && s.PeakChain > 0 && s.ChiefDamage > 0 && s.StratagemCastCount > 0 && s.Heroes.Any(h => h.Level > 1), "自动作战失败");
        }
        Check(BattleSession.DrillWave(600).Groups.Sum(g => g.Count) <= 106, "后期兵量失控");
        Check(template == json.Serialize(source), "战役配置被改动");
    }
}
