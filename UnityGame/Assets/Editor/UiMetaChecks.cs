using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 子项目 B1（主菜单外循环骨架）独立 Unity 自动化验收与 1920/2400 全面屏截图留档。
public static class UiMetaChecks
{
    private static void CheckGuijinAssets(GameDatabase db)
    {
        var ui = new UiFactory();
        try
        {
            var bodies = new HashSet<Sprite>();
            var fieldBodies = new HashSet<Sprite>();
            Texture2D battleSheet = null;
            var faces = new HashSet<Sprite>();
            var enemies = new HashSet<Sprite>();
            var glyphs = new HashSet<Sprite>();
            foreach (var hero in db.Heroes)
            {
                Sprite body = ui.LoadSprite(hero.SpriteId);
                Sprite face = ui.LoadSprite(UiFactory.PortraitPath(hero.Id));
                foreach (Sprite effect in new[] { ui.Guijin.GetBolt(hero.Id), ui.Guijin.GetSpark(hero.Id), ui.Guijin.GetSpirit(hero.Id) })
                    Require(effect != null && glyphs.Add(effect), "技能缺图或重复 " + hero.Id);
                Require(ui.IsGuijinSprite(body) && bodies.Add(body) && body == ui.LoadSprite(UiSkin.HeroShowcasePath(hero.Id)), "立绘不一致 " + hero.Id);
                Sprite field = ui.Guijin.FieldBody(body);
                Require(ui.IsGuijinSprite(field) && fieldBodies.Add(field) && field == ui.Guijin.FieldBody(body), "阵前立绘缺失或重复 " + hero.Id);
                if (field != body)
                {
                    if (battleSheet == null) battleSheet = field.texture;
                    Require(field.texture == battleSheet && field.rect == new Rect(body.rect.position * .5f, body.rect.size * .5f)
                        && battleSheet.mipmapCount > 1 && battleSheet.filterMode == FilterMode.Trilinear, "小像切片偏移 " + hero.Id);
                }
                Require(ui.IsGuijinSprite(face) && faces.Add(face), "名将头像缺失或重复 " + hero.Id);
            }
            foreach (var enemy in db.Enemies)
            {
                Sprite body = ui.LoadSprite(enemy.SpriteId);
                Require(ui.IsGuijinSprite(body) && enemies.Add(body), "敌军缺图或重复 " + enemy.Id);
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
                Require(battleSheet != null && fieldBodies.Count(sp => sp.texture == battleSheet) == 29,
                    "阵前立绘应保留十五将专绘，其余二十九将共用缩小图");
            if (battleSheet != null)
                Debug.Log("归津阵前立绘 " + battleSheet.width + "x" + battleSheet.height + " 采样级数 " + battleSheet.mipmapCount +
                    " 纹理占用 " + UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(battleSheet) + " 字节");
            Debug.Log("归津图集验收通过，名将 " + bodies.Count + "，头像 " + faces.Count + "，敌军 " + enemies.Count + "，将纹 " + glyphs.Count);
        }
        finally { ui.ReleaseArt(); }
    }

    private static void CaptureGuijinRoster(GameDatabase db, string output)
    {
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            var ui = new UiFactory();
            try
            {
                for (int page = 0; page < 2; page++)
                {
                    var panel = ui.Box(scene.Root, "名将校样", 0, 0, 1920, 1080, GuijinTheme.Night, false);
                    var host = panel.rectTransform;
                    ui.Label(host, "归津 · 名将与将纹    " + (page+1) + " / 2", 58, 16, 800, 68, 38, UiFactory.Gold);
                    ui.Label(host, "立绘　　头像　　流矢　·　命中　·　魂纹", 960, 26, 894, 48, 25, GuijinTheme.Mist, TextAnchor.MiddleRight);
                    for (int i = 0; i < 22; i++)
                    {
                        var h = db.Heroes[page*22+i];
                        float x = 48 + (i%4)*458, y = 106 + (i/4)*158;
                        ui.Box(host,"名将",x,y,442,148,GuijinTheme.Ink,false);
                        var images = new[] { ui.Guijin.GetHeroBody(h.Id), ui.Guijin.GetHeroFace(h.Id), ui.Guijin.GetBolt(h.Id),
                            ui.Guijin.GetSpark(h.Id), ui.Guijin.GetSpirit(h.Id) };
                        for (int j = 0; j < 5; j++)
                        {
                            float side = j == 0 ? 132 : j == 1 ? 82 : 76;
                            var image = ui.Box(host,"校样",x+(j == 0 ? 2 : j == 1 ? 130 : 213+(j-2)*76),
                                y+(j == 0 ? 8 : j == 1 ? 12 : 36),side,side,Color.white,false);
                            image.sprite = images[j];
                            image.preserveAspect = true;
                        }
                        ui.Label(host,h.Name,x+103,y+96,136,44,24,UiFactory.Paper,TextAnchor.MiddleCenter);
                    }
                    UiMobileChecks.Capture(scene,1920,1080,Path.Combine(output,"guijin-roster-"+(page+1)+".png"));
                    panel.gameObject.SetActive(false);
                }
            }
            finally { ui.ReleaseArt(); }
        }
    }

    public static void RunRosterBio()
    {
        VerifyRosterBio(Path.GetFullPath("../docs/ui/runtime-roster-career-20261217"));
    }

