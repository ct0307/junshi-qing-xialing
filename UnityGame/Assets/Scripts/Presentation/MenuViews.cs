using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed class MenuViews
    {
        public static bool SuppressFirstPlayAutoFill;
        private readonly GameFlow game;
        private readonly UiFactory ui;
        private readonly GameDatabase database;

        public MenuViews(GameFlow game, UiFactory ui, GameDatabase database)
        { this.game = game; this.ui = ui; this.database = database; }

        private string previewLevel;
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");

        // 仅在换图时短暂淡入，快速切换仍立即响应点按。
        private static void Reveal(Image image, Sprite sprite)
        {
            if (image.sprite == sprite) return;
            image.sprite = sprite;
            if (!Application.isPlaying) return;
            image.CrossFadeAlpha(.38f, 0, true);
            image.CrossFadeAlpha(1, .16f, true);
        }

        private UiButton Primary(Transform root, string label, float x, float y, float w, float h, System.Action action, int size)
        {
            UiButton button = AppTheme.Button(ui, root, label, x, y, w, h, action, BattlePalette.Danger, size);
            BattleTypography.Display(button.Label, size);
            if (button.Rect.Find("器物漆金面") == null)
            {
                Image shade = AppTheme.Box(ui, button.Rect, "朱砂渐染", 4, 4, w - 8, h - 8, new Color(.25f,.035f,.015f,.46f));
                shade.gameObject.AddComponent<InkWash>();
                shade.transform.SetSiblingIndex(0);
                UiSkin.DrawRectBorder(ui, button.Rect, "描金", 6, 6, w - 12, h - 12, 1, InkWash.Gold);
            }
            if (button.Label.GetComponent<Shadow>() == null)
                button.Label.gameObject.AddComponent<Shadow>().effectColor = new Color(.18f, .04f, .02f, .8f);
            return button;
        }

        private Text Header(Transform root, string title, string subtitle, System.Action back, bool landscape = false)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "绘卷底色", 0, 0, 1920, 1080,
                landscape ? new Color(.91f, .87f, .73f, .8f) : new Color(.024f,.087f,.091f,.90f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, landscape ? 222 : 580, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);
            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, back, InkWash.Glass, 26);
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);
            Text heading = AppTheme.Title(ui, root, title, 232, 18, 540, 80, 44, InkWash.Silk);
            float subtitleX = 280 + heading.preferredWidth;
            return AppTheme.Label(ui, root, subtitle, subtitleX, 35, 1870 - subtitleX, 48, 23, InkWash.Gold);
        }

        // 独立启动封面页（纯净仪式感，零 HUD 干扰，点击主按钮进入「军师帅帐」主大厅）
        public void Title(RectTransform root)
        {
            UiSkin.Panorama(ui, root, "封面", "Game/MobileB2/war-room");
            Transform right = StageShift.Create(ui, root, "封面题字", false).transform;
            ui.Picture(right, "Game/MobileB2/title", 882, 218, 966, 322).name = "封面金题";
            Text subtitle = AppTheme.Title(ui, right, "三 国 名 将　 ·　 布 阵 守 城", 915, 558, 900, 70, 38, InkWash.Silk, TextAnchor.MiddleCenter);
            Outline edge = subtitle.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(.02f, .08f, .08f, .95f);
            edge.effectDistance = new Vector2(2, -2);
            UiButton enter = AppTheme.Button(ui, right, "踏 入 沙 盘", 1085, 732, 560, 132, game.ShowMainMenu, BattlePalette.Danger, 42);
            enter.Rect.name = "启动进入大厅";
            UiSkin.ApplyButtonSkin(ui, enter, UiSkin.BtnCrimson9Slice, 1.0f);
            enter.Background.color = new Color(1f, 1f, 1f, .01f);
            BattleTypography.Display(enter.Label, 42);
            enter.Label.color = InkWash.Silk;
            enter.Label.gameObject.AddComponent<Shadow>().effectColor = new Color(.18f, .04f, .02f, .85f);
            UiFactory.ExpandHitArea(enter.Background, 14);
            UiPulseEffect.Attach(enter.Rect.gameObject, 0.990f, 1.014f, 2.0f);

            UiButton audio = ui.Button(right, "", 1780, 38, 84, 84, game.ShowAudioSettings, Color.clear);
            audio.Rect.name = "声音设置";
            BattleTypography.Flat(audio.Background);
            UiFactory.ExpandHitArea(audio.Background, 14);
            ui.Circle(audio.Rect, "声音底", 2, 2, 80, 80, InkWash.Glass);
            UiSkin.Icon(ui, audio.Rect, UiSkin.IconAudioPath, 22, 22, 40, InkWash.Silk, "音量图标");
        }

        // 旧版单页主菜单（供未启用 Meta 外循环的历史配置兼容复用，保证既有验收测试零破坏）
        public void Main(RectTransform root)
        {
            UiSkin.PageBackdrop(ui, root, true);
            InkWash.Cover(ui, root);
            InkWash.Fade(ui, root, "山脚墨韵", 840, 1920, 305, false, true);
            Transform left = StageShift.Create(ui, root, "题字", true).transform;
            Transform right = StageShift.Create(ui, root, "雄关", false).transform;
            UiSkin.SealBadge(ui, left, "题签", "令", 92, 144, 82, 98, BattlePalette.Danger, 48);
            AppTheme.Label(ui, left, "三国名将 · 布阵守城", 194, 164, 600, 52, 32, InkWash.Gold);
            Text title = AppTheme.Title(ui, left, "军师请下令", 92, 240, 780, 164, 116, InkWash.Silk);
            title.gameObject.AddComponent<Shadow>().effectColor = DeepInk;
            AppTheme.Box(ui, left, "题字铜线", 100, 418, 580, 2, BattlePalette.Copper);
            AppTheme.Label(ui, left, "军师一声令，名将守山河。\n遣十位名将布阵，借山势阻敌，守住五处关山。",
                102, 450, 736, 128, 30, InkWash.Silk, TextAnchor.UpperLeft);
            DrawAttributePill(left, "五处关山", 102, 584, 138, 44, InkWash.Glass, InkWash.Jade);
            string heroBadge = database.Heroes.Count == 44 ? "四十四名将" : database.Heroes.Count == 25 ? "廿五名将" : database.Heroes.Count + "名将";
            float heroBadgeW = heroBadge.Length >= 5 ? 160f : 138f;
            DrawAttributePill(left, heroBadge, 256, 584, heroBadgeW, 44, InkWash.Glass, InkWash.Jade);
            DrawAttributePill(left, "离线单机", 256 + heroBadgeW + 16, 584, 138, 44, InkWash.Glass, InkWash.Jade);
            UiButton start = Primary(left, "开始推演  ›", 102, 686, 466, 106, game.ShowLevels, 40);
            UiFactory.ExpandHitArea(start.Background, 12);
            UiPulseEffect.Attach(start.Rect.gameObject, 0.992f, 1.012f, 2.2f);
            AppTheme.Label(ui, left, "每局最多十将 · 同关敌将不可选 · 纪录本机保存", 102, 820, 670, 40, 21, InkWash.Gold);

            string[] ids = { "guan_yu", "zhao_yun", "zhuge_liang" };
            for (int i = 0; i < ids.Length; i++)
            {
                HeroDefinition hero = database.FindHero(ids[i]);
                if (hero == null) continue;
                float x = 670 + i * 315;
                float y = i == 1 ? 480 : 558;
                ui.Circle(right, "主菜单接地阴影_" + hero.Id, x + 90, y + 420, 284, 42, new Color(.05f, .12f, .09f, .26f));
                ui.Picture(right, hero.SpriteId, x, y, 470, 470);
            }
            UiButton audio = ui.Button(right, "", 1780, 38, 84, 84, game.ShowAudioSettings, Color.clear);
            audio.Rect.name = "声音设置";
            BattleTypography.Flat(audio.Background);
            UiFactory.ExpandHitArea(audio.Background, 14);
            ui.Circle(audio.Rect, "声音底", 2, 2, 80, 80, InkWash.Glass);
            UiSkin.Icon(ui, audio.Rect, UiSkin.IconAudioPath, 22, 22, 40, InkWash.Silk, "音量图标");
        }

        private void MobileAtlas(RectTransform root)
        {
            string mode = game.Meta.DoctrineEnabled ? "军略 " + game.Meta.TotalDoctrineLevel + " 级" : "净阵挑战";
            Header(root, "山河舆图", "五处关山　·　" + mode, game.ShowMainMenu);
            for (int i = 0; i < game.CampaignLevels.Count; i++)
            {
                LevelDefinition level = game.CampaignLevels[i];
                bool cleared = game.Progress.IsCleared(level.Id);
                float x = 48 + i * 370;
                var tile = ui.Button(root, "", x, 175, 344, 660, () => game.BeginRecommended(level), DeepInk);
                tile.Rect.name = "关山_" + level.Id;
                var art = ui.Rect(tile.Rect, "关山画面", 4, 4, 336, 450);
                art.gameObject.AddComponent<RectMask2D>();
                var map = ui.Picture(art, level.MapResource, -244, 0, 824, 450);
                map.preserveAspect = false;
                map.color = new Color(.75f, .76f, .63f);
                var hero = database.FindHero(level.BossHeroIds[0]);
                if (hero != null) ui.Picture(art, hero.SpriteId, -62, 28, 460, 460);
                InkWash.Fade(ui, art, "山色", 260, 336, 190, false, false);
                var flag = ui.Box(tile.Rect, "关旗", 20, 4, 64, 90, cleared ? BattlePalette.Jade : BattlePalette.Danger, false);
                AppTheme.Title(ui, flag.transform, cleared ? "捷" : (i + 1).ToString(), 0, 0, 64, 90, 36, InkWash.Silk, TextAnchor.MiddleCenter);
                AppTheme.Title(ui, tile.Rect, level.Name, 8, 462, 328, 68, 38, InkWash.Gold, TextAnchor.MiddleCenter);
                AppTheme.Label(ui, tile.Rect, level.Waves.Count + " 波　·　" + level.BossHeroIds.Count + " 将", 8, 534, 328, 45, 25, InkWash.Silk, TextAnchor.MiddleCenter);
                AppTheme.Label(ui, tile.Rect, BossNames(level), 8, 585, 328, 48, 22, InkWash.Silk, TextAnchor.MiddleCenter);
                UiSkin.DrawRectBorder(ui, tile.Rect, "关山金边", 0, 0, 344, 660, 3, BattlePalette.Copper);
                var intel = AppTheme.Button(ui, root, "战役情报", x, 858, 344, 108, () => game.ShowIntel(level), InkWash.Glass, 28);
                intel.Label.color = InkWash.Gold;
            }
            AppTheme.Label(ui, root, "点关山画卷进入推荐阵，点战役情报查看路线和敌将。", 48, 980, 1824, 76, 25, InkWash.Silk, TextAnchor.MiddleCenter);
        }

        public void Levels(RectTransform root)
        {
            if (game.Meta.MetaEnabled) { MobileAtlas(root); return; }
            Header(root, "山河舆图 · 选择战役", "点选关隘查看战况，五处关山均可挑战", game.ShowMainMenu, true);
            IList<LevelDefinition> levels = game.CampaignLevels;
            if (levels.Count == 0) return;
            Image[] seals = new Image[levels.Count];
            Image[] captions = new Image[levels.Count];
            int selectedIndex = 0;
            Vector2 previous = Vector2.zero;
            RectTransform panel = ui.Rect(root, "战役预览", 1194, 155, 680, 864);
            AppTheme.Box(ui, panel, "军报底", 0, 0, 680, 864, DeepInk);
            Image map = AppTheme.Box(ui, panel, "战役地形", 0, 0, 680, 383, Color.white);
            InkWash.Fade(ui, panel, "地形墨韵", 148, 680, 236, false, false);
            Text number = AppTheme.Label(ui, panel, "", 32, 258, 600, 38, 23, InkWash.Gold);
            Text name = AppTheme.Title(ui, panel, "", 30, 292, 600, 82, 50, InkWash.Silk);
            Text sub = AppTheme.Label(ui, panel, "", 32, 404, 616, 48, 28, InkWash.Silk);
            Text bosses = AppTheme.Label(ui, panel, "", 32, 464, 616, 48, 25, InkWash.Alert);
            AppTheme.Box(ui, panel, "军报分隔", 32, 538, 616, 1, BattlePalette.Copper);
            string[] headings = { "竞速最快", "城防最佳", "进攻规模", "布阵地形" };
            Text[] values = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                float x = 32 + i % 2 * 318, y = 554 + i / 2 * 88;
                AppTheme.Label(ui, panel, headings[i], x, y, 290, 34, 21, InkWash.Gold);
                values[i] = AppTheme.Label(ui, panel, "", x, y + 33, 290, 46, 29, InkWash.Silk);
            }
            values[0].name = "关卡最快";
            values[1].name = "关卡城防最佳";
            UiButton go = Primary(panel, "查看敌情  ›", 30, 746, 620, 90,
                () => game.ShowIntel(levels[selectedIndex]), 34);
            go.Rect.name = "战役查看敌情";
            UiSkin.DrawRectBorder(ui, panel, "军报铜边", 0, 0, 680, 864, 2, BattlePalette.Copper);
            System.Action<int> preview = index =>
            {
                selectedIndex = index;
                LevelDefinition level = levels[index];
                previewLevel = level.Id;
                for (int i = 0; i < levels.Count; i++)
                {
                    captions[i].color = i == index ? BattlePalette.Danger : InkWash.Ink;
                    seals[i].color = i == index ? InkWash.Gold : BattlePalette.Copper;
                }
                Reveal(map, ui.LoadSprite(level.MapResource));
                number.text = "第 " + (index + 1) + " 关" + (level.Id == "huangjin" ? "  ·  推荐首战" : "");
                name.text = level.Name;
                sub.text = level.Subtitle;
                bosses.text = "敌将   " + BossNames(level);
                bool cleared = game.Progress.IsCleared(level.Id);
                bool metaActive = game.IsMetaBonusActiveForBattle();
                RaceRecord race = game.Progress.GetRaceRecord(level.Id, BattleSession.ResolveRuleVersion(level, true, metaActive));
                values[0].text = race == null ? "—" : BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0);
                int bestCastle = game.Progress.GetBestCastle(level.Id);
                values[1].text = !cleared ? "尚未通关" : (bestCastle > level.CastleMaxHealth ? bestCastle + "（基础 " + level.CastleMaxHealth + "）" : bestCastle + " / " + level.CastleMaxHealth);
                values[2].text = level.Waves.Count + " 波敌军";
                string terrainStr = DeploymentRules.Active(level) ? "区域自由布阵" : level.Slots.Count + " 处玉石阵台";
                if (database.Meta != null && database.Meta.Enabled && game.Meta != null)
                {
                    if (!game.Meta.DoctrineEnabled) terrainStr += " · 净阵";
                    else terrainStr += metaActive ? (" · 军略Lv." + game.Meta.TotalDoctrineLevel) : " · 净阵(0级)";
                }
                values[3].text = terrainStr;
                go.Label.text = cleared ? "再战推演  ›" : "查看敌情  ›";
            };

            RectTransform roads = ui.Rect(root, "行军路线", 0, 0, 1160, 1080);
            float[] heights = { 668, 464, 308, 654, 354 };
            for (int i = 0; i < levels.Count; i++)
            {
                int index = i;
                LevelDefinition level = levels[i];
                if (level.Id == previewLevel) selectedIndex = i;
                Vector2 pos = new Vector2(144 + i * 909f / Mathf.Max(1, levels.Count - 1), heights[i % heights.Length]);
                if (i > 0)
                {
                    bool passed = game.Progress.IsCleared(levels[i - 1].Id);
                    Vector2 dir = (pos - previous).normalized;
                    float length = Vector2.Distance(previous, pos) - 76;
                    for (float d = 76; d < length; d += 36)
                        ui.Line(roads, previous + dir * d, previous + dir * Mathf.Min(length, d + 21),
                            passed ? BattlePalette.Danger : BattlePalette.Copper, 8);
                }
                previous = pos;
                UiButton node = ui.Button(root, "", pos.x - 96, pos.y - 76, 192, 218, () => preview(index), Color.clear);
                node.Rect.name = "战役卡_" + level.Id;
                BattleTypography.Flat(node.Background);
                seals[i] = ui.Circle(node.Rect, "关隘金边", 20, 0, 152, 152, InkWash.Gold);
                seals[i].gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -6);
                Image mask = ui.Circle(node.Rect, "关隘圆窗", 26, 6, 140, 140, Color.white);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                ui.Picture(mask.transform, level.MapResource, -55, 0, 250, 140);
                captions[i] = AppTheme.Box(ui, node.Rect, "关隘名签", 4, 158, 184, 58, InkWash.Ink);
                AppTheme.Title(ui, node.Rect, level.Name, 4, 158, 184, 58, 28, InkWash.Silk, TextAnchor.MiddleCenter);
                if (game.Progress.IsCleared(level.Id))
                    UiSkin.SealBadge(ui, node.Rect, "已通关印章", "已通", 120, -10, 76, 48, BattlePalette.Danger, 22);
            }
            preview(selectedIndex);
            AppTheme.Label(ui, root, "守住城寨并击退全部敌将，即可留下本机关卡竞速纪录。", 64, 948, 1080, 58, 24, InkWash.Ink);
        }

        public void Intel(RectTransform root, LevelDefinition level)
        {
            previewLevel = level.Id;
            Text subtitle = Header(root, level.Name + " · 敌将情报", level.Subtitle, game.ShowLevels);
            StoryCatalog story = game.StoryContent;
            const float storyIntelX = 1650f;
            float subtitleX = subtitle.rectTransform.anchoredPosition.x;
            if (game.StoryEnabled && story != null && story.HasChapter(level.Id)
                && (!story.PreviewOnly || StoryProgress.IsPreviewLevel(level.Id))
                && subtitleX + subtitle.preferredWidth <= storyIntelX - 24f)
            {
                Vector2 size = subtitle.rectTransform.sizeDelta;
                size.x = storyIntelX - 24f - subtitleX;
                subtitle.rectTransform.sizeDelta = size;
                UiButton oldStory = AppTheme.Button(ui, root, "关前旧事", storyIntelX, 25, 218, 68,
                    () => game.TryOpenStory(level.Id, false), InkWash.Glass, 25);
                oldStory.Rect.name = "StoryIntel";
                oldStory.Label.color = InkWash.Silk;
                UiFactory.ExpandHitArea(oldStory.Background, 8);
            }
            Image map = ui.Picture(root, level.MapResource, 44, 164, 1088, 612);
            map.name = "地形预览";
            BuildTacticalMapOverlay(map.transform, level, 0, 0, 1088, 612);
            UiSkin.DrawRectBorder(ui, map.rectTransform, "地图边", 0, 0, 1088, 612, 2, BattlePalette.Copper);
            AppTheme.Label(ui, root, level.Theme + "   ·   " + level.Routes.Count + " 条敌军路线   ·   " +
                (DeploymentRules.Active(level) ? "区域自由布阵" : level.Slots.Count + " 处玉石阵台"),
                48, 796, 1080, 56, 28, InkWash.Gold);
            string tactic = level.Stratagem != null && level.Stratagem.Enabled
                ? "军令 · " + level.Stratagem.Name + "    " + level.Stratagem.Description
                : level.Story;
            AppTheme.Label(ui, root, tactic, 48, 866, 1076, 86, 25, InkWash.Silk);
            RaceRecord race = game.Progress.GetRaceRecord(level.Id, BattleSession.ResolveRuleVersion(level, true, game.IsMetaBonusActiveForBattle()));
            AppTheme.Label(ui, root, "竞速最快   " + (race == null ? "—  守城成功并击退全部敌将后建立" :
                BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0)), 48, 976, 1076, 52, 23, InkWash.Jade);

            int count = Mathf.Max(1, level.BossHeroIds.Count);
            float row = 612f / count;
            for (int i = 0; i < level.BossHeroIds.Count; i++)
            {
                string id = level.BossHeroIds[i];
                HeroDefinition hero = database.FindHero(id);
                EnemyDefinition enemy = database.Enemies.Find(e => e.IsBoss && e.CharacterId == id);
                float h = row - (count > 1 ? 12 : 0);
                Image card = AppTheme.Box(ui, root, "敌将情报", 1160, 164 + i * row, 716, h, InkWash.Ink);
                // 极淡暗赤顶部氛围与左侧朱砂竖饰条
                AppTheme.Box(ui, card.transform, "敌将顶渐层1", 4, 2, 710, Mathf.Min(72f, h * .28f), new Color(.42f, .09f, .07f, .18f), false);
                AppTheme.Box(ui, card.transform, "敌将顶渐层2", 4, Mathf.Min(72f, h * .28f), 710, Mathf.Min(42f, h * .16f), new Color(.42f, .09f, .07f, .07f), false);
                AppTheme.Box(ui, card.transform, "敌将朱砂竖条", 0, 0, 4, h, BattlePalette.Danger, false);
                UiSkin.DrawRectBorder(ui, card.rectTransform, "军报边", 0, 0, 716, h, 1.5f, BattlePalette.Copper);
                float size = Mathf.Min(244, h - 32);
                if (count == 1)
                {
                    AppTheme.Title(ui, card.transform, "本关敌将", 32, 44, 600, 72, 36, InkWash.Gold);
                    AppTheme.Box(ui, card.transform, "敌将分隔", 32, 136, 652, 1, BattlePalette.Copper);
                    AppTheme.Label(ui, card.transform, "守城要诀    " + level.Story, 32, 456, 652, 118, 22, InkWash.Jade);
                }
                float x = 36 + size, y = (h - 168) / 2;
                ui.Picture(card.transform, UiFactory.PortraitPath(id), 16, (h - size) / 2, size, size);
                AppTheme.Title(ui, card.transform, hero == null ? id : hero.Name, x, y, 156, 56, 38, InkWash.Silk);
                if (enemy != null)
                {
                    DrawAttributePill(card.transform, FormatBossActualHealth(level, enemy), x + 144, y + 9, 255, 40, new Color(.06f, .13f, .13f, .96f), InkWash.Gold);
                    DrawAttributePill(card.transform, "抵城 -" + enemy.CastleDamage + "防", x, y + 64, 132, 38,
                        new Color(.45f,.16f,.1f,.68f), InkWash.Silk);
                    string skillIconPath = BossSkillIconPath(enemy.Skill);
                    Sprite skillSprite = ui.LoadSprite(skillIconPath);
                    float skillTextX = x;
                    if (skillSprite != null)
                    {
                        Image sBg = AppTheme.Box(ui, card.transform, "敌将技微标底", x, y + 114, 24, 24, new Color(.11f, .18f, .18f, .92f), false);
                        UiSkin.DrawRectBorder(ui, sBg.rectTransform, "微标边", 0, 0, 24, 24, 1f, new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .45f));
                        Image sIcon = ui.Box(sBg.transform, "敌将技微标", 2, 2, 20, 20, Color.white, false);
                        sIcon.sprite = skillSprite;
                        sIcon.preserveAspect = true;
                        sIcon.raycastTarget = false;
                        skillTextX = x + 32f;
                    }
                    AppTheme.Label(ui, card.transform, BossSkill(enemy.Skill), skillTextX, y + 112, 700 - skillTextX, 76, 21, InkWash.Silk, TextAnchor.UpperLeft);
                }
            }
            MetaBattleBonus intelBonus = game.Meta != null ? game.Meta.BuildBattleBonus() : null;
            int effInitGold = level.InitialGold + (intelBonus != null && intelBonus.IsActive ? intelBonus.BonusInitialGold : 0);
            int effCastleMax = level.CastleMaxHealth + (intelBonus != null && intelBonus.IsActive ? intelBonus.BonusCastleHealth : 0);
            Image supply = AppTheme.Box(ui, root, "本关军备卡", 1160, 798, 716, 126, InkWash.Ink);
            UiSkin.Icon(ui, supply.transform, UiSkin.IconGoldPath, 22, 22, 32, InkWash.Gold, "军备军饷图");
            AppTheme.Label(ui, supply.transform, "初始军饷 " + effInitGold + "  ·  每进军秒 +" + level.IncomePerSecond,
                64, 14, 406, 48, 24, InkWash.Gold);
            UiSkin.Icon(ui, supply.transform, UiSkin.IconCastlePath, 464, 22, 32, InkWash.Jade, "军备城防图");
            AppTheme.Label(ui, supply.transform, "城防上限 " + effCastleMax, 506, 14, 200, 48, 24, InkWash.Silk);
            AppTheme.Label(ui, supply.transform, "本关敌将不可入阵，守完 " + level.Waves.Count + " 波且城防仍存即通关。", 24, 68, 668, 40, 22, InkWash.Silk);
            UiButton go = Primary(root, "前往选将  ›", 1160, 950, 716, 90, () => game.ShowRoster(level), 34);
            string hudCrimson = ui.LoadSprite(UiSkin.HudBtnCrimson9Slice) != null ? UiSkin.HudBtnCrimson9Slice : UiSkin.BtnCrimson9Slice;
            UiSkin.ApplyButtonSkin(ui, go, hudCrimson, 1.25f);
            UiFactory.ExpandHitArea(go.Background, 10);
        }

        private void DrawAttributePill(Transform parent, string text, float x, float y, float w, float h, Color bg, Color fg)
        {
            Image pill = AppTheme.Box(ui, parent, "属性胶囊", x, y, w, h, bg);
            UiSkin.DrawRectBorder(ui, pill.rectTransform, "胶囊边", 0, 0, w, h, 1f,
                new Color(fg.r, fg.g, fg.b, .35f));
            AppTheme.Label(ui, pill.transform, text, 6, 0, w - 12, h, 20, fg, TextAnchor.MiddleCenter);
        }

        private void BuildTacticalMapOverlay(Transform mapParent, LevelDefinition level, float x0, float y0, float w, float h)
        {
            if (level == null || level.Routes == null || level.Routes.Count == 0) return;
            RectTransform layer = ui.Rect(mapParent, "战术路线标注", x0, y0, w, h);
            float sx = w / 1920f;
            float sy = h / 1080f;
            Color routeCol = new Color(BattlePalette.Danger.r, BattlePalette.Danger.g, BattlePalette.Danger.b, .82f);
            List<Vector2> castleGoals = new List<Vector2>();

            for (int r = 0; r < level.Routes.Count; r++)
            {
                RouteDefinition route = level.Routes[r];
                if (route == null || route.Points == null || route.Points.Count < 2) continue;

                // 沿路线采样绘制清晰虚线段与方向箭头。
                for (int p = 0; p < route.Points.Count - 1; p++)
                {
                    Vector2 a = new Vector2(route.Points[p].X * sx, route.Points[p].Y * sy);
                    Vector2 b = new Vector2(route.Points[p + 1].X * sx, route.Points[p + 1].Y * sy);
                    float segLen = Vector2.Distance(a, b);
                    if (segLen < 4f) continue;
                    Vector2 dir = (b - a) / segLen;
                    float cursor = 0f;
                    while (cursor < segLen)
                    {
                        float dashEnd = Mathf.Min(segLen, cursor + 16f);
                        if (dashEnd - cursor >= 4f)
                            ui.Line(layer, a + dir * cursor, a + dir * dashEnd, routeCol, 3.5f);
                        cursor += 28f;
                    }
                    // 在较长路段中点补画方向双翼箭头。
                    if (segLen >= 72f)
                    {
                        Vector2 mid = (a + b) * .5f;
                        Vector2 perp = new Vector2(-dir.y, dir.x);
                        ui.Line(layer, mid, mid - dir * 13f + perp * 7f, routeCol, 3f);
                        ui.Line(layer, mid, mid - dir * 13f - perp * 7f, routeCol, 3f);
                    }
                }

                // 出兵口朱砂旗标。
                Point2 startPt = route.Points[0];
                Vector2 startPos = new Vector2(
                    Mathf.Clamp(startPt.X * sx, 22f, w - 22f),
                    Mathf.Clamp(startPt.Y * sy, 22f, h - 22f));
                Image spawn = ui.Circle(layer, "出兵口_" + r, startPos.x - 18f, startPos.y - 18f, 36f, 36f, BattlePalette.Danger);
                ui.Border(spawn, BattlePalette.Silk, 1.5f);
                AppTheme.Label(ui, spawn.transform, "敌", 0, 0, 36, 36, 18, BattlePalette.Silk, TextAnchor.MiddleCenter);

                Point2 endPt = route.Points[route.Points.Count - 1];
                Vector2 endPos = new Vector2(
                    Mathf.Clamp(endPt.X * sx, 26f, w - 26f),
                    Mathf.Clamp(endPt.Y * sy, 26f, h - 26f));
                bool duplicateGoal = false;
                for (int g = 0; g < castleGoals.Count; g++)
                    if (Vector2.Distance(castleGoals[g], endPos) < 36f) { duplicateGoal = true; break; }
                if (!duplicateGoal) castleGoals.Add(endPos);
            }

            // 终点城门标记。
            for (int g = 0; g < castleGoals.Count; g++)
            {
                Vector2 goal = castleGoals[g];
                Image gate = ui.Circle(layer, "城门标_" + g, goal.x - 22f, goal.y - 22f, 44f, 44f, BattlePalette.Jade);
                ui.Border(gate, BattlePalette.CopperInner, 2f);
                AppTheme.Label(ui, gate.transform, "城", 0, 0, 44, 44, 21, BattlePalette.Silk, TextAnchor.MiddleCenter);
            }
        }

        private void RosterFilterSkin(UiButton button, bool active)
        {
            // 筛选和阶数都使用真实皮肤切换，不能只改变被九宫格遮住的底色。
            Image face = UiSkin.ApplyButtonSkin(ui, button, active ? UiSkin.BtnMist9Slice : UiSkin.BtnInk9Slice);
            if (face != null) button.Button.targetGraphic = face;
            else button.Background.color = active ? InkWash.Gold : DeepInk;
            button.Label.color = active ? DeepInk : InkWash.Silk;
        }

        public void Roster(RectTransform root, LevelDefinition level, IList<string> previousRoster = null)
        {
            Header(root, "战前选将", "点将牌看详情，点右上角圆钮编入或移出阵容   ·   每局最多十将", () => game.ShowIntel(level));
            List<string> selected = new List<string>();
            bool autoFilledFirstPlay = false;
            if (previousRoster != null)
            {
                foreach (string id in previousRoster)
                    if (selected.Count < 10 && !selected.Contains(id) && database.FindHero(id) != null && !level.BossHeroIds.Contains(id)) selected.Add(id);
            }
            else if (!SuppressFirstPlayAutoFill && level.Id == "huangjin" && level.Stratagem != null && level.Stratagem.Enabled && !game.Progress.IsCleared("huangjin"))
            {
                foreach (string id in level.RecommendedRoster)
                    if (selected.Count < 10 && !selected.Contains(id) && database.FindHero(id) != null && !level.BossHeroIds.Contains(id)) selected.Add(id);
                autoFilledFirstPlay = selected.Count > 0;
            }

            Dictionary<string, UiButton> cards = new Dictionary<string, UiButton>();
            Dictionary<string, Text> states = new Dictionary<string, Text>();
            Dictionary<string, Text> names = new Dictionary<string, Text>();
            Dictionary<string, Image> frames = new Dictionary<string, Image>();
            Sprite enrolledTile = ui.LoadSprite(UiSkin.HeroTileActivePath);
            Sprite plainTile = ui.LoadSprite(UiSkin.HeroTileBgPath);
            Dictionary<string, UiButton> choices = new Dictionary<string, UiButton>();
            Dictionary<string, Image> choiceCircles = new Dictionary<string, Image>();
            Dictionary<string, Image> portraits = new Dictionary<string, Image>();
            Dictionary<string, GameObject> forbiddenFrames = new Dictionary<string, GameObject>();
            Dictionary<string, Outline> focuses = new Dictionary<string, Outline>();
            Dictionary<int, UiButton> tiers = new Dictionary<int, UiButton>();
            Dictionary<string, UiButton> filterButtons = new Dictionary<string, UiButton>();
            Dictionary<string, Image> synergyPills = new Dictionary<string, Image>();
            Dictionary<string, Text> synergyTexts = new Dictionary<string, Text>();

            string activeFilter = "all";
            string[] roles = { "全部定位", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" };
            int roleIndex = 0;

            Image overviewPanel = AppTheme.Box(ui, root, "出阵概览纸面", 1350, 146, 526, 780, BattlePalette.Silk);
            AppTheme.Box(ui, overviewPanel.transform, "出阵概览墨顶", 0, 0, 526, 220, InkWash.Ink);
            UiSkin.DrawRectBorder(ui, overviewPanel.rectTransform, "将传边", 0, 0, 526, 780, 2, BattlePalette.Copper);
            Image inspectedPortrait = AppTheme.Box(ui, root, "当前武将", 1366, 164, 180, 180, Color.white);
            inspectedPortrait.preserveAspect = true;
            Text heroName = AppTheme.Title(ui, root, "", 1570, 164, 292, 72, 42, InkWash.Silk);
            Text identity = AppTheme.Label(ui, root, "", 1572, 230, 296, 44, 23, InkWash.Gold);

            // 队列独立于筛选结果，点头像可以跨阵营回看已选名将。
            AppTheme.Box(ui, root, "出阵队列", 48, 846, 1274, 194, DeepInk);
            Text count = AppTheme.Label(ui, root, "", 60, 850, 240, 52, 30, InkWash.Gold);
            Text hint = AppTheme.Label(ui, root, autoFilledFirstPlay ? "已带入黄巾推荐阵容，可直接出阵。" : "已选武将将按下方顺序出阵。",
                312, 852, 980, 48, 23, InkWash.Silk);
            Image[] lineup = new Image[10];
            Text[] lineupNames = new Text[10];
            RectTransform synergyBar = ui.Rect(root, "名单军势徽章栏", 60, 770, 1260, 64);
            string[] factionKeys = { "wei", "shu", "wu", "qun" };
            for (int f = 0; f < factionKeys.Length; f++)
            {
                string fk = factionKeys[f];
                Image pill = AppTheme.Box(ui, synergyBar, "军势预览_" + fk, f * 162, 6, 144, 48, InkWash.Ink);
                synergyPills[fk] = pill;
                synergyTexts[fk] = AppTheme.Label(ui, pill.transform, "", 4, 0, 136, 48, 22, InkWash.Silk, TextAnchor.MiddleCenter);
            }
            Text armyPreview = AppTheme.Label(ui, root, "", 722, 772, 600, 58, 19, InkWash.Jade);
            armyPreview.gameObject.name = "名单军势预览";

            AppTheme.Box(ui, root, "选将详情底", 1356, 372, 514, 548, BattlePalette.Silk);
            RectTransform detailViewport = ui.Rect(root, "选将详情视口", 1360, 376, 506, 494);
            Image detailHitSurface = detailViewport.gameObject.AddComponent<Image>();
            detailHitSurface.color = new Color(1, 1, 1, 0);
            detailHitSurface.raycastTarget = true;
            detailViewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect detailScroll = detailViewport.gameObject.AddComponent<ScrollRect>();
            detailScroll.viewport = detailViewport;
            detailScroll.horizontal = false;
            detailScroll.vertical = true;
            detailScroll.movementType = ScrollRect.MovementType.Clamped;
            detailScroll.scrollSensitivity = 36;
            RectTransform detailContent = ui.Rect(detailViewport, "选将详情内容", 0, 0, 506, 840);
            detailScroll.content = detailContent;
            Text detail = RosterText(detailContent, "选将详情", 24, BattlePalette.Ink);
            Text feature = RosterText(detailContent, "选将特点", 22, BattlePalette.Ink);
            Text metrics = RosterText(detailContent, "选将数值", 21, BattlePalette.Ink);
            Text damageNote = RosterText(detailContent, "选将数值口径", 17, BattlePalette.Muted);
            Text strength = RosterText(detailContent, "选将优点", 21, BattlePalette.Jade);
            Text limitation = RosterText(detailContent, "选将局限", 21, BattlePalette.Danger);
            Text useCase = RosterText(detailContent, "选将适合", 21, BattlePalette.Ink);
            Text timing = RosterText(detailContent, "选将出手节奏", 21, BattlePalette.Ink);
            Text growth = RosterText(detailContent, "选将成长说明", 21, BattlePalette.Muted);
            AppTheme.Label(ui, root, "上滑查看出手节奏与三阶成长", 1360, 874, 506, 42, 20, BattlePalette.Muted, TextAnchor.MiddleCenter);

            Text[] paragraphs = { detail, feature, metrics, damageNote, strength, limitation, useCase, timing, growth };

            // 默认选中首位可用武将，消除进入页面时右侧详情区空白。
            HeroDefinition inspected = null;
            if (selected.Count > 0) inspected = database.FindHero(selected[0]);
            if (inspected == null)
            {
                foreach (HeroDefinition h in database.Heroes)
                    if (!level.BossHeroIds.Contains(h.Id)) { inspected = h; break; }
            }
            if (inspected == null && database.Heroes.Count > 0) inspected = database.Heroes[0];

            int inspectedLevel = 1;
            System.Action inspect = () =>
            {
                foreach (KeyValuePair<string, Outline> focus in focuses)
                {
                    bool isInspected = inspected != null && focus.Key == inspected.Id;
                    focus.Value.enabled = isInspected;
                    focus.Value.effectColor = InkWash.Gold;
                    focus.Value.effectDistance = new Vector2(3f, -3f);
                }
                foreach (KeyValuePair<int, UiButton> tier in tiers)
                {
                    bool active = tier.Key == inspectedLevel;
                    RosterFilterSkin(tier.Value, active);
                }
                if (inspected == null) return;
                Reveal(inspectedPortrait, ui.LoadSprite(UiFactory.PortraitPath(inspected.Id)));
                heroName.text = inspected.Name;
                identity.text = FactionTitle(inspected.Faction) + "  ·  " + inspected.Role;
                detail.text = inspected.Name + "  ·  " + inspectedLevel + "阶" + (level.BossHeroIds.Contains(inspected.Id) ? "  ·  本关敌将" : selected.Contains(inspected.Id) ? "  ·  已入阵" : "  ·  待选");
                feature.text = "特点  " + (inspected.SelectionFeature ?? inspected.Description);
                string timingText = inspected.Skill == "ambush" ? "入区触发/每敌1次" :
                    inspected.SkillCooldown.ToString("0.##", CultureInfo.InvariantCulture) + "秒特色冷却";
                metrics.text = (level.FreePrepDeployment ? "备战免费 · 战时招募 " : "招募 ") + inspected.Cost + " · 射界 " + Mathf.RoundToInt(BattleSession.GetMaximumRange(inspected, inspectedLevel)) +
                    "\n普攻单击 " + FormatPreviewDamage(BattleSession.GetBasicDamagePreview(inspected, inspectedLevel)) +
                    " · 间隔 " + inspected.BasicAttackInterval.ToString("0.###", CultureInfo.InvariantCulture) + "秒" +
                    "\n特色伤害基准 " + FormatPreviewDamage(BattleSession.GetPrimarySkillDamagePreview(inspected, inspectedLevel)) +
                    "\n技能触发 " + timingText;
                damageNote.text = "单目标原始估值；不含护甲、军势、易伤及友军增益；多段总伤害另看技能特点。";
                strength.text = "优点  " + (inspected.SelectionStrength ?? "");
                limitation.text = "局限  " + (inspected.SelectionLimitation ?? "");
                useCase.text = "适合  " + (inspected.SelectionUseCase ?? "");
                timing.text = "出手节奏  " + BattleSession.GetAttackTimingDescription(inspected, inspectedLevel);
                growth.text = inspectedLevel + "阶成长  " + BattleSession.GetGrowthDescription(inspected, inspectedLevel);
                float y = 10;
                foreach (Text paragraph in paragraphs)
                {
                    float height = Mathf.Ceil(paragraph.preferredHeight) + 4;
                    UiFactory.Move(paragraph.rectTransform, 14, y);
                    paragraph.rectTransform.sizeDelta = new Vector2(478, height);
                    y += height + 18;
                }
                detailContent.sizeDelta = new Vector2(506, Mathf.Max(y, detailViewport.rect.height));
            };

            for (int tier = 1; tier <= 3; tier++)
            {
                int capturedTier = tier;
                UiButton preview = AppTheme.Button(ui, root, tier + "阶", 1570 + (tier - 1) * 96, 284, 86, 58,
                    () => { inspectedLevel = capturedTier; detailScroll.verticalNormalizedPosition = 1; inspect(); }, BattlePalette.Mist, 25);
                preview.Rect.name = "选将成长" + tier;
                UiFactory.ExpandHitArea(preview.Background, 6);
                tiers[tier] = preview;
            }

            for (int slot = 0; slot < lineup.Length; slot++)
            {
                int index = slot;
                UiButton seat = ui.Button(root, "", 60 + slot * 126, 912, 114, 120, () =>
                {
                    if (index >= selected.Count) return;
                    inspected = database.FindHero(selected[index]);
                    inspectedLevel = 1;
                    detailScroll.verticalNormalizedPosition = 1;
                    inspect();
                }, InkWash.Ink);
                BattleTypography.Flat(seat.Background);
                seat.Rect.name = "出阵位_" + slot;
                UiSkin.DrawRectBorder(ui, seat.Rect, "席位边", 0, 0, 114, 120, 1, BattlePalette.Copper);
                lineup[slot] = AppTheme.Box(ui, seat.Rect, "已选头像", 12, 2, 90, 90, Color.white);
                lineupNames[slot] = AppTheme.Label(ui, seat.Rect, "", 0, 85, 114, 34, 21, InkWash.Silk, TextAnchor.MiddleCenter);
            }
            const int cols = 6;
            const float cardW = 196, cardH = 246, gapX = 16, gapY = 16;
            const float gridW = 1280, gridH = 524;
            RectTransform gridViewport = ui.Rect(root, "选将滑动视口", 48, 232, gridW, gridH);
            Image gridHit = gridViewport.gameObject.AddComponent<Image>();
            gridHit.color = new Color(1, 1, 1, 0);
            gridHit.raycastTarget = true;
            gridViewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect gridScroll = gridViewport.gameObject.AddComponent<ScrollRect>();
            gridScroll.viewport = gridViewport;
            gridScroll.horizontal = false;
            gridScroll.vertical = true;
            gridScroll.movementType = ScrollRect.MovementType.Clamped;
            gridScroll.scrollSensitivity = 48f;
            RectTransform gridContent = ui.Rect(gridViewport, "选将网格内容", 0, 0, gridW, gridH);
            gridScroll.content = gridContent;

            UiButton begin = null;
            System.Action layoutGrid = () =>
            {
                int visibleIdx = 0;
                foreach (HeroDefinition hero in database.Heroes)
                {
                    UiButton card;
                    if (!cards.TryGetValue(hero.Id, out card)) continue;
                    bool show = (activeFilter == "all" || hero.Faction == activeFilter) && (roleIndex == 0 || hero.Role == roles[roleIndex]);
                    card.Rect.gameObject.SetActive(show);
                    if (!show) continue;
                    int col = visibleIdx % cols;
                    int row = visibleIdx / cols;
                    UiFactory.Move(card.Rect, 8f + col * (cardW + gapX), 8f + row * (cardH + gapY));
                    visibleIdx++;
                }
                int rows = Mathf.Max(1, Mathf.CeilToInt(visibleIdx / (float)cols));
                float contentH = Mathf.Max(gridH, 16f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                gridContent.sizeDelta = new Vector2(gridW, contentH);
                gridScroll.verticalNormalizedPosition = 1f;

                foreach (KeyValuePair<string, UiButton> pair in filterButtons)
                {
                    bool active = pair.Key == activeFilter;
                    RosterFilterSkin(pair.Value, active);
                }
            };

            // 顶部阵营快捷筛选条（全部 / 魏 / 蜀 / 吴 / 群）。
            string[] filterIds = { "all", "wei", "shu", "wu", "qun" };
            string[] filterNames = { "全部", "魏", "蜀", "吴", "群" };
            for (int f = 0; f < filterIds.Length; f++)
            {
                string capturedFilter = filterIds[f];
                UiButton fBtn = AppTheme.Button(ui, root, filterNames[f], 52 + f * 110, 146, 98, 64, () =>
                {
                    activeFilter = capturedFilter;
                    layoutGrid();
                }, BattlePalette.Mist, 24);
                fBtn.Rect.name = "筛选阵营_" + capturedFilter;
                UiFactory.ExpandHitArea(fBtn.Background, 4, 10, 4, 10);
                filterButtons[capturedFilter] = fBtn;
            }
            var role = AppTheme.Button(ui, root, "全部定位  ›", 612, 146, 244, 64, null, BattlePalette.Jade, 24);
            role.Rect.name = "选将定位";
            role.Label.color = InkWash.Silk;
            role.Button.onClick.AddListener(() =>
            {
                roleIndex = (roleIndex + 1) % roles.Length;
                role.Label.text = roles[roleIndex] + "  ›";
                layoutGrid();
            });

            armyPreview.text = "同阵营部署 2 人激活军势，4 人达到最高档";
            System.Action refresh = () =>
            {
                count.text = "已选 " + selected.Count + " / 10";
                for (int slot = 0; slot < lineup.Length; slot++)
                {
                    HeroDefinition member = slot < selected.Count ? database.FindHero(selected[slot]) : null;
                    lineup[slot].enabled = member != null;
                    Reveal(lineup[slot], member == null ? null : ui.LoadSprite(UiFactory.PortraitPath(member.Id)));
                    lineupNames[slot].text = member == null ? "—" : member.Name;
                }

                foreach (string faction in factionKeys)
                {
                    int members = 0;
                    foreach (string id in selected) if (database.FindHero(id).Faction == faction) members++;
                    int tier = FactionRules.GetTier(members);
                    string progress = tier == 4 ? members + "人 · 满" : members + (tier == 2 ? "/4" : "/2");
                    Color fCol = BattlePalette.FactionColor(faction);
                    synergyPills[faction].color = tier > 0 ? fCol : InkWash.Ink;
                    synergyTexts[faction].color = tier > 0 ? InkWash.Silk : InkWash.Gold;
                    synergyTexts[faction].text = FactionTitle(faction) + " " + progress;
                }
                if (begin != null) begin.Button.interactable = selected.Count > 0;
                foreach (HeroDefinition hero in database.Heroes)
                {
                    if (!cards.ContainsKey(hero.Id)) continue;
                    bool excluded = level.BossHeroIds.Contains(hero.Id);
                    bool active = selected.Contains(hero.Id);
                    frames[hero.Id].sprite = active ? enrolledTile : plainTile;
                    frames[hero.Id].color = excluded ? new Color(.62f,.58f,.52f,1f) : Color.white;
                    states[hero.Id].text = excluded ? "本关敌将" : hero.Role;
                    choices[hero.Id].Label.text = excluded ? "禁选" : active ? "✓" : "+";
                    choices[hero.Id].Label.fontSize = excluded ? 22 : 38;
                    choices[hero.Id].Label.rectTransform.localRotation = Quaternion.Euler(0, 0, excluded ? 12f : 0f);
                    choices[hero.Id].Background.color = Color.clear;
                    if (choiceCircles.ContainsKey(hero.Id))
                    {
                        choiceCircles[hero.Id].gameObject.SetActive(!excluded);
                        choiceCircles[hero.Id].color = active ? InkWash.Jade : InkWash.Glass;
                    }
                    choices[hero.Id].Label.color = excluded ? InkWash.Alert : active ? DeepInk : InkWash.Silk;
                    if (forbiddenFrames.ContainsKey(hero.Id)) forbiddenFrames[hero.Id].SetActive(excluded);
                    if (portraits.ContainsKey(hero.Id)) portraits[hero.Id].color = excluded ? new Color(.78f, .76f, .72f, .55f) : Color.white;
                    states[hero.Id].color = excluded ? InkWash.Alert : active ? InkWash.Jade : InkWash.Gold;
                    names[hero.Id].color = excluded ? InkWash.Gold : InkWash.Silk;
                }
                inspect();
            };

            for (int i = 0; i < database.Heroes.Count; i++)
            {
                HeroDefinition hero = database.Heroes[i];
                UiButton card = AppTheme.Button(ui, gridContent, "", 0, 0, cardW, cardH, () =>
                {
                    inspected = hero;
                    inspectedLevel = 1;
                    detailScroll.verticalNormalizedPosition = 1;
                    inspect();
                    GameAudio.Button();
                }, DeepInk, 28, false);
                card.Rect.name = "选将卡_" + hero.Id;
                BattleTypography.Flat(card.Background);
                ui.Border(card.Background, InkWash.Gold, 3f);
                focuses[hero.Id] = card.Background.GetComponent<Outline>();
                focuses[hero.Id].enabled = false;
                frames[hero.Id] = AppTheme.Box(ui, card.Rect, "将牌", 0, 0, cardW, cardH, Color.white);
                portraits[hero.Id] = ui.Picture(card.Rect, UiFactory.PortraitPath(hero.Id), 6, 8, 184, 184);
                Image fade = AppTheme.Box(ui, card.Rect, "名签墨色", 5, 120, 186, 118, Color.white);
                fade.sprite = ui.LoadSprite(UiSkin.HeroTileNameFadePath);
                names[hero.Id] = AppTheme.Title(ui, card.Rect, hero.Name, 4, 158, 188, 48, 31, InkWash.Silk, TextAnchor.MiddleCenter);
                states[hero.Id] = AppTheme.Label(ui, card.Rect, "", 4, 202, 188, 34, 20, InkWash.Gold, TextAnchor.MiddleCenter);
                AppTheme.Box(ui, card.Rect, "阵营印_" + hero.Id, 10, 10, 42, 44, BattlePalette.FactionColor(hero.Faction));
                Text factionMark = AppTheme.Label(ui, card.Rect, FactionTitle(hero.Faction), 10, 10, 42, 44, 24, InkWash.Silk, TextAnchor.MiddleCenter);
                factionMark.gameObject.name = "阵营_" + hero.Id;
                bool forbidden = level.BossHeroIds.Contains(hero.Id);
                UiButton choiceBtn = ui.Button(card.Rect, "+", forbidden ? 54 : 112, forbidden ? 66 : 0, 88, 88, () =>
                {
                    bool rejected = false;
                    inspectedLevel = 1;
                    detailScroll.verticalNormalizedPosition = 1;
                    inspected = hero;
                    if (level.BossHeroIds.Contains(hero.Id)) { hint.text = "本关敌将不可加入己方阵容。"; rejected = true; }
                    else if (selected.Contains(hero.Id)) { selected.Remove(hero.Id); hint.text = "已将" + hero.Name + "移出阵容。"; }
                    else if (selected.Count >= 10) { hint.text = "阵容已满10人，请先移出一名守将。"; rejected = true; }
                    else { selected.Add(hero.Id); hint.text = "已将" + hero.Name + "加入阵容。"; }
                    if (rejected) GameAudio.Reject(); else GameAudio.Button();
                    refresh();
                }, BattlePalette.Mist, 38, false);
                BattleTypography.Flat(choiceBtn.Background);
                choiceBtn.Rect.name = "选择_" + hero.Id;
                UiFactory.ExpandHitArea(choiceBtn.Background, 2);
                Image circleBg = ui.Circle(choiceBtn.Rect, "圆钮底框", 16, 16, 56, 56, BattlePalette.Mist);
                ui.Border(circleBg, BattlePalette.Copper, 1.5f);
                circleBg.transform.SetAsFirstSibling();
                choiceCircles[hero.Id] = circleBg;
                choices[hero.Id] = choiceBtn;

                RectTransform choiceLabelRect = choiceBtn.Label.rectTransform;
                choiceLabelRect.pivot = new Vector2(.5f, .5f);
                choiceLabelRect.anchoredPosition = new Vector2(44, -44);

                Image stampBg = ui.Box(choiceBtn.Rect, "禁选朱砂框", 4, 18, 80, 52,
                    new Color(BattlePalette.Danger.r, BattlePalette.Danger.g, BattlePalette.Danger.b, .92f), false);
                Sprite stampSprite = ui.LoadSprite("Game/UiSkin/stamp_forbidden_frame");
                if (stampSprite != null) { stampBg.sprite = stampSprite; stampBg.preserveAspect = false; }
                stampBg.rectTransform.pivot = new Vector2(.5f, .5f);
                stampBg.rectTransform.anchoredPosition = new Vector2(44, -44);
                stampBg.rectTransform.localRotation = Quaternion.Euler(0, 0, 12f);
                stampBg.transform.SetAsFirstSibling();
                stampBg.gameObject.SetActive(false);
                forbiddenFrames[hero.Id] = stampBg.gameObject;
                cards[hero.Id] = card;
            }

            UiButton recBtn = AppTheme.Button(ui, root, "推荐阵容", 886, 146, 212, 64, () =>
            {
                selected.Clear();
                foreach (string id in level.RecommendedRoster)
                    if (selected.Count < 10 && !selected.Contains(id) && !level.BossHeroIds.Contains(id) && database.FindHero(id) != null) selected.Add(id);
                if (selected.Count == 0)
                    foreach (HeroDefinition hero in database.Heroes)
                        if (selected.Count < 10 && !level.BossHeroIds.Contains(hero.Id)) selected.Add(hero.Id);
                hint.text = "已采用推荐阵容，可继续调整。";
                refresh();
            }, BattlePalette.Jade, 26);
            UiFactory.ExpandHitArea(recBtn.Background, 8);

            UiButton clearBtn = AppTheme.Button(ui, root, "清空阵容", 1118, 146, 200, 64, () =>
            {
                selected.Clear();
                hint.text = "已清空，请至少选择一名守将。";
                GameAudio.Button();
                refresh();
            }, InkWash.Ink, 26);
            UiFactory.ExpandHitArea(clearBtn.Background, 8);
            recBtn.Label.color = clearBtn.Label.color = InkWash.Silk;

            begin = Primary(root, "进入沙盘  ›", 1350, 950, 526, 90, () => game.BeginRosterBattle(level, selected), 34);
            UiFactory.ExpandHitArea(begin.Background, 10);

            layoutGrid();
            refresh();
        }

        private Text RosterText(RectTransform parent, string name, int size, Color color)
        {
            Text label = AppTheme.Label(ui, parent, "", 14, 0, 478, 40, size, color, TextAnchor.UpperLeft);
            label.gameObject.name = name;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static string FormatPreviewDamage(float amount)
        { return amount.ToString("0.#", CultureInfo.InvariantCulture); }

        // 按本关真实波次配置与 HealthScale 计算敌将出场生命并标明波次，避免与实战血量脱节。
        private static string FormatBossActualHealth(LevelDefinition level, EnemyDefinition enemy)
        {
            if (enemy == null) return "生命 —";
            if (level == null || level.Waves == null) return "生命 " + Mathf.CeilToInt(enemy.MaxHealth);
            List<int> waves = new List<int>();
            int maxActualHp = 0;
            for (int w = 0; w < level.Waves.Count; w++)
            {
                WaveDefinition wave = level.Waves[w];
                if (wave == null || wave.Groups == null) continue;
                for (int g = 0; g < wave.Groups.Count; g++)
                {
                    SpawnGroup grp = wave.Groups[g];
                    if (grp == null || grp.EnemyId != enemy.Id) continue;
                    int waveNo = w + 1;
                    if (!waves.Contains(waveNo)) waves.Add(waveNo);
                    float scale = grp.HealthScale > 0f ? grp.HealthScale : 1f;
                    int hp = Mathf.CeilToInt(enemy.MaxHealth * scale);
                    if (hp > maxActualHp) maxActualHp = hp;
                }
            }
            if (maxActualHp <= 0) return "生命 " + Mathf.CeilToInt(enemy.MaxHealth);
            string waveTag = waves.Count == 1 ? "第" + waves[0] + "波" : "第" + string.Join("/", waves.ConvertAll(x => x.ToString()).ToArray()) + "波";
            return waveTag + " · 生命 " + maxActualHp;
        }

        private string BossNames(LevelDefinition level)
        {
            List<string> names = new List<string>();
            foreach (string id in level.BossHeroIds)
            { HeroDefinition hero = database.FindHero(id); names.Add(hero == null ? id : hero.Name); }
            return string.Join("、", names.ToArray());
        }

        private static string FactionTitle(string id)
        { return id == "wei" ? "魏" : id == "shu" ? "蜀" : id == "wu" ? "吴" : id == "qun" ? "群" : "未属"; }

        private static string BossSkillIconPath(string skill)
        {
            switch (skill)
            {
                case "guard": return UiSkin.StatusIconShield;
                case "charge":
                case "rage": return UiSkin.StatusIconArmor;
                case "disrupt": return UiSkin.StatusIconStun;
                case "summon": return UiSkin.StatusIconEdict;
                default: return UiSkin.StatusIconArmor;
            }
        }

        private static string BossSkill(string skill)
        {
            switch (skill)
            {
                case "charge": return "冲阵：蓄势后加速冲关。提前招募、升级覆盖路线的守将。";
                case "summon": return "援军：召唤随从。提前部署清群守将，技能会自动触发。";
                case "guard": return "固守：恢复生命，施技后进入破绽期。提前升级沿线守将。";
                case "rage": return "怒袭：短时迅行，半血后加速。提前部署减速或控制守将。";
                case "disrupt": return "扰阵：延后附近守将出手。备战时分散布阵，提前安排升级。";
                default: return "敌将会自动施技，半血后加速。提前招募、升级沿线守将。";
            }
        }
    }
}
