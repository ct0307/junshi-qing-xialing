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

    private static void CheckSpiritBounds(Image body, Image spirit, string label)
    {
        Rect frame = body.rectTransform.rect;
        Bounds fx = RectTransformUtility.CalculateRelativeRectTransformBounds(body.rectTransform,spirit.rectTransform);
        float margin = frame.width*.1f;
        Check(spirit.enabled && !spirit.raycastTarget && fx.size.x > 1 && fx.size.y > 1 &&
            fx.min.x >= frame.xMin-margin && fx.max.x <= frame.xMax+margin &&
            fx.max.y <= frame.yMax+margin && fx.min.y >= frame.yMin-.1f,
            label+" 贴身范围 "+frame+" / "+fx);
    }

    internal static void SetResolutionAndFit(UiRefinementChecks.Scene scene, int w, int h)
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

    // 立绘可以横持武器，底线、卡边和定位签仍要留出间距。
    private static void CheckOfficerCard(Button card)
    {
        var pose = card.GetComponentsInChildren<Image>().Single(x => x.name == "武将造型");
        var stage = card.GetComponentsInChildren<RawImage>().Single(x => x.name == "临水窗");
        var body = pose.rectTransform;
        var badge = card.GetComponentsInChildren<Image>().Single(x => x.name.StartsWith("定位标签_")).rectTransform;
        var panel = stage.rectTransform;
        float top = -body.anchoredPosition.y, width = body.rect.width;
        Check(pose.preserveAspect && !pose.raycastTarget && !stage.raycastTarget &&
            Mathf.Abs(width / body.rect.height - pose.sprite.rect.width / pose.sprite.rect.height) < .001f &&
            Mathf.Abs(top + body.rect.height - 254) < .01f &&
            top >= -badge.anchoredPosition.y + badge.rect.height + 3 &&
            body.anchoredPosition.x > panel.anchoredPosition.x &&
            body.anchoredPosition.x + width < panel.anchoredPosition.x + panel.rect.width, card.name + " 立绘越界或悬空");
        foreach (var label in card.GetComponentsInChildren<Text>())
        {
            if (string.IsNullOrEmpty(label.text)) continue;
            Check(label.preferredHeight <= label.rectTransform.rect.height + 1,
                card.name + " 截字 " + label.text + " 需要 " + label.preferredHeight + " 实际 " + label.rectTransform.rect.height);
        }
    }

    private static void CheckBossClearance(UiRefinementChecks.Scene scene, BattleSession sim)
    {
        var bar = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "首领血槽");
        var anchor = ((RectTransform)bar.transform.parent).anchoredPosition;
        var plate = new Rect(anchor.x, -anchor.y, 176, 62);
        foreach (var hero in sim.Heroes)
            Check(!plate.Overlaps(new Rect(hero.Position.X - 105, hero.Position.Y - 190, 210, 212)),
                "桥头首领名签和血条侵入守将查阅区 " + hero.Definition.Name);
    }

    private static void CheckFundsHint(UiRefinementChecks.Scene scene, EndlessStage stage)
    {
        var d = stage.Session.Endless;
        int original = d.Funds;
        var setFunds = typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true);
        var refresh = typeof(EndlessStage).GetMethod("RefreshHud", BindingFlags.Instance | BindingFlags.NonPublic);
        var guidance = (Text)typeof(EndlessStage).GetField("guidance", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
        var vacant = scene.Root.GetComponentsInChildren<Button>().Single(b => b.name == "将印_1");
        var hintInk = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "军功提示衬墨");
        var reportInk = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "出阵消息衬墨");
        var footer = scene.Root.GetComponentsInChildren<Image>().Single(i => i.name == "夜战底栏衬底");
        var report = (Text)typeof(EndlessStage).GetField("report", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
        Check(!hintInk.raycastTarget && !reportInk.raycastTarget && !footer.raycastTarget, "出阵消息和底栏衬墨应穿透点击");
        Check(reportInk.enabled && reportInk.rectTransform.rect.width >= report.preferredWidth &&
            reportInk.color.a == report.color.a, "出阵消息按文字宽度衬墨并同步显隐");
        Check(-guidance.rectTransform.anchoredPosition.y + guidance.rectTransform.rect.height <= -footer.rectTransform.anchoredPosition.y &&
            -report.rectTransform.anchoredPosition.y + report.rectTransform.rect.height <= -guidance.rectTransform.anchoredPosition.y + 2,
            "出阵消息、军功提示及底栏铜线需错开");
        foreach (int amount in new[] { 99, 100, original })
        {
            setFunds.Invoke(d, new object[] { amount });
            refresh.Invoke(stage, null);
            bool ready = amount >= d.Price;
            Check(ready ? guidance.text == "" : guidance.text.Contains("还差 " + (d.Price - amount) + " 军功"),
                "召集和研习同价时实时显示军功缺口 " + amount);
            Check(hintInk.enabled == !ready && (ready || hintInk.rectTransform.rect.width > guidance.preferredWidth),
                "军功提示衬墨与文字同步 " + amount);
            var plus = vacant.GetComponentsInChildren<Image>().Single(i => i.name == "空位加号竖笔");
            Check(vacant.IsInteractable() == ready && plus.enabled == ready, "空位加号和实际可召集状态一致 " + amount);
        }
    }

    public static void Run()
    {
        checksPassed = 0;
        var enemies = new HashSet<string>();
        for (int wave = 1; wave <= 60; wave++)
            foreach (var group in BattleSession.BuildV2Wave(wave, EndlessDraft.V2CombatRevision).Groups)
                if (enemies.Add(group.EnemyId))
                {
                    var path = EndlessV2Enemies.Get(group.EnemyId).SpriteId;
                    Check(Resources.Load<Sprite>(path) != null, "缺少敌军图 " + path);
                }
        Check(enemies.Count == 28, "14 将与 14 兵");
        var asset = Resources.Load<TextAsset>("Game/database-meta");
        if (asset == null) throw new InvalidOperationException("缺少 database-meta.json");
        var db = JsonUtility.FromJson<GameDatabase>(asset.text);

        string outDir = UiCheckOutput.Prepare("endless-v2");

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
                var trialUi = new UiFactory();
                using (var valley = new EndlessStage(trialUi, scene.Root, db, store))
                {
                    var originalRoad = db.FindLevel("huangjin").Routes[0].Points;
                    var first = originalRoad[0];
                    scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "演练试招").onClick.Invoke();
                    scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "叠峡回澜").onClick.Invoke();
                    var sim = valley.Session;
                    for (int t = 0; t < 10; t++) valley.Step(1f / 30f);
                    Check(sim.Heroes.Count == 5 && sim.Enemies.Count > 0 && sim.CurrentWave == 6, "叠峡五将迎敌 " + sim.CurrentWave + " 波 " + sim.Enemies.Count + " 兵");
                    Check(sim.Heroes.All(h => h.Position.X == sim.PostPosition(h.SlotId - 1).X), "叠峡站位");
                    Check(sim.Enemies.All(e => sim.SoldierPositionAt(e, 0).X < 260 && sim.SoldierPositionAt(e, 10000).X > 1600), "叠峡单路");
                    Check(originalRoad[0].X == first.X && db.FindLevel("huangjin").Routes[0].Points == originalRoad, "演练不得改动黄巾原关");
                    Capture(scene, outDir, "00-diexia-" + resTag);
                    for (int t = 0; t < 192; t++) valley.Step(1f / 30f);
                    Check(sim.CurrentWave == 6 && sim.Enemies.Any(e => BattleSession.RouteDistanceOf(e) > 600), "叠峡桥上行军");
                    Capture(scene, outDir, "00-diexia-bridge-" + resTag);
                }
                Check(kv.Count == 0, "叠峡试玩不得写入正式存档");
                trialUi.ReleaseArt();
                bool touchHints = ri == 0;
                using (var trial = new EndlessStage(new UiFactory(touchHints), scene.Root, db, store))
                {
                    Func<string, Button> key = name => scene.Root.GetComponentsInChildren<Button>()
                        .First(b => b.name == name && b.interactable);
                    if (ri == 0) Capture(scene, outDir, "00-guijin-lobby-" + resTag);
                    key("演练试招").onClick.Invoke();
                    key("归津夜战").onClick.Invoke();
                    var sim = trial.Session;
                    Check(sim.CurrentWave == 6 && sim.CastleHealth == 30 && sim.Endless.Roster.SequenceEqual(new[] {0, 1, 3}),
                        "归津夜战三将开局 " + resTag);
                    for (int t = 0; t < 8; t++) trial.Step(1f / 30f);
                    Check(sim.Enemies.Count > 0 && sim.Endless.Funds >= sim.Endless.StudyPrice, "归津迎敌与研习");
                    var visibleTroops = scene.Root.GetComponentsInChildren<Image>().Where(x => x.name == "兵" && x.enabled).ToArray();
                    Check(visibleTroops.Length > 0 && visibleTroops.All(x => x.rectTransform.sizeDelta.y >= 82),
                        resTag + " 归津小兵显示高度下限");
                    Capture(scene, outDir, "00-guijin-" + resTag);
                    key("同步").onClick.Invoke();
                    Check(trial.V2SpeedFactor == 1.5f, "归津变速");
                    key("暂停").onClick.Invoke();
                    Text pauseHelp = scene.Root.GetComponentsInChildren<Text>().Single(t => t.name == "暂停说明");
                    UiTypographyChecks.Check(pauseHelp, "归津暂停说明", true);
                    Check(pauseHelp.text.Contains("不保存进度") && (touchHints
                        ? pauseHelp.text.Contains("点军令集火") && !pauseHelp.text.Contains("空格") && !pauseHelp.text.Contains("Q ")
                        : pauseHelp.text.Contains("Q 召集") && pauseHelp.text.Contains("R 军令") && pauseHelp.text.Contains("空格")),
                        "归津暂停说明应匹配输入设备 " + resTag);
                    if (ri == 0) Capture(scene, outDir, "00-guijin-pause-" + resTag);
                    float before = sim.Time;
                    trial.Step(.2f);
                    Check(sim.Time == before, "归津暂停");
                    key("继续守关").onClick.Invoke();
                    key("军令").onClick.Invoke();
                    for (int t = 0; t < 340 && sim.Rc7FocusEnemyId == 0; t++) trial.Step(1f / 30f);
                    Check(sim.Rc7FocusEnemyId != 0 && sim.Rc7FocusRemaining > 0, "军令集火");
                    for (int t = 0; t < 30; t++) trial.Step(1f / 30f);
                    var timer = key("军令").GetComponentsInChildren<Image>().Single(x => x.name == "集火余时");
                    Check(!timer.raycastTarget && timer.fillMethod == Image.FillMethod.Radial360 &&
                        Mathf.Abs(timer.fillAmount * 3f - sim.Rc7FocusRemaining) < .06f, resTag + " 军令金环同步集火剩余时间");
                    Capture(scene, outDir, "00-guijin-order-" + resTag);
                    for (int t = 0; t < 55; t++) trial.Step(1f / 30f);
                    Check(sim.Time > before && kv.Count == 0, "继续守关且不覆盖正式数据");
                    Capture(scene, outDir, "00-guijin-action-" + resTag);
                    key("强化").onClick.Invoke();
                    Check(scene.Root.GetComponentsInChildren<Text>().Any(x => x.text.Contains("研习")), "归津可进入研习");
                    trial.Back();
                    key("战绩").onClick.Invoke();
                    Check(trial.Mode == 5, "归津战绩");
                    trial.Back();
                    var heroes = (Image[])typeof(EndlessStage).GetField("officers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(trial);
                    Sprite first = heroes[0].sprite, second = heroes[1].sprite;
                    int attacks = trial.ActionEventCount;
                    bool fixedPose = true, changed = false;
                    for (int t = 0; ri == 0 && t < 2400 && sim.CurrentWave == 6 && trial.Mode == 0; t++)
                    {
                        trial.Step(1f / 30f);
                        changed |= heroes[1].sprite != second;
                        fixedPose &= heroes[0].sprite == first && heroes[1].sprite.texture == second.texture &&
                            heroes[0].rectTransform.localScale == Vector3.one && Mathf.Abs(heroes[1].rectTransform.localScale.x) == 1 && heroes[1].rectTransform.localScale.y == 1 &&
                            heroes[0].rectTransform.localRotation == Quaternion.identity && heroes[1].rectTransform.localRotation == Quaternion.identity;
                        if (t == 75)
                        {
                            CheckBossClearance(scene, sim);
                            Capture(scene, outDir, "00-guijin-crowd-" + resTag);
                        }
                    }
                    Check(ri != 0 || (fixedPose && changed && trial.ActionEventCount > attacks), "关羽稳守、赵云换姿且无旋转缩放");
                    Check(kv.Count == 0 && (ri != 0 || sim.CurrentWave > 6 || sim.Rc7DecisionWave == 6), "跨波不写正式存档");
                }
                if (ri == 0)
                {
                    var seenBodies = new HashSet<Sprite>();
                    foreach (int hero in new[] { 0,1,5,7, 3,4,6,8, 2,9,10,12, 11,13,14 })
                    for (int route = 1; route <= 2; route++)
                    using (var practice = new EndlessStage(new UiFactory(), scene.Root, db, store))
                    {
                        Func<string, Button> pick = name => scene.Root.GetComponentsInChildren<Button>()
                            .First(b => b.name == name && b.interactable);
                        pick("演练试招").onClick.Invoke();
                        pick("觉醒试招").onClick.Invoke();
                        if (hero == 1 && route == 1) Capture(scene, outDir, "practice-open");
                        int groupId = hero == 3 || hero == 4 || hero == 6 || hero == 8 ? 1 :
                            hero == 2 || hero == 9 || hero == 10 || hero == 12 ? 2 :
                            hero == 11 || hero == 13 || hero == 14 ? 3 : 0;
                        bool branch = groupId != 0;
                        if (branch) pick("试招分组_" + groupId).onClick.Invoke();
                        if (route == 1 && (hero == 3 || hero == 2 || hero == 11)) Capture(scene,outDir,"trial-group-" + groupId);
                        var recruit = pick("招募_" + hero);
                        if (route == 1) CheckOfficerCard(recruit);
                        recruit.onClick.Invoke();
                        Check(practice.Mode == 3 && practice.Session.CurrentWave == 6 && practice.Session.Enemies.Count >= 5 && practice.Session.Endless.Pending == hero, "试招直接选路");
                        if (hero == 1)
                            Check(pick("觉醒_2").GetComponentsInChildren<Image>().Any(x => x.name == "白马虚影预览" &&
                                x.sprite && x.sprite.texture.name == "WhiteSteed" && x.color.a < .9f && !x.raycastTarget),"乙路马影预览");
                        if (hero != 0)
                        {
                            var cardArt = pick("觉醒_" + route).GetComponentsInChildren<Image>();
                            var preview = cardArt.Single(x => x.name == "武将造型");
                            CheckSpiritBounds(preview,cardArt.Single(x => x.name == "归津魂纹"),"选路魂纹");
                            if (hero == 1 && route == 2)
                                CheckSpiritBounds(preview,cardArt.Single(x => x.name == "白马虚影预览"),"选路马影");
                        }
                        if (route == 1) Capture(scene, outDir, "practice-" + hero + "-pick");
                        pick("觉醒_" + route).onClick.Invoke();
                        Check(practice.Mode == 0 && practice.Session.Endless.Awaken[hero] == route, "试招确认");
                        var portrait = scene.Root.GetComponentsInChildren<Image>().First(x => x.name == "守将_" + hero);
                        if (hero == 0)
                        {
                            Sprite original = portrait.sprite;
                            Check(original.texture.name == "GuanAscended" && seenBodies.Add(original),"关羽独立觉醒造型");
                            var dragon = scene.Root.GetComponentsInChildren<Image>().Single(x => x.name == "归津魂纹");
                            bool cut = false, feedback = false;
                            float peak = 0;
                            Vector2 foot = Vector2.zero;
                            for (int t = 0; t < 65; t++)
                            {
                                if (t == 60) practice.ReduceFlash = true;
                                practice.Step(1f/30f);
                                if (t == 0) foot = portrait.rectTransform.anchoredPosition;
                                Check(portrait.sprite == original && portrait.rectTransform.localScale == Vector3.one &&
                                    portrait.rectTransform.localRotation == Quaternion.identity &&
                                    Vector2.Distance(foot,portrait.rectTransform.anchoredPosition)<.01f,"关羽原地守阵");
                                Check(dragon.enabled && !dragon.raycastTarget && dragon.sprite.texture.name == "GuanDragon" &&
                                    (dragon.sprite.rect.width > dragon.sprite.rect.height*2) == (route == 1),"青龙形态与路线相符");
                                CheckSpiritBounds(portrait,dragon,"关羽龙影");
                                peak = Mathf.Max(peak,dragon.color.a);
                                if (t > 12 && t < 28 && !cut)
                                    cut = scene.Root.GetComponentsInChildren<Image>().Any(x => x.enabled && x.sprite &&
                                        x.sprite.texture.name == "GuanDragon" && x.sprite.rect.xMin > 600 &&
                                        (x.sprite.rect.yMin > 200) == (route == 1));
                                feedback |= practice.V2ActiveDamageNumbers > 0;
                                if (t == 5 || t == 14 || t == 16 || t == 18 || t == 20 || t == 22 || t == 26 || t == 39 || t == 62)
                                    Capture(scene,outDir,"practice-0-" + route + "-" + t);
                            }
                            Check(cut && feedback && peak > .8f && dragon.color.a < .5f && kv.Count == 0,"关羽刀光、伤害、减闪和存档隔离");
                            continue;
                        }
                        bool pursuit = hero == 1 && route == 2;
                        Check(portrait.sprite.texture.name == (branch ? "Step" + hero : pursuit ? "ZhaoWhiteRobe" : hero == 1 ? "StepZhao" : hero == 5 ? "StepHuang" : "StepDian") && seenBodies.Add(portrait.sprite), "独立觉醒造型");
                        var phases = new HashSet<Sprite> { portrait.sprite };
                        var spirit = scene.Root.GetComponentsInChildren<Image>().Single(x => x.name == "归津魂纹");
                        var spiritLayer = spirit.transform.parent;
                        Check(spiritLayer.GetSiblingIndex() < spiritLayer.parent.Find("敌军层").GetSiblingIndex() &&
                            spiritLayer.GetSiblingIndex() < spiritLayer.parent.Find("武将层").GetSiblingIndex(),"魂纹在兵将后方");
                        var mount = scene.Root.GetComponentsInChildren<Image>().FirstOrDefault(x => x.name == "白马虚影");
                        float idleAlpha = 0, peakAlpha = 0;
                        if (pursuit)
                        {
                            Check(mount && !mount.raycastTarget && mount.sprite && mount.sprite.texture.name == "WhiteSteed" &&
                                mount.sprite.rect.width > mount.sprite.rect.height,"横向马影不拦截交互");
                            var horseLayer = mount.transform.parent;
                            Check(horseLayer.GetSiblingIndex() < horseLayer.parent.Find("敌军层").GetSiblingIndex() &&
                                horseLayer.GetSiblingIndex() < horseLayer.parent.Find("武将层").GetSiblingIndex(),"白马在兵将后方");
                        }
                        bool jiangdong = hero == 11 || hero == 13 || hero == 14;
                        Sprite releasePose = null;
                        bool launched = false;
                        int windup = -1, flight = -1, damage = -1;
                        Vector2 anchor = portrait.rectTransform.anchoredPosition;
                        float drift = 0;
                        for (int t = 0; t < 145; t++)
                        {
                            if (t == 115) practice.ReduceFlash = true;
                            practice.Step(1f / 30f);
                            CheckSpiritBounds(portrait,spirit,"武将 "+hero+" 路线 "+route+" 帧 "+t);
                            if (pursuit) CheckSpiritBounds(portrait,mount,"白马虚影 "+t);
                            if (t >= 115) Check(spirit.color.a <= .45f,"减闪时魂纹保持低亮度");
                            phases.Add(portrait.sprite);
                            if (pursuit)
                            {
                                if (t == 5) idleAlpha = mount.color.a;
                                if (t == 19) peakAlpha = mount.color.a;
                                if (t == 38) Check(mount.enabled && Mathf.Abs(mount.color.a-idleAlpha)<.01f,"马影回淡");
                            }
                            else if (mount && t == 19) Check(!mount.enabled,"其余路线不召白马");
                            if (phases.Count > 1 && windup < 0) windup = t;
                            if (practice.V2ActiveDamageNumbers > 0 && damage < 0) damage = t;
                            drift = Mathf.Max(drift, Vector2.Distance(anchor,portrait.rectTransform.anchoredPosition));
                            if (!launched && t < 40)
                                launched = branch ? practice.TrialProjectileVisible(hero,route) : scene.Root.GetComponentsInChildren<Image>().Any(x => x.enabled && x.sprite &&
                                    (pursuit ? x.sprite.texture.name == "ZhaoPursuitFX" &&
                                        x.sprite.rect.yMin > x.sprite.texture.height*.6f : x.sprite.texture.name == "AwakenArms"));
                            if (launched && flight < 0)
                            {
                                flight = t;
                                releasePose = portrait.sprite;
                            }
                            if (jiangdong && damage == t)
                                Check(releasePose == portrait.sprite && phases.Count == 3,
                                    "首次命中前不可提前收势 " + hero + "/" + route);
                            if (pursuit && t == 38) Capture(scene,outDir,"white-steed-rest");
                            bool keyPose = t == 8 || t == 16 || t == 20 || t == 26;
                            if (keyPose || (jiangdong && (t == 11 || t == flight || t == damage || t == 21 || t == 24)) ||
                                (!branch && (t == 11 || t == 13 || t == 18 || t == 22 || t == 30 || t == 97)))
                                Capture(scene, outDir, "practice-" + hero + "-" + route + "-" + t);
                        }
                        string report = hero + "/" + route + " 蓄力、出手、跳字帧 " + windup + "/" + flight + "/" + damage + " 脚底偏移 " + drift;
                        Debug.Log(report);
                        Check(windup >= 0 && windup < flight && flight < damage && drift < .1f,report);
                        Check(launched && phases.Count == 4, "四姿与觉醒弹道 " + hero + "/" + route + " " + phases.Count + "/" + launched);
                        if (pursuit)
                        {
                            Check(idleAlpha > .3f && peakAlpha > idleAlpha+.2f && peakAlpha < .9f,"马影半透明且随连刺增强");
                            Check(phases.All(x => x.texture.name == "ZhaoWhiteRobe"),"赵云追击四姿同一造型");
                            Check(scene.Root.GetComponentsInChildren<Image>().Any(x => x.enabled && x.sprite &&
                                x.sprite.texture.name == "ZhaoWhiteRobe" && x.sprite.rect.width == x.sprite.rect.height),
                                "赵云追击头像");
                        }
                        Check(kv.Count == 0 && scene.Root.GetComponentsInChildren<Image>()
                            .Any(x => x.name == "归津魂纹" && x.enabled && x.sprite.texture.name == (branch ? "BranchArts" : pursuit ? "ZhaoPursuitFX" : "AwakenCrests")), "试招独立魂纹与存档隔离");
                    }
                }
                // 只在验收场景中指定外观，检查五将同场以及减闪时的遮挡。
                if (ri == 0)
                using (var group = new EndlessStage(new UiFactory(), scene.Root, db, store))
                {
                    scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "演练试招").onClick.Invoke();
                    scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "归津夜战").onClick.Invoke();
                    var team = group.Session.Endless;
                    typeof(EndlessDraft).GetProperty("Funds").GetSetMethod(true).Invoke(team, new object[] { 5000 });
                    var spawn = typeof(EndlessStage).GetMethod("SpawnHero", BindingFlags.Instance | BindingFlags.NonPublic);
                    foreach (int add in new[] { 5,7 })
                    {
                        if (!team.Opening.Contains(add)) team.Opening[0] = add;
                        Check(group.Session.HireEndlessChoice(add,team.Roster.Count),"归津演示补齐 " + add);
                        spawn.Invoke(group,new object[] { add });
                    }
                    team.Awaken[0]=1; team.Awaken[1]=2; team.Awaken[5]=2; team.Awaken[7]=2;
                    for (int t = 0; t < 64; t++)
                    {
                        if (t == 32) group.ReduceFlash = true;
                        group.Step(1f/30f);
                        if (t == 26 || t == 56) Capture(scene,outDir,"five-heroes-"+t);
                    }
                    // 验收专用换位，沿用实际的五个脚点。只触发随行演出，不向战斗层伪造命中。
                    var units = group.Session.Heroes;
                    var startHorse = typeof(EndlessStage).GetMethod("StartSteed", BindingFlags.Instance | BindingFlags.NonPublic);
                    var horse = scene.Root.GetComponentsInChildren<Image>().Single(x => x.name == "白马虚影");
                    int zhao = team.Roster.IndexOf(1);
                    for (int seat = 0; seat < 5; seat++)
                    {
                        Point2 old = units[zhao].Position;
                        units[zhao].Position = units[seat].Position;
                        units[seat].Position = old;
                        Point2 point = units[zhao].Position;
                        group.ReduceFlash = seat == 4;
                        startHorse.Invoke(group,null);
                        for (int tick = 0; tick < 10; tick++) group.Step(1f/30f);
                        Check(horse.enabled && horse.color.a < .9f &&
                            (group.ReduceFlash ? horse.color.a > .5f && horse.color.a < .6f : horse.color.a > .77f),
                            "白马虚影与减闪阵位 " + seat);
                        Vector2 xy = horse.rectTransform.anchoredPosition;
                        Vector2 size = horse.rectTransform.sizeDelta;
                        Rect bounds = new Rect(xy.x-size.x/2,-xy.y-size.y/2,size.x,size.y);
                        CheckSpiritBounds(scene.Root.GetComponentsInChildren<Image>().Single(x => x.name == "守将_1"),
                            horse,"白马换位 "+seat);
                        Check(bounds.yMin > 68 && bounds.yMax < point.Y && Mathf.Abs(xy.x-point.X) < 70,"马影在肩后 " + seat);
                        for (int j = 0; j < 5; j++)
                        {
                            if (j == zhao) continue;
                            Point2 other = units[j].Position;
                            Check(!bounds.Overlaps(new Rect(other.X-100,other.Y-190,200,190)),"白马避开守将 " + seat + "/" + j);
                        }
                        Capture(scene,outDir,"white-steed-seat-" + seat);
                        units[seat].Position = point;
                        units[zhao].Position = old;
                    }
                    Check(kv.Count == 0,"五将展示不写入正式存档");
                }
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
                    Check(s.IsDiexia && s.Heroes.Count == 0 && s.CurrentWave == 0, "叠峡正式开局应待选将");
                    Check(scene.Root.GetComponentsInChildren<Image>().Any(x => x.sprite && x.sprite.texture.name == "Diexia"), "正式新局地图");
                    Check(!scene.Root.GetComponentsInChildren<Image>().Any(x => x.name.StartsWith("归津阵台_")), "原画石台不能重复绘制");
                    Check(d.Opening.Count == 3 && d.Guests.Count == 15, resTag + " rc6 full 15 hero pool open");
                    Check(stage.V2LoadedSignatureSpriteCount == 45, resTag + " Guijin VFX sliced 15x3=45 sprites, got " + stage.V2LoadedSignatureSpriteCount);

                    // 新局必须走归津图集。旧版敌军素材存在性仍在本套检查开头单独验证。
                    var mLook = typeof(EndlessStage).GetMethod("Look", BindingFlags.Instance | BindingFlags.NonPublic);
                    var nightArmy = (Dictionary<string, Sprite>)typeof(EndlessStage).GetField("nightEnemies",
                        BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
                    Check(enemies.SetEquals(nightArmy.Keys) && nightArmy.Values.Distinct().Count() == 28 &&
                        nightArmy.Values.All(x => x != null), resTag + " 归津 14 敌将和 14 兵种对应独立图块");
                    var rosterArt = new List<Sprite>();
                    var effects = new HashSet<Sprite>();
                    for (int th = 0; th < EndlessRoster.MaxPool; th++)
                    {
                        Sprite sp0 = (Sprite)mLook.Invoke(stage, new object[] { th, 0 });
                        string expected = th == 1 ? "StepZhao" : th == 5 ? "StepHuang" : th == 7 ? "StepDian" : th == 0 ? "Trio" : "Step" + th;
                        Check(sp0 && sp0.texture.name == expected && !rosterArt.Contains(sp0), "归津武将图 " + th);
                        rosterArt.Add(sp0);
                        for (int k = 0; k < 3; k++)
                        {
                            Sprite fx = stage.LoadV2SignatureSprite(th, k);
                            Check(fx && fx.texture.name == (k == 0 ? "Bolts" : k == 1 ? "Sparks" : "Spirits") &&
                                effects.Add(fx), resTag + " 归津专属技能图 " + th + "/" + k);
                            var shown = (Sprite)mLook.Invoke(stage, new object[] { th, k });
                            bool separate = k > 0;
                            Check(separate ? shown && shown.texture.name == (th == 0 ? "GuanAscended" : th == 1 && k == 2 ? "ZhaoWhiteRobe" : expected) && shown != sp0 : shown == sp0,
                                "归津觉醒造型 " + th + "/" + k);
                        }
                    }
                    if (ri == 0)
                    {
                        var factory = new UiFactory();
                        var board = factory.Rect(scene.Root, "归津图集验收", 0, 0, 1920, 1080);
                        factory.Picture(board, "Game/Guijin/Pavilion", 0, 0, 1920, 1080);
                        factory.Box(board, "夜色", 0, 0, 1920, 1080, new Color(.01f,.035f,.07f,.52f), false);
                        for (int id = 0; id < rosterArt.Count; id++)
                        {
                            float x = 90 + (id % 5) * 355, y = 46 + (id / 5) * 332;
                            var hero = factory.Box(board, "将", x, y, 220, 264, Color.white, false);
                            hero.sprite = rosterArt[id]; hero.preserveAspect = true;
                            factory.Label(board, EndlessRoster.Get(id).Name, x, y + 256, 220, 46, 26, UiFactory.Hex("FCD89D"), TextAnchor.MiddleCenter);
                            for (int k = 0; k < 3; k++)
                            {
                                var mark = factory.Box(board, "技", x + 226, y + 6 + k * 86, 86, 82, Color.white, false);
                                mark.sprite = stage.LoadV2SignatureSprite(id,k); mark.preserveAspect = true;
                            }
                        }
                        Capture(scene, outDir, "00-guijin-roster-" + resTag);
                        UnityEngine.Object.DestroyImmediate(board.gameObject);
                        var enemyBoard = factory.Rect(scene.Root, "归津敌军验收", 0, 0, 1920, 1080);
                        factory.Picture(enemyBoard, "Game/Guijin/Pavilion", 0, 0, 1920, 1080);
                        factory.Box(enemyBoard, "夜色", 0, 0, 1920, 1080, new Color(.01f,.035f,.07f,.6f), false);
                        int slotIndex = 0;
                        foreach (string id in nightArmy.Keys.OrderBy(id => EndlessV2Enemies.Get(id).IsBoss).ThenBy(id => id, StringComparer.Ordinal))
                        {
                            float x = 80 + (slotIndex % 7) * 254, y = 28 + (slotIndex / 7) * 260;
                            var icon = factory.Box(enemyBoard, id, x, y, 230, 202, Color.white, false);
                            icon.sprite = nightArmy[id];
                            icon.preserveAspect = true;
                            factory.Label(enemyBoard, EndlessV2Enemies.Get(id).Name, x, y + 200, 230, 42, 24,
                                UiFactory.Hex("FCD89D"), TextAnchor.MiddleCenter);
                            slotIndex++;
                        }
                        Capture(scene, outDir, "00-guijin-enemies-" + resTag);
                        UnityEngine.Object.DestroyImmediate(enemyBoard.gameObject);
                    }

                    // 定位标签渲染校验（开局招募三选一）
                    var openingTexts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    Check(openingTexts.Any(t => t.Contains("【破将强】") || t.Contains("【清兵强】") || t.Contains("【全能双修】")), resTag + " specialty badge visible on opening cards");

                    foreach (int candidate in d.Opening)
                        Check(openingTexts.Any(txt => txt.Contains(EndlessV2Defs.V2RecruitAdvice[candidate]) &&
                            txt.Contains(candidate == 5 ? "重箭威力提升，最多命中 5 人" : EndlessV2Defs.BasicSkills[candidate][0].PlainDesc)), resTag + " 首将出手与实际赠招 " + candidate);

                    // Task 1.9: 飘字武将色系归属断言
                    Check(EndlessStage.V2HeroDamageTint(0) == UiFactory.Hex("B8F6DC"), resTag + " guan yu tint");
                    Check(EndlessStage.V2HeroDamageTint(5) == UiFactory.Hex("FFE7A8"), resTag + " huang zhong tint");
                    Check(EndlessStage.V2HeroDamageTint(2) == UiFactory.Hex("FFC49B"), resTag + " zhou yu tint");

                    foreach (var recruit in scene.Root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("招募_")))
                        CheckOfficerCard(recruit);
                    Capture(scene, outDir, "01-v2-opening-" + resTag);

                    // 招募首将并验证余 40 军功与短按聚焦不暂停
                    int h0 = d.Opening[0];
                    mPick.Invoke(stage, new object[] { h0 });
                    Check(stage.Mode == 0 && s.State == BattleState.Running, resTag + " after pick running");
                    Check(d.Funds == 40, resTag + " funds == 40 after first hero");
                    CheckFundsHint(scene, stage);
                    // 单将开局留在加资之前，和五将演示分别取证。
                    if (rw == 2400) Capture(scene, outDir, "02-v2-first-" + resTag);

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
                    int priorPaid = d.V2.Heroes[h0].Rc7PaidCards;
                    d.V2.Heroes[h0].Rc7PaidCards = 2;
                    mShow.Invoke(stage, new object[] { 2 });
                    var texts = scene.Root.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                    Check(texts.Any(t => t.Contains("军帐")), resTag + " shop tier visible");
                    Check(texts.Any(t => t.Contains("58.0%") && t.Contains("30.0%") && t.Contains("10.0%") && t.Contains("2.0%")), resTag + " rc4 flat tier 1 probability text visible");
                    Check(texts.Any(t => t.Contains("距珍贵还差")), resTag + " pity gold text visible");
                    Check(texts.Any(t => t.Contains("距绝世还差")), resTag + " pity red text visible");
                    Check(texts.Any(t => t.Contains("立招")), resTag + " basic skill badge visible");
                    Check(texts.Any(t => t.Contains("已锁")), resTag + " locked badge visible");
                    Capture(scene, outDir, "02-v2-upgrade-panel-" + resTag);
                    Check(texts.Contains("推荐"), resTag + " 首将购满两张时提示立将");
                    mShow.Invoke(stage, new object[] { 2 });
                    Check(!scene.Root.GetComponentsInChildren<Text>().Any(t => t.name == "立将提示"), resTag + " 立将提示仅一次");
                    d.V2.Heroes[h0].Rc7PaidCards = priorPaid;
                    Check(texts.Contains("立为主将"), resTag + " 研习内可立主将");
                    Check(texts.Any(t => t.Contains("免费指定") && t.Contains("协力")), resTag + " 立将前置说明");
                    Check(scene.Root.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("研习聚焦_")) == 5, resTag + " 五席均可聚焦");
                    scene.Root.GetComponentsInChildren<Text>().Single(t => t.text == "立为主将").GetComponentInParent<Button>().onClick.Invoke();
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
                    for (int k = d.V2.Heroes[d.Roster[0]].BasicCount; k < 3; k++)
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
                            Point2 post = s.PostPosition(seat);
                            Vector2 homeUi = new Vector2(post.X, -post.Y);
                            float dist = Vector2.Distance(officersArr[hh].rectTransform.anchoredPosition, homeUi);
                            if (dist > maxDisp) maxDisp = dist;
                            Check(dist <= 1.25f, resTag + " hero " + hh + " drifted from post: " + dist);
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
                        stage.SpawnV2DamageNumber(new Vector2(620 + (i % 6) * 110, 460 + (i % 3) * 32), 90 + i * 15, 0, false, new[] { 0, 5, 2 }[i % 3]);
                    Check(stage.V2ActiveDamageNumbers == 32, resTag + " damage pool capped at 32");
                    // Task 3.1: 演示四级脚底光环升格（青/紫/金/赤金双环）与毛笔书法喊招条（冷却+同屏上限2+优先级门控）
                    d.V2.Heroes[d.Roster[0]].QualityBuyCount = 2;   // 0 级 青
                    d.V2.Heroes[d.Roster[1]].QualityBuyCount = 6;   // 1 级 紫
                    d.V2.Heroes[d.Roster[2]].QualityBuyCount = 14;  // 2 级 鎏金旋转
                    d.V2.Heroes[d.Roster[3]].QualityBuyCount = 22;  // 3 级 赤金双环
                    d.V2.Heroes[d.Roster[3]].MythicCount = 1;
                    Check(d.V2.Heroes[d.Roster[3]].VisualEffectScale <= 1.181f, resTag + " VisualEffectScale capped <= 1.18f, got " + d.V2.Heroes[d.Roster[3]].VisualEffectScale);
                    for (int t = 0; t < 4; t++) stage.Step(1f / 30f);
                    Check(stage.SpawnV2Callout(d.Roster[0], EndlessRoster.Get(d.Roster[0]).Ultimates[0] + "！", 80, true), resTag + " callout 1 spawned");
                    Check(!stage.SpawnV2Callout(d.Roster[0], "重复喊招", 80, false), resTag + " callout per-hero 7s cooldown enforced");
                    string callout2 = EndlessRoster.Get(d.Roster[1]).Ultimates[1] + "！";
                    Check(stage.SpawnV2Callout(d.Roster[1], callout2, 88, true), resTag + " callout 2 spawned");
                    Check(!stage.SpawnV2Callout(d.Roster[2], "低优拦截", 80, true), resTag + " callout low priority blocked when full");
                    Check(stage.SpawnV2Callout(d.Roster[3], "绝世奥义！", 95, true), resTag + " callout high priority preempts");
                    Check(stage.V2ActiveCalloutCount == 2, resTag + " callout cap == 2");
                    Check(stage.V2CalloutSpawnCount > 0, resTag + " callouts actually spawned");

                    // 展示一幅 Signature[h, 2] 巨幅大招特效便于目视审查
                    var mTriggerSig = typeof(EndlessStage).GetMethod("HandleV2Event", BindingFlags.Instance | BindingFlags.NonPublic);
                    var sigEv = new BattleEvent { Kind = "v2_effect", HeroId = EndlessRoster.Get(d.Roster[0]).Id, ActionKey = "v2.guan.ult_a", Position = s.PostPosition(0), Target = new Point2(920f, 390f), SkillRange = 175f };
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
                    var upgradeLabel = activeTexts.Single(x => x.text.Contains("刀宽+30%"));
                    Check(-upgradeLabel.rectTransform.anchoredPosition.y >= 96f + 65f, resTag + " 飘字上浮后仍避开顶栏");
                    var execute = activeTexts.First(x => x.enabled && x.text.StartsWith("斩杀 "));
                    var shout = activeTexts.First(x => x.text == callout2);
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
                    ihs.MythicCount = 3;
                    ihs.HasMythicDragonSlayer = true;
                    ihs.HasMythicThunder = true;
                    ihs.HasMythicEchoUlt = true;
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
                    Check(joinedInspect.Contains("35% 伤害残影") && joinedInspect.Contains("已出手") && joinedInspect.Contains("同目标间隔 0.8 秒"),
                        resTag + " 无双连发、实际出手次数与屠龙破军间隔");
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
                    Check(d.RulesVersion == 8 && d.CombatRevision == EndlessDraft.V2CombatRevisionRc10 && d.ConfigVersion == EndlessDraft.V2ConfigVersionRc10, resTag + " 规则 8 rev12 生效");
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
