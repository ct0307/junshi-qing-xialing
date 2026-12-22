using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// G04：使用真实界面与内存存档对 G01–G03 的目录容错、预览/全卷/关闭开关做独立验收。
// 所有进度、Meta 与演武存储都在内存中，教学与提示持久化用 try/finally 保护。
public static class UiStoryChecks
{
    private const string RuntimeBatchRoot = "../docs/ui/runtime-story-v1";

    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("缺少可用图形设备，StoryV1 不用空图代替验收。");
        string batch = CreateBatchDirectory();
        string previewDir = Path.Combine(batch, "preview");
        string fullDir = Path.Combine(batch, "full");
        string offDir = Path.Combine(batch, "off");
        BattleView.SuppressStratagemHintPersistence = true;
        BattleView.SuppressOnboardingPersistence = true;
        try
        {
            GameDatabase database = LoadDatabase();
            TextAsset storyAsset = Resources.Load<TextAsset>("Game/Story/guijin-v1");
            Require(storyAsset != null, "缺少 Game/Story/guijin-v1.json");
            string fullJson = storyAsset.text;
            string runtimeJson = ReplaceOnce(fullJson, "\"PreviewOnly\": false", "\"PreviewOnly\": true");
            StoryCatalog preview = VerifyCatalogTolerance(database, runtimeJson);
            StoryCatalog full = StoryCatalog.Parse(fullJson, database);
            Require(full.Enabled && !full.PreviewOnly && full.ChapterCount == 5, "PreviewOnly=false 正式目录解析失败");

            VerifyPreviewScene(database, preview, previewDir);
            VerifyFullAndOldSave(database, full, fullDir);
            VerifyDisabledCatalogsAndClosedBaseline(database, preview, runtimeJson, offDir);
            VerifyMetaDisabled(database, preview, offDir);
            VerifyStoryBookPreview(database, preview, previewDir);
            VerifyStoryBookLongText(database, runtimeJson, previewDir);
            VerifyStoryResultSource(database, preview, previewDir);
            VerifyStoryHubEntry(database, preview, previewDir);
            VerifyStoryHubAssistant(database, preview, full, runtimeJson, previewDir);
            VerifyStoryHubDestinations(database, preview, full, previewDir);
            VerifyStoryPrepLayout(database, preview, previewDir);
            VerifyStoryPrepLifecycle(database, preview, full, previewDir);
            VerifyStoryResultFlow(database, preview, full, runtimeJson, previewDir);
            VerifyPreviewJourney(database, preview, previewDir);
            VerifyWholeScroll(database, full, fullDir);
            VerifyStoryIntelAndSeals(database, preview, full, fullDir);
            VerifyStoryFullAcceptance(database, full, fullJson, fullDir);
            VerifyStoryCollectionPilot(database, full, fullDir);
            VerifyStoryCollectionNight(database, full);
            VerifyCollectionBatches(database, full, preview, fullDir);
            Debug.Log("StoryV1 验收通过：目录容错、预览/全卷、关闭与损坏目录、Meta 关闭、普通读档只读、无故事封面/帅帐/出征、G05 阅读层独立开关与射线拦截、G06 帅帐入口/静默提示/三分辨率/看板交互与原三击开战、G07 备战委托布局/生命周期/重试/演武隔离，以及 G08 战报入口/判定表/全领翻页开关信件/重复提交均通过。批次=" + batch);
        }
        finally
        {
            BattleView.SuppressStratagemHintPersistence = false;
            BattleView.SuppressOnboardingPersistence = false;
            CopyUnityLog(batch);
        }
    }

    private static StoryCatalog VerifyCatalogTolerance(GameDatabase db, string json)
    {
        StoryCatalog preview = StoryCatalog.Parse(json, db);
        Require(preview.Enabled && preview.PreviewOnly && preview.SchemaVersion == 1 && preview.ChapterCount == 5,
            "预览目录基本字段不符");
        foreach (string id in StoryProgress.LevelIds) Require(preview.HasChapter(id), "预览目录缺章：" + id);
        StoryChapterData huangjin = preview.FindChapter("huangjin");
        Require(huangjin != null && huangjin.Speaker == "阿禾" && huangjin.ObjectId == "bowl"
            && huangjin.ObjectName == "陶碗" && huangjin.BossId == "zhang_jiao" && huangjin.BossLine.Length > 0
            && huangjin.Before.Contains("陶碗") && huangjin.Perfect.Length > 0, "黄巾章节解析不符");
        Require(preview.Prologue.Title == "一张错了三年的军图" && preview.Prologue.Body.Length > 0
            && preview.Interim.Title == "缓兵一夜" && preview.Ending.Title == "归津有人"
            && preview.Extra.Title == "第五只碗" && preview.Hub.NewGame.Length > 0, "整卷文本解析不符");
        Require(preview.FindChapter("hulao").ObjectName == "车牌" && preview.FindChapter("guandu").ObjectName == "量斗"
            && preview.FindChapter("chibi").ObjectName == "船钉" && preview.FindChapter("finale").ObjectName == "军图",
            "五章物件映射不符");

        AssertDisabled(StoryCatalog.Parse("{ broken json", db), "损坏 JSON");
        AssertDisabled(StoryCatalog.Parse("", db), "空目录");
        AssertDisabled(StoryCatalog.Parse(ReplaceOnce(json, "\"Enabled\": true", "\"Enabled\": false"), db), "Enabled=false");
        AssertDisabled(StoryCatalog.Parse(ReplaceOnce(json, "\"SchemaVersion\": 1", "\"SchemaVersion\": 2"), db), "未知版本");

        string missingChapterJson = ReplaceOnce(json, "\"LevelId\": \"hulao\"", "\"LevelId\": \"removed\"");
        StoryCatalog missingChapter = StoryCatalog.Parse(missingChapterJson, db);
        Require(missingChapter.Enabled && missingChapter.ChapterCount == 4
            && !missingChapter.HasChapter("hulao") && missingChapter.FindChapter("hulao") == null,
            "缺单章应只隔离该章");
        Require(missingChapter.HasChapter("huangjin") && missingChapter.HasChapter("guandu")
            && missingChapter.HasChapter("chibi") && missingChapter.HasChapter("finale"),
            "缺单章不应影响其他章节");

        string duplicateJson = ReplaceOnce(json, "\"LevelId\": \"guandu\"", "\"LevelId\": \"chibi\"");
        StoryCatalog duplicate = StoryCatalog.Parse(duplicateJson, db);
        Require(duplicate.Enabled && duplicate.ChapterCount == 3,
            "重复 ID 应隔离全部冲突条目且不影响其他章，实际章节数=" + duplicate.ChapterCount);
        Require(!duplicate.HasChapter("chibi") && duplicate.FindChapter("chibi") == null && !duplicate.HasChapter("guandu"),
            "重复 ID 的全部冲突项都必须隔离，不得按最后一条覆盖");
        Require(duplicate.HasChapter("huangjin") && duplicate.HasChapter("hulao") && duplicate.HasChapter("finale"),
            "重复 ID 不应移除其他章节");

        string missingPerfectJson = ReplaceOnce(json,
            "\"Perfect\": \"" + huangjin.Perfect + "\"", "\"Perfect\": \"\"");
        StoryCatalog missingPerfect = StoryCatalog.Parse(missingPerfectJson, db);
        StoryChapterData noPerfect = missingPerfect.FindChapter("huangjin");
        Require(missingPerfect.Enabled && noPerfect != null && noPerfect.Perfect.Length == 0, "缺加笔应省略");
        Require(noPerfect.Before.Length > 0 && noPerfect.Before != StoryCatalog.MissingPageText
            && noPerfect.After.Length > 0 && noPerfect.Win.Length > 0, "缺加笔不应影响正文");

        string illegalBossJson = ReplaceOnce(json, "\"BossId\": \"zhang_jiao\"", "\"BossId\": \"cao_cao\"");
        StoryCatalog illegalBoss = StoryCatalog.Parse(illegalBossJson, db);
        StoryChapterData noQuote = illegalBoss.FindChapter("huangjin");
        Require(illegalBoss.Enabled && noQuote != null && noQuote.BossId.Length == 0 && noQuote.BossLine.Length == 0,
            "非法敌将应只去掉引语并保留章节");
        Require(noQuote.Before.Length > 0 && noQuote.Win.Length > 0 && noQuote.After.Length > 0
            && noQuote.Prep.Length > 0 && noQuote.Title.Length > 0, "非法敌将不应阻断章节其他内容");

        string missingBodyJson = ReplaceOnce(json, "\"Before\": \"" + huangjin.Before + "\"", "\"Before\": \"\"");
        StoryCatalog missingBody = StoryCatalog.Parse(missingBodyJson, db);
        StoryChapterData noBody = missingBody.FindChapter("huangjin");
        Require(missingBody.Enabled && noBody != null && noBody.Before == StoryCatalog.MissingPageText,
            "缺正文应显示“此页暂缺”");
        Require(noBody.After.Length > 0 && noBody.After != StoryCatalog.MissingPageText,
            "缺正文不应污染其他字段");
        return preview;
    }

    private static void AssertDisabled(StoryCatalog catalog, string label)
    {
        Require(!catalog.Enabled && catalog.ChapterCount == 0 && catalog.Chapters.Count == 0
            && !catalog.HasChapter("huangjin") && catalog.FindChapter("huangjin") == null,
            label + " 应返回 Enabled=false 的空目录");
        Require(catalog.Prologue != null && catalog.Interim != null && catalog.Ending != null
            && catalog.Extra != null && catalog.Hub != null, label + " 不得返回半初始化对象");
    }

    private static void VerifyPreviewScene(GameDatabase db, StoryCatalog preview, string output)
    {
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            Require(scene.Flow.PageKind == "Title" && FindButton(scene.Root, "启动进入大厅") != null, "启动封面缺失");
            Require(!scene.Flow.StoryEnabled && scene.Flow.StoryContent == null, "未 InitializeStory 前剧情应保持关闭");
            StorySnapshot rejected;
            Require(!scene.Flow.TryCaptureStory("huangjin", out rejected) && rejected == null,
                "未 InitializeStory 时不应捕获快照");
            Shot(scene, 1920, 1080, Path.Combine(output, "title-preview.png"));

            scene.Flow.InitializeStory(preview);
            Require(scene.Flow.StoryEnabled && ReferenceEquals(scene.Flow.StoryContent, preview),
                "预览目录 InitializeStory 未启用");
            StorySnapshot snapshot;
            Require(scene.Flow.TryCaptureStory("huangjin", out snapshot) && snapshot != null, "预览应允许黄巾快照");
            Require(snapshot.TokenCount == 0 && !snapshot.HasClear("huangjin") && snapshot.MissingTokenIds.Count == 4,
                "空档预览快照不应虚构进度");
            StorySnapshot other;
            Require(!scene.Flow.TryCaptureStory("hulao", out other) && other == null, "预览不得读取其他关卡快照");
            Require(!scene.Flow.TryCaptureStory("unknown", out other) && other == null, "未知关卡快照应拒绝");

            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "预览初始化后帅帐入口不可用");
            Shot(scene, 1920, 1080, Path.Combine(output, "hub-preview.png"));
            Button deploy = FindButton(scene.Root, "大厅出征");
            Require(deploy != null, "帅帐缺少大厅出征");
            deploy.onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10, "预览模式出征布阵失败");
            Shot(scene, 1920, 1080, Path.Combine(output, "prep-preview.png"));
            Button start = FindButton(scene.Root, "战场主操作");
            Require(start != null, "备战缺少开战入口");
            start.onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Running, "预览模式无法开战");
        }
    }

    private static void VerifyFullAndOldSave(GameDatabase db, StoryCatalog full, string output)
    {
        var progressValues = new Dictionary<string, int>();
        progressValues["yanyi.clear.huangjin"] = 1;
        progressValues["yanyi.clear.hulao"] = 1;
        progressValues["yanyi.clear.guandu"] = 1;
        int progressWrites = 0;
        int progressSaves = 0;
        GameProgress progress = new GameProgress(
            (key, fallback) => { int value; return progressValues.TryGetValue(key, out value) ? value : fallback; },
            (key, value) => { progressWrites++; progressValues[key] = value; },
            () => { progressSaves++; });

        var storage = new CountingMetaStorage();
        var seed = new MetaProfileService(storage, db, progress);
        seed.Profile.PerfectLevelIds.Clear();
        seed.Profile.PerfectLevelIds.Add("huangjin");
        // 未通关的完美孤条应被快照构建过滤。
        seed.Profile.PerfectLevelIds.Add("chibi");
        seed.SaveProfile();
        storage.ResetCounts();

        var meta = new MetaProfileService(storage, db, progress);
        storage.ResetCounts();
        progressWrites = 0;
        progressSaves = 0;

        using (var scene = new UiRefinementChecks.Scene(db, progress, meta))
        {
            Require(scene.Flow.PageKind == "Title", "普通读档启动应停在封面");
            scene.Flow.InitializeStory(full);
            Require(scene.Flow.StoryEnabled, "正式目录 InitializeStory 未启用");
            StorySnapshot snapshot;
            Require(scene.Flow.TryCaptureStory("huangjin", out snapshot) && snapshot != null, "普通读档应可捕获黄巾快照");
            Require(snapshot.TokenCount == 3 && snapshot.HasClear("huangjin") && snapshot.HasClear("hulao")
                && snapshot.HasClear("guandu") && !snapshot.HasClear("chibi") && !snapshot.HasClear("finale"),
                "普通读档通关位复制不符");
            Require(snapshot.HasPerfect("huangjin") && !snapshot.HasPerfect("chibi") && !snapshot.HasPerfect("hulao"),
                "普通读档完美集合应过滤未通关孤条");
            Require(SameSequence(snapshot.MissingTokenIds, "chibi")
                && SameSequence(snapshot.MissingPerfectIds, "hulao", "guandu", "chibi", "finale"),
                "普通读档缺项不符");
            Require(!snapshot.HasInterim && !snapshot.HasEnding && !snapshot.HasExtra, "普通读档不应误判结局");
            StorySnapshot other;
            Require(scene.Flow.TryCaptureStory("chibi", out other) && other != null, "正式模式下应允许其他关卡快照");
            Require(storage.Writes == 0 && storage.Saves == 0 && progressWrites == 0 && progressSaves == 0,
                "只读捕获不得写回成绩或存档（Meta写=" + storage.Writes + "，Meta存=" + storage.Saves
                + "，Progress写=" + progressWrites + "，Progress存=" + progressSaves + "）");
            Shot(scene, 1920, 1080, Path.Combine(output, "old-save-title.png"));
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "普通读档帅帐不可用");
            Shot(scene, 1920, 1080, Path.Combine(output, "old-save-hub.png"));

            // G05 全卷模式：旧档进入独立阅读层，八项目录、回信正文与完美加笔、未解锁只显示条件。
            Require(scene.Flow.TryOpenStory("huangjin", true), "全卷模式旧档应能打开黄巾回信");
            RectTransform overlay = scene.Flow.StoryOverlay;
            Require(overlay != null && overlay.name == StoryBookView.OverlayName, "阅读层根节点命名错误");
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                "全卷旧档打开应落在黄巾回信");
            string[] expectedNavs =
            {
                "StoryNav_prologue", "StoryNav_huangjin", "StoryNav_hulao", "StoryNav_guandu",
                "StoryNav_chibi", "StoryNav_finale", "StoryNav_ending", "StoryNav_extra",
            };
            Button[] fullNavs = overlay.GetComponentsInChildren<Button>(true)
                .Where(button => button.name.StartsWith(StoryBookView.NavPrefix, StringComparison.Ordinal)).ToArray();
            Require(fullNavs.Length == 8, "全卷左栏应为八项，实际 " + fullNavs.Length);
            foreach (string navName in expectedNavs)
            {
                Button nav = FindButton(overlay, navName);
                Require(nav != null && ((RectTransform)nav.transform).rect.height <= 88f, "全卷目录项缺失或行高超过 88：" + navName);
            }
            StoryChapterData fullHuangjin = full.FindChapter("huangjin");
            Text fullTitle = FindText(overlay, "StoryTitle");
            Text fullBody = FindText(overlay, "StoryBody");
            Text fullCondition = FindText(overlay, StoryBookView.ConditionName);
            Require(fullTitle != null && fullTitle.text == fullHuangjin.Title, "全卷回信标题不符");
            Require(fullBody != null && fullBody.gameObject.activeInHierarchy
                && fullBody.text.Contains(fullHuangjin.After) && fullBody.text.Contains(fullHuangjin.Perfect),
                "旧档回信应包含正文与完美加笔");
            Require(fullCondition != null && !fullCondition.gameObject.activeSelf, "已解锁回信不应显示锁定条件");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-after.png"));

            RaycastClick(scene, FindButton(overlay, "StoryNav_chibi"));
            Require(scene.Flow.StoryPageId == "chibi" && !scene.Flow.StoryShowingAfter, "未胜赤壁应默认打开旧事");
            Require(FindText(overlay, "StoryBody").text.Contains(full.FindChapter("chibi").Before), "赤壁旧事正文不符");
            RaycastClick(scene, FindButton(overlay, StoryBookView.ToggleName));
            Text lockedCondition = FindText(overlay, StoryBookView.ConditionName);
            Require(scene.Flow.StoryShowingAfter && lockedCondition.gameObject.activeInHierarchy
                && lockedCondition.text.Contains("守下") && lockedCondition.text.Contains("赤壁两岸"),
                "未解锁回信应只显示条件");
            Text lockedBody = FindText(overlay, "StoryBody");
            Require(!lockedBody.gameObject.activeInHierarchy
                && !lockedBody.text.Contains(full.FindChapter("chibi").After),
                "锁定回信不得显示或泄露回信正文");

            RaycastClick(scene, FindButton(overlay, "StoryNav_ending"));
            Require(scene.Flow.StoryPageId == "ending", "应切到终章页签");
            Text endingCondition = FindText(overlay, StoryBookView.ConditionName);
            Require(endingCondition.gameObject.activeInHierarchy && endingCondition.text.Length > 0,
                "未解锁终章应显示条件与缺项提示");
            Require(!FindText(overlay, "StoryBody").gameObject.activeInHierarchy, "未解锁终章不得显示正文");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-ending-locked.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Main", "关闭全卷阅读层应回到帅帐");
            Require(storage.Writes == 0 && storage.Saves == 0 && progressWrites == 0 && progressSaves == 0,
                "阅读与翻页不得写回成绩或存档（Meta写=" + storage.Writes + "，Meta存=" + storage.Saves
                + "，Progress写=" + progressWrites + "，Progress存=" + progressSaves + "）");
        }
    }

    private static void VerifyDisabledCatalogsAndClosedBaseline(GameDatabase db, StoryCatalog preview, string json, string output)
    {
        StoryCatalog[] disabledCatalogs =
        {
            StoryCatalog.Disabled(),
            StoryCatalog.Parse("{ broken json", db),
            StoryCatalog.Parse("", db),
            StoryCatalog.Parse(ReplaceOnce(json, "\"Enabled\": true", "\"Enabled\": false"), db),
            StoryCatalog.Parse(ReplaceOnce(json, "\"SchemaVersion\": 1", "\"SchemaVersion\": 9"), db),
        };
        string[] labels = { "Disabled()", "损坏 JSON", "空目录", "开关关闭", "未知版本" };
        for (int i = 0; i < disabledCatalogs.Length; i++)
        {
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                Require(!scene.Flow.StoryEnabled && scene.Flow.StoryContent == null, labels[i] + "：未初始化时应关闭");
                scene.Flow.InitializeStory(disabledCatalogs[i]);
                Require(!scene.Flow.StoryEnabled && scene.Flow.StoryContent == null,
                    labels[i] + "：关闭/故障目录不应开启剧情");
                StorySnapshot snapshot;
                Require(!scene.Flow.TryCaptureStory("huangjin", out snapshot) && snapshot == null,
                    labels[i] + "：关闭/故障目录不得捕获快照");
            }
        }

        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            Require(scene.Flow.StoryEnabled, "有效预览目录应开启");
            scene.Flow.InitializeStory(StoryCatalog.Disabled());
            Require(!scene.Flow.StoryEnabled && scene.Flow.StoryContent == null, "切换到关闭目录应关闭剧情");

            // 无故事时原封面 -> 帅帐 -> 出征 -> 开战流程保持可用。
            Require(scene.Flow.PageKind == "Title", "无故事场景应按原流程停在封面");
            Button enter = FindButton(scene.Root, "启动进入大厅");
            Require(enter != null, "无故事封面缺少进入大厅");
            Shot(scene, 1920, 1080, Path.Combine(output, "title-no-story.png"));
            enter.onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "无故事时帅帐不可用");
            Shot(scene, 1920, 1080, Path.Combine(output, "hub-no-story.png"));
            Button deploy = FindButton(scene.Root, "大厅出征");
            Require(deploy != null, "无故事帅帐缺少出征入口");
            deploy.onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10, "无故事时出征布阵失败");
            Shot(scene, 1920, 1080, Path.Combine(output, "prep-no-story.png"));
            Button start = FindButton(scene.Root, "战场主操作");
            Require(start != null, "无故事备战缺少开战入口");
            start.onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Running, "无故事时无法开战");
            Shot(scene, 1920, 1080, Path.Combine(output, "battle-no-story.png"));
        }
    }

    private static void VerifyMetaDisabled(GameDatabase db, StoryCatalog preview, string output)
    {
        GameDatabase noMeta = JsonUtility.FromJson<GameDatabase>(JsonUtility.ToJson(db));
        noMeta.Meta.Enabled = false;
        using (var scene = new UiRefinementChecks.Scene(noMeta))
        {
            Require(scene.Flow.PageKind == "Main", "关闭 Meta 时应走原有主菜单流程");
            Require(scene.Flow.Meta != null && !scene.Flow.Meta.MetaEnabled, "关闭 Meta 夹具未生效");
            scene.Flow.InitializeStory(preview);
            Require(!scene.Flow.StoryEnabled && scene.Flow.StoryContent == null, "Meta 未启用时剧情不得开启");
            StorySnapshot snapshot;
            Require(!scene.Flow.TryCaptureStory("huangjin", out snapshot) && snapshot == null,
                "Meta 未启用时不得捕获快照");
            Shot(scene, 1920, 1080, Path.Combine(output, "meta-disabled-main.png"));
        }
    }

    private static void VerifyStoryBookPreview(GameDatabase db, StoryCatalog preview, string output)
    {
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            Require(scene.Flow.StoryEnabled, "阅读层验收夹具未启用剧情");
            Require(!scene.Flow.TryOpenStory("huangjin", false), "封面页不得打开阅读层");
            Require(!scene.Flow.StoryOpen && !HasStoryOverlay(scene.Root), "封面拒绝后不应残留阅读层");

            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "应进入帅帐");
            RectTransform page = scene.Root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "页面");
            var probeGo = new GameObject("G05底层滚动探针", typeof(RectTransform), typeof(Image));
            RectTransform probe = (RectTransform)probeGo.transform;
            probe.SetParent(page, false);
            probe.anchorMin = probe.anchorMax = probe.pivot = new Vector2(0, 1);
            probe.anchoredPosition = new Vector2(18f, -132f);
            probe.sizeDelta = new Vector2(220f, 120f);
            Image probeImage = probeGo.GetComponent<Image>();
            probeImage.color = new Color(1f, 1f, 1f, 0f);
            probeImage.raycastTarget = false;
            Vector2 probePosition = probe.anchoredPosition;

            Button backgroundDeploy = FindButton(scene.Root, "大厅出征");
            Require(backgroundDeploy != null, "帅帐缺少大厅出征背景按钮");
            Require(scene.Flow.TryOpenStory("huangjin", false), "帅帐应能独立打开黄巾旧事");
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && !scene.Flow.StoryShowingAfter,
                "初始应显示黄巾旧事");
            RectTransform overlay = scene.Flow.StoryOverlay;
            Require(overlay != null && overlay.name == StoryBookView.OverlayName, "阅读层顶层命名错误");
            Require(overlay.parent == scene.Root && overlay.GetSiblingIndex() == scene.Root.childCount - 1,
                "阅读层应由 flow root 创建并位于页面与结算层之后");
            Require(scene.Root.GetComponentsInChildren<Transform>(true).Count(t => t.name == StoryBookView.OverlayName) == 1,
                "打开后应只有一个阅读层");
            Require(!scene.Flow.TryOpenStory("prologue", false) && !scene.Flow.TryOpenStory("huangjin", true),
                "已有阅读层时必须拒绝双开");
            Require(scene.Root.GetComponentsInChildren<Transform>(true).Count(t => t.name == StoryBookView.OverlayName) == 1
                && ReferenceEquals(scene.Flow.StoryOverlay, overlay), "双开不得替换或叠加阅读层");

            Button[] navs = overlay.GetComponentsInChildren<Button>(true)
                .Where(button => button.name.StartsWith(StoryBookView.NavPrefix, StringComparison.Ordinal)).ToArray();
            Require(navs.Length == 2, "预览左栏应只见两项，实际 " + navs.Length);
            Require(FindButton(overlay, "StoryNav_prologue") != null && FindButton(overlay, "StoryNav_huangjin") != null,
                "预览左栏应有序章与黄巾");
            foreach (string hidden in new[] { "hulao", "guandu", "chibi", "finale", "ending", "extra" })
                Require(FindButton(overlay, "StoryNav_" + hidden) == null, "预览左栏不应出现 " + hidden);
            foreach (Button nav in navs)
                Require(((RectTransform)nav.transform).rect.height <= 88f, "目录每行高度不得超过 88：" + nav.name);

            Button close = FindButton(overlay, StoryBookView.CloseName);
            Button toggle = FindButton(overlay, StoryBookView.ToggleName);
            Text title = FindText(overlay, "StoryTitle");
            Text objectMark = FindText(overlay, "StoryObjectMark");
            Text speaker = FindText(overlay, "StorySpeaker");
            Text body = FindText(overlay, StoryBookView.BodyName);
            Text quote = FindText(overlay, "StoryQuote");
            Text condition = FindText(overlay, StoryBookView.ConditionName);
            Require(close != null && ((RectTransform)close.transform).rect.width >= 120f
                && ((RectTransform)close.transform).rect.height >= 72f, "StoryClose 至少 120×72");
            Require(toggle != null && title != null && objectMark != null && speaker != null
                && body != null && quote != null && condition != null, "阅读层缺少固定查找名称");
            Require(body.fontSize >= 26 && title.fontSize >= 34, "正文或标题字号低于下限");
            StoryChapterData huangjin = preview.FindChapter("huangjin");
            Require(title.text == huangjin.Title && objectMark.text == huangjin.ObjectName
                && speaker.text == huangjin.Speaker && body.text == huangjin.Before
                && quote.text.Contains("张角") && quote.text.Contains(huangjin.BossLine), "黄巾旧事应注明张角的引语");
            Require(body.gameObject.activeInHierarchy && !condition.gameObject.activeSelf, "旧事视图不应显示条件");
            Require(toggle.gameObject.activeInHierarchy && toggle.GetComponentInChildren<Text>().text == "看回信",
                "旧事底部切换应指向回信");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-before.png"));

            // 真实射线验证：遮罩盖住背景按钮，阅读层按钮自身可命中。
            RequireRaycastBlocked(scene, overlay, backgroundDeploy);
            RaycastClick(scene, toggle);
            Require(scene.Flow.StoryShowingAfter, "切换后应进入回信侧");
            Require(condition.gameObject.activeInHierarchy && condition.text.Contains("守下")
                && condition.text.Contains("黄巾演武") && condition.text.Contains(huangjin.Speaker),
                "锁定回信只显示条件");
            Require(!body.gameObject.activeInHierarchy && body.text.Length == 0
                && !body.text.Contains(huangjin.After), "锁定回信不得泄露回信正文");
            Require(!quote.gameObject.activeInHierarchy && quote.text.Length == 0, "锁定回信不应显示引语");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-locked.png"));
            RaycastClick(scene, toggle);
            Require(!scene.Flow.StoryShowingAfter && body.gameObject.activeInHierarchy
                && body.text == huangjin.Before && !condition.gameObject.activeSelf, "应可切回旧事");

            RaycastClick(scene, FindButton(overlay, "StoryNav_prologue"));
            Require(scene.Flow.StoryPageId == "prologue" && title.text == preview.Prologue.Title
                && body.text == preview.Prologue.Body && !toggle.gameObject.activeInHierarchy
                && !condition.gameObject.activeSelf, "序章页面内容不符");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-prologue.png"));

            // 系统返回最先只关阅读层，来源页与底层滚动探针保持不变。
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && scene.Flow.StoryOverlay == null && scene.Flow.StoryPageId == null,
                "系统返回应只关闭阅读层");
            Require(scene.Flow.PageKind == "Main", "关闭阅读层后 PageKind 应保持 Main");
            Require(page != null && page.gameObject.activeInHierarchy && probe != null
                && probe.parent == page && probe.anchoredPosition == probePosition,
                "关闭后不得重建来源页或改动底层滚动位置");
            Require(!HasStoryOverlay(scene.Root), "关闭后不应残留 StoryOverlay");
            Require(FindButton(scene.Root, "大厅出征") != null
                && FindButton(scene.Root, "大厅出征").gameObject.activeInHierarchy, "关闭后帅帐原有入口应可用");

            // StoryClose 按钮真实射线关闭。
            Require(scene.Flow.TryOpenStory("huangjin", false), "重开阅读层失败");
            Button closeAgain = FindButton(scene.Root, StoryBookView.CloseName);
            RaycastClick(scene, closeAgain);
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Main" && !HasStoryOverlay(scene.Root),
                "StoryClose 应只关闭阅读层");

            // 直接换页：NewPage 在 CloseModal 前清理阅读层，无残留。
            Require(scene.Flow.TryOpenStory("huangjin", false), "直接换页前重开阅读层失败");
            scene.Flow.ShowLevels();
            Require(scene.Flow.PageKind == "Levels" && !scene.Flow.StoryOpen && !HasStoryOverlay(scene.Root),
                "NewPage 直接换页后不应残留阅读层");

            // Intel 页允许打开；返回只关书，再次返回才走原情报页返回。
            scene.Flow.ShowIntel(db.FindLevel("huangjin"));
            Require(scene.Flow.PageKind == "Intel", "应进入情报页");
            Require(scene.Flow.TryOpenStory("huangjin", false), "Intel 页应允许打开阅读层");
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Intel", "情报页系统返回应只关书");
            scene.Flow.HandleBack();
            Require(scene.Flow.PageKind == "Levels", "关书后再次返回才回到关卡页");

            // 音量层与无关弹窗必须拒绝打开。
            scene.Flow.ShowMainMenu();
            scene.Flow.ShowAudioSettings();
            Require(!scene.Flow.TryOpenStory("huangjin", false) && !scene.Flow.StoryOpen,
                "音量层存在时不得打开阅读层");
            scene.Flow.HandleBack();
            Require(scene.Flow.TryOpenStory("huangjin", false), "关闭音量层后应可打开阅读层");
            scene.Flow.HandleBack();

            LevelDefinition level = db.FindLevel("huangjin");
            scene.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
            scene.Flow.HandleBack();
            Require(!scene.Flow.TryOpenStory("huangjin", false) && !scene.Flow.StoryOpen,
                "离开布阵等无关弹窗存在时不得打开阅读层");
        }

        // Dispose 在 CloseModal 前清理阅读层，原有销毁路径不残留。
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.TryOpenStory("prologue", false), "Dispose 前打开失败");
            scene.Flow.Dispose();
            Require(!scene.Flow.StoryOpen && !HasStoryOverlay(scene.Root), "Dispose 未清理阅读层");
        }
    }

    private static void VerifyStoryBookLongText(GameDatabase db, string json, string output)
    {
        StoryCatalog preview = StoryCatalog.Parse(json, db);
        StoryChapterData huangjin = preview.FindChapter("huangjin");
        string longBefore = string.Concat(Enumerable.Repeat(huangjin.Before, 24));
        string longJson = ReplaceOnce(json, "\"Before\": \"" + huangjin.Before + "\"", "\"Before\": \"" + longBefore + "\"");
        StoryCatalog longCatalog = StoryCatalog.Parse(longJson, db);
        Require(longCatalog.Enabled && longCatalog.PreviewOnly && longCatalog.ChapterCount == 5, "长文夹具目录解析失败");
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(longCatalog);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.TryOpenStory("huangjin", false), "长文阅读层打开失败");
            RectTransform overlay = scene.Flow.StoryOverlay;
            ScrollRect[] scrolls = overlay.GetComponentsInChildren<ScrollRect>(true);
            Require(scrolls.Length == 1 && scrolls[0].vertical && !scrolls[0].horizontal
                && scrolls[0].movementType == ScrollRect.MovementType.Clamped, "只允许一个正文垂直 ScrollRect");
            Text body = FindText(overlay, StoryBookView.BodyName);
            Require(body != null && body.rectTransform.sizeDelta.y > scrolls[0].viewport.rect.height,
                "长正文未撑开可滚动内容，bodyH=" + (body == null ? 0 : body.rectTransform.sizeDelta.y)
                + " viewportH=" + scrolls[0].viewport.rect.height);
            Require(overlay.GetComponentInChildren<Text>(true) != null, "阅读层文字缺失");
            Canvas.ForceUpdateCanvases();
            scrolls[0].content.anchoredPosition = new Vector2(0f, 180f);
            RaycastClick(scene, FindButton(overlay, "StoryNav_prologue"));
            Require(scene.Flow.StoryPageId == "prologue", "长文切页失败");
            Require(Mathf.Abs(scrolls[0].content.anchoredPosition.y) < .01f, "切页后正文滚动应复位顶部");
            RaycastClick(scene, FindButton(overlay, "StoryNav_huangjin"));
            Require(scene.Flow.StoryPageId == "huangjin" && !scene.Flow.StoryShowingAfter,
                "切回黄巾应默认旧事");
            Require(Mathf.Abs(scrolls[0].content.anchoredPosition.y) < .01f, "切回页后正文滚动应复位顶部");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-long.png"));
            RaycastClick(scene, FindButton(overlay, StoryBookView.CloseName));
            Require(!scene.Flow.StoryOpen && !HasStoryOverlay(scene.Root), "长文阅读层关闭残留");
        }
    }

    private static void VerifyStoryResultSource(GameDatabase db, StoryCatalog preview, string output)
    {
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            LevelDefinition level = db.FindLevel("huangjin");
            scene.Flow.BeginBattle(level, new List<string> { "zhao_yun" });
            Button start = FindButton(scene.Root, "战场主操作");
            Require(start != null && start.gameObject.activeInHierarchy, "快速结算夹具缺少开战入口");
            start.onClick.Invoke();
            BattleSession session = scene.Flow.CurrentSession;
            if (session.State == BattleState.Preparation)
            {
                // 免费部署关卡首次点击只补齐自动布阵，需要再次点击才真正开战。
                Button confirmStart = scene.Root.GetComponentsInChildren<Button>()
                    .FirstOrDefault(button => button.GetComponentInChildren<Text>() != null
                        && button.GetComponentInChildren<Text>().text == "开战");
                Require(confirmStart != null && confirmStart.interactable, "快速结算夹具无法确认开战");
                confirmStart.onClick.Invoke();
            }
            Require(session.State == BattleState.Running, "快速结算夹具未真正开战，state=" + session.State);
            session.SetSpeed(3);
            for (int i = 0; i < 8000 && session.State != BattleState.Victory && session.State != BattleState.Defeat; i++)
            {
                if (session.State == BattleState.TacticDraft)
                {
                    TacticDraftState draft = session.PendingTacticDraft;
                    if (draft == null || draft.Options == null || draft.Options.Count == 0) break;
                    Require(session.TryPickTactic(draft.Options[0].Id) == null, "快速结算夹具选策失败");
                }
                scene.Flow.Tick(.05f);
            }
            Require(session.State == BattleState.Victory || session.State == BattleState.Defeat,
                "快速结算夹具未到终局，state=" + session.State);
            scene.Flow.CompleteBattle(session);
            Require(scene.Flow.PageKind == "Battle", "普通结算后应仍位于战斗页");
            Button resultToggle = FindButton(scene.Root, "竞速详情开关");
            Require(resultToggle != null, "普通结果层缺少现有竞速详情入口");
            Require(scene.Flow.TryOpenStory("huangjin", false), "普通 Result 应允许打开阅读层");
            RectTransform overlay = scene.Flow.StoryOverlay;
            Require(overlay != null && overlay.parent == scene.Root
                && overlay.GetSiblingIndex() == scene.Root.childCount - 1, "结算页阅读层应在最顶层");
            Require(!scene.Flow.TryOpenStory("prologue", false), "结算页已有阅读层应拒绝双开");
            RequireRaycastBlocked(scene, overlay, resultToggle);
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result.png"));
            RaycastClick(scene, FindButton(overlay, StoryBookView.CloseName));
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Battle", "关闭阅读层应回到原结算页");
            Require(resultToggle != null && resultToggle.gameObject.activeInHierarchy
                && FindButton(scene.Root, "竞速详情开关") == resultToggle, "关闭阅读层不得重建或关闭原结算页");
        }
    }

    private static void VerifyStoryHubEntry(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            Button enter = FindButton(scene.Root, "启动进入大厅");
            Require(enter != null, "关闭剧情封面缺少启动进入大厅");
            enter.onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "关闭剧情时无法进入帅帐");
            Require(FindButton(scene.Root, "StoryHub") == null, "关闭剧情时不得出现 StoryHub 入口");
            Text countClosed = FindText(scene.Root, "关山计数");
            Require(countClosed != null && Mathf.Abs(countClosed.rectTransform.sizeDelta.x - 300f) < .1f,
                "关闭剧情时关山计数应恢复宽 300");
        }

        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            Button enter = FindButton(scene.Root, "启动进入大厅");
            enter.onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "开启剧情时无法进入帅帐");
            // 其他既有入口位置与尺寸不得被挪动。
            RequireButtonAt(scene.Root, "大厅返回封面", 56, 39, 64, 64);
            RequireButtonAt(scene.Root, "主菜单军功胶囊", 1496, 39, 260, 64);
            RequireButtonAt(scene.Root, "声音设置", 1790, 39, 64, 64);
            RequireButtonAt(scene.Root, "大厅出征", 65, 201, 422, 116);
            RequireButtonAt(scene.Root, "无尽演武", 98, 337, 356, 85);
            string[] dockNames = { "大厅山河舆图", "主菜单名将录", "主菜单军功簿", "主菜单军略" };
            for (int i = 0; i < dockNames.Length; i++)
                RequireButtonAt(scene.Root, dockNames[i], 12 + i * 235, 0, 211, 180);

            Button hub = FindButton(scene.Root, "StoryHub");
            Require(hub != null && hub.gameObject.activeInHierarchy, "开启剧情时帅帐缺少 StoryHub");
            RectTransform hubRect = (RectTransform)hub.transform;
            Require(hub.transform.parent != null && hub.transform.parent.name == "帅帐顶左"
                && hub.transform.parent.GetComponent<StageShift>() != null, "StoryHub 必须挂在帅帐顶左 StageShift 下");
            Require(Mathf.Abs(hubRect.anchoredPosition.x - 592f) < .1f
                && Mathf.Abs(hubRect.anchoredPosition.y + 32f) < .1f
                && Mathf.Abs(hubRect.sizeDelta.x - 194f) < .1f
                && Mathf.Abs(hubRect.sizeDelta.y - 76f) < .1f, "StoryHub 位置尺寸应为 (592,32,194,76)");
            Text hubLabel = hub.GetComponentInChildren<Text>(true);
            Require(hubLabel != null && hubLabel.text == "归津志", "StoryHub 应显示真实文字“归津志”");
            Text count = FindText(scene.Root, "关山计数");
            Require(count != null && Mathf.Abs(count.rectTransform.sizeDelta.x - 190f) < .1f,
                "开启剧情时关山计数应收窄为宽 190");
            Require(count.rectTransform.anchoredPosition.x + count.rectTransform.sizeDelta.x <= hubRect.anchoredPosition.x,
                "关山计数与 StoryHub 重叠");

            int[] widths = { 1920, 2400, 1920 };
            int[] heights = { 1080, 1080, 1200 };
            for (int i = 0; i < widths.Length; i++)
            {
                int width = widths[i];
                int height = heights[i];
                string shot = Path.Combine(output, "hub-entry-" + width + "x" + height + ".png");
                Shot(scene, width, height, shot);
                Require(hub != null && hub.gameObject.activeInHierarchy
                    && FindButton(scene.Root, "StoryHub") == hub, width + "x" + height + " 下 StoryHub 消失或被重建");
                Rect hubScreen = ScreenRect(scene, hubRect, width, height);
                Require(hubScreen.xMin >= -1f && hubScreen.yMin >= -1f
                    && hubScreen.xMax <= width + 1f && hubScreen.yMax <= height + 1f,
                    width + "x" + height + " 下 StoryHub 超出屏幕：" + hubScreen);
                Rect countScreen = ScreenRect(scene, ((RectTransform)FindText(scene.Root, "关山计数").transform), width, height);
                Rect meritScreen = ScreenRect(scene, ((RectTransform)FindButton(scene.Root, "主菜单军功胶囊").transform), width, height);
                Rect audioScreen = ScreenRect(scene, ((RectTransform)FindButton(scene.Root, "声音设置").transform), width, height);
                Require(!hubScreen.Overlaps(countScreen) && !hubScreen.Overlaps(meritScreen) && !hubScreen.Overlaps(audioScreen),
                    width + "x" + height + " 下 StoryHub 与其他顶栏控件重叠");
                Require(count.rectTransform.sizeDelta.x == 190f
                    && hubRect.anchoredPosition.x == 592f && hubRect.sizeDelta.x == 194f,
                    width + "x" + height + " 下入口或计数尺寸漂移");
            }
            ResetSafeArea();
        }
    }

    private static void VerifyStoryHubAssistant(GameDatabase db, StoryCatalog preview, StoryCatalog full, string json, string output)
    {
        string[] otherSpeakers = { "石七", "田穗", "闻舟", "裴简" };

        // 新档：首次 refresh 完成后静默提示一次，主动提示下点立绘直接切回本人台词而非仅关气泡。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            EnterStoryHub(scene, preview);
            Text line = FindText(scene.Root, "看板台词文本");
            RectTransform bubble = FindRect(scene.Root, "看板台词气泡");
            Require(line != null && bubble != null && bubble.gameObject.activeSelf, "新档进入帅帐应显示一次静默提示");
            Require(line.text == preview.Hub.NewGame, "新档静默提示应使用 Hub.NewGame，实际=" + line.text);
            Require(bubble.sizeDelta.x == 394f && bubble.sizeDelta.y == 154f, "气泡尺寸不应改变");
            Require(line.rectTransform.sizeDelta.x == 330f && line.rectTransform.sizeDelta.y == 84f,
                "气泡正文框应保持 330×84");
            for (int i = 0; i < otherSpeakers.Length; i++)
                Require(!line.text.Contains(otherSpeakers[i]), "预览提示不应提及其他章节人物：" + otherSpeakers[i]);
            string again;
            Require(!scene.Flow.TryTakeStoryHubHint(out again), "一次启动最多主动提示一次");
            Button actor = FindButton(scene.Root, "看板名将点击");
            Require(actor != null, "缺少看板名将点击按钮");
            actor.onClick.Invoke();
            Require(bubble.gameObject.activeSelf, "主动提示状态下首次点立绘不能只关闭气泡");
            Require(line.text == "「八阵已成，破敌！」", "主动提示状态下点立绘应直接切回诸葛亮台词，实际=" + line.text);
            actor.onClick.Invoke();
            Require(!bubble.gameObject.activeSelf, "切回本人台词后再次点击应可收起气泡");
        }

        // 预览已过黄巾：只用 Partial，不出现其他章节人物或终章提示。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared("huangjin")))
        {
            EnterStoryHub(scene, preview);
            Text line = FindText(scene.Root, "看板台词文本");
            Require(FindRect(scene.Root, "看板台词气泡").gameObject.activeSelf, "预览已过黄巾应显示静默提示");
            Require(line.text == preview.Hub.Partial, "预览已过黄巾应使用 Hub.Partial，实际=" + line.text);
            for (int i = 0; i < otherSpeakers.Length; i++)
                Require(!line.text.Contains(otherSpeakers[i]), "预览提示不应提及其他章节人物：" + otherSpeakers[i]);
        }

        // 切将结束静默提示，不把剧情配在旧录音上。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            EnterStoryHub(scene, preview);
            Text line = FindText(scene.Root, "看板台词文本");
            RectTransform bubble = FindRect(scene.Root, "看板台词气泡");
            string hint = line.text;
            FindButton(scene.Root, "切换看板下将").onClick.Invoke();
            Require(scene.Flow.Meta.AssistantHeroId == "guan_yu" && FindText(scene.Root, "看板名将名称").text == "关羽",
                "切换看板下将应切至关羽");
            Require(!bubble.gameObject.activeSelf, "切将应结束静默提示");
            Require(line.text != hint && !line.text.Contains(hint), "切将后不得把剧情留在气泡");
            FindButton(scene.Root, "看板名将点击").onClick.Invoke();
            Require(bubble.gameObject.activeSelf && line.text == "「青龙偃月，斩！」",
                "切将后点击立绘应显示新将本人台词，实际=" + line.text);
        }

        // 语音结束静默提示。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            EnterStoryHub(scene, preview);
            Text line = FindText(scene.Root, "看板台词文本");
            RectTransform bubble = FindRect(scene.Root, "看板台词气泡");
            string hint = line.text;
            Button voice = FindButton(scene.Root, "看板语音");
            Require(voice != null && voice.gameObject.activeInHierarchy, "缺少看板语音按钮");
            voice.onClick.Invoke();
            Require(!bubble.gameObject.activeSelf, "点语音应结束静默提示");
            Require(line.text != hint, "点语音后不得把剧情留在气泡");
            FindButton(scene.Root, "看板名将点击").onClick.Invoke();
            Require(bubble.gameObject.activeSelf && line.text == "「八阵已成，破敌！」",
                "语音后再点立绘应显示本人台词");
        }

        // 离开帅帐结束静默提示，再进不重复提示。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            EnterStoryHub(scene, preview);
            Text line = FindText(scene.Root, "看板台词文本");
            string hint = line.text;
            FindButton(scene.Root, "大厅返回封面").onClick.Invoke();
            Require(scene.Flow.PageKind == "Title", "返回封面失败");
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "重新进入帅帐失败");
            Require(!FindRect(scene.Root, "看板台词气泡").gameObject.activeSelf, "离开后再进帅帐不得重复主动提示");
            Require(FindText(scene.Root, "看板台词文本").text != hint, "离开后不得残留剧情提示文本");
            string rest;
            Require(!scene.Flow.TryTakeStoryHubHint(out rest), "同一启动流程不得再次消费主动提示");
        }

        // 原三击路径：踏入沙盘 -> 出征 -> 开战，可直接开战且不被入口或静默提示阻断。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            FindButton(scene.Root, "大厅出征").onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10, "原三击路径出征布阵失败");
            FindButton(scene.Root, "战场主操作").onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Running, "原三击路径无法直接开战");
        }

        // 全卷提示选句：NewGame / Partial / Waiting / Complete，预览只认黄巾。
        Require(HintForProgress(db, full, new string[0]) == full.Hub.NewGame, "全卷新档提示应为 NewGame");
        Require(HintForProgress(db, full, new[] { "huangjin" }) == full.Hub.Partial, "全卷部分通关提示应为 Partial");
        Require(HintForProgress(db, full, new[] { "huangjin", "finale" }) == full.Hub.Waiting, "全卷终局先胜提示应为 Waiting");
        Require(HintForProgress(db, full, new[] { "huangjin", "hulao", "guandu", "chibi", "finale" }) == full.Hub.Complete,
            "全卷五关全胜提示应为 Complete");
        Require(HintForProgress(db, preview, new[] { "finale" }) == preview.Hub.NewGame, "预览不得因他关进度提前提示");
        Require(HintForProgress(db, preview, new[] { "huangjin", "finale" }) == preview.Hub.Partial,
            "预览已过黄巾只提示 Partial，不暴露暂篇");

        // 超长提示在既有 330×84 正文框内缩短，不改变气泡或正文框尺寸。
        ResetSafeArea();
        string longText = string.Concat(Enumerable.Repeat(preview.Hub.NewGame, 8));
        string longJson = ReplaceOnce(json, "\"NewGame\": \"" + preview.Hub.NewGame + "\"",
            "\"NewGame\": \"" + longText + "\"");
        StoryCatalog longHub = StoryCatalog.Parse(longJson, db);
        Require(longHub.Enabled && longHub.PreviewOnly, "超长 Hub 夹具目录解析失败");
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            EnterStoryHub(scene, longHub);
            Text line = FindText(scene.Root, "看板台词文本");
            RectTransform bubble = FindRect(scene.Root, "看板台词气泡");
            Require(bubble.gameObject.activeSelf, "超长提示未显示");
            Require(line.text.Length < longText.Length && line.text.EndsWith("…"),
                "超长提示未按气泡正文框缩短，长度=" + line.text.Length);
            Require(line.preferredHeight <= 85.5f, "缩短后的提示仍超出 84 高度，preferredHeight=" + line.preferredHeight);
            Require(line.rectTransform.sizeDelta.x == 330f && line.rectTransform.sizeDelta.y == 84f
                && bubble.sizeDelta.x == 394f && bubble.sizeDelta.y == 154f, "缩短提示不得改变既有气泡尺寸");
        }
        ResetSafeArea();
    }

    private static void VerifyStoryHubDestinations(GameDatabase db, StoryCatalog preview, StoryCatalog full, string output)
    {
        CheckHubDestination(db, preview, new string[0], null, "prologue", preview.Prologue.Title, false);
        CheckHubDestination(db, preview, new[] { "finale" }, null, "prologue", preview.Prologue.Title, false);
        CheckHubDestination(db, preview, new[] { "huangjin" }, null, "huangjin",
            preview.FindChapter("huangjin").Title, true);
        CheckHubDestination(db, full, new string[0], null, "prologue", full.Prologue.Title, false);
        CheckHubDestination(db, full, new[] { "huangjin", "hulao", "guandu", "chibi", "finale" }, null,
            "ending", full.Ending.Title, false);
        CheckHubDestination(db, full, new[] { "huangjin", "finale" }, null, "ending", full.Interim.Title, false);
        CheckHubDestination(db, full, new[] { "huangjin", "guandu" }, null, "guandu",
            full.FindChapter("guandu").Title, true);
        CheckHubDestination(db, full, new[] { "huangjin", "guandu" }, "huangjin", "huangjin",
            full.FindChapter("huangjin").Title, true);
        CheckHubDestination(db, full, new[] { "huangjin", "hulao", "guandu", "chibi", "finale" }, "huangjin",
            "ending", full.Ending.Title, false);
        CheckHubDestination(db, full, new[] { "huangjin", "finale" }, "huangjin", "ending", full.Interim.Title, false);

        // 进入书、切提示与关闭均不写已读或存档。
        ResetSafeArea();
        var values = new Dictionary<string, int> { { "yanyi.clear.huangjin", 1 } };
        int progressWrites = 0;
        int progressSaves = 0;
        GameProgress progress = new GameProgress(
            (key, fallback) => { int value; return values.TryGetValue(key, out value) ? value : fallback; },
            (key, value) => { progressWrites++; values[key] = value; },
            () => { progressSaves++; });
        var storage = new CountingMetaStorage();
        var meta = new MetaProfileService(storage, db, progress);
        using (var scene = new UiRefinementChecks.Scene(db, progress, meta))
        {
            storage.ResetCounts();
            progressWrites = 0;
            progressSaves = 0;
            scene.Flow.InitializeStory(preview);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "入书只读检查未进入帅帐");
            Button hub = FindButton(scene.Root, "StoryHub");
            Require(hub != null, "入书只读检查缺少 StoryHub");
            RaycastClick(scene, hub);
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                "预览已过黄巾从帅帐入口应直达黄巾回信");
            RaycastClick(scene, FindButton(scene.Flow.StoryOverlay, "StoryToggle"));
            Require(!scene.Flow.StoryShowingAfter, "帅帐入书后应可切回旧事");
            scene.Flow.HandleBack();
            Require(storage.Writes == 0 && storage.Saves == 0 && progressWrites == 0 && progressSaves == 0,
                "进入书不得写已读或存档（Meta写=" + storage.Writes + "，Meta存=" + storage.Saves
                + "，Progress写=" + progressWrites + "，Progress存=" + progressSaves + "）");
        }
    }

    private sealed class StoryProgressBag
    {
        public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
        public int Writes;
        public int Saves;
        public readonly GameProgress Progress;

        public StoryProgressBag()
        {
            Progress = new GameProgress(
                (key, fallback) => { int value; return Values.TryGetValue(key, out value) ? value : fallback; },
                (key, value) => { Writes++; Values[key] = value; },
                () => { Saves++; });
        }

        public void SeedCleared(params string[] ids)
        {
            if (ids == null) return;
            for (int i = 0; i < ids.Length; i++)
                if (!string.IsNullOrEmpty(ids[i])) Values["yanyi.clear." + ids[i]] = 1;
        }

        public void ResetCounts() { Writes = 0; Saves = 0; }
    }

    private static MetaProfileService StoryResultMeta(GameDatabase database, GameProgress progress, IMetaStorage storage,
        string[] cleared, string[] perfect)
    {
        MetaProfileService meta = new MetaProfileService(storage, database, progress);
        if (cleared != null)
            for (int i = 0; i < cleared.Length; i++)
                if (!string.IsNullOrEmpty(cleared[i]) && !meta.Profile.ClearedLevelIds.Contains(cleared[i]))
                    meta.Profile.ClearedLevelIds.Add(cleared[i]);
        if (perfect != null)
            for (int i = 0; i < perfect.Length; i++)
                if (!string.IsNullOrEmpty(perfect[i]) && !meta.Profile.PerfectLevelIds.Contains(perfect[i]))
                    meta.Profile.PerfectLevelIds.Add(perfect[i]);
        return meta;
    }

    // 仅用于造局的短路夹具：同真实会话推进胜负与 Meta 结算，不改动数据库源文件。
    private static GameDatabase StoryBattleFixture(GameDatabase source, string levelId, string kind)
    {
        GameDatabase database = JsonUtility.FromJson<GameDatabase>(JsonUtility.ToJson(source));
        LevelDefinition level = database.FindLevel(levelId);
        Require(level != null, "战报夹具缺少关卡：" + levelId);
        level.InitialGold = 5000;
        level.IncomePerSecond = 0;
        level.BossHeroIds = new List<string>();
        level.Routes = new List<RouteDefinition>
        {
            new RouteDefinition { Id = "story_route", Points = new List<Point2> { new Point2(550, 500), new Point2(950, 500) } }
        };
        level.Slots = new List<SlotDefinition>
        {
            new SlotDefinition { Id = 0, Position = new Point2(500, 500) },
            new SlotDefinition { Id = 1, Position = new Point2(520, 500) }
        };
        EnemyDefinition enemy = database.FindEnemy("boss_zhang_liao");
        HeroDefinition hero = database.FindHero("zhao_yun");
        Require(enemy != null && hero != null, "战报夹具缺少敌将或守将");
        int count = 1;
        if (kind == "perfect")
        {
            enemy.MaxHealth = 1; enemy.Speed = 5; enemy.CastleDamage = 1;
            hero.Damage = 10000; hero.Range = 2000;
        }
        else if (kind == "normal")
        {
            enemy.MaxHealth = 100000; enemy.Speed = 500; enemy.CastleDamage = 1;
            hero.Damage = 0; hero.Range = 1; count = 2;
        }
        else
        {
            enemy.MaxHealth = 100000; enemy.Speed = 500; enemy.CastleDamage = 20;
            hero.Damage = 0; hero.Range = 1; count = 2;
        }
        level.CastleMaxHealth = 30;
        level.Waves = new List<WaveDefinition>
        {
            new WaveDefinition { Name = "归津志战报夹具", StartDelay = .1f,
                Groups = new List<SpawnGroup> { new SpawnGroup { EnemyId = enemy.Id, RouteId = "story_route", Count = count, Interval = .05f } } }
        };
        return database;
    }

    private static BattleSession StoryFight(UiRefinementChecks.Scene scene, GameDatabase fixture, string levelId,
        string kind, bool addMoves)
    {
        LevelDefinition level = fixture.FindLevel(levelId);
        scene.Flow.BeginBattle(level, new List<string> { "zhao_yun" });
        BattleSession session = scene.Flow.CurrentSession;
        if (kind == "perfect")
        {
            Require(session.TryRecruit("zhao_yun", 0) == null, "战报夹具部署失败");
            if (addMoves)
            {
                int slot = 0;
                for (int i = 0; i < 11; i++)
                {
                    Require(session.TryMoveHero(slot, 1 - slot) == null, "战报摘要调位失败");
                    slot = 1 - slot;
                }
            }
        }
        session.Start();
        for (int i = 0; i < 5000 && session.State != BattleState.Victory && session.State != BattleState.Defeat; i++)
        {
            if (session.State == BattleState.TacticDraft)
            {
                TacticDraftState draft = session.PendingTacticDraft;
                if (draft == null || draft.Options == null || draft.Options.Count == 0) break;
                Require(session.TryPickTactic(draft.Options[0].Id) == null, "战报夹具选策失败");
            }
            scene.Flow.Tick(.05f);
        }
        Require(session.State == BattleState.Victory || session.State == BattleState.Defeat,
            "战报夹具未到终局：" + kind + "/" + levelId + " state=" + session.State);
        if (kind == "perfect")
            Require(session.State == BattleState.Victory && session.LeakedCount == 0
                && session.CastleHealth >= session.EffectiveCastleMaxHealth, "完美夹具未产生零漏兵满防胜利");
        else if (kind == "normal")
            Require(session.State == BattleState.Victory && session.LeakedCount > 0, "普通胜夹具未产生有漏兵胜利");
        else
            Require(session.State == BattleState.Defeat, "败局夹具未失守");
        return session;
    }

    private static bool HasVisibleStoryText(RectTransform root, string fragment)
    {
        return root.GetComponentsInChildren<Text>(true).Any(t =>
            t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && t.text.Contains(fragment));
    }

    private static string StoryResultButtonLabel(RectTransform root)
    {
        Button button = FindButton(root, "StoryResultRead");
        if (button == null) return null;
        Text label = button.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name != "StoryResultSubline");
        return label == null ? null : label.text;
    }

    private static void VerifyStoryResultFlow(GameDatabase db, StoryCatalog preview, StoryCatalog full,
        string runtimeJson, string output)
    {
        VerifyStoryResultLayoutAndFirstClear(db, preview, output);
        VerifyStoryResultPerfectionAndReplay(db, preview, output);
        VerifyStoryResultDefeat(db, preview, runtimeJson, output);
        VerifyTemporaryReplyNavigation(db, full);
        VerifyStoryResultSaveFailures(db, preview, output);
        VerifyStoryResultTableCases(db, preview, full, output);
        VerifyStoryResultSummaryAndToggles(db, preview, output);
        VerifyStoryResultDrillSuppressed(db, preview, output);
    }


    private static void VerifyWholeScroll(GameDatabase db, StoryCatalog full, string output)
    {
        // 终局先胜：正文不预支归人，缺项按演义固定顺序，跳转只翻书。
        CheckStoryResultRow(db, full, "finale", "normal", null, null, null,
            "看后续", "ending", full.Interim.Title, false, "g10-interim", output, scene =>
            {
                RectTransform book = scene.Flow.StoryOverlay;
                string body = FindText(book, StoryBookView.BodyName).text;
                Require(body.Contains("陶碗、车牌、量斗、船钉") && !body.Contains("闻舟") && !body.Contains("田穗")
                    && !body.Contains("苗婆") && !body.Contains("石七"), "暂篇应按序列缺项，不预写归人");
                BattleSession session = scene.Flow.CurrentSession;
                Button missing = FindButton(book, "StoryPrimaryLink");
                Require(missing != null && missing.gameObject.activeInHierarchy, "暂篇缺少首件缺物入口");
                RaycastClick(scene, missing);
                Require(scene.Flow.StoryPageId == "huangjin" && !scene.Flow.StoryShowingAfter
                    && scene.Flow.CurrentSession == session && scene.Flow.CurrentSession.State == BattleState.Victory,
                    "缺物入口应翻到黄巾旧事，不开启战斗");
            });

        string[] ids = StoryProgress.LevelIds.ToArray();
        string[] names = { "prologue", "huangjin", "hulao", "guandu", "chibi", "finale", "ending", "extra" };
        var bag = new StoryProgressBag();
        var storage = new CountingMetaStorage();
        GameDatabase fixture = db;
        foreach (string id in ids) fixture = StoryBattleFixture(fixture, id, "perfect");
        var meta = StoryResultMeta(fixture, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            EnterStoryHub(scene, full);
            foreach (string id in ids)
            {
                BattleSession session = StoryFight(scene, fixture, id, "perfect", false);
                scene.Flow.CompleteBattle(session);
                string expected = id == "finale" ? "读终章" : "读回信";
                Require(StoryResultButtonLabel(scene.Root) == expected && scene.Flow.StoryLastNewLevelId == id,
                    "顺序守成入口或记录错误：" + id);
                RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
                RectTransform book = scene.Flow.StoryOverlay;
                var actual = book.GetComponentsInChildren<Button>(true)
                    .Where(x => x.name.StartsWith("StoryNav_", StringComparison.Ordinal))
                    .Select(x => x.name.Substring("StoryNav_".Length)).ToList();
                Require(SameSequence(actual, names), "全卷左栏八项顺序错误");
                if (id == "chibi")
                {
                    RaycastClick(scene, FindButton(book, "StoryNav_ending"));
                    Require(!FindText(book, StoryBookView.BodyName).gameObject.activeInHierarchy
                        && FindText(book, StoryBookView.ConditionName).text.Contains("群雄终局"), "四物齐但未过终局只应提示终局");
                }
                if (id == "finale")
                {
                    RaycastClick(scene, FindButton(book, "StorySecondaryLink"));
                    Require(scene.Flow.StoryPageId == "extra" && FindText(book, StoryBookView.BodyName).text == full.Extra.Body,
                        "全完美应可在终章直达番外");
                    RaycastClick(scene, FindButton(book, "StoryPrimaryLink"));
                    Require(scene.Flow.StoryPageId == "finale" && scene.Flow.StoryShowingAfter,
                        "番外应可回本局军图回信");
                    Shot(scene, 1920, 1080, Path.Combine(output, "g10-map-reply.png"));
                }
                scene.Flow.HandleBack();
            }
            Require(ids.All(id => bag.Progress.IsCleared(id)) && ids.All(id => meta.Profile.PerfectLevelIds.Contains(id)),
                "顺序实跑未形成五关全完美");
        }

        // 历史五胜：帅帐只有看军图，不假造“本关”，未满完美时不泄露番外。
        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared(ids)))
        {
            EnterStoryHub(scene, full);
            RaycastClick(scene, FindButton(scene.Root, "StoryHub"));
            RectTransform book = scene.Flow.StoryOverlay;
            Button map = FindButton(book, "StoryPrimaryLink");
            Require(map != null && map.GetComponentInChildren<Text>().text == "看军图", "历史档帅帐应只给看军图");
            RaycastClick(scene, map);
            Require(scene.Flow.StoryPageId == "finale" && scene.Flow.StoryShowingAfter, "看军图应到终局回信");
            RaycastClick(scene, FindButton(book, StoryBookView.ToggleName));
            Require(!scene.Flow.StoryShowingAfter && FindText(book, StoryBookView.BodyName).text == full.FindChapter("finale").Before,
                "军图回信须可切回旧事");
            RaycastClick(scene, FindButton(book, "StoryNav_extra"));
            Require(!FindText(book, StoryBookView.BodyName).gameObject.activeInHierarchy
                && FindText(book, StoryBookView.ConditionName).text.Contains("黄巾演武"), "未完美历史档应只见番外条件和缺项");
        }
        Debug.Log("G10 六条整卷链：顺序五关、终局先胜、只差赤壁（战报判定表）、四物未打终局、全完美、历史全通。");
    }


    private static void VerifyStoryIntelAndSeals(GameDatabase db, StoryCatalog preview, StoryCatalog full, string output)
    {
        ResetSafeArea();
        string[] cleared = { "huangjin", "hulao", "finale" };
        var bag = new StoryProgressBag();
        bag.SeedCleared(cleared);
        var meta = StoryResultMeta(db, bag.Progress, new CountingMetaStorage(), cleared, new[] { "hulao" });
        using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
        {
            EnterStoryHub(scene, full);
            int[] widths = { 1920, 2400, 1920 }, heights = { 1080, 1080, 1200 };
            foreach (string id in StoryProgress.LevelIds)
            {
                LevelDefinition level = db.FindLevel(id);
                scene.Flow.ShowIntel(level);
                Button intel = FindButton(scene.Root, "StoryIntel");
                Require(intel != null && intel.gameObject.activeInHierarchy, "全卷情报缺少关前旧事：" + id);
                string tactic = "军令 · " + level.Stratagem.Name;
                Require(HasVisibleStoryText(scene.Root, tactic) && HasVisibleStoryText(scene.Root, "竞速最快")
                    && FindRect(scene.Root, "地形预览") != null, "关前旧事不替换真实情报：" + id);
                for (int i = 0; i < widths.Length; i++)
                {
                    int width = widths[i], height = heights[i];
                    Shot(scene, width, height, Path.Combine(output, "g11-intel-entry-" + id + "-" + width + "x" + height + ".png"));
                    RequireButtonInScreen(scene, intel, width, height, id);
                    RaycastClick(scene, intel);
                    RectTransform reading = scene.Flow.StoryOverlay;
                    Require(reading != null && scene.Flow.StoryPageId == id && !scene.Flow.StoryShowingAfter
                        && FindText(reading, StoryBookView.BodyName).text == full.FindChapter(id).Before,
                        "关前旧事未进入指定关 Before：" + id);
                    string seal = FindText(reading, "StoryObjectStatus").text;
                    Require(FindText(reading, "StoryObjectMark").text == full.FindChapter(id).ObjectName,
                        "文字图记物件错误：" + id);
                    if (id == "finale") Require(seal.Contains("已封存"), "暂篇军图应标封存");
                    else if (id == "hulao") Require(seal.Contains("已修复") && seal.Contains("加笔"), "完美物件应区分加笔");
                    else if (id == "huangjin") Require(seal.Contains("已修复") && !seal.Contains("加笔"), "普通守成不能显示加笔");
                    else Require(seal.Contains("待守成"), "未胜物件不得显示修复：" + id);
                    Shot(scene, width, height, Path.Combine(output, "g11-intel-" + id + "-" + width + "x" + height + ".png"));
                    RaycastClick(scene, FindButton(reading, StoryBookView.CloseName));
                    Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Intel" && scene.Flow.CurrentLevel == level
                        && scene.Flow.CurrentSession == null && FindButton(scene.Root, "StoryIntel") == intel,
                        "关前旧事关闭不应换关、开战或重建情报：" + id);
                }
            }
            scene.Flow.InitializeStory(preview);
            scene.Flow.ShowIntel(db.FindLevel("hulao"));
            Require(FindButton(scene.Root, "StoryIntel") == null, "预览外关卡不应出现副入口");
            scene.Flow.InitializeStory(null);
            scene.Flow.ShowIntel(db.FindLevel("huangjin"));
            Require(FindButton(scene.Root, "StoryIntel") == null, "关闭剧情后不应出现副入口");
        }

        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared(StoryProgress.LevelIds.ToArray())))
        {
            EnterStoryHub(scene, full);
            scene.Flow.ShowIntel(db.FindLevel("finale"));
            RaycastClick(scene, FindButton(scene.Root, "StoryIntel"));
            Require(FindText(scene.Flow.StoryOverlay, "StoryObjectStatus").text.Contains("已改图"), "五胜军图应标改图");
        }
        Debug.Log("G11 五关 × 三尺寸，关前旧事真实射线打开/关闭，图记待守成、已修复、加笔、封存与改图通过。");
    }

    private static void RequireButtonInScreen(UiRefinementChecks.Scene scene, Button button, int width, int height, string id)
    {
        Rect rect = ScreenRect(scene, (RectTransform)button.transform, width, height);
        Require(rect.xMin >= 0f && rect.yMin >= 0f && rect.xMax <= width && rect.yMax <= height,
            id + " 情报副入口超出屏幕 " + width + "x" + height + "：" + rect);
        Rect map = ScreenRect(scene, FindRect(scene.Root, "地形预览"), width, height);
        Require(!rect.Overlaps(map), id + " 情报副入口覆盖地图");
    }


    private static void VerifyStoryCollectionPilot(GameDatabase db, StoryCatalog full, string output)
    {
        ResetSafeArea();
        var bag = new StoryProgressBag();
        var storage = new CountingMetaStorage();
        var meta = StoryResultMeta(db, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
        {
            EnterStoryHub(scene, full);
            Require(!scene.Flow.TryOpenStoryCollection("liu_bei"), "帅帐不能直开名将收藏");
            scene.Flow.ShowMetaRoster();
            FindButton(scene.Root, "名将卡_liu_bei").onClick.Invoke();
            Button roster = FindButton(scene.Root, "StoryCollectionEntry");
            RectTransform career = FindRect(scene.Root, "生涯战绩底");
            Require(roster != null && career != null, "逸闻入口或原生涯信息缺失");
            bag.ResetCounts(); storage.ResetCounts();
            RaycastClick(scene, roster);
            RectTransform overlay = scene.Flow.StoryOverlay;
            int total = StoryCollectionCatalog.Load(db).Entries.Count;
            Require(overlay != null && FindText(overlay, "StoryCollectionCount").text.EndsWith("0 / " + total), "空档逸闻计数不符");
            Require(FindText(overlay, "StoryCollectionBody").text.Contains("出阵并完成一次战役结算"), "未出阵应只读解锁条件");
            Require(FindText(overlay, "StoryCollectionSource").text.Length == 0, "锁定逸闻不应泄露出处和内容");
            Require(FindButton(overlay, "StoryCollectionHero_zhao_yun") == null, "第一页混入其他页的人物");
            Shot(scene, 1920, 1080, Path.Combine(output, "g15-roster-locked.png"));
            RaycastClick(scene, FindButton(overlay, "StoryCollectionNightTab"));
            Require(FindText(overlay, "StoryCollectionCount").text == "归津夜话"
                && !FindRect(overlay, "StoryCollectionDirectory").GetComponentsInChildren<Text>().Any(t => t.text.Contains("待出阵"))
                && FindText(overlay, "StoryCollectionSource").text == "架空演绎", "夜话误标出阵限制");
            RaycastClick(scene, FindButton(overlay, "StoryCollectionAnecdoteTab"));
            Require(FindText(overlay, "StoryCollectionSource").text == ""
                && FindText(overlay, "StoryCollectionBody").text.Contains("出阵并完成一次战役结算"), "从夜话切回泄露锁定逸闻");
            scene.Flow.HandleBack();
            Require(scene.Flow.PageKind == "MetaRoster" && FindRect(scene.Root, "生涯战绩底") == career
                && FindButton(scene.Root, "StoryCollectionEntry") == roster, "关闭逸闻不应重建名将录");
            Require(bag.Writes == 0 && bag.Saves == 0 && storage.Writes == 0 && storage.Saves == 0,
                "读逸闻不应写回战役或 Meta 存档");
        }
    }


    private static void VerifyStoryCollectionNight(GameDatabase db, StoryCatalog full)
    {
        string[,] pairs = {
            { "huangjin", "liu_bei", "guan_yu", "先开哪扇门" },
            { "guandu", "cao_cao", "xun_yu", "绕路几日" },
            { "chibi", "lu_su", "sun_shangxiang", "两笔船钱" },
            { "hulao", "lv_bu", "zhang_jiao", "等一盏灯" }
        };
        for (int i = 0; i < pairs.GetLength(0); i++)
            for (int won = 0; won <= 1; won++)
            {
                ResetSafeArea();
                var bag = new StoryProgressBag();
                if (won != 0) bag.SeedCleared(pairs[i, 0]);
                var storage = new CountingMetaStorage();
                var meta = StoryResultMeta(db, bag.Progress, storage, null, null);
                using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
                {
                    EnterStoryHub(scene, full);
                    scene.Flow.ShowMetaRoster();
                    bag.ResetCounts(); storage.ResetCounts();
                    string shared = null;
                    for (int n = 1; n <= 2; n++)
                    {
                        Require(scene.Flow.TryOpenStoryCollection(pairs[i, n]), "夜话未打开对应人物");
                        RectTransform book = scene.Flow.StoryOverlay;
                        RaycastClick(scene, FindButton(book, "StoryCollectionNightTab"));
                        string story = FindText(book, "StoryCollectionBody").text;
                        Require(FindText(book, "StoryCollectionSource").text == "架空演绎"
                            && story.Contains(pairs[i, 3]) && story.Contains("归来后") == (won != 0), "夜话串人、通关条件或来源不符");
                        string portion = story.Substring(story.IndexOf(pairs[i, 3], StringComparison.Ordinal));
                        Require(shared == null || shared == portion, "同组两端的双人故事不一致");
                        shared = portion;
                        scene.Flow.HandleBack();
                    }
                    Require(bag.Writes == 0 && bag.Saves == 0 && storage.Writes == 0 && storage.Saves == 0,
                        "读夜话不应写档");
                }
            }
    }

    // 直接从资源取期望文案。变更开关和损坏字段的演练只在内存副本进行。
    [Serializable]
    private class CollectionPart
    {
        public string Task = "";
        public bool Enabled = false;
        public StoryAnecdote[] Anecdotes = new StoryAnecdote[0];
        public NoteText[] NightNotes = new NoteText[0];
        public NoteText[] Epigraphs = new NoteText[0];
    }

    [Serializable]
    private sealed class NoteText
    {
        public string CardId = "", HeroId = "", Motive = "", Line = "";
    }

    [Serializable]
    private sealed class CollectionFile : CollectionPart
    {
        public int SchemaVersion = 0;
        public string[] PilotCardIds = null;
        public CollectionPart[] Batches = null;
    }

    private static void VerifyCollectionBatches(GameDatabase db, StoryCatalog full, StoryCatalog preview, string output)
    {
        string json = Resources.Load<TextAsset>("Game/Story/collections-v1").text;
        var data = JsonUtility.FromJson<CollectionFile>(json);
        string[] order = { "G18a", "G18b", "G18c", "G18d", "G18e1", "G18e2", "G18e3" };
        Require(data.Batches != null && data.Batches.Select(b => b.Task).SequenceEqual(order), "G18 七批数据不全或顺序错误");
        var active = new[] { (CollectionPart)data }.Concat(data.Batches.Where(b => b.Enabled)).ToList();
        var heroes = active.SelectMany(b => b.Anecdotes ?? new StoryAnecdote[0]).ToArray();
        var notes = active.SelectMany(b => b.NightNotes ?? new NoteText[0]).ToDictionary(x => x.HeroId);
        var cards = active.SelectMany(b => b.Epigraphs ?? new NoteText[0]).ToDictionary(x => x.CardId);
        var loaded = StoryCollectionCatalog.Load(db);
        Require(loaded.Entries.Select(x => x.HeroId).SequenceEqual(heroes.Select(x => x.HeroId)), "实际收录顺序不符");
        foreach (var card in db.TacticCards)
            Require(loaded.ReadEpigraph(card.Id) == (cards.ContainsKey(card.Id) ? cards[card.Id].Line : ""), "题记错配 " + card.Id);

        var batches = data.Batches;
        for (int i = 0; i <= batches.Length; i++)
        {
            data.Batches = batches.Take(i).ToArray();
            var staged = StoryCollectionCatalog.Parse(JsonUtility.ToJson(data), db);
            int expectedHeroes = 8 + 9 * data.Batches.Take(4).Count(b => b.Enabled);
            int expectedCards = 5 + data.Batches.Skip(4).Where(b => b.Enabled).Sum(b => b.Task == "G18e3" ? 7 : 8);
            Require(staged.Entries.Count == expectedHeroes && db.TacticCards.Count(c => staged.ReadEpigraph(c.Id) != "") == expectedCards,
                "收藏逐批累计数错误 " + i);
            Debug.Log("收藏逐批验收 " + (i == 0 ? "试点" : batches[i - 1].Task) + " 武将 " + expectedHeroes + " 军策 " + expectedCards);
        }
        foreach (var batch in batches.Where(b => b.Enabled))
        {
            batch.Enabled = false;
            var off = StoryCollectionCatalog.Parse(JsonUtility.ToJson(data), db);
            batch.Enabled = true;
            // 在最后一条造错，不能让前几条残留，其他批次仍须可用。
            bool isHero = batch.Anecdotes != null && batch.Anecdotes.Length > 0;
            NoteText last = isHero ? batch.NightNotes.Last() : batch.Epigraphs.Last();
            string line = last.Line;
            last.Line = "";
            var broken = StoryCollectionCatalog.Parse(JsonUtility.ToJson(data), db);
            last.Line = line;
            foreach (var catalog in new[] { off, broken })
            {
                var remaining = active.Where(b => b != batch);
                Require(catalog.Entries.Select(h => h.HeroId).SequenceEqual(remaining.SelectMany(b => b.Anecdotes ?? new StoryAnecdote[0]).Select(h => h.HeroId)),
                    batch.Task + " 关闭或损坏后逸闻串批");
                foreach (var entry in cards.Values)
                    Require(catalog.ReadEpigraph(entry.CardId) == (!isHero && batch.Epigraphs.Contains(entry) ? "" : entry.Line),
                        batch.Task + " 关闭或损坏后题记串批 " + entry.CardId);
            }
        }

        VerifyCollectionPages(db, full, heroes, notes, output);
        VerifyTacticNotes(db, full, preview, cards, output);
        Debug.Log("G18 验收通过，逐批加载、关闭和坏批隔离，逸闻和夜话各 " + heroes.Length + "，军策题记 " + cards.Count);
    }

    private static void VerifyCollectionPages(GameDatabase db, StoryCatalog full, StoryAnecdote[] heroes,
        Dictionary<string, NoteText> notes, string output)
    {
        foreach (int count in new[] { 1, heroes.Length })
        {
            ResetSafeArea();
            var bag = new StoryProgressBag();
            var storage = new CountingMetaStorage();
            var seed = StoryResultMeta(db, bag.Progress, storage, null, null);
            for (int i = heroes.Length - count; i < heroes.Length; i++)
                seed.Profile.HeroStats.Add(new HeroCareerStat { HeroId = heroes[i].HeroId, DeployCount = 1 });
            seed.SaveProfile();
            var meta = StoryResultMeta(db, bag.Progress, storage, null, null);
            using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
            {
                EnterStoryHub(scene, full);
                scene.Flow.ShowMetaRoster();
                string selected = count == 1 ? heroes.Last().HeroId : heroes.First().HeroId;
                FindButton(scene.Root, "名将卡_" + selected).onClick.Invoke();
                bag.ResetCounts();
                storage.ResetCounts();
                RaycastClick(scene, FindButton(scene.Root, "StoryCollectionEntry"));
                var book = scene.Flow.StoryOverlay;
                Require(FindText(book, "StoryCollectionCount").text.EndsWith(count + " / " + heroes.Length)
                    && FindText(book, "StoryCollectionBody").text == (count == 1 ? heroes.Last() : heroes.First()).Body,
                    "旧档出阵数或从将牌定位失败");
                if (count == 1)
                {
                    Shot(scene, 2400, 1080, Path.Combine(output, "g18-last-page.png"));
                    RaycastClick(scene, FindActiveButtonByText(book, "上一页"));
                    Require(FindText(book, "StoryCollectionSource").text == "", "旧档未出阵将领泄露出处");
                }
                else for (int i = 0; i < heroes.Length; i++)
                {
                    var hero = heroes[i];
                    if (i > 0 && i % 8 == 0) RaycastClick(scene, FindActiveButtonByText(book, "下一页"));
                    RaycastClick(scene, FindButton(book, "StoryCollectionHero_" + hero.HeroId));
                    var source = FindText(book, "StoryCollectionSource");
                    var body = FindText(book, "StoryCollectionBody");
                    Require(body.text == hero.Body && source.text == hero.Source && source.preferredWidth <= source.rectTransform.rect.width + 1
                        && FindText(book, "StoryCollectionTitle").text == db.FindHero(hero.HeroId).Name + " · " + hero.Title,
                        "逸闻正文、出处或标题错误 " + hero.HeroId);
                    if (hero.HeroId == "gan_ning" || hero.HeroId == "ju_yi" || hero.HeroId == "pang_tong")
                        Shot(scene, 1920, 1080, Path.Combine(output, "g18-" + hero.HeroId + ".png"));
                    RaycastClick(scene, FindButton(book, "StoryCollectionNightTab"));
                    var note = notes[hero.HeroId];
                    Require(source.text == "架空演绎" && body.text.StartsWith(note.Motive + "\n" + note.Line, StringComparison.Ordinal),
                        "夜话错配 " + hero.HeroId);
                    if (hero.HeroId == "taishi_ci") Shot(scene, 1920, 1200, Path.Combine(output, "g18-night.png"));
                    RaycastClick(scene, FindButton(book, "StoryCollectionAnecdoteTab"));
                }
                RaycastClick(scene, FindButton(book, "StoryCollectionClose"));
                Require(scene.Flow.StoryOverlay == null && bag.Writes == 0 && bag.Saves == 0 && storage.Writes == 0 && storage.Saves == 0,
                    "翻页回看产生存档写入或无法关闭");
            }
        }
    }

    private static void VerifyTacticNotes(GameDatabase db, StoryCatalog full, StoryCatalog preview,
        Dictionary<string, NoteText> cards, string output)
    {
        foreach (var story in new[] { full, preview })
        {
            ResetSafeArea();
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                EnterStoryHub(scene, story);
                var level = db.FindLevel("huangjin");
                scene.Flow.BeginBattle(level, new List<string>(level.RecommendedRoster));
                var session = scene.Flow.CurrentSession;
                var picked = (List<PickedTacticEntry>)typeof(BattleSession)
                    .GetField("pickedTactics", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
                var capsule = FindButton(scene.Root, "已选军策胶囊");
                capsule.onClick.Invoke();
                Require(FindRect(scene.Root, "已选军策浮窗") != null && FindRect(scene.Root, "已选军策行_1") == null, "空总览异常");
                FindButton(scene.Root, "关闭军策总览").onClick.Invoke();
                for (int start = 0; start < db.TacticCards.Count; start += 3)
                {
                    picked.Clear();
                    foreach (var card in db.TacticCards.Skip(start).Take(3))
                        picked.Add(new PickedTacticEntry { CardId = card.Id, Name = card.Name, Summary = card.Summary,
                            Rarity = card.Rarity, Archetype = card.Archetype, Stacks = card.MaxStacks > 1 ? 2 : 1 });
                    string before = BattleTacticModalView.BuildResultSummaryLine(session);
                    float time = session.Time;
                    capsule.onClick.Invoke();
                    var overview = FindRect(scene.Root, "已选军策浮窗");
                    for (int i = 0; i < picked.Count; i++)
                    {
                        var entry = picked[i];
                        var row = FindRect(overview, "已选军策行_" + (i + 1));
                        var note = FindText(row, "StoryTacticNote_" + entry.CardId);
                        bool show = !story.PreviewOnly && cards.ContainsKey(entry.CardId);
                        Require(show ? note != null && note.isActiveAndEnabled && note.text == "题记 · " + cards[entry.CardId].Line : note == null,
                            "题记未按开关显示或内容有误 " + entry.CardId);
                        var texts = row.GetComponentsInChildren<Text>();
                        Require(texts.Any(t => t.text == entry.Summary) && texts.Any(t => t.text.Contains(entry.Name + (entry.Stacks > 1 ? " ×2" : ""))),
                            "题记挤占原说明或叠层 " + entry.CardId);
                    }
                    if (!story.PreviewOnly && (start == 0 || start == 12 || start == 24))
                        Shot(scene, 1920, 1080, Path.Combine(output, "g18-tactics-" + start + ".png"));
                    FindButton(scene.Root, "关闭军策总览").onClick.Invoke();
                    Require(FindRect(scene.Root, "已选军策浮窗") == null && session.Time == time
                        && BattleTacticModalView.BuildResultSummaryLine(session) == before, "查看总览改变了军策或时间");
                }
            }
        }
    }

    private static void VerifyStoryFullAcceptance(GameDatabase db, StoryCatalog full, string json, string output)
    {
        foreach (string id in StoryProgress.LevelIds)
            VerifyStoryBattleParity(db, full, id, "perfect");
        VerifyStoryBattleParity(db, full, "huangjin", "normal");
        VerifyStoryBattleParity(db, full, "huangjin", "loss");

        VerifyFullReadOnlyRecovery(db, full);
        VerifyStoryFaultBoundaries(db, full);
        VerifyStoryBackgroundResult(db, full);
        VerifyStoryDrillResume(db, full);
        VerifyStoryResultDrillSuppressed(db, full, output);
        CaptureFullAcceptanceMatrix(db, full, json, output);
        UiMetaChecks.VerifyRosterBio(Path.Combine(output, "g12-roster"));
        Debug.Log("G12：战斗开关一致性、备份与历史阅读只读、整卷演武隔离、三比例截图和名将录验证通过。");
    }

    private static void VerifyStoryBattleParity(GameDatabase db, StoryCatalog full, string id, string outcome)
    {
        string baseline = RunStoryParityBattle(db, null, id, outcome);
        string enabled = RunStoryParityBattle(db, full, id, outcome);
        Require(baseline == enabled, "V01 剧情开关改变了战斗或已写战绩： " + id + "/" + outcome
            + " 关闭=" + baseline + " 开启=" + enabled);
        Debug.Log("V01 同种子、同布阵/选策、两倍速： " + id + "/" + outcome + " " + enabled);
    }

    private static string RunStoryParityBattle(GameDatabase db, StoryCatalog catalog, string id, string outcome)
    {
        ResetSafeArea();
        GameDatabase fixture = StoryBattleFixture(db, id, outcome);
        var bag = new StoryProgressBag();
        var storage = new CountingMetaStorage();
        var meta = StoryResultMeta(fixture, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(catalog);
            var level = fixture.FindLevel(id);
            scene.Flow.BeginBattle(level, new List<string> { "zhao_yun" });
            BattleSession first = scene.Flow.CurrentSession;
            RunStoryParitySession(scene, first, outcome);
            scene.Flow.CompleteBattle(first);
            string firstResult = StoryParityEvidence(first, bag, meta, id);
            Require((FindButton(scene.Root, "StoryResultRead") != null) == (catalog != null), "V01 剧情按钮没有随开关切换");
            if (outcome != "loss") return firstResult;

            scene.Flow.RetrySameFormation();
            BattleSession retry = scene.Flow.CurrentSession;
            Require(retry != null && retry != first, "V01 原阵再战未开启新会话");
            RunStoryParitySession(scene, retry, outcome);
            scene.Flow.CompleteBattle(retry);
            return firstResult + "/" + StoryParityEvidence(retry, bag, meta, id);
        }
    }

    private static void RunStoryParitySession(UiRefinementChecks.Scene scene, BattleSession session, string outcome)
    {
        MethodInfo seed = typeof(BattleSession).GetMethod("InitializeTactics", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(seed != null, "V01 找不到只供验收的固定种子接点");
        seed.Invoke(session, new object[] { 18363013u });
        Require(session.TacticSeed == 18363013u, "V01 未使用固定种子");
        if (outcome == "perfect") Require(session.TryRecruit("zhao_yun", 0) == null, "V01 布阵失败");
        session.SetSpeed(2);
        session.Start();
        for (int i = 0; i < 5000 && session.State != BattleState.Victory && session.State != BattleState.Defeat; i++)
        {
            if (session.State == BattleState.TacticDraft)
            {
                TacticDraftState draft = session.PendingTacticDraft;
                Require(draft != null && draft.Options != null && draft.Options.Count > 0, "V01 选策无选项");
                Require(session.TryPickTactic(draft.Options[0].Id) == null, "V01 固定选择首张可用卡失败");
            }
            scene.Flow.Tick(.05f);
        }
        Require(session.State == (outcome == "loss" ? BattleState.Defeat : BattleState.Victory), "V01 实际胜负不符");
    }

    private static string StoryParityEvidence(BattleSession session, StoryProgressBag bag, MetaProfileService meta, string id)
    {
        // 只比实质成绩，不比较记录生成时间戳。
        FastestRecord best = bag.Progress.GetFastestRecord(id, session.RuleVersion);
        FastestRecord recent = bag.Progress.GetRecentRecord(id, session.RuleVersion);
        RaceRecord race = bag.Progress.GetRaceRecord(id, session.RuleVersion);
        return string.Join("|", new object[] { session.State, session.CastleHealth, session.LeakedCount,
            session.DefeatedBossCount, session.BossBreachCount, session.Gold, session.GoldSpent, session.ElapsedSeconds,
            session.RaceElapsedSeconds, session.SpeedMask, meta.Profile.MeritBalance, meta.Profile.TotalBattles,
            meta.Profile.PerfectLevelIds.Contains(id), bag.Progress.IsCleared(id), bag.Progress.GetBestCastle(id),
            best == null ? "-" : best.ElapsedMilliseconds.ToString(),
            recent == null ? "-" : recent.ElapsedMilliseconds.ToString(),
            race == null ? "-" : race.ElapsedMilliseconds.ToString() });
    }

    private static void VerifyFullReadOnlyRecovery(GameDatabase db, StoryCatalog full)
    {
        var bag = new StoryProgressBag();
        bag.SeedCleared("huangjin", "hulao");
        var storage = new CountingMetaStorage();
        var seed = StoryResultMeta(db, bag.Progress, storage, new[] { "huangjin", "hulao" }, new[] { "huangjin", "guandu" });
        seed.SaveProfile();
        seed.SaveProfile();
        storage.CorruptRaw(MetaProfileService.MainKey, "{bad main");
        var restored = new MetaProfileService(storage, db, bag.Progress);
        using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, restored))
        {
            EnterStoryHub(scene, full);
            bag.ResetCounts();
            storage.ResetCounts();
            StorySnapshot snapshot;
            Require(scene.Flow.TryCaptureStory("huangjin", out snapshot) && snapshot.HasPerfect("huangjin")
                && !snapshot.HasPerfect("guandu"), "V02 备份未恢复可信完美或未过滤孤条");
            RaycastClick(scene, FindButton(scene.Root, "StoryHub"));
            foreach (string id in StoryProgress.LevelIds)
                RaycastClick(scene, FindButton(scene.Flow.StoryOverlay, "StoryNav_" + id));
            scene.Flow.HandleBack();
            scene.Flow.ShowIntel(db.FindLevel("huangjin"));
            RaycastClick(scene, FindButton(scene.Root, "StoryIntel"));
            scene.Flow.HandleBack();
            Require(bag.Writes == 0 && bag.Saves == 0 && storage.Writes == 0 && storage.Saves == 0,
                "V02 备份恢复后的只读回看不得增加任何存档写入");
        }
    }


    private sealed class FaultMetaStorage : IMetaStorage
    {
        private readonly Dictionary<string, string> current = new Dictionary<string, string>();
        private readonly Dictionary<string, string> committed = new Dictionary<string, string>();
        public bool FailSave;
        public int RejectedSaves;

        public string ReadString(string key)
        {
            string value;
            return current.TryGetValue(key, out value) ? value : "";
        }

        public void WriteString(string key, string value) { current[key] = value; }

        public void Save()
        {
            if (FailSave) { RejectedSaves++; throw new IOException("V03 模拟 Meta 落盘失败"); }
            committed.Clear();
            foreach (var pair in current) committed.Add(pair.Key, pair.Value);
        }

        public InMemoryMetaStorage Reopen()
        {
            var reopened = new InMemoryMetaStorage();
            foreach (var pair in committed) reopened.WriteString(pair.Key, pair.Value);
            return reopened;
        }
    }

    private static void VerifyStoryFaultBoundaries(GameDatabase db, StoryCatalog full)
    {
        ResetSafeArea();
        const string id = "huangjin";
        GameDatabase fixture = StoryBattleFixture(db, id, "perfect");
        var bag = new StoryProgressBag();
        var device = new FaultMetaStorage();
        var meta = StoryResultMeta(fixture, bag.Progress, device, null, null);
        meta.SaveProfile();
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(full);
            device.FailSave = true;
            BattleSession battle = StoryFight(scene, fixture, id, "perfect", false);
            scene.Flow.CompleteBattle(battle);
            Require(device.RejectedSaves > 0 && bag.Progress.IsCleared(id), "V03 Meta 失败没有触发或吞掉了独立普通通关");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Require(scene.Flow.StoryPageId == id && !HasVisibleStoryText(scene.Flow.StoryOverlay, "永久保存成功"),
                "V03 Meta 托管错误不可宣称已永久保存");
        }
        var reopened = new MetaProfileService(device.Reopen(), fixture, bag.Progress);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, reopened))
        {
            EnterStoryHub(scene, full);
            StorySnapshot snapshot;
            Require(scene.Flow.TryCaptureStory(id, out snapshot) && snapshot.HasClear(id) && !snapshot.HasPerfect(id),
                "V03 重启必须按已落盘记录，不得把内存加笔视为永久");
        }

        fixture = StoryBattleFixture(db, id, "loss");
        var progress = new GameProgress((key, fallback) =>
        {
            if (key.StartsWith("yanyi.fastest.", StringComparison.Ordinal)) throw new IOException("V03 模拟最快读取失败");
            return fallback;
        }, (key, value) => { }, () => { });
        using (var scene = new UiRefinementChecks.Scene(fixture, progress))
        {
            scene.Flow.InitializeStory(full);
            BattleSession battle = StoryFight(scene, fixture, id, "loss", false);
            scene.Flow.CompleteBattle(battle);
            Require(HasVisibleStoryText(scene.Root, "普通通关历史读取失败")
                && StoryResultButtonLabel(scene.Root) == "看旧事", "V03 最快读取失败应保留告警和普通败局入口");
        }
    }

    private static void VerifyStoryBackgroundResult(GameDatabase db, StoryCatalog full)
    {
        ResetSafeArea();
        var fixture = StoryBattleFixture(db, "huangjin", "perfect");
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            scene.Flow.InitializeStory(full);
            BattleSession battle = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(battle);
            Button reply = FindButton(scene.Root, "StoryResultRead");
            RaycastClick(scene, reply);
            RectTransform overlay = scene.Flow.StoryOverlay;
            Require(overlay != null && !scene.Flow.TryOpenStory("huangjin", true), "V06 双开必须保留第一阅读层");
            scene.Flow.SetApplicationFocused(false);
            scene.Flow.SetApplicationPaused(true);
            scene.Flow.HandleBack();
            scene.Flow.Tick(3f);
            Require(scene.Flow.StoryOverlay == overlay && scene.Flow.CurrentSession == battle
                && battle.State == BattleState.Victory, "V06 后台误关阅读层或重建结算");
            scene.Flow.SetApplicationPaused(false);
            scene.Flow.SetApplicationFocused(true);
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && FindButton(scene.Root, "StoryResultRead") == reply, "V06 回前台后未回同一战报");
        }
    }

    private static void VerifyStoryDrillResume(GameDatabase db, StoryCatalog full)
    {
        ResetSafeArea();
        var bag = new StoryProgressBag();
        var storage = new CountingMetaStorage();
        var meta = StoryResultMeta(db, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(full);
            scene.Flow.ShowDrill();
            bag.ResetCounts();
            storage.ResetCounts();
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            BattleSession drill = scene.Flow.CurrentSession;
            drill.SetSpeed(3);
            for (int i = 0; i < 8000 && drill.State == BattleState.Running && drill.Checkpoint.Wave < 6; i++)
                scene.Flow.Tick(.10f);
            Require(drill.State == BattleState.Running && drill.Checkpoint.Wave >= 6
                && !scene.Flow.StoryEnabled && FindButton(scene.Root, "StoryResultRead") == null, "V04 六波仍应为隔离演武");
            int wave = drill.Checkpoint.Wave;
            scene.Flow.HandleBack();
            FindButton(scene.Root, "保存退出").onClick.Invoke();
            scene.Flow.ShowDrill();
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            BattleSession resumed = scene.Flow.CurrentSession;
            Require(resumed != drill && resumed.IsDrill && resumed.Checkpoint.Wave == wave && !scene.Flow.StoryEnabled,
                "V04 演武应从保存波恢复且不加载世界观");
            scene.Flow.HandleBack();
            FindButton(scene.Root, "收兵结算").onClick.Invoke();
            Require(FindButton(scene.Root, "StoryResultRead") == null && bag.Writes == 0 && bag.Saves == 0
                && storage.Writes == 0 && storage.Saves == 0 && meta.Profile.MeritBalance == 0,
                "V04 演武保存/恢复/收兵不能改战役与军功");
        }
    }

    private static void CaptureFullAcceptanceMatrix(GameDatabase db, StoryCatalog full, string json, string output)
    {
        string dir = Path.Combine(output, "g12-matrix");
        Directory.CreateDirectory(dir);
        string old = full.FindChapter("huangjin").After;
        string longBody = string.Join("\n\n", Enumerable.Repeat(old, 12).ToArray());
        // 原 JSON 用转义换行；只把黄巾 After 加长到可滚范围，不改生产内容。
        string longJson = ReplaceOnce(json, "\"" + old.Replace("\n", "\\n") + "\"",
            "\"" + longBody.Replace("\n", "\\n") + "\"");
        StoryCatalog longCatalog = StoryCatalog.Parse(longJson, db);
        for (int i = 0; i < 3; i++)
        {
            int w = new[] { 1920, 2400, 1920 }[i], h = new[] { 1080, 1080, 1200 }[i];
            string ratio = w + "x" + h;
            ResetSafeArea();
            using (var scene = new UiRefinementChecks.Scene(db))
            {
                EnterStoryHub(scene, full);
                Shot(scene, w, h, Path.Combine(dir, ratio + "-hub.png"));
                scene.Flow.BeginRecommended(db.FindLevel("huangjin"));
                Shot(scene, w, h, Path.Combine(dir, ratio + "-prep.png"));
            }
            CaptureMatrixPage(db, longCatalog, new[] { "huangjin" }, null, "huangjin", dir, ratio, "long-reply", w, h, true);
            CaptureMatrixPage(db, full, new[] { "finale" }, null, "ending", dir, ratio, "interim", w, h, false);
            string[] all = StoryProgress.LevelIds.ToArray();
            CaptureMatrixPage(db, full, all, null, "ending", dir, ratio, "ending", w, h, false);
            CaptureMatrixPage(db, full, all, all, "extra", dir, ratio, "extra", w, h, false);
            foreach (string kind in new[] { "perfect", "loss" })
            {
                ResetSafeArea();
                GameDatabase fixture = StoryBattleFixture(db, "huangjin", kind);
                using (var scene = new UiRefinementChecks.Scene(fixture))
                {
                    scene.Flow.InitializeStory(full);
                    BattleSession session = StoryFight(scene, fixture, "huangjin", kind, false);
                    scene.Flow.CompleteBattle(session);
                    Require(FindButton(scene.Root, "StoryResultRead") != null, "V08 截图战报无剧情入口");
                    Shot(scene, w, h, Path.Combine(dir, ratio + "-" + (kind == "perfect" ? "victory" : "defeat") + ".png"));
                }
            }
        }
    }

    private static void CaptureMatrixPage(GameDatabase db, StoryCatalog full, string[] cleared, string[] perfect,
        string page, string dir, string ratio, string name, int w, int h, bool scrollRequired)
    {
        ResetSafeArea();
        GameProgress progress = ProgressWithCleared(cleared);
        var meta = StoryResultMeta(db, progress, new CountingMetaStorage(), cleared, perfect);
        using (var scene = new UiRefinementChecks.Scene(db, progress, meta))
        {
            EnterStoryHub(scene, full);
            Require(scene.Flow.TryOpenStory(page, scrollRequired), "V08 无法打开：" + page);
            RectTransform reading = scene.Flow.StoryOverlay;
            Shot(scene, w, h, Path.Combine(dir, ratio + "-" + name + ".png"));
            Button close = FindButton(reading, StoryBookView.CloseName);
            Rect screen = ScreenRect(scene, (RectTransform)close.transform, w, h);
            Require(screen.xMin >= -1 && screen.yMin >= -1 && screen.xMax <= w + 1 && screen.yMax <= h + 1,
                "V08 关闭热区越界：" + ratio + "/" + name);
            if (scrollRequired)
            {
                ScrollRect scroll = reading.GetComponentInChildren<ScrollRect>();
                Require(scroll != null && scroll.content.rect.height > scroll.viewport.rect.height, "V08 长回信必须可滚");
                scroll.verticalNormalizedPosition = 0;
                Canvas.ForceUpdateCanvases();
                Require(scroll.content.anchoredPosition.y > 0, "V08 滚动实际位置未变化");
            }
            RaycastClick(scene, close);
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Main", "V08 阅读层未回到原帅帐");
        }
    }

    private static void VerifyPreviewJourney(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        // 只在副本缩短敌波；保留正式阵台和推荐阵容，连续操作同一个流程。
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "defeat");
        LevelDefinition level = fixture.FindLevel("huangjin");
        level.Slots = db.FindLevel("huangjin").Slots;
        EnemyDefinition enemy = fixture.FindEnemy("boss_zhang_liao");
        enemy.MaxHealth = 10000000;
        enemy.CastleDamage = 200;
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            EnterStoryHub(scene, preview);
            RaycastClick(scene, FindButton(scene.Root, "StoryHub"));
            Require(scene.Flow.StoryPageId == "prologue", "新档应从序章开始");
            scene.Flow.HandleBack();
            FindButton(scene.Root, "大厅出征").onClick.Invoke();
            BattleSession first = scene.Flow.CurrentSession;
            Require(first.Heroes.Count == 10 && ActiveStoryPrep(scene) != null, "新档出征缺少推荐布阵或委托");
            var slots = first.Heroes.ToDictionary(h => h.Definition.Id, h => h.SlotId);
            FindButton(scene.Root, "战场主操作").onClick.Invoke();
            for (int i = 0; i < 300 && first.State == BattleState.Running; i++) scene.Flow.Tick(.05f);
            Require(first.State == BattleState.Defeat, "短波应产生失守");
            scene.Flow.CompleteBattle(first);
            Shot(scene, 1920, 1080, Path.Combine(output, "story-retry-defeat.png"));
            enemy.CastleDamage = 1;
            RaycastClick(scene, FindButton(scene.Root, "结算原阵再战"));
            BattleSession retry = scene.Flow.CurrentSession;
            Require(retry != first && retry.Heroes.Count == slots.Count && ActiveStoryPrep(scene) == null
                && retry.Heroes.All(h => slots[h.Definition.Id] == h.SlotId), "原阵再战应恢复十将站位且不重播委托");
            FindButton(scene.Root, "战场主操作").onClick.Invoke();
            for (int i = 0; i < 300 && retry.State == BattleState.Running; i++) scene.Flow.Tick(.05f);
            Require(retry.State == BattleState.Victory, "再战应产生胜利");
            scene.Flow.CompleteBattle(retry);
            Button read = FindButton(scene.Root, "StoryResultRead");
            RaycastClick(scene, read);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter, "再战胜利应能读回信");
            scene.Flow.HandleBack();
            Require(FindButton(scene.Root, "StoryResultRead") == read, "返回应保留同一份战报");
            RaycastClick(scene, FindActiveButtonByText(scene.Root, "下一关"));
            Require(scene.Flow.CurrentLevel.Id == "hulao" && ActiveStoryPrep(scene) == null, "预览虎牢不应出现委托");
            scene.Flow.ShowMainMenu();
            RaycastClick(scene, FindButton(scene.Root, "StoryHub"));
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter, "帅帐应能回看再战取得的回信");
            Debug.Log("G09 连续流程通过：序章、出征、失守、十将原阵再战、胜利、读信、返回、虎牢、帅帐回看");
        }
    }

    private static void VerifyStoryResultLayoutAndFirstClear(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "normal");
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "normal", false);
            scene.Flow.CompleteBattle(session);
            Require(scene.Flow.PageKind == "Battle", "结算后应仍在战斗页");
            LevelDefinition level = fixture.FindLevel("huangjin");
            StoryChapterData chapter = preview.FindChapter("huangjin");
            Require(scene.Flow.StoryLastNewLevelId == "huangjin", "首胜后应记录本次新增章节");
            Button storyButton = FindButton(scene.Root, "StoryResultRead");
            Require(storyButton != null && storyButton.gameObject.activeInHierarchy, "首胜普通结果缺少 StoryResultRead");
            Require(StoryResultButtonLabel(scene.Root) == "读回信", "首胜普通按钮应为读回信，实际 " + StoryResultButtonLabel(scene.Root));
            Text subline = FindText(scene.Root, "StoryResultSubline");
            Require(subline != null && subline.gameObject.activeInHierarchy && subline.text == chapter.Win,
                "胜利副行应接章节 Win，实际=" + (subline == null ? "<null>" : subline.text));

            Require(subline.fontSize >= 22 && subline.transform.parent == storyButton.transform.parent
                && subline.preferredWidth <= subline.rectTransform.rect.width, "战报短句应在按钮外完整可读");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-header.png"));
            Button toggle = FindButton(scene.Root, "竞速详情开关");
            Require(toggle != null, "结算缺少原有竞速详情开关");
            RectTransform storyRect = (RectTransform)storyButton.transform;
            RectTransform toggleRect = (RectTransform)toggle.transform;
            Require(storyRect.parent == toggleRect.parent, "StoryResultRead 与竞速详情开关应同挂结算纸面");
            Require(Mathf.Abs(storyRect.anchoredPosition.x - 526f) < .1f
                && Mathf.Abs(storyRect.anchoredPosition.y + 27f) < .1f
                && Mathf.Abs(storyRect.sizeDelta.x - 178f) < .1f
                && Mathf.Abs(storyRect.sizeDelta.y - 64f) < .1f,
                "StoryResultRead 应为右栏相对 (526,27,178,64)，实际 pos=" + storyRect.anchoredPosition + " size=" + storyRect.sizeDelta);
            Require(Mathf.Abs(toggleRect.anchoredPosition.x - 732f) < .1f
                && Mathf.Abs(toggleRect.sizeDelta.x - 178f) < .1f
                && Mathf.Abs(toggleRect.sizeDelta.y - 64f) < .1f, "竞速详情开关应保持从 x=732 开始");
            Require(storyRect.anchoredPosition.x + storyRect.sizeDelta.x <= 732f - 18f,
                "StoryResultRead 与竞速详情开关的扩展热区间隔不足");
            Vector4 storyPadding = storyButton.GetComponent<Image>().raycastPadding;
            Vector4 togglePadding = toggle.GetComponent<Image>().raycastPadding;
            Require(storyPadding.x < 0f && storyPadding.z < 0f && storyPadding.y < 0f && storyPadding.w < 0f,
                "StoryResultRead 应设置负值 raycastPadding 扩大热区");
            Require(togglePadding.x < 0f, "竞速详情开关应保持扩大的可点击热区");
            Text title = scene.Root.GetComponentsInChildren<Text>(true).FirstOrDefault(t =>
                t.gameObject.activeInHierarchy && t.text == "守关大捷");
            Require(title != null && Mathf.Abs(title.rectTransform.sizeDelta.x - 400f) < .1f,
                "有战报入口时标题宽应收至 400，实际=" + (title == null ? "<null>" : title.rectTransform.sizeDelta.x.ToString()));

            Text levelLine = scene.Root.GetComponentsInChildren<Text>(true).FirstOrDefault(t =>
                t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text)
                && t.text.StartsWith(level.Name + " · ", StringComparison.Ordinal));
            Require(levelLine != null && HasVisibleStoryText(scene.Root, "全部波次完成"), "关名或胜利摘要缺失");
            Require(HasVisibleStoryText(scene.Root, "普通通关历史参考"), "既有普通通关参考信息缺失");
            Require(HasVisibleStoryText(scene.Root, "返回关卡"), "既有底部返回关卡按钮缺失");
            Rect storyScreen = RootSpaceRect(scene.Root, storyRect);
            Require(!storyScreen.Overlaps(RootSpaceRect(scene.Root, levelLine.rectTransform)), "StoryResultRead 不得盖住关名行");
            Require(!storyScreen.Overlaps(RootSpaceRect(scene.Root, toggleRect)), "StoryResultRead 不得盖住竞速详情开关");
            RectTransform panel = (RectTransform)storyRect.parent;
            foreach (Button other in panel.GetComponentsInChildren<Button>(true))
            {
                if (!other.gameObject.activeInHierarchy || other == storyButton) continue;
                Require(!storyScreen.Overlaps(RootSpaceRect(scene.Root, (RectTransform)other.transform)),
                    "StoryResultRead 不得覆盖既有按钮或统计：" + other.name);
            }

            RaycastClick(scene, storyButton);
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                "首胜普通点击应打开黄巾回信");
            RectTransform overlay = scene.Flow.StoryOverlay;
            Text pageTitle = FindText(overlay, "StoryTitle");
            Text body = FindText(overlay, StoryBookView.BodyName);
            Require(pageTitle != null && pageTitle.text == chapter.Title, "首胜普通回信标题不符");
            Require(body != null && body.text == chapter.After && !body.text.Contains(chapter.Perfect),
                "首胜普通应只读 After 且不得带完美加笔");
            Require(!FindText(overlay, "StoryQuote").gameObject.activeInHierarchy, "回信不得混入敌将引语");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-first-clear.png"));
            RaycastClick(scene, FindButton(overlay, StoryBookView.CloseName));
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Battle", "关闭战报回信应回到原结算页");
            Require(FindButton(scene.Root, "StoryResultRead") == storyButton && HasVisibleStoryText(scene.Root, "普通通关历史参考"),
                "关闭战报回信不得重建结算页或丢失原提示");
        }
    }

    private static void VerifyStoryResultPerfectionAndReplay(GameDatabase db, StoryCatalog preview, string output)
    {
        StoryChapterData chapter = preview.FindChapter("huangjin");
        ResetSafeArea();
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "perfect");
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(StoryResultButtonLabel(scene.Root) == "读回信", "首胜即完美按钮应为读回信");
            Text merit = FindText(scene.Root, "结算本局军功");
            Require(merit != null && merit.text.Contains("首通 +") && merit.text.Contains("完美 +"),
                "首胜即完美应保留首通与完美军功，实际=" + (merit == null ? "<null>" : merit.text));
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text.Contains(chapter.After) && body.text.Contains(chapter.Perfect),
                "首胜即完美回信正文应显示 After 与 Perfect");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-first-perfect.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen, "首胜即完美关闭失败");
        }

        StoryProgressBag bag = new StoryProgressBag();
        bag.SeedCleared("huangjin");
        CountingMetaStorage storage = new CountingMetaStorage();
        fixture = StoryBattleFixture(db, "huangjin", "perfect");
        MetaProfileService meta = StoryResultMeta(fixture, bag.Progress, storage, new[] { "huangjin" }, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(StoryResultButtonLabel(scene.Root) == "读加笔", "首次补完美按钮应为读加笔");
            Text merit = FindText(scene.Root, "结算本局军功");
            Require(merit != null && !merit.text.Contains("首通 +") && merit.text.Contains("完美 +"),
                "补加笔不得再领首通军功，实际=" + (merit == null ? "<null>" : merit.text));
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text.Contains(chapter.After) && body.text.Contains(chapter.Perfect),
                "补加笔应打开已有回信并补上完美正文");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-first-perfect-addendum.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen, "补加笔关闭失败");
        }

        bag = new StoryProgressBag();
        bag.SeedCleared("huangjin");
        storage = new CountingMetaStorage();
        fixture = StoryBattleFixture(db, "huangjin", "perfect");
        meta = StoryResultMeta(fixture, bag.Progress, storage, new[] { "huangjin" }, new[] { "huangjin" });
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(StoryResultButtonLabel(scene.Root) == "回看旧信", "普通重游按钮应为回看旧信");
            Require(scene.Flow.StoryLastNewLevelId == null, "普通重游不得覆盖本次新增章节记录");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text.Contains(chapter.After) && body.text.Contains(chapter.Perfect),
                "回看旧信应保留原回信与既有加笔");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-replay.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen, "回看旧信关闭失败");
        }
    }

    private static void VerifyStoryResultDefeat(GameDatabase db, StoryCatalog preview, string runtimeJson, string output)
    {
        ResetSafeArea();
        StoryChapterData chapter = preview.FindChapter("huangjin");
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "defeat");
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "defeat", false);
            string defeatReason = session.DefeatReason;
            scene.Flow.CompleteBattle(session);
            Require(HasVisibleStoryText(scene.Root, "此局失守"), "败局结算标题缺失");
            Require(!string.IsNullOrEmpty(defeatReason) && HasVisibleStoryText(scene.Root, defeatReason), "败局结算保留真实失败原因");
            Require(HasVisibleStoryText(scene.Root, "再战建议"), "败局结算缺少重试建议");
            Require(StoryResultButtonLabel(scene.Root) == "看旧事", "先败按钮应为看旧事");
            Text subline = FindText(scene.Root, "StoryResultSubline");
            Require(subline != null && subline.gameObject.activeInHierarchy && subline.text == chapter.Loss,
                "败局副行应接章节 Loss，实际=" + (subline == null ? "<null>" : subline.text));
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Require(scene.Flow.StoryPageId == "huangjin" && !scene.Flow.StoryShowingAfter, "看旧事应落在黄巾 Before");
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Text condition = FindText(scene.Flow.StoryOverlay, StoryBookView.ConditionName);
            Require(body != null && body.text == chapter.Before && condition != null && !condition.gameObject.activeSelf,
                "看旧事应显示完整旧事正文");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-defeat.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && scene.Flow.StoryLastNewLevelId == null
                && !scene.Flow.Progress.IsCleared("huangjin"), "败局回旧事不得写入通关或新增记录");
        }

        StoryProgressBag bag = new StoryProgressBag();
        bag.SeedCleared("huangjin");
        CountingMetaStorage storage = new CountingMetaStorage();
        fixture = StoryBattleFixture(db, "huangjin", "defeat");
        MetaProfileService meta = StoryResultMeta(fixture, bag.Progress, storage,
            new[] { "huangjin" }, new[] { "huangjin" });
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "defeat", false);
            string defeatReason = session.DefeatReason;
            scene.Flow.CompleteBattle(session);
            Require(HasVisibleStoryText(scene.Root, "此局失守")
                && !string.IsNullOrEmpty(defeatReason) && HasVisibleStoryText(scene.Root, defeatReason)
                && HasVisibleStoryText(scene.Root, "再战建议"), "胜后败应保留真实失守原因与建议");
            Require(StoryResultButtonLabel(scene.Root) == "回看旧信", "胜后败按钮应为回看旧信");
            Text subline = FindText(scene.Root, "StoryResultSubline");
            Require(subline != null && subline.gameObject.activeInHierarchy && subline.text == chapter.Loss,
                "胜后败副行应接章节 Loss");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text.Contains(chapter.After) && body.text.Contains(chapter.Perfect),
                "胜后败应能回看原回信与既有加笔");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-defeat-review.png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && bag.Progress.IsCleared("huangjin")
                && scene.Flow.StoryLastNewLevelId == null, "胜后败不得清除旧通关或改写新增记录");
        }

        string longLoss = new string('长', 96);
        string longJson = ReplaceOnce(runtimeJson, "\"Loss\": \"" + chapter.Loss + "\"", "\"Loss\": \"" + longLoss + "\"");
        StoryCatalog longCatalog = StoryCatalog.Parse(longJson, db);
        Require(longCatalog.Enabled && longCatalog.PreviewOnly, "超长 Loss 容错夹具解析失败");
        fixture = StoryBattleFixture(db, "huangjin", "defeat");
        using (var scene = new UiRefinementChecks.Scene(fixture))
        {
            scene.Flow.InitializeStory(longCatalog);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "defeat", false);
            scene.Flow.CompleteBattle(session);
            Require(StoryResultButtonLabel(scene.Root) == "看旧事", "超长 Loss 败局按钮仍应看旧事");
            Text subline = FindText(scene.Root, "StoryResultSubline");
            Require(subline == null || !subline.gameObject.activeInHierarchy || subline.text.Length == 0,
                "败局按钮没有余位时不得硬塞 Loss");
            Require(HasVisibleStoryText(scene.Root, "再战建议") && HasVisibleStoryText(scene.Root, "此局失守"),
                "超长 Loss 不应挤掉失败原因与建议");
        }
    }

    private static void VerifyTemporaryReplyNavigation(GameDatabase db, StoryCatalog full)
    {
        // 仅差黄巾时写入内存成功、落盘失败，翻页不能把本局临时回信当成第五封永久回信。
        string[] ids = { "hulao", "guandu", "chibi", "finale" };
        StoryProgressBag bag = new StoryProgressBag();
        bag.SeedCleared(ids);
        bool rejectSave = true;
        GameProgress progress = new GameProgress(
            (key, fallback) => { int value; return bag.Values.TryGetValue(key, out value) ? value : fallback; },
            (key, value) => { bag.Writes++; bag.Values[key] = value; },
            () => { bag.Saves++; if (rejectSave) { rejectSave = false; throw new IOException("注入普通保存失败"); } });
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "perfect");
        MetaProfileService meta = StoryResultMeta(fixture, progress, new CountingMetaStorage(), ids, ids);
        using (var scene = new UiRefinementChecks.Scene(fixture, progress, meta))
        {
            scene.Flow.InitializeStory(full);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(progress.IsCleared("huangjin") && StoryResultButtonLabel(scene.Root) == "本局回信",
                "失败夹具应留下内存通关位及临时回信");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            RectTransform overlay = scene.Flow.StoryOverlay;
            RaycastClick(scene, FindButton(overlay, "StoryNav_ending"));
            Require(FindText(overlay, "StoryTitle").text == full.Interim.Title, "临时回信翻页不得提前解锁终章");
            RaycastClick(scene, FindButton(overlay, "StoryNav_extra"));
            Require(FindText(overlay, StoryBookView.ConditionName).gameObject.activeInHierarchy
                && !HasVisibleStoryText(overlay, full.Extra.Body), "临时回信翻页不得提前解锁番外");
        }
    }

    private static void VerifyStoryResultSaveFailures(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        StoryChapterData chapter = preview.FindChapter("huangjin");
        // 普通保存失败：写入内存后保存抛错，当前战报只给单次临时回信。
        StoryProgressBag bag = new StoryProgressBag();
        bool rejectSave = true;
        GameProgress progress = new GameProgress(
            (key, fallback) => { int value; return bag.Values.TryGetValue(key, out value) ? value : fallback; },
            (key, value) => { bag.Writes++; bag.Values[key] = value; },
            () => { bag.Saves++; if (rejectSave) { rejectSave = false; throw new IOException("注入普通保存失败"); } });
        CountingMetaStorage storage = new CountingMetaStorage();
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "perfect");
        MetaProfileService meta = StoryResultMeta(fixture, progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(progress.IsCleared("huangjin"), "保存失败夹具应已写入内存通关位");
            Require(HasVisibleStoryText(scene.Root, "普通通关结果保存失败，请重试。"), "普通保存失败告警不得丢失");
            Require(StoryResultButtonLabel(scene.Root) == "本局回信", "普通保存失败按钮应为本局回信");
            Text subline = FindText(scene.Root, "StoryResultSubline");
            Require(subline != null && subline.gameObject.activeInHierarchy && subline.text == chapter.Win,
                "保存失败胜利副行仍接章节 Win");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Text condition = FindText(scene.Flow.StoryOverlay, StoryBookView.ConditionName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text == chapter.After && condition != null && !condition.gameObject.activeSelf,
                "即使能读到通关位，保存失败也只给单次临时回信");
            Require(!body.text.Contains(chapter.Perfect), "保存失败临时回信不得推断完美加笔");
            Require(scene.Flow.StoryLastNewLevelId == null, "临时回信不得记作已解锁新增章节");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-save-failed.png"));
            scene.Flow.HandleBack();
            Require(progress.IsCleared("huangjin") && HasVisibleStoryText(scene.Root, "普通通关结果保存失败，请重试。"),
                "关闭临时回信不得人工清除底层成绩或告警");
        }

        // 普通写入即失败：底层读不到通关位，战报仍能显示本局临时正文，但不写回。
        bag = new StoryProgressBag();
        bool rejectFirstWrite = true;
        progress = new GameProgress(
            (key, fallback) => { int value; return bag.Values.TryGetValue(key, out value) ? value : fallback; },
            (key, value) =>
            {
                bag.Writes++;
                if (rejectFirstWrite) { rejectFirstWrite = false; throw new IOException("注入普通写入失败"); }
                bag.Values[key] = value;
            },
            () => { bag.Saves++; });
        storage = new CountingMetaStorage();
        fixture = StoryBattleFixture(db, "huangjin", "perfect");
        meta = StoryResultMeta(fixture, progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(!progress.IsCleared("huangjin"), "写入失败夹具不应留下通关位");
            Require(HasVisibleStoryText(scene.Root, "普通通关结果保存失败，请重试。"), "写入失败告警缺失");
            Require(StoryResultButtonLabel(scene.Root) == "本局回信", "写入失败按钮应为本局回信");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Text condition = FindText(scene.Flow.StoryOverlay, StoryBookView.ConditionName);
            Require(scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter
                && body != null && body.text == chapter.After && condition != null && !condition.gameObject.activeSelf,
                "底层读不到通关位时仍应展示本局单次临时回信");
            Require(!body.text.Contains(chapter.Perfect), "写入失败临时回信不得附完美加笔");
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && !progress.IsCleared("huangjin") && scene.Flow.StoryLastNewLevelId == null,
                "关闭临时回信后底层仍不得被写回解锁");
        }

        // 未来版本只读：Meta 不返回结算结果，不得虚构完美或结局。
        bag = new StoryProgressBag();
        storage = new CountingMetaStorage();
        storage.CorruptRaw(MetaProfileService.MainKey, "{\"EnvelopeVersion\":2,\"Checksum\":0,\"PayloadJson\":\"\"}");
        fixture = StoryBattleFixture(db, "huangjin", "perfect");
        meta = new MetaProfileService(storage, fixture, bag.Progress);
        Require(meta.ReadOnlyFutureVersion && meta.MetaEnabled, "未来版本夹具未进入只读保护态");
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(StoryResultButtonLabel(scene.Root) == "读回信", "只读未来版本只应读首次守成回信");
            RaycastClick(scene, FindButton(scene.Root, "StoryResultRead"));
            Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
            Require(body != null && body.text == chapter.After && !body.text.Contains(chapter.Perfect),
                "未来版本只读不得虚构完美加笔");
            Require(!meta.Profile.PerfectLevelIds.Contains("huangjin"), "只读未来版本不得写入完美名单");
            scene.Flow.HandleBack();
        }
    }

    private static void CheckStoryResultRow(GameDatabase source, StoryCatalog catalog, string levelId, string kind,
        string[] progressCleared, string[] metaCleared, string[] metaPerfect,
        string expectedButton, string expectedPageId, string expectedTitle, bool expectedAfter,
        string shotName, string output, Action<UiRefinementChecks.Scene> inspect = null)
    {
        ResetSafeArea();
        GameDatabase fixture = StoryBattleFixture(source, levelId, kind);
        StoryProgressBag bag = new StoryProgressBag();
        bag.SeedCleared(progressCleared);
        CountingMetaStorage storage = new CountingMetaStorage();
        MetaProfileService meta = StoryResultMeta(fixture, bag.Progress, storage, metaCleared, metaPerfect);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(catalog);
            BattleSession session = StoryFight(scene, fixture, levelId, kind, false);
            scene.Flow.CompleteBattle(session);
            Button storyButton = FindButton(scene.Root, "StoryResultRead");
            Require(storyButton != null && storyButton.gameObject.activeInHierarchy, shotName + " 缺少战报阅读按钮");
            string actualButton = StoryResultButtonLabel(scene.Root);
            Require(actualButton == expectedButton,
                shotName + " 按钮应为 " + expectedButton + "，实际 " + actualButton);
            StoryChapterData chapter = catalog.FindChapter(levelId);
            if (chapter != null)
            {
                Text subline = FindText(scene.Root, "StoryResultSubline");
                string expectedSub = session.State == BattleState.Victory ? chapter.Win : chapter.Loss;
                Require(subline != null && subline.gameObject.activeInHierarchy && subline.text == expectedSub,
                    shotName + " 副行应接章节 " + (session.State == BattleState.Victory ? "Win" : "Loss"));
            }
            RaycastClick(scene, storyButton);
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == expectedPageId,
                shotName + " 落点应为 " + expectedPageId + "，实际 " + scene.Flow.StoryPageId);
            Require(scene.Flow.StoryShowingAfter == expectedAfter, shotName + " 显示侧不符");
            Text title = FindText(scene.Flow.StoryOverlay, "StoryTitle");
            Require(title != null && title.text == expectedTitle,
                shotName + " 标题应为 " + expectedTitle + "，实际 " + (title == null ? "<null>" : title.text));
            if (expectedAfter)
            {
                Text body = FindText(scene.Flow.StoryOverlay, StoryBookView.BodyName);
                Require(body != null && body.gameObject.activeInHierarchy && body.text.Length > 0, shotName + " 回信正文不可见");
            }
            if (inspect != null) inspect(scene);
            Shot(scene, 1920, 1080, Path.Combine(output, shotName + ".png"));
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen, shotName + " 关闭阅读层失败");
        }
    }

    private static void VerifyStoryResultTableCases(GameDatabase db, StoryCatalog preview, StoryCatalog full, string output)
    {
        // 00000 终局先胜：看后续，暂篇。
        CheckStoryResultRow(db, full, "finale", "perfect", null, null, null,
            "看后续", "ending", full.Interim.Title, false, "story-result-interim", output);

        // 00001 再胜虎牢：读回信。
        CheckStoryResultRow(db, full, "hulao", "perfect", new[] { "finale" }, new[] { "finale" }, null,
            "读回信", "hulao", full.FindChapter("hulao").Title, true, "story-result-hulao-clear", output);

        // 11100 赤壁普通胜：终章未开，读回信。
        CheckStoryResultRow(db, full, "chibi", "normal",
            new[] { "huangjin", "hulao", "guandu" }, new[] { "huangjin", "hulao", "guandu" }, null,
            "读回信", "chibi", full.FindChapter("chibi").Title, true, "story-result-chibi-clear", output,
            scene =>
            {
                Text endingState = FindText(scene.Flow.StoryOverlay, "StoryNavState_ending");
                Require(endingState != null && endingState.text == "未解锁", "赤壁胜但未胜终局时终章应保持未解锁");
            });

        // 11101 赤壁普通胜：读终章，本关回信仍回赤壁。
        CheckStoryResultRow(db, full, "chibi", "normal",
            new[] { "huangjin", "hulao", "guandu", "finale" },
            new[] { "huangjin", "hulao", "guandu", "finale" }, null,
            "读终章", "ending", full.Ending.Title, false, "story-result-ending", output,
            scene =>
            {
                RectTransform overlay = scene.Flow.StoryOverlay;
                Button chibiNav = FindButton(overlay, "StoryPrimaryLink");
                Require(chibiNav != null, "终章阅读层缺少赤壁本关回信入口");
                RaycastClick(scene, chibiNav);
                Require(scene.Flow.StoryPageId == "chibi" && scene.Flow.StoryShowingAfter,
                    "从终章返回本关回信应落在赤壁回信");
                Text chibiTitle = FindText(overlay, "StoryTitle");
                Require(chibiTitle != null && chibiTitle.text == full.FindChapter("chibi").Title,
                    "本关回信标题应指向刚补胜的赤壁");
            });

        // 22202 赤壁首胜即完美：读终章，另可读番外与赤壁回信。
        CheckStoryResultRow(db, full, "chibi", "perfect",
            new[] { "huangjin", "hulao", "guandu", "finale" },
            new[] { "huangjin", "hulao", "guandu", "finale" },
            new[] { "huangjin", "hulao", "guandu", "finale" },
            "读终章", "ending", full.Ending.Title, false, "story-result-ending-extra", output,
            scene =>
            {
                RectTransform overlay = scene.Flow.StoryOverlay;
                Button extraNav = FindButton(overlay, "StorySecondaryLink");
                Require(extraNav != null, "终章+番外同开时缺少番外入口");
                RaycastClick(scene, extraNav);
                Require(scene.Flow.StoryPageId == "extra", "同局新开番外应可进入第五只碗");
                Text extraTitle = FindText(overlay, "StoryTitle");
                Require(extraTitle != null && extraTitle.text == full.Extra.Title, "番外标题不符");
                RaycastClick(scene, FindButton(overlay, "StoryPrimaryLink"));
                Require(scene.Flow.StoryPageId == "chibi" && scene.Flow.StoryShowingAfter,
                    "同局新开终章与番外后仍可回赤壁本关回信");
                Text chibiBody = FindText(overlay, StoryBookView.BodyName);
                Require(chibiBody != null && chibiBody.text.Contains(full.FindChapter("chibi").After)
                    && chibiBody.text.Contains(full.FindChapter("chibi").Perfect), "赤壁回信应附完美加笔");
            });

        // 22212 赤壁补完美：读番外，主线早已可读。
        CheckStoryResultRow(db, full, "chibi", "perfect",
            new[] { "huangjin", "hulao", "guandu", "chibi", "finale" },
            new[] { "huangjin", "hulao", "guandu", "chibi", "finale" },
            new[] { "huangjin", "hulao", "guandu", "finale" },
            "读番外", "extra", full.Extra.Title, false, "story-result-extra", output);

        // 02222 单关预览中黄巾完美：读回信，预览不出现终章或番外。
        StoryChapterData previewHuangjin = preview.FindChapter("huangjin");
        CheckStoryResultRow(db, preview, "huangjin", "perfect",
            new[] { "hulao", "guandu", "chibi", "finale" },
            new[] { "hulao", "guandu", "chibi", "finale" },
            new[] { "hulao", "guandu", "chibi", "finale" },
            "读回信", "huangjin", previewHuangjin.Title, true, "story-result-preview-perfect", output,
            scene =>
            {
                RectTransform overlay = scene.Flow.StoryOverlay;
                Text body = FindText(overlay, StoryBookView.BodyName);
                Require(body != null && body.text.Contains(previewHuangjin.After)
                    && body.text.Contains(previewHuangjin.Perfect), "预览黄巾完美应显示回信与加笔");
                Button[] navs = overlay.GetComponentsInChildren<Button>(true)
                    .Where(button => button.name.StartsWith(StoryBookView.NavPrefix, StringComparison.Ordinal)).ToArray();
                Require(navs.Length == 2 && FindButton(overlay, "StoryNav_prologue") != null
                    && FindButton(overlay, "StoryNav_huangjin") != null, "预览阅读层不得出现终章或番外");
                Require(FindButton(overlay, "StoryNav_ending") == null && FindButton(overlay, "StoryNav_extra") == null
                    && FindButton(overlay, "StoryNav_hulao") == null, "预览左栏只允许序章与黄巾");
            });

        // 预览外关卡：无剧情按钮，保持原战报布局。
        ResetSafeArea();
        GameDatabase outsideFixture = StoryBattleFixture(db, "hulao", "perfect");
        StoryProgressBag outsideBag = new StoryProgressBag();
        CountingMetaStorage outsideStorage = new CountingMetaStorage();
        MetaProfileService outsideMeta = StoryResultMeta(outsideFixture, outsideBag.Progress, outsideStorage, null, null);
        using (var scene = new UiRefinementChecks.Scene(outsideFixture, outsideBag.Progress, outsideMeta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, outsideFixture, "hulao", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(FindButton(scene.Root, "StoryResultRead") == null, "预览外关卡不得出现战报阅读按钮");
            Require(FindButton(scene.Root, "竞速详情开关") != null, "预览外关卡应保留原战报");
            Text title = scene.Root.GetComponentsInChildren<Text>(true).FirstOrDefault(t =>
                t.gameObject.activeInHierarchy && t.text == "守关大捷");
            Require(title != null && Mathf.Abs(title.rectTransform.sizeDelta.x - 560f) < .1f,
                "无战报入口时标题应保持右栏原宽 560，实际=" + (title == null ? "<null>" : title.rectTransform.sizeDelta.x.ToString()));
            Require(scene.Flow.StoryLastNewLevelId == null && !scene.Flow.StoryOpen,
                "预览外关卡不得记录或打开剧情");
        }
    }

    private static void VerifyStoryResultSummaryAndToggles(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        GameDatabase fixture = StoryBattleFixture(db, "huangjin", "perfect");
        StoryProgressBag bag = new StoryProgressBag();
        CountingMetaStorage storage = new CountingMetaStorage();
        MetaProfileService meta = StoryResultMeta(fixture, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            bag.ResetCounts();
            storage.ResetCounts();
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", true);
            LevelDefinition level = fixture.FindLevel("huangjin");
            StoryChapterData chapter = preview.FindChapter("huangjin");
            scene.Flow.CompleteBattle(session);

            Button storyButton = FindButton(scene.Root, "StoryResultRead");
            Require(storyButton != null && StoryResultButtonLabel(scene.Root) == "读回信", "首胜即完美结果缺少读回信入口");
            Button claim = FindButton(scene.Root, "结算全领");
            Require(claim != null && claim.gameObject.activeInHierarchy && claim.interactable,
                "多动作首胜结算应出现可领取成就与全领入口");
            claim.onClick.Invoke();
            string claimText = claim.GetComponentInChildren<Text>().text;
            Require(claimText.StartsWith("已领 +", StringComparison.Ordinal) && !claim.interactable,
                "全领后领取态应保留为已领，实际=" + claimText);
            Require(meta.ClaimableAchievementCount == 0, "全领后可领成就数应为 0");
            Text meritText = FindText(scene.Root, "结算本局军功");
            Require(meritText != null && meritText.text.Contains("余额 "), "结算军功缺少余额显示");
            string meritTextBefore = meritText.text;

            Button resultToggle = FindButton(scene.Root, "竞速详情开关");
            Require(resultToggle != null, "结算缺少竞速详情开关");
            resultToggle.onClick.Invoke();
            Button nextPage = FindButton(scene.Root, "竞速摘要下一页");
            Require(nextPage != null && nextPage.interactable, "多行动摘要夹具缺少下一页");
            nextPage.onClick.Invoke();
            Text pageText = scene.Root.GetComponentsInChildren<Text>(true).FirstOrDefault(t =>
                t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && t.text.Contains("摘要 2 /"));
            Require(pageText != null, "翻页后未显示摘要第 2 页");
            string pageBefore = pageText.text;
            Shot(scene, 1920, 1080, Path.Combine(output, "story-result-summary-page2.png"));

            int balanceBefore = meta.MeritBalance;
            int battlesBefore = meta.Profile.TotalBattles;
            int victoriesBefore = meta.Profile.TotalVictories;
            HeroCareerStat heroStat = meta.GetHeroStat("zhao_yun");
            Require(heroStat != null && heroStat.DeployCount > 0, "结算后英雄出阵次数未记录");
            int deployBefore = heroStat.DeployCount;
            int heroVictoryBefore = heroStat.VictoryCount;
            int metaWritesBefore = storage.Writes, metaSavesBefore = storage.Saves;
            int progressWritesBefore = bag.Writes, progressSavesBefore = bag.Saves;
            var progressSnapshot = new Dictionary<string, int>(bag.Values);
            FastestRecord fastestBefore = bag.Progress.GetFastestRecord(level.Id, session.RuleVersion);
            Require(fastestBefore != null, "首胜后应保存普通最快记录");
            RaceRecord raceBefore = bag.Progress.GetRaceRecord(level.Id, session.RuleVersion);
            Require(raceBefore != null, "全敌将击退首胜后应保存竞速记录");
            long fastestMs = fastestBefore.ElapsedMilliseconds;
            int fastestCastle = fastestBefore.CastleHp, fastestLeaks = fastestBefore.LeakedCount;
            long raceMs = raceBefore.ElapsedMilliseconds;
            int raceCastle = raceBefore.CastleHp, raceLeaks = raceBefore.LeakedCount, raceBosses = raceBefore.BossCount;

            for (int cycle = 0; cycle < 10; cycle++)
            {
                Require(FindButton(scene.Root, "StoryResultRead") == storyButton && storyButton.gameObject.activeInHierarchy,
                    "开关信件前战报入口被替换或隐藏");
                RaycastClick(scene, storyButton);
                Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                    "第 " + (cycle + 1) + " 次点开关信件未打开黄巾回信");
                RectTransform overlay = scene.Flow.StoryOverlay;
                Text body = FindText(overlay, StoryBookView.BodyName);
                Require(body != null && body.text.Contains(chapter.After) && body.text.Contains(chapter.Perfect),
                    "第 " + (cycle + 1) + " 次回信正文应同时含 After 与 Perfect");
                if ((cycle & 1) == 0) RaycastClick(scene, FindButton(overlay, StoryBookView.CloseName));
                else scene.Flow.HandleBack();
                Require(!scene.Flow.StoryOpen && !HasStoryOverlay(scene.Root),
                    "第 " + (cycle + 1) + " 次关闭后残留阅读层");
                Require(scene.Flow.PageKind == "Battle" && FindButton(scene.Root, "竞速详情开关") == resultToggle,
                    "第 " + (cycle + 1) + " 次开关信件不得重建结算页");
                Require(scene.Root.GetComponentsInChildren<Transform>(true).Count(t => t.name == "竞速结算遮罩") == 1,
                    "开关信件叠出多份结算层");
                Require(pageText != null && pageText.gameObject.activeInHierarchy && pageText.text == pageBefore,
                    "开关信件不得重置摘要页码");
                Require(claim.GetComponentInChildren<Text>().text == claimText && !claim.interactable,
                    "开关信件不得改变全领领取态");
                Require(FindText(scene.Root, "结算本局军功") == meritText
                    && meritText.text == meritTextBefore, "开关信件不得改变军功余额显示");
            }

            Require(meta.MeritBalance == balanceBefore, "开关信件改变了军功余额");
            Require(meta.Profile.TotalBattles == battlesBefore && meta.Profile.TotalVictories == victoriesBefore,
                "开关信件改变了结算次数");
            HeroCareerStat heroAfter = meta.GetHeroStat("zhao_yun");
            Require(heroAfter.DeployCount == deployBefore && heroAfter.VictoryCount == heroVictoryBefore,
                "开关信件改变了英雄出阵次数");
            Require(storage.Writes == metaWritesBefore && storage.Saves == metaSavesBefore,
                "开关信件写入了 Meta 存档：writes " + (storage.Writes - metaWritesBefore) + " saves " + (storage.Saves - metaSavesBefore));
            Require(bag.Writes == progressWritesBefore && bag.Saves == progressSavesBefore,
                "开关信件写入了普通/竞速进度");
            Require(bag.Values.Count == progressSnapshot.Count, "开关信件改变了普通/竞速记录键数量");
            foreach (KeyValuePair<string, int> pair in progressSnapshot)
            {
                int value;
                Require(bag.Values.TryGetValue(pair.Key, out value) && value == pair.Value,
                    "开关信件改变了记录键：" + pair.Key);
            }
            FastestRecord fastestAfter = bag.Progress.GetFastestRecord(level.Id, session.RuleVersion);
            Require(fastestAfter != null && fastestAfter.ElapsedMilliseconds == fastestMs
                && fastestAfter.CastleHp == fastestCastle && fastestAfter.LeakedCount == fastestLeaks,
                "开关信件改变了普通最快记录");
            RaceRecord raceAfter = bag.Progress.GetRaceRecord(level.Id, session.RuleVersion);
            Require(raceAfter != null && raceAfter.ElapsedMilliseconds == raceMs && raceAfter.CastleHp == raceCastle
                && raceAfter.LeakedCount == raceLeaks && raceAfter.BossCount == raceBosses,
                "开关信件改变了竞速记录");

            // 重复提交同一 session：completedSession 去重，不重结算、不重建、不写入。
            int repeatMetaWrites = storage.Writes, repeatMetaSaves = storage.Saves;
            int repeatProgressWrites = bag.Writes, repeatProgressSaves = bag.Saves;
            scene.Flow.CompleteBattle(session);
            scene.Flow.CompleteBattle(session);
            Require(meta.Profile.TotalBattles == battlesBefore && meta.Profile.TotalVictories == victoriesBefore,
                "重复提交同一 session 不得再次结算");
            Require(storage.Writes == repeatMetaWrites && storage.Saves == repeatMetaSaves
                && bag.Writes == repeatProgressWrites && bag.Saves == repeatProgressSaves,
                "重复提交同一 session 不得写入记录");
            Require(FindButton(scene.Root, "竞速详情开关") == resultToggle
                && FindButton(scene.Root, "StoryResultRead") == storyButton
                && scene.Root.GetComponentsInChildren<Transform>(true).Count(t => t.name == "竞速结算遮罩") == 1,
                "重复提交不得重建战报或叠层");

            // 点击下一关后仍可在帅帐回看本次新增回信。
            Button nextLevel = FindActiveButtonByText(scene.Root, "下一关");
            Require(nextLevel != null && nextLevel.interactable, "结算缺少可用下一关入口");
            nextLevel.onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentLevel != null
                && scene.Flow.CurrentLevel.Id == "hulao", "点击下一关未进入虎牢战斗");
            scene.Flow.ShowMainMenu();
            ResetSafeArea();
            Button hub = FindButton(scene.Root, "StoryHub");
            Require(hub != null && hub.gameObject.activeInHierarchy, "回帅帐缺少归津志入口");
            RaycastClick(scene, hub);
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                "点击下一关后仍可在帅帐回看黄巾回信");
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen, "帅帐回看关闭失败");
        }

        // 回信可直接跳过：不打开阅读层直接进下一关，帅帐仍可回看新增回信。
        ResetSafeArea();
        fixture = StoryBattleFixture(db, "huangjin", "perfect");
        bag = new StoryProgressBag();
        storage = new CountingMetaStorage();
        meta = StoryResultMeta(fixture, bag.Progress, storage, null, null);
        using (var scene = new UiRefinementChecks.Scene(fixture, bag.Progress, meta))
        {
            scene.Flow.InitializeStory(preview);
            BattleSession session = StoryFight(scene, fixture, "huangjin", "perfect", false);
            scene.Flow.CompleteBattle(session);
            Require(FindButton(scene.Root, "StoryResultRead") != null && !scene.Flow.StoryOpen,
                "跳过回信前应存在入口且未打开阅读层");
            Button nextLevel = FindActiveButtonByText(scene.Root, "下一关");
            Require(nextLevel != null && nextLevel.interactable, "跳过回信时下一关入口不可用");
            nextLevel.onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentLevel != null
                && scene.Flow.CurrentLevel.Id == "hulao", "跳过回信点击下一关未进入虎牢");
            scene.Flow.ShowMainMenu();
            ResetSafeArea();
            RaycastClick(scene, FindButton(scene.Root, "StoryHub"));
            Require(scene.Flow.StoryOpen && scene.Flow.StoryPageId == "huangjin" && scene.Flow.StoryShowingAfter,
                "跳过回信后帅帐仍应可回看黄巾回信");
            scene.Flow.HandleBack();
        }
    }

    private static void VerifyStoryResultDrillSuppressed(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        StoryProgressBag bag = new StoryProgressBag();
        CountingMetaStorage storage = new CountingMetaStorage();
        MetaProfileService meta = new MetaProfileService(storage, db, bag.Progress);
        using (var scene = new UiRefinementChecks.Scene(db, bag.Progress, meta))
        {
            bag.ResetCounts();
            storage.ResetCounts();
            scene.Flow.InitializeStory(preview);
            scene.Flow.ShowDrill();
            Button start = FindButton(scene.Root, "开始演武");
            Require(start != null, "演武页缺少开始演武入口");
            start.onClick.Invoke();
            Require(scene.Flow.CurrentSession != null && scene.Flow.CurrentSession.IsDrill
                && scene.Flow.CurrentSession.State == BattleState.Running, "演武夹具未进入真实运行");
            scene.Flow.HandleBack();
            Button finish = FindButton(scene.Root, "收兵结算");
            Require(finish != null, "演武暂停缺少收兵结算");
            finish.onClick.Invoke();
            Require(HasVisibleStoryText(scene.Root, "收兵 · 坚守至第"), "演武收兵结果未出现");
            Require(FindButton(scene.Root, "StoryResultRead") == null && !scene.Flow.StoryOpen
                && !HasStoryOverlay(scene.Root), "无尽演武收兵不得出现剧情按钮或阅读层");
            Require(bag.Writes == 0 && bag.Saves == 0 && storage.Writes == 0 && storage.Saves == 0,
                "无尽演武收兵不得写入普通进度或 Meta");
        }
    }

    private static void EnterStoryHub(UiRefinementChecks.Scene scene, StoryCatalog catalog)
    {
        scene.Flow.InitializeStory(catalog);
        Require(scene.Flow.StoryEnabled, "验收夹具剧情未启用");
        Button enter = FindButton(scene.Root, "启动进入大厅");
        Require(enter != null, "封面缺少启动进入大厅");
        enter.onClick.Invoke();
        Require(scene.Flow.PageKind == "Main", "未进入帅帐");
    }

    private static string HintForProgress(GameDatabase db, StoryCatalog catalog, string[] cleared)
    {
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared(cleared)))
        {
            EnterStoryHub(scene, catalog);
            RectTransform bubble = FindRect(scene.Root, "看板台词气泡");
            Require(bubble != null && bubble.gameObject.activeSelf, "该存档进入帅帐缺少静默提示");
            return FindText(scene.Root, "看板台词文本").text;
        }
    }

    private static void CheckHubDestination(GameDatabase db, StoryCatalog catalog, string[] cleared,
        string lastNew, string expectedPageId, string expectedTitle, bool expectAfter)
    {
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared(cleared)))
        {
            EnterStoryHub(scene, catalog);
            if (!string.IsNullOrEmpty(lastNew)) scene.Flow.RecordStoryNewLevel(lastNew);
            Button hub = FindButton(scene.Root, "StoryHub");
            Require(hub != null && hub.gameObject.activeInHierarchy, "帅帐缺少 StoryHub");
            RaycastClick(scene, hub);
            Require(scene.Flow.StoryOpen, "点击 StoryHub 未打开归津志");
            Require(scene.Flow.StoryPageId == expectedPageId,
                "帅帐入书落点预期 " + expectedPageId + "，实际 " + scene.Flow.StoryPageId);
            Text title = FindText(scene.Flow.StoryOverlay, "StoryTitle");
            Require(title != null && title.text == expectedTitle,
                "帅帐入书标题预期 " + expectedTitle + "，实际 " + (title == null ? "<null>" : title.text));
            Require(scene.Flow.StoryShowingAfter == expectAfter,
                "帅帐入书回信侧预期 " + expectAfter + "，实际 " + scene.Flow.StoryShowingAfter);
            scene.Flow.HandleBack();
            Require(!scene.Flow.StoryOpen && scene.Flow.PageKind == "Main", "关闭帅帐入书后应回到帅帐");
        }
    }

    private static void ResetSafeArea()
    {
        var dummy = new GameObject("安全区复位", typeof(RectTransform));
        try { SafeAreaLayout.Apply((RectTransform)dummy.transform, 1920, 1080, new Rect(0, 0, 1920, 1080)); }
        finally { UnityEngine.Object.DestroyImmediate(dummy); }
    }

    private static GameProgress ProgressWithCleared(params string[] clearedIds)
    {
        var values = new Dictionary<string, int>();
        if (clearedIds != null)
            foreach (string levelId in clearedIds)
                if (!string.IsNullOrEmpty(levelId)) values["yanyi.clear." + levelId] = 1;
        return new GameProgress(
            (key, fallback) => { int value; return values.TryGetValue(key, out value) ? value : fallback; },
            (key, value) => values[key] = value,
            () => { });
    }

    private static void RequireButtonAt(RectTransform root, string name, float x, float y, float width, float height)
    {
        Button button = FindButton(root, name);
        Require(button != null, "缺少既有按钮：" + name);
        RectTransform rect = (RectTransform)button.transform;
        Require(Mathf.Abs(rect.anchoredPosition.x - x) < .5f && Mathf.Abs(rect.anchoredPosition.y + y) < .5f
            && Mathf.Abs(rect.sizeDelta.x - width) < .5f && Mathf.Abs(rect.sizeDelta.y - height) < .5f,
            name + " 位置或尺寸被移动：pos=" + rect.anchoredPosition + " size=" + rect.sizeDelta);
    }

    private static Rect ScreenRect(UiRefinementChecks.Scene scene, RectTransform rect, int width, int height)
    {
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture prevTarget = scene.Camera.targetTexture;
        float prevAspect = scene.Camera.aspect;
        float prevSize = scene.Camera.orthographicSize;
        try
        {
            scene.Camera.targetTexture = rt;
            scene.Camera.aspect = (float)width / height;
            scene.Camera.orthographicSize = (SafeAreaLayout.ScreenBottom - SafeAreaLayout.ScreenTop) / 2f;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 p = scene.Camera.WorldToScreenPoint(corners[i]);
                minX = Mathf.Min(minX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxX = Mathf.Max(maxX, p.x);
                maxY = Mathf.Max(maxY, p.y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }
        finally
        {
            scene.Camera.targetTexture = prevTarget;
            scene.Camera.aspect = prevAspect;
            scene.Camera.orthographicSize = prevSize;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    private static RectTransform FindRect(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(rect => rect.name == name);
    }

    private static void VerifyStoryPrepLayout(GameDatabase db, StoryCatalog preview, string output)
    {
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            FindButton(scene.Root, "大厅出征").onClick.Invoke();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10 && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "大厅出征未进入十将有效备战");
            RectTransform prep = ActiveStoryPrep(scene);
            Require(prep != null, "未胜黄巾首次有效备战应显示 StoryPrep");
            StoryChapterData chapter = preview.FindChapter("huangjin");
            Text label = FindText(scene.Root, "StoryPrepText");
            Require(label != null && label.text == chapter.Speaker + "　" + chapter.Prep,
                "StoryPrep 应为 Speaker 加一格及 Prep，实际=" + (label == null ? "<null>" : label.text));
            Require(label.fontSize == 26, "StoryPrep 字号应为 26，实际=" + label.fontSize);
            RectTransform rect = prep;
            Require(Mathf.Abs(rect.anchoredPosition.x - 415f) < .1f && Mathf.Abs(rect.anchoredPosition.y + 850f) < .1f
                && Mathf.Abs(rect.sizeDelta.x - 1090f) < .1f && Mathf.Abs(rect.sizeDelta.y - 44f) < .1f,
                "StoryPrep 应位于实测可用区 (415,850,1090,44)，实际 pos=" + rect.anchoredPosition + " size=" + rect.sizeDelta);
            foreach (Graphic graphic in prep.GetComponentsInChildren<Graphic>(true))
                Require(!graphic.raycastTarget, "StoryPrep 子 Graphic 不得拦截点击：" + graphic.gameObject.name);

            Canvas.ForceUpdateCanvases();
            scene.Camera.Render();
            Vector2 center = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            scene.Raycaster.Raycast(new PointerEventData(null) { position = center }, hits);
            Require(hits.All(hit => hit.gameObject.transform != prep && !hit.gameObject.transform.IsChildOf(prep)),
                "StoryPrep 即使显示也不得拦截射线");
            Require(hits.Count > 0, "StoryPrep 位置下方应仍可命中战场输入层");

            Rect prepRect = RootSpaceRect(scene.Root, prep);
            Text notice = FindText(scene.Root, "军令通知");
            Require(notice != null && notice.gameObject.activeInHierarchy, "教学/军令通知应保持可见");
            Require(notice.text != label.text, "故事文本不得写入或替换军令通知");
            Rect noticeRect = RootSpaceRect(scene.Root, notice.rectTransform);
            Require(prepRect.yMax <= noticeRect.yMin, "StoryPrep 与军令通知/教学重叠：story=" + prepRect + " notice=" + noticeRect);
            Require(noticeRect.yMin - prepRect.yMax >= 4f, "StoryPrep 与军令通知间隔不足");

            Button[] cards = scene.Root.GetComponentsInChildren<Button>(false)
                .Where(button => button.name.StartsWith("快捷将牌_", StringComparison.Ordinal)).ToArray();
            Require(cards.Length > 0, "缺少真实快捷将牌卡栏");
            for (int i = 0; i < cards.Length; i++)
            {
                Rect cardRect = RootSpaceRect(scene.Root, (RectTransform)cards[i].transform);
                Require(prepRect.yMax <= cardRect.yMin, "StoryPrep 与快捷将牌卡栏重叠：" + cards[i].name);
            }
            Button page = FindButton(scene.Root, "将牌翻页");
            Require(page != null && page.gameObject.activeInHierarchy, "缺少将牌翻页卡栏");
            Require(prepRect.yMax <= RootSpaceRect(scene.Root, (RectTransform)page.transform).yMin,
                "StoryPrep 与将牌翻页卡栏重叠");

            LevelDefinition level = db.FindLevel("huangjin");
            float slotBottom = 0f;
            foreach (SlotDefinition slot in level.Slots)
            {
                float bottom = BattleLayout.ReliefGroundOffset
                    + (slot.Position.Y + 6f + 49f) * BattleLayout.ReliefGroundScale;
                if (bottom > slotBottom) slotBottom = bottom;
            }
            Require(prepRect.yMin >= slotBottom + 8f,
                "StoryPrep 与真实阵台投影边界过近：storyTop=" + prepRect.yMin + " slotBottom=" + slotBottom);
            // 记录取舍：建议 y=895 会压住现有军令通知/教学文本，故上移到 y=850 后才在卡栏、阵台与教学边界间放得下。
            Require(895f + 44f > noticeRect.yMin && 895f < noticeRect.yMax,
                "设计记录失效：建议 (415,895) 本应与军令通知重叠，请重新测量布局");
            Shot(scene, 1920, 1080, Path.Combine(output, "story-prep.png"));
        }
    }

    private static void VerifyStoryPrepLifecycle(GameDatabase db, StoryCatalog preview, StoryCatalog full, string output)
    {
        LevelDefinition huangjin = db.FindLevel("huangjin");
        var huangjinRoster = new List<string>(huangjin.RecommendedRoster);

        // 前台有效备战、一次启动每关第一次、后台与失焦冻结、5 秒隐藏且不补播。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            Require(!scene.Flow.TryShowStoryPrepForCurrentBattle(), "无进行中战斗不得显示委托");
            scene.Flow.SetApplicationPaused(true);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10 && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "后台入阵夹具失败");
            Require(ActiveStoryPrep(scene) == null, "后台非前台备战不应显示委托也不消费机会");
            scene.Flow.SetApplicationPaused(false);
            Require(scene.Flow.TryShowStoryPrepForCurrentBattle(), "回到前台后的首次有效备战应允许显示委托");
            RectTransform prep = ActiveStoryPrep(scene);
            Require(prep != null, "前台有效备战未显示 StoryPrep");
            Require(!scene.Flow.TryShowStoryPrepForCurrentBattle(), "同关本次启动第二次不得再次显示委托");
            Require(ActiveStoryPrep(scene) == prep, "重复尝试不得替换现有 StoryPrep");

            scene.Flow.Tick(2f);
            Require(ActiveStoryPrep(scene) != null, "前台累计 2 秒内应保持可见");
            scene.Flow.SetApplicationPaused(true);
            scene.Flow.Tick(10f);
            CurrentBattle(scene.Flow).Tick(10f);
            Require(ActiveStoryPrep(scene) != null, "切后台不得累计 5 秒或隐藏委托");
            scene.Flow.SetApplicationPaused(false);
            scene.Flow.SetApplicationFocused(false);
            scene.Flow.Tick(10f);
            CurrentBattle(scene.Flow).Tick(10f);
            Require(ActiveStoryPrep(scene) != null, "失焦不得累计 5 秒或隐藏委托");
            scene.Flow.SetApplicationFocused(true);
            scene.Flow.Tick(2.9f);
            Require(ActiveStoryPrep(scene) != null, "前台累计 4.9 秒不应提前隐藏");
            scene.Flow.Tick(0.2f);
            Require(ActiveStoryPrep(scene) == null, "前台累计超过 5 秒应隐藏 StoryPrep");
            Require(FindText(scene.Root, "军令通知") != null && FindText(scene.Root, "军令通知").gameObject.activeInHierarchy,
                "委托隐藏后教学/军令通知应保留");
            Require(!scene.Flow.TryShowStoryPrepForCurrentBattle(), "5 秒隐藏后操作/时间打断不得补播委托");

            scene.Flow.ShowMainMenu();
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "重入同关备战夹具失败");
            Require(ActiveStoryPrep(scene) == null, "同关本次启动已消费，重入不得补播委托");
        }

        // 已胜关、未开启剧情、预览外关卡均不显示。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db, ProgressWithCleared("huangjin")))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) == null && !scene.Flow.TryShowStoryPrepForCurrentBattle(),
                "已胜黄巾不得显示备战委托");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) == null && !scene.Flow.TryShowStoryPrepForCurrentBattle(),
                "未开启剧情时不得显示备战委托");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            LevelDefinition hulao = db.FindLevel("hulao");
            scene.Flow.BeginRosterBattle(hulao, new List<string>(hulao.RecommendedRoster));
            Require(scene.Flow.CurrentSession != null && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "预览外关卡备战夹具失败");
            Require(ActiveStoryPrep(scene) == null && !scene.Flow.TryShowStoryPrepForCurrentBattle(),
                "预览模式不得在黄巾以外关卡显示委托");
        }

        // 首秒开战：StartBattle 在 Session.Start 前移除委托。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "首秒开战夹具未显示委托");
            scene.Flow.Tick(0.25f);
            FindButton(scene.Root, "战场主操作").onClick.Invoke();
            Require(scene.Flow.CurrentSession.State == BattleState.Running, "首秒开战失败");
            Require(ActiveStoryPrep(scene) == null, "StartBattle 调用 Session.Start 前应移除 StoryPrep");
        }

        // 点阵台、点将、拖动开始立即隐藏。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "点阵台夹具未显示委托");
            CurrentBattle(scene.Flow).ClickGrid(huangjin.Slots[0].Position);
            Require(ActiveStoryPrep(scene) == null, "点阵台应立即隐藏 StoryPrep");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "点将夹具未显示委托");
            Button badge = scene.Root.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(button => button.name.StartsWith("快捷将牌_", StringComparison.Ordinal));
            Require(badge != null, "缺少快捷将牌可点击目标");
            badge.onClick.Invoke();
            Require(ActiveStoryPrep(scene) == null, "点将应立即隐藏 StoryPrep");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "拖动夹具未显示委托");
            Require(CurrentBattle(scene.Flow).BeginHeroDrag("guan_yu"), "卡牌拖动夹具启动失败");
            scene.Flow.Tick(0f);
            Require(ActiveStoryPrep(scene) == null, "拖动开始应立即隐藏 StoryPrep");
        }

        // 换将、开弹窗、关键通知与离开。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "换将夹具未显示委托");
            Button swap = FindActiveButtonByText(scene.Root, "换将");
            Require(swap != null && swap.interactable, "满阵备战应提供换将入口");
            swap.onClick.Invoke();
            Require(scene.Flow.PageKind == "Roster", "换将应离开战斗进入选将页");
            Require(ActiveStoryPrep(scene) == null, "换将离开应移除 StoryPrep");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "开弹窗夹具未显示委托");
            Button rules = FindButton(scene.Root, "战斗规则");
            Require(rules != null && rules.gameObject.activeInHierarchy, "缺少战斗规则按钮");
            rules.onClick.Invoke();
            Require(ActiveStoryPrep(scene) == null, "开规则/倍率弹窗应立即隐藏 StoryPrep");
            Require(FindButton(scene.Root, "倍率说明确认") != null, "倍率说明弹窗未打开");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "准备离开弹窗夹具未显示委托");
            scene.Flow.HandleBack();
            Require(ActiveStoryPrep(scene) == null, "打开离开布阵弹窗应立即隐藏 StoryPrep");
            Require(FindActiveButtonByText(scene.Root, "继续布阵") != null, "离开布阵弹窗未打开");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "关键通知夹具未显示委托");
            BattleView battle = CurrentBattle(scene.Flow);
            SetNoticeForTest(battle, "关键通知：敌将蓄势", true);
            Require(ActiveStoryPrep(scene) == null, "关键通知应立即隐藏 StoryPrep");
            Require(FindText(scene.Root, "军令通知").text == "关键通知：敌将蓄势", "关键通知未进入原通知层");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "普通通知夹具未显示委托");
            BattleView battle = CurrentBattle(scene.Flow);
            SetNoticeForTest(battle, "普通校准提示", false);
            Require(ActiveStoryPrep(scene) != null, "普通通知不应写入/挤掉独立 StoryPrep");
            Require(FindText(scene.Root, "军令通知").text == "普通校准提示", "普通通知应保持独立");
        }
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "离开夹具未显示委托");
            scene.Flow.ShowLevels();
            Require(scene.Flow.PageKind == "Levels" && ActiveStoryPrep(scene) == null, "离开战斗页应移除 StoryPrep");
        }

        // 重试：RetryBattle 走同一方法但显式抑制；RetrySameFormation 走 BeginBattle 也不显示。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            scene.Flow.BeginBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) == null, "BattleView 构造期不得弹出 StoryPrep");
            scene.Flow.RetryBattle();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession != null
                && scene.Flow.CurrentSession.Heroes.Count == 10 && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "RetryBattle 未走自动布阵同一路径");
            Require(ActiveStoryPrep(scene) == null, "RetryBattle 必须显式抑制备战委托");
            scene.Flow.BeginBattle(huangjin, huangjinRoster);
            scene.Flow.RetrySameFormation();
            Require(scene.Flow.PageKind == "Battle" && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "RetrySameFormation 夹具状态异常");
            Require(ActiveStoryPrep(scene) == null, "RetrySameFormation 不得显示备战委托");
        }

        // 每关独立消费：黄巾用掉机会后，同一启动内另一未胜关首次仍可出现。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(full);
            scene.Flow.BeginRosterBattle(huangjin, huangjinRoster);
            Require(ActiveStoryPrep(scene) != null, "全卷黄巾首次委托未出现");
            scene.Flow.Tick(5.1f);
            Require(ActiveStoryPrep(scene) == null, "全卷黄巾委托未按时隐藏");
            LevelDefinition hulao = db.FindLevel("hulao");
            scene.Flow.BeginRosterBattle(hulao, new List<string>(hulao.RecommendedRoster));
            Require(scene.Flow.CurrentSession != null && scene.Flow.CurrentSession.State == BattleState.Preparation,
                "全卷虎牢备战夹具失败");
            Require(ActiveStoryPrep(scene) != null, "另一未胜关首次有效备战应可再次显示委托");
            Require(FindText(scene.Root, "StoryPrepText").text == full.FindChapter("hulao").Speaker + "　"
                + full.FindChapter("hulao").Prep, "虎牢委托文本不符");
        }

        // 演武新开与续守均不显示委托。
        ResetSafeArea();
        using (var scene = new UiRefinementChecks.Scene(db))
        {
            scene.Flow.InitializeStory(preview);
            FindButton(scene.Root, "启动进入大厅").onClick.Invoke();
            (FindButton(scene.Root, "黄巾旧档") ?? FindButton(scene.Root, "无尽演武")).onClick.Invoke();
            Require(scene.Flow.PageKind == "Drill", "未进入演武入口");
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            Require(scene.Flow.CurrentSession != null && scene.Flow.CurrentSession.IsDrill
                && scene.Flow.CurrentSession.State == BattleState.Running, "演武新开失败");
            Require(ActiveStoryPrep(scene) == null, "演武新开不得显示战役备战委托");
            scene.Flow.PauseForSystem();
            Button saveQuit = FindButton(scene.Root, "保存退出");
            Require(saveQuit != null, "演武暂停缺少保存退出");
            saveQuit.onClick.Invoke();
            Require(scene.Flow.PageKind == "Main", "演武保存退出应返回帅帐");
            (FindButton(scene.Root, "黄巾旧档") ?? FindButton(scene.Root, "无尽演武")).onClick.Invoke();
            FindButton(scene.Root, "开始演武").onClick.Invoke();
            Require(scene.Flow.CurrentSession != null && scene.Flow.CurrentSession.IsDrill
                && scene.Flow.CurrentSession.State == BattleState.Running, "演武续守失败");
            Require(ActiveStoryPrep(scene) == null, "演武续守不得显示战役备战委托");
        }
    }

    private static RectTransform ActiveStoryPrep(UiRefinementChecks.Scene scene)
    {
        RectTransform prep = FindRect(scene.Root, "StoryPrep");
        return prep != null && prep.gameObject.activeInHierarchy ? prep : null;
    }

    private static BattleView CurrentBattle(GameFlow flow)
    {
        FieldInfo field = typeof(GameFlow).GetField("battle", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(field != null, "未找到 GameFlow 战斗视图字段");
        BattleView battle = field.GetValue(flow) as BattleView;
        Require(battle != null, "当前流程没有 BattleView");
        return battle;
    }

    private static void SetNoticeForTest(BattleView battle, string message, bool priority)
    {
        MethodInfo method = typeof(BattleView).GetMethod("SetNotice", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(method != null, "未找到 BattleView.SetNotice");
        method.Invoke(battle, new object[] { message, priority });
    }

    private static Button FindActiveButtonByText(RectTransform root, string text)
    {
        return root.GetComponentsInChildren<Button>(false).FirstOrDefault(button =>
        {
            Text label = button.GetComponentInChildren<Text>(true);
            return button.gameObject.activeInHierarchy && label != null && label.text == text;
        });
    }

    private static Rect RootSpaceRect(RectTransform root, RectTransform rect)
    {
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, rect);
        return new Rect(bounds.min.x, -bounds.max.y, bounds.max.x - bounds.min.x, bounds.max.y - bounds.min.y);
    }

    private static Button FindButton(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Button>(true).FirstOrDefault(button => button.name == name);
    }

    private static Text FindText(RectTransform root, string name)
    {
        return root.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.name == name);
    }

    private static bool HasStoryOverlay(RectTransform root)
    {
        return root.GetComponentsInChildren<Transform>(true).Any(t => t.name == StoryBookView.OverlayName);
    }

    private static void RaycastClick(UiRefinementChecks.Scene scene, Button button)
    {
        Require(button != null && button.gameObject.activeInHierarchy && button.interactable,
            "射线点击目标不可用");
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        RectTransform rect = (RectTransform)button.transform;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center));
        var pointer = new PointerEventData(null) { position = point, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        scene.Raycaster.Raycast(pointer, hits);
        Require(hits.Count > 0 && hits[0].gameObject == button.gameObject,
            button.name + " 的真实射线未命中目标，命中：" + (hits.Count == 0 ? "无" : hits[0].gameObject.name));
        ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void RequireRaycastBlocked(UiRefinementChecks.Scene scene, RectTransform overlay, Button background)
    {
        Require(background != null && background.gameObject.activeInHierarchy, "底层待测按钮不可用");
        Canvas.ForceUpdateCanvases();
        scene.Camera.Render();
        RectTransform rect = (RectTransform)background.transform;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(scene.Camera, rect.TransformPoint(rect.rect.center));
        var hits = new List<RaycastResult>();
        scene.Raycaster.Raycast(new PointerEventData(null) { position = point }, hits);
        Require(hits.Count > 0, "全屏遮罩没有命中任何图形，底层按钮可被穿透");
        Transform top = hits[0].gameObject.transform;
        Require(top == overlay || top.IsChildOf(overlay),
            "阅读层打开后射线仍穿透到背景：" + hits[0].gameObject.name + "（背景按钮 " + background.name + "）");
        Require(top != background.transform && !top.IsChildOf(background.transform),
            "背景按钮没有被遮罩挡住：" + background.name);
    }

    private static GameDatabase LoadDatabase()
    {
        TextAsset source = Resources.Load<TextAsset>("Game/database-meta");
        if (source == null) throw new InvalidOperationException("缺少 Game/database-meta.json");
        GameDatabase db = JsonUtility.FromJson<GameDatabase>(source.text);
        List<string> errors = CatalogValidator.Validate(db);
        if (errors.Count != 0)
            throw new InvalidOperationException("Meta 配置校验失败：" + string.Join("; ", errors.ToArray()));
        return db;
    }

    private static string CreateBatchDirectory()
    {
        string root = Path.GetFullPath(RuntimeBatchRoot);
        Directory.CreateDirectory(root);
        string day = DateTime.Now.ToString("yyyyMMdd");
        for (int sequence = 1; sequence < 100; sequence++)
        {
            string batch = Path.Combine(root, day + "-" + sequence.ToString("00"));
            if (Directory.Exists(batch)) continue;
            Directory.CreateDirectory(batch);
            Directory.CreateDirectory(Path.Combine(batch, "preview"));
            Directory.CreateDirectory(Path.Combine(batch, "full"));
            Directory.CreateDirectory(Path.Combine(batch, "off"));
            return batch;
        }
        throw new InvalidOperationException("当日 StoryV1 验收批次序号已用尽");
    }

    private static void CopyUnityLog(string batch)
    {
        string[] candidates =
        {
            Application.consoleLogPath,
            Path.GetFullPath("Logs/build-storyv1.log"),
            Path.GetFullPath("../UnityGame/Logs/build-storyv1.log")
        };
        string source = candidates.FirstOrDefault(path => !string.IsNullOrEmpty(path) && File.Exists(path));
        if (string.IsNullOrEmpty(source))
            throw new InvalidOperationException("未找到本轮 Unity 日志副本来源");
        string destination = Path.Combine(batch, "build-storyv1.log");
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var output = File.Create(destination))
            input.CopyTo(output);
    }

    private static string ReplaceOnce(string source, string oldValue, string newValue)
    {
        int first = source.IndexOf(oldValue, StringComparison.Ordinal);
        Require(first >= 0, "验收夹具未找到替换目标：" + oldValue);
        Require(source.IndexOf(oldValue, first + oldValue.Length, StringComparison.Ordinal) < 0,
            "验收夹具替换目标不唯一：" + oldValue);
        return source.Substring(0, first) + newValue + source.Substring(first + oldValue.Length);
    }

    private static bool SameSequence(IList<string> actual, params string[] expected)
    {
        if (actual == null || actual.Count != expected.Length) return false;
        for (int i = 0; i < expected.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }

    private static void Shot(UiRefinementChecks.Scene scene, int width, int height, string file)
    {
        UiMobileChecks.Capture(scene, width, height, file);
        FileInfo info = new FileInfo(file);
        Require(info.Exists && info.Length > 8192, "截图缺失或过小（疑似无图形设备）：" + file);
        byte[] signature = new byte[8];
        using (FileStream stream = File.OpenRead(file))
        {
            Require(stream.Read(signature, 0, signature.Length) == signature.Length, "截图不可读：" + file);
        }
        byte[] png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        for (int i = 0; i < png.Length; i++)
            Require(signature[i] == png[i], "截图不是有效 PNG：" + file);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class CountingMetaStorage : IMetaStorage
    {
        private readonly InMemoryMetaStorage inner = new InMemoryMetaStorage();
        public int Writes;
        public int Saves;

        public string ReadString(string key) { return inner.ReadString(key); }
        public void WriteString(string key, string value) { Writes++; inner.WriteString(key, value); }
        public void Save() { Saves++; inner.Save(); }
        public void CorruptRaw(string key, string raw) { inner.CorruptRaw(key, raw); }
        public void ResetCounts() { Writes = 0; Saves = 0; }
    }
}
