using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class PvpStage
    {
        private enum SouthLesson { None, Pursuit, Scout }
        private SouthLesson southLesson;
        private int lessonStage;
        private Text lessonTip;
        private PvpCampaignCatalog drillCatalog;
        public bool DrillActive { get { return drillCatalog != null; } }
        private RectTransform drillViewport, drillWorld, drillControls, drillMini, drillFrame;
        private RectTransform drillRoadDots;
        private Image drillShade, drillMiniImage, drillRadius;
        private Text drillStatus, drillSiegeWarning;
        private UiButton drillConfirm, drillCancel;
        private readonly UiButton[] drillViews = new UiButton[3];
        private readonly List<Image> drillPins = new List<Image>();
        private readonly List<Image> drillDots = new List<Image>();
        private readonly List<Point2> drillSamples = new List<Point2>();
        private CampaignCommand pendingDrill;
        private float drillZoom = 1f, drillWidth = 1920f;
        private float drillLeft, drillTop, nextDrillRefresh;
        private bool drillScoutWarning;
        private int drillLevel;
        private const float MiniScale = .06f;
        private const float FieldHeight = 754f;

        // 只缩放世界层。军令、绝计热区和兵牌固定在画布，镜头震动仍交由原特效层处理。
        private void BuildDrillMap(Image vignette)
        {
            drillViewport = ui.Rect(fieldRoot, "会战视窗", 0, 0, 1920, 1080);
            drillViewport.gameObject.AddComponent<RectMask2D>().enabled = false;
            drillWorld = ui.Rect(drillViewport, "会战地形", 0, 0, 1920, 1080);
            drillShade = vignette;
            foreach (Transform layer in new Transform[] {fieldBgMap.transform, drillShade.transform, edgeLayer,
                zoneLayer, ambushLayer, nodeLayer, unitLayer, vfxLayer}) layer.SetParent(drillWorld, false);
            drillRoadDots = ui.Rect(drillWorld, "进军预览", 0, 0, 4800, 2700);
            drillRoadDots.SetSiblingIndex(4);
        }

        private void BuildDrillControls()
        {
            var drag = drillWorld.gameObject.AddComponent<EventTrigger>();
            AddDrillInput(drag, EventTriggerType.Drag, pd =>
            {
                Vector2 now, before;
                if (!LocalPoint(drillViewport, pd, pd.position, out now) ||
                    !LocalPoint(drillViewport, pd, pd.position - pd.delta, out before)) return;
                SetDrillCamera(drillLeft - (now.x - before.x) / drillZoom,
                    drillTop + (now.y - before.y) / drillZoom);
            });
            AddDrillInput(drag, EventTriggerType.Scroll, pd =>
            {
                Vector2 at;
                if (!LocalPoint(drillViewport, pd, pd.position, out at)) return;
                SwitchDrillView(Mathf.Clamp(drillLevel + (pd.scrollDelta.y > 0 ? 1 : -1), 0, 2), at.x, -at.y);
            });
            drillControls = ui.Rect(fieldRoot, "博望演练军令", 0, 0, 1920, 1080);
            lessonTip = AppTheme.Label(ui, drillControls, "", 1432, 117, 465, 65, 20, InkWash.Silk, TextAnchor.MiddleCenter);
            lessonTip.gameObject.AddComponent<Outline>().effectColor = Color.black;
            string[] tabs = { "全图", "战术", "交锋" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int view = i;
                drillViews[i] = AppTheme.Button(ui, drillControls, tabs[i], 22 + i * 106, 122, 98, 54,
                    () => SwitchDrillView(view, 960, FieldHeight / 2), InkWash.Ink, 21);
                drillViews[i].Rect.name = "博望_" + tabs[i];
            }
            AppTheme.Button(ui, drillControls, "定位", 340, 122, 98, 54, LocateDrillHero, BattlePalette.Jade, 21)
                .Rect.name = "博望_定位";

            Image strip = ui.Box(drillControls, "调遣预览", 722, 797, 1178, 61, new Color(.025f,.075f,.085f,.96f));
            ui.Border(strip, BattlePalette.Copper, 1.6f);
            drillStatus = AppTheme.Label(ui, strip.transform, "", 18, 3, 865, 55, 19, InkWash.Silk, TextAnchor.MiddleLeft);
            drillStatus.lineSpacing = .8f;
            drillStatus.verticalOverflow = VerticalWrapMode.Overflow;
            drillConfirm = AppTheme.Button(ui, strip.transform, "确认出征", 886, 5, 170, 51, ConfirmDrill,
                BattlePalette.Jade, 21);
            drillConfirm.Rect.name = "博望_确认军令";
            drillCancel = AppTheme.Button(ui, strip.transform, "取消", 1064, 5, 105, 51,
                () => { pendingDrill = null; nextDrillRefresh = 0; }, InkWash.Ink, 20);
            drillCancel.Rect.name = "博望_取消";

            drillMiniImage = ui.Box(drillControls, "博望_小地图", 1608, 619, 288, 162, Color.white, false);
            drillMiniImage.raycastTarget = true;
            ui.Border(drillMiniImage, BattlePalette.Copper, 2);
            drillMini = drillMiniImage.rectTransform;
            var alert = ui.Box(drillControls, "博望_敌车预警", 1608, 574, 288, 40, new Color(.30f,.07f,.03f,.93f), false);
            drillSiegeWarning = AppTheme.Label(ui, alert.transform, "", 0, 0, 288, 40, 19, InkWash.Silk, TextAnchor.MiddleCenter);
            drillSiegeWarning.raycastTarget = false;
            alert.gameObject.SetActive(false);
            Image frame = ui.Box(drillMini, "视野范围", 0, 0, 1, 1, new Color(1f, .91f, .57f, .14f), false);
            drillFrame = frame.rectTransform;
            // Outline 会在透明图内叠加填色，小地图改用四条贴边的细线。
            for (int i = 0; i < 4; i++)
            {
                RectTransform line = ui.Box(drillFrame, "视野边线", 0, 0, 1, 1, InkWash.Gold, false).rectTransform;
                bool horizontal = i < 2;
                float edge = i % 2;
                line.anchorMin = horizontal ? new Vector2(0, edge) : new Vector2(edge, 0);
                line.anchorMax = horizontal ? new Vector2(1, edge) : new Vector2(edge, 1);
                line.pivot = new Vector2(.5f, .5f);
                line.sizeDelta = horizontal ? new Vector2(0, 2) : new Vector2(2, 0);
            }
            EventTrigger mini = drillMini.gameObject.AddComponent<EventTrigger>();
            AddDrillInput(mini, EventTriggerType.PointerDown, PanMini);
            AddDrillInput(mini, EventTriggerType.Drag, PanMini);
            drillRadius = ui.Circle(drillRoadDots, "伏击触发范围", 0, 0, 1, 1, new Color(1f,.83f,.38f,.8f), true);
        }

        private static void AddDrillInput(EventTrigger target, EventTriggerType type, Action<PointerEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => action((PointerEventData)data));
            target.triggers.Add(entry);
        }

        private static bool LocalPoint(RectTransform rect, PointerEventData pd, Vector2 pos, out Vector2 result)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, pos, pd.pressEventCamera, out result);
        }

        private void PanMini(PointerEventData pd)
        {
            Vector2 pos;
            if (LocalPoint(drillMini, pd, pd.position, out pos))
                SetDrillCamera(pos.x / MiniScale - 960 / drillZoom, -pos.y / MiniScale - FieldHeight / (2 * drillZoom));
        }

        private void ResetDrillMap()
        {
            UpdateRouts(0, true);
            drillScoutWarning = false;
            if (DrillActive && drillControls == null) BuildDrillControls();
            pendingDrill = null;
            nextDrillRefresh = 0;
            drillWidth = DrillActive ? PvpBowangDrill.Width : 1920;
            drillZoom = DrillActive ? .4f : 1;
            var size = new Vector2(drillWidth, DrillActive ? PvpBowangDrill.Height : 1080);
            drillWorld.sizeDelta = fieldBgMap.rectTransform.sizeDelta = drillShade.rectTransform.sizeDelta = size;
            fieldBgMap.raycastTarget = DrillActive;
            foreach (var wing in fieldWingsPair) wing.gameObject.SetActive(!DrillActive);
            drillShade.color = new Color(.02f, .06f, .09f, DrillActive ? .10f : .24f);
            drillViewport.GetComponent<RectMask2D>().enabled = DrillActive;
            UiFactory.Move(drillViewport, 0, DrillActive ? 108 : 0);
            drillViewport.sizeDelta = new Vector2(1920, DrillActive ? FieldHeight : 1080);
            drillRoadDots.gameObject.SetActive(DrillActive);
            if (drillControls != null)
            {
                drillControls.gameObject.SetActive(DrillActive);
                drillWorld.GetComponent<EventTrigger>().enabled = DrillActive;
            }
            if (!DrillActive)
            {
                drillWorld.localScale = Vector3.one;
                UiFactory.Move(drillWorld, 0, 0);
                return;
            }
            drillMiniImage.sprite = fieldBgMap.sprite;
            lessonTip.gameObject.SetActive(southLesson != SouthLesson.None);
            drillLevel = 0;
            SwitchDrillView(0, 960, FieldHeight / 2);
        }

        private void SwitchDrillView(int level, float x, float y)
        {
            float worldX = drillLeft + x / drillZoom, worldY = drillTop + y / drillZoom;
            drillLevel = level;
            drillZoom = level == 0 ? .4f : level == 1 ? 1 : 1.6f;
            drillWorld.localScale = new Vector3(drillZoom, drillZoom, 1);
            drillMini.gameObject.SetActive(level != 0);
            for (int i = 0; i < 3; i++) AppTheme.SelectTab(drillViews[i], level == i);
            SetDrillCamera(worldX - x / drillZoom, worldY - y / drillZoom);
            nextDrillRefresh = 0;
        }

        private void SetDrillCamera(float x, float y)
        {
            drillLeft = Mathf.Clamp(x, 0, Mathf.Max(0, drillWidth - 1920 / drillZoom));
            drillTop = drillLevel == 0 ? 235f : Mathf.Clamp(y, 0, PvpBowangDrill.Height - FieldHeight / drillZoom);
            UiFactory.Move(drillWorld, -drillLeft * drillZoom, -drillTop * drillZoom);
            UiFactory.Move(drillFrame, drillLeft * MiniScale, drillTop * MiniScale);
            drillFrame.sizeDelta = new Vector2(1920, FieldHeight) * (MiniScale / drillZoom);
        }

        private Point2 DrillWorld(float x, float y)
        {
            return new Point2(drillLeft + x / drillZoom, drillTop + (y - 108) / drillZoom);
        }

        private void LocateDrillHero()
        {
            var sq = FindOwnSquad(LatestLocalSnapshot, selectedHeroId);
            Point2 pt = sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering
                ? Match.Session.InternalState.Graph.GetNode(PvpCampaignMapGraph.CampNodeId(LocalSide)).Position : sq.Position;
            if (drillLevel == 0) SwitchDrillView(1, 960, FieldHeight / 2);
            SetDrillCamera(pt.X - 960 / drillZoom, pt.Y - FieldHeight / (2 * drillZoom));
        }

        // 固定敌方前 55 秒的路线，所有命令仍经原会战结算。对手不读取玩家的隐蔽状态。
        private List<CampaignCommand> SouthExercise(CampaignSnapshot snap)
        {
            var orders = new List<CampaignCommand>();
            if (snap.Phase == CampaignPhase.OpeningPrep && lessonStage == 0)
            {
                orders.Add(new CampaignCommand { Side = BotSide, Kind = CampaignCommandKind.DeploySquad,
                    HeroId = "zhao_yun", TargetNodeId = "pass_south", OrderKind = CampaignOrderKind.Advance });
                orders.Add(new CampaignCommand { Side = BotSide, Kind = CampaignCommandKind.LockPrepReady });
                lessonStage = 1;
            }
            else if (snap.Phase == CampaignPhase.Battle)
            {
                if (southLesson == SouthLesson.Scout && lessonStage == 1 && snap.MatchTimeSeconds >= 7)
                {
                    orders.Add(new CampaignCommand { Side = BotSide, Kind = CampaignCommandKind.DispatchAuxUnit,
                        AuxUnitId = "aux_scout", TargetNodeId = "pass_south" });
                    lessonStage = 2;
                }
                // 地形会改变到达时间。骑兵必须抵达南弯才接到追击令，避免提前改道。
                var rider = FindOwnSquad(snap, "zhao_yun");
                if (lessonStage < 3 && rider != null && rider.State == SquadState.Garrisoned &&
                    rider.TargetNodeId == "pass_south" && (southLesson != SouthLesson.Scout || snap.MatchTimeSeconds >= 32))
                {
                    orders.Add(new CampaignCommand { Side = BotSide, Kind = CampaignCommandKind.IssueSquadOrder,
                        HeroId = "zhao_yun", TargetNodeId = PvpCampaignMapGraph.CampNodeId(LocalSide),
                        OrderKind = CampaignOrderKind.Advance });
                    lessonStage = 3;
                }
            }
            return orders;
        }

        // 仅比较己方正在行军的同目标部队。预计时间不含途中接敌和临时增减速。
        private string DrillSupportHint(CampaignSnapshot snap, CampaignSquadRuntime plan, float seconds)
        {
            if (!string.IsNullOrEmpty(plan.AmbushSpotId) || seconds <= 0) return "";
            string fastest = "";
            string south = "";
            float arrival = float.MaxValue;
            foreach (var unit in snap.OwnSquads)
            {
                if (unit.RuntimeId == plan.RuntimeId ||
                    (unit.State != SquadState.Marching && unit.State != SquadState.Engaged) ||
                    unit.TargetNodeId != plan.TargetNodeId || !string.IsNullOrEmpty(unit.AmbushSpotId)) continue;
                var other = DrillActor(unit.RuntimeId);
                if (other == null) continue;
                if (BowangTerrain.Narrow(other.CurrentEdgeId) && !BowangTerrain.Narrow(plan.CurrentEdgeId) &&
                    !plan.PlannedNodePath.Contains("pass_south") &&
                    (plan.TargetNodeId == "camp_east" || plan.TargetNodeId == "camp_west"))
                    south = unit.Name;
                if (unit.State != SquadState.Marching) continue;
                float eta;
                PvpBowangDrill.Measure(Match.Session.InternalState.Graph, other, null, out eta);
                if (eta < arrival) { fastest = unit.Name; arrival = eta; }
            }
            if (south != "") return "　与" + south + "异路，接应请先到南弯";
            if (fastest == "") return "";
            float gap = Mathf.Abs(arrival - seconds);
            return "　" + fastest + (gap < .5f ? "同步抵达" :
                (arrival < seconds ? "早到 " : "晚到 ") + gap.ToString("0.0") + " 秒");
        }

        private void BuildDrillEscort(EntityViewRefs rv, CampaignSquadDto sq, bool own)
        {
            rv.Frame.enabled = false;
            rv.LastX = sq.Position.X;
            rv.Heading = sq.Side == CampaignSide.West ? 1 : -1;
            rv.Ring = ui.Circle(rv.Rect, "选将令圈", -7, 39, 82, 26, InkWash.Gold, true);
            rv.Ring.transform.SetAsFirstSibling();
            Image baseDisc = ui.Circle(rv.Rect, "阵营底色", 0, 40, 68, 23, SideColor(sq.Side, LocalSide));
            baseDisc.transform.SetAsFirstSibling();
            rv.Portrait.rectTransform.sizeDelta = new Vector2(94, 88);
            UiFactory.Move(rv.Portrait.rectTransform, -13, -32);
            UiFactory.Move(rv.FlagBadge.rectTransform, -14, -48);
            rv.Escort = ui.Rect(rv.Rect, "随行部曲", 34, 32, 1, 1);
            rv.Escort.SetAsFirstSibling();
            string sprite = sq.Class == SquadClass.Cavalry ? "cavalry" : sq.Class == SquadClass.Archer ? "archer" :
                sq.Class == SquadClass.Vanguard ? "shield" : "infantry";
            Sprite body = guijinArt != null ? guijinArt.GetEnemySprite(sprite) : null;
            BuildClash(rv, sq);
            if (body == null) return;
            for (int i = 0; i < 6; i++)
            {
                int row = i / 2;
                float x = sq.Class == SquadClass.Cavalry ? -55 - row * 29 : -55 - (i % 2) * 34;
                float y = sq.Class == SquadClass.Cavalry ? (i % 2 == 0 ? -1 : 1) * (13 + row * 8) : (row - 1) * 24;
                Color tint = SideColor(sq.Side, LocalSide);
                tint.a = .55f;
                var soldier = ui.Rect(rv.Escort, "亲兵", x, y, 1, 1);
                rv.Clash.Rest[i] = new Vector2(x, y);
                rv.Clash.Ranks[i] = soldier;
                ui.Circle(soldier, "部曲阵色", -14, 7, 28, 8, tint);
                Image man = ui.Box(soldier, "随行", -21, -29, 42, 42,
                    own ? new Color(.83f,1,.94f) : new Color(1,.78f,.73f), false);
                man.sprite = body;
                man.preserveAspect = true;
            }
        }

        private void UpdateDrillEscort(EntityViewRefs rv, CampaignSquadDto sq, bool selected, bool own)
        {
            rv.Clash.Unit = sq;
            rv.Ring.enabled = selected;
            rv.ClickBtn.Background.raycastTarget = own &&
                (sq.State != SquadState.AmbushHidden || selected || string.IsNullOrEmpty(selectedHeroId));
            if (Mathf.Abs(sq.Position.X - rv.LastX) > .2f) rv.Heading = sq.Position.X > rv.LastX ? 1 : -1;
            rv.LastX = sq.Position.X;
            rv.Escort.gameObject.SetActive(drillLevel != 0 && sq.State != SquadState.AmbushHidden);
            rv.NameBadge.color = own ? UiFactory.Hex("AAFFDD") : UiFactory.Hex("FFAA92");
        }

        private void PlanDrill(string node, string spot)
        {
            pendingDrill = new CampaignCommand
            {
                Kind = CampaignCommandKind.IssueSquadOrder, Side = LocalSide, HeroId = selectedHeroId,
                TargetNodeId = node, TargetAmbushId = spot,
                OrderKind = spot == "" ? CampaignOrderKind.Advance : CampaignOrderKind.SetAmbush
            };
            nextDrillRefresh = 0;
            RenderSnapshot(LatestLocalSnapshot);
            UpdateHud(LatestLocalSnapshot);
        }

        private void ConfirmDrill()
        {
            CampaignCommand cmd = pendingDrill;
            if (cmd == null || cmd.HeroId != selectedHeroId) return;
            pendingDrill = null;
            nextDrillRefresh = 0;
            SendLocalCommand(cmd);
        }

        private void AddPin(ref int count, Point2 pos, Color color)
        {
            if (count == drillPins.Count) drillPins.Add(ui.Circle(drillMini, "战区标记", 0, 0, 8, 8, color));
            Image pin = drillPins[count++];
            pin.gameObject.SetActive(true);
            pin.color = color;
            UiFactory.Move(pin.rectTransform, pos.X * MiniScale - 4, pos.Y * MiniScale - 4);
        }

        // 固定屏幕热区，不让全图模式下的节点和伏位缩成小点。
        private void PinDrillItem(RectTransform rt, Point2 pos, float offsetY, float scale)
        {
            float k = scale / drillZoom;
            rt.localScale = new Vector3(k, k, 1);
            UiFactory.Move(rt, pos.X - rt.sizeDelta.x * k * .5f,
                pos.Y + offsetY / drillZoom - rt.sizeDelta.y * k * .5f);
        }

        private void RefreshDrill(CampaignSnapshot snap)
        {
            drillControls.gameObject.SetActive(!stratagemAimMode);
            if (stratagemAimMode) { pendingDrill = null; nextDrillRefresh = 0; }
            var state = Match.Session.InternalState;
            var graph = state.Graph;
            int count = 0;
            if (southLesson != SouthLesson.None)
            {
                string site = LocalSide == CampaignSide.West ? "西林竹径" : "弃营东弯";
                lessonTip.text = snap.MatchTimeSeconds >= 55 ? "专项结束 · 转入自由对战" :
                    (southLesson == SouthLesson.Scout ? "斥候先行 · 留意预警，及时暴起" : "敌骑南下 · 等追兵入圈再截击") +
                    "\n在「" + site + "」设伏，55 秒后自由对战";
            }
            foreach (var n in ActiveMap.Nodes)
            {
                var view = nodeViews[n.Id];
                float dy = n.Id == "pass_north" ? 100 : n.Id == "pass_south" ? -78 : -76;
                PinDrillItem(view.Button.Rect, n.Position, dy, 1);
                if (drillLevel != 0) AddPin(ref count, n.Position, view.FlagBg.color);
            }
            foreach (var spot in ActiveMap.AmbushSpots)
            {
                var button = ambushButtons[spot.Id];
                bool suggested = southLesson != SouthLesson.None && snap.MatchTimeSeconds < 55 &&
                    spot.Id == (LocalSide == CampaignSide.West ? "amb_sw" : "amb_se");
                if (suggested) button.Background.color = BattlePalette.Danger;
                PinDrillItem(button.Rect, spot.Position, 0, suggested ? 1.38f : 1.1f);
            }
            foreach (var kv in squadViews)
            {
                var rv = kv.Value;
                float k = drillLevel == 0 ? .78f : drillLevel == 1 ? 1.14f : 1.46f;
                var at = rv.Rect.anchoredPosition;
                PinDrillItem(rv.Rect, new Point2(at.x + 34, -at.y + 46), -6, k);
                AnimateClash(rv, snap, k);
            }
            if (drillLevel != 0)
            {
                foreach (var sq in snap.OwnSquads)
                    if (sq.State != SquadState.InCamp && sq.State != SquadState.Recovering)
                        AddPin(ref count, sq.Position, sq.HeroId == selectedHeroId ? Color.white : SideColor(LocalSide, LocalSide));
                foreach (var sq in snap.VisibleEnemySquads) AddPin(ref count, sq.Position, SideColor(BotSide, LocalSide));
                foreach (var aux in snap.VisibleAuxUnits)
                    if (aux.Side != LocalSide && aux.Kind == "siege") AddPin(ref count, aux.Position, InkWash.Gold);
            }
            var threat = BowangRamWarning.Observe(snap, graph);
            drillSiegeWarning.transform.parent.gameObject.SetActive(threat.Count != 0);
            if (threat.Count != 0)
            {
                string lane = threat.Approach == "pass_north" ? "北路" : threat.Approach == "pass_south" ?
                    "南道" : threat.Approach == null ? "敌方" : "中路";
                string advice = threat.Remaining <= 145 ? "速守营门" :
                    threat.Remaining <= 1100 ? "选将点己营" : "沿路截击";
                drillSiegeWarning.text = threat.Count > 1 ? "敌车 ×" + threat.Count + "　" +
                    (threat.Approach == null ? "沿路截击" : lane + "最近") : lane + "冲车　" + advice;
            }
            for (int i = count; i < drillPins.Count; i++) drillPins[i].gameObject.SetActive(false);
            UpdateRouts(snap.MatchTimeSeconds, false);
            var own = FindOwnSquad(snap, selectedHeroId);
            CampaignSquadRuntime plan = own == null ? null : DrillActor(own.RuntimeId);
            // 预警开始、入圈和照破时与暴起按钮同帧刷新，避免提示滞留。
            bool warning = plan != null && plan.State == SquadState.AmbushHidden && plan.DrillScoutApproaching;
            if (!warning && !drillScoutWarning && hudClock < nextDrillRefresh) return;
            drillScoutWarning = warning;
            nextDrillRefresh = hudClock + .12f / Mathf.Max(1, singlePlayerSpeed);
            string error = "";
            if (plan == null || plan.State == SquadState.Recovering) pendingDrill = null;
            if (pendingDrill != null)
            {
                PvpCommandResult result = Match.Session.PreviewDrillOrder(pendingDrill, out plan);
                if (!result.Ok) { error = result.Error; ShowToast(error, true); plan = null; pendingDrill = null; }
            }
            bool preview = pendingDrill != null;
            drillConfirm.Rect.gameObject.SetActive(preview);
            drillCancel.Rect.gameObject.SetActive(preview);
            drillSamples.Clear();
            drillRadius.gameObject.SetActive(false);
            string hint = "博望演练 · 不计战绩　选兵牌，再点据点或「伏」预览行军路线";
            if (plan != null)
            {
                var spot = graph.GetAmbushSpot(plan.AmbushSpotId);
                var node = graph.GetNode(plan.TargetNodeId);
                float seconds;
                float distance = PvpBowangDrill.Measure(graph, plan, drillSamples, out seconds);
                float prep = PvpCampaignVision.GetAmbushPrepSeconds(ActiveMap, spot, plan, drillCatalog.Balance);
                string name = plan.Profile.Name + "　";
                string dest = spot != null ? spot.Name : node != null ? node.Name : "原地";
                if (spot != null)
                {
                    drillRadius.gameObject.SetActive(true);
                    bool counter = !preview && plan.State == SquadState.AmbushHidden && plan.DrillScoutApproaching;
                    float r = counter ? drillCatalog.Balance.AmbushManualRadius : drillCatalog.Balance.AmbushAutoRadius;
                    drillRadius.color = counter ? (plan.ScoutAlertNearby ? new Color(1, .28f, .12f) : Color.white)
                        : new Color(1f, .83f, .38f, .8f);
                    drillRadius.rectTransform.sizeDelta = new Vector2(r * 2, r * 2);
                    UiFactory.Move(drillRadius.rectTransform, spot.Position.X - r, spot.Position.Y - r);
                }
                drillConfirm.Label.text = spot != null ? "确认设伏" : own.State == SquadState.InCamp ? "确认出征" : "确认调兵";
                if (preview || distance > 0)
                {
                    bool defending = plan.TargetNodeId == PvpCampaignMapGraph.CampNodeId(LocalSide) && spot == null;
                    hint = defending && distance == 0 ? name + "就地守营" :
                        name + "→  " + dest + "　路程 " + Mathf.RoundToInt(distance) + "　净行军约 " +
                        seconds.ToString("0.0") + " 秒";
                    if (spot != null) hint += "　另需设伏 " + prep.ToString("0.0") + " 秒";
                    if (preview && own.State == SquadState.InCamp)
                        hint += "　耗粮 " + (plan.HasDeployedBefore ? Math.Max(1, (int)Math.Round(plan.Profile.DeployCost *
                            drillCatalog.Balance.RedeployCostRatio)) : plan.Profile.DeployCost);
                    if (defending)
                    {
                        drillConfirm.Label.text = "确认守营";
                        hint += "\n驻守营门可迎击冲车。重盾正面截停，铁骑沿路迟滞";
                    }
                    else hint += "\n" + BowangTerrain.Hint(plan.CurrentEdgeId, plan.CurrentNodeId, plan.EdgeFromNodeId);
                    if (preview) hint += DrillSupportHint(snap, plan, seconds);
                }
                else if (plan.State == SquadState.AmbushPrep)
                    hint = name + dest + " · 设伏 " + plan.AmbushPrepElapsed.ToString("0.0") + " / " +
                        prep.ToString("0.0") + " 秒　敌方视野内进度会回退";
                else if (plan.State == SquadState.AmbushHidden)
                    hint = name + dest + (plan.ScoutAlertNearby ? " · 斥候入圈，立即暴起！" +
                        (plan.DrillSearchElapsed > 0 ? "　距照破 " + Mathf.Max(0, PvpBowangDrill.SearchTime - plan.DrillSearchElapsed).ToString("0.0") + " 秒" : "") :
                        plan.DrillScoutApproaching ? " · 斥候接近，待入圈后暴起" :
                        " · 本轮潜伏 " + Mathf.Max(0, (int)(snap.MatchTimeSeconds - plan.DrillHiddenAt)) + " 秒" +
                        (PvpBowangDrill.EnemyApproaching(snap, own.Position) ? "　附近可见敌将，同路入圈自动截击" :
                            snap.MatchTimeSeconds - plan.DrillHiddenAt >= PvpBowangDrill.AmbushWait ?
                            "　附近未见敌将，可调往别处" : "　同路敌军入圈自动截击，也可手动暴起"));
                else if (plan.State == SquadState.Engaged)
                    hint = name + (own.Flanked && !BowangTalent.CanBreakOut(own.HeroId) ? "遭受夹击，暂时无法鸣金" :
                        "正在交锋　可调援军或鸣金撤退");
                else if (plan.State == SquadState.Recovering) hint = name + "正在休整";
                else hint = name + "点据点调兵，点「伏」设伏　放大后拖动地图或点小地图转移视野";
                var record = preview ? null : Match.Session.DrillMarch(own.RuntimeId);
                if (record != null && record.Arrived && !plan.DrillScoutApproaching && plan.State != SquadState.Engaged && plan.State != SquadState.Recovering)
                {
                    if (plan.State == SquadState.Garrisoned) hint = name + "已抵达" + dest;
                    hint += "　预计 " + record.Estimate.ToString("0.0") + " 秒 · 实到 " + record.Elapsed.ToString("0.0") + " 秒";
                }
                if (!preview && plan.DrillTalent != null)
                {
                    var skill = plan.DrillTalent;
                    if (own.State == SquadState.InCamp)
                        hint = name + "【" + skill.Talent.Name + "】" + skill.Talent.Rule;
                    else if (!warning && skill.Count > 0 && snap.MatchTimeSeconds - skill.LastAt < 2.4f)
                        hint = name + "发动「" + skill.Talent.Name + "」　" + skill.Talent.Tactic;
                }
                if (!preview && own.OutOfSupply)
                    hint += plan.OutOfSupplyElapsed >= PvpBowangDrill.HungryAfter ?
                        "　断粮疲弱，攻击降低、受伤加重" : "　断粮 " + (int)plan.OutOfSupplyElapsed + " 秒，满 " +
                        (int)PvpBowangDrill.HungryAfter + " 秒疲弱";
                if (!preview && Match.Session.HasShieldLine(plan)) hint += "　许褚结阵 · 近战减伤，斗将反骑";
                if (!preview && plan.State == SquadState.Engaged && plan.Profile.Class == SquadClass.Cavalry &&
                    (BowangTerrain.Narrow(plan.CurrentEdgeId) || plan.CurrentNodeId == "pass_south"))
                    hint += "　狭道无法冲锋";
            }
            drillStatus.rectTransform.sizeDelta = new Vector2(preview ? 865 : 1138, 55);
            drillStatus.text = error == "" ? hint : error;
            for (int i = 0; i < drillSamples.Count; i++)
            {
                if (i == drillDots.Count) drillDots.Add(ui.Circle(drillRoadDots, "行军路标", 0, 0, 10, 10, InkWash.Gold));
                Image dot = drillDots[i];
                dot.gameObject.SetActive(true);
                dot.color = preview ? UiFactory.Hex("FFDF82") : UiFactory.Hex("70E5B6");
                PinDrillItem(dot.rectTransform, drillSamples[i], 0, preview ? 1f : .75f);
            }
            for (int i = drillSamples.Count; i < drillDots.Count; i++) drillDots[i].gameObject.SetActive(false);
        }
    }
}
