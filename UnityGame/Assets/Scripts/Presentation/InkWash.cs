using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 墨色只在画面边缘加深，战场中间保持原色。渐变不参与射线检测。
    public sealed class InkWash : BaseMeshEffect
    {
        public static readonly Color Ink = UiFactory.Hex("102B2B");
        public static readonly Color Silk = UiFactory.Hex("FFF4D3");
        public static readonly Color Gold = UiFactory.Hex("EACA86");
        public static readonly Color Jade = UiFactory.Hex("91E1C6");
        public static readonly Color Alert = UiFactory.Hex("FF9973");
        public static readonly Color Glass = new Color(.04f,.13f,.13f,.78f);
        private bool top;
        private bool cover;

        // 封面题字随安全区左缘移动，墨色向城楼方向渐隐。
        public static void Cover(UiFactory ui, Transform parent)
        {
            Image wash = ui.Box(parent, "山河题字墨色", 0, 0, 1920, 1080, UiFactory.Hex("081C1C"), false);
            StageBleed.Attach(wash, true);
            wash.gameObject.AddComponent<InkWash>().cover = true;
        }

        public static void Fade(UiFactory ui, Transform parent, string name, float y, float width, float height, bool top, bool bleed)
        {
            Image image = ui.Box(parent, name, 0, y, width, height, Ink, false);
            if (bleed) StageBleed.Attach(image, false);
            image.gameObject.AddComponent<InkWash>().top = top;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            Rect rect = graphic.rectTransform.rect;
            if (cover)
            {
                mesh.Clear();
                float left = Mathf.Min(0, SafeAreaLayout.SafeLeft) - graphic.rectTransform.anchoredPosition.x;
                float[] stops = { 0, left + 440, left + 760, left + 1190 };
                byte[] alpha = { 245, 218, 155, 0 };
                for (int i = 0; i < stops.Length; i++)
                {
                    Color32 color = graphic.color;
                    color.a = alpha[i];
                    mesh.AddVert(new Vector3(stops[i], rect.yMin), color, Vector2.zero);
                    mesh.AddVert(new Vector3(stops[i], rect.yMax), color, Vector2.zero);
                    int k = 2 * i;
                    if (i == 0) continue;
                    mesh.AddTriangle(k - 2, k - 1, k);
                    mesh.AddTriangle(k, k - 1, k + 1);
                }
                return;
            }
            UIVertex v = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                if ((v.position.y < rect.center.y) == top) v.color.a = 0;
                mesh.SetUIVertex(v, i);
            }
        }
    }
}
