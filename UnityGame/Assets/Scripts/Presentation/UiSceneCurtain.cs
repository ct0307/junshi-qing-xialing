using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 全局淡墨页面转场幕布（仅 PlayMode 执行 alpha 0.72 → 0 的柔和掀开，EditMode 下完全透明）。
    public sealed class UiSceneCurtain : MonoBehaviour
    {
        private Image curtain;
        private float elapsed;
        private float duration = 0.22f;
        private float startAlpha = 0.72f;
        private bool active;

        public static UiSceneCurtain Attach(UiFactory ui, Transform canvasTransform)
        {
            if (ui == null || canvasTransform == null) return null;
            Transform existing = canvasTransform.Find("全局淡墨转场幕");
            if (existing != null)
            {
                UiSceneCurtain found = existing.GetComponent<UiSceneCurtain>();
                if (found != null) return found;
            }
            Image img = ui.Box(canvasTransform, "全局淡墨转场幕", 0, 0, 1, 1, new Color(0.03f, 0.08f, 0.08f, 0f), false);
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            UiSceneCurtain comp = img.gameObject.AddComponent<UiSceneCurtain>();
            comp.curtain = img;
            img.gameObject.SetActive(false);
            return comp;
        }

        public void Trigger(float fromAlpha = 0.72f, float fadeDuration = 0.22f)
        {
            if (!Application.isPlaying || curtain == null) return;
            transform.SetAsLastSibling();
            startAlpha = Mathf.Clamp01(fromAlpha);
            duration = Mathf.Max(0.05f, fadeDuration);
            elapsed = 0f;
            active = true;
            Color c = curtain.color;
            c.a = startAlpha;
            curtain.color = c;
            curtain.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!active || curtain == null || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Mathf.Max(0f, Time.unscaledDeltaTime));
            float t = Mathf.Clamp01(elapsed / duration);
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv; // EaseOutCubic
            Color c = curtain.color;
            c.a = Mathf.Lerp(startAlpha, 0f, eased);
            curtain.color = c;
            if (t >= 1f)
            {
                active = false;
                c.a = 0f;
                curtain.color = c;
                curtain.gameObject.SetActive(false);
            }
        }
    }
}
