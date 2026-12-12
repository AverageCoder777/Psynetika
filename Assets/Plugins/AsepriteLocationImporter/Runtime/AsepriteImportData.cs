using System.Collections.Generic;
using UnityEngine;

namespace Psynetika.AsepriteLocationImporter
{
/// <summary>
    /// Настройки слоя/папки для импорта: какой Sorting Layer, Layer (физики), тег, z-offset.
    /// Эти настройки настраиваются в UI плагина для каждой найденной папки.
    /// </summary>
    [System.Serializable]
    public class LayerImportSettings
    {
        [Tooltip("Имя папки/группы в Aseprite (только для чтения)")]
        public string folderName;

        [Tooltip("Тип папки: Solid (коллизии) или NonSolid (декор)")]
        public FolderType folderType;

        [Tooltip("Sorting Layer для спрайтов этой папки")]
        public string sortingLayerName = AsepriteImporterConstants.DefaultSortingLayerDefault;

        [Tooltip("Unity Layer (gameObject.layer) для всех объектов этой папки. Влияет на рендеринг, raycasts и т.д.")]
        public string unityLayerName = "";

        [Tooltip("Слой физики (Layer) для коллайдеров этой папки. Если пусто — используется unityLayerName.")]
        public string physicsLayerName = "";

        [Tooltip("Тег для объектов этой папки")]
        public string tagName = "";

        [Tooltip("Смещение по Z для разделения слоёв по глубине (не влияет на 2D-физику)")]
        public float zOffset = 0f;

        [Tooltip("Смещение sortingOrder относительно порядка в Aseprite")]
        public int sortingOrderOffset = 0;

        [Tooltip("Рисовать ли спрайт (для папок-коллизий обычно false)")]
        public bool renderSprite = true;

        [Tooltip("Тип коллайдера (только для Solid папок)")]
        public ColliderType colliderType = AsepriteImporterConstants.DefaultColliderType;

        [Tooltip("Является ли коллайдер триггером")]
        public bool isTrigger = false;

        [Tooltip("Физический материал для коллайдера")]
        public PhysicsMaterial2D physicsMaterial;

        // Внутренние поля для UI (не сериализуются)
        [System.NonSerialized] public bool foldout = true;
        [System.NonSerialized] public bool isExpanded = true;
    }

    /// <summary>
    /// Информация о слое/объекте, прочитанная из Aseprite файла.
    /// </summary>
    public class AsepriteLayerInfo
    {
        /// <summary>Имя слоя в Aseprite</summary>
        public string layerName;

        /// <summary>Путь групп от корня (например "Solid/Platforms" или "NonSolid/BG_1")</summary>
        public string groupPath;

        /// <summary>Полный путь: "Solid/Platforms/Ground" или "NonSolid/BG_1/Trees"</summary>
        public string fullPath;

        /// <summary>Спрайт этого слоя</summary>
        public Sprite sprite;

        /// <summary>Порядок отрисовки (sortingOrder) из Aseprite</summary>
        public int sortingOrder;

        /// <summary>Локальная позиция объекта в префабе модели</summary>
        public Vector3 localPosition;

        /// <summary>Локальный масштаб объекта в префабе модели</summary>
        public Vector3 localScale;

        /// <summary>Локальный поворот объекта в префабе модели</summary>
        public Quaternion localRotation;

        /// <summary>Тип папки, к которой принадлежит этот слой</summary>
        public FolderType folderType;

        /// <summary>Имя корневой папки (Solid или NonSolid)</summary>
        public string rootFolderName;

        /// <summary>Имя подпапки (например BG_1, FG_1, Platforms)</summary>
        public string subFolderName;

        public AsepriteLayerInfo() { }

        public AsepriteLayerInfo(string layerName, string groupPath, Sprite sprite, int sortingOrder,
            Vector3 localPosition, Vector3 localScale, Quaternion localRotation)
        {
            this.layerName = layerName;
            this.groupPath = groupPath;
            this.sprite = sprite;
            this.sortingOrder = sortingOrder;
            this.localPosition = localPosition;
            this.localScale = localScale;
            this.localRotation = localRotation;
            this.fullPath = string.IsNullOrEmpty(groupPath) ? layerName : groupPath + "/" + layerName;
        }
    }

