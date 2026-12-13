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

        private void Header(Transform root, string title, string subtitle, System.Action back)
        {
            UiSkin.PageBackdrop(ui, root, false);
            AppTheme.Box(ui, root, "页眉铜线", 40, 151, 1840, 2, BattlePalette.Copper);
            AppTheme.Box(ui, root, "页眉内细线", 40, 155, 1840, 1, BattlePalette.CopperInner);
            UiButton backBtn = AppTheme.Button(ui, root, "‹ 返回", 45, 36, 155, 68, back, BattlePalette.Mist, 26);
            UiFactory.ExpandHitArea(backBtn.Background, 12);
            AppTheme.Title(ui, root, title, 235, 20, 1250, 70, 44);
            AppTheme.Label(ui, root, subtitle, 239, 88, 1470, 36, 22, BattlePalette.Muted);
        }

        public void Main(RectTransform root)
        {
            UiSkin.PageBackdrop(ui, root, true);
            // 左侧半透宣纸卷轴主卡，留足右侧视域完整呈现青绿雄关与三名将三层景深。
            Image titlePanel = AppTheme.Box(ui, root, "题字留白", 64, 158, 772, 748, new Color(.98f, .965f, .925f, .88f));
            UiSkin.DoubleFrame(ui, titlePanel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, true, 6);
            AppTheme.Box(ui, titlePanel.transform, "题字顶玉条", 0, 0, 772, 5, BattlePalette.Jade);
            AppTheme.Box(ui, root, "题字铜线", 118, 654, 460, 2, BattlePalette.Copper);
            UiSkin.SealBadge(ui, root, "题签", "令", 116, 198, 70, 88, BattlePalette.Danger, 45);
            AppTheme.Title(ui, root, "军师请下令", 114, 294, 690, 134, 92);
            AppTheme.Label(ui, root, "三国名将 · 布阵守城", 118, 434, 670, 52, 36, BattlePalette.Danger);
            AppTheme.Label(ui, root, "军师一声令，名将守山河。\n遣十位演义名将排兵布阵、审时升阶，守住五处关山。",
                118, 500, 676, 130, 28, BattlePalette.Ink, TextAnchor.UpperLeft);

            // 精炼特性胶囊：提升首屏完成度与信息层次。
            DrawAttributePill(root, "五处关山", 118, 600, 134, 36, BattlePalette.Mist, BattlePalette.Jade);
            DrawAttributePill(root, "廿五名将", 264, 600, 134, 36, BattlePalette.Mist, BattlePalette.Jade);
            DrawAttributePill(root, "纯离线单机", 410, 600, 152, 36, BattlePalette.Mist, BattlePalette.Muted);

            UiButton startBtn = AppTheme.Button(ui, root, "开始推演  ›", 118, 690, 440, 104, game.ShowLevels, BattlePalette.Danger, 38);
            UiFactory.ExpandHitArea(startBtn.Background, 12);
            AppTheme.Label(ui, root, "每局最多十将 · 同关敌将不可选 · 纪录本机保存", 120, 822, 670, 42, 22, BattlePalette.Muted);

            // 右侧前景三名将错落站位，坐落在青绿雄关山道下方，与远景城楼形成电影级三层构图。
            string[] ids = { "guan_yu", "zhao_yun", "zhuge_liang" };
            float[] xs = { 916f, 1172f, 1430f };
            float[] ys = { 548f, 476f, 558f };
            for (int i = 0; i < ids.Length; i++)
            {
                HeroDefinition hero = database.FindHero(ids[i]);
                if (hero == null) continue;
                float x = xs[i];
                float y = ys[i];
                ui.Circle(root, "主菜单接地阴影_" + hero.Id, x + 84, y + 340, 216, 30,
                    new Color(.05f, .12f, .09f, .14f));
                ui.Picture(root, hero.SpriteId, x, y, 384, 384);
            }

            // 右上角常驻极简音量图标按钮，保留节点名 "声音设置" 供流程与集成检查定位。
            UiButton audioBtn = AppTheme.Button(ui, root, "", 1796, 40, 76, 76, game.ShowAudioSettings, new Color(.98f, .965f, .925f, .92f), 24);
            audioBtn.Rect.name = "声音设置";
            UiFactory.ExpandHitArea(audioBtn.Background, 14);
            UiSkin.Icon(ui, audioBtn.Rect, UiSkin.IconAudioPath, 20, 20, 36, BattlePalette.Ink, "音量图标");
        }

        public void Levels(RectTransform root)
        {
            Header(root, "选择战役", "左右滑动浏览五处关山；点击卡片查看敌情并备战。", game.ShowMainMenu);
            IList<LevelDefinition> levels = game.CampaignLevels;
            int count = levels.Count;

            // 横向 ScrollRect + RectMask2D：单卡宽 500px，手机横屏一屏清晰露出 ~3.4 张卡片。
            RectTransform viewport = ui.Rect(root, "战役滑动视口", 44, 184, 1832, 764);
            Image vpHit = viewport.gameObject.AddComponent<Image>();
            vpHit.color = new Color(1, 1, 1, 0);
            vpHit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = .12f;
            scroll.scrollSensitivity = 48f;

            const float cardW = 500f;
            const float cardH = 736f;
            const float gap = 28f;
            float contentW = Mathf.Max(1832f, count * cardW + Mathf.Max(0, count - 1) * gap + 24f);
            RectTransform content = ui.Rect(viewport, "战役卡片容器", 0, 0, contentW, 764);
            scroll.content = content;

            for (int i = 0; i < count; i++)
            {
                LevelDefinition level = levels[i];
                float x = 12f + i * (cardW + gap);
                UiButton card = AppTheme.Button(ui, content, "", x, 14f, cardW, cardH, () => game.ShowIntel(level), BattlePalette.Card);
                card.Rect.name = "战役卡_" + level.Id;
                UiSkin.DoubleFrame(ui, card.Rect, BattlePalette.Copper, BattlePalette.CopperInner, true, 5);

                // 放大地图缩略图占比（490x286），直观展示路线与地貌。
                ui.Picture(card.Rect, level.MapResource, 5, 5, cardW - 10, 286);
                AppTheme.Box(ui, card.Rect, "地图底线", 5, 292, cardW - 10, 1, BattlePalette.CopperInner);

                bool cleared = game.Progress.IsCleared(level.Id);
                if (cleared)
                {
                    // 已通关改为地图右上角朱砂印章，避免底部实心色条与按钮混淆。
                    Image seal = UiSkin.SealBadge(ui, card.Rect, "已通关印章", "已通", cardW - 108, 16, 90, 56, BattlePalette.Danger, 24);
                    seal.rectTransform.pivot = new Vector2(.5f, .5f);
                    seal.rectTransform.anchoredPosition = new Vector2(cardW - 63, -44);
                    seal.rectTransform.localRotation = Quaternion.Euler(0, 0, 10f);
                }

                string number = "第" + (i + 1) + "局" + (level.Id == "huangjin" ? " · 推荐首战" : "");
                AppTheme.Label(ui, card.Rect, number, 28, 306, cardW - 56, 38, 25, BattlePalette.Danger);
                AppTheme.Title(ui, card.Rect, level.Name, 26, 348, cardW - 52, 70, 44, BattlePalette.Ink);
                AppTheme.Label(ui, card.Rect, level.Subtitle, 28, 420, cardW - 56, 66, 26, BattlePalette.Ink);
                AppTheme.Label(ui, card.Rect,
                    "敌将：" + BossNames(level) + "\n" + level.Waves.Count + "波敌军 · " +
                    (DeploymentRules.Active(level) ? "区域自由布阵" : level.Slots.Count + "处玉石阵台"),
                    28, 494, cardW - 56, 74, 24, BattlePalette.Muted);

                // 仅保留核心 2 行战绩：竞速最快 + 城防最佳，移除冗余空行。
                RaceRecord race = game.Progress.GetRaceRecord(level.Id, BattleSession.ResolveRuleVersion(level, true));
                Text fastest = AppTheme.Label(ui, card.Rect,
                    "竞速最快  " + (race == null ? "—" : BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0)),
                    28, 580, cardW - 56, 36, 24, BattlePalette.Ink);
                fastest.gameObject.name = "关卡最快";

                string bestCastle = cleared
                    ? "城防最佳  " + game.Progress.GetBestCastle(level.Id) + " / " + level.CastleMaxHealth
                    : "城防最佳  尚未通关";
                Text castleBest = AppTheme.Label(ui, card.Rect, bestCastle, 28, 620, cardW - 56, 36, 24,
                    cleared ? BattlePalette.Jade : BattlePalette.Muted);
                castleBest.gameObject.name = "关卡城防最佳";

                // 底部统一为清晰交互提示条。
                AppTheme.Box(ui, card.Rect, "进入指引条", 24, 672, cardW - 48, 44, cleared ? BattlePalette.Mist : BattlePalette.Jade);
                AppTheme.Label(ui, card.Rect, cleared ? "再战推演  ›" : "查看敌情  ›",
                    26, 672, cardW - 52, 44, 23, cleared ? BattlePalette.Jade : BattlePalette.Silk, TextAnchor.MiddleCenter);
            }

            AppTheme.Label(ui, root, "竞速资格：守关成功且全部敌将击退；本机离线保存纪录。",
                60, 972, 1800, 44, 24, BattlePalette.Muted, TextAnchor.MiddleCenter);
        }

        public void Intel(RectTransform root, LevelDefinition level)
        {
            Header(root, level.Name + " · 敌将情报", level.Subtitle, game.ShowLevels);
            Image map = AppTheme.Box(ui, root, "地形预览", 40, 184, 1070, 696, BattlePalette.Card);
            UiSkin.DoubleFrame(ui, map.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, true, 5);
            ui.Picture(map.transform, level.MapResource, 8, 8, 1054, 593);
            BuildTacticalMapOverlay(map.transform, level, 8f, 8f, 1054f, 593f);

            AppTheme.Label(ui, map.transform,
                level.Theme + "  ·  " + level.Routes.Count + "条敌军路线  ·  " +
                (DeploymentRules.Active(level) ? "区域自由布阵" : level.Slots.Count + "处玉石阵台"),
                25, 616, 1020, 60, 27, BattlePalette.Jade, TextAnchor.MiddleCenter);

            RaceRecord race = game.Progress.GetRaceRecord(level.Id, BattleSession.ResolveRuleVersion(level, true));
            AppTheme.Label(ui, root,
                "竞速最快 " + (race == null ? "— · 全部敌将击退后建立" : BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0)) +
                "\n" + level.Story, 50, 896, 1050, 140, 25, BattlePalette.Ink);

            AppTheme.Title(ui, root, "本关敌将", 1134, 184, 720, 56, 36, BattlePalette.Danger);
            int bossCount = Mathf.Max(1, level.BossHeroIds.Count);
            float availableBossH = 492f;
            float rowHeight = Mathf.Min(196f, availableBossH / bossCount);
            for (int i = 0; i < level.BossHeroIds.Count; i++)
            {
                string id = level.BossHeroIds[i];
                HeroDefinition hero = database.FindHero(id);
                EnemyDefinition enemy = database.Enemies.Find(e => e.IsBoss && e.CharacterId == id);
                float y = 250 + i * rowHeight;
                float cardH = rowHeight - 14f;
                Image bossCard = AppTheme.Box(ui, root, "敌将情报", 1134, y, 720, cardH, BattlePalette.Card);
                UiSkin.DoubleFrame(ui, bossCard.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, true, 4);
                float portraitSize = Mathf.Min(128f, cardH - 24f);
                UiSkin.PortraitBox(ui, bossCard.transform, UiFactory.PortraitPath(id), 14, (cardH - portraitSize) * .5f, portraitSize, portraitSize);
                float tx = 28 + portraitSize;
                AppTheme.Title(ui, bossCard.transform, hero == null ? id : hero.Name, tx, 12, 220, 44, 32, BattlePalette.Ink);

                // 醒目属性胶囊：基础生命 + 抵城损失。
                if (enemy != null)
                {
                    DrawAttributePill(bossCard.transform, "生命 " + Mathf.RoundToInt(enemy.MaxHealth),
                        tx + 190, 14, 166, 36, BattlePalette.Mist, BattlePalette.Ink);
                    DrawAttributePill(bossCard.transform, "抵城 -" + enemy.CastleDamage + "防",
                        tx + 366, 14, 152, 36, new Color(BattlePalette.Danger.r, BattlePalette.Danger.g, BattlePalette.Danger.b, .14f), BattlePalette.Danger);
                }

                string skillDesc = enemy == null ? "守关强敌" : BossSkill(enemy.Skill);
                AppTheme.Label(ui, bossCard.transform, skillDesc, tx, 60, 720 - tx - 14, Mathf.Max(52, cardH - 68), 21, BattlePalette.Muted, TextAnchor.UpperLeft);
            }

            // 独立「本关军备」小卡片：整理初始军饷、秒收入与胜负说明，填补右侧中下部留白。
            Image supplyCard = AppTheme.Box(ui, root, "本关军备卡", 1134, 756, 720, 190, BattlePalette.Card);
            UiSkin.DoubleFrame(ui, supplyCard.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, true, 4);
            AppTheme.Title(ui, supplyCard.transform, "本关军备", 22, 12, 220, 40, 26, BattlePalette.Jade);
            UiSkin.Icon(ui, supplyCard.transform, UiSkin.IconGoldPath, 24, 62, 30, BattlePalette.Copper, "军备军饷图");
            AppTheme.Label(ui, supplyCard.transform, "初始军饷 " + level.InitialGold + "  ·  每进军秒 +" + level.IncomePerSecond,
                62, 58, 410, 38, 24, BattlePalette.Ink);
            UiSkin.Icon(ui, supplyCard.transform, UiSkin.IconCastlePath, 480, 62, 30, BattlePalette.Jade, "军备城防图");
            AppTheme.Label(ui, supplyCard.transform, "城防上限 " + level.CastleMaxHealth, 518, 58, 184, 38, 24, BattlePalette.Ink);
            AppTheme.Label(ui, supplyCard.transform,
                "本关敌将不可加入己方 · 守完全部波次且城防仍存即通关；击退全部敌将计入竞速。",
                22, 110, 676, 68, 21, BattlePalette.Muted, TextAnchor.UpperLeft);

            UiButton goRoster = AppTheme.Button(ui, root, "前往选将  ›", 1320, 968, 534, 78, () => game.ShowRoster(level));
            UiFactory.ExpandHitArea(goRoster.Background, 10);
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

        public void Roster(RectTransform root, LevelDefinition level, IList<string> previousRoster = null)
        {
            Header(root, "战前选将", "点卡片看详情，点右侧圆钮上阵/移出；每局最多10人，同关敌将不可选。", () => game.ShowIntel(level));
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
            Dictionary<string, Text> roles = new Dictionary<string, Text>();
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

            // 右侧出阵概览与详情面板。
            Image overviewPanel = AppTheme.Box(ui, root, "出阵概览纸面", 1446, 178, 424, 756, BattlePalette.Card);
            UiSkin.DoubleFrame(ui, overviewPanel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, true, 5);
            Text count = AppTheme.Label(ui, root, "", 1468, 190, 380, 62, 38, BattlePalette.Jade);
            Text hint = AppTheme.Label(ui, root,
                autoFilledFirstPlay ? "已默认带入黄巾推荐阵容，可直接开战或自由调整。" : "点击名将查看详情，点击右侧圆钮编入阵容。",
                1468, 258, 380, 88, 23, BattlePalette.Muted);

            // 底部阵营羁绊徽章预览（对齐战斗页阵营徽章风格，如「魏 0/2」）。
            RectTransform synergyBar = ui.Rect(root, "名单军势徽章栏", 620, 982, 796, 68);
            string[] factionKeys = { "wei", "shu", "wu", "qun" };
            for (int f = 0; f < factionKeys.Length; f++)
            {
                string fk = factionKeys[f];
                Image pill = AppTheme.Box(ui, synergyBar, "军势预览_" + fk, f * 184, 8, 172, 52, BattlePalette.Mist);
                UiSkin.DrawRectBorder(ui, pill.rectTransform, "军势边", 0, 0, 172, 52, 1.5f, BattlePalette.CopperInner);
                Text lbl = AppTheme.Label(ui, pill.transform, "", 6, 0, 160, 52, 22, BattlePalette.Ink, TextAnchor.MiddleCenter);
                synergyPills[fk] = pill;
                synergyTexts[fk] = lbl;
            }
            Text armyPreview = AppTheme.Label(ui, root, "", 620, 1046, 796, 26, 16, BattlePalette.Muted);
            armyPreview.gameObject.name = "名单军势预览";

            Image detailBox = AppTheme.Box(ui, root, "选将详情底", 1462, 434, 392, 462, BattlePalette.Silk);
            UiSkin.DrawRectBorder(ui, detailBox.rectTransform, "选将详情框", 0, 0, 392, 462, 1.5f, BattlePalette.CopperInner);
            RectTransform detailViewport = ui.Rect(root, "选将详情视口", 1466, 438, 384, 454);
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
            RectTransform detailContent = ui.Rect(detailViewport, "选将详情内容", 0, 0, 384, 640);
            detailScroll.content = detailContent;
            Text detail = RosterText(detailContent, "选将详情", "", 6, 32, 19, BattlePalette.Ink);
            Text feature = RosterText(detailContent, "选将特点", "", 40, 54, 17, BattlePalette.Ink);
            Text metrics = RosterText(detailContent, "选将数值", "", 96, 100, 16, BattlePalette.Ink);
            Text damageNote = RosterText(detailContent, "选将数值口径", "", 198, 42, 14, BattlePalette.Muted);
            Text strength = RosterText(detailContent, "选将优点", "", 246, 50, 16, BattlePalette.Jade);
            Text limitation = RosterText(detailContent, "选将局限", "", 300, 50, 16, BattlePalette.Danger);
            Text useCase = RosterText(detailContent, "选将适合", "", 354, 50, 16, BattlePalette.Ink);
            Text timing = RosterText(detailContent, "选将出手节奏", "", 414, 86, 16, BattlePalette.Ink);
            Text growth = RosterText(detailContent, "选将成长说明", "", 506, 120, 16, BattlePalette.Muted);
            AppTheme.Label(ui, root, "上滑查看出手节奏与三阶成长", 1462, 902, 392, 26, 15, BattlePalette.Muted, TextAnchor.MiddleCenter);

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
                    bool isSelectedHero = selected.Contains(focus.Key);
                    bool isInspected = inspected != null && focus.Key == inspected.Id;
                    focus.Value.enabled = isSelectedHero || isInspected;
                    focus.Value.effectColor = isInspected ? UiFactory.Gold : BattlePalette.Jade;
                    focus.Value.effectDistance = isInspected ? new Vector2(4f, -4f) : new Vector2(3f, -3f);
                }
                foreach (KeyValuePair<int, UiButton> tier in tiers)
                {
                    bool active = tier.Key == inspectedLevel;
                    tier.Value.Background.color = active ? BattlePalette.Jade : BattlePalette.Mist;
                    tier.Value.Label.color = active ? BattlePalette.Silk : BattlePalette.Ink;
                }
                if (inspected == null) return;
                detail.color = BattlePalette.Ink;
                detail.text = inspected.Name + " · " + FactionTitle(inspected.Faction) + " · " + inspected.Role + " · " + inspectedLevel + "阶";
                feature.text = "特点  " + (inspected.SelectionFeature ?? inspected.Description);
                string timingText = inspected.Skill == "ambush" ? "入区触发/每敌1次" :
                    inspected.SkillCooldown.ToString("0.##", CultureInfo.InvariantCulture) + "秒特色冷却";
                metrics.text = "招募 " + inspected.Cost + " · 射界 " + Mathf.RoundToInt(BattleSession.GetMaximumRange(inspected, inspectedLevel)) +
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
            };

            for (int tier = 1; tier <= 3; tier++)
            {
                int capturedTier = tier;
                UiButton preview = AppTheme.Button(ui, root, tier + "阶", 1468 + (tier - 1) * 130, 356, 118, 66,
                    () => { inspectedLevel = capturedTier; detailScroll.verticalNormalizedPosition = 1; inspect(); }, BattlePalette.Mist, 25);
                preview.Rect.name = "选将成长" + tier;
                UiFactory.ExpandHitArea(preview.Background, 6);
                tiers[tier] = preview;
            }

            // 左侧纵向 ScrollRect + 4 列大卡片网格（单卡高 166px >= 150px，手机每屏约展示 3~4 行）。
            RectTransform gridViewport = ui.Rect(root, "选将滑动视口", 44, 240, 1384, 718);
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
            RectTransform gridContent = ui.Rect(gridViewport, "选将网格内容", 0, 0, 1384, 718);
            gridScroll.content = gridContent;

            UiButton begin = null;
            System.Action layoutGrid = () =>
            {
                const int cols = 4;
                const float cardW = 326f;
                const float cardH = 166f;
                const float gapX = 16f;
                const float gapY = 16f;
                int visibleIdx = 0;
                foreach (HeroDefinition hero in database.Heroes)
                {
                    UiButton card;
                    if (!cards.TryGetValue(hero.Id, out card)) continue;
                    bool show = activeFilter == "all" || hero.Faction == activeFilter;
                    card.Rect.gameObject.SetActive(show);
                    if (!show) continue;
                    int col = visibleIdx % cols;
                    int row = visibleIdx / cols;
                    UiFactory.Move(card.Rect, 8f + col * (cardW + gapX), 8f + row * (cardH + gapY));
                    visibleIdx++;
                }
                int rows = Mathf.Max(1, Mathf.CeilToInt(visibleIdx / (float)cols));
                float contentH = Mathf.Max(718f, 16f + rows * cardH + Mathf.Max(0, rows - 1) * gapY);
                gridContent.sizeDelta = new Vector2(1384f, contentH);
                gridScroll.verticalNormalizedPosition = 1f;

                foreach (KeyValuePair<string, UiButton> pair in filterButtons)
                {
                    bool active = pair.Key == activeFilter;
                    Color baseCol = pair.Key == "all" ? BattlePalette.Jade : BattlePalette.FactionColor(pair.Key);
                    pair.Value.Background.color = active ? baseCol : BattlePalette.Mist;
                    pair.Value.Label.color = active ? BattlePalette.Silk : BattlePalette.Ink;
                }
            };

            // 顶部阵营快捷筛选条（全部 / 魏 / 蜀 / 吴 / 群）。
            string[] filterIds = { "all", "wei", "shu", "wu", "qun" };
            string[] filterNames = { "全部", "魏", "蜀", "吴", "群" };
            for (int f = 0; f < filterIds.Length; f++)
            {
                string capturedFilter = filterIds[f];
                UiButton fBtn = AppTheme.Button(ui, root, filterNames[f], 50 + f * 124, 176, 112, 52, () =>
                {
                    activeFilter = capturedFilter;
                    layoutGrid();
                }, BattlePalette.Mist, 24);
                fBtn.Rect.name = "筛选阵营_" + capturedFilter;
                UiFactory.ExpandHitArea(fBtn.Background, 4, 10, 4, 10);
                filterButtons[capturedFilter] = fBtn;
            }
            AppTheme.Label(ui, root, "上下滑览全部 25 位名将 · 点击圆钮切换上阵", 686, 182, 720, 40, 21, BattlePalette.Muted);

            System.Action refresh = () =>
            {
                count.text = "已选 " + selected.Count + " / 10";
                string prediction = "名单可达：";
                foreach (string faction in factionKeys)
                {
                    int members = 0;
                    foreach (string id in selected) if (database.FindHero(id).Faction == faction) members++;
                    int tier = FactionRules.GetTier(members);
                    int nextTarget = members < 2 ? 2 : members < 4 ? 4 : 6;
                    Color fCol = BattlePalette.FactionColor(faction);
                    synergyPills[faction].color = tier > 0 ? fCol : BattlePalette.Mist;
                    synergyTexts[faction].color = tier > 0 ? BattlePalette.Silk : BattlePalette.Ink;
                    synergyTexts[faction].text = FactionTitle(faction) + " " + members + "/" + nextTarget + (tier > 0 ? " ✓" : "");
                    prediction += FactionTitle(faction) + (tier > 0 ? tier + "人档" : "未成") + "  ";
                }
                armyPreview.text = prediction + "（实际招募生效）";
                if (begin != null) begin.Button.interactable = selected.Count > 0;
                foreach (HeroDefinition hero in database.Heroes)
                {
                    if (!cards.ContainsKey(hero.Id)) continue;
                    bool excluded = level.BossHeroIds.Contains(hero.Id);
                    bool active = selected.Contains(hero.Id);
                    cards[hero.Id].Background.color = excluded ? Color.Lerp(BattlePalette.Mist, BattlePalette.Line, .45f)
                        : active ? new Color(.90f, .96f, .89f, 1f) : BattlePalette.Card;
                    states[hero.Id].text = excluded ? "本关敌将" : active ? "已入阵容" : "饷 " + hero.Cost;
                    choices[hero.Id].Label.text = excluded ? "禁选" : active ? "✓" : "+";
                    choices[hero.Id].Label.fontSize = excluded ? 22 : 38;
                    choices[hero.Id].Label.rectTransform.localRotation = Quaternion.Euler(0, 0, excluded ? 12f : 0f);
                    choices[hero.Id].Background.color = Color.clear;
                    if (choiceCircles.ContainsKey(hero.Id))
                    {
                        choiceCircles[hero.Id].gameObject.SetActive(!excluded);
                        choiceCircles[hero.Id].color = active ? BattlePalette.Jade : BattlePalette.Mist;
                    }
                    choices[hero.Id].Label.color = excluded ? BattlePalette.Danger : active ? BattlePalette.Silk : BattlePalette.Jade;
                    if (forbiddenFrames.ContainsKey(hero.Id)) forbiddenFrames[hero.Id].SetActive(excluded);
                    if (portraits.ContainsKey(hero.Id)) portraits[hero.Id].color = excluded ? new Color(.78f, .76f, .72f, .55f) : Color.white;
                    states[hero.Id].color = excluded ? BattlePalette.Danger : active ? BattlePalette.Jade : BattlePalette.Muted;
                    names[hero.Id].color = excluded ? BattlePalette.Muted : BattlePalette.Ink;
                    roles[hero.Id].color = excluded ? BattlePalette.Muted : BattlePalette.Ink;
                }
                inspect();
            };

            for (int i = 0; i < database.Heroes.Count; i++)
            {
                HeroDefinition hero = database.Heroes[i];
                UiButton card = AppTheme.Button(ui, gridContent, "", 0, 0, 326, 166, () =>
                {
                    inspected = hero;
                    inspectedLevel = 1;
                    detailScroll.verticalNormalizedPosition = 1;
                    inspect();
                    GameAudio.Button();
                }, BattlePalette.Card, 28, false);
                card.Rect.name = "选将卡_" + hero.Id;
                UiSkin.DoubleFrame(ui, card.Rect, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
                ui.Border(card.Background, BattlePalette.Jade, 3.5f);
                focuses[hero.Id] = card.Background.GetComponent<Outline>();
                focuses[hero.Id].enabled = false;

                portraits[hero.Id] = UiSkin.PortraitBox(ui, card.Rect, UiFactory.PortraitPath(hero.Id), 10, 34, 84, 96);
                names[hero.Id] = AppTheme.Title(ui, card.Rect, hero.Name, 102, 14, 140, 44, 32, BattlePalette.Ink);
                Color fColor = BattlePalette.FactionColor(hero.Faction);
                Image fSeal = ui.Box(card.Rect, "阵营印_" + hero.Id, 266, 12, 48, 34,
                    new Color(fColor.r, fColor.g, fColor.b, .14f), false);
                UiSkin.DrawRectBorder(ui, fSeal.rectTransform, "阵营印框", 0, 0, 48, 34, 1f, fColor);
                Text factionMark = AppTheme.Label(ui, card.Rect, FactionTitle(hero.Faction), 266, 12, 48, 34, 22, fColor, TextAnchor.MiddleCenter);
                factionMark.gameObject.name = "阵营_" + hero.Id;

                float roleY = 16 + names[hero.Id].rectTransform.rect.height + 4;
                roles[hero.Id] = AppTheme.Label(ui, card.Rect, hero.Role, 102, roleY, 124, 36, 24, BattlePalette.Ink);
                float stateY = roleY + roles[hero.Id].rectTransform.rect.height + 6;
                states[hero.Id] = AppTheme.Label(ui, card.Rect, "", 102, stateY, 124, 36, 23, BattlePalette.Muted);

                // 右下角圆形上阵/移出大热区按钮（内部圆底装饰，Button 本体保持无 sprite 以兼容样式检查）。
                UiButton choiceBtn = ui.Button(card.Rect, "+", 226, 66, 88, 88, () =>
                {
                    bool rejected = false;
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
                UiFactory.ExpandHitArea(choiceBtn.Background, 10);
                Image circleBg = ui.Circle(choiceBtn.Rect, "圆钮底框", 8, 8, 72, 72, BattlePalette.Mist);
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

            UiButton recBtn = AppTheme.Button(ui, root, "推荐阵容", 50, 984, 270, 66, () =>
            {
                selected.Clear();
                foreach (string id in level.RecommendedRoster)
                    if (selected.Count < 10 && !selected.Contains(id) && !level.BossHeroIds.Contains(id) && database.FindHero(id) != null) selected.Add(id);
                if (selected.Count == 0)
                    foreach (HeroDefinition hero in database.Heroes)
                        if (selected.Count < 10 && !level.BossHeroIds.Contains(hero.Id)) selected.Add(hero.Id);
                hint.text = "已采用推荐阵容，可继续调整。";
                refresh();
            }, BattlePalette.Mist, 26);
            UiFactory.ExpandHitArea(recBtn.Background, 8);

            UiButton clearBtn = AppTheme.Button(ui, root, "清空阵容", 336, 984, 240, 66, () => { selected.Clear(); refresh(); }, BattlePalette.Mist, 26);
            UiFactory.ExpandHitArea(clearBtn.Background, 8);

            begin = AppTheme.Button(ui, root, "进入沙盘  ›", 1450, 968, 416, 80, () => game.BeginBattle(level, selected));
            UiFactory.ExpandHitArea(begin.Background, 10);

            layoutGrid();
            refresh();
        }

        private Text RosterText(RectTransform parent, string name, string value, float y, float height, int size, Color color)
        {
            Text label = AppTheme.Label(ui, parent, value, 10, y, 364, height, size, color, TextAnchor.UpperLeft);
            label.gameObject.name = name;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static string FormatPreviewDamage(float amount)
        { return amount.ToString("0.#", CultureInfo.InvariantCulture); }

        private string BossNames(LevelDefinition level)
        {
            List<string> names = new List<string>();
            foreach (string id in level.BossHeroIds)
            { HeroDefinition hero = database.FindHero(id); names.Add(hero == null ? id : hero.Name); }
            return string.Join("、", names.ToArray());
        }

        private static string FactionTitle(string id)
        { return id == "wei" ? "魏" : id == "shu" ? "蜀" : id == "wu" ? "吴" : id == "qun" ? "群" : "未属"; }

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
