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
        }

        private int PickGridHero(Point2 point)
        {
            int found = -1; float best = 1;
            foreach (HeroUnit hero in Session.Heroes) {
                float x = (point.X - hero.Position.X) / 65;
                float y = ((point.Y - hero.Position.Y) * groundScale + 45) / 100;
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
            int id = inside ? DeploymentRules.FindNearest(level, point) : -1;
            if (hoveredSlot == id && !gridPointer && !wasInside) return;
            hoveredSlot = id;
            RefreshPlacement();
        }

        public void ClickGrid(Point2 point)
        {
            if (TryHandleStratagemClick(point)) return;
            if (ended || detailOverlay != null || Session.State == BattleState.Paused) return;
            if (selectedHero == null && selectedSlot >= 0 && PickGridHero(point) < 0 && DeploymentRules.FindNearest(level, point) < 0) {
                selectedSlot = -1; previewSlot = -1; gridPointer = false; RefreshHud(); return;
            }
            int hero = PickGridHero(point);
            int id = hero >= 0 ? hero : DeploymentRules.FindNearest(level, point);
            if (id < 0) { GameAudio.Reject(); SetNotice("道路、水面和边界不能落将，请选择亮点空地。", true); return; }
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
                // 拖放按目标网格提交；不能把无效落点解释为选中另一位守将。
                int id = DeploymentRules.FindNearest(level, point);
                if (id < 0) { GameAudio.Reject(); SetNotice("落点无效，已保留原位置与军饷。", true); }
                else {
                    SlotDefinition destination = level.Slots.Find(s => s.Id == id);
                    if (!DeploymentRules.IsAvailable(level, destination.Position, Session.Heroes, selectedSlot)) {
                        GameAudio.Reject(); SetNotice("此处太近，请给守将留出间距。", true);
                    } else ClickSlot(id);
                }
            }
            HoverGrid(point, false);
        }

        private void RefreshGridPlacement()
        {
            HeroUnit selected = Session.Heroes.Find(h => h.SlotId == selectedSlot);
            HeroDefinition hero = selected == null ? database.FindHero(selectedHero) : selected.Definition;
            bool editing = selectedHero != null || (selected != null && Session.State == BattleState.Preparation);
            int targetId = gridPointer ? hoveredSlot : selected == null ? previewSlot : selectedSlot;
            SlotDefinition target = level.Slots.Find(s => s.Id == targetId);
            Point2 position = target != null ? target.Position : gridPointer ? gridPointerPosition : selected != null ? selected.Position : new Point2();
            bool legal = target != null && DeploymentRules.IsAvailable(level, target.Position, Session.Heroes, selected == null ? -1 : selected.SlotId);
            bool visible = hero != null && (selected != null || target != null) &&
                (Session.State != BattleState.Running || selectedHero != null || Session.Time <= rangeUntil);
            bool activeEdit = editing && Session.State != BattleState.Paused && !ended && detailOverlay == null;
            gridGraphic.Display(activeEdit, gridPointer && editing, position, legal, selected == null ? -1 : selected.SlotId);
            range.gameObject.SetActive(visible);
            nextRange.gameObject.SetActive(false);
            placementGuide.gameObject.SetActive(visible);
            skillPreview.gameObject.SetActive(visible);
            selection.gameObject.SetActive(selected != null && visible);
            RefreshFactionPlacement(selected, hero, position, visible, editing && target != null && (selected == null || target.Id != selected.SlotId));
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
        private bool Inside(Point2 p) { return p.X >= 38 && p.X <= 1882 && p.Y >= -50 && p.Y <= 900; }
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
        { return point.X >= 38 && point.X <= 1882 && point.Y >= -50 && point.Y <= 900; }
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
        private bool editing, pointer, legal;
        private int ignoreSlot;
        private Point2 position;
        public void Configure(LevelDefinition map, BattleSession battle) { level = map; session = battle; raycastTarget = false; }
        public void Display(bool show, bool cursor, Point2 point, bool valid, int ignored)
        { editing = show; pointer = cursor; position = point; legal = valid; ignoreSlot = ignored; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!editing || level == null) return;
            foreach (SlotDefinition slot in level.Slots) {
                bool available = true;
                foreach (HeroUnit hero in session.Heroes)
                    if (hero.SlotId != ignoreSlot && DeploymentRules.Distance(slot.Position, hero.Position, level.Deployment.ProjectionY) < level.Deployment.UnitSeparation) { available = false; break; }
                if (available) Diamond(mesh, slot.Position, 3, new Color(.91f, .94f, .79f, .48f));
            }
            if (!pointer) return;
            Color color = legal ? UiFactory.Gold : BattlePalette.Danger;
            for (int i = 0; i < 32; i++) {
                float a = i * Mathf.PI * 2 / 32, b = (i + 1) * Mathf.PI * 2 / 32;
                Quad(mesh, new Vector2(position.X + Mathf.Cos(a)*58, -position.Y + Mathf.Sin(a)*32),
                    new Vector2(position.X + Mathf.Cos(b)*58, -position.Y + Mathf.Sin(b)*32),
                    new Vector2(position.X + Mathf.Cos(b)*54, -position.Y + Mathf.Sin(b)*28),
                    new Vector2(position.X + Mathf.Cos(a)*54, -position.Y + Mathf.Sin(a)*28), color);
            }
        }
        private static void Diamond(VertexHelper mesh, Point2 p, float size, Color color)
        { Quad(mesh, new Vector2(p.X-size,-p.Y), new Vector2(p.X,-p.Y-size/.67f), new Vector2(p.X+size,-p.Y), new Vector2(p.X,-p.Y+size/.67f), color); }
        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a,color,Vector2.zero); mesh.AddVert(b,color,Vector2.zero); mesh.AddVert(c,color,Vector2.zero); mesh.AddVert(d,color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
