using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView
    {
        private RectTransform gridGround;
        private JadePedestalGraphic pedestalGraphic;
        private DeploymentGridGraphic gridGraphic;
        private RectTransform ghostRoot;
        private Image ghostBody;
        private string ghostHeroId;
        private bool gridDragging, gridPointer;
        private Point2 gridPointerPosition;

        // 移动端触屏拖拽向上偏移（1080p逻辑像素），避免拇指遮挡落点；桌面鼠标严格为0。
        public const float TouchDragOffsetY = 92f;
        public static bool ForceTouchOffsetForTest;

        public static bool IsTouchPointer(PointerEventData data)
        {
            if (ForceTouchOffsetForTest) return true;
            return data != null && (data.pointerId >= 0 || Input.touchCount > 0);
        }

        private void CreateGridInput(RectTransform ground, RectTransform layer)
        {
            gridGround = ground;
            Image surface = ui.Box(layer, "自由布阵输入", 0, 0, 1920, 1080, Color.clear, false);
            surface.raycastTarget = true;
            surface.gameObject.AddComponent<GridPlacementInput>().Configure(ground, this);
            pedestalGraphic = ui.Rect(layer, "玉石阵台图集层", 0, 0, 1920, 1080).gameObject.AddComponent<JadePedestalGraphic>();
            var panorama = ground.GetComponent<CampaignPanorama>();
            pedestalGraphic.Configure(level, Session, panorama != null ? ui.Guijin.Pedestal : ui.LoadSprite(UiSkin.SlotJadeAtlasPath));
            gridGraphic = ui.Rect(layer, "部署网格与落点", 0, 0, 1920, 1080).gameObject.AddComponent<DeploymentGridGraphic>();
            gridGraphic.Configure(level, Session, pedestalGraphic.HasAtlas);
            gridGraphic.raycastTarget = false;

            ghostRoot = ui.Rect(layer, "落点武将虚影", 0, 0, 0, 0);
            ghostRoot.localScale = new Vector3(1, 1 / groundScale, 1);
            if (panorama != null) panorama.Register(ghostRoot);
            ghostBody = ui.Box(ghostRoot, "虚影人物", 0, 0, BattleLayout.HeroSize, BattleLayout.HeroSize, Color.clear, false);
            ghostBody.preserveAspect = true;
            ghostBody.rectTransform.pivot = new Vector2(360f / 768f, 1f - 660f / 768f);
            ghostBody.rectTransform.anchoredPosition = Vector2.zero;
            ghostRoot.gameObject.SetActive(false);
        }

        private bool CuratedSlots { get { return !DeploymentRules.Active(level); } }

        private int FindSmartSlot(Point2 point, int ignoreSlot)
        {
            if (CuratedSlots)
            {
                bool canSwap = Session.State == BattleState.Preparation && ignoreSlot >= 0;
                int nearestAny = DeploymentRules.FindNearestSlot(level, point, 108f);
                if (canSwap && nearestAny >= 0) return nearestAny;
                float bestCurated = 112f;
                int bestId = -1;
                foreach (SlotDefinition slot in level.Slots)
                {
                    if (Session.Heroes.Exists(h => h.SlotId == slot.Id && h.SlotId != ignoreSlot)) continue;
                    float d = DeploymentRules.Distance(point, slot.Position, BattleLayout.ReliefGroundScale);
                    if (d <= bestCurated) { bestCurated = d; bestId = slot.Id; }
                }
                return bestId;
            }
            int exactId = DeploymentRules.FindNearest(level, point);
            if (exactId < 0) return -1;
            SlotDefinition exact = level.Slots.Find(s => s.Id == exactId);
            if (exact != null && DeploymentRules.IsAvailable(level, exact.Position, Session.Heroes, ignoreSlot))
                return exactId;

            float maxSearch = level.Deployment.Step * 1.35f;
            float best = float.MaxValue;
            int smartId = -1;
            foreach (SlotDefinition slot in level.Slots)
            {
                if (!DeploymentRules.IsAvailable(level, slot.Position, Session.Heroes, ignoreSlot)) continue;
                float distance = DeploymentRules.Distance(point, slot.Position, level.Deployment.ProjectionY);
                if (distance <= maxSearch && (distance < best || (Mathf.Abs(distance - best) < .001f && slot.Id < smartId)))
                {
                    best = distance;
                    smartId = slot.Id;
                }
            }
            return smartId >= 0 ? smartId : exactId;
        }

        private int PickGridHero(Point2 point)
        {
            int found = -1; float best = 1;
            foreach (HeroUnit hero in Session.Heroes) {
                float x = (point.X - hero.Position.X) / 68;
                float y = ((point.Y - hero.Position.Y) * groundScale + 48) / 108;
                float distance = x * x + y * y;
                if (distance < best) { best = distance; found = hero.SlotId; }
            }
            return found;
        }

        public void HoverGrid(Point2 point, bool inside)
        {
            bool wasInside = gridPointer;
            gridPointer = inside;
            gridPointerPosition = point;
            if (reliefMode && Session.StratagemAiming) RefreshStratagemUi();
            bool editingMove = selectedSlot >= 0 && Session.State == BattleState.Preparation && selectedHero == null;
            int id = !inside ? -1 : (selectedHero != null || editingMove || CuratedSlots) ? FindSmartSlot(point, editingMove ? selectedSlot : -1) : DeploymentRules.FindNearest(level, point);
            if (hoveredSlot == id && !gridPointer && !wasInside) return;
            hoveredSlot = id;
            RefreshPlacement();
        }

        public void ClickGrid(Point2 point)
        {
            if (TryHandleStratagemClick(point)) return;
            if (ended || detailOverlay != null || Session.State == BattleState.Paused) return;
            int hero = PickGridHero(point);
            int nearestCurated = CuratedSlots ? DeploymentRules.FindNearestSlot(level, point, 108f) : -1;
            if (!string.IsNullOrEmpty(selectedHero))
            {
                int targetId = FindSmartSlot(point, -1);
                if (targetId >= 0) { ClickSlot(targetId); return; }
                if (hero >= 0) { ClickSlot(hero); return; }
                GameAudio.Reject(); SetNotice(CuratedSlots ? "请选择道路旁的新中式玉石阵台部署武将。" : "道路、水面和边界不能落将，请选择亮绿菱格空地。", true);
                return;
            }
            if (Session.State == BattleState.Preparation && selectedSlot >= 0 && hero >= 0 && hero != selectedSlot)
            {
                SwapOrMoveToSlot(selectedSlot, hero);
                return;
            }
            if (reliefMode && hero >= 0 && hero == selectedSlot)
            {
                GameAudio.Button();
                ClearHeroSelection();
                return;
            }
            if (selectedSlot >= 0 && hero < 0 && (Session.State == BattleState.Running || (CuratedSlots ? nearestCurated < 0 : DeploymentRules.FindNearest(level, point) < 0)))
            {
                ClearHeroSelection(); gridPointer = false; return;
            }
            int id = hero >= 0 ? hero : (selectedSlot >= 0 && Session.State == BattleState.Preparation ? FindSmartSlot(point, selectedSlot) : (CuratedSlots ? nearestCurated : DeploymentRules.FindNearest(level, point)));
            if (id < 0) { GameAudio.Reject(); SetNotice(CuratedSlots ? "请点击玉石阵台部署或选中守将。" : "道路、水面和边界不能落将，请选择亮绿菱格空地。", true); return; }
            ClickSlot(id);
        }

        public bool BeginGridDrag(Point2 point)
        {
            if (ended || Session.State != BattleState.Preparation || detailOverlay != null) return false;
            int hero = PickGridHero(point);
            if (hero >= 0) { selectedSlot = hero; selectedHero = null; }
            gridDragging = selectedHero != null || hero >= 0;
            HoverGrid(point, true);
            return gridDragging;
        }

        public bool BeginHeroDrag(string heroId)
        {
            if (ended || detailOverlay != null) return false;
            HeroUnit hero = Session.Heroes.Find(h => h.Definition.Id == heroId);
            if (Session.State != BattleState.Preparation && (Session.State != BattleState.Running || hero != null)) return false;
            selectedSlot = hero == null ? -1 : hero.SlotId;
            selectedHero = hero == null ? heroId : null;
            gridDragging = true;
            RefreshHud();
            return true;
        }

        public void CancelGridDrag()
        {
            gridDragging = false;
            gridPointer = false;
            hoveredSlot = -1;
            if (ghostRoot != null) ghostRoot.gameObject.SetActive(false);
        }

        public void EndGridDrag(Point2 point, bool inside)
        {
            if (ended || detailOverlay != null || tacticOverviewOverlay != null || tacticModal != null
                || (game != null && game.IsPauseModalOpen)
                || (Session.State != BattleState.Preparation && Session.State != BattleState.Running))
            {
                CancelGridDrag();
                return;
            }
            bool commit = gridDragging; gridDragging = false;
            if (commit && inside) {
                // 拖放优先智能吸附到指尖附近的合法空位；备战移动拖至已有守将阵台时自动互换位置。
                int ignore = selectedHero != null ? -1 : selectedSlot;
                int id = FindSmartSlot(point, ignore);
                if (id < 0) { GameAudio.Reject(); SetNotice("落点无效，已保留原位置与军饷。", true); }
                else {
                    SlotDefinition destination = level.Slots.Find(s => s.Id == id);
                    bool occupied = Session.Heroes.Exists(h => h.SlotId == id && h.SlotId != ignore);
                    if (occupied && Session.State == BattleState.Preparation && selectedHero == null && selectedSlot >= 0)
                    {
                        SwapOrMoveToSlot(selectedSlot, id);
                    }
                    else if (occupied || !DeploymentRules.IsAvailable(level, destination.Position, Session.Heroes, ignore))
                    {
                        GameAudio.Reject(); SetNotice("此处已有守将或太近，请换一处阵台。", true);
                    } else ClickSlot(id);
                }
            }
            HoverGrid(point, false);
        }

        private void SwapOrMoveToSlot(int fromSlot, int toSlot)
        {
            if (fromSlot == toSlot) return;
            bool occupied = Session.Heroes.Exists(h => h.SlotId == toSlot);
            string err = occupied ? Session.TrySwapHeroes(fromSlot, toSlot) : Session.TryMoveHero(fromSlot, toSlot);
            if (err != null) { GameAudio.Reject(); SetNotice(err, true); return; }
            GameAudio.Button();
            selectedSlot = toSlot;
            hoveredSlot = -1;
            SyncUnits();
            HandleEvents();
            BuildCards();
            RefreshHud();
        }

        private void RefreshGridPlacement()
        {
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            HeroDefinition hero = selected == null ? database.FindHero(selectedHero) : selected.Definition;
            bool editing = selectedHero != null || (selected != null && Session.State == BattleState.Preparation);
            int targetId = gridPointer ? hoveredSlot : selected == null ? previewSlot : selectedSlot;
            SlotDefinition target = level.Slots.Find(s => s.Id == targetId);
            Point2 position = target != null ? target.Position : gridPointer ? gridPointerPosition : selected != null ? selected.Position : new Point2();
            bool occupiedByOther = target != null && Session.Heroes.Exists(h => h.SlotId == target.Id && (selected == null || h.SlotId != selected.SlotId));
            bool isSwapTarget = selected != null && Session.State == BattleState.Preparation && occupiedByOther;
            bool legal = target != null && (isSwapTarget || (!occupiedByOther && DeploymentRules.IsAvailable(level, target.Position, Session.Heroes, selected == null ? -1 : selected.SlotId)));
            bool visible = hero != null && (selected != null || target != null) &&
                (Session.State != BattleState.Running || selectedHero != null || Session.Time <= rangeUntil);
            bool activeEdit = editing && Session.State != BattleState.Paused && Session.State != BattleState.TacticDraft && !ended && detailOverlay == null && tacticOverviewOverlay == null;
            bool showPedestals = activeEdit || (CuratedSlots && Session.State == BattleState.Preparation);
            if (pedestalGraphic != null)
                pedestalGraphic.Display(showPedestals, selected == null ? -1 : selected.SlotId, target != null ? target.Id : -1, activeEdit);
            gridGraphic.Display(showPedestals, gridPointer && editing, position, legal, selected == null ? -1 : selected.SlotId, target != null ? target.Id : -1, isSwapTarget);
            if (ghostRoot != null && ghostBody != null)
            {
                bool showGhost = activeEdit && hero != null && (gridPointer || previewSlot >= 0) &&
                    (selected == null || target == null || target.Id != selected.SlotId);
                ghostRoot.gameObject.SetActive(showGhost);
                if (showGhost)
                {
                    if (ghostHeroId != hero.Id)
                    {
                        ghostHeroId = hero.Id;
                        ghostBody.sprite = ui.Guijin.FieldBody(ui.LoadSprite(hero.SpriteId));
                        BattleLayout.FitFigure(ghostBody, ui.IsGuijinSprite(ghostBody.sprite), BattleLayout.HeroSize, false, false);
                    }
                    ghostBody.color = ghostBody.sprite == null ? Color.clear :
                        legal ? new Color(.94f, 1f, .92f, .72f) : new Color(1f, .48f, .44f, .52f);
                    UiFactory.Move(ghostRoot, position.X, position.Y);
                    ghostRoot.SetAsLastSibling();
                }
            }
            range.gameObject.SetActive(visible);
            nextRange.gameObject.SetActive(false);
            placementGuide.gameObject.SetActive(visible);
            skillPreview.gameObject.SetActive(visible);
            selection.gameObject.SetActive(selected != null && visible);
            RefreshFactionPlacement(selected, hero, position, visible, editing && target != null && (selected == null || target.Id != selected.SlotId));
            if (visible && CuratedSlots && target != null && !string.IsNullOrEmpty(target.TerrainTag) && (selected == null || target.Id != selected.SlotId))
            {
                string terrainLabel = target.TerrainTag == "vantage" ? "湾心黄金位 · 多段覆盖/易凑合击"
                    : target.TerrainTag == "lone" ? "孤峰瞭望台 · 天然群雄孤阵位"
                    : "关隘侧翼位 · 截杀或守门";
                string core = string.IsNullOrEmpty(baseDetailInfo) ? detailInfo.text : baseDetailInfo;
                detailInfo.text = terrainLabel + "\n" + core.Split('\n')[0];
            }
            else if (!string.IsNullOrEmpty(baseDetailInfo))
            {
                detailInfo.text = baseDetailInfo;
            }
            if (!visible) { placementGuide.Clear(); skillPreview.Clear(); return; }
            int tier = selected == null ? 1 : selected.Level;
            float radius = selected != null ? Session.GetHeroEffectiveRange(selected) : Session.GetHeroEffectiveRange(hero, tier);
            ShowRange(position, radius);
            placementGuide.Show(level, position, radius);
            skillPreview.Show(hero, tier, position, FindSkillReference(position), level);
            if (selected != null && tier < BattleSession.MaxHeroLevel) {
                float nextRadius = Session.GetHeroEffectiveRange(hero, tier + 1);
                nextRange.gameObject.SetActive(Mathf.Abs(nextRadius - radius) > .1f);
                UiFactory.Move(nextRange.rectTransform, position.X - nextRadius, position.Y - nextRadius);
                nextRange.rectTransform.sizeDelta = new Vector2(nextRadius * 2, nextRadius * 2);
            }
            if (selected != null) UiFactory.Move(selection.rectTransform, selected.Position.X - 56, selected.Position.Y - 31);
        }
    }

    public sealed class CardDeploymentDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform ground;
        private BattleView view;
        private ScrollRect parentScroll;
        private string heroId;
        private bool dragging;
        private bool forwardingToScroll;

        public void Configure(RectTransform root, BattleView owner, string id, ScrollRect scroll = null)
        { ground = root; view = owner; heroId = id; parentScroll = scroll; }

        private Point2 Point(PointerEventData data)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ground, data.position, data.pressEventCamera ?? data.enterEventCamera, out local);
            float y = -local.y;
            if (BattleView.IsTouchPointer(data)) y -= BattleView.TouchDragOffsetY;
            return new Point2(local.x, y);
        }

        private bool Inside(Point2 p) { return p.X >= 20 && p.X <= 1900 && p.Y >= -20 && p.Y <= 1060; }

        public void OnBeginDrag(PointerEventData data)
        {
            data.eligibleForClick = false;
            forwardingToScroll = false;
            dragging = false;
            if (parentScroll != null)
            {
                Vector2 delta = data.position - data.pressPosition;
                // 横向滑动或向下滑动优先交给将册 ScrollRect；明确向上拖出卡槽才进入布阵拖拽。
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) || delta.y <= 0f)
                {
                    forwardingToScroll = true;
                    parentScroll.OnBeginDrag(data);
                    return;
                }
            }
            dragging = view.BeginHeroDrag(heroId);
            if (dragging)
            {
                Point2 p = Point(data);
                view.HoverGrid(p, Inside(p));
            }
        }

        public void OnDrag(PointerEventData data)
        {
            if (forwardingToScroll && parentScroll != null) { parentScroll.OnDrag(data); return; }
            if (dragging) { Point2 p = Point(data); view.HoverGrid(p, Inside(p)); }
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (forwardingToScroll && parentScroll != null)
            {
                forwardingToScroll = false;
                parentScroll.OnEndDrag(data);
                return;
            }
            if (dragging) { dragging = false; Point2 p = Point(data); view.EndGridDrag(p, Inside(p)); }
        }
    }

    // 单输入层处理整片战场，避免为上百网格生成按钮、文字与EventTrigger。
    public sealed class GridPlacementInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform ground;
        private BattleView view;
        private bool dragging;
        public void Configure(RectTransform root, BattleView owner) { ground = root; view = owner; }
        private Point2 Point(PointerEventData data, Vector2 screen, bool applyTouchOffset = false)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ground, screen, data.pressEventCamera ?? data.enterEventCamera, out local);
            float y = -local.y;
            if (applyTouchOffset && BattleView.IsTouchPointer(data)) y -= BattleView.TouchDragOffsetY;
            return new Point2(local.x, y);
        }
        private bool Inside(Point2 point)
        { return point.X >= 20 && point.X <= 1900 && point.Y >= -20 && point.Y <= 1060; }
        public void OnPointerClick(PointerEventData data) { if (!data.dragging) view.ClickGrid(Point(data, data.position)); }
        public void OnPointerMove(PointerEventData data) { Point2 p = Point(data, data.position); view.HoverGrid(p, Inside(p)); }
        public void OnPointerExit(PointerEventData data) { view.HoverGrid(Point(data, data.position), false); }
        public void OnBeginDrag(PointerEventData data) { data.eligibleForClick = false; dragging = view.BeginGridDrag(Point(data, data.pressPosition)); }
        public void OnDrag(PointerEventData data) { if (dragging) { Point2 p = Point(data, data.position, true); view.HoverGrid(p, Inside(p)); } }
        public void OnEndDrag(PointerEventData data) { if (dragging) { dragging = false; Point2 p = Point(data, data.position, true); view.EndGridDrag(p, Inside(p)); } }
    }

    // 单 DrawCall 玉石阵台图集渲染器：按 TerrainTag 采样 3x1 玉石图集，保持高对比度与零冗余 GameObject。
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JadePedestalGraphic : MaskableGraphic
    {
        private LevelDefinition level;
        private BattleSession session;
        private Sprite atlas;
        private bool editing;
        private bool activeHighlight;
        private int ignoreSlot = -1;
        private int hoveredSlotId = -1;

        public bool HasAtlas { get { return atlas != null && atlas.texture != null; } }
        public override Texture mainTexture { get { return HasAtlas ? atlas.texture : base.mainTexture; } }

        public void Configure(LevelDefinition map, BattleSession battle, Sprite jadeAtlas)
        {
            level = map;
            session = battle;
            atlas = jadeAtlas;
            raycastTarget = false;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        public void Display(bool show, int ignored, int hoveredId, bool highlightAvailable)
        {
            editing = show;
            ignoreSlot = ignored;
            hoveredSlotId = hoveredId;
            activeHighlight = highlightAvailable;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (level == null || !HasAtlas || DeploymentRules.Active(level)) return;
            bool prep = session != null && session.State == BattleState.Preparation;
            var panorama = GetComponentInParent<CampaignPanorama>();
            float baseAlpha = activeHighlight ? 1f : prep ? 0.94f : 0.62f;
            foreach (SlotDefinition slot in level.Slots)
            {
                bool occupied = session != null && session.Heroes.Exists(h => h.SlotId == slot.Id && h.SlotId != ignoreSlot);
                bool hovered = hoveredSlotId == slot.Id && (editing || activeHighlight);
                // 已驻守阵台保留柔和玉台承托感，空阵台在备战或选将时保持高亮清晰。
                float alpha = occupied ? (hovered && prep ? 0.95f : 0.56f) : (hovered ? 1f : baseAlpha);
                int col = slot.TerrainTag == "vantage" ? 0 : slot.TerrainTag == "lone" ? 1 : 2;
                float u0 = col / 3f + 0.004f;
                float u1 = (col + 1) / 3f - 0.004f;
                float halfW = hovered ? 48f : (activeHighlight && !occupied ? 45f : 42f);
                float halfH = hovered ? 40f : (activeHighlight && !occupied ? 37f : 35f);
                // 阵台中心略下沉，使角色脚底稳落玉台顶面中心。
                float cx = slot.Position.X;
                float cy = -slot.Position.Y - 6f;
                Color tint = hovered ? new Color(1.08f, 1.06f, 0.96f, alpha) : new Color(1f, 1f, 1f, alpha);
                float v0 = .01f, v1 = .99f;
                if (panorama != null)
                {
                    if (occupied && !hovered) continue;
                    Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(atlas);
                    u0 = uv.x; u1 = uv.z; v0 = uv.y; v1 = uv.w;
                    halfW *= panorama.InverseWidth;
                    halfH *= .72f;
                    cy = -slot.Position.Y;
                    tint = hovered ? new Color(1f, .9f, .53f, 1f) :
                        activeHighlight ? new Color(.58f, 1f, .89f, 1f) : new Color(1, 1, 1, prep ? .95f : .78f);
                }
                int idx = mesh.currentVertCount;
                mesh.AddVert(new Vector2(cx - halfW, cy - halfH), tint, new Vector2(u0, v0));
                mesh.AddVert(new Vector2(cx - halfW, cy + halfH), tint, new Vector2(u0, v1));
                mesh.AddVert(new Vector2(cx + halfW, cy + halfH), tint, new Vector2(u1, v1));
                mesh.AddVert(new Vector2(cx + halfW, cy - halfH), tint, new Vector2(u1, v0));
                mesh.AddTriangle(idx, idx + 1, idx + 2);
                mesh.AddTriangle(idx, idx + 2, idx + 3);
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeploymentGridGraphic : MaskableGraphic
    {
        private LevelDefinition level;
        private BattleSession session;
        private bool hasPedestalAtlas;
        private bool editing, pointer, legal, swapTarget;
        private int ignoreSlot, hoveredSlotId;
        private Point2 position;
        public void Configure(LevelDefinition map, BattleSession battle, bool usingAtlas = false)
        { level = map; session = battle; hasPedestalAtlas = usingAtlas; raycastTarget = false; }
        public void Display(bool show, bool cursor, Point2 point, bool valid, int ignored, int targetSlotId = -1, bool isSwap = false)
        { editing = show; pointer = cursor; position = point; legal = valid; ignoreSlot = ignored; hoveredSlotId = targetSlotId; swapTarget = isSwap; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (level == null) return;
            if (!DeploymentRules.Active(level))
            {
                bool prep = session != null && session.State == BattleState.Preparation;
                float visibility = editing ? 1f : prep ? 0.85f : 0.32f;
                foreach (SlotDefinition slot in level.Slots)
                {
                    bool occupied = session != null && session.Heroes.Exists(h => h.SlotId == slot.Id && h.SlotId != ignoreSlot);
                    bool hovered = hoveredSlotId == slot.Id && (editing || pointer);
                    if (occupied && !(prep && hovered)) continue;

                    Color fill;
                    Color rim;
                    if (slot.TerrainTag == "vantage")
                    {
                        fill = new Color(.94f, .80f, .38f, (hovered ? .36f : .20f) * visibility);
                        rim = new Color(.88f, .66f, .18f, (hovered ? .95f : .68f) * visibility);
                    }
                    else if (slot.TerrainTag == "lone")
                    {
                        fill = new Color(.26f, .76f, .64f, (hovered ? .34f : .18f) * visibility);
                        rim = new Color(.16f, .58f, .48f, (hovered ? .95f : .64f) * visibility);
                    }
                    else
                    {
                        fill = new Color(.84f, .82f, .70f, (hovered ? .30f : .15f) * visibility);
                        rim = new Color(.50f, .48f, .38f, (hovered ? .85f : .52f) * visibility);
                    }
                    if (hasPedestalAtlas)
                    {
                        // 有高精度玉石阵台贴图时，仅在选将/拖拽态叠加轻亮轮廓环，不遮挡雕纹质感。
                        if (editing || hovered)
                            EllipseRing(mesh, slot.Position, 44f, 24f, 39f, 21f, new Color(rim.r, rim.g, rim.b, hovered ? .95f : .58f));
                    }
                    else
                    {
                        Ellipse(mesh, slot.Position, 38f, 20f, fill);
                        EllipseRing(mesh, slot.Position, 40f, 21f, 35f, 18f, rim);
                        if (slot.TerrainTag == "vantage")
                            DiamondRing(mesh, slot.Position, 11f, 8.5f, new Color(.96f, .78f, .28f, .55f * visibility));
                        else if (slot.TerrainTag == "lone")
                            Diamond(mesh, slot.Position, 7.5f, new Color(.20f, .72f, .58f, .55f * visibility));
                    }
                }
                if (!pointer) return;
                Color curRing = swapTarget ? new Color(.28f, .84f, .76f, .95f) : legal ? UiFactory.Gold : BattlePalette.Danger;
                Color curGlow = swapTarget ? new Color(.28f, .84f, .76f, .22f) : legal ? new Color(.92f, .76f, .28f, .22f) : new Color(.84f, .24f, .18f, .20f);
                Ellipse(mesh, position, 48f, 25f, curGlow);
                EllipseRing(mesh, position, 54f, 29f, 47f, 25f, curRing);
                return;
            }
            if (!editing) return;
            Color cellFill = new Color(.34f, .80f, .52f, .28f);
            Color cellRim = new Color(.84f, .96f, .76f, .62f);
            foreach (SlotDefinition slot in level.Slots) {
                bool available = true;
                foreach (HeroUnit hero in session.Heroes)
                    if (hero.SlotId != ignoreSlot && DeploymentRules.Distance(slot.Position, hero.Position, level.Deployment.ProjectionY) < level.Deployment.UnitSeparation) { available = false; break; }
                if (available)
                {
                    Diamond(mesh, slot.Position, 8.5f, cellFill);
                    DiamondRing(mesh, slot.Position, 9.0f, 6.8f, cellRim);
                }
            }
            if (!pointer) return;
            Color ringColor = legal ? UiFactory.Gold : BattlePalette.Danger;
            Color innerGlow = legal ? new Color(.38f, .86f, .56f, .24f) : new Color(.84f, .24f, .18f, .22f);
            for (int i = 0; i < 32; i++) {
                float a = i * Mathf.PI * 2 / 32, b = (i + 1) * Mathf.PI * 2 / 32;
                Vector2 center = new Vector2(position.X, -position.Y);
                Quad(mesh, center,
                    new Vector2(position.X + Mathf.Cos(a)*54, -position.Y + Mathf.Sin(a)*28),
                    new Vector2(position.X + Mathf.Cos(b)*54, -position.Y + Mathf.Sin(b)*28), center, innerGlow);
                Quad(mesh, new Vector2(position.X + Mathf.Cos(a)*64, -position.Y + Mathf.Sin(a)*35),
                    new Vector2(position.X + Mathf.Cos(b)*64, -position.Y + Mathf.Sin(b)*35),
                    new Vector2(position.X + Mathf.Cos(b)*57, -position.Y + Mathf.Sin(b)*30),
                    new Vector2(position.X + Mathf.Cos(a)*57, -position.Y + Mathf.Sin(a)*30), ringColor);
            }
            if (!legal)
            {
                float r = 18f, yScale = .58f, t = 3.2f;
                Vector2 c = new Vector2(position.X, -position.Y);
                Quad(mesh, c + new Vector2(-r - t, -r * yScale + t), c + new Vector2(-r + t, -r * yScale - t),
                    c + new Vector2(r + t, r * yScale - t), c + new Vector2(r - t, r * yScale + t), BattlePalette.Danger);
                Quad(mesh, c + new Vector2(-r + t, r * yScale + t), c + new Vector2(-r - t, r * yScale - t),
                    c + new Vector2(r - t, -r * yScale - t), c + new Vector2(r + t, -r * yScale + t), BattlePalette.Danger);
            }
        }
        private static void Ellipse(VertexHelper mesh, Point2 p, float rx, float ry, Color color)
        {
            Vector2 center = new Vector2(p.X, -p.Y);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2 / 24, b = (i + 1) * Mathf.PI * 2 / 24;
                Quad(mesh, center,
                    new Vector2(p.X + Mathf.Cos(a) * rx, -p.Y + Mathf.Sin(a) * ry),
                    new Vector2(p.X + Mathf.Cos(b) * rx, -p.Y + Mathf.Sin(b) * ry),
                    center, color);
            }
        }
        private static void EllipseRing(VertexHelper mesh, Point2 p, float rxOuter, float ryOuter, float rxInner, float ryInner, Color color)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2 / 24, b = (i + 1) * Mathf.PI * 2 / 24;
                Quad(mesh,
                    new Vector2(p.X + Mathf.Cos(a) * rxOuter, -p.Y + Mathf.Sin(a) * ryOuter),
                    new Vector2(p.X + Mathf.Cos(b) * rxOuter, -p.Y + Mathf.Sin(b) * ryOuter),
                    new Vector2(p.X + Mathf.Cos(b) * rxInner, -p.Y + Mathf.Sin(b) * ryInner),
                    new Vector2(p.X + Mathf.Cos(a) * rxInner, -p.Y + Mathf.Sin(a) * ryInner), color);
            }
        }
        private static void Diamond(VertexHelper mesh, Point2 p, float size, Color color)
        { Quad(mesh, new Vector2(p.X-size,-p.Y), new Vector2(p.X,-p.Y-size/.67f), new Vector2(p.X+size,-p.Y), new Vector2(p.X,-p.Y+size/.67f), color); }
        private static void DiamondRing(VertexHelper mesh, Point2 p, float outer, float inner, Color color)
        {
            float yo = outer / .67f, yi = inner / .67f;
            Vector2 l0 = new Vector2(p.X - outer, -p.Y), t0 = new Vector2(p.X, -p.Y - yo), r0 = new Vector2(p.X + outer, -p.Y), b0 = new Vector2(p.X, -p.Y + yo);
            Vector2 l1 = new Vector2(p.X - inner, -p.Y), t1 = new Vector2(p.X, -p.Y - yi), r1 = new Vector2(p.X + inner, -p.Y), b1 = new Vector2(p.X, -p.Y + yi);
            Quad(mesh, l0, t0, t1, l1, color);
            Quad(mesh, t0, r0, r1, t1, color);
            Quad(mesh, r0, b0, b1, r1, color);
            Quad(mesh, b0, l0, l1, b1, color);
        }
        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a,color,Vector2.zero); mesh.AddVert(b,color,Vector2.zero); mesh.AddVert(c,color,Vector2.zero); mesh.AddVert(d,color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
