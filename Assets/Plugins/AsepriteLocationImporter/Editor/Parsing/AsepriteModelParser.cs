using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using Psynetika.AsepriteLocationImporter;

namespace Psynetika.AsepriteLocationImporter.Editor.Parsing
{
    /// <summary>
    /// Парсер Aseprite файлов через Unity's AsepriteImporter.
    /// Читает model prefab, который генерируется при импорте с layerImportMode = Individual Layers.
    /// Это предпочтительный способ — не нужно парсить бинарный формат .ase вручную.
    /// </summary>
    public static class AsepriteModelParser
    {
        /// <summary>
        /// Распарсить Aseprite ассет и вернуть иерархию групп и слоёв.
        /// </summary>
        public static AsepriteImportData Parse(GameObject modelPrefab)
        {
            var data = new AsepriteImportData();

            try
            {
                if (modelPrefab == null)
                {
                    data.AddError("Model prefab is null");
                    return data;
                }

                // Проверить, что это Aseprite ассет
                string assetPath = AssetDatabase.GetAssetPath(modelPrefab);
                if (string.IsNullOrEmpty(assetPath))
                {
                    data.AddError("Не удалось получить путь к ассету");
                    return data;
                }

                var importer = AssetImporter.GetAtPath(assetPath) as AsepriteImporter;
                if (importer == null)
                {
                    data.AddError("Файл не является Aseprite ассетом");
                    return data;
                }

                // Проверить режим импорта
                if (importer.layerImportMode == LayerImportModes.MergeFrame)
                {
                    data.AddError("Файл импортирован в режиме Merge Frame (все слои слиты в один). " +
                        "Переключите импорт на Individual Layers в настройках импортера.");
                    return data;
                }

                data.sourceFilePath = assetPath;
                data.fileName = Path.GetFileNameWithoutExtension(assetPath);

                // Получить информацию о холсте из импортера
                // AsepriteImporter не экспонирует canvas size напрямую, берем из первого спрайта
                CollectLayersRecursive(modelPrefab.transform, "", data);

                if (data.allLayers.Count == 0)
                {
                    data.AddError("В файле не найдено ни одного слоя со спрайтом");
                }

                // Определить PPU из первого спрайта
                if (data.allLayers.Count > 0 && data.allLayers[0].sprite != null)
                {
                    data.pixelsPerUnit = data.allLayers[0].sprite.pixelsPerUnit;
                }
                else
                {
                    data.pixelsPerUnit = AsepriteImporterConstants.DefaultPixelsPerUnit;
                }

                // Построить иерархию групп
                BuildGroupHierarchy(data);

                return data;
            }
            catch (System.Exception e)
            {
                data.AddError($"AsepriteModelParser.Parse error: {e.Message}");
                Debug.LogError($"AsepriteModelParser.Parse error: {e}");
                return data;
            }
        }

        /// <summary>
        /// Рекурсивно собрать все слои с SpriteRenderer из model prefab.
        /// Группы Aseprite создаются как пустые GameObject'ы в иерархии префаба.
        /// </summary>
        private static void CollectLayersRecursive(Transform parent, string groupPath, AsepriteImportData data)
        {
            foreach (Transform child in parent)
            {
                var renderer = child.GetComponent<SpriteRenderer>();

                if (renderer != null && renderer.sprite != null)
                {
                    // Это слой с графикой
                    var layerInfo = new AsepriteLayerInfo
                    {
                        layerName = child.name,
                        groupPath = groupPath,
                        sprite = renderer.sprite,
                        sortingOrder = renderer.sortingOrder,
                        localPosition = child.localPosition,
                        localScale = child.localScale,
                        localRotation = child.localRotation
                    };
                    data.allLayers.Add(layerInfo);
                }

                // Рекурсивно обрабатываем детей (группы Aseprite)
                if (child.childCount > 0)
                {
                    string childGroupPath = string.IsNullOrEmpty(groupPath) ? child.name : groupPath + "/" + child.name;
                    CollectLayersRecursive(child, childGroupPath, data);
                }
            }
        }

