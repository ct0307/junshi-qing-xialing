using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView
    {
        public static bool SuppressStratagemHintPersistence;
        public static bool SuppressOnboardingPersistence;

        private RectTransform stratagemBarRoot;
        private UiButton stratagemButton;
        private Image stratagemFill;
        private Text stratagemTitle;
        private Text stratagemStatus;
        private GameObject stratagemHintBubble;
        private StratagemAimGraphic stratagemAimGraphic;
        private Text stratagemAimText;
        private Image commandSeal;
        private Image commandSealGlow;
        private Sprite commandSealNormalSprite;
        private Sprite commandSealChargedSprite;
        private bool stratagemHintShownThisRun;

        // P2 首玩三步闭环引导：部署(0) -> 升阶(1) -> 下令(2) -> 完成(3)
        private GameObject onboardingBanner;
        private Text onboardingText;
        private int onboardingStep;
        private bool autoFormationIntro;
        private bool onboardingDismissed;

        private void BuildStratagemUi(RectTransform ground)
        {
            if (!reliefMode) return;
            stratagemAimGraphic = ui.Rect(ground, "军令瞄准圈", 0, 0, 1920, 1080).gameObject.AddComponent<StratagemAimGraphic>();
            stratagemAimGraphic.gameObject.SetActive(false);
            stratagemAimText = ui.Label(ground, "", 0, 0, 320, 44, 24, BattlePalette.Silk, TextAnchor.MiddleCenter);
            stratagemAimText.gameObject.name = "军令瞄准倒计时";
            stratagemAimText.raycastTarget = false;
            stratagemAimText.gameObject.SetActive(false);

            stratagemBarRoot = ui.Rect(StageShift.Create(ui, root, "HUD_右下", false).GetComponent<RectTransform>(), "军师下令入口", 1600, 988, 298, 90);
            var wing = GuijinTheme.Plate(ui, stratagemBarRoot, "军师令牌底", -2, -1, 312, 92, GuijinTheme.Finish.Ink, 1.25f);
            wing.color = new Color(1, 1, 1, .92f);
            stratagemButton = ui.Button(stratagemBarRoot, "", 0, 0, 298, 90, OnClickStratagemButton, Color.clear, 22, false);
            GuijinTheme.Artifact(ui, stratagemButton.Rect, "command_arrow", UiSkin.StatusIconEdict, 6, 13, 64, "军令令箭");
            stratagemButton.Rect.name = "军师下令";
            UiFactory.ExpandHitArea(stratagemButton.Background, 6, 0, 6, 6);
            commandSealNormalSprite = ui.LoadSprite(UiSkin.CommandSealOrbPath);
            commandSealChargedSprite = ui.LoadSprite(UiSkin.CommandSealChargedPath);
            Sprite glowSprite = ui.LoadSprite(UiSkin.CommandSealGlowPath);
            if (glowSprite != null)
            {
                // 保持在 HUD_右下 安全边界内，满令时散发暖金辉光。
                commandSealGlow = ui.Box(stratagemButton.Rect, "军印满令辉光", 205, 0, 92, 92, new Color(1f, 1f, 1f, .92f), false);
                commandSealGlow.sprite = glowSprite;
                commandSealGlow.preserveAspect = true;
                commandSealGlow.gameObject.SetActive(false);
            }
            ui.Circle(stratagemButton.Rect, "令印外沿", 206, 0, 90, 90, new Color(.33f, .39f, .36f, .92f));
            stratagemFill = ui.Circle(stratagemButton.Rect, "军令充能", 206, 0, 90, 90, InkWash.Gold);
            stratagemFill.type = Image.Type.Filled;
            stratagemFill.fillMethod = Image.FillMethod.Radial360;
            stratagemFill.fillOrigin = (int)Image.Origin360.Top;
            if (commandSealNormalSprite != null)
            {
                commandSeal = ui.Box(stratagemButton.Rect, "朱砂军印", 210, 4, 82, 82, Color.white, false);
                commandSeal.sprite = commandSealNormalSprite;
                commandSeal.preserveAspect = true;
            }
            else
            {
                commandSeal = ui.Circle(stratagemButton.Rect, "朱砂军印", 211, 5, 80, 80, BattlePalette.Danger);
                ui.Circle(stratagemButton.Rect, "军印金线", 214, 8, 74, 74, InkWash.Gold, true);
            }
            Text sealChar = AppTheme.Title(ui, stratagemButton.Rect, "令", 210, 0, 82, 87, 52, InkWash.Silk, TextAnchor.MiddleCenter);
            sealChar.gameObject.AddComponent<Shadow>().effectColor = new Color(.22f, .05f, .02f, .88f);
            stratagemTitle = AppTheme.Title(ui, stratagemButton.Rect, "", 0, 4, 186, 42, 25, InkWash.Silk, TextAnchor.MiddleRight);
            stratagemTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .85f);
            stratagemStatus = ui.Label(stratagemButton.Rect, "", 0, 46, 186, 36, 21, InkWash.Gold, TextAnchor.MiddleRight);
            stratagemStatus.gameObject.AddComponent<Shadow>().effectColor = new Color(.03f, .08f, .08f, .85f);

            stratagemHintBubble = ui.Box(stratagemBarRoot, "军令首满提示", -24, -64, 292, 52, BattlePalette.Danger, false).gameObject;
            UiSkin.DoubleFrame(ui, stratagemHintBubble.GetComponent<RectTransform>(), BattlePalette.Copper, BattlePalette.CopperInner, false, 3);
            Text hintLabel = ui.Label(stratagemHintBubble.transform, "军令已满，点击下令", 8, 4, 276, 44, 21, BattlePalette.Silk, TextAnchor.MiddleCenter);
            BattleTypography.Display(hintLabel, 21);
            stratagemHintBubble.SetActive(false);

            BuildOnboardingUi();
            RefreshStratagemUi();
        }

        private void BuildOnboardingUi()
        {
            bool alreadyDone = !SuppressOnboardingPersistence && PlayerPrefs.GetInt("yanyi.relief.onboarding_done", 0) == 1;
            if (!reliefMode || level.Id != "huangjin" || alreadyDone || (game != null && game.Progress.IsCleared("huangjin")))
            {
                onboardingDismissed = true;
                return;
            }
            onboardingStep = 0;
            onboardingDismissed = false;
            Image bar = GuijinTheme.Plate(ui, root, "首玩引导条", 500, 96, 920, 44, GuijinTheme.Finish.Ink, 1.85f);
            bar.color = new Color(1, 1, 1, .95f);
            GuijinTheme.Artifact(ui, bar.transform, "bamboo_scroll", UiSkin.StatusIconEdict, 12, 3, 38, "引导竹简");
            onboardingText = ui.Label(bar.rectTransform, "", 58, 4, 756, 36, 21, InkWash.Silk, TextAnchor.MiddleLeft);
            onboardingText.gameObject.name = "首玩引导文案";
            UiButton skip = ui.Button(bar.rectTransform, "跳过", 828, 5, 78, 34, () =>
            {
                GameAudio.Button();
                CompleteOnboarding(false);
            }, Color.clear, 19, false);
            skip.Rect.name = "首玩引导跳过";
            BattleTypography.Flat(skip.Background);
            ui.Box(bar.rectTransform, "跳过分隔", 821, 10, 1.5f, 24, GuijinTheme.Bronze, false);
            UiFactory.ExpandHitArea(skip.Background, 10);
            skip.Label.color = InkWash.Gold;
            onboardingBanner = bar.gameObject;
        }

        private void CompleteOnboarding(bool showNotice)
        {
            onboardingDismissed = true;
            onboardingStep = 3;
            if (onboardingBanner != null) onboardingBanner.SetActive(false);
            if (!SuppressOnboardingPersistence)
            {
                PlayerPrefs.SetInt("yanyi.relief.onboarding_done", 1);
                PlayerPrefs.Save();
            }
            if (showNotice) SetNotice(autoFormationIntro ? "首战引导已完成，已掌握升阶与下令！" : "首战三步引导已完成：部署、升阶与下令均已掌握！");
        }

        private void RefreshOnboardingUi()
        {
            if (onboardingBanner == null || onboardingDismissed) return;
            if (ended) { onboardingBanner.SetActive(false); return; }
            if (onboardingStep == 0 && Session.Heroes.Count > 0) onboardingStep = 1;
            if (onboardingStep == 1 && Session.Heroes.Exists(h => h.Level >= 2)) onboardingStep = 2;
            if (onboardingStep == 2 && Session.StratagemCastCount > 0)
            {
                CompleteOnboarding(true);
                return;
            }
            onboardingBanner.SetActive(true);
            if (onboardingStep == 0)
                onboardingText.text = Session.IsFreePrepDeployment
                    ? "新手引导 1/3 · 布阵　点「一键布阵」或拖武将到阵台，备战免费"
                    : "新手引导 1/3 · 部署　点选下方武将，再点路边的绿色空位";
            else if (onboardingStep == 1)
                onboardingText.text = (autoFormationIntro ? "新手引导 1/2 · 已自动布阵" : "新手引导 2/3 · 升阶") + "　点选守将，再点「升阶」解锁新能力";
            else if (Session.State == BattleState.Preparation)
                onboardingText.text = (autoFormationIntro ? "新手引导 2/2" : "新手引导 3/3") + " · 开战　点右上「开战」，令印蓄满可施放「" + Session.GetStratagemDisplayName() + "」";
            else
                onboardingText.text = (autoFormationIntro ? "新手引导 2/2" : "新手引导 3/3") + " · 下令　击退敌军，点亮右下令印后施放「" + Session.GetStratagemDisplayName() + "」";
        }

        public bool CancelStratagemAiming()
        {
            if (Session == null || !Session.StratagemAiming) return false;
            Session.CancelStratagemAim();
            GameAudio.Button();
            RefreshStratagemUi();
            return true;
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
            stratagemBarRoot.gameObject.SetActive(!prep);

            float maxCharge = Mathf.Max(1, Session.StratagemMaxCharge);
            float ratio = Mathf.Clamp01(Session.StratagemCharge / maxCharge);
            stratagemFill.fillAmount = ratio;

            bool ready = Session.StratagemReady;
            bool aiming = Session.StratagemAiming;
            bool canPress = Session.State == BattleState.Running && ready && !ended;
            stratagemButton.Button.interactable = canPress;

            string name = Session.GetStratagemDisplayName();
            stratagemTitle.text = aiming ? "点选落点" : name;
            stratagemStatus.text = aiming
                ? Session.StratagemAimRemaining.ToString("0.0") + "s"
                : ready ? "军令已满"
                : Session.IsFinalWaveChargeBoosted ? Session.StratagemCharge + "%↑"
                : Session.StratagemCharge + "/" + Session.StratagemMaxCharge;

            if (commandSealNormalSprite != null)
            {
                commandSeal.sprite = ready && commandSealChargedSprite != null ? commandSealChargedSprite : commandSealNormalSprite;
                commandSeal.color = aiming ? new Color(.55f, .96f, .86f, 1f) : Color.white;
            }
            else
            {
                commandSeal.color = aiming ? BattlePalette.Jade : ready ? UiFactory.Hex("CE4927") : UiFactory.Hex("8D3327");
            }
            if (commandSealGlow != null)
            {
                bool showGlow = ready && !aiming;
                commandSealGlow.gameObject.SetActive(showGlow);
                if (showGlow)
                {
                    UiPulseEffect.Attach(commandSealGlow.gameObject, 0.94f, 1.12f, 3.8f);
                    float pulse = .74f + .26f * Mathf.Sin(uiClock * 5f);
                    commandSealGlow.color = new Color(1f, 1f, 1f, pulse);
                }
            }
            stratagemStatus.color = aiming ? InkWash.Jade : InkWash.Gold;
            stratagemFill.color = ready ? Color.Lerp(InkWash.Gold, Color.white, .5f + .5f * Mathf.Sin(uiClock * 6f)) : InkWash.Gold;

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

                    stratagemAimGraphic.Configure(aimPoint, Session.PreviewStone(aimPoint, stratagemAimGraphic.Path), Session.StratagemAimRemaining / Mathf.Max(0.1f, Session.GetStratagemAutoDelay()));
                    UiFactory.Move(stratagemAimText.rectTransform, Mathf.Clamp(aimPoint.X - 160f, 40f, 1560f), Mathf.Clamp(aimPoint.Y - 110f, 40f, 920f));
                    stratagemAimText.text = name + " · " + Session.StratagemAimRemaining.ToString("0.0") + "秒";
                }
            }
            RefreshOnboardingUi();
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StratagemAimGraphic : MaskableGraphic
    {
        public readonly System.Collections.Generic.List<Point2> Path = new System.Collections.Generic.List<Point2>();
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
            for (int i = 1; i < Path.Count; i++)
            {
                Vector2 a = new Vector2(Path[i - 1].X, -Path[i - 1].Y);
                Vector2 b = new Vector2(Path[i].X, -Path[i].Y);
                Vector2 n = Vector2.Perpendicular(b - a).normalized * 14f;
                Triangle(mesh, a + n, b + n, b - n, InkWash.Gold);
                Triangle(mesh, a + n, b - n, a - n, InkWash.Gold);
            }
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
