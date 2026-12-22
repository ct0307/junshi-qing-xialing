using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // Boss 登场 1.3s 电影级水墨立绘横幅（非阻塞、raycastTarget=false）。
    // 严格门控 Application.isPlaying：EditMode 验收直接跳过，绝不干扰截图与断言。
    public sealed class BattleBossBanner : MonoBehaviour
    {
        private RectTransform root;
        private RectTransform band;
        private RectTransform portraitHolder;
        private Image portrait;
        private Image aura;
        private Text titleText;
        private Text subText;
        private CanvasGroup group;
        private float elapsed;
        private bool active;
        private const float TotalDuration = 1.30f;

        public static BattleBossBanner Attach(UiFactory ui, Transform parent)
        {
            if (ui == null || parent == null) return null;
            Transform existing = parent.Find("Boss登场横幅");
            if (existing != null)
            {
                BattleBossBanner found = existing.GetComponent<BattleBossBanner>();
                if (found != null) return found;
            }
            RectTransform holder = ui.Rect(parent, "Boss登场横幅", 0, 0, 1920, 1080);
            CanvasGroup cg = holder.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            cg.alpha = 0f;

            // 中上部全宽水墨朱红金边横幅 (y=260, h=190)
            Image bandImg = ui.Box(holder, "横幅底", 0, 260, 1920, 190, new Color(.05f, .10f, .10f, .90f), false);
            bandImg.raycastTarget = false;
            StageBleed.Attach(bandImg, true);

            Sprite scrollSprite = ui.LoadSprite(UiSkin.BannerScrollTitle);
            if (scrollSprite != null)
            {
                Image scrollImg = ui.Box(bandImg.transform, "Boss卷轴横幅", 340, -18, 1240, 226, Color.white, false);
                scrollImg.sprite = scrollSprite;
                scrollImg.preserveAspect = false;
                scrollImg.raycastTarget = false;
            }

            // 上下朱红金边
            Image topLine = ui.Box(bandImg.transform, "上金边", 0, 0, 1920, 3, InkWash.Gold, false);
            topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.rectTransform.offsetMin = new Vector2(0f, -3f);
            topLine.rectTransform.offsetMax = Vector2.zero;

            Image botLine = ui.Box(bandImg.transform, "下朱红边", 0, 184, 1920, 6, BattlePalette.Danger, false);
            botLine.rectTransform.anchorMin = new Vector2(0f, 0f);
            botLine.rectTransform.anchorMax = new Vector2(1f, 0f);
            botLine.rectTransform.pivot = new Vector2(0.5f, 0f);
            botLine.rectTransform.offsetMin = Vector2.zero;
            botLine.rectTransform.offsetMax = new Vector2(0f, 6f);

            // 左侧赤红背光晕 + 260×260 破框 Boss 大立绘
            RectTransform pHolder = ui.Rect(holder, "Boss立绘滑台", 410, 215, 280, 280);
            Image auraImg = UiSkin.Icon(ui, pHolder, UiSkin.HeroAuraGlow, -30, -30, 340, new Color(.92f, .22f, .14f, .52f), "赤红背光");
            auraImg.raycastTarget = false;
            Image pImg = ui.Box(pHolder, "Boss大立绘", 10, 10, 260, 260, Color.white, false);
            pImg.preserveAspect = true;
            pImg.raycastTarget = false;

            // 右侧真毛笔赤金渐变大标题 + 威压副标
            Text title = AppTheme.Title(ui, holder, "敌将登场", 720, 282, 820, 92, 54, Color.white, TextAnchor.MiddleLeft);
            title.raycastTarget = false;
            BattleTypography.HeroTitle(title, 54, true);
            UiTextGradient.ApplyCrimson(title, true);

            Text sub = AppTheme.Label(ui, holder, "重兵压境，请军师严阵以待！", 724, 376, 800, 44, 26, InkWash.Gold, TextAnchor.MiddleLeft);
            sub.raycastTarget = false;
            Shadow subShadow = sub.gameObject.AddComponent<Shadow>();
            subShadow.effectColor = new Color(0f, 0f, 0f, .82f);
            subShadow.effectDistance = new Vector2(2f, -2f);

            BattleBossBanner banner = holder.gameObject.AddComponent<BattleBossBanner>();
            banner.root = holder;
            banner.band = bandImg.rectTransform;
            banner.portraitHolder = pHolder;
            banner.portrait = pImg;
            banner.aura = auraImg;
            banner.titleText = title;
            banner.subText = sub;
            banner.group = cg;
            holder.gameObject.SetActive(false);
            return banner;
        }

        public void Show(UiFactory ui, string bossName, string spriteId, string subtitle = "重兵压境，请军师严阵以待！")
        {
            if (!Application.isPlaying || root == null) return;
            transform.SetAsLastSibling();
            if (titleText != null)
            {
                titleText.text = string.IsNullOrEmpty(bossName) ? "敌将登场" : "敌将登场 · " + bossName;
                UiTextGradient.ApplyCrimson(titleText, true);
            }
            if (subText != null)
                subText.text = string.IsNullOrEmpty(subtitle) ? "重兵压境，请军师严阵以待！" : subtitle;
            if (portrait != null)
            {
                Sprite sp = ui != null && !string.IsNullOrEmpty(spriteId) ? ui.LoadSprite(spriteId) : null;
                portrait.sprite = sp;
                portrait.enabled = sp != null;
            }
            if (aura != null) aura.enabled = portrait != null && portrait.enabled;
            elapsed = 0f;
            active = true;
            group.alpha = 0f;
            root.gameObject.SetActive(true);
            ApplyPose(0f);
        }

        private void ApplyPose(float t)
        {
            // 0.18s 疾速切入 → 0.85s 缓推停留 → 0.27s 渐隐收尾
            float alpha;
            float portraitOffsetX;
            float bandScaleY;
            if (t < 0.18f)
            {
                float p = Mathf.Clamp01(t / 0.18f);
                float eased = 1f - (1f - p) * (1f - p) * (1f - p);
                alpha = eased;
                portraitOffsetX = Mathf.Lerp(-260f, 0f, eased);
                bandScaleY = Mathf.Lerp(0.15f, 1f, eased);
            }
            else if (t < 1.03f)
            {
                float p = (t - 0.18f) / 0.85f;
                alpha = 1f;
                portraitOffsetX = Mathf.Lerp(0f, 22f, p);
                bandScaleY = 1f;
            }
            else
            {
                float p = Mathf.Clamp01((t - 1.03f) / 0.27f);
                alpha = 1f - p * p;
                portraitOffsetX = Mathf.Lerp(22f, 80f, p);
                bandScaleY = Mathf.Lerp(1f, 0.72f, p);
            }
            group.alpha = alpha;
            if (band != null) band.localScale = new Vector3(1f, bandScaleY, 1f);
            if (portraitHolder != null) portraitHolder.anchoredPosition = new Vector2(410f + portraitOffsetX, -215f);
        }

        private void Update()
        {
            if (!active || !Application.isPlaying) return;
            elapsed += Mathf.Min(0.05f, Mathf.Max(0f, Time.unscaledDeltaTime));
            ApplyPose(elapsed);
            if (elapsed >= TotalDuration)
            {
                active = false;
                if (group != null) group.alpha = 0f;
                if (root != null) root.gameObject.SetActive(false);
            }
        }
    }
}