    internal static void VerifyRosterBio(string output)
    {
        Directory.CreateDirectory(output);
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-meta").text);
        var entries = HeroBiographyCatalog.Load().Entries.ToDictionary(e => e.HeroId);
        Require(entries.Count == 44 && entries.Count == db.Heroes.Count, "简介与名将数量不符");
        Require(entries.Values.Select(e => e.CareerSummary).Distinct().Count() == entries.Count, "名将生涯正文重复");
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            RectTransform root = scene.Root;
            FindButton(root, "启动进入大厅").onClick.Invoke();
            FindButton(root, "主菜单名将录").onClick.Invoke();
            Require(FindText(root, "小传生涯").isActiveAndEnabled, "默认应显示人物简介");
            Require(FindButton(root, "名将录小传").GetComponentsInChildren<Text>().Any(t => t.text == "人物简介")
                && FindRect(root, "相关人物").GetComponentsInChildren<Text>().Any(t => t.text == "点击查看简介"),
                "人物简介页签或关联提示文案不正确");
            UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "guan-yu.png"));
            foreach (var hero in db.Heroes)
            {
                var entry = entries[hero.Id];
                FindButton(root, "名将卡_" + hero.Id).onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                Require(FindText(root, "小传标题").text == "生涯概括" && FindText(root, "小传身份").text == entry.Identity
                    && FindText(root, "小传生涯").text == entry.CareerSummary && FindText(root, "小传出处").text == entry.Source,
                    "生涯概括错位 " + hero.Name);
                foreach (var t in root.GetComponentsInChildren<Text>().Where(x => x.name.StartsWith("小传")))
                {
                    Require(!string.IsNullOrEmpty(t.text) && t.preferredHeight <= t.rectTransform.rect.height + 1,
                        hero.Name + " " + t.name + " 缺失或溢出 " + t.preferredHeight + "/" + t.rectTransform.rect.height);
                    foreach (var line in t.cachedTextGenerator.lines)
                        Require(line.startCharIdx < t.text.Length && "，。、！？》".IndexOf(t.text[line.startCharIdx]) < 0,
                            hero.Name + " " + t.name + " 行首出现标点");
                }
                Require(entry.Links.Length == 2 && entry.Links[0].HeroId != entry.Links[1].HeroId, "关联重复 " + hero.Name);
                for (int i = 0; i < 2; i++)
                {
                    var link = entry.Links[i];
                    Require(link.HeroId != hero.Id && !string.IsNullOrEmpty(link.Label), "关联无效 " + hero.Name);
                    Button target = FindButton(root, "小传关联_" + i);
                    Require(target.isActiveAndEnabled && target.GetComponentsInChildren<Text>().Any(t => t.text == db.FindHero(link.HeroId).Name),
                        "缺少关联将牌 " + link.HeroId);
                    target.onClick.Invoke();
                    Require(FindText(root, "小传生涯").text == entries[link.HeroId].CareerSummary, "跳转错误 " + link.HeroId);
                    var card = (RectTransform)FindButton(root, "名将卡_" + link.HeroId).transform;
                    var scroll = card.GetComponentInParent<ScrollRect>();
                    float y = -card.anchoredPosition.y - scroll.content.anchoredPosition.y;
                    Require(y >= 0 && y + card.rect.height <= scroll.viewport.rect.height, "将牌未滚入视口 " + link.HeroId);
                    FindButton(root, "名将卡_" + hero.Id).onClick.Invoke();
                }
            }
            FindButton(root, "名将卡_guan_yu").onClick.Invoke();
            FindButton(root, "名将录阵营_shu").onClick.Invoke();
            FindButton(root, "名将录定位_定点破阵").onClick.Invoke();
            FindButton(root, "小传关联_1").onClick.Invoke();
            Require(FindText(root, "小传生涯").text == entries["yan_liang"].CareerSummary && CountActiveCards(root, "名将卡_") == 44,
                "跨阵营、跨定位跳转未解除筛选");
            UiMobileChecks.Capture(scene, 2400, 1080, Path.Combine(output, "yan-liang-wide.png"));
            FindButton(root, "名将录阵营_qun").onClick.Invoke();
            FindButton(root, "名将卡_diao_chan").onClick.Invoke();
            Require(FindText(root, "小传名号").text.Contains("演义"), "貂蝉应标明演义出处");
            UiMobileChecks.Capture(scene, 1920, 1200, Path.Combine(output, "diao-chan.png"));
            for (int tier = 1; tier <= 3; tier++)
            {
                FindButton(root, "名将录阶位_" + tier).onClick.Invoke();
                Require(FindText(root, "名将生涯胜场").isActiveAndEnabled && !FindText(root, "小传生涯").isActiveAndEnabled
                    && FindRect(root, "战法属性").gameObject.activeInHierarchy, "战法与简介显示异常");
            }
            UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "tier-3.png"));
            FindButton(root, "名将录小传").onClick.Invoke();
            Require(FindText(root, "小传生涯").isActiveAndEnabled && CountActiveCards(root, "名将卡_") == 11, "切回简介异常");
            scene.Flow.HandleBack();
            Require(scene.Flow.PageKind == "Main", "名将录返回失败");
        }
        Debug.Log("人物简介验收通过 44 将 88 次关联跳转 筛选联动 三阶战法 生涯 切回 返回 4 张截图");
    }

    public static void Run()
    {
        string output = UiCheckOutput.Prepare("meta");

        TextAsset json = Resources.Load<TextAsset>("Game/database-meta");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-meta.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("Meta 配置校验失败：" + string.Join("; ", errors.ToArray()));
        CheckGuijinAssets(db);
        CaptureGuijinRoster(db, output);
        Require(db.Heroes.Count == 44 && db.Meta != null && db.Meta.Enabled && db.Meta.Doctrines.Count == 12 && db.Meta.Achievements.Count == 20,
            "预期 44 将 + 12 军略 + 20 成就");

        var figures = Resources.Load<Texture2D>("Game/Guijin/PvpHeroBodies44");
        Require(figures && figures.width % 8 == 0 && figures.height % 6 == 0, "看板武将图集尺寸异常");
        Debug.Log("归津立绘图集 " + figures.width + "x" + figures.height + " " + figures.format +
            " 纹理占用 " + UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(figures) + " 字节");
        if (UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.StandaloneWindows64)
            Require(figures.width == 3072 && figures.height == 2304, "帅帐看板立绘应保留每格 384 像素");
        VerifyStorageFaultTolerance(db);
        VerifyMotion();

        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                // 0. 独立启动封面页（纯净仪式感，零 HUD/红点/外循环 Dock 干扰）与双分辨率留档
                Require(scene.Flow.PageKind == "Title", "Meta 启用时冷启动应先进入独立启动封面 Title，实际=" + scene.Flow.PageKind);
                Button enterHub = FindButton(scene.Root, "启动进入大厅");
                Require(enterHub != null && FindButton(scene.Root, "声音设置") != null, "启动封面缺少踏入沙盘主按钮或音量按钮");
                VerifyButtonPosition(enterHub);
                Require(FindButton(scene.Root, "主菜单军功胶囊") == null && FindButton(scene.Root, "主菜单名将录") == null
                    && FindButton(scene.Root, "主菜单军功簿") == null && FindButton(scene.Root, "主菜单军略") == null
                    && FindRect(scene.Root, "军功红点") == null, "启动封面不应混入主大厅军功胶囊/Dock/红点");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "00-title-screen-1920x1080.png"));
                UiMobileChecks.Capture(scene, 2400, 1080, Path.Combine(output, "00b-title-screen-2400x1080.png"));

                // 1. 踏入沙盘 -> 进入「军师帅帐」主大厅，校验看板交互、换将持久化、返回封面与 4 联器物 Dock
                enterHub.onClick.Invoke();
                Require(scene.Flow.PageKind == "Main", "点击踏入沙盘应进入主大厅 Main，实际=" + scene.Flow.PageKind);
                Button campaignBtn = FindButton(scene.Root, "大厅出征");
                Button quickBtn = FindButton(scene.Root, "无尽演武");
                Button coverBtn = FindButton(scene.Root, "大厅返回封面");
                Button mapEntry = FindButton(scene.Root, "大厅山河舆图");
                Button rosterEntry = FindButton(scene.Root, "主菜单名将录");
                Button achEntry = FindButton(scene.Root, "主菜单军功簿");
                Button docEntry = FindButton(scene.Root, "主菜单军略");
                Require(campaignBtn != null && quickBtn != null && coverBtn != null
                    && mapEntry != null && rosterEntry != null && achEntry != null && docEntry != null,
                    "帅帐主大厅缺少核心中枢或 4 联 Dock 入口按钮");
                VerifyButtonPosition(quickBtn);
                Require(FindButton(scene.Root, "黄巾旧档") == null, "已下线的黄巾旧档按钮不应再显示");
                VerifyHorizontalNonOverlap(
                    mapEntry.GetComponent<RectTransform>(),
                    rosterEntry.GetComponent<RectTransform>(),
                    achEntry.GetComponent<RectTransform>(),
                    docEntry.GetComponent<RectTransform>());
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "01-main-menu-1920x1080.png"));
                UiMobileChecks.Capture(scene, 2400, 1080, Path.Combine(output, "02-main-menu-2400x1080.png"));

                VerifyPavilion(scene, db, output);

                // 验证看板名将点击互动气泡与左右换将持久化
                Text bubbleText = FindText(scene.Root, "看板台词文本");
                Text heroNameText = FindText(scene.Root, "看板名将名称");
                Require(bubbleText != null && heroNameText != null && heroNameText.text == "诸葛亮",
                    "默认看板名将应为诸葛亮，实际=" + (heroNameText == null ? "null" : heroNameText.text));
                string quoteBefore = bubbleText.text;
                FindButton(scene.Root, "看板名将点击").onClick.Invoke();
                Require(!string.IsNullOrEmpty(bubbleText.text) && bubbleText.text != quoteBefore, "点击看板名将立绘应切换互动台词");
                FindButton(scene.Root, "切换看板下将").onClick.Invoke();
                Require(scene.Flow.Meta.AssistantHeroId == "guan_yu" && heroNameText.text == "关羽",
                    "切换下一看板名将应切至关羽并持久化，实际=" + scene.Flow.Meta.AssistantHeroId);

                // 验证顶栏返回封面与再进大厅保持看板选择
                coverBtn.onClick.Invoke();
                Require(scene.Flow.PageKind == "Title", "点击封面按钮应回到 Title");
                FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
                Require(scene.Flow.PageKind == "Main", "从封面重进应回到 Main");
                Text heroNameAfter = FindText(scene.Root, "看板名将名称");
                Require(heroNameAfter != null && heroNameAfter.text == "关羽", "重进大厅应保留已选看板名将关羽");
                FindButton(scene.Root, "切换看板上将").onClick.Invoke();
                Require(scene.Flow.Meta.AssistantHeroId == "zhuge_liang", "切回上一名将应恢复诸葛亮");
                rosterEntry = FindButton(scene.Root, "主菜单名将录");

                // 2. 进入名将录，校验 44 将、滚动区射线命中与阵营/阶位切换
                rosterEntry.onClick.Invoke();
                Require(scene.Flow.PageKind == "MetaRoster", "点击名将录应跳转 MetaRoster");
                Image rosterListBg = FindImage(scene.Root, "名将列表底");
                Require(rosterListBg != null && rosterListBg.raycastTarget, "名将录列表底必须启用 raycastTarget 以支持拖拽与滚轮滚动");
                int allCards = CountActiveCards(scene.Root, "名将卡_");
                Require(allCards == 44, "名将录初始应显示 44 名武将，实际=" + allCards);
                FindButton(scene.Root, "名将录阵营_shu").onClick.Invoke();
                int shuCards = CountActiveCards(scene.Root, "名将卡_");
                VerifyFactionTabs(scene.Root, "名将录阵营_", "shu");
                CheckFaces(scene.Root);
                Require(shuCards == 11, "名将录筛选蜀阵营应为 11 将，实际=" + shuCards);
                FindButton(scene.Root, "名将录阶位_3").onClick.Invoke();
                FindButton(scene.Root, "名将录阵营_all").onClick.Invoke();
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "03-meta-roster-1920x1080.png"));
                scene.Flow.HandleBack();
                Require(scene.Flow.PageKind == "Main", "名将录返回应回到 Main");

                // 3. 实战通关黄巾，验证结算页军功收益、可领成就与名将生涯更新
                LevelDefinition hj = db.FindLevel("huangjin");
                scene.Flow.ShowAudioSettings();
                CheckFaces(scene.Root);
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "08-settings-1920x1080.png"));
                scene.Flow.HandleBack();
                scene.Flow.ShowLevels();
                Require(FindText(scene.Root, "舆图进度").text.Contains(hj.Name), "新档舆图应指向黄巾");
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "09-levels-844x390.png"));
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "09-levels-1920x1080.png"));
                scene.Flow.ShowRoster(hj);
                CheckFaces(scene.Root);
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "10-prep-1920x1080.png"));
                VerifyRosterDetails(scene.Root, db);
                FindButton(scene.Root, "清空阵容").onClick.Invoke();
                Require(!FindButton(scene.Root, "进入沙盘  ›").interactable, "空阵容不能出征");
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "10-empty-844x390.png"));
                FindButton(scene.Root, "推荐阵容").onClick.Invoke();
                FindButton(scene.Root, "出阵位_0").onClick.Invoke();
                Require(FindText(scene.Root, "选将详情").text.Contains(db.FindHero(hj.RecommendedRoster[0]).Name),
                    "从队列查看武将未同步详情");
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "10-prep-844x390.png"));
                UiMobileChecks.Capture(scene, 2400, 1080, Path.Combine(output, "10-prep-2400x1080.png"));
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "10-recommended-1920x1080.png"));
                var roster = new List<string>(hj.RecommendedRoster);
                scene.Flow.BeginBattle(hj, roster);
                BattleSession session = scene.Flow.CurrentSession;
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "11-deploy-1920x1080.png"));
                DeployAndStart(scene, output);
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "12-battle-1920x1080.png"));
                scene.Flow.PauseBattle();
                Require(scene.Flow.IsPauseModalOpen && session.State == BattleState.Paused, "战役应暂停并打开暂停菜单");
                double pausedAt = session.ElapsedSeconds;
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "13-pause-844x390.png"));
                FindButton(scene.Root, "返回关卡").onClick.Invoke();
                Require(!scene.Flow.IsPauseModalOpen && FindButton(scene.Root, "确认返回关卡") != null, "离开战役应先确认");
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "13-exit-844x390.png"));
                FindButton(scene.Root, "取消").onClick.Invoke();
                scene.Flow.Tick(.5f);
                Require(scene.Flow.IsPauseModalOpen && session.State == BattleState.Paused && session.ElapsedSeconds == pausedAt,
                    "取消退出后应保持暂停且不推进战斗");
                FindButton(scene.Root, "继续守关").onClick.Invoke();
                Require(scene.Flow.CurrentSession == session && session.State == BattleState.Running && !scene.Flow.IsPauseModalOpen,
                    "继续守关应恢复原局");

                for (int step = 0; step < 8000 && session.State != BattleState.Victory && session.State != BattleState.Defeat; step++)
                {
                    if (session.State == BattleState.TacticDraft)
                    {
                        scene.Flow.Tick(0.40f);
                        Button pick1 = FindButton(scene.Root, "采用军策按钮_1");
                        if (pick1 != null) pick1.onClick.Invoke();
                        continue;
                    }
                    if (session.StratagemReady) session.TryCastStratagem(session.FindDensestEnemyPosition());
                    for (int h = 0; h < session.Heroes.Count; h++)
                    {
                        int slotId = session.Heroes[h].SlotId;
                        int cost = session.GetUpgradeCost(slotId);
                        if (cost > 0 && session.CanAffordTransaction(cost)) session.TryUpgrade(slotId);
                    }
                    scene.Flow.Tick(0.10f);
                }
                Require(session.State == BattleState.Victory, "黄巾实战应胜利，实际=" + session.State);
                Text resultMerit = FindText(scene.Root, "结算本局军功");
                Require(resultMerit != null && resultMerit.text.Contains("本局军功") && resultMerit.text.Contains("+"),
                    "结算页应展示本局军功明细");
                Require(scene.Flow.Meta.MeritBalance > 0 && scene.Flow.Meta.ClaimableAchievementCount > 0,
                    "通关后应获得军功并解锁可领成就");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "04-battle-result-merit-1920x1080.png"));

                VerifyMeritText(resultMerit);
                var detailsButton = FindButton(scene.Root, "竞速详情开关");
                var tactics = FindText(scene.Root, "结算本局军策");
                Require(tactics != null && !tactics.isActiveAndEnabled, "军策明细应在复盘中查看");
                detailsButton.onClick.Invoke();
                Require(tactics.isActiveAndEnabled && !resultMerit.isActiveAndEnabled, "复盘和奖励不能重叠");
                UiMobileChecks.Capture(scene, 844, 390, Path.Combine(output, "04-review-844x390.png"));
                detailsButton.onClick.Invoke();
                Require(resultMerit.isActiveAndEnabled && !tactics.isActiveAndEnabled, "收起复盘后奖励未恢复");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "04-summary-1920x1080.png"));
                // 4. 返回主菜单校验红点 -> 进军功簿一键领取
                scene.Flow.ShowMainMenu();
                Require(FindRect(scene.Root, "军功红点") != null, "有可领成就时主菜单军功簿应显示红点");
                FindButton(scene.Root, "主菜单军功簿").onClick.Invoke();
                Require(scene.Flow.PageKind == "MetaAchievements", "应进入军功簿页面");
                Image achListBg = FindImage(scene.Root, "军功列表底");
                Require(achListBg != null && achListBg.raycastTarget, "军功簿列表底必须启用 raycastTarget 以支持拖拽与滚轮滚动");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "05-meta-achievements-claimable-1920x1080.png"));

                int balBeforeClaim = scene.Flow.Meta.MeritBalance;
                Button claimAll = FindButton(scene.Root, "军功一键领取全部");
                Require(claimAll != null && claimAll.interactable, "一键领取全部按钮应可点击");
                claimAll.onClick.Invoke();
                Require(scene.Flow.Meta.ClaimableAchievementCount == 0 && scene.Flow.Meta.MeritBalance > balBeforeClaim,
                    "一键领取后可领成就应清零且军功余额增加");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "07-meta-achievements-claimed-stamp-1920x1080.png"));
                VerifyDisabledInk(claimAll, "暂无可领军功");
                VerifyDisabledInk(FindButton(scene.Root, "领取成就_ach_clear_hulao"), "进行中");
                FindButton(scene.Root, "军功分类_claimable").onClick.Invoke();
                Require(scene.Root.GetComponentsInChildren<Text>().Any(t => t.text.Contains("当前没有待领取")),
                    "领完后应显示空态");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "07b-meta-achievements-empty.png"));

                // 5. 返回主菜单 -> 进入军略阵图 -> 星图选点升级、净阵切换与免费洗点守恒
                scene.Flow.ShowMainMenu();
                Require(FindRect(scene.Root, "军功红点") == null, "全部领取后主菜单红点应消失");
                FindButton(scene.Root, "主菜单军略").onClick.Invoke();
                Require(scene.Flow.PageKind == "MetaDoctrine", "应进入军略养成页面");

                int balBeforeUpgrade = scene.Flow.Meta.MeritBalance;
                Button upDmg = FindButton(scene.Root, "升级军略_doc_off_damage");
                Require(upDmg != null && upDmg.interactable, "军略默认选中节点升级按钮应可点");
                upDmg.onClick.Invoke();

                Button selGold = FindButton(scene.Root, "选中军略_doc_eco_gold");
                Require(selGold != null, "军略星图应存在粮草先行节点按钮");
                selGold.onClick.Invoke();
                Button upGold = FindButton(scene.Root, "升级军略_doc_eco_gold");
                Require(upGold != null && upGold.interactable, "选中粮草先行后右侧详卡升级按钮应可点");
                upGold.onClick.Invoke();
                Require(scene.Flow.Meta.InvestedMerit == 60 && scene.Flow.Meta.MeritBalance == balBeforeUpgrade - 60,
                    "连续研习两项首级军略扣费应准确为 60");
                Text docSummary = FindText(scene.Root, "军略总览文本");
                Require(docSummary != null && docSummary.text.Contains("全军伤害+3%") && docSummary.text.Contains("初始军饷+25"),
                    "军略底部总览未实时反映加成：" + (docSummary == null ? "null" : docSummary.text));
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "06-meta-doctrine-upgraded-1920x1080.png"));

                // 切换净阵再切回
                FindButton(scene.Root, "军略净阵开关").onClick.Invoke();
                Require(!scene.Flow.Meta.DoctrineEnabled && !scene.Flow.IsMetaBonusActiveForBattle(), "切净阵后应关闭局外军略生效");
                FindButton(scene.Root, "军略净阵开关").onClick.Invoke();
                Require(scene.Flow.Meta.DoctrineEnabled && scene.Flow.IsMetaBonusActiveForBattle(), "切回后应恢复局外军略生效");

                // 免费一键重置守恒
                FindButton(scene.Root, "军略免费重置").onClick.Invoke();
                Require(scene.Flow.Meta.InvestedMerit == 0 && scene.Flow.Meta.MeritBalance == balBeforeUpgrade,
                    "免费重置应全额返还军功");
                VerifyDisabledInk(FindButton(scene.Root, "军略免费重置"), "未投入");
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "06b-meta-doctrine-reset.png"));

                // 6. 验证名将录已写入本局出阵与胜场统计
                scene.Flow.ShowMetaRoster();
                Require(scene.Flow.Meta.CountDeployedUniqueHeroes() > 0, "通关后名将录应累计已出阵武将数");
            }
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
        }
        Debug.Log("子项目 B1 主菜单外循环验收通过：双键热备容错、主菜单 3 入口、名将录 44 将筛选、军功簿一键领奖、军略升级/洗点/净阵及 1920/2400 留档截图全部通过");
    }

    private static void VerifyMotion()
    {
        // 使用确定的非缩放时间步覆盖动画中间帧，避免只验证静止截图。
        var node = new GameObject("归津微交互验收", typeof(RectTransform), typeof(Image), typeof(Button));
        try
        {
            var rect = (RectTransform)node.transform;
            rect.pivot = Vector2.up;
            rect.sizeDelta = new Vector2(480, 132);
            rect.anchoredPosition = new Vector2(125, -82);
            Vector2 origin = rect.anchoredPosition;
            Vector2 center = origin + rect.rect.center;
            var hit = node.GetComponent<Image>();
            UiFactory.ExpandHitArea(hit, 4, 8, 12, 6);
            Vector4 padding = hit.raycastPadding;
            Vector2 bottom = rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMin + padding.y + 1));
            Vector2 above = rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMax - padding.w + 1));
            var tween = UiMotion.For(node);
            tween.Reveal(.95f, 18, .03f, .18f);
            tween.Advance(.06f);
            tween.Point(true, false, 8, 1.02f);
            tween.Advance(.6f);
            Require(Mathf.Abs(rect.anchoredPosition.y + rect.rect.center.y * rect.localScale.y - center.y - 8) < .01f,
                "悬停应使用入场结束后的基线");
            Require(RectTransformUtility.RectangleContainsScreenPoint(rect, bottom, null, hit.raycastPadding)
                && !RectTransformUtility.RectangleContainsScreenPoint(rect, above, null, hit.raycastPadding),
                "悬停抬升导致卡片热区跟着移动");
            tween.Point(false, true, 8, 1.02f);
            tween.Advance(.6f);
            Require(rect.localScale.x < 1 && Vector2.Distance(rect.anchoredPosition + rect.rect.center * rect.localScale.x, center) < .01f,
                "按钮按压的中心偏移");
            Require(RectTransformUtility.RectangleContainsScreenPoint(rect, bottom, null, hit.raycastPadding),
                "按压缩放让原本能点的边缘失去命中");
            node.GetComponent<Button>().interactable = false;
            tween.Advance(.6f);
            Require(rect.anchoredPosition == origin && rect.localScale == Vector3.one && hit.raycastPadding == padding,
                "按钮禁用后位置、缩放或热区未复位");
            node.GetComponent<Button>().interactable = true;
            rect.anchoredPosition = new Vector2(70, -196);
            tween.Point(true, true, 8, 1.02f);
            tween.Advance(.2f);
            tween.Point(false, false, 8, 1.02f);
            tween.Advance(.6f);
            Require(rect.anchoredPosition == new Vector2(70, -196), "筛选重排后退回旧位置");
        }
        finally { UnityEngine.Object.DestroyImmediate(node); }
    }

    // 在真实画布中逐帧进出按钮，避免大步跳到动画终点漏掉累计偏移。
    private static void VerifyButtonPosition(Button button)
    {
        Require(button != null, "缺少待检查的实际按钮");
        var rect = (RectTransform)button.transform;
        var motion = UiMotion.For(button.gameObject);
        Vector2 origin = rect.anchoredPosition;
        Vector3 scale = rect.localScale;
        Vector2 center = origin + Vector2.Scale(rect.rect.center, scale);
        float maxOffset = 0;
        for (int cycle = 0; cycle < 4; cycle++)
        {
            bool mouse = cycle % 2 == 0;
            float dt = 1f / (cycle < 2 ? 60 : 120);
            for (int step = 0; step < 4; step++)
            {
                motion.Point(mouse && step != 3, step == 1, 0, 1.006f);
                int frames = step == 1 ? 6 : Mathf.CeilToInt(.5f / dt);
                for (int frame = 0; frame < frames; frame++)
                {
                    motion.Advance(dt);
                    Vector2 current = rect.anchoredPosition + Vector2.Scale(rect.rect.center, rect.localScale);
                    maxOffset = Mathf.Max(maxOffset, Vector2.Distance(current, center));
                }
            }
        }
        Require(maxOffset < .01f && Vector2.Distance(rect.anchoredPosition, origin) < .01f && rect.localScale == scale,
            button.name + " 连续悬停与按压后发生漂移，最大中心偏差 " + maxOffset + "，起点 " + origin + "，终点 " + rect.anchoredPosition);
    }

    internal static void VerifyMeritText(Text merit)
    {
        UiTypographyChecks.Check(merit, "战报军功");
        var layout = merit.cachedTextGenerator;
        Require(merit.text.Contains("\n余额 ") && layout.lineCount == 2 && layout.fontSizeUsedForBestFit >= 18,
            "军功明细需两行完整显示且不小于 18，实际 " + layout.lineCount + " 行，字号 " + layout.fontSizeUsedForBestFit);
    }

    private static void VerifyFactionTabs(RectTransform root, string prefix, string active)
    {
        foreach (string id in new[] { "all", "shu", "wei", "wu", "qun" })
        {
            Button key = FindButton(root, prefix + id);
            Image face = key.image;
            Sprite expected = GuijinTheme.Face(id == active ? GuijinTheme.Finish.SelectedTab : GuijinTheme.Finish.Tab);
            Require(face && face.isActiveAndEnabled && face.sprite == expected && face.color.a > .9f
                && key.targetGraphic == face && !face.raycastTarget && key.GetComponent<Image>().raycastTarget,
                "阵营切换后可见选中态或热区错误 " + prefix + id);
        }
    }

    private static void VerifyRosterDetails(RectTransform root, GameDatabase db)
    {
        foreach (string id in new[] { "wei", "shu", "wu", "qun", "all" })
        {
            FindButton(root, "筛选阵营_" + id).onClick.Invoke();
            VerifyFactionTabs(root, "筛选阵营_", id);
            Require(CountActiveCards(root, "选将卡_") == db.Heroes.Count(h => id == "all" || h.Faction == id),
                "战前筛选结果异常 " + id);
        }
        Text title = FindText(root, "选将详情");
        Text usage = FindText(root, "选将适合");
        Text role = FindText(root, "选将定位");
        Text metrics = FindText(root, "选将数值");
        Text growth = FindText(root, "选将成长说明");
        var enter = FindButton(root, "进入沙盘  ›");
        Vector3 namePos = title.transform.position, enterPos = enter.transform.position;
        bool ready = enter.interactable;
        foreach (var hero in db.Heroes)
        {
            FindButton(root, "选将卡_" + hero.Id).onClick.Invoke();
            Require(usage.text.Contains(hero.SelectionUseCase) && role.text.Contains(hero.Role) &&
                !metrics.gameObject.activeInHierarchy, hero.Name + " 应优先显示用途和定位");
            foreach (string key in new[] { "选将适合", "选将入阵状态", "选将特点", "选将优点", "选将局限" })
                UiTypographyChecks.Check(FindText(root, key), hero.Name + key);
            FindButton(root, "选将进阶").onClick.Invoke();
            Require(metrics.gameObject.activeInHierarchy && usage.gameObject.activeInHierarchy, "切换进阶不应隐藏用途");
            for (int tier = 1; tier <= 3; tier++)
            {
                FindButton(root, "选将成长" + tier).onClick.Invoke();
                string range = "射界 " + Mathf.RoundToInt(BattleSession.GetMaximumRange(hero, tier));
                Require(role.text.Contains(range) && metrics.text.Contains(range) &&
                    growth.text.Contains(BattleSession.GetGrowthDescription(hero, tier)), hero.Name + " 预览阶位不同步");
                UiTypographyChecks.Check(title, hero.Name + "姓名", true);
                UiTypographyChecks.Check(role, hero.Name + "定位", true);
                Require(title.transform.position == namePos && enter.transform.position == enterPos &&
                    enter.interactable == ready, "切换武将或阶位改变了标题或出阵键");
            }
        }
        FindButton(root, "选将用法").onClick.Invoke();
        Require(!metrics.gameObject.activeInHierarchy, "进阶应能切回用法");
    }

    private static void VerifyDisabledInk(Button key, string expected)
    {
        Require(key != null && !key.interactable, "禁用状态错误 " + expected);
        var label = key.GetComponentInChildren<Text>();
        Require(label && label.text.Contains(expected) && label.color.grayscale >= .65f &&
            key.image.sprite == GuijinTheme.Face(GuijinTheme.Finish.Ink), "墨底状态字不可读 " + expected);
    }

    private static void CheckFaces(RectTransform root)
    {
        var faces = root.GetComponentsInChildren<Image>().Where(i => i.name == "器物漆金面").ToArray();
        Require(faces.Length > 0, "未找到可见按钮漆面");
        foreach (var face in faces)
        {
            var key = face.transform.parent.GetComponent<Button>();
            Require(key != null && key.targetGraphic == face && !face.raycastTarget
                && key.GetComponent<Image>().raycastTarget, "按钮反馈或热区错误 " + face.transform.parent.name);
            if (face.sprite == GuijinTheme.Face(GuijinTheme.Finish.Silk))
                Require(key.GetComponentInChildren<Text>().color.grayscale < .55f, "浅底浅字 " + key.name);
        }
    }

    private static void VerifyStorageFaultTolerance(GameDatabase db)
    {
        var store = new InMemoryMetaStorage();
        var svc1 = new MetaProfileService(store, db);
        svc1.Profile.MeritBalance = 260;
        svc1.Profile.TotalMeritEarned = 260;
        svc1.SetAssistantHero("guan_yu");
        svc1.SaveProfile();
        // 二次保存确保 bak 也保留合法快照
        svc1.Profile.MeritBalance = 320;
        svc1.Profile.TotalMeritEarned = 320;
        svc1.SaveProfile();

        // 破坏主键，应自动从热备键恢复至 260（并保留看板名将选择）
        store.CorruptRaw(MetaProfileService.MainKey, "{corrupted_json!!!");
        var svc2 = new MetaProfileService(store, db);
        Require(svc2.LoadedFromBackup && svc2.MeritBalance == 260 && svc2.AssistantHeroId == "guan_yu", "主键损坏未回退至热备键快照或丢失看板选择");

        // 构造未来高版本存档（SchemaVersion = 99），读取后应进入只读保护态且不覆写原存档
        var futureProfile = MetaProgressionEngine.CreateDefaultProfile();
        futureProfile.SchemaVersion = 99;
        futureProfile.MeritBalance = 777;
        string futurePayload = JsonUtility.ToJson(futureProfile);
        var futureEnv = new MetaSaveEnvelope
        {
            EnvelopeVersion = 1,
            Checksum = MetaProgressionEngine.ComputeChecksum(futurePayload),
            PayloadJson = futurePayload
        };
        string rawFuture = JsonUtility.ToJson(futureEnv);
        store.CorruptRaw(MetaProfileService.MainKey, rawFuture);
        var svc3 = new MetaProfileService(store, db);
        Require(svc3.ReadOnlyFutureVersion, "高版本存档应进入只读安全保护态");
        string roErr;
        Require(!svc3.TryUpgradeDoctrine("doc_off_damage", out roErr), "只读保护态必须拒绝军略写入");
        svc3.SaveProfile();
        Require(store.ReadString(MetaProfileService.MainKey) == rawFuture, "低版本客户端不应覆写高版本存档");

        // 构造未来高版本信封（EnvelopeVersion = 2），应直接受保护而非被当损坏覆盖
        string rawFutureEnv = "{\"EnvelopeVersion\":2,\"Checksum\":0,\"PayloadJson\":\"{}\"}";
        store.CorruptRaw(MetaProfileService.MainKey, rawFutureEnv);
        var svc4 = new MetaProfileService(store, db);
        Require(svc4.ReadOnlyFutureVersion, "高版本信封应直接进入只读保护态");
        svc4.SaveProfile();
        Require(store.ReadString(MetaProfileService.MainKey) == rawFutureEnv, "低版本客户端不应覆写高版本信封");
    }

    private static void VerifyPavilion(UiRefinementChecks.Scene scene, GameDatabase db, string output)
    {
        Image bg = FindRect(scene.Root, "帅帐全景图").GetComponent<Image>();
        Require(bg.sprite != null && bg.sprite.texture.name == "CommandPavilion" && bg.sprite.texture.mipmapCount == 1,
            "帅帐需使用独立原画并保留全景清晰度");
        RectTransform stage = FindRect(scene.Root, "帅帐舞台");
        RectTransform body = FindRect(scene.Root, "看板名将立绘");
        Text title = FindText(scene.Root, "看板名将名称");
        Button next = FindButton(scene.Root, "切换看板下将");
        string first = scene.Flow.Meta.AssistantHeroId;
        var seen = new HashSet<string>();
        for (int i = 0; i < db.Heroes.Count; i++)
        {
            string id = scene.Flow.Meta.AssistantHeroId;
            HeroDefinition hero = db.FindHero(id);
            Sprite sprite = body.GetComponent<Image>().sprite;
            Require(hero != null && seen.Add(id) && title.text == hero.Name && sprite != null, "帅帐换将异常 " + id);
            Vector3 foot = stage.InverseTransformPoint(body.TransformPoint(Vector3.zero));
            float inset = sprite.texture.name == "PvpHeroBodies44" ? 14f / 384f : 0;
            Require(Vector2.Distance(body.pivot, new Vector2(.5f, inset)) < .001f
                && Vector2.Distance((Vector2)foot, new Vector2(543, -853)) < .1f, "看板脚点应对准木台 " + id + " " + foot);
            Require(Mathf.Abs(body.rect.width / body.rect.height - sprite.rect.width / sprite.rect.height) < .001f,
                "看板应等比呈现 " + id);
            if (id == "guan_yu" || id == "diao_chan" || id == "zhang_fei" || id == "lv_bu")
                UiMobileChecks.Capture(scene, 1920, 1080, Path.Combine(output, "01-" + id + "-1920x1080.png"));
            next.onClick.Invoke();
        }
        Require(seen.Count == 44 && scene.Flow.Meta.AssistantHeroId == first, "帅帐未完整轮转 44 将");
        UiMobileChecks.Capture(scene, 1920, 1200, Path.Combine(output, "01-main-menu-1920x1200.png"));
        Debug.Log("帅帐换将与木台脚点通过 " + seen.Count + " 将");
    }

    private static void VerifyHeroPopup(UiRefinementChecks.Scene scene, string output)
    {
        var heroes = scene.Flow.CurrentSession.Heroes.OrderBy(h => h.Position.X).ToArray();
        Require(heroes.Length == 10, "一键布阵后应有十张快捷将牌");
        foreach (var hero in heroes)
        {
            var key = FindButton(scene.Root, "快捷将牌_" + hero.Definition.Id);
            if (!key.gameObject.activeInHierarchy) FindButton(scene.Root, "将牌翻页").onClick.Invoke();
            var tile = (RectTransform)key.transform;
            Vector2 home = tile.anchoredPosition;
            Sprite idle = key.image.sprite;
            // 翻页后先绘制一帧，刚激活的将牌才有有效的 UI 深度。
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            var pointer = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = RectTransformUtility.WorldToScreenPoint(scene.Camera, tile.TransformPoint(tile.rect.center)),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            scene.Raycaster.Raycast(pointer, hits);
            Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == key && key.IsInteractable(),
                "将牌中心不能命中 " + hero.Definition.Id);
            key.OnPointerClick(pointer);
            Require(Vector2.Distance(tile.anchoredPosition, home) < .01f,
                "选中后快捷将牌及热区偏移 " + Vector2.Distance(tile.anchoredPosition, home) + " 像素");
            Require(key.image.sprite != null && key.image.sprite != idle, "选中将牌缺少原地反馈");
            var ground = FindRect(scene.Root, "战场坐标层");
            var popup = FindRect(scene.Root, "武将就地气泡");
            // 保持选中状态切换宽屏和标准屏，不能依赖下一次点击来纠正气泡位置。
            if (hero == heroes[0])
            {
                foreach (int width in new[] { 2400, 1920 })
                    UiMobileChecks.Capture(scene, width, 1080, Path.Combine(output, "11-popup-" + width + "x1080.png"), () => {
                        var post = ground.TransformPoint(new Vector3(hero.Position.X, -hero.Position.Y));
                        var center = popup.TransformPoint(popup.rect.center);
                        Require(popup.gameObject.activeInHierarchy && Mathf.Abs(center.x - post.x) < .01f,
                            width + " 宽屏切换后武将气泡未对齐阵位 " + hero.Definition.Name);
                    });
            }
            FindButton(scene.Root, "气泡关闭").onClick.Invoke();
            Require(Vector2.Distance(tile.anchoredPosition, home) < .01f && key.image.sprite == idle,
                "关闭气泡后将牌位置或样式未恢复");
        }
        Debug.Log("战役快捷将牌两页共 " + heroes.Length + " 张，中心命中、选中不移位、关闭复位均通过");
    }

    private static void DeployAndStart(UiRefinementChecks.Scene scene, string output)
    {
        Button autoDeploy = scene.Root.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
        if (autoDeploy != null && autoDeploy.interactable) autoDeploy.onClick.Invoke();
        scene.Flow.Tick(0f);
        VerifyHeroPopup(scene, output);
        Button mainOp = FindButton(scene.Root, "战场主操作");
        Require(mainOp != null, "缺少开战主按钮");
        mainOp.onClick.Invoke();
    }

    private static int CountActiveCards(RectTransform root, string prefix)
    {
        return root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static void VerifyHorizontalNonOverlap(RectTransform a, RectTransform b, RectTransform c, RectTransform d)
    {
        Require(a != null && b != null && c != null && d != null, "缺少主大厅 4 联入口 RectTransform");
        Require(a.anchoredPosition.x + a.sizeDelta.x < b.anchoredPosition.x, "山河舆图与名将录入口重叠");
        Require(b.anchoredPosition.x + b.sizeDelta.x < c.anchoredPosition.x, "名将录与军功簿入口重叠");
        Require(c.anchoredPosition.x + c.sizeDelta.x < d.anchoredPosition.x, "军功簿与军略入口重叠");
    }

    private static Button FindButton(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
    }

    private static Text FindText(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.gameObject.name == name);
    }

    private static Image FindImage(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Image>(true).FirstOrDefault(img => img.gameObject.name == name);
    }

    private static RectTransform FindRect(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
