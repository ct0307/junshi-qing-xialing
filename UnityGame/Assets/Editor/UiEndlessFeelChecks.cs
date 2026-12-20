using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static partial class UiEndlessChecks
{
    private static string F1Output()
    {
        string env = Environment.GetEnvironmentVariable("YANYI_F1_OUTPUT");
        if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);
        return Path.GetFullPath("../docs/ui/runtime-endless-feel/20261218-f1-prefix");
    }

    private static void F1StopWaves(BattleSession s)
    {
        SetPrv(s, "nextWaveAt", 10000000f);
        var pending = GetPrv(s, "pending") as IList;
        if (pending != null) pending.Clear();
        s.Enemies.Clear();
    }

    private static EndlessStage F1Stage(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int hero, int awaken, int[] levels)
    {
        int seed = 1; while (!new EndlessDraft(seed, 15, 4).Opening.Contains(hero)) seed++;
        var kv = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => { });
        var stage = new EndlessStage(new UiFactory(), root, db, store, null, false, seed, 4);
        Press(root, "新开一局");
        Press(root, "招募_" + hero);
        var s = stage.Session;
        s.Endless.Roster.Clear(); s.Endless.Roster.Add(hero);
        var posts = (Point2[])typeof(BattleSession).GetField("endlessPosts", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        s.Heroes.Clear();
        s.Endless.Awaken[hero] = awaken;
        if (levels != null) for (int k = 0; k < 9; k++) s.Endless.Levels[hero * 9 + k] = levels[k];
        s.Heroes.Add(new HeroUnit { Definition = db.FindHero(EndlessRoster.Get(hero).Id), Position = posts[0], SlotId = 1 });
        // 开局选择已生成武将图像，不再二次 SpawnHero，避免测试中出现重叠立绘。
        F1StopWaves(s);
        var ready = (float[])GetPrv(s, "readyEndless");
        for (int i = 0; i < ready.Length; i++) ready[i] = 10000000f;
        s.DrainEvents();
        stage.FeedbackEnabled = true; stage.ReduceFlash = false;
        return stage;
    }

    private static EnemyUnit F1Spawn(BattleSession s, GameDatabase db, string id, float health, float travelled)
    {
        var level = (LevelDefinition)GetPrv(s, "level");
        var route = level.Routes[0];
        var spawn = typeof(BattleSession).GetMethod("Spawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var enemy = (EnemyUnit)spawn.Invoke(s, new object[] { db.FindEnemy(id), route, 1f, 0f, travelled, 0 });
        enemy.MaxHealth = health; enemy.Health = health; F1Set(enemy, "MoveSpeed", 0f);
        return enemy;
    }

    private static void F1Inject(BattleSession s, BattleEvent e)
    {
        var list = GetPrv(s, "events") as IList;
        if (list == null) throw new Exception("缺少事件队列");
        list.Add(e);
    }

    private static object F1Field(object target, string name)
    {
        if (target == null) throw new Exception("缺少对象 " + name);
        var f = target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (f == null) throw new Exception("缺少字段 " + target.GetType().Name + "." + name);
        return f.GetValue(target);
    }

    private static void F1Set(object target, string name, object value)
    {
        var f = target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        if (f == null) throw new Exception("缺少字段 " + target.GetType().Name + "." + name);
        f.SetValue(target, value);
    }

    private static object F1Troop(EndlessStage stage, int enemyId)
    {
        var troops = GetPrv(stage, "troops") as IDictionary;
        if (troops == null || !troops.Contains(enemyId)) throw new Exception("找不到敌人显示 " + enemyId);
        return troops[enemyId];
    }

    private static Transform F1Transform(object troop, string field)
    {
        object value = F1Field(troop, field);
        var component = value as Component;
        if (component == null) throw new Exception("敌人字段不是组件 " + field);
        return component.transform;
    }

    private static Vector3 F1BoardPoint(RectTransform board, Transform t)
    {
        return board.InverseTransformPoint(t.TransformPoint(Vector3.zero));
    }

    private static Vector3 F1Delta(Transform t, RectTransform board, Vector3 before)
    {
        return F1BoardPoint(board, t) - before;
    }

    private static void F1Near(Vector3 actual, Vector3 expected, string label)
    {
        if ((actual - expected).sqrMagnitude > 1.0001f)
            throw new Exception(label + " 位移不符 expected=" + expected + " actual=" + actual + " diff=" + (actual - expected));
    }

    private static void F1A1Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output)
    {
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            var infantry = F1Spawn(stage.Session, db, "infantry", 100000f, 420f);
            var boss = F1Spawn(stage.Session, db, "boss_zhang_jiao", 100000f, 450f);
            for (int i = 0; i < 12; i++) stage.Step(1f / 30f);
            var view = (RectTransform)GetPrv(stage, "view");
            var board = (RectTransform)GetPrv(stage, "board");
            var stable = (RectTransform)GetPrv(stage, "stable");
            var hud = (RectTransform)GetPrv(stage, "hud");
            var map = view.GetChild(0);
            var foot = F1Transform(F1Troop(stage, infantry.Id), "Foot");
            var rootTroop = F1Transform(F1Troop(stage, infantry.Id), "Root");
            var figure = F1Transform(F1Troop(stage, infantry.Id), "Figure");
            var bar = F1Transform(F1Troop(stage, infantry.Id), "Bar");
            var warn = F1Transform(F1Troop(stage, boss.Id), "Warn");
            F1Set(F1Troop(stage, infantry.Id), "Red", 0f);
            F1Set(F1Troop(stage, infantry.Id), "Out", 0f);
            F1Set(F1Troop(stage, infantry.Id), "PauseUntil", 0f);
            F1Set(F1Troop(stage, boss.Id), "Red", 0f);
            F1Set(F1Troop(stage, boss.Id), "Out", 0f);
            F1Set(F1Troop(stage, boss.Id), "PauseUntil", 0f);
            // 选中焦点进入稳定层；把它与地图、兵身、血条、预警放进同一次非零位移对照。
            Point2 aim = new Point2(960, 540);
            if (!stage.UpdateBattleFocus(aim, false)) throw new Exception("A1 焦点建立失败");
            CallPrv(stage, "AdvanceView", 0f, 1);
            if (GetPrv(stage, "focusMark") == null) throw new Exception("A1 焦点标记未生成");
            view.anchoredPosition = Vector2.zero;
            Vector3 m0 = F1BoardPoint(board, map), f0 = F1BoardPoint(board, foot), r0 = F1BoardPoint(board, rootTroop);
            Vector3 b0 = F1BoardPoint(board, figure), h0 = F1BoardPoint(board, bar), w0 = F1BoardPoint(board, warn);
            Vector3 s0 = F1BoardPoint(board, stable), u0 = F1BoardPoint(board, hud);
            Vector2 shift = new Vector2(6f, -4f);
            view.anchoredPosition = shift;
            SetPrv(stage, "viewShake", shift);
            CallPrv(stage, "Soldiers", stage.Session.Time);
            Vector3 md = F1Delta(map, board, m0), fd = F1Delta(foot, board, f0), rd = F1Delta(rootTroop, board, r0);
            Vector3 bd = F1Delta(figure, board, b0), hd = F1Delta(bar, board, h0), wd = F1Delta(warn, board, w0);
            Vector3 sd = F1Delta(stable, board, s0), ud = F1Delta(hud, board, u0);
            if (new Vector2(fd.x, -fd.y).sqrMagnitude < .01f) throw new Exception("A1 未产生镜头位移");
            F1Near(md, fd, "地图");
            F1Near(rd, fd, "脚底");
            F1Near(bd, fd, "兵身");
            F1Near(hd, fd, "血条");
            F1Near(wd, Vector3.zero, "敌将预警");
            F1Near(sd, Vector3.zero, "选中焦点/稳定层");
            F1Near(ud, Vector3.zero, "HUD");
            float err1920 = ConversionErrorAt(stage, scene, aim, 1920, 1080);
            float err2400 = ConversionErrorAt(stage, scene, aim, 2400, 1080);
            if (err1920 > 1f || err2400 > 1f) throw new Exception("A1 镜头位移影响输入 1920=" + err1920 + " 2400=" + err2400);
            // 减闪关闭镜头位移，不影响方向与落点。
            view.anchoredPosition = Vector2.zero;
            SetPrv(stage, "viewShake", Vector2.zero);
            stage.UpdateBattleFocus(null, true);
            stage.ReduceFlash = true;
            SetPrv(stage, "shake", .3f);
            stage.Step(1f / 30f);
            if (view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception("A1 减闪模式未关闭镜头位移 " + view.anchoredPosition);
            stage.ReduceFlash = false;
            // 对象池复用：清场后新兵应回到无残差状态，不能继承上一枚兵的镜头位移。
            SetPrv(stage, "shake", 0f);
            infantry.Health = 0f;
            stage.Step(1f / 30f);
            for (int i = 0; i < 12; i++) stage.Step(1f / 30f);
            var reusedEnemy = F1Spawn(stage.Session, db, "infantry", 100000f, 430f);
            stage.Step(1f / 30f);
            var reused = F1Troop(stage, reusedEnemy.Id);
            var layer = (RectTransform)F1Field(reused, "Layer");
            if (layer.anchoredPosition.sqrMagnitude > .01f) throw new Exception("A1 对象池复用残留镜头位移 " + layer.anchoredPosition);
            stage.Step(1f / 30f);
            Shot(scene, output, "f1-a1-shift");
            Debug.Log("A1 位移通过：map=" + md + " foot=" + fd + " body=" + bd + " bar=" + hd + " warn=" + wd +
                " focus=" + sd + " hud=" + ud + " inputErr=" + err1920.ToString("F3") + "/" + err2400.ToString("F3"));
        }
        finally { stage.Dispose(); }
    }

    private static BattleEvent F1Bomb(int id, string phase, float at, Point2 target)
    {
        return new BattleEvent
        {
            Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = id, RootSequence = id,
            Phase = phase, OccurredAt = at, Target = target, Position = new Point2(target.X - 80, target.Y), SkillRange = 86
        };
    }

    private static BattleEvent F1BombBlast(int id, float at, Point2 target)
    {
        return new BattleEvent
        {
            Kind = "endless_blast", HeroId = "sun_shangxiang", AttackSequenceId = id + 1, RootSequence = id,
            Phase = "blast", OccurredAt = at, Target = target, Position = target, SkillRange = 86
        };
    }

    private static void F1A2Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db)
    {
        bool oldSound = GameAudio.SoundEnabled; float oldVolume = GameAudio.SoundVolume;
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            stage.FeedbackEnabled = true;
            stage.Session.DrainEvents();
            stage.Step(1f / 30f);
            stage.ResetFeelAudit();
            GameAudio.SoundEnabled = true; GameAudio.SoundVolume = 1f;
            Point2 c = new Point2(760, 500);
            F1Inject(stage.Session, F1Bomb(9101, "launch", stage.Session.Time, c));
            F1Inject(stage.Session, F1Bomb(9101, "confirm", stage.Session.Time, c));
            F1Inject(stage.Session, F1BombBlast(9101, stage.Session.Time, c));
            stage.Step(0f);
            F1Inject(stage.Session, F1Bomb(9101, "confirm", stage.Session.Time, c));
            F1Inject(stage.Session, F1BombBlast(9101, stage.Session.Time, c));
            stage.Step(0f);
            if (stage.RawEventCount != 5 || stage.RequestCount != 2) throw new Exception("A2 事件/请求计数不符 raw=" + stage.RawEventCount + " req=" + stage.RequestCount);
            if (stage.MainFlashCount != 1) throw new Exception("A2 同一枚弹重复主光 " + stage.MainFlashCount);
            if (stage.AudioSubmitted != 1) throw new Exception("A2 同一枚弹重复送播 " + stage.AudioSubmitted);
            Debug.Log("A2 单弹 raw=" + stage.RawEventCount + " req=" + stage.RequestCount + " mainFlash=" + stage.MainFlashCount +
                " audioSubmit=" + stage.AudioSubmitted + " audioPlayed=" + stage.AudioPlayed + " budgetSkip=" + stage.AudioBudgetSkipped);
            // 两枚不同 ID 弹同帧落同点：各自保留有效主爆；送播次数按请求记账。
            stage.ResetFeelAudit();
            F1Inject(stage.Session, F1Bomb(9201, "confirm", stage.Session.Time, c));
            F1Inject(stage.Session, F1Bomb(9202, "confirm", stage.Session.Time, c));
            F1Inject(stage.Session, F1BombBlast(9201, stage.Session.Time, c));
            F1Inject(stage.Session, F1BombBlast(9202, stage.Session.Time, c));
            stage.Step(0f);
            if (stage.RawEventCount != 4 || stage.RequestCount != 2 || stage.MainFlashCount != 2 || stage.AudioSubmitted != 2)
                throw new Exception("A2 两枚同点弹被误合并 raw=" + stage.RawEventCount + " req=" + stage.RequestCount +
                    " main=" + stage.MainFlashCount + " submit=" + stage.AudioSubmitted);
            Debug.Log("A2 双弹 raw=" + stage.RawEventCount + " req=" + stage.RequestCount + " mainFlash=" + stage.MainFlashCount +
                " audioSubmit=" + stage.AudioSubmitted + " audioPlayed=" + stage.AudioPlayed + " budgetSkip=" + stage.AudioBudgetSkipped);
            // 静音只让送播未播，不改变主光与请求。
            stage.ResetFeelAudit();
            GameAudio.SoundEnabled = false;
            F1Inject(stage.Session, F1Bomb(9301, "confirm", stage.Session.Time, c));
            stage.Step(0f);
            if (stage.RequestCount != 1 || stage.MainFlashCount != 1 || stage.AudioSubmitted != 1 || stage.AudioMuted != 1 || stage.AudioBudgetSkipped != 0)
                throw new Exception("A2 静音记账不符 req=" + stage.RequestCount + " main=" + stage.MainFlashCount +
                    " submit=" + stage.AudioSubmitted + " muted=" + stage.AudioMuted + " skip=" + stage.AudioBudgetSkipped);
            Debug.Log("A2 静音通过 raw=" + stage.RawEventCount + " req=" + stage.RequestCount + " mainFlash=" + stage.MainFlashCount +
                " audioSubmit=" + stage.AudioSubmitted + " muted=" + stage.AudioMuted + " budgetSkip=" + stage.AudioBudgetSkipped);
            // 同一动作多目标只送一次命中主音，顺序为起手风声、命中主音、击破。
            stage.ResetFeelAudit();
            GameAudio.SoundEnabled = true;
            float t0 = stage.Session.Time;
            F1Inject(stage.Session, new BattleEvent { Kind = "endless_cut", HeroId = "guan_yu", AttackSequenceId = 9501, RootSequence = 9501, ActionKey = "guan.cut", ActionRoot = 9501, Phase = "cast", OccurredAt = t0, ImpactAt = t0 + .22f, Position = new Point2(1200, 640), Target = new Point2(1500, 640), SkillRange = 148 });
            F1Inject(stage.Session, new BattleEvent { Kind = "hit", HeroId = "guan_yu", TargetEnemyId = 8801, AttackSequenceId = 9501, RootSequence = 9501, ActionKey = "guan.cut", DamageTag = "cut", ActualDamage = 20f, Amount = 20f, OccurredAt = t0 + .22f, Position = new Point2(1300, 640), Target = new Point2(1300, 640) });
            F1Inject(stage.Session, new BattleEvent { Kind = "hit", HeroId = "guan_yu", TargetEnemyId = 8802, AttackSequenceId = 9501, RootSequence = 9501, ActionKey = "guan.cut", DamageTag = "cut", ActualDamage = 20f, Amount = 20f, OccurredAt = t0 + .22f, Position = new Point2(1320, 640), Target = new Point2(1320, 640) });
            F1Inject(stage.Session, new BattleEvent { Kind = "kill", HeroId = "guan_yu", TargetEnemyId = 8801, AttackSequenceId = 9501, RootSequence = 9501, ActionKey = "guan.cut", DamageTag = "cut", Amount = 2f, OccurredAt = t0 + .22f, Position = new Point2(1300, 640), Target = new Point2(1300, 640) });
            stage.Step(0f);
            string trace = stage.AudioTrace;
            int tg = trace.IndexOf("telegraph:guan_yu", StringComparison.Ordinal);
            int hi = trace.IndexOf("hit:guan.cut", StringComparison.Ordinal);
            int ki = trace.IndexOf("kill:guan.cut", StringComparison.Ordinal);
            if (tg < 0 || hi < 0 || ki < 0 || tg >= hi || hi >= ki) throw new Exception("A2 起手/命中/击破音序不符 trace=" + trace);
            if (trace.IndexOf("hit:guan.cut", hi + 1, StringComparison.Ordinal) >= 0) throw new Exception("A2 同动作多目标重复命中音 trace=" + trace);
            Debug.Log("A2 音序通过 trace=" + trace);
        }
        finally
        {
            GameAudio.SoundEnabled = oldSound; GameAudio.SoundVolume = oldVolume;
            stage.Dispose();
        }
    }

    private static void F1ComboEleven(EndlessStage stage)
    {
        float at = stage.Session.Time;
        for (int i = 0; i < 11; i++)
            F1Inject(stage.Session, new BattleEvent { Kind = "kill", HeroId = "guan_yu", TargetEnemyId = 20000 + i, OccurredAt = at, Position = new Point2(600 + i * 12, 520) });
        stage.Step(0f);
        if (stage.CurrentCombo != 11 || stage.PeakCombo != 11) throw new Exception("A3 未建立 11 连破 streak=" + stage.CurrentCombo + " peak=" + stage.PeakCombo);
        if (!stage.ComboText.Contains("11")) throw new Exception("A3 连破 HUD 未显示 11: " + stage.ComboText);
    }

    private static void F1OpenPanel(EndlessStage stage, RectTransform root, int panel, bool reduceToggle)
    {
        if (panel == 0) Press(root, "暂停");
        else if (panel == 1) Press(root, "招募");
        else if (panel == 2) Press(root, "强化");
        else if (panel == 3) Press(root, "战绩");
        else stage.Suspend();
        if (stage.Mode == 0) throw new Exception("A3 面板未打开 " + panel);
        if (reduceToggle)
        {
            Press(root, "减闪");
            Press(root, "减闪");
            if (stage.Mode == 0) throw new Exception("A3 减闪切换误关暂停");
        }
        float before = stage.Session.Time;
        Thread.Sleep(1100);
        if (Math.Abs(stage.Session.Time - before) > .00001f) throw new Exception("A3 暂停等待期间推进了模拟");
        if (panel == 1 || panel == 2) Press(root, "返回战场");
        else Press(root, "继续守关");
        if (stage.Mode != 0) throw new Exception("A3 恢复战斗失败 " + panel);
        if (!stage.ComboText.Contains("11")) throw new Exception("A3 面板 " + panel + " 丢失连破 HUD: " + stage.ComboText);
    }

    private static void F1A3Case(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int panel, int steps, bool reduceToggle)
    {
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            F1ComboEleven(stage);
            F1OpenPanel(stage, root, panel, reduceToggle);
            // 重复投递同一击杀 ID 不得续连破，验证暂停/选牌保留去重记录。
            for (int i = 0; i < 11; i++)
                F1Inject(stage.Session, new BattleEvent { Kind = "kill", HeroId = "guan_yu", TargetEnemyId = 20000 + i, OccurredAt = stage.Session.Time, Position = new Point2(600 + i * 12, 520) });
            stage.Step(0f);
            if (stage.CurrentCombo != 11 || stage.PeakCombo != 11) throw new Exception("A3 面板 " + panel + " 重复死亡 ID 被再次计杀 combo=" + stage.CurrentCombo);
            for (int i = 0; i < steps; i++) stage.Step(1f / 30f);
            float at = stage.Session.Time + 1f / 30f;
            F1Inject(stage.Session, new BattleEvent { Kind = "kill", HeroId = "guan_yu", TargetEnemyId = 21000 + panel * 100 + steps, OccurredAt = at, Position = new Point2(900, 540) });
            stage.Step(1f / 30f);
            if (steps == 14)
            {
                if (stage.CurrentCombo != 12 || stage.PeakCombo != 12) throw new Exception("A3 面板 " + panel + " 未续到 12 streak=" + stage.CurrentCombo + " peak=" + stage.PeakCombo);
                if (!stage.ComboText.Contains("12")) throw new Exception("A3 面板 " + panel + " HUD 未到 12: " + stage.ComboText);
                if (stage.ComboCueRequests != 1) throw new Exception("A3 面板 " + panel + " 跨档音效请求 " + stage.ComboCueRequests);
                Debug.Log("A3 面板 " + panel + " 保连破通过 combo=" + stage.CurrentCombo + " cue=" + stage.ComboCueRequests);
            }
            else
            {
                if (stage.CurrentCombo != 1) throw new Exception("A3 16 步应重计为 1 实际 " + stage.CurrentCombo);
                if (stage.PeakCombo != 11) throw new Exception("A3 16 步不应改写峰值 " + stage.PeakCombo);
                Debug.Log("A3 16 步重置通过 combo=" + stage.CurrentCombo + " peak=" + stage.PeakCombo);
            }
        }
        finally { stage.Dispose(); }
    }

    private static void F1A3Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db)
    {
        F1A3Case(scene, root, db, 0, 14, true);  // 暂停 + 减闪切换
        F1A3Case(scene, root, db, 1, 14, false); // 招募
        F1A3Case(scene, root, db, 2, 14, false); // 强化
        F1A3Case(scene, root, db, 3, 14, false); // 战绩
        F1A3Case(scene, root, db, 4, 14, false); // 后台挂起
        F1A3Case(scene, root, db, 0, 15, false); // 16 步断连
        // 重开清空旧局表现状态。
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            F1ComboEleven(stage);
            Press(root, "暂停");
            Press(root, "重新选将");
            Press(root, "确认重开");
            if (stage.CurrentCombo != 0 || stage.PeakCombo != 0 || stage.ComboText.Length != 0)
                throw new Exception("A3 重开未清零 combo=" + stage.CurrentCombo + " peak=" + stage.PeakCombo + " text=" + stage.ComboText);
        }
        finally { stage.Dispose(); }
    }

    private sealed class F1EnemySpec
    {
        public string Id; public float Health, Travelled;
    }

    private sealed class F1SampleSpec
    {
        public string Id; public int Hero, Awaken; public int[] Levels;
        public F1EnemySpec[] Enemies; public string[] Labels;
    }

    private static RouteDefinition F1Route()
    {
        return new RouteDefinition { Id = "f1_route", Points = new List<Point2> { new Point2(1700, 640), new Point2(200, 640) } };
    }

    private static EnemyUnit F1SpawnRoute(BattleSession s, GameDatabase db, string id, float health, float travelled, RouteDefinition route)
    {
        var spawn = typeof(BattleSession).GetMethod("Spawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var enemy = (EnemyUnit)spawn.Invoke(s, new object[] { db.FindEnemy(id), route, 1f, 0f, travelled, 0 });
        enemy.MaxHealth = health; enemy.Health = health; F1Set(enemy, "MoveSpeed", 0f);
        return enemy;
    }

    private static EnemyUnit F1SpawnOn(BattleSession s, GameDatabase db, string id, float health, float travelled)
    {
        return F1SpawnRoute(s, db, id, health, travelled, F1Route());
    }

    private static F1EnemySpec F1Enemy(string id, float health, float travelled)
    {
        return new F1EnemySpec { Id = id, Health = health, Travelled = travelled };
    }

    // F1 补修 P2-05：按 HeroId + ActionKey + AttackSequenceId 识别具体动作，
    // 用 ActionRoot/RootSequence 关联派生，并记录 Segment、ZoneId、目标 ID 与实扣。
    private sealed class F1ActionObs
    {
        public string Label, Key, Shot, Role;
        public int Seq, Root, Segment, Target, Zone, Frame, SimStep;
        public float OccurredAt, ImpactAt, Actual, SimTime;
        public string Line()
        {
            return Shot + "|frame=" + Frame + "|step=" + SimStep + "|sim=" + SimTime.ToString("F3") +
                "|occurred=" + OccurredAt.ToString("F3") + "|key=" + Key + "|seq=" + Seq + "|root=" + Root +
                "|segment=" + Segment + "|zone=" + Zone + "|target=" + Target + "|actual=" + Actual.ToString("F2") +
                "|role=" + Role + "|label=" + Label;
        }
    }

    private static int F1EventRoot(BattleEvent e)
    {
        return e.ActionRoot != 0 ? e.ActionRoot : (e.RootSequence != 0 ? e.RootSequence : e.AttackSequenceId);
    }

    // 从开局逐显示帧收集多个待观察动作：所有标签同时监控，允许起手重叠、一帧含多个模拟步。
    // 取帧监听现有消费流（AdvanceView 已 DrainEvents 的同一份事件），不追加 DrainEvents、不重放历史事件。
    private static void F1Capture(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output, F1SampleSpec spec, System.Text.StringBuilder report, bool legacy)
    {
        var stage = F1Stage(scene, root, db, spec.Hero, spec.Awaken, spec.Levels ?? new int[9]);
        stage.LegacyTrioFeel = legacy;
        stage.ObserveFrames = true;
        var shots = new List<string>();
        var actions = new List<F1ActionObs>();
        var adjacency = new List<string>();
        string heroId = EndlessRoster.Get(spec.Hero).Id;
        int seq = 0, cursor = 0, firstRoot = 0;
        const int maxFrames = 900;
        try
        {
            foreach (var e in spec.Enemies) F1SpawnOn(stage.Session, db, e.Id, e.Health, e.Travelled);
            var ready = (float[])GetPrv(stage.Session, "readyEndless");
            string cards = "";
            for (int k = 0; k < 9; k++) if (stage.Session.Endless.Levels[spec.Hero * 9 + k] > 0) cards += k + ":" + stage.Session.Endless.Levels[spec.Hero * 9 + k] + " ";
            report.AppendLine("sample|" + spec.Id + "|hero=" + spec.Hero + "|awaken=" + spec.Awaken + "|cards=" + cards.Trim() +
                "|seed=" + stage.Session.Endless.Seed + "|route=f1_route|enemies=" + spec.Enemies.Length + "|labels=" + string.Join("|", spec.Labels));
            ready[spec.Hero] = 0f;
            for (int frame = 1; frame <= maxFrames; frame++)
            {
                stage.Step(1f / 30f);
                var all = stage.FrameObservations;
                var batch = new List<EndlessStage.EndlessFrameObservation>();
                for (int i = cursor; i < all.Count; i++) batch.Add(all[i]);
                cursor = all.Count;
                if (stage.DisplayFrame != frame) throw new Exception("F1 样板 " + spec.Id + " 画面未刷新 frame=" + frame + " display=" + stage.DisplayFrame);
                foreach (var o in batch)
                {
                    BattleEvent e = o.Event;
                    if (e == null) continue;
                    if (adjacency.Count < 4000) adjacency.Add("f" + o.DisplayFrame + "|" + e.Kind + "|" + (e.ActionKey ?? "") +
                        "|seq=" + e.AttackSequenceId + "|root=" + F1EventRoot(e) + "|seg=" + e.Segment + "|target=" + e.TargetEnemyId +
                        "|actual=" + e.ActualDamage + "|at=" + e.OccurredAt.ToString("F3"));
                    // 起手：中文标签只用于定位样板组别，动作身份靠 HeroId/动作键/序号，派生靠根号。
                    if (e.Kind.StartsWith("endless_", StringComparison.Ordinal) && e.HeroId == heroId &&
                        spec.Labels.Contains(e.Text ?? ""))
                    {
                        int actRoot = F1EventRoot(e);
                        // G4 三段取同一轮、Z4 七段取同根；其余组按动作标识收集，不强行同根。
                        if (spec.Id == "G4" || spec.Id == "Z4")
                        {
                            if (firstRoot == 0) firstRoot = actRoot;
                            if (actRoot != firstRoot) continue;
                        }
                        else if (firstRoot == 0) firstRoot = actRoot;
                        if (actions.Any(a => a.Role == "start" && a.Label == e.Text && a.Seq == e.AttackSequenceId && a.Root == actRoot)) continue;
                        var a = new F1ActionObs
                        {
                            Label = e.Text, Key = e.ActionKey ?? "", Seq = e.AttackSequenceId, Root = actRoot,
                            Segment = e.Segment, Target = e.TargetEnemyId, Zone = e.ZoneId,
                            OccurredAt = e.OccurredAt, ImpactAt = e.ImpactAt, Actual = 0f,
                            Frame = o.DisplayFrame, SimStep = o.SimStep, SimTime = o.SimTime, Role = "start"
                        };
                        a.Shot = spec.Id + "_" + (++seq).ToString("00") + "_start";
                        Shot(scene, output, a.Shot); actions.Add(a); shots.Add(a.Line());
                    }
                    // 有效命中：必须有匹配动作、正实扣，且发生在画面刚刷新的同一显示帧。
                    else if (e.Kind == "hit" && e.ActualDamage > 0f && e.HeroId == heroId)
                    {
                        int actRoot = F1EventRoot(e);
                        var a = actions.FirstOrDefault(x => x.Role == "start" && x.Key == (e.ActionKey ?? "") &&
                            x.Root == actRoot && x.Seq == e.AttackSequenceId && x.Actual <= 0f);
                        if (a == null) continue;
                        a.Actual = e.ActualDamage; a.Target = e.TargetEnemyId;
                        a.Frame = o.DisplayFrame; a.SimStep = o.SimStep; a.SimTime = o.SimTime;
                        a.OccurredAt = e.OccurredAt; a.Role = "hit"; a.Segment = e.Segment; a.Zone = e.ZoneId;
                        string name = spec.Id + "_" + (++seq).ToString("00") + "_hit";
                        Shot(scene, output, name);
                        a.Shot = name; shots.Add(a.Line());
                    }
                }
                // 按不同标签计数，同标签多段派生不算凑齐；至少跑满 120 帧，避免多段技能提前收尾。
                if (frame >= 120 && actions.Select(a => a.Label).Distinct().Count() >= spec.Labels.Length &&
                    actions.All(a => a.Role != "start")) break;
            }
            // 空挥与仅爆炸无邻敌命中单独标判定/收势，禁止标成 hit。
            foreach (var a in actions.Where(x => x.Role == "start").ToList())
            {
                a.Role = "judge";
                string name = spec.Id + "_" + (++seq).ToString("00") + "_judge";
                Shot(scene, output, name); a.Shot = name; shots.Add(a.Line());
            }
            for (int i = 0; i < 12; i++) stage.Step(1f / 30f);
            string settleName = spec.Id + "_" + (++seq).ToString("00") + "_settle";
            Shot(scene, output, settleName);
            shots.Add(settleName + "|frame=" + stage.DisplayFrame + "|step=" + stage.SimStep + "|role=settle|label=settle");
            // 逐组自动核对：起手、有效命中或空挥判定、收势；误配/跨轮/指定命中缺失/超时均失败。
            F1VerifySample(spec, actions, shots, adjacency, seq, maxFrames);
            foreach (string s in shots) report.AppendLine("shot|" + spec.Id + "|" + s);
            report.AppendLine("verify|" + spec.Id + "|actions=" + actions.Count + "|hits=" + actions.Count(a => a.Role == "hit") +
                "|judges=" + actions.Count(a => a.Role == "judge") + "|shots=" + shots.Count + "|firstRoot=" + firstRoot);
            Debug.Log("F1 样板 " + spec.Id + " 通过 shots=" + shots.Count + " actions=" + actions.Count +
                " hits=" + actions.Count(a => a.Role == "hit") + " time=" + stage.Session.Time.ToString("F2") + " root=" + firstRoot);
        }
        finally { stage.Dispose(); }
    }

    private static void F1VerifySample(F1SampleSpec spec, List<F1ActionObs> actions, List<string> shots, List<string> adjacency, int seq, int maxFrames)
    {
        string near = string.Join(" ; ", adjacency.Skip(Math.Max(0, adjacency.Count - 24)).ToArray());
        if (actions.Count == 0) throw new Exception("F1 样板 " + spec.Id + " 未收集到任何动作 相邻事件=" + near);
        if (!shots.Any(x => x.Contains("|role=settle"))) throw new Exception("F1 样板 " + spec.Id + " 缺少收势 相邻事件=" + near);
        foreach (string label in spec.Labels)
        {
            var group = actions.Where(a => a.Label == label).ToList();
            if (group.Count == 0) throw new Exception("F1 样板 " + spec.Id + " 指定动作缺失 " + label + " 相邻事件=" + near);
            if (!group.Any(a => a.Role == "hit" || a.Role == "judge"))
                throw new Exception("F1 样板 " + spec.Id + " 动作无有效命中或判定 " + label + " 相邻事件=" + near);
            foreach (var a in group)
            {
                if (a.Root <= 0 || string.IsNullOrEmpty(a.Key)) throw new Exception("F1 样板 " + spec.Id + " 动作标识未贯通 " + label + " " + a.Line());
                if (a.Role == "hit" && a.Actual <= 0f) throw new Exception("F1 样板 " + spec.Id + " 命中帧无正实扣 " + label + " " + a.Line());
                if (a.Role == "hit" && a.Frame <= 0) throw new Exception("F1 样板 " + spec.Id + " 命中帧未刷新 " + label + " " + a.Line());
                if (a.Frame > maxFrames) throw new Exception("F1 样板 " + spec.Id + " 取帧超时 " + label + " " + a.Line());
            }
        }
        if (seq <= 0) throw new Exception("F1 样板 " + spec.Id + " 无截图");
    }

    private static void F1FiveHeroChecks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output)
    {
        int[] heroes = { 0, 1, 2, 6, 14 };
        var stage = CreateCheckStage(scene, root, db, heroes, true, false, 1);
        try
        {
            var lane2 = new RouteDefinition { Id = "f1_lane2", Points = new List<Point2> { new Point2(1700, 800), new Point2(200, 800) } };
            F1SpawnRoute(stage.Session, db, "infantry", 100000f, 420f, F1Route());
            F1SpawnRoute(stage.Session, db, "infantry", 100000f, 420f, lane2);
            var boss = F1SpawnRoute(stage.Session, db, "boss_zhang_jiao", 100000f, 430f, lane2);
            F1Set(boss, "WarningUntil", stage.Session.Time + 40f);
            var ready = (float[])GetPrv(stage.Session, "readyEndless");
            for (int i = 0; i < ready.Length; i++) ready[i] = 0f;
            bool fire = false, bomb = false;
            for (int i = 0; i < 300; i++) stage.Step(1f / 30f);
            for (int i = 0; i < 600 && !(fire && bomb); i++)
            {
                stage.Step(1f / 30f);
                if (stage.LastAction == "endless_fire") fire = true;
                if (stage.LastAction == "endless_bomb") bomb = true;
            }
            for (int i = 0; i < 45; i++) stage.Step(1f / 30f);
            if (stage.Session.State != BattleState.Running) throw new Exception("F1 五将压力夹具中途结束");
            if (!fire || !bomb) throw new Exception("F1 五将压力未同场出现火场与爆弹 fire=" + fire + " bomb=" + bomb);
            Shot(scene, output, "f1-five-1920");
            Shot(scene, output, "f1-five-2400", 2400, 1080);
            stage.ReduceFlash = true;
            stage.Step(1f / 30f);
            Shot(scene, output, "f1-five-reduce");
            stage.ReduceFlash = false;
            Press(root, "同步");
            stage.Step(1f / 30f);
            Shot(scene, output, "f1-five-speed2");
            Debug.Log("F1 五将压力通过 t=" + stage.Session.Time.ToString("F2") + " fire=" + fire + " bomb=" + bomb +
                " combo=" + stage.CurrentCombo + " strokes=" + stage.ActiveStrokes + " focusSeat=" + stage.SelectedSeat);
        }
        finally { stage.Dispose(); }
    }

    private static void F1PerformanceChecks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db)
    {
        int[] heroes = { 0, 1, 2, 6, 14 };
        var p95Runs = new[] { new List<double>(), new List<double>() };
        for (int rep = 0; rep < 3; rep++)
        {
            for (int mode = 0; mode < 2; mode++)
            {
                bool legacy = mode == 0;
                var stage = CreateCheckStage(scene, root, db, heroes, true, false, 1);
                stage.LegacyTrioFeel = legacy;
                try
                {
                    for (int i = 0; i < 450; i++) stage.Step(1f / 30f);
                    var times = new List<double>(1800);
                    int strokePeak = 0;
                    int gc0 = GC.CollectionCount(0); long heap0 = GC.GetTotalMemory(false);
                    var watch = new System.Diagnostics.Stopwatch();
                    for (int i = 0; i < 1800; i++)
                    {
                        watch.Reset(); watch.Start();
                        stage.Step(1f / 30f);
                        watch.Stop();
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        if (stage.ActiveStrokes > strokePeak) strokePeak = stage.ActiveStrokes;
                    }
                    times.Sort();
                    double runP95 = times[Math.Min(times.Count - 1, (int)(times.Count * .95))];
                    p95Runs[mode].Add(runP95);
                    if (stage.Session.State != BattleState.Running) throw new Exception("F1 性能夹具中途结束");
                    long heap1 = GC.GetTotalMemory(false); int gc1 = GC.CollectionCount(0);
                    Debug.Log("F1 性能 " + (legacy ? "legacy" : "current") + " rep=" + rep + " p95=" + runP95.ToString("F3") + "ms maxStrokes=" + strokePeak +
                        " rawEvents=" + stage.RawEventCount + " requests=" + stage.RequestCount + " audioSubmit=" + stage.AudioSubmitted +
                        " audioPlayed=" + stage.AudioPlayed + " muted=" + stage.AudioMuted + " budgetSkipped=" + stage.AudioBudgetSkipped +
                        " comboPeak=" + stage.PeakCombo + " time=" + stage.Session.Time.ToString("F1") +
                        " alerts=" + stage.AlertSubmitted + "/" + stage.AlertPlayed + "/" + stage.AlertDropped +
                        " gc0=" + (gc1 - gc0) + " heapDelta=" + (heap1 - heap0));
                }
                finally { stage.Dispose(); }
            }
        }
        p95Runs[0].Sort(); p95Runs[1].Sort();
        double p95Legacy = p95Runs[0][p95Runs[0].Count / 2], p95Current = p95Runs[1][p95Runs[1].Count / 2];
        if (p95Current > p95Legacy * 1.10)
            Debug.LogWarning("F1 性能 P95 中位数较修前恶化超过 10% legacy=" + p95Legacy.ToString("F3") + " current=" + p95Current.ToString("F3") +
                " runs=" + string.Join(",", p95Runs[0].ConvertAll(x => x.ToString("F3")).ToArray()) + "/" + string.Join(",", p95Runs[1].ConvertAll(x => x.ToString("F3")).ToArray()));
        else
            Debug.Log("F1 性能 P95 中位数对比通过 legacy=" + p95Legacy.ToString("F3") + " current=" + p95Current.ToString("F3") +
                " runs=" + string.Join(",", p95Runs[0].ConvertAll(x => x.ToString("F3")).ToArray()) + "/" + string.Join(",", p95Runs[1].ConvertAll(x => x.ToString("F3")).ToArray()));
    }

    public static void RunF1Samples()
    {
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        string output = F1Output();
        Directory.CreateDirectory(output);
        var report = new System.Text.StringBuilder();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var specs = new List<F1SampleSpec>();
            specs.Add(new F1SampleSpec { Id = "G1", Hero = 0, Awaken = 0, Labels = new[] { "横斩" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 410f), F1Enemy("infantry", 100000f, 430f), F1Enemy("infantry", 100000f, 540f) } });
            int[] g2 = new int[9]; g2[3] = 1; specs.Add(new F1SampleSpec { Id = "G2", Hero = 0, Awaken = 0, Levels = g2, Labels = new[] { "横斩", "倒卷" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f) } });
            int[] g3 = new int[9]; g3[4] = 1; var g3Enemies = new List<F1EnemySpec>(); for (int i = 0; i < 20; i++) g3Enemies.Add(F1Enemy("infantry", 1f, 420f - i * 10f)); specs.Add(new F1SampleSpec { Id = "G3", Hero = 0, Awaken = 1, Levels = g3, Labels = new[] { "横斩", "续刀", "龙震" }, Enemies = g3Enemies.ToArray() });
            specs.Add(new F1SampleSpec { Id = "G4", Hero = 0, Awaken = 2, Labels = new[] { "横斩", "单刀", "刀气" }, Enemies = new[] { F1Enemy("boss_zhang_jiao", 100000f, 420f) } });
            specs.Add(new F1SampleSpec { Id = "Z1", Hero = 1, Awaken = 0, Labels = new[] { "穿阵枪" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 400f), F1Enemy("infantry", 100000f, 380f) } });
            int[] z2 = new int[9]; z2[3] = 1; specs.Add(new F1SampleSpec { Id = "Z2", Hero = 1, Awaken = 0, Levels = z2, Labels = new[] { "穿阵枪", "回马枪" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f) } });
            int[] z3 = new int[9]; z3[8] = 1; specs.Add(new F1SampleSpec { Id = "Z3", Hero = 1, Awaken = 1, Levels = z3, Labels = new[] { "穿阵枪", "回马枪", "枪印溅射" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 410f) } });
            int[] z4 = new int[9]; z4[7] = 1; var z4Enemies = new List<F1EnemySpec>(); for (int i = 0; i < 40; i++) z4Enemies.Add(F1Enemy("infantry", 100000f, 420f - i * 8f)); specs.Add(new F1SampleSpec { Id = "Z4", Hero = 1, Awaken = 2, Levels = z4, Labels = new[] { "穿阵枪", "2段连突", "4段连突", "6段连突", "7段连突", "七进" }, Enemies = z4Enemies.ToArray() });
            specs.Add(new F1SampleSpec { Id = "Y1", Hero = 2, Awaken = 0, Labels = new[] { "落火" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 400f) } });
            int[] y2 = new int[9]; y2[8] = 1; specs.Add(new F1SampleSpec { Id = "Y2", Hero = 2, Awaken = 0, Levels = y2, Labels = new[] { "落火", "引炬" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 400f) } });
            int[] y3 = new int[9]; y3[3] = 1; specs.Add(new F1SampleSpec { Id = "Y3", Hero = 2, Awaken = 1, Levels = y3, Labels = new[] { "落火", "火浪" }, Enemies = new[] { F1Enemy("infantry", 100000f, 420f), F1Enemy("infantry", 100000f, 400f), F1Enemy("infantry", 100000f, 380f) } });
            int[] y4 = new int[9]; y4[6] = 1; y4[8] = 1; specs.Add(new F1SampleSpec { Id = "Y4", Hero = 2, Awaken = 2, Levels = y4, Labels = new[] { "落火", "引炬", "爆燃" }, Enemies = new[] { F1Enemy("infantry", 500f, 420f), F1Enemy("infantry", 500f, 410f), F1Enemy("infantry", 500f, 430f), F1Enemy("infantry", 500f, 400f) } });
            bool legacy = Environment.GetEnvironmentVariable("YANYI_F1_LEGACY") == "1";
            foreach (var spec in specs) F1Capture(scene, scene.Root, db, output, spec, report, legacy);
        }
        File.WriteAllText(Path.Combine(output, "f1-capture-manifest.txt"), report.ToString(), new System.Text.UTF8Encoding(false));
        Debug.Log("F1 十二组样板采集完成 " + output);
    }

    public static void RunF1()
    {
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        string output = F1Output();
        if (Directory.Exists(output) && Environment.GetEnvironmentVariable("YANYI_F1_PREFIX") != "1")
            throw new IOException("拒绝覆盖 F1 截图 " + output);
        Directory.CreateDirectory(output);
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            GameAudio.Initialize(scene.Root.gameObject);
            F1A1Checks(scene, scene.Root, db, output);
            F1A2Checks(scene, scene.Root, db);
            F1A3Checks(scene, scene.Root, db);
            F1FiveHeroChecks(scene, scene.Root, db, output);
            F1PerformanceChecks(scene, scene.Root, db);
            RunFollowupChecks(scene, scene.Root, db, output);
        }
        Debug.Log("F1 A 批验收通过 " + output);
    }
}
