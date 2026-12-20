using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 按修前 AdvanceView 的 freeze>0 直接 return 逻辑，在同一 v2 规则流与固定帧序列上复算少调次数。
public static class LegacyClockProbe
{
    private static string Run(GameDatabase db, LevelDefinition template, int speed, bool feedback)
    {
        int seed = 1;
        // 与 Unity 夹具一致搜索开局含关羽的种子。
        while (!new EndlessDraft(seed).Opening.Contains(0)) seed++;
        var s = BattleSession.CreateEndless(db, template, seed, 15, 2);
        s.HireEndlessOpening(0);
        var d = s.Endless;
        d.Roster.Clear();
        int[] heroes = { 0, 1, 2, 3, 10 };
        foreach (int h in heroes) d.Roster.Add(h);
        foreach (int h in heroes)
        {
            d.Awaken[h] = 2;
            for (int k = 0; k < 9; k++) d.Levels[h * 9 + k] = k < 3 ? 3 : 1;
        }
        s.RestoreEndlessDraft(d);
        s.Start();
        s.DrainEvents();
        int frames = 1800, skipped = 0, ticks = 0;
        float dt = 1f / 30f, freeze = 0, shake = 0, lastHit = 0, hitFreezeAt = 0, lastKill = -999, quietUntil = 0;
        int streak = 0, streakTier = 0;
        for (int frame = 0; frame < frames && s.State == BattleState.Running; frame++)
        {
            if (feedback && freeze > 0) { freeze -= dt; skipped++; continue; }
            s.Tick(dt * speed); ticks++;
            var events = s.DrainEvents();
            foreach (var e in events)
            {
                if (e.Kind == "hit")
                {
                    if (s.Time > lastHit)
                    {
                        lastHit = s.Time + .042f;
                        if (s.Time >= hitFreezeAt && shake <= 0)
                        {
                            freeze = .022f; shake = Math.Max(shake, .07f); hitFreezeAt = s.Time + .22f;
                        }
                    }
                }
                else if (e.Kind == "kill")
                {
                    if (s.Time - lastKill > .52f) { streak = 0; streakTier = 0; }
                    lastKill = s.Time; streak++;
                    int tier = streak >= 60 ? 4 : streak >= 40 ? 3 : streak >= 25 ? 2 : streak >= 12 ? 1 : 0;
                    if (tier > streakTier && s.Time >= quietUntil)
                    {
                        streakTier = tier;
                        freeze = Math.Min(.085f, .022f + streak * .0014f);
                        shake = Math.Min(.32f, .09f + streak * .0046f);
                        quietUntil = s.Time + .72f;
                    }
                }
                else if (e.Kind == "wave") { streak = 0; streakTier = 0; }
            }
            if (shake > 0) shake = Math.Max(0, shake - dt);
        }
        return "speed=" + speed + " feedback=" + feedback + " frames=1800 ticks=" + ticks + " skipped=" + skipped +
            " steps=" + s.SimulationSteps + " time=" + s.Time.ToString("F3") + " kills=" + s.DefeatedCount + " state=" + s.State;
    }
    public static void Main()
    {
        var js = new JavaScriptSerializer { MaxJsonLength = 20000000 };
        var db = js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        string json = js.Serialize(db.FindLevel("huangjin"));
        Console.WriteLine(Run(db, js.Deserialize<LevelDefinition>(json), 1, true));
        Console.WriteLine(Run(db, js.Deserialize<LevelDefinition>(json), 2, true));
        Console.WriteLine(Run(db, js.Deserialize<LevelDefinition>(json), 1, false));
        Console.WriteLine(Run(db, js.Deserialize<LevelDefinition>(json), 2, false));
    }
}
