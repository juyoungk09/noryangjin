using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Noryangjin.EditorTools
{
    /// <summary>
    /// 메뉴: Noryangjin > Terrain 타일 + 팔레트 갱신
    /// Art/Sprites/Terrain 의 모든 스프라이트로 Tile 에셋을 만들고(이미 있으면 갱신)
    /// Art/Tiles/Terrain 팔레트에 한 줄로 배치한다.
    /// 타일 그림을 추가/수정한 뒤 다시 실행하면 된다.
    /// </summary>
    public static class TerrainTileSetup
    {
        private const string SpriteFolder = "Assets/_Project/Art/Sprites/Terrain";
        private const string TileFolder = "Assets/_Project/Art/Tiles";
        private const string PalettePath = TileFolder + "/Terrain.prefab";

        /// <summary>타일 에셋을 만들고(갱신), 팔레트가 있으면 채운다. 대화상자 없이 다른 도구에서 호출용.</summary>
        public static List<TileBase> EnsureTiles()
        {
            List<TileBase> tiles = CreateOrUpdateTiles();
            if (tiles.Count > 0 && AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) != null)
                FillPalette(tiles);
            return tiles;
        }

        [MenuItem("Noryangjin/Terrain 타일 + 팔레트 갱신", priority = 100)]
        public static void Run()
        {
            List<TileBase> tiles = CreateOrUpdateTiles();
            if (tiles.Count == 0)
            {
                EditorUtility.DisplayDialog("Terrain 타일", $"{SpriteFolder} 에 스프라이트가 없습니다.", "확인");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) == null)
            {
                EditorUtility.DisplayDialog("Terrain 타일",
                    $"타일 {tiles.Count}개는 만들었지만 팔레트가 없습니다.\n" +
                    "Window > 2D > Tile Palette 에서 'Terrain' 팔레트를\n" +
                    $"{TileFolder} 에 만든 뒤 다시 실행하세요.", "확인");
                return;
            }

            FillPalette(tiles);
            Debug.Log($"[TerrainTileSetup] 타일 {tiles.Count}개를 팔레트에 넣었습니다: {PalettePath}");
            EditorUtility.DisplayDialog("Terrain 타일",
                $"타일 {tiles.Count}개를 Terrain 팔레트에 넣었습니다.\nTile Palette 창에서 확인하세요.", "확인");
        }

        private static List<TileBase> CreateOrUpdateTiles()
        {
            var tiles = new List<TileBase>();
            // 그림이 지워진 타일 에셋 정리
            foreach (string guid in AssetDatabase.FindAssets("t:Tile", new[] { TileFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var t = AssetDatabase.LoadAssetAtPath<Tile>(p);
                if (t != null && t.sprite == null) AssetDatabase.DeleteAsset(p);
            }

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { SpriteFolder });

            foreach (string guid in guids)
            {
                string spritePath = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sprite == null) continue;

                string tilePath = $"{TileFolder}/{sprite.name}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.Grid; // 칸 모양 그대로 충돌
                    AssetDatabase.CreateAsset(tile, tilePath);
                }
                else
                {
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.Grid;
                    EditorUtility.SetDirty(tile);
                }
                tiles.Add(tile);
            }

            AssetDatabase.SaveAssets();
            tiles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return tiles;
        }

        private static void FillPalette(List<TileBase> tiles)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PalettePath);
            try
            {
                var tilemap = root.GetComponentInChildren<Tilemap>();
                if (tilemap == null)
                {
                    Debug.LogError("[TerrainTileSetup] 팔레트 안에 Tilemap이 없습니다. 팔레트를 다시 만드세요.");
                    return;
                }

                tilemap.ClearAllTiles();
                for (int i = 0; i < tiles.Count; i++)
                    tilemap.SetTile(new Vector3Int(i, 0, 0), tiles[i]);

                PrefabUtility.SaveAsPrefabAsset(root, PalettePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.Refresh();
        }
    }
}
