using System;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 归津共用器物。切角和金线保持固定宽度，中段才随按钮伸缩。
    public static class GuijinTheme
    {
        public static readonly Color Night = UiFactory.Hex("091927");
        public static readonly Color Ink = UiFactory.Hex("102538");
        public static readonly Color Bronze = UiFactory.Hex("BD985C");
        public static readonly Color Mist = UiFactory.Hex("CADAE2");
        public static readonly Color Glass = new Color(.031f, .078f, .128f, .93f);
        public const string Pavilion = "Game/Guijin/Pavilion";

        // 雾墨和铜边都不接收点击。会战底栏用自身的局部坐标。
        public static void HudHaze(UiFactory ui, Transform parent, string name, bool top, float y, float height, float bandHeight)
        {
            var haze = ui.Picture(parent, top ? UiSkin.HudHazeTopPath : UiSkin.HudHazeBottomPath, 0, y, 1920, height);
            haze.name = name;
            haze.preserveAspect = false;
            haze.raycastTarget = false;
            haze.color = new Color(.86f, .78f, 1f, top ? .96f : .90f);
            StageBleed.Attach(haze, false);
            // 铜线只沿信息区内缘延伸，外侧继续透出地形，不能拿整张深色板盖住行军带。
            var bar = Plate(ui, parent, name + "衬底", 0, top ? y : y + height - bandHeight, 1920, bandHeight,
                top ? Finish.Header : Finish.Footer);
            StageBleed.Attach(bar, false);
        }

        public enum Finish { Ink, Jade, Vermilion, Silk, Rim, Portrait, SelectedPortrait, Caption, Lining, Pennant, Header, Footer, Tab, SelectedTab, RankJade, RankCopper, RankRed, Wash }
        private static readonly Sprite[] faces = new Sprite[(int)Finish.Wash + 1];

        public static Sprite ButtonFace(UiFactory ui, string path)
        {
            switch (path)
            {
                case UiSkin.BtnInk9Slice: return Face(Finish.Ink);
                case UiSkin.HudBtnJade9Slice:
                case UiSkin.BtnJade9Slice: return Face(Finish.Jade);
                case UiSkin.HudBtnCrimson9Slice:
                case UiSkin.BtnCrimson9Slice: return Face(Finish.Vermilion);
                case UiSkin.BtnMist9Slice: return Face(Finish.Silk);
                default: return ui.LoadSprite(path);
            }
        }

        // 所有漆面、内衬和旗签只烘焙一次，和按钮状态共用同一张图集。
        private const int Tile = 96;
        private static readonly Color brassLight = UiFactory.Hex("FFE2A0");
        private static readonly Color brassDark = UiFactory.Hex("84542E");
        private static readonly Color edgeInk = UiFactory.Hex("1D1815");
        private static readonly Color slate = UiFactory.Hex("233E48");
        private static readonly Color moss = UiFactory.Hex("204740");
        private static readonly Color lantern = UiFactory.Hex("D5B375");

        public static Sprite Face(Finish finish)
        {
            if (faces[(int)finish] != null) return faces[(int)finish];
            var atlas = new Texture2D(Tile * faces.Length, Tile, TextureFormat.RGBA32, false);
            atlas.name = "归津漆金器物";
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.filterMode = FilterMode.Bilinear;
            Color[] high = { UiFactory.Hex("1F3B4A"), UiFactory.Hex("24655D"), UiFactory.Hex("B93F29"),
                UiFactory.Hex("FFF2CD") };
            Color[] low = { Night, UiFactory.Hex("093032"), UiFactory.Hex("711A12"), UiFactory.Hex("DCBB82") };
            Color[] pixels = new Color[Tile * Tile];
            for (int i = 0; i < faces.Length; i++)
            {
                Finish kind = (Finish)i;
                for (int y = 0; y < Tile; y++)
                {
                    float t = y / (Tile - 1f);
                    Color baseColor = i < high.Length ? Color.Lerp(low[i], high[i], t) : Color.clear;
                    Color gold = Color.Lerp(brassDark, brassLight, .22f + .76f * t);
                    for (int x = 0; x < Tile; x++)
                        pixels[y * Tile + x] = Surface(kind, x, y, baseColor, gold);
                }
                atlas.SetPixels(i * Tile, 0, Tile, Tile, pixels);
            }
            atlas.Apply(false, true);
            for (int i = 0; i < faces.Length; i++)
            {
                faces[i] = Sprite.Create(atlas, new Rect(i * Tile, 0, Tile, Tile), Vector2.one * .5f,
                    100, 0, SpriteMeshType.FullRect, Vector4.one * 23);
                faces[i].name = "归津_" + (Finish)i;
            }
            return faces[(int)finish];
        }

        private static Color Surface(Finish kind, int x, int y, Color fill, Color gold)
        {
            float dx = Mathf.Min(x, Tile - 1 - x) + .5f, dy = Mathf.Min(y, Tile - 1 - y) + .5f;
            float t = y / (Tile - 1f);
            // 中段会横向拉伸。仅保留大块柔光，把细密的铜线、回纹和投影放在固定宽的边角。
            if (kind == Finish.Header || kind == Finish.Footer)
            {
                float d = kind == Finish.Header ? y : Tile - 1 - y;
                if (d < 1) return new Color(.02f, .04f, .06f, .82f);
                if (d < 3) return new Color(.84f, .67f, .39f, d < 2 ? .68f : .36f);
                return Color.Lerp(new Color(.052f, .142f, .18f, .68f), new Color(.022f, .06f, .104f, .46f), d / Tile);
            }
            // 阶徽在战场只有 28 × 30。外沿压一圈暗色，昼夜地面都能衬出铜边。
            if (kind == Finish.RankJade || kind == Finish.RankCopper || kind == Finish.RankRed)
            {
                float cx = Tile * .5f - dx, cy = Tile * .5f - dy;
                float inset = 47.5f - Mathf.Sqrt(cx * cx + cy * cy);
                if (inset < 4) return new Color(.044f, .056f, .050f, Mathf.Clamp01(.37f * inset + .46f));
                if (inset < 8) return Color.Lerp(gold, brassLight, .36f);
                if (inset < 11) return edgeInk;
                Color baseTint = kind == Finish.RankJade ? moss : kind == Finish.RankCopper ? brassDark : BattlePalette.Danger;
                return Color.Lerp(Night, baseTint, .40f + .60f * t);
            }
            // 阵营横签以下沿的小菱花和铜线标出当前项，顶部留透，衔接场景。
            if (kind == Finish.Tab || kind == Finish.SelectedTab)
            {
                float side = Mathf.SmoothStep(0, 1, dx / 18);
                if (kind == Finish.Tab)
                    return new Color(.43f, .62f, .66f, (y < 2 ? .52f : .075f * (1 - t)) * side);
                float ornament = (Tile * .5f - dx) * 1.55f + Mathf.Abs(y - 6);
                if (ornament < 6.8f) return ornament < 4.7f ? brassLight : brassDark;
                if (y < 4) return new Color(1, .8f, .46f, side);
                return new Color(.92f, .65f, .29f, .39f * side * (1 - t) * (1 - t));
            }
            if (kind == Finish.Wash)
                return new Color(.012f, .041f, .071f, .79f * Mathf.SmoothStep(0, 1, dx / 23) * Mathf.SmoothStep(0, 1, dy / 16));
            if (kind == Finish.Caption)
                return new Color(Night.r, Night.g, Night.b, Mathf.SmoothStep(0, 1, (1 - t) * 1.58f));
            if (kind == Finish.Lining)
            {
                float light = .73f + .20f * t + .07f * Mathf.Sin(t * Mathf.PI);
                return new Color(light, light, light);
            }
            if (kind == Finish.Pennant)
            {
                float hem = Mathf.Min(dx * .7f, y + .5f - .34f * dx);
                float light = hem < 2 ? .48f : hem < 4 ? 1 : .76f + .19f * t + .05f * Mathf.Sin(x * .14f);
                return new Color(light, light, light, Mathf.Clamp01(hem + .5f));
            }

            float edge = Mathf.Min(Mathf.Min(dx, dy), (dx + dy - 14) * .7071f);
            bool rim = kind == Finish.Rim;
            if (kind == Finish.Portrait || kind == Finish.SelectedPortrait)
            {
                bool selected = kind == Finish.SelectedPortrait;
                float u = (x + .5f) / Tile - .5f;
                float r = (t - .65f) * 1.2f;
                float pool = Mathf.Clamp01(1 - 3.6f * (u * u + r * r));
                fill = Color.Lerp(selected ? moss : slate, lantern, pool * pool * (selected ? .77f : .54f));
                fill = Color.Lerp(Night, fill, Mathf.SmoothStep(0, 1, (t - .20f) * 3f));
                gold = selected ? Color.Lerp(gold, brassLight, .65f) : Color.Lerp(gold, slate, .42f);
                if (selected && edge > 2 && edge < 4) return brassLight;
            }
            if (edge < 1) return new Color(edgeInk.r, edgeInk.g, edgeInk.b, Mathf.Clamp01(edge + .5f));
            if (edge < 3) return edge < 2 ? gold : Color.Lerp(gold, brassLight, .26f);
            if (edge < 5) return new Color(.07f, .045f, .03f, rim ? .64f : 1);
            if (edge < 6) return new Color(gold.r, gold.g, gold.b, rim ? .52f : .60f);
            if (rim) return Color.clear;
            float corner = Mathf.Max(dx, dy);
            if (corner <= 20 && (Mathf.Abs(dx + dy - 26) < 1 || Mathf.Abs(dx - 15) + Mathf.Abs(dy - 15) < 2.5f))
                return Color.Lerp(fill, gold, .8f);
            float recess = Mathf.Clamp01((14 - edge) / 8);
            fill = Color.Lerp(fill, Color.black, .29f * recess * recess);
            if (y >= Tile - 9 && !rim) return Color.Lerp(fill, brassLight, .18f);
            return fill;
        }

        // 和博望共用归津原稿的器物图集。缺图时沿用对应的旧图标。
        public static Image Artifact(UiFactory ui, Transform parent, string key, string fallback,
            float x, float y, float size, string name)
        {
            var icon = ui.Box(parent, name, x, y, size, size, Color.white, false);
            icon.sprite = ui.Guijin.GetArtifact(key) ?? ui.LoadSprite(fallback);
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;
            return icon;
        }

        // 各扇窗取湖岸的不同一段。保持画幅比例，留出同一高度的木台给脚影。
        public static void LakeWindow(UiFactory ui, Transform parent, float x, float y, float w, float h, float focus, float fadeRight = 0)
        {
            var lake = ui.LoadSprite("Game/Guijin/Lakeside");
            if (!lake) return;
            var window = ui.Rect(parent, "临水窗", x, y, w, h).gameObject.AddComponent<RawImage>();
            window.raycastTarget = false;
            window.texture = lake.texture;
            var source = lake.rect;
            float ratio = w * source.height / (h * source.width);
            float height = Mathf.Min(.70f, 1f / ratio);
            float width = height * ratio;
            window.uvRect = new Rect(
                (source.x + source.width * (1 - width) * Mathf.Clamp01(focus)) / lake.texture.width,
                source.y / lake.texture.height,
                width * source.width / lake.texture.width, height * source.height / lake.texture.height);
            window.color = new Color(.88f, .93f, .97f, .92f);
            if (fadeRight > 0)
            {
                var fade = window.gameObject.AddComponent<UiEdgeFeather>();
                fade.FeatherRight = true;
                fade.FeatherWidth = fadeRight;
            }
        }

        // 详情窗与帅帐共用立绘，按原图透明留边校准脚点，只调整图像本身。
        public static void PlaceOfficer(UiFactory ui, Image figure, float center, float floor, float width, float height)
        {
            Sprite body = figure.sprite;
            if (!body) return;
            Vector2 size = body.rect.size;
            figure.rectTransform.pivot = new Vector2(.5f, ui.Guijin.FootInset(body));
            figure.rectTransform.sizeDelta = size * Mathf.Min(width / size.x, height / size.y);
            UiFactory.Move(figure.rectTransform, center, floor);
        }

        // 共用实战立绘，保持兵器与脚点的比例。横向兵器按可用宽度限高。
        public static Image OfficerOnDeck(UiFactory ui, Transform parent, string name, Sprite body,
            float center, float floor, float maxWidth, float maxHeight)
        {
            if (body == null) return null;
            Rect bounds = body.rect;
            float scale = Mathf.Min(maxWidth / bounds.width, maxHeight / bounds.height);
            Vector2 size = bounds.size * scale;
            float shadow = Mathf.Min(size.x * 1.18f, maxWidth);
            Light(ui, parent, "将影", center - shadow * .5f, floor - size.y * .095f,
                shadow, size.y * .19f, new Color(.012f, .014f, .024f, .94f));
            float top = floor - size.y * (1 - ui.Guijin.FootInset(body));
            var figure = ui.Box(parent, name, center - size.x * .5f, top, size.x, size.y, Color.white, false);
            figure.sprite = body;
            return figure;
        }

        public static Image Light(UiFactory ui, Transform parent, string name, float x, float y,
            float width, float height, Color tint)
        {
            var light = ui.Picture(parent, UiSkin.HeroAuraGlow, x, y, width, height);
            light.name = name;
            light.preserveAspect = false;
            if (light.sprite != null) light.color = tint;
            return light;
        }

        // 按实际文字宽度留出渐隐边缘。衬墨和文字都不拦截战场点击。
        public static void FitWash(Image wash, Text label)
        {
            if (!wash) return;
            wash.enabled = label.enabled && !string.IsNullOrEmpty(label.text);
            if (!wash.enabled) return;
            var rt = wash.rectTransform;
            float width = Mathf.Min(label.preferredWidth, label.rectTransform.sizeDelta.x) + 66;
            rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            if (label.alignment == TextAnchor.MiddleCenter)
                rt.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x + label.rectTransform.rect.center.x - width * .5f, rt.anchoredPosition.y);
        }

        public static Image Plate(UiFactory ui, Transform parent, string name, float x, float y,
            float w, float h, Finish finish, float density = 1)
        {
            Image image = ui.Box(parent, name, x, y, w, h, Color.white, false);
            image.sprite = Face(finish);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = density;
            return image;
        }

        // 保留原雕花和卡牌的稀有度着色，压缩四角，避免扁长战报条的四角互相挤压。
        public static void LinePanel(UiFactory ui, Image panel, Color lining)
        {
            Vector2 size = panel.rectTransform.sizeDelta;
            panel.pixelsPerUnitMultiplier = Mathf.Max(3.8f, 470f / Mathf.Min(size.x, size.y));
            var inset = ui.Box(panel.transform, "夜蓝内衬", 15, 15, size.x - 30, size.y - 30, lining, false);
            inset.sprite = Face(Finish.Lining);
            inset.transform.SetAsFirstSibling();
        }

        public static void Rule(UiFactory ui, Transform parent, float x, float y, float width)
        {
            ui.Box(parent, "铜线", x, y, width, 1.5f, Bronze, false);
            for (int i = 0; i < 2; i++)
            {
                Image bead = ui.Box(parent, "菱钉", x + i * width - 4, y - 3.25f, 8, 8, InkWash.Gold, false);
                bead.rectTransform.pivot = Vector2.one * .5f;
                bead.rectTransform.anchoredPosition = new Vector2(x + i * width, -y - .75f);
                bead.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
        }

        public static Text PageHeader(UiFactory ui, Transform root, string title, Action back,
            string backName, bool landscape = false)
        {
            if (landscape) UiSkin.PageBackdrop(ui, root, true);
            else UiSkin.Panorama(ui, root, "归津水榭", Pavilion);
            var veil = ui.Box(root, "绘卷底色", 0, 0, 1920, 1080,
                landscape ? new Color(.91f, .87f, .73f, .8f) : new Color(.015f, .045f, .085f, .61f), false);
            StageBleed.Attach(veil, true);
            Image bar = ui.Box(root, "绘卷页眉底", 0, 0, 1920, 118, Glass, false);
            bar.sprite = Face(Finish.Lining);
            StageBleed.Attach(bar, false);
            StageBleed.Attach(ui.Box(root, "页眉金线", 0, 116, 1920, 2, Bronze, false), false);
            var button = AppTheme.Button(ui, root, "‹ 返回", 48, 25, 144, 68, back, InkWash.Glass, 26);
            if (!string.IsNullOrEmpty(backName)) button.Rect.name = backName;
            button.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(button.Background, 12);
            Text heading = AppTheme.Title(ui, root, title, 226, 18, 540, 80, 44, InkWash.Silk);
            UiTextGradient.ApplyGold(heading, false);
            return heading;
        }
    }
}
