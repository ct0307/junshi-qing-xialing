using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

public static partial class UiEndlessChecks
{
    private static void Press(RectTransform root, string name)
    {
        var b = root.GetComponentsInChildren<Button>(true).LastOrDefault(x => x.name == name && x.gameObject.activeInHierarchy);
        if (!b || !b.interactable) throw new Exception("按钮不可用 " + name);
        b.onClick.Invoke();
    }
    private static void PressHub(UiRefinementChecks.Scene scene, string name, bool click = true)
    {
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        Button target = scene.Root.GetComponentsInChildren<Button>(true)
            .LastOrDefault(b => b.name == name && b.gameObject.activeInHierarchy && b.interactable);
        if (target == null) throw new Exception("缺少普通入口按钮 " + name);
        var rect = (RectTransform)target.transform;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center));
        var data = new PointerEventData(EventSystem.current) { position = screen };
        var hit = new List<RaycastResult>();
        scene.Raycaster.Raycast(data, hit);
        if (hit.Count == 0 || hit[0].gameObject.GetComponentInParent<Button>() != target)
            throw new Exception("普通帅帐入口射线被挡 " + name + "，命中 " + (hit.Count == 0 ? "无" : hit[0].gameObject.name));
        if (click) ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler);
    }
    // 取名将录按钮上缘，它在战场集火区内，未被底栏研习按钮覆盖。
    private static Vector2 RosterHotspot(UiRefinementChecks.Scene scene)
    {
        Canvas.ForceUpdateCanvases();
        var button = scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == "主菜单名将录");
        var rect = (RectTransform)button.transform;
        var point = new Vector2(rect.rect.center.x, rect.rect.yMax - 12);
        return RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(point));
    }
    private static void CheckBattleHotspot(UiRefinementChecks.Scene scene, Vector2 point)
    {
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        var data = new PointerEventData(EventSystem.current) { position = point };
        var hits = new List<RaycastResult>();
        scene.Raycaster.Raycast(data, hits);
        if (hits.Count > 0)
        {
            var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            if (target != null) ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        }
        if (scene.Flow.PageKind == "MetaRoster")
            throw new Exception("战场点击穿透至名将录 " + point);
        if (scene.Root.GetComponentsInChildren<Button>().Any(b => b.name == "主菜单名将录" || b.name == "大厅出征"))
            throw new Exception("无尽战斗中帅帐按钮仍能接收输入");
        Debug.Log("无尽战场隔离通过，名将录原热区 " + point);
    }
    private static void StepUntilFunds(EndlessStage stage, int funds, int guard = 30000)
    {
        int n = 0;
        while (stage.Session.Endless.Funds < funds && n++ < guard && stage.Session.State == BattleState.Running) stage.Step(.05f);
        if (stage.Session.Endless.Funds < funds) throw new Exception("军功积累失败 " + funds);
    }
    private static void StorageChecks()
    {
        var kv = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => { });
        var cp = new EndlessCheckpoint { Version = 1, Seed = 7, PoolSize = 15, Wave = 3, Time = 42.5f, Castle = 30, Funds = 180, Kills = 50, Roster = new[] { 0, 3 }, Offers = new[] { 3, 12, 25 }, Commands = new[] { new EndlessCommand { Time = 0, Type = 1, Arg = 0 } } };
        store.SaveCheckpoint(cp);
        string status; var a = store.LoadCheckpoint(out status);
        if (a == null || status != "ok" || a.Wave != 3 || a.Funds != 180 || !a.Offers.SequenceEqual(cp.Offers)) throw new Exception("存档写入读取失败");
        var cp2 = new EndlessCheckpoint { Version = 1, Seed = 8, PoolSize = 15, Wave = 5, Time = 70f, Castle = 26, Funds = 90, Kills = 70, Roster = new[] { 1 }, Offers = new[] { 9 }, Commands = new EndlessCommand[0] };
        store.SaveCheckpoint(cp2);
        var b = store.LoadCheckpoint(out status);
        if (b == null || b.Wave != 5 || b.Seed != 8 || status != "ok") throw new Exception("双槽轮写失败");
        // 破坏最新槽，回退上一有效槽且保留损坏原文
        string active = kv[EndlessStorage.Prefix + "active"];
        string activeKey = EndlessStorage.Prefix + "slot" + active;
        string raw = kv[activeKey];
        kv[activeKey] = raw.Substring(0, raw.Length / 2) + "\"Checksum\":0}]}";
        var c = store.LoadCheckpoint(out status);
        if (c == null || c.Wave != 3 || status != "fallback") throw new Exception("损坏回退失败 " + status + " wave=" + (c == null ? -1 : c.Wave));
        if (kv[EndlessStorage.Prefix + "corrupt" + active] != kv[activeKey]) throw new Exception("损坏原文未保留");
        // 两槽都损坏：返回空但保留原始数据
        foreach (string key in new List<string>(kv.Keys)) if (key.Contains("slot")) kv[key] = "corrupted{" + key;
        var d = store.LoadCheckpoint(out status);
        if (d != null || status != "corrupt") throw new Exception("双槽损坏状态错误");
        if (!kv[EndlessStorage.Prefix + "slot0"].StartsWith("corrupted{") || !kv[EndlessStorage.Prefix + "slot1"].StartsWith("corrupted{")) throw new Exception("原始损坏数据被清除");
        // 历史最佳与结束标记分别存储，城破仅结算一次
        var rec = new EndlessRecords();
        if (!rec.Apply(5, 12, 300f, 400) || rec.Apply(5, 99, 999f, 9999) || rec.BestWave != 12 || rec.BestTime != 300f || rec.BestKills != 400) throw new Exception("战绩去重失败");
        rec.Apply(6, 20, 250f, 900);
        if (rec.BestWave != 20 || rec.BestTime != 300f || rec.BestKills != 900 || rec.Runs != 2) throw new Exception("三项最佳分别记录失败");
        store.SaveRecords(rec);
        var loaded = store.LoadRecords();
        if (loaded.BestWave != 20 || loaded.BestTime != 300f || loaded.BestKills != 900) throw new Exception("战绩存储失败");
        store.MarkFinished(cp2);
        var fin = store.LoadCheckpoint(out status);
        if (fin == null || !fin.Ended) throw new Exception("结束标记失败");
        Debug.Log("EndlessStorage 校验通过");
    }
    private static void Shot(UiRefinementChecks.Scene scene, string dir, string name, int w = 1920, int h = 1080)
    {
        UiMobileChecks.Capture(scene, w, h, Path.Combine(dir, name + ".png"));
    }
    private static void CellMappingChecks()
    {
        var method = typeof(EndlessStage).GetMethod("HeroCellIndex", BindingFlags.Static | BindingFlags.NonPublic);
        if (method == null) throw new Exception("缺少招式格位映射");
        int[] old = { 0, 1, 3, 2, 3, 4, 5, 4, 3 };
        for (int h = 0; h < 3; h++)
            for (int stage = 0; stage < 3; stage++)
            {
                int got = (int)method.Invoke(null, new object[] { h, stage });
                if (got != old[h * 3 + stage]) throw new Exception("旧图集格位错误 h=" + h + " stage=" + stage + " got=" + got);
            }
        for (int h = 3; h < 15; h++)
        {
            int side = (h - 3) % 2;
            for (int stage = 0; stage < 3; stage++)
            {
                int got = (int)method.Invoke(null, new object[] { h, stage });
                int expected = side + 2 * stage;
                if (got != expected) throw new Exception("新将招式格位错误 h=" + h + " stage=" + stage + " got=" + got);
            }
        }
        if ((int)method.Invoke(null, new object[] { 14, 0 }) != 1 ||
            (int)method.Invoke(null, new object[] { 14, 1 }) == 1 ||
            (int)method.Invoke(null, new object[] { 14, 2 }) == 1)
            throw new Exception("孙尚香只有基础第 1 格需要翻转");
        Debug.Log("Endless E2 格位映射通过：原三将 0/1/3、2/3/4、5/4/3，新将左 0/2/4 右 1/3/5，孙尚香仅第 1 格翻转");
    }
    private static void CheckReleaseRecovery(GameDatabase db)
    {
        foreach (string label in new[] { "调整阵容", "返回关卡", "重新推演" })
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var flow = scene.Flow;
            flow.BeginRecommended(db.FindLevel("huangjin"));
            var session = flow.CurrentSession;
            session.Start();
            for (int i = 0; i < 258; i++) flow.Tick(.017f);
            flow.HandleBack();
            var frozen = session.ElapsedSeconds;
            Action<string> click = text => scene.Root.GetComponentsInChildren<Button>().Last(b =>
                b.interactable && b.GetComponentsInChildren<Text>().Any(t => t.text == text)).onClick.Invoke();
            click(label);
            flow.Tick(.5f);
            CheckV11(session == flow.CurrentSession && session.ElapsedSeconds == frozen, label + "确认前丢失进度");
            click("取消");
            CheckV11(flow.IsPauseModalOpen && flow.CurrentSession == session, label + "取消失败");
            click(label);
            flow.HandleBack();
            CheckV11(flow.IsPauseModalOpen && flow.CurrentSession == session, label + "返回键失败");
            click(label);
            click("确认" + label);
            CheckV11(flow.CurrentSession != session && flow.PageKind ==
                (label == "调整阵容" ? "Roster" : label == "返回关卡" ? "Levels" : "Battle"), label + "确认失败");
        }
        var mem = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => mem.ContainsKey(k) ? mem[k] : f, (k, v) => mem[k] = v, () => {});
        string status;
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, 6))
        {
            PressHub(scene, "新开一局");
            PressHub(scene, "招募_" + stage.Session.Endless.Opening[0]);
            for (int i = 0; i < 5000 && stage.Session.CheckpointSerial < 2; i++) stage.Step(1f / 30);
            CheckV11(stage.Session.CheckpointSerial >= 2, "未生成断点");
        }
        var cp = store.LoadCheckpoint(out status);
        CheckV11(cp.DraftRules == 6 && cp.CombatRevision == 3, "规则6旧局未标记战斗版本");
        cp.CombatRevision = 99;
        store.SaveCheckpoint(cp);
        string futureKey = EndlessStorage.Prefix + "slot" + mem[EndlessStorage.Prefix + "active"];
        string futureRaw = mem[futureKey];
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "继续守关");
            CheckV11(stage.InLobby && mem[futureKey] == futureRaw &&
                scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("版本不受支持")), "未知版本不得退回旧槽");
        }
        cp.CombatRevision = 0;
        store.SaveCheckpoint(cp);
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "继续守关");
            CheckV11(!stage.InLobby && store.LoadCheckpoint(out status).CombatRevision == 0, "旧局读取阶段改档");
            for (int i = 0; i < 5000 && stage.Session.CheckpointSerial == cp.Serial; i++) stage.Step(1f / 30);
            var next = store.LoadCheckpoint(out status);
            CheckV11(next.Wave == cp.Wave + 1 && next.CombatRevision == stage.Session.Endless.CombatRevision, "清波后未写战斗版本");
        }
        cp.CombatRevision = 3;
        store.SaveCheckpoint(cp);
        int funds = cp.Funds;
        cp.Funds++;
        store.SaveCheckpoint(cp);
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "继续守关");
            CheckV11(!stage.InLobby && stage.Session.Endless.Funds == funds &&
                scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("上一份安全断点")), "同局回放回退失败");
        }
        // A3 容灾保护下首次写盘先覆盖坏槽并保留完好备份槽，连写两次才使双槽均不可回放。
        store.SaveCheckpoint(cp);
        store.SaveCheckpoint(cp);
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "继续守关");
            CheckV11(stage.InLobby && scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("续守失败")), "双槽回放失败缺提示");
        }
        cp.Funds = funds;
        store.SaveCheckpoint(cp);
        var records = new EndlessRecords();
        CheckV11(records.Apply(EndlessStorage.RunId(cp.Seed), cp.Wave, cp.Time, cp.Kills), "首次结算未计入");
        store.SaveRecords(records);
        var loadedRecords = store.LoadRecords();
        CheckV11(!loadedRecords.Apply(EndlessStorage.RunId(cp.Seed), cp.Wave + 1, cp.Time + 1, cp.Kills + 1) &&
            loadedRecords.Runs == 1 && loadedRecords.BestWave == cp.Wave, "重启后重复结算");
        CheckV11(store.LoadCheckpoint(out status).Ended, "结算写入中断后复活");
        store.MarkFinished(cp);
        mem[EndlessStorage.Prefix + "slot" + mem[EndlessStorage.Prefix + "active"]] = "broken";
        store.SaveRecords(new EndlessRecords());
        CheckV11(store.LoadCheckpoint(out status).Ended, "终局备份未生效");
        Debug.Log("RC2 通过：战役三项确认、取消和返回，同局回退、双槽失败提示、结算中断、终局备份");
    }

    private static void CheckV13Flow(GameDatabase db)
    {
        var mem = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => mem.ContainsKey(k) ? mem[k] : f, (k, v) => mem[k] = v, () => { });
        string outDir = Environment.GetEnvironmentVariable("YANYI_V11_OUTPUT");
        if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Application.dataPath, "../Logs/v13-ui");
        else outDir = Path.Combine(Path.GetDirectoryName(outDir) ?? outDir, "v13-ui");
        Directory.CreateDirectory(outDir);

        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "新开一局");
            CheckV11(stage.Session.Endless.RulesVersion == 7 && stage.Session.Endless.CombatRevision == EndlessDraft.V13CombatRevision,
                "V1.3 新局默认未进入规则 7 Rev 2");
            int h0 = stage.Session.Endless.Opening[0];
            CheckV11(scene.Root.GetComponentsInChildren<Button>(true).Any(b => b.name == "看阵位_" + h0),
                "招募卡缺少独立看阵位按钮");
            PressHub(scene, "看阵位_" + h0);
            CheckV11(stage.Mode == 10, "点击看阵位未进入预览模式");
            PressHub(scene, "取消预览");
            CheckV11(stage.Mode == 1 && stage.Session.Endless.Opening.Contains(h0) && !stage.Session.Endless.SeatSwapUsed,
                "取消预览应保留候选与换位机会");

            PressHub(scene, "招募_" + h0);
            for (int i = 0; i < 6000 && stage.Session.Endless.Funds < stage.Session.Endless.Price; i++) stage.Step(1f / 30);
            PressHub(scene, "招募");
            int h1 = stage.Session.Endless.Opening[0];
            PressHub(scene, "看阵位_" + h1);
            CheckV11(stage.Mode == 10, "第2席进入阵位预览");
            PressHub(scene, "试换_0");
            CheckV11(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("移至") && t.text.Contains("消耗")),
                "试换预览未显示两将去向与实价");
            // 截取 1920x1080 / 1920x1200 / 2400x1080 三尺寸阵位预览截图
            Shot(scene, outDir, "v13-preview-swap-1920x1080", 1920, 1080);
            Shot(scene, outDir, "v13-preview-swap-1920x1200", 1920, 1200);
            Shot(scene, outDir, "v13-preview-swap-2400x1080", 2400, 1080);
            PressHub(scene, "确认入阵");
            CheckV11(stage.Mode == 0 && stage.Session.Endless.SeatSwapUsed, "换位入阵未提交");
            CheckV11(stage.Session.Endless.Roster[0] == h0 && stage.Session.Endless.Roster[1] == h1, "换位后应保留招募顺序");
            CheckV11(stage.Session.Endless.PhysicalSeatOf(h1) == 0 && stage.Session.Endless.PhysicalSeatOf(h0) == 1, "物理席位未互换");

            int serialBefore = stage.Session.CheckpointSerial;
            for (int i = 0; i < 6000 && stage.Session.CheckpointSerial <= serialBefore; i++) stage.Step(1f / 30);
            Shot(scene, outDir, "v13-battle-1920x1080", 1920, 1080);
        }
        string status;
        var cp7 = store.LoadCheckpoint(out status);
        CheckV11(cp7 != null && cp7.DraftRules == 7 && cp7.CombatRevision == EndlessDraft.V13CombatRevision && cp7.SeatSwapUsed, "R7 断点保存失败");
        using (var scene = new UiRefinementChecks.Scene(db))
        using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, null, false, 680, EndlessDraft.V13RulesVersion))
        {
            PressHub(scene, "继续守关");
            CheckV11(!stage.InLobby && stage.Session.V13Rules && stage.Session.Endless.SeatSwapUsed, "R7 UI 冷启续守失败");
        }
        Debug.Log("V1.3 通过：规则 7 默认入口、看阵位/取消/试换/三尺寸截图、换位原子成交与冷启续守");
    }

    public static void Run()
    {
        bool hint = BattleView.SuppressStratagemHintPersistence, intro = BattleView.SuppressOnboardingPersistence;
        try
        {
            BattleView.SuppressStratagemHintPersistence = BattleView.SuppressOnboardingPersistence = true;
            CheckReleaseRecovery(JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text));
            CheckV13Flow(JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text));
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = hint;
            BattleView.SuppressOnboardingPersistence = intro;
        }
        RunV11();
        CellMappingChecks();
        StorageChecks();
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        string output = Path.GetFullPath("../docs/ui/runtime-endless-v1-closeout/" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        string v11 = Environment.GetEnvironmentVariable("YANYI_V11_OUTPUT");
        if (!string.IsNullOrEmpty(v11)) output = Path.Combine(v11, "rules4");
        if (Directory.Exists(output)) throw new IOException("拒绝覆盖现场截图 " + output);
        Directory.CreateDirectory(output);
        var kv = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => { });
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var r = scene.Root;
            bool exited = false;
            EndlessStage stage = null;
            try
            {
                // 和正式启动一致，通过普通封面、帅帐按钮进入。存储替换为内存，不碰真实进度。
                int seed = 1;
                while (!new EndlessDraft(seed, 15, 4).Opening.Contains(0)) seed++;
                scene.Flow.OnOpenEndless = () =>
                {
                    stage = new EndlessStage(new UiFactory(), r, db, store,
                        () => { exited = true; stage.Dispose(); scene.Flow.ShowMainMenu(); }, false, seed, 4);
                };
                scene.Flow.ShowTitle();
                PressHub(scene, "启动进入大厅");
                var hotspot = RosterHotspot(scene);
                if (!r.GetComponentsInChildren<Button>().Any(b => b.name == "黄巾旧档"))
                    throw new Exception("旧 B3 入口丢失");
                PressHub(scene, "无尽演武");
                if (stage == null) throw new Exception("帅帐没有触发无尽演武");
                if (!stage.InLobby || !r.GetComponentsInChildren<Button>(true).Any(b => b.name == "新开一局")) throw new Exception("大厅未显示开局入口");
                Shot(scene, output, "lobby");
                Press(r, "新开一局");
                // 开局三选一
                Shot(scene, output, "opening");
                int lead = 0;
                Press(r, "招募_" + lead);
                if (stage.Session.State != BattleState.Running || stage.Session.Endless.Roster.Count != 1) throw new Exception("主将开局失败");
                for (int i = 0; i < 90; i++) stage.Step(1f / 30);
                CheckBattleHotspot(scene, hotspot);
                Shot(scene, output, "battle");
                // 招募：先看名单再随机确认
                StepUntilFunds(stage, stage.Session.Endless.Price);
                Press(r, "招募");
                Shot(scene, output, "recruit");
                int price = stage.Session.Endless.Price, beforeHire = stage.Session.Endless.Funds;
                Press(r, "随机招募  " + price);
                if (stage.Session.Heroes.Count != 2 || stage.Session.Endless.Funds != beforeHire - price) throw new Exception("随机招募失败");
                if (kv.Count == 0) throw new Exception("招募后未产出断点/数据");
                // 强化：三选一与觉醒
                bool sawAwaken = false, sawUpgrade = false;
                for (int guard = 0; guard < 60 && stage.Session.Endless.Awaken[lead] == 0; guard++)
                {
                    StepUntilFunds(stage, 100);
                    if (stage.Session.Endless.Pending >= 0) { SawAwaken(scene, output, stage, r, ref sawAwaken); break; }
                    Press(r, "强化");
                    var d = stage.Session.Endless;
                    int pick = -1;
                    foreach (int id in d.Offers) if (d.IsLegal(id)) { pick = id; break; }
                    if (pick < 0) throw new Exception("强化候选无合法牌");
                    if (!sawUpgrade) { Shot(scene, output, "upgrade"); sawUpgrade = true; }
                    Press(r, "强化_" + pick);
                    if (stage.Session.Endless.Pending >= 0) SawAwaken(scene, output, stage, r, ref sawAwaken);
                }
                if (!sawAwaken || stage.Session.Endless.Awaken[lead] == 0) throw new Exception("六阶觉醒未触发");
                // 自然收入从第二席招至五席，严格核对每笔扣款。
                for (int seat = 2; seat < 5; seat++)
                {
                    int cost = stage.Session.Endless.Price;
                    StepUntilFunds(stage, cost);
                    int funds = stage.Session.Endless.Funds;
                    Press(r, "招募");
                    Press(r, "随机招募  " + cost);
                    if (stage.Session.Heroes.Count != seat + 1 || stage.Session.Endless.Funds != funds - cost)
                        throw new Exception("五席招募或费用不符 seat=" + seat);
                }
                if (r.GetComponentsInChildren<Button>(true).Any(b => b.name == "招募" && b.gameObject.activeInHierarchy))
                    throw new Exception("满编未隐藏招募");
                Shot(scene, output, "five-1920");
                Shot(scene, output, "five-2400", 2400, 1080);
                Press(r, "将印_4");
                if (stage.SelectedSeat != 4 || !stage.UpdateBattleFocus(new Point2(1000, 540), false) || stage.Session.EndlessFocusSeat != 4)
                    throw new Exception("第五席手动集火没有绑定到本人");
                stage.Step(1f / 30);
                Shot(scene, output, "five-focus");
                if (!stage.UpdateBattleFocus(null, true) || stage.SelectedSeat != -1 || stage.Session.EndlessFocus.HasValue)
                    throw new Exception("松开后未恢复自动");
                if (!stage.UpdateBattleFocus(new Point2(900, 500), false) || stage.Session.EndlessFocusSeat != -1)
                    throw new Exception("全队集火未启用");
                stage.Step(1f / 30);
                stage.Suspend();
                if (stage.Session.EndlessFocus.HasValue) throw new Exception("切后台未取消集火");
                Press(r, "继续守关");
                // 走到交易、觉醒、集火之后的下一次清波安全断点。
                int guard2 = 0, serial = stage.Session.CheckpointSerial;
                while (stage.Session.CheckpointSerial == serial && guard2++ < 12000 && stage.Session.State == BattleState.Running)
                    stage.Step(1f / 30);
                if (stage.Session.CheckpointSerial <= serial) throw new Exception("未产生包含交易和集火的安全断点");
                string status; var cp = store.LoadCheckpoint(out status);
                if (cp == null || cp.Serial != stage.Session.CheckpointSerial || cp.Wave != stage.Session.CurrentWave || cp.Funds != stage.Session.Endless.Funds) throw new Exception("安全断点未写入存储");
                Shot(scene, output, "checkpoint");
                // 暂停、减闪、继续
                Press(r, "暂停");
                if (stage.Mode != 4) throw new Exception("暂停面板未打开");
                Shot(scene, output, "pause");
                Press(r, "减闪");
                if (!stage.ReduceFlash) throw new Exception("减闪未切换");
                Press(r, "减闪");
                Press(r, "继续守关");
                if (stage.Mode != 0 || stage.Session.State != BattleState.Running) throw new Exception("继续守关失败");
                // 战绩
                Press(r, "战绩");
                if (stage.Mode != 5) throw new Exception("战绩面板未打开");
                Shot(scene, output, "report");
                Press(r, "继续守关");
                // 清波后冷启：回到安全断点并继续两波对账
                EndlessCheckpoint saved = cp;
                BattleSession direct = stage.Session;
                PressHub(scene, "返回帅帐");
                PressHub(scene, "确认返回");
                direct.SetPaused(false);
                if (!exited || scene.Flow.PageKind != "Main") throw new Exception("守关中返回帅帐失败");
                PressHub(scene, "主菜单名将录");
                if (scene.Flow.PageKind != "MetaRoster") throw new Exception("主动打开名将录失败");
                PressHub(scene, "名将录返回");
                exited = false;
                seed = 17;
                PressHub(scene, "无尽演武");
                if (!stage.InLobby) throw new Exception("冷启未回到无尽大厅");
                Shot(scene, output, "lobby-resume");
                PressHub(scene, "继续守关");
                CheckBattleHotspot(scene, hotspot);
                if (stage.Mode != 0 || stage.Session.CurrentWave != saved.Wave || stage.Session.Endless.Funds != saved.Funds || stage.Session.CastleHealth != saved.Castle)
                    throw new Exception("续守状态与断点不一致");
                Shot(scene, output, "resumed");
                // 与未释放的原会话比较。渲染停顿只影响现实帧，按同一模拟步对账。
                if (direct.Endless.Funds != stage.Session.Endless.Funds || !direct.Endless.Offers.SequenceEqual(stage.Session.Endless.Offers)
                    || direct.CurrentWave != stage.Session.CurrentWave || !direct.EndlessDamage.SequenceEqual(stage.Session.EndlessDamage))
                    throw new Exception("断点候选、军功或逐将伤害不一致");
                int waveBefore = stage.Session.CurrentWave;
                for (int i = 0; i < 18000 && stage.Session.CurrentWave < waveBefore + 2 && stage.Session.State == BattleState.Running; i++)
                {
                    stage.Step(1f / 30);
                    for (int j = 0; direct.Time + .0002f < stage.Session.Time && j < 5; j++) direct.Tick(1f / 30);
                    direct.DrainEvents();
                }
                if (stage.Session.CurrentWave < waveBefore + 2 || stage.Session.CurrentWave != direct.CurrentWave
                    || Math.Abs(stage.Session.Time - direct.Time) > .001f
                    || stage.Session.CastleHealth != direct.CastleHealth || stage.Session.DefeatedCount != direct.DefeatedCount
                    || stage.Session.Endless.Funds != direct.Endless.Funds || !direct.EndlessDamage.SequenceEqual(stage.Session.EndlessDamage))
                    throw new Exception("续守与连续运行两波对账不一致：wave=" + stage.Session.CurrentWave + "/" + direct.CurrentWave
                        + " time=" + stage.Session.Time + "/" + direct.Time + " funds=" + stage.Session.Endless.Funds + "/" + direct.Endless.Funds);
                // 2400 宽与 20:9 画面
                Shot(scene, output, "resumed-2400", 2400, 1080);
                // 城破结算与重开
                stage.Step(.05f);
                int killsBefore = stage.Session.DefeatedCount;
                while (stage.Session.State != BattleState.Defeat && guard2++ < 60000) stage.Step(.1f);
                if (stage.Session.State != BattleState.Defeat) { if (stage.Mode != 5) throw new Exception("未进入城破结算"); }
                if (stage.Mode != 5) { for (int i = 0; i < 5; i++) stage.Step(.05f); }
                if (stage.Mode != 5 || stage.Session.State != BattleState.Defeat) throw new Exception("城破后未弹出结算");
                Shot(scene, output, "defeat");
                var rec = store.LoadRecords();
                if (rec.BestWave <= 0 || rec.BestTime <= 0 || rec.BestKills <= 0) throw new Exception("城破战绩未保存");
                int runs = rec.Runs, combo = stage.PeakCombo;
                for (int i = 0; i < 12; i++) stage.Step(1f / 30);
                if (store.LoadRecords().Runs != runs) throw new Exception("城破重复结算");
                Press(r, "重新选将");
                if (stage.Mode != 1 || stage.Session.Endless.Funds != 200 || stage.Session.Heroes.Count != 0)
                    throw new Exception("重开未回到全新三选一");
                Shot(scene, output, "restart");
                Press(r, "返回帅帐");
                if (!exited || scene.Flow.PageKind != "Main") throw new Exception("返回帅帐回调未触发");
                Debug.Log("Endless RC1 UI验收通过 " + output + " peakCombo=" + combo);
            }
            finally
            {
                if (stage != null) stage.Dispose();
            }
            CloseoutRuntimeChecks(scene, r, db, output);
        }
    }
    private static void SawAwaken(UiRefinementChecks.Scene scene, string output, EndlessStage stage, RectTransform r, ref bool saw)
    {
        if (stage.Mode != 3) throw new Exception("未自动进入觉醒面板");
        if (!saw) { Shot(scene, output, "awaken"); saw = true; }
        Press(r, "觉醒_1");
        if (stage.Mode != 0 || stage.Session.Endless.Pending >= 0) throw new Exception("觉醒未生效");
    }

    private static object GetPrv(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }
    private static void SetPrv(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
    private static void CallPrv(object target, string name, params object[] args)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }
    private sealed class CheckRun
    {
        public float Time; public int Steps, Ticks, Frames, State, Castle, Wave, Funds, Kills, Peak;
        public double[] Damage; public int[] HeroKills, Levels, Awaken, Offers;
    }
    private static bool SameRun(CheckRun a, CheckRun b)
    {
        return Math.Abs(a.Time - b.Time) < .01f && a.Steps == b.Steps && a.State == b.State && a.Castle == b.Castle &&
            a.Wave == b.Wave && a.Funds == b.Funds && a.Kills == b.Kills &&
            a.Damage.SequenceEqual(b.Damage) && a.HeroKills.SequenceEqual(b.HeroKills) &&
            a.Levels.SequenceEqual(b.Levels) && a.Awaken.SequenceEqual(b.Awaken) && a.Offers.SequenceEqual(b.Offers);
    }
    private static CheckRun CaptureRun(CheckRun r, EndlessStage stage)
    {
        var s = stage.Session;
        r.Time = s.Time; r.Steps = s.SimulationSteps; r.Ticks = stage.TickCalls; r.Frames = stage.InputFrames;
        r.State = (int)s.State; r.Castle = s.CastleHealth; r.Wave = s.CurrentWave; r.Funds = s.Endless.Funds; r.Kills = s.DefeatedCount;
        r.Peak = stage.PeakCombo;
        r.Damage = (double[])s.EndlessDamage.Clone(); r.HeroKills = (int[])s.EndlessKills.Clone();
        r.Levels = (int[])s.Endless.Levels.Clone(); r.Awaken = (int[])s.Endless.Awaken.Clone(); r.Offers = s.Endless.Offers.ToArray();
        return r;
    }
    private static EndlessStage CreateCheckStage(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, int[] heroes, bool feedback, bool reduce, int speed, int rules = 4)
    {
        int seed = 1;
        while (seed <= 10000)
        {
            var opening = new EndlessDraft(seed, 15, rules).Opening;
            if (opening.Contains(heroes[0]) && (rules != 5 || (opening.Contains(1) && opening.Contains(7)))) break;
            seed++;
        }
        if (seed > 10000) throw new Exception("未找到固定阵容种子");
        var kv = new Dictionary<string, string>();
        var store = new EndlessStorage((k, f) => f, (k, v) => kv[k] = v, () => { });
        var stage = new EndlessStage(new UiFactory(), root, db, store, null, false, seed, rules);
        Press(root, "新开一局");
        Press(root, "招募_" + heroes[0]);
        var s = stage.Session;
        s.Endless.Roster.Clear();
        foreach (int h in heroes) s.Endless.Roster.Add(h);
        var posts = (Point2[])typeof(BattleSession).GetField("endlessPosts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        s.Heroes.Clear();
        for (int i = 0; i < heroes.Length; i++)
        {
            s.Endless.Awaken[heroes[i]] = rules == 5 && heroes[i] != 10 ? 1 : 2;
            for (int k = 0; k < 9; k++) s.Endless.Levels[heroes[i] * 9 + k] = k < 3 ? 3 : 1;
            s.Heroes.Add(new HeroUnit { Definition = db.FindHero(EndlessRoster.Get(heroes[i]).Id), Position = posts[i], SlotId = i + 1 });
        }
        for (int i = 1; i < heroes.Length; i++) CallPrv(stage, "SpawnHero", heroes[i]);
        if (rules == 5)
            ((Image[])GetPrv(stage, "officers"))[heroes[0]].sprite = new UiFactory().LoadSprite("Game/Endless/AwakenV11/" +
                EndlessRoster.Get(heroes[0]).Id + (s.Endless.Awaken[heroes[0]] == 1 ? "_a" : "_b"));
        stage.FeedbackEnabled = feedback; stage.ReduceFlash = reduce;
        if (speed != 1) Press(root, "同步");
        return stage;
    }
    private static CheckRun RunFixed(RectTransform root, GameDatabase db, int seed, int[] heroes, int frames, float dt, int speed,
        bool feedback, bool reduce, bool silent, Func<int, float> dtAt, out int maxStepsPerFrame)
    {
        bool oldSound = GameAudio.SoundEnabled; float oldVolume = GameAudio.SoundVolume;
        if (silent) { GameAudio.SoundEnabled = false; GameAudio.SoundVolume = 0; }
        var stage = CreateCheckStage(null, root, db, heroes, feedback, reduce, speed);
        maxStepsPerFrame = 0;
        try
        {
            for (int i = 0; i < frames; i++)
            {
                int before = stage.Session.SimulationSteps;
                stage.Step(dtAt != null ? dtAt(i) : dt);
                int delta = stage.Session.SimulationSteps - before;
                if (delta > maxStepsPerFrame) maxStepsPerFrame = delta;
            }
            if (stage.Session.State != BattleState.Running) throw new Exception("规则时钟夹具中途结束 state=" + stage.Session.State + " t=" + stage.Session.Time);
            if (stage.InputFrames != frames || stage.TickCalls != frames)
                throw new Exception("输入帧与 Tick 调用不一致 frames=" + stage.InputFrames + "/" + stage.TickCalls + " expect=" + frames);
            return CaptureRun(new CheckRun(), stage);
        }
        finally
        {
            stage.Dispose();
            if (silent) { GameAudio.SoundEnabled = oldSound; GameAudio.SoundVolume = oldVolume; }
        }
    }
    private static Point2 TryScreen(EndlessStage stage, Vector2 screen)
    {
        var method = typeof(EndlessStage).GetMethod("TryScreenFocus", BindingFlags.Instance | BindingFlags.NonPublic);
        object[] args = { screen, null };
        if (!(bool)method.Invoke(stage, args)) throw new Exception("屏幕点无法换算到战场 " + screen);
        return (Point2)args[1];
    }
    private static Vector2 LogicalToScreen(UiRefinementChecks.Scene scene, RectTransform board, Point2 logical)
    {
        Canvas canvas = board.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.WorldToScreenPoint(camera, board.TransformPoint(new Vector3(logical.X, -logical.Y, 0f)));
    }
    private static float ConversionError(EndlessStage stage, UiRefinementChecks.Scene scene, Point2 logical)
    {
        var board = (RectTransform)GetPrv(stage, "board");
        Point2 got = TryScreen(stage, LogicalToScreen(scene, board, logical));
        return Point2.Distance(got, logical);
    }
    private static float ConversionErrorAt(EndlessStage stage, UiRefinementChecks.Scene scene, Point2 logical, int width, int height)
    {
        var board = (RectTransform)GetPrv(stage, "board");
        Camera cam = scene.Camera;
        var previousTexture = cam.targetTexture; float previousAspect = cam.aspect, previousSize = cam.orthographicSize;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        try
        {
            cam.targetTexture = target; cam.aspect = (float)width / height; cam.orthographicSize = 540f;
            Canvas.ForceUpdateCanvases();
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, board.TransformPoint(new Vector3(logical.X, -logical.Y, 0f)));
            Point2 got = TryScreen(stage, screen);
            return Point2.Distance(got, logical);
        }
        finally
        {
            cam.targetTexture = previousTexture; cam.aspect = previousAspect; cam.orthographicSize = previousSize;
            RenderTexture.ReleaseTemporary(target); Canvas.ForceUpdateCanvases();
        }
    }
    private static void ClickByRay(UiRefinementChecks.Scene scene, RectTransform root, string name)
    {
        Canvas.ForceUpdateCanvases(); scene.Camera.Render();
        Button target = root.GetComponentsInChildren<Button>(true).LastOrDefault(b => b.name == name && b.gameObject.activeInHierarchy && b.interactable);
        if (target == null) throw new Exception("射线按钮不可用 " + name);
        var rect = (RectTransform)target.transform;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center));
        var data = new PointerEventData(EventSystem.current) { position = screen };
        var hit = new List<RaycastResult>();
        scene.Raycaster.Raycast(data, hit);
        if (hit.Count == 0 || hit[0].gameObject.GetComponentInParent<Button>() != target)
            throw new Exception("按钮射线被挡 " + name + "，命中 " + (hit.Count == 0 ? "无" : hit[0].gameObject.name));
        ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler);
    }
    private static int ShatterActionCount(EndlessStage stage)
    {
        var list = GetPrv(stage.Session, "endlessActions") as System.Collections.IList;
        int count = 0;
        if (list == null) return 0;
        foreach (object a in list)
            if ((string)a.GetType().GetField("Kind").GetValue(a) == "shatter") count++;
        return count;
    }
    private static void CheckStageSettled(EndlessStage stage, string label)
    {
        var view = (RectTransform)GetPrv(stage, "view");
        if (view != null && view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception(label + " 视觉层位移未复位 " + view.anchoredPosition);
        if ((float)GetPrv(stage, "shake") != 0f) throw new Exception(label + " 震动残差未清零");
    }
    private static void CloseoutRuntimeChecks(UiRefinementChecks.Scene scene, RectTransform root, GameDatabase db, string output)
    {
        int[] heroes = { 0, 1, 2, 3, 10 };
        // C1：同速固定帧序列 1×/2× 对照反馈关闭、开启、减闪、静音；Tick 调用一帧一次。
        for (int speed = 1; speed <= 2; speed++)
        {
            int frames = 1800; float dt = 1f / 30f; int maxSteps;
            CheckRun baseline = RunFixed(root, db, 1, heroes, frames, dt, speed, false, false, false, null, out maxSteps);
            CheckRun on = RunFixed(root, db, 1, heroes, frames, dt, speed, true, false, false, null, out maxSteps);
            CheckRun reduce = RunFixed(root, db, 1, heroes, frames, dt, speed, true, true, false, null, out maxSteps);
            CheckRun silent = RunFixed(root, db, 1, heroes, frames, dt, speed, true, false, true, null, out maxSteps);
            int expectSteps = speed == 1 ? 1800 : 3600;
            if (Math.Abs(baseline.Steps - expectSteps) > 2) throw new Exception("速度 " + speed + " 模拟步数异常 " + baseline.Steps);
            if (!SameRun(baseline, on) || !SameRun(baseline, reduce) || !SameRun(baseline, silent))
                throw new Exception("表现开关改变战果 speed=" + speed);
            if (on.Peak < 12) throw new Exception("固定序列未形成连破 speed=" + speed + " peak=" + on.Peak);
            Debug.Log("C1 固定帧 速度" + speed + " frames=" + baseline.Frames + " ticks=" + baseline.Ticks + " steps=" + baseline.Steps +
                " time=" + baseline.Time.ToString("F3") + " kills=" + baseline.Kills + " peak=" + on.Peak);
        }
        // C1 抖动帧与单帧跨多步。
        Func<int, float> jitter = i =>
        {
            int m = i % 7;
            return m == 0 ? .012f : m == 1 ? .02f : m == 2 ? .0333f : m == 3 ? .045f : m == 4 ? .075f : m == 5 ? .008f : .03f;
        };
        int maxJitter;
        CheckRun jitterOff = RunFixed(root, db, 1, heroes, 900, 1f / 30f, 2, false, false, false, jitter, out maxJitter);
        CheckRun jitterOn = RunFixed(root, db, 1, heroes, 900, 1f / 30f, 2, true, false, false, jitter, out maxJitter);
        if (!SameRun(jitterOff, jitterOn)) throw new Exception("抖动帧下表现开关改变战果");
        if (maxJitter < 2) throw new Exception("抖动序列未覆盖单帧跨多步 max=" + maxJitter);
        Debug.Log("C1 抖动帧 frames=" + jitterOn.Frames + " ticks=" + jitterOn.Ticks + " steps=" + jitterOn.Steps +
            " time=" + jitterOn.Time.ToString("F3") + " maxStepsPerFrame=" + maxJitter);
        // C2 + 最小画面证据：稳定输入、镜头位移、暂停/减闪/复位。
        var stage = CreateCheckStage(scene, root, db, heroes, true, false, 1);
        try
        {
            int guard = 0;
            while (stage.Session.Time < 2f && guard++ < 300) stage.Step(1f / 30f);
            Shot(scene, output, "closeout-guan-yu-click");
            while (stage.Session.Time < 4f && guard++ < 600) stage.Step(1f / 30f);
            Shot(scene, output, "closeout-zhao-yun-run");
            while (stage.Session.Time < 6f && guard++ < 900) stage.Step(1f / 30f);
            Shot(scene, output, "closeout-zhou-yu-burn");
            while (stage.Session.Time < 9f && guard++ < 1200) stage.Step(1f / 30f);
            Shot(scene, output, "closeout-five-lanes-1920");
            Shot(scene, output, "closeout-five-lanes-2400", 2400, 1080);
            if (stage.Session.State != BattleState.Running) throw new Exception("C2 夹具中途结束");
            var ready = (float[])GetPrv(stage.Session, "readyEndless");
            for (int i = 0; i < ready.Length; i++) ready[i] = 1000000f;
            Point2 probe = new Point2(960, 540);
            float maxError = Mathf.Max(ConversionError(stage, scene, probe), ConversionErrorAt(stage, scene, probe, 2400, 1080));
            SetPrv(stage, "shake", .3f);
            var view = (RectTransform)GetPrv(stage, "view");
            for (int i = 0; i < 8 && view.anchoredPosition.sqrMagnitude < .04f; i++) { SetPrv(stage, "shake", .3f); stage.Step(1f / 30f); }
            if (view.anchoredPosition.sqrMagnitude < .04f) throw new Exception("未能形成镜头位移");
            maxError = Mathf.Max(maxError, ConversionError(stage, scene, probe));
            maxError = Mathf.Max(maxError, ConversionErrorAt(stage, scene, probe, 2400, 1080));
            ClickByRay(scene, root, "将印_4");
            if (stage.SelectedSeat != 4) throw new Exception("第五席按钮射线未选中");
            var board = (RectTransform)GetPrv(stage, "board");
            Point2 held = TryScreen(stage, LogicalToScreen(scene, board, probe));
            if (!stage.UpdateBattleFocus(held, false)) throw new Exception("第五席按住集火失败");
            if (stage.Session.EndlessFocusSeat != 4) throw new Exception("第五席焦点归属错误");
            maxError = Mathf.Max(maxError, ConversionError(stage, scene, probe));
            maxError = Mathf.Max(maxError, ConversionErrorAt(stage, scene, probe, 2400, 1080));
            stage.Step(1f / 30f);
            if (view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception("按住期间镜头仍在位移");
            Point2 drag = new Point2(1200, 620);
            Point2 dragged = TryScreen(stage, LogicalToScreen(scene, board, drag));
            if (!stage.UpdateBattleFocus(dragged, false) || Point2.Distance(stage.Session.EndlessFocus.Value, drag) > 1f)
                throw new Exception("拖动后焦点漂移");
            maxError = Mathf.Max(maxError, ConversionError(stage, scene, drag));
            maxError = Mathf.Max(maxError, ConversionErrorAt(stage, scene, drag, 2400, 1080));
            stage.Step(1f / 30f);
            Shot(scene, output, "closeout-seat5-hold");
            if (!stage.UpdateBattleFocus(null, true) || stage.Session.EndlessFocus.HasValue || stage.SelectedSeat != -1)
                throw new Exception("松开第五席未清理焦点");
            stage.Step(1f / 30f);
            if (view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception("松开后镜头残差未清");
            if (!stage.UpdateBattleFocus(held, false) || stage.Session.EndlessFocusSeat != -1) throw new Exception("全队集火失败");
            stage.Step(1f / 30f);
            if (view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception("全队按住期间镜头位移");
            stage.UpdateBattleFocus(null, true);
            Press(root, "同步");
            Point2 sped = TryScreen(stage, LogicalToScreen(scene, board, probe));
            if (!stage.UpdateBattleFocus(sped, false) || Point2.Distance(stage.Session.EndlessFocus.Value, probe) > 1f)
                throw new Exception("2× 集火坐标漂移");
            maxError = Mathf.Max(maxError, ConversionError(stage, scene, probe));
            maxError = Mathf.Max(maxError, ConversionErrorAt(stage, scene, probe, 2400, 1080));
            stage.Step(1f / 30f);
            if (view.anchoredPosition.sqrMagnitude > .0001f) throw new Exception("2× 按住期间镜头位移");
            stage.UpdateBattleFocus(null, true);
            // 郭嘉取消零次、正常松手一次；军帐/失焦不误放。
            guard = 0;
            EnemyUnit foe = null;
            while (foe == null && guard++ < 600)
            {
                if (stage.Session.Enemies.Count > 0) foe = stage.Session.Enemies.FirstOrDefault(x => x.Health > 0);
                if (foe == null) stage.Step(1f / 30f);
            }
            if (foe == null) throw new Exception("C2 未找到可冻结目标");
            foe.MaxHealth = 1000000f; foe.Health = 1000000f; SetPrv(foe, "MoveSpeed", 0f);
            ClickByRay(scene, root, "将印_4");
            CallPrv(stage.Session, "AddFrost", foe, true, false);
            CallPrv(stage.Session, "AddFrost", foe, true, false);
            stage.Session.DrainEvents();
            if (!stage.UpdateBattleFocus(new Point2(foe.Position.X, foe.Position.Y), false))
                throw new Exception("郭嘉取消夹具聚焦失败 pos=" + foe.Position.X + "," + foe.Position.Y + " seat=" + stage.SelectedSeat);
            if (!stage.Session.EndlessFocus.HasValue || stage.Session.EndlessFocusSeat != 4) throw new Exception("郭嘉焦点未绑定第五席");
            int shatterBase = ShatterActionCount(stage);
            stage.UpdateBattleFocus(null, false);
            if (ShatterActionCount(stage) != shatterBase) throw new Exception("取消松手误放郭嘉专属技");
            stage.Step(1f / 30f);
            CallPrv(stage.Session, "AddFrost", foe, true, false);
            CallPrv(stage.Session, "AddFrost", foe, true, false);
            stage.Session.DrainEvents();
            if (stage.SelectedSeat != 4) throw new Exception("郭嘉第五席在取消后丢失");
            if (!stage.UpdateBattleFocus(new Point2(foe.Position.X, foe.Position.Y), false)) throw new Exception("郭嘉松手聚焦失败");
            if (stage.Session.EndlessFocusSeat != 4) throw new Exception("郭嘉松手焦点席错误");
            stage.UpdateBattleFocus(null, true);
            if (ShatterActionCount(stage) != shatterBase + 1) throw new Exception("郭嘉正常松手专属技次数错误 " + ShatterActionCount(stage));
            stage.Step(1f / 30f);
            // 开军帐不误放，减闪切换不新增手指令。
            foe = stage.Session.Enemies.FirstOrDefault(x => x.Health > 0);
            if (foe != null)
            {
                foe.MaxHealth = 1000000f; foe.Health = 1000000f; SetPrv(foe, "MoveSpeed", 0f);
                CallPrv(stage.Session, "AddFrost", foe, true, false);
                CallPrv(stage.Session, "AddFrost", foe, true, false);
                stage.Session.DrainEvents();
                ClickByRay(scene, root, "将印_4");
                stage.UpdateBattleFocus(new Point2(foe.Position.X, foe.Position.Y), false);
            }
            int pauseBase = ShatterActionCount(stage);
            Press(root, "暂停");
            if (stage.Mode != 4 || stage.Session.EndlessFocus.HasValue) throw new Exception("开军帐未取消集火");
            if (ShatterActionCount(stage) != pauseBase) throw new Exception("开军帐误放专属技");
            CheckStageSettled(stage, "暂停");
            var journal = (System.Collections.IList)typeof(BattleSession).GetField("endlessJournal", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage.Session);
            int commandsBefore = journal.Count;
            Press(root, "减闪");
            if (journal.Count != commandsBefore) throw new Exception("减闪切换私自发出指令 " + commandsBefore + "->" + journal.Count);
            Shot(scene, output, "closeout-reduce-flash");
            Press(root, "继续守关");
            if (stage.Mode != 0) throw new Exception("暂停恢复失败");
            stage.Step(1f / 30f);
            CheckStageSettled(stage, "恢复");
            Shot(scene, output, "closeout-resumed");
            // 失焦/后台按取消处理。
            foe = stage.Session.Enemies.FirstOrDefault(x => x.Health > 0);
            if (foe != null)
            {
                foe.MaxHealth = 1000000f; foe.Health = 1000000f; SetPrv(foe, "MoveSpeed", 0f);
                CallPrv(stage.Session, "AddFrost", foe, true, false);
                CallPrv(stage.Session, "AddFrost", foe, true, false);
                stage.Session.DrainEvents();
                ClickByRay(scene, root, "将印_4");
                stage.UpdateBattleFocus(new Point2(foe.Position.X, foe.Position.Y), false);
            }
            int blurBase = ShatterActionCount(stage);
            stage.Suspend();
            if (stage.Mode != 4 || stage.Session.EndlessFocus.HasValue) throw new Exception("失焦未取消集火");
            if (ShatterActionCount(stage) != blurBase) throw new Exception("失焦误放专属技");
            Press(root, "继续守关");
            // 强制残留后暂停清场。
            SetPrv(stage, "shake", .25f);
            SetPrv(stage, "flashPower", .2f);
            string comboBeforePause = stage.ComboText; int streakBeforePause = stage.CurrentCombo;
            Press(root, "暂停");
            CheckStageSettled(stage, "暂停清场");
            if (stage.ComboText != comboBeforePause || stage.CurrentCombo != streakBeforePause)
                throw new Exception("暂停后连破状态被清零");
            Press(root, "继续守关");
            Debug.Log("C2 稳定输入通过：最大坐标误差=" + maxError.ToString("F3") + " 逻辑像素；取消0次、松手1次、军帐/失焦0次；速度1×/2×、全队/第五席");
        }
        finally
        {
            stage.Dispose();
        }
    }
}
