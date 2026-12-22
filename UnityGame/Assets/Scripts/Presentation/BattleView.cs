using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView : IDisposable
    {
        public BattleSession Session { get; private set; }
        private readonly GameFlow game;
        private readonly UiFactory ui;
        private readonly GameDatabase database;
        private readonly LevelDefinition level;
        private readonly List<string> roster;
        private readonly RectTransform unitLayer;
        private readonly RectTransform effectLayer;
        private readonly RectTransform labelLayer;
        private readonly RectTransform cardLayer;
        private readonly RectTransform prepInfo, compactFactions;
        private readonly RectTransform root;
        private readonly BattleEffects effects;
        private readonly BattleFeedbackState feedback;
        private readonly bool reliefMode;
        private readonly float groundScale;
        private readonly RectTransform battleViewport;
        private readonly Vector2 viewportBasePos;
        private readonly RectTransform expandedDockRoot;
        private readonly RectTransform collapsedDockRoot;
        private readonly UiButton backButton;
        private readonly Image backButtonIcon;
        private readonly Image pauseButtonIcon;
        private readonly GameObject[] pauseButtonRims;
        private readonly Image castleIcon;
        private readonly List<BattleFeedbackResult> feedbackResults = new List<BattleFeedbackResult>();
        private readonly List<CombatFieldSnapshot> feedbackFields = new List<CombatFieldSnapshot>();
        private readonly List<EnemyFeedbackSnapshot> feedbackEnemies = new List<EnemyFeedbackSnapshot>();
        private readonly BattleIntelView intel;
        private readonly BattlePlacementGuide placementGuide;
        private readonly HeroSkillPreview skillPreview;
        private readonly Dictionary<int, UnitView> enemyViews = new Dictionary<int, UnitView>();
        private readonly Dictionary<int, UnitView> justRetiredViews = new Dictionary<int, UnitView>();
        private readonly Dictionary<int, UnitView> heroViews = new Dictionary<int, UnitView>();
        private readonly Dictionary<string, UnitView> heroViewsById = new Dictionary<string, UnitView>();
        private readonly Stack<UnitView> enemyPool = new Stack<UnitView>();
        private readonly List<UnitView> retiringViews = new List<UnitView>();
        private readonly Dictionary<int, SlotView> slots = new Dictionary<int, SlotView>();
        private readonly List<int> removeIds = new List<int>();
        private readonly HashSet<int> aliveIds = new HashSet<int>();
        private readonly List<UnitView> sorting = new List<UnitView>();
        private readonly List<CardView> cards = new List<CardView>();
        private readonly Text goldText;
        private readonly Text incomeText;
        private readonly Text castleText;
        private readonly Text castleStateText;
        private readonly Text waveText;
        private readonly Text phaseText;
        private readonly Text elapsedText;
        private readonly Text lossText;
        private readonly Text notice;
        private readonly Text detailName;
        private readonly Text detailInfo;
        private readonly Text detailRole;
        private readonly Image castleFill;
        private readonly Image range;
        private readonly Image nextRange;
        private readonly Image selection;
        private readonly BattleBossBanner bossBanner;
        private readonly UiVignetteFlash vignette;
        private readonly HashSet<int> announcedBossIds = new HashSet<int>();
        private int lastCastleHealth = -1;
        private int displayedHeroCount = -1;
        private bool drillFast;
        private Text drillStats;
        private readonly UiButton[] paths = new UiButton[3];
        private readonly RectTransform[] progressBars = new RectTransform[3];
        private int lastKills = -1, lastPath = -1, lastRank = -1;

        private void BuildDrillHud()
        {
            drillStats = ui.Label(root, "", 36, 950, 368, 118, 27, InkWash.Gold, TextAnchor.MiddleLeft);
            drillStats.gameObject.AddComponent<Shadow>();
            for (int i = 0; i < paths.Length; i++)
            {
                int index = i;
                UiButton b = ui.Button(root, "修习", 412 + i * 366, 949, 346, 113,
                    () => Session.PreferDrillPath(index), InkWash.Ink, 26);
                b.Rect.name = "修习" + i;
                paths[i] = b;
                UiSkin.ApplyButtonSkin(ui, b, UiSkin.BtnJade9Slice, 1f);
                b.Label.color = InkWash.Silk;
                progressBars[i] = ui.Box(b.Rect, "击破进度", 16, 101, 314, 4, InkWash.Gold, false).rectTransform;
            }
        }

        private void RefreshDrillHud()
        {
            int kills = Session.DefeatedCount, rank = Session.DrillLevel, path = Session.DrillPath;
            if (lastKills == kills && lastPath == path && lastRank == rank) return;
            lastKills = kills;
            lastPath = path;
            lastRank = rank;
            int goal = BattleSession.DrillGoal(rank), previous = rank == 0 ? 0 : BattleSession.DrillGoal(rank - 1);
            drillStats.text = "击破 " + kills + "　最高连破 " + Session.PeakChain + "\n自动修习　·　轻点改选";
            for (int i = 0; i < paths.Length; i++)
            {
                bool selected = path == i;
                paths[i].Background.color = selected ? Color.white : new Color(.45f,.52f,.56f,.92f);
                paths[i].Label.color = selected ? InkWash.Gold : InkWash.Silk;
                paths[i].Label.text = BattleSession.DrillNames[i] + "　" + Session.DrillRank(i) + "阶\n" +
                    (selected ? "再破 " + Math.Max(0, goal - kills) + " · " : "优先修习 · ") + Session.NextTrait(i);
                progressBars[i].sizeDelta = new Vector2(selected ? 314 * Mathf.Clamp01((float)(kills - previous) / (goal - previous)) : 0, 4);
            }
        }
        private Image focusRing;
        private bool IsDrill { get { return game != null && game.InDrill; } }
        private readonly MarchSpeedControls speedControls;
        private readonly UiButton pauseButton;
        private readonly UiButton actionButton;
        private readonly UiButton detailButton;
        private RectTransform detailOverlay;
        private bool resumeAfterDetails;
        private bool resumeAfterTacticOverview;
        private string baseDetailInfo = "";
        public bool IsOverlayPaused { get { return detailOverlay != null || tacticOverviewOverlay != null; } }
        private BattleTacticModalView tacticModal;
        private RectTransform tacticOverviewOverlay;
        private UiButton tacticCapsuleButton;
        private readonly bool showHuangjinTutorial;
        public BattleTacticModalView TacticModal { get { return tacticModal; } }
        public bool IsRequestingTacticReward { get { return tacticModal != null && tacticModal.IsRequestingReward; } }
        private string selectedHero;
        private int selectedSlot = -1;
        private int previewSlot = -1;
        private int hoveredSlot = -1;
        private int cardPage;
        private int lastGold = -1;
        private int lastSupplyAdvance = -1;
        private bool ended;
        private float lastTime;
        private float noticeUntil;
        private bool priorityNotice;
        private float refreshAt;
        private float lossUntil;
        private float hitStopRemaining;
        private float shakeRemaining;

        public BattleView(GameFlow game, UiFactory ui, RectTransform root, GameDatabase database,
            LevelDefinition level, List<string> roster)
        {
            this.game = game;
            this.ui = ui;
            this.database = database;
            this.level = level;
            this.roster = new List<string>(roster);
            this.root = root;
            reliefMode = level.Stratagem != null && level.Stratagem.Enabled;
            groundScale = reliefMode ? BattleLayout.ReliefGroundScale : BattleLayout.GroundScale;
            feedback = reliefMode ? BattleFeedbackState.CreateRelief() : new BattleFeedbackState(.7f);
            showHuangjinTutorial = !IsDrill && level.Id == "huangjin" && (game == null || !game.Progress.IsCleared(level.Id));
            uint liveSeed = unchecked((uint)Environment.TickCount ^ TacticDraftEngine.DeriveDeterministicSeed(level.Id, roster));
            if (liveSeed == 0u) liveSeed = 0x9E3779B9u;
            MetaBattleBonus metaBonus = !IsDrill && game != null && game.Meta != null ? game.Meta.BuildBattleBonus() : null;
            Session = new BattleSession(database, level, roster, true, liveSeed, metaBonus);
            UiSkin.PageBackdrop(ui, root, false);
            RectTransform ground = BattleLayout.CreateGround(ui, root, level.MapResource, reliefMode);
            battleViewport = (RectTransform)ground.parent;
            viewportBasePos = battleViewport.anchoredPosition;
            bool useUnifiedPlacement = DeploymentRules.Active(level) || reliefMode;
            if (!useUnifiedPlacement) HuangjinScenery.Create(ui, ground, level);
            RectTransform slotLayer = ui.Rect(ground, "可交互阵位", 0, 0, 1920, 1080);
            if (useUnifiedPlacement) CreateGridInput(ground, slotLayer);
            if (!useUnifiedPlacement) foreach (SlotDefinition definition in level.Slots)
            {
                int slotId = definition.Id;
                // 点击背景抵消地面纵缩；底座仍保持沙盘透视，规则中心不变。
                float hitHeight = 88 / groundScale;
                UiButton button = ui.Button(slotLayer, "", definition.Position.X - 60, definition.Position.Y - hitHeight / 2,
                    120, hitHeight, () => ClickSlot(slotId), Color.clear, 20, false);
                button.Rect.gameObject.AddComponent<SlotHitArea>().Configure(slotId, ground, level.Slots);
                Image marker = ui.Circle(button.Rect, "阵位底座", 13, hitHeight / 2 - 24, 94, 48, new Color(.55f, .65f, .47f, .12f));
                ui.Border(marker, new Color(.23f, .47f, .38f, .36f), 1.5f);
                Text label = ui.Label(button.Rect, "", 13, hitHeight / 2 - 25, 94, 48, 24, UiFactory.Ink, TextAnchor.MiddleCenter);
                EventTrigger trigger = button.Rect.gameObject.AddComponent<EventTrigger>();
                EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(data =>
                { hoveredSlot = slotId; RefreshPlacement(); });
                trigger.triggers.Add(enter);
                EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(data => { if (hoveredSlot == slotId) hoveredSlot = -1; RefreshPlacement(); });
                trigger.triggers.Add(exit);
                slots.Add(slotId, new SlotView(button, marker, label, definition.Position));
            }
            placementGuide = ui.Rect(ground, "道路覆盖预览", 0, 0, 1920, 1080).gameObject.AddComponent<BattlePlacementGuide>();
            placementGuide.gameObject.SetActive(false);
            skillPreview = ui.Rect(ground, "成长技能形状", 0, 0, 1920, 1080).gameObject.AddComponent<HeroSkillPreview>();
            skillPreview.gameObject.SetActive(false);
            isolationGuide = ui.Rect(ground, "孤阵距离预览", 0, 0, 1920, 1080).gameObject.AddComponent<FactionDistanceGuide>();
            isolationGuide.gameObject.SetActive(false);
            range = ui.Circle(ground, "攻击范围", 0, 0, 100, 100, new Color(.92f, .85f, .58f, .65f), true);
            range.gameObject.SetActive(false);
            nextRange = ui.Circle(ground, "下一阶攻击范围", 0, 0, 100, 100, new Color(.48f, .87f, .82f, .8f), true);
            nextRange.gameObject.SetActive(false);
            selection = ui.Circle(ground, "选中阵位", 0, 0, 112, 62, UiFactory.Gold, true);
            selection.gameObject.SetActive(false);
            RectTransform fieldLayer = ui.Rect(ground, "配合区域", 0, 0, 1920, 1080);
            unitLayer = ui.Rect(ground, "棋兵", 0, 0, 1920, 1080);
            effectLayer = ui.Rect(ground, "战斗反馈", 0, 0, 1920, 1080);
            effects = new BattleEffects(ui, effectLayer, fieldLayer);
            labelLayer = ui.Rect(ground, "战场名签", 0, 0, 1920, 1080);
            if (reliefMode)
            {
                // 顶部柔和多段渐隐墨晕直接覆在画卷上沿，并按需叠加 V3 暗青铜 HUD 顶栏饰条。
                Image topHaze = ui.Box(root, "上方信息栏", 0, 0, 1920, 172, Color.white, false);
                Sprite topHazeSprite = ui.LoadSprite(UiSkin.HudHazeTopPath);
                if (topHazeSprite != null) { topHaze.sprite = topHazeSprite; topHaze.preserveAspect = false; }
                else topHaze.color = InkWash.Glass;
                StageBleed.Attach(topHaze, false);
                Sprite hudTopbarSprite = ui.LoadSprite(UiSkin.HudTopbar9Slice);
                if (hudTopbarSprite != null)
                {
                    Image topBarSkin = ui.Box(root, "顶栏器物饰条", 8, 4, 1904, 74, new Color(1f, 1f, 1f, .76f), false);
                    topBarSkin.sprite = hudTopbarSprite;
                    topBarSkin.type = Image.Type.Sliced;
                    topBarSkin.pixelsPerUnitMultiplier = 1.25f;
                    topBarSkin.raycastTarget = false;
                    StageBleed.Attach(topBarSkin, false);
                }

                // HUD_SafeArea：左右两组控件分别贴向左/右安全区边缘，中间组保持居中，不挡战场。
                RectTransform hudSafe = ui.Rect(root, "HUD_SafeArea", 0, 0, 1920, 1080);
                RectTransform hudL = StageShift.Create(ui, hudSafe, "HUD_左上", true).GetComponent<RectTransform>();
                RectTransform hudR = StageShift.Create(ui, hudSafe, "HUD_右上", false).GetComponent<RectTransform>();
                // 三大微胶囊视觉分组：左（关名+军饷+城防）/ 中（用时+波次）/ 右（军策+倍速+暂停）
                Sprite capSprite = ui.LoadSprite(UiSkin.PillCapsule9Slice);
                Action<Transform, string, float, float, float, float> addHudPill = (p, nm, px, py, pw, ph) =>
                {
                    Image pill = ui.Box(p, nm, px, py, pw, ph, new Color(.03f, .09f, .08f, .46f), false);
                    if (capSprite != null) { pill.sprite = capSprite; pill.type = Image.Type.Sliced; pill.pixelsPerUnitMultiplier = 1.15f; pill.color = new Color(1f, 1f, 1f, .48f); }
                    pill.raycastTarget = false;
                };
                addHudPill(hudL, "HUD左胶囊", 12, 8, 756, 66);
                addHudPill(root, "HUD中胶囊", 772, 8, 250, 66);
                addHudPill(hudR, "HUD右胶囊", 1348, 8, 558, 66);
                Color softDivider = new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .38f);
                ui.Box(hudL, "军饷分隔", 360, 22, 1, 36, softDivider, false);
                ui.Box(hudL, "城防分隔", 572, 22, 1, 36, softDivider, false);
                ui.Box(root, "用时分隔", 774, 22, 1, 36, softDivider, false);
                ui.Box(root, "波次分隔", 874, 22, 1, 36, softDivider, false);
                backButton = ui.Button(hudL, "", 16, 9, 64, 64, () =>
                {
                    if (game == null) return;
                    GameAudio.Button();
                    game.HandleBack();
                }, Color.clear, 22, false);
                BattleTypography.Flat(backButton.Background);
                UiFactory.ExpandHitArea(backButton.Background, 12);
                backButton.Label.color = InkWash.Silk;
                backButton.Rect.name = "战场返回";
                backButton.Button.interactable = game != null;
                backButtonIcon = UiSkin.Icon(ui, backButton.Rect, UiSkin.IconBackPath, 16, 16, 32, InkWash.Silk, "左上功能图标");
                Text levelTitle = ui.Label(hudL, level.Name, 92, 12, 174, 58, 28, InkWash.Silk);
                levelTitle.gameObject.name = "关卡标题";
                levelTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .82f);
                BattleTypography.Display(levelTitle, 28);
                if (levelTitle.preferredWidth > 174) BattleTypography.Display(levelTitle, 22);
                phaseText = ui.Label(hudL, "布阵", 274, 18, 76, 46, 18, InkWash.Jade);
                phaseText.gameObject.name = "战斗阶段";
                UiSkin.Icon(ui, hudL, UiSkin.IconGoldPath, 370, 26, 30, InkWash.Gold, "军饷图标");
                goldText = ui.Label(hudL, "", 406, 8, 92, 54, 30, InkWash.Silk);
                goldText.gameObject.name = "军饷数值";
                BattleTypography.Numeric(goldText, 30, InkWash.Silk);
                incomeText = ui.Label(hudL, "", 488, 38, 82, 28, 14, InkWash.Gold);
                incomeText.gameObject.name = "军饷实秒收入";
                castleIcon = UiSkin.Icon(ui, hudL, UiSkin.IconCastlePath, 582, 26, 30, InkWash.Jade, "城防图标");
                castleText = ui.Label(hudL, "", 618, 6, 98, 48, 28, InkWash.Silk);
                castleText.gameObject.name = "城防数值";
                BattleTypography.Numeric(castleText, 28, InkWash.Silk);
                castleStateText = ui.Label(hudL, "", 718, 12, 50, 24, 15, InkWash.Alert);
                castleStateText.gameObject.name = "城防状态";
                ui.Box(hudL, "城防槽", 618, 59, 94, 5, new Color(.32f, .39f, .36f, .65f), false);
                castleFill = ui.Box(hudL, "城防", 618, 59, 94, 5, BattlePalette.FactionShu, false);
                lossText = ui.Label(hudL, "", 718, 40, 50, 26, 19, InkWash.Alert);
                lossText.gameObject.name = "城防损失";
                elapsedText = ui.Label(root, "00:00", 784, 14, 82, 54, 24, InkWash.Silk);
                elapsedText.fontStyle = FontStyle.Bold;
                elapsedText.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .82f);
                elapsedText.gameObject.name = "实际用时";
                waveText = ui.Label(root, "", 884, 14, 130, 54, 22, InkWash.Gold);
                waveText.fontStyle = FontStyle.Bold;
                waveText.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .82f);
                waveText.gameObject.name = "波次进度";
                intel = new BattleIntelView(ui, root, database, level, true);
                // 顶栏右侧全面去框化：轻盈裸字与柔和竖分割线，还原示意图呼吸感。
                if (Session.TacticsEnabled)
                {
                    tacticCapsuleButton = ui.Button(hudR, "策 0/3", 1356, 10, 108, 62, ToggleTacticOverview, Color.clear, 21);
                    BattleTypography.Flat(tacticCapsuleButton.Background);
                    UiFactory.ExpandHitArea(tacticCapsuleButton.Background, 8, 12, 8, 12);
                    tacticCapsuleButton.Label.color = InkWash.Gold;
                    tacticCapsuleButton.Label.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .82f);
                    tacticCapsuleButton.Rect.name = "已选军策胶囊";
                    ui.Box(hudR, "军策分隔", 1470, 22, 1, 36, softDivider, false);
                }
                UiButton rules = ui.Button(hudR, "加压", 1478, 10, 62, 62, ShowBattleRules, Color.clear, 21);
                BattleTypography.Flat(rules.Background);
                UiFactory.ExpandHitArea(rules.Background, 8, 12, 8, 12);
                rules.Label.color = new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .88f);
                rules.Label.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .82f);
                rules.Rect.name = "战斗规则";
                ui.Box(hudR, "规则分隔", 1546, 22, 1, 36, softDivider, false);
                if (IsDrill)
                {
                    rules.Rect.gameObject.SetActive(false);
                    UiButton fast = ui.Button(hudR, "同步 1×", 1500, 5, 240, 72, null, BattlePalette.Jade, 26);
                    fast.Label.color = InkWash.Silk;
                    fast.Rect.name = "演武同步";
                    fast.Button.onClick.AddListener(() => { drillFast = !drillFast; fast.Label.text = drillFast ? "同步 2×" : "同步 1×"; });
                }
                else speedControls = new MarchSpeedControls(ui, hudR, 1556, 9, "进军倍率", ChangeMarchSpeed, true);
                ui.Box(hudR, "暂停分隔", 1766, 22, 1, 36, softDivider, false);
                pauseButton = ui.Button(hudR, "开战", 1778, 11, 118, 60, () =>
                {
                    if (Session.State == BattleState.Preparation) RequestStartBattle();
                    else if (game != null) { GameAudio.Button(); game.PauseBattle(); }
                }, BattlePalette.Danger, 25, false);
                BattleTypography.Flat(pauseButton.Background);
                int beforeRim = pauseButton.Rect.childCount;
                if (ui.LoadSprite(UiSkin.HudBtnCrimson9Slice) != null)
                {
                    UiSkin.ApplyButtonSkin(ui, pauseButton, UiSkin.HudBtnCrimson9Slice, 1.25f);
                    if (pauseButton.Label != null && pauseButton.Label.GetComponent<Shadow>() == null)
                    {
                        Shadow sh = pauseButton.Label.gameObject.AddComponent<Shadow>();
                        sh.effectColor = new Color(.10f, .03f, .02f, .72f);
                        sh.effectDistance = new Vector2(1.5f, -1.5f);
                    }
                }
                else
                {
                    UiSkin.ButtonRim(ui, pauseButton, true);
                }
                var rims = new List<GameObject>();
                for (int rIdx = beforeRim; rIdx < pauseButton.Rect.childCount; rIdx++)
                    rims.Add(pauseButton.Rect.GetChild(rIdx).gameObject);
                pauseButtonRims = rims.ToArray();
                UiFactory.ExpandHitArea(pauseButton.Background, 8, 12, 12, 12);
                pauseButton.Label.color = BattlePalette.Silk;
                pauseButton.Rect.name = "战场主操作";
                pauseButtonIcon = UiSkin.Icon(ui, pauseButton.Rect, UiSkin.IconPausePath, 43, 14, 32, InkWash.Silk, "暂停图标");
                pauseButtonIcon.gameObject.SetActive(false);

                // 备战与开战共用同一组八角将牌；底部挂载多段平滑渐隐墨晕，彻底告别实心黑条。
                collapsedDockRoot = ui.Rect(root, "下方指挥条", 0, 0, 1920, 1080);
                Image bottomHaze = ui.Box(collapsedDockRoot, "窄条背景", 0, 864, 1920, 216, Color.white, false);
                Sprite bottomHazeSprite = ui.LoadSprite(UiSkin.HudHazeBottomPath);
                if (bottomHazeSprite != null) { bottomHaze.sprite = bottomHazeSprite; bottomHaze.preserveAspect = false; }
                else bottomHaze.color = InkWash.Glass;
                StageBleed.Attach(bottomHaze, false);
                RectTransform left = StageShift.Create(ui, collapsedDockRoot, "HUD_左下", true).GetComponent<RectTransform>();
                compactFactions = ui.Rect(left, "合击概览", 0, 0, 1920, 1080);
                BuildCollapsedFactionBar(compactFactions);
                prepInfo = ui.Rect(left, "布阵信息", 0, 0, 1920, 1080);
                detailName = ui.Label(prepInfo, "", 28, 988, 340, 32, 21, InkWash.Gold);
                detailRole = ui.Label(prepInfo, "", 28, 1018, 344, 30, 18, InkWash.Silk);
                detailInfo = ui.Label(prepInfo, "", 28, 1046, 344, 32, 17, InkWash.Jade);
                detailInfo.resizeTextForBestFit = false;
                expandedDockRoot = StageShift.Create(ui, root, "HUD_备战", false).GetComponent<RectTransform>();
                actionButton = AppTheme.Button(ui, expandedDockRoot, "一键布阵", 1610, 994, 286, 72,
                    () => {
                        HideStoryPrep();
                        if (Session.Heroes.Count == roster.Count && game != null) game.AdjustRoster();
                        else AutoDeployRemainingRoster();
                    }, BattlePalette.Jade, 25, false);
                if (ui.LoadSprite(UiSkin.HudBtnJade9Slice) != null)
                    UiSkin.ApplyButtonSkin(ui, actionButton, UiSkin.HudBtnJade9Slice, 1.25f);
                detailButton = AppTheme.Button(ui, expandedDockRoot, "详情", 1562, 994, 86, 72, ShowHeroDetails, InkWash.Glass, 21);
                detailButton.Rect.name = "武将详情";
                detailButton.Label.color = InkWash.Gold;
                notice = ui.Label(root, "", 415, 902, 1090, 40, 21, InkWash.Silk, TextAnchor.MiddleCenter);
                notice.gameObject.name = "军令通知";
                notice.gameObject.AddComponent<Shadow>().effectColor = Color.black;

            }
            else
            {
                ui.Box(root, "上方信息栏", 0, 0, 1920, 150, new Color(BattlePalette.Silk.r, BattlePalette.Silk.g, BattlePalette.Silk.b, .96f), false);
                // 资源与操作占第一行，敌情紧凑占第二行，释放中间沙盘视野。
                ui.Box(root, "顶栏行分隔", 24, 80, 1872, 1, BattlePalette.CopperInner, false);
                ui.Box(root, "独立战况带", 24, 84, 1872, 58, Color.Lerp(BattlePalette.Silk, BattlePalette.Mist, .45f), false);
                ui.Box(root, "军饷分隔", 510, 14, 1, 52, BattlePalette.Line, false);
                ui.Box(root, "城防分隔", 850, 14, 1, 52, BattlePalette.Line, false);
                ui.Box(root, "用时分隔", 1220, 14, 1, 52, BattlePalette.Line, false);
                UiButton backButton = ui.Button(root, "‹ 返回", 24, 7, 112, 66, () =>
                {
                    if (game == null) return;
                    GameAudio.Button();
                    game.HandleBack();
                }, BattlePalette.Mist, 24, false);
                BattleTypography.Flat(backButton.Background);
                UiSkin.ButtonRim(ui, backButton, false);
                backButton.Label.color = BattlePalette.Ink;
                backButton.Rect.name = "战场返回";
                backButton.Button.interactable = game != null;
                Text levelTitle = ui.Label(root, level.Name, 156, 8, 234, 62, 38, BattlePalette.Ink);
                levelTitle.gameObject.name = "关卡标题";
                BattleTypography.Display(levelTitle, 38);
                if (levelTitle.preferredWidth > 234) BattleTypography.Display(levelTitle, 26);
                phaseText = ui.Label(root, "布阵中", 400, 18, 90, 42, 20, BattlePalette.Jade);
                phaseText.gameObject.name = "战斗阶段";
                ui.Label(root, "军饷", 530, 12, 60, 56, 22, BattlePalette.Muted);
                goldText = ui.Label(root, "", 602, 12, 104, 56, 33, BattlePalette.Ink);
                goldText.gameObject.name = "军饷数值";
                goldText.fontStyle = FontStyle.Bold;
                incomeText = ui.Label(root, "", 718, 12, 126, 56, 20, BattlePalette.Muted);
                incomeText.gameObject.name = "军饷实秒收入";
                ui.Label(root, "城防", 874, 12, 52, 56, 22, BattlePalette.Muted);
                castleText = ui.Label(root, "", 936, 12, 128, 56, 29, BattlePalette.Ink);
                castleText.gameObject.name = "城防数值";
                castleStateText = ui.Label(root, "", 1076, 12, 66, 56, 18, BattlePalette.Danger);
                castleStateText.gameObject.name = "城防状态";
                ui.Box(root, "城防槽", 936, 70, 128, 4, BattlePalette.Line, false);
                castleFill = ui.Box(root, "城防", 936, 70, 128, 4, BattlePalette.FactionShu, false);
                lossText = ui.Label(root, "", 1148, 12, 60, 56, 24, BattlePalette.Danger);
                lossText.gameObject.name = "城防损失";
                ui.Label(root, "用时", 1234, 12, 48, 56, 22, BattlePalette.Muted);
                elapsedText = ui.Label(root, "00:00", 1294, 12, 100, 56, 31, BattlePalette.Ink);
                elapsedText.fontStyle = FontStyle.Bold;
                elapsedText.gameObject.name = "实际用时";
                waveText = ui.Label(root, "", 32, 92, 142, 42, 24, BattlePalette.Ink);
                waveText.gameObject.name = "波次进度";
                intel = new BattleIntelView(ui, root, database, level);
                Text marchLabel = ui.Label(root, "进军", 1490, 7, 48, 66, 22, BattlePalette.Muted);
                marchLabel.name = "进军组名";
                speedControls = new MarchSpeedControls(ui, root, 1542, 7, "进军倍率", ChangeMarchSpeed);
                UiButton rules = ui.Button(root, "规则", 1406, 7, 72, 66, ShowBattleRules, BattlePalette.Card, 23);
                BattleTypography.Flat(rules.Background);
                UiSkin.ButtonRim(ui, rules, false);
                rules.Label.color = BattlePalette.Jade;
                rules.Rect.name = "战斗规则";
                pauseButton = ui.Button(root, "开战", 1778, 7, 118, 66, () =>
                {
                    if (Session.State == BattleState.Preparation) StartBattle();
                    else if (game != null) { GameAudio.Button(); game.PauseBattle(); }
                }, BattlePalette.Jade, 25, false);
                BattleTypography.Flat(pauseButton.Background);
                UiSkin.ButtonRim(ui, pauseButton, true);
                pauseButton.Label.color = BattlePalette.Silk;
                pauseButton.Rect.name = "战场主操作";
                ui.Box(root, "下方操作栏", 0, 844, 1920, 236, new Color(BattlePalette.Silk.r, BattlePalette.Silk.g, BattlePalette.Silk.b, .96f), false);
                Text rosterTitle = ui.Label(root, "随军将册", 36, 854, 160, 38, 25, BattlePalette.Ink);
                BattleTypography.Display(rosterTitle, 25);
                notice = ui.Label(root, "", 216, 898, 1070, 26, 18, BattlePalette.Muted);
                notice.gameObject.name = "军令通知";
                BuildFactionBar(root);
                cardLayer = ui.Rect(root, "五张武将卡", 0, 0, 1455, 1080);
                ui.Box(root, "详情分隔", 1452, 854, 1, 212, BattlePalette.Line, false);
                Image growthPanel = ui.Box(root, "成长浅玉底", 1468, 852, 420, 216, BattlePalette.Card, false);
                UiSkin.DoubleFrame(ui, growthPanel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
                detailName = ui.Label(root, "布阵迎敌", 1484, 858, 282, 38, 26, BattlePalette.Ink);
                BattleTypography.Display(detailName, 26);
                detailName.gameObject.name = "成长标题";
                detailButton = ui.Button(root, "详情", 1788, 856, 90, 52, ShowHeroDetails, BattlePalette.Mist, 22);
                BattleTypography.Flat(detailButton.Background);
                UiSkin.ButtonRim(ui, detailButton, false);
                detailButton.Label.color = BattlePalette.Jade;
                detailButton.Rect.name = "武将详情";
                detailRole = ui.Label(root, "", 1484, 896, 300, 32, 19, BattlePalette.FactionShu);
                detailRole.gameObject.name = "成长状态";
                detailInfo = ui.Label(root, "先点武将卡，再点空阵位招募。", 1484, 928, 388, 62, 20, BattlePalette.Ink, TextAnchor.UpperLeft);
                detailInfo.gameObject.name = "成长变化";
                actionButton = ui.Button(root, "选择武将后部署", 1484, 996, 388, 62, UsePrimaryAction, BattlePalette.Mist, 23, false);
                BattleTypography.Flat(actionButton.Background);
                UiSkin.ButtonRim(ui, actionButton, false);
                actionButton.Label.color = BattlePalette.Ink;
                ui.Box(root, "成长区青玉线", 1468, 852, 420, 2, BattlePalette.Jade, false);
                ui.Box(root, "军令栏铜线", 24, 146, 1872, 2, BattlePalette.Copper, false);
                ui.Box(root, "军令栏内线", 24, 149, 1872, 1, BattlePalette.CopperInner, false);
                ui.Box(root, "将册铜线", 24, 844, 1872, 2, BattlePalette.Copper, false);
                ui.Box(root, "将册内线", 24, 847, 1872, 1, BattlePalette.CopperInner, false);
            }
            BuildCards();
            if (IsDrill)
            {
                focusRing = ui.Circle(ground, "集火标记", 0, 0, 164, 164, new Color(1f, .54f, .08f, .23f));
                focusRing.raycastTarget = false;
                ui.Border(focusRing, InkWash.Gold, 4);
                focusRing.gameObject.SetActive(false);
            }
            BuildStratagemUi(ground);
            BuildReliefQuickRosterAndPopup();
            if (IsDrill) BuildDrillHud();
            bossBanner = BattleBossBanner.Attach(ui, root);
            vignette = UiVignetteFlash.Attach(ui, root);
            lastCastleHealth = Session.CastleHealth;
            RefreshHud();
            SetNotice(IsDrill ? "十将自动迎敌 · 按住战场集火" : GetTutorialHint() ?? (reliefMode ? "点选或拖动下方武将到阵台，备战免费。" : "先选武将，再点空位部署；准备好后点击右上开战。"));
        }

        private void RequestStartBattle()
        {
            if (Session.State != BattleState.Preparation) return;
            HideStoryPrep();
            if (reliefMode && Session.Heroes.Count == 0 && level.FreePrepDeployment && roster.Count > 0)
            {
                AutoDeployRemainingRoster();
                return;
            }
            StartBattle();
        }

        private void StartBattle()
        {
            if (Session.State != BattleState.Preparation) return;
            HideStoryPrep();
            Session.Start();
            if (reliefMode)
            {
                selectedSlot = -1;
                selectedHero = null;
                previewSlot = -1;
                SetRosterExpanded(false);
            }
            GameAudio.Button();
            GameAudio.SyncBattle(Session, IsOverlayPaused || (game != null && game.IsPauseModalOpen));
            SetNotice("敌军来袭！敌将抵城扣城防，城防归零才失败；守完全部波次且城防仍存即可胜利。");
            RefreshHud();
        }

        public bool IsRosterExpanded { get { return !reliefMode || expandedDockRoot.gameObject.activeSelf; } }

        public int ApplyFormation(IList<KeyValuePair<string, int>> placements)
        {
            if (placements == null || placements.Count == 0 || Session.State != BattleState.Preparation) return 0;
            int restored = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                string heroId = placements[i].Key;
                int slotId = placements[i].Value;
                if (string.IsNullOrEmpty(heroId)) continue;
                if (Session.TryRecruit(heroId, slotId) == null) restored++;
            }
            if (restored > 0)
            {
                SyncUnits();
                HandleEvents();
                BuildCards();
                RefreshHud();
                SetNotice("已按原阵恢复 " + restored + " 名守将，可继续调位或直接开战。");
            }
            return restored;
        }

        public void SetRosterExpanded(bool expanded)
        {
            if (!reliefMode) return;
            expandedDockRoot.gameObject.SetActive(expanded && Session.State == BattleState.Preparation);
            RefreshStratagemUi();
        }

        partial void RefreshStratagemUi();

        private void FocusRosterOnHero(string heroId, bool autoExpand)
        {
            if (string.IsNullOrEmpty(heroId)) return;
            int idx = roster.IndexOf(heroId);
            if (idx >= 0) cardPage = idx / 5;
            if (autoExpand && reliefMode && Session.State == BattleState.Preparation && !ended)
                SetRosterExpanded(true);
        }

        private void ClickSlot(int slotId)
        {
            HideStoryPrep();
            rangeUntil = reliefMode ? Session.Time + 9999f : Session.Time + 1.6f;
            HeroUnit unit = Session.Heroes.Find(h => h.SlotId == slotId);
            if (unit != null)
            {
                GameAudio.Button();
                selectedSlot = slotId;
                selectedHero = null;
                if (!reliefMode) FocusRosterOnHero(unit.Definition.Id, true);
                else
                {
                    UnitView uv;
                    if (heroViews.TryGetValue(slotId, out uv)) uv.SetSelected(true, uiClock);
                }
                SetNotice("已选" + unit.Definition.Name + (Session.State == BattleState.Preparation ? " · 可拖拽互换或点气泡升阶/撤回。" : " · 可直接点击气泡「升阶」或查看详情。"));
            }
            else if (!string.IsNullOrEmpty(selectedHero))
            {
                string error = Session.TryRecruit(selectedHero, slotId);
                if (error != null) { GameAudio.Reject(); SetNotice(error, true); }
                else
                {
                    selectedSlot = slotId;
                    selectedHero = null;
                    SyncUnits();
                    HandleEvents();
                }
            }
            else if (Session.Heroes.Exists(h => h.SlotId == selectedSlot))
            {
                string error = Session.TryMoveHero(selectedSlot, slotId);
                if (error != null) { GameAudio.Reject(); SetNotice(error, true); }
                else
                {
                    GameAudio.Button();
                    selectedSlot = slotId;
                    hoveredSlot = -1;
                    SyncUnits();
                    HandleEvents();
                }
            }
            else
            {
                GameAudio.Reject();
                selectedSlot = -1;
                SetNotice("先点下方武将卡，再点空阵位。点击守将可查看升级。", true);
            }
            if (selectedHero == null) previewSlot = -1;
            BuildCards();
            RefreshHud();
        }

        private void SelectHero(string id)
        {
            HideStoryPrep();
            rangeUntil = Session.Time + 1.6f;
            selectedSlot = -1;
            if (Session.IsRecruited(id))
            {
                HeroUnit unit = Session.Heroes.Find(h => h.Definition.Id == id);
                if (unit != null) selectedSlot = unit.SlotId;
                selectedHero = null;
                SetNotice(Session.State == BattleState.Preparation ?
                    "该武将已出阵 · 可点空位调位，或查看升阶。" :
                    "该武将已出阵 · 可查看升阶收益。");
            }
            else
            {
                selectedHero = selectedHero == id ? null : id;
                previewSlot = selectedHero == null ? -1 : FindPreviewSlot(database.FindHero(selectedHero));
                HeroDefinition hero = database.FindHero(id);
                int cost = Session.GetRecruitCost(hero);
                bool unaffordable = !Session.CanAffordTransaction(cost);
                SetNotice(unaffordable ? "军饷不足：招募" + hero.Name + "需要" + cost + "。" :
                    cost == 0 ? "已选" + hero.Name + " · 备战免费，点击或拖入玉石阵台部署。" :
                    "已选" + hero.Name + " · 点击空阵位部署。", unaffordable);
            }
            BuildCards();
            RefreshHud();
        }

        private void BuildCards()
        {
            if (reliefMode) { RefreshQuickRosterBadges(); return; }
            cards.Clear();
            for (int i = cardLayer.childCount - 1; i >= 0; i--)
            { Transform child = cardLayer.GetChild(i); RemoveObject(child.gameObject); }

            int start = cardPage * 5;
            for (int i = 0; i < 5 && start + i < roster.Count; i++)
            {
                HeroDefinition hero = database.FindHero(roster[start + i]);
                if (hero == null) continue;
                UiButton card = ui.Button(cardLayer, "", 36 + i * 280, 928, 266, 138, () => SelectHero(hero.Id), BattlePalette.Card);
                card.Rect.name = "战斗武将卡";
                if (gridGround != null) card.Rect.gameObject.AddComponent<CardDeploymentDrag>().Configure(gridGround, this, hero.Id);
                BattleTypography.Flat(card.Background);
                UiSkin.DoubleFrame(ui, card.Rect, BattlePalette.Copper, BattlePalette.CopperInner, true, 4);
                ui.Border(card.Background, BattlePalette.Line, 1.5f);
                UiSkin.PortraitBox(ui, card.Rect, UiFactory.PortraitPath(hero.Id), 8, 17, 100, 104);
                // 状态独占上沿；姓名、定位和军饷共用左边界，避免整张卡反白抢过战场。
                Image statePanel = ui.Box(card.Rect, "出阵状态", 154, 8, 104, 26, BattlePalette.Mist, false);
                Text state = ui.Label(statePanel.transform, "", 0, 0, 104, 26, 17, BattlePalette.Jade, TextAnchor.MiddleCenter);
                Text name = ui.Label(card.Rect, hero.Name, 114, 34, 144, 42, 30, BattlePalette.Ink);
                BattleTypography.Display(name, 30);
                Text role = ui.Label(card.Rect, hero.Role, 114, 76, 144, 26, 18, BattlePalette.Muted);
                Text cost = ui.Label(card.Rect, "饷 " + hero.Cost, 114, 104, 144, 28, 21, BattlePalette.Ink);
                Image focus = ui.Box(card.Rect, "选将记号", 4, 2, 258, 5, BattlePalette.Jade, false);
                focus.gameObject.SetActive(false);
                cards.Add(new CardView(hero, card, name, role, cost, state, statePanel, focus));
            }
            int pages = Mathf.Max(1, Mathf.CeilToInt(roster.Count / 5f));
            UiButton next = ui.Button(cardLayer, pages > 1 ? (cardPage + 1) + "/" + pages + "  ›" : "1/1", 1300, 852, 130, 58,
                () => { cardPage = (cardPage + 1) % pages; BuildCards(); }, BattlePalette.Mist, 22);
            BattleTypography.Flat(next.Background);
            UiSkin.ButtonRim(ui, next, false);
            next.Rect.name = "将册分页";
            next.Label.color = BattlePalette.Jade;
            next.Button.interactable = pages > 1;
            RefreshCards();
        }

        // 军饷收入只改文字和颜色，保留卡片、头像与按钮组件。
        private void RefreshCards()
        {
            lastSupplyAdvance = Session.AvailableSupplyAdvance;
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            foreach (CardView card in cards)
            {
                bool recruited = Session.IsRecruited(card.Definition.Id);
                HeroUnit deployed = Session.Heroes.Find(h => h.Definition.Id == card.Definition.Id);
                bool active = selectedHero == card.Definition.Id || (selected != null && selected.Definition.Id == card.Definition.Id);
                Color fColor = BattlePalette.FactionColor(card.Definition.Faction);
                card.Button.Background.color = active ? new Color(.91f, .96f, .88f, 1f) : BattlePalette.Card;
                card.Border.effectColor = active ? BattlePalette.Jade : BattlePalette.Copper;
                card.Border.effectDistance = active ? new Vector2(2.5f, -2.5f) : new Vector2(1.5f, -1.5f);
                card.Focus.color = recruited ? BattlePalette.Copper : BattlePalette.Jade;
                card.Focus.gameObject.SetActive(active);
                card.Name.color = BattlePalette.Ink;
                card.Role.color = fColor;
                bool freePrep = Session.IsFreePrepDeployment;
                int recruitCost = Session.GetRecruitCost(card.Definition);
                bool affordable = Session.CanAffordTransaction(recruitCost);
                card.Cost.color = !affordable && !recruited ? BattlePalette.Danger : freePrep && !recruited ? BattlePalette.Jade : BattlePalette.Ink;
                string state = recruited ? "已出阵 " + deployed.Level + "阶" : !affordable ? "还差 " + Session.GetTransactionShortfall(recruitCost) :
                    Session.Gold < recruitCost ? "可预支 " + (recruitCost - Session.Gold) : active ? "待部署" : freePrep ? "可布阵" : "可招募";
                if (card.State.text != state) card.State.text = state;
                card.State.color = recruited ? BattlePalette.Silk : !affordable ? BattlePalette.Danger : BattlePalette.Jade;
                card.StatePanel.color = recruited ? fColor : BattlePalette.Mist;
                if (recruited && FactionPulse(card.Definition.Faction)) card.StatePanel.color = BattlePalette.Copper;
                card.Role.text = FactionName(card.Definition.Faction) + " · " + card.Definition.Role;
                card.Role.fontSize = 18;
                card.Cost.fontSize = deployed != null ? 18 : 21;
                if (deployed != null)
                {
                    int upgradeCost = Session.GetUpgradeCost(deployed.SlotId);
                    bool canUpgrade = deployed.Level < BattleSession.MaxHeroLevel && Session.CanAffordTransaction(upgradeCost);
                    if (upgrades.WaitingLevel(deployed.Definition.Id) > 0) card.Cost.text = "待新阶施放";
                    else if (deployed.Level >= BattleSession.MaxHeroLevel)
                        card.Cost.text = "三阶圆满";
                    else if (canUpgrade)
                        card.Cost.text = "可升阶 · 饷 " + upgradeCost;
                    else if (deployed.Definition.Faction == "qun" && Session.GetFactionTier("qun") > 0)
                        card.Cost.text = Session.IsFactionIsolated(deployed) ? "孤阵 · 升阶 " + upgradeCost : "近友军 · 升阶 " + upgradeCost;
                    else
                        card.Cost.text = "升阶 饷 " + upgradeCost;
                    card.Cost.color = canUpgrade ? BattlePalette.Jade : BattlePalette.Muted;
                }
                else
                {
                    card.Cost.text = freePrep ? "备战免费" : "饷 " + recruitCost;
                }
            }
        }

        private void UsePrimaryAction()
        {
            HideStoryPrep();
            CancelGridDrag();
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            if (selected != null)
            {
                string error = Session.TryUpgrade(selectedSlot);
                if (error != null) { GameAudio.Reject(); SetNotice(error, true); }
                else { SyncUnits(); HandleEvents(); }
            }
            else if (selectedHero != null) { GameAudio.Button(); selectedHero = null; previewSlot = -1; SetNotice("已取消选将。点击武将卡继续布阵。"); }
            else if (Session.State == BattleState.Preparation && Session.IsFreePrepDeployment)
            {
                AutoDeployRemainingRoster();
                return;
            }
            RefreshCards();
            RefreshHud();
        }

        private bool TryDirectUpgradeOnField(int slotId)
        {
            HeroUnit hero = Session.Heroes.Find(h => h.SlotId == slotId);
            if (hero == null || hero.Level >= BattleSession.MaxHeroLevel) return false;
            int cost = Session.GetUpgradeCost(slotId);
            if (!Session.CanAffordTransaction(cost)) return false;
            string error = Session.TryUpgrade(slotId);
            if (error != null) return false;
            GameAudio.Button();
            SyncUnits();
            HandleEvents();
            RefreshCards();
            RefreshHud();
            return true;
        }

        public void AutoDeployRemainingRoster(bool automatic = false)
        {
            if (Session.State != BattleState.Preparation) return;
            List<KeyValuePair<string, int>> plan = Session.SuggestPrepFormation(roster);
            if (plan.Count == 0) { GameAudio.Reject(); SetNotice("所有随军武将已出阵。可拖拽互换阵位。", true); return; }
            int deployed = 0;
            foreach (KeyValuePair<string, int> item in plan)
                if (Session.TryRecruit(item.Key, item.Value) == null) deployed++;
            if (deployed > 0)
            {
                if (automatic) autoFormationIntro = true;
                GameAudio.Button();
                selectedHero = null;
                selectedSlot = -1;
                previewSlot = -1;
                SyncUnits();
                HandleEvents();
                BuildCards();
                RefreshHud();
                SetNotice("已一键布阵 " + Session.Heroes.Count + "/" + roster.Count + " 名武将 · 可拖拽互换阵位，点击右上「开战」。");
            }
        }

        public void Tick(float realDeltaTime)
        {
            AdvanceStoryPrep(realDeltaTime);
            if (ended) return;
            if (tacticOverviewOverlay != null) return;
            float clampedDelta = Mathf.Max(0, realDeltaTime);
            if (Session.State == BattleState.Preparation || Session.State == BattleState.Running) uiClock += clampedDelta;
            if (shakeRemaining > 0 && battleViewport != null)
            {
                shakeRemaining = Mathf.Max(0, shakeRemaining - clampedDelta);
                float amp = (shakeRemaining / 0.28f) * 11f;
                float sx = Mathf.Sin(uiClock * 75f) * amp;
                float sy = Mathf.Cos(uiClock * 92f) * amp * 0.7f;
                battleViewport.anchoredPosition = shakeRemaining > 0.001f ? viewportBasePos + new Vector2(sx, sy) : viewportBasePos;
            }
            bool frozenByHitStop = hitStopRemaining > 0 && Session.State == BattleState.Running;
            if (frozenByHitStop)
            {
                hitStopRemaining = Mathf.Max(0, hitStopRemaining - clampedDelta);
            }
            else
            {
                Session.Tick(drillFast ? 2 * realDeltaTime : realDeltaTime);
            }
            float gameDelta = Mathf.Max(0, Session.Time - lastTime);
            lastTime = Session.Time;
            SyncUnits();
            float effectStep = (Session.State == BattleState.Paused || Session.State == BattleState.TacticDraft) ? 0f : (reliefMode ? clampedDelta : gameDelta);
            effects.Advance(effectStep, Session.Time);
            SyncFeedback();
            GameAudio.SyncBattle(Session, IsOverlayPaused || (game != null && game.IsPauseModalOpen));
            HandleEvents();
            SyncTacticModal(clampedDelta);
            int expiredCombo = reliefMode ? feedback.FlushExpired(Session.Time) : 0;
            if (expiredCombo >= 5) effects.EmitComboSummary(feedback.LastCenter, expiredCombo);
            AdvanceArmyFeedback();
            foreach (UnitView view in heroViews.Values) view.Animate(Session.Time);
            foreach (UnitView view in enemyViews.Values) view.Animate(Session.Time);
            RefreshAnnotations();
            if (Session.State == BattleState.Running && Session.Time > rangeUntil) RefreshPlacement();
            if (reliefMode) RefreshStratagemUi();
            for (int i = retiringViews.Count - 1; i >= 0; i--)
            {
                UnitView view = retiringViews[i];
                view.Animate(reliefMode ? uiClock : Session.Time);
                if (!view.IsRetired) continue;
                view.Hide();
                enemyPool.Push(view);
                retiringViews.RemoveAt(i);
            }
            if (displayedHeroCount != Session.Heroes.Count || Session.Time >= refreshAt || Session.Gold != lastGold || Session.AvailableSupplyAdvance != lastSupplyAdvance || Session.StratagemAiming)
            {
                if (Session.Gold != lastGold || Session.AvailableSupplyAdvance != lastSupplyAdvance) RefreshCards();
                RefreshHud();
                refreshAt = Session.Time + .12f;
            }
            if (noticeUntil > 0 && Session.Time > noticeUntil) { noticeUntil = 0; RefreshHint(); }
            if (Session.State == BattleState.Victory || Session.State == BattleState.Defeat)
            {
                ended = true;
                CancelGridDrag();
                if (lossText != null) lossText.text = "";
                lossUntil = 0f;
                hitStopRemaining = shakeRemaining = 0f;
                if (battleViewport != null) battleViewport.anchoredPosition = viewportBasePos;
                foreach (UnitView view in retiringViews) { view.Hide(); enemyPool.Push(view); }
                retiringViews.Clear();
                foreach (UnitView view in enemyViews.Values) view.ClearStatus();
                effects.Clear();
                feedback.Clear();
                upgrades.Clear();
                RefreshCards();
                RefreshHud();
                if (game != null) game.CompleteBattle(Session);
            }
        }

        private void SyncUnits()
        {
            justRetiredViews.Clear();
            // 武将身份不随调位改变，复用棋兵和名签，只重建阵位索引；已撤回的武将隐藏视图。
            heroViews.Clear();
            foreach (KeyValuePair<string, UnitView> pair in heroViewsById)
            {
                if (!Session.Heroes.Exists(h => h.Definition.Id == pair.Key))
                    pair.Value.Hide();
            }
            foreach (HeroUnit hero in Session.Heroes)
            {
                UnitView view;
                if (!heroViewsById.TryGetValue(hero.Definition.Id, out view))
                {
                    view = new UnitView(ui, unitLayer, false, groundScale, labelLayer);
                    view.SetDefinition(hero.Definition.SpriteId, hero.Definition.Name, BattleLayout.HeroSize, false);
                    heroViewsById.Add(hero.Definition.Id, view);
                }
                if (!view.Root.gameObject.activeSelf)
                    view.SetDefinition(hero.Definition.SpriteId, hero.Definition.Name, BattleLayout.HeroSize, false);
                heroViews.Add(hero.SlotId, view);
                view.Place(hero.Position, hero.Level, 1, false, false, Session.Time);
                bool canUpgrade = !ended && (Session.State == BattleState.Preparation || Session.State == BattleState.Running) &&
                    hero.Level < BattleSession.MaxHeroLevel && Session.CanAffordTransaction(Session.GetUpgradeCost(hero.SlotId));
                view.SetUpgradeAvailable(!IsDrill && canUpgrade);
            }
            aliveIds.Clear();
            foreach (EnemyUnit enemy in Session.Enemies)
            {
                aliveIds.Add(enemy.Id);
                UnitView view;
                if (!enemyViews.TryGetValue(enemy.Id, out view))
                {
                    view = enemyPool.Count > 0 ? enemyPool.Pop() : new UnitView(ui, unitLayer, true, groundScale, labelLayer, reliefMode);
                    view.SetDefinition(enemy.Definition.SpriteId, enemy.Definition.IsBoss ? enemy.Definition.Name : "", enemy.Definition.IsBoss ? 195 : (IsDrill ? 91 : 112), enemy.Definition.IsBoss);
                    enemyViews.Add(enemy.Id, view);
                    if (enemy.Definition.IsBoss && announcedBossIds.Add(enemy.Id) && bossBanner != null && Application.isPlaying)
                        bossBanner.Show(ui, enemy.Definition.Name, enemy.Definition.SpriteId);
                }
                Point2 display = enemy.Position;
                // 无尽小兵错开三列，避免密集波次重叠成一条线。
                if (IsDrill && !enemy.Definition.IsBoss) display.Y += (enemy.Id % 3 - 1) * 21;
                view.Place(display, 0, enemy.MaxHealth <= 0 ? 0 : enemy.Health / enemy.MaxHealth,
                    enemy.StunUntil > Session.Time, enemy.SlowUntil > Session.Time, Session.Time);
                view.SetHealthLane(enemy.Id);
                view.SetWarning(enemy.WarningUntil > Session.Time);
                if (enemy.Enraged) view.Tint(new Color(1, .76f, .62f, 1));
            }
            removeIds.Clear();
            foreach (int id in enemyViews.Keys) if (!aliveIds.Contains(id)) removeIds.Add(id);
            foreach (int id in removeIds)
            {
                UnitView view = enemyViews[id];
                view.Retire(reliefMode ? uiClock : Session.Time);
                retiringViews.Add(view);
                // 保留本帧退出的身份，稍后分发的致命命中仍能找到原棋兵。
                justRetiredViews.Add(id, view);
                enemyViews.Remove(id);
            }
            sorting.Clear();
            sorting.AddRange(heroViews.Values);
            sorting.AddRange(enemyViews.Values);
            sorting.AddRange(retiringViews);
            sorting.Sort((a, b) =>
            {
                int depth = a.Position.Y.CompareTo(b.Position.Y);
                return depth != 0 ? depth : a.IsBoss.CompareTo(b.IsBoss);
            });
            foreach (UnitView view in sorting) view.Root.SetAsLastSibling();
        }

        private void RefreshHud()
        {
            displayedHeroCount = Session.Heroes.Count;
            lastGold = Session.Gold;
            goldText.text = Session.Gold.ToString();
            incomeText.text = "+" + (level.IncomePerSecond * Session.Speed).ToString("0.##") + "/实秒";
            int maxCastle = Math.Max(1, Session.EffectiveCastleMaxHealth);
            if (vignette != null && Application.isPlaying)
            {
                if (lastCastleHealth >= 0 && Session.CastleHealth < lastCastleHealth)
                    vignette.Flash(0.42f);
                float castleRatio = (float)Session.CastleHealth / maxCastle;
                vignette.SetLowHealth(Session.CastleHealth > 0 && castleRatio <= 0.30f);
            }
            lastCastleHealth = Session.CastleHealth;
            bool lowCastle = Session.CastleHealth > 0 && Session.CastleHealth <= maxCastle / 2;
            castleText.text = Session.CastleHealth + " / " + maxCastle;
            castleStateText.text = lowCastle ? "低城防" : "";
            castleText.color = lowCastle || Session.CastleHealth == 0 ? BattlePalette.Danger : BattlePalette.Ink;
            castleFill.color = lowCastle ? BattlePalette.Danger : BattlePalette.Jade;
            if (castleIcon != null) castleIcon.color = lowCastle || Session.CastleHealth == 0 ? BattlePalette.Danger : BattlePalette.Jade;
            UiFactory.FillWidth(castleFill.rectTransform, (reliefMode ? 94 : 128) * Mathf.Clamp01((float)Session.CastleHealth / maxCastle));
            if (reliefMode)
            {
                castleText.color = lowCastle || Session.CastleHealth == 0 ? InkWash.Alert : InkWash.Silk;
                castleFill.color = lowCastle ? InkWash.Alert : InkWash.Jade;
                if (castleIcon != null) castleIcon.color = castleText.color;
            }
            if (focusRing != null)
            {
                bool active = Session.FocusPoint.HasValue && Session.State == BattleState.Running;
                focusRing.gameObject.SetActive(active);
                if (active) UiFactory.Move(focusRing.rectTransform, Session.FocusPoint.Value.X - 82, Session.FocusPoint.Value.Y - 82);
            }
            if (drillStats != null) RefreshDrillHud();
            elapsedText.text = BattleResultView.FormatTime(Session.RaceElapsedSeconds);
            if (Session.Time >= lossUntil) lossText.text = "";
            waveText.text = IsDrill ? "第 " + Session.CurrentWave + " 波" : "第" + Session.CurrentWave + " / " + Session.TotalWaves + "波";
            if (speedControls != null) speedControls.Refresh((int)Session.Speed, !ended && (Session.State == BattleState.Preparation || Session.State == BattleState.Running || Session.State == BattleState.Paused));
            switch (Session.State)
            {
                case BattleState.Preparation: pauseButton.Label.text = "开战"; phaseText.text = reliefMode ? "布阵" : "布阵中"; break;
                case BattleState.Running: pauseButton.Label.text = "暂停"; phaseText.text = reliefMode ? "守关" : "守关中"; break;
                case BattleState.Paused: pauseButton.Label.text = "暂停中"; phaseText.text = reliefMode ? "暂停" : "推演暂停"; break;
                case BattleState.TacticDraft: pauseButton.Label.text = "议策"; phaseText.text = reliefMode ? "议策" : "军师议策"; break;
                default: pauseButton.Label.text = "结算"; phaseText.text = "结束"; break;
            }
            if (tacticCapsuleButton != null)
            {
                int total = level.TacticDraft != null && level.TacticDraft.TriggerWaves != null ? level.TacticDraft.TriggerWaves.Count : 3;
                tacticCapsuleButton.Label.text = "策 " + Session.TacticDraftTriggeredCount + "/" + total;
            }
            if (backButton != null && reliefMode)
            {
                // 仅备战期在左上保留返回按钮；开战后右上主操作即“暂停”，避免左右重复出现暂停入口。
                backButton.Rect.gameObject.SetActive(Session.State == BattleState.Preparation);
            }
            if (backButtonIcon != null && Session.State == BattleState.Preparation)
            {
                Sprite s = ui.LoadSprite(UiSkin.IconBackPath);
                if (s != null) backButtonIcon.sprite = s;
            }
            phaseText.color = reliefMode ? InkWash.Jade : Session.State == BattleState.Paused ? BattlePalette.Copper : BattlePalette.Jade;
            if (reliefMode)
            {
                bool prep = Session.State == BattleState.Preparation;
                // 备战期“开战”使用朱砂红醒目按钮；开战后切换为极简无框暂停图标，还原示意图轻盈顶栏。
                pauseButton.Background.color = prep ? BattlePalette.Danger : Color.clear;
                pauseButton.Label.text = prep ? (Session.Heroes.Count == 0 ? "布阵" : "开战") : "";
                pauseButton.Label.color = BattlePalette.Silk;
                if (pauseButtonIcon != null) pauseButtonIcon.gameObject.SetActive(!prep);
                if (pauseButtonRims != null)
                    for (int i = 0; i < pauseButtonRims.Length; i++) pauseButtonRims[i].SetActive(prep);
            }
            else
            {
                pauseButton.Background.color = BattlePalette.Jade;
                pauseButton.Label.color = BattlePalette.Silk;
            }
            intel.Refresh(Session);
            RefreshFactionBar();
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            detailButton.Button.interactable = selected != null || selectedHero != null;
            foreach (KeyValuePair<int, SlotView> pair in slots)
            {
                bool occupied = heroViews.ContainsKey(pair.Key);
                pair.Value.Marker.gameObject.SetActive(!occupied);
            }
            if (selected != null)
            {
                bool max = selected.Level >= BattleSession.MaxHeroLevel;
                detailName.text = selected.Definition.Name + "  " + selected.Level + "阶" + (max ? " · 满阶" : " → " + (selected.Level + 1) + "阶");
                float currentRange = Session.GetHeroEffectiveRange(selected);
                float upcomingRange = Session.GetHeroEffectiveRange(selected.Definition, Mathf.Min(BattleSession.MaxHeroLevel, selected.Level + 1));
                detailRole.text = "射界 " + Mathf.RoundToInt(currentRange) + (max ? " · 满阶" : Mathf.Abs(upcomingRange - currentRange) > .01f ? " → " + Mathf.RoundToInt(upcomingRange) : " · 保持不变");
                detailInfo.text = max ? "已掌握三阶全部特色。\n点击详情查看机制与触发限制。" : UpgradeSummary(selected.Definition, selected.Level + 1);
                int waiting = upgrades.WaitingLevel(selected.Definition.Id);
                if (waiting > 0) detailInfo.text = "已获：" + UpgradeSummary(selected.Definition, waiting) + "\n等待下次真实特色施放";
                detailRole.text += " · " + FactionName(selected.Definition.Faction);
                int cost = Session.GetUpgradeCost(selectedSlot);
                bool affordable = Session.CanAffordTransaction(cost);
                int advance = Mathf.Max(0, cost - Session.Gold);
                actionButton.Label.text = max ? "已满级" : affordable ? "升级 " + (selected.Level + 1) + "阶 · " + cost + (advance > 0 ? " · 预支 " + advance : " 军饷") :
                    "升级 " + cost + " · 还差 " + Session.GetTransactionShortfall(cost);
                actionButton.Button.interactable = !max && affordable && Session.State != BattleState.Paused && Session.State != BattleState.Victory && Session.State != BattleState.Defeat;
                actionButton.Background.color = !max && affordable ? BattlePalette.Jade : BattlePalette.Mist;
                actionButton.Label.color = !max && affordable ? BattlePalette.Silk : BattlePalette.Ink;
            }
            else if (selectedHero != null)
            {
                HeroDefinition hero = database.FindHero(selectedHero);
                int recruitCost = Session.GetRecruitCost(hero);
                detailName.text = hero.Name + " · 待部署";
                detailRole.text = hero.Role + " · " + (recruitCost == 0 ? "备战免费出阵" : "招募 " + recruitCost + " 军饷");
                detailInfo.text = "金线为可触及道路，形状为朝向示意。\n点击玉石阵台部署；详情查看节奏与成长。";
                actionButton.Label.text = "取消选择";
                actionButton.Button.interactable = true;
                actionButton.Background.color = BattlePalette.Mist;
                actionButton.Label.color = BattlePalette.Ink;
            }
            else
            {
                int tutorialStage = GetTutorialStage();
                int unrecruited = 0;
                foreach (string id in roster) if (Session.IsInRoster(id) && !Session.IsRecruited(id)) unrecruited++;
                detailName.text = tutorialStage < 0 ? (Session.State == BattleState.Preparation ? "布阵迎敌" : "审势调兵") :
                    tutorialStage <= 1 ? "入门 1/3 · 道路覆盖" : tutorialStage == 2 ? "入门 2/3 · 培养核心" : "入门 3/3 · 控制配合";
                detailRole.text = Session.Heroes.Count + " / " + roster.Count + " 名武将已出阵";
                if (Session.IsFreePrepDeployment)
                {
                    detailInfo.text = Session.Heroes.Count == 0 ? "备战期全员免费出阵。\n点「一键布阵」或拖武将到玉石阵台。" :
                        Session.State == BattleState.Preparation ? (unrecruited > 0 ? "尚有 " + unrecruited + " 名武将待出阵。\n可继续布阵或点下方一键补满。" : "已满阵 · 可拖拽守将互换阵位，\n或提前升阶后点击右上开战。") :
                        "点击守将或底部快捷将牌弹出气泡升阶。\n专注养核心与抓准下令时机。";
                    bool showAutoDeploy = Session.State == BattleState.Preparation && unrecruited > 0;
                    actionButton.Label.text = showAutoDeploy ? "一键布阵（余 " + unrecruited + " 将）" :
                        Session.State == BattleState.Preparation ? "已满阵，点击右上开战" : "选将与升级可随时进行";
                    actionButton.Button.interactable = showAutoDeploy;
                    actionButton.Background.color = showAutoDeploy ? BattlePalette.Jade : BattlePalette.Mist;
                    actionButton.Label.color = showAutoDeploy ? BattlePalette.Silk : BattlePalette.Muted;
                }
                else
                {
                    detailInfo.text = Session.Heroes.Count == 0 ? "推荐开局部署 2 到 3 名武将，\n留出军饷在交战中升阶。" :
                        Session.State == BattleState.Preparation ? "已出阵守将可拖拽调位，\n也可点击武将卡继续部署。" :
                        reliefMode ? "点击守将选中，再轻点可直接升阶。\n也可展开将册继续招募补位。" : "点击守将可查看并升阶，\n也可继续招募与补防。";
                    actionButton.Label.text = Session.State == BattleState.Preparation ? "选择武将后部署" : "选将与升级可随时进行";
                    actionButton.Button.interactable = false;
                    actionButton.Background.color = BattlePalette.Mist;
                    actionButton.Label.color = BattlePalette.Muted;
                }
            }
            baseDetailInfo = detailInfo.text;
            RefreshPlacement();
            if (reliefMode)
            {
                bool prep = Session.State == BattleState.Preparation;
                bool inspecting = prep && (selected != null || selectedHero != null);
                expandedDockRoot.gameObject.SetActive(prep);
                UpdateRosterPage();
                prepInfo.gameObject.SetActive(inspecting);
                compactFactions.gameObject.SetActive(!IsDrill && !inspecting);
                detailButton.Rect.gameObject.SetActive(inspecting);
                if (inspecting && string.IsNullOrEmpty(baseDetailInfo)) detailInfo.text = detailInfo.text.Split('\n')[0];
                UiFactory.Move(actionButton.Rect, inspecting ? 1660 : 1590, 994);
                UiFactory.FillWidth(actionButton.Rect, inspecting ? 236 : 306);
                UiFactory.FillWidth(actionButton.Label.rectTransform, inspecting ? 220 : 290);
                int remaining = roster.Count - Session.Heroes.Count;
                actionButton.Label.text = remaining > 0 ? "一键布阵 · " + remaining + " 将" : "换将";
                actionButton.Button.interactable = prep && (remaining > 0 || game != null);
                actionButton.Background.color = remaining > 0 ? BattlePalette.Jade : InkWash.Glass;
                actionButton.Label.color = remaining > 0 ? InkWash.Silk : InkWash.Gold;
            }
            RefreshStratagemUi();
            RefreshQuickRosterBadges();
            RefreshHeroPopup();
            if (noticeUntil <= 0) RefreshHint();
        }

        private void ShowHeroDetails()
        {
            HideStoryPrep();
            CancelGridDrag();
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            HeroDefinition hero = selected == null ? database.FindHero(selectedHero) : selected.Definition;
            if (hero == null) return;
            int tier = selected == null ? 1 : selected.Level;
            if (detailOverlay != null) RemoveObject(detailOverlay.gameObject);
            resumeAfterDetails = Session.State == BattleState.Running;
            if (resumeAfterDetails) { Session.SetPaused(true); GameAudio.SetBattlePaused(true); RefreshHud(); }
            detailOverlay = ui.Rect(root, "武将技能详情", 0, 0, 1920, 1080);
            Image shade = ui.Box(detailOverlay, "详情遮罩", 0, 0, 1920, 1080, new Color(.02f, .08f, .06f, .85f), false);
            shade.raycastTarget = true; StageBleed.Attach(shade, true);
            RectTransform panel = ui.Box(detailOverlay, "详情面板", 390, 175, 1140, 730, BattlePalette.Silk, false).rectTransform;
            UiSkin.DoubleFrame(ui, panel, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            ui.Box(panel, "详情顶玉条", 0, 0, 1140, 5, BattlePalette.Jade, false);
            Text detailsTitle = ui.Label(panel, hero.Name + " · " + hero.Title + " · " + tier + "阶" + (resumeAfterDetails ? " · 阅读中暂停" : ""), 48, 28, 870, 68, 34, BattlePalette.Ink);
            BattleTypography.Display(detailsTitle, 34);
            UiButton close = ui.Button(panel, "关闭", 950, 26, 140, 70, () =>
            { CloseDetails(true); }, BattlePalette.Mist, 28);
            BattleTypography.Flat(close.Background);
            UiSkin.ButtonRim(ui, close, false);
            UiFactory.ExpandHitArea(close.Background, 12);
            close.Label.color = BattlePalette.Ink;
            ui.Label(panel, hero.Description + "\n" + BattleSession.GetAttackTimingDescription(hero, tier) +
                "\n最大射界 " + Mathf.RoundToInt(selected != null ? Session.GetHeroEffectiveRange(selected) : Session.GetHeroEffectiveRange(hero, tier)), 48, 114, 1040, 152, 26, BattlePalette.Muted, TextAnchor.UpperLeft);
            for (int rank = 1; rank <= 3; rank++)
            {
                bool current = rank == tier;
                Image tierCard = ui.Box(panel, "成长卡_" + rank, 48, 286 + (rank - 1) * 136, 1044, 120,
                    current ? new Color(.91f, .96f, .89f, 1f) : BattlePalette.Card, false);
                UiSkin.DoubleFrame(ui, tierCard.rectTransform, current ? BattlePalette.Jade : BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
                ui.Label(tierCard.transform, rank + "阶 · " + BattleSession.GetGrowthDescription(hero, rank), 22, 12,
                    1000, 96, 25, current ? BattlePalette.Jade : BattlePalette.Ink, TextAnchor.MiddleLeft);
            }
        }

        private void ShowBattleRules()
        {
            HideStoryPrep();
            if (game != null) { game.ShowMarchSpeedRules(); return; }
            if (detailOverlay != null) return;
            resumeAfterDetails = Session.State == BattleState.Running;
            if (resumeAfterDetails) { Session.SetPaused(true); GameAudio.SetBattlePaused(true); RefreshHud(); }
            detailOverlay = ui.Rect(root, "战斗规则弹窗", 0, 0, 1920, 1080);
            Image shade = ui.Box(detailOverlay, "规则遮罩", 0, 0, 1920, 1080, new Color(.02f, .08f, .06f, .85f), false);
            shade.raycastTarget = true; StageBleed.Attach(shade, true);
            RectTransform panel = ui.Box(detailOverlay, "规则内容", 390, 210, 1140, 660, BattlePalette.Silk, false).rectTransform;
            UiSkin.DoubleFrame(ui, panel, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            ui.Box(panel, "规则顶玉条", 0, 0, 1140, 5, BattlePalette.Jade, false);
            Text rulesTitle = ui.Label(panel, "进军与军饷" + (resumeAfterDetails ? " · 阅读中暂停" : ""), 48, 30, 1000, 65, 38, BattlePalette.Ink);
            BattleTypography.Display(rulesTitle, 38);
            Text speedTitle = ui.Label(panel, "进军倍率", 48, 122, 1000, 48, 30, BattlePalette.Jade);
            BattleTypography.Display(speedTitle, 30);
            ui.Label(panel, "1／2／3倍进军会加快敌军移动、出兵、波间等待与计时军饷。\n我方攻速、技能冷却与实际用时不随进军倍率改变。", 48, 180, 1040, 106, 28, BattlePalette.Ink, TextAnchor.UpperLeft);
            Text incomeTitle = ui.Label(panel, "当前收入", 48, 315, 1000, 48, 30, BattlePalette.Jade);
            BattleTypography.Display(incomeTitle, 30);
            ui.Label(panel, "基础每进军秒 +" + level.IncomePerSecond.ToString("0.##") + " 军饷 × 当前" + Session.Speed.ToString("0") + "倍\n= 每实际秒 +" + (level.IncomePerSecond * Session.Speed).ToString("0.##") + " 军饷；备战与暂停不计时、不发放计时收入。", 48, 370, 1040, 116, 28, BattlePalette.Ink, TextAnchor.UpperLeft);
            UiButton returnButton = ui.Button(panel, "返回战场", 48, 540, 1040, 88, () => CloseDetails(true), BattlePalette.Jade, 30);
            BattleTypography.Flat(returnButton.Background);
            returnButton.Label.color = BattlePalette.Silk;
        }

        public bool CloseDetails(bool resume)
        {
            if (detailOverlay == null) return false;
            bool restore = resume && resumeAfterDetails && Session.State == BattleState.Paused && !ended;
            resumeAfterDetails = false;
            RemoveObject(detailOverlay.gameObject); detailOverlay = null;
            if (restore) { Session.SetPaused(false); GameAudio.SetBattlePaused(false); GameAudio.SyncBattle(Session); }
            RefreshHud();
            return true;
        }

        private void RefreshPlacement()
        {
            if (range == null || placementGuide == null) return;
            if (gridGraphic != null) { RefreshGridPlacement(); return; }
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            SlotView target = null;
            HeroDefinition definition = selected == null ? database.FindHero(selectedHero) : selected.Definition;
            Point2 position = selected == null ? new Point2() : selected.Position;
            if (selected != null && Session.State == BattleState.Preparation && hoveredSlot >= 0 && !heroViews.ContainsKey(hoveredSlot))
            {
                if (slots.TryGetValue(hoveredSlot, out target)) position = target.Position;
            }
            if (selected == null && definition != null)
            {
                int id = hoveredSlot >= 0 && !heroViews.ContainsKey(hoveredSlot) ? hoveredSlot : previewSlot;
                if (slots.TryGetValue(id, out target)) position = target.Position;
            }
            bool visible = definition != null && (selected != null || target != null);
            bool inspecting = Session.State != BattleState.Running || selectedHero != null || Session.Time <= rangeUntil;
            visible &= inspecting;
            bool moving = selected != null && Session.State == BattleState.Preparation;
            bool choosingSlot = selectedHero != null || moving;
            foreach (KeyValuePair<int, SlotView> pair in slots)
            {
                bool focused = visible && target != null && pair.Value == target;
                pair.Value.Border.effectColor = focused ? BattlePalette.Copper : new Color(.23f, .47f, .38f, .36f);
                Color markerColor = focused ? BattlePalette.Silk : BattlePalette.Leaf;
                markerColor.a = focused ? .76f : .12f;
                pair.Value.Marker.color = markerColor;
                pair.Value.Label.text = heroViews.ContainsKey(pair.Key) || !choosingSlot ? "" :
                    moving ? (focused ? "移" : "") : "+";
            }
            range.gameObject.SetActive(visible);
            nextRange.gameObject.SetActive(false);
            placementGuide.gameObject.SetActive(visible);
            skillPreview.gameObject.SetActive(visible);
            RefreshFactionPlacement(selected, definition, position, visible, target != null);
            selection.gameObject.SetActive(selected != null);
            if (!visible) { placementGuide.Clear(); skillPreview.Clear(); return; }
            int heroLevel = selected == null ? 1 : selected.Level;
            float radius = selected != null ? Session.GetHeroEffectiveRange(selected) : Session.GetHeroEffectiveRange(definition, heroLevel);
            ShowRange(position, radius);
            placementGuide.Show(level, position, radius);
            if (placementGuide.CoverageLength < radius * .8f && !detailInfo.text.Contains("道路覆盖较短"))
                detailInfo.text = "道路覆盖较短，建议换位。\n" + detailInfo.text.Split('\n')[0];
            skillPreview.Show(definition, heroLevel, position, FindSkillReference(position), level);
            if (selected != null && heroLevel < BattleSession.MaxHeroLevel)
            {
                float nextRadius = Session.GetHeroEffectiveRange(definition, heroLevel + 1);
                nextRange.gameObject.SetActive(Mathf.Abs(nextRadius - radius) > .1f);
                UiFactory.Move(nextRange.rectTransform, position.X - nextRadius, position.Y - nextRadius);
                nextRange.rectTransform.sizeDelta = new Vector2(nextRadius * 2, nextRadius * 2);
            }
            if (selected != null) UiFactory.Move(selection.rectTransform, selected.Position.X - 56, selected.Position.Y - 31);
        }

        private Point2 FindSkillReference(Point2 origin)
        {
            float best = float.MaxValue;
            Point2 target = new Point2(origin.X + 150, origin.Y);
            foreach (RouteDefinition route in level.Routes)
                for (int segment = 1; segment < route.Points.Count; segment++)
                {
                    Point2 a = route.Points[segment - 1], b = route.Points[segment];
                    float dx = b.X - a.X, dy = b.Y - a.Y, square = dx * dx + dy * dy;
                    if (square < .001f) continue;
                    float fraction = Mathf.Clamp01(((origin.X - a.X) * dx + (origin.Y - a.Y) * dy) / square);
                    Point2 point = new Point2(a.X + dx * fraction, a.Y + dy * fraction);
                    float distance = Point2.Distance(origin, point);
                    if (distance >= best) continue;
                    best = distance;
                    target = distance < 1 ? b : point;
                }
            return target;
        }

        // 手机没有悬停：选将后先在道路覆盖最多的空阵位显示参考，不执行招募。
        private int FindPreviewSlot(HeroDefinition hero)
        {
            float radius = BattleSession.GetMaximumRange(hero);
            float bestScore = -1;
            int best = -1;
            foreach (SlotDefinition slot in level.Slots)
            {
                if (heroViews.ContainsKey(slot.Id)) continue;
                if (DeploymentRules.Active(level) && !DeploymentRules.IsAvailable(level, slot.Position, Session.Heroes, -1)) continue;
                float score = 0;
                foreach (RouteDefinition route in level.Routes)
                    for (int i = 1; i < route.Points.Count; i++)
                    {
                        Point2 a = route.Points[i - 1], b = route.Points[i];
                        float length = Point2.Distance(a, b);
                        int samples = Mathf.Max(1, Mathf.CeilToInt(length / 25));
                        for (int j = 0; j < samples; j++)
                        {
                            float t = (j + .5f) / samples;
                            if (Point2.Distance(slot.Position, new Point2(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, t))) <= radius)
                                score += length / samples;
                        }
                    }
                if (score > bestScore) { bestScore = score; best = slot.Id; }
            }
            return best;
        }

        private void ShowRange(Point2 position, float radius)
        {
            range.gameObject.SetActive(true);
            UiFactory.Move(range.rectTransform, position.X - radius, position.Y - radius);
            range.rectTransform.sizeDelta = new Vector2(radius * 2, radius * 2);
        }

        private void HandleEvents()
        {
            List<BattleEvent> events = Session.DrainEvents();
            feedbackResults.Clear();
            foreach (BattleEvent item in events) feedbackResults.Add(feedback.Observe(item));
            GameAudio.EventBatch(events, feedbackResults, Session.Time);
            for (int index = 0; index < events.Count; index++)
            {
                BattleEvent battleEvent = events[index];
                HandleGrowthEvent(battleEvent);
                effects.Emit(battleEvent, database.FindHero(battleEvent.HeroId), feedbackResults[index]);
                if (battleEvent.Kind == "attack" || battleEvent.Kind == "basic_attack")
                {
                    HeroUnit unit = Session.Heroes.Find(h => h.Definition.Id == battleEvent.HeroId);
                    if (unit != null && heroViews.ContainsKey(unit.SlotId))
                        heroViews[unit.SlotId].Attack(battleEvent.OccurredAt, battleEvent.Kind == "attack", battleEvent.Target);
                }
                else if (battleEvent.Kind == "hit")
                {
                    UnitView target;
                    if (enemyViews.TryGetValue(battleEvent.TargetEnemyId, out target) ||
                        justRetiredViews.TryGetValue(battleEvent.TargetEnemyId, out target)) target.Hit(battleEvent.OccurredAt);
                }
                else if (battleEvent.Kind == "kill" || battleEvent.Kind == "leak")
                {
                    UnitView target;
                    if (justRetiredViews.TryGetValue(battleEvent.TargetEnemyId, out target)) target.Retire(reliefMode ? uiClock : battleEvent.OccurredAt);
                }
                switch (battleEvent.Kind)
                {
                    case "stratagem_ready":
                        RefreshStratagemUi();
                        break;
                    case "stratagem_cast":
                        hitStopRemaining = 0.25f;
                        shakeRemaining = 0.28f;
                        SetNotice(battleEvent.Text, true);
                        RefreshStratagemUi();
                        break;
                    case "faction_combo":
                        SetNotice(battleEvent.Text + "！");
                        break;
                    case "tactic_picked":
                    case "tactic_buff":
                        if (!string.IsNullOrEmpty(battleEvent.Text)) SetNotice(battleEvent.Text, true);
                        RefreshHud();
                        RefreshCards();
                        break;
                    case "wave":
                        SetNotice(GetTutorialHint() ?? battleEvent.Text);
                        break;
                    case "leak":
                        lossText.text = "-" + Mathf.RoundToInt(battleEvent.Amount);
                        lossUntil = Session.Time + 2.5f;
                        // 抵城当帧更新城防，避免节流刷新让提示和顶栏数值短暂不一致。
                        RefreshHud();
                        SetNotice("敌军突破 · 城防 -" + Mathf.RoundToInt(battleEvent.Amount) +
                            " · 剩余 " + Session.CastleHealth + "/" + Session.EffectiveCastleMaxHealth +
                            (Session.CastleHealth > 0 ? "，继续守关；城防归零才失败。" : "，城防归零。"), true);
                        break;
                    case "boss_warning": case "boss_phase": case "defeat": case "victory":
                        if (!string.IsNullOrEmpty(battleEvent.Text)) SetNotice(battleEvent.Text, true);
                        break;
                    case "notice":
                        EnemyUnit source = Session.Enemies.Find(enemy => enemy.Id == battleEvent.TargetEnemyId);
                        bool bossNotice = string.IsNullOrEmpty(battleEvent.HeroId) && source != null && source.Definition.IsBoss;
                        // 普通技能反馈不抢占入门军令，Boss消息仍可即时覆盖教学。
                        if (!string.IsNullOrEmpty(battleEvent.Text) && (bossNotice || GetTutorialStage() < 0))
                            SetNotice(battleEvent.Text, bossNotice);
                        break;
                    case "upgrade": break;
                    case "recruit": case "move":
                        if (!string.IsNullOrEmpty(battleEvent.Text)) SetNotice(battleEvent.Text + " · 方向示意，实际朝敌军。");
                        break;
                }
            }
        }

        private void SyncFeedback()
        {
            Session.ReadCombatFeedback(feedbackFields, feedbackEnemies);
            effects.SyncCombatFeedback(feedbackFields, level, Session.Heroes);
            foreach (EnemyFeedbackSnapshot state in feedbackEnemies)
            {
                UnitView view;
                if (enemyViews.TryGetValue(state.EnemyId, out view)) view.SetFeedback(state);
            }
            // Boss预警覆盖普通状态，防止新链/燃标记遮掉蓄势提示。
            foreach (EnemyUnit enemy in Session.Enemies)
            {
                UnitView view;
                if (enemyViews.TryGetValue(enemy.Id, out view)) view.SetWarning(enemy.WarningUntil > Session.Time);
            }
        }

        private bool SetNotice(string message, bool priority = false)
        {
            if (priority) HideStoryPrep();
            // 阶段教学和普通操作不能盖住尚未结束的预警或失败反馈。
            if (!priority && priorityNotice && noticeUntil > Session.Time && Session.State != BattleState.Preparation) return false;
            upgradeBannerUntilUi = 0;
            notice.text = message;
            notice.color = reliefMode ? (priority ? InkWash.Alert : InkWash.Silk) : (priority ? BattlePalette.Danger : BattlePalette.Muted);
            if (reliefMode) notice.enabled = priority;

            priorityNotice = priority;
            noticeUntil = Session.Time + 4;
            return true;
        }

        private int GetTutorialStage()
        {
            if (!showHuangjinTutorial || Session.CurrentWave >= 4 || Session.State == BattleState.Victory || Session.State == BattleState.Defeat) return -1;
            return Session.CurrentWave;
        }

        private string GetTutorialHint()
        {
            switch (GetTutorialStage())
            {
                case 0: return "先点武将卡，再点空位；金色道路显示覆盖。选中守将后，开战前可点空位调位。";
                case 1: return "第一波：先点卡片再点空位补阵，让金色覆盖对准道路回转处。";
                case 2: return "第二波：点击守将查看升阶收益，优先升级覆盖稳定的核心输出。";
                case 3: return "第三波：若阵中有控制，让其配合主力输出，用减速、眩晕延长受击时间。";
                default: return null;
            }
        }

        private void RefreshHint()
        {
            if (reliefMode) { notice.enabled = false; return; }
            notice.color = BattlePalette.Muted;
            if (selectedHero != null)
            {
                HeroDefinition hero = database.FindHero(selectedHero);
                int recruitCost = Session.GetRecruitCost(hero);
                notice.text = !Session.CanAffordTransaction(recruitCost) ? "军饷不足：" + hero.Name + "还差 " + Session.GetTransactionShortfall(recruitCost) + " 军饷。" :
                    recruitCost == 0 ? "已选择" + hero.Name + " · 备战免费，点击或拖入玉石阵台部署。" :
                    Session.Gold < recruitCost ? "已选择" + hero.Name + " · 可预支 " + (recruitCost - Session.Gold) + " 补给完成招募。" : "已选择" + hero.Name + " · 点击亮起的空阵位部署。";
            }
            else if (selectedSlot >= 0 && Session.State == BattleState.Preparation)
                notice.text = "已选守将 · 可点空位调位，或查看升阶。";
            else if (GetTutorialHint() != null) notice.text = GetTutorialHint();
            else if (selectedSlot >= 0) notice.text = "已选守将 · 可查看升阶收益。";
            else if (Session.Heroes.Count == 0) notice.text = "先部署武将覆盖道路回转处 · 准备就绪后点击开战";
            else notice.text = Session.IsWaveActive ? "查看上方余敌与敌型 · 点击守将培养核心，也可继续补阵" :
                "下一波将至 · 利用间隙补阵，或点击核心守将查看升阶收益";

        }

        private static void RemoveObject(GameObject item)
        {
            if (item == null) return;
            item.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        private void SyncTacticModal(float realDeltaTime)
        {
            if (Session.State == BattleState.TacticDraft && Session.PendingTacticDraft != null)
            {
                CloseTacticOverview();
                if (tacticModal == null)
                {
                    CloseDetails(false);
                    IRewardProvider provider = game != null ? game.RewardProvider : DisabledRewardProvider.Instance;
                    tacticModal = new BattleTacticModalView(ui, root, Session, provider, () =>
                    {
                        CloseTacticModal();
                        if (game != null && game.IsPauseModalOpen && Session.State == BattleState.Running)
                            Session.SetPaused(true);
                        else
                            GameAudio.SetBattlePaused(false);
                        RefreshHud();
                        RefreshCards();
                    });
                    RefreshHud();
                }
                else
                {
                    tacticModal.Tick(realDeltaTime);
                }
            }
            else if (tacticModal != null)
            {
                CloseTacticModal();
            }
        }

        private void CloseTacticModal()
        {
            if (tacticModal == null) return;
            tacticModal.Dispose();
            tacticModal = null;
        }

        public void ToggleTacticOverview()
        {
            HideStoryPrep();
            CancelGridDrag();
            if (Session.State == BattleState.TacticDraft || ended) return;
            GameAudio.Button();
            if (tacticOverviewOverlay != null) { CloseTacticOverview(); return; }
            resumeAfterTacticOverview = Session.State == BattleState.Running;
            if (resumeAfterTacticOverview) { Session.SetPaused(true); GameAudio.SetBattlePaused(true); RefreshHud(); }
            shakeRemaining = 0f;
            if (battleViewport != null) battleViewport.anchoredPosition = viewportBasePos;
            Func<string, string> epigraph = null;
            if (!Session.IsDrill && game != null && game.StoryEnabled && !game.StoryContent.PreviewOnly
                && StoryProgress.IsCampaignLevel(level.Id))
            {
                StoryCollectionCatalog catalog = StoryCollectionCatalog.Load(database);
                epigraph = catalog.ReadEpigraph;
            }
            tacticOverviewOverlay = BattleTacticModalView.CreateOverviewOverlay(ui, root, Session, () => CloseTacticOverview(), epigraph);
        }

        public bool CloseTacticOverview()
        {
            if (tacticOverviewOverlay == null) return false;
            bool restore = resumeAfterTacticOverview && Session.State == BattleState.Paused && !ended && (game == null || !game.IsPauseModalOpen);
            resumeAfterTacticOverview = false;
            RemoveObject(tacticOverviewOverlay.gameObject);
            tacticOverviewOverlay = null;
            if (restore) { Session.SetPaused(false); GameAudio.SetBattlePaused(false); GameAudio.SyncBattle(Session); }
            RefreshHud();
            return true;
        }

        public void Dispose() { HideStoryPrep(); CloseTacticModal(); CloseTacticOverview(); CloseDetails(false); feedback.Clear(); effects.Dispose(); }

        private sealed class CardView
        {
            public readonly HeroDefinition Definition;
            public readonly UiButton Button;
            public readonly Text Name, Role, Cost, State;
            public readonly Image StatePanel, Focus;
            public readonly Outline Border;
            public CardView(HeroDefinition definition, UiButton button, Text name, Text role, Text cost, Text state, Image statePanel, Image focus)
            {
                Definition = definition; Button = button; Name = name; Role = role; Cost = cost; State = state; StatePanel = statePanel; Focus = focus;
                Border = button.Background.GetComponent<Outline>();
            }
        }

        private sealed class SlotView
        {
            public readonly UiButton Button;
            public readonly Image Marker;
            public readonly Text Label;
            public readonly Point2 Position;
            public readonly Outline Border;
            public SlotView(UiButton button, Image marker, Text label, Point2 position)
            { Button = button; Marker = marker; Label = label; Position = position; Border = marker.GetComponent<Outline>(); }
        }
    }
}
