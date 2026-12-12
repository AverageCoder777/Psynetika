using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Psynetika.AsepriteLocationImporter;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Применение импортированной локации к сцене.
    /// Создает чистую иерархию объектов, регистрирует в Undo, сохраняет через AssetDatabase.
    /// Вызывается ТОЛЬКО при нажатии кнопки "Сохранить / Применить на сцену".
    /// </summary>
    public static class LocationApplier
    {
        private const string UndoLabel = "Aseprite Location Import";

        /// <summary>
        /// Результат применения локации.
        /// </summary>
        public class ApplyResult
        {
            public GameObject rootObject;
            public List<GameObject> createdObjects = new();
            public List<string> warnings = new();
            public List<string> errors = new();
            public bool success => errors.Count == 0;
        }

        /// <summary>
        /// Применить локацию к сцене: создать объекты, коллайдеры, настроить слои.
        /// </summary>
        public static ApplyResult Apply(AsepriteImportData importData, ImportSettings settings, Transform parent = null)
        {
            var result = new ApplyResult();

            try
            {
                if (importData == null || importData.HasErrors)
                {
                    result.errors.Add("Нет валидных данных для импорта");
                    return result;
                }

                // Создать корневой объект локации
                string rootName = $"{importData.fileName} (Imported)";
                var rootObject = new GameObject(rootName);
                Undo.RegisterCreatedObjectUndo(rootObject, UndoLabel);

                if (parent != null)
                {
                    rootObject.transform.SetParent(parent, false);
                }

                rootObject.transform.localScale = Vector3.one * settings.scaleMultiplier;
                result.rootObject = rootObject;
                result.createdObjects.Add(rootObject);

                // Создать иерархию для каждой группы
                foreach (var group in importData.rootGroups)
                {
                    ApplyGroup(group, rootObject.transform, settings, result);
                }

                // Пометить сцену как грязную
                if (rootObject.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(rootObject.scene);
                }

                // Выделить созданный объект
                Selection.activeGameObject = rootObject;

                return result;
            }
            catch (System.Exception e)
            {
                result.errors.Add($"LocationApplier.Apply error: {e.Message}");
                Debug.LogError($"LocationApplier.Apply error: {e}");
                return result;
            }
        }

        /// <summary>
        /// Рекурсивно применить группу и её подгруппы.
        /// </summary>
        private static void ApplyGroup(LayerGroup group, Transform parent, ImportSettings settings, ApplyResult result)
        {
            // Создать объект группы
            var groupObj = new GameObject(group.groupName);
            Undo.RegisterCreatedObjectUndo(groupObj, UndoLabel);
            groupObj.transform.SetParent(parent, false);
            groupObj.transform.localPosition = new Vector3(0, 0, group.settings.zOffset);
            result.createdObjects.Add(groupObj);

            // Применить Unity Layer к объекту группы
            ApplyUnityLayer(groupObj, group.settings, result);

            // Применить слои в группе
            foreach (var layer in group.layers)
            {
                ApplyLayer(layer, groupObj.transform, group.settings, settings, result);
            }

            // Рекурсивно для подгрупп
            foreach (var childGroup in group.children)
            {
                ApplyGroup(childGroup, groupObj.transform, settings, result);
            }
        }

        /// <summary>
        /// Применить Unity Layer к объекту (gameObject.layer).
        /// Использует unityLayerName, если задан, иначе physicsLayerName.
        /// </summary>
        private static void ApplyUnityLayer(GameObject obj, LayerImportSettings settings, ApplyResult result)
        {
            string layerName = !string.IsNullOrEmpty(settings.unityLayerName) 
                ? settings.unityLayerName 
                : settings.physicsLayerName;
            
            if (!string.IsNullOrEmpty(layerName))
            {
                int layerIndex = LayerMask.NameToLayer(layerName);
                if (layerIndex >= 0)
                {
                    obj.layer = layerIndex;
                }
                else
                {
                    result.warnings.Add($"Объект «{obj.name}»: Unity Layer «{layerName}» не найден в проекте");
                }
            }
        }

        /// <summary>
        /// Применить один слой: создать GameObject, SpriteRenderer, коллайдеры.
        /// </summary>
        private static void ApplyLayer(AsepriteLayerInfo layer, Transform parent, LayerImportSettings groupSettings,
            ImportSettings globalSettings, ApplyResult result)
        {
            if (layer.sprite == null)
            {
                result.warnings.Add($"Слой «{layer.fullPath}»: нет спрайта, пропуск");
                return;
            }

            var layerObj = new GameObject(layer.layerName);
            Undo.RegisterCreatedObjectUndo(layerObj, UndoLabel);
            layerObj.transform.SetParent(parent, false);
            layerObj.transform.localPosition = layer.localPosition;
            layerObj.transform.localRotation = layer.localRotation;
            layerObj.transform.localScale = layer.localScale;
            result.createdObjects.Add(layerObj);

            // Применить Unity Layer к объекту слоя (для всех типов папок)
            ApplyUnityLayer(layerObj, groupSettings, result);

            // SpriteRenderer
            if (groupSettings.renderSprite)
            {
                var renderer = layerObj.AddComponent<SpriteRenderer>();
                Undo.RegisterCreatedObjectUndo(renderer, UndoLabel);
                renderer.sprite = layer.sprite;
                renderer.sortingOrder = layer.sortingOrder + groupSettings.sortingOrderOffset;

                if (!string.IsNullOrEmpty(groupSettings.sortingLayerName))
                {
                    int layerId = SortingLayer.NameToID(groupSettings.sortingLayerName);
                    if (layerId != 0 || groupSettings.sortingLayerName == "Default")
                    {
                        renderer.sortingLayerName = groupSettings.sortingLayerName;
                    }
                    else
                    {
                        result.warnings.Add($"Слой «{layer.fullPath}»: Sorting Layer «{groupSettings.sortingLayerName}» не найден в проекте");
                    }
                }
            }

            // Коллайдеры для Solid папок
            if (groupSettings.folderType == FolderType.Solid)
            {
                var generator = ColliderGeneratorRegistry.Get(groupSettings.colliderType);
                if (generator != null)
                {
                    var colliders = generator.Generate(layerObj, layer.sprite, groupSettings,
                        globalSettings.scaleMultiplier, globalSettings.pixelsPerUnit);

                    if (colliders.Count == 0)
                    {
                        result.warnings.Add($"Слой «{layer.fullPath}»: коллайдер не создан (пустая маска или ниже порогов)");
                    }

                    // Настроить слой физики (physicsLayerName имеет приоритет над unityLayerName для коллайдеров)
                    string physicsLayer = !string.IsNullOrEmpty(groupSettings.physicsLayerName) 
                        ? groupSettings.physicsLayerName 
                        : groupSettings.unityLayerName;
                    
                    if (!string.IsNullOrEmpty(physicsLayer))
                    {
                        int layerIndex = LayerMask.NameToLayer(physicsLayer);
                        if (layerIndex >= 0)
                        {
                            layerObj.layer = layerIndex;
                            foreach (var c in colliders) c.gameObject.layer = layerIndex;
                        }
                        else
                        {
                            result.warnings.Add($"Слой «{layer.fullPath}»: слой физики «{physicsLayer}» не найден в проекте");
                        }
                    }

                    // Настроить тег
                    if (!string.IsNullOrEmpty(groupSettings.tagName) && groupSettings.tagName != "Untagged")
                    {
                        try
                        {
                            layerObj.tag = groupSettings.tagName;
                        }
                        catch
                        {
                            result.warnings.Add($"Слой «{layer.fullPath}»: тег «{groupSettings.tagName}» не найден в проекте");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Применить как префаб (сохранить в Assets).
        /// </summary>
        public static GameObject ApplyAsPrefab(AsepriteImportData importData, ImportSettings settings, string prefabPath)
        {
            try
            {
                // Создать временную сцену или использовать текущую
                var tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                try
                {
                    var result = Apply(importData, settings, null);
                    if (!result.success || result.rootObject == null)
                    {
                        Debug.LogError("Failed to apply location for prefab creation");
                        return null;
                    }

                    // Сохранить как префаб
                    var prefab = PrefabUtility.SaveAsPrefabAsset(result.rootObject, prefabPath);
                    return prefab;
                }
                finally
                {
                    EditorSceneManager.CloseScene(tempScene, true);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"LocationApplier.ApplyAsPrefab error: {e}");
                return null;
            }
        }
    }
}