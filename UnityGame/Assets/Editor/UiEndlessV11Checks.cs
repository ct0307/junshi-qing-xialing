using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static partial class UiEndlessChecks
{
    private static void CheckV11(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("无尽演武 " + message);
    }

    private static void LayoutV11(UiRefinementChecks.Scene scene, string output, string name, params string[] buttons)
    {
        foreach (var size in new[] { new Vector2Int(2400, 1080), new Vector2Int(1920, 1200), new Vector2Int(1920, 1080) })
            UiMobileChecks.Capture(scene, size.x, size.y, Path.Combine(output, name + "-" + size.x + "x" + size.y + ".png"), () =>
            {
                foreach (string button in buttons) PressHub(scene, button, false);
            });
    }

    private static void CompareV11(BattleSession a, BattleSession b)
    {
        CheckV11(JsonUtility.ToJson(a.Endless.Capture()) == JsonUtility.ToJson(b.Endless.Capture())
            && a.Time == b.Time && a.CurrentWave == b.CurrentWave && a.CastleHealth == b.CastleHealth
            && a.DefeatedCount == b.DefeatedCount && a.EndlessDamage.SequenceEqual(b.EndlessDamage)
            && a.EndlessKills.SequenceEqual(b.EndlessKills) && a.EndlessCasts.SequenceEqual(b.EndlessCasts)
            && a.DispatchWindow == b.DispatchWindow && a.DispatchSeat == b.DispatchSeat && a.DispatchPref == b.DispatchPref
            && a.DispatchUntilWave == b.DispatchUntilWave && a.DispatchSkipped == b.DispatchSkipped, "续守对账失败 " + a.Time + "/" + b.Time);
    }

    private static LevelDefinition MapV11(GameDatabase db)
    {
        return JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin")));
    }

    private static void LegacyV11(UiRefinementChecks.Scene scene, GameDatabase db, EndlessStorage store)
    {
        for (int rule = 1; rule <= 5; rule++)
        {
            EndlessCheckpoint cp;
            if (rule == 1 || rule == 4)
            {
                string fixture = rule == 1 ? "legacy-rc1" : "rules4-unity";
                cp = JsonUtility.FromJson<EndlessCheckpoint>(File.ReadAllText("../docs/engineering/endless-v1-" + fixture + "-checkpoint.json"));
            }
            else
            {
                var run = BattleSession.CreateEndless(db, MapV11(db), 10, 15, rule);
                run.HireEndlessOpening(run.Endless.Opening[0]);
                run.Start();
                for (int i = 0; i < 3000 && run.LastCheckpoint == null; i++) run.Tick(1f / 30);
                cp = run.LastCheckpoint;
            }
            store.ClearCheckpoint();
            CheckV11(cp != null && store.SaveCheckpoint(cp), "旧档写入 " + rule);
            using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store))
            {
                PressHub(scene, "继续守关");
                var s = stage.Session;
                CheckV11(s.Endless.RulesVersion == rule && s.CurrentWave == cp.Wave && s.Endless.Funds == cp.Funds
                    && s.DispatchPref == cp.DispatchPref && s.DispatchUntilWave == cp.DispatchUntilWave
                    && stage.UpdateBattleFocus(new Point2(900, 500), false) == (rule < 5) && !s.DispatchOpen, "旧档续守 " + rule);
                stage.UpdateBattleFocus(null, true);
                if (rule < 5 && s.Endless.Roster.Count < 5)
                {
                    StepUntilFunds(stage, s.Endless.Price);
                    PressHub(scene, "招募");
                    PressHub(scene, "随机招募  " + s.Endless.Price);
                    CheckV11(s.Endless.Roster.Count == cp.Roster.Length + 1, "旧档增援 " + rule);
                }
            }
            Debug.Log("V1.1 旧档续守通过 rules=" + rule);
        }
    }

    // 满阶注入只比较固定阵位和实际帧事件，不参与自然局或续守。
    private static void SeatsV11(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        foreach (int seat in new[] { 4, 1 })
        using (var stage = CreateCheckStage(scene, scene.Root, db,
            seat == 4 ? new[] {1, 2, 10, 7, 4} : new[] {7, 2, 10, 1, 4}, true, true, 2, 5))
        {
            var s = stage.Session;
            stage.ObserveFrames = true;
            var times = new List<double>();
            var timer = new System.Diagnostics.Stopwatch();
            var marks = (System.Collections.IDictionary)GetPrv(s, "zhaoMarks");
            var fires = (System.Collections.IList)GetPrv(s, "endlessFires");
            int peak = 0, fire = 0, contact = 0, strokes = 0, batches = 0;
            long growth = 0;
            int gc = GC.CollectionCount(0);
            float radius = EndlessCardPreview.Value(63, 3, 1);
            for (int i = 0; i < 3600; i++)
            {
                long start = GC.GetTotalMemory(false);
                timer.Restart();
                stage.Step(1f / 30);
                timer.Stop();
                growth += Math.Max(0L, GC.GetTotalMemory(false) - start);
                times.Add(timer.Elapsed.TotalMilliseconds);
                if (s.Enemies.Any(x => x.Health > 0 && Point2.Distance(x.Position, s.Heroes[seat-1].Position) <= radius)) contact++;
                peak = Math.Max(peak, marks.Count);
                fire = Math.Max(fire, fires.Count);
                strokes = Math.Max(strokes, stage.ActiveStrokes);
                if (i == 900 || i == 3150)
                {
                    Shot(scene, output, "seat-" + seat + "-" + i);
                    batches = Math.Max(batches, UnityEditor.UnityStats.batches);
                }
            }
            var events = stage.FrameObservations.Select(x => x.Event).ToList();
            int charge = events.Count(x => x.Kind == "endless_charge"), shatter = events.Count(x => x.Kind == "endless_shatter");
            int back = events.Count(x => x.Kind == "endless_return");
            var ready = (float[])GetPrv(s, "readyEndless");
            for (int i = 0; i < ready.Length; i++) ready[i] = 100000;
            for (int i = 0; i < 90; i++) stage.Step(1f / 30);
            times.Sort();
            var tex = (Texture2D)GetPrv(stage, "signature");
            Debug.Log("V1.1 注入 seat=" + seat + " seed=" + s.Endless.Seed + " nearSeconds=" + contact / 15f + " damage=" + s.EndlessDamage[7] +
                " kills=" + s.EndlessKills[7] + " leaks=" + s.LeakedCount + " charge=" + charge + " shatter=" + shatter +
                " return=" + back + " fires=" + fire + " marks=" + peak + "/" + marks.Count + " strokes=" + strokes +
                " stepP95ms=" + times[3420] + " positiveHeapDelta=" + growth + " gc0=" + (GC.CollectionCount(0) - gc) + " batches=" + batches +
                " signatureBytes=" + UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex));
            CheckV11(marks.Count == 0 && peak > 0 && charge > 0 && back > 0 && fire > 1 && shatter > 0, "五将触发与枪印归零");
        }
    }

    private static void CheckMaxRankHud(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        using (var stage = CreateCheckStage(scene, scene.Root, db, new[] {2,0,13,1,14}, true, true, 2, 6))
        {
            var s = stage.Session;
            var d = s.Endless;
            foreach (int hero in d.Roster)
            {
                for (int k = 0; k < 9; k++) d.Levels[hero * 9 + k] = k < 8 ? 1 : 0;
                CheckV11(d.HeroTotal(hero) == d.RankLimit, "满阶夹具");
            }
            d.Offers.Clear();
            CallPrv(stage, "RefreshHud");
            bool captured = false;
            for (int i = 0; i < 8000 && s.CurrentWave <= 12 && s.State == BattleState.Running; i++)
            {
                int balance = d.Funds;
                stage.Step(.05f);
                CheckV11(!s.DispatchOpen && s.DispatchPref == 0 && balance <= d.Funds, "满阶跨波扣费或改目标");
                if (!captured && s.Enemies.Any(x => x.Definition.IsBoss && x.Health > 0))
                {
                    CheckV11(scene.Root.GetComponentsInChildren<Text>().Any(label => label.text.Contains(s.Enemies.First(enemy => enemy.Definition.IsBoss && enemy.Health > 0).Definition.Name)
                        && label.rectTransform.anchoredPosition.y <= -100), "首领名被顶栏遮挡");
                    LayoutV11(scene, output, "max-rank", "暂停", "战绩", "将印_0", "将印_4");
                    var chief = s.Enemies.First(x => x.Definition.IsBoss && x.Health > 0);
                    foreach (var label in scene.Root.GetComponentsInChildren<Text>())
                        if (label.enabled && label.name.StartsWith("命中伤害_"))
                        {
                            var delta = label.rectTransform.anchoredPosition - new Vector2(chief.Position.X, -chief.Position.Y);
                            CheckV11(Mathf.Abs(delta.x) > 170 || delta.y > 190 || delta.y < -100, "入场飘字遮住首领");
                        }
                    captured = true;
                }
            }
            CheckV11(captured && s.CurrentWave >= 13 && !scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("调度"))
                && !scene.Root.GetComponentsInChildren<Button>().Any(b => b.name == "强化" || b.name.Contains("调度")), "满阶跨两轮敌将战");
            Debug.Log("满阶界面跨波通过 wave=" + s.CurrentWave);
        }
    }

    private static void TempoV12(UiRefinementChecks.Scene scene, GameDatabase db)
    {
        foreach (int rate in new[]{1,2})
        using(var stage=new EndlessStage(new UiFactory(),scene.Root,db,new EndlessStorage((key,f)=>f,(k,v)=>{},()=>{}),null,false,332,EndlessDraft.V13RulesVersion))
        {
            Press(scene.Root,"新开一局"); Press(scene.Root,"招募_11"); Press(scene.Root,"招募"); Press(scene.Root,"招募_0");
            if(rate==2) Press(scene.Root,"同步");
            var control=BattleSession.CreateEndless(db,MapV11(db),332,15,EndlessDraft.V13RulesVersion);
            control.HireEndlessOpening(11);control.Start();control.HireEndlessChoice(0,1);
            var b=stage.Session;
            int frames=0;
            float waveOne=0;
            while(b.CurrentWave<7 && frames<18000)
            {
                stage.Step(1f/60);
                frames++;
                while(control.SimulationSteps<b.SimulationSteps && control.State==BattleState.Running)
                {
                    control.Tick(1f/30);control.DrainEvents();
                }
                CheckV11(control.Time==b.Time && control.Enemies.Count==b.Enemies.Count && control.Endless.Funds==b.Endless.Funds
                    && control.EndlessDamage.SequenceEqual(b.EndlessDamage) && control.DefeatedCount==b.DefeatedCount,"开局播放影响判定");
                if(b.CurrentWave==2 && waveOne==0)waveOne=frames/60f;
            }
            Debug.Log("V1.2 tempo x"+rate+" wave1="+waveOne+" wave6="+frames/60f+" sim="+b.Time);
            CheckV11(Math.Abs(waveOne-16.8f/rate)<.09f && b.CurrentWave==7,"首波时长");
        }
    }

    public static EndlessStage AudioFixtureV12(RectTransform root, GameDatabase db, int rate)
    {
        int[] team={11,0,1,3,2};
        var stage=CreateCheckStage(null,root,db,team,true,false,rate,6);
        var b=stage.Session;
        b.Endless.Offers.Clear();
        foreach(int h in team)
        {
            for(int k=0;k<9;k++) b.Endless.Levels[h*9+k]=k==8 ? 0 : 1;
            b.Endless.Awaken[h]=h==3 || h==0 ? 1 : 2;
        }
        for(int i=0;i<42;i++) F1Spawn(b,db,"infantry",500000,580+26*i);
        return stage;
    }

    // 独立满阶阵容复测表现和两次敌将战，不修改自然局的城防、收入和成长。
    private static void MotionV12(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        foreach (int rate in new[]{1,2})
        using (var stage = AudioFixtureV12(scene.Root,db,rate))
        {
            var b = stage.Session;
            var poses=(bool[])GetPrv(stage,"poseActive");
            var ticks=new int[3];
            int held=0, maxFrames=0, sample=0;
            var troops=(System.Collections.IDictionary)GetPrv(stage,"troops");
            var records=new List<string>{"frame,id,logic,display,dead"};
            var last=new Dictionary<int,float>();
            float jump=0,draw=0;
            for(int i=0;i<900;i++)
            {
                stage.Step(1f/60);
                for(int j=0;j<3;j++) if(poses[j]) ticks[j]++;
                held=poses[0]?held+1:0;
                maxFrames=Math.Max(maxFrames,held);
                foreach(System.Collections.DictionaryEntry entry in troops)
                {
                    var unit=(EnemyUnit)entry.Value.GetType().GetField("Unit").GetValue(entry.Value);
                    float logic=BattleSession.RouteDistanceOf(unit), display=(float)entry.Value.GetType().GetField("Travel").GetValue(entry.Value);
                    float previous;
                    bool dead=unit.Health<=0 || unit.Progress>=1;
                    if(last.TryGetValue(unit.Id,out previous))
                    {
                        draw=Math.Max(draw,Math.Abs(display-previous));
                        if(dead) CheckV11(display==previous,"死亡后移动");
                    }
                    last[unit.Id]=display;
                    jump=Math.Max(jump,Math.Abs(logic-display));
                    if(Math.Abs(logic-display)>.1f || dead) records.Add(i+","+unit.Id+","+logic+","+display+","+dead);
                }
                if (rate==2 && ((sample==0 && jump>100) || (sample>0 && sample<15)))
                    Shot(scene,output,"move-"+(sample++).ToString("00"),1920,1080);
                if(i==449)
                {
                    float frozen=b.Time;
                    stage.Back(); stage.Step(.5f);
                    CheckV11(b.Time==frozen,"动作暂停"); stage.Back();
                }
            }
            File.WriteAllLines(Path.Combine(output,"motion-"+rate+".csv"),records.ToArray());
            Debug.Log("V1.2 motion x"+rate+" poses="+string.Join("/",ticks)+" guanFrames="+maxFrames+" lag="+jump+" displayStep="+draw+" audioRequests="+stage.AudioSubmitted+" carried="+b.SunCarried);
            CheckV11(ticks.Min()>0 && maxFrames>=5 && draw<50,"动作与位移");
            if(rate==1)continue;
            CheckV11(jump>40,"携兵或聚怪样本");
            PressHub(scene,"战绩"); PressHub(scene,"战报_0"); Shot(scene,output,"specialty");
        }
    }

    private static void CheckBossAnchor(UiRefinementChecks.Scene scene, GameDatabase db)
    {
        using (var stage = F1Stage(scene, scene.Root, db, 0, 0, null))
        {
            var boss = F1Spawn(stage.Session, db, "boss_zhang_jiao", 10000, 320);
            var board = (RectTransform)GetPrv(stage, "board");
            foreach (var shift in new[] {Vector2.zero, new Vector2(6, -4)})
            {
                ((RectTransform)GetPrv(stage, "view")).anchoredPosition = shift;
                CallPrv(stage, "Soldiers", stage.Session.Time);
                var unit = F1Troop(stage, boss.Id);
                var bar = (RectTransform)F1Transform(unit, "Bar");
                var warn = F1Warn(unit).rectTransform;
                float center = board.InverseTransformPoint(bar.TransformPoint(bar.rect.center)).x;
                float title = board.InverseTransformPoint(warn.TransformPoint(warn.rect.center)).x;
                CheckV11(Mathf.Abs(center - boss.Position.X) < .1f && Mathf.Abs(title - center) < .1f,
                    "首领名条偏移 脚底=" + boss.Position.X + " 血槽=" + center + " 名字=" + title);
            }
        }
    }

    private static PointerEventData HoldStart(UiRefinementChecks.Scene scene, GameObject target)
    {
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        var rect = (RectTransform)target.transform;
        var data = new PointerEventData(EventSystem.current) { eligibleForClick = true,
            position = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center)) };
        var hits = new List<RaycastResult>();
        scene.Raycaster.Raycast(data, hits);
        CheckV11(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject) == target,
            "长按热区 " + target.name + " 命中 " + (hits.Count == 0 ? "无" : hits[0].gameObject.name));
        ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
        return data;
    }

    private static void CheckReadouts(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        using (var stage = CreateCheckStage(scene, scene.Root, db, new[] {1,2,10,4,14}, true, false, 2, 6))
        {
            var s = stage.Session;
            foreach (int h in s.Endless.Roster)
                for (int i = 0; i < 9; i++) s.Endless.Levels[9*h+i] = i < 8 ? 1 : 0;
            s.Endless.Offers.Clear();
            CallPrv(stage, "RefreshHud");
            var hud = (RectTransform)GetPrv(stage, "hud");
            var hero = ((RectTransform)GetPrv(stage, "stable")).Find("查阅武将_0").gameObject;
            var button = hud.Find("将印_0").gameObject;
            var press = HoldStart(scene, hero);
            stage.Step(.2f);
            CheckV11(!hud.Find("临阵武技"), "提前打开浮窗");
            ExecuteEvents.Execute(hero, press, ExecuteEvents.pointerExitHandler);
            stage.Step(.25f);
            CheckV11(!hud.Find("临阵武技"), "滑出未取消");
            foreach (var target in new[] {hero, button})
            {
                press = HoldStart(scene, target);
                int before = s.SimulationSteps;
                for (int i = 0; i < 30; i++) stage.Step(1f/30);
                var panel = hud.Find("临阵武技");
                CheckV11(panel && panel.gameObject.activeSelf && s.SimulationSteps - before == 45 && stage.Mode == 0,
                    "长按中断 2× 战斗");
                var entries = panel.GetComponentsInChildren<Text>();
                CheckV11(entries.Any(t => t.text == "七进七出") && entries.Any(t => t.text == "枪路长度 390")
                    && entries.Any(t => t.text == "破围") && !entries.Any(t => t.text == "逆鳞"), "已学与未学武技");
                if (target == hero) LayoutV11(scene, output, "inspect", "暂停", "战绩", "将印_4");
                ExecuteEvents.Execute(target, press, ExecuteEvents.pointerUpHandler);
                CheckV11(!press.eligibleForClick && !panel.gameObject.activeSelf && stage.Mode == 0, "松手误点");
            }
            press = HoldStart(scene, button);
            stage.Step(.1f);
            ExecuteEvents.Execute(button, press, ExecuteEvents.pointerUpHandler);
            if (press.eligibleForClick) ExecuteEvents.Execute(button, press, ExecuteEvents.pointerClickHandler);
            CheckV11(stage.Mode == 8, "将印短按");
            stage.Back();
            foreach (int h in new[] {1,1,2})
                F1Inject(s, new BattleEvent { Kind = "hit", HeroId = EndlessRoster.Get(h).Id,
                    Position = new Point2(530,260), TargetEnemyId = 9999, ActualDamage = 123, Amount = 900 });
            stage.Step(0);
            var labels = hud.parent.GetComponentsInChildren<Text>().Where(t => t.name.StartsWith("命中伤害_") && t.enabled).ToArray();
            CheckV11(labels.Length == 2 && labels.Any(t => t.text.Contains("赵云") && t.text.Contains("246")) &&
                labels.Any(t => t.text.Contains("周瑜") && t.text.Contains("123")), "实际伤害合并或归属错误");
            PressHub(scene, "暂停"); PressHub(scene, "伤害数字"); PressHub(scene, "继续守关");
            stage.Step(.1f);
            CheckV11(!labels.Any(t => t.enabled), "数字关闭残留");
            Debug.Log("长按武将、将印、滑出、短按、2×、伤害归属与合并通过");
        }
    }

    // 单独取帧，不改变自然验收局。高生命首领用于观察血条和集火，不计入平衡数据。
    private static void CaptureInspectPreview(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        if (Environment.GetEnvironmentVariable("YANYI_INSPECT_PREVIEW") != "1") return;
        string dir = Path.Combine(output, "frames");
        Directory.CreateDirectory(dir);
        using (var stage = CreateCheckStage(scene, scene.Root, db, new[] {1,2,10,0,14}, true, false, 1, 6))
        {
            var s = stage.Session;
            foreach (int h in s.Endless.Roster)
                for (int k = 0; k < 9; k++) s.Endless.Levels[9*h+k] = k < 8 ? 1 : 0;
            s.Endless.Offers.Clear();
            for (int i = 0; i < s.Heroes.Count; i++)
            {
                int h = s.Endless.Roster[i];
                ((Image[])GetPrv(stage, "officers"))[h].sprite = new UiFactory().LoadSprite(
                    "Game/Endless/AwakenV11/" + EndlessRoster.Get(h).Id + "_b");
            }
            var boss = F1Spawn(s, db, "boss_zhang_jiao", 68000, 300);
            F1Set(boss, "MoveSpeed", 58f);
            for (int j = 0; j < 9; j++) F1Spawn(s, db, "infantry", 900, 45 + 27 * j);
            var target = ((RectTransform)GetPrv(stage, "stable")).Find("查阅武将_0").gameObject;
            PointerEventData data = null;
            for (int frame = 0; frame < 180; frame++)
            {
                if (frame == 45) data = HoldStart(scene, target);
                if (frame == 146) ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
                stage.Step(1f/30);
                Shot(scene, dir, frame.ToString("000"), 1600, 900);
            }
            CheckV11(s.SimulationSteps == 135 && stage.Mode == 0, "连续长按预览推进异常");
        }
    }

    public static void RunV11()
    {
        string envOutput = Environment.GetEnvironmentVariable("YANYI_V11_OUTPUT");
        string output = string.IsNullOrEmpty(envOutput)
            ? UiCheckOutput.Prepare("endless-v11")
            : envOutput;
        if (!string.IsNullOrEmpty(envOutput) && Directory.Exists(output)) throw new IOException("拒绝覆盖 " + output);
        Directory.CreateDirectory(output);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        var kv = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => {});
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var root = scene.Root;
            CheckBossAnchor(scene, db);
            CheckReadouts(scene, db, output);
            CaptureInspectPreview(scene, db, output);
            EndlessStage stage = null;
            Action<string> click = name => PressHub(scene, name);
            Func<string, Button> find = name => root.GetComponentsInChildren<Button>().Last(b => b.name == name);
            scene.Flow.OnOpenEndless = () => stage = new EndlessStage(new UiFactory(), root, db, store,
                () => { stage.Dispose(); stage = null; scene.Flow.ShowMainMenu(); }, false, 680, EndlessDraft.V13RulesVersion);
            scene.Flow.ShowTitle();
            click("启动进入大厅");
            var hotspot = RosterHotspot(scene);
            try
            {
                click("无尽演武");
                click("新开一局");
                var s = stage.Session;
                var d = s.Endless;
                CheckV11(d.RulesVersion == EndlessDraft.V13RulesVersion && s.AutoEndless && d.Funds == 200, "默认入口");
                // 冷启仅重建页面和会话，唯一传递的数据是隔离存储中的序列化断点。
                Action resume = () =>
                {
                    var direct = stage.Session;
                    click("返回帅帐");
                    click("确认返回");
                    click("无尽演武");
                    click("继续守关");
                    CheckV11(stage.Mode == 0, "续守按钮");
                    s = stage.Session;
                    d = s.Endless;
                    CompareV11(direct, s);
                    Debug.Log("V1.2 冷启对账 wave=" + s.CurrentWave + " seats=" + d.Roster.Count + " funds=" + d.Funds);
                };
                int[] prices = {100, 100, 150, 200, 250};
                int[] priority = {1,2,0,10,5,14,11,13,4,3,12,6,8,9,7};
                for (int seat = 0; seat < 5; seat++)
                {
                    if (seat > 0) StepUntilFunds(stage, prices[seat]);
                    var before = JsonUtility.ToJson(d.Capture());
                    if (seat > 0)
                    {
                        CallPrv(stage, "TryShortcut", KeyCode.Q);
                        CheckV11(stage.Mode == 1, "Q 招募");
                        click("返回战场"); click("招募");
                        CheckV11(before == JsonUtility.ToJson(d.Capture()), "取消后换人或换牌");
                    }
                    CheckV11(d.Opening.Distinct().Count() == 3 && !d.Opening.Any(d.Roster.Contains), "三选一");
                    if (seat == 0 || seat == 4) LayoutV11(scene, output, "recruit" + seat, d.Opening.Select(h => "招募_" + h).ToArray());
                    int hero = priority.First(d.Opening.Contains), funds = d.Funds;
                    string name = "招募_" + hero;
                    var stale = find(name).onClick;
                    click(name); stale.Invoke();
                    CheckV11(d.Roster.Count == seat + 1 && d.Roster[seat] == hero && d.Funds == funds - prices[seat], "招募交易 " + seat);
                    if (seat == 1)
                    {
                        CheckV11(!find("招募").interactable && !find("强化").interactable && d.Funds == 0, "军功不足");
                        CallPrv(stage, "TryShortcut", KeyCode.Q);
                        CallPrv(stage, "TryShortcut", KeyCode.E);
                        CheckV11(stage.Mode == 0 && d.Funds == 0, "无军功快捷键");
                        for (int i = 0; i < 60; i++) stage.Step(1f / 30);
                        CheckV11(s.SimulationSteps == (d.ShortTrack ? 45 : 60), "1×");
                        CheckBattleHotspot(scene, hotspot);
                        CheckV11(!stage.UpdateBattleFocus(new Point2(900,500), false) && !s.EndlessFocus.HasValue, "长按集火");
                        Shot(scene, output, "first");
                        for (int i = 0; i < 1800 && s.LastCheckpoint == null; i++) stage.Step(1f / 30);
                        CheckV11(s.LastCheckpoint != null, "清波断点");
                        resume(); resume();
                        Shot(scene, output, "resume");
                        click("同步");
                        int step = s.SimulationSteps;
                        for (int i = 0; i < 30; i++) stage.Step(1f / 30);
                        CheckV11(s.SimulationSteps - step == (d.ShortTrack ? 45 : 60), "2×");
                        click("同步");
                        int normal = s.SimulationSteps;
                        for (int i = 0; i < 40; i++) stage.Step(1f / 30);
                        CheckV11(s.SimulationSteps - normal == (d.ShortTrack ? 30 : 40), "切回常速");
                        click("同步");
                    }
                }
                CheckV11(!root.GetComponentsInChildren<Button>().Any(b => b.name == "招募"), "满席");
                click("暂停"); float paused = s.Time;
                click("减闪"); stage.Step(.1f);
                CheckV11(stage.Mode == 4 && stage.ReduceFlash && s.Time == paused, "暂停减闪");
                Shot(scene, output, "pause");
                click("继续守关"); click("战绩");
                CheckV11(stage.Mode == 5, "战绩");
                click("继续守关");
                bool seen35 = false;
                for (int i = 0; i < d.RankLimit * 5; i++)
                {
                    int quoted = d.StudyPrice;
                    // 沿用 StepUntilFunds 的步长，不改变原局研习时刻。
                    if (!seen35 && s.CurrentWave >= 30 && s.CurrentWave <= 35)
                    {
                        for (int j = 0; j < 1800 && d.Funds < quoted && s.CurrentWave < 35; j++) stage.Step(.05f);
                        if (s.CurrentWave == 35)
                        {
                            var target = find("将印_1").gameObject;
                            var pointer = HoldStart(scene, target);
                            for (int j = 0; j < 18 && d.Funds < quoted; j++) stage.Step(.05f);
                            if (!pointer.eligibleForClick)
                            {
                                Shot(scene, output, "wave35");
                                seen35 = true;
                            }
                            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
                        }
                    }
                    StepUntilFunds(stage, quoted + (i == 0 ? 20 : 0));
                    if (i == 0) CallPrv(stage, "TryShortcut", KeyCode.E);
                    else click("强化");
                    CheckV11(stage.Mode == 2, "研习面板");
                    if (i == 0)
                    {
                        int serial = d.OfferSerial, money = d.Funds;
                        var oldRoll = find("重抽  20").onClick;
                        click("重抽  20"); oldRoll.Invoke();
                        CheckV11(d.Funds == money - 20 && d.OfferSerial == serial + 1, "重抽重复扣款");
                        if (d.ShortTrack && d.Funds < d.StudyPrice + 20)
                            CheckV11(!find("重抽  20").interactable, "重抽后必须买得起武技");
                        LayoutV11(scene, output, "study", d.Offers.Select(k => "强化_" + k).ToArray());
                    }
                    int id = d.Offers.First(d.IsLegal), level = d.Level(id), funds = d.Funds;
                    var card = find("强化_" + id);
                    string preview = EndlessCardPreview.Describe(d, id);
                    var labels = card.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).ToArray();
                    string seal = EndlessCardPreview.Seal(d, id);
                    CheckV11(labels.Any(t => t.Contains(preview)) && labels.Contains(EndlessCardPreview.Benefit(d, id))
                        && seal.Length == 2 && labels.Contains(seal) && !labels.Any(t => t.Contains("\\n")), "预览与双字印 " + id);
                    CheckV11(card.GetComponent<RectTransform>().sizeDelta == new Vector2(488,600)
                        && card.GetComponentsInChildren<Button>().Length==1 && labels.Contains("研习  "+quoted+" 军功"),"原卡尺寸、热区与报价");
                    var stale = card.onClick;
                    click(card.name); stale.Invoke();
                    CheckV11(d.Funds == funds - quoted && d.Level(id) == level + 1, "研习 " + id);
                    if (d.Pending < 0) continue;
                    int h = d.Pending;
                    CheckV11(stage.Mode == 3 && d.HeroTotal(h) == d.WakeRank, "觉醒门槛");
                    var figure = ((Image[])GetPrv(stage, "officers"))[h];
                    var original = figure.sprite;
                    if (d.Awaken.All(x => x == 0)) LayoutV11(scene, output, "routes", "觉醒_1", "觉醒_2");
                    click("觉醒_1");
                    var look = figure.sprite;
                    stage.Step(.1f);
                    CheckV11(stage.Mode == 9 && d.Awaken[h] == 1 && look != original, "换装");
                    Shot(scene, output, "reveal-" + h);
                    click("返回战场"); click("将印_" + d.Roster.IndexOf(h)); click("切换外观");
                    CheckV11(figure.sprite == original && d.Awaken[h] == 1, "恢复原貌");
                    click("切换外观"); click("返回战场");
                    CheckV11(figure.sprite == look, "恢复觉醒");
                }
                CheckV11(!root.GetComponentsInChildren<Button>().Any(b => b.name == "强化" || b.name.Contains("调度")) && d.Awaken.Count(x => x > 0) == 5, "满阶");
                Debug.Log("V1.2 五席满阶 " + string.Join("/", d.Roster) + " time=" + s.Time);
                bool boss = false;
                int lastGate = s.CurrentWave / 6, gates = 0;
                for (int frame = 0; frame < 60000 && s.State == BattleState.Running; frame++)
                {
                    int prior = d.Funds;
                    stage.Step(.1f);
                    CheckV11(!s.DispatchOpen && s.DispatchPref == 0 && d.Funds >= prior, "满阶自动守城");
                    if (!boss && s.Enemies.Any(x => x.Definition.IsBoss && x.Health > 0))
                    {
                        Shot(scene, output, "boss"); boss = true;
                    }
                    var cp = s.LastCheckpoint;
                    if (cp == null || cp.Wave / 6 <= lastGate || s.State != BattleState.Running) continue;
                    lastGate = cp.Wave / 6; gates++;
                    CheckV11(!root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("调度")), "调度残留");
                    if (gates == 1)
                    {
                        resume(); resume();
                        click("同步");
                    }
                }
                // 自然局可能在下一次敌将出现前城破，另用固定五将验证两轮满阶守城。
                CheckV11(stage.Mode == 5 && s.State == BattleState.Defeat, "未出现城破结算 " + s.CurrentWave);
                LayoutV11(scene, output, "report", "重新选将", "返回帅帐", "战报_" + d.Roster[0]);
                click("战报_" + d.Roster[0]);
                Shot(scene, output, "defeat");
                stage.Step(.1f);
                click("返回帅帐"); click("无尽演武");
                string status;
                CheckV11(stage.InLobby && store.LoadRecords().Runs == 1 && store.LoadCheckpoint(out status).Ended, "重复结算");
                click("新开一局");
                CheckV11(stage.Mode == 1 && stage.Session.AutoEndless && stage.Session.Endless.Funds == 200, "再入");
                click("返回帅帐");
                LegacyV11(scene, db, store);
                CheckMaxRankHud(scene, db, output);
                TempoV12(scene,db);
                MotionV12(scene,db,output);
                SeatsV11(scene, db, output);
                RunV13Round2Checks(scene, db, output);
                Debug.Log("V1.2 UI通过 wave=" + s.CurrentWave + " time=" + s.Time + " kills=" + s.DefeatedCount + " " + output);
            }
            finally { if (stage != null) stage.Dispose(); }
        }
    }
}
