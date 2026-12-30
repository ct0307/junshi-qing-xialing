using UnityEngine;
using UnityEngine.EventSystems;

namespace YanyiSandpan.Presentation
{
    // 入场、悬停、按压共用一个变换。保存上次写入值，筛选重排或外部布局改变时重新取基准。
    public sealed class UiMotion : MonoBehaviour
    {
        private RectTransform rect;
        private CanvasGroup group;
        private Vector2 origin, writtenPosition;
        private Vector3 scale, writtenScale;
        private float startScale, slide, duration, elapsed, originalAlpha;
        private float lift, zoom, hover, pressure;
        private bool entering, leaving, over, down;
        private UnityEngine.UI.Button button;
        private UnityEngine.UI.Graphic hitArea;
        private Vector4 padding, writtenPadding;

        public static UiMotion For(GameObject owner)
        {
            var motion = owner.GetComponent<UiMotion>();
            if (motion == null) motion = owner.AddComponent<UiMotion>();
            if (motion.rect == null)
            {
                motion.rect = owner.GetComponent<RectTransform>();
                motion.button = owner.GetComponent<UnityEngine.UI.Button>();
                // 接收射线的是按钮根节点，着色用的 targetGraphic 可能只是子节点漆面。
                if (motion.button != null) motion.hitArea = owner.GetComponent<UnityEngine.UI.Graphic>();
                motion.origin = motion.writtenPosition = motion.rect.anchoredPosition;
                motion.scale = motion.writtenScale = motion.rect.localScale;
            }
            return motion;
        }

        public void Reveal(float from, float distance, float delay, float seconds)
        {
            if (leaving) return;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (!entering) originalAlpha = group.alpha;
            entering = true;
            duration = Mathf.Max(.01f, seconds);
            elapsed = -Mathf.Max(0, delay);
            slide = distance;
            startScale = from;
            enabled = true;
            Advance(0);
        }

        public void Point(bool inside, bool pressed, float height, float magnify)
        {
            if (leaving) return;
            lift = height;
            zoom = magnify - 1f;
            over = inside;
            down = pressed;
            enabled = true;
        }

        public static void Dismiss(RectTransform root)
        {
            if (root == null) return;
            if (!Application.isPlaying) { DestroyImmediate(root.gameObject); return; }
            var motion = For(root.gameObject);
            motion.group = root.GetComponent<CanvasGroup>();
            if (motion.group == null) motion.group = root.gameObject.AddComponent<CanvasGroup>();
            motion.group.interactable = false;
            motion.group.blocksRaycasts = false;
            motion.originalAlpha = motion.group.alpha;
            motion.leaving = true;
            motion.elapsed = 0;
            motion.enabled = true;
        }

        private void Update() { Advance(Mathf.Min(.05f, Time.unscaledDeltaTime)); }

        // 使用非缩放时间，暂停和倍速都不改变控件反馈速度。
        public void Advance(float dt)
        {
            if (rect == null) return;
            elapsed += dt;
            if (leaving)
            {
                float a = Mathf.Clamp01(1f - elapsed / .1f);
                group.alpha = originalAlpha * a * a;
                if (a <= 0) Destroy(gameObject);
                return;
            }
            if (button != null && (!button.isActiveAndEnabled || !button.IsInteractable()))
                down = over = false;
            float rest = 0;
            if (entering)
            {
                float t = 1f - Mathf.Clamp01(elapsed / duration);
                rest = t * t * t;
                group.alpha = originalAlpha * (1f - rest);
                if (t <= 0) entering = false;
            }
            hover = Approach(hover, over ? 1 : 0, 18, dt);
            pressure = Approach(pressure, down ? 1 : 0, down ? 42 : 23, dt);
            Vector2 position = rect.anchoredPosition;
            Vector3 localScale = rect.localScale;
            if (position != writtenPosition) origin = position;
            if (localScale != writtenScale) scale = localScale;
            float feedback = (1 + zoom * hover) * (1 - .032f * pressure);
            float factor = feedback * (1 + (startScale - 1) * rest);
            Vector3 targetScale = scale * factor;
            // 逻辑坐标多为左上锚点。按实际中心补偿缩放，避免宽按钮向左上角滑动。
            Vector2 correction = Vector2.Scale(rect.rect.center, scale) * (1 - factor);
            Vector2 targetPosition = origin + correction + Vector2.up * (lift * hover - slide * rest);
            if (localScale != targetScale) rect.localScale = targetScale;
            if (position != targetPosition) rect.anchoredPosition = targetPosition;
            // Unity 可能忽略极小的写入。以实际值识别外部重排，避免把缩放补偿逐帧叠加到原点。
            writtenPosition = rect.anchoredPosition;
            writtenScale = rect.localScale;
            KeepHitArea(feedback, lift * hover);
            if (!entering && hover == 0 && pressure == 0 && !over && !down) enabled = false;
        }

