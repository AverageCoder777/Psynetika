using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Psynetika.AsepriteLocationImporter;

namespace Psynetika.AsepriteLocationImporter.Editor.Preview
{
    /// <summary>
    /// Менеджер предпросмотра: создает временные объекты в сцене для визуализации
    /// результата импорта ДО нажатия кнопки "Сохранить/Применить".
    /// 
    /// Все объекты создаются в скрытом контейнере с HideFlags.HideAndDontSave,
    /// который автоматически очищается при закрытии окна, смене файла или отмене.
    /// Никакие изменения не сохраняются в сцену/проект до явного применения.
    /// </summary>
    public class PreviewManager : System.IDisposable
    {
        private const string PreviewContainerName = "[AsepriteImporter Preview]";
        private GameObject previewContainer;
        private readonly List<GameObject> previewObjects = new();
        private bool disposed = false;

        public PreviewManager()
        {
            // Создаем или находим контейнер для превью
            previewContainer = FindOrCreatePreviewContainer();
        }

        /// <summary>
        /// Найти существующий или создать новый контейнер превью.
        /// Контейнер не сохраняется в сцену (HideAndDontSave).
        /// </summary>
        private GameObject FindOrCreatePreviewContainer()
        {
            // Ищем существующий контейнер в текущей сцене
            var existing = GameObject.Find(PreviewContainerName);
            if (existing != null && (existing.hideFlags & HideFlags.HideAndDontSave) != 0)
            {
                return existing;
            }

            // Создаем новый
            var container = new GameObject(PreviewContainerName);
            container.hideFlags = HideFlags.HideAndDontSave;
            container.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            container.transform.localScale = Vector3.one;

            // Подписываемся на события для автоочистки
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            Undo.undoRedoPerformed += OnUndoRedo;

            return container;
        }

        private void OnHierarchyChanged()
        {
            // Если контейнер был удален (например, закрытие сцены), пересоздадим при следующем использовании
        }

        private void OnUndoRedo()
        {
            // При отмене/повторе может потребоваться обновить превью
        }

        /// <summary>
        /// Очистить всё превью (удалить все временные объекты).
        /// </summary>
        public void Clear()
        {
            if (disposed) return;

            // Удаляем все объекты превью
            for (int i = previewObjects.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (previewObjects[i] != null)
                    {
                        Object.DestroyImmediate(previewObjects[i]);
                    }
                }
                catch { }
            }
            previewObjects.Clear();

            // Удаляем контейнер если он пуст
            try
            {
                if (previewContainer != null && previewContainer.transform != null && previewContainer.transform.childCount == 0)
                {
                    Object.DestroyImmediate(previewContainer);
                    previewContainer = null;
                }
            }
            catch
            {
                previewContainer = null;
            }
        }

        /// <summary>
        /// Построить превью локации на основе данных импорта и настроек.
        /// </summary>
        public void BuildPreview(AsepriteImportData importData, ImportSettings settings)
        {
            try
            {
                if (disposed) return;
                Clear();

                if (importData == null)
                {
                    Debug.LogWarning("BuildPreview: importData is null");
                    return;
                }
                if (importData.HasErrors)
                {
                    Debug.LogWarning($"BuildPreview: importData has errors: {string.Join(", ", importData.errors)}");
                    return;
                }

                // Пересоздаём контейнер если был уничтожен
                if (previewContainer == null)
                {
                    previewContainer = FindOrCreatePreviewContainer();
                }

                if (previewContainer == null)
                {
                    Debug.LogError("BuildPreview: previewContainer is null after FindOrCreatePreviewContainer");
                    return;
                }

                // Масштаб корня превью
                previewContainer.transform.localScale = Vector3.one * settings.scaleMultiplier;

                // Создаем объекты для каждой группы
                foreach (var group in importData.rootGroups)
                {
                    BuildGroupPreview(group, previewContainer.transform, settings);
                }

                // Выделить контейнер в иерархии для наглядности (опционально)
                // Selection.activeGameObject = previewContainer;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"PreviewManager.BuildPreview error: {e}");
            }
        }

