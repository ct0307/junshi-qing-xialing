using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 规则状态由BattleSession提供，这里仅负责位置、血条与动作。
    public sealed class UnitView
    {
        public readonly RectTransform Root;
        public Point2 Position { get; private set; }
        public bool IsRetiring { get; private set; }
        public bool IsRetired { get; private set; }
        public bool IsBoss { get; private set; }
        private readonly UiFactory ui;
        private readonly Image body;
        private readonly Image contactShadow;
        private readonly Image pedestal;
        private readonly Image tierOuterRing;
        private readonly Image tierInnerGlow;
        private readonly Image selectRing;
        private readonly RectTransform tierEmblemRoot;
        private readonly Image tierEmblem;
        private readonly Image enemyMarker;
        private readonly Image healthTrack;
        private readonly Image healthFill;
        private readonly Text name;
        private readonly Text levelText;
        private readonly Image levelBadgeBg;
        private readonly Text upgradeArrow;
        private readonly Text status;
        private readonly bool enemy;
        private readonly CanvasGroup visibility;
        private readonly RectTransform labelGroup;
        private string displayName;
        private int displayedLevel = -1;
        private float size;
        private bool guijinField;
        private float healthWidth;
        private readonly bool reliefView;
        private float bossScale = 1;
        private float attackAt = -10;
        private float skillAt = -10;
        private float hitAt = -10;
        private float retireAt;
        private float chargeAt = -10, chargeUntil = -10;
        private Vector2 attackDirection = Vector2.right;
        private string skillId;
        private readonly CampaignPanorama panorama;
        private PvpGuijinArt.Gesture gesture;
        private float WidthFactor { get { return panorama == null ? 1 : panorama.InverseWidth; } }
        private Color bodyTint = Color.white;
        private Vector2 bodyOrigin;
        private float facing = 1f;
        private float facingAccum;
        private bool hasLastPosition;
        private float lastX;
        private float lastY;
        private float marchPhase;
        private bool stunnedState;
        private bool selectedState;
        private float selectPulseAt = -10f;
        private float upgradePulseAt = -10f;
        private Vector2 retireVelocity;
        private float retireSpin;

        public UnitView(UiFactory ui, RectTransform parent, bool enemy, float verticalScale = 1, RectTransform labelParent = null, bool reliefView = false)
        {
            this.ui = ui;
            this.enemy = enemy;
            this.reliefView = reliefView;
            Root = ui.Rect(parent, enemy ? "敌军" : "守将", 0, 0, 0, 0);
            Root.localScale = new Vector3(1, 1 / verticalScale, 1);
            visibility = Root.gameObject.AddComponent<CanvasGroup>();
            visibility.blocksRaycasts = false;
            contactShadow = ui.Circle(Root, "接地阴影", -48, -4, 96, 20,
                enemy ? new Color(.28f, .07f, .05f, .36f) : new Color(.06f, .12f, .08f, .24f));
            if (!enemy && labelParent != null)
            {
                pedestal = ui.Box(Root, "归津石台", -53, -22, 106, 52, Color.white, false);
                pedestal.sprite = ui.Guijin.Pedestal;
            }
            if (!enemy)
            {
                tierOuterRing = ui.Circle(Root, "阶位外阵", 0, 0, 128, 52, Color.clear, true);
                tierOuterRing.rectTransform.pivot = new Vector2(.5f, .5f);
                tierOuterRing.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                tierOuterRing.gameObject.SetActive(false);

                tierInnerGlow = ui.Circle(Root, "阶位内辉", 0, 0, 98, 40, Color.clear, false);
                tierInnerGlow.rectTransform.pivot = new Vector2(.5f, .5f);
                tierInnerGlow.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                tierInnerGlow.gameObject.SetActive(false);

                tierEmblemRoot = ui.Rect(Root, "无双阵盘", 0, 0, 0, 0);
                tierEmblemRoot.anchoredPosition = new Vector2(0f, -6f);
                tierEmblemRoot.localScale = new Vector3(1f, .42f, 1f);
                tierEmblem = ui.Box(tierEmblemRoot, "无双菱印", 0, 0, 74, 74, Color.clear, false);
                tierEmblem.rectTransform.pivot = new Vector2(.5f, .5f);
                tierEmblem.rectTransform.anchoredPosition = Vector2.zero;
                tierEmblemRoot.gameObject.SetActive(false);

                selectRing = ui.Circle(Root, "选中高亮环", 0, 0, 148, 62, new Color(.22f, .88f, .64f, .95f), true);
                selectRing.rectTransform.pivot = new Vector2(.5f, .5f);
                selectRing.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                selectRing.gameObject.SetActive(false);
            }
            enemyMarker = ui.Box(Root, "敌军识别", -6, 4, 12, 12, BattlePalette.Danger, false);
            enemyMarker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            enemyMarker.gameObject.SetActive(enemy);
            body = ui.Box(Root, "人物", 0, 0, 190, 190, Color.white, false);
            body.preserveAspect = true;
            healthTrack = ui.Box(Root, "生命底", -29, -80, 58, 6, UiFactory.Ink);
            healthFill = ui.Box(Root, "生命", -29, -80, 58, 6, UiFactory.Red);
            healthTrack.gameObject.SetActive(enemy);
            healthFill.gameObject.SetActive(enemy);
            RectTransform nameParent = Root;
            if (labelParent != null)
            {
                // 敌军生命信息独立排序；守将姓名移至将册，避免跨人物遮挡。
                labelGroup = ui.Rect(labelParent, enemy ? "敌军名签组" : "守将名签组", 0, 0, 0, 0);
                labelGroup.localScale = Root.localScale;
                nameParent = labelGroup;
                healthTrack.rectTransform.SetParent(labelGroup, false);
                healthFill.rectTransform.SetParent(labelGroup, false);
            }
            Image namePlate = ui.Box(nameParent, "名签底", enemy ? -56 : -74, 18, enemy ? 112 : 154, 36,
                enemy ? BattlePalette.Danger : BattlePalette.Silk, false);
            ui.Border(namePlate, enemy ? BattlePalette.Danger : BattlePalette.Line, 1);
            name = ui.Label(namePlate.transform, "", 0, 0, 112, 36, 24,
                enemy ? BattlePalette.Silk : BattlePalette.Ink, TextAnchor.MiddleCenter);
            BattleTypography.Display(name, 22);
            levelBadgeBg = ui.Box(nameParent, "等级徽标", -14, 5, 28, 30, Color.white, false);
            levelText = ui.Label(levelBadgeBg.transform, "", 0, 0, 28, 30, 19, InkWash.Silk, TextAnchor.MiddleCenter);
            levelText.fontStyle = FontStyle.Bold;
            levelBadgeBg.gameObject.SetActive(false);
            if (!enemy)
            {
                upgradeArrow = ui.Label(nameParent, "▲", 18, -2, 28, 28, 20, UiFactory.Gold, TextAnchor.MiddleCenter);
                upgradeArrow.gameObject.name = "可升阶角标";
                upgradeArrow.raycastTarget = false;
                upgradeArrow.gameObject.SetActive(false);
            }
            status = ui.Label(Root, "", -48, -130, 96, 30, 23, UiFactory.Gold, TextAnchor.MiddleCenter);
            enemyMarker.rectTransform.SetAsLastSibling();
            panorama = Root.GetComponentInParent<CampaignPanorama>();
            if (panorama != null)
            {
                panorama.Register(Root);
                panorama.Register(labelGroup);
            }
        }

        public void SetDefinition(string spritePath, string displayName, float width, bool boss)
        {
            Root.gameObject.SetActive(true);
            if (labelGroup != null) labelGroup.gameObject.SetActive(true);
            visibility.alpha = 1;
            IsRetiring = IsRetired = false;
            status.text = "";
            status.color = UiFactory.Gold;
            IsBoss = boss;
            // 对象池中的敌将可能被复用为普通士兵。
            if (bossScale != 1)
            {
                bossScale = 1;
                Root.localScale = new Vector3(WidthFactor, 1 / BattleLayout.ReliefGroundScale, 1);
            }
            body.sprite = ui.Guijin.FieldBody(ui.LoadSprite(spritePath));
            // 战役有独立的名签层；博望自行指定画幅，沿用 ApplyGuijinSprite 的布局。
            guijinField = labelGroup != null && ui.IsGuijinSprite(body.sprite);
            size = BattleLayout.FitFigure(body, guijinField, width, enemy, boss);
            gesture = !enemy && panorama != null ? ui.Guijin.GetGesture(body.sprite) : null;
            if (gesture != null)
            {
                if (!body.GetComponent<GuijinPoseEdge>()) body.gameObject.AddComponent<GuijinPoseEdge>();
                ShowGesture(0);
            }
            if (pedestal != null) pedestal.enabled = guijinField && pedestal.sprite != null;
            enemyMarker.color = boss ? BattlePalette.Copper : BattlePalette.Danger;
            float markerSize = guijinField ? (boss ? 13f : 7f) : (boss ? 18f : 12f);
            enemyMarker.rectTransform.sizeDelta = Vector2.one * markerSize;
            UiFactory.Move(enemyMarker.rectTransform, -markerSize * .5f, 4);
            enemyMarker.gameObject.SetActive(enemy);
            hitAt = -10;
            bodyTint = Color.white;
            body.material = null;
            healthTrack.gameObject.SetActive(enemy);
            healthFill.gameObject.SetActive(enemy);
            body.rectTransform.localScale = Vector3.one;
            body.color = body.sprite == null ? Color.clear : Color.white;
            contactShadow.gameObject.SetActive(body.sprite != null);
            contactShadow.rectTransform.localScale = Vector3.one;
            float shadowWidth = guijinField && enemy && !boss ? body.rectTransform.sizeDelta.x * .84f : size * .58f;
            contactShadow.rectTransform.sizeDelta = new Vector2(shadowWidth, size * .12f);
            UiFactory.Move(contactShadow.rectTransform, -shadowWidth * .5f, -size * .025f);
            contactShadow.color = guijinField ? new Color(.03f, .05f, .08f, .50f) :
                enemy ? new Color(.28f, .07f, .05f, .36f) : new Color(.06f, .12f, .08f, .24f);
            bodyOrigin = Vector2.zero;
            body.rectTransform.anchoredPosition = bodyOrigin;
            body.rectTransform.localRotation = Quaternion.identity;
            retireVelocity = Vector2.zero;
            retireSpin = 0f;
            facing = 1f;
            facingAccum = 0f;
            hasLastPosition = false;
            lastY = 0f;
            marchPhase = (displayName != null ? displayName.GetHashCode() & 0xFF : 0) * 0.05f;
            stunnedState = false;
            selectedState = false;
            selectPulseAt = -10f;
            if (selectRing != null) selectRing.gameObject.SetActive(false);
            upgradePulseAt = -10f;
            ApplyTierVisuals(0);
            this.displayName = displayName;
            name.text = this.displayName;
            name.transform.parent.gameObject.SetActive(false);
            displayedLevel = -1;
            levelText.transform.parent.gameObject.SetActive(false);
            healthWidth = guijinField ? (boss ? 104f : 38f) : 58f;
            float thickness = guijinField ? (boss ? 9f : 4f) : 6f;
            healthTrack.rectTransform.sizeDelta = healthFill.rectTransform.sizeDelta = new Vector2(healthWidth, thickness);
            healthTrack.color = guijinField ? GuijinTheme.Night : UiFactory.Ink;
            UiFactory.Move(status.rectTransform, -48, -size * .91f);
            SetHealthLane(0);
            attackAt = -10;
            skillAt = -10;
            chargeAt = chargeUntil = -10;
            attackDirection = Vector2.right;
            skillId = "";
            if (enemy) healthFill.color = boss ? BattlePalette.Danger : UiFactory.Hex("B94132");
        }

        // 供博望夜战等归津同源场景切换紧裁切手绘精灵（零影响原 768 画布战役逻辑）。
        public void ApplyGuijinSprite(Sprite sprite, float logicalHeight)
        {
            if (sprite == null) return;
            body.sprite = sprite;
            body.color = Color.white;
            body.preserveAspect = false;
            float aspect = sprite.rect.height > 0.01f ? sprite.rect.width / sprite.rect.height : 1f;
            float w = logicalHeight * aspect;
            body.rectTransform.pivot = new Vector2(0.5f, 0.045f);
            body.rectTransform.sizeDelta = new Vector2(w, logicalHeight);
            bodyOrigin = Vector2.zero;
            body.rectTransform.anchoredPosition = bodyOrigin;
            contactShadow.gameObject.SetActive(true);
            contactShadow.color = enemy ? new Color(0.05f, 0.03f, 0.04f, 0.56f) : new Color(0.02f, 0.05f, 0.07f, 0.52f);
            contactShadow.rectTransform.sizeDelta = new Vector2(Mathf.Max(52f, w * 0.72f), Mathf.Max(14f, logicalHeight * 0.16f));
            UiFactory.Move(contactShadow.rectTransform, -Mathf.Max(52f, w * 0.72f) * 0.5f, -4f);
            float barY = -logicalHeight - 10f;
            UiFactory.Move(healthTrack.rectTransform, -29f, barY);
            UiFactory.Move(healthFill.rectTransform, -29f, barY);
            UiFactory.Move(status.rectTransform, -48f, barY - 26f);
        }

        public void Place(Point2 position, int level, float health, bool stunned, bool slowed, float time)
        {
            if (IsRetiring) return;
            if (enemy && hasLastPosition)
            {
                float dx = position.X - lastX;
                float dy = position.Y - lastY;
                facingAccum = Mathf.Clamp(facingAccum + dx, -12f, 12f);
                if (facingAccum <= -3.5f) facing = -1f;
                else if (facingAccum >= 3.5f) facing = 1f;
                float moved = Mathf.Sqrt(dx * dx + dy * dy);
                if (!stunned && moved > 0.15f)
                {
                    // 单帧步幅限速，避免 2x/3x 高倍速下小怪踏步相位跳变“鬼畜”。
                    float step = Mathf.Min(moved, 6f);
                    marchPhase += step * (IsBoss ? 0.032f : 0.052f);
                }
            }
            lastX = position.X;
            lastY = position.Y;
            hasLastPosition = true;
            stunnedState = stunned;
            Position = position;
            if (reliefView && IsBoss)
            {
                // 北侧远景逐渐缩小，始终围绕脚底缩放，路径坐标与攻击判定保持原值。
                float y = BattleLayout.ReliefGroundOffset + position.Y * BattleLayout.ReliefGroundScale;
                float t = Mathf.InverseLerp(180f, 358f, y);
                bossScale = Mathf.SmoothStep(.66f, 1f, t);
                Root.localScale = new Vector3(bossScale * WidthFactor, bossScale / BattleLayout.ReliefGroundScale, 1);
            }
            UiFactory.Move(Root, position.X, position.Y);
            if (labelGroup != null) UiFactory.Move(labelGroup, position.X, position.Y);
            UiFactory.FillWidth(healthFill.rectTransform, healthWidth * Mathf.Clamp01(health));
            // 兵群中仅保留濒危或刚受击的小兵血条，敌将常显。使用战斗时钟，暂停不计时。
            bool showHealth = enemy && (IsBoss || (health < .999f && (!guijinField || health < .3f || time - hitAt < .42f)));
            healthTrack.gameObject.SetActive(showHealth);
            healthFill.gameObject.SetActive(showHealth);
            status.text = stunned ? "眩晕" : slowed ? "减速" : "";
            if (!enemy && displayedLevel != level)
            {
                if (displayedLevel > 0 && level > displayedLevel) upgradePulseAt = time;
                displayedLevel = level;
                levelText.text = level > 0 ? level.ToString() : "";
                levelText.transform.parent.gameObject.SetActive(false);
                ApplyTierVisuals(level);
            }
            bodyTint = stunned ? new Color(.83f, .84f, .7f, 1) : slowed ? new Color(.73f, .91f, 1, 1) : Color.white;
            body.color = body.sprite == null ? Color.clear : bodyTint;
        }

        private void ShowGesture(int frame)
        {
            Sprite sprite = gesture.Frames[frame];
            if (body.sprite == sprite) return;
            body.sprite = sprite;
            body.preserveAspect = false;
            body.rectTransform.pivot = new Vector2(gesture.Feet[frame], .025f);
            body.rectTransform.sizeDelta = sprite.rect.size * (size / gesture.Frames[0].rect.height);
        }

        public void Attack(float time) { Attack(time, true); }
        public void Attack(float time, bool skill)
        {
            // 技能动作短暂优先；普攻仍有独立规则事件和弹道，不重启技能姿态。
            if (skill) skillAt = time;
            attackAt = time;
        }
        public void Attack(float time, bool skill, Point2 target)
        {
            Vector2 direction = new Vector2(target.X - Position.X, Position.Y - target.Y);
            if (direction.sqrMagnitude > .01f)
            {
                attackDirection = direction.normalized;
                if (!enemy && Mathf.Abs(direction.x) > 8f) facing = direction.x >= 0f ? 1f : -1f;
            }
            Attack(time, skill);
        }
        public void SetSelected(bool selected, float time)
        {
            if (enemy) return;
            if (selected && !selectedState) selectPulseAt = time;
            selectedState = selected;
            if (selectRing != null) selectRing.gameObject.SetActive(selected && !IsRetiring);
        }

        public RectTransform RankRect { get { return (RectTransform)levelText.transform.parent; } }
        public RectTransform BodyRect { get { return body.rectTransform; } }
        public void SetRankVisible(bool visible) { RankRect.gameObject.SetActive(!enemy && visible && displayedLevel > 0 && !IsRetiring); }
        public void SetUpgradeAvailable(bool available)
        {
            if (upgradeArrow != null) upgradeArrow.gameObject.SetActive(!enemy && available && !IsRetiring);
        }
        public void Charge(float time, float until) { chargeAt = time; chargeUntil = until; }
        public void Cast(float time, string skill, Point2 target)
        {
            skillId = skill;
            Vector2 direction = new Vector2(target.X - Position.X, Position.Y - target.Y);
            attackDirection = direction.sqrMagnitude > .01f ? direction.normalized : Vector2.right;
            chargeUntil = time;
            Attack(time, true);
        }

        public void SetHealthLane(int lane)
        {
            if (!enemy) return;
            float lift = IsBoss ? 0 : (lane % 3) * (guijinField ? 6 : 10);
            float height = (guijinField ? size + (IsBoss ? 11 : 6) : size * .78f) + lift;
            if (guijinField)
                UiFactory.Move(status.rectTransform, -48, -height - 28);
            if (reliefView && IsBoss)
            {
                float y = BattleLayout.ReliefGroundOffset + Position.Y * BattleLayout.ReliefGroundScale;
                height = Mathf.Min((guijinField ? height : size * .86f) * bossScale, y - BattleLayout.ReliefHeaderBottom - 2);
                UiFactory.Move(status.rectTransform, -48, -height / bossScale + 8);
            }
            UiFactory.Move(healthTrack.rectTransform, -healthWidth * .5f, -height);
            UiFactory.Move(healthFill.rectTransform, -healthWidth * .5f, -height);
        }
        public void Hit(float time) { if (enemy && !IsRetired) hitAt = time; }
        // 规则层已移除敌人后，展示层继续用同一游戏时钟推进短暂退场。
        public void Retire(float time)
        {
            // 同批旧离场事件可以回溯起点；后到的较晚时刻不能延长退场。
            if (IsRetiring) { retireAt = Mathf.Min(retireAt, time); return; }
            IsRetiring = true;
            retireAt = time;
            if (enemy && !IsBoss)
            {
                int seed = Mathf.Abs(Mathf.RoundToInt(Position.X * 13f + Position.Y * 7f));
                float vx = -facing * (44f + (seed % 32));
                float vy = 10f + (seed % 18);
                retireVelocity = new Vector2(vx, vy);
                retireSpin = ((seed % 2 == 0) ? 1f : -1f) * (18f + (seed % 16));
            }
            else
            {
                retireVelocity = new Vector2(0f, -8f);
                retireSpin = 0f;
            }
            status.text = "";
            healthTrack.gameObject.SetActive(false);
            healthFill.gameObject.SetActive(false);
            name.transform.parent.gameObject.SetActive(false);
            levelText.transform.parent.gameObject.SetActive(false);
            if (labelGroup != null) labelGroup.gameObject.SetActive(false);
        }
        public void ClearStatus() { status.text = ""; status.color = UiFactory.Gold; }
        public void SetWarning(bool warning) { if (warning) { status.text = "蓄势！"; status.color = UiFactory.Gold; } }
        public void SetFeedback(EnemyFeedbackSnapshot state)
        {
            if (!enemy || IsRetiring) return;
            string value = "";
            int count = 0;
            if (state.Stunned) { value = "晕"; count++; }
            if (state.Slowed) { value += count++ > 0 ? " 缓" : "缓"; }
            if (state.Linked && count < 2) { value += count++ > 0 ? " 链" : "链"; }
            if (state.Burning && count < 2) value += count > 0 ? " 燃" : "燃";
            status.text = value; status.color = state.Stunned ? UiFactory.Gold : UiFactory.Hex("E0DAB4");
        }
        public void Tint(Color tint) { bodyTint = tint; if (body.sprite != null) body.color = tint; }

        public void Animate(float time)
        {
            // 致命一击也先亮起，再随同一实秒时钟淡出；暂停时两者一起冻结。
            float hitElapsed = time - hitAt;
            float flash = hitElapsed >= 0 && hitElapsed < .12f ? 1 - hitElapsed / .12f : 0;
            bool sharpHitFlash = Application.isPlaying && enemy && !IsRetiring && hitElapsed >= 0f && hitElapsed < 0.085f;
            Material flashMat = sharpHitFlash ? UiVisualEffects.GetHitFlashMaterial() : null;
            if (body.material != flashMat) body.material = flashMat;
            body.color = body.sprite == null ? Color.clear : Color.Lerp(bodyTint, new Color(1, .94f, .76f, 1), flash * .88f);
            if (IsRetiring)
            {
                float progress = Mathf.Clamp01((time - retireAt) / .24f);
                visibility.alpha = 1 - progress;
                if (enemy && !IsBoss)
                {
                    float arc = Mathf.Sin(progress * Mathf.PI) * 34f;
                    body.rectTransform.anchoredPosition = bodyOrigin + retireVelocity * progress + new Vector2(0, arc);
                    body.rectTransform.localRotation = Quaternion.Euler(0, 0, retireSpin * progress);
                }
                else
                {
                    body.rectTransform.anchoredPosition = bodyOrigin + new Vector2(0, -progress * 8);
                }
                float retiringScale = 1 - progress * .14f;
                body.rectTransform.localScale = new Vector3(retiringScale * facing, retiringScale, 1);
                contactShadow.rectTransform.localScale = Vector3.one * (1f - progress * 0.5f);
                IsRetired = progress >= 1;
                return;
            }
            bool skillActive = time - skillAt >= 0 && time - skillAt < .32f;
            if (!enemy && time >= chargeAt && time < chargeUntil)
            {
                float charge = Mathf.Clamp01((time - chargeAt) / Mathf.Max(.01f, chargeUntil - chargeAt));
                body.rectTransform.anchoredPosition = bodyOrigin + new Vector2(-7 * charge, -3 * charge);
                body.rectTransform.localRotation = Quaternion.Euler(0, 0, 5f * charge * facing);
                float chargeScale = 1f - .03f * charge;
                body.rectTransform.localScale = new Vector3(chargeScale * facing, chargeScale, 1f);
                body.color = Color.Lerp(bodyTint, new Color(1, .84f, .52f, 1), charge * .42f);
                return;
            }
            if (enemy)
            {
                // 平滑正弦步态 + 轻微倾角 + 克制受击挤压，保证高倍速同样稳重流畅。
                float hop = stunnedState ? 0f : (0.5f - 0.5f * Mathf.Cos(marchPhase * 2f)) * (IsBoss ? 2.2f : 3.2f);
                float tilt = stunnedState
                    ? Mathf.Sin(time * 16f) * 1.8f
                    : Mathf.Sin(marchPhase) * (IsBoss ? 1.2f : 2.1f);
                float hitBounce = sharpHitFlash ? (1f - hitElapsed / 0.085f) : 0f;
                float squashX = 1f + Mathf.Max(flash * 0.08f, hitBounce * 0.10f);
                float squashY = 1f - Mathf.Max(flash * 0.06f, hitBounce * 0.08f);
                body.rectTransform.anchoredPosition = bodyOrigin + new Vector2(0, hop);
                body.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt);
                body.rectTransform.localScale = new Vector3(squashX * facing, squashY, 1f);
                float shadowScale = Mathf.Clamp(1f - hop * 0.025f, 0.85f, 1.02f);
                contactShadow.rectTransform.localScale = new Vector3(shadowScale, shadowScale, 1f);
                return;
            }
            float elapsed = time - (skillActive ? skillAt : attackAt);
            float duration = skillActive ? .32f : .20f;
            float attack = elapsed >= 0 && elapsed < duration ? Mathf.Sin(elapsed / duration * Mathf.PI) : 0;
            float breath = Mathf.Sin(time * 2.6f + Position.X * .025f);
            float bob = breath * 1.4f;
            float upgradeElapsed = time - upgradePulseAt;
            float upgradePulse = upgradeElapsed >= 0 && upgradeElapsed < .42f ? Mathf.Sin(upgradeElapsed / .42f * Mathf.PI) : 0f;
            float selectElapsed = time - selectPulseAt;
            float selectPulse = selectElapsed >= 0 && selectElapsed < .26f ? Mathf.Sin(selectElapsed / .26f * Mathf.PI) : 0f;
            if (upgradePulse > 0.01f)
                body.color = Color.Lerp(body.color, new Color(1f, 0.92f, 0.52f, 1f), upgradePulse * 0.72f);
            else if (selectPulse > 0.01f)
                body.color = Color.Lerp(body.color, new Color(0.86f, 1f, 0.92f, 1f), selectPulse * 0.58f);
            else if (attack > 0.12f)
                body.color = Color.Lerp(body.color, new Color(1f, 0.96f, 0.84f, 1f), attack * (skillActive ? 0.36f : 0.20f));
            if (gesture != null)
            {
                float phase = elapsed / duration;
                ShowGesture(phase < 0 || phase >= 1 ? 0 : phase < .27f ? 1 : phase < .71f ? 2 : 3);
                body.rectTransform.localRotation = Quaternion.identity;
                body.rectTransform.anchoredPosition = bodyOrigin + new Vector2(0, selectPulse * 5f);
                body.rectTransform.localScale = new Vector3(-facing, 1, 1);
            }
            else
            {
                float reach = skillActive ? (skillId == "cleave" ? 25 : skillId == "rain" ? 7 : skillId == "fire" ? 10 : 20) : 14;
                Vector2 movement = attackDirection * (attack * reach);
                body.rectTransform.anchoredPosition = bodyOrigin + movement + new Vector2(0, bob + attack * 3.5f + selectPulse * 8f);
                float lean = skillActive ? -attack * 5.8f * facing : -attack * 3.5f * facing;
                body.rectTransform.localRotation = Quaternion.Euler(0, 0, lean);
                // 友军保持严格等比缩放并严守顶栏安全边界；升阶与选中以金翠光环、弹跳与徽标进化表达。
                float idleBreathScale = attack < 0.05f ? breath * 0.012f : 0f;
                float uniformScale = 1f + idleBreathScale + attack * (skillActive ? .095f : .065f) + selectPulse * .07f;
                body.rectTransform.localScale = new Vector3(uniformScale * facing, uniformScale, 1f);
            }
            contactShadow.rectTransform.localScale = Vector3.one * (1f + attack * 0.08f + upgradePulse * 0.14f + selectPulse * 0.10f);
            if (selectRing != null && selectRing.gameObject.activeSelf)
            {
                float ringBreath = 1f + 0.05f * Mathf.Sin(time * 5.2f) + selectPulse * 0.12f;
                selectRing.rectTransform.localScale = new Vector3(ringBreath, ringBreath, 1f);
                selectRing.color = new Color(.22f, .88f, .64f, 0.78f + 0.20f * Mathf.Sin(time * 5.2f));
            }
            AnimateTierBase(time, upgradePulse);
        }

        private void ApplyTierVisuals(int level)
        {
            if (enemy) return;
            if (tierOuterRing != null)
            {
                bool showRing = level >= 2;
                tierOuterRing.gameObject.SetActive(showRing);
                if (showRing)
                {
                    tierOuterRing.color = level >= 3
                        ? new Color(1f, .82f, .28f, .95f)
                        : new Color(.90f, .69f, .30f, .78f);
                    tierOuterRing.rectTransform.sizeDelta = level >= 3 ? new Vector2(138, 56) : new Vector2(124, 50);
                }
            }
            if (tierInnerGlow != null)
            {
                bool showGlow = level >= 2;
                tierInnerGlow.gameObject.SetActive(showGlow);
                if (showGlow)
                {
                    tierInnerGlow.color = level >= 3
                        ? new Color(1f, .86f, .36f, .34f)
                        : new Color(1f, .88f, .52f, .20f);
                    tierInnerGlow.rectTransform.sizeDelta = level >= 3 ? new Vector2(106, 44) : new Vector2(92, 36);
                }
            }
            if (tierEmblemRoot != null && tierEmblem != null)
            {
                bool showEmblem = level >= 3;
                tierEmblemRoot.gameObject.SetActive(showEmblem);
                if (showEmblem) tierEmblem.color = new Color(.94f, .44f, .20f, .40f);
            }
            if (levelBadgeBg != null)
            {
                levelBadgeBg.sprite = GuijinTheme.Face(level >= 3 ? GuijinTheme.Finish.RankRed
                    : level == 2 ? GuijinTheme.Finish.RankCopper : GuijinTheme.Finish.RankJade);
            }
        }

        private void AnimateTierBase(float time, float upgradePulse)
        {
            if (enemy || displayedLevel < 2) return;
            float pulse = 1f + Mathf.Sin(time * 2.8f + Position.X * .02f) * 0.045f + upgradePulse * 0.14f;
            if (tierOuterRing != null && tierOuterRing.gameObject.activeSelf)
                tierOuterRing.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            if (tierInnerGlow != null && tierInnerGlow.gameObject.activeSelf)
                tierInnerGlow.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            if (tierEmblemRoot != null && tierEmblem != null && tierEmblemRoot.gameObject.activeSelf)
                tierEmblem.rectTransform.localRotation = Quaternion.Euler(0, 0, time * 42f);
            if (upgradeArrow != null && upgradeArrow.gameObject.activeSelf)
                UiFactory.Move(upgradeArrow.rectTransform, 18f, -4f - Mathf.Abs(Mathf.Sin(time * 4.2f)) * 5f);
        }

        public void Hide()
        {
            chargeAt = chargeUntil = -10;
            body.material = null;
            status.text = "";
            ApplyTierVisuals(0);
            if (upgradeArrow != null) upgradeArrow.gameObject.SetActive(false);
            Root.gameObject.SetActive(false);
            if (labelGroup != null) labelGroup.gameObject.SetActive(false);
        }
    }
}
