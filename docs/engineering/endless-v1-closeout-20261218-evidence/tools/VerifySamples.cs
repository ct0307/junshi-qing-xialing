using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

public static class VerifySamples
{
    public sealed class Sample
    {
        public string Name; public int Seed, RulesVersion, Serial; public int[] Roster; public float Time;
        public EndlessCheckpoint Checkpoint; public AdvanceResult Advance;
    }
    public sealed class AdvanceResult
    {
        public float Time, Castle, Funds, Kills, Wave; public double[] Damage; public int[] KillsByHero, Levels, Awaken, Offers; public int Commands;
    }
    private static bool SameAdvance(AdvanceResult a, BattleSession s)
    {
        return Math.Abs(a.Time - s.Time) < .001f && a.Castle == s.CastleHealth && a.Funds == s.Endless.Funds &&
            a.Kills == s.DefeatedCount && a.Wave == s.CurrentWave && a.Commands == (s.LastCheckpoint != null ? s.LastCheckpoint.Commands.Length : 0) &&
            a.Damage.SequenceEqual(s.EndlessDamage) && a.KillsByHero.SequenceEqual(s.EndlessKills) &&
            a.Levels.SequenceEqual(s.Endless.Levels) && a.Awaken.SequenceEqual(s.Endless.Awaken) && a.Offers.SequenceEqual(s.Endless.Offers);
    }
    public static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : ".";
        var js = new JavaScriptSerializer { MaxJsonLength = 40000000 };
        var db = js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        string template = js.Serialize(db.FindLevel("huangjin"));
        int failed = 0;
        foreach (string file in Directory.GetFiles(dir, "*.json"))
        {
            string name = Path.GetFileName(file);
            if (!name.Contains("-rules") || !name.EndsWith(".json")) continue;
            var sample = js.Deserialize<Sample>(File.ReadAllText(file));
            if (sample == null || sample.Checkpoint == null) { Console.WriteLine("BAD " + name); failed++; continue; }
            var resumed = BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), sample.Checkpoint);
            if (resumed == null) { Console.WriteLine("FAIL-RESUME " + name); failed++; continue; }
            bool basic = resumed.Endless.RulesVersion == sample.Checkpoint.DraftRules &&
                resumed.DefeatedCount == sample.Checkpoint.Kills && resumed.CastleHealth == sample.Checkpoint.Castle &&
                resumed.CurrentWave == sample.Checkpoint.Wave && resumed.Endless.Funds == sample.Checkpoint.Funds;
            for (int i = 0; i < 600 && resumed.State == BattleState.Running; i++) { resumed.Tick(1f / 30f); resumed.DrainEvents(); }
            bool adv = SameAdvance(sample.Advance, resumed);
            Console.WriteLine((basic && adv ? "PASS " : "FAIL ") + name + " rules=" + sample.Checkpoint.DraftRules + " cpTime=" + sample.Checkpoint.Time.ToString("F2") +
                " advTime=" + resumed.Time.ToString("F2") + " kills=" + resumed.DefeatedCount + "/" + sample.Advance.Kills +
                " funds=" + resumed.Endless.Funds + "/" + sample.Advance.Funds);
            if (!(basic && adv)) failed++;
        }
        Console.WriteLine("sample verify failed=" + failed);
        if (failed > 0) Environment.ExitCode = 1;
    }
}
