using UnityEngine;
using UnityEngine.EventSystems;

namespace YanyiSandpan.Presentation
{
    // 商业级 UI 微交互组件集（纯 C#、零第三方依赖、EditMode 自动落定终态不干扰截图验收）。
    public sealed class UiButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 baseScale = Vector3.one;
        private float targetScale = 1f;
        private float currentScale = 1f;
        private bool initialized;

        private void EnsureInit()
        {
            if (initialized) return;
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
            initialized = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            EnsureInit();
            targetScale = 0.945f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            EnsureInit();
            targetScale = 1.015f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            EnsureInit();
            targetScale = 1f;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            EnsureInit();
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            float speed = targetScale < 1f ? 28f : 18f;
            currentScale = Mathf.Lerp(currentScale, targetScale, 1f - Mathf.Exp(-speed * dt));
            if (targetScale > 1f && Mathf.Abs(currentScale - targetScale) < 0.006f)
                targetScale = 1f;
            if (Mathf.Abs(currentScale - 1f) < 0.001f && Mathf.Abs(targetScale - 1f) < 0.001f)
                currentScale = 1f;
            transform.localScale = baseScale * currentScale;
        }
    }

    public sealed class UiPanelReveal : MonoBehaviour
    {
        public float Duration = 0.18f;
        public float StartScale = 0.95f;
        private float elapsed;
        private bool active;
        private CanvasGroup group;
        private Vector3 baseScale = Vector3.one;

        public static void Attach(GameObject target, float startScale = 0.95f, float duration = 0.18f)
        {
            if (target == null) return;
            UiPanelReveal reveal = target.GetComponent<UiPanelReveal>();
            if (reveal == null) reveal = target.AddComponent<UiPanelReveal>();
            reveal.StartScale = startScale;
            reveal.Duration = duration;
            reveal.Begin();
        }

        private void Begin()
        {
            if (!Application.isPlaying) return;
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            elapsed = 0f;
            active = true;
            group.alpha = 0f;
            transform.localScale = baseScale * StartScale;
        }

        private void Update()
        {
            if (!active || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, Duration));
            // EaseOutCubic
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            if (group != null) group.alpha = eased;
            transform.localScale = baseScale * Mathf.Lerp(StartScale, 1f, eased);
            if (t >= 1f)
            {
                active = false;
                if (group != null) group.alpha = 1f;
                transform.localScale = baseScale;
            }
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

    // 错峰延迟上浮淡入（EditMode 自动跳过，确保截图稳定落在终态）。
    public sealed class UiStaggerReveal : MonoBehaviour
    {
        public float Delay;
        public float SlideY = 24f;
        public float Duration = 0.22f;
        private float elapsed;
        private bool active;
        private CanvasGroup group;
        private RectTransform rect;
        private Vector2 basePos;

        public static void Attach(GameObject target, float delay, float slideY = 24f, float duration = 0.22f)
        {
            if (target == null || !Application.isPlaying) return;
            UiStaggerReveal anim = target.GetComponent<UiStaggerReveal>() ?? target.AddComponent<UiStaggerReveal>();
            anim.Delay = Mathf.Max(0f, delay);
            anim.SlideY = slideY;
            anim.Duration = Mathf.Max(0.01f, duration);
            anim.Begin();
        }

        private void Begin()
        {
            rect = GetComponent<RectTransform>();
            if (rect != null) basePos = rect.anchoredPosition;
            group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            elapsed = 0f;
            active = true;
            group.alpha = 0f;
            if (rect != null) rect.anchoredPosition = basePos + new Vector2(0f, -SlideY);
        }

        private void Update()
        {
            if (!active || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (elapsed < Delay) return;
            float t = Mathf.Clamp01((elapsed - Delay) / Duration);
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            if (group != null) group.alpha = eased;
            if (rect != null) rect.anchoredPosition = Vector2.Lerp(basePos + new Vector2(0f, -SlideY), basePos, eased);
            if (t >= 1f)
            {
                active = false;
                if (group != null) group.alpha = 1f;
                if (rect != null) rect.anchoredPosition = basePos;
            }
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

    // 卡片悬停平滑上浮 + 微放大（仅 PlayMode，不干扰 EditMode 截图与布局）。
    public sealed class UiCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float LiftY = 12f;
        public float HoverScale = 1.035f;
        private RectTransform rect;
        private Vector2 basePos;
        private Vector3 baseScale = Vector3.one;
        private float target;
        private float current;
        private bool initialized;

        public static void Attach(GameObject target, float liftY = 12f, float hoverScale = 1.035f)
        {
            if (target == null || !Application.isPlaying) return;
            UiCardHover hover = target.GetComponent<UiCardHover>() ?? target.AddComponent<UiCardHover>();
            hover.LiftY = liftY;
            hover.HoverScale = hoverScale;
        }

        private void EnsureInit()
        {
            if (initialized) return;
            rect = GetComponent<RectTransform>();
            if (rect != null) basePos = rect.anchoredPosition;
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
            initialized = true;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Application.isPlaying) return;
            EnsureInit();
            target = 1f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!Application.isPlaying) return;
            EnsureInit();
            target = 0f;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!initialized && target <= 0f) return;
            EnsureInit();
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(current - target) < 0.002f) current = target;
            if (rect != null) rect.anchoredPosition = basePos + new Vector2(0f, LiftY * current);
            transform.localScale = baseScale * Mathf.Lerp(1f, HoverScale, current);
        }
    }
}
