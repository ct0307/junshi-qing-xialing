using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 仅压缩地面的纵深，规则坐标不变；人物子层抵消缩放，保留棋兵比例。
    public static class BattleLayout
    {
        public const float GroundScale = .67f;
        public const float GroundOffset = 204;
        public const float HeaderBottom = 150;
        public const float DockTop = 844;
        public const float HeroSize = 170;
        public const float ReliefHeaderBottom = 84f;
        public const float ReliefDockCollapsedTop = 1002f;
        public const float ReliefGroundScale = .828f;
        public const float ReliefGroundOffset = 94f;

        public static float ScreenY(float worldY) { return GroundOffset + worldY * GroundScale; }

        public static RectTransform CreateGround(UiFactory ui, RectTransform parent, string mapResource)
        {
            return CreateGround(ui, parent, mapResource, false);
        }

        public static RectTransform CreateGround(UiFactory ui, RectTransform parent, string mapResource, bool reliefCompact)
        {
            float frameY = reliefCompact ? 86 : 152;
            float frameH = reliefCompact ? 910 : 686;
            float viewY = reliefCompact ? 94 : 160;
            float viewH = reliefCompact ? 894 : 670;
            float gScale = reliefCompact ? ReliefGroundScale : GroundScale;
            float gOffset = reliefCompact ? ReliefGroundOffset : GroundOffset;

            Sprite map = ui.LoadSprite(mapResource);
            bool wideMap = map != null && mapResource != null && mapResource.StartsWith("Game/MapsRelief/") && reliefCompact;
            Image frame = ui.Box(parent, "独立沙盘边框", 24, frameY, 1872, frameH, BattlePalette.Card, false);
            UiSkin.DoubleFrame(ui, frame.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            // 仅在扩绘贴图可用时启用两翼，缺图时保留原沙盘边框。
            if (wideMap)
            {
                Sprite wide = ui.LoadSprite(mapResource + "_wide");
                if (wide != null)
                    BattleWideStage.Create(ui, parent, wide.texture, viewY, viewH, frame.gameObject);
            }
            ui.Box(parent, "沙盘内侧", 32, viewY, 1856, viewH, UiFactory.Hex("94A47B"));
            RectTransform viewport = ui.Rect(parent, "沙盘视口", 32, viewY, 1856, viewH);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform ground = ui.Rect(viewport, "战场坐标层", -32, gOffset - viewY, 1920, 1080);
            ground.localScale = new Vector3(1, gScale, 1);
            if (map != null)
            {
                // 原图内侧为地形，道路与建筑仍与原始坐标一致；拓扑/手绘整幅图铺满全画框。
                bool gridMap = mapResource != null && (mapResource.StartsWith("Game/MapsTopology/") || mapResource.StartsWith("Game/MapsRelief/"));
                RawImage image = ui.Rect(ground, "地图内侧", gridMap ? 0 : 38, gridMap ? 0 : 144, gridMap ? 1920 : 1844, gridMap ? 1080 : 698).gameObject.AddComponent<RawImage>();
                image.texture = map.texture;
                image.uvRect = gridMap ? new Rect(0, 0, 1, 1) : new Rect(38f / 1920, 238f / 1080, 1844f / 1920, 698f / 1080);
                image.raycastTarget = false;
                if (!gridMap) image.gameObject.AddComponent<GroundEdgeFade>();
            }
            return ground;
        }
    }

    // 上下边缘使用短距离过渡，避免裁剪后的地图与沙盘留白出现硬接缝。
    public sealed class GroundEdgeFade : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive()) return;
            Rect rect = graphic.rectTransform.rect;
            helper.Clear();
            float[] rows = { 0, .1f, .96f, 1 };
            byte[] alpha = { 0, 255, 255, 0 };
            var image = (RawImage)graphic;
            Rect uv = image.uvRect;
            for (int i = 0; i < rows.Length; i++)
            {
                float y = rect.yMax - rows[i] * rect.height;
                float v = uv.yMax - rows[i] * uv.height;
                Color32 color = graphic.color;
                color.a = alpha[i];
                helper.AddVert(new Vector3(rect.xMin, y), color, new Vector2(uv.xMin, v));
                helper.AddVert(new Vector3(rect.xMax, y), color, new Vector2(uv.xMax, v));
                if (i == 0) continue;
                int start = (i - 1) * 2;
                helper.AddTriangle(start, start + 1, start + 2);
                helper.AddTriangle(start + 1, start + 3, start + 2);
            }
        }
    }
}
