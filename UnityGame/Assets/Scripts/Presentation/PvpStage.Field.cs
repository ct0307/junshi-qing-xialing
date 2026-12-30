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
        private sealed class NodeViewRefs
        {
            public string NodeId;
            public UiButton Button;
            public Image FlagBg;
            public Text LevelBadge;
            public Text StatusLabel;
            public Image ProgressFill;
            public Image HpFill;
        }

        private sealed class EdgeSegmentRefs
        {
            public string EdgeId;
            public bool IsShortcut;
            public readonly List<Image> Segments = new List<Image>();
        }

        private sealed class EntityViewRefs
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Portrait;
            public Image Frame;
            public Image HpFill;
            public Image MoraleFill;
            public Text NameBadge;
            public Text FlagBadge;
            public UiButton ClickBtn;
            public RectTransform Escort;
            public DrillClash Clash;
            public Image Ring;
            public float LastX;
            public int Heading;
        }

        private Image fieldBgMap;
        private readonly RawImage[] fieldWingsPair = new RawImage[2];
        private RectTransform edgeLayer;
        private RectTransform zoneLayer;
        private RectTransform ambushLayer;
        private RectTransform nodeLayer;
        private RectTransform unitLayer;
        private RectTransform vfxLayer;
        private RectTransform quickOrderBar;
        private RectTransform aimCatcherLayer;

        private readonly Dictionary<string, EdgeSegmentRefs> edgeViews = new Dictionary<string, EdgeSegmentRefs>(StringComparer.Ordinal);
        private readonly Dictionary<string, NodeViewRefs> nodeViews = new Dictionary<string, NodeViewRefs>(StringComparer.Ordinal);
        private readonly Dictionary<string, UiButton> ambushButtons = new Dictionary<string, UiButton>(StringComparer.Ordinal);
        private readonly Dictionary<int, EntityViewRefs> squadViews = new Dictionary<int, EntityViewRefs>();
        private readonly Dictionary<int, EntityViewRefs> auxViews = new Dictionary<int, EntityViewRefs>();
        private readonly Dictionary<int, EntityViewRefs> convoyViews = new Dictionary<int, EntityViewRefs>();
        private readonly Dictionary<int, EntityViewRefs> fogViews = new Dictionary<int, EntityViewRefs>();
        private readonly Dictionary<int, Image> zoneVisuals = new Dictionary<int, Image>();

        private readonly Dictionary<int, float> lastRenderedSquadX = new Dictionary<int, float>();

        private UiButton quickGarrisonBtn;
        private UiButton quickRaidBtn;
        private UiButton quickRetreatBtn;
        private UiButton quickBurstBtn;
        private UiButton quickDetailBtn;

        private void BuildFieldLayers()
        {
            fieldBgMap = ui.Box(fieldRoot, "沙盘底图", 0, 0, 1920, 1080, Color.white, false);
            fieldBgMap.preserveAspect = false;
            BuildSideWingsFor(fieldBgMap.transform, fieldWingsPair);

            // 轻微暗角烘托金/红粮道与人物立绘对比度（严格遵循归津美术基准）
            Image vignette = ui.Box(fieldRoot, "沙盘压暗层", 0, 0, 1920, 1080, new Color(0.02f, 0.06f, 0.09f, 0.24f), false);
            vignette.raycastTarget = false;

            edgeLayer = ui.Rect(fieldRoot, "粮道连线层", 0, 0, 1920, 1080);
            zoneLayer = ui.Rect(fieldRoot, "绝计区域层", 0, 0, 1920, 1080);
            ambushLayer = ui.Rect(fieldRoot, "林隘伏点层", 0, 0, 1920, 1080);
            nodeLayer = ui.Rect(fieldRoot, "战略节点层", 0, 0, 1920, 1080);
            unitLayer = ui.Rect(fieldRoot, "部队单位层", 0, 0, 1920, 1080);
            vfxLayer = ui.Rect(fieldRoot, "归津特效层", 0, 0, 1920, 1080);

            BuildDrillMap(vignette);
            BuildQuickOrderBar();
            BuildAimCatcherLayer();
        }

        private void BuildQuickOrderBar()
        {
            quickOrderBar = ui.Rect(fieldRoot, "PvP_浮控军令条", 0, 0, 344, 48);
            Image bg = ui.Box(quickOrderBar, "浮控墨底", 0, 0, 344, 48, new Color(0.03f, 0.08f, 0.12f, 0.96f), true);
            ui.Border(bg, InkWash.Gold, 1.5f);

            quickGarrisonBtn = AppTheme.Button(ui, quickOrderBar, "固守", 6, 6, 62, 36, () => IssueOrderToSelected(CampaignOrderKind.Garrison, ResolveGarrisonNodeId(selectedHeroId), ""), InkWash.Ink, 15);
            quickGarrisonBtn.Rect.name = "PvP_浮控_固守";
            quickRaidBtn = AppTheme.Button(ui, quickOrderBar, "劫粮", 74, 6, 62, 36, () =>
            {
                string enemyMid = LocalSide == CampaignSide.West ? "pass_east_mid" : "pass_west_mid";
                IssueOrderToSelected(CampaignOrderKind.RaidSupply, enemyMid, "");
            }, InkWash.Ink, 15);
            quickRaidBtn.Rect.name = "PvP_浮控_劫粮";
            quickRetreatBtn = AppTheme.Button(ui, quickOrderBar, "鸣金", 142, 6, 62, 36, () => IssueOrderToSelected(CampaignOrderKind.Retreat, "", ""), InkWash.Ink, 15);
            quickRetreatBtn.Rect.name = "PvP_浮控_鸣金";
            quickBurstBtn = AppTheme.Button(ui, quickOrderBar, "暴起", 210, 6, 62, 36, () => TriggerManualAmbush(selectedHeroId), BattlePalette.Danger, 15);
            quickBurstBtn.Rect.name = "PvP_浮控_暴起";
            quickDetailBtn = AppTheme.Button(ui, quickOrderBar, "详情", 278, 6, 60, 36, () =>
            {
                if (guideOverlay == null || string.IsNullOrEmpty(selectedHeroId)) return;
                HeroDefinition hd = database != null ? database.FindHero(selectedHeroId) : null;
                CampaignSquadDto live = FindOwnSquad(LatestLocalSnapshot, selectedHeroId);
                guideOverlay.ShowHeroInspector(hd, live, DrillActive);
            }, BattlePalette.Jade, 15);
            quickDetailBtn.Rect.name = "PvP_浮控_详情";

            quickOrderBar.gameObject.SetActive(false);
        }

        private void BuildAimCatcherLayer()
        {
            aimCatcherLayer = ui.Rect(fieldRoot, "PvP_绝计落点层", 0, 108, 1920, 754);
            Image hit = ui.Box(aimCatcherLayer, "瞄准热区", 0, 0, 1920, 754, new Color(0.95f, 0.72f, 0.25f, 0.08f), false);
            hit.raycastTarget = true;
            var trigger = hit.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data =>
            {
                var pd = data as PointerEventData;
                Vector2 local;
                if (pd != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(fieldRoot, pd.position, pd.pressEventCamera, out local))
                {
                    // UiFactory 坐标原点左上 (0,0) -> (1920,-1080)
                    float lx = Mathf.Clamp(local.x + fieldRoot.rect.width * fieldRoot.pivot.x, 120f, 1800f);
                    float ly = Mathf.Clamp(fieldRoot.rect.height * (1f - fieldRoot.pivot.y) - local.y, 140f, 820f);
                    CastStratagemAt(DrillActive ? DrillWorld(lx, ly) : new Point2(lx, ly));
                }
                else
                {
                    CastStratagemAt(new Point2(960f, 465f));
                }
            });
            trigger.triggers.Add(entry);
            string cancelHint = ui.TouchHints ? "再点右下角绝计取消" : "按 ESC 或 Q 取消";
            Image aimHint = ui.Box(aimCatcherLayer, "PvP_瞄准提示", 644, 6, 632, 52,
                new Color(.04f, .09f, .13f, .94f), true);
            ui.Border(aimHint, InkWash.Gold, 1.4f);
            AppTheme.Title(ui, aimHint.transform, "点沙盘施放军师绝计　·　" + cancelHint,
                0, 0, 632, 52, 24, InkWash.Gold, TextAnchor.MiddleCenter);
            aimCatcherLayer.gameObject.SetActive(false);
        }

        private void RebuildStaticMapGeometry()
        {
            ClearFieldViews();
            ClearRectChildren(edgeLayer);
            ClearRectChildren(ambushLayer);
            ClearRectChildren(nodeLayer);
            edgeViews.Clear();
            ambushButtons.Clear();
            nodeViews.Clear();

            CampaignMapDef map = ActiveMap;
            if (map == null) return;
            Sprite mapSp = ui.LoadSprite(map.MapResource);
            if (fieldBgMap != null && mapSp != null)
            {
                fieldBgMap.sprite = mapSp;
                ApplySideWingsTexture(fieldWingsPair, mapSp.texture);
            }

            ResetDrillMap();

            // 1. 10 条公路/小道段（供实时粮道金线 / 断粮闪烁红虚线着染）
            for (int i = 0; i < map.Edges.Count; i++)
            {
                CampaignEdgeDef e = map.Edges[i];
                var refs = new EdgeSegmentRefs { EdgeId = e.Id, IsShortcut = e.IsShortcut };
                for (int w = 1; w < e.Waypoints.Count; w++)
                {
                    Vector2 a = new Vector2(e.Waypoints[w - 1].X, e.Waypoints[w - 1].Y);
                    Vector2 b = new Vector2(e.Waypoints[w].X, e.Waypoints[w].Y);
                    Vector2 d = b - a;
                    float len = d.magnitude;
                    float angle = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    int pieces = e.IsShortcut ? Mathf.Max(3, Mathf.RoundToInt(len / 34f)) : 1;
                    for (int p = 0; p < pieces; p++)
                    {
                        float t0 = (float)p / pieces;
                        float t1 = e.IsShortcut ? Mathf.Min(1f, t0 + 0.56f / pieces) : 1f;
                        Vector2 p0 = Vector2.Lerp(a, b, t0);
                        Vector2 p1 = Vector2.Lerp(a, b, t1);
                        float segLen = (p1 - p0).magnitude;
                        Image line = ui.Box(edgeLayer, "路_" + e.Id + "_" + w + "_" + p, p0.x, p0.y, segLen, e.IsShortcut ? 5f : 7f,
                            new Color(0.75f, 0.72f, 0.62f, 0.35f), false);
                        line.rectTransform.pivot = new Vector2(0f, 0.5f);
                        line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                        line.raycastTarget = false;
                        refs.Segments.Add(line);
                    }
                }
                edgeViews[e.Id] = refs;
            }

            // 2. 6 处林隘伏点按钮
            for (int i = 0; i < map.AmbushSpots.Count; i++)
            {
                CampaignAmbushSpotDef spot = map.AmbushSpots[i];
                string aid = spot.Id;
                UiButton ab = ui.Button(ambushLayer, "伏", spot.Position.X - 24f, spot.Position.Y - 24f, 48f, 48f,
                    () => OnAmbushSpotClicked(aid), new Color(0.08f, 0.34f, 0.34f, 0.80f), 19);
                ab.Rect.name = "PvP_伏点_" + aid;
                ab.Label.color = DrillActive ? InkWash.Gold : UiFactory.Hex("8CF0E0");
                ui.Border(ab.Background, DrillActive ? BattlePalette.Copper : UiFactory.Hex("5CC9C2"), 2f);
                ambushButtons[aid] = ab;
            }

            // 3. 7 座战略节点（大营 + 要隘）
            for (int i = 0; i < map.Nodes.Count; i++)
            {
                CampaignNodeDef node = map.Nodes[i];
                string nid = node.Id;
                float w = node.IsCamp ? 136f : 114f;
                float h = node.IsCamp ? 78f : 70f;
                UiButton nb = ui.Button(nodeLayer, "", node.Position.X - w * 0.5f, node.Position.Y - h * 0.5f, w, h,
                    () => OnNodeClicked(nid), new Color(0.05f, 0.11f, 0.15f, 0.90f), 16);
                nb.Rect.name = "PvP_节点_" + nid;
                ui.Border(nb.Background, node.IsCamp ? InkWash.Gold : BattlePalette.Copper, node.IsCamp ? 2.4f : 1.8f);

                Image flagBg = ui.Box(nb.Rect, "归属条", 0, 0, w, 6, Color.gray, false);
                AppTheme.Title(ui, nb.Rect, node.Name, 4, 8, w - 8, 26, node.IsCamp ? 18 : 16, InkWash.Silk, TextAnchor.MiddleCenter);
                Text lvBadge = AppTheme.Label(ui, nb.Rect, node.IsCamp ? "大营" : "Lv1", 6, 36, 44, 22, 13, InkWash.Gold, TextAnchor.MiddleLeft);
                Text statusLbl = AppTheme.Label(ui, nb.Rect, "", 50, 36, w - 56, 22, 13, UiFactory.Hex("C8E0D8"), TextAnchor.MiddleRight);

                Image track = ui.Box(nb.Rect, "进度槽", 8, h - 10, w - 16, 6, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
                Image fill = ui.Box(track.transform, "进度填", 0, 0, w - 16, 6, InkWash.Gold, false);

                nodeViews[nid] = new NodeViewRefs
                {
                    NodeId = nid,
                    Button = nb,
                    FlagBg = flagBg,
                    LevelBadge = lvBadge,
                    StatusLabel = statusLbl,
                    ProgressFill = node.IsCamp ? null : fill,
                    HpFill = node.IsCamp ? fill : null
                };
            }
        }

        private void ClearFieldViews()
        {
            ClearEntityDict(squadViews);
            ClearEntityDict(auxViews);
            ClearEntityDict(convoyViews);
            ClearEntityDict(fogViews);
            ClearRectChildren(zoneLayer);
            zoneVisuals.Clear();
            if (quickOrderBar != null) quickOrderBar.gameObject.SetActive(false);
        }

        private void RenderSnapshot(CampaignSnapshot snap)
        {
            if (snap == null) return;
            UpdateAimOverlay();

            // 1. 渲染 10 条公路与实时粮道金线 / 断粮闪烁绯红线
            bool pulse = Mathf.Sin(hudClock * 6.5f) > 0f;
            foreach (KeyValuePair<string, EdgeSegmentRefs> kv in edgeViews)
            {
                EdgeSegmentRefs er = kv.Value;
                bool supplied = snap.OwnSuppliedEdgeIds.Contains(er.EdgeId);
                bool cut = snap.OwnCutEdgeIds.Contains(er.EdgeId);
                Color c;
                if (cut) c = pulse ? new Color(0.98f, 0.25f, 0.18f, 0.92f) : new Color(0.65f, 0.14f, 0.10f, 0.48f);
                else if (supplied) c = new Color(0.98f, 0.80f, 0.30f, 0.85f);
                else if (er.IsShortcut) c = new Color(0.45f, 0.84f, 0.78f, 0.45f);
                else c = new Color(0.72f, 0.72f, 0.68f, 0.28f);

                for (int i = 0; i < er.Segments.Count; i++)
                {
                    er.Segments[i].color = c;
                    er.Segments[i].rectTransform.sizeDelta = new Vector2(
                        er.Segments[i].rectTransform.sizeDelta.x,
                        (supplied || cut) ? 8f : (er.IsShortcut ? 5f : 6f));
                }
            }

            // 2. 渲染 7 节点状态
            CampaignMapDef map = ActiveMap;
            if (map != null)
            {
                for (int i = 0; i < map.Nodes.Count; i++)
                {
                    CampaignNodeDef n = map.Nodes[i];
                    NodeViewRefs nr;
                    if (!nodeViews.TryGetValue(n.Id, out nr)) continue;

                    if (n.IsCamp)
                    {
                        float hp = n.InitialOwner == CampaignSide.West ? snap.WestCampHealth : snap.EastCampHealth;
                        float maxHp = Catalog.Balance != null ? Catalog.Balance.CampMaxHealth : 1000f;
                        nr.FlagBg.color = SideColor(n.InitialOwner, LocalSide);
                        nr.StatusLabel.text = Mathf.CeilToInt(hp) + "";
                        if (nr.HpFill != null)
                        {
                            nr.HpFill.color = n.InitialOwner == LocalSide ? UiFactory.Hex("5BE3A6") : UiFactory.Hex("F26A5A");
                            nr.HpFill.rectTransform.sizeDelta = new Vector2(120f * Mathf.Clamp01(hp / maxHp), 6f);
                        }
                        nr.Button.Background.color = selectedNodeId == n.Id
                            ? new Color(0.12f, 0.25f, 0.28f, 0.96f)
                            : new Color(0.05f, 0.11f, 0.15f, 0.90f);
                    }
                    else
                    {
                        CampaignOutpostStateDto st = FindOutpost(snap, n.Id);
                        CampaignSide owner = st != null ? st.Owner : CampaignSide.Neutral;
                        nr.FlagBg.color = SideColor(owner, LocalSide);
                        nr.LevelBadge.text = st != null ? ("Lv" + st.Level) : "Lv1";
                        if (st != null && st.UnderContest) { nr.StatusLabel.text = "争夺"; nr.StatusLabel.color = UiFactory.Hex("FFE28A"); }
                        else if (st != null && owner != CampaignSide.Neutral && !st.SupplyConnected) { nr.StatusLabel.text = "断粮!"; nr.StatusLabel.color = UiFactory.Hex("FF6A58"); }
                        else { nr.StatusLabel.text = owner == LocalSide ? "畅通" : (owner == CampaignSide.Neutral ? "中立" : "敌控"); nr.StatusLabel.color = UiFactory.Hex("C8E0D8"); }

                        if (nr.ProgressFill != null)
                        {
                            float mag = st != null ? Mathf.Clamp01(Mathf.Abs(st.CaptureProgress) / 100f) : 0f;
                            nr.ProgressFill.color = owner == CampaignSide.Neutral
                                ? UiFactory.Hex("E8C06A")
                                : SideColor(owner, LocalSide);
                            nr.ProgressFill.rectTransform.sizeDelta = new Vector2(98f * mag, 6f);
                        }
                        nr.Button.Background.color = selectedNodeId == n.Id
                            ? new Color(0.12f, 0.28f, 0.26f, 0.96f)
                            : new Color(0.05f, 0.11f, 0.15f, 0.90f);
                    }
                }
            }

            // 3. 伏点高亮提示（选中名将后亮青色提示可设伏）
            bool hasHeroSelected = !string.IsNullOrEmpty(selectedHeroId);
            foreach (KeyValuePair<string, UiButton> kv in ambushButtons)
            {
                if (DrillActive)
                {
                    kv.Value.Rect.gameObject.SetActive(hasHeroSelected);
                    kv.Value.Background.color = new Color(.14f, .23f, .14f, .96f);
                    continue;
                }
                kv.Value.Background.color = hasHeroSelected
                    ? new Color(0.12f, 0.56f, 0.52f, 0.94f)
                    : new Color(0.06f, 0.24f, 0.26f, 0.68f);
            }

            // 4. 绝计区域圆环（火烧连营 / 八阵迷雾 / 疾行鼓舞）
            var liveZones = new HashSet<int>();
            for (int i = 0; i < snap.ActiveZones.Count; i++)
            {
                CampaignZoneDto z = snap.ActiveZones[i];
                liveZones.Add(z.ZoneId);
                Image zi;
                if (!zoneVisuals.TryGetValue(z.ZoneId, out zi))
                {
                    zi = ui.Circle(zoneLayer, "绝计区_" + z.ZoneId, z.Center.X - z.Radius, z.Center.Y - z.Radius, z.Radius * 2f, z.Radius * 2f, Color.white);
                    zi.raycastTarget = false;
                    zoneVisuals[z.ZoneId] = zi;
                }
                if (z.StratagemId == "camp_fire_chain") zi.color = new Color(0.98f, 0.36f, 0.12f, 0.24f);
                else if (z.StratagemId == "camp_eight_mist") zi.color = new Color(0.26f, 0.78f, 0.86f, 0.26f);
                else zi.color = new Color(0.98f, 0.82f, 0.28f, 0.22f);
                UiFactory.Move(zi.rectTransform, z.Center.X - z.Radius, z.Center.Y - z.Radius);
            }
            RemoveDeadZones(liveZones);

            // 5. 渲染我方与可见敌方名将部曲 + 辅助单位（联合对像素间距 < 44px 的单位施加轻量确定性水平微偏移，消除武将与斥候/疑兵姓名重叠）
            var renderItems = new List<CampaignSquadDto>();
            var renderOwn = new List<bool>();
            var liveSquads = new HashSet<int>();
            for (int i = 0; i < snap.OwnSquads.Count; i++)
            {
                CampaignSquadDto sq = snap.OwnSquads[i];
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                liveSquads.Add(sq.RuntimeId);
                renderItems.Add(sq);
                renderOwn.Add(true);
            }
            for (int i = 0; i < snap.VisibleEnemySquads.Count; i++)
            {
                CampaignSquadDto sq = snap.VisibleEnemySquads[i];
                liveSquads.Add(sq.RuntimeId);
                renderItems.Add(sq);
                renderOwn.Add(false);
            }

            var liveAux = new HashSet<int>();
            var auxItems = snap.VisibleAuxUnits;
            for (int i = 0; i < auxItems.Count; i++)
                liveAux.Add(auxItems[i].RuntimeId);

            int totalUnitCount = renderItems.Count + auxItems.Count;
            var unitPts = new List<Point2>(totalUnitCount);
            var unitIds = new List<int>(totalUnitCount);
            for (int i = 0; i < renderItems.Count; i++)
            {
                unitPts.Add(renderItems[i].Position);
                unitIds.Add(renderItems[i].RuntimeId);
            }
            for (int i = 0; i < auxItems.Count; i++)
            {
                unitPts.Add(auxItems[i].Position);
                unitIds.Add(1000000 + auxItems[i].RuntimeId);
            }
            if (DrillActive)
                for (int i = 0; i < unitPts.Count; i++)
                    unitPts[i] = new Point2(unitPts[i].X * drillZoom, unitPts[i].Y * drillZoom);
            float[] offsetX = ComputeEntityOverlapOffsets(unitPts, unitIds);

            lastRenderedSquadX.Clear();
            for (int i = 0; i < renderItems.Count; i++)
            {
                float drawX = Mathf.Clamp(renderItems[i].Position.X + offsetX[i] / drillZoom, 40f, drillWidth - 40f);
                lastRenderedSquadX[renderItems[i].RuntimeId] = drawX;
                RenderSquadEntity(renderItems[i], renderOwn[i], drawX);
            }
            PruneEntityDict(squadViews, liveSquads);

            // 6. 渲染辅助单位（斥候 / 疑兵 / 冲车 / 脱敏敌方行军柱）
            for (int i = 0; i < auxItems.Count; i++)
            {
                CampaignAuxDto aux = auxItems[i];
                float drawX = Mathf.Clamp(aux.Position.X + offsetX[renderItems.Count + i] / drillZoom, 40f, drillWidth - 40f);
                RenderAuxEntity(aux, aux.Side == LocalSide, drawX);
            }
            PruneEntityDict(auxViews, liveAux);

            // 7. 渲染运粮车
            var liveConvoys = new HashSet<int>();
            for (int i = 0; i < snap.VisibleConvoys.Count; i++)
            {
                CampaignConvoyDto cv = snap.VisibleConvoys[i];
                liveConvoys.Add(cv.RuntimeId);
                RenderConvoyEntity(cv);
            }
            PruneEntityDict(convoyViews, liveConvoys);

            // 8. 渲染中距模糊尘烟（真主力与疑兵不可区分）
            var liveFog = new HashSet<int>();
            for (int i = 0; i < snap.FogContacts.Count; i++)
            {
                CampaignFogContactDto fc = snap.FogContacts[i];
                liveFog.Add(fc.ContactId);
                RenderFogContact(fc);
            }
            PruneEntityDict(fogViews, liveFog);

            if (DrillActive) RefreshDrill(snap);
            UpdateQuickOrderBarPosition(snap);
        }

        private static float[] ComputeEntityOverlapOffsets(List<Point2> points, List<int> ids)
        {
            int n = points.Count;
            float[] offsets = new float[n];
            if (n < 2) return offsets;

            bool[] visited = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<int> { i };
                visited[i] = true;
                for (int c = 0; c < cluster.Count; c++)
                {
                    int a = cluster[c];
                    for (int j = 0; j < n; j++)
                    {
                        if (visited[j]) continue;
                        float dx = points[a].X - points[j].X;
                        float dy = points[a].Y - points[j].Y;
                        if (dx * dx + dy * dy < 44f * 44f)
                        {
                            visited[j] = true;
                            cluster.Add(j);
                        }
                    }
                }
                if (cluster.Count < 2) continue;
                cluster.Sort((a, b) =>
                {
                    int cmpX = points[a].X.CompareTo(points[b].X);
                    if (cmpX != 0) return cmpX;
                    return ids[a].CompareTo(ids[b]);
                });
                float step = 58f;
                for (int k = 0; k < cluster.Count; k++)
                    offsets[cluster[k]] = (k - (cluster.Count - 1) * 0.5f) * step;
            }
            return offsets;
        }

        private void RenderSquadEntity(CampaignSquadDto sq, bool isOwn, float drawX)
        {
            EntityViewRefs rv;
            if (!squadViews.TryGetValue(sq.RuntimeId, out rv))
            {
                rv = CreateEntityView("部曲_" + sq.HeroId, 68f, 68f, () =>
                {
                    if (isOwn) SelectHero(sq.HeroId);
                });
                Sprite body = guijinArt != null ? guijinArt.FieldBody(guijinArt.GetHeroBody(sq.HeroId)) : null;
                rv.Portrait.sprite = body ?? (guijinArt != null ? guijinArt.GetHeroFace(sq.HeroId) : null);
                rv.Portrait.preserveAspect = true;
                if (DrillActive) BuildDrillEscort(rv, sq, isOwn);
                squadViews[sq.RuntimeId] = rv;
            }

            bool selected = isOwn && selectedHeroId == sq.HeroId;
            UiFactory.Move(rv.Rect, drawX - 34f, sq.Position.Y - 46f);
            rv.Frame.color = selected ? new Color(0.18f, 0.36f, 0.30f, 0.96f)
                : (isOwn ? new Color(0.06f, 0.16f, 0.22f, 0.90f) : new Color(0.28f, 0.08f, 0.08f, 0.90f));
            rv.Portrait.color = sq.State == SquadState.AmbushHidden ? new Color(1f, 1f, 1f, 0.52f) : Color.white;

            rv.HpFill.rectTransform.sizeDelta = new Vector2(58f * Mathf.Clamp01(sq.Health / Math.Max(1f, sq.MaxHealth)), 5f);
            rv.HpFill.color = isOwn ? UiFactory.Hex("6DE3AA") : UiFactory.Hex("FF6A58");
            rv.MoraleFill.rectTransform.sizeDelta = new Vector2(58f * Mathf.Clamp01(sq.Morale / 100f), 4f);
            rv.MoraleFill.color = sq.Morale < 30f ? UiFactory.Hex("FF5544") : UiFactory.Hex("F2C85B");

            if (DrillActive) UpdateDrillEscort(rv, sq, selected, isOwn);
            rv.NameBadge.text = sq.Name;
            string flags = "";
            if (sq.ScoutAlertNearby) flags += "!斥 ";
            if (sq.State == SquadState.AmbushHidden) flags += "伏";
            else if (sq.InDuel) flags += "斗";
            else if (sq.Flanked) flags += "夹";
            else if (sq.OutOfSupply) flags += "断";
            rv.FlagBadge.text = flags;
            rv.FlagBadge.color = sq.ScoutAlertNearby ? UiFactory.Hex("FF6B52") : UiFactory.Hex("FFE28A");
        }

        private void RenderAuxEntity(CampaignAuxDto aux, bool isOwn, float drawX)
        {
            EntityViewRefs rv;
            if (!auxViews.TryGetValue(aux.RuntimeId, out rv))
            {
                rv = CreateEntityView("支援_" + aux.RuntimeId, 44f, 44f, null);
                Sprite sp = guijinArt != null
                    ? guijinArt.GetArtifact(aux.Kind == "scout" ? "war_drum" : (aux.Kind == "siege" ? "tiger_tally" : "formation_flags"))
                    : null;
                rv.Portrait.sprite = sp;
                rv.Portrait.preserveAspect = true;
                auxViews[aux.RuntimeId] = rv;
            }
            UiFactory.Move(rv.Rect, drawX - 22f, aux.Position.Y - 26f);
            rv.Frame.color = isOwn ? new Color(0.08f, 0.24f, 0.26f, 0.88f) : new Color(0.28f, 0.12f, 0.10f, 0.88f);
            rv.HpFill.rectTransform.sizeDelta = new Vector2(36f * Mathf.Clamp01(aux.Health / Math.Max(1f, aux.MaxHealth)), 4f);
            rv.MoraleFill.gameObject.SetActive(false);
            rv.NameBadge.text = aux.IsDecoy ? "疑兵" : (aux.Kind == "scout" ? "斥候" : (aux.Kind == "siege" ? "冲车" : "部曲"));
            rv.FlagBadge.text = "";
        }

        private void RenderConvoyEntity(CampaignConvoyDto cv)
        {
            EntityViewRefs rv;
            if (!convoyViews.TryGetValue(cv.RuntimeId, out rv))
            {
                rv = CreateEntityView("粮车_" + cv.RuntimeId, 48f, 42f, null);
                rv.MoraleFill.gameObject.SetActive(false);
                convoyViews[cv.RuntimeId] = rv;
            }
            UiFactory.Move(rv.Rect, cv.Position.X - 24f, cv.Position.Y - 24f);
            rv.Frame.color = cv.Side == LocalSide ? new Color(0.32f, 0.25f, 0.08f, 0.94f) : new Color(0.36f, 0.12f, 0.08f, 0.94f);
            rv.HpFill.rectTransform.sizeDelta = new Vector2(40f * Mathf.Clamp01(cv.Health / Math.Max(1f, cv.MaxHealth)), 4f);
            rv.NameBadge.text = "粮车";
            rv.FlagBadge.text = "";
        }

        private void RenderFogContact(CampaignFogContactDto fc)
        {
            EntityViewRefs rv;
            if (!fogViews.TryGetValue(fc.ContactId, out rv))
            {
                rv = CreateEntityView("尘烟_" + fc.ContactId, 48f, 48f, null);
                rv.HpFill.transform.parent.gameObject.SetActive(false);
                rv.MoraleFill.gameObject.SetActive(false);
                fogViews[fc.ContactId] = rv;
            }
            UiFactory.Move(rv.Rect, fc.Position.X - 24f, fc.Position.Y - 24f);
            rv.Frame.color = new Color(0.45f, 0.36f, 0.28f, 0.62f);
            rv.NameBadge.text = "尘烟·?";
            rv.FlagBadge.text = fc.RoughDirection;
        }

        private EntityViewRefs CreateEntityView(string name, float w, float h, Action onClick)
        {
            RectTransform rt = ui.Rect(unitLayer, name, 0, 0, w, h);
            Image frame = ui.Box(rt, "框", 0, 0, w, h, new Color(0.06f, 0.16f, 0.22f, 0.90f), true);
            ui.Border(frame, InkWash.Gold, 1.5f);
            Image pic = ui.Box(rt, "图", 4, 4, w - 8, h - 16, Color.white, false);
            pic.raycastTarget = false;

            Image barBg = ui.Box(rt, "条底", 4, h - 12, w - 8, 5, new Color(0.02f, 0.04f, 0.06f, 0.95f), false);
            Image hpFill = ui.Box(barBg.transform, "兵力", 0, 0, w - 8, 5, UiFactory.Hex("6DE3AA"), false);
            Image morFill = ui.Box(rt, "士气", 4, h - 6, w - 8, 4, UiFactory.Hex("F2C85B"), false);

            Text nameLbl = AppTheme.Label(ui, rt, "", -12, h + 1, w + 24, 18, 13, InkWash.Silk, TextAnchor.MiddleCenter);
            nameLbl.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.92f);
            Text flagLbl = AppTheme.Title(ui, rt, "", -14, -18, w + 28, 18, 14, UiFactory.Hex("FFE28A"), TextAnchor.MiddleCenter);
            flagLbl.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.92f);

            UiButton btn = null;
            if (onClick != null)
            {
                btn = ui.Button(rt, "", 0, 0, w, h, onClick, Color.clear, 10);
                btn.Rect.name = "PvP_点_" + name;
            }
            return new EntityViewRefs
            {
                Root = rt.gameObject,
                Rect = rt,
                Portrait = pic,
                Frame = frame,
                HpFill = hpFill,
                MoraleFill = morFill,
                NameBadge = nameLbl,
                FlagBadge = flagLbl,
                ClickBtn = btn
            };
        }

        private void UpdateQuickOrderBarPosition(CampaignSnapshot snap)
        {
            if (quickOrderBar == null) return;
            if (stratagemAimMode || string.IsNullOrEmpty(selectedHeroId))
            {
                quickOrderBar.gameObject.SetActive(false);
                return;
            }
            CampaignSquadDto sq = FindOwnSquad(snap, selectedHeroId);
            if (sq == null || sq.State == SquadState.InCamp || sq.State == SquadState.Recovering)
            {
                quickOrderBar.gameObject.SetActive(false);
                return;
            }
            float drawX;
            if (!lastRenderedSquadX.TryGetValue(sq.RuntimeId, out drawX)) drawX = sq.Position.X;
            float qx = Mathf.Clamp(drawX - 172f, 20f, 1556f);
            float aboveY = sq.Position.Y - 122f;
            float qy = Mathf.Clamp(aboveY, 114f, 804f);
            // 若上方浮控条会压住伏点（如中路上方 amb_xn）或越出顶栏，则翻转到武将名牌下方
            if (aboveY < 116f || QuickBarOverlapsAmbush(qx, qy, 344f, 48f))
                qy = Mathf.Clamp(sq.Position.Y + 48f, 114f, 804f);
            if (DrillActive && pendingDrill != null) { quickOrderBar.gameObject.SetActive(false); return; }
            if (DrillActive) UiFactory.Move(quickOrderBar, 22, 190);
            else UiFactory.Move(quickOrderBar, qx, qy);
            bool waiting = DrillWaiting(sq);
            quickBurstBtn.Label.text = waiting ? "待机" : "暴起";
            quickBurstBtn.Button.interactable = sq.State == SquadState.AmbushHidden && !waiting;
            quickBurstBtn.Background.color = quickBurstBtn.Button.interactable ? BattlePalette.Danger : new Color(0.14f, 0.16f, 0.19f, 0.72f);
            bool escape = DrillActive && sq.Flanked && BowangTalent.CanBreakOut(sq.HeroId);
            quickRetreatBtn.Label.text = escape ? "突围" : "鸣金";
            quickRetreatBtn.Button.interactable = (!sq.Flanked || escape) && sq.State != SquadState.Retreating;
            quickRetreatBtn.Background.color = quickRetreatBtn.Button.interactable ? InkWash.Ink : new Color(0.14f, 0.16f, 0.19f, 0.72f);
            quickOrderBar.SetAsLastSibling();
            quickOrderBar.gameObject.SetActive(true);
        }

        private void UpdateAimOverlay()
        {
            if (aimCatcherLayer == null || aimCatcherLayer.gameObject.activeSelf == stratagemAimMode) return;
            aimCatcherLayer.gameObject.SetActive(stratagemAimMode);
            UpdateToastPosition();
            if (stratagemAimMode)
            {
                quickOrderBar.gameObject.SetActive(false);
                aimCatcherLayer.SetAsLastSibling();
            }
        }

        private void SelectHero(string heroId)
        {
            audioDirector.OnUiClick();
            pendingDrill = null;
            nextDrillRefresh = 0;
            selectedHeroId = heroId ?? "";
            if (LatestLocalSnapshot != null) RenderSnapshot(LatestLocalSnapshot);
            UpdateHud(LatestLocalSnapshot);
        }

        private void OnNodeClicked(string nodeId)
        {
            selectedNodeId = nodeId;
            if (DrillActive && !string.IsNullOrEmpty(selectedHeroId)) { PlanDrill(nodeId, ""); return; }
            if (!string.IsNullOrEmpty(selectedHeroId))
            {
                CampaignSquadDto sq = FindOwnSquad(LatestLocalSnapshot, selectedHeroId);
                if (sq != null && sq.State == SquadState.InCamp)
                {
                    SendLocalCommand(new CampaignCommand
                    {
                        Side = LocalSide,
                        Kind = CampaignCommandKind.DeploySquad,
                        HeroId = selectedHeroId,
                        TargetNodeId = nodeId,
                        OrderKind = CampaignOrderKind.Advance
                    });
                }
                else if (sq != null && sq.State != SquadState.Recovering)
                {
                    SendLocalCommand(new CampaignCommand
                    {
                        Side = LocalSide,
                        Kind = CampaignCommandKind.IssueSquadOrder,
                        HeroId = selectedHeroId,
                        TargetNodeId = nodeId,
                        OrderKind = CampaignOrderKind.Advance
                    });
                }
            }
            else
            {
                audioDirector.OnUiClick();
            }
            if (LatestLocalSnapshot != null) UpdateHud(LatestLocalSnapshot);
        }

        private void OnAmbushSpotClicked(string ambushId)
        {
            if (DrillActive) { PlanDrill("", ambushId); return; }
            if (string.IsNullOrEmpty(selectedHeroId))
            {
                ShowToast("请先点选一名主力名将，再点青雾伏点设伏", true);
                return;
            }
            CampaignSquadDto sq = FindOwnSquad(LatestLocalSnapshot, selectedHeroId);
            if (sq == null) return;
            if (sq.State == SquadState.InCamp)
            {
                SendLocalCommand(new CampaignCommand
                {
                    Side = LocalSide,
                    Kind = CampaignCommandKind.DeploySquad,
                    HeroId = selectedHeroId,
                    TargetAmbushId = ambushId,
                    OrderKind = CampaignOrderKind.SetAmbush
                });
            }
            else if (sq.State != SquadState.Recovering)
            {
                SendLocalCommand(new CampaignCommand
                {
                    Side = LocalSide,
                    Kind = CampaignCommandKind.IssueSquadOrder,
                    HeroId = selectedHeroId,
                    TargetAmbushId = ambushId,
                    OrderKind = CampaignOrderKind.SetAmbush
                });
            }
        }

        private void IssueOrderToSelected(CampaignOrderKind order, string targetNodeId, string ambushId)
        {
            pendingDrill = null;
            if (string.IsNullOrEmpty(selectedHeroId)) return;
            SendLocalCommand(new CampaignCommand
            {
                Side = LocalSide,
                Kind = CampaignCommandKind.IssueSquadOrder,
                HeroId = selectedHeroId,
                TargetNodeId = targetNodeId,
                TargetAmbushId = ambushId,
                OrderKind = order
            });
        }

        private void TriggerManualAmbush(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return;
            SendLocalCommand(new CampaignCommand
            {
                Side = LocalSide,
                Kind = CampaignCommandKind.ManualAmbushStrike,
                HeroId = heroId
            });
        }

        private void CastStratagemAt(Point2 pos)
        {
            stratagemAimMode = false;
            UpdateAimOverlay();
            SendLocalCommand(new CampaignCommand
            {
                Side = LocalSide,
                Kind = CampaignCommandKind.CastStratagem,
                StratagemId = LatestLocalSnapshot != null ? LatestLocalSnapshot.OwnStratagemId : selectedStratagemId,
                TargetPoint = pos
            });
        }

        private bool QuickBarOverlapsAmbush(float qx, float qy, float qw, float qh)
        {
            CampaignMapDef map = ActiveMap;
            if (map == null || map.AmbushSpots == null) return false;
            for (int i = 0; i < map.AmbushSpots.Count; i++)
            {
                Point2 p = map.AmbushSpots[i].Position;
                bool overlapX = qx < p.X + 28f && qx + qw > p.X - 28f;
                bool overlapY = qy < p.Y + 28f && qy + qh > p.Y - 28f;
                if (overlapX && overlapY) return true;
            }
            return false;
        }

        private string ResolveGarrisonNodeId(string heroId)
        {
            CampaignMapDef map = ActiveMap;
            CampaignSquadDto sq = FindOwnSquad(LatestLocalSnapshot, heroId);
            if (map == null || map.Nodes == null)
                return LocalSide == CampaignSide.West ? "camp_west" : "camp_east";

            // 优先选择当前所在己方要隘；其次取距该将最近的己方要隘；无己方要隘时回退己方大营。
            string bestNode = "";
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < map.Nodes.Count; i++)
            {
                CampaignNodeDef n = map.Nodes[i];
                if (n == null || n.IsCamp) continue;
                CampaignOutpostStateDto st = FindOutpost(LatestLocalSnapshot, n.Id);
                if (st == null || st.Owner != LocalSide) continue;
                float dx = sq != null ? (sq.Position.X - n.Position.X) : 0f;
                float dy = sq != null ? (sq.Position.Y - n.Position.Y) : 0f;
                float d2 = dx * dx + dy * dy;
                if (sq != null && d2 <= 85f * 85f) return n.Id;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestNode = n.Id;
                }
            }
            if (!string.IsNullOrEmpty(bestNode)) return bestNode;
            return LocalSide == CampaignSide.West ? "camp_west" : "camp_east";
        }

        private static CampaignOutpostStateDto FindOutpost(CampaignSnapshot snap, string nodeId)
        {
            if (snap == null) return null;
            for (int i = 0; i < snap.Outposts.Count; i++)
                if (snap.Outposts[i].NodeId == nodeId) return snap.Outposts[i];
            return null;
        }

        private static CampaignSquadDto FindOwnSquad(CampaignSnapshot snap, string heroId)
        {
            if (snap == null || string.IsNullOrEmpty(heroId)) return null;
            for (int i = 0; i < snap.OwnSquads.Count; i++)
                if (snap.OwnSquads[i].HeroId == heroId) return snap.OwnSquads[i];
            return null;
        }

        private static Color SideColor(CampaignSide owner, CampaignSide localSide)
        {
            if (owner == CampaignSide.Neutral) return UiFactory.Hex("9FA9A6");
            return owner == localSide ? UiFactory.Hex("5BE3A6") : UiFactory.Hex("F26A5A");
        }

        private void RemoveDeadZones(HashSet<int> live)
        {
            var dead = new List<int>();
            foreach (int k in zoneVisuals.Keys)
                if (!live.Contains(k)) dead.Add(k);
            for (int i = 0; i < dead.Count; i++)
            {
                SafeDestroy(zoneVisuals[dead[i]].gameObject);
                zoneVisuals.Remove(dead[i]);
            }
        }

        private static void PruneEntityDict(Dictionary<int, EntityViewRefs> dict, HashSet<int> live)
        {
            var dead = new List<int>();
            foreach (int k in dict.Keys)
                if (!live.Contains(k)) dead.Add(k);
            for (int i = 0; i < dead.Count; i++)
            {
                SafeDestroy(dict[dead[i]].Root);
                dict.Remove(dead[i]);
            }
        }

        private static void ClearEntityDict(Dictionary<int, EntityViewRefs> dict)
        {
            foreach (EntityViewRefs rv in dict.Values)
                if (rv != null) SafeDestroy(rv.Root);
            dict.Clear();
        }

        private static void ClearRectChildren(RectTransform rt)
        {
            if (rt == null) return;
            for (int i = rt.childCount - 1; i >= 0; i--)
                SafeDestroy(rt.GetChild(i).gameObject);
        }
    }
}
