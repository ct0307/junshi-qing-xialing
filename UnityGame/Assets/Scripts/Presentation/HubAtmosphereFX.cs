using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 帅帐全程序化活态氛围层：灯笼烛火、香炉青烟、桥灯水光和看板武将呼吸。
    // 严格门控 Application.isPlaying：EditMode 下隐藏瞬态粒子并保持完全静态，不干扰任何自动化截图。
    public sealed class HubAtmosphereFX : MonoBehaviour
    {
        private Image leftLantern;
        private Image rightLantern;
        private SmokeWisp[] wisps;
        private DustMote[] motes;
        private Image[] reflections;
        private RectTransform heroBreather;
        private Vector3 heroBaseScale = Vector3.one;
        private Quaternion heroBaseRot = Quaternion.identity;
        private float time;
        private bool initialized;

        private struct SmokeWisp
        {
            public Image Image;
            public float Phase;
            public float Life;
            public float SwayAmp;
            public float SwayFreq;
            public float BaseX;
            public float BaseY;
        }

        private struct DustMote
        {
            public Image Image;
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public float Phase;
            public float Freq;
            public float Size;
        }

        public static HubAtmosphereFX Attach(UiFactory ui, Transform sceneRoot, RectTransform heroBreatherTarget)
        {
            if (ui == null || sceneRoot == null) return null;
            HubAtmosphereFX fx = sceneRoot.GetComponent<HubAtmosphereFX>();
            if (fx == null) fx = sceneRoot.gameObject.AddComponent<HubAtmosphereFX>();
            fx.Build(ui, sceneRoot, heroBreatherTarget);
            return fx;
        }

        public void SetHeroBreather(RectTransform target)
        {
            heroBreather = target;
            if (heroBreather != null)
            {
                heroBaseScale = heroBreather.localScale;
                if (heroBaseScale.sqrMagnitude < 0.001f) heroBaseScale = Vector3.one;
                heroBaseRot = heroBreather.localRotation;
            }
        }

        private void Build(UiFactory ui, Transform sceneRoot, RectTransform heroBreatherTarget)
        {
            if (initialized)
            {
                SetHeroBreather(heroBreatherTarget);
                return;
            }
            initialized = true;
            SetHeroBreather(heroBreatherTarget);

            Transform oldLayer = sceneRoot.Find("帅帐活态氛围");
            if (oldLayer != null) DestroyImmediate(oldLayer.gameObject);

            RectTransform layer = ui.Rect(sceneRoot, "帅帐活态氛围", 0, 0, 1920, 1080);
            // 位于全景图之上、看板人物之前或之后都不遮挡点击（全非射线拦截）
            int bgIndex = 0;
            Transform bg = sceneRoot.Find("帅帐全景图");
            if (bg != null) bgIndex = bg.GetSiblingIndex() + 1;
            layer.SetSiblingIndex(bgIndex);

            Sprite glowSprite = ui.LoadSprite(UiSkin.HeroAuraGlow) ?? UiVisualEffects.SoftCircleSprite;
            Sprite softCircle = UiVisualEffects.SoftCircleSprite;

            // 1. 檐下梅灯与右侧格灯。坐标按帅帐原画的 1920 × 1080 舞台换算。
            Color lanternColor = UiFactory.Hex("FFAE42");
            lanternColor.a = 0f;
            leftLantern = CreateFxImage(ui, layer, "左灯笼暖光", glowSprite, 358f, 183f, 334f, 334f, lanternColor);
            rightLantern = CreateFxImage(ui, layer, "右灯笼暖光", glowSprite, 1874f, 650f, 202f, 202f, lanternColor);

            // 2. 左侧香炉上方叠一层淡烟
            const float censerX = 102f, censerY = 662f;
            wisps = new SmokeWisp[7];
            for (int i = 0; i < wisps.Length; i++)
            {
                Color c = new Color(0.84f, 0.90f, 0.89f, 0f);
                Image img = CreateFxImage(ui, layer, "香炉青烟_" + i, softCircle, censerX, censerY, 24f, 24f, c);
                wisps[i] = new SmokeWisp
                {
                    Image = img,
                    Phase = i / (float)wisps.Length,
                    Life = 4.2f + (i % 3) * 0.65f,
                    SwayAmp = 12f + (i % 3) * 3.5f,
                    SwayFreq = 1.6f + (i % 4) * 0.25f,
                    BaseX = censerX + ((i % 3) - 1) * 5f,
                    BaseY = censerY
                };
            }

            // 3. 将原有的 20 枚微光分给水面和檐下。桥灯的倒影只在原画的亮部明灭。
            Vector2[] ripples = {
                new Vector2(736, 565), new Vector2(738, 579), new Vector2(728, 602),
                new Vector2(927, 531), new Vector2(918, 547), new Vector2(943, 565),
                new Vector2(923, 576), new Vector2(934, 606), new Vector2(915, 654),
                new Vector2(998, 518), new Vector2(1002, 533), new Vector2(1003, 562)
            };
            reflections = new Image[ripples.Length];
            for (int i = 0; i < ripples.Length; i++)
            {
                var shine = CreateFxImage(ui, layer, "桥灯水光_" + i, softCircle, ripples[i].x, ripples[i].y,
                    22f + 6f * (i % 4), 5f, lanternColor);
                shine.preserveAspect = false;
                reflections[i] = shine;
            }
            motes = new DustMote[8];
            System.Random rng = new System.Random(20261220);
            for (int i = 0; i < motes.Length; i++)
            {
                float sz = 3f + (float)rng.NextDouble() * 3.5f;
                float x = (float)rng.NextDouble() * 540f;
                float y = 180f + (float)rng.NextDouble() * 530f;
                Color c = UiFactory.Hex("FFE29A");
                c.a = 0f;
                Image img = CreateFxImage(ui, layer, "浮游金尘_" + i, softCircle, x, y, sz, sz, c);
                motes[i] = new DustMote
                {
                    Image = img,
                    X = x,
                    Y = y,
                    Vx = 8f + (float)rng.NextDouble() * 14f,
                    Vy = -(7f + (float)rng.NextDouble() * 13f),
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    Freq = 1.2f + (float)rng.NextDouble() * 2.1f,
                    Size = sz
                };
            }

            layer.gameObject.SetActive(Application.isPlaying);
        }

        private static Image CreateFxImage(UiFactory ui, Transform parent, string name, Sprite sprite,
            float centerX, float centerY, float w, float h, Color color)
        {
            Image img = ui.Box(parent, name, 0, 0, w, h, color, false);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerX, -centerY);
            return img;
        }

        private void Update()
        {
            if (!initialized || !Application.isPlaying) return;
            float dt = Mathf.Min(0.05f, Mathf.Max(0f, Time.unscaledDeltaTime));
            time += dt;

            // 灯笼双频率烛火摇曳
            if (leftLantern != null)
            {
                float a = Mathf.Clamp(0.115f + 0.035f * Mathf.Sin(time * 2.7f) + 0.03f * Mathf.Sin(time * 6.3f), 0.08f, 0.30f);
                Color c = leftLantern.color;
                c.a = a;
                leftLantern.color = c;
                float s = 1f + 0.04f * Mathf.Sin(time * 3.1f);
                leftLantern.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (rightLantern != null)
            {
                float a = Mathf.Clamp(0.12f + 0.04f * Mathf.Sin(time * 2.4f + 1.3f) + 0.03f * Mathf.Sin(time * 5.9f + 0.7f), 0.08f, 0.30f);
                Color c = rightLantern.color;
                c.a = a;
                rightLantern.color = c;
                float s = 1f + 0.04f * Mathf.Sin(time * 2.9f + 1.1f);
                rightLantern.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            // 香炉青烟循环上升
            if (wisps != null)
            {
                for (int i = 0; i < wisps.Length; i++)
                {
                    SmokeWisp w = wisps[i];
                    if (w.Image == null) continue;
                    w.Phase = (w.Phase + dt / w.Life) % 1f;
                    float p = w.Phase;
                    float size = Mathf.Lerp(22f, 78f, p);
                    float y = w.BaseY - p * 175f;
                    float x = w.BaseX + Mathf.Sin(p * Mathf.PI * 2f * w.SwayFreq + i * 1.1f) * w.SwayAmp * (0.3f + 0.7f * p);
                    float fadeIn = Mathf.Clamp01(p / 0.22f);
                    float fadeOut = Mathf.Clamp01((1f - p) / 0.35f);
                    Color c = w.Image.color;
                    c.a = 0.085f * fadeIn * fadeOut;
                    w.Image.color = c;
                    w.Image.rectTransform.sizeDelta = new Vector2(size, size);
                    w.Image.rectTransform.anchoredPosition = new Vector2(x, -y);
                    wisps[i] = w;
                }
            }

            for (int i = 0; i < reflections.Length; i++)
            {
                Image shine = reflections[i];
                float crest = .5f + .5f * Mathf.Sin(time * (2.3f + .45f * (i % 5)) + i * 2.14f);
                shine.color = new Color(1f, .85f, .5f, .42f * crest * crest);
                shine.rectTransform.localScale = new Vector3(.48f + .7f * crest, 1f, 1f);
            }

            // 空气浮游金尘
            if (motes != null)
            {
                for (int i = 0; i < motes.Length; i++)
                {
                    DustMote m = motes[i];
                    if (m.Image == null) continue;
                    m.X += m.Vx * dt;
                    m.Y += m.Vy * dt;
                    if (m.X > 614f) m.X = -20f;
                    if (m.Y < 40f) m.Y = 746f;
                    float twinkle = 0.5f + 0.5f * Mathf.Sin(time * m.Freq + m.Phase);
                    Color c = m.Image.color;
                    c.a = .25f * twinkle * Mathf.Clamp01((m.Y - 40) / 65) * Mathf.Clamp01((746 - m.Y) / 65) * Mathf.Clamp01((614 - m.X) / 80);
                    m.Image.color = c;
                    m.Image.rectTransform.anchoredPosition = new Vector2(m.X, -m.Y);
                    motes[i] = m;
                }
            }

            // 看板名将以脚底为轴呼吸（周期约 3.4s，与外层 UiButtonJuice 互不冲突）
            if (heroBreather != null)
            {
                float wave = Mathf.Sin(time * (Mathf.PI * 2f / 3.4f));
                float scaleY = 1f + 0.008f + 0.008f * wave; // 1.000 ~ 1.016
                float rotZ = 0.5f * Mathf.Sin(time * (Mathf.PI * 2f / 4.6f)); // -0.5° ~ +0.5°
                heroBreather.localScale = new Vector3(heroBaseScale.x, heroBaseScale.y * scaleY, heroBaseScale.z);
                heroBreather.localRotation = heroBaseRot * Quaternion.Euler(0f, 0f, rotZ);
            }
        }
    }
}
