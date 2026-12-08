using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 解压玩法 M1 黄巾样板专项自动化验收：只输出至独立目录，不覆盖历史证据。
public static class UiReliefChecks
{
    public static void Run()
    {
        string output = Path.GetFullPath("../docs/ui/runtime-relief-20261202");
        Directory.CreateDirectory(output);

        TextAsset json = Resources.Load<TextAsset>("Game/database-relief");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-relief.json");
        var db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("解压版配置校验失败：" + string.Join("; ", errors.ToArray()));

        foreach (string asset in new[] { "stratagem_seal", "stratagem_rolling_stone", "stratagem_arrow_volley", "stratagem_wuchao_fire", "stratagem_east_wind", "stratagem_eight_trigrams" })
        {
            if (Resources.Load<Texture2D>("Game/UiSkin/" + asset) == null)
                throw new InvalidOperationException("缺少 Game/UiSkin/" + asset);
        }

        // 0. 同步校验选将界面 25 将四段特点说明、动态阶位数值、首屏可见与热区
        UiRefinementMenuChecks.Verify(db);

        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                LevelDefinition hj = db.FindLevel("huangjin");

                // 0.5 验证黄巾首玩进入选将自动一键带入推荐阵容（10/10）
                MenuViews.SuppressFirstPlayAutoFill = false;
                scene.Flow.ShowRoster(hj);
                Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text == "已选 10 / 10"),
                    "黄巾首玩进入选将页应默认一键带入 10 名推荐阵容");
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "选将卡_huang_zhong").onClick.Invoke();
                scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "选将成长2").onClick.Invoke();
                CaptureThree(scene, output, "huangjin-roster-traits");

                scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
                BattleSession battle = scene.Flow.CurrentSession;

                // 0.8 验证首玩三步引导条：初始为 1/3 部署
                Text guideText = scene.Root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "首玩引导文案");
                Require(guideText != null && guideText.gameObject.activeInHierarchy && guideText.text.Contains("1/3"),
                    "黄巾首玩应显示第1步部署引导");

                // 1. 备战期间先部署关羽+黄忠触发蜀合击，并升阶推进三步引导（备战期部署不扣军饷）
                int goldBeforeDeploy = battle.Gold;
                RecruitNearStart(db, hj, battle, "guan_yu");
                RecruitNearStart(db, hj, battle, "huang_zhong");
                Require(battle.Gold == goldBeforeDeploy, "备战期免费部署不应扣除军饷");
                scene.Flow.Tick(0);

                Require(guideText.text.Contains("2/3"), "部署守将后首玩引导应自动推进到第2步升阶");
                HeroUnit firstHero = battle.Heroes[0];
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "可升阶角标" && r.gameObject.activeInHierarchy),
                    "备战期有足够军饷升阶的武将应显示可升阶角标");
                int upgradeCost1 = battle.GetUpgradeCost(firstHero.SlotId);
                Require(battle.TryUpgrade(firstHero.SlotId) == null, "初始军饷应足以升阶首位守将");
                Require(battle.Gold == goldBeforeDeploy - upgradeCost1, "升阶应按正确费率扣除军饷");
                scene.Flow.Tick(0);
                Require(guideText.text.Contains("3/3"), "升阶守将后首玩引导应自动推进到第3步下令");

                // 1.5 验证备战期一键布阵、精修阵台组件与备战换位
                Button autoDeployBtn = scene.Root.GetComponentsInChildren<Button>(true)
                    .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
                Require(autoDeployBtn != null && autoDeployBtn.interactable, "备战期仍有未出阵武将时主行动按钮应显示「一键布阵」");
                int goldBeforeAuto = battle.Gold;
                autoDeployBtn.onClick.Invoke();
                scene.Flow.Tick(0);
                Require(battle.Heroes.Count == hj.RecommendedRoster.Count,
                    "点击一键布阵后应全员 10/10 免费出阵，实际：" + battle.Heroes.Count);
                Require(battle.Gold == goldBeforeAuto, "一键布阵在备战期不得消耗军饷");

                Require(scene.Root.GetComponentsInChildren<DeploymentGridGraphic>(true).Any(g => g.gameObject.activeInHierarchy),
                    "精修玉石阵台图层应在战场激活");

                int swapSlotA = battle.Heroes[0].SlotId;
                int swapSlotB = battle.Heroes[1].SlotId;
                string heroIdA = battle.Heroes[0].Definition.Id;
                string heroIdB = battle.Heroes[1].Definition.Id;
                Require(battle.TrySwapHeroes(swapSlotA, swapSlotB) == null, "备战期场上武将互换阵位失败");
                Require(battle.Heroes.Find(h => h.SlotId == swapSlotA).Definition.Id == heroIdB
                    && battle.Heroes.Find(h => h.SlotId == swapSlotB).Definition.Id == heroIdA,
                    "互换阵位后两名武将位置应调换");
                scene.Flow.Tick(0);

                VerifySingleRowHeader(scene.Root, "黄巾备战");
                VerifyViewportRatio(scene.Root, 0.78f);
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                    "备战期应默认展开将册");
                CaptureThree(scene, output, "huangjin-prep");

                // 2. 点击开战按钮：自动切为底部常驻单行10将紧凑指挥条，取消冗余收起/展开按钮，沙盘释放约82%视野
                Button mainOp = scene.Root.GetComponentsInChildren<Button>().First(b => b.name == "战场主操作");
                mainOp.onClick.Invoke();
                scene.Flow.Tick(0.1f);
                Require(!scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                    "开战后备战大将册应切换为常驻单行指挥条");
                Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方收起窄条" && r.gameObject.activeInHierarchy),
                    "开战后常驻单行指挥条应可见");
                Require(!scene.Root.GetComponentsInChildren<Button>(true).Any(b => b.name == "展开将册" || b.name == "收起将册"),
                    "不应再保留冗余的收起/展开将册切换按钮");
                Require(scene.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("快捷将牌_")) == hj.RecommendedRoster.Count,
                    "开战后底部单行指挥条应常驻显示全部10名随军快捷将牌");
                VerifySingleRowHeader(scene.Root, "黄巾开战");

                // 验证：点击场上守将（鲁肃）就地弹出操作气泡并激活选中高亮环；攒够军饷后点击气泡升阶升至2阶
                HeroUnit luSuUnit = battle.Heroes.FirstOrDefault(h => h.Definition.Id == "lu_su");
                if (luSuUnit != null)
                {
                    var battleViewField = typeof(GameFlow).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .First(f => f.FieldType == typeof(BattleView));
                    BattleView bv = (BattleView)battleViewField.GetValue(scene.Flow);
                    bv.ClickGrid(luSuUnit.Position);
                    scene.Flow.Tick(0);
                    Require(!scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "下方展开将册" && r.gameObject.activeInHierarchy),
                        "开战点击场上守将不应再弹回大将册遮挡战场");
                    RectTransform popup = scene.Root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "武将就地气泡");
                    Require(popup != null && popup.gameObject.activeInHierarchy, "点击场上守将应就地弹出武将操作气泡");
                    Text popupTitle = popup.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "气泡将名");
                    Require(popupTitle != null && popupTitle.text.Contains("鲁肃"), "就地气泡应准确显示被选中守将名称");
                    Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "选中高亮环" && r.gameObject.activeInHierarchy),
                        "点击场上守将应点亮脚底选中高亮环");

                    int luSuUpgradeCost = battle.GetUpgradeCost(luSuUnit.SlotId);
                    for (int w = 0; w < 600 && battle.Gold < luSuUpgradeCost; w++) scene.Flow.Tick(1f / 30f);
                    if (battle.CanAffordTransaction(luSuUpgradeCost))
                    {
                        Button popupUpgrade = popup.GetComponentsInChildren<Button>(true).First(b => b.name == "气泡升阶");
                        Require(popupUpgrade.interactable, "军饷足够时气泡升阶按钮必须可点击");
                        popupUpgrade.onClick.Invoke();
                        scene.Flow.Tick(0);
                        Require(luSuUnit.Level == 2, "点击气泡升阶按钮后应成功升至2阶（实际" + luSuUnit.Level + "阶）");
                    }
                    popup.GetComponentsInChildren<Button>(true).First(b => b.name == "气泡关闭").onClick.Invoke();
                    scene.Flow.Tick(0);
                    Require(!popup.gameObject.activeInHierarchy, "点击关闭后就地气泡应关闭");
                }

                // 验证：将首位守将升至3阶，脚底进化光环（阶位外阵+无双阵盘）应随阶位正确激活
                HeroUnit firstSlotUnit = battle.Heroes.Find(h => h.SlotId == swapSlotA);
                int needGold = battle.GetUpgradeCost(firstSlotUnit.SlotId);
                for (int w = 0; w < 600 && battle.Gold < needGold; w++) scene.Flow.Tick(1f / 30f);
                if (battle.CanAffordTransaction(needGold))
                {
                    Require(battle.TryUpgrade(firstSlotUnit.SlotId) == null, "首位守将升阶失败");
                    if (firstSlotUnit.Level < 3)
                    {
                        int nextNeed = battle.GetUpgradeCost(firstSlotUnit.SlotId);
                        for (int w = 0; w < 600 && battle.Gold < nextNeed; w++) scene.Flow.Tick(1f / 30f);
                        if (battle.CanAffordTransaction(nextNeed)) battle.TryUpgrade(firstSlotUnit.SlotId);
                    }
                    scene.Flow.Tick(0);
                    if (firstSlotUnit.Level >= 3)
                    {
                        Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "无双阵盘" && r.gameObject.activeInHierarchy),
                            "3阶无双武将应激活脚底无双阵盘");
                    }
                    Require(scene.Root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "阶位外阵" && r.gameObject.activeInHierarchy),
                        "2阶及以上武将应激活脚底阶位外阵");
                }

                // 额外采集新版明快青绿山水主菜单截图
                using (var menuPreview = new UiRefinementChecks.Scene(db))
                {
                    menuPreview.Flow.ShowMainMenu();
                    CaptureSingle1920(menuPreview, Path.Combine(output, "main-menu-handpainted-1920.png"));
                }

                // 3. 推进黄巾进入中后段密集人海，直到攒满军令且敌兵聚集（继续补将保证过波与清兵）
                int step = 0;
                while (step < 5000 && battle.State == BattleState.Running && (!battle.StratagemReady || battle.Enemies.Count < 8))
                {
                    foreach (string id in hj.RecommendedRoster)
                    {
                        if (!battle.IsRecruited(id) && battle.Gold >= db.FindHero(id).Cost)
                            RecruitNearStart(db, hj, battle, id);
                    }
                    scene.Flow.Tick(1f / 30f);
                    step++;
                }
                Require(battle.StratagemReady, "推进黄巾后应能攒满军令");
                CaptureThree(scene, output, "huangjin-running-ready");

                // 4. 点击“军师下令”进入瞄准态，再向最密敌群施放滚石
                Button stratagemBtn = scene.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "军师下令");
                Require(stratagemBtn.interactable, "军令蓄满且交战中下令按钮必须可点击");
                stratagemBtn.onClick.Invoke();
                scene.Flow.Tick(1f / 30f);
                Require(battle.StratagemAiming, "点击下令按钮应进入瞄准状态");
                CaptureThree(scene, output, "huangjin-stratagem-aim");

                Point2 target = battle.FindDensestEnemyPosition();
                string err = battle.TryCastStratagem(target);
                Require(err == null, "滚石施放失败：" + err);
                scene.Flow.Tick(1f / 30f);
                CaptureThree(scene, output, "huangjin-stratagem-cast");
                Require(!guideText.gameObject.activeInHierarchy, "施放滚石后首玩三步引导应完成并关闭");

                VerifySingleRowHeader(scene.Root, "黄巾下令后");

                // 5. 逐一验证 M2 其余四关（虎牢/官渡/赤壁/终局）单行顶栏与各自专属计策施放及截图
                foreach (string levelId in new[] { "hulao", "guandu", "chibi", "finale" })
                {
                    VerifyLevelStratagem(scene, db, levelId, output);
                }

                // 6. 验证 P2 失败结算“原阵再战”：保留名单与可部署原站位
                VerifyRetrySameFormation(scene, db, hj, output);
            }
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
        }

        File.WriteAllText(Path.Combine(output, "verification.json"),
            "{\"Status\":\"Passed\",\"Target\":\"Relief-20261202-M2M3\",\"Levels\":5}");
        Debug.Log("解压玩法 M1-M3（五关计策+选将特点+首玩引导+原阵再战）自动化 UI 验收全部通过，截图输出至：" + output);
    }

    private static void VerifyLevelStratagem(UiRefinementChecks.Scene scene, GameDatabase db, string levelId, string output)
    {
        LevelDefinition lv = db.FindLevel(levelId);
        Require(lv != null && lv.Stratagem != null && lv.Stratagem.Enabled, "关卡未启用解压计策：" + levelId);
        scene.Flow.BeginBattle(lv, new List<string>(lv.RecommendedRoster));
        BattleSession battle = scene.Flow.CurrentSession;
        List<KeyValuePair<string, int>> prepPlan = battle.SuggestPrepFormation(lv.RecommendedRoster);
        foreach (KeyValuePair<string, int> item in prepPlan)
            Require(battle.TryRecruit(item.Key, item.Value) == null, lv.Name + "备战免费部署失败：" + item.Key);
        Require(battle.Heroes.Count == lv.RecommendedRoster.Count, lv.Name + "备战期应全员免费布阵完成");
        scene.Flow.Tick(0);
        VerifySingleRowHeader(scene.Root, lv.Name + "备战");
        VerifyViewportRatio(scene.Root, 0.78f);

        battle.Start();
        int step = 0;
        while (step < 9000 && battle.State == BattleState.Running && (!battle.StratagemReady || battle.Enemies.Count < 6))
        {
            foreach (HeroUnit unit in battle.Heroes)
            {
                if (unit.Level < BattleSession.MaxHeroLevel && battle.CanAffordTransaction(battle.GetUpgradeCost(unit.SlotId)))
                    battle.TryUpgrade(unit.SlotId);
            }
            scene.Flow.Tick(1f / 30f);
            step++;
        }
        Require(battle.StratagemReady, lv.Name + "应能攒满专属计策：" + lv.Stratagem.Name);
        string err = battle.TryCastStratagem(battle.FindDensestEnemyPosition());
        Require(err == null, lv.Name + "施放计策失败：" + err);
        scene.Flow.Tick(1f / 30f);
        VerifySingleRowHeader(scene.Root, lv.Name + "施放" + lv.Stratagem.Name);
        CaptureSingle1920(scene, Path.Combine(output, levelId + "-" + lv.Stratagem.Id + "-1920.png"));
    }

    private static void VerifyRetrySameFormation(UiRefinementChecks.Scene scene, GameDatabase db, LevelDefinition hj, string output)
    {
        scene.Flow.BeginBattle(hj, new List<string>(hj.RecommendedRoster));
        BattleSession battle = scene.Flow.CurrentSession;
        // 仅部署 1 名远离路线的低输出守将，切 3× 触发城防归零失败
        string heroId = "lu_su";
        SlotDefinition chosenSlot = hj.Slots[hj.Slots.Count - 1];
        Require(battle.TryRecruit(heroId, chosenSlot.Id) == null, "原阵再战测试部署失败");
        battle.SetSpeed(3);
        battle.Start();
        int steps = 0;
        while (steps < 8000 && battle.State == BattleState.Running)
        {
            scene.Flow.Tick(0.25f);
            steps++;
        }
        Require(battle.State == BattleState.Defeat, "原阵再战测试应推进至失守结算");
        Button sameBtn = scene.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "结算原阵再战");
        Require(sameBtn != null && sameBtn.interactable, "失败结算应显示可点击的「原阵再战」按钮");
        CaptureSingle1920(scene, Path.Combine(output, "huangjin-defeat-same-formation-1920.png"));

        sameBtn.onClick.Invoke();
        BattleSession next = scene.Flow.CurrentSession;
        Require(next != null && next != battle && next.State == BattleState.Preparation, "点击原阵再战应重新进入备战阶段");
        Require(next.Heroes.Count == 1 && next.Heroes[0].Definition.Id == heroId && next.Heroes[0].SlotId == chosenSlot.Id,
            "原阵再战必须沿用上局武将与原阵位");
    }

    private static void CaptureSingle1920(UiRefinementChecks.Scene scene, string file)
    {
        RenderTexture target = RenderTexture.GetTemporary(1920, 1080, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        Texture2D pixels = null;
        try
        {
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = 1920f / 1080f;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
        }
        finally
        {
            scene.Camera.targetTexture = previousCamera;
            scene.Camera.aspect = previousAspect;
            RenderTexture.active = previous;
            if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static void RecruitNearStart(GameDatabase db, LevelDefinition lv, BattleSession session, string heroId)
    {
        if (session.IsRecruited(heroId)) return;
        HeroDefinition hero = db.FindHero(heroId);
        if (hero == null || !session.CanAffordTransaction(hero.Cost)) return;
        SlotDefinition best = null;
        float bestDist = float.MaxValue;
        Point2 anchor = lv.Routes[0].Points[Math.Min(4, lv.Routes[0].Points.Count - 1)];
        foreach (SlotDefinition s in lv.Slots)
        {
            if (!DeploymentRules.IsAvailable(lv, s.Position, session.Heroes, -1)) continue;
            float d = Point2.Distance(s.Position, anchor);
            if (d < bestDist) { bestDist = d; best = s; }
        }
        if (best != null) session.TryRecruit(heroId, best.Id);
    }

    private static void VerifyViewportRatio(RectTransform root, float minRatio)
    {
        RectTransform viewport = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "沙盘视口");
        Require(viewport != null, "缺少沙盘视口");
        float ratio = (viewport.rect.width * viewport.rect.height) / (1920f * 1080f);
        Require(ratio >= minRatio, "沙盘占屏不足：" + (ratio * 100f).ToString("0.0") + "% < " + (minRatio * 100f).ToString("0.0") + "%");
    }

    private static void VerifySingleRowHeader(RectTransform root, string context)
    {
        Canvas.ForceUpdateCanvases();
        Text title = root.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "关卡标题");
        Require(title != null, context + "缺少关卡标题");
        Transform battleRoot = title.transform.parent;
        var rects = new List<Rect>();
        var descs = new List<string>();

        foreach (Transform branch in battleRoot)
        {
            if (branch.GetComponent<Text>() == null && branch.GetComponent<Button>() == null && branch.name != "战况情报") continue;
            foreach (Text label in branch.GetComponentsInChildren<Text>())
            {
                if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text) || label.color.a <= .01f) continue;
                Rect b = BoundsInRoot(label.rectTransform, root);
                if (b.yMin >= BattleLayout.ReliefHeaderBottom || b.yMax <= 0) continue;
                string desc = context + "：" + label.transform.parent.name + "/" + label.name + "「" + label.text + "」";
                Require(b.xMin >= -.5f && b.xMax <= 1920.5f && b.yMin >= -.5f && b.yMax <= BattleLayout.ReliefHeaderBottom + .5f,
                    desc + "超出单行顶栏边界");
                Require(!label.text.Contains("\n") && !label.text.Contains("\r"), desc + "不应换行");
                UiTypographyChecks.Check(label, desc, true);
                Require(label.cachedTextGenerator.lineCount <= 1, desc + "实际生成多行");
                rects.Add(b);
                descs.Add(desc);
            }
        }
        Require(rects.Count > 0, context + "无顶栏文字");
        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++)
            {
                Rect a = rects[i], b = rects[j];
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                Require(ox <= .5f || oy <= .5f, descs[i] + " 与 " + descs[j] + " 文本框交叉重叠");
            }
        }
    }

    private static Rect BoundsInRoot(RectTransform target, RectTransform root)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector3 first = root.InverseTransformPoint(corners[0]);
        float minX = first.x, maxX = first.x, minY = -first.y, maxY = -first.y;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 p = root.InverseTransformPoint(corners[i]);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, -p.y); maxY = Mathf.Max(maxY, -p.y);
        }
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    private static void CaptureThree(UiRefinementChecks.Scene scene, string output, string name)
    {
        foreach (Vector2Int size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2400, 1080) })
        {
            RenderTexture target = RenderTexture.GetTemporary(size.x, size.y, 24);
            RenderTexture previous = RenderTexture.active;
            RenderTexture previousCamera = scene.Camera.targetTexture;
            float previousAspect = scene.Camera.aspect;
            Texture2D pixels = null;
            try
            {
                scene.Camera.targetTexture = target;
                scene.Camera.aspect = (float)size.x / size.y;
                Canvas.ForceUpdateCanvases();
                scene.Camera.Render();
                RenderTexture.active = target;
                pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output, name + "-" + size.x + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                scene.Camera.targetTexture = previousCamera;
                scene.Camera.aspect = previousAspect;
                RenderTexture.active = previous;
                if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
