using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView
    {
        private RectTransform gridGround;
        private DeploymentGridGraphic gridGraphic;
        private RectTransform ghostRoot;
        private Image ghostBody;
        private string ghostHeroId;
        private bool gridDragging, gridPointer;
        private Point2 gridPointerPosition;

        private void CreateGridInput(RectTransform ground, RectTransform layer)
        {
            gridGround = ground;
            Image surface = ui.Box(layer, "自由布阵输入", 0, 0, 1920, 1080, Color.clear, false);
            surface.raycastTarget = true;
            surface.gameObject.AddComponent<GridPlacementInput>().Configure(ground, this);
            gridGraphic = ui.Rect(layer, "部署网格与落点", 0, 0, 1920, 1080).gameObject.AddComponent<DeploymentGridGraphic>();
            gridGraphic.Configure(level, Session);
            gridGraphic.raycastTarget = false;

            ghostRoot = ui.Rect(layer, "落点武将虚影", 0, 0, 0, 0);
            ghostRoot.localScale = new Vector3(1, 1 / groundScale, 1);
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
            if (reliefMode && Session.State == BattleState.Running && hero >= 0 && hero == selectedSlot)
            {
                if (TryDirectUpgradeOnField(hero)) return;
            }
            if (selectedSlot >= 0 && hero < 0 && (CuratedSlots ? nearestCurated < 0 : DeploymentRules.FindNearest(level, point) < 0))
            {
                selectedSlot = -1; previewSlot = -1; gridPointer = false; BuildCards(); RefreshHud(); return;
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

        public void EndGridDrag(Point2 point, bool inside)
        {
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
            bool activeEdit = editing && Session.State != BattleState.Paused && !ended && detailOverlay == null;
            gridGraphic.Display(activeEdit || (CuratedSlots && Session.State == BattleState.Preparation), gridPointer && editing, position, legal, selected == null ? -1 : selected.SlotId, target != null ? target.Id : -1, isSwapTarget);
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
                        ghostBody.sprite = ui.LoadSprite(hero.SpriteId);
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
                if (!detailInfo.text.Contains(terrainLabel))
                    detailInfo.text = terrainLabel + "\n" + detailInfo.text.Split('\n')[0];
            }
            if (!visible) { placementGuide.Clear(); skillPreview.Clear(); return; }
            int tier = selected == null ? 1 : selected.Level;
            float radius = BattleSession.GetMaximumRange(hero, tier);
            ShowRange(position, radius);
            placementGuide.Show(level, position, radius);
            skillPreview.Show(hero, tier, position, FindSkillReference(position), level);
            if (selected != null && tier < BattleSession.MaxHeroLevel) {
                float nextRadius = BattleSession.GetMaximumRange(hero, tier + 1);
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
        private string heroId;
        private bool dragging;
        public void Configure(RectTransform root, BattleView owner, string id) { ground = root; view = owner; heroId = id; }
        private Point2 Point(PointerEventData data)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ground, data.position, data.pressEventCamera ?? data.enterEventCamera, out local);
            return new Point2(local.x, -local.y);
        }
        private bool Inside(Point2 p) { return p.X >= 20 && p.X <= 1900 && p.Y >= -20 && p.Y <= 1060; }
        public void OnBeginDrag(PointerEventData data) { data.eligibleForClick = false; dragging = view.BeginHeroDrag(heroId); }
        public void OnDrag(PointerEventData data) { if (dragging) { Point2 p = Point(data); view.HoverGrid(p, Inside(p)); } }
        public void OnEndDrag(PointerEventData data) { if (dragging) { dragging = false; Point2 p = Point(data); view.EndGridDrag(p, Inside(p)); } }
    }

    // 单输入层处理整片战场，避免为上百网格生成按钮、文字与EventTrigger。
    public sealed class GridPlacementInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform ground;
        private BattleView view;
        private bool dragging;
        public void Configure(RectTransform root, BattleView owner) { ground = root; view = owner; }
        private Point2 Point(PointerEventData data, Vector2 screen)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ground, screen, data.pressEventCamera ?? data.enterEventCamera, out local);
            return new Point2(local.x, -local.y);
        }
        private bool Inside(Point2 point)
        { return point.X >= 20 && point.X <= 1900 && point.Y >= -20 && point.Y <= 1060; }
        public void OnPointerClick(PointerEventData data) { if (!data.dragging) view.ClickGrid(Point(data, data.position)); }
        public void OnPointerMove(PointerEventData data) { Point2 p = Point(data, data.position); view.HoverGrid(p, Inside(p)); }
        public void OnPointerExit(PointerEventData data) { view.HoverGrid(Point(data, data.position), false); }
        public void OnBeginDrag(PointerEventData data) { data.eligibleForClick = false; dragging = view.BeginGridDrag(Point(data, data.pressPosition)); }
        public void OnDrag(PointerEventData data) { if (dragging) { Point2 p = Point(data, data.position); view.HoverGrid(p, Inside(p)); } }
        public void OnEndDrag(PointerEventData data) { if (dragging) { dragging = false; Point2 p = Point(data, data.position); view.EndGridDrag(p, Inside(p)); } }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeploymentGridGraphic : MaskableGraphic
    {
        private LevelDefinition level;
        private BattleSession session;
        private bool editing, pointer, legal, swapTarget;
        private int ignoreSlot, hoveredSlotId;
        private Point2 position;
        public void Configure(LevelDefinition map, BattleSession battle) { level = map; session = battle; raycastTarget = false; }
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
                    Ellipse(mesh, slot.Position, 38f, 20f, fill);
                    EllipseRing(mesh, slot.Position, 40f, 21f, 35f, 18f, rim);
                    if (slot.TerrainTag == "vantage")
                        DiamondRing(mesh, slot.Position, 11f, 8.5f, new Color(.96f, .78f, .28f, .55f * visibility));
                    else if (slot.TerrainTag == "lone")
                        Diamond(mesh, slot.Position, 7.5f, new Color(.20f, .72f, .58f, .55f * visibility));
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
