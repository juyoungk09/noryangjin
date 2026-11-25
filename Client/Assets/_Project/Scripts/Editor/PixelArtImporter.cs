using UnityEditor;
using UnityEngine;

namespace Noryangjin.EditorTools
{
    /// <summary>
    /// Assets/_Project/Art/Sprites 아래에 처음 들어오는 이미지에 픽셀아트 설정을 자동 적용한다.
    /// - Sprite, PPU 8 (블록 1칸 = 8px = 1유닛), Point 필터, 압축 없음, 밉맵 없음
    /// - Characters 폴더 이미지는 기준점(pivot)을 발밑(아래 가운데)으로
    /// 처음 임포트할 때만 적용하므로, 이후 인스펙터에서 바꾼 값은 유지된다.
    /// </summary>
    public class PixelArtImporter : AssetPostprocessor
    {
        private const string SpritesRoot = "Assets/_Project/Art/Sprites/";
        public const int PixelsPerUnit = 8;
        /// <summary>배경은 2배 크기로 보이게 (240×135 그림이 480×270 화면을 채움)</summary>
        public const int BackgroundPixelsPerUnit = 4;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SpritesRoot)) return;

            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing) return; // 이미 설정된 이미지는 건드리지 않음

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = assetPath.Contains("/Backgrounds/") ? BackgroundPixelsPerUnit : PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // 타일 사이 틈 방지
            settings.spriteAlignment = assetPath.Contains("/Characters/")
                ? (int)SpriteAlignment.BottomCenter
                : (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
        }
    }
}
