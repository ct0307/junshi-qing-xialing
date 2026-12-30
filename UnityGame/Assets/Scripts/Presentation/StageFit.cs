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
        private RawImage leftBg, rightBg;
        private GameObject frame;
        private int version = -1;

        public static void Create(UiFactory ui, RectTransform parent, Texture wideTexture,
            float viewY, float viewH, GameObject frame)
        {
            RectTransform host = ui.Rect(parent, "沙盘两侧展开", 0, 0, 1920, 1080);
            BattleWideStage stage = host.gameObject.AddComponent<BattleWideStage>();
            stage.frame = frame;
            // 上下全高衬底让宽屏两翼山水自然延续到屏顶与屏底，再由柔和墨晕覆盖，消除黑带硬切。
            stage.leftBg = CreateWing(ui, host, "左翼全高衬底", wideTexture, 0f, 1080f);
            stage.rightBg = CreateWing(ui, host, "右翼全高衬底", wideTexture, 0f, 1080f);
            stage.leftWing = CreateWing(ui, host, "左翼边缘延展", wideTexture, viewY, 1080f * BattleLayout.ReliefGroundScale);
            stage.rightWing = CreateWing(ui, host, "右翼边缘延展", wideTexture, viewY, 1080f * BattleLayout.ReliefGroundScale);
            stage.Apply();
        }

        private static RawImage CreateWing(UiFactory ui, RectTransform host, string name, Texture texture, float y, float height)
        {
            var image = ui.Rect(host, name, 0, y, 0, height).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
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
            if (leftBg != null) leftBg.gameObject.SetActive(wide);
            if (rightBg != null) rightBg.gameObject.SetActive(wide);
            leftWing.gameObject.SetActive(wide);
            rightWing.gameObject.SetActive(wide);
            if (!wide) return;
            if (leftBg != null) Place(leftBg, MapLeft - sl, true);
            if (rightBg != null) Place(rightBg, sr - MapRight, false);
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

    // 宽屏两翼内侧软羽化：将单个 UI 四边形拆分为不透明区与线性透明渐变区，消除主图接缝硬边。
    public sealed class UiEdgeFeather : BaseMeshEffect
    {
        public bool FeatherRight;
        public float FeatherWidth = 32f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount != 4) return;
            UIVertex v0 = new UIVertex(), v1 = new UIVertex(), v2 = new UIVertex(), v3 = new UIVertex();
            vh.PopulateUIVertex(ref v0, 0);
            vh.PopulateUIVertex(ref v1, 1);
            vh.PopulateUIVertex(ref v2, 2);
            vh.PopulateUIVertex(ref v3, 3);
            float minX = Mathf.Min(Mathf.Min(v0.position.x, v1.position.x), Mathf.Min(v2.position.x, v3.position.x));
            float maxX = Mathf.Max(Mathf.Max(v0.position.x, v1.position.x), Mathf.Max(v2.position.x, v3.position.x));
            float width = maxX - minX;
            float fw = Mathf.Clamp(FeatherWidth, 0f, width * 0.45f);
            if (fw <= 0.5f || width <= 1f) return;

            UIVertex bl = v0, tl = v1, tr = v2, br = v3;
            float midY = (v0.position.y + v1.position.y + v2.position.y + v3.position.y) * 0.25f;
            float midX = (minX + maxX) * 0.5f;
            UIVertex[] all = { v0, v1, v2, v3 };
            for (int i = 0; i < 4; i++)
            {
                bool isLeft = all[i].position.x <= midX;
                bool isBottom = all[i].position.y <= midY;
                if (isLeft && isBottom) bl = all[i];
                else if (isLeft) tl = all[i];
                else if (isBottom) br = all[i];
                else tr = all[i];
            }

            float t = FeatherRight ? (width - fw) / width : fw / width;
            UIVertex mb = LerpVertex(bl, br, t);
            UIVertex mt = LerpVertex(tl, tr, t);

            if (FeatherRight)
            {
                br.color.a = 0;
                tr.color.a = 0;
            }
            else
            {
                bl.color.a = 0;
                tl.color.a = 0;
            }

            vh.Clear();
            AddQuad(vh, bl, tl, mt, mb);
            AddQuad(vh, mb, mt, tr, br);
        }

        private static UIVertex LerpVertex(UIVertex a, UIVertex b, float t)
        {
            UIVertex r = a;
            r.position = Vector3.Lerp(a.position, b.position, t);
            r.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            r.uv1 = Vector4.Lerp(a.uv1, b.uv1, t);
            r.color = Color32.Lerp(a.color, b.color, t);
            return r;
        }

        private static void AddQuad(VertexHelper vh, UIVertex bl, UIVertex tl, UIVertex tr, UIVertex br)
        {
            int start = vh.currentVertCount;
            vh.AddVert(bl);
            vh.AddVert(tl);
            vh.AddVert(tr);
            vh.AddVert(br);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
