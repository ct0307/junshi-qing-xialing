using UnityEditor;
using UnityEngine;

public class GameAssetImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Game/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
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
        else if (assetPath.IndexOf("9slice", System.StringComparison.OrdinalIgnoreCase) >= 0)
            importer.spriteBorder = new Vector4(24, 24, 24, 24);
    }
}