        /// <summary>
        /// Рекурсивно построить превью для группы и её подгрупп.
        /// </summary>
        private void BuildGroupPreview(LayerGroup group, Transform parent, ImportSettings settings)
        {
            try
            {
                // Создать объект группы
                var groupObj = new GameObject(group.groupName);
                groupObj.hideFlags = HideFlags.HideAndDontSave;
                groupObj.transform.SetParent(parent, false);
                previewObjects.Add(groupObj);

                // Применить Unity Layer к объекту группы
                ApplyUnityLayer(groupObj, group.settings);

                // Применить Z-offset группы
                groupObj.transform.localPosition = new Vector3(0, 0, group.settings.zOffset);

                // Создать объекты для каждого слоя в группе
                foreach (var layer in group.layers)
                {
                    CreateLayerPreview(layer, groupObj.transform, group.settings, settings);
                }

                // Рекурсивно для подгрупп
                foreach (var childGroup in group.children)
                {
                    BuildGroupPreview(childGroup, groupObj.transform, settings);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"PreviewManager.BuildGroupPreview error for group '{group?.groupName}': {e}");
            }
        }

        /// <summary>
        /// Применить Unity Layer к объекту (gameObject.layer).
        /// Использует unityLayerName, если задан, иначе physicsLayerName.
        /// </summary>
        private void ApplyUnityLayer(GameObject obj, LayerImportSettings settings)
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
            }
        }

        /// <summary>
        /// Создать превью для одного слоя.
        /// </summary>
        private void CreateLayerPreview(AsepriteLayerInfo layer, Transform parent, LayerImportSettings groupSettings, ImportSettings globalSettings)
        {
            try
            {
                if (layer.sprite == null) return;

                var layerObj = new GameObject(layer.layerName);
                layerObj.hideFlags = HideFlags.HideAndDontSave;
                layerObj.transform.SetParent(parent, false);
                previewObjects.Add(layerObj);

                // Позиция, поворот, масштаб из Aseprite
                layerObj.transform.localPosition = layer.localPosition;
                layerObj.transform.localRotation = layer.localRotation;
                layerObj.transform.localScale = layer.localScale;

                // Применить Unity Layer к объекту слоя (для всех типов папок)
                ApplyUnityLayer(layerObj, groupSettings);

                // SpriteRenderer
                if (groupSettings.renderSprite)
                {
                    var renderer = layerObj.AddComponent<SpriteRenderer>();
                    renderer.sprite = layer.sprite;
                    renderer.sortingOrder = layer.sortingOrder + groupSettings.sortingOrderOffset;

                    if (!string.IsNullOrEmpty(groupSettings.sortingLayerName))
                    {
                        int layerId = SortingLayer.NameToID(groupSettings.sortingLayerName);
                        if (layerId != 0 || groupSettings.sortingLayerName == "Default")
                        {
                            renderer.sortingLayerName = groupSettings.sortingLayerName;
                        }
                    }
                }

                // Коллайдер для Solid папок
                if (groupSettings.folderType == FolderType.Solid)
                {
                    // Генерируем коллайдер через реестр генераторов
                    var generator = ColliderGeneratorRegistry.Get(groupSettings.colliderType);
                    if (generator != null)
                    {
                        var colliders = generator.Generate(layerObj, layer.sprite, groupSettings,
                            globalSettings.scaleMultiplier, globalSettings.pixelsPerUnit);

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
                        }

                        if (!string.IsNullOrEmpty(groupSettings.tagName) && groupSettings.tagName != "Untagged")
                        {
                            try { layerObj.tag = groupSettings.tagName; }
                            catch { /* игнорируем несуществующий тег */ }
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"PreviewManager.CreateLayerPreview error for layer '{layer?.layerName}': {e}");
            }
        }

        /// <summary>
        /// Получить все объекты превью (для инспекции).
        /// </summary>
        public IReadOnlyList<GameObject> GetPreviewObjects() => previewObjects;

        /// <summary>
        /// Получить контейнер превью.
        /// </summary>
        public GameObject GetContainer() => previewContainer;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            Clear();

            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            Undo.undoRedoPerformed -= OnUndoRedo;

            // Удалить контейнер полностью
            if (previewContainer != null)
            {
                Object.DestroyImmediate(previewContainer);
            }
        }
    }

    /// <summary>
    /// Настройки импорта, применяемые глобально ко всей локации.
    /// </summary>
    [System.Serializable]
    public class ImportSettings
    {
        [Tooltip("Множитель масштаба всей локации")]
        public float scaleMultiplier = AsepriteImporterConstants.DefaultScaleMultiplier;

        [Tooltip("Pixels Per Unit для пересчета пикселей в юниты")]
        public float pixelsPerUnit = AsepriteImporterConstants.DefaultPixelsPerUnit;

        [Tooltip("Тип коллайдера по умолчанию для Solid папок")]
        public ColliderType defaultColliderType = AsepriteImporterConstants.DefaultColliderType;

        [Tooltip("Unity Layer по умолчанию для всех папок (gameObject.layer)")]
        public string defaultUnityLayer = "";

        [Tooltip("Слой физики по умолчанию для Solid")]
        public string defaultSolidPhysicsLayer = AsepriteImporterConstants.DefaultPhysicsLayerSolid;

        [Tooltip("Sorting Layer по умолчанию для Solid")]
        public string defaultSolidSortingLayer = AsepriteImporterConstants.DefaultSortingLayerDefault;

        public ImportSettings() { }

        /// <summary>
        /// Загрузить настройки из EditorPrefs.
        /// </summary>
        public static ImportSettings LoadFromPrefs()
        {
            var settings = new ImportSettings
            {
                scaleMultiplier = EditorPrefs.GetFloat(AsepriteImporterConstants.PrefKeyScaleMultiplier, AsepriteImporterConstants.DefaultScaleMultiplier),
                pixelsPerUnit = EditorPrefs.GetFloat(AsepriteImporterConstants.PrefKeyPixelsPerUnit, AsepriteImporterConstants.DefaultPixelsPerUnit),
                defaultColliderType = (ColliderType)EditorPrefs.GetInt(AsepriteImporterConstants.PrefKeyColliderType, (int)AsepriteImporterConstants.DefaultColliderType),
                defaultUnityLayer = EditorPrefs.GetString("AsepriteImporter.DefaultUnityLayer", ""),
                defaultSolidPhysicsLayer = EditorPrefs.GetString(AsepriteImporterConstants.PrefKeySolidPhysicsLayer, AsepriteImporterConstants.DefaultPhysicsLayerSolid),
                defaultSolidSortingLayer = EditorPrefs.GetString(AsepriteImporterConstants.PrefKeySolidSortingLayer, AsepriteImporterConstants.DefaultSortingLayerDefault)
            };
            return settings;
        }

        /// <summary>
        /// Сохранить настройки в EditorPrefs.
        /// </summary>
        public void SaveToPrefs()
        {
            EditorPrefs.SetFloat(AsepriteImporterConstants.PrefKeyScaleMultiplier, scaleMultiplier);
            EditorPrefs.SetFloat(AsepriteImporterConstants.PrefKeyPixelsPerUnit, pixelsPerUnit);
            EditorPrefs.SetInt(AsepriteImporterConstants.PrefKeyColliderType, (int)defaultColliderType);
            EditorPrefs.SetString("AsepriteImporter.DefaultUnityLayer", defaultUnityLayer);
            EditorPrefs.SetString(AsepriteImporterConstants.PrefKeySolidPhysicsLayer, defaultSolidPhysicsLayer);
            EditorPrefs.SetString(AsepriteImporterConstants.PrefKeySolidSortingLayer, defaultSolidSortingLayer);
        }
    }
}