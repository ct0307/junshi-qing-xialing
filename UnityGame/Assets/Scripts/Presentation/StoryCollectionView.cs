using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 仅接收展示快照：未开逸闻的正文不传给阅读层。
    internal sealed class StoryCollectionRow
    {
        public readonly string Id, Hero, Title, Source, Body, Night;
        public readonly bool Unlocked;

        public StoryCollectionRow(string id, string hero, string title, string source, string body, bool unlocked, string night)
        {
            Id = id;
            Hero = hero;
            Title = title;
            Source = unlocked ? source : "";
            Body = unlocked ? body : "";
            Unlocked = unlocked;
            Night = night ?? "";
        }
    }

    internal sealed class StoryCollectionView
    {
        private const int PageSize = 8;
        private readonly IList<StoryCollectionRow> rows;
        private readonly RectTransform root;
        private readonly UiButton[] slots = new UiButton[PageSize];
        private readonly Text header, page, title, source, body;
        private readonly ScrollRect scroll;
        private readonly UiButton prev, next, anecdoteTab, nightTab;
        private bool showNight;
        private int current;
        private int directory;

        public static RectTransform Create(UiFactory ui, RectTransform parent, IList<StoryCollectionRow> rows,
            string heroId, Action close)
        {
            return new StoryCollectionView(ui, parent, rows, heroId, close).root;
        }

        private StoryCollectionView(UiFactory ui, RectTransform parent, IList<StoryCollectionRow> rows,
            string heroId, Action close)
        {
            this.rows = rows;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Id == heroId) { current = i; break; }
            directory = current / PageSize;
            root = ui.Rect(parent, "StoryCollectionOverlay", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, root, "StoryCollectionShade", 0, 0, 1920, 1080, new Color(.02f, .08f, .06f, .82f));
            shade.raycastTarget = true;
            StageBleed.Attach(shade, true);
            Image paper = AppTheme.Box(ui, root, "StoryCollectionPaper", 180, 88, 1560, 904, BattlePalette.Silk);
            paper.raycastTarget = true;
            UiSkin.DoubleFrame(ui, paper.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            Image panel = AppTheme.Box(ui, paper.transform, "StoryCollectionDirectory", 20, 20, 348, 864, InkWash.Ink);
            header = AppTheme.Title(ui, panel.transform, "", 22, 20, 300, 54, 29, InkWash.Silk);
            header.gameObject.name = "StoryCollectionCount";
            page = AppTheme.Label(ui, panel.transform, "", 111, 797, 126, 58, 20, InkWash.Gold, TextAnchor.MiddleCenter);
            for (int i = 0; i < PageSize; i++)
            {
                int slot = i;
                slots[i] = AppTheme.Button(ui, panel.transform, "", 20, 91 + 85 * i, 308, 73, () => Select(slot), InkWash.Ink, 24);
                slots[i].Label.color = InkWash.Silk;
            }
            prev = AppTheme.Button(ui, panel.transform, "上一页", 15, 797, 101, 58, () => Flip(-1), InkWash.Ink, 19);
            next = AppTheme.Button(ui, panel.transform, "下一页", 232, 797, 101, 58, () => Flip(1), InkWash.Ink, 19);
            prev.Label.color = next.Label.color = InkWash.Silk;
            var closeButton = AppTheme.Button(ui, paper.transform, "关闭", 1416, 24, 124, 74, close, InkWash.Ink, 26);
            closeButton.Rect.name = "StoryCollectionClose";
            closeButton.Label.color = InkWash.Silk;
            title = AppTheme.Title(ui, paper.transform, "", 401, 34, 980, 72, 39, BattlePalette.Ink);
            title.gameObject.name = "StoryCollectionTitle";
            source = AppTheme.Label(ui, paper.transform, "", 402, 112, 1000, 54, 24, BattlePalette.Copper);
            source.gameObject.name = "StoryCollectionSource";
            RectTransform viewport = ui.Rect(paper.transform, "StoryCollectionViewport", 400, 185, 1080, 630);
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.content = ui.Rect(viewport, "StoryCollectionContents", 0, 0, 1080, 630);
            body = AppTheme.Label(ui, scroll.content, "", 0, 0, 1000, 400, 30, BattlePalette.Ink, TextAnchor.UpperLeft);
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.2f;
            body.gameObject.name = "StoryCollectionBody";
            anecdoteTab = AppTheme.Button(ui, paper.transform, "名将逸闻", 401, 824, 215, 62,
                () => { showNight = false; Render(); }, InkWash.Ink, 23);
            anecdoteTab.Rect.name = "StoryCollectionAnecdoteTab";
            anecdoteTab.Label.color = InkWash.Silk;
            nightTab = AppTheme.Button(ui, paper.transform, "归津夜话", 635, 824, 215, 62,
                () => { showNight = true; Render(); }, InkWash.Ink, 23);
            nightTab.Rect.name = "StoryCollectionNightTab";
            nightTab.Label.color = InkWash.Silk;
            Render();
        }

        private void Select(int slot)
        {
            int target = directory * PageSize + slot;
            if (target >= rows.Count) return;
            current = target;
            Render();
        }

        private void Flip(int delta)
        {
            int target = directory + delta;
            if (target < 0 || target * PageSize >= rows.Count) return;
            directory = target;
            current = directory * PageSize;
            Render();
        }

        private void Render()
        {
            StoryCollectionRow active = rows[current];
            bool hasNight = !string.IsNullOrEmpty(active.Night);
            if (!hasNight) showNight = false;
            int unlocked = 0;
            foreach (StoryCollectionRow row in rows) if (row.Unlocked) unlocked++;
            header.text = showNight ? "归津夜话" : "名将逸闻  " + unlocked + " / " + rows.Count;
            int pages = (rows.Count + PageSize - 1) / PageSize;
            page.text = (directory + 1) + " / " + pages;
            prev.Button.interactable = directory > 0;
            next.Button.interactable = directory + 1 < pages;
            for (int i = 0; i < slots.Length; i++)
            {
                int index = directory * PageSize + i;
                UiButton slot = slots[i];
                slot.Rect.gameObject.SetActive(index < rows.Count);
                if (index >= rows.Count) continue;
                StoryCollectionRow row = rows[index];
                slot.Rect.name = "StoryCollectionHero_" + row.Id;
                slot.Label.text = showNight ? row.Hero : row.Hero + (row.Unlocked ? " · 可读" : " · 待出阵");
                slot.Background.color = current == index ? BattlePalette.Jade : InkWash.Ink;
            }
            anecdoteTab.Rect.gameObject.SetActive(hasNight);
            nightTab.Rect.gameObject.SetActive(hasNight);
            anecdoteTab.Background.color = showNight ? InkWash.Ink : BattlePalette.Jade;
            nightTab.Background.color = showNight ? BattlePalette.Jade : InkWash.Ink;
            title.text = active.Hero + " · " + (showNight ? "归津夜话" : active.Title);
            source.text = showNight ? "架空演绎" : active.Source;
            body.text = showNight ? active.Night : active.Unlocked ? active.Body : "让该武将出阵并完成一次战役结算，即可阅读。";
            body.rectTransform.sizeDelta = new Vector2(1000f, Mathf.Max(400f, body.preferredHeight + 12f));
            scroll.content.sizeDelta = new Vector2(1080f, Mathf.Max(630f, body.rectTransform.sizeDelta.y + 24f));
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