        // 只抵消指针反馈，保留界面入场、外部重排和各边原有的热区扩展。
        private void KeepHitArea(float feedback, float rise)
        {
            if (hitArea == null) return;
            Vector4 current = hitArea.raycastPadding;
            if (current != writtenPadding) padding = current;
            Vector4 target = padding;
            if (feedback > 0 && (feedback != 1 || rise != 0))
            {
                Vector2 half = rect.rect.size * .5f;
                Vector4 bounds = new Vector4(half.x, half.y, half.x, half.y);
                target = bounds + (padding - bounds) / feedback;
                float offset = writtenScale.y != 0 ? rise / writtenScale.y : 0;
                target.y -= offset;
                target.w += offset;
            }
            if (current != target) hitArea.raycastPadding = target;
            writtenPadding = hitArea.raycastPadding;
        }

        private static float Approach(float value, float goal, float rate, float dt)
        {
            float delta = (value - goal) * Mathf.Exp(-rate * dt);
            return Mathf.Abs(delta) < .001f ? goal : goal + delta;
        }

        private void OnDisable()
        {
            if (rect == null || leaving) return;
            if (rect.anchoredPosition == writtenPosition)
            {
                rect.anchoredPosition = origin;
                writtenPosition = rect.anchoredPosition;
            }
            if (rect.localScale == writtenScale)
            {
                rect.localScale = scale;
                writtenScale = rect.localScale;
            }
            KeepHitArea(1, 0);
            if (entering && group != null) group.alpha = originalAlpha;
            entering = over = down = false;
            pressure = hover = 0;
        }
    }

    public sealed class UiButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        internal float Lift;
        internal float Magnify = 1.006f;
        private bool inside, pressed;
        private int pointer;
        private UiMotion motion;

        private void Apply()
        {
            if (!Application.isPlaying) return;
            if (motion == null) motion = UiMotion.For(gameObject);
            motion.Point(inside, pressed, Lift, Magnify);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (data.pointerId >= 0) return;
            inside = true;
            Apply();
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (pressed || data.button != PointerEventData.InputButton.Left) return;
            pointer = data.pointerId;
            pressed = true;
            Apply();
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (!pressed || pointer != data.pointerId) return;
            pressed = false;
            Apply();
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (pressed && pointer != data.pointerId) return;
            inside = pressed = false;
            Apply();
        }

