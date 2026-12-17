using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace YanyiSandpan.Domain
{
    // 归津志的只读落点。Reason 区分临时回信、首次加笔与各类回看；不携带 Unity 回调。
    public enum StoryPage
    {
        None,
        Prologue,
        Before,
        After,
        Interim,
        Ending,
        Extra
    }

    public enum StoryReason
    {
        None,
        PrologueNewGame,
        PreviewChapter,
        BeforeOnDefeat,
        ReviewAfter,
        TemporaryLetter,
        FirstClear,
        FirstClearPerfect,
        FirstPerfect,
        NewInterim,
        NewEnding,
        NewExtra,
        InterimChapter,
        EndingChapter,
        LatestNewChapter,
        LastClearedChapter
    }

    public sealed class StoryDestination
    {
        private static readonly StoryDestination none =
            new StoryDestination(StoryPage.None, null, StoryReason.None, false, false, false, false);

        public StoryPage Page { get; private set; }
        public string LevelId { get; private set; }
        public StoryReason Reason { get; private set; }
        // 按钮语义：临时单次正文、本次新增加笔、终章时可另读番外、可回本关回信。
        public bool IsTemporary { get; private set; }
        public bool HasPerfectAddendum { get; private set; }
        public bool OffersExtra { get; private set; }
        public bool AllowsReturnToChapter { get; private set; }

        public static StoryDestination None { get { return none; } }

        private StoryDestination(StoryPage page, string levelId, StoryReason reason,
            bool temporary, bool perfectAddendum, bool offersExtra, bool allowsReturn)
        {
            Page = page;
            LevelId = levelId;
            Reason = reason;
            IsTemporary = temporary;
            HasPerfectAddendum = perfectAddendum;
            OffersExtra = offersExtra;
            AllowsReturnToChapter = allowsReturn;
        }

        internal static StoryDestination Create(StoryPage page, string levelId, StoryReason reason,
            bool temporary, bool perfectAddendum, bool offersExtra, bool allowsReturn)
        {
            return new StoryDestination(page, levelId, reason, temporary, perfectAddendum, offersExtra, allowsReturn);
        }
    }

    // 五个固定通关位与已过滤到通关集合内的完美位。构造后不可被外部改写。
    public sealed class StorySnapshot
    {
        private readonly bool[] cleared;
        private readonly bool[] perfect;
        private readonly ReadOnlyCollection<string> missingTokenIds;
        private readonly ReadOnlyCollection<string> missingPerfectIds;

        public int TokenCount { get; private set; }
        public bool HasInterim { get; private set; }
        public bool HasEnding { get; private set; }
        public bool HasExtra { get; private set; }
        public IList<string> MissingTokenIds { get { return missingTokenIds; } }
        public IList<string> MissingPerfectIds { get { return missingPerfectIds; } }

        internal StorySnapshot(bool[] clearedFlags, bool[] perfectFlags)
        {
            cleared = (bool[])clearedFlags.Clone();
            perfect = (bool[])perfectFlags.Clone();

            int tokens = 0;
            var missingTokens = new List<string>();
            for (int i = 0; i < StoryProgress.LevelCount; i++)
            {
                if (i < StoryProgress.TokenLevelCount)
                {
                    if (cleared[i]) tokens++;
                    else missingTokens.Add(StoryProgress.LevelAt(i));
                }
            }
            TokenCount = tokens;

            bool allPerfect = true;
            var missingPerfects = new List<string>();
            for (int i = 0; i < StoryProgress.LevelCount; i++)
            {
                if (perfect[i]) continue;
                allPerfect = false;
                missingPerfects.Add(StoryProgress.LevelAt(i));
            }

            bool finaleCleared = cleared[StoryProgress.LevelCount - 1];
            HasInterim = finaleCleared && tokens < StoryProgress.TokenLevelCount;
            HasEnding = finaleCleared && tokens == StoryProgress.TokenLevelCount;
            HasExtra = HasEnding && allPerfect;

            missingTokenIds = new ReadOnlyCollection<string>(missingTokens);
            missingPerfectIds = new ReadOnlyCollection<string>(missingPerfects);
        }

        public bool HasClear(string levelId)
        {
            int index = StoryProgress.IndexOfLevel(levelId);
            return index >= 0 && cleared[index];
        }

        public bool HasPerfect(string levelId)
        {
            int index = StoryProgress.IndexOfLevel(levelId);
            return index >= 0 && perfect[index];
        }
    }

    // 纯规则：固定五关顺序、通关事实与可读内容分离；不读档、不写入、不奖励。
    public static class StoryProgress
    {
        internal const int LevelCount = 5;
        internal const int TokenLevelCount = 4;
        private const int FinaleIndex = 4;
        private const string HuangjinId = "huangjin";
        private static readonly string[] order = { "huangjin", "hulao", "guandu", "chibi", "finale" };
        private static readonly ReadOnlyCollection<string> levelIds = new ReadOnlyCollection<string>(order);
        private static readonly StorySnapshot emptySnapshot = new StorySnapshot(new bool[LevelCount], new bool[LevelCount]);

        public static IList<string> LevelIds { get { return levelIds; } }

        internal static StorySnapshot EmptySnapshot { get { return emptySnapshot; } }
        internal static string LevelAt(int index) { return order[index]; }

        internal static int IndexOfLevel(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return -1;
            for (int i = 0; i < order.Length; i++)
                if (string.Equals(order[i], levelId, StringComparison.Ordinal)) return i;
            return -1;
        }

        public static bool IsCampaignLevel(string levelId) { return IndexOfLevel(levelId) >= 0; }
        public static bool IsPreviewLevel(string levelId)
        {
            return string.Equals(levelId, HuangjinId, StringComparison.Ordinal);
        }

        // 集合在构造时复制；未知 ID、空值、重复项忽略；完美只保留已通关的关卡。
        public static StorySnapshot Build(IEnumerable<string> cleared, IEnumerable<string> perfect)
        {
            bool[] clearedFlags = new bool[LevelCount];
            if (cleared != null)
                foreach (string levelId in cleared)
                {
                    int index = IndexOfLevel(levelId);
                    if (index >= 0) clearedFlags[index] = true;
                }

            bool[] perfectFlags = new bool[LevelCount];
            if (perfect != null)
                foreach (string levelId in perfect)
                {
                    int index = IndexOfLevel(levelId);
                    if (index >= 0 && clearedFlags[index]) perfectFlags[index] = true;
                }
            return new StorySnapshot(clearedFlags, perfectFlags);
        }

        // 战报按钮路由：先匹配先结束；预览模式只处理黄巾的章节内阅读，不开放整卷结局。
        public static StoryDestination ResolveResult(StorySnapshot before, StorySnapshot after,
            string levelId, bool won, bool temporary, bool previewOnly)
        {
            if (before == null) before = emptySnapshot;
            if (after == null) after = before;

            int index = IndexOfLevel(levelId);
            if (index < 0) return StoryDestination.None;
            if (previewOnly && !IsPreviewLevel(levelId)) return StoryDestination.None;

            if (temporary)
                return StoryDestination.Create(StoryPage.After, levelId, StoryReason.TemporaryLetter,
                    true, false, false, false);

            if (!won)
            {
                if (before.HasClear(levelId))
                    return StoryDestination.Create(StoryPage.After, levelId, StoryReason.ReviewAfter,
                        false, false, false, false);
                return StoryDestination.Create(StoryPage.Before, levelId, StoryReason.BeforeOnDefeat,
                    false, false, false, false);
            }

            // 胜利但后态不能确认通关位时不宣称新解锁。
            if (!after.HasClear(levelId)) return StoryDestination.None;

            if (!previewOnly)
            {
                bool newEnding = !before.HasEnding && after.HasEnding;
                if (newEnding)
                    return StoryDestination.Create(StoryPage.Ending, levelId, StoryReason.NewEnding,
                        false, false, after.HasExtra, true);

                bool newExtra = !before.HasExtra && after.HasExtra;
                if (newExtra)
                    return StoryDestination.Create(StoryPage.Extra, levelId, StoryReason.NewExtra,
                        false, false, false, true);

                bool newInterim = !before.HasInterim && after.HasInterim;
                if (newInterim)
                    return StoryDestination.Create(StoryPage.Interim, levelId, StoryReason.NewInterim,
                        false, false, false, true);
            }

            bool wasCleared = before.HasClear(levelId);
            bool newlyPerfect = !before.HasPerfect(levelId) && after.HasPerfect(levelId);
            if (!wasCleared)
            {
                if (newlyPerfect)
                    return StoryDestination.Create(StoryPage.After, levelId, StoryReason.FirstClearPerfect,
                        false, true, false, false);
                return StoryDestination.Create(StoryPage.After, levelId, StoryReason.FirstClear,
                    false, false, false, false);
            }
            if (newlyPerfect)
                return StoryDestination.Create(StoryPage.After, levelId, StoryReason.FirstPerfect,
                    false, true, false, false);
            return StoryDestination.Create(StoryPage.After, levelId, StoryReason.ReviewAfter,
                false, false, false, false);
        }

        // 帅帐进入：预览只到黄巾；正式版终局已胜优先终章或暂篇；本次新信优先，否则固定顺序最后通关。
        public static StoryDestination ResolveHub(StorySnapshot now, string lastNewLevelId, bool previewOnly)
        {
            if (now == null) now = emptySnapshot;

            if (previewOnly)
            {
                if (now.HasClear(HuangjinId))
                    return StoryDestination.Create(StoryPage.After, HuangjinId, StoryReason.PreviewChapter,
                        false, false, false, false);
                return StoryDestination.Create(StoryPage.Prologue, null, StoryReason.PrologueNewGame,
                    false, false, false, false);
            }

            if (now.HasEnding)
                return StoryDestination.Create(StoryPage.Ending, order[FinaleIndex], StoryReason.EndingChapter,
                    false, false, now.HasExtra, true);
            if (now.HasInterim)
                return StoryDestination.Create(StoryPage.Interim, order[FinaleIndex], StoryReason.InterimChapter,
                    false, false, false, true);

            int newest = IndexOfLevel(lastNewLevelId);
            if (newest >= 0 && now.HasClear(lastNewLevelId))
                return StoryDestination.Create(StoryPage.After, lastNewLevelId, StoryReason.LatestNewChapter,
                    false, false, false, false);

            for (int i = LevelCount - 1; i >= 0; i--)
                if (now.HasClear(order[i]))
                    return StoryDestination.Create(StoryPage.After, order[i], StoryReason.LastClearedChapter,
                        false, false, false, false);

            return StoryDestination.Create(StoryPage.Prologue, null, StoryReason.PrologueNewGame,
                false, false, false, false);
        }
    }
}
