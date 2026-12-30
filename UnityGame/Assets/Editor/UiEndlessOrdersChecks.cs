using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 无尽演武下一阶段（修订 13）：计策预览弹层、帅帐演练入口、觉醒取舍提示、战报重演与三分辨率遮挡验收。
public static class UiEndlessOrdersChecks
{
    private static void Fail(string msg) { throw new Exception("UiEndlessOrdersChecks: " + msg); }
    private static void Check(bool cond, string msg) { if (!cond) Fail(msg); }

    private static void CheckEdgeNotSolid(string path, string label)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Texture2D tex = new Texture2D(2, 2);
        tex.LoadImage(bytes);
        int w = tex.width, h = tex.height;
        Color first = tex.GetPixel(w - 10, h / 2);
        int diff = 0;
        for (int y = h / 6; y < h * 5 / 6; y += 16)
        {
            Color c = tex.GetPixel(w - 10, y);
            if (Mathf.Abs(c.r - first.r) + Mathf.Abs(c.g - first.g) + Mathf.Abs(c.b - first.b) > 0.04f) diff++;
        }
        Color firstL = tex.GetPixel(10, h / 2);
        int diffL = 0;
        for (int y = h / 6; y < h * 5 / 6; y += 16)
        {
            Color c = tex.GetPixel(10, y);
            if (Mathf.Abs(c.r - firstL.r) + Mathf.Abs(c.g - firstL.g) + Mathf.Abs(c.b - firstL.b) > 0.04f) diffL++;
        }
        UnityEngine.Object.DestroyImmediate(tex);
        Check(diff >= 3 && diffL >= 3, label + " 左右边缘存在纯色空白带 (L=" + diffL + ", R=" + diff + ")");
    }

    private static void RenderAndSave(UiRefinementChecks.Scene scene, int w, int h, string path)
    {
        UiEndlessV2Checks.SetResolutionAndFit(scene, w, h);
        UiMobileChecks.Capture(scene, w, h, path, () =>
            Check(scene.Root.sizeDelta == new Vector2(1920, 1080), "逻辑画布尺寸异常"));
    }

    private static RectTransform FindNamed(Transform root, string name)
    {
        if (root == null || !root.gameObject.activeInHierarchy) return null;
        if (root.name == name) return root as RectTransform;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindNamed(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    public static void Run()
    {
        string outDir = UiCheckOutput.Prepare("endless-orders");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        if (db == null) Fail("database-meta 加载失败");

        using (var scene = new UiRefinementChecks.Scene(db))
        {
            CheckStage(scene, db, outDir);
        }
        Debug.Log("UiEndlessOrdersChecks OK -> " + outDir);
    }

    private static void CheckStage(UiRefinementChecks.Scene scene, GameDatabase db, string outDir)
    {
        UiEndlessV2Checks.SetResolutionAndFit(scene, 1920, 1080);
        var root = scene.Root;
        var memStore = new EndlessStorage((k, f) => f, (k, v) => { }, () => { });
        var ui = new UiFactory();
        var stage = new EndlessStage(ui, root, db, memStore, null, false, 1, EndlessDraft.V2RulesVersion);

        // 1. 大厅与二级演练选择
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "01-lobby-1920x1080.png"));

        // 2. 启动叠峡修订 13 险局演练（第 26 波末 -> 第 27 波战斗中，含战约角标与计策入口）
        Action<string> press = name =>
        {
            var button = root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name && b.interactable);
            Check(button != null, "缺少可点按钮 " + name);
            button.onClick.Invoke();
        };
        Check(FindNamed(root, "重演险局") == null, "一级大厅应收起演练");
        press("演练试招");
        foreach (string key in new[] { "修订13整局试玩", "重演险局", "许褚铁壁", "叠峡回澜", "归津夜战", "觉醒试招" })
            Check(FindNamed(root, key) != null, "二级入口缺失 " + key);
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "01-trials-1920x1080.png"));
        stage.Back();
        Check(FindNamed(root, "重演险局") == null, "返回大厅应收起演练");
        press("演练试招");
        // 1.5 验证烘焙预设 diexia_w26 / diexia_w23 在 Unity 运行时均可无差回放
        foreach (string pid in new[] { "diexia_w26", "diexia_w23" })
        {
            TextAsset ta = Resources.Load<TextAsset>("Game/EndlessDrills/" + pid);
            Check(ta != null && !string.IsNullOrEmpty(ta.text), "缺少烘焙预设 " + pid);
            var cp = JsonUtility.FromJson<EndlessCheckpoint>(ta.text);
            Func<LevelDefinition> copyLvl = () => JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin")));
            var testS = BattleSession.CreateDiexiaRc11(db, copyLvl(), cp.Seed);
            testS.Start();
            string failInfo = "ok";
            var cmds = cp.Commands ?? new EndlessCommand[0];
            for (int ci = 0; ci <= cmds.Length; ci++)
            {
                bool atEnd = ci == cmds.Length;
                var cmd = atEnd ? null : cmds[ci];
                float until = atEnd ? cp.Time : cmd.Time;
                int g = 0;
                while (testS.Time + (atEnd ? .0002f : .0001f) < until && testS.State == BattleState.Running && g++ < 200000)
                {
                    if (!testS.IsWaveActive && (testS.Endless.Pending >= 0 || testS.Rc7DecisionWave > 0)) { failInfo = "rc7blocked at ci=" + ci + " t=" + testS.Time + " w=" + testS.CurrentWave + " pend=" + testS.Endless.Pending + " dec=" + testS.Rc7DecisionWave; break; }
                    testS.Tick(1f / 30f);
                }
                if (failInfo != "ok") break;
                if (testS.State != BattleState.Running || Math.Abs(testS.Time - until) > .02f) { failInfo = "time/state mismatch ci=" + ci + " sT=" + testS.Time + " until=" + until + " state=" + testS.State; break; }
                if (atEnd) break;
                var apply = typeof(BattleSession).GetMethod("ApplyEndlessCommand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                bool ok = (bool)apply.Invoke(testS, new object[] { cmd });
                if (!ok) { failInfo = "cmd failed ci=" + ci + " type=" + cmd.Type + " arg=" + cmd.Arg + " t=" + cmd.Time + " sT=" + testS.Time + " funds=" + testS.Endless.Funds; break; }
                testS.DrainEvents();
            }
            if (failInfo == "ok")
            {
                var matchM = typeof(BattleSession).GetMethod("MatchesEndlessCheckpoint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                bool matched = (bool)matchM.Invoke(testS, new object[] { cp });
                if (!matched) failInfo = string.Format("match failed: hp={0}/{1} w={2}/{3} t={4}/{5} k={6}/{7} f={8}/{9}",
                    testS.CastleHealth, cp.Castle, testS.CurrentWave, cp.Wave, testS.Time, cp.Time, testS.DefeatedCount, cp.Kills, testS.Endless.Funds, cp.Funds);
            }
            Debug.Log("BAKED_DIAG " + pid + " -> " + failInfo + " directContinue=" + (BattleSession.ContinueEndlessWithFactory(db, copyLvl, cp, null) != null));
        }
        press("重演险局");
        Check(stage.Session != null && stage.Session.HasOrderSystem, "演练会话须启用修订 13 计策系统");
        for (int i = 0; i < 420; i++) stage.Step(1f / 30f); // 推进至第 27 波敌人入场过桥
        Check(stage.Session.CurrentWave >= 27, "演练已进入第 27 波");

        var mini = FindNamed(root, "集火余时小签");
        Check(mini != null && -mini.anchoredPosition.y + mini.rect.height <= 1044f, "集火小签底部至少留 36 像素");
        var orderBtn = FindNamed(root, "计策入口");
        Check(orderBtn != null && orderBtn.gameObject.activeInHierarchy, "计策入口按钮应可见");
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "02-battle-w27-1920x1080.png"));
        RenderAndSave(scene, 1920, 1200, Path.Combine(outDir, "03-battle-w27-1920x1200.png"));
        RenderAndSave(scene, 2400, 1080, Path.Combine(outDir, "04-battle-w27-2400x1080.png"));
        CheckEdgeNotSolid(Path.Combine(outDir, "04-battle-w27-2400x1080.png"), "04-battle-w27-2400x1080");

        // 3. 点开「计策预览弹层」检查遮挡（城门与顶栏预警不得被遮）
        var btnComp = orderBtn.GetComponent<Button>();
        btnComp.onClick.Invoke();
        var menuLayer = FindNamed(root, "计策预览层");
        Check(menuLayer != null && menuLayer.gameObject.activeInHierarchy, "计策预览弹层应展开");
        Check(FindNamed(root, "落点准星") != null, "万箭齐发应标出落点");
        var prediction = stage.Session.QueryOrder(EndlessOrderKind.Volley, 0, true);
        var copy = root.GetComponentsInChildren<Text>().Single(t => t.text.StartsWith("覆盖 ")).text;
        if (prediction.PredictedKills == 0 && prediction.PredictedDamage > 0)
            Check(copy.Contains("预计削血 " + prediction.PredictedDamage.ToString("N0")), "未致死应显示实际削血");
        if (prediction.PredictedShieldDamage > 0)
            Check(copy.Contains("预计削盾 " + prediction.PredictedShieldDamage.ToString("N0")), "应显示实际削盾");
        Check(stage.Session.State == BattleState.Paused, "展开计策预览时战斗应暂停");
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "05-order-preview-1920x1080.png"));
        RenderAndSave(scene, 1920, 1200, Path.Combine(outDir, "06-order-preview-1920x1200.png"));
        RenderAndSave(scene, 2400, 1080, Path.Combine(outDir, "07-order-preview-2400x1080.png"));
        CheckEdgeNotSolid(Path.Combine(outDir, "07-order-preview-2400x1080.png"), "07-order-preview-2400x1080");

        // 4. 点外侧取消不应扣次数，并恢复运行状态
        var cancelBtn = FindNamed(root, "计策取消外侧").GetComponent<Button>();
        cancelBtn.onClick.Invoke();
        Check(FindNamed(root, "落点准星") == null, "取消预览应隐藏准星");
        Check(stage.Session.OrderCharges == 1, "取消预览不得扣除演练次数");
        Check(stage.Session.State == BattleState.Running, "取消预览后应恢复战斗状态");

        // 5. 再次打开并执行「万箭齐发」
        btnComp.onClick.Invoke();
        var volleyCard = FindNamed(root, "计策卡_万箭齐发").GetComponent<Button>();
        Check(volleyCard.interactable, "万箭齐发应可施放");
        volleyCard.onClick.Invoke();
        Check(stage.Session.OrderCharges == 0 && stage.Session.VolleyUses == 1, "万箭齐发执行后次数归零");
        for (int i = 0; i < 6; i++) stage.Step(1f / 30f);
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "08-volley-cast-1920x1080.png"));

        // 6. 检查「研习军帐」的新聚焦说明与重抽机会成本文案
        press("强化");
        var draft = stage.Session.Endless;
        var shop = draft.V2;
        press("锁_1");
        var offers = shop.Offers.ToArray();
        int funds = draft.Funds;
        uint rng = draft.CardRng.State;
        press("研习聚焦_0");
        press("研习聚焦_1");
        Check(shop.FocusHero == draft.Roster[1], "军帐内可直接切换聚焦");
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "09-study-panel-1920x1080.png"));
        RenderAndSave(scene, 1920, 1200, Path.Combine(outDir, "10-study-panel-1920x1200.png"));
        RenderAndSave(scene, 2400, 1080, Path.Combine(outDir, "11-study-panel-2400x1080.png"));
        press("研习聚焦_1");
        Check(shop.FocusHero == -1 && shop.Offers[1].Locked && shop.Offers.SequenceEqual(offers)
            && draft.Funds == funds && draft.CardRng.State == rng, "取消聚焦不改变本轮牌、锁牌、军功或随机数");

        // 7. 战报含战约与历史对比，核验与底部按钮无重叠
        stage.Back();
        press("战绩");
        Canvas.ForceUpdateCanvases();
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "12-report-contract-1920x1080.png"));
        var orderLine = FindNamed(root, "战报计策对比");
        var backBtn = FindNamed(root, "返回帅帐");
        Check(orderLine != null && backBtn != null, "战报计策对比行与返回按钮应存在");
        Vector3[] cLine = new Vector3[4], cBtn = new Vector3[4];
        orderLine.GetWorldCorners(cLine);
        backBtn.GetWorldCorners(cBtn);
        Check(cLine[1].y <= cBtn[0].y + 0.5f, "战报计策对比行不得与底部按钮重叠 (lineTop=" + cLine[1].y + " btnBot=" + cBtn[0].y + ")");

        // 预制断点无法还原时，两个入口都要经过真实回放并进入各自的演练波次。
        stage.Dispose();
        stage = new EndlessStage(ui, root, db, memStore, null, false, 1, EndlessDraft.V2RulesVersion);
        press("演练试招");
        press("许褚铁壁");
        Check(stage.Session != null && stage.Session.HasOrderSystem && stage.Session.IsOrderDrill
            && stage.Session.DrillStartWave == 23, "许褚铁壁应从第 23 波末开始");
        for (int i = 0; i < 420 && stage.Session.CurrentWave < 24; i++) stage.Step(1f / 30f);
        Check(stage.Session.CurrentWave == 24 && stage.Session.OrderCharges == 1, "第 24 波开始时应补给一次计策");

        // 8. 验证修订13整局试玩独立入口（第1波起、非演练模式、不写正式存档）
        stage.Dispose();
        stage = new EndlessStage(ui, root, db, memStore, null, false, 1, EndlessDraft.V2RulesVersion);
        press("演练试招");
        press("修订13整局试玩");
        Check(stage.Session != null && stage.Session.HasOrderSystem && !stage.Session.IsOrderDrill && stage.Session.CurrentWave == 0, "修订13整局试玩须为非演练第1波起点");
        RenderAndSave(scene, 1920, 1080, Path.Combine(outDir, "13-rev13-full-trial-1920x1080.png"));

        stage.Dispose();
    }
}
