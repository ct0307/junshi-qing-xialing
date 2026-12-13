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
