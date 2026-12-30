using UnityEditor;
using UnityEngine;

public class GameAssetImporter : AssetPostprocessor
{
    private const string OfficerSheet = "Assets/Resources/Game/Guijin/PvpHeroBodies44.png";
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Game/")) return;
        var importer = (TextureImporter)assetImporter;
        bool fullSize = assetPath == OfficerSheet;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        // 夜战图集缩至原图约五分之一，逐级采样可抑制盔甲和兵器的闪烁。
        bool nightSheet = assetPath.StartsWith("Assets/Resources/Game/Guijin/") && !assetPath.EndsWith("/Night.png")
            && !assetPath.EndsWith("/Pavilion.png") && !assetPath.EndsWith("/CommandPavilion.png") && !assetPath.EndsWith("/WarRoom.png")
            && !assetPath.EndsWith("/Diexia.png") && !assetPath.Contains("/Guijin/Campaign/");
        // 这张非二次幂的整图保留原尺寸与块压缩。其余动作图集维持三线性采样。
        importer.mipmapEnabled = nightSheet && !fullSize;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = importer.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;
        // 44 将立绘原图 3072 × 2304，缩到 2048 会让帅帐和结算特写再次放大。
        // 只为这一张保留每格 384 像素，桌面使用高质量块压缩控制占用。
        importer.maxTextureSize = fullSize ? 4096 : 2048;
        importer.textureCompression = fullSize ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        if (fullSize)
        {
            var desktop = importer.GetPlatformTextureSettings("Standalone");
            desktop.name = "Standalone";
            desktop.overridden = true;
            desktop.maxTextureSize = 4096;
            desktop.format = TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(desktop);
        }
        importer.isReadable = false;
        // 完整画布保留锚点，UI按实际角色台座对齐，不按透明边界裁剪。
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        if (assetPath.EndsWith("/hud_topbar_9slice.png", System.StringComparison.OrdinalIgnoreCase))
            importer.spriteBorder = new Vector4(44, 18, 44, 18);
        else if (assetPath.EndsWith("/hud_btn_crimson_9slice.png", System.StringComparison.OrdinalIgnoreCase)
            || assetPath.EndsWith("/hud_btn_jade_9slice.png", System.StringComparison.OrdinalIgnoreCase))
            importer.spriteBorder = new Vector4(34, 18, 34, 18);
        else if (assetPath.EndsWith("/hud_slot_tray_9slice.png", System.StringComparison.OrdinalIgnoreCase))
            importer.spriteBorder = new Vector4(46, 18, 46, 18);
        // 512 方框的四角云纹长约 176 像素，整段留在九宫格固定区。
        else if (assetPath.EndsWith("/frame_dark_9slice_128.png", System.StringComparison.OrdinalIgnoreCase)
            || assetPath.EndsWith("/frame_parchment_9slice_128.png", System.StringComparison.OrdinalIgnoreCase))
            importer.spriteBorder = new Vector4(178, 178, 178, 178);
        else if (assetPath.IndexOf("9slice", System.StringComparison.OrdinalIgnoreCase) >= 0)
            importer.spriteBorder = new Vector4(24, 24, 24, 24);
        if (IsAndroidAstcEnabled())
            ApplyAndroidOverride(importer, assetPath);
    }

    private static bool IsAndroidAstcEnabled()
    {
        if (System.Environment.GetEnvironmentVariable("YANYI_ANDROID_ASTC") == "1") return true;
        string projectRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
        return System.IO.File.Exists(System.IO.Path.Combine(projectRoot, ".yanyi-android-stage"));
    }

    private static bool ContainsAny(string lowerPath, string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
            if (lowerPath.IndexOf(tokens[i], System.StringComparison.Ordinal) >= 0) return true;
        return false;
    }

    private static void GetAndroidRule(string path, out int maxSize, out TextureImporterFormat format)
    {
        string lower = (path ?? string.Empty).Replace('\\', '/').ToLowerInvariant();
        if (string.Equals(lower, OfficerSheet, System.StringComparison.OrdinalIgnoreCase))
        {
            maxSize = 4096;
            format = TextureImporterFormat.ASTC_6x6;
            return;
        }
        if (ContainsAny(lower, new[] { "/game/maps/", "/game/mapstopology/" }))
        {
            // UiBattleLayoutChecks 以 texture.width/height 换算 1920x1080 逻辑坐标，必须保持原尺寸仅做 ASTC 压缩。
            maxSize = 2048;
            format = TextureImporterFormat.ASTC_8x8;
            return;
        }
        if (ContainsAny(lower, new[]
        {
            "/game/characters/", "/game/charactersrefined/", "/game/portraits/",
            "/game/bosses/", "/game/enemies/", "/game/effects/"
        }))
        {
            maxSize = 256;
            format = TextureImporterFormat.ASTC_8x8;
            return;
        }
        if (lower.IndexOf("9slice", System.StringComparison.Ordinal) >= 0)
        {
            maxSize = 1024;
            format = TextureImporterFormat.ASTC_4x4;
            return;
        }
        if (ContainsAny(lower, new[]
        {
            "/game/uiskin/icons/", "/game/portraitsShowcase/".ToLowerInvariant(),
            "/game/portraitsrefined/", "/game/tacticsart/", "/game/endlessskillart/"
        }))
        {
            maxSize = 512;
            format = TextureImporterFormat.ASTC_4x4;
            return;
        }
        if (ContainsAny(lower, new[]
        {
            "/game/charactersrelief/", "/game/heroshowcase/", "/game/bossesrefined/",
            "/game/enemiesrefined/", "/game/endless/v2base/", "/game/endless/awakenv11/", "/game/endless/v2enemies/"
        }))
        {
            maxSize = 1024;
            format = TextureImporterFormat.ASTC_6x6;
            return;
        }
        maxSize = 2048;
        format = TextureImporterFormat.ASTC_6x6;
    }

    private static bool ApplyAndroidOverride(TextureImporter importer, string path)
    {
        int maxSize;
        TextureImporterFormat format;
        GetAndroidRule(path, out maxSize, out format);
        TextureImporterPlatformSettings ps = importer.GetPlatformTextureSettings("Android");
        if (ps.overridden && ps.maxTextureSize == maxSize && ps.format == format && ps.compressionQuality == 50 && !ps.allowsAlphaSplitting)
            return false;
        ps.name = "Android";
        ps.overridden = true;
        ps.maxTextureSize = maxSize;
        ps.format = format;
        ps.compressionQuality = 50;
        ps.allowsAlphaSplitting = false;
        importer.SetPlatformTextureSettings(ps);
        return true;
    }

    // 仅在 Android 构建阶段调用，避免在主仓库产生大量仅用于 Android 打包的 .meta 差异。
    public static void VerifyAndReimportAndroid()
    {
        int reimported = 0, skipped = 0;
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Game" });
        AssetDatabase.StartAssetEditing();
        try
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (ApplyAndroidOverride(importer, path))
                {
                    importer.SaveAndReimport();
                    reimported++;
                }
                else
                {
                    skipped++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log("Android ASTC 纹理覆盖校验完成：reimported=" + reimported + ", skipped=" + skipped);
    }
}
