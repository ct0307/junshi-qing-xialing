using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 仅用于名将录。简介按稳定的武将 ID 查找，不参与战斗、存档或成绩版本。
    [Serializable]
    public sealed class HeroBiographyCatalog
    {
        [Serializable]
        public sealed class Link
        {
            public string HeroId;
            public string Label;
        }

        [Serializable]
        public sealed class Entry
        {
            public string HeroId;
            public string Byline;
            public string Identity;
            public string Source;
            public string CareerSummary;
            public string Tip;
            public Link[] Links;
        }

        public Entry[] Entries;

        public static HeroBiographyCatalog Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("Game/hero-biographies");
            if (asset == null) return null;
            try { return JsonUtility.FromJson<HeroBiographyCatalog>(asset.text); }
            catch (ArgumentException e)
            {
                Debug.LogWarning("人物简介读取失败，保留战法页。" + e.Message);
                return null;
            }
        }
    }

    internal sealed class RosterBiographyView
    {
        private readonly Dictionary<string, HeroBiographyCatalog.Entry> entries = new Dictionary<string, HeroBiographyCatalog.Entry>();
        private readonly UiFactory ui;
        private readonly GameDatabase database;
        private readonly RectTransform intro;
        private readonly Image paper, related;
        private readonly Text byline, identity, source, careerSummary, tip;
        private readonly UiButton[] links = new UiButton[2];
        private readonly HeroDefinition[] targets = new HeroDefinition[2];
        private readonly Image[] portraits = new Image[2];
        private readonly Text[] names = new Text[2];
        private readonly Text[] labels = new Text[2];

        public RosterBiographyView(UiFactory ui, GameDatabase database, RectTransform panel, Transform stage, Action<HeroDefinition> visit)
        {
            this.ui = ui;
            this.database = database;
            HeroBiographyCatalog catalog = HeroBiographyCatalog.Load();
            if (catalog != null && catalog.Entries != null)
                foreach (var item in catalog.Entries)
                    if (item != null && !string.IsNullOrEmpty(item.HeroId)) entries[item.HeroId] = item;

            intro = ui.Rect(stage, "人物身份", 394, 114, 356, 206);
            byline = AppTheme.Label(ui, intro, "", 0, 0, 356, 42, 27, InkWash.Gold);
            AppTheme.Box(ui, intro, "小传金线", 0, 52, 356, 1, BattlePalette.Copper);
            identity = AppTheme.Label(ui, intro, "", 0, 63, 306, 140, 24, InkWash.Silk, TextAnchor.UpperLeft);

            paper = AppTheme.Box(ui, panel, "人物生涯", 36, 452, 774, 286, MetaRosterView.PaperCard);
            UiSkin.DrawRectBorder(ui, paper.rectTransform, "生涯金边", 0, 0, 774, 286, 1.2f, BattlePalette.Copper);
            Text headline = AppTheme.Title(ui, paper.transform, "生涯概括", 72, 10, 264, 44, 30, BattlePalette.Jade);
            source = AppTheme.Label(ui, paper.transform, "", 340, 12, 360, 40, 20, MetaRosterView.PaperMuted, TextAnchor.MiddleRight);
            careerSummary = AppTheme.Label(ui, paper.transform, "", 72, 60, 630, 124, 24, BattlePalette.Ink, TextAnchor.UpperLeft);
            AppTheme.Box(ui, paper.transform, "布阵分隔线", 72, 189, 630, 1, BattlePalette.Copper);
            Image mark = AppTheme.Box(ui, paper.transform, "布阵印", 72, 214, 76, 42, UiFactory.Hex("943F2B"));
            AppTheme.Label(ui, mark.transform, "布阵", 0, 0, 76, 42, 22, InkWash.Silk, TextAnchor.MiddleCenter);
            tip = AppTheme.Label(ui, paper.transform, "", 166, 195, 536, 80, 23, BattlePalette.Ink);
            byline.name = "小传名号";
            identity.name = "小传身份";
            headline.name = "小传标题";
            source.name = "小传出处";
            careerSummary.name = "小传生涯";
            tip.name = "小传布阵";

            related = AppTheme.Box(ui, panel, "相关人物", 36, 748, 774, 118, MetaRosterView.DeepInk);
            UiSkin.DrawRectBorder(ui, related.rectTransform, "人物金边", 0, 0, 774, 118, 1.5f, BattlePalette.Copper);
            AppTheme.Label(ui, related.transform, "相关人物", 24, 1, 236, 34, 22, InkWash.Gold);
            AppTheme.Label(ui, related.transform, "点击查看简介", 448, 1, 302, 34, 20, InkWash.Silk, TextAnchor.MiddleRight);
            for (int i = 0; i < links.Length; i++)
            {
                int index = i;
                UiButton button = AppTheme.Button(ui, related.transform, "", 18 + i * 374, 37, 364, 72, () =>
                {
                    if (targets[index] != null) visit(targets[index]);
                }, InkWash.Ink);
                button.Rect.name = "小传关联_" + i;
                UiSkin.ApplyButtonSkin(ui, button, UiSkin.BtnInk9Slice);
                button.Background.color = new Color(1, 1, 1, .01f);
                portraits[i] = ui.Box(button.Rect, "关联头像", 12, 6, 62, 62, Color.white, false);
                portraits[i].preserveAspect = true;
                names[i] = AppTheme.Title(ui, button.Rect, "", 84, 10, 108, 54, 26, InkWash.Silk);
                labels[i] = AppTheme.Label(ui, button.Rect, "", 194, 10, 130, 54, 22, InkWash.Gold, TextAnchor.MiddleRight);
                AppTheme.Label(ui, button.Rect, "›", 326, 8, 24, 54, 28, InkWash.Gold, TextAnchor.MiddleCenter);
                links[i] = button;
            }
        }

        public bool Show(HeroDefinition hero, bool requested)
        {
            HeroBiographyCatalog.Entry entry;
            bool available = entries.TryGetValue(hero.Id, out entry);
            bool visible = requested && available;
            intro.gameObject.SetActive(visible);
            paper.gameObject.SetActive(visible);
            related.gameObject.SetActive(visible);
            if (!visible) return available;
            byline.text = entry.Byline;
            identity.text = entry.Identity;
            source.text = entry.Source;
            careerSummary.text = entry.CareerSummary;
            tip.text = entry.Tip;
            for (int i = 0; i < links.Length; i++)
            {
                var link = entry.Links != null && i < entry.Links.Length ? entry.Links[i] : null;
                HeroDefinition target = link == null ? null : database.FindHero(link.HeroId);
                targets[i] = target;
                links[i].Rect.gameObject.SetActive(target != null);
                if (target == null) continue;
                names[i].text = target.Name;
                labels[i].text = link.Label;
                portraits[i].sprite = ui.LoadSprite(UiFactory.PortraitPath(target.Id)) ?? ui.LoadSprite(target.SpriteId);
            }
            return available;
        }
    }
}
