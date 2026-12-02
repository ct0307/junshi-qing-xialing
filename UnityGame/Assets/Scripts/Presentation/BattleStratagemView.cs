using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView
    {
        public static bool SuppressStratagemHintPersistence;

        private RectTransform stratagemBarRoot;
        private UiButton stratagemButton;
        private Image stratagemFill;
        private Text stratagemTitle;
        private Text stratagemStatus;
        private GameObject stratagemHintBubble;
        private StratagemAimGraphic stratagemAimGraphic;
        private Text stratagemAimText;
        private bool stratagemHintShownThisRun;

        private void BuildStratagemUi(RectTransform ground)
        {
            if (!reliefMode) return;
            stratagemAimGraphic = ui.Rect(ground, "军令瞄准圈", 0, 0, 1920, 1080).gameObject.AddComponent<StratagemAimGraphic>();
            stratagemAimGraphic.gameObject.SetActive(false);
            stratagemAimText = ui.Label(ground, "", 0, 0, 320, 44, 24, BattlePalette.Silk, TextAnchor.MiddleCenter);
            stratagemAimText.gameObject.name = "军令瞄准倒计时";
            stratagemAimText.raycastTarget = false;
            stratagemAimText.gameObject.SetActive(false);

            stratagemBarRoot = ui.Rect(root, "军师下令入口", 1628, 1008, 268, 66);
            stratagemButton = ui.Button(stratagemBarRoot, "", 0, 0, 268, 66, OnClickStratagemButton, BattlePalette.Mist, 22, false);
            stratagemButton.Rect.name = "军师下令";
            BattleTypography.Flat(stratagemButton.Background);
            UiSkin.ButtonRim(ui, stratagemButton, true);

            ui.Box(stratagemButton.Rect, "军令充能槽", 66, 52, 188, 6, BattlePalette.Line, false);
            stratagemFill = ui.Box(stratagemButton.Rect, "军令充能", 66, 52, 188, 6, BattlePalette.Danger, false);

            Image sealIcon = ui.Box(stratagemButton.Rect, "令字印章图标", 10, 9, 48, 48, Color.white, false);
            Sprite sealSprite = ui.LoadSprite("Game/UiSkin/stratagem_seal");
            if (sealSprite != null) sealIcon.sprite = sealSprite;
            else sealIcon.color = BattlePalette.Danger;

            stratagemTitle = ui.Label(stratagemButton.Rect, "滚石", 66, 6, 118, 28, 22, BattlePalette.Ink, TextAnchor.MiddleLeft);
            BattleTypography.Display(stratagemTitle, 22);
            stratagemStatus = ui.Label(stratagemButton.Rect, "0/100", 180, 6, 76, 28, 19, BattlePalette.Muted, TextAnchor.MiddleRight);

            stratagemHintBubble = ui.Box(stratagemBarRoot, "军令首满提示", -24, -64, 292, 52, BattlePalette.Danger, false).gameObject;
            UiSkin.DoubleFrame(ui, stratagemHintBubble.GetComponent<RectTransform>(), BattlePalette.Copper, BattlePalette.CopperInner, false, 3);
            Text hintLabel = ui.Label(stratagemHintBubble.transform, "军令已满，点击下令", 8, 4, 276, 44, 21, BattlePalette.Silk, TextAnchor.MiddleCenter);
            BattleTypography.Display(hintLabel, 21);
            stratagemHintBubble.SetActive(false);

            RefreshStratagemUi();
        }

        private void OnClickStratagemButton()
        {
            if (!reliefMode || ended || detailOverlay != null) return;
            if (Session.StratagemAiming)
            {
                Session.CancelStratagemAim();
                GameAudio.Button();
                RefreshStratagemUi();
                return;
            }
            string error = Session.TryArmStratagem();
            if (error != null)
            {
                GameAudio.Reject();
                SetNotice(error, true);
                RefreshStratagemUi();
                return;
            }
            MarkStratagemHintShown();
            GameAudio.Button();
            SetRosterExpanded(false);
            SetNotice("点击战场选择「" + Session.GetStratagemDisplayName() + "」落点，3秒内未选将自动落于敌群最密处。");
            RefreshStratagemUi();
        }

        private bool TryHandleStratagemClick(Point2 point)
        {
            if (!reliefMode || !Session.StratagemAiming || ended || detailOverlay != null || Session.State == BattleState.Paused)
                return false;
            string error = Session.TryCastStratagem(point);
            if (error != null)
            {
                GameAudio.Reject();
                SetNotice(error, true);
                return true;
            }
            SyncUnits();
            HandleEvents();
            RefreshStratagemUi();
            return true;
        }

        private void MarkStratagemHintShown()
        {
            stratagemHintShownThisRun = true;
            if (stratagemHintBubble != null) stratagemHintBubble.SetActive(false);
            if (!SuppressStratagemHintPersistence)
            {
                PlayerPrefs.SetInt("yanyi.relief.stratagem_hint_shown", 1);
                PlayerPrefs.Save();
            }
        }

        partial void RefreshStratagemUi()
        {
            if (!reliefMode || stratagemBarRoot == null) return;

            bool prep = Session.State == BattleState.Preparation;
            // 展开将册且处于交战中时上移悬浮，避免将册遮挡或导致交战无法下令
            float targetY = (!rosterExpanded || prep) ? 1008f : 772f;
            UiFactory.Move(stratagemBarRoot, 1628f, targetY);
            stratagemBarRoot.gameObject.SetActive(!prep || !rosterExpanded);

            float maxCharge = Mathf.Max(1, Session.StratagemMaxCharge);
            float ratio = Mathf.Clamp01(Session.StratagemCharge / maxCharge);
            UiFactory.FillWidth(stratagemFill.rectTransform, 188f * ratio);

            bool ready = Session.StratagemReady;
            bool aiming = Session.StratagemAiming;
            bool canPress = Session.State == BattleState.Running && ready && !ended;
            stratagemButton.Button.interactable = canPress;

            string name = Session.GetStratagemDisplayName();
            stratagemTitle.text = aiming ? "点选落点" : ready ? "下令 · " + name : name;
            stratagemStatus.text = aiming
                ? Session.StratagemAimRemaining.ToString("0.0") + "s"
                : ready ? "就绪" : Session.StratagemCharge + "/" + Session.StratagemMaxCharge;

            stratagemButton.Background.color = aiming
                ? BattlePalette.Copper
                : ready && Session.State == BattleState.Running ? BattlePalette.Danger : BattlePalette.Mist;
            stratagemTitle.color = ready && Session.State == BattleState.Running ? BattlePalette.Silk : BattlePalette.Ink;
            stratagemStatus.color = ready && Session.State == BattleState.Running ? BattlePalette.Silk : BattlePalette.Muted;

            float pulse = ready && Session.State == BattleState.Running && !aiming
                ? 1f + 0.055f * Mathf.Sin(uiClock * 7f)
                : 1f;
            stratagemButton.Rect.localScale = new Vector3(pulse, pulse, 1f);

            bool shouldShowHint = level.Id == "huangjin" && ready && Session.State == BattleState.Running &&
                                  !aiming && !stratagemHintShownThisRun &&
                                  (SuppressStratagemHintPersistence || PlayerPrefs.GetInt("yanyi.relief.stratagem_hint_shown", 0) == 0);
            if (stratagemHintBubble != null) stratagemHintBubble.SetActive(shouldShowHint);

            if (stratagemAimGraphic != null)
            {
                stratagemAimGraphic.gameObject.SetActive(aiming);
                stratagemAimText.gameObject.SetActive(aiming);
                if (aiming)
                {
                    Point2 aimPoint = gridPointer ? gridPointerPosition : Session.FindDensestEnemyPosition();
                    float radius = Session.GetStratagemRadius();
                    stratagemAimGraphic.Configure(aimPoint, radius, Session.StratagemAimRemaining / Mathf.Max(0.1f, Session.GetStratagemAutoDelay()));
                    UiFactory.Move(stratagemAimText.rectTransform, Mathf.Clamp(aimPoint.X - 160f, 40f, 1560f), Mathf.Clamp(aimPoint.Y - 110f, 40f, 920f));
                    stratagemAimText.text = name + " · " + Session.StratagemAimRemaining.ToString("0.0") + "秒";
                }
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StratagemAimGraphic : MaskableGraphic
    {
        private Point2 center;
        private float radius = 180f;
        private float progress = 1f;

        public void Configure(Point2 point, float aimRadius, float remainingRatio)
        {
            raycastTarget = false;
            center = point;
            radius = Mathf.Max(60f, aimRadius);
            progress = Mathf.Clamp01(remainingRatio);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 c = new Vector2(center.X, -center.Y);
            Color outer = new Color(0.86f, 0.24f, 0.18f, 0.85f);
            Color fill = new Color(0.86f, 0.24f, 0.18f, 0.16f);
            int segments = 40;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float b = (i + 1) * Mathf.PI * 2f / segments;
                Vector2 va = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Vector2 vb = c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
                Triangle(mesh, c, va, vb, fill);
                if (i <= Mathf.CeilToInt(segments * progress))
                    RingSegment(mesh, c, radius - 5f, radius, a, b, outer);
            }
        }

        private static void Triangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int idx = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddTriangle(idx, idx + 1, idx + 2);
        }

        private static void RingSegment(VertexHelper mesh, Vector2 c, float r0, float r1, float a, float b, Color color)
        {
            Vector2 dirA = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 dirB = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
            int idx = mesh.currentVertCount;
            mesh.AddVert(c + dirA * r0, color, Vector2.zero);
            mesh.AddVert(c + dirA * r1, color, Vector2.zero);
            mesh.AddVert(c + dirB * r1, color, Vector2.zero);
            mesh.AddVert(c + dirB * r0, color, Vector2.zero);
            mesh.AddTriangle(idx, idx + 1, idx + 2);
            mesh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
