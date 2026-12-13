using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class RebuildMazeTilesOnce
{
    [Serializable]
    private sealed class Manifest
    {
        public TileRect[] items;
    }

    [Serializable]
    private sealed class TileRect
    {
        public string file;
        public string spriteName;
        public int x;
        public int y;
        public int width;
        public int height;
    }

    [MenuItem("Tools/Rebuild Labirinto Tiles and Colliders")]
    private static void Rebuild()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string manifestPath = Path.GetFullPath(Path.Combine(projectRoot, "..", ".tmp", "maze-tile-rects.json"));
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException("Tile rect manifest not found.", manifestPath);

        Manifest manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
        if (manifest?.items == null || manifest.items.Length != 24)
            throw new InvalidOperationException("Expected rect data for exactly 24 tile sprites.");

        var spriteByFile = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        foreach (TileRect item in manifest.items)
        {
            string assetPath = "Assets/ArtesHelo/labirinto pedaços/" + item.file + ".png";
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("Texture importer not found for " + assetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            SpriteMetaData[] existing = importer.spritesheet;
            SpriteMetaData selected = existing.FirstOrDefault(s => s.name == item.spriteName);
            if (string.IsNullOrEmpty(selected.name))
                selected = existing.FirstOrDefault();
            if (string.IsNullOrEmpty(selected.name))
                throw new InvalidOperationException("No existing sprite metadata found for " + assetPath);

            selected.name = item.spriteName;
            selected.rect = new Rect(item.x, item.y, item.width, item.height);
            importer.spritesheet = new[] { selected };
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault(s => s.name == item.spriteName);
            if (sprite == null)
                throw new InvalidOperationException("Sprite was not generated for " + assetPath);
            spriteByFile.Add(item.file, sprite);
        }

        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Game.unity")
            throw new InvalidOperationException("Open Game.unity before rebuilding tiles. Active scene: " + scene.path);

        var tiles = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go.scene == scene && go.name.StartsWith("caminho_24_tiles_preview_", StringComparison.Ordinal))
            .Select(go => new { gameObject = go, suffix = go.name.Substring("caminho_24_tiles_preview_".Length) })
            .Select(x => new { x.gameObject, parsed = int.TryParse(x.suffix, out int index), index })
            .Where(x => x.parsed)
            .OrderBy(x => x.index)
            .ToArray();
        if (tiles.Length != 24 || tiles.Where((tile, index) => tile.index != index).Any())
            throw new InvalidOperationException("Expected tile objects numbered 0 through 23; found " + tiles.Length + ".");

        int collidersRebuilt = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            int artNumber = 24 - i;
            string file = "l" + artNumber;
            Sprite sprite = spriteByFile[file];
            GameObject tile = tiles[i].gameObject;
            SpriteRenderer renderer = tile.GetComponent<SpriteRenderer>();
            if (renderer == null)
                throw new InvalidOperationException(tile.name + " has no SpriteRenderer.");
            renderer.sprite = sprite;
            EditorUtility.SetDirty(renderer);

            PolygonCollider2D oldCollider = tile.GetComponent<PolygonCollider2D>();
            if (oldCollider != null)
                Undo.DestroyObjectImmediate(oldCollider);
            PolygonCollider2D collider = Undo.AddComponent<PolygonCollider2D>(tile);
            collider.offset = Vector2.zero;

            int pathCount = sprite.GetPhysicsShapeCount();
            if (pathCount > 0)
            {
                collider.pathCount = pathCount;
                var points = new List<Vector2>();
                for (int path = 0; path < pathCount; path++)
                {
                    points.Clear();
                    sprite.GetPhysicsShape(path, points);
                    collider.SetPath(path, points);
                }
            }
            else
            {
                Bounds bounds = sprite.bounds;
                collider.pathCount = 1;
                collider.SetPath(0, new[]
                {
                    new Vector2(bounds.min.x, bounds.min.y),
                    new Vector2(bounds.min.x, bounds.max.y),
                    new Vector2(bounds.max.x, bounds.max.y),
                    new Vector2(bounds.max.x, bounds.min.y)
                });
            }

            EditorUtility.SetDirty(collider);
            EditorUtility.SetDirty(tile);
            collidersRebuilt++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Unity did not save Game.unity.");
        AssetDatabase.SaveAssets();
        Debug.Log("Rebuilt 24 maze tile sprite boxes, assigned the new art in reverse board order, and recreated " + collidersRebuilt + " PolygonCollider2D shapes from sprite physics geometry.");
    }
}