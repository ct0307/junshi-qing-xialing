using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 无尽演武 V2 三分辨率自动化验收与截图取证。
public static class UiEndlessV2Checks
{
    private static int checksPassed;

    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new Exception("V2 UI CHECK FAIL: " + msg);
        checksPassed++;
    }

    private static void SetResolutionAndFit(UiRefinementChecks.Scene scene, int w, int h)
    {
        ((RectTransform)scene.Root.parent).sizeDelta = new Vector2(w, h);
        scene.Camera.transform.position = new Vector3(w * .5f, -h * .5f, -100);
        SafeAreaLayout.Apply(scene.Root, w, h, new Rect(0, 0, w, h));
        Canvas.ForceUpdateCanvases();
    }

    private static void Capture(UiRefinementChecks.Scene scene, string dir, string name)
    {
        Vector2 size = ((RectTransform)scene.Root.parent).sizeDelta;
        UiMobileChecks.Capture(scene, (int)size.x, (int)size.y, Path.Combine(dir, name + ".png"),
            () => Check(Mathf.Abs(scene.Camera.aspect - size.x / size.y) < .001f &&
                scene.Root.sizeDelta == new Vector2(1920, 1080), name + " 相机与逻辑画布比例"));
    }

    public static void Run()
    {
        checksPassed = 0;
        var enemies = new HashSet<string>();
        for (int wave = 1; wave <= 60; wave++)
            foreach (var group in BattleSession.BuildV2Wave(wave, 8).Groups)
                if (enemies.Add(group.EnemyId))
                {
                    var path = EndlessV2Enemies.Get(group.EnemyId).SpriteId;
                    Check(Resources.Load<Sprite>(path) != null, "缺少敌军图 " + path);
                }
        Check(enemies.Count == 28, "14 将与 14 兵");
        var asset = Resources.Load<TextAsset>("Game/database-meta");
        if (asset == null) throw new InvalidOperationException("缺少 database-meta.json");
        var db = JsonUtility.FromJson<GameDatabase>(asset.text);

        string batch = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.planning/endless-v2/ui-" + batch));
        Directory.CreateDirectory(outDir);

        int[] widths = { 1920, 1920, 2400 };
        int[] heights = { 1080, 1200, 1080 };

        using (var scene = new UiRefinementChecks.Scene(db))
        {
            for (int ri = 0; ri < widths.Length; ri++)
            {
                int rw = widths[ri], rh = heights[ri];
                string resTag = rw + "x" + rh;
                SetResolutionAndFit(scene, rw, rh);

                var kv = new Dictionary<string, string>();
                var store = new EndlessStorage((k, f) => kv.ContainsKey(k) ? kv[k] : f, (k, v) => kv[k] = v, () => { });
                using (var stage = new EndlessStage(new UiFactory(), scene.Root, db, store, () => { }, false, 101, EndlessDraft.V2RulesVersion))
                {
                    var mStart = typeof(EndlessStage).GetMethod("StartNewRun", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mShow = typeof(EndlessStage).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
                    var mSelect = typeof(EndlessStage).GetMethod("SelectSeat", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mPick = typeof(EndlessStage).GetMethod("PickOpening", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mSpawn = typeof(EndlessStage).GetMethod("SpawnHero", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mChooseRoute = typeof(EndlessStage).GetMethod("ChooseRoute", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mCycleSpeed = typeof(EndlessStage).GetMethod("CycleV2Speed", BindingFlags.Instance | BindingFlags.NonPublic);
                    var mRefreshHud = typeof(EndlessStage).GetMethod("RefreshHud", BindingFlags.Instance | BindingFlags.NonPublic);

                    mStart.Invoke(stage, new object[] { 101 });
                    var s = stage.Session;
                    var d = s.Endless;
                    Check(d.Funds == 140, resTag + " rc6 starting funds == 140");
                    Check(d.Opening.Count == 3 && d.Guests.Count == 15, resTag + " rc6 full 15 hero pool open");
                    Check(stage.V2LoadedSignatureSpriteCount == 45, resTag + " Signature.png sliced 15x3=45 sprites, got " + stage.V2LoadedSignatureSpriteCount);

                    // Task 2.0: 验证未觉醒立绘优先 V2Base -> 回退 CharactersRelief（全 15 将）
                    var mLook = typeof(EndlessStage).GetMethod("Look", BindingFlags.Instance | BindingFlags.NonPublic);
                    for (int th = 0; th < EndlessRoster.MaxPool; th++)
                    {
                        string hid = EndlessRoster.Get(th).Id;
                        Sprite sp0 = (Sprite)mLook.Invoke(stage, new object[] { th, 0 });
                        Sprite expectedV2Base = Resources.Load<Sprite>("Game/Endless/V2Base/" + hid);
                        Sprite expectedRelief = Resources.Load<Sprite>("Game/CharactersRelief/" + hid);
                        Sprite expected = expectedV2Base != null ? expectedV2Base : expectedRelief;
                        Check(sp0 != null && expected != null && sp0.texture == expected.texture, resTag + " unawakened sprite for " + hid);
                        Sprite spA = (Sprite)mLook.Invoke(stage, new object[] { th, 1 });
                        Sprite expectedAwA = Resources.Load<Sprite>("Game/Endless/AwakenV11/" + hid + "_a");
                        if (expectedAwA != null) Check(spA != null && spA.texture == expectedAwA.texture, resTag + " awaken A sprite for " + hid);
                    }

                    // 定位标签渲染校验（开局招募三选一）
                    var openingTexts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    Check(openingTexts.Any(t => t.Contains("【破将强】") || t.Contains("【清兵强】") || t.Contains("【全能双修】")), resTag + " specialty badge visible on opening cards");

                    // Task 1.9: 飘字武将色系归属断言
                    Check(EndlessStage.V2HeroDamageTint(0) == UiFactory.Hex("B8F6DC"), resTag + " guan yu tint");
                    Check(EndlessStage.V2HeroDamageTint(5) == UiFactory.Hex("FFE7A8"), resTag + " huang zhong tint");
                    Check(EndlessStage.V2HeroDamageTint(2) == UiFactory.Hex("FFC49B"), resTag + " zhou yu tint");

                    Capture(scene, outDir, "01-v2-opening-" + resTag);

                    // 招募首将并验证余 40 军功与短按聚焦不暂停
                    int h0 = d.Opening[0];
                    mPick.Invoke(stage, new object[] { h0 });
                    Check(stage.Mode == 0 && s.State == BattleState.Running, resTag + " after pick running");
                    Check(d.Funds == 40, resTag + " funds == 40 after first hero");

                    mSelect.Invoke(stage, new object[] { 0 });
                    Check(stage.Mode == 0 && d.V2.FocusHero == h0, resTag + " short-press focuses without pausing");
                    mSelect.Invoke(stage, new object[] { 0 });
                    Check(stage.Mode == 0 && d.V2.FocusHero == -1, resTag + " second short-press clears focus");

                    // 桌面失焦不暂停
                    stage.SetAppSuspended(false);
                    Check(stage.IsEndlessV2 && stage.Mode == 0, resTag + " IsEndlessV2 true and running");

                    // 倍速循环 1x -> 1.5x -> 2x -> 1x
                    Check(Mathf.Abs(stage.V2SpeedFactor - 1.0f) < 0.001f, resTag + " initial speed 1x");
                    mCycleSpeed.Invoke(stage, null);
                    Check(Mathf.Abs(stage.V2SpeedFactor - 1.5f) < 0.001f, resTag + " speed 1.5x");
                    mCycleSpeed.Invoke(stage, null);
                    Check(Mathf.Abs(stage.V2SpeedFactor - 2.0f) < 0.001f, resTag + " speed 2x");
                    mCycleSpeed.Invoke(stage, null);
                    Check(Mathf.Abs(stage.V2SpeedFactor - 1.0f) < 0.001f, resTag + " speed wrapped 1x");

                    // 补齐 5 席完整阵容 & 模拟推进战斗展示 4 列宽路、全员特效、32 槽飘字与联动光束
                    typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { 5000 });
                    while (d.Roster.Count < 5 && d.Opening.Count > 0)
                    {
                        int nextH = d.Opening[0];
                        s.HireEndlessChoice(nextH, d.Roster.Count);
                        mSpawn.Invoke(stage, new object[] { nextH });
                    }
                    Check(d.Roster.Count == 5, resTag + " full 5 seats recruited");

                    // 聚焦 + 研习弹窗（含一位小数概率条、7/24 双保底、四档立招卡面、锁卡）
                    mSelect.Invoke(stage, new object[] { 0 });
                    d.V2.DealOffers(d, false);
                    // 演示四档立招卡面（普通/珍贵/绝世，分离 BonusText 独立胶囊条）
                    if (d.V2.Offers[0] != null) { d.V2.Offers[0].Quality = EndlessV2Quality.Common; d.V2.Offers[0].BonusText = ""; }
                    if (d.V2.Offers[1] != null) { d.V2.Offers[1].Quality = EndlessV2Quality.Precious; d.V2.Offers[1].Description = EndlessV2Defs.BasicSkills[d.V2.Offers[1].HeroId][d.V2.Offers[1].SkillSlot].PlainDesc; d.V2.Offers[1].BonusText = EndlessV2Defs.BasicQualityBonusText(EndlessV2Quality.Precious); }
                    if (d.V2.Offers[2] != null) { d.V2.Offers[2].Quality = EndlessV2Quality.Mythic; d.V2.Offers[2].Description = EndlessV2Defs.BasicSkills[d.V2.Offers[2].HeroId][d.V2.Offers[2].SkillSlot].PlainDesc; d.V2.Offers[2].BonusText = EndlessV2Defs.BasicQualityBonusText(EndlessV2Quality.Mythic); }
                    Check(s.ToggleEndlessV2Lock(1) && d.V2.LockedSlot == 1, resTag + " lock slot 1");
                    mShow.Invoke(stage, new object[] { 2 });
                    var texts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    Check(texts.Any(t => t.Contains("军帐")), resTag + " shop tier visible");
                    Check(texts.Any(t => t.Contains("58.0%") && t.Contains("30.0%") && t.Contains("10.0%") && t.Contains("2.0%")), resTag + " rc4 flat tier 1 probability text visible");
                    Check(texts.Any(t => t.Contains("距珍贵还差")), resTag + " pity gold text visible");
                    Check(texts.Any(t => t.Contains("距绝世还差")), resTag + " pity red text visible");
                    Check(texts.Any(t => t.Contains("立招")), resTag + " basic skill badge visible");
                    Check(texts.Any(t => t.Contains("已锁")), resTag + " locked badge visible");
                    Capture(scene, outDir, "02-v2-upgrade-panel-" + resTag);
                    Check(texts.Contains("立为主将"), resTag + " 研习内可立主将");
                    mShow.Invoke(stage, new object[] { 11 });
                    Capture(scene, outDir, "07-rc7-captain-" + resTag);
                    var captainCards = scene.Root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("军议武将_")).ToArray();
                    Check(captainCards.Length == d.Roster.Count && captainCards.All(b => b.image.sprite ==
                        Resources.Load<Sprite>(UiSkin.FrameDark9Slice)), resTag + " 立将使用研习卡框");
                    captainCards.Single(b => b.name == "军议武将_" + h0).onClick.Invoke();
                    Capture(scene, outDir, "08-rc7-captain-confirm-" + resTag);
                    Check(scene.Root.GetComponentsInChildren<Image>().Any(i => i.name == "主将候选立绘" &&
                        i.sprite != null && i.preserveAspect) && s.Rc7CaptainHero < 0, resTag + " 先展示主将立绘，再确认");
                    Check(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("传艺") && t.text.Contains("专精") &&
                        t.text.Contains("协力")), resTag + " 主将养成说明");
                    var confirm = scene.Root.GetComponentsInChildren<Text>().First(t => t.text == "确认立将");
                    confirm.GetComponentInParent<Button>().onClick.Invoke();
                    Check(stage.Mode == 2 && s.Rc7CaptainHero == h0, resTag + " 确认立将返回研习");

                    // 买满 3 招触发觉醒，验证选完不进 mode==9 直接回 mode==0
                    mShow.Invoke(stage, new object[] { 0 });
                    s.ToggleEndlessV2Lock(1); // unlock
                    d.V2.SetFocusHero(d, d.Roster[0]);
                    for (int k = 0; k < 3; k++)
                    {
                        d.V2.DealOffers(d, false);
                        Check(s.BuyEndlessV2Offer(0), resTag + " buy basic " + k);
                    }
                    Check(d.Pending == d.Roster[0], resTag + " awaken pending");
                    mShow.Invoke(stage, new object[] { 3 });
                    var awTexts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    Check(!awTexts.Any(t => t.Contains("三破续刀") || t.Contains("火签")), resTag + " no V1 jargon on awaken panel");
                    Capture(scene, outDir, "02b-v2-awaken-panel-" + resTag);
                    mChooseRoute.Invoke(stage, new object[] { d.Pending, 1 });
                    Check(stage.Mode == 0 && stage.V2AwakenTransformCount == 1, resTag + " awaken direct to mode 0 with transform");

                    // 推进战斗 120 帧：验证近战本体稳守帅位 (<= 28f)、EffectsRelief 精灵与图集加载、地面火场渲染与 32 槽飘字
                    var officersArr = (Image[])typeof(EndlessStage).GetField("officers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    float maxDisp = 0f;
                    for (int tick = 0; tick < 120; tick++)
                    {
                        stage.Step(1f / 30f);
                        for (int seat = 0; seat < d.Roster.Count; seat++)
                        {
                            int hh = d.Roster[seat];
                            if (officersArr[hh] == null) continue;
                            Point2 post = BattleSession.EndlessPostPosition(seat);
                            Vector2 homeUi = new Vector2(post.X, -post.Y);
                            float dist = Vector2.Distance(officersArr[hh].rectTransform.anchoredPosition, homeUi);
                            if (dist > maxDisp) maxDisp = dist;
                            Check(dist <= 28f, resTag + " hero " + hh + " drifted from post: " + dist);
                        }
                    }
                    Check(stage.V2LoadedSignatureSpriteCount == 45, resTag + " Signature sprites sliced == 45, got " + stage.V2LoadedSignatureSpriteCount);
                    Check(stage.V2LoadedReliefAtlasCount >= 1, resTag + " EffectsRelief atlases loaded: " + stage.V2LoadedReliefAtlasCount);

                    // Task 3.15: 图层隔离断言（heroLayer 严格高于 troopLayer，武将模型永久不被行进小兵遮挡）
                    var troopLayerRt = (RectTransform)typeof(EndlessStage).GetField("troopLayer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    var heroLayerRt = (RectTransform)typeof(EndlessStage).GetField("heroLayer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    Check(troopLayerRt != null && heroLayerRt != null, resTag + " troopLayer & heroLayer exist");
                    Check(heroLayerRt.GetSiblingIndex() > troopLayerRt.GetSiblingIndex(), resTag + " heroLayer SiblingIndex strictly above troopLayer");
                    for (int seat = 0; seat < d.Roster.Count; seat++)
                    {
                        int hh = d.Roster[seat];
                        if (officersArr[hh] != null)
                            Check(officersArr[hh].transform.parent == heroLayerRt, resTag + " hero " + hh + " parented to heroLayer");
                    }
                    var troopsField = typeof(EndlessStage).GetField("troops", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage) as System.Collections.IDictionary;
                    Check(troopsField != null, resTag + " troops dict accessible");
                    foreach (System.Collections.DictionaryEntry entry in troopsField)
                    {
                        var rootField = entry.Value.GetType().GetField("Root");
                        var trRoot = rootField != null ? rootField.GetValue(entry.Value) as RectTransform : null;
                        if (trRoot != null && trRoot.gameObject.activeInHierarchy)
                            Check(trRoot.parent == troopLayerRt, resTag + " troop parented to troopLayer");
                    }

                    // 展示 32 槽飘字池（含三将专属浅色 + 暴击鎏金 + 斩杀赤红）与柔边光柱
                    stage.SpawnV2DamageNumber(new Vector2(680, 420), 520f, 0, false, 0);
                    stage.SpawnV2DamageNumber(new Vector2(880, 430), 680f, 0, false, 5);
                    stage.SpawnV2DamageNumber(new Vector2(1080, 420), 430f, 0, false, 2);
                    stage.SpawnV2DamageNumber(new Vector2(780, 380), 1480f, 1, false, 0);
                    stage.SpawnV2DamageNumber(new Vector2(960, 350), 3200f, 2, true, 5);
                    for (int i = 0; i < 36; i++)
                        stage.SpawnV2DamageNumber(new Vector2(620 + (i % 6) * 110, 460 + (i % 3) * 32), 90 + i * 15, 0, false, EndlessV2Defs.Phase1TrioPool[i % 3]);
                    Check(stage.V2ActiveDamageNumbers == 32, resTag + " damage pool capped at 32");
                    // Task 3.1: 演示四级脚底光环升格（青/紫/金/赤金双环）与毛笔书法喊招条（冷却+同屏上限2+优先级门控）
                    d.V2.Heroes[d.Roster[0]].QualityBuyCount = 2;   // 0 级 青
                    d.V2.Heroes[d.Roster[1]].QualityBuyCount = 6;   // 1 级 紫
                    d.V2.Heroes[d.Roster[2]].QualityBuyCount = 14;  // 2 级 鎏金旋转
                    d.V2.Heroes[d.Roster[3]].QualityBuyCount = 22;  // 3 级 赤金双环
                    d.V2.Heroes[d.Roster[3]].MythicCount = 1;
                    Check(d.V2.Heroes[d.Roster[3]].VisualEffectScale <= 1.181f, resTag + " VisualEffectScale capped <= 1.18f, got " + d.V2.Heroes[d.Roster[3]].VisualEffectScale);
                    for (int t = 0; t < 4; t++) stage.Step(1f / 30f);
                    Check(stage.SpawnV2Callout(d.Roster[0], "青龙过关！", 80, true), resTag + " callout 1 spawned");
                    Check(!stage.SpawnV2Callout(d.Roster[0], "重复喊招", 80, false), resTag + " callout per-hero 7s cooldown enforced");
                    Check(stage.SpawnV2Callout(d.Roster[1], "七进七出！", 88, true), resTag + " callout 2 spawned");
                    Check(!stage.SpawnV2Callout(d.Roster[2], "低优拦截", 80, true), resTag + " callout low priority blocked when full");
                    Check(stage.SpawnV2Callout(d.Roster[3], "绝世奥义！", 95, true), resTag + " callout high priority preempts");
                    Check(stage.V2ActiveCalloutCount == 2, resTag + " callout cap == 2");
                    Check(stage.V2CalloutSpawnCount > 0, resTag + " callouts actually spawned");

                    // 展示一幅 Signature[h, 2] 巨幅大招特效便于目视审查
                    var mTriggerSig = typeof(EndlessStage).GetMethod("HandleV2Event", BindingFlags.Instance | BindingFlags.NonPublic);
                    var sigEv = new BattleEvent { Kind = "v2_effect", HeroId = EndlessRoster.Get(d.Roster[0]).Id, ActionKey = "v2.guan.ult_a", Position = BattleSession.EndlessPostPosition(0), Target = new Point2(920f, 390f), SkillRange = 175f };
                    mTriggerSig.Invoke(stage, new object[] { sigEv });
                    for (int t = 0; t < 4; t++) stage.Step(1f / 30f);

                    var mPillar = typeof(EndlessStage).GetMethod("PlayV2UpgradePillar", BindingFlags.Instance | BindingFlags.NonPublic);
                    mPillar.Invoke(stage, new object[] { d.Roster[0], EndlessV2Quality.Precious, "刀宽+30%" });
                    int beforeSyn = stage.V2SynergyBeamCount;
                    var mSynBeam = typeof(EndlessStage).GetMethod("SpawnV2SynergyBeam", BindingFlags.Instance | BindingFlags.NonPublic);
                    mSynBeam.Invoke(stage, new object[] { 0, new Vector2(734, 399), new Vector2(1240, 405), "长坂合击！" });
                    Check(stage.V2SynergyBeamCount == beforeSyn + 1, resTag + " synergy beam spawned (total=" + stage.V2SynergyBeamCount + ")");
                    mRefreshHud.Invoke(stage, null);
                    Capture(scene, outDir, "03-v2-battle-" + resTag);
                    var activeTexts = scene.Root.GetComponentsInChildren<Text>();
                    var execute = activeTexts.First(x => x.enabled && x.text.StartsWith("斩杀 "));
                    var shout = activeTexts.First(x => x.text == "七进七出！");
                    Vector2 delta = execute.rectTransform.TransformPoint(execute.rectTransform.rect.center)
                        - shout.rectTransform.TransformPoint(shout.rectTransform.rect.center);
                    Check(Mathf.Abs(delta.y)>60 || Mathf.Abs(delta.x)>225, resTag + " 斩杀与喊招重叠");

                    // Task 3.11: 触发长按全息浮层验收（已觉醒 + 真实增幅 + 已学立招 + 绝世红卡），严禁出现“尚未研习武技”或“0阶”
                    int inspectHeroId = d.Roster[0];
                    var ihs = d.V2.Heroes[inspectHeroId];
                    ihs.AtkPct = 0.62f;
                    ihs.SpeedPct = 0.34f;
                    ihs.CritRatePct = 0.22f;
                    ihs.CritDmgPct = 0.65f;
                    ihs.AreaPct = 0.20f;
                    ihs.CdrPct = 0.24f;
                    ihs.BossElitePct = 0.38f;
                    ihs.ArmorPenPct = 0.25f;
                    ihs.QualityBuyCount = 6;
                    ihs.MythicCount = 1;
                    ihs.HasMythicDragonSlayer = true;
                    ihs.HasMythicThunder = true;
                    d.V2.TeamAuraAtkPct = 0.25f;
                    d.V2.TeamAuraCritPct = 0.15f;
                    d.V2.TeamAuraSpeedPct = 0.12f;
                    var mShowInspect = typeof(EndlessStage).GetMethod("ShowInspect", BindingFlags.Instance | BindingFlags.NonPublic);
                    mShowInspect.Invoke(stage, new object[] { inspectHeroId });
                    var inspectRt = (RectTransform)typeof(EndlessStage).GetField("inspection", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    Check(inspectRt != null && inspectRt.gameObject.activeInHierarchy, resTag + " V2 inspect panel active");
                    var inspectTexts = inspectRt.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
                    string joinedInspect = string.Join(" | ", inspectTexts.ToArray());
                    Check(!joinedInspect.Contains("尚未研习武技"), resTag + " V2 inspect must NOT show 尚未研习武技");
                    Check(!inspectTexts.Any(t => t.Contains("0阶")), resTag + " V2 inspect must NOT show 0阶");
                    Check(joinedInspect.Contains("9阶") && joinedInspect.Contains("已觉醒"), resTag + " V2 inspect shows real rank 9阶 · 已觉醒");
                    Check(joinedInspect.Contains("屠龙破军") && joinedInspect.Contains("天雷震爆"), resTag + " V2 inspect shows mythic cards");
                    Check(joinedInspect.Contains("+62%") && joinedInspect.Contains("+34%"), resTag + " V2 inspect shows real atk/spd boosts");
                    Check(joinedInspect.Contains("单发"), resTag + " V2 inspect shows rc6 RoleBasePowerMul 单发");
                    Capture(scene, outDir, "04-v2-inspect-" + resTag);
                    var mEndInspect = typeof(EndlessStage).GetMethod("EndInspect", BindingFlags.Instance | BindingFlags.NonPublic);
                    mEndInspect.Invoke(stage, null);

                    // Task 3.15: 战绩/城破结算面板专属贡献列验收（必须显示真实 破将 X · 暴击 Y，严禁 命中 0）
                    s.EndlessBossDamage[d.Roster[0]] = 48600.0;
                    s.EndlessV2Crits[d.Roster[0]] = 23;
                    s.EndlessDamage[d.Roster[0]] = Math.Max(s.EndlessDamage[d.Roster[0]], 95000.0);
                    s.EndlessBossDamage[d.Roster[1]] = 12450.0;
                    s.EndlessV2Crits[d.Roster[1]] = 9;
                    s.EndlessDamage[d.Roster[1]] = Math.Max(s.EndlessDamage[d.Roster[1]], 62000.0);
                    mShow.Invoke(stage, new object[] { 5 });
                    var reportTexts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    string joinedReport = string.Join(" | ", reportTexts.ToArray());
                    Check(joinedReport.Contains("破将 4.9万 · 暴击 23"), resTag + " V2 report shows non-zero boss dmg & crits");
                    Check(!joinedReport.Contains("命中 0"), resTag + " V2 report must NOT contain 命中 0");
                    Capture(scene, outDir, "05-v2-report-" + resTag);
                    mShow.Invoke(stage, new object[] { 0 });

                    // 固定近距双将和支援兵，验证池对象重绑、叠放及预警。
                    var soldiers = typeof(EndlessStage).GetMethod("Soldiers", BindingFlags.Instance | BindingFlags.NonPublic);
                    foreach (var old in s.Enemies) old.Health = 0;
                    s.Enemies.Clear();
                    soldiers.Invoke(stage, new object[] { s.Time });
                    soldiers.Invoke(stage, new object[] { s.Time + .3f });
                    string[] squad = { "war_drummer", "standard_bearer", "siege_mauler", "armored_cavalry", "boss_lv_bu", "boss_dong_zhuo" };
                    for (int i = 0; i < squad.Length; i++)
                        s.Enemies.Add(new EnemyUnit { Id = 90000+i, Definition = EndlessV2Enemies.Get(squad[i]),
                            Health = 128600, MaxHealth = 219700, Position = new Point2(540+i*104, 560),
                            WarningUntil = i==4 ? s.Time+1.5f : 0, V2Shield = i==2 || i==5 ? 43000 : 0,
                            Progress = i==2 || i==3 ? .9f : .35f,
                            Rc7SkillName = i==4 ? "无双" : i==5 ? "暴敛" : "" });
                    soldiers.Invoke(stage, new object[] { s.Time + .4f });
                    var readouts = typeof(EndlessStage).GetMethod("UpdateRc7Readouts", BindingFlags.Instance | BindingFlags.NonPublic);
                    readouts.Invoke(stage, null);
                    Check(!scene.Root.GetComponentsInChildren<RectTransform>(true).Any(x =>
                        x.name.StartsWith("敌情名条_") || x.name == "军情预告底"), resTag + " 战场不再创建名条和军情框");
                    var pick = typeof(EndlessStage).GetMethod("TryRc8Focus", BindingFlags.Instance | BindingFlags.NonPublic);
                    Check(pick != null, resTag + " 直接集火入口");
                    Func<float,float,bool> focus = (x,y) => (bool)pick.Invoke(stage, new object[] { new Vector2(x,y) });
                    Check(focus(540, 524) && s.Rc7FocusEnemyId == 90000, resTag + " 支援兵本体可集火");
                    Check(!focus(748, 524), resTag + " 普通锤兵不抢集火");
                    Check(focus(956, 500) && s.Rc7FocusEnemyId == 90004, resTag + " 敌将本体切换集火");
                    Check(focus(1100, 610) && s.Rc7FocusEnemyId == 90005 &&
                        Mathf.Abs(s.Rc7FocusRemaining - 3) < .01f, resTag + " 分离血条可切换集火");
                    readouts.Invoke(stage, null);
                    Check(scene.Root.GetComponentsInChildren<Image>().Any(i => i.name == "集火标记" && i.enabled), resTag + " 集火脚圈可见");
                    Capture(scene, outDir, "06-v2-dual-" + resTag);
                    Check(focus(1060, 500) && s.Rc7FocusEnemyId == 0, resTag + " 再点本体取消集火");
                    stage.ReduceFlash = true;
                    readouts.Invoke(stage, null);
                    Check(scene.Root.GetComponentsInChildren<Text>().Any(x => x.text.Contains("无双") && x.text.Contains("1.5")), resTag + " 减闪仍保留蓄力预警");
                    Capture(scene, outDir, "06b-rc7-reduce-flash-" + resTag);
                    s.Enemies.First(e => e.Id == 90004).WarningUntil = 0;
                    var levy = s.Enemies.First(e => e.Id == 90005);
                    levy.WarningUntil = s.Time + 2.1f;
                    levy.Rc7HealStacks = 2;
                    readouts.Invoke(stage, null);
                    var ring = (Image)typeof(EndlessStage).GetField("rc7LevyRing", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    Check(ring.enabled && ring.rectTransform.sizeDelta == new Vector2(320, 320) &&
                        scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("回血 4%")), resTag + " 暴敛范围和累积回血在减闪时可见");
                    Capture(scene, outDir, "06c-rc7-levy-" + resTag);
                    stage.ReduceFlash = false;
                    var captTeach = typeof(BattleSession).GetProperty("Rc7TeachingCount").GetSetMethod(true);
                    captTeach.Invoke(s, new object[] { 1 });
                    mShow.Invoke(stage, new object[] { 13 });
                    Capture(scene, outDir, "08b-rc7-teaching-" + resTag);
                    var teach = scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "军议武将_" + d.Roster[1]);
                    Check(teach.image.sprite == Resources.Load<Sprite>(UiSkin.FrameDark9Slice) &&
                        teach.GetComponentsInChildren<Text>().Any(t => t.text.Contains("0/3")), resTag + " 传艺卡显示已学进度");
                    teach.onClick.Invoke();
                    Check(s.Rc7TeachingCount == 0 && d.V2.Heroes[d.Roster[1]].BasicCount == 1, resTag + " 传艺领取并显示立招");
                    var decision = typeof(BattleSession).GetProperty("Rc7DecisionWave").GetSetMethod(true);
                    foreach (int wave in new[] { 18, 30, 42, 48 })
                    {
                        if (wave == 48) typeof(BattleSession).GetProperty("Rc7Tactic").GetSetMethod(true).Invoke(s, new object[] { 2 });
                        decision.Invoke(s, new object[] { wave });
                        mShow.Invoke(stage, new object[] { 12 });
                        Capture(scene, outDir, "09-rc7-decision-" + wave + "-" + resTag);
                        Check(stage.Mode == 12 && s.State == BattleState.Paused, resTag + " 军议暂停 " + wave);
                        Check(!focus(956, 500) && s.Rc7FocusEnemyId == 0, resTag + " 军议禁止点击穿透");
                        var art = scene.Root.GetComponentsInChildren<Image>().Where(i => i.name == "军议插画").ToArray();
                        Check(art.Length == (wave == 18 || wave == 42 ? 2 : 3) &&
                            art.All(i => i.sprite != null && !i.raycastTarget && i.preserveAspect) &&
                            art.Select(i => i.sprite).Distinct().Count() == art.Length, resTag + " 军议插画去重 " + wave);
                        Check(art.All(i => Mathf.Abs(i.rectTransform.pivot.x - .5f) < .01f), resTag + " 军议方形徽章和横图均居中");
                        if (wave == 48) Check(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == "生效中" &&
                            t.GetComponentInParent<Button>().name == "军议战术_1"), resTag + " 已选战术角标");
                    }
                    decision.Invoke(s, new object[] { 0 });
                    mShow.Invoke(stage, new object[] { 0 });
                    typeof(BattleSession).GetProperty("CurrentWave").GetSetMethod(true).Invoke(s, new object[] { 7 });
                    typeof(BattleSession).GetField("rc7ForecastWave", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 8);
                    typeof(BattleSession).GetField("rc7Forecast", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, Rc7WaveKind.Cavalry);
                    readouts.Invoke(stage, null);
                    Check(!scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("铁骑绕袭")), resTag + " 无顶部军情预告");
                    Check(d.RulesVersion == 8 && d.CombatRevision == 10 && d.ConfigVersion == "v2.0-rc8", resTag + " 规则 8 rev10 生效");
                    Capture(scene, outDir, "10-rc7-forecast-" + resTag);
                    mTriggerSig.Invoke(stage, new object[] { new BattleEvent { Kind = "rc8_last_stand", CalloutText = "背水一战" } });
                    mTriggerSig.Invoke(stage, new object[] { new BattleEvent { Kind = "leak", Amount = 0 } });
                    readouts.Invoke(stage, null);
                    Check(scene.Root.GetComponentsInChildren<Text>().Any(t => t.enabled && t.text == "背水一战"), resTag + " 免伤不覆盖背水一战");
                    mTriggerSig.Invoke(stage, new object[] { new BattleEvent { Kind = "rc8_repair", Amount = 8, CalloutText = "城防 +8" } });
                    readouts.Invoke(stage, null);
                    Check(scene.Root.GetComponentsInChildren<Text>().Any(t => t.enabled && t.text.Contains("城防 +8")), resTag + " 清波回复反馈");
                    Capture(scene, outDir, "11-rc8-repair-" + resTag);
                    foreach (int hero in d.Roster) d.Awaken[hero] = 0;
                    decision.Invoke(s, new object[] { 42 });
                    mShow.Invoke(stage, new object[] { 12 });
                    var fallback = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "军议插画");
                    Check(fallback.sprite != null && Mathf.Abs(fallback.GetComponentInParent<Button>().GetComponent<RectTransform>()
                        .anchoredPosition.x + 230 - 960) < 1 && scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == "全军提速"),
                        resTag + " 无觉醒时全军提速居中");
                    Capture(scene, outDir, "12-rc8-fallback-" + resTag);
                    fallback.GetComponentInParent<Button>().onClick.Invoke();
                    Check(s.Rc7FinalChoice == 3 && stage.Mode == 0, resTag + " 单卡点击生效并返回战场");
                    Debug.Log(resTag + " maxHeroPostDisp=" + maxDisp.ToString("0.0") + "px vfxSprites=" + stage.V2LoadedReliefSpriteCount + " vfxAtlases=" + stage.V2LoadedReliefAtlasCount);
                }
            }
        }

        Debug.Log("EndlessV2 UI 三分辨率验收通过 passed=" + checksPassed + " -> " + outDir);
    }
}
