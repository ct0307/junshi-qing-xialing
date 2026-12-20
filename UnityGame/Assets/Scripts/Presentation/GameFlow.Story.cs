using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 战报上的只读剧情入口：按钮文字、副行与打开回调都在结算时冻结，不持有可变会话或存档引用。
    public sealed class StoryResultData
    {
        public string ButtonText { get; private set; }
        public string Subline { get; private set; }
        public Action Open { get; private set; }

        internal StoryResultData(string buttonText, string subline, Action open)
        {
            ButtonText = buttonText ?? "";
            Subline = subline ?? "";
            Open = open;
        }
    }

    // 归津志在 GameFlow 内的状态：内容目录、已显示提示、已展示关卡、最近新增关卡、阅读层引用。
    public sealed partial class GameFlow
    {
        private StoryCatalog storyCatalog;
        private readonly HashSet<string> storyShownHints = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> storySeenLevelIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> storyPrepUsedLevelIds = new HashSet<string>(StringComparer.Ordinal);
        private string storyLastNewLevelId;
        private RectTransform storyOverlay;
        private StoryBookView storyBook;
        private StoryCollectionCatalog storyCollections;

        public StoryCatalog StoryContent { get { return storyCatalog; } }
        public bool StoryEnabled { get { return IsStoryModeActive; } }
        public string StoryLastNewLevelId { get { return storyLastNewLevelId; } }
        public RectTransform StoryOverlay { get { return storyOverlay; } }
        public bool StoryOpen { get { return storyOverlay != null; } }
        public string StoryPageId { get { return storyBook == null ? null : storyBook.CurrentPageId; } }
        public bool StoryShowingAfter { get { return storyBook != null && storyBook.ShowingAfter; } }
        internal bool StoryPrepForeground { get { return AcceptsApplicationInput; } }

        // 未调用时保持关闭；Meta 未启用、目录关闭或版本不支持都不开启。
        public void InitializeStory(StoryCatalog catalog)
        {
            if (catalog == null || !catalog.Enabled || Meta == null || !Meta.MetaEnabled)
            {
                CloseStory();
                storyPrepUsedLevelIds.Clear();
                storyCatalog = null;
                return;
            }
            if (ReferenceEquals(storyCatalog, catalog)) return;
            CloseStory();
            storyCatalog = catalog;
            storyShownHints.Clear();
            storySeenLevelIds.Clear();
            storyPrepUsedLevelIds.Clear();
            storyLastNewLevelId = null;
        }

        // 统一允许判断：模式、Meta、演武、预览范围与关卡 ID 只在这里决定。
        private bool IsStoryModeActive
        {
            get
            {
                if (storyCatalog == null || !storyCatalog.Enabled) return false;
                if (Meta == null || !Meta.MetaEnabled) return false;
                if (InDrill) return false;
                if (battle != null && battle.Session != null && battle.Session.IsDrill) return false;
                return true;
            }
        }

        private bool IsStoryAllowedFor(string levelId)
        {
            if (!IsStoryModeActive) return false;
            if (!StoryProgress.IsCampaignLevel(levelId)) return false;
            if (database == null || database.FindLevel(levelId) == null) return false;
            if (storyCatalog.PreviewOnly && !StoryProgress.IsPreviewLevel(levelId)) return false;
            return true;
        }

        // 只复制五个通关位与可读的完美集合；普通只读路径不写回存档，失败时拒绝推断。
        public bool TryCaptureStory(string levelId, out StorySnapshot snapshot)
        {
            snapshot = null;
            if (!IsStoryAllowedFor(levelId)) return false;
            try
            {
                var cleared = new List<string>(StoryProgress.LevelIds.Count);
                foreach (string id in StoryProgress.LevelIds)
                    if (Progress != null && Progress.IsCleared(id)) cleared.Add(id);

                var perfect = new List<string>();
                if (Meta != null && !Meta.ReadOnlyFutureVersion && Meta.Profile != null && Meta.Profile.PerfectLevelIds != null)
                {
                    List<string> saved = Meta.Profile.PerfectLevelIds;
                    for (int i = 0; i < saved.Count; i++)
                        if (!string.IsNullOrEmpty(saved[i])) perfect.Add(saved[i]);
                }
                snapshot = StoryProgress.Build(cleared, perfect);
                return true;
            }
            catch (Exception)
            {
                snapshot = null;
                return false;
            }
        }

        // 打开前排除音量层与无关弹窗；只允许 Main、Intel 或普通战役 Result。
        public bool HasStoryCollection
        {
            get
            {
                if (!IsStoryModeActive || storyCatalog.PreviewOnly || PageKind != "MetaRoster") return false;
                if (storyCollections == null) storyCollections = StoryCollectionCatalog.Load(database);
                return storyCollections.Entries.Count > 0;
            }
        }

        public bool TryOpenStoryCollection(string heroId)
        {
            if (!HasStoryCollection || storyOverlay != null || audioSettings != null || modal != null || !AcceptsApplicationInput)
                return false;
            var rows = new List<StoryCollectionRow>();
            StorySnapshot snapshot;
            TryCaptureStory("huangjin", out snapshot);
            foreach (StoryAnecdote entry in storyCollections.Entries)
            {
                HeroDefinition hero = database.FindHero(entry.HeroId);
                if (hero == null) continue;
                HeroCareerStat stat = Meta == null ? null : Meta.GetHeroStat(entry.HeroId);
                rows.Add(new StoryCollectionRow(entry.HeroId, hero.Name, entry.Title, entry.Source, entry.Body,
                    stat != null && stat.DeployCount > 0, storyCollections.ReadNight(entry.HeroId, snapshot)));
            }
            if (rows.Count == 0) return false;
            storyOverlay = StoryCollectionView.Create(ui, root, rows.AsReadOnly(), heroId, CloseStory);
            return true;
        }

        private bool IsStorySourceAllowed()
        {
            if (audioSettings != null) return false;
            if (PageKind == "Main" || PageKind == "Intel") return modal == null && modalKind == null;
            if (PageKind == "Battle" && modalKind == "Result" && modal != null && battle != null && battle.Session != null)
                return !InDrill && !battle.Session.IsDrill;
            return false;
        }

        // 由 flow 的 root 创建顶层阅读层，不调用 NewPage、不改 modalKind、不暂停或恢复会话。
        public bool TryOpenStory(string pageId, bool showAfter)
        {
            return TryOpenStoryCore(pageId, showAfter, null);
        }

        private bool TryOpenStoryCore(string pageId, bool showAfter, string temporaryLevelId, StorySnapshot snapshot = null,
            string resultLevelId = null)
        {
            if (!IsStoryModeActive) return false;
            if (storyOverlay != null) return false;
            if (!IsStorySourceAllowed()) return false;
            if (snapshot == null && (!TryCaptureStory(StoryProgress.LevelIds[0], out snapshot) || snapshot == null))
                snapshot = StoryProgress.Build(null, null);
            List<StoryBookPage> pages = BuildStoryBookPages(storyCatalog, snapshot, temporaryLevelId, resultLevelId);
            bool found = false;
            for (int i = 0; i < pages.Count; i++)
                if (string.Equals(pages[i].Id, pageId, StringComparison.Ordinal)) { found = true; break; }
            if (!found) return false;
            storyBook = StoryBookView.Create(ui, root, pages.AsReadOnly(), pageId, showAfter, CloseStory, OnStoryPageChanged);
            storyOverlay = storyBook.Overlay;
            if (StoryProgress.IsCampaignLevel(pageId)) MarkStoryLevelSeen(pageId);
            return true;
        }

        public bool TryOpenStory(StoryDestination destination)
        {
            return TryOpenStory(destination, null);
        }

        private bool TryOpenStory(StoryDestination destination, StorySnapshot snapshot)
        {
            if (destination == null) return false;
            switch (destination.Page)
            {
                case StoryPage.Prologue:
                    return TryOpenStoryCore("prologue", false, null, snapshot);
                case StoryPage.Before:
                    return TryOpenStoryCore(destination.LevelId, false, null, snapshot);
                case StoryPage.After:
                    // 临时单次正文只在本次战报可读：底层写入失败时也不泄露永久解锁，不写回任何记录。
                    if (destination.IsTemporary)
                        return TryOpenStoryCore(destination.LevelId, true, destination.LevelId, snapshot ?? StoryProgress.Build(null, null));
                    return TryOpenStoryCore(destination.LevelId, true, null, snapshot);
                case StoryPage.Interim:
                case StoryPage.Ending:
                    return TryOpenStoryCore("ending", false, null, snapshot,
                        modalKind == "Result" ? destination.LevelId : null);
                case StoryPage.Extra:
                    return TryOpenStoryCore("extra", false, null, snapshot,
                        modalKind == "Result" ? destination.LevelId : null);
                default:
                    return false;
            }
        }

        // 只在首次前台有效备战显示一次 StoryPrep；该关本次启动消费后，操作打断或重入不补播。
        public bool TryShowStoryPrepForCurrentBattle()
        {
            if (!IsStoryModeActive || storyCatalog == null || battle == null || currentLevel == null) return false;
            if (!AcceptsApplicationInput) return false;
            if (InDrill || battle.Session == null || battle.Session.IsDrill || battle.Session.State != BattleState.Preparation) return false;
            string levelId = currentLevel.Id;
            if (!IsStoryAllowedFor(levelId)) return false;
            if (Progress == null || Progress.IsCleared(levelId)) return false;
            if (storyPrepUsedLevelIds.Contains(levelId)) return false;
            StoryChapterData chapter = storyCatalog.FindChapter(levelId);
            if (chapter == null) return false;
            storyPrepUsedLevelIds.Add(levelId);
            string text = string.IsNullOrEmpty(chapter.Speaker) ? chapter.Prep : chapter.Speaker + "　" + chapter.Prep;
            battle.ShowStoryPrep(text);
            return true;
        }

        // 帅帐入书：新档序章、预览已过黄巾看回信、全卷终局已胜优先终章或暂篇、本次新信优先于固定顺序。
        public bool OpenStoryFromHub()
        {
            if (!IsStoryModeActive || storyCatalog == null) return false;
            if (storyOverlay != null) return false;
            StorySnapshot snapshot;
            if (!TryCaptureStory(StoryProgress.LevelIds[0], out snapshot) || snapshot == null) return false;
            StoryDestination destination = StoryProgress.ResolveHub(snapshot, storyLastNewLevelId, storyCatalog.PreviewOnly);
            return TryOpenStory(destination, snapshot);
        }

        // 一次启动只在看板首次 refresh 完成后主动提示一次；阅读与提示都不写已读或存档。
        public bool TryTakeStoryHubHint(out string hint)
        {
            hint = "";
            if (!IsStoryModeActive || storyCatalog == null || storyCatalog.Hub == null) return false;
            if (storyShownHints.Contains(StoryHubHintKey)) return false;
            StorySnapshot snapshot;
            if (!TryCaptureStory(StoryProgress.LevelIds[0], out snapshot) || snapshot == null) return false;
            string text;
            if (storyCatalog.PreviewOnly)
            {
                // 预览只说阿禾与黄巾：未胜黄巾前用新篇提示，已胜黄巾后只用部分来信提示。
                text = snapshot.HasClear("huangjin") ? storyCatalog.Hub.Partial : storyCatalog.Hub.NewGame;
            }
            else if (snapshot.HasEnding) text = storyCatalog.Hub.Complete;
            else if (snapshot.HasInterim) text = storyCatalog.Hub.Waiting;
            else if (HasAnyStoryClear(snapshot)) text = storyCatalog.Hub.Partial;
            else text = storyCatalog.Hub.NewGame;
            if (string.IsNullOrWhiteSpace(text))
            {
                if (!string.IsNullOrWhiteSpace(storyCatalog.Hub.NewGame)) text = storyCatalog.Hub.NewGame;
                else if (!string.IsNullOrWhiteSpace(storyCatalog.Hub.Partial)) text = storyCatalog.Hub.Partial;
                else return false;
            }
            MarkStoryHintShown(StoryHubHintKey);
            hint = text;
            return true;
        }

        private static bool HasAnyStoryClear(StorySnapshot snapshot)
        {
            foreach (string levelId in StoryProgress.LevelIds)
                if (snapshot.HasClear(levelId)) return true;
            return false;
        }

        // 只关闭阅读层并移除其顶层节点；来源页、结算弹窗、会话与其他弹窗保持原状。
        public void CloseStory()
        {
            storyBook = null;
            if (storyOverlay == null) return;
            Remove(storyOverlay);
            storyOverlay = null;
        }

        private void OnStoryPageChanged(string pageId, bool showAfter)
        {
            if (StoryProgress.IsCampaignLevel(pageId)) MarkStoryLevelSeen(pageId);
        }

        private List<StoryBookPage> BuildStoryBookPages(StoryCatalog catalog, StorySnapshot snapshot, string temporaryLevelId, string resultLevelId)
        {
            var pages = new List<StoryBookPage>(8);
            pages.Add(new StoryBookPage("prologue", "序章", "", catalog.Prologue.Title, "", "",
                catalog.Prologue.Body, "", "", "", false, true, "", false));
            foreach (string levelId in StoryProgress.LevelIds)
            {
                if (catalog.PreviewOnly && !StoryProgress.IsPreviewLevel(levelId)) continue;
                pages.Add(BuildChapterStoryPage(catalog, snapshot, levelId, temporaryLevelId));
            }
            if (!catalog.PreviewOnly)
            {
                pages.Add(BuildEndingStoryPage(catalog, snapshot, resultLevelId));
                pages.Add(BuildExtraStoryPage(catalog, snapshot, resultLevelId));
            }
            return pages;
        }

        private StoryBookPage BuildChapterStoryPage(StoryCatalog catalog, StorySnapshot snapshot, string levelId, string temporaryLevelId)
        {
            StoryChapterData chapter = catalog.FindChapter(levelId);
            string navLabel = ChapterNavLabel(levelId);
            bool temporary = !string.IsNullOrEmpty(temporaryLevelId) && string.Equals(levelId, temporaryLevelId, StringComparison.Ordinal);
            bool cleared = snapshot.HasClear(levelId) || temporary;
            bool perfect = !temporary && snapshot.HasPerfect(levelId);
            string state = !cleared ? "旧事" : (perfect ? "回信+加笔" : "回信");
            string title = chapter == null || string.IsNullOrEmpty(chapter.Title) ? StoryCatalog.MissingPageText : chapter.Title;
            string speaker = chapter == null ? "" : chapter.Speaker;
            string objectName = chapter == null ? "" : chapter.ObjectName;
            string before = chapter == null ? StoryCatalog.MissingPageText : chapter.Before;
            string after = "";
            string perfectBody = "";
            HeroDefinition boss = chapter == null || string.IsNullOrEmpty(chapter.BossId) ? null : database.FindHero(chapter.BossId);
            string quote = boss == null || string.IsNullOrEmpty(chapter.BossLine) ? "" : boss.Name + "　“" + chapter.BossLine + "”";
            string condition = "";
            if (chapter == null)
            {
                if (cleared) after = StoryCatalog.MissingPageText;
                else condition = StoryCatalog.MissingPageText;
            }
            else if (cleared)
            {
                after = chapter.After;
                if (perfect && !string.IsNullOrEmpty(chapter.Perfect)) perfectBody = chapter.Perfect;
            }
            else
            {
                string levelName = LevelDisplayName(levelId);
                condition = "守下「" + levelName + "」后，可读" +
                    (string.IsNullOrEmpty(speaker) ? "此回信" : speaker + "的回信") + "。";
            }
            return new StoryBookPage(levelId, navLabel, state, title, speaker, objectName,
                before, after, perfectBody, quote, true, cleared, condition, cleared);
        }

        private StoryBookPage BuildEndingStoryPage(StoryCatalog catalog, StorySnapshot snapshot, string resultLevelId)
        {
            if (snapshot.HasEnding)
            {
                bool fromResult = !string.IsNullOrEmpty(resultLevelId) && snapshot.HasClear(resultLevelId);
                return new StoryBookPage("ending", "终章", "终章", catalog.Ending.Title, "", "",
                    catalog.Ending.Body, "", "", "", false, true, "", false,
                    fromResult ? resultLevelId : "finale", fromResult ? "本关回信" : "看军图", true, snapshot.HasExtra);
            }
            string missing = DescribeMissing(catalog, snapshot.MissingTokenIds, true);
            if (snapshot.HasInterim)
                return new StoryBookPage("ending", "终章", "暂篇", catalog.Interim.Title, "", "",
                    catalog.Interim.Body + missing, "", "", "", false, true, "", false,
                    snapshot.MissingTokenIds[0], "看首件缺物的旧事");
            string condition = "守下「" + LevelDisplayName("finale") + "」并集齐四件信物后，可读终章。"
                + "\n待守关卡：" + LevelDisplayName("finale") + "。" + missing;
            return new StoryBookPage("ending", "终章", "未解锁", "终章", "", "",
                "", "", "", "", false, false, condition, false);
        }

        private StoryBookPage BuildExtraStoryPage(StoryCatalog catalog, StorySnapshot snapshot, string resultLevelId)
        {
            if (snapshot.HasExtra)
            {
                bool fromResult = !string.IsNullOrEmpty(resultLevelId) && snapshot.HasClear(resultLevelId);
                return new StoryBookPage("extra", "第五只碗", "已开", catalog.Extra.Title, "", "",
                    catalog.Extra.Body, "", "", "", false, true, "", false,
                    fromResult ? resultLevelId : "finale", fromResult ? "本关回信" : "看军图", true);
            }
            string condition = "五关全胜且全部完美后，可读《第五只碗》。"
                + DescribeMissing(catalog, snapshot.MissingPerfectIds, false);
            return new StoryBookPage("extra", "第五只碗", "未解锁", "第五只碗", "", "",
                "", "", "", "", false, false, condition, false);
        }

        private string DescribeMissing(StoryCatalog catalog, IList<string> missingIds, bool tokens)
        {
            if (missingIds.Count == 0) return "";
            var names = new List<string>();
            foreach (string id in missingIds)
            {
                StoryChapterData chapter = tokens ? catalog.FindChapter(id) : null;
                names.Add(chapter == null || string.IsNullOrEmpty(chapter.ObjectName)
                    ? LevelDisplayName(id) : chapter.ObjectName);
            }
            return "\n" + (tokens ? "未齐信物：" : "待达完美：") + string.Join("、", names.ToArray()) + "。";
        }

        private string LevelDisplayName(string levelId)
        {
            LevelDefinition level = database == null ? null : database.FindLevel(levelId);
            return level == null || string.IsNullOrEmpty(level.Name) ? levelId : level.Name;
        }

        private static string ChapterNavLabel(string levelId)
        {
            switch (levelId)
            {
                case "huangjin": return "黄巾";
                case "hulao": return "虎牢";
                case "guandu": return "官渡";
                case "chibi": return "赤壁";
                case "finale": return "终局";
                default: return levelId ?? "";
            }
        }

        // 战报前态：必须在任何普通、竞速与 Meta 写入前读取；失败返回 null，由落点推导走保守入口。
        public StorySnapshot CaptureStoryResultBefore(string levelId)
        {
            if (!IsStoryAllowedFor(levelId)) return null;
            try
            {
                StorySnapshot snapshot;
                return TryCaptureStory(levelId, out snapshot) ? snapshot : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("归津志战报前态读取失败：" + ex.Message);
                return null;
            }
        }

        // 战报后态：完美只在本次 Meta 结算确实成功且非只读高版本时读取，其余只读可信通关位。
        public bool TryCaptureStoryResultAfter(string levelId, bool allowPerfect, out StorySnapshot snapshot)
        {
            snapshot = null;
            if (!IsStoryAllowedFor(levelId)) return false;
            try
            {
                var cleared = new List<string>(StoryProgress.LevelIds.Count);
                foreach (string id in StoryProgress.LevelIds)
                    if (Progress != null && Progress.IsCleared(id)) cleared.Add(id);
                var perfect = new List<string>();
                if (allowPerfect && Meta != null && !Meta.ReadOnlyFutureVersion
                    && Meta.Profile != null && Meta.Profile.PerfectLevelIds != null)
                {
                    for (int i = 0; i < Meta.Profile.PerfectLevelIds.Count; i++)
                    {
                        string id = Meta.Profile.PerfectLevelIds[i];
                        if (!string.IsNullOrEmpty(id)) perfect.Add(id);
                    }
                }
                snapshot = StoryProgress.Build(cleared, perfect);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("归津志战报后态读取失败：" + ex.Message);
                snapshot = null;
                return false;
            }
        }

        // 战报落点与只读展示对象：只按冻结的前后态与本次结算结果推导，不读取可变会话当历史。
        public bool TryBuildStoryResult(string levelId, StorySnapshot before, bool won, bool ordinaryWriteFailed,
            bool metaSettled, out StoryResultData story, out StoryDestination destination)
        {
            story = null;
            destination = null;
            if (!IsStoryAllowedFor(levelId) || storyCatalog == null) return false;
            try
            {
                StorySnapshot after;
                bool afterKnown = TryCaptureStoryResultAfter(levelId, metaSettled && !ordinaryWriteFailed, out after);
                if (!afterKnown) after = null;

                bool temporary = ordinaryWriteFailed;
                if (won)
                {
                    // 前态不可靠时禁用首次判定，只保留本局临时回信。
                    if (before == null) temporary = true;
                    // 后态不可读且前态未胜时同样不得宣称新解锁。
                    else if (after == null && !before.HasClear(levelId)) temporary = true;
                }
                StorySnapshot resolveAfter = after;
                if (resolveAfter == null && !temporary && before != null && before.HasClear(levelId))
                    resolveAfter = before;
                StoryDestination resolved = StoryProgress.ResolveResult(before, resolveAfter, levelId, won,
                    temporary, storyCatalog.PreviewOnly);
                if (resolved == null || resolved.Page == StoryPage.None) return false;
                string buttonText = StoryResultButtonText(resolved.Reason);
                if (buttonText.Length == 0) return false;

                StoryChapterData chapter = storyCatalog.FindChapter(levelId);
                string subline = chapter == null ? "" : (won ? chapter.Win : chapter.Loss);
                destination = resolved;
                StoryDestination frozen = resolved;
                // 同一份战报翻页时也沿用结算快照，避免把写入内存但未保存的通关位算入终章。
                StorySnapshot bookSnapshot = (temporary ? before : resolveAfter) ?? before ?? StoryProgress.Build(null, null);
                story = new StoryResultData(buttonText, subline, () => TryOpenStory(frozen, bookSnapshot));
                if (!temporary && IsNewStoryUnlock(resolved.Reason)) RecordStoryNewLevel(levelId);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("归津志战报落点推导失败：" + ex.Message);
                story = null;
                destination = null;
                return false;
            }
        }

        private static string StoryResultButtonText(StoryReason reason)
        {
            switch (reason)
            {
                case StoryReason.BeforeOnDefeat: return "看旧事";
                case StoryReason.TemporaryLetter: return "本局回信";
                case StoryReason.ReviewAfter: return "回看旧信";
                case StoryReason.FirstClear:
                case StoryReason.FirstClearPerfect: return "读回信";
                case StoryReason.FirstPerfect: return "读加笔";
                case StoryReason.NewInterim: return "看后续";
                case StoryReason.NewEnding: return "读终章";
                case StoryReason.NewExtra: return "读番外";
                default: return "";
            }
        }

        private static bool IsNewStoryUnlock(StoryReason reason)
        {
            switch (reason)
            {
                case StoryReason.FirstClear:
                case StoryReason.FirstClearPerfect:
                case StoryReason.FirstPerfect:
                case StoryReason.NewInterim:
                case StoryReason.NewEnding:
                case StoryReason.NewExtra:
                    return true;
                default:
                    return false;
            }
        }

        private void MarkStoryHintShown(string hintKey)
        {
            if (!string.IsNullOrEmpty(hintKey)) storyShownHints.Add(hintKey);
        }

        private void MarkStoryLevelSeen(string levelId)
        {
            if (StoryProgress.IsCampaignLevel(levelId)) storySeenLevelIds.Add(levelId);
        }

        private const string StoryHubHintKey = "hub";

        // 供 G08 战报在首次开启新章/新信后记录，帅帐本次启动优先阅读该章。
        public void RecordStoryNewLevel(string levelId)
        {
            if (StoryProgress.IsCampaignLevel(levelId)) storyLastNewLevelId = levelId;
        }
    }
}
