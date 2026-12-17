using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 阅读层只读页面数据：由 GameFlow 从目录与战绩快照整理，视图不读取存档、目录或战斗对象。
    public sealed class StoryBookPage
    {
        public readonly string Id;
        public readonly string NavLabel;
        public readonly string StateLabel;
        public readonly string Title;
        public readonly string Speaker;
        public readonly string ObjectName;
        public readonly string BeforeBody;
        public readonly string AfterBody;
        public readonly string PerfectBody;
        public readonly string Quote;
        public readonly bool HasToggle;
        public readonly bool ReplyUnlocked;
        public readonly string LockedCondition;
        public readonly bool DefaultShowAfter;

        public StoryBookPage(string id, string navLabel, string stateLabel, string title, string speaker,
            string objectName, string beforeBody, string afterBody, string perfectBody, string quote,
            bool hasToggle, bool replyUnlocked, string lockedCondition, bool defaultShowAfter)
        {
            Id = id ?? "";
            NavLabel = navLabel ?? "";
            StateLabel = stateLabel ?? "";
            Title = title ?? "";
            Speaker = speaker ?? "";
            ObjectName = objectName ?? "";
            BeforeBody = beforeBody ?? "";
            AfterBody = afterBody ?? "";
            PerfectBody = perfectBody ?? "";
            Quote = quote ?? "";
            HasToggle = hasToggle;
            ReplyUnlocked = replyUnlocked;
            LockedCondition = lockedCondition ?? "";
            DefaultShowAfter = defaultShowAfter;
        }
    }

    // 归津志独立阅读层：接收只读页面与关闭/翻页回调，自身不写存档、不改来源页或战斗会话。
    public sealed class StoryBookView
    {
        public const string OverlayName = "StoryOverlay";
        public const string CloseName = "StoryClose";
        public const string BodyName = "StoryBody";
        public const string ToggleName = "StoryToggle";
        public const string ConditionName = "StoryCondition";
        public const string NavPrefix = "StoryNav_";

        private const float PaperX = 180f, PaperY = 88f, PaperW = 1560f, PaperH = 904f;
        private const float DirectoryX = 20f, DirectoryY = 20f, DirectoryW = 348f, DirectoryH = 864f;
        private const float BodyX = 384f, BodyY = 20f, BodyW = 1040f, BodyH = 752f;
        private const float TextWidth = 990f;
        private const float ContentTop = 168f;
        private const int TitleFontSize = 42;
        private const int BodyFontSize = 28;

        private readonly UiFactory ui;
        private readonly RectTransform overlay;
        private readonly ReadOnlyCollection<StoryBookPage> pages;
        private readonly Dictionary<string, StoryBookPage> pageIndex =
            new Dictionary<string, StoryBookPage>(StringComparer.Ordinal);
        private readonly Dictionary<string, UiButton> navButtons =
            new Dictionary<string, UiButton>(StringComparer.Ordinal);
        private readonly Dictionary<string, Text> navStates =
            new Dictionary<string, Text>(StringComparer.Ordinal);
        private readonly Action closeCallback;
        private readonly Action<string, bool> pageChangedCallback;
        private readonly ScrollRect scroll;
        private readonly RectTransform content;
        private readonly Text titleText;
        private readonly Text objectText;
        private readonly Text speakerText;
        private readonly Text bodyText;
        private readonly Text quoteText;
        private readonly Text conditionText;
        private readonly Image objectSeal;
        private readonly Image divider;
        private readonly UiButton closeButton;
        private readonly UiButton toggleButton;

        private StoryBookPage current;
        private bool showingAfter;
        private string currentPageId;

        public RectTransform Overlay { get { return overlay; } }
        public string CurrentPageId { get { return currentPageId; } }
        public bool ShowingAfter { get { return showingAfter; } }
        public IList<StoryBookPage> Pages { get { return pages; } }

        public static StoryBookView Create(UiFactory ui, RectTransform parent, IList<StoryBookPage> pages,
            string startPageId, bool startShowAfter, Action onClose, Action<string, bool> onPageChanged)
        {
            return new StoryBookView(ui, parent, pages, startPageId, startShowAfter, onClose, onPageChanged);
        }

        private StoryBookView(UiFactory ui, RectTransform parent, IList<StoryBookPage> pageData,
            string startPageId, bool startShowAfter, Action onClose, Action<string, bool> onPageChanged)
        {
            if (ui == null || parent == null) throw new ArgumentNullException("阅读层需要界面与挂载根节点");
            if (pageData == null || pageData.Count == 0) throw new ArgumentException("阅读层至少需要一页只读数据");
            this.ui = ui;
            closeCallback = onClose;
            pageChangedCallback = onPageChanged;

            var copied = new List<StoryBookPage>(pageData.Count);
            for (int i = 0; i < pageData.Count; i++)
            {
                StoryBookPage page = pageData[i];
                if (page == null || string.IsNullOrEmpty(page.Id) || pageIndex.ContainsKey(page.Id)) continue;
                copied.Add(page);
                pageIndex[page.Id] = page;
            }
            if (copied.Count == 0) throw new ArgumentException("阅读层页面数据为空或 ID 重复");
            pages = new ReadOnlyCollection<StoryBookPage>(copied);

            StoryBookPage start;
            if (!pageIndex.TryGetValue(startPageId ?? "", out start)) start = pages[0];
            current = start;
            currentPageId = current.Id;
            showingAfter = current.HasToggle && startShowAfter;

            // 顶层阅读层直接挂在 flow 的 root 上，位于页面与结算层之后。
            overlay = ui.Rect(parent, OverlayName, 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, overlay, "StoryShade", 0, 0, 1920, 1080,
                new Color(.02f, .09f, .07f, .78f), false);
            shade.raycastTarget = true;
            StageBleed.Attach(shade, true);

            Image paper = AppTheme.Box(ui, overlay, "StoryPaper", PaperX, PaperY, PaperW, PaperH, BattlePalette.Silk);
            paper.raycastTarget = true;
            UiSkin.DoubleFrame(ui, paper.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);

            // 左栏目录：宽 348，固定顺序，预览模式只传入序章与黄巾。
            Image directory = AppTheme.Box(ui, paper.transform, "StoryDirectory",
                DirectoryX, DirectoryY, DirectoryW, DirectoryH, InkWash.Ink);
            UiSkin.DrawRectBorder(ui, directory.rectTransform, "目录边", 0, 0, DirectoryW, DirectoryH, 1.5f, BattlePalette.Copper);
            AppTheme.Title(ui, directory.transform, "归津志", 24, 16, 300, 54, 36, InkWash.Silk);
            AppTheme.Label(ui, directory.transform, "归津旧事与回信", 24, 66, 300, 34, 20, InkWash.Gold);
            ui.Box(directory.transform, "目录分隔", 24, 104, 300, 1.5f,
                new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .5f), false);
            for (int i = 0; i < pages.Count; i++)
            {
                StoryBookPage page = pages[i];
                string pageId = page.Id;
                float y = 116f + i * 88f;
                UiButton nav = AppTheme.Button(ui, directory.transform, page.NavLabel, 18, y, 312, 80,
                    () => SelectPage(pageId), InkWash.Ink, 27);
                nav.Rect.name = NavPrefix + page.Id;
                nav.Label.alignment = TextAnchor.MiddleLeft;
                nav.Label.rectTransform.sizeDelta = new Vector2(178, 76);
                nav.Label.color = InkWash.Silk;
                Text state = AppTheme.Label(ui, nav.Rect, page.StateLabel, 196, 0, 106, 76, 19,
                    InkWash.Gold, TextAnchor.MiddleRight);
                state.gameObject.name = "StoryNavState_" + page.Id;
                navButtons[page.Id] = nav;
                navStates[page.Id] = state;
            }

            // 关闭按钮至少 120×72，固定在纸面右上。
            closeButton = AppTheme.Button(ui, paper.transform, "关闭", 1432, 20, 120, 78, RequestClose,
                InkWash.Ink, 26);
            closeButton.Rect.name = CloseName;
            closeButton.Label.color = InkWash.Silk;

            // 正文区：只有此垂直 ScrollRect 可滚动，外部全屏遮罩吃点击。
            RectTransform viewport = ui.Rect(paper.transform, "StoryViewport", BodyX, BodyY, BodyW, BodyH);
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 54f;
            scroll.viewport = viewport;
            content = ui.Rect(viewport, "StoryContent", 0, 0, BodyW, BodyH);
            scroll.content = content;

            titleText = AppTheme.Title(ui, content, "", 8, 16, 780, 84, TitleFontSize,
                BattlePalette.Ink, TextAnchor.MiddleLeft);
            titleText.gameObject.name = "StoryTitle";
            titleText.verticalOverflow = VerticalWrapMode.Overflow;

            objectSeal = AppTheme.Box(ui, content, "StoryObjectSeal", 840, 22, 170, 58, UiFactory.Hex("943F2B"));
            UiSkin.DrawRectBorder(ui, objectSeal.rectTransform, "物件印边", 0, 0, 170, 58, 1.5f, InkWash.Gold);
            objectText = AppTheme.Label(ui, objectSeal.transform, "", 4, 0, 162, 56, 26,
                InkWash.Silk, TextAnchor.MiddleCenter);
            objectText.gameObject.name = "StoryObjectMark";

            speakerText = AppTheme.Label(ui, content, "", 8, 100, 760, 42, 27,
                BattlePalette.Copper, TextAnchor.MiddleLeft);
            speakerText.gameObject.name = "StorySpeaker";

            divider = AppTheme.Box(ui, content, "StoryDivider", 8, 146, 1010, 1.5f,
                new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .7f), false);

            bodyText = AppTheme.Label(ui, content, "", 8, ContentTop, TextWidth, 300, BodyFontSize,
                BattlePalette.Ink, TextAnchor.UpperLeft);
            bodyText.gameObject.name = BodyName;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.lineSpacing = 1.15f;

            quoteText = AppTheme.Label(ui, content, "", 28, 0, 940, 60, 26,
                BattlePalette.Copper, TextAnchor.UpperLeft);
            quoteText.gameObject.name = "StoryQuote";
            quoteText.verticalOverflow = VerticalWrapMode.Overflow;
            quoteText.lineSpacing = 1.15f;

            conditionText = AppTheme.Label(ui, content, "", 8, ContentTop, 964, 120, 30,
                BattlePalette.Ink, TextAnchor.UpperLeft);
            conditionText.gameObject.name = ConditionName;
            conditionText.verticalOverflow = VerticalWrapMode.Overflow;
            conditionText.lineSpacing = 1.15f;

            // 底部唯一开关：在旧事与回信间切换；锁定回信时只显示条件。
            toggleButton = AppTheme.Button(ui, paper.transform, "", 384, 792, 330, 76, ToggleSide,
                BattlePalette.Jade, 28);
            toggleButton.Rect.name = ToggleName;
            toggleButton.Label.color = InkWash.Silk;

            Render();
        }

        private void SelectPage(string pageId)
        {
            StoryBookPage page;
            if (string.IsNullOrEmpty(pageId) || !pageIndex.TryGetValue(pageId, out page)) return;
            if (current != null && current.Id == page.Id) return;
            current = page;
            currentPageId = current.Id;
            showingAfter = current.HasToggle && current.DefaultShowAfter;
            Render();
            NotifyPageChanged();
        }

        private void ToggleSide()
        {
            if (current == null || !current.HasToggle) return;
            showingAfter = !showingAfter;
            Render();
            NotifyPageChanged();
        }

        private void NotifyPageChanged()
        {
            if (pageChangedCallback != null) pageChangedCallback(currentPageId, showingAfter);
        }

        private void RequestClose()
        {
            if (closeCallback != null) closeCallback();
        }

        private bool IsLockedView(StoryBookPage page, bool after)
        {
            if (page.HasToggle) return after && !page.ReplyUnlocked;
            return !page.ReplyUnlocked;
        }

        private void Render()
        {
            StoryBookPage page = current;
            foreach (KeyValuePair<string, UiButton> pair in navButtons)
            {
                bool active = pair.Key == page.Id;
                pair.Value.Background.color = active ? BattlePalette.Jade : InkWash.Ink;
                pair.Value.Label.color = active ? InkWash.Gold : InkWash.Silk;
                Text state;
                if (navStates.TryGetValue(pair.Key, out state))
                    state.color = active ? InkWash.Silk : InkWash.Gold;
            }

            titleText.text = page.Title ?? "";
            objectText.text = page.ObjectName ?? "";
            objectSeal.gameObject.SetActive(!string.IsNullOrEmpty(page.ObjectName));
            speakerText.text = page.Speaker ?? "";
            speakerText.gameObject.SetActive(!string.IsNullOrEmpty(page.Speaker));
            divider.gameObject.SetActive(true);

            toggleButton.Rect.gameObject.SetActive(page.HasToggle);
            if (page.HasToggle)
            {
                toggleButton.Label.text = showingAfter ? "看旧事" : "看回信";
                toggleButton.Button.interactable = true;
            }

            bool locked = IsLockedView(page, showingAfter);
            if (locked)
            {
                bodyText.text = "";
                bodyText.gameObject.SetActive(false);
                quoteText.text = "";
                quoteText.gameObject.SetActive(false);
                conditionText.gameObject.SetActive(true);
                conditionText.text = string.IsNullOrEmpty(page.LockedCondition) ? "此页暂缺" : page.LockedCondition;
                float conditionHeight = Mathf.Max(84f, MeasureHeight(conditionText, 964f));
                UiFactory.Move(conditionText.rectTransform, 8f, ContentTop);
                conditionText.rectTransform.sizeDelta = new Vector2(964f, conditionHeight);
                content.sizeDelta = new Vector2(BodyW, ContentTop + conditionHeight + 32f);
            }
            else
            {
                conditionText.text = "";
                conditionText.gameObject.SetActive(false);
                string body = showingAfter && page.HasToggle ? page.AfterBody : page.BeforeBody;
                if (showingAfter && page.HasToggle && page.ReplyUnlocked && !string.IsNullOrEmpty(page.PerfectBody))
                    body = string.IsNullOrEmpty(body) ? page.PerfectBody : body + "\n\n" + page.PerfectBody;
                bodyText.gameObject.SetActive(true);
                bodyText.text = body ?? "";
                float bodyHeight = Mathf.Max(84f, MeasureHeight(bodyText, TextWidth));
                UiFactory.Move(bodyText.rectTransform, 8f, ContentTop);
                bodyText.rectTransform.sizeDelta = new Vector2(TextWidth, bodyHeight);
                float y = ContentTop + bodyHeight + 18f;
                bool hasQuote = !showingAfter && !string.IsNullOrEmpty(page.Quote);
                quoteText.gameObject.SetActive(hasQuote);
                if (hasQuote)
                {
                    quoteText.text = page.Quote;
                    float quoteHeight = Mathf.Max(48f, MeasureHeight(quoteText, 930f));
                    UiFactory.Move(quoteText.rectTransform, 30f, y);
                    quoteText.rectTransform.sizeDelta = new Vector2(930f, quoteHeight);
                    y += quoteHeight + 12f;
                }
                else
                {
                    quoteText.text = "";
                }
                content.sizeDelta = new Vector2(BodyW, Mathf.Max(BodyH, y + 24f));
            }

            // 切页、切换正文或首次打开均回到正文顶部；绝不动来源页滚动。
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            scroll.verticalNormalizedPosition = 1f;
        }

        private static float MeasureHeight(Text text, float width)
        {
            text.rectTransform.sizeDelta = new Vector2(width, 100f);
            return Mathf.Ceil(text.preferredHeight) + 4f;
        }
    }
}
