using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

public static class CaptureBaseline
{
    public sealed class Scenario
    {
        public string Name;
        public int Hero, Awaken, NeedK5, NeedK6, NeedK7, Rules;
    }
    public sealed class Sample
    {
        public string Name;
        public int Seed, RulesVersion, Serial;
        public int[] Roster;
        public float Time;
        public EndlessCheckpoint Checkpoint;
        public AdvanceResult Advance;
    }
    public sealed class AdvanceResult
    {
        public float Time, Castle, Funds, Kills, Wave;
        public double[] Damage;
        public int[] KillsByHero, Levels, Awaken;
        public int[] Offers;
        public int Commands;
    }
    private static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 20000000 };

    private static bool Wanted(EndlessDraft d, Scenario sc)
    {
        if (d.CardLevel(sc.Hero, 6) == 0) return false;
        if (sc.NeedK7 > 0 && d.CardLevel(sc.Hero, 7) == 0) return false;
        if (sc.NeedK5 > 0 && d.CardLevel(sc.Hero, 5) == 0) return false;
        return d.Awaken[sc.Hero] == sc.Awaken || sc.Awaken == 0;
    }

    private static Sample TrySeed(GameDatabase db, LevelDefinition template, Scenario sc, int seed, int maxSteps)
    {
        var s = BattleSession.CreateEndless(db, template, seed, 15, sc.Rules);
        if (!s.Endless.Opening.Contains(sc.Hero)) return null;
        if (!s.HireEndlessOpening(sc.Hero)) return null;
        s.Start();
        int focusStep = -1000; bool focusHeld = false; bool recruited = false;
        // 开局余下 100 军功真实召集第二席，和旧样本一致形成两路守城。
        if (s.Endless.Funds >= s.Endless.Price && s.Endless.Guests.Count > 0) recruited = s.HireEndlessNext();
        for (int step = 0; step < maxSteps && s.State == BattleState.Running; step++)
        {
            var d = s.Endless;
            if (d.Pending >= 0)
            {
                if (!s.EndlessAwaken(sc.Awaken <= 0 ? 1 : sc.Awaken)) return null;
            }
            else if (Wanted(d, sc))
            {
                // 达成牌型，等待下一个清波安全断点。
            }
            else
            {
                // 购买真实候选；优先目标武将指定牌，其次补阶触发觉醒。
                int pick = -1, best = int.MaxValue;
                foreach (int id in d.Offers)
                {
                    if (!d.IsLegal(id)) continue;
                    if (id / 9 != sc.Hero) continue;
                    if (sc.Awaken == 0 && id % 9 != 6 && id % 9 != 7) continue;
                    int k = id % 9;
                    int prio = 100;
                    if (k == 6 && d.CardLevel(sc.Hero, 6) == 0) prio = 0;
                    else if (k == 7 && sc.NeedK7 > 0 && d.CardLevel(sc.Hero, 7) == 0) prio = 1;
                    else if (k == 5 && sc.NeedK5 > 0 && d.CardLevel(sc.Hero, 5) == 0) prio = 2;
                    else if (d.HeroTotal(sc.Hero) < 6) prio = 3;
                    if (prio < best) { best = prio; pick = id; }
                }
                if (pick >= 0)
                {
                    if (d.Funds >= EndlessRoster.CardCost) s.EndlessBuy(pick);
                }
                else if (d.CanRefresh && d.Funds >= EndlessRoster.CardCost + EndlessRoster.RefreshCost) s.EndlessRefresh();
            }
            // 真实按住与松开集火命令。
            if (step % 240 == 60)
            {
                focusHeld = s.SetEndlessFocus(new Point2(900, 520), 0);
                focusStep = step;
            }
            else if (focusHeld && step - focusStep >= 90)
            {
                s.ClearEndlessFocus(true);
                focusHeld = false;
            }
            s.Tick(1f / 30f);
            s.DrainEvents();
            if (Environment.GetEnvironmentVariable("CAPTURE_DEBUG") == "1" && step % 300 == 0)
                Console.WriteLine("  " + sc.Name + " seed=" + seed + " step=" + step + " t=" + s.Time.ToString("F1") +
                    " funds=" + d.Funds + " roster=" + d.Roster.Count + " total=" + d.HeroTotal(sc.Hero) +
                    " k5=" + d.CardLevel(sc.Hero, 5) + " k6=" + d.CardLevel(sc.Hero, 6) + " k7=" + d.CardLevel(sc.Hero, 7) +
                    " aw=" + d.Awaken[sc.Hero] + " pending=" + d.Pending + " state=" + s.State + " cp=" + s.CheckpointSerial);
            if (Wanted(d, sc) && d.Roster.Count >= (recruited ? 2 : 1))
            {
                // 等待下一个清波安全断点，确保所有命令都已写入断点。
                int serial = s.CheckpointSerial;
                for (int wait = 0; wait < maxSteps && s.CheckpointSerial == serial && s.State == BattleState.Running; wait++)
                {
                    s.Tick(1f / 30f); s.DrainEvents();
                }
                if (s.CheckpointSerial == serial || s.LastCheckpoint == null) return null;
                var cp = s.LastCheckpoint;
                var sample = new Sample
                {
                    Name = sc.Name, Seed = seed, RulesVersion = d.RulesVersion, Serial = cp.Serial,
                    Roster = (int[])cp.Roster.Clone(), Time = cp.Time,
                    Checkpoint = Js.Deserialize<EndlessCheckpoint>(Js.Serialize(cp))
                };
                var resumed = BattleSession.ContinueEndless(db, template, Js.Deserialize<EndlessCheckpoint>(Js.Serialize(cp)));
                if (resumed == null) return null;
                for (int i = 0; i < 600 && resumed.State == BattleState.Running; i++) { resumed.Tick(1f / 30f); resumed.DrainEvents(); }
                sample.Advance = new AdvanceResult
                {
                    Time = resumed.Time, Castle = resumed.CastleHealth, Funds = resumed.Endless.Funds, Kills = resumed.DefeatedCount, Wave = resumed.CurrentWave,
                    Damage = (double[])resumed.EndlessDamage.Clone(), KillsByHero = (int[])resumed.EndlessKills.Clone(),
                    Levels = (int[])resumed.Endless.Levels.Clone(), Awaken = (int[])resumed.Endless.Awaken.Clone(),
                    Offers = resumed.Endless.Offers.ToArray(), Commands = resumed.LastCheckpoint != null ? resumed.LastCheckpoint.Commands.Length : 0
                };
                return sample;
            }
        }
        return null;
    }

    public static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        int rules = args.Length > 1 ? int.Parse(args[1]) : 2;
        var js = new JavaScriptSerializer { MaxJsonLength = 20000000 };
        var db = js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        string template = js.Serialize(db.FindLevel("huangjin"));
        var level = js.Deserialize<LevelDefinition>(template);
        var scenarios = new[]
        {
            new Scenario { Name = "zhangfei-aw1-k5k6", Hero = 3, Awaken = 1, NeedK5 = 1, NeedK6 = 1, NeedK7 = 0, Rules = rules },
            new Scenario { Name = "zhangfei-aw2-k5k6", Hero = 3, Awaken = 2, NeedK5 = 1, NeedK6 = 1, NeedK7 = 0, Rules = rules },
            new Scenario { Name = "sunshangxiang-aw2-k6k7", Hero = 14, Awaken = 2, NeedK5 = 0, NeedK6 = 1, NeedK7 = 1, Rules = rules },
            new Scenario { Name = "sunshangxiang-aw0-k6k7", Hero = 14, Awaken = 0, NeedK5 = 0, NeedK6 = 1, NeedK7 = 1, Rules = rules }
        };
        foreach (var sc in scenarios)
        {
            Sample found = null; int usedSeed = -1;
            for (int seed = 3; seed < 400 && found == null; seed++)
            {
                found = TrySeed(db, level, sc, seed, 9000);
                if (found != null) usedSeed = seed;
            }
            if (found == null) { Console.WriteLine("FAILED " + sc.Name); Environment.ExitCode = 1; continue; }
            string path = Path.Combine(outDir, sc.Name + "-rules" + rules + ".json");
            File.WriteAllText(path, js.Serialize(found));
            Console.WriteLine("OK " + sc.Name + " seed=" + usedSeed + " time=" + found.Time.ToString("F2") +
                " serial=" + found.Serial + " roster=" + string.Join(",", found.Roster.Select(x => x.ToString()).ToArray()) +
                " levels=[" + string.Join(",", found.Checkpoint.Commands.Where(x => x.Type == 3).Select(x => x.Arg.ToString()).ToArray()) + "]" +
                " advance time=" + found.Advance.Time.ToString("F2") + " kills=" + found.Advance.Kills);
        }
    }
}