        /// <summary>
        /// Построить иерархию LayerGroup из плоского списка слоёв.
        /// Определяет типы папок (Solid/NonSolid) по именам корневых групп.
        /// </summary>
        private static void BuildGroupHierarchy(AsepriteImportData data)
        {
            // Сначала группируем по корневым папкам
            var rootGroupDict = new Dictionary<string, LayerGroup>();

            foreach (var layer in data.allLayers)
            {
                // Определить корневую папку (первый элемент пути)
                string rootFolder = GetRootFolderName(layer.groupPath);
                FolderType folderType = DetermineFolderType(rootFolder);

                if (!rootGroupDict.TryGetValue(rootFolder, out var rootGroup))
                {
                    rootGroup = new LayerGroup(rootFolder, folderType);
                    rootGroupDict[rootFolder] = rootGroup;
                    data.rootGroups.Add(rootGroup);
                }

                // Найти или создать подпапку
                string subFolderPath = GetSubFolderPath(layer.groupPath, rootFolder);
                LayerGroup targetGroup = rootGroup;

                if (!string.IsNullOrEmpty(subFolderPath))
                {
                    targetGroup = GetOrCreateSubGroup(rootGroup, subFolderPath);
                }

                // Назначить типы папок слою
                layer.folderType = folderType;
                layer.rootFolderName = rootFolder;
                layer.subFolderName = string.IsNullOrEmpty(subFolderPath) ? rootFolder : subFolderPath.Split('/').Last();

                // Добавить слой в группу
                targetGroup.layers.Add(layer);

                // Настроить дефолтные настройки для группы
                SetupDefaultGroupSettings(targetGroup, folderType);
            }

            // Проверить наличие ожидаемых папок и добавить предупреждения
            ValidateExpectedFolders(data);
        }

        /// <summary>
        /// Получить имя корневой папки из пути группы.
        /// </summary>
        private static string GetRootFolderName(string groupPath)
        {
            if (string.IsNullOrEmpty(groupPath)) return "Root";
            return groupPath.Split('/')[0];
        }

        /// <summary>
        /// Получить путь подпапки относительно корневой.
        /// </summary>
        private static string GetSubFolderPath(string groupPath, string rootFolder)
        {
            if (string.IsNullOrEmpty(groupPath)) return "";
            if (groupPath == rootFolder) return "";
            if (groupPath.StartsWith(rootFolder + "/"))
                return groupPath.Substring(rootFolder.Length + 1);
            return "";
        }

        /// <summary>
        /// Определить тип папки по имени.
        /// </summary>
        private static FolderType DetermineFolderType(string folderName)
        {
            if (folderName == AsepriteImporterConstants.SolidFolderName ||
                folderName == AsepriteImporterConstants.SolidFolderNameAlt)
                return FolderType.Solid;

            if (folderName == AsepriteImporterConstants.NonSolidFolderName ||
                folderName == AsepriteImporterConstants.NonSolidFolderNameAlt)
                return FolderType.NonSolid;

            return FolderType.Unknown;
        }

        /// <summary>
        /// Получить или создать подгруппу по пути.
        /// </summary>
        private static LayerGroup GetOrCreateSubGroup(LayerGroup rootGroup, string subFolderPath)
        {
            var parts = subFolderPath.Split('/');
            LayerGroup current = rootGroup;

            foreach (var part in parts)
            {
                var existing = current.children.FirstOrDefault(c => c.groupName == part);
                if (existing != null)
                {
                    current = existing;
                    continue;
                }

                // Определить тип папки для подпапки (наследуется от корня)
                var newGroup = new LayerGroup(part, current.settings.folderType);
                newGroup.parent = current;
                current.children.Add(newGroup);
                current = newGroup;
            }

            return current;
        }