    /// <summary>
    /// Группа слоёв (папка в Aseprite) с настройками импорта.
    /// </summary>
    [System.Serializable]
    public class LayerGroup
    {
        /// <summary>Имя группы (например "Solid", "NonSolid/BG_1", "NonSolid/FG_1")</summary>
        public string groupName;

        /// <summary>Тип папки</summary>
        public FolderType folderType;

        /// <summary>Все слои в этой группе</summary>
        public List<AsepriteLayerInfo> layers = new();

        /// <summary>Настройки импорта для этой группы</summary>
        public LayerImportSettings settings = new();

        /// <summary>Родительская группа (для вложенности)</summary>
        [System.NonSerialized] public LayerGroup parent;

        /// <summary>Дочерние группы</summary>
        public List<LayerGroup> children = new();

        public LayerGroup() { }

        public LayerGroup(string groupName, FolderType folderType)
        {
            this.groupName = groupName;
            this.folderType = folderType;
            this.settings.folderName = groupName;
            this.settings.folderType = folderType;
        }

        /// <summary>Полный путь группы</summary>
        public string FullPath
        {
            get
            {
                if (parent == null) return groupName;
                return parent.FullPath + "/" + groupName;
            }
        }

        /// <summary>Количество слоёв в группе и подгруппах</summary>
        public int TotalLayerCount
        {
            get
            {
                int count = layers.Count;
                foreach (var child in children)
                    count += child.TotalLayerCount;
                return count;
            }
        }
    }

    /// <summary>
    /// Результат парсинга Aseprite файла: иерархия групп и слоёв.
    /// </summary>
    public class AsepriteImportData
    {
        /// <summary>Путь к исходному .ase/.aseprite файлу</summary>
        public string sourceFilePath;

        /// <summary>Имя файла без расширения</summary>
        public string fileName;

        /// <summary>Ширина холста в пикселях</summary>
        public int canvasWidth;

        /// <summary>Высота холста в пикселях</summary>
        public int canvasHeight;

        /// <summary>PPU (Pixels Per Unit) из файла Aseprite</summary>
        public float pixelsPerUnit;

        /// <summary>Корневые группы (Solid, NonSolid)</summary>
        public List<LayerGroup> rootGroups = new();

        /// <summary>Все слои плоским списком</summary>
        public List<AsepriteLayerInfo> allLayers = new();

        /// <summary>Предупреждения при парсинге</summary>
        public List<string> warnings = new();

        /// <summary>Ошибки при парсинге</summary>
        public List<string> errors = new();

        public bool HasErrors => errors.Count > 0;
        public bool HasWarnings => warnings.Count > 0;

        public void AddWarning(string warning) => warnings.Add(warning);
        public void AddError(string error) => errors.Add(error);

        /// <summary>Найти группу по полному пути</summary>
        public LayerGroup FindGroup(string fullPath)
        {
            foreach (var group in rootGroups)
            {
                var found = FindGroupRecursive(group, fullPath);
                if (found != null) return found;
            }
            return null;
        }

        private LayerGroup FindGroupRecursive(LayerGroup group, string fullPath)
        {
            if (group.FullPath == fullPath) return group;
            foreach (var child in group.children)
            {
                var found = FindGroupRecursive(child, fullPath);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Получить все группы плоским списком</summary>
        public List<LayerGroup> GetAllGroupsFlat()
        {
            var result = new List<LayerGroup>();
            foreach (var group in rootGroups)
                CollectGroupsRecursive(group, result);
            return result;
        }

        private void CollectGroupsRecursive(LayerGroup group, List<LayerGroup> result)
        {
            result.Add(group);
            foreach (var child in group.children)
                CollectGroupsRecursive(child, result);
        }
    }
}