using UnityEditor;
using UnityEngine;

namespace Noryangjin.EditorTools
{
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string SpritesRoot = "Assets/_Project/Art/Sprites/";
        public const int PixelsPerUnit = 8;
        public const int BackgroundPixelsPerUnit = 4;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SpritesRoot)) return;

            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = assetPath.Contains("/Backgrounds/") ? BackgroundPixelsPerUnit : PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = assetPath.Contains("/Characters/")
                ? (int)SpriteAlignment.BottomCenter
                : (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
        }
    }
}
