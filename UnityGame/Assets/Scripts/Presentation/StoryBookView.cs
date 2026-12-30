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
        public readonly string PrimaryTarget;
        public readonly string PrimaryLabel;
        public readonly bool PrimaryShowAfter;
        public readonly bool OfferExtra;

        public StoryBookPage(string id, string navLabel, string stateLabel, string title, string speaker,
            string objectName, string beforeBody, string afterBody, string perfectBody, string quote,
            bool hasToggle, bool replyUnlocked, string lockedCondition, bool defaultShowAfter,
            string primaryTarget = "", string primaryLabel = "", bool primaryShowAfter = false, bool offerExtra = false)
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
            PrimaryTarget = primaryTarget ?? "";
            PrimaryLabel = primaryLabel ?? "";
            PrimaryShowAfter = primaryShowAfter;
            OfferExtra = offerExtra;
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
        private const string ForbiddenLineStarts = "，。！？；：、”’》）】」』";
        private static Sprite cachedFadeSprite;
        private readonly ScrollRect scroll;
        private readonly RectTransform content;
        private readonly Image scrollFade;
        private readonly Image scrollTrack;
        private readonly Image scrollThumb;
        private readonly Text titleText;
        private readonly Text objectText;
        private readonly Text objectStatus;
        private readonly Text speakerText;
        private readonly Text bodyText;
        private readonly Text quoteText;
        private readonly Text conditionText;
        private readonly Image objectSeal;
        private readonly Image divider;
        private readonly UiButton closeButton;
        private readonly UiButton toggleButton;
        private readonly UiButton primaryLink;
        private readonly UiButton secondaryLink;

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
            Sprite storyGrain = ui.LoadSprite("Game/UiSkin/paper_grain");
            if (storyGrain != null)
            {
                Image grainImg = ui.Box(paper.transform, "StoryPaperGrain", 374, 8, PaperW - 382, PaperH - 16, new Color(1f, 1f, 1f, .18f), false);
                grainImg.sprite = storyGrain;
                grainImg.preserveAspect = false;
                grainImg.raycastTarget = false;
            }
            // 可选宣纸右下角淡墨山水疏竹暗纹（缺失图静默跳过）
            Sprite storyWm = ui.LoadSprite(UiSkin.ParchmentWatermarkStory);
            if (storyWm != null)
            {
                Image wm = ui.Box(paper.transform, "StoryWatermark", PaperW - 524, PaperH - 372, 512, 360, new Color(1f, 1f, 1f, 0.15f), false);
                wm.sprite = storyWm;
                wm.preserveAspect = true;
                wm.raycastTarget = false;
            }
            UiPanelReveal.Attach(paper.gameObject, 0.95f, 0.18f);

            // 左栏目录：宽 348，固定顺序，预览模式只传入序章与黄巾。
            Image directory = AppTheme.Box(ui, paper.transform, "StoryDirectory",
                DirectoryX, DirectoryY, DirectoryW, DirectoryH, InkWash.Ink);
            UiSkin.DrawRectBorder(ui, directory.rectTransform, "目录边", 0, 0, DirectoryW, DirectoryH, 1.5f, BattlePalette.Copper);
            AppTheme.Title(ui, directory.transform, "归津志", 24, 16, 300, 54, 36, InkWash.Silk);
            AppTheme.Label(ui, directory.transform, "归津旧事与回信", 24, 66, 300, 34, 23, InkWash.Gold);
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
                Text state = AppTheme.Label(ui, nav.Rect, page.StateLabel, 186, 0, 116, 76, 21,
                    InkWash.Gold, TextAnchor.MiddleRight);
                state.gameObject.name = "StoryNavState_" + page.Id;
                Image activeMark = ui.Box(nav.Rect, "StoryNavActiveBar", 0, 12, 4, 56, InkWash.Gold, false);
                activeMark.raycastTarget = false;
                activeMark.gameObject.SetActive(false);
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
            scrollFade = ui.Rect(paper.transform, "StoryBottomFade", BodyX, BodyY + BodyH - 28f, BodyW, 28f).gameObject.AddComponent<Image>();
            scrollFade.sprite = GetBottomFadeSprite();
            scrollFade.raycastTarget = false;
            scrollFade.gameObject.SetActive(false);
            scrollTrack = AppTheme.Box(ui, paper.transform, "StoryScrollTrack", BodyX + BodyW - 6f, BodyY, 4f, BodyH,
                new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .18f), false);
            scrollTrack.raycastTarget = false;
            scrollTrack.gameObject.SetActive(false);
            scrollThumb = AppTheme.Box(ui, scrollTrack.transform, "StoryScrollThumb", 0f, 0f, 4f, 60f,
                new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .62f), false);
            scrollThumb.raycastTarget = false;
            scroll.onValueChanged.AddListener(_ => UpdateScrollCue());

            titleText = AppTheme.Title(ui, content, "", 8, 16, 780, 84, TitleFontSize,
                BattlePalette.Ink, TextAnchor.MiddleLeft);
            BattleTypography.HeroTitle(titleText, TitleFontSize, false);
            titleText.gameObject.name = "StoryTitle";
            titleText.verticalOverflow = VerticalWrapMode.Overflow;

            objectSeal = AppTheme.Box(ui, content, "StoryObjectSeal", 840, 22, 170, 58, UiFactory.Hex("943F2B"));
            UiSkin.DrawRectBorder(ui, objectSeal.rectTransform, "物件印边", 0, 0, 170, 58, 1.5f, InkWash.Gold);
            objectText = AppTheme.Label(ui, objectSeal.transform, "", 4, 0, 162, 31, 23,
                InkWash.Silk, TextAnchor.MiddleCenter);
            objectText.gameObject.name = "StoryObjectMark";
            objectStatus = AppTheme.Label(ui, objectSeal.transform, "", 4, 29, 162, 25, 17,
                InkWash.Gold, TextAnchor.MiddleCenter);
            objectStatus.gameObject.name = "StoryObjectStatus";

            speakerText = AppTheme.Label(ui, content, "", 8, 100, 760, 42, 27,
                UiFactory.Hex("76542E"), TextAnchor.MiddleLeft);
            speakerText.gameObject.name = "StorySpeaker";

            divider = AppTheme.Box(ui, content, "StoryDivider", 8, 146, 1010, 1.5f,
                new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .7f), false);
            ui.Box(divider.transform, "StoryDividerGem", 501, -3.5f, 8, 8, BattlePalette.CopperRim, false).rectTransform.localRotation = Quaternion.Euler(0, 0, -45);

            bodyText = AppTheme.Label(ui, content, "", 8, ContentTop, TextWidth, 300, BodyFontSize,
                BattlePalette.Ink, TextAnchor.UpperLeft);
            bodyText.gameObject.name = BodyName;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.lineSpacing = 1.26f;

            quoteText = AppTheme.Label(ui, content, "", 28, 0, 940, 60, 26,
                UiFactory.Hex("774422"), TextAnchor.UpperLeft);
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
            primaryLink = AppTheme.Button(ui, paper.transform, "", 384, 792, 330, 76,
                () => SelectPage(current.PrimaryTarget, current.PrimaryShowAfter), BattlePalette.Jade, 28);
            primaryLink.Rect.name = "StoryPrimaryLink";
            primaryLink.Label.color = InkWash.Silk;
            secondaryLink = AppTheme.Button(ui, paper.transform, "读番外", 738, 792, 240, 76,
                () => SelectPage("extra", false), InkWash.Ink, 26);
            secondaryLink.Rect.name = "StorySecondaryLink";
            secondaryLink.Label.color = InkWash.Silk;

            Render();
        }

        private void SelectPage(string pageId, bool? showAfter = null)
        {
            StoryBookPage page;
            if (string.IsNullOrEmpty(pageId) || !pageIndex.TryGetValue(pageId, out page)) return;
            if (current != null && current.Id == page.Id) return;
            current = page;
            currentPageId = current.Id;
            showingAfter = current.HasToggle && (showAfter ?? current.DefaultShowAfter);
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
                Color navBg = active ? BattlePalette.Jade : InkWash.Ink;
                pair.Value.Background.color = new Color(navBg.r, navBg.g, navBg.b, .01f);
                UiSkin.ApplyButtonSkin(ui, pair.Value, active ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.15f);
                Transform bar = pair.Value.Rect.Find("StoryNavActiveBar");
                if (bar != null) bar.gameObject.SetActive(active);
                pair.Value.Label.color = active ? InkWash.Gold : InkWash.Silk;
                Text state;
                if (navStates.TryGetValue(pair.Key, out state))
                    state.color = active ? InkWash.Silk : InkWash.Gold;
            }

            titleText.text = page.Title ?? "";
            objectText.text = page.ObjectName ?? "";
            objectStatus.text = ObjectStatus(page);
            objectSeal.gameObject.SetActive(!string.IsNullOrEmpty(page.ObjectName));
            speakerText.text = page.Speaker ?? "";
            speakerText.gameObject.SetActive(!string.IsNullOrEmpty(page.Speaker));
            divider.gameObject.SetActive(true);

            toggleButton.Rect.gameObject.SetActive(page.HasToggle);
            primaryLink.Rect.gameObject.SetActive(!page.HasToggle && page.ReplyUnlocked && pageIndex.ContainsKey(page.PrimaryTarget));
            primaryLink.Label.text = page.PrimaryLabel;
            secondaryLink.Rect.gameObject.SetActive(page.OfferExtra && pageIndex.ContainsKey("extra"));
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
                string bodyValue = body ?? "";
                float bodyWidth = ResolveKinsokuWidth(bodyText, bodyValue, TextWidth);
                bodyText.text = bodyValue;
                float bodyHeight = Mathf.Max(84f, MeasureHeight(bodyText, bodyWidth));
                UiFactory.Move(bodyText.rectTransform, 8f, ContentTop);
                bodyText.rectTransform.sizeDelta = new Vector2(bodyWidth, bodyHeight);
                float y = ContentTop + bodyHeight + 18f;
                bool hasQuote = !showingAfter && !string.IsNullOrEmpty(page.Quote);
                quoteText.gameObject.SetActive(hasQuote);
                if (hasQuote)
                {
                    float quoteWidth = ResolveKinsokuWidth(quoteText, page.Quote, 930f);
                    quoteText.text = page.Quote;
                    float quoteHeight = Mathf.Max(48f, MeasureHeight(quoteText, quoteWidth));
                    UiFactory.Move(quoteText.rectTransform, 30f, y);
                    quoteText.rectTransform.sizeDelta = new Vector2(quoteWidth, quoteHeight);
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
            UpdateScrollCue();
        }

        private void UpdateScrollCue()
        {
            if (scrollFade == null || scrollTrack == null || scrollThumb == null) return;
            float contentHeight = content.sizeDelta.y;
            bool scrollable = contentHeight > BodyH + 1f;
            scrollTrack.gameObject.SetActive(scrollable);
            if (!scrollable)
            {
                scrollFade.gameObject.SetActive(false);
                return;
            }
            float norm = Mathf.Clamp01(scroll.verticalNormalizedPosition);
            scrollFade.gameObject.SetActive(norm > 0.02f);
            float thumbH = Mathf.Max(40f, BodyH * (BodyH / contentHeight));
            float travel = Mathf.Max(0f, BodyH - thumbH);
            UiFactory.Move(scrollThumb.rectTransform, 0f, travel * (1f - norm));
            scrollThumb.rectTransform.sizeDelta = new Vector2(4f, thumbH);
        }

        private static Sprite GetBottomFadeSprite()
        {
            if (cachedFadeSprite != null) return cachedFadeSprite;
            const int h = 28;
            Texture2D tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color paper = BattlePalette.Silk;
            for (int y = 0; y < h; y++)
            {
                // Texture y=0 is bottom (opaque paper), y=h-1 is top (transparent).
                float alpha = Mathf.Pow(1f - (float)y / (h - 1), 1.35f) * 0.96f;
                tex.SetPixel(0, y, new Color(paper.r, paper.g, paper.b, alpha));
            }
            tex.Apply();
            cachedFadeSprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f);
            return cachedFadeSprite;
        }

        private static int CountLeadingForbiddenPunctuation(Text text, string value, float width)
        {
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(width, 0f));
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            TextGenerator gen = text.cachedTextGeneratorForLayout;
            gen.Populate(value, settings);
            IList<UILineInfo> lines = gen.lines;
            int count = 0;
            for (int i = 1; i < lines.Count; i++)
            {
                int idx = lines[i].startCharIdx;
                if (idx >= 0 && idx < value.Length && ForbiddenLineStarts.IndexOf(value[idx]) >= 0)
                    count++;
            }
            return count;
        }

        // 在不改动正文字符串（确保既有逐字断言完全兼容）的前提下，微调栏宽避开中文标点落行首。
        private static float ResolveKinsokuWidth(Text text, string value, float baseWidth)
        {
            if (string.IsNullOrEmpty(value)) return baseWidth;
            int bestBad = CountLeadingForbiddenPunctuation(text, value, baseWidth);
            if (bestBad == 0) return baseWidth;
            float bestWidth = baseWidth;
            float[] deltas = { 14f, -14f, 24f, -28f, -42f, -56f, -70f, -84f, -98f };
            for (int i = 0; i < deltas.Length; i++)
            {
                float candidate = baseWidth + deltas[i];
                if (candidate < 720f || candidate > 1018f) continue;
                int bad = CountLeadingForbiddenPunctuation(text, value, candidate);
                if (bad < bestBad)
                {
                    bestBad = bad;
                    bestWidth = candidate;
                    if (bestBad == 0) break;
                }
            }
            return bestWidth;
        }

        private string ObjectStatus(StoryBookPage page)
        {
            if (string.IsNullOrEmpty(page.ObjectName)) return "";
            if (!page.ReplyUnlocked) return "旧事 · 待守成";
            string seal = "回信 · 已修复";
            if (page.Id == "finale")
            {
                StoryBookPage ending;
                seal = pageIndex.TryGetValue("ending", out ending) && ending.StateLabel == "终章"
                    ? "回信 · 已改图" : "回信 · 已封存";
            }
            if (!string.IsNullOrEmpty(page.PerfectBody)) seal += " · 加笔";
            return seal;
        }

        private static float MeasureHeight(Text text, float width)
        {
            text.rectTransform.sizeDelta = new Vector2(width, 100f);
            return Mathf.Ceil(text.preferredHeight) + 4f;
        }
    }
}
