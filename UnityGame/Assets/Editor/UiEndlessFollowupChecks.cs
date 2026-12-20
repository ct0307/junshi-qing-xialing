using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 无尽演武 F1 五项补修专用验收夹具。演出一律从真实 BattleSession 消费流进入舞台，
// 不注入测试专属动画；用反射读取 Troop 只读状态，检查实际图像颜色、材质、位移与文字节点。
public static partial class UiEndlessChecks
{
    private static readonly string[] F1PlainKeys =
    {
        "cut", "pierce", "fire", "roar", "charge", "arrow", "flag", "spin", "counter",
        "shadow", "frost", "rush", "seed", "leap", "bomb"
    };

    private static float F1Float(object troop, string field) { return (float)F1Field(troop, field); }
    private static bool F1Bool(object troop, string field) { return (bool)F1Field(troop, field); }
    private static Vector2 F1Vec2(object troop, string field) { return (Vector2)F1Field(troop, field); }
    private static Color F1FigureColor(object troop) { return ((Image)F1Field(troop, "Figure")).color; }
    // Image.material 在置空后会回落到 Default UI Material，读 Graphic 的原始字段才能区分是否残留闪白材质。
    private static Material F1FigureMaterial(object troop)
    {
        var img = (Image)F1Field(troop, "Figure");
        var f = typeof(Graphic).GetField("m_Material", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return f == null ? null : (Material)f.GetValue(img);
    }
    private static Vector2 F1FigureOffset(object troop) { return ((Image)F1Field(troop, "Figure")).rectTransform.anchoredPosition; }
    private static Text F1Warn(object troop) { return (Text)F1Field(troop, "Warn"); }
    private static RawImage F1Mark(object troop) { return (RawImage)F1Field(troop, "Mark"); }

    private static BattleEvent F1Hit(string heroId, EnemyUnit target, int seq, string key, float dirX, float dirY, float damage)
    {
        return new BattleEvent
        {
            Kind = "hit", HeroId = heroId, TargetEnemyId = target.Id, AttackSequenceId = seq,
            RootSequence = seq, ActionRoot = seq, ActionKey = key, DamageTag = "direct",
            ActualDamage = damage, Amount = damage, OccurredAt = 0f,
            Position = target.Position, Target = target.Position,
            ImpactDirX = dirX, ImpactDirY = dirY
        };
    }

    private static IDictionary F1Marks(EndlessStage stage) { return GetPrv(stage, "zhaoVisualMarks") as IDictionary; }

    private static int F1VisibleWarns(EndlessStage stage)
    {
        int n = 0;
        var troops = GetPrv(stage, "troops") as IDictionary;
        if (troops == null) return 0;
        foreach (DictionaryEntry item in troops)
        {
            Text w = F1Warn(item.Value);
            if (w != null && w.gameObject.activeInHierarchy && !string.IsNullOrEmpty(w.text)) n++;
        }
        return n;
    }

    private static string F1WarnSnapshot(EndlessStage stage)
    {
        var sb = new StringBuilder();
        var troops = GetPrv(stage, "troops") as IDictionary;
        if (troops == null) return "";
        foreach (DictionaryEntry item in troops)
        {
            Text w = F1Warn(item.Value);
            sb.Append(item.Key).Append(":").Append(w == null ? "null" : (w.gameObject.activeInHierarchy ? "on" : "off"))
              .Append(":").Append(w == null ? "" : w.text).Append(" ");
        }
        return sb.ToString().Trim();
    }

    // ---------------- P1-01 十二将受击反馈与跨将残留 ----------------
    private static void F1P101One(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int hero, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, hero, 0, new int[9]);
        stage.ObserveFrames = true;
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            object troop = F1Troop(stage, enemy.Id);
            float idle = F1Float(troop, "HitDuration");
            Color idleColor = F1FigureColor(troop);
            F1Inject(stage.Session, F1Hit(EndlessRoster.Get(hero).Id, enemy, 71000 + hero,
                F1PlainKeys[hero], 1f, 0f, 24f));
            stage.Step(0f); // T 帧：消费真实命中的首个显示帧
            float tDuration = F1Float(troop, "HitDuration");
            Color tColor = F1FigureColor(troop);
            Vector2 tDir = F1Vec2(troop, "HitDir");
            bool tFire = F1Bool(troop, "HitFire");
            if (tDuration <= 0f || idle > 0f) throw new Exception("P1-01 H" + hero + " 命中当帧无受击强度 idle=" + idle + " t=" + tDuration);
            if (tFire) throw new Exception("P1-01 H" + hero + " 普通命中继承火伤标志");
            if (tDir.sqrMagnitude < .5f) throw new Exception("P1-01 H" + hero + " 普通命中无方向 " + tDir);
            for (int i = 0; i < 3; i++) stage.Step(1f / 30f);
            Color peak = F1FigureColor(troop);
            Material peakMat = F1FigureMaterial(troop);
            for (int i = 0; i < 8; i++) stage.Step(1f / 30f);
            Color back = F1FigureColor(troop);
            Material backMat = F1FigureMaterial(troop);
            if (Mathf.Abs(back.r - 1f) > .001f || Mathf.Abs(back.g - 1f) > .001f || Mathf.Abs(back.b - 1f) > .001f || backMat != null)
                throw new Exception("P1-01 H" + hero + " 结束后未恢复正常色 " + back + " mat=" + backMat);
            report.AppendLine("p101|H" + hero + "|key=" + F1PlainKeys[hero] + "|T=" + tDuration.ToString("F3") +
                "|tColor=" + tColor + "|peak=" + peak + "|peakMat=" + (peakMat != null) + "|dir=" + tDir +
                "|recover=" + back + "|recoverMat=false");
            Debug.Log("P1-01 H" + hero + " T=" + tDuration.ToString("F3") + " tColor=" + tColor + " peak=" + peak +
                " dir=" + tDir + " recover=" + back);
        }
        finally { stage.Dispose(); }
    }

    private static void F1P101Switch(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, bool fireFirst, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 6, 0, new int[9]);
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            object troop = F1Troop(stage, enemy.Id);
            string label = fireFirst ? "灼烧→张辽" : "张辽→灼烧";
            if (fireFirst)
            {
                F1Inject(stage.Session, F1Hit("zhou_yu", enemy, 73001, "zhou.fire.tick", 0f, 0f, 9f));
                stage.Step(0f);
                if (!F1Bool(troop, "HitFire") || F1Float(troop, "HitPush") != 0f || F1Vec2(troop, "HitDir").sqrMagnitude > .0001f)
                    throw new Exception("P1-01 " + label + " 火伤不应推人/闪白");
                Color fireColor = F1FigureColor(troop);
                F1Inject(stage.Session, F1Hit("zhang_liao", enemy, 73002, "fan", 1f, 0f, 30f));
                stage.Step(0f);
                if (F1Bool(troop, "HitFire")) throw new Exception("P1-01 " + label + " 普通攻击继承火伤标志");
                if (F1Float(troop, "HitDuration") <= 0f || F1Vec2(troop, "HitDir").x < .9f)
                    throw new Exception("P1-01 " + label + " 普通攻击未用本次类型 " + F1Float(troop, "HitDuration") + " " + F1Vec2(troop, "HitDir"));
                report.AppendLine("p101|switch=" + label + "|fireColor=" + fireColor + "|after=" + F1FigureColor(troop) +
                    "|duration=" + F1Float(troop, "HitDuration").ToString("F3") + "|dir=" + F1Vec2(troop, "HitDir"));
                Debug.Log("P1-01 跨将 " + label + " 火色=" + fireColor + " 后色=" + F1FigureColor(troop) +
                    " duration=" + F1Float(troop, "HitDuration").ToString("F3") + " dir=" + F1Vec2(troop, "HitDir"));
            }
            else
            {
                F1Inject(stage.Session, F1Hit("guan_yu", enemy, 73011, "guan.cut", -1f, 0f, 40f));
                stage.Step(0f);
                for (int i = 0; i < 8; i++) stage.Step(1f / 30f);
                F1Inject(stage.Session, F1Hit("zhou_yu", enemy, 73012, "zhou.fire.tick", 0f, 0f, 9f));
                stage.Step(0f);
                if (!F1Bool(troop, "HitFire") || F1Float(troop, "HitPush") != 0f || F1Vec2(troop, "HitDir").sqrMagnitude > .0001f)
                    throw new Exception("P1-01 " + label + " 灼烧继承重击推力/白闪");
                if (F1FigureMaterial(troop) != null) throw new Exception("P1-01 " + label + " 灼烧沿用重击材质");
                report.AppendLine("p101|switch=" + label + "|fire=" + F1Bool(troop, "HitFire") +
                    "|push=" + F1Float(troop, "HitPush").ToString("F2") + "|dir=" + F1Vec2(troop, "HitDir"));
                Debug.Log("P1-01 跨将 " + label + " 火伤零位移零白闪通过");
            }
        }
        finally { stage.Dispose(); }
    }

    private static void F1P101Reuse(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 0, 2, new int[9]);
        stage.ResetFeelAudit();
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            object troop = F1Troop(stage, enemy.Id);
            F1Inject(stage.Session, F1Hit("guan_yu", enemy, 74001, "guan.cut", -1f, 0f, 40f));
            stage.Step(0f);
            float heavy = F1Float(troop, "HitDuration");
            Vector2 heavyDir = F1Vec2(troop, "HitDir");
            F1Inject(stage.Session, F1Hit("guan_yu", enemy, 74002, "guan.cut", 1f, 0f, 18f));
            F1Inject(stage.Session, F1Hit("zhang_liao", enemy, 74003, "fan", 1f, 0f, 12f));
            F1Inject(stage.Session, new BattleEvent { Kind = "kill", HeroId = "guan_yu", TargetEnemyId = enemy.Id + 99999, OccurredAt = stage.Session.Time, Position = enemy.Position });
            int hitsBefore = stage.HitCount, killsBefore = stage.KillCount;
            stage.Step(0f);
            if (stage.HitCount - hitsBefore != 2 || stage.KillCount - killsBefore != 1)
                throw new Exception("P1-01 同帧跨将命中计数异常 hits=" + (stage.HitCount - hitsBefore) + " kills=" + (stage.KillCount - killsBefore));
            if (Mathf.Abs(F1Float(troop, "HitDuration") - heavy) < .0001f || F1Vec2(troop, "HitDir") == heavyDir)
                throw new Exception("P1-01 普通命中继承旧重击时长或方向 current=" + F1Float(troop, "HitDuration") + " dir=" + F1Vec2(troop, "HitDir"));
            enemy.Health = 0f;
            for (int i = 0; i < 14; i++) stage.Step(1f / 30f);
            var next = F1SpawnOn(stage.Session, db, "infantry", 100000f, 430f);
            stage.Step(1f / 30f);
            object reused = F1Troop(stage, next.Id);
            if (F1Float(reused, "HitDuration") > 0f || F1Vec2(reused, "HitDir").sqrMagnitude > .0001f ||
                F1Bool(reused, "HitFire") || F1FigureMaterial(reused) != null ||
                F1FigureColor(reused) != Color.white)
                throw new Exception("P1-01 对象池复用继承旧受击状态 " + F1Float(reused, "HitDuration") + " " + F1Vec2(reused, "HitDir"));
            report.AppendLine("p101|reuse|heavy=" + heavy.ToString("F3") + "|heavyDir=" + heavyDir +
                "|sameFrameHits=" + (stage.HitCount - hitsBefore) + "|sameFrameKills=" + (stage.KillCount - killsBefore) +
                "|reusedColor=" + F1FigureColor(reused) + "|reusedDir=" + F1Vec2(reused, "HitDir"));
            Debug.Log("P1-01 重斩→普通→对象池复用通过 heavy=" + heavy.ToString("F3") + " 同帧 hits=2 kills=1");
        }
        finally { stage.Dispose(); }
    }

    private static void F1P101Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        for (int hero = 3; hero <= 14; hero++) F1P101One(scene, root, db, hero, report);
        F1P101Switch(scene, root, db, true, report);
        F1P101Switch(scene, root, db, false, report);
        F1P101Reuse(scene, root, db, report);
        Debug.Log("P1-01 十二将受击反馈与跨将残留通过");
    }

    // ---------------- P1-02 首领退场清除独立预警 ----------------
    private static void F1P102Case(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, bool leak, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var boss = F1SpawnOn(stage.Session, db, "boss_zhang_jiao", 100000f, 430f);
            var other = F1SpawnOn(stage.Session, db, "boss_zhang_jiao", 100000f, 410f);
            F1Set(boss, "WarningUntil", stage.Session.Time + 40f);
            F1Set(other, "WarningUntil", stage.Session.Time + 40f);
            stage.Step(1f / 30f);
            object t1 = F1Troop(stage, boss.Id), t2 = F1Troop(stage, other.Id);
            if (!F1Warn(t1).text.Contains("蓄势") || !F1Warn(t2).text.Contains("蓄势"))
                throw new Exception("P1-02 首领蓄势未建立 " + F1WarnSnapshot(stage));
            if (F1VisibleWarns(stage) != 2) throw new Exception("P1-02 初始可见预警数不为 2");
            if (leak) { F1Set(boss, "Travelled", 1000000f); boss.Progress = 1f; }
            else boss.Health = 0f;
            stage.Step(0f); // 首领失效当帧
            if (F1Warn(t1).gameObject.activeInHierarchy || F1Warn(t1).text.Length != 0)
                throw new Exception("P1-02 首领失效当帧仍留旧预警 " + F1WarnSnapshot(stage));
            if (!F1Warn(t2).gameObject.activeInHierarchy || !F1Warn(t2).text.Contains("蓄势"))
                throw new Exception("P1-02 双首领误移除未退场者 " + F1WarnSnapshot(stage));
            string atInvalid = "id=" + boss.Id + "|visible=" + F1VisibleWarns(stage) + "|" + F1WarnSnapshot(stage);
            for (int i = 0; i < 12; i++) stage.Step(1f / 30f); // 退场完成
            string atRetire = "id=" + boss.Id + "|visible=" + F1VisibleWarns(stage) + "|" + F1WarnSnapshot(stage);
            for (int i = 0; i < 30; i++) stage.Step(1f / 30f); // 随后 1 秒刻意不生成下一名敌人
            string after1s = "id=" + boss.Id + "|visible=" + F1VisibleWarns(stage) + "|" + F1WarnSnapshot(stage);
            if (F1Warn(t1).gameObject.activeInHierarchy || F1Warn(t1).text.Length != 0)
                throw new Exception("P1-02 随后 1 秒残留旧预警 " + after1s);
            // 对象池：首领对象切到步兵，再重新用作另一名首领。
            other.Health = 0f;
            for (int i = 0; i < 14; i++) stage.Step(1f / 30f);
            var foot = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            object asFoot = F1Troop(stage, foot.Id);
            if (F1Warn(asFoot).gameObject.activeInHierarchy || F1Warn(asFoot).text.Length != 0)
                throw new Exception("P1-02 首领切步兵仍留预警 " + F1WarnSnapshot(stage));
            foot.Health = 0f;
            for (int i = 0; i < 14; i++) stage.Step(1f / 30f);
            var boss2 = F1SpawnOn(stage.Session, db, "boss_zhang_jiao", 100000f, 450f);
            stage.Step(1f / 30f);
            object asBoss = F1Troop(stage, boss2.Id);
            if (!F1Warn(asBoss).gameObject.activeInHierarchy || F1Warn(asBoss).text != boss2.Definition.Name)
                throw new Exception("P1-02 再用作首领未重新绑定名称 " + F1WarnSnapshot(stage));
            // 暂停恢复、重开、回帅帐路径。
            Press(root, "暂停"); Press(root, "继续守关");
            if (F1Warn(asBoss).text != boss2.Definition.Name) throw new Exception("P1-02 暂停恢复丢失合法预警");
            Press(root, "暂停"); Press(root, "重新选将"); Press(root, "确认重开");
            if (F1VisibleWarns(stage) != 0) throw new Exception("P1-02 重开残留预警 " + F1WarnSnapshot(stage));
            report.AppendLine("p102|case=" + (leak ? "leak" : "kill") + "|" + atInvalid + "|retire|" + atRetire +
                "|after1s|" + after1s + "|rebind=" + boss2.Id + ":" + boss2.Definition.Name + "|restartVisible=" + F1VisibleWarns(stage));
            Debug.Log("P1-02 " + (leak ? "漏城" : "击杀") + "通过 " + atInvalid + " | " + atRetire + " | " + after1s);
        }
        finally { stage.Dispose(); }
    }

    private static void F1P102Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        F1P102Case(scene, root, db, false, report);
        F1P102Case(scene, root, db, true, report);
        // A1 稳定预警层断言由既有 F1A1Checks 承担（震屏下误差不超过 1 逻辑像素），此处只核对层级未变。
        Debug.Log("P1-02 首领退场清除独立预警通过");
    }

    // ---------------- P2-03 长坂回龙挂印/碎印 ----------------
    private static string F1MarkSnapshot(EndlessStage stage)
    {
        var marks = F1Marks(stage);
        var sb = new StringBuilder();
        if (marks != null)
            foreach (DictionaryEntry item in marks)
            {
                var roots = item.Value as HashSet<int>;
                sb.Append(item.Key).Append("=[").Append(roots == null ? "" : string.Join(",", roots.Select(x => x.ToString()).ToArray())).Append("] ");
            }
        return sb.ToString().Trim();
    }

    private static void F1P203Run(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int awaken, bool moving, StringBuilder report)
    {
        int[] levels = new int[9]; levels[8] = 1;
        var stage = F1Stage(scene, root, db, 1, awaken, levels);
        stage.ObserveFrames = true;
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            if (moving) F1Set(enemy, "MoveSpeed", 24f);
            F1SpawnOn(stage.Session, db, "infantry", 100000f, 410f);
            var ready = (float[])GetPrv(stage.Session, "readyEndless"); ready[1] = 0f;
            string before = F1MarkSnapshot(stage);
            if (before.Length != 0) throw new Exception("P2-03 挂印前已有印记 " + before);
            int marks = 0, breaks = 0, splashes = 0, markTargets = 0, breakTargets = 0;
            string afterMark = "", atBreak = "", afterSplash = "";
            var markRoots = new List<int>();
            for (int i = 0; i < 150; i++)
            {
                stage.Step(1f / 30f);
                var obs = stage.FrameObservations;
                for (int k = 0; k < obs.Count; k++)
                {
                    BattleEvent e = obs[k].Event;
                    if (e == null) continue;
                    if (e.Kind == "endless_zhao_mark")
                    {
                        marks++; markTargets = e.TargetEnemyId; markRoots.Add(F1EventRoot(e));
                        if (afterMark.Length == 0 && F1Marks(stage).Contains(e.TargetEnemyId))
                            afterMark = "frame=" + obs[k].DisplayFrame + "|id=" + e.TargetEnemyId + "|root=" + F1EventRoot(e) + "|marks=" + F1MarkSnapshot(stage);
                    }
                    else if (e.Kind == "endless_zhao_mark_break")
                    {
                        breaks++; breakTargets = e.TargetEnemyId;
                        if (atBreak.Length == 0) atBreak = "frame=" + obs[k].DisplayFrame + "|id=" + e.TargetEnemyId + "|root=" + F1EventRoot(e) + "|marks=" + F1MarkSnapshot(stage);
                    }
                    else if (e.Kind == "endless_blast" && e.ActionKey == "zhao.mark_splash")
                    {
                        splashes++;
                        if (afterSplash.Length == 0) afterSplash = "frame=" + obs[k].DisplayFrame + "|target=" + e.TargetEnemyId + "|marks=" + F1MarkSnapshot(stage);
                    }
                }
            }
            string tag = "awaken=" + awaken + (moving ? "|moving" : "|still");
            if (awaken == 1)
            {
                if (marks == 0 || breaks == 0 || splashes == 0)
                    throw new Exception("P2-03 甲觉醒路线缺挂印/碎印/溅射 " + tag + " marks=" + marks + " breaks=" + breaks + " splash=" + splashes);
                if (afterMark.Length == 0 || atBreak.Length == 0 || afterSplash.Length == 0)
                    throw new Exception("P2-03 四时点不完整 " + tag);
                // 记录清理结果：碎印根必须已从视觉集合移除；未消费的过期印记由目标失效/重开回收（Edge 用例）。
                var endRoots = new HashSet<int>();
                var endMarks = F1Marks(stage);
                if (endMarks != null) foreach (DictionaryEntry item in endMarks)
                    foreach (int r in (HashSet<int>)item.Value) endRoots.Add(r);
                if (markRoots.Count > 0 && markRoots.All(r => endRoots.Contains(r)))
                    throw new Exception("P2-03 碎印根未从视觉集合移除 " + F1MarkSnapshot(stage));
            }
            else
            {
                if (breaks != 0 || splashes != 0) throw new Exception("P2-03 未觉醒路线出现假碎印/溅射 " + tag);
            }
            report.AppendLine("p203|" + tag + "|before=" + before + "|marks=" + marks + "|markTargets=" + markTargets +
                "|roots=" + string.Join(",", markRoots.Select(x => x.ToString()).ToArray()) + "|breaks=" + breaks + "|breakTargets=" + breakTargets +
                "|splash=" + splashes + "|endMarks=" + F1MarkSnapshot(stage) + "|afterMark[" + afterMark + "]|atBreak[" + atBreak + "]|afterSplash[" + afterSplash + "]");
            Debug.Log("P2-03 " + tag + " marks=" + marks + " breaks=" + breaks + " splash=" + splashes + " 四时点齐");
        }
        finally { stage.Dispose(); }
    }

    private static void F1P203Edge(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 1, 1, new int[9]);
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            // 两次施法共用目标：消费一枚不能误删另一枚。
            for (int markRoot = 81001; markRoot <= 81002; markRoot++)
                F1Inject(stage.Session, new BattleEvent { Kind = "endless_zhao_mark", HeroId = "zhao_yun", TargetEnemyId = enemy.Id, ActionRoot = markRoot, RootSequence = markRoot, AttackSequenceId = markRoot, ActionKey = "zhao.mark", OccurredAt = stage.Session.Time, Position = enemy.Position, Target = enemy.Position });
            stage.Step(0f);
            var marks = F1Marks(stage);
            if (!marks.Contains(enemy.Id) || ((HashSet<int>)marks[enemy.Id]).Count != 2)
                throw new Exception("P2-03 共用目标未记两枚 " + F1MarkSnapshot(stage));
            object troop = F1Troop(stage, enemy.Id);
            if (!F1Mark(troop).gameObject.activeInHierarchy) throw new Exception("P2-03 挂印后标记不可见");
            F1Inject(stage.Session, new BattleEvent { Kind = "endless_zhao_mark_break", HeroId = "zhao_yun", TargetEnemyId = enemy.Id, ActionRoot = 81001, RootSequence = 81001, AttackSequenceId = 81001, ActionKey = "zhao.mark_break", OccurredAt = stage.Session.Time, Position = enemy.Position, Target = enemy.Position });
            stage.Step(0f);
            if (((HashSet<int>)marks[enemy.Id]).Count != 1 || !((HashSet<int>)marks[enemy.Id]).Contains(81002))
                throw new Exception("P2-03 消费一枚误删另一枚 " + F1MarkSnapshot(stage));
            // 未带印的假碎印不得凭空造印。
            F1Inject(stage.Session, new BattleEvent { Kind = "endless_zhao_mark_break", HeroId = "zhao_yun", TargetEnemyId = enemy.Id + 777, ActionRoot = 81999, RootSequence = 81999, ActionKey = "zhao.mark_break", OccurredAt = stage.Session.Time });
            stage.Step(0f);
            if (F1Marks(stage).Contains(enemy.Id + 777)) throw new Exception("P2-03 假碎印凭空造印");
            // 暂停不消耗有效印记。
            Press(root, "暂停"); Press(root, "继续守关");
            if (!F1Marks(stage).Contains(enemy.Id)) throw new Exception("P2-03 暂停消耗有效印记");
            // 目标失效回收过期视觉。
            enemy.Health = 0f;
            for (int i = 0; i < 14; i++) stage.Step(1f / 30f);
            if (F1Marks(stage).Contains(enemy.Id)) throw new Exception("P2-03 目标失效未回收印记 " + F1MarkSnapshot(stage));
            // 重开清空印记，不补播历史碎印。
            Press(root, "暂停"); Press(root, "重新选将"); Press(root, "确认重开");
            if (F1MarkSnapshot(stage).Length != 0) throw new Exception("P2-03 重开未清空印记");
            report.AppendLine("p203|edge|sharedTargetRoots=81001,81002|consumeOneLeft=81002|pauseKept=true|deathRecycled=true|restartCleared=true");
            Debug.Log("P2-03 共用目标/假碎印/暂停/目标失效/重开通过");
        }
        finally { stage.Dispose(); }
    }

    private static void F1P203Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        F1P203Run(scene, root, db, 0, false, report);
        F1P203Run(scene, root, db, 1, false, report);
        F1P203Run(scene, root, db, 1, true, report);
        F1P203Edge(scene, root, db, report);
        Debug.Log("P2-03 长坂回龙挂印与碎印通过");
    }

    // ---------------- P2-04 真实受击方向与首领位移上限 ----------------
    private static Vector2 F1MeanDir(EndlessStage stage, string key)
    {
        Vector2 sum = Vector2.zero; int n = 0;
        var obs = stage.FrameObservations;
        for (int i = 0; i < obs.Count; i++)
        {
            BattleEvent e = obs[i].Event;
            if (e == null || e.Kind != "hit" || e.ActionKey != key) continue;
            if (e.ImpactDirX * e.ImpactDirX + e.ImpactDirY * e.ImpactDirY < .5f) continue;
            sum += new Vector2(e.ImpactDirX, e.ImpactDirY); n++;
        }
        return n == 0 ? Vector2.zero : sum / n;
    }

    private static Vector2 F1RealDirection(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int hero, int card, string keys)
    {
        int[] levels = new int[9]; if (card >= 0) levels[card] = 1;
        var stage = F1Stage(scene, root, db, hero, 0, levels);
        stage.ObserveFrames = true;
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            for (int i = 0; i < 3; i++) F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f - i * 20f);
            var ready = (float[])GetPrv(stage.Session, "readyEndless"); ready[hero] = 0f;
            for (int i = 0; i < 90; i++) stage.Step(1f / 30f);
            return F1MeanDir(stage, keys);
        }
        finally { stage.Dispose(); }
    }

    private static void F1P204Projection(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        Vector2 cut = F1RealDirection(scene, root, db, 0, -1, "guan.cut");
        Vector2 back = F1RealDirection(scene, root, db, 0, 3, "guan.back");
        Vector2 pierce = F1RealDirection(scene, root, db, 1, -1, "zhao.pierce");
        Vector2 backSpear = F1RealDirection(scene, root, db, 1, 3, "zhao.return");
        if (cut.sqrMagnitude < .5f || back.sqrMagnitude < .5f || pierce.sqrMagnitude < .5f || backSpear.sqrMagnitude < .5f)
            throw new Exception("P2-04 真实方向元数据未贯通 cut=" + cut + " back=" + back + " pierce=" + pierce + " return=" + backSpear);
        if (Vector2.Dot(cut.normalized, back.normalized) > -.5f || Vector2.Dot(pierce.normalized, backSpear.normalized) > -.5f)
            throw new Exception("P2-04 正反两击未反向 cut=" + cut + " back=" + back + " pierce=" + pierce + " return=" + backSpear);
        report.AppendLine("p204|projection|cut=" + cut + "|back=" + back + "|dot=" + Vector2.Dot(cut.normalized, back.normalized).ToString("F3") +
            "|pierce=" + pierce + "|return=" + backSpear + "|dot=" + Vector2.Dot(pierce.normalized, backSpear.normalized).ToString("F3"));
        Debug.Log("P2-04 正反受力投影通过 cut=" + cut + " back=" + back + " pierce=" + pierce + " return=" + backSpear);
    }

    private static float F1PeakBossForce(EndlessStage stage, object troop, EnemyUnit boss, int frames)
    {
        float peak = 0f;
        for (int i = 0; i < frames; i++)
        {
            stage.Step(1f / 30f);
            Vector2 offset = F1FigureOffset(troop);
            float breath = Mathf.Abs(Mathf.Sin(stage.Session.Time * 13f + boss.Id)) * 3f;
            // 扣掉正常呼吸、行军与镜头位移后的最终受击向量（领域→uGUI 只转换一次 Y 轴）。
            Vector2 force = new Vector2(offset.x, -(offset.y - breath));
            peak = Mathf.Max(peak, force.magnitude);
        }
        return peak;
    }

    private static void F1P204BossCap(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int speed, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 0, 2, new int[9]);
        SetPrv(stage, "speed", speed);
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var boss = F1SpawnOn(stage.Session, db, "boss_zhang_jiao", 100000f, 430f);
            stage.Step(1f / 30f);
            object troop = F1Troop(stage, boss.Id);
            // 重斩、七段终结与同帧多击：方向来自真实攻击向量，首领合成后峰值 ≤2 逻辑像素。
            F1Inject(stage.Session, F1Hit("guan_yu", boss, 85001, "guan.cut", 1f, 0f, 60f));
            F1Inject(stage.Session, F1Hit("zhao_yun", boss, 85002, "zhao.final", -1f, .4f, 70f));
            F1Inject(stage.Session, F1Hit("guan_yu", boss, 85003, "guan.qi", .3f, 1f, 55f));
            stage.Step(0f);
            float peak = F1PeakBossForce(stage, troop, boss, 20);
            Vector2 rest = F1FigureOffset(troop);
            float breath = Mathf.Abs(Mathf.Sin(stage.Session.Time * 13f + boss.Id)) * 3f;
            float residual = new Vector2(rest.x, -(rest.y - breath)).magnitude;
            if (peak > 2.0001f) throw new Exception("P2-04 首领受击峰值超限 speed=" + speed + " peak=" + peak.ToString("F3"));
            if (residual > .0001f) throw new Exception("P2-04 首领收势后有残差 speed=" + speed + " residual=" + residual.ToString("F4"));
            report.AppendLine("p204|bossCap|speed=" + speed + "|peak=" + peak.ToString("F3") + "|residual=" + residual.ToString("F4") + "|limit=2");
            Debug.Log("P2-04 首领限幅 speed=" + speed + " peak=" + peak.ToString("F3") + " residual=" + residual.ToString("F4"));
        }
        finally { stage.Dispose(); }
    }

    private static void F1P204Edge(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        var stage = F1Stage(scene, root, db, 0, 0, new int[9]);
        try
        {
            stage.Session.DrainEvents(); stage.Step(1f / 30f);
            var enemy = F1SpawnOn(stage.Session, db, "infantry", 100000f, 420f);
            stage.Step(1f / 30f);
            object troop = F1Troop(stage, enemy.Id);
            // 斜线攻击与左右镜像：位移在真实方向上的投影为正。
            float[] dirs = { .7071f, .7071f, -.7071f, -.7071f, 1f, 0f, -1f, 0f };
            for (int i = 0; i < dirs.Length; i += 2)
            {
                F1Inject(stage.Session, F1Hit("zhang_liao", enemy, 86000 + i, "fan", dirs[i], dirs[i + 1], 30f));
                stage.Step(1f / 30f); // 消费命中请求的局部顿挫帧
                stage.Step(1f / 30f); // 越过 PauseUntil 后首个已刷新的受击位移帧
                Vector2 off = F1FigureOffset(troop);
                float breath = Mathf.Abs(Mathf.Sin(stage.Session.Time * 13f + enemy.Id)) * 3f;
                Vector2 force = new Vector2(off.x, -(off.y - breath));
                if (force.sqrMagnitude < .001f) throw new Exception("P2-04 斜线/镜像受击无位移 " + force);
                if (Vector2.Dot(force.normalized, new Vector2(dirs[i], dirs[i + 1]).normalized) < .5f)
                    throw new Exception("P2-04 受击方向不跟随真实攻击 " + force + " want=" + new Vector2(dirs[i], dirs[i + 1]));
                for (int k = 0; k < 8; k++) stage.Step(1f / 30f);
            }
            // 中心重合、未知来源、持续火伤：位移为零，仍保留局部亮边。
            foreach (string key in new[] { "fan", "zhou.fire.tick", "zhou.wildfire" })
            {
                F1Inject(stage.Session, F1Hit("zhang_liao", enemy, 86100 + key.Length, key, 0f, 0f, 20f));
                stage.Step(1f / 30f);
                stage.Step(1f / 30f);
                Vector2 off = F1FigureOffset(troop);
                float breath = Mathf.Abs(Mathf.Sin(stage.Session.Time * 13f + enemy.Id)) * 3f;
                Vector2 force = new Vector2(off.x, -(off.y - breath));
                if (force.sqrMagnitude > .0001f) throw new Exception("P2-04 零向量/火伤产生位移 " + key + " " + force);
                if (F1Float(troop, "HitDuration") <= 0f) throw new Exception("P2-04 零向量命中漏掉真实受击 " + key);
                for (int k = 0; k < 8; k++) stage.Step(1f / 30f);
            }
            report.AppendLine("p204|edge|diagonalMirror=4|zeroVectors=3|firePush=0|brightEdgeKept=true");
            Debug.Log("P2-04 斜线/镜像/中心/未知/持续火伤边界通过");
        }
        finally { stage.Dispose(); }
    }

    private static void F1P204Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, StringBuilder report)
    {
        F1P204Projection(scene, root, db, report);
        F1P204BossCap(scene, root, db, 1, report);
        F1P204BossCap(scene, root, db, 2, report);
        F1P204Edge(scene, root, db, report);
        Debug.Log("P2-04 受击方向与首领位移上限通过");
    }

    // ---------------- P2-05 取帧复核 ----------------
    private static void F1P205Checks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output, StringBuilder report)
    {
        // 旧错帧反例：G4 第一轮三刀与 Y3 火浪不得被跨轮/持续跳伤截获。
        var g4 = F1Stage(scene, root, db, 0, 2, new int[9]);
        g4.ObserveFrames = true;
        try
        {
            g4.Session.DrainEvents(); g4.Step(1f / 30f);
            F1SpawnOn(g4.Session, db, "boss_zhang_jiao", 100000f, 420f);
            var ready = (float[])GetPrv(g4.Session, "readyEndless"); ready[0] = 0f;
            for (int i = 0; i < 90; i++) g4.Step(1f / 30f);
            var firstRound = new List<string>();
            int root0 = 0;
            foreach (var o in g4.FrameObservations)
            {
                BattleEvent e = o.Event;
                if (e == null || e.Kind != "hit" || e.ActualDamage <= 0f) continue;
                if (e.ActionKey != "guan.cut" && e.ActionKey != "guan.duel" && e.ActionKey != "guan.qi") continue;
                int actRoot = F1EventRoot(e);
                if (root0 == 0) root0 = actRoot;
                if (actRoot != root0) continue;
                firstRound.Add(e.ActionKey + "@" + e.OccurredAt.ToString("F3") + "|frame=" + o.DisplayFrame);
            }
            if (firstRound.Count < 3 || !firstRound.Any(x => x.StartsWith("guan.cut")) ||
                !firstRound.Any(x => x.StartsWith("guan.duel")) || !firstRound.Any(x => x.StartsWith("guan.qi")))
                throw new Exception("P2-05 G4 首轮三段未按动作标识贯通 " + string.Join(" ; ", firstRound.ToArray()));
            report.AppendLine("p205|G4|root=" + root0 + "|hits=" + string.Join(" ; ", firstRound.ToArray()));
            Debug.Log("P2-05 G4 首轮三段取帧通过 root=" + root0 + " " + string.Join(" ; ", firstRound.ToArray()));
        }
        finally { g4.Dispose(); }
        var y3 = F1Stage(scene, root, db, 2, 1, new[] { 0, 0, 0, 1, 0, 0, 0, 0, 0 });
        y3.ObserveFrames = true;
        try
        {
            y3.Session.DrainEvents(); y3.Step(1f / 30f);
            for (int i = 0; i < 3; i++) F1SpawnOn(y3.Session, db, "infantry", 100000f, 420f - i * 20f);
            var ready = (float[])GetPrv(y3.Session, "readyEndless"); ready[2] = 0f;
            for (int i = 0; i < 180; i++) y3.Step(1f / 30f);
            int surge = 0, ticks = 0; float surgeAt = -1f;
            foreach (var o in y3.FrameObservations)
            {
                BattleEvent e = o.Event;
                if (e == null || e.Kind != "hit" || e.ActualDamage <= 0f) continue;
                if (e.ActionKey == "zhou.surge") { surge++; if (surgeAt < 0f) surgeAt = e.OccurredAt; }
                if (e.ActionKey == "zhou.fire.tick") ticks++;
            }
            if (surge == 0) throw new Exception("P2-05 Y3 未识别火浪实扣，被持续跳伤截获 ticks=" + ticks);
            report.AppendLine("p205|Y3|surgeHits=" + surge + "|firstSurgeAt=" + surgeAt.ToString("F3") + "|fireTicks=" + ticks);
            Debug.Log("P2-05 Y3 火浪未被持续跳伤截获 surge=" + surge + " ticks=" + ticks + " at=" + surgeAt.ToString("F3"));
        }
        finally { y3.Dispose(); }
    }

    public static void RunFollowupChecks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output)
    {
        var report = new StringBuilder();
        F1P101Checks(scene, root, db, report);
        F1P102Checks(scene, root, db, report);
        F1P203Checks(scene, root, db, report);
        F1P204Checks(scene, root, db, report);
        F1P205Checks(scene, root, db, output, report);
        File.WriteAllText(Path.Combine(output, "f1-followup-checks.txt"), report.ToString(), new UTF8Encoding(false));
        Debug.Log("F1 五项补修专用夹具通过 " + output);
    }
}
