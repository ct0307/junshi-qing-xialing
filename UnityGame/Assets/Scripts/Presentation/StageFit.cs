using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 全面屏舞台适配：玩法区 1920×1080 始终居中不动，装饰与HUD按屏幕/安全区向两侧展开。
    // 以下组件均只修改自身 RectTransform，不拦截点击。

    // 横向（可选纵向）铺满整块物理屏幕，用于通栏底板与遮罩。要求父节点位于逻辑画布原点。
    public sealed class StageBleed : MonoBehaviour
    {
        public bool Vertical;
        private RectTransform rect;
        private int version = -1;

        public static void Attach(Graphic graphic, bool vertical)
        {
            if (graphic == null) return;
            StageBleed bleed = graphic.gameObject.GetComponent<StageBleed>() ?? graphic.gameObject.AddComponent<StageBleed>();
            bleed.Vertical = vertical;
            bleed.Apply();
        }

        public void Refresh() { Apply(); }

        private void OnEnable() { Apply(); }

        private void LateUpdate() { if (version != SafeAreaLayout.Version) Apply(); }

        private void Apply()
        {
            if (rect == null) rect = GetComponent<RectTransform>();
            if (rect == null) return;
            version = SafeAreaLayout.Version;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            float y = rect.anchoredPosition.y, height = rect.sizeDelta.y;
            if (Vertical) { y = -SafeAreaLayout.ScreenTop; height = SafeAreaLayout.ScreenBottom - SafeAreaLayout.ScreenTop; }
            rect.anchoredPosition = new Vector2(SafeAreaLayout.ScreenLeft, y);
            rect.sizeDelta = new Vector2(SafeAreaLayout.ScreenRight - SafeAreaLayout.ScreenLeft, height);
        }
    }

    // 把一组HUD控件整体贴向左/右安全区边缘（容器本身位于逻辑画布原点，大小1920×1080）。
    public sealed class StageShift : MonoBehaviour
    {
        public bool Left;
        private RectTransform rect;
        private int version = -1;

        public static StageShift Create(UiFactory ui, RectTransform parent, string name, bool left)
        {
            RectTransform container = ui.Rect(parent, name, 0, 0, 1920, 1080);
            StageShift shift = container.gameObject.AddComponent<StageShift>();
            shift.Left = left;
            shift.Apply();
            return shift;
        }

        public void Refresh() { Apply(); }

        private void OnEnable() { Apply(); }

        private void LateUpdate() { if (version != SafeAreaLayout.Version) Apply(); }

        private void Apply()
        {
            if (rect == null) rect = GetComponent<RectTransform>();
            if (rect == null) return;
            version = SafeAreaLayout.Version;
            float x = Left ? Mathf.Min(0f, SafeAreaLayout.SafeLeft) : Mathf.Max(0f, SafeAreaLayout.SafeRight - 1920f);
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }
    }

    // _wide 只保存两翼，贴图从左到右依次为原图右沿、连续扩绘景物、原图左沿。
    // 固定两处接缝，屏幕从两端取景。单侧挖孔只改变各自露出的宽度。
    public sealed class BattleWideStage : MonoBehaviour
    {
        public const float MapLeft = 32f, MapRight = 1888f;
        private RawImage leftWing, rightWing;
        private GameObject frame;
        private GameObject[] lines;
        private int version = -1;

        public static void Create(UiFactory ui, RectTransform parent, Texture wideTexture,
            float viewY, float viewH, GameObject frame)
        {
            RectTransform host = ui.Rect(parent, "沙盘两侧展开", 0, 0, 1920, 1080);
            BattleWideStage stage = host.gameObject.AddComponent<BattleWideStage>();
            stage.frame = frame;
            stage.leftWing = CreateWing(ui, host, "左翼边缘延展", wideTexture, viewY);
            stage.rightWing = CreateWing(ui, host, "右翼边缘延展", wideTexture, viewY);
            stage.lines = new[]
            {
                CreateLine(ui, host, "沙盘上缘铜线", viewY - 3f),
                CreateLine(ui, host, "沙盘下缘铜线", viewY + viewH)
            };
            stage.Apply();
        }

        private static RawImage CreateWing(UiFactory ui, RectTransform host, string name, Texture texture, float y)
        {
            var image = ui.Rect(host, name, 0, y, 0, 1080f * BattleLayout.ReliefGroundScale).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static GameObject CreateLine(UiFactory ui, RectTransform host, string name, float y)
        {
            Image line = ui.Box(host, name, 0, y, 1920, 3, BattlePalette.Copper, false);
            line.raycastTarget = false;
            StageBleed.Attach(line, false);
            return line.gameObject;
        }

        public void Refresh() { Apply(); }

        private void OnEnable() { Apply(); }

        private void LateUpdate() { if (version != SafeAreaLayout.Version) Apply(); }

        private void Apply()
        {
            if (leftWing == null) return;
            version = SafeAreaLayout.Version;
            float sl = SafeAreaLayout.ScreenLeft, sr = SafeAreaLayout.ScreenRight;
            bool wide = sl < -1f || sr > 1921f;
            frame.SetActive(!wide);
            foreach (GameObject line in lines) line.SetActive(wide);
            leftWing.gameObject.SetActive(wide);
            rightWing.gameObject.SetActive(wide);
            if (!wide) return;
            Place(leftWing, MapLeft - sl, true);
            Place(rightWing, sr - MapRight, false);
        }

        private static void Place(RawImage wing, float visibleWidth, bool left)
        {
            // 常规宽屏各取半幅，超宽屏继续向贴图内部取景，保持与原地图等比例。
            float atlasWidth = wing.texture.width;
            float width = Mathf.Max(atlasWidth * .5f, visibleWidth);
            float span = Mathf.Min(width / atlasWidth, 1f - MapLeft / atlasWidth);
            wing.uvRect = new Rect(left ? 1f - span : 0f, 0, span, 1);
            RectTransform rect = wing.rectTransform;
            rect.anchoredPosition = new Vector2(left ? MapLeft - width : MapRight, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        }
    }
}
