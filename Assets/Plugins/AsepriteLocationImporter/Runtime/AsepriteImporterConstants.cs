using UnityEngine;

namespace Psynetika.AsepriteLocationImporter
{
    /// <summary>
    /// Константы для импортера Aseprite: имена папок, дефолтные настройки, ключи.
    /// Все строковые идентификаторы вынесены сюда, чтобы легко менять конвенцию именования.
    /// </summary>
    public static class AsepriteImporterConstants
    {
        // ===== Имена корневых папок в Aseprite =====
        /// <summary>Папка осязаемых объектов (коллизии). Все слои внутри получают коллайдеры.</summary>
        public const string SolidFolderName = "Solid";
        public const string SolidFolderNameAlt = "Collidable";

        /// <summary>Папка неосязаемых объектов (декор). Внутри могут быть подпапки BG_1, BG_2, FG_1 и т.д.</summary>
        public const string NonSolidFolderName = "NonSolid";
        public const string NonSolidFolderNameAlt = "Decor";

        // ===== Префиксы подпапок для сортировки (задний/передний план) =====
        public const string BackgroundLayerPrefix = "BG_";
        public const string ForegroundLayerPrefix = "FG_";

        // ===== Настройки по умолчанию =====
        public const float DefaultPixelsPerUnit = 100f;
        public const float DefaultScaleMultiplier = 1f;
        public const ColliderType DefaultColliderType = ColliderType.FastBoxCollider2D;

        // ===== UI =====
        public const string WindowTitle = "Aseprite Location Importer";
        public const string PreviewContainerName = "[AsepriteImporter Preview]";
        public const string AppliedRootName = "Location (Imported)";

        // ===== Слои физики по умолчанию =====
        public const string DefaultPhysicsLayerSolid = "Floor";
        public const string DefaultPhysicsLayerOneWay = "OneWayPlatform";

        // ===== Sorting Layers по умолчанию =====
        public const string DefaultSortingLayerBackground = "Background";
        public const string DefaultSortingLayerForeground = "Foreground";
        public const string DefaultSortingLayerDefault = "Default";

        // ===== Теги =====
        public const string DefaultTagSolid = "Floor";
        public const string DefaultTagOneWay = "OneWayPlatform";

        // ===== Ключи для EditorPrefs (сохранение настроек между сессиями) =====
        public const string PrefKeyAsepriteFilePath = "AsepriteImporter.AsepriteFilePath";
        public const string PrefKeyScaleMultiplier = "AsepriteImporter.ScaleMultiplier";
        public const string PrefKeyPixelsPerUnit = "AsepriteImporter.PixelsPerUnit";
        public const string PrefKeyColliderType = "AsepriteImporter.ColliderType";
        public const string PrefKeySolidPhysicsLayer = "AsepriteImporter.SolidPhysicsLayer";
        public const string PrefKeySolidSortingLayer = "AsepriteImporter.SolidSortingLayer";
    }

    /// <summary>
    /// Тип коллайдера, который создается для осязаемых объектов.
    /// Расширяемо: можно добавить новые типы, реализуя IColliderGenerator.
    /// </summary>
    public enum ColliderType
    {
        BoxCollider2D,
        FastBoxCollider2D,
        PolygonCollider2D,
        CompositeCollider2D,
        EdgeCollider2D
    }

    /// <summary>
    /// Результат распознавания папки в Aseprite.
    /// </summary>
    public enum FolderType
    {
        Unknown,
        Solid,
        NonSolid
    }
}