using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 城防扣血全屏四周赤红血晕告警 + 低城防（<=30%）心跳呼吸。
    // 纯 uGUI 四边羽化软渐变条，零 Shader 依赖、非射线拦截、仅 PlayMode 激活。
    public sealed class UiVignetteFlash : MonoBehaviour
    {
        private Image topEdge;
        private Image bottomEdge;
        private Image leftEdge;
        private Image rightEdge;
        private float flashAlpha;
        private bool lowHealth;
        private float pulseTime;

        public static UiVignetteFlash Attach(UiFactory ui, Transform parent)
        {
            if (ui == null || parent == null) return null;
            Transform existing = parent.Find("城防赤红血晕");
            if (existing != null)
            {
                UiVignetteFlash found = existing.GetComponent<UiVignetteFlash>();
                if (found != null) return found;
            }
            RectTransform holder = ui.Rect(parent, "城防赤红血晕", 0, 0, 1920, 1080);
            holder.anchorMin = Vector2.zero;
            holder.anchorMax = Vector2.one;
            holder.offsetMin = Vector2.zero;
            holder.offsetMax = Vector2.zero;

            Color red = new Color(0.78f, 0.08f, 0.06f, 0f);
            UiVignetteFlash comp = holder.gameObject.AddComponent<UiVignetteFlash>();
            comp.topEdge = CreateEdge(holder, "上血晕", 0, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -150f), Vector2.zero, red);
            comp.bottomEdge = CreateEdge(holder, "下血晕", 1, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 150f), red);
            comp.leftEdge = CreateEdge(holder, "左血晕", 2, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(190f, 0f), red);
            comp.rightEdge = CreateEdge(holder, "右血晕", 3, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-190f, 0f), Vector2.zero, red);
            holder.gameObject.SetActive(false);
            return comp;
        }

        private static Image CreateEdge(Transform parent, string name, int direction,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color tint)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = go.GetComponent<Image>();
            img.sprite = UiVisualEffects.GetLinearFadeSprite(direction);
            img.color = tint;
            img.preserveAspect = false;
            img.raycastTarget = false;
            return img;
        }

        public void Flash(float strength = 0.42f)
        {
            if (!Application.isPlaying) return;
            flashAlpha = Mathf.Max(flashAlpha, Mathf.Clamp01(strength));
            transform.SetAsLastSibling();
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            ApplyAlpha(flashAlpha);
        }

        public void SetLowHealth(bool isLow)
        {
            if (!Application.isPlaying) return;
            lowHealth = isLow;
            if (isLow && !gameObject.activeSelf)
            {
                transform.SetAsLastSibling();
                gameObject.SetActive(true);
            }
        }

        public void ResetState()
        {
            flashAlpha = 0f;
            lowHealth = false;
            pulseTime = 0f;
            ApplyAlpha(0f);
            gameObject.SetActive(false);
        }

        private void ApplyAlpha(float a)
        {
            if (topEdge != null) { Color c = topEdge.color; c.a = a; topEdge.color = c; }
            if (bottomEdge != null) { Color c = bottomEdge.color; c.a = a; bottomEdge.color = c; }
            if (leftEdge != null) { Color c = leftEdge.color; c.a = a; leftEdge.color = c; }
            if (rightEdge != null) { Color c = rightEdge.color; c.a = a; rightEdge.color = c; }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Mathf.Min(0.05f, Mathf.Max(0f, Time.unscaledDeltaTime));
            if (flashAlpha > 0f)
                flashAlpha = Mathf.Max(0f, flashAlpha - dt * (0.42f / 0.38f));

            float baseAlpha = 0f;
            if (lowHealth)
            {
                pulseTime += dt;
                baseAlpha = 0.11f + 0.05f * Mathf.Sin(pulseTime * 4.4f); // 0.06 ~ 0.16 柔和心跳呼吸
            }
            float finalAlpha = Mathf.Clamp01(Mathf.Max(flashAlpha, baseAlpha));
            ApplyAlpha(finalAlpha);
            if (finalAlpha <= 0.001f && !lowHealth)
                gameObject.SetActive(false);
        }
    }
}
