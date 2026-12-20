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
        string output = Path.GetFullPath("../docs/ui/runtime-mobile-b3-20261217/meta");
        Directory.CreateDirectory(output);

        TextAsset json = Resources.Load<TextAsset>("Game/database-meta");
        if (json == null) throw new InvalidOperationException("缺少 Game/database-meta.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(json.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count > 0) throw new InvalidOperationException("Meta 配置校验失败：" + string.Join("; ", errors.ToArray()));
        Require(db.Heroes.Count == 44 && db.Meta != null && db.Meta.Enabled && db.Meta.Doctrines.Count == 12 && db.Meta.Achievements.Count == 20,
            "预期 44 将 + 12 军略 + 20 成就");

        VerifyStorageFaultTolerance(db);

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
                Require(FindButton(scene.Root, "主菜单军功胶囊") == null && FindButton(scene.Root, "主菜单名将录") == null
                    && FindButton(scene.Root, "主菜单军功簿") == null && FindButton(scene.Root, "主菜单军略") == null
                    && FindRect(scene.Root, "军功红点") == null, "启动封面不应混入主大厅军功胶囊/Dock/红点");
                Capture(scene, 1920, 1080, Path.Combine(output, "00-title-screen-1920x1080.png"));
                Capture(scene, 2400, 1080, Path.Combine(output, "00b-title-screen-2400x1080.png"));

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
                VerifyHorizontalNonOverlap(
                    mapEntry.GetComponent<RectTransform>(),
                    rosterEntry.GetComponent<RectTransform>(),
                    achEntry.GetComponent<RectTransform>(),
                    docEntry.GetComponent<RectTransform>());
                Capture(scene, 1920, 1080, Path.Combine(output, "01-main-menu-1920x1080.png"));
                Capture(scene, 2400, 1080, Path.Combine(output, "02-main-menu-2400x1080.png"));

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
                Require(shuCards == 11, "名将录筛选蜀阵营应为 11 将，实际=" + shuCards);
                FindButton(scene.Root, "名将录阶位_3").onClick.Invoke();
                FindButton(scene.Root, "名将录阵营_all").onClick.Invoke();
                Capture(scene, 1920, 1080, Path.Combine(output, "03-meta-roster-1920x1080.png"));
                scene.Flow.HandleBack();
                Require(scene.Flow.PageKind == "Main", "名将录返回应回到 Main");

                // 3. 实战通关黄巾，验证结算页军功收益、可领成就与名将生涯更新
                LevelDefinition hj = db.FindLevel("huangjin");
                var roster = new List<string>(hj.RecommendedRoster);
                scene.Flow.BeginBattle(hj, roster);
                BattleSession session = scene.Flow.CurrentSession;
                DeployAndStart(scene);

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
                Capture(scene, 1920, 1080, Path.Combine(output, "04-battle-result-merit-1920x1080.png"));

                // 4. 返回主菜单校验红点 -> 进军功簿一键领取
                scene.Flow.ShowMainMenu();
                Require(FindRect(scene.Root, "军功红点") != null, "有可领成就时主菜单军功簿应显示红点");
                FindButton(scene.Root, "主菜单军功簿").onClick.Invoke();
                Require(scene.Flow.PageKind == "MetaAchievements", "应进入军功簿页面");
                Image achListBg = FindImage(scene.Root, "军功列表底");
                Require(achListBg != null && achListBg.raycastTarget, "军功簿列表底必须启用 raycastTarget 以支持拖拽与滚轮滚动");
                Capture(scene, 1920, 1080, Path.Combine(output, "05-meta-achievements-claimable-1920x1080.png"));

                int balBeforeClaim = scene.Flow.Meta.MeritBalance;
                Button claimAll = FindButton(scene.Root, "军功一键领取全部");
                Require(claimAll != null && claimAll.interactable, "一键领取全部按钮应可点击");
                claimAll.onClick.Invoke();
                Require(scene.Flow.Meta.ClaimableAchievementCount == 0 && scene.Flow.Meta.MeritBalance > balBeforeClaim,
                    "一键领取后可领成就应清零且军功余额增加");
                Capture(scene, 1920, 1080, Path.Combine(output, "07-meta-achievements-claimed-stamp-1920x1080.png"));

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
                Capture(scene, 1920, 1080, Path.Combine(output, "06-meta-doctrine-upgraded-1920x1080.png"));

                // 切换净阵再切回
                FindButton(scene.Root, "军略净阵开关").onClick.Invoke();
                Require(!scene.Flow.Meta.DoctrineEnabled && !scene.Flow.IsMetaBonusActiveForBattle(), "切净阵后应关闭局外军略生效");
                FindButton(scene.Root, "军略净阵开关").onClick.Invoke();
                Require(scene.Flow.Meta.DoctrineEnabled && scene.Flow.IsMetaBonusActiveForBattle(), "切回后应恢复局外军略生效");

                // 免费一键重置守恒
                FindButton(scene.Root, "军略免费重置").onClick.Invoke();
                Require(scene.Flow.Meta.InvestedMerit == 0 && scene.Flow.Meta.MeritBalance == balBeforeUpgrade,
                    "免费重置应全额返还军功");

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

    private static void DeployAndStart(UiRefinementChecks.Scene scene)
    {
        Button autoDeploy = scene.Root.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null && b.GetComponentInChildren<Text>(true).text.Contains("一键布阵"));
        if (autoDeploy != null && autoDeploy.interactable) autoDeploy.onClick.Invoke();
        scene.Flow.Tick(0f);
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

    private static void Capture(UiRefinementChecks.Scene scene, int width, int height, string file)
    {
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousCamera = scene.Camera.targetTexture;
        float previousAspect = scene.Camera.aspect;
        Texture2D pixels = null;
        try
        {
            foreach (var layout in scene.Root.GetComponentsInChildren<HubLayout>()) layout.Refresh();
            scene.Camera.targetTexture = target;
            scene.Camera.aspect = (float)width / height;
            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
