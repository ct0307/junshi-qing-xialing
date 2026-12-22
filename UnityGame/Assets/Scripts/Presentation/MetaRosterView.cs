using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 商业级国风「名将录」：八角古铜将牌网格 + 雕花古铜详卡（破框立绘背光、定位专属纹章、可视化属性条、三阶质变与生涯战绩）。
    public static class MetaRosterView
    {
        internal static readonly Color DeepInk = UiFactory.Hex("0B2223");
        internal static readonly Color PaperCard = UiFactory.Hex("EFE6CF");
        internal static readonly Color PaperMuted = UiFactory.Hex("5A4A36");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "名将录底色", 0, 0, 1920, 1080, new Color(.020f, .072f, .076f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 480, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "名将录返回";
            UiSkin.ApplyButtonSkin(ui, backBtn, UiSkin.BtnInk9Slice, 1.15f);
            backBtn.Background.color = new Color(1, 1, 1, .01f);
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            AppTheme.Title(ui, root, "名将录 · " + database.Heroes.Count + "将", 220, 18, 440, 80, 44, InkWash.Silk);
            int deployedUnique = meta == null ? 0 : meta.CountDeployedUniqueHeroes();
            int totalWins = meta == null || meta.Profile == null ? 0 : meta.Profile.TotalVictories;
            AppTheme.Label(ui, root, "已出阵名将 " + deployedUnique + " / " + database.Heroes.Count + "    ·    累计守关大捷 " + totalWins + " 场",
                700, 32, game.HasStoryCollection ? 910 : 1170, 52, 23, InkWash.Gold, TextAnchor.MiddleRight);

            string activeFaction = "all";
            string activeRole = "all";
            HeroDefinition inspected = database.Heroes.Count > 0 ? database.Heroes[0] : null;
            int inspectedTier = 1;
            bool preferBiography = true;
            if (game.HasStoryCollection)
            {
                var collections = AppTheme.Button(ui, root, "逸闻录", 1640, 25, 218, 68,
                    () => game.TryOpenStoryCollection(inspected == null ? null : inspected.Id), InkWash.Glass, 25);
                collections.Rect.name = "StoryCollectionEntry";
                collections.Label.color = InkWash.Silk;
                UiFactory.ExpandHitArea(collections.Background, 8);
            }

            var factionButtons = new Dictionary<string, UiButton>();
            var roleButtons = new Dictionary<string, UiButton>();
            var heroCards = new Dictionary<string, UiButton>();
            var heroTiles = new Dictionary<string, Image>();

            // 右侧：暖宣纸古铜雕花大将卷轴（与左侧深松墨将牌区形成强烈商业级冷暖对比）
            RectTransform detailPanel = UiSkin.OrnatePanel(ui, root, "名将详情底", 1126, 138, 746, 902, true, 1.55f);
            UiPanelReveal.Attach(detailPanel.gameObject, 0.96f, 0.20f);

            // 顶部大立绘展示舞台（深墨玉底 + 阵营柔光晕 + 破框立绘）
            Image stageBg = AppTheme.Box(ui, detailPanel, "立绘舞台", 36, 34, 674, 318, DeepInk);
            UiSkin.DrawRectBorder(ui, stageBg.rectTransform, "舞台金边", 0, 0, 674, 318, 1.5f, BattlePalette.Copper);
            Image auraGlow = UiSkin.Icon(ui, stageBg.transform, UiSkin.HeroAuraGlow, 12, -16, 336, new Color(.94f, .86f, .64f, .52f), "立绘背光");
            Image detailPortrait = ui.Box(stageBg.transform, "名将全身立绘", 20, -10, 316, 338, Color.white, false);
            detailPortrait.preserveAspect = true;

            // 舞台右侧：阵营印 + 书法名签 + 定位纹章 + 三条可视化属性条
            Image factionTagBg = AppTheme.Box(ui, stageBg.transform, "阵营徽标底", 344, 18, 66, 38, BattlePalette.FactionShu);
            Text factionTagText = AppTheme.Title(ui, factionTagBg.transform, "蜀", 0, 0, 66, 38, 22, InkWash.Silk, TextAnchor.MiddleCenter);
            Text detailName = AppTheme.Title(ui, stageBg.transform, "", 420, 10, 240, 54, 42, InkWash.Silk);
            detailName.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
            Text detailSub = AppTheme.Label(ui, stageBg.transform, "", 344, 66, 250, 30, 20, InkWash.Gold);
            Image roleEmblem = UiSkin.Icon(ui, stageBg.transform, UiSkin.EmblemDockRoster, 596, 14, 64, Color.white, "定位专属纹章");

            Image barDmgFill = null, barRangeFill = null, barCostFill = null;
            Text barDmgVal = null, barRangeVal = null, barCostVal = null;
            RectTransform stats = ui.Rect(stageBg.transform, "战法属性", 0, 0, 674, 318);
            CreateStatBar(ui, stats, "攻击基准", 344, 106, 312, BattlePalette.Danger, out barDmgFill, out barDmgVal);
            CreateStatBar(ui, stats, "有效射程", 344, 152, 312, BattlePalette.Jade, out barRangeFill, out barRangeVal);
            CreateStatBar(ui, stats, "招募军饷", 344, 198, 312, BattlePalette.Copper, out barCostFill, out barCostVal);

            Text detailUseCase = AppTheme.Label(ui, stats, "", 344, 248, 314, 62, 18, BattlePalette.CopperInner, TextAnchor.UpperLeft);

            // 人物简介独立于战法阶位，切换查看时不改变实际养成。
            var tierButtons = new UiButton[3];
            Action refreshDetail = null;
            UiButton bioButton = AppTheme.Button(ui, detailPanel, "人物简介", 36, 366, 164, 56, () =>
            {
                preferBiography = true;
                refreshDetail();
            }, InkWash.Ink, 23);
            bioButton.Rect.name = "名将录小传";
            string[] tierLabels = { "一阶战法", "二阶战法", "三阶战法" };
            for (int t = 0; t < 3; t++)
            {
                int tierValue = t + 1;
                UiButton tb = AppTheme.Button(ui, detailPanel, tierLabels[t], 206 + t * 170, 366, 164, 56, () =>
                {
                    preferBiography = false;
                    inspectedTier = tierValue;
                    if (refreshDetail != null) refreshDetail();
                }, InkWash.Ink, 22);
                tb.Rect.name = "名将录阶位_" + tierValue;
                tierButtons[t] = tb;
            }

            // 宣纸技能详卡
            Image skillBox = AppTheme.Box(ui, detailPanel, "技能文案底", 36, 434, 674, 286, PaperCard);
            UiSkin.DrawRectBorder(ui, skillBox.rectTransform, "技能文案边", 0, 0, 674, 286, 1.2f, BattlePalette.Copper);
            Text detailSkillTitle = AppTheme.Title(ui, skillBox.transform, "", 20, 12, 634, 38, 25, BattlePalette.Jade);
            Text detailFeature = AppTheme.Label(ui, skillBox.transform, "", 20, 52, 634, 34, 20, BattlePalette.CopperRim);
            Text detailSkillBody = AppTheme.Label(ui, skillBox.transform, "", 20, 92, 634, 184, 21, BattlePalette.Ink, TextAnchor.UpperLeft);

            // 底部个人生涯战绩牌匾
            Image careerBox = AppTheme.Box(ui, detailPanel, "生涯战绩底", 36, 736, 674, 130, DeepInk);
            UiSkin.DrawRectBorder(ui, careerBox.rectTransform, "生涯战绩边", 0, 0, 674, 130, 1.5f, BattlePalette.Copper);
            AppTheme.Label(ui, careerBox.transform, "名将生涯战绩（跨局永久累计）", 20, 10, 634, 28, 19, InkWash.Gold);
            Text careerDeployVal = CareerCell(ui, careerBox.transform, "出阵次数", 20, 42, 200);
            Text careerWinVal = CareerCell(ui, careerBox.transform, "守关胜场", 236, 42, 200);
            Text careerTier3Val = CareerCell(ui, careerBox.transform, "达成三阶", 452, 42, 200);
            careerDeployVal.gameObject.name = "名将生涯出阵";
            careerWinVal.gameObject.name = "名将生涯胜场";
            careerTier3Val.gameObject.name = "名将生涯三阶";

            // 左侧：雕花深墨滚动将牌库（复用八角古铜将牌 hero_tile_bg / hero_tile_active）
            const float gridX = 48f;
            const float gridY = 272f;
            const float gridW = 1054f;
            const float gridH = 768f;
            const int cols = 5;
            const float cardW = 180f;
            const float cardH = 208f;
            const float gapX = 16f;
            const float gapY = 16f;

            RectTransform scrollRoot = UiSkin.OrnatePanel(ui, root, "名将录滚动区", gridX, gridY, gridW, gridH, false, 1.75f, true);
            Image hitLayer = AppTheme.Box(ui, scrollRoot, "名将列表底", 32, 30, gridW - 64, gridH - 60, new Color(0, 0, 0, .01f));
            hitLayer.raycastTarget = true;
            RectTransform viewport = ui.Rect(scrollRoot, "视口", 38, 34, gridW - 76, gridH - 68);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = ui.Rect(viewport, "内容", 0, 0, gridW - 76, gridH - 68);
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 52f;
            scroll.viewport = viewport;
            scroll.content = content;

            Text countLabel = AppTheme.Label(ui, root, "", 840, 140, 262, 50, 21, InkWash.Gold, TextAnchor.MiddleRight);
            Text emptyFilterLabel = AppTheme.Label(ui, scrollRoot, "当前筛选条件下暂无符合武将", 24, 280, gridW - 48, 80, 26, InkWash.Gold, TextAnchor.MiddleCenter);
            emptyFilterLabel.gameObject.SetActive(false);

            Sprite tilePlain = ui.LoadSprite(UiSkin.HeroTileBgPath);
            Sprite tileActive = ui.LoadSprite(UiSkin.HeroTileActivePath);
            Sprite nameFade = ui.LoadSprite(UiSkin.HeroTileNameFadePath);

            Action layoutGrid = null;
            var bio = new RosterBiographyView(ui, database, detailPanel, stageBg.transform, target =>
            {
                // 跳转时只解除遮住目标的筛选，并让对应将牌完整进入视口。
                if (activeFaction != target.Faction) activeFaction = "all";
                if (activeRole != target.Role) activeRole = "all";
                inspected = target;
                inspectedTier = 1;
                preferBiography = true;
                layoutGrid();
                float top = -heroCards[target.Id].Rect.anchoredPosition.y;
                scroll.StopMovement();
                content.anchoredPosition = new Vector2(0, Mathf.Clamp(top - 8f, 0, content.sizeDelta.y - viewport.sizeDelta.y));
            });

            refreshDetail = () =>
            {
                if (inspected == null) return;
                Sprite showcase = ui.LoadSprite(UiSkin.HeroShowcasePath(inspected.Id));
                Sprite pSprite = showcase != null ? showcase : ui.LoadSprite(inspected.SpriteId);
                detailPortrait.sprite = pSprite;
                detailPortrait.color = pSprite == null ? Color.clear : Color.white;
                if (showcase != null)
                {
                    detailPortrait.rectTransform.sizeDelta = new Vector2(304f, 326f);
                    UiFactory.Move(detailPortrait.rectTransform, 24f, 0f);
                }
                else
                {
                    detailPortrait.rectTransform.sizeDelta = new Vector2(316f, 338f);
                    UiFactory.Move(detailPortrait.rectTransform, 20f, -10f);
                }
                Color fCol = BattlePalette.FactionColor(inspected.Faction);
                factionTagBg.color = fCol;
                auraGlow.color = new Color(Mathf.Lerp(fCol.r, 1f, .55f), Mathf.Lerp(fCol.g, .95f, .55f), Mathf.Lerp(fCol.b, .78f, .55f), .52f);
                factionTagText.text = FactionLabel(inspected.Faction);
                detailName.text = inspected.Name;
                detailSub.text = (inspected.Title ?? "") + "  ·  " + (inspected.Role ?? "");
                Sprite rBadge = ui.LoadSprite(UiSkin.RoleBadgePath(inspected.Role));
                roleEmblem.sprite = rBadge;
                roleEmblem.color = rBadge == null ? Color.clear : Color.white;

                HeroGrowthProfile growth = HeroGrowth.Resolve(inspected, inspectedTier);
                float dmg = inspected.Damage * (growth != null ? growth.DamageMultiplier : 1f);
                float range = BattleSession.GetMaximumRange(inspected, inspectedTier);
                float cd = inspected.SkillCooldown > 0 ? inspected.SkillCooldown : inspected.AttackInterval;
                UiFactory.FillWidth(barDmgFill.rectTransform, 186f * Mathf.Clamp01(dmg / 45f));
                barDmgVal.text = inspected.Skill == "ambush"
                    ? dmg.ToString("0.#") + " (入区触发)"
                    : dmg.ToString("0.#") + " (" + cd.ToString("0.#") + "s)";
                UiFactory.FillWidth(barRangeFill.rectTransform, 186f * Mathf.Clamp01(range / 360f));
                barRangeVal.text = Mathf.RoundToInt(range).ToString();
                UiFactory.FillWidth(barCostFill.rectTransform, 186f * Mathf.Clamp01(inspected.Cost / 160f));
                barCostVal.text = inspected.Cost + " 饷";
                detailUseCase.text = "适用：" + (string.IsNullOrEmpty(inspected.SelectionUseCase) ? "通用守线" : inspected.SelectionUseCase);

                bool available = bio.Show(inspected, preferBiography);
                bool reading = available && preferBiography;
                stats.gameObject.SetActive(!reading);
                skillBox.gameObject.SetActive(!reading);
                careerBox.gameObject.SetActive(!reading);
                bioButton.Rect.gameObject.SetActive(available);
                StyleTab(ui, bioButton, reading);
                for (int t = 0; t < 3; t++)
                    StyleTab(ui, tierButtons[t], !reading && inspectedTier == t + 1);

                detailSkillTitle.text = inspectedTier == 1 ? "一阶 · 初阵核心机制" : inspectedTier == 2 ? "二阶 · 战法进阶质变" : "三阶 · 无双完全形态";
                detailFeature.text = "定位特色：" + (inspected.SelectionFeature ?? inspected.Description ?? "");
                string tierNote = inspectedTier == 1
                    ? (inspected.Description ?? "")
                    : HeroGrowth.GetUpgradeSummary(inspected, inspectedTier - 1);
                string body = tierNote;
                if (!string.IsNullOrEmpty(inspected.SelectionStrength))
                    body += "\n\n【长处】" + inspected.SelectionStrength;
                if (!string.IsNullOrEmpty(inspected.SelectionLimitation))
                    body += "\n【短板】" + inspected.SelectionLimitation;
                detailSkillBody.text = body;

                HeroCareerStat stat = meta == null ? null : meta.GetHeroStat(inspected.Id);
                careerDeployVal.text = stat == null ? "0" : stat.DeployCount.ToString();
                careerWinVal.text = stat == null ? "0" : stat.VictoryCount.ToString();
                careerTier3Val.text = stat == null ? "0" : stat.Tier3Count.ToString();

                foreach (KeyValuePair<string, Image> kv in heroTiles)
                {
                    bool sel = kv.Key == inspected.Id;
                    if (tileActive != null && tilePlain != null) kv.Value.sprite = sel ? tileActive : tilePlain;
                    else kv.Value.color = sel ? BattlePalette.Jade : DeepInk;
                }
            };

            layoutGrid = () =>
            {
                int idx = 0;
                HeroDefinition firstVisible = null;
                bool inspectedVisible = false;
                for (int i = 0; i < database.Heroes.Count; i++)
                {
                    HeroDefinition h = database.Heroes[i];
                    UiButton card;
                    if (!heroCards.TryGetValue(h.Id, out card)) continue;
                    bool show = (activeFaction == "all" || h.Faction == activeFaction) &&
                                (activeRole == "all" || h.Role == activeRole);
                    card.Rect.gameObject.SetActive(show);
                    if (!show) continue;
                    if (firstVisible == null) firstVisible = h;
                    if (inspected != null && inspected.Id == h.Id) inspectedVisible = true;
                    int col = idx % cols;
                    int row = idx / cols;
                    UiFactory.Move(card.Rect, 6f + col * (cardW + gapX), 8f + row * (cardH + gapY));
                    idx++;
                }
                int rows = Mathf.Max(1, Mathf.CeilToInt(idx / (float)cols));
                float contentH = Mathf.Max(gridH - 68f, 20f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                content.sizeDelta = new Vector2(gridW - 76f, contentH);
                scroll.verticalNormalizedPosition = 1f;
                countLabel.text = "当前显示 " + idx + " / " + database.Heroes.Count + " 将";
                emptyFilterLabel.gameObject.SetActive(idx == 0);
                detailPanel.gameObject.SetActive(idx > 0);

                foreach (KeyValuePair<string, UiButton> kv in factionButtons)
                {
                    bool act = kv.Key == activeFaction;
                    UiSkin.ApplyButtonSkin(ui, kv.Value, act ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice, 1.15f);
                    kv.Value.Background.color = new Color(1, 1, 1, .01f);
                    kv.Value.Label.color = act ? InkWash.Gold : InkWash.Silk;
                }
                foreach (KeyValuePair<string, UiButton> kv in roleButtons)
                {
                    bool act = kv.Key == activeRole;
                    UiSkin.ApplyButtonSkin(ui, kv.Value, act ? UiSkin.BtnMist9Slice : UiSkin.BtnInk9Slice, 1.15f);
                    kv.Value.Background.color = new Color(1, 1, 1, .01f);
                    kv.Value.Label.color = act ? BattlePalette.Ink : InkWash.Gold;
                }
                if (!inspectedVisible && firstVisible != null)
                {
                    inspected = firstVisible;
                    inspectedTier = 1;
                }
                refreshDetail();
            };

            // 阵营筛选按钮
            string[] factionIds = { "all", "shu", "wei", "wu", "qun" };
            string[] factionLabels = { "全部", "蜀", "魏", "吴", "群" };
            for (int f = 0; f < factionIds.Length; f++)
            {
                string fid = factionIds[f];
                UiButton btn = AppTheme.Button(ui, root, factionLabels[f], 48 + f * 124, 140, 112, 52, () =>
                {
                    activeFaction = fid;
                    layoutGrid();
                }, InkWash.Ink, 23);
                btn.Rect.name = "名将录阵营_" + fid;
                factionButtons[fid] = btn;
            }

            // 定位筛选按钮
            string[] roleIds = { "all", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" };
            string[] roleLabels = { "全定位", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" };
            for (int r = 0; r < roleIds.Length; r++)
            {
                string rid = roleIds[r];
                UiButton btn = AppTheme.Button(ui, root, roleLabels[r], 48 + r * 176, 204, 166, 50, () =>
                {
                    activeRole = rid;
                    layoutGrid();
                }, InkWash.Ink, 20);
                btn.Rect.name = "名将录定位_" + rid;
                roleButtons[rid] = btn;
            }

            // 构建 44 张八角古铜精修将牌
            for (int i = 0; i < database.Heroes.Count; i++)
            {
                HeroDefinition hero = database.Heroes[i];
                UiButton card = AppTheme.Button(ui, content, "", 0, 0, cardW, cardH, () =>
                {
                    inspected = hero;
                    inspectedTier = 1;
                    refreshDetail();
                }, Color.clear, 20);
                card.Rect.name = "名将卡_" + hero.Id;
                card.Background.color = new Color(1, 1, 1, .01f);
                RemoveFlatRim(card);
                heroCards[hero.Id] = card;

                Image tileFrame = ui.Box(card.Rect, "八角将牌底", 0, 0, cardW, cardH, Color.white, false);
                if (tilePlain != null) { tileFrame.sprite = tilePlain; tileFrame.preserveAspect = false; }
                else tileFrame.color = DeepInk;
                heroTiles[hero.Id] = tileFrame;

                Image pImg = ui.Box(card.Rect, "头像", 18, 12, 150, 146, Color.white, false);
                pImg.sprite = ui.LoadSprite(UiFactory.PortraitPath(hero.Id)) ?? ui.LoadSprite(hero.SpriteId);
                pImg.preserveAspect = true;

                // 底部墨晕名签
                Image fadeBar = ui.Box(card.Rect, "名签渐隐", 10, 126, cardW - 20, 74, new Color(.03f, .10f, .09f, .86f), false);
                if (nameFade != null) { fadeBar.sprite = nameFade; fadeBar.color = Color.white; }

                // 左上阵营色点 + 右上定位小徽章
                Image fBadge = AppTheme.Box(ui, card.Rect, "阵营印", 14, 12, 30, 30, BattlePalette.FactionColor(hero.Faction));
                AppTheme.Title(ui, fBadge.transform, FactionLabel(hero.Faction), 0, 0, 30, 30, 16, InkWash.Silk, TextAnchor.MiddleCenter);
                UiSkin.Icon(ui, card.Rect, UiSkin.RoleBadgePath(hero.Role), cardW - 48, 10, 36, Color.white, "定位小徽");

                Text nLbl = AppTheme.Title(ui, card.Rect, hero.Name, 12, 138, cardW - 24, 34, 24, InkWash.Silk, TextAnchor.MiddleCenter);
                nLbl.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .82f);

                HeroCareerStat stat = meta == null ? null : meta.GetHeroStat(hero.Id);
                int wins = stat == null ? 0 : stat.VictoryCount;
                int deploys = stat == null ? 0 : stat.DeployCount;
                AppTheme.Label(ui, card.Rect, deploys > 0 ? ("出阵 " + deploys + " · 胜 " + wins) : (hero.Role ?? ""),
                    12, 172, cardW - 24, 24, 15, deploys > 0 ? InkWash.Gold : BattlePalette.CopperInner, TextAnchor.MiddleCenter);
            }

            layoutGrid();
        }

        private static void StyleTab(UiFactory ui, UiButton tab, bool active)
        {
            UiSkin.ApplyButtonSkin(ui, tab, active ? UiSkin.BtnJade9Slice : UiSkin.BtnInk9Slice);
            tab.Background.color = new Color(1, 1, 1, .01f);
            tab.Label.color = active ? InkWash.Gold : InkWash.Silk;
        }

        private static void CreateStatBar(UiFactory ui, Transform parent, string label, float x, float y, float w, Color fillCol, out Image fillImg, out Text valText)
        {
            AppTheme.Label(ui, parent, label, x, y, 88, 30, 18, BattlePalette.CopperInner);
            Image track = AppTheme.Box(ui, parent, label + "_槽", x + 88, y + 8, 186, 14, new Color(.04f, .09f, .09f, .95f));
            UiSkin.DrawRectBorder(ui, track.rectTransform, "槽边", 0, 0, 186, 14, 1f, BattlePalette.CopperRim);
            fillImg = AppTheme.Box(ui, track.transform, label + "_填", 1, 1, 90, 12, fillCol);
            valText = AppTheme.Label(ui, parent, "", x + 88, y + 20, 224, 22, 16, InkWash.Silk);
        }

        private static void RemoveFlatRim(UiButton btn)
        {
            for (int i = btn.Rect.childCount - 1; i >= 0; i--)
            {
                Transform c = btn.Rect.GetChild(i);
                if (c.name.Contains("边") || c.name.Contains("高光") || c.name.Contains("漆金"))
                {
                    c.gameObject.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(c.gameObject);
                    else UnityEngine.Object.DestroyImmediate(c.gameObject);
                }
            }
        }

        private static Text CareerCell(UiFactory ui, Transform parent, string label, float x, float y, float w)
        {
            AppTheme.Label(ui, parent, label, x, y, w, 26, 18, BattlePalette.CopperInner, TextAnchor.MiddleCenter);
            return AppTheme.Title(ui, parent, "0", x, y + 26, w, 50, 36, InkWash.Silk, TextAnchor.MiddleCenter);
        }

        private static string FactionLabel(string faction)
        {
            if (faction == "shu") return "蜀";
            if (faction == "wei") return "魏";
            if (faction == "wu") return "吴";
            if (faction == "qun") return "群";
            return "汉";
        }
    }
}
