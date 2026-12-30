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
        // 归津图集已去除旧画布边距。以脚底锚定，拖动预览和上阵共用同一套尺寸。
        internal static float FitFigure(Image image, bool guijin, float oldSize, bool enemy, bool boss)
        {
            image.preserveAspect = true;
            RectTransform rect = image.rectTransform;
            if (!guijin)
            {
                rect.pivot = new Vector2(360f / 768f, 1f - 660f / 768f);
                rect.sizeDelta = new Vector2(oldSize, oldSize);
                return oldSize;
            }

            float height = !enemy ? 122f : boss ? 132f : 52f;
            string atlas = image.sprite.texture.name;
            if (enemy && !boss)
            {
                if (atlas == "Strike") height = 63f;
                else if (atlas == "Vanguard" || atlas == "Legion") height = 59f;
            }
            // 超宽骑兵按原图长宽比扩展容器，窄图由 preserveAspect 围绕脚点居中。
            float ratio = image.sprite.rect.width / image.sprite.rect.height;
            rect.pivot = new Vector2(.5f, .04f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, ratio) * height, height);
            return height;
        }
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
            if (reliefCompact && map != null && mapResource.StartsWith(YanyiSandpan.Domain.CampaignTerrain.Root))
            {
                var panorama = ui.Rect(parent, "全高山水", 0, 0, 1920, 1080).gameObject.AddComponent<RawImage>();
                panorama.texture = map.texture;
                panorama.raycastTarget = false;
                panorama.color = new Color(.67f, .73f, .80f);
                StageBleed.Attach(panorama, true);
                RectTransform field = ui.Rect(parent, "沙盘视口", 0, 0, 1920, 1080);
                RectTransform world = ui.Rect(field, "战场坐标层", 0, gOffset, 1920, 1080);
                world.localScale = new Vector3(1, gScale, 1);
                world.gameObject.AddComponent<CampaignPanorama>();
                var terrain = ui.Rect(world, "地图内侧", 0, 0, 1920, 1080).gameObject.AddComponent<RawImage>();
                terrain.texture = map.texture;
                terrain.raycastTarget = false;
                terrain.gameObject.AddComponent<GroundEdgeFade>().Soft = true;
                return world;
            }
            bool wideMap = map != null && mapResource != null && mapResource.StartsWith("Game/MapsRelief/") && reliefCompact;
            Image frame = ui.Box(parent, "独立沙盘边框", 24, frameY, 1872, frameH, BattlePalette.Card, false);
            UiSkin.DoubleFrame(ui, frame.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            // 全屏战场左右各有 32 像素位于视口之外，铺同一张地形，避免露出纸色页底。
            if (reliefCompact && map != null)
            {
                var edge = ui.Rect(parent, "战场边缘底图", 0, gOffset, 1920, 1080 * gScale).gameObject.AddComponent<RawImage>();
                edge.texture = map.texture;
                edge.raycastTarget = false;
                edge.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());
            }
            // 仅在扩绘贴图可用时启用两翼，缺图时保留原沙盘边框。
            if (wideMap)
            {
                Sprite wide = ui.LoadSprite(mapResource + "_wide");
                if (wide != null)
                    BattleWideStage.Create(ui, parent, wide.texture, viewY, viewH, frame.gameObject);
            }
            if (reliefCompact && map != null)
            {
                // 全高地图延展底图，使上下边缘延续原画山水并自然融入柔雾墨晕，消除上下黑带硬切。
                RawImage fullBg = ui.Rect(parent, "画卷全高底", 32, 0, 1856, 1080).gameObject.AddComponent<RawImage>();
                fullBg.texture = map.texture;
                fullBg.uvRect = new Rect(32f / 1920f, 0f, 1856f / 1920f, 1f);
                fullBg.raycastTarget = false;
            }
            else
            {
                ui.Box(parent, "沙盘内侧", 32, viewY, 1856, viewH, UiFactory.Hex("94A47B"));
            }
            RectTransform viewport = ui.Rect(parent, "沙盘视口", 32, viewY, 1856, viewH);
            RectMask2D viewportMask = viewport.gameObject.AddComponent<RectMask2D>();
            // 顶部留出额外可见空间，避免北侧弯道的高大敌将头冠与血条被上沿一刀裁切。
            if (reliefCompact) viewportMask.padding = new Vector4(0f, 0f, 0f, -64f);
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
                if (!gridMap || reliefCompact) image.gameObject.AddComponent<GroundEdgeFade>().Soft = reliefCompact;
            }
            return ground;
        }
    }

    // 地图、技能范围、行军和点击共用同一个坐标变换。人物、名签和拖动预览保持等比。
    public sealed class CampaignPanorama : MonoBehaviour
    {
        private int version = -1;
        private readonly System.Collections.Generic.List<RectTransform> figures = new System.Collections.Generic.List<RectTransform>();
        public float InverseWidth { get; private set; }
        internal event System.Action LayoutChanged;

        public void Register(RectTransform figure)
        {
            if (figure == null) return;
            figures.Add(figure);
            Fit(figure);
        }

        private void Fit(RectTransform figure)
        {
            Vector3 scale = figure.localScale;
            scale.x = scale.y * BattleLayout.ReliefGroundScale * InverseWidth;
            figure.localScale = scale;
        }

        private void OnEnable() { Refresh(); }
        private void LateUpdate() { if (version != SafeAreaLayout.Version) Refresh(); }
        public void Refresh()
        {
            version = SafeAreaLayout.Version;
            float width = Mathf.Max(1920, SafeAreaLayout.ScreenRight - SafeAreaLayout.ScreenLeft);
            InverseWidth = 1920 / width;
            var ground = (RectTransform)transform;
            ground.anchoredPosition = new Vector2(SafeAreaLayout.ScreenLeft, -BattleLayout.ReliefGroundOffset);
            ground.localScale = new Vector3(width/1920, BattleLayout.ReliefGroundScale, 1);
            foreach (var figure in figures) if (figure != null) Fit(figure);
            var layer = GetComponentInChildren<JadePedestalGraphic>();
            if (layer != null) layer.SetVerticesDirty();
            if (LayoutChanged != null) LayoutChanged();
        }
    }

    // 上下边缘使用短距离过渡，避免裁剪后的地图与全高山水底图出现硬接缝。
    public sealed class GroundEdgeFade : BaseMeshEffect
    {
        public bool Soft;

        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive()) return;
            Rect rect = graphic.rectTransform.rect;
            helper.Clear();
            float[] rows = Soft ? new[] { 0f, .035f, .965f, 1f } : new[] { 0f, .1f, .96f, 1f };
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
