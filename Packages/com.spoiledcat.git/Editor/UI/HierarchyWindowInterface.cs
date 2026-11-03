using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Unity.VersionControl.Git.UI
{
    public static class HierarchyWindowInterface
    {
        private static Dictionary<EntityId, Texture2D> iconCache;
        private static float rightEdge;

        public static void Initialize()
        {
            iconCache = new Dictionary<EntityId, Texture2D>();
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnHierarchyItemTryToDrawStatusIcon;
        }

        private static void OnHierarchyItemTryToDrawStatusIcon(EntityId entityId, Rect selectionRect)
        {
            if (!ApplicationConfiguration.HierarchyIconsEnabled)
                return;

            rightEdge = selectionRect.x;
            if (!iconCache.TryGetValue(entityId, out Texture2D texture))
            {
                string guid = null;
                GameObject hierarchyGO = EditorUtility.EntityIdToObject(entityId) as GameObject;
                if (!hierarchyGO)
                {
                    iconCache.Add(entityId, null);
                    return;
                }

                if (PrefabUtility.GetNearestPrefabInstanceRoot(hierarchyGO) == hierarchyGO)
                {
                    GameObject prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(hierarchyGO);
                    if (prefab)
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab, out guid, out long _);
                }

                if (guid != null)
                    texture = ProjectWindowInterface.GetStatusIconForAssetGUID(guid);

                iconCache.Add(entityId, texture);
            }

            if (texture == null)
                return;

            Rect r = new Rect(selectionRect) { width = 18 };
            if (ApplicationConfiguration.HierarchyIconsAlignment == ApplicationConfiguration.HierarchyIconAlignment.Right)
            {
                r.x = ApplicationConfiguration.HierarchyIconsIndented ? selectionRect.width + 6 : selectionRect.xMax - 40;
                r.x -= ApplicationConfiguration.HierarchyIconsOffsetRight - 22f;
            }
            else
            {
                r.x = rightEdge - r.width - 22f;
                r.x += ApplicationConfiguration.HierarchyIconsOffsetLeft;
            }

            GUI.Label(r, texture);
        }
    }
}