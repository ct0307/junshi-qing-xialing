using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 黄巾备战委托：独立 StoryPrep 文字层，不写入 SetNotice 优先队列，也不拦截任何点击。
    // 位置经真实布局测量后由建议 y=895 上移至 y=850：避开军令通知/教学 (y=902..942)、
    // 快捷将牌与将册翻页卡栏 (y>=942) 及黄巾阵台投影下沿 (~830)，保留 8px 以上间隙。
    public sealed partial class BattleView
    {
        public const float StoryPrepDuration = 5f;
        public const float StoryPrepX = 415f, StoryPrepY = 850f, StoryPrepWidth = 1090f, StoryPrepHeight = 44f;

        private RectTransform storyPrepRoot;
        private Text storyPrepLabel;
        private float storyPrepElapsed;
        private bool storyPrepBadgesBound;

        public bool IsStoryPrepVisible
        {
            get { return storyPrepRoot != null && storyPrepRoot.gameObject.activeInHierarchy; }
        }

        public string StoryPrepText { get { return storyPrepLabel == null ? "" : storyPrepLabel.text; } }

        public bool ShowStoryPrep(string text)
        {
            if (Session == null || Session.State != BattleState.Preparation) return false;
            if (string.IsNullOrEmpty(text)) return false;
            HideStoryPrep();
            storyPrepRoot = ui.Rect(root, "StoryPrep", StoryPrepX, StoryPrepY, StoryPrepWidth, StoryPrepHeight);
            Image backdrop = AppTheme.Box(ui, storyPrepRoot, "StoryPrepBackdrop", 0, 0,
                StoryPrepWidth, StoryPrepHeight, new Color(.035f, .12f, .12f, .78f), false);
            backdrop.raycastTarget = false;
            storyPrepLabel = AppTheme.Label(ui, storyPrepRoot, text, 12, 0,
                StoryPrepWidth - 24f, StoryPrepHeight, 26, InkWash.Silk, TextAnchor.MiddleCenter);
            storyPrepLabel.gameObject.name = "StoryPrepText";
            storyPrepLabel.raycastTarget = false;
            storyPrepLabel.verticalOverflow = VerticalWrapMode.Overflow;
            storyPrepRoot.SetAsLastSibling();
            storyPrepElapsed = 0f;
            BindStoryPrepBadgeClicks();
            return true;
        }

        // 点将（底部快捷将牌）同样立即结束委托；快捷将牌点击回调在 BattleHeroPopup 构建，此处无需改其文件。
        private void BindStoryPrepBadgeClicks()
        {
            if (storyPrepBadgesBound) return;
            storyPrepBadgesBound = true;
            for (int i = 0; i < quickBadges.Count; i++)
            {
                UiButton button = quickBadges[i] == null ? null : quickBadges[i].Button;
                if (button != null && button.Button != null) button.Button.onClick.AddListener(HideStoryPrep);
            }
        }

        public void HideStoryPrep()
        {
            if (storyPrepRoot != null)
            {
                RemoveObject(storyPrepRoot.gameObject);
                storyPrepRoot = null;
                storyPrepLabel = null;
            }
            storyPrepElapsed = 0f;
        }

        // 只按 BattleView.Tick 的前台 realDeltaTime 累计；后台、暂停、非备战或拖动开始均不累计并隐藏。
        private void AdvanceStoryPrep(float realDeltaTime)
        {
            if (storyPrepRoot == null) return;
            if (Session == null || Session.State != BattleState.Preparation
                || gridDragging || selectedHero != null || selectedSlot >= 0
                || detailOverlay != null || tacticOverviewOverlay != null || tacticModal != null)
            {
                HideStoryPrep();
                return;
            }
            if (game != null && !game.StoryPrepForeground) return;
            if (realDeltaTime <= 0f || float.IsNaN(realDeltaTime) || float.IsInfinity(realDeltaTime)) return;
            storyPrepElapsed += realDeltaTime;
            if (storyPrepElapsed >= StoryPrepDuration) HideStoryPrep();
        }
    }
}
