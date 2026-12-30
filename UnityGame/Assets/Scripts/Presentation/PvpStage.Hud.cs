using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class PvpStage
    {
        private sealed class HeroCardRefs
        {
            public UiButton Button;
            public Image Portrait;
            public Image ClassBg;
            public Text ClassTag;
            public Text Talent;
            public Text NameLabel;
            public Text StateLabel;
            public Image HpFill;
            public Image MoraleFill;
            public string HeroId;
        }

        private sealed class AuxBtnRefs
        {
            public string UnitId;
            public UiButton Button;
            public Text CostLabel;
            public Text CdLabel;
        }

        private Text topActClockLabel;
        private Text topWestCampLabel;
        private Text topEastCampLabel;
        private Image topWestCampFill;
        private Image topEastCampFill;
        private Text topWestMomLabel;
        private Text topEastMomLabel;
        private Image topMomWestFill;
        private Text topFoodLabel;
        private Text topSupplyLampLabel;
        private Image topSupplyLampBg;
        private UiButton hudReducedFlashBtn;
        private UiButton hudSpeedBtn;
        private UiButton hudPauseBtn;

        private RectTransform prepBannerRoot;
        private Text prepCountdownText;
        private UiButton prepReadyBtn;
        private readonly Dictionary<string, UiButton> prepStratBtns = new Dictionary<string, UiButton>();

        private readonly HeroCardRefs[] heroCards = new HeroCardRefs[6];
        private readonly AuxBtnRefs[] auxButtons = new AuxBtnRefs[3];
        private readonly UiButton[] auxLaneBtns = new UiButton[3];
        private UiButton upgradeOutpostBtn;
        private UiButton stratagemOrbBtn;
        private Image stratagemOrbFill;
        private Text stratagemOrbLabel;
        private Text stratagemOrbChargeLabel;
        private Text stratagemOrbHint;
        private Text topWestSideLabel;
        private Text topEastSideLabel;
        private Text synergyHudLabel;
        private UiButton emoteToggleBtn;

        private void BuildHud()
        {
            // 1. 顶栏（Y: 0..108）
            RectTransform topBar = ui.Rect(hudRoot, "会战顶栏", 0, 0, 1920, 108);
            GuijinTheme.HudHaze(ui, topBar, "顶栏墨底", true, 0, 210, 106);

            UiButton exitBtn = AppTheme.Button(ui, topBar, "退出", 18, 16, 98, 70, Back, InkWash.Ink, 23);
            exitBtn.Rect.name = "PvP_局内退出";
            exitBtn.Label.color = InkWash.Gold;

            // 西营营防条
            topWestSideLabel = AppTheme.Label(ui, topBar, "西营(我)", 126, 13, 84, 30, 19, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleLeft);
            topWestCampLabel = AppTheme.Label(ui, topBar, "1000", 210, 13, 58, 30, 20, InkWash.Silk, TextAnchor.MiddleRight);
            Image wCampTrack = ui.Box(topBar, "西营槽", 126, 44, 142, 14, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
            topWestCampFill = ui.Box(wCampTrack.transform, "西营填", 0, 0, 142, 14, UiFactory.Hex("5BE3A6"), false);

            // 中央双军心拉锯条 + 幕次时钟
            topWestMomLabel = AppTheme.Title(ui, topBar, "1000", 286, 14, 100, 32, 24, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleRight);
            topActClockLabel = AppTheme.Title(ui, topBar, "第一幕 00:00", 412, 8, 416, 42, 30, InkWash.Gold, TextAnchor.MiddleCenter);
            topEastMomLabel = AppTheme.Title(ui, topBar, "1000", 854, 14, 100, 32, 24, UiFactory.Hex("FF7E6B"), TextAnchor.MiddleLeft);

            Image momTrack = ui.Box(topBar, "军心拉锯槽", 286, 54, 668, 24, UiFactory.Hex("C94B3E"), false);
            ui.Border(momTrack, InkWash.Gold, 1.4f);
            topMomWestFill = ui.Box(momTrack.transform, "军心西填", 0, 0, 334, 24, UiFactory.Hex("3CA87B"), false);
            ui.Box(momTrack.transform, "军心中线", 333, -2, 2, 28, InkWash.Silk, false);
            AppTheme.Label(ui, topBar, "军心拉锯", 540, 78, 160, 28, 18, UiFactory.Hex("C8DDD8"), TextAnchor.MiddleCenter);

            // 东营营防条
            topEastSideLabel = AppTheme.Label(ui, topBar, "东营(敌)", 970, 13, 84, 30, 19, UiFactory.Hex("FF7E6B"), TextAnchor.MiddleLeft);
            topEastCampLabel = AppTheme.Label(ui, topBar, "1000", 1054, 13, 58, 30, 20, InkWash.Silk, TextAnchor.MiddleRight);
            Image eCampTrack = ui.Box(topBar, "东营槽", 970, 44, 142, 14, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
            topEastCampFill = ui.Box(eCampTrack.transform, "东营填", 0, 0, 142, 14, UiFactory.Hex("F26A5A"), false);

            // 粮草与粮道状态灯
            topFoodLabel = AppTheme.Title(ui, topBar, "粮草 260 (+4.5/s)", 1128, 20, 250, 32, 20, InkWash.Gold, TextAnchor.MiddleLeft);
            topSupplyLampBg = ui.Box(topBar, "粮道灯底", 1128, 56, 210, 32, new Color(0.08f, 0.28f, 0.22f, 0.94f), true);
            ui.Border(topSupplyLampBg, UiFactory.Hex("5BE3A6"), 1.2f);
            topSupplyLampLabel = AppTheme.Label(ui, topSupplyLampBg.transform, "粮道畅通", 8, 0, 194, 32, 20, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleCenter);

            // 右侧控制按钮（减闪 / 倍速 / 战术暂停）
            hudReducedFlashBtn = AppTheme.Button(ui, topBar, "减闪:关", 1396, 16, 130, 70, ToggleReducedFlash, InkWash.Ink, 22);
            hudReducedFlashBtn.Rect.name = "PvP_局内减闪";
            hudSpeedBtn = AppTheme.Button(ui, topBar, "1× 速", 1540, 16, 120, 70, CycleSpeed, InkWash.Ink, 23);
            hudSpeedBtn.Rect.name = "PvP_倍速开关";
            hudPauseBtn = AppTheme.Button(ui, topBar, "暂停下令", 1674, 16, 220, 70, TogglePause, BattlePalette.Jade, 25);
            hudPauseBtn.Rect.name = "PvP_暂停开关";

            // 2. 密筹期顶部浮动准备条
            prepBannerRoot = ui.Rect(hudRoot, "PvP_密筹操作条", 500, 116, 920, 68);
            Image pb = ui.Box(prepBannerRoot, "密筹墨底", 0, 0, 920, 68, new Color(0.04f, 0.11f, 0.16f, 0.95f), true);
            ui.Border(pb, InkWash.Gold, 1.8f);
            prepCountdownText = AppTheme.Title(ui, prepBannerRoot, "密筹 20s", 16, 12, 170, 44, 22, InkWash.Gold, TextAnchor.MiddleLeft);

            string[] sIds = { "camp_fire_chain", "camp_eight_mist", "camp_forced_rally" };
            string[] sShort = { "火烧连营", "八阵迷雾", "疾行鼓舞" };
            prepStratBtns.Clear();
            for (int i = 0; i < 3; i++)
            {
                string sid = sIds[i];
                UiButton sb = AppTheme.Button(ui, prepBannerRoot, sShort[i], 190 + i * 164, 12, 152, 44, () =>
                {
                    selectedStratagemId = sid;
                    SendLocalCommand(new CampaignCommand { Side = LocalSide, Kind = CampaignCommandKind.SelectStratagem, StratagemId = sid });
                    UpdatePrepStratButtons();
                }, InkWash.Ink, 17);
                sb.Rect.name = "PvP_密筹绝计_" + sid;
                prepStratBtns[sid] = sb;
            }
            prepReadyBtn = AppTheme.Button(ui, prepBannerRoot, "立即开战", 698, 10, 206, 48, () =>
            {
                if (stageMode == StageMode.BotMatch && Match != null && Match.Session != null)
                {
                    SendLocalCommand(new CampaignCommand { Side = LocalSide, Kind = CampaignCommandKind.LockPrepReady });
                    Match.Session.ForceStartBattle();
                }
                else
                {
                    SendLocalCommand(new CampaignCommand { Side = LocalSide, Kind = CampaignCommandKind.LockPrepReady });
                }
            }, BattlePalette.Danger, 21);
            prepReadyBtn.Rect.name = "PvP_锁定开战";
            prepBannerRoot.gameObject.SetActive(false);

            // 3. 底栏（Y: 862..1080）
            RectTransform bottomBar = ui.Rect(hudRoot, "会战底栏", 0, 862, 1920, 218);
            GuijinTheme.HudHaze(ui, bottomBar, "底栏墨底", false, -132, 350, 218);

            // 3A. 左区：6 名主力名将兵牌（宽 1020）
            for (int i = 0; i < 6; i++)
            {
                int slotIdx = i;
                float cx = 22f + i * 168f;
                UiButton card = ui.Button(bottomBar, "", cx, 18, 158, 182, () =>
                {
                    if (LatestLocalSnapshot != null && slotIdx < LatestLocalSnapshot.OwnSquads.Count)
                        SelectHero(LatestLocalSnapshot.OwnSquads[slotIdx].HeroId);
                }, GuijinTheme.Ink, 16);
                card.Rect.name = "PvP_兵牌槽_" + i;
                card.Background.sprite = GuijinTheme.Face(GuijinTheme.Finish.Portrait);

                Image portrait = ui.Box(card.Rect, "头像", 28, 10, 102, 92, Color.white, false);
                portrait.preserveAspect = true;
                Image clsBg = ui.Box(card.Rect, "职阶徽", 8, 8, 48, 22, UiFactory.Hex("2E7F7C"), false);
                Text clsTag = AppTheme.Label(ui, clsBg.transform, "", 0, 0, 48, 22, 13, Color.white, TextAnchor.MiddleCenter);

                Image ribbon = ui.Box(card.Rect, "名将绝活", 27, 78, 104, 25, new Color(.04f,.14f,.13f,.96f), false);
                var ability = AppTheme.Label(ui, ribbon.transform, "", 0, 0, 104, 25, 15, InkWash.Gold, TextAnchor.MiddleCenter);
                Text nameLbl = AppTheme.Title(ui, card.Rect, "", 4, 101, 150, 29, 22, InkWash.Silk, TextAnchor.MiddleCenter);
                Text stLbl = AppTheme.Label(ui, card.Rect, "", 4, 130, 150, 23, 16, InkWash.Gold, TextAnchor.MiddleCenter);

                Image hpTrack = ui.Box(card.Rect, "兵力底", 12, 154, 134, 8, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
                Image hpFill = ui.Box(hpTrack.transform, "兵力填", 0, 0, 134, 8, UiFactory.Hex("5BE3A6"), false);
                Image morTrack = ui.Box(card.Rect, "士气底", 12, 165, 134, 6, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
                Image morFill = ui.Box(morTrack.transform, "士气填", 0, 0, 134, 6, UiFactory.Hex("F2C85B"), false);

                heroCards[i] = new HeroCardRefs
                {
                    Button = card,
                    Portrait = portrait,
                    ClassBg = clsBg,
                    ClassTag = clsTag,
                    Talent = ability,
                    NameLabel = nameLbl,
                    StateLabel = stLbl,
                    HpFill = hpFill,
                    MoraleFill = morFill
                };
            }

            // 3B. 中区：3 种支援兵 + 派兵路线 + 要隘升 Lv2
            AppTheme.Label(ui, bottomBar, "支援路线", 1054, 6, 112, 43, 20, InkWash.Gold, TextAnchor.MiddleLeft);
            string[] laneNames = { "北", "中", "南" };
            string[] laneTargets = { "pass_north", "pass_center", "pass_south" };
            for (int i = 0; i < 3; i++)
            {
                int li = i;
                string lt = laneTargets[i];
                UiButton lb = AppTheme.Button(ui, bottomBar, laneNames[i], 1172 + i * 128, 4, 118, 46, () =>
                {
                    audioDirector.OnUiClick();
                    auxLaneIdx = li;
                    auxTargetNodeId = lt;
                    UpdateHudButtons();
                }, InkWash.Ink, 22);
                lb.Rect.name = "PvP_支援路_" + i;
                auxLaneBtns[i] = lb;
            }

            string[] auxIds = { "aux_scout", "aux_decoy", "aux_siege" };
            string[] auxTitles = { "轻骑斥候", "疑兵虚旗", "护粮冲车" };
            string[] auxCosts = { "30粮", "35粮", "65粮·二幕" };
            for (int i = 0; i < 3; i++)
            {
                string aid = auxIds[i];
                UiButton ab = ui.Button(bottomBar, "", 1054 + i * 168, 56, 158, 92, () =>
                {
                    SendLocalCommand(new CampaignCommand
                    {
                        Side = LocalSide,
                        Kind = CampaignCommandKind.DispatchAuxUnit,
                        AuxUnitId = aid,
                        TargetNodeId = auxTargetNodeId
                    });
                }, GuijinTheme.Ink, 15);
                ab.Rect.name = "PvP_支援_" + aid;
                ui.Border(ab.Background, BattlePalette.Copper, 1.5f);
                AppTheme.Title(ui, ab.Rect, auxTitles[i], 6, 3, 146, 30, 22, InkWash.Silk, TextAnchor.MiddleCenter);
                Text cLbl = AppTheme.Label(ui, ab.Rect, auxCosts[i], 6, 34, 146, 26, 18, InkWash.Gold, TextAnchor.MiddleCenter);
                Text cdLbl = AppTheme.Label(ui, ab.Rect, "就绪", 6, 61, 146, 27, 18, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleCenter);
                auxButtons[i] = new AuxBtnRefs { UnitId = aid, Button = ab, CostLabel = cLbl, CdLabel = cdLbl };
            }

            upgradeOutpostBtn = AppTheme.Button(ui, bottomBar, "加固要隘升 Lv2（二幕解锁）", 1054, 154, 494, 54, () =>
            {
                SendLocalCommand(new CampaignCommand
                {
                    Side = LocalSide,
                    Kind = CampaignCommandKind.UpgradeOutpost,
                    TargetNodeId = selectedNodeId
                });
            }, InkWash.Ink, 21);
            upgradeOutpostBtn.Rect.name = "PvP_升阶要隘";

            // 3C. 右区：归津印玺军师绝计球
            stratagemOrbBtn = ui.Button(bottomBar, "", 1584, 18, 308, 182, ToggleStratagemAim, new Color(0.08f, 0.14f, 0.20f, 0.96f), 20);
            stratagemOrbBtn.Rect.name = "PvP_绝计球";
            ui.Border(stratagemOrbBtn.Background, InkWash.Gold, 2.2f);
            Sprite seal = guijinArt != null ? guijinArt.GetArtifact("imperial_seal") : null;
            if (seal != null)
            {
                Image sic = ui.Box(stratagemOrbBtn.Rect, "印徽", 20, 22, 92, 92, Color.white, false);
                sic.sprite = seal;
                sic.preserveAspect = true;
            }
            stratagemOrbLabel = AppTheme.Title(ui, stratagemOrbBtn.Rect, "火烧连营", 122, 22, 174, 34, 24, InkWash.Gold, TextAnchor.MiddleLeft);
            stratagemOrbChargeLabel = AppTheme.Label(ui, stratagemOrbBtn.Rect, "充能 0%", 122, 60, 174, 28, 18, InkWash.Silk, TextAnchor.MiddleLeft);
            stratagemOrbHint = AppTheme.Label(ui, stratagemOrbBtn.Rect, "",
                122, 92, 174, 28, 18, UiFactory.Hex("9AECE0"), TextAnchor.MiddleLeft);
            Image orbTrack = ui.Box(stratagemOrbBtn.Rect, "充能槽", 18, 142, 272, 20, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
            stratagemOrbFill = ui.Box(orbTrack.transform, "充能填", 0, 0, 0, 20, UiFactory.Hex("F29D38"), false);

            // 4. 左下浮动战吼开关 + 2/4 真实羁绊胶囊
            Image synPill = ui.Box(hudRoot, "羁绊胶囊", 188, 814, 520, 38, new Color(0.04f, 0.10f, 0.14f, 0.90f), true);
            ui.Border(synPill, new Color(0.45f, 0.78f, 0.72f, 0.55f), 1.2f);
            synergyHudLabel = AppTheme.Label(ui, synPill.transform, "", 12, 0, 496, 38, 15, UiFactory.Hex("9AECE0"), TextAnchor.MiddleLeft);

            emoteToggleBtn = AppTheme.Button(ui, hudRoot, "传令战吼", 22, 804, 152, 50, ToggleEmoteDrawer, InkWash.Ink, 21);
            emoteToggleBtn.Rect.name = "PvP_传令战吼";
            emoteToggleBtn.Label.color = InkWash.Gold;

            emoteDrawerRoot = ui.Rect(hudRoot, "战吼抽屉", 22, 560, 260, 244);
            Image edBg = ui.Box(emoteDrawerRoot, "抽屉底", 0, 0, 260, 244, new Color(0.04f, 0.09f, 0.13f, 0.96f), true);
            ui.Border(edBg, InkWash.Gold, 1.4f);
            for (int i = 0; i < EmoteTexts.Length; i++)
            {
                int eid = i;
                UiButton eb = AppTheme.Button(ui, emoteDrawerRoot, EmoteTexts[i], 10, 8 + i * 38, 240, 32, () =>
                {
                    emoteDrawerRoot.gameObject.SetActive(false);
                    SendEmote(eid);
                }, InkWash.Ink, 14);
                eb.Rect.name = "PvP_战吼项_" + i;
            }
            emoteDrawerRoot.gameObject.SetActive(false);
        }

        private void ToggleEmoteDrawer()
        {
            audioDirector.OnUiClick();
            if (emoteDrawerRoot != null)
                emoteDrawerRoot.gameObject.SetActive(!emoteDrawerRoot.gameObject.activeSelf);
        }

        private void SendEmote(int emoteId)
        {
            string me = LocalSide == CampaignSide.West ? "西军" : "东军";
            ShowEmoteBubble(me + "：" + EmoteTexts[Mathf.Clamp(emoteId, 0, EmoteTexts.Length - 1)]);
            if (stageMode == StageMode.LanClient && clientSession != null)
                clientSession.SendEmote(emoteId);
            else if (Match != null)
                Match.SendEmote(emoteId, me);
        }

        private void ToggleStratagemAim()
        {
            if (LatestLocalSnapshot == null || LatestLocalSnapshot.Phase != CampaignPhase.Battle) return;
            if (LatestLocalSnapshot.OwnStratagemCharge < LatestLocalSnapshot.OwnStratagemMaxCharge - 0.1f)
            {
                ShowToast("绝计充能尚未蓄满", true);
                audioDirector.OnUiReject();
                return;
            }
            audioDirector.OnUiClick();
            stratagemAimMode = !stratagemAimMode;
            UpdateAimOverlay();
        }

        private void UpdateHud(CampaignSnapshot snap)
        {
            if (snap == null) return;

            float maxCamp = Catalog.Balance != null ? Catalog.Balance.CampMaxHealth : 1000f;
            float maxMom = Catalog.Balance != null ? Catalog.Balance.MaxMomentum : 1000f;

            bool isWest = LocalSide == CampaignSide.West;
            if (topWestSideLabel != null)
            {
                topWestSideLabel.text = isWest ? "西营(我)" : "西营(敌)";
                topWestSideLabel.color = isWest ? UiFactory.Hex("6DE3AA") : UiFactory.Hex("FF7E6B");
            }
            if (topEastSideLabel != null)
            {
                topEastSideLabel.text = isWest ? "东营(敌)" : "东营(我)";
                topEastSideLabel.color = isWest ? UiFactory.Hex("FF7E6B") : UiFactory.Hex("6DE3AA");
            }
            topWestCampLabel.text = Mathf.CeilToInt(snap.WestCampHealth).ToString();
            topEastCampLabel.text = Mathf.CeilToInt(snap.EastCampHealth).ToString();
            topWestCampFill.rectTransform.sizeDelta = new Vector2(142f * Mathf.Clamp01(snap.WestCampHealth / maxCamp), 14f);
            topEastCampFill.rectTransform.sizeDelta = new Vector2(142f * Mathf.Clamp01(snap.EastCampHealth / maxCamp), 14f);

            topWestMomLabel.text = Mathf.CeilToInt(snap.WestMomentum).ToString();
            topEastMomLabel.text = Mathf.CeilToInt(snap.EastMomentum).ToString();
            float momSum = Math.Max(1f, snap.WestMomentum + snap.EastMomentum);
            float ratioW = Mathf.Clamp(snap.WestMomentum / momSum, 0.04f, 0.96f);
            if (snap.WestMomentum <= 0f) ratioW = 0f;
            else if (snap.EastMomentum <= 0f) ratioW = 1f;
            topMomWestFill.rectTransform.sizeDelta = new Vector2(668f * ratioW, 24f);
            if (maxMom > 0f && snap.Act == CampaignAct.Act3Showdown)
                topActClockLabel.color = UiFactory.Hex("FF9E6A");
            else
                topActClockLabel.color = InkWash.Gold;

            if (snap.Phase == CampaignPhase.OpeningPrep)
            {
                topActClockLabel.text = "密筹初阵 " + Mathf.CeilToInt(snap.PhaseTimerSeconds) + "s";
                prepBannerRoot.gameObject.SetActive(true);
                prepCountdownText.text = "密筹 " + Mathf.CeilToInt(snap.PhaseTimerSeconds) + "s";
                UpdatePrepStratButtons();
            }
            else
            {
                prepBannerRoot.gameObject.SetActive(false);
                int sec = Mathf.Max(0, Mathf.FloorToInt(snap.MatchTimeSeconds));
                string actName = snap.Act == CampaignAct.Act3Showdown ? "第三幕·决战"
                    : (snap.Act == CampaignAct.Act2Standoff ? "第二幕·相持" : "第一幕·争隘");
                topActClockLabel.text = string.Format("{0}  {1:00}:{2:00}", actName, sec / 60, sec % 60);
            }
            UpdateToastPosition();

            topFoodLabel.text = "粮草 " + Mathf.FloorToInt(snap.OwnFood) + " (+" + snap.OwnFoodPerSecond.ToString("0.0") + "/s)";
            bool hasCut = snap.OwnCutEdgeIds != null && snap.OwnCutEdgeIds.Count > 0;
            topSupplyLampLabel.text = hasCut ? ("粮道告警（" + snap.OwnCutEdgeIds.Count + " 处断粮）") : "粮道畅通";
            if (DrillActive)
            {
                int hungry = 0;
                foreach (var unit in snap.OwnSquads)
                    if (unit.OutOfSupply && unit.State != SquadState.Recovering && unit.State != SquadState.InCamp) hungry++;
                string route = hasCut ? snap.OwnCutEdgeIds.Count + "段受阻" : "粮道通";
                topSupplyLampLabel.text = route + (hungry > 0 ? " · " + hungry + "队断粮" : " · 全军有粮");
                hasCut |= hungry > 0;
            }
            topSupplyLampLabel.color = hasCut ? UiFactory.Hex("FF7E6B") : UiFactory.Hex("6DE3AA");
            topSupplyLampBg.color = hasCut ? new Color(0.32f, 0.08f, 0.07f, 0.96f) : new Color(0.08f, 0.28f, 0.22f, 0.94f);

            // 6 将兵牌刷新
            var activeIds = new List<string>();
            for (int i = 0; i < heroCards.Length; i++)
            {
                HeroCardRefs r = heroCards[i];
                if (i >= snap.OwnSquads.Count)
                {
                    r.Button.Rect.gameObject.SetActive(false);
                    continue;
                }
                r.Button.Rect.gameObject.SetActive(true);
                CampaignSquadDto sq = snap.OwnSquads[i];
                r.HeroId = sq.HeroId;
                r.Button.Rect.name = "PvP_兵牌_" + sq.HeroId;
                bool selected = selectedHeroId == sq.HeroId;
                r.Button.Background.sprite = GuijinTheme.Face(selected ? GuijinTheme.Finish.SelectedPortrait : GuijinTheme.Finish.Portrait);
                r.Button.Background.color = sq.State == SquadState.Recovering ? new Color(.73f, .64f, .65f, .93f) : Color.white;

                Sprite face = guijinArt != null ? guijinArt.GetHeroFace(sq.HeroId) : null;
                r.Portrait.sprite = face ?? ui.LoadSprite(UiFactory.PortraitPath(sq.HeroId));
                r.Portrait.color = sq.State == SquadState.Recovering ? new Color(0.55f, 0.55f, 0.55f, 0.7f) : Color.white;

                HeroDefinition hd = database != null ? database.FindHero(sq.HeroId) : null;
                CampaignHeroProfile prof = hd != null ? PvpCampaignHeroCatalog.BuildProfile(hd) : null;
                r.ClassTag.text = prof != null ? prof.ClassTag : "";
                r.NameLabel.text = sq.Name;
                var actor = DrillActive ? DrillActor(sq.RuntimeId) : null;
                var talent = actor != null ? actor.DrillTalent : null;
                r.Talent.transform.parent.gameObject.SetActive(talent != null);
                if (talent != null)
                {
                    int remain = Mathf.CeilToInt(talent.ReadyAt - snap.MatchTimeSeconds);
                    bool active = talent.Count > 0 && snap.MatchTimeSeconds - talent.LastAt < 1.6f;
                    r.Talent.text = talent.Talent.Name + (active ? "！" : remain > 0 ? " " + remain + "秒" : "");
                    r.Talent.color = active ? Color.white : remain > 0 ? GuijinTheme.Mist : InkWash.Gold;
                }

                if (sq.State == SquadState.InCamp)
                    r.StateLabel.text = "待命 " + (prof != null ? prof.DeployCost : 95) + "粮";
                else if (sq.State == SquadState.Recovering)
                    r.StateLabel.text = "休整 " + Mathf.CeilToInt(sq.RecoveryRemaining) + "s";
                else if (sq.ScoutAlertNearby)
                    r.StateLabel.text = DrillActive ? "入圈 · 可暴起" : ui.TouchHints ? "斥候逼近 · 点暴起" : "!斥候逼近(V)";
                else if (DrillWaiting(sq))
                    r.StateLabel.text = "斥候接近 · 待机";
                else if (DrillActive && sq.State == SquadState.AmbushPrep)
                    r.StateLabel.text = "正在设伏";
                else if (sq.State == SquadState.AmbushHidden)
                    r.StateLabel.text = "隐匿设伏";
                else if (sq.InDuel)
                    r.StateLabel.text = "阵前斗将";
                else if (sq.Flanked)
                    r.StateLabel.text = "腹背受敌";
                else if (sq.OutOfSupply)
                    r.StateLabel.text = "断粮中!";
                else if (sq.State == SquadState.Retreating)
                    r.StateLabel.text = "鸣金撤退";
                else if (sq.State == SquadState.Garrisoned)
                    r.StateLabel.text = "固守要隘";
                else
                    r.StateLabel.text = "行军中";

                r.HpFill.rectTransform.sizeDelta = new Vector2(134f * Mathf.Clamp01(sq.Health / Math.Max(1f, sq.MaxHealth)), 8f);
                r.MoraleFill.rectTransform.sizeDelta = new Vector2(134f * Mathf.Clamp01(sq.Morale / 100f), 6f);
                if (sq.State != SquadState.InCamp && sq.State != SquadState.Recovering) activeIds.Add(sq.HeroId);
            }

            if (synergyHudLabel != null)
            {
                synergyHudLabel.text = activeIds.Count == 0
                    ? "在场羁绊：出征 2/4 同阵营名将激活"
                    : ("在场羁绊：" + PvpLoadoutCareerOverlay.FormatRosterSynergyPreview(activeIds, database));
            }

            // 支援兵按钮刷新
            for (int i = 0; i < auxButtons.Length; i++)
            {
                AuxBtnRefs ab = auxButtons[i];
                float cd = i == 0 ? snap.OwnScoutCooldown : (i == 1 ? snap.OwnDecoyCooldown : snap.OwnSiegeCooldown);
                bool locked = i == 2 && (int)snap.Act < 2;
                if (i == 0) ab.CostLabel.text = DrillActive && auxTargetNodeId != "pass_center" ? "30粮 · 探至敌营" : "30粮";
                if (i == 2) ab.CostLabel.text = DrillActive && !locked ? "65粮 · 攻敌营" : "65粮·二幕";
                ab.CdLabel.text = locked ? "二幕解锁" : (cd > 0.1f ? ("冷却 " + Mathf.CeilToInt(cd) + "s") : "就绪");
                ab.CdLabel.color = locked ? UiFactory.Hex("A8A8A0") : (cd > 0.1f ? UiFactory.Hex("FFD180") : UiFactory.Hex("6DE3AA"));
                ab.Button.Button.interactable = !locked && cd <= 0.1f;
            }

            // 升级要隘按钮刷新
            CampaignOutpostStateDto selOp = FindOutpost(snap, selectedNodeId);
            CampaignNodeDef selNode = ActiveMap != null ? ActiveMap.Nodes.Find(n => n != null && n.Id == selectedNodeId) : null;
            if (selOp != null && selNode != null && selOp.Owner == LocalSide && selOp.Level == 1 && (int)snap.Act >= 2 && selOp.SupplyConnected)
            {
                upgradeOutpostBtn.Label.text = "加固「" + selNode.Name + "」升 Lv2（" + selNode.UpgradeCost + " 粮）";
                upgradeOutpostBtn.Button.interactable = snap.OwnFood >= selNode.UpgradeCost;
            }
            else if (selOp != null && selOp.Level >= 2 && selNode != null)
            {
                upgradeOutpostBtn.Label.text = "「" + selNode.Name + "」已达 Lv2（箭塔就绪）";
                upgradeOutpostBtn.Button.interactable = false;
            }
            else
            {
                upgradeOutpostBtn.Label.text = (int)snap.Act < 2 ? "加固要隘升 Lv2（第二幕解锁）" : "点选己方连通要隘升 Lv2";
                upgradeOutpostBtn.Button.interactable = false;
            }

            // 绝计球刷新
            CampaignStratagemDef sDef = Catalog.FindStratagem(snap.OwnStratagemId);
            stratagemOrbLabel.text = sDef != null ? sDef.Name : "火烧连营";
            float pct = snap.OwnStratagemMaxCharge > 0.1f ? Mathf.Clamp01(snap.OwnStratagemCharge / snap.OwnStratagemMaxCharge) : 0f;
            stratagemOrbChargeLabel.text = stratagemAimMode ? "点沙盘施放" :
                pct >= .999f ? "已充满" : "充能 " + Mathf.FloorToInt(pct * 100f) + "%";
            stratagemOrbHint.text = stratagemAimMode
                ? (ui.TouchHints ? "再点此处取消" : "ESC / Q 取消")
                : (ui.TouchHints ? "点此瞄准绝计" : "点此或按 Q 瞄准");
            stratagemOrbFill.rectTransform.sizeDelta = new Vector2(272f * pct, 20f);
            stratagemOrbFill.color = pct >= 0.999f ? UiFactory.Hex("6DE3AA") : UiFactory.Hex("F29D38");

            UpdateHudButtons();
        }

        private void UpdatePrepStratButtons()
        {
            foreach (KeyValuePair<string, UiButton> kv in prepStratBtns)
                AppTheme.SelectTab(kv.Value, kv.Key == selectedStratagemId);
        }

        private void UpdateHudButtons()
        {
            if (hudReducedFlashBtn != null)
                hudReducedFlashBtn.Label.text = PvpFeelDirector.ReducedFlash ? "减闪:开" : "减闪:关";
            bool isSolo = stageMode == StageMode.BotMatch;
            if (hudSpeedBtn != null)
            {
                hudSpeedBtn.Button.interactable = isSolo;
                hudSpeedBtn.Label.text = singlePlayerSpeed.ToString("0.#") + "× 速";
            }
            if (hudPauseBtn != null)
            {
                hudPauseBtn.Button.interactable = isSolo;
                hudPauseBtn.Label.text = singlePlayerPaused ? "▶ 恢复推演" : "❚❚ 暂停下令";
                hudPauseBtn.Background.color = singlePlayerPaused ? BattlePalette.Danger : BattlePalette.Jade;
            }
            for (int i = 0; i < auxLaneBtns.Length; i++)
                if (auxLaneBtns[i] != null) AppTheme.SelectTab(auxLaneBtns[i], i == auxLaneIdx);
        }
    }
}
