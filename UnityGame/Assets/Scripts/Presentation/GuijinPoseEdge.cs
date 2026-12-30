using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 枪尖和披风会伸到图格边缘。只羽化两端，不改变画面中心和脚底的采样。
    public sealed class GuijinPoseEdge : BaseMeshEffect
    {
        public bool Crest;
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4) return;
            UIVertex left = default(UIVertex), right = default(UIVertex);
            mesh.PopulateUIVertex(ref left,0);
            mesh.PopulateUIVertex(ref right,2);
            mesh.Clear();
            int rows = Crest ? 4 : 2;
            for (int j = 0; j < rows; j++)
            for (int i = 0; i < 4; i++)
            {
                float t = i == 0 ? 0 : i == 1 ? (Crest ? .115f : .035f) : i == 2 ? .9f : 1;
                float v = j == 0 ? 0 : j == rows-1 ? 1 : j == 1 ? .105f : .895f;
                Color32 c = left.color;
                if (i == 0 || i == 3 || (Crest && (j == 0 || j == 3))) c.a = 0;
                mesh.AddVert(new Vector3(Mathf.Lerp(left.position.x,right.position.x,t),
                    Mathf.Lerp(left.position.y,right.position.y,v)), c,
                    new Vector2(Mathf.Lerp(left.uv0.x,right.uv0.x,t),Mathf.Lerp(left.uv0.y,right.uv0.y,v)));
                if (i == 0 || j == 0) continue;
                int n = j*4+i;
                mesh.AddTriangle(n-5,n-1,n);
                mesh.AddTriangle(n,n-4,n-5);
            }
        }
    }
}
