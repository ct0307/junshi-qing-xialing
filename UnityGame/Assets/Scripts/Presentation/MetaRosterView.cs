using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 子项目 B1 全屏绘卷「名将录」：44 将阵营/定位双筛选、三阶质变查阅与个人生涯战绩。
    public static class MetaRosterView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color CardBg = UiFactory.Hex("122E2B");
        private static readonly Color CardSelectedBg = UiFactory.Hex("1E483C");

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            UiSkin.PageBackdrop(ui, root, true);
            Image ground = AppTheme.Box(ui, root, "名将录底色", 0, 0, 1920, 1080, new Color(.024f, .087f, .091f, .92f));
            StageBleed.Attach(ground, true);
            InkWash.Fade(ui, root, "页眉墨韵", 0, 1920, 520, true, true);
            Image bar = AppTheme.Box(ui, root, "绘卷页眉底", 0, 0, 1920, 118, InkWash.Glass);
            StageBleed.Attach(bar, false);

            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, game.ShowMainMenu, InkWash.Glass, 26);
            backBtn.Rect.name = "名将录返回";
            backBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(backBtn.Background, 12);

            string titleText = "名将录 · " + database.Heroes.Count + "将";
            AppTheme.Title(ui, root, titleText, 224, 18, 460, 80, 44, InkWash.Silk);
            int deployedUnique = meta == null ? 0 : meta.CountDeployedUniqueHeroes();
            int totalWins = meta == null || meta.Profile == null ? 0 : meta.Profile.TotalVictories;
            AppTheme.Label(ui, root, "已出阵名将 " + deployedUnique + " / " + database.Heroes.Count + "    ·    累计守关大捷 " + totalWins + " 场",
                700, 32, 1170, 52, 24, InkWash.Gold, TextAnchor.MiddleRight);

            string activeFaction = "all";
            string activeRole = "all";
            HeroDefinition inspected = database.Heroes.Count > 0 ? database.Heroes[0] : null;
            int inspectedTier = 1;

            var factionButtons = new Dictionary<string, UiButton>();
            var roleButtons = new Dictionary<string, UiButton>();
            var heroCards = new Dictionary<string, UiButton>();
            var heroCardBgs = new Dictionary<string, Image>();

            // 右侧详情面板（x=1140..1872, y=144..1034）
            RectTransform detailPanel = AppTheme.Box(ui, root, "名将详情底", 1140, 144, 732, 890, DeepInk).rectTransform;
            UiSkin.DoubleFrame(ui, detailPanel, BattlePalette.Copper, BattlePalette.CopperInner, false, 5);
            Image portraitBg = AppTheme.Box(ui, detailPanel, "立绘衬底", 24, 24, 270, 290, CardBg);
            UiSkin.DrawRectBorder(ui, portraitBg.rectTransform, "立绘铜边", 0, 0, 270, 290, 1.5f, BattlePalette.Copper);
            Image detailPortrait = ui.Box(detailPanel, "名将全身立绘", 26, 26, 266, 286, Color.white, false);
            detailPortrait.preserveAspect = true;

            Image factionTagBg = AppTheme.Box(ui, detailPanel, "阵营徽标底", 316, 28, 76, 40, BattlePalette.FactionShu);
            Text factionTagText = AppTheme.Label(ui, detailPanel, "蜀", 316, 28, 76, 40, 22, InkWash.Silk, TextAnchor.MiddleCenter);
            Text detailName = AppTheme.Title(ui, detailPanel, "", 404, 18, 300, 58, 42, InkWash.Silk);
            Text detailSub = AppTheme.Label(ui, detailPanel, "", 316, 78, 392, 36, 23, InkWash.Gold);
            Text detailStats = AppTheme.Label(ui, detailPanel, "", 316, 118, 392, 124, 20, InkWash.Silk, TextAnchor.UpperLeft);
            Text detailFeature = AppTheme.Label(ui, detailPanel, "", 316, 246, 392, 72, 20, InkWash.Jade, TextAnchor.UpperLeft);

            // 1/2/3 阶切换按钮
            var tierButtons = new UiButton[3];
            Action refreshDetail = null;
            for (int t = 0; t < 3; t++)
            {
                int tierValue = t + 1;
                UiButton tb = AppTheme.Button(ui, detailPanel, tierValue + "阶质变", 24 + t * 232, 336, 218, 52, () =>
                {
                    inspectedTier = tierValue;
                    if (refreshDetail != null) refreshDetail();
                }, InkWash.Ink, 23);
                tb.Rect.name = "名将录阶位_" + tierValue;
                tierButtons[t] = tb;
            }

            Image skillBox = AppTheme.Box(ui, detailPanel, "技能文案底", 24, 402, 684, 298, CardBg);
            UiSkin.DrawRectBorder(ui, skillBox.rectTransform, "技能文案边", 0, 0, 684, 298, 1f, BattlePalette.CopperRim);
            Text detailSkillTitle = AppTheme.Label(ui, detailPanel, "", 42, 414, 648, 40, 25, InkWash.Gold);
            Text detailSkillBody = AppTheme.Label(ui, detailPanel, "", 42, 460, 648, 228, 22, InkWash.Silk, TextAnchor.UpperLeft);

            // 底部个人生涯战绩卡
            Image careerBox = AppTheme.Box(ui, detailPanel, "生涯战绩底", 24, 720, 684, 146, new Color(.06f, .16f, .14f, .96f));
            UiSkin.DrawRectBorder(ui, careerBox.rectTransform, "生涯战绩边", 0, 0, 684, 146, 1.5f, BattlePalette.Copper);
            AppTheme.Label(ui, detailPanel, "个人生涯战绩（跨局累计）", 42, 730, 648, 34, 21, InkWash.Gold);
            Text careerDeployVal = CareerCell(ui, detailPanel, "出阵次数", 42, 770, 200);
            Text careerWinVal = CareerCell(ui, detailPanel, "守关胜场", 266, 770, 200);
            Text careerTier3Val = CareerCell(ui, detailPanel, "达成三阶", 490, 770, 200);
            careerDeployVal.gameObject.name = "名将生涯出阵";
            careerWinVal.gameObject.name = "名将生涯胜场";
            careerTier3Val.gameObject.name = "名将生涯三阶";

            // 左侧可滚动名将网格
            const float gridX = 48f;
            const float gridY = 278f;
            const float gridW = 1062f;
            const float gridH = 756f;
            const int cols = 4;
            const float cardW = 248f;
            const float cardH = 154f;
            const float gapX = 16f;
            const float gapY = 16f;

            RectTransform scrollRoot = ui.Rect(root, "名将录滚动区", gridX, gridY, gridW, gridH);
            Image listBg = AppTheme.Box(ui, scrollRoot, "名将列表底", 0, 0, gridW, gridH, new Color(.04f, .12f, .11f, .72f));
            listBg.raycastTarget = true;
            UiSkin.DrawRectBorder(ui, scrollRoot, "名将列表边", 0, 0, gridW, gridH, 1.5f, BattlePalette.CopperRim);
            RectTransform viewport = ui.Rect(scrollRoot, "视口", 6, 6, gridW - 12, gridH - 12);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = ui.Rect(viewport, "内容", 0, 0, gridW - 12, gridH - 12);
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48f;
            scroll.viewport = viewport;
            scroll.content = content;

            Text countLabel = AppTheme.Label(ui, root, "", 860, 144, 250, 50, 22, InkWash.Gold, TextAnchor.MiddleRight);
            Text emptyFilterLabel = AppTheme.Label(ui, scrollRoot, "当前筛选条件下暂无符合武将", 20, 260, gridW - 40, 80, 26, InkWash.Gold, TextAnchor.MiddleCenter);
            emptyFilterLabel.gameObject.SetActive(false);

            refreshDetail = () =>
            {
                if (inspected == null) return;
                Sprite pSprite = ui.LoadSprite(inspected.SpriteId);
                detailPortrait.sprite = pSprite;
                detailPortrait.color = pSprite == null ? Color.clear : Color.white;
                Color fCol = BattlePalette.FactionColor(inspected.Faction);
                factionTagBg.color = fCol;
                factionTagText.text = FactionLabel(inspected.Faction);
                detailName.text = inspected.Name;
                detailSub.text = (inspected.Title ?? "") + "  ·  " + (inspected.Role ?? "");

                HeroGrowthProfile growth = HeroGrowth.Resolve(inspected, inspectedTier);
                float dmg = inspected.Damage * (growth != null ? growth.DamageMultiplier : 1f);
                float range = inspected.Range * (growth != null ? growth.MaximumRangeMultiplier : 1f);
                float cd = inspected.SkillCooldown > 0 ? inspected.SkillCooldown : inspected.AttackInterval;
                detailStats.text =
                    "招募军饷：" + inspected.Cost + "    射程：" + Mathf.RoundToInt(range) + "\n" +
                    "攻击基准：" + dmg.ToString("0.#") + "    技能节奏：" + cd.ToString("0.##") + "秒\n" +
                    "适用场景：" + (string.IsNullOrEmpty(inspected.SelectionUseCase) ? "通用守线" : inspected.SelectionUseCase);
                detailFeature.text = "定位特色：" + (inspected.SelectionFeature ?? inspected.Description ?? "");

                for (int t = 0; t < 3; t++)
                {
                    bool active = inspectedTier == t + 1;
                    tierButtons[t].Background.color = active ? BattlePalette.Jade : InkWash.Ink;
                    tierButtons[t].Label.color = active ? InkWash.Gold : InkWash.Silk;
                }

                detailSkillTitle.text = inspectedTier == 1 ? "一阶 · 初阵核心机制" : inspectedTier == 2 ? "二阶 · 战法进阶质变" : "三阶 · 无双完全形态";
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

                foreach (KeyValuePair<string, Image> kv in heroCardBgs)
                    kv.Value.color = kv.Key == inspected.Id ? CardSelectedBg : CardBg;
            };

            Action layoutGrid = () =>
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
                    UiFactory.Move(card.Rect, 10f + col * (cardW + gapX), 10f + row * (cardH + gapY));
                    idx++;
                }
                int rows = Mathf.Max(1, Mathf.CeilToInt(idx / (float)cols));
                float contentH = Mathf.Max(gridH - 12f, 20f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                content.sizeDelta = new Vector2(gridW - 12f, contentH);
                scroll.verticalNormalizedPosition = 1f;
                countLabel.text = "当前显示 " + idx + " / " + database.Heroes.Count + " 将";
                emptyFilterLabel.gameObject.SetActive(idx == 0);
                detailPanel.gameObject.SetActive(idx > 0);

                foreach (KeyValuePair<string, UiButton> kv in factionButtons)
                {
                    bool act = kv.Key == activeFaction;
                    Color baseCol = kv.Key == "all" ? BattlePalette.Jade : BattlePalette.FactionColor(kv.Key);
                    kv.Value.Background.color = act ? baseCol : InkWash.Ink;
                    kv.Value.Label.color = act ? InkWash.Gold : InkWash.Silk;
                }
                foreach (KeyValuePair<string, UiButton> kv in roleButtons)
                {
                    bool act = kv.Key == activeRole;
                    kv.Value.Background.color = act ? BattlePalette.CopperRim : InkWash.Ink;
                    kv.Value.Label.color = act ? InkWash.Silk : InkWash.Gold;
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
                UiButton btn = AppTheme.Button(ui, root, factionLabels[f], 48 + f * 124, 144, 112, 54, () =>
                {
                    activeFaction = fid;
                    layoutGrid();
                }, InkWash.Ink, 24);
                btn.Rect.name = "名将录阵营_" + fid;
                factionButtons[fid] = btn;
            }

            // 定位筛选按钮
            string[] roleIds = { "all", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" };
            string[] roleLabels = { "全定位", "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" };
            for (int r = 0; r < roleIds.Length; r++)
            {
                string rid = roleIds[r];
                UiButton btn = AppTheme.Button(ui, root, roleLabels[r], 48 + r * 178, 210, 166, 50, () =>
                {
                    activeRole = rid;
                    layoutGrid();
                }, InkWash.Ink, 21);
                btn.Rect.name = "名将录定位_" + rid;
                roleButtons[rid] = btn;
            }

            // 构建 44 张名将卡片
            for (int i = 0; i < database.Heroes.Count; i++)
            {
                HeroDefinition hero = database.Heroes[i];
                UiButton card = AppTheme.Button(ui, content, "", 0, 0, cardW, cardH, () =>
                {
                    inspected = hero;
                    inspectedTier = 1;
                    refreshDetail();
                }, CardBg, 22);
                card.Rect.name = "名将卡_" + hero.Id;
                heroCards[hero.Id] = card;
                heroCardBgs[hero.Id] = card.Background;

                AppTheme.Box(ui, card.Rect, "阵营色条", 0, 0, 8, cardH, BattlePalette.FactionColor(hero.Faction));
                Image pImg = ui.Box(card.Rect, "头像", 18, 16, 102, 122, Color.white, false);
                pImg.sprite = ui.LoadSprite(UiFactory.PortraitPath(hero.Id)) ?? ui.LoadSprite(hero.SpriteId);
                pImg.preserveAspect = true;

                AppTheme.Title(ui, card.Rect, hero.Name, 128, 16, 112, 38, 26, InkWash.Silk);
                AppTheme.Label(ui, card.Rect, hero.Role ?? "", 128, 56, 112, 30, 18, InkWash.Gold);
                HeroCareerStat stat = meta == null ? null : meta.GetHeroStat(hero.Id);
                int wins = stat == null ? 0 : stat.VictoryCount;
                int deploys = stat == null ? 0 : stat.DeployCount;
                AppTheme.Label(ui, card.Rect, deploys > 0 ? "出阵 " + deploys + " · 胜 " + wins : "尚未出阵",
                    128, 96, 112, 42, 17, deploys > 0 ? InkWash.Jade : BattlePalette.CopperInner, TextAnchor.MiddleLeft);
            }

            layoutGrid();
        }

        private static Text CareerCell(UiFactory ui, Transform parent, string label, float x, float y, float w)
        {
            AppTheme.Label(ui, parent, label, x, y, w, 28, 19, BattlePalette.CopperInner, TextAnchor.MiddleCenter);
            return AppTheme.Title(ui, parent, "0", x, y + 30, w, 50, 36, InkWash.Silk, TextAnchor.MiddleCenter);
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
