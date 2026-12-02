using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class ReliefDomainTests
{
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    private static int passed, failed;

    private static void Run(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("通过：" + name); }
        catch (Exception e) { failed++; Console.WriteLine("失败：" + name + " -> " + e.Message); }
    }

    private static void Require(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static GameDatabase LoadTopology()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../Assets/Resources/Game/database-topology.json");
        if (!File.Exists(path)) path = "UnityGame/Assets/Resources/Game/database-topology.json";
        return Json.Deserialize<GameDatabase>(File.ReadAllText(path));
    }

    public static int Main()
    {
        Run("旧版拓扑目录默认不启用解压扩展并校验通过", delegate {
            GameDatabase db = LoadTopology();
            foreach (LevelDefinition lv in db.Levels)
            {
                Require(lv.WavePacing == null || !lv.WavePacing.Enabled, "旧关卡不应误启用 WavePacing");
                Require(lv.Stratagem == null || !lv.Stratagem.Enabled, "旧关卡不应误启用 Stratagem");
                Require(lv.FactionCombo == null || !lv.FactionCombo.Enabled, "旧关卡不应误启用 FactionCombo");
            }
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count == 0, "旧目录应通过校验: " + string.Join("; ", errors.ToArray()));
        });

        Run("启用非法计策或波次衔接参数时校验报错", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition hj = db.FindLevel("huangjin");
            hj.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = -1, CountdownSeconds = 0 };
            hj.Stratagem = new StratagemDefinition { Enabled = true, Id = "", MaxCharge = 0, AutoDelaySeconds = 0 };
            hj.FactionCombo = new FactionComboDefinition { Enabled = true, TwoHeroCooldown = 0, FourHeroCooldown = 0 };
            List<string> errors = CatalogValidator.Validate(db);
            Require(errors.Count >= 3, "预期捕获至少3条配置错误，实际=" + errors.Count);
        });

        Run("波次出完且余敌不超过阈值且无Boss时提前倒计时且不重复发收益", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "第一波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "第二波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 2, Interval = 0.2f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var roster = new List<string> { "lu_su" };
            var session = new BattleSession(db, lv, roster, true);
            session.TryRecruit("lu_su", lv.Slots[0].Id);
            int startGold = session.Gold;
            session.Start();
            // 推进 0.5 秒：第1波 2 名步兵已全部刷出(pending为空)且场上 2 <= 3 且无 Boss，应提前进入第2波倒计时
            session.Tick(0.5f);
            Require(!session.IsWaveActive, "应已进入波间提前倒计时");
            Require(session.NextWaveCountdown <= 3.1f && session.NextWaveCountdown >= 2.4f, "倒计时应为约3秒，实际=" + session.NextWaveCountdown);
            int supplyCount = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal)) supplyCount++;
            Require(supplyCount == 1 && session.Gold >= startGold + 15, "鲁肃波末收益应只发1次，实际=" + supplyCount);
            // 清光残敌不应二次触发波末收益
            session.Tick(3.5f);
            Require(session.CurrentWave == 2 && session.IsWaveActive, "3秒后应开启第2波");
            int secondWaveEarlySupply = 0;
            foreach (BattleEvent e in session.DrainEvents())
                if (e.Kind == "notice" && e.Text.StartsWith("鲁肃补给军饷", StringComparison.Ordinal)) secondWaveEarlySupply++;
            Require(secondWaveEarlySupply == 0, "清光前一波残敌不应二次触发波末收益");
        });

        Run("场上有Boss时即使余敌<=3也不提前倒计时", delegate {
            GameDatabase db = LoadTopology();
            LevelDefinition lv = db.FindLevel("huangjin");
            lv.Waves = new List<WaveDefinition> {
                new WaveDefinition { Name = "首领波", StartDelay = 0f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "boss_zhang_jiao", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }},
                new WaveDefinition { Name = "后波", StartDelay = 10f, Groups = new List<SpawnGroup> {
                    new SpawnGroup { EnemyId = "infantry", RouteId = lv.Routes[0].Id, Count = 1, Interval = 1f, Delay = 0f, HealthScale = 1f, SpeedScale = 1f }
                }}
            };
            lv.WavePacing = new WavePacingDefinition { Enabled = true, EarlyCountdownThreshold = 3, CountdownSeconds = 3f };
            var session = new BattleSession(db, lv, new List<string>(lv.RecommendedRoster), true);
            session.Start();
            session.Tick(1f);
            Require(session.IsWaveActive, "场上有Boss时应保持波次活跃，不得提前倒计时");
        });

        Console.WriteLine("Relief领域测试：通过 {0}，失败 {1}", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}
