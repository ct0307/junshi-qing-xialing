using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 「沙盘会战 · 军师对弈」独立舞台：单人（三档名帅 + 战术暂停/倍速）与好友联机（LAN / 6 位房码中继）共用。
    // 严格保持 YanyiGame.cs 对 PvpStage 的外部构造与生命周期签名零改动。
    public sealed partial class PvpStage : IDisposable
    {
        private sealed class UnityPvpJsonCodec : IPvpJsonCodec
        {
            public string Serialize<T>(T value) { return JsonUtility.ToJson(value); }
            public T Deserialize<T>(string json) { return JsonUtility.FromJson<T>(json); }
        }

        private static readonly string[] EmoteTexts =
        {
            "妙算！佩服",
            "哈哈，中计了吧！",
            "敢来劫粮道否？",
            "阵前斗将，胜负已分！",
            "鸣金暂避，再战三合！",
            "好一场沙盘对弈！"
        };

        private static readonly string[] DefaultSideRosters =
        {
            "guan_yu", "zhang_fei", "zhao_yun", "zhuge_liang", "lv_meng", "hua_tuo"
        };

        private static readonly string[] BotRosterWei =
        {
            "cao_cao", "zhang_liao", "xu_chu", "sima_yi", "guo_jia", "zhang_he"
        };

        private static readonly string[] BotRosterWu =
        {
            "zhou_yu", "lu_xun", "lv_meng", "sun_ce", "taishi_ci", "lu_su"
        };

        private static readonly string[] BotRosterQun =
        {
            "lv_bu", "diao_chan", "jia_xu", "gao_shun", "huang_zhong", "liu_bei"
        };

        public PvpCampaignCatalog Catalog { get; private set; }
        public PvpCampaignMatchController Match { get; private set; }
        public CampaignPhase Phase
        {
            get
            {
                if (stageMode == StageMode.LanClient)
                    return LatestLocalSnapshot != null ? LatestLocalSnapshot.Phase : CampaignPhase.Lobby;
                return Match != null ? Match.Phase : CampaignPhase.Lobby;
            }
        }
        public CampaignSide LocalSide
        {
            get
            {
                if (stageMode == StageMode.LanClient) return CampaignSide.East;
                return localSide;
            }
        }
        public CampaignSide BotSide { get { return PvpCampaignMapGraph.OppositeSide(LocalSide); } }
        public bool InLobby { get { return lobbyPanel != null && lobbyPanel.gameObject.activeSelf; } }
        public CampaignSnapshot LatestLocalSnapshot { get; private set; }
        public PvpGuijinArt GuijinArt { get { return guijinArt; } }
        public PvpProfileService ProfileService { get { return profileService; } }
        public PvpAiTier SelectedAiTier { get { return selectedAiTier; } }
        public string SelectedMapId { get { return selectedMapId; } }
        public int SelectedSideOption { get { return selectedSideOption; } } // 0=West, 1=East, 2=Random
        public CampaignMapDef ActiveMap { get { return DrillActive ? drillCatalog.FindMap("pvp_bowang") : (Catalog != null ? Catalog.FindMap(activeMatchMapId) : null); } }
        public string SelectedStratagemId { get { return selectedStratagemId; } }
        public string SelectedHeroId { get { return selectedHeroId; } }
        public string SelectedNodeId { get { return selectedNodeId; } }
        public bool IsSinglePlayerPaused { get { return singlePlayerPaused; } }
        public float SinglePlayerSpeed { get { return singlePlayerSpeed; } }
        public bool IsStratagemAiming { get { return stratagemAimMode; } }
        public bool IsLoadoutOpen { get { return loadoutCareerOverlay != null && loadoutCareerOverlay.IsLoadoutOpen; } }
        public bool IsCareerOpen { get { return loadoutCareerOverlay != null && loadoutCareerOverlay.IsCareerOpen; } }
        public bool IsGuideManualOpen { get { return guideOverlay != null && guideOverlay.IsManualOpen; } }
        public bool IsPrepGuideVisible { get { return guideOverlay != null && guideOverlay.IsPrepTipVisible; } }
        public bool IsInspectorOpen { get { return guideOverlay != null && guideOverlay.IsInspectorOpen; } }
        public bool IsExitConfirmOpen { get { return exitConfirmOverlay != null && exitConfirmOverlay.gameObject.activeSelf; } }
        public PvpMatchSettlement LastMatchSettlement { get { return lastMatchSettlement; } }
        public string LastEmoteBubbleText { get; private set; }

        private readonly UiFactory ui;
        private readonly RectTransform parentRoot;
        private readonly GameDatabase database;
        private readonly Action onClose;
        private readonly UnityPvpJsonCodec codec = new UnityPvpJsonCodec();
        private readonly int botSeed;

        private PvpGuijinArt guijinArt;
        private readonly bool ownsFactory;
        private PvpProfileService profileService;
        private readonly PvpAudioDirector audioDirector = new PvpAudioDirector();
        private PvpFeelDirector feelDirector;
        private PvpGuideOverlay guideOverlay;
        private PvpLoadoutCareerOverlay loadoutCareerOverlay;
        private PvpCampaignBot aiBot;

        private RectTransform root;
        private RectTransform lobbyPanel;
        private RectTransform lobbyChoices;
        private RectTransform soloSetup;
        private UiButton lobbyBack;
        private RectTransform battleRoot;
        private RectTransform fieldRoot;
        private RectTransform hudRoot;
        private RectTransform overlayRoot;
        private RectTransform exitConfirmOverlay;

        private Image lobbyBgMap;
        private readonly RawImage[] lobbySideWings = new RawImage[2];
        private Text lobbyMapSummaryLabel;
        private Text lobbyRosterSummaryLabel;
        private UiButton lobbyRankBtn;
        private UiButton lobbyLoadoutBtn;
        private UiButton lobbyReducedFlashBtn;
        private readonly Dictionary<string, UiButton> lobbyMapBtns = new Dictionary<string, UiButton>();
        private readonly UiButton[] lobbyAiTierBtns = new UiButton[3];
        private readonly UiButton[] lobbySideBtns = new UiButton[3];

        private PvpAiTier selectedAiTier = PvpAiTier.Standard;
        private string selectedMapId = "pvp_bowang";
        private string activeMatchMapId = "pvp_bowang";
        private int selectedSideOption; // 0=西军, 1=东军, 2=随机
        private CampaignSide localSide = CampaignSide.West;
        private string selectedStratagemId = "camp_fire_chain";
        private string selectedHeroId = "";
        private string selectedNodeId = "pass_center";
        private string auxTargetNodeId = "pass_center";
        private int auxLaneIdx = 1; // 0=north, 1=mid(center), 2=south

        private bool singlePlayerPaused;
        private float singlePlayerSpeed = 1.0f;
        private bool stratagemAimMode;
        private bool matchResultSettled;
        private PvpMatchSettlement lastMatchSettlement;
        private CampaignPhase lastObservedPhase = CampaignPhase.Lobby;
        private float hudClock;
        private float toastUntil = -10f;
        private Text toastLabel;
        private Image toastBg;
        private RectTransform emoteBubbleRoot;
        private Text emoteBubbleText;
        private float emoteBubbleUntil = -10f;
        private RectTransform emoteDrawerRoot;
        private readonly List<RawImage> fieldSideWings = new List<RawImage>();
        private readonly List<UnityEngine.Object> tempAssets = new List<UnityEngine.Object>();

        public PvpStage(
            UiFactory ui,
            RectTransform parentRoot,
            GameDatabase database,
            Action onClose,
            int botSeed,
            MetaProfileService metaService = null,
            IMetaStorage pvpStorage = null)
        {
            ownsFactory = ui == null;
            this.ui = ui ?? new UiFactory();
            this.parentRoot = parentRoot;
            this.database = database;
            this.onClose = onClose;
            this.botSeed = botSeed == 0 ? 101 : botSeed;

            LoadCatalog();
            guijinArt = this.ui.Guijin;
            profileService = new PvpProfileService(pvpStorage, database, Catalog, metaService);
            selectedAiTier = profileService.PreferredAiTier;
            selectedMapId = profileService.PreferredMapId;
            activeMatchMapId = selectedMapId;
            if (profileService.ActiveLoadout != null && !string.IsNullOrEmpty(profileService.ActiveLoadout.StratagemId))
                selectedStratagemId = PvpProgressionEngine.MapLegacyStratagemId(profileService.ActiveLoadout.StratagemId);

            BuildShell();
            ShowLobby();
        }

        private void LoadCatalog()
        {
            TextAsset asset = Resources.Load<TextAsset>("Game/pvp-campaign-catalog");
            if (asset != null && !string.IsNullOrEmpty(asset.text))
                Catalog = JsonUtility.FromJson<PvpCampaignCatalog>(asset.text);
            if (Catalog == null)
                Catalog = new PvpCampaignCatalog();
        }

        private void BuildShell()
        {
            root = ui.Rect(parentRoot, "沙盘会战舞台根", 0, 0, 1920, 1080);
            Image bg = ui.Box(root, "舞台底色", 0, 0, 1920, 1080, GuijinTheme.Night, false);
            StageBleed.Attach(bg, true);

            BuildLobbyPanel();
            BuildLanPanel();
            BuildBattleShell();
            BuildExitConfirmOverlay();
            BuildToastAndEmote();

            guideOverlay = new PvpGuideOverlay(ui, root, guijinArt, () => audioDirector.OnUiClick());
            loadoutCareerOverlay = new PvpLoadoutCareerOverlay(
                ui, root, database, Catalog, guijinArt, profileService,
                OnLoadoutUpdated,
                () => audioDirector.OnUiClick(),
                ShowToast,
                hero => guideOverlay.ShowHeroInspector(hero, null, true));
        }

        private void BuildLobbyPanel()
        {
            lobbyPanel = ui.Rect(root, "沙盘会战大厅", 0, 0, 1920, 1080);
            lobbyBgMap = ui.Box(lobbyPanel, "大厅底图", 0, 0, 1920, 1080, Color.white, false);
            lobbyBgMap.preserveAspect = false;
            BuildSideWingsFor(lobbyBgMap.transform, lobbySideWings);

            Image veil = ui.Box(lobbyPanel, "大厅夜幕", 0, 0, 1920, 1080, new Color(0.03f, 0.08f, 0.12f, 0.72f), false);
            StageBleed.Attach(veil, true);

            // 顶栏（返回帅帐 / 段位战绩 / 6将编阵 / 军师指南 / 减闪开关）
            Transform topLeft = StageShift.Create(ui, lobbyPanel, "大厅顶左", true).transform;
            lobbyBack = AppTheme.Button(ui, topLeft, "返回帅帐", 40, 28, 196, 72, Back, InkWash.Ink, 26);
            lobbyBack.Rect.name = "PvP_返回帅帐";

            Transform topRight = StageShift.Create(ui, lobbyPanel, "大厅顶右", false).transform;
            lobbyRankBtn = AppTheme.Button(ui, topRight, "段位 · 战绩", 1030, 28, 228, 72, () =>
            {
                if (loadoutCareerOverlay != null) loadoutCareerOverlay.ShowCareer();
            }, InkWash.Ink, 23);
            lobbyRankBtn.Rect.name = "PvP_段位战绩";
            lobbyRankBtn.Label.color = InkWash.Gold;

            lobbyLoadoutBtn = AppTheme.Button(ui, topRight, "整军编阵", 1274, 28, 208, 72, () =>
            {
                if (loadoutCareerOverlay != null) loadoutCareerOverlay.ShowLoadout();
            }, BattlePalette.Jade, 26);
            lobbyLoadoutBtn.Rect.name = "PvP_整军编阵";
            lobbyLoadoutBtn.Label.color = InkWash.Silk;

            UiButton guideBtn = AppTheme.Button(ui, topRight, "军师指南", 1498, 28, 182, 72, () =>
            {
                if (guideOverlay != null) guideOverlay.ShowManual();
            }, InkWash.Ink, 24);
            guideBtn.Rect.name = "PvP_演武指南";

            lobbyReducedFlashBtn = AppTheme.Button(ui, topRight, "减闪：关", 1696, 28, 184, 72, ToggleReducedFlash, InkWash.Ink, 23);
            lobbyReducedFlashBtn.Rect.name = "PvP_减闪开关";

            // 首屏只选玩法。单人布阵、好友房间各自管理战图，演练独立于排位设置。
            lobbyChoices = ui.Rect(lobbyPanel, "会战模式选择", 0, 0, 1920, 1080);
            Text title = AppTheme.Title(ui, lobbyChoices, "沙盘会战 · 军师对弈", 420, 120, 1080, 80, 60, InkWash.Gold, TextAnchor.MiddleCenter);
            UiTextGradient.ApplyGold(title, false);
            AppTheme.Label(ui, lobbyChoices, "率六将争要隘，截粮道，破敌营", 360, 206, 1200, 44, 27, InkWash.Silk, TextAnchor.MiddleCenter);
            string pauseHint = ui.TouchHints ? "点右上角暂停下令" : "按 Space 暂停下令";
            BuildModeCard(244, "单人对弈", "三档名帅 · 可调倍速", pauseHint + "，从容布阵",
                "zhuge_liang", null, "挑选战场", "PvP_单人备战", () => SetSoloSetup(true));
            BuildModeCard(988, "好友约战", "局域网直连 · 跨网房码", "双方需使用相同版本和地图",
                "guan_yu", "zhang_fei", "进入好友联机房", "PvP_进入联机房", OpenLanPanel);

            GuijinTheme.Rule(ui, lobbyChoices, 248, 882, 1424);
            AppTheme.Title(ui, lobbyChoices, "博望演练", 260, 910, 320, 48, 32, InkWash.Gold);
            AppTheme.Label(ui, lobbyChoices, "不计战绩与军功", 260, 961, 320, 36, 22, InkWash.Silk);
            AppTheme.Button(ui, lobbyChoices, "南道追兵", 620, 916, 320, 78,
                () => StartSolo(true, SouthLesson.Pursuit), InkWash.Ink, 26).Rect.name = "博望_追兵";
            AppTheme.Button(ui, lobbyChoices, "斥候探伏", 976, 916, 320, 78,
                () => StartSolo(true, SouthLesson.Scout), InkWash.Ink, 26).Rect.name = "博望_探伏";
            AppTheme.Button(ui, lobbyChoices, "博望大地图", 1332, 916, 340, 78,
                () => StartSolo(true), InkWash.Ink, 26).Rect.name = "PvP_博望演练";

            soloSetup = ui.Rect(lobbyPanel, "单人备战", 0, 0, 1920, 1080);
            AppTheme.Title(ui, soloSetup, "单人对弈", 240, 126, 450, 76, 56, InkWash.Gold);
            AppTheme.Label(ui, soloSetup, "约 8～12 分钟　·　常规会战可获得军功", 690, 142, 990, 50, 24, InkWash.Silk, TextAnchor.MiddleRight);
            RectTransform options = UiSkin.OrnatePanel(ui, soloSetup, "会战军议", 220, 228, 1480, 530, false, 2.2f, true);
            AppTheme.Title(ui, options, "战场", 52, 48, 176, 84, 31, InkWash.Gold);
            string[] mIds = { "pvp_bowang", "pvp_chibi", "pvp_dingjun" };
            string[] mNames = { "博望古道", "赤壁连环岸", "定军山险道" };
            lobbyMapBtns.Clear();
            for (int i = 0; i < mIds.Length; i++)
            {
                string mid = mIds[i];
                UiButton mb = AppTheme.Button(ui, options, mNames[i], 244 + i * 402, 48, 380, 84, () =>
                {
                    audioDirector.OnUiClick();
                    selectedMapId = mid;
                    if (profileService != null) profileService.PreferredMapId = mid;
                    RefreshLobbyVisuals();
                }, InkWash.Ink, 29);
                mb.Rect.name = "PvP_战图_" + mid;
                lobbyMapBtns[mid] = mb;
            }

            lobbyMapSummaryLabel = AppTheme.Label(ui, options, "", 248, 142, 1180, 78, 24, UiFactory.Hex("B8DCD4"));
            GuijinTheme.Rule(ui, options, 54, 237, 1370);
            AppTheme.Title(ui, options, "对手", 52, 264, 176, 48, 31, InkWash.Gold);
            AppTheme.Label(ui, options, "排位上限", 52, 312, 176, 36, 22, InkWash.Silk);
            string[] aiLabels = { "初阵 · 曹仁（200 分）", "老练 · 张郃（750 分）", "毒士 · 司马懿（不限）" };
            for (int i = 0; i < 3; i++)
            {
                int tierVal = i;
                UiButton ab = AppTheme.Button(ui, options, aiLabels[i], 244 + i * 402, 264, 380, 84, () =>
                {
                    audioDirector.OnUiClick();
                    selectedAiTier = (PvpAiTier)tierVal;
                    if (profileService != null) profileService.PreferredAiTier = selectedAiTier;
                    RefreshLobbyVisuals();
                }, InkWash.Ink, 25);
                ab.Rect.name = "PvP_难度_" + i;
                lobbyAiTierBtns[i] = ab;
            }

            AppTheme.Title(ui, options, "我方", 52, 390, 176, 84, 31, InkWash.Gold);
            string[] sideLabels = { "执西营", "执东营", "随机分营" };
            for (int i = 0; i < 3; i++)
            {
                int opt = i;
                UiButton sb = AppTheme.Button(ui, options, sideLabels[i], 244 + i * 402, 390, 380, 84, () =>
                {
                    audioDirector.OnUiClick();
                    selectedSideOption = opt;
                    RefreshLobbyVisuals();
                }, InkWash.Ink, 27);
                sb.Rect.name = "PvP_阵营_" + i;
                lobbySideBtns[i] = sb;
            }

            AppTheme.Title(ui, soloSetup, "出战军阵", 256, 794, 640, 48, 30, InkWash.Gold);
            lobbyRosterSummaryLabel = AppTheme.Label(ui, soloSetup, "", 256, 852, 980, 132, 24, InkWash.Silk, TextAnchor.UpperLeft);
            AppTheme.Button(ui, soloSetup, "立即开战", 1256, 842, 410, 106, StartSoloCampaign,
                BattlePalette.Danger, 36).Rect.name = "PvP_开始单人会战";
            SetSoloSetup(false);
        }

        private void BuildModeCard(float x, string title, string summary, string hint, string first, string second,
            string action, string buttonName, Action choose)
        {
            var card = UiSkin.OrnatePanel(ui, lobbyChoices, title, x, 284, 688, 548, false, 2.2f, true);
            bool solo = second == null;
            GuijinTheme.LakeWindow(ui, card, 20, 20, 648, 234, solo ? .14f : .86f);
            GuijinTheme.OfficerOnDeck(ui, card, "主将", guijinArt.GetHeroFullCutout(first), solo ? 344 : 236, 236, 256, 206);
            if (!solo) GuijinTheme.OfficerOnDeck(ui, card, "副将", guijinArt.GetHeroFullCutout(second), 452, 236, 230, 206);
            GuijinTheme.Plate(ui, card, "战牌窗棂", 20, 20, 648, 234, GuijinTheme.Finish.Rim);
            AppTheme.Title(ui, card, title, 28, 266, 632, 60, 40, InkWash.Gold, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, card, summary, 28, 330, 632, 42, 26, InkWash.Silk, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, card, hint, 28, 374, 632, 38, 22, UiFactory.Hex("B8DCD4"), TextAnchor.MiddleCenter);
            AppTheme.Button(ui, card, action, 94, 434, 500, 82, choose,
                solo ? BattlePalette.Danger : BattlePalette.Jade, 31).Rect.name = buttonName;
        }

        private void SetSoloSetup(bool show)
        {
            lobbyChoices.gameObject.SetActive(!show);
            soloSetup.gameObject.SetActive(show);
            lobbyBack.Label.text = show ? "返回大厅" : "返回帅帐";
            lobbyBack.Rect.name = show ? "PvP_返回选模式" : "PvP_返回帅帐";
        }

        private void BuildBattleShell()
        {
            battleRoot = ui.Rect(root, "沙盘会战战斗层", 0, 0, 1920, 1080);
            fieldRoot = ui.Rect(battleRoot, "沙盘地图容器", 0, 0, 1920, 1080);
            BuildFieldLayers();

            hudRoot = ui.Rect(battleRoot, "会战HUD层", 0, 0, 1920, 1080);
            BuildHud();

            overlayRoot = ui.Rect(battleRoot, "会战演播覆盖层", 0, 0, 1920, 1080);
            feelDirector = new PvpFeelDirector(ui, fieldRoot, vfxLayer, overlayRoot, guijinArt);
            battleRoot.gameObject.SetActive(false);
        }

        private void BuildExitConfirmOverlay()
        {
            exitConfirmOverlay = ui.Rect(root, "PvP_退出确认弹窗", 0, 0, 1920, 1080);
            Image dim = ui.Box(exitConfirmOverlay, "退出遮罩", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.08f, 0.78f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;

            RectTransform card = UiSkin.OrnatePanel(ui, exitConfirmOverlay, "退出确认卡", 660, 360, 600, 300, false, 2f, true);
            AppTheme.Title(ui, card, "确定退出当前沙盘会战？", 40, 48, 520, 48, 28, InkWash.Gold, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, card, "退出将中止本局并回到大厅（不结算未完成对局积分）。", 40, 114, 520, 56, 18, InkWash.Silk, TextAnchor.MiddleCenter);

            UiButton stayBtn = AppTheme.Button(ui, card, "继续对弈", 66, 204, 210, 56, () =>
            {
                audioDirector.OnUiClick();
                exitConfirmOverlay.gameObject.SetActive(false);
            }, BattlePalette.Jade, 22);
            stayBtn.Rect.name = "PvP_取消退出";

            UiButton leaveBtn = AppTheme.Button(ui, card, "返回大厅", 324, 204, 210, 56, () =>
            {
                audioDirector.OnUiClick();
                exitConfirmOverlay.gameObject.SetActive(false);
                TeardownNetworkAndMatch();
                ShowLobby();
            }, BattlePalette.Danger, 22);
            leaveBtn.Rect.name = "PvP_确认退出";
            exitConfirmOverlay.gameObject.SetActive(false);
        }

        private void BuildToastAndEmote()
        {
            toastBg = ui.Box(root, "PvP_提示条", 710, 114, 500, 40, new Color(0.04f, 0.09f, 0.13f, 0.94f), true);
            ui.Border(toastBg, InkWash.Gold, 1.4f);
            toastLabel = AppTheme.Label(ui, toastBg.transform, "", 12, 0, 476, 40, 17, InkWash.Gold, TextAnchor.MiddleCenter);
            toastBg.gameObject.SetActive(false);

            emoteBubbleRoot = ui.Rect(root, "PvP_战吼气泡", 56, 780, 360, 56);
            Image bbg = ui.Box(emoteBubbleRoot, "气泡墨底", 0, 0, 360, 56, new Color(0.05f, 0.13f, 0.18f, 0.96f), true);
            ui.Border(bbg, UiFactory.Hex("6DE3AA"), 1.6f);
            emoteBubbleText = AppTheme.Label(ui, emoteBubbleRoot, "", 14, 0, 332, 56, 19, InkWash.Silk, TextAnchor.MiddleCenter);
            emoteBubbleRoot.gameObject.SetActive(false);
        }

        private void ShowLobby()
        {
            drillCatalog = null;
            southLesson = SouthLesson.None;
            HideOverlays();
            if (toastBg != null) toastBg.gameObject.SetActive(false);
            if (emoteBubbleRoot != null) emoteBubbleRoot.gameObject.SetActive(false);
            if (guideOverlay != null) guideOverlay.HidePrepGuide();
            if (lanPanel != null) lanPanel.gameObject.SetActive(false);
            if (battleRoot != null) battleRoot.gameObject.SetActive(false);
            if (lobbyPanel != null) lobbyPanel.gameObject.SetActive(true);
            SetSoloSetup(false);
            stageMode = StageMode.BotMatch;
            stratagemAimMode = false;
            singlePlayerPaused = false;
            lastObservedPhase = CampaignPhase.Lobby;
            audioDirector.OnEnterMenu();
            RefreshLobbyVisuals();
        }

        private void RefreshLobbyVisuals()
        {
            CampaignMapDef map = Catalog.FindMap(selectedMapId);
            if (map != null)
            {
                Sprite mapSp = ui.LoadSprite(map.MapResource);
                if (lobbyBgMap != null && mapSp != null)
                {
                    lobbyBgMap.sprite = mapSp;
                    ApplySideWingsTexture(lobbySideWings, mapSp.texture);
                }
                if (lobbyMapSummaryLabel != null)
                    lobbyMapSummaryLabel.text = map.Story;
            }

            foreach (KeyValuePair<string, UiButton> kv in lobbyMapBtns)
                AppTheme.SelectTab(kv.Value, kv.Key == selectedMapId);
            for (int i = 0; i < lobbyAiTierBtns.Length; i++)
                if (lobbyAiTierBtns[i] != null) AppTheme.SelectTab(lobbyAiTierBtns[i], i == (int)selectedAiTier);
            for (int i = 0; i < lobbySideBtns.Length; i++)
                if (lobbySideBtns[i] != null) AppTheme.SelectTab(lobbySideBtns[i], i == selectedSideOption);

            if (lobbyReducedFlashBtn != null)
                lobbyReducedFlashBtn.Label.text = PvpFeelDirector.ReducedFlash ? "减闪：开" : "减闪：关";
            if (lobbyRankBtn != null && profileService != null)
            {
                PvpRankInfo r = profileService.CurrentRank;
                lobbyRankBtn.Label.text = r.Title + " · " + profileService.Profile.RankPoints + "分";
            }
            if (lobbyRosterSummaryLabel != null && profileService != null && profileService.ActiveLoadout != null)
            {
                PvpLoadoutSlot slot = profileService.ActiveLoadout;
                var names = new List<string>();
                for (int i = 0; i < slot.HeroIds.Count; i++)
                {
                    HeroDefinition hd = database != null ? database.FindHero(slot.HeroIds[i]) : null;
                    names.Add(hd != null ? hd.Name : slot.HeroIds[i]);
                }
                CampaignStratagemDef sCfg = Catalog.FindStratagem(slot.StratagemId);
                lobbyRosterSummaryLabel.text = slot.Name + "　" + string.Join(" · ", names.ToArray())
                    + "\n绝计　" + (sCfg != null ? sCfg.Name : "火烧连营")
                    + " ｜ " + PvpLoadoutCareerOverlay.FormatRosterSynergyPreview(slot.HeroIds, database);
            }
            RefreshLanHeaderButtons();
        }

        private void OnLoadoutUpdated()
        {
            if (profileService != null && profileService.ActiveLoadout != null)
                selectedStratagemId = PvpProgressionEngine.MapLegacyStratagemId(profileService.ActiveLoadout.StratagemId);
            RefreshLobbyVisuals();
        }

        private void ToggleReducedFlash()
        {
            audioDirector.OnUiClick();
            PvpFeelDirector.ReducedFlash = !PvpFeelDirector.ReducedFlash;
            RefreshLobbyVisuals();
            UpdateHudButtons();
            ShowToast(PvpFeelDirector.ReducedFlash ? "已开启减闪模式" : "已关闭减闪模式", false);
        }

        private List<string> GetLocalRoster()
        {
            if (profileService != null && profileService.ActiveLoadout != null &&
                profileService.ActiveLoadout.HeroIds != null && profileService.ActiveLoadout.HeroIds.Count > 0)
            {
                return new List<string>(profileService.ActiveLoadout.HeroIds);
            }
            return new List<string>(DefaultSideRosters);
        }

        private string[] PickBotRoster(string mapId)
        {
            if (mapId == "pvp_chibi") return BotRosterWei;
            if (mapId == "pvp_dingjun") return BotRosterQun;
            return BotRosterWu;
        }

        private string PickBotStratagem(PvpAiTier tier)
        {
            if (tier == PvpAiTier.Master) return "camp_eight_mist";
            if (tier == PvpAiTier.Standard) return "camp_fire_chain";
            return "camp_forced_rally";
        }

        public void StartSoloCampaign()
        {
            StartSolo(false);
        }

        private void StartSolo(bool drill, SouthLesson lesson = SouthLesson.None)
        {
            audioDirector.OnUiClick();
            TeardownNetworkAndMatch();
            stageMode = StageMode.BotMatch;
            southLesson = lesson;
            lessonStage = 0;
            drillCatalog = drill ? PvpBowangDrill.CreateCatalog(Catalog, codec) : null;
            PvpCampaignCatalog localCatalog = drillCatalog ?? Catalog;
            activeMatchMapId = drill ? "pvp_bowang" : selectedMapId;
            if (selectedSideOption == 1) localSide = CampaignSide.East;
            else if (selectedSideOption == 2) localSide = ((Environment.TickCount & 1) == 0) ? CampaignSide.West : CampaignSide.East;
            else localSide = CampaignSide.West;

            List<string> ownRoster = GetLocalRoster();
            List<string> botRoster = new List<string>(PickBotRoster(activeMatchMapId));
            if (lesson != SouthLesson.None) botRoster = new List<string>(DefaultSideRosters);
            string ownStrat = selectedStratagemId;
            string botStrat = PickBotStratagem(selectedAiTier);

            List<string> westRoster = localSide == CampaignSide.West ? ownRoster : botRoster;
            List<string> eastRoster = localSide == CampaignSide.West ? botRoster : ownRoster;
            string westStrat = localSide == CampaignSide.West ? ownStrat : botStrat;
            string eastStrat = localSide == CampaignSide.West ? botStrat : ownStrat;

            Match = new PvpCampaignMatchController(database, localCatalog, codec, activeMatchMapId, westRoster, westStrat, (uint)botSeed);
            Match.SetClientLoadoutForLocal(eastRoster, eastStrat);
            Match.StartLocalMatch();

            aiBot = new PvpCampaignBot(localCatalog, BotSide, selectedAiTier, (uint)(botSeed + 37));
            EnterBattleScreen();
        }

        private void EnterBattleScreen()
        {
            HideOverlays();
            ClearFieldViews();
            if (toastBg != null) toastBg.gameObject.SetActive(false);
            if (feelDirector != null) feelDirector.Reset();
            if (lobbyPanel != null) lobbyPanel.gameObject.SetActive(false);
            if (lanPanel != null) lanPanel.gameObject.SetActive(false);
            if (battleRoot != null) battleRoot.gameObject.SetActive(true);

            matchResultSettled = false;
            lastMatchSettlement = null;
            singlePlayerPaused = false;
            singlePlayerSpeed = 1.0f;
            stratagemAimMode = false;
            reconnectAttemptTimer = 0f;
            selectedHeroId = "";
            selectedNodeId = "pass_center";
            lastObservedPhase = CampaignPhase.Lobby;

            RebuildStaticMapGeometry();
            if (!DrillActive && guideOverlay != null) guideOverlay.ShowPrepGuideIfFirstTime();
            UpdatePlayer(0f);
        }

        public void UpdatePlayer()
        {
            UpdatePlayer(Mathf.Min(0.1f, Mathf.Max(0f, Time.unscaledDeltaTime)));
        }

        private void UpdatePlayer(float dt)
        {
            hudClock += dt;
            UpdateToastAndEmote(dt);
            PollLanDiscovery();

            if (InLobby || InLanPanel) return;

            if (stageMode == StageMode.LanClient)
            {
                if (clientSession != null)
                {
                    clientSession.Update(dt);
                    if (clientSession.WaitingForReconnect && !clientSession.ConnectionLostPermanently)
                    {
                        reconnectAttemptTimer += dt;
                        if (reconnectAttemptTimer >= 2.0f)
                        {
                            reconnectAttemptTimer = 0f;
                            clientSession.TryReconnectOnce();
                        }
                    }
                    else
                    {
                        reconnectAttemptTimer = 0f;
                    }
                    UpdateReconnectOverlay(clientSession.WaitingForReconnect, clientSession.ReconnectGraceRemaining, clientSession.ConnectionLostPermanently);
                    if (clientSession.HandshakeAccepted && clientSession.ActiveMapId != activeMatchMapId)
                    {
                        activeMatchMapId = clientSession.ActiveMapId;
                        RebuildStaticMapGeometry();
                    }
                    LatestLocalSnapshot = clientSession.LatestSnapshot;
                    ConsumeVisibleEvents(clientSession.DrainEvents());
                    ConsumeEmotes(clientSession.DrainEmotes());
                    string rejectReason = clientSession.ConsumeRejectReason();
                    if (!string.IsNullOrEmpty(rejectReason))
                    {
                        ShowToast(rejectReason, true);
                    }
                }
            }
            else if (Match != null)
            {
                bool simActive = !(stageMode == StageMode.BotMatch && singlePlayerPaused);
                float simDt = simActive ? (dt * (stageMode == StageMode.BotMatch ? singlePlayerSpeed : 1.0f)) : 0f;

                if (stageMode == StageMode.LanHost)
                {
                    UpdateReconnectOverlay(Match.WaitingForReconnect, Match.ReconnectGraceRemaining, Match.PeerDisconnectedPermanently);
                }

                if (stageMode == StageMode.BotMatch && aiBot != null && Match.Session != null && simActive)
                {
                    CampaignSnapshot botSnap = Match.Session.BuildSnapshot(BotSide, false, Match.LastSnapshotSequence);
                    List<CampaignCommand> botCmds = DrillActive && southLesson != SouthLesson.None && botSnap.MatchTimeSeconds < 55f
                        ? SouthExercise(botSnap) : aiBot.Decide(botSnap);
                    for (int i = 0; i < botCmds.Count; i++)
                    {
                        Match.Session.Execute(botCmds[i]);
                    }
                }

                Match.Update(simDt);
                LatestLocalSnapshot = Match.Session != null
                    ? Match.Session.BuildSnapshot(LocalSide, false, Match.LastSnapshotSequence)
                    : null;
                if (LatestLocalSnapshot != null)
                {
                    LatestLocalSnapshot.HostRematchRequested = Match.HostRematchRequested;
                    LatestLocalSnapshot.ClientRematchRequested = Match.ClientRematchRequested;
                }
                if (Match.Session != null)
                    ConsumeVisibleEvents(Match.Session.DrainViewEvents(LocalSide, false));
                ConsumeEmotes(Match.DrainEmotes());
            }

            HandleHotkeys();

            if (LatestLocalSnapshot != null)
            {
                if (LatestLocalSnapshot.Phase != lastObservedPhase)
                {
                    bool localWon = LatestLocalSnapshot.HasResult && IsLocalWinner(LatestLocalSnapshot.Result);
                    audioDirector.OnPhaseEntered(LatestLocalSnapshot.Phase, localWon);
                    if (LatestLocalSnapshot.Phase == CampaignPhase.Battle && guideOverlay != null)
                        guideOverlay.HidePrepGuide();
                    if (LatestLocalSnapshot.Phase == CampaignPhase.MatchResult && LatestLocalSnapshot.HasResult)
                        OnMatchFinished(LatestLocalSnapshot.Result);
                    else if (LatestLocalSnapshot.Phase == CampaignPhase.OpeningPrep && lastObservedPhase == CampaignPhase.MatchResult)
                    {
                        HideOverlays();
                        matchResultSettled = false;
                        lastMatchSettlement = null;
                        if (aiBot != null) aiBot.Reset();
                    }
                    lastObservedPhase = LatestLocalSnapshot.Phase;
                }

                bool wonNow = LatestLocalSnapshot.HasResult && IsLocalWinner(LatestLocalSnapshot.Result);
                audioDirector.SyncSnapshot(LatestLocalSnapshot, wonNow);
                RenderSnapshot(LatestLocalSnapshot);
                UpdateHud(LatestLocalSnapshot);
            }

            if (feelDirector != null) feelDirector.Tick(dt);
        }

        private void HandleHotkeys()
        {
            if (LatestLocalSnapshot == null) return;
            if (IsLoadoutOpen || IsCareerOpen || IsGuideManualOpen || IsExitConfirmOpen) return;

            if (stageMode == StageMode.BotMatch && Input.GetKeyDown(KeyCode.Space))
                TogglePause();
            if (stageMode == StageMode.BotMatch && Input.GetKeyDown(KeyCode.X))
                CycleSpeed();
            if (Input.GetKeyDown(KeyCode.Q))
                ToggleStratagemAim();
            if (Input.GetKeyDown(KeyCode.B) && !string.IsNullOrEmpty(selectedHeroId))
                IssueOrderToSelected(CampaignOrderKind.Retreat, "", "");
            if (Input.GetKeyDown(KeyCode.V) && !string.IsNullOrEmpty(selectedHeroId))
                TriggerManualAmbush(selectedHeroId);

            KeyCode[] numKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6 };
            for (int i = 0; i < numKeys.Length; i++)
            {
                if (Input.GetKeyDown(numKeys[i]) && i < LatestLocalSnapshot.OwnSquads.Count)
                    SelectHero(LatestLocalSnapshot.OwnSquads[i].HeroId);
            }
        }

        private void ConsumeVisibleEvents(List<CampaignEventDto> events)
        {
            if (events == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                CampaignEventDto ev = events[i];
                if (DrillActive && ev.Kind == "squad_routed") StartRout(ev);
                audioDirector.OnVisibleEvent(ev);
                if (feelDirector != null) feelDirector.OnVisibleEvent(ev, LocalSide);
            }
        }

        private void ConsumeEmotes(List<PvpEmotePayload> emotes)
        {
            if (emotes == null) return;
            for (int i = 0; i < emotes.Count; i++)
            {
                PvpEmotePayload e = emotes[i];
                int idx = Mathf.Clamp(e.EmoteId, 0, EmoteTexts.Length - 1);
                ShowEmoteBubble((e.SenderName ?? "对方") + "：" + EmoteTexts[idx]);
            }
        }

        private PvpCommandResult SendLocalCommand(CampaignCommand cmd)
        {
            if (cmd == null) return PvpCommandResult.Fail("指令为空");
            cmd.Side = LocalSide;
            if (stageMode == StageMode.LanClient)
            {
                if (clientSession != null) clientSession.SendCommand(cmd);
                audioDirector.OnUiClick();
                return PvpCommandResult.Success();
            }
            if (Match == null) return PvpCommandResult.Fail("对局未就绪");
            PvpCommandResult res = LocalSide == CampaignSide.West
                ? Match.SubmitHostCommand(cmd)
                : Match.SubmitBotOrClientCommand(cmd);
            audioDirector.OnLocalCommandResult(cmd, res);
            if (!res.Ok && !string.IsNullOrEmpty(res.Error))
                ShowToast(res.Error, true);
            else if (res.Ok && Match != null && Match.Session != null)
            {
                LatestLocalSnapshot = Match.Session.BuildSnapshot(LocalSide, false, Match.LastSnapshotSequence);
                LatestLocalSnapshot.HostRematchRequested = Match.HostRematchRequested;
                LatestLocalSnapshot.ClientRematchRequested = Match.ClientRematchRequested;
                RenderSnapshot(LatestLocalSnapshot);
                UpdateHud(LatestLocalSnapshot);
            }
            return res;
        }

        private void OnMatchFinished(CampaignMatchResult result)
        {
            if (!DrillActive && !matchResultSettled && profileService != null)
            {
                matchResultSettled = true;
                bool isMulti = stageMode == StageMode.LanHost || stageMode == StageMode.LanClient;
                string oppLabel = isMulti ? "好友联机" : PvpProgressionEngine.AiTierShortLabel(selectedAiTier);
                lastMatchSettlement = profileService.RecordMatch(result, LocalSide == CampaignSide.West, isMulti, selectedAiTier, oppLabel);
            }
            ShowResultOverlay(result);
        }

        private bool IsLocalWinner(CampaignMatchResult result)
        {
            if (result == null || result.Winner == PvpMatchWinner.Draw) return false;
            return (LocalSide == CampaignSide.West && result.Winner == PvpMatchWinner.Host)
                || (LocalSide == CampaignSide.East && result.Winner == PvpMatchWinner.Client);
        }

        private void TogglePause()
        {
            if (stageMode != StageMode.BotMatch) return;
            audioDirector.OnUiClick();
            singlePlayerPaused = !singlePlayerPaused;
            UpdateHudButtons();
            ShowToast(singlePlayerPaused ? "已战术暂停：仍可给全部 6 将依次下令" : "恢复推演", false);
        }

        private void CycleSpeed()
        {
            if (stageMode != StageMode.BotMatch) return;
            audioDirector.OnUiClick();
            if (singlePlayerSpeed < 1.2f) singlePlayerSpeed = 1.5f;
            else if (singlePlayerSpeed < 1.8f) singlePlayerSpeed = 2.0f;
            else singlePlayerSpeed = 1.0f;
            UpdateHudButtons();
        }

        private void ShowToast(string message, bool isWarn)
        {
            if (toastBg == null || toastLabel == null) return;
            toastLabel.text = message ?? "";
            toastLabel.color = isWarn ? UiFactory.Hex("FF9E8A") : InkWash.Gold;
            UpdateToastPosition();
            toastBg.transform.SetAsLastSibling();
            toastBg.gameObject.SetActive(true);
            toastUntil = hudClock + 2.2f;
        }

        private void UpdateToastPosition()
        {
            if (toastBg == null) return;
            bool inPrep = (prepBannerRoot != null && prepBannerRoot.gameObject.activeSelf)
                || (LatestLocalSnapshot != null && LatestLocalSnapshot.Phase == CampaignPhase.OpeningPrep);
            // 顶部留给密筹与绝计操作说明，避免刚恢复推演的消息遮住取消提示。
            toastBg.rectTransform.anchoredPosition = DrillActive && !stratagemAimMode ? new Vector2(710, -191) : inPrep || stratagemAimMode
                ? new Vector2(1398f, -814f)
                : new Vector2(710f, -114f);
        }

        private void ShowEmoteBubble(string text)
        {
            LastEmoteBubbleText = text ?? "";
            if (emoteBubbleRoot == null || emoteBubbleText == null) return;
            emoteBubbleText.text = LastEmoteBubbleText;
            emoteBubbleRoot.SetAsLastSibling();
            emoteBubbleRoot.gameObject.SetActive(true);
            emoteBubbleUntil = hudClock + 3.2f;
        }

        private void UpdateToastAndEmote(float dt)
        {
            if (toastBg != null && toastBg.gameObject.activeSelf)
            {
                if (hudClock >= toastUntil) toastBg.gameObject.SetActive(false);
                else UpdateToastPosition();
            }
            if (emoteBubbleRoot != null && emoteBubbleRoot.gameObject.activeSelf && hudClock >= emoteBubbleUntil)
                emoteBubbleRoot.gameObject.SetActive(false);
        }

        private void BuildSideWingsFor(Transform anchor, RawImage[] pair)
        {
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float x = left ? -360f : 1920f;
                GameObject go = new GameObject(left ? "远翼_左" : "远翼_右", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(anchor, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, 0f);
                rt.sizeDelta = new Vector2(360f, 1080f);
                var ri = go.GetComponent<RawImage>();
                ri.raycastTarget = false;
                ri.color = new Color(0.55f, 0.62f, 0.66f, 0.85f);
                ri.uvRect = left ? new Rect(0.18f, 0f, -0.18f, 1f) : new Rect(1f, 0f, -0.18f, 1f);
                pair[i] = ri;
            }
        }

        private static void ApplySideWingsTexture(RawImage[] pair, Texture tex)
        {
            for (int i = 0; i < pair.Length; i++)
                if (pair[i] != null) pair[i].texture = tex;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Back()
        {
            if (IsInspectorOpen) { guideOverlay.HideInspector(); return; }
            if (IsGuideManualOpen) { guideOverlay.HideManual(); return; }
            if (IsLoadoutOpen) { loadoutCareerOverlay.HideLoadout(); return; }
            if (IsCareerOpen) { loadoutCareerOverlay.HideCareer(); return; }
            if (IsExitConfirmOpen) { exitConfirmOverlay.gameObject.SetActive(false); return; }
            if (stratagemAimMode) { stratagemAimMode = false; UpdateAimOverlay(); return; }
            if (DrillActive && pendingDrill != null) { pendingDrill = null; nextDrillRefresh = 0; return; }
            if (InLanPanel) { TeardownNetworkAndMatch(); ShowLobby(); return; }
            if (InLobby)
            {
                audioDirector.OnUiClick();
                if (soloSetup.gameObject.activeSelf) { SetSoloSetup(false); return; }
                if (onClose != null) onClose();
                return;
            }
            if (exitConfirmOverlay != null)
            {
                exitConfirmOverlay.SetAsLastSibling();
                exitConfirmOverlay.gameObject.SetActive(true);
            }
        }

        public void Dispose()
        {
            TeardownNetworkAndMatch();
            if (feelDirector != null) { feelDirector.Dispose(); feelDirector = null; }
            if (ownsFactory) ui.ReleaseArt();
            guijinArt = null;
            for (int i = 0; i < tempAssets.Count; i++) SafeDestroy(tempAssets[i]);
            tempAssets.Clear();
            if (root != null) { SafeDestroy(root.gameObject); root = null; }
        }
    }
}