        /// <summary>
        /// Настроить дефолтные настройки импорта для группы на основе её типа.
        /// </summary>
        private static void SetupDefaultGroupSettings(LayerGroup group, FolderType folderType)
        {
            if (group.settings == null) group.settings = new LayerImportSettings();

            group.settings.folderName = group.FullPath;
            group.settings.folderType = folderType;

            if (folderType == FolderType.Solid)
            {
                group.settings.physicsLayerName = AsepriteImporterConstants.DefaultPhysicsLayerSolid;
                group.settings.tagName = AsepriteImporterConstants.DefaultTagSolid;
                group.settings.renderSprite = false; // Коллизии обычно не рисуются
                group.settings.colliderType = AsepriteImporterConstants.DefaultColliderType;
                group.settings.sortingLayerName = AsepriteImporterConstants.DefaultSortingLayerDefault;
            }
            else if (folderType == FolderType.NonSolid)
            {
                group.settings.renderSprite = true;

                // Определить sorting layer по имени подпапки
                string groupNameLower = group.groupName.ToLower();
                if (groupNameLower.StartsWith("bg_") || groupNameLower.Contains("background") || groupNameLower.Contains("back"))
                {
                    group.settings.sortingLayerName = AsepriteImporterConstants.DefaultSortingLayerBackground;
                    group.settings.zOffset = 1f; // За персонажем
                }
                else if (groupNameLower.StartsWith("fg_") || groupNameLower.Contains("foreground") || groupNameLower.Contains("front"))
                {
                    group.settings.sortingLayerName = AsepriteImporterConstants.DefaultSortingLayerForeground;
                    group.settings.zOffset = -1f; // Перед персонажем
                }
                else
                {
                    group.settings.sortingLayerName = AsepriteImporterConstants.DefaultSortingLayerDefault;
                    group.settings.zOffset = 0f;
                }
            }
        }

        /// <summary>
        /// Проверить наличие ожидаемых папок и добавить предупреждения.
        /// </summary>
        private static void ValidateExpectedFolders(AsepriteImportData data)
        {
            bool hasSolid = data.rootGroups.Any(g => g.settings.folderType == FolderType.Solid);
            bool hasNonSolid = data.rootGroups.Any(g => g.settings.folderType == FolderType.NonSolid);

            if (!hasSolid)
            {
                data.AddWarning($"Папка осязаемых объектов («{AsepriteImporterConstants.SolidFolderName}» или «{AsepriteImporterConstants.SolidFolderNameAlt}») не найдена. Коллизии не будут созданы.");
            }

            if (!hasNonSolid)
            {
                data.AddWarning($"Папка неосязаемых объектов («{AsepriteImporterConstants.NonSolidFolderName}» или «{AsepriteImporterConstants.NonSolidFolderNameAlt}») не найдена. Декор не будет импортирован.");
            }

            // Проверить подпапки в NonSolid
            var nonSolidRoot = data.rootGroups.FirstOrDefault(g => g.settings.folderType == FolderType.NonSolid);
            if (nonSolidRoot != null && nonSolidRoot.children.Count == 0 && nonSolidRoot.layers.Count == 0)
            {
                data.AddWarning("В папке неосязаемых объектов нет подпапок (BG_1, BG_2, FG_1 и т.д.) и нет слоёв в корне. Проверьте структуру файла Aseprite.");
            }
        }

        /// <summary>
        /// Попытаться автоматически исправить режим импорта на Individual Layers.
        /// </summary>
        public static bool TryFixImportMode(GameObject modelPrefab)
        {
            string assetPath = AssetDatabase.GetAssetPath(modelPrefab);
            var importer = AssetImporter.GetAtPath(assetPath) as AsepriteImporter;

            if (importer == null) return false;

            if (importer.layerImportMode == LayerImportModes.MergeFrame)
            {
                importer.layerImportMode = LayerImportModes.IndividualLayers;
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
                return true;
            }

            return false;
        }
    }
}