        private void OnDisable() { inside = pressed = false; }
    }

    public static class UiPanelReveal
    {
        public static void Attach(GameObject target, float startScale = .97f, float duration = .18f)
        {
            if (target != null && Application.isPlaying)
                UiMotion.For(target).Reveal(startScale, 0, 0, duration);
        }
    }

    public sealed class UiPulseEffect : MonoBehaviour
    {
        public float MinScale = 0.96f;
        public float MaxScale = 1.05f;
        public float Speed = 2.6f;
        private Vector3 baseScale = Vector3.one;
        private bool initialized;

        public static void Attach(GameObject target, float minScale = 0.96f, float maxScale = 1.05f, float speed = 2.6f)
        {
            if (target == null) return;
            // 按钮的呼吸只作用于居中的漆面，避免和按压争写根节点。
            var key = target.GetComponent<UnityEngine.UI.Button>();
            if (key != null && key.image != null && key.image.gameObject != target)
                target = key.image.gameObject;
            UiPulseEffect pulse = target.GetComponent<UiPulseEffect>();
            if (pulse == null) pulse = target.AddComponent<UiPulseEffect>();
            pulse.MinScale = minScale;
            pulse.MaxScale = maxScale;
            pulse.Speed = speed;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!initialized)
            {
                baseScale = transform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                initialized = true;
            }
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Speed);
            transform.localScale = baseScale * Mathf.Lerp(MinScale, MaxScale, wave);
        }
    }

    public static class UiStaggerReveal
    {
        public static void Attach(GameObject target, float delay, float slideY = 24f, float duration = .22f)
        {
            if (target != null && Application.isPlaying)
                UiMotion.For(target).Reveal(1, slideY, delay, duration);
        }
    }

    // 捷报/功勋印章砸落（1.85× → 0.94× → 1.0×，EditMode 自动跳过）。
    public sealed class UiStampSlam : MonoBehaviour
    {
        public float Delay = 0.12f;
        public float Duration = 0.20f;
        private float elapsed;
        private bool active;
        private CanvasGroup group;
        private Vector3 baseScale = Vector3.one;

        public static void Attach(GameObject target, float delay = 0.12f, float duration = 0.20f)
        {
            if (target == null || !Application.isPlaying) return;
            UiStampSlam slam = target.GetComponent<UiStampSlam>() ?? target.AddComponent<UiStampSlam>();
            slam.Delay = Mathf.Max(0f, delay);
            slam.Duration = Mathf.Max(0.01f, duration);
            slam.Begin();
        }

        private void Begin()
        {
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
            group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            elapsed = 0f;
            active = true;
            group.alpha = 0f;
            transform.localScale = baseScale * 1.85f;
        }

        private void Update()
        {
            if (!active || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (elapsed < Delay) return;
            float t = Mathf.Clamp01((elapsed - Delay) / Duration);
            float scale;
            if (t < 0.72f)
            {
                float p = t / 0.72f;
                scale = Mathf.Lerp(1.85f, 0.94f, p * p);
                if (group != null) group.alpha = Mathf.Clamp01(p * 1.6f);
            }
            else
            {
                float p = (t - 0.72f) / 0.28f;
                scale = Mathf.Lerp(0.94f, 1f, p);
                if (group != null) group.alpha = 1f;
            }
            transform.localScale = baseScale * scale;
            if (t >= 1f)
            {
                active = false;
                if (group != null) group.alpha = 1f;
                transform.localScale = baseScale;
            }
        }
    }

    // 军功/结算数值滚动累加（EditMode 直接显示终值）。
    public sealed class UiNumberRoll : MonoBehaviour
    {
        private UnityEngine.UI.Text target;
        private int fromValue, toValue;
        private string prefix, suffix;
        private float duration, elapsed;
        private bool active;

        public static void Attach(UnityEngine.UI.Text label, int from, int to, string prefix = "", string suffix = "", float duration = 0.45f)
        {
            if (label == null) return;
            if (!Application.isPlaying || from == to)
            {
                label.text = (prefix ?? "") + to + (suffix ?? "");
                return;
            }
            UiNumberRoll roll = label.GetComponent<UiNumberRoll>() ?? label.gameObject.AddComponent<UiNumberRoll>();
            roll.target = label;
            roll.fromValue = from;
            roll.toValue = to;
            roll.prefix = prefix ?? "";
            roll.suffix = suffix ?? "";
            roll.duration = Mathf.Max(0.05f, duration);
            roll.elapsed = 0f;
            roll.active = true;
            label.text = roll.prefix + from + roll.suffix;
        }

        private void Update()
        {
            if (!active || target == null || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - (1f - t) * (1f - t);
            int cur = Mathf.RoundToInt(Mathf.Lerp(fromValue, toValue, eased));
            target.text = prefix + cur + suffix;
            if (t >= 1f)
            {
                active = false;
                target.text = prefix + toValue + suffix;
            }
        }
    }

    public static class UiCardHover
    {
        public static void Attach(GameObject target, float liftY = 8f, float hoverScale = 1.018f)
        {
            if (target == null || !Application.isPlaying) return;
            var input = target.GetComponent<UiButtonJuice>();
            if (input == null) input = target.AddComponent<UiButtonJuice>();
            input.Lift = liftY;
            input.Magnify = hoverScale;
        }
    }
}
