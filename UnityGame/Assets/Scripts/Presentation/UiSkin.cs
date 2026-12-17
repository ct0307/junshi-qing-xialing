using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 器物感装饰辅助层：全部以非射线拦截子图层实现，不改变按钮本体 sprite 或颜色语义。
    public static class UiSkin
    {
        private const string PaperGrainPath = "Game/UiSkin/paper_grain";
        private const string MountainWashPath = "Game/UiSkin/cover_mountain_wash";
        public const string MainCoverArtPath = "Game/UiSkin/main_cover_art";
        private const string SealSolidPath = "Game/UiSkin/stamp_seal_solid";
        private const string ForbiddenFramePath = "Game/UiSkin/stamp_forbidden_frame";
        public const string PanelNineSlicePath = "Game/UiSkin/panel_frame_9slice";
        public const string SlotJadeAtlasPath = "Game/UiSkin/slot_jade_atlas";
        public const string IconGoldPath = "Game/UiSkin/icon_gold";
        public const string IconCastlePath = "Game/UiSkin/icon_castle";
        public const string IconAudioPath = "Game/UiSkin/icon_audio";
        public const string IconPausePath = "Game/UiSkin/icon_pause";
        public const string IconBackPath = "Game/UiSkin/icon_back";
        public const string HudHazeTopPath = "Game/UiSkin/hud_haze_top";
        public const string HudHazeBottomPath = "Game/UiSkin/hud_haze_bottom";
        public const string HeroTileBgPath = "Game/UiSkin/hero_tile_bg";
        public const string HeroTileActivePath = "Game/UiSkin/hero_tile_active";
        public const string HeroTileNameFadePath = "Game/UiSkin/hero_tile_name_fade";
        public const string CommandSealOrbPath = "Game/UiSkin/command_seal_orb";
        public const string CommandSealChargedPath = "Game/UiSkin/command_seal_charged";
        public const string CommandSealGlowPath = "Game/UiSkin/command_seal_glow";
        public const string MenuHeaderWashPath = "Game/UiSkin/menu_header_wash";

        // 商业级国风器物皮肤包（Google Flow 2K 原图 + 九宫格雕花框 + 立体漆金按钮 + 纹章）
        public const string CommercialRoot = "Game/UiSkin/Commercial/";
        public const string FrameDark9Slice = CommercialRoot + "frame_dark_9slice_128";
        public const string FrameParchment9Slice = CommercialRoot + "frame_parchment_9slice_128";
        public const string BtnCrimson9Slice = CommercialRoot + "btn_crimson_9slice";
        public const string BtnJade9Slice = CommercialRoot + "btn_jade_9slice";
        public const string BtnInk9Slice = CommercialRoot + "btn_ink_9slice";
        public const string BtnMist9Slice = CommercialRoot + "btn_mist_9slice";
        public const string PillCapsule9Slice = CommercialRoot + "pill_capsule_9slice";
        public const string NodeGlowRing = CommercialRoot + "node_glow_ring";
        public const string HeroAuraGlow = CommercialRoot + "hero_aura_glow";
        public const string EmblemDockRoster = CommercialRoot + "emblem_dock_roster";
        public const string EmblemDockAchievements = CommercialRoot + "emblem_dock_achievements";
        public const string EmblemDockDoctrine = CommercialRoot + "emblem_dock_doctrine";
        public const string EmblemMeritToken = CommercialRoot + "emblem_merit_token";
        public const string SealMeritCrest = CommercialRoot + "seal_merit_crest";
        public const string HubCommandTentBg = CommercialRoot + "hub_command_tent_bg";

        public static string BranchEmblemPath(string branch)
        {
            if (branch == "offense") return CommercialRoot + "emblem_branch_offense";
            if (branch == "economy") return CommercialRoot + "emblem_branch_economy";
            if (branch == "stratagem") return CommercialRoot + "emblem_branch_stratagem";
            if (branch == "synergy") return CommercialRoot + "emblem_branch_synergy";
            return EmblemDockDoctrine;
        }

        public static string DoctrineNodeIconPath(string doctrineId)
        {
            if (string.IsNullOrEmpty(doctrineId)) return EmblemDockDoctrine;
            return CommercialRoot + "node_" + doctrineId;
        }

        public static string RoleBadgePath(string role)
        {
            if (role == "定点破阵") return CommercialRoot + "role_breaker";
            if (role == "群体清场") return CommercialRoot + "role_aoe";
            if (role == "路线拦截") return CommercialRoot + "role_blocker";
            if (role == "协同谋略") return CommercialRoot + "role_support";
            if (role == "灵活补位") return CommercialRoot + "role_flex";
            return EmblemDockRoster;
        }

        // 高质感雕花古铜九宫格面板（深松墨或暖宣纸内腔，四角回纹零拉伸畸变）
        public static RectTransform OrnatePanel(UiFactory ui, Transform parent, string name,
            float x, float y, float w, float h, bool parchment = false, float borderDensity = 1.65f, bool raycast = false)
        {
            Image host = ui.Box(parent, name, x, y, w, h, parchment ? BattlePalette.Silk : new Color(.05f, .14f, .13f, .96f), false);
            host.raycastTarget = raycast;
            Sprite frameSprite = ui.LoadSprite(parchment ? FrameParchment9Slice : FrameDark9Slice);
            if (frameSprite != null)
            {
                host.sprite = frameSprite;
                host.type = Image.Type.Sliced;
                host.pixelsPerUnitMultiplier = Mathf.Clamp(borderDensity, 1.0f, 3.6f);
                host.color = Color.white;
            }
            else
            {
                DoubleFrame(ui, host.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 5);
            }
            return host.rectTransform;
        }

        // 给现有 UiButton 叠加商业级立体漆金九宫格皮肤子层（保留 Background.sprite == null 以兼容旧样式检查）
        public static Image ApplyButtonSkin(UiFactory ui, UiButton button, string skinPath, float ppuMult = 1.15f)
        {
            if (button == null || button.Rect == null) return null;
            Sprite sprite = ui.LoadSprite(skinPath);
            if (sprite == null) return null;
            Transform existing = button.Rect.Find("器物漆金面");
            Image skin = existing != null ? existing.GetComponent<Image>() : null;
            if (skin == null)
            {
                GameObject go = new GameObject("器物漆金面", typeof(RectTransform), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(button.Rect, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.SetAsFirstSibling();
                skin = go.GetComponent<Image>();
                skin.raycastTarget = false;
            }
            skin.sprite = sprite;
            skin.type = Image.Type.Sliced;
            skin.pixelsPerUnitMultiplier = ppuMult;
            skin.color = Color.white;
            return skin;
        }

        // 商业级顶部资源胶囊（雕花暗墨底槽 + 玉璧军功徽章 + 等宽醒目金字）
        public static Text MeritCapsule(UiFactory ui, Transform parent, string name, float x, float y, float w, float h, string text, string textObjectName = "军功余额文本")
        {
            Image pill = ui.Box(parent, name, x, y, w, h, Color.white, false);
            Sprite cap = ui.LoadSprite(PillCapsule9Slice);
            if (cap != null)
            {
                pill.sprite = cap;
                pill.type = Image.Type.Sliced;
                pill.pixelsPerUnitMultiplier = 1.1f;
            }
            else
            {
                pill.color = UiFactory.Hex("0B2223");
                DrawRectBorder(ui, pill.rectTransform, "胶囊边", 0, 0, w, h, 1.5f, BattlePalette.Copper);
            }
            float iconSize = h + 10f;
            Icon(ui, pill.transform, EmblemMeritToken, -6f, -5f, iconSize, Color.white, "军功玉璧图标");
            Text val = AppTheme.Title(ui, pill.transform, text, iconSize + 2f, 2f, w - iconSize - 16f, h - 4f, 27, InkWash.Gold, TextAnchor.MiddleCenter);
            val.gameObject.name = textObjectName;
            Shadow sh = val.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, .65f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return val;
        }

        // 实体朱砂龙纹功勋印章（成就已领取 / 节点满级）
        public static RectTransform MeritStamp(UiFactory ui, Transform parent, float x, float y, float size, string glyph)
        {
            RectTransform holder = ui.Rect(parent, "朱砂功勋印", x, y, size, size);
            holder.pivot = new Vector2(.5f, .5f);
            holder.anchoredPosition = new Vector2(x + size * .5f, -(y + size * .5f));
            holder.localRotation = Quaternion.Euler(0, 0, -10f);
            Image crest = Icon(ui, holder, SealMeritCrest, 0, 0, size, Color.white, "龙纹印底");
            crest.rectTransform.anchorMin = Vector2.zero;
            crest.rectTransform.anchorMax = Vector2.one;
            crest.rectTransform.offsetMin = Vector2.zero;
            crest.rectTransform.offsetMax = Vector2.zero;
            if (!string.IsNullOrEmpty(glyph))
            {
                Image band = ui.Box(holder, "印签带", size * .10f, size * .58f, size * .80f, size * .30f, new Color(.58f, .10f, .07f, .92f), false);
                DrawRectBorder(ui, band.rectTransform, "印签边", 0, 0, size * .80f, size * .30f, 1.2f, InkWash.Gold);
                Text lbl = AppTheme.Title(ui, band.transform, glyph, 0, 0, size * .80f, size * .30f, Mathf.RoundToInt(size * .20f), InkWash.Silk, TextAnchor.MiddleCenter);
                lbl.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .75f);
            }
            return holder;
        }

        // 商业级「军师帅帐」全出血宽屏大厅底图（16:9 保持比例铺满，兼容 1920/2400 全面屏无拉伸）
        public static void Panorama(UiFactory ui, Transform parent, string name, string path)
        {
            Image baseFill = ui.Box(parent, name + "底板", 0, 0, 1920, 1080, UiFactory.Hex("071516"), false);
            StageBleed.Attach(baseFill, true);
            Sprite tent = ui.LoadSprite(path) ?? ui.LoadSprite(MainCoverArtPath);
            if (tent != null)
            {
                Image bg = ui.Box(baseFill.transform, name + "全景图", 0, 0, 1920, 1080, Color.white, false);
                bg.sprite = tent;
                bg.preserveAspect = false;
                bg.rectTransform.anchorMin = Vector2.zero;
                bg.rectTransform.anchorMax = Vector2.one;
                bg.rectTransform.offsetMin = Vector2.zero;
                bg.rectTransform.offsetMax = Vector2.zero;
                AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = tent.rect.height > 0 ? tent.rect.width / tent.rect.height : 16f / 9f;
            }
        }

        public static void PageBackdrop(UiFactory ui, Transform parent, bool withMountains = false)
        {
            Image baseFill = ui.Box(parent, "宣纸底色", 0, 0, 1920, 1080, BattlePalette.Silk, false);
            StageBleed.Attach(baseFill, true);
            Sprite grain = ui.LoadSprite(PaperGrainPath);
            if (grain != null)
            {
                Image texture = ui.Box(baseFill.transform, "宣纸肌理", 0, 0, 1920, 1080, Color.white, false);
                texture.sprite = grain;
                texture.preserveAspect = false;
                texture.rectTransform.anchorMin = Vector2.zero;
                texture.rectTransform.anchorMax = Vector2.one;
                texture.rectTransform.offsetMin = Vector2.zero;
                texture.rectTransform.offsetMax = Vector2.zero;
            }
            if (withMountains)
            {
                Sprite coverArt = ui.LoadSprite(MainCoverArtPath);
                if (coverArt != null)
                {
                    Image cover = ui.Box(baseFill.transform, "山河全景封面", 0, 0, 1920, 1080, Color.white, false);
                    cover.sprite = coverArt;
                    cover.preserveAspect = false;
                    cover.rectTransform.anchorMin = Vector2.zero;
                    cover.rectTransform.anchorMax = Vector2.one;
                    cover.rectTransform.offsetMin = Vector2.zero;
                    cover.rectTransform.offsetMax = Vector2.zero;
                }
                else
                {
                    Sprite mountains = ui.LoadSprite(MountainWashPath);
                    if (mountains != null)
                    {
                        Image wash = ui.Box(baseFill.transform, "远山淡墨", 0, 0, 1920, 1080, new Color(1, 1, 1, .92f), false);
                        wash.sprite = mountains;
                        wash.preserveAspect = false;
                        wash.rectTransform.anchorMin = Vector2.zero;
                        wash.rectTransform.anchorMax = Vector2.one;
                        wash.rectTransform.offsetMin = Vector2.zero;
                        wash.rectTransform.offsetMax = Vector2.zero;
                    }
                }
            }
        }

        public static void DoubleFrame(UiFactory ui, RectTransform target, Color? outer = null,
            Color? inner = null, bool dropShadow = true, float inset = 5f)
        {
            if (target == null) return;
            float w = target.sizeDelta.x;
            float h = target.sizeDelta.y;
            if (w <= 12 || h <= 12) return;

            if (dropShadow && target.parent != null)
            {
                Image shadow = ui.Box(target.parent, target.name + "_投影",
                    target.anchoredPosition.x + 2, -target.anchoredPosition.y + 3,
                    w, h, BattlePalette.CardShadow, false);
                shadow.transform.SetSiblingIndex(target.GetSiblingIndex());
            }

            // 9-Slice 宣纸回纹底纹以非射线拦截装饰子层挂载，保持 Button 本体 sprite 为空且保留色板语义。
            Sprite nineSlice = ui.LoadSprite(PanelNineSlicePath);
            if (nineSlice != null)
            {
                Image deco = new GameObject("九宫格宣纸底框", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                RectTransform decoRect = deco.rectTransform;
                decoRect.SetParent(target, false);
                decoRect.anchorMin = Vector2.zero;
                decoRect.anchorMax = Vector2.one;
                decoRect.offsetMin = Vector2.zero;
                decoRect.offsetMax = Vector2.zero;
                deco.sprite = nineSlice;
                deco.type = Image.Type.Sliced;
                deco.raycastTarget = false;
                Image hostImage = target.GetComponent<Image>();
                float lum = hostImage != null ? (hostImage.color.r * .299f + hostImage.color.g * .587f + hostImage.color.b * .114f) : 1f;
                if (lum < .35f)
                {
                    // 深墨底板仅叠加微弱古铜金回纹，避免把深墨冲灰。
                    deco.color = new Color(InkWash.Gold.r, InkWash.Gold.g, InkWash.Gold.b, .14f);
                }
                else
                {
                    float alpha = hostImage != null ? Mathf.Clamp01(hostImage.color.a * .72f) : .68f;
                    deco.color = new Color(1f, 1f, 1f, alpha);
                }
                decoRect.SetAsFirstSibling();
            }

            Color outerColor = outer ?? BattlePalette.Copper;
            Color innerColor = inner ?? BattlePalette.CopperInner;
            DrawStretchBorder(ui, target, "外框", 0, 1.5f, outerColor);
            if (w > inset * 2 + 8 && h > inset * 2 + 8)
                DrawStretchBorder(ui, target, "内双线", inset, 1f, innerColor);
        }

        public static Image Icon(UiFactory ui, Transform parent, string resourcePath,
            float x, float y, float size, Color tint, string name = "功能图标")
        {
            Image img = ui.Box(parent, name, x, y, size, size, tint, false);
            Sprite sprite = ui.LoadSprite(resourcePath);
            img.sprite = sprite;
            img.preserveAspect = true;
            if (sprite == null) img.color = Color.clear;
            return img;
        }

        public static void ButtonRim(UiFactory ui, UiButton button, bool primary)
        {
            if (button == null || button.Rect == null) return;
            float w = button.Rect.sizeDelta.x;
            float h = button.Rect.sizeDelta.y;
            if (w <= 12 || h <= 12) return;
            Color bg = button.Background != null ? button.Background.color : Color.clear;
            if (primary && w >= 72 && h >= 36)
            {
                bool isDanger = bg.r > bg.g + 0.15f;
                if (ApplyButtonSkin(ui, button, isDanger ? BtnCrimson9Slice : BtnJade9Slice, 1.15f) != null)
                {
                    if (button.Label != null && button.Label.GetComponent<Shadow>() == null)
                    {
                        Shadow sh = button.Label.gameObject.AddComponent<Shadow>();
                        sh.effectColor = new Color(.10f, .03f, .02f, .72f);
                        sh.effectDistance = new Vector2(1.5f, -1.5f);
                    }
                    return;
                }
            }
            if (primary)
            {
                DrawStretchBorder(ui, button.Rect, "古铜包边", 0, 2f, BattlePalette.CopperRim);
                if (w > 16 && h > 16)
                    DrawStretchBorder(ui, button.Rect, "内古铜线", 4, 1f,
                        new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .52f));
            }
            else
            {
                DrawStretchBorder(ui, button.Rect, "器物细边", 0, 1f, BattlePalette.Copper);
                if (w > 10 && h > 10)
                    StretchStrip(ui, button.Rect, "纸面高光", new Vector2(0, 1), new Vector2(1, 1),
                        new Vector2(1, -2), new Vector2(-1, -1), new Color(1, 1, 1, .45f));
            }
        }

        public static Image PortraitBox(UiFactory ui, Transform parent, string spritePath,
            float x, float y, float w, float h)
        {
            Image frame = ui.Box(parent, "头像底框", x, y, w, h, BattlePalette.Mist, false);
            DrawRectBorder(ui, frame.rectTransform, "头像古铜框", 0, 0, w, h, 1f, BattlePalette.Copper);
            Image portrait = ui.Picture(frame.transform, spritePath, 2, 2, w - 4, h - 4);
            portrait.gameObject.name = "精修头像";
            return portrait;
        }

        public static Image SealBadge(UiFactory ui, Transform parent, string name, string glyph,
            float x, float y, float w, float h, Color sealColor, int fontSize)
        {
            Image seal = ui.Box(parent, name, x, y, w, h, sealColor, false);
            Sprite stamp = ui.LoadSprite(SealSolidPath);
            if (stamp != null)
            {
                seal.sprite = stamp;
                seal.preserveAspect = false;
            }
            Text text = ui.Label(seal.transform, glyph, 0, 0, w, h, fontSize, BattlePalette.Silk, TextAnchor.MiddleCenter);
            BattleTypography.Display(text, fontSize);
            return seal;
        }

        public static RectTransform ForbiddenStamp(UiFactory ui, Transform parent, float x, float y, float w, float h)
        {
            RectTransform holder = ui.Rect(parent, "禁选朱砂印", x, y, w, h);
            holder.pivot = new Vector2(.5f, .5f);
            holder.anchoredPosition = new Vector2(x + w * .5f, -(y + h * .5f));
            holder.localRotation = Quaternion.Euler(0, 0, 12f);
            Image frame = ui.Box(holder, "禁选印框", 0, 0, w, h,
                new Color(BattlePalette.Danger.r, BattlePalette.Danger.g, BattlePalette.Danger.b, .92f), false);
            Sprite sprite = ui.LoadSprite(ForbiddenFramePath);
            if (sprite != null)
            {
                frame.sprite = sprite;
                frame.preserveAspect = false;
            }
            else
            {
                frame.color = new Color(BattlePalette.Danger.r, BattlePalette.Danger.g, BattlePalette.Danger.b, .14f);
                DrawRectBorder(ui, frame.rectTransform, "禁选边", 0, 0, w, h, 2f, BattlePalette.Danger);
            }
            Text label = ui.Label(frame.transform, "禁选", 0, 0, w, h, 24, BattlePalette.Danger, TextAnchor.MiddleCenter);
            BattleTypography.Display(label, 24);
            return holder;
        }

        public static void DrawStretchBorder(UiFactory ui, Transform parent, string prefix,
            float inset, float thickness, Color color)
        {
            StretchStrip(ui, parent, prefix + "_上", new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(inset, -(inset + thickness)), new Vector2(-inset, -inset), color);
            StretchStrip(ui, parent, prefix + "_下", new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(inset, inset), new Vector2(-inset, inset + thickness), color);
            StretchStrip(ui, parent, prefix + "_左", new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(inset, inset + thickness), new Vector2(inset + thickness, -(inset + thickness)), color);
            StretchStrip(ui, parent, prefix + "_右", new Vector2(1, 0), new Vector2(1, 1),
                new Vector2(-(inset + thickness), inset + thickness), new Vector2(-inset, -(inset + thickness)), color);
        }

        private static void StretchStrip(UiFactory ui, Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        public static void DrawRectBorder(UiFactory ui, Transform parent, string prefix,
            float x, float y, float w, float h, float thickness, Color color)
        {
            ui.Box(parent, prefix + "_上", x, y, w, thickness, color, false);
            ui.Box(parent, prefix + "_下", x, y + h - thickness, w, thickness, color, false);
            ui.Box(parent, prefix + "_左", x, y + thickness, thickness, Mathf.Max(0, h - thickness * 2), color, false);
            ui.Box(parent, prefix + "_右", x + w - thickness, y + thickness, thickness, Mathf.Max(0, h - thickness * 2), color, false);
        }
    }
}
