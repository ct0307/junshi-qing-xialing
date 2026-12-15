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
}
