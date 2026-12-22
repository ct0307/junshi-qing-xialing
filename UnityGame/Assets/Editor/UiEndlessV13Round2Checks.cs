using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 无尽演武 V1.3 第二轮：三分辨率规则 7 自动化验收（P1-2、P1-3、P1-5、P2-4）。
public static partial class UiEndlessChecks
{
    private static PointerEventData lastHoldPointer;
    private static void HoldTrigger(RectTransform rt, bool down)
    {
        var trig = rt.GetComponent<EventTrigger>();
        if (trig == null) return;
        var es = EventSystem.current;
        if (down) lastHoldPointer = new PointerEventData(es) { button = PointerEventData.InputButton.Left };
        var data = lastHoldPointer ?? new PointerEventData(es) { button = PointerEventData.InputButton.Left };
        var kind = down ? EventTriggerType.PointerDown : EventTriggerType.PointerUp;
        foreach (var e in trig.triggers)
            if (e.eventID == kind) e.callback.Invoke(data);
        if (!down) lastHoldPointer = null;
    }

    private static void SetResolutionAndFit(UiRefinementChecks.Scene scene, int w, int h)
    {
        var root = scene.Root;
        root.sizeDelta = new Vector2(w, h);
        var scaler = root.GetComponentInParent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = (float)w / h > 16f / 9f ? 1f : 0f;
        }
        Canvas.ForceUpdateCanvases();
    }

    public static void RunV13Round2Checks(UiRefinementChecks.Scene scene, GameDatabase db, string outputRoot)
    {
        string outDir = Path.Combine(outputRoot, "v13-r2");
        Directory.CreateDirectory(outDir);
        int[] widths = { 1920, 1920, 2400 };
        int[] heights = { 1080, 1200, 1080 };
        var root = scene.Root;

        for (int ri = 0; ri < widths.Length; ri++)
        {
            int rw = widths[ri], rh = heights[ri];
            string resTag = rw + "x" + rh;
            SetResolutionAndFit(scene, rw, rh);

            var kv = new Dictionary<string, string>();
            var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => { });
            EndlessStage stage = null;
            try
            {
                stage = new EndlessStage(new UiFactory(), root, db, store, () => { }, false, 32, 7);
                var mStart = typeof(EndlessStage).GetMethod("StartNewRun", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                mStart.Invoke(stage, new object[] { 32 });
                var s = stage.Session;
                var d = s.Endless;
                CheckV11(d.RulesVersion == 7 && d.CombatRevision == EndlessDraft.V13CombatRevision, resTag + " R7 Rev 2 默认开启");

                // 招募首将 h0，再筹够资金换位招募 h1 到席位 0
                int h0 = d.Opening[0];
                var mPick = typeof(EndlessStage).GetMethod("PickOpening", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                mPick.Invoke(stage, new object[] { h0 });
                s.Tick(1f / 30f);

                // P1-2: 换位前，底栏将印_0 短按与战场长按、将印长按均指向 h0
                var mSel = typeof(EndlessStage).GetMethod("SelectSeat", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                mSel.Invoke(stage, new object[] { 0 });
                int detailH = (int)GetPrv(stage, "detailHero");
                CheckV11(detailH == h0, resTag + " 换位前短按将印_0==h0");
                var mShow = typeof(EndlessStage).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                mShow.Invoke(stage, new object[] { 0 });

                // 筹足军功，原子换位 h1 到物理席位 0（h0 移到物理席位 1）
                typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { 2000 });
                int h1 = d.Opening[0];
                CheckV11(s.HireEndlessChoiceWithSwap(h1, 1, 0, d.RecruitSerial), resTag + " 原子换位 h1<->h0");
                var mSpawn = typeof(EndlessStage).GetMethod("SpawnHero", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                mSpawn.Invoke(stage, new object[] { h1 });
                var mRebuild = typeof(EndlessStage).GetMethod("RebuildHeroViewsAfterSwap", BindingFlags.Instance | BindingFlags.NonPublic);
                mRebuild.Invoke(stage, null);
                stage.Step(0.05f);

                // 验证物理席位 0=h1, 1=h0
                CheckV11(d.HeroAtSeat(0) == h1 && d.HeroAtSeat(1) == h0, resTag + " 物理席位已互换");

                // 1) 短按将印_0 -> h1，短按将印_1 -> h0
                mSel.Invoke(stage, new object[] { 0 });
                CheckV11((int)GetPrv(stage, "detailHero") == h1, resTag + " 换位后短按将印_0 指向 h1");
                mShow.Invoke(stage, new object[] { 0 });
                mSel.Invoke(stage, new object[] { 1 });
                CheckV11((int)GetPrv(stage, "detailHero") == h0, resTag + " 换位后短按将印_1 指向 h0");
                mShow.Invoke(stage, new object[] { 0 });

                // 2) 长按战场热区 查阅武将_0 (即 h0 本人，已移到席位 1) -> heldHero == h0，显示 h0
                var stable = (RectTransform)GetPrv(stage, "stable");
                var area0 = stable.Find("查阅武将_0") as RectTransform;
                CheckV11(area0 != null, resTag + " 存在查阅武将_0 热区");
                HoldTrigger(area0, true);
                stage.Step(0.5f);
                int heldH = (int)GetPrv(stage, "heldHero");
                CheckV11(heldH == h0, resTag + " 换位后长按 h0 热区 -> heldHero==h0");
                if (ri == 0) Shot(scene, outDir, "r2-swap-inspect-" + resTag);
                HoldTrigger(area0, false);

                // 3) 长按底栏 将印_0 -> heldSeat == 0 -> HeroAtSeat(0) == h1
                var seatBtns = (Button[])GetPrv(stage, "seatButtons");
                HoldTrigger(seatBtns[0].GetComponent<RectTransform>(), true);
                stage.Step(0.5f);
                int heldS = (int)GetPrv(stage, "heldSeat");
                CheckV11(heldS == 0 && d.HeroAtSeat(heldS) == h1, resTag + " 换位后长按将印_0 -> h1");
                HoldTrigger(seatBtns[0].GetComponent<RectTransform>(), false);

                // P1-3: 未满阶时显示当前段主题目标
                var mRefresh = typeof(EndlessStage).GetMethod("RefreshHud", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                mRefresh.Invoke(stage, null);
                var guidance = (Text)GetPrv(stage, "guidance");
                CheckV11(guidance != null && guidance.text.Contains("当前："), resTag + " 未满阶显示当前主题目标");
                var trainBtn = (UiButton)GetPrv(stage, "trainButton");
                var trainLbl = (Text)GetPrv(stage, "trainLabel");
                CheckV11(trainBtn.Rect.name == "强化" && trainLbl.fontSize == 29, resTag + " 未满阶恢复强化按钮");

                // P2-4: 招募页 & 研习页顶部含当前威胁与下段预告
                mShow.Invoke(stage, new object[] { 1 });
                CheckV11(root.GetComponentsInChildren<Text>(true).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("当前威胁：") && t.text.Contains("下段预告：")),
                    resTag + " 招募页显示当前威胁与下段预告");
                mShow.Invoke(stage, new object[] { 2 });
                CheckV11(root.GetComponentsInChildren<Text>(true).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("当前威胁：") && t.text.Contains("下段预告：")),
                    resTag + " 研习页显示当前威胁与下段预告");
                mShow.Invoke(stage, new object[] { 0 });

                // P1-3: 满阶挑战栏可见且只读（含 1920x1080/1920x1200/2400x1080 三分辨率）
                while (d.Roster.Count < 5)
                {
                    int pick = d.Opening[0];
                    s.HireEndlessChoice(pick, d.Roster.Count);
                    mSpawn.Invoke(stage, new object[] { pick });
                }
                for (int i = 0; i < d.Roster.Count; i++)
                {
                    int hid = d.Roster[i];
                    for (int k = 0; k < 8; k++) d.Levels[hid * 9 + k] = 1;
                    d.Awaken[hid] = 1;
                }
                typeof(BattleSession).GetProperty("CurrentWave").GetSetMethod(true).Invoke(s, new object[] { 7 });
                s.EndlessChallenge.BeginWave(7);
                mRefresh.Invoke(stage, null);
                CheckV11(trainBtn.Rect.gameObject.activeInHierarchy && trainBtn.Rect.name == "挑战进度", resTag + " 满阶挑战进度栏可见");
                CheckV11(!trainBtn.Button.interactable, resTag + " 满阶挑战进度栏只读");
                CheckV11(trainLbl.text.Contains("铁骑"), resTag + " 满阶挑战进度栏显示铁骑主题");
                Shot(scene, outDir, "r2-max-challenge-" + resTag);

                // 只在 1920x1080 额外核验联动连线、减闪仅文字、真实道路预览、增强战报
                if (ri == 0)
                {
                    // P1-5: 联动首次触发连线 + 文字（使用当前已上阵且均已 Spawn 的夏侯惇+典韦组 4 虎卫应援）；减闪仅文字
                    var synReq = new EndlessFeedbackRequest { Type = "synergy", Segment = 4, Phase = "first", Label = "越线警报，戟风迎击" };
                    var mSyn = typeof(EndlessStage).GetMethod("OnSynergyVisual", BindingFlags.Instance | BindingFlags.NonPublic);
                    mSyn.Invoke(stage, new object[] { synReq });
                    var synLink = (Image)GetPrv(stage, "synergyLinkImg");
                    var synTxt = (Text)GetPrv(stage, "synergyBannerTxt");
                    CheckV11(synLink != null && synLink.gameObject.activeInHierarchy && synTxt != null && synTxt.gameObject.activeInHierarchy,
                        "P1-5 联动连线与横幅均可见");
                    Shot(scene, outDir, "r2-synergy-link-1920x1080");

                    // 减闪模式：连线关闭，文字保留
                    stage.ReduceFlash = true;
                    var mSynUpd = typeof(EndlessStage).GetMethod("UpdateSynergyVisual", BindingFlags.Instance | BindingFlags.NonPublic);
                    mSynUpd.Invoke(stage, null);
                    CheckV11((synLink == null || !synLink.gameObject.activeSelf) && synTxt.gameObject.activeInHierarchy, "P1-5 减闪仅文字无连线");
                    stage.ReduceFlash = false;

                    // P2-4: 警戒线与直线英雄真实道路预览（此时已 5 将满席，独立挂层验证真实古道坐标绘制）
                    var mDrawPrev = typeof(EndlessStage).GetMethod("DrawPreviewOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
                    var prevLayer = new UiFactory().Rect(root, "预览验层", 0, 0, 1920, 1080);
                    var warnInfo = s.GetEndlessHeroPreview(8, 2);
                    mDrawPrev.Invoke(stage, new object[] { prevLayer, warnInfo, Color.cyan });
                    CheckV11(prevLayer.Find("预览警戒线_8") != null, "P2-4 夏侯惇真实道路警戒线节点存在");
                    var lineInfo = s.GetEndlessHeroPreview(5, 0);
                    mDrawPrev.Invoke(stage, new object[] { prevLayer, lineInfo, Color.yellow });
                    CheckV11(prevLayer.Find("预览方向端点_5") != null, "P2-4 黄忠真实道路方向端点存在");
                    Shot(scene, outDir, "r2-preview-real-1920x1080");
                    UnityEngine.Object.DestroyImmediate(prevLayer.gameObject);

                    // P2-4: 增强战报明细
                    mShow.Invoke(stage, new object[] { 5 });
                    CheckV11(root.GetComponentsInChildren<Text>(true).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("实损")), "P2-4 战报显示兵种实损");
                    CheckV11(root.GetComponentsInChildren<Text>(true).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("挑战")), "P2-4 战报显示挑战进度");
                    Shot(scene, outDir, "r2-report-1920x1080");
                }

                // 新局重置后强化按钮恢复
                mStart.Invoke(stage, new object[] { 33 });
                mRefresh.Invoke(stage, null);
                trainBtn = (UiButton)GetPrv(stage, "trainButton");
                trainLbl = (Text)GetPrv(stage, "trainLabel");
                CheckV11(trainBtn.Rect.name == "强化" && trainLbl.fontSize == 29, resTag + " 新局重置恢复强化按钮");
            }
            finally
            {
                if (stage != null) stage.Dispose();
            }
        }
        Debug.Log("V1.3 Round2 三分辨率 UI 验收通过 -> " + outDir);
    }

    private static LevelDefinition CloneMap(GameDatabase db)
    {
        return JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(db.FindLevel("huangjin")));
    }
}
