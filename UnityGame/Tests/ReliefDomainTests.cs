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

        Console.WriteLine("Relief领域测试：通过 {0}，失败 {1}", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}
