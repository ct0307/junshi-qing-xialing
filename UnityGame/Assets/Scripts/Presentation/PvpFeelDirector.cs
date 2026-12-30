using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 沙盘会战商业级打击感与事件演出导演：
    // 遵守《归津美术基准》：单主峰横幅不遮挡顶/底栏、对象池零战斗 GC、原生支持「减闪模式」。
    public sealed class PvpFeelDirector : IDisposable
    {
        private const string ReducedFlashPrefKey = "Junshi_PvpReducedFlash";
        private const int PoolSize = 40;

        public static bool SuppressPersistence;
        private static bool reducedFlashLoaded;
        private static bool reducedFlashCached;

        public static bool ReducedFlash
        {
            get
            {
                if (!reducedFlashLoaded)
                {
                    reducedFlashLoaded = true;
                    reducedFlashCached = !SuppressPersistence && PlayerPrefs.GetInt(ReducedFlashPrefKey, 0) == 1;
                }
                return reducedFlashCached;
            }
            set
            {
                reducedFlashLoaded = true;
                reducedFlashCached = value;
                if (!SuppressPersistence)
                {
                    PlayerPrefs.SetInt(ReducedFlashPrefKey, value ? 1 : 0);
                    PlayerPrefs.Save();
                }
            }
        }

        private sealed class PooledFx
        {
            public Image Graphic;
            public RectTransform Rect;
            public bool Active;
            public float BornAt;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public float BaseAlpha;
            public float SpinSpeed;
            public bool Pulse;
            public bool RiseVertical;
            public Vector2 Anchor;
        }

        private readonly UiFactory ui;
        private readonly RectTransform fieldRoot;
        private readonly RectTransform vfxLayer;
        private readonly RectTransform overlayRoot;
        private readonly PvpGuijinArt art;
        private readonly Sprite auraGlowSprite;
        private readonly PooledFx[] pool = new PooledFx[PoolSize];

        private float clock;
        private float shakeMagnitude;
        private float shakeUntil;
        private float shakeDuration;

        private Image alertEdgeGlow;
        private float alertEdgeUntil = -10f;

        private RectTransform bannerRoot;
        private Image bannerPortrait;
        private Text bannerTitle;
        private Text bannerSub;
        private Image bannerAccent;
        private float bannerBornAt = -10f;
        private const float BannerDuration = 2.1f;

        public bool BannerVisible { get { return bannerRoot != null && bannerRoot.gameObject.activeSelf; } }

        public PvpFeelDirector(UiFactory ui, RectTransform fieldRoot, RectTransform vfxLayer, RectTransform overlayRoot, PvpGuijinArt art)
        {
            this.ui = ui;
            this.fieldRoot = fieldRoot;
            this.vfxLayer = vfxLayer;
            this.overlayRoot = overlayRoot;
            this.art = art;
            auraGlowSprite = ui != null ? ui.LoadSprite(UiSkin.HeroAuraGlow) : null;

            BuildPool();
            BuildAlertEdgeGlow();
            BuildHighlightBanner();
        }

        private void BuildPool()
        {
            if (ui == null || vfxLayer == null) return;
            for (int i = 0; i < PoolSize; i++)
            {
                Image img = ui.Box(vfxLayer, "会战特效池_" + i, 0, 0, 64, 64, Color.white, false);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.raycastTarget = false;
                img.gameObject.SetActive(false);
                pool[i] = new PooledFx { Graphic = img, Rect = img.rectTransform };
            }
        }

        private void BuildAlertEdgeGlow()
        {
            if (ui == null || overlayRoot == null) return;
            alertEdgeGlow = ui.Picture(overlayRoot, UiSkin.HeroAuraGlow, 960, 480, 1800, 900);
            alertEdgeGlow.name = "PvP_危急红晕";
            alertEdgeGlow.color = new Color(0.95f, 0.20f, 0.14f, 0f);
            alertEdgeGlow.raycastTarget = false;
            alertEdgeGlow.gameObject.SetActive(false);
        }

        private void BuildHighlightBanner()
        {
            if (ui == null || overlayRoot == null) return;
            bannerRoot = ui.Rect(overlayRoot, "PvP_高光单轨横幅", 620, 114, 680, 72);
            Image bg = ui.Box(bannerRoot, "横幅墨底", 0, 0, 680, 72, new Color(0.05f, 0.10f, 0.14f, 0.94f), true);
            ui.Border(bg, UiFactory.Hex("D9A84E"), 2f);
            bannerAccent = ui.Box(bannerRoot, "横幅饰带", 0, 0, 10, 72, UiFactory.Hex("C93D2E"), false);

            Image frame = ui.Box(bannerRoot, "横幅像框", 20, 8, 56, 56, new Color(0.08f, 0.16f, 0.21f, 1f), true);
            ui.Border(frame, UiFactory.Hex("E8C06A"), 1.5f);
            bannerPortrait = ui.Box(frame.transform, "横幅肖像", 2, 2, 52, 52, Color.white, false);
            bannerPortrait.preserveAspect = true;

            bannerTitle = AppTheme.Title(ui, bannerRoot, "", 90, 6, 570, 34, 24, UiFactory.Hex("FFE296"), TextAnchor.MiddleLeft);
            bannerSub = AppTheme.Label(ui, bannerRoot, "", 90, 40, 570, 24, 16, InkWash.Silk, TextAnchor.MiddleLeft);
            bannerRoot.gameObject.SetActive(false);
        }

        public void Reset()
        {
            shakeMagnitude = 0f;
            shakeUntil = 0f;
            shakeDuration = 0f;
            if (fieldRoot != null) fieldRoot.anchoredPosition = Vector2.zero;

            alertEdgeUntil = -10f;
            if (alertEdgeGlow != null) alertEdgeGlow.gameObject.SetActive(false);

            bannerBornAt = -10f;
            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);

            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                pool[i].Active = false;
                if (pool[i].Graphic != null) pool[i].Graphic.gameObject.SetActive(false);
            }
        }

        public void TriggerShake(float magnitudePx, float durationSeconds)
        {
            if (ReducedFlash || fieldRoot == null) return;
            if (magnitudePx >= shakeMagnitude || clock >= shakeUntil)
            {
                shakeMagnitude = Mathf.Clamp(magnitudePx, 0f, 9f);
                shakeDuration = Mathf.Max(0.08f, durationSeconds);
                shakeUntil = clock + shakeDuration;
            }
        }

        public void ShowBanner(string title, string sub, Color accent, string heroId = null)
        {
            if (bannerRoot == null) return;
            bannerTitle.text = title ?? "";
            bannerSub.text = sub ?? "";
            bannerAccent.color = accent;
            Sprite face = (!string.IsNullOrEmpty(heroId) && art != null) ? art.GetHeroFace(heroId) : null;
            if (face == null && art != null) face = art.GetArtifact("war_drum");
            bannerPortrait.sprite = face;
            bannerPortrait.color = face != null ? Color.white : new Color(0.28f, 0.22f, 0.16f, 1f);
            bannerBornAt = clock;
            bannerRoot.SetAsLastSibling();
            bannerRoot.gameObject.SetActive(true);
        }

        public void OnVisibleEvent(CampaignEventDto ev, CampaignSide localSide)
        {
            if (ev == null || string.IsNullOrEmpty(ev.Kind)) return;
            float flashMul = ReducedFlash ? 0.45f : 1.0f;

            switch (ev.Kind)
            {
                case "duel_start":
                    TriggerShake(4.0f, 0.14f);
                    SpawnPooled(art != null ? art.GetSpark(ev.HeroId) : auraGlowSprite, ev.Position, 110f, 110f,
                        new Color(1f, 0.80f, 0.34f, 0.88f * flashMul), 0.45f, 0.5f, 1.35f, 30f, false, false);
                    ShowBanner(ev.Text, "近战正面接战 · 胜者全军扬威 6 秒", UiFactory.Hex("E8B84A"), ev.HeroId);
                    break;

                case "duel_win":
                    TriggerShake(5.5f, 0.18f);
                    SpawnPooled(auraGlowSprite, ev.Position, 175f, 175f,
                        new Color(1f, 0.86f, 0.38f, 0.72f * flashMul), 0.65f, 0.5f, 1.38f, 0f, false, true);
                    ShowBanner(ev.Text, "全军士气 +20 · 移速 +15%", UiFactory.Hex("6DE3AA"), ev.HeroId);
                    break;

                case "ambush_auto":
                case "ambush_manual":
                    TriggerShake(5.0f, 0.16f);
                    SpawnPooled(auraGlowSprite, ev.Position, 195f, 195f,
                        new Color(0.28f, 0.90f, 0.80f, 0.72f * flashMul), 0.55f, 0.45f, 1.40f, 35f, false, false);
                    if (ev.Amount > 0f)
                        ShowBanner(ev.Text, ev.Kind == "ambush_auto" ? "断后奇袭 1.75× · 夹击锁退" : "先手暴起 1.35× · 240px 必杀斥候",
                            UiFactory.Hex("45E5D0"), ev.HeroId);
                    break;

                case "ambush_spotted":
                case "decoy_exposed":
                    SpawnPooled(auraGlowSprite, ev.Position, 155f, 155f,
                        new Color(0.54f, 0.94f, 0.92f, 0.68f * flashMul), 0.50f, 0.4f, 1.35f, -35f, false, false);
                    ShowBanner(ev.Text, ev.Kind == "decoy_exposed" ? "虚旗溃散，切勿误判兵力" : "失去奇袭并扣士气 -10",
                        UiFactory.Hex("5CC9C2"), ev.HeroId);
                    break;

                case "supply_cut":
                    if (ev.Side == localSide) TriggerCrimsonAlert();
                    SpawnPooled(auraGlowSprite, ev.Position, 190f, 190f,
                        new Color(0.95f, 0.25f, 0.18f, 0.66f * flashMul), 0.80f, 0.65f, 1.25f, 0f, true, false);
                    ShowBanner(ev.Text, "要隘停产粮草 · 断粮部队每秒 -4 士气", UiFactory.Hex("E84D3D"));
                    break;

                case "convoy_raided":
                    if (ev.Side != localSide) TriggerCrimsonAlert();
                    TriggerShake(4.8f, 0.16f);
                    SpawnPooled(auraGlowSprite, ev.Position, 170f, 170f,
                        new Color(1f, 0.45f, 0.20f, 0.72f * flashMul), 0.65f, 0.5f, 1.32f, 0f, false, false);
                    ShowBanner(ev.Text, "劫粮方 +65 粮草 · 被劫方全军军心 -25", UiFactory.Hex("F26A3E"));
                    break;

                case "outpost_captured":
                    SpawnPooled(auraGlowSprite, ev.Position, 200f, 200f,
                        ev.Side == localSide ? new Color(0.45f, 0.92f, 0.70f, 0.64f * flashMul) : new Color(0.95f, 0.36f, 0.28f, 0.64f * flashMul),
                        0.70f, 0.5f, 1.35f, 0f, false, true);
                    ShowBanner(ev.Text, "控制要隘可延伸粮道并持续压制敌方军心",
                        ev.Side == localSide ? UiFactory.Hex("6DE3AA") : UiFactory.Hex("E86A5A"));
                    break;

                case "stratagem_cast":
                    {
                        float r = ev.Amount > 40f ? ev.Amount : 190f;
                        bool isMist = ev.HeroId == "camp_eight_mist";
                        bool isRally = ev.HeroId == "camp_forced_rally";
                        TriggerShake(isMist || isRally ? 5.2f : 7.5f, 0.24f);
                        if (isMist)
                        {
                            SpawnPooled(auraGlowSprite, ev.Position, r * 1.9f, r * 1.55f,
                                new Color(0.22f, 0.76f, 0.84f, 0.42f * flashMul), 2.5f, 0.85f, 1.08f, -18f, true, false);
                        }
                        else if (isRally)
                        {
                            SpawnPooled(auraGlowSprite, ev.Position, r * 1.8f, r * 1.45f,
                                new Color(1f, 0.82f, 0.32f, 0.48f * flashMul), 1.8f, 0.65f, 1.24f, 0f, false, false);
                        }
                        else
                        {
                            Sprite fire = art != null ? art.FireSpirit : auraGlowSprite;
                            SpawnPooled(fire, ev.Position, r * 1.35f, r * 1.35f,
                                new Color(1f, 0.52f, 0.14f, 0.68f * flashMul), 2.8f, 0.85f, 1.08f, 22f, true, false);
                        }
                        ShowBanner(ev.Text, isMist ? "减速敌军 · 隐形解夹击 · 驱散增益" : (isRally ? "士气 +25 · 移速 +35% · 攻速 +25%" : "灼烧敌军 · 封锁路段与粮道"),
                            isMist ? UiFactory.Hex("68D8E6") : (isRally ? UiFactory.Hex("FFE28A") : UiFactory.Hex("FF743B")));
                    }
                    break;
            }
        }

        private void TriggerCrimsonAlert()
        {
            if (ReducedFlash || alertEdgeGlow == null) return;
            alertEdgeUntil = clock + 0.45f;
            alertEdgeGlow.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            clock += Mathf.Max(0f, dt);

            if (fieldRoot != null)
            {
                if (!ReducedFlash && clock < shakeUntil && shakeDuration > 0.001f)
                {
                    float remain = Mathf.Clamp01((shakeUntil - clock) / shakeDuration);
                    float amp = shakeMagnitude * remain;
                    fieldRoot.anchoredPosition = new Vector2(Mathf.Sin(clock * 67f) * amp, Mathf.Cos(clock * 83f) * amp * 0.72f);
                }
                else if (fieldRoot.anchoredPosition != Vector2.zero)
                {
                    fieldRoot.anchoredPosition = Vector2.zero;
                    shakeMagnitude = 0f;
                }
            }

            if (alertEdgeGlow != null && alertEdgeGlow.gameObject.activeSelf)
            {
                if (ReducedFlash || clock >= alertEdgeUntil) alertEdgeGlow.gameObject.SetActive(false);
                else alertEdgeGlow.color = new Color(0.95f, 0.20f, 0.14f, 0.24f * Mathf.Clamp01((alertEdgeUntil - clock) / 0.45f));
            }

            if (bannerRoot != null && bannerRoot.gameObject.activeSelf)
            {
                float age = clock - bannerBornAt;
                if (age >= BannerDuration) bannerRoot.gameObject.SetActive(false);
                else
                {
                    float slide = age < 0.18f ? Mathf.SmoothStep(-20f, 0f, age / 0.18f)
                        : (age > BannerDuration - 0.28f ? Mathf.SmoothStep(0f, -18f, (age - (BannerDuration - 0.28f)) / 0.28f) : 0f);
                    UiFactory.Move(bannerRoot, 620f, 114f + slide);
                }
            }

            for (int i = 0; i < pool.Length; i++)
            {
                PooledFx fx = pool[i];
                if (fx == null || !fx.Active) continue;
                float t = (clock - fx.BornAt) / Mathf.Max(0.01f, fx.Duration);
                if (t >= 1f)
                {
                    fx.Active = false;
                    fx.Graphic.gameObject.SetActive(false);
                    continue;
                }
                float s = fx.Pulse
                    ? Mathf.Lerp(fx.StartScale, fx.EndScale, 0.5f + 0.5f * Mathf.Sin(clock * 6.8f + i))
                    : Mathf.Lerp(fx.StartScale, fx.EndScale, t);
                fx.Rect.localScale = new Vector3(s, s, 1f);
                if (Mathf.Abs(fx.SpinSpeed) > 0.1f)
                    fx.Rect.localRotation = Quaternion.Euler(0f, 0f, fx.SpinSpeed * (clock - fx.BornAt));
                if (fx.RiseVertical)
                    UiFactory.Move(fx.Rect, fx.Anchor.x, fx.Anchor.y - 24f * t);

                Color c = fx.Graphic.color;
                float fade = fx.Pulse
                    ? (t > 0.78f ? Mathf.Clamp01((1f - t) / 0.22f) : 1f)
                    : Mathf.Clamp01(1f - t);
                c.a = fx.BaseAlpha * fade;
                fx.Graphic.color = c;
            }
        }

        private void SpawnPooled(Sprite sprite, Point2 pos, float w, float h, Color color, float duration,
            float startScale, float endScale, float spinSpeed, bool pulse, bool riseVertical)
        {
            PooledFx slot = null;
            float oldestAge = -1f;
            for (int i = 0; i < pool.Length; i++)
            {
                PooledFx cand = pool[i];
                if (cand == null || cand.Graphic == null) continue;
                if (!cand.Active) { slot = cand; break; }
                float age = clock - cand.BornAt;
                if (age > oldestAge) { oldestAge = age; slot = cand; }
            }
            if (slot == null) return;

            slot.Active = true;
            slot.BornAt = clock;
            slot.Duration = Mathf.Max(0.05f, duration);
            slot.StartScale = startScale;
            slot.EndScale = endScale;
            slot.BaseAlpha = color.a;
            slot.SpinSpeed = spinSpeed;
            slot.Pulse = pulse;
            slot.RiseVertical = riseVertical;
            slot.Anchor = new Vector2(pos.X, pos.Y);

            slot.Graphic.sprite = sprite;
            slot.Graphic.preserveAspect = sprite != null;
            slot.Graphic.color = color;
            slot.Rect.sizeDelta = new Vector2(w, h);
            UiFactory.Move(slot.Rect, pos.X, pos.Y);
            slot.Rect.localScale = new Vector3(startScale, startScale, 1f);
            slot.Rect.localRotation = Quaternion.identity;
            slot.Graphic.gameObject.SetActive(true);
        }

        public void Dispose()
        {
            Reset();
        }
    }
}
