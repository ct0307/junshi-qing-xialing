using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 纯 C# uGUI 垂直金属渐变组件（零 Shader 依赖，EditMode/PlayMode 均直接生效）。
    [AddComponentMenu("UI/Effects/UiTextGradient")]
    public sealed class UiTextGradient : BaseMeshEffect
    {
        public Color TopColor = new Color(1.00f, 0.965f, 0.839f, 1f);    // #FFF6D6 暖象牙金
        public Color BottomColor = new Color(0.831f, 0.608f, 0.243f, 1f); // #D49B3E 沉古铜金

        public static UiTextGradient ApplyGold(Text label, bool heavyOutline = true)
        {
            if (label == null) return null;
            // 克制清雅的象牙玉金微渐变，配柔和单层投影，不加硬黑描边。
            UiTextGradient g = Apply(label, UiFactory.Hex("FFFDF7"), UiFactory.Hex("E8D6AE"));
            ApplySoftShadow(label);
            return g;
        }

        public static UiTextGradient ApplyCrimson(Text label, bool heavyOutline = true)
        {
            if (label == null) return null;
            // 端庄暖宣纸玉白微渐变，确保深墨底上清爽易读。
            UiTextGradient g = Apply(label, UiFactory.Hex("FFF3EC"), UiFactory.Hex("E6B8A6"));
            ApplySoftShadow(label);
            return g;
        }

        public static UiTextGradient Apply(Text label, Color top, Color bottom)
        {
            if (label == null) return null;
            // BaseMeshEffect 与原顶点色相乘，先将 Text.color 设为白色以免颜色被二次压暗。
            label.color = Color.white;
            UiTextGradient grad = label.GetComponent<UiTextGradient>();
            if (grad == null) grad = label.gameObject.AddComponent<UiTextGradient>();
            grad.TopColor = top;
            grad.BottomColor = bottom;
            label.SetVerticesDirty();
            return grad;
        }

        private static void ApplySoftShadow(Text label)
        {
            Shadow shadow = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.03f, 0.02f, 0.01f, 0.72f);
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            int count = vh.currentVertCount;
            if (count <= 0) return;

            UIVertex vert = new UIVertex();
            vh.PopulateUIVertex(ref vert, 0);
            float minY = vert.position.y;
            float maxY = minY;
            for (int i = 1; i < count; i++)
            {
                vh.PopulateUIVertex(ref vert, i);
                float y = vert.position.y;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            float span = maxY - minY;
            if (span <= 0.0001f) span = 1f;

            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vert, i);
                float t = Mathf.Clamp01((vert.position.y - minY) / span);
                Color gradColor = Color.Lerp(BottomColor, TopColor, t);
                Color original = vert.color;
                vert.color = new Color(
                    original.r * gradColor.r,
                    original.g * gradColor.g,
                    original.b * gradColor.b,
                    original.a * gradColor.a);
                vh.SetUIVertex(vert, i);
            }
        }
    }

    // 共享 UI 视觉特效资源与材质缓存（零每实例材质分配，杜绝 GC 与 DrawCall 飙升）。
    public static class UiVisualEffects
    {
        private static Material sheenMaterial;
        private static bool sheenAttempted;
        private static Material hitFlashMaterial;
        private static bool hitFlashAttempted;
        private static Sprite softCircleSprite;
        private static Sprite softFadeDownSprite;
        private static Sprite softFadeUpSprite;
        private static Sprite softFadeRightSprite;
        private static Sprite softFadeLeftSprite;

        public static Material GetSheenMaterial()
        {
            if (!sheenAttempted)
            {
                sheenAttempted = true;
                Shader shader = Resources.Load<Shader>("Game/Shaders/UiSheen");
                if (shader != null && shader.isSupported)
                {
                    sheenMaterial = new Material(shader);
                    sheenMaterial.name = "Shared_UiSheen";
                    sheenMaterial.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return sheenMaterial;
        }

        public static Material GetHitFlashMaterial()
        {
            if (!hitFlashAttempted)
            {
                hitFlashAttempted = true;
                Shader shader = Resources.Load<Shader>("Game/Shaders/UiHitFlash");
                if (shader != null && shader.isSupported)
                {
                    hitFlashMaterial = new Material(shader);
                    hitFlashMaterial.name = "Shared_UiHitFlash";
                    hitFlashMaterial.hideFlags = HideFlags.HideAndDontSave;
                    hitFlashMaterial.SetFloat("_FlashAmount", 0.82f);
                    hitFlashMaterial.SetColor("_FlashColor", new Color(1f, 0.97f, 0.90f, 1f));
                }
            }
            return hitFlashMaterial;
        }

        // 仅在 PlayMode 挂接扫光材质，避免 EditMode 截图出现半截光带。
        public static void ApplySheen(Graphic target)
        {
            if (target == null || !Application.isPlaying) return;
            Material mat = GetSheenMaterial();
            if (mat != null) target.material = mat;
        }

        public static void ApplySheen(UiButton button)
        {
            if (button == null || button.Rect == null || !Application.isPlaying) return;
            Transform skin = button.Rect.Find("器物漆金面");
            Image target = skin != null ? skin.GetComponent<Image>() : button.Background;
            ApplySheen(target);
        }

        // 程序化径向柔圆 Sprite（青烟、浮尘、灯笼微晕复用，零贴图依赖）。
        public static Sprite SoftCircleSprite
        {
            get
            {
                if (softCircleSprite != null) return softCircleSprite;
                const int size = 64;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.hideFlags = HideFlags.HideAndDontSave;
                float center = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - center) / center;
                        float dy = (y - center) / center;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a); // smoothstep 柔和边缘
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply(false, true);
                softCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                softCircleSprite.hideFlags = HideFlags.HideAndDontSave;
                return softCircleSprite;
            }
        }

        // 四方向线性羽化渐变 Sprite（顶部到透明、底部到透明、左右边缘到透明）。
        public static Sprite GetLinearFadeSprite(int direction)
        {
            // 0=上实下透, 1=下实上透, 2=左实右透, 3=右实左透
            if (direction == 0 && softFadeDownSprite != null) return softFadeDownSprite;
            if (direction == 1 && softFadeUpSprite != null) return softFadeUpSprite;
            if (direction == 2 && softFadeRightSprite != null) return softFadeRightSprite;
            if (direction == 3 && softFadeLeftSprite != null) return softFadeLeftSprite;

            bool horizontal = direction >= 2;
            int w = horizontal ? 32 : 4;
            int h = horizontal ? 4 : 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float t;
                    if (direction == 0) t = (float)y / (h - 1);          // Unity UV y=0 为底，y=h-1 为顶 → 上实下透
                    else if (direction == 1) t = 1f - (float)y / (h - 1); // 下实上透
                    else if (direction == 2) t = 1f - (float)x / (w - 1); // 左实右透
                    else t = (float)x / (w - 1);                          // 右实左透
                    t = Mathf.Pow(Mathf.Clamp01(t), 1.65f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, t));
                }
            }
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            if (direction == 0) softFadeDownSprite = sp;
            else if (direction == 1) softFadeUpSprite = sp;
            else if (direction == 2) softFadeRightSprite = sp;
            else softFadeLeftSprite = sp;
            return sp;
        }
    }
}
