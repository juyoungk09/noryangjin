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

            if (assetPath.Contains("/Portraits/"))
            {
                ApplyPortraitSettings(importer);
                return;
            }

            if (IsHiResImage(assetPath))
            {
                ApplyHiResSettings(importer);
                return;
            }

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

        public static readonly string[] HiResImages =
        {
            "Assets/_Project/Art/Sprites/Backgrounds/start.png",
            "Assets/_Project/Art/Sprites/Backgrounds/노량진의 봄.png",
        };

        public static bool IsHiResImage(string path) => System.Array.IndexOf(HiResImages, path) >= 0;

        public static void ApplyHiResSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
        }

        public static void ApplyPortraitSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(settings);
        }
    }
}